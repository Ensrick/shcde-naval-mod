[CmdletBinding()]
param([string]$InstallerPath = (Join-Path $PSScriptRoot '..\install.ps1'))
$ErrorActionPreference = 'Stop'
$retirementMessage = "Legacy naval install.ps1 is retired before build or game access. Use runtime/stage_from_commit.py, the main project's tools/abi/install_abi_migration.py, then runtime/record_install.py. See runtime/README.md."

function Get-ControlledEntryPrefix([string]$source) {
    $tokens = $null; $errors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseInput($source, [ref]$tokens, [ref]$errors)
    if ($errors.Count -ne 0) { throw 'Installer source does not parse.' }
    if ($ast.UsingStatements.Count -ne 0 -or $null -ne $ast.ScriptRequirements -or
        $ast.FindAll({ param($node) $node -is [System.Management.Automation.Language.TrapStatementAst] }, $true).Count -ne 0 -or
        $source -match '(?m)^\s*#requires\b' -or
        $ast.DynamicParamBlock -or $ast.BeginBlock -or $ast.ProcessBlock -or $ast.CleanBlock) {
        throw 'Unexpected module requirement or executable root block.'
    }
    if (($ast.ParamBlock.Extent.Text -replace '\s','') -cne 'param([string]$GamePath,[switch]$DryRun)') {
        throw 'Installer parameter contract changed; refuse execution.'
    }
    if ($ast.ParamBlock.Attributes.Count -ne 1 -or
        $ast.ParamBlock.Attributes[0].TypeName.FullName -ne 'CmdletBinding' -or
        $ast.ParamBlock.Attributes[0].PositionalArguments.Count -ne 0 -or
        $ast.ParamBlock.Attributes[0].NamedArguments.Count -ne 0) {
        throw 'Unexpected root attribute.'
    }
    $statements = @($ast.EndBlock.Statements)
    $dotIndex = -1
    for ($i = 0; $i -lt $statements.Count; $i++) {
        $s = $statements[$i]
        if ($s -is [System.Management.Automation.Language.PipelineAst] -and
            $s.PipelineElements.Count -eq 1 -and
            $s.PipelineElements[0] -is [System.Management.Automation.Language.CommandAst] -and
            $s.PipelineElements[0].InvocationOperator -eq [System.Management.Automation.Language.TokenKind]::Dot) {
            $dotIndex = $i; break
        }
    }
    if ($statements.Count -eq 0 -or $statements[0].Extent.Text -cne "`$ErrorActionPreference = 'Stop'") {
        throw 'Unexpected code before helper loading.'
    }
    if ($dotIndex -lt 0) {
        if ($statements.Count -ne 2 -or
            $statements[1] -isnot [System.Management.Automation.Language.ThrowStatementAst] -or
            $statements[1].Extent.Text -cne ('throw "' + $retirementMessage + '"')) {
            throw 'Retired shim must contain only the literal preference and unconditional throw.'
        }
        return $source.Substring(0, $statements[1].Extent.EndOffset)
    }
    if ($dotIndex -ne 1 -or $statements[$dotIndex].Extent.Text -cne ". (Join-Path `$PSScriptRoot 'common.ps1')") {
        throw 'First dot-source is not the exact controlled common.ps1 entry.'
    }
    $source.Substring(0, $statements[$dotIndex].Extent.EndOffset)
}

$source = [IO.File]::ReadAllText([IO.Path]::GetFullPath($InstallerPath))
$prefix = Get-ControlledEntryPrefix $source
# Revalidate the extracted text. No original tail is placed in the invoked fixture.
if ((Get-ControlledEntryPrefix $prefix) -cne $prefix) { throw 'Entry prefix extraction changed on reparse.' }
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('naval-install-retired-' + [Guid]::NewGuid().ToString('N'))
$entry = Join-Path $scratch 'entry.ps1'
$common = Join-Path $scratch 'common.ps1'
$marker = Join-Path $scratch 'helper-reached.txt'
$utf8 = New-Object System.Text.UTF8Encoding($false)
$allPassed = $true
New-Item -ItemType Directory -Path $scratch | Out-Null
try {
    [IO.File]::WriteAllText($entry, $prefix, $utf8)
    [IO.File]::WriteAllText($common, @'
[IO.File]::WriteAllText((Join-Path $PSScriptRoot 'helper-reached.txt'), 'controlled helper reached')
throw 'CONTROLLED_COMMON_REACHED'
'@, $utf8)
    $cases = @(
        @{ Name='default'; Args=@{} },
        @{ Name='dry-run'; Args=@{ DryRun=$true } },
        @{ Name='owned-game-path'; Args=@{ GamePath=(Join-Path $scratch 'not-a-game') } },
        @{ Name='owned-game-path-dry-run'; Args=@{ GamePath=(Join-Path $scratch 'not-a-game'); DryRun=$true } }
    )
    foreach ($case in $cases) {
        if (Test-Path -LiteralPath $marker) { Remove-Item -LiteralPath $marker }
        $message = $null
        try { $arguments = $case.Args; & $entry @arguments }
        catch { $message = $_.Exception.Message }
        $reached = Test-Path -LiteralPath $marker
        $retired = $message -ceq $retirementMessage
        $passed = $retired -and -not $reached
        Write-Output "RETIREMENT_CASE name=$($case.Name) retired=$retired helperReached=$reached passed=$passed"
        $allPassed = $allPassed -and $passed
    }
} finally {
    # Only files created by this fixture; no recursive removal or game path access.
    foreach ($file in @($marker,$common,$entry)) {
        if (Test-Path -LiteralPath $file) { Remove-Item -LiteralPath $file }
    }
    Remove-Item -LiteralPath $scratch
}
if (-not $allPassed) { throw 'Legacy installer entry is not retired before helper loading.' }
Write-Output 'PASS: four legacy entry modes refuse before helpers; original tail was absent from the invoked fixture.'
