# Shared by install.ps1 and rollback.ps1 (dot-sourced). Windows PowerShell 5.1 and PowerShell 7.
# The plugin owns exactly two paths in the game: BepInEx\plugins\ByzantineNaval\ and
# BepInEx\config\ByzantineNaval.cfg (which BepInEx writes at the first start). Everything else under
# BepInEx\plugins and BepInEx\config is fingerprinted before and after each change to prove it was
# left alone. Replaced or removed plugin folders go to BepInEx\plugins_archive\, outside the Script
# Extender's plugins scan root (a bak left under plugins\ gets its Patches applied as a mod).
# Adapted from shcde-byzantine-mod\runtime\units\common.ps1.

$script:DefaultGamePath = 'C:\Program Files (x86)\Steam\steamapps\common\Stronghold Crusader Definitive Edition'
$script:GameProcess = 'Stronghold Crusader Definitive Edition'
$script:PluginName = 'ByzantineNaval'
$script:Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$script:RecordPath = Join-Path $PSScriptRoot 'installed.json'

function Get-NavalPaths([string]$gamePath) {
    $game = [IO.Path]::GetFullPath($gamePath).TrimEnd('\')
    $bepinex = Join-Path $game 'BepInEx'
    $plugins = Join-Path $bepinex 'plugins'
    $config = Join-Path $bepinex 'config'
    if (-not (Test-Path -LiteralPath $plugins -PathType Container)) { throw "No BepInEx\plugins folder in $game." }
    if (-not (Test-Path -LiteralPath $config -PathType Container)) { throw "No BepInEx\config folder in $game." }
    [pscustomobject]@{
        Game       = $game
        Plugins    = $plugins
        Config     = $config
        Archive    = Join-Path $bepinex 'plugins_archive'
        Target     = Join-Path $plugins $script:PluginName
        ConfigFile = Join-Path $config ($script:PluginName + '.cfg')
        Extender   = Join-Path $plugins '000shcdese'
    }
}

function Assert-GameClosed {
    if (Get-Process -Name $script:GameProcess -ErrorAction SilentlyContinue) {
        throw 'The game is running. Close it first: this script never touches a running game.'
    }
}

function Get-Sha([string]$path) { (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash }

function Write-Json([string]$path, $object) {
    [IO.File]::WriteAllText($path, ($object | ConvertTo-Json -Depth 8), $script:Utf8NoBom)
}

function Read-Record {
    if (Test-Path -LiteralPath $script:RecordPath) { Get-Content -LiteralPath $script:RecordPath -Raw | ConvertFrom-Json } else { $null }
}

# A unique folder under BepInEx\plugins_archive for a replaced or removed plugin folder.
function New-ArchiveFolder($paths, [string]$kind, [string]$version) {
    if (-not (Test-Path -LiteralPath $paths.Archive)) { New-Item -ItemType Directory -Path $paths.Archive | Out-Null }
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
    $name = '{0}.bak.v{1}-{2}-{3}' -f $script:PluginName, $(if ($version) { $version } else { 'unknown' }), $kind, $stamp
    $folder = Join-Path $paths.Archive $name
    if (Test-Path -LiteralPath $folder) { throw "Archive folder already exists: $folder" }
    $folder
}

# Every file under BepInEx\plugins and BepInEx\config except the plugin's own two paths, one
# "path|bytes|last write" line each, sorted. Compare two of these with Compare-Fingerprint.
function Get-OthersFingerprint($paths) {
    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($dir in @($paths.Plugins, $paths.Config)) {
        foreach ($file in (Get-ChildItem -LiteralPath $dir -Recurse -File -Force)) {
            $full = $file.FullName
            if ($full.StartsWith($paths.Target + '\', [StringComparison]::OrdinalIgnoreCase)) { continue }
            if ([string]::Equals($full, $paths.ConfigFile, [StringComparison]::OrdinalIgnoreCase)) { continue }
            $lines.Add(('{0}|{1}|{2}' -f $full.Substring($paths.Game.Length + 1), $file.Length, $file.LastWriteTimeUtc.Ticks))
        }
    }
    $lines.Sort([StringComparer]::Ordinal)
    [pscustomobject]@{ Count = $lines.Count; Text = ($lines -join "`n") }
}

# Returns the lines that differ ("-" before only, "+" after only); empty when nothing changed.
function Compare-Fingerprint($before, $after) {
    if ($before.Text -ceq $after.Text) { return @() }
    $old = $before.Text -split "`n"
    $new = $after.Text -split "`n"
    @(Compare-Object -ReferenceObject $old -DifferenceObject $new -CaseSensitive | ForEach-Object {
        $(if ($_.SideIndicator -eq '<=') { '- ' } else { '+ ' }) + $_.InputObject
    })
}

# Runs a program with stderr folded into the output, without PowerShell 5.1 turning stderr into
# a terminating error.
function Invoke-Native([string]$program, [string[]]$arguments) {
    $saved = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try { $output = (& $program @arguments 2>&1 | ForEach-Object { "$_" }) -join [Environment]::NewLine }
    finally { $ErrorActionPreference = $saved }
    [pscustomobject]@{ ExitCode = $LASTEXITCODE; Output = $output }
}
