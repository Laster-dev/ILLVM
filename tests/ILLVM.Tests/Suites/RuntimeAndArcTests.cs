using System.Diagnostics;
using ILLVM.Tests.Framework;
using static ILLVM.Tests.Framework.TestHarness;

namespace ILLVM.Tests.Suites;

public static class RuntimeAndArcTests
{
    [IllvmTest("runtime", Name = "M5StdLibAndArcZeroLeak", Order = 10)]
    public static void TestM5StdLibAndArcZeroLeak()
    {
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.IO;
            using System.Text;
            using System.Runtime;

            public static class Config
            {
                public static int Magic = 777;
                public static string AppName = "ILLVM-M5-" + Magic.ToString();
            }

            public static class TestProgram
            {
                private static int Classify(int x)
                {
                    switch (x)
                    {
                        case 0: return 10;
                        case 1: return 20;
                        case 2: return 30;
                        default: return -1;
                    }
                }

                private static void RunAll()
                {
                    // .cctor static initializers
                    Console.WriteLine("Config=" + Config.AppName + ":" + Config.Magic.ToString());

                    // switch jump table
                    Console.WriteLine("Switch=" + Classify(2).ToString() + "," + Classify(9).ToString());

                    // Math + int.Parse
                    int parsed = int.Parse(" -42 ");
                    Console.WriteLine("Abs=" + Math.Abs(parsed).ToString() + ",Sqrt=" + ((int)Math.Sqrt(81.0)).ToString());

                    // StringBuilder + String ops
                    StringBuilder sb = new StringBuilder();
                    sb.Append("Hello").Append(", ").Append("World! ").Append(2026);
                    string built = sb.ToString();
                    Console.WriteLine("SB=" + built);
                    Console.WriteLine("Sub=" + built.Substring(7, 5) + ",Has=" + built.Contains("World").ToString() + ",Starts=" + built.StartsWith("Hello").ToString());

                    // 标准 Dictionary<string, int> & Dictionary<int, string> & Dictionary<string, string>
                    Dictionary<string, int> scores = new Dictionary<string, int>();
                    scores["alice"] = 95;
                    scores["bob"] = 88;
                    scores["alice"] = 99;
                    scores.Remove("bob");
                    scores.Add("bob", 88);
                    int aliceScore;
                    scores.TryGetValue("alice", out aliceScore);
                    Console.WriteLine("Map=" + scores.Count.ToString() + "," + aliceScore.ToString() + "," + scores["bob"].ToString());

                    Dictionary<int, string> idNames = new Dictionary<int, string>();
                    idNames[100] = "C#";
                    idNames[200] = "LLVM";
                    Console.WriteLine("IntDict=" + idNames[100] + "+" + idNames[200]);

                    // Pure Win32 File IO
                    string tmpFile = "illvm_test_io.txt";
                    File.WriteAllText(tmpFile, "Line1:" + built);
                    bool exists1 = File.Exists(tmpFile);
                    string readBack = File.ReadAllText(tmpFile);
                    File.Delete(tmpFile);
                    bool exists2 = File.Exists(tmpFile);
                    Console.WriteLine("File=" + exists1.ToString() + "," + exists2.ToString() + "," + readBack);
                }

                public static int Main()
                {
                    RunAll();
                    // Only Config.AppName (1 dynamic string) is alive until Main exits (released in illvm_user_main)
                    Console.WriteLine("LiveBeforeExit=" + Arc.LiveObjectCount().ToString());
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_m5_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "M5Test", code);
            var exe = Path.Combine(tempDir, "M5Test.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("M5 compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] M5Test.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("M5 native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("M5 zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}");
            Assert("M5 .cctor works", runOut.Contains("Config=ILLVM-M5-777:777"), runOut);
            Assert("M5 switch works", runOut.Contains("Switch=30,-1"), runOut);
            Assert("M5 Math + int.Parse works", runOut.Contains("Abs=42,Sqrt=9"), runOut);
            Assert("M5 StringBuilder works", runOut.Contains("SB=Hello, World! 2026"), runOut);
            Assert("M5 String Substring/Contains/StartsWith works", runOut.Contains("Sub=World,Has=True,Starts=True"), runOut);
            Assert("M5 Dictionary<string, int> works", runOut.Contains("Map=2,99,88"), runOut);
            Assert("M5 Dictionary<int, string> works", runOut.Contains("IntDict=C#+LLVM"), runOut);
            Assert("M5 Win32 File IO works", runOut.Contains("File=True,False,Line1:Hello, World! 2026"), runOut);
            Assert("M5 LiveBeforeExit == 1 (static field released on exit)", runOut.Contains("LiveBeforeExit=1"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [IllvmTest("runtime", Name = "Phase4OsIoAndDiagnostics", Order = 20)]
    public static void TestPhase4OsIoAndDiagnostics()
    {
        const string code = """
            using System;
            using System.Diagnostics;
            using System.IO;
            using System.Runtime;

            public static class Phase4Program
            {
                private static void RunAll()
                {
                    // 1. Environment
                    string cwd = Environment.CurrentDirectory;
                    string os = Environment.GetEnvironmentVariable("OS");
                    int cpus = Environment.ProcessorCount;
                    long ticks = Environment.TickCount64;
                    Console.WriteLine($"Env={cwd.Length > 0},{os != null && os.Contains("Windows")},{cpus >= 1},{ticks > 0}");

                    // 2. Path
                    string p = Path.Combine("sub", "data.bin");
                    Console.WriteLine($"Path={p},{Path.GetFileName(p)},{Path.GetFileNameWithoutExtension(p)},{Path.GetExtension(p)},{Path.GetDirectoryName(p)}");

                    // 3. Directory + File (bytes / copy / move / delete)
                    string dir = "p4_sub";
                    Directory.CreateDirectory(dir);
                    bool d1 = Directory.Exists(dir);
                    string f1 = Path.Combine(dir, "a.bin");
                    string f2 = Path.Combine(dir, "b.bin");
                    string f3 = Path.Combine(dir, "c.bin");
                    byte[] payload = new byte[4];
                    payload[0] = 10; payload[1] = 20; payload[2] = 30; payload[3] = 40;
                    File.WriteAllBytes(f1, payload);
                    File.Copy(f1, f2, true);
                    File.Move(f2, f3);
                    byte[] loaded = File.ReadAllBytes(f3);
                    File.Delete(f1);
                    File.Delete(f3);
                    Directory.Delete(dir);
                    bool d2 = Directory.Exists(dir);
                    Console.WriteLine($"DirFile={d1},{d2},{loaded.Length},{loaded[0]},{loaded[3]}");

                    // 4. MemoryStream + using
                    using (MemoryStream ms = new MemoryStream())
                    {
                        ms.Write(payload, 0, 4);
                        ms.WriteByte(50);
                        ms.Position = 0;
                        byte[] rd = new byte[5];
                        int n = ms.Read(rd, 0, 5);
                        Console.WriteLine($"MS={n},{ms.Length},{rd[4]}");
                    }

                    // 5. Stopwatch + Process.Run + Debug.Assert
                    Stopwatch sw = Stopwatch.StartNew();
                    int acc = 0;
                    for (int i = 0; i < 10000; i++) acc = acc + i;
                    sw.Stop();
                    Debug.Assert(acc > 0, "acc must be positive");
                    int procExit = Process.Run("cmd.exe", "/c exit 42");
                    Console.WriteLine($"Diag={sw.ElapsedTicks >= 0},{Stopwatch.Frequency > 0},{procExit}");
                }

                public static int Main()
                {
                    RunAll();
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_p4_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Phase4Test", code);
            var exe = Path.Combine(tempDir, "Phase4Test.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Phase4 compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Phase4Test.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Phase4 native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Phase4 zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}\nSTDOUT:\n{runOut}");
            Assert("Phase4 Environment APIs", runOut.Contains("Env=True,True,True,True"), runOut);
            Assert("Phase4 Path APIs", runOut.Contains("Path=sub\\data.bin,data.bin,data,.bin,sub"), runOut);
            Assert("Phase4 Directory + File bytes/copy/move", runOut.Contains("DirFile=True,False,4,10,40"), runOut);
            Assert("Phase4 MemoryStream + using", runOut.Contains("MS=5,5,50"), runOut);
            Assert("Phase4 Stopwatch + Process.Run(exit 42)", runOut.Contains("Diag=True,True,42"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [IllvmTest("runtime", Name = "Module8EnvironmentAndDiagnostics", Order = 30)]
    public static void TestModule8EnvironmentAndDiagnostics()
    {
        var code = """
            using System;
            using System.Diagnostics;

            public static class Program
            {
                public static int Main()
                {
                    // 1. Environment: MachineName / UserName / ProcessId / ProcessPath / SystemDirectory / CommandLine / Args / TickCount64 / Is64BitProcess
                    string machine = Environment.MachineName;
                    string user = Environment.UserName;
                    int pid = Environment.ProcessId;
                    string procPath = Environment.ProcessPath;
                    string sysDir = Environment.SystemDirectory;
                    string cmdLine = Environment.CommandLine;
                    string[] args = Environment.GetCommandLineArgs();
                    long tick64 = Environment.TickCount64;
                    bool envBasicsOk = !string.IsNullOrEmpty(machine)
                                    && !string.IsNullOrEmpty(user)
                                    && pid > 0
                                    && !string.IsNullOrEmpty(procPath)
                                    && !string.IsNullOrEmpty(sysDir)
                                    && !string.IsNullOrEmpty(cmdLine)
                                    && args.Length >= 1
                                    && Environment.Is64BitProcess
                                    && tick64 > 0;
                    Console.WriteLine($"EnvBasics={envBasicsOk}");

                    // 2. Environment: SetEnvironmentVariable / GetEnvironmentVariable / ExpandEnvironmentVariables / GetFolderPath
                    Environment.SetEnvironmentVariable("ILLVM_M8_TEST", "NATIVE_AOT_OK");
                    string gotVar = Environment.GetEnvironmentVariable("ILLVM_M8_TEST");
                    string expanded = Environment.ExpandEnvironmentVariables("Val=%ILLVM_M8_TEST%!");
                    Environment.SetEnvironmentVariable("ILLVM_M8_TEST", null);
                    string cleared = Environment.GetEnvironmentVariable("ILLVM_M8_TEST");
                    string sysFolder = Environment.GetFolderPath(Environment.SpecialFolder.System);
                    string userFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    bool envVarsOk = gotVar == "NATIVE_AOT_OK"
                                  && expanded == "Val=NATIVE_AOT_OK!"
                                  && cleared == null
                                  && !string.IsNullOrEmpty(sysFolder)
                                  && !string.IsNullOrEmpty(userFolder);
                    Console.WriteLine($"EnvVars={envVarsOk}");

                    // 3. OperatingSystem
                    bool osOk = OperatingSystem.IsWindows()
                             && !OperatingSystem.IsLinux()
                             && !OperatingSystem.IsMacOS()
                             && OperatingSystem.IsOSPlatform("WINDOWS");
                    Console.WriteLine($"OS={osOk}");

                    // 4. Diagnostics: Process + ProcessStartInfo + Stopwatch
                    var sw = Stopwatch.StartNew();
                    using var proc = Process.Start(new ProcessStartInfo("cmd.exe", "/c exit 17"));
                    bool exited = proc.WaitForExit(10000);
                    sw.Stop();
                    bool procOk = proc.Id > 0
                               && exited
                               && proc.HasExited
                               && proc.ExitCode == 17
                               && Stopwatch.IsHighResolution
                               && sw.ElapsedTicks >= 0;
                    Console.WriteLine($"Proc={procOk},Exit={proc.ExitCode}");
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_m8_env_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Module8EnvTest", code);
            var exe = Path.Combine(tempDir, "Module8EnvTest.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Module8 Env+Diagnostics compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Module8EnvTest.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Module8 Env+Diagnostics native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Module8 Env+Diagnostics zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}");
            Assert("Module8 Environment basics (MachineName/UserName/PID/Path/Args/Tick64)", runOut.Contains("EnvBasics=True"), runOut);
            Assert("Module8 Environment vars (Set/Get/Expand/SpecialFolder)", runOut.Contains("EnvVars=True"), runOut);
            Assert("Module8 OperatingSystem.IsWindows()", runOut.Contains("OS=True"), runOut);
            Assert("Module8 Process + ProcessStartInfo + Stopwatch", runOut.Contains("Proc=True,Exit=17"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [IllvmTest("runtime", Name = "SwarmRuntimeArcAndCwsoStress", Order = 40)]
    public static void TestSwarmRuntimeArcAndCwsoStress()
    {
        Console.WriteLine("\n[Test] Swarm Runtime-ARC (TLS Slab Magazine Drain & Concurrent CWSO Layer 3 Stress)");
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.Threading;

            public sealed class SmallBox
            {
                public int A;
                public int B;
                public SmallBox(int a, int b) { A = a; B = b; }
            }

            public sealed class CwsoNode
            {
                public CwsoNode Next;
                public CwsoNode Prev;
                public int Id;
                public string Tag;
                public CwsoNode(int id, string tag) { Id = id; Tag = tag; }
            }

            public static class Program
            {
                public static int Main()
                {
                    // 1. Multi-wave TLS slab magazine fill, cross-thread free & automatic PE TLS exit drain
                    int slabOk = 1;
                    var sharedCross = new SmallBox[64];
                    for (int wave = 0; wave < 8; wave++)
                    {
                        var threads = new Thread[4];
                        int[] waveResults = new int[4];
                        for (int t = 0; t < 4; t++)
                        {
                            int tid = t;
                            int w = wave;
                            threads[t] = new Thread(() =>
                            {
                                var local = new SmallBox[80];
                                long sum = 0;
                                for (int i = 0; i < local.Length; i++)
                                {
                                    local[i] = new SmallBox(w * 100 + tid, i);
                                    sum += local[i].A + local[i].B;
                                }
                                // Cross-thread handoff & overwrite
                                for (int i = 0; i < 16; i++)
                                {
                                    int idx = (tid * 16 + i) & 63;
                                    sharedCross[idx] = new SmallBox(w, idx);
                                }
                                // Drop references before thread exit
                                for (int i = 0; i < local.Length; i++) local[i] = null;
                                if (sum <= 0 && w > 0) waveResults[tid] = 0;
                                else waveResults[tid] = 1;
                            });
                            threads[t].Start();
                        }
                        for (int t = 0; t < 4; t++)
                        {
                            threads[t].Join();
                            if (waveResults[t] != 1) slabOk = 0;
                        }
                    }
                    int crossSum = 0;
                    for (int i = 0; i < sharedCross.Length; i++)
                    {
                        if (sharedCross[i] == null || sharedCross[i].A != 7) slabOk = 0;
                        crossSum += sharedCross[i].B;
                        sharedCross[i] = null;
                    }
                    if (crossSum != 63 * 64 / 2) slabOk = 0;

                    // 2. Concurrent CWSO Layer 3 Union-by-Size merge, store_edge race & weak_load race
                    int cwsoOk = 1;
                    var hub = new CwsoNode(0, "hub");
                    var nodes = new CwsoNode[16];
                    var weaks = new WeakReference<CwsoNode>[16];
                    for (int i = 0; i < nodes.Length; i++)
                    {
                        nodes[i] = new CwsoNode(i + 1, "n-" + (i + 1).ToString());
                        weaks[i] = new WeakReference<CwsoNode>(nodes[i]);
                    }

                    var workers = new Thread[4];
                    for (int t = 0; t < 4; t++)
                    {
                        int tid = t;
                        workers[t] = new Thread(() =>
                        {
                            for (int round = 0; round < 50; round++)
                            {
                                for (int i = tid; i < nodes.Length; i += 4)
                                {
                                    var a = nodes[i];
                                    var b = nodes[(i + 1) & 15];
                                    a.Next = b;
                                    b.Prev = a;
                                    hub.Next = a;
                                    if (weaks[(i + round) & 15].TryGetTarget(out var target))
                                    {
                                        if (target.Id < 1) cwsoOk = 0;
                                    }
                                }
                            }
                        });
                        workers[t].Start();
                    }
                    for (int t = 0; t < 4; t++) workers[t].Join();

                    // Break external roots; CWSO group must collect entire cycle deterministically with 0 group leaks
                    for (int i = 0; i < nodes.Length; i++) nodes[i] = null;
                    hub = null;
                    for (int i = 0; i < weaks.Length; i++)
                    {
                        if (weaks[i].TryGetTarget(out _)) cwsoOk = 0;
                    }

                    // 3. Concurrent CWSO cycle churn with weak readers
                    for (int iter = 0; iter < 40; iter++)
                    {
                        var pairA = new CwsoNode(iter, "A");
                        var pairB = new CwsoNode(iter + 1, "B");
                        pairA.Next = pairB;
                        pairB.Prev = pairA;
                        pairB.Next = pairA;
                        pairA.Prev = pairB;
                        var wa = new WeakReference<CwsoNode>(pairA);
                        var wb = new WeakReference<CwsoNode>(pairB);
                        pairA = null;
                        pairB = null;
                        if (wa.TryGetTarget(out _) || wb.TryGetTarget(out _)) cwsoOk = 0;
                    }

                    Console.WriteLine($"SLAB_OK={slabOk} CWSO_OK={cwsoOk}");
                    return (slabOk == 1 && cwsoOk == 1) ? 0 : 1;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_SwarmRuntimeArcCwsoTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "SwarmRuntimeArcCwsoTest", code);
        var exe = Path.Combine(dir, "SwarmRuntimeArcCwsoTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("SwarmRuntimeArcCwso compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;

        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("SwarmRuntimeArcCwso native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("SwarmRuntimeArcCwso zero ARC & CWSO group leaks", !rErr.Contains("MEMORY LEAK") && !rErr.Contains("GROUP LEAK"), $"STDERR:\n{rErr}");
        Assert("SwarmRuntimeArcCwso TLS slab & concurrent CWSO checks pass", rOut.Contains("SLAB_OK=1 CWSO_OK=1"), $"OUT:\n{rOut}\nERR:\n{rErr}");
    }

    [IllvmTest("runtime", Name = "PnseWaveRuntimePalThreading", Order = 50)]
    public static void TestPnseWaveRuntimePalThreading()
    {
        Console.WriteLine("\n[Test] PNSE Wave: Runtime, Win32 PAL, Threading, Text Normalization, IDN, CharUnicodeInfo & Enum");
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.Globalization;
            using System.IO;
            using System.Runtime;
            using System.Runtime.ExceptionServices;
            using System.Runtime.InteropServices;
            using System.Text;
            using System.Threading;
            using System.Threading.Tasks;
            using Microsoft.Win32.SafeHandles;

            [Flags]
            public enum TestPerm : byte
            {
                None = 0,
                Read = 1,
                Write = 2,
                Exec = 4
            }

            public sealed class RecordingSyncContext : SynchronizationContext
            {
                public int PostCount;
                public override void Post(SendOrPostCallback d, object state)
                {
                    Interlocked.Increment(ref PostCount);
                    d(state);
                }
            }

            public sealed class DummySafeHandle : SafeHandle
            {
                public int ReleaseCalls;
                public DummySafeHandle(IntPtr value) : base(IntPtr.Zero, ownsHandle: true)
                {
                    SetHandle(value);
                }
                public override bool IsInvalid => handle == IntPtr.Zero;
                protected override bool ReleaseHandle()
                {
                    Interlocked.Increment(ref ReleaseCalls);
                    return true;
                }
            }

            public static class Program
            {
                private static async Task<bool> RunAsyncChecks()
                {
                    // 1. Task.CurrentId: null outside task, matches task.Id inside task
                    bool currentIdOutsideNull = Task.CurrentId == null;
                    int observedId = -1;
                    Task<int> idTask = null;
                    idTask = Task.Run(() =>
                    {
                        observedId = Task.CurrentId ?? -1;
                        return observedId;
                    });
                    int returnedId = await idTask;
                    bool currentIdOk = currentIdOutsideNull && observedId > 0 && observedId == idTask.Id && returnedId == idTask.Id;

                    // 2. Task.ContinueWith (OnlyOnRanToCompletion / OnlyOnFaulted)
                    int ranOkCount = 0;
                    int ranFaultCount = 0;
                    int skippedOnOk = 0;
                    int skippedOnFault = 0;

                    Task okSrc = Task.Run(() => { });
                    Task okCont = okSrc.ContinueWith(_ => Interlocked.Increment(ref ranOkCount), TaskContinuationOptions.OnlyOnRanToCompletion);
                    Task okFaultCont = okSrc.ContinueWith(_ => Interlocked.Increment(ref skippedOnOk), TaskContinuationOptions.OnlyOnFaulted);
                    await okCont;
                    try { await okFaultCont; } catch (TaskCanceledException) { } catch (OperationCanceledException) { }

                    Task faultSrc = Task.Run(() => { throw new InvalidOperationException("expected-fault"); });
                    Task faultCont = faultSrc.ContinueWith(_ => Interlocked.Increment(ref ranFaultCount), TaskContinuationOptions.OnlyOnFaulted);
                    Task faultOkCont = faultSrc.ContinueWith(_ => Interlocked.Increment(ref skippedOnFault), TaskContinuationOptions.OnlyOnRanToCompletion);
                    await faultCont;
                    try { await faultOkCont; } catch (TaskCanceledException) { } catch (OperationCanceledException) { }

                    bool continueWithOk = ranOkCount == 1 && ranFaultCount == 1 && skippedOnOk == 0 && skippedOnFault == 0 && okFaultCont.IsCanceled && faultOkCont.IsCanceled;

                    // 3. Task.WaitAsync (completion + timeout)
                    var fastTcs = new TaskCompletionSource();
                    _ = Task.Run(() =>
                    {
                        Thread.Sleep(15);
                        fastTcs.SetResult();
                    });
                    await fastTcs.Task.WaitAsync(TimeSpan.FromSeconds(5), TimeProvider.System);
                    bool waitAsyncCompleteOk = fastTcs.Task.IsCompletedSuccessfully && !fastTcs.TrySetResult();

                    var slowTcs = new TaskCompletionSource<string>();
                    bool waitAsyncTimeoutOk = false;
                    try
                    {
                        await ((Task)slowTcs.Task).WaitAsync(TimeSpan.FromMilliseconds(40), TimeProvider.System);
                    }
                    catch (TimeoutException)
                    {
                        waitAsyncTimeoutOk = true;
                    }
                    slowTcs.TrySetResult("done");
                    bool tcsGenericOk = (await slowTcs.Task) == "done" && !slowTcs.TrySetResult("again");

                    // 4. Task.WhenEach (out-of-order completion)
                    var we1 = new TaskCompletionSource<int>();
                    var we2 = new TaskCompletionSource<int>();
                    var we3 = new TaskCompletionSource<int>();
                    _ = Task.Run(() =>
                    {
                        Thread.Sleep(15);
                        we3.SetResult(30);
                        Thread.Sleep(15);
                        we1.SetResult(10);
                        Thread.Sleep(15);
                        we2.SetResult(20);
                    });
                    var order = new List<int>();
                    await foreach (Task<int> finished in Task.WhenEach(we1.Task, we2.Task, we3.Task))
                    {
                        order.Add(await finished);
                    }
                    bool whenEachOk = order.Count == 3 && order[0] == 30 && order[1] == 10 && order[2] == 20;

                    // 5. Task.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing)
                    Task faultedForSuppress = Task.FromException(new InvalidOperationException("suppressed-boom"));
                    bool suppressOk = true;
                    try
                    {
                        await faultedForSuppress.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
                    }
                    catch
                    {
                        suppressOk = false;
                    }
                    suppressOk = suppressOk && faultedForSuppress.IsFaulted;

                    // 6. TaskScheduler.FromCurrentSynchronizationContext()
                    var prevSyncCtx = SynchronizationContext.Current;
                    var customSyncCtx = new RecordingSyncContext();
                    bool syncSchedOk = false;
                    try
                    {
                        SynchronizationContext.SetSynchronizationContext(customSyncCtx);
                        TaskScheduler sched = TaskScheduler.FromCurrentSynchronizationContext();
                        Task<int> scheduled = Task.CompletedTask.ContinueWith(_ => 123, sched);
                        int val = await scheduled;
                        syncSchedOk = val == 123 && Volatile.Read(ref customSyncCtx.PostCount) >= 1;
                    }
                    finally
                    {
                        SynchronizationContext.SetSynchronizationContext(prevSyncCtx);
                    }

                    // 7. PeriodicTimer.WaitForNextTickAsync
                    bool periodicOk;
                    using (var pt = new PeriodicTimer(TimeSpan.FromMilliseconds(15)))
                    {
                        bool tick1 = await pt.WaitForNextTickAsync();
                        bool tick2 = await pt.WaitForNextTickAsync();
                        pt.Dispose();
                        bool tickAfterDispose = await pt.WaitForNextTickAsync();
                        periodicOk = tick1 && tick2 && !tickAfterDispose;
                    }

                    Console.WriteLine($"TASK_ID={currentIdOk} CONT={continueWithOk} WAIT_ASYNC={waitAsyncCompleteOk && waitAsyncTimeoutOk && tcsGenericOk} WHEN_EACH={whenEachOk} SUPPRESS={suppressOk} SYNC_SCHED={syncSchedOk} PERIODIC={periodicOk}");
                    return currentIdOk && continueWithOk && waitAsyncCompleteOk && waitAsyncTimeoutOk && tcsGenericOk && whenEachOk && suppressOk && syncSchedOk && periodicOk;
                }

                public static int Main()
                {
                    bool asyncOk = RunAsyncChecks().GetAwaiter().GetResult();

                    // 8. Timer.ActiveCount + Timer(cb, state, long, long) + Dispose(EventWaitHandle)
                    long activeBefore = Timer.ActiveCount;
                    string callbackPayload = null;
                    using var firedEvt = new ManualResetEvent(false);
                    var timer = new Timer(state =>
                    {
                        callbackPayload = (string)state;
                        firedEvt.Set();
                    }, "timer-long-state", 15L, -1L);
                    long activeDuring = Timer.ActiveCount;
                    bool timerFired = firedEvt.WaitOne(3000);
                    using var disposeNotify = new ManualResetEvent(false);
                    bool disposedNow = timer.Dispose(disposeNotify);
                    bool disposeSignaled = disposeNotify.WaitOne(2000);
                    long activeAfter = Timer.ActiveCount;
                    bool timerOk = activeDuring >= activeBefore + 1 && timerFired && callbackPayload == "timer-long-state" && disposedNow && disposeSignaled && activeAfter <= activeBefore;
                    Console.WriteLine($"TIMER={timerOk}");

                    // 9. WaitHandle.SafeWaitHandle, WaitAny, WaitAll, SignalAndWait, WaitHandleExtensions
                    using var ev1 = new ManualResetEvent(false);
                    using var ev2 = new ManualResetEvent(false);
                    SafeWaitHandle swh1 = ev1.SafeWaitHandle;
                    SafeWaitHandle extSwh1 = WaitHandleExtensions.GetSafeWaitHandle(ev1);
                    bool safeWaitOk = swh1 != null && !swh1.IsInvalid && extSwh1 != null && swh1.DangerousGetHandle() == extSwh1.DangerousGetHandle();

                    using var evSwap = new ManualResetEvent(false);
                    SafeWaitHandle origSwap = evSwap.GetSafeWaitHandle();
                    evSwap.SetSafeWaitHandle(origSwap);
                    safeWaitOk = safeWaitOk && evSwap.SafeWaitHandle.DangerousGetHandle() == origSwap.DangerousGetHandle();

                    int waitAnyTimeout = WaitHandle.WaitAny(new WaitHandle[] { ev1, ev2 }, 20);
                    ev2.Set();
                    int waitAnyIdx = WaitHandle.WaitAny(new WaitHandle[] { ev1, ev2 }, 1000);
                    bool waitAllBefore = WaitHandle.WaitAll(new WaitHandle[] { ev1, ev2 }, 20);
                    ev1.Set();
                    bool waitAllAfter = WaitHandle.WaitAll(new WaitHandle[] { ev1, ev2 }, 1000);

                    using var sigEvt = new AutoResetEvent(false);
                    using var waitEvt = new AutoResetEvent(true);
                    bool sigAndWait = WaitHandle.SignalAndWait(sigEvt, waitEvt, 1000, false);
                    bool sigWasSet = sigEvt.WaitOne(0);
                    bool waitHandleOk = safeWaitOk && waitAnyTimeout == WaitHandle.WaitTimeout && waitAnyIdx == 1 && !waitAllBefore && waitAllAfter && sigAndWait && sigWasSet;
                    Console.WriteLine($"WAITHANDLE={waitHandleOk}");

                    // 10. SafeHandle.DangerousAddRef / DangerousRelease
                    var dummyHandle = new DummySafeHandle(new IntPtr(0x1234));
                    bool addRefOk = false;
                    dummyHandle.DangerousAddRef(ref addRefOk);
                    dummyHandle.DangerousRelease();
                    bool notReleasedYet = addRefOk && dummyHandle.ReleaseCalls == 0 && !dummyHandle.IsClosed;
                    dummyHandle.Dispose();
                    bool releasedOnDispose = dummyHandle.ReleaseCalls == 1 && dummyHandle.IsClosed;
                    bool addRefAfterDisposeThrew = false;
                    try
                    {
                        bool dummySuccess = false;
                        dummyHandle.DangerousAddRef(ref dummySuccess);
                    }
                    catch (ObjectDisposedException)
                    {
                        addRefAfterDisposeThrew = true;
                    }
                    bool safeHandleOk = notReleasedYet && releasedOnDispose && addRefAfterDisposeThrew;
                    Console.WriteLine($"SAFEHANDLE={safeHandleOk}");

                    // 11. MemoryFailPoint(1) + invalid arg check
                    bool mfpOk = false;
                    using (var mfp = new MemoryFailPoint(1))
                    {
                        mfpOk = mfp != null;
                    }
                    bool mfpInvalidThrew = false;
                    try { using var bad = new MemoryFailPoint(0); }
                    catch (ArgumentOutOfRangeException) { mfpInvalidThrew = true; }
                    mfpOk = mfpOk && mfpInvalidThrew;
                    Console.WriteLine($"MFP={mfpOk}");

                    // 12. ExceptionHandling + ExceptionDispatchInfo.SetRemoteStackTrace
                    string caughtUnhandledMsg = null;
                    ExceptionHandling.SetUnhandledExceptionHandler(ex =>
                    {
                        caughtUnhandledMsg = ex.Message;
                        return true;
                    });
                    ExceptionHandling.RaiseAppDomainUnhandledExceptionEvent(new InvalidOperationException("unhandled-probe"));
                    bool secondHandlerThrew = false;
                    try { ExceptionHandling.SetUnhandledExceptionHandler(_ => false); }
                    catch (InvalidOperationException) { secondHandlerThrew = true; }

                    var remoteEx = new InvalidOperationException("remote-failure");
                    ExceptionDispatchInfo.SetRemoteStackTrace(remoteEx, "   at RemoteNode.Worker.Execute() in Worker.cs:line 42");
                    bool exServicesOk = caughtUnhandledMsg == "unhandled-probe" && secondHandlerThrew && remoteEx.StackTrace != null && remoteEx.StackTrace.Contains("RemoteNode.Worker.Execute()");
                    Console.WriteLine($"EXSVC={exServicesOk}");

                    // 13. Win32 PAL: File.SetCreationTimeUtc/GetCreationTimeUtc, FileInfo.{CreationTimeUtc,LastAccessTimeUtc,Refresh}, SafeFileHandle.CreateAnonymousPipe
                    string tmpPath = Path.Combine(Path.GetTempPath(), "illvm_pal_wave5_" + Guid.NewGuid().ToString("N") + ".tmp");
                    bool filePalOk = false;
                    try
                    {
                        File.WriteAllText(tmpPath, "pal-time-check");
                        var targetCreate = new DateTime(2023, 5, 17, 12, 30, 45, DateTimeKind.Utc);
                        var targetAccess = new DateTime(2024, 6, 18, 8, 15, 20, DateTimeKind.Utc);
                        File.SetCreationTimeUtc(tmpPath, targetCreate);
                        DateTime gotCreate = File.GetCreationTimeUtc(tmpPath);

                        var fi = new FileInfo(tmpPath);
                        DateTime fiCreate = fi.CreationTimeUtc;
                        File.SetLastAccessTimeUtc(tmpPath, targetAccess);
                        fi.Refresh();
                        DateTime fiAccess = fi.LastAccessTimeUtc;

                        filePalOk = gotCreate == targetCreate && fiCreate == targetCreate && fiAccess == targetAccess;
                    }
                    finally
                    {
                        if (File.Exists(tmpPath)) File.Delete(tmpPath);
                    }
                    Console.WriteLine($"FILEPAL={filePalOk}");

                    bool pipeOk = false;
                    SafeFileHandle.CreateAnonymousPipe(out SafeFileHandle readPipe, out SafeFileHandle writePipe);
                    {
                        byte[] sent = Encoding.UTF8.GetBytes("ILLVM-Win32-AnonymousPipe-RoundTrip-2026!");
                        using (var writer = new FileStream(writePipe, FileAccess.Write))
                        {
                            writer.Write(sent, 0, sent.Length);
                        }
                        byte[] received = new byte[sent.Length];
                        using (var reader = new FileStream(readPipe, FileAccess.Read))
                        {
                            int totalRead = 0;
                            while (totalRead < received.Length)
                            {
                                int n = reader.Read(received, totalRead, received.Length - totalRead);
                                if (n <= 0) break;
                                totalRead += n;
                            }
                            pipeOk = totalRead == sent.Length && sent.AsSpan().SequenceEqual(received);
                        }
                    }
                    Console.WriteLine($"PIPE={pipeOk}");

                    // 14. StringNormalizationExtensions (FormC/FormD/FormKC/FormKD)
                    string decomposed = "e\u0301";
                    string composed = "\u00e9";
                    string toC = decomposed.Normalize(NormalizationForm.FormC);
                    string toD = composed.Normalize(NormalizationForm.FormD);
                    string toKC = "\uFB01".Normalize(NormalizationForm.FormKC);
                    string toKD = "\u00B2".Normalize(NormalizationForm.FormKD);
                    bool normOk =
                        toC == composed && toC.IsNormalized(NormalizationForm.FormC) && !decomposed.IsNormalized(NormalizationForm.FormC) &&
                        toD == decomposed && toD.IsNormalized(NormalizationForm.FormD) && !composed.IsNormalized(NormalizationForm.FormD) &&
                        toKC == "fi" && toKC.IsNormalized(NormalizationForm.FormKC) &&
                        toKD == "2" && toKD.IsNormalized(NormalizationForm.FormKD);

                    // 15. IdnMapping.TryGetAscii / TryGetUnicode (RFC 3492)
                    var idn = new IdnMapping();
                    Span<char> asciiBuf = stackalloc char[128];
                    Span<char> unicodeBuf = stackalloc char[128];
                    bool gotAscii = idn.TryGetAscii("m\u00fcnchen.de".AsSpan(), asciiBuf, out int asciiLen);
                    string asciiDomain = asciiBuf.Slice(0, asciiLen).ToString();
                    bool gotUnicode = idn.TryGetUnicode(asciiDomain.AsSpan(), unicodeBuf, out int unicodeLen);
                    string unicodeDomain = unicodeBuf.Slice(0, unicodeLen).ToString();
                    bool idnOk = gotAscii && asciiDomain == "xn--mnchen-3ya.de" && gotUnicode && unicodeDomain == "m\u00fcnchen.de";

                    // 16. CharUnicodeInfo
                    bool unicodeInfoOk =
                        CharUnicodeInfo.GetDecimalDigitValue('5') == 5 && CharUnicodeInfo.GetDigitValue('5') == 5 && CharUnicodeInfo.GetNumericValue('5') == 5.0 &&
                        CharUnicodeInfo.GetDecimalDigitValue('\u0665') == 5 && CharUnicodeInfo.GetDigitValue('\u0665') == 5 && CharUnicodeInfo.GetNumericValue('\u0665') == 5.0 &&
                        CharUnicodeInfo.GetDecimalDigitValue('\uFF17') == 7 && CharUnicodeInfo.GetDigitValue('\uFF17') == 7 && CharUnicodeInfo.GetNumericValue('\uFF17') == 7.0 &&
                        CharUnicodeInfo.GetDecimalDigitValue('\u00BD') == -1 && CharUnicodeInfo.GetDigitValue('\u00BD') == -1 && CharUnicodeInfo.GetNumericValue('\u00BD') == 0.5 &&
                        CharUnicodeInfo.GetDecimalDigitValue('\u2169') == -1 && CharUnicodeInfo.GetDigitValue('\u2169') == -1 && CharUnicodeInfo.GetNumericValue('\u2169') == 10.0;

                    // 17. Enum.{Parse<T>, GetName<T>, TryFormat<T>, GetValuesAsUnderlyingType<T>} including [Flags]
                    TestPerm p1 = Enum.Parse<TestPerm>("Read, Exec");
                    TestPerm p2 = Enum.Parse<TestPerm>("read, write", ignoreCase: true);
                    string wName = Enum.GetName<TestPerm>(TestPerm.Write);
                    Span<char> fmtBuf = stackalloc char[64];
                    bool fmtF = Enum.TryFormat(p1, fmtBuf, out int fmtFLen, "F");
                    string fmtFStr = fmtBuf.Slice(0, fmtFLen).ToString();
                    bool fmtD = Enum.TryFormat(p1, fmtBuf, out int fmtDLen, "D");
                    string fmtDStr = fmtBuf.Slice(0, fmtDLen).ToString();
                    Array underArr = Enum.GetValuesAsUnderlyingType<TestPerm>();
                    bool underOk = underArr is byte[] bArr && bArr.Length == 4 && bArr[0] == 0 && bArr[1] == 1 && bArr[2] == 2 && bArr[3] == 4;
                    bool enumOk = p1 == (TestPerm.Read | TestPerm.Exec) && p2 == (TestPerm.Read | TestPerm.Write) && wName == "Write" && fmtF && fmtFStr == "Read, Exec" && fmtD && fmtDStr == "5" && underOk;

                    Console.WriteLine($"TIMER={timerOk} WAITHANDLE={waitHandleOk} SAFEHANDLE={safeHandleOk} MFP={mfpOk} EXSVC={exServicesOk} FILEPAL={filePalOk} PIPE={pipeOk} NORM={normOk} IDN={idnOk} UNIINFO={unicodeInfoOk} ENUM={enumOk}");
                    bool allOk = asyncOk && timerOk && waitHandleOk && safeHandleOk && mfpOk && exServicesOk && filePalOk && pipeOk && normOk && idnOk && unicodeInfoOk && enumOk;
                    Console.WriteLine($"PNSE_WAVE1_OK={allOk}");
                    return allOk ? 0 : 1;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_PnseWave1Test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(dir, "PnseWave1Test", code);
            var exe = Path.Combine(dir, "PnseWave1Test.exe");
            var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("PnseWaveRuntimePalThreading compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
            if (cCode != 0) return;

            var (rCode, rOut, rErr) = RunProcess(exe, "", workingDir: dir);
            Assert("PnseWaveRuntimePalThreading native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
            Assert("PnseWaveRuntimePalThreading zero ARC & CWSO leaks", !rErr.Contains("MEMORY LEAK") && !rErr.Contains("GROUP LEAK"), $"STDERR:\n{rErr}");
            Assert("PnseWaveRuntimePalThreading all checks pass", rOut.Contains("PNSE_WAVE1_OK=True"), $"OUT:\n{rOut}\nERR:\n{rErr}");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    [IllvmTest("runtime", Name = "WindowsComWinRtAndPnseParity", Order = 280)]
    public static void TestWindowsComWinRtAndPnseParity()
    {
        string code = """
            using System;
            using System.Collections;
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;
            using System.Runtime.InteropServices.Marshalling;
            using System.Runtime.InteropServices.WindowsRuntime;
            using System.Security;
            using System.Security.Cryptography;
            using System.Threading;
            using System.Threading.Tasks;

            public sealed class MyComTarget
            {
                public int Value;
                public MyComTarget(int v) { Value = v; }
            }

            public sealed unsafe class TestComWrappers : ComWrappers
            {
                public static readonly Guid IID_IMyTarget = new Guid("12345678-1234-5678-9ABC-DEF012345678");
                private ComInterfaceEntry _entry;
                private IntPtr* _vtbl;

                public TestComWrappers()
                {
                    GetIUnknownImpl(out IntPtr qi, out IntPtr addRef, out IntPtr release);
                    _vtbl = (IntPtr*)Marshal.AllocCoTaskMem(IntPtr.Size * 3);
                    _vtbl[0] = qi;
                    _vtbl[1] = addRef;
                    _vtbl[2] = release;
                    _entry = new ComInterfaceEntry { IID = IID_IMyTarget, Vtable = (IntPtr)_vtbl };
                }

                public void FreeVtbl()
                {
                    if (_vtbl != null) { Marshal.FreeCoTaskMem((IntPtr)_vtbl); _vtbl = null; }
                }

                protected override ComInterfaceEntry* ComputeVtables(object obj, CreateComInterfaceFlags flags, out int count)
                {
                    if (obj is MyComTarget)
                    {
                        fixed (ComInterfaceEntry* p = &_entry) { count = 1; return p; }
                    }
                    count = 0;
                    return null;
                }

                protected override object CreateObject(IntPtr externalComObject, CreateObjectFlags flags)
                    => new ComObject(externalComObject);

                protected override void ReleaseObjects(IEnumerable objects) { }
            }

            public class Program
            {
                static unsafe bool TestComAndComWrappers()
                {
                    // 1. Real ole32 CoTaskMemAlloc/ReAlloc/Free + oleaut32 BSTR round-trip
                    IntPtr mem = Marshal.AllocCoTaskMem(16);
                    Marshal.WriteInt32(mem, 0x13572468);
                    mem = Marshal.ReAllocCoTaskMem(mem, 64);
                    bool coMemOk = Marshal.ReadInt32(mem) == 0x13572468;
                    Marshal.FreeCoTaskMem(mem);

                    IntPtr bstr = Marshal.StringToBSTR("ILLVM_COM_BSTR_测试");
                    string bstrBack = Marshal.PtrToStringBSTR(bstr);
                    Marshal.ZeroFreeBSTR(bstr);
                    bool bstrOk = bstrBack == "ILLVM_COM_BSTR_测试";

                    // 2. Real ComWrappers CCW + QueryInterface + ComInterfaceDispatch.GetInstance<T> + RCW identity
                    var cw = new TestComWrappers();
                    var target = new MyComTarget(4242);
                    IntPtr pUnk = cw.GetOrCreateComInterfaceForObject(target, CreateComInterfaceFlags.None);
                    bool qiOk = false;
                    bool dispatchOk = false;
                    bool rcwOk = false;
                    try
                    {
                        Guid iid = TestComWrappers.IID_IMyTarget;
                        int hr = Marshal.QueryInterface(pUnk, ref iid, out IntPtr pTarget);
                        qiOk = hr == 0 && pTarget != IntPtr.Zero;
                        if (qiOk)
                        {
                            MyComTarget roundTripped = ComWrappers.ComInterfaceDispatch.GetInstance<MyComTarget>((ComWrappers.ComInterfaceDispatch*)pTarget);
                            dispatchOk = ReferenceEquals(roundTripped, target) && roundTripped.Value == 4242;

                            var rcw1 = (ComObject)cw.GetOrCreateObjectForComInstance(pTarget, CreateObjectFlags.None);
                            var rcw2 = (ComObject)cw.GetOrCreateObjectForComInstance(pUnk, CreateObjectFlags.None);
                            rcwOk = ReferenceEquals(rcw1, rcw2);
                            rcw1.Dispose();
                            Marshal.Release(pTarget);
                        }
                    }
                    finally
                    {
                        Marshal.Release(pUnk);
                        cw.FreeVtbl();
                    }

                    bool hrOk = Marshal.GetExceptionForHR(unchecked((int)0x80004002)) is InvalidCastException;
                    return coMemOk && bstrOk && qiOk && dispatchOk && rcwOk && hrOk;
                }

                static bool TestWinRtActivation()
                {
                    int initHr = WindowsRuntimeMarshal.Initialize(RoInitType.MultiThreaded);
                    bool shouldUninit = initHr >= 0;
                    try
                    {
                        using var hs = new HStringHandle("Windows.Data.Json.JsonObject");
                        bool hstrOk = hs.ToString() == "Windows.Data.Json.JsonObject";

                        // Activate real WinRT Windows.Data.Json.JsonObject via combase.dll RoActivateInstance
                        IntPtr jsonObj = WindowsRuntimeMarshal.ActivateInstance("Windows.Data.Json.JsonObject");
                        bool actOk = jsonObj != IntPtr.Zero;
                        if (actOk)
                        {
                            Guid iidIInspectable = new Guid("AF86E2E0-B12D-4c6a-9C5A-D7AA65101E90");
                            int hrQi = Marshal.QueryInterface(jsonObj, ref iidIInspectable, out IntPtr insp);
                            actOk = hrQi == 0 && insp != IntPtr.Zero;
                            if (insp != IntPtr.Zero) Marshal.Release(insp);
                            Marshal.Release(jsonObj);
                        }
                        return hstrOk && actOk;
                    }
                    finally
                    {
                        if (shouldUninit) WindowsRuntimeMarshal.Uninitialize();
                    }
                }

                static bool TestPnseClosures()
                {
                    // 1. Timer.Dispose(WaitHandle) with Semaphore
                    using var sem = new Semaphore(0, 1);
                    var timer = new Timer(_ => { }, null, 10000, Timeout.Infinite);
                    bool timerOk = timer.Dispose(sem) && sem.WaitOne(1000);

                    // 2. SignatureDescription (SecurityElement + CreateDigest + CreateFormatter/Deformatter)
                    var el = new SecurityElement("SignatureDescription");
                    el.AddChild(new SecurityElement("Digest", "SHA256"));
                    var sd = new SignatureDescription(el);
                    using HashAlgorithm digest = sd.CreateDigest();
                    using var rsa = RSA.Create(2048);
                    var fmt = sd.CreateFormatter(rsa);
                    var def = sd.CreateDeformatter(rsa);
                    bool sigDescOk = digest != null && fmt != null && def != null;

                    // 3. PQC CNG GetKey + CngKey ctors
                    using var mlkem = new MLKemCng(MLKemAlgorithm.MLKem768);
                    CngKey kemKey = mlkem.GetKey();
                    using var mlkem2 = new MLKemCng(kemKey);
                    using var mldsa = new MLDsaCng(MLDsaAlgorithm.MLDsa65);
                    CngKey dsaKey = mldsa.GetKey();
                    using var mldsa2 = new MLDsaCng(dsaKey);
                    using var slh = new SlhDsaCng(SlhDsaAlgorithm.SlhDsaSha2_128s);
                    CngKey slhKey = slh.GetKey();
                    using var slh2 = new SlhDsaCng(slhKey);
                    bool pqcCngOk = kemKey != null && dsaKey != null && slhKey != null && mlkem2 != null && mldsa2 != null && slh2 != null;

                    // 4. AsyncHelpers.UnsafeAwaitAwaiter
                    AsyncHelpers.UnsafeAwaitAwaiter(Task.Delay(10).GetAwaiter());
                    return timerOk && sigDescOk && pqcCngOk;
                }

                public static int Main()
                {
                    bool com = TestComAndComWrappers();
                    bool winrt = TestWinRtActivation();
                    bool pnse = TestPnseClosures();
                    bool all = com && winrt && pnse;
                    Console.WriteLine($"COM={com} WINRT={winrt} PNSE={pnse}");
                    Console.WriteLine($"COM_WINRT_PNSE_OK={all}");
                    return all ? 0 : 1;
                }
            }
            """;

        CompileAndRunArcTest("WindowsComWinRtAndPnseParity", "WinComWinRtTest", code, "COM_WINRT_PNSE_OK=True", allowUnsafe: true);
    }

}
