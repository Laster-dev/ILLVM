# ILLVM.Sdk

Standalone MSBuild SDK NuGet package for **ILLVM** — a Zero-GC (ARC), Zero-CRT, LLVM AOT native C# toolchain and runtime aligned with standard .NET namespaces and APIs.

## Quick Start

1. Configure a NuGet source containing `ILLVM.Sdk.0.1.0.nupkg` (for local development, create a `NuGet.Config` next to your project):

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <add key="illvm-local" value="path/to/artifacts/packages" />
  </packageSources>
</configuration>
```

2. Create a C# project using `ILLVM.Sdk`:

```xml
<Project Sdk="ILLVM.Sdk/0.1.0">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
</Project>
```

3. Build and run:

```bash
dotnet build -c Release
```

`ILLVM.Sdk` automatically:
- Configures `<NoStdLib>true</NoStdLib>` and `<DisableImplicitFrameworkReferences>true</DisableImplicitFrameworkReferences>`
- References the bundled `ILLVM.CoreLib.dll` (Zero-GC ARC standard library)
- Attaches `ILLVM.Analyzers.dll` for real-time Roslyn diagnostics in your IDE and build
- Bundles `ILLVM.natvis` for Visual Studio debugging of ARC objects, strings, and arrays
- Compiles `OutputType=Exe` projects into Zero-CRT native binaries using the bundled `illvm` compiler and C runtime sources

## MSBuild Properties

| Property | Default | Description |
| --- | --- | --- |
| `IllvmTarget` | `win-x64` | Target RID (`win-x64`, `linux-x64`, `linux-arm64`, `osx-arm64`) |
| `IllvmDebugArc` | `true` in `Debug` | Enable ARC leak detection (`--debug-arc`) |
| `IllvmDebugInfo` | `true` in `Debug` | Emit debug info (`--debug`) |
| `IllvmLto` | *(auto)* | LTO mode (`none`, `thin`) |
| `IllvmNoCache` | `false` | Disable incremental native object cache (`--no-cache`) |
| `IllvmCacheDir` | *(default)* | Custom native object cache directory (`--cache-dir`) |
| `IllvmNoBoxing` | `false` | Forbid value-type boxing (`--no-boxing`) |
| `IllvmNativeOutput` | `$(TargetDir)$(AssemblyName)[.exe]` | Custom native output binary path |
| `IllvmDisableCoreLib` | `false` | Opt out of automatic `ILLVM.CoreLib.dll` reference |
| `IllvmDisableAnalyzer` | `false` | Opt out of automatic `ILLVM.Analyzers.dll` attachment |
| `IllvmCompilerExe` | Bundled `illvm.exe` | Override path to the `illvm` compiler executable |
| `IllvmRuntimeDir` | Bundled `runtime/` | Override path to the Zero-CRT C runtime directory |

## Prerequisites

- .NET SDK (for MSBuild / Roslyn)
- LLVM Clang (`clang`) and LLD (`lld-link` / `ld.lld` / `ld64.lld`) installed on the host machine
