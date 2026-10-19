<#
.SYNOPSIS
    Retired legacy naval installer. Every invocation refuses before helper or game access.
.DESCRIPTION
    Kept only as a compatibility entry point for older instructions. Prepare a committed-source
    bundle with runtime/stage_from_commit.py, install through the main project's guarded
    tools/abi/install_abi_migration.py route, then reconcile with runtime/record_install.py.
    See runtime/README.md. No build, helper, path check, process check or game write runs here.
.PARAMETER GamePath
    Retained for compatibility. The retired command does not inspect this path.
.PARAMETER DryRun
    Retained for compatibility. This mode also refuses without building or accessing the game.
#>
[CmdletBinding()]
param(
    [string]$GamePath,
    [switch]$DryRun
)
$ErrorActionPreference = 'Stop'
throw "Legacy naval install.ps1 is retired before build or game access. Use runtime/stage_from_commit.py, the main project's tools/abi/install_abi_migration.py, then runtime/record_install.py. See runtime/README.md."
