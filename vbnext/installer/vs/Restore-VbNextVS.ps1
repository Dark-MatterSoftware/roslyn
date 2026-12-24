<#
.SYNOPSIS
    Self-contained VB.Next Visual Studio recovery entry point (IDE-4 F30-K1).
    Dispatches Rollback and Uninstall operations to Rollback-VbNextVS.ps1 and Uninstall-VbNextVS.ps1.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('Rollback', 'Uninstall')]
    [string]$Action,

    [string]$RootSuffix = 'VbNext',

    [string]$InstanceId = '',

    [string]$VsInstallPath = '',

    [string]$StateRoot = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$targetScript = if ($Action -eq 'Rollback') {
    Join-Path $PSScriptRoot 'Rollback-VbNextVS.ps1'
} else {
    Join-Path $PSScriptRoot 'Uninstall-VbNextVS.ps1'
}

& $targetScript -RootSuffix $RootSuffix -InstanceId $InstanceId -VsInstallPath $VsInstallPath -StateRoot $StateRoot
