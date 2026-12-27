using System.Diagnostics;
using ILLVM.Tests.Framework;
using static ILLVM.Tests.Framework.TestHarness;

namespace ILLVM.Tests.Suites;

public static class CollectionsAndLinqTests
{
    [IllvmTest("collections", Name = "Phase3StdLibAndCollections", Order = 400)]
    public static void TestPhase3StdLibAndCollections()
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

    [IllvmTest("collections", Name = "Module5CollectionsAndLinq", Order = 410)]
    public static void TestModule5CollectionsAndLinq()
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

    [IllvmTest("collections", Name = "Wave34CollectionsBuffersBase64", Order = 420)]
    public static void TestWave34CollectionsBuffersBase64()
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

    [IllvmTest("collections", Name = "Wave35LazyLinq", Order = 430)]
    public static void TestWave35LazyLinq()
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

    [IllvmTest("collections", Name = "EcosystemParityFoundations", Order = 440)]
    public static void TestEcosystemParityFoundations()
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

    [IllvmTest("collections", Name = "DeepMultiNamespaceBclParity", Order = 450)]
    public static void TestDeepMultiNamespaceBclParity()
    {
        Console.WriteLine("\n[Test] Phase 4: Deep Multi-Namespace BCL Parity (Regex, XDocument, Immutable, Channels, Pipelines, Asn1+Crypto)");
        const string code = """
            using System;
            using System.Buffers;
            using System.Collections.Generic;
            using System.Collections.Immutable;
            using System.Formats.Asn1;
            using System.IO.Pipelines;
            using System.Linq;
            using System.Security.Cryptography;
            using System.Text;
            using System.Text.RegularExpressions;
            using System.Threading.Channels;
            using System.Threading.Tasks;
            using System.Xml.Linq;

            public static class Program
            {
                private static bool TestRegex()
                {
                    var rx = new Regex(@"(?<key>[a-z]+)=(?<val>\d+)", RegexOptions.IgnoreCase);
                    var matches = rx.Matches("Alpha=10; beta=25; GAMMA=99");
                    bool mOk = matches.Count == 3
                        && matches[0].Groups["key"].Value == "Alpha" && matches[0].Groups["val"].Value == "10"
                        && matches[2].Groups["key"].Value == "GAMMA" && matches[2].Groups["val"].Value == "99";
                    string replaced = rx.Replace("x=3, y=7", m => m.Groups["key"].Value.ToUpperInvariant() + ":" + (int.Parse(m.Groups["val"].Value) * 2).ToString());
                    string[] parts = Regex.Split("a12b345c", @"\d+");
                    return mOk && replaced == "X:6, Y:14" && parts.Length == 3 && parts[0] == "a" && parts[1] == "b" && parts[2] == "c";
                }

                private static bool TestXmlLinq()
                {
                    XNamespace ns = "https://illvm.dev/ns";
                    var doc = new XDocument(
                        new XElement(ns + "root",
                            new XAttribute("ver", "11"),
                            new XElement(ns + "item", new XAttribute("id", "1"), "alpha"),
                            new XElement(ns + "item", new XAttribute("id", "2"), "beta")));
                    string xml = doc.ToString();
                    var parsed = XDocument.Parse(xml);
                    var items = parsed.Root!.Elements(ns + "item").ToList();
                    return parsed.Root.Attribute("ver")?.Value == "11"
                        && items.Count == 2
                        && items[0].Value == "alpha"
                        && items[1].Attribute("id")?.Value == "2";
                }

                private static bool TestImmutable()
                {
                    var a1 = ImmutableArray.Create(1, 2, 3);
                    var a2 = a1.Add(4);
                    var l1 = ImmutableList<string>.Empty.Add("x").Add("y");
                    var l2 = l1.SetItem(0, "z");
                    var d1 = ImmutableDictionary<string, int>.Empty.Add("k1", 10);
                    var d2 = d1.SetItem("k1", 20).Add("k2", 30);
                    var s1 = ImmutableHashSet<int>.Empty.Add(5).Add(10);
                    var s2 = s1.Remove(5).Add(15);
                    return a1.Length == 3 && a2.Length == 4 && a2[3] == 4
                        && l1[0] == "x" && l2[0] == "z"
                        && d1["k1"] == 10 && d2["k1"] == 20 && d2["k2"] == 30
                        && s1.Contains(5) && !s2.Contains(5) && s2.Contains(15);
                }

                private static async Task<bool> TestChannelsAsync()
                {
                    var ch = Channel.CreateBounded<int>(new BoundedChannelOptions(4)
                    {
                        FullMode = BoundedChannelFullMode.Wait
                    });
                    var producer = Task.Run(async () =>
                    {
                        for (int i = 1; i <= 20; i++)
                            await ch.Writer.WriteAsync(i);
                        ch.Writer.Complete();
                    });
                    int sum = 0;
                    await foreach (int v in ch.Reader.ReadAllAsync())
                        sum += v;
                    await producer;
                    return sum == 210;
                }

                private static async Task<bool> TestPipelinesAsync()
                {
                    var pipe = new Pipe();
                    var writerTask = Task.Run(async () =>
                    {
                        for (int i = 0; i < 4; i++)
                        {
                            byte[] msg = Encoding.UTF8.GetBytes($"LINE_{i}\n");
                            var mem = pipe.Writer.GetMemory(msg.Length);
                            msg.CopyTo(mem);
                            pipe.Writer.Advance(msg.Length);
                            await pipe.Writer.FlushAsync();
                        }
                        await pipe.Writer.CompleteAsync();
                    });

                    var lines = new List<string>();
                    while (true)
                    {
                        ReadResult res = await pipe.Reader.ReadAsync();
                        ReadOnlySequence<byte> buf = res.Buffer;
                        while (true)
                        {
                            SequencePosition? nl = buf.PositionOf((byte)'\n');
                            if (nl == null) break;
                            var slice = buf.Slice(0, nl.Value);
                            lines.Add(Encoding.UTF8.GetString(slice.ToArray()));
                            buf = buf.Slice(buf.GetPosition(1, nl.Value));
                        }
                        pipe.Reader.AdvanceTo(buf.Start, buf.End);
                        if (res.IsCompleted) break;
                    }
                    await pipe.Reader.CompleteAsync();
                    await writerTask;
                    return lines.Count == 4 && lines[0] == "LINE_0" && lines[3] == "LINE_3";
                }

                private static bool TestAsn1AndCrypto()
                {
                    byte[] key = new byte[32];
                    byte[] nonce = new byte[12];
                    RandomNumberGenerator.Fill(key);
                    RandomNumberGenerator.Fill(nonce);
                    byte[] plain = Encoding.UTF8.GetBytes("ILLVM-Phase4-AesGcm-Asn1");
                    byte[] cipher = new byte[plain.Length];
                    byte[] tag = new byte[16];
                    using (var gcm = new AesGcm(key, 16))
                        gcm.Encrypt(nonce, plain, cipher, tag);

                    var w = new AsnWriter(AsnEncodingRules.DER);
                    using (w.PushSequence())
                    {
                        w.WriteOctetString(nonce);
                        w.WriteOctetString(cipher);
                        w.WriteOctetString(tag);
                    }
                    byte[] der = w.Encode();

                    var r = new AsnReader(der, AsnEncodingRules.DER);
                    var seq = r.ReadSequence();
                    byte[] n2 = seq.ReadOctetString();
                    byte[] c2 = seq.ReadOctetString();
                    byte[] t2 = seq.ReadOctetString();
                    seq.ThrowIfNotEmpty();

                    byte[] dec = new byte[c2.Length];
                    using (var gcm = new AesGcm(key, 16))
                        gcm.Decrypt(n2, c2, t2, dec);
                    return Encoding.UTF8.GetString(dec) == "ILLVM-Phase4-AesGcm-Asn1";
                }

                public static int Main()
                {
                    bool rx = TestRegex();
                    bool xml = TestXmlLinq();
                    bool imm = TestImmutable();
                    bool ch = TestChannelsAsync().GetAwaiter().GetResult();
                    bool pipe = TestPipelinesAsync().GetAwaiter().GetResult();
                    bool crypto = TestAsn1AndCrypto();
                    bool allOk = rx && xml && imm && ch && pipe && crypto;
                    Console.WriteLine($"RX={rx} XML={xml} IMM={imm} CH={ch} PIPE={pipe} CRYPTO={crypto}");
                    Console.WriteLine($"PHASE4_OK={allOk}");
                    return allOk ? 0 : 1;
                }
            }
            """;

        CompileAndRunArcTest("Phase4 DeepMultiNamespaceBclParity", "Phase4DeepBclTest", code, "PHASE4_OK=True");
    }

}
