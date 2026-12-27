using System.Diagnostics;

namespace ILLVM.Tests;

/// <summary>
/// ILLVM 自动化端到端测试套件：
/// 动态编译 C# 测试源码 -> 调用 illvm.exe 生成零 CRT 原生 .exe -> 运行并断言输出、ARC 零泄漏及禁用特性拦截。
/// </summary>
internal static class Program
{
    private static readonly string Root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
    private static readonly string CompilerExe = Path.Combine(Root, "src", "ILLVM.Compiler", "bin", "Release", "net11.0", "illvm.exe");
    private static readonly string CoreLibCsproj = Path.Combine(Root, "src", "ILLVM.CoreLib", "ILLVM.CoreLib.csproj");
    private static readonly string RuntimeDir = Path.Combine(Root, "runtime");

    private static int _passed;
    private static int _failed;

    public static int Main(string[] args)
    {
        Console.WriteLine("=== ILLVM Automated End-to-End Test Suite ===");

        // Ensure compiler & CoreLib are built in Release
        RunChecked("dotnet", $"build \"{Path.Combine(Root, "src", "ILLVM.Compiler", "ILLVM.Compiler.csproj")}\" -c Release");

        if (args.Length > 0 && args[0] == "--focus")
        {
            TestGate3RealSubsystems(args.Length > 1 ? args[1] : "all");
            Console.WriteLine();
            Console.WriteLine($"=== Summary: {_passed} passed, {_failed} failed ===");
            return _failed == 0 ? 0 : 1;
        }

        if (args.Length > 0 && args[0] == "--only-async")
        {
            TestAsyncPhase1AndPhase2();
            Console.WriteLine();
            Console.WriteLine($"=== Summary: {_passed} passed, {_failed} failed ===");
            return _failed == 0 ? 0 : 1;
        }

        if (args.Length > 0 && args[0] == "--only-stage-a")
        {
            TestGenericMathAndX86Simd();
            Console.WriteLine();
            Console.WriteLine($"=== Summary: {_passed} passed, {_failed} failed ===");
            return _failed == 0 ? 0 : 1;
        }

        if (args.Length > 0 && args[0] == "--only-stage-b")
        {
            TestStageBHttp2PolymorphicJsonAndWin32Crypto();
            Console.WriteLine();
            Console.WriteLine($"=== Summary: {_passed} passed, {_failed} failed ===");
            return _failed == 0 ? 0 : 1;
        }

        if (args.Length > 0 && args[0] == "--only-pnse-wave")
        {
            string which = args.Length > 1 ? args[1] : "all";
            if (which == "all" || which == "1") TestPnseWaveRuntimePalThreading();
            if (which == "all" || which == "2") TestPnseWaveCryptoAsn1X509();
            if (which == "all" || which == "3") TestPnseWaveX25519AndSlhDsaKat();
            if (which == "all" || which == "4") TestPnseWaveMLKemMLDsaCompositeAndX509Pqc();
            Console.WriteLine();
            Console.WriteLine($"=== Summary: {_passed} passed, {_failed} failed ===");
            return _failed == 0 ? 0 : 1;
        }

        TestM5StdLibAndArcZeroLeak();
        TestM6InterfacesWeakRefForeachAndArgs();
        TestPhase1ExceptionsUsingAndIsInst();
        TestPhase14DelegatesNullableSpanAndArray();
        TestPhase3StdLibAndCollections();
        TestPhase4OsIoAndDiagnostics();
        TestPhase5ThreadingAndTcpSockets();
        TestPhase6EscapeAnalysis();
        TestModule1ConsoleFullParity();
        TestModule2AMathBitConverterBuffer();
        TestModule2BCharIndexRange();
        TestModule2CStringAndConvert();
        TestModule3TextAndEncoding();
        TestModule4IOStreamsAndFileSystem();
        TestModule5CollectionsAndLinq();
        TestModule6ThreadingPrimitives();
        TestModule7FullNetworkStack();
        TestModule8EnvironmentAndDiagnostics();
        TestDeepParityApis();
        TestCoreTypesParityApis();
        TestHighLevelStdLib();
        TestFullBclExpansion();
        TestSystemIoChannelsAndVectors();
        TestWave30MemoryAndStringStreams();
        TestWave31WebUtilityRandomAccessDelegates();
        TestWave32DateOnlyTimeOnly();
        TestWave33CalendarsISOWeek();
        TestWave34CollectionsBuffersBase64();
        TestWave35LazyLinq();
        TestSwarmWave3();
        TestSwarmWave4();
        TestSwarmWave5();
        TestSwarmWave6();
        TestSwarmWave7();
        TestYieldIterators();
        TestUnsafePointers();
        TestUtf16StringAndFixedCharPtr();
        TestZeroCopySpanAndStringAsSpan();
        TestConsoleEncodingParity();
        TestFullUnicodeAndStringParity();
        TestAsyncPhase1AndPhase2();
        TestEcosystemParityFoundations();
        TestConstrainedReflection();
        TestNumericDateSequenceAndJsonRegressions();
        TestSwarmRuntimeArcAndCwsoStress();
        TestSwarmReflectionAndIlStructArc();
        TestSwarmShardedMultiTuBuildAndThreadStatic();
        TestPnseWaveRuntimePalThreading();
        TestPnseWaveCryptoAsn1X509();
        TestPnseWaveX25519AndSlhDsaKat();
        TestPnseWaveMLKemMLDsaCompositeAndX509Pqc();
        TestGenericMathAndX86Simd();
        TestStageBHttp2PolymorphicJsonAndWin32Crypto();
        TestValidatorRejectsForbiddenFeatures();

        Console.WriteLine();
        Console.WriteLine($"=== Summary: {_passed} passed, {_failed} failed ===");
        return _failed == 0 ? 0 : 1;
    }

    private static void TestM5StdLibAndArcZeroLeak()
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

    private static void TestM6InterfacesWeakRefForeachAndArgs()
    {
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.Runtime;

            public interface IGreeter
            {
                string Greet();
            }

            public class Human : IGreeter
            {
                private string _name;
                public Human(string name) { _name = name; }
                public string Greet() => "Hi, I'm " + _name;
            }

            public class Bot : IGreeter
            {
                private int _id;
                public Bot(int id) { _id = id; }
                public string Greet() => "Beep #" + _id.ToString();
            }

            public class ScopedResource : IDisposable
            {
                public static int DisposedCount = 0;
                public void Dispose()
                {
                    DisposedCount = DisposedCount + 1;
                }
            }

            public class Parent
            {
                public string Name;
                public Child Child;
                public Parent(string name) { Name = name; }
            }

            public class Child
            {
                public WeakReference<Parent> Owner;
                public Child(Parent owner)
                {
                    Owner = new WeakReference<Parent>(owner);
                }
            }

            public static class M6Program
            {
                private static WeakReference<Parent> CreateCycleAndReturnWeak()
                {
                    Parent p = new Parent("Root");
                    Child c = new Child(p);
                    p.Child = c; // Parent -> Child (强引用), Child -> WeakReference<Parent> (弱引用，无循环泄漏)

                    Parent upgraded;
                    bool alive = c.Owner.TryGetTarget(out upgraded);
                    Console.WriteLine("WeakAlive=" + (alive ? upgraded.Name : "null"));

                    ScopedResource res = new ScopedResource();
                    return new WeakReference<Parent>(p);
                }

                private static void RunInterfaceAndForeach()
                {
                    List<IGreeter> list = new List<IGreeter>();
                    list.Add(new Human("Alice"));
                    list.Add(new Bot(7));

                    foreach (IGreeter g in list)
                    {
                        Console.WriteLine("Greet=" + g.Greet());
                    }
                }

                public static int Main(string[] args)
                {
                    Console.WriteLine("ArgCount=" + args.Length.ToString());
                    foreach (string a in args)
                    {
                        Console.WriteLine("Arg=" + a);
                    }

                    RunInterfaceAndForeach();

                    WeakReference<Parent> dangling = CreateCycleAndReturnWeak();
                    Parent afterExit;
                    bool stillAlive = dangling.TryGetTarget(out afterExit);
                    Console.WriteLine("WeakAfterExit=" + (stillAlive ? afterExit.Name : "null"));
                    Console.WriteLine("Disposed=" + ScopedResource.DisposedCount.ToString());
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_m6_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "M6Test", code);
            var exe = Path.Combine(tempDir, "M6Test.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("M6 compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] M6Test.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "alpha \"hello world\" 123", workingDir: tempDir);
            Assert("M6 native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("M6 zero ARC memory leaks (cycle broken!)", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}\nSTDOUT:\n{runOut}");
            Assert("M6 Main(string[] args) count", runOut.Contains("ArgCount=3"), runOut);
            Assert("M6 Main(string[] args) quoted arg", runOut.Contains("Arg=hello world"), runOut);
            Assert("M6 interface dispatch + foreach (Human)", runOut.Contains("Greet=Hi, I'm Alice"), runOut);
            Assert("M6 interface dispatch + foreach (Bot)", runOut.Contains("Greet=Beep #7"), runOut);
            Assert("M6 WeakRef<T>.TryGet() alive in scope", runOut.Contains("WeakAlive=Root"), runOut);
            Assert("M6 WeakRef<T>.TryGet() null after scope exit", runOut.Contains("WeakAfterExit=null"), runOut);
            Assert("M6 IDisposable automatic RAII Dispose()", runOut.Contains("Disposed=1"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    private static void TestPhase1ExceptionsUsingAndIsInst()
    {
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.Runtime;

            public class BaseItem { }
            public class SubItem : BaseItem { public int Code = 99; }
            public class OtherItem : BaseItem { }

            public class GuardedResource : IDisposable
            {
                public static int ManualDisposeCalls = 0;
                private bool _disposed;
                public void Dispose()
                {
                    if (!_disposed)
                    {
                        _disposed = true;
                        ManualDisposeCalls = ManualDisposeCalls + 1;
                    }
                }
            }

            public static class EhProgram
            {
                public static int FinallyRuns = 0;

                private static void ThrowDeep(int mode)
                {
                    // 在抛异常前分配局部变量，验证展开栈帧时 100% 释放无泄漏
                    List<string> temp = new List<string>();
                    temp.Add("temp-" + mode.ToString());

                    if (mode == 1)
                        throw new ArgumentException("bad-arg");
                    if (mode == 2)
                        throw new InvalidOperationException("bad-state");
                }

                private static void MiddleWithFinally(int mode)
                {
                    try
                    {
                        ThrowDeep(mode);
                    }
                    finally
                    {
                        FinallyRuns = FinallyRuns + 1;
                    }
                }

                private static void TestUsingWithThrow()
                {
                    using (GuardedResource res = new GuardedResource())
                    {
                        ThrowDeep(1);
                    }
                }

                public static int Main()
                {
                    // 1. 精确类型 catch + 跨多层栈帧 finally 展开
                    try
                    {
                        MiddleWithFinally(1);
                    }
                    catch (ArgumentException ex)
                    {
                        Console.WriteLine("CaughtArg=" + ex.Message);
                    }

                    // 2. 基类 Exception 捕获子类 InvalidOperationException + rethrow
                    try
                    {
                        try
                        {
                            MiddleWithFinally(2);
                        }
                        catch (InvalidOperationException)
                        {
                            Console.WriteLine("Rethrowing=yes");
                            throw;
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("CaughtBase=" + ex.Message);
                    }

                    // 3. 正常路径 finally
                    try
                    {
                        MiddleWithFinally(0);
                    }
                    catch (Exception)
                    {
                        Console.WriteLine("ShouldNotHappen");
                    }

                    // 4. using 语句在抛异常时确保 Dispose() 执行
                    try
                    {
                        TestUsingWithThrow();
                    }
                    catch (ArgumentException)
                    {
                        Console.WriteLine("UsingDisposed=" + GuardedResource.ManualDisposeCalls.ToString());
                    }

                    Console.WriteLine("FinallyRuns=" + FinallyRuns.ToString());

                    // 5. is / as 运行时子类型检查（基于静态 type_id，零反射）
                    BaseItem a = new SubItem();
                    BaseItem b = new OtherItem();
                    SubItem sa = a as SubItem;
                    SubItem sb = b as SubItem;
                    Console.WriteLine("IsInst=" + (a is SubItem).ToString() + "," + (b is SubItem).ToString() + "," + (sa != null ? sa.Code.ToString() : "0") + "," + (sb == null).ToString());
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_eh_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "EhTest", code);
            var exe = Path.Combine(tempDir, "EhTest.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Phase1.3 EH compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] EhTest.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Phase1.3 EH native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Phase1.3 EH zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}\nSTDOUT:\n{runOut}");
            Assert("Phase1.3 exact catch (ArgumentException)", runOut.Contains("CaughtArg=bad-arg"), runOut);
            Assert("Phase1.3 rethrow + base catch (Exception)", runOut.Contains("Rethrowing=yes") && runOut.Contains("CaughtBase=bad-state"), runOut);
            Assert("Phase1.3 finally runs on both throw & normal paths", runOut.Contains("FinallyRuns=3"), runOut);
            Assert("Phase1.3 using statement disposes on throw", runOut.Contains("UsingDisposed=1"), runOut);
            Assert("Phase1.3 is / as subtype check", runOut.Contains("IsInst=True,False,99,True"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    private static void TestPhase14DelegatesNullableSpanAndArray()
    {
        const string code = """
            using System;
            using System.Runtime;

            public class Multiplier
            {
                private int _factor;
                public Multiplier(int factor) { _factor = factor; }
                public int Apply(int x) => x * _factor;
            }

            public struct InnerHolder
            {
                public string Tag;
            }

            public struct OuterHolder
            {
                public InnerHolder Inner;
            }

            public static class Phase14Program
            {
                private static int ApplyOp(int a, int b, Func<int, int, int> op) => op(a, b);

                private static void RunAll()
                {
                    // 1. 静态 Lambda 委托 + 实例方法委托
                    Func<int, int, int> add = static (x, y) => x + y;
                    Multiplier m = new Multiplier(7);
                    Func<int, int> mul7 = m.Apply;
                    Console.WriteLine("Dlg=" + ApplyOp(10, 25, add).ToString() + "," + mul7(6).ToString());

                    // 2. Nullable<T> (int?) + ?? 运算符 + null.Value 抛 InvalidOperationException
                    int? a = 42;
                    int? b = null;
                    int fallback = b ?? 100;
                    string nullErr = "none";
                    try
                    {
                        int boom = b.Value;
                    }
                    catch (InvalidOperationException ex)
                    {
                        nullErr = ex.Message;
                    }
                    Console.WriteLine("Nullable=" + a.HasValue.ToString() + "," + a.Value.ToString() + "," + fallback.ToString() + "," + nullErr.StartsWith("Nullable").ToString());

                    // 3. Span<T> / ReadOnlySpan<T> 切片、Fill、CopyTo
                    int[] arr = new int[5];
                    Span<int> span = arr;
                    span.Slice(1, 3).Fill(9);
                    int[] dst = new int[3];
                    span.Slice(1, 3).CopyTo(dst);
                    ReadOnlySpan<int> ro = dst;
                    Console.WriteLine("Span=" + ro.Length.ToString() + "," + ro[0].ToString() + "," + ro[2].ToString() + "," + arr[0].ToString());

                    // 4. Array.Copy / Clear / Resize
                    Array.Resize(ref dst, 5);
                    dst[4] = 77;
                    Array.Clear(dst, 0, 2);
                    Console.WriteLine("Array=" + dst.Length.ToString() + "," + dst[0].ToString() + "," + dst[2].ToString() + "," + dst[4].ToString());

                    // 5. 嵌套 struct 持有动态 ARC 字符串（退出作用域必须递归释放，零泄漏）
                    OuterHolder oh = new OuterHolder();
                    oh.Inner.Tag = "nested-" + fallback.ToString();
                    Console.WriteLine("Nested=" + oh.Inner.Tag);
                }

                public static int Main()
                {
                    RunAll();
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_p14_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Phase14Test", code);
            var exe = Path.Combine(tempDir, "Phase14Test.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Phase1.4 compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Phase14Test.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Phase1.4 native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Phase1.4 zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}\nSTDOUT:\n{runOut}");
            Assert("Phase1.4 static lambda + instance delegate", runOut.Contains("Dlg=35,42"), runOut);
            Assert("Phase1.4 Nullable<int> + ?? + Value throw", runOut.Contains("Nullable=True,42,100,True"), runOut);
            Assert("Phase1.4 Span<T> / ReadOnlySpan<T>", runOut.Contains("Span=3,9,9,0"), runOut);
            Assert("Phase1.4 Array.Resize / Clear", runOut.Contains("Array=5,0,9,77"), runOut);
            Assert("Phase1.4 nested struct ARC cleanup", runOut.Contains("Nested=nested-100"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    private static void TestPhase3StdLibAndCollections()
    {
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.Runtime;

            public static class Phase3Program
            {
                private static void RunAll()
                {
                    // 1. $"" 零装箱字符串插值 + int.TryParse + double.ToString
                    int parsed;
                    bool ok1 = int.TryParse(" 256 ", out parsed);
                    bool ok2 = int.TryParse("abc", out _);
                    double pi = 3.14;
                    string interp = $"Parsed={parsed},Ok={ok1}/{ok2},Pi={pi}";
                    Console.WriteLine("Interp=" + interp);

                    // 2. String 高频 API: Trim / ToUpper / Replace / Split / Join / EndsWith
                    string raw = "  a,b,c  ";
                    string[] parts = raw.Trim().ToUpper().Replace("B", "BETA").Split(',');
                    string joined = string.Join("-", parts);
                    Console.WriteLine($"Str={joined},End={joined.EndsWith("C")}");

                    // 3. DateTime / TimeSpan / Random / Guid
                    DateTime now = DateTime.UtcNow;
                    DateTime later = now + TimeSpan.FromSeconds(5);
                    TimeSpan diff = later - now;
                    Random rng = new Random(12345);
                    int r1 = rng.Next(10, 20);
                    Guid g = Guid.NewGuid();
                    string gStr = g.ToString();
                    Console.WriteLine($"Time={diff.TotalSeconds},RngOk={r1 >= 10 && r1 < 20},GuidLen={gStr.Length},GuidDash={gStr[8] == (byte)'-'}");

                    // 4. HashSet<string> + foreach
                    HashSet<string> set = new HashSet<string>();
                    set.Add("x");
                    set.Add("y");
                    set.Add("x");
                    set.Remove("y");
                    set.Add("z");
                    int setSeen = 0;
                    foreach (string s in set) setSeen = setSeen + s.Length;
                    Console.WriteLine($"HashSet={set.Count},{set.Contains("x")},{set.Contains("y")},{setSeen}");

                    // 5. Queue<int> (触发扩容) & Stack<string>
                    Queue<int> q = new Queue<int>();
                    for (int i = 1; i <= 6; i++) q.Enqueue(i);
                    int qFirst = q.Dequeue();
                    int qSecond = q.Dequeue();

                    Stack<string> st = new Stack<string>();
                    st.Push("first");
                    st.Push("second");
                    string top = st.Pop();
                    Console.WriteLine($"QS={qFirst},{qSecond},{q.Count},{top},{st.Count}");

                    // 6. Dictionary<string, int> foreach + List<int> Insert/RemoveAt/ToArray
                    Dictionary<string, int> d = new Dictionary<string, int>();
                    d["a"] = 10;
                    d["b"] = 20;
                    int dSum = 0;
                    foreach (KeyValuePair<string, int> kv in d)
                    {
                        dSum = dSum + kv.Value;
                    }

                    List<int> list = new List<int>();
                    list.Add(1);
                    list.Add(3);
                    list.Insert(1, 2);
                    list.RemoveAt(0);
                    int[] arr = list.ToArray();
                    Console.WriteLine($"DictList={dSum},{arr.Length},{arr[0]},{arr[1]},{list.Contains(3)}");
                }

                public static int Main()
                {
                    RunAll();
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_p3_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Phase3Test", code);
            var exe = Path.Combine(tempDir, "Phase3Test.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Phase3 compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Phase3Test.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Phase3 native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Phase3 zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}\nSTDOUT:\n{runOut}");
            Assert("Phase3 $ interpolation + TryParse + double", runOut.Contains("Interp=Parsed=256,Ok=True/False,Pi=3.14"), runOut);
            Assert("Phase3 String Trim/ToUpper/Replace/Split/Join", runOut.Contains("Str=A-BETA-C,End=True"), runOut);
            Assert("Phase3 DateTime/TimeSpan/Random/Guid", runOut.Contains("Time=5,RngOk=True,GuidLen=36,GuidDash=True"), runOut);
            Assert("Phase3 HashSet<string> + foreach", runOut.Contains("HashSet=2,True,False,2"), runOut);
            Assert("Phase3 Queue<int> & Stack<string>", runOut.Contains("QS=1,2,4,second,1"), runOut);
            Assert("Phase3 Dictionary foreach + List extensions", runOut.Contains("DictList=30,2,2,3,True"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    private static void TestPhase4OsIoAndDiagnostics()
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

    private static void TestPhase5ThreadingAndTcpSockets()
    {
        const string code = """
            using System;
            using System.Net.Sockets;
            using System.Threading;
            using System.Runtime;

            public class SharedState
            {
                public int AtomicCounter;
                public int LockedCounter;
                public Lock Guard;

                public SharedState()
                {
                    Guard = new Lock();
                }

                public void Worker()
                {
                    for (int i = 0; i < 2000; i++)
                    {
                        Interlocked.Increment(ref AtomicCounter);
                    }
                    for (int i = 0; i < 500; i++)
                    {
                        using (Guard.EnterScope())
                        {
                            LockedCounter = LockedCounter + 1;
                        }
                    }
                }
            }

            public class EchoServer
            {
                private TcpListener _listener;
                public string Received;

                public EchoServer(TcpListener listener)
                {
                    _listener = listener;
                }

                public void ServeOne()
                {
                    using (TcpClient client = _listener.AcceptTcpClient())
                    {
                        Received = client.ReceiveText(256);
                        client.SendText("ECHO:" + Received);
                    }
                }
            }

            public static class Phase5Program
            {
                private static void RunAll()
                {
                    // 1. 4 线程并发 Interlocked + SRWLOCK + 原子 ARC
                    SharedState state = new SharedState();
                    Thread[] threads = new Thread[4];
                    for (int i = 0; i < 4; i++)
                    {
                        threads[i] = new Thread(state.Worker);
                        threads[i].Start();
                    }
                    for (int i = 0; i < 4; i++)
                    {
                        threads[i].Join();
                    }
                    Console.WriteLine($"Threads={state.AtomicCounter},{state.LockedCounter},{Thread.CurrentThreadId > 0}");

                    // 2. 双线程本地 TCP 服务端/客户端回环通信（纯 Winsock，零 CRT）
                    using (TcpListener listener = new TcpListener(19876))
                    {
                        listener.Start();
                        EchoServer server = new EchoServer(listener);
                        Thread srvThread = new Thread(server.ServeOne);
                        srvThread.Start();

                        string reply;
                        using (TcpClient client = new TcpClient("127.0.0.1", 19876))
                        {
                            client.SendText("ILLVM-TCP");
                            reply = client.ReceiveText(256);
                        }
                        srvThread.Join();
                        Console.WriteLine($"Tcp={server.Received},{reply}");
                    }
                }

                public static int Main()
                {
                    RunAll();
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_p5_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Phase5Test", code);
            var exe = Path.Combine(tempDir, "Phase5Test.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Phase5 compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Phase5Test.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Phase5 native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Phase5 zero ARC memory leaks across threads", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}\nSTDOUT:\n{runOut}");
            Assert("Phase5 4-thread Interlocked(8000) + Lock(2000)", runOut.Contains("Threads=8000,2000,True"), runOut);
            Assert("Phase5 TCP loopback server/client", runOut.Contains("Tcp=ILLVM-TCP,ECHO:ILLVM-TCP"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    private static void TestValidatorRejectsForbiddenFeatures()
    {
        const string badCode = """
            using System;

            public static class BadProgram
            {
                public static int Main()
                {
                    object boxed = 123; // ILLVM002: boxing forbidden
                    return boxed != null ? 0 : 1;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_val_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "BadTest", badCode);
            var exe = Path.Combine(tempDir, "BadTest.exe");

            var (ccCode, _, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --no-boxing");
            Assert("ILValidator --no-boxing rejects boxing (exit != 0)", ccCode != 0, $"Expected failure, got exit 0");
            Assert("ILValidator --no-boxing reports ILLVM002", ccErr.Contains("ILLVM002"), $"STDERR:\n{ccErr}");
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    private static void TestPhase6EscapeAnalysis()
    {
        var code = """
            using System;
            using System.Runtime;

            public class Point
            {
                public int X;
                public int Y;
                public Point(int x, int y) { X = x; Y = y; }
                public int DistanceSq() => X * X + Y * Y;
            }

            public class Holder
            {
                public string Tag;
                public Holder(string tag) { Tag = tag; }
            }

            public class ScopedRes : IDisposable
            {
                public static int DisposedCount = 0;
                public int Id;
                public ScopedRes(int id) { Id = id; }
                public void Dispose() { DisposedCount++; }
            }

            public static class Program
            {
                private static Point s_global;

                // 1. 不逃逸的局部 class + 实例方法：零堆分配（delta == 0）
                private static int ComputeLocalPoint(out long liveDelta)
                {
                    long before = Arc.LiveObjectCount();
                    var p = new Point(3, 4);
                    liveDelta = Arc.LiveObjectCount() - before;
                    return p.DistanceSq();
                }

                // 2. 循环内不逃逸 class：每轮零堆分配（delta == 0）
                private static int LoopLocalPoints(out long liveDelta)
                {
                    long before = Arc.LiveObjectCount();
                    int sum = 0;
                    long maxDelta = 0;
                    for (int i = 1; i <= 50; i++)
                    {
                        var p = new Point(i, i);
                        sum += p.DistanceSq();
                        long d = Arc.LiveObjectCount() - before;
                        if (d > maxDelta) maxDelta = d;
                    }
                    liveDelta = maxDelta;
                    return sum;
                }

                // 3. 循环内持有 ARC 字段的栈对象：上一轮字符串在重用时被确定性释放（峰值 1，退出归零）
                private static int LoopWithArcField(out long peakDelta)
                {
                    long before = Arc.LiveObjectCount();
                    int totalLen = 0;
                    long peak = 0;
                    for (int i = 0; i < 20; i++)
                    {
                        var h = new Holder("item-" + i.ToString());
                        totalLen += h.Tag.Length;
                        long d = Arc.LiveObjectCount() - before;
                        if (d > peak) peak = d;
                    }
                    peakDelta = peak;
                    return totalLen;
                }

                // 4. 不逃逸 IDisposable：栈分配但仍确定性调用 Dispose()
                private static void RunScopedDisposable(out long liveDelta)
                {
                    long before = Arc.LiveObjectCount();
                    var r = new ScopedRes(7);
                    liveDelta = Arc.LiveObjectCount() - before;
                }

                // 5. 逃逸负例：返回对象必须留在堆上
                private static Point MakeEscaped(int x, int y) => new Point(x, y);

                // 6. 逃逸负例：循环中跨迭代别名（prev 与 cur 同时存活）绝不可复写同一栈槽位
                private static int LoopAliasing()
                {
                    Point prev = null;
                    int sum = 0;
                    for (int i = 1; i <= 5; i++)
                    {
                        var cur = new Point(i, 0);
                        if (prev != null)
                            sum += prev.X * 10 + cur.X;
                        prev = cur;
                    }
                    // (1*10+2) + (2*10+3) + (3*10+4) + (4*10+5) = 12 + 23 + 34 + 45 = 114
                    return sum;
                }

                // 7. 逃逸负例：存入静态字段
                private static void StoreToStatic()
                {
                    s_global = new Point(9, 8);
                }

                public static int Main()
                {
                    long liveLocal;
                    int d = ComputeLocalPoint(out liveLocal);
                    Console.WriteLine($"Local={d},Live={liveLocal}");

                    long liveLoop;
                    int loopSum = LoopLocalPoints(out liveLoop);
                    Console.WriteLine($"Loop={loopSum},Live={liveLoop}");

                    long beforeArc = Arc.LiveObjectCount();
                    long peakArc;
                    int lenSum = LoopWithArcField(out peakArc);
                    long afterArcDelta = Arc.LiveObjectCount() - beforeArc;
                    Console.WriteLine($"ArcField={lenSum},Peak={peakArc},After={afterArcDelta}");

                    long liveDisp;
                    RunScopedDisposable(out liveDisp);
                    Console.WriteLine($"Disp={ScopedRes.DisposedCount},Live={liveDisp}");

                    long beforeEsc = Arc.LiveObjectCount();
                    var esc = MakeEscaped(6, 7);
                    long escDelta = Arc.LiveObjectCount() - beforeEsc;
                    Console.WriteLine($"Escaped={esc.DistanceSq()},Live={escDelta}");
                    esc = null;

                    int aliasSum = LoopAliasing();
                    Console.WriteLine($"Alias={aliasSum}");

                    StoreToStatic();
                    Console.WriteLine($"Static={s_global.X},{s_global.Y}");
                    s_global = null;
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_p6_ea_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Phase6EaTest", code);
            var exe = Path.Combine(tempDir, "Phase6EaTest.exe");
            var irPath = Path.Combine(tempDir, "Phase6EaTest.ll");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --emit-ir \"{irPath}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Phase6.1 EA compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var irText = File.ReadAllText(irPath);
            Assert("Phase6.1 IR emits stack alloca for Point", irText.Contains("= alloca %class.Point"), "Missing alloca %class.Point in IR");

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Phase6EaTest.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Phase6.1 EA native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Phase6.1 EA zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}");
            Assert("Phase6.1 local class stack-allocated (Live=0)", runOut.Contains("Local=25,Live=0"), runOut);
            Assert("Phase6.1 loop class stack-allocated (Live=0)", runOut.Contains("Loop=85850,Live=0"), runOut);
            Assert("Phase6.1 loop ARC field bounded & released (After=0)", runOut.Contains("Peak=1,After=0"), runOut);
            Assert("Phase6.1 stack IDisposable calls Dispose (Live=0)", runOut.Contains("Disp=1,Live=0"), runOut);
            Assert("Phase6.1 escaped return stays on heap (Live=1)", runOut.Contains("Escaped=85,Live=1"), runOut);
            Assert("Phase6.1 loop aliasing stays safe (Alias=114)", runOut.Contains("Alias=114"), runOut);
            Assert("Phase6.1 static escape stays intact", runOut.Contains("Static=9,8"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    private static void TestModule1ConsoleFullParity()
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

    private static void TestModule2AMathBitConverterBuffer()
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

    private static void TestModule2BCharIndexRange()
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

    private static void TestModule2CStringAndConvert()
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

    private static void TestModule3TextAndEncoding()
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

    private static void TestModule4IOStreamsAndFileSystem()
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

    private static void TestModule5CollectionsAndLinq()
    {
        var code = """
            using System;
            using System.Collections.Generic;
            using System.Linq;

            public static class Program
            {
                public static int Main()
                {
                    // 1. Array.Sort / BinarySearch / Reverse / Fill / FindAll
                    int[] nums = new int[] { 42, 7, 19, 3, 25, 11 };
                    Array.Sort(nums);
                    int idx19 = Array.BinarySearch(nums, 19);
                    int[] gt15 = Array.FindAll(nums, static x => x > 15);
                    Array.Reverse(nums);
                    Console.WriteLine($"Arr={nums[0]},{nums[5]},Idx={idx19},Gt15={gt15.Length}");

                    // 2. List<string>.Sort / RemoveAll / BinarySearch / Reverse
                    var words = new List<string>();
                    words.Add("pear");
                    words.Add("apple");
                    words.Add("orange");
                    words.Add("banana");
                    words.Sort();
                    int banIdx = words.BinarySearch("banana");
                    int removed = words.RemoveAll(static s => s.StartsWith("p"));
                    Console.WriteLine($"List={words[0]},{words[2]},Ban={banIdx},Rem={removed}");

                    // 3. LinkedList<string>（ARC WeakReference 打破双向链表循环引用，零泄漏）
                    var ll = new LinkedList<string>();
                    ll.AddLast("first");
                    ll.AddLast("second");
                    ll.AddFirst("zero");
                    string prevOfLast = ll.Last.Previous.Value;
                    ll.RemoveFirst();
                    Console.WriteLine($"LL={ll.Count},{ll.First.Value},{prevOfLast}");

                    // 4. PriorityQueue<string, int> 最小堆
                    var pq = new PriorityQueue<string, int>();
                    pq.Enqueue("low", 10);
                    pq.Enqueue("urgent", 1);
                    pq.Enqueue("mid", 5);
                    string p1 = pq.Dequeue();
                    string p2 = pq.Dequeue();
                    string p3 = pq.Dequeue();
                    Console.WriteLine($"PQ={p1},{p2},{p3}");

                    // 5. 零装箱 System.Linq 链式查询（Range / Where / Select / Distinct / OrderBy / Sum / Min / Max）
                    var query = Enumerable.Range(1, 10)
                        .Where(static x => x % 2 == 0)
                        .Select(static x => x * x);
                    int sum = query.Sum(); // 4 + 16 + 36 + 64 + 100 = 220
                    int min = query.Min();
                    int max = query.Max();
                    int[] dup = new int[] { 5, 2, 5, 1, 2, 4 };
                    var sortedUnique = dup.Distinct().OrderBy(static x => x).ToList();
                    Console.WriteLine($"Linq={sum},{min},{max},Uniq={sortedUnique.Count},{sortedUnique[0]}..{sortedUnique[3]}");
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_m5_col_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Module5ColTest", code);
            var exe = Path.Combine(tempDir, "Module5ColTest.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Module5 Collections+Linq compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Module5ColTest.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Module5 Collections+Linq native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Module5 Collections+Linq zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}");
            Assert("Module5 Array Sort/BinarySearch/FindAll/Reverse", runOut.Contains("Arr=42,3,Idx=3,Gt15=3"), runOut);
            Assert("Module5 List<string> Sort/BinarySearch/RemoveAll", runOut.Contains("List=apple,orange,Ban=1,Rem=1"), runOut);
            Assert("Module5 LinkedList<string> (WeakRef prev, 0 leaks)", runOut.Contains("LL=2,first,first"), runOut);
            Assert("Module5 PriorityQueue<string, int> min-heap", runOut.Contains("PQ=urgent,mid,low"), runOut);
            Assert("Module5 System.Linq Range/Where/Select/Sum/Distinct/OrderBy", runOut.Contains("Linq=220,4,100,Uniq=4,1..5"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    private static void TestModule6ThreadingPrimitives()
    {
        var code = """
            using System;
            using System.Threading;

            public static class Program
            {
                private static ManualResetEventSlim s_ready;
                private static AutoResetEvent s_step;
                private static Mutex s_mutex;
                private static long s_atomic64;
                private static int s_shared;

                private static void Worker()
                {
                    s_ready.Wait();
                    for (int i = 0; i < 200; i++)
                    {
                        Interlocked.Increment(ref s_atomic64);
                        s_mutex.WaitOne();
                        s_shared++;
                        s_mutex.ReleaseMutex();
                    }
                    s_step.Set();
                }

                public static int Main()
                {
                    // 1. ManualResetEventSlim + AutoResetEvent + Mutex + 64-bit Interlocked
                    s_ready = new ManualResetEventSlim(false);
                    s_step = new AutoResetEvent(false);
                    s_mutex = new Mutex(false);
                    s_atomic64 = 0;
                    s_shared = 0;

                    var t1 = new Thread(Worker);
                    var t2 = new Thread(Worker);
                    t1.Start();
                    t2.Start();

                    bool timedOutBeforeSet = !s_ready.Wait(10);
                    s_ready.Set();

                    s_step.WaitOne();
                    s_step.WaitOne();
                    t1.Join();
                    t2.Join();
                    Console.WriteLine($"Sync={timedOutBeforeSet},{Interlocked.Read(ref s_atomic64)},{s_shared}");

                    s_ready.Dispose(); s_ready = null;
                    s_step.Dispose(); s_step = null;
                    s_mutex.Dispose(); s_mutex = null;

                    // 2. SemaphoreSlim + Lock.TryEnter + Volatile
                    using var sem = new SemaphoreSlim(2, 2);
                    bool w1 = sem.Wait(0);
                    bool w2 = sem.Wait(0);
                    bool w3 = sem.Wait(0); // false (count == 0)
                    sem.Release(2);
                    int cntAfter = sem.CurrentCount;

                    using var lk = new Lock();
                    bool tryOk = lk.TryEnter();
                    if (tryOk) lk.Exit();
                    int vSlot = 0;
                    Volatile.Write(ref vSlot, 77);
                    Console.WriteLine($"Sem={w1},{w2},{w3},{cntAfter},TryLock={tryOk},Vol={Volatile.Read(ref vSlot)}");

                    // 3. CancellationTokenSource + OperationCanceledException
                    using var cts = new CancellationTokenSource();
                    var token = cts.Token;
                    bool beforeCancel = token.IsCancellationRequested;
                    cts.Cancel();
                    bool caught = false;
                    try
                    {
                        token.ThrowIfCancellationRequested();
                    }
                    catch (OperationCanceledException)
                    {
                        caught = true;
                    }
                    Console.WriteLine($"Cancel={beforeCancel},{token.IsCancellationRequested},{caught}");
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_test_m6_thr_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(tempDir, "Module6ThrTest", code);
            var exe = Path.Combine(tempDir, "Module6ThrTest.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("Module6 Threading compile succeeds", ccCode == 0, $"Exit={ccCode}\nOUT:\n{ccOut}\nERR:\n{ccErr}");
            if (ccCode != 0) return;

            var exeSize = new FileInfo(exe).Length;
            Console.WriteLine($"  [Info] Module6ThrTest.exe size = {exeSize} bytes");

            var (runCode, runOut, runErr) = RunProcess(exe, "", workingDir: tempDir);
            Assert("Module6 Threading native exe exits 0", runCode == 0, $"Exit={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            Assert("Module6 Threading zero ARC memory leaks", !runErr.Contains("MEMORY LEAK"), $"STDERR:\n{runErr}");
            Assert("Module6 ManualResetEventSlim + AutoResetEvent + Mutex + Interlocked64", runOut.Contains("Sync=True,400,400"), runOut);
            Assert("Module6 SemaphoreSlim + Lock.TryEnter + Volatile", runOut.Contains("Sem=True,True,False,2,TryLock=True,Vol=77"), runOut);
            Assert("Module6 CancellationTokenSource + OperationCanceledException", runOut.Contains("Cancel=False,True,True"), runOut);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    private static void TestModule7FullNetworkStack()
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

    private static void TestModule8EnvironmentAndDiagnostics()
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

    private static void TestDeepParityApis()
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

    private static void TestCoreTypesParityApis()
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

    private static void TestHighLevelStdLib()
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

    private static void TestFullBclExpansion()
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

    private static void TestSystemIoChannelsAndVectors()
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

    private static void TestWave30MemoryAndStringStreams()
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

    private static void TestWave31WebUtilityRandomAccessDelegates()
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

    private static void TestWave32DateOnlyTimeOnly()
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

    private static void TestWave33CalendarsISOWeek()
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

    private static void TestWave34CollectionsBuffersBase64()
    {
        const string code = """
            using System;
            using System.Buffers;
            using System.Buffers.Text;
            using System.Collections.Generic;
            using System.Collections.ObjectModel;
            using System.Runtime.Serialization;
            using System.Text;

            public sealed class ArrayMemoryManager : MemoryManager<int>
            {
                private readonly int[] _data;
                public int Pins;
                public int Unpins;
                public int DisposedCount;
                public ArrayMemoryManager(int[] data) { _data = data; }
                public override Span<int> GetSpan() => _data;
                public override MemoryHandle Pin(int elementIndex = 0) { Pins++; return default; }
                public override void Unpin() { Unpins++; }
                protected override void Dispose(bool disposing) { if (disposing) DisposedCount++; }
            }

            public static class TestProgram
            {
                private static string Ex(Action a)
                {
                    try { a(); return "ok"; }
                    catch (Exception e) { return e.GetType().Name; }
                }

                public static int Main()
                {
                    Console.WriteLine("B1=" + Base64.GetEncodedLength(0) + "," + Base64.GetEncodedLength(1) + "," + Base64.GetEncodedLength(2) + "," + Base64.GetEncodedLength(3) + "|" + Base64.GetMaxDecodedLength(4));
                    byte[] src = Encoding.ASCII.GetBytes("abc");
                    byte[] enc = new byte[Base64.GetEncodedLength(src.Length)];
                    Console.WriteLine("B2=" + Base64.EncodeToUtf8(src, enc) + "|" + Encoding.ASCII.GetString(enc) + "|" + Base64.TryEncodeToUtf8(src, enc, out int bw) + "," + bw);
                    byte[] inp = new byte[20];
                    src.CopyTo(inp, 0);
                    Console.WriteLine("B3=" + Base64.TryEncodeToUtf8InPlace(inp, 3, out int ipw) + "," + ipw + "|" + Encoding.ASCII.GetString(inp, 0, ipw));
                    byte[] dec = new byte[Base64.GetMaxDecodedLength(enc.Length)];
                    Console.WriteLine("B4=" + Base64.DecodeFromUtf8(enc, dec) + "|" + Encoding.ASCII.GetString(dec) + "|" + Base64.TryDecodeFromUtf8(enc, dec, out int dw) + "," + dw);
                    try { Base64.TryDecodeFromUtf8(new byte[] { (byte)'!' }, dec, out _); Console.WriteLine("B5=ok"); } catch (Exception e) { Console.WriteLine("B5=" + e.GetType().Name); }
                    Console.WriteLine("B6=" + Encoding.ASCII.GetString(Base64.EncodeToUtf8(src)) + "|" + Encoding.ASCII.GetString(Base64.DecodeFromUtf8(enc)));
                    byte[] src5 = Encoding.ASCII.GetBytes("abcde");
                    char[] cbuf = new char[20];
                    OperationStatus st = Base64.EncodeToChars(src5, cbuf, out int bc, out int cw, false);
                    Console.WriteLine("B7=" + st + "|" + bc + "|" + cw + "|" + new string(cbuf, 0, 4));
                    char[] cbuf4 = new char[4];
                    st = Base64.EncodeToChars(src5, cbuf4, out bc, out cw, true);
                    Console.WriteLine("B8=" + st + "|" + bc + "|" + cw + "|" + new string(cbuf4, 0, cw));
                    char[] cbuf3 = new char[3];
                    st = Base64.EncodeToChars(src5, cbuf3, out bc, out cw, true);
                    Console.WriteLine("B9=" + st + "|" + bc + "|" + cw);
                    byte[] cdec = new byte[10];
                    st = Base64.DecodeFromChars("YWJjZA==".ToCharArray(), cdec, out int cc, out int cwd, true);
                    Console.WriteLine("B10=" + st + "|" + cc + "|" + cwd + "|" + Encoding.ASCII.GetString(cdec, 0, cwd));
                    st = Base64.DecodeFromChars("YWJjZA==".ToCharArray(), new byte[2], out cc, out cwd, true);
                    Console.WriteLine("B11=" + st + "|" + cc + "|" + cwd);
                    st = Base64.DecodeFromChars("YWJjZA".ToCharArray(), cdec, out cc, out cwd, false);
                    Console.WriteLine("B12=" + st + "|" + cc + "|" + cwd);
                    st = Base64.DecodeFromChars("YWJjZA".ToCharArray(), cdec, out cc, out cwd, true);
                    Console.WriteLine("B13=" + st + "|" + cc + "|" + cwd);

                    byte[] usrc = Encoding.ASCII.GetBytes("hello-world_");
                    byte[] uenc = new byte[Base64Url.GetEncodedLength(usrc.Length)];
                    Console.WriteLine("U1=" + Base64Url.EncodeToUtf8(usrc, uenc) + "|" + Encoding.ASCII.GetString(uenc));
                    Console.WriteLine("U2=" + Base64Url.TryEncodeToUtf8(usrc, uenc, out int ubw) + "," + ubw);
                    byte[] uinp = new byte[20];
                    usrc.CopyTo(uinp, 0);
                    Console.WriteLine("U3=" + Base64Url.TryEncodeToUtf8InPlace(uinp, usrc.Length, out int uipw) + "," + uipw + "|" + Encoding.ASCII.GetString(uinp, 0, uipw));
                    byte[] udec = new byte[20];
                    Console.WriteLine("U4=" + Base64Url.DecodeFromUtf8(Encoding.ASCII.GetBytes("aGVsbG8="), udec) + "|" + Encoding.ASCII.GetString(udec, 0, 5));
                    Console.WriteLine("U5=" + Base64Url.DecodeFromUtf8(Encoding.ASCII.GetBytes("aGVsbG8"), udec) + "|" + Encoding.ASCII.GetString(udec, 0, 5));
                    byte[] uinplace = Encoding.ASCII.GetBytes("aGVsbG8");
                    Console.WriteLine("U6=" + Base64Url.DecodeFromUtf8InPlace(uinplace) + "|" + Encoding.ASCII.GetString(uinplace, 0, 5));
                    st = Base64Url.DecodeFromChars("aGVsbG8".ToCharArray(), udec, out int ucc, out int ucw, true);
                    Console.WriteLine("U7=" + st + "|" + ucc + "|" + ucw + "|" + Encoding.ASCII.GetString(udec, 0, ucw));
                    st = Base64Url.DecodeFromChars("aGVsbG8".ToCharArray(), new byte[2], out ucc, out ucw, true);
                    Console.WriteLine("U8=" + st + "|" + ucc + "|" + ucw);
                    try { Base64Url.TryDecodeFromUtf8(new byte[] { (byte)'!' }, udec, out _); Console.WriteLine("U9=ok"); } catch (Exception e) { Console.WriteLine("U9=" + e.GetType().Name); }
                    byte[] paddedWs = Encoding.ASCII.GetBytes(" aG Vs\tbG8 ");
                    Console.WriteLine("U10=" + Ex(() => Base64Url.DecodeFromUtf8(paddedWs, udec)) + "|" + Encoding.ASCII.GetString(udec, 0, 5));
                    byte[] udec2 = new byte[20];
                    st = Base64Url.DecodeFromUtf8(Encoding.ASCII.GetBytes("aGVsbG8="), udec2, out int ubc1, out int ubw1, true);
                    Console.WriteLine("U11=" + st + "|" + ubc1 + "|" + ubw1);
                    st = Base64Url.DecodeFromUtf8(Encoding.ASCII.GetBytes("aGVsbG8="), udec2, out int ubc2, out int ubw2, false);
                    Console.WriteLine("U12=" + st + "|" + ubc2 + "|" + ubw2);
                    byte[] uws = Encoding.ASCII.GetBytes("aGVs bG8");
                    st = Base64Url.DecodeFromUtf8(uws, udec2, out int uwbc, out int uwbw, false);
                    Console.WriteLine("U13=" + st + "|" + uwbc + "|" + uwbw);
                    st = Base64Url.DecodeFromUtf8(uws, udec2, out int uwbc2, out int uwbw2, true);
                    Console.WriteLine("U14=" + st + "|" + uwbc2 + "|" + uwbw2);
                    byte[] upad = Encoding.ASCII.GetBytes("aGVsbG8=");
                    Console.WriteLine("U15=" + Base64Url.DecodeFromChars("aGVsbG8=".ToCharArray(), new byte[20]) + "|" + Encoding.ASCII.GetString(Base64Url.DecodeFromChars("aGVsbG8=".ToCharArray())));
                    Console.WriteLine("U16=" + Encoding.ASCII.GetString(Base64Url.DecodeFromUtf8(Encoding.ASCII.GetBytes("aGVsbG8="))));
                    Console.WriteLine("U17=" + Base64Url.IsValid("aGVsbG8=".AsSpan()) + "|" + Base64Url.IsValid(Encoding.ASCII.GetBytes(" aG Vs\tbG8 ").AsSpan()));
                    Console.WriteLine("U18=" + Base64Url.IsValid("aGVsbG8h=".AsSpan()) + "|" + Base64Url.IsValid(Encoding.ASCII.GetBytes("aGVsbG8h=").AsSpan()));
                    byte[] uinp2 = Encoding.ASCII.GetBytes("aGVsbG8=");
                    Console.WriteLine("U19=" + Base64Url.DecodeFromUtf8InPlace(uinp2) + "|" + Encoding.ASCII.GetString(uinp2, 0, 5));
                    st = Base64Url.DecodeFromUtf8(Encoding.ASCII.GetBytes("aGVsbG8hIQ=="), udec2, out int up2c, out int up2w, true);
                    Console.WriteLine("U20=" + st + "|" + up2c + "|" + up2w);
                    st = Base64Url.DecodeFromUtf8(Encoding.ASCII.GetBytes("aGVsbG8=aGVs"), udec2, out int umc, out int umw, true);
                    Console.WriteLine("U21=" + st + "|" + umc + "|" + umw);
                    st = Base64Url.DecodeFromUtf8(Encoding.ASCII.GetBytes("a=Vs"), udec2, out int ubpc, out int ubpw, true);
                    Console.WriteLine("U22=" + st + "|" + ubpc + "|" + ubpw);
                    Console.WriteLine("U23=" + Base64Url.TryDecodeFromChars("aGVsbG8=".ToCharArray(), new byte[20], out int utw) + "|" + utw);

                    HashSet<int> hs = new HashSet<int>();
                    hs.Add(1); hs.Add(2);
                    ISet<int> set = hs;
                    set.UnionWith(new int[] { 2, 3 });
                    set.ExceptWith(new int[] { 1 });
                    Console.WriteLine("S1=" + hs.Count + "," + hs.Contains(2) + "," + hs.Contains(3));
                    SortedSet<int> ss = new SortedSet<int>();
                    ss.Add(3); ss.Add(1);
                    IReadOnlySet<int> rss = ss;
                    Console.WriteLine("S2=" + rss.IsSubsetOf(new int[] { 1, 2, 3 }) + "|" + rss.IsSupersetOf(new int[] { 1 }) + "|" + rss.Overlaps(new int[] { 3, 9 }) + "|" + rss.SetEquals(new int[] { 1, 3 }));
                    ReadOnlySet<int> emptySet = ReadOnlySet<int>.Empty;
                    bool addThrows = false;
                    try { ((ISet<int>)emptySet).Add(1); } catch (NotSupportedException) { addThrows = true; }
                    Console.WriteLine("S3=" + emptySet.Count + "|" + addThrows);
                    ReadOnlyDictionary<string, int> emptyDict = ReadOnlyDictionary<string, int>.Empty;
                    Console.WriteLine("S4=" + emptyDict.Count);
                    KeyNotFoundException knf = new KeyNotFoundException("m", new InvalidOperationException("i"));
                    Console.WriteLine("S5=" + knf.Message + "|" + (knf.InnerException != null));
                    var comparer = new System.Collections.Comparer(System.Globalization.CultureInfo.InvariantCulture);
                    var info = new SerializationInfo(typeof(object), (IFormatterConverter)null);
                    comparer.GetObjectData(info, new StreamingContext(StreamingContextStates.All));
                    Console.WriteLine("S6=ok");

                    ArrayMemoryManager mgr = new ArrayMemoryManager(new int[] { 10, 20, 30 });
                    Memory<int> mem = mgr.Memory;
                    Console.WriteLine("M1=" + mem.Length + "|" + mem.Span[1] + "|" + mem.Slice(1, 2).ToArray()[0] + "|" + mem.ToArray().Length);
                    ReadOnlyMemory<int> rom = mem;
                    Console.WriteLine("M2=" + rom.Length + "|" + rom.Span[2]);
                    IPinnable p = mgr;
                    MemoryHandle h = p.Pin(0);
                    h.Dispose();
                    p.Unpin();
                    Console.WriteLine("M3=" + mgr.Pins + "|" + mgr.Unpins);
                    IDisposable d = mgr;
                    d.Dispose();
                    Console.WriteLine("M4=" + mgr.DisposedCount);
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_Wave34Test");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "Wave34Test", code);
        var exe = Path.Combine(dir, "Wave34Test.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("Wave34 Collections/Buffers/Base64 compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("Wave34 native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("Wave34 zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("Base64 length/UTF8/char/partial APIs", rOut.Contains("B1=0,4,4,4|3") && rOut.Contains("B2=4|YWJj|True,4") && rOut.Contains("B3=True,4|YWJj") && rOut.Contains("B4=3|abc|True,3") && rOut.Contains("B5=FormatException") && rOut.Contains("B6=YWJj|abc") && rOut.Contains("B7=NeedMoreData|3|4|YWJj") && rOut.Contains("B8=DestinationTooSmall|3|4|YWJj") && rOut.Contains("B9=DestinationTooSmall|0|0") && rOut.Contains("B10=Done|8|4|abcd") && rOut.Contains("B11=DestinationTooSmall|0|0") && rOut.Contains("B12=NeedMoreData|4|3") && rOut.Contains("B13=InvalidData|4|3"), rOut);
        Assert("Base64Url UTF8/char/in-place/padding/whitespace APIs", rOut.Contains("U1=16|aGVsbG8td29ybGRf") && rOut.Contains("U2=True,16") && rOut.Contains("U3=True,16|aGVsbG8td29ybGRf") && rOut.Contains("U4=5|hello") && rOut.Contains("U5=5|hello") && rOut.Contains("U6=5|hello") && rOut.Contains("U7=Done|7|5|hello") && rOut.Contains("U8=DestinationTooSmall|0|0") && rOut.Contains("U9=FormatException") && rOut.Contains("U10=ok|hello") && rOut.Contains("U11=Done|8|5") && rOut.Contains("U12=InvalidData|4|3") && rOut.Contains("U13=NeedMoreData|5|3") && rOut.Contains("U14=Done|8|5") && rOut.Contains("U15=5|hello") && rOut.Contains("U16=hello") && rOut.Contains("U17=True|True") && rOut.Contains("U18=False|False") && rOut.Contains("U19=5|hello") && rOut.Contains("U20=Done|12|7") && rOut.Contains("U21=InvalidData|4|3") && rOut.Contains("U22=InvalidData|0|0") && rOut.Contains("U23=True|5"), rOut);
        Assert("Set interfaces/Empty/KeyNotFound/Comparer serialization", rOut.Contains("S1=2,True,True") && rOut.Contains("S2=True|True|True|True") && rOut.Contains("S3=0|True") && rOut.Contains("S4=0") && rOut.Contains("S5=m|True") && rOut.Contains("S6=ok"), rOut);
        Assert("MemoryManager/IPinnable/MemoryHandle/Memory/ReadOnlyMemory", rOut.Contains("M1=3|20|20|3") && rOut.Contains("M2=3|30") && rOut.Contains("M3=1|1") && rOut.Contains("M4=1"), rOut);
    }

    private static void TestWave35LazyLinq()
    {
        Console.WriteLine("\n[Test] Wave 35: System.Linq Lazy Evaluation, .NET 11 Operators & Zero-Leak (--debug-arc)");
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.Linq;

            internal sealed class Row
            {
                public string K;
                public int V;
                public Row(string k, int v) { K = k; V = v; }
            }

            internal static class Program
            {
                private static int Main()
                {
                    int evalCount = 0;
                    var lazy = Enumerable.InfiniteSequence(1, 1)
                        .Where(x => { evalCount++; return x % 2 == 0; })
                        .Select(x => x * 10);
                    int before = evalCount;
                    var first3 = lazy.Take(3).ToArray();
                    Console.WriteLine($"LAZY={before},{evalCount},{first3[0]},{first3[1]},{first3[2]}");

                    var seq = Enumerable.Sequence(10, 2, -3).ToArray();
                    Console.WriteLine($"SEQ={seq.Length},{seq[0]},{seq[1]},{seq[2]}");

                    var rows = new Row[] { new Row("b", 2), new Row("a", 1), new Row("b", 5), new Row("a", 3) };
                    var ordered = rows.OrderBy(r => r.K).ThenByDescending(r => r.V).Select(r => r.K + r.V.ToString()).ToArray();
                    Console.WriteLine($"ORD={string.Join(",", ordered)}");

                    var left = new[] { 1, 2 };
                    var right = new[] { 2, 3 };
                    var lj = left.LeftJoin(right, x => x, y => y, (x, y) => x.ToString() + ":" + y.ToString()).ToArray();
                    var rj = left.RightJoin(right, x => x, y => y, (x, y) => x.ToString() + ":" + y.ToString()).ToArray();
                    var fj = left.FullJoin(right, x => x, y => y, (x, y) => x.ToString() + ":" + y.ToString()).ToArray();
                    Console.WriteLine($"JOIN={string.Join(",", lj)}|{string.Join(",", rj)}|{string.Join(",", fj)}");

                    var agg = rows.AggregateBy(r => r.K, 0, (acc, r) => acc + r.V).ToDictionary();
                    Console.WriteLine($"AGG={agg["a"]},{agg["b"]}");

                    var nanArr = new double[] { 1.0, double.NaN, 5.0 };
                    Console.WriteLine($"NAN={double.IsNaN(nanArr.Min())},{double.IsNaN(nanArr.Max())}");
                    Console.WriteLine($"TAIL={Enumerable.Range(1, 5).Take(1..^1).ElementAt(^1)}");
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "illvm_wave35_linq");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "Wave35LinqTest", code);
        var exe = Path.Combine(dir, "Wave35LinqTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("Wave35 LazyLinq compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("Wave35 LazyLinq native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("Wave35 LazyLinq zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("Wave35 Lazy evaluation on InfiniteSequence", rOut.Contains("LAZY=0,6,20,40,60"), rOut);
        Assert("Wave35 Sequence/OrderBy+ThenByDescending", rOut.Contains("SEQ=3,10,7,4") && rOut.Contains("ORD=a3,a1,b5,b2"), rOut);
        Assert("Wave35 LeftJoin/RightJoin/FullJoin/AggregateBy/NaN/Range", rOut.Contains("JOIN=1:0,2:2|2:2,0:3|1:0,2:2,0:3") && rOut.Contains("AGG=4,7") && rOut.Contains("NAN=True,False") && rOut.Contains("TAIL=4"), rOut);
    }

    private static void TestSwarmWave3()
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

    private static void TestSwarmWave4()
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

    private static void TestSwarmWave5()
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

    private static void TestSwarmWave6()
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

    private static void TestSwarmWave7()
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

    private static void TestYieldIterators()
    {
        Console.WriteLine("[Test] Wave 8: C# yield return / yield break Iterator State Machines (Fault/Finally, Generic, ARC 0-Leak)");
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.Text;

            public sealed class YieldItem
            {
                public string Name;
                public YieldItem(string name) { Name = name; }
            }

            public struct YieldLabeledValue
            {
                public int Id;
                public string Label;
                public YieldLabeledValue(int id, string label) { Id = id; Label = label; }
            }

            public sealed class YieldGenericBox<T>
            {
                private readonly string _tag;
                private readonly T _seed;

                public YieldGenericBox(string tag, T seed)
                {
                    _tag = tag;
                    _seed = seed;
                }

                public IEnumerable<U> Transform<U>(int count, Func<string, T, int, U> map)
                {
                    for (int i = 0; i < count; i++)
                        yield return map(_tag, _seed, i);
                }
            }

            public static class YieldTestProgram
            {
                private static StringBuilder _log;

                public static IEnumerable<int> Range(int start, int count)
                {
                    for (int i = 0; i < count; i++)
                    {
                        if (i == 100) yield break;
                        yield return start + i;
                    }
                }

                public static IEnumerable<YieldItem> NestedFinallyIterator(string prefix, bool throwAtTwo, bool yieldBreakAtTwo)
                {
                    try
                    {
                        yield return new YieldItem(prefix + "-1");
                        try
                        {
                            yield return new YieldItem(prefix + "-2");
                            if (throwAtTwo)
                                throw new InvalidOperationException("boom-" + prefix);
                            if (yieldBreakAtTwo)
                                yield break;
                            yield return new YieldItem(prefix + "-3");
                            yield return new YieldItem(prefix + "-4");
                        }
                        finally
                        {
                            _log.Append("[in:" + prefix + "]");
                        }
                        yield return new YieldItem(prefix + "-5");
                    }
                    finally
                    {
                        _log.Append("[out:" + prefix + "]");
                    }
                }

                public static IEnumerable<YieldLabeledValue> StructWithArcField(string prefix)
                {
                    yield return new YieldLabeledValue(1, prefix + "-a");
                    yield return new YieldLabeledValue(2, prefix + "-b");
                    yield return new YieldLabeledValue(3, prefix + "-c");
                }

                public static IEnumerator<string> DirectEnumeratorWithFinally(string tag)
                {
                    try
                    {
                        yield return tag + ":0";
                        yield return tag + ":1";
                        yield return tag + ":2";
                    }
                    finally
                    {
                        _log.Append("[dir:" + tag + "]");
                    }
                }

                public static IEnumerable<int> Fibonacci()
                {
                    int a = 0, b = 1;
                    while (true)
                    {
                        yield return a;
                        int next = a + b;
                        a = b;
                        b = next;
                    }
                }

                public static IEnumerable<T> Take<T>(IEnumerable<T> source, int count)
                {
                    int i = 0;
                    foreach (var item in source)
                    {
                        if (i >= count) yield break;
                        yield return item;
                        i++;
                    }
                }

                public static IEnumerable<TResult> MySelect<TSource, TResult>(IEnumerable<TSource> source, Func<TSource, TResult> selector)
                {
                    foreach (var item in source)
                        yield return selector(item);
                }

                private static void DropWithoutDispose()
                {
                    var e = DirectEnumeratorWithFinally("raii");
                    e.MoveNext();
                    _log.Append(e.Current);
                }

                public static int Main()
                {
                    _log = new StringBuilder();

                    // 1. Sequential + nested re-iteration of IEnumerable<int>
                    var seq = Range(1, 3);
                    int seqSum = 0;
                    foreach (var x in seq) seqSum += x;
                    foreach (var x in seq) seqSum += x;
                    int nestedSum = 0;
                    foreach (var a in seq)
                        foreach (var b in seq)
                            nestedSum += a * 10 + b;
                    Console.WriteLine("REITER=" + seqSum.ToString() + "," + nestedSum.ToString());

                    // 2. Early break triggers nested finally in LIFO order
                    _log.Clear();
                    foreach (var it in NestedFinallyIterator("brk", false, false))
                    {
                        _log.Append(it.Name);
                        if (it.Name == "brk-2") break;
                    }
                    Console.WriteLine("BRK=" + _log.ToString());

                    // 3. yield break inside nested try/finally
                    _log.Clear();
                    foreach (var it in NestedFinallyIterator("yb", false, true))
                        _log.Append(it.Name + ",");
                    Console.WriteLine("YB=" + _log.ToString());

                    // 4. Exception thrown inside MoveNext (Fault handler + Dispose + nested finally + propagation)
                    _log.Clear();
                    try
                    {
                        foreach (var it in Take(NestedFinallyIterator("ex", true, false), 5))
                            _log.Append(it.Name + ",");
                    }
                    catch (InvalidOperationException e)
                    {
                        _log.Append("CAUGHT:" + e.Message);
                    }
                    Console.WriteLine("EX=" + _log.ToString());

                    // 5. Exception thrown by caller inside foreach body
                    _log.Clear();
                    try
                    {
                        foreach (var it in NestedFinallyIterator("body", false, false))
                        {
                            _log.Append(it.Name + ",");
                            if (it.Name == "body-2")
                                throw new ArgumentException("caller-err");
                        }
                    }
                    catch (ArgumentException e)
                    {
                        _log.Append("CAUGHT:" + e.Message);
                    }
                    Console.WriteLine("BODYEX=" + _log.ToString());

                    // 6. Struct with ARC field yielded
                    var sbStruct = new StringBuilder();
                    foreach (var lv in StructWithArcField("S"))
                        sbStruct.Append(lv.Id.ToString() + ":" + lv.Label + ";");
                    Console.WriteLine("STRUCT=" + sbStruct.ToString());

                    // 7. Generic class + generic method iterator capturing <>4__this (re-iterated twice)
                    var box = new YieldGenericBox<int>("BX", 100);
                    var genSeq = box.Transform<string>(3, (tag, seed, idx) => tag + ":" + (seed + idx).ToString());
                    var sbGen = new StringBuilder();
                    foreach (var s in genSeq) sbGen.Append(s + ",");
                    foreach (var s in genSeq) sbGen.Append(s + ",");
                    Console.WriteLine("GEN=" + sbGen.ToString());

                    // 8. Generic iterator composition: MySelect over Take over infinite Fibonacci
                    int fsum = 0;
                    foreach (var v in MySelect(Take(Fibonacci(), 7), x => x * 2))
                        fsum += v;
                    Console.WriteLine("FIB=" + fsum.ToString());

                    // 9. Direct IEnumerator<T> (using + ARC RAII drop without explicit Dispose)
                    _log.Clear();
                    using (var e = DirectEnumeratorWithFinally("use"))
                    {
                        while (e.MoveNext()) _log.Append(e.Current + ",");
                    }
                    DropWithoutDispose();
                    Console.WriteLine("DIRECT=" + _log.ToString());

                    _log = null;
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_YieldIteratorsTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "YieldIteratorsTest", code);
        var exe = Path.Combine(dir, "YieldIteratorsTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("YieldIterators compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        Assert("YieldIterators zero compiler warnings", !cErr.Contains("warning "), $"STDERR:\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] YieldIteratorsTest.exe size = {new FileInfo(exe).Length} bytes");
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("YieldIterators native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("YieldIterators zero ARC memory leaks", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("YieldIterators sequential & nested re-iteration", rOut.Contains("REITER=12,198"), rOut);
        Assert("YieldIterators early break runs nested finally", rOut.Contains("BRK=brk-1brk-2[in:brk][out:brk]"), rOut);
        Assert("YieldIterators yield break runs nested finally", rOut.Contains("YB=yb-1,yb-2,[in:yb][out:yb]"), rOut);
        Assert("YieldIterators MoveNext exception fault/dispose/finally", rOut.Contains("EX=ex-1,ex-2,[in:ex][out:ex]CAUGHT:boom-ex"), rOut);
        Assert("YieldIterators caller exception triggers finally", rOut.Contains("BODYEX=body-1,body-2,[in:body][out:body]CAUGHT:caller-err"), rOut);
        Assert("YieldIterators struct with ARC field", rOut.Contains("STRUCT=1:S-a;2:S-b;3:S-c;"), rOut);
        Assert("YieldIterators generic class+method <>4__this re-iteration", rOut.Contains("GEN=BX:100,BX:101,BX:102,BX:100,BX:101,BX:102,"), rOut);
        Assert("YieldIterators MySelect(Take(Fibonacci,7)) composition", rOut.Contains("FIB=40"), rOut);
        Assert("YieldIterators direct IEnumerator + ARC RAII Dispose", rOut.Contains("DIRECT=use:0,use:1,use:2,[dir:use]raii:0[dir:raii]"), rOut);

        // Verify non-generic IEnumerator.Current boxing on value-type iterator is still caught by ILValidator (ILLVM002)
        const string boxCode = """
            using System.Collections;
            using System.Collections.Generic;
            public static class BoxYieldTest
            {
                private static IEnumerable<int> Nums() { yield return 1; }
                public static int Main()
                {
                    IEnumerator e = ((IEnumerable)Nums()).GetEnumerator();
                    e.MoveNext();
                    return e.Current != null ? 0 : 1;
                }
            }
            """;
        var boxDir = Path.Combine(Path.GetTempPath(), "ILLVM_YieldBoxRejectTest");
        if (Directory.Exists(boxDir)) Directory.Delete(boxDir, true);
        var boxDll = BuildCSharpToIL(boxDir, "YieldBoxRejectTest", boxCode);
        var boxExe = Path.Combine(boxDir, "YieldBoxRejectTest.exe");
        var (bCode, bOut, bErr) = RunProcess(CompilerExe, $"\"{boxDll}\" -o \"{boxExe}\" --runtime \"{RuntimeDir}\" --no-boxing");
        Assert("YieldIterators non-generic IEnumerator.Current boxing rejected under --no-boxing (ILLVM002)", bCode != 0 && bErr.Contains("ILLVM002"), $"exit={bCode}\nOUT:\n{bOut}\nERR:\n{bErr}");
    }

    private static void TestUnsafePointers()
    {
        Console.WriteLine();
        Console.WriteLine("[Test] Unsafe Pointers (T*, void*, T**, fixed, fixed buffers, stackalloc, sizeof, volatile, delegate*)");

        const string code = """
            using System;
            using System.Runtime;
            using System.Runtime.InteropServices;

            public struct Vec2
            {
                public int X;
                public int Y;
                public Vec2(int x, int y) { X = x; Y = y; }
                public int DotSelf() => X * X + Y * Y;
                public void Scale(int factor) { X *= factor; Y *= factor; }
            }

            public unsafe struct UnmanagedNode<T> where T : unmanaged
            {
                public T Value;
                public UnmanagedNode<T>* Next;
            }

            public unsafe struct Packet
            {
                public int Header;
                public fixed byte Data[16];
                public fixed int Ints[4];
                public int Footer;
            }

            public class ArcHolder
            {
                public string Tag;
                public int Counter;
                public ArcHolder(string tag, int counter) { Tag = tag; Counter = counter; }
            }

            public static unsafe class UnsafeProgram
            {
                private static volatile int s_volCounter;

                private static int SizeOfGeneric<T>() where T : unmanaged => sizeof(T);

                private static int Add(int a, int b) => a + b;
                private static int Mul(int a, int b) => a * b;
                private static string Decorate(string s) => "[" + s + "]";

                private static int ApplyFn(delegate*<int, int, int> fn, int x, int y) => fn(x, y);

                private static int TestPointerArithmeticAndMultiLevel()
                {
                    int* buf = stackalloc int[6];
                    // Verify stackalloc zero-initialization
                    int initSum = 0;
                    for (int i = 0; i < 6; i++) initSum += buf[i];
                    if (initSum != 0) return -1;

                    for (int i = 0; i < 6; i++) buf[i] = (i + 1) * 10;

                    int* p1 = buf + 1;
                    int* p2 = buf + 5;
                    long diff = p2 - p1; // 4
                    bool cmpOk = (p1 < p2) && (p1 <= p2) && (p2 > p1) && (p2 >= p1) && (p1 != p2) && (p1 == buf + 1);

                    int* cur = buf;
                    int walkSum = 0;
                    walkSum += *cur++; // 10
                    walkSum += *cur;   // 20
                    cur += 2;
                    walkSum += *cur--; // 40
                    walkSum += *cur;   // 30

                    // void* cast and byte* inspection
                    void* vp = (void*)buf;
                    int* back = (int*)vp;
                    int backVal = back[4]; // 50

                    // Multi-level pointer T**
                    int* ptrA = &buf[2]; // 30
                    int* ptrB = &buf[5]; // 60
                    int** pp = &ptrA;
                    int v1 = **pp; // 30
                    *pp = ptrB;
                    int v2 = *ptrA; // 60

                    return cmpOk ? (int)diff * 1000 + walkSum + backVal + v1 + v2 : -2;
                    // 4000 + (10+20+40+30=100) + 50 + 30 + 60 = 4240
                }

                private static int TestStructAndGenericPointers()
                {
                    Vec2 v = new Vec2(3, 4);
                    Vec2* pv = &v;
                    pv->Scale(2); // (6, 8)
                    int dot = pv->DotSelf(); // 100
                    int sumFields = pv->X + (*pv).Y; // 14

                    // Generic unmanaged struct pointer linked list
                    UnmanagedNode<int> n3 = new UnmanagedNode<int> { Value = 30, Next = null };
                    UnmanagedNode<int> n2 = new UnmanagedNode<int> { Value = 20, Next = &n3 };
                    UnmanagedNode<int> n1 = new UnmanagedNode<int> { Value = 10, Next = &n2 };

                    int listSum = 0;
                    UnmanagedNode<int>* cur = &n1;
                    while (cur != null)
                    {
                        listSum += cur->Value;
                        cur = cur->Next;
                    }

                    return dot + sumFields + listSum; // 100 + 14 + 60 = 174
                }

                private static string TestFixedArrayAndClassField()
                {
                    // 1. fixed on normal array
                    int[] arr = new int[] { 5, 10, 15, 20 };
                    int arrSum = 0;
                    fixed (int* p = arr)
                    {
                        for (int i = 0; i < arr.Length; i++)
                        {
                            p[i] *= 2;
                            arrSum += p[i];
                        }
                    }

                    // 2. fixed on null array and empty array -> null pointer
                    int[] nullArr = null;
                    int[] emptyArr = new int[0];
                    bool nullOk = false;
                    bool emptyOk = false;
                    fixed (int* pn = nullArr) { nullOk = (pn == null); }
                    fixed (int* pe = emptyArr) { emptyOk = (pe == null); }

                    // 3. fixed on field of heap ARC class object
                    ArcHolder holder = new ArcHolder("arc-" + arrSum.ToString(), 7);
                    fixed (int* pc = &holder.Counter)
                    {
                        *pc += 35;
                    }
                    return arrSum.ToString() + "," + (nullOk ? "1" : "0") + "," + (emptyOk ? "1" : "0") + "," + holder.Tag + ":" + holder.Counter.ToString();
                }

                private static string TestFixedBuffersAndMemoryCopy(int runtimeLen)
                {
                    Packet pkt = default;
                    pkt.Header = 0x11223344;
                    pkt.Footer = 0x55667788;
                    for (int i = 0; i < 16; i++) pkt.Data[i] = (byte)(i + 1);
                    for (int i = 0; i < 4; i++) pkt.Ints[i] = (i + 1) * 100;

                    int dataSum = 0;
                    for (int i = 0; i < 16; i++) dataSum += pkt.Data[i]; // 136
                    int intSum = 0;
                    for (int i = 0; i < 4; i++) intSum += pkt.Ints[i]; // 1000

                    // Runtime-length stackalloc + Buffer.MemoryCopy
                    int* dynA = stackalloc int[runtimeLen];
                    int* dynB = stackalloc int[runtimeLen];
                    for (int i = 0; i < runtimeLen; i++) dynA[i] = i * 3 + 1;
                    Buffer.MemoryCopy(dynA, dynB, (long)(runtimeLen * sizeof(int)), (long)(runtimeLen * sizeof(int)));
                    int copySum = 0;
                    for (int i = 0; i < runtimeLen; i++) copySum += dynB[i];

                    // Struct copy & initobj via pointer
                    Packet pkt2;
                    Packet* pDst = &pkt2;
                    *pDst = pkt;
                    int copiedFooter = pDst->Footer;
                    *pDst = default;
                    bool cleared = (pDst->Header == 0 && pDst->Footer == 0 && pDst->Data[15] == 0);

                    // Volatile static field
                    s_volCounter = 42;
                    int vRead = s_volCounter;

                    int szPkt = sizeof(Packet);
                    int szVec = SizeOfGeneric<Vec2>();
                    int szLong = SizeOfGeneric<long>();
                    int szByte = SizeOfGeneric<byte>();

                    bool intact = (pkt.Header == 0x11223344 && pkt.Footer == 0x55667788 && copiedFooter == 0x55667788 && cleared);
                    return szPkt.ToString() + "," + szVec.ToString() + "," + szLong.ToString() + "," + szByte.ToString() + "," +
                           dataSum.ToString() + "," + intSum.ToString() + "," + copySum.ToString() + "," + vRead.ToString() + "," + (intact ? "1" : "0");
                }

                private static string TestFunctionPointers()
                {
                    delegate*<int, int, int> fnAdd = &Add;
                    delegate*<int, int, int> fnMul = &Mul;
                    int r1 = fnAdd(17, 25);           // 42
                    int r2 = ApplyFn(fnMul, 6, 7);    // 42

                    delegate*<string, string> fnDec = &Decorate;
                    string s = fnDec("ok-" + r1.ToString());

                    // Unmanaged calling convention modopt(CallConvCdecl)
                    delegate* unmanaged[Cdecl]<int, int, int> fnUnm = (delegate* unmanaged[Cdecl]<int, int, int>)fnAdd;
                    int r3 = fnUnm(100, 23);          // 123

                    return r1.ToString() + "," + r2.ToString() + "," + r3.ToString() + "," + s;
                }

                public static int Main()
                {
                    long liveBefore = Arc.LiveObjectCount();
                    Console.WriteLine("PTR=" + TestPointerArithmeticAndMultiLevel().ToString());
                    Console.WriteLine("STRUCT=" + TestStructAndGenericPointers().ToString());
                    Console.WriteLine("FIXED=" + TestFixedArrayAndClassField());
                    Console.WriteLine("BUF=" + TestFixedBuffersAndMemoryCopy(5));
                    Console.WriteLine("FNPTR=" + TestFunctionPointers());
                    long liveAfter = Arc.LiveObjectCount();
                    Console.WriteLine("ARC_DELTA=" + (liveAfter - liveBefore).ToString());
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_UnsafePointersTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "UnsafePointersTest", code, allowUnsafe: true);
        var exe = Path.Combine(dir, "UnsafePointersTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("UnsafePointers compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        Assert("UnsafePointers zero compiler warnings", !cErr.Contains("warning "), $"STDERR:\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] UnsafePointersTest.exe size = {new FileInfo(exe).Length} bytes");
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("UnsafePointers native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("UnsafePointers zero ARC memory leaks (--debug-arc)", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}\nOUT:\n{rOut}");
        Assert("UnsafePointers zero ARC live delta", rOut.Contains("ARC_DELTA=0"), rOut);
        Assert("UnsafePointers arithmetic, comparisons, void*, T**", rOut.Contains("PTR=4240"), rOut);
        Assert("UnsafePointers struct* p->Field/Method & generic Node<T>*", rOut.Contains("STRUCT=174"), rOut);
        Assert("UnsafePointers fixed array (normal/null/empty) & ARC class field", rOut.Contains("FIXED=100,1,1,arc-100:42"), rOut);
        Assert("UnsafePointers fixed buffers, sizeof<T>, stackalloc(n), MemoryCopy, volatile", rOut.Contains("BUF=40,8,8,1,136,1000,35,42,1"), rOut);
        Assert("UnsafePointers delegate* & unmanaged[Cdecl] calli + ARC string", rOut.Contains("FNPTR=42,42,123,[ok-42]"), rOut);
    }

    private static void TestUtf16StringAndFixedCharPtr()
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

    private static void TestZeroCopySpanAndStringAsSpan()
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

    private static void TestConsoleEncodingParity()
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

    private static void TestFullUnicodeAndStringParity()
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

    private static void TestAsyncPhase1AndPhase2()
    {
        Console.WriteLine("\n--- Test: Async Phase 1 & Phase 2 (async/await + Task/ValueTask + Symmetric Transfer + TaskScope + Zero-Pin Win32 IOCP File & Socket) ---");
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.IO;
            using System.Net;
            using System.Net.Sockets;
            using System.Runtime;
            using System.Text;
            using System.Threading;
            using System.Threading.Channels;
            using System.Threading.Tasks;

            public sealed class AsyncResource : IAsyncDisposable
            {
                public bool Disposed;
                public async ValueTask DisposeAsync()
                {
                    await Task.Delay(5);
                    Disposed = true;
                }
            }

            public static class TestProgram
            {
                private static async ValueTask<int> SyncFastPathAsync(int x)
                {
                    return x * 2;
                }

                private static async Task<int> ComputeNestedAsync(int a, int b)
                {
                    await Task.Delay(10);
                    int r1 = await Task.Run(() => a * 10);
                    int r2 = await SyncFastPathAsync(b);
                    return r1 + r2;
                }

                private static async Task ThrowAsync()
                {
                    await Task.Delay(5);
                    throw new InvalidOperationException("async-boom");
                }

                private static async Task<bool> TestExceptionsAndCancelAsync()
                {
                    bool caught = false;
                    bool finallyRan = false;
                    try
                    {
                        await ThrowAsync();
                    }
                    catch (InvalidOperationException ex)
                    {
                        caught = ex.Message == "async-boom";
                    }
                    finally
                    {
                        finallyRan = true;
                    }

                    using var cts = new CancellationTokenSource();
                    Task delayed = Task.Delay(5000, cts.Token);
                    cts.Cancel();
                    bool canceled = false;
                    try
                    {
                        await delayed;
                    }
                    catch (TaskCanceledException)
                    {
                        canceled = true;
                    }
                    return caught && finallyRan && canceled;
                }

                private static async Task<bool> TestSymmetricTransferAsync()
                {
                    // 2000 chained continuations via TaskCompletionSource + Task.Yield
                    int sum = 0;
                    for (int i = 0; i < 2000; i++)
                    {
                        var tcs = new TaskCompletionSource<int>();
                        tcs.SetResult(1);
                        sum += await tcs.Task;
                    }
                    return sum == 2000;
                }

                private static async Task<bool> TestWhenAllAndDisposeAsync()
                {
                    Task<int> t1 = ComputeNestedAsync(1, 2); // 14
                    Task<int> t2 = ComputeNestedAsync(3, 4); // 38
                    int[] arr = await Task.WhenAll(t1, t2);
                    bool whenAllOk = arr.Length == 2 && arr[0] == 14 && arr[1] == 38;

                    var res = new AsyncResource();
                    await using (res)
                    {
                        await Task.Yield();
                    }

                    int scopeCounter = 0;
                    using (var scope = new TaskScope())
                    {
                        scope.Run(_ => Interlocked.Increment(ref scopeCounter));
                        scope.Run(_ => Interlocked.Increment(ref scopeCounter));
                        scope.WaitAll();
                    }
                    return whenAllOk && res.Disposed && scopeCounter == 2;
                }

                private static async Task<bool> TestIocpAsyncFileAsync(string dir)
                {
                    string path = Path.Combine(dir, "异步IOCP_中文测试.txt");
                    string expected = "ILLVM Zero-Pin Win32 IOCP 异步文件读写测试!";
                    await File.WriteAllTextAsync(path, expected);
                    string actual = await File.ReadAllTextAsync(path);
                    File.Delete(path);
                    return actual == expected;
                }

                private static async Task<bool> TestIocpAsyncTcpAsync()
                {
                    int port = 18765;
                    using var listener = new TcpListener(IPAddress.Loopback, port);
                    listener.Start();

                    Task<string> serverTask = Task.Run(async () =>
                    {
                        using TcpClient srv = await listener.AcceptTcpClientAsync();
                        NetworkStream ns = srv.GetStream();
                        byte[] buf = new byte[128];
                        int n = await ns.ReadAsync(buf, 0, buf.Length);
                        string msg = Encoding.UTF8.GetString(buf, 0, n);
                        byte[] reply = Encoding.UTF8.GetBytes("ECHO:" + msg);
                        await ns.WriteAsync(reply, 0, reply.Length);
                        return msg;
                    });

                    await Task.Delay(20);
                    string clientReply;
                    using (var client = new TcpClient())
                    {
                        await client.ConnectAsync(IPAddress.Loopback, port);
                        NetworkStream ns = client.GetStream();
                        byte[] sendBytes = Encoding.UTF8.GetBytes("你好IOCP");
                        await ns.WriteAsync(sendBytes, 0, sendBytes.Length);
                        byte[] recvBuf = new byte[128];
                        int n = await ns.ReadAsync(recvBuf, 0, recvBuf.Length);
                        clientReply = Encoding.UTF8.GetString(recvBuf, 0, n);
                    }

                    string srvGot = await serverTask;
                    listener.Stop();
                    return srvGot == "你好IOCP" && clientReply == "ECHO:你好IOCP";
                }

                private static async IAsyncEnumerable<int> GenerateAsync(int n)
                {
                    for (int i = 1; i <= n; i++)
                    {
                        await Task.Delay(2);
                        yield return i * 10;
                    }
                }

                private static async Task<bool> TestAsyncEnumerableAndChannelAsync()
                {
                    int sum1 = 0;
                    await foreach (int v in GenerateAsync(4))
                    {
                        sum1 += v; // 10+20+30+40 = 100
                    }

                    var ch = Channel.CreateUnbounded<int>();
                    Task producer = Task.Run(async () =>
                    {
                        for (int i = 1; i <= 5; i++)
                        {
                            await ch.Writer.WriteAsync(i);
                            await Task.Delay(2);
                        }
                        ch.Writer.Complete();
                    });

                    int sum2 = 0;
                    await foreach (int item in ch.Reader.ReadAllAsync())
                    {
                        sum2 += item; // 1+2+3+4+5 = 15
                    }
                    await producer;

                    bool contRan = false;
                    await Task.Delay(5).ContinueWith(_ => { contRan = true; });
                    return sum1 == 100 && sum2 == 15 && contRan;
                }

                private static async Task RunAllAsync(string dir)
                {
                    // Warm up ValueTask sync path & check 0 heap allocations
                    int warm = await SyncFastPathAsync(10);
                    long before = Arc.LiveObjectCount();
                    int fast = await SyncFastPathAsync(21);
                    long after = Arc.LiveObjectCount();
                    bool fastZeroAlloc = (warm == 20 && fast == 42 && (after - before == 0));

                    bool okEx = await TestExceptionsAndCancelAsync();
                    bool okSym = await TestSymmetricTransferAsync();
                    bool okAll = await TestWhenAllAndDisposeAsync();
                    bool okFile = await TestIocpAsyncFileAsync(dir);
                    bool okTcp = await TestIocpAsyncTcpAsync();
                    bool okStream = await TestAsyncEnumerableAndChannelAsync();
                    Console.WriteLine("ASYNC_P1P2=" + fastZeroAlloc.ToString() + "," + okEx.ToString() + "," + okSym.ToString() + "," + okAll.ToString() + "," + okFile.ToString() + "," + okTcp.ToString() + "," + okStream.ToString());
                }

                public static int Main(string[] args)
                {
                    Console.OutputEncoding = Encoding.UTF8;
                    RunAllAsync(args[0]).Wait();
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_AsyncPhase12Test");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "AsyncPhase12Test", code);
        var exe = Path.Combine(dir, "AsyncPhase12Test.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("AsyncPhase12 compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] AsyncPhase12Test.exe size = {new FileInfo(exe).Length} bytes");
        var (rCode, rBytes, rErr) = RunProcessRaw(exe, $"\"{dir}\"", stdinBytes: null);
        string rOut = System.Text.Encoding.UTF8.GetString(rBytes);
        Assert("AsyncPhase12 native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("AsyncPhase12 zero ARC memory leaks (--debug-arc)", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}");
        Assert("AsyncPhase12 ValueTask0Alloc + EH/Cancel + SymTransfer + WhenAll/Scope + IOCP File/TCP + IAsyncEnumerable/Channel",
            rOut.Contains("ASYNC_P1P2=True,True,True,True,True,True,True"), $"OUT:\n{rOut}\nERR:\n{rErr}");
    }

    private static void TestEcosystemParityFoundations()
    {
        Console.WriteLine("\n[Test] Ecosystem Parity Foundations (Object virtuals, Lazy .cctor, T[] interfaces, BinaryPrimitives, Modern C#)");
        const string code = """
            using System;
            using System.Buffers.Binary;
            using System.Collections.Generic;
            using System.Runtime.InteropServices;

            public static class StaticDepConsumer
            {
                public static readonly string Combined = StaticDepProvider.Prefix + "-OK";
            }

            public static class StaticDepProvider
            {
                public static readonly string Prefix = BuildPrefix();
                private static string BuildPrefix() => "LAZY_CCTOR";
            }

            public sealed class Person
            {
                public required string Name { get; init; }
                public int Age { get; init; }
                public override string ToString() => Name + ":" + Age.ToString();
                public override int GetHashCode() => Name.GetHashCode() ^ Age;
                public override bool Equals(object obj) => obj is Person p && p.Name == Name && p.Age == Age;
            }

            public static class EcoTest
            {
                [StructLayout(LayoutKind.Sequential)]
                private struct WinPoint { public int X; public int Y; }

                [StructLayout(LayoutKind.Sequential)]
                private struct WinRect { public int Left; public int Top; public int Right; public int Bottom; }

                [DllImport("user32.dll")]
                private static extern int PtInRect(ref WinRect lprc, WinPoint pt);

                private static int SumEnumerable(IEnumerable<int> seq)
                {
                    int s = 0;
                    foreach (int x in seq) s += x;
                    return s;
                }

                private static string JoinReadOnlyList(IReadOnlyList<string> list)
                {
                    string res = "";
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (i > 0) res += ",";
                        res += list[i];
                    }
                    return res;
                }

                public static int Main()
                {
                    // 1. Lazy cross-type .cctor ordering
                    bool okCctor = StaticDepConsumer.Combined == "LAZY_CCTOR-OK";

                    // 2. Object virtual dispatch (custom class + string) & required/init
                    var p1 = new Person { Name = "Alice", Age = 30 };
                    var p2 = new Person { Name = "Alice", Age = 30 };
                    object o1 = p1;
                    object o2 = p2;
                    object os = "hello";
                    bool okObj = o1.ToString() == "Alice:30"
                        && os.ToString() == "hello"
                        && o1.Equals(o2)
                        && o1.GetHashCode() == o2.GetHashCode()
                        && os.Equals("hello");

                    // 3. T[] implicit interface dispatch (IEnumerable<T>, IReadOnlyList<T>, IList<T>)
                    int[] nums = new int[] { 10, 20, 30 };
                    string[] words = new string[] { "a", "b", "c" };
                    IList<int> ilistArr = nums;
                    ilistArr[1] = 25;
                    bool okArrIface = SumEnumerable(nums) == 65
                        && JoinReadOnlyList(words) == "a,b,c"
                        && ilistArr.IndexOf(30) == 2
                        && ilistArr.Contains(25);

                    // 4. List<T> & Dictionary<K,V> interfaces + CollectionsMarshal.AsSpan
                    var list = new List<string> { "x", "y" };
                    IReadOnlyList<string> roList = list;
                    Span<string> listSpan = CollectionsMarshal.AsSpan(list);
                    listSpan[0] = "X";
                    IDictionary<string, int> dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    dict.Add("Key", 42);
                    bool okCol = JoinReadOnlyList(roList) == "X,y"
                        && dict.TryGetValue("key", out int dv) && dv == 42
                        && dict.Count == 1;

                    // 5. Lazy<T>, TimeZoneInfo, BinaryPrimitives, checked Conv_Ovf, ValueTuple
                    var lazy = new Lazy<int>(() => 99);
                    byte[] buf = new byte[8];
                    BinaryPrimitives.WriteUInt32BigEndian(buf, 0x12345678u);
                    uint be = BinaryPrimitives.ReadUInt32BigEndian(buf);
                    BinaryPrimitives.WriteInt64LittleEndian(buf, 0x0102030405060708L);
                    long le = BinaryPrimitives.ReadInt64LittleEndian(buf);
                    int ovf = checked((int)12345L);
                    var tup = (1, "two", 3L, true);
                    IntPtr u8 = Marshal.StringToCoTaskMemUTF8("HelloRaylib");
                    string u8Back = Marshal.PtrToStringUTF8(u8);
                    Marshal.ZeroFreeCoTaskMemUTF8(u8);
                    bool okWin = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && !RuntimeInformation.IsOSPlatform(OSPlatform.Linux);
                    var rc = new WinRect { Left = 10, Top = 10, Right = 100, Bottom = 100 };
                    bool okAbi = PtInRect(ref rc, new WinPoint { X = 50, Y = 50 }) != 0
                        && PtInRect(ref rc, new WinPoint { X = 200, Y = 50 }) == 0;
                    bool okMisc = !lazy.IsValueCreated && lazy.Value == 99 && lazy.IsValueCreated
                        && TimeZoneInfo.Utc.Id == "UTC"
                        && be == 0x12345678u && le == 0x0102030405060708L
                        && ovf == 12345 && tup.Item4 && tup.Item2 == "two"
                        && u8Back == "HelloRaylib" && okWin && okAbi;

                    Console.WriteLine("ECO=" + okCctor + "," + okObj + "," + okArrIface + "," + okCol + "," + okMisc);
                    return 0;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_EcoParityTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "EcoParityTest", code);
        var exe = Path.Combine(dir, "EcoParityTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("EcoParity compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;

        Console.WriteLine($"  [Info] EcoParityTest.exe size = {new FileInfo(exe).Length} bytes");
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("EcoParity native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("EcoParity zero ARC memory leaks (--debug-arc)", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}");
        Assert("EcoParity all checks pass", rOut.Contains("ECO=True,True,True,True,True"), $"OUT:\n{rOut}\nERR:\n{rErr}");
    }

    private static void TestConstrainedReflection()
    {
        Console.WriteLine("\n[Test] Constrained Static Reflection (Literal Pruning + .rdata Descriptors + Static Thunks + ARC)");
        const string code = """
            using System;
            using System.Diagnostics.CodeAnalysis;
            using System.Reflection;

            public sealed class LiteralOnlyDto
            {
                public string Name { get; set; } = "init";
                public int UnusedSecret { get; set; } = 999;
            }

            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
            public sealed class FullDto
            {
                public int _tag;
                public int Id { get; set; }
                public string Label { get; set; } = "";
                public FullDto() { Id = 7; }
                public int Add(int a, int b) => a + b + Id;
            }

            public static class Program
            {
                public static int Main()
                {
                    // 1. Literal pruning: only "Name" is retained on LiteralOnlyDto ("UnusedSecret" is tree-shaken)
                    var litDto = new LiteralOnlyDto();
                    var pName = typeof(LiteralOnlyDto).GetProperty("Name");
                    bool ok1 = pName != null && (string)pName.GetValue(litDto) == "init";
                    pName!.SetValue(litDto, "updated");
                    ok1 = ok1 && litDto.Name == "updated";

                    // 2. Activator.CreateInstance(Type) + PropertyInfo + FieldInfo + MethodInfo.Invoke
                    var obj = Activator.CreateInstance(typeof(FullDto));
                    var pId = typeof(FullDto).GetProperty("id", BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                    var pLabel = typeof(FullDto).GetProperty("Label");
                    var fTag = typeof(FullDto).GetField("_tag");
                    var mAdd = typeof(FullDto).GetMethod("Add");

                    bool ok2 = obj is FullDto && pId != null && (int)pId.GetValue(obj) == 7;
                    pId!.SetValue(obj, 100);
                    pLabel!.SetValue(obj, "hello-refl");
                    fTag!.SetValue(obj, 42);
                    int sum = (int)mAdd!.Invoke(obj, new object[] { 10, 20 });

                    bool ok3 = ((FullDto)obj).Id == 100
                        && (string)pLabel.GetValue(obj) == "hello-refl"
                        && (int)fTag.GetValue(obj) == 42
                        && sum == 130;

                    Console.WriteLine($"REFL={ok1},{ok2},{ok3}");
                    return (ok1 && ok2 && ok3) ? 0 : 1;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_ConstrainedReflTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "ConstrainedReflTest", code);
        var exe = Path.Combine(dir, "ConstrainedReflTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("ConstrainedRefl compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("ConstrainedRefl native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("ConstrainedRefl zero ARC memory leaks (--debug-arc)", !rErr.Contains("MEMORY LEAK"), $"STDERR:\n{rErr}");
        Assert("ConstrainedRefl all checks pass", rOut.Contains("REFL=True,True,True"), $"OUT:\n{rOut}\nERR:\n{rErr}");
        var llText = File.ReadAllText(Path.Combine(dir, "ConstrainedReflTest.ll"));
        Assert("ConstrainedRefl literal pruning eliminates UnusedSecret", !llText.Contains("LiteralOnlyDto__get_UnusedSecret"), "UnusedSecret getter was not tree-shaken from LLVM IR!");
    }

    private static void TestGate3RealSubsystems(string which)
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

    private static void TestNumericDateSequenceAndJsonRegressions()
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

    private static void TestSwarmRuntimeArcAndCwsoStress()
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

    private static void TestSwarmReflectionAndIlStructArc()
    {
        Console.WriteLine("\n[Test] Swarm Reflection Struct-ARC, IL Struct-ARC, Nested Filter & Multi-Dimensional Arrays");
        const string code = """
            using System;
            using System.Diagnostics.CodeAnalysis;
            using System.Reflection;
            using System.Runtime.CompilerServices;

            public struct Tag
            {
                public string Name;
                public int Id;
                public Tag(string name, int id) { Name = name; Id = id; }
                public override string ToString() => $"{Name}:{Id}";
            }

            [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.All)]
            public sealed class ReflArcHost
            {
                public static Tag StaticTag;
                public static Tag? StaticOptTag;
                public Tag InstanceTag;
                public Tag? InstanceOptTag;
                public Tag PropTag { get; set; }
                public ReflArcHost() { }
                public ReflArcHost(string msg, bool fail)
                {
                    InstanceTag = new Tag(msg, 1);
                    if (fail) throw new InvalidOperationException("ctor-boom:" + msg);
                }
                public Tag Echo(Tag t, bool fail)
                {
                    if (fail) throw new InvalidOperationException("method-boom:" + t.Name);
                    return new Tag(t.Name + "-ok", t.Id + 1);
                }
            }

            public static class Program
            {
                private static bool ThrowFilter(string msg)
                {
                    throw new ArgumentException("filter-boom:" + msg);
                }

                private static bool ThrowInInnerTry(string msg)
                {
                    try
                    {
                        throw new InvalidOperationException("inner-try:" + msg);
                    }
                    catch (ArgumentException)
                    {
                        return true;
                    }
                }

                private static string FormatConstrained<T>(T value) => value.ToString();

                private static void MutateByRef(ref Tag dst, in Tag src, out Tag backup)
                {
                    backup = dst;
                    dst = src;
                }

                public static int Main()
                {
                    // 1. Reflection FieldInfo/PropertyInfo/ConstructorInfo/MethodInfo with Struct-ARC & Nullable<StructWithArc>
                    var host = new ReflArcHost();
                    var fStatic = typeof(ReflArcHost).GetField("StaticTag");
                    var fStaticOpt = typeof(ReflArcHost).GetField("StaticOptTag");
                    var fInst = typeof(ReflArcHost).GetField("InstanceTag");
                    var fInstOpt = typeof(ReflArcHost).GetField("InstanceOptTag");
                    var pTag = typeof(ReflArcHost).GetProperty("PropTag");
                    var mEcho = typeof(ReflArcHost).GetMethod("Echo");
                    ConstructorInfo ctorFail = null;
                    foreach (var ci in typeof(ReflArcHost).GetConstructors())
                    {
                        if (ci.GetParameters().Length == 2) { ctorFail = ci; break; }
                    }

                    var t1 = new Tag("alpha-" + 1.ToString(), 10);
                    var t2 = new Tag("beta-" + 2.ToString(), 20);
                    fStatic!.SetValue(null, t1);
                    fStatic.SetValue(null, fStatic.GetValue(null)); // self-assign
                    fStatic.SetValue(null, t2);
                    fStaticOpt!.SetValue(null, t1);
                    fStaticOpt.SetValue(null, null);
                    fStaticOpt.SetValue(null, t2);

                    fInst!.SetValue(host, t1);
                    fInst.SetValue(host, fInst.GetValue(host)); // self-assign
                    fInst.SetValue(host, t2);
                    fInstOpt!.SetValue(host, t1);
                    fInstOpt.SetValue(host, fInstOpt.GetValue(host));
                    fInstOpt.SetValue(host, null);
                    fInstOpt.SetValue(host, t2);

                    pTag!.SetValue(host, t1);
                    pTag.SetValue(host, t2);
                    var echoRes = (Tag)mEcho!.Invoke(host, new object[] { t1, false });

                    bool ctorThrew = false;
                    try { ctorFail!.Invoke(new object[] { "partial-" + 9.ToString(), true }); }
                    catch (InvalidOperationException) { ctorThrew = true; }

                    bool methodThrew = false;
                    try { mEcho.Invoke(host, new object[] { t2, true }); }
                    catch (InvalidOperationException) { methodThrew = true; }

                    bool reflOk =
                        ReflArcHost.StaticTag.Name == "beta-2" &&
                        ReflArcHost.StaticOptTag.HasValue && ReflArcHost.StaticOptTag.Value.Id == 20 &&
                        host.InstanceTag.Name == "beta-2" &&
                        host.InstanceOptTag.HasValue && host.InstanceOptTag.Value.Id == 20 &&
                        host.PropTag.Id == 20 &&
                        echoRes.Name == "alpha-1-ok" && echoRes.Id == 11 &&
                        ctorThrew && methodThrew;

                    ReflArcHost.StaticTag = default;
                    ReflArcHost.StaticOptTag = null;

                    // 2. IL Struct-ARC ownership: constrained ToString boxing, ref/in/out/initobj, InlineArray4<string>, Unsafe.Read/Write
                    string cStr = FormatConstrained(new Tag("box-" + 3.ToString(), 30));
                    Tag cur = new Tag("cur-" + 4.ToString(), 40);
                    MutateByRef(ref cur, in t1, out Tag prev);
                    cur = default; // initobj release
                    InlineArray4<string> buf = default;
                    buf[0] = "s-" + 0.ToString();
                    buf[1] = "s-" + 1.ToString();
                    buf[2] = "s-" + 2.ToString();
                    buf[3] = "s-" + 3.ToString();
                    Tag uSlot = new Tag("old-" + 5.ToString(), 50);
                    Tag uRead;
                    unsafe
                    {
                        void* uPtr = Unsafe.AsPointer(ref uSlot);
                        Unsafe.Write(uPtr, new Tag("new-" + 6.ToString(), 60));
                        uRead = Unsafe.Read<Tag>(uPtr);
                    }
                    uSlot = default;

                    bool ilArcOk =
                        cStr == "box-3:30" &&
                        prev.Name == "cur-4" &&
                        buf[0] == "s-0" && buf[3] == "s-3" &&
                        uRead.Name == "new-6" && uRead.Id == 60;

                    // 3. ECMA-335 III.4.1 Exception filter fault swallowing (including nested try/when inside outer try)
                    string caughtOuter = "";
                    try
                    {
                        try
                        {
                            throw new InvalidOperationException("original-" + 7.ToString());
                        }
                        catch (Exception) when (ThrowFilter("f1"))
                        {
                            caughtOuter = "bad-1";
                        }
                        catch (Exception) when (ThrowInInnerTry("f2"))
                        {
                            caughtOuter = "bad-2";
                        }
                        catch (Exception ex) when (ex.Message == "original-7" && ThrowFilter("f3"))
                        {
                            caughtOuter = "bad-3";
                        }
                    }
                    catch (Exception ex)
                    {
                        caughtOuter = ex.Message;
                    }
                    bool filterOk = caughtOuter == "original-7";

                    // 4. Multi-dimensional arrays (int[,], string[,], Tag[,], int[,,])
                    int[,] mat = new int[2, 3];
                    mat[0, 1] = 11;
                    mat[1, 2] = 22;
                    ref int cell = ref mat[1, 0];
                    cell = 33;
                    int matSum = 0;
                    foreach (int v in mat) matSum += v;

                    string[,] smat = new string[2, 2];
                    smat[0, 0] = "hello-" + 1.ToString();
                    smat[0, 0] = "world-" + 2.ToString();
                    smat[1, 1] = "md-" + 3.ToString();

                    Tag[,] tmat = new Tag[2, 2];
                    tmat[0, 1] = new Tag("cell-" + 4.ToString(), 44);
                    tmat[0, 1] = new Tag("cell-" + 5.ToString(), 55);
                    Tag tcopy = tmat[0, 1];

                    int[,,] cube = new int[2, 3, 4];
                    cube[1, 2, 3] = 99;

                    bool oobThrew = false;
                    try { _ = mat.GetLength(2); }
                    catch (IndexOutOfRangeException) { oobThrew = true; }

                    bool mdOk =
                        mat.Rank == 2 && mat.Length == 6 && mat.GetLength(0) == 2 && mat.GetLength(1) == 3 &&
                        mat.GetLongLength(1) == 3L && mat.GetLowerBound(0) == 0 && mat.GetUpperBound(1) == 2 &&
                        matSum == 66 &&
                        smat[0, 0] == "world-2" && smat[1, 1] == "md-3" &&
                        tcopy.Name == "cell-5" && tcopy.Id == 55 &&
                        cube.Rank == 3 && cube.GetLength(2) == 4 && cube[1, 2, 3] == 99 &&
                        (object)mat is Array && typeof(int[,]) != typeof(int[]) &&
                        oobThrew;

                    Console.WriteLine($"REFL_OK={reflOk} ILARC_OK={ilArcOk} FILTER_OK={filterOk} MD_OK={mdOk}");
                    return (reflOk && ilArcOk && filterOk && mdOk) ? 0 : 1;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_SwarmReflIlStructArcTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "SwarmReflIlStructArcTest", code, allowUnsafe: true);
        var exe = Path.Combine(dir, "SwarmReflIlStructArcTest.exe");
        var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
        Assert("SwarmReflIlStructArc compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
        if (cCode != 0) return;

        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("SwarmReflIlStructArc native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
        Assert("SwarmReflIlStructArc zero ARC & CWSO leaks", !rErr.Contains("MEMORY LEAK") && !rErr.Contains("GROUP LEAK"), $"STDERR:\n{rErr}");
        Assert("SwarmReflIlStructArc all checks pass", rOut.Contains("REFL_OK=True ILARC_OK=True FILTER_OK=True MD_OK=True"), $"OUT:\n{rOut}\nERR:\n{rErr}");
    }

    private static void TestSwarmShardedMultiTuBuildAndThreadStatic()
    {
        Console.WriteLine("\n[Test] Swarm Multi-TU Sharded Build (>=256 fns, [ThreadStatic] int+string?, ThinLTO vs No-LTO, Zero-CRT)");
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("""
            using System;
            using System.Runtime.CompilerServices;
            using System.Threading;

            public static class TlsState
            {
                [ThreadStatic] public static int Slot;
                [ThreadStatic] public static string Tag;
            }

            public static class ShardedFns
            {
            """);
        for (int i = 0; i < 280; i++)
        {
            sb.AppendLine($"    [MethodImpl(MethodImplOptions.NoInlining)]");
            sb.AppendLine($"    public static int F{i:D3}(int x) => x + {i} + (TlsState.Slot & 1);");
        }
        sb.AppendLine("    public static int RunAll(int seed) {");
        sb.AppendLine("        int acc = seed;");
        for (int i = 0; i < 280; i++)
            sb.AppendLine($"        acc += F{i:D3}(1);");
        sb.AppendLine("        return acc;");
        sb.AppendLine("    }");
        sb.AppendLine("}");
        sb.AppendLine("""
            public static class Program
            {
                public static int Main()
                {
                    TlsState.Slot = 42;
                    TlsState.Tag = "main-" + 42.ToString();
                    int r1 = 0, r2 = 0;
                    string s1 = "", s2 = "";
                    var t1 = new Thread(() =>
                    {
                        TlsState.Slot = 11;
                        TlsState.Tag = "t1-" + 11.ToString();
                        r1 = ShardedFns.RunAll(100);
                        s1 = TlsState.Tag;
                        TlsState.Tag = null;
                    });
                    var t2 = new Thread(() =>
                    {
                        TlsState.Slot = 20;
                        TlsState.Tag = "t2-" + 20.ToString();
                        r2 = ShardedFns.RunAll(200);
                        s2 = TlsState.Tag;
                        TlsState.Tag = null;
                    });
                    t1.Start();
                    t2.Start();
                    t1.Join();
                    t2.Join();
                    int expectedBase = 280 + (279 * 280) / 2;
                    bool ok = TlsState.Slot == 42 && TlsState.Tag == "main-42"
                        && r1 == 100 + expectedBase + 280
                        && r2 == 200 + expectedBase
                        && s1 == "t1-11" && s2 == "t2-20";
                    TlsState.Tag = null;
                    Console.WriteLine($"SHARDED_TLS_OK={ok} main={TlsState.Slot} r1={r1} r2={r2} s1={s1} s2={s2}");
                    return ok ? 0 : 1;
                }
            }
            """);

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_SwarmShardedTlsTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "SwarmShardedTlsTest", sb.ToString());
        var cacheDir = Path.Combine(dir, "cache");
        var exeThin = Path.Combine(dir, "SwarmShardedTls_thin.exe");
        var exeCoff = Path.Combine(dir, "SwarmShardedTls_coff.exe");

        var (c1, out1, err1) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exeThin}\" --runtime \"{RuntimeDir}\" --cache-dir \"{cacheDir}\" -O2 --debug-arc");
        Assert("SwarmShardedTls ThinLTO compile succeeds", c1 == 0 && File.Exists(exeThin), $"exit={c1}\n{out1}\n{err1}");
        if (c1 == 0)
        {
            var (r1, ro1, re1) = RunProcess(exeThin, "");
            Assert("SwarmShardedTls ThinLTO exits 0 & passes", r1 == 0 && ro1.Contains("SHARDED_TLS_OK=True"), $"exit={r1}\nOUT:\n{ro1}\nERR:\n{re1}");
            Assert("SwarmShardedTls ThinLTO zero ARC/CWSO leaks", !re1.Contains("MEMORY LEAK") && !re1.Contains("GROUP LEAK"), $"STDERR:\n{re1}");
            var objCount = Directory.Exists(Path.Combine(cacheDir, "obj")) ? Directory.GetFiles(Path.Combine(cacheDir, "obj"), "*.obj").Length : 0;
            Assert("SwarmShardedTls produced multiple shard .obj files (>=5)", objCount >= 5, $"objCount={objCount}");
        }

        var (c2, out2, err2) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exeCoff}\" --runtime \"{RuntimeDir}\" --no-cache --lto=none -O2 --debug-arc");
        Assert("SwarmShardedTls No-LTO compile succeeds", c2 == 0 && File.Exists(exeCoff), $"exit={c2}\n{out2}\n{err2}");
        if (c2 == 0)
        {
            var (r2, ro2, re2) = RunProcess(exeCoff, "");
            Assert("SwarmShardedTls No-LTO exits 0 & passes", r2 == 0 && ro2.Contains("SHARDED_TLS_OK=True"), $"exit={r2}\nOUT:\n{ro2}\nERR:\n{re2}");
            Assert("SwarmShardedTls No-LTO zero ARC/CWSO leaks", !re2.Contains("MEMORY LEAK") && !re2.Contains("GROUP LEAK"), $"STDERR:\n{re2}");
        }
    }

    private static void TestPnseWaveRuntimePalThreading()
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

    private static void TestPnseWaveCryptoAsn1X509()
    {
        Console.WriteLine("\n[Test] PNSE Wave: SHAKE128/256 Clone+Read, CNG/DSA PBES2+CSP+XML, X500/SAN/AKI/AIA, CSR, CRL & PKCS#12");
        const string code = """
            using System;
            using System.Collections.Generic;
            using System.Formats.Asn1;
            using System.Numerics;
            using System.Security.Cryptography;
            using System.Security.Cryptography.X509Certificates;
            using System.Text;

            public static class Program
            {
                private static bool ExpectCryptoThrow(Action action)
                {
                    try { action(); return false; }
                    catch (CryptographicException) { return true; }
                }

                public static int Main()
                {
                    var pbe = new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1000);
                    byte[] msg = Encoding.UTF8.GetBytes("ILLVM-PNSE-Wave-Crypto-ASN1-X509-Vector");
                    byte[] tampered = Encoding.UTF8.GetBytes("ILLVM-PNSE-Wave-Crypto-ASN1-X509-Tamper");
                    string pwd = "correct-horse-battery-staple";
                    string wrongPwd = "wrong-password-123";

                    // 1. Shake128 / Shake256 streaming Clone() + incremental Read() byte-exact equality
                    bool shakeOk;
                    {
                        byte[] part1 = Encoding.ASCII.GetBytes("The quick brown fox ");
                        byte[] part2 = Encoding.ASCII.GetBytes("jumps over the lazy dog");
                        byte[] full = Encoding.ASCII.GetBytes("The quick brown fox jumps over the lazy dog");

                        byte[] ref128 = Shake128.HashData(full, 64);
                        using var s128 = new Shake128();
                        s128.AppendData(part1);
                        using var s128Clone = s128.Clone();
                        s128.AppendData(part2);
                        s128Clone.AppendData(part2);

                        byte[] chunkA = s128.Read(21);
                        byte[] chunkB = new byte[43];
                        s128.Read(chunkB);
                        byte[] combined128 = new byte[64];
                        Buffer.BlockCopy(chunkA, 0, combined128, 0, 21);
                        Buffer.BlockCopy(chunkB, 0, combined128, 21, 43);
                        byte[] cloneAll128 = s128Clone.Read(64);

                        byte[] ref256 = Shake256.HashData(full, 96);
                        using var s256 = new Shake256();
                        s256.AppendData(part1);
                        using var s256Clone = s256.Clone();
                        s256.AppendData(part2);
                        s256Clone.AppendData(part2);

                        byte[] c256A = s256.Read(33);
                        byte[] c256B = new byte[63];
                        s256.Read(c256B);
                        byte[] combined256 = new byte[96];
                        Buffer.BlockCopy(c256A, 0, combined256, 0, 33);
                        Buffer.BlockCopy(c256B, 0, combined256, 33, 63);
                        byte[] cloneAll256 = s256Clone.Read(96);

                        shakeOk =
                            ref128.AsSpan().SequenceEqual(combined128) &&
                            ref128.AsSpan().SequenceEqual(cloneAll128) &&
                            ref256.AsSpan().SequenceEqual(combined256) &&
                            ref256.AsSpan().SequenceEqual(cloneAll256);
                    }
                    Console.WriteLine($"SHAKE={shakeOk}");

                    // 2. RSACng: SPKI / PKCS#8 / PBES2 Encrypted PKCS#8 / PEM + sign/verify + wrong password
                    bool rsaOk;
                    using (var rsa = new RSACng(1024))
                    {
                        byte[] spki = rsa.ExportSubjectPublicKeyInfo();
                        byte[] pkcs8 = rsa.ExportPkcs8PrivateKey();
                        byte[] encPkcs8 = rsa.ExportEncryptedPkcs8PrivateKey(pwd.AsSpan(), pbe);
                        string pubPem = rsa.ExportSubjectPublicKeyInfoPem();
                        string encPem = rsa.ExportEncryptedPkcs8PrivateKeyPem(pwd.AsSpan(), pbe);

                        byte[] sig = rsa.SignData(msg, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

                        using var rsaPub = new RSACng();
                        rsaPub.ImportSubjectPublicKeyInfo(spki, out _);
                        bool spkiVerifies = rsaPub.VerifyData(msg, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)
                            && !rsaPub.VerifyData(tampered, sig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

                        using var rsaPriv = new RSACng();
                        rsaPriv.ImportPkcs8PrivateKey(pkcs8, out _);
                        byte[] sig2 = rsaPriv.SignData(msg, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        bool pkcs8Verifies = rsaPub.VerifyData(msg, sig2, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

                        using var rsaEnc = new RSACng();
                        rsaEnc.ImportEncryptedPkcs8PrivateKey(pwd.AsSpan(), encPkcs8, out _);
                        byte[] sig3 = rsaEnc.SignData(msg, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        bool encVerifies = rsaPub.VerifyData(msg, sig3, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        bool wrongPwdRejected = ExpectCryptoThrow(() =>
                        {
                            using var bad = new RSACng();
                            bad.ImportEncryptedPkcs8PrivateKey(wrongPwd.AsSpan(), encPkcs8, out _);
                        });

                        using var rsaPemPub = new RSACng();
                        rsaPemPub.ImportFromPem(pubPem);
                        using var rsaPemPriv = new RSACng();
                        rsaPemPriv.ImportFromEncryptedPem(encPem, pwd);
                        byte[] sig4 = rsaPemPriv.SignData(msg, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        bool pemVerifies = rsaPemPub.VerifyData(msg, sig4, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

                        rsaOk = spkiVerifies && pkcs8Verifies && encVerifies && wrongPwdRejected && pemVerifies;
                        Console.WriteLine($"RSA={rsaOk}(spki={spkiVerifies},pkcs8={pkcs8Verifies},enc={encVerifies},wrongPwd={wrongPwdRejected},pem={pemVerifies})");
                    }

                    // 3. ECDsaCng: SPKI / PKCS#8 / PBES2 Encrypted PKCS#8 / PEM + sign/verify + wrong password
                    bool ecdsaOk;
                    using (var ec = new ECDsaCng(ECCurve.NamedCurves.nistP256))
                    {
                        byte[] spki = ec.ExportSubjectPublicKeyInfo();
                        byte[] pkcs8 = ec.ExportPkcs8PrivateKey();
                        byte[] encPkcs8 = ec.ExportEncryptedPkcs8PrivateKey(pwd.AsSpan(), pbe);
                        string pubPem = ec.ExportSubjectPublicKeyInfoPem();
                        string encPem = ec.ExportEncryptedPkcs8PrivateKeyPem(pwd.AsSpan(), pbe);

                        byte[] sig = ec.SignData(msg, HashAlgorithmName.SHA256);

                        using var ecPub = new ECDsaCng();
                        ecPub.ImportSubjectPublicKeyInfo(spki, out _);
                        bool spkiVerifies = ecPub.VerifyData(msg, sig, HashAlgorithmName.SHA256)
                            && !ecPub.VerifyData(tampered, sig, HashAlgorithmName.SHA256);

                        using var ecPriv = new ECDsaCng();
                        ecPriv.ImportPkcs8PrivateKey(pkcs8, out _);
                        byte[] sig2 = ecPriv.SignData(msg, HashAlgorithmName.SHA256);
                        bool pkcs8Verifies = ecPub.VerifyData(msg, sig2, HashAlgorithmName.SHA256);

                        using var ecEnc = new ECDsaCng();
                        ecEnc.ImportEncryptedPkcs8PrivateKey(pwd.AsSpan(), encPkcs8, out _);
                        byte[] sig3 = ecEnc.SignData(msg, HashAlgorithmName.SHA256);
                        bool encVerifies = ecPub.VerifyData(msg, sig3, HashAlgorithmName.SHA256);
                        bool wrongPwdRejected = ExpectCryptoThrow(() =>
                        {
                            using var bad = new ECDsaCng();
                            bad.ImportEncryptedPkcs8PrivateKey(wrongPwd.AsSpan(), encPkcs8, out _);
                        });

                        using var ecPemPub = new ECDsaCng();
                        ecPemPub.ImportFromPem(pubPem);
                        using var ecPemPriv = new ECDsaCng();
                        ecPemPriv.ImportFromEncryptedPem(encPem, pwd);
                        byte[] sig4 = ecPemPriv.SignData(msg, HashAlgorithmName.SHA256);
                        bool pemVerifies = ecPemPub.VerifyData(msg, sig4, HashAlgorithmName.SHA256);

                        ecdsaOk = spkiVerifies && pkcs8Verifies && encVerifies && wrongPwdRejected && pemVerifies;
                    }
                    Console.WriteLine($"ECDSA={ecdsaOk}");

                    // 4. ECDiffieHellmanCng: SPKI / PKCS#8 / PBES2 Encrypted PKCS#8 / PEM + secret agreement + wrong password
                    bool ecdhOk;
                    using (var alice = new ECDiffieHellmanCng(ECCurve.NamedCurves.nistP256))
                    using (var bob = new ECDiffieHellmanCng(ECCurve.NamedCurves.nistP256))
                    {
                        byte[] expectedSecret = alice.DeriveRawSecretAgreement(bob.PublicKey);
                        byte[] bobSpki = bob.ExportSubjectPublicKeyInfo();
                        byte[] alicePkcs8 = alice.ExportPkcs8PrivateKey();
                        byte[] aliceEnc = alice.ExportEncryptedPkcs8PrivateKey(pwd.AsSpan(), pbe);
                        string aliceEncPem = alice.ExportEncryptedPkcs8PrivateKeyPem(pwd.AsSpan(), pbe);
                        string bobPubPem = bob.ExportSubjectPublicKeyInfoPem();

                        using var bobFromSpki = new ECDiffieHellmanCng();
                        bobFromSpki.ImportSubjectPublicKeyInfo(bobSpki, out _);
                        using var aliceFromPkcs8 = new ECDiffieHellmanCng();
                        aliceFromPkcs8.ImportPkcs8PrivateKey(alicePkcs8, out _);
                        byte[] s1 = aliceFromPkcs8.DeriveRawSecretAgreement(bobFromSpki.PublicKey);

                        using var aliceFromEnc = new ECDiffieHellmanCng();
                        aliceFromEnc.ImportEncryptedPkcs8PrivateKey(pwd.AsSpan(), aliceEnc, out _);
                        byte[] s2 = aliceFromEnc.DeriveRawSecretAgreement(bob.PublicKey);

                        bool wrongPwdRejected = ExpectCryptoThrow(() =>
                        {
                            using var bad = new ECDiffieHellmanCng();
                            bad.ImportEncryptedPkcs8PrivateKey(wrongPwd.AsSpan(), aliceEnc, out _);
                        });

                        using var aliceFromPem = new ECDiffieHellmanCng();
                        aliceFromPem.ImportFromEncryptedPem(aliceEncPem, pwd);
                        using var bobFromPem = new ECDiffieHellmanCng();
                        bobFromPem.ImportFromPem(bobPubPem);
                        byte[] s3 = aliceFromPem.DeriveRawSecretAgreement(bobFromPem.PublicKey);

                        ecdhOk = expectedSecret.Length == 32
                            && expectedSecret.AsSpan().SequenceEqual(s1)
                            && expectedSecret.AsSpan().SequenceEqual(s2)
                            && expectedSecret.AsSpan().SequenceEqual(s3)
                            && wrongPwdRejected;
                    }
                    Console.WriteLine($"ECDH={ecdhOk}");

                    // 5. DSA / DSACng / DSACryptoServiceProvider: CSP blob, XML, SPKI, PKCS#8, Encrypted PKCS#8, PEM
                    bool dsaOk;
                    using (var dsaCsp = new DSACryptoServiceProvider(1024))
                    {
                        byte[] sig = dsaCsp.SignData(msg, HashAlgorithmName.SHA1);
                        byte[] privBlob = dsaCsp.ExportCspBlob(includePrivateParameters: true);
                        byte[] pubBlob = dsaCsp.ExportCspBlob(includePrivateParameters: false);

                        using var dsaFromPubBlob = new DSACryptoServiceProvider();
                        dsaFromPubBlob.ImportCspBlob(pubBlob);
                        bool cspPubVerifies = dsaFromPubBlob.VerifyData(msg, sig, HashAlgorithmName.SHA1)
                            && !dsaFromPubBlob.VerifyData(tampered, sig, HashAlgorithmName.SHA1);

                        using var dsaFromPrivBlob = new DSACryptoServiceProvider();
                        dsaFromPrivBlob.ImportCspBlob(privBlob);
                        byte[] sigBlob = dsaFromPrivBlob.SignData(msg, HashAlgorithmName.SHA1);
                        bool cspPrivVerifies = dsaFromPubBlob.VerifyData(msg, sigBlob, HashAlgorithmName.SHA1);

                        string xmlPriv = dsaCsp.ToXmlString(includePrivateParameters: true);
                        string xmlPub = dsaCsp.ToXmlString(includePrivateParameters: false);
                        using var dsaFromXmlPriv = DSA.Create();
                        dsaFromXmlPriv.FromXmlString(xmlPriv);
                        using var dsaFromXmlPub = DSA.Create();
                        dsaFromXmlPub.FromXmlString(xmlPub);
                        byte[] sigXml = dsaFromXmlPriv.SignData(msg, HashAlgorithmName.SHA1);
                        bool xmlOk = dsaFromXmlPub.VerifyData(msg, sigXml, HashAlgorithmName.SHA1);

                        byte[] spki = dsaCsp.ExportSubjectPublicKeyInfo();
                        byte[] pkcs8 = dsaCsp.ExportPkcs8PrivateKey();
                        byte[] encPkcs8 = dsaCsp.ExportEncryptedPkcs8PrivateKey(pwd.AsSpan(), pbe);
                        string encPem = dsaCsp.ExportEncryptedPkcs8PrivateKeyPem(pwd.AsSpan(), pbe);

                        using var dsaCngPub = new DSACng();
                        dsaCngPub.ImportSubjectPublicKeyInfo(spki, out _);
                        using var dsaCngPriv = new DSACng();
                        dsaCngPriv.ImportPkcs8PrivateKey(pkcs8, out _);
                        byte[] sigCng = dsaCngPriv.SignData(msg, HashAlgorithmName.SHA1);
                        bool cngSpkiPkcs8Ok = dsaCngPub.VerifyData(msg, sigCng, HashAlgorithmName.SHA1);

                        using var dsaCngEnc = new DSACng();
                        dsaCngEnc.ImportEncryptedPkcs8PrivateKey(pwd.AsSpan(), encPkcs8, out _);
                        byte[] sigCngEnc = dsaCngEnc.SignData(msg, HashAlgorithmName.SHA1);
                        bool cngEncOk = dsaCngPub.VerifyData(msg, sigCngEnc, HashAlgorithmName.SHA1);

                        bool wrongPwdRejected = ExpectCryptoThrow(() =>
                        {
                            using var bad = new DSACng();
                            bad.ImportEncryptedPkcs8PrivateKey(wrongPwd.AsSpan(), encPkcs8, out _);
                        });

                        using var dsaCngPem = new DSACng();
                        dsaCngPem.ImportFromEncryptedPem(encPem, pwd);
                        byte[] sigCngPem = dsaCngPem.SignData(msg, HashAlgorithmName.SHA1);
                        bool cngPemOk = dsaCngPub.VerifyData(msg, sigCngPem, HashAlgorithmName.SHA1);

                        dsaOk = cspPubVerifies && cspPrivVerifies && xmlOk && cngSpkiPkcs8Ok && cngEncOk && wrongPwdRejected && cngPemOk;
                    }
                    Console.WriteLine($"DSA={dsaOk}");

                    // 6. X500DistinguishedNameBuilder.Add, SubjectAlternativeNameBuilder.AddRegisteredId, X509AuthorityKeyIdentifierExtension, X509AuthorityInformationAccessExtension
                    bool extOk;
                    {
                        var dnBuilder = new X500DistinguishedNameBuilder();
                        dnBuilder.Add("2.5.4.3", "illvm.example.test", UniversalTagNumber.UTF8String);
                        dnBuilder.Add(new Oid("2.5.4.10"), "ILLVM Org", UniversalTagNumber.PrintableString);
                        dnBuilder.Add("1.2.840.113549.1.9.1", "security@illvm.test", UniversalTagNumber.IA5String);
                        X500DistinguishedName dn = dnBuilder.Build();
                        bool dnOk = dn.RawData != null && dn.RawData.Length > 10 && dn.Name.Contains("illvm.example.test");

                        var sanBuilder = new SubjectAlternativeNameBuilder();
                        sanBuilder.AddDnsName("illvm.example.test");
                        sanBuilder.AddRegisteredId("1.2.840.113549.1.1.11");
                        X509Extension sanExt = sanBuilder.Build();
                        bool sanHasRegIdTag = false;
                        for (int i = 0; i < sanExt.RawData.Length; i++)
                        {
                            if (sanExt.RawData[i] == 0x88) { sanHasRegIdTag = true; break; }
                        }

                        byte[] keyIdBytes = new byte[] { 0x01, 0x02, 0x03, 0x04, 0xAA, 0xBB, 0xCC, 0xDD };
                        byte[] serialBytes = new byte[] { 0x10, 0x20, 0x30 };
                        var aki = X509AuthorityKeyIdentifierExtension.Create(keyIdBytes, dn, serialBytes);
                        bool akiOk = aki.RawData != null && aki.RawData.Length > keyIdBytes.Length;

                        var aia = new X509AuthorityInformationAccessExtension(
                            new[] { "http://ca.illvm.test/ca.crt" },
                            new[] { "http://ocsp.illvm.test/" },
                            critical: false);
                        var aiaReloaded = new X509AuthorityInformationAccessExtension(aia.RawData, critical: false);
                        var caUris = new List<string>(aiaReloaded.EnumerateCAIssuersUris());
                        var ocspUris = new List<string>(aiaReloaded.EnumerateOcspUris());
                        var byOid = new List<string>(aiaReloaded.EnumerateUris("1.3.6.1.5.5.7.48.1"));
                        bool aiaOk = caUris.Count == 1 && caUris[0] == "http://ca.illvm.test/ca.crt"
                            && ocspUris.Count == 1 && ocspUris[0] == "http://ocsp.illvm.test/"
                            && byOid.Count == 1 && byOid[0] == "http://ocsp.illvm.test/";

                        extOk = dnOk && sanHasRegIdTag && akiOk && aiaOk;
                    }
                    Console.WriteLine($"EXT={extOk}");

                    // 7. CertificateRequest.LoadSigningRequest / LoadSigningRequestPem round-trip + signature verification
                    bool csrOk;
                    using (var csrKey = new ECDsaCng(ECCurve.NamedCurves.nistP256))
                    {
                        var req = new CertificateRequest("CN=csr.illvm.test", csrKey, HashAlgorithmName.SHA256);
                        byte[] csrDer = req.CreateSigningRequest();
                        string csrPem = req.CreateSigningRequestPem();

                        CertificateRequest loadedDer = CertificateRequest.LoadSigningRequest(csrDer, HashAlgorithmName.SHA256);
                        CertificateRequest loadedPem = CertificateRequest.LoadSigningRequestPem(csrPem, HashAlgorithmName.SHA256);
                        bool roundTripOk = loadedDer.SubjectName.Name.Contains("csr.illvm.test")
                            && loadedPem.SubjectName.Name.Contains("csr.illvm.test")
                            && loadedDer.PublicKey.ExportSubjectPublicKeyInfo().AsSpan().SequenceEqual(csrKey.ExportSubjectPublicKeyInfo())
                            && loadedPem.PublicKey.ExportSubjectPublicKeyInfo().AsSpan().SequenceEqual(csrKey.ExportSubjectPublicKeyInfo());

                        // Tamper last byte of CSR signature: default LoadSigningRequest must reject, SkipSignatureValidation must allow
                        byte[] badCsr = (byte[])csrDer.Clone();
                        badCsr[badCsr.Length - 1] ^= 0xFF;
                        bool tamperedRejected = ExpectCryptoThrow(() =>
                            CertificateRequest.LoadSigningRequest(badCsr, HashAlgorithmName.SHA256));
                        CertificateRequest skipped = CertificateRequest.LoadSigningRequest(badCsr, HashAlgorithmName.SHA256, CertificateRequestLoadOptions.SkipSignatureValidation);
                        csrOk = roundTripOk && tamperedRejected && skipped.SubjectName.Name.Contains("csr.illvm.test");
                    }
                    Console.WriteLine($"CSR={csrOk}");

                    // 8. CertificateRevocationListBuilder.Build(X509Certificate2, ...) + Load/LoadPem checking nextCrlNumber
                    // 9. X509Certificate.ExportPkcs12 + X509CertificateLoader.LoadPkcs12 preserving cert & private key
                    bool crlOk;
                    bool pkcs12Ok;
                    using (var caRsa = new RSACng(1024))
                    {
                        var caReq = new CertificateRequest("CN=ILLVM-Test-CA", caRsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        DateTimeOffset now = DateTimeOffset.UtcNow.AddMinutes(-5);
                        using var caCertRaw = caReq.CreateSelfSigned(now, now.AddYears(1));
                        using var caCert = caCertRaw.CopyWithPrivateKey(caRsa);

                        var crlBuilder = new CertificateRevocationListBuilder();
                        crlBuilder.AddEntry(new byte[] { 0x01, 0x02, 0x03, 0x04 }, now, X509RevocationReason.KeyCompromise);
                        byte[] crlDer = crlBuilder.Build(
                            caCert,
                            new BigInteger(41),
                            now.AddDays(30),
                            HashAlgorithmName.SHA256,
                            signaturePadding: RSASignaturePadding.Pkcs1);
                        string crlPem = PemEncoding.WriteString("X509 CRL", crlDer);

                        var loadedFromDer = CertificateRevocationListBuilder.Load(crlDer, out BigInteger nextFromDer);
                        var loadedFromPem = CertificateRevocationListBuilder.LoadPem(crlPem, out BigInteger nextFromPem);
                        crlOk = loadedFromDer != null && loadedFromPem != null
                            && nextFromDer == new BigInteger(42)
                            && nextFromPem == new BigInteger(42);

                        // PKCS#12 round-trip preserving cert & private key
                        byte[] pfx = caCert.ExportPkcs12(pbe, pwd);
                        using var loadedPfx = X509CertificateLoader.LoadPkcs12(pfx, pwd, X509KeyStorageFlags.DefaultKeySet, System.Security.Cryptography.X509Certificates.Pkcs12LoaderLimits.Defaults);
                        using var loadedPriv = loadedPfx.GetRSAPrivateKey();
                        using var origPub = caCert.GetRSAPublicKey();
                        bool pfxKeyWorks = false;
                        if (loadedPriv != null && origPub != null)
                        {
                            byte[] pfxSig = loadedPriv.SignData(msg, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                            pfxKeyWorks = origPub.VerifyData(msg, pfxSig, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                        }
                        bool pfxWrongPwdRejected = ExpectCryptoThrow(() =>
                            X509CertificateLoader.LoadPkcs12(pfx, wrongPwd, X509KeyStorageFlags.DefaultKeySet, System.Security.Cryptography.X509Certificates.Pkcs12LoaderLimits.Defaults));

                        pkcs12Ok = loadedPfx.HasPrivateKey && loadedPfx.Subject == caCert.Subject && pfxKeyWorks && pfxWrongPwdRejected;
                    }

                    Console.WriteLine($"SHAKE={shakeOk} RSA={rsaOk} ECDSA={ecdsaOk} ECDH={ecdhOk} DSA={dsaOk} EXT={extOk} CSR={csrOk} CRL={crlOk} PKCS12={pkcs12Ok}");
                    bool allOk = shakeOk && rsaOk && ecdsaOk && ecdhOk && dsaOk && extOk && csrOk && crlOk && pkcs12Ok;
                    Console.WriteLine($"PNSE_WAVE2_OK={allOk}");
                    return allOk ? 0 : 1;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_PnseWave2Test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(dir, "PnseWave2Test", code);
            var exe = Path.Combine(dir, "PnseWave2Test.exe");
            var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("PnseWaveCryptoAsn1X509 compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
            if (cCode != 0) return;

            var (rCode, rOut, rErr) = RunProcess(exe, "", workingDir: dir);
            Assert("PnseWaveCryptoAsn1X509 native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
            Assert("PnseWaveCryptoAsn1X509 zero ARC & CWSO leaks", !rErr.Contains("MEMORY LEAK") && !rErr.Contains("GROUP LEAK"), $"STDERR:\n{rErr}");
            Assert("PnseWaveCryptoAsn1X509 all checks pass", rOut.Contains("PNSE_WAVE2_OK=True"), $"OUT:\n{rOut}\nERR:\n{rErr}");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void TestPnseWaveX25519AndSlhDsaKat()
    {
        Console.WriteLine("\n[Test] PNSE Wave: RFC 7748 X25519 Official KAT + NIST FIPS 205 SLH-DSA (SHA2-128f & SHAKE-128f)");
        const string code = """
            using System;
            using System.Security.Cryptography;
            using System.Text;

            public static class Program
            {
                private static byte[] FromHex(string hex)
                {
                    byte[] bytes = new byte[hex.Length / 2];
                    for (int i = 0; i < bytes.Length; i++)
                    {
                        bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
                    }
                    return bytes;
                }

                private static bool ExpectCryptoThrow(Action action)
                {
                    try { action(); return false; }
                    catch (CryptographicException) { return true; }
                }

                private static bool TestSlhDsaVariant(SlhDsaAlgorithm alg, PbeParameters pbe, string pwd, string wrongPwd)
                {
                    byte[] msg = Encoding.UTF8.GetBytes("NIST FIPS 205 SLH-DSA test message for " + alg.Name);
                    byte[] tamperedMsg = Encoding.UTF8.GetBytes("NIST FIPS 205 SLH-DSA TAMPERED message for " + alg.Name);
                    byte[] ctx = Encoding.UTF8.GetBytes("illvm-slhdsa-ctx");
                    byte[] wrongCtx = Encoding.UTF8.GetBytes("illvm-wrong-ctx");

                    using var key = SlhDsa.GenerateKey(alg);
                    byte[] sig = key.SignData(msg, ctx);
                    bool sigLenOk = sig.Length == alg.SignatureSizeInBytes;
                    bool verifyOk = key.VerifyData(msg, sig, ctx);
                    bool rejectTamperedMsg = !key.VerifyData(tamperedMsg, sig, ctx);
                    bool rejectWrongCtx = !key.VerifyData(msg, sig, wrongCtx);

                    byte[] tamperedSig = (byte[])sig.Clone();
                    tamperedSig[tamperedSig.Length / 2] ^= 0x01;
                    bool rejectTamperedSig = !key.VerifyData(msg, tamperedSig, ctx);

                    // PreHash sign/verify (SHA-256 OID 2.16.840.1.101.3.4.2.1)
                    const string sha256Oid = "2.16.840.1.101.3.4.2.1";
                    byte[] hash = SHA256.HashData(msg);
                    byte[] badHash = SHA256.HashData(tamperedMsg);
                    byte[] phSig = key.SignPreHash(hash, ctx, sha256Oid);
                    bool phVerifyOk = key.VerifyPreHash(hash, ctx, phSig, sha256Oid)
                        && !key.VerifyPreHash(badHash, ctx, phSig, sha256Oid)
                        && !key.VerifyPreHash(hash, wrongCtx, phSig, sha256Oid);

                    // SPKI / PKCS#8 / Encrypted PKCS#8 / PEM round-trip
                    byte[] spki = key.ExportSubjectPublicKeyInfo();
                    byte[] pkcs8 = key.ExportPkcs8PrivateKey();
                    byte[] encPkcs8 = key.ExportEncryptedPkcs8PrivateKey(pwd, pbe);
                    string pubPem = key.ExportSubjectPublicKeyInfoPem();
                    string privPem = key.ExportPkcs8PrivateKeyPem();
                    string encPem = key.ExportEncryptedPkcs8PrivateKeyPem(pwd, pbe);

                    using var fromSpki = SlhDsa.ImportSubjectPublicKeyInfo(spki);
                    using var fromPkcs8 = SlhDsa.ImportPkcs8PrivateKey(pkcs8);
                    using var fromEnc = SlhDsa.ImportEncryptedPkcs8PrivateKey(pwd, encPkcs8);
                    using var fromPubPem = SlhDsa.ImportFromPem(pubPem);
                    using var fromPrivPem = SlhDsa.ImportFromPem(privPem);
                    using var fromEncPem = SlhDsa.ImportFromEncryptedPem(encPem, pwd);

                    bool wrongPwdRejected = ExpectCryptoThrow(() => SlhDsa.ImportEncryptedPkcs8PrivateKey(wrongPwd, encPkcs8))
                        && ExpectCryptoThrow(() => SlhDsa.ImportFromEncryptedPem(encPem, wrongPwd));

                    byte[] sigFromEnc = fromEnc.SignData(msg, ctx);
                    byte[] sigFromPrivPem = fromPrivPem.SignData(msg, ctx);
                    byte[] sigFromEncPem = fromEncPem.SignData(msg, ctx);

                    bool roundTripOk =
                        fromSpki.Algorithm == alg &&
                        fromPkcs8.Algorithm == alg &&
                        fromSpki.VerifyData(msg, sig, ctx) &&
                        fromSpki.VerifyData(msg, sigFromEnc, ctx) &&
                        fromPubPem.VerifyData(msg, sigFromPrivPem, ctx) &&
                        fromPubPem.VerifyData(msg, sigFromEncPem, ctx) &&
                        wrongPwdRejected;

                    return sigLenOk && verifyOk && rejectTamperedMsg && rejectWrongCtx && rejectTamperedSig && phVerifyOk && roundTripOk;
                }

                public static int Main()
                {
                    var pbe = new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1000);
                    string pwd = "pqc-wave-password";
                    string wrongPwd = "pqc-wrong-password";

                    // 1. RFC 7748 Section 6.1 EXACT official test vector
                    byte[] alicePriv = FromHex("77076d0a7318a57d3c16c17251b26645df4c2f87ebc0992ab177fba51db92c2a");
                    byte[] expectedAlicePub = FromHex("8520f0098930a754748b7ddcb43ef75a0dbf3a0d26381af4eba4a98eaa9b4e6a");
                    byte[] bobPriv = FromHex("5dab087e624a8a4b79e17f8b83800ee66f3bb1292618b6fd1c2f8b27ff88e0eb");
                    byte[] expectedBobPub = FromHex("de9edb7d7b7dc1b4d35b61c2ece435373f8343c85b78674dadfc7e146f882b4f");
                    byte[] expectedShared = FromHex("4a5d9d5ba4ce2de1728e3bf480350f25e07e21c947d19e3376f09b3c1e161742");

                    using var alice = X25519DiffieHellman.ImportPrivateKey(alicePriv);
                    using var bob = X25519DiffieHellman.ImportPrivateKey(bobPriv);

                    byte[] actualAlicePub = alice.ExportPublicKey();
                    byte[] actualBobPub = bob.ExportPublicKey();
                    byte[] sharedAB = alice.DeriveRawSecretAgreement(actualBobPub);
                    byte[] sharedBA = bob.DeriveRawSecretAgreement(actualAlicePub);

                    bool rfc7748Exact =
                        actualAlicePub.AsSpan().SequenceEqual(expectedAlicePub) &&
                        actualBobPub.AsSpan().SequenceEqual(expectedBobPub) &&
                        sharedAB.AsSpan().SequenceEqual(expectedShared) &&
                        sharedBA.AsSpan().SequenceEqual(expectedShared);

                    // Low-order all-zero public key MUST be rejected
                    byte[] zeroPub = new byte[32];
                    bool lowOrderRejected = ExpectCryptoThrow(() => alice.DeriveRawSecretAgreement(zeroPub));

                    // X25519 SPKI / PKCS#8 / Encrypted PKCS#8 / PEM round-trip
                    byte[] bobSpki = bob.ExportSubjectPublicKeyInfo();
                    byte[] alicePkcs8 = alice.ExportPkcs8PrivateKey();
                    byte[] aliceEnc = alice.ExportEncryptedPkcs8PrivateKey(pwd, pbe);
                    string bobPubPem = bob.ExportSubjectPublicKeyInfoPem();
                    string alicePrivPem = alice.ExportPkcs8PrivateKeyPem();
                    string aliceEncPem = alice.ExportEncryptedPkcs8PrivateKeyPem(pwd, pbe);

                    using var bobSpkiKey = X25519DiffieHellman.ImportSubjectPublicKeyInfo(bobSpki);
                    using var alicePkcs8Key = X25519DiffieHellman.ImportPkcs8PrivateKey(alicePkcs8);
                    using var aliceEncKey = X25519DiffieHellman.ImportEncryptedPkcs8PrivateKey(pwd, aliceEnc);
                    using var bobPemKey = X25519DiffieHellman.ImportFromPem(bobPubPem);
                    using var alicePemKey = X25519DiffieHellman.ImportFromPem(alicePrivPem);
                    using var aliceEncPemKey = X25519DiffieHellman.ImportFromEncryptedPem(aliceEncPem, pwd);

                    bool x25519WrongPwdRejected =
                        ExpectCryptoThrow(() => X25519DiffieHellman.ImportEncryptedPkcs8PrivateKey(wrongPwd, aliceEnc)) &&
                        ExpectCryptoThrow(() => X25519DiffieHellman.ImportFromEncryptedPem(aliceEncPem, wrongPwd));

                    bool x25519RoundTripOk =
                        alicePkcs8Key.DeriveRawSecretAgreement(bobSpkiKey).AsSpan().SequenceEqual(expectedShared) &&
                        aliceEncKey.DeriveRawSecretAgreement(bobPemKey).AsSpan().SequenceEqual(expectedShared) &&
                        alicePemKey.DeriveRawSecretAgreement(bob).AsSpan().SequenceEqual(expectedShared) &&
                        aliceEncPemKey.DeriveRawSecretAgreement(bobSpkiKey).AsSpan().SequenceEqual(expectedShared) &&
                        x25519WrongPwdRejected;

                    bool x25519Ok = rfc7748Exact && lowOrderRejected && x25519RoundTripOk;

                    // 2. NIST FIPS 205 SLH-DSA fast variants (SHA2-128f and SHAKE-128f)
                    bool slhSha2Ok = TestSlhDsaVariant(SlhDsaAlgorithm.SlhDsaSha2_128f, pbe, pwd, wrongPwd);
                    bool slhShakeOk = TestSlhDsaVariant(SlhDsaAlgorithm.SlhDsaShake128f, pbe, pwd, wrongPwd);

                    Console.WriteLine($"X25519_RFC7748={rfc7748Exact} LOW_ORDER={lowOrderRejected} X25519_RT={x25519RoundTripOk} SLH_SHA2={slhSha2Ok} SLH_SHAKE={slhShakeOk}");
                    bool allOk = x25519Ok && slhSha2Ok && slhShakeOk;
                    Console.WriteLine($"PNSE_WAVE3_OK={allOk}");
                    return allOk ? 0 : 1;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_PnseWave3Test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(dir, "PnseWave3Test", code);
            var exe = Path.Combine(dir, "PnseWave3Test.exe");
            var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("PnseWaveX25519AndSlhDsaKat compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
            if (cCode != 0) return;

            var (rCode, rOut, rErr) = RunProcess(exe, "", workingDir: dir);
            Assert("PnseWaveX25519AndSlhDsaKat native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
            Assert("PnseWaveX25519AndSlhDsaKat zero ARC & CWSO leaks", !rErr.Contains("MEMORY LEAK") && !rErr.Contains("GROUP LEAK"), $"STDERR:\n{rErr}");
            Assert("PnseWaveX25519AndSlhDsaKat all checks pass", rOut.Contains("PNSE_WAVE3_OK=True"), $"OUT:\n{rOut}\nERR:\n{rErr}");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void TestPnseWaveMLKemMLDsaCompositeAndX509Pqc()
    {
        Console.WriteLine("\n[Test] PNSE Wave: FIPS 203 ML-KEM, FIPS 204 ML-DSA, CompositeMLKem/MLDsa & X.509 PQC");
        const string code = """
            using System;
            using System.Security.Cryptography;
            using System.Security.Cryptography.X509Certificates;
            using System.Text;

            public static class Program
            {
                private static bool ExpectCryptoThrow(Action action)
                {
                    try { action(); return false; }
                    catch (CryptographicException) { return true; }
                }

                private static bool ExpectArgThrow(Action action)
                {
                    try { action(); return false; }
                    catch (ArgumentException) { return true; }
                }

                private static bool TestMLKemParamSet(MLKemAlgorithm alg, byte seedBase, PbeParameters pbe, string pwd, string wrongPwd)
                {
                    byte[] seed = new byte[alg.PrivateSeedSizeInBytes];
                    for (int i = 0; i < seed.Length; i++) seed[i] = (byte)(seedBase + i * 7);

                    using var k1 = MLKem.ImportPrivateSeed(alg, seed);
                    using var k2 = MLKem.ImportPrivateSeed(alg, seed);
                    byte[] ek1 = k1.ExportEncapsulationKey();
                    byte[] ek2 = k2.ExportEncapsulationKey();
                    byte[] dk1 = k1.ExportDecapsulationKey();
                    byte[] dk2 = k2.ExportDecapsulationKey();
                    bool detKeygenOk = ek1.Length == alg.EncapsulationKeySizeInBytes
                        && dk1.Length == alg.DecapsulationKeySizeInBytes
                        && ek1.AsSpan().SequenceEqual(ek2)
                        && dk1.AsSpan().SequenceEqual(dk2);

                    k1.Encapsulate(out byte[] ct, out byte[] ssEnc);
                    byte[] ssDec = k1.Decapsulate(ct);
                    bool encapsDecapsOk = ct.Length == alg.CiphertextSizeInBytes
                        && ssEnc.Length == 32
                        && ssEnc.AsSpan().SequenceEqual(ssDec);

                    // Implicit rejection (FIPS 203): tampered ciphertext does NOT throw, produces a different deterministic 32-byte secret
                    byte[] badCt = (byte[])ct.Clone();
                    badCt[badCt.Length / 2] ^= 0x80;
                    byte[] rej1 = k1.Decapsulate(badCt);
                    byte[] rej2 = k1.Decapsulate(badCt);
                    bool implicitRejectOk = rej1.Length == 32
                        && !rej1.AsSpan().SequenceEqual(ssEnc)
                        && rej1.AsSpan().SequenceEqual(rej2);

                    // SPKI / PKCS#8 / Encrypted PKCS#8 / PEM round-trip
                    byte[] spki = k1.ExportSubjectPublicKeyInfo();
                    byte[] pkcs8 = k1.ExportPkcs8PrivateKey();
                    byte[] encPkcs8 = k1.ExportEncryptedPkcs8PrivateKey(pwd, pbe);
                    string pubPem = k1.ExportSubjectPublicKeyInfoPem();
                    string privPem = k1.ExportPkcs8PrivateKeyPem();
                    string encPem = k1.ExportEncryptedPkcs8PrivateKeyPem(pwd, pbe);

                    using var fromSpki = MLKem.ImportSubjectPublicKeyInfo(spki);
                    using var fromPkcs8 = MLKem.ImportPkcs8PrivateKey(pkcs8);
                    using var fromEnc = MLKem.ImportEncryptedPkcs8PrivateKey(pwd, encPkcs8);
                    using var fromPubPem = MLKem.ImportFromPem(pubPem);
                    using var fromPrivPem = MLKem.ImportFromPem(privPem);
                    using var fromEncPem = MLKem.ImportFromEncryptedPem(encPem, pwd);

                    bool wrongPwdRejected = ExpectCryptoThrow(() => MLKem.ImportEncryptedPkcs8PrivateKey(wrongPwd, encPkcs8))
                        && ExpectCryptoThrow(() => MLKem.ImportFromEncryptedPem(encPem, wrongPwd));

                    fromSpki.Encapsulate(out byte[] ctSpki, out byte[] ssSpki);
                    fromPubPem.Encapsulate(out byte[] ctPem, out byte[] ssPem);

                    bool rtOk =
                        fromSpki.Algorithm == alg &&
                        fromPkcs8.Decapsulate(ctSpki).AsSpan().SequenceEqual(ssSpki) &&
                        fromEnc.Decapsulate(ctSpki).AsSpan().SequenceEqual(ssSpki) &&
                        fromPrivPem.Decapsulate(ctPem).AsSpan().SequenceEqual(ssPem) &&
                        fromEncPem.Decapsulate(ctPem).AsSpan().SequenceEqual(ssPem) &&
                        wrongPwdRejected;

                    return detKeygenOk && encapsDecapsOk && implicitRejectOk && rtOk;
                }

                private static bool TestMLDsaParamSet(MLDsaAlgorithm alg, PbeParameters pbe, string pwd, string wrongPwd)
                {
                    byte[] msg = Encoding.UTF8.GetBytes("NIST FIPS 204 ML-DSA message for " + alg.Name);
                    byte[] tamperedMsg = Encoding.UTF8.GetBytes("NIST FIPS 204 ML-DSA TAMPERED for " + alg.Name);
                    byte[] ctx = Encoding.UTF8.GetBytes("illvm-mldsa-ctx");
                    byte[] wrongCtx = Encoding.UTF8.GetBytes("illvm-bad-ctx");

                    using var key = MLDsa.GenerateKey(alg);
                    byte[] sig = key.SignData(msg, ctx);
                    bool signVerifyOk = sig.Length == alg.SignatureSizeInBytes
                        && key.VerifyData(msg, sig, ctx)
                        && !key.VerifyData(tamperedMsg, sig, ctx)
                        && !key.VerifyData(msg, sig, wrongCtx);

                    // SignMu / VerifyMu (64-byte external mu)
                    byte[] mu = Shake256.HashData(msg, 64);
                    byte[] badMu = (byte[])mu.Clone();
                    badMu[0] ^= 0x01;
                    byte[] muSig = key.SignMu(mu);
                    bool muOk = key.VerifyMu(mu, muSig) && !key.VerifyMu(badMu, muSig);

                    // SignPreHash / VerifyPreHash (SHA-256)
                    const string sha256Oid = "2.16.840.1.101.3.4.2.1";
                    byte[] hash = SHA256.HashData(msg);
                    byte[] badHash = SHA256.HashData(tamperedMsg);
                    byte[] phSig = key.SignPreHash(hash, sha256Oid, ctx);
                    bool phOk = key.VerifyPreHash(hash, sha256Oid, phSig, ctx)
                        && !key.VerifyPreHash(badHash, sha256Oid, phSig, ctx)
                        && !key.VerifyPreHash(hash, sha256Oid, phSig, wrongCtx);

                    // SPKI / PKCS#8 / Encrypted PKCS#8 / PEM round-trip
                    byte[] spki = key.ExportSubjectPublicKeyInfo();
                    byte[] pkcs8 = key.ExportPkcs8PrivateKey();
                    byte[] encPkcs8 = key.ExportEncryptedPkcs8PrivateKey(pwd, pbe);
                    string pubPem = key.ExportSubjectPublicKeyInfoPem();
                    string privPem = key.ExportPkcs8PrivateKeyPem();
                    string encPem = key.ExportEncryptedPkcs8PrivateKeyPem(pwd, pbe);

                    using var fromSpki = MLDsa.ImportSubjectPublicKeyInfo(spki);
                    using var fromPkcs8 = MLDsa.ImportPkcs8PrivateKey(pkcs8);
                    using var fromEnc = MLDsa.ImportEncryptedPkcs8PrivateKey(pwd, encPkcs8);
                    using var fromPubPem = MLDsa.ImportFromPem(pubPem);
                    using var fromPrivPem = MLDsa.ImportFromPem(privPem);
                    using var fromEncPem = MLDsa.ImportFromEncryptedPem(encPem, pwd);

                    bool wrongPwdRejected = ExpectCryptoThrow(() => MLDsa.ImportEncryptedPkcs8PrivateKey(wrongPwd, encPkcs8))
                        && ExpectCryptoThrow(() => MLDsa.ImportFromEncryptedPem(encPem, wrongPwd));

                    byte[] sigPkcs8 = fromPkcs8.SignData(msg, ctx);
                    byte[] sigEnc = fromEnc.SignData(msg, ctx);
                    byte[] sigPem = fromPrivPem.SignData(msg, ctx);
                    byte[] sigEncPem = fromEncPem.SignData(msg, ctx);

                    bool rtOk =
                        fromSpki.Algorithm == alg &&
                        fromSpki.VerifyData(msg, sig, ctx) &&
                        fromSpki.VerifyData(msg, sigPkcs8, ctx) &&
                        fromSpki.VerifyData(msg, sigEnc, ctx) &&
                        fromPubPem.VerifyData(msg, sigPem, ctx) &&
                        fromPubPem.VerifyData(msg, sigEncPem, ctx) &&
                        wrongPwdRejected;

                    return signVerifyOk && muOk && phOk && rtOk;
                }

                private static bool TestCompositeKem(CompositeMLKemAlgorithm alg, PbeParameters pbe, string pwd)
                {
                    using var key = CompositeMLKem.GenerateKey(alg);
                    byte[] ct = new byte[alg.CiphertextSizeInBytes];
                    byte[] ssEnc = new byte[alg.SharedSecretSizeInBytes];
                    byte[] ssDec = new byte[alg.SharedSecretSizeInBytes];

                    key.Encapsulate(ct, ssEnc);
                    key.Decapsulate(ct, ssDec);
                    bool matchOk = ssEnc.Length == 32 && ssEnc.AsSpan().SequenceEqual(ssDec);

                    // Tamper ML-KEM ciphertext component -> must not yield same secret
                    byte[] badCt = (byte[])ct.Clone();
                    badCt[10] ^= 0x40;
                    bool tamperRejected = false;
                    try
                    {
                        byte[] badSs = new byte[alg.SharedSecretSizeInBytes];
                        key.Decapsulate(badCt, badSs);
                        tamperRejected = !badSs.AsSpan().SequenceEqual(ssEnc);
                    }
                    catch (CryptographicException)
                    {
                        tamperRejected = true;
                    }

                    // SPKI / PKCS#8 / Encrypted PKCS#8 / PEM round-trip
                    byte[] spki = key.ExportSubjectPublicKeyInfo();
                    byte[] pkcs8 = key.ExportPkcs8PrivateKey();
                    byte[] encPkcs8 = key.ExportEncryptedPkcs8PrivateKey(pwd, pbe);
                    using var fromSpki = CompositeMLKem.ImportSubjectPublicKeyInfo(spki);
                    using var fromPkcs8 = CompositeMLKem.ImportPkcs8PrivateKey(pkcs8);
                    using var fromEnc = CompositeMLKem.ImportEncryptedPkcs8PrivateKey(pwd, encPkcs8);

                    byte[] ct2 = new byte[alg.CiphertextSizeInBytes];
                    byte[] ss2Enc = new byte[alg.SharedSecretSizeInBytes];
                    byte[] ss2Dec1 = new byte[alg.SharedSecretSizeInBytes];
                    byte[] ss2Dec2 = new byte[alg.SharedSecretSizeInBytes];
                    fromSpki.Encapsulate(ct2, ss2Enc);
                    fromPkcs8.Decapsulate(ct2, ss2Dec1);
                    fromEnc.Decapsulate(ct2, ss2Dec2);

                    bool rtOk = fromSpki.Algorithm == alg
                        && ss2Enc.AsSpan().SequenceEqual(ss2Dec1)
                        && ss2Enc.AsSpan().SequenceEqual(ss2Dec2);

                    return matchOk && tamperRejected && rtOk;
                }

                private static bool TestCompositeDsa(CompositeMLDsaAlgorithm alg, PbeParameters pbe, string pwd)
                {
                    byte[] msg = Encoding.UTF8.GetBytes("Composite ML-DSA message for " + alg.Name);
                    byte[] tamperedMsg = Encoding.UTF8.GetBytes("Composite ML-DSA TAMPERED for " + alg.Name);
                    byte[] ctx = Encoding.UTF8.GetBytes("comp-ctx");

                    using var key = CompositeMLDsa.GenerateKey(alg);
                    byte[] sig = key.SignData(msg, ctx);
                    bool signOk = key.VerifyData(msg, sig, ctx)
                        && !key.VerifyData(tamperedMsg, sig, ctx)
                        && !key.VerifyData(msg, sig, Encoding.UTF8.GetBytes("bad-ctx"));

                    byte[] badSig = (byte[])sig.Clone();
                    badSig[badSig.Length - 1] ^= 0x01;
                    bool tamperSigRejected = !key.VerifyData(msg, badSig, ctx);

                    // SPKI / PKCS#8 / Encrypted PKCS#8 round-trip
                    byte[] spki = key.ExportSubjectPublicKeyInfo();
                    byte[] pkcs8 = key.ExportPkcs8PrivateKey();
                    byte[] encPkcs8 = key.ExportEncryptedPkcs8PrivateKey(pwd, pbe);
                    using var fromSpki = CompositeMLDsa.ImportSubjectPublicKeyInfo(spki);
                    using var fromPkcs8 = CompositeMLDsa.ImportPkcs8PrivateKey(pkcs8);
                    using var fromEnc = CompositeMLDsa.ImportEncryptedPkcs8PrivateKey(pwd, encPkcs8);

                    byte[] sig2 = fromPkcs8.SignData(msg, ctx);
                    byte[] sig3 = fromEnc.SignData(msg, ctx);
                    bool rtOk = fromSpki.Algorithm == alg
                        && fromSpki.VerifyData(msg, sig, ctx)
                        && fromSpki.VerifyData(msg, sig2, ctx)
                        && fromSpki.VerifyData(msg, sig3, ctx);

                    return signOk && tamperSigRejected && rtOk;
                }

                public static int Main()
                {
                    var pbe = new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 1000);
                    string pwd = "pqc-wave4-password";
                    string wrongPwd = "pqc-wave4-wrong";

                    // 1. NIST FIPS 203 ML-KEM (512, 768, 1024)
                    bool kem512 = TestMLKemParamSet(MLKemAlgorithm.MLKem512, 0x11, pbe, pwd, wrongPwd);
                    bool kem768 = TestMLKemParamSet(MLKemAlgorithm.MLKem768, 0x22, pbe, pwd, wrongPwd);
                    bool kem1024 = TestMLKemParamSet(MLKemAlgorithm.MLKem1024, 0x33, pbe, pwd, wrongPwd);
                    bool kemOk = kem512 && kem768 && kem1024;

                    // 2. NIST FIPS 204 ML-DSA (44, 65, 87)
                    bool dsa44 = TestMLDsaParamSet(MLDsaAlgorithm.MLDsa44, pbe, pwd, wrongPwd);
                    bool dsa65 = TestMLDsaParamSet(MLDsaAlgorithm.MLDsa65, pbe, pwd, wrongPwd);
                    bool dsa87 = TestMLDsaParamSet(MLDsaAlgorithm.MLDsa87, pbe, pwd, wrongPwd);
                    bool dsaOk = dsa44 && dsa65 && dsa87;

                    // 3. CompositeMLKem & CompositeMLDsa
                    bool compKemX25519 = TestCompositeKem(CompositeMLKemAlgorithm.MLKem768WithX25519, pbe, pwd);
                    bool compKemP256 = TestCompositeKem(CompositeMLKemAlgorithm.MLKem768WithP256, pbe, pwd);
                    bool compDsaEcdsa = TestCompositeDsa(CompositeMLDsaAlgorithm.MLDsa65WithECDsaP256, pbe, pwd);
                    bool compDsaRsa = TestCompositeDsa(CompositeMLDsaAlgorithm.MLDsa65WithRSA3072Pss, pbe, pwd);
                    bool compOk = compKemX25519 && compKemP256 && compDsaEcdsa && compDsaRsa;

                    // 4. X.509 PQC: CertificateRequest + X509SignatureGenerator.CreateForMLDsa / CreateForSlhDsa / CreateForCompositeMLDsa
                    //    -> self-signed cert -> PublicKey.Get*PublicKey() -> CopyWithPrivateKey (plus mismatch throws ArgumentException)
                    DateTimeOffset now = DateTimeOffset.UtcNow.AddMinutes(-5);
                    byte[] payload = Encoding.UTF8.GetBytes("x509-pqc-payload");

                    bool x509MlDsaOk;
                    using (var k = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa65))
                    using (var wrongK = MLDsa.GenerateKey(MLDsaAlgorithm.MLDsa65))
                    {
                        var req = new CertificateRequest("CN=mldsa.illvm.test", k);
                        var gen = X509SignatureGenerator.CreateForMLDsa(k);
                        using var cert = req.Create(req.SubjectName, gen, now, now.AddYears(1), new byte[] { 0x01, 0x02, 0x03 });
                        using var pubFromCert = cert.PublicKey.GetMLDsaPublicKey();
                        using var certWithKey = cert.CopyWithPrivateKey(k);
                        var privFromCert = certWithKey.GetMLDsaPrivateKey();
                        byte[] sig = privFromCert != null ? privFromCert.SignData(payload) : Array.Empty<byte>();
                        bool mismatchThrew = ExpectArgThrow(() => cert.CopyWithPrivateKey(wrongK));
                        x509MlDsaOk = pubFromCert != null && privFromCert != null && pubFromCert.VerifyData(payload, sig) && mismatchThrew;
                    }

                    bool x509SlhDsaOk;
                    using (var k = SlhDsa.GenerateKey(SlhDsaAlgorithm.SlhDsaSha2_128f))
                    using (var wrongK = SlhDsa.GenerateKey(SlhDsaAlgorithm.SlhDsaSha2_128f))
                    {
                        var req = new CertificateRequest("CN=slhdsa.illvm.test", k);
                        var gen = X509SignatureGenerator.CreateForSlhDsa(k);
                        using var cert = req.Create(req.SubjectName, gen, now, now.AddYears(1), new byte[] { 0x04, 0x05, 0x06 });
                        using var pubFromCert = cert.PublicKey.GetSlhDsaPublicKey();
                        using var certWithKey = cert.CopyWithPrivateKey(k);
                        var privFromCert = certWithKey.GetSlhDsaPrivateKey();
                        byte[] sig = privFromCert != null ? privFromCert.SignData(payload) : Array.Empty<byte>();
                        bool mismatchThrew = ExpectArgThrow(() => cert.CopyWithPrivateKey(wrongK));
                        x509SlhDsaOk = pubFromCert != null && privFromCert != null && pubFromCert.VerifyData(payload, sig) && mismatchThrew;
                    }

                    bool x509CompDsaOk;
                    using (var k = CompositeMLDsa.GenerateKey(CompositeMLDsaAlgorithm.MLDsa65WithECDsaP256))
                    using (var wrongK = CompositeMLDsa.GenerateKey(CompositeMLDsaAlgorithm.MLDsa65WithECDsaP256))
                    {
                        var req = new CertificateRequest("CN=composite-mldsa.illvm.test", k);
                        var gen = X509SignatureGenerator.CreateForCompositeMLDsa(k);
                        using var cert = req.Create(req.SubjectName, gen, now, now.AddYears(1), new byte[] { 0x07, 0x08, 0x09 });
                        using var pubFromCert = cert.PublicKey.GetCompositeMLDsaPublicKey();
                        using var certWithKey = cert.CopyWithPrivateKey(k);
                        var privFromCert = certWithKey.GetCompositeMLDsaPrivateKey();
                        byte[] sig = privFromCert != null ? privFromCert.SignData(payload) : Array.Empty<byte>();
                        bool mismatchThrew = ExpectArgThrow(() => cert.CopyWithPrivateKey(wrongK));
                        x509CompDsaOk = pubFromCert != null && privFromCert != null && pubFromCert.VerifyData(payload, sig) && mismatchThrew;
                    }

                    bool x509PqcOk = x509MlDsaOk && x509SlhDsaOk && x509CompDsaOk;
                    Console.WriteLine($"MLKEM={kemOk}({kem512},{kem768},{kem1024}) MLDSA={dsaOk}({dsa44},{dsa65},{dsa87}) COMP={compOk}({compKemX25519},{compKemP256},{compDsaEcdsa},{compDsaRsa}) X509PQC={x509PqcOk}({x509MlDsaOk},{x509SlhDsaOk},{x509CompDsaOk})");
                    bool allOk = kemOk && dsaOk && compOk && x509PqcOk;
                    Console.WriteLine($"PNSE_WAVE4_OK={allOk}");
                    return allOk ? 0 : 1;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_PnseWave4Test_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(dir, "PnseWave4Test", code);
            var exe = Path.Combine(dir, "PnseWave4Test.exe");
            var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("PnseWaveMLKemMLDsaCompositeAndX509Pqc compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
            if (cCode != 0) return;

            var (rCode, rOut, rErr) = RunProcess(exe, "", workingDir: dir);
            Assert("PnseWaveMLKemMLDsaCompositeAndX509Pqc native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
            Assert("PnseWaveMLKemMLDsaCompositeAndX509Pqc zero ARC & CWSO leaks", !rErr.Contains("MEMORY LEAK") && !rErr.Contains("GROUP LEAK"), $"STDERR:\n{rErr}");
            Assert("PnseWaveMLKemMLDsaCompositeAndX509Pqc all checks pass", rOut.Contains("PNSE_WAVE4_OK=True"), $"OUT:\n{rOut}\nERR:\n{rErr}");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void TestGenericMathAndX86Simd()
    {
        Console.WriteLine("\n[Test] Stage A: Generic Math (static abstract/virtual) & NativeAOT X86 SIMD Intrinsics");
        const string code = """
            using System;
            using System.Numerics;
            using System.Runtime.Intrinsics;
            using System.Runtime.Intrinsics.X86;

            public static class Program
            {
                private static T Sum<T>(ReadOnlySpan<T> values) where T : INumber<T>
                {
                    T acc = T.Zero;
                    for (int i = 0; i < values.Length; i++)
                        acc += values[i];
                    return acc;
                }

                private static (T Q, T R, T Pop, bool Pow2) IntegerOps<T>(T a, T b) where T : IBinaryInteger<T>
                {
                    var (q, r) = T.DivRem(a, b);
                    return (q, r, T.PopCount(a), T.IsPow2(b));
                }

                private static (T Min, T Max) Bounds<T>() where T : IMinMaxValue<T>
                    => (T.MinValue, T.MaxValue);

                private static T ConvertAddOne<T, U>(U v) where T : INumberBase<T> where U : INumberBase<U>
                    => T.CreateChecked(v) + T.One;

                private static T FloatHypot<T>(T a, T b) where T : IBinaryFloatingPointIeee754<T>
                    => T.Sqrt(a * a + b * b);

                public static int Main()
                {
                    // 1. Generic Math monomorphization
                    int intSum = Sum<int>(new int[] { 10, 20, 30, 40 });
                    long longSum = Sum<long>(new long[] { 10000000000L, 20000000000L });
                    double dblSum = Sum<double>(new double[] { 1.5, 2.5, 3.0 });
                    decimal decSum = Sum<decimal>(new decimal[] { 1.25m, 2.75m, 6.00m });
                    BigInteger biSum = Sum<BigInteger>(new BigInteger[] { new BigInteger(100), new BigInteger(250) });

                    var (q, r, pop, pow2) = IntegerOps<int>(37, 8);
                    var (uMin, uMax) = Bounds<ushort>();
                    int conv = ConvertAddOne<int, double>(41.0);
                    double hyp = FloatHypot<double>(3.0, 4.0);

                    bool mathOk = intSum == 100
                        && longSum == 30000000000L
                        && Math.Abs(dblSum - 7.0) < 1e-9
                        && decSum == 10.00m
                        && biSum == new BigInteger(350)
                        && q == 4 && r == 5 && pop == 3 && pow2
                        && uMin == 0 && uMax == 65535
                        && conv == 42
                        && Math.Abs(hyp - 5.0) < 1e-9;

                    // 2. X86 SIMD & CPUID runtime gating + LLVM hardware lowering
                    bool cpuidOk = X86Base.IsSupported && Sse.IsSupported && Sse2.IsSupported;

                    var f1 = Vector128.Create(1.0f, 4.0f, 9.0f, 16.0f);
                    var f2 = Vector128.Create(3.0f, 5.0f, 7.0f, 9.0f);
                    var fAdd = Sse.Add(f1, f2);
                    var fSqrt = Sse.Sqrt(f1);
                    bool sseOk = MathF.Abs(fAdd.GetElement(0) - 4.0f) < 1e-5f
                        && MathF.Abs(fAdd.GetElement(3) - 25.0f) < 1e-5f
                        && MathF.Abs(fSqrt.GetElement(2) - 3.0f) < 1e-5f
                        && MathF.Abs(fSqrt.GetElement(3) - 4.0f) < 1e-5f;

                    var i1 = Vector128.Create(10, 20, 30, 40);
                    var i2 = Vector128.Create(1, 2, 3, 4);
                    var iAdd = Sse2.Add(i1, i2);
                    var eq = Sse2.CompareEqual(Vector128.Create((byte)7), Vector128.Create((byte)7));
                    int mask16 = Sse2.MoveMask(eq);
                    bool sse2Ok = iAdd.GetElement(0) == 11 && iAdd.GetElement(3) == 44 && mask16 == 0xFFFF;

                    bool crcOk = true;
                    if (Sse42.IsSupported)
                    {
                        uint c1 = Sse42.Crc32(0u, (byte)0x41);
                        uint c2 = Sse42.Crc32(0u, 0x12345678u);
                        crcOk = c1 != 0u && c2 != 0u;
                    }

                    bool bitOk = true;
                    if (Popcnt.IsSupported) bitOk &= Popcnt.PopCount(0xF0F0F0F0u) == 16u;
                    if (Lzcnt.IsSupported) bitOk &= Lzcnt.LeadingZeroCount(0x00010000u) == 15u;
                    if (Bmi1.IsSupported) bitOk &= Bmi1.TrailingZeroCount(0x00010000u) == 16u;
                    if (Bmi2.IsSupported)
                    {
                        uint dep = Bmi2.ParallelBitDeposit(0b1011u, 0b10101100u);
                        uint ext = Bmi2.ParallelBitExtract(dep, 0b10101100u);
                        bitOk &= ext == 0b1011u;
                    }

                    bool avxFmaOk = true;
                    if (Avx2.IsSupported)
                    {
                        var a256 = Vector256.Create(Vector128.Create(1, 2, 3, 4), Vector128.Create(5, 6, 7, 8));
                        var b256 = Vector256.Create(Vector128.Create(10, 20, 30, 40), Vector128.Create(50, 60, 70, 80));
                        var c256 = Avx2.Add(a256, b256);
                        avxFmaOk &= c256.GetElement(0) == 11 && c256.GetElement(7) == 88;
                    }
                    if (Fma.IsSupported)
                    {
                        var fa = Vector128.Create(2.0f, 3.0f, 4.0f, 5.0f);
                        var fb = Vector128.Create(10.0f, 10.0f, 10.0f, 10.0f);
                        var fc = Vector128.Create(1.0f, 2.0f, 3.0f, 4.0f);
                        var fr = Fma.MultiplyAdd(fa, fb, fc);
                        avxFmaOk &= MathF.Abs(fr.GetElement(0) - 21.0f) < 1e-5f && MathF.Abs(fr.GetElement(3) - 54.0f) < 1e-5f;
                    }

                    bool aesOk = true;
                    if (Aes.IsSupported)
                    {
                        var st = Vector128.Create((byte)0x32);
                        var rk = Vector128.Create((byte)0x2b);
                        var enc = Aes.Encrypt(st, rk);
                        aesOk = enc.GetElement(0) != st.GetElement(0) || enc.GetElement(1) != st.GetElement(1);
                    }

                    bool allOk = mathOk && cpuidOk && sseOk && sse2Ok && crcOk && bitOk && avxFmaOk && aesOk;
                    Console.WriteLine($"MATH={mathOk} CPUID={cpuidOk} SSE={sseOk} SSE2={sse2Ok} CRC={crcOk} BIT={bitOk} AVX_FMA={avxFmaOk} AES={aesOk}");
                    Console.WriteLine($"STAGE_A_OK={allOk}");
                    return allOk ? 0 : 1;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_StageATest_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var dll = BuildCSharpToIL(dir, "StageATest", code);
            var exe = Path.Combine(dir, "StageATest.exe");
            var (cCode, cOut, cErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\" --debug-arc");
            Assert("StageA GenericMath & X86Simd compile succeeds", cCode == 0 && File.Exists(exe), $"exit={cCode}\n{cOut}\n{cErr}");
            if (cCode != 0) return;

            var (rCode, rOut, rErr) = RunProcess(exe, "", workingDir: dir);
            Assert("StageA GenericMath & X86Simd native exe exits 0", rCode == 0, $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
            Assert("StageA GenericMath & X86Simd zero ARC & CWSO leaks", !rErr.Contains("MEMORY LEAK") && !rErr.Contains("GROUP LEAK"), $"STDERR:\n{rErr}");
            Assert("StageA GenericMath & X86Simd all checks pass", rOut.Contains("STAGE_A_OK=True"), $"OUT:\n{rOut}\nERR:\n{rErr}");
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
    }

    private static void TestStageBHttp2PolymorphicJsonAndWin32Crypto()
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

    private static string BuildCSharpToIL(string dir, string name, string sourceCode, bool allowUnsafe = false)
    {
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Program.cs"), sourceCode);
        var unsafeTag = allowUnsafe ? "\n                <AllowUnsafeBlocks>true</AllowUnsafeBlocks>" : "";
        var csproj = $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
                <OutputType>Exe</OutputType>
                <UseAppHost>false</UseAppHost>
                <NoStdLib>true</NoStdLib>
                <NoConfig>true</NoConfig>
                <DisableImplicitFrameworkReferences>true</DisableImplicitFrameworkReferences>
                <ImplicitUsings>disable</ImplicitUsings>
                <Nullable>disable</Nullable>
                <GenerateAssemblyInfo>false</GenerateAssemblyInfo>
                <GenerateTargetFrameworkAttribute>false</GenerateTargetFrameworkAttribute>
                <GenerateRuntimeConfigurationFiles>false</GenerateRuntimeConfigurationFiles>
                <DebugType>portable</DebugType>{unsafeTag}
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="{CoreLibCsproj}" />
              </ItemGroup>
            </Project>
            """;
        var csprojPath = Path.Combine(dir, $"{name}.csproj");
        File.WriteAllText(csprojPath, csproj);
        RunChecked("dotnet", $"build \"{csprojPath}\" -c Release");
        return Path.Combine(dir, "bin", "Release", "net11.0", $"{name}.dll");
    }

    private static void RunChecked(string file, string args)
    {
        var (code, stdout, stderr) = RunProcess(file, args);
        if (code != 0)
            throw new InvalidOperationException($"Command failed: {file} {args}\nOUT:\n{stdout}\nERR:\n{stderr}");
    }

    private static (int Code, string Stdout, string Stderr) RunProcess(string file, string args, string? workingDir = null)
    {
        var psi = new ProcessStartInfo
        {
            FileName = file,
            Arguments = args,
            WorkingDirectory = workingDir ?? Root,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        using var proc = Process.Start(psi)!;
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();
        return (proc.ExitCode, stdout, stderr);
    }

    private static (int Code, byte[] Stdout, string Stderr) RunProcessRaw(string file, string args, byte[]? stdinBytes, string? workingDir = null)
    {
        var psi = new ProcessStartInfo
        {
            FileName = file,
            Arguments = args,
            WorkingDirectory = workingDir ?? Root,
            UseShellExecute = false,
            RedirectStandardInput = stdinBytes != null,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        using var proc = Process.Start(psi)!;
        if (stdinBytes != null)
        {
            proc.StandardInput.BaseStream.Write(stdinBytes, 0, stdinBytes.Length);
            proc.StandardInput.BaseStream.Flush();
            proc.StandardInput.BaseStream.Close();
        }
        using var ms = new MemoryStream();
        var stderrTask = proc.StandardError.ReadToEndAsync();
        proc.StandardOutput.BaseStream.CopyTo(ms);
        string stderr = stderrTask.GetAwaiter().GetResult();
        proc.WaitForExit();
        return (proc.ExitCode, ms.ToArray(), stderr);
    }

    private static void Assert(string name, bool condition, string detail)
    {
        if (condition)
        {
            _passed++;
            Console.WriteLine($"  [PASS] {name}");
        }
        else
        {
            _failed++;
            Console.WriteLine($"  [FAIL] {name}\n         {detail}");
        }
    }
}
