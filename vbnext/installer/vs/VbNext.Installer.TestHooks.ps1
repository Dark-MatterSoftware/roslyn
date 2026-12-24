<#
.SYNOPSIS
    Controlled test-only fault injection hook for VB.Next installer safety tests.
    MUST BE EXCLUDED from public distribution artifacts.
#>
Set-StrictMode -Version Latest

function Invoke-VbNextInternalTestFaultHookImpl {
    param(
        [Parameter(Mandatory = $true)][string]$Stage,
        [Parameter(Mandatory = $true)][string]$StateRoot
    )
    $cfgPath = $env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG
    if ([string]::IsNullOrWhiteSpace($cfgPath)) { return }
    if (-not (Test-Path -LiteralPath $cfgPath -PathType Leaf)) { return }
    $normCfg = [System.IO.Path]::GetFullPath($cfgPath)
    $normState = [System.IO.Path]::GetFullPath($StateRoot).TrimEnd('\') + '\'
    if (-not $normCfg.StartsWith($normState, [System.StringComparison]::OrdinalIgnoreCase)) {
        return
    }
    try {
        $cfg = Get-Content -LiteralPath $normCfg -Raw | ConvertFrom-Json
    } catch {
        return
    }
    if ($cfg.testHarness -ne 'Test-VbNextVsInstaller') { return }
    if ([string]$cfg.stage -ne $Stage) { return }
    if ($cfg.PSObject.Properties.Name -contains 'oneShot' -and $cfg.oneShot -eq $true) {
        Remove-Item -LiteralPath $normCfg -Force -ErrorAction SilentlyContinue
    }
    $token = if (-not [string]::IsNullOrWhiteSpace([string]$cfg.token)) { [string]$cfg.token } else { '[SIMULATED_FAILURE]' }
    $msg = if (-not [string]::IsNullOrWhiteSpace([string]$cfg.message)) { [string]$cfg.message } else { "Isolated test fault injected at stage '$Stage'." }
    throw "$token $msg"
}
