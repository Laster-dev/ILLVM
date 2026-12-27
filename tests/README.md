# ILLVM 测试架构说明

`tests/` 目录下所有测试按职责严格分层，禁止向单文件堆叠测试代码。

## 目录结构

```text
tests/
├── ILLVM.Analyzers.Tests/        # Roslyn 静态分析器与 ARC 循环检测测试 (ILLVM010/ILLVM011)
└── ILLVM.Tests/                  # 原生 AOT 端到端测试（自动 --debug-arc 零泄漏验证）
    ├── Program.cs                # 极简自动发现与 CLI 过滤运行器（~140 行）
    ├── Framework/
    │   ├── IllvmTestAttribute.cs # 声明式测试特性 [IllvmTest("category", Name = "...", Order = ...)]
    │   └── TestHarness.cs        # 公共编译/执行/断言与 CompileAndRunArcTest 封装
    └── Suites/                   # 按子系统领域拆分的独立测试套件
        ├── RuntimeAndArcTests.cs       # [runtime]     ARC/CWSO、PAL、诊断、线程本地缓存
        ├── CompilerAndLanguageTests.cs # [compiler]    IL->IR、EH、逃逸分析、SIMD、泛型数学、分片编译
        ├── CoreTypesAndTextTests.cs    # [text]        Console、Math、String、Unicode、Date/Time、Json
        ├── CollectionsAndLinqTests.cs  # [collections] 泛型集合、Buffers、Base64、LINQ
        ├── IoAndCompressionTests.cs    # [io]          Stream、FileSystem、Channel、Vectors、压缩
        ├── ThreadingAndAsyncTests.cs   # [async]       Thread/Lock、Task/ValueTask、IOCP 异步
        ├── NetworkingAndHttpTests.cs   # [net]         Socket、TLS、HTTP/1.1+2+3、WebSocket、Gate3
        ├── CryptographyTests.cs        # [crypto]      CNG/CSP、ASN.1、X.509、X25519、PQC (ML-KEM/ML-DSA/SLH-DSA)
        └── BclParityWavesTests.cs      # [bcl]         BCL 综合回归波次
```

## 常用命令

```powershell
# 列出所有已注册测试（按分类分组）
dotnet run --project tests/ILLVM.Tests -c Release -- --list

# 单独运行某个测试（按测试名/类名模糊匹配，加 --no-build 秒级启动）
dotnet run --project tests/ILLVM.Tests -c Release -- --no-build -f GenericMath
dotnet run --project tests/ILLVM.Tests -c Release -- --no-build -f StageB

# 按分类运行（支持逗号分隔多分类）
dotnet run --project tests/ILLVM.Tests -c Release -- --no-build -c crypto
dotnet run --project tests/ILLVM.Tests -c Release -- --no-build -c net,compiler

# 运行全量端到端测试
dotnet run --project tests/ILLVM.Tests -c Release

# 运行 Gate3 真实子系统专项测试
dotnet run --project tests/ILLVM.Tests -c Release -- --focus http
```

## 新增测试规范

1. 在 `tests/ILLVM.Tests/Suites/` 下选择对应领域文件（或新建领域文件），添加 `public static void TestXxx()` 并标注 `[IllvmTest("<category>", Name = "Xxx", Order = ...)]`。
2. 优先复用 `TestHarness.CompileAndRunArcTest(...)`，**不要**修改 `Program.cs` 或新增 `--only-*` 硬编码开关。
