using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using Sys = Cosmos.Kernel.System;
using Cosmos.Kernel.System.FileSystem;
using Cosmos.Kernel.System.Graphics.Fonts;
using Cosmos.Kernel.System.Storage;

namespace SineOS
{
    public class Kernel : Sys.Kernel
    {
        private readonly List<string> _history = new List<string>();
        private string _diskMount = "";
        private bool _isMounted = false;
        private bool _booted = false;
        private string _cwd = "/";

        protected override void BeforeRun()
        {
            Console.Clear();
        }

        protected override void Run()
        {
            if (!_booted)
            {
                _booted = true;
                RunBootSplash();
                InitDiskMount();

                Console.Clear();
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine("=========================================");
                Console.WriteLine("          Welcome to SineOS v1.0         ");
                Console.WriteLine("=========================================");
                Console.WriteLine("If you haven't already, mount your disk using vfs mount [disknumber].\nYou should mount it so that SineOS can be installed.");
                Console.ResetColor();

                if (_isMounted)
                    Console.WriteLine("Mounted disk at '" + _diskMount + "'.");
                else
                    Console.WriteLine("Detected " + StorageManager.Partitions.Count + " partition(s). Run 'vfs mounts' to inspect.");

                Console.WriteLine("Type 'help' for commands or 'gui' for desktop. [Up/Down] for history.\n");
            }

            Console.ForegroundColor = ConsoleColor.Green;
            Console.Write("sineos:" + _cwd + "> ");
            Console.ResetColor();

            string input = ReadLineWithHistory();
            if (string.IsNullOrWhiteSpace(input)) return;

            if (_history.Count == 0 || _history[_history.Count - 1] != input)
                _history.Add(input);

            List<string> tokens = ParseArguments(input);
            string command = tokens[0].ToLower();
            string[] args = tokens.Count > 1 ? tokens.GetRange(1, tokens.Count - 1).ToArray() : Array.Empty<string>();

            ExecuteCommand(command, args);
        }

        private void InitDiskMount()
        {
            try
            {
                

                foreach (var m in VfsManager.Mounts)
                {
                    if (m.MountPoint != "/" && !string.IsNullOrEmpty(m.MountPoint))
                    {
                        _diskMount = m.MountPoint.TrimEnd('/');
                        _isMounted = true;
                        _cwd = Directory.Exists(_diskMount + "/home") ? _diskMount + "/home" : _diskMount;
                        return;
                    }
                }
            }
            catch { }
        }

        private void RunBootSplash()
        {
            var canvas = Sys.Graphics.Canvas.GetFullScreen();
            var font = PCScreenFont.DefaultFont;
            var theme = new GuiTheme();
            int sw = (int)canvas.Width;
            int sh = (int)canvas.Height;

            string btnText = "Click to Start";
            int btnW = (btnText.Length * font.Width) + 32;
            int btnH = font.Height + 18;
            int btnX = (sw - btnW) / 2;
            int btnY = (sh - btnH) / 2;

            bool started = false;
            var startBtn = new GuiButton(btnX, btnY, btnW, btnH, btnText, () =>
            {
                BeepSafe(620, 25);
                started = true;
            });

            MouseHelper.Init(sw, sh);

            while (!started)
            {
                MouseHelper.Update(sw, sh);
                bool hovered = MouseHelper.IsInside(btnX, btnY, btnW, btnH);

                if (hovered && MouseHelper.LeftClicked)
                    startBtn.OnActivate();

                if (Console.KeyAvailable)
                {
                    var key = Console.ReadKey(true).Key;
                    if (key == ConsoleKey.Enter || key == ConsoleKey.Spacebar || key == ConsoleKey.Escape)
                        startBtn.OnActivate();
                }

                canvas.Clear(theme.DesktopBg);
                startBtn.Draw(canvas, font, theme, hovered);
                MouseHelper.DrawCursor(canvas);
                canvas.Display();
                Thread.Sleep(16);
            }

            int w2 = Math.Min(460, sw - 60);
            int h2 = 135;
            var loadWin = new GuiWindow("Starting SineOS...", (sw - w2) / 2, (sh - h2) / 2, w2, h2);
            var statusLbl = loadWin.Add(new GuiLabel(20, 12, "Initializing kernel services..."));
            var bar = loadWin.Add(new GuiProgressBar(20, 40, w2 - 40, 26, 0, 100));

            string[] steps =
            {
                "Initializing kernel services...",
                "Mounting virtual console & drivers...",
                "Loading Shapes3D & GameEngine...",
                "Starting PC Speaker & HDA audio...",
                "Ready!"
            };

            for (int pct = 0; pct <= 100; pct += 4)
            {
                MouseHelper.Update(sw, sh);
                bar.Value = pct;
                statusLbl.Text = steps[Math.Min(steps.Length - 1, pct / 22)];

                canvas.Clear(theme.DesktopBg);
                canvas.DrawFilledRectangle(Color.FromArgb(10, 14, 22), loadWin.X + 6, loadWin.Y + 6, loadWin.Width, loadWin.Height);
                canvas.DrawFilledRectangle(theme.WindowBg, loadWin.X, loadWin.Y, loadWin.Width, loadWin.Height);
                canvas.DrawFilledRectangle(theme.TitleBarBg, loadWin.X, loadWin.Y, loadWin.Width, 28);
                canvas.DrawRectangle(theme.Border, loadWin.X, loadWin.Y, loadWin.Width, loadWin.Height);
                canvas.DrawString(loadWin.Title, font, theme.TitleText, loadWin.X + 10, loadWin.Y + 6);

                for (int i = 0; i < loadWin.Widgets.Count; i++)
                    loadWin.Widgets[i].Draw(canvas, font, theme, false);

                MouseHelper.DrawCursor(canvas);
                canvas.Display();
                Thread.Sleep(35);
            }

            BeepSafe(523, 80);
            BeepSafe(784, 140);
            Console.Clear();
        }

        private string ReadLineWithHistory()
        {
            StringBuilder buffer = new StringBuilder();
            int idx = _history.Count;
            while (true)
            {
                var k = Console.ReadKey(true);
                if (k.Key == ConsoleKey.Enter) { Console.WriteLine(); return buffer.ToString(); }
                if (k.Key == ConsoleKey.Backspace && buffer.Length > 0) { buffer.Remove(buffer.Length - 1, 1); Console.Write("\b \b"); }
                else if (k.Key == ConsoleKey.UpArrow && _history.Count > 0 && idx > 0) { idx--; ReplaceInput(buffer, _history[idx]); }
                else if (k.Key == ConsoleKey.DownArrow)
                {
                    if (idx < _history.Count - 1) { idx++; ReplaceInput(buffer, _history[idx]); }
                    else if (idx == _history.Count - 1) { idx = _history.Count; ReplaceInput(buffer, ""); }
                }
                else if (!char.IsControl(k.KeyChar)) { buffer.Append(k.KeyChar); Console.Write(k.KeyChar); }
            }
        }

        private void ReplaceInput(StringBuilder buf, string text)
        {
            while (buf.Length > 0) { Console.Write("\b \b"); buf.Remove(buf.Length - 1, 1); }
            buf.Append(text);
            Console.Write(text);
        }

        private void BeepSafe(int freq, int ms) { try { Console.Beep(freq, ms); } catch { } }

        private void ExecuteCommand(string cmd, string[] args)
        {
            switch (cmd)
            {
                case "help":
                    Console.WriteLine("Commands:");
                    Console.WriteLine("  gui | browser [url] | paint | guidemo | games | netinfo");
                    Console.WriteLine("  3d [shape] [sx] [sy] [sz] | 3dracer | breakout | dodger");
                    Console.WriteLine("  pong [2p] [pts] | pacman | snake | tictactoe | beachtowels | smb");
                    Console.WriteLine("  install | cd <dir> | pwd | ls [dir] | touch <f> [txt] | cat <f> | vfs <subcmd>");
                    Console.WriteLine("  calc <expr> | countdown <sec> [msg] | stopwatch | echo <txt> | color <fg> [bg]");
                    Console.WriteLine("  audioinfo | soundtest | screeninfo | clear | reboot | shutdown [/s|/r|/h] [/t sec]");
                    break;

                case "gui":
                case "desktop":
                case "launcher":
                    OpenGuiLauncher();
                    break;

                case "browser":
                case "web":
                case "sinesurf":
                    WebBrowser.Run(args.Length > 0 ? args[0] : "about:home");
                    break;

                case "netinfo":
                case "ipconfig":
                    NetLib.EnsureNetwork();
                    Console.WriteLine("Network Status: " + NetLib.StatusMessage);
                    break;

                case "games":
                    int gPick = CliSelector.Select("SineOS Game Selector", new[]
                    {
                        "3D Runner (Scene3D)",
                        "Breakout (GameEngine)",
                        "Space Dodger (SpriteImage)",
                        "Super Mario Bros (World 1-1)",
                        "Pac-Man",
                        "Snake",
                        "Pong",
                        "Tic-Tac-Toe",
                        "Beach Towels"
                    });
                    if (gPick == 0) Shapes3D.Play3DRacerDemo();
                    else if (gPick == 1) GameEngine.PlayBreakoutDemo();
                    else if (gPick == 2) GameEngine.PlaySpaceDodgerDemo();
                    else if (gPick == 3) PlaySMB();
                    else if (gPick == 4) PlayPacman();
                    else if (gPick == 5) PlaySnake();
                    else if (gPick == 6) PlayPong(false, 5);
                    else if (gPick == 7) PlayTicTacToe();
                    else if (gPick == 8) PlayBeachTowels();
                    break;

                case "paint": Gui.RunPaintApp(); break;
                case "guidemo": Gui.RunDemoApp(); break;
                case "breakout": GameEngine.PlayBreakoutDemo(); break;
                case "dodger": GameEngine.PlaySpaceDodgerDemo(); break;
                case "3dracer": Shapes3D.Play3DRacerDemo(); break;
                case "edit":
                case "nano":
                    if (args.Length == 0)
                        Console.WriteLine("Usage: edit <filename>");
                    else
                        TextEditor.Run(ResolvePath(args[0]));
                    break;

                case "echo":
                    Console.WriteLine(args.Length == 0 ? "Usage: echo <text>" : string.Join(" ", args));
                    break;

                case "color":
                    if (args.Length == 0) { Console.WriteLine("Usage: color <fg> [bg]"); break; }
                    if (Enum.TryParse(args[0], true, out ConsoleColor fg)) Console.ForegroundColor = fg;
                    if (args.Length > 1 && Enum.TryParse(args[1], true, out ConsoleColor bg)) Console.BackgroundColor = bg;
                    break;

                case "calc":
                    if (args.Length == 0) { Console.WriteLine("Usage: calc <expr>"); break; }
                    try { Console.WriteLine("= " + EvaluateExpression(string.Join(" ", args))); }
                    catch (Exception ex) { Console.WriteLine("Error: " + ex.Message); }
                    break;

                case "countdown":
                    if (args.Length == 0 || !int.TryParse(args[0], out int sec) || sec <= 0) Console.WriteLine("Usage: countdown <sec> [msg]");
                    else RunCountdown(sec, args.Length > 1 ? string.Join(" ", args, 1, args.Length - 1) : "Time's up!");
                    break;

                case "stopwatch": RunStopwatch(); break;
                case "install": RunInstaller(); break;
                case "pwd": Console.WriteLine(_cwd); break;
                case "wbrowser":
                    WebBrowser.Run();
                    break;
                case "cd":
                    string defaultHome = (!string.IsNullOrEmpty(_diskMount) && Directory.Exists(_diskMount + "/home"))
                        ? _diskMount + "/home"
                        : (string.IsNullOrEmpty(_diskMount) ? "/" : _diskMount);
                    string target = args.Length == 0 ? defaultHome : ResolvePath(args[0]);
                    if (Directory.Exists(target)) _cwd = target;
                    else Console.WriteLine("cd: no such directory: " + target);
                    break;

                case "ls": ListDirectory(args.Length > 0 ? ResolvePath(args[0]) : _cwd); break;
                case "vfs": HandleVfsCommand(args); break;

                case "touch":
                    if (args.Length == 0) { Console.WriteLine("Usage: touch <file> [content]"); break; }
                    try { string wp = ResolvePath(args[0]); File.WriteAllText(wp, args.Length > 1 ? string.Join(" ", args, 1, args.Length - 1) : ""); Console.WriteLine("Saved '" + wp + "'."); }
                    catch (Exception ex) { Console.WriteLine("Write error: " + ex.Message); }
                    break;

                case "cat":
                    if (args.Length == 0) { Console.WriteLine("Usage: cat <file>"); break; }
                    try { string rp = ResolvePath(args[0]); Console.WriteLine(File.Exists(rp) ? File.ReadAllText(rp) : "Not found: '" + rp + "'"); }
                    catch (Exception ex) { Console.WriteLine("Read error: " + ex.Message); }
                    break;

                case "cube":
                case "3d":
                    string shape = args.Length > 0 ? args[0] : "cube";
                    double sx = (args.Length > 1 && double.TryParse(args[1], out double xVal)) ? xVal : 1.0;
                    double sy = (args.Length > 2 && double.TryParse(args[2], out double yVal)) ? yVal : sx;
                    double sz = (args.Length > 3 && double.TryParse(args[3], out double zVal)) ? zVal : sx;
                    Shapes3D.RunViewer(shape, sx, sy, sz);
                    break;

                case "pong":
                    bool twoP = false; int pts = 5;
                    foreach (string a in args) { if (a.ToLower() == "2p") twoP = true; else if (int.TryParse(a, out int p) && p > 0) pts = Math.Min(p, 15); }
                    PlayPong(twoP, pts);
                    break;

                case "pacman": PlayPacman(); break;
                case "snake": PlaySnake(); break;
                case "tictactoe": PlayTicTacToe(); break;
                case "beachtowels": PlayBeachTowels(); break;
                case "smb": PlaySMB(); break;
                case "audioinfo": RunAudioInfo(); break;
                case "soundtest": RunSoundTest(); break;

                case "screeninfo":
                case "screen_info":
                    var c = Sys.Graphics.Canvas.GetFullScreen();
                    Console.WriteLine("Canvas: " + c.Name + " | " + c.Width + "x" + c.Height + " @ " + c.RefreshRate + "Hz");
                    break;

                case "clear": Console.Clear(); break;
                case "reboot": Sys.Power.Reboot(); break;
                case "shutdown": HandleShutdown(args); break;
                case "matrix":
                case "42": RunSecretMatrix(); break;
                case "basic":
                    SineBasic.RunInteractive(args.Length > 0 ? ResolvePath(args[0]) : null);
                    break;

                case "compile":
                    if (args.Length < 1)
                        Console.WriteLine("Usage: compile <source.bas> [output.sbx]");
                    else
                    {
                        string src = ResolvePath(args[0]);
                        string dst = args.Length > 1 ? ResolvePath(args[1]) : Path.ChangeExtension(src, ".sbx");
                        SineBasic.CompileFileToSbx(src, dst);
                    }
                    break;

                case "exec":
                case "run":
                    if (args.Length < 1)
                        Console.WriteLine("Usage: exec <program.sbx>");
                    else
                        SineBasic.RunSbxExecutable(ResolvePath(args[0]));
                    break;

                default:
                    string directSbx = ResolvePath(cmd.EndsWith(".sbx") ? cmd : cmd + ".sbx");
                    if (File.Exists(directSbx))
                    {
                        SineBasic.RunSbxExecutable(directSbx);
                        break;
                    }
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("Unknown command: '" + cmd + "'. Type 'help'.");
                    Console.ResetColor();
                    break;

            }
        }

        private void OpenGuiLauncher()
        {
            while (true)
            {
                int choice = Gui.ShowMenu("SineOS Desktop Launcher", new[]
                {
                    "1. SineSurf 1.0 (Web Browser)",
                    "2. Mouse Paint App",
                    "3. GUI Widget Showcase",
                    "4. 3D Runner (Scene3D)",
                    "5. 3D Shapes Viewer (Solid/Wire)",
                    "6. Breakout (GameEngine)",
                    "7. Space Dodger (SpriteImage)",
                    "8. Super Mario Bros (World 1-1)",
                    "9. Pac-Man",
                    "10. Snake",
                    "11. Sound Test",
                    "12. Exit to Terminal"
                });

                if (choice == 0) WebBrowser.Run("about:home");
                else if (choice == 1) Gui.RunPaintApp();
                else if (choice == 2) Gui.RunDemoApp();
                else if (choice == 3) Shapes3D.Play3DRacerDemo();
                else if (choice == 4) Shapes3D.RunViewer("cube");
                else if (choice == 5) GameEngine.PlayBreakoutDemo();
                else if (choice == 6) GameEngine.PlaySpaceDodgerDemo();
                else if (choice == 7) PlaySMB();
                else if (choice == 8) PlayPacman();
                else if (choice == 9) PlaySnake();
                else if (choice == 10) RunSoundTest();
                else
                {
                    Console.Clear();
                    break;
                }
            }
        }

        private void RunInstaller()
        {
            Console.Clear();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("========= SineOS System Installer =========\n");
            Console.ResetColor();

            if (!_isMounted) InitDiskMount();

            if (!_isMounted || string.IsNullOrEmpty(_diskMount))
            {
                Console.WriteLine("Error: No writable disk mount found in VfsManager.Mounts!");
                Console.WriteLine("Active VFS Mounts:");
                try
                {
                    foreach (var m in VfsManager.Mounts)
                        Console.WriteLine("  MountPoint: " + m.MountPoint);
                }
                catch { }
                Console.WriteLine();
                return;
            }

            if (!CliSelector.Confirm("Install SineOS directory tree onto '" + _diskMount + "'?", defaultYes: true))
                return;

            try
            {
                string[] dirs = { "/bin", "/boot", "/dev", "/etc", "/home", "/root", "/tmp", "/usr", "/var" };
                foreach (string d in dirs)
                {
                    string full = _diskMount + d;
                    if (!Directory.Exists(full)) Directory.CreateDirectory(full);
                }

                File.WriteAllText(_diskMount + "/etc/hostname", "sineos\n");
                File.WriteAllText(_diskMount + "/etc/os-release", "NAME=\"SineOS\"\nVERSION=\"1.0\"\n");
                File.WriteAllText(_diskMount + "/home/readme.txt", "Welcome to SineOS!\n");

                _cwd = _diskMount + "/home";
                BeepSafe(523, 100); BeepSafe(659, 100); BeepSafe(784, 180);
                Console.WriteLine("Installed! Working directory: " + _cwd + "\n");
            }
            catch (Exception ex) { Console.WriteLine("Install failed: " + ex.Message + "\n"); }
        }

        private string ResolvePath(string inputPath)
        {
            string path = inputPath.Trim();
            string baseRoot = string.IsNullOrEmpty(_diskMount) ? "/" : _diskMount;
            string home = (!string.IsNullOrEmpty(_diskMount) && Directory.Exists(_diskMount + "/home")) ? _diskMount + "/home" : baseRoot;
            if (path == "~") path = home;
            else if (path.StartsWith("~/")) path = (home == "/" ? "/" : home + "/") + path.Substring(2);
            else if (!path.StartsWith("/")) path = (_cwd == "/" ? "/" : _cwd + "/") + path;

            string[] parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
            List<string> stack = new List<string>();
            foreach (string part in parts)
            {
                if (part == ".") continue;
                if (part == "..") { if (stack.Count > 0) stack.RemoveAt(stack.Count - 1); }
                else stack.Add(part);
            }
            return "/" + string.Join("/", stack);
        }

        private void ListDirectory(string path)
        {
            try
            {
                if (!Directory.Exists(path)) { Console.WriteLine("Not found: '" + path + "'"); return; }
                foreach (string d in Directory.GetDirectories(path)) { Console.ForegroundColor = ConsoleColor.Blue; Console.WriteLine("[DIR]  " + Path.GetFileName(d)); }
                Console.ResetColor();
                foreach (string f in Directory.GetFiles(path)) Console.WriteLine("[FILE] " + Path.GetFileName(f));
            }
            catch (Exception ex) { Console.WriteLine("Error: " + ex.Message); }
        }

        private void HandleVfsCommand(string[] args)
        {
            if (args.Length == 0) { Console.WriteLine("Usage: vfs <disks|mounts|ls [path]|mkdir <dir>|rm <file>|status>"); return; }
            string sub = args[0].ToLower();
            switch (sub)
            {
                case "disks":
                    for (int i = 0; i < StorageManager.Partitions.Count; i++)
                    { var p = StorageManager.Partitions[i]; Console.WriteLine("  Partition [" + i + "] " + ((p.BlockCount * p.BlockSize) / (1024 * 1024)) + " MB"); }
                    break;
                case "mounts":
                    foreach (var m in VfsManager.Mounts)
                        Console.WriteLine("  MountPoint: " + m.MountPoint);
                    break;
                case "status":
                    Console.WriteLine("CWD: " + _cwd + " | DiskMount: " + (_isMounted ? _diskMount : "none") + " | Partitions: " + StorageManager.Partitions.Count);
                    break;
                case "ls": ListDirectory(args.Length > 1 ? ResolvePath(args[1]) : _cwd); break;
                case "mkdir":
                    if (args.Length > 1) { Directory.CreateDirectory(ResolvePath(args[1])); Console.WriteLine("Created."); }
                    break;
                case "rm":
                    if (args.Length > 1) { string rp = ResolvePath(args[1]); if (File.Exists(rp)) { File.Delete(rp); Console.WriteLine("Deleted."); } }
                    break;
                case "mount":
                    int DiskNo = int.Parse(args[1]);
              
                    Mount.MountDatStuff(DiskNo);
                    break;
            }
        }

        private void PlayPong(bool twoP, int target)
        {
            var canvas = Sys.Graphics.Canvas.GetFullScreen();
            Font font = PCScreenFont.DefaultFont;
            int w = (int)canvas.Width, h = (int)canvas.Height, pW = 14, pH = 95, margin = 30, top = 55, bot = h - 35;
            int p1Y = top + (bot - top - pH) / 2, p2Y = p1Y, bSize = 14, bX = w / 2, bY = h / 2, bVx = 6, bVy = 4, s1 = 0, s2 = 0;

            while (s1 < target && s2 < target)
            {
                while (Console.KeyAvailable)
                {
                    var k = Console.ReadKey(true).Key;
                    if (k == ConsoleKey.Escape) { Console.Clear(); return; }
                    if (k == ConsoleKey.W) p1Y = Math.Max(top + 4, p1Y - 28);
                    if (k == ConsoleKey.S) p1Y = Math.Min(bot - pH - 4, p1Y + 28);
                    if (k == ConsoleKey.UpArrow) { if (twoP) p2Y = Math.Max(top + 4, p2Y - 28); else p1Y = Math.Max(top + 4, p1Y - 28); }
                    if (k == ConsoleKey.DownArrow) { if (twoP) p2Y = Math.Min(bot - pH - 4, p2Y + 28); else p1Y = Math.Min(bot - pH - 4, p1Y + 28); }
                }
                if (!twoP) { int mid = p2Y + pH / 2; if (mid < bY - 8) p2Y = Math.Min(bot - pH - 4, p2Y + 4); else if (mid > bY + 8) p2Y = Math.Max(top + 4, p2Y - 4); }
                bX += bVx; bY += bVy;
                if (bY <= top + 4) { bY = top + 4; bVy = Math.Abs(bVy); BeepSafe(320, 15); }
                if (bY + bSize >= bot - 4) { bY = bot - 4 - bSize; bVy = -Math.Abs(bVy); BeepSafe(320, 15); }
                if (bVx < 0 && bX <= margin + pW && bX + bSize >= margin && bY + bSize >= p1Y && bY <= p1Y + pH) { bX = margin + pW; bVx = Math.Abs(bVx); BeepSafe(520, 20); }
                if (bVx > 0 && bX + bSize >= w - margin - pW && bX <= w - margin && bY + bSize >= p2Y && bY <= p2Y + pH) { bX = w - margin - pW - bSize; bVx = -Math.Abs(bVx); BeepSafe(440, 20); }
                if (bX < 0) { s2++; BeepSafe(200, 120); bX = w / 2; bY = h / 2; bVx = 6; }
                if (bX > w) { s1++; BeepSafe(740, 120); bX = w / 2; bY = h / 2; bVx = -6; }

                canvas.Clear(Color.Black);
                canvas.DrawString("P1: " + s1 + " | " + (twoP ? "P2" : "CPU") + ": " + s2 + " (First to " + target + ")", font, Color.White, margin, 18);
                canvas.DrawString(twoP ? "P1: [W/S] | P2: [Up/Down] | [ESC] Quit" : "Move: [W/S] or [Up/Down] | [ESC] Quit", font, Color.GreenYellow, margin, h - 25);
                canvas.DrawFilledRectangle(Color.DimGray, margin, top, w - margin * 2, 3);
                canvas.DrawFilledRectangle(Color.DimGray, margin, bot, w - margin * 2, 3);
                for (int y = top + 10; y < bot - 10; y += 28) canvas.DrawFilledRectangle(Color.FromArgb(60, 60, 75), w / 2 - 2, y, 4, 14);
                canvas.DrawFilledRectangle(Color.Cyan, margin, p1Y, pW, pH);
                canvas.DrawFilledRectangle(Color.Orange, w - margin - pW, p2Y, pW, pH);
                canvas.DrawFilledRectangle(Color.White, bX, bY, bSize, bSize);
                canvas.Display();
                Thread.Sleep(16);
            }
            Console.Clear();
            Console.WriteLine("Pong Over! P1: " + s1 + " | " + (twoP ? "P2" : "CPU") + ": " + s2 + "\n");
        }

        private void PlayPacman()
        {
            var canvas = Sys.Graphics.Canvas.GetFullScreen();
            Font font = PCScreenFont.DefaultFont;
            string[] map = { "###################", "#........#........#", "#.###.##.#.##.###.#", "#o###.##.#.##.###o#", "#.................#", "#.###.#.###.#.###.#", "#.....#..#..#.....#", "#####.## # ##.#####", "#........G........#", "#.###.#######.###.#", "#o..#....P....#..o#", "###.#.#.###.#.#.###", "#.....#..#..#.....#", "###################" };
            int rows = map.Length, cols = map[0].Length;
            char[,] grid = new char[rows, cols];
            int px = 9, py = 10, gx = 9, gy = 8, dx = 0, dy = 0, dots = 0, score = 0, power = 0, tick = 0;

            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++)
                {
                    grid[r, c] = map[r][c];
                    if (grid[r, c] == '.' || grid[r, c] == 'o') dots++;
                    if (grid[r, c] == 'P') { px = c; py = r; grid[r, c] = ' '; }
                    if (grid[r, c] == 'G') { gx = c; gy = r; grid[r, c] = ' '; }
                }

            int tile = Math.Min((int)canvas.Width / (cols + 2), ((int)canvas.Height - 70) / (rows + 2));
            int offX = ((int)canvas.Width - cols * tile) / 2, offY = 45;
            Random rng = new Random();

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
                    int best = rng.Next(4), bestD = power > 0 ? -1 : 9999;
                    for (int i = 0; i < 4; i++)
                    {
                        int tx = gx + gdx[i], ty = gy + gdy[i];
                        if (tx >= 0 && tx < cols && ty >= 0 && ty < rows && grid[ty, tx] != '#')
                        {
                            int d = Math.Abs(tx - px) + Math.Abs(ty - py);
                            if ((power == 0 && d < bestD) || (power > 0 && d > bestD)) { bestD = d; best = i; }
                        }
                    }
                    if (gx + gdx[best] >= 0 && gx + gdx[best] < cols && gy + gdy[best] >= 0 && gy + gdy[best] < rows && grid[gy + gdy[best], gx + gdx[best]] != '#') { gx += gdx[best]; gy += gdy[best]; }
                    if (power > 0) power--;
                }
                if (px == gx && py == gy) { if (power > 0) { gx = 9; gy = 8; score += 200; BeepSafe(900, 60); } else { BeepSafe(180, 200); break; } }

                canvas.Clear(Color.Black);
                canvas.DrawString("PAC-MAN | Score: " + score + " | Dots: " + dots + (power > 0 ? " [POWER!]" : ""), font, Color.White, offX, 14);
                canvas.DrawString("[WASD / Arrows] Move | [ESC] Quit", font, Color.GreenYellow, offX, (int)canvas.Height - 25);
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
            Console.WriteLine(dots == 0 ? "YOU WIN! Score: " + score + "\n" : "GAME OVER! Score: " + score + "\n");
        }

        private void PlaySnake()
        {
            var canvas = Sys.Graphics.Canvas.GetFullScreen();
            Font font = PCScreenFont.DefaultFont;
            int cell = 20, cols = ((int)canvas.Width - 40) / cell, rows = ((int)canvas.Height - 75) / cell;
            int offX = ((int)canvas.Width - cols * cell) / 2, offY = 42;
            var snake = new List<(int x, int y)> { (cols / 2, rows / 2), (cols / 2 - 1, rows / 2), (cols / 2 - 2, rows / 2) };
            int dx = 1, dy = 0;
            Random rng = new Random();
            var food = (x: rng.Next(1, cols - 1), y: rng.Next(1, rows - 1));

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
                if (head.x < 0 || head.x >= cols || head.y < 0 || head.y >= rows || snake.Contains(head)) { BeepSafe(180, 180); break; }
                snake.Insert(0, head);
                if (head == food) { BeepSafe(660, 25); food = (rng.Next(0, cols), rng.Next(0, rows)); }
                else snake.RemoveAt(snake.Count - 1);

                canvas.Clear(Color.Black);
                canvas.DrawString("SNAKE | Length: " + snake.Count + " | Score: " + ((snake.Count - 3) * 10), font, Color.White, offX, 14);
                canvas.DrawString("[WASD / Arrows] Steer | [ESC] Quit", font, Color.GreenYellow, offX, (int)canvas.Height - 25);
                canvas.DrawRectangle(Color.DimGray, offX - 2, offY - 2, cols * cell + 4, rows * cell + 4);
                canvas.DrawFilledRectangle(Color.Red, offX + food.x * cell + 2, offY + food.y * cell + 2, cell - 4, cell - 4);
                for (int i = 0; i < snake.Count; i++)
                    canvas.DrawFilledRectangle(i == 0 ? Color.Lime : Color.Green, offX + snake[i].x * cell + 1, offY + snake[i].y * cell + 1, cell - 2, cell - 2);
                canvas.Display();
                Thread.Sleep(75);
            }
            Console.Clear();
            Console.WriteLine("Snake Game Over! Length: " + snake.Count + "\n");
        }

        private void PlayTicTacToe()
        {
            var canvas = Sys.Graphics.Canvas.GetFullScreen();
            Font font = PCScreenFont.DefaultFont;
            int[,] board = new int[3, 3];
            int cx = 1, cy = 1, turn = 1, winner = 0, moves = 0;
            int size = Math.Min((int)canvas.Width, (int)canvas.Height) - 110, cell = size / 3;
            int offX = ((int)canvas.Width - size) / 2, offY = ((int)canvas.Height - size) / 2;

            while (true)
            {
                canvas.Clear(Color.Black);
                string status = winner == 1 ? "P1 (Cyan X) Wins!" : winner == 2 ? "P2 (Orange O) Wins!" : moves == 9 ? "Draw!" : "Turn: " + (turn == 1 ? "P1 (X)" : "P2 (O)");
                canvas.DrawString("TIC-TAC-TOE | " + status, font, Color.White, offX, 18);
                canvas.DrawString("[WASD/Arrows] Move | [Enter/Space] Place | [ESC] Quit", font, Color.GreenYellow, 20, (int)canvas.Height - 25);

                for (int i = 1; i <= 2; i++) { canvas.DrawFilledRectangle(Color.White, offX + i * cell - 2, offY, 4, size); canvas.DrawFilledRectangle(Color.White, offX, offY + i * cell - 2, size, 4); }
                canvas.DrawRectangle(turn == 1 ? Color.Cyan : Color.Orange, offX + cx * cell + 8, offY + cy * cell + 8, cell - 16, cell - 16);

                for (int r = 0; r < 3; r++)
                    for (int c = 0; c < 3; c++)
                    {
                        int bx = offX + c * cell, by = offY + r * cell;
                        if (board[r, c] == 1)
                            for (int d = 24; d < cell - 24; d += 4) { canvas.DrawFilledRectangle(Color.Cyan, bx + d - 4, by + d - 4, 8, 8); canvas.DrawFilledRectangle(Color.Cyan, bx + cell - d - 4, by + d - 4, 8, 8); }
                        else if (board[r, c] == 2) { canvas.DrawRectangle(Color.Orange, bx + 24, by + 24, cell - 48, cell - 48); canvas.DrawRectangle(Color.Orange, bx + 28, by + 28, cell - 56, cell - 56); }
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
                    board[cy, cx] = turn; moves++; BeepSafe(turn == 1 ? 520 : 440, 30);
                    for (int i = 0; i < 3; i++) { if (board[i, 0] == turn && board[i, 1] == turn && board[i, 2] == turn) winner = turn; if (board[0, i] == turn && board[1, i] == turn && board[2, i] == turn) winner = turn; }
                    if (board[0, 0] == turn && board[1, 1] == turn && board[2, 2] == turn) winner = turn;
                    if (board[0, 2] == turn && board[1, 1] == turn && board[2, 0] == turn) winner = turn;
                    turn = turn == 1 ? 2 : 1;
                }
            }
            Console.Clear();
            Console.WriteLine(winner == 1 ? "P1 Wins!\n" : winner == 2 ? "P2 Wins!\n" : "Draw!\n");
        }

        private void PlayBeachTowels()
        {
            var canvas = Sys.Graphics.Canvas.GetFullScreen();
            Font font = PCScreenFont.DefaultFont;
            const int cols = 8, rows = 6;
            int[,] grid = new int[rows, cols];
            int cx = 0, cy = 0, turn = 1;
            bool horiz = true;
            int cell = Math.Min(((int)canvas.Width - 120) / cols, ((int)canvas.Height - 130) / rows);
            int offX = ((int)canvas.Width - cols * cell) / 2, offY = ((int)canvas.Height - rows * cell) / 2 + 10;

            bool HasMove()
            {
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                        if (grid[r, c] == 0 && ((c + 1 < cols && grid[r, c + 1] == 0) || (r + 1 < rows && grid[r + 1, c] == 0))) return true;
                return false;
            }

            while (HasMove())
            {
                int cx2 = horiz ? cx + 1 : cx, cy2 = horiz ? cy : cy + 1;
                bool valid = cx2 < cols && cy2 < rows && grid[cy, cx] == 0 && grid[cy2, cx2] == 0;

                canvas.Clear(Color.FromArgb(20, 30, 45));
                canvas.DrawString("BEACH TOWELS | Turn: " + (turn == 1 ? "P1 (Cyan)" : "P2 (Coral)") + " | " + (horiz ? "Horiz" : "Vert"), font, Color.White, offX, 16);
                canvas.DrawString("[WASD/Arrows] Move | [R] Rotate | [Enter] Place | [ESC] Quit", font, Color.GreenYellow, 20, (int)canvas.Height - 25);

                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                        canvas.DrawFilledRectangle(grid[r, c] == 0 ? Color.SandyBrown : grid[r, c] == 1 ? Color.Cyan : Color.Coral, offX + c * cell + 2, offY + r * cell + 2, cell - 4, cell - 4);

                if (cx2 < cols && cy2 < rows)
                    canvas.DrawRectangle(valid ? Color.Lime : Color.Red, offX + cx * cell + 3, offY + cy * cell + 3, horiz ? cell * 2 - 6 : cell - 6, horiz ? cell - 6 : cell * 2 - 6);

                canvas.Display();
                var k = Console.ReadKey(true).Key;
                if (k == ConsoleKey.Escape) { Console.Clear(); return; }
                if (k == ConsoleKey.R) horiz = !horiz;
                if ((k == ConsoleKey.W || k == ConsoleKey.UpArrow) && cy > 0) cy--;
                if ((k == ConsoleKey.S || k == ConsoleKey.DownArrow) && cy < rows - 1) cy++;
                if ((k == ConsoleKey.A || k == ConsoleKey.LeftArrow) && cx > 0) cx--;
                if ((k == ConsoleKey.D || k == ConsoleKey.RightArrow) && cx < cols - 1) cx++;
                if ((k == ConsoleKey.Enter || k == ConsoleKey.Spacebar) && valid) { grid[cy, cx] = turn; grid[cy2, cx2] = turn; BeepSafe(turn == 1 ? 580 : 480, 30); turn = turn == 1 ? 2 : 1; }
            }
            Thread.Sleep(1000);
            Console.Clear();
            Console.WriteLine("Beach Towels Over! Player " + (turn == 1 ? 2 : 1) + " wins!\n");
        }

        private void PlaySMB()
        {
            var canvas = Sys.Graphics.Canvas.GetFullScreen();
            Font font = PCScreenFont.DefaultFont;
            int sw = (int)canvas.Width, sh = (int)canvas.Height;
            string[] raw = {
                "................................................................................................",
                "................................................................................................",
                "........................................................................BBBB....................",
                ".....................?..................................................BBBB...........F........",
                ".....................................BBB?BBB......?....................................F........",
                "................?........B?B?B.........................................................F........",
                ".......................................................................................F........",
                ".......................................PP...........PP.................................F........",
                ".........................PP............PP...........PP..........B?B....................F........",
                "...........E.............PP.....E......PP....E......PP...................E.............F........",
                "GGGGGGGGGGGGGGGGGGGG.GGGGGGGGGGGGGGGGGGGGGGGGGGGG.GGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGG",
                "GGGGGGGGGGGGGGGGGGGG.GGGGGGGGGGGGGGGGGGGGGGGGGGGG.GGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGGG"
            };
            int rows = raw.Length, cols = raw[0].Length;
            char[,] map = new char[rows, cols];
            var goombas = new List<(double x, double y, double vx, bool alive)>();

            for (int r = 0; r < rows; r++)
                for (int c = 0; c < cols; c++) { map[r, c] = raw[r][c]; if (map[r, c] == 'E') { goombas.Add((c, r, -0.05, true)); map[r, c] = '.'; } }

            int tile = Math.Max(20, sh / rows), coins = 0;
            double mx = 2.0, my = 8.0, mvx = 0.0, mvy = 0.0;
            bool onGround = false, won = false;

            bool Solid(int r, int c) { if (c < 0 || c >= cols || r >= rows) return r >= rows; if (r < 0) return false; char t = map[r, c]; return t == 'G' || t == 'B' || t == '?' || t == 'U' || t == 'P'; }

            while (true)
            {
                mvx = 0;
                while (Console.KeyAvailable)
                {
                    var k = Console.ReadKey(true).Key;
                    if (k == ConsoleKey.Escape) { Console.Clear(); return; }
                    if (k == ConsoleKey.A || k == ConsoleKey.LeftArrow) mvx = -0.25;
                    if (k == ConsoleKey.D || k == ConsoleKey.RightArrow) mvx = 0.25;
                    if ((k == ConsoleKey.W || k == ConsoleKey.UpArrow || k == ConsoleKey.Spacebar) && onGround) { mvy = -0.58; onGround = false; BeepSafe(580, 25); }
                }

                double nx = Math.Max(0, mx + mvx);
                int cc = mvx >= 0 ? (int)(nx + 0.8) : (int)nx;
                if (!Solid((int)my, cc) && !Solid((int)(my + 0.8), cc)) mx = nx;

                mvy = Math.Min(0.6, mvy + 0.045);
                double ny = my + mvy;
                onGround = false;

                if (mvy > 0)
                {
                    int fr = (int)(ny + 0.9);
                    if (Solid(fr, (int)(mx + 0.15)) || Solid(fr, (int)(mx + 0.75))) { my = fr - 0.9; mvy = 0; onGround = true; }
                    else my = ny;
                }
                else if (mvy < 0)
                {
                    int hr = (int)ny, hc = (int)(mx + 0.45);
                    if (Solid(hr, hc)) { if (hr >= 0 && hr < rows && map[hr, hc] == '?') { map[hr, hc] = 'U'; coins++; BeepSafe(1319, 50); } my = hr + 1.0; mvy = 0; }
                    else my = ny;
                }

                if (my > rows) { BeepSafe(180, 220); break; }
                if ((int)(mx + 0.5) >= 87) { won = true; BeepSafe(784, 80); BeepSafe(1047, 160); break; }

                for (int i = 0; i < goombas.Count; i++)
                {
                    var g = goombas[i];
                    if (!g.alive) continue;
                    double ngx = g.x + g.vx;
                    int gc = g.vx < 0 ? (int)ngx : (int)(ngx + 0.8);
                    if (Solid((int)g.y, gc) || !Solid((int)g.y + 1, gc)) g.vx = -g.vx; else g.x = ngx;
                    if (Math.Abs(mx - g.x) < 0.75 && Math.Abs(my - g.y) < 0.8)
                    {
                        if (mvy > 0 && my < g.y - 0.2) { g.alive = false; mvy = -0.38; BeepSafe(440, 35); }
                        else { BeepSafe(180, 220); Console.Clear(); Console.WriteLine("Game Over! Coins: " + coins + "\n"); return; }
                    }
                    goombas[i] = g;
                }

                int cam = Math.Max(0, Math.Min((int)(mx * tile) - sw / 3, cols * tile - sw));
                canvas.Clear(Color.CornflowerBlue);
                for (int r = 0; r < rows; r++)
                    for (int c = cam / tile; c <= Math.Min(cols - 1, (cam + sw) / tile + 1); c++)
                    {
                        char t = map[r, c];
                        if (t == '.') continue;
                        Color col = t == 'G' ? Color.SaddleBrown : t == 'B' ? Color.Firebrick : t == '?' ? Color.Gold : t == 'U' ? Color.DimGray : t == 'P' ? Color.LimeGreen : Color.White;
                        canvas.DrawFilledRectangle(col, c * tile - cam, r * tile, tile, tile);
                    }
                foreach (var g in goombas) if (g.alive) canvas.DrawFilledRectangle(Color.Maroon, (int)(g.x * tile) - cam + 2, (int)(g.y * tile) + 4, tile - 4, tile - 4);
                canvas.DrawFilledRectangle(Color.Red, (int)(mx * tile) - cam + 3, (int)(my * tile) + 2, tile - 6, (int)(tile * 0.9));
                canvas.DrawString("WORLD 1-1 | COINS: " + coins + " | [A/D] Run [W/Space] Jump [ESC] Quit", font, Color.White, 16, 14);
                canvas.Display();
                Thread.Sleep(25);
            }
            Console.Clear();
            Console.WriteLine(won ? "COURSE CLEAR! Coins: " + coins + "\n" : "Game Over! Coins: " + coins + "\n");
        }

        private void RunAudioInfo()
        {
            Console.WriteLine("Driver: PC Speaker (PIT Ch 2) | Range: 37-32767 Hz");
            if (CliSelector.Confirm("Open Sound Test?", defaultYes: true))
                RunSoundTest();
        }

        private void RunSoundTest()
        {
            string[] tracks = { "Happy Town", "Meat Factory", "Trouble Dingle", "Gaster's Theme", "His Theme (Bonus)" };
            int sel = 0; bool gaster = false;
            Console.Clear(); Console.CursorVisible = false;

            while (true)
            {
                Console.SetCursorPosition(0, 0);
                Console.WriteLine("============ SOUND TEST ============\n");
                for (int i = 0; i < tracks.Length; i++)
                {
                    Console.ForegroundColor = i == sel ? ConsoleColor.Yellow : ConsoleColor.Gray;
                    Console.WriteLine(i == sel ? "  > " + tracks[i] + "              " : "    " + tracks[i] + "              ");
                }
                Console.ResetColor();
                Console.WriteLine("\n====================================");
                Console.WriteLine(gaster ? "* [ESC] to leave the room." : "[Up/Down] Select [Enter] Play [ESC] Exit");

                if (gaster)
                {
                    int[] gf = { 440, 466, 698, 466, 440, 466, 698, 466, 440, 466, 698, 466, 440, 466, 698, 466, 415, 440, 659, 440, 415, 440, 659, 440, 415, 440, 659, 440, 415, 440, 659, 440 };
                    for (int i = 0; i < gf.Length; i++) { if (Console.KeyAvailable && Console.ReadKey(true).Key == ConsoleKey.Escape) { gaster = false; break; } BeepSafe(gf[i], 230); Thread.Sleep(32); }
                    if (!gaster) break;
                    continue;
                }

                var k = Console.ReadKey(true).Key;
                if (k == ConsoleKey.Escape) break;
                if (k == ConsoleKey.UpArrow) sel = (sel - 1 + tracks.Length) % tracks.Length;
                if (k == ConsoleKey.DownArrow) sel = (sel + 1) % tracks.Length;
                if (k == ConsoleKey.Enter)
                {
                    if (sel == 0) PlaySeq(new[] { 440, 659, 554, 440, 415, 659, 494, 415, 370, 554, 440, 370, 330, 494, 415, 440 }, 260);
                    if (sel == 1) PlaySeq(new[] { 117, 117, 139, 117, 139, 117, 139, 117, 117, 117, 139, 117, 156, 139, 117, 104 }, 190);
                    if (sel == 2) PlaySeq(new[] { 698, 554, 415, 554, 740, 698, 622, 554, 698, 554, 415, 554, 831, 698, 622, 554 }, 170);
                    if (sel == 3) gaster = true;
                    if (sel == 4) PlaySeq(new[] { 349, 523, 466, 349, 392, 392, 466, 349, 523, 466, 349, 392, 466, 523 }, 320);
                }
            }
            Console.CursorVisible = true; Console.Clear();
            Console.WriteLine("* Thanks for your feedback!\n");
        }

        private void PlaySeq(int[] f, int dur) { for (int i = 0; i < f.Length; i++) { if (Console.KeyAvailable && Console.ReadKey(true).Key == ConsoleKey.Escape) return; BeepSafe(f[i], dur); Thread.Sleep(35); } }

        private double EvaluateExpression(string expr) { int p = 0; return ParseAdd(expr, ref p); }
        private double ParseAdd(string s, ref int p) { double l = ParseMul(s, ref p); while (p < s.Length) { while (p < s.Length && s[p] == ' ') p++; if (p < s.Length && (s[p] == '+' || s[p] == '-')) { char op = s[p++]; double r = ParseMul(s, ref p); l = op == '+' ? l + r : l - r; } else break; } return l; }
        private double ParseMul(string s, ref int p) { double l = ParsePow(s, ref p); while (p < s.Length) { while (p < s.Length && s[p] == ' ') p++; if (p < s.Length && (s[p] == '*' || s[p] == '/' || s[p] == '%')) { char op = s[p++]; double r = ParsePow(s, ref p); l = op == '*' ? l * r : op == '/' ? l / r : l % r; } else break; } return l; }
        private double ParsePow(string s, ref int p) { double b = ParseAtom(s, ref p); while (p < s.Length && s[p] == ' ') p++; if (p < s.Length && s[p] == '^') { p++; return Math.Pow(b, ParsePow(s, ref p)); } return b; }
        private double ParseAtom(string s, ref int p) { while (p < s.Length && s[p] == ' ') p++; if (p < s.Length && s[p] == '-') { p++; return -ParseAtom(s, ref p); } if (p < s.Length && s[p] == '(') { p++; double v = ParseAdd(s, ref p); if (p < s.Length && s[p] == ')') p++; return v; } int st = p; while (p < s.Length && (char.IsDigit(s[p]) || s[p] == '.')) p++; return double.Parse(s.Substring(st, p - st)); }

        private bool RunCountdown(int sec, string msg)
        {
            for (int rem = sec; rem > 0; rem--)
            {
                int fill = ((sec - rem) * 20) / sec;
                Console.Write("\r[" + new string('#', fill) + new string('-', 20 - fill) + "] " + rem + "s   ");
                for (int i = 0; i < 10; i++) { if (Console.KeyAvailable && Console.ReadKey(true).Key == ConsoleKey.Escape) { Console.WriteLine("\nCancelled."); return false; } Thread.Sleep(100); }
            }
            Console.WriteLine("\r[####################] " + msg + "          ");
            return true;
        }
        private void RunGame()
        {
            
        }
        private void RunStopwatch()
        {
            Console.WriteLine("[SPACE] Pause/Resume | [L] Lap | [ESC] Stop");
            Stopwatch sw = Stopwatch.StartNew(); int laps = 0;
            while (true)
            {
                string t = sw.Elapsed.Minutes.ToString("D2") + ":" + sw.Elapsed.Seconds.ToString("D2") + "." + (sw.Elapsed.Milliseconds / 100);
                if (Console.KeyAvailable)
                {
                    var k = Console.ReadKey(true).Key;
                    if (k == ConsoleKey.Escape) { Console.WriteLine("\nFinal: " + t); break; }
                    if (k == ConsoleKey.Spacebar) { if (sw.IsRunning) sw.Stop(); else sw.Start(); }
                    if (k == ConsoleKey.L) Console.WriteLine("\rLap " + (++laps) + ": " + t + "       ");
                }
                if (sw.IsRunning) Console.Write("\rElapsed: " + t + "   ");
                Thread.Sleep(50);
            }
        }

        private void HandleShutdown(string[] args)
        {
            string mode = "/s"; int delay = 0;
            for (int i = 0; i < args.Length; i++) { string a = args[i].ToLower(); if (a == "/s" || a == "/r" || a == "/h" || a == "/m") mode = a; else if (a == "/t" && i + 1 < args.Length && int.TryParse(args[i + 1], out int d)) { delay = d; i++; } }
            if (mode == "/m") { RunSecretMatrix(); return; }
            if (delay > 0 && !RunCountdown(delay, "Executing...")) return;
            if (mode == "/h") Sys.Power.Halt(); else if (mode == "/r") Sys.Power.Reboot(); else Sys.Power.Shutdown();
        }

        private void RunSecretMatrix()
        {
            Console.Clear(); Console.CursorVisible = false;
            int w = 78, h = 22; Random rng = new Random(); int[] drops = new int[w];
            for (int i = 0; i < w; i++) drops[i] = rng.Next(h);
            const string g = "01SINEOS#@%&*+=<>";
            while (true)
            {
                if (Console.KeyAvailable && Console.ReadKey(true).Key == ConsoleKey.Escape) break;
                for (int x = 0; x < w; x += 2)
                {
                    Console.SetCursorPosition(x, drops[x]); Console.ForegroundColor = ConsoleColor.White; Console.Write(g[rng.Next(g.Length)]);
                    Console.SetCursorPosition(x, (drops[x] - 1 + h) % h); Console.ForegroundColor = ConsoleColor.Green; Console.Write(g[rng.Next(g.Length)]);
                    Console.SetCursorPosition(x, (drops[x] - 6 + h) % h); Console.Write(' ');
                    drops[x] = (drops[x] + 1) % h;
                }
                Thread.Sleep(55);
            }
            Console.CursorVisible = true; Console.ResetColor(); Console.Clear();
        }

        private List<string> ParseArguments(string input)
        {
            var args = new List<string>(); string cur = ""; bool q = false;
            foreach (char c in input) { if (c == '"') q = !q; else if (c == ' ' && !q) { if (cur.Length > 0) { args.Add(cur); cur = ""; } } else cur += c; }
            if (cur.Length > 0) args.Add(cur);
            return args;
        }
    }
}
