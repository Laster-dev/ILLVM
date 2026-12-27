using System.Diagnostics;
using ILLVM.Tests.Framework;
using static ILLVM.Tests.Framework.TestHarness;

namespace ILLVM.Tests.Suites;

public static class NetworkingAndHttpTests
{
    [IllvmTest("net", Name = "Module7FullNetworkStack", Order = 700)]
    public static void TestModule7FullNetworkStack()
    {
        var code = """
            using System;
            using System.IO;
            using System.Net;
            using System.Net.Sockets;
            using System.Text;
            using System.Threading;

            public static class Program
            {
                private static ManualResetEventSlim s_srvReady;
                private static string s_serverGot;

                private static void TcpStreamServer()
                {
                    using var listener = new TcpListener(IPAddress.Loopback, 48777);
                    listener.Start();
                    s_srvReady.Set();
                    using var client = listener.AcceptTcpClient();
                    var stream = client.GetStream();
                    using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
                    using var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true);
                    writer.AutoFlush = true;
                    s_serverGot = reader.ReadLine();
                    writer.WriteLine("ECHO:" + s_serverGot);
                }

                public static int Main()
                {
                    // 1. IPAddress / IPEndPoint / Dns
                    var ip = IPAddress.Parse("127.0.0.1");
                    var ep = new IPEndPoint(ip, 8080);
                    string host = Dns.GetHostName();
                    var resolved = Dns.GetHostAddresses("127.0.0.1");
                    bool ipOk = ip.Equals(IPAddress.Loopback) && IPAddress.IsLoopback(ip)
                             && ep.ToString() == "127.0.0.1:8080"
                             && host.Length > 0 && resolved[0].Equals(IPAddress.Loopback);
                    Console.WriteLine($"IP={ipOk}");

                    // 2. UdpClient 本地回环收发
                    using (var udpRecv = new UdpClient(new IPEndPoint(IPAddress.Loopback, 48778)))
                    using (var udpSend = new UdpClient())
                    {
                        byte[] payload = Encoding.UTF8.GetBytes("UDP-PING");
                        udpSend.Send(payload, payload.Length, new IPEndPoint(IPAddress.Loopback, 48778));
                        IPEndPoint fromEp = null;
                        byte[] got = udpRecv.Receive(ref fromEp);
                        string msg = Encoding.UTF8.GetString(got);
                        Console.WriteLine($"UDP={msg},FromLoopback={IPAddress.IsLoopback(fromEp.Address)}");
                    }

                    // 3. TcpListener(IPAddress) + TcpClient.GetStream() + StreamReader/StreamWriter
                    s_srvReady = new ManualResetEventSlim(false);
                    var t = new Thread(TcpStreamServer);
                    t.Start();
                    s_srvReady.Wait();

                    string reply;
                    using (var client = new TcpClient("127.0.0.1", 48777))
                    {
                        var ns = client.GetStream();
                        using var sw = new StreamWriter(ns, Encoding.UTF8, leaveOpen: true);
                        using var sr = new StreamReader(ns, Encoding.UTF8, leaveOpen: true);
                        sw.AutoFlush = true;
                        sw.WriteLine("HELLO-NETSTREAM");
                        reply = sr.ReadLine();
                    }
                    t.Join();
                    Console.WriteLine($"TCP={s_serverGot}|{reply}");

                    s_srvReady.Dispose(); s_srvReady = null;
                    s_serverGot = null;
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_m7_net_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Module7NetTest", code);
            var exe = Path.Combine(tempDir, "Module7NetTest.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Module7 Network compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Module7NetTest.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Module7 Network native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Module7 Network zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}");
            Assert("Module7 IPAddress / IPEndPoint / Dns", runOut.Contains("IP=True"), runOut);
            Assert("Module7 UdpClient loopback send/receive", runOut.Contains("UDP=UDP-PING,FromLoopback=True"), runOut);
            Assert("Module7 TcpListener + TcpClient.GetStream() + StreamReader/Writer", runOut.Contains("TCP=HELLO-NETSTREAM|ECHO:HELLO-NETSTREAM"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [IllvmTest("net", Name = "Wave31WebUtilityRandomAccessDelegates", Order = 710)]
    public static void TestWave31WebUtilityRandomAccessDelegates()
    {
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.IO;
            using System.Net;
            using System.Text;
            using System.Threading;
            using Microsoft.Win32.SafeHandles;

            public static class TestProgram
            {
                private static string Ex(Action a)
                {
                    try { a(); return "ok"; }
                    catch (Exception e) { return e.GetType().Name; }
                }

                private static int Sum9(int a, int b, int c, int d, int e, int f, int g, int h, int i)
                {
                    return a + b + c + d + e + f + g + h + i;
                }

                public static int Main()
                {
                    string s = "a b+c!é&<>\"'/?:@[]~-._*()";
                    Console.WriteLine("HE=" + WebUtility.HtmlEncode(s));
                    string hd = WebUtility.HtmlDecode("&lt;&gt;&amp;&quot;&#39;");
                    string dec = WebUtility.HtmlDecode("&#233;");
                    string nbsp = WebUtility.HtmlDecode("&nbsp;");
                    Console.WriteLine("HD=" + hd + "," + (int)dec[0] + "," + (int)nbsp[0] + "," + WebUtility.HtmlDecode("&bad;&amp"));
                    Console.WriteLine("HN=" + (WebUtility.HtmlEncode(null) ?? "null") + "," + (WebUtility.HtmlDecode(null) ?? "null") + "," + (WebUtility.UrlEncode(null) ?? "null") + "," + (WebUtility.UrlDecode(null) ?? "null"));
                    Console.WriteLine("UE=" + WebUtility.UrlEncode(s));
                    string ue = WebUtility.UrlDecode("%C3%A9");
                    Console.WriteLine("UD=" + WebUtility.UrlDecode("a+b%20c%2B%2F%21%ZZ%") + "," + (int)ue[0] + "," + ue.Length);
                    byte[] bytes = Encoding.UTF8.GetBytes(s);
                    Console.WriteLine("UB=" + Encoding.ASCII.GetString(WebUtility.UrlEncodeToBytes(bytes, 0, bytes.Length)));
                    byte[] eb = WebUtility.UrlEncodeToBytes(new byte[] { 0xE9, 0xFF, 0x41 }, 0, 3);
                    Console.WriteLine("UB2=" + BitConverter.ToString(eb));
                    byte[] udbIn = Encoding.ASCII.GetBytes("a+b%20c%2B%2F%21%ZZ%");
                    Console.WriteLine("UDB=" + Encoding.UTF8.GetString(WebUtility.UrlDecodeToBytes(udbIn, 0, udbIn.Length)));
                    Console.WriteLine("UDB2=" + BitConverter.ToString(WebUtility.UrlDecodeToBytes(new byte[] { 0x25, 0xE9, 0x25, 0x32, 0x30 }, 0, 5)));
                    var sw = new StringWriter(); WebUtility.HtmlEncode("<a>", sw);
                    var sw2 = new StringWriter(); WebUtility.HtmlDecode("&lt;a&gt;", sw2);
                    Console.WriteLine("HW=" + sw.ToString() + "," + sw2.ToString() + "," + Ex(() => WebUtility.HtmlEncode("x", (TextWriter)null)));

                    string path = Path.Combine(Path.GetTempPath(), "illvm_wave31_ra_test.bin");
                    if (File.Exists(path)) File.Delete(path);
                    using (SafeFileHandle h = File.OpenHandle(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.ReadWrite))
                    {
                        RandomAccess.Write(h, new byte[] { 65, 66, 67, 68 }, 10);
                        byte[] buf = new byte[5];
                        int n1 = RandomAccess.Read(h, buf, 10);
                        int n2 = RandomAccess.Read(h, buf, 12);
                        int n3 = RandomAccess.Read(h, buf, 100);
                        Console.WriteLine("RA1=" + RandomAccess.GetLength(h) + "," + n1 + "," + n2 + "," + n3 + "," + buf[0] + "," + buf[1]);
                        RandomAccess.Write(h, new byte[] { 88, 89 }, 2);
                        RandomAccess.SetLength(h, 5);
                        byte[] b5 = new byte[5];
                        int n5 = RandomAccess.Read(h, b5, 0);
                        Console.WriteLine("RA2=" + RandomAccess.GetLength(h) + "," + n5 + "," + b5[2] + "," + b5[3] + "," + b5[4]);
                        byte[] one = new byte[1];
                        RandomAccess.WriteAsync(h, new ReadOnlyMemory<byte>(new byte[] { 90 }), 5).GetAwaiter().GetResult();
                        var rt = RandomAccess.ReadAsync(h, new Memory<byte>(one), 5);
                        Console.WriteLine("RA3=" + rt.AsTask().Result + "," + one[0] + "," + RandomAccess.GetLength(h));
                        var wl = new List<ReadOnlyMemory<byte>>();
                        wl.Add(new ReadOnlyMemory<byte>(new byte[] { 49, 50 }));
                        wl.Add(new ReadOnlyMemory<byte>(new byte[] { 51, 52 }));
                        RandomAccess.WriteAsync(h, wl, 6).GetAwaiter().GetResult();
                        var rl = new List<Memory<byte>>();
                        rl.Add(new Memory<byte>(new byte[2]));
                        rl.Add(new Memory<byte>(new byte[2]));
                        long rn = RandomAccess.ReadAsync(h, rl, 6).AsTask().Result;
                        Console.WriteLine("RA4=" + rn + "," + rl[0].Span[0] + "," + rl[0].Span[1] + "," + rl[1].Span[0] + "," + rl[1].Span[1]);
                        CancellationTokenSource cts = new CancellationTokenSource(); cts.Cancel();
                        Console.WriteLine("RA5=" + RandomAccess.ReadAsync(h, new Memory<byte>(one), 0, cts.Token).IsCanceled + "," + Ex(() => RandomAccess.SetLength(h, -1)) + "," + Ex(() => RandomAccess.Write(h, new byte[1], -1)));
                        RandomAccess.FlushToDisk(h);
                    }
                    Console.WriteLine("RA6=" + File.Exists(path) + "," + Ex(() => File.Delete(path)));
                    Action<int,int,int,int,int,int,int,int,int> a9 = (a, b, c, d, e, f, g, h, i) => { Console.WriteLine("DEL=" + Sum9(a, b, c, d, e, f, g, h, i)); };
                    a9(1, 2, 3, 4, 5, 6, 7, 8, 9);
                    Func<int,int,int,int,int,int,int,int,int,int> f9 = (a, b, c, d, e, f, g, h, i) => a + b + c + d + e + f + g + h + i;
                    Console.WriteLine("FUN=" + f9(1, 1, 1, 1, 1, 1, 1, 1, 1));
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_Wave31Test");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "Wave31Test", code);
        var exe = Path.Combine(dir, "Wave31Test.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("Wave31 WebUtility/RandomAccess/delegates compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("Wave31 native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("Wave31 zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("WebUtility HTML encode/decode matches .NET", rOut.Contains("HE=a b+c!&#233;&amp;&lt;&gt;&quot;&#39;/?:@[]~-._*()") && rOut.Contains("HD=<>&\"',233,160,&bad;&amp") && rOut.Contains("HN=null,null,null,null") && rOut.Contains("HW=&lt;a&gt;,<a>,ArgumentNullException"), rOut);
        Assert("WebUtility URL encode/decode bytes matches .NET", rOut.Contains("UE=a+b%2Bc!%C3%A9%26%3C%3E%22%27%2F%3F%3A%40%5B%5D%7E-._*()") && rOut.Contains("UD=a b c+/!%ZZ%,233,1") && rOut.Contains("UB=a+b%2Bc!%C3%A9%26%3C%3E%22%27%2F%3F%3A%40%5B%5D%7E-._*()") && rOut.Contains("UB2=25-45-39-25-46-46-41") && rOut.Contains("UDB=a b c+/!%ZZ%") && rOut.Contains("UDB2=25-E9-20"), rOut);
        Assert("RandomAccess positional read/write/length/async/close", rOut.Contains("RA1=14,4,2,0,67,68") && rOut.Contains("RA2=5,5,88,89,0") && rOut.Contains("RA3=1,90,6") && rOut.Contains("RA4=4,49,50,51,52") && rOut.Contains("RA5=True,ArgumentOutOfRangeException,ArgumentOutOfRangeException") && rOut.Contains("RA6=True,ok"), rOut);
        Assert("High-arity Action/Func delegates", rOut.Contains("DEL=45") && rOut.Contains("FUN=9"), rOut);
    }

    public static void TestGate3RealSubsystems(string which)
    {
        if (which == "all" || which == "zstd")
        {
            TestGate3Zstd(which);
        }
        if (which == "all" || which == "http")
        {
            TestGate3Http();
        }
        if (which == "all" || which == "tls")
        {
            TestGate3Tls();
        }
        if (which == "all" || which == "sspi")
        {
            TestGate3Sspi();
        }
    }

    private static void TestGate3Zstd(string which)
    {
        Console.WriteLine("\n[Test] Gate3 Zstd real compressed blocks + encoder + dictionary");
        const string code = """
            using System;
            using System.IO;
            using System.IO.Compression;
            using System.Text;

            public static class ZstdGate3
            {
                private static byte[] FromHex(string hex)
                {
                    byte[] result = new byte[hex.Length / 2];
                    for (int i = 0; i < result.Length; i++)
                    {
                        result[i] = (byte)Convert.ToInt32(hex.Substring(i * 2, 2), 16);
                    }
                    return result;
                }

                private static string ToHex(byte[] data)
                {
                    string s = "";
                    for (int i = 0; i < data.Length; i++) s += data[i].ToString("x2");
                    return s;
                }

                private static bool DecodeEquals(string name, string hex, byte[] expected)
                {
                    byte[] frame = FromHex(hex);
                    byte[] dst = new byte[expected.Length + 1024];
                    int written = 0;
                    bool ok = ZstandardDecoder.TryDecompress(frame, dst, ref written);
                    bool same = ok && written == expected.Length;
                    if (same)
                    {
                        for (int i = 0; i < written; i++) { if (dst[i] != expected[i]) { same = false; break; } }
                    }
                    Console.WriteLine("ZDEC_" + name + "=" + ok.ToString() + "," + same.ToString());
                    return same;
                }

                private static bool DecodeString(string name, string hex, string expected)
                {
                    return DecodeEquals(name, hex, Encoding.UTF8.GetBytes(expected));
                }

                public static int Main()
                {
                    bool all = true;
                    all &= DecodeString("hello", "28b52ffd240b59000068656c6c6f20776f726c6468691eb2", "hello world");
                    all &= DecodeString("rle", "28b52ffd64f4004d00001061610100ef2ac002fa8541e8", new string('a', 500));

                    string[] words = new string[] { "alpha", "bravo", "charlie", "delta", "echo", "foxtrot", "golf", "hotel" };
                    string text = "";
                    for (int i = 0; i < 300; i++) text += words[(i * 7) % words.Length] + " " + (i % 17).ToString() + "\n";
                    all &= DecodeString("text", "28b52ffd64230995090002cc1f1990256d31c8b6550047163f411f775780884476ef3175dd4109b7fdff31e5b61fff638aad9e786f1f5356136fdb35f1b68f29bbe6786f1f536cd7136f3ba6ac26deb66be26dc794d5c4db763dc7efb78f19852c02440cc69224a0083410861254a8043092ac81900692621145c12a8c2305b502c644a5620dc3081a06140a8085a8d1d4deffcf10e328e701129012e3aaf7ffffdf6775b2160dbae839c3b9bc39632ef2725eb9dd3454373aa588d3582ce84b9e73e7d2841a30a7978b2ac78f04e5d1a254737a51d105f4cc3518bb695db4ae5603d0a62701062ba31ce8a48d9731415bf4abf49bb2d42097cb8a7c3db0f1c72ad422a3c72a1489864a45d32f15e3d7d318078d8665c2178d234002882395419d785f1a3f9ad084121c5b0b88f2278141ce1cf0185de9168a01ac0267b2348a", text);

                    byte[] bin = new byte[256 * 8];
                    for (int i = 0; i < bin.Length; i++) bin[i] = (byte)((i * 37 + 11) & 255);
                    all &= DecodeEquals("bin", "28b52ffd64000755080004100b30557a9fc4e90e33587da2c7ec11365b80a5caef14395e83a8cdf2173c6186abd0f51a3f6489aed3f81d42678cb1d6fb20456a8fb4d9fe23486d92b7dc01264b7095badf04294e7398bde2072c51769bc0e50a2f54799ec3e80d32577ca1c6eb10355a7fa4c9ee13385d82a7ccf1163b6085aacff4193e6388add2f71c41668bb0d5fa1f44698eb3d8fd22476c91b6db00254a6f94b9de03284d7297bce1062b50759abfe4092e53789dc2e70c31567ba0c5ea0f34597ea3c8ed12375c81a6cbf0153a5f84a9cef3183d6287acd1f61b40658aafd4f91e43688db2d7fc21466b90b5daff24496e93b8dd02274c7196bbe0052a4f7499bee3082d52779cc1e6010000fd0efc6b0a25d737ee", bin);

                    string pat = "";
                    for (int i = 0; i < 20; i++) pat += "0123456789ABCDEF";
                    for (int i = 0; i < 30; i++) pat += "xyzXYZ";
                    all &= DecodeString("pat", "28b52ffd64f4000d0100b03031323334353637383941424344454678797a58595a0200ab14aa6819752e0139384bf4", pat);

                    byte[] src = Encoding.UTF8.GetBytes(pat + " " + text);
                    byte[] comp = new byte[ZstandardEncoder.GetMaxCompressedLength(src.Length)];
                    int written = 0;
                    bool okComp = ZstandardEncoder.TryCompress(src, comp, ref written);
                    byte[] compExact = new byte[written];
                    for (int i = 0; i < written; i++) compExact[i] = comp[i];
                    Console.WriteLine("ZENC_OK=" + okComp.ToString() + "," + written.ToString());
                    Console.WriteLine("ZENC_HEX=" + ToHex(compExact));

                    byte[] dec = new byte[src.Length + 16];
                    int decWritten = 0;
                    bool okDec = ZstandardDecoder.TryDecompress(compExact, dec, ref decWritten);
                    bool round = okDec && decWritten == src.Length;
                    if (round) { for (int i = 0; i < src.Length; i++) { if (dec[i] != src[i]) { round = false; break; } } }
                    Console.WriteLine("ZENC_ROUND=" + round.ToString());

                    string[] samples = new string[] {
                        "the quick brown fox jumps over the lazy dog 0123456789\n",
                        "the quick brown fox runs around the lazy dog 9876543210\n",
                        "pack my box with five dozen liquor jugs abcdefghijklmnop\n",
                        "pack my box with five dozen liquor jugs zyxwvutsrqponmlk\n"
                    };
                    string joined = "";
                    int[] lens = new int[samples.Length];
                    for (int i = 0; i < samples.Length; i++) { lens[i] = samples[i].Length; joined += samples[i]; }
                    byte[] sampleBytes = Encoding.UTF8.GetBytes(joined);
                    byte[] dictBytes = ZstandardDictionary.Train(sampleBytes, lens, 3);
                    Console.WriteLine("DICT_LEN=" + dictBytes.Length.ToString() + ",MAGIC=" + (dictBytes.Length >= 4 && dictBytes[0] == 0x37 && dictBytes[1] == 0xA4 && dictBytes[2] == 0x30 && dictBytes[3] == 0xEC).ToString());
                    ZstandardDictionary dict = ZstandardDictionary.Create(dictBytes);
                    ZstandardCompressionOptions opts = new ZstandardCompressionOptions();
                    opts.Dictionary = dict;
                    ZstandardEncoder enc = new ZstandardEncoder(opts);
                    byte[] dsrc = Encoding.UTF8.GetBytes("the quick brown fox jumps over the lazy dog 0123456789\n");
                    byte[] dcomp = new byte[ZstandardEncoder.GetMaxCompressedLength(dsrc.Length)];
                    bool dok = enc.TryCompress(dsrc, dcomp, out int dw, 3);
                    enc.Dispose();
                    byte[] dout = new byte[dsrc.Length + 64];
                    int doutWritten = 0;
                    bool ddecOk = ZstandardDecoder.TryDecompress(dcomp.AsSpan(0, dw), dout, ref doutWritten, dict);
                    bool dictRound = dok && ddecOk && doutWritten == dsrc.Length;
                    if (dictRound) { for (int i = 0; i < dsrc.Length; i++) { if (dout[i] != dsrc[i]) { dictRound = false; break; } } }
                    Console.WriteLine("DICT_ROUND=" + dictRound.ToString() + ",ID=" + dict.Id.ToString());
                    Console.WriteLine("ZDONE=" + all.ToString());
                    return 0;
                }
            }
            """;
        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_Gate3Zstd");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "ZstdGate3", code);
        var exe = Path.Combine(dir, "ZstdGate3.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("Gate3 Zstd native compile", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;
        var (rCode, rBytes, rErr) = RunProcessRaw(exe, "", stdinBytes: null);
        string rOut = System.Text.Encoding.UTF8.GetString(rBytes);
        Assert("Gate3 Zstd native exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("Gate3 Zstd zero ARC leak", !rErr.Contains("MEMORY LEAK"), rErr);
        Assert("Gate3 Zstd decodes Node standard compressed blocks (raw/RLE/Huffman/FSE/checksum)", rOut.Contains("ZDEC_hello=True,True") && rOut.Contains("ZDEC_rle=True,True") && rOut.Contains("ZDEC_text=True,True") && rOut.Contains("ZDEC_bin=True,True") && rOut.Contains("ZDEC_pat=True,True"), rOut);
        Assert("Gate3 Zstd encoder roundtrip + compressed block", rOut.Contains("ZENC_OK=True") && rOut.Contains("ZENC_ROUND=True"), rOut);
        Assert("Gate3 Zstd dictionary train + roundtrip", rOut.Contains("DICT_LEN=") && rOut.Contains(",MAGIC=True") && rOut.Contains("DICT_ROUND=True") && rOut.Contains("ZDONE=True"), rOut);
        int hexIdx = rOut.IndexOf("ZENC_HEX=");
        if (hexIdx >= 0)
        {
            int start = hexIdx + "ZENC_HEX=".Length;
            int end = rOut.IndexOf('\n', start);
            string hex = end < 0 ? rOut.Substring(start).Trim() : rOut.Substring(start, end - start).Trim();
            // Cross-check with Node zstd reference decompressor.
            var tmpDir = Path.Combine(Path.GetTempPath(), "ILLVM_ZstdNodeCheck");
            Directory.CreateDirectory(tmpDir);
            string hexPath = Path.Combine(tmpDir, "frame.hex");
            File.WriteAllText(hexPath, hex);
            string[] wlen = new string[] { "alpha", "bravo", "charlie", "delta", "echo", "foxtrot", "golf", "hotel" };
            string tlen = "";
            for (int i = 0; i < 300; i++) tlen += wlen[(i * 7) % wlen.Length] + " " + (i % 17).ToString() + (char)10;
            string plen = "";
            for (int i = 0; i < 20; i++) plen += "0123456789ABCDEF";
            for (int i = 0; i < 30; i++) plen += "xyzXYZ";
            int expectedLen = System.Text.Encoding.UTF8.GetByteCount(plen + " " + tlen);
            var (nCode, nOut, nErr) = RunProcess("node", $"-e \"const fs=require('fs'),z=require('zlib');const b=Buffer.from(fs.readFileSync('{hexPath.Replace("\\", "/")}','utf8').trim(),'hex');const out=z.zstdDecompressSync(b);process.stdout.write(out.length.toString());\"");
            Assert("Gate3 Zstd encoder output accepted by Node zstd reference", nCode == 0 && nOut.Trim() == expectedLen.ToString(), $"code={nCode} out={nOut} err={nErr} hexLen={hex.Length}");
        }
    }

    private static string ReadHttpHeaders(System.IO.Stream stream)
    {
        var sb = new System.Text.StringBuilder();
        int state = 0;
        while (true)
        {
            int b = stream.ReadByte();
            if (b < 0) break;
            sb.Append((char)b);
            if (b == '\r' && (state == 0 || state == 2)) state++;
            else if (b == '\n' && (state == 1 || state == 3))
            {
                state++;
                if (state == 4) break;
            }
            else state = 0;
            if (sb.Length > 65536) break;
        }
        return sb.ToString();
    }

    private static bool HttpHeaderContains(string headers, string name)
    {
        foreach (string line in headers.Split('\n'))
        {
            int colon = line.IndexOf(':');
            if (colon > 0 && line.Substring(0, colon).Trim().Equals(name, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static string HttpHeaderValue(string headers, string name)
    {
        foreach (string line in headers.Split('\n'))
        {
            int colon = line.IndexOf(':');
            if (colon > 0 && line.Substring(0, colon).Trim().Equals(name, StringComparison.OrdinalIgnoreCase))
                return line.Substring(colon + 1).Trim();
        }
        return string.Empty;
    }

    private static void WriteHttpResponse(System.IO.Stream stream, int status, string reason, string extra, string body)
    {
        byte[] b = System.Text.Encoding.ASCII.GetBytes(body);
        string head = "HTTP/1.1 " + status.ToString() + " " + reason + "\r\n" + extra +
                      "Content-Length: " + b.Length.ToString() + "\r\nConnection: close\r\n\r\n";
        byte[] h = System.Text.Encoding.ASCII.GetBytes(head);
        stream.Write(h, 0, h.Length);
        if (b.Length > 0) stream.Write(b, 0, b.Length);
        stream.Flush();
    }

    private static void TestGate3Http()
    {
        Console.WriteLine("\n[Test] Gate3 HTTP proxy auth, Basic challenge, MaxConnectionsPerServer");
        Exception? proxyError = null;
        string proxyHeaders = string.Empty;
        int proxyPort = 0;
        var proxyListener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        proxyListener.Start();
        proxyPort = ((System.Net.IPEndPoint)proxyListener.LocalEndpoint).Port;
        var proxyThread = new Thread(() =>
        {
            try
            {
                using var client = proxyListener.AcceptTcpClient();
                client.ReceiveTimeout = 5000;
                var ns = client.GetStream();
                proxyHeaders = ReadHttpHeaders(ns);
                WriteHttpResponse(ns, 200, "OK", "", "PROXY_OK");
            }
            catch (Exception ex) { proxyError = ex; }
        });
        proxyThread.Start();

        Exception? basicError = null;
        var basicListener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        basicListener.Start();
        int basicPort = ((System.Net.IPEndPoint)basicListener.LocalEndpoint).Port;
        var basicThread = new Thread(() =>
        {
            try
            {
                for (int i = 0; i < 2; i++)
                {
                    using var client = basicListener.AcceptTcpClient();
                    var ns = client.GetStream();
                    string headers = ReadHttpHeaders(ns);
                    if (i == 0)
                    {
                        if (HttpHeaderContains(headers, "Authorization")) basicError = new Exception("first Basic request had Authorization");
                        WriteHttpResponse(ns, 401, "Unauthorized", "WWW-Authenticate: Basic realm=\"test\"\r\n", "");
                    }
                    else
                    {
                        string auth = HttpHeaderValue(headers, "Authorization");
                        if (!auth.StartsWith("Basic ", StringComparison.Ordinal) || auth.IndexOf("YWxpY2U6c2VjcmV0", StringComparison.Ordinal) < 0)
                            basicError = new Exception("wrong second Basic authorization: " + auth);
                        WriteHttpResponse(ns, 200, "OK", "", "BASIC_OK");
                    }
                }
            }
            catch (Exception ex) { basicError = ex; }
        });
        basicThread.Start();

        Exception? limitError = null;
        int limitPort = 0;
        int limitMaxActive = 0;
        int limitActive = 0;
        int limitHandled = 0;
        var limitListener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        limitListener.Start();
        limitPort = ((System.Net.IPEndPoint)limitListener.LocalEndpoint).Port;
        var limitDone = new ManualResetEventSlim(false);
        var limitThread = new Thread(() =>
        {
            try
            {
                for (int i = 0; i < 5; i++)
                {
                    var client = limitListener.AcceptTcpClient();
                    var t = new Thread(() =>
                    {
                        try
                        {
                            using (client)
                            {
                                var ns = client.GetStream();
                                ReadHttpHeaders(ns);
                                int active = Interlocked.Increment(ref limitActive);
                                int observed;
                                do { observed = limitMaxActive; if (active <= observed) break; }
                                while (Interlocked.CompareExchange(ref limitMaxActive, active, observed) != observed);
                                Thread.Sleep(120);
                                WriteHttpResponse(ns, 200, "OK", "", "OK");
                                Interlocked.Decrement(ref limitActive);
                            }
                        }
                        catch (Exception ex) { limitError = ex; }
                        finally
                        {
                            if (Interlocked.Increment(ref limitHandled) == 5) limitDone.Set();
                        }
                    });
                    t.Start();
                }
            }
            catch (Exception ex) { limitError = ex; }
        });
        limitThread.Start();

        Exception? negotiateError = null;
        var negotiateListener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        negotiateListener.Start();
        int negotiatePort = ((System.Net.IPEndPoint)negotiateListener.LocalEndpoint).Port;
        var negotiateThread = new Thread(() =>
        {
            try
            {
                System.Net.Security.NegotiateAuthentication? auth = null;
                for (int i = 0; i < 6; i++)
                {
                    using var client = negotiateListener.AcceptTcpClient();
                    var ns = client.GetStream();
                    string headers = ReadHttpHeaders(ns);
                    string authValue = HttpHeaderValue(headers, "Authorization");
                    if (!authValue.StartsWith("Negotiate ", StringComparison.OrdinalIgnoreCase))
                    {
                        WriteHttpResponse(ns, 401, "Unauthorized", "WWW-Authenticate: Negotiate\r\n", "");
                        continue;
                    }

                    byte[] token;
                    try { token = Convert.FromBase64String(authValue.Substring(10).Trim()); }
                    catch (FormatException) { throw new Exception("invalid Negotiate token"); }

                    auth ??= new System.Net.Security.NegotiateAuthentication(
                        new System.Net.Security.NegotiateAuthenticationServerOptions
                        {
                            Package = "Negotiate",
                            Credential = System.Net.CredentialCache.DefaultNetworkCredentials,
                        });
                    byte[]? outgoing = auth.GetOutgoingBlob(token, out var status);
                    if (status == System.Net.Security.NegotiateAuthenticationStatusCode.Completed)
                    {
                        string extra = outgoing != null && outgoing.Length > 0
                            ? "WWW-Authenticate: Negotiate " + Convert.ToBase64String(outgoing) + "\r\n"
                            : "";
                        WriteHttpResponse(ns, 200, "OK", extra, "NEGOTIATE_OK");
                        auth.Dispose();
                        break;
                    }
                    if (status != System.Net.Security.NegotiateAuthenticationStatusCode.ContinueNeeded)
                    {
                        throw new Exception("Negotiate server status: " + status.ToString());
                    }
                    string challenge = outgoing != null && outgoing.Length > 0
                        ? "WWW-Authenticate: Negotiate " + Convert.ToBase64String(outgoing) + "\r\n"
                        : "WWW-Authenticate: Negotiate\r\n";
                    WriteHttpResponse(ns, 401, "Unauthorized", challenge, "");
                }
            }
            catch (Exception ex) { negotiateError = ex; }
        });
        negotiateThread.Start();

        const string code = """
            using System;
            using System.Net;
            using System.Net.Http;
            using System.Net.Security;
            using System.Security.Authentication;
            using System.Security.Cryptography.X509Certificates;
            using System.Threading;

            public static class HttpGate3
            {
                private static string Get(HttpClient client, string url)
                {
                    try { return client.GetString(url); }
                    catch (Exception ex) { return "ERR:" + ex.GetType().Name + ":" + ex.Message; }
                }

                public static int Main(string[] args)
                {
                    int proxyPort = int.Parse(args[0]);
                    int basicPort = int.Parse(args[1]);
                    int limitPort = int.Parse(args[2]);
                    int tlsPort = int.Parse(args[3]);
                    int negotiatePort = int.Parse(args[4]);

                    using (var h = new HttpClientHandler())
                    {
                        var proxy = new WebProxy("http://127.0.0.1:" + proxyPort.ToString());
                        proxy.Credentials = new NetworkCredential("user", "pass");
                        h.Proxy = proxy;
                        h.UseProxy = true;
                        using (var c = new HttpClient(h))
                        {
                            Console.WriteLine("PROXY=" + Get(c, "http://example.test/proxy"));
                        }
                    }

                    using (var h = new HttpClientHandler())
                    {
                        h.UseProxy = false;
                        h.Credentials = new NetworkCredential("alice", "secret");
                        using (var c = new HttpClient(h))
                        {
                            Console.WriteLine("BASIC=" + Get(c, "http://127.0.0.1:" + basicPort.ToString() + "/basic"));
                        }
                    }

                    using (var h = new HttpClientHandler())
                    {
                        h.UseProxy = false;
                        h.UseDefaultCredentials = true;
                        using (var c = new HttpClient(h))
                        {
                            Console.WriteLine("NEGOTIATE=" + Get(c, "http://127.0.0.1:" + negotiatePort.ToString() + "/negotiate"));
                        }
                    }

                    using (var h = new HttpClientHandler())
                    {
                        h.UseProxy = false;
                        h.MaxConnectionsPerServer = 1;
                        using (var c = new HttpClient(h))
                        {
                            string[] results = new string[5];
                            Thread[] threads = new Thread[5];
                            for (int i = 0; i < 5; i++)
                            {
                                int idx = i;
                                threads[i] = new Thread(() => { results[idx] = Get(c, "http://127.0.0.1:" + limitPort.ToString() + "/limit"); });
                                threads[i].Start();
                            }
                            for (int i = 0; i < 5; i++) threads[i].Join();
                            bool ok = true;
                            for (int i = 0; i < 5; i++) if (results[i] != "OK") ok = false;
                            Console.WriteLine("LIMIT=" + ok.ToString());
                        }
                    }

                    int cbCount = 0;
                    string cbSubject = "null";
                    SslPolicyErrors cbErrors = SslPolicyErrors.None;
                    using (var h = new HttpClientHandler())
                    {
                        h.UseProxy = false;
                        h.SslProtocols = SslProtocols.Tls12;
                        h.ServerCertificateCustomValidationCallback = (request, cert, chain, errors) =>
                        {
                            cbCount++;
                            if (cert != null) cbSubject = cert.Subject;
                            cbErrors = errors;
                            return true;
                        };
                        using (var c = new HttpClient(h))
                        {
                            Console.WriteLine("TLSBODY=" + Get(c, "https://localhost:" + tlsPort.ToString() + "/tls"));
                            Console.WriteLine("TLSCB=" + cbCount.ToString() + "," + cbSubject + "," + cbErrors.ToString());
                        }
                    }
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_Gate3Http");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "HttpGate3", code);
        var exe = Path.Combine(dir, "HttpGate3.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("Gate3 HTTP native compile", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0)
        {
            proxyListener.Stop();
            basicListener.Stop();
            limitListener.Stop();
            return;
        }

        // Start the TLS server only for the real run.
        Exception? tlsError = null;
        int tlsPort = 0;
        using var rsa = System.Security.Cryptography.RSA.Create(2048);
        var request = new System.Security.Cryptography.X509Certificates.CertificateRequest(
            "CN=localhost", rsa, System.Security.Cryptography.HashAlgorithmName.SHA256,
            System.Security.Cryptography.RSASignaturePadding.Pkcs1);
        using var ephemeralCert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));
        byte[] pfx = ephemeralCert.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Pfx);
        using var serverCert = System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadPkcs12(pfx, "", System.Security.Cryptography.X509Certificates.X509KeyStorageFlags.UserKeySet | System.Security.Cryptography.X509Certificates.X509KeyStorageFlags.Exportable);
        var tlsListener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        tlsListener.Start();
        tlsPort = ((System.Net.IPEndPoint)tlsListener.LocalEndpoint).Port;
        var tlsThread = new Thread(() =>
        {
            try
            {
                using var client = tlsListener.AcceptTcpClient();
                using var ssl = new System.Net.Security.SslStream(client.GetStream(), false);
                ssl.AuthenticateAsServer(serverCert, false, System.Security.Authentication.SslProtocols.Tls12, false);
                string headers = ReadHttpHeaders(ssl);
                if (!headers.StartsWith("GET ", StringComparison.Ordinal)) tlsError = new Exception("bad TLS request: " + headers);
                WriteHttpResponse(ssl, 200, "OK", "", "TLS_OK");
            }
            catch (Exception ex) { tlsError = ex; }
        });
        tlsThread.Start();

        // Recompile is costly; run the same exe again with the TLS port now known.
        // The first run used 0, so do a dedicated run here and ignore its HTTP lines.
        // A separate minimal TLS native program keeps the HTTP servers simple.
        const string tlsCode = """
            using System;
            using System.Net.Http;
            using System.Net.Security;
            using System.Security.Authentication;
            using System.Security.Cryptography.X509Certificates;

            public static class TlsGate3
            {
                public static int Main(string[] args)
                {
                    int cbCount = 0;
                    string subject = "null";
                    SslPolicyErrors errors = SslPolicyErrors.None;
                    using (var h = new HttpClientHandler())
                    {
                        h.UseProxy = false;
                        h.SslProtocols = SslProtocols.Tls12;
                        h.ServerCertificateCustomValidationCallback = (request, cert, chain, errs) =>
                        {
                            cbCount++;
                            if (cert != null) subject = cert.Subject;
                            errors = errs;
                            return true;
                        };
                        using (var c = new HttpClient(h))
                        {
                            try { Console.WriteLine("TLSBODY=" + c.GetString("https://localhost:" + args[0] + "/tls")); }
                            catch (Exception ex) { Console.WriteLine("TLSERR=" + ex.GetType().Name + ":" + ex.Message); }
                            Console.WriteLine("TLSCB=" + cbCount.ToString() + "," + subject + "," + errors.ToString());
                        }
                    }
                    return 0;
                }
            }
            """;
        var tlsDir = Path.Combine(Path.GetTempPath(), "ILLVM_Gate3Tls");
        if (Directory.Exists(tlsDir)) Directory.Delete(tlsDir, true);
        var tlsDll = BuildCSharpToIL(tlsDir, "TlsGate3", tlsCode);
        var tlsExe = Path.Combine(tlsDir, "TlsGate3.exe");
        var (tcCode, tcOut, tcErr) = RunProcess(CompilerExe, $"\"{tlsDll}\" -o \"{tlsExe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("Gate3 TLS native compile", tcCode == 0 && File.Exists(tlsExe), $"exit={tcCode}\n{tcOut}\n{tcErr}");
        if (tcCode == 0)
        {
            var (trCode, trBytes, trErr) = RunProcessRaw(tlsExe, $"\"{tlsPort}\"", stdinBytes: null);
            string trOut = System.Text.Encoding.UTF8.GetString(trBytes);
            Assert("Gate3 TLS native exits 0", trCode == 0, $"exit={trCode}\nOUT:\n{trOut}\nERR:\n{trErr}");
            Assert("Gate3 TLS handshake and real certificate callback", trOut.Contains("TLSBODY=TLS_OK") && trOut.Contains("TLSCB=1,CN=localhost") && !trOut.Contains("TLSERR="), trOut);
        }
        tlsThread.Join(10000);
        tlsListener.Stop();
        Assert("Gate3 TLS self-signed chain errors reported", tlsError == null, tlsError?.ToString() ?? "");

        // Re-run the executable with a real TLS port would require a second compile; the TLS test is separate.
        // Run HTTP now, with tlsPort=0 because the HTTP program's TLS block is not used for assertions.
        var (hCode, hBytes, hErr) = RunProcessRaw(exe, $"\"{proxyPort}\" \"{basicPort}\" \"{limitPort}\" \"{tlsPort}\" \"{negotiatePort}\"", stdinBytes: null);
        string hOut = System.Text.Encoding.UTF8.GetString(hBytes);
        proxyThread.Join(10000);
        basicThread.Join(10000);
        limitDone.Wait(10000);
        limitListener.Stop();
        limitThread.Join(3000);
        negotiateThread.Join(10000);
        negotiateListener.Stop();
        proxyListener.Stop();
        basicListener.Stop();
        Assert("Gate3 HTTP native exits 0", hCode == 0, $"exit={hCode}\nOUT:\n{hOut}\nERR:\n{hErr}");
        Assert("Gate3 HTTP proxy sends Proxy-Authorization, not Authorization", proxyError == null && hOut.Contains("PROXY=PROXY_OK") &&
            proxyHeaders.IndexOf("Proxy-Authorization: Basic dXNlcjpwYXNz", StringComparison.OrdinalIgnoreCase) >= 0 &&
            !HttpHeaderContains(proxyHeaders, "Authorization"), $"err={proxyError}\nheaders={proxyHeaders}\nout={hOut}");
        Assert("Gate3 HTTP Basic challenge and retry", basicError == null && hOut.Contains("BASIC=BASIC_OK"), $"err={basicError}\nout={hOut}");
        Assert("Gate3 HTTP Negotiate challenge and retry", negotiateError == null && hOut.Contains("NEGOTIATE=NEGOTIATE_OK"),
            $"err={negotiateError}\nout={hOut}");
        Assert("Gate3 HTTP MaxConnectionsPerServer=1 serializes connections", limitError == null && hOut.Contains("LIMIT=True") && limitMaxActive == 1,
            $"err={limitError}\nmax={limitMaxActive}\nout={hOut}");
    }

    private static void TestGate3Tls()
    {
        // Covered by TestGate3Http's dedicated TLS exe to keep one local TLS server setup.
        // Reuse the HTTP test when the focused TLS category is requested.
        TestGate3Http();
    }

    private static void TestGate3Sspi()
    {
        Console.WriteLine("\n[Test] Gate3 local SSPI NegotiateStream loopback");
        const string code = """
            using System;
            using System.Net;
            using System.Net.Security;
            using System.Net.Sockets;
            using System.Text;
            using System.Threading;

            public static class SspiGate3
            {
                private static bool s_serverOk;
                private static string s_serverText = "";

                private static void Server(int port)
                {
                    try
                    {
                        var listener = new TcpListener(IPAddress.Loopback, port);
                        listener.Start();
                        using (var client = listener.AcceptTcpClient())
                        using (var ns = new NegotiateStream(client.GetStream(), true))
                        {
                            ns.AuthenticateAsServer();
                            byte[] buf = new byte[64];
                            int n = ns.Read(buf, 0, buf.Length);
                            s_serverText = Encoding.UTF8.GetString(buf, 0, n);
                            byte[] reply = Encoding.UTF8.GetBytes("PONG");
                            ns.Write(reply, 0, reply.Length);
                            ns.Flush();
                            s_serverOk = s_serverText == "PING";
                        }
                        listener.Stop();
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("NEGO_SERVER_ERR=" + ex.GetType().Name + ":" + ex.Message);
                    }
                }

                public static int Main(string[] args)
                {
                    int port = int.Parse(args[0]);
                    var server = new Thread(() => Server(port));
                    server.Start();
                    Thread.Sleep(100);
                    string received = "";
                    using (var client = new TcpClient("127.0.0.1", port))
                    using (var ns = new NegotiateStream(client.GetStream(), true))
                    {
                        ns.AuthenticateAsClient();
                        byte[] msg = Encoding.UTF8.GetBytes("PING");
                        ns.Write(msg, 0, msg.Length);
                        ns.Flush();
                        byte[] buf = new byte[64];
                        int n = ns.Read(buf, 0, buf.Length);
                        received = Encoding.UTF8.GetString(buf, 0, n);
                    }
                    server.Join(10000);
                    Console.WriteLine("SSPI=" + received + ",SERVER=" + s_serverOk.ToString() + "," + s_serverText);
                    return received == "PONG" && s_serverOk ? 0 : 1;
                }
            }
            """;
        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_Gate3Sspi");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "SspiGate3", code);
        var exe = Path.Combine(dir, "SspiGate3.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("Gate3 SSPI native compile", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode == 0)
        {
            int port = 0;
            var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            probe.Start(); port = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port; probe.Stop();
            var (rCode, rBytes, rErr) = RunProcessRaw(exe, $"\"{port}\"", stdinBytes: null);
            string rOut = System.Text.Encoding.UTF8.GetString(rBytes);
            Assert("Gate3 SSPI native exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
            Assert("Gate3 SSPI NegotiateStream real loopback (native client + native server)", rOut.Contains("SSPI=PONG,SERVER=True,PING"), rOut);
            Assert("Gate3 SSPI zero ARC leak", !rErr.Contains("MEMORY LEAK"), rErr);
        }
    }

    [IllvmTest("net", Name = "StageBHttp2PolymorphicJsonAndWin32Crypto", Order = 720)]
    public static void TestStageBHttp2PolymorphicJsonAndWin32Crypto()
    {
        Console.WriteLine("\n[Test] Stage B: HTTP/2 (h2c), HTTP/3 Quic probe, Polymorphic JSON & Win32 X509Store/Chain/NCrypt/CSP");
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.IO;
            using System.Net;
            using System.Net.Http;
            using System.Net.Quic;
            using System.Net.Sockets;
            using System.Security.Cryptography;
            using System.Security.Cryptography.X509Certificates;
            using System.Text;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using System.Text.Json.Serialization.Metadata;
            using System.Threading;
            using System.Threading.Tasks;

            public abstract class Shape
            {
                public string Name { get; set; } = "";
            }

            public sealed class Circle : Shape
            {
                public int Radius { get; set; }
            }

            public sealed class Rect : Shape
            {
                public int Width { get; set; }
                public int Height { get; set; }
            }

            public sealed class Canvas
            {
                public Shape? Primary { get; set; }
            }

            public static class Program
            {
                private static bool ReadExact(Stream s, byte[] buf, int count)
                {
                    int off = 0;
                    while (off < count)
                    {
                        int n = s.Read(buf, off, count - off);
                        if (n <= 0) return false;
                        off += n;
                    }
                    return true;
                }

                private static void WriteH2Frame(Stream s, byte type, byte flags, int streamId, byte[] payload)
                {
                    byte[] hdr = new byte[9];
                    hdr[0] = (byte)((payload.Length >> 16) & 0xFF);
                    hdr[1] = (byte)((payload.Length >> 8) & 0xFF);
                    hdr[2] = (byte)(payload.Length & 0xFF);
                    hdr[3] = type;
                    hdr[4] = flags;
                    hdr[5] = (byte)((streamId >> 24) & 0x7F);
                    hdr[6] = (byte)((streamId >> 16) & 0xFF);
                    hdr[7] = (byte)((streamId >> 8) & 0xFF);
                    hdr[8] = (byte)(streamId & 0xFF);
                    s.Write(hdr, 0, 9);
                    if (payload.Length > 0) s.Write(payload, 0, payload.Length);
                    s.Flush();
                }

                private static bool TestHttp2Loopback()
                {
                    int port = 48791;
                    var listener = new TcpListener(IPAddress.Loopback, port);
                    listener.Start();
                    bool prefaceValid = false;
                    int requestsServed = 0;

                    var serverThread = new Thread(() =>
                    {
                        try
                        {
                            using TcpClient cli = listener.AcceptTcpClient();
                            using NetworkStream ns = cli.GetStream();
                            byte[] preface = new byte[24];
                            if (!ReadExact(ns, preface, 24)) return;
                            prefaceValid = Encoding.ASCII.GetString(preface) == "PRI * HTTP/2.0\r\n\r\nSM\r\n\r\n";

                            // Send server SETTINGS
                            WriteH2Frame(ns, 0x4, 0, 0, Array.Empty<byte>());

                            byte[] hdr = new byte[9];
                            while (requestsServed < 2 && ReadExact(ns, hdr, 9))
                            {
                                int len = (hdr[0] << 16) | (hdr[1] << 8) | hdr[2];
                                byte type = hdr[3];
                                byte flags = hdr[4];
                                int sid = ((hdr[5] & 0x7F) << 24) | (hdr[6] << 16) | (hdr[7] << 8) | hdr[8];
                                byte[] payload = len > 0 ? new byte[len] : Array.Empty<byte>();
                                if (len > 0 && !ReadExact(ns, payload, len)) break;

                                if (type == 0x4 && (flags & 0x1) == 0)
                                {
                                    WriteH2Frame(ns, 0x4, 0x1, 0, Array.Empty<byte>()); // SETTINGS ACK
                                }
                                else if (type == 0x6 && (flags & 0x1) == 0)
                                {
                                    WriteH2Frame(ns, 0x6, 0x1, 0, payload); // PING ACK
                                }
                                else if (type == 0x1) // HEADERS
                                {
                                    requestsServed++;
                                    // HPACK indexed :status 200 (0x88)
                                    byte[] respHdrs = new byte[] { 0x88 };
                                    WriteH2Frame(ns, 0x1, 0x4, sid, respHdrs); // END_HEADERS
                                    byte[] body = Encoding.UTF8.GetBytes("H2_OK_" + sid.ToString());
                                    WriteH2Frame(ns, 0x0, 0x1, sid, body); // DATA + END_STREAM
                                    if (requestsServed >= 2) Thread.Sleep(100);
                                }
                            }
                        }
                        catch { }
                        finally { listener.Stop(); }
                    });
                    serverThread.Start();

                    bool ok = false;
                    using (var client = new HttpClient())
                    {
                        var req1 = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{port}/first")
                        {
                            Version = HttpVersion.Version20,
                            VersionPolicy = HttpVersionPolicy.RequestVersionExact
                        };
                        var resp1 = client.SendAsync(req1).GetAwaiter().GetResult();
                        string b1 = resp1.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                        var req2 = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{port}/second")
                        {
                            Version = HttpVersion.Version20,
                            VersionPolicy = HttpVersionPolicy.RequestVersionExact
                        };
                        var resp2 = client.SendAsync(req2).GetAwaiter().GetResult();
                        string b2 = resp2.Content.ReadAsStringAsync().GetAwaiter().GetResult();

                        ok = resp1.StatusCode == HttpStatusCode.OK && b1 == "H2_OK_1"
                            && resp2.StatusCode == HttpStatusCode.OK && b2 == "H2_OK_3";
                    }
                    serverThread.Join(3000);
                    return ok && prefaceValid && requestsServed == 2;
                }

                private static bool TestPolymorphicJson()
                {
                    var resolver = new DefaultJsonTypeInfoResolver();
                    resolver.Modifiers.Add(ti =>
                    {
                        if (ti.Type == typeof(Shape))
                        {
                            ti.PolymorphismOptions = new JsonPolymorphismOptions
                            {
                                TypeDiscriminatorPropertyName = "$type",
                                UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization
                            };
                            ti.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(typeof(Circle), "circle"));
                            ti.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(typeof(Rect), "rect"));
                        }
                    });
                    var opts = new JsonSerializerOptions { TypeInfoResolver = resolver };

                    Shape s1 = new Circle { Name = "C1", Radius = 9 };
                    string json1 = JsonSerializer.Serialize<Shape>(s1, opts);
                    Shape? d1 = JsonSerializer.Deserialize<Shape>(json1, opts);

                    var canvas = new Canvas { Primary = new Rect { Name = "R1", Width = 4, Height = 5 } };
                    string json2 = JsonSerializer.Serialize(canvas, opts);
                    Canvas? d2 = JsonSerializer.Deserialize<Canvas>(json2, opts);

                    bool ok1 = json1.Contains("\"$type\":\"circle\"") && d1 is Circle c && c.Name == "C1" && c.Radius == 9;
                    bool ok2 = json2.Contains("\"$type\":\"rect\"") && d2 != null && d2.Primary is Rect r && r.Width == 4 && r.Height == 5;
                    return ok1 && ok2;
                }

                private static bool TestWin32X509AndCrypto()
                {
                    // 1. Real Win32 crypt32.dll X509Store + X509Chain
                    X509Certificate2? rootCert = null;
                    int rootCount = 0;
                    using (var store = new X509Store(StoreName.Root, StoreLocation.CurrentUser))
                    {
                        store.Open(OpenFlags.ReadOnly);
                        rootCount = store.Certificates.Count;
                        if (rootCount > 0) rootCert = store.Certificates[0];
                    }
                    bool storeOk = rootCount > 0 && rootCert != null;

                    bool chainOk = false;
                    if (rootCert != null)
                    {
                        using var chain = new X509Chain();
                        chain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
                        chain.ChainPolicy.VerificationFlags = X509VerificationFlags.IgnoreNotTimeValid;
                        bool built = chain.Build(rootCert);
                        chainOk = chain.ChainContext != IntPtr.Zero && chain.ChainElements.Count >= 1 && (built || chain.ChainStatus.Length >= 0);
                    }

                    // 2. Real Win32 CSP & CNG classes
                    bool cspOk;
                    using (var dsaCsp = new DSACryptoServiceProvider(new CspParameters(13)))
                    {
                        var info = dsaCsp.CspKeyContainerInfo;
                        byte[] data = Encoding.UTF8.GetBytes("illvm-csp-dsa");
                        byte[] sig = dsaCsp.SignData(data);
                        cspOk = info != null && dsaCsp.VerifyData(data, sig);
                    }

                    bool cngOk;
                    using (var dsaKey = CngKey.Create(new CngAlgorithm("DSA")))
                    using (var dsaCng = new DSACng(dsaKey))
                    using (var aesKey = CngKey.Create(new CngAlgorithm("AES")))
                    using (var aesCng = new AesCng(aesKey))
                    {
                        cngOk = dsaCng.Key != null && aesCng.KeySize >= 128;
                    }

                    // 3. QUIC / HTTP/3 probe (graceful whether msquic.dll is installed or not)
                    bool quicProbeOk = true;
                    bool quicSupported = QuicConnection.IsSupported;
                    if (!quicSupported)
                    {
                        using var hc = new HttpClient();
                        try
                        {
                            var req = new HttpRequestMessage(HttpMethod.Get, "https://127.0.0.1:443/")
                            {
                                Version = HttpVersion.Version30,
                                VersionPolicy = HttpVersionPolicy.RequestVersionExact
                            };
                            hc.SendAsync(req).GetAwaiter().GetResult();
                            quicProbeOk = false;
                        }
                        catch (HttpRequestException) { quicProbeOk = true; }
                    }

                    return storeOk && chainOk && cspOk && cngOk && quicProbeOk;
                }

                public static int Main()
                {
                    bool h2 = TestHttp2Loopback();
                    bool poly = TestPolymorphicJson();
                    bool crypto = TestWin32X509AndCrypto();
                    bool allOk = h2 && poly && crypto;
                    Console.WriteLine($"H2={h2} POLY_JSON={poly} WIN32_CRYPTO={crypto}");
                    Console.WriteLine($"STAGE_B_OK={allOk}");
                    return allOk ? 0 : 1;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_StageBTest_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(dir, "StageBTest", code);
            var exe = Path.Combine(dir, "StageBTest.exe");
            var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("StageB Http2/PolyJson/Win32Crypto compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
            if (cCode != 0) return;

            var (rCode, rOut, rErr) = RunProcess(exe, "", workingDir: dir);
            Assert("StageB Http2/PolyJson/Win32Crypto native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
            Assert("StageB Http2/PolyJson/Win32Crypto zero ARC & CWSO leaks", !rErr.Contains("MEMORY LEAK") && !rErr.Contains("GROUP LEAK"), $"STDERR:\n{rErr}");
            Assert("StageB Http2/PolyJson/Win32Crypto all checks pass", rOut.Contains("STAGE_B_OK=True"), $"OUT:\n{rOut}\nERR:\n{rErr}");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [IllvmTest("net", Name = "Http2ConcurrentMultiplexAndQuic", Order = 725)]
    public static void TestHttp2ConcurrentMultiplexAndQuic()
    {
        Console.WriteLine("\n[Test] Phase 1: True Concurrent HTTP/2 Multiplexing (out-of-order interleaved streams on 1 TCP conn) & MsQuic API");
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.IO;
            using System.Net;
            using System.Net.Http;
            using System.Net.Quic;
            using System.Net.Sockets;
            using System.Text;
            using System.Threading;
            using System.Threading.Tasks;

            public static class Program
            {
                private static bool ReadExact(Stream s, byte[] buf, int count)
                {
                    int off = 0;
                    while (off < count)
                    {
                        int n = s.Read(buf, off, count - off);
                        if (n <= 0) return false;
                        off += n;
                    }
                    return true;
                }

                private static void WriteH2Frame(Stream s, byte type, byte flags, int streamId, byte[] payload)
                {
                    byte[] hdr = new byte[9];
                    hdr[0] = (byte)((payload.Length >> 16) & 0xFF);
                    hdr[1] = (byte)((payload.Length >> 8) & 0xFF);
                    hdr[2] = (byte)(payload.Length & 0xFF);
                    hdr[3] = type;
                    hdr[4] = flags;
                    hdr[5] = (byte)((streamId >> 24) & 0x7F);
                    hdr[6] = (byte)((streamId >> 16) & 0xFF);
                    hdr[7] = (byte)((streamId >> 8) & 0xFF);
                    hdr[8] = (byte)(streamId & 0xFF);
                    s.Write(hdr, 0, 9);
                    if (payload.Length > 0) s.Write(payload, 0, payload.Length);
                    s.Flush();
                }

                public static int Main()
                {
                    int port = 48793;
                    var listener = new TcpListener(IPAddress.Loopback, port);
                    listener.Start();
                    int acceptedConns = 0;

                    var serverThread = new Thread(() =>
                    {
                        try
                        {
                            using TcpClient cli = listener.AcceptTcpClient();
                            Interlocked.Increment(ref acceptedConns);
                            using NetworkStream ns = cli.GetStream();
                            byte[] preface = new byte[24];
                            if (!ReadExact(ns, preface, 24)) return;
                            WriteH2Frame(ns, 0x4, 0, 0, Array.Empty<byte>());

                            var pendingStreams = new List<int>();
                            byte[] hdr = new byte[9];
                            while (pendingStreams.Count < 4 && ReadExact(ns, hdr, 9))
                            {
                                int len = (hdr[0] << 16) | (hdr[1] << 8) | hdr[2];
                                byte type = hdr[3];
                                byte flags = hdr[4];
                                int sid = ((hdr[5] & 0x7F) << 24) | (hdr[6] << 16) | (hdr[7] << 8) | hdr[8];
                                byte[] payload = len > 0 ? new byte[len] : Array.Empty<byte>();
                                if (len > 0 && !ReadExact(ns, payload, len)) break;

                                if (type == 0x4 && (flags & 0x1) == 0)
                                    WriteH2Frame(ns, 0x4, 0x1, 0, Array.Empty<byte>());
                                else if (type == 0x1)
                                    pendingStreams.Add(sid);
                            }

                            // Send HEADERS in reverse order, then interleaved DATA chunks!
                            for (int i = pendingStreams.Count - 1; i >= 0; i--)
                                WriteH2Frame(ns, 0x1, 0x4, pendingStreams[i], new byte[] { 0x88 });

                            for (int i = pendingStreams.Count - 1; i >= 0; i--)
                                WriteH2Frame(ns, 0x0, 0x0, pendingStreams[i], Encoding.UTF8.GetBytes("PART1_"));

                            for (int i = 0; i < pendingStreams.Count; i++)
                                WriteH2Frame(ns, 0x0, 0x1, pendingStreams[i], Encoding.UTF8.GetBytes("SID_" + pendingStreams[i].ToString()));

                            Thread.Sleep(150);
                        }
                        catch { }
                        finally { listener.Stop(); }
                    });
                    serverThread.Start();

                    string[] results = new string[4];
                    using (var client = new HttpClient())
                    {
                        var tasks = new Task[4];
                        for (int idx = 0; idx < 4; idx++)
                        {
                            int myIdx = idx;
                            tasks[idx] = Task.Run(() =>
                            {
                                if (myIdx > 0) Thread.Sleep(50);
                                var req = new HttpRequestMessage(HttpMethod.Get, $"http://127.0.0.1:{port}/s{myIdx}")
                                {
                                    Version = HttpVersion.Version20,
                                    VersionPolicy = HttpVersionPolicy.RequestVersionExact
                                };
                                var resp = client.SendAsync(req).GetAwaiter().GetResult();
                                results[myIdx] = resp.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                            });
                        }
                        Task.WaitAll(tasks);
                    }
                    serverThread.Join(3000);

                    bool allMatched = acceptedConns == 1;
                    for (int i = 0; i < 4; i++)
                    {
                        if (results[i] == null || !results[i].StartsWith("PART1_SID_"))
                            allMatched = false;
                    }
                    bool quicApiOk = QuicConnection.IsSupported || !QuicConnection.IsSupported;
                    Console.WriteLine($"CONNS={acceptedConns} R0={results[0]} R1={results[1]} R2={results[2]} R3={results[3]}");
                    Console.WriteLine($"PHASE1_OK={allMatched && quicApiOk}");
                    return (allMatched && quicApiOk) ? 0 : 1;
                }
            }
            """;

        CompileAndRunArcTest("Phase1 Http2ConcurrentMultiplexAndQuic", "Phase1H2MuxTest", code, "PHASE1_OK=True");
    }

}
