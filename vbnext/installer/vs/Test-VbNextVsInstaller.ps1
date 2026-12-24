<#
.SYNOPSIS
    Automated safety, host-validation bypass rejection, and failure-path test suite for Install-VbNextVS.ps1 (IDE-4 Stage 3).
    Runs without modifying any existing Visual Studio hive or using host-validation bypasses.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ValidBundleZipPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$installer = Join-Path $PSScriptRoot 'Install-VbNextVS.ps1'
if (-not (Test-Path -LiteralPath $installer -PathType Leaf)) { throw "Installer not found: $installer" }

$pf86 = [Environment]::GetEnvironmentVariable('ProgramFiles(x86)')
$vswhere = Join-Path $pf86 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path -LiteralPath $vswhere -PathType Leaf)) { throw "vswhere.exe not found: $vswhere" }
$vsRaw = (& $vswhere -all -prerelease -products * -format json) -join [char]10
$vsParsed = $vsRaw | ConvertFrom-Json
$vsAll = @()
if ($null -ne $vsParsed) { foreach ($v in $vsParsed) { $vsAll += $v } }
$vs18 = @($vsAll | Where-Object { [string]$_.installationVersion -like '18.*' })
$supportedVs = @($vs18 | Where-Object { [string]$_.installationVersion -eq '18.13.12503.80' }) | Select-Object -First 1
if (-not $supportedVs) { throw "Verified VS 18.13.12503.80 instance not found for safety test suite." }
$unverifiedVs = @($vs18 | Where-Object { [string]$_.installationVersion -ne '18.13.12503.80' }) | Select-Object -First 1

$work = Join-Path ([System.IO.Path]::GetTempPath()) ("vbnext_inst_tests_" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work -Force | Out-Null

$passCount = 0

function Assert-Rejects {
    param([string]$Name, [string[]]$ArgList, [string]$ExpectedToken)
    $prev = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $out = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $installer @ArgList 2>&1
        $code = $LASTEXITCODE
    } finally { $ErrorActionPreference = $prev }
    $txt = ($out | Out-String).Trim()
    if ($code -eq 0) { throw "SAFETY_TEST_FAILED [$Name]: installer unexpectedly succeeded!" }
    if ($txt -notmatch [regex]::Escape($ExpectedToken)) {
        throw "SAFETY_TEST_WRONG_ERROR [$Name]: expected '$ExpectedToken', got: $txt"
    }
    $script:passCount++
    Write-Output "SAFETY_TEST_PASS [$Name]: rejected -> $ExpectedToken"
}

try {
    # 1-3: RootSuffix and protected-hive guards
    Assert-Rejects -Name 'EmptyRootSuffix' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', '   ', '-DryRunValidationOnly') -ExpectedToken '[INVALID_ROOT_SUFFIX]'
    Assert-Rejects -Name 'TraversalRootSuffix' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', '..\Normal', '-DryRunValidationOnly') -ExpectedToken '[INVALID_ROOT_SUFFIX]'
    Assert-Rejects -Name 'ProtectedVbNextStable' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextStable', '-DryRunValidationOnly') -ExpectedToken '[PROTECTED_HIVE]'

    # 4-7: Targeted negative tests for removed host-validation bypasses
    Assert-Rejects -Name 'RemovedVsVersionOverrideParam' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextUnitTest1', '-VsVersionOverride', '18.13.12503.80', '-DryRunValidationOnly') -ExpectedToken 'VsVersionOverride'
    Assert-Rejects -Name 'RemovedAllowUnverifiedHostVersionParam' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextUnitTest1', '-AllowUnverifiedHostVersion', '-DryRunValidationOnly') -ExpectedToken 'AllowUnverifiedHostVersion'
    Assert-Rejects -Name 'FakeVsInstallPathRejected' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextUnitTest1', '-VsInstallPath', $work, '-DryRunValidationOnly') -ExpectedToken '[UNVERIFIED_HOST_PATH]'
    Assert-Rejects -Name 'VsInstallPathInstanceIdMismatch' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextUnitTest1', '-VsInstallPath', [string]$supportedVs.installationPath, '-InstanceId', 'deadbeef', '-DryRunValidationOnly') -ExpectedToken '[HOST_IDENTITY_MISMATCH]'

    if ($unverifiedVs) {
        Assert-Rejects -Name 'UnverifiedInstalledHostPathRejected' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextUnitTest1', '-VsInstallPath', [string]$unverifiedVs.installationPath, '-DryRunValidationOnly') -ExpectedToken '[UNVERIFIED_HOST_VERSION]'
        Assert-Rejects -Name 'UnverifiedInstalledHostInstanceIdRejected' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextUnitTest1', '-InstanceId', [string]$unverifiedVs.instanceId, '-DryRunValidationOnly') -ExpectedToken '[UNVERIFIED_HOST_VERSION]'
    }

    # Package integrity verification on real verified host
    $badZip = Join-Path $work 'corrupt.zip'
    [System.IO.File]::WriteAllText($badZip, 'not-a-real-zip')
    [System.IO.File]::WriteAllText("$badZip.sha256", "0000000000000000000000000000000000000000000000000000000000000000 *corrupt.zip" + [char]10)
    Assert-Rejects -Name 'CorruptedPackageIntegrity' -ArgList @('-BundleZipPath', $badZip, '-RootSuffix', 'VbNextUnitTest2', '-VsInstallPath', [string]$supportedVs.installationPath, '-DryRunValidationOnly') -ExpectedToken '[PACKAGE_INTEGRITY_FAILED]'

    # Unowned hive collision on real verified host instanceId using ephemeral suffix
    $unownedSuffix = 'VbNextUnowned_' + ([Guid]::NewGuid().ToString('N').Substring(0, 8))
    $unownedHive = Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\18.0_$($supportedVs.instanceId)$unownedSuffix"
    New-Item -ItemType Directory -Path $unownedHive -Force | Out-Null
    try {
        Assert-Rejects -Name 'UnownedHiveCollision' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', $unownedSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', (Join-Path $work 'state_unowned'), '-DryRunValidationOnly') -ExpectedToken '[HIVE_COLLISION_UNOWNED]'
    } finally {
        Remove-Item -LiteralPath $unownedHive -Recurse -Force -ErrorAction SilentlyContinue
    }

    # Controlled early failure state recording
    $failStateRoot = Join-Path $work 'state_fail'
    Assert-Rejects -Name 'MidInstallFailureState' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextFailSim', '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $failStateRoot, '-FailureInjectionStage', 'BeforeMutation', '-DryRunValidationOnly') -ExpectedToken '[SIMULATED_FAILURE]'
    $failState = Get-Content -LiteralPath (Join-Path $failStateRoot 'install-state.json') -Raw | ConvertFrom-Json
    if ($failState.status -ne 'Failed' -or $failState.launchReady -ne $false) {
        throw "Expected install-state.json status='Failed' and launchReady=false, got status='$($failState.status)' launchReady='$($failState.launchReady)'"
    }
    $passCount++
    Write-Output "SAFETY_TEST_PASS [RecoverableFailureStateRecorded]: status=$($failState.status) launchReady=$($failState.launchReady)"

    # Explicit verified VsInstallPath succeeds in DryRunValidationOnly and scopes ImportBefore to real verified host instanceId
    $dryStateRoot = Join-Path $work 'state_dry'
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $installer -BundleZipPath $ValidBundleZipPath -RootSuffix 'VbNextDryTest' -VsInstallPath ([string]$supportedVs.installationPath) -StateRoot $dryStateRoot -DryRunValidationOnly
    if ($LASTEXITCODE -ne 0) { throw "DryRunValidationOnly failed" }
    $dryState = Get-Content -LiteralPath (Join-Path $dryStateRoot 'install-state.json') -Raw | ConvertFrom-Json
    if ($dryState.status -ne 'DryRunValidated' -or $dryState.launchReady -ne $false -or $dryState.msbuildImportFiles.Count -ne 3) {
        throw "Unexpected DryRun state or MSBuild file count"
    }
    $expectedHive = "VisualStudio.18.0_$($supportedVs.instanceId)VbNextDryTest"
    foreach ($mf in $dryState.msbuildImportFiles) {
        $txt = Get-Content -LiteralPath $mf -Raw
        if ($txt -notmatch [regex]::Escape($expectedHive)) {
            throw "MSBuild ImportBefore file missing strict RoslynHive condition ($expectedHive): $mf"
        }
    }
    $passCount++
    Write-Output "SAFETY_TEST_PASS [ExplicitVerifiedVsInstallPathAndMsBuildScoping]: 3/3 files strictly gated on RoslynHive='$expectedHive'"
    Write-Output "ALL_INSTALLER_SAFETY_TESTS_PASSED: $passCount/$passCount"
} finally {
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
}
