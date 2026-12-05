using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ArmaDialogueEditor
{
    // Поле черновика хранит позиции начал строк и использует их для навигации и отрисовки ошибок.
    internal sealed class DialogueTextBox : RichTextBox
    {
        internal Color ErrorColor { get; set; }

        private readonly List<int> lineStarts = new List<int> { 0 };
        private readonly HashSet<int> errorLines = new HashSet<int>();

        internal int LineCount { get { return lineStarts.Count; } }

        protected override void OnHandleCreated(EventArgs e)
        {
            const int SetTextMode = 0x0459;
            const int PlainTextWithUndo = 1 | 8;
            // Use one format for the entire draft so theme colors never become undo entries.
            SendMessage(Handle, SetTextMode, new IntPtr(PlainTextWithUndo), IntPtr.Zero);
            base.OnHandleCreated(e);
        }

        internal void SetWordWrap(bool wrap)
        {
            // WinForms attempts to restore RTF when changing WordWrap recreates the native control.
            string draft = Text;
            int selectionStart = SelectionStart;
            int selectionLength = SelectionLength;
            WordWrap = wrap;
            if (Text != draft)
                Text = draft;
            Select(selectionStart, selectionLength);
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

        // Перестраиваем индекс до вызова обработчиков TextChanged, чтобы проверка видела актуальные номера строк.
        protected override void OnTextChanged(EventArgs e)
        {
            string source = Text;
            lineStarts.Clear();
            lineStarts.Add(0);
            for (int i = 0; i < source.Length; i++)
            {
                if (source[i] == '\n')
                    lineStarts.Add(i + 1);
            }
            base.OnTextChanged(e);
        }

        internal void ShowErrors(List<SyntaxError> errors)
        {
            errorLines.Clear();
            foreach (SyntaxError error in errors)
                errorLines.Add(error.Line);
            Invalidate();
        }

        internal bool IsErrorLine(int lineNumber)
        {
            return errorLines.Contains(lineNumber);
        }

        // При точном совпадении индекс переводится в номер строки. Иначе позиция вставки уже равна номеру содержащей строки.
        internal int LineAt(int characterIndex)
        {
            int index = lineStarts.BinarySearch(characterIndex);
            return index >= 0 ? index + 1 : ~index;
        }

        // Передаёт номер и вертикальные границы каждой видимой логической строки с учётом переноса по словам.
        internal void VisitVisibleLines(Action<int, int, int> visit)
        {
            if (!IsHandleCreated || ClientSize.Height <= 0)
                return;

            int first = Math.Max(0, LineAt(GetCharIndexFromPosition(new Point(1, 0))) - 1);
            int top = GetPositionFromCharIndex(lineStarts[first]).Y;
            for (int line = first; line < lineStarts.Count && top < ClientSize.Height; line++)
            {
                bool last = line + 1 == lineStarts.Count;
                int bottom = last
                    ? GetPositionFromCharIndex(TextLength).Y + Font.Height
                    : GetPositionFromCharIndex(lineStarts[line + 1]).Y;

                if (bottom > 0)
                    visit(line + 1, top, bottom);
                top = bottom;
            }
        }

        protected override void OnVScroll(EventArgs e)
        {
            base.OnVScroll(e);
            if (errorLines.Count != 0)
                Invalidate();
        }

        protected override void OnHScroll(EventArgs e)
        {
            base.OnHScroll(e);
            if (errorLines.Count != 0)
                Invalidate();
        }

        protected override void WndProc(ref Message message)
        {
            const int PaintMessage = 0x000F;
            base.WndProc(ref message);
            if (message.Msg != PaintMessage || errorLines.Count == 0 || ClientSize.Width < 2)
                return;

            // Draw the outline over the native control without changing text formatting or undo.
            using (var graphics = Graphics.FromHwnd(Handle))
            using (var pen = new Pen(ErrorColor))
            {
                VisitVisibleLines((line, top, bottom) =>
                {
                    if (IsErrorLine(line))
                    {
                        int firstRow = Math.Max(0, top);
                        int lastRow = Math.Min(ClientSize.Height, bottom);
                        if (top >= 0)
                            graphics.DrawLine(pen, 0, top, ClientSize.Width - 1, top);
                        if (bottom <= ClientSize.Height)
                            graphics.DrawLine(pen, 0, bottom - 1, ClientSize.Width - 1, bottom - 1);
                        graphics.DrawLine(pen, 0, firstRow, 0, lastRow - 1);
                        graphics.DrawLine(pen, ClientSize.Width - 1, firstRow, ClientSize.Width - 1, lastRow - 1);
                    }
                });
            }
        }
    }

    // Левая полоса рисует номера по координатам текстового поля, чтобы они совпадали с репликами при прокрутке.
    internal sealed class LineNumberMargin : Control
    {
        private readonly DialogueTextBox document;
        private Color errorBackground;
        private Color border;

        internal LineNumberMargin(DialogueTextBox document)
        {
            this.document = document;
            Dock = DockStyle.Left;
            BackColor = SystemColors.Control;
            ForeColor = SystemColors.ControlDarkDark;
            TabStop = false;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            document.VScroll += (sender, args) => Invalidate();
            document.SizeChanged += (sender, args) => Invalidate();
            document.FontChanged += (sender, args) => RefreshNumbers();
            RefreshNumbers();
        }

        // Ширину полосы задаёт ширина самого большого номера в текущем шрифте.
        internal void RefreshNumbers()
        {
            int width = TextRenderer.MeasureText(document.LineCount.ToString(), document.Font).Width + 12;
            Width = Math.Max(32, width);
            Invalidate();
        }

        internal void ApplyPalette(ThemePalette palette)
        {
            BackColor = palette[ThemeColor.InterfaceBackground];
            ForeColor = palette[ThemeColor.InterfaceText];
            errorBackground = palette.ErrorBackground;
            border = palette.InterfaceBorder;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var highlight = new SolidBrush(errorBackground))
            using (var borderPen = new Pen(border))
            {
                document.VisitVisibleLines((line, top, bottom) =>
                {
                    bool error = document.IsErrorLine(line);
                    if (error)
                        e.Graphics.FillRectangle(highlight, 0, top, Width, bottom - top);
                    if (top > -document.Font.Height)
                        TextRenderer.DrawText(e.Graphics, line.ToString(), document.Font,
                            new Rectangle(0, top, Width - 5, document.Font.Height),
                            error ? document.ErrorColor : ForeColor,
                            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                });
                e.Graphics.DrawLine(borderPen, Width - 1, 0, Width - 1, Height);
            }
        }
    }
}
