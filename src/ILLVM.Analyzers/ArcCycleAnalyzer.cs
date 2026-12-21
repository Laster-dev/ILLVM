using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace ILLVM.Analyzers;

/// <summary>
/// ILLVM ARC 强引用循环静态分析器（基于 Tarjan 强连通分量算法）：
/// 在编译期和 IDE 编辑期检测可能导致无 GC 运行时内存泄漏的强引用环，
/// 发出 ILLVM010 警告并给出精确的循环路径与 WeakReference&lt;T&gt; 修复建议。
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ArcCycleAnalyzer : DiagnosticAnalyzer
{
    public const string DiagnosticId = "ILLVM010";

    public static readonly DiagnosticDescriptor ArcReferenceCycleRule = new(
        id: DiagnosticId,
        title: "检测到潜在的 ARC 强引用循环",
        messageFormat: "检测到潜在的 ARC 强引用循环: {0}。循环引用会导致无 GC 运行时内存泄漏，请改用 WeakReference<T> / WeakRef<T> 打破循环或在 Dispose() 中手动断开引用",
        category: "ILLVM",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    private const int MaxGenericExpansionDepth = 4;

    private static readonly HashSet<string> IgnoredRootTypeNames = new(StringComparer.Ordinal)
    {
        "System.Object",
        "System.String",
        "System.Exception",
        "System.ValueType",
        "System.Enum",
        "System.Delegate",
        "System.MulticastDelegate",
        "System.Array",
        "System.Type"
    };

    private static readonly HashSet<string> KnownOwningCollectionMetadataNames = new(StringComparer.Ordinal)
    {
        "List`1",
        "Dictionary`2",
        "HashSet`1",
        "Queue`1",
        "Stack`1",
        "LinkedList`1",
        "LinkedListNode`1",
        "SortedList`2",
        "SortedDictionary`2",
        "SortedSet`1",
        "PriorityQueue`2",
        "ConcurrentQueue`1",
        "ConcurrentStack`1",
        "ConcurrentBag`1",
        "ConcurrentDictionary`2",
        "BlockingCollection`1",
        "ImmutableArray`1",
        "ImmutableList`1",
        "ImmutableHashSet`1",
        "ImmutableDictionary`2",
        "ImmutableQueue`1",
        "ImmutableStack`1",
        "ImmutableSortedSet`1",
        "ImmutableSortedDictionary`2",
        "Collection`1",
        "ObservableCollection`1",
        "ReadOnlyCollection`1",
        "KeyedCollection`2",
        "IList`1",
        "ICollection`1",
        "IReadOnlyList`1",
        "IReadOnlyCollection`1",
        "IDictionary`2",
        "IReadOnlyDictionary`2",
        "ISet`1",
        "IReadOnlySet`1",
        "IEnumerable`1"
    };

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(ArcReferenceCycleRule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationAction(AnalyzeCompilation);
    }

    private static void AnalyzeCompilation(CompilationAnalysisContext context)
    {
        var compilation = context.Compilation;
        var ct = context.CancellationToken;

        // 1. Collect all non-static class declarations in the current assembly
        var declaredClasses = new List<INamedTypeSymbol>();
        CollectDeclaredClasses(compilation.Assembly.GlobalNamespace, declaredClasses, ct);
        if (declaredClasses.Count == 0)
            return;

        // 2. Build the directed strong-reference ownership graph
        var graph = new Dictionary<INamedTypeSymbol, List<StrongEdge>>(SymbolEqualityComparer.Default);
        var queue = new Queue<(INamedTypeSymbol Type, int Depth)>();

        void EnsureNode(INamedTypeSymbol type, int depth)
        {
            if (IsIgnoredNode(type) || IsWeakReferenceType(type))
                return;
            if (!graph.ContainsKey(type))
            {
                graph[type] = new List<StrongEdge>();
                queue.Enqueue((type, depth));
            }
        }

        foreach (var cls in declaredClasses)
            EnsureNode(cls, 0);

        while (queue.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var (current, depth) = queue.Dequeue();
            var edges = graph[current];

            // Collect all instance fields from current and its base class chain
            foreach (var field in GetAllInstanceFields(current))
            {
                var fieldLabel = GetFieldDisplayName(field);
                var fieldLocation = GetFieldLocation(field);
                var visitedStructs = new HashSet<ITypeSymbol>(SymbolEqualityComparer.Default);

                ExtractStrongTargets(
                    field.Type,
                    fieldLabel,
                    fieldLocation,
                    depth,
                    visitedStructs,
                    edges,
                    EnsureNode);
            }
        }

        // 3. Add polymorphic subtype edges (Base -> Derived) among discovered graph nodes
        //    so that a field typed as Base can hold a Derived instance.
        var allNodes = graph.Keys.ToList();
        foreach (var derived in allNodes)
        {
            var baseType = derived.BaseType;
            while (baseType != null && !IsIgnoredNode(baseType))
            {
                if (graph.TryGetValue(baseType, out var baseEdges))
                {
                    baseEdges.Add(new StrongEdge(
                        derived,
                        $"as {FormatTypeName(derived)}",
                        derived.Locations.FirstOrDefault(),
                        isSubtypeEdge: true));
                }
                baseType = baseType.BaseType;
            }
        }

        // 4. Run Tarjan Strongly Connected Components (SCC)
        var sccs = ComputeTarjanSccs(graph);

        // 5. Report ILLVM010 for every cyclic SCC containing at least one type from this assembly
        var currentAssembly = compilation.Assembly;
        foreach (var scc in sccs)
        {
            ct.ThrowIfCancellationRequested();

            bool hasCycle = scc.Count > 1 ||
                            (scc.Count == 1 && HasSelfEdge(graph, scc[0]));
            if (!hasCycle)
                continue;

            bool involvesCurrentAssembly = scc.Any(t =>
                SymbolEqualityComparer.Default.Equals(t.ContainingAssembly, currentAssembly));
            if (!involvesCurrentAssembly)
                continue;

            var cycle = ReconstructShortestCycle(scc, graph, currentAssembly);
            if (cycle == null || cycle.Count == 0)
                continue;

            // Ensure the cycle actually traverses at least one real strong-reference field edge
            if (!cycle.Any(step => !step.Edge.IsSubtypeEdge))
                continue;

            var cycleDescription = FormatCycle(cycle);
            var location = SelectDiagnosticLocation(cycle, currentAssembly);

            context.ReportDiagnostic(Diagnostic.Create(
                ArcReferenceCycleRule,
                location,
                cycleDescription));
        }
    }

    private static void CollectDeclaredClasses(
        INamespaceOrTypeSymbol container,
        List<INamedTypeSymbol> results,
        System.Threading.CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        if (container is INamespaceSymbol ns)
        {
            foreach (var member in ns.GetMembers())
                CollectDeclaredClasses(member, results, ct);
        }
        else if (container is INamedTypeSymbol type)
        {
            if (type.TypeKind == TypeKind.Class && !type.IsStatic && !IsIgnoredNode(type) && !IsWeakReferenceType(type))
                results.Add(type);

            foreach (var nested in type.GetTypeMembers())
                CollectDeclaredClasses(nested, results, ct);
        }
    }

    private static IEnumerable<IFieldSymbol> GetAllInstanceFields(INamedTypeSymbol type)
    {
        var cur = type;
        while (cur != null && !IsIgnoredNode(cur))
        {
            foreach (var member in cur.GetMembers())
            {
                if (member is IFieldSymbol field && !field.IsStatic && !field.IsConst)
                    yield return field;
            }
            cur = cur.BaseType;
        }
    }

    private static void ExtractStrongTargets(
        ITypeSymbol type,
        string label,
        Location? location,
        int depth,
        HashSet<ITypeSymbol> visitedStructs,
        List<StrongEdge> edges,
        Action<INamedTypeSymbol, int> ensureNode)
    {
        if (type == null || type.TypeKind == TypeKind.Error)
            return;

        // Primitives, pointers, function pointers, type parameters, enums -> no strong ARC edge
        if (IsPrimitiveOrNonManaged(type))
            return;

        if (type is IArrayTypeSymbol arrayType)
        {
            ExtractStrongTargets(arrayType.ElementType, label, location, depth, visitedStructs, edges, ensureNode);
            return;
        }

        if (type is not INamedTypeSymbol named)
            return;

        // WeakRef<T> / WeakReference<T> -> weak reference, NEVER add strong edge
        if (IsWeakReferenceType(named))
            return;

        // Span<T> / ReadOnlySpan<T> -> stack-only ref structs, never heap-owned
        if (named.IsRefLikeType)
            return;

        if (IsIgnoredNode(named))
            return;

        // Known strong-owning collection -> recurse into generic type arguments
        if (IsKnownOwningCollection(named))
        {
            foreach (var arg in named.TypeArguments)
                ExtractStrongTargets(arg, label, location, depth, visitedStructs, edges, ensureNode);
            return;
        }

        // Value type (struct): expand instance fields transitively (e.g. Nullable<T>, KeyValuePair<K,V>, ValueTuple, custom structs)
        if (named.TypeKind == TypeKind.Struct)
        {
            if (!visitedStructs.Add(named))
                return;

            foreach (var member in named.GetMembers())
            {
                if (member is IFieldSymbol sf && !sf.IsStatic && !sf.IsConst)
                {
                    var nestedLabel = $"{label}.{GetFieldDisplayName(sf)}";
                    ExtractStrongTargets(sf.Type, nestedLabel, location, depth, visitedStructs, edges, ensureNode);
                }
            }
            return;
        }

        // Reference type (class): add direct strong edge
        if (named.TypeKind == TypeKind.Class && !named.IsStatic)
        {
            var normalized = (INamedTypeSymbol)named.WithNullableAnnotation(NullableAnnotation.None);
            edges.Add(new StrongEdge(normalized, label, location, isSubtypeEdge: false));

            if (depth < MaxGenericExpansionDepth)
                ensureNode(normalized, depth + 1);
        }
    }

    private static bool IsPrimitiveOrNonManaged(ITypeSymbol type)
    {
        if (type.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer or TypeKind.Enum or TypeKind.TypeParameter or TypeKind.Dynamic)
            return true;

        return type.SpecialType is
            SpecialType.System_Boolean or
            SpecialType.System_Char or
            SpecialType.System_SByte or
            SpecialType.System_Byte or
            SpecialType.System_Int16 or
            SpecialType.System_UInt16 or
            SpecialType.System_Int32 or
            SpecialType.System_UInt32 or
            SpecialType.System_Int64 or
            SpecialType.System_UInt64 or
            SpecialType.System_Decimal or
            SpecialType.System_Single or
            SpecialType.System_Double or
            SpecialType.System_IntPtr or
            SpecialType.System_UIntPtr or
            SpecialType.System_Void;
    }

    private static bool IsIgnoredNode(INamedTypeSymbol type)
    {
        if (type.SpecialType is
            SpecialType.System_Object or
            SpecialType.System_String or
            SpecialType.System_ValueType or
            SpecialType.System_Enum or
            SpecialType.System_Delegate or
            SpecialType.System_MulticastDelegate or
            SpecialType.System_Array)
        {
            return true;
        }

        var fullName = GetFullMetadataName(type);
        return IgnoredRootTypeNames.Contains(fullName);
    }

    private static bool IsWeakReferenceType(INamedTypeSymbol type)
    {
        var name = type.Name;
        return name.Equals("WeakRef", StringComparison.Ordinal) ||
               name.Equals("WeakReference", StringComparison.Ordinal);
    }

    private static bool IsKnownOwningCollection(INamedTypeSymbol type)
    {
        return type.IsGenericType && KnownOwningCollectionMetadataNames.Contains(type.MetadataName);
    }

    private static string GetFullMetadataName(INamedTypeSymbol type)
    {
        var ns = type.ContainingNamespace;
        if (ns == null || ns.IsGlobalNamespace)
            return type.MetadataName;
        return $"{ns.ToDisplayString()}.{type.MetadataName}";
    }

    private static string GetFieldDisplayName(IFieldSymbol field)
    {
        if (field.AssociatedSymbol is IPropertySymbol prop)
            return prop.Name;

        var name = field.Name;
        if (name.StartsWith("<", StringComparison.Ordinal))
        {
            var end = name.IndexOf(">k__BackingField", StringComparison.Ordinal);
            if (end > 1)
                return name.Substring(1, end - 1);
        }
        return name;
    }

    private static Location? GetFieldLocation(IFieldSymbol field)
    {
        if (field.AssociatedSymbol is IPropertySymbol prop)
        {
            var propLoc = prop.Locations.FirstOrDefault(l => l.IsInSource);
            if (propLoc != null)
                return propLoc;
        }
        return field.Locations.FirstOrDefault(l => l.IsInSource);
    }

    private static readonly SymbolDisplayFormat CleanTypeFormat =
        SymbolDisplayFormat.MinimallyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

    private static string FormatTypeName(INamedTypeSymbol type)
    {
        return type.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString(CleanTypeFormat);
    }

    private static bool HasSelfEdge(
        Dictionary<INamedTypeSymbol, List<StrongEdge>> graph,
        INamedTypeSymbol node)
    {
        if (!graph.TryGetValue(node, out var edges))
            return false;
        foreach (var e in edges)
        {
            if (SymbolEqualityComparer.Default.Equals(e.Target, node) && !e.IsSubtypeEdge)
                return true;
        }
        return false;
    }

    private static List<List<INamedTypeSymbol>> ComputeTarjanSccs(
        Dictionary<INamedTypeSymbol, List<StrongEdge>> graph)
    {
        var index = 0;
        var indices = new Dictionary<INamedTypeSymbol, int>(SymbolEqualityComparer.Default);
        var lowlink = new Dictionary<INamedTypeSymbol, int>(SymbolEqualityComparer.Default);
        var onStack = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        var stack = new Stack<INamedTypeSymbol>();
        var sccs = new List<List<INamedTypeSymbol>>();

        void StrongConnect(INamedTypeSymbol v)
        {
            indices[v] = index;
            lowlink[v] = index;
            index++;
            stack.Push(v);
            onStack.Add(v);

            if (graph.TryGetValue(v, out var edges))
            {
                foreach (var edge in edges)
                {
                    var w = edge.Target;
                    if (!graph.ContainsKey(w))
                        continue;

                    if (!indices.ContainsKey(w))
                    {
                        StrongConnect(w);
                        if (lowlink[w] < lowlink[v])
                            lowlink[v] = lowlink[w];
                    }
                    else if (onStack.Contains(w))
                    {
                        if (indices[w] < lowlink[v])
                            lowlink[v] = indices[w];
                    }
                }
            }

            if (lowlink[v] == indices[v])
            {
                var component = new List<INamedTypeSymbol>();
                while (true)
                {
                    var w = stack.Pop();
                    onStack.Remove(w);
                    component.Add(w);
                    if (SymbolEqualityComparer.Default.Equals(w, v))
                        break;
                }
                sccs.Add(component);
            }
        }

        // Deterministic traversal order
        var orderedNodes = graph.Keys.OrderBy(FormatTypeName, StringComparer.Ordinal).ToList();
        foreach (var node in orderedNodes)
        {
            if (!indices.ContainsKey(node))
                StrongConnect(node);
        }

        return sccs;
    }

    private static List<(INamedTypeSymbol From, StrongEdge Edge)>? ReconstructShortestCycle(
        List<INamedTypeSymbol> scc,
        Dictionary<INamedTypeSymbol, List<StrongEdge>> graph,
        IAssemblySymbol currentAssembly)
    {
        var sccSet = new HashSet<INamedTypeSymbol>(scc, SymbolEqualityComparer.Default);

        // Pick a deterministic starting node in the current assembly that has a direct field edge into the SCC
        var start = scc
            .OrderByDescending(t => SymbolEqualityComparer.Default.Equals(t.ContainingAssembly, currentAssembly))
            .ThenByDescending(t => graph.TryGetValue(t, out var es) && es.Any(e => !e.IsSubtypeEdge && sccSet.Contains(e.Target)))
            .ThenBy(FormatTypeName, StringComparer.Ordinal)
            .First();

        // Check direct self-loop first
        if (graph.TryGetValue(start, out var startEdges))
        {
            var selfFieldEdge = startEdges.FirstOrDefault(e =>
                !e.IsSubtypeEdge && SymbolEqualityComparer.Default.Equals(e.Target, start));
            if (selfFieldEdge != null)
                return new List<(INamedTypeSymbol, StrongEdge)> { (start, selfFieldEdge) };
        }

        // BFS within the SCC to find shortest cycle back to `start`, preferring field edges over subtype edges
        var parent = new Dictionary<INamedTypeSymbol, (INamedTypeSymbol Prev, StrongEdge Edge)>(SymbolEqualityComparer.Default);
        var queue = new Queue<INamedTypeSymbol>();

        if (graph.TryGetValue(start, out var firstEdges))
        {
            foreach (var edge in firstEdges.OrderBy(e => e.IsSubtypeEdge))
            {
                if (!sccSet.Contains(edge.Target))
                    continue;

                if (SymbolEqualityComparer.Default.Equals(edge.Target, start))
                    return new List<(INamedTypeSymbol, StrongEdge)> { (start, edge) };

                if (!parent.ContainsKey(edge.Target))
                {
                    parent[edge.Target] = (start, edge);
                    queue.Enqueue(edge.Target);
                }
            }
        }

        while (queue.Count > 0)
        {
            var cur = queue.Dequeue();
            if (!graph.TryGetValue(cur, out var curEdges))
                continue;

            foreach (var edge in curEdges.OrderBy(e => e.IsSubtypeEdge))
            {
                if (!sccSet.Contains(edge.Target))
                    continue;

                if (SymbolEqualityComparer.Default.Equals(edge.Target, start))
                {
                    var path = new List<(INamedTypeSymbol, StrongEdge)> { (cur, edge) };
                    var trace = cur;
                    while (!SymbolEqualityComparer.Default.Equals(trace, start))
                    {
                        var step = parent[trace];
                        path.Add((step.Prev, step.Edge));
                        trace = step.Prev;
                    }
                    path.Reverse();
                    return path;
                }

                if (!parent.ContainsKey(edge.Target))
                {
                    parent[edge.Target] = (cur, edge);
                    queue.Enqueue(edge.Target);
                }
            }
        }

        return null;
    }

    private static string FormatCycle(List<(INamedTypeSymbol From, StrongEdge Edge)> cycle)
    {
        var nodes = new StringBuilder();
        var fields = new StringBuilder();

        for (int i = 0; i < cycle.Count; i++)
        {
            if (i > 0)
            {
                nodes.Append(" -> ");
                fields.Append(" -> ");
            }
            nodes.Append(FormatTypeName(cycle[i].From));
            fields.Append('\'').Append(cycle[i].Edge.Label).Append('\'');
        }
        nodes.Append(" -> ").Append(FormatTypeName(cycle[0].From));

        if (cycle.Count == 1)
            return $"{nodes} (via field {fields})";

        return $"{nodes} (via {fields})";
    }

    private static Location SelectDiagnosticLocation(
        List<(INamedTypeSymbol From, StrongEdge Edge)> cycle,
        IAssemblySymbol currentAssembly)
    {
        foreach (var step in cycle)
        {
            if (!step.Edge.IsSubtypeEdge && step.Edge.Location != null && step.Edge.Location.IsInSource)
                return step.Edge.Location;
        }

        foreach (var step in cycle)
        {
            if (SymbolEqualityComparer.Default.Equals(step.From.ContainingAssembly, currentAssembly))
            {
                var loc = step.From.Locations.FirstOrDefault(l => l.IsInSource);
                if (loc != null)
                    return loc;
            }
        }

        return Location.None;
    }

    private sealed class StrongEdge
    {
        public INamedTypeSymbol Target { get; }
        public string Label { get; }
        public Location? Location { get; }
        public bool IsSubtypeEdge { get; }

        public StrongEdge(INamedTypeSymbol target, string label, Location? location, bool isSubtypeEdge)
        {
            Target = target;
            Label = label;
            Location = location;
            IsSubtypeEdge = isSubtypeEdge;
        }
    }
}
