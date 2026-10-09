# Render every naval placeholder with headless Blender (hidden window, 2 threads, BelowNormal priority),
# then finish the frames and contact sheets with system Python.
#   pwsh art/render_all.ps1 [-Assets ship_dromon,bld_dock] [-Samples 32] [-FinishOnly]
param(
    [string[]]$Assets = @('ship_dromon', 'ship_dhow', 'ship_cog', 'bld_dock', 'bld_shipyard', 'bld_fisherman'),
    [int]$Samples = 0,
    [switch]$FinishOnly,
    [string]$Blender = 'C:\Program Files\Blender Foundation\Blender 4.4\blender.exe'
)
$ErrorActionPreference = 'Stop'
$art = $PSScriptRoot
$out = Join-Path $art 'out'
New-Item -ItemType Directory -Force $out | Out-Null

if (-not $FinishOnly) {
    $log = Join-Path $out 'render.log'
    $argv = @('--background', '-t', '2', '--factory-startup', '--python-exit-code', '1',
        '--python', "`"$(Join-Path $art 'tools\render_assets.py')`"", '--', '--assets') + $Assets
    if ($Samples -gt 0) { $argv += @('--samples', "$Samples") }
    $p = Start-Process -FilePath $Blender -ArgumentList $argv -WindowStyle Hidden -PassThru `
        -RedirectStandardOutput $log -RedirectStandardError "$log.err"
    $p.PriorityClass = 'BelowNormal'
    $p.WaitForExit()
    if ($p.ExitCode -ne 0) { Get-Content "$log.err" -Tail 30; throw "blender exited $($p.ExitCode); see $log" }
    Select-String -Path $log -Pattern '## CLIPS' | ForEach-Object { Write-Warning $_.Line }
}
& py -3 (Join-Path $art 'tools\finish_sprites.py') --assets @Assets
if ($LASTEXITCODE -ne 0) { throw "finish_sprites exited $LASTEXITCODE" }
