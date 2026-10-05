[CmdletBinding()]
param([ValidateSet('fishing','shore-audit')][string]$Scenario='fishing',[string]$AuditMap)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'common.ps1')
Assert-GameClosed
dotnet build (Join-Path $PSScriptRoot 'ByzantineNaval.csproj') -c Release --nologo
if($LASTEXITCODE -ne 0){throw 'Candidate build failed'}
$fishPlugin=Join-Path $DefaultGamePath 'BepInEx\plugins\ByzantineNaval\ByzantineNaval.dll'
$fishBackup=Join-Path $PSScriptRoot ('test-output\fishing-baseline-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'.dll')
New-Item -ItemType Directory -Force -Path (Split-Path $fishBackup) | Out-Null
Copy-Item -LiteralPath $fishPlugin -Destination $fishBackup
$fishOriginalHash=(Get-FileHash -LiteralPath $fishPlugin).Hash
try {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'bin\Release\net481\ByzantineNaval.dll') -Destination $fishPlugin
    & (Join-Path $PSScriptRoot 'test-headless.ps1') -Scenario $Scenario -AuditMap $AuditMap -TimeoutSeconds 660
} finally {
    # Unity may have reported exit while Windows is still removing its process entry.
    for($fishWait=0;$fishWait -lt 120 -and (Get-Process -Name $script:GameProcess -ErrorAction SilentlyContinue);$fishWait++){Start-Sleep -Milliseconds 500}
    Assert-GameClosed
    Copy-Item -LiteralPath $fishBackup -Destination $fishPlugin
    if((Get-FileHash -LiteralPath $fishPlugin).Hash -ne $fishOriginalHash){throw 'Accepted naval DLL restore hash mismatch'}
    Write-Host "Accepted naval DLL restored: $fishOriginalHash"
}
