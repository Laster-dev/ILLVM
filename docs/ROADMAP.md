# ILLVM 总体工程规划（ROADMAP）

> 本规划严格遵循 [AGENTS.md](file:///D:/ILLVM/AGENTS.md) 中的开发规则：不做玩具、找根本方案、该重构就重构、不默默假设、不过度设计、严格对齐标准 .NET 命名空间与类名、绝对零 CRT、无 GC 全 ARC。

---

## 一、已完成地基（M1–M6）

- **编译器 (`ILLVM.Compiler`)**：IL 解析、Tree-Shaking 可达性分析、禁用项静态校验（`ILValidator`）、标量/控制流/`switch`、`struct` + `ref`/`out`、`class` + 单继承 VTable、闭世界 `interface` 分发、编译期泛型单态化、ARC 强/弱引用织入、`IDisposable` 自动 RAII 析构、`.cctor` 静态构造、`Main(string[] args)`、CodeView 行号 `.pdb` 生成。
- **运行时 (`runtime/`)**：模块化分层（`include/illvm/`、`src/startup/`、`src/pal/win32/`、`src/arc/`、`src/core/`），增量编译为静态库 `illvm_runtime_*.lib`，绝对零 CRT（仅链接 `kernel32.dll`）。
- **核心库 (`ILLVM.CoreLib`)**：`System` 基元类型、`String`、`Array`、`Console`、`Math`、`WeakReference<T>`、`System.IO.File`、`System.Text.StringBuilder`、`System.Collections.Generic.List<T>`（零分配 `foreach`）、`Dictionary<TKey, TValue>`。
- **IDE 集成**：`ILLVM.slnx` + `sdk/ILLVM.targets` + `ILLVM.CoreLib.xml` 悬停注释 + Visual Studio `仅限本机` F5 断点调试。

---

## 二、明确排除清单（红线：永久不做）

1. **垃圾回收体系**：`System.GC`、追踪式 GC 堆扫描、异步终结器队列（`~Finalizer` 线程）、`GCHandle` 钉住语义。
2. **动态编译与运行时加载**：`System.Reflection.Emit`、`Expression.Compile()`、`Assembly.Load` 动态加载未知 DLL、`dynamic`（DLR）。
3. **全量运行时反射**：`System.Reflection` 动态成员发现、`Type.GetType(string)`、`MakeGenericType`/`MakeGenericMethod`、`MethodInfo.Invoke`、`Activator.CreateInstance`。
4. **硬件崩溃转托管异常**：不将硬件段错误/栈溢出转为托管异常（标准 `try/catch/finally/throw` 采用自研零 CRT ARC 机制）。
5. **隐式堆分配语法糖**：值类型装箱/拆箱（`box`/`unbox` 到 `object` 或非泛型接口）、捕获外部变量的闭包（`DisplayClass` 隐式堆分配）、数组运行时协变写检查。
6. **历史包袱与强依赖 GC 的重型框架**：`AppDomain`、COM/WinRT 自动封送、`BinaryFormatter`、CAS、直接兼容依赖 GC/反射的 NuGet 包。

---

## 三、分阶段执行计划（Phase 1 – Phase 6）

### Phase 1：编译器与运行时的根本稳固
- [x] **1.1 线程安全原子 ARC**：`arc.c` 的强/弱计数与存活统计全面升级为线程安全原子操作。
- [x] **1.2 `LlvmIrEmitter` 架构重构**：拆分为 `IrModuleBuilder`、`MethodCompiler`、`ArcLifetimeEmitter`、`DebugInfoEmitter`、`IntrinsicEmitter`，消除单文件膨胀。
- [x] **1.3 自研零 CRT 异常处理**：实现 `try/catch/finally/throw` 与 `using`（TLS 异常槽 + 确定性 ARC 栈帧清理 + `System.Exception` 继承匹配）。
- [x] **1.4 核心语言缺口补齐**：静态委托/无捕获 Lambda（`Action`/`Func`）、嵌套 `struct` 完整 ARC 语义、基于 `type_id` 的 `is`/`as`（`isinst`/`castclass`）、`Nullable<T>`、`Span<T>`/`ReadOnlySpan<T>`、`Array.Copy/Clear/Resize`。

### Phase 2：Visual Studio 调试与开发体验闭环
- [x] **2.1 CodeView 局部变量与参数调试信息**：`DIBasicType`/`DICompositeType`/`DILocalVariable` + `llvm.dbg.declare`，断点可看变量值。
- [x] **2.2 Roslyn 实时分析器（`ILLVM.Analyzers`）**：在 VS 编辑器内实时标红禁止语法。
- [x] **2.3 项目模板与默认本机调试配置**。

### Phase 3：标准 .NET 基础类型与集合库
- [x] **3.1 完整数值类型与格式化**：全部整数/浮点/字符类型的 `ToString`/`Parse`/`TryParse`/`MinValue`/`MaxValue`，以及 `DateTime`、`TimeSpan`、`Guid`。
- [x] **3.2 `System.String` 高频完整化**：`Split`/`Join`/`Trim`/`Replace`/`EndsWith`/`LastIndexOf`/`ToLower`/`ToUpper`/`IsNullOrEmpty`/`Compare` 与 `$""` 字符串插值。
- [x] **3.3 `System.Collections.Generic` 集合补全**：`HashSet<T>`、`Queue<T>`、`Stack<T>`、`KeyValuePair<TKey, TValue>`、`List<T>` 常用方法、`Dictionary<TKey, TValue>` 支持 `foreach`。
- [x] **3.4 基础工具**：`Random`、`Math` 等纯 C# 基础工具。

### Phase 4：操作系统与 IO 标准库
- [x] **4.1 `System.Environment`**：工作目录、环境变量、退出、TickCount64、核心数。
- [x] **4.2 `System.IO`**：`Path`、`Directory`、`File` 完整化、`MemoryStream`（ARC 自动 RAII 释放）。
- [x] **4.3 `System.Diagnostics`**：`Stopwatch`、`Process`、`Debug.Assert`。

### Phase 5：并发与网络标准库
- [x] **5.1 `System.Threading`**：`Thread`、`Interlocked`、`Lock` + `EnterScope()`（Win32 `CreateThread` / `SRWLOCK` / 原子操作）。
- [x] **5.2 `System.Net.Sockets`**：`TcpListener`、`TcpClient`（Win32 Winsock2 按需链接 `ws2_32.dll`，ARC 自动 RAII 释放句柄）。

### Phase 6：性能优化与工程交付
- [x] **6.1 逃逸分析（Escape Analysis）**：闭世界过程间逃逸分析，局部不逃逸 `class`（含循环重用与 `IDisposable`）自动降级栈分配 `alloca`。
- [x] **6.2 `ILLVM.Sdk` 独立打包**（`sdk/ILLVM.Sdk/` + `tools/pack_sdk.ps1 -SmokeTest`）。
- [x] **6.3 跨平台零 CRT PAL（Linux `runtime/src/pal/linux/` `x86_64`/`aarch64` + macOS `runtime/src/pal/macos/` `arm64`）**。
