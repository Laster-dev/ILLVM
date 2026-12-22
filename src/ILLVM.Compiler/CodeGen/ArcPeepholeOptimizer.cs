using System.Text;

namespace ILLVM.Compiler.CodeGen;

/// <summary>
/// 函数级 LLVM IR ARC 窥孔优化器（100% 保守安全）：
/// 1. 消除对 null 与永生全局常量（@.str.* / @illvm_type_* / @illvm_mi_*）的无意义 retain/release；
/// 2. 在单基本块内跟踪栈槽 %s.* 别名（store -> load），消除成对冗余的 retain/release：
///    - 若目标为只读借用参数（%arg.k，调用方保证整个被调期间存活），可跨任意非释放同块指令配对消除；
///    - 若目标为普通 SSA 指针，在无任何 call 指令介入的安全区间内配对消除。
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

        // 按基本块边界逐块扫描
        int bbStart = 0;
        while (bbStart < lines.Length)
        {
            int bbEnd = bbStart + 1;
            while (bbEnd < lines.Length && !IsBasicBlockHeader(lines[bbEnd]))
                bbEnd++;

            OptimizeBasicBlock(lines, bbStart, bbEnd, borrowedArgNames, deleted);
            bbStart = bbEnd;
        }

        var sb = new StringBuilder(irText.Length);
        for (int i = 0; i < lines.Length; i++)
        {
            if (deleted[i]) continue;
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
        return sb.ToString();
    }

    private static bool IsBasicBlockHeader(string rawLine)
    {
        var line = rawLine.TrimEnd('\r');
        if (line.Length == 0) return false;
        if (line[0] == ' ' || line[0] == ';' || line[0] == '}') return false;
        return line.EndsWith(':') || line.StartsWith("define ", StringComparison.Ordinal);
    }

    private static void OptimizeBasicBlock(
        string[] lines,
        int start,
        int end,
        HashSet<string> borrowedArgNames,
        bool[] deleted)
    {
        // %s.* 栈槽 -> 当前存入的规范 SSA 值
        var slotValues = new Dictionary<string, string>(StringComparer.Ordinal);
        // %tN -> 规范 SSA 值（通过 %s.* 栈槽 load 还原）
        var aliases = new Dictionary<string, string>(StringComparer.Ordinal);
        // 规范 SSA 值 -> 未配对的 retain 行号栈（每个元素记录 (lineIdx, isBorrowed)）
        var pendingRetains = new Dictionary<string, Stack<(int LineIdx, bool IsBorrowed)>>(StringComparer.Ordinal);

        string Resolve(string operand)
        {
            while (aliases.TryGetValue(operand, out var next) && next != operand)
                operand = next;
            return operand;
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
                    if (!pendingRetains.TryGetValue(canon, out var stk))
                    {
                        stk = new Stack<(int, bool)>();
                        pendingRetains[canon] = stk;
                    }
                    stk.Push((i, isBorrowed));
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
                        var (retainLine, _) = stk.Pop();
                        deleted[retainLine] = true;
                        deleted[i] = true;
                        continue;
                    }
                    // 外部 release 可能降低非借用对象的引用计数：清空所有非借用的 pending retains
                    ClearNonBorrowedPending(pendingRetains);
                    continue;
                }
            }

            // 3. 跟踪栈槽 store ptr <val>, ptr %s.<k>.ptr；若写入非栈槽（如局部/字段/数组），则消费 1 个所有权（弹出不删除）
            if (line.StartsWith("  store ptr ", StringComparison.Ordinal))
            {
                if (TryParseStackSlotStore(line, out var val, out var slot))
                {
                    slotValues[slot] = Resolve(val);
                    continue;
                }
                if (TryParseNonStackPtrStoreVal(line, out var storedVal))
                {
                    var canon = Resolve(storedVal);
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

            // 5. 跟踪借用参数直接加载 %t = load ptr, ptr %p.<k>（-g 调试模式保留了 %p.<k>）
            if (line.StartsWith("  %", StringComparison.Ordinal) && line.Contains(" = load ptr, ptr %p.", StringComparison.Ordinal))
            {
                if (TryParseBorrowedParamLoad(line, borrowedArgNames, out var dst, out var argName))
                {
                    aliases[dst] = argName;
                    continue;
                }
            }

            // 6. 其他任何 call 指令：非借用对象的生命周期可能被被调函数改变，清空非借用的 pending retains
            //    注：@illvm_eh_peek() 仅读取 TLS 异常指针，不修改任何对象引用计数，可安全跨越。
            if (line.Contains(" call ", StringComparison.Ordinal) &&
                !line.Contains("@illvm_eh_peek()", StringComparison.Ordinal))
            {
                ClearNonBorrowedPending(pendingRetains);
            }
        }
    }

    private static void ClearNonBorrowedPending(Dictionary<string, Stack<(int LineIdx, bool IsBorrowed)>> pending)
    {
        foreach (var kv in pending)
        {
            if (kv.Value.Count == 0) continue;
            if (!kv.Value.Peek().IsBorrowed)
                kv.Value.Clear();
        }
    }

    private static bool IsImmortalOrNull(string operand)
    {
        return operand == "null" ||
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
