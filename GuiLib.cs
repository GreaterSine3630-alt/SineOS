using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;

namespace SineOS
{
    public class GuiTheme
    {
        public Color DesktopBg = Color.FromArgb(20, 28, 42);
        public Color WindowBg = Color.FromArgb(34, 44, 62);
        public Color TitleBarBg = Color.FromArgb(0, 120, 215);
        public Color TitleText = Color.White;
        public Color Border = Color.FromArgb(90, 120, 160);
        public Color ButtonBg = Color.FromArgb(52, 68, 94);
        public Color ButtonFocusBg = Color.FromArgb(0, 150, 240);
        public Color InputBg = Color.FromArgb(22, 28, 40);
        public Color Text = Color.White;
        public Color MutedText = Color.LightGray;
        public Color Accent = Color.GreenYellow;
    }

    public abstract class GuiWidget
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public bool Visible { get; set; } = true;
        public virtual bool CanFocus => false;

        public abstract void Draw(Canvas canvas, Font font, GuiTheme theme, bool focused);
        public virtual void OnActivate() { }
        public virtual void OnKeyPress(ConsoleKeyInfo key) { }
        public virtual void OnMouseUpdate() { }
    }

    public class GuiLabel : GuiWidget
    {
        public string Text { get; set; }
        public Color? CustomColor { get; set; }

        public GuiLabel(int x, int y, string text, Color? color = null)
        {
            X = x; Y = y; Text = text; CustomColor = color;
        }

        public override void Draw(Canvas canvas, Font font, GuiTheme theme, bool focused)
        {
            if (Visible) canvas.DrawString(Text, font, CustomColor ?? theme.Text, X, Y);
        }
    }

    public class GuiButton : GuiWidget
    {
        public string Text { get; set; }
        public Action OnClick { get; set; }
        public override bool CanFocus => true;
        public bool IsHovered => MouseHelper.IsInside(X, Y, Width, Height);

        public GuiButton(int x, int y, int width, int height, string text, Action onClick = null)
        {
            X = x; Y = y; Width = width; Height = height; Text = text; OnClick = onClick;
        }

        public void Update()
        {
            if (Visible && IsHovered && MouseHelper.LeftClicked)
            {
                try { Console.Beep(620, 25); } catch { }
                OnActivate();
            }
        }

        public override void Draw(Canvas canvas, Font font, GuiTheme theme, bool focused)
        {
            if (!Visible) return;
            canvas.DrawFilledRectangle(focused ? theme.ButtonFocusBg : theme.ButtonBg, X, Y, Width, Height);
            canvas.DrawRectangle(focused ? Color.White : theme.Border, X, Y, Width, Height);

            int textW = Text.Length * font.Width;
            int tx = X + Math.Max(6, (Width - textW) / 2);
            int ty = Y + Math.Max(2, (Height - font.Height) / 2);
            canvas.DrawString(Text, font, theme.Text, tx, ty);
        }

        public override void OnActivate() => OnClick?.Invoke();
    }

    public class GuiProgressBar : GuiWidget
    {
        public int Value { get; set; }
        public int Max { get; set; } = 100;
        public Color FillColor { get; set; } = Color.LimeGreen;

        public GuiProgressBar(int x, int y, int width, int height, int value = 0, int max = 100)
        {
            X = x; Y = y; Width = width; Height = height; Value = value; Max = Math.Max(1, max);
        }

        public override void Draw(Canvas canvas, Font font, GuiTheme theme, bool focused)
        {
            if (!Visible) return;
            canvas.DrawFilledRectangle(theme.InputBg, X, Y, Width, Height);
            int clamped = Math.Max(0, Math.Min(Value, Max));
            int fillW = ((Width - 4) * clamped) / Max;
            if (fillW > 0) canvas.DrawFilledRectangle(FillColor, X + 2, Y + 2, fillW, Height - 4);
            canvas.DrawRectangle(theme.Border, X, Y, Width, Height);
        }
    }

    public class GuiTextBox : GuiWidget
    {
        public string Text { get; set; }
        public string Placeholder { get; set; }
        public int MaxLength { get; set; } = 32;
        public Action<string> OnSubmit { get; set; }
        public override bool CanFocus => true;

        public GuiTextBox(int x, int y, int width, int height, string initialText = "", string placeholder = "Type here...")
        {
            X = x; Y = y; Width = width; Height = height; Text = initialText; Placeholder = placeholder;
        }

        public override void Draw(Canvas canvas, Font font, GuiTheme theme, bool focused)
        {
            if (!Visible) return;
            canvas.DrawFilledRectangle(theme.InputBg, X, Y, Width, Height);
            canvas.DrawRectangle(focused ? theme.ButtonFocusBg : theme.Border, X, Y, Width, Height);

            int ty = Y + Math.Max(2, (Height - font.Height) / 2);
            if (string.IsNullOrEmpty(Text) && !focused)
                canvas.DrawString(Placeholder, font, theme.MutedText, X + 8, ty);
            else
            {
                string display = focused ? Text + "_" : Text;
                int maxChars = Math.Max(1, (Width - 16) / font.Width);
                if (display.Length > maxChars) display = display.Substring(display.Length - maxChars);
                canvas.DrawString(display, font, theme.Text, X + 8, ty);
            }
        }

        public override void OnKeyPress(ConsoleKeyInfo key)
        {
            if (key.Key == ConsoleKey.Backspace && Text.Length > 0) Text = Text.Substring(0, Text.Length - 1);
            else if (key.Key == ConsoleKey.Enter) OnSubmit?.Invoke(Text);
            else if (!char.IsControl(key.KeyChar) && Text.Length < MaxLength) Text += key.KeyChar;
        }
    }

    public class GuiCheckBox : GuiWidget
    {
        public string Label { get; set; }
        public bool Checked { get; set; }
        public Action<bool> OnChanged { get; set; }
        public override bool CanFocus => true;

        public GuiCheckBox(int x, int y, string label, bool isChecked = false, Action<bool> onChanged = null)
        {
            X = x; Y = y; Label = label; Checked = isChecked; OnChanged = onChanged;
            Width = 24 + label.Length * 8; Height = 22;
        }

        public override void Draw(Canvas canvas, Font font, GuiTheme theme, bool focused)
        {
            if (!Visible) return;
            canvas.DrawFilledRectangle(theme.InputBg, X, Y + 1, 18, 18);
            canvas.DrawRectangle(focused ? Color.White : theme.Border, X, Y + 1, 18, 18);
            if (Checked) canvas.DrawFilledRectangle(theme.Accent, X + 4, Y + 5, 10, 10);
            canvas.DrawString(Label, font, focused ? theme.Accent : theme.Text, X + 26, Y + 2);
        }

        public override void OnActivate()
        {
            Checked = !Checked;
            OnChanged?.Invoke(Checked);
        }
    }

    public class GuiCanvasBox : GuiWidget
    {
        public Color BackgroundColor { get; set; } = Color.Black;
        public Action<Canvas, int, int, int, int> OnPaint { get; set; }
        public Action<int, int, bool, bool> OnMouseInteract { get; set; }

        public GuiCanvasBox(int x, int y, int width, int height)
        {
            X = x; Y = y; Width = width; Height = height;
        }

        public override void OnMouseUpdate()
        {
            if (Visible && MouseHelper.IsInside(X, Y, Width, Height) && (MouseHelper.LeftDown || MouseHelper.RightDown))
                OnMouseInteract?.Invoke(MouseHelper.X - X, MouseHelper.Y - Y, MouseHelper.LeftDown, MouseHelper.RightDown);
        }

        public override void Draw(Canvas canvas, Font font, GuiTheme theme, bool focused)
        {
            if (!Visible) return;
            canvas.DrawFilledRectangle(BackgroundColor, X, Y, Width, Height);
            OnPaint?.Invoke(canvas, X, Y, Width, Height);
            canvas.DrawRectangle(theme.Border, X, Y, Width, Height);
        }
    }

    public class GuiWindow
    {
        public string Title { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public List<GuiWidget> Widgets { get; } = new List<GuiWidget>();
        public GuiTheme Theme { get; set; } = new GuiTheme();
        public bool CloseRequested { get; set; } = false;

        public GuiWindow(string title, int x, int y, int width, int height)
        {
            Title = title; X = x; Y = y; Width = width; Height = height;
        }

        public T Add<T>(T widget) where T : GuiWidget
        {
            widget.X += X;
            widget.Y += Y + 32;
            Widgets.Add(widget);
            return widget;
        }

        public void ShowModal()
        {
            Canvas canvas = Canvas.GetFullScreen();
            Font font = PCScreenFont.DefaultFont;
            int screenW = (int)canvas.Width, screenH = (int)canvas.Height;
            MouseHelper.Init(screenW, screenH);
            CloseRequested = false;

            List<int> focusable = new List<int>();
            for (int i = 0; i < Widgets.Count; i++)
                if (Widgets[i].CanFocus && Widgets[i].Visible) focusable.Add(i);

            int focusIdx = 0;

            while (!CloseRequested)
            {
                MouseHelper.Update(screenW, screenH);
                for (int i = 0; i < Widgets.Count; i++) Widgets[i].OnMouseUpdate();

                for (int i = 0; i < focusable.Count; i++)
                {
                    var w = Widgets[focusable[i]];
                    if (MouseHelper.IsInside(w.X, w.Y, w.Width, w.Height))
                    {
                        if (MouseHelper.LeftClicked)
                        {
                            focusIdx = i;
                            if (!(w is GuiTextBox)) { try { Console.Beep(620, 25); } catch { } w.OnActivate(); }
                        }
                        else if (!(w is GuiTextBox)) focusIdx = i;
                    }
                }

                while (Console.KeyAvailable)
                {
                    var keyInfo = Console.ReadKey(true);
                    var key = keyInfo.Key;
                    GuiWidget active = focusable.Count > 0 ? Widgets[focusable[focusIdx]] : null;

                    if (key == ConsoleKey.Escape) CloseRequested = true;
                    else if (key == ConsoleKey.Tab && focusable.Count > 0) focusIdx = (focusIdx + 1) % focusable.Count;
                    else if (active is GuiTextBox tb) tb.OnKeyPress(keyInfo);
                    else if (focusable.Count > 0)
                    {
                        if (key == ConsoleKey.UpArrow || key == ConsoleKey.LeftArrow) focusIdx = (focusIdx - 1 + focusable.Count) % focusable.Count;
                        else if (key == ConsoleKey.DownArrow || key == ConsoleKey.RightArrow) focusIdx = (focusIdx + 1) % focusable.Count;
                        else if (key == ConsoleKey.Enter || key == ConsoleKey.Spacebar) { try { Console.Beep(620, 25); } catch { } active.OnActivate(); }
                    }
                }

                canvas.Clear(Theme.DesktopBg);
                canvas.DrawFilledRectangle(Color.FromArgb(10, 14, 22), X + 6, Y + 6, Width, Height);
                canvas.DrawFilledRectangle(Theme.WindowBg, X, Y, Width, Height);
                canvas.DrawFilledRectangle(Theme.TitleBarBg, X, Y, Width, 28);
                canvas.DrawRectangle(Theme.Border, X, Y, Width, Height);
                canvas.DrawString(Title, font, Theme.TitleText, X + 10, Y + 6);
                canvas.DrawString("[Mouse] Click & Draw  |  [Tab/Arrows] Focus  |  [ESC] Close", font, Theme.Accent, 16, screenH - 24);

                int activeWidgetIndex = focusable.Count > 0 ? focusable[focusIdx] : -1;
                for (int i = 0; i < Widgets.Count; i++) Widgets[i].Draw(canvas, font, Theme, i == activeWidgetIndex);

                MouseHelper.DrawCursor(canvas);
                canvas.Display();
                Thread.Sleep(16);
            }
            Console.Clear();
        }
    }

    public static class Gui
    {
        public static void MessageBox(string title, string message)
        {
            Canvas canvas = Canvas.GetFullScreen();
            int w = Math.Min(520, (int)canvas.Width - 60), h = 150;
            var win = new GuiWindow(title, ((int)canvas.Width - w) / 2, ((int)canvas.Height - h) / 2, w, h);
            win.Add(new GuiLabel(16, 16, message));
            win.Add(new GuiButton((w - 110) / 2, 65, 110, 32, "OK", () => win.CloseRequested = true));
            win.ShowModal();
        }

        public static int ShowMenu(string title, string[] options)
        {
            Canvas canvas = Canvas.GetFullScreen();
            int w = Math.Min(420, (int)canvas.Width - 60), h = 65 + options.Length * 40;
            int selected = -1;
            var win = new GuiWindow(title, ((int)canvas.Width - w) / 2, Math.Max(30, ((int)canvas.Height - h) / 2), w, h);

            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                win.Add(new GuiButton(20, 12 + i * 38, w - 40, 32, options[i], () => { selected = index; win.CloseRequested = true; }));
            }
            win.ShowModal();
            return selected;
        }

        public static void RunPaintDemo() => RunPaintApp();

        public static void RunPaintApp()
        {
            Canvas canvas = Canvas.GetFullScreen();
            int w = Math.Min(640, (int)canvas.Width - 40), h = Math.Min(440, (int)canvas.Height - 50);
            const int gridCols = 48, gridRows = 28;
            Color[,] pixels = new Color[gridRows, gridCols];
            Color brush = Color.Cyan;

            void ClearGrid()
            {
                for (int r = 0; r < gridRows; r++)
                    for (int c = 0; c < gridCols; c++) pixels[r, c] = Color.FromArgb(18, 22, 30);
            }
            ClearGrid();

            var win = new GuiWindow("SineOS Mouse Paint (Left: Draw | Right: Erase)", ((int)canvas.Width - w) / 2, ((int)canvas.Height - h) / 2, w, h);
            var colorLbl = win.Add(new GuiLabel(16, 10, "Brush: Cyan", Color.Cyan));

            Color[] palette = { Color.Cyan, Color.LimeGreen, Color.Yellow, Color.OrangeRed, Color.Magenta, Color.White };
            string[] names = { "Cyan", "Green", "Yellow", "Red", "Pink", "White" };
            for (int i = 0; i < palette.Length; i++)
            {
                Color c = palette[i]; string n = names[i];
                win.Add(new GuiButton(140 + i * 68, 6, 62, 24, n, () => { brush = c; colorLbl.Text = "Brush: " + n; colorLbl.CustomColor = c; }));
            }

            win.Add(new GuiButton(w - 150, 6, 65, 24, "Clear", ClearGrid));
            win.Add(new GuiButton(w - 78, 6, 62, 24, "Exit", () => win.CloseRequested = true));

            int boxW = w - 32, boxH = h - 84;
            var box = win.Add(new GuiCanvasBox(16, 38, boxW, boxH));
            box.OnMouseInteract = (mx, my, left, right) =>
            {
                int col = (mx * gridCols) / boxW, row = (my * gridRows) / boxH;
                if (col >= 0 && col < gridCols && row >= 0 && row < gridRows)
                    pixels[row, col] = right ? Color.FromArgb(18, 22, 30) : brush;
            };
            box.OnPaint = (c, bx, by, bw, bh) =>
            {
                int cw = bw / gridCols, ch = bh / gridRows;
                for (int r = 0; r < gridRows; r++)
                    for (int col = 0; col < gridCols; col++) c.DrawFilledRectangle(pixels[r, col], bx + col * cw, by + r * ch, cw, ch);
            };
            win.ShowModal();
        }

        public static void RunDemoApp()
        {
            Canvas canvas = Canvas.GetFullScreen();
            int w = Math.Min(480, (int)canvas.Width - 60), h = 280;
            var win = new GuiWindow("SineOS GUI Widget Showcase", ((int)canvas.Width - w) / 2, ((int)canvas.Height - h) / 2, w, h);
            var greeting = win.Add(new GuiLabel(16, 12, "Enter your name below:"));
            var nameBox = win.Add(new GuiTextBox(16, 36, w - 32, 30, "", "Click or Tab here to type..."));
            var soundChk = win.Add(new GuiCheckBox(16, 78, "Play beep on greet", true));
            var bar = win.Add(new GuiProgressBar(16, 112, w - 32, 22, 50, 100));

            win.Add(new GuiButton(16, 150, 140, 34, "Greet Me", () =>
            {
                greeting.Text = "Hello, " + (string.IsNullOrWhiteSpace(nameBox.Text) ? "User" : nameBox.Text) + "!";
                bar.Value = Math.Min(100, bar.Value + 25);
                if (soundChk.Checked) { try { Console.Beep(784, 60); } catch { } }
            }));
            win.Add(new GuiButton(170, 150, 130, 34, "Open Paint", () => RunPaintApp()));
            win.Add(new GuiButton(w - 116, 150, 100, 34, "Close", () => win.CloseRequested = true));
            win.ShowModal();
        }
    }
}
