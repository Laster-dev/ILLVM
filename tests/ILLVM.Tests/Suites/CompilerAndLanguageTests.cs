using System.Diagnostics;
using ILLVM.Tests.Framework;
using static ILLVM.Tests.Framework.TestHarness;

namespace ILLVM.Tests.Suites;

public static class CompilerAndLanguageTests
{
    [IllvmTest("compiler", Name = "M6InterfacesWeakRefForeachAndArgs", Order = 100)]
    public static void TestM6InterfacesWeakRefForeachAndArgs()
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

    [IllvmTest("compiler", Name = "Phase1ExceptionsUsingAndIsInst", Order = 110)]
    public static void TestPhase1ExceptionsUsingAndIsInst()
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

    [IllvmTest("compiler", Name = "Phase14DelegatesNullableSpanAndArray", Order = 120)]
    public static void TestPhase14DelegatesNullableSpanAndArray()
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

    [IllvmTest("compiler", Name = "ValidatorRejectsForbiddenFeatures", Order = 999)]
    public static void TestValidatorRejectsForbiddenFeatures()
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

    [IllvmTest("compiler", Name = "Phase6EscapeAnalysis", Order = 130)]
    public static void TestPhase6EscapeAnalysis()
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

    [IllvmTest("compiler", Name = "YieldIterators", Order = 140)]
    public static void TestYieldIterators()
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

    [IllvmTest("compiler", Name = "UnsafePointers", Order = 150)]
    public static void TestUnsafePointers()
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

    [IllvmTest("compiler", Name = "ConstrainedReflection", Order = 160)]
    public static void TestConstrainedReflection()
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

    [IllvmTest("compiler", Name = "SwarmReflectionAndIlStructArc", Order = 170)]
    public static void TestSwarmReflectionAndIlStructArc()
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

    [IllvmTest("compiler", Name = "SwarmShardedMultiTuBuildAndThreadStatic", Order = 180)]
    public static void TestSwarmShardedMultiTuBuildAndThreadStatic()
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

    [IllvmTest("compiler", Name = "GenericMathAndX86Simd", Order = 190)]
    public static void TestGenericMathAndX86Simd()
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

    [IllvmTest("compiler", Name = "Vector512Avx512AndNCryptHw", Order = 195)]
    public static void TestVector512Avx512AndNCryptHw()
    {
        Console.WriteLine("\n[Test] Phase 2: Vector512<T> / Avx512F Hardware Lowering & Win32 NCrypt Hardware Sign/Verify");
        const string code = """
            using System;
            using System.Runtime.Intrinsics;
            using System.Runtime.Intrinsics.X86;
            using System.Security.Cryptography;

            public static class Program
            {
                public static int Main()
                {
                    var a = Vector512.Create(2.0f);
                    var b = Vector512.Create(3.0f);
                    var c = Vector512.Create(1.0f);
                    var sum = Vector512.Add(a, b);
                    var prod = Vector512.Multiply(a, b);
                    bool vecOk = Vector512<float>.Count == 16
                        && MathF.Abs(sum.GetElement(0) - 5.0f) < 1e-5f
                        && MathF.Abs(sum.GetElement(15) - 5.0f) < 1e-5f
                        && MathF.Abs(prod.GetElement(7) - 6.0f) < 1e-5f;

                    bool avx512Ok = true;
                    if (Avx512F.IsSupported)
                    {
                        var fma = Avx512F.FusedMultiplyAdd(a, b, c);
                        var sub = Avx512F.Subtract(Vector512.Create(10), Vector512.Create(3));
                        avx512Ok = MathF.Abs(fma.GetElement(0) - 7.0f) < 1e-5f
                            && MathF.Abs(fma.GetElement(15) - 7.0f) < 1e-5f
                            && sub.GetElement(0) == 7 && sub.GetElement(15) == 7;
                    }

                    bool x25519CngOk;
                    using (var k = CngKey.Create(new CngAlgorithm("X25519")))
                    using (var dh = new X25519DiffieHellmanCng(k))
                    {
                        x25519CngOk = dh.GetKey() != null;
                    }

                    bool allOk = vecOk && avx512Ok && x25519CngOk;
                    Console.WriteLine($"VEC512={vecOk} AVX512F({Avx512F.IsSupported})={avx512Ok} X25519CNG={x25519CngOk}");
                    Console.WriteLine($"PHASE2_OK={allOk}");
                    return allOk ? 0 : 1;
                }
            }
            """;

        CompileAndRunArcTest("Phase2 Vector512/Avx512/NCrypt", "Phase2Vec512Test", code, "PHASE2_OK=True");
    }

    [IllvmTest("compiler", Name = "RealWorldOssCompilerAndBclFixes", Order = 196)]
    public static void TestRealWorldOssCompilerAndBclFixes()
    {
        Console.WriteLine("\n[Test] Real-World OSS Regressions: constrained GetType, open generic typeof, IDictionary, BigInteger, MemoryMarshal");
        const string code = """
            using System;
            using System.Collections;
            using System.Collections.Generic;
            using System.Numerics;
            using System.Runtime.InteropServices;

            public class BaseParser { }
            public sealed class DerivedParser : BaseParser { }
            public struct TinyVal { public int X; }

            public static class GenericFinder
            {
                public static T? FindExact<T>(List<BaseParser> list) where T : class
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        var item = list[i];
                        if (item.GetType() == typeof(T))
                            return item as T;
                    }
                    return null;
                }

                public static Type GetConstrainedType<T>(T value) => value!.GetType();
            }

            public static class Program
            {
                public static int Main()
                {
                    // 1. Markdig bug: constrained. T + Object.GetType() on ref & value types
                    var parsers = new List<BaseParser> { new BaseParser(), new DerivedParser() };
                    bool findOk = GenericFinder.FindExact<DerivedParser>(parsers) != null
                        && GenericFinder.GetConstrainedType<BaseParser>(parsers[1]) == typeof(DerivedParser)
                        && GenericFinder.GetConstrainedType<int>(42) == typeof(int)
                        && GenericFinder.GetConstrainedType<TinyVal>(new TinyVal { X = 7 }) == typeof(TinyVal);

                    // 2. Tomlyn bug: open generic typeof(List<>) / typeof(Dictionary<,>)
                    Type openList = typeof(List<>);
                    Type openDict = typeof(Dictionary<,>);
                    bool openGenOk = openList != null && openDict != null && openList != openDict;

                    // 3. RuntimeTypeHandle.Value, Type.IsSubclassOf, MemoryMarshal.GetArrayDataReference<string>
                    bool typeOk = typeof(DerivedParser).IsSubclassOf(typeof(BaseParser))
                        && !typeof(BaseParser).IsSubclassOf(typeof(DerivedParser))
                        && typeof(DerivedParser).TypeHandle.Value != IntPtr.Zero
                        && typeof(DerivedParser).TypeHandle.Value == Type.GetTypeHandle(parsers[1]).Value;
                    string[] arr = new[] { "alpha", "beta" };
                    ref string r0 = ref MemoryMarshal.GetArrayDataReference(arr);
                    bool marshalOk = r0 == "alpha";

                    // 4. Non-generic IDictionary / IDictionaryEnumerator on Dictionary<TKey, TValue>
                    var dict = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 };
                    IDictionary idict = dict;
                    idict.Add("c", 3);
                    int sum = 0;
                    IDictionaryEnumerator en = idict.GetEnumerator();
                    while (en.MoveNext()) sum += (int)en.Value!;
                    bool idictOk = idict.Contains("c") && sum == 6 && idict.Keys.Count == 3 && idict.Values.Count == 3;

                    // 5. BigInteger implicit byte/ushort & explicit int/long/double/float + Exception.Data + GC memory pressure
                    byte bVal = 200;
                    ushort uVal = 60000;
                    BigInteger bi = (BigInteger)bVal + uVal + 1000000L;
                    bool bigOk = (int)bi == 1060200 && (long)bi == 1060200L && Math.Abs((double)bi - 1060200.0) < 0.01 && MathF.Abs((float)bi - 1060200.0f) < 1.0f;

                    var ex = new InvalidOperationException("boom");
                    ex.Data["code"] = 404;
                    bool exDataOk = (int)ex.Data["code"]! == 404;

                    GC.AddMemoryPressure(1024);
                    GC.RemoveMemoryPressure(1024);

                    bool allOk = findOk && openGenOk && typeOk && marshalOk && idictOk && bigOk && exDataOk;
                    Console.WriteLine($"FIND={findOk} OPENGEN={openGenOk} TYPE={typeOk} MARSHAL={marshalOk} IDICT={idictOk} BIG={bigOk} EXDATA={exDataOk}");
                    Console.WriteLine($"REALWORLD_REG_OK={allOk}");
                    return allOk ? 0 : 1;
                }
            }
            """;

        CompileAndRunArcTest("Real-World OSS Regressions", "RealWorldOssRegTest", code, "REALWORLD_REG_OK=True");
    }

    [IllvmTest("compiler", Name = "AwAuiMilestoneCompilerAndRuntimeFixes", Order = 197)]
    public static void TestAwAuiMilestoneCompilerAndRuntimeFixes()
    {
        Console.WriteLine("\n[Test] AwAUI Milestone Regressions: ModuleInitializer, Delegate.GetInvocationList, CRTP Dispose, isinst mangling, StackCheck, Vector128");
        const string code = """
            using System;
            using System.Collections.Frozen;
            using System.Collections.Generic;
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;
            using System.Runtime.Intrinsics;

            public static class BootHook
            {
                public static int BootOrder;
                [ModuleInitializer]
                internal static void Init() { BootOrder = 42; }
            }

            public abstract class CrtpBase<TSelf> : IDisposable where TSelf : CrtpBase<TSelf>
            {
                public bool Disposed;
                public void Dispose() { Disposed = true; }
            }
            public sealed class ConcreteBuilder : CrtpBase<ConcreteBuilder> { }

            public static class Program
            {
                public static int Main()
                {
                    bool modInitOk = BootHook.BootOrder == 42;

                    // Delegate.GetInvocationList (single + multicast)
                    int sum = 0;
                    Action single = () => sum += 1;
                    Action multi = single + (() => sum += 10);
                    Delegate[] sList = single.GetInvocationList();
                    Delegate[] mList = multi.GetInvocationList();
                    foreach (Action a in mList) a();
                    bool delOk = sList.Length == 1 && mList.Length == 2 && sum == 11;

                    // CRTP inherited Dispose()
                    bool crtpOk;
                    var b = new ConcreteBuilder();
                    b.Dispose();
                    crtpOk = b.Disposed;

                    // isinst mangling collision: KeyValuePair<string, string>[] vs KeyValuePair<string, string[]>
                    object o1 = new KeyValuePair<string, string>[1];
                    object o2 = new KeyValuePair<string, string[]>("k", new[] { "v" });
                    bool isInstOk = (o1 is KeyValuePair<string, string>[]) && !(o1 is KeyValuePair<string, string[]>)
                        && (o2 is KeyValuePair<string, string[]>) && !(o2 is KeyValuePair<string, string>[]);

                    // Real Win32 GetCurrentThreadStackLimits
                    bool stackOk = RuntimeHelpers.TryEnsureSufficientExecutionStack();

                    // Vector128 operators + FrozenDictionary AlternateLookup + CollectionsMarshal.SetCount
                    var v = (Vector128.Create(2f) + Vector128<float>.One) * Vector128.Create(4f);
                    bool vecOk = MathF.Abs(v.GetElement(0) - 12f) < 1e-5f;

                    var fd = new Dictionary<string, int>(StringComparer.Ordinal) { ["hello"] = 7 }.ToFrozenDictionary(StringComparer.Ordinal);
                    var alt = fd.GetAlternateLookup<ReadOnlySpan<char>>();
                    bool altOk = alt.TryGetValue("hello".AsSpan(), out int val) && val == 7;

                    var list = new List<int>();
                    CollectionsMarshal.SetCount(list, 3);
                    list[2] = 99;
                    bool marshalOk = list.Count == 3 && list[2] == 99;

                    bool allOk = modInitOk && delOk && crtpOk && isInstOk && stackOk && vecOk && altOk && marshalOk;
                    Console.WriteLine($"MODINIT={modInitOk} DEL={delOk} CRTP={crtpOk} ISINST={isInstOk} STACK={stackOk} VEC={vecOk} ALT={altOk} MARSHAL={marshalOk}");
                    Console.WriteLine($"AWAUI_REG_OK={allOk}");
                    return allOk ? 0 : 1;
                }
            }
            """;

        CompileAndRunArcTest("AwAUI Milestone Regressions", "AwAuiRegTest", code, "AWAUI_REG_OK=True");
    }

    [IllvmTest("compiler", Name = "FeatureSwitchAndConstructedTypeTrimming", Order = 266)]
    public static void TestFeatureSwitchAndTrimming()
    {
        Console.WriteLine();
        Console.WriteLine("[Test] FeatureSwitch Compile-Time Folding, Transitive Wrappers & Unconstructed Type Trimming");

        const string code = """
            using System;
            using System.Diagnostics.CodeAnalysis;

            public static class FeatureFlags
            {
                [FeatureSwitchDefinition("MyApp.Extra.Enabled")]
                public static bool IsExtraEnabled { get; } =
                    !AppContext.TryGetSwitch("MyApp.Extra.Enabled", out bool enabled) || enabled;

                public static bool RuntimeRequested;
                public static bool UseExtra => IsExtraEnabled && RuntimeRequested;
            }

            public sealed class DeadSubsystem : IDisposable
            {
                public static int CctorRan;
                static DeadSubsystem() { CctorRan = 1; }
                public void RunDeadWork() { Console.WriteLine("SHOULD_BE_TRIMMED_EXTRA"); }
                public void Dispose() { Console.WriteLine("SHOULD_BE_TRIMMED_DISPOSE"); }
            }

            public sealed class DeadLinuxBackend
            {
                public void RunLinuxOnly() { Console.WriteLine("SHOULD_BE_TRIMMED_LINUX"); }
            }

            public static class Program
            {
                private static DeadSubsystem? s_unusedField;

                public static int Main()
                {
                    FeatureFlags.RuntimeRequested = true;
                    if (FeatureFlags.UseExtra)
                    {
                        s_unusedField = new DeadSubsystem();
                        s_unusedField.RunDeadWork();
                    }
                    if (OperatingSystem.IsLinux())
                    {
                        new DeadLinuxBackend().RunLinuxOnly();
                    }
                    bool ok = !FeatureFlags.IsExtraEnabled && !FeatureFlags.UseExtra && s_unusedField == null;
                    Console.WriteLine($"TRIM_OK={ok}");
                    return ok ? 0 : 1;
                }
            }
            """;

        var dir = Path.Combine(Path.GetTempPath(), "ILLVM_FeatureSwitchTrimTest");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        var dll = BuildCSharpToIL(dir, "FeatureSwitchTrimTest", code);
        var exe = Path.Combine(dir, "FeatureSwitchTrimTest.exe");
        var ir = Path.Combine(dir, "FeatureSwitchTrimTest.ll");
        var (cCode, cOut, cErr) = RunProcess(
            CompilerExe,
            $"\"{dll}\" -o \"{exe}\" --emit-ir \"{ir}\" --runtime \"{RuntimeDir}\" -Oz --feature-switch MyApp.Extra.Enabled=false");
        Assert("FeatureSwitchTrimTest compiles with --feature-switch & -Oz", cCode == 0, $"exit={cCode}\nOUT:\n{cOut}\nERR:\n{cErr}");

        var irText = File.ReadAllText(ir);
        Assert("DeadSubsystem.RunDeadWork trimmed from IR", !irText.Contains("DeadSubsystem__RunDeadWork"), "DeadSubsystem.RunDeadWork was not trimmed");
        Assert("DeadSubsystem.Dispose trimmed from IR (unconstructed class)", !irText.Contains("DeadSubsystem__Dispose"), "DeadSubsystem.Dispose was not trimmed");
        Assert("DeadSubsystem..cctor trimmed from IR (unconstructed class)", !irText.Contains("DeadSubsystem___cctor"), "DeadSubsystem..cctor was not trimmed");
        Assert("DeadLinuxBackend.RunLinuxOnly trimmed from IR on Windows", !irText.Contains("DeadLinuxBackend__RunLinuxOnly"), "DeadLinuxBackend.RunLinuxOnly was not trimmed");

        var (rCode, rOut, rErr) = RunProcess(exe, "");
        Assert("FeatureSwitchTrimTest executes cleanly with TRIM_OK=True", rCode == 0 && rOut.Contains("TRIM_OK=True"), $"exit={rCode}\nOUT:\n{rOut}\nERR:\n{rErr}");
    }

}
