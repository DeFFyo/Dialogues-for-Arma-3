using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace ArmaDialogueEditor
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Editor());
        }
    }

    internal sealed class Editor : Form
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private readonly DialogueTextBox document;
        private readonly LineNumberMargin lineNumbers;
        private readonly Label status;
        private GameStyle gameStyle = new GameStyle();
        private string draftPath;
        private string savedText = "";
        private List<SyntaxError> errors = new List<SyntaxError>();

        internal Editor()
        {
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(800, 540);
            MinimumSize = new Size(420, 260);
            AutoScaleMode = AutoScaleMode.Dpi;

            document = new DialogueTextBox
            {
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 12),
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
            document.TextChanged += (sender, args) => ValidateText();
            document.SelectionChanged += (sender, args) => RefreshStatus();
            Controls.Add(document);
            Controls.Add(lineNumbers);
            Controls.Add(status);

            var menu = new MenuStrip();
            var file = new ToolStripMenuItem("Файл");
            file.DropDownItems.AddRange(new ToolStripItem[]
            {
                Item("Новый", () => { if (ConfirmDiscard()) SetDraft(null, ""); }, Keys.Control | Keys.N),
                Item("Открыть…", OpenDraft, Keys.Control | Keys.O),
                Item("Сохранить", () => SaveDraft(false), Keys.Control | Keys.S),
                Item("Сохранить как…", () => SaveDraft(true), Keys.Control | Keys.Shift | Keys.S),
                new ToolStripSeparator(),
                Item("Экспортировать SQF…", Export, Keys.Control | Keys.E),
                new ToolStripSeparator(),
                Item("Выход", Close)
            });

            var view = new ToolStripMenuItem("Вид");
            var wrap = new ToolStripMenuItem("Перенос по словам") { Checked = true, CheckOnClick = true };
            wrap.CheckedChanged += (sender, args) =>
            {
                document.WordWrap = wrap.Checked;
                document.Invalidate();
                lineNumbers.Invalidate();
            };
            view.DropDownItems.Add(wrap);
            view.DropDownItems.Add(Item("Перейти к ошибке", GoToError, Keys.F8));

            var settings = new ToolStripMenuItem("Настройки");
            settings.DropDownItems.Add(Item("Шрифт редактора…", ChooseEditorFont));
            settings.DropDownItems.Add(Item("Субтитры в игре…", ChooseGameStyle));

            menu.Items.AddRange(new ToolStripItem[] { file, view, settings });
            MainMenuStrip = menu;
            Controls.Add(menu);
            FormClosing += (sender, args) => args.Cancel = !ConfirmDiscard();
            ActiveControl = document;
            ValidateText();
        }

        private static ToolStripMenuItem Item(string label, Action action, Keys shortcut = Keys.None)
        {
            var item = new ToolStripMenuItem(label) { ShortcutKeys = shortcut };
            item.Click += (sender, args) => action();
            return item;
        }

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
            string draftName = draftPath == null ? "Без имени" : Path.GetFileName(draftPath);
            Text = draftName + (document.Text == savedText ? "" : "*") + " — Диалоги Arma 3";
        }

        private void RefreshStatus()
        {
            if (errors.Count == 0)
            {
                status.ForeColor = SystemColors.ControlText;
                status.Text = "Ошибок нет";
                return;
            }

            int currentLine = document.LineAt(document.SelectionStart);
            SyntaxError error = errors.Find(item => item.Line == currentLine) ?? errors[0];
            status.ForeColor = DialogueTextBox.ErrorColor;
            status.Text = string.Format("Строка {0}, столбец {1}. {2}", error.Line, error.Column, error.Message);
        }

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

        private void SetDraft(string path, string content)
        {
            draftPath = path;
            document.Text = content;
            savedText = document.Text;
            document.ClearUndo();
            RefreshTitle();
        }

        private bool ConfirmDiscard()
        {
            if (document.Text == savedText)
                return true;

            DialogResult choice = MessageBox.Show(this, "Сохранить изменения в черновике?",
                "Диалоги Arma 3", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            return choice == DialogResult.No || (choice == DialogResult.Yes && SaveDraft(false));
        }

        private void OpenDraft()
        {
            if (!ConfirmDiscard())
                return;
            using (var dialog = new OpenFileDialog { Filter = "Текстовый черновик (*.txt)|*.txt|Все файлы (*.*)|*.*" })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;
                TryFileAction(() => SetDraft(dialog.FileName, File.ReadAllText(dialog.FileName, Utf8)));
            }
        }

        private bool SaveDraft(bool saveAs)
        {
            string path = draftPath;
            if (path == null || saveAs)
            {
                using (var dialog = new SaveFileDialog
                {
                    Filter = "Текстовый черновик (*.txt)|*.txt",
                    DefaultExt = "txt",
                    FileName = Path.GetFileName(path) ?? "Диалог.txt"
                })
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK)
                        return false;
                    path = dialog.FileName;
                }
            }
            if (string.Equals(Path.GetExtension(path), ".sqf", StringComparison.OrdinalIgnoreCase))
            {
                ShowError("Для черновика выберите файл с расширением .txt.");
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
                ShowError("Добавьте хотя бы одну реплику.");
                return;
            }

            using (var dialog = new FolderBrowserDialog { Description = "Папка для scene1.sqf и init.sqf" })
            {
                if (draftPath != null)
                    dialog.SelectedPath = Path.GetDirectoryName(draftPath);
                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                string folder = dialog.SelectedPath;
                var existing = new List<string>();
                foreach (string name in new[] { "scene1.sqf", "init.sqf" })
                {
                    if (File.Exists(Path.Combine(folder, name)))
                        existing.Add(name);
                }
                if (existing.Count > 0 && MessageBox.Show(this,
                    "Заменить существующие файлы?\n" + string.Join(", ", existing),
                    "Экспорт SQF", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    return;

                if (TryFileAction(() => WriteExport(folder, DialogueScript.Scene(replies), DialogueScript.Init(gameStyle), existing)))
                    MessageBox.Show(this, "Сохранены scene1.sqf и init.sqf.\n" + folder,
                        "Экспорт SQF", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private static void WriteExport(string folder, string scene, string init, List<string> existing)
        {
            string scenePath = Path.Combine(folder, "scene1.sqf");
            string initPath = Path.Combine(folder, "init.sqf");
            string stage = Path.Combine(folder, ".arma-dialogue-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            string newScene = Path.Combine(stage, "scene1.new");
            string newInit = Path.Combine(stage, "init.new");
            string oldScene = Path.Combine(stage, "scene1.bak");
            string oldInit = Path.Combine(stage, "init.bak");
            bool keepBackup = false;
            try
            {
                File.WriteAllText(newScene, scene, Utf8);
                File.WriteAllText(newInit, init, Utf8);
                InstallFile(newScene, scenePath, oldScene, existing.Contains("scene1.sqf"));
                try
                {
                    InstallFile(newInit, initPath, oldInit, existing.Contains("init.sqf"));
                }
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
                        keepBackup = true;
                        throw new IOException(exportError.Message + "\nНе удалось вернуть предыдущий scene1.sqf. Рабочие файлы сохранены в " +
                            stage + "\n" + rollbackError.Message, exportError);
                    }
                    throw;
                }
            }
            finally
            {
                if (!keepBackup)
                {
                    foreach (string path in new[] { newScene, newInit, oldScene, oldInit })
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
                ShowError(exception.Message);
                return false;
            }
        }

        private void ShowError(string message)
        {
            MessageBox.Show(this, message, "Диалоги Arma 3", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private void ChooseEditorFont()
        {
            using (var dialog = new FontDialog { Font = document.Font, ShowEffects = false })
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    document.Font = dialog.Font;
            }
        }

        private void ChooseGameStyle()
        {
            using (var dialog = new GameStyleDialog(gameStyle))
            {
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    gameStyle = dialog.Style;
            }
        }
    }

    internal sealed class GameStyleDialog : Form
    {
        private readonly NumericUpDown actorSize;
        private readonly NumericUpDown textSize;
        private readonly NumericUpDown pause;
        private readonly Button actorColor;
        private readonly Button textColor;

        internal GameStyleDialog(GameStyle style)
        {
            Text = "Субтитры в игре";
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

            actorSize = Number(0.1m, 10m, style.ActorSize);
            textSize = Number(0.1m, 10m, style.TextSize);
            pause = Number(0.1m, 600m, style.Pause);
            actorColor = ColorButton(style.ActorColor);
            textColor = ColorButton(style.TextColor);
            AddRow(grid, "Размер имени актёра", actorSize);
            AddRow(grid, "Цвет имени актёра", actorColor);
            AddRow(grid, "Размер текста", textSize);
            AddRow(grid, "Цвет текста", textColor);
            AddRow(grid, "Пауза между репликами, сек.", pause);

            var buttons = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.Right, WrapContents = false };
            AcceptButton = new Button { Text = "ОК", DialogResult = DialogResult.OK, AutoSize = true };
            CancelButton = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel, AutoSize = true };
            buttons.Controls.Add((Control)AcceptButton);
            buttons.Controls.Add((Control)CancelButton);
            grid.RowCount++;
            grid.Controls.Add(buttons, 0, 5);
            grid.SetColumnSpan(buttons, 2);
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
