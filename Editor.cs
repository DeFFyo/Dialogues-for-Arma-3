using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ArmaDialogueEditor
{
    // Точка входа WinForms. Профиль шрифта и субтитров лежит рядом с программой, а язык и тема — в LocalAppData.
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string appearancePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, AppearanceSettings.FileName);
            Application.Run(new Editor(UiLanguage.Load(), SettingsDirectory, appearancePath));
        }

        internal static string SettingsDirectory
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ArmaDialogueEditor");
            }
        }

        internal static string PreferencePath(string fileName)
        {
            return Path.Combine(SettingsDirectory, fileName);
        }
    }

    // Главное окно связывает текст черновика с проверкой синтаксиса, файловыми командами и экспортом сцены.
    internal sealed class Editor : Form
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private const string InitScriptName = "init.sqf";
        private static readonly string InitBackupPath = Path.Combine("Backups", "init.sqf.backup");
        private readonly DialogueTextBox document;
        private readonly LineNumberMargin lineNumbers;
        private readonly Label status;
        private readonly Dictionary<ToolStripMenuItem, UiText> menuLabels = new Dictionary<ToolStripMenuItem, UiText>();
        private readonly List<ToolStripMenuItem> languageItems = new List<ToolStripMenuItem>();
        private readonly Dictionary<ThemePreset, ToolStripMenuItem> themeItems = new Dictionary<ThemePreset, ToolStripMenuItem>();
        private readonly ThemeSettings themes;
        private readonly string themePath;
        private readonly string appearancePath;
        private ThemePalette palette;
        private UiLanguage language;
        private Font editorFont;
        private GameStyle gameStyle;
        private string draftPath;
        // Снимок последнего сохранённого или открытого текста нужен для звёздочки в заголовке и запроса при закрытии.
        private string savedText = "";
        private List<SyntaxError> errors = new List<SyntaxError>();

        internal Editor(UiLanguage language, string settingsDirectory, string appearancePath)
        {
            this.language = language;
            this.appearancePath = appearancePath;
            themePath = Path.Combine(settingsDirectory, "theme.txt");
            themes = ThemeSettings.Load(themePath);
            palette = themes.Palette;
            AppearanceSettings.Load(appearancePath, out editorFont, out gameStyle);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(800, 540);
            MinimumSize = new Size(420, 260);
            AutoScaleMode = AutoScaleMode.Dpi;

            document = new DialogueTextBox
            {
                Dock = DockStyle.Fill,
                Font = editorFont,
                AcceptsTab = true,
                DetectUrls = false,
                HideSelection = false,
                ScrollBars = RichTextBoxScrollBars.Both,
                BorderStyle = BorderStyle.None
            };
            lineNumbers = new LineNumberMargin(document);
            status = new Label
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                Padding = new Padding(8, 4, 8, 4),
                BackColor = SystemColors.Control
            };
            status.MaximumSize = new Size(ClientSize.Width, 0);
            ClientSizeChanged += (sender, args) => status.MaximumSize = new Size(ClientSize.Width, 0);
            // Правка запускает повторный разбор, а перемещение курсора обновляет сообщение для текущей строки.
            document.TextChanged += (sender, args) => ValidateText();
            document.SelectionChanged += (sender, args) => RefreshStatus();
            Controls.Add(document);
            Controls.Add(lineNumbers);
            Controls.Add(status);

            // Здесь команды меню и сочетания клавиш привязываются к одним и тем же обработчикам.
            var menu = new MenuStrip();
            var file = MenuLabel(UiText.File);
            file.DropDownItems.AddRange(new ToolStripItem[]
            {
                Item(UiText.New, () => { if (ConfirmDiscard()) SetDraft(null, ""); }, Keys.Control | Keys.N),
                Item(UiText.Open, OpenDraft, Keys.Control | Keys.O),
                Item(UiText.Save, () => SaveDraft(false), Keys.Control | Keys.S),
                Item(UiText.SaveAs, () => SaveDraft(true), Keys.Control | Keys.Shift | Keys.S),
                new ToolStripSeparator(),
                Item(UiText.Export, Export, Keys.Control | Keys.E),
                new ToolStripSeparator(),
                Item(UiText.Exit, Close)
            });

            var view = MenuLabel(UiText.View);
            var wrap = MenuLabel(UiText.WordWrap);
            wrap.Checked = true;
            wrap.CheckOnClick = true;
            wrap.CheckedChanged += (sender, args) =>
            {
                document.SetWordWrap(wrap.Checked);
                document.Invalidate();
                lineNumbers.Invalidate();
            };
            view.DropDownItems.Add(wrap);
            view.DropDownItems.Add(Item(UiText.GoToError, GoToError, Keys.F8));

            var settings = MenuLabel(UiText.Settings);
            settings.DropDownItems.Add(Item(UiText.EditorFont, ChooseEditorFont));
            settings.DropDownItems.Add(Item(UiText.GameSubtitles, ChooseGameStyle));
            var languages = MenuLabel(UiText.Language);
            foreach (UiLanguage option in UiLanguage.Options)
            {
                var item = new ToolStripMenuItem(option.Name) { Tag = option };
                item.Click += (sender, args) => ChooseLanguage(option);
                languageItems.Add(item);
                languages.DropDownItems.Add(item);
            }
            settings.DropDownItems.Add(languages);
            var themeMenu = MenuLabel(UiText.Theme);
            AddThemeItem(themeMenu, ThemePreset.Light, UiText.LightTheme);
            AddThemeItem(themeMenu, ThemePreset.Dark, UiText.DarkTheme);
            AddThemeItem(themeMenu, ThemePreset.Gray, UiText.GrayTheme);
            AddThemeItem(themeMenu, ThemePreset.DarkBlue, UiText.DarkBlueTheme);
            AddThemeItem(themeMenu, ThemePreset.Custom, UiText.CustomTheme);
            themeMenu.DropDownItems.Add(new ToolStripSeparator());
            themeMenu.DropDownItems.Add(Item(UiText.CustomizeTheme, CustomizeTheme));
            settings.DropDownItems.Add(themeMenu);

            menu.Items.AddRange(new ToolStripItem[] { file, view, settings });
            MainMenuStrip = menu;
            Controls.Add(menu);
            FormClosing += (sender, args) => args.Cancel = !ConfirmDiscard();
            ActiveControl = document;
            HandleCreated += (sender, args) => palette.ApplyCaption(Handle);
            ApplyLanguage(language);
            ApplyTheme();
            ValidateText();
        }

        // Сохраняет ключ перевода для каждого пункта, чтобы переключать язык уже открытого окна.
        private ToolStripMenuItem MenuLabel(UiText label)
        {
            var item = new ToolStripMenuItem();
            menuLabels.Add(item, label);
            return item;
        }

        private ToolStripMenuItem Item(UiText label, Action action, Keys shortcut = Keys.None)
        {
            var item = MenuLabel(label);
            item.ShortcutKeys = shortcut;
            item.Click += (sender, args) => action();
            return item;
        }

        private void ApplyLanguage(UiLanguage selected)
        {
            language = selected;
            Thread.CurrentThread.CurrentCulture = language.Culture;
            foreach (var binding in menuLabels)
                binding.Key.Text = language.Text(binding.Value);
            foreach (ToolStripMenuItem item in languageItems)
                item.Checked = ReferenceEquals(item.Tag, language);
            RefreshTitle();
            RefreshStatus();
        }

        private void ChooseLanguage(UiLanguage selected)
        {
            ApplyLanguage(selected);
            try
            {
                selected.Save();
            }
            catch (IOException)
            {
                ShowError(language.Text(UiText.LanguageSaveFailed));
            }
            catch (UnauthorizedAccessException)
            {
                ShowError(language.Text(UiText.LanguageSaveFailed));
            }
        }

        private void AddThemeItem(ToolStripMenuItem menu, ThemePreset preset, UiText label)
        {
            ToolStripMenuItem item = Item(label, () => SelectTheme(preset));
            themeItems.Add(preset, item);
            menu.DropDownItems.Add(item);
        }

        // Согласует отметки в меню с выбранной темой и передаёт её палитру элементам окна.
        private void ApplyTheme()
        {
            foreach (var item in themeItems)
                item.Value.Checked = item.Key == themes.Selected;
            themeItems[ThemePreset.Custom].Enabled = themes.Custom != null;
            ApplyPalette(themes.Palette);
        }

        private void ApplyPalette(ThemePalette selected)
        {
            palette = selected;
            document.BackColor = palette[ThemeColor.EditorBackground];
            document.ForeColor = palette[ThemeColor.EditorText];
            document.ErrorColor = palette[ThemeColor.Error];
            document.Invalidate();
            lineNumbers.ApplyPalette(palette);
            status.BackColor = palette[ThemeColor.InterfaceBackground];
            MainMenuStrip.BackColor = palette[ThemeColor.InterfaceBackground];
            MainMenuStrip.Renderer = new ThemeMenuRenderer(palette);
            if (IsHandleCreated)
                palette.ApplyCaption(Handle);
            RefreshStatus();
        }

        private void SelectTheme(ThemePreset preset)
        {
            themes.Selected = preset;
            ApplyTheme();
            try
            {
                themes.Save(themePath);
            }
            catch (IOException)
            {
                ShowError(language.Text(UiText.ThemeSaveFailed));
            }
            catch (UnauthorizedAccessException)
            {
                ShowError(language.Text(UiText.ThemeSaveFailed));
            }
        }

        // Окно выбора показывает цвета сразу. Подтверждение сохраняет палитру, отмена возвращает выбранную ранее тему.
        private void CustomizeTheme()
        {
            using (var dialog = new ThemeDialog(language, themes.Palette, ApplyPalette))
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    themes.Custom = dialog.Palette;
                    SelectTheme(ThemePreset.Custom);
                }
                else
                {
                    ApplyPalette(themes.Palette);
                }
            }
        }

        // Один разбор даёт реплики для экспорта и координаты ошибок для рамок, номеров строк и строки состояния.
        private List<Reply> ValidateText()
        {
            List<Reply> replies;
            errors = DialogueScript.Parse(document.Text, out replies);
            document.ShowErrors(errors);
            lineNumbers.RefreshNumbers();
            RefreshTitle();
            RefreshStatus();
            return replies;
        }

        private void RefreshTitle()
        {
            string draftName = draftPath == null ? language.Text(UiText.Untitled) : Path.GetFileName(draftPath);
            Text = draftName + (document.Text == savedText ? "" : "*") + " — " + language.Text(UiText.AppTitle);
        }

        private void RefreshStatus()
        {
            if (errors.Count == 0)
            {
                status.ForeColor = palette[ThemeColor.InterfaceText];
                status.Text = language.Text(UiText.NoErrors);
                return;
            }

            int currentLine = document.LineAt(document.SelectionStart);
            SyntaxError error = errors.Find(item => item.Line == currentLine) ?? errors[0];
            status.ForeColor = palette[ThemeColor.Error];
            status.Text = language.Format(UiText.ErrorPosition, error.Line, error.Column, language.Text(error.Message));
        }

        // F8 выделяет ошибку текущей строки или первую в списке. Повторное нажатие на выделенной ошибке переходит к следующей.
        private void GoToError()
        {
            if (errors.Count == 0)
                return;

            int currentLine = document.LineAt(document.SelectionStart);
            int index = errors.FindIndex(item => item.Line == currentLine);
            if (index >= 0 && document.SelectionStart == errors[index].Offset && document.SelectionLength > 0)
                index = (index + 1) % errors.Count;
            SelectError(errors[Math.Max(0, index)]);
        }

        private void SelectError(SyntaxError error)
        {
            document.Focus();
            document.Select(error.Offset, Math.Min(error.Length, document.TextLength - error.Offset));
            document.ScrollToCaret();
            document.Invalidate();
            lineNumbers.Invalidate();
            RefreshStatus();
        }

        // При открытии или создании черновика задаёт новую точку отсчёта для изменений и очищает историю отмены.
        private void SetDraft(string path, string content)
        {
            draftPath = path;
            document.Text = content;
            savedText = document.Text;
            document.ClearUndo();
            RefreshTitle();
        }

        // Возвращает разрешение сменить документ или закрыть окно с учётом ответа пользователя и результата сохранения.
        private bool ConfirmDiscard()
        {
            if (document.Text == savedText)
                return true;

            DialogResult choice = MessageBox.Show(this, language.Text(UiText.SaveChanges),
                language.Text(UiText.AppTitle), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            return choice == DialogResult.No || (choice == DialogResult.Yes && SaveDraft(false));
        }

        private void OpenDraft()
        {
            if (!ConfirmDiscard())
                return;
            using (var dialog = new OpenFileDialog
            {
                Title = language.Text(UiText.OpenDraft),
                Filter = language.Text(UiText.DraftFilter) + " (*.txt)|*.txt|" + language.Text(UiText.AllFiles) + " (*.*)|*.*"
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                TryFileAction(() => SetDraft(dialog.FileName, File.ReadAllText(dialog.FileName, Utf8)));
            }
        }

        // Сохраняет редактируемый текст. Для нового черновика и команды «Сохранить как» запрашивает путь.
        private bool SaveDraft(bool saveAs)
        {
            string path = draftPath;
            if (path == null || saveAs)
            {
                using (var dialog = new SaveFileDialog
                {
                    Title = language.Text(UiText.SaveDraft),
                    Filter = language.Text(UiText.DraftFilter) + " (*.txt)|*.txt",
                    DefaultExt = "txt",
                    FileName = Path.GetFileName(path) ?? language.Text(UiText.DraftName)
                })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK)
                        return false;
                    path = dialog.FileName;
                }
            }
            if (string.Equals(Path.GetExtension(path), ".sqf", StringComparison.OrdinalIgnoreCase))
            {
                ShowError(language.Text(UiText.UseTxt));
                return false;
            }
            return TryFileAction(() =>
            {
                File.WriteAllText(path, document.Text, Utf8);
                draftPath = path;
                savedText = document.Text;
                RefreshTitle();
            });
        }

        // К выбору файла сцены переходим, когда черновик содержит хотя бы одну реплику и прошёл проверку.
        private void Export()
        {
            List<Reply> replies = ValidateText();
            if (errors.Count > 0)
            {
                SelectError(errors[0]);
                return;
            }
            if (replies.Count == 0)
            {
                ShowError(language.Text(UiText.EmptyDialogue));
                return;
            }

            string scenePath = ChooseScenePath();
            if (scenePath == null)
                return;

            string title = language.Text(UiText.ExportTitle);
            string folder = Path.GetDirectoryName(scenePath);
            string sceneName = Path.GetFileName(scenePath);
            string initPath = Path.Combine(folder, InitScriptName);
            string originalInit = null;
            string updatedInit = null;
            bool unrecognizedInit = false;
            if (!TryFileAction(() =>
            {
                try
                {
                    // Decode the original bytes directly so a UTF-8 BOM, if present, is preserved.
                    originalInit = Utf8.GetString(File.ReadAllBytes(initPath));
                    unrecognizedInit = !DialogueScript.TryUpdateInit(originalInit, gameStyle, out updatedInit);
                    if (unrecognizedInit || updatedInit == originalInit)
                        updatedInit = null;
                }
                catch (FileNotFoundException)
                {
                    updatedInit = DialogueScript.Init(gameStyle);
                }
                catch (DecoderFallbackException)
                {
                    unrecognizedInit = true;
                }
            }))
                return;

            if (updatedInit != null)
            {
                UiText question = originalInit == null ? UiText.CreateInit : UiText.UpdateInit;
                DialogResult choice = MessageBox.Show(this, language.Text(question), title,
                    MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (choice == DialogResult.Cancel)
                    return;
                if (choice == DialogResult.No)
                    updatedInit = null;
            }

            // Замена ранее экспортированной сцены требует отдельного подтверждения.
            bool replaceScene = File.Exists(scenePath);
            if (replaceScene && MessageBox.Show(this, language.Text(UiText.ReplaceFiles) + "\n" + sceneName, title,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                return;

            if (TryFileAction(() => WriteExport(scenePath, DialogueScript.Scene(replies), updatedInit, replaceScene, originalInit)))
            {
                string message = language.Format(UiText.ExportComplete, folder) + "\n\n" + sceneName;
                if (updatedInit != null)
                {
                    message += "\n" + InitScriptName;
                    if (originalInit != null)
                        message += "\n" + InitBackupPath;
                }
                if (unrecognizedInit)
                    message += "\n\n" + language.Text(UiText.UnrecognizedInit);
                MessageBox.Show(this, message,
                    title, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private string ChooseScenePath()
        {
            using (var dialog = new SaveFileDialog
            {
                Title = language.Text(UiText.SaveScene),
                Filter = language.Text(UiText.SceneFilter) + " (*.sqf)|*.sqf",
                FileName = "scene1.sqf",
                DefaultExt = "sqf",
                AddExtension = true,
                OverwritePrompt = false
            })
            {
                if (draftPath != null)
                    dialog.InitialDirectory = Path.GetDirectoryName(draftPath);
                while (dialog.ShowDialog(this) == DialogResult.OK)
                {
                    UiText? error = SceneNameError(Path.GetFileName(dialog.FileName));
                    if (!error.HasValue)
                        return dialog.FileName;
                    ShowError(language.Text(error.Value));
                }
                return null;
            }
        }

        // Имя init.sqf зарезервировано для запуска миссии. Файлу сцены нужно другое имя с расширением .sqf.
        private static UiText? SceneNameError(string name)
        {
            if (string.Equals(name, InitScriptName, StringComparison.OrdinalIgnoreCase))
                return UiText.ReservedSceneName;
            if (!string.Equals(Path.GetExtension(name), ".sqf", StringComparison.OrdinalIgnoreCase) ||
                string.IsNullOrWhiteSpace(Path.GetFileNameWithoutExtension(name)))
                return UiText.UseSqf;
            return null;
        }

        // Готовит файлы во временной папке рядом со сценой, затем устанавливает сцену и, при необходимости, init.sqf.
        private void WriteExport(string scenePath, string scene, string init, bool replaceScene, string originalInit)
        {
            string folder = Path.GetDirectoryName(scenePath);
            string initPath = Path.Combine(folder, InitScriptName);
            string stage = Path.Combine(folder, ".arma-dialogue-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            string newScene = Path.Combine(stage, "scene1.new");
            string newInit = Path.Combine(stage, "init.new");
            string oldScene = Path.Combine(stage, "scene1.bak");
            bool keepBackup = false;
            try
            {
                File.WriteAllText(newScene, scene, Utf8);
                if (init != null)
                    File.WriteAllText(newInit, init, Utf8);
                InstallFile(newScene, scenePath, oldScene, replaceScene);
                if (init == null)
                    return;

                try
                {
                    if (originalInit == null)
                    {
                        File.Move(newInit, initPath);
                    }
                    else
                    {
                        // Повторно сверяем init.sqf с прочитанной версией на случай правок во время выбора параметров экспорта.
                        if (Utf8.GetString(File.ReadAllBytes(initPath)) != originalInit)
                            throw new IOException(language.Text(UiText.InitChangedDuringExport));
                        string backup = Path.Combine(folder, InitBackupPath);
                        Directory.CreateDirectory(Path.GetDirectoryName(backup));
                        File.Replace(newInit, initPath, backup);
                    }
                }
                // Если запись init.sqf сорвалась, возвращаем прежнюю сцену или удаляем только что созданную.
                catch (Exception exportError)
                {
                    try
                    {
                        if (File.Exists(oldScene))
                            File.Replace(oldScene, scenePath, null);
                        else
                            File.Delete(scenePath);
                    }
                    catch (Exception rollbackError)
                    {
                        // При сбое восстановления оставляем рабочие файлы на диске и сообщаем пользователю путь.
                        keepBackup = true;
                        throw new IOException(language.Format(UiText.ExportRollbackFailed, Path.GetFileName(scenePath), stage) +
                            "\n" + exportError.Message + "\n" + rollbackError.Message, exportError);
                    }
                    throw;
                }
            }
            finally
            {
                if (!keepBackup)
                {
                    foreach (string path in new[] { newScene, newInit, oldScene })
                        File.Delete(path);
                    Directory.Delete(stage);
                }
            }
        }

        private static void InstallFile(string source, string destination, string backup, bool replace)
        {
            if (replace)
                File.Replace(source, destination, backup);
            else
                File.Move(source, destination);
        }

        // Показывает ошибки доступа, чтения, записи и кодировки в окне редактора. Прочие исключения передаются вызывающему коду.
        private bool TryFileAction(Action action)
        {
            try
            {
                action();
                return true;
            }
            catch (Exception exception)
            {
                if (!(exception is IOException || exception is UnauthorizedAccessException ||
                    exception is DecoderFallbackException || exception is EncoderFallbackException))
                    throw;
                UiText summary = exception is UnauthorizedAccessException ? UiText.AccessDenied : UiText.FileError;
                ShowError(language.Text(summary) + "\n\n" + exception.Message);
                return false;
            }
        }

        private void ShowError(string message)
        {
            MessageBox.Show(this, message, language.Text(UiText.AppTitle), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void ChooseEditorFont()
        {
            using (var dialog = new FontDialog { Font = document.Font, ShowEffects = false })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    ApplyEditorFont((Font)dialog.Font.Clone());
            }
        }

        // После замены освобождаем прежний шрифт, которым владела форма, и сохраняем выбор в профиле.
        private void ApplyEditorFont(Font font)
        {
            Font previous = editorFont;
            document.Font = font;
            editorFont = font;
            previous.Dispose();
            SaveAppearance();
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && editorFont != null)
            {
                editorFont.Dispose();
                editorFont = null;
            }
        }

        private void ChooseGameStyle()
        {
            using (var dialog = new GameStyleDialog(gameStyle, language, palette))
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    ApplyGameStyle(dialog.Style);
            }
        }

        private void ApplyGameStyle(GameStyle style)
        {
            gameStyle = style;
            SaveAppearance();
        }

        private void SaveAppearance()
        {
            TryFileAction(() => AppearanceSettings.Save(appearancePath, editorFont, gameStyle));
        }
    }

    // Окно редактирует размеры, цвета и паузу субтитров. Главное окно забирает значения после нажатия «ОК».
    internal sealed class GameStyleDialog : Form
    {
        private readonly NumericUpDown actorSize;
        private readonly NumericUpDown textSize;
        private readonly NumericUpDown pause;
        private readonly Button actorColor;
        private readonly Button textColor;

        internal GameStyleDialog(GameStyle style, UiLanguage language, ThemePalette palette)
        {
            Text = language.Text(UiText.GameSubtitles);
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

            actorSize = Number(GameStyle.MinSize, GameStyle.MaxSize, style.ActorSize);
            textSize = Number(GameStyle.MinSize, GameStyle.MaxSize, style.TextSize);
            pause = Number(GameStyle.MinPause, GameStyle.MaxPause, style.Pause);
            actorColor = ColorButton(style.ActorColor);
            textColor = ColorButton(style.TextColor);
            AddRow(grid, language.Text(UiText.ActorSize), actorSize);
            AddRow(grid, language.Text(UiText.ActorColor), actorColor);
            AddRow(grid, language.Text(UiText.ReplySize), textSize);
            AddRow(grid, language.Text(UiText.ReplyColor), textColor);
            AddRow(grid, language.Text(UiText.Pause), pause);

            var buttons = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right, WrapContents = false };
            AcceptButton = new Button { Text = language.Text(UiText.Ok), DialogResult = DialogResult.OK, AutoSize = true };
            CancelButton = new Button { Text = language.Text(UiText.Cancel), DialogResult = DialogResult.Cancel, AutoSize = true };
            buttons.Controls.Add((Control)AcceptButton);
            buttons.Controls.Add((Control)CancelButton);
            grid.RowCount++;
            grid.Controls.Add(buttons, 0, 5);
            grid.SetColumnSpan(buttons, 2);
            palette.StyleDialog(this);
            foreach (NumericUpDown input in new[] { actorSize, textSize, pause })
            {
                input.BackColor = palette[ThemeColor.EditorBackground];
                input.ForeColor = palette[ThemeColor.EditorText];
            }
        }

        internal GameStyle Style
        {
            get
            {
                return new GameStyle
                {
                    ActorSize = actorSize.Value,
                    TextSize = textSize.Value,
                    Pause = pause.Value,
                    ActorColor = actorColor.BackColor,
                    TextColor = textColor.BackColor
                };
            }
        }

        private static void AddRow(TableLayoutPanel grid, string label, Control field)
        {
            int row = grid.RowCount++;
            grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
            grid.Controls.Add(field, 1, row);
        }

        private static NumericUpDown Number(decimal minimum, decimal maximum, decimal value)
        {
            return new NumericUpDown { Minimum = minimum, Maximum = maximum, Value = value, DecimalPlaces = 2, Increment = 0.1m, Width = 100 };
        }

        private Button ColorButton(Color color)
        {
            var control = new Button { Width = 100, UseVisualStyleBackColor = false };
            SetColor(control, color);
            control.Click += (sender, args) =>
            {
                using (var dialog = new ColorDialog { Color = control.BackColor, FullOpen = true })
                {
                    if (dialog.ShowDialog(this) == DialogResult.OK)
                        SetColor(control, dialog.Color);
                }
            };
            return control;
        }

        private static void SetColor(Button button, Color color)
        {
            button.BackColor = color;
            button.ForeColor = color.GetBrightness() < 0.5 ? Color.White : Color.Black;
            button.Text = DialogueScript.HtmlColor(color);
        }
    }
}
