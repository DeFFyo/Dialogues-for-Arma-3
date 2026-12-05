using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace ArmaDialogueEditor
{
    // Читает и записывает две части XML-профиля — шрифт черновика и оформление игровых субтитров.
    internal static class AppearanceSettings
    {
        internal const string FileName = "ArmaDialogueEditor.profile.xml";
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        internal static void Load(string path, out Font editorFont, out GameStyle gameStyle)
        {
            XElement profile = ReadProfile(path);
            editorFont = ReadEditorFont(profile == null ? null : profile.Element("editorFont"));
            gameStyle = ReadGameStyle(profile == null ? null : profile.Element("gameSubtitles"));
        }

        // При ошибке чтения или неподходящем корневом элементе вызывающий код использует исходные настройки.
        private static XElement ReadProfile(string path)
        {
            try
            {
                using (var file = File.OpenRead(path))
                using (var reader = XmlReader.Create(file, new XmlReaderSettings
                {
                    DtdProcessing = DtdProcessing.Prohibit,
                    XmlResolver = null
                }))
                {
                    XElement root = XElement.Load(reader);
                    return root.Name == "dialogueEditorProfile" ? root : null;
                }
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (XmlException) { return null; }
        }

        // Проверяет семейство, размер и флаги начертания. При ошибке используется Consolas размером 12 пунктов.
        private static Font ReadEditorFont(XElement node)
        {
            if (node != null)
            {
                string family = (string)node.Attribute("family");
                float points;
                FontStyle style;
                const FontStyle validStyles = FontStyle.Bold | FontStyle.Italic | FontStyle.Underline | FontStyle.Strikeout;
                if (!string.IsNullOrWhiteSpace(family) &&
                    float.TryParse((string)node.Attribute("points"), NumberStyles.Float, Invariant, out points) &&
                    points > 0 && !float.IsInfinity(points) &&
                    Enum.TryParse((string)node.Attribute("style"), out style) && (style & ~validStyles) == 0)
                {
                    try { return new Font(family, points, style, GraphicsUnit.Point); }
                    catch (ArgumentException) { }
                }
            }
            return new Font("Consolas", 12);
        }

        // Применяет настройки субтитров целиком после проверки всех полей. Одного неверного значения достаточно для возврата к исходному стилю.
        private static GameStyle ReadGameStyle(XElement node)
        {
            var style = new GameStyle();
            decimal actorSize, textSize, pause;
            Color actorColor, textColor;
            if (node == null ||
                !TryReadNumber((string)node.Attribute("actorSize"), GameStyle.MinSize, GameStyle.MaxSize, out actorSize) ||
                !TryReadNumber((string)node.Attribute("textSize"), GameStyle.MinSize, GameStyle.MaxSize, out textSize) ||
                !TryReadColor((string)node.Attribute("actorColor"), out actorColor) ||
                !TryReadColor((string)node.Attribute("textColor"), out textColor) ||
                !TryReadNumber((string)node.Attribute("pause"), GameStyle.MinPause, GameStyle.MaxPause, out pause))
                return style;

            style.ActorSize = actorSize;
            style.TextSize = textSize;
            style.ActorColor = actorColor;
            style.TextColor = textColor;
            style.Pause = pause;
            return style;
        }

        internal static void Save(string path, Font font, GameStyle style)
        {
            var profile = new XElement("dialogueEditorProfile",
                new XElement("editorFont",
                    new XAttribute("family", font.FontFamily.Name),
                    new XAttribute("points", font.SizeInPoints.ToString("R", Invariant)),
                    new XAttribute("style", font.Style)),
                new XElement("gameSubtitles",
                    new XAttribute("actorSize", style.ActorSize),
                    new XAttribute("textSize", style.TextSize),
                    new XAttribute("actorColor", DialogueScript.HtmlColor(style.ActorColor)),
                    new XAttribute("textColor", DialogueScript.HtmlColor(style.TextColor)),
                    new XAttribute("pause", style.Pause)));
            profile.Save(path);
        }

        // В XML десятичный разделитель — точка. Диапазон допустимых значений общий с окном настройки субтитров.
        private static bool TryReadNumber(string value, decimal minimum, decimal maximum, out decimal number)
        {
            return decimal.TryParse(value, NumberStyles.AllowDecimalPoint, Invariant, out number) &&
                number >= minimum && number <= maximum;
        }

        private static bool TryReadColor(string value, out Color color)
        {
            color = Color.Empty;
            int rgb;
            if (value == null || value.Length != 7 || value[0] != '#' ||
                !int.TryParse(value.Substring(1), NumberStyles.AllowHexSpecifier, Invariant, out rgb))
                return false;
            color = Color.FromArgb(unchecked((int)0xFF000000) | rgb);
            return true;
        }
    }
}
