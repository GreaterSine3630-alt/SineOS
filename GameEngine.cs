using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;

namespace SineOS
{
    public class SpriteImage
    {
        public int Width { get; }
        public int Height { get; }
        public Color[,] Pixels { get; }

        public SpriteImage(int width, int height)
        {
            Width = width; Height = height; Pixels = new Color[height, width];
        }

        public static SpriteImage FromBmpBytes(byte[] data, Color? transparentKey = null)
        {
            if (data == null || data.Length < 54 || data[0] != 'B' || data[1] != 'M')
                throw new ArgumentException("Invalid BMP file.");

            int pixelOffset = BitConverter.ToInt32(data, 10);
            int width = BitConverter.ToInt32(data, 18);
            int rawHeight = BitConverter.ToInt32(data, 22);
            short bpp = BitConverter.ToInt16(data, 28);
            if (bpp != 24 && bpp != 32) throw new NotSupportedException("Only 24/32-bit BMPs supported.");

            bool topDown = rawHeight < 0;
            int height = Math.Abs(rawHeight), bytesPerPixel = bpp / 8;
            int rowStride = ((width * bytesPerPixel + 3) / 4) * 4;
            var img = new SpriteImage(width, height);

            for (int y = 0; y < height; y++)
            {
                int rowStart = pixelOffset + (topDown ? y : (height - 1 - y)) * rowStride;
                for (int x = 0; x < width; x++)
                {
                    int idx = rowStart + x * bytesPerPixel;
                    if (idx + bytesPerPixel > data.Length) break;
                    byte b = data[idx], g = data[idx + 1], r = data[idx + 2];
                    byte a = bytesPerPixel == 4 ? data[idx + 3] : (byte)255;
                    Color col = Color.FromArgb(a, r, g, b);
                    img.Pixels[y, x] = (a == 0 || (transparentKey.HasValue && col.R == transparentKey.Value.R && col.G == transparentKey.Value.G && col.B == transparentKey.Value.B))
                        ? Color.Transparent : col;
                }
            }
            return img;
        }

        public static SpriteImage FromPixelGrid(string[] rows, Dictionary<char, Color> palette)
        {
            int h = rows.Length, w = rows[0].Length;
            var img = new SpriteImage(w, h);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    char ch = x < rows[y].Length ? rows[y][x] : '.';
                    img.Pixels[y, x] = (ch != '.' && palette.TryGetValue(ch, out Color col)) ? col : Color.Transparent;
                }
            return img;
        }

        public void Draw(Canvas canvas, int destX, int destY, int scale = 1)
        {
            int sw = (int)canvas.Width, sh = (int)canvas.Height;
            for (int y = 0; y < Height; y++)
            {
                int py = destY + y * scale;
                if (py >= sh || py + scale <= 0) continue;
                for (int x = 0; x < Width; x++)
                {
                    Color col = Pixels[y, x];
                    if (col.A == 0) continue;
                    int px = destX + x * scale;
                    if (px >= sw || px + scale <= 0) continue;
                    canvas.DrawFilledRectangle(col, px, py, scale, scale);
                }
            }
        }
    }

    public class Sprite2D
    {
        public string Tag { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Vx { get; set; }
        public double Vy { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public Color Color { get; set; }
        public SpriteImage Image { get; set; }
        public int ImageScale { get; set; } = 1;
        public bool Active { get; set; } = true;

        public Sprite2D(double x, double y, int width, int height, Color color, string tag = "")
        {
            X = x; Y = y; Width = width; Height = height; Color = color; Tag = tag;
        }

        public void SetImage(SpriteImage image, int scale = 1)
        {
            Image = image; ImageScale = Math.Max(1, scale);
            Width = image.Width * ImageScale; Height = image.Height * ImageScale;
        }

        public void Move(double dt = 1.0) { X += Vx * dt; Y += Vy * dt; }

        public bool Overlaps(Sprite2D other)
        {
            return Active && other.Active && X < other.X + other.Width && X + Width > other.X && Y < other.Y + other.Height && Y + Height > other.Y;
        }

        public bool ContainsPoint(int px, int py) => Active && px >= X && px < X + Width && py >= Y && py < Y + Height;

        public void ClampToScreen(int screenW, int screenH, int topMargin = 0, int bottomMargin = 0)
        {
            if (X < 0) X = 0;
            if (Y < topMargin) Y = topMargin;
            if (X + Width > screenW) X = screenW - Width;
            if (Y + Height > screenH - bottomMargin) Y = screenH - bottomMargin - Height;
        }

        public void Draw(Canvas canvas, int camX = 0, int camY = 0)
        {
            if (!Active) return;
            if (Image != null) Image.Draw(canvas, (int)X - camX, (int)Y - camY, ImageScale);
            else canvas.DrawFilledRectangle(Color, (int)X - camX, (int)Y - camY, Width, Height);
        }
    }

    public class GameContext
    {
        public Canvas Canvas { get; }
        public Font Font { get; }
        public int Width { get; }
        public int Height { get; }
        public Random Rng { get; } = new Random();
        public List<Sprite2D> Entities { get; } = new List<Sprite2D>();
        public HashSet<ConsoleKey> KeysPressed { get; } = new HashSet<ConsoleKey>();
        public int CamX { get; set; } = 0;
        public int CamY { get; set; } = 0;
        public Color ClearColor { get; set; } = Color.Black;
        public bool QuitRequested { get; set; } = false;
        public bool ShowCursor { get; set; } = true;

        public int MouseX => MouseHelper.X;
        public int MouseY => MouseHelper.Y;
        public bool MouseLeftDown => MouseHelper.LeftDown;
        public bool MouseRightDown => MouseHelper.RightDown;
        public bool MouseLeftClicked => MouseHelper.LeftClicked;
        public bool MouseRightClicked => MouseHelper.RightClicked;

        public GameContext(Canvas canvas, Font font)
        {
            Canvas = canvas; Font = font; Width = (int)canvas.Width; Height = (int)canvas.Height;
        }

        public bool IsKeyDown(ConsoleKey key) => KeysPressed.Contains(key);

        public Sprite2D Spawn(double x, double y, int w, int h, Color color, string tag = "")
        {
            var s = new Sprite2D(x, y, w, h, color, tag);
            Entities.Add(s);
            return s;
        }

        public Sprite2D SpawnImage(double x, double y, SpriteImage image, int scale = 1, string tag = "")
        {
            var s = new Sprite2D(x, y, image.Width * scale, image.Height * scale, Color.White, tag);
            s.SetImage(image, scale);
            Entities.Add(s);
            return s;
        }

        public void DrawText(string text, int x, int y, Color? color = null) => Canvas.DrawString(text, Font, color ?? Color.White, x, y);

        public void DrawHudBar(string topText, string bottomText)
        {
            Canvas.DrawString(topText, Font, Color.White, 16, 12);
            Canvas.DrawString(bottomText, Font, Color.GreenYellow, 16, Height - 24);
        }

        public void PlaySfx(int freq, int ms) { try { Console.Beep(freq, ms); } catch { } }
    }

    public static class GameEngine
    {
        public static void Run(Action<GameContext> onInit, Action<GameContext> onUpdate, Action<GameContext> onDraw = null, int frameDelayMs = 20)
        {
            Canvas canvas = Canvas.GetFullScreen();
            Font font = PCScreenFont.DefaultFont;
            var ctx = new GameContext(canvas, font);

            MouseHelper.Init(ctx.Width, ctx.Height);
            onInit?.Invoke(ctx);

            while (!ctx.QuitRequested)
            {
                MouseHelper.Update(ctx.Width, ctx.Height);
                ctx.KeysPressed.Clear();
                while (Console.KeyAvailable)
                {
                    var key = Console.ReadKey(true).Key;
                    if (key == ConsoleKey.Escape) { ctx.QuitRequested = true; break; }
                    ctx.KeysPressed.Add(key);
                }
                if (ctx.QuitRequested) break;

                onUpdate?.Invoke(ctx);

                canvas.Clear(ctx.ClearColor);
                for (int i = 0; i < ctx.Entities.Count; i++) ctx.Entities[i].Draw(canvas, ctx.CamX, ctx.CamY);
                onDraw?.Invoke(ctx);
                if (ctx.ShowCursor) MouseHelper.DrawCursor(canvas);

                canvas.Display();
                Thread.Sleep(frameDelayMs);
            }
            Console.Clear();
        }

        public static void PlaySpaceDodgerDemo()
        {
            Sprite2D player = null;
            int score = 0, tick = 0;

            var shipImg = SpriteImage.FromPixelGrid(
                new[] { "....WW....", "...WCCW...", "...WCCW...", "..WCCCCW..", ".WWCCCCWW.", "WCCWCCWCCW", "W.WCCCCW.W", "..OO..OO..", "..YY..YY.." },
                new Dictionary<char, Color> { { 'W', Color.White }, { 'C', Color.Cyan }, { 'O', Color.Orange }, { 'Y', Color.Yellow } }
            );
            var asteroidImg = SpriteImage.FromPixelGrid(
                new[] { "..BBBB..", ".BBRRBB.", "BBRRRRBB", "BRRYYRRB", "BBRRRRBB", ".BBRRBB.", "..BBBB.." },
                new Dictionary<char, Color> { { 'B', Color.SaddleBrown }, { 'R', Color.OrangeRed }, { 'Y', Color.Gold } }
            );

            Run(
                onInit: ctx =>
                {
                    ctx.ClearColor = Color.FromArgb(10, 12, 24);
                    player = ctx.SpawnImage(ctx.Width / 2 - 20, ctx.Height - 80, shipImg, 4, "player");
                },
                onUpdate: ctx =>
                {
                    if (ctx.MouseLeftDown) player.X = ctx.MouseX - player.Width / 2;
                    if (ctx.IsKeyDown(ConsoleKey.A) || ctx.IsKeyDown(ConsoleKey.LeftArrow)) player.X -= 16;
                    if (ctx.IsKeyDown(ConsoleKey.D) || ctx.IsKeyDown(ConsoleKey.RightArrow)) player.X += 16;
                    player.ClampToScreen(ctx.Width, ctx.Height, 40, 35);

                    if (tick % 8 == 0)
                    {
                        var rock = ctx.SpawnImage(ctx.Rng.Next(10, ctx.Width - 40), 40, asteroidImg, 4, "rock");
                        rock.Vy = 6 + (score / 15);
                    }

                    for (int i = ctx.Entities.Count - 1; i >= 0; i--)
                    {
                        var e = ctx.Entities[i];
                        if (e.Tag != "rock") continue;
                        e.Move();
                        if (e.Overlaps(player)) { ctx.PlaySfx(180, 200); ctx.QuitRequested = true; }
                        else if (e.Y > ctx.Height) { ctx.Entities.RemoveAt(i); score++; if (score % 10 == 0) ctx.PlaySfx(660, 20); }
                    }
                    tick++;
                },
                onDraw: ctx => ctx.DrawHudBar("SPACE DODGER  |  Score: " + score, "[Mouse Hold / A / D / Arrows] Dodge  |  [ESC] Quit")
            );
            Gui.MessageBox("Game Over", "Space Dodger Final Score: " + score);
        }

        public static void PlayBreakoutDemo()
        {
            Sprite2D paddle = null, ball = null;
            int score = 0, bricksLeft = 0;

            Run(
                onInit: ctx =>
                {
                    ctx.ClearColor = Color.FromArgb(14, 18, 30);
                    paddle = ctx.Spawn(ctx.Width / 2 - 50, ctx.Height - 55, 100, 14, Color.Cyan, "paddle");
                    ball = ctx.Spawn(ctx.Width / 2 - 7, ctx.Height - 80, 14, 14, Color.White, "ball");
                    ball.Vx = 5; ball.Vy = -5;

                    Color[] rowColors = { Color.Crimson, Color.Orange, Color.Gold, Color.LimeGreen, Color.DeepSkyBlue };
                    int cols = 10, gap = 6, brickW = (ctx.Width - 60 - (cols - 1) * gap) / cols;
                    for (int r = 0; r < 5; r++)
                        for (int c = 0; c < cols; c++) { ctx.Spawn(30 + c * (brickW + gap), 50 + r * 24, brickW, 18, rowColors[r], "brick"); bricksLeft++; }
                },
                onUpdate: ctx =>
                {
                    if (ctx.MouseLeftDown) paddle.X = ctx.MouseX - paddle.Width / 2;
                    if (ctx.IsKeyDown(ConsoleKey.A) || ctx.IsKeyDown(ConsoleKey.LeftArrow)) paddle.X -= 18;
                    if (ctx.IsKeyDown(ConsoleKey.D) || ctx.IsKeyDown(ConsoleKey.RightArrow)) paddle.X += 18;
                    paddle.ClampToScreen(ctx.Width, ctx.Height, 40, 35);

                    ball.Move();
                    if (ball.X <= 0) { ball.X = 0; ball.Vx = Math.Abs(ball.Vx); ctx.PlaySfx(320, 15); }
                    if (ball.X + ball.Width >= ctx.Width) { ball.X = ctx.Width - ball.Width; ball.Vx = -Math.Abs(ball.Vx); ctx.PlaySfx(320, 15); }
                    if (ball.Y <= 40) { ball.Y = 40; ball.Vy = Math.Abs(ball.Vy); ctx.PlaySfx(320, 15); }
                    if (ball.Vy > 0 && ball.Overlaps(paddle)) { ball.Y = paddle.Y - ball.Height; ball.Vy = -Math.Abs(ball.Vy); ctx.PlaySfx(520, 20); }

                    for (int i = ctx.Entities.Count - 1; i >= 0; i--)
                    {
                        var e = ctx.Entities[i];
                        if (e.Tag == "brick" && e.Overlaps(ball)) { ctx.Entities.RemoveAt(i); ball.Vy = -ball.Vy; score += 10; bricksLeft--; ctx.PlaySfx(680, 20); break; }
                    }

                    if (ball.Y > ctx.Height || bricksLeft <= 0) { ctx.PlaySfx(bricksLeft <= 0 ? 880 : 180, 180); ctx.QuitRequested = true; }
                },
                onDraw: ctx => ctx.DrawHudBar("BREAKOUT  |  Score: " + score + "  |  Bricks: " + bricksLeft, "[Mouse Hold / A / D / Arrows] Move Paddle  |  [ESC] Quit"),
                frameDelayMs: 16
            );
            Gui.MessageBox(bricksLeft <= 0 ? "You Win!" : "Game Over", "Breakout Final Score: " + score);
        }
    }
}
