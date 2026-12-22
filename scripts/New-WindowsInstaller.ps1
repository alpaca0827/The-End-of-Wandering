[CmdletBinding()]
param(
    [string] $Version,
    [string] $PublishDirectory,
    [string] $OutputDirectory,
    [string] $IconPath,
    [switch] $SkipPublish,
    [switch] $SkipToolRestore
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml] $project = Get-Content -LiteralPath (Join-Path $repoRoot "src\TheEndOfWandering.Wpf\TheEndOfWandering.Wpf.csproj") -Raw
    $versionElement = $project.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1
    if (-not $versionElement) {
        throw "The WPF project does not define a Version property."
    }
    $Version = $versionElement.Version
}
if ([string]::IsNullOrWhiteSpace($PublishDirectory)) {
    $PublishDirectory = Join-Path $repoRoot "artifacts\publish"
}
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $repoRoot "artifacts\installer"
}
if ([string]::IsNullOrWhiteSpace($IconPath)) {
    $IconPath = Join-Path $repoRoot "src\TheEndOfWandering.Wpf\Assets\app.ico"
}

function Resolve-FullPath([string] $Path, [string] $BaseDirectory) {
    if ([System.IO.Path]::IsPathRooted($Path)) {
        return [System.IO.Path]::GetFullPath($Path)
    }
    return [System.IO.Path]::GetFullPath((Join-Path $BaseDirectory $Path))
}

$PublishDirectory = Resolve-FullPath $PublishDirectory $repoRoot
$OutputDirectory = Resolve-FullPath $OutputDirectory $repoRoot
$IconPath = Resolve-FullPath $IconPath $repoRoot

# MSI ProductVersion only supports numeric major.minor.build (255.255.65535).
if ($Version -notmatch '^(\d{1,3})\.(\d{1,3})\.(\d{1,5})$') {
    throw "Installer version must be numeric major.minor.build (for example 1.2.3): '$Version'"
}
$parts = $Version.Split('.') | ForEach-Object { [int] $_ }
if ($parts[0] -gt 255 -or $parts[1] -gt 255 -or $parts[2] -gt 65535) {
    throw "Installer version is outside the MSI range (255.255.65535): '$Version'"
}

if (-not (Test-Path -LiteralPath $IconPath -PathType Leaf)) {
    throw "Application icon is missing: $IconPath"
}

if (-not $SkipPublish) {
    dotnet publish (Join-Path $repoRoot "src\TheEndOfWandering.Wpf\TheEndOfWandering.Wpf.csproj") `
        --configuration Release --runtime win-x64 --self-contained true --output $PublishDirectory
    if ($LASTEXITCODE -ne 0) {
        throw "The self-contained publish failed with exit code $LASTEXITCODE."
    }
}

$executable = Join-Path $PublishDirectory "TheEndOfWandering.Wpf.exe"
if (-not (Test-Path -LiteralPath $executable -PathType Leaf)) {
    throw "WPF executable is missing from the publish output: $executable"
}

if (-not $SkipToolRestore) {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) {
        throw "Restoring the WiX dotnet tool failed with exit code $LASTEXITCODE."
    }
}

New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
$installerPath = Join-Path $OutputDirectory "TheEndOfWandering-$Version.msi"
$wxsPath = Join-Path $repoRoot "installer\Product.wxs"

dotnet wix build $wxsPath `
    -d "PublishDir=$PublishDirectory" `
    -d "Version=$Version" `
    -d "IconPath=$IconPath" `
    -o $installerPath
if ($LASTEXITCODE -ne 0) {
    throw "The installer build failed with exit code $LASTEXITCODE."
}

$installer = Get-Item -LiteralPath $installerPath
if ($installer.Length -le 0) {
    throw "The installer was created but is empty: $installerPath"
}

Write-Host "Created installer: $($installer.FullName) ($([math]::Round($installer.Length / 1MB, 1)) MB)"

[pscustomobject]@{
    InstallerPath = $installer.FullName
    Version = $Version
    SizeBytes = $installer.Length
}
