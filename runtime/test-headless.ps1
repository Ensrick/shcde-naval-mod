[CmdletBinding()]
param([int]$TimeoutSeconds = 480, [ValidateSet('movement','fishing','shore-audit','shipyard-audit')][string]$Scenario='movement', [string]$AuditMap)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'common.ps1')
. (Join-Path $PSScriptRoot 'headless_result.ps1')
Assert-GameClosed
$game = $DefaultGamePath
$exe = Join-Path $game 'Stronghold Crusader Definitive Edition.exe'
$run = Join-Path $PSScriptRoot ('test-output\' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $run -Force | Out-Null
$run = [IO.Path]::GetFullPath($run)
$result = Join-Path $run 'result.txt'
$plugin = Join-Path $game 'BepInEx\plugins\ByzantineNaval\ByzantineNaval.dll'
if($Scenario -in @('shore-audit','shipyard-audit') -and (-not $AuditMap -or -not (Test-Path -LiteralPath $AuditMap))){throw 'Coast audit requires an existing -AuditMap path'}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'installed.json') -Destination (Join-Path $run 'installed.json')
(Get-FileHash -LiteralPath $plugin -Algorithm SHA256).Hash | Set-Content -LiteralPath (Join-Path $run 'plugin.sha256')
foreach ($log in @('BepInEx\LogOutput.log', 'BepInEx\plugins\ByzantineNaval\ByzantineNaval.log')) {
    $source = Join-Path $game $log
    if (Test-Path -LiteralPath $source) { Copy-Item -LiteralPath $source -Destination (Join-Path $run ('before-' + [IO.Path]::GetFileName($source))) }
}
$oldApp = $env:SteamAppId
$oldGame = $env:SteamGameId
try {
    $env:SteamAppId = '3024040'; $env:SteamGameId = '3024040'
    $arguments = '-batchmode -nosound -silent-crashes -naval-' + $Scenario + '-test -naval-test-result "' + $result + '" -logFile "' + (Join-Path $run 'Unity.log') + '"'
    if($Scenario -in @('shore-audit','shipyard-audit')){$arguments += ' -naval-audit-map "' + ([IO.Path]::GetFullPath($AuditMap)) + '"'}
    $process = Start-Process -FilePath $exe -WorkingDirectory $game -ArgumentList $arguments -WindowStyle Hidden -PassThru
} finally { $env:SteamAppId = $oldApp; $env:SteamGameId = $oldGame }
$ownedId = $process.Id
Write-Host "Headless native test PID $ownedId; evidence $run"
try {
    try { $process.PriorityClass = 'BelowNormal' } catch { }
    $until = (Get-Date).AddSeconds($TimeoutSeconds)
    $resultReady = $false
    while (!$process.HasExited -and (Get-Date) -lt $until) {
        $process.Refresh()
        if ($process.MainWindowHandle -ne 0) { throw 'Headless safety check failed: owned process exposed a window.' }
        # The native fixture writes its verdict before requesting Unity quit.
        # Some batch-mode runs leave the Unity process alive after a complete
        # verdict; the owned process is stopped in finally, not left on desktop.
        if (Read-CompletedNavalResult -Path $result) { $resultReady = $true; break }
        Start-Sleep -Milliseconds 1000
    }
    if (!$process.HasExited -and !$resultReady) { throw "Headless test timed out; see $run" }
    if (!(Read-CompletedNavalResult -Path $result)) { throw "No complete result from headless process; see $run" }
    Get-Content -LiteralPath $result
    if ((Get-Content -LiteralPath $result -First 1) -ne 'PASS') { throw "Native test failed; see $run" }
} finally {
    if (!$process.HasExited) { Stop-Process -Id $ownedId -Force }
    foreach ($log in @('BepInEx\LogOutput.log', 'BepInEx\plugins\ByzantineNaval\ByzantineNaval.log')) {
        $source = Join-Path $game $log
        if (Test-Path -LiteralPath $source) { Copy-Item -LiteralPath $source -Destination (Join-Path $run ([IO.Path]::GetFileName($source))) }
    }
}
