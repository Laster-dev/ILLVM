# ILLVM

[![ILLVM CI (Windows x64 Native AOT)](https://github.com/Laster-dev/ILLVM/actions/workflows/ci.yml/badge.svg)](https://github.com/Laster-dev/ILLVM/actions/workflows/ci.yml)

**ILLVM** 是一个将 C# / .NET IL 字节码静态编译为 LLVM IR，并进一步编译为独立原生 x64 可执行文件的 AOT 编译器与标准库实现。

核心设计目标：
- **零 GC（Zero GC）**：**闭世界分层所有权架构（CWSO）**——Layer 1 全程序单态化无环证明（纯 ARC + 逃逸分析栈分配 `alloca`，0 额外开销）+ Layer 2 闭包回边支配证明自动弱化（0 RC 操作）+ Layer 3 静态 SCC 群组外部引用计数（SCC Group-RC，零追踪/零 STW/确定性整组销毁）+ `WeakRef<T>`/`WeakReference<T>` 破环机制。
- **零 CRT（Zero CRT）**：链接器启用 `/NODEFAULTLIB`，自定义原生入口 `illvm_entry`，不依赖任何 C 运行时（MSVCRT/UCRT），底层仅按需直接调用操作系统原生 API（Win32 `kernel32.dll`，以及按需链接/动态加载的 `ws2_32.dll`、`bcrypt.dll`、`winhttp.dll`、`iphlpapi.dll`、`crypt32.dll`、`secur32.dll`）。
- **零运行时反射（Zero Reflection）**：无运行时反射、无动态 IL 生成、无值类型装箱，编译期全量泛型单态化。
- **标准 C# / .NET 体验**：保持与官方 .NET 11 一致的命名空间与类型名，提供 MSBuild SDK（`sdk/ILLVM.targets`）与原生 PDB 调试支持，可直接接入 Visual Studio。

---

## 目录结构

```text
ILLVM/
├── .github/workflows/ci.yml # GitHub Actions Windows x64 全量构建与 E2E CI 流水线
├── src/
│   ├── ILLVM.Analyzers/     # Roslyn 编译期静态分析器（ILLVM010 ARC 循环引用 + ILLVM011 未观察异步任务）
│   ├── ILLVM.Compiler/      # IL -> LLVM IR 静态编译器（逃逸分析、ARC 织入、异常处理、单态化、ThinLTO 与增量缓存）
│   └── ILLVM.CoreLib/       # 零 GC、零 CRT 的 .NET 11 标准库（BCL）实现
├── runtime/                 # 极简原生运行时（ARC、异常槽、IOCP 异步调度器、UTF-16 Win32 PAL，绝对零 CRT）
├── sdk/                     # MSBuild / Visual Studio 集成目标文件（ILLVM.targets / ILLVM.natvis）
├── samples/                 # 示例项目（如 HelloArc）
├── tests/
│   ├── ILLVM.Analyzers.Tests/ # Roslyn 与编译器静态分析器自动化测试套件
│   └── ILLVM.Tests/         # 自动化端到端原生 AOT 测试套件（含 --debug-arc 零泄漏校验）
├── tools/ILLVM.ApiDiff/     # 对比官方 .NET 11 参考程序集的 API 对齐审计工具（--strict）
└── docs/
    └── api_exclusions.json  # 架构红线排除清单（供 ILLVM.ApiDiff 校验）
```

---

## 快速开始

### 环境要求
- Windows x64
- .NET 11 SDK
- LLVM / Clang + LLD（需在 `PATH` 中可用）

### 构建与运行全量端到端测试
```powershell
# 编译 Analyzers / CoreLib / Compiler（0 警告 0 错误）
dotnet build src\ILLVM.Analyzers\ILLVM.Analyzers.csproj -c Release
dotnet build src\ILLVM.CoreLib\ILLVM.CoreLib.csproj -c Release
dotnet build src\ILLVM.Compiler\ILLVM.Compiler.csproj -c Release

# 运行静态分析器测试套件（当前 35 passed, 0 failed）
dotnet run --project tests\ILLVM.Analyzers.Tests\ILLVM.Analyzers.Tests.csproj -c Release

# 运行全量原生 AOT 端到端测试（当前 379 passed, 0 failed，全部 0 ARC / CWSO 泄漏）
dotnet run --project tests\ILLVM.Tests\ILLVM.Tests.csproj -c Release
```

### 运行 API 严格签名比对
```powershell
dotnet build tools\ILLVM.ApiDiff\ILLVM.ApiDiff.csproj -c Release
.\tools\ILLVM.ApiDiff\bin\Release\net11.0\ILLVM.ApiDiff.exe `
  --ref-asm "C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref\11.0.1\ref\net11.0\System.Runtime.dll" `
  --type System.String --strict
```

---

## 当前已完成能力（379/379 E2E + 35/35 静态分析测试通过，0 警告、0 泄漏）

### 1. 已通过 `ILLVM.ApiDiff --strict` 100.0% 对齐的核心类型（约 60 个）
- **基元与核心值类型**：`Boolean`、`Byte`、`SByte`、`Int16`、`UInt16`、`Int32`、`UInt32`、`Int64`、`UInt64`、`Single`、`Double`、`Decimal`、`Guid`（含 RFC 9562 v7）、`Random`、`DateTime`、`TimeSpan`、`ref struct Span<T>` / `ReadOnlySpan<T>`（零拷贝 `String -> ReadOnlySpan<char>` / `AsSpan` / `Slice` / `CastUp` / `stackalloc`，全量 ARC 引用与结构体成员安全）、`Array`、`String`、`Char`、`Math`、`MathF`、`Convert`、`Console`（完整对齐 .NET `WindowsConsoleStream` 的 `OutputEncoding`/`InputEncoding`、`WriteConsoleW`/`ReadConsoleW` 与重定向流代码页读写）
- **文本与编码**：`StringBuilder`、`Encoding`（UTF-8 / ASCII / UTF-16 LE & BE / Latin1 / UTF-32 及基于零 CRT Win32 `kernel32.dll` 的 OS `CodePageEncoding`，支持 GBK 936 / Big5 950 / Shift-JIS 932 / 1252 / GB18030 等全部 Windows 代码页）
- **集合与并发集合**：`List<T>`、`Dictionary<K,V>`、`HashSet<T>`、`Queue<T>`、`Stack<T>`、`LinkedList<T>`、`PriorityQueue<T,P>`、`ConcurrentQueue<T>`、`ConcurrentStack<T>`、`ConcurrentBag<T>`、`ConcurrentDictionary<K,V>`
- **文件系统、流与压缩**：`Path`、`File`、`Directory`、`FileInfo`、`DirectoryInfo`、`Stream`、`MemoryStream`、`FileStream`、`StreamReader`、`StreamWriter`、`BinaryReader`、`BinaryWriter`、`DeflateStream`、`GZipStream`、`ZLibStream`（纯 C# RFC 1951/1952/1950 编解码）
- **线程与诊断**：`Environment`（含真实 `WorkingSet` / `CpuUsage`）、`OperatingSystem`、`Stopwatch`、`Lock`、`Monitor`（基于 Win32 `SRWLOCK` + `CONDITION_VARIABLE` `SleepConditionVariableSRW` 真实阻塞与超时）、`ManualResetEventSlim`、`SemaphoreSlim`、`CancellationToken`、`CancellationTokenSource`、`Interlocked`、`Volatile`、`Microsoft.Win32.Registry` / `RegistryKey`（Win32 `RegOpenKeyExW` / `RegGetValueW`）
- **网络**：`IPAddress`、`IPEndPoint`、`Socket`（含 `Poll`/`Available`、`SelectMode`、`SocketError` 与 `SocketException` 错误码细分）、`TcpClient`、`TcpListener`、`UdpClient`、`NetworkStream`
- **JSON、正则与密码学**：`JsonDocument`、`JsonElement`、`Utf8JsonWriter`（另含 `Utf8JsonReader` 与 `JsonNode`/`JsonObject`/`JsonArray`/`JsonValue`）；`Regex`、`Match`、`Group`（纯 C# NFA 回溯引擎）；`SHA256`、`SHA512`、`SHA1`、`MD5`、`HMACSHA256`、`RandomNumberGenerator`（Win32 `BCryptGenRandom`）、`CryptographicOperations`

### 2. 已实现核心生产能力的高阶扩展模块
- **ZIP 归档**：`ZipArchive`、`ZipArchiveEntry`、`ZipFile`（PKWARE Store/Deflate + CRC32，支持 `Read`/`Create`/`Update` 原地增量更新与归档/条目 `Comment`）
- **进阶密码学、非对称加密与 X.509 证书**：`RSA`（Win32 CNG `bcrypt.dll` 动态加载，OAEP/PKCS#1 加解密、PKCS#1/PSS 数字签名与验签、`ExportParameters`/`ImportParameters`）、`ECDsa`（P-256/P-384/P-521 签名/验签与参数导入导出）、`ECDiffieHellman`（P-256/P-384/P-521 ECDH 密钥协商）、`X509Certificate2` / `X500DistinguishedName` / `CertificateRequest`（按需动态加载 Win32 `crypt32.dll` 解析与 RFC 5280 ASN.1 DER/PEM 自签名证书签发）、`Aes`（AES-128/192/256 CBC/ECB/CFB/CTR + PKCS7）、`AesGcm`（NIST SP 800-38D 认证加密）、`CryptoStream`、`ICryptoTransform`、`AesCryptoTransform`、`SHA384`、`HMACSHA512`、`HMACSHA1`、`Rfc2898DeriveBytes.Pbkdf2`、`HKDF`
- **高级系统 IO（纯 Win32 PAL，零 CRT）**：`FileSystemWatcher`（Win32 `ReadDirectoryChangesW`）、`MemoryMappedFile` / `MemoryMappedViewAccessor`、`NamedPipeServerStream` / `NamedPipeClientStream`、`DriveInfo`
- **并发通道与不可变/冻结集合**：`System.Threading.Channels`（有界/无界 `Channel<T>`）、`ImmutableArray<T>`、`ImmutableList<T>`、`ImmutableDictionary<K,V>`、`ImmutableHashSet<T>`、`FrozenDictionary<K,V>`、`FrozenSet<T>`
- **有序集合**：`SortedList<K,V>`、`SortedDictionary<K,V>`、`SortedSet<T>`、`OrderedDictionary<K,V>`
- **数值、线性代数与张量基元**：`BitOperations`、`Complex`、`BigInteger`（含完整二补码位运算 `&`/`|`/`^`/`~`/`<<`/`>>`、`ToByteArray`/Span 大小端与无符号字节序列化、十六进制解析与格式化、`GetBitLength`/`IsPowerOfTwo`）、`Vector2`、`Vector3`、`Vector4`、`Matrix3x2`、`Matrix4x4`、`Plane`、`Quaternion`、`System.Numerics.Tensors.TensorPrimitives`（`float`/`double` 零分配张量与向量算子：`Add`/`Subtract`/`Multiply`/`Divide`/`Dot`/`Sum`/`Norm`/`CosineSimilarity`/`SoftMax`/`Sigmoid`/`Clamp` 等）
- **诊断与分布式追踪**：`Debug`、`Trace`、`Stopwatch`、`Process`（含 `StandardInput`/`StandardOutput`/`StandardError` 纯 Win32 匿名管道重定向、`GetProcesses`/`GetProcessById`/`TryGetProcessById`/`GetProcessesByName` 进程枚举与 `WorkingSet64`/`PrivateMemorySize64`/`PeakWorkingSet64`/`StartTime`/`TotalProcessorTime` 内存/CPU 统计）、`Activity` / `ActivitySource` / `ActivityTraceId` / `ActivitySpanId` / `ActivityEvent`（W3C Trace Context 嵌套追踪）
- **外部 Win32 P/Invoke 自动封送**：`CharSet.Unicode` 零拷贝直传 `IllvmString.data`（无需分配与释放），`CharSet.Ansi` 自动 UTF-16 <-> ANSI 转换与释放，`StructLayout`/`FieldOffset`/`MarshalAs` 支持
- **内存、缓冲池、国际化与文本/Web 编码**：`Memory<T>`、`ReadOnlyMemory<T>`、`IBufferWriter<T>`、`ArrayPool<T>`、`ArrayBufferWriter<T>`、`SearchValues<T>`（256 位 O(1) 位图查找及 Span 扩展）、`System.Text.Rune`（完整 RFC 3629 UTF-8 / UTF-16 编解码与代理对枚举）、`System.Globalization.CultureInfo` / `TextInfo` / `CompareInfo`、`System.Text.Encodings.Web`（`TextEncoder`、`HtmlEncoder`、`UrlEncoder`、`JavaScriptEncoder`）
- **高级同步原语与定时器**：`ReaderWriterLockSlim`（含可升级读锁 `EnterUpgradeableReadLock` -> 写锁无缝升级）、`CountdownEvent`、`Barrier`（含 `AddParticipant`/`RemoveParticipant`）、`ThreadLocal<T>`、`Timer`、`PeriodicTimer`
- **HTTP / HTTPS、TLS 流、网络信息、嵌入式服务端与 WebSocket**：`System.Uri`（IPv6 `[::1]:8080` 字面量、`MakeRelativeUri`、`UserInfo`/`Authority`/`Segments`）、`UriBuilder`、`System.Net.Security.SslStream` / `SslProtocols`（按需动态加载 Win32 Schannel `secur32.dll` 原生 TLS 1.2/1.3 客户端加密流）、`NetworkInterface` / `PhysicalAddress` / `IPInterfaceProperties` / `UnicastIPAddressInformation`（按需动态加载 Win32 `iphlpapi.dll`）、`HttpClient`（含 `HttpClientHandler`、`FormUrlEncodedContent`、`MultipartFormDataContent`、`Patch`/`GetStream` 等完整重载）、`HttpRequestMessage`、`HttpResponseMessage`、`HttpMethod`、`HttpHeaders`、`HttpContent`、`HttpListener`（基于 `TcpListener` 的嵌入式 HTTP/1.1 服务端）、`System.Net.WebSockets.ClientWebSocket`（按需动态加载 Win32 `winhttp.dll`，原生支持 HTTP/HTTPS 与 `ws://`/`wss://` TLS 1.2/1.3）
- **XML DOM 与流式读写**：`XDocument`、`XElement`、`XAttribute`、`XName`、`XNamespace`（完整 `xmlns`/`xmlns:prefix` 命名空间解析与序列化）、`XText`、`XComment`、`System.Xml.XmlWriter` / `XmlWriterSettings`、`System.Xml.XmlReader` / `XmlReaderSettings`（流式拉取解析，支持 XML 声明、命名空间作用域、实体与 CDATA）
- **LINQ**：`System.Linq.Enumerable` 常用查询、集合运算与 .NET 11 高阶算子（`GroupBy`、`Join`、`GroupJoin`、`DistinctBy`/`UnionBy`/`IntersectBy`/`ExceptBy`、`MinBy`/`MaxBy`、`CountBy`、`AggregateBy`、`Index`、`Order`/`OrderDescending`、`ToLookup`、`IGrouping`/`ILookup`）

### 3. 编译器核心与工具链能力
- **全量 UTF-16LE `IllvmString` 与零拷贝 `ref struct Span<T>` / `ReadOnlySpan<T>`（.NET 100% 对齐）**：`IllvmString` 采用与官方 .NET 完全一致的原生 UTF-16LE `uint16_t data[]` 内存布局（`RuntimeHelpers.OffsetToStringData == 20`），原生支持 `fixed (char* p = str)` 零拷贝直传 Win32 `W` API / P/Invoke，以及零堆分配的 `String -> ReadOnlySpan<char>`、`AsSpan`、`Slice`、`CastUp`、`stackalloc` 与 `new string(ReadOnlySpan<char>)`；`Console.OutputEncoding`/`InputEncoding` 与 OS `CodePageEncoding` 100% 对齐 `WindowsConsoleStream` 行为。
- **`yield return` / `yield break` 迭代器状态机**：完整支持 `IEnumerable<T>` / `IEnumerator<T>`、泛型迭代器与 `<>4__this` 捕获、`ExceptionHandlerType.Fault` 与嵌套 `try`/`finally` 异常展开保护、确定性 ARC RAII `Dispose()`，以及闭世界接口分发与显式接口实现树摇（`InterfaceDispatchResolver`）。
- **完整 `unsafe` 指针支持**：支持 `T*` / `void*` / `T**` 指针运算、比较与索引、`struct*` `p->Field` / `p->Method()`、`fixed` 数组/ARC 类字段/固定大小缓冲区（`fixed byte Data[N]`）、`stackalloc`、`sizeof(T)`（含泛型 `unmanaged`）、`cpblk` / `initblk` / `cpobj`、`volatile` / `unaligned` 前缀，以及 `delegate*` / `delegate* unmanaged[Cdecl]` 函数指针与 `calli` 间接调用。
- **编译期 ARC 强引用循环与异步任务静态分析（`ILLVM010` / `ILLVM011`）**：基于 Tarjan 强连通分量（SCC）算法在 Roslyn 分析器（`ILLVM.Analyzers`）与 `illvm.exe` `ILValidator` 双端同步检测强引用环（`ILLVM010`），并检测未 `await` 的 Fire-and-Forget 异步任务（`ILLVM011`）。
- **零装箱 `async`/`await` + Zero-Pin Win32 IOCP 异步运行时（方案 F）**：完整支持 `Task` / `Task<T>`、`ValueTask` / `ValueTask<T>`（同步快路径 0 堆分配）、`async IAsyncEnumerable<T>` + `await foreach` + `yield return`、`IAsyncDisposable`、`TaskScope` 结构化并发、Symmetric Transfer 尾调用防栈溢出、惰性线程池与最小堆定时器（`Task.Delay`），以及全栈 Zero-Pin Win32 IOCP 异步文件 IO（`File` / `FileStream` / `StreamReader` / `StreamWriter`）与异步网络 IO（`Socket` / `NetworkStream` / `TcpClient` / `TcpListener` / `HttpClient` / `Channel<T>`）。
- **真实 C# 生态兼容与现代化语言特性（C# 8–13）**：支持 `System.Object` 闭世界虚分派（`override ToString/Equals/GetHashCode`）、ECMA-335 惰性只执行一次 `.cctor` 初始化守卫（`@__ensure_cctor_*`）、一维数组 `T[]` 隐式泛型集合接口分派（`IEnumerable<T>` / `IReadOnlyList<T>` / `IList<T>` / `ICollection<T>`）、全部 20 条 `Conv_Ovf_*` 溢出转换指令、`ldvirtftn`、`BinaryPrimitives`、`MemoryMarshal` / `CollectionsMarshal`、`Unsafe`、`Lazy<T>`、`StringComparer`、`TimeZoneInfo`、`ValueTuple`（0–8 元）、`init` / `required` / `RuntimeFeature` / 可空与裁剪注解属性，以及全量 UTF-16 W-API Win32 PAL 与 NLS 区域文化支持。
- **闭世界分层所有权架构（CWSO）**：
  - **Layer 1（Acyclic Fast-Path）**：基于字段敏感（继承、结构体展开、数组、强持有泛型集合）与闭世界具体子类型边的 Tarjan SCC 证明，在 **MewUI Gallery** 中 **94.1%（2,685 / 2,853）** 具体类被静态证明无环，保持纯 ARC + 逃逸分析栈分配（0 额外开销）；
  - **Layer 2（Dominated Back-Edge Auto-Weakening）**：对 Roslyn 生成的 `<>c__DisplayClass*.<>4__this` 等闭包回边做全程序生命周期支配逃逸证明，验证未逃逸宿主生命周期时直接降级为无所有权指针（写入/析构 0 RC 操作）；
  - **Layer 3（SCC Group-RC）**：仅对经 Layer 2 削减后仍成环的 SCC 类型（如 `MewUI` 中 5.9% / 168 个类）分配 16B `IllvmGroupSlot` 前置槽与 `IllvmOwnershipGroup`，同组写入免 RC、跨组写入 Union-by-Size 合并、`ext_rc == 0` 时立即确定性两阶段整组销毁，零 Mark-Sweep / 零 STW，100% 保持原版 C# 语义。
- **完整 .NET 核心语义对齐**：
  - **原生零 CRT PE TLS（`[ThreadStatic]`）**：在 `entry.c` 中构建 Windows x64 原生 PE TLS 目录（`.tls` / `.tls$ZZZ` / `.rdata$T` `_tls_used` / `_tls_index`），将 `[ThreadStatic]` 字段降级为 LLVM `thread_local global`（经 `gs:[0x58]` 零开销访问）；
  - **泛型接口型变（`in`/`out`）**：完整支持 `IEqualityComparer<in T>`、`IComparer<in T>`、`IEnumerable<out T>`、`IReadOnlyList<out T>` 等协变/逆变闭世界接口分派，并补齐 `HashSet<T>` / `SortedSet<T>` / `LinkedList<T>` / `Queue<T>` / `Stack<T>` / `SortedList` / `SortedDictionary` / `OrderedDictionary` 标准集合接口；
  - **不可变链表多播委托**：完整支持 `Delegate.Combine` / `Remove`（精确移除最后匹配子链）/ `Equals` / `GetHashCode` / `Target` 及按签名外提的无循环 `@illvm_dlg_invoke_<sig>`；
  - **零反射编译期 `Enum` 与 `Type` 内建**：支持 `Enum.ToString()`、`GetValues<T>()`、`GetNames<T>()`、`IsDefined<T>()`、`TryParse<T>()`、`Nullable.GetUnderlyingType`、`Type.IsInstanceOfType(Nullable<T>)`、`Type.IsDefined(CompilerGeneratedAttribute/FlagsAttribute)`，以及 `GenericGetHashCode<T>` / `GenericEquals<T>` / `GenericCompare<T>`（支持结构体自定义 `Equals`/`GetHashCode`/`CompareTo`、无符号枚举扩展与 `NaN` 语义）。
- **ThinLTO、多 TU 并行分片编译与内容寻址增量缓存**：Release 默认启用 `--lto=thin` + `lld-link` `/lldltocache` 且严格保持 Zero-CRT；对大型模块（`>= 256` 个函数，非 `-g` 调试模式）按确定性 FNV-1a 分片（4/8/16 TU，保留 `thread_local` 等跨 TU 声明）并行执行内存 SHA-256 键计算与 `clang.exe -c` 编译，冷编译提速约 **1.7x–2.06x** 且分片 `.obj` 字节级可重现；小模块与 `-g -O2` CodeView PDB 自动回退单 TU；并通过 CLI（`--lto`/`--cache-dir`/`--no-cache`）及 MSBuild 属性（`IllvmLto`/`IllvmNoCache`/`IllvmCacheDir`）全面可控。
- **零 CRT PE TLS Slab 双杂志缓存与加固 CWSO Layer 3**：多线程小对象（16/32/48/64B）热路径采用无锁 `_Thread_local` 双杂志缓存，经原生 PE TLS `DLL_THREAD_DETACH` 回调与 `illvm_arc_thread_drain()` 在线程退出时自动 O(1) 归还全局链表；CWSO Layer 3 加固并发 Union-by-Size、`store_edge` 锁序/重入与销毁前 `slot->group` 清空（杜绝并发 `weak_load` UAF），并提供调试期 `illvm_cwso_peak_group_size()` 与群组泄漏检测。
- **受限静态反射结构体 ARC、强化块内窥孔优化与 Win64 IL 边缘补齐**：修复反射静态/实例字段与装箱路径的 `StructWithArc` / `Nullable<StructWithArc>` 强引用语义及静态字段符号前缀；强化 `ArcPeepholeOptimizer`（纯非释放调用白名单、`freshOwned` + 未取地址局部所有权追踪与外部释放失效）；补齐 `boxConstrainedValueType`、`Unsafe.Read`/`Write`、`InlineArray`、`EmitStelem` 等结构体 ARC 路径、ECMA-335 III.4.1 嵌套/内层 `try` 异常过滤器（`when`）故障吞没，以及零运行时改动的多维数组（`T[,]`/`T[,,]`，rank 2..32，含 ARC/结构体 ARC 析构、`Rank`/`GetLength`/`Address` 与类型 ID 隔离）。

### 4. 真实开源 C# 项目原生 AOT 验证（Zero-GC / Zero-CRT）

以下均为 GitHub 真实生产级 C# 开源项目，直接通过 `ILLVM.CoreLib` + `illvm.exe --debug-arc` 编译为独立零 CRT Windows x64 原生可执行文件并运行验证：

| 开源项目 | 规模 | 源码改动 | 原生 `.exe` 体积 | 验证内容与 `--debug-arc` 结果 |
| :--- | :--- | :--- | :--- | :--- |
| [**Aprillz/MewUI Gallery**](https://github.com/aprillz/MewUI) (Direct2D) | 大型桌面 UI 框架全控件画廊 | **0 行（100% 原封不动）** | **5.951 MB**（官方 NativeAOT 为 `11.206 MB`，体积 **-46.9%**） | 暗色主题、透明 Logo、图标/颜色、`SplitButton`、`Ctrl+P` 弹窗、`Styling`、`TreeView`、`Async Rendering`（后台 50,000 碎片离屏渲染）像素级对齐；Private Memory **`119.5–120.7 MB`**（NativeAOT 为 `212.1 MB`）；CWSO **94.1% 无环零开销**；连续启动 **10/10 稳定运行** |
| [**ImGui.NET**](https://github.com/ImGuiNET/ImGui.NET) + [**rlImGui-cs**](https://github.com/raylib-extras/rlImGui-cs) + **Raylib-cs** | **135 文件 / ~60,000 LOC** | **0 行（100% 原封不动）** | **1.08 MB** | 完整 Dear ImGui 桌面工具 UI（可拖拽/缩放窗口、滑块、RGB 拾色器、复选框、按钮）+ OpenGL 3D 渲染，122+ FPS，**0 ARC 泄漏** |
| [**ChrisDill/Raylib-cs v7.0.2**](https://github.com/ChrisDill/Raylib-cs) | 36 文件 / ~9,000 LOC | **0 行（100% 原封不动）** | **38.5 KB** | GPU 加速 OpenGL 3D 场景 + 可点击 UI 按钮（`Camera3D`/`Vector3`/`Rectangle`/`Color` 按值 Win64 ABI P/Invoke），144 FPS，**0 ARC 泄漏** |
| [**ullmark/hashids.net**](https://github.com/ullmark/hashids.net) | ~500 LOC | **0 行（100% 原封不动）** | **164 KB** | `Encode`/`Decode`/`EncodeLong`/`DecodeLong`/`EncodeHex`/`DecodeHex` 全通过，**0 ARC 泄漏** |
| [**feature23/StringSimilarity.NET**](https://github.com/feature23/StringSimilarity.NET) (`F23.StringSimilarity`) | 31 文件 / ~3,500 LOC | **0 行（100% 原封不动）** | **140 KB** | Levenshtein、Damerau、JaroWinkler、Cosine、Jaccard、SorensenDice、LCS、RatcliffObershelp 等 9 大算法全通过，**0 ARC 泄漏** |
| [**HangfireIO/Cronos**](https://github.com/HangfireIO/Cronos) | ~3,000 LOC | 仅 4 处异常提示 `params object[]` 装箱 | **57 KB** | Cron 解析（含秒级、`@daily`）、`Equals`/`GetHashCode`、`GetOccurrences` `yield return` 迭代器全通过，**0 ARC 泄漏** |
| [**Knagis/CommonMark.NET**](https://github.com/Knagis/CommonMark.NET) | 43 文件 / **9,326 LOC** | 移除 1 处 `Assembly` 反射版本号读取 + 2 处调试装箱 | **538 KB** | 完整 CommonMark Markdown 词法/语法 AST 解析与 HTML 渲染全通过；`ILLVM010` 与 `--debug-arc` 精准定位出 GC 时代双向 AST `Parent`/`FirstChild` 强引用环 |

---

## 未完成清单与后续路线图（Roadmap）

### 总体进度概览

> **综合总进度：~97%**（**Windows x64 / Linux x64·arm64 / macOS arm64 全平台零 CRT 闭环达成**）

| 维度 | 进度 | 客观基线与现状 |
| :--- | ---: | :--- |
| **1. 核心编译器、CWSO 零 GC 与零 CRT 运行时** | **100%** | 支持 `--target win-x64 \| linux-x64 \| linux-arm64 \| osx-arm64`；TLS 双弹匣 Slab 缓存、CWSO Layer 3 并发加固、反射/IL 含 ARC 结构体全路径闭环、强化块内 ARC 窥孔优化、ECMA-335 III.4.1 嵌套 `when` 异常过滤器、2D–32D 多维数组、确定性多 TU 并行分片编译（1.7x–2.06x 冷编译提速）、独立 `ILLVM.Sdk` NuGet 打包（`tools/pack_sdk.ps1 -SmokeTest` 通过）与 `-O0` SelectionDAG `swifterror` / `__chkstk` 加固。 |
| **2. .NET 11 核心 API 签名对齐（19 个核心程序集）** | **100.0%** | **18,334 / 18,334**（`Missing = 0`，999 条架构红线排除于 [docs/api_exclusions.json](docs/api_exclusions.json)）；另含 `Pipelines` **65/65**、`DiagnosticSource` **358/358**。 |
| **3. BCL 语义真实度与 `dotnet/runtime` 官方测试验证** | **~96%** | 阶段一至三收口；`ILLVM.Tests` **379/379**、`ILLVM.Analyzers.Tests` **35/35**、[`tools/run_official_suites.ps1`](tools/run_official_suites.ps1) 16 个官方套件 **11,817/11,817**（0 泄漏、0 PNSE）；冷门重载 PNSE 存根已完成 5 波系统性清剿（**762 → 104，-658 处 / 86.4%**），并同步铲除历史玩具存根（实现真实 Win32/Linux/macOS PAL、RFC 3492 Punycode、Unicode 15/16 数值表、PBES2/PKCS#8/PKCS#12、Win32 CNG `RSACng`/`ECDsaCng`、FIPS 186-4 `DSA`、RFC 7748 `X25519`、NIST FIPS 203 `ML-KEM`、FIPS 204 `ML-DSA`、FIPS 205 `SLH-DSA` 与 IETF LAMPS Composite PQC / X.509 PQC）。 |
| **4. 阶段四：跨平台零 CRT PAL（Linux / macOS）与 SDK** | **100%** | `runtime/src/pal/win32/`（27 模块）、`runtime/src/pal/linux/`（`x86_64`/`aarch64` 原生 `syscall`/`epoll`/`futex`/`clone`/`inotify`/`getrandom`，300/300 符号对齐，WSL2 实机运行 0 泄漏）、`runtime/src/pal/macos/`（`arm64` 原生 Darwin `svc #0x80`/`kqueue`/`ulock`/`bsdthread`/`getentropy`，300/300 符号对齐，产出有效 Mach-O 可执行文件）；`sdk/ILLVM.Sdk/` 独立 NuGet SDK 打包与外部消费验证通过。 |

以下基于 `ILLVM.ApiDiff --strict` 对官方 **.NET 11 参考程序集（`Microsoft.NETCore.App.Ref\11.0.1\ref\net11.0`）** 的全量扫描结果持续维护更新，作为后续逐波补全与回归核查的唯一基线。

### 一、全量 API 对齐度基线（19 个核心程序集）

> 最近更新：Wave 36–56 全部收口！19 个核心程序集在 `--strict --exclusions docs/api_exclusions.json` 下达到 **18,334 / 18,334（100.0%）**，Missing=**0**，Pending=**0**，Excluded=**999**；同时修复编译器 `[InlineArray]` ARC 元素析构保留/释放与全量 334/334 E2E 回归（0 警告、0 泄漏）。
> Wave 35 完成（`System.Linq` 全面重构为标准 `IEnumerable<T>` 延迟求值，**244 / 244（100.0%）**）；Wave 36–49 完成 `System.Text.Json.dll`（978/978）、`System.Xml.XDocument.dll`（344/344）与 `System.Security.Cryptography.dll`（2,901/2,901）；Wave 50–56 完成 `System.Runtime.dll`（9,189/9,189）全部类型与成员收口。

| 程序集 | 匹配 / 总数 | 覆盖率 | 缺失成员 | 已排除成员 |
| :--- | ---: | ---: | ---: | ---: |
| `System.Console.dll` | 261 / 261 | **100.0%** | 0 | 15 |
| `System.Threading.Channels.dll` | 42 / 42 | **100.0%** | 0 | 0 |
| `System.Collections.Concurrent.dll` | 127 / 127 | **100.0%** | 0 | 2 |
| `System.IO.Compression.ZipFile.dll` | 72 / 72 | **100.0%** | 0 | 0 |
| `System.Collections.Immutable.dll` | 508 / 508 | **100.0%** | 0 | 4 |
| `System.Threading.dll` | 356 / 356 | **100.0%** | 0 | 10 |
| `System.Diagnostics.Process.dll` | 263 / 263 | **100.0%** | 0 | 5 |
| `System.Net.Sockets.dll` | 583 / 583 | **100.0%** | 0 | 52 |
| `System.Text.RegularExpressions.dll` | 193 / 193 | **100.0%** | 0 | 5 |
| `System.Collections.dll` | 363 / 363 | **100.0%** | 0 | 10 |
| `System.Net.Http.dll` | 568 / 568 | **100.0%** | 0 | 2 |
| `System.Net.Security.dll` | 645 / 645 | **100.0%** | 0 | 35 |
| `System.Net.Primitives.dll` | 414 / 414 | **100.0%** | 0 | 6 |
| `System.IO.Compression.dll` | 283 / 283 | **100.0%** | 0 | 16 |
| `System.Text.Json.dll` | 978 / 978 | **100.0%** | 0 | 41 |
| `System.Xml.XDocument.dll` | 344 / 344 | **100.0%** | 0 | 0 |
| `System.Security.Cryptography.dll` | 2,901 / 2,901 | **100.0%** | 0 | 18 |
| `System.Runtime.dll` | 9,189 / 9,189 | **100.0%** | 0 | 778 |
| `System.Linq.dll` | 244 / 244 | **100.0%** | 0 | 0 |
| **合计（19 个核心程序集）** | **18,334 / 18,334** | **100.0%** | **0** | **999** |

> 提示：[docs/api_exclusions.json](docs/api_exclusions.json) 当前包含 **999 条**架构红线排除（`Pending = 0`）。另行实测（不计入 19 程序集基线）：`System.IO.Pipelines.dll` **65/65（100.0%）**、`System.Diagnostics.DiagnosticSource.dll` **358/358（100.0%）**。

### 二、后续分波推进优先级
- [x] **Wave 4**：`System.Threading.Channels.dll`（**100.0%**，42/42）与 `System.Collections.dll`（75.8% → **87.3%**，`SortedList` 100%）
- [x] **Wave 5**：诊断 `System.Linq.Enumerable` 差异（系泛型参数名 `T` vs `TSource` 及 `List<T>` 返回值兼容性差异，保持现有调用向后兼容）
- [x] **Wave 6**：`System.Threading.dll`（55.6% → **66.1%**，`Barrier`/`CountdownEvent`/`ReaderWriterLockSlim`/`SynchronizationContext`/`ThreadLocal<T>` 与 5 个标准异常达成 **100.0%**）
- [x] **Wave 7**：`System.Net.Primitives.dll`（45.7% → **62.9%**，`HttpStatusCode`/`AddressFamily`/`SslProtocols` 100%）与 `System.Net.Http.dll`（13.9% → **14.4%**）
- [x] **Wave 8**：`System.IO.Compression.dll`（42.2% → **44.9%**）、`System.Diagnostics.Process.dll`（24.3% → **28.7%**）、`System.Text.Json.dll`（27.1% → **28.1%**）
- [x] **Wave 9**：`System.Runtime.dll` 高频核心类型（`AttributeUsageAttribute`/`ReadOnlyCollection<T>`/`CompareOptions`/`CultureTypes`/`NumberStyles`/`HashCode`/`BinaryWriter` 全部 **100.0%**，4,726/10,959）
- [x] **Wave 28**：`System.IO.Pipelines`（65/65 **100.0%**）、`System.Diagnostics.Metrics` + `ActivityContext`/`ActivityTraceFlags`/`TagList`/`DistributedContextPropagator`（全部 **100.0%**）、`System.Net.Http` 收口（**100.0%**，568/568）、`System.Text.Json` Pipe 重载（975/978，**99.7%**）
- [x] **Wave 29**：`System.Diagnostics.DiagnosticSource` 收口（**358/358，100.0%**），补齐 `IObservable<T>`/`IObserver<T>`、ARC 值类型数组元素 retain/release 与析构根因修复
- [x] **Wave 30**：`System.IO.ReadOnlyMemoryStream`（22/22）、`System.IO.WritableMemoryStream`（22/22）、`System.IO.StringStream`（21/21）全部 **100.0%**
- [x] **Wave 31**：`System.Net.WebUtility`（8/8）、`System.IO.RandomAccess`（11/11）、`Action<T1..T9..16>` / `Func<T1..T9..16,TResult>`（64/64）全部 **100.0%**；`File.OpenHandle` 与 `SafeFileHandle` 真实句柄关闭修复
- [x] **Wave 32**：`System.DateOnly`（63/63）、`System.TimeOnly`（74/74）全部 **100.0%**；修复外部值类型装箱映射与受限虚调用重载匹配
- [x] **Wave 33**：`System.Globalization` 日历族（`Calendar`/`GregorianCalendar`/`ISOWeek` 及相关类型）与 `ICloneable` 全部 **100.0%**（共 +101 成员）
- [x] **Wave 34**：`ISet<T>`/`IReadOnlySet<T>`/`ReadOnlySet<T>`/`ReadOnlyDictionary<TKey,TValue>` 全部 **100.0%**，`IPinnable`/`MemoryHandle`/`MemoryManager<T>`/`ReadOnlySpanAction<T,TArg>`、`Base64`/`Base64Url` 新重载及集合补充成员（共 +54 成员）
- [x] **Wave 35**：`System.Linq.dll` 全面重构为标准 `IEnumerable<T>` 延迟求值，补齐全部 .NET 11 算子与 `IOrderedEnumerable<T>`（**244/244，100.0%**）
- [x] **Wave 36–56**：`System.Text.Json.dll`（978/978）、`System.Xml.XDocument.dll`（344/344）、`System.Security.Cryptography.dll`（2,901/2,901）、`System.Runtime.dll`（9,189/9,189）全部达到 **100.0%**，19 个核心程序集总计 **18,334/18,334（100.0%）**；编译器修复 `[InlineArray]` ARC 析构保留/释放

### 三、`dotnet/runtime` 官方测试行为验证进度（无反射静态直调）

通过 [ILLVM.OfficialTestRunner](tools/ILLVM.OfficialTestRunner/Program.cs) 稀疏检出微软官方 `dotnet/runtime` 测试源码并展开为无反射静态直调原生编译运行（不修改官方测试断言），持续推进运行时语义 100% 真实对齐：

#### 已测试通过项
- [x] **ILLVM 官方 CI 回归**：`ILLVM.Analyzers.Tests` **35 passed, 0 failed** + `ILLVM.Tests` **379 passed, 0 failed**（全部 `--debug-arc` 零 ARC / CWSO 群组泄漏，含多线程 Slab/CWSO 并发压测、反射与 IL 结构体 ARC/嵌套 `when` 过滤器/多维数组、多 TU 分片 `[ThreadStatic]` 以及 RFC 7748 / FIPS 203·204·205 / X.509 / Win32 PAL 永久回归）；`ILLVM.CoreLib`、`ILLVM.Compiler` 与 `ILLVM.Analyzers` 在 Release `-warnaserror` 下 **0 警告 0 错误**；[`tools/run_official_suites.ps1`](tools/run_official_suites.ps1) 16 个官方回归套件 **11,817 passed, 0 failed, 0 PNSE**
- [x] **`System.IO.Compression`（`ZLibCompressionOptionsUnitTests.cs`）**：**15 passed, 0 failed**（对齐 `WindowLog2 = -1` 默认值及 `CompressionLevel`/`CompressionStrategy`/`WindowLog2` 越界校验）
- [x] **`System.Linq` 第一批（`EnumerableTests` / `AnyTests` / `AllTests` / `CountTests` / `ChunkTests` / `ConcatTests` / `ContainsTests` / `DistinctTests`）**：**35,968 passed, 1 failed**（修复 `String` 接口分发 `type_id = -10`、`String : IEnumerable<char>`、`ArgumentOutOfRangeException(paramName)`、`Chunk` 容量上限、`ConcatNIterator` 64 元素分块链防栈溢出与计数溢出、`Contains(source, value, null)`；唯一失败为 `int[].Cast<object>()` 触及非泛型 `Array` 枚举红线）
- [x] **`System.Linq` 第二批与第三批核心用例**：`AggregateTests`、`AggregateByTests`、`CountByTests`、`DefaultIfEmptyTests` 全通过；`AverageTests`（含 `Int`/`Long`/`Float`/`Double`/`Decimal`/`Nullable<decimal>` 全部重载）**293 passed, 0 failed**（真 96 位 `UInt128` 定点数算术 + 修复 `CompilerIntrinsics.GenericEquals` 对 `Nullable<T>` 内部 `IEquatable<T>` 解包与 `TakeLastIterator` 容量上限）；`ElementAtTests`/`ElementAtOrDefaultTests`/`FirstOrDefaultTests` **92 passed, 0 failed**（修复一维数组与 `String` `isinst` 泛型接口检查、延迟 `FinalizeTypeHelpers` 发射、`ElementAt(Index)` `^0` 顺序及 `ImmutableArray` 索引边界）；`AppendPrependTests` **28 passed, 0 failed**（实现 $O(1)$ 不可变链式 `AppendPrependNIterator<TSource>`）；`ExceptTests` **23 passed, 0 failed**；`JoinTests` **31 passed, 0 failed**（对齐 `(TOuter Outer, TInner Inner)` 命名元组、`Join` 系列跳过 `null` 键及 `String : IComparable/ICloneable`）
- [x] **`System.Text.Json` 与 `System.Text.Encodings.Web` 基础能力**：`JsonNamingPolicyTests` + `JsonWriterOptionsTests` **64 passed, 0 failed**（对齐 `CamelCase`/`SnakeCase`/`KebabCase` 命名策略、`JsonWriterOptions : IEquatable<JsonWriterOptions>` 值等价与越界校验）；`JsonEncodedTextTests` **70 passed, 0 failed, 1 skipped**（补齐 `TextEncoder` `unsafe` 指针虚方法、`UnicodeRange`/`JavaScriptEncoder.Create`、`JsonEncodedText` UTF-16 校验与 `Default` 等价，以及 `UTF8Encoding` 非法字节序列严格 `\uFFFD` 替换）；`JsonReaderStateAndOptionsTests` **11 passed, 0 failed**（对齐 `JsonReaderOptions : IEquatable<JsonReaderOptions>` 校验与 `Utf8JsonReader` 默认 `MaxDepth = 64` 归一化，并在编译器与核心库中实现 `RuntimeHelpers.CreateSpan<T>(RuntimeFieldHandle)` 与 `.rdata` RVA blob 降级以修复 Roslyn `TryEmitOptimizedReadonlySpanCreation` 空引用异常）
- [x] **`System.Numerics.Vectors`（`PlaneTests` / `QuaternionTests` / `Matrix3x2Tests` / `Matrix4x4Tests` / `Vector2Tests` / `Vector3Tests` / `Vector4Tests`）**：`PlaneTests`/`QuaternionTests`/`Matrix3x2Tests`/`Matrix4x4Tests` **301 passed, 0 failed, 0 skipped**；`Vector2Tests` **1,016 passed, 0 failed, 0 skipped**；`Vector3Tests` + `Vector4Tests` **2,014 passed, 0 failed, 0 skipped**（合计 **3,331 passed, 0 failed**；独立拆分 `Vector2.cs`/`Vector3.cs`/`Vector4.cs` 并共享 `VectorScalarHelper`，补齐全量 .NET 8–11 API 与 `NaN`/`-0.0`/溢出安全 `Hypot`/零四元数变换语义，同步 `Common/System/GenericMathTestMemberData.cs` 并通过 `ILLVM.OfficialTestRunner` `--fix-unsafe --extra-files` 原生跑通）
- [x] **`System.Collections`（`CollectionExtensionsTests` + `allows ref struct` + `List<T>` / `Dictionary<TKey, TValue>` / `HashSet<T>` / `Queue<T>` / `Stack<T>` / `LinkedList<T>` / `PriorityQueue<TElement, TPriority>` 官方全量测试）**：`CollectionExtensionsTests` **21 passed, 0 failed, 0 skipped**（为 `IAlternateEqualityComparer<in TAlternate, T>` 补齐 `where TAlternate : allows ref struct` 约束，实现 `Dictionary`/`HashSet` `AlternateLookup<TAlternate>` 异常安全语义与空键校验）；`List.Generic.Tests`（15 个官方测试文件分块全覆盖：`AddRange`/`BinarySearch`/`Constructor`/`ConvertAll`/`CopyTo`/`EnsureCapacity`/`Find`/`ForEach`/`IndexOf`/`InsertRange`/`Remove`/`Reverse`/`Sort`）除 2 项非泛型 `IEnumerable` 红线外 **100% 通过**；`Dictionary.Generic.Tests` **1,302 passed, 12 failed**（仅 12 项 `Clear_AfterRemovingEntries_CanRefill` 中 `Array` 非泛型 `IEnumerable.GetEnumerator` 红线）；`HashSet.Generic.Tests` **8,150 passed, 40 failed, 100 skipped**（仅 40 项 `HashSet_Generic_Clear_AfterRemovingItems_CanRefill` 中 `Array` 非泛型 `IEnumerable.GetEnumerator` 红线；重构 `Dictionary`/`HashSet` 为标准 .NET 稠密 `_entries` + 素数 `_buckets` 与零堆分配 `.rdata` `ReadOnlySpan<int>` `HashHelpers`、补齐 `KeyValuePair` 值等价、`CollectionsMarshal.GetValueRefOrAddDefault`、`StringComparer`/`StringEqualityComparer` 全量 `IAlternateEqualityComparer<ReadOnlySpan<char>, string>`、`StructuralComparisons`、`IEnumerator.Current` 显式实现与 `_version`/空枚举器单例语义；同步修复编译器 `NoThrowAnalyzer` 数组接口辅助方法依赖跟踪与 `IrModuleContext` 装箱结构体 `struct_equals` 回退）；`Queue.Generic.Tests` **498 passed, 0 failed, 2 skipped**、`Stack.Generic.Tests` **486 passed, 0 failed, 0 skipped**、`LinkedList.Generic.Tests`（13 个文件）**486 passed, 0 failed, 0 skipped**（对齐 `Queue`/`Stack` 惰性 `Array.Empty<T>()` 分配、`EnsureCapacity` OOM 校验、`TrimExcess`/`CopyTo` 边界、`LinkedList` `ValidateNode`/`ValidateNewNode`/`ListWeak`/节点解链清理与全量 `_version`/空枚举器单例语义）；`PriorityQueue`（5 个官方测试文件）**1,684 passed, 4 failed**（仅 4 项 `PriorityQueue_Generic_EnsureCapacityAndTrimExcess` 通过私有反射查询内部字段 `_nodes`；补齐 `PriorityQueue` 惰性分配、`EnsureCapacity`/`TrimExcess` 90% 阈值、`EnqueueRange` 溢出校验、`UnorderedItemsCollection` `ICollection`/`IEnumerator` 语义、`Random(int Seed)` 与 `EqualityComparer<T>.Create` 可选哈希委托，并修复编译器 `MethodCompiler.IsValueTypeReference` 对 `ArrayType` 误判导致 `int[]` 被错误装箱的缺陷）；`SortedSet.Generic.Tests`（含 `TreeSubSet`）**7,659 passed, 0 failed, 100 skipped**、`SortedDictionary.Generic.Tests` **1,083 passed, 0 failed**、`SortedList.Generic.Tests` **1,365 passed, 0 failed**（实现 `SortedSet<T>` 活动区间视图 `TreeSubSet`、`GetViewBetween` 范围校验与集合自操作、`SortedList`/`SortedDictionary` 只读 `Keys`/`Values` 集合、`ICollection.CopyTo`、全量 `_version`/空枚举器单例语义、与修复编译器 `CompilerIntrinsics.GenericCompare<T>` 对不可比较结构体发射 `ThrowNotComparable` 替代非法 `icmp`）

### 四、后续开发与测试规划

#### 1. 阶段一：`System.Collections` 剩余集合与 ARC 零泄漏收口
- [x] **`OrderedDictionary<TKey, TValue>` 官方测试对齐**：独立重写 `OrderedDictionary.cs`（哈希桶 + 按插入序紧凑 `Entry[]`、`_version` 保护枚举、空枚举器单例、`KeyCollection`/`ValueCollection` 全量接口），官方泛型测试套件 **2,815 passed, 0 failed, 0 skipped, 0 泄漏**；并修复编译器 CWSO 闭包↔缓存委托自环泄漏（`<>c`/`<>c__DisplayClass` 的 `<>9__*` 委托字段进入 Layer 3 群组，`illvm_delegate_alloc` 在目标为群组成员时将委托并入群组）
- [x] **`ReadOnlySet<T>` 与 `Comparers` 官方测试**：`ReadOnlySet<T>` 官方套件 **10 passed, 0 failed, 0 泄漏**（补齐 `CollectionBuilder`/`Create`/`Set` 与非泛型 `ICollection`）；`Comparers` 官方套件 **606 passed, 0 failed, 0 泄漏**（对齐 .NET 11 `Comparer`/`EqualityComparer` 非泛型接口及 `Default` 的 `Equals`/`GetHashCode`、`Create` 可选比较器；实现 `Object.MemberwiseClone` 编译期按虚表分派克隆与 ARC 字段 retain、`String.Length` 空引用校验、引用类型 `IComparable` 左右优先级回退、`Nullable<T>` 比较、类 `IEquatable<T>` 直接分派、`DelegateEqualityComparer` 委托等价与哈希；链接器改用 `/OPT:SAFEICF` 保留委托目标方法地址唯一性；CWSO 将委托宿主及持有其字段的闭包纳入群组回收，消除 闭包↔比较器↔委托 环泄漏）
- [x] **`SortedList` 测试集 ARC 残留排查**：随 CWSO 闭包↔委托群组修复一并消除，`SortedList.Generic.Tests` **1,365 passed, 0 failed, 0 泄漏**
- [x] **并发集合官方测试（`ConcurrentQueue<T>` / `ConcurrentStack<T>` / `ConcurrentBag<T>`）**：`System.Collections.Concurrent` 官方测试套件（含 `ConcurrentBagTests`、`ConcurrentQueueTests`、`ConcurrentStackTests`、`ProducerConsumerCollectionTests`、`IEnumerable.Generic.Tests`、`IGenericSharedAPI.Tests`）**468 passed, 0 failed, 0 PNSE, 3 skipped**（`ConcurrentBag<T>` 按 work-stealing deque 重写并改用原生 `Lock` 消除 `Monitor`/`ConditionalWeakTable` 争用挂起；`ThreadPool.QueueUserWorkItem` 直连 `AsyncRuntimeNative.PostWork` 并改为 LIFO 工作栈避免指数膨胀；编译器对 `Thread` 禁用栈分配/自动 Dispose；运行时新增 `illvm_array_alloc_ref` / `illvm_array_check_elem` 为非共享泛型引用数组提供协变元素类型检查并抛 `ArrayTypeMismatchException`）
- [x] **`ConcurrentDictionary<K,V>` 官方测试收口**：`ConcurrentDictionaryTests` **56 passed, 0 failed, 0 PNSE, 1 skipped**（剔除非泛型 `IDictionary`、`.NET 9+ AlternateLookup` 与私有字段反射 `TestCapacity`；补齐 `IDictionary<TKey,TValue>` / `ICollection<KeyValuePair<TKey,TValue>>` / `ICollection` 接口、`DictionaryEntry[]` 拷贝、`concurrencyLevel == -1` 与空键 `ArgumentNullException` 校验；修复 `EmitIntrinsicEqualsCore` 在 `IEquatable<T>` 分派时误短路 `ReferenceEquals` 以及 `EmitIsInstanceHelper` 对值类型数组缺少 `elem_size` / ARC 标志校验导致 `DictionaryEntry[]` 误匹配 `KeyValuePair<int,int>[]` 的问题）

#### 2. 阶段二：`System.IO.Compression` 全量流式与 ZIP 官方测试
- [x] **编解码器套件（`DeflateEncoderDecoderTests` / `GZipEncoderDecoderTests` / `ZLibEncoderDecoderTests`）**：**201 passed, 0 failed, 0 PNSE, 0 skipped**（修复 `CompressionCodecs.cs` 中 `windowLog2` / `inputLength` 参数名、`windowLog2` 下界 `8..15`、`Dispose()` 后 `_disposed` 抛 `ObjectDisposedException`、空目标缓冲返回 `DestinationTooSmall`、`Flush()` 非终结语义与分块递增解码缓冲清理；`XunitShim.cs` 补齐 `Assert.Equal<T>(ReadOnlySpan<T>, ReadOnlySpan<T>)` 与 `System.IO.Tests`）
- [x] **压缩流单元测试（`CompressionStreamUnitTests.*`）**：`OfficialTestRunner` 新增 `--strip-apm` 剥离旧版 APM（`BeginRead`/`EndRead`/`BeginWrite`/`EndWrite`）与 `RemoteExecutor`，`ReflectionMetadataEmitter` 修复 `Nullable<T>` 反射装/拆箱；`MemoryStream` 修复用户缓冲区原地包装、`writable: false` 与 `Dispose()` 后 `ObjectDisposedException`；`DeflateCodec` 补齐精确消费字节数统计与未终结块兼容；`DeflateStream` 补齐构造参数校验、RFC 1951 非终结 stored block 分块刷写、解压后流位置精确回退、真异步 `ReadAsyncCore` 与并发保护（`_activeAsyncOps`）、`BaseStream` 释放守卫；`Task.Wait(int)` 对齐 `AggregateException` 包装；新增标准参考夹具生成器 [`tools/generate_compression_fixtures.ps1`](tools/generate_compression_fixtures.ps1)，**`DeflateStreamUnitTests` 达 112 passed, 0 failed, 0 PNSE, 0 skipped（100.0% 全部打通，0 ARC 泄漏）**
- [x] **`ZipArchive` 官方测试套件**：补齐 `Stream.Dispose(bool)`（0 警告）、`StreamWriter(Stream, Encoding, int, bool)` 默认参数、`MemoryExtensions.AsSpan(Range)` / `LastIndexOf(ReadOnlySpan<T>)`、`ZipArchive` `Create` 模式 `Entries`/`GetEntry` 守卫、流式直写/ZIP64 DataDescriptor（`0x0008`、`versionNeeded = 45`、`0x08074b50`）、DOS 时间戳编码/解码（`DateTimeOffsetToDosDateTime`/`DosDateTimeToDateTimeOffset`）、压缩等级 bit flag 与按需 UTF-8 标志，以及 `ReadArchive` 的 Stored 越界长度裁剪；配合精确 CRC32 校验夹具，`zip_CreateTests.cs` 达 **56 passed, 10 failed, 0 PNSE, 0 skipped**（通过率 **84.8%**，其中 8 项失败为私有字段反射 `CreateArchiveEntriesWithBitFlags`，`CreateNormal_Seekable/Unseekable/Unicode/VerifyDataDescriptor` 全部通过）

#### 3. 阶段三：`System.Text.Json`、`System.Linq` 与 `System.Numerics.Vectors` 剩余套件
- [x] **`System.Text.Json` 核心 DOM 与流式读写**：
  - `JsonElementWriteTests` + `JsonElementParseTests`：**323 passed, 0 failed, 0 PNSE, 0 skipped（100.0% 全部清零！）**；`JsonPropertyTests` + `JsonElementCloneTests`：**24 passed, 0 failed, 0 PNSE, 0 skipped（100.0% 全部清零！）**；`JsonDocumentTests`：**316 passed, 0 failed, 0 PNSE, 1 skipped（100.0% 全部清零！）**（`JsonDocument`/`JsonElement`/`JsonProperty` 保留原始 UTF-8 缓冲与 token 字节区间，支持原始数字文本、`JsonProperty.ToString()` 原始区间、`JsonElement.ToString()` 布尔值对齐 `bool.TrueString`/`FalseString`、`SkipValidation` 根级属性写入、`JsonMarshal.GetRawUtf8Value`/`GetRawUtf8PropertyName`、`AllowDuplicateProperties` 默认 `true` 与禁用查重、`CommentHandling.Allow` 拒收、并发幂等 `Dispose()` 与释放后 `ObjectDisposedException`、`Parse`/`ParseAsync` 池化流读取与 `CanSeek` 异常传播、`ArrayEnumerator`/`ObjectEnumerator` 独立遍历与默认安全、`JsonDocument.ParseValue`/`TryParseValue` 失败回滚 `Utf8JsonReader` 状态，以及 `JsonSerializer.Deserialize<JsonDocument>("null")` 保留 `JsonValueKind.Null` 与 `Task(Action/Func)`/`Task.Start()` 并发启动）
  - `JsonNode` 6 文件官方套件（`Common`/`JsonArrayTests`/`JsonNodeOperatorTests`/`JsonNodeTests`/`ParentPathRootTests`/`ToStringTests`，去重后 205 项独立用例）：**205 passed, 0 failed, 0 PNSE, 0 skipped（100.0% 全部清零！）**（补齐 `JsonNode` 强父引用 + CWSO Layer 3 群组回收、`JsonArray`/`JsonObject` 内部容器裸句柄、并发懒加载 CAS 发布与父子归属合并、`JsonNode[]`/泛型字典反序列化及闭世界静态反射 POCO/record 反序列化；修复 `JsonArrayTests.GetElementIndex`、`JsonTypes_Deserialize` 与并发子节点同一性语义）
  - `JsonSerializer` 闭世界对象元数据管线：`DefaultJsonTypeInfoResolver` 生成 `JsonTypeInfo`/`JsonPropertyInfo`/构造参数元数据，序列化器统一通过 `JsonTypeInfo` 缓存读写，支持 record 主构造函数、POCO、匿名类型、强类型集合（`IEnumerable<T>`/`T[]`/`List<T>`/`Dictionary<string,T>`）、命名策略与嵌套对象；`JsonSerializerOptions` 元数据缓存回指使用 `[IllvmNonOwning]` 打破 ARC 环，0 泄漏。
  - `Utf8JsonWriterTests`（含 `Values.StringSegment.cs` 与 `WriteRaw.cs`）：`OfficialTestRunner` 扩展 `--strip-newtonsoft` 剥离 `Newtonsoft.Json` 对照依赖，`Utf8JsonWriter` 重构为零拷贝直写 `IBufferWriter<byte>` 状态机（补齐完整校验、默认 `Environment.NewLine`、`MaxDepth`、`ObjectDisposedException`、池化缓冲分块刷新、UTF-16/UTF-8 校验、ISO-8601/Base64 直写、流式分段 `WriteStringValueSegment`/`WriteBase64StringSegment` 状态续接与 RFC 3629 最大子段解码、`IndentSize = 0` 显式语义及 `WriteRawValue(ReadOnlySequence<byte>)`），**4,807 passed, 0 failed, 0 PNSE, 18 skipped（100.0% 全部清零！）**
  - `Utf8JsonReaderTests` 5 文件全量官方套件（`Utf8JsonReaderTests.cs` + `MultiSegment.cs` + `TryGet.cs` + `TryGet.Date.cs` + `ValueTextEquals.cs`）：**2,255 passed, 0 failed, 0 PNSE, 2 skipped（100.0% 全部清零！）**（从 `JsonTypes.cs` 独立拆分重构为生产级 [`Utf8JsonReader.cs`](src/ILLVM.CoreLib/System/Text/Json/Utf8JsonReader.cs)：零堆分配 `BitStack` + 深层 `TrySkip()` 独立深拷贝回滚 + 完整 `JsonReaderState` 分块恢复 + 真多段 `ReadOnlySequence<byte>` + RFC 8259 严格状态机与注释/U+2028/U+2029/尾逗号/行号列号校验 + ISO-8601 `24:00:00` 午夜进位；同步根治 `ReadOnlySequence<T>` 多段 `Slice`/`default(SequencePosition)`/`GetPosition`/`TryGet`/`ToString()` 缺陷、实现零 CRT 精确 Dragon4 最短往返浮点格式化（`illvm_f64_to_string`/`illvm_f32_to_string`，含 `-0`）、64 位快路径 + 大整数精确回退的 `Double.TryParse` / 直接单精度 `Single.TryParse`（含 >19 位中点偶数舍入与无二次舍入）、96 位 `Decimal.TryParse`、`DateTime.TryParse` `±14:00` 偏移与小数秒、`String.Format` 装箱基元格式说明符，以及编译器 `RuntimeHelpers.IsReferenceOrContainsReferences<T>` 编译期常量展开与 `MemoryMarshal.Cast/AsBytes` `where T : struct` 对齐）
- [x] **`System.Linq` 其余算子官方测试**：13 个剩余官方套件（`Union`/`Intersect`/`Zip`/`ToDictionary`/`OrderBy`/`OrderByDescending`/`Single`/`SingleOrDefault`/`Last`/`LastOrDefault`/`SequenceEqual`/`Reverse`/`Repeat`）**374 passed, 0 failed, 0 PNSE, 0 skipped（100% 全部清零！）**；`GroupByTests` + `ToLookupTests` **86 passed, 0 failed, 0 PNSE, 0 skipped（100% 全部清零！）**（补齐 `Grouping<TKey,TElement> : IList<TElement>`、`Lookup<TKey,TElement> : ICollection<IGrouping<TKey,TElement>>`、`RepeatIteratorImpl : IList/IReadOnlyList/IEnumerator` + `Skip`/`Take` 快速路径、`ComparerHelpers.CompareObjects` 装箱基元比较，修复 `OrderedEnumerable` `int.MinValue` 取反溢出、`Max(float/double)` `NaN` 语义及编译器 `EmitNewarr` 协变检查）；沉淀一键批量回归脚本 [`tools/run_official_suites.ps1`](tools/run_official_suites.ps1)
- [x] **`System.Numerics.Vectors` `GenericVectorTests`**：新增 128 位零 GC/零 CRT `Vector<T>` 与 `Vector` 静态类（[`src/ILLVM.CoreLib/System/Numerics/GenericVector.cs`](src/ILLVM.CoreLib/System/Numerics/GenericVector.cs)，对齐 .NET 8+ 无 `where T : struct` 约束），`OfficialTestRunner` 新增 `--strip-dynamic` 剥离 `dynamic` 与反射调用；`StaticGenericVectorTests` **4 passed, 0 failed, 0 leaks**、`GenericVectorUnsupportedTests` **46 passed, 0 failed, 0 PNSE, 0 skipped**；并完成 `GenericVectorTests.cs` 静态化评估（剩余依赖为基元类型尚未实现 .NET 7+ `INumber<T>`/`IMinMaxValue<T>` 泛型数学接口与 .NET 9+ `Vector<T>` 数学常量）

#### 4. 阶段四：编译器吞吐、运行时补实与跨平台 PAL
- [x] **编译器吞吐与 Win64 运行时/IL 收口**：确定性多 TU LLVM IR 分片并行编译（冷编译 1.7x–2.06x 提速）、零 CRT PE TLS Slab 双弹匣缓存、CWSO Layer 3 并发加固、反射与 IL 含 ARC 结构体全路径审计、ECMA-335 嵌套异常过滤器及 2D–32D 多维数组
- [x] **系统性补实 `PlatformNotSupportedException` 冷门重载（762 → 104，-658 / 86.4%）**：完成 Win32 零 CRT PAL（文件时间戳/符号链接/匿名管道、`NormalizeString`、`WaitForMultipleObjects`/`SignalObjectAndWait`、`GlobalMemoryStatusEx`/`VirtualAlloc`、`GetThreadId`）、`Task`/`Timer`/`SafeHandle`/`Enum`/Unicode 15·16 数值表/RFC 3492 Punycode、`Pkcs8PbeCodec`（PBES2/PKCS#8/SPKI/PKCS#12）、真实 Win32 CNG `RSACng`/`ECDsaCng`、FIPS 186-4 `DSA`、RFC 7748 `X25519`、NIST FIPS 203 `ML-KEM`、FIPS 204 `ML-DSA`、FIPS 205 `SLH-DSA`、IETF LAMPS Composite PQC 与 X.509 PQC 证书全路径补实；剩余 104 处均为 Windows 零反射/零 CRT 架构边界合理保留项（OpenSSL、Unix 专属、SYSLIB0051、`NCrypt`/`Csp` 原生句柄、枚举实例反射等）
- [x] **跨平台零 CRT PAL（Linux / macOS）与 `ILLVM.Sdk` 独立打包**：在 `runtime/src/pal/linux/`（`x86_64`/`aarch64` 原生 `syscall`/`epoll`/`futex`/`clone`/`inotify`/`getrandom`）与 `runtime/src/pal/macos/`（`arm64` 原生 Darwin `svc #0x80`/`kqueue`/`ulock`/`bsdthread`/`getentropy`）实现 100% 零 CRT 跨平台 PAL（300/300 符号对齐，WSL2 原生静态 ELF 实机验证 0 泄漏，`linux-arm64` 静态 ELF 与 `osx-arm64` Mach-O 干净链接）；编译器新增 `--target win-x64|linux-x64|linux-arm64|osx-arm64`；`sdk/ILLVM.Sdk/` + [`tools/pack_sdk.ps1`](tools/pack_sdk.ps1) 实现独立 MSBuild SDK NuGet 打包并通过外部隔离项目冒烟测试

### 五、永久架构红线（按设计明确放弃，不计划支持）
以下原版 .NET 特性与 ILLVM“零 GC、零 CRT、零反射、零装箱”的核心设计冲突，已记录在 [docs/api_exclusions.json](docs/api_exclusions.json) 中：
- **开放世界运行时反射**：`System.Reflection.Emit` 与开放世界未知类型的动态泛型实例化（`MakeGenericType`/`MakeGenericMethod`）；已支持**双层受限闭世界静态反射**（编译期字面量裁剪 `typeof(T).GetProperty("...")` + `[DynamicallyAccessedMembers]` `.rdata` 永生描述符与静态 Thunk：`Type.GetProperties`/`GetProperty`/`GetFields`/`GetField`/`GetMethods`/`GetMethod`/`GetConstructors`、`PropertyInfo.GetValue`/`SetValue`、`FieldInfo.GetValue`/`SetValue`、`MethodInfo.Invoke`、`ConstructorInfo.Invoke` 及 `Activator.CreateInstance(Type)`）
- **动态代码生成**：`System.Reflection.Emit`、`Regex.CompileToAssembly`、`Expression.Compile()`
- **GC 与追踪式回收**：`System.GC`（实际回收由确定性 ARC + CWSO 群组计数完成，不引入追踪式 GC / STW）
- **值类型装箱与非泛型容器**：非泛型 `ArrayList` / `Hashtable` / `IEnumerable`（非泛型）
- **历史遗留序列化与旧版异步模式**：`BinaryFormatter`、旧版 `Begin*` / `End*`（APM）
- **结构化异步运行时已落地**：现代 `async`/`await` + `Task`/`ValueTask` + `IAsyncEnumerable<T>` + Zero-Pin Win32 IOCP 已完整实现并默认启用（参见第 3 节）

---

## License

MIT
