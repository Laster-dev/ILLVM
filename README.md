# ILLVM

**ILLVM** 是一个将 C# / .NET IL 字节码静态编译为 LLVM IR，并进一步编译为独立原生 x64 可执行文件的 AOT 编译器与标准库实现。

核心设计目标：
- **零 GC（Zero GC）**：全量原子引用计数（ARC）+ 确定性 RAII（对象销毁自动调用 `IDisposable.Dispose()`）+ 跨过程逃逸分析（非逃逸对象自动栈分配 `alloca`）+ `WeakRef<T>` 破环机制。
- **零 CRT（Zero CRT）**：链接器启用 `/NODEFAULTLIB`，自定义原生入口 `illvm_entry`，不依赖任何 C 运行时（MSVCRT/UCRT），底层仅按需直接调用操作系统原生 API（Win32 `kernel32.dll`，以及按需链接/动态加载的 `ws2_32.dll`、`bcrypt.dll`、`winhttp.dll`、`iphlpapi.dll`、`crypt32.dll`、`secur32.dll`）。
- **零运行时反射（Zero Reflection）**：无运行时反射、无动态 IL 生成、无值类型装箱，编译期全量泛型单态化。
- **标准 C# / .NET 体验**：保持与官方 .NET 11 一致的命名空间与类型名，提供 MSBuild SDK（`sdk/ILLVM.targets`）与原生 PDB 调试支持，可直接接入 Visual Studio。

---

## 目录结构

```text
ILLVM/
├── src/
│   ├── ILLVM.Analyzers/     # Roslyn 编译期静态分析器（含 ILLVM010 ARC 循环引用检测）
│   ├── ILLVM.Compiler/      # IL -> LLVM IR 静态编译器（逃逸分析、ARC 织入、异常处理、单态化、ThinLTO 与增量缓存）
│   └── ILLVM.CoreLib/       # 零 GC、零 CRT 的 .NET 11 标准库（BCL）实现
├── runtime/                 # 极简原生运行时（ARC、异常槽、字符串/数组桥接、Win32 PAL，绝对零 CRT）
├── sdk/                     # MSBuild / Visual Studio 集成目标文件（ILLVM.targets）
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

# 运行静态分析器测试套件（当前 33 passed, 0 failed）
dotnet run --project tests\ILLVM.Analyzers.Tests\ILLVM.Analyzers.Tests.csproj -c Release

# 运行全量原生 AOT 端到端测试（当前 279 passed, 0 failed，全部 0 ARC 内存泄漏）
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

## 当前已完成能力（279/279 E2E + 33/33 静态分析测试通过，0 警告、0 泄漏）

### 1. 已通过 `ILLVM.ApiDiff --strict` 100.0% 对齐的核心类型（约 60 个）
- **基元与核心值类型**：`Boolean`、`Byte`、`SByte`、`Int16`、`UInt16`、`Int32`、`UInt32`、`Int64`、`UInt64`、`Single`、`Double`、`Decimal`、`Guid`（含 RFC 9562 v7）、`Random`、`DateTime`、`TimeSpan`、`ref struct Span<T>` / `ReadOnlySpan<T>`（零拷贝 `String -> ReadOnlySpan<char>` / `AsSpan` / `Slice` / `CastUp` / `stackalloc`，全量 ARC 引用与结构体成员安全）、`Array`、`String`、`Char`、`Math`、`MathF`、`Convert`、`Console`（完整对齐 .NET `WindowsConsoleStream` 的 `OutputEncoding`/`InputEncoding`、`WriteConsoleW`/`ReadConsoleW` 与重定向流代码页读写）
- **文本与编码**：`StringBuilder`、`Encoding`（UTF-8 / ASCII / UTF-16 LE & BE / Latin1 / UTF-32 及基于零 CRT Win32 `kernel32.dll` 的 OS `CodePageEncoding`，支持 GBK 936 / Big5 950 / Shift-JIS 932 / 1252 / GB18030 等全部 Windows 代码页）
- **集合与并发集合**：`List<T>`、`Dictionary<K,V>`、`HashSet<T>`、`Queue<T>`、`Stack<T>`、`LinkedList<T>`、`PriorityQueue<T,P>`、`ConcurrentQueue<T>`、`ConcurrentStack<T>`、`ConcurrentBag<T>`、`ConcurrentDictionary<K,V>`
- **文件系统、流与压缩**：`Path`、`File`、`Directory`、`FileInfo`、`DirectoryInfo`、`Stream`、`MemoryStream`、`FileStream`、`StreamReader`、`StreamWriter`、`BinaryReader`、`BinaryWriter`、`DeflateStream`、`GZipStream`、`ZLibStream`（纯 C# RFC 1951/1952/1950 编解码）
- **线程与诊断**：`Environment`、`OperatingSystem`、`Stopwatch`、`Lock`、`ManualResetEventSlim`、`SemaphoreSlim`、`CancellationToken`、`CancellationTokenSource`、`Interlocked`、`Volatile`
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
- **编译期 ARC 强引用循环静态分析（`ILLVM010`）**：基于 Tarjan 强连通分量（SCC）算法在 Roslyn 分析器（`ILLVM.Analyzers`）与 `illvm.exe` `ILValidator` 双端同步检测直接/互指/传递/集合/结构体/继承强引用环并输出 `Warning` 级修复提示，自动识别 `WeakReference<T>` / `WeakRef<T>` 破环。
- **ThinLTO 与内容寻址增量编译缓存**：Release 默认启用 `--lto=thin` + `lld-link` `/lldltocache` 且严格保持 Zero-CRT；基于 SHA-256 的 `BuildCache` 支持冷缓存运行时 C 文件并行编译与 IR `.obj` 复用（热缓存编译提速约 4.3x），并通过 CLI（`--lto`/`--cache-dir`/`--no-cache`）及 MSBuild 属性（`IllvmLto`/`IllvmNoCache`/`IllvmCacheDir`）全面可控。

---

## 未完成清单与后续路线图（Roadmap）

以下明确列出当前**尚未完成**的部分，区分“已有类的深度重载补齐”、“尚未实现的 BCL 子系统”、“编译器与跨平台增强”以及“永久架构红线”。

### 一、已实现但尚未逐成员 `--strict` 100% 收口的类型
以下类型已具备核心生产能力，但距离官方 .NET 11 的全部冷门重载、辅助属性及边界类型仍有缺口：
- [ ] `System.Linq.Enumerable`：补齐其余冷门重载与惰性 `IEnumerable<T>` 管道（`GroupBy`/`Join`/`GroupJoin`/`DistinctBy`/`MinBy`/`MaxBy`/`CountBy`/`AggregateBy`/`Index`/`Order`/`ToLookup` 已完成）
- [ ] `System.Net.Http.HttpClient` / `HttpHeaders`：补齐强类型响应头属性、CookieContainer 等（`HttpClientHandler`/`FormUrlEncodedContent`/`MultipartFormDataContent`/`Patch`/`GetStream` 已完成）
- [ ] `System.Uri`：补齐 `Components`/`GetComponents` 与冷门 RFC 3986 边界重载（IPv6 字面量、`UriBuilder`、`MakeRelativeUri` 已完成）
- [ ] `System.Net.Sockets.Socket` & `System.Net.Dns`：补齐全部同步 Socket 选项、多套接字 `Select`、.NET 11 新版 DNS 记录解析（`ResolveMx`/`ResolveTxt`/`ResolveSrv` 等；`Socket.Poll`/`Available`/`SelectMode`/`SocketError`/`SocketException` 已完成）
- [ ] `System.Diagnostics.Process` & `System.Threading.Thread`：补齐进程模块/线程列表与高级调度属性（`StandardInput`/`StandardOutput`/`StandardError` 重定向流、进程枚举 `GetProcesses`/`GetProcessById` 与内存/CPU 统计已完成）
- [ ] `System.IO.Compression.ZipArchive` / `ZipFile`：补齐文件权限位与 ZIP64 扩展字段（`ZipArchiveMode.Update` 原地增量更新与归档/条目 `Comment` 已完成）
- [x] `System.Security.Cryptography.Aes`：补齐 CFB/CTR 模式（`AesGcm`、`CryptoStream`、`ICryptoTransform`、`EncryptCfb`/`DecryptCfb`、`EncryptCtr`/`DecryptCtr` 已全部完成）

### 二、原版 .NET 11 中尚未实现的子系统与标准库
- [x] **TLS 流**：`System.Net.Security.SslStream`（客户端 Win32 Schannel `secur32.dll` 动态加载已完成；服务端 `AuthenticateAsServer` 留作后续扩展）
- [ ] **SIMD 硬件向量化**：`System.Runtime.Intrinsics`（SSE/AVX/NEON 映射至 LLVM 向量指令；`Vector2/3/4`、`Matrix3x2`/`Matrix4x4`、`Plane`、`Quaternion` 与 `TensorPrimitives` 已完成）
- [ ] **国际化进阶**：完整全球区域文化/时区数据表（`System.Globalization.CultureInfo`、`TextInfo`、`CompareInfo`、`System.Text.Rune`、`SearchValues<T>` 与 `System.Text.Encodings.Web` 已完成）
- [ ] **诊断进阶**：`StackTrace`（基于编译期符号表；`Debug`/`Trace`/`Activity`/`ActivitySource` 已完成）

### 三、编译器与跨平台运行时增强
- [ ] **跨平台 PAL**：目前仅实现了 Windows x64 PAL（`runtime/src/pal/win32/`），尚未实现 Linux (`x86_64` / `aarch64`) 与 macOS (`arm64`) 的原生系统调用 PAL（`syscall` / `POSIX` / `kqueue` / `epoll`）
- [ ] **编译器语言特性补齐**：
  - [ ] 捕获变量的闭包（Lambda Capture，需转为确定性 ARC 闭包类并做逃逸优化）
  - [ ] 泛型虚方法（Generic Virtual Methods）与协变/逆变接口分派增强

### 四、永久架构红线（按设计明确放弃，不计划支持）
以下原版 .NET 特性与 ILLVM“零 GC、零 CRT、零反射、零装箱”的核心设计冲突，已记录在 [docs/api_exclusions.json](docs/api_exclusions.json) 中：
- **运行时反射**：`System.Reflection`、`Type.GetMethod`/`GetProperty`、`Activator.CreateInstance`、`Object.GetType()` 动态元数据
- **动态代码生成**：`System.Reflection.Emit`、`Regex.CompileToAssembly`、`Expression.Compile()`
- **GC 与终结器**：`System.GC`、`WeakReference` GC 语义、析构终结器 `~T()`
- **值类型装箱与非泛型容器**：`object` 装箱重载、非泛型 `ArrayList` / `Hashtable` / `IEnumerable`（非泛型）
- **历史遗留序列化与旧版异步模式**：`BinaryFormatter` / `ISerializable`、`Begin*` / `End*`（APM）
- **当前同步运行时边界**：`async`/`await` + `Task`/`ValueTask` 异步状态机（当前全栈保持纯同步确定性模型；未来若引入将作为独立的可选 ARC 协程/线程池模块评估）

---

## License

MIT
