[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$Version,

    [string]$Repository = "tomcoolpxl/CoolWSL",

    [string]$PackageIdentifier = "tomcoolpxl.CoolWSL",

    [string]$PackageName = "CoolWSL",

    [string]$Publisher = "CoolWSL",

    [string]$Author,

    [string]$PackageLocale = "en-US",

    [string]$License = "MIT",

    [string]$ShortDescription = "Desktop app for managing WSL distros and diagnostics on Windows 11.",

    [string]$Description = "CoolWSL is a Windows 11 desktop app for inspecting WSL distro state, viewing diagnostics and logs, and performing common WSL management tasks without memorizing command flags.",

    [string[]]$PackageDependencies = @('Microsoft.DotNet.Runtime.10'),

    [string]$RuntimeIdentifier = "win-x64",

    [string]$InstallerPath,

    [string]$ChecksumsFile,

    [string]$OutputDirectory = "artifacts/winget"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$bundleUpgradeCode = '{E9B5E2F3-1A35-4E3F-A03C-95E6F4C6D8BF}'

function Resolve-RepoPath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path
    )

    if ([System.IO.Path]::IsPathRooted($Path)) {
        return [System.IO.Path]::GetFullPath($Path)
    }

    return [System.IO.Path]::GetFullPath((Join-Path $repoRoot $Path))
}

function Get-StableSemanticVersion {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Value
    )

    $match = [regex]::Match(
        $Value,
        '^(?<major>0|[1-9]\d*)\.(?<minor>0|[1-9]\d*)\.(?<patch>0|[1-9]\d*)$')

    if (-not $match.Success) {
        throw "Version '$Value' must be a stable SemVer value like 1.2.3."
    }
}

function Get-ManifestRelativeDirectory {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Identifier,

        [Parameter(Mandatory = $true)]
        [string]$PackageVersion
    )

    $segments = $Identifier -split '\.'
    if ($segments.Count -lt 2) {
        throw "Package identifier '$Identifier' must use at least two segments (for example: Contoso.Tool)."
    }

    $firstSegment = $segments[0]
    if ([string]::IsNullOrWhiteSpace($firstSegment)) {
        throw "Package identifier '$Identifier' is invalid."
    }

    $firstLetter = $firstSegment.Substring(0, 1).ToLowerInvariant()
    return ('manifests/{0}/{1}/{2}' -f $firstLetter, ($segments -join '/'), $PackageVersion)
}

function Get-ArtifactHashFromChecksums {
    param(
        [Parameter(Mandatory = $true)]
        [string]$ChecksumsPath,

        [Parameter(Mandatory = $true)]
        [string]$ArtifactFileName
    )

    $line = Get-Content -LiteralPath $ChecksumsPath |
        Where-Object { $_ -match ('\s\*' + [regex]::Escape($ArtifactFileName) + '$') } |
        Select-Object -First 1

    if ([string]::IsNullOrWhiteSpace($line)) {
        throw "Could not find '$ArtifactFileName' in checksums file '$ChecksumsPath'."
    }

    $hash = ($line -split '\s+\*')[0].Trim()
    if ($hash -notmatch '^[a-fA-F0-9]{64}$') {
        throw "Found hash for '$ArtifactFileName' in '$ChecksumsPath', but it was not a valid SHA256 value."
    }

    return $hash.ToUpperInvariant()
}

function Get-ReleaseChecksumsPath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Repository,

        [Parameter(Mandatory = $true)]
        [string]$Tag,

        [Parameter(Mandatory = $true)]
        [string]$AssetBaseName
    )

    $checksumsFileName = "$AssetBaseName.checksums.txt"
    return Get-ReleaseAssetPath -Repository $Repository -Tag $Tag -AssetFileName $checksumsFileName -FailureMessage "Failed to download release checksums for '$Repository' tag '$Tag'. Provide -ChecksumsFile explicitly or verify the release assets exist."
}

function Get-ReleaseAssetPath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Repository,

        [Parameter(Mandatory = $true)]
        [string]$Tag,

        [Parameter(Mandatory = $true)]
        [string]$AssetFileName,

        [Parameter(Mandatory = $true)]
        [string]$FailureMessage
    )

    $assetUrl = "https://github.com/$Repository/releases/download/$Tag/$AssetFileName"
    $assetStem = [System.IO.Path]::GetFileNameWithoutExtension($AssetFileName)
    $assetExtension = [System.IO.Path]::GetExtension($AssetFileName)
    $temporaryFileName = "{0}.{1}{2}" -f $assetStem, [Guid]::NewGuid().ToString('N'), $assetExtension
    $temporaryPath = Join-Path ([System.IO.Path]::GetTempPath()) $temporaryFileName

    try {
        $ProgressPreference = 'SilentlyContinue'
        Invoke-WebRequest -Uri $assetUrl -OutFile $temporaryPath
        return $temporaryPath
    }
    catch {
        throw $FailureMessage
    }
}

function TryGet-ReleaseAssetPath {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Repository,

        [Parameter(Mandatory = $true)]
        [string]$Tag,

        [Parameter(Mandatory = $true)]
        [string]$AssetFileName
    )

    $assetUrl = "https://github.com/$Repository/releases/download/$Tag/$AssetFileName"
    $assetStem = [System.IO.Path]::GetFileNameWithoutExtension($AssetFileName)
    $assetExtension = [System.IO.Path]::GetExtension($AssetFileName)
    $temporaryFileName = "{0}.{1}{2}" -f $assetStem, [Guid]::NewGuid().ToString('N'), $assetExtension
    $temporaryPath = Join-Path ([System.IO.Path]::GetTempPath()) $temporaryFileName

    try {
        $ProgressPreference = 'SilentlyContinue'
        Invoke-WebRequest -Uri $assetUrl -OutFile $temporaryPath
        return $temporaryPath
    }
    catch {
        Remove-Item -LiteralPath $temporaryPath -Force -ErrorAction SilentlyContinue
        return $null
    }
}

function Get-MsiPropertyValue {
    param(
        [Parameter(Mandatory = $true)]
        $Database,

        [Parameter(Mandatory = $true)]
        [string]$PropertyName
    )

    $view = $Database.GetType().InvokeMember('OpenView', 'InvokeMethod', $null, $Database, @("SELECT `Value` FROM `Property` WHERE `Property`='$PropertyName'"))

    try {
        $view.GetType().InvokeMember('Execute', 'InvokeMethod', $null, $view, $null) | Out-Null
        $record = $view.GetType().InvokeMember('Fetch', 'InvokeMethod', $null, $view, $null)

        if ($null -eq $record) {
            return $null
        }

        return $record.StringData(1)
    }
    finally {
        if ($null -ne $view) {
            $view.GetType().InvokeMember('Close', 'InvokeMethod', $null, $view, $null) | Out-Null
        }
    }
}

function Test-MsiContainsFile {
    param(
        [Parameter(Mandatory = $true)]
        $Database,

        [Parameter(Mandatory = $true)]
        [string]$FileName
    )

    $view = $Database.GetType().InvokeMember('OpenView', 'InvokeMethod', $null, $Database, @('SELECT `FileName` FROM `File`'))

    try {
        $view.GetType().InvokeMember('Execute', 'InvokeMethod', $null, $view, $null) | Out-Null

        while ($null -ne ($record = $view.GetType().InvokeMember('Fetch', 'InvokeMethod', $null, $view, $null))) {
            # The FileName column holds 'short|long', or only the name when it is a valid short name.
            if (($record.StringData(1) -split '\|')[-1] -eq $FileName) {
                return $true
            }
        }

        return $false
    }
    finally {
        $view.GetType().InvokeMember('Close', 'InvokeMethod', $null, $view, $null) | Out-Null
    }
}

function Get-MsiMetadata {
    param(
        [Parameter(Mandatory = $true)]
        [string]$InstallerFilePath
    )

    $installer = New-Object -ComObject WindowsInstaller.Installer
    $database = $installer.GetType().InvokeMember('OpenDatabase', 'InvokeMethod', $null, $installer, @($InstallerFilePath, 0))

    return [pscustomobject]@{
        ProductName = Get-MsiPropertyValue -Database $database -PropertyName 'ProductName'
        Manufacturer = Get-MsiPropertyValue -Database $database -PropertyName 'Manufacturer'
        ProductVersion = Get-MsiPropertyValue -Database $database -PropertyName 'ProductVersion'
        ProductCode = Get-MsiPropertyValue -Database $database -PropertyName 'ProductCode'
        UpgradeCode = Get-MsiPropertyValue -Database $database -PropertyName 'UpgradeCode'
        IsSelfContained = Test-MsiContainsFile -Database $database -FileName 'coreclr.dll'
    }
}

# The bundle code is the bundle's key in Installed apps, which winget matches as ProductCode.
# Burn stores it in the '.wixburn' section of the EXE: magic (4 bytes), version (4 bytes), bundle code (GUID).
function Get-BurnBundleCode {
    param(
        [Parameter(Mandatory = $true)]
        [string]$InstallerFilePath
    )

    $stream = [System.IO.File]::OpenRead($InstallerFilePath)
    try {
        $peReader = [System.Reflection.PortableExecutable.PEReader]::new($stream)
        $section = $peReader.PEHeaders.SectionHeaders | Where-Object { $_.Name -eq '.wixburn' }
        if ($null -eq $section) {
            throw "Installer '$InstallerFilePath' has no .wixburn section, so it is not a Burn bundle."
        }

        $stream.Position = $section.PointerToRawData
        $reader = [System.IO.BinaryReader]::new($stream)
        $magic = $reader.ReadUInt32()
        if ($magic -ne 0x00f14300) {
            throw "Installer '$InstallerFilePath' has an unknown .wixburn section format."
        }

        $null = $reader.ReadUInt32()
        return [Guid]::new($reader.ReadBytes(16)).ToString('B').ToUpperInvariant()
    }
    finally {
        $stream.Dispose()
    }
}

function Write-Utf8NoBomFile {
    param(
        [Parameter(Mandatory = $true)]
        [string]$Path,

        [Parameter(Mandatory = $true)]
        [string]$Content
    )

    $directory = Split-Path -Parent $Path
    if (-not [string]::IsNullOrWhiteSpace($directory)) {
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
    }

    $encoding = [System.Text.UTF8Encoding]::new($false)
    [System.IO.File]::WriteAllText($Path, $Content, $encoding)
}

Get-StableSemanticVersion -Value $Version

$tag = "v$Version"
$assetBaseName = "CoolWSL-$Version-$RuntimeIdentifier"
$bundleFileName = "$assetBaseName-setup.exe"
$msiFileName = "$assetBaseName.msi"

if ($Repository -notmatch '^[^/]+/[^/]+$') {
    throw "Repository '$Repository' must be in the format owner/name."
}

$temporaryChecksumsPath = $null
if ([string]::IsNullOrWhiteSpace($ChecksumsFile)) {
    $temporaryChecksumsPath = Get-ReleaseChecksumsPath -Repository $Repository -Tag $tag -AssetBaseName $assetBaseName
    $resolvedChecksumsPath = $temporaryChecksumsPath
}
else {
    $resolvedChecksumsPath = Resolve-RepoPath -Path $ChecksumsFile
    if (-not (Test-Path -LiteralPath $resolvedChecksumsPath -PathType Leaf)) {
        throw "Checksums file '$resolvedChecksumsPath' was not found."
    }
}

$temporaryInstallerPath = $null
$installerFileName = $null
$installerKind = $null
if ([string]::IsNullOrWhiteSpace($InstallerPath)) {
    $checksumsDirectory = Split-Path -Parent $resolvedChecksumsPath
    $candidateBundlePath = Join-Path $checksumsDirectory $bundleFileName
    $candidateMsiPath = Join-Path $checksumsDirectory $msiFileName

    if (Test-Path -LiteralPath $candidateBundlePath -PathType Leaf) {
        $resolvedInstallerPath = $candidateBundlePath
        $installerFileName = $bundleFileName
        $installerKind = 'burn'
    }
    elseif (Test-Path -LiteralPath $candidateMsiPath -PathType Leaf) {
        $resolvedInstallerPath = $candidateMsiPath
        $installerFileName = $msiFileName
        $installerKind = 'wix'
    }
    else {
        $temporaryBundlePath = TryGet-ReleaseAssetPath -Repository $Repository -Tag $tag -AssetFileName $bundleFileName

        if (-not [string]::IsNullOrWhiteSpace($temporaryBundlePath)) {
            $temporaryInstallerPath = $temporaryBundlePath
            $resolvedInstallerPath = $temporaryBundlePath
            $installerFileName = $bundleFileName
            $installerKind = 'burn'
        }
        else {
            $temporaryInstallerPath = Get-ReleaseAssetPath -Repository $Repository -Tag $tag -AssetFileName $msiFileName -FailureMessage "Failed to download installer '$bundleFileName' or fallback MSI '$msiFileName' from '$Repository' tag '$tag'. Provide -InstallerPath explicitly or verify the release assets exist."
            $resolvedInstallerPath = $temporaryInstallerPath
            $installerFileName = $msiFileName
            $installerKind = 'wix'
        }
    }
}
else {
    $resolvedInstallerPath = Resolve-RepoPath -Path $InstallerPath
    if (-not (Test-Path -LiteralPath $resolvedInstallerPath -PathType Leaf)) {
        throw "Installer file '$resolvedInstallerPath' was not found."
    }

    switch ([System.IO.Path]::GetExtension($resolvedInstallerPath).ToLowerInvariant()) {
        '.exe' {
            $installerFileName = [System.IO.Path]::GetFileName($resolvedInstallerPath)
            $installerKind = 'burn'
        }
        '.msi' {
            $installerFileName = [System.IO.Path]::GetFileName($resolvedInstallerPath)
            $installerKind = 'wix'
        }
        default {
            throw "Installer file '$resolvedInstallerPath' must be either a .exe Burn bundle or a .msi package."
        }
    }
}

$installerUrl = "https://github.com/$Repository/releases/download/$tag/$installerFileName"
$msiUpgradeCode = $null
$temporaryMsiPath = $null

try {
    $installerSha256 = Get-ArtifactHashFromChecksums -ChecksumsPath $resolvedChecksumsPath -ArtifactFileName $installerFileName

    if ($installerKind -eq 'wix') {
        $installerMetadata = Get-MsiMetadata -InstallerFilePath $resolvedInstallerPath

        if (-not $PSBoundParameters.ContainsKey('PackageDependencies') -and $installerMetadata.IsSelfContained) {
            $PackageDependencies = @()
        }
    }
    else {
        $msiPath = Join-Path (Split-Path -Parent $resolvedInstallerPath) $msiFileName
        if (-not (Test-Path -LiteralPath $msiPath -PathType Leaf)) {
            $temporaryMsiPath = Get-ReleaseAssetPath -Repository $Repository -Tag $tag -AssetFileName $msiFileName -FailureMessage "Failed to download '$msiFileName' from '$Repository' tag '$tag'. The setup EXE manifest needs its UpgradeCode. Put the MSI beside the setup EXE or verify the release assets exist."
            $msiPath = $temporaryMsiPath
        }

        $msiUpgradeCode = (Get-MsiMetadata -InstallerFilePath $msiPath).UpgradeCode
        $installerMetadata = [pscustomobject]@{
            ProductName = $null
            Manufacturer = $null
            ProductVersion = $null
            ProductCode = Get-BurnBundleCode -InstallerFilePath $resolvedInstallerPath
            UpgradeCode = $bundleUpgradeCode
        }
    }
}
finally {
    # The Windows Installer COM objects keep a temporary MSI open until they are collected.
    [System.GC]::Collect()
    [System.GC]::WaitForPendingFinalizers()

    if (-not [string]::IsNullOrWhiteSpace($temporaryChecksumsPath) -and (Test-Path -LiteralPath $temporaryChecksumsPath -PathType Leaf)) {
        Remove-Item -LiteralPath $temporaryChecksumsPath -Force -ErrorAction SilentlyContinue
    }

    if (-not [string]::IsNullOrWhiteSpace($temporaryInstallerPath) -and (Test-Path -LiteralPath $temporaryInstallerPath -PathType Leaf)) {
        Remove-Item -LiteralPath $temporaryInstallerPath -Force -ErrorAction SilentlyContinue
    }

    if (-not [string]::IsNullOrWhiteSpace($temporaryMsiPath) -and (Test-Path -LiteralPath $temporaryMsiPath -PathType Leaf)) {
        Remove-Item -LiteralPath $temporaryMsiPath -Force -ErrorAction SilentlyContinue
    }
}

if (-not [string]::IsNullOrWhiteSpace($installerMetadata.ProductVersion) -and $installerMetadata.ProductVersion -ne $Version) {
    throw "Installer ProductVersion '$($installerMetadata.ProductVersion)' did not match requested version '$Version'."
}

$owner = ($Repository -split '/')[0]
$manifestAuthor = if ([string]::IsNullOrWhiteSpace($Author)) { $owner } else { $Author }

if (-not $PSBoundParameters.ContainsKey('PackageName') -and -not [string]::IsNullOrWhiteSpace($installerMetadata.ProductName)) {
    $PackageName = $installerMetadata.ProductName
}

if (-not $PSBoundParameters.ContainsKey('Publisher') -and -not [string]::IsNullOrWhiteSpace($installerMetadata.Manufacturer)) {
    $Publisher = $installerMetadata.Manufacturer
}

$releaseTagUrl = "https://github.com/$Repository/releases/tag/$tag"
$manifestRelativePath = Get-ManifestRelativeDirectory -Identifier $PackageIdentifier -PackageVersion $Version
$resolvedOutputRoot = Resolve-RepoPath -Path $OutputDirectory
$manifestDirectory = Join-Path $resolvedOutputRoot $manifestRelativePath

$versionManifestPath = Join-Path $manifestDirectory "$PackageIdentifier.yaml"
$installerManifestPath = Join-Path $manifestDirectory "$PackageIdentifier.installer.yaml"
$defaultLocaleManifestPath = Join-Path $manifestDirectory "$PackageIdentifier.locale.$PackageLocale.yaml"

$versionManifest = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.version.1.28.0.schema.json

PackageIdentifier: $PackageIdentifier
PackageVersion: $Version
DefaultLocale: $PackageLocale
ManifestType: version
ManifestVersion: 1.28.0
"@

$installerMetadataBlockLines = @()
if (-not [string]::IsNullOrWhiteSpace($installerMetadata.ProductCode)) {
    $installerMetadataBlockLines += "ProductCode: '$($installerMetadata.ProductCode)'"
}

$appsAndFeaturesEntryLines = @()
if (-not [string]::IsNullOrWhiteSpace($PackageName)) {
    $appsAndFeaturesEntryLines += "- DisplayName: $PackageName"
}
if (-not [string]::IsNullOrWhiteSpace($Publisher)) {
    $appsAndFeaturesEntryLines += "  Publisher: $Publisher"
}
if ($installerKind -eq 'burn') {
    $appsAndFeaturesEntryLines += "  DisplayVersion: $Version"
    $appsAndFeaturesEntryLines += '  InstallerType: burn'
}
if (-not [string]::IsNullOrWhiteSpace($installerMetadata.ProductCode)) {
    $appsAndFeaturesEntryLines += "  ProductCode: '$($installerMetadata.ProductCode)'"
}
if (-not [string]::IsNullOrWhiteSpace($installerMetadata.UpgradeCode)) {
    $appsAndFeaturesEntryLines += "  UpgradeCode: '$($installerMetadata.UpgradeCode)'"
}
if ($installerKind -eq 'burn') {
    # winget treats burn and wix as incompatible types. This entry lets a copy installed from the MSI upgrade.
    $appsAndFeaturesEntryLines += "- UpgradeCode: '$msiUpgradeCode'"
    $appsAndFeaturesEntryLines += '  InstallerType: wix'
}
if ($appsAndFeaturesEntryLines.Count -gt 0) {
    $installerMetadataBlockLines += 'AppsAndFeaturesEntries:'
    $installerMetadataBlockLines += $appsAndFeaturesEntryLines
}

$packageDependencyIdentifiers = @(
    $PackageDependencies |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) }
)

if ($installerKind -eq 'wix' -and $packageDependencyIdentifiers.Count -gt 0) {
    $installerMetadataBlockLines += 'Dependencies:'
    $installerMetadataBlockLines += '  PackageDependencies:'

    foreach ($packageDependencyIdentifier in $packageDependencyIdentifiers) {
        $installerMetadataBlockLines += "    - PackageIdentifier: $packageDependencyIdentifier"
    }
}

$installerMetadataBlock = ''
if ($installerMetadataBlockLines.Count -gt 0) {
    $installerMetadataBlock = ([string]::Join("`r`n", $installerMetadataBlockLines)) + "`r`n"
}

# The setup EXE always needs administrator rights. The MSI keeps elevatesSelf because of
# https://github.com/microsoft/winget-cli/issues/6173, which breaks elevated MSI launches from winget.
$elevationRequirement = if ($installerKind -eq 'burn') { 'elevationRequired' } else { 'elevatesSelf' }

$installModesBlock = ''
if ($installerKind -eq 'burn') {
    $installModesBlock = @"
InstallModes:
- interactive
- silent
- silentWithProgress
"@
}

$installerManifest = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.installer.1.28.0.schema.json

PackageIdentifier: $PackageIdentifier
PackageVersion: $Version
InstallerType: $installerKind
Scope: machine
ElevationRequirement: $elevationRequirement
$installModesBlock
$installerMetadataBlock
Installers:
- Architecture: x64
  InstallerUrl: $installerUrl
  InstallerSha256: $installerSha256
ManifestType: installer
ManifestVersion: 1.28.0
"@

$defaultLocaleManifest = @"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.defaultLocale.1.28.0.schema.json

PackageIdentifier: $PackageIdentifier
PackageVersion: $Version
PackageLocale: $PackageLocale
Publisher: $Publisher
PublisherUrl: https://github.com/$owner
PublisherSupportUrl: https://github.com/$Repository/issues
Author: $manifestAuthor
PackageName: $PackageName
PackageUrl: https://github.com/$Repository
License: $License
LicenseUrl: https://github.com/$Repository/blob/main/LICENSE
ShortDescription: $ShortDescription
Description: $Description
ReleaseNotesUrl: $releaseTagUrl
Tags:
- wsl
- windows-subsystem-for-linux
- windows
- diagnostics
ManifestType: defaultLocale
ManifestVersion: 1.28.0
"@

Write-Utf8NoBomFile -Path $versionManifestPath -Content $versionManifest
Write-Utf8NoBomFile -Path $installerManifestPath -Content $installerManifest
Write-Utf8NoBomFile -Path $defaultLocaleManifestPath -Content $defaultLocaleManifest

Write-Host "Generated Winget manifests:"
Write-Host "- $versionManifestPath"
Write-Host "- $installerManifestPath"
Write-Host "- $defaultLocaleManifestPath"
