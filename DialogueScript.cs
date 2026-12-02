using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;

namespace ArmaDialogueEditor
{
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

                    offset += line.Length;
                    if (offset < source.Length && source[offset] == '\r')
                        offset++;
                    if (offset < source.Length && source[offset] == '\n')
                        offset++;
                }
            }
            return errors;
        }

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

        private static string StructuredString(string value)
        {
            return "\"" + value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
                .Replace("\"", "\"\"") + "\"";
        }

        internal static string Init(GameStyle style)
        {
            return string.Format(CultureInfo.InvariantCulture, @"fn_playDialog = {{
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
}};
", style.ActorSize, HtmlColor(style.ActorColor), style.TextSize, HtmlColor(style.TextColor), style.Pause);
        }

        internal static string HtmlColor(Color color)
        {
            return string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B);
        }
    }
}
