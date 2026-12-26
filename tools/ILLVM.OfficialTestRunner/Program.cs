using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace ILLVM.OfficialTestRunner;

internal static class Program
{
    public static int Main(string[] args)
    {
        string suiteDir = "";
        string outDir = "";
        bool trace = false;
        bool stripNewtonsoft = false;
        bool fixUnsafe = false;
        bool stripEnumGetValues = false;
        bool stripBinaryFormatter = false;
        bool stripUnsupported = false;
        bool stripApm = false;
        bool stripDynamic = false;
        string[]? onlyFiles = null;
        string[]? extraFiles = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--suite-dir" && i + 1 < args.Length) suiteDir = args[++i];
            else if (args[i] == "--out-dir" && i + 1 < args.Length) outDir = args[++i];
            else if (args[i] == "--trace") trace = true;
            else if (args[i] == "--strip-newtonsoft") stripNewtonsoft = true;
            else if (args[i] == "--fix-unsafe") fixUnsafe = true;
            else if (args[i] == "--strip-enum-getvalues") stripEnumGetValues = true;
            else if (args[i] == "--strip-binaryformatter") stripBinaryFormatter = true;
            else if (args[i] == "--strip-unsupported") stripUnsupported = true;
            else if (args[i] == "--strip-apm") stripApm = true;
            else if (args[i] == "--strip-dynamic") stripDynamic = true;
            else if (args[i] == "--files" && i + 1 < args.Length) onlyFiles = args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            else if (args[i] == "--extra-files" && i + 1 < args.Length) extraFiles = args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        if (string.IsNullOrEmpty(suiteDir) || string.IsNullOrEmpty(outDir))
        {
            Console.Error.WriteLine("Usage: ILLVM.OfficialTestRunner --suite-dir <dir> --out-dir <dir> [--files a.cs,b.cs]");
            return 2;
        }

        Directory.CreateDirectory(outDir);
        string coreLibDll = Path.GetFullPath(@"D:\ILLVM\src\ILLVM.CoreLib\bin\Release\net11.0\ILLVM.CoreLib.dll");
        string coreLibCsproj = Path.GetFullPath(@"D:\ILLVM\src\ILLVM.CoreLib\ILLVM.CoreLib.csproj");
        string compilerProj = Path.GetFullPath(@"D:\ILLVM\src\ILLVM.Compiler\ILLVM.Compiler.csproj");
        string shimPath = Path.GetFullPath(@"D:\ILLVM\tools\ILLVM.OfficialTestRunner\XunitShim.cs");
        if (!File.Exists(shimPath))
            shimPath = Path.Combine(AppContext.BaseDirectory, "XunitShim.cs");

        var allCsFiles = Directory.GetFiles(suiteDir, "*.cs", SearchOption.TopDirectoryOnly)
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();

        List<string> selectedFiles;
        if (onlyFiles is { Length: > 0 })
        {
            var set = new HashSet<string>(onlyFiles, StringComparer.OrdinalIgnoreCase);
            selectedFiles = allCsFiles.Where(f => set.Contains(Path.GetFileName(f))).ToList();
        }
        else
        {
            selectedFiles = allCsFiles;
        }
        if (extraFiles is { Length: > 0 })
        {
            foreach (var ef in extraFiles)
            {
                string full = Path.GetFullPath(ef);
                if (File.Exists(full) && !selectedFiles.Contains(full, StringComparer.OrdinalIgnoreCase))
                    selectedFiles.Add(full);
            }
        }

        // Copy selected files + XunitShim.cs to outDir
        foreach (var f in Directory.GetFiles(outDir, "*.cs")) File.Delete(f);
        File.Copy(shimPath, Path.Combine(outDir, "XunitShim.cs"), overwrite: true);

        var parseOpts = CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Preview);
        var trees = new List<SyntaxTree>();
        trees.Add(CSharpSyntaxTree.ParseText(File.ReadAllText(shimPath), parseOpts, path: "XunitShim.cs"));

        foreach (var file in selectedFiles)
        {
            string dest = Path.Combine(outDir, Path.GetFileName(file));
            string src = File.ReadAllText(file);
            if (stripNewtonsoft)
            {
                var rawTree = CSharpSyntaxTree.ParseText(src, parseOpts);
                var cleanedRoot = new NewtonsoftStripper().Visit(rawTree.GetRoot());
                src = cleanedRoot.ToFullString();
            }
            if (fixUnsafe)
            {
                src = System.Text.RegularExpressions.Regex.Replace(
                    src,
                    @"\bpublic\s+void\s+(\w*FieldOffsetTest)\s*\(",
                    "public unsafe void $1(");
            }
            if (stripEnumGetValues)
            {
                src = src.Replace(
                    "((IEnumerable<EnumerableType>)Enum.GetValues(typeof(EnumerableType))).SelectMany(GetEnumerableTestData);",
                    "GetEnumerableTestData(EnumerableType.List);");
                src = System.Text.RegularExpressions.Regex.Replace(
                    src,
                    @"Enum\.GetValues\(typeof\(([^)]+)\)\)",
                    "Enum.GetValues<$1>()");
                src = System.Text.RegularExpressions.Regex.Replace(
                    src,
                    @"typeof\(([^)]+)\)\.GetEnumValues\(\)",
                    "Enum.GetValues<$1>()");
            }
            if (stripBinaryFormatter)
            {
                var tree = CSharpSyntaxTree.ParseText(src);
                var rewritten = new BinaryFormatterStripper().Visit(tree.GetRoot());
                src = rewritten.ToFullString();
            }
            if (stripUnsupported)
            {
                var tree = CSharpSyntaxTree.ParseText(src);
                var rewritten = new UnsupportedApiStripper().Visit(tree.GetRoot());
                src = rewritten.ToFullString();
            }
            if (stripApm)
            {
                var tree = CSharpSyntaxTree.ParseText(src, parseOpts);
                var rewritten = new ApmAndRemoteExecutorStripper().Visit(tree.GetRoot());
                src = rewritten.ToFullString();
            }
            if (stripDynamic)
            {
                var tree = CSharpSyntaxTree.ParseText(src, parseOpts);
                var rewritten = new DynamicAndReflectionStripper().Visit(tree.GetRoot());
                src = rewritten.ToFullString();
            }
            File.WriteAllText(dest, src);
            trees.Add(CSharpSyntaxTree.ParseText(src, parseOpts, path: Path.GetFileName(file)));
        }

        string resxPath = Path.Combine(suiteDir, "Resources", "Strings.resx");
        if (File.Exists(resxPath))
        {
            var doc = System.Xml.Linq.XDocument.Load(resxPath);
            var srSb = new StringBuilder();
            srSb.AppendLine("namespace System.Text.Json.Tests {");
            srSb.AppendLine("internal static class SR {");
            foreach (var data in doc.Descendants("data"))
            {
                string? name = data.Attribute("name")?.Value;
                string? val = data.Element("value")?.Value;
                if (string.IsNullOrEmpty(name) || val == null) continue;
                string escaped = SymbolDisplay.FormatLiteral(val, true);
                srSb.AppendLine($"    public static string {name} => {escaped};");
            }
            srSb.AppendLine("} }");
            string srSrc = srSb.ToString();
            File.WriteAllText(Path.Combine(outDir, "SR.cs"), srSrc);
            trees.Add(CSharpSyntaxTree.ParseText(srSrc, parseOpts, path: "SR.cs"));
        }

        var compilation = CSharpCompilation.Create(
            "OfficialSuite",
            trees,
            new[] { MetadataReference.CreateFromFile(coreLibDll) },
            new CSharpCompilationOptions(OutputKind.ConsoleApplication, allowUnsafe: true));

        var sb = new StringBuilder();
        var helperMethods = new StringBuilder();
        int chunkIdx = 0;
        sb.AppendLine("#nullable disable");
        sb.AppendLine("using System;");
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using System.Threading.Tasks;");
        sb.AppendLine("using Xunit.Sdk;");
        sb.AppendLine();
        sb.AppendLine("public static class OfficialTestEntry");
        sb.AppendLine("{");
        sb.AppendLine("    private static int s_passed;");
        sb.AppendLine("    private static int s_failed;");
        sb.AppendLine("    private static int s_pnse;");
        sb.AppendLine("    private static int s_skipped;");
        sb.AppendLine();
        sb.AppendLine("    private static void RunCase(string name, Action action)");
        sb.AppendLine("    {");
        if (trace) sb.AppendLine("        Console.WriteLine(\"RUN: \" + name);");
        sb.AppendLine("        try { action(); s_passed++; }");
        sb.AppendLine("        catch (SkipException) { s_skipped++; }");
        sb.AppendLine("        catch (PlatformNotSupportedException ex) { s_pnse++; Console.WriteLine(\"[PNSE] \" + name + \": \" + ex.Message); }");
        sb.AppendLine("        catch (Exception ex) { s_failed++; Console.WriteLine(\"[FAIL] \" + name + \": \" + ex.GetType().Name + \" - \" + ex.Message); }");
        sb.AppendLine("    }");
        sb.AppendLine();
        sb.AppendLine("    public static int Main()");
        sb.AppendLine("    {");

        int totalTestsGenerated = 0;
        var visitedTypes = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);

        foreach (var tree in trees.Skip(1))
        {
            var model = compilation.GetSemanticModel(tree);
            var root = tree.GetRoot();
            foreach (var cls in root.DescendantNodes().OfType<ClassDeclarationSyntax>())
            {
                if (model.GetDeclaredSymbol(cls) is not INamedTypeSymbol typeSym) continue;
                if (!visitedTypes.Add(typeSym)) continue;
                if (typeSym.DeclaredAccessibility != Accessibility.Public) continue;
                if (typeSym.IsAbstract && !typeSym.IsStatic) continue;
                if (typeSym.TypeParameters.Length > 0) continue;

                // Must have parameterless constructor or (ITestOutputHelper) constructor, or be static
                bool hasDefaultCtor = typeSym.IsStatic || typeSym.InstanceConstructors.Any(c => c.Parameters.Length == 0 && c.DeclaredAccessibility == Accessibility.Public);
                bool hasOutputCtor = !typeSym.IsStatic && typeSym.InstanceConstructors.Any(c => c.Parameters.Length == 1 && c.Parameters[0].Type.Name == "ITestOutputHelper" && c.DeclaredAccessibility == Accessibility.Public);
                if (!hasDefaultCtor && !hasOutputCtor) continue;
                string ctorArgs = hasDefaultCtor ? "" : "new Xunit.Abstractions.ConsoleTestOutputHelper()";

                var seenMethods = new HashSet<string>(StringComparer.Ordinal);
                var testMethods = new List<IMethodSymbol>();
                for (INamedTypeSymbol? cur = typeSym; cur != null && cur.SpecialType != SpecialType.System_Object; cur = cur.BaseType)
                {
                    foreach (var m in cur.GetMembers().OfType<IMethodSymbol>())
                    {
                        if (m.DeclaredAccessibility != Accessibility.Public || m.TypeParameters.Length != 0 || m.IsAbstract) continue;
                        string sig = m.Name + "(" + string.Join(",", m.Parameters.Select(p => p.Type.ToDisplayString())) + ")";
                        if (seenMethods.Add(sig))
                            testMethods.Add(m);
                    }
                }

                var calls = new List<string>();
                foreach (var m in testMethods)
                {
                    var attrs = m.GetAttributes();
                    var factAttr = attrs.FirstOrDefault(a =>
                        a.AttributeClass?.Name is "FactAttribute" or "TheoryAttribute" or "ConditionalFactAttribute" or "ConditionalTheoryAttribute");
                    if (factAttr == null) continue;

                    // Check Skip or OuterLoop
                    bool skipped = factAttr.NamedArguments.Any(na => na.Key == "Skip" && na.Value.Value != null)
                        || attrs.Any(a => a.AttributeClass?.Name == "OuterLoopAttribute");
                    if (skipped)
                    {
                        calls.Add($"        s_skipped++;");
                        continue;
                    }

                    bool isAsync = m.ReturnType.Name == "Task" || m.ReturnType.Name == "ValueTask";
                    string invokePrefix = m.IsStatic ? typeSym.ToDisplayString() : "inst";

                    if (m.Parameters.Length == 0 && factAttr.AttributeClass?.Name is "FactAttribute" or "ConditionalFactAttribute")
                    {
                        string callExpr = isAsync ? $"{invokePrefix}.{m.Name}().GetAwaiter().GetResult()" : $"{invokePrefix}.{m.Name}()";
                        calls.Add($"        RunCase(\"{typeSym.Name}.{m.Name}\", () => {callExpr});");
                        totalTestsGenerated++;
                    }
                    else
                    {
                        // InlineData
                        foreach (var inline in attrs.Where(a => a.AttributeClass?.Name == "InlineDataAttribute"))
                        {
                            if (inline.NamedArguments.Any(na => na.Key == "Skip" && na.Value.Value != null))
                            {
                                calls.Add("        s_skipped++;");
                                continue;
                            }
                            if (inline.ConstructorArguments.Length == 1)
                            {
                                var argsList = new List<string>();
                                var vals = inline.ConstructorArguments[0].Kind == TypedConstantKind.Array && !inline.ConstructorArguments[0].IsNull
                                    ? inline.ConstructorArguments[0].Values
                                    : inline.ConstructorArguments;
                                for (int p = 0; !vals.IsDefault && p < m.Parameters.Length && p < vals.Length; p++)
                                {
                                    argsList.Add(FormatTypedConstant(vals[p], m.Parameters[p].Type));
                                }
                                if (argsList.Count == m.Parameters.Length)
                                {
                                    string argStr = string.Join(", ", argsList);
                                    string callExpr = isAsync ? $"{invokePrefix}.{m.Name}({argStr}).GetAwaiter().GetResult()" : $"{invokePrefix}.{m.Name}({argStr})";
                                    calls.Add($"        RunCase(\"{typeSym.Name}.{m.Name}(inline)\", () => {callExpr});");
                                    totalTestsGenerated++;
                                }
                            }
                        }

                        // MemberData
                        foreach (var md in attrs.Where(a => a.AttributeClass?.Name == "MemberDataAttribute"))
                        {
                            if (md.NamedArguments.Any(na => na.Key == "Skip" && na.Value.Value != null))
                            {
                                calls.Add("        s_skipped++;");
                                continue;
                            }
                            if (md.ConstructorArguments.Length >= 1 && md.ConstructorArguments[0].Value is string memberName)
                            {
                                INamedTypeSymbol targetType = typeSym;
                                var mtArg = md.NamedArguments.FirstOrDefault(na => na.Key == "MemberType");
                                if (mtArg.Value.Value is INamedTypeSymbol mt) targetType = mt;

                                var memberSym = FindMember(targetType, memberName);
                                if (memberSym == null) continue;

                                string extraArgs = "";
                                if (md.ConstructorArguments.Length >= 2 && md.ConstructorArguments[1].Kind == TypedConstantKind.Array && md.ConstructorArguments[1].Values.Length > 0)
                                {
                                    extraArgs = string.Join(", ", md.ConstructorArguments[1].Values.Select(v => FormatTypedConstant(v, null)));
                                }
                                string memberAccess = memberSym is IMethodSymbol
                                    ? $"{targetType.ToDisplayString()}.{memberName}({extraArgs})"
                                    : $"{targetType.ToDisplayString()}.{memberName}";

                                var castArgs = new List<string>();
                                for (int p = 0; p < m.Parameters.Length; p++)
                                {
                                    var paramSym = m.Parameters[p];
                                    string pt = paramSym.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
                                    string conv = pt switch
                                    {
                                        "double" => $"Xunit.Assert.ToDouble(_row[{p}])",
                                        "double?" => $"Xunit.Assert.ToNullableDouble(_row[{p}])",
                                        "float" => $"Xunit.Assert.ToFloat(_row[{p}])",
                                        "float?" => $"Xunit.Assert.ToNullableFloat(_row[{p}])",
                                        "decimal" => $"Xunit.Assert.ToDecimal(_row[{p}])",
                                        "decimal?" => $"Xunit.Assert.ToNullableDecimal(_row[{p}])",
                                        "long" => $"Xunit.Assert.ToLong(_row[{p}])",
                                        "long?" => $"Xunit.Assert.ToNullableLong(_row[{p}])",
                                        _ => $"({pt})_row[{p}]"
                                    };
                                    if (paramSym.HasExplicitDefaultValue)
                                    {
                                        string defLit = FormatDefaultValue(paramSym);
                                        conv = $"(_row.Length > {p} ? {conv} : {defLit})";
                                    }
                                    castArgs.Add(conv);
                                }
                                string argStr = string.Join(", ", castArgs);
                                string callExpr = isAsync ? $"{invokePrefix}.{m.Name}({argStr}).GetAwaiter().GetResult()" : $"{invokePrefix}.{m.Name}({argStr})";
                                calls.Add($"        foreach (var _row in {memberAccess}) {{ RunCase(\"{typeSym.Name}.{m.Name}(member)\", () => {callExpr}); }}");
                                totalTestsGenerated++;
                            }
                        }
                    }
                }

                if (calls.Count > 0)
                {
                    if (!typeSym.IsStatic)
                        sb.AppendLine($"        {{ var inst = new {typeSym.ToDisplayString()}({ctorArgs});");
                    for (int offset = 0; offset < calls.Count; offset += 40)
                    {
                        string mName = $"RunChunk_{chunkIdx++}";
                        string paramDecl = typeSym.IsStatic ? "" : $"{typeSym.ToDisplayString()} inst";
                        string argPass = typeSym.IsStatic ? "" : "inst";
                        sb.AppendLine($"        {mName}({argPass});");
                        helperMethods.AppendLine($"    private static void {mName}({paramDecl})");
                        helperMethods.AppendLine("    {");
                        int end = Math.Min(offset + 40, calls.Count);
                        for (int ci = offset; ci < end; ci++)
                            helperMethods.AppendLine(calls[ci]);
                        helperMethods.AppendLine("    }");
                    }
                    if (!typeSym.IsStatic)
                    {
                        if (typeSym.AllInterfaces.Any(i => i.Name == "IDisposable"))
                            sb.AppendLine("        ((IDisposable)inst).Dispose();");
                        sb.AppendLine("        }");
                    }
                }
            }
        }

        sb.AppendLine("        Console.WriteLine($\"OFFICIAL_SUMMARY: passed={s_passed}, failed={s_failed}, pnse={s_pnse}, skipped={s_skipped}\");");
        sb.AppendLine("        return s_failed == 0 ? 0 : 1;");
        sb.AppendLine("    }");
        sb.Append(helperMethods);
        sb.AppendLine("}");

        File.WriteAllText(Path.Combine(outDir, "GeneratedOfficialRunner.cs"), sb.ToString());
        Console.WriteLine($"Generated runner with {totalTestsGenerated} test entries in {outDir}");

        string csproj = $"""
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
                <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
                <LangVersion>preview</LangVersion>
                <DebugType>portable</DebugType>
                <NoWarn>CS0162;CS0219;CS0414;CS8632;CS1998;CS0618</NoWarn>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="{coreLibCsproj}" />
              </ItemGroup>
            </Project>
            """;
        string csprojPath = Path.Combine(outDir, "OfficialSuite.csproj");
        File.WriteAllText(csprojPath, csproj);

        if (Run("dotnet", $"build \"{csprojPath}\" -c Release") != 0)
            return 1;

        string dllPath = Path.Combine(outDir, "bin", "Release", "net11.0", "OfficialSuite.dll");
        string exePath = Path.Combine(outDir, "OfficialSuite.exe");
        if (Run("dotnet", $"run --project \"{compilerProj}\" -c Release -- \"{dllPath}\" -o \"{exePath}\" --debug-arc --lto=auto -O0") != 0)
            return 1;

        return Run(exePath, "");
    }

    private sealed class NewtonsoftStripper : CSharpSyntaxRewriter
    {
        private static bool MentionsNewtonsoft(SyntaxNode node)
        {
            string text = node.WithoutTrivia().ToString();
            return text.Contains("Newtonsoft", StringComparison.Ordinal)
                || text.Contains("JsonTextReader", StringComparison.Ordinal)
                || text.Contains("JsonTextWriter", StringComparison.Ordinal)
                || text.Contains("JsonToken.", StringComparison.Ordinal)
                || text.Contains("StringEscapeHandling", StringComparison.Ordinal)
                || text.Contains("ExpectedString(", StringComparison.Ordinal)
                || text.Contains("GetExpectedString_", StringComparison.Ordinal)
                || text.Contains("GetExpectedLarge", StringComparison.Ordinal)
                || text.Contains("DateTimeTestHelpers", StringComparison.Ordinal)
                || text.Contains("WriteDepthObject", StringComparison.Ordinal)
                || text.Contains("WriteDepthArray", StringComparison.Ordinal)
                || text.Contains("GetTokenTypes(", StringComparison.Ordinal)
                || text.Contains("InsertCommentsEverywhere(", StringComparison.Ordinal)
                || text.Contains("NextDecimal(", StringComparison.Ordinal)
                || text.Contains("SplitStringDataHelper", StringComparison.Ordinal)
                || text.Contains("JToken", StringComparison.Ordinal)
                || text.Contains("SniffDocument", StringComparison.Ordinal)
                || text.Contains("ParseJsonAsync", StringComparison.Ordinal)
                || text.Contains("WrappedMemoryStream", StringComparison.Ordinal)
                || text.Contains("ReadPartialSegmentSizeOne", StringComparison.Ordinal)
                || text.Contains("ReadFullySegmentSizeOne", StringComparison.Ordinal)
                || text.Contains("GetCompactString", StringComparison.Ordinal)
                || text.Contains("TestData.", StringComparison.Ordinal);
        }

        public override SyntaxNode? VisitUsingDirective(UsingDirectiveSyntax node)
            => (node.Name?.ToString().Contains("Newtonsoft", StringComparison.Ordinal) == true ||
                node.Name?.ToString().Contains("Serialization.Tests.TestData", StringComparison.Ordinal) == true) ? null : base.VisitUsingDirective(node);

        public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node)
            => (MentionsNewtonsoft(node) || node.Identifier.ValueText == "NormalizeToJsonNetFormat") ? null : base.VisitMethodDeclaration(node);

        public override SyntaxNode? VisitPropertyDeclaration(PropertyDeclarationSyntax node)
            => MentionsNewtonsoft(node) ? null : base.VisitPropertyDeclaration(node);

        public override SyntaxNode? VisitFieldDeclaration(FieldDeclarationSyntax node)
            => MentionsNewtonsoft(node) ? null : base.VisitFieldDeclaration(node);
    }

    private static ISymbol? FindMember(INamedTypeSymbol type, string name)
    {
        for (var cur = type; cur != null; cur = cur.BaseType)
        {
            var found = cur.GetMembers(name).FirstOrDefault();
            if (found != null) return found;
        }
        return null;
    }

    private static string FormatDefaultValue(IParameterSymbol param)
    {
        string pt = param.Type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
        object? v = param.ExplicitDefaultValue;
        if (v is null) return $"default({pt})";
        if (param.Type.TypeKind == TypeKind.Enum) return $"({pt})({v})";
        return v switch
        {
            string s => SymbolDisplay.FormatLiteral(s, quote: true),
            char c => SymbolDisplay.FormatLiteral(c, quote: true),
            bool b => b ? "true" : "false",
            float f => float.IsNaN(f) ? "float.NaN" : float.IsPositiveInfinity(f) ? "float.PositiveInfinity" : float.IsNegativeInfinity(f) ? "float.NegativeInfinity" : $"{f:R}f",
            double d => double.IsNaN(d) ? "double.NaN" : double.IsPositiveInfinity(d) ? "double.PositiveInfinity" : double.IsNegativeInfinity(d) ? "double.NegativeInfinity" : $"{d:R}d",
            long l => $"{l}L",
            ulong ul => $"{ul}UL",
            uint ui => $"{ui}U",
            _ => $"({pt})({v})"
        };
    }

    private static string FormatTypedConstant(TypedConstant tc, ITypeSymbol? targetType)
    {
        if (tc.IsNull)
            return targetType != null ? $"({targetType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})null" : "null";
        if (tc.Kind == TypedConstantKind.Enum)
            return $"({tc.Type!.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})({tc.Value})";
        if (tc.Kind == TypedConstantKind.Type)
            return $"typeof({((ITypeSymbol)tc.Value!).ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)})";
        if (tc.Kind == TypedConstantKind.Array)
        {
            var elemType = ((IArrayTypeSymbol)tc.Type!).ElementType;
            var elems = string.Join(", ", tc.Values.Select(v => FormatTypedConstant(v, elemType)));
            return $"new {elemType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)}[] {{ {elems} }}";
        }
        return tc.Value switch
        {
            string s => SymbolDisplay.FormatLiteral(s, quote: true),
            char c => SymbolDisplay.FormatLiteral(c, quote: true),
            bool b => b ? "true" : "false",
            float f => float.IsNaN(f) ? "float.NaN" : float.IsPositiveInfinity(f) ? "float.PositiveInfinity" : float.IsNegativeInfinity(f) ? "float.NegativeInfinity" : $"{f:R}f",
            double d => double.IsNaN(d) ? "double.NaN" : double.IsPositiveInfinity(d) ? "double.PositiveInfinity" : double.IsNegativeInfinity(d) ? "double.NegativeInfinity" : $"{d:R}d",
            long l => $"{l}L",
            ulong ul => $"{ul}UL",
            uint ui => $"{ui}U",
            _ => tc.Value?.ToString() ?? "null"
        };
    }

    private static int Run(string file, string args)
    {
        var psi = new ProcessStartInfo(file, args)
        {
            UseShellExecute = false,
            RedirectStandardOutput = false,
            RedirectStandardError = false
        };
        using var p = Process.Start(psi)!;
        p.WaitForExit();
        return p.ExitCode;
    }

    private sealed class UnsupportedApiStripper : CSharpSyntaxRewriter
    {
        public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node)
        {
            var text = node.ToFullString();
            if (text.Contains("Array.CreateInstance", StringComparison.Ordinal) ||
                text.Contains("DebuggerAttributes", StringComparison.Ordinal) ||
                text.Contains("DebuggerAttributeInfo", StringComparison.Ordinal) ||
                text.Contains("TargetInvocationException", StringComparison.Ordinal) ||
                text.Contains("IsNonZeroLowerBoundArraySupported", StringComparison.Ordinal) ||
                text.Contains("new int[7, 7]", StringComparison.Ordinal) ||
                text.Contains("new int[7,7]", StringComparison.Ordinal) ||
                text.Contains("AsQueryable", StringComparison.Ordinal) ||
                text.Contains("CreateFilled", StringComparison.Ordinal))
            {
                return null;
            }
            return base.VisitMethodDeclaration(node);
        }
    }

    private sealed class BinaryFormatterStripper : CSharpSyntaxRewriter
    {
        public override SyntaxNode? VisitUsingDirective(UsingDirectiveSyntax node)
        {
            if (node.Name != null && node.Name.ToString().Contains("Formatters", StringComparison.Ordinal))
                return null;
            return base.VisitUsingDirective(node);
        }

        public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node)
        {
            var text = node.ToFullString();
            if (text.Contains("FormatterConverter", StringComparison.Ordinal) ||
                text.Contains("GetObjectData", StringComparison.Ordinal) ||
                text.Contains("BinaryFormatter", StringComparison.Ordinal))
            {
                return null;
            }
            return base.VisitMethodDeclaration(node);
        }
    }

    private sealed class ApmAndRemoteExecutorStripper : CSharpSyntaxRewriter
    {
        public override SyntaxNode? VisitUsingDirective(UsingDirectiveSyntax node)
        {
            if (node.Name != null && node.Name.ToString().Contains("RemoteExecutor", StringComparison.Ordinal))
                return null;
            return base.VisitUsingDirective(node);
        }

        public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node)
        {
            var name = node.Identifier.ValueText;
            if (name is "BeginRead" or "EndRead" or "BeginWrite" or "EndWrite")
            {
                if (node.Modifiers.Any(SyntaxKind.OverrideKeyword))
                    return null;
            }
            if (node.ToFullString().Contains("RemoteExecutor", StringComparison.Ordinal))
                return null;
            return base.VisitMethodDeclaration(node);
        }
    }

    private sealed class DynamicAndReflectionStripper : CSharpSyntaxRewriter
    {
        public override SyntaxNode? VisitMethodDeclaration(MethodDeclarationSyntax node)
        {
            var text = node.ToFullString();
            if (text.Contains("dynamic", StringComparison.Ordinal) ||
                text.Contains("GetMethod(", StringComparison.Ordinal) ||
                text.Contains("GetProperty(", StringComparison.Ordinal) ||
                text.Contains("TestIsNotSupported", StringComparison.Ordinal) ||
                text.Contains("MakeGenericMethod", StringComparison.Ordinal))
            {
                return null;
            }
            return base.VisitMethodDeclaration(node);
        }
    }
}
