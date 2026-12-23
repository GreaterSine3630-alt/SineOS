using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;

namespace SineOS
{
    public enum SbxOp : byte
    {
        Nop = 0x00,
        PrintStr = 0x01,
        PrintExpr = 0x02,
        LetExpr = 0x03,
        InputVar = 0x04,
        JumpLine = 0x05,
        JumpIfTrue = 0x06,
        GosubLine = 0x07,
        Return = 0x08,
        Beep = 0x09,
        Sleep = 0x0A,
        Cls = 0x0B,
        Color = 0x0C,
        Plot = 0x0D,
        Rect = 0x0E,

        // OS & Filesystem Opcodes
        WriteFile = 0x10,
        AppendFile = 0x11,
        ReadFile = 0x12,
        DelFile = 0x13,
        MkDir = 0x14,
        ListFiles = 0x15,
        MsgBox = 0x16,
        ExecSbx = 0x17,
        Reboot = 0x18,

        // 2D Sprite & Graphics Opcodes
        ScreenClear = 0x20,
        SpriteCreate = 0x21,
        SpriteMove = 0x22,
        SpriteDelete = 0x23,
        SpriteLoadBmp = 0x24,
        FlipDisplay = 0x25,

        // GUI Window Opcodes
        WinCreate = 0x30,
        WinLabel = 0x31,
        WinButton = 0x32,
        WinShow = 0x33,
        WinClose = 0x34,

        End = 0xFF
    }

    public class SbxInstruction
    {
        public int LineNumber;
        public SbxOp Op;
        public string Arg1 = "";
        public string Arg2 = "";
        public string Arg3 = "";
        public string Arg4 = "";
        public string Arg5 = "";
        public string Arg6 = "";
    }

    public static class SineBasic
    {
        public static void RunInteractive(string filePath = null)
        {
            if (!string.IsNullOrEmpty(filePath))
            {
                if (!File.Exists(filePath))
                {
                    Console.WriteLine("BASIC Error: File not found '" + filePath + "'");
                    return;
                }
                string[] lines = File.ReadAllLines(filePath);
                var prog = CompileSourceToBytecode(lines);
                ExecuteBytecode(prog);
                return;
            }

            Console.Clear();
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("=========================================");
            Console.WriteLine("      SineBASIC v1.2 (2D/GUI + SBX)      ");
            Console.WriteLine("=========================================");
            Console.ResetColor();
            Console.WriteLine("Enter numbered lines (e.g. 10 PRINT \"HI\") or commands:");
            Console.WriteLine("  RUN | LIST | NEW | SAVE <file.bas> | LOAD <file.bas> | BUILD <out.sbx> | EXIT\n");

            var programLines = new SortedDictionary<int, string>();

            while (true)
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.Write("BASIC> ");
                Console.ResetColor();

                string input = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(input)) continue;
                string trimmed = input.Trim();

                int spaceIdx = trimmed.IndexOf(' ');
                string firstTok = spaceIdx > 0 ? trimmed.Substring(0, spaceIdx) : trimmed;
                if (int.TryParse(firstTok, out int lineNum))
                {
                    if (spaceIdx < 0) programLines.Remove(lineNum);
                    else programLines[lineNum] = trimmed.Substring(spaceIdx + 1).Trim();
                    continue;
                }

                string[] parts = trimmed.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                string cmd = parts[0].ToUpper();
                string arg = parts.Length > 1 ? parts[1].Trim() : "";

                if (cmd == "EXIT" || cmd == "QUIT") { Console.Clear(); break; }
                else if (cmd == "NEW") { programLines.Clear(); Console.WriteLine("Memory cleared."); }
                else if (cmd == "LIST") { foreach (var kv in programLines) Console.WriteLine(kv.Key + " " + kv.Value); }
                else if (cmd == "RUN")
                {
                    var bytecode = CompileSourceToBytecode(BuildSourceArray(programLines));
                    ExecuteBytecode(bytecode);
                }
                else if (cmd == "SAVE" && !string.IsNullOrEmpty(arg))
                {
                    File.WriteAllLines(arg, BuildSourceArray(programLines));
                    Console.WriteLine("Saved " + programLines.Count + " lines to '" + arg + "'.");
                }
                else if (cmd == "LOAD" && !string.IsNullOrEmpty(arg))
                {
                    if (!File.Exists(arg)) { Console.WriteLine("Not found: " + arg); continue; }
                    programLines.Clear();
                    int autoNum = 10;
                    foreach (string raw in File.ReadAllLines(arg))
                    {
                        string t = raw.Trim();
                        if (string.IsNullOrEmpty(t)) continue;
                        int sp = t.IndexOf(' ');
                        if (sp > 0 && int.TryParse(t.Substring(0, sp), out int ln)) programLines[ln] = t.Substring(sp + 1).Trim();
                        else { programLines[autoNum] = t; autoNum += 10; }
                    }
                    Console.WriteLine("Loaded '" + arg + "' (" + programLines.Count + " lines).");
                }
                else if (cmd == "BUILD" && !string.IsNullOrEmpty(arg))
                {
                    var bytecode = CompileSourceToBytecode(BuildSourceArray(programLines));
                    SaveSbxExecutable(arg, bytecode);
                    Console.WriteLine("Compiled standalone executable: '" + arg + "' (" + bytecode.Count + " instructions).");
                }
                else
                {
                    var immediate = CompileSourceToBytecode(new[] { "10 " + trimmed });
                    ExecuteBytecode(immediate);
                }
            }
        }

        public static void CompileFileToSbx(string basPath, string sbxPath)
        {
            if (!File.Exists(basPath))
            {
                Console.WriteLine("Compile error: Source not found '" + basPath + "'");
                return;
            }
            string[] lines = File.ReadAllLines(basPath);
            var bytecode = CompileSourceToBytecode(lines);
            SaveSbxExecutable(sbxPath, bytecode);
            Console.WriteLine("Compiled '" + basPath + "' -> '" + sbxPath + "' (" + bytecode.Count + " SBX ops).");
        }

        public static void RunSbxExecutable(string sbxPath)
        {
            if (!File.Exists(sbxPath))
            {
                Console.WriteLine("Exec error: Executable not found '" + sbxPath + "'");
                return;
            }
            try
            {
                var bytecode = LoadSbxExecutable(sbxPath);
                ExecuteBytecode(bytecode);
            }
            catch (Exception ex)
            {
                Console.WriteLine("SBX Runtime Error: " + ex.Message);
            }
        }

        private static string[] BuildSourceArray(SortedDictionary<int, string> map)
        {
            var list = new List<string>(map.Count);
            foreach (var kv in map) list.Add(kv.Key + " " + kv.Value);
            return list.ToArray();
        }

        public static List<SbxInstruction> CompileSourceToBytecode(string[] rawLines)
        {
            var sorted = new SortedDictionary<int, string>();
            int autoLine = 10;

            for (int i = 0; i < rawLines.Length; i++)
            {
                string line = rawLines[i].Trim();
                if (string.IsNullOrEmpty(line)) continue;
                int sp = line.IndexOf(' ');
                if (sp > 0 && int.TryParse(line.Substring(0, sp), out int ln))
                {
                    sorted[ln] = line.Substring(sp + 1).Trim();
                    autoLine = ln + 10;
                }
                else
                {
                    sorted[autoLine] = line;
                    autoLine += 10;
                }
            }

            var code = new List<SbxInstruction>();

            foreach (var kv in sorted)
            {
                int ln = kv.Key;
                string stmt = kv.Value;
                if (stmt.StartsWith("REM", StringComparison.OrdinalIgnoreCase) || stmt.StartsWith("'")) continue;

                int sp = stmt.IndexOf(' ');
                string kw = (sp > 0 ? stmt.Substring(0, sp) : stmt).ToUpper();
                string rest = sp > 0 ? stmt.Substring(sp + 1).Trim() : "";

                if (kw == "PRINT" || kw == "?")
                {
                    if (rest.StartsWith("\"") && rest.EndsWith("\"") && rest.Length >= 2)
                        code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.PrintStr, Arg1 = rest.Substring(1, rest.Length - 2) });
                    else
                        code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.PrintExpr, Arg1 = rest });
                }
                else if (kw == "LET")
                {
                    int eq = rest.IndexOf('=');
                    if (eq > 0)
                        code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.LetExpr, Arg1 = rest.Substring(0, eq).Trim().ToUpper(), Arg2 = rest.Substring(eq + 1).Trim() });
                }
                else if (kw == "INPUT")
                {
                    string prompt = "? ";
                    string varName = rest;
                    int semi = rest.IndexOf(';');
                    if (semi > 0)
                    {
                        prompt = rest.Substring(0, semi).Trim().Trim('"');
                        varName = rest.Substring(semi + 1).Trim();
                    }
                    code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.InputVar, Arg1 = varName.ToUpper(), Arg2 = prompt });
                }
                else if (kw == "GOTO") code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.JumpLine, Arg1 = rest });
                else if (kw == "GOSUB") code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.GosubLine, Arg1 = rest });
                else if (kw == "RETURN") code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.Return });
                else if (kw == "IF")
                {
                    int thenIdx = rest.IndexOf("THEN", StringComparison.OrdinalIgnoreCase);
                    if (thenIdx > 0)
                    {
                        string cond = rest.Substring(0, thenIdx).Trim();
                        string target = rest.Substring(thenIdx + 4).Trim();
                        if (target.StartsWith("GOTO ", StringComparison.OrdinalIgnoreCase)) target = target.Substring(5).Trim();
                        code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.JumpIfTrue, Arg1 = cond, Arg2 = target });
                    }
                }
                else if (kw == "BEEP")
                {
                    string[] p = SplitCsvArgs(rest);
                    code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.Beep, Arg1 = p.Length > 0 ? p[0] : "523", Arg2 = p.Length > 1 ? p[1] : "120" });
                }
                else if (kw == "SLEEP" || kw == "WAIT") code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.Sleep, Arg1 = string.IsNullOrEmpty(rest) ? "500" : rest });
                else if (kw == "CLS") code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.Cls });
                else if (kw == "COLOR") code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.Color, Arg1 = rest });
                else if (kw == "PLOT")
                {
                    string[] p = SplitCsvArgs(rest);
                    if (p.Length >= 3) code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.Plot, Arg1 = p[0], Arg2 = p[1], Arg3 = p[2] });
                }
                else if (kw == "RECT")
                {
                    string[] p = SplitCsvArgs(rest);
                    if (p.Length >= 4) code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.Rect, Arg1 = p[0], Arg2 = p[1], Arg3 = p[2], Arg4 = p[3] });
                }
                // OS & Filesystem Keywords
                else if (kw == "WRITEFILE")
                {
                    string[] p = SplitCsvArgs(rest);
                    if (p.Length >= 2) code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.WriteFile, Arg1 = p[0], Arg2 = p[1] });
                }
                else if (kw == "APPENDFILE")
                {
                    string[] p = SplitCsvArgs(rest);
                    if (p.Length >= 2) code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.AppendFile, Arg1 = p[0], Arg2 = p[1] });
                }
                else if (kw == "READFILE")
                {
                    string[] p = SplitCsvArgs(rest);
                    if (p.Length >= 2) code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.ReadFile, Arg1 = p[0], Arg2 = p[1].ToUpper() });
                }
                else if (kw == "DELFILE" || kw == "DELETE") code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.DelFile, Arg1 = rest });
                else if (kw == "MKDIR") code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.MkDir, Arg1 = rest });
                else if (kw == "FILES" || kw == "DIR") code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.ListFiles, Arg1 = string.IsNullOrEmpty(rest) ? "\"/disk\"" : rest });
                else if (kw == "MSGBOX")
                {
                    string[] p = SplitCsvArgs(rest);
                    code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.MsgBox, Arg1 = p.Length > 1 ? p[0] : "\"SineBASIC\"", Arg2 = p.Length > 1 ? p[1] : p[0] });
                }
                else if (kw == "EXEC") code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.ExecSbx, Arg1 = rest });
                else if (kw == "REBOOT") code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.Reboot });

                // 2D Sprite & Graphics Keywords
                else if (kw == "SCREEN")
                {
                    string[] p = SplitCsvArgs(rest);
                    code.Add(new SbxInstruction
                    {
                        LineNumber = ln,
                        Op = SbxOp.ScreenClear,
                        Arg1 = p.Length > 0 ? p[0] : "0",
                        Arg2 = p.Length > 1 ? p[1] : "0",
                        Arg3 = p.Length > 2 ? p[2] : "0"
                    });
                }
                else if (kw == "SPRITE")
                {
                    string[] p = SplitCsvArgs(rest);
                    if (p.Length >= 5)
                    {
                        code.Add(new SbxInstruction
                        {
                            LineNumber = ln,
                            Op = SbxOp.SpriteCreate,
                            Arg1 = p[0], // id
                            Arg2 = p[1], // x
                            Arg3 = p[2], // y
                            Arg4 = p[3], // w
                            Arg5 = p[4], // h
                            Arg6 = p.Length > 5 ? p[5] : "\"Cyan\"" // color
                        });
                    }
                }
                else if (kw == "MOVESPRITE")
                {
                    string[] p = SplitCsvArgs(rest);
                    if (p.Length >= 3)
                        code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.SpriteMove, Arg1 = p[0], Arg2 = p[1], Arg3 = p[2] });
                }
                else if (kw == "DELSPRITE")
                {
                    code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.SpriteDelete, Arg1 = rest });
                }
                else if (kw == "LOADBMP")
                {
                    string[] p = SplitCsvArgs(rest);
                    if (p.Length >= 2)
                        code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.SpriteLoadBmp, Arg1 = p[0], Arg2 = p[1], Arg3 = p.Length > 2 ? p[2] : "1" });
                }
                else if (kw == "FLIP")
                {
                    code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.FlipDisplay });
                }

                // GUI Window Keywords
                else if (kw == "WINDOW")
                {
                    string[] p = SplitCsvArgs(rest);
                    code.Add(new SbxInstruction
                    {
                        LineNumber = ln,
                        Op = SbxOp.WinCreate,
                        Arg1 = p.Length > 0 ? p[0] : "\"SineBASIC Window\"",
                        Arg2 = p.Length > 1 ? p[1] : "440",
                        Arg3 = p.Length > 2 ? p[2] : "260"
                    });
                }
                else if (kw == "WINLABEL")
                {
                    string[] p = SplitCsvArgs(rest);
                    if (p.Length >= 3)
                        code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.WinLabel, Arg1 = p[0], Arg2 = p[1], Arg3 = p[2] });
                }
                else if (kw == "WINBUTTON")
                {
                    string[] p = SplitCsvArgs(rest);
                    if (p.Length >= 6)
                        code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.WinButton, Arg1 = p[0], Arg2 = p[1], Arg3 = p[2], Arg4 = p[3], Arg5 = p[4], Arg6 = p[5] });
                }
                else if (kw == "WINSHOW")
                {
                    code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.WinShow });
                }
                else if (kw == "WINCLOSE")
                {
                    code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.WinClose });
                }
                else if (kw == "END" || kw == "STOP") code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.End });
                else if (stmt.Contains("="))
                {
                    int eq = stmt.IndexOf('=');
                    code.Add(new SbxInstruction { LineNumber = ln, Op = SbxOp.LetExpr, Arg1 = stmt.Substring(0, eq).Trim().ToUpper(), Arg2 = stmt.Substring(eq + 1).Trim() });
                }
            }

            code.Add(new SbxInstruction { LineNumber = 999999, Op = SbxOp.End });
            return code;
        }

        private static string[] SplitCsvArgs(string input)
        {
            var list = new List<string>();
            bool inQuote = false;
            int start = 0;
            for (int i = 0; i < input.Length; i++)
            {
                if (input[i] == '"') inQuote = !inQuote;
                else if (input[i] == ',' && !inQuote)
                {
                    list.Add(input.Substring(start, i - start).Trim());
                    start = i + 1;
                }
            }
            if (start <= input.Length)
                list.Add(input.Substring(start).Trim());
            return list.ToArray();
        }

        public static void SaveSbxExecutable(string path, List<SbxInstruction> code)
        {
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var bw = new BinaryWriter(fs, Encoding.UTF8))
            {
                bw.Write((byte)'S');
                bw.Write((byte)'B');
                bw.Write((byte)'X');
                bw.Write((byte)'2');
                bw.Write((ushort)2);
                bw.Write(code.Count);

                for (int i = 0; i < code.Count; i++)
                {
                    var ins = code[i];
                    bw.Write(ins.LineNumber);
                    bw.Write((byte)ins.Op);
                    bw.Write(ins.Arg1 ?? "");
                    bw.Write(ins.Arg2 ?? "");
                    bw.Write(ins.Arg3 ?? "");
                    bw.Write(ins.Arg4 ?? "");
                    bw.Write(ins.Arg5 ?? "");
                    bw.Write(ins.Arg6 ?? "");
                }
            }
        }

        public static List<SbxInstruction> LoadSbxExecutable(string path)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read))
            using (var br = new BinaryReader(fs, Encoding.UTF8))
            {
                byte b0 = br.ReadByte(), b1 = br.ReadByte(), b2 = br.ReadByte(), b3 = br.ReadByte();
                if (b0 != 'S' || b1 != 'B' || b2 != 'X' || (b3 != '1' && b3 != '2'))
                    throw new Exception("Invalid executable format (missing SBX header).");

                ushort ver = br.ReadUInt16();
                int count = br.ReadInt32();
                var code = new List<SbxInstruction>(count);

                for (int i = 0; i < count; i++)
                {
                    code.Add(new SbxInstruction
                    {
                        LineNumber = br.ReadInt32(),
                        Op = (SbxOp)br.ReadByte(),
                        Arg1 = br.ReadString(),
                        Arg2 = br.ReadString(),
                        Arg3 = br.ReadString(),
                        Arg4 = br.ReadString(),
                        Arg5 = ver >= 2 ? br.ReadString() : "",
                        Arg6 = ver >= 2 ? br.ReadString() : ""
                    });
                }
                return code;
            }
        }

        private class RuntimeContext
        {
            public Dictionary<string, double> Vars = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, string> StrVars = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public Dictionary<int, Sprite2D> Sprites = new Dictionary<int, Sprite2D>();
            public HashSet<ConsoleKey> KeysThisFrame = new HashSet<ConsoleKey>();
            public Color BgColor = Color.Black;
            public GuiWindow ActiveWindow = null;
            public int PendingButtonJumpLine = -1;
        }

        public static void ExecuteBytecode(List<SbxInstruction> code)
        {
            var rt = new RuntimeContext();
            var lineIndex = new Dictionary<int, int>();
            var callStack = new Stack<int>();
            bool usedGraphics = false;

            for (int i = 0; i < code.Count; i++)
            {
                if (!lineIndex.ContainsKey(code[i].LineNumber))
                    lineIndex[code[i].LineNumber] = i;
            }

            Canvas canvas = Canvas.GetFullScreen();
            int sw = (int)canvas.Width;
            int sh = (int)canvas.Height;
            MouseHelper.Init(sw, sh);

            int pc = 0;
            int steps = 0;

            while (pc >= 0 && pc < code.Count)
            {
                rt.KeysThisFrame.Clear();
                while (Console.KeyAvailable)
                {
                    var k = Console.ReadKey(true).Key;
                    if (k == ConsoleKey.Escape)
                    {
                        if (usedGraphics) Console.Clear();
                        Console.WriteLine("\n[BREAK]");
                        return;
                    }
                    rt.KeysThisFrame.Add(k);
                }

                MouseHelper.Update(sw, sh);
                rt.Vars["MOUSEX"] = MouseHelper.X;
                rt.Vars["MOUSEY"] = MouseHelper.Y;
                rt.Vars["MOUSECLICK"] = MouseHelper.LeftClicked ? 1 : 0;
                rt.Vars["MOUSEDOWN"] = MouseHelper.LeftDown ? 1 : 0;
                rt.Vars["SCREENW"] = sw;
                rt.Vars["SCREENH"] = sh;

                if (++steps > 500000)
                {
                    Console.WriteLine("\n[SBX: Execution step limit reached]");
                    break;
                }

                var ins = code[pc];
                switch (ins.Op)
                {
                    case SbxOp.PrintStr:
                        Console.WriteLine(ins.Arg1);
                        break;

                    case SbxOp.PrintExpr:
                        if (ins.Arg1.EndsWith("$") || ins.Arg1.Contains("\""))
                            Console.WriteLine(EvalStr(ins.Arg1, rt));
                        else
                            Console.WriteLine(EvalNum(ins.Arg1, rt));
                        break;

                    case SbxOp.LetExpr:
                        if (ins.Arg1.EndsWith("$"))
                            rt.StrVars[ins.Arg1] = EvalStr(ins.Arg2, rt);
                        else
                            rt.Vars[ins.Arg1] = EvalNum(ins.Arg2, rt);
                        break;

                    case SbxOp.InputVar:
                        Console.Write(ins.Arg2);
                        string userIn = Console.ReadLine() ?? "";
                        if (ins.Arg1.EndsWith("$")) rt.StrVars[ins.Arg1] = userIn;
                        else rt.Vars[ins.Arg1] = double.TryParse(userIn, out double d) ? d : 0;
                        break;

                    case SbxOp.JumpLine:
                        if (int.TryParse(ins.Arg1, out int jLine) && lineIndex.TryGetValue(jLine, out int jPc))
                        {
                            pc = jPc;
                            continue;
                        }
                        break;

                    case SbxOp.JumpIfTrue:
                        if (EvalCondition(ins.Arg1, rt) && int.TryParse(ins.Arg2, out int tLine) && lineIndex.TryGetValue(tLine, out int tPc))
                        {
                            pc = tPc;
                            continue;
                        }
                        break;

                    case SbxOp.GosubLine:
                        if (int.TryParse(ins.Arg1, out int gLine) && lineIndex.TryGetValue(gLine, out int gPc))
                        {
                            callStack.Push(pc + 1);
                            pc = gPc;
                            continue;
                        }
                        break;

                    case SbxOp.Return:
                        if (callStack.Count > 0)
                        {
                            pc = callStack.Pop();
                            continue;
                        }
                        break;

                    case SbxOp.Beep:
                        int freq = (int)EvalNum(ins.Arg1, rt);
                        int dur = (int)EvalNum(ins.Arg2, rt);
                        try { Console.Beep(Math.Max(37, Math.Min(32000, freq)), Math.Max(10, dur)); } catch { }
                        break;

                    case SbxOp.Sleep:
                        int ms = (int)EvalNum(ins.Arg1, rt);
                        Thread.Sleep(Math.Max(1, Math.Min(10000, ms)));
                        break;

                    case SbxOp.Cls:
                        Console.Clear();
                        break;

                    case SbxOp.Color:
                        if (Enum.TryParse(ins.Arg1, true, out ConsoleColor cc))
                            Console.ForegroundColor = cc;
                        break;

                    case SbxOp.Plot:
                        {
                            usedGraphics = true;
                            int px = (int)EvalNum(ins.Arg1, rt);
                            int py = (int)EvalNum(ins.Arg2, rt);
                            canvas.DrawFilledRectangle(Color.Cyan, px, py, 6, 6);
                            canvas.Display();
                        }
                        break;

                    case SbxOp.Rect:
                        {
                            usedGraphics = true;
                            int rx = (int)EvalNum(ins.Arg1, rt);
                            int ry = (int)EvalNum(ins.Arg2, rt);
                            int rw = (int)EvalNum(ins.Arg3, rt);
                            int rh = (int)EvalNum(ins.Arg4, rt);
                            canvas.DrawFilledRectangle(Color.LimeGreen, rx, ry, rw, rh);
                            canvas.Display();
                        }
                        break;

                    // OS & Filesystem Execution
                    case SbxOp.WriteFile:
                        try { File.WriteAllText(EvalStr(ins.Arg1, rt), EvalStr(ins.Arg2, rt)); }
                        catch (Exception ex) { Console.WriteLine("WRITEFILE Error: " + ex.Message); }
                        break;

                    case SbxOp.AppendFile:
                        try { File.AppendAllText(EvalStr(ins.Arg1, rt), EvalStr(ins.Arg2, rt) + "\n"); }
                        catch (Exception ex) { Console.WriteLine("APPENDFILE Error: " + ex.Message); }
                        break;

                    case SbxOp.ReadFile:
                        try
                        {
                            string path = EvalStr(ins.Arg1, rt);
                            rt.StrVars[ins.Arg2] = File.Exists(path) ? File.ReadAllText(path) : "";
                        }
                        catch { rt.StrVars[ins.Arg2] = ""; }
                        break;

                    case SbxOp.DelFile:
                        try { string p = EvalStr(ins.Arg1, rt); if (File.Exists(p)) File.Delete(p); }
                        catch { }
                        break;

                    case SbxOp.MkDir:
                        try { string p = EvalStr(ins.Arg1, rt); if (!Directory.Exists(p)) Directory.CreateDirectory(p); }
                        catch { }
                        break;

                    case SbxOp.ListFiles:
                        try
                        {
                            string path = EvalStr(ins.Arg1, rt);
                            if (!Directory.Exists(path)) { Console.WriteLine("Not found: " + path); break; }
                            foreach (string d in Directory.GetDirectories(path)) Console.WriteLine("[DIR]  " + Path.GetFileName(d));
                            foreach (string f in Directory.GetFiles(path)) Console.WriteLine("[FILE] " + Path.GetFileName(f));
                        }
                        catch (Exception ex) { Console.WriteLine("FILES Error: " + ex.Message); }
                        break;

                    case SbxOp.MsgBox:
                        Gui.MessageBox(EvalStr(ins.Arg1, rt), EvalStr(ins.Arg2, rt));
                        break;

                    case SbxOp.ExecSbx:
                        RunSbxExecutable(EvalStr(ins.Arg1, rt));
                        break;

                    case SbxOp.Reboot:
                        Cosmos.Kernel.System.Power.Reboot();
                        break;

                    // 2D Sprite & Graphics Execution
                    case SbxOp.ScreenClear:
                        {
                            usedGraphics = true;
                            int r = Math.Max(0, Math.Min(255, (int)EvalNum(ins.Arg1, rt)));
                            int g = Math.Max(0, Math.Min(255, (int)EvalNum(ins.Arg2, rt)));
                            int b = Math.Max(0, Math.Min(255, (int)EvalNum(ins.Arg3, rt)));
                            rt.BgColor = Color.FromArgb(r, g, b);
                            canvas.Clear(rt.BgColor);
                        }
                        break;

                    case SbxOp.SpriteCreate:
                        {
                            usedGraphics = true;
                            int id = (int)EvalNum(ins.Arg1, rt);
                            double sx = EvalNum(ins.Arg2, rt);
                            double sy = EvalNum(ins.Arg3, rt);
                            int spW = Math.Max(1, (int)EvalNum(ins.Arg4, rt));
                            int spH = Math.Max(1, (int)EvalNum(ins.Arg5, rt));
                            string colName = EvalStr(ins.Arg6, rt);
                            Color spCol = ParseColor(colName);

                            if (rt.Sprites.TryGetValue(id, out Sprite2D existing))
                            {
                                existing.X = sx;
                                existing.Y = sy;
                                existing.Width = spW;
                                existing.Height = spH;
                                existing.Color = spCol;
                                existing.Active = true;
                            }
                            else
                            {
                                rt.Sprites[id] = new Sprite2D(sx, sy, spW, spH, spCol, "sp_" + id);
                            }
                        }
                        break;

                    case SbxOp.SpriteMove:
                        {
                            int id = (int)EvalNum(ins.Arg1, rt);
                            double dx = EvalNum(ins.Arg2, rt);
                            double dy = EvalNum(ins.Arg3, rt);
                            if (rt.Sprites.TryGetValue(id, out Sprite2D sp))
                            {
                                sp.X += dx;
                                sp.Y += dy;
                            }
                        }
                        break;

                    case SbxOp.SpriteDelete:
                        {
                            int id = (int)EvalNum(ins.Arg1, rt);
                            rt.Sprites.Remove(id);
                        }
                        break;

                    case SbxOp.SpriteLoadBmp:
                        {
                            int id = (int)EvalNum(ins.Arg1, rt);
                            string bmpPath = EvalStr(ins.Arg2, rt);
                            int scale = Math.Max(1, (int)EvalNum(ins.Arg3, rt));
                            try
                            {
                                if (File.Exists(bmpPath))
                                {
                                    var img = SpriteImage.FromBmpBytes(File.ReadAllBytes(bmpPath), Color.Magenta);
                                    if (!rt.Sprites.TryGetValue(id, out Sprite2D sp))
                                    {
                                        sp = new Sprite2D(100, 100, img.Width * scale, img.Height * scale, Color.White);
                                        rt.Sprites[id] = sp;
                                    }
                                    sp.SetImage(img, scale);
                                }
                            }
                            catch { }
                        }
                        break;

                    case SbxOp.FlipDisplay:
                        {
                            usedGraphics = true;
                            canvas.Clear(rt.BgColor);
                            foreach (var kv in rt.Sprites)
                                kv.Value.Draw(canvas);
                            MouseHelper.DrawCursor(canvas);
                            canvas.Display();
                        }
                        break;

                    // GUI Window Execution
                    case SbxOp.WinCreate:
                        {
                            string title = EvalStr(ins.Arg1, rt);
                            int w = Math.Min(sw - 20, Math.Max(180, (int)EvalNum(ins.Arg2, rt)));
                            int h = Math.Min(sh - 30, Math.Max(120, (int)EvalNum(ins.Arg3, rt)));
                            rt.ActiveWindow = new GuiWindow(title, (sw - w) / 2, (sh - h) / 2, w, h);
                            rt.PendingButtonJumpLine = -1;
                        }
                        break;

                    case SbxOp.WinLabel:
                        if (rt.ActiveWindow != null)
                        {
                            int lx = (int)EvalNum(ins.Arg1, rt);
                            int ly = (int)EvalNum(ins.Arg2, rt);
                            string text = EvalStr(ins.Arg3, rt);
                            rt.ActiveWindow.Add(new GuiLabel(lx, ly, text));
                        }
                        break;

                    case SbxOp.WinButton:
                        if (rt.ActiveWindow != null)
                        {
                            int bx = (int)EvalNum(ins.Arg1, rt);
                            int by = (int)EvalNum(ins.Arg2, rt);
                            int bw = (int)EvalNum(ins.Arg3, rt);
                            int bh = (int)EvalNum(ins.Arg4, rt);
                            string text = EvalStr(ins.Arg5, rt);
                            int jumpLine = (int)EvalNum(ins.Arg6, rt);

                            var winRef = rt.ActiveWindow;
                            winRef.Add(new GuiButton(bx, by, bw, bh, text, () =>
                            {
                                rt.PendingButtonJumpLine = jumpLine;
                                winRef.CloseRequested = true;
                            }));
                        }
                        break;

                    case SbxOp.WinShow:
                        if (rt.ActiveWindow != null)
                        {
                            rt.PendingButtonJumpLine = -1;
                            rt.ActiveWindow.ShowModal();
                            if (rt.PendingButtonJumpLine > 0 && lineIndex.TryGetValue(rt.PendingButtonJumpLine, out int btnPc))
                            {
                                callStack.Push(pc + 1);
                                pc = btnPc;
                                continue;
                            }
                        }
                        break;

                    case SbxOp.WinClose:
                        if (rt.ActiveWindow != null)
                            rt.ActiveWindow.CloseRequested = true;
                        break;

                    case SbxOp.End:
                        if (usedGraphics) Console.Clear();
                        return;
                }

                pc++;
            }

            if (usedGraphics) Console.Clear();
        }

        private static Color ParseColor(string name)
        {
            switch (name.Trim().ToLower())
            {
                case "red": return Color.Red;
                case "green": return Color.LimeGreen;
                case "blue": return Color.DodgerBlue;
                case "yellow": return Color.Yellow;
                case "orange": return Color.Orange;
                case "magenta":
                case "pink": return Color.Magenta;
                case "white": return Color.White;
                case "gray": return Color.Gray;
                default: return Color.Cyan;
            }
        }

        private static string EvalStr(string expr, RuntimeContext rt)
        {
            var sb = new StringBuilder();
            bool inQuote = false;
            var token = new StringBuilder();

            for (int i = 0; i <= expr.Length; i++)
            {
                char ch = i < expr.Length ? expr[i] : '+';
                if (i < expr.Length && ch == '"')
                {
                    inQuote = !inQuote;
                    token.Append(ch);
                }
                else if (!inQuote && ch == '+')
                {
                    string part = token.ToString().Trim();
                    token.Clear();
                    if (part.StartsWith("\"") && part.EndsWith("\"") && part.Length >= 2)
                        sb.Append(part.Substring(1, part.Length - 2));
                    else if (rt.StrVars.TryGetValue(part, out string sv))
                        sb.Append(sv);
                    else if (rt.Vars.TryGetValue(part, out double nv))
                        sb.Append(nv.ToString());
                    else
                        sb.Append(part);
                }
                else
                {
                    token.Append(ch);
                }
            }
            return sb.ToString();
        }

        private static bool EvalCondition(string cond, RuntimeContext rt)
        {
            string[] ops = { "<=", ">=", "<>", "!=", "==", "=", "<", ">" };
            for (int i = 0; i < ops.Length; i++)
            {
                int idx = cond.IndexOf(ops[i]);
                if (idx > 0)
                {
                    double l = EvalNum(cond.Substring(0, idx), rt);
                    double r = EvalNum(cond.Substring(idx + ops[i].Length), rt);
                    switch (ops[i])
                    {
                        case "<=": return l <= r;
                        case ">=": return l >= r;
                        case "<>":
                        case "!=": return Math.Abs(l - r) > 1e-6;
                        case "==":
                        case "=": return Math.Abs(l - r) < 1e-6;
                        case "<": return l < r;
                        case ">": return l > r;
                    }
                }
            }
            return EvalNum(cond, rt) != 0;
        }

        private static double EvalNum(string expr, RuntimeContext rt)
        {
            int pos = 0;
            return ParseAdd(expr.Trim(), ref pos, rt);
        }

        private static double ParseAdd(string s, ref int p, RuntimeContext rt)
        {
            double l = ParseMul(s, ref p, rt);
            while (p < s.Length)
            {
                while (p < s.Length && s[p] == ' ') p++;
                if (p < s.Length && (s[p] == '+' || s[p] == '-'))
                {
                    char op = s[p++];
                    double r = ParseMul(s, ref p, rt);
                    l = op == '+' ? l + r : l - r;
                }
                else break;
            }
            return l;
        }

        private static double ParseMul(string s, ref int p, RuntimeContext rt)
        {
            double l = ParseAtom(s, ref p, rt);
            while (p < s.Length)
            {
                while (p < s.Length && s[p] == ' ') p++;
                if (p < s.Length && (s[p] == '*' || s[p] == '/' || s[p] == '%'))
                {
                    char op = s[p++];
                    double r = ParseAtom(s, ref p, rt);
                    l = op == '*' ? l * r : op == '/' ? (r != 0 ? l / r : 0) : l % r;
                }
                else break;
            }
            return l;
        }

        private static double ParseAtom(string s, ref int p, RuntimeContext rt)
        {
            while (p < s.Length && s[p] == ' ') p++;
            if (p >= s.Length) return 0;

            if (s[p] == '-') { p++; return -ParseAtom(s, ref p, rt); }
            if (s[p] == '(')
            {
                p++;
                double v = ParseAdd(s, ref p, rt);
                if (p < s.Length && s[p] == ')') p++;
                return v;
            }

            if (char.IsLetter(s[p]))
            {
                int st = p;
                while (p < s.Length && (char.IsLetterOrDigit(s[p]) || s[p] == '_')) p++;
                string name = s.Substring(st, p - st).ToUpper();

                if (name == "RND") return new Random().Next(0, 100);

                if (name == "EXISTS" && p < s.Length && s[p] == '(')
                {
                    int close = s.IndexOf(')', p);
                    if (close > p)
                    {
                        string arg = s.Substring(p + 1, close - p - 1);
                        p = close + 1;
                        string path = EvalStr(arg, rt);
                        return (File.Exists(path) || Directory.Exists(path)) ? 1 : 0;
                    }
                }

                if (name == "COLLIDE" && p < s.Length && s[p] == '(')
                {
                    int close = s.IndexOf(')', p);
                    if (close > p)
                    {
                        string[] parts = SplitCsvArgs(s.Substring(p + 1, close - p - 1));
                        p = close + 1;
                        if (parts.Length >= 2)
                        {
                            int id1 = (int)EvalNum(parts[0], rt);
                            int id2 = (int)EvalNum(parts[1], rt);
                            if (rt.Sprites.TryGetValue(id1, out Sprite2D s1) && rt.Sprites.TryGetValue(id2, out Sprite2D s2))
                                return s1.Overlaps(s2) ? 1 : 0;
                        }
                        return 0;
                    }
                }

                if (name == "KEY" && p < s.Length && s[p] == '(')
                {
                    int close = s.IndexOf(')', p);
                    if (close > p)
                    {
                        string kName = EvalStr(s.Substring(p + 1, close - p - 1), rt).ToUpper();
                        p = close + 1;
                        ConsoleKey ck = kName == "LEFT" ? ConsoleKey.LeftArrow :
                                        kName == "RIGHT" ? ConsoleKey.RightArrow :
                                        kName == "UP" ? ConsoleKey.UpArrow :
                                        kName == "DOWN" ? ConsoleKey.DownArrow :
                                        kName == "SPACE" ? ConsoleKey.Spacebar :
                                        Enum.TryParse(kName, true, out ConsoleKey parsed) ? parsed : ConsoleKey.NoName;
                        return rt.KeysThisFrame.Contains(ck) ? 1 : 0;
                    }
                }

                return rt.Vars.TryGetValue(name, out double val) ? val : 0;
            }

            int numStart = p;
            while (p < s.Length && (char.IsDigit(s[p]) || s[p] == '.')) p++;
            if (numStart == p) return 0;
            return double.TryParse(s.Substring(numStart, p - numStart), out double res) ? res : 0;
        }
    }
}
