using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace ArmaDialogueEditor
{
    // Одна разобранная реплика хранит имя говорящего и текст для показа.
    internal sealed class Reply
    {
        internal readonly string Actor;
        internal readonly string Text;

        internal Reply(string actor, string text)
        {
            Actor = actor;
            Text = text;
        }
    }

    // Offset и Length задают выделение в редакторе. Строка и столбец для пользователя отсчитываются от единицы.
    internal sealed class SyntaxError
    {
        internal readonly int Offset;
        internal readonly int Length;
        internal readonly int Line;
        internal readonly int Column;
        internal readonly UiText Message;

        internal SyntaxError(int offset, int length, int line, int column, UiText message)
        {
            Offset = offset;
            Length = length;
            Line = line;
            Column = column;
            Message = message;
        }
    }

    // Размеры и цвета относятся к субтитрам в игре. Pause задаёт интервал между репликами в секундах.
    internal sealed class GameStyle
    {
        internal const decimal MinSize = 0.1m;
        internal const decimal MaxSize = 10m;
        internal const decimal MinPause = 0.1m;
        internal const decimal MaxPause = 600m;

        internal decimal ActorSize = 1.4m;
        internal decimal TextSize = 1.4m;
        internal Color ActorColor = Color.Blue;
        internal Color TextColor = Color.White;
        internal decimal Pause = 6m;
    }

    internal static class DialogueScript
    {
        private static readonly Regex InitBlocks = CreateInitPattern();

        // Собирает корректные реплики по порядку и до одной ошибки на каждую строку черновика.
        internal static List<SyntaxError> Parse(string source, out List<Reply> replies)
        {
            replies = new List<Reply>();
            var errors = new List<SyntaxError>();
            using (var reader = new StringReader(source))
            {
                int lineNumber = 0;
                int offset = 0;
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    lineNumber++;
                    SyntaxError error = ParseLine(line, lineNumber, offset, replies);
                    if (error != null)
                        errors.Add(error);

                    // ReadLine пропускает символы конца строки. Учитываем их длину, чтобы выделить ошибку в исходном тексте.
                    offset += line.Length;
                    if (offset < source.Length && source[offset] == '\r')
                        offset++;
                    if (offset < source.Length && source[offset] == '\n')
                        offset++;
                }
            }
            return errors;
        }

        // В одной строке допускается несколько записей вида «Имя: текст;». Между записями // начинает комментарий до конца строки.
        private static SyntaxError ParseLine(string line, int lineNumber, int offset, List<Reply> replies)
        {
            int start = 0;
            while (start < line.Length)
            {
                while (start < line.Length && char.IsWhiteSpace(line[start]))
                    start++;
                if (start == line.Length || (line[start] == '/' && start + 1 < line.Length && line[start + 1] == '/'))
                    break;

                int separator = start;
                while (separator < line.Length && line[separator] != ':' && line[separator] != ';')
                    separator++;
                if (separator == line.Length || line[separator] == ';')
                    return Error(offset, lineNumber, start, separator, UiText.MissingColon);

                string actor = line.Substring(start, separator - start).TrimEnd();
                if (actor.Length == 0)
                    return Error(offset, lineNumber, start, separator + 1, UiText.MissingActor);

                int end = separator + 1;
                // В тексте реплики \; означает обычную точку с запятой, а \\ даёт один обратный слеш.
                var text = new StringBuilder();
                while (end < line.Length && line[end] != ';')
                {
                    if (line[end] == '\\' && end + 1 < line.Length &&
                        (line[end + 1] == ';' || line[end + 1] == '\\'))
                        end++;
                    text.Append(line[end++]);
                }
                string message = text.ToString().Trim();
                if (message.Length == 0)
                    return Error(offset, lineNumber, start, Math.Min(end + 1, line.Length), UiText.MissingReply);
                if (end == line.Length)
                    return Error(offset, lineNumber, start, end, UiText.MissingSemicolon);

                replies.Add(new Reply(actor, message));
                start = end + 1;
            }
            return null;
        }

        private static SyntaxError Error(int offset, int line, int start, int end, UiText message)
        {
            return new SyntaxError(offset + start, Math.Max(1, end - start), line, start + 1, message);
        }

        // Записывает пары «имя, текст» в SQF-массив и передаёт его игровой функции fn_playDialog через remoteExec.
        internal static string Scene(IList<Reply> replies)
        {
            var script = new StringBuilder("private _lines = [").AppendLine();
            for (int i = 0; i < replies.Count; i++)
            {
                Reply reply = replies[i];
                script.Append("    [").Append(StructuredString(reply.Actor)).Append(", ")
                    .Append(StructuredString(reply.Text)).Append(']');
                if (i + 1 < replies.Count)
                    script.Append(',');
                script.AppendLine();
            }
            return script.AppendLine("];").AppendLine()
                .AppendLine("[_lines] remoteExec [\"fn_playDialog\", 0];").ToString();
        }

        // Экранирует разметку субтитров для cutText и удваивает кавычки для строкового литерала SQF.
        private static string StructuredString(string value)
        {
            return "\"" + value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
                .Replace("\"", "\"\"") + "\"";
        }

        // Шаблон функции для init.sqf. На машинах с интерфейсом она выводит реплики по очереди, выдерживая паузу между ними.
        private const string InitTemplate = @"fn_playDialog = {{
    if (!hasInterface) exitWith {{}};
    params [[""_lines"", []]];
    if (_lines isEqualTo []) exitWith {{}};

    {{
        _x params [""_name"", ""_text""];
        private _structuredString = format [
            ""<t size='{0:0.##}' color='{1}'>%1:</t> <t size='{2:0.##}' color='{3}'>%2</t>"",
            _name, _text
        ];
        cutText [_structuredString, ""PLAIN DOWN"", 1, true, true];
        if (_forEachIndex < (count _lines - 1)) then {{ sleep {4:0.##}; }};
    }} forEach _lines;
}};";

        // Форматирует размеры и паузу с десятичной точкой независимо от выбранного языка редактора.
        internal static string Init(GameStyle style)
        {
            return string.Format(CultureInfo.InvariantCulture, InitTemplate, style.ActorSize,
                HtmlColor(style.ActorColor), style.TextSize, HtmlColor(style.TextColor), style.Pause) + Environment.NewLine;
        }

        private static Regex CreateInitPattern()
        {
            // Use the export template to recognize both older and newly generated blocks.
            string block = string.Format(CultureInfo.InvariantCulture, InitTemplate,
                "@ACTOR_SIZE@", "@ACTOR_COLOR@", "@TEXT_SIZE@", "@TEXT_COLOR@", "@PAUSE@");
            string pattern = Regex.Escape(block.Replace("\r\n", "\n")).Replace(@"\n", @"\r?\n");
            const string number = @"(?<value>[0-9]{1,3}(?:\.[0-9]{1,2})?)";
            const string color = @"(?<value>#[0-9a-fA-F]{6})";
            pattern = pattern.Replace("@ACTOR_SIZE@", number).Replace("@ACTOR_COLOR@", color)
                .Replace("@TEXT_SIZE@", number).Replace("@TEXT_COLOR@", color).Replace("@PAUSE@", number);

            // Consume SQF comments and strings before looking for a definition.
            return new Regex(@"(?:(?:^|\A\uFEFF)[ \t]*" + pattern +
                @")|//[^\r\n]*|/\*[\s\S]*?(?:\*/|\z)|""(?:[^""]|"""")*(?:""|\z)|'(?:[^']|'')*(?:'|\z)",
                RegexOptions.Multiline);
        }

        // Обновляет настройки только при единственном совпадении с шаблоном, чтобы сохранить остальной код миссии.
        internal static bool TryUpdateInit(string source, GameStyle style, out string updated)
        {
            updated = source;
            CaptureCollection values = null;
            foreach (Match match in InitBlocks.Matches(source))
            {
                if (!match.Groups["value"].Success)
                    continue;
                if (values != null)
                    return false;
                values = match.Groups["value"].Captures;
            }
            if (values == null)
                return false;

            string[] desired = {
                style.ActorSize.ToString("0.##", CultureInfo.InvariantCulture), HtmlColor(style.ActorColor),
                style.TextSize.ToString("0.##", CultureInfo.InvariantCulture), HtmlColor(style.TextColor),
                style.Pause.ToString("0.##", CultureInfo.InvariantCulture)
            };
            StringBuilder result = null;
            // Замены идут с конца блока, чтобы изменение длины числа не сдвинуло позиции ещё не обработанных значений.
            for (int i = desired.Length - 1; i >= 0; i--)
            {
                Capture value = values[i];
                string current = value.Value[0] == '#' ? value.Value :
                    decimal.Parse(value.Value, CultureInfo.InvariantCulture).ToString("0.##", CultureInfo.InvariantCulture);
                if (string.Equals(current, desired[i], StringComparison.OrdinalIgnoreCase))
                    continue;
                if (result == null)
                    result = new StringBuilder(source);
                result.Remove(value.Index, value.Length).Insert(value.Index, desired[i]);
            }
            if (result != null)
                updated = result.ToString();
            return true;
        }

        internal static string HtmlColor(Color color)
        {
            return string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
        }
    }
}
