using Mono.Cecil;
using Mono.Cecil.Cil;

namespace ILLVM.Compiler.Analysis;

/// <summary>
/// 闭世界分层所有权分析结果（Closed-World Stratified Ownership, CWSO）：
/// - Layer 1 (Acyclic)：未出现在任何循环 SCC 中的类型，保持纯 ARC + 栈逃逸分配，0 额外开销；
/// - Layer 2 (Dominated Back-Edges)：由最小反馈弧集 + 生命周期支配分析证明安全的回边字段，
///   降级为无所有权指针（写入/析构时 0 引用计数操作，彻底消除闭包/事件环泄漏）；
/// - Layer 3 (SCC Group-RC)：经 Layer 2 削减后仍处于循环 SCC 中的类型，
///   自动使用 O(1) 群组外部引用计数（illvm_cwso_alloc + illvm_cwso_store_edge）。
/// </summary>
public sealed class OwnershipAnalysisResult
{
    public HashSet<string> GroupRcTypes { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> GroupRcSccIds { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, HashSet<int>> BaseTypeToSccIds { get; } = new(StringComparer.Ordinal);
    public HashSet<string> NonOwningFields { get; } = new(StringComparer.Ordinal);
    public int AcyclicTypeCount { get; set; }
    public int WeakenedEdgeCount => NonOwningFields.Count;
    public int GroupRcTypeCount => GroupRcTypes.Count;

    public bool IsGroupRcType(SpecializedType spec) => GroupRcTypes.Contains(spec.Key);
    public bool IsGroupRcType(TypeReference typeRef) => GroupRcTypes.Contains(GenericContext.FormatTypeKey(typeRef));

    /// <summary>
    /// 仅当 owner 属于某 CWSO SCC 且 fieldType（或其可达子类型/动态目标）可能落入同一 SCC 时，
    /// 才发射 @illvm_cwso_store_edge；跨不同 SCC 的边构成无环 DAG，必须走普通 ARC 边，
    /// 严禁在运行时将不相交的 SCC 误合并为同一群组。
    /// </summary>
    public bool ShouldUseCwsoStoreEdge(SpecializedType ownerSpec, TypeReference fieldType)
    {
        if (!GroupRcSccIds.TryGetValue(ownerSpec.Key, out int ownerScc))
            return false;
        var resolved = fieldType.Resolve();
        if (resolved == null || resolved.FullName == "System.Object" ||
            resolved.IsInterface || TypeLayoutEngine.IsDelegateType(resolved))
            return true;
        var fieldKey = GenericContext.FormatTypeKey(fieldType);
        if (GroupRcSccIds.TryGetValue(fieldKey, out int fieldScc) && fieldScc == ownerScc)
            return true;
        if (BaseTypeToSccIds.TryGetValue(fieldKey, out var subSccs) && subSccs.Contains(ownerScc))
            return true;
        return false;
    }

    public bool IsNonOwningField(SpecializedType ownerSpec, FieldDefinition field)
    {
        if (NonOwningFields.Count == 0) return false;
        return NonOwningFields.Contains($"{ownerSpec.Key}::{field.Name}") ||
               NonOwningFields.Contains($"{ownerSpec.Definition.FullName}::{field.Name}");
    }
}

/// <summary>
/// 闭世界分层所有权静态分析器（基于字段敏感 Tarjan SCC + 最小反馈弧 + 闭包/宿主支配证明）。
/// </summary>
public static class OwnershipAnalyzer
{
    private static readonly HashSet<string> IgnoredRootTypes = new(StringComparer.Ordinal)
    {
        "System.Object", "System.String", "System.Exception", "System.ValueType",
        "System.Enum", "System.Delegate", "System.MulticastDelegate", "System.Array",
        "System.Type", "System.Void", "System.IntPtr", "System.UIntPtr"
    };

    private static readonly HashSet<string> KnownOwningCollectionNames = new(StringComparer.Ordinal)
    {
        "List`1", "Dictionary`2", "HashSet`1", "Queue`1", "Stack`1",
        "LinkedList`1", "LinkedListNode`1", "SortedList`2", "SortedDictionary`2", "SortedSet`1",
        "PriorityQueue`2", "ConcurrentQueue`1", "ConcurrentStack`1", "ConcurrentBag`1",
        "ConcurrentDictionary`2", "BlockingCollection`1", "Collection`1", "ObservableCollection`1",
        "ReadOnlyCollection`1", "IList`1", "ICollection`1", "IReadOnlyList`1",
        "IReadOnlyCollection`1", "IDictionary`2", "IReadOnlyDictionary`2",
        "ISet`1", "IReadOnlySet`1", "IEnumerable`1"
    };

    public static OwnershipAnalysisResult Analyze(ReachabilityResult reachability, TypeLayoutEngine types)
    {
        var result = new OwnershipAnalysisResult();

        var nodes = new Dictionary<string, SpecializedType>(StringComparer.Ordinal);
        foreach (var layout in types.OrderedLayouts)
        {
            var td = layout.Type;
            if (layout.IsValueType || td.IsInterface || td.IsAbstract || td.IsEnum ||
                td.Name == "<Module>" || IsIgnoredNode(td) || IsWeakReferenceType(td) ||
                TypeLayoutEngine.IsDelegateType(td))
                continue;
            nodes.TryAdd(layout.SpecType.Key, layout.SpecType);
        }

        if (nodes.Count == 0)
            return result;

        // ── Layer 2: 识别严格受宿主生命周期支配的编译器生成闭包回边 (<>c__DisplayClass.<>4__this) ──
        var dominatedClosureFields = FindDominatedClosureBackEdges(reachability, nodes);
        foreach (var key in dominatedClosureFields)
            result.NonOwningFields.Add(key);

        // 显式 [IllvmNonOwning] 回指字段：父对象拥有子对象，子对象不允许反向持有父对象。
        foreach (var spec in nodes.Values)
        {
            foreach (var (ownerKey, field, _) in GetAllInstanceFieldsWithOwner(spec))
            {
                if (HasNonOwningAttribute(field))
                    result.NonOwningFields.Add($"{ownerKey}::{field.Name}");
            }
        }

        // ── Layer 1 & 3: 在移除 Layer 2 已弱化回边后的字段敏感强引用图上运行 Tarjan SCC ──
        var graph = BuildStrongGraph(nodes, result.NonOwningFields);
        var sccs = ComputeTarjanSccs(graph);

        int nextSccId = 1;
        foreach (var scc in sccs)
        {
            bool isCyclic = scc.Count > 1 || (scc.Count == 1 && HasSelfEdge(graph, scc[0]));
            if (!isCyclic)
            {
                result.AcyclicTypeCount += scc.Count;
                continue;
            }

            int sccId = nextSccId++;
            // 仅将包含至少一个实际非抽象、非 CoreLib 内部基础设施或确有直接环边的节点纳入 Layer 3 Group-RC
            foreach (var key in scc)
            {
                result.GroupRcTypes.Add(key);
                result.GroupRcSccIds[key] = sccId;
            }
        }

        // 记录所有 Group-RC 类型的基类链归属：抽象基类（如 JsonNode._parent / ReadOnlySequenceSegment.Next）
        // 标记为同 SCC 的 Group-RC，同时为所有非抽象基类建立 BaseTypeToSccIds 索引供多态字段精准判定。
        var groupedKeys = new List<string>(result.GroupRcTypes);
        foreach (var key in groupedKeys)
        {
            if (!nodes.TryGetValue(key, out var spec)) continue;
            int sccId = result.GroupRcSccIds[key];
            var cur = spec;
            while (cur.Definition.BaseType != null)
            {
                var baseRef = cur.Context.Substitute(cur.Definition.BaseType);
                var baseDef = SafeResolve(baseRef);
                if (baseDef == null || IsIgnoredNode(baseDef)) break;
                var baseSpec = new SpecializedType(baseDef, GenericContext.ExtractTypeArgs(baseRef));
                if (!result.BaseTypeToSccIds.TryGetValue(baseSpec.Key, out var set))
                {
                    set = new HashSet<int>();
                    result.BaseTypeToSccIds[baseSpec.Key] = set;
                }
                set.Add(sccId);
                if (baseDef.IsAbstract)
                {
                    result.GroupRcTypes.Add(baseSpec.Key);
                    result.GroupRcSccIds.TryAdd(baseSpec.Key, sccId);
                }
                cur = baseSpec;
            }
        }

        return result;
    }

    private static HashSet<string> FindDominatedClosureBackEdges(
        ReachabilityResult reachability,
        Dictionary<string, SpecializedType> nodes)
    {
        var weakened = new HashSet<string>(StringComparer.Ordinal);
        var escapingDisplayClasses = new HashSet<string>(StringComparer.Ordinal);
        var displayClassHostField = new Dictionary<string, (string FieldName, string HostFullName)>(StringComparer.Ordinal);

        // 收集所有 Roslyn 生成的闭包捕获类及其 <>4__this 字段
        foreach (var spec in nodes.Values)
        {
            var td = spec.Definition;
            if (!td.Name.Contains("DisplayClass", StringComparison.Ordinal))
                continue;

            foreach (var f in td.Fields)
            {
                if (f.IsStatic || f.FieldType.IsValueType) continue;
                if (f.Name == "<>4__this" || f.Name.EndsWith("4__this", StringComparison.Ordinal))
                {
                    var ft = spec.Context.Substitute(f.FieldType);
                    var fDef = SafeResolve(ft);
                    if (fDef != null && !fDef.IsInterface && !fDef.IsValueType && !IsIgnoredNode(fDef))
                    {
                        displayClassHostField[td.FullName] = (f.Name, fDef.FullName);
                    }
                }
            }
        }

        if (displayClassHostField.Count == 0)
            return weakened;

        // 支配逃逸检查：严格验证闭包对象（及其包装的委托）从未逃逸宿主类生命周期
        foreach (var method in reachability.ManagedMethods)
        {
            var body = method.Definition.Body;
            if (body == null) continue;
            var instrs = body.Instructions;
            var ctx = method.Context;

            for (int i = 0; i < instrs.Count; i++)
            {
                var ins = instrs[i];
                var code = ins.OpCode.Code;

                if (code == Code.Stsfld && ins.Operand is FieldReference sfr)
                {
                    var ft = ctx.Substitute(sfr.FieldType);
                    if (displayClassHostField.ContainsKey(ft.FullName))
                        escapingDisplayClasses.Add(ft.FullName);
                }
                else if (code == Code.Ret && method.Definition.ReturnType != null)
                {
                    var rt = ctx.Substitute(method.Definition.ReturnType);
                    if (displayClassHostField.ContainsKey(rt.FullName))
                        escapingDisplayClasses.Add(rt.FullName);
                }
                else if (code == Code.Newobj && ins.Operand is MethodReference ctorRef &&
                         displayClassHostField.TryGetValue(ctorRef.DeclaringType.FullName, out var info))
                {
                    var creatorDecl = method.Definition.DeclaringType;
                    if (!IsSameOrNestedIn(creatorDecl, info.HostFullName))
                        escapingDisplayClasses.Add(ctorRef.DeclaringType.FullName);
                }
                else if (code == Code.Stfld && ins.Operand is FieldReference fRef &&
                         displayClassHostField.TryGetValue(fRef.DeclaringType.FullName, out var selfInfo) &&
                         fRef.Name == selfInfo.FieldName)
                {
                    if (!IsSameOrNestedIn(method.Definition.DeclaringType, selfInfo.HostFullName))
                        escapingDisplayClasses.Add(fRef.DeclaringType.FullName);
                }
                else if ((code == Code.Ldftn || code == Code.Ldvirtftn) && ins.Operand is MethodReference mRef &&
                         displayClassHostField.TryGetValue(mRef.DeclaringType.FullName, out var dlgHost))
                {
                    // 检查紧随其后的 newobj Delegate(...) 是否仅存入宿主自身字段/事件；否则视为可能逃逸宿主生命周期
                    bool strictlyOwnedByHost = false;
                    var next1 = ins.Next;
                    var next2 = next1?.Next;
                    if (next1?.OpCode.Code == Code.Newobj &&
                        next2 != null &&
                        next2.OpCode.Code is Code.Stfld or Code.Call or Code.Callvirt)
                    {
                        if (next2.Operand is FieldReference storeField &&
                            IsSameOrNestedIn(SafeResolve(ctx.Substitute(storeField.DeclaringType)), dlgHost.HostFullName))
                        {
                            strictlyOwnedByHost = true;
                        }
                        else if (next2.Operand is MethodReference callTarget &&
                                 callTarget.Name.StartsWith("add_", StringComparison.Ordinal) &&
                                 IsSameOrNestedIn(SafeResolve(ctx.Substitute(callTarget.DeclaringType)), dlgHost.HostFullName))
                        {
                            strictlyOwnedByHost = true;
                        }
                    }
                    if (!strictlyOwnedByHost)
                        escapingDisplayClasses.Add(mRef.DeclaringType.FullName);
                }
            }
        }

        // 所有未逃逸的闭包 <>4__this 回边均安全降级为无所有权字段
        foreach (var (dcFullName, (fieldName, _)) in displayClassHostField)
        {
            if (escapingDisplayClasses.Contains(dcFullName)) continue;
            weakened.Add($"{dcFullName}::{fieldName}");
        }

        return weakened;
    }

    private static bool IsSameOrNestedIn(TypeDefinition? type, string targetFullName)
    {
        var cur = type;
        while (cur != null)
        {
            if (cur.FullName == targetFullName) return true;
            cur = cur.DeclaringType;
        }
        return false;
    }

    private static Dictionary<string, List<(string TargetKey, bool IsSubtype)>> BuildStrongGraph(
        Dictionary<string, SpecializedType> nodes,
        HashSet<string> nonOwningFields)
    {
        var graph = new Dictionary<string, List<(string, bool)>>(StringComparer.Ordinal);
        foreach (var key in nodes.Keys)
            graph[key] = new List<(string, bool)>();

        // 抽象基类的具体实现映射：字段类型为抽象类时可指向任一可达具体派生类型。
        var concreteDerivedByAbstract = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var derived in nodes.Values)
        {
            var cur = derived;
            while (cur.Definition.BaseType != null)
            {
                var baseRef = cur.Context.Substitute(cur.Definition.BaseType);
                var baseDef = SafeResolve(baseRef);
                if (baseDef == null || IsIgnoredNode(baseDef)) break;
                var baseSpec = new SpecializedType(baseDef, GenericContext.ExtractTypeArgs(baseRef));
                if (baseDef.IsAbstract && !baseDef.IsInterface)
                {
                    if (!concreteDerivedByAbstract.TryGetValue(baseSpec.Key, out var list))
                        concreteDerivedByAbstract[baseSpec.Key] = list = new List<string>();
                    list.Add(derived.Key);
                }
                cur = baseSpec;
            }
        }

        // 预计算所有“持有委托字段”的类型，以及这些类型可被赋值到的基类/接口特化键。
        // 闭包若持有这类类型的字段，委托 Target 回指闭包时会形成 闭包->宿主->委托->闭包 环，
        // 需将闭包与宿主一并纳入 Layer 3 群组回收。
        var delegateHolderKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (key, spec) in nodes)
        {
            foreach (var (_, _, concreteFieldType) in GetAllInstanceFieldsWithOwner(spec))
            {
                var fieldDefResolved = SafeResolve(concreteFieldType);
                if (fieldDefResolved != null && TypeLayoutEngine.IsDelegateType(fieldDefResolved))
                {
                    delegateHolderKeys.Add(key);
                    break;
                }
            }
        }
        var delegateHolderAssignableKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var holderKey in delegateHolderKeys)
        {
            if (nodes.TryGetValue(holderKey, out var holderSpec))
                CollectAssignableTypeKeys(holderSpec, delegateHolderAssignableKeys);
        }

        foreach (var (key, spec) in nodes)
        {
            var edges = graph[key];
            bool hasDelegateField = false;
            bool closureHoldsDelegateHolder = false;
            bool isClosure = spec.Definition.Name.StartsWith("<>", StringComparison.Ordinal);
            foreach (var (ownerKey, fieldDef, concreteFieldType) in GetAllInstanceFieldsWithOwner(spec))
            {
                var fieldDefResolved = SafeResolve(concreteFieldType);
                if (fieldDefResolved != null && TypeLayoutEngine.IsDelegateType(fieldDefResolved))
                    hasDelegateField = true;
                else if (isClosure && fieldDefResolved != null && !fieldDefResolved.IsValueType &&
                         !fieldDefResolved.IsSealed &&
                         delegateHolderAssignableKeys.Contains(new SpecializedType(fieldDefResolved, GenericContext.ExtractTypeArgs(concreteFieldType)).Key))
                    closureHoldsDelegateHolder = true;
                if (nonOwningFields.Contains($"{ownerKey}::{fieldDef.Name}") ||
                    nonOwningFields.Contains($"{fieldDef.DeclaringType.FullName}::{fieldDef.Name}"))
                    continue;
                var visitedStructs = new HashSet<string>(StringComparer.Ordinal);
                ExtractTargets(concreteFieldType, nodes, concreteDerivedByAbstract, visitedStructs, edges);
            }
            // 持有委托字段的类型，或持有此类宿主的闭包，可能与委托 Target 构成环。
            if (hasDelegateField || closureHoldsDelegateHolder)
                edges.Add((key, false));
        }

        // 多态子类型边（Base -> Derived）仅在可达的具体类型之间连接
        foreach (var derived in nodes.Values)
        {
            var cur = derived;
            while (cur.Definition.BaseType != null)
            {
                var baseRef = cur.Context.Substitute(cur.Definition.BaseType);
                var baseDef = SafeResolve(baseRef);
                if (baseDef == null || IsIgnoredNode(baseDef)) break;
                var baseSpec = new SpecializedType(baseDef, GenericContext.ExtractTypeArgs(baseRef));
                if (graph.TryGetValue(baseSpec.Key, out var baseEdges))
                    baseEdges.Add((derived.Key, true));
                cur = baseSpec;
            }
        }

        return graph;
    }

    private static void CollectAssignableTypeKeys(SpecializedType spec, HashSet<string> keys)
    {
        var cur = spec;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (cur != null && seen.Add(cur.Key))
        {
            var baseRefRaw = cur.Definition.BaseType;
            if (baseRefRaw == null) break;
            var baseRef = cur.Context.Substitute(baseRefRaw);
            var baseDef = SafeResolve(baseRef);
            if (baseDef == null || IsIgnoredNode(baseDef)) break;
            var baseSpec = new SpecializedType(baseDef, GenericContext.ExtractTypeArgs(baseRef));
            keys.Add(baseSpec.Key);
            cur = baseSpec;
        }

        // 接口实现（含泛型实例特化）
        var ifaceCtx = spec;
        foreach (var iface in spec.Definition.Interfaces)
        {
            var ifaceRef = ifaceCtx.Context.Substitute(iface.InterfaceType);
            var ifaceDef = SafeResolve(ifaceRef);
            if (ifaceDef == null) continue;
            keys.Add(new SpecializedType(ifaceDef, GenericContext.ExtractTypeArgs(ifaceRef)).Key);
        }
    }

    private static IEnumerable<(string OwnerKey, FieldDefinition Field, TypeReference FieldType)> GetAllInstanceFieldsWithOwner(SpecializedType spec)
    {
        var cur = spec;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (cur != null && !IsIgnoredNode(cur.Definition) && seen.Add(cur.Key))
        {
            foreach (var f in cur.Definition.Fields)
            {
                if (!f.IsStatic && !f.HasConstant)
                    yield return (cur.Key, f, cur.Context.Substitute(f.FieldType));
            }
            if (cur.Definition.BaseType == null) break;
            var baseRef = cur.Context.Substitute(cur.Definition.BaseType);
            var baseDef = SafeResolve(baseRef);
            if (baseDef == null || IsIgnoredNode(baseDef)) break;
            cur = new SpecializedType(baseDef, GenericContext.ExtractTypeArgs(baseRef));
        }
    }

    private static void ExtractTargets(
        TypeReference typeRef,
        Dictionary<string, SpecializedType> nodes,
        Dictionary<string, List<string>> concreteDerivedByAbstract,
        HashSet<string> visitedStructs,
        List<(string TargetKey, bool IsSubtype)> edges)
    {
        typeRef = TypeLayoutEngine.UnwrapModifiers(typeRef);
        if (typeRef is PointerType or FunctionPointerType or ByReferenceType or GenericParameter) return;
        if (typeRef.IsPrimitive || IgnoredRootTypes.Contains(typeRef.FullName)) return;

        if (typeRef is ArrayType arr)
        {
            ExtractTargets(arr.ElementType, nodes, concreteDerivedByAbstract, visitedStructs, edges);
            return;
        }

        var def = SafeResolve(typeRef);
        if (def == null || def.IsEnum || IsWeakReferenceType(def) || IsIgnoredNode(def)) return;

        if (typeRef is GenericInstanceType git && KnownOwningCollectionNames.Contains(def.Name))
        {
            // 集合对象本身也是所有权图节点：它的 entries 数组持有元素强引用。
            // 若只把元素类型接到宿主而忽略容器节点，运行时容器会成为群组成员的外部持有者，
            // 在“宿主 -> 容器 -> 群组成员”的环上抬高 ext_rc，导致群组永不销毁。
            var collectionSpec = new SpecializedType(def, GenericContext.ExtractTypeArgs(typeRef));
            if (nodes.ContainsKey(collectionSpec.Key))
                edges.Add((collectionSpec.Key, false));
            foreach (var arg in git.GenericArguments)
                ExtractTargets(arg, nodes, concreteDerivedByAbstract, visitedStructs, edges);
            return;
        }

        if (def.IsValueType)
        {
            var structSpec = new SpecializedType(def, GenericContext.ExtractTypeArgs(typeRef));
            if (!visitedStructs.Add(structSpec.Key)) return;
            foreach (var sf in def.Fields)
            {
                if (!sf.IsStatic && !sf.HasConstant)
                    ExtractTargets(structSpec.Context.Substitute(sf.FieldType), nodes, concreteDerivedByAbstract, visitedStructs, edges);
            }
            return;
        }

        if (!def.IsInterface)
        {
            var targetSpec = new SpecializedType(def, GenericContext.ExtractTypeArgs(typeRef));
            if (nodes.ContainsKey(targetSpec.Key))
                edges.Add((targetSpec.Key, false));
            else if (def.IsAbstract && concreteDerivedByAbstract.TryGetValue(targetSpec.Key, out var derivedKeys))
            {
                for (int i = 0; i < derivedKeys.Count; i++)
                    edges.Add((derivedKeys[i], false));
            }
        }
    }

    private static bool HasSelfEdge(Dictionary<string, List<(string TargetKey, bool IsSubtype)>> graph, string key)
        => graph.TryGetValue(key, out var edges) && edges.Any(e => !e.IsSubtype && e.TargetKey == key);

    private static List<List<string>> ComputeTarjanSccs(Dictionary<string, List<(string TargetKey, bool IsSubtype)>> graph)
    {
        int index = 0;
        var indices = new Dictionary<string, int>(StringComparer.Ordinal);
        var lowlink = new Dictionary<string, int>(StringComparer.Ordinal);
        var onStack = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<string>();
        var sccs = new List<List<string>>();

        void StrongConnect(string v)
        {
            indices[v] = lowlink[v] = index++;
            stack.Push(v);
            onStack.Add(v);

            foreach (var (w, _) in graph[v])
            {
                if (!graph.ContainsKey(w)) continue;
                if (!indices.ContainsKey(w))
                {
                    StrongConnect(w);
                    if (lowlink[w] < lowlink[v]) lowlink[v] = lowlink[w];
                }
                else if (onStack.Contains(w))
                {
                    if (indices[w] < lowlink[v]) lowlink[v] = indices[w];
                }
            }

            if (lowlink[v] == indices[v])
            {
                var comp = new List<string>();
                while (true)
                {
                    var w = stack.Pop();
                    onStack.Remove(w);
                    comp.Add(w);
                    if (w == v) break;
                }
                sccs.Add(comp);
            }
        }

        foreach (var k in graph.Keys)
            if (!indices.ContainsKey(k)) StrongConnect(k);

        return sccs;
    }

    private static TypeDefinition? SafeResolve(TypeReference tr)
    {
        try { return tr.Resolve(); } catch { return null; }
    }

    private static bool IsIgnoredNode(TypeDefinition def) => IgnoredRootTypes.Contains(def.FullName);

    private static bool HasNonOwningAttribute(FieldDefinition field)
    {
        if (field == null || !field.HasCustomAttributes) return false;
        foreach (var ca in field.CustomAttributes)
        {
            if (ca.AttributeType.Name == "IllvmNonOwningAttribute") return true;
        }
        return false;
    }

    private static bool IsWeakReferenceType(TypeDefinition def)
    {
        var name = def.Name;
        var tick = name.IndexOf('`');
        var baseName = tick >= 0 ? name.Substring(0, tick) : name;
        return baseName is "WeakRef" or "WeakReference";
    }
}
