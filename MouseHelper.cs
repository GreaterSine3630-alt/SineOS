using System;
using System.Drawing;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;

namespace SineOS
{
    public static class MouseHelper
    {
        private static bool _prevLeft = false;
        private static bool _prevRight = false;

        public static int X { get; private set; }
        public static int Y { get; private set; }
        public static bool LeftDown { get; private set; }
        public static bool RightDown { get; private set; }
        public static bool MiddleDown { get; private set; }
        public static bool LeftClicked { get; private set; }
        public static bool RightClicked { get; private set; }
        public static int ScrollDelta { get; private set; }

        private static readonly byte[,] CursorBitmap =
        {
            { 1,0,0,0,0,0,0,0,0,0,0,0 },
            { 1,1,0,0,0,0,0,0,0,0,0,0 },
            { 1,2,1,0,0,0,0,0,0,0,0,0 },
            { 1,2,2,1,0,0,0,0,0,0,0,0 },
            { 1,2,2,2,1,0,0,0,0,0,0,0 },
            { 1,2,2,2,2,1,0,0,0,0,0,0 },
            { 1,2,2,2,2,2,1,0,0,0,0,0 },
            { 1,2,2,2,2,2,2,1,0,0,0,0 },
            { 1,2,2,2,2,2,2,2,1,0,0,0 },
            { 1,2,2,2,2,2,2,2,2,1,0,0 },
            { 1,2,2,2,2,2,2,2,2,2,1,0 },
            { 1,2,2,2,2,2,1,1,1,1,1,1 },
            { 1,2,2,1,2,2,1,0,0,0,0,0 },
            { 1,2,1,0,1,2,2,1,0,0,0,0 },
            { 1,1,0,0,1,2,2,1,0,0,0,0 },
            { 0,0,0,0,0,1,2,2,1,0,0,0 },
            { 0,0,0,0,0,1,2,2,1,0,0,0 },
            { 0,0,0,0,0,0,1,1,0,0,0,0 }
        };

        public static void Init(int screenW, int screenH) => Update(screenW, screenH);

        public static void Update(int screenW, int screenH)
        {
            try
            {
                X = Math.Max(0, Math.Min(screenW - 1, (int)MouseManager.X));
                Y = Math.Max(0, Math.Min(screenH - 1, (int)MouseManager.Y));
                LeftDown = MouseManager.LeftButton;
                RightDown = MouseManager.RightButton;
                MiddleDown = MouseManager.MiddleButton;
                ScrollDelta = MouseManager.ScrollDelta;
                if (ScrollDelta != 0) MouseManager.ResetScrollDelta();
            }
            catch
            {
                LeftDown = false; RightDown = false; MiddleDown = false; ScrollDelta = 0;
            }

            LeftClicked = LeftDown && !_prevLeft;
            RightClicked = RightDown && !_prevRight;
            _prevLeft = LeftDown;
            _prevRight = RightDown;
        }

        public static bool IsInside(int rx, int ry, int rw, int rh) => X >= rx && X < rx + rw && Y >= ry && Y < ry + rh;

        public static void DrawCursor(Canvas canvas)
        {
            int rows = CursorBitmap.GetLength(0), cols = CursorBitmap.GetLength(1);
            int w = (int)canvas.Width, h = (int)canvas.Height;

            for (int r = 0; r < rows; r++)
            {
                int py = Y + r;
                if (py >= h) break;
                for (int c = 0; c < cols; c++)
                {
                    byte px = CursorBitmap[r, c];
                    if (px == 0) continue;
                    int pxX = X + c;
                    if (pxX >= w) break;
                    canvas.DrawFilledRectangle(px == 1 ? Color.Black : Color.White, pxX, py, 1, 1);
                }
            }
        }
    }
}
