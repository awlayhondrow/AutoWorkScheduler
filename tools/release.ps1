<#
.SYNOPSIS
Builds, tests, checks and zips the mod. Optionally deploys it to a game folder.

.EXAMPLE
./tools/release.ps1
Makes a checked zip in release/ and changes no game folder.

.EXAMPLE
./tools/release.ps1 -DeployTo GOG
Also backs up the GOG mod folder and replaces its contents with this build.
#>
[CmdletBinding()]
param(
    [ValidateSet('GOG', 'Steam')]
    [string[]]$DeployTo = @(),

    [hashtable]$Targets = @{
        GOG   = 'C:\GOG Games\RimWorld\Mods\3864610250'
        Steam = 'E:\SteamLibrary\steamapps\common\RimWorld\Mods\AutoWorkScheduler'
    }
)

$ErrorActionPreference = 'Stop'
$packageId = 'alex.AutoWorkScheduler'
$workshopId = '3864610250'
$root = Split-Path $PSScriptRoot -Parent
$mod = Join-Path $root 'Mod'
$releaseDir = Join-Path $root 'release'
$backupDir = Join-Path $root 'AutoWorkScheduler_Backups'

function Assert([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw "Release stopped: $Message" }
}

function Get-FileTable([string]$Folder) {
    $table = @{}
    foreach ($file in Get-ChildItem -LiteralPath $Folder -Recurse -File -Force) {
        $table[$file.FullName.Substring($Folder.TrimEnd('\').Length + 1)] = (Get-FileHash -LiteralPath $file.FullName).Hash
    }
    $table
}

function Test-ModFolder([string]$Folder) {
    foreach ($needed in 'About\About.xml', 'About\Preview.png', 'About\PublishedFileId.txt', 'LoadFolders.xml',
        'Common\Defs\WorkScheduleProfileDefs.xml', 'Common\Languages\English\Keyed', '1.7\Assemblies\AutoWorkScheduler.dll') {
        Assert (Test-Path -LiteralPath (Join-Path $Folder $needed)) "$needed is missing."
    }

    foreach ($xml in Get-ChildItem -LiteralPath $Folder -Recurse -Filter *.xml) {
        try { [void][xml](Get-Content -LiteralPath $xml.FullName -Raw) }
        catch { throw "Release stopped: $($xml.Name) is not valid XML. $($_.Exception.Message)" }
    }

    $about = ([xml](Get-Content -LiteralPath (Join-Path $Folder 'About\About.xml') -Raw)).ModMetaData
    Assert ($about.packageId -eq $packageId) "packageId is '$($about.packageId)'."
    Assert ($about.modVersion -match '^\d+\.\d+\.\d+$') "modVersion is '$($about.modVersion)'."
    Assert ((Get-Content -LiteralPath (Join-Path $Folder 'About\PublishedFileId.txt') -Raw).Trim() -eq $workshopId) 'PublishedFileId is wrong.'
    Assert ((Get-Item -LiteralPath (Join-Path $Folder 'About\Preview.png')).Length -lt 1MB) 'Preview.png must be under 1 MB.'

    $dllVersion = [Reflection.AssemblyName]::GetAssemblyName((Join-Path $Folder '1.7\Assemblies\AutoWorkScheduler.dll')).Version.ToString(3)
    Assert ($dllVersion -eq $about.modVersion) "the DLL is $dllVersion but About.xml says $($about.modVersion)."

    $allowed = '^(LoadFolders\.xml|About\\(About\.xml|Preview\.png|PublishedFileId\.txt|ModIcon\.png)|Common\\(Defs|Languages|Textures)\\.+|1\.7\\Assemblies\\AutoWorkScheduler\.(dll|pdb|deps\.json))$'
    $extra = @((Get-FileTable $Folder).Keys | Where-Object { $_ -notmatch $allowed })
    Assert ($extra.Count -eq 0) "files that should not ship: $($extra -join ', ')"

    $about.modVersion
}

function Publish-ToGame([string]$Name, [string]$Target) {
    # Refuse anything that is not this mod's own folder, since its contents are replaced.
    $aboutPath = Join-Path $Target 'About\About.xml'
    Assert (Test-Path -LiteralPath $aboutPath) "$Target does not contain this mod."
    Assert (([xml](Get-Content -LiteralPath $aboutPath -Raw)).ModMetaData.packageId -eq $packageId) "$Target is a different mod."
    Assert (-not (Get-Item -LiteralPath $Target).LinkType) "$Target is a link."

    $running = @(Get-Process -Name 'RimWorld*' -ErrorAction SilentlyContinue |
        Where-Object { -not $_.Path -or $Target.StartsWith((Split-Path $_.Path -Parent), [StringComparison]::OrdinalIgnoreCase) })
    Assert ($running.Count -eq 0) "RimWorld is running from the $Name folder. Close it first."

    $old = Get-FileTable $Target
    $backup = Join-Path $backupDir "$($Name)_before_$(Get-Date -Format 'yyyyMMdd_HHmmss').zip"
    [IO.Compression.ZipFile]::CreateFromDirectory($Target, $backup)
    $zip = [IO.Compression.ZipFile]::OpenRead($backup)
    try { $saved = @($zip.Entries | Where-Object Name).Count } finally { $zip.Dispose() }
    Assert ($saved -eq $old.Count) "the backup has $saved of $($old.Count) files."
    Write-Host "Backup: $backup"

    $new = Get-FileTable $mod
    foreach ($file in $new.Keys) {
        $destination = Join-Path $Target $file
        New-Item -ItemType Directory -Force (Split-Path $destination -Parent) | Out-Null
        Copy-Item -LiteralPath (Join-Path $mod $file) -Destination $destination -Force
    }
    foreach ($file in $old.Keys | Where-Object { -not $new.ContainsKey($_) }) {
        Remove-Item -LiteralPath (Join-Path $Target $file) -Force
        Write-Host "Removed leftover file: $file"
    }

    $now = Get-FileTable $Target
    $wrong = @($new.Keys | Where-Object { $now[$_] -ne $new[$_] })
    Assert ($wrong.Count -eq 0 -and $now.Count -eq $new.Count) "$Name does not match the build. Restore from $backup."
    Write-Host "$Name now matches the build ($($new.Count) files)."
}

$git = (Get-Command git -ErrorAction SilentlyContinue)?.Source ?? "$env:ProgramFiles\Git\cmd\git.exe"

dotnet build (Join-Path $root 'Source\AutoWorkScheduler') -c Release --no-incremental --nologo -v q
Assert ($LASTEXITCODE -eq 0) 'the build failed.'
dotnet run --project (Join-Path $root 'Tests\AutoWorkScheduler.Tests') -c Release
Assert ($LASTEXITCODE -eq 0) 'the tests failed.'

$version = Test-ModFolder $mod
$changes = & $git -C $root status --porcelain
Assert ($LASTEXITCODE -eq 0) 'git status failed.'
Assert (-not ($DeployTo -contains 'Steam' -and $changes)) 'commit your changes before a Steam deploy.'
$commit = (& $git -C $root rev-parse --short HEAD) + $(if ($changes) { '-uncommitted' })

New-Item -ItemType Directory -Force $releaseDir | Out-Null
$zipPath = Join-Path $releaseDir "AutoWorkScheduler_v$($version)_$commit.zip"
if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath }
$staging = Join-Path ([IO.Path]::GetTempPath()) "aws-release-$([guid]::NewGuid())\AutoWorkScheduler"
try {
    New-Item -ItemType Directory -Force $staging | Out-Null
    Copy-Item -Path (Join-Path $mod '*') -Destination $staging -Recurse
    [void](Test-ModFolder $staging)
    [IO.Compression.ZipFile]::CreateFromDirectory($staging, $zipPath, 'Optimal', $true)
}
finally {
    Remove-Item -LiteralPath (Split-Path $staging -Parent) -Recurse -Force -ErrorAction SilentlyContinue
}
Write-Host "Release zip: $zipPath"

foreach ($name in $DeployTo) { Publish-ToGame $name $Targets[$name] }
