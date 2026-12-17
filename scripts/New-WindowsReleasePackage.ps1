[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $PublishDirectory,

    [Parameter(Mandatory = $true)]
    [string] $OutputDirectory,

    [Parameter(Mandatory = $true)]
    [string] $DistributionReadmePath,

    [Parameter(Mandatory = $true)]
    [ValidateSet("tag", "branch")]
    [string] $RefType,

    [Parameter(Mandatory = $true)]
    [string] $RefName,

    [Parameter(Mandatory = $true)]
    [string] $RunNumber
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$publishPath = (Resolve-Path -LiteralPath $PublishDirectory).Path
$readmePath = (Resolve-Path -LiteralPath $DistributionReadmePath).Path

$executable = Join-Path $publishPath "TheEndOfWandering.Wpf.exe"
if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
    throw "The WPF executable is missing from the publish directory."
}

$tessdataPath = Join-Path $publishPath "tessdata"
if (-not (Test-Path -LiteralPath $tessdataPath -PathType Container)) {
    throw "The OCR tessdata directory is missing from the publish directory."
}
$trainedData = @(Get-ChildItem -LiteralPath $tessdataPath -Filter "*.traineddata" -File)
if ($trainedData.Count -eq 0) {
    throw "No OCR traineddata files were found in the publish directory."
}

if ($RefType -eq "tag") {
    $version = $RefName
    if ($version -notmatch '^v[0-9]+\.[0-9]+\.[0-9]+([.-][0-9A-Za-z.-]+)?$') {
        throw "Release tag must use a version such as v1.2.3."
    }
}
else {
    $version = "manual-$RunNumber"
}

if (-not (Test-Path -LiteralPath $OutputDirectory -PathType Container)) {
    New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
}
$outputPath = (Resolve-Path -LiteralPath $OutputDirectory).Path

Copy-Item -LiteralPath $readmePath -Destination (Join-Path $publishPath "README.txt") -Force

$archiveName = "The-End-of-Wandering-$version-win-x64.zip"
$archivePath = Join-Path $outputPath $archiveName
$checksumPath = "$archivePath.sha256"

if (Test-Path -LiteralPath $archivePath) {
    Remove-Item -LiteralPath $archivePath -Force
}
if (Test-Path -LiteralPath $checksumPath) {
    Remove-Item -LiteralPath $checksumPath -Force
}

Compress-Archive -Path (Join-Path $publishPath "*") -DestinationPath $archivePath -CompressionLevel Optimal

Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [System.IO.Compression.ZipFile]::OpenRead($archivePath)
try {
    $entries = @($zip.Entries | ForEach-Object { $_.FullName })
    foreach ($requiredEntry in @("TheEndOfWandering.Wpf.exe", "README.txt")) {
        if ($entries -notcontains $requiredEntry) {
            throw "The release ZIP is missing required entry: $requiredEntry"
        }
    }
    if (-not ($entries | Where-Object { $_ -match '^tessdata/.+\.traineddata = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash
"$($actualHash.ToLowerInvariant())  $archiveName" | Set-Content -LiteralPath $checksumPath -Encoding ascii

$checksumText = (Get-Content -LiteralPath $checksumPath -Raw).Trim()
if ($checksumText.Length -lt 64) {
    throw "The generated SHA-256 sidecar is too short."
}
$expectedHash = $checksumText.Substring(0, 64)
try {
    [void][Convert]::FromHexString($expectedHash)
}
catch {
    throw "The generated SHA-256 sidecar has an invalid hash."
}

if (-not [string]::Equals($actualHash, $expectedHash, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "Package SHA-256 verification failed."
}

[pscustomobject]@{
    PackagePath = $archivePath
    ChecksumPath = $checksumPath
    Version = $version
}
 })) {
        throw "The release ZIP does not contain OCR traineddata files."
    }
}
finally {
    $zip.Dispose()
}

$actualHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash
"$($actualHash.ToLowerInvariant())  $archiveName" | Set-Content -LiteralPath $checksumPath -Encoding ascii

$expectedHash = (Get-Content -LiteralPath $checksumPath -Raw).Trim().Split(
    [char[]]@(' ', "`t", "`r", "`n"),
    [System.StringSplitOptions]::RemoveEmptyEntries
)[0]

if (-not [string]::Equals($actualHash, $expectedHash, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "Package SHA-256 verification failed."
}

[pscustomobject]@{
    PackagePath = $archivePath
    ChecksumPath = $checksumPath
    Version = $version
}
