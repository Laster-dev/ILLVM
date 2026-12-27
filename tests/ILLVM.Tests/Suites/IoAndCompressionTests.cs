using System.Diagnostics;
using ILLVM.Tests.Framework;
using static ILLVM.Tests.Framework.TestHarness;

namespace ILLVM.Tests.Suites;

public static class IoAndCompressionTests
{
    [IllvmTest("io", Name = "Module4IOStreamsAndFileSystem", Order = 500)]
    public static void TestModule4IOStreamsAndFileSystem()
    {
        var code = """
            using System;
            using System.IO;
            using System.Text;

            public static class Program
            {
                public static int Main()
                {
                    string root = "illvm_m4_fs_test";
                    string sub = Path.Combine(root, "nested");
                    Directory.CreateDirectory(root);
                    Directory.CreateDirectory(sub);

                    // 1. FileStream 随机读写、Seek、SetLength、ARC 自动关闭
                    string binPath = Path.Combine(root, "data.bin");
                    using (var fs = new FileStream(binPath, FileMode.Create, FileAccess.ReadWrite))
                    {
                        using (var bw = new BinaryWriter(fs, Encoding.UTF8, leaveOpen: true))
                        {
                            bw.Write(123456);
                            bw.Write(3.14159);
                            bw.Write(true);
                            bw.Write("ILLVM-IO");
                        }
                        fs.Seek(0, SeekOrigin.Begin);
                        using (var br = new BinaryReader(fs, Encoding.UTF8, leaveOpen: true))
                        {
                            int a = br.ReadInt32();
                            double b = br.ReadDouble();
                            bool c = br.ReadBoolean();
                            string d = br.ReadString();
                            Console.WriteLine($"Bin={a},{Math.Abs(b - 3.14159) < 1e-5},{c},{d},Len={fs.Length}");
                        }
                    }

                    // 2. StreamWriter / StreamReader + File.WriteAllLines / AppendAllLines / ReadAllLines
                    string txt1 = Path.Combine(root, "a.txt");
                    string txt2 = Path.Combine(sub, "b.txt");
                    File.WriteAllLines(txt1, new string[] { "L1", "L2" });
                    File.AppendAllLines(txt1, new string[] { "L3" });
                    string[] lines = File.ReadAllLines(txt1);

                    using (var sw = new StreamWriter(txt2))
                    {
                        sw.WriteLine("NestedLine1");
                        sw.WriteLine("NestedLine2");
                    }
                    string firstNested;
                    using (var sr = new StreamReader(txt2))
                    {
                        firstNested = sr.ReadLine();
                    }
                    Console.WriteLine($"Text={lines.Length},{lines[0]}|{lines[2]},{firstNested}");

                    // 3. StringWriter / StringReader
                    using var strW = new StringWriter();
                    strW.WriteLine("Alpha");
                    strW.WriteLine("Beta");
                    using var strR = new StringReader(strW.ToString());
                    string r1 = strR.ReadLine();
                    string r2 = strR.ReadLine();
                    Console.WriteLine($"StrRW={r1},{r2}");

                    // 4. Directory 递归枚举 (*.txt) + FileInfo / DirectoryInfo + 递归删除
                    string[] allTxt = Directory.GetFiles(root, "*.txt", SearchOption.AllDirectories);
                    var fi = new FileInfo(binPath);
                    var di = new DirectoryInfo(root);
                    bool infoOk = fi.Exists && fi.Length > 0 && di.Exists && di.GetDirectories().Length == 1;
                    Console.WriteLine($"Dir={allTxt.Length},{infoOk}");

                    Directory.Delete(root, recursive: true);
                    Console.WriteLine($"Cleaned={!Directory.Exists(root)}");
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_m4_io_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Module4IOTest", code);
            var exe = Path.Combine(tempDir, "Module4IOTest.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Module4 IO compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Module4IOTest.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Module4 IO native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Module4 IO zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}");
            Assert("Module4 FileStream + BinaryReader/Writer round-trip", runOut.Contains("Bin=123456,True,True,ILLVM-IO"), runOut);
            Assert("Module4 File.WriteAllLines/ReadAllLines + StreamReader/Writer", runOut.Contains("Text=3,L1|L3,NestedLine1"), runOut);
            Assert("Module4 StringReader/StringWriter", runOut.Contains("StrRW=Alpha,Beta"), runOut);
            Assert("Module4 Directory recursive GetFiles + FileInfo/DirectoryInfo", runOut.Contains("Dir=2,True"), runOut);
            Assert("Module4 Directory.Delete(recursive: true)", runOut.Contains("Cleaned=True"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [IllvmTest("io", Name = "SystemIoChannelsAndVectors", Order = 510)]
    public static void TestSystemIoChannelsAndVectors()
    {
        const string code = """
            using System;
            using System.Collections.Frozen;
            using System.Collections.Generic;
            using System.Collections.Immutable;
            using System.Diagnostics;
            using System.IO;
            using System.IO.MemoryMappedFiles;
            using System.IO.Pipes;
            using System.Numerics;
            using System.Runtime.InteropServices;
            using System.Security.Cryptography;
            using System.Text;
            using System.Threading;
            using System.Threading.Channels;

            public static class TestProgram
            {
                [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
                private static extern int lstrlenW(string lpString);

                private static string s_pipeName;
                private static ManualResetEventSlim s_pipeReady;
                private static string s_pipeReply;
                private static Channel<int> s_chan;

                private static void PipeServerWorker()
                {
                    using var srv = new NamedPipeServerStream(s_pipeName, PipeDirection.InOut, 1);
                    s_pipeReady.Set();
                    srv.WaitForConnection();
                    byte[] buf = new byte[64];
                    int n = srv.Read(buf, 0, buf.Length);
                    string req = Encoding.UTF8.GetString(buf, 0, n);
                    byte[] resp = Encoding.UTF8.GetBytes("ACK:" + req);
                    srv.Write(resp, 0, resp.Length);
                    srv.Flush();
                    srv.Disconnect();
                }

                private static void ChannelProducer()
                {
                    for (int i = 1; i <= 10; i++) s_chan.Writer.Write(i);
                    s_chan.Writer.Complete();
                }

                private static void RunAll()
                {
                    // 1. MemoryMappedFile (CreateNew + OpenExisting)
                    string mmfName = "ILLVM_MMF_" + Environment.ProcessId.ToString();
                    using (var mmf1 = MemoryMappedFile.CreateNew(mmfName, 4096))
                    using (var v1 = mmf1.CreateViewAccessor(0, 4096))
                    {
                        v1.Write(0, 0x12345678);
                        byte[] msg = Encoding.UTF8.GetBytes("MMF-OK");
                        v1.WriteArray(16, msg, 0, msg.Length);

                        using var mmf2 = MemoryMappedFile.OpenExisting(mmfName);
                        using var v2 = mmf2.CreateViewAccessor(0, 4096);
                        int iv = v2.ReadInt32(0);
                        byte[] rbuf = new byte[6];
                        v2.ReadArray(16, rbuf, 0, 6);
                        Console.WriteLine($"MMF={iv == 0x12345678},{Encoding.UTF8.GetString(rbuf)}");
                    }

                    // 2. NamedPipeServerStream + NamedPipeClientStream
                    s_pipeName = "ILLVM_PIPE_" + Environment.ProcessId.ToString();
                    s_pipeReady = new ManualResetEventSlim(false);
                    var pt = new Thread(PipeServerWorker);
                    pt.Start();
                    s_pipeReady.Wait();
                    using (var cli = new NamedPipeClientStream(".", s_pipeName, PipeDirection.InOut))
                    {
                        cli.Connect(5000);
                        byte[] req = Encoding.UTF8.GetBytes("PING");
                        cli.Write(req, 0, req.Length);
                        cli.Flush();
                        byte[] buf = new byte[64];
                        int n = cli.Read(buf, 0, buf.Length);
                        s_pipeReply = Encoding.UTF8.GetString(buf, 0, n);
                    }
                    pt.Join();
                    s_pipeReady.Dispose(); s_pipeReady = null;
                    Console.WriteLine($"PIPE={s_pipeReply}");
                    s_pipeReply = null; s_pipeName = null;

                    // 3. DriveInfo
                    DriveInfo[] drives = DriveInfo.GetDrives();
                    var cDrive = new DriveInfo("C");
                    Console.WriteLine($"DRIVE={drives.Length > 0},{cDrive.IsReady},{cDrive.TotalSize > 0}");

                    // 4. System.Threading.Channels (Bounded Channel)
                    s_chan = Channel.CreateBounded<int>(3);
                    var prod = new Thread(ChannelProducer);
                    prod.Start();
                    int chanSum = 0;
                    while (s_chan.Reader.WaitToRead())
                    {
                        while (s_chan.Reader.TryRead(out int cv)) chanSum += cv;
                    }
                    prod.Join();
                    s_chan = null;
                    Console.WriteLine($"CHAN={chanSum}");

                    // 5. Immutable & Frozen collections
                    var ia = ImmutableArray.Create(1, 2, 3).Add(4);
                    var id = ImmutableDictionary<string, int>.Empty.Add("a", 10).SetItem("b", 20);
                    var fd = id.ToFrozenDictionary();
                    var fs = ia.ToFrozenSet();
                    Console.WriteLine($"IMM={ia.Length},{id["b"]},{fd["a"]},{fs.Contains(4)}");

                    // 6. Vector3 / Matrix4x4 / Quaternion
                    var v = new Vector3(1f, 0f, 0f);
                    var m = Matrix4x4.CreateTranslation(new Vector3(10f, 20f, 30f));
                    var vt = Vector3.Transform(v, m);
                    var cross = Vector3.Cross(Vector3.UnitX, Vector3.UnitY);
                    var q = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0f);
                    Console.WriteLine($"VEC={(int)vt.X},{(int)vt.Y},{(int)vt.Z},{(int)cross.Z},{(int)q.W}");

                    // 7. AesGcm (Encrypt + Decrypt + Tamper detection)
                    byte[] gcmKey = RandomNumberGenerator.GetBytes(32);
                    byte[] nonce = RandomNumberGenerator.GetBytes(12);
                    byte[] aad = Encoding.UTF8.GetBytes("header");
                    byte[] plain = Encoding.UTF8.GetBytes("Authenticated AES-GCM zero-CRT!");
                    byte[] cipher = new byte[plain.Length];
                    byte[] tag = new byte[16];
                    byte[] dec = new byte[plain.Length];
                    bool tamperCaught = false;
                    using (var gcm = new AesGcm(gcmKey, 16))
                    {
                        gcm.Encrypt(nonce, plain, cipher, tag, aad);
                        gcm.Decrypt(nonce, cipher, tag, dec, aad);
                        cipher[0] ^= 0xFF;
                        try { gcm.Decrypt(nonce, cipher, tag, dec, aad); }
                        catch (AuthenticationTagMismatchException) { tamperCaught = true; }
                    }
                    Console.WriteLine($"GCM={Encoding.UTF8.GetString(dec) == "Authenticated AES-GCM zero-CRT!"},{tamperCaught}");

                    // 8. Debug & Win32 P/Invoke UTF-16 Marshaling
                    Debug.Assert(true, "ok");
                    int zh = lstrlenW("中文");
                    int ar = lstrlenW("اَلْعَرَبِيَّةُ");
                    Console.WriteLine($"PINVOKE={zh},{ar}");
                }

                public static int Main()
                {
                    RunAll();
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_SysIoChannelsVecTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "SysIoChannelsVecTest", code);
        var exe = Path.Combine(dir, "SysIoChannelsVecTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("SysIoChannelsVec compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] SysIoChannelsVecTest.exe size = {new FileInfo(exe).Length} bytes");
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("SysIoChannelsVec native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("SysIoChannelsVec zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("SysIoChannelsVec MemoryMappedFile cross-view R/W", rOut.Contains("MMF=True,MMF-OK"), rOut);
        Assert("SysIoChannelsVec NamedPipe duplex IPC", rOut.Contains("PIPE=ACK:PING"), rOut);
        Assert("SysIoChannelsVec DriveInfo Win32 query", rOut.Contains("DRIVE=True,True,True"), rOut);
        Assert("SysIoChannelsVec Bounded Channel<int>", rOut.Contains("CHAN=55"), rOut);
        Assert("SysIoChannelsVec Immutable & Frozen collections", rOut.Contains("IMM=4,20,10,True"), rOut);
        Assert("SysIoChannelsVec Vector3/Matrix4x4/Quaternion", rOut.Contains("VEC=11,20,30,1,1"), rOut);
        Assert("SysIoChannelsVec AesGcm encrypt/decrypt/tamper", rOut.Contains("GCM=True,True"), rOut);
        Assert("SysIoChannelsVec Win32 UTF-16 P/Invoke marshaling", rOut.Contains("PINVOKE=2,15"), rOut);
    }

    [IllvmTest("io", Name = "Wave30MemoryAndStringStreams", Order = 520)]
    public static void TestWave30MemoryAndStringStreams()
    {
        const string code = """
            using System;
            using System.IO;
            using System.Text;

            public static class TestProgram
            {
                private static string Ex(Action a)
                {
                    try { a(); return "ok"; }
                    catch (Exception e) { return e.GetType().Name; }
                }

                public static int Main()
                {
                    byte[] data = new byte[] { 65, 66, 67, 68, 69 };
                    var r = new ReadOnlyMemoryStream(new ReadOnlyMemory<byte>(data, 1, 3));
                    byte[] b = new byte[5];
                    int n = r.Read(b, 0, 5);
                    Console.WriteLine("R=" + n + "," + b[0] + "," + b[1] + "," + b[2] + "," + r.Position + "," + r.ReadByte() + "," + Ex(() => r.WriteByte(1)) + "," + Ex(() => r.Seek(-9, SeekOrigin.Current)));
                    var dst = new MemoryStream();
                    r.Position = 0; r.CopyTo(dst, 2);
                    Console.WriteLine("RC=" + dst.Length + "," + Encoding.UTF8.GetString(dst.ToArray()));

                    byte[] backing = new byte[5];
                    var w = new WritableMemoryStream(new Memory<byte>(backing));
                    w.Write(new byte[] { 65, 66, 67 }, 0, 3);
                    w.Position = 0;
                    byte[] wb = new byte[5];
                    int wn = w.Read(wb, 0, 5);
                    w.SetLength(2);
                    bool w3 = Ex(() => { w.Position = 4; w.Write(new byte[] { 1, 2 }, 0, 2); }) == "NotSupportedException";
                    w.Position = 0; w.SetLength(4); w.Position = 3; w.WriteByte(90);
                    Console.WriteLine("W=" + wn + "," + wb[0] + "," + wb[1] + "," + wb[2] + "," + w3 + "," + backing[3] + "," + w.Length);

                    var ss = new StringStream("héllo", Encoding.UTF8);
                    byte[] sb = new byte[10];
                    int sn = ss.Read(sb, 0, 10);
                    var ss2 = new StringStream(new ReadOnlyMemory<char>(new char[] { 'a', 'b' }), Encoding.UTF8);
                    Console.WriteLine("S=" + sn + "," + sb[0] + "," + sb[1] + "," + sb[2] + "," + ss.Encoding.WebName + "," + Ex(() => ss.Seek(0, SeekOrigin.Begin)) + "," + ss2.ReadByte() + "," + ss2.ReadByte() + "," + ss2.ReadByte());
                    r.Position = 0;
                    Console.WriteLine("A=" + r.ReadAsync(new byte[2], 0, 2).Result);
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_Wave30StreamsTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "Wave30StreamsTest", code);
        var exe = Path.Combine(dir, "Wave30StreamsTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("Wave30MemoryAndStringStreams compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("Wave30MemoryAndStringStreams native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("Wave30MemoryAndStringStreams zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("ReadOnlyMemoryStream read/seek/copy", rOut.Contains("R=3,66,67,68,3,-1,NotSupportedException,IOException") && rOut.Contains("RC=3,BCD"), rOut);
        Assert("WritableMemoryStream fixed capacity read/write/SetLength", rOut.Contains("W=5,65,66,67,True,90,4"), rOut);
        Assert("StringStream UTF-8 encode/read/unsupported seek", rOut.Contains("S=6,104,195,169,utf-8,NotSupportedException,97,98,-1") && rOut.Contains("A=2"), rOut);
    }

}
