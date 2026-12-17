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
    [ValidatePattern('^[0-9]+$')]
    [string] $RunNumber
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$publishPath = (Resolve-Path -LiteralPath $PublishDirectory).Path
$readmePath = (Resolve-Path -LiteralPath $DistributionReadmePath).Path

$executablePath = Join-Path $publishPath "TheEndOfWandering.Wpf.exe"
if (-not (Test-Path -LiteralPath $executablePath -PathType Leaf)) {
    throw "The WPF executable is missing from the publish directory."
}

$tessdataPath = Join-Path $publishPath "tessdata"
if (-not (Test-Path -LiteralPath $tessdataPath -PathType Container)) {
    throw "The OCR tessdata directory is missing from the publish directory."
}

$trainedDataFiles = @(Get-ChildItem -LiteralPath $tessdataPath -Filter "*.traineddata" -File)
if ($trainedDataFiles.Count -eq 0) {
    throw "No OCR traineddata files were found in the publish directory."
}

if ($RefType -eq "tag") {
    $version = $RefName
    $semVerPattern = '^v(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(?:-((?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*)(?:\.(?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*))*))?(?:\+([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?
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

$publishFullPath = [System.IO.Path]::GetFullPath($publishPath).TrimEnd([System.IO.Path]::DirectorySeparatorChar)
$outputFullPath = [System.IO.Path]::GetFullPath($outputPath).TrimEnd([System.IO.Path]::DirectorySeparatorChar)
$outputInsidePublish = $outputFullPath.StartsWith(
    $publishFullPath + [System.IO.Path]::DirectorySeparatorChar,
    [System.StringComparison]::OrdinalIgnoreCase
)
if ([string]::Equals($publishFullPath, $outputFullPath, [System.StringComparison]::OrdinalIgnoreCase) -or $outputInsidePublish) {
    throw "The package output directory must be outside the publish directory."
}

$archiveName = "The-End-of-Wandering-$version-win-x64.zip"
$archivePath = Join-Path $outputPath $archiveName
$checksumPath = "$archivePath.sha256"

foreach ($existingPath in @($archivePath, $checksumPath)) {
    if (Test-Path -LiteralPath $existingPath) {
        Remove-Item -LiteralPath $existingPath -Force
    }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$stagingPath = Join-Path ([System.IO.Path]::GetTempPath()) ("TheEndOfWandering-release-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $stagingPath -Force | Out-Null

try {
    foreach ($directory in [System.IO.Directory]::GetDirectories($publishPath, "*", [System.IO.SearchOption]::AllDirectories)) {
        $relativeDirectory = [System.IO.Path]::GetRelativePath($publishPath, $directory)
        [System.IO.Directory]::CreateDirectory((Join-Path $stagingPath $relativeDirectory)) | Out-Null
    }

    foreach ($file in [System.IO.Directory]::GetFiles($publishPath, "*", [System.IO.SearchOption]::AllDirectories)) {
        $relativeFile = [System.IO.Path]::GetRelativePath($publishPath, $file)
        $stagedFile = Join-Path $stagingPath $relativeFile
        [System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($stagedFile)) | Out-Null
        [System.IO.File]::Copy($file, $stagedFile, $true)
    }

    [System.IO.File]::Copy($readmePath, (Join-Path $stagingPath "README.txt"), $true)
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $stagingPath,
        $archivePath,
        [System.IO.Compression.CompressionLevel]::Optimal,
        $false
    )

    $zip = [System.IO.Compression.ZipFile]::OpenRead($archivePath)
    try {
        $entries = @($zip.Entries | ForEach-Object { $_.FullName })

        foreach ($requiredEntry in @("TheEndOfWandering.Wpf.exe", "README.txt")) {
            if ($entries -notcontains $requiredEntry) {
                throw "The release ZIP is missing required entry: $requiredEntry"
            }
        }

        $hasTrainedData = @(
            $entries | Where-Object {
                $_ -match '^tessdata/.+\.traineddata$'
            }
        ).Count -gt 0

        if (-not $hasTrainedData) {
            throw "The release ZIP does not contain OCR traineddata files."
        }
    }
    finally {
        $zip.Dispose()
    }
}
finally {
    if (Test-Path -LiteralPath $stagingPath) {
        Remove-Item -LiteralPath $stagingPath -Recurse -Force
    }
}

$actualHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToLowerInvariant()
"$actualHash  $archiveName" | Set-Content -LiteralPath $checksumPath -Encoding ascii

$checksumParts = (Get-Content -LiteralPath $checksumPath -Raw).Trim() -split '\s+', 2
if ($checksumParts.Count -ne 2 -or $checksumParts[0] -notmatch '^[A-Fa-f0-9]{64}$') {
    throw "The generated SHA-256 sidecar has an invalid format."
}

$verifiedHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash
if (-not [string]::Equals($verifiedHash, $checksumParts[0], [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "Package SHA-256 verification failed."
}

[pscustomobject]@{
    PackagePath = $archivePath
    ChecksumPath = $checksumPath
    Version = $version
}

    if ($version -notmatch $semVerPattern) {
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

$publishFullPath = [System.IO.Path]::GetFullPath($publishPath).TrimEnd([System.IO.Path]::DirectorySeparatorChar)
$outputFullPath = [System.IO.Path]::GetFullPath($outputPath).TrimEnd([System.IO.Path]::DirectorySeparatorChar)
$outputInsidePublish = $outputFullPath.StartsWith(
    $publishFullPath + [System.IO.Path]::DirectorySeparatorChar,
    [System.StringComparison]::OrdinalIgnoreCase
)
if ([string]::Equals($publishFullPath, $outputFullPath, [System.StringComparison]::OrdinalIgnoreCase) -or $outputInsidePublish) {
    throw "The package output directory must be outside the publish directory."
}

$archiveName = "The-End-of-Wandering-$version-win-x64.zip"
$archivePath = Join-Path $outputPath $archiveName
$checksumPath = "$archivePath.sha256"

foreach ($existingPath in @($archivePath, $checksumPath)) {
    if (Test-Path -LiteralPath $existingPath) {
        Remove-Item -LiteralPath $existingPath -Force
    }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$stagingPath = Join-Path ([System.IO.Path]::GetTempPath()) ("TheEndOfWandering-release-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $stagingPath -Force | Out-Null

try {
    foreach ($directory in [System.IO.Directory]::GetDirectories($publishPath, "*", [System.IO.SearchOption]::AllDirectories)) {
        $relativeDirectory = [System.IO.Path]::GetRelativePath($publishPath, $directory)
        [System.IO.Directory]::CreateDirectory((Join-Path $stagingPath $relativeDirectory)) | Out-Null
    }

    foreach ($file in [System.IO.Directory]::GetFiles($publishPath, "*", [System.IO.SearchOption]::AllDirectories)) {
        $relativeFile = [System.IO.Path]::GetRelativePath($publishPath, $file)
        $stagedFile = Join-Path $stagingPath $relativeFile
        [System.IO.Directory]::CreateDirectory([System.IO.Path]::GetDirectoryName($stagedFile)) | Out-Null
        [System.IO.File]::Copy($file, $stagedFile, $true)
    }

    [System.IO.File]::Copy($readmePath, (Join-Path $stagingPath "README.txt"), $true)
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $stagingPath,
        $archivePath,
        [System.IO.Compression.CompressionLevel]::Optimal,
        $false
    )

    $zip = [System.IO.Compression.ZipFile]::OpenRead($archivePath)
    try {
        $entries = @($zip.Entries | ForEach-Object { $_.FullName })

        foreach ($requiredEntry in @("TheEndOfWandering.Wpf.exe", "README.txt")) {
            if ($entries -notcontains $requiredEntry) {
                throw "The release ZIP is missing required entry: $requiredEntry"
            }
        }

        $hasTrainedData = @(
            $entries | Where-Object {
                $_ -match '^tessdata/.+\.traineddata$'
            }
        ).Count -gt 0

        if (-not $hasTrainedData) {
            throw "The release ZIP does not contain OCR traineddata files."
        }
    }
    finally {
        $zip.Dispose()
    }
}
finally {
    if (Test-Path -LiteralPath $stagingPath) {
        Remove-Item -LiteralPath $stagingPath -Recurse -Force
    }
}

$actualHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash.ToLowerInvariant()
"$actualHash  $archiveName" | Set-Content -LiteralPath $checksumPath -Encoding ascii

$checksumParts = (Get-Content -LiteralPath $checksumPath -Raw).Trim() -split '\s+', 2
if ($checksumParts.Count -ne 2 -or $checksumParts[0] -notmatch '^[A-Fa-f0-9]{64}$') {
    throw "The generated SHA-256 sidecar has an invalid format."
}

$verifiedHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash
if (-not [string]::Equals($verifiedHash, $checksumParts[0], [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "Package SHA-256 verification failed."
}

[pscustomobject]@{
    PackagePath = $archivePath
    ChecksumPath = $checksumPath
    Version = $version
}
