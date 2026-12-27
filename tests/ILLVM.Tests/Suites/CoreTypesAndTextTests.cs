using System.Diagnostics;
using ILLVM.Tests.Framework;
using static ILLVM.Tests.Framework.TestHarness;

namespace ILLVM.Tests.Suites;

public static class CoreTypesAndTextTests
{
    [IllvmTest("text", Name = "Module1ConsoleFullParity", Order = 200)]
    public static void TestModule1ConsoleFullParity()
    {
        var code = """
            using System;
            using System.IO;
            using System.Text;

            public sealed class CaptureWriter : TextWriter
            {
                private readonly StringBuilder _sb = new StringBuilder();
                public override Encoding Encoding => Encoding.UTF8;
                public override void Write(char value) => _sb.Append(value);
                public override void Write(string value) { if (value != null) _sb.Append(value); }
                public string Dump() => _sb.ToString();
            }

            public static class Program
            {
                public static int Main()
                {
                    // 1. 全部强类型 Write/WriteLine 重载（char, char[], ReadOnlySpan<char>, decimal, uint, ulong, float）
                    Console.Write('A');
                    char[] arr = new char[] { 'B', 'C', 'D', 'E' };
                    Console.Write(arr, 1, 2); // CD
                    ReadOnlySpan<char> sp = new ReadOnlySpan<char>(arr, 0, 2);
                    Console.Write(sp); // BC
                    Console.Write('|');
                    decimal dec = new decimal(123456, 0, 0, false, 2); // 1234.56
                    Console.Write(dec);
                    Console.Write('|');
                    Console.Write(4000000000U);
                    Console.Write('|');
                    Console.Write(18000000000000000000UL);
                    Console.Write('|');
                    Console.WriteLine(1.5f);

                    // 2. ConsoleKeyInfo / ConsoleKey / ConsoleModifiers / ConsoleColor
                    var ki1 = new ConsoleKeyInfo('x', ConsoleKey.X, true, false, true);
                    var ki2 = new ConsoleKeyInfo('x', ConsoleKey.X, true, false, true);
                    bool kiEq = (ki1 == ki2) && ki1.Key == ConsoleKey.X && ki1.Modifiers == (ConsoleModifiers.Shift | ConsoleModifiers.Control);
                    Console.WriteLine($"KeyInfo={kiEq},Color={(int)ConsoleColor.Cyan}");

                    // 3. 标准流重定向、编码、句柄与光标元组
                    bool redir = Console.IsOutputRedirected;
                    var pos = Console.GetCursorPosition();
                    using var hOut = Console.OpenStandardOutputHandle();
                    Console.WriteLine($"Redir={redir},Pos={pos.Left},{pos.Top},HandleValid={!hOut.IsInvalid},Enc={Console.OutputEncoding.CodePage}");

                    // 4. Console.SetOut / TextWriter 拦截与恢复
                    var origOut = Console.Out;
                    var cap = new CaptureWriter();
                    Console.SetOut(cap);
                    Console.Write("Captured:");
                    Console.Write(99);
                    Console.SetOut(origOut);
                    Console.WriteLine($"SetOut={cap.Dump()}");

                    // 5. Console.Error 写入
                    Console.Error.WriteLine("ERR_LINE_OK");

                    // 6. OpenStandardOutput 字节流写入
                    using var outStream = Console.OpenStandardOutput();
                    byte[] raw = new byte[] { (byte)'R', (byte)'A', (byte)'W', (byte)'\n' };
                    outStream.Write(raw, 0, raw.Length);
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_m1_console_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "ConsoleParityTest", code);
            var exe = Path.Combine(tempDir, "ConsoleParityTest.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Module1 Console compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] ConsoleParityTest.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Module1 Console native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Module1 Console zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}");
            Assert("Module1 Console Write overloads (char/span/decimal/uint/ulong/float)", runOut.Contains("ACDBC|1234.56|4000000000|18000000000000000000|1.5"), runOut);
            Assert("Module1 ConsoleKeyInfo/Key/Modifiers/Color", runOut.Contains("KeyInfo=True,Color=11"), runOut);
            Assert("Module1 Redirected/CursorPos/SafeFileHandle/Encoding", runOut.Contains("Redir=True,Pos=0,0,HandleValid=True"), runOut);
            Assert("Module1 SetOut TextWriter interception", runOut.Contains("SetOut=Captured:99"), runOut);
            Assert("Module1 Console.Error writes to stderr", runErr.Contains("ERR_LINE_OK"), runErr);
            Assert("Module1 OpenStandardOutput writes raw bytes", runOut.Contains("RAW"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [IllvmTest("text", Name = "Module2AMathBitConverterBuffer", Order = 210)]
    public static void TestModule2AMathBitConverterBuffer()
    {
        var code = """
            using System;

            public static class Program
            {
                private static bool Near(double a, double b, double eps = 1e-6) => Math.Abs(a - b) < eps;

                public static int Main()
                {
                    // 1. 零 CRT IEEE-754 三角、对数、幂、立方根、取整、舍入
                    bool trig = Near(Math.Sin(Math.PI / 6.0), 0.5)
                             && Near(Math.Cos(Math.PI / 3.0), 0.5)
                             && Near(Math.Tan(Math.PI / 4.0), 1.0)
                             && Near(Math.Asin(0.5), Math.PI / 6.0)
                             && Near(Math.Acos(0.5), Math.PI / 3.0)
                             && Near(Math.Atan2(1.0, 1.0), Math.PI / 4.0);
                    bool expLog = Near(Math.Exp(1.0), Math.E, 1e-5)
                               && Near(Math.Log(Math.E), 1.0, 1e-5)
                               && Near(Math.Log10(1000.0), 3.0)
                               && Near(Math.Log2(1024.0), 10.0)
                               && Near(Math.Pow(2.0, 10.0), 1024.0)
                               && Near(Math.Cbrt(27.0), 3.0);
                    bool rnd = Math.Floor(2.9) == 2.0
                            && Math.Ceiling(2.1) == 3.0
                            && Math.Truncate(-2.9) == -2.0
                            && Math.Round(2.5, MidpointRounding.ToEven) == 2.0
                            && Math.Round(2.5, MidpointRounding.AwayFromZero) == 3.0
                            && Math.Clamp(15, 0, 10) == 10;
                    var dr = Math.DivRem(17, 5);
                    bool divOk = dr.Quotient == 3 && dr.Remainder == 2 && Math.BigMul(100000, 100000) == 10000000000L;
                    bool mathfOk = Near(MathF.Sin(MathF.PI / 2f), 1.0, 1e-4) && Near(MathF.Sqrt(16f), 4.0, 1e-4);
                    Console.WriteLine($"Math={trig},{expLog},{rnd},{divOk},{mathfOk}");

                    // 2. BitConverter（GetBytes / To* / TryWriteBytes / ToString / IEEE-754 位转换）
                    byte[] bInt = BitConverter.GetBytes(0x12345678);
                    int roundInt = BitConverter.ToInt32(bInt, 0);
                    byte[] bDbl = BitConverter.GetBytes(3.14159265);
                    double roundDbl = BitConverter.ToDouble(bDbl, 0);
                    string hex = BitConverter.ToString(bInt);
                    byte[] spanBuf = new byte[4];
                    bool wrote = BitConverter.TryWriteBytes(new Span<byte>(spanBuf), 0x0A0B0C0D);
                    int fromSpan = BitConverter.ToInt32(new ReadOnlySpan<byte>(spanBuf));
                    Console.WriteLine($"BitConv={roundInt == 0x12345678},{Near(roundDbl, 3.14159265)},{hex},{wrote && fromSpan == 0x0A0B0C0D}");

                    // 3. Buffer（ByteLength / GetByte / SetByte / BlockCopy）
                    int[] src = new int[] { 10, 20, 30 };
                    int[] dst = new int[3];
                    Buffer.BlockCopy(src, 0, dst, 0, Buffer.ByteLength(src));
                    Buffer.SetByte(dst, 0, 99);
                    Console.WriteLine($"Buffer={Buffer.ByteLength(src)},{Buffer.GetByte(dst, 0)},{dst[1]},{dst[2]}");
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_m2a_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Module2ATest", code);
            var exe = Path.Combine(tempDir, "Module2ATest.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Module2A compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Module2ATest.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Module2A native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Module2A zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}");
            Assert("Module2A zero-CRT Math & MathF accuracy", runOut.Contains("Math=True,True,True,True,True"), runOut);
            Assert("Module2A BitConverter round-trip & hex", runOut.Contains("BitConv=True,True,78-56-34-12,True"), runOut);
            Assert("Module2A Buffer ByteLength/GetByte/SetByte/BlockCopy", runOut.Contains("Buffer=12,99,20,30"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [IllvmTest("text", Name = "Module2BCharIndexRange", Order = 220)]
    public static void TestModule2BCharIndexRange()
    {
        var code = """
            using System;
            using System.Globalization;

            public static class Program
            {
                public static int Main()
                {
                    // 1. System.Char 全量分类、转换与解析
                    bool cls = char.IsDigit('7') && !char.IsDigit('a')
                            && char.IsLetter('Z') && char.IsLetterOrDigit('9')
                            && char.IsAsciiHexDigit('f') && char.IsAsciiHexDigitUpper('A') && !char.IsAsciiHexDigitUpper('a')
                            && char.IsWhiteSpace('\t') && char.IsPunctuation('!') && char.IsBetween('m', 'a', 'z');
                    bool conv = char.ToUpper('k') == 'K' && char.ToLower('Q') == 'q'
                             && 'a'.Equals('A', StringComparison.OrdinalIgnoreCase)
                             && char.GetUnicodeCategory('9') == UnicodeCategory.DecimalDigitNumber
                             && char.GetNumericValue('8') == 8.0;
                    char parsed;
                    bool parseOk = char.TryParse("X", out parsed) && parsed == 'X' && char.Parse("!") == '!';
                    Console.WriteLine($"Char={cls},{conv},{parseOk}");

                    // 2. System.Index 与 System.Range（支持 ^1 与 a..b 切片）
                    Index idx = ^2;
                    Range rng = 1..^1;
                    var seg = rng.GetOffsetAndLength(10);
                    Console.WriteLine($"IdxRng={idx.GetOffset(10)},{seg.Offset},{seg.Length},{rng.ToString()}");

                    // 3. StringSplitOptions 位标志
                    var opts = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;
                    Console.WriteLine($"Opts={(int)opts}");
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_m2b_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Module2BTest", code);
            var exe = Path.Combine(tempDir, "Module2BTest.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Module2B compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Module2BTest.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Module2B native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Module2B zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}");
            Assert("Module2B Char classification/conversion/parse", runOut.Contains("Char=True,True,True"), runOut);
            Assert("Module2B Index & Range (^2, 1..^1)", runOut.Contains("IdxRng=8,1,8,1..^1"), runOut);
            Assert("Module2B StringSplitOptions flags", runOut.Contains("Opts=3"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [IllvmTest("text", Name = "Module2CStringAndConvert", Order = 230)]
    public static void TestModule2CStringAndConvert()
    {
        var code = """
            using System;

            public static class Program
            {
                public static int Main()
                {
                    // 1. new string(char, int) / new string(char[]) / Pad / Insert / Remove / OrdinalIgnoreCase / SplitOptions
                    string stars = new string('*', 5);
                    string fromChars = new string(new char[] { 'I', 'L', 'L', 'V', 'M' });
                    string padded = "42".PadLeft(5, '0');
                    string edited = "Hello World".Insert(5, ",").Remove(0, 6).Trim();
                    bool ic = "Hello".Equals("hElLo", StringComparison.OrdinalIgnoreCase)
                           && "Hello World".Contains("WORLD", StringComparison.OrdinalIgnoreCase)
                           && "abc.txt".EndsWith(".TXT", StringComparison.OrdinalIgnoreCase);
                    string[] parts = " a , , b , c ".Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    string joined = string.Join('-', parts);
                    Console.WriteLine($"Str={stars}|{fromChars}|{padded}|{edited}|{ic}|{joined}");

                    // 2. Convert Base64 往返
                    byte[] raw = new byte[] { (byte)'H', (byte)'e', (byte)'l', (byte)'l', (byte)'o', (byte)'!' };
                    string b64 = Convert.ToBase64String(raw);
                    byte[] decB64 = Convert.FromBase64String(b64);
                    bool b64Ok = b64 == "SGVsbG8h" && decB64.Length == 6 && decB64[0] == (byte)'H' && decB64[5] == (byte)'!';

                    // 3. Convert Hex 与进制解析/格式化
                    string hexUp = Convert.ToHexString(new byte[] { 0xDE, 0xAD, 0xBE, 0xEF });
                    string hexLo = Convert.ToHexStringLower(new byte[] { 0x0A, 0xFF });
                    byte[] fromHex = Convert.FromHexString("DEADBEEF");
                    bool hexOk = hexUp == "DEADBEEF" && hexLo == "0aff" && fromHex.Length == 4 && fromHex[0] == 0xDE && fromHex[3] == 0xEF;
                    bool radixOk = Convert.ToInt32("101010", 2) == 42
                                && Convert.ToInt32("FF", 16) == 255
                                && Convert.ToString(255, 16) == "ff"
                                && Convert.ToString(10, 2) == "1010";
                    Console.WriteLine($"Conv={b64Ok},{hexOk},{radixOk}");
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_m2c_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Module2CTest", code);
            var exe = Path.Combine(tempDir, "Module2CTest.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Module2C compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Module2CTest.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Module2C native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Module2C zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}");
            Assert("Module2C String new/Pad/Insert/Remove/IgnoreCase/Split/Join", runOut.Contains("Str=*****|ILLVM|00042|World|True|a-b-c"), runOut);
            Assert("Module2C Convert Base64/Hex/Radix", runOut.Contains("Conv=True,True,True"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [IllvmTest("text", Name = "Module3TextAndEncoding", Order = 240)]
    public static void TestModule3TextAndEncoding()
    {
        var code = """
            using System;
            using System.Text;

            public static class Program
            {
                public static int Main()
                {
                    // 1. Encoding: UTF8 / ASCII / Unicode (UTF-16LE) / BigEndianUnicode / Convert
                    byte[] utf8 = Encoding.UTF8.GetBytes("Hello");
                    string fromUtf8 = Encoding.UTF8.GetString(utf8);
                    byte[] utf16le = Encoding.Unicode.GetBytes("AB");
                    byte[] utf16be = Encoding.BigEndianUnicode.GetBytes("AB");
                    bool encOk = fromUtf8 == "Hello" && utf8.Length == 5
                              && utf16le.Length == 4 && utf16le[0] == (byte)'A' && utf16le[1] == 0
                              && utf16be.Length == 4 && utf16be[0] == 0 && utf16be[1] == (byte)'A';
                    byte[] convBack = Encoding.Convert(Encoding.Unicode, Encoding.ASCII, utf16le);
                    string convStr = Encoding.ASCII.GetString(convBack);
                    bool getEncOk = Encoding.GetEncoding("utf-16").CodePage == 1200 && Encoding.UTF8.GetPreamble().Length == 3;
                    Console.WriteLine($"Enc={encOk},{convStr},{getEncOk}");

                    // 2. StringBuilder: Insert / Remove / Replace / AppendJoin / Chars indexer / ToString(start, len)
                    var sb = new StringBuilder("Hello World");
                    sb.Insert(5, ",");
                    sb.Replace("World", "ILLVM");
                    sb[0] = 'h';
                    string sub = sb.ToString(7, 5); // ILLVM
                    sb.Remove(5, 1); // hello ILLVM
                    sb.Append(' ').AppendJoin('-', new string[] { "A", "B", "C" });
                    Console.WriteLine($"SB={sub}|{sb.ToString()}|CapOk={sb.Capacity >= sb.Length}");
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_m3_text_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Module3TextTest", code);
            var exe = Path.Combine(tempDir, "Module3TextTest.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Module3 Text compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Module3TextTest.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Module3 Text native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Module3 Text zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}");
            Assert("Module3 Encoding UTF8/ASCII/UTF16-LE/BE/Convert", runOut.Contains("Enc=True,AB,True"), runOut);
            Assert("Module3 StringBuilder Insert/Replace/Indexer/Remove/AppendJoin", runOut.Contains("SB=ILLVM|hello ILLVM A-B-C|CapOk=True"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [IllvmTest("text", Name = "Wave32DateOnlyTimeOnly", Order = 250)]
    public static void TestWave32DateOnlyTimeOnly()
    {
        const string code = """
            using System;
            using System.Globalization;

            public static class TestProgram
            {
                private static string Ex(Action a)
                {
                    try { a(); return "ok"; }
                    catch (Exception e) { return e.GetType().Name; }
                }

                public static int Main()
                {
                    var d = new DateOnly(2024, 1, 31);
                    Console.WriteLine("D1=" + d.AddMonths(1).ToString("O") + "," + d.AddYears(1).ToString("O") + "," + d.AddDays(1).ToString("O") + "," + d.DayOfYear + "," + d.DayOfWeek);
                    Console.WriteLine("D2=" + Ex(() => new DateOnly(1, 1, 1).AddDays(-1)) + "," + Ex(() => new DateOnly(9999, 12, 31).AddDays(1)) + "," + Ex(() => new DateOnly(9999, 12, 1).AddMonths(1)) + "," + Ex(() => d.AddMonths(-1)));
                    Console.WriteLine("D3=" + DateOnly.MinValue.ToString("O") + "," + DateOnly.MaxValue.ToString("O") + "," + d.ToDateTime(new TimeOnly(3, 4, 5)).ToString("yyyy-MM-dd HH:mm:ss") + "," + d.ToDateTime(new TimeOnly(3, 4, 5), DateTimeKind.Utc).Kind);
                    Console.WriteLine("D4=" + d.ToString("O") + "," + d.ToString("o") + "," + d.ToString("yyyy/MM/dd") + "," + d.ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture) + "," + d.ToString("d", CultureInfo.InvariantCulture) + "," + d.ToString("D", CultureInfo.InvariantCulture));
                    Console.WriteLine("DP=" + DateOnly.Parse("2024-02-29").ToString("O") + "," + DateOnly.Parse("2024-02-29T12:34:56").ToString("O") + "," + DateOnly.TryParse(" 2024-02-29 ", out var pd1) + "," + pd1.ToString("O"));
                    Console.WriteLine("DPX=" + DateOnly.ParseExact("29/02/2024", "dd/MM/yyyy", null).ToString("O") + "," + DateOnly.ParseExact("20240229", "yyyyMMdd", CultureInfo.InvariantCulture).ToString("O") + "," + DateOnly.TryParseExact("2024-02-29abc", "yyyy-MM-dd", null, DateTimeStyles.None, out var x1) + "," + DateOnly.TryParseExact(" 2024-02-29 ", "yyyy-MM-dd", null, DateTimeStyles.AllowWhiteSpaces, out var x2) + "," + x2.ToString("O") + "," + Ex(() => DateOnly.ParseExact("2024-02-30", "yyyy-MM-dd", null)));
                    Console.WriteLine("DEX=" + DateOnly.TryParseExact("2024-02-29", new string[] { "MM/dd/yyyy", "yyyy-MM-dd" }, null, DateTimeStyles.None, out var x3) + "," + x3.ToString("O") + "," + DateOnly.ParseExact("2024-02-29".AsSpan(), new string[] { "yyyy-MM-dd" }).ToString("O") + "," + Ex(() => DateOnly.ParseExact("2024-02-29", "yyyy/MM/dd", null)));
                    var d2 = new DateOnly(2024, 1, 31); d2.Deconstruct(out int y1, out int m1, out int d1);
                    Console.WriteLine("DD=" + y1 + "," + m1 + "," + d1 + "," + d2.Equals((object)new DateOnly(2024, 1, 31)) + "," + d2.CompareTo((object)new DateOnly(2024, 1, 30)) + "," + (DateOnly.MaxValue > DateOnly.MinValue));
                    char[] dc = new char[20]; bool df = d.TryFormat(dc, out int dwn, "yyyy-MM-dd".AsSpan(), null);
                    byte[] db = new byte[20]; bool dbf = d.TryFormat(db, out int dbn, "yyyy-MM-dd".AsSpan(), null);
                    Console.WriteLine("DTF=" + df + "," + dwn + "," + new string(dc, 0, dwn) + "," + dbf + "," + dbn + "," + (char)db[0]);

                    var t = new TimeOnly(23, 30, 0);
                    Console.WriteLine("T1=" + t.Add(TimeSpan.FromHours(2)).ToString("HH:mm") + "," + t.AddHours(2).ToString("HH:mm") + "," + t.AddMinutes(-30).ToString("HH:mm"));
                    int wd1 = 0, wd2 = 0, wd3 = 0;
                    var ta = t.Add(TimeSpan.FromHours(2), out wd1);
                    var th = t.AddHours(-25.5, out wd2);
                    var tm = t.AddMinutes(-1500, out wd3);
                    int wd4 = 0; var t23 = new TimeOnly(23, 0).Add(TimeSpan.FromMinutes(30), out wd4);
                    Console.WriteLine("T2=" + ta.ToString("HH:mm") + "," + wd1 + "," + th.ToString("HH:mm") + "," + wd2 + "," + tm.ToString("HH:mm") + "," + wd3 + "," + t23.ToString("HH:mm") + "," + wd4);
                    Console.WriteLine("T3=" + TimeOnly.MinValue.ToString("O") + "," + TimeOnly.MaxValue.ToString("O") + "," + Ex(() => new TimeOnly(23, 0, 0, 0, 0).AddHours(double.NaN)));
                    Console.WriteLine("T4=" + new TimeOnly(9, 0).IsBetween(new TimeOnly(9, 0), new TimeOnly(17, 0)) + "," + new TimeOnly(17, 1).IsBetween(new TimeOnly(9, 0), new TimeOnly(17, 0)) + "," + new TimeOnly(23, 0).IsBetween(new TimeOnly(22, 0), new TimeOnly(2, 0)) + "," + new TimeOnly(1, 0).IsBetween(new TimeOnly(22, 0), new TimeOnly(2, 0)) + "," + new TimeOnly(12, 0).IsBetween(new TimeOnly(22, 0), new TimeOnly(2, 0)));
                    var t0 = new TimeOnly(3, 4, 5, 600);
                    Console.WriteLine("T5=" + t0.ToString("O") + "," + t0.ToString("HH:mm:ss.fffffff") + "," + t0.ToString("hh:mm tt", CultureInfo.InvariantCulture) + "," + t0.ToString("t", CultureInfo.InvariantCulture) + "," + t0.ToString("T", CultureInfo.InvariantCulture) + "," + (t0 - new TimeOnly(1, 0, 0)).ToString() + "," + t0.ToString("ss.FFF") + "," + t0.ToString("ss.fff"));
                    Console.WriteLine("TP=" + TimeOnly.Parse("03:04:05").ToString("O") + "," + TimeOnly.Parse("3:04 PM").ToString("HH:mm") + "," + TimeOnly.Parse("03:04:05.6000000").ToString("O") + "," + TimeOnly.TryParse(" 03:04 ", out var tp1) + "," + tp1.ToString("HH:mm") + "," + Ex(() => TimeOnly.Parse("25:00")));
                    Console.WriteLine("TPX=" + TimeOnly.ParseExact("03-04", "HH-mm", null).ToString("HH:mm") + "," + TimeOnly.ParseExact("03:04:05.600", "HH:mm:ss.fff", null).ToString("O") + "," + TimeOnly.ParseExact("3:04 PM", "h:mm tt", CultureInfo.InvariantCulture).ToString("HH:mm") + "," + TimeOnly.TryParseExact("03:04pm", "hh:mmtt", CultureInfo.InvariantCulture, DateTimeStyles.None, out var x4) + "," + x4.ToString("HH:mm") + "," + TimeOnly.TryParseExact(" 03:04 ", "HH:mm", null, DateTimeStyles.AllowWhiteSpaces, out var x5) + "," + x5.ToString("HH:mm"));
                    t0.Deconstruct(out int h, out int mi); int s = 0, ms = 0, us = 0;
                    t0.Deconstruct(out h, out mi, out s);
                    t0.Deconstruct(out h, out mi, out s, out ms);
                    t0.Deconstruct(out h, out mi, out s, out ms, out us);
                    Console.WriteLine("TD=" + h + "," + mi + "," + s + "," + ms + "," + us + "," + new TimeOnly(1, 2, 3).CompareTo((object)t0) + "," + new TimeOnly(1, 2, 3).Equals((object)new TimeOnly(1, 2, 3)) + "," + (new TimeOnly(1, 2) < new TimeOnly(1, 3)));
                    Console.WriteLine("TS=" + t0.ToShortTimeString() + "," + t0.ToLongTimeString() + "," + t0.ToString(null, CultureInfo.InvariantCulture) + "," + TimeOnly.ParseExact("03:04:05.600".AsSpan(), new string[] { "HH:mm:ss.fff" }).ToString("O"));
                    char[] tc = new char[20]; bool tf = t0.TryFormat(tc, out int twn, "HH:mm:ss".AsSpan(), null);
                    byte[] tb = new byte[20]; bool tbf = t0.TryFormat(tb, out int tbn, "HH:mm:ss".AsSpan(), null);
                    Console.WriteLine("TTF=" + tf + "," + twn + "," + new string(tc, 0, twn) + "," + tbf + "," + tbn + "," + (char)tb[0]);
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_Wave32Test");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "Wave32Test", code);
        var exe = Path.Combine(dir, "Wave32Test.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("Wave32 DateOnly/TimeOnly compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("Wave32 native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("Wave32 zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("DateOnly arithmetic/bounds/ToDateTime formatting", rOut.Contains("D1=2024-02-29,2025-01-31,2024-02-01,31,Wednesday") && rOut.Contains("D2=ArgumentOutOfRangeException,ArgumentOutOfRangeException,ArgumentOutOfRangeException,ok") && rOut.Contains("D3=0001-01-01,9999-12-31,2024-01-31 03:04:05,Utc") && rOut.Contains("D4=2024-01-31,2024-01-31,2024/01/31,Wednesday, January 31, 2024,2024-01-31,2024-01-31"), rOut);
        Assert("DateOnly parse/ParseExact/format/deconstruct/operators", rOut.Contains("DP=2024-02-29,2024-02-29,True,2024-02-29") && rOut.Contains("DPX=2024-02-29,2024-02-29,False,True,2024-02-29,FormatException") && rOut.Contains("DEX=True,2024-02-29,2024-02-29,FormatException") && rOut.Contains("DD=2024,1,31,True,1,True") && rOut.Contains("DTF=True,10,2024-01-31,True,10,2"), rOut);
        Assert("TimeOnly Add/wrap/IsBetween/fraction formatting", rOut.Contains("T1=01:30,01:30,23:00") && rOut.Contains("T2=01:30,1,22:00,-1,22:30,-1,23:30,0") && rOut.Contains("T3=00:00:00.0000000,23:59:59.9999999,ArgumentOutOfRangeException") && rOut.Contains("T4=True,False,True,True,False") && rOut.Contains("T5=03:04:05.6000000,03:04:05.6000000,03:04 AM,03:04,03:04:05,02:04:05.6000000,05.6,05.600"), rOut);
        Assert("TimeOnly parse/ParseExact/deconstruct/operators/TryFormat", rOut.Contains("TP=03:04:05.0000000,15:04,03:04:05.6000000,True,03:04,FormatException") && rOut.Contains("TPX=03:04,03:04:05.6000000,15:04,True,15:04,True,03:04") && rOut.Contains("TD=3,4,5,600,0,-1,True,True") && rOut.Contains("TS=03:04,03:04:05,03:04,03:04:05.6000000") && rOut.Contains("TTF=True,8,03:04:05,True,8,0"), rOut);
    }

    [IllvmTest("text", Name = "Wave33CalendarsISOWeek", Order = 260)]
    public static void TestWave33CalendarsISOWeek()
    {
        const string code = """
            using System;
            using System.Globalization;

            public static class TestProgram
            {
                private static string Ex(Action a)
                {
                    try { a(); return "ok"; }
                    catch (Exception e) { return e.GetType().Name; }
                }

                public static int Main()
                {
                    var g = new GregorianCalendar();
                    var d = new DateTime(2024, 1, 31, 5, 6, 7, DateTimeKind.Utc);
                    Console.WriteLine("B1=" + g.AddMonths(d, 1).ToString("yyyy-MM-dd HH:mm:ss") + "|" + g.AddMonths(d, 1).Kind + "|" + g.AddYears(new DateTime(2024, 2, 29), 1).ToString("yyyy-MM-dd"));
                    var h25 = g.AddHours(new DateTime(2024, 1, 1), 25); var m1 = g.AddMinutes(new DateTime(2024, 1, 1), -1); var ms1 = g.AddMilliseconds(new DateTime(2024, 1, 1), 1.5); var ms2 = g.AddMilliseconds(new DateTime(2024, 1, 1), -1.5);
                    Console.WriteLine("B2=" + g.AddDays(new DateTime(2024, 1, 1), 1).ToString("yyyy-MM-dd") + "|" + h25.ToString("yyyy-MM-dd") + " " + h25.ToString("HH:mm") + "|" + m1.ToString("yyyy-MM-dd") + " " + m1.ToString("HH:mm") + "|" + g.AddSeconds(new DateTime(2024, 1, 1), 61).ToString("HH:mm:ss") + "|" + g.AddWeeks(new DateTime(2024, 1, 1), 2).ToString("yyyy-MM-dd") + "|" + ms1.ToString("HH:mm:ss") + "." + ms1.Millisecond + "|" + ms2.ToString("yyyy-MM-dd") + " " + ms2.ToString("HH:mm:ss") + "." + ms2.Millisecond);
                    Console.WriteLine("B3=" + Ex(() => g.AddMonths(d, -120001)) + "|" + Ex(() => g.AddMonths(new DateTime(9999, 12, 1), 1)) + "|" + Ex(() => g.AddDays(DateTime.MinValue, -1)) + "|" + Ex(() => g.AddMilliseconds(new DateTime(2024, 1, 1), double.NaN)));
                    Console.WriteLine("G1=" + g.MinSupportedDateTime.ToString("yyyy-MM-dd") + "|" + g.MaxSupportedDateTime.ToString("yyyy-MM-dd") + "|" + g.AlgorithmType + "|" + g.Eras.Length + "," + g.Eras[0] + "|" + GregorianCalendar.ADEra + "|" + g.CalendarType);
                    Console.WriteLine("G2=" + Ex(() => new GregorianCalendar((GregorianCalendarTypes)0)) + "|" + Ex(() => g.CalendarType = (GregorianCalendarTypes)0) + "|" + Ex(() => g.CalendarType = (GregorianCalendarTypes)3));
                    Console.WriteLine("G3=" + g.GetDaysInMonth(2024, 2) + "|" + g.GetDaysInYear(2024) + "|" + g.GetMonthsInYear(2024) + "|" + g.IsLeapYear(2024) + "|" + g.IsLeapDay(2024, 2, 29) + "|" + g.GetLeapMonth(2024) + "|" + g.IsLeapMonth(2024, 2) + "|" + g.GetEra(d));
                    Console.WriteLine("G4=" + Ex(() => g.GetDaysInMonth(2024, 2, 2)) + "|" + Ex(() => g.GetDaysInYear(0)) + "|" + Ex(() => g.GetMonthsInYear(10000, 1)) + "|" + Ex(() => g.IsLeapDay(2024, 2, 30)) + "|" + Ex(() => g.IsLeapMonth(2024, 13, 1)) + "|" + Ex(() => g.IsLeapYear(0, 1)));
                    var g5dt = g.ToDateTime(2024, 2, 29, 1, 2, 3, 4, 1);
                    Console.WriteLine("G5=" + g5dt.ToString("yyyy-MM-dd") + " " + g5dt.ToString("HH:mm:ss") + "." + g5dt.Millisecond + "|" + Ex(() => g.ToDateTime(2024, 2, 29, 1, 2, 3, 4, 2)) + "|" + g.GetYear(d) + "|" + g.GetMonth(d) + "|" + g.GetDayOfMonth(d) + "|" + g.GetDayOfWeek(d) + "|" + g.GetDayOfYear(d) + "|" + g.GetHour(d) + "|" + g.GetMinute(d) + "|" + g.GetSecond(d) + "|" + g.GetMilliseconds(d));
                    Console.WriteLine("G6=" + g.TwoDigitYearMax + "|" + g.ToFourDigitYear(30) + "|" + g.ToFourDigitYear(99) + "|" + g.ToFourDigitYear(2050) + "|" + Ex(() => g.ToFourDigitYear(-1)) + "|" + Ex(() => g.ToFourDigitYear(10000)));
                    g.TwoDigitYearMax = 2050;
                    Console.WriteLine("G7=" + g.TwoDigitYearMax + "|" + g.ToFourDigitYear(50) + "|" + g.ToFourDigitYear(51) + "|" + Ex(() => g.TwoDigitYearMax = 98) + "|" + Ex(() => g.TwoDigitYearMax = 10000));
                    var ro = Calendar.ReadOnly(g);
                    Console.WriteLine("R1=" + ro.IsReadOnly + "|" + g.IsReadOnly + "|" + Ex(() => ((GregorianCalendar)ro).CalendarType = GregorianCalendarTypes.Arabic) + "|" + Ex(() => ro.TwoDigitYearMax = 2051) + "|" + object.ReferenceEquals(ro, Calendar.ReadOnly(ro)) + "|" + ((GregorianCalendar)ro).CalendarType);
                    var cl = (GregorianCalendar)g.Clone();
                    Console.WriteLine("R2=" + cl.IsReadOnly + "|" + cl.TwoDigitYearMax + "|" + cl.CalendarType);
                    Console.WriteLine("W1=" + g.GetWeekOfYear(new DateTime(2024, 1, 1), CalendarWeekRule.FirstDay, DayOfWeek.Sunday) + "|" + g.GetWeekOfYear(new DateTime(2024, 1, 7), CalendarWeekRule.FirstDay, DayOfWeek.Sunday) + "|" + g.GetWeekOfYear(new DateTime(2024, 1, 1), CalendarWeekRule.FirstFullWeek, DayOfWeek.Monday) + "|" + g.GetWeekOfYear(new DateTime(2024, 1, 7), CalendarWeekRule.FirstFullWeek, DayOfWeek.Monday) + "|" + g.GetWeekOfYear(new DateTime(2024, 1, 1), CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday) + "|" + g.GetWeekOfYear(new DateTime(2024, 1, 1), CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Thursday) + "|" + Ex(() => g.GetWeekOfYear(d, (CalendarWeekRule)9, DayOfWeek.Monday)) + "|" + Ex(() => g.GetWeekOfYear(d, CalendarWeekRule.FirstDay, (DayOfWeek)9)));
                    Console.WriteLine("I1=" + ISOWeek.GetWeekOfYear(new DateTime(2024, 1, 1)) + "|" + ISOWeek.GetYear(new DateTime(2024, 1, 1)) + "|" + ISOWeek.GetWeekOfYear(new DateTime(2023, 1, 1)) + "|" + ISOWeek.GetYear(new DateTime(2023, 1, 1)) + "|" + ISOWeek.GetWeekOfYear(new DateTime(2021, 1, 1)) + "|" + ISOWeek.GetYear(new DateTime(2021, 1, 1)) + "|" + ISOWeek.GetWeeksInYear(2020) + "|" + ISOWeek.GetWeeksInYear(2021));
                    Console.WriteLine("I2=" + ISOWeek.GetYearStart(2024).ToString("yyyy-MM-dd") + "|" + ISOWeek.GetYearEnd(2024).ToString("yyyy-MM-dd") + "|" + ISOWeek.ToDateTime(2024, 1, DayOfWeek.Monday).ToString("yyyy-MM-dd") + "|" + ISOWeek.ToDateTime(2024, 1, DayOfWeek.Sunday).ToString("yyyy-MM-dd") + "|" + ISOWeek.ToDateOnly(2024, 1, DayOfWeek.Sunday).ToString("yyyy-MM-dd") + "|" + ISOWeek.GetWeekOfYear(new DateOnly(2024, 1, 1)) + "|" + ISOWeek.GetYear(new DateOnly(2021, 1, 1)));
                    Console.WriteLine("I3=" + Ex(() => ISOWeek.GetWeeksInYear(0)) + "|" + Ex(() => ISOWeek.ToDateTime(2024, 0, DayOfWeek.Monday)) + "|" + Ex(() => ISOWeek.ToDateTime(2024, 54, DayOfWeek.Monday)) + "|" + Ex(() => ISOWeek.ToDateTime(2024, 1, (DayOfWeek)8)) + "|" + Ex(() => ISOWeek.ToDateTime(0, 1, DayOfWeek.Monday)));
                    var dt = new DaylightTime(new DateTime(2024, 3, 10), new DateTime(2024, 11, 3), TimeSpan.FromHours(1));
                    Console.WriteLine("X1=" + dt.Start.ToString("yyyy-MM-dd") + "|" + dt.End.ToString("yyyy-MM-dd") + "|" + dt.Delta + "|" + DigitShapes.None + "," + DigitShapes.Context + "," + DigitShapes.NativeNational);
                    var ci = CultureInfo.InvariantCulture.CompareInfo;
                    var sc = ci.GetStringComparer(CompareOptions.IgnoreCase);
                    Console.WriteLine("X2=" + object.ReferenceEquals(ci.GetStringComparer(CompareOptions.Ordinal), StringComparer.Ordinal) + "|" + object.ReferenceEquals(ci.GetStringComparer(CompareOptions.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase) + "|" + sc.Compare("A", "a") + "|" + sc.Equals("A", "a") + "|" + (sc.GetHashCode("A") == sc.GetHashCode("a")) + "|" + ci.GetStringComparer(CompareOptions.None).Compare("a", "b") + "|" + Ex(() => ((CompareInfo)null).GetStringComparer(CompareOptions.None)) + "|" + Ex(() => Calendar.ReadOnly(null)));
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_Wave33Test");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "Wave33Test", code);
        var exe = Path.Combine(dir, "Wave33Test.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("Wave33 Calendar/ISOWeek compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("Wave33 native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("Wave33 zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("Calendar base arithmetic/rounding/bounds", rOut.Contains("B1=2024-02-29 05:06:07|Unspecified|2025-02-28") && rOut.Contains("B2=2024-01-02|2024-01-02 01:00|2023-12-31 23:59|00:01:01|2024-01-15|00:00:00.2|2023-12-31 23:59:59.998") && rOut.Contains("B3=ArgumentOutOfRangeException|ArgumentOutOfRangeException|ArgumentException|ArgumentOutOfRangeException"), rOut);
        Assert("GregorianCalendar metadata/validation/leap rules", rOut.Contains("G1=0001-01-01|9999-12-31|SolarCalendar|1,1|1|Localized") && rOut.Contains("G2=ArgumentOutOfRangeException|ArgumentOutOfRangeException|ok") && rOut.Contains("G3=29|366|12|True|True|0|False|1") && rOut.Contains("G4=ArgumentOutOfRangeException|ArgumentOutOfRangeException|ArgumentOutOfRangeException|ArgumentOutOfRangeException|ArgumentOutOfRangeException|ArgumentOutOfRangeException"), rOut);
        Assert("GregorianCalendar ToDateTime/getters/TwoDigitYearMax/readonly/clone", rOut.Contains("G5=2024-02-29 01:02:03.4|ArgumentOutOfRangeException|2024|1|31|Wednesday|31|5|6|7|0") && rOut.Contains("G6=2049|2030|1999|2050|ArgumentOutOfRangeException|ArgumentOutOfRangeException") && rOut.Contains("G7=2050|2050|1951|ArgumentOutOfRangeException|ArgumentOutOfRangeException") && rOut.Contains("R1=True|False|InvalidOperationException|InvalidOperationException|True|3") && rOut.Contains("R2=False|2050|3"), rOut);
        Assert("Calendar week rules and ISOWeek operations", rOut.Contains("W1=1|2|1|1|1|53|ArgumentOutOfRangeException|ArgumentOutOfRangeException") && rOut.Contains("I1=1|2024|52|2022|53|2020|53|52") && rOut.Contains("I2=2024-01-01|2024-12-29|2024-01-01|2024-01-07|2024-01-07|1|2020") && rOut.Contains("I3=ArgumentOutOfRangeException|ArgumentOutOfRangeException|ArgumentOutOfRangeException|ArgumentOutOfRangeException|ArgumentOutOfRangeException"), rOut);
        Assert("DaylightTime/DigitShapes/GlobalizationExtensions", rOut.Contains("X1=2024-03-10|2024-11-03|01:00:00|None,Context,NativeNational") && rOut.Contains("X2=True|True|0|True|True|-1|ArgumentNullException|ArgumentNullException"), rOut);
    }

    [IllvmTest("text", Name = "Utf16StringAndFixedCharPtr", Order = 270)]
    public static void TestUtf16StringAndFixedCharPtr()
    {
        const string code = """
            using System;
            using System.Runtime;
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;
            using System.Text;

            public static unsafe class TestProgram
            {
                [DllImport("kernel32.dll", ExactSpelling = true)]
                private static extern int lstrlenW(char* lpString);

                private static void RunTests()
                {
                    // 1. RuntimeHelpers.OffsetToStringData == 20
                    int offset = RuntimeHelpers.OffsetToStringData;
                    Console.WriteLine("OFFSET=" + offset.ToString());

                    // 2. Chinese, Arabic, and 4-byte Emoji UTF-16 .Length and [i] indexing
                    string cn = "这是通过 unsafe 指针传入的内容。";
                    string ar = "مرحبا";
                    string emoji = "😀";
                    bool idxOk = cn.Length == 20
                              && cn[0] == '这'
                              && cn[1] == '是'
                              && cn[5] == 'u'
                              && cn[12] == '指'
                              && cn[19] == '。'
                              && ar.Length == 5
                              && ar[0] == '\u0645'
                              && ar[4] == '\u0627'
                              && emoji.Length == 2
                              && emoji[0] == '\uD83D'
                              && emoji[1] == '\uDE00';
                    Console.WriteLine("INDEX=" + cn.Length.ToString() + "," + ar.Length.ToString() + "," + emoji.Length.ToString() + "," + (idxOk ? "1" : "0"));

                    // 3. fixed (char* p = str) on Chinese, ASCII, empty, null + zero-copy Win32 lstrlenW
                    string ascii = "Hello, UTF-16!";
                    string empty = "";
                    string nullStr = null;

                    int cnWinLen = -1;
                    bool cnPtrOk = false;
                    fixed (char* p = cn)
                    {
                        if (p != null)
                        {
                            cnPtrOk = (p[0] == '这' && p[12] == '指' && p[cn.Length] == '\0');
                            cnWinLen = lstrlenW(p);
                        }
                    }

                    int asciiWinLen = -1;
                    bool asciiPtrOk = false;
                    fixed (char* pa = ascii)
                    {
                        if (pa != null)
                        {
                            asciiPtrOk = (pa[0] == 'H' && pa[ascii.Length] == '\0');
                            asciiWinLen = lstrlenW(pa);
                        }
                    }

                    int emptyWinLen = -1;
                    bool emptyPtrOk = false;
                    fixed (char* pe = empty)
                    {
                        if (pe != null)
                        {
                            emptyPtrOk = (pe[0] == '\0');
                            emptyWinLen = lstrlenW(pe);
                        }
                    }

                    bool nullPtrOk = false;
                    fixed (char* pn = nullStr)
                    {
                        nullPtrOk = (pn == null);
                    }

                    Console.WriteLine("FIXED=" + (cnPtrOk ? "1" : "0") + "," + cnWinLen.ToString() + ","
                                    + (asciiPtrOk ? "1" : "0") + "," + asciiWinLen.ToString() + ","
                                    + (emptyPtrOk ? "1" : "0") + "," + emptyWinLen.ToString() + ","
                                    + (nullPtrOk ? "1" : "0"));

                    // 4. new string(char*) and new string(char*, start, len) roundtrip with Chinese
                    string fullCopy = null;
                    string subCopy = null;
                    fixed (char* p = cn)
                    {
                        fullCopy = new string(p);
                        subCopy = new string(p, 12, 7);
                    }
                    bool ctorOk = (fullCopy == cn && fullCopy.Length == 20 && subCopy == "指针传入的内容" && subCopy.Length == 7);
                    Console.WriteLine("CTOR=" + (ctorOk ? "1" : "0"));

                    // 5. Encoding.UTF8.GetBytes / GetString roundtrip with Chinese + Emoji
                    string mixed = "你好😀世界";
                    byte[] utf8Bytes = Encoding.UTF8.GetBytes(mixed);
                    string roundtrip = Encoding.UTF8.GetString(utf8Bytes);
                    bool utf8Ok = (mixed.Length == 6 && utf8Bytes.Length == 16 && roundtrip == mixed && roundtrip[2] == '\uD83D' && roundtrip[3] == '\uDE00');
                    Console.WriteLine("UTF8=" + utf8Bytes.Length.ToString() + "," + roundtrip.Length.ToString() + "," + (utf8Ok ? "1" : "0"));

                    // 6. Rune enumeration over Chinese + Emoji
                    int runeCount = 0;
                    int emojiScalar = 0;
                    int firstScalar = 0;
                    int lastScalar = 0;
                    foreach (Rune r in mixed.EnumerateRunes())
                    {
                        if (runeCount == 0) firstScalar = r.Value;
                        if (r.Plane == 1) emojiScalar = r.Value;
                        lastScalar = r.Value;
                        runeCount++;
                    }
                    bool runeOk = (runeCount == 5 && firstScalar == 0x4F60 && emojiScalar == 0x1F600 && lastScalar == 0x754C);
                    Console.WriteLine("RUNE=" + runeCount.ToString() + "," + emojiScalar.ToString("X") + "," + (runeOk ? "1" : "0"));
                }

                public static int Main()
                {
                    // Warm up lazy static singletons (Encoding.UTF8, Console) before measuring per-run ARC delta
                    var warmup = Encoding.UTF8;
                    if (warmup == null) return 1;
                    Console.WriteLine("UTF16_TEST_START");
                    long liveBefore = Arc.LiveObjectCount();
                    RunTests();
                    long liveAfter = Arc.LiveObjectCount();
                    Console.WriteLine("ARC_DELTA=" + (liveAfter - liveBefore).ToString());
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_Utf16FixedCharPtrTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "Utf16FixedCharPtrTest", code, allowUnsafe: true);
        var exe = Path.Combine(dir, "Utf16FixedCharPtrTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("Utf16FixedCharPtr compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        Assert("Utf16FixedCharPtr zero compiler warnings", !cErr.Contains("warning "), $"STDERR:\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] Utf16FixedCharPtrTest.exe size = {new FileInfo(exe).Length} bytes");
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("Utf16FixedCharPtr native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("Utf16FixedCharPtr zero ARC memory leaks (--debug-arc)", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("Utf16FixedCharPtr zero ARC live delta", rOut.Contains("ARC_DELTA=0"), rOut);
        Assert("Utf16FixedCharPtr RuntimeHelpers.OffsetToStringData == 20", rOut.Contains("OFFSET=20"), rOut);
        Assert("Utf16FixedCharPtr Chinese/Arabic/Emoji UTF-16 Length & indexing", rOut.Contains("INDEX=20,5,2,1"), rOut);
        Assert("Utf16FixedCharPtr fixed(char*) Chinese/ASCII/empty/null + Win32 lstrlenW", rOut.Contains("FIXED=1,20,1,14,1,0,1"), rOut);
        Assert("Utf16FixedCharPtr new string(char*) & (char*, start, len) Chinese roundtrip", rOut.Contains("CTOR=1"), rOut);
        Assert("Utf16FixedCharPtr Encoding.UTF8 GetBytes/GetString Chinese+Emoji roundtrip", rOut.Contains("UTF8=16,6,1"), rOut);
        Assert("Utf16FixedCharPtr Rune enumeration over Chinese+Emoji", rOut.Contains("RUNE=5,1F600,1"), rOut);
    }

    [IllvmTest("text", Name = "ZeroCopySpanAndStringAsSpan", Order = 280)]
    public static void TestZeroCopySpanAndStringAsSpan()
    {
        const string code = """
            using System;
            using System.Runtime;

            public class Animal
            {
                public string Name;
                public Animal(string name) { Name = name; }
            }

            public class Dog : Animal
            {
                public Dog(string name) : base(name) { }
            }

            public static unsafe class TestProgram
            {
                private static void RunZeroCopyChecks()
                {
                    string cjk = "你好世界-ILLVM";
                    Dog[] dogs = new Dog[] { new Dog("A"), new Dog("B"), new Dog("C") };

                    // Warm up any static state before measuring strict zero-copy deltas
                    long before = Arc.LiveObjectCount();

                    // 1. Implicit String -> ReadOnlySpan<char>, AsSpan(...), Slice(...)
                    ReadOnlySpan<char> full = cjk;
                    ReadOnlySpan<char> asAll = cjk.AsSpan();
                    ReadOnlySpan<char> asTail = cjk.AsSpan(2);
                    ReadOnlySpan<char> asSub = cjk.AsSpan(1, 3);
                    ReadOnlySpan<char> sliced = full.Slice(5, 5);
                    bool eqOk = (full == asAll) && (full != asSub) && (asTail.Length == 8)
                             && (full[0] == '你') && (full[1] == '好') && (full[2] == '世') && (full[3] == '界')
                             && (asSub[0] == '好') && (asSub[2] == '界')
                             && (sliced[0] == 'I') && (sliced[4] == 'M');

                    // 2. Zero-copy ReadOnlySpan<Animal>.CastUp(ReadOnlySpan<Dog>)
                    ReadOnlySpan<Dog> dogSpan = new ReadOnlySpan<Dog>(dogs);
                    ReadOnlySpan<Animal> animalSpan = ReadOnlySpan<Animal>.CastUp(dogSpan);
                    bool castOk = (animalSpan.Length == 3) && (animalSpan[0].Name == "A") && (animalSpan[2].Name == "C");

                    // 3. Zero-copy stackalloc -> Span<int> & Span<char>
                    Span<int> stackInts = stackalloc int[4];
                    stackInts[0] = 10;
                    stackInts[1] = 20;
                    stackInts[2] = 30;
                    stackInts[3] = 40;
                    Span<int> intSlice = stackInts.Slice(1, 2);
                    int intSum = 0;
                    foreach (int v in intSlice) intSum += v;

                    Span<char> stackChars = stackalloc char[3];
                    stackChars[0] = '中';
                    stackChars[1] = '文';
                    stackChars[2] = '!';
                    bool stackOk = (intSum == 50) && (stackChars[0] == '中') && (stackChars[1] == '文') && (stackChars[2] == '!');

                    long after = Arc.LiveObjectCount();
                    long zeroCopyDelta = after - before;

                    // 4. ReadOnlySpan<char>.ToString() & new string(ReadOnlySpan<char>)
                    string s1 = asSub.ToString();
                    string s2 = new string(sliced);
                    string s3 = stackChars.ToString();
                    bool strOk = (s1 == "好世界") && (s2 == "ILLVM") && (s3 == "中文!");

                    Console.WriteLine("ZC_DELTA=" + zeroCopyDelta.ToString());
                    Console.WriteLine("ZC_OPS=" + (eqOk ? "1" : "0") + "," + (castOk ? "1" : "0") + "," + (stackOk ? "1" : "0") + "," + (strOk ? "1" : "0"));
                }

                private static void RunArcSpanOpsAndBounds()
                {
                    // 5. Span<string> overwrites, overlapping CopyTo (forward & backward), Fill, Clear
                    string[] arr = new string[]
                    {
                        "S" + 0.ToString(),
                        "S" + 1.ToString(),
                        "S" + 2.ToString(),
                        "S" + 3.ToString(),
                        "S" + 4.ToString()
                    };
                    Span<string> sp = new Span<string>(arr);

                    // Overwrite existing ARC slot
                    sp[2] = "X" + 2.ToString();

                    // Overlapping CopyTo forward (dest > src): [0..3) -> [1..4) => S0, S0, S1, X2, S4
                    sp.Slice(0, 3).CopyTo(sp.Slice(1, 3));
                    bool fwdOk = (arr[0] == "S0") && (arr[1] == "S0") && (arr[2] == "S1") && (arr[3] == "X2") && (arr[4] == "S4");

                    // Overlapping CopyTo backward (dest < src): [2..5) -> [0..3) => S1, X2, S4, X2, S4
                    sp.Slice(2, 3).CopyTo(sp.Slice(0, 3));
                    bool bwdOk = (arr[0] == "S1") && (arr[1] == "X2") && (arr[2] == "S4") && (arr[3] == "X2") && (arr[4] == "S4");

                    // Fill & Clear with ARC strings
                    string filled = "F" + 9.ToString();
                    sp.Slice(1, 3).Fill(filled);
                    bool fillOk = (arr[0] == "S1") && (arr[1] == "F9") && (arr[2] == "F9") && (arr[3] == "F9") && (arr[4] == "S4");

                    sp.Slice(0, 2).Clear();
                    bool clearOk = (arr[0] == null) && (arr[1] == null) && (arr[2] == "F9");

                    // 6. Bounds checks
                    bool idxThrown = false;
                    try
                    {
                        string bad = sp[10];
                        if (bad != null) idxThrown = false;
                    }
                    catch (IndexOutOfRangeException)
                    {
                        idxThrown = true;
                    }

                    bool sliceThrown = false;
                    try
                    {
                        var badSlice = sp.Slice(3, 5);
                        if (badSlice.Length > 0) sliceThrown = false;
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        sliceThrown = true;
                    }

                    Console.WriteLine("SPAN_ARC=" + (fwdOk ? "1" : "0") + "," + (bwdOk ? "1" : "0") + ","
                                    + (fillOk ? "1" : "0") + "," + (clearOk ? "1" : "0") + ","
                                    + (idxThrown ? "1" : "0") + "," + (sliceThrown ? "1" : "0"));
                }

                public static int Main()
                {
                    Console.WriteLine("SPAN_ZC_START");
                    long liveBefore = Arc.LiveObjectCount();
                    RunZeroCopyChecks();
                    RunArcSpanOpsAndBounds();
                    long liveAfter = Arc.LiveObjectCount();
                    Console.WriteLine("ARC_DELTA=" + (liveAfter - liveBefore).ToString());
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_ZeroCopySpanTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "ZeroCopySpanTest", code, allowUnsafe: true);
        var exe = Path.Combine(dir, "ZeroCopySpanTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("ZeroCopySpan compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        Assert("ZeroCopySpan zero compiler warnings", !cErr.Contains("warning "), $"STDERR:\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] ZeroCopySpanTest.exe size = {new FileInfo(exe).Length} bytes");
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("ZeroCopySpan native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("ZeroCopySpan zero ARC memory leaks (--debug-arc)", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("ZeroCopySpan zero ARC live delta", rOut.Contains("ARC_DELTA=0"), rOut);
        Assert("ZeroCopySpan zero-copy Arc.LiveObjectCount delta == 0", rOut.Contains("ZC_DELTA=0"), rOut);
        Assert("ZeroCopySpan implicit/AsSpan/Slice/CastUp/stackalloc/ToString/new string", rOut.Contains("ZC_OPS=1,1,1,1"), rOut);
        Assert("ZeroCopySpan Span<string> overwrite, overlap CopyTo, Fill, Clear, bounds", rOut.Contains("SPAN_ARC=1,1,1,1,1,1"), rOut);
    }

    [IllvmTest("text", Name = "ConsoleEncodingParity", Order = 290)]
    public static void TestConsoleEncodingParity()
    {
        const string code = """
            using System;
            using System.Runtime;
            using System.Text;

            public static class TestProgram
            {
                private static void RunCodePageRoundtrips()
                {
                    // CP 936 (GBK)
                    Encoding gbk = Encoding.GetEncoding(936);
                    byte[] niHao = gbk.GetBytes("你好");
                    bool gbkNiHao = (niHao.Length == 4)
                                 && (niHao[0] == 0xC4) && (niHao[1] == 0xE3)
                                 && (niHao[2] == 0xBA) && (niHao[3] == 0xC3)
                                 && (gbk.GetString(niHao) == "你好");

                    string uiText = "用户点击了确定";
                    byte[] uiBytes = gbk.GetBytes(uiText);
                    bool gbkUi = (uiBytes.Length == 14) && (gbk.GetString(uiBytes) == uiText);

                    // CP 950 (Big5)
                    Encoding big5 = Encoding.GetEncoding(950);
                    string trad = "繁體中文";
                    byte[] big5Bytes = big5.GetBytes(trad);
                    bool big5Ok = (big5Bytes.Length == 8) && (big5.GetString(big5Bytes) == trad);

                    // CP 932 (Shift-JIS)
                    Encoding sjis = Encoding.GetEncoding(932);
                    string jp = "日本語テスト";
                    byte[] sjisBytes = sjis.GetBytes(jp);
                    bool sjisOk = (sjisBytes.Length == 12) && (sjis.GetString(sjisBytes) == jp);

                    // CP 1252 (Windows-1252)
                    Encoding cp1252 = Encoding.GetEncoding(1252);
                    string west = "café€";
                    byte[] wBytes = cp1252.GetBytes(west);
                    bool cp1252Ok = (wBytes.Length == 5)
                                 && (wBytes[3] == 0xE9) && (wBytes[4] == 0x80)
                                 && (cp1252.GetString(wBytes) == west);

                    Console.WriteLine("CP=" + (gbkNiHao ? "1" : "0") + "," + (gbkUi ? "1" : "0") + ","
                                    + (big5Ok ? "1" : "0") + "," + (sjisOk ? "1" : "0") + "," + (cp1252Ok ? "1" : "0"));
                }

                public static int Main(string[] args)
                {
                    if (args.Length == 0 || args[0] == "enc")
                    {
                        // Warm up singletons before delta check
                        var w = Encoding.UTF8;
                        if (w == null) return 1;
                        Console.WriteLine("ENC_START");
                        long before = Arc.LiveObjectCount();
                        RunCodePageRoundtrips();
                        long after = Arc.LiveObjectCount();
                        Console.WriteLine("ARC_DELTA=" + (after - before).ToString());
                        return 0;
                    }

                    if (args[0] == "out")
                    {
                        Console.OutputEncoding = Encoding.ASCII;
                        Console.WriteLine("A你B");

                        Console.OutputEncoding = Encoding.GetEncoding(936);
                        Console.WriteLine("你好");

                        Console.OutputEncoding = Encoding.UTF8;
                        Console.WriteLine("你好😀");

                        Console.OutputEncoding = Encoding.Unicode;
                        Console.WriteLine("Hi");
                        return 0;
                    }

                    if (args[0] == "in-gbk")
                    {
                        Console.InputEncoding = Encoding.GetEncoding(936);
                        Console.OutputEncoding = Encoding.UTF8;
                        string l1 = Console.ReadLine();
                        string l2 = Console.ReadLine();
                        string l3 = Console.ReadLine();
                        bool ok = (l1 == "你好") && (l2 == "用户点击了确定") && (l3 == null);
                        Console.WriteLine("IN_GBK=" + (ok ? "1" : "0"));
                        return ok ? 0 : 1;
                    }

                    if (args[0] == "in-utf8")
                    {
                        Console.InputEncoding = Encoding.UTF8;
                        Console.OutputEncoding = Encoding.UTF8;
                        string l1 = Console.ReadLine();
                        string l2 = Console.ReadLine();
                        string l3 = Console.ReadLine();
                        bool ok = (l1 == "你好😀") && (l2 == "ILLVM-UTF8") && (l3 == null);
                        Console.WriteLine("IN_UTF8=" + (ok ? "1" : "0"));
                        return ok ? 0 : 1;
                    }

                    return 2;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_ConsoleEncodingParityTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "ConsoleEncodingParityTest", code);
        var exe = Path.Combine(dir, "ConsoleEncodingParityTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("ConsoleEncodingParity compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        Assert("ConsoleEncodingParity zero compiler warnings", !cErr.Contains("warning "), $"STDERR:\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] ConsoleEncodingParityTest.exe size = {new FileInfo(exe).Length} bytes");

        // 1. CodePageEncoding roundtrips (936, 950, 932, 1252) + ARC zero leak
        var (eCode, eOut, eErr) = RunProcess(exe, "enc");
        Assert("ConsoleEncodingParity CodePageEncoding exits 0", eCode == 0, $"exit={eCode}\nOUT:\n{eOut}\nERR:\n{eErr}");
        Assert("ConsoleEncodingParity CodePageEncoding zero ARC leaks", !eErr.Contains("MEMORY LEAK"), $"STDERR:\n{eErr}");
        Assert("ConsoleEncodingParity CodePageEncoding zero ARC delta", eOut.Contains("ARC_DELTA=0"), eOut);
        Assert("ConsoleEncodingParity CP 936/950/932/1252 byte-exact roundtrips", eOut.Contains("CP=1,1,1,1,1"), eOut);

        // 2. Console.OutputEncoding switching (ASCII -> 936 -> UTF8 -> Unicode) raw stdout bytes
        var (oCode, oBytes, oErr) = RunProcessRaw(exe, "out", stdinBytes: null);
        byte[] expectedOut =
        [
            // ASCII: "A你B\r\n" -> 41 3F 42 0D 0A
            0x41, 0x3F, 0x42, 0x0D, 0x0A,
            // CP 936: "你好\r\n" -> C4 E3 BA C3 0D 0A
            0xC4, 0xE3, 0xBA, 0xC3, 0x0D, 0x0A,
            // UTF-8: "你好😀\r\n" -> E4 BD A0 E5 A5 BD F0 9F 98 80 0D 0A
            0xE4, 0xBD, 0xA0, 0xE5, 0xA5, 0xBD, 0xF0, 0x9F, 0x98, 0x80, 0x0D, 0x0A,
            // Unicode (UTF-16LE): "Hi\r\n" -> 48 00 69 00 0D 00 0A 00
            0x48, 0x00, 0x69, 0x00, 0x0D, 0x00, 0x0A, 0x00
        ];
        Assert("ConsoleEncodingParity OutputEncoding switch exits 0", oCode == 0, $"exit={oCode}\nERR:\n{oErr}");
        Assert("ConsoleEncodingParity OutputEncoding switch zero ARC leaks", !oErr.Contains("MEMORY LEAK"), $"STDERR:\n{oErr}");
        Assert("ConsoleEncodingParity OutputEncoding raw stdout bytes exact (ASCII/936/UTF8/Unicode)",
            oBytes.AsSpan().SequenceEqual(expectedOut),
            $"ACTUAL={BitConverter.ToString(oBytes)}\nEXPECT={BitConverter.ToString(expectedOut)}");

        // 3. Console.InputEncoding = 936 (GBK) + Console.ReadLine() with raw GBK stdin bytes
        byte[] gbkStdin =
        [
            // "你好\r\n"
            0xC4, 0xE3, 0xBA, 0xC3, 0x0D, 0x0A,
            // "用户点击了确定\n" (14 GBK bytes + LF)
            0xD3, 0xC3, 0xBB, 0xA7, 0xB5, 0xE3, 0xBB, 0xF7, 0xC1, 0xCB, 0xC8, 0xB7, 0xB6, 0xA8, 0x0A
        ];
        var (igCode, igBytes, igErr) = RunProcessRaw(exe, "in-gbk", gbkStdin);
        string igOut = System.Text.Encoding.UTF8.GetString(igBytes);
        Assert("ConsoleEncodingParity InputEncoding GBK (936) ReadLine + EOF", igCode == 0 && igOut.Contains("IN_GBK=1"),
            $"exit={igCode}\nOUT={igOut}\nERR={igErr}");
        Assert("ConsoleEncodingParity InputEncoding GBK zero ARC leaks", !igErr.Contains("MEMORY LEAK"), $"STDERR:\n{igErr}");

        // 4. Console.InputEncoding = UTF-8 + Console.ReadLine() with raw UTF-8 stdin bytes
        byte[] utf8Stdin = System.Text.Encoding.UTF8.GetBytes("你好😀\r\nILLVM-UTF8\n");
        var (iuCode, iuBytes, iuErr) = RunProcessRaw(exe, "in-utf8", utf8Stdin);
        string iuOut = System.Text.Encoding.UTF8.GetString(iuBytes);
        Assert("ConsoleEncodingParity InputEncoding UTF-8 ReadLine + EOF", iuCode == 0 && iuOut.Contains("IN_UTF8=1"),
            $"exit={iuCode}\nOUT={iuOut}\nERR={iuErr}");
        Assert("ConsoleEncodingParity InputEncoding UTF-8 zero ARC leaks", !iuErr.Contains("MEMORY LEAK"), $"STDERR:\n{iuErr}");
    }

    [IllvmTest("text", Name = "FullUnicodeAndStringParity", Order = 300)]
    public static void TestFullUnicodeAndStringParity()
    {
        Console.WriteLine("\n--- Test: FullUnicodeAndStringParity (Win32 W-API File/Env/Args + sbyte* ctors + P/Invoke MarshalAs/Return/StringBuilder + Zero-Copy Encoding + Win32 NLS) ---");
        const string code = """
            using System;
            using System.Globalization;
            using System.IO;
            using System.Runtime;
            using System.Runtime.InteropServices;
            using System.Text;

            public static class TestProgram
            {
                [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
                private static extern string GetCommandLineW();

                [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
                private static extern uint GetCurrentDirectoryW(uint nBufferLength, StringBuilder lpBuffer);

                [DllImport("kernel32.dll", EntryPoint = "lstrlenA")]
                private static extern int StrLenUtf8([MarshalAs(UnmanagedType.LPUTF8Str)] string s);

                [DllImport("kernel32.dll", EntryPoint = "lstrlenW")]
                private static extern int StrLenW([MarshalAs(UnmanagedType.LPWStr)] string s);

                private static unsafe bool TestSByteConstructors()
                {
                    byte[] ascii = new byte[] { (byte)'H', (byte)'i', (byte)'!', 0 };
                    string s1;
                    fixed (byte* p = ascii) s1 = new string((sbyte*)p);

                    byte[] u8 = Encoding.UTF8.GetBytes("你好UTF8");
                    string s2;
                    fixed (byte* p = u8) s2 = new string((sbyte*)p, 0, u8.Length, Encoding.UTF8);

                    byte[] gbk = Encoding.GetEncoding(936).GetBytes("中文GBK");
                    string s3;
                    fixed (byte* p = gbk) s3 = new string((sbyte*)p, 0, gbk.Length, Encoding.GetEncoding(936));

                    return s1 == "Hi!" && s2 == "你好UTF8" && s3 == "中文GBK";
                }

                private static unsafe bool TestZeroCopyEncoding()
                {
                    string text = "你好世界123";
                    long before = Arc.LiveObjectCount();
                    int byteCount = Encoding.UTF8.GetByteCount(text);
                    byte* u8Buf = stackalloc byte[32];
                    Span<byte> u8Span = new Span<byte>(u8Buf, 32);
                    int written = Encoding.UTF8.GetBytes(text.AsSpan(), u8Span);
                    char* cBuf = stackalloc char[32];
                    Span<char> cSpan = new Span<char>(cBuf, 32);
                    int charsWritten = Encoding.UTF8.GetChars(new ReadOnlySpan<byte>(u8Buf, written), cSpan);
                    long after = Arc.LiveObjectCount();
                    bool match = byteCount == 15 && written == 15 && charsWritten == text.Length && cBuf[0] == '你' && cBuf[3] == '界';
                    return match && (after - before == 0);
                }

                private static bool TestUnicodeFileAndDir(string rootDir)
                {
                    string zhDir = Path.Combine(rootDir, "测试目录_中文");
                    if (!Directory.Exists(zhDir)) Directory.CreateDirectory(zhDir);
                    string f1 = Path.Combine(zhDir, "你好世界.txt");
                    string f2 = Path.Combine(zhDir, "副本_文档.txt");
                    File.WriteAllText(f1, "中文内容_ILLVM");
                    bool exists1 = File.Exists(f1);
                    string content = File.ReadAllText(f1);
                    File.Copy(f1, f2, true);
                    bool exists2 = File.Exists(f2);

                    string[] files = Directory.GetFiles(zhDir);
                    bool foundZh = false;
                    for (int i = 0; i < files.Length; i++)
                    {
                        if (files[i].Contains("你好世界.txt")) foundZh = true;
                    }

                    // FileStream with Chinese path
                    string f3 = Path.Combine(zhDir, "流文件_测试.bin");
                    using (var fs = new FileStream(f3, FileMode.Create, FileAccess.Write))
                    {
                        byte[] payload = Encoding.UTF8.GetBytes("FS_中文");
                        fs.Write(payload, 0, payload.Length);
                    }
                    string fsBack = File.ReadAllText(f3);

                    File.Delete(f1);
                    File.Delete(f2);
                    File.Delete(f3);
                    Directory.Delete(zhDir);
                    return exists1 && exists2 && content == "中文内容_ILLVM" && foundZh && fsBack == "FS_中文";
                }

                private static bool TestUnicodeEnvAndPInvoke(string[] args)
                {
                    // Unicode Env
                    Environment.SetEnvironmentVariable("ILLVM_中文键", "中文值_你好");
                    string envVal = Environment.GetEnvironmentVariable("ILLVM_中文键");
                    string expanded = Environment.ExpandEnvironmentVariables("前_%ILLVM_中文键%_后");
                    Environment.SetEnvironmentVariable("ILLVM_中文键", null);

                    // Console.Title W-API (must not crash)
                    Console.Title = "ILLVM_中文标题";

                    // Args with Chinese
                    bool argsOk = args.Length >= 3 && args[1] == "中文参数" && args[2] == "你好 世界";

                    // P/Invoke return string (GetCommandLineW)
                    string cmdLine = GetCommandLineW();
                    bool retStrOk = cmdLine != null && cmdLine.Contains("中文参数");

                    // P/Invoke StringBuilder out buffer (GetCurrentDirectoryW)
                    var sb = new StringBuilder(512);
                    uint n = GetCurrentDirectoryW((uint)sb.Capacity, sb);
                    string curDir = Environment.CurrentDirectory;
                    bool sbOk = n > 0 && sb.ToString() == curDir;

                    // P/Invoke [MarshalAs(UnmanagedType.LPUTF8Str)] & LPWStr
                    int u8Len = StrLenUtf8("你好");
                    int wLen = StrLenW("你好");
                    bool marshalAsOk = u8Len == 6 && wLen == 2;

                    return envVal == "中文值_你好"
                        && expanded == "前_中文值_你好_后"
                        && argsOk && retStrOk && sbOk && marshalAsOk;
                }

                private static bool TestWin32Nls()
                {
                    bool charCase = char.ToUpper('ä') == 'Ä'
                                 && char.ToLower('Π') == 'π'
                                 && char.ToUpper('д') == 'Д';
                    bool strCase = "äöü".ToUpperInvariant() == "ÄÖÜ"
                                && "ΠΡΟΣ".ToLowerInvariant() == "προσ";
                    bool ordIc = string.Equals("ÄÖÜ", "äöü", StringComparison.OrdinalIgnoreCase)
                              && string.Equals("ΠΡΟΣ", "προσ", StringComparison.OrdinalIgnoreCase);
                    bool turkic = new CultureInfo("tr-TR").TextInfo.ToUpper("i") == "\u0130";
                    return charCase && strCase && ordIc && turkic;
                }

                private static void RunAll(string[] args)
                {
                    Console.OutputEncoding = Encoding.UTF8;
                    if (args.Length > 0 && args[0] == "throw-zh")
                    {
                        throw new InvalidOperationException("中文未捕获异常测试");
                    }

                    bool ok1 = TestUnicodeFileAndDir(args[0]);
                    bool ok2 = TestUnicodeEnvAndPInvoke(args);
                    bool ok3 = TestSByteConstructors();
                    bool ok4 = TestZeroCopyEncoding();
                    bool ok5 = TestWin32Nls();
                    Console.WriteLine($"UNICODE_PARITY={ok1},{ok2},{ok3},{ok4},{ok5}");
                }

                public static int Main(string[] args)
                {
                    RunAll(args);
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_FullUnicodeParityTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "FullUnicodeParityTest", code, allowUnsafe: true);
        var exe = Path.Combine(dir, "FullUnicodeParityTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("FullUnicodeParity compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] FullUnicodeParityTest.exe size = {new FileInfo(exe).Length} bytes");

        var (rCode, rBytes, rErr) = RunProcessRaw(exe, $"\"{dir}\" 中文参数 \"你好 世界\"", stdinBytes: null);
        string rOut = System.Text.Encoding.UTF8.GetString(rBytes);
        Assert("FullUnicodeParity native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("FullUnicodeParity zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}");
        Assert("FullUnicodeParity W-API File/Env/Args + sbyte* + P/Invoke + ZeroCopyEncoding + NLS",
            rOut.Contains("UNICODE_PARITY=True,True,True,True,True"), $"OUT:\n{rOut}\nERR:\n{rErr}");

        // Unhandled Chinese exception on stderr (must exit 1 and not leak ARC)
        var (uCode, _, uErr) = RunProcess(exe, "throw-zh");
        Assert("FullUnicodeParity unhandled Chinese exception exits 1", uCode == 1, $"exit={uCode}\nERR:\n{uErr}");
        Assert("FullUnicodeParity unhandled exception has message", uErr.Contains("Unhandled exception:"), $"ERR:\n{uErr}");
    }

    [IllvmTest("text", Name = "NumericDateSequenceAndJsonRegressions", Order = 310)]
    public static void TestNumericDateSequenceAndJsonRegressions()
    {
        Console.WriteLine("\n[Test] Numeric Round-Trip (Dragon4 + >19-digit BigInt), Decimal, DateTime Offset, ReadOnlySequence, Deep BitStack Rollback & JsonSerializer");
        const string code = """
            using System;
            using System.Buffers;
            using System.Collections.Generic;
            using System.Globalization;
            using System.Linq;
            using System.Text;
            using System.Text.Json;
            using System.Threading;
            using System.Threading.Tasks;

            internal sealed class JsonHolder
            {
                public string Name { get; set; }
                public List<string> Tags { get; set; }
                public JsonElement Extra { get; set; }
            }

            internal sealed class TestSegment<T> : ReadOnlySequenceSegment<T>
            {
                public TestSegment(ReadOnlyMemory<T> memory) { Memory = memory; }

                public TestSegment<T> Append(ReadOnlyMemory<T> memory)
                {
                    var seg = new TestSegment<T>(memory) { RunningIndex = RunningIndex + Memory.Length };
                    Next = seg;
                    return seg;
                }
            }

            public static class NumericDateSeqJsonProgram
            {
                private static bool CheckDoubleRoundTrip(double v)
                {
                    string s = v.ToString();
                    if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
                        return false;
                    return BitConverter.DoubleToInt64Bits(parsed) == BitConverter.DoubleToInt64Bits(v);
                }

                private static bool CheckSingleRoundTrip(float v)
                {
                    string s = v.ToString();
                    if (!float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
                        return false;
                    return BitConverter.SingleToInt32Bits(parsed) == BitConverter.SingleToInt32Bits(v);
                }

                private static void RunAll()
                {
                    // 1. Double shortest-round-trip formatting (.NET 11 Dragon4) & -0.0
                    bool dblFmtOk =
                        (0.0).ToString() == "0" &&
                        (-0.0).ToString() == "-0" &&
                        double.MaxValue.ToString() == "1.7976931348623157E+308" &&
                        double.MinValue.ToString() == "-1.7976931348623157E+308" &&
                        double.Epsilon.ToString() == "5E-324" &&
                        BitConverter.Int64BitsToDouble(0x0010000000000000L).ToString() == "2.2250738585072014E-308" &&
                        BitConverter.Int64BitsToDouble(0x000FFFFFFFFFFFFFL).ToString() == "2.225073858507201E-308" &&
                        (1e16).ToString() == "10000000000000000" &&
                        (1e17).ToString() == "1E+17" &&
                        (0.0001).ToString() == "0.0001" &&
                        (0.00001).ToString() == "1E-05";

                    double[] dblSamples = new double[]
                    {
                        0.0, -0.0, 1.0, -1.0, 0.1, 0.3, 1.0 / 3.0, Math.PI, Math.E,
                        double.MaxValue, double.MinValue, double.Epsilon,
                        BitConverter.Int64BitsToDouble(0x0010000000000000L),
                        BitConverter.Int64BitsToDouble(0x000FFFFFFFFFFFFFL),
                        BitConverter.Int64BitsToDouble(0x3FF0000000000001L),
                        BitConverter.Int64BitsToDouble(0x7FEFFFFFFFFFFFFEL)
                    };
                    bool dblRtOk = true;
                    for (int i = 0; i < dblSamples.Length; i++)
                    {
                        if (!CheckDoubleRoundTrip(dblSamples[i])) dblRtOk = false;
                    }

                    // 2. Double >19-digit halfway-tie & subnormal & overflow boundary parsing
                    long tieEvenDown = BitConverter.DoubleToInt64Bits(
                        double.Parse("1.00000000000000011102230246251565404236316680908203125", CultureInfo.InvariantCulture));
                    long tieAboveUp = BitConverter.DoubleToInt64Bits(
                        double.Parse("1.00000000000000011102230246251565404236316680908203125000000001", CultureInfo.InvariantCulture));
                    long tieOddUp = BitConverter.DoubleToInt64Bits(
                        double.Parse("1.00000000000000033306690738754696212708950042724609375", CultureInfo.InvariantCulture));
                    long subBelow = BitConverter.DoubleToInt64Bits(
                        double.Parse("2.4703282292062327208828439643411e-324", CultureInfo.InvariantCulture));
                    long subAbove = BitConverter.DoubleToInt64Bits(
                        double.Parse("2.4703282292062327208828439643412e-324", CultureInfo.InvariantCulture));
                    double maxBelow = double.Parse("1.797693134862315807937289714053e+308", CultureInfo.InvariantCulture);
                    double maxAbove = double.Parse("1.7976931348623158079372897140531e+308", CultureInfo.InvariantCulture);
                    double fracLeadZero = double.Parse("0.001", CultureInfo.InvariantCulture);
                    // 768+ significant digits & extreme exponents
                    double longZeroExp = double.Parse("0." + new string('0', 500) + "1e+500", CultureInfo.InvariantCulture);
                    double longTrailExp = double.Parse("1" + new string('0', 1000) + "1e-1000", CultureInfo.InvariantCulture);
                    long halfEpsExact = BitConverter.DoubleToInt64Bits(
                        double.Parse("2.4703282292062327208828439643411068618252990130716238221279284125033775363510437593264991818081799618989828234772285886546332835517796989819938739800539093906315035659515570226392290858392449105184435931802849936536152500319370457678249219365623669863658480757001585769269903706311928279558551332927834338409351978015531246597263579574622766465272827220056374006485499977096599470454020828166226237857393450736339007967761930577506740176324673600968951340535537458516661134223766678604162159680461914467291840300530057530849048765391711386591646239524912623653881879636239373280423891018672348497668235089863388587925628302755995657524455507255189313690836254779186948667994968324049705821028513185451396213837722826145437693412532098591327667236328125e-324", CultureInfo.InvariantCulture));
                    long halfEpsPlus = BitConverter.DoubleToInt64Bits(
                        double.Parse("2.47032822920623272088284396434110686182529901307162382212792841250337753635104375932649918180817996189898282347722858865463328355177969898199387398005390939063150356595155702263922908583924491051844359318028499365361525003193704576782492193656236698636584807570015857692699037063119282795585513329278343384093519780155312465972635795746227664652728272200563740064854999770965994704540208281662262378573934507363390079677619305775067401763246736009689513405355374585166611342237666786041621596804619144672918403005300575308490487653917113865916462395249126236538818796362393732804238910186723484976682350898633885879256283027559956575244555072551893136908362547791869486679949683240497058210285131854513962138377228261454376934125320985913276672363281251e-324", CultureInfo.InvariantCulture));

                    bool dblEdgeOk =
                        tieEvenDown == 0x3FF0000000000000L &&
                        tieAboveUp == 0x3FF0000000000001L &&
                        tieOddUp == 0x3FF0000000000002L &&
                        subBelow == 0L &&
                        subAbove == 1L &&
                        maxBelow == double.MaxValue &&
                        double.IsPositiveInfinity(maxAbove) &&
                        fracLeadZero == 0.001 &&
                        longZeroExp == 0.1 &&
                        longTrailExp == 10.0 &&
                        halfEpsExact == 0L &&
                        halfEpsPlus == 1L;
                    Console.WriteLine($"DOUBLE={dblFmtOk},{dblRtOk},{dblEdgeOk}");

                    // 3. Single shortest-round-trip formatting & direct parsing (no double-rounding)
                    bool fltFmtOk =
                        (0.0f).ToString() == "0" &&
                        (-0.0f).ToString() == "-0" &&
                        float.MaxValue.ToString() == "3.4028235E+38" &&
                        float.MinValue.ToString() == "-3.4028235E+38" &&
                        float.Epsilon.ToString() == "1E-45" &&
                        (1e8f).ToString() == "100000000" &&
                        (1e9f).ToString() == "1E+09";

                    float[] fltSamples = new float[]
                    {
                        0.0f, -0.0f, 1.0f, -1.0f, 0.1f, 1.0f / 3.0f, MathF.PI,
                        float.MaxValue, float.MinValue, float.Epsilon,
                        BitConverter.Int32BitsToSingle(0x00800000),
                        BitConverter.Int32BitsToSingle(0x007FFFFF)
                    };
                    bool fltRtOk = true;
                    for (int i = 0; i < fltSamples.Length; i++)
                    {
                        if (!CheckSingleRoundTrip(fltSamples[i])) fltRtOk = false;
                    }
                    // 16777217 is exact midpoint between 16777216f (even) and 16777218f (even);
                    // 16777217.00000000000000000001 must round UP to 16777218f (would fail under double->float double-rounding).
                    float fltMidEven = float.Parse("16777217", CultureInfo.InvariantCulture);
                    float fltMidAbove = float.Parse("16777217.00000000000000000001", CultureInfo.InvariantCulture);
                    bool fltEdgeOk = fltMidEven == 16777216.0f && fltMidAbove == 16777218.0f;
                    Console.WriteLine($"SINGLE={fltFmtOk},{fltRtOk},{fltEdgeOk}");

                    // 4. Decimal leading zeros, zero scale preservation, banker's rounding, sticky digits, 96-bit overflow
                    decimal decLead = decimal.Parse("0.001", CultureInfo.InvariantCulture);
                    decimal decZeroScale = decimal.Parse("0.00", CultureInfo.InvariantCulture);
                    decimal decBankerEven = decimal.Parse("0.00000000000000000000000000005", CultureInfo.InvariantCulture);
                    decimal decBankerSticky = decimal.Parse("0.000000000000000000000000000050001", CultureInfo.InvariantCulture);
                    decimal decBankerOdd = decimal.Parse("0.00000000000000000000000000015", CultureInfo.InvariantCulture);
                    bool decMaxOk = decimal.TryParse(decimal.MaxValue.ToString(), NumberStyles.Number, CultureInfo.InvariantCulture, out decimal decMax) && decMax == decimal.MaxValue;
                    bool decOverflowRejected = !decimal.TryParse("79228162514264337593543950336", NumberStyles.Number, CultureInfo.InvariantCulture, out _);
                    bool decOk =
                        decLead == 0.001m &&
                        decZeroScale.ToString() == "0.00" &&
                        decBankerEven == 0m &&
                        decBankerSticky == 0.0000000000000000000000000001m &&
                        decBankerOdd == 0.0000000000000000000000000002m &&
                        decMaxOk &&
                        decOverflowRejected;
                    Console.WriteLine($"DECIMAL={decOk}");

                    // 5. DateTime ±14:00 UTC offset boundary validation
                    bool dtPlus14 = DateTime.TryParse("2025-06-15T12:00:00+14:00", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
                    bool dtMinus14 = DateTime.TryParse("2025-06-15T12:00:00-14:00", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
                    bool dtPlus1401 = DateTime.TryParse("2025-06-15T12:00:00+14:01", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
                    bool dtMinus1401 = DateTime.TryParse("2025-06-15T12:00:00-14:01", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
                    bool dtPlus15 = DateTime.TryParse("2025-06-15T12:00:00+15:00", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
                    bool dtOk = dtPlus14 && dtMinus14 && !dtPlus1401 && !dtMinus1401 && !dtPlus15;
                    Console.WriteLine($"DATETIME={dtOk}");

                    // 6. ReadOnlySequence<T>: multi-segment ToString(), single/empty/default SequencePosition parity
                    var s1 = new TestSegment<char>("Hello ".ToCharArray());
                    var s2 = s1.Append("ILLVM ".ToCharArray());
                    var s3 = s2.Append("World!".ToCharArray());
                    var seq = new ReadOnlySequence<char>(s1, 0, s3, s3.Memory.Length);
                    var emptyDefault = seq.Slice(default(SequencePosition), default(SequencePosition));
                    var fullDefault = seq.Slice(default(SequencePosition));
                    var prefixDefault = seq.Slice(default(SequencePosition), 5);
                    var sliced = seq.Slice(3, 11); // "lo ILLVM Wo"
                    SequencePosition pos6 = seq.GetPosition(6);
                    var tail = seq.Slice(pos6);

                    var singleSeq = new ReadOnlySequence<char>("Hello World".ToCharArray());
                    bool singleEndObjOk = singleSeq.End.GetObject() != null && singleSeq.GetOffset(default(SequencePosition)) == 0;
                    bool singleDefaultThrew = false;
                    try { _ = singleSeq.Slice(singleSeq.Start, default(SequencePosition)); } catch (ArgumentOutOfRangeException) { singleDefaultThrew = true; }
                    bool singleBothDefaultThrew = false;
                    try { _ = singleSeq.Slice(default(SequencePosition), default(SequencePosition)); } catch (ArgumentOutOfRangeException) { singleBothDefaultThrew = true; }
                    bool emptyDefaultThrew = false;
                    try { _ = ReadOnlySequence<char>.Empty.Slice(default(SequencePosition), default(SequencePosition)); } catch (ArgumentOutOfRangeException) { emptyDefaultThrew = true; }
                    bool defaultSeqOk = default(ReadOnlySequence<char>).Slice(default(SequencePosition), default(SequencePosition)).IsEmpty;

                    bool rosOk =
                        seq.ToString() == "Hello ILLVM World!" &&
                        emptyDefault.Length == 0 &&
                        fullDefault.ToString() == "Hello ILLVM World!" &&
                        prefixDefault.ToString() == "Hello" &&
                        sliced.ToString() == "lo ILLVM Wo" &&
                        tail.ToString() == "ILLVM World!" &&
                        singleEndObjOk &&
                        singleDefaultThrew &&
                        singleBothDefaultThrew &&
                        emptyDefaultThrew &&
                        defaultSeqOk;
                    Console.WriteLine($"ROS={rosOk}");

                    // 7. Deep BitStack (>64 levels) TrySkip rollback + full skip + JsonSerializer collections/dict/anon/null JsonDocument + Task cold cancellation
                    var deepSb = new StringBuilder();
                    for (int i = 0; i < 80; i++) deepSb.Append('[');
                    deepSb.Append("1");
                    byte[] truncBytes = Encoding.UTF8.GetBytes(deepSb.ToString());
                    var opts = new JsonReaderOptions { MaxDepth = 128 };
                    var truncReader = new Utf8JsonReader(truncBytes, isFinalBlock: false, state: new JsonReaderState(opts));
                    bool readStart = truncReader.Read() && truncReader.TokenType == JsonTokenType.StartArray;
                    long consumedBefore = truncReader.BytesConsumed;
                    int depthBefore = truncReader.CurrentDepth;
                    bool skippedTrunc = truncReader.TrySkip();
                    bool rollbackOk =
                        readStart &&
                        !skippedTrunc &&
                        truncReader.TokenType == JsonTokenType.StartArray &&
                        truncReader.BytesConsumed == consumedBefore &&
                        truncReader.CurrentDepth == depthBefore;

                    for (int i = 0; i < 80; i++) deepSb.Append(']');
                    byte[] fullBytes = Encoding.UTF8.GetBytes(deepSb.ToString());
                    var fullReader = new Utf8JsonReader(fullBytes, isFinalBlock: true, state: new JsonReaderState(opts));
                    bool fullSkipOk =
                        fullReader.Read() &&
                        fullReader.TrySkip() &&
                        fullReader.TokenType == JsonTokenType.EndArray &&
                        fullReader.CurrentDepth == 0;

                    byte[] seqJson = JsonSerializer.SerializeToUtf8Bytes(Enumerable.Repeat(1234.56789, 3));
                    double[] rtArr = JsonSerializer.Deserialize<double[]>(seqJson);
                    string anonJson = JsonSerializer.Serialize(new { DateTimeProperty = "2025-01-01", Count = 7 });
                    var dict = JsonSerializer.Deserialize<Dictionary<string, string>>("{\"Hello\":\"World\"}");
                    string floatDictJson = JsonSerializer.Serialize(
                        new Dictionary<string, float> { { "FirstKey", 1.5f } },
                        new JsonSerializerOptions { DictionaryKeyPolicy = JsonNamingPolicy.CamelCase });
                    string intKeyDictJson = JsonSerializer.Serialize(new Dictionary<int, string> { { 42, "ok" } });
                    JsonHolder holder = JsonSerializer.Deserialize<JsonHolder>("{\"Name\":\"Bob\",\"Tags\":[\"x\",\"y\"],\"Extra\":null}");
                    string holderDictJson = JsonSerializer.Serialize(new Dictionary<string, JsonHolder> { { "h", holder } });
                    using JsonDocument nullDoc = JsonSerializer.Deserialize<JsonDocument>("null");
                    bool serOk =
                        rtArr.Length == 3 && rtArr[0] == 1234.56789 && rtArr[2] == 1234.56789 &&
                        anonJson.Contains("\"DateTimeProperty\":\"2025-01-01\"") && anonJson.Contains("\"Count\":7") &&
                        dict.Count == 1 && dict["Hello"] == "World" &&
                        floatDictJson == "{\"firstKey\":1.5}" &&
                        intKeyDictJson == "{\"42\":\"ok\"}" &&
                        holder != null && holder.Name == "Bob" && holder.Tags != null && holder.Tags.Count == 2 && holder.Tags[1] == "y" &&
                        holder.Extra.ValueKind == JsonValueKind.Null &&
                        holderDictJson.Contains("\"h\":{") &&
                        nullDoc != null && nullDoc.RootElement.ValueKind == JsonValueKind.Null;

                    // 8. Cold Task pre-canceled & cancel-before-Start lifecycle
                    bool taskLifecycleOk = true;
                    using (var cts1 = new CancellationTokenSource())
                    {
                        cts1.Cancel();
                        var preCanceled = new Task(() => { }, cts1.Token);
                        bool startThrew = false;
                        try { preCanceled.Start(); } catch (InvalidOperationException) { startThrew = true; }
                        if (preCanceled.Status != TaskStatus.Canceled || !preCanceled.IsCanceled || !preCanceled.IsCompleted || !startThrew)
                            taskLifecycleOk = false;
                        preCanceled.Dispose();
                        preCanceled.Dispose();
                    }
                    using (var cts2 = new CancellationTokenSource())
                    {
                        var lateCanceled = new Task<int>(() => 42, cts2.Token);
                        if (lateCanceled.Status != TaskStatus.Created) taskLifecycleOk = false;
                        bool unstartedDisposeThrew = false;
                        try { lateCanceled.Dispose(); } catch (InvalidOperationException) { unstartedDisposeThrew = true; }
                        cts2.Cancel();
                        bool startThrew2 = false;
                        try { lateCanceled.Start(); } catch (InvalidOperationException) { startThrew2 = true; }
                        if (!unstartedDisposeThrew || lateCanceled.Status != TaskStatus.Canceled || !startThrew2)
                            taskLifecycleOk = false;
                        lateCanceled.Dispose();
                    }
                    Console.WriteLine($"JSON={rollbackOk},{fullSkipOk},{serOk},{taskLifecycleOk}");
                }

                public static int Main()
                {
                    RunAll();
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_NumericDateSeqJsonTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "NumericDateSeqJsonTest", code);
        var exe = Path.Combine(dir, "NumericDateSeqJsonTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("NumericDateSeqJson compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;

        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("NumericDateSeqJson native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("NumericDateSeqJson zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("NumericDateSeqJson Double Dragon4 shortest round-trip & >19-digit halfway-tie parsing", rOut.Contains("DOUBLE=True,True,True"), rOut);
        Assert("NumericDateSeqJson Single Dragon4 shortest round-trip & direct no-double-rounding parsing", rOut.Contains("SINGLE=True,True,True"), rOut);
        Assert("NumericDateSeqJson Decimal leading zeros, zero scale, banker's rounding & 96-bit overflow", rOut.Contains("DECIMAL=True"), rOut);
        Assert("NumericDateSeqJson DateTime ±14:00 UTC offset boundary validation", rOut.Contains("DATETIME=True"), rOut);
        Assert("NumericDateSeqJson ReadOnlySequence<T> multi-segment ToString & default(SequencePosition) slicing", rOut.Contains("ROS=True"), rOut);
        Assert("NumericDateSeqJson Deep BitStack (>64) TrySkip rollback, JsonSerializer & cold Task cancellation", rOut.Contains("JSON=True,True,True,True"), rOut);
    }

    [IllvmTest("text", Name = "JsonPreserveRefFactoryAndWhenEachCwso", Order = 315)]
    public static void TestJsonPreserveRefFactoryAndWhenEachCwso()
    {
        Console.WriteLine("\n[Test] Phase 3: Json ReferenceHandler.Preserve/IgnoreCycles, JsonConverterFactory & Task.WhenEach CWSO");
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Threading.Tasks;

            public sealed class GraphNode
            {
                public string Name { get; set; } = "";
                public GraphNode? Next { get; set; }
            }

            public sealed class BoxedTag
            {
                public string Value { get; set; } = "";
            }

            public sealed class BoxedTagConverterFactory : JsonConverterFactory
            {
                public override bool CanConvert(Type typeToConvert) => typeToConvert == typeof(BoxedTag);
                public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
                    => new InnerConverter();

                private sealed class InnerConverter : JsonConverter<BoxedTag>
                {
                    public override BoxedTag Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
                        => new BoxedTag { Value = "FACTORY:" + (reader.GetString() ?? "") };
                    public override void Write(Utf8JsonWriter writer, BoxedTag value, JsonSerializerOptions options)
                        => writer.WriteStringValue(value.Value);
                }
            }

            public static class Program
            {
                private static async Task<int> RunWhenEachAsync()
                {
                    int total = 0;
                    var tasks = new List<Task<int>>();
                    for (int i = 1; i <= 6; i++)
                    {
                        int captured = i;
                        tasks.Add(Task.Run(async () =>
                        {
                            await Task.Delay(captured * 5);
                            return captured * 10;
                        }));
                    }
                    await foreach (Task<int> done in Task.WhenEach(tasks))
                    {
                        total += await done;
                    }
                    return total;
                }

                public static int Main()
                {
                    // 1. ReferenceHandler.Preserve ($id / $ref)
                    var a = new GraphNode { Name = "A" };
                    var b = new GraphNode { Name = "B", Next = a };
                    a.Next = b;

                    var preserveOpts = new JsonSerializerOptions { ReferenceHandler = ReferenceHandler.Preserve };
                    string preserveJson = JsonSerializer.Serialize(a, preserveOpts);
                    GraphNode? restored = JsonSerializer.Deserialize<GraphNode>(preserveJson, preserveOpts);
                    bool preserveOk = preserveJson.Contains("\"$id\":\"1\"")
                        && preserveJson.Contains("\"$ref\":\"1\"")
                        && restored != null
                        && restored.Name == "A"
                        && restored.Next != null
                        && restored.Next.Name == "B"
                        && ReferenceEquals(restored.Next.Next, restored);

                    // 2. ReferenceHandler.IgnoreCycles
                    var ignoreOpts = new JsonSerializerOptions { ReferenceHandler = ReferenceHandler.IgnoreCycles };
                    string ignoreJson = JsonSerializer.Serialize(a, ignoreOpts);
                    bool ignoreOk = !ignoreJson.Contains("$id") && ignoreJson.Contains("\"Next\":null");

                    // Break test cycles cleanly
                    a.Next = null;
                    b.Next = null;
                    if (restored != null)
                    {
                        if (restored.Next != null) restored.Next.Next = null;
                        restored.Next = null;
                    }

                    // 3. JsonConverterFactory
                    var facOpts = new JsonSerializerOptions();
                    facOpts.Converters.Add(new BoxedTagConverterFactory());
                    string tagJson = JsonSerializer.Serialize(new BoxedTag { Value = "ok" }, facOpts);
                    BoxedTag? tagBack = JsonSerializer.Deserialize<BoxedTag>(tagJson, facOpts);
                    bool factoryOk = tagJson == "\"ok\"" && tagBack != null && tagBack.Value == "FACTORY:ok";

                    // 4. Task.WhenEach with nested closure
                    int sum = RunWhenEachAsync().GetAwaiter().GetResult();
                    bool whenEachOk = sum == 210;

                    bool allOk = preserveOk && ignoreOk && factoryOk && whenEachOk;
                    Console.WriteLine($"PRESERVE={preserveOk} IGNORE={ignoreOk} FACTORY={factoryOk} WHENEACH={whenEachOk}({sum})");
                    Console.WriteLine($"PHASE3_OK={allOk}");
                    return allOk ? 0 : 1;
                }
            }
            """;

        CompileAndRunArcTest("Phase3 JsonPreserveRefFactoryAndWhenEach", "Phase3JsonWhenEachTest", code, "PHASE3_OK=True");
    }

}
