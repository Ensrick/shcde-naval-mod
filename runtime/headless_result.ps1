function Read-CompletedNavalResult {
    param([Parameter(Mandatory)][string]$Path)
    if (-not (Test-Path -LiteralPath $Path)) { return $null }
    try {
        $lines = @(Get-Content -LiteralPath $Path -ErrorAction Stop)
        if ($lines.Count -lt 2 -or $lines[0] -notin @('PASS','FAIL') -or
            [string]::IsNullOrWhiteSpace($lines[1])) { return $null }
        return $lines[0]
    } catch { return $null } # The fixture may still be writing the file.
}
