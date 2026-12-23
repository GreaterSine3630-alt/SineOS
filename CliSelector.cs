using System;
using System.Collections.Generic;

namespace SineOS
{
    public static class CliSelector
    {
        // 1. Single-Choice Menu (Up/Down/W/S to move, Enter/Space to select, ESC to cancel -> returns -1)
        public static int Select(string title, string[] options, int initialIndex = 0, ConsoleColor highlightColor = ConsoleColor.Yellow)
        {
            if (options == null || options.Length == 0) return -1;

            int selected = Math.Max(0, Math.Min(options.Length - 1, initialIndex));
            bool prevCursor = true;
            try { prevCursor = Console.CursorVisible; Console.CursorVisible = false; } catch { }

            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("=== " + title + " ===");
            Console.ResetColor();

            int startTop = Console.CursorTop;
            // Reserve lines so scrolling doesn't misalign CursorTop
            for (int i = 0; i < options.Length + 2; i++) Console.WriteLine();
            int actualTop = Math.Max(0, Console.CursorTop - (options.Length + 2));

            while (true)
            {
                for (int i = 0; i < options.Length; i++)
                {
                    Console.SetCursorPosition(0, actualTop + i);
                    if (i == selected)
                    {
                        Console.ForegroundColor = highlightColor;
                        Console.Write("  > " + options[i] + "          ");
                    }
                    else
                    {
                        Console.ForegroundColor = ConsoleColor.Gray;
                        Console.Write("    " + options[i] + "          ");
                    }
                }

                Console.SetCursorPosition(0, actualTop + options.Length + 1);
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.Write("[Up/Down] Move   [Enter] Select   [ESC] Cancel   ");
                Console.ResetColor();

                var key = Console.ReadKey(true).Key;
                if (key == ConsoleKey.UpArrow || key == ConsoleKey.W)
                {
                    selected = (selected - 1 + options.Length) % options.Length;
                    BeepSafe(440, 15);
                }
                else if (key == ConsoleKey.DownArrow || key == ConsoleKey.S)
                {
                    selected = (selected + 1) % options.Length;
                    BeepSafe(440, 15);
                }
                else if (key == ConsoleKey.Enter || key == ConsoleKey.Spacebar)
                {
                    BeepSafe(660, 25);
                    Console.SetCursorPosition(0, actualTop + options.Length + 2);
                    try { Console.CursorVisible = prevCursor; } catch { }
                    return selected;
                }
                else if (key == ConsoleKey.Escape)
                {
                    BeepSafe(260, 25);
                    Console.SetCursorPosition(0, actualTop + options.Length + 2);
                    try { Console.CursorVisible = prevCursor; } catch { }
                    return -1;
                }
            }
        }

        // 2. Multi-Select Checklist ([Space] toggles [X], [Enter] confirms, [ESC] cancels -> returns null)
        public static List<int> MultiSelect(string title, string[] options, bool[] defaultChecked = null)
        {
            if (options == null || options.Length == 0) return new List<int>();

            bool[] checkedItems = new bool[options.Length];
            if (defaultChecked != null)
            {
                for (int i = 0; i < Math.Min(options.Length, defaultChecked.Length); i++)
                    checkedItems[i] = defaultChecked[i];
            }

            int cursor = 0;
            bool prevCursor = true;
            try { prevCursor = Console.CursorVisible; Console.CursorVisible = false; } catch { }

            Console.WriteLine();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("=== " + title + " ===");
            Console.ResetColor();

            for (int i = 0; i < options.Length + 2; i++) Console.WriteLine();
            int actualTop = Math.Max(0, Console.CursorTop - (options.Length + 2));

            while (true)
            {
                for (int i = 0; i < options.Length; i++)
                {
                    Console.SetCursorPosition(0, actualTop + i);
                    string box = checkedItems[i] ? "[X] " : "[ ] ";
                    if (i == cursor)
                    {
                        Console.ForegroundColor = ConsoleColor.Yellow;
                        Console.Write("  > " + box + options[i] + "          ");
                    }
                    else
                    {
                        Console.ForegroundColor = checkedItems[i] ? ConsoleColor.Green : ConsoleColor.Gray;
                        Console.Write("    " + box + options[i] + "          ");
                    }
                }

                Console.SetCursorPosition(0, actualTop + options.Length + 1);
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.Write("[Up/Down] Move   [Space] Toggle   [Enter] Confirm   [ESC] Cancel   ");
                Console.ResetColor();

                var key = Console.ReadKey(true).Key;
                if (key == ConsoleKey.UpArrow || key == ConsoleKey.W)
                {
                    cursor = (cursor - 1 + options.Length) % options.Length;
                }
                else if (key == ConsoleKey.DownArrow || key == ConsoleKey.S)
                {
                    cursor = (cursor + 1) % options.Length;
                }
                else if (key == ConsoleKey.Spacebar)
                {
                    checkedItems[cursor] = !checkedItems[cursor];
                    BeepSafe(checkedItems[cursor] ? 580 : 380, 18);
                }
                else if (key == ConsoleKey.Enter)
                {
                    BeepSafe(720, 30);
                    Console.SetCursorPosition(0, actualTop + options.Length + 2);
                    try { Console.CursorVisible = prevCursor; } catch { }
                    var result = new List<int>();
                    for (int i = 0; i < checkedItems.Length; i++)
                        if (checkedItems[i]) result.Add(i);
                    return result;
                }
                else if (key == ConsoleKey.Escape)
                {
                    Console.SetCursorPosition(0, actualTop + options.Length + 2);
                    try { Console.CursorVisible = prevCursor; } catch { }
                    return null;
                }
            }
        }

        // 3. Inline Yes / No Confirmation (Left/Right or Y/N + Enter)
        public static bool Confirm(string prompt, bool defaultYes = true)
        {
            bool choice = defaultYes;
            bool prevCursor = true;
            try { prevCursor = Console.CursorVisible; Console.CursorVisible = false; } catch { }

            int top = Console.CursorTop;
            while (true)
            {
                Console.SetCursorPosition(0, top);
                Console.ForegroundColor = ConsoleColor.White;
                Console.Write(prompt + "  ");

                Console.ForegroundColor = choice ? ConsoleColor.Black : ConsoleColor.Gray;
                Console.BackgroundColor = choice ? ConsoleColor.Green : ConsoleColor.Black;
                Console.Write(" [ YES ] ");

                Console.ResetColor();
                Console.Write(" ");

                Console.ForegroundColor = !choice ? ConsoleColor.Black : ConsoleColor.Gray;
                Console.BackgroundColor = !choice ? ConsoleColor.Red : ConsoleColor.Black;
                Console.Write(" [ NO ] ");

                Console.ResetColor();
                Console.Write("   ");

                var key = Console.ReadKey(true).Key;
                if (key == ConsoleKey.LeftArrow || key == ConsoleKey.RightArrow || key == ConsoleKey.Tab)
                    choice = !choice;
                else if (key == ConsoleKey.Y) { choice = true; break; }
                else if (key == ConsoleKey.N) { choice = false; break; }
                else if (key == ConsoleKey.Enter || key == ConsoleKey.Spacebar) break;
                else if (key == ConsoleKey.Escape) { choice = false; break; }
            }

            Console.WriteLine();
            try { Console.CursorVisible = prevCursor; } catch { }
            return choice;
        }

        // 4. Interactive Numeric Slider ([Left/Right] adjust, [Enter] confirm)
        public static int Slider(string label, int min, int max, int initial, int step = 1)
        {
            int val = Math.Max(min, Math.Min(max, initial));
            bool prevCursor = true;
            try { prevCursor = Console.CursorVisible; Console.CursorVisible = false; } catch { }

            int top = Console.CursorTop;
            const int barWidth = 24;

            while (true)
            {
                int filled = max > min ? ((val - min) * barWidth) / (max - min) : barWidth;
                string bar = new string('#', filled) + new string('-', barWidth - filled);

                Console.SetCursorPosition(0, top);
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.Write(label + ": ");
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.Write("[" + bar + "] " + val + " / " + max + "     ");
                Console.ResetColor();

                var key = Console.ReadKey(true).Key;
                if (key == ConsoleKey.LeftArrow || key == ConsoleKey.A)
                    val = Math.Max(min, val - step);
                else if (key == ConsoleKey.RightArrow || key == ConsoleKey.D)
                    val = Math.Min(max, val + step);
                else if (key == ConsoleKey.Enter || key == ConsoleKey.Spacebar || key == ConsoleKey.Escape)
                    break;
            }

            Console.WriteLine();
            try { Console.CursorVisible = prevCursor; } catch { }
            return val;
        }

        private static void BeepSafe(int freq, int ms)
        {
            try { Console.Beep(freq, ms); } catch { }
        }
    }
}
