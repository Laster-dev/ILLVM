<#
.SYNOPSIS
    Builds ILLVM Release components, packs ILLVM.Sdk NuGet package, and optionally runs an end-to-end consumer smoke test.
.EXAMPLE
    pwsh -File tools/pack_sdk.ps1
    pwsh -File tools/pack_sdk.ps1 -SmokeTest
#>
[CmdletBinding()]
param(
    [switch]$SmokeTest,
    [switch]$SkipBuild,
    [string]$Version = "0.1.0",
    [string]$OutputDir = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$repoRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $repoRoot "artifacts\packages"
}
$OutputDir = [System.IO.Path]::GetFullPath($OutputDir)

function Invoke-Checked {
    param(
        [string]$FilePath,
        [string[]]$Arguments,
        [string]$WorkingDirectory = $repoRoot
    )
    Write-Host ">> $FilePath $($Arguments -join ' ')" -ForegroundColor Cyan
    Push-Location $WorkingDirectory
    try {
        & $FilePath @Arguments
        if ($LASTEXITCODE -ne 0) {
            throw "Command failed with exit code ${LASTEXITCODE}: $FilePath $($Arguments -join ' ')"
        }
    }
    finally {
        Pop-Location
    }
}

if (-not $SkipBuild) {
    Write-Host "`n[1/3] Building ILLVM Release payload (CoreLib, Analyzers, Compiler)..." -ForegroundColor Green
    Invoke-Checked -FilePath "dotnet" -Arguments @("build", "src\ILLVM.CoreLib\ILLVM.CoreLib.csproj", "-c", "Release")
    Invoke-Checked -FilePath "dotnet" -Arguments @("build", "src\ILLVM.Analyzers\ILLVM.Analyzers.csproj", "-c", "Release")
    Invoke-Checked -FilePath "dotnet" -Arguments @("build", "src\ILLVM.Compiler\ILLVM.Compiler.csproj", "-c", "Release")
}

Write-Host "`n[2/3] Packing ILLVM.Sdk $Version -> $OutputDir" -ForegroundColor Green
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
Invoke-Checked -FilePath "dotnet" -Arguments @(
    "pack",
    "sdk\ILLVM.Sdk\ILLVM.Sdk.csproj",
    "-c", "Release",
    "-p:Version=$Version",
    "-o", $OutputDir
)

$nupkgPath = Join-Path $OutputDir "ILLVM.Sdk.$Version.nupkg"
if (-not (Test-Path $nupkgPath)) {
    throw "Expected NuGet package not found at: $nupkgPath"
}

$nupkgSizeKb = [Math]::Round((Get-Item $nupkgPath).Length / 1KB, 1)
Write-Host "[OK] Packed: $nupkgPath ($nupkgSizeKb KB)" -ForegroundColor Green

if ($SmokeTest) {
    Write-Host "`n[3/3] Running isolated consumer smoke test (<Project Sdk=`"ILLVM.Sdk/$Version`">)..." -ForegroundColor Green
    $smokeId = [Guid]::NewGuid().ToString("N").Substring(0, 8)
    $smokeDir = Join-Path ([System.IO.Path]::GetTempPath()) "illvm-sdk-smoke-$smokeId"
    $localNugetCache = Join-Path $smokeDir ".nuget-cache"

    New-Item -ItemType Directory -Force -Path $smokeDir | Out-Null
    New-Item -ItemType Directory -Force -Path $localNugetCache | Out-Null

    try {
        $nugetConfig = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="illvm-local" value="$OutputDir" />
  </packageSources>
  <config>
    <add key="globalPackagesFolder" value="$localNugetCache" />
  </config>
</configuration>
"@
        Set-Content -Path (Join-Path $smokeDir "NuGet.Config") -Value $nugetConfig -Encoding UTF8

        $csproj = @"
<Project Sdk="ILLVM.Sdk/$Version">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
  </PropertyGroup>
</Project>
"@
        Set-Content -Path (Join-Path $smokeDir "SmokeApp.csproj") -Value $csproj -Encoding UTF8

        $programCs = @"
using System;
using System.Collections.Generic;
using System.Runtime;

namespace SmokeApp
{
    public sealed class Box
    {
        public string Label;
        public Box(string label) { Label = label; }
    }

    public static class Program
    {
        private static int RunWorkload()
        {
            var box = new Box("ILLVM.Sdk");
            var nums = new List<int>();
            for (int i = 1; i <= 10; i++)
            {
                nums.Add(i);
            }

            int sum = 0;
            for (int i = 0; i < nums.Count; i++)
            {
                sum += nums[i];
            }

            Console.Write(box.Label);
            Console.Write(" SmokeTest OK: sum=");
            Console.WriteLine(sum);
            return sum;
        }

        public static int Main()
        {
            int sum = RunWorkload();
            long live = Arc.LiveObjectCount();
            Console.Write("LiveAfterScope=");
            Console.WriteLine(live);
            return (sum == 55 && live == 0) ? 0 : 1;
        }
    }
}
"@
        Set-Content -Path (Join-Path $smokeDir "Program.cs") -Value $programCs -Encoding UTF8

        # Build in Debug so --debug-arc leak detection is active
        Invoke-Checked -FilePath "dotnet" -Arguments @("build", "SmokeApp.csproj", "-c", "Debug") -WorkingDirectory $smokeDir

        $nativeExe = Join-Path $smokeDir "bin\Debug\SmokeApp.exe"
        if (-not (Test-Path $nativeExe)) {
            throw "Expected native zero-CRT executable not found at: $nativeExe"
        }

        Write-Host ">> Running native executable: $nativeExe" -ForegroundColor Cyan
        $outputLines = & $nativeExe 2>&1
        $exitCode = $LASTEXITCODE
        $outputText = ($outputLines | ForEach-Object { $_.ToString() }) -join "`n"
        Write-Host $outputText

        if ($exitCode -ne 0) {
            throw "SmokeApp.exe exited with non-zero code: $exitCode"
        }
        if ($outputText -notmatch "ILLVM\.Sdk SmokeTest OK: sum=55") {
            throw "Unexpected SmokeApp.exe stdout. Expected 'ILLVM.Sdk SmokeTest OK: sum=55'."
        }
        if ($outputText -notmatch "LiveAfterScope=0") {
            throw "ARC leak detected inside Main scope (expected LiveAfterScope=0)."
        }
        if ($outputText -match "(?i)\bLEAK\b|leaked") {
            throw "ARC runtime reported leaked objects on process exit!"
        }

        Write-Host "[PASS] ILLVM.Sdk $Version smoke test succeeded (exit=0, expected stdout, 0 ARC leaks)." -ForegroundColor Green
    }
    finally {
        if (Test-Path $smokeDir) {
            Remove-Item -Recurse -Force -Path $smokeDir -ErrorAction SilentlyContinue
        }
    }
}
