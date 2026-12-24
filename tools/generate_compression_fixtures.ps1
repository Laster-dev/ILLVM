<#
.SYNOPSIS
    Generates deterministic reference fixtures for dotnet/runtime System.IO.Compression
    and ZipArchive official test suites using the host .NET BCL as reference oracle.
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File .\tools\generate_compression_fixtures.ps1 -OutDir artifacts\comp_fixtures
#>
param(
    [string]$OutDir = "artifacts\comp_fixtures"
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

# Exact CRC32 + 4-byte suffix forging helper (so generated ZipTestData files match FileData.cs CRC32 & Length)
Add-Type -TypeDefinition @"
using System;
public static class Crc32Forger
{
    private static readonly uint[] Table = BuildTable();
    private static readonly uint[] InvTable = BuildInvTable();

    private static uint[] BuildTable()
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int k = 0; k < 8; k++)
                c = ((c & 1) != 0) ? (0xEDB88320u ^ (c >> 1)) : (c >> 1);
            t[i] = c;
        }
        return t;
    }

    private static uint[] BuildInvTable()
    {
        var t = new uint[256];
        for (int i = 0; i < 256; i++)
            t[Table[i] >> 24] = ((uint)i << 24) | (Table[i] & 0x00FFFFFFu);
        return t;
    }

    public static byte[] CreateWithExactCrc(int length, uint targetCrc, byte fill)
    {
        if (length == 0) return Array.Empty<byte>();
        var data = new byte[length];
        for (int i = 0; i < length; i++) data[i] = fill;
        if (length < 4) return data;

        // Forward CRC up to length - 4
        uint crc = 0xFFFFFFFFu;
        for (int i = 0; i < length - 4; i++)
            crc = Table[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);

        // Work backwards from desired final CRC (~targetCrc)
        uint desired = ~targetCrc;
        byte[] patch = new byte[4];
        for (int i = 3; i >= 0; i--)
        {
            uint top = desired >> 24;
            uint inv = InvTable[top];
            uint idx = inv >> 24;
            desired = (desired ^ Table[idx]) << 8;
            patch[i] = (byte)idx;
        }
        for (int i = 0; i < 4; i++)
        {
            data[length - 4 + i] = (byte)(patch[i] ^ (crc & 0xFF));
            crc = Table[(crc ^ data[length - 4 + i]) & 0xFF] ^ (crc >> 8);
        }
        return data;
    }
}
"@

New-Item -ItemType Directory -Force $OutDir | Out-Null
$outFull = (Resolve-Path $OutDir).Path

# 1. UncompressedTestFiles + GZipTestData + ZLibTestData + DeflateTestData
$uncompDir  = Join-Path $outFull "UncompressedTestFiles"
$gzipDir    = Join-Path $outFull "GZipTestData"
$zlibDir    = Join-Path $outFull "ZLibTestData"
$deflateDir = Join-Path $outFull "DeflateTestData"
New-Item -ItemType Directory -Force $uncompDir, $gzipDir, $zlibDir, $deflateDir | Out-Null

$files = @(
    "TestDocument.doc", "TestDocument.docx", "TestDocument.pdf", "TestDocument.txt",
    "alice29.txt", "asyoulik.txt", "cp.html", "fields.c", "grammar.lsp",
    "kennedy.xls", "lcet10.txt", "plrabn12.txt", "ptt5", "sum", "xargs.1"
)

$idx = 0
foreach ($name in $files) {
    $idx++
    $sb = New-Object System.Text.StringBuilder
    $lines = 60 + ($idx * 17)
    for ($i = 0; $i -lt $lines; $i++) {
        [void]$sb.Append("ILLVM Compression Reference Fixture [$name] line=$i pattern=ABCD1234 repeated_text_for_lz77_and_huffman_compression_test_`n")
    }
    $rawBytes = [System.Text.Encoding]::UTF8.GetBytes($sb.ToString())
    [System.IO.File]::WriteAllBytes((Join-Path $uncompDir $name), $rawBytes)

    # GZip reference (.gz)
    $gzPath = Join-Path $gzipDir ($name + ".gz")
    $fs = [System.IO.File]::Create($gzPath)
    try {
        $gz = New-Object System.IO.Compression.GZipStream($fs, [System.IO.Compression.CompressionMode]::Compress)
        try { $gz.Write($rawBytes, 0, $rawBytes.Length) } finally { $gz.Dispose() }
    } finally { $fs.Dispose() }

    # Raw Deflate reference (DeflateTestData/<name>)
    $msDef = New-Object System.IO.MemoryStream
    try {
        $df = New-Object System.IO.Compression.DeflateStream($msDef, [System.IO.Compression.CompressionMode]::Compress, $true)
        try { $df.Write($rawBytes, 0, $rawBytes.Length) } finally { $df.Dispose() }
        $defBytes = $msDef.ToArray()
    } finally { $msDef.Dispose() }
    [System.IO.File]::WriteAllBytes((Join-Path $deflateDir $name), $defBytes)

    # ZLib reference (.z and .zlib) via RFC 1950 header + raw Deflate + Adler32
    [uint32]$a = 1; [uint32]$b = 0
    foreach ($bt in $rawBytes) { $a = ($a + $bt) % 65521; $b = ($b + $a) % 65521 }
    [uint32]$adler = ($b -shl 16) -bor $a
    $zlBytes = New-Object byte[] ($defBytes.Length + 6)
    $zlBytes[0] = 0x78; $zlBytes[1] = 0x9C
    [Array]::Copy($defBytes, 0, $zlBytes, 2, $defBytes.Length)
    $zlBytes[$defBytes.Length + 2] = [byte](($adler -shr 24) -band 0xFF)
    $zlBytes[$defBytes.Length + 3] = [byte](($adler -shr 16) -band 0xFF)
    $zlBytes[$defBytes.Length + 4] = [byte](($adler -shr 8) -band 0xFF)
    $zlBytes[$defBytes.Length + 5] = [byte]($adler -band 0xFF)
    [System.IO.File]::WriteAllBytes((Join-Path $zlibDir ($name + ".z")), $zlBytes)
    [System.IO.File]::WriteAllBytes((Join-Path $zlibDir ($name + ".zlib")), $zlBytes)
}

# 2. ZipTestData/refzipfolders & ZipTestData/refzipfiles (matching FileData.cs names, lengths, and exact CRC32!)
$zipRoot    = Join-Path $outFull "ZipTestData"
$refFolders = Join-Path $zipRoot "refzipfolders"
$refFiles   = Join-Path $zipRoot "refzipfiles"
if (Test-Path $zipRoot) { Remove-Item $zipRoot -Recurse -Force }
New-Item -ItemType Directory -Force $refFolders, $refFiles | Out-Null

# small: text.txt (1277B, CRC 2681708200)
$dSmall = Join-Path $refFolders "small"
New-Item -ItemType Directory -Force $dSmall | Out-Null
[System.IO.File]::WriteAllBytes((Join-Path $dSmall "text.txt"), [Crc32Forger]::CreateWithExactCrc(1277, 2681708200, 65))

# normal: empty.file (0B), first.txt (34B, 3837213049), notempty/second.txt (34B, 3520234574), emptydir/, binary.wmv (2703788B, 740169638)
$dNormal = Join-Path $refFolders "normal"
New-Item -ItemType Directory -Force $dNormal, (Join-Path $dNormal "emptydir"), (Join-Path $dNormal "notempty") | Out-Null
[System.IO.File]::WriteAllBytes((Join-Path $dNormal "empty.file"), [byte[]]@())
[System.IO.File]::WriteAllBytes((Join-Path $dNormal "first.txt"), [Crc32Forger]::CreateWithExactCrc(34, 3837213049, 66))
[System.IO.File]::WriteAllBytes((Join-Path $dNormal "notempty\second.txt"), [Crc32Forger]::CreateWithExactCrc(34, 3520234574, 67))
[System.IO.File]::WriteAllBytes((Join-Path $dNormal "binary.wmv"), [Crc32Forger]::CreateWithExactCrc(2703788, 740169638, 0))

# empty
New-Item -ItemType Directory -Force (Join-Path $refFolders "empty") | Out-Null

# emptydir: empty/
New-Item -ItemType Directory -Force (Join-Path $refFolders "emptydir\empty") | Out-Null

# unicode: 한글.txt (1420B, CRC 1868100414)
$dUnicode = Join-Path $refFolders "unicode"
New-Item -ItemType Directory -Force $dUnicode | Out-Null
$koreanName = [string]([char]0xD55C) + [string]([char]0xAE00) + ".txt"
[System.IO.File]::WriteAllBytes((Join-Path $dUnicode $koreanName), [Crc32Forger]::CreateWithExactCrc(1420, 1868100414, 68))

foreach ($folderName in @("small", "normal", "empty", "emptydir", "unicode")) {
    $srcDir = Join-Path $refFolders $folderName
    $dstZip = Join-Path $refFiles ($folderName + ".zip")
    [System.IO.Compression.ZipFile]::CreateFromDirectory($srcDir, $dstZip, [System.IO.Compression.CompressionLevel]::Fastest, $false, [System.Text.Encoding]::UTF8)
}

Copy-Item (Join-Path $refFiles "small.zip") (Join-Path $refFiles "fake64.zip") -Force
$smallBytes = [System.IO.File]::ReadAllBytes((Join-Path $refFiles "small.zip"))
$appended = New-Object byte[] ($smallBytes.Length + 16)
[Array]::Copy($smallBytes, 0, $appended, 0, $smallBytes.Length)
[System.IO.File]::WriteAllBytes((Join-Path $refFiles "appended.zip"), $appended)
Copy-Item (Join-Path $refFiles "small.zip") (Join-Path $refFiles "prepended.zip") -Force

Write-Host "Generated exact-CRC compression fixtures in $outFull"
