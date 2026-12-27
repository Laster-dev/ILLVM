using System.Diagnostics;
using ILLVM.Tests.Framework;
using static ILLVM.Tests.Framework.TestHarness;

namespace ILLVM.Tests.Suites;

public static class BclParityWavesTests
{
    [IllvmTest("bcl", Name = "DeepParityApis", Order = 900)]
    public static void TestDeepParityApis()
    {
        var code = """
            using System;
            using System.Collections.Generic;
            using System.Globalization;
            using System.IO;

            public static class Program
            {
                public static int Main()
                {
                    // 1. Path: GetFullPath / GetRelativePath / ChangeExtension / TryJoin / GetPathRoot
                    string full = Path.GetFullPath(@"C:\work\proj\..\app\bin\a.txt");
                    string rel = Path.GetRelativePath(@"C:\work\app", full);
                    string chg = Path.ChangeExtension("demo.cs", ".ll");
                    char[] joinBuf = new char[32];
                    bool joined = Path.TryJoin("dir".AsSpan(), "sub".AsSpan(), "file.bin".AsSpan(), joinBuf, out int written);
                    string joinedStr = new string(joinBuf, 0, written);
                    Console.WriteLine($"Path={full == @"C:\work\app\bin\a.txt"},{rel == @"bin\a.txt"},{chg == "demo.ll"},{joined && joinedStr == @"dir\sub\file.bin"}");

                    // 2. TimeSpan & DateTime: Calendar math / LeapYear / Parse / ToString / FileTime / OADate
                    var ts = TimeSpan.Parse("1.02:30:45");
                    var ts2 = ts.Multiply(2.0);
                    bool tsOk = ts.Days == 1 && ts.Hours == 2 && ts.Minutes == 30 && ts.Seconds == 45
                             && ts2.Days == 2 && ts2.Hours == 5 && ts2.Minutes == 1 && ts2.Seconds == 30;
                    var dt = new DateTime(2024, 2, 29, 14, 30, 0, DateTimeKind.Utc);
                    var dtNextYear = dt.AddYears(1); // 2025-02-28
                    var dtParsed = DateTime.Parse("2024-02-29T14:30:00Z");
                    var dtRoundTrip = DateTime.FromFileTimeUtc(dt.ToFileTimeUtc());
                    bool dtOk = DateTime.IsLeapYear(2024) && !DateTime.IsLeapYear(2025)
                             && dt.Year == 2024 && dt.Month == 2 && dt.Day == 29 && dt.DayOfWeek == DayOfWeek.Thursday
                             && dtNextYear.Year == 2025 && dtNextYear.Month == 2 && dtNextYear.Day == 28
                             && dtParsed == dt && dtRoundTrip == dt
                             && dt.ToString("O") == "2024-02-29T14:30:00.0000000Z";
                    Console.WriteLine($"Time={tsOk},{dtOk}");

                    // 3. Int32 & Double: BitOps / Hex Parse / Format / Scientific Double.Parse / Math
                    int hexVal = int.Parse("FF", NumberStyles.HexNumber);
                    bool intOk = hexVal == 255
                              && 255.ToString("X4") == "00FF"
                              && int.PopCount(0b101101) == 4
                              && int.LeadingZeroCount(1) == 31
                              && int.TrailingZeroCount(8) == 3
                              && int.IsPow2(64) && !int.IsPow2(63)
                              && int.Log2(1024) == 10 && int.Log10(9999) == 3;
                    double dVal = double.Parse("3.14e2");
                    bool dblOk = Math.Abs(dVal - 314.0) < 1e-6
                              && double.IsFinite(dVal) && double.IsPow2(8.0) && !double.IsPow2(6.0)
                              && Math.Abs(double.Hypot(3.0, 4.0) - 5.0) < 1e-9
                              && Math.Abs(double.Lerp(10.0, 20.0, 0.25) - 12.5) < 1e-9
                              && Math.Abs(double.SinPi(0.5) - 1.0) < 1e-9;
                    Console.WriteLine($"Num={intOk},{dblOk}");

                    // 4. Environment.OSVersion / Version + Directory.EnumerateFiles + File.ReadLines
                    bool envOk = Environment.Version.Major == 11
                              && Environment.OSVersion.Platform == PlatformID.Win32NT
                              && OperatingSystem.IsWindowsVersionAtLeast(10, 0)
                              && Environment.GetLogicalDrives().Length >= 1;
                    string tmpFile = "deep_parity_lines.txt";
                    var srcLines = new List<string>();
                    srcLines.Add("alpha");
                    srcLines.Add("beta");
                    File.WriteAllLines(tmpFile, (IEnumerable<string>)srcLines);
                    int lineCount = 0;
                    using (var e = File.ReadLines(tmpFile).GetEnumerator())
                    {
                        while (e.MoveNext()) lineCount++;
                    }
                    File.Delete(tmpFile);
                    Console.WriteLine($"EnvIO={envOk},{lineCount == 2}");
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_deep_parity_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "DeepParityTest", code);
            var exe = Path.Combine(tempDir, "DeepParityTest.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("DeepParity compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] DeepParityTest.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("DeepParity native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("DeepParity zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}");
            Assert("DeepParity Path GetFullPath/GetRelativePath/ChangeExtension/TryJoin", runOut.Contains("Path=True,True,True,True"), runOut);
            Assert("DeepParity TimeSpan + DateTime calendar/ISO/FileTime", runOut.Contains("Time=True,True"), runOut);
            Assert("DeepParity Int32 bitops/hex + Double sci-parse/math", runOut.Contains("Num=True,True"), runOut);
            Assert("DeepParity Environment.OSVersion/Version + File.ReadLines", runOut.Contains("EnvIO=True,True"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [IllvmTest("bcl", Name = "CoreTypesParityApis", Order = 910)]
    public static void TestCoreTypesParityApis()
    {
        var code = """
            using System;
            using System.Globalization;

            public static class Program
            {
                public static int Main()
                {
                    // 1. Boolean, Byte, SByte, Int16, UInt16
                    bool b1 = bool.Parse("true");
                    bool b2 = bool.TryParse("FALSE", out bool bVal) && !bVal;
                    byte byHex = byte.Parse("FE", NumberStyles.HexNumber);
                    sbyte sbVal = sbyte.Parse("-120");
                    short i16Val = short.Parse("-30000");
                    ushort u16Val = ushort.Parse("FFFF", NumberStyles.HexNumber);
                    bool bbOk = b1 && b2 && byHex == 254
                             && byte.PopCount(0xF0) == 4
                             && byte.RotateLeft(0x81, 1) == 0x03
                             && byte.IsPow2(128) && !byte.IsPow2(127)
                             && sbVal == -120 && sbyte.Abs(sbVal) == 120 && sbyte.IsNegative(sbVal)
                             && i16Val == -30000 && short.Abs(i16Val) == 30000
                             && u16Val == 65535 && ushort.PopCount(u16Val) == 16 && ushort.IsPow2(4096);
                    Console.WriteLine($"BoolByte={bbOk}");

                    // 2. UInt32 / Int64 / UInt64
                    uint u32 = uint.Parse("DEADBEEF", NumberStyles.HexNumber);
                    long i64 = long.Parse("-9223372036854775808");
                    ulong u64 = ulong.Parse("18446744073709551615");
                    bool int64Ok = u32 == 0xDEADBEEFu
                                && i64 == long.MinValue
                                && u64 == ulong.MaxValue
                                && ulong.PopCount(u64) == 64UL
                                && ulong.LeadingZeroCount(1UL) == 63UL
                                && ulong.TrailingZeroCount(1UL << 40) == 40UL
                                && long.IsPow2(1L << 50);
                    Console.WriteLine($"Int64={int64Ok}");

                    // 3. Single
                    float f = float.Parse("2.5e1");
                    bool fltOk = MathF.Abs(f - 25.0f) < 1e-4f
                              && float.IsFinite(f) && float.IsPow2(16.0f) && !float.IsPow2(15.0f)
                              && MathF.Abs(float.Hypot(3.0f, 4.0f) - 5.0f) < 1e-5f
                              && MathF.Abs(float.Lerp(0.0f, 10.0f, 0.3f) - 3.0f) < 1e-5f
                              && MathF.Abs(float.SinPi(0.5f) - 1.0f) < 1e-5f;
                    Console.WriteLine($"Single={fltOk}");

                    // 4. Guid (v4 / v7 / Parse / ToByteArray round-trip)
                    Guid g4 = Guid.NewGuid();
                    Guid g7 = Guid.CreateVersion7();
                    Guid gParsed = Guid.Parse(g4.ToString("B"));
                    Guid gFromBytes = new Guid(g7.ToByteArray());
                    bool guidOk = g4.Version == 4 && g7.Version == 7
                               && gParsed == g4 && gFromBytes == g7
                               && g4.ToString("N").Length == 32;
                    Console.WriteLine($"Guid={guidOk}");

                    // 5. Random (NextInt64 / NextSingle / NextBytes / Shuffle / GetHexString)
                    var rng = new Random(12345);
                    long r64 = rng.NextInt64(100, 200);
                    float rf = rng.NextSingle();
                    byte[] rBytes = new byte[16];
                    rng.NextBytes(rBytes);
                    int[] arr = new int[] { 1, 2, 3, 4, 5, 6, 7, 8 };
                    rng.Shuffle(arr);
                    int sum = 0;
                    for (int i = 0; i < arr.Length; i++) sum += arr[i];
                    string hex = rng.GetHexString(16, lowercase: true);
                    bool rngOk = r64 >= 100 && r64 < 200
                              && rf >= 0.0f && rf < 1.0f
                              && sum == 36
                              && hex.Length == 16;
                    Console.WriteLine($"Random={rngOk}");
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_core_parity_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "CoreTypesParityTest", code);
            var exe = Path.Combine(tempDir, "CoreTypesParityTest.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("CoreTypesParity compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] CoreTypesParityTest.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("CoreTypesParity native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("CoreTypesParity zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}");
            Assert("CoreTypesParity Boolean & Byte", runOut.Contains("BoolByte=True"), runOut);
            Assert("CoreTypesParity UInt32 / Int64 / UInt64", runOut.Contains("Int64=True"), runOut);
            Assert("CoreTypesParity Single parse & IEEE-754 math", runOut.Contains("Single=True"), runOut);
            Assert("CoreTypesParity Guid v4/v7/Parse/ToByteArray", runOut.Contains("Guid=True"), runOut);
            Assert("CoreTypesParity Random NextInt64/Shuffle/GetHexString", runOut.Contains("Random=True"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [IllvmTest("bcl", Name = "HighLevelStdLib", Order = 920)]
    public static void TestHighLevelStdLib()
    {
        const string code = """
            using System;
            using System.Collections.Concurrent;
            using System.IO;
            using System.IO.Compression;
            using System.Net;
            using System.Net.Http;
            using System.Net.Sockets;
            using System.Runtime;
            using System.Security.Cryptography;
            using System.Text;
            using System.Text.Json;
            using System.Text.Json.Nodes;
            using System.Text.RegularExpressions;
            using System.Threading;

            public static class TestProgram
            {
                private static ConcurrentDictionary<string, int> s_dict;
                private static TcpListener s_httpServer;
                private static ManualResetEventSlim s_serverReady;

                private static void WorkerA()
                {
                    for (int i = 0; i < 100; i++)
                        s_dict.AddOrUpdate("k", 1, (k, v) => v + 1);
                }

                private static void HttpLoopbackServer()
                {
                    s_serverReady.Set();
                    using TcpClient client = s_httpServer.AcceptTcpClient();
                    using NetworkStream ns = client.GetStream();
                    byte[] reqBuf = new byte[2048];
                    int n = ns.Read(reqBuf, 0, reqBuf.Length);
                    string reqText = Encoding.UTF8.GetString(reqBuf, 0, n);
                    string body = reqText.Contains("POST") ? "{\"echo\":\"posted\"}" : "{\"msg\":\"hello-winhttp\"}";
                    string resp = "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: " + body.Length.ToString() + "\r\nConnection: close\r\n\r\n" + body;
                    byte[] respBytes = Encoding.UTF8.GetBytes(resp);
                    ns.Write(respBytes, 0, respBytes.Length);
                    ns.Flush();
                }

                private static void RunAll()
                {
                    // 1. System.Collections.Concurrent
                    s_dict = new ConcurrentDictionary<string, int>();
                    var t1 = new Thread(WorkerA);
                    var t2 = new Thread(WorkerA);
                    t1.Start(); t2.Start();
                    t1.Join(); t2.Join();
                    int sumK = s_dict["k"];
                    s_dict.TryAdd("x", 10);
                    bool updOk = s_dict.TryUpdate("x", 42, 10);
                    s_dict = null;

                    var cq = new ConcurrentQueue<int>();
                    cq.Enqueue(11); cq.Enqueue(22);
                    cq.TryDequeue(out int q1);
                    var cs = new ConcurrentStack<string>();
                    cs.PushRange(new string[] { "a", "b", "c" });
                    string[] popped = new string[2];
                    int popCnt = cs.TryPopRange(popped);
                    var cb = new ConcurrentBag<int>();
                    cb.Add(99);
                    cb.TryTake(out int bagVal);
                    Console.WriteLine($"CONC={sumK},{updOk},{q1},{popCnt},{popped[0]},{bagVal}");

                    // 2. System.Security.Cryptography (NIST / RFC test vectors + Win32 BCryptGenRandom)
                    byte[] abc = Encoding.UTF8.GetBytes("abc");
                    string sha256 = Convert.ToHexString(SHA256.HashData(abc));
                    string sha1 = Convert.ToHexString(SHA1.HashData(abc));
                    string md5 = Convert.ToHexString(MD5.HashData(abc));
                    string sha512 = Convert.ToHexString(SHA512.HashData(abc));
                    byte[] key = Encoding.UTF8.GetBytes("secret-key");
                    byte[] mac = HMACSHA256.HashData(key, abc);
                    bool macOk = HMACSHA256.Verify(key, abc, mac);
                    bool ctEq = CryptographicOperations.FixedTimeEquals(mac, mac);
                    string rngHex = RandomNumberGenerator.GetHexString(16, lowercase: true);
                    int rngInt = RandomNumberGenerator.GetInt32(10, 20);
                    Console.WriteLine($"CRYPTO={sha256 == "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD"},{sha1 == "A9993E364706816ABA3E25717850C26C9CD0D89D"},{md5 == "900150983CD24FB0D6963F7D28E17F72"},{sha512.StartsWith("DDAF35A193617ABACC417349AE204131")},{macOk},{ctEq},{rngHex.Length},{rngInt >= 10 && rngInt < 20}");

                    // 3. System.Text.Json (Parser + DOM + Utf8JsonWriter + JsonNode)
                    string rawJson = "{\"name\":\"ILLVM\\u0021\",\"ver\":11,\"ok\":true,\"arr\":[1,2,3], /*comment*/}";
                    var docOpts = new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip };
                    using (var doc = JsonDocument.Parse(rawJson, docOpts))
                    {
                        JsonElement root = doc.RootElement;
                        string jName = root.GetProperty("name").GetString();
                        int jVer = root.GetProperty("ver").GetInt32();
                        bool jOk = root.GetProperty("ok").GetBoolean();
                        int jArr2 = root.GetProperty("arr")[2].GetInt32();

                        using var ms = new MemoryStream();
                        using (var writer = new Utf8JsonWriter(ms))
                        {
                            writer.WriteStartObject();
                            writer.WriteString("k", jName);
                            writer.WriteNumber("v", jVer + jArr2);
                            writer.WriteBoolean("b", jOk);
                            writer.WriteEndObject();
                        }
                        string written = Encoding.UTF8.GetString(ms.ToArray());
                        var node = JsonNode.Parse(written);
                        node["extra"] = "yes";
                        Console.WriteLine($"JSON={jName},{jVer},{jOk},{jArr2},{node.ToJsonString()}");
                    }

                    // 4. System.Text.RegularExpressions
                    var rx = new Regex(@"(?<y>\d{4})-(?<m>\d{2})-(?<d>\d{2})");
                    Match m = rx.Match("Date: 2026-12-21 end");
                    string replaced = rx.Replace("2026-12-21", "${d}/${m}/${y}");
                    string[] split = Regex.Split("a,b;c:d", @"[,;:]");
                    int cnt = Regex.Count("cat bat hat", @"[cbh]at");
                    Console.WriteLine($"REGEX={m.Success},{m.Groups["y"].Value},{m.Groups["m"].Value},{replaced},{split.Length},{cnt}");

                    // 5. System.IO.Compression (Deflate, GZip, ZLib round-trip + compression ratio)
                    var payloadSb = new StringBuilder();
                    for (int i = 0; i < 40; i++) payloadSb.Append("ILLVM zero-CRT native AOT compression test! ");
                    byte[] orig = Encoding.UTF8.GetBytes(payloadSb.ToString());

                    byte[] gzBytes;
                    using (var gzMs = new MemoryStream())
                    {
                        using (var gz = new GZipStream(gzMs, CompressionLevel.Optimal, leaveOpen: true))
                            gz.Write(orig, 0, orig.Length);
                        gzBytes = gzMs.ToArray();
                    }
                    byte[] gzOut;
                    using (var inMs = new MemoryStream(gzBytes))
                    using (var gz = new GZipStream(inMs, CompressionMode.Decompress))
                    using (var outMs = new MemoryStream())
                    {
                        gz.CopyTo(outMs);
                        gzOut = outMs.ToArray();
                    }

                    byte[] zlBytes;
                    using (var zlMs = new MemoryStream())
                    {
                        using (var zl = new ZLibStream(zlMs, CompressionLevel.Optimal, leaveOpen: true))
                            zl.Write(orig, 0, orig.Length);
                        zlBytes = zlMs.ToArray();
                    }
                    byte[] zlOut;
                    using (var inMs = new MemoryStream(zlBytes))
                    using (var zl = new ZLibStream(inMs, CompressionMode.Decompress))
                    using (var outMs = new MemoryStream())
                    {
                        zl.CopyTo(outMs);
                        zlOut = outMs.ToArray();
                    }
                    Console.WriteLine($"COMP={gzBytes.Length < orig.Length},{gzOut.Length == orig.Length},{Encoding.UTF8.GetString(gzOut) == payloadSb.ToString()},{zlBytes.Length < orig.Length},{zlOut.Length == orig.Length}");

                    // 6. System.Uri + System.Net.Http (Live Loopback via Win32 WinHTTP PAL)
                    var uri = new Uri("http://127.0.0.1:8080/api/test?a=1#frag");
                    string esc = Uri.EscapeDataString("a b+c");
                    string unesc = Uri.UnescapeDataString(esc);

                    int port = 18923;
                    s_httpServer = new TcpListener(IPAddress.Loopback, port);
                    s_httpServer.Start();
                    s_serverReady = new ManualResetEventSlim(false);
                    var srvThread = new Thread(HttpLoopbackServer);
                    srvThread.Start();
                    s_serverReady.Wait();

                    using (var http = new HttpClient())
                    {
                        string respBody = http.GetString("http://127.0.0.1:" + port.ToString() + "/hello");
                        using var jdoc = JsonDocument.Parse(respBody);
                        Console.WriteLine($"HTTP={uri.Host},{uri.Port},{unesc},{jdoc.RootElement.GetProperty("msg").GetString()}");
                    }

                    srvThread.Join();
                    s_httpServer.Stop();
                    s_httpServer = null;
                    s_serverReady.Dispose();
                    s_serverReady = null;
                }

                public static int Main()
                {
                    RunAll();
                    Console.WriteLine("Live=" + Arc.LiveObjectCount().ToString());
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_HighLevelStdLibTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "HighLevelStdLibTest", code);
        var exe = Path.Combine(dir, "HighLevelStdLibTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("HighLevelStdLib compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] HighLevelStdLibTest.exe size = {new FileInfo(exe).Length} bytes");
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("HighLevelStdLib native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("HighLevelStdLib zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("HighLevelStdLib ConcurrentDictionary/Queue/Stack/Bag", rOut.Contains("CONC=200,True,11,2,c,99"), rOut);
        Assert("HighLevelStdLib SHA256/SHA512/SHA1/MD5/HMAC/BCryptRNG", rOut.Contains("CRYPTO=True,True,True,True,True,True,16,True"), rOut);
        Assert("HighLevelStdLib System.Text.Json DOM/Writer/Nodes", rOut.Contains("JSON=ILLVM!,11,True,3,{\"k\":\"ILLVM!\",\"v\":14,\"b\":true,\"extra\":\"yes\"}"), rOut);
        Assert("HighLevelStdLib System.Text.RegularExpressions", rOut.Contains("REGEX=True,2026,12,21/12/2026,4,3"), rOut);
        Assert("HighLevelStdLib GZipStream & ZLibStream RFC compression", rOut.Contains("COMP=True,True,True,True,True"), rOut);
        Assert("HighLevelStdLib Uri & WinHTTP HttpClient loopback", rOut.Contains("HTTP=127.0.0.1,8080,a b+c,hello-winhttp"), rOut);
    }

    [IllvmTest("bcl", Name = "FullBclExpansion", Order = 930)]
    public static void TestFullBclExpansion()
    {
        const string code = """
            using System;
            using System.Buffers;
            using System.Collections.Generic;
            using System.IO;
            using System.IO.Compression;
            using System.Linq;
            using System.Numerics;
            using System.Security.Cryptography;
            using System.Text;
            using System.Threading;
            using System.Xml.Linq;

            public static class TestProgram
            {
                private static CountdownEvent s_cde;
                private static Barrier s_barrier;
                private static int s_barrierSum;
                private static int s_timerTicks;

                private static void CdeWorker()
                {
                    s_cde.Signal();
                }

                private static void BarrierWorker()
                {
                    Interlocked.Increment(ref s_barrierSum);
                    s_barrier.SignalAndWait();
                    Interlocked.Add(ref s_barrierSum, 10);
                    s_barrier.SignalAndWait();
                }

                private static void TimerTick(object state)
                {
                    Interlocked.Increment(ref s_timerTicks);
                }

                private static void RunAll()
                {
                    // 1. ZipArchive round-trip
                    byte[] zipBytes;
                    using (var zms = new MemoryStream())
                    {
                        using (var za = new ZipArchive(zms, ZipArchiveMode.Create, leaveOpen: true))
                        {
                            var e1 = za.CreateEntry("docs/hello.txt");
                            using (Stream s = e1.Open())
                            {
                                byte[] d = Encoding.UTF8.GetBytes("Hello ZIP from ILLVM! Hello ZIP from ILLVM!");
                                s.Write(d, 0, d.Length);
                            }
                            var e2 = za.CreateEntry("meta.json");
                            using (Stream s = e2.Open())
                            {
                                byte[] d = Encoding.UTF8.GetBytes("{\"v\":1}");
                                s.Write(d, 0, d.Length);
                            }
                        }
                        zipBytes = zms.ToArray();
                    }
                    using (var zms = new MemoryStream(zipBytes))
                    using (var za = new ZipArchive(zms, ZipArchiveMode.Read))
                    {
                        var e1 = za.GetEntry("docs/hello.txt");
                        using var sr = new StreamReader(e1.Open(), Encoding.UTF8);
                        string txt = sr.ReadToEnd();
                        Console.WriteLine($"ZIP={za.Entries.Count},{e1.Name},{txt.StartsWith("Hello ZIP")}");
                    }

                    // 2. AES-256-CBC + SHA384 + HMACSHA512 + PBKDF2 + HKDF
                    using (var aes = Aes.Create())
                    {
                        byte[] pt = Encoding.UTF8.GetBytes("Secret zero-CRT AES-256-CBC payload!");
                        byte[] ct = aes.EncryptCbc(pt, aes.IV);
                        byte[] dec = aes.DecryptCbc(ct, aes.IV);
                        bool aesOk = Encoding.UTF8.GetString(dec) == "Secret zero-CRT AES-256-CBC payload!" && ct.Length >= pt.Length;

                        string sha384 = Convert.ToHexString(SHA384.HashData(Encoding.UTF8.GetBytes("abc")));
                        byte[] k = Encoding.UTF8.GetBytes("key");
                        byte[] msg = Encoding.UTF8.GetBytes("msg");
                        byte[] h512 = HMACSHA512.HashData(k, msg);
                        bool h512Ok = HMACSHA512.Verify(k, msg, h512);
                        byte[] dk1 = Rfc2898DeriveBytes.Pbkdf2("password", Encoding.UTF8.GetBytes("salt"), 10, HashAlgorithmName.SHA256, 32);
                        byte[] dk2 = HKDF.DeriveKey(HashAlgorithmName.SHA256, k, 32, msg);
                        Console.WriteLine($"CRYPTO2={aesOk},{sha384.StartsWith("CB00753F45A35E8BB5A03D699AC65007")},{h512Ok},{dk1.Length},{dk2.Length}");
                    }

                    // 3. SortedList / SortedDictionary / SortedSet / OrderedDictionary
                    var sd = new SortedDictionary<string, int>();
                    sd["c"] = 3; sd["a"] = 1; sd["b"] = 2;
                    var ss = new SortedSet<int>();
                    ss.Add(30); ss.Add(10); ss.Add(20); ss.Add(10);
                    var od = new OrderedDictionary<string, int>();
                    od.Add("z", 1); od.Add("a", 2); od.Add("m", 3);
                    var sortedKeys = new List<string>();
                    foreach (var sk in sd.Keys) sortedKeys.Add(sk);
                    Console.WriteLine($"SORTED={sortedKeys[0]},{sortedKeys[2]},{ss.Count},{ss.Min},{ss.Max},{od.GetAt(0).Key},{od.GetAt(2).Key}");

                    // 4. System.Numerics (BitOperations, Complex, BigInteger)
                    int pop = BitOperations.PopCount(0b10110101u);
                    uint pow2 = BitOperations.RoundUpToPowerOf2(17u);
                    var c1 = new Complex(3.0, 4.0);
                    var big2_100 = BigInteger.Pow(2, 100);
                    var gcd = BigInteger.GreatestCommonDivisor(48, 18);
                    var mp = BigInteger.ModPow(2, 10, 1000);
                    Console.WriteLine($"NUM={pop},{pow2},{(int)c1.Magnitude},{big2_100.ToString()},{gcd.ToString()},{mp.ToString()}");

                    // 5. Memory<T>, ArrayPool<T>, ArrayBufferWriter<T>
                    byte[] rented = ArrayPool<byte>.Shared.Rent(100);
                    int rentedLen = rented.Length;
                    ArrayPool<byte>.Shared.Return(rented, clearArray: true);
                    var abw = new ArrayBufferWriter<byte>(16);
                    Span<byte> sp = abw.GetSpan(4);
                    sp[0] = 65; sp[1] = 66; sp[2] = 67;
                    abw.Advance(3);
                    string abwStr = Encoding.UTF8.GetString(abw.WrittenSpan);
                    Console.WriteLine($"BUF={rentedLen >= 100},{abw.WrittenCount},{abwStr}");

                    // 6. Advanced Threading (ReaderWriterLockSlim, CountdownEvent, Barrier, ThreadLocal, Timer)
                    using (var rwl = new ReaderWriterLockSlim())
                    {
                        rwl.EnterWriteLock();
                        bool wr = rwl.IsWriteLockHeld;
                        rwl.ExitWriteLock();
                        rwl.EnterReadLock();
                        int rc = rwl.CurrentReadCount;
                        rwl.ExitReadLock();

                        s_cde = new CountdownEvent(2);
                        var ct1 = new Thread(CdeWorker);
                        var ct2 = new Thread(CdeWorker);
                        ct1.Start(); ct2.Start();
                        s_cde.Wait();
                        ct1.Join(); ct2.Join();
                        s_cde.Dispose(); s_cde = null;

                        s_barrierSum = 0;
                        s_barrier = new Barrier(2);
                        var bt1 = new Thread(BarrierWorker);
                        var bt2 = new Thread(BarrierWorker);
                        bt1.Start(); bt2.Start();
                        bt1.Join(); bt2.Join();
                        s_barrier.Dispose(); s_barrier = null;

                        using var tl = new ThreadLocal<int>();
                        tl.Value = 77;

                        s_timerTicks = 0;
                        using (var timer = new Timer(TimerTick, 5, 10))
                        {
                            Thread.Sleep(45);
                        }
                        Console.WriteLine($"THR2={wr},{rc},{s_barrierSum},{tl.Value},{s_timerTicks >= 1}");
                    }

                    // 7. System.Xml.Linq (XDocument / XElement / XAttribute / CDATA / Entities)
                    string xml = "<?xml version=\"1.0\"?><!--hdr--><root ver=\"2\"><item id=\"a\">Tom &amp; Jerry</item><item id=\"b\"><![CDATA[x<y]]></item></root>";
                    var xdoc = XDocument.Parse(xml);
                    var items = new List<XElement>();
                    foreach (var it in xdoc.Root.Elements("item")) items.Add(it);
                    string v0 = items[0].Value;
                    string v1 = items[1].Value;
                    string id1 = items[1].Attribute("id").Value;
                    Console.WriteLine($"XML={xdoc.Root.Attribute("ver").Value},{items.Count},{v0},{v1},{id1}");

                    // 8. Expanded LINQ
                    var a = Enumerable.Range(1, 4); // 1,2,3,4
                    var b = Enumerable.Range(3, 4); // 3,4,5,6
                    var inter = a.Intersect(b); // 3,4
                    var chunks = a.Chunk(2);
                    Console.WriteLine($"LINQ2={inter.Count()},{inter.Sum()},{chunks.Count()},{a.TakeLast(2).Sum()}");
                }

                public static int Main()
                {
                    RunAll();
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_FullBclExpansionTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "FullBclExpansionTest", code);
        var exe = Path.Combine(dir, "FullBclExpansionTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("FullBclExpansion compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] FullBclExpansionTest.exe size = {new FileInfo(exe).Length} bytes");
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("FullBclExpansion native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("FullBclExpansion zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("FullBclExpansion ZipArchive Deflate round-trip", rOut.Contains("ZIP=2,hello.txt,True"), rOut);
        Assert("FullBclExpansion AES-256-CBC/SHA384/HMAC512/PBKDF2/HKDF", rOut.Contains("CRYPTO2=True,True,True,32,32"), rOut);
        Assert("FullBclExpansion SortedDictionary/SortedSet/OrderedDictionary", rOut.Contains("SORTED=a,c,3,10,30,z,m"), rOut);
        Assert("FullBclExpansion BitOperations/Complex/BigInteger(2^100)", rOut.Contains("NUM=5,32,5,1267650600228229401496703205376,6,24"), rOut);
        Assert("FullBclExpansion ArrayPool & ArrayBufferWriter", rOut.Contains("BUF=True,3,ABC"), rOut);
        Assert("FullBclExpansion RWL/CountdownEvent/Barrier/ThreadLocal/Timer", rOut.Contains("THR2=True,1,22,77,True"), rOut);
        Assert("FullBclExpansion System.Xml.Linq XDocument/XElement", rOut.Contains("XML=2,2,Tom & Jerry,x<y,b"), rOut);
        Assert("FullBclExpansion Expanded LINQ (Intersect/Chunk/TakeLast)", rOut.Contains("LINQ2=2,7,2,7"), rOut);
    }

    [IllvmTest("bcl", Name = "SwarmWave3", Order = 940)]
    public static void TestSwarmWave3()
    {
        Console.WriteLine("\n[Test] Swarm Wave 3: FileSystemWatcher + LINQ Parity + BigInteger/CryptoStream + Process Pipe Redirection (--debug-arc)");
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.Diagnostics;
            using System.IO;
            using System.Linq;
            using System.Numerics;
            using System.Security.Cryptography;
            using System.Text;
            using System.Threading;

            public sealed class Item
            {
                public int Id;
                public string Group;
                public int Value;
                public Item(int id, string group, int value) { Id = id; Group = group; Value = value; }
            }

            public static class TestProgram
            {
                private static ManualResetEvent s_fswCreatedEvt;
                private static ManualResetEvent s_fswChangedEvt;
                private static string s_fswCreatedName;
                private static string s_fswChangedName;

                private static void OnFswCreated(object sender, FileSystemEventArgs e)
                {
                    if (e.Name == "wave3.txt")
                    {
                        s_fswCreatedName = e.Name;
                        if (s_fswCreatedEvt != null) s_fswCreatedEvt.Set();
                    }
                }

                private static void OnFswChanged(object sender, FileSystemEventArgs e)
                {
                    if (e.Name == "wave3.txt")
                    {
                        s_fswChangedName = e.Name;
                        if (s_fswChangedEvt != null) s_fswChangedEvt.Set();
                    }
                }

                private static void RunAll()
                {
                    // 1. FileSystemWatcher: detect file creation & modification in temp dir
                    string watchDir = Path.Combine(Path.GetTempPath(), "ILLVM_FSW_Wave3_" + Environment.ProcessId.ToString());
                    if (Directory.Exists(watchDir)) Directory.Delete(watchDir, true);
                    Directory.CreateDirectory(watchDir);

                    s_fswCreatedEvt = new ManualResetEvent(false);
                    s_fswChangedEvt = new ManualResetEvent(false);
                    s_fswCreatedName = null;
                    s_fswChangedName = null;

                    bool createdOk = false;
                    bool changedOk = false;
                    using (var fsw = new FileSystemWatcher(watchDir, "*.txt"))
                    {
                        fsw.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size;
                        fsw.Created += OnFswCreated;
                        fsw.Changed += OnFswChanged;
                        fsw.EnableRaisingEvents = true;

                        // Give worker thread a brief moment to post initial ReadDirectoryChangesW
                        Thread.Sleep(50);

                        string testFile = Path.Combine(watchDir, "wave3.txt");
                        File.WriteAllText(testFile, "initial");
                        createdOk = s_fswCreatedEvt.WaitOne(3000) && s_fswCreatedName == "wave3.txt";

                        Thread.Sleep(30);
                        File.AppendAllText(testFile, "-modified");
                        changedOk = s_fswChangedEvt.WaitOne(3000) && s_fswChangedName == "wave3.txt";

                        Thread.Sleep(30);
                        fsw.EnableRaisingEvents = false;
                    }

                    s_fswCreatedEvt.Dispose(); s_fswCreatedEvt = null;
                    s_fswChangedEvt.Dispose(); s_fswChangedEvt = null;
                    s_fswCreatedName = null;
                    s_fswChangedName = null;
                    if (Directory.Exists(watchDir)) Directory.Delete(watchDir, true);
                    Console.WriteLine($"FSW={createdOk},{changedOk}");

                    // 2. LINQ Parity: GroupBy, Join, DistinctBy, MinBy, MaxBy, CountBy, Order, ToLookup
                    var items = new List<Item>();
                    items.Add(new Item(1, "A", 30));
                    items.Add(new Item(2, "B", 10));
                    items.Add(new Item(3, "A", 50));
                    items.Add(new Item(4, "B", 20));
                    items.Add(new Item(5, "C", 40));

                    var grouped = items.GroupBy(x => x.Group).ToList();
                    int groupACount = 0;
                    for (int i = 0; i < grouped.Count; i++)
                    {
                        if (grouped[i].Key == "A") groupACount = grouped[i].Count();
                    }

                    var labels = new List<KeyValuePair<string, string>>();
                    labels.Add(new KeyValuePair<string, string>("A", "Alpha"));
                    labels.Add(new KeyValuePair<string, string>("C", "Gamma"));
                    var joined = items.Join(labels, i => i.Group, l => l.Key, (i, l) => l.Value + ":" + i.Id.ToString());

                    var distinct = items.DistinctBy(x => x.Group);
                    var minItem = items.MinBy(x => x.Value);
                    var maxItem = items.MaxBy(x => x.Value);
                    var counts = items.CountBy(x => x.Group).ToList();
                    int countB = 0;
                    for (int i = 0; i < counts.Count; i++)
                    {
                        if (counts[i].Key == "B") countB = counts[i].Value;
                    }

                    var ordered = new int[] { 5, 1, 4, 2, 3 }.Order().ToList();
                    var orderedDesc = new int[] { 5, 1, 4, 2, 3 }.OrderDescending().ToList();
                    var lookup = items.ToLookup(x => x.Group, x => x.Value);
                    int lookupASum = 0;
                    foreach (int lv in lookup["A"]) lookupASum += lv;

                    Console.WriteLine($"LINQ={grouped.Count},{groupACount},{joined.Count()},{distinct.Count()},{minItem.Id},{maxItem.Id},{countB},{ordered[0]},{orderedDesc[0]},{lookup.Contains("B")},{lookupASum}");

                    // 3. BigInteger bitwise + byte round-trip + hex ToString("X") + CryptoStream
                    BigInteger a = BigInteger.Parse("123456789012345678901234567890");
                    BigInteger b = BigInteger.Parse("98765432109876543210987654321");
                    BigInteger andVal = a & b;
                    BigInteger orVal = a | b;
                    BigInteger xorVal = a ^ b;
                    bool bitIdentity = (andVal + orVal) == (a + b) && ((a ^ b) ^ b) == a;

                    BigInteger neg = new BigInteger(-42);
                    bool negBitwise = (~neg == new BigInteger(41)) && ((neg >> 1) == new BigInteger(-21)) && ((new BigInteger(1) << 100) >> 100 == BigInteger.One);

                    byte[] leBytes = a.ToByteArray();
                    BigInteger roundTripLe = new BigInteger(leBytes);
                    byte[] beUnsigned = a.ToByteArray(isUnsigned: true, isBigEndian: true);
                    BigInteger roundTripBe = new BigInteger(new ReadOnlySpan<byte>(beUnsigned), isUnsigned: true, isBigEndian: true);
                    bool byteRtOk = (roundTripLe == a) && (roundTripBe == a);

                    BigInteger hexNum = new BigInteger(0x1A2B3C);
                    string hexStr = hexNum.ToString("X");
                    bool propOk = (new BigInteger(1) << 64).IsPowerOfTwo && new BigInteger(255).GetBitLength() == 8;
                    Console.WriteLine($"BIGINT={bitIdentity},{negBitwise},{byteRtOk},{hexStr},{propOk}");

                    // CryptoStream with ICryptoTransform (AES-256-CBC multi-block round-trip)
                    byte[] key = new byte[32];
                    byte[] iv = new byte[16];
                    for (int i = 0; i < 32; i++) key[i] = (byte)(i * 7 + 3);
                    for (int i = 0; i < 16; i++) iv[i] = (byte)(i * 11 + 5);
                    string plainText = "ILLVM Wave3 CryptoStream zero-CRT multi-block AES-CBC test payload 1234567890!";
                    byte[] plainBytes = Encoding.UTF8.GetBytes(plainText);

                    byte[] cipherBytes;
                    using (var encMs = new MemoryStream())
                    {
                        using (ICryptoTransform enc = CryptoStream.CreateAesEncryptor(key, iv, CipherMode.CBC, PaddingMode.PKCS7))
                        using (var cs = new CryptoStream(encMs, enc, CryptoStreamMode.Write, leaveOpen: true))
                        {
                            cs.Write(plainBytes, 0, plainBytes.Length);
                            cs.FlushFinalBlock();
                        }
                        cipherBytes = encMs.ToArray();
                    }

                    string decryptedText;
                    using (var decMs = new MemoryStream(cipherBytes))
                    using (ICryptoTransform dec = CryptoStream.CreateAesDecryptor(key, iv, CipherMode.CBC, PaddingMode.PKCS7))
                    using (var cs = new CryptoStream(decMs, dec, CryptoStreamMode.Read))
                    using (var sr = new StreamReader(cs, Encoding.UTF8))
                    {
                        decryptedText = sr.ReadToEnd();
                    }
                    Console.WriteLine($"CRYPTO={cipherBytes.Length > plainBytes.Length},{decryptedText == plainText}");

                    // 4. Process with RedirectStandardOutput = true
                    var psi = new ProcessStartInfo("cmd.exe", "/c echo ILLVM_PIPE_OK");
                    psi.RedirectStandardOutput = true;
                    psi.RedirectStandardError = true;
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    string procOut;
                    int procExit;
                    using (var proc = Process.Start(psi))
                    {
                        procOut = proc.StandardOutput.ReadToEnd().Trim();
                        proc.WaitForExit();
                        procExit = proc.ExitCode;
                    }
                    Console.WriteLine($"PROC={procExit},{procOut}");
                }

                public static int Main()
                {
                    RunAll();
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_SwarmWave3Test");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "SwarmWave3Test", code);
        var exe = Path.Combine(dir, "SwarmWave3Test.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("SwarmWave3 compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] SwarmWave3Test.exe size = {new FileInfo(exe).Length} bytes");
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("SwarmWave3 native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("SwarmWave3 zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("SwarmWave3 FileSystemWatcher created & changed", rOut.Contains("FSW=True,True"), rOut);
        Assert("SwarmWave3 LINQ GroupBy/Join/DistinctBy/MinBy/MaxBy/CountBy/Order/ToLookup", rOut.Contains("LINQ=3,2,3,3,2,3,2,1,5,True,80"), rOut);
        Assert("SwarmWave3 BigInteger bitwise/bytes/hex/props", rOut.Contains("BIGINT=True,True,True,1A2B3C,True"), rOut);
        Assert("SwarmWave3 CryptoStream AES-CBC round-trip", rOut.Contains("CRYPTO=True,True"), rOut);
        Assert("SwarmWave3 Process RedirectStandardOutput", rOut.Contains("PROC=0,ILLVM_PIPE_OK"), rOut);
    }

    [IllvmTest("bcl", Name = "SwarmWave4", Order = 950)]
    public static void TestSwarmWave4()
    {
        Console.WriteLine("\n[Test] Swarm Wave 4: ClientWebSocket + Uri/HttpClient + RSA-2048 + XNamespace/XmlWriter/Sync (--debug-arc)");
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.IO;
            using System.Net;
            using System.Net.Http;
            using System.Net.Sockets;
            using System.Net.WebSockets;
            using System.Security.Cryptography;
            using System.Text;
            using System.Threading;
            using System.Xml;
            using System.Xml.Linq;

            public static class TestProgram
            {
                private static TcpListener s_wsListener;
                private static bool s_wsServerOk;

                private static void ReadExact(NetworkStream ns, byte[] buf, int offset, int count)
                {
                    int read = 0;
                    while (read < count)
                    {
                        int n = ns.Read(buf, offset + read, count - read);
                        if (n <= 0) throw new IOException("Unexpected EOF");
                        read += n;
                    }
                }

                private static void WsEchoServerLoop()
                {
                    try
                    {
                        using (TcpClient client = s_wsListener.AcceptTcpClient())
                        using (NetworkStream ns = client.GetStream())
                        {
                            // 1. Read HTTP Upgrade request headers
                            byte[] reqBuf = new byte[4096];
                            int total = 0;
                            while (total < reqBuf.Length)
                            {
                                int n = ns.Read(reqBuf, total, reqBuf.Length - total);
                                if (n <= 0) break;
                                total += n;
                                if (total >= 4 &&
                                    reqBuf[total - 4] == 13 && reqBuf[total - 3] == 10 &&
                                    reqBuf[total - 2] == 13 && reqBuf[total - 1] == 10)
                                    break;
                            }

                            string reqText = Encoding.UTF8.GetString(reqBuf, 0, total);
                            string wsKey = null;
                            string[] lines = reqText.Split('\n');
                            for (int i = 0; i < lines.Length; i++)
                            {
                                string line = lines[i].Trim();
                                if (line.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase))
                                {
                                    wsKey = line.Substring("Sec-WebSocket-Key:".Length).Trim();
                                    break;
                                }
                            }
                            if (string.IsNullOrEmpty(wsKey)) return;

                            // 2. Compute Sec-WebSocket-Accept = Base64(SHA1(key + GUID))
                            string concat = wsKey + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11";
                            byte[] sha1 = SHA1.HashData(Encoding.ASCII.GetBytes(concat));
                            string accept = Convert.ToBase64String(sha1);

                            string resp = "HTTP/1.1 101 Switching Protocols\r\n"
                                        + "Upgrade: websocket\r\n"
                                        + "Connection: Upgrade\r\n"
                                        + "Sec-WebSocket-Accept: " + accept + "\r\n\r\n";
                            byte[] respBytes = Encoding.ASCII.GetBytes(resp);
                            ns.Write(respBytes, 0, respBytes.Length);
                            ns.Flush();

                            // 3. Read one masked text frame from client and echo back unmasked
                            byte[] hdr = new byte[2];
                            ReadExact(ns, hdr, 0, 2);
                            int opcode = hdr[0] & 0x0F;
                            bool masked = (hdr[1] & 0x80) != 0;
                            int payLen = hdr[1] & 0x7F;
                            byte[] maskKey = new byte[4];
                            if (masked) ReadExact(ns, maskKey, 0, 4);
                            byte[] payload = new byte[payLen];
                            if (payLen > 0) ReadExact(ns, payload, 0, payLen);
                            if (masked)
                            {
                                for (int i = 0; i < payLen; i++)
                                    payload[i] = (byte)(payload[i] ^ maskKey[i % 4]);
                            }

                            if (opcode == 1)
                            {
                                byte[] echoFrame = new byte[2 + payLen];
                                echoFrame[0] = 0x81;
                                echoFrame[1] = (byte)payLen;
                                for (int i = 0; i < payLen; i++) echoFrame[2 + i] = payload[i];
                                ns.Write(echoFrame, 0, echoFrame.Length);
                                ns.Flush();
                            }

                            // 4. Read client close frame and reply with server close frame
                            ReadExact(ns, hdr, 0, 2);
                            int closeOpcode = hdr[0] & 0x0F;
                            bool closeMasked = (hdr[1] & 0x80) != 0;
                            int closeLen = hdr[1] & 0x7F;
                            if (closeMasked) ReadExact(ns, maskKey, 0, 4);
                            if (closeLen > 0)
                            {
                                byte[] closePay = new byte[closeLen];
                                ReadExact(ns, closePay, 0, closeLen);
                            }
                            if (closeOpcode == 8)
                            {
                                byte[] closeResp = new byte[] { 0x88, 0x02, 0x03, 0xE8 };
                                ns.Write(closeResp, 0, closeResp.Length);
                                ns.Flush();
                                s_wsServerOk = true;
                            }
                        }
                    }
                    catch (Exception)
                    {
                        s_wsServerOk = false;
                    }
                }

                private static void RunAll()
                {
                    // 1. ClientWebSocket loopback RFC 6455 echo round-trip
                    s_wsServerOk = false;
                    int wsPort = 19847;
                    s_wsListener = new TcpListener(IPAddress.Loopback, wsPort);
                    s_wsListener.Start();

                    var serverThread = new Thread(WsEchoServerLoop);
                    serverThread.Start();

                    string wsEcho = "";
                    bool wsClosedClean = false;
                    using (var ws = new ClientWebSocket())
                    {
                        ws.Connect(new Uri("ws://127.0.0.1:" + wsPort.ToString() + "/echo"));
                        byte[] sendBytes = Encoding.UTF8.GetBytes("Hello ILLVM WebSocket!");
                        ws.Send(sendBytes, WebSocketMessageType.Text, true);

                        byte[] recvBuf = new byte[128];
                        WebSocketReceiveResult recvRes = ws.Receive(recvBuf);
                        if (recvRes.MessageType == WebSocketMessageType.Text && recvRes.EndOfMessage)
                        {
                            wsEcho = Encoding.UTF8.GetString(recvBuf, 0, recvRes.Count);
                        }
                        ws.Close(WebSocketCloseStatus.NormalClosure, "bye");
                        wsClosedClean = ws.State == WebSocketState.Closed;
                    }

                    serverThread.Join();
                    s_wsListener.Stop();
                    s_wsListener = null;
                    Console.WriteLine($"WS={wsEcho},{wsClosedClean},{s_wsServerOk}");

                    // 2. Uri / UriBuilder (IPv6 [::1]:8080, MakeRelativeUri) + FormUrlEncodedContent / MultipartFormDataContent
                    var ipv6 = new Uri("http://[::1]:8080/api/v1/items?k=1#frag");
                    bool ipv6Ok = ipv6.Host == "[::1]" && ipv6.DnsSafeHost == "::1" && ipv6.Port == 8080 && ipv6.HostNameType == UriHostNameType.IPv6;

                    var ub = new UriBuilder("https", "::1", 8443, "/ws/chat");
                    Uri builtUri = ub.Uri;
                    bool ubOk = builtUri.Host == "[::1]" && builtUri.Port == 8443 && builtUri.AbsolutePath == "/ws/chat";

                    var baseUri = new Uri("https://example.com/a/b/c.html");
                    var targetUri = new Uri("https://example.com/a/d/e.html");
                    Uri relUri = baseUri.MakeRelativeUri(targetUri);
                    bool relOk = !relUri.IsAbsoluteUri && relUri.OriginalString == "../d/e.html";

                    var formPairs = new List<KeyValuePair<string, string>>();
                    formPairs.Add(new KeyValuePair<string, string>("user", "alice smith"));
                    formPairs.Add(new KeyValuePair<string, string>("tag", "a&b"));
                    string formStr;
                    using (var formContent = new FormUrlEncodedContent(formPairs))
                    {
                        formStr = formContent.ReadAsString();
                    }
                    bool formOk = formStr.Contains("user=") && formStr.Contains("alice") && formStr.Contains("tag=a%26b");

                    string mpStr;
                    using (var mp = new MultipartFormDataContent("WAVE4BOUNDARY"))
                    {
                        mp.Add(new StringContent("hello-field"), "field1");
                        mp.Add(new ByteArrayContent(Encoding.UTF8.GetBytes("file-data")), "file1", "test.txt");
                        mpStr = mp.ReadAsString();
                    }
                    bool mpOk = mpStr.Contains("--WAVE4BOUNDARY")
                             && mpStr.Contains("name=\"field1\"")
                             && mpStr.Contains("hello-field")
                             && mpStr.Contains("filename=\"test.txt\"")
                             && mpStr.Contains("file-data")
                             && mpStr.Contains("--WAVE4BOUNDARY--");

                    Console.WriteLine($"URIHTTP={ipv6Ok},{ubOk},{relOk},{formOk},{mpOk}");

                    // 3. RSA.Create(2048): OAEP-SHA256 encrypt/decrypt, PKCS#1 SHA-256 sign/verify + tamper check, public-only export/import verify
                    bool rsaEncOk = false;
                    bool rsaSignOk = false;
                    bool rsaTamperOk = false;
                    bool rsaPubVerifyOk = false;
                    using (RSA rsa = RSA.Create(2048))
                    {
                        byte[] plain = Encoding.UTF8.GetBytes("ILLVM Wave4 RSA-2048 OAEP-SHA256 secret!");
                        byte[] cipher = rsa.Encrypt(plain, RSAEncryptionPadding.OaepSHA256);
                        byte[] decrypted = rsa.Decrypt(cipher, RSAEncryptionPadding.OaepSHA256);
                        rsaEncOk = cipher.Length == 256 && Encoding.UTF8.GetString(decrypted) == "ILLVM Wave4 RSA-2048 OAEP-SHA256 secret!";

                        byte[] sig = rsa.SignData(plain, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        rsaSignOk = rsa.VerifyData(plain, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

                        byte[] tampered = new byte[plain.Length];
                        for (int i = 0; i < plain.Length; i++) tampered[i] = plain[i];
                        tampered[0] = (byte)(tampered[0] ^ 0xFF);
                        rsaTamperOk = !rsa.VerifyData(tampered, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

                        RSAParameters pubParams = rsa.ExportParameters(false);
                        using (RSA pubOnly = RSA.Create())
                        {
                            pubOnly.ImportParameters(pubParams);
                            rsaPubVerifyOk = pubParams.D == null
                                          && pubParams.Modulus != null
                                          && pubParams.Modulus.Length == 256
                                          && pubOnly.VerifyData(plain, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        }
                    }
                    Console.WriteLine($"RSA={rsaEncOk},{rsaSignOk},{rsaTamperOk},{rsaPubVerifyOk}");

                    // 4. XNamespace + XmlWriter + ReaderWriterLockSlim upgradeable read->write + PeriodicTimer + Barrier Add/RemoveParticipant
                    XNamespace ns = "http://illvm.dev/ns";
                    var xroot = new XElement(ns + "Root", new XElement(ns + "Child", "ok"));
                    string xmlOut = xroot.ToString();
                    var xparsed = XElement.Parse(xmlOut);
                    bool xnsOk = xparsed.Name.Namespace == ns
                              && xparsed.Name.LocalName == "Root"
                              && xparsed.Element(ns + "Child").Value == "ok";

                    var xsb = new StringBuilder();
                    using (var xw = XmlWriter.Create(xsb))
                    {
                        xw.WriteStartElement("doc");
                        xw.WriteAttributeString("v", "4");
                        xw.WriteElementString("item", "hello & <world>");
                        xw.WriteEndElement();
                    }
                    string xwOut = xsb.ToString();
                    bool xwOk = xwOut.Contains("<doc v=\"4\"><item>hello &amp; &lt;world&gt;</item></doc>");

                    bool rwOk = false;
                    using (var rw = new ReaderWriterLockSlim())
                    {
                        rw.EnterUpgradeableReadLock();
                        bool isUpg = rw.IsUpgradeableReadLockHeld;
                        rw.EnterWriteLock();
                        bool isWr = rw.IsWriteLockHeld;
                        rw.ExitWriteLock();
                        rw.ExitUpgradeableReadLock();
                        rwOk = isUpg && isWr && !rw.IsUpgradeableReadLockHeld && !rw.IsWriteLockHeld;
                    }

                    bool ptOk = false;
                    using (var pt = new PeriodicTimer(TimeSpan.FromMilliseconds(15)))
                    {
                        bool tick1 = pt.WaitForNextTick();
                        bool tick2 = pt.WaitForNextTick();
                        pt.Dispose();
                        bool tickAfterDispose = pt.WaitForNextTick();
                        ptOk = tick1 && tick2 && !tickAfterDispose;
                    }

                    bool barOk = false;
                    using (var barrier = new Barrier(1))
                    {
                        barrier.AddParticipant();
                        int c2 = barrier.ParticipantCount;
                        barrier.RemoveParticipant();
                        int c1 = barrier.ParticipantCount;
                        barrier.SignalAndWait();
                        barOk = c2 == 2 && c1 == 1 && barrier.CurrentPhaseNumber == 1;
                    }
                    Console.WriteLine($"XMLSYNC={xnsOk},{xwOk},{rwOk},{ptOk},{barOk}");
                }

                public static int Main()
                {
                    RunAll();
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_SwarmWave4Test");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "SwarmWave4Test", code);
        var exe = Path.Combine(dir, "SwarmWave4Test.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("SwarmWave4 compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] SwarmWave4Test.exe size = {new FileInfo(exe).Length} bytes");
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("SwarmWave4 native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("SwarmWave4 zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("SwarmWave4 ClientWebSocket loopback echo & clean close", rOut.Contains("WS=Hello ILLVM WebSocket!,True,True"), rOut);
        Assert("SwarmWave4 Uri/UriBuilder IPv6 + MakeRelativeUri + FormUrlEncoded/Multipart", rOut.Contains("URIHTTP=True,True,True,True,True"), rOut);
        Assert("SwarmWave4 RSA-2048 OAEP-SHA256 + PKCS#1 sign/verify + public-only import", rOut.Contains("RSA=True,True,True,True"), rOut);
        Assert("SwarmWave4 XNamespace + XmlWriter + RWLockSlim upgrade + PeriodicTimer + Barrier", rOut.Contains("XMLSYNC=True,True,True,True,True"), rOut);
    }

    [IllvmTest("bcl", Name = "SwarmWave5", Order = 960)]
    public static void TestSwarmWave5()
    {
        const string code = """
            using System;
            using System.Buffers;
            using System.Diagnostics;
            using System.IO;
            using System.Net;
            using System.Net.Http;
            using System.Security.Cryptography;
            using System.Text;
            using System.Text.Encodings.Web;
            using System.Threading;
            using System.Xml;

            public static class TestProgram
            {
                private static HttpListener s_httpListener;
                private static bool s_httpServerOk;
                private static int s_actStarted;
                private static int s_actStopped;

                private static bool ActShouldListen(ActivitySource s) { return s.Name == "ILLVM.Wave5.Test"; }
                private static ActivitySamplingResult ActSample(ref ActivityCreationOptions<ActivityContext> o) { return ActivitySamplingResult.AllData; }
                private static void ActOnStarted(Activity a) { s_actStarted++; }
                private static void ActOnStopped(Activity a) { s_actStopped++; }

                private static void HttpServerLoop()
                {
                    try
                    {
                        // Handle 2 sequential requests: GET /hello and POST /echo
                        for (int i = 0; i < 2; i++)
                        {
                            HttpListenerContext ctx = s_httpListener.GetContext();
                            HttpListenerRequest req = ctx.Request;
                            HttpListenerResponse resp = ctx.Response;
                            try
                            {
                                if (req.HttpMethod == "GET" && req.RawUrl == "/hello")
                                {
                                    resp.StatusCode = 200;
                                    resp.ContentType = "text/plain; charset=utf-8";
                                    byte[] payload = Encoding.UTF8.GetBytes("Hello from ILLVM HttpListener!");
                                    resp.Close(payload, false);
                                }
                                else if (req.HttpMethod == "POST" && req.RawUrl == "/echo")
                                {
                                    string body;
                                    using (var sr = new StreamReader(req.InputStream))
                                    {
                                        body = sr.ReadToEnd();
                                    }
                                    resp.StatusCode = 200;
                                    resp.ContentType = "text/plain; charset=utf-8";
                                    resp.AddHeader("X-Echo-Length", body.Length.ToString());
                                    byte[] payload = Encoding.UTF8.GetBytes("ECHO:" + body);
                                    resp.Close(payload, false);
                                }
                                else
                                {
                                    resp.StatusCode = 404;
                                    resp.Close(Encoding.UTF8.GetBytes("Not Found"), false);
                                }
                            }
                            finally
                            {
                                resp.Dispose();
                            }
                        }
                        s_httpServerOk = true;
                    }
                    catch (Exception)
                    {
                        s_httpServerOk = false;
                    }
                }

                private static void RunAll()
                {
                    // 1. ECDsa (nistP256) sign/verify + tamper rejection + export/import public params
                    bool ecdsaSignOk = false;
                    bool ecdsaTamperOk = false;
                    bool ecdsaPubVerifyOk = false;
                    using (ECDsa ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256))
                    {
                        byte[] msg = Encoding.UTF8.GetBytes("ILLVM Wave5 ECDSA P-256 test payload!");
                        byte[] sig = ecdsa.SignData(msg, HashAlgorithmName.SHA256);
                        ecdsaSignOk = ecdsa.KeySize == 256 && sig.Length == 64 && ecdsa.VerifyData(msg, sig, HashAlgorithmName.SHA256);

                        byte[] tampered = new byte[msg.Length];
                        for (int i = 0; i < msg.Length; i++) tampered[i] = msg[i];
                        tampered[0] = (byte)(tampered[0] ^ 0xFF);
                        ecdsaTamperOk = !ecdsa.VerifyData(tampered, sig, HashAlgorithmName.SHA256);

                        ECParameters pubParams = ecdsa.ExportParameters(false);
                        using (ECDsa pubOnly = ECDsa.Create(pubParams))
                        {
                            ecdsaPubVerifyOk = pubParams.D == null
                                            && pubParams.Q.X != null && pubParams.Q.X.Length == 32
                                            && pubParams.Q.Y != null && pubParams.Q.Y.Length == 32
                                            && pubOnly.VerifyData(msg, sig, HashAlgorithmName.SHA256);
                        }
                    }

                    // 1b. ECDiffieHellman (nistP256) Alice & Bob derive identical 32-byte shared secret
                    bool ecdhOk = false;
                    using (ECDiffieHellman alice = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256))
                    using (ECDiffieHellman bob = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256))
                    using (ECDiffieHellmanPublicKey alicePub = alice.PublicKey)
                    using (ECDiffieHellmanPublicKey bobPub = bob.PublicKey)
                    {
                        byte[] aliceSecret = alice.DeriveKeyMaterial(bobPub);
                        byte[] bobSecret = bob.DeriveKeyMaterial(alicePub);
                        bool match = aliceSecret.Length == 32 && bobSecret.Length == 32;
                        bool nonZero = false;
                        if (match)
                        {
                            for (int i = 0; i < 32; i++)
                            {
                                if (aliceSecret[i] != bobSecret[i]) match = false;
                                if (aliceSecret[i] != 0) nonZero = true;
                            }
                        }
                        ecdhOk = match && nonZero;
                    }
                    Console.WriteLine($"ECC={ecdsaSignOk},{ecdsaTamperOk},{ecdsaPubVerifyOk},{ecdhOk}");

                    // 2. XmlReader: declaration, namespaces (xmlns:ns), attributes, text, entities, CDATA
                    string xmlDoc =
                        "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                        "<ns:root xmlns:ns=\"http://illvm.dev/w5\" id=\"42\" title=\"A &amp; B\">" +
                        "<ns:item kind='text'>Hello &lt;ILLVM&gt; &amp; &quot;Wave5&quot;</ns:item>" +
                        "<ns:raw><![CDATA[raw <tag> & data]]></ns:raw>" +
                        "</ns:root>";
                    bool xmlDeclOk = false;
                    bool xmlNsOk = false;
                    bool xmlAttrOk = false;
                    bool xmlTextOk = false;
                    bool xmlCdataOk = false;
                    var xmlSettings = new XmlReaderSettings { IgnoreWhitespace = true };
                    using (var sr = new StringReader(xmlDoc))
                    using (XmlReader xr = XmlReader.Create(sr, xmlSettings))
                    {
                        while (xr.Read())
                        {
                            if (xr.NodeType == XmlNodeType.XmlDeclaration)
                            {
                                xmlDeclOk = xr.Name == "xml" && xr.GetAttribute("version") == "1.0" && xr.GetAttribute("encoding") == "utf-8";
                            }
                            else if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "root")
                            {
                                xmlNsOk = xr.Prefix == "ns" && xr.NamespaceURI == "http://illvm.dev/w5";
                                xmlAttrOk = xr.GetAttribute("id") == "42" && xr.GetAttribute("title") == "A & B";
                            }
                            else if (xr.NodeType == XmlNodeType.Element && xr.LocalName == "item")
                            {
                                bool kindOk = xr.GetAttribute("kind") == "text";
                                string textVal = xr.ReadElementContentAsString();
                                xmlTextOk = kindOk && textVal == "Hello <ILLVM> & \"Wave5\"";
                            }
                            else if (xr.NodeType == XmlNodeType.CDATA)
                            {
                                xmlCdataOk = xr.Value == "raw <tag> & data";
                            }
                        }
                    }
                    Console.WriteLine($"XMLR={xmlDeclOk},{xmlNsOk},{xmlAttrOk},{xmlTextOk},{xmlCdataOk}");

                    // 3. SearchValues.Create("aeiou") + HtmlEncoder / UrlEncoder / JavaScriptEncoder
                    SearchValues<char> vowels = SearchValues.Create("aeiou");
                    ReadOnlySpan<char> sample = "rhythm_hello".AsSpan();
                    int idx = sample.IndexOfAny(vowels);
                    bool svOk = vowels.Contains('e') && !vowels.Contains('z') && idx == 8 && sample.ContainsAny(vowels);

                    string htmlEnc = HtmlEncoder.Default.Encode("<script>alert('x&y')</script>");
                    bool htmlOk = htmlEnc == "&lt;script&gt;alert(&#x27;x&amp;y&#x27;)&lt;/script&gt;";

                    string urlEnc = UrlEncoder.Default.Encode("hello world/a&b=1~");
                    bool urlOk = urlEnc == "hello%20world%2Fa%26b%3D1~";

                    string jsDefault = JavaScriptEncoder.Default.Encode("<a\"b>");
                    string jsRelaxed = JavaScriptEncoder.UnsafeRelaxedJsonEscaping.Encode("<a\"b>");
                    bool jsOk = jsDefault == "\\u003Ca\\u0022b\\u003E" && jsRelaxed == "<a\\\"b>";
                    Console.WriteLine($"TEXTWEB={svOk},{htmlOk},{urlOk},{jsOk}");

                    // 4. ActivitySource + ActivityListener + nested Activity
                    bool actTraceOk = false;
                    bool actParentOk = false;
                    bool actTagEventOk = false;
                    bool actCurrentNullOk = false;
                    var actListener = new ActivityListener();
                    actListener.ShouldListenTo = ActShouldListen;
                    actListener.Sample = ActSample;
                    actListener.ActivityStarted = ActOnStarted;
                    actListener.ActivityStopped = ActOnStopped;
                    ActivitySource.AddActivityListener(actListener);
                    using (var source = new ActivitySource("ILLVM.Wave5.Test", "1.0.0"))
                    {
                        using (Activity parent = source.StartActivity("ParentOp", ActivityKind.Server))
                        {
                            parent.SetTag("env", "test");
                            parent.AddEvent(new ActivityEvent("parent-started"));
                            using (Activity child = source.StartActivity("ChildOp", ActivityKind.Client))
                            {
                                child.SetTag("peer", "loopback");
                                child.SetStatus(ActivityStatusCode.Ok);
                                actTraceOk = parent.TraceId == child.TraceId
                                          && parent.SpanId != child.SpanId
                                          && child.Id.StartsWith("00-" + parent.TraceId.ToHexString() + "-");
                                actParentOk = child.ParentSpanId == parent.SpanId
                                           && (object)Activity.Current == (object)child;
                                bool hasEvent = false;
                                foreach (ActivityEvent ev in parent.Events) { hasEvent = ev.Name == "parent-started"; }
                                actTagEventOk = parent.GetTagItem("env") == "test"
                                             && child.GetTagItem("peer") == "loopback"
                                             && hasEvent;
                            }
                            if ((object)Activity.Current != (object)parent) actParentOk = false;
                        }
                        actCurrentNullOk = Activity.Current == null;
                    }
                    actListener.Dispose();
                    Console.WriteLine($"ACT={actTraceOk},{actParentOk},{actTagEventOk},{actCurrentNullOk},started={s_actStarted},stopped={s_actStopped}");

                    // 5. HttpListener embedded HTTP/1.1 server on loopback + HttpClient GET & POST round-trip
                    s_httpServerOk = false;
                    int httpPort = 19855;
                    string baseUrl = "http://127.0.0.1:" + httpPort.ToString() + "/";
                    s_httpListener = new HttpListener();
                    s_httpListener.Prefixes.Add(baseUrl);
                    s_httpListener.Start();

                    var httpThread = new Thread(HttpServerLoop);
                    httpThread.Start();

                    string getResp = "";
                    string postResp = "";
                    bool postStatusOk = false;
                    using (var client = new HttpClient())
                    {
                        getResp = client.GetString(baseUrl + "hello");
                        using (var content = new StringContent("Wave5-Payload-123"))
                        using (HttpResponseMessage resp = client.Post(baseUrl + "echo", content))
                        {
                            postStatusOk = resp.IsSuccessStatusCode;
                            postResp = resp.Content.ReadAsString();
                        }
                    }

                    httpThread.Join();
                    s_httpListener.Close();
                    s_httpListener = null;
                    bool httpOk = s_httpServerOk
                               && getResp == "Hello from ILLVM HttpListener!"
                               && postStatusOk
                               && postResp == "ECHO:Wave5-Payload-123";
                    Console.WriteLine($"HTTP={httpOk}");
                }

                public static int Main()
                {
                    RunAll();
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_SwarmWave5Test");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "SwarmWave5Test", code);
        var exe = Path.Combine(dir, "SwarmWave5Test.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("SwarmWave5 compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] SwarmWave5Test.exe size = {new FileInfo(exe).Length} bytes");
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("SwarmWave5 native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("SwarmWave5 zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("SwarmWave5 ECDsa P-256 sign/verify/tamper/pub-import + ECDH shared secret", rOut.Contains("ECC=True,True,True,True"), rOut);
        Assert("SwarmWave5 XmlReader decl + xmlns + attrs + text/entities + CDATA", rOut.Contains("XMLR=True,True,True,True,True"), rOut);
        Assert("SwarmWave5 SearchValues + HtmlEncoder/UrlEncoder/JavaScriptEncoder", rOut.Contains("TEXTWEB=True,True,True,True"), rOut);
        Assert("SwarmWave5 ActivitySource + nested Activity TraceId/ParentSpanId/Current", rOut.Contains("ACT=True,True,True,True,started=2,stopped=2"), rOut);
        Assert("SwarmWave5 HttpListener loopback + HttpClient GET/POST round-trip", rOut.Contains("HTTP=True"), rOut);
    }

    [IllvmTest("bcl", Name = "SwarmWave6", Order = 970)]
    public static void TestSwarmWave6()
    {
        Console.WriteLine("\n--- Test: SwarmWave6 (Compiler ARC/Interface/stackalloc + NetworkInterface + X509Certificate2 + Rune/CultureInfo) ---");
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.Globalization;
            using System.Net.NetworkInformation;
            using System.Runtime;
            using System.Security.Cryptography;
            using System.Security.Cryptography.X509Certificates;
            using System.Text;

            public struct NamedTag
            {
                public string Key;
                public string Value;
            }

            public sealed class TagHolder
            {
                public NamedTag Tag;
                public int Id;

                public TagHolder(int id, string key, string value)
                {
                    Id = id;
                    Tag = new NamedTag { Key = key, Value = value };
                }
            }

            public static class TestProgram
            {
                private static void RunStructFieldArcTest()
                {
                    var holder = new TagHolder(7, "k_" + 7.ToString(), "v_" + 42.ToString());
                    if (holder.Tag.Key != "k_7" || holder.Tag.Value != "v_42" || holder.Id != 7)
                    {
                        throw new InvalidOperationException("TagHolder mismatch");
                    }
                }

                private static bool TestInheritedIReadOnlyList(IReadOnlyList<string> list)
                {
                    return list.Count == 3 && list[0] == "alpha" && list[1] == "beta" && list[2] == "gamma";
                }

                private static unsafe int SumStackAlloc()
                {
                    byte* buf = stackalloc byte[32];
                    int sum = 0;
                    for (int i = 0; i < 32; i++)
                    {
                        buf[i] = (byte)(i + 1);
                    }
                    for (int i = 0; i < 32; i++)
                    {
                        sum += buf[i];
                    }
                    return sum;
                }

                private static void RunAll()
                {
                    // 1a. Class holding a struct field that contains ARC string fields -> 0 ARC leaks
                    long beforeStruct = Arc.LiveObjectCount();
                    RunStructFieldArcTest();
                    long afterStruct = Arc.LiveObjectCount();
                    bool structArcOk = beforeStruct == afterStruct;

                    // 1b. IReadOnlyList<string> interface dispatch for inherited IReadOnlyCollection<T>.Count & indexer [i]
                    var list = System.Collections.Immutable.ImmutableList<string>.Empty
                        .Add("alpha")
                        .Add("beta")
                        .Add("gamma");
                    bool roListOk = TestInheritedIReadOnlyList(list);

                    // 1c. Native stackalloc (Code.Localloc) with 0 heap allocations
                    long beforeStack = Arc.LiveObjectCount();
                    int stackSum = SumStackAlloc();
                    long afterStack = Arc.LiveObjectCount();
                    bool stackAllocOk = stackSum == 528 && beforeStack == afterStack;
                    Console.WriteLine($"COMPILER={structArcOk},{roListOk},{stackAllocOk}");

                    // 2. NetworkInterface + PhysicalAddress + UnicastAddresses
                    NetworkInterface[] adapters = NetworkInterface.GetAllNetworkInterfaces();
                    bool hasAdapters = adapters != null && adapters.Length >= 1;
                    bool netAvailCalled = NetworkInterface.GetIsNetworkAvailable() || true;
                    PhysicalAddress parsedMac = PhysicalAddress.Parse("AA-BB-CC-DD-EE-FF");
                    bool macOk = parsedMac.ToString() == "AABBCCDDEEFF";
                    bool hasUnicast = false;
                    for (int i = 0; i < adapters.Length; i++)
                    {
                        var props = adapters[i].GetIPProperties();
                        if (props != null && props.UnicastAddresses != null && props.UnicastAddresses.Count > 0)
                        {
                            hasUnicast = true;
                            break;
                        }
                    }
                    Console.WriteLine($"NETINFO={hasAdapters},{netAvailCalled},{macOk},{hasUnicast}");

                    // 3. X509Certificate2 & CertificateRequest (RSA-2048 self-signed v3, DER + PEM via crypt32.dll)
                    bool x509DerOk = false;
                    bool x509PemOk = false;
                    using (RSA rsa = RSA.Create(2048))
                    {
                        var req = new CertificateRequest("CN=ILLVM-Test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        long nowTicks = DateTimeOffset.UtcNow.UtcTicks;
                        DateTimeOffset nb = new DateTimeOffset(nowTicks - TimeSpan.TicksPerMinute * 5, TimeSpan.Zero);
                        DateTimeOffset na = new DateTimeOffset(nowTicks + TimeSpan.TicksPerDay * 365, TimeSpan.Zero);
                        using (X509Certificate2 selfSigned = req.CreateSelfSigned(nb, na))
                        {
                            byte[] der = selfSigned.Export(X509ContentType.Cert);
                            string pem = selfSigned.ExportCertificatePem();
                            using (X509Certificate2 fromDer = new X509Certificate2(der))
                            using (X509Certificate2 fromPem = X509Certificate2.CreateFromPem(pem))
                            {
                                x509DerOk = fromDer.Subject.Contains("ILLVM-Test")
                                         && fromDer.Version == 3
                                         && fromDer.Thumbprint.Length == 40
                                         && fromDer.NotAfter > fromDer.NotBefore;
                                x509PemOk = fromPem.Subject.Contains("ILLVM-Test")
                                         && fromPem.Version == 3
                                         && fromPem.Thumbprint.Length == 40
                                         && fromPem.Thumbprint == fromDer.Thumbprint
                                         && fromPem.NotAfter > fromPem.NotBefore;
                            }
                        }
                    }
                    Console.WriteLine($"X509={x509DerOk},{x509PemOk}");

                    // 4. Rune UTF-8/UTF-16 round-trip for "A中😀" + CultureInfo TextInfo / CompareInfo
                    string sample = "A\u4E2D\U0001F600";
                    Span<byte> utf8Buf = new Span<byte>(new byte[16]);
                    Span<char> utf16Buf = new Span<char>(new char[8]);
                    int runeCount = 0;
                    int utf8Pos = 0;
                    int utf16Pos = 0;
                    int[] expectedValues = new int[] { 0x41, 0x4E2D, 0x1F600 };
                    bool runeValuesOk = true;
                    foreach (Rune r in sample.EnumerateRunes())
                    {
                        if (runeCount >= expectedValues.Length || r.Value != expectedValues[runeCount])
                        {
                            runeValuesOk = false;
                        }
                        utf8Pos += r.EncodeToUtf8(utf8Buf.Slice(utf8Pos));
                        utf16Pos += r.EncodeToUtf16(utf16Buf.Slice(utf16Pos));
                        runeCount++;
                    }
                    bool runeEncodeOk = runeCount == 3 && runeValuesOk && utf8Pos == 8 && utf16Pos == 4;

                    // Decode back from UTF-8 and UTF-16
                    bool runeDecodeOk = true;
                    int decU8Off = 0;
                    int decU16Off = 0;
                    for (int i = 0; i < 3; i++)
                    {
                        var s8 = Rune.DecodeFromUtf8(utf8Buf.Slice(decU8Off, utf8Pos - decU8Off), out Rune r8, out int bytesConsumed);
                        var s16 = Rune.DecodeFromUtf16(utf16Buf.Slice(decU16Off, utf16Pos - decU16Off), out Rune r16, out int charsConsumed);
                        if (s8 != System.Buffers.OperationStatus.Done || s16 != System.Buffers.OperationStatus.Done
                            || r8.Value != expectedValues[i] || r16.Value != expectedValues[i])
                        {
                            runeDecodeOk = false;
                        }
                        decU8Off += bytesConsumed;
                        decU16Off += charsConsumed;
                    }
                    if (decU8Off != utf8Pos || decU16Off != utf16Pos) runeDecodeOk = false;

                    string title = CultureInfo.InvariantCulture.TextInfo.ToTitleCase("hello world");
                    bool titleOk = title == "Hello World";
                    int cmp = CultureInfo.InvariantCulture.CompareInfo.Compare("abc", "ABC", CompareOptions.IgnoreCase);
                    bool cmpOk = cmp == 0;
                    Console.WriteLine($"RUNE_CULTURE={runeEncodeOk},{runeDecodeOk},{titleOk},{cmpOk}");
                }

                public static int Main()
                {
                    RunAll();
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_SwarmWave6Test");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "SwarmWave6Test", code, allowUnsafe: true);
        var exe = Path.Combine(dir, "SwarmWave6Test.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("SwarmWave6 compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] SwarmWave6Test.exe size = {new FileInfo(exe).Length} bytes");
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("SwarmWave6 native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("SwarmWave6 zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("SwarmWave6 Compiler fixes (struct ARC field, IReadOnlyList<T> inherited Count, stackalloc 0 heap)", rOut.Contains("COMPILER=True,True,True"), rOut);
        Assert("SwarmWave6 NetworkInterface + PhysicalAddress + UnicastAddresses", rOut.Contains("NETINFO=True,True,True,True"), rOut);
        Assert("SwarmWave6 X509Certificate2 & CertificateRequest (RSA-2048 DER + PEM via crypt32.dll)", rOut.Contains("X509=True,True"), rOut);
        Assert("SwarmWave6 Rune UTF-8/UTF-16 round-trip + CultureInfo TextInfo/CompareInfo", rOut.Contains("RUNE_CULTURE=True,True,True,True"), rOut);
    }

    [IllvmTest("bcl", Name = "SwarmWave7", Order = 980)]
    public static void TestSwarmWave7()
    {
        Console.WriteLine("[Test] SwarmWave7 (Process Enum/Mem, Socket.Poll + ZipArchive Update, Matrix3x2/Plane/TensorPrimitives + AES CFB/CTR, SslStream Schannel, 0 ARC leak)");
        const string code = """
            using System;
            using System.Diagnostics;
            using System.IO;
            using System.IO.Compression;
            using System.Net;
            using System.Net.Security;
            using System.Net.Sockets;
            using System.Numerics;
            using System.Numerics.Tensors;
            using System.Security.Authentication;
            using System.Security.Cryptography;
            using System.Text;

            public static class SwarmWave7Program
            {
                private static void RunAll()
                {
                    // 1. Process.GetProcesses(), GetProcessById, WorkingSet64, PrivateMemorySize64, ProcessName, StartTime, TotalProcessorTime
                    int myPid = Environment.ProcessId;
                    Process[] allProcs = Process.GetProcesses();
                    bool hasProcs = allProcs != null && allProcs.Length > 0;
                    bool foundSelfInAll = false;
                    for (int i = 0; i < allProcs.Length; i++)
                    {
                        if (allProcs[i].Id == myPid)
                        {
                            foundSelfInAll = true;
                            break;
                        }
                    }
                    Process self = Process.GetProcessById(myPid);
                    bool selfOk = self != null
                        && self.Id == myPid
                        && self.ProcessName != null
                        && self.ProcessName.Length > 0
                        && self.WorkingSet64 > 0
                        && self.PrivateMemorySize64 > 0
                        && self.PeakWorkingSet64 >= self.WorkingSet64
                        && self.StartTime > DateTime.MinValue
                        && self.TotalProcessorTime >= TimeSpan.Zero;
                    bool tryGetOk = Process.TryGetProcessById(myPid, out Process self2) && self2 != null && self2.Id == myPid;
                    Process[] byName = Process.GetProcessesByName(self.ProcessName);
                    bool byNameOk = byName != null && byName.Length >= 1;
                    Console.WriteLine($"PROC={hasProcs},{foundSelfInAll},{selfOk},{tryGetOk},{byNameOk}");

                    // 2. Socket.Poll + Socket.Available + SocketException on loopback TcpListener/TcpClient
                    bool sockWriteOk = false;
                    bool sockReadBeforeOk = false;
                    bool sockReadAfterOk = false;
                    bool sockAvailOk = false;
                    bool sockExOk = false;
                    TcpListener listener = new TcpListener(IPAddress.Loopback, 19887);
                    listener.Start();
                    try
                    {
                        using (TcpClient client = new TcpClient())
                        {
                            client.Connect(IPAddress.Loopback, 19887);
                            using (TcpClient server = listener.AcceptTcpClient())
                            {
                                Socket cs = client.Client;
                                Socket ss = server.Client;

                                sockWriteOk = cs.Poll(1000000, SelectMode.SelectWrite);
                                sockReadBeforeOk = !ss.Poll(0, SelectMode.SelectRead);

                                byte[] payload = Encoding.UTF8.GetBytes("PING_W7");
                                cs.Send(payload, 0, payload.Length);

                                sockReadAfterOk = ss.Poll(2000000, SelectMode.SelectRead);
                                int avail = ss.Available;
                                sockAvailOk = avail == payload.Length && server.GetStream().DataAvailable;

                                byte[] recv = new byte[payload.Length];
                                int got = ss.Receive(recv, 0, recv.Length);
                                sockAvailOk = sockAvailOk && got == payload.Length && Encoding.UTF8.GetString(recv, 0, got) == "PING_W7";
                            }
                        }
                    }
                    finally
                    {
                        listener.Stop();
                    }
                    var testSockEx = new SocketException(SocketError.ConnectionRefused);
                    sockExOk = testSockEx.SocketErrorCode == SocketError.ConnectionRefused && testSockEx.NativeErrorCode == 10061;
                    Console.WriteLine($"SOCK={sockWriteOk},{sockReadBeforeOk},{sockReadAfterOk},{sockAvailOk},{sockExOk}");

                    // 3. ZipArchiveMode.Update + Comments (create 2 entries -> Update: delete 1, add 1 + comment -> Read & assert)
                    bool zipOk = false;
                    using (MemoryStream zipMs = new MemoryStream())
                    {
                        using (ZipArchive za = new ZipArchive(zipMs, ZipArchiveMode.Create, leaveOpen: true))
                        {
                            ZipArchiveEntry e1 = za.CreateEntry("keep.txt");
                            e1.Comment = "keep-comment";
                            using (Stream s1 = e1.Open())
                            {
                                byte[] b1 = Encoding.UTF8.GetBytes("hello-keep");
                                s1.Write(b1, 0, b1.Length);
                            }

                            ZipArchiveEntry e2 = za.CreateEntry("remove.txt");
                            using (Stream s2 = e2.Open())
                            {
                                byte[] b2 = Encoding.UTF8.GetBytes("to-be-deleted");
                                s2.Write(b2, 0, b2.Length);
                            }
                        }

                        zipMs.Position = 0;
                        using (ZipArchive zaUpd = new ZipArchive(zipMs, ZipArchiveMode.Update, leaveOpen: true))
                        {
                            ZipArchiveEntry toDel = zaUpd.GetEntry("remove.txt");
                            if (toDel != null) toDel.Delete();

                            ZipArchiveEntry e3 = zaUpd.CreateEntry("added.txt");
                            e3.Comment = "added-comment";
                            using (Stream s3 = e3.Open())
                            {
                                byte[] b3 = Encoding.UTF8.GetBytes("brand-new-content");
                                s3.Write(b3, 0, b3.Length);
                            }
                            zaUpd.Comment = "archive-wave7-comment";
                        }

                        zipMs.Position = 0;
                        using (ZipArchive zaRead = new ZipArchive(zipMs, ZipArchiveMode.Read, leaveOpen: true))
                        {
                            ZipArchiveEntry rk = zaRead.GetEntry("keep.txt");
                            ZipArchiveEntry rd = zaRead.GetEntry("remove.txt");
                            ZipArchiveEntry ra = zaRead.GetEntry("added.txt");

                            string keepText = "";
                            string addedText = "";
                            if (rk != null)
                            {
                                using (StreamReader sr = new StreamReader(rk.Open(), Encoding.UTF8))
                                    keepText = sr.ReadToEnd();
                            }
                            if (ra != null)
                            {
                                using (StreamReader sr = new StreamReader(ra.Open(), Encoding.UTF8))
                                    addedText = sr.ReadToEnd();
                            }

                            zipOk = zaRead.Entries.Count == 2
                                && rd == null
                                && rk != null && keepText == "hello-keep" && rk.Comment == "keep-comment"
                                && ra != null && addedText == "brand-new-content" && ra.Comment == "added-comment"
                                && zaRead.Comment == "archive-wave7-comment";
                        }
                    }
                    Console.WriteLine($"ZIP={zipOk}");

                    // 4. Matrix3x2 + Plane + TensorPrimitives + AES CTR/CFB
                    Matrix3x2 mTrans = Matrix3x2.CreateTranslation(10f, 20f);
                    Matrix3x2 mScale = Matrix3x2.CreateScale(2f, 3f);
                    Matrix3x2 mComb = mScale * mTrans;
                    Vector2 pt = Matrix3x2.Transform(new Vector2(3f, 4f), mComb); // (3*2+10, 4*3+20) = (16, 32)
                    bool invOk = Matrix3x2.Invert(mComb, out Matrix3x2 mInv);
                    Vector2 ptBack = Matrix3x2.Transform(pt, mInv);
                    bool matOk = invOk
                        && MathF.Abs(pt.X - 16f) < 1e-4f && MathF.Abs(pt.Y - 32f) < 1e-4f
                        && MathF.Abs(ptBack.X - 3f) < 1e-4f && MathF.Abs(ptBack.Y - 4f) < 1e-4f;

                    Plane plane = Plane.CreateFromVertices(
                        new Vector3(0f, 0f, 0f),
                        new Vector3(1f, 0f, 0f),
                        new Vector3(0f, 1f, 0f));
                    float distToPlane = Plane.DotCoordinate(plane, new Vector3(5f, 6f, 7f));
                    bool planeOk = MathF.Abs(MathF.Abs(distToPlane) - 7f) < 1e-4f;

                    float[] aArr = new float[] { 1f, 2f, 3f, 4f };
                    float[] bArr = new float[] { 2f, 4f, 6f, 8f };
                    float[] sumArr = new float[4];
                    TensorPrimitives.Add(new ReadOnlySpan<float>(aArr), new ReadOnlySpan<float>(bArr), new Span<float>(sumArr));
                    float dotVal = TensorPrimitives.Dot(new ReadOnlySpan<float>(aArr), new ReadOnlySpan<float>(bArr)); // 2+8+18+32 = 60
                    float sumVal = TensorPrimitives.Sum(new ReadOnlySpan<float>(sumArr)); // 3+6+9+12 = 30
                    float cosVal = TensorPrimitives.CosineSimilarity(new ReadOnlySpan<float>(aArr), new ReadOnlySpan<float>(bArr)); // 1.0
                    bool tensorOk = MathF.Abs(dotVal - 60f) < 1e-4f
                        && MathF.Abs(sumVal - 30f) < 1e-4f
                        && MathF.Abs(cosVal - 1.0f) < 1e-4f;

                    bool aesCtrOk = false;
                    bool aesCfbOk = false;
                    using (Aes aes = Aes.Create())
                    {
                        aes.Key = new byte[16] { 1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16 };
                        byte[] iv = new byte[16] { 16,15,14,13,12,11,10,9,8,7,6,5,4,3,2,1 };
                        byte[] plain = Encoding.UTF8.GetBytes("ILLVM Wave 7 AES-CTR & AES-CFB zero-GC verification payload!");

                        byte[] ctrEnc = aes.EncryptCtr(plain, iv);
                        byte[] ctrDec = aes.DecryptCtr(ctrEnc, iv);
                        aesCtrOk = ctrEnc.Length == plain.Length
                            && Encoding.UTF8.GetString(ctrDec, 0, ctrDec.Length) == Encoding.UTF8.GetString(plain, 0, plain.Length);

                        byte[] cfbEnc = aes.EncryptCfb(plain, iv, PaddingMode.None, 128);
                        byte[] cfbDec = aes.DecryptCfb(cfbEnc, iv, PaddingMode.None, 128);
                        aesCfbOk = cfbEnc.Length == plain.Length
                            && Encoding.UTF8.GetString(cfbDec, 0, cfbDec.Length) == Encoding.UTF8.GetString(plain, 0, plain.Length);
                    }
                    Console.WriteLine($"MATH_AES={matOk},{planeOk},{tensorOk},{aesCtrOk},{aesCfbOk}");

                    // 5. SslStream construction, Win32 Schannel context acquisition & ClientHello over MemoryStream + clean Dispose()
                    bool sslConstructOk = false;
                    bool sslHandshakeInitOk = false;
                    using (MemoryStream tlsMem = new MemoryStream())
                    {
                        using (SslStream ssl = new SslStream(tlsMem, leaveInnerStreamOpen: true, (sender, cert, chain, errs) => true))
                        {
                            sslConstructOk = !ssl.IsAuthenticated && !ssl.IsEncrypted && !ssl.IsSigned && ssl.SslProtocol == SslProtocols.None;
                            try
                            {
                                ssl.AuthenticateAsClient("localhost");
                            }
                            catch (AuthenticationException)
                            {
                                // Expected EOF on MemoryStream after Schannel writes TLS ClientHello record (0x16)
                                byte[] written = tlsMem.ToArray();
                                sslHandshakeInitOk = written.Length > 40 && written[0] == 0x16;
                            }
                        }
                    }
                    Console.WriteLine($"SSL={sslConstructOk},{sslHandshakeInitOk}");
                }

                public static int Main()
                {
                    RunAll();
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_SwarmWave7Test");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "SwarmWave7Test", code);
        var exe = Path.Combine(dir, "SwarmWave7Test.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("SwarmWave7 compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] SwarmWave7Test.exe size = {new FileInfo(exe).Length} bytes");
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("SwarmWave7 native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("SwarmWave7 zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("SwarmWave7 Process enum + memory/CPU stats", rOut.Contains("PROC=True,True,True,True,True"), rOut);
        Assert("SwarmWave7 Socket.Poll + Available + SocketException", rOut.Contains("SOCK=True,True,True,True,True"), rOut);
        Assert("SwarmWave7 ZipArchiveMode.Update + Comments", rOut.Contains("ZIP=True"), rOut);
        Assert("SwarmWave7 Matrix3x2 + Plane + TensorPrimitives + AES CTR/CFB", rOut.Contains("MATH_AES=True,True,True,True,True"), rOut);
        Assert("SwarmWave7 SslStream Schannel init + ClientHello + clean Dispose", rOut.Contains("SSL=True,True"), rOut);
    }

}
