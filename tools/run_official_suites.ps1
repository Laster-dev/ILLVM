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
    },
    @{
        Name = "matrix4x4"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Numerics.Vectors\tests"
        Flags = @("--fix-unsafe")
        Files = "Matrix4x4Tests.cs,MathHelper.cs"
        Extra = "third_party\dotnet-runtime\src\libraries\Common\tests\System\GenericMathTestMemberData.cs"
    },
    @{
        Name = "structural_comparisons"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Collections\tests"
        Flags = @()
        Files = "StructuralComparisonsTests.cs"
        Extra = ""
    },
    @{
        Name = "collection_extensions"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Collections\tests\Generic"
        Flags = @()
        Files = "CollectionExtensionsTests.cs"
        Extra = "third_party\dotnet-runtime\src\libraries\Common\tests\System\Collections\CollectionAsserts.cs"
    },
    @{
        Name = "zlib_options"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.IO.Compression\tests"
        Flags = @()
        Files = "ZLibCompressionOptionsUnitTests.cs"
        Extra = ""
    },
    @{
        Name = "zstd_codecs"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.IO.Compression\tests\Zstandard"
        Flags = @()
        Files = "ZstandardEncoderDecoderTests.cs,ZstandardTestUtils.cs"
        Extra = "third_party\dotnet-runtime\src\libraries\Common\tests\System\IO\Compression\EncoderDecoderTestBase.cs"
    },
    @{
        Name = "deflate_stream"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.IO.Compression\tests"
        Flags = @("--strip-apm")
        Files = "CompressionStreamUnitTests.Deflate.cs,Utilities\ClampedReadStream.cs,Utilities\StripHeaderAndFooter.cs"
        Extra = "third_party\dotnet-runtime\src\libraries\Common\tests\System\IO\Compression\CompressionStreamUnitTestBase.cs,third_party\dotnet-runtime\src\libraries\Common\tests\System\IO\Compression\CompressionStreamTestBase.cs,third_party\dotnet-runtime\src\libraries\Common\tests\System\IO\Compression\StreamHelpers.cs,third_party\dotnet-runtime\src\libraries\Common\tests\System\IO\Compression\LocalMemoryStream.cs,third_party\dotnet-runtime\src\libraries\Common\tests\System\IO\Compression\FileData.cs,third_party\dotnet-runtime\src\libraries\Common\tests\System\IO\Compression\CRC.cs"
        CompressionFixtures = $true
    },
    @{
        Name = "zlib_stream"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.IO.Compression\tests"
        Flags = @("--strip-apm")
        Files = "CompressionStreamUnitTests.ZLib.cs,Utilities\ClampedReadStream.cs,Utilities\StripHeaderAndFooter.cs"
        Extra = "third_party\dotnet-runtime\src\libraries\Common\tests\System\IO\Compression\CompressionStreamUnitTestBase.cs,third_party\dotnet-runtime\src\libraries\Common\tests\System\IO\Compression\CompressionStreamTestBase.cs,third_party\dotnet-runtime\src\libraries\Common\tests\System\IO\Compression\StreamHelpers.cs,third_party\dotnet-runtime\src\libraries\Common\tests\System\IO\Compression\LocalMemoryStream.cs,third_party\dotnet-runtime\src\libraries\Common\tests\System\IO\Compression\FileData.cs,third_party\dotnet-runtime\src\libraries\Common\tests\System\IO\Compression\CRC.cs"
        CompressionFixtures = $true
    },
    @{
        Name = "bitarray_getset"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Collections\tests\BitArray"
        Flags = @("--strip-unsupported")
        Files = "BitArray_GetSetTests.cs"
        Extra = ""
    },
    @{
        Name = "bitarray_ops"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Collections\tests\BitArray"
        Flags = @("--strip-unsupported")
        Files = "BitArray_OperatorsTests.cs"
        Extra = ""
    },
    @{
        Name = "comparers_ref"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Collections\tests\Generic\Comparers"
        Flags = @("--strip-unsupported")
        Files = "ReferenceEqualityComparer.Tests.cs"
        Extra = ""
    },
    @{
        Name = "priorityqueue_dijkstra"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Collections\tests\Generic\PriorityQueue"
        Flags = @("--strip-unsupported")
        Files = "PriorityQueue.Tests.Dijkstra.cs"
        Extra = ""
    },
    @{
        Name = "priorityqueue_props"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Collections\tests\Generic\PriorityQueue"
        Flags = @("--strip-unsupported")
        Files = "PriorityQueue.PropertyTests.cs"
        Extra = ""
    },
    @{
        Name = "linq_aggregates_quantifiers"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Linq\tests"
        Flags = @("--strip-enum-getvalues", "--strip-unsupported")
        Files = "AggregateTests.cs,AllTests.cs,AnyTests.cs,EnumerableTests.cs"
        Extra = ""
    },
    @{
        Name = "linq_element_access"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Linq\tests"
        Flags = @("--strip-enum-getvalues", "--strip-unsupported")
        Files = "FirstTests.cs,FirstOrDefaultTests.cs,ElementAtTests.cs,DefaultIfEmptyTests.cs,EnumerableTests.cs"
        Extra = ""
    },
    @{
        Name = "linq_concat_append"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Linq\tests"
        Flags = @("--strip-enum-getvalues", "--strip-unsupported")
        Files = "ConcatTests.cs,AppendPrependTests.cs,EnumerableTests.cs"
        Extra = ""
    },
    @{
        Name = "linq_setops_join"
        SuiteDir = "third_party\dotnet-runtime\src\libraries\System.Linq\tests"
        Flags = @("--strip-enum-getvalues", "--strip-unsupported")
        Files = "DistinctTests.cs,ExceptTests.cs,JoinTests.cs,EnumerableTests.cs"
        Extra = ""
    }
)

$runnerProjAbs = Join-Path $root $runnerProj
$results = @()
foreach ($s in $suites) {
    if ($s.Name -notlike $Filter) { continue }
    $outDir = Join-Path $root (Join-Path $tmpBase $s.Name)
    $suiteDirAbs = Join-Path $root $s.SuiteDir
    $extraAbs = if ($s.Extra) {
        (($s.Extra -split ',') | ForEach-Object { Join-Path $root $_ }) -join ','
    } else { "" }

    Write-Host "=== Running suite: $($s.Name) ===" -ForegroundColor Cyan
    if ($s.CompressionFixtures) {
        New-Item -ItemType Directory -Force $outDir | Out-Null
        & pwsh -File (Join-Path $root "tools\generate_compression_fixtures.ps1") -OutDir $outDir | Out-Null
    }

    $cliArgs = @("run", "--project", $runnerProjAbs, "-c", "Release", "--no-build", "--")
    $cliArgs += $s.Flags
    $cliArgs += @("--suite-dir", $suiteDirAbs, "--out-dir", $outDir, "--files", $s.Files)
    if ($extraAbs) { $cliArgs += @("--extra-files", $extraAbs) }

    if ($s.CompressionFixtures) { Push-Location $outDir }
    try {
        $output = & dotnet @cliArgs 2>&1
    } finally {
        if ($s.CompressionFixtures) { Pop-Location }
    }
    $summary = ($output | Select-String -Pattern "OFFICIAL_SUMMARY:" | Select-Object -Last 1)
    $summaryText = if ($summary) { $summary.Line } else { "NO_SUMMARY (exit=$LASTEXITCODE)" }
    Write-Host "  $summaryText" -ForegroundColor $(if ($summaryText -match "failed=0") { "Green" } else { "Yellow" })
    $results += [PSCustomObject]@{ Suite = $s.Name; Summary = $summaryText }
}

Write-Host "`n=== Batch Regression Summary ===" -ForegroundColor Cyan
$results | Format-Table -AutoSize
Remove-Item $tmpBase -Recurse -Force -ErrorAction SilentlyContinue
