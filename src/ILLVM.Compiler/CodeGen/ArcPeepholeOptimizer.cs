using System.Text;

namespace ILLVM.Compiler.CodeGen;

/// <summary>
/// 函数级 LLVM IR ARC 窥孔优化器（100% 保守安全）：
/// 1. 消除对 null 与永生全局常量（@.str.* / @illvm_type_* / @illvm_mi_*）的无意义 retain/release；
/// 2. 在单基本块内跟踪栈槽 %s.* 别名（store -> load）与未取地址局部 %l.* 所有权，消除成对冗余的 retain/release：
///    - 若目标为只读借用参数（%arg.k，调用方保证整个被调期间存活），可跨任意非释放同块指令配对消除；
///    - 若目标由未取地址且未被覆盖的局部变量（%l.k）强持有，可在 %l.k 被覆盖前跨任意 call 安全配对消除；
///    - 若刚分配/返回的新鲜拥有值（freshOwned）直接存入未取地址局部变量（%l.k）且无别名逃逸，store 消费新鲜所有权并将待配对 retain 绑定到 %l.k 生命周期；
///    - 对纯只读/非释放 runtime call 与 LLVM 纯数学内建函数，允许普通 pending retain 安全跨越。
/// </summary>
internal static class ArcPeepholeOptimizer
{
    private const string RetainPrefix = "  call void @illvm_arc_retain(ptr ";
    private const string ReleasePrefix = "  call void @illvm_arc_release(ptr ";

    public static string OptimizeFunction(string irText, HashSet<string> borrowedArgNames)
    {
        var lines = irText.Split('\n');
        var deleted = new bool[lines.Length];
        var hoistedAllocas = new List<string>();

        // 0. 将非 entry 基本块中的定长临时 alloca 提升到 entry 块顶部（排除 localloc 动态 stackalloc），
        //    彻底杜绝循环内栈增长（0xC00000FD）并让 LLVM mem2reg/SROA 将其提升至寄存器。
        int entryLineIdx = -1;
        bool inEntry = false;
        for (int i = 0; i < lines.Length; i++)
        {
            var raw = lines[i].TrimEnd('\r');
            if (raw == "entry:")
            {
                entryLineIdx = i;
                inEntry = true;
                continue;
            }
            if (IsBasicBlockHeader(raw))
            {
                inEntry = false;
                continue;
            }
            if (!inEntry &&
                raw.Contains(" = alloca ", StringComparison.Ordinal) &&
                !raw.Contains(", i64 ", StringComparison.Ordinal))
            {
                // 去除行尾 !dbg !N（entry 块顶部不依赖循环内调试位置）
                int dbgIdx = raw.IndexOf(", !dbg !", StringComparison.Ordinal);
                hoistedAllocas.Add(dbgIdx >= 0 ? raw.Substring(0, dbgIdx) : raw);
                deleted[i] = true;
            }
        }

        // 0.5 扫描被取地址的局部变量 %l.<k>（如 ldloca 传给 ref/out 参数）；未被取地址的 %l.<k> 在同块内被覆盖前绝对存活
        var addressTakenLocals = FindAddressTakenLocals(lines);

        // 按基本块边界逐块扫描；对于单前驱直落块 bb_eh_ok_*，跨块安全延续栈槽/别名/局部所有权状态
        // （不延续 pendingRetains，避免异常分派路径出现过度释放）
        EhOkCarryState? carriedState = null;
        int bbStart = 0;
        while (bbStart < lines.Length)
        {
            int bbEnd = bbStart + 1;
            while (bbEnd < lines.Length && !IsBasicBlockHeader(lines[bbEnd]))
                bbEnd++;

            var hdr = lines[bbStart].TrimEnd('\r');
            bool isSinglePredEhOk = hdr.StartsWith("bb_eh_ok_", StringComparison.Ordinal);
            OptimizeBasicBlock(lines, bbStart, bbEnd, borrowedArgNames, addressTakenLocals, deleted, isSinglePredEhOk ? carriedState : null, out carriedState);
            bbStart = bbEnd;
        }

        var sb = new StringBuilder(irText.Length);
        var relBatch = new List<string>(4);
        void FlushRelBatch()
        {
            if (relBatch.Count == 0) return;
            int idx = 0;
            while (relBatch.Count - idx >= 4)
            {
                sb.Append("  call void @illvm_arc_release_4(ptr ").Append(relBatch[idx])
                  .Append(", ptr ").Append(relBatch[idx + 1])
                  .Append(", ptr ").Append(relBatch[idx + 2])
                  .Append(", ptr ").Append(relBatch[idx + 3]).Append(")\n");
                idx += 4;
            }
            int rem = relBatch.Count - idx;
            if (rem == 3)
                sb.Append("  call void @illvm_arc_release_3(ptr ").Append(relBatch[idx])
                  .Append(", ptr ").Append(relBatch[idx + 1])
                  .Append(", ptr ").Append(relBatch[idx + 2]).Append(")\n");
            else if (rem == 2)
                sb.Append("  call void @illvm_arc_release_2(ptr ").Append(relBatch[idx])
                  .Append(", ptr ").Append(relBatch[idx + 1]).Append(")\n");
            else if (rem == 1)
                sb.Append("  call void @illvm_arc_release(ptr ").Append(relBatch[idx]).Append(")\n");
            relBatch.Clear();
        }

        for (int i = 0; i < lines.Length; i++)
        {
            if (deleted[i]) continue;
            var raw = lines[i].TrimEnd('\r');
            // 仅合并无 !dbg 附注的连续纯 release 行，保持调试行号精确性
            if (raw.StartsWith(ReleasePrefix, StringComparison.Ordinal) &&
                !raw.Contains("!dbg", StringComparison.Ordinal))
            {
                var arg = ExtractArcArg(raw, ReleasePrefix.Length);
                if (arg != null)
                {
                    relBatch.Add(arg);
                    if (relBatch.Count == 4) FlushRelBatch();
                    continue;
                }
            }
            FlushRelBatch();
            sb.Append(lines[i]);
            if (i + 1 < lines.Length) sb.Append('\n');
            if (i == entryLineIdx && hoistedAllocas.Count > 0)
            {
                for (int h = 0; h < hoistedAllocas.Count; h++)
                {
                    sb.Append(hoistedAllocas[h]);
                    sb.Append('\n');
                }
            }
        }
        FlushRelBatch();
        return sb.ToString();
    }

    private static bool IsBasicBlockHeader(string rawLine)
    {
        var line = rawLine.TrimEnd('\r');
        if (line.Length == 0) return false;
        if (line[0] == ' ' || line[0] == ';' || line[0] == '}') return false;
        return line.EndsWith(':') || line.StartsWith("define ", StringComparison.Ordinal);
    }

    private static HashSet<string> FindAddressTakenLocals(string[] lines)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd('\r');
            int idx = line.IndexOf("%l.", StringComparison.Ordinal);
            if (idx < 0) continue;

            // 允许的安全形态：
            // 1) "  %l.N = alloca ..."
            // 2) "  %tM = load ptr, ptr %l.N" (可选 ", !dbg !...")
            // 3) "  store ptr <val>, ptr %l.N" (可选 ", !dbg !...")
            if (line.StartsWith("  %l.", StringComparison.Ordinal) && line.Contains(" = alloca ", StringComparison.Ordinal))
                continue;
            if (line.StartsWith("  %", StringComparison.Ordinal) && line.Contains(" = load ptr, ptr %l.", StringComparison.Ordinal))
                continue;
            if (line.StartsWith("  store ptr ", StringComparison.Ordinal))
            {
                int dstIdx = line.IndexOf(", ptr %l.", StringComparison.Ordinal);
                if (dstIdx > 0)
                {
                    // 确保 %l. 没有作为 store 的值本身出现（只作为目标地址）
                    var valPart = line.Substring("  store ptr ".Length, dstIdx - "  store ptr ".Length);
                    if (!valPart.Contains("%l.", StringComparison.Ordinal))
                        continue;
                }
            }

            // 其他任何出现（例如作为 call 参数、gep 基址、store 的值）均视为被取地址
            int pos = idx;
            while (pos >= 0 && pos < line.Length)
            {
                int end = pos + 3;
                while (end < line.Length && char.IsDigit(line[end])) end++;
                if (end > pos + 3)
                    taken.Add(line.Substring(pos, end - pos));
                pos = line.IndexOf("%l.", end, StringComparison.Ordinal);
            }
        }
        return taken;
    }

    private sealed record EhOkCarryState(
        Dictionary<string, string> SlotValues,
        Dictionary<string, string> Aliases,
        Dictionary<string, string> LocalSourceOf,
        Dictionary<string, string> LocalHoldsValue);

    private static void OptimizeBasicBlock(
        string[] lines,
        int start,
        int end,
        HashSet<string> borrowedArgNames,
        HashSet<string> addressTakenLocals,
        bool[] deleted,
        EhOkCarryState? incomingState,
        out EhOkCarryState outgoingState)
    {
        // %s_* 栈槽 -> 当前存入的规范 SSA 值
        var slotValues = incomingState != null
            ? new Dictionary<string, string>(incomingState.SlotValues, StringComparer.Ordinal)
            : new Dictionary<string, string>(StringComparer.Ordinal);
        // %tN -> 规范 SSA 值（通过 %s_* 栈槽 load 还原）
        var aliases = incomingState != null
            ? new Dictionary<string, string>(incomingState.Aliases, StringComparer.Ordinal)
            : new Dictionary<string, string>(StringComparer.Ordinal);
        // %tN -> 来源局部变量 %l.k（仅记录未被取地址的 ptr 局部变量的直接 load）
        var localSourceOf = incomingState != null
            ? new Dictionary<string, string>(incomingState.LocalSourceOf, StringComparer.Ordinal)
            : new Dictionary<string, string>(StringComparer.Ordinal);
        // 规范 SSA 值 -> 当前强持有该值的未取地址局部变量 %l.k（store ptr X, ptr %l.k 后建立，覆写 %l.k 时失效）
        var localHoldsValue = incomingState != null
            ? new Dictionary<string, string>(incomingState.LocalHoldsValue, StringComparer.Ordinal)
            : new Dictionary<string, string>(StringComparer.Ordinal);
        // 尚未逃逸的新鲜拥有返回值（allocator / @illvm_fn_* / @illvm_iface_* 返回的 +1 指针）；
        // 在首次存入未取地址局部变量 %l.k 时，其 +1 转移给 %l.k，不会误消费同值上的 pending retain。
        var freshOwned = new HashSet<string>(StringComparer.Ordinal);
        // 规范 SSA 值 -> 未配对的 retain 行号栈（OwnerLocal 非空表示由未被覆盖的局部变量持有强引用）
        var pendingRetains = new Dictionary<string, Stack<(int LineIdx, bool IsBorrowed, string? OwnerLocal)>>(StringComparer.Ordinal);

        string Resolve(string operand)
        {
            while (aliases.TryGetValue(operand, out var next) && next != operand)
                operand = next;
            return operand;
        }

        string? FindOwnerLocal(string canon)
        {
            if (localSourceOf.TryGetValue(canon, out var loc))
                return loc;
            if (localHoldsValue.TryGetValue(canon, out var hloc))
                return hloc;
            return null;
        }

        for (int i = start; i < end; i++)
        {
            var line = lines[i].TrimEnd('\r');
            if (line.Length == 0) continue;

            // 1. 识别 call void @illvm_arc_retain(ptr X)
            if (line.StartsWith(RetainPrefix, StringComparison.Ordinal))
            {
                var arg = ExtractArcArg(line, RetainPrefix.Length);
                if (arg != null)
                {
                    var canon = Resolve(arg);
                    if (IsImmortalOrNull(canon))
                    {
                        deleted[i] = true;
                        continue;
                    }
                    bool isBorrowed = borrowedArgNames.Contains(canon);
                    string? ownerLocal = isBorrowed ? null : FindOwnerLocal(canon);
                    if (!pendingRetains.TryGetValue(canon, out var stk))
                    {
                        stk = new Stack<(int, bool, string?)>();
                        pendingRetains[canon] = stk;
                    }
                    stk.Push((i, isBorrowed, ownerLocal));
                    continue;
                }
            }

            // 2. 识别 call void @illvm_arc_release(ptr X)
            if (line.StartsWith(ReleasePrefix, StringComparison.Ordinal))
            {
                var arg = ExtractArcArg(line, ReleasePrefix.Length);
                if (arg != null)
                {
                    var canon = Resolve(arg);
                    if (IsImmortalOrNull(canon))
                    {
                        deleted[i] = true;
                        continue;
                    }
                    if (pendingRetains.TryGetValue(canon, out var stk) && stk.Count > 0)
                    {
                        var (retainLine, _, _) = stk.Pop();
                        deleted[retainLine] = true;
                        deleted[i] = true;
                        continue;
                    }
                    // 外部 release 可能降低非借用/非局部对象的引用计数：
                    // 若被释放指针仍归属某个未取地址局部变量（尚未被覆写），该局部的强引用可能已被释放，保守失效之。
                    var relOwner = FindOwnerLocal(canon);
                    if (relOwner != null)
                        InvalidateOwnerLocal(pendingRetains, localSourceOf, localHoldsValue, relOwner);
                    ClearNonBorrowedPending(pendingRetains);
                    freshOwned.Clear();
                    continue;
                }
            }

            // 3. 跟踪栈槽 store ptr <val>, ptr %s_<k>_ptr；
            //    若写入未取地址局部变量 %l.k 且值为未逃逸的 freshOwned，则 freshOwned 的 +1 归 %l.k 持有，
            //    待配对 retain 绑定到 OwnerLocal=%l.k；否则保守消费 1 个所有权（弹出不删除）。
            if (line.StartsWith("  store ptr ", StringComparison.Ordinal))
            {
                if (TryParseStackSlotStore(line, out var val, out var slot))
                {
                    slotValues[slot] = Resolve(val);
                    continue;
                }
                if (TryParseLocalPtrStore(line, out var locDst) && !addressTakenLocals.Contains(locDst))
                {
                    InvalidateOwnerLocal(pendingRetains, localSourceOf, localHoldsValue, locDst);
                    if (TryParseNonStackPtrStoreVal(line, out var localStoredVal))
                    {
                        var canon = Resolve(localStoredVal);
                        if (!IsImmortalOrNull(canon))
                        {
                            if (freshOwned.Remove(canon))
                            {
                                // 新鲜拥有值的 +1 由本次 store 转移给 %l.k，既有 pending retain 全部受 %l.k 强持有保护
                                localHoldsValue[canon] = locDst;
                                BindPendingRetainsToLocal(pendingRetains, canon, locDst);
                            }
                            else if (pendingRetains.TryGetValue(canon, out var stk) && stk.Count > 0)
                            {
                                stk.Pop();
                                localHoldsValue[canon] = locDst;
                            }
                        }
                    }
                    continue;
                }
                if (TryParseLocalPtrStore(line, out var takenLocDst))
                {
                    InvalidateOwnerLocal(pendingRetains, localSourceOf, localHoldsValue, takenLocDst);
                }
                if (TryParseNonStackPtrStoreVal(line, out var storedVal))
                {
                    var canon = Resolve(storedVal);
                    freshOwned.Remove(canon);
                    if (pendingRetains.TryGetValue(canon, out var stk) && stk.Count > 0)
                        stk.Pop();
                    continue;
                }
            }

            // 4. 跟踪栈槽 %t = load ptr, ptr %s_<k>_ptr（兼容 %s.<k>.ptr）
            if (line.StartsWith("  %", StringComparison.Ordinal) &&
                (line.Contains(" = load ptr, ptr %s_", StringComparison.Ordinal) ||
                 line.Contains(" = load ptr, ptr %s.", StringComparison.Ordinal)))
            {
                if (TryParseStackSlotLoad(line, out var dst, out var slot))
                {
                    if (slotValues.TryGetValue(slot, out var storedVal))
                        aliases[dst] = storedVal;
                    continue;
                }
            }

            // 4.5 跟踪未被取地址的局部变量加载 %t = load ptr, ptr %l.<k>
            if (line.StartsWith("  %", StringComparison.Ordinal) && line.Contains(" = load ptr, ptr %l.", StringComparison.Ordinal))
            {
                if (TryParseLocalPtrLoad(line, out var dst, out var locName) && !addressTakenLocals.Contains(locName))
                {
                    localSourceOf[dst] = locName;
                    continue;
                }
            }

            // 5. 跟踪借用参数直接加载 %t = load ptr, ptr %p.<k>（-g 调试模式保留了 %p.<k>）
            if (line.StartsWith("  %", StringComparison.Ordinal) && line.Contains(" = load ptr, ptr %p.", StringComparison.Ordinal))
            {
                if (TryParseBorrowedParamLoad(line, borrowedArgNames, out var dst, out var argName))
                {
                    aliases[dst] = argName;
                    continue;
                }
            }

            // 6. 其他任何 call 指令：仅纯只读/非释放 runtime call 与 LLVM 纯数学内建函数可安全跨越；
            //    其余 call 可能改变非借用且非局部变量持有对象的生命周期，保守清空 pending 与 freshOwned。
            if (line.Contains(" call ", StringComparison.Ordinal) && !IsNonReleasingCall(line))
            {
                ClearNonBorrowedPending(pendingRetains);
                freshOwned.Clear();
                if (TryParseFreshOwnedCall(line, out var freshDst))
                    freshOwned.Add(freshDst);
            }
        }

        outgoingState = new EhOkCarryState(slotValues, aliases, localSourceOf, localHoldsValue);
    }

    private static void ClearNonBorrowedPending(Dictionary<string, Stack<(int LineIdx, bool IsBorrowed, string? OwnerLocal)>> pending)
    {
        foreach (var kv in pending)
        {
            if (kv.Value.Count == 0) continue;
            var top = kv.Value.Peek();
            if (!top.IsBorrowed && top.OwnerLocal == null)
                kv.Value.Clear();
        }
    }

    private static void BindPendingRetainsToLocal(
        Dictionary<string, Stack<(int LineIdx, bool IsBorrowed, string? OwnerLocal)>> pending,
        string canon,
        string localName)
    {
        if (!pending.TryGetValue(canon, out var stk) || stk.Count == 0)
            return;
        var items = stk.ToArray(); // top-first
        stk.Clear();
        for (int idx = items.Length - 1; idx >= 0; idx--)
        {
            var entry = items[idx];
            stk.Push((entry.LineIdx, entry.IsBorrowed, entry.IsBorrowed ? null : localName));
        }
    }

    private static void InvalidateOwnerLocal(
        Dictionary<string, Stack<(int LineIdx, bool IsBorrowed, string? OwnerLocal)>> pending,
        Dictionary<string, string> localSourceOf,
        Dictionary<string, string> localHoldsValue,
        string localName)
    {
        foreach (var kv in pending)
        {
            if (kv.Value.Count == 0) continue;
            bool affected = false;
            foreach (var entry in kv.Value)
            {
                if (entry.OwnerLocal == localName)
                {
                    affected = true;
                    break;
                }
            }
            if (affected)
                kv.Value.Clear();
        }
        RemoveByValue(localSourceOf, localName);
        RemoveByValue(localHoldsValue, localName);
    }

    private static void RemoveByValue(Dictionary<string, string> map, string targetValue)
    {
        List<string>? toRemove = null;
        foreach (var kv in map)
        {
            if (kv.Value == targetValue)
            {
                toRemove ??= new List<string>();
                toRemove.Add(kv.Key);
            }
        }
        if (toRemove != null)
        {
            for (int i = 0; i < toRemove.Count; i++)
                map.Remove(toRemove[i]);
        }
    }

    private static bool IsNonReleasingCall(string line)
    {
        return line.Contains("@illvm_eh_peek()", StringComparison.Ordinal) ||
               line.Contains("@illvm_eh_has()", StringComparison.Ordinal) ||
               line.Contains("@illvm_array_length(", StringComparison.Ordinal) ||
               line.Contains("@illvm_array_check_elem(", StringComparison.Ordinal) ||
               line.Contains("@illvm_string_hash(", StringComparison.Ordinal) ||
               line.Contains("@illvm_string_equals(", StringComparison.Ordinal) ||
               line.Contains("@illvm_string_compare(", StringComparison.Ordinal) ||
               line.Contains("@illvm_iface_lookup(", StringComparison.Ordinal) ||
               line.Contains("@illvm_arc_live_count()", StringComparison.Ordinal) ||
               line.Contains("@llvm.expect.", StringComparison.Ordinal) ||
               line.Contains("@llvm.cttz.", StringComparison.Ordinal) ||
               line.Contains("@llvm.ctlz.", StringComparison.Ordinal) ||
               line.Contains("@llvm.ctpop.", StringComparison.Ordinal) ||
               line.Contains("@llvm.abs.", StringComparison.Ordinal) ||
               line.Contains("@llvm.smin.", StringComparison.Ordinal) ||
               line.Contains("@llvm.smax.", StringComparison.Ordinal) ||
               line.Contains("@llvm.umin.", StringComparison.Ordinal) ||
               line.Contains("@llvm.umax.", StringComparison.Ordinal) ||
               line.Contains("@llvm.fabs.", StringComparison.Ordinal) ||
               line.Contains("@llvm.sqrt.", StringComparison.Ordinal) ||
               line.Contains("@llvm.floor.", StringComparison.Ordinal) ||
               line.Contains("@llvm.ceil.", StringComparison.Ordinal) ||
               line.Contains("@llvm.round.", StringComparison.Ordinal) ||
               line.Contains("@llvm.trunc.", StringComparison.Ordinal) ||
               line.Contains("@llvm.fma.", StringComparison.Ordinal) ||
               line.Contains("@llvm.minnum.", StringComparison.Ordinal) ||
               line.Contains("@llvm.maxnum.", StringComparison.Ordinal) ||
               line.Contains("@llvm.copysign.", StringComparison.Ordinal);
    }

    private static bool TryParseFreshOwnedCall(string line, out string dst)
    {
        dst = string.Empty;
        if (!line.StartsWith("  %", StringComparison.Ordinal))
            return false;
        int eq = line.IndexOf(" = call ptr @", StringComparison.Ordinal);
        if (eq < 0) return false;
        if (!line.Contains("@illvm_arc_alloc(", StringComparison.Ordinal) &&
            !line.Contains("@illvm_cwso_alloc(", StringComparison.Ordinal) &&
            !line.Contains("@illvm_array_alloc(", StringComparison.Ordinal) &&
            !line.Contains("@illvm_array_alloc_ex(", StringComparison.Ordinal) &&
            !line.Contains("@illvm_array_alloc_ref(", StringComparison.Ordinal) &&
            !line.Contains("@illvm_string_from_", StringComparison.Ordinal) &&
            !line.Contains("@illvm_delegate_alloc(", StringComparison.Ordinal) &&
            !line.Contains("@illvm_fn_", StringComparison.Ordinal) &&
            !line.Contains("@illvm_iface_", StringComparison.Ordinal))
            return false;
        dst = line.Substring(2, eq - 2).Trim();
        return dst.StartsWith('%');
    }

    private static bool TryParseLocalPtrLoad(string line, out string dst, out string locName)
    {
        dst = string.Empty;
        locName = string.Empty;
        int eq = line.IndexOf(" = load ptr, ptr %l.", StringComparison.Ordinal);
        if (eq < 0) return false;
        dst = line.Substring(2, eq - 2).Trim();
        int locStart = eq + " = load ptr, ptr ".Length;
        int locEnd = line.IndexOfAny([',', ' '], locStart);
        locName = locEnd < 0 ? line.Substring(locStart) : line.Substring(locStart, locEnd - locStart);
        return locName.StartsWith("%l.", StringComparison.Ordinal);
    }

    private static bool TryParseLocalPtrStore(string line, out string locName)
    {
        locName = string.Empty;
        int idx = line.IndexOf(", ptr %l.", StringComparison.Ordinal);
        if (idx < 0) return false;
        int locStart = idx + ", ptr ".Length;
        int locEnd = line.IndexOfAny([',', ' '], locStart);
        locName = locEnd < 0 ? line.Substring(locStart) : line.Substring(locStart, locEnd - locStart);
        return locName.StartsWith("%l.", StringComparison.Ordinal);
    }

    private static bool IsImmortalOrNull(string operand)
    {
        return operand == "null" ||
               operand.StartsWith("%ea.", StringComparison.Ordinal) ||
               operand.StartsWith("@.str.", StringComparison.Ordinal) ||
               operand.StartsWith("@__illvm_type_", StringComparison.Ordinal) ||
               operand.StartsWith("@illvm_type_", StringComparison.Ordinal) ||
               operand.StartsWith("@__illvm_mi_", StringComparison.Ordinal) ||
               operand.StartsWith("@illvm_mi_", StringComparison.Ordinal);
    }

    private static string? ExtractArcArg(string line, int prefixLen)
    {
        int closeIdx = line.IndexOf(')', prefixLen);
        if (closeIdx <= prefixLen) return null;
        return line.Substring(prefixLen, closeIdx - prefixLen).Trim();
    }

    private static bool TryParseStackSlotStore(string line, out string val, out string slot)
    {
        // "  store ptr <val>, ptr %s_<...>" (or %s.<...>, optional ", !dbg !N")
        val = string.Empty;
        slot = string.Empty;
        const string prefix = "  store ptr ";
        int comma = line.IndexOf(", ptr %s_", prefix.Length, StringComparison.Ordinal);
        if (comma < 0) comma = line.IndexOf(", ptr %s.", prefix.Length, StringComparison.Ordinal);
        if (comma < 0) return false;
        val = line.Substring(prefix.Length, comma - prefix.Length).Trim();
        int slotStart = comma + ", ptr ".Length;
        int slotEnd = line.IndexOfAny([',', ' '], slotStart);
        slot = slotEnd < 0 ? line.Substring(slotStart) : line.Substring(slotStart, slotEnd - slotStart);
        return true;
    }

    private static bool TryParseNonStackPtrStoreVal(string line, out string val)
    {
        val = string.Empty;
        const string prefix = "  store ptr ";
        int comma = line.IndexOf(", ptr ", prefix.Length, StringComparison.Ordinal);
        if (comma < 0) return false;
        val = line.Substring(prefix.Length, comma - prefix.Length).Trim();
        return val.Length > 0 && val != "null";
    }

    private static bool TryParseStackSlotLoad(string line, out string dst, out string slot)
    {
        // "  %t123 = load ptr, ptr %s_<...>" (or %s.<...>, optional ", !dbg !N")
        dst = string.Empty;
        slot = string.Empty;
        int eq = line.IndexOf(" = load ptr, ptr %s_", StringComparison.Ordinal);
        if (eq < 0) eq = line.IndexOf(" = load ptr, ptr %s.", StringComparison.Ordinal);
        if (eq < 0) return false;
        dst = line.Substring(2, eq - 2).Trim();
        int slotStart = eq + " = load ptr, ptr ".Length;
        int slotEnd = line.IndexOfAny([',', ' '], slotStart);
        slot = slotEnd < 0 ? line.Substring(slotStart) : line.Substring(slotStart, slotEnd - slotStart);
        return true;
    }

    private static bool TryParseBorrowedParamLoad(string line, HashSet<string> borrowedArgNames, out string dst, out string argName)
    {
        // "  %t123 = load ptr, ptr %p.<k>"
        dst = string.Empty;
        argName = string.Empty;
        int eq = line.IndexOf(" = load ptr, ptr %p.", StringComparison.Ordinal);
        if (eq < 0) return false;
        dst = line.Substring(2, eq - 2).Trim();
        int idxStart = eq + " = load ptr, ptr %p.".Length;
        int idxEnd = line.IndexOfAny([',', ' '], idxStart);
        var idxStr = idxEnd < 0 ? line.Substring(idxStart) : line.Substring(idxStart, idxEnd - idxStart);
        var candidate = $"%arg.{idxStr}";
        if (!borrowedArgNames.Contains(candidate)) return false;
        argName = candidate;
        return true;
    }
}
