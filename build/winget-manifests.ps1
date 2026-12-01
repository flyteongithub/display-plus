# Writes winget manifests for a Display+ release into a folder, ready for `wingetcreate submit`.
#
#   ./build/winget-manifests.ps1 -Version 0.2.0 -X64 DisplayPlus-0.2.0-win-x64.exe -Arm64 DisplayPlus-0.2.0-win-arm64.exe -Out manifests
#
# The installer URLs point at the GitHub release for that version, so run it on the same files
# that are attached to the release; the hashes have to match what winget downloads.
param(
    [Parameter(Mandatory)] [string] $Version,
    [Parameter(Mandatory)] [string] $X64,
    [Parameter(Mandatory)] [string] $Arm64,
    [Parameter(Mandatory)] [string] $Out,
    [string] $ReleaseDate = (Get-Date -Format 'yyyy-MM-dd')
)

$ErrorActionPreference = 'Stop'
$id = 'flyteongithub.DisplayPlus'
$repo = 'https://github.com/flyteongithub/display-plus'
$schema = '1.6.0'
$download = "$repo/releases/download/v$Version"

$x64Hash = (Get-FileHash -Algorithm SHA256 $X64).Hash
$arm64Hash = (Get-FileHash -Algorithm SHA256 $Arm64).Hash

New-Item -ItemType Directory -Force $Out | Out-Null

@"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.version.$schema.schema.json
PackageIdentifier: $id
PackageVersion: $Version
DefaultLocale: en-US
ManifestType: version
ManifestVersion: $schema
"@ | Set-Content -Encoding utf8 (Join-Path $Out "$id.yaml")

@"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.installer.$schema.schema.json
PackageIdentifier: $id
PackageVersion: $Version
InstallerType: portable
Commands:
- displayplus
ReleaseDate: $ReleaseDate
Installers:
- Architecture: x64
  InstallerUrl: $download/DisplayPlus-$Version-win-x64.exe
  InstallerSha256: $x64Hash
- Architecture: arm64
  InstallerUrl: $download/DisplayPlus-$Version-win-arm64.exe
  InstallerSha256: $arm64Hash
ManifestType: installer
ManifestVersion: $schema
"@ | Set-Content -Encoding utf8 (Join-Path $Out "$id.installer.yaml")

@"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.defaultLocale.$schema.schema.json
PackageIdentifier: $id
PackageVersion: $Version
PackageLocale: en-US
Publisher: flyteongithub
PublisherUrl: https://github.com/flyteongithub
PublisherSupportUrl: $repo/issues
PackageName: Display+
PackageUrl: $repo
License: MIT
LicenseUrl: $repo/blob/main/LICENSE
ShortDescription: Display profiles for Windows. Save any multi-display setup and switch to it with one hotkey.
Description: |-
  Display+ saves whole display setups as profiles: which displays are on, the main display,
  layout, resolution, refresh rate, orientation, scaling, HDR, duplicate or extend, and the
  sound output. Switch with a global shortcut, from the tray, from the command line or
  automatically when displays are plugged in.
Tags:
- display
- monitor
- multi-monitor
- hdr
- resolution
- refresh-rate
- hotkeys
- profiles
ReleaseNotesUrl: $repo/releases/tag/v$Version
ManifestType: defaultLocale
ManifestVersion: $schema
"@ | Set-Content -Encoding utf8 (Join-Path $Out "$id.locale.en-US.yaml")

Get-ChildItem $Out | ForEach-Object { "Wrote $($_.FullName)" }
