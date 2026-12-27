<#
.SYNOPSIS
    One-click batch regression runner for dotnet/runtime official test suites on ILLVM.
.EXAMPLE
    .\tools\run_official_suites.ps1
    .\tools\run_official_suites.ps1 -Filter linq
#>
param(
    [string]$Filter = "*"
)

$ErrorActionPreference = "Continue"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

$runnerProj = "tools\ILLVM.OfficialTestRunner\ILLVM.OfficialTestRunner.csproj"
$tmpBase = "artifacts\batch_regression"
New-Item -ItemType Directory -Force $tmpBase | Out-Null

$suites = @(
    @{
        Name = "linq_batch1"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Linq\tests"
        Flags = @("--strip-enum-getvalues", "--strip-unsupported")
        Files = "UnionTests.cs,IntersectTests.cs,ZipTests.cs,ToDictionaryTests.cs,OrderByTests.cs,OrderByDescendingTests.cs,SingleTests.cs,SingleOrDefaultTests.cs,LastTests.cs,LastOrDefaultTests.cs,SequenceEqualTests.cs,ReverseTests.cs,RepeatTests.cs,EnumerableTests.cs"
        Extra = ""
    },
    @{
        Name = "linq_groupby_tolookup"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Linq\tests"
        Flags = @("--strip-enum-getvalues", "--strip-unsupported", "--strip-dynamic")
        Files = "GroupByTests.cs,ToLookupTests.cs,EnumerableTests.cs"
        Extra = ""
    },
    @{
        Name = "compression_codecs"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.IO.Compression\tests"
        Flags = @()
        Files = "DeflateEncoderDecoderTests.cs,GZipEncoderDecoderTests.cs,ZLibEncoderDecoderTests.cs,ZLibEncoderDecoderTestBase.cs"
        Extra = "third_party\dotnet-runtime\src\libraries\Common\tests\System\IO\Compression\EncoderDecoderTestBase.cs"
    },
    @{
        Name = "stj_element_write"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Text.Json\tests\System.Text.Json.Tests"
        Flags = @("--strip-newtonsoft")
        Files = "JsonElementWriteTests.cs,JsonTestHelper.cs,BufferFactory.cs,BufferSegment.cs,FixedSizedBufferWriter.cs,InvalidBufferWriter.cs,TestCaseType.cs"
        Extra = ""
    },
    @{
        Name = "stj_element_parse"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Text.Json\tests\System.Text.Json.Tests"
        Flags = @("--strip-newtonsoft", "--strip-enum-getvalues")
        Files = "JsonElementParseTests.cs,JsonDateTimeTestData.cs,JsonGuidTestData.cs,JsonBase64TestData.cs,JsonTestHelper.cs,BufferFactory.cs,BufferSegment.cs,FixedSizedBufferWriter.cs,InvalidBufferWriter.cs,TestCaseType.cs"
        Extra = ""
    },
    @{
        Name = "stj_node"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Text.Json\tests\System.Text.Json.Tests\JsonNode"
        Flags = @("--strip-newtonsoft")
        Files = "Common.cs,JsonArrayTests.cs,JsonNodeOperatorTests.cs,JsonNodeTests.cs,ParentPathRootTests.cs,ToStringTests.cs"
        Extra = "third_party\dotnet-runtime\src\libraries\System.Text.Json\tests\System.Text.Json.Tests\JsonTestHelper.cs,third_party\dotnet-runtime\src\libraries\System.Text.Json\tests\System.Text.Json.Tests\BufferFactory.cs,third_party\dotnet-runtime\src\libraries\System.Text.Json\tests\System.Text.Json.Tests\BufferSegment.cs,third_party\dotnet-runtime\src\libraries\System.Text.Json\tests\System.Text.Json.Tests\FixedSizedBufferWriter.cs,third_party\dotnet-runtime\src\libraries\System.Text.Json\tests\System.Text.Json.Tests\InvalidBufferWriter.cs,third_party\dotnet-runtime\src\libraries\System.Text.Json\tests\System.Text.Json.Tests\TestCaseType.cs"
    },
    @{
        Name = "stj_writer"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Text.Json\tests\System.Text.Json.Tests"
        Flags = @("--strip-newtonsoft", "--strip-enum-getvalues")
        Files = "Utf8JsonWriterTests.cs,Utf8JsonWriterTests.Values.StringSegment.cs,Utf8JsonWriterTests.WriteRaw.cs,JsonDateTimeTestData.cs,JsonGuidTestData.cs,JsonBase64TestData.cs,JsonTestHelper.cs,BufferFactory.cs,BufferSegment.cs,FixedSizedBufferWriter.cs,InvalidBufferWriter.cs,TestCaseType.cs"
        Extra = ""
    },
    @{
        Name = "stj_document"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Text.Json\tests\System.Text.Json.Tests"
        Flags = @("--strip-newtonsoft", "--strip-enum-getvalues")
        Files = "JsonDocumentTests.cs,JsonTestHelper.cs,BufferFactory.cs,BufferSegment.cs,FixedSizedBufferWriter.cs,InvalidBufferWriter.cs,TestCaseType.cs"
        Extra = ""
    },
    @{
        Name = "stj_reader_all"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Text.Json\tests\System.Text.Json.Tests"
        Flags = @("--strip-newtonsoft", "--strip-enum-getvalues")
        Files = "Utf8JsonReaderTests.cs,Utf8JsonReaderTests.MultiSegment.cs,Utf8JsonReaderTests.TryGet.cs,Utf8JsonReaderTests.TryGet.Date.cs,Utf8JsonReaderTests.ValueTextEquals.cs,JsonDateTimeTestData.cs,JsonGuidTestData.cs,JsonBase64TestData.cs,JsonTestHelper.cs,BufferFactory.cs,BufferSegment.cs,FixedSizedBufferWriter.cs,InvalidBufferWriter.cs,TestCaseType.cs"
        Extra = ""
    },
    @{
        Name = "stj_prop_clone"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Text.Json\tests\System.Text.Json.Tests"
        Flags = @("--strip-newtonsoft", "--strip-enum-getvalues")
        Files = "JsonPropertyTests.cs,JsonElementCloneTests.cs,JsonTestHelper.cs,BufferFactory.cs,BufferSegment.cs,FixedSizedBufferWriter.cs,InvalidBufferWriter.cs,TestCaseType.cs"
        Extra = ""
    },
    @{
        Name = "vectors_v2"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Numerics.Vectors\tests"
        Flags = @("--fix-unsafe")
        Files = "Vector2Tests.cs,MathHelper.cs"
        Extra = "third_party\dotnet-runtime\src\libraries\Common\tests\System\GenericMathTestMemberData.cs"
    },
    @{
        Name = "vectors_generic_unsup"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Numerics.Vectors\tests"
        Flags = @("--strip-dynamic")
        Files = "GenericVectorUnsupportedTests.cs"
        Extra = ""
    },
    @{
        Name = "vectors_v3"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Numerics.Vectors\tests"
        Flags = @("--fix-unsafe")
        Files = "Vector3Tests.cs,MathHelper.cs"
        Extra = "third_party\dotnet-runtime\src\libraries\Common\tests\System\GenericMathTestMemberData.cs"
    },
    @{
        Name = "vectors_v4"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Numerics.Vectors\tests"
        Flags = @("--fix-unsafe")
        Files = "Vector4Tests.cs,MathHelper.cs"
        Extra = "third_party\dotnet-runtime\src\libraries\Common\tests\System\GenericMathTestMemberData.cs"
    },
    @{
        Name = "matrix3x2"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Numerics.Vectors\tests"
        Flags = @("--fix-unsafe")
        Files = "Matrix3x2Tests.cs,MathHelper.cs"
        Extra = "third_party\dotnet-runtime\src\libraries\Common\tests\System\GenericMathTestMemberData.cs"
    },
    @{
        Name = "plane_quaternion"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Numerics.Vectors\tests"
        Flags = @("--fix-unsafe")
        Files = "PlaneTests.cs,QuaternionTests.cs,MathHelper.cs"
        Extra = "third_party\dotnet-runtime\src\libraries\Common\tests\System\GenericMathTestMemberData.cs"
    }
)

$results = @()
foreach ($s in $suites) {
    if ($s.Name -notlike $Filter) { continue }
    $outDir = Join-Path $tmpBase $s.Name
    Write-Host "=== Running suite: $($s.Name) ===" -ForegroundColor Cyan
    $cliArgs = @("run", "--project", $runnerProj, "-c", "Release", "--no-build", "--")
    $cliArgs += $s.Flags
    $cliArgs += @("--suite-dir", $s.SuiteDir, "--out-dir", $outDir, "--files", $s.Files)
    if ($s.Extra) { $cliArgs += @("--extra-files", $s.Extra) }

    $output = & dotnet @cliArgs 2>&1
    $summary = ($output | Select-String -Pattern "OFFICIAL_SUMMARY:" | Select-Object -Last 1)
    $summaryText = if ($summary) { $summary.Line } else { "NO_SUMMARY (exit=$LASTEXITCODE)" }
    Write-Host "  $summaryText" -ForegroundColor $(if ($summaryText -match "failed=0") { "Green" } else { "Yellow" })
    $results += [PSCustomObject]@{ Suite = $s.Name; Summary = $summaryText }
}

Write-Host "`n=== Batch Regression Summary ===" -ForegroundColor Cyan
$results | Format-Table -AutoSize
Remove-Item $tmpBase -Recurse -Force -ErrorAction SilentlyContinue
