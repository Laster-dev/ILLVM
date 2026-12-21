using System.Collections.Immutable;
using System.Diagnostics;
using ILLVM.Analyzers;
using ILLVM.Compiler.Analysis;
using ILLVM.Compiler.Validation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Mono.Cecil;

namespace ILLVM.Analyzers.Tests;

internal static class Program
{
    private static int _passed;
    private static int _failed;
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string CoreLibDll = Path.Combine(RepoRoot, "src", "ILLVM.CoreLib", "bin", "Release", "net11.0", "ILLVM.CoreLib.dll");
    private static readonly string CompilerExe = Path.Combine(RepoRoot, "src", "ILLVM.Compiler", "bin", "Release", "net11.0", "illvm.exe");
    private static readonly string RuntimeDir = Path.Combine(RepoRoot, "runtime");

    public static async Task<int> Main()
    {
        Console.WriteLine("=== ILLVM ARC Cycle Static Analysis Test Suite (ILLVM010) ===");

        // --- Part 1: Roslyn ArcCycleAnalyzer tests ---
        await TestRoslynDirectSelfCycle();
        await TestRoslynMutualCycle();
        await TestRoslynTransitiveCycle();
        await TestRoslynCollectionMediatedCycle();
        await TestRoslynArrayAndDictionaryCycle();
        await TestRoslynStructMediatedCycle();
        await TestRoslynInheritanceCycle();
        await TestRoslynGenericSelfCycle();
        await TestRoslynWeakReferenceBreaksCycle();
        await TestRoslynWeakRefBreaksCycle();
        await TestRoslynStaticFieldNoFalsePositive();
        await TestRoslynAcyclicAndIgnoredTypesNoFalsePositive();
        await TestRoslynAsyncUnobservedTaskWarning();

        // --- Part 2: ILLVM Compiler ILValidator / ArcCycleDetector tests ---
        TestCompilerDirectSelfCycle();
        TestCompilerMutualCycle();
        TestCompilerCollectionMediatedCycle();
        TestCompilerStructMediatedCycle();
        TestCompilerWeakReferenceBreaksCycle();
        TestCompilerStaticAndAcyclicNoFalsePositive();
        TestCompilerEndToEndIllvmExeWarnsWithoutFailing();

        // --- Part 3: Audit ILLVM.CoreLib.dll ---
        AuditCoreLibCycles();

        Console.WriteLine($"\n=== Summary: {_passed} passed, {_failed} failed ===");
        return _failed == 0 ? 0 : 1;
    }

    // =========================================================================
    // Part 1: Roslyn Analyzer Tests
    // =========================================================================

    private static async Task TestRoslynDirectSelfCycle()
    {
        const string code = """
            public class Node
            {
                public Node? Next;
                public int Value;
            }
            """;

        var diags = await RunRoslynAnalyzerAsync(code);
        Assert("Roslyn: Direct self-cycle emits ILLVM010", diags.Length == 1, FormatDiags(diags));
        Assert("Roslyn: Direct self-cycle is Warning", diags.Length > 0 && diags[0].Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Warning, FormatDiags(diags));
        Assert("Roslyn: Direct self-cycle message contains 'Node -> Node' and 'Next'",
            diags.Length > 0 && diags[0].GetMessage().Contains("Node -> Node") && diags[0].GetMessage().Contains("Next"),
            FormatDiags(diags));
    }

    private static async Task TestRoslynMutualCycle()
    {
        const string code = """
            public class Alpha
            {
                public Beta? Partner;
            }
            public class Beta
            {
                public Alpha? Owner;
            }
            """;

        var diags = await RunRoslynAnalyzerAsync(code);
        Assert("Roslyn: Mutual cycle (A <-> B) emits ILLVM010", diags.Length == 1, FormatDiags(diags));
        Assert("Roslyn: Mutual cycle message contains Alpha, Beta, Partner, Owner",
            diags.Length > 0 &&
            diags[0].GetMessage().Contains("Alpha") &&
            diags[0].GetMessage().Contains("Beta") &&
            diags[0].GetMessage().Contains("Partner") &&
            diags[0].GetMessage().Contains("Owner"),
            FormatDiags(diags));
    }

    private static async Task TestRoslynTransitiveCycle()
    {
        const string code = """
            public class A { public B? ToB; }
            public class B { public C? ToC; }
            public class C { public A? ToA; }
            """;

        var diags = await RunRoslynAnalyzerAsync(code);
        Assert("Roslyn: Transitive cycle (A -> B -> C -> A) emits ILLVM010", diags.Length == 1, FormatDiags(diags));
        Assert("Roslyn: Transitive cycle message contains A, B, C",
            diags.Length > 0 &&
            diags[0].GetMessage().Contains("A -> B -> C -> A"),
            FormatDiags(diags));
    }

    private static async Task TestRoslynCollectionMediatedCycle()
    {
        const string code = """
            using System.Collections.Generic;

            public class Parent
            {
                public List<Child> Children { get; } = new();
            }
            public class Child
            {
                public Parent? Parent;
            }
            """;

        var diags = await RunRoslynAnalyzerAsync(code);
        Assert("Roslyn: List<Child> collection-mediated cycle emits ILLVM010", diags.Length == 1, FormatDiags(diags));
        Assert("Roslyn: Collection cycle message mentions Parent, Child, Children",
            diags.Length > 0 &&
            diags[0].GetMessage().Contains("Parent") &&
            diags[0].GetMessage().Contains("Child") &&
            diags[0].GetMessage().Contains("Children"),
            FormatDiags(diags));
    }

    private static async Task TestRoslynArrayAndDictionaryCycle()
    {
        const string code = """
            using System.Collections.Generic;

            public class Graph
            {
                public Dictionary<string, Vertex>? Vertices;
            }
            public class Vertex
            {
                public Graph? Owner;
            }

            public class Folder
            {
                public Item[]? Items;
            }
            public class Item
            {
                public Folder? Container;
            }
            """;

        var diags = await RunRoslynAnalyzerAsync(code);
        Assert("Roslyn: Dictionary<K,V> and T[] cycles both emit ILLVM010 (2 warnings)", diags.Length == 2, FormatDiags(diags));
    }

    private static async Task TestRoslynStructMediatedCycle()
    {
        const string code = """
            public struct Handle
            {
                public Target? Ref;
            }
            public class Holder
            {
                public Handle Link;
            }
            public class Target
            {
                public Holder? Back;
            }
            """;

        var diags = await RunRoslynAnalyzerAsync(code);
        Assert("Roslyn: Struct-mediated cycle emits ILLVM010", diags.Length == 1, FormatDiags(diags));
        Assert("Roslyn: Struct-mediated cycle mentions Link.Ref",
            diags.Length > 0 && diags[0].GetMessage().Contains("Link.Ref"),
            FormatDiags(diags));
    }

    private static async Task TestRoslynInheritanceCycle()
    {
        const string code = """
            public class BaseNode
            {
                public int Id;
            }
            public class DerivedNode : BaseNode
            {
                public BaseNode? Parent;
            }
            public class LeafNode : BaseNode
            {
                public string? Name;
            }
            """;

        var diags = await RunRoslynAnalyzerAsync(code);
        Assert("Roslyn: Inheritance polymorphic cycle (Derived : Base, field Base) emits ILLVM010", diags.Length == 1, FormatDiags(diags));
        Assert("Roslyn: LeafNode is NOT blamed in Derived/Base cycle",
            diags.Length > 0 && !diags[0].GetMessage().Contains("LeafNode"),
            FormatDiags(diags));
    }

    private static async Task TestRoslynGenericSelfCycle()
    {
        const string code = """
            public class LinkedNode<T>
            {
                public T? Value;
                public LinkedNode<T>? Next;
            }
            """;

        var diags = await RunRoslynAnalyzerAsync(code);
        Assert("Roslyn: Generic class self-cycle emits ILLVM010", diags.Length == 1, FormatDiags(diags));
    }

    private static async Task TestRoslynWeakReferenceBreaksCycle()
    {
        const string code = """
            using System;
            using System.Collections.Generic;

            public class Parent
            {
                public List<Child> Children = new();
            }
            public class Child
            {
                public WeakReference<Parent>? Parent;
            }
            """;

        var diags = await RunRoslynAnalyzerAsync(code);
        Assert("Roslyn: WeakReference<T> breaks cycle (0 warnings)", diags.Length == 0, FormatDiags(diags));
    }

    private static async Task TestRoslynWeakRefBreaksCycle()
    {
        const string code = """
            public sealed class WeakRef<T> where T : class
            {
                private System.IntPtr _ptr;
            }
            public class Owner
            {
                public Member? Member;
            }
            public class Member
            {
                public WeakRef<Owner>? BackRef;
            }
            """;

        var diags = await RunRoslynAnalyzerAsync(code);
        Assert("Roslyn: WeakRef<T> breaks cycle (0 warnings)", diags.Length == 0, FormatDiags(diags));
    }

    private static async Task TestRoslynStaticFieldNoFalsePositive()
    {
        const string code = """
            public class Singleton
            {
                public static Singleton? Instance;
                public int Count;
            }
            """;

        var diags = await RunRoslynAnalyzerAsync(code);
        Assert("Roslyn: static self-reference does NOT trigger ILLVM010", diags.Length == 0, FormatDiags(diags));
    }

    private static async Task TestRoslynAcyclicAndIgnoredTypesNoFalsePositive()
    {
        const string code = """
            using System;
            using System.Collections.Generic;

            public unsafe class SafeGraph
            {
                public object? Anything;
                public string? Label;
                public Exception? LastError;
                public IntPtr Handle;
                public int* RawPtr;
                public List<Leaf> Leaves = new();
            }
            public class Leaf
            {
                public int Value;
                public string? Text;
            }
            public static class StaticHelper
            {
                public static SafeGraph? Global;
            }
            """;

        var diags = await RunRoslynAnalyzerAsync(code);
        Assert("Roslyn: Acyclic DAG / object / string / Exception / IntPtr / pointers -> 0 warnings", diags.Length == 0, FormatDiags(diags));
    }

    private static async Task TestRoslynAsyncUnobservedTaskWarning()
    {
        const string code = """
            using System.Threading.Tasks;
            public static class AsyncDemo
            {
                private static Task DoWorkAsync() => Task.CompletedTask;
                private static ValueTask<int> GetValueAsync() => new ValueTask<int>(42);

                public static async Task RunAsync()
                {
                    DoWorkAsync();          // ILLVM011
                    GetValueAsync();        // ILLVM011
                    _ = DoWorkAsync();      // explicit discard -> ok
                    var t = DoWorkAsync();  // assigned -> ok
                    await t;
                    await GetValueAsync();  // awaited -> ok
                }
            }
            """;

        var tree = CSharpSyntaxTree.ParseText(code);
        var compilation = CSharpCompilation.Create(
            "AsyncArcTestAssembly",
            new[] { tree },
            GetHostMetadataReferences(),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var withAnalyzers = compilation.WithAnalyzers(ImmutableArray.Create<DiagnosticAnalyzer>(new AsyncArcAnalyzer()));
        var diags = (await withAnalyzers.GetAnalyzerDiagnosticsAsync()).Where(d => d.Id == "ILLVM011").ToImmutableArray();
        Assert("Roslyn: Unobserved Task & ValueTask emit ILLVM011 (2 warnings)", diags.Length == 2, FormatDiags(diags));
        Assert("Roslyn: ILLVM011 is Warning severity", diags.Length == 2 && diags.All(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Warning), FormatDiags(diags));
    }

    // =========================================================================
    // Part 2: Compiler ILValidator / ArcCycleDetector Tests
    // =========================================================================

    private static void TestCompilerDirectSelfCycle()
    {
        const string code = """
            using System;
            public class Node { public Node Next; }
            public static class Prog
            {
                public static int Main()
                {
                    var n = new Node();
                    n.Next = null;
                    return 0;
                }
            }
            """;

        var diags = RunCompilerCycleDetector(code);
        Assert("Compiler: Direct self-cycle emits ILLVM010", diags.Count == 1, FormatCompilerDiags(diags));
        Assert("Compiler: Direct self-cycle is Warning severity",
            diags.Count > 0 && diags[0].Severity == ILLVM.Compiler.Validation.DiagnosticSeverity.Warning,
            FormatCompilerDiags(diags));
        Assert("Compiler: Direct self-cycle message contains 'Node -> Node' and 'Next'",
            diags.Count > 0 && diags[0].Message.Contains("Node -> Node") && diags[0].Message.Contains("Next"),
            FormatCompilerDiags(diags));
    }

    private static void TestCompilerMutualCycle()
    {
        const string code = """
            using System;
            public class A { public B BRef; }
            public class B { public A ARef; }
            public static class Prog
            {
                public static int Main()
                {
                    var a = new A();
                    var b = new B();
                    a.BRef = b;
                    return 0;
                }
            }
            """;

        var diags = RunCompilerCycleDetector(code);
        Assert("Compiler: Mutual cycle (A <-> B) emits ILLVM010", diags.Count == 1, FormatCompilerDiags(diags));
        Assert("Compiler: Mutual cycle mentions A, B, BRef, ARef",
            diags.Count > 0 && diags[0].Message.Contains("BRef") && diags[0].Message.Contains("ARef"),
            FormatCompilerDiags(diags));
    }

    private static void TestCompilerCollectionMediatedCycle()
    {
        const string code = """
            using System;
            using System.Collections.Generic;
            public class Parent { public List<Child> Children; }
            public class Child { public Parent Owner; }
            public static class Prog
            {
                public static int Main()
                {
                    var p = new Parent();
                    p.Children = new List<Child>();
                    return 0;
                }
            }
            """;

        var diags = RunCompilerCycleDetector(code);
        Assert("Compiler: List<Child> collection-mediated cycle emits ILLVM010", diags.Count == 1, FormatCompilerDiags(diags));
        Assert("Compiler: Collection cycle mentions Parent, Child, Children",
            diags.Count > 0 && diags[0].Message.Contains("Parent") && diags[0].Message.Contains("Child") && diags[0].Message.Contains("Children"),
            FormatCompilerDiags(diags));
    }

    private static void TestCompilerStructMediatedCycle()
    {
        const string code = """
            using System;
            public struct Wrapper { public B Inner; }
            public class A { public Wrapper Wrap; }
            public class B { public A Back; }
            public static class Prog
            {
                public static int Main()
                {
                    var a = new A();
                    return a != null ? 0 : 1;
                }
            }
            """;

        var diags = RunCompilerCycleDetector(code);
        Assert("Compiler: Struct-mediated cycle emits ILLVM010", diags.Count == 1, FormatCompilerDiags(diags));
        Assert("Compiler: Struct-mediated cycle mentions Wrap.Inner",
            diags.Count > 0 && diags[0].Message.Contains("Wrap.Inner"),
            FormatCompilerDiags(diags));
    }

    private static void TestCompilerWeakReferenceBreaksCycle()
    {
        const string code = """
            using System;
            using System.Collections.Generic;
            public class Parent { public List<Child> Children; }
            public class Child { public WeakReference<Parent> Owner; }
            public static class Prog
            {
                public static int Main()
                {
                    var p = new Parent();
                    p.Children = new List<Child>();
                    var c = new Child();
                    c.Owner = new WeakReference<Parent>(p);
                    return 0;
                }
            }
            """;

        var diags = RunCompilerCycleDetector(code);
        Assert("Compiler: WeakReference<T> breaks cycle (0 warnings)", diags.Count == 0, FormatCompilerDiags(diags));
    }

    private static void TestCompilerStaticAndAcyclicNoFalsePositive()
    {
        const string code = """
            using System;
            public class Root
            {
                public static Root Singleton;
                public Leaf Child;
            }
            public class Leaf
            {
                public string Name;
                public int Value;
            }
            public static class Prog
            {
                public static int Main()
                {
                    Root.Singleton = new Root();
                    Root.Singleton.Child = new Leaf();
                    return 0;
                }
            }
            """;

        var diags = RunCompilerCycleDetector(code);
        Assert("Compiler: Static self-ref & acyclic DAG -> 0 warnings", diags.Count == 0, FormatCompilerDiags(diags));
    }

    private static void TestCompilerEndToEndIllvmExeWarnsWithoutFailing()
    {
        if (!File.Exists(CompilerExe) || !File.Exists(CoreLibDll))
        {
            Assert("End-to-end illvm.exe binary & CoreLib exist", false, $"Missing {CompilerExe} or {CoreLibDll}");
            return;
        }

        const string code = """
            using System;
            public class CyclicNode
            {
                public CyclicNode Next;
                public int Value;
            }
            public static class Prog
            {
                public static int Main()
                {
                    var n = new CyclicNode();
                    n.Value = 42;
                    Console.WriteLine(n.Value);
                    return 0;
                }
            }
            """;

        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_cycle_e2e_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(tempDir);
        try
        {
            File.Copy(CoreLibDll, Path.Combine(tempDir, "ILLVM.CoreLib.dll"), overwrite: true);
            var dll = CompileToCoreLibDll(code, tempDir, "CycleE2E");
            var exe = Path.Combine(tempDir, "CycleE2E.exe");

            var (ccCode, ccOut, ccErr) = RunProcess(CompilerExe, $"\"{dll}\" -o \"{exe}\" --runtime \"{RuntimeDir}\"");
            Assert("End-to-end illvm.exe emits warning ILLVM010",
                ccErr.Contains("warning ILLVM010:") && ccErr.Contains("CyclicNode -> CyclicNode"),
                $"EXIT={ccCode}\nSTDOUT:\n{ccOut}\nSTDERR:\n{ccErr}");
            Assert("End-to-end illvm.exe succeeds (exit 0, warning does not fail build)",
                ccCode == 0 && File.Exists(exe),
                $"EXIT={ccCode}\nSTDOUT:\n{ccOut}\nSTDERR:\n{ccErr}");

            if (ccCode == 0 && File.Exists(exe))
            {
                var (runCode, runOut, runErr) = RunProcess(exe, "");
                Assert("End-to-end native exe runs and outputs 42",
                    runCode == 0 && runOut.Trim() == "42",
                    $"EXIT={runCode}\nOUT:\n{runOut}\nERR:\n{runErr}");
            }
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    private static void AuditCoreLibCycles()
    {
        if (!File.Exists(CoreLibDll))
            return;

        using var asm = AssemblyDefinition.ReadAssembly(CoreLibDll);
        var coreCycles = ArcCycleDetector.DetectCycles(asm, excludeCoreLibOnlyCycles: false);
        Console.WriteLine($"\n[CoreLib Audit] Found {coreCycles.Count} internal cycle(s) in ILLVM.CoreLib.dll:");
        foreach (var d in coreCycles)
            Console.WriteLine($"  - {d}");
    }

    // =========================================================================
    // Helpers
    // =========================================================================

    private static async Task<ImmutableArray<Microsoft.CodeAnalysis.Diagnostic>> RunRoslynAnalyzerAsync(string source)
    {
        var tree = CSharpSyntaxTree.ParseText(source);
        var refs = GetHostMetadataReferences();

        var compilation = CSharpCompilation.Create(
            "ArcCycleTestAssembly",
            new[] { tree },
            refs,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true));

        var analyzers = ImmutableArray.Create<DiagnosticAnalyzer>(new ArcCycleAnalyzer());
        var withAnalyzers = compilation.WithAnalyzers(analyzers);
        var all = await withAnalyzers.GetAnalyzerDiagnosticsAsync();
        return all.Where(d => d.Id == ArcCycleAnalyzer.DiagnosticId).ToImmutableArray();
    }

    private static List<ILLVM.Compiler.Validation.Diagnostic> RunCompilerCycleDetector(string source)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "illvm_cycle_il_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(tempDir);
        try
        {
            var dll = CompileToCoreLibDll(source, tempDir, "CycleILTest");
            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(tempDir);
            resolver.AddSearchDirectory(Path.GetDirectoryName(CoreLibDll)!);

            using var asm = AssemblyDefinition.ReadAssembly(dll, new ReaderParameters { AssemblyResolver = resolver });
            var reachability = ReachabilityAnalyzer.Analyze(asm);
            return ILValidator.ValidateArcCycles(reachability.ManagedMethods);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    private static string CompileToCoreLibDll(string source, string tempDir, string assemblyName)
    {
        var tree = CSharpSyntaxTree.ParseText(source);
        var compilation = CSharpCompilation.Create(
            assemblyName,
            new[] { tree },
            new[] { MetadataReference.CreateFromFile(CoreLibDll) },
            new CSharpCompilationOptions(OutputKind.ConsoleApplication, allowUnsafe: true));

        var dllPath = Path.Combine(tempDir, assemblyName + ".dll");
        var emitResult = compilation.Emit(dllPath);
        if (!emitResult.Success)
        {
            var errors = string.Join("\n", emitResult.Diagnostics.Where(d => d.Severity == Microsoft.CodeAnalysis.DiagnosticSeverity.Error));
            throw new InvalidOperationException($"Test source failed to compile against ILLVM.CoreLib:\n{errors}");
        }
        return dllPath;
    }

    private static List<MetadataReference> GetHostMetadataReferences()
    {
        var tpa = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;
        return tpa.Split(Path.PathSeparator)
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p))
            .ToList();
    }

    private static (int ExitCode, string StdOut, string StdErr) RunProcess(string fileName, string arguments)
    {
        using var proc = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            }
        };
        proc.Start();
        var stdOutTask = proc.StandardOutput.ReadToEndAsync();
        var stdErrTask = proc.StandardError.ReadToEndAsync();
        proc.WaitForExit();
        return (proc.ExitCode, stdOutTask.Result, stdErrTask.Result);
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

    private static string FormatDiags(ImmutableArray<Microsoft.CodeAnalysis.Diagnostic> diags) =>
        diags.Length == 0 ? "(none)" : string.Join("\n", diags.Select(d => $"{d.Id} ({d.Severity}): {d.GetMessage()}"));

    private static string FormatCompilerDiags(List<ILLVM.Compiler.Validation.Diagnostic> diags) =>
        diags.Count == 0 ? "(none)" : string.Join("\n", diags.Select(d => d.ToString()));

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 10 && dir != null; i++)
        {
            if (File.Exists(Path.Combine(dir, "AGENTS.md")))
                return dir;
            dir = Directory.GetParent(dir)?.FullName;
        }
        return @"D:\ILLVM";
    }
}
