<#
.SYNOPSIS
    Removes the Byzantine naval plugin from the game in one command. Deletes nothing.

.DESCRIPTION
    Moves BepInEx\plugins\ByzantineNaval into BepInEx\plugins_archive\ByzantineNaval.bak.v<version>-rollback-<stamp>
    (outside the Script Extender's plugins scan root), and BepInEx\config\ByzantineNaval.cfg next to it
    unless that file existed before the first install. Refuses while the game is running and never
    starts it. Checks that no other file under BepInEx\plugins or BepInEx\config changed and records
    the result in installed.json. install.ps1 puts the plugin back. Ships placed with the plugin stay
    in their maps as ordinary Catapults; their saved registry entries stay in the map files and apply
    again after a reinstall.

.PARAMETER GamePath
    The game folder. Default: the Steam install on C:.

.PARAMETER DryRun
    Print what would be moved and change nothing.

.EXAMPLE
    pwsh -NoProfile -ExecutionPolicy Bypass -File runtime\rollback.ps1 -DryRun
#>
[CmdletBinding()]
param(
    [string]$GamePath,
    [switch]$DryRun
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'common.ps1')
if (-not $GamePath) { $GamePath = $DefaultGamePath }

if (-not $DryRun) { Assert-GameClosed }
$paths = Get-NavalPaths $GamePath
$previous = Read-Record
$configIsOurs = -not ($previous -and $previous.config -and $previous.config.existedBeforeFirstInstall)
$hasPlugin = Test-Path -LiteralPath $paths.Target
$moveConfig = $configIsOurs -and (Test-Path -LiteralPath $paths.ConfigFile)
if (-not $hasPlugin -and -not $moveConfig) {
    Write-Host 'Nothing to roll back: Byzantine naval is not installed.'
    return
}
$version = $null
$installedInfo = Join-Path $paths.Target 'info.json'
if (Test-Path -LiteralPath $installedInfo) { $version = (Get-Content -LiteralPath $installedInfo -Raw | ConvertFrom-Json).Version }
if ($DryRun) {
    if ($hasPlugin) {
        $count = @(Get-ChildItem -LiteralPath $paths.Target -Recurse -File).Count
        Write-Host "DRY RUN: would move $($paths.Target) ($count files, version $version) into $($paths.Archive)\ByzantineNaval.bak.v$version-rollback-<stamp>\."
    }
    if ($moveConfig) { Write-Host "DRY RUN: would move $($paths.ConfigFile) into the same archive folder." }
    Write-Host 'Nothing was moved or recorded.'
    return
}

$before = Get-OthersFingerprint $paths
$archive = New-ArchiveFolder $paths 'rollback' $version
New-Item -ItemType Directory -Path $archive | Out-Null
$movedFiles = @()
if ($hasPlugin) {
    $movedFiles += @(Get-ChildItem -LiteralPath $paths.Target -Recurse -File | ForEach-Object {
        [ordered]@{ path = 'plugin\' + $_.FullName.Substring($paths.Target.Length + 1); sha256 = (Get-Sha $_.FullName) }
    })
    Move-Item -LiteralPath $paths.Target -Destination (Join-Path $archive 'plugin')
}
if ($moveConfig) {
    $movedFiles += [ordered]@{ path = 'config\ByzantineNaval.cfg'; sha256 = (Get-Sha $paths.ConfigFile) }
    New-Item -ItemType Directory -Path (Join-Path $archive 'config') | Out-Null
    Move-Item -LiteralPath $paths.ConfigFile -Destination (Join-Path $archive 'config\ByzantineNaval.cfg')
}
if (Test-Path -LiteralPath $paths.Target) { throw "The plugin folder is still there: $($paths.Target)" }
if ($moveConfig -and (Test-Path -LiteralPath $paths.ConfigFile)) { throw "The config is still there: $($paths.ConfigFile)" }
foreach ($m in $movedFiles) {
    if ((Get-Sha (Join-Path $archive $m.path)) -ne $m.sha256) { throw "A moved file changed on the way: $($m.path)" }
}
$after = Get-OthersFingerprint $paths
$changed = @(Compare-Fingerprint $before $after)
$now = (Get-Date).ToString('yyyy-MM-ddTHH:mm:sszzz')
Write-Json (Join-Path $archive 'backup.json') ([ordered]@{
    kind = 'rollback'; at = $now
    holds = 'What the rollback took out of the game; install.ps1 builds and installs the plugin again.'
    files = $movedFiles; removedRecord = $previous
})
Write-Json $RecordPath ([ordered]@{
    schema = 'byzantine_naval_installed/1'
    installed = $false
    rolledBackAt = $now
    game = $paths.Game
    movedTo = $archive
    filesMoved = $movedFiles.Count
    configMoved = [bool]$moveConfig
    config = [ordered]@{ existedBeforeFirstInstall = -not $configIsOurs }
    validation = [ordered]@{ otherFilesCompared = $after.Count; otherFilesChanged = $changed }
    lastInstall = $previous
    gameStarted = $false
})
Write-Host ("Byzantine naval removed: {0} files moved to {1}. Nothing was deleted." -f $movedFiles.Count, $archive)
if ($moveConfig) { Write-Host 'BepInEx\config\ByzantineNaval.cfg was moved there too.' }
if ($changed.Count -eq 0) { Write-Host "Other plugins and configs: $($after.Count) files compared, none changed." }
else { Write-Warning ("Files outside this plugin changed during the rollback (not by this script):`n" + ($changed -join "`n")) }
Write-Host 'The game is back to its state before the plugin. The game was not started.'
