using System.Diagnostics;
using System.Reflection;
using ILLVM.Tests.Framework;
using ILLVM.Tests.Suites;

namespace ILLVM.Tests;

/// <summary>
/// ILLVM 模块化端到端测试运行器：
/// 自动发现 Suites/ 下所有 [IllvmTest] 用例，支持 --list、--category (-c)、--filter (-f)、--no-build 与 --focus。
/// </summary>
internal static class Program
{
    private sealed record DiscoveredTest(string Category, string Name, int Order, MethodInfo Method);

    public static int Main(string[] args)
    {
        bool listOnly = false;
        bool noBuild = false;
        string? focusArg = null;
        var categories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var filters = new List<string>();

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--list":
                case "-l":
                    listOnly = true;
                    break;
                case "--no-build":
                    noBuild = true;
                    break;
                case "--category":
                case "-c":
                    if (i + 1 < args.Length)
                    {
                        foreach (var part in args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                            categories.Add(part);
                    }
                    break;
                case "--filter":
                case "-f":
                    if (i + 1 < args.Length)
                        filters.Add(args[++i]);
                    break;
                case "--focus":
                    focusArg = i + 1 < args.Length ? args[++i] : "all";
                    break;
                case "--help":
                case "-h":
                    PrintUsage();
                    return 0;
                default:
                    // 允许直接传裸过滤关键字，例如: dotnet run -- GenericMath
                    if (!args[i].StartsWith('-'))
                        filters.Add(args[i]);
                    break;
            }
        }

        var allTests = DiscoverTests();

        if (listOnly)
        {
            Console.WriteLine($"=== ILLVM E2E Test Catalog ({allTests.Count} tests) ===");
            foreach (var group in allTests.GroupBy(t => t.Category).OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                Console.WriteLine($"\n[{group.Key}] ({group.Count()})");
                foreach (var t in group)
                    Console.WriteLine($"  - {t.Name} ({t.Method.DeclaringType!.Name}.{t.Method.Name})");
            }
            return 0;
        }

        Console.WriteLine("=== ILLVM Automated End-to-End Test Suite ===");

        if (!noBuild)
        {
            TestHarness.RunChecked("dotnet", $"build \"{Path.Combine(TestHarness.Root, "src", "ILLVM.Compiler", "ILLVM.Compiler.csproj")}\" -c Release");
        }

        TestHarness.ResetCounters();
        var swTotal = Stopwatch.StartNew();

        if (focusArg != null)
        {
            NetworkingAndHttpTests.TestGate3RealSubsystems(focusArg);
            return PrintSummary(swTotal);
        }

        var selected = allTests.Where(t =>
        {
            if (categories.Count > 0 && !categories.Contains(t.Category))
                return false;
            if (filters.Count > 0)
            {
                string fullName = $"{t.Category}.{t.Name}.{t.Method.DeclaringType!.Name}.{t.Method.Name}";
                if (!filters.Any(f => fullName.Contains(f, StringComparison.OrdinalIgnoreCase)))
                    return false;
            }
            return true;
        }).ToList();

        if (selected.Count == 0)
        {
            Console.WriteLine("No tests matched the specified --category / --filter criteria. Use --list to inspect available tests.");
            return 1;
        }

        if (categories.Count > 0 || filters.Count > 0)
        {
            Console.WriteLine($"Running {selected.Count}/{allTests.Count} matched test(s)...");
        }

        foreach (var test in selected)
        {
            var sw = Stopwatch.StartNew();
            test.Method.Invoke(null, null);
            sw.Stop();
            Console.WriteLine($"  [Time] {test.Category}/{test.Name}: {sw.Elapsed.TotalSeconds:F2}s");
        }

        return PrintSummary(swTotal);
    }

    private static List<DiscoveredTest> DiscoverTests()
    {
        var list = new List<DiscoveredTest>();
        foreach (var type in typeof(Program).Assembly.GetTypes())
        {
            if (!type.IsClass || type.Namespace != "ILLVM.Tests.Suites") continue;
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                var attr = method.GetCustomAttribute<IllvmTestAttribute>();
                if (attr == null) continue;
                string name = attr.Name ?? method.Name;
                list.Add(new DiscoveredTest(attr.Category, name, attr.Order, method));
            }
        }
        return list.OrderBy(t => t.Order).ThenBy(t => t.Name, StringComparer.Ordinal).ToList();
    }

    private static int PrintSummary(Stopwatch swTotal)
    {
        swTotal.Stop();
        Console.WriteLine();
        Console.WriteLine($"=== Summary: {TestHarness.Passed} passed, {TestHarness.Failed} failed ({swTotal.Elapsed.TotalSeconds:F1}s) ===");
        return TestHarness.Failed == 0 ? 0 : 1;
    }

    private static void PrintUsage()
    {
        Console.WriteLine("""
            ILLVM E2E Test Runner
            Usage:
              dotnet run --project tests/ILLVM.Tests -c Release -- [options] [filter...]

            Options:
              -l, --list                 List all test cases grouped by category
              -c, --category <a,b>       Run only tests in the specified categories (runtime, compiler, text, collections, io, async, net, crypto, bcl)
              -f, --filter <substr>      Run only tests whose name/category/class matches <substr> (repeatable)
                  --no-build             Skip rebuilding ILLVM.Compiler before running tests
                  --focus <subsys>       Run Gate3 subsystem focus tests (zstd, http, tls, sspi, all)
            """);
    }
}
