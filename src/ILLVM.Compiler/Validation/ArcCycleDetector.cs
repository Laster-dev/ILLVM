using System.Text;
using ILLVM.Compiler.Analysis;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ILLVM.Compiler.Validation;

/// <summary>
/// ILLVM 编译期 ARC 强引用循环静态检测器（基于 Tarjan 强连通分量算法）：
/// 对可达的 Mono.Cecil 特化类型图（含继承、结构体展开、数组与强持有容器）构建强引用依赖图，
/// 发现潜在循环引用时生成 ILLVM010 警告诊断（不中断原生 AOT 编译）。
/// </summary>
public static class ArcCycleDetector
{
    public const string DiagnosticCode = "ILLVM010";

    private const int MaxGenericExpansionDepth = 4;

    private static readonly HashSet<string> IgnoredRootTypes = new(StringComparer.Ordinal)
    {
        "System.Object",
        "System.String",
        "System.Exception",
        "System.ValueType",
        "System.Enum",
        "System.Delegate",
        "System.MulticastDelegate",
        "System.Array",
        "System.Type",
        "System.Void",
        "System.IntPtr",
        "System.UIntPtr"
    };

    private static readonly HashSet<string> CoreLibAssemblyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "ILLVM.CoreLib",
        "mscorlib",
        "System.Private.CoreLib",
        "System.Runtime"
    };

    private static readonly HashSet<string> KnownOwningCollectionNames = new(StringComparer.Ordinal)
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

    /// <summary>
    /// 从可达的特化方法集合中发现所有可达类型，并检测其中涉及用户类型的 ARC 强引用循环。
    /// </summary>
    public static List<Diagnostic> DetectCycles(IEnumerable<SpecializedMethod> methods)
    {
        var seedTypes = new Dictionary<string, SpecializedType>(StringComparer.Ordinal);

        void TryAddTypeRef(TypeReference? typeRef)
        {
            if (typeRef == null) return;
            if (typeRef is PinnedType pinned) { TryAddTypeRef(pinned.ElementType); return; }
            if (typeRef is RequiredModifierType reqMod) { TryAddTypeRef(reqMod.ElementType); return; }
            if (typeRef is OptionalModifierType optMod) { TryAddTypeRef(optMod.ElementType); return; }
            if (typeRef is FunctionPointerType) return;
            if (typeRef is ByReferenceType byRef) { TryAddTypeRef(byRef.ElementType); return; }
            if (typeRef is PointerType ptr) { TryAddTypeRef(ptr.ElementType); return; }
            if (typeRef is ArrayType arr) { TryAddTypeRef(arr.ElementType); return; }
            if (typeRef is GenericParameter) return;
            if (typeRef.IsPrimitive || IgnoredRootTypes.Contains(typeRef.FullName)) return;

            var def = SafeResolve(typeRef);
            if (def == null || def.IsEnum || def.IsInterface || def.IsValueType) return;
            if (IsStaticClass(def) || IsWeakReferenceType(def) || def.Name == "<Module>") return;

            var typeArgs = GenericContext.ExtractTypeArgs(typeRef);
            var spec = new SpecializedType(def, typeArgs);
            seedTypes.TryAdd(spec.Key, spec);
        }

        foreach (var spec in methods)
        {
            var method = spec.Definition;
            var decl = method.DeclaringType;
            if (decl != null && !decl.IsEnum && !decl.IsInterface && !decl.IsValueType &&
                !IsStaticClass(decl) && !IsWeakReferenceType(decl) && decl.Name != "<Module>" &&
                !IgnoredRootTypes.Contains(decl.FullName))
            {
                var st = new SpecializedType(decl, spec.TypeArgs);
                seedTypes.TryAdd(st.Key, st);
            }

            TryAddTypeRef(spec.Context.Substitute(method.ReturnType));
            foreach (var p in method.Parameters)
                TryAddTypeRef(spec.Context.Substitute(p.ParameterType));

            if (!method.HasBody) continue;

            foreach (var v in method.Body.Variables)
                TryAddTypeRef(spec.Context.Substitute(v.VariableType));

            foreach (var instr in method.Body.Instructions)
            {
                switch (instr.Operand)
                {
                    case TypeReference tr:
                        TryAddTypeRef(spec.Context.Substitute(tr));
                        break;
                    case FieldReference fr:
                        TryAddTypeRef(spec.Context.Substitute(fr.DeclaringType));
                        TryAddTypeRef(spec.Context.Substitute(fr.FieldType));
                        break;
                    case MethodReference mr:
                        TryAddTypeRef(spec.Context.Substitute(mr.DeclaringType));
                        break;
                }
            }
        }

        return DetectCycles(seedTypes.Values, excludeCoreLibOnlyCycles: true);
    }

    /// <summary>
    /// 直接对给定程序集中定义的所有非静态引用类型执行 ARC 强引用循环检测。
    /// </summary>
    public static List<Diagnostic> DetectCycles(AssemblyDefinition assembly, bool excludeCoreLibOnlyCycles = false)
    {
        var seeds = new List<SpecializedType>();
        foreach (var module in assembly.Modules)
        {
            foreach (var type in module.Types)
                CollectAssemblyTypes(type, seeds);
        }
        return DetectCycles(seeds, excludeCoreLibOnlyCycles);
    }

    /// <summary>
    /// 对给定的特化类型集合构建强引用图并运行 Tarjan SCC 循环检测。
    /// </summary>
    public static List<Diagnostic> DetectCycles(
        IEnumerable<SpecializedType> seedTypes,
        bool excludeCoreLibOnlyCycles = true)
    {
        var nodes = new Dictionary<string, SpecializedType>(StringComparer.Ordinal);
        var graph = new Dictionary<string, List<StrongEdge>>(StringComparer.Ordinal);
        var queue = new Queue<(SpecializedType Type, int Depth)>();

        void EnsureNode(SpecializedType st, int depth)
        {
            if (IsIgnoredNode(st.Definition) || IsWeakReferenceType(st.Definition))
                return;
            if (nodes.TryAdd(st.Key, st))
            {
                graph[st.Key] = new List<StrongEdge>();
                queue.Enqueue((st, depth));
            }
        }

        foreach (var st in seedTypes)
        {
            if (st.Definition.IsEnum || st.Definition.IsInterface || st.Definition.IsValueType ||
                IsStaticClass(st.Definition) || st.Definition.Name == "<Module>")
                continue;
            EnsureNode(st, 0);
        }

        if (nodes.Count == 0)
            return new List<Diagnostic>();

        // 1. Expand strong reference edges from instance fields (including inherited fields)
        while (queue.Count > 0)
        {
            var (current, depth) = queue.Dequeue();
            var edges = graph[current.Key];

            foreach (var (fieldDef, concreteFieldType) in GetAllInstanceFields(current))
            {
                var label = GetFieldDisplayName(fieldDef.Name);
                var visitedStructs = new HashSet<string>(StringComparer.Ordinal);
                ExtractStrongTargets(
                    concreteFieldType,
                    label,
                    depth,
                    visitedStructs,
                    edges,
                    EnsureNode);
            }
        }

        // 2. Add polymorphic subtype edges (Base -> Derived) among discovered nodes
        foreach (var derived in nodes.Values.ToList())
        {
            var cur = derived;
            while (cur.Definition.BaseType != null)
            {
                var baseRef = cur.Context.Substitute(cur.Definition.BaseType);
                var baseDef = SafeResolve(baseRef);
                if (baseDef == null || IsIgnoredNode(baseDef))
                    break;

                var baseSpec = new SpecializedType(baseDef, GenericContext.ExtractTypeArgs(baseRef));
                if (graph.TryGetValue(baseSpec.Key, out var baseEdges))
                {
                    baseEdges.Add(new StrongEdge(
                        derived.Key,
                        $"as {FormatTypeName(derived)}",
                        isSubtypeEdge: true));
                }

                cur = baseSpec;
            }
        }

        // 3. Tarjan Strongly Connected Components (SCC)
        var sccs = ComputeTarjanSccs(graph);
        var diagnostics = new List<Diagnostic>();

        foreach (var scc in sccs)
        {
            bool hasCycle = scc.Count > 1 ||
                            (scc.Count == 1 && HasSelfEdge(graph, scc[0]));
            if (!hasCycle)
                continue;

            if (excludeCoreLibOnlyCycles && !scc.Any(k => !IsCoreLibType(nodes[k].Definition)))
                continue;

            var cycle = ReconstructShortestCycle(scc, graph, nodes);
            if (cycle == null || cycle.Count == 0)
                continue;

            if (!cycle.Any(step => !step.Edge.IsSubtypeEdge))
                continue;

            var cycleText = FormatCycle(cycle, nodes);
            var message = $"Potential ARC strong-reference cycle detected: {cycleText}. " +
                          "Reference cycles leak memory in no-GC ARC mode; break the cycle with WeakReference<T> / WeakRef<T> or clear references in Dispose().";

            var (filePath, line, column) = TryGetSourceLocation(nodes[cycle[0].FromKey].Definition);
            diagnostics.Add(new Diagnostic(
                DiagnosticCode,
                message,
                filePath,
                line,
                column,
                DiagnosticSeverity.Warning));
        }

        return diagnostics;
    }

    private static void CollectAssemblyTypes(TypeDefinition type, List<SpecializedType> results)
    {
        if (type.Name != "<Module>" && !type.IsEnum && !type.IsInterface && !type.IsValueType &&
            !IsStaticClass(type) && !IsIgnoredNode(type) && !IsWeakReferenceType(type))
        {
            results.Add(new SpecializedType(type, []));
        }

        foreach (var nested in type.NestedTypes)
            CollectAssemblyTypes(nested, results);
    }

    private static IEnumerable<(FieldDefinition Field, TypeReference ConcreteFieldType)> GetAllInstanceFields(SpecializedType spec)
    {
        var cur = spec;
        var seenBases = new HashSet<string>(StringComparer.Ordinal);
        while (cur != null && !IsIgnoredNode(cur.Definition) && seenBases.Add(cur.Key))
        {
            foreach (var f in cur.Definition.Fields)
            {
                if (!f.IsStatic && !f.HasConstant)
                    yield return (f, cur.Context.Substitute(f.FieldType));
            }

            if (cur.Definition.BaseType == null)
                break;

            var baseRef = cur.Context.Substitute(cur.Definition.BaseType);
            var baseDef = SafeResolve(baseRef);
            if (baseDef == null || IsIgnoredNode(baseDef))
                break;

            cur = new SpecializedType(baseDef, GenericContext.ExtractTypeArgs(baseRef));
        }
    }

    private static void ExtractStrongTargets(
        TypeReference typeRef,
        string label,
        int depth,
        HashSet<string> visitedStructs,
        List<StrongEdge> edges,
        Action<SpecializedType, int> ensureNode)
    {
        if (typeRef == null)
            return;

        if (typeRef is PointerType or FunctionPointerType or ByReferenceType or GenericParameter)
            return;

        if (typeRef is PinnedType pinnedMod)
        {
            ExtractStrongTargets(pinnedMod.ElementType, label, depth, visitedStructs, edges, ensureNode);
            return;
        }
        if (typeRef is RequiredModifierType reqMod)
        {
            ExtractStrongTargets(reqMod.ElementType, label, depth, visitedStructs, edges, ensureNode);
            return;
        }
        if (typeRef is OptionalModifierType optMod)
        {
            ExtractStrongTargets(optMod.ElementType, label, depth, visitedStructs, edges, ensureNode);
            return;
        }

        if (typeRef.IsPrimitive || IgnoredRootTypes.Contains(typeRef.FullName))
            return;

        // Arrays own their elements strongly
        if (typeRef is ArrayType arrayType)
        {
            ExtractStrongTargets(arrayType.ElementType, label, depth, visitedStructs, edges, ensureNode);
            return;
        }

        var def = SafeResolve(typeRef);
        if (def == null || def.IsEnum)
            return;

        // WeakRef<T> / WeakReference<T> -> NEVER add strong edge
        if (IsWeakReferenceType(def))
            return;

        // Span<T> / ReadOnlySpan<T> (byref-like stack structs)
        if (IsByRefLikeStruct(def))
            return;

        if (IsIgnoredNode(def))
            return;

        // Known strong-owning generic collection -> extract type arguments
        if (typeRef is GenericInstanceType git && KnownOwningCollectionNames.Contains(def.Name))
        {
            foreach (var arg in git.GenericArguments)
                ExtractStrongTargets(arg, label, depth, visitedStructs, edges, ensureNode);
            return;
        }

        // Value type (struct) -> expand instance fields transitively
        if (def.IsValueType)
        {
            var structSpec = new SpecializedType(def, GenericContext.ExtractTypeArgs(typeRef));
            if (!visitedStructs.Add(structSpec.Key))
                return;

            foreach (var sf in def.Fields)
            {
                if (!sf.IsStatic && !sf.HasConstant)
                {
                    var concreteFieldType = structSpec.Context.Substitute(sf.FieldType);
                    var nestedLabel = $"{label}.{GetFieldDisplayName(sf.Name)}";
                    ExtractStrongTargets(concreteFieldType, nestedLabel, depth, visitedStructs, edges, ensureNode);
                }
            }
            return;
        }

        // Reference type (class)
        if (!def.IsInterface && !IsStaticClass(def))
        {
            var targetSpec = new SpecializedType(def, GenericContext.ExtractTypeArgs(typeRef));
            edges.Add(new StrongEdge(targetSpec.Key, label, isSubtypeEdge: false));

            if (depth < MaxGenericExpansionDepth)
                ensureNode(targetSpec, depth + 1);
        }
    }

    private static TypeDefinition? SafeResolve(TypeReference typeRef)
    {
        try
        {
            return typeRef.Resolve();
        }
        catch
        {
            return null;
        }
    }

    private static bool IsStaticClass(TypeDefinition def) => def.IsAbstract && def.IsSealed;

    private static bool IsIgnoredNode(TypeDefinition def) => IgnoredRootTypes.Contains(def.FullName);

    private static bool IsWeakReferenceType(TypeDefinition def)
    {
        var name = def.Name;
        var tick = name.IndexOf('`');
        var baseName = tick >= 0 ? name.Substring(0, tick) : name;
        return baseName.Equals("WeakRef", StringComparison.Ordinal) ||
               baseName.Equals("WeakReference", StringComparison.Ordinal);
    }

    private static bool IsByRefLikeStruct(TypeDefinition def)
    {
        if (!def.IsValueType) return false;
        if (def.Name is "Span`1" or "ReadOnlySpan`1") return true;
        foreach (var attr in def.CustomAttributes)
        {
            if (attr.AttributeType.FullName == "System.Runtime.CompilerServices.IsByRefLikeAttribute")
                return true;
        }
        return false;
    }

    private static bool IsCoreLibType(TypeDefinition def)
    {
        var asmName = def.Module?.Assembly?.Name?.Name;
        return asmName != null && CoreLibAssemblyNames.Contains(asmName);
    }

    private static string GetFieldDisplayName(string fieldName)
    {
        if (fieldName.StartsWith("<", StringComparison.Ordinal))
        {
            var end = fieldName.IndexOf(">k__BackingField", StringComparison.Ordinal);
            if (end > 1)
                return fieldName.Substring(1, end - 1);
        }
        return fieldName;
    }

    private static string FormatTypeName(SpecializedType st)
    {
        var simple = StripGenericArity(st.Definition.Name);
        if (st.TypeArgs.Length == 0)
            return simple;

        var args = string.Join(", ", st.TypeArgs.Select(FormatTypeRefShort));
        return $"{simple}<{args}>";
    }

    private static string FormatTypeRefShort(TypeReference tr)
    {
        if (tr is ArrayType arr)
            return $"{FormatTypeRefShort(arr.ElementType)}[]";
        if (tr is GenericInstanceType git)
        {
            var simple = StripGenericArity(git.ElementType.Name);
            var args = string.Join(", ", git.GenericArguments.Select(FormatTypeRefShort));
            return $"{simple}<{args}>";
        }
        return StripGenericArity(tr.Name);
    }

    private static string StripGenericArity(string name)
    {
        var tick = name.IndexOf('`');
        return tick >= 0 ? name.Substring(0, tick) : name;
    }

    private static bool HasSelfEdge(Dictionary<string, List<StrongEdge>> graph, string nodeKey)
    {
        if (!graph.TryGetValue(nodeKey, out var edges))
            return false;
        return edges.Any(e => !e.IsSubtypeEdge && e.TargetKey == nodeKey);
    }

    private static List<List<string>> ComputeTarjanSccs(Dictionary<string, List<StrongEdge>> graph)
    {
        var index = 0;
        var indices = new Dictionary<string, int>(StringComparer.Ordinal);
        var lowlink = new Dictionary<string, int>(StringComparer.Ordinal);
        var onStack = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<string>();
        var sccs = new List<List<string>>();

        void StrongConnect(string v)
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
                    var w = edge.TargetKey;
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
                var component = new List<string>();
                while (true)
                {
                    var w = stack.Pop();
                    onStack.Remove(w);
                    component.Add(w);
                    if (w == v)
                        break;
                }
                sccs.Add(component);
            }
        }

        foreach (var key in graph.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            if (!indices.ContainsKey(key))
                StrongConnect(key);
        }

        return sccs;
    }

    private static List<(string FromKey, StrongEdge Edge)>? ReconstructShortestCycle(
        List<string> scc,
        Dictionary<string, List<StrongEdge>> graph,
        Dictionary<string, SpecializedType> nodes)
    {
        var sccSet = new HashSet<string>(scc, StringComparer.Ordinal);

        var start = scc
            .OrderByDescending(k => !IsCoreLibType(nodes[k].Definition))
            .ThenByDescending(k => graph.TryGetValue(k, out var es) && es.Any(e => !e.IsSubtypeEdge && sccSet.Contains(e.TargetKey)))
            .ThenBy(k => k, StringComparer.Ordinal)
            .First();

        if (graph.TryGetValue(start, out var startEdges))
        {
            var selfEdge = startEdges.FirstOrDefault(e => !e.IsSubtypeEdge && e.TargetKey == start);
            if (selfEdge != null)
                return new List<(string, StrongEdge)> { (start, selfEdge) };
        }

        var parent = new Dictionary<string, (string Prev, StrongEdge Edge)>(StringComparer.Ordinal);
        var queue = new Queue<string>();

        if (graph.TryGetValue(start, out var firstEdges))
        {
            foreach (var edge in firstEdges.OrderBy(e => e.IsSubtypeEdge))
            {
                if (!sccSet.Contains(edge.TargetKey))
                    continue;

                if (edge.TargetKey == start)
                    return new List<(string, StrongEdge)> { (start, edge) };

                if (!parent.ContainsKey(edge.TargetKey))
                {
                    parent[edge.TargetKey] = (start, edge);
                    queue.Enqueue(edge.TargetKey);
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
                if (!sccSet.Contains(edge.TargetKey))
                    continue;

                if (edge.TargetKey == start)
                {
                    var path = new List<(string, StrongEdge)> { (cur, edge) };
                    var trace = cur;
                    while (trace != start)
                    {
                        var step = parent[trace];
                        path.Add((step.Prev, step.Edge));
                        trace = step.Prev;
                    }
                    path.Reverse();
                    return path;
                }

                if (!parent.ContainsKey(edge.TargetKey))
                {
                    parent[edge.TargetKey] = (cur, edge);
                    queue.Enqueue(edge.TargetKey);
                }
            }
        }

        return null;
    }

    private static string FormatCycle(
        List<(string FromKey, StrongEdge Edge)> cycle,
        Dictionary<string, SpecializedType> nodes)
    {
        var nodePath = new StringBuilder();
        var fieldPath = new StringBuilder();

        for (int i = 0; i < cycle.Count; i++)
        {
            if (i > 0)
            {
                nodePath.Append(" -> ");
                fieldPath.Append(" -> ");
            }
            nodePath.Append(FormatTypeName(nodes[cycle[i].FromKey]));
            fieldPath.Append('\'').Append(cycle[i].Edge.Label).Append('\'');
        }
        nodePath.Append(" -> ").Append(FormatTypeName(nodes[cycle[0].FromKey]));

        if (cycle.Count == 1)
            return $"{nodePath} (via field {fieldPath})";

        return $"{nodePath} (via {fieldPath})";
    }

    private static (string? FilePath, int Line, int Column) TryGetSourceLocation(TypeDefinition type)
    {
        foreach (var method in type.Methods)
        {
            if (method.HasBody && method.DebugInformation.HasSequencePoints)
            {
                var sp = method.DebugInformation.SequencePoints.FirstOrDefault(p => !p.IsHidden);
                if (sp != null)
                    return (sp.Document.Url, sp.StartLine, sp.StartColumn);
            }
        }
        return (null, 0, 0);
    }

    private sealed class StrongEdge
    {
        public string TargetKey { get; }
        public string Label { get; }
        public bool IsSubtypeEdge { get; }

        public StrongEdge(string targetKey, string label, bool isSubtypeEdge)
        {
            TargetKey = targetKey;
            Label = label;
            IsSubtypeEdge = isSubtypeEdge;
        }
    }
}
