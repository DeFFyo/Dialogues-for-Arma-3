using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ArmaDialogueEditor
{
    internal enum ThemePreset { Light, Dark, Gray, DarkBlue, Custom }
    // Порядок значений задаёт позиции цветов во встроенных палитрах и в файле пользовательской темы.
    internal enum ThemeColor { EditorBackground, EditorText, InterfaceBackground, InterfaceText, Error }

    // Хранит базовые цвета и смешивает их для рамок, фона ошибок и состояний кнопок.
    internal sealed class ThemePalette
    {
        private readonly Color[] colors;

        internal ThemePalette(params int[] rgb)
        {
            colors = Array.ConvertAll(rgb, value => Color.FromArgb(unchecked((int)0xFF000000) | value));
        }

        internal Color this[ThemeColor key] { get { return colors[(int)key]; } }
        internal Color InterfaceBorder { get { return Blend(this[ThemeColor.InterfaceBackground], this[ThemeColor.InterfaceText], 25); } }
        internal Color ErrorBackground { get { return Blend(this[ThemeColor.InterfaceBackground], this[ThemeColor.Error], 15); } }

        internal int[] ToRgb()
        {
            return Array.ConvertAll(colors, color => color.ToArgb() & 0xFFFFFF);
        }

        internal static Color Blend(Color background, Color foreground, int percent)
        {
            int remaining = 100 - percent;
            return Color.FromArgb(
                (background.R * remaining + foreground.R * percent) / 100,
                (background.G * remaining + foreground.G * percent) / 100,
                (background.B * remaining + foreground.B * percent) / 100);
        }

        // Передаёт цвета заголовка диспетчеру окон Windows. При высокой контрастности сохраняются системные цвета.
        internal void ApplyCaption(IntPtr handle)
        {
            if (SystemInformation.HighContrast)
                return;
            const int CaptionColor = 35;
            const int TextColor = 36;
            int background = ColorTranslator.ToWin32(this[ThemeColor.InterfaceBackground]);
            int text = ColorTranslator.ToWin32(this[ThemeColor.InterfaceText]);
            DwmSetWindowAttribute(handle, CaptionColor, ref background, sizeof(int));
            DwmSetWindowAttribute(handle, TextColor, ref text, sizeof(int));
        }

        internal void StyleDialog(Form dialog)
        {
            dialog.BackColor = this[ThemeColor.InterfaceBackground];
            dialog.ForeColor = this[ThemeColor.InterfaceText];
            dialog.HandleCreated += (sender, args) => ApplyCaption(dialog.Handle);
            StyleButton((Button)dialog.AcceptButton);
            StyleButton((Button)dialog.CancelButton);
        }

        private void StyleButton(Button button)
        {
            button.UseVisualStyleBackColor = false;
            button.BackColor = Blend(this[ThemeColor.InterfaceBackground], this[ThemeColor.InterfaceText], 8);
            button.ForeColor = this[ThemeColor.InterfaceText];
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderColor = InterfaceBorder;
            button.FlatAppearance.MouseOverBackColor = Blend(this[ThemeColor.InterfaceBackground], this[ThemeColor.InterfaceText], 14);
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    }

    // Первая строка файла темы хранит выбранный вариант, вторая при наличии содержит пользовательские цвета RGB.
    internal sealed class ThemeSettings
    {
        // Порядок встроенных тем соответствует значениям ThemePreset до Custom.
        private static readonly ThemePalette[] Presets =
        {
            new ThemePalette(0xFFFFFF, 0x22262A, 0xF2F4F7, 0x24292F, 0xA72B35),
            new ThemePalette(0x181A1D, 0xE7EAF0, 0x23262B, 0xE1E5EB, 0xFF9BA0),
            new ThemePalette(0xDDE0E3, 0x272C32, 0xC8CDD2, 0x222930, 0x8B1E2D),
            new ThemePalette(0x111E31, 0xE1EEFF, 0x1B2F49, 0xD7E9FF, 0xFFACB0)
        };

        internal ThemePreset Selected = ThemePreset.Light;
        internal ThemePalette Custom;

        internal ThemePalette Palette
        {
            get { return Selected == ThemePreset.Custom ? Custom : Presets[(int)Selected]; }
        }

        internal static ThemeSettings Load(string path)
        {
            var settings = new ThemeSettings();
            try
            {
                if (!File.Exists(path))
                    return settings;

                string[] lines = File.ReadAllLines(path);
                if (lines.Length > 1)
                    settings.Custom = ParsePalette(lines[1]);
                ThemePreset preset;
                if (lines.Length > 0 && Enum.TryParse(lines[0], out preset) &&
                    Enum.IsDefined(typeof(ThemePreset), preset) &&
                    (preset != ThemePreset.Custom || settings.Custom != null))
                    settings.Selected = preset;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return settings;
        }

        private static ThemePalette ParsePalette(string line)
        {
            string[] entries = line.Split(' ');
            var rgb = new int[Enum.GetValues(typeof(ThemeColor)).Length];
            if (entries.Length != rgb.Length)
                return null;
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i].Length != 6 ||
                    !int.TryParse(entries[i], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out rgb[i]))
                    return null;
            }
            return new ThemePalette(rgb);
        }

        internal void Save(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string[] lines = Custom == null
                ? new[] { Selected.ToString() }
                : new[] { Selected.ToString(), string.Join(" ", Array.ConvertAll(Custom.ToRgb(),
                    value => value.ToString("X6", CultureInfo.InvariantCulture))) };
            File.WriteAllLines(path, lines);
        }
    }

    // Рисует текст, стрелки подменю и галочки выбора в цветах активной темы.
    internal sealed class ThemeMenuRenderer : ToolStripProfessionalRenderer
    {
        private readonly Color text;

        internal ThemeMenuRenderer(ThemePalette palette) : base(new ThemeMenuColors(palette))
        {
            text = palette[ThemeColor.InterfaceText];
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (e.Item.Enabled)
                e.TextColor = text;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = text;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle bounds = e.ImageRectangle;
            int x = bounds.Left + bounds.Width / 2;
            int y = bounds.Top + bounds.Height / 2;
            using (var pen = new Pen(text, 1.6f))
                e.Graphics.DrawLines(pen, new[] { new Point(x - 4, y), new Point(x - 1, y + 3), new Point(x + 4, y - 3) });
        }
    }

    // Сопоставляет фон, границу и выделение палитры со стандартными состояниями меню WinForms.
    internal sealed class ThemeMenuColors : ProfessionalColorTable
    {
        private readonly Color background;
        private readonly Color border;
        private readonly Color selection;

        internal ThemeMenuColors(ThemePalette palette)
        {
            background = palette[ThemeColor.InterfaceBackground];
            border = palette.InterfaceBorder;
            selection = ThemePalette.Blend(background, palette[ThemeColor.InterfaceText], 14);
        }

        public override Color MenuStripGradientBegin { get { return background; } }
        public override Color MenuStripGradientEnd { get { return background; } }
        public override Color ToolStripDropDownBackground { get { return background; } }
        public override Color ImageMarginGradientBegin { get { return background; } }
        public override Color ImageMarginGradientMiddle { get { return background; } }
        public override Color ImageMarginGradientEnd { get { return background; } }
        public override Color MenuBorder { get { return border; } }
        public override Color MenuItemBorder { get { return border; } }
        public override Color MenuItemSelected { get { return selection; } }
        public override Color MenuItemSelectedGradientBegin { get { return selection; } }
        public override Color MenuItemSelectedGradientEnd { get { return selection; } }
        public override Color MenuItemPressedGradientBegin { get { return selection; } }
        public override Color MenuItemPressedGradientMiddle { get { return selection; } }
        public override Color MenuItemPressedGradientEnd { get { return selection; } }
        public override Color SeparatorDark { get { return border; } }
        public override Color SeparatorLight { get { return background; } }
    }

    // Редактирует копию палитры и передаёт изменения главному окну для предварительного просмотра.
    internal sealed class ThemeDialog : Form
    {
        private readonly int[] colors;
        private readonly Action<ThemePalette> preview;
        internal ThemePalette Palette { get { return new ThemePalette(colors); } }

        internal ThemeDialog(UiLanguage language, ThemePalette palette, Action<ThemePalette> preview)
        {
            this.preview = preview;
            colors = palette.ToRgb();
            Text = language.Text(UiText.CustomizeTheme);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;

            var grid = new TableLayoutPanel
            {
                ColumnCount = 2,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Dock = DockStyle.Fill,
                Padding = new Padding(12)
            };
            Controls.Add(grid);

            AddColor(grid, language.Text(UiText.ThemeEditorBackground), ThemeColor.EditorBackground);
            AddColor(grid, language.Text(UiText.ThemeEditorText), ThemeColor.EditorText);
            AddColor(grid, language.Text(UiText.ThemeInterfaceBackground), ThemeColor.InterfaceBackground);
            AddColor(grid, language.Text(UiText.ThemeInterfaceText), ThemeColor.InterfaceText);
            AddColor(grid, language.Text(UiText.ThemeError), ThemeColor.Error);

            var buttons = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right, WrapContents = false };
            var ok = new Button { Text = language.Text(UiText.SaveTheme), DialogResult = DialogResult.OK, AutoSize = true };
            var cancel = new Button { Text = language.Text(UiText.Cancel), DialogResult = DialogResult.Cancel, AutoSize = true };
            AcceptButton = ok;
            CancelButton = cancel;
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            int row = grid.RowCount++;
            grid.Controls.Add(buttons, 0, row);
            grid.SetColumnSpan(buttons, 2);
            palette.StyleDialog(this);
        }

        private void AddColor(TableLayoutPanel grid, string label, ThemeColor key)
        {
            int row = grid.RowCount++;
            var swatch = new Button { AccessibleName = label, Width = 100, UseVisualStyleBackColor = false };
            SetSwatch(swatch, Palette[key]);
            swatch.Click += (sender, args) =>
            {
                using (var dialog = new ColorDialog { Color = swatch.BackColor, FullOpen = true })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK)
                        return;
                    colors[(int)key] = dialog.Color.ToArgb() & 0xFFFFFF;
                    SetSwatch(swatch, dialog.Color);
                    preview(Palette);
                }
            };
            grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            grid.Controls.Add(swatch, 1, row);
        }

        private static void SetSwatch(Button swatch, Color color)
        {
            swatch.BackColor = color;
            swatch.ForeColor = color.R * 299 + color.G * 587 + color.B * 114 >= 128000 ? Color.Black : Color.White;
            swatch.Text = DialogueScript.HtmlColor(color);
        }
    }
}
