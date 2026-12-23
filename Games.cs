using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using Sys = Cosmos.Kernel.System;

namespace SineOS
{
    public static class Games
    {
        private static void BeepSafe(int freq, int ms)
        {
            try { Console.Beep(freq, ms); } catch { }
        }

        // =========================================================================
        // 1. GRAPHICAL PONG (1P & 2P)
        // =========================================================================
        public static void PlayPong(bool twoPlayer, int targetScore)
        {
            Sys.Graphics.Canvas canvas = Sys.Graphics.Canvas.GetFullScreen();
            int w = (int)canvas.Width, h = (int)canvas.Height;
            int pW = 14, pH = 95, margin = 30, top = 55, bot = h - 20;
            int p1Y = top + (bot - top - pH) / 2, p2Y = p1Y;
            int bSize = 14, bX = w / 2, bY = h / 2, bVx = 6, bVy = 4;
            int s1 = 0, s2 = 0;

            while (s1 < targetScore && s2 < targetScore)
            {
                while (Console.KeyAvailable)
                {
                    var k = Console.ReadKey(true).Key;
                    if (k == ConsoleKey.Escape) { Console.Clear(); return; }
                    if (k == ConsoleKey.W) p1Y = Math.Max(top + 4, p1Y - 28);
                    if (k == ConsoleKey.S) p1Y = Math.Min(bot - pH - 4, p1Y + 28);
                    if (k == ConsoleKey.UpArrow)
                    {
                        if (twoPlayer) p2Y = Math.Max(top + 4, p2Y - 28);
                        else p1Y = Math.Max(top + 4, p1Y - 28);
                    }
                    if (k == ConsoleKey.DownArrow)
                    {
                        if (twoPlayer) p2Y = Math.Min(bot - pH - 4, p2Y + 28);
                        else p1Y = Math.Min(bot - pH - 4, p1Y + 28);
                    }
                }

                if (!twoPlayer)
                {
                    int center = p2Y + pH / 2;
                    if (center < bY - 8) p2Y = Math.Min(bot - pH - 4, p2Y + 4);
                    else if (center > bY + 8) p2Y = Math.Max(top + 4, p2Y - 4);
                }

                bX += bVx; bY += bVy;
                if (bY <= top + 4) { bY = top + 4; bVy = Math.Abs(bVy); BeepSafe(320, 15); }
                if (bY + bSize >= bot - 4) { bY = bot - 4 - bSize; bVy = -Math.Abs(bVy); BeepSafe(320, 15); }

                if (bVx < 0 && bX <= margin + pW && bX + bSize >= margin && bY + bSize >= p1Y && bY <= p1Y + pH)
                { bX = margin + pW; bVx = Math.Abs(bVx); BeepSafe(520, 20); }

                if (bVx > 0 && bX + bSize >= w - margin - pW && bX <= w - margin && bY + bSize >= p2Y && bY <= p2Y + pH)
                { bX = w - margin - pW - bSize; bVx = -Math.Abs(bVx); BeepSafe(440, 20); }

                if (bX < 0) { s2++; BeepSafe(200, 120); bX = w / 2; bY = h / 2; bVx = 6; }
                if (bX > w) { s1++; BeepSafe(740, 120); bX = w / 2; bY = h / 2; bVx = -6; }

                canvas.Clear(Color.Black);
                canvas.DrawFilledRectangle(Color.DimGray, margin, top, w - margin * 2, 3);
                canvas.DrawFilledRectangle(Color.DimGray, margin, bot, w - margin * 2, 3);
                for (int y = top + 10; y < bot - 10; y += 28)
                    canvas.DrawFilledRectangle(Color.FromArgb(60, 60, 75), w / 2 - 2, y, 4, 14);

                for (int i = 0; i < targetScore; i++)
                {
                    canvas.DrawFilledRectangle(i < s1 ? Color.Cyan : Color.FromArgb(35, 45, 55), margin + i * 22, 18, 16, 22);
                    canvas.DrawFilledRectangle(i < s2 ? Color.Orange : Color.FromArgb(55, 40, 35), w - margin - (i + 1) * 22, 18, 16, 22);
                }

                canvas.DrawFilledRectangle(Color.Cyan, margin, p1Y, pW, pH);
                canvas.DrawFilledRectangle(Color.Orange, w - margin - pW, p2Y, pW, pH);
                canvas.DrawFilledRectangle(Color.White, bX, bY, bSize, bSize);
                canvas.Display();
                Thread.Sleep(16);
            }

            Console.Clear();
            Console.WriteLine($"Pong Over! P1: {s1} | {(twoPlayer ? "P2" : "CPU")}: {s2}\n");
        }

        // =========================================================================
        // 2. GRAPHICAL PAC-MAN
        // =========================================================================
        public static void PlayPacman()
        {
            Sys.Graphics.Canvas canvas = Sys.Graphics.Canvas.GetFullScreen();
            string[] map =
            {
                "###################",
                "#........#........#",
                "#.###.##.#.##.###.#",
                "#o###.##.#.##.###o#",
                "#.................#",
                "#.###.#.###.#.###.#",
                "#.....#..#..#.....#",
                "#####.## # ##.#####",
                "#........G........#",
                "#.###.#######.###.#",
                "#o..#....P....#..o#",
                "###.#.#.###.#.#.###",
                "#.....#..#..#.....#",
                "###################"
            };

            int rows = map.Length, cols = map[0].Length;
            char[,] grid = new char[rows, cols];
            int px = 9, py = 10, gx = 9, gy = 8, dx = 0, dy = 0, dots = 0, score = 0, power = 0;

            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    grid[r, c] = map[r][c];
                    if (grid[r, c] == '.' || grid[r, c] == 'o') dots++;
                    if (grid[r, c] == 'P') { px = c; py = r; grid[r, c] = ' '; }
                    if (grid[r, c] == 'G') { gx = c; gy = r; grid[r, c] = ' '; }
                }

            int tile = Math.Min((int)canvas.Width / (cols + 2), ((int)canvas.Height - 50) / (rows + 2));
            int offX = ((int)canvas.Width - cols * tile) / 2;
            int offY = 45;
            Random rng = new Random();
            int tick = 0;

            while (dots > 0)
            {
                while (Console.KeyAvailable)
                {
                    var k = Console.ReadKey(true).Key;
                    if (k == ConsoleKey.Escape) { Console.Clear(); return; }
                    if (k == ConsoleKey.W || k == ConsoleKey.UpArrow) { dx = 0; dy = -1; }
                    if (k == ConsoleKey.S || k == ConsoleKey.DownArrow) { dx = 0; dy = 1; }
                    if (k == ConsoleKey.A || k == ConsoleKey.LeftArrow) { dx = -1; dy = 0; }
                    if (k == ConsoleKey.D || k == ConsoleKey.RightArrow) { dx = 1; dy = 0; }
                }

                if (tick % 3 == 0)
                {
                    int nx = px + dx, ny = py + dy;
                    if (nx >= 0 && nx < cols && ny >= 0 && ny < rows && grid[ny, nx] != '#')
                    {
                        px = nx; py = ny;
                        if (grid[py, px] == '.') { grid[py, px] = ' '; dots--; score += 10; BeepSafe(520, 12); }
                        else if (grid[py, px] == 'o') { grid[py, px] = ' '; dots--; score += 50; power = 35; BeepSafe(780, 30); }
                    }

                    int[] gdx = { 1, -1, 0, 0 }, gdy = { 0, 0, 1, -1 };
                    int bestDir = rng.Next(4), bestDist = power > 0 ? -1 : 9999;
                    for (int i = 0; i < 4; i++)
                    {
                        int tx = gx + gdx[i], ty = gy + gdy[i];
                        if (tx >= 0 && tx < cols && ty >= 0 && ty < rows && grid[ty, tx] != '#')
                        {
                            int d = Math.Abs(tx - px) + Math.Abs(ty - py);
                            if ((power == 0 && d < bestDist) || (power > 0 && d > bestDist))
                            { bestDist = d; bestDir = i; }
                        }
                    }
                    int ngx = gx + gdx[bestDir], ngy = gy + gdy[bestDir];
                    if (ngx >= 0 && ngx < cols && ngy >= 0 && ngy < rows && grid[ngy, ngx] != '#')
                    { gx = ngx; gy = ngy; }

                    if (power > 0) power--;
                }

                if (px == gx && py == gy)
                {
                    if (power > 0) { gx = 9; gy = 8; score += 200; BeepSafe(900, 60); }
                    else { BeepSafe(180, 200); break; }
                }

                canvas.Clear(Color.Black);
                canvas.DrawFilledRectangle(Color.Yellow, offX, 15, Math.Min(score / 2, cols * tile), 12);

                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        int x = offX + c * tile, y = offY + r * tile;
                        if (grid[r, c] == '#') canvas.DrawFilledRectangle(Color.Blue, x + 1, y + 1, tile - 2, tile - 2);
                        else if (grid[r, c] == '.') canvas.DrawFilledRectangle(Color.White, x + tile / 2 - 2, y + tile / 2 - 2, 4, 4);
                        else if (grid[r, c] == 'o') canvas.DrawFilledRectangle(Color.Pink, x + tile / 2 - 5, y + tile / 2 - 5, 10, 10);
                    }

                canvas.DrawFilledRectangle(Color.Yellow, offX + px * tile + 3, offY + py * tile + 3, tile - 6, tile - 6);
                canvas.DrawFilledRectangle(power > 0 ? Color.Cyan : Color.Red, offX + gx * tile + 3, offY + gy * tile + 3, tile - 6, tile - 6);
                canvas.Display();
                tick++;
                Thread.Sleep(45);
            }

            Console.Clear();
            Console.WriteLine(dots == 0 ? $"YOU WIN! Pac-Man Score: {score}\n" : $"GAME OVER! Pac-Man Score: {score}\n");
        }

        // =========================================================================
        // 3. GRAPHICAL SNAKE
        // =========================================================================
        public static void PlaySnake()
        {
            Sys.Graphics.Canvas canvas = Sys.Graphics.Canvas.GetFullScreen();
            int cell = 20, cols = ((int)canvas.Width - 40) / cell, rows = ((int)canvas.Height - 60) / cell;
            int offX = ((int)canvas.Width - cols * cell) / 2, offY = 40;

            List<(int x, int y)> snake = new List<(int, int)> { (cols / 2, rows / 2), (cols / 2 - 1, rows / 2), (cols / 2 - 2, rows / 2) };
            int dx = 1, dy = 0;
            Random rng = new Random();
            (int x, int y) food = (rng.Next(1, cols - 1), rng.Next(1, rows - 1));

            while (true)
            {
                while (Console.KeyAvailable)
                {
                    var k = Console.ReadKey(true).Key;
                    if (k == ConsoleKey.Escape) { Console.Clear(); return; }
                    if ((k == ConsoleKey.W || k == ConsoleKey.UpArrow) && dy == 0) { dx = 0; dy = -1; }
                    if ((k == ConsoleKey.S || k == ConsoleKey.DownArrow) && dy == 0) { dx = 0; dy = 1; }
                    if ((k == ConsoleKey.A || k == ConsoleKey.LeftArrow) && dx == 0) { dx = -1; dy = 0; }
                    if ((k == ConsoleKey.D || k == ConsoleKey.RightArrow) && dx == 0) { dx = 1; dy = 0; }
                }

                var head = (x: snake[0].x + dx, y: snake[0].y + dy);
                if (head.x < 0 || head.x >= cols || head.y < 0 || head.y >= rows || snake.Contains(head))
                { BeepSafe(180, 180); break; }

                snake.Insert(0, head);
                if (head == food)
                {
                    BeepSafe(660, 25);
                    food = (rng.Next(0, cols), rng.Next(0, rows));
                }
                else
                {
                    snake.RemoveAt(snake.Count - 1);
                }

                canvas.Clear(Color.Black);
                canvas.DrawRectangle(Color.DimGray, offX - 2, offY - 2, cols * cell + 4, rows * cell + 4);
                canvas.DrawFilledRectangle(Color.Red, offX + food.x * cell + 2, offY + food.y * cell + 2, cell - 4, cell - 4);

                for (int i = 0; i < snake.Count; i++)
                {
                    Color sc = i == 0 ? Color.Lime : Color.Green;
                    canvas.DrawFilledRectangle(sc, offX + snake[i].x * cell + 1, offY + snake[i].y * cell + 1, cell - 2, cell - 2);
                }

                canvas.Display();
                Thread.Sleep(75);
            }

            Console.Clear();
            Console.WriteLine($"Snake Game Over! Length: {snake.Count}\n");
        }

        // =========================================================================
        // 4. GRAPHICAL TIC-TAC-TOE (2P)
        // =========================================================================
        public static void PlayTicTacToe()
        {
            Sys.Graphics.Canvas canvas = Sys.Graphics.Canvas.GetFullScreen();
            int[,] board = new int[3, 3];
            int cx = 1, cy = 1, turn = 1, winner = 0, moves = 0;

            int size = Math.Min((int)canvas.Width, (int)canvas.Height) - 100;
            int cell = size / 3;
            int offX = ((int)canvas.Width - size) / 2;
            int offY = ((int)canvas.Height - size) / 2;

            while (true)
            {
                canvas.Clear(Color.Black);

                for (int i = 1; i <= 2; i++)
                {
                    canvas.DrawFilledRectangle(Color.White, offX + i * cell - 2, offY, 4, size);
                    canvas.DrawFilledRectangle(Color.White, offX, offY + i * cell - 2, size, 4);
                }

                Color curColor = turn == 1 ? Color.Cyan : Color.Orange;
                canvas.DrawRectangle(curColor, offX + cx * cell + 8, offY + cy * cell + 8, cell - 16, cell - 16);

                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        int bx = offX + c * cell, by = offY + r * cell;
                        if (board[r, c] == 1)
                        {
                            for (int d = 24; d < cell - 24; d += 4)
                            {
                                canvas.DrawFilledRectangle(Color.Cyan, bx + d - 4, by + d - 4, 8, 8);
                                canvas.DrawFilledRectangle(Color.Cyan, bx + cell - d - 4, by + d - 4, 8, 8);
                            }
                        }
                        else if (board[r, c] == 2)
                        {
                            canvas.DrawRectangle(Color.Orange, bx + 24, by + 24, cell - 48, cell - 48);
                            canvas.DrawRectangle(Color.Orange, bx + 28, by + 28, cell - 56, cell - 56);
                        }
                    }

                canvas.Display();
                if (winner != 0 || moves == 9) { Thread.Sleep(1500); break; }

                var k = Console.ReadKey(true).Key;
                if (k == ConsoleKey.Escape) { Console.Clear(); return; }
                if (k == ConsoleKey.W || k == ConsoleKey.UpArrow) cy = (cy + 2) % 3;
                if (k == ConsoleKey.S || k == ConsoleKey.DownArrow) cy = (cy + 1) % 3;
                if (k == ConsoleKey.A || k == ConsoleKey.LeftArrow) cx = (cx + 2) % 3;
                if (k == ConsoleKey.D || k == ConsoleKey.RightArrow) cx = (cx + 1) % 3;
                if ((k == ConsoleKey.Enter || k == ConsoleKey.Spacebar) && board[cy, cx] == 0)
                {
                    board[cy, cx] = turn;
                    moves++;
                    BeepSafe(turn == 1 ? 520 : 440, 30);

                    for (int i = 0; i < 3; i++)
                    {
                        if (board[i, 0] == turn && board[i, 1] == turn && board[i, 2] == turn) winner = turn;
                        if (board[0, i] == turn && board[1, i] == turn && board[2, i] == turn) winner = turn;
                    }
                    if (board[0, 0] == turn && board[1, 1] == turn && board[2, 2] == turn) winner = turn;
                    if (board[0, 2] == turn && board[1, 1] == turn && board[2, 0] == turn) winner = turn;

                    turn = turn == 1 ? 2 : 1;
                }
            }

            Console.Clear();
            Console.WriteLine(winner == 1 ? "Tic-Tac-Toe: Player 1 (Cyan X) Wins!\n"
                            : winner == 2 ? "Tic-Tac-Toe: Player 2 (Orange O) Wins!\n"
                            : "Tic-Tac-Toe: Draw!\n");
        }

        // =========================================================================
        // 5. GRAPHICAL BEACH TOWELS (2P Paper Territory Grid Game)
        // =========================================================================
        public static void PlayBeachTowels()
        {
            Sys.Graphics.Canvas canvas = Sys.Graphics.Canvas.GetFullScreen();
            const int cols = 8, rows = 6;
            int[,] grid = new int[rows, cols];
            int cx = 0, cy = 0, turn = 1;
            bool horizontal = true;

            int cell = Math.Min(((int)canvas.Width - 120) / cols, ((int)canvas.Height - 120) / rows);
            int offX = ((int)canvas.Width - cols * cell) / 2;
            int offY = ((int)canvas.Height - rows * cell) / 2 + 15;

            bool HasAnyMove()
            {
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        if (grid[r, c] != 0) continue;
                        if (c + 1 < cols && grid[r, c + 1] == 0) return true;
                        if (r + 1 < rows && grid[r + 1, c] == 0) return true;
                    }
                return false;
            }

            while (HasAnyMove())
            {
                int cx2 = horizontal ? cx + 1 : cx;
                int cy2 = horizontal ? cy : cy + 1;
                bool valid = cx2 < cols && cy2 < rows && grid[cy, cx] == 0 && grid[cy2, cx2] == 0;

                canvas.Clear(Color.FromArgb(20, 30, 45));
                canvas.DrawFilledRectangle(turn == 1 ? Color.Cyan : Color.Coral, offX, 20, cols * cell, 16);

                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        int x = offX + c * cell, y = offY + r * cell;
                        Color tileCol = grid[r, c] == 0 ? Color.SandyBrown
                                      : grid[r, c] == 1 ? Color.Cyan : Color.Coral;
                        canvas.DrawFilledRectangle(tileCol, x + 2, y + 2, cell - 4, cell - 4);
                    }

                int pw = horizontal ? cell * 2 - 6 : cell - 6;
                int ph = horizontal ? cell - 6 : cell * 2 - 6;
                if (cx2 < cols && cy2 < rows)
                {
                    canvas.DrawRectangle(valid ? Color.Lime : Color.Red, offX + cx * cell + 3, offY + cy * cell + 3, pw, ph);
                    canvas.DrawRectangle(valid ? Color.Lime : Color.Red, offX + cx * cell + 5, offY + cy * cell + 5, pw - 4, ph - 4);
                }

                canvas.Display();

                var k = Console.ReadKey(true).Key;
                if (k == ConsoleKey.Escape) { Console.Clear(); return; }
                if (k == ConsoleKey.R) horizontal = !horizontal;
                if ((k == ConsoleKey.W || k == ConsoleKey.UpArrow) && cy > 0) cy--;
                if ((k == ConsoleKey.S || k == ConsoleKey.DownArrow) && cy < rows - 1) cy++;
                if ((k == ConsoleKey.A || k == ConsoleKey.LeftArrow) && cx > 0) cx--;
                if ((k == ConsoleKey.D || k == ConsoleKey.RightArrow) && cx < cols - 1) cx++;

                if ((k == ConsoleKey.Enter || k == ConsoleKey.Spacebar) && valid)
                {
                    grid[cy, cx] = turn;
                    grid[cy2, cx2] = turn;
                    BeepSafe(turn == 1 ? 580 : 480, 30);
                    turn = turn == 1 ? 2 : 1;
                }
            }

            int winner = turn == 1 ? 2 : 1;
            Thread.Sleep(1000);
            Console.Clear();
            Console.WriteLine($"Beach Towels Over! Player {winner} wins!\n");
        }

        // =========================================================================
        // 6. GRAPHICAL SUPER MARIO BROS (WORLD 1-1)
        // =========================================================================
        public static void PlaySMB()
        {
            Sys.Graphics.Canvas canvas = Sys.Graphics.Canvas.GetFullScreen();
            int screenW = (int)canvas.Width, screenH = (int)canvas.Height;

            string[] raw =
            {
                "................................................................................................",
                "................................................................................................",
                "........................................................................??BB....................",
                ".....................?..................................................BBBB...........F........",
                ".....................................BBB?BBG...........................................F........",
                "................?........B?B?B.........................................................F........",
                "....................................................PP.................................F........",
                ".......................................PP...........PP.................................F........",
                ".........................PP............PP...........PP..........B?B....................F........",
                "...........E.............PP.....E......PP....E......PP...................E.............F........",
                "GGGGGGGGGGGGGGGGGGGG.GGGGGGGGGGGGGGGGGGGGGGGGGGGG.GGGGGGGGGGGGGG?GGGGGGGGGGGGGGGGGGGGGGGGGGGGGGG",
                "GGGGGGGGGGGGGGGGGGGG.GGGGGGGGGGGGGGGGGGGGGGGGGGGG.GGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGG"
            };

            int rows = raw.Length, cols = raw[0].Length;
            char[,] map = new char[rows, cols];
            List<(double x, double y, double vx, bool alive)> goombas = new();

            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    map[r, c] = raw[r][c];
                    if (map[r, c] == 'E')
                    {
                        goombas.Add((c, r, -0.05, true));
                        map[r, c] = '.';
                    }
                }

            int tile = Math.Max(20, screenH / rows);
            double mx = 2.0, my = 8.0, mvx = 0.0, mvy = 0.0;
            bool onGround = false, won = false;
            int coins = 0;

            bool IsSolid(int r, int c)
            {
                if (c < 0 || c >= cols || r >= rows) return r >= rows;
                if (r < 0) return false;
                char t = map[r, c];
                return t == 'G' || t == 'B' || t == '?' || t == 'U' || t == 'P';
            }

            while (true)
            {
                mvx = 0;
                while (Console.KeyAvailable)
                {
                    var k = Console.ReadKey(true).Key;
                    if (k == ConsoleKey.Escape) { Console.Clear(); return; }
                    if (k == ConsoleKey.A || k == ConsoleKey.LeftArrow) mvx = -0.25;
                    if (k == ConsoleKey.D || k == ConsoleKey.RightArrow) mvx = 0.25;
                    if ((k == ConsoleKey.W || k == ConsoleKey.UpArrow || k == ConsoleKey.Spacebar) && onGround)
                    {
                        mvy = -0.58;
                        onGround = false;
                        BeepSafe(580, 25);
                    }
                }

                double nextX = Math.Max(0, mx + mvx);
                int checkCol = mvx >= 0 ? (int)(nextX + 0.8) : (int)nextX;
                if (!IsSolid((int)my, checkCol) && !IsSolid((int)(my + 0.8), checkCol))
                    mx = nextX;

                mvy = Math.Min(0.6, mvy + 0.045);
                double nextY = my + mvy;
                onGround = false;

                if (mvy > 0)
                {
                    int footRow = (int)(nextY + 0.9);
                    if (IsSolid(footRow, (int)(mx + 0.15)) || IsSolid(footRow, (int)(mx + 0.75)))
                    {
                        my = footRow - 0.9;
                        mvy = 0;
                        onGround = true;
                    }
                    else my = nextY;
                }
                else if (mvy < 0)
                {
                    int headRow = (int)nextY;
                    int hitCol = (int)(mx + 0.45);
                    if (IsSolid(headRow, hitCol))
                    {
                        if (headRow >= 0 && headRow < rows && map[headRow, hitCol] == '?')
                        {
                            map[headRow, hitCol] = 'U';
                            coins++;
                            BeepSafe(1319, 50);
                        }
                        my = headRow + 1.0;
                        mvy = 0;
                    }
                    else my = nextY;
                }

                if (my > rows) { BeepSafe(180, 220); break; }
                if ((int)(mx + 0.5) >= 87)
                {
                    won = true;
                    BeepSafe(784, 80); BeepSafe(1047, 160);
                    break;
                }

                for (int i = 0; i < goombas.Count; i++)
                {
                    var g = goombas[i];
                    if (!g.alive) continue;
                    double ngx = g.x + g.vx;
                    int gc = g.vx < 0 ? (int)ngx : (int)(ngx + 0.8);
                    if (IsSolid((int)g.y, gc) || !IsSolid((int)g.y + 1, gc))
                        g.vx = -g.vx;
                    else
                        g.x = ngx;

                    if (Math.Abs(mx - g.x) < 0.75 && Math.Abs(my - g.y) < 0.8)
                    {
                        if (mvy > 0 && my < g.y - 0.2)
                        {
                            g.alive = false;
                            mvy = -0.38;
                            BeepSafe(440, 35);
                        }
                        else
                        {
                            BeepSafe(180, 220);
                            Console.Clear();
                            Console.WriteLine($"Game Over! Coins: {coins}\n");
                            return;
                        }
                    }
                    goombas[i] = g;
                }

                int camX = Math.Max(0, Math.Min((int)(mx * tile) - screenW / 3, cols * tile - screenW));
                canvas.Clear(Color.CornflowerBlue);

                int startCol = camX / tile;
                int endCol = Math.Min(cols - 1, (camX + screenW) / tile + 1);

                for (int r = 0; r < rows; r++)
                    for (int c = startCol; c <= endCol; c++)
                    {
                        char t = map[r, c];
                        if (t == '.') continue;
                        int sx = c * tile - camX, sy = r * tile;
                        Color col = t == 'G' ? Color.SaddleBrown
                                  : t == 'B' ? Color.Firebrick
                                  : t == '?' ? Color.Gold
                                  : t == 'U' ? Color.DimGray
                                  : t == 'P' ? Color.LimeGreen
                                  : Color.White;
                        canvas.DrawFilledRectangle(col, sx, sy, tile, tile);
                    }

                foreach (var g in goombas)
                    if (g.alive)
                        canvas.DrawFilledRectangle(Color.Maroon, (int)(g.x * tile) - camX + 2, (int)(g.y * tile) + 4, tile - 4, tile - 4);

                canvas.DrawFilledRectangle(Color.Red, (int)(mx * tile) - camX + 3, (int)(my * tile) + 2, tile - 6, (int)(tile * 0.9));

                for (int i = 0; i < coins; i++)
                    canvas.DrawFilledRectangle(Color.Gold, 16 + i * 16, 16, 10, 14);

                canvas.Display();
                Thread.Sleep(25);
            }

            Console.Clear();
            Console.WriteLine(won ? $"COURSE CLEAR! World 1-1 Complete! Coins: {coins}\n" : $"Game Over! Coins: {coins}\n");
        }
    }
}
