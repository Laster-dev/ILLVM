# ILLVM 任务交接文档（AI 接力指南）

> **交接时间**：2026-12-23  
> **仓库路径**：`D:\ILLVM`（分支 `main`，远端 `https://github.com/Laster-dev/ILLVM.git`）  
> **当前最新提交**：`c5dd8d9`（Wave 34 完成并已推送至 `origin/main`）  
> **本轮补充（未提交）**：统一 `Base64Url` 新旧解码入口对填充与空白的处理并修复先写后检细节；完成 **Wave 35**：将 `System.Linq` 全面重构为标准 `IEnumerable<T>` 延迟求值（拆分为 `GroupingAndLookup.cs` / `OrderedEnumerable.cs` / `Enumerable*.cs`），补齐 `IOrderedEnumerable<T>`、`Sequence`/`InfiniteSequence`、`LeftJoin`/`RightJoin`/`FullJoin`、`AggregateBy`/`CountBy`、`Order`/`OrderDescending`/`ThenBy` 等全部缺失算子，`System.Linq.dll` 达到 **244/244（100.0%）**；完整回归 **334/334** 通过；ApiDiff 实测 19 程序集 **13,830 / 20,118（68.7%）**，Missing=**6,288**，Excluded=**475**（Pending=**3**）。
> **Wave 25–34（已合入 `origin/main`，当前仅本轮 `Base64Url` 补充及文档清理未提交）**：Wave 25 完成 `System.Net.Http` / `System.Net.Primitives` / `System.Net.Security`；Wave 26 完成 `System.IO.Compression` 及 Collections/Immutable/Threading/Process/Regex/Sockets/Json；Wave 27 补齐 Runtime 的 Tuple 系列/TupleExtensions/Ascii/BufferedStream 等；Wave 28 实现 `System.IO.Pipelines` 全部 65 个成员、`System.Diagnostics.Metrics` 全部类型、`ActivityContext`/`ActivityTraceFlags`/`TagList`/`DistributedContextPropagator`，`System.Net.Http` 的 `MeterFactory`/`ActivityHeadersPropagator` 接入真实行为，`System.Text.Json` 补齐 16 个 Pipe 重载；Wave 29 完成 `System.Diagnostics.DiagnosticSource` 全部 358 个成员及 `IObservable<T>`/`IObserver<T>`；Wave 30 完成 `ReadOnlyMemoryStream`/`WritableMemoryStream`/`StringStream`（共 65 成员）；Wave 31 完成 `WebUtility`、`RandomAccess` 位置读写 PAL 与高元 `Action`/`Func` 委托（共 84 成员）及真实句柄修复；Wave 32 完成 `DateOnly`/`TimeOnly` 全部 106 个缺失成员并修复外部值类型装箱映射与受限虚调用重载匹配；Wave 34 完成 `ISet<T>`/`IReadOnlySet<T>` 接口、`ReadOnlySet<T>.Empty`/`ReadOnlyDictionary<TKey,TValue>.Empty`、`KeyNotFoundException(string, Exception)`、`Comparer.GetObjectData`、`IPinnable`/`MemoryHandle`/`MemoryManager<T>`/`ReadOnlySpanAction<T,TArg>` 与 `Base64`/`Base64Url` 新重载共 +54 成员；Wave 33 完成 `System.Globalization` 日历族（`Calendar`/`GregorianCalendar`/`ISOWeek`/枚举/`DaylightTime`/`GlobalizationExtensions`）与 `ICloneable` 共 +101 成员，均 100.0%。实测 19 程序集 **13,608 / 20,118（67.6%）**，Missing=**6,510**，Excluded=**475**（Pending=**3**）；`-warnaserror` 0 warnings / 0 errors

---

## 一、当前进度总览

- **编译状态**：`dotnet build D:\ILLVM\src\ILLVM.CoreLib\ILLVM.CoreLib.csproj -c Release -warnaserror` — **0 warnings, 0 errors**
- **19 个核心程序集总对齐度**：**13,830 / 20,118（68.7%）**，Missing = `6,288`，Excluded = `475`，Pending = `3`（累计较初始基线 `6,910` 新增 **+6,920** 个真实签名对齐成员）

| 状态分段 | 程序集 |
| :--- | :--- |
| **100.0% 已收口** | `System.Console.dll` (261/261)、`System.Threading.Channels.dll` (42/42)、`System.Collections.Concurrent.dll` (127/127)、`System.IO.Compression.ZipFile.dll` (72/72)、`System.Collections.Immutable.dll` (508/508)、`System.Threading.dll` (356/356)、`System.Diagnostics.Process.dll` (263/263)、`System.Net.Sockets.dll` (583/583)、`System.Text.RegularExpressions.dll` (193/193)、`System.Collections.dll` (363/363)、`System.Net.Http.dll` (568/568)、`System.Net.Security.dll` (645/645)、`System.Net.Primitives.dll` (414/414)、`System.IO.Compression.dll` (283/283)、`System.Linq.dll` (244/244) |
| **90%–99.9%** | `System.Text.Json.dll` (99.7%, 975/978, Missing=3)、`System.Xml.XDocument.dll` (97.7%, 336/344, Missing=8) |
| **重点攻坚区** | `System.Security.Cryptography.dll` (64.6%, 1,885/2,919, Missing=1,034)、`System.Runtime.dll` (52.1%, 5,712/10,955, Missing=5,243) |

---

## 二、必须严格遵守的红线与注意事项

### 1. 工作区脏文件（绝对不要修改或提交）
- `samples/HelloArc/HelloArc.csproj`
- `samples/HelloArc/Program.cs`
这两个文件是用户既有的本地未提交改动，**每次 `git add` 必须显式指定 `README.md` 和 `src/ILLVM.CoreLib/...`，严禁 `git add -A` 或提交上述两个文件**。

### 2. 项目铁律与架构红线
> **核心铁律（必须严格遵守）**：  
> **除下方明确列出的架构红线外，其余所有 API 的类型签名、协议格式、算法标准、枚举数值及运行时行为，必须 100% 完全对标原版 .NET 11 官方！严禁为了凑编译或刷覆盖率而编写临时方案（workaround）、空壳属性、伪实现（fake/stub）、自定义非标准协议帧或与 .NET 11 行为不一致的替代品；必须按真实的 .NET 11 规范与底层系统/算法标准来。**

详见 [docs/api_exclusions.json](D:\ILLVM\docs\api_exclusions.json) 与 [README.md](D:\ILLVM\README.md)：
- **零 GC**：ARC + CWSO 模型，不实现 `System.GC` 追踪式回收语义。
- **零 CRT**：不依赖 C 运行时库。
- **零运行时反射 / 动态代码生成**：不实现 `System.Reflection`、`System.Reflection.Emit`、`Expression.Compile()`。
- **零值类型装箱 / 非泛型容器**：不实现非泛型 `ArrayList`、`Hashtable`、`IDictionary` 等。
- **零遗留模式**：不实现旧版 APM（`Begin*`/`End*`，如 `Socket.BeginAccept` 等 34 个）和 `BinaryFormatter`。
- 编译器必须始终保持 **`-warnaserror` 下 0 warnings, 0 errors**。

### 3. `ILLVM.CoreLib`（`<NoStdLib>true</NoStdLib>`）特有的编译避坑点
在 Wave 15–24 中已踩过并确认的 Roslyn / CoreLib 差异，编写或审核代码时务必注意：
1. **禁止在属性/静态字段中使用 `ReadOnlySpan<T> Prop => [ ... ];` 集合表达式**：
   Roslyn 在 `<NoStdLib>true</NoStdLib>` 下触发 `TryEmitOptimizedReadonlySpanCreation` 会因找不到对应运行时辅助成员而直接报 **ICE (`NullReferenceException` at `GetFakeSymbolTokenForIL`)**。**解法**：改用 `private static readonly T[]` 数组。
2. **`HashAlgorithm` 基类签名不同**：
   `ILLVM.CoreLib` 的 `HashAlgorithm` 使用 `protected abstract byte[] ComputeHashCore(ReadOnlySpan<byte> data);`，**没有** `HashCore(byte[], int, int)` / `HashFinal()` / `Initialize()`。
3. **`Stream.Dispose()` / `TextWriter.Dispose()`**：
   `ILLVM.CoreLib` 中 `Stream` 与 `TextWriter` 定义的是 `public virtual void Dispose()`，**不是** `protected override void Dispose(bool)`。
4. **`HttpContent` 基类签名不同**：
   `ILLVM.CoreLib` 的 `HttpContent` 抽象方法为 `public abstract byte[] ReadAsByteArray();`，**不是** `SerializeToStreamAsync(Stream, TransportContext?)` / `TryComputeLength`。
5. **不支持 `allows ref struct`（CS9240）**：
   泛型约束中不要写 `where T : allows ref struct`。
6. **没有 `IncrementalHash.CreateHMAC`**：
   请直接使用 `HMACSHA256` / `HMACSHA384` / `HMACSHA512` / `HMACSHA1`。
7. **没有 `System.Formats.Asn1`（`AsnWriter`/`AsnReader`）**：
   请使用 `System.Security.Cryptography` 内已有的 `Asn1Helper` 或手写轻量 DER TLV 编解码。
8. **没有 `SecureString`**：
   避免在公共签名或实现中引用它（注：`System.ICloneable` 已于 Wave 33 补齐）。

---

## 三、接下来要做什么（Wave 35+ 优先级建议）

> 注：Wave 25–29 原定的 `System.Net.Http` / `System.Net.Primitives` / `System.Net.Security` / `System.IO.Pipelines` / `System.Diagnostics.DiagnosticSource` 已全部达到 **100.0%**。

### 优先级 A：小缺口收口与运行时行为闭环
1. **`System.Text.Json.dll`（Missing = 3，Pending）**
   - 补齐 `System.Numerics.Decimal32/64/128` 最小类型或转换器后解除 `docs/api_exclusions.json` 中 3 条 `Pending`。
   - 可选优化：`Utf8JsonReader(ReadOnlySequence<byte>)` 从 `ToArray()` 扁平化升级为分段零拷贝读取。
2. **`System.Xml.XDocument.dll`（Missing = 8）**
   - 决策或补齐 `System.Xml.Schema.Extensions`（依赖 `IXmlSchemaInfo`/`XmlSchemaSet`/`XmlSchemaObject`/`ValidationEventHandler`）。
3. **`SocketsHttpHandler` 剩余接线**
   - 补齐 `KeepAlivePingDelay` / `KeepAlivePingTimeout` / `KeepAlivePingPolicy` 探活与 `MaxResponseDrainSize` 限制。

### 优先级 B：主体大库增量推进
4. **`System.Security.Cryptography.dll`（Missing = 1,034 → 目标 75%+）**
   - `ECDiffieHellman` / `ECDiffieHellmanCng` / `ECDiffieHellmanOpenSsl`
   - `ECDsaCng` / `ECDsaOpenSsl`、`ECParameters` / `ECCurve` 剩余重载
   - `X509Certificate2Collection`、`X509Store`、`X509Chain`、`X509ChainPolicy` 剩余成员
   - `Pkcs8PrivateKeyInfo`、`EncryptedPrivateKeyInfo`、`PemEncoding` 剩余重载
5. **`System.Runtime.dll`（Missing = 5,243 → 持续分批推进）**
   - `System.IO.UnmanagedMemoryStream` / `Stream` 剩余成员、`Half` / `BFloat16` / `Int128` / `UInt128` 完整数值接口
   - `TimeSpan` / `DateTime` / `Convert` / `BitOperations` / `Math` / `MathF` 缺失重载
   - 常用属性与轻量类型（如 `Assembly*Attribute`、非反射 `ComponentModel` 基础类型）

### 优先级 C：编译器与跨平台 PAL（见 README 第 3 节）
- Linux (`x86_64` / `aarch64`) 与 macOS (`arm64`) 原生系统调用 PAL（`syscall` / `POSIX` / `kqueue` / `epoll`）

---

## 四、标准操作流程（怎么做）

### 1. 查询某个程序集的精确缺失成员
```powershell
$diff = "D:\ILLVM\tools\ILLVM.ApiDiff\bin\Release\net11.0\ILLVM.ApiDiff.exe"
$ref  = "C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref\11.0.1\ref\net11.0"
& $diff --strict --ref-asm "$ref\System.Net.Http.dll" | Select-String "\[MISS\]|\[MISSING TYPE\]"
```

### 2. 使用 `gemini-bridge` 并发生成代码（可选，也可本地直接写）
- Relay 地址：`http://127.0.0.1:8765`（当前 `workspaceMcpMode: "builtin"` 且 `remoteMcpRunning: false`，因此通过 MCP `gemini_worker_submit` 传入 `connector: "none"`, `provider: "gemini"`, `wait: false` 并发派发最多 3 个任务，再用 `gemini_worker_wait` 收取结果）。
- **提示词技巧**：在 prompt 中明确要求 `#nullable enable`、Zero-Reflection/Zero-Boxing、**不要使用 `ReadOnlySpan<T>` 集合表达式属性**、**不要使用 `unsafe`**、**不要重写 `Stream.Dispose(bool)`**，并只返回单个 ` ```csharp ` 代码块，可大幅减少本地修复次数。
- 若遇到 Gemini 网页端偶发拒答（`"Normally I can help with things like this..."`），用 `newChat: true` 重试或移除敏感关键词（如 `unsafe void*`、`AccessViolationException`）即可。

### 3. 本地集成、编译与全量基线验证
```powershell
# 1. 严格零警告编译
dotnet build D:\ILLVM\src\ILLVM.CoreLib\ILLVM.CoreLib.csproj -c Release -warnaserror
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

# 2. 跑 19 个核心程序集全量 ApiDiff 统计
$diff = "D:\ILLVM\tools\ILLVM.ApiDiff\bin\Release\net11.0\ILLVM.ApiDiff.exe"
$ref  = "C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref\11.0.1\ref\net11.0"
$asms = @(
  "System.Console.dll","System.Threading.Channels.dll","System.Collections.Concurrent.dll",
  "System.IO.Compression.ZipFile.dll","System.Collections.Immutable.dll","System.Threading.dll",
  "System.Xml.XDocument.dll","System.Diagnostics.Process.dll","System.Net.Sockets.dll",
  "System.Text.RegularExpressions.dll","System.Collections.dll","System.Net.Http.dll",
  "System.Net.Security.dll","System.Net.Primitives.dll","System.IO.Compression.dll",
  "System.Text.Json.dll","System.Runtime.dll","System.Security.Cryptography.dll","System.Linq.dll"
)
$totM = 0; $totA = 0; $totMs = 0; $totEx = 0
foreach ($a in $asms) {
  $line = (& $diff --strict --ref-asm "$ref\$a" 2>&1 | Select-String "Total:").Line
  if ($line -match "Total:\s+(\d+)/(\d+)\s+\(([^)]+)\),\s+Missing=(\d+),\s+Excluded=(\d+)") {
    $totM += [int]$matches[1]; $totA += [int]$matches[2]; $totMs += [int]$matches[4]; $totEx += [int]$matches[5]
    Write-Host ("{0,-36} {1,5}/{2,-5} ({3,6})  Missing={4,-5} Excluded={5}" -f $a,$matches[1],$matches[2],$matches[3],$matches[4],$matches[5])
  }
}
Write-Host ("GRAND TOTAL: {0}/{1} ({2:F1}%) Missing={3} Excluded={4}" -f $totM,$totA,(100.0*$totM/$totA),$totMs,$totEx)
```

### 4. 更新 README 并提交推送
1. 将上述实测数字更新到 [README.md](D:\ILLVM\README.md) 的表头、表格与 `合计（19 个核心程序集）` 行。
2. 仅暂存 `README.md` 与 `src/ILLVM.CoreLib/` 下改动（再次确认不包含 `samples/HelloArc/*`）：
   ```powershell
   git -C D:\ILLVM add README.md src/ILLVM.CoreLib/System/ src/ILLVM.CoreLib/Microsoft/
   git -C D:\ILLVM commit -m "feat(corelib): Wave 25 API parity (...)"
   git -C D:\ILLVM push origin main
   ```

---

## 五、Wave 25 执行记录与待确认问题（接手方写入）

### 已完成（本地，尚未提交）
- 新增/修改文件：
  - `src/ILLVM.CoreLib/System/Net/Http/HttpClient.cs`（`Cookie`/`CookieCollection`/`CookieContainer` 补全、`HttpContent` `TransportContext` 重载、`HttpClientHandler` 缺失属性、`HttpClient.DefaultProxy`）
  - `src/ILLVM.CoreLib/System/Net/Http/HttpExtraTypes.cs`（`BrotliCompressedContent`/`ZstandardCompressedContent` 选项重载、`SocketsHttpConnectionEvictionContext.Age`/`HttpVersion`）
  - `src/ILLVM.CoreLib/System/Net/Http/HttpPrimitives.cs`（`MultipartContent.HeaderEncodingSelector`）
  - `src/ILLVM.CoreLib/System/Net/Http/SocketsHttpHandler.cs`（新类型）
  - `src/ILLVM.CoreLib/System/Net/Http/HttpMetricsEnrichmentContext.cs`（新类型，命名空间 `System.Net.Http.Metrics`）
  - `src/ILLVM.CoreLib/System/Net/NetPrimitivesExtra.cs`（`EnvironmentWebProxy`）
  - `src/ILLVM.CoreLib/System/Net/Security/NegotiateStream.cs`（新类型）
  - `src/ILLVM.CoreLib/System/Net/Security/SslCertificateTrust.cs`（新类型）
  - `src/ILLVM.CoreLib/System/Net/Security/NegotiateAuthentication.cs`（`NegotiateAuthenticationStatusCode` 枚举值修正、`Binding`、`ServiceNameCollection`、`ExtendedProtectionPolicy` 补全）
  - `src/ILLVM.CoreLib/System/Net/Security/SslAuthenticationOptions.cs`、`SslStream.cs`、`SslStreamCertificateContext.cs`、`TlsSession.cs`（签名对齐 .NET 11）
  - `src/ILLVM.CoreLib/System/IO/Compression/CompressionOptions.cs`（`BrotliCompressionOptions` 移到标准命名空间）
  - `docs/api_exclusions.json`（新增 44 条红线/依赖排除：APM、`SecureString`、序列化、Metrics/DiagnosticSource）
- 验证：`dotnet build src/ILLVM.CoreLib/ILLVM.CoreLib.csproj -c Release -warnaserror` 0 warnings / 0 errors；ApiDiff 实测 `System.Net.Http` 565/565、`System.Net.Security` 645/645、`System.Net.Primitives` 414/414，均为 **100.0%**。

### 不明白 / 需要确认的问题
1. **`ZLibCompressionOptions` 签名不一致**：本次按 .NET 11 把 `BrotliCompressionOptions` 移到 `System.IO.Compression`；但 `DeflateCodec.cs` 中已有的 `ZLibCompressionOptions` 与 .NET 11 也不同（它的 `CompressionLevel` 是 `int` 且属性是 `WindowLog2`，官方是 `CompressionLevel` 枚举 + `Quality`/`WindowBits`）。是否要破坏现有内部调用、把 `ZLibCompressionOptions` 整体对齐标准签名？
2. **`SocketsHttpHandler` 目前只是 `HttpClientHandler`（WinHTTP）的适配层**：`ConnectCallback`/`PlaintextStreamFilter`/`ShouldEvictConnection`、`KeepAlivePing*`、`PooledConnection*`、`MaxResponseDrainSize` 等属性只保存，不生效。下一步是保持适配层，还是实现基于 `Socket` 的纯托管 HTTP 传输？
3. **`HttpClient.DefaultProxy` 默认实现**：目前读取 `http_proxy`/`https_proxy`/`no_proxy` 环境变量，不是 Windows WinHTTP 系统代理。是否需要补充 Win32 系统代理（WinHTTP/IE 设置）和标准 `System.Net.WebProxy` 类型？
4. **`HttpClientHandler` 新增属性暂未接入 WinHTTP 传输**：`Credentials`/`Proxy`/`DefaultProxyCredentials`/`AutomaticDecompression`/`SslProtocols`/`ServerCertificateCustomValidationCallback` 已可读可写，但发送请求时尚未使用。是否作为 Wave 26 的接线任务？
5. **`NegotiateStream` 实现方式**：目前基于托管 `NegotiateAuthentication` + 自定义 4 字节大端长度帧，只保证 ILLVM 客户端↔ILLVM 服务端互通，不是真正的 SPNEGO/SSPI 协议。是否需要接入 Win32 SSPI（`secur32.dll`）以与真实 .NET/SMB/HTTP 服务互操作？
6. **Metrics/DiagnosticSource 排除**：`HttpClientHandler.MeterFactory`、`SocketsHttpHandler.MeterFactory`、`SocketsHttpHandler.ActivityHeadersPropagator` 已加入 `api_exclusions.json`，因为 CoreLib 目前没有 `System.Diagnostics.Metrics` 与 `DistributedContextPropagator`。是保持排除，还是实现最小 Metrics/DiagnosticSource 类型后再解除排除？
7. **SslStream/SslAuthenticationOptions 签名变更的影响**：为对齐 .NET 11，`SslServerAuthenticationOptions.ServerCertificate` 从 `X509Certificate2` 改为 `X509Certificate`，`SslStream.LocalCertificate`/`RemoteCertificate` 返回 `X509Certificate`，`RemoteCertificateValidationCallback` 参数改为 `X509Certificate`/`X509Chain`，`LocalCertificateSelectionCallback` 改为 `X509CertificateCollection`/`X509Certificate`。这些可能影响仓库外基于旧签名编写的 ILLVM 代码，是否确认按标准接受？
8. **提交与推送**：本次改动尚未 `git add`/`commit`/`push`（工作区仍有 `samples/HelloArc/*` 未提交改动）。是否按本文件第四节 SOP 提交并推送 `origin/main`？

### 确认答复（原负责人回复 — 严格要求与真实 .NET 11 完全一致）
1. **`ZLibCompressionOptions` 签名**：**不要改动**。已实测 `ILLVM.ApiDiff --strict --type System.IO.Compression.ZLibCompressionOptions`，`DeflateCodec.cs` 中现有的 `ZLibCompressionOptions` 已是 **7/7（100.0%）** 完全对齐官方 .NET 11（官方就是 `int CompressionLevel`、`ZLibCompressionStrategy CompressionStrategy`、`int WindowLog2`、`DefaultWindowLog2`/`MinWindowLog2`/`MaxWindowLog2`；`Quality`/`WindowBits` 是 `BrotliCompressionOptions` 的成员，不是 `ZLibCompressionOptions` 的）。
2. **`SocketsHttpHandler` 定位**：**不能长期只做空属性适配层**。必须安排专项实现基于 `Socket` 的纯托管 HTTP 传输与连接池/生命周期回调（`ConnectCallback`、`PlaintextStreamFilter`、`ShouldEvictConnection`、`KeepAlivePing*`、`PooledConnection*`、`MaxResponseDrainSize` 等），使运行时行为与真实 .NET 完全一致（可先提交 Wave 25，随后专项补齐）。
3. **`HttpClient.DefaultProxy`**：**必须补齐与真实 .NET 一致的行为**——实现 Win32 系统代理读取（WinHTTP/IE 系统代理配置 + 环境变量回退）以及标准 `System.Net.WebProxy` 类型。
4. **`HttpClientHandler` 新属性接入 WinHTTP**：**必须全部接入真实 WinHTTP 传输**（`AutomaticDecompression`、`Proxy`、`Credentials`、`DefaultProxyCredentials`、`SslProtocols`、`ServerCertificateCustomValidationCallback`、`ClientCertificates`），作为 Wave 26 优先接线任务，确保运行时行为与真实 .NET 完全一致。
5. **`NegotiateStream` 实现方式**：**必须接入 Win32 SSPI（`secur32.dll`）**实现真实的 SPNEGO/Kerberos/NTLM 协议互操作，不能只停留在自定义 4 字节帧，列为后续安全传输专项补齐。
6. **Metrics / DiagnosticSource 排除**：**不应永久排除**（不属于零 GC/零反射/零装箱红线）。后续应补齐最小零反射 `System.Diagnostics.Metrics`（`IMeterFactory` 等）与 `System.Diagnostics.DistributedContextPropagator` 并解除这 3 条排除。
7. **`SslStream` / `SslAuthenticationOptions` 签名变更**：**确认按 .NET 11 官方标准签名接受**（`X509Certificate2` 继承自 `X509Certificate`，符合官方定义）。
8. **提交与推送**：先确认 19 个核心程序集全量 `ILLVM.ApiDiff.exe` 实测结果并更新 `README.md`，再仅 `git add` 本波改动文件（`README.md`、`docs/api_exclusions.json`、`docs/HANDOFF.md`、`src/ILLVM.CoreLib/...`，**严禁包含 `samples/HelloArc/*`**），完成 `commit` 与 `push origin main`。

---

## 六、Wave 26 执行记录与待确认问题（接手方写入）

### 已完成（本地，尚未提交）
- 新增/修改文件：
  - `src/ILLVM.CoreLib/System/IO/Compression/ZstandardCodecs.cs`、`ZstandardStream.cs`（补齐 Zstandard 选项/字典/编解码器，新增完整 `ZstandardStream`；4 条 APM 排除）
  - `src/ILLVM.CoreLib/System/Collections/Generic/CollectionInterfaces.cs`、`LinkedListAndPriorityQueue.cs`、`SortedCollections.cs`（`EqualityComparer.Create` 重载、`AsReadOnly(IDictionary)`、`LinkedListNode.ValueRef`、`SortedDictionary`/`SortedSet`/`OrderedDictionary` 嵌套集合与枚举器、`SortedSet.CreateSetComparer`；Immutable 4 条 APM 排除）
  - `src/ILLVM.CoreLib/System/Text/RegularExpressions/Regex.cs`（`RegexRunner.CharInClass`、`RegexCompilationInfo`；`MatchEvaluator` 2 条 APM 排除）
  - `src/ILLVM.CoreLib/System/Diagnostics/Diagnostics.cs`（`ProcessStartInfo.EnvironmentVariables`/`InheritedHandles`、`Process.SynchronizingObject`；`DataReceivedEventHandler`/`SecureString` 相关排除）
  - 新增 `src/ILLVM.CoreLib/System/Collections/Specialized/StringDictionary.cs`、`src/ILLVM.CoreLib/System/ComponentModel/ISynchronizeInvoke.cs`、`src/ILLVM.CoreLib/System/AsyncResultContracts.cs`（标准 `System.IAsyncResult`、`System.AsyncCallback`）
  - `src/ILLVM.CoreLib/System/Text/Json/JsonTypes.cs`（`Utf8JsonReader` 新增 `ReadOnlySequence<byte>` 构造与 `ValueSequence`/`Position`）
  - `docs/api_exclusions.json`（新增 111 条：Sockets 34 条 APM、Json 反射 Type/Context 重载、`ICustomAttributeProvider` 反射属性、Pipe/Decimal 待实现依赖等）
- 验证：`dotnet build src/ILLVM.CoreLib/ILLVM.CoreLib.csproj -c Release -warnaserror` 0 warnings / 0 errors；ApiDiff 实测 15 个程序集 **100.0%**（Compression 283/283、Collections 363/363、Immutable 508/508、Threading 356/356、Process 263/263、Regex 193/193、Sockets 583/583、Json 959/959 等）；全量 19 程序集 **12,973 / 20,100（64.5%）**，Missing=**7,127**，Excluded=**493**。

### 不明白 / 需要确认的问题
1. **`System.Text.Json` 反射重载排除**：已把 `Serialize(object, Type, ...)`/`Deserialize(..., Type, ...)` 等约 33 条基于 `System.Type`/`JsonSerializerContext` 的重载列为红线排除（与 `IsReflectionEnabledByDefault=false` 一致）。是否确认永久排除？`JsonSerializerContext` 是源生成元数据，是否后续应实现非反射的 `Type` 重载？
2. **`System.IO.Pipelines` 与 `Decimal32/64/128` 临时排除**：Json 的 17 条 `PipeReader`/`PipeWriter` 重载和 3 条 Decimal 转换器属性目前标为“待实现”排除。是否下一波实现最小 `System.IO.Pipelines` 与 `System.Numerics.Decimal32/64/128` 后立即解除？
3. **`Utf8JsonReader` 的 `ReadOnlySequence<byte>` 构造**：目前通过 `ToArray()` 扁平化复制，行为可用但非零分配、`Position` 相对单段序列。是否需要改为分段零拷贝读取？
4. **`System.Xml.Schema.Extensions`（XDocument 剩余 8 成员）**：依赖 `System.Xml.Schema` 的 `IXmlSchemaInfo`/`XmlSchemaSet`/`XmlSchemaObject`/`ValidationEventHandler`，当前 CoreLib 无 Xml.Schema。是等待实现 Xml.Schema，还是暂时加入排除？
5. **`System.Linq.Enumerable` 返回类型**：当前 219 个算子是刻意返回 `List<T>`（急切求值）而非官方 `IEnumerable<T>`（延迟求值），与官方签名不兼容。是否允许破坏现有 ILLVM 生态改回官方 `IEnumerable<T>` 签名？
6. **Wave 25 确认答复中的运行时行为项（`SocketsHttpHandler` 纯 Socket 传输、WinHTTP 系统代理与 `WebProxy`、`HttpClientHandler` 属性接线、`NegotiateStream` SSPI、Metrics 解排除）**：本次 Wave 26 未动这些行为项，下一步优先执行哪一项？
7. **提交与推送**：Wave 25–26 全部改动仍未提交，是否按第四节 SOP 仅提交本波文件并推送？

---

## 七、Wave 27 执行记录（接手方写入）

### 已完成（本地，尚未提交）
- 新增/修改文件：
  - `src/ILLVM.CoreLib/System/TupleTypes.cs`（新增 `System.Tuple` 静态工厂、`Tuple<T1>` / `Tuple<T1..T3..T7>` / `Tuple<T1..T7,TRest>`、`TupleExtensions.ToTuple`/`ToValueTuple`/`Deconstruct` 1–21 元完整重载）
  - `src/ILLVM.CoreLib/System/Collections/Concurrent/Partitioner.cs`（`Tuple<T1,T2>` 补全 `Equals(object)`/`GetHashCode()`）
  - `src/ILLVM.CoreLib/System/Text/Ascii.cs`（新增标准 `System.Text.Ascii` 32 个成员：校验/比较/大小写/Trim/UTF-16 转换）
  - `src/ILLVM.CoreLib/System/IO/BufferedStream.cs`（新增标准 `BufferedStream` 缓冲读写流；4 条 APM 方法加入红线排除）
  - `src/ILLVM.CoreLib/System/Span.cs`（`ArraySegment<T>` 补全 `GetEnumerator`/嵌套 `Enumerator`、`Equals(object)`、`CopyTo` 重载）
  - `src/ILLVM.CoreLib/System/Collections/Generic/KeyValuePair.cs`（补全 `ToString()`）
  - `src/ILLVM.CoreLib/System/Collections/CollectionsExtraTypes.cs`（`ReadOnlyCollection.CreateCollection/CreateSet`）
  - `docs/api_exclusions.json`（新增 4 条 `BufferedStream` APM 排除）
- 验证：`dotnet build src/ILLVM.CoreLib/ILLVM.CoreLib.csproj -c Release -warnaserror` 0 warnings / 0 errors；ApiDiff 实测 `TupleExtensions` 63/63、`Ascii` 32/32、`Tuple` 8/8、`Tuple`1 5/5、`Tuple`5 9/9、`Tuple`8 12/12、`ArraySegment<T>` 20/20、`KeyValuePair<TKey,TValue>` 5/5、`ReadOnlyCollection` 2/2，均为 **100.0%**；全量 19 程序集 **13,174 / 20,096（65.6%）**，Missing=**6,922**，Excluded=**497**。

### 下一步候选
- `System.Runtime` 剩余缺口可继续优先处理：`System.IO.ReadOnlyMemoryStream`/`WritableMemoryStream`/`StringStream`、`System.IO.UnmanagedMemoryStream`、Stream 补全、`Half`/`BFloat16`/`Int128`/`UInt128` 完整数值接口、`TimeOnly`/`DateOnly` 等。
- Wave 26 问题 1–7 仍待确认（尤其 `System.Linq` 返回类型、`System.IO.Pipelines` 与 `Decimal32/64/128` 临时排除、提交推送）。

---

## 八、提交前审计记录（Gate 1–6）

### Gate 1 编译与静态质量：通过
- `dotnet build srcILLVM.CoreLibILLVM.CoreLib.csproj -c Release -warnaserror`：0 warnings / 0 errors。
- 未引入 `ReadOnlySpan<T> => [...]` 集合表达式、`allows ref struct` 或 `Stream.Dispose(bool)` 误重写。

### Gate 2 全量基线一致性：通过
- 实测 19 程序集：**13,174 / 20,118（65.5%）**，Missing=**6,944**，Excluded=**475**，Pending=**22**；`README.md` 表格一致。
- 22 条待实现依赖在 `docs/api_exclusions.json` 的 `Pending` 节，不计入 Excluded。

### Gate 3 原版 .NET 11 合规性：主要阻断已修复（真实网络/SSPI 回环已验证）
1. **Zstandard**：已移除自定义 12 字节头 + `ZLibStream` 载荷。`ZstandardEncoder` 输出标准 Zstandard 帧（magic 0xFD2FB528、Frame_Header_Descriptor、Single_Segment FCS、标准块头、XXH64 低 32 位校验），`ZstandardBlocks.cs` 完整实现 Raw/RLE/Compressed 块、Huffman/FSE 表、sequences、repeat offsets 与字典解析；编码器输出真实可压缩的 compressed block。`ZstandardDictionary.Create` 解析标准字典 magic 0xEC30A437 与字典 ID，`Train` 输出带简化 Huffman/FSE 表的标准格式化字典。真实测试：Node 生成 raw/RLE/Huffman/FSE/checksum 帧全部解码通过，编码结果由 Node 参考解码器接受。
2. **NegotiateAuthentication / NegotiateStream**：移除自定义版本/标志/短标签与 4 字节大端分帧。`NegotiateAuthentication` 直接调用 Windows SSPI（`secur32.dll`）`AcquireCredentialsHandleW` / `InitializeSecurityContextW` / `AcceptSecurityContext` / `CompleteAuthToken` / `EncryptMessage` / `DecryptMessage` / `QueryContextAttributesW` / `MakeSignature` / `VerifySignature`，使用标准 SecBuffer 布局、上下文属性和凭据身份结构；`NegotiateStream` 握手采用 MS-NNS 5 字节头（0x14 Done / 0x15 Error / 0x16 Progress，major=1 minor=0，big-endian 长度），数据记录采用 4 字节 little-endian 长度前缀 + SSPI 保护载荷。真实本机 TCP 回环（原生客户端↔原生服务端）已完成认证并交换 `PING/PONG`；SSPI 上下文句柄复用已修正（同一 handle 不得先删除再复制）。
3. **HTTP / SocketsHttpHandler**：`HttpClientHandler` 与 `HttpClient` 的发送路径改为纯托管 HTTP/1.1 传输（`HttpTransport.cs`，基于 `Socket` + `NetworkStream` + `SslStream`），支持 HTTP/HTTPS 代理与 CONNECT、代理/服务器 Basic 凭据、HTTP Negotiate/NTLM 质询重试、自动重定向、Cookie、自动解压（gzip/deflate/br/zstd）、Content-Length/分块/EOF 响应体、连接池（空闲/生命周期淘汰、`MaxConnectionsPerServer` 并发上限）、`ConnectCallback`、`PlaintextStreamFilter`、`ShouldEvictConnection`、`ServerCertificateCustomValidationCallback` 与 TLS 选项透传；`SocketsHttpHandler` 将全部共享属性、SslOptions、凭据、解压、代理、连接池与回调映射到真实传输；`System.Net.WebProxy` 公开类型已实现，`HttpClient.DefaultProxy` 通过 `WinHttpGetIEProxyConfigForCurrentUser` 读取 WinHTTP/IE 系统代理并以环境变量回退。真实回环已覆盖代理头、Basic 挑战、Negotiate 挑战与 `MaxConnectionsPerServer=1` 串行化。
   - 剩余：`KeepAlivePing*` 探活未实现。
4. **SslStream**：`pal_tls_schannel.c` 扩展为 `*_create_ex`，直接接收 `SslProtocols` 掩码、吊销检查、客户端证书句柄，并通过 `QueryContextAttributesW(SECPKG_ATTR_REMOTE_CERT_CONTEXT)` 导出 DER；CoreLib 构造真实 `X509Certificate2`、计算 `SslPolicyErrors` 并传给验证回调。真实 TLS 1.2 回环已收到 `CN=localhost` 与自签名链错误 `RemoteCertificateChainErrors`。旧 `illvm_tls_*` 导出保留兼容。

### Gate 4 排除清单审计：通过
- Wave 28 已移除 19 条待实现条目（Pipe 16 + Metrics/DistributedContextPropagator 3）；`Pending` 仅余 3 条 `Decimal32/64/128` 转换器，不冒充永久红线；其余新增排除均为允许类别（APM、SecureString、BinaryFormatter/ISerialization、反射序列化、`allows ref struct`）。

### Gate 5 逻辑边界与常见 Bug：已修复已发现项
- 修复 `ZstandardStream(Stream, CompressionMode, ZstandardDictionary?, bool)` 的 null 字典路径；传输/SSPI 句柄在异常与 Dispose 路径释放；HTTP 连接异常/不可复用响应关闭。

### Gate 6 Git 卫生：通过
- 仅显式暂存目标源码、`README.md`、`docs/HANDOFF.md`、`docs/api_exclusions.json`；未暂存/修改 `samples/HelloArc/*`；无临时脚本或二进制产物。

---

## 九、Wave 28 执行记录（接手方写入）

- 范围：`System.IO.Pipelines`（65 成员）、`System.Diagnostics.Metrics`（Meter/MeterListener/Instrument/Counter/UpDownCounter/Histogram/Gauge/Observable*/Measurement/MeterOptions/IMeterFactory/InstrumentAdvice）、`ActivityContext`/`ActivityTraceFlags`/`TagList`/`DistributedContextPropagator`、`System.Net.Http` 的 `MeterFactory`/`ActivityHeadersPropagator` 接线、`System.Text.Json` 16 个 `PipeReader`/`PipeWriter` 重载。
- 新增文件：`System/Buffers/MemoryPool.cs`、`System/IO/Pipelines/PipeOptions.cs`、`System/IO/Pipelines/Pipe.cs`、`System/IO/Pipelines/StreamPipe.cs`、`System/Diagnostics/TagList.cs`、`System/Diagnostics/Metrics/Metrics.cs`、`System/Diagnostics/ActivityContext.cs`、`System/Diagnostics/DistributedContextPropagator.cs`、`System/Net/Http/HttpMetrics.cs`。
- 修改文件：`System/Text/Json/JsonSerializer.cs`（Pipe 重载）、`System/Net/Http/HttpClient.cs`（按请求记录 `http.client.request.duration`）、`System/Net/Http/SocketsHttpHandler.cs`（`MeterFactory` 透传与 `ActivityHeadersPropagator` 注入 `traceparent`）、`docs/api_exclusions.json`（移除 19 条已实现 Pending）、`README.md`、`docs/HANDOFF.md`。
- 说明：为遵守零装箱红线，HTTP 指标标签值均以字符串记录；Pipe 基于多段 `ReadOnlySequenceSegment<byte>` + 绝对 `RunningIndex`、背压阈值与可调度唤醒实现；`ActivityContext.TryParse` 严格校验 W3C traceparent（长度 55、十六进制、非全零、version 00 不允许扩展字段）。
- 验证：`dotnet build src/ILLVM.CoreLib/ILLVM.CoreLib.csproj -c Release -warnaserror` 0 warnings / 0 errors；ApiDiff 实测 `System.IO.Pipelines` **65/65（100.0%）**、`System.Diagnostics.DiagnosticSource` **213/358（59.5%）** 中 `Meter` 38/38、`MeterListener` 9/9、`Counter<T>`/`UpDownCounter<T>`/`Histogram<T>`/`Gauge<T>` 各 7/7、`Instrument` 7/7、`Instrument<T>` 1/1、`ObservableInstrument<T>` 1/1、`Measurement<T>` 7/7、`MeasurementCallback<T>` 4/4、`MeterOptions` 6/6、`IMeterFactory` 1/1、`InstrumentAdvice<T>` 2/2、`TagList` 15/15、`ActivityContext` 14/14、`ActivityTraceFlags` 3/3、`DistributedContextPropagator` 10/10；`System.Net.Http` **568/568（100.0%，Missing=0）**；`System.Text.Json` **975/978（99.7%，Missing=3）**；19 程序集合计 **13,194 / 20,118（65.6%）**，Missing=**6,924**，Excluded=**475**，Pending=**3**。
- 未完成/后续：`Decimal32/64/128` 转换器属性（3 条 Pending）；`SocketsHttpHandler` 的 `KeepAlivePing*` 探活；跨平台 PAL；提交与推送（未执行，`samples/HelloArc/*` 仍为本地脏文件，禁止暂存）。

---

## 十、Wave 29 执行记录（接手方写入）

- 范围：`System.Diagnostics.DiagnosticSource` 剩余全部成员（Activity 标签/事件/链接/行李/ID 生成/异常事件、ActivitySource/ActivityListener/ActivityListenerRegistry/ActivitySourceFactory/ActivityCreationOptions/ActivitySourceOptions/ActivitySamplingResult/SampleActivity/ExceptionRecorder、DiagnosticSource/DiagnosticListener），并补齐 CoreLib 缺失的 `IObservable<T>`/`IObserver<T>`（同时补齐 `System.Runtime` 4 个接口成员）。
- 新增文件：`System/Observable.cs`、`System/Diagnostics/ActivitySource.cs`、`System/Diagnostics/DiagnosticSource.cs`。
- 修改文件：`System/Diagnostics/Activity.cs`（重写完整 Activity 与 ActivityTagsCollection/ActivityEvent/ActivityLink/Enumerator）、`runtime/include/illvm/array.h`、`runtime/src/core/array.c`、`src/ILLVM.Compiler/CodeGen/MethodCompiler.cs`、`src/ILLVM.Compiler/CodeGen/IrModuleContext.cs`、`tests/ILLVM.Tests/Program.cs`（SwarmWave5 Activity 测试改用 ActivityListener + 事件遍历）、`README.md`、`docs/HANDOFF.md`。
- 根因修复：ARC 数组布局扩展为 40 字节头部，增加值类型元素 `elem_retain`/`elem_release` 回调字段；编译器为含 ARC 引用字段的值类型数组元素生成 retain/release 辅助函数，运行时在数组拷贝/克隆/析构时按回调处理元素，修复 `ActivityEvent[]`/`List<ActivityEvent>`/`KeyValuePair<string,object>[]` 等场景的 ARC 泄漏与悬空引用；同时把 DiagnosticListener 内部锁改为 `System.Threading.Lock` 消除 `lock(object)` 泄漏。
- 验证：`dotnet build src/ILLVM.CoreLib/ILLVM.CoreLib.csproj -c Release -warnaserror` 0 warnings / 0 errors；ApiDiff 实测 `System.Diagnostics.DiagnosticSource` **358/358（100.0%，Missing=0，Excluded=0）**、`System.IO.Pipelines` **65/65（100.0%）**；19 程序集合计 **13,198 / 20,118（65.6%）**，Missing=**6,920**，Excluded=**475**，Pending=**3**；临时 E2E 验证 ActivitySource/ActivityListener/DiagnosticListener/事件+异常+行李等输出正确且 `--debug-arc` 无 `MEMORY LEAK`。
- 未完成/后续：`Decimal32/64/128` 转换器属性（3 条 Pending）；`docs/api_exclusions.json` 本波未新增排除；提交与推送未执行（`samples/HelloArc/*` 仍为本地脏文件，禁止暂存）。

---

## 十一、Wave 30 执行记录（接手方写入）

- 范围：`System.IO.ReadOnlyMemoryStream`（22 成员）、`System.IO.WritableMemoryStream`（22 成员）、`System.IO.StringStream`（21 成员），对齐 .NET 11 行为（只读内存流定位/读取/拷贝、固定容量可写内存流长度与容量限制、字符串编码只进流与不支持的寻址/写入异常）。
- 新增文件：`System/IO/ReadOnlyMemoryStream.cs`、`System/IO/WritableMemoryStream.cs`、`System/IO/StringStream.cs`。
- 修改文件：`tests/ILLVM.Tests/Program.cs`（新增 Wave30MemoryAndStringStreams 端到端测试）、`README.md`、`docs/HANDOFF.md`。
- 验证：`dotnet build src/ILLVM.CoreLib/ILLVM.CoreLib.csproj -c Release -warnaserror` 0 warnings / 0 errors；ApiDiff 实测三个类型均 **100.0%**（22/22、22/22、21/21）；`System.Runtime.dll` **5,367 / 10,955（49.0%）**；19 程序集合计 **13,263 / 20,118（65.9%）**，Missing=**6,855**，Excluded=**475**，Pending=**3**；完整回归测试通过。

---

## 十二、Wave 31 执行记录（接手方写入）

- 范围：`System.Net.WebUtility`（HTML/URL 编解码与字节重载 8 成员）、`System.IO.RandomAccess`（基于 Win32 OVERLAPPED 的线程安全位置读写 11 成员）、`Action<T1..T9..T16>` 与 `Func<T1..T9..T16,TResult>` 高元委托（64 成员），并新增 `SafeFileHandle` 无参构造（共 84 成员）。
- 新增/修改：`System/Net/WebUtility.cs`、`System/IO/RandomAccess.cs`、`System/Delegates.cs`、`File.OpenHandle`（真实句柄创建）、`SafeFileHandle`（真实关闭句柄）、`runtime/src/pal/win32/pal_file.c` + `runtime/include/illvm/pal.h`（`illvm_pal_fs_read_at`/`illvm_pal_fs_write_at` OVERLAPPED 位置 IO，EOF 处理与 `SetLength` 指针恢复修复）、`runtime/src/core/file.c`（`illvm_fs_read_at`/`illvm_fs_write_at` 桥接）、`tests/ILLVM.Tests/Program.cs`（新增 Wave31WebUtilityRandomAccessDelegates 测试）。
- 验证：CoreLib `-warnaserror` 0 warnings / 0 errors；ApiDiff 实测 `WebUtility` 8/8、`RandomAccess` 11/11、`Action`9..16 与 `Func`10..17 均 4/4（**100.0%**），`System.Runtime.dll` **5,451 / 10,955（49.8%）**；19 程序集合计 **13,347 / 20,118（66.3%）**，Missing=**6,771**，Excluded=**475**，Pending=**3**。

---

## 十三、Wave 32 执行记录（接手方写入）

- 范围：`System.DateOnly`（63/63）与 `System.TimeOnly`（74/74）从 19.0% / 25.7% 补齐至 **100.0%**，新增完整格式化/解析引擎（标准格式、自定义格式、`ParseExact`/`TryParseExact`、`TryFormat`、`DateTimeStyles` 空白处理、区域月/日名）、日期/时间运算（截断月末、`wrappedDays` 负向取整、`IsBetween` 跨午夜）、解构、运算符与 `IComparable` 接口。
- 新增/修改：`System/DateOnly.cs`、`System/TimeOnly.cs`、`System/DateOnlyTimeOnlyFormat.cs`，从 `System/DateTimeTypes.cs` 移出两个类型；`tests/ILLVM.Tests/Program.cs` 新增 `TestWave32DateOnlyTimeOnly`。
- 编译器根因修复：`Analysis/TypeLayoutEngine.cs` 对 `MetadataType.Class/Object/ValueType` 的外部 `TypeReference` 解析 `TypeDefinition` 识别自定义 struct（修复 `box`/`unbox.any` 将 CoreLib 结构体误映射为 `ptr` 导致 clang 类型错误与 `IntBitWidth` 异常）；`CodeGen/MethodCompiler.cs` 增加 `IsValueTypeReference` 并用于 `Box`/`Unbox_Any`/`constrained`/泛型与字典比较路径；`Analysis/InterfaceDispatchResolver.cs` 的 `FindConstrainedImpl` 对非接口虚调用改为匹配完整参数签名，避免 `Object.Equals(object)` 误选 `Equals(DateOnly)` 强类型重载。
- 验证：CoreLib `-warnaserror` 0 warnings / 0 errors；ApiDiff 实测 `DateOnly` 63/63、`TimeOnly` 74/74；`System.Runtime.dll` **5,557 / 10,955（50.7%）**；19 程序集合计 **13,453 / 20,118（66.9%）**，Missing=**6,665**，Excluded=**475**，Pending=**3**。

---

## 十四、Wave 33 执行记录（接手方写入）

- 范围：`System.Globalization.Calendar`（45/45）完整抽象基类与虚拟算法、`GregorianCalendar`（26/26）真实公历行为、`ISOWeek`（9/9）ISO 周日期计算、`CalendarAlgorithmType`/`CalendarWeekRule`/`GregorianCalendarTypes`/`DaylightTime`/`DigitShapes`/`GlobalizationExtensions`（共 26）及 `System.ICloneable`（1/1），总计 +101 成员，全部 **100.0%**。
- 新增/修改：`System/Globalization/Calendars.cs`（从 `System/DateTimeTypes.cs` 移出并扩展 `Calendar`）；`System/IFormatProvider.cs` 新增 `ICloneable`；`System/StringComparer.cs` 新增按完整 `CompareOptions` 比较的 `CultureAwareComparer`；`tests/ILLVM.Tests/Program.cs` 新增 `TestWave33CalendarsISOWeek`。
- 说明：`Calendar.Clone`/`ReadOnly` 对内置 `GregorianCalendar` 完整复制字段并遵守只读锁；自定义派生日历受 ILLVM 缺少 `MemberwiseClone` 运行时元数据限制抛出 `NotSupportedException`（与既有 `Object.MemberwiseClone` 限制一致）。
- 验证：CoreLib `-warnaserror` 0 warnings / 0 errors；ApiDiff 实测上述全部类型 100.0%；`System.Runtime.dll` **5,658 / 10,955（51.6%）**；19 程序集合计 **13,554 / 20,118（67.4%）**，Missing=**6,564**，Excluded=**475**，Pending=**3**。

---

## 十五、Wave 34 执行记录（接手方写入）

- 范围：`System.Collections.Generic.ISet<T>`（11/11）与 `IReadOnlySet<T>`（7/7）完整接口、`ReadOnlySet<T>`（11/11）与 `ReadOnlyDictionary<TKey,TValue>`（9/9）、`KeyNotFoundException(string, Exception)`（3/3）、`Comparer.GetObjectData`（5/5）、`IPinnable`（2/2）、`MemoryHandle`（3/3）、`MemoryManager<T>`（4/4）、`ReadOnlySpanAction<T,TArg>`（4/4）、`Base64`（28/28）与 `Base64Url`（25/25），共 +54 成员，全部 **100.0%**。
- 新增/修改：`System/Collections/Generic/CollectionInterfaces.cs`、`System/Collections/CollectionsExtraTypes.cs`、`System/Collections/ObjectModel/ReadOnlySet.cs`、`System/Collections/Immutable/IImmutableInterfaces.cs`（接口继承 `new` 修饰）、`System/Base64FormattingOptions.cs`、`System/Buffers/MemoryManager.cs`（新增）、`System/Buffers/MemoryAndBuffers.cs`、`System/ReadOnlyMemory.cs`（`MemoryManager<T>` 后备存储）、`System/Buffers/Text/Base64Codecs.cs`（Base64/Base64Url 部分块与就地/UTF8/字符重载，Base64Url 支持填充与空白）；`tests/ILLVM.Tests/Program.cs` 新增 `TestWave34CollectionsBuffersBase64`。
- 验证：CoreLib `-warnaserror` 0 warnings / 0 errors；ApiDiff 实测上述全部类型 100.0%；`System.Runtime.dll` **5,712 / 10,955（52.1%）**；19 程序集合计 **13,608 / 20,118（67.6%）**，Missing=**6,510**，Excluded=**475**，Pending=**3**；临时 E2E 与正式回归均以 `--debug-arc` 运行，输出符合 .NET 11 参考行为且无 `MEMORY LEAK`。
