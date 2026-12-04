<#
.SYNOPSIS
    Native naval movement fixture, launched ONLY through the Byzantine project's maintained silent runner.

.DESCRIPTION
    SELFTEST-OWNLAUNCH-01 / FWP-COINST-01: the previous version started the game itself with
    Start-Process -WindowStyle Hidden on the user's desktop, without a private desktop, the install
    lock, the one-runner-per-PC lock, memory floors, log preservation or restoration. That breaks
    ../shcde-byzantine-mod/CONVENTIONS.md section 10, so this script no longer launches anything.
    Main carries only this launcher change. The rewritten movement fixture (0.2.9.4 and later, with the
    N1 trace lines) is on branch claude/naval-0.2.9.3-callee-scope, so until it merges the runner's
    N1 capability check refuses main's 0.2.9.1 fixture, which is a refusal rather than a launch.

    -Scenario movement hands the run to shcde-byzantine-mod/tools/selftest/run_headless.ps1
    -Scenario N1 (self-test harness 0.1.33 or later). The runner installs its test plugin, starts the game in
    batch mode on a never-activated private desktop under the install lock, passes
    -naval-movement-test -naval-test-result <run>\naval-result.txt to ByzantineNaval's fixture, maps the
    fixture's verdict and SPEECH-/BROKER- trace lines into its checks and puts back everything the run
    changed. Evidence: the runner's run folder (_work\selftest\run-<stamp> in shcde-byzantine-mod, or
    -EvidenceRoot).

    The fishing, shore-audit and shipyard-audit fixtures have no maintained-runner scenario yet and
    are refused (they used the same non-compliant direct launch).

.EXAMPLE
    pwsh -NoProfile -File runtime\test-headless.ps1 -GameDir D:\SHCDE-rig\game -WorkLogClaim "<claim>" -DryRun
.EXAMPLE
    pwsh -NoProfile -File runtime\test-headless.ps1 -GameDir D:\SHCDE-rig\game -WorkLogClaim "<claim>" -Detach
#>
[CmdletBinding()]
param(
    [ValidateSet('movement','fishing','shore-audit','shipyard-audit')][string]$Scenario = 'movement',
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Stronghold Crusader Definitive Edition',
    [string]$WorkLogClaim = '',
    [ValidateRange(0, 3690)][int]$TimeoutSeconds = 0,
    [string]$EvidenceRoot = '',
    [string]$ByzantineRepo = (Join-Path $PSScriptRoot '..\..\shcde-byzantine-mod'),
    [string]$AuditMap,
    [switch]$DryRun,
    [switch]$Detach
)
$ErrorActionPreference = 'Stop'
if ($Scenario -ne 'movement') {
    throw "The $Scenario fixture has no maintained-runner scenario yet. Its old direct game launch (hidden window on the user's desktop, no private desktop, install lock or restore) broke CONVENTIONS.md section 10 and was removed (SELFTEST-OWNLAUNCH-01)."
}
if ($AuditMap) { throw '-AuditMap applies only to the refused coast audits.' }
$runner = Join-Path ([IO.Path]::GetFullPath($ByzantineRepo)) 'tools\selftest\run_headless.ps1'
if (-not (Test-Path -LiteralPath $runner -PathType Leaf)) { throw "Maintained runner not found: $runner (pass -ByzantineRepo)." }
$arguments = @('-NoProfile', '-NonInteractive', '-File', $runner, '-Scenario', 'N1', '-GamePath', ([IO.Path]::GetFullPath($GameDir)))
if ($WorkLogClaim) { $arguments += @('-WorkLogClaim', $WorkLogClaim) }
if ($TimeoutSeconds -gt 0) { $arguments += @('-TimeoutSeconds', [string]$TimeoutSeconds) }
if ($EvidenceRoot) { $arguments += @('-EvidenceRoot', $EvidenceRoot) }
if ($DryRun) { $arguments += '-DryRun' }
if ($Detach) { $arguments += '-Detach' }
Write-Host ('Delegating to the maintained runner: pwsh ' + ($arguments -join ' '))
& pwsh @arguments
exit $LASTEXITCODE
