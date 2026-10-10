[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\headless_result.ps1')
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('naval-result-' + [Guid]::NewGuid().ToString('N') + '.txt')
try {
    if (Read-CompletedNavalResult -Path $scratch) { throw 'Missing result accepted.' }
    Set-Content -LiteralPath $scratch -Value 'PASS'
    if (Read-CompletedNavalResult -Path $scratch) { throw 'Partial result accepted.' }
    Set-Content -LiteralPath $scratch -Value @('PASS', 'Two Fish deliveries verified')
    if ((Read-CompletedNavalResult -Path $scratch) -ne 'PASS') { throw 'Completed PASS not accepted.' }
    Set-Content -LiteralPath $scratch -Value @('FAIL', 'Native fixture failed')
    if ((Read-CompletedNavalResult -Path $scratch) -ne 'FAIL') { throw 'Completed FAIL not returned.' }
    Set-Content -LiteralPath $scratch -Value @('garbage', 'not a verdict')
    if (Read-CompletedNavalResult -Path $scratch) { throw 'Unknown verdict accepted.' }
    Write-Host 'PASS: headless result waits for a complete verdict and accepts PASS/FAIL.'
} finally { Remove-Item -LiteralPath $scratch -ErrorAction SilentlyContinue }
