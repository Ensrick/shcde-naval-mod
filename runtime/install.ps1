<#
.SYNOPSIS
    Builds and installs the Byzantine naval plugin into the local game, or with -DryRun only shows
    what it would do. Never starts the game.

.DESCRIPTION
    1. Refuses while the game is running (except for -DryRun). Reads the installed Script Extender
       version from BepInEx\plugins\000shcdese\info.json and requires MinimumExtender or newer.
    2. Builds runtime\ByzantineNaval.csproj (Release, --no-incremental) against the installed game and
       Script Extender. Any compiler warning fails the install (the project treats warnings as errors).
    3. Plans the copy: the DLL, info.json, each ship's packed atlas (art\out\packed\<ship>\atlas.png,
       atlas_m.png, atlas.txt, written by runtime\tools\pack_ship_atlases.py) and the editor icons
       (art\out\packed\assets\menu_*.png). A ship without a packed atlas is left out and its button
       stays disabled in the game. With -DryRun the script stops here and changes nothing.
    4. Fingerprints every other file under BepInEx\plugins and BepInEx\config, moves an existing
       BepInEx\plugins\ByzantineNaval to BepInEx\plugins_archive\ByzantineNaval.bak.v<old>-install-<stamp>
       (outside the Script Extender's plugins scan root; nothing is deleted), copies the plan, verifies
       every hash, proves the fingerprint is unchanged and records the install in installed.json.
       BepInEx writes BepInEx\config\ByzantineNaval.cfg itself at the first game start.
    Undo with rollback.ps1. Only run without -DryRun when the author has given the go for a deploy.

.PARAMETER GamePath
    The game folder. Default: the Steam install on C:.

.PARAMETER DryRun
    Build, check and print the plan; copy, move and record nothing.

.EXAMPLE
    pwsh -NoProfile -ExecutionPolicy Bypass -File runtime\install.ps1 -DryRun
#>
[CmdletBinding()]
param(
    [string]$GamePath,
    [switch]$DryRun
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'common.ps1')
if (-not $GamePath) { $GamePath = $DefaultGamePath }
$runtime = $PSScriptRoot
$repo = Split-Path $runtime -Parent
$packed = Join-Path (Join-Path (Join-Path $repo 'art') 'out') 'packed'
$minimumExtender = [version]'2.10.4'
$ships = @(
    @{ kind = 'dromon'; folder = 'ship_dromon' },
    @{ kind = 'dhow';   folder = 'ship_dhow' },
    @{ kind = 'cog';    folder = 'ship_cog' },
    @{ kind = 'fishing'; folder = 'ship_fishing' }
)

if (-not $DryRun) { Assert-GameClosed }
$paths = Get-NavalPaths $GamePath
# Resolve and check every directory involved in the backup move before any mutation.
$safeBepInEx = [IO.Path]::GetFullPath((Join-Path $paths.Game 'BepInEx')) + [IO.Path]::DirectorySeparatorChar
foreach ($candidate in @($paths.Target, $paths.Archive)) {
    if (-not [IO.Path]::GetFullPath($candidate).StartsWith($safeBepInEx, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing backup move outside the game's BepInEx directory: $candidate"
    }
}

# 1. The installed Script Extender --------------------------------------------------------------
$extenderInfo = Join-Path $paths.Extender 'info.json'
if (-not (Test-Path -LiteralPath $extenderInfo)) { throw "The Script Extender is not installed: $extenderInfo is missing." }
$extenderVersion = (Get-Content -LiteralPath $extenderInfo -Raw | ConvertFrom-Json).Version
if ([version]$extenderVersion -lt $minimumExtender) { throw "Script Extender $extenderVersion is installed; this plugin needs $minimumExtender or newer." }
Write-Host "Script Extender $extenderVersion at $($paths.Extender)."

# 2. Build ----------------------------------------------------------------------------------------
$info = Get-Content -LiteralPath (Join-Path $runtime 'info.json') -Raw | ConvertFrom-Json
$csproj = Join-Path $runtime 'ByzantineNaval.csproj'
$projectVersion = ([xml](Get-Content -LiteralPath $csproj -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$sourceVersion = (Select-String -LiteralPath (Join-Path $runtime 'src\NavalPlugin.cs') -Pattern 'public const string Version = "([^"]+)"').Matches[0].Groups[1].Value
if ($info.Version -ne $projectVersion -or $info.Version -ne $sourceVersion) {
    throw "Version mismatch: info.json '$($info.Version)', csproj '$projectVersion', NavalPlugin.cs '$sourceVersion'."
}
$commit = $null
$head = Invoke-Native 'git' @('-C', $repo, 'rev-parse', '--verify', 'HEAD^{commit}')
if ($head.ExitCode -eq 0) { $commit = $head.Output.Trim() }
$status = Invoke-Native 'git' @('-C', $repo, 'status', '--porcelain', '--', 'runtime', ':!runtime/installed.json')
$liveChanges = @($status.Output -split "`r?`n" | Where-Object { $_ -and $_ -notlike 'warning:*' })
Write-Host "Building $($info.Name) $($info.Version) from the working tree (commit $(if ($commit) { $commit.Substring(0, 10) } else { 'n/a' })$(if ($liveChanges.Count -gt 0) { ', with uncommitted changes' }))."
$build = Invoke-Native 'dotnet' @('build', $csproj, '-c', 'Release', '--no-incremental', '-nologo', '-v', 'm', "-p:GameDir=$($paths.Game)")
$warnings = @([regex]::Matches($build.Output, '(?m)^.*warning [A-Z]+\d+:.*$') | ForEach-Object { $_.Value } | Sort-Object -Unique)
if ($build.ExitCode -ne 0) { throw "Build failed:`n$($build.Output)" }
if ($warnings.Count -gt 0) { throw ("Build produced warnings; fix them first:`n" + ($warnings -join "`n")) }
$dll = Join-Path $runtime 'bin\Release\net481\ByzantineNaval.dll'
if (-not (Test-Path -LiteralPath $dll)) { throw "Build output is missing: $dll" }
Write-Host 'Build: 0 warnings, 0 errors.'

# 3. Plan -----------------------------------------------------------------------------------------
$plan = New-Object System.Collections.Generic.List[object]
function Add-ToPlan([string]$source, [string]$relative) {
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) { throw "Planned file is missing: $source" }
    $plan.Add([pscustomobject]@{ source = $source; path = $relative; sha256 = (Get-Sha $source); bytes = (Get-Item -LiteralPath $source).Length })
}
Add-ToPlan $dll 'ByzantineNaval.dll'
Add-ToPlan (Join-Path $runtime 'info.json') 'info.json'
Add-ToPlan (Join-Path $repo 'art\fishing\SOURCES.md') 'CREDITS_fishing.md'
Add-ToPlan (Join-Path (Join-Path $packed 'assets') 'fish_placeholder.png') 'assets\fish_placeholder.png'
$shipSummaries = @()
foreach ($ship in $ships) {
    $folder = Join-Path $packed $ship.folder
    $files = @('atlas.png', 'atlas_m.png', 'atlas.txt')
    $present = $files | Where-Object { Test-Path -LiteralPath (Join-Path $folder $_) -PathType Leaf }
    if (@($present).Count -ne $files.Count) {
        $shipSummaries += [ordered]@{ kind = $ship.kind; installed = $false; reason = "no packed atlas at art\out\packed\$($ship.folder) (run runtime\tools\pack_ship_atlases.py)" }
        continue
    }
    foreach ($f in $files) { Add-ToPlan (Join-Path $folder $f) ('art\' + $ship.folder + '\' + $f) }
    $icon = Join-Path (Join-Path $packed 'assets') ('menu_' + $ship.kind + '.png')
    if (Test-Path -LiteralPath $icon -PathType Leaf) { Add-ToPlan $icon ('assets\menu_' + $ship.kind + '.png') }
    $frames = @(Select-String -LiteralPath (Join-Path $folder 'atlas.txt') -Pattern '^frame ').Count
    $shipSummaries += [ordered]@{ kind = $ship.kind; installed = $true; frames = $frames }
}
$totalMegabytes = [math]::Round((($plan | Measure-Object -Property bytes -Sum).Sum) / 1MB, 1)

Write-Host ("Plan: {0} files ({1} MB) into BepInEx\plugins\ByzantineNaval\." -f $plan.Count, $totalMegabytes)
foreach ($s in $shipSummaries) {
    if ($s.installed) { Write-Host ("  {0}: {1} frames" -f $s.kind, $s.frames) }
    else { Write-Host ("  {0}: skipped, {1}; its button stays disabled" -f $s.kind, $s.reason) }
}
if ($DryRun) {
    if (Test-Path -LiteralPath $paths.Target) { Write-Host "Would move the existing $($paths.Target) into $($paths.Archive)\ first." }
    else { Write-Host "There is no earlier install at $($paths.Target); nothing would be moved." }
    $configState = if (Test-Path -LiteralPath $paths.ConfigFile) { 'exists and would be left as it is' } else { 'does not exist; BepInEx would write it at the first game start' }
    Write-Host "Config $($paths.ConfigFile): $configState."
    Write-Host 'DRY RUN: nothing was copied, moved or recorded. The game was not started.'
    return
}

# 4. Swap the plugin folder -----------------------------------------------------------------------
Assert-GameClosed
$previous = Read-Record
$hadInstall = Test-Path -LiteralPath $paths.Target
$configExists = Test-Path -LiteralPath $paths.ConfigFile
$configExistedBefore = if ($previous -and $previous.installed) { [bool]$previous.config.existedBeforeFirstInstall } else { $configExists }
$before = Get-OthersFingerprint $paths
$moved = $null
if ($hadInstall) {
    $oldVersion = $null
    $oldInfo = Join-Path $paths.Target 'info.json'
    if (Test-Path -LiteralPath $oldInfo) { $oldVersion = (Get-Content -LiteralPath $oldInfo -Raw | ConvertFrom-Json).Version }
    $moved = New-ArchiveFolder $paths 'install' $oldVersion
    Move-Item -LiteralPath $paths.Target -Destination $moved
}
try {
    foreach ($p in $plan) {
        $destination = Join-Path $paths.Target $p.path
        New-Item -ItemType Directory -Path (Split-Path $destination -Parent) -Force | Out-Null
        Copy-Item -LiteralPath $p.source -Destination $destination
        if ((Get-Sha $destination) -ne $p.sha256) { throw "Hash mismatch after copying $($p.path)." }
    }
    $installedCount = @(Get-ChildItem -LiteralPath $paths.Target -Recurse -File).Count
    if ($installedCount -ne $plan.Count) { throw "Expected $($plan.Count) files in the plugin folder, found $installedCount." }
}
catch {
    $failure = $_.Exception.Message
    if (Test-Path -LiteralPath $paths.Target) {
        $failed = New-ArchiveFolder $paths 'failed' $info.Version
        Move-Item -LiteralPath $paths.Target -Destination $failed
    }
    if ($moved) { Move-Item -LiteralPath $moved -Destination $paths.Target }
    throw "Install failed and was undone (the partial copy is in $($paths.Archive)): $failure"
}

# 5. Prove nothing else changed, then record ------------------------------------------------------
$after = Get-OthersFingerprint $paths
$changed = @(Compare-Fingerprint $before $after)
$now = (Get-Date).ToString('yyyy-MM-ddTHH:mm:sszzz')
Write-Json $RecordPath ([ordered]@{
    schema = 'byzantine_naval_installed/1'
    installed = $true
    name = $info.Name
    version = $info.Version
    installedAt = $now
    game = $paths.Game
    scriptExtender = $extenderVersion
    sourceCommit = $commit
    workingTreeChanges = $liveChanges
    pluginFolder = 'BepInEx\plugins\ByzantineNaval'
    files = @($plan | ForEach-Object { [ordered]@{ path = $_.path; sha256 = $_.sha256; bytes = $_.bytes } })
    ships = $shipSummaries
    config = [ordered]@{ path = 'BepInEx\config\ByzantineNaval.cfg'; existedAtInstall = $configExists; existedBeforeFirstInstall = $configExistedBefore }
    replacedEarlierInstall = [bool]$hadInstall
    earlierInstallMovedTo = $moved
    validation = [ordered]@{ build = '0 warnings, 0 errors (--no-incremental)'; otherFilesCompared = $after.Count; otherFilesChanged = $changed }
    gameStarted = $false
})

Write-Host ("Installed {0} {1}: {2} files ({3} MB) in BepInEx\plugins\ByzantineNaval." -f $info.Name, $info.Version, $plan.Count, $totalMegabytes)
if ($hadInstall) { Write-Host "The earlier install was moved to $moved (outside the plugins scan root)." }
if ($changed.Count -eq 0) { Write-Host "Other plugins and configs: $($after.Count) files compared, none changed." }
else { Write-Warning ("Files outside this plugin changed during the install (not by this script):`n" + ($changed -join "`n")) }
Write-Host 'Recorded in runtime\installed.json. The game was not started. Undo: runtime\rollback.ps1'
