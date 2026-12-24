<#
.SYNOPSIS
    Self-contained VB.Next Visual Studio recovery entry point (IDE-4 F30-K1 / Stage 6).
    Dispatches Rollback, Uninstall, and RefreshForVsUpdate operations to
    Rollback-VbNextVS.ps1, Uninstall-VbNextVS.ps1, and Refresh-VbNextVS.ps1.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('Rollback', 'Uninstall', 'RefreshForVsUpdate')]
    [string]$Action,

    [string]$RootSuffix = 'VbNext',

    [string]$InstanceId = '',

    [string]$VsInstallPath = '',

    [string]$StateRoot = '',

    [string]$HostApprovalPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if ($Action -eq 'Rollback') {
    & (Join-Path $PSScriptRoot 'Rollback-VbNextVS.ps1') -RootSuffix $RootSuffix -InstanceId $InstanceId -VsInstallPath $VsInstallPath -StateRoot $StateRoot
} elseif ($Action -eq 'RefreshForVsUpdate') {
    & (Join-Path $PSScriptRoot 'Refresh-VbNextVS.ps1') -RootSuffix $RootSuffix -InstanceId $InstanceId -VsInstallPath $VsInstallPath -StateRoot $StateRoot -HostApprovalPath $HostApprovalPath
} else {
    & (Join-Path $PSScriptRoot 'Uninstall-VbNextVS.ps1') -RootSuffix $RootSuffix -InstanceId $InstanceId -VsInstallPath $VsInstallPath -StateRoot $StateRoot
}
