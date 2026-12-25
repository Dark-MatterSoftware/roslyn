<#
.SYNOPSIS
    Automated safety, host-validation, launcher, rollback, uninstall, and failure-path
    test suite for the VB.Next Visual Studio installer & lifecycle scripts (IDE-4 Stage 3/4).
    Runs without modifying any existing Visual Studio hive or using host-validation bypasses.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ValidBundleZipPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

. (Join-Path $PSScriptRoot 'VbNext.Installer.Common.ps1')

$installer = Join-Path $PSScriptRoot 'Install-VbNextVS.ps1'
$launcher  = Join-Path $PSScriptRoot 'Launch-VbNextVS.ps1'
$rollback  = Join-Path $PSScriptRoot 'Rollback-VbNextVS.ps1'
$uninstall = Join-Path $PSScriptRoot 'Uninstall-VbNextVS.ps1'
$restore   = Join-Path $PSScriptRoot 'Restore-VbNextVS.ps1'
$refresh   = Join-Path $PSScriptRoot 'Refresh-VbNextVS.ps1'

foreach ($s in @($installer, $launcher, $rollback, $uninstall, $restore, $refresh)) {
    if (-not (Test-Path -LiteralPath $s -PathType Leaf)) { throw "Required script not found: $s" }
}

$pf86 = [Environment]::GetEnvironmentVariable('ProgramFiles(x86)')
$vswhere = Join-Path $pf86 'Microsoft Visual Studio\Installer\vswhere.exe'
if (-not (Test-Path -LiteralPath $vswhere -PathType Leaf)) { throw "vswhere.exe not found: $vswhere" }
$vsRaw = (& $vswhere -all -prerelease -products * -format json) -join [char]10
$vsParsed = $vsRaw | ConvertFrom-Json
$vsAll = @()
if ($null -ne $vsParsed) { foreach ($v in $vsParsed) { $vsAll += $v } }
$vs18 = @($vsAll | Where-Object { [string]$_.installationVersion -like '18.*' })
$supportedVs = @($vs18 | Where-Object { $script:VbNextSupportedVsVersions -contains [string]$_.installationVersion }) | Select-Object -First 1
if (-not $supportedVs) { throw "No built-in verified VS instance ($($script:VbNextSupportedVsVersions -join ', ')) found for safety test suite." }
$unverifiedVs = @($vs18 | Where-Object { $script:VbNextSupportedVsVersions -notcontains [string]$_.installationVersion }) | Select-Object -First 1

$work = Join-Path ([System.IO.Path]::GetTempPath()) ("vbnext_inst_tests_" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work -Force | Out-Null

$passCount = 0

function Assert-ScriptRejects {
    param(
        [string]$ScriptPath,
        [string]$Name,
        [string[]]$ArgList,
        [string]$ExpectedToken,
        [string[]]$AdditionalTokens = @()
    )
    $prev = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $out = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $ScriptPath @ArgList 2>&1
        $code = $LASTEXITCODE
    } finally { $ErrorActionPreference = $prev }
    $txt = ($out | Out-String).Trim()
    if ($code -eq 0) { throw "SAFETY_TEST_FAILED [$Name]: script unexpectedly succeeded! Output: $txt" }
    if ($txt -notmatch [regex]::Escape($ExpectedToken)) {
        throw "SAFETY_TEST_WRONG_ERROR [$Name]: expected '$ExpectedToken', got: $txt"
    }
    foreach ($at in $AdditionalTokens) { if ($txt -notmatch [regex]::Escape($at)) { throw "SAFETY_TEST_MISSING_TOKEN [$Name]: expected '$at', got: $txt" } }
    $script:passCount++
    Write-Output "SAFETY_TEST_PASS [$Name]: rejected -> $ExpectedToken"
}

function Assert-ScriptSucceeds {
    param(
        [string]$ScriptPath,
        [string]$Name,
        [string[]]$ArgList,
        [string]$ExpectedToken
    )
    $prev = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $out = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $ScriptPath @ArgList 2>&1
        $code = $LASTEXITCODE
    } finally { $ErrorActionPreference = $prev }
    $txt = ($out | Out-String).Trim()
    if ($code -ne 0) { throw "SAFETY_TEST_FAILED [$Name]: script failed with exit code $code! Output: $txt" }
    if ($txt -notmatch [regex]::Escape($ExpectedToken)) {
        throw "SAFETY_TEST_WRONG_OUTPUT [$Name]: expected '$ExpectedToken', got: $txt"
    }
    $script:passCount++
    Write-Output "SAFETY_TEST_PASS [$Name]: succeeded -> $ExpectedToken"
}

# Helper to build a synthetic owned hive fixture (no VS launch, cleaned up in finally)
function New-SyntheticOwnedFixture {
    param(
        [string]$Suffix,
        [string]$StateRoot,
        [string]$VsixVer = '1.0.0.4',
        [string]$Status = 'Verified',
        [bool]$LaunchReady = $true,
        [string]$RecordedHostVersion = [string]$supportedVs.installationVersion
    )
    $instId = [string]$supportedVs.instanceId
    $vsPath = [string]$supportedVs.installationPath
    $p = Get-VbNextInstallPaths -InstanceId $instId -MajorVersion 18 -RootSuffix $Suffix -StateRoot $StateRoot
    New-Item -ItemType Directory -Path $p.dmsTarget -Force | Out-Null
    New-Item -ItemType Directory -Path $p.hiveRoam -Force | Out-Null
    New-Item -ItemType Directory -Path $p.settingsDirPath -Force | Out-Null
    New-Item -ItemType Directory -Path $p.mefCache -Force | Out-Null
    New-Item -ItemType Directory -Path $p.stateRoot -Force | Out-Null

    foreach ($ext in $script:VbNextExtensionRegistrations) {
        $dir = Join-Path $p.dmsTarget "$($ext.Name)\$VsixVer"
        New-Item -ItemType Directory -Path $dir -Force | Out-Null
        [System.IO.File]::WriteAllText((Join-Path $dir 'extension.vsixmanifest'), '<PackageManifest />', $script:VbNextUtf8NoBom)
    }
    $compDir = Join-Path $p.dmsTarget "VB.Next Compilers\$VsixVer"
    foreach ($bin in @('vbc.exe', 'csc.exe', 'Microsoft.Build.Tasks.CodeAnalysis.dll')) {
        [System.IO.File]::WriteAllText((Join-Path $compDir $bin), 'stub', $script:VbNextUtf8NoBom)
    }
    [System.IO.File]::WriteAllText($p.mergedConfig, '<configuration />', $script:VbNextUtf8NoBom)

    $owner = [ordered]@{
        managedBy      = 'VB.Next-Installer'
        createdUtc     = (Get-Date).ToUniversalTime().ToString('o')
        rootSuffix     = $Suffix
        hiveLeaf       = $p.hiveLeaf
        roslynHive     = $p.roslynHive
        hostInstanceId = $instId
        stateRoot      = $p.stateRoot
        vsixVersion    = $VsixVer
        sourceCommit   = 'testcommit'
    }
    Write-VbNextJsonFile -Path $p.ownerMarkerPath -Object $owner

    $extDigest = (Get-VbNextDirectoryDigest -DirPath $p.dmsTarget).digest
    $imports = @(Write-VbNextMsBuildImportBeforeFiles -HiveName $p.roslynHive -CompilerDir $compDir -MsBuildUserRoot $p.msBuildUserRoot)

    $state = [ordered]@{
        schemaVersion             = '1.1'
        status                    = $Status
        launchReady               = $LaunchReady
        rootSuffix                = $Suffix
        hiveLeaf                  = $p.hiveLeaf
        roslynHive                = $p.roslynHive
        hiveLocalPath             = $p.hiveLocal
        hiveRoamPath              = $p.hiveRoam
        settingsDirPath           = $p.settingsDirPath
        hostInstanceId            = $instId
        hostVersion               = $RecordedHostVersion
        hostInstallationPath      = $vsPath
        bundleZipPath             = $ValidBundleZipPath
        bundleZipSha256           = 'testsha'
        productVersion            = '1.0.0-preview.4'
        buildIdentity             = '1.0.0-preview.4-dev.test'
        internalVsixVersion       = $VsixVer
        inventoryDigest           = 'testinv'
        installedExtensionsDigest = $extDigest
        sourceCommit              = 'testcommit'
        shortcuts                 = @()
        msbuildImportFiles        = $imports
        hostCompatScan            = [ordered]@{
            blocking                  = 0
            findingCount              = 0
            hostInstanceId            = $instId
            hostVersion               = $RecordedHostVersion
            hostInstallationPath      = $vsPath
            internalVsixVersion       = $VsixVer
            installedExtensionsDigest = $extDigest
            mergedConfigSha256        = (Get-FileHash -LiteralPath $p.mergedConfig -Algorithm SHA256).Hash
            scannedAtUtc              = (Get-Date).ToUniversalTime().ToString('o')
        }
    }
    Write-VbNextJsonFile -Path $p.stateFilePath -Object $state

    $pin = [ordered]@{
        schemaVersion             = '1.0'
        status                    = $Status
        launchReady               = $LaunchReady
        rootSuffix                = $Suffix
        hiveLeaf                  = $p.hiveLeaf
        roslynHive                = $p.roslynHive
        hostInstanceId            = $instId
        hostVersion               = $RecordedHostVersion
        hostInstallationPath      = $vsPath
        internalVsixVersion       = $VsixVer
        inventoryDigest           = 'testinv'
        installedExtensionsDigest = $extDigest
        hostCompatScanBlocking    = 0
    }
    Write-VbNextJsonFile -Path $p.pinFilePath -Object $pin

    return [ordered]@{ paths = $p; state = $state; pin = $pin; compilerDir = $compDir; extDigest = $extDigest }
}

function Remove-SyntheticFixture {
    param($Fixture)
    if ($null -eq $Fixture) { return }
    $p = $Fixture.paths
    foreach ($mf in $p.msBuildImportFiles) {
        if (Test-Path -LiteralPath $mf) { Remove-Item -LiteralPath $mf -Force -ErrorAction SilentlyContinue }
    }
    foreach ($d in @($p.hiveLocal, $p.hiveRoam, $p.settingsDirPath, $p.stateRoot)) {
        if (Test-Path -LiteralPath $d) { Remove-Item -LiteralPath $d -Recurse -Force -ErrorAction SilentlyContinue }
    }
}

try {
    # =========================================================================
    # SECTION A: INSTALLER SAFETY, HOST VALIDATION & PUBLIC INTERFACE TESTS
    # =========================================================================
    Assert-ScriptRejects -ScriptPath $installer -Name 'EmptyRootSuffix' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', '   ', '-DryRunValidationOnly') -ExpectedToken '[INVALID_ROOT_SUFFIX]'
    Assert-ScriptRejects -ScriptPath $installer -Name 'TraversalRootSuffix' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', '..\Normal', '-DryRunValidationOnly') -ExpectedToken '[INVALID_ROOT_SUFFIX]'
    Assert-ScriptRejects -ScriptPath $installer -Name 'ProtectedVbNextStable' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextStable', '-DryRunValidationOnly') -ExpectedToken '[PROTECTED_HIVE]'
    Assert-ScriptRejects -ScriptPath $installer -Name 'ProtectedRoslynDev' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'RoslynDev', '-DryRunValidationOnly') -ExpectedToken '[PROTECTED_HIVE]'

    # Removed bypass & test-only public parameters
    Assert-ScriptRejects -ScriptPath $installer -Name 'RemovedVsVersionOverrideParam' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextUnitTest1', '-VsVersionOverride', '18.13.12503.80', '-DryRunValidationOnly') -ExpectedToken 'VsVersionOverride'
    Assert-ScriptRejects -ScriptPath $installer -Name 'RemovedAllowUnverifiedHostVersionParam' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextUnitTest1', '-AllowUnverifiedHostVersion', '-DryRunValidationOnly') -ExpectedToken 'AllowUnverifiedHostVersion'
    Assert-ScriptRejects -ScriptPath $installer -Name 'RemovedPublicFailureInjectionStageParam' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextUnitTest1', '-FailureInjectionStage', 'BeforeMutation', '-DryRunValidationOnly') -ExpectedToken 'FailureInjectionStage'

    Assert-ScriptRejects -ScriptPath $installer -Name 'FakeVsInstallPathRejected' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextUnitTest1', '-VsInstallPath', $work, '-DryRunValidationOnly') -ExpectedToken '[UNVERIFIED_HOST_PATH]'
    Assert-ScriptRejects -ScriptPath $installer -Name 'VsInstallPathInstanceIdMismatch' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextUnitTest1', '-VsInstallPath', [string]$supportedVs.installationPath, '-InstanceId', 'deadbeef', '-DryRunValidationOnly') -ExpectedToken '[HOST_IDENTITY_MISMATCH]'

    if ($unverifiedVs) {
        Assert-ScriptRejects -ScriptPath $installer -Name 'UnverifiedInstalledHostPathRejected' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextUnitTest1', '-VsInstallPath', [string]$unverifiedVs.installationPath, '-DryRunValidationOnly') -ExpectedToken '[UNVERIFIED_HOST_VERSION]'
        Assert-ScriptRejects -ScriptPath $installer -Name 'UnverifiedInstalledHostInstanceIdRejected' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextUnitTest1', '-InstanceId', [string]$unverifiedVs.instanceId, '-DryRunValidationOnly') -ExpectedToken '[UNVERIFIED_HOST_VERSION]'
    }

    # Package integrity verification
    $badZip = Join-Path $work 'corrupt.zip'
    [System.IO.File]::WriteAllText($badZip, 'not-a-real-zip')
    [System.IO.File]::WriteAllText("$badZip.sha256", "0000000000000000000000000000000000000000000000000000000000000000 *corrupt.zip" + [char]10)
    Assert-ScriptRejects -ScriptPath $installer -Name 'CorruptedPackageIntegrity' -ArgList @('-BundleZipPath', $badZip, '-RootSuffix', 'VbNextUnitTest2', '-VsInstallPath', [string]$supportedVs.installationPath, '-DryRunValidationOnly') -ExpectedToken '[PACKAGE_INTEGRITY_FAILED]'

    # Unowned hive collision
    $unownedSuffix = 'VbNextUnowned_' + ([Guid]::NewGuid().ToString('N').Substring(0, 8))
    $unownedHive = Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\18.0_$($supportedVs.instanceId)$unownedSuffix"
    New-Item -ItemType Directory -Path $unownedHive -Force | Out-Null
    try {
        Assert-ScriptRejects -ScriptPath $installer -Name 'UnownedHiveCollision' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', $unownedSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', (Join-Path $work 'state_unowned'), '-DryRunValidationOnly') -ExpectedToken '[HIVE_COLLISION_UNOWNED]'
    } finally {
        Remove-Item -LiteralPath $unownedHive -Recurse -Force -ErrorAction SilentlyContinue
    }

    # Controlled early failure via isolated test-only hook (NOT a public CLI parameter)
    $failStateRoot = Join-Path $work 'state_fail'
    New-Item -ItemType Directory -Path $failStateRoot -Force | Out-Null
    $faultCfgPath = Join-Path $failStateRoot 'test-fault.json'
    Write-VbNextJsonFile -Path $faultCfgPath -Object ([ordered]@{
        testHarness = 'Test-VbNextVsInstaller'
        stage       = 'BeforeMutation'
        token       = '[SIMULATED_FAILURE]'
        message     = 'Isolated test fault before mutation'
        oneShot     = $true
    })
    $prevFaultEnv = $env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG
    try {
        $env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG = $faultCfgPath
        Assert-ScriptRejects -ScriptPath $installer -Name 'IsolatedTestFaultBeforeMutation' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextFailSim', '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $failStateRoot, '-DryRunValidationOnly') -ExpectedToken '[SIMULATED_FAILURE]'
    } finally {
        if ($null -eq $prevFaultEnv) { Remove-Item Env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG -ErrorAction SilentlyContinue } else { $env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG = $prevFaultEnv }
    }
    $failState = Get-Content -LiteralPath (Join-Path $failStateRoot 'install-state.json') -Raw | ConvertFrom-Json
    $failPin = Get-Content -LiteralPath (Join-Path $failStateRoot 'host-pin.json') -Raw | ConvertFrom-Json
    if ($failState.status -ne 'Failed' -or $failState.launchReady -ne $false -or $failPin.status -ne 'Failed' -or $failPin.launchReady -ne $false) {
        throw "Expected Failed/launchReady=false in both install-state.json and host-pin.json"
    }
    $passCount++
    Write-Output "SAFETY_TEST_PASS [RecoverableFailureStateAndPinRecorded]: state=$($failState.status)/$($failState.launchReady) pin=$($failPin.status)/$($failPin.launchReady)"

    # DryRunValidationOnly + MSBuild scoping
    $dryStateRoot = Join-Path $work 'state_dry'
    Assert-ScriptSucceeds -ScriptPath $installer -Name 'ExplicitVerifiedVsInstallPathDryRun' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextDryTest', '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $dryStateRoot, '-DryRunValidationOnly') -ExpectedToken 'DRYRUN_VALIDATED:'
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
    Write-Output "SAFETY_TEST_PASS [MsBuildScopingStrict]: 3/3 files strictly gated on RoslynHive='$expectedHive'"

    # =========================================================================
    # SECTION B: LAUNCHER FAIL-CLOSED & VALIDATION TESTS
    # =========================================================================
    Assert-ScriptRejects -ScriptPath $launcher -Name 'LauncherRejectsProtectedVbNextStable' -ArgList @('-RootSuffix', 'VbNextStable', '-DryRun') -ExpectedToken '[PROTECTED_HIVE]'

    $launchSuffix = 'VbNextLTest_' + ([Guid]::NewGuid().ToString('N').Substring(0, 8))
    $launchStateRoot = Join-Path $work 'state_launch'
    $fx = $null
    try {
        $fx = New-SyntheticOwnedFixture -Suffix $launchSuffix -StateRoot $launchStateRoot

        # Valid verified install approves DryRun launch
        Assert-ScriptSucceeds -ScriptPath $launcher -Name 'LauncherApprovesVerifiedReadyInstall' -ArgList @('-RootSuffix', $launchSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $launchStateRoot, '-DryRun') -ExpectedToken 'LAUNCH_DRYRUN_APPROVED:'

        # Enforce launchReady=false rejection even when status='Verified'
        $fx.state.launchReady = $false
        Write-VbNextJsonFile -Path $fx.paths.stateFilePath -Object $fx.state
        Assert-ScriptRejects -ScriptPath $launcher -Name 'LauncherRejectsVerifiedLaunchReadyFalse' -ArgList @('-RootSuffix', $launchSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $launchStateRoot, '-DryRun') -ExpectedToken '[LAUNCH_BLOCKED_NOT_READY]'
        $fx.state.launchReady = $true
        Write-VbNextJsonFile -Path $fx.paths.stateFilePath -Object $fx.state

        # Enforce non-Verified status rejection (Failed & InProgress & RollbackFailed)
        foreach ($badStatus in @('Failed', 'InProgress', 'RollbackFailed', 'DryRunValidated')) {
            $fx.state.status = $badStatus
            Write-VbNextJsonFile -Path $fx.paths.stateFilePath -Object $fx.state
            Assert-ScriptRejects -ScriptPath $launcher -Name "LauncherRejectsStatus_$badStatus" -ArgList @('-RootSuffix', $launchSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $launchStateRoot, '-DryRun') -ExpectedToken '[LAUNCH_BLOCKED_NOT_VERIFIED]'
        }
        $fx.state.status = 'Verified'
        Write-VbNextJsonFile -Path $fx.paths.stateFilePath -Object $fx.state

        # Enforce host-pin launchReady check
        $fx.pin.launchReady = $false
        Write-VbNextJsonFile -Path $fx.paths.pinFilePath -Object $fx.pin
        Assert-ScriptRejects -ScriptPath $launcher -Name 'LauncherRejectsPinNotReady' -ArgList @('-RootSuffix', $launchSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $launchStateRoot, '-DryRun') -ExpectedToken '[LAUNCH_BLOCKED_PIN_NOT_READY]'
        $fx.pin.launchReady = $true
        Write-VbNextJsonFile -Path $fx.paths.pinFilePath -Object $fx.pin

        # Enforce host version drift rejection
        $fx.state.hostVersion = '18.13.99999.0'
        Write-VbNextJsonFile -Path $fx.paths.stateFilePath -Object $fx.state
        Assert-ScriptRejects -ScriptPath $launcher -Name 'LauncherRejectsHostVersionDrift' -ArgList @('-RootSuffix', $launchSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $launchStateRoot, '-DryRun') -ExpectedToken '[HOST_VERSION_DRIFT]'
        $fx.state.hostVersion = [string]$supportedVs.installationVersion
        Write-VbNextJsonFile -Path $fx.paths.stateFilePath -Object $fx.state

        # Enforce package/payload corruption rejection (tamper a file)
        [System.IO.File]::WriteAllText((Join-Path $fx.compilerDir 'vbc.exe'), 'corrupted-bytes', $script:VbNextUtf8NoBom)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'LauncherRejectsCorruptedPayload' -ArgList @('-RootSuffix', $launchSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $launchStateRoot, '-DryRun') -ExpectedToken '[PAYLOAD_CORRUPTED]'
        [System.IO.File]::WriteAllText((Join-Path $fx.compilerDir 'vbc.exe'), 'stub', $script:VbNextUtf8NoBom)

        # Enforce compiler routing validation (delete one ImportBefore file)
        $firstImport = $fx.paths.msBuildImportFiles[0]
        $savedImport = Get-Content -LiteralPath $firstImport -Raw
        Remove-Item -LiteralPath $firstImport -Force
        Assert-ScriptRejects -ScriptPath $launcher -Name 'LauncherRejectsMissingCompilerRouting' -ArgList @('-RootSuffix', $launchSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $launchStateRoot, '-DryRun') -ExpectedToken '[COMPILER_ROUTING_MISSING]'
        [System.IO.File]::WriteAllText($firstImport, '<Project />', $script:VbNextUtf8NoBom)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'LauncherRejectsUnscopedCompilerRouting' -ArgList @('-RootSuffix', $launchSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $launchStateRoot, '-DryRun') -ExpectedToken '[COMPILER_ROUTING_UNSCOPED]'
        [System.IO.File]::WriteAllText($firstImport, $savedImport, $script:VbNextUtf8NoBom)

        # Enforce ownership marker validation
        Remove-Item -LiteralPath $fx.paths.ownerMarkerPath -Force
        Assert-ScriptRejects -ScriptPath $launcher -Name 'LauncherRejectsUnownedHive' -ArgList @('-RootSuffix', $launchSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $launchStateRoot, '-DryRun') -ExpectedToken '[HIVE_COLLISION_UNOWNED]'
    } finally {
        Remove-SyntheticFixture -Fixture $fx
    }

    # =========================================================================
    # SECTION C: ROLLBACK FAIL-CLOSED SAFETY TESTS
    # =========================================================================
    Assert-ScriptRejects -ScriptPath $rollback -Name 'RollbackRejectsProtectedVbNextStable' -ArgList @('-RootSuffix', 'VbNextStable') -ExpectedToken '[PROTECTED_HIVE]'

    $rbSuffix = 'VbNextRbTest_' + ([Guid]::NewGuid().ToString('N').Substring(0, 8))
    $rbStateRoot = Join-Path $work 'state_rb'
    $rbFx = $null
    try {
        $rbFx = New-SyntheticOwnedFixture -Suffix $rbSuffix -StateRoot $rbStateRoot

        # Missing snapshot rejected
        Assert-ScriptRejects -ScriptPath $rollback -Name 'RollbackRejectsMissingSnapshot' -ArgList @('-RootSuffix', $rbSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rbStateRoot) -ExpectedToken '[ROLLBACK_SNAPSHOT_MISSING]'

        # Corrupted snapshot rejected
        $snapDir = $rbFx.paths.prevSnapshotDir
        New-Item -ItemType Directory -Path (Join-Path $snapDir 'extensions') -Force | Out-Null
        [System.IO.File]::WriteAllText((Join-Path $snapDir 'extensions\dummy.txt'), 'original', $script:VbNextUtf8NoBom)
        Write-VbNextJsonFile -Path (Join-Path $snapDir 'install-state.json') -Object $rbFx.state
        Write-VbNextJsonFile -Path (Join-Path $snapDir 'snapshot-manifest.json') -Object ([ordered]@{
            schemaVersion               = '1.0'
            verified                    = $true
            rootSuffix                  = $rbSuffix
            hiveLeaf                    = $rbFx.paths.hiveLeaf
            roslynHive                  = $rbFx.paths.roslynHive
            hostInstanceId              = [string]$supportedVs.instanceId
            hostVersion                 = [string]$supportedVs.installationVersion
            previousProductVersion      = '1.0.0-preview.4'
            previousBuildIdentity       = '1.0.0-preview.4-dev.test'
            previousInternalVsixVersion = '1.0.0.4'
            previousInventoryDigest     = 'testinv'
            previousSourceCommit        = 'testcommit'
            extensionsDigest            = '0000000000000000000000000000000000000000000000000000000000000000'
        })
        Assert-ScriptRejects -ScriptPath $rollback -Name 'RollbackRejectsCorruptedSnapshot' -ArgList @('-RootSuffix', $rbSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rbStateRoot) -ExpectedToken '[ROLLBACK_SNAPSHOT_CORRUPTED]'

        # Unowned hive rejected
        Remove-Item -LiteralPath $rbFx.paths.ownerMarkerPath -Force
        Assert-ScriptRejects -ScriptPath $rollback -Name 'RollbackRejectsUnownedHive' -ArgList @('-RootSuffix', $rbSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rbStateRoot) -ExpectedToken '[HIVE_COLLISION_UNOWNED]'
    } finally {
        Remove-SyntheticFixture -Fixture $rbFx
    }

    # =========================================================================
    # SECTION D: UNINSTALL OWNERSHIP & ISOLATION SAFETY TESTS
    # =========================================================================
    Assert-ScriptRejects -ScriptPath $uninstall -Name 'UninstallRejectsProtectedVbNextStable' -ArgList @('-RootSuffix', 'VbNextStable') -ExpectedToken '[PROTECTED_HIVE]'
    Assert-ScriptRejects -ScriptPath $uninstall -Name 'UninstallRejectsMissingOwnership' -ArgList @('-RootSuffix', ('VbNextAbsent_' + ([Guid]::NewGuid().ToString('N').Substring(0, 8))), '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', (Join-Path $work 'state_absent')) -ExpectedToken '[OWNERSHIP_NOT_ESTABLISHED]'

    # Unowned hive must NOT be deleted by Uninstall
    $unownedUninstSuffix = 'VbNextUnownU_' + ([Guid]::NewGuid().ToString('N').Substring(0, 8))
    $unownedUninstHive = Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\18.0_$($supportedVs.instanceId)$unownedUninstSuffix"
    $sentinelFile = Join-Path $unownedUninstHive 'sentinel.txt'
    New-Item -ItemType Directory -Path $unownedUninstHive -Force | Out-Null
    [System.IO.File]::WriteAllText($sentinelFile, 'do-not-delete', $script:VbNextUtf8NoBom)
    try {
        Assert-ScriptRejects -ScriptPath $uninstall -Name 'UninstallRejectsUnownedHive' -ArgList @('-RootSuffix', $unownedUninstSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', (Join-Path $work 'state_unown_u')) -ExpectedToken '[HIVE_COLLISION_UNOWNED]'
        if (-not (Test-Path -LiteralPath $sentinelFile -PathType Leaf)) {
            throw "SAFETY_TEST_FAILED: Unowned hive sentinel file was deleted!"
        }
        $passCount++
        Write-Output "SAFETY_TEST_PASS [UninstallPreservedUnownedHiveSentinel]: untouched"
    } finally {
        Remove-Item -LiteralPath $unownedUninstHive -Recurse -Force -ErrorAction SilentlyContinue
    }

    # Owned uninstall via Restore-VbNextVS.ps1 -Action Uninstall removes ONLY owned resources (including shortcut)
    $uninstSuffix = 'VbNextUninst_' + ([Guid]::NewGuid().ToString('N').Substring(0, 8))
    $uninstStateRoot = Join-Path $work 'state_uninst'
    $uFx = $null
    try {
        $uFx = New-SyntheticOwnedFixture -Suffix $uninstSuffix -StateRoot $uninstStateRoot
        $fakeShortcut = Join-Path $work 'VB.Next Test.lnk'
        [System.IO.File]::WriteAllText($fakeShortcut, 'stub-lnk', $script:VbNextUtf8NoBom)
        $uFx.state.shortcuts = @($fakeShortcut)
        Write-VbNextJsonFile -Path $uFx.paths.stateFilePath -Object $uFx.state

        Assert-ScriptSucceeds -ScriptPath $restore -Name 'RestoreUninstallRemovesOwnedResources' -ArgList @('-Action', 'Uninstall', '-RootSuffix', $uninstSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $uninstStateRoot) -ExpectedToken 'UNINSTALL_COMPLETED:'

        foreach ($gone in @($uFx.paths.hiveLocal, $uFx.paths.hiveRoam, $uFx.paths.settingsDirPath, $uFx.paths.stateRoot, $fakeShortcut) + $uFx.paths.msBuildImportFiles) {
            if (Test-Path -LiteralPath $gone) {
                throw "SAFETY_TEST_FAILED: Owned resource remained after uninstall: $gone"
            }
        }
        $passCount++
        Write-Output "SAFETY_TEST_PASS [UninstallVerifiedCompleteOwnedRemoval]: hive, roaming, settings, state/pin, shortcut, and 3 ImportBefore files removed"
    } finally {
        Remove-SyntheticFixture -Fixture $uFx
    }

    # =========================================================================
    # SECTION E: STAGE 5 COMPATIBILITY BINDING & PUBLIC FAULT-HOOK EXCLUSION
    # =========================================================================
    $bindSuffix = 'VbNextBind_' + ([Guid]::NewGuid().ToString('N').Substring(0, 8))
    $bindStateRoot = Join-Path $work 'state_bind'
    $bFx = $null
    try {
        $bFx = New-SyntheticOwnedFixture -Suffix $bindSuffix -StateRoot $bindStateRoot
        Assert-ScriptSucceeds -ScriptPath $launcher -Name 'LaunchBoundCompatScanPasses' -ArgList @('-RootSuffix', $bindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $bindStateRoot, '-DryRun') -ExpectedToken 'LAUNCH_DRYRUN_APPROVED:'

        # 1) Mismatched compat hostInstanceId
        $bFx.state.hostCompatScan.hostInstanceId = 'deadbeef'
        Write-VbNextJsonFile -Path $bFx.paths.stateFilePath -Object $bFx.state
        Assert-ScriptRejects -ScriptPath $launcher -Name 'LaunchBlockedCompatHostInstanceIdMismatch' -ArgList @('-RootSuffix', $bindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $bindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'
        $bFx.state.hostCompatScan.hostInstanceId = [string]$supportedVs.instanceId

        # 2) Mismatched compat hostVersion
        $bFx.state.hostCompatScan.hostVersion = '18.13.99999.0'
        Write-VbNextJsonFile -Path $bFx.paths.stateFilePath -Object $bFx.state
        Assert-ScriptRejects -ScriptPath $launcher -Name 'LaunchBlockedCompatHostVersionMismatch' -ArgList @('-RootSuffix', $bindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $bindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'
        $bFx.state.hostCompatScan.hostVersion = [string]$supportedVs.installationVersion

        # 3) Mismatched compat installedExtensionsDigest
        $bFx.state.hostCompatScan.installedExtensionsDigest = '0000000000000000000000000000000000000000000000000000000000000000'
        Write-VbNextJsonFile -Path $bFx.paths.stateFilePath -Object $bFx.state
        Assert-ScriptRejects -ScriptPath $launcher -Name 'LaunchBlockedCompatInventoryDigestMismatch' -ArgList @('-RootSuffix', $bindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $bindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'
        $bFx.state.hostCompatScan.installedExtensionsDigest = $bFx.extDigest

        # 4) Mismatched compat mergedConfigSha256
        $bFx.state.hostCompatScan.mergedConfigSha256 = '1111111111111111111111111111111111111111111111111111111111111111'
        Write-VbNextJsonFile -Path $bFx.paths.stateFilePath -Object $bFx.state
        Assert-ScriptRejects -ScriptPath $launcher -Name 'LaunchBlockedCompatMergedConfigHashMismatch' -ArgList @('-RootSuffix', $bindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $bindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'
    } finally {
        Remove-SyntheticFixture -Fixture $bFx
    }

    # 5) Standalone public distribution copy (WITHOUT VbNext.Installer.TestHooks.ps1) ignores VBNEXT_INTERNAL_TEST_FAULT_CONFIG and runs self-contained
    $pubCopyDir = Join-Path $work 'public_dist_copy'
    New-Item -ItemType Directory -Path $pubCopyDir -Force | Out-Null
    foreach ($pf in @('VbNext.Installer.Common.ps1', 'Install-VbNextVS.ps1', 'Launch-VbNextVS.ps1', 'Rollback-VbNextVS.ps1', 'Uninstall-VbNextVS.ps1', 'Restore-VbNextVS.ps1')) {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $pf) -Destination (Join-Path $pubCopyDir $pf) -Force
    }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot '..\..\packaging\vs\Test-VbNextVsPackage.ps1') -Destination (Join-Path $pubCopyDir 'Test-VbNextVsPackage.ps1') -Force
    $pubStateRoot = Join-Path $work 'state_pub_nofault'
    New-Item -ItemType Directory -Path $pubStateRoot -Force | Out-Null
    $pubFaultCfg = Join-Path $pubStateRoot 'test-fault.json'
    Write-VbNextJsonFile -Path $pubFaultCfg -Object ([ordered]@{
        testHarness = 'Test-VbNextVsInstaller'
        stage       = 'BeforeMutation'
        token       = '[SIMULATED_FAILURE]'
        message     = 'Should be ignored in public distribution'
        oneShot     = $false
    })
    $prevPubFault = $env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG
    try {
        $env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG = $pubFaultCfg
        Assert-ScriptSucceeds -ScriptPath (Join-Path $pubCopyDir 'Install-VbNextVS.ps1') -Name 'PublicDistributionExcludesFaultHookAndIsSelfContained' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextPubDry', '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $pubStateRoot, '-DryRunValidationOnly') -ExpectedToken 'DRYRUN_VALIDATED:'
    } finally {
        if ($null -eq $prevPubFault) { Remove-Item Env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG -ErrorAction SilentlyContinue } else { $env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG = $prevPubFault }
    }

    # =========================================================================
    # SECTION F: FILE-LOCK PREFLIGHT & PROCESS-OWNERSHIP SAFEGUARDS (t640u)
    # =========================================================================
    $lockSuffix = 'VbNextLock_' + ([Guid]::NewGuid().ToString('N').Substring(0, 8))
    $lockStateRoot = Join-Path $work 'state_lock'
    $lFx = $null
    $lockProc = $null
    try {
        $lFx = New-SyntheticOwnedFixture -Suffix $lockSuffix -StateRoot $lockStateRoot
        $lSnapDir = $lFx.paths.prevSnapshotDir
        New-Item -ItemType Directory -Path (Join-Path $lSnapDir 'extensions') -Force | Out-Null
        [System.IO.File]::WriteAllText((Join-Path $lSnapDir 'extensions\dummy.txt'), 'snapshot-v1', $script:VbNextUtf8NoBom)
        $lSnapDig = (Get-VbNextDirectoryDigest -DirPath (Join-Path $lSnapDir 'extensions')).digest
        Write-VbNextJsonFile -Path (Join-Path $lSnapDir 'install-state.json') -Object $lFx.state
        Write-VbNextJsonFile -Path (Join-Path $lSnapDir 'snapshot-manifest.json') -Object ([ordered]@{ schemaVersion='1.0'; verified=$true; rootSuffix=$lockSuffix; hiveLeaf=$lFx.paths.hiveLeaf; roslynHive=$lFx.paths.roslynHive; hostInstanceId=[string]$supportedVs.instanceId; hostVersion=[string]$supportedVs.installationVersion; previousProductVersion='1.0.0-preview.4'; previousBuildIdentity='1.0.0-preview.4-dev.test'; previousInternalVsixVersion='1.0.0.4'; previousInventoryDigest='testinv'; previousSourceCommit='testcommit'; extensionsDigest=$lSnapDig })
        New-Item -ItemType Directory -Path (Split-Path -Parent $lFx.paths.hostCompatScanExe) -Force | Out-Null
        [System.IO.File]::WriteAllText($lFx.paths.hostCompatScanExe, 'placeholder', $script:VbNextUtf8NoBom)
        $lockedDll = Join-Path $lFx.paths.dmsTarget 'VB.Next Compilers\1.0.0.4\Microsoft.Build.Tasks.CodeAnalysis.dll'
        Set-Content -LiteralPath $lockedDll -Value 'synthetic-codeanalysis-task-dll' -Encoding ASCII
        $beforeLockDigest = (Get-VbNextDirectoryDigest -DirPath $lFx.paths.dmsTarget).digest
        $lFx.state.installedExtensionsDigest = $beforeLockDigest
        $lFx.state.hostCompatScan.installedExtensionsDigest = $beforeLockDigest
        Write-VbNextJsonFile -Path $lFx.paths.stateFilePath -Object $lFx.state
        $beforeStateRaw = Get-Content -LiteralPath $lFx.paths.stateFilePath -Raw
        $beforePinRaw = Get-Content -LiteralPath $lFx.paths.pinFilePath -Raw

        # Spawn an owned child process holding an exclusive lock on Microsoft.Build.Tasks.CodeAnalysis.dll
        $readyFile = Join-Path $work 'lock-ready.txt'
        $releaseFile = Join-Path $work 'lock-release.txt'
        $holderScript = Join-Path $work 'hold-lock.ps1'
        @(
            'param([string]$TargetFile, [string]$ReadyPath, [string]$ReleasePath)'
            '$fs = [System.IO.File]::Open($TargetFile, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)'
            'try {'
            '    Set-Content -LiteralPath $ReadyPath -Value $PID -Encoding ASCII'
            '    $deadline = (Get-Date).AddSeconds(90)'
            '    while (-not (Test-Path -LiteralPath $ReleasePath) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 100 }'
            '} finally {'
            '    $fs.Dispose()'
            '}'
        ) | Set-Content -LiteralPath $holderScript -Encoding UTF8

        $lockProc = Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + $holderScript + '"'), '-TargetFile', ('"' + $lockedDll + '"'), '-ReadyPath', ('"' + $readyFile + '"'), '-ReleasePath', ('"' + $releaseFile + '"')) -PassThru -WindowStyle Hidden
        $waitUntil = (Get-Date).AddSeconds(15)
        while (-not (Test-Path -LiteralPath $readyFile) -and (Get-Date) -lt $waitUntil) { Start-Sleep -Milliseconds 100 }
        if (-not (Test-Path -LiteralPath $readyFile)) { throw 'Controlled file-lock holder did not signal ready.' }
        $holderPid = [int]$lockProc.Id

        # 1) Upgrade preflight rejects with [TARGET_RESOURCES_LOCKED], reports file & PID, does NOT kill holder, preserves Verified state
        Assert-ScriptRejects -ScriptPath $installer -Name 'UpgradePreflightRejectsLockedDll' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', $lockSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $lockStateRoot) -ExpectedToken '[TARGET_RESOURCES_LOCKED]' -AdditionalTokens @('Microsoft.Build.Tasks.CodeAnalysis.dll', "PID=$holderPid")

        $lockProc.Refresh()
        if ($lockProc.HasExited) { throw 'FAIL [UpgradePreflightDoesNotKillProcess]: Lock holder process was terminated!' }
        $afterUpgState = Get-Content -LiteralPath $lFx.paths.stateFilePath -Raw
        $afterUpgPin = Get-Content -LiteralPath $lFx.paths.pinFilePath -Raw
        if ($afterUpgState -ne $beforeStateRaw -or $afterUpgPin -ne $beforePinRaw -or -not (Test-Path -LiteralPath $lockedDll -PathType Leaf)) {
            throw 'FAIL [UpgradePreflightPreservesExistingInstallation]: State, pin, or extensions digest changed during rejected upgrade preflight!'
        }
        $script:passCount++
        Write-Output 'PASS: UpgradePreflightPreservesStateAndProcess'

        # 2) Rollback preflight rejects with [TARGET_RESOURCES_LOCKED], does NOT kill holder, preserves Verified state
        Assert-ScriptRejects -ScriptPath $rollback -Name 'RollbackPreflightRejectsLockedDll' -ArgList @('-RootSuffix', $lockSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $lockStateRoot) -ExpectedToken '[TARGET_RESOURCES_LOCKED]' -AdditionalTokens @('Microsoft.Build.Tasks.CodeAnalysis.dll', "PID=$holderPid")

        $lockProc.Refresh()
        if ($lockProc.HasExited) { throw 'FAIL [RollbackPreflightDoesNotKillProcess]: Lock holder process was terminated!' }
        $afterRbState = Get-Content -LiteralPath $lFx.paths.stateFilePath -Raw
        $afterRbPin = Get-Content -LiteralPath $lFx.paths.pinFilePath -Raw
        if ($afterRbState -ne $beforeStateRaw -or $afterRbPin -ne $beforePinRaw -or -not (Test-Path -LiteralPath $lockedDll -PathType Leaf)) {
            throw 'FAIL [RollbackPreflightPreservesState]: State, pin, or extensions digest changed during rejected rollback preflight!'
        }
        $script:passCount++
        Write-Output 'PASS: RollbackPreflightPreservesStateAndProcess'

        # 3) Uninstall preflight rejects with [TARGET_RESOURCES_LOCKED], does NOT kill holder, preserves all owned resources
        Assert-ScriptRejects -ScriptPath $uninstall -Name 'UninstallPreflightRejectsLockedFile' -ArgList @('-RootSuffix', $lockSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $lockStateRoot) -ExpectedToken '[TARGET_RESOURCES_LOCKED]' -AdditionalTokens @('Microsoft.Build.Tasks.CodeAnalysis.dll', "PID=$holderPid")

        $lockProc.Refresh()
        if ($lockProc.HasExited) { throw 'FAIL [UninstallPreflightDoesNotKillProcess]: Lock holder process was terminated!' }
        if (-not (Test-Path -LiteralPath $lFx.paths.hiveLocal) -or -not (Test-Path -LiteralPath $lFx.paths.stateFilePath) -or -not (Test-Path -LiteralPath $lFx.paths.msBuildImportFiles[0])) {
            throw 'FAIL [UninstallPreflightPreservesOwnedResources]: Owned resources were deleted despite lock rejection!'
        }
        $script:passCount++
        Write-Output 'PASS: UninstallPreflightPreservesResourcesAndProcess'

        # 4) Release controlled lock and verify Uninstall succeeds cleanly
        Set-Content -LiteralPath $releaseFile -Value 'release' -Encoding ASCII
        $null = $lockProc.WaitForExit(10000)
        if (-not $lockProc.HasExited) { Stop-Process -Id $lockProc.Id -Force -ErrorAction SilentlyContinue }
        $lockProc = $null
        $postReleaseDigest = (Get-VbNextDirectoryDigest -DirPath $lFx.paths.dmsTarget).digest
        if ($postReleaseDigest -ne $beforeLockDigest) { throw "FAIL [PostLockReleaseDigestPreserved]: expected $beforeLockDigest, got $postReleaseDigest" }
        $script:passCount++
        Write-Output "SAFETY_TEST_PASS [PostLockReleaseDigestPreserved]: digest=$postReleaseDigest"
        Assert-ScriptSucceeds -ScriptPath $uninstall -Name 'UninstallSucceedsAfterLockReleased' -ArgList @('-RootSuffix', $lockSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $lockStateRoot) -ExpectedToken 'UNINSTALL_COMPLETED:'
    } finally {
        if ($null -ne $lockProc) {
            try { if (-not $lockProc.HasExited) { Stop-Process -Id $lockProc.Id -Force -ErrorAction SilentlyContinue } } catch { }
        }
        Remove-SyntheticFixture -Fixture $lFx
    }

    # =========================================================================
    # SECTION G: STAGE 6 HOST-VERSION DRIFT & REFRESHFORVSUPDATE TESTS (t642u)
    # =========================================================================
    Assert-ScriptRejects -ScriptPath $restore -Name 'RefreshRejectsProtectedVbNextStable' -ArgList @('-Action', 'RefreshForVsUpdate', '-RootSuffix', 'VbNextStable') -ExpectedToken '[PROTECTED_HIVE]'

    $refSuffix = 'VbNextRef_' + ([Guid]::NewGuid().ToString('N').Substring(0, 8))
    $refStateRoot = Join-Path $work 'state_refresh'
    $rFx = $null
    $refLockProc = $null
    try {
        $rFx = New-SyntheticOwnedFixture -Suffix $refSuffix -StateRoot $refStateRoot

        # Extract real HostCompatScan tools from ValidBundleZipPath for genuine refresh validation
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $bundleZip = [System.IO.Compression.ZipFile]::OpenRead($ValidBundleZipPath)
        try {
            $toolsPrefix = 'tools/HostCompatScan/'
            New-Item -ItemType Directory -Path $rFx.paths.toolsDir -Force | Out-Null
            foreach ($entry in $bundleZip.Entries) {
                if ($entry.FullName.StartsWith($toolsPrefix, [System.StringComparison]::OrdinalIgnoreCase) -and -not [string]::IsNullOrEmpty($entry.Name)) {
                    $rel = $entry.FullName.Substring($toolsPrefix.Length).Replace('/', '\')
                    $dest = Join-Path $rFx.paths.toolsDir $rel
                    $destDir = Split-Path -Parent $dest
                    if (-not (Test-Path -LiteralPath $destDir)) { New-Item -ItemType Directory -Path $destDir -Force | Out-Null }
                    [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $dest, $true)
                }
            }
        } finally {
            $bundleZip.Dispose()
        }

        # Populate a synthetic rollback snapshot to verify RefreshForVsUpdate preserves it
        $refSnapDir = $rFx.paths.prevSnapshotDir
        New-Item -ItemType Directory -Path $refSnapDir -Force | Out-Null
        $snapSentinel = Join-Path $refSnapDir 'snapshot-sentinel.txt'
        [System.IO.File]::WriteAllText($snapSentinel, 'preserve-me-across-refresh', $script:VbNextUtf8NoBom)
        $rFx.state.rollbackSnapshotPath = $refSnapDir
        Write-VbNextJsonFile -Path $rFx.paths.stateFilePath -Object $rFx.state

        # 1) Incompatible / unverified host rejected without approval record
        if ($null -ne $unverifiedVs) {
            Assert-ScriptRejects -ScriptPath $restore -Name 'RefreshRejectsUnverifiedHostWithoutApproval' -ArgList @('-Action', 'RefreshForVsUpdate', '-RootSuffix', $refSuffix, '-VsInstallPath', [string]$unverifiedVs.installationPath, '-StateRoot', $refStateRoot) -ExpectedToken '[UNVERIFIED_HOST_VERSION]'

            # Approval with decision=Denied rejected
            $deniedAppPath = Join-Path $work 'approval-denied.json'
            Write-VbNextJsonFile -Path $deniedAppPath -Object ([ordered]@{
                schemaVersion        = '1.0'
                decision             = 'Denied'
                hostInstanceId       = [string]$unverifiedVs.instanceId
                hostVersion          = [string]$unverifiedVs.installationVersion
                hostInstallationPath = [string]$unverifiedVs.installationPath
                approvedBy           = 'TestHarness'
                approvedUtc          = (Get-Date).ToUniversalTime().ToString('o')
                classification       = 'Test'
                reason               = 'Explicit denial test'
            })
            Assert-ScriptRejects -ScriptPath $restore -Name 'RefreshRejectsDeniedApprovalRecord' -ArgList @('-Action', 'RefreshForVsUpdate', '-RootSuffix', $refSuffix, '-VsInstallPath', [string]$unverifiedVs.installationPath, '-StateRoot', $refStateRoot, '-HostApprovalPath', $deniedAppPath) -ExpectedToken '[HOST_APPROVAL_REJECTED]'

            # Approval with mismatched hostVersion rejected
            $mismatchAppPath = Join-Path $work 'approval-mismatch.json'
            Write-VbNextJsonFile -Path $mismatchAppPath -Object ([ordered]@{
                schemaVersion        = '1.0'
                decision             = 'Approved'
                hostInstanceId       = [string]$unverifiedVs.instanceId
                hostVersion          = '18.99.0.0'
                hostInstallationPath = [string]$unverifiedVs.installationPath
                approvedBy           = 'TestHarness'
                approvedUtc          = (Get-Date).ToUniversalTime().ToString('o')
                classification       = 'Test'
                reason               = 'Mismatch version test'
            })
            Assert-ScriptRejects -ScriptPath $restore -Name 'RefreshRejectsMismatchedHostVersionApproval' -ArgList @('-Action', 'RefreshForVsUpdate', '-RootSuffix', $refSuffix, '-VsInstallPath', [string]$unverifiedVs.installationPath, '-StateRoot', $refStateRoot, '-HostApprovalPath', $mismatchAppPath) -ExpectedToken '[HOST_APPROVAL_MISMATCH]'

            # Approval missing required fields rejected
            $invalidAppPath = Join-Path $work 'approval-invalid.json'
            Write-VbNextJsonFile -Path $invalidAppPath -Object ([ordered]@{
                schemaVersion = '1.0'
                decision      = 'Approved'
                hostVersion   = [string]$unverifiedVs.installationVersion
            })
            Assert-ScriptRejects -ScriptPath $restore -Name 'RefreshRejectsInvalidApprovalRecord' -ArgList @('-Action', 'RefreshForVsUpdate', '-RootSuffix', $refSuffix, '-VsInstallPath', [string]$unverifiedVs.installationPath, '-StateRoot', $refStateRoot, '-HostApprovalPath', $invalidAppPath) -ExpectedToken '[HOST_APPROVAL_INVALID]'

            # Direct gate check: valid approval record accepted for unverified host WITHOUT mutating $script:VbNextSupportedVsVersions
            $validUnvAppPath = Join-Path $work 'approval-unverified-valid.json'
            Write-VbNextJsonFile -Path $validUnvAppPath -Object ([ordered]@{
                schemaVersion        = '1.0'
                decision             = 'Approved'
                hostInstanceId       = [string]$unverifiedVs.instanceId
                hostVersion          = [string]$unverifiedVs.installationVersion
                hostInstallationPath = [string]$unverifiedVs.installationPath
                approvedBy           = 'TestHarness'
                approvedUtc          = (Get-Date).ToUniversalTime().ToString('o')
                classification       = 'SyntheticGateCheck'
                reason               = 'Verify explicit gate does not mutate built-in host list'
            })
            $beforeSupported = @($script:VbNextSupportedVsVersions) -join ','
            $gateRes = Resolve-VbNextHostCompatibilityDecision -VsInstance $unverifiedVs -SupportedVersions $script:VbNextSupportedVsVersions -HostApprovalPath $validUnvAppPath
            $afterSupported = @($script:VbNextSupportedVsVersions) -join ','
            if ($gateRes.source -ne 'ExplicitApprovalRecord' -or $beforeSupported -ne $afterSupported -or ($script:VbNextSupportedVsVersions -contains [string]$unverifiedVs.installationVersion)) {
                throw "SAFETY_TEST_FAILED [RefreshGateDoesNotMutateSupportedList]: source=$($gateRes.source) before=$beforeSupported after=$afterSupported"
            }
            $passCount++
            Write-Output "SAFETY_TEST_PASS [RefreshGateAcceptsExplicitApprovalWithoutMutatingBuiltInList]: source=$($gateRes.source)"
        }

        # 2) Host-version drift: simulate prior host 18.13.12500.0 while live host is 18.13.12503.80
        $rFx.state.hostVersion = '18.13.12500.0'
        $rFx.state.hostCompatScan.hostVersion = '18.13.12500.0'
        $rFx.pin.hostVersion = '18.13.12500.0'
        Write-VbNextJsonFile -Path $rFx.paths.stateFilePath -Object $rFx.state
        Write-VbNextJsonFile -Path $rFx.paths.pinFilePath -Object $rFx.pin
        Assert-ScriptRejects -ScriptPath $launcher -Name 'LauncherRejectsHostVersionDriftBeforeRefresh' -ArgList @('-RootSuffix', $refSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $refStateRoot, '-DryRun') -ExpectedToken '[HOST_VERSION_DRIFT]'

        # 3) Corrupted installed inventory rejected BEFORE mutation
        $vbcPath = Join-Path $rFx.compilerDir 'vbc.exe'
        $savedStateBytes = [System.IO.File]::ReadAllBytes($rFx.paths.stateFilePath)
        [System.IO.File]::WriteAllText($vbcPath, 'tampered-for-refresh', $script:VbNextUtf8NoBom)
        Assert-ScriptRejects -ScriptPath $restore -Name 'RefreshRejectsCorruptedInstalledInventory' -ArgList @('-Action', 'RefreshForVsUpdate', '-RootSuffix', $refSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $refStateRoot) -ExpectedToken '[INSTALLED_INVENTORY_MISMATCH]'
        [System.IO.File]::WriteAllText($vbcPath, 'stub', $script:VbNextUtf8NoBom)
        $afterCorruptBytes = [System.IO.File]::ReadAllBytes($rFx.paths.stateFilePath)
        if ([System.BitConverter]::ToString($savedStateBytes) -ne [System.BitConverter]::ToString($afterCorruptBytes)) {
            throw 'SAFETY_TEST_FAILED [RefreshCorruptInventoryPreservesState]: state file mutated on pre-mutation rejection'
        }
        $passCount++
        Write-Output 'SAFETY_TEST_PASS [RefreshCorruptInventoryPreservesState]: state unchanged'

        # 4) Locked DLL rejected by preflight BEFORE mutation (holder not terminated, state preserved)
        $refLockDll = Join-Path $rFx.compilerDir 'Microsoft.Build.Tasks.CodeAnalysis.dll'
        $refLockReady = Join-Path $work 'ref_lock.ready'
        $refLockRelease = Join-Path $work 'ref_lock.release'
        $refLockScript = Join-Path $work 'ref_lock_holder.ps1'
        $refLockBody = @(
            'param([string]$TargetFile, [string]$ReadyFile, [string]$ReleaseFile)',
            '$fs = [System.IO.File]::Open($TargetFile, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)',
            'try {',
            '    [System.IO.File]::WriteAllText($ReadyFile, "$PID")',
            '    while (-not (Test-Path -LiteralPath $ReleaseFile)) { Start-Sleep -Milliseconds 100 }',
            '} finally { $fs.Dispose() }'
        ) -join [char]10
        [System.IO.File]::WriteAllText($refLockScript, $refLockBody, $script:VbNextUtf8NoBom)
        $refLockProc = Start-Process -FilePath 'powershell.exe' -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', ('"' + $refLockScript + '"'), '-TargetFile', ('"' + $refLockDll + '"'), '-ReadyFile', ('"' + $refLockReady + '"'), '-ReleaseFile', ('"' + $refLockRelease + '"')) -WindowStyle Hidden -PassThru
        $rDead = (Get-Date).AddSeconds(15)
        while (-not (Test-Path -LiteralPath $refLockReady) -and (Get-Date) -lt $rDead) { Start-Sleep -Milliseconds 100 }
        if (-not (Test-Path -LiteralPath $refLockReady)) { throw 'Refresh lock holder failed to acquire lock.' }
        $refStatePreLock = (Get-FileHash -LiteralPath $rFx.paths.stateFilePath -Algorithm SHA256).Hash
        Assert-ScriptRejects -ScriptPath $restore -Name 'RefreshPreflightRejectsLockedDll' -ArgList @('-Action', 'RefreshForVsUpdate', '-RootSuffix', $refSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $refStateRoot) -ExpectedToken '[TARGET_RESOURCES_LOCKED]' -AdditionalTokens @('Microsoft.Build.Tasks.CodeAnalysis.dll', "PID=$($refLockProc.Id)")
        if ($refLockProc.HasExited) { throw 'SAFETY_TEST_FAILED [RefreshLockHolderTerminated]: holder process was terminated!' }
        $refStatePostLock = (Get-FileHash -LiteralPath $rFx.paths.stateFilePath -Algorithm SHA256).Hash
        if ($refStatePreLock -ne $refStatePostLock) { throw 'SAFETY_TEST_FAILED [RefreshLockPreservesState]: state changed after lock rejection!' }
        Set-Content -LiteralPath $refLockRelease -Value 'release' -Encoding ASCII
        $null = $refLockProc.WaitForExit(10000)
        if (-not $refLockProc.HasExited) { Stop-Process -Id $refLockProc.Id -Force -ErrorAction SilentlyContinue }
        $refLockProc = $null
        $passCount++
        Write-Output 'SAFETY_TEST_PASS [RefreshPreflightPreservesStateAndHolder]: lock rejected cleanly'

        # 5) Interrupted refresh (fault hook after MEF clear): leaves RefreshFailed / launchReady=false and launcher blocked
        New-Item -ItemType Directory -Path $rFx.paths.mefCache -Force | Out-Null
        $mefSentinel = Join-Path $rFx.paths.mefCache 'stale-mef-cache.bin'
        [System.IO.File]::WriteAllText($mefSentinel, 'stale-mef', $script:VbNextUtf8NoBom)
        $refFaultCfg = Join-Path $refStateRoot 'refresh-fault.json'
        Write-VbNextJsonFile -Path $refFaultCfg -Object ([ordered]@{
            testHarness = 'Test-VbNextVsInstaller'
            stage       = 'RefreshAfterMefClear'
            token       = '[SIMULATED_REFRESH_INTERRUPTION]'
            message     = 'Simulated refresh interruption after MEF clear'
            oneShot     = $true
        })
        $prevRefFault = $env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG
        try {
            $env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG = $refFaultCfg
            Assert-ScriptRejects -ScriptPath $restore -Name 'RefreshInterruptedAfterMefClearFailsClosed' -ArgList @('-Action', 'RefreshForVsUpdate', '-RootSuffix', $refSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $refStateRoot) -ExpectedToken '[SIMULATED_REFRESH_INTERRUPTION]'
        } finally {
            if ($null -eq $prevRefFault) { Remove-Item Env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG -ErrorAction SilentlyContinue } else { $env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG = $prevRefFault }
        }
        $intState = Get-Content -LiteralPath $rFx.paths.stateFilePath -Raw | ConvertFrom-Json
        $intPin   = Get-Content -LiteralPath $rFx.paths.pinFilePath -Raw | ConvertFrom-Json
        if ($intState.status -ne 'RefreshFailed' -or $intState.launchReady -ne $false -or $intPin.status -ne 'RefreshFailed' -or $intPin.launchReady -ne $false) {
            throw "SAFETY_TEST_FAILED [InterruptedRefreshState]: expected RefreshFailed/false, got state=$($intState.status)/$($intState.launchReady), pin=$($intPin.status)/$($intPin.launchReady)"
        }
        if (Test-Path -LiteralPath $mefSentinel) {
            throw 'SAFETY_TEST_FAILED [InterruptedRefreshMefCleared]: isolated MEF cache sentinel was not cleared'
        }
        if (-not (Test-Path -LiteralPath $snapSentinel)) {
            throw 'SAFETY_TEST_FAILED [InterruptedRefreshPreservedRollbackSnapshot]: rollback snapshot sentinel missing'
        }
        Assert-ScriptRejects -ScriptPath $launcher -Name 'LauncherBlockedAfterInterruptedRefresh' -ArgList @('-RootSuffix', $refSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $refStateRoot, '-DryRun') -ExpectedToken '[LAUNCH_BLOCKED_NOT_VERIFIED]'
        $passCount++
        Write-Output 'SAFETY_TEST_PASS [InterruptedRefreshLeavesRecoverableBlockedState]: RefreshFailed/launchReady=false, snapshot preserved'

        # 6) Failed refresh (missing HostCompatScan.exe during refresh): keeps RefreshFailed / launchReady=false and launcher blocked
        $savedScanExe = Join-Path $work 'HostCompatScan.exe.bak'
        Move-Item -LiteralPath $rFx.paths.hostCompatScanExe -Destination $savedScanExe -Force
        try {
            Assert-ScriptRejects -ScriptPath $restore -Name 'RefreshFailsWhenHostCompatScanMissing' -ArgList @('-Action', 'RefreshForVsUpdate', '-RootSuffix', $refSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $refStateRoot) -ExpectedToken '[HOSTCOMPATSCAN_MISSING]'
        } finally {
            Move-Item -LiteralPath $savedScanExe -Destination $rFx.paths.hostCompatScanExe -Force
        }
        $failState = Get-Content -LiteralPath $rFx.paths.stateFilePath -Raw | ConvertFrom-Json
        if ($failState.status -ne 'RefreshFailed' -or $failState.launchReady -ne $false) {
            throw "SAFETY_TEST_FAILED [FailedRefreshState]: expected RefreshFailed/false, got $($failState.status)/$($failState.launchReady)"
        }
        Assert-ScriptRejects -ScriptPath $launcher -Name 'LauncherBlockedAfterFailedRefresh' -ArgList @('-RootSuffix', $refSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $refStateRoot, '-DryRun') -ExpectedToken '[LAUNCH_BLOCKED_NOT_VERIFIED]'

        # 7) Successful refresh recovering from RefreshFailed + host-version drift, using explicit approval record
        # Populate real PE extension binaries from ValidBundleZipPath so HostCompatScan.exe performs a genuine scan
        if (Test-Path -LiteralPath $rFx.paths.dmsTarget) { Remove-Item -LiteralPath $rFx.paths.dmsTarget -Recurse -Force }
        New-Item -ItemType Directory -Path $rFx.paths.dmsTarget -Force | Out-Null
        $extZip = [System.IO.Compression.ZipFile]::OpenRead($ValidBundleZipPath)
        try {
            $extPrefix = 'extensions/Dark Matter Software/'
            foreach ($entry in $extZip.Entries) {
                if ($entry.FullName.StartsWith($extPrefix, [System.StringComparison]::OrdinalIgnoreCase) -and -not [string]::IsNullOrEmpty($entry.Name)) {
                    $rel = $entry.FullName.Substring($extPrefix.Length).Replace('/', '\')
                    $dest = Join-Path $rFx.paths.dmsTarget $rel
                    $destDir = Split-Path -Parent $dest
                    if (-not (Test-Path -LiteralPath $destDir)) { New-Item -ItemType Directory -Path $destDir -Force | Out-Null }
                    [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $dest, $true)
                }
            }
        } finally {
            $extZip.Dispose()
        }
        $rFx.extDigest = (Get-VbNextDirectoryDigest -DirPath $rFx.paths.dmsTarget).digest
        $curFailState = Get-Content -LiteralPath $rFx.paths.stateFilePath -Raw | ConvertFrom-Json
        $extractedVerDir = Get-ChildItem -LiteralPath (Join-Path $rFx.paths.dmsTarget 'VB.Next Compilers') -Directory | Select-Object -First 1 -ExpandProperty Name
        if ($extractedVerDir) {
            $curFailState.internalVsixVersion = $extractedVerDir
            $curFailState.msbuildImportFiles = @(Write-VbNextMsBuildImportBeforeFiles -HiveName $rFx.paths.roslynHive -CompilerDir (Join-Path $rFx.paths.dmsTarget (Join-Path 'VB.Next Compilers' $extractedVerDir)) -MsBuildUserRoot $rFx.paths.msBuildUserRoot)
        }
        $curFailState.installedExtensionsDigest = $rFx.extDigest
        Write-VbNextJsonFile -Path $rFx.paths.stateFilePath -Object $curFailState
        New-Item -ItemType Directory -Path $rFx.paths.mefCache -Force | Out-Null
        [System.IO.File]::WriteAllText($mefSentinel, 'stale-mef-2', $script:VbNextUtf8NoBom)
        $validAppPath = Join-Path $work 'approval-supported-valid.json'
        Write-VbNextJsonFile -Path $validAppPath -Object ([ordered]@{
            schemaVersion        = '1.0'
            decision             = 'Approved'
            hostInstanceId       = [string]$supportedVs.instanceId
            hostVersion          = [string]$supportedVs.installationVersion
            hostInstallationPath = [string]$supportedVs.installationPath
            approvedBy           = 'Test-VbNextVsInstaller'
            approvedUtc          = (Get-Date).ToUniversalTime().ToString('o')
            classification       = 'VerifiedHostRefreshTest'
            reason               = 'Automated end-to-end RefreshForVsUpdate verification'
        })
        Assert-ScriptSucceeds -ScriptPath $restore -Name 'RefreshSucceedsAndRecoversLaunchReadiness' -ArgList @('-Action', 'RefreshForVsUpdate', '-RootSuffix', $refSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $refStateRoot, '-HostApprovalPath', $validAppPath) -ExpectedToken 'REFRESH_VERIFIED:'
        $okState = Get-Content -LiteralPath $rFx.paths.stateFilePath -Raw | ConvertFrom-Json
        $okPin   = Get-Content -LiteralPath $rFx.paths.pinFilePath -Raw | ConvertFrom-Json
        if ($okState.status -ne 'Verified' -or $okState.launchReady -ne $true -or $okPin.status -ne 'Verified' -or $okPin.launchReady -ne $true) {
            throw "SAFETY_TEST_FAILED [RefreshSuccessState]: expected Verified/true"
        }
        if ([string]$okState.hostVersion -ne [string]$supportedVs.installationVersion -or [string]$okState.previousHostVersion -ne '18.13.12500.0') {
            throw "SAFETY_TEST_FAILED [RefreshSuccessHostVersion]: hostVersion=$($okState.hostVersion) previous=$($okState.previousHostVersion)"
        }
        if ($okState.hostCompatScan.blocking -ne 0 -or [string]$okState.hostCompatScan.hostVersion -ne [string]$supportedVs.installationVersion -or [string]$okState.hostCompatScan.installedExtensionsDigest -ne $rFx.extDigest) {
            throw 'SAFETY_TEST_FAILED [RefreshSuccessCompatBinding]: hostCompatScan not bound to refreshed host/inventory'
        }
        if (Test-Path -LiteralPath $mefSentinel) {
            throw 'SAFETY_TEST_FAILED [RefreshSuccessMefCleared]: MEF sentinel still present'
        }
        if (-not (Test-Path -LiteralPath $snapSentinel)) {
            throw 'SAFETY_TEST_FAILED [RefreshSuccessRollbackPreserved]: rollback snapshot sentinel missing'
        }
        $passCount++
        Write-Output "SAFETY_TEST_PASS [RefreshVerifiedStateBindingAndSnapshotPreserved]: prev=$($okState.previousHostVersion) -> live=$($okState.hostVersion)"

        # Launcher now approves launch
        Assert-ScriptSucceeds -ScriptPath $launcher -Name 'LauncherApprovedAfterSuccessfulRefresh' -ArgList @('-RootSuffix', $refSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $refStateRoot, '-DryRun') -ExpectedToken 'LAUNCH_DRYRUN_APPROVED:'

        # 8) Tampered persisted host-approval.json rejected by launcher
        $appRaw = Get-Content -LiteralPath $rFx.paths.hostApprovalPath -Raw
        [System.IO.File]::WriteAllText($rFx.paths.hostApprovalPath, ($appRaw + ' '), $script:VbNextUtf8NoBom)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'LauncherRejectsTamperedApprovalRecord' -ArgList @('-RootSuffix', $refSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $refStateRoot, '-DryRun') -ExpectedToken '[HOST_APPROVAL_TAMPERED]'
    } finally {
        if ($null -ne $refLockProc) {
            try { if (-not $refLockProc.HasExited) { Stop-Process -Id $refLockProc.Id -Force -ErrorAction SilentlyContinue } } catch { }
        }
        Remove-SyntheticFixture -Fixture $rFx
    }

    # --- Stage 6 Verified Host Promotion Tests (t644u) ---
    if (($script:VbNextSupportedVsVersions -notcontains '18.13.12503.80') -or ($script:VbNextSupportedVsVersions -notcontains '18.13.12514.329') -or ($script:VbNextSupportedVsVersions.Count -ne 2)) {
        throw "SAFETY_TEST_FAILED [VerifiedHostListExact]: unexpected built-in list: $($script:VbNextSupportedVsVersions -join ', ')"
    }
    if (($script:VbNextSupportedVsVersions -contains '18.14.12515.351') -or ($script:VbNextSupportedVsVersions -contains '18.14.12504.191')) {
        throw 'SAFETY_TEST_FAILED [InsidersNotInVerifiedHostList]: Insiders version must not be in built-in verified host list'
    }
    $passCount++
    Write-Output "SAFETY_TEST_PASS [VerifiedHostListExact]: $($script:VbNextSupportedVsVersions -join ', ')"

    foreach ($ver in @('18.13.12503.80', '18.13.12514.329')) {
        $synVs = [pscustomobject]@{ instanceId = '63d3154b'; installationVersion = $ver; installationPath = [string]$supportedVs.installationPath }
        $dec = Resolve-VbNextHostCompatibilityDecision -VsInstance $synVs -SupportedVersions $script:VbNextSupportedVsVersions
        if ($dec.source -ne 'BuiltInVerifiedHostList') {
            throw "SAFETY_TEST_FAILED [BuiltInVerifiedAccepts_$ver]: expected BuiltInVerifiedHostList, got $($dec.source)"
        }
        $passCount++
        Write-Output "SAFETY_TEST_PASS [BuiltInVerifiedAccepts_$ver]: allowed via $($dec.source)"
    }

    foreach ($badVer in @('18.14.12515.351', '18.13.12599.0')) {
        $synBad = [pscustomobject]@{ instanceId = 'e34b10de'; installationVersion = $badVer; installationPath = 'C:\NonExistent\VS' }
        $rejected = $false
        try {
            $null = Resolve-VbNextHostCompatibilityDecision -VsInstance $synBad -SupportedVersions $script:VbNextSupportedVsVersions
        } catch {
            if ($_.Exception.Message -match '\[UNVERIFIED_HOST_VERSION\]') { $rejected = $true }
            else { throw }
        }
        if (-not $rejected) {
            throw "SAFETY_TEST_FAILED [UnverifiedHostRejected_$badVer]: expected [UNVERIFIED_HOST_VERSION]"
        }
        $passCount++
        Write-Output "SAFETY_TEST_PASS [UnverifiedHostRejected_$badVer]: rejected with [UNVERIFIED_HOST_VERSION]"
    }

    $synUnv = [pscustomobject]@{ instanceId = 'deadbeef'; installationVersion = '18.13.12599.0'; installationPath = 'C:\Synthetic\VS18' }
    $synAppPath = Join-Path $work 'approval-synthetic-18.13.12599.0.json'
    Write-VbNextJsonFile -Path $synAppPath -Object ([ordered]@{
        schemaVersion        = '1.0'
        decision             = 'Approved'
        hostInstanceId       = 'deadbeef'
        hostVersion          = '18.13.12599.0'
        hostInstallationPath = 'C:\Synthetic\VS18'
        approvedBy           = 'TestHarness'
        approvedUtc          = (Get-Date).ToUniversalTime().ToString('o')
        classification       = 'CompatibilityTestingOnly'
        reason               = 'Verify explicit approval mechanism remains intact after host promotion'
    })
    $beforeList = @($script:VbNextSupportedVsVersions) -join ','
    $synDec = Resolve-VbNextHostCompatibilityDecision -VsInstance $synUnv -SupportedVersions $script:VbNextSupportedVsVersions -HostApprovalPath $synAppPath
    $afterList = @($script:VbNextSupportedVsVersions) -join ','
    if ($synDec.source -ne 'ExplicitApprovalRecord' -or $beforeList -ne $afterList) {
        throw 'SAFETY_TEST_FAILED [ExplicitApprovalPreservedAfterPromotion]: unexpected decision or list mutation'
    }
    $passCount++
    Write-Output "SAFETY_TEST_PASS [ExplicitApprovalPreservedAfterPromotion]: source=$($synDec.source)"
    # =========================================================================
    # SECTION H: EXPLICIT EXPECTED-BUILD-CHANNEL CONTRACT (t657u)
    # =========================================================================
    $chanWork = Join-Path $work 'channel_contract'
    New-Item -ItemType Directory -Path $chanWork -Force | Out-Null
    $utf8NoBomChan = New-Object System.Text.UTF8Encoding($false)
    $verifierScript = Join-Path $PSScriptRoot '..\..\packaging\vs\Test-VbNextVsPackage.ps1'
    $lfChar = [string][char]10
    $crlfChars = [string][char]13 + $lfChar

    $newChannelMutatedZip = {
        param([string]$OutName, [scriptblock]$MutateFn)
        $sub = Join-Path $chanWork $OutName
        $ext = Join-Path $sub 'ext'
        New-Item -ItemType Directory -Path $ext -Force | Out-Null
        [System.IO.Compression.ZipFile]::ExtractToDirectory($ValidBundleZipPath, $ext)
        & $MutateFn $ext
        $z = Join-Path $sub "$OutName.zip"
        [System.IO.Compression.ZipFile]::CreateFromDirectory($ext, $z, [System.IO.Compression.CompressionLevel]::Fastest, $false)
        $zh = (Get-FileHash -LiteralPath $z -Algorithm SHA256).Hash.ToUpperInvariant()
        [System.IO.File]::WriteAllText("$z.sha256", "$zh *$OutName.zip" + $lfChar, $utf8NoBomChan)
        return $z
    }

    $refreshVersionAndManifest = {
        param([string]$ExtDir, [object]$BmObj)
        $verPath = Join-Path $ExtDir 'VERSION.txt'
        $verFi = Get-Item -LiteralPath $verPath
        $verHash = (Get-FileHash -LiteralPath $verPath -Algorithm SHA256).Hash.ToUpperInvariant()
        $dLines = New-Object System.Collections.Generic.List[string]
        foreach ($f in $BmObj.files) {
            if ($f.path -eq 'VERSION.txt') { $f.bytes = $verFi.Length; $f.sha256 = $verHash }
            $dLines.Add("$($f.path)|$($f.bytes)|$($f.sha256)")
        }
        $alg = [System.Security.Cryptography.SHA256]::Create()
        try {
            $BmObj.inventory.inventoryDigest = ([System.BitConverter]::ToString($alg.ComputeHash($utf8NoBomChan.GetBytes(($dLines -join $lfChar))))).Replace('-', '')
        } finally { $alg.Dispose() }
        $bmPath = Join-Path $ExtDir 'bundle-manifest.json'
        [System.IO.File]::WriteAllText($bmPath, (($BmObj | ConvertTo-Json -Depth 10).Replace($crlfChars, $lfChar)) + $lfChar, $utf8NoBomChan)
    }

    $relZip = & $newChannelMutatedZip 'valid_release' {
        param($ext)
        $bmObj = Get-Content -LiteralPath (Join-Path $ext 'bundle-manifest.json') -Raw | ConvertFrom-Json
        $bmObj.buildChannel = 'release'
        $bmObj.isPublishedRelease = $true
        $verPath = Join-Path $ext 'VERSION.txt'
        $verTxt = (Get-Content -LiteralPath $verPath -Raw) -replace '(?m)^BuildChannel=.*$', 'BuildChannel=release' -replace '(?m)^IsPublishedRelease=.*$', 'IsPublishedRelease=True'
        [System.IO.File]::WriteAllText($verPath, $verTxt, $utf8NoBomChan)
        & $refreshVersionAndManifest $ext $bmObj
    }

    # 1) Valid release-channel installation dry run succeeds with explicit -ExpectedBuildChannel release
    $relStateRoot = Join-Path $chanWork 'state_rel_ok'
    Assert-ScriptSucceeds -ScriptPath $installer -Name 'ReleaseChannelDryRunSucceeds' -ArgList @('-BundleZipPath', $relZip, '-RootSuffix', 'VbNextRelDry', '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $relStateRoot, '-ExpectedBuildChannel', 'release', '-DryRunValidationOnly') -ExpectedToken 'DRYRUN_VALIDATED:'

    # 2) Valid development-channel workflow remains supported (explicit -ExpectedBuildChannel development)
    $devStateRoot = Join-Path $chanWork 'state_dev_ok'
    Assert-ScriptSucceeds -ScriptPath $installer -Name 'DevelopmentChannelExplicitDryRunSucceeds' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextDevDry', '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $devStateRoot, '-ExpectedBuildChannel', 'development', '-DryRunValidationOnly') -ExpectedToken 'DRYRUN_VALIDATED:'

    # 3) Explicit channel mismatches are rejected AND do not modify installation state
    $mismatchState1 = Join-Path $chanWork 'state_mismatch_rel_as_dev'
    Assert-ScriptRejects -ScriptPath $installer -Name 'ReleaseBundleRejectedAsDevelopment' -ArgList @('-BundleZipPath', $relZip, '-RootSuffix', 'VbNextMis1', '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $mismatchState1, '-ExpectedBuildChannel', 'development', '-DryRunValidationOnly') -ExpectedToken '[BUILD_CHANNEL_MISMATCH]'
    if (Test-Path -LiteralPath $mismatchState1) { throw 'SAFETY_TEST_FAILED [MismatchDidNotMutateState1]: StateRoot was created!' }
    $passCount++
    Write-Output 'SAFETY_TEST_PASS [MismatchDidNotMutateState1]: StateRoot untouched after [BUILD_CHANNEL_MISMATCH]'

    $mismatchState2 = Join-Path $chanWork 'state_mismatch_dev_as_rel'
    Assert-ScriptRejects -ScriptPath $installer -Name 'DevelopmentBundleRejectedAsRelease' -ArgList @('-BundleZipPath', $ValidBundleZipPath, '-RootSuffix', 'VbNextMis2', '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $mismatchState2, '-ExpectedBuildChannel', 'release', '-DryRunValidationOnly') -ExpectedToken '[BUILD_CHANNEL_MISMATCH]'
    if (Test-Path -LiteralPath $mismatchState2) { throw 'SAFETY_TEST_FAILED [MismatchDidNotMutateState2]: StateRoot was created!' }
    $passCount++
    Write-Output 'SAFETY_TEST_PASS [MismatchDidNotMutateState2]: StateRoot untouched after [BUILD_CHANNEL_MISMATCH]'

    # 4) Unknown, empty, missing, or inconsistent channel metadata is rejected without state mutation
    $badExpState = Join-Path $chanWork 'state_bad_expected'
    Assert-ScriptRejects -ScriptPath $installer -Name 'InvalidExpectedBuildChannelRejected' -ArgList @('-BundleZipPath', $relZip, '-RootSuffix', 'VbNextBadExp', '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $badExpState, '-ExpectedBuildChannel', 'canary', '-DryRunValidationOnly') -ExpectedToken '[INVALID_EXPECTED_BUILD_CHANNEL]'
    Assert-ScriptRejects -ScriptPath $installer -Name 'EmptyExpectedBuildChannelRejected' -ArgList @('-BundleZipPath', $relZip, '-RootSuffix', 'VbNextEmptyExp', '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $badExpState, '-ExpectedBuildChannel', ' ', '-DryRunValidationOnly') -ExpectedToken '[INVALID_EXPECTED_BUILD_CHANNEL]'
    if (Test-Path -LiteralPath $badExpState) { throw 'SAFETY_TEST_FAILED [InvalidExpectedDidNotMutateState]: StateRoot was created!' }
    $passCount++
    Write-Output 'SAFETY_TEST_PASS [InvalidExpectedDidNotMutateState]: StateRoot untouched after [INVALID_EXPECTED_BUILD_CHANNEL]'

    $unknownChanZip = & $newChannelMutatedZip 'unknown_channel' {
        param($ext)
        $bmObj = Get-Content -LiteralPath (Join-Path $ext 'bundle-manifest.json') -Raw | ConvertFrom-Json
        $bmObj.buildChannel = 'canary'
        $verPath = Join-Path $ext 'VERSION.txt'
        $verTxt = (Get-Content -LiteralPath $verPath -Raw) -replace '(?m)^BuildChannel=.*$', 'BuildChannel=canary'
        [System.IO.File]::WriteAllText($verPath, $verTxt, $utf8NoBomChan)
        & $refreshVersionAndManifest $ext $bmObj
    }
    $unkState = Join-Path $chanWork 'state_unknown_chan'
    Assert-ScriptRejects -ScriptPath $installer -Name 'UnknownBundleBuildChannelRejected' -ArgList @('-BundleZipPath', $unknownChanZip, '-RootSuffix', 'VbNextUnk', '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $unkState, '-ExpectedBuildChannel', 'release', '-DryRunValidationOnly') -ExpectedToken '[INVALID_BUILD_CHANNEL]'

    $missingChanZip = & $newChannelMutatedZip 'missing_channel' {
        param($ext)
        $bmObj = Get-Content -LiteralPath (Join-Path $ext 'bundle-manifest.json') -Raw | ConvertFrom-Json
        $bmObj.buildChannel = ''
        $verPath = Join-Path $ext 'VERSION.txt'
        $verTxt = (Get-Content -LiteralPath $verPath -Raw) -replace '(?m)^BuildChannel=.*$', 'BuildChannel='
        [System.IO.File]::WriteAllText($verPath, $verTxt, $utf8NoBomChan)
        & $refreshVersionAndManifest $ext $bmObj
    }
    Assert-ScriptRejects -ScriptPath $installer -Name 'MissingBundleBuildChannelRejected' -ArgList @('-BundleZipPath', $missingChanZip, '-RootSuffix', 'VbNextMiss', '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $unkState, '-ExpectedBuildChannel', 'release', '-DryRunValidationOnly') -ExpectedToken '[INVALID_BUILD_CHANNEL]'

    $inconsistentVerZip = & $newChannelMutatedZip 'inconsistent_version_txt' {
        param($ext)
        $bmObj = Get-Content -LiteralPath (Join-Path $ext 'bundle-manifest.json') -Raw | ConvertFrom-Json
        $bmObj.buildChannel = 'release'
        $bmObj.isPublishedRelease = $true
        $verPath = Join-Path $ext 'VERSION.txt'
        $verTxt = (Get-Content -LiteralPath $verPath -Raw) -replace '(?m)^BuildChannel=.*$', 'BuildChannel=development' -replace '(?m)^IsPublishedRelease=.*$', 'IsPublishedRelease=True'
        [System.IO.File]::WriteAllText($verPath, $verTxt, $utf8NoBomChan)
        & $refreshVersionAndManifest $ext $bmObj
    }
    Assert-ScriptRejects -ScriptPath $installer -Name 'InconsistentVersionTxtChannelRejected' -ArgList @('-BundleZipPath', $inconsistentVerZip, '-RootSuffix', 'VbNextInc1', '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $unkState, '-ExpectedBuildChannel', 'release', '-DryRunValidationOnly') -ExpectedToken '[VERSION_TXT_MISMATCH]'

    $inconsistentPubZip = & $newChannelMutatedZip 'inconsistent_is_published' {
        param($ext)
        $bmObj = Get-Content -LiteralPath (Join-Path $ext 'bundle-manifest.json') -Raw | ConvertFrom-Json
        $bmObj.buildChannel = 'release'
        $bmObj.isPublishedRelease = $false
        $verPath = Join-Path $ext 'VERSION.txt'
        $verTxt = (Get-Content -LiteralPath $verPath -Raw) -replace '(?m)^BuildChannel=.*$', 'BuildChannel=release' -replace '(?m)^IsPublishedRelease=.*$', 'IsPublishedRelease=False'
        [System.IO.File]::WriteAllText($verPath, $verTxt, $utf8NoBomChan)
        & $refreshVersionAndManifest $ext $bmObj
    }
    Assert-ScriptRejects -ScriptPath $installer -Name 'InconsistentIsPublishedReleaseRejected' -ArgList @('-BundleZipPath', $inconsistentPubZip, '-RootSuffix', 'VbNextInc2', '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $unkState, '-ExpectedBuildChannel', 'release', '-DryRunValidationOnly') -ExpectedToken '[INCONSISTENT_BUILD_CHANNEL]'
    if (Test-Path -LiteralPath $unkState) { throw 'SAFETY_TEST_FAILED [InconsistentChanState]: StateRoot created!' }
    $passCount++
    Write-Output 'SAFETY_TEST_PASS [InvalidOrInconsistentChannelDidNotMutateState]: StateRoot untouched across all invalid/inconsistent channel rejections'

    # 5) Existing 5/5 package-integrity negative tests remain effective on the release-channel bundle
    Assert-ScriptSucceeds -ScriptPath $verifierScript -Name 'ReleaseBundleNegativeTests5of5' -ArgList @('-ZipPath', $relZip, '-ExpectedBuildChannel', 'release', '-RunNegativeTests') -ExpectedToken 'NEGATIVE_TESTS_ALL_PASSED: 5/5'

    # --- 15) Merged Config Transition & Atomic Rebind Regression Suite (t661u) ---
    $rebindSuffix = 'VbNextTstRebind'
    $rebindStateRoot = Join-Path $work 'state_rebind'
    $rbFx = New-SyntheticOwnedFixture -Suffix $rebindSuffix -StateRoot $rebindStateRoot -VsixVer '1.0.0.5'
    try {
        # Extract real HostCompatScan tools from ValidBundleZipPath into isolated fixture StateRoot
        $rbToolsDir = Split-Path -Parent $rbFx.paths.hostCompatScanExe
        New-Item -ItemType Directory -Path $rbToolsDir -Force | Out-Null
        $zipArc = [System.IO.Compression.ZipFile]::OpenRead($ValidBundleZipPath)
        try {
            foreach ($entry in $zipArc.Entries) {
                if ($entry.FullName.StartsWith('tools/HostCompatScan/', [System.StringComparison]::OrdinalIgnoreCase) -and -not [string]::IsNullOrEmpty($entry.Name)) {
                    $destFile = Join-Path $rbToolsDir $entry.Name
                    [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $destFile, $true)
                }
            }
        } finally {
            $zipArc.Dispose()
        }

        # Replace 4-byte synthetic stub binaries with valid PE images so real HostCompatScan.exe can index them cleanly
        $rbCompDir = Join-Path $rbFx.paths.dmsTarget 'VB.Next Compilers\1.0.0.5'
        Copy-Item -LiteralPath (Join-Path $rbToolsDir 'HostCompatScan.exe') -Destination (Join-Path $rbCompDir 'vbc.exe') -Force
        Copy-Item -LiteralPath (Join-Path $rbToolsDir 'HostCompatScan.exe') -Destination (Join-Path $rbCompDir 'csc.exe') -Force
        Copy-Item -LiteralPath (Join-Path $rbToolsDir 'System.Buffers.dll') -Destination (Join-Path $rbCompDir 'Microsoft.Build.Tasks.CodeAnalysis.dll') -Force
        $rbFx.extDigest = (Get-VbNextDirectoryDigest -DirPath $rbFx.paths.dmsTarget).digest
        $rbFx.state.installedExtensionsDigest = $rbFx.extDigest
        $rbFx.pin.installedExtensionsDigest = $rbFx.extDigest
        $vsRootLower = ([System.IO.Path]::GetFullPath([string]$supportedVs.installationPath).TrimEnd('\')).ToLowerInvariant()
        $aiCoreBase = "$vsRootLower\common7\ide\extensions\microsoft\appinsights\core"
        $uaBase     = "$vsRootLower\common7\ide\extensions\microsoft\upgradeassistant"

        $baseCfgXml = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <appSettings>
    <add key="TestMarker" value="StableValue"/>
  </appSettings>
  <runtime>
    <assemblyBinding xmlns="urn:schemas-microsoft-com:asm.v1">
      <probing privatePath="PublicAssemblies;PrivateAssemblies"/>
      <dependentAssembly>
        <assemblyIdentity name="Newtonsoft.Json" publicKeyToken="30ad4fe6b2a6aeed" culture="neutral"/>
        <bindingRedirect oldVersion="0.0.0.0-13.0.0.0" newVersion="13.0.0.0"/>
      </dependentAssembly>
      <dependentAssembly>
        <assemblyIdentity name="LiveCharts" publicKeyToken="0bc1f845d1ebb8df" culture="neutral"/>
        <codeBase version="0.9.7.0" href="$aiCoreBase\LiveCharts.dll"/>
      </dependentAssembly>
      <dependentAssembly>
        <assemblyIdentity name="LiveCharts.Wpf" publicKeyToken="0bc1f845d1ebb8df" culture="neutral"/>
        <codeBase version="0.9.7.0" href="$aiCoreBase\LiveCharts.Wpf.dll"/>
      </dependentAssembly>
      <dependentAssembly>
        <assemblyIdentity name="Microsoft.ApplicationInsights" publicKeyToken="31bf3856ad364e35" culture="neutral"/>
        <codeBase version="2.4.0.0" href="$aiCoreBase\Microsoft.ApplicationInsights.dll"/>
      </dependentAssembly>
      <dependentAssembly>
        <assemblyIdentity name="Microsoft.VisualStudio.ApplicationInsights" publicKeyToken="b03f5f7f11d50a3a" culture="neutral"/>
        <codeBase version="18.0.0.0" href="$aiCoreBase\Microsoft.VisualStudio.ApplicationInsights.dll"/>
      </dependentAssembly>
    </assemblyBinding>
  </runtime>
</configuration>
"@

        $validTransitionXml = @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <appSettings>
    <add key="TestMarker" value="StableValue"/>
  </appSettings>
  <runtime>
    <assemblyBinding xmlns="urn:schemas-microsoft-com:asm.v1">
      <probing privatePath="PublicAssemblies;PrivateAssemblies"/>
      <dependentAssembly>
        <assemblyIdentity name="Newtonsoft.Json" publicKeyToken="30ad4fe6b2a6aeed" culture="neutral"/>
        <bindingRedirect oldVersion="0.0.0.0-13.0.0.0" newVersion="13.0.0.0"/>
      </dependentAssembly>
      <dependentAssembly>
        <assemblyIdentity name="LiveCharts" publicKeyToken="0bc1f845d1ebb8df" culture="neutral"/>
        <codeBase version="0.9.7.0" href="$uaBase\LiveCharts.dll"/>
      </dependentAssembly>
      <dependentAssembly>
        <assemblyIdentity name="LiveCharts.Wpf" publicKeyToken="0bc1f845d1ebb8df" culture="neutral"/>
        <codeBase version="0.9.7.0" href="$uaBase\LiveCharts.Wpf.dll"/>
      </dependentAssembly>
    </assemblyBinding>
  </runtime>
</configuration>
"@

        $resetRebindBaseline = {
            if (Test-Path -LiteralPath $rbFx.paths.rebindPendingPath) { Remove-Item -LiteralPath $rbFx.paths.rebindPendingPath -Force }
            [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $baseCfgXml, $utf8NoBomChan)
            $bSha = (Get-FileHash -LiteralPath $rbFx.paths.mergedConfig -Algorithm SHA256).Hash
            $null = Save-VbNextBaselineMergedConfig -MergedConfigPath $rbFx.paths.mergedConfig -BaselinePath $rbFx.paths.baselineMergedConfigPath -ExpectedSha256 $bSha
            $rbFx.state.hostCompatScan.hostInstanceId = [string]$supportedVs.instanceId
            $rbFx.state.hostCompatScan.hostVersion = [string]$supportedVs.installationVersion
            $rbFx.state.hostCompatScan.hostInstallationPath = [string]$supportedVs.installationPath
            $rbFx.state.hostCompatScan.internalVsixVersion = '1.0.0.5'
            $rbFx.state.hostCompatScan.installedExtensionsDigest = $rbFx.extDigest
            $rbFx.state.hostCompatScan.mergedConfigSha256 = $bSha
            $rbFx.state.hostCompatScan.blocking = 0
            Write-VbNextJsonFile -Path $rbFx.paths.stateFilePath -Object $rbFx.state
            $rbFx.pin.mergedConfigSha256 = $bSha
            Write-VbNextJsonFile -Path $rbFx.paths.pinFilePath -Object $rbFx.pin
            return $bSha
        }

        # 15.1 Exact-hash fast path
        $baseSha = & $resetRebindBaseline
        Assert-ScriptSucceeds -ScriptPath $launcher -Name 'LaunchExactHashFastPath' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken 'ConfigBinding=ExactHashFastPath'

        # 15.2 Characterized legitimate VS transition (DryRun does not mutate; real rebind commits cleanly & subsequent launch hits ExactHashFastPath)
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $validTransitionXml, $utf8NoBomChan)
        $transSha = (Get-FileHash -LiteralPath $rbFx.paths.mergedConfig -Algorithm SHA256).Hash
        $stateBeforeDry = (Get-FileHash -LiteralPath $rbFx.paths.stateFilePath -Algorithm SHA256).Hash
        Assert-ScriptSucceeds -ScriptPath $launcher -Name 'LaunchLegitimateConfigTransitionDryRun' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken 'ConfigBinding=ValidatedTransitionDryRun'
        $stateAfterDry = (Get-FileHash -LiteralPath $rbFx.paths.stateFilePath -Algorithm SHA256).Hash
        if ($stateBeforeDry -ne $stateAfterDry) { throw 'SAFETY_TEST_FAILED [DryRunMutatedState]: DryRun modified install-state.json!' }
        $passCount++
        Write-Output 'SAFETY_TEST_PASS [LegitimateTransitionDryRunNonMutating]: install-state.json unchanged'

        $rebindStateObj = Get-Content -LiteralPath $rbFx.paths.stateFilePath -Raw | ConvertFrom-Json
        $rebindPinObj   = Get-Content -LiteralPath $rbFx.paths.pinFilePath -Raw | ConvertFrom-Json
        $rebindRes = Invoke-VbNextValidatedMergedConfigRebind -Paths $rbFx.paths -VsInstance $supportedVs -State $rebindStateObj -Pin $rebindPinObj -VsixVersion '1.0.0.5' -InstalledExtensionsDigest $rbFx.extDigest -LiveMergedConfigSha256 $transSha
        if (-not $rebindRes.rebound -or (Test-Path -LiteralPath $rbFx.paths.rebindPendingPath)) { throw 'SAFETY_TEST_FAILED [RebindCommit]: Rebind did not commit cleanly!' }
        $committedState = Get-Content -LiteralPath $rbFx.paths.stateFilePath -Raw | ConvertFrom-Json
        $committedPin   = Get-Content -LiteralPath $rbFx.paths.pinFilePath -Raw | ConvertFrom-Json
        $committedBaseSha = (Get-FileHash -LiteralPath $rbFx.paths.baselineMergedConfigPath -Algorithm SHA256).Hash
        if ($committedState.hostCompatScan.mergedConfigSha256 -ine $transSha -or $committedPin.mergedConfigSha256 -ine $transSha -or $committedBaseSha -ine $transSha) {
            throw 'SAFETY_TEST_FAILED [RebindCommitDigests]: Committed state/pin/baseline digests do not match new mergedConfigSha256!'
        }
        $passCount++
        Write-Output "SAFETY_TEST_PASS [LegitimateTransitionCommittedAtomically]: newSha=$transSha"
        Assert-ScriptSucceeds -ScriptPath $launcher -Name 'LaunchPostRebindHitsExactHashFastPath' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken 'ConfigBinding=ExactHashFastPath'

        # 15.3 Unauthorized codeBase and bindingRedirect changes
        $null = & $resetRebindBaseline
        $badCodeBasePathXml = $validTransitionXml.Replace("$uaBase\LiveCharts.dll", 'C:\Windows\Temp\LiveCharts.dll')
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $badCodeBasePathXml, $utf8NoBomChan)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectUnauthorizedCodeBasePath' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        $badCodeBaseVerXml = $validTransitionXml.Replace('<codeBase version="0.9.7.0" href="' + $uaBase + '\LiveCharts.dll"/>', '<codeBase version="0.9.8.0" href="' + $uaBase + '\LiveCharts.dll"/>')
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $badCodeBaseVerXml, $utf8NoBomChan)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectUnauthorizedCodeBaseVersion' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        $badRedirectXml = $validTransitionXml.Replace('newVersion="13.0.0.0"', 'newVersion="13.0.0.1"')
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $badRedirectXml, $utf8NoBomChan)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectUnauthorizedBindingRedirectChange' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        # 15.4 Unexpected additions, removals, replacements, and non-semantic tampering
        $addAsmXml = $validTransitionXml.Replace('</assemblyBinding>', '<dependentAssembly><assemblyIdentity name="Rogue.Assembly" publicKeyToken="0000000000000000" culture="neutral"/><codeBase version="1.0.0.0" href="' + $uaBase + '\LiveCharts.dll"/></dependentAssembly></assemblyBinding>')
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $addAsmXml, $utf8NoBomChan)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectUnexpectedDependentAssemblyAddition' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        $remAsmXml = $validTransitionXml -replace '(?s)<dependentAssembly>\s*<assemblyIdentity name="Newtonsoft\.Json".*?</dependentAssembly>', ''
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $remAsmXml, $utf8NoBomChan)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectUnexpectedDependentAssemblyRemoval' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        $outsideChangeXml = $validTransitionXml.Replace('value="StableValue"', 'value="TamperedValue"')
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $outsideChangeXml, $utf8NoBomChan)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectUnexpectedChangeOutsideAssemblyBinding' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        $wsOnlyXml = $baseCfgXml + "`n"
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $wsOnlyXml, $utf8NoBomChan)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectUnexplainedWhitespaceOnlyHashChange' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        # 15.4b Pkgdef-backed semantic validation: reject structurally valid-looking but unauthorized removals and rehomes
        $setCustomBaseline = {
            param([string]$CustomBaseXml)
            if (Test-Path -LiteralPath $rbFx.paths.rebindPendingPath) { Remove-Item -LiteralPath $rbFx.paths.rebindPendingPath -Force }
            [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $CustomBaseXml, $utf8NoBomChan)
            $bSha = (Get-FileHash -LiteralPath $rbFx.paths.mergedConfig -Algorithm SHA256).Hash
            $null = Save-VbNextBaselineMergedConfig -MergedConfigPath $rbFx.paths.mergedConfig -BaselinePath $rbFx.paths.baselineMergedConfigPath -ExpectedSha256 $bSha
            $rbFx.state.hostCompatScan.hostInstanceId = [string]$supportedVs.instanceId
            $rbFx.state.hostCompatScan.hostVersion = [string]$supportedVs.installationVersion
            $rbFx.state.hostCompatScan.hostInstallationPath = [string]$supportedVs.installationPath
            $rbFx.state.hostCompatScan.internalVsixVersion = '1.0.0.5'
            $rbFx.state.hostCompatScan.installedExtensionsDigest = $rbFx.extDigest
            $rbFx.state.hostCompatScan.mergedConfigSha256 = $bSha
            $rbFx.state.hostCompatScan.blocking = 0
            Write-VbNextJsonFile -Path $rbFx.paths.stateFilePath -Object $rbFx.state
            $rbFx.pin.mergedConfigSha256 = $bSha
            Write-VbNextJsonFile -Path $rbFx.paths.pinFilePath -Object $rbFx.pin
        }

        # 15.4b-1 Structurally valid removal of unregistered assembly under AppInsights\Core
        $unregRemBase = $baseCfgXml.Replace('</assemblyBinding>', '<dependentAssembly><assemblyIdentity name="Fake.Unregistered" publicKeyToken="0123456789abcdef" culture="neutral"/><codeBase version="1.0.0.0" href="' + $aiCoreBase + '\Fake.Unregistered.dll"/></dependentAssembly></assemblyBinding>')
        & $setCustomBaseline $unregRemBase
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $validTransitionXml, $utf8NoBomChan)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectUnregisteredAppInsightsCoreRemoval' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        # 15.4b-2 Structurally valid removal of registered AppInsights\Core assembly with mismatched version (2.5.0.0 vs pkgdef 2.4.0.0)
        $badVerRemBase = $baseCfgXml.Replace('<codeBase version="2.4.0.0" href="' + $aiCoreBase + '\Microsoft.ApplicationInsights.dll"/>', '<codeBase version="2.5.0.0" href="' + $aiCoreBase + '\Microsoft.ApplicationInsights.dll"/>')
        & $setCustomBaseline $badVerRemBase
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $validTransitionXml, $utf8NoBomChan)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectAppInsightsCoreRemovalVersionMismatchVsPkgdef' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        # 15.4b-3 Unauthorized removal of LiveCharts (registered in UpgradeAssistant pkgdef; must rehome rather than remove)
        $null = & $resetRebindBaseline
        $remLiveChartsXml = $validTransitionXml -replace '(?s)<dependentAssembly>\s*<assemblyIdentity name="LiveCharts" publicKeyToken="0bc1f845d1ebb8df".*?</dependentAssembly>', ''
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $remLiveChartsXml, $utf8NoBomChan)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectRemovalOfUpgradeAssistantRegisteredAssembly' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        # 15.4b-4 Structurally valid rehome to existing UpgradeAssistant DLL (System.Text.Json.dll) not registered in either pkgdef
        $unregRehomeBase = $baseCfgXml.Replace('</assemblyBinding>', '<dependentAssembly><assemblyIdentity name="System.Text.Json" publicKeyToken="cc7b13ffcd2ddd51" culture="neutral"/><codeBase version="8.0.0.0" href="' + $aiCoreBase + '\System.Text.Json.dll"/></dependentAssembly></assemblyBinding>')
        $unregRehomeCur  = $validTransitionXml.Replace('</assemblyBinding>', '<dependentAssembly><assemblyIdentity name="System.Text.Json" publicKeyToken="cc7b13ffcd2ddd51" culture="neutral"/><codeBase version="8.0.0.0" href="' + $uaBase + '\System.Text.Json.dll"/></dependentAssembly></assemblyBinding>')
        & $setCustomBaseline $unregRehomeBase
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $unregRehomeCur, $utf8NoBomChan)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectRehomeOfUnregisteredExistingUpgradeAssistantDll' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        # 15.4b-5 Structurally valid rehome of UpgradeAssistant-registered DLL (NuGet.Versioning) NOT registered in AppInsights\Core pkgdef
        $uaOnlyRehomeBase = $baseCfgXml.Replace('</assemblyBinding>', '<dependentAssembly><assemblyIdentity name="NuGet.Versioning" publicKeyToken="31bf3856ad364e35" culture="neutral"/><codeBase version="6.14.3.1" href="' + $aiCoreBase + '\NuGet.Versioning.dll"/></dependentAssembly></assemblyBinding>')
        $uaOnlyRehomeCur  = $validTransitionXml.Replace('</assemblyBinding>', '<dependentAssembly><assemblyIdentity name="NuGet.Versioning" publicKeyToken="31bf3856ad364e35" culture="neutral"/><codeBase version="6.14.3.1" href="' + $uaBase + '\NuGet.Versioning.dll"/></dependentAssembly></assemblyBinding>')
        & $setCustomBaseline $uaOnlyRehomeBase
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $uaOnlyRehomeCur, $utf8NoBomChan)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectRehomeNotRegisteredInAppInsightsCorePkgdef' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        # 15.4b-6 Structurally valid rehome of LiveCharts with matching baseline/target version (0.9.6.0) that mismatches pkgdefs (0.9.7.0)
        $badVerRehomeBase = $baseCfgXml.Replace('<codeBase version="0.9.7.0" href="' + $aiCoreBase + '\LiveCharts.dll"/>', '<codeBase version="0.9.6.0" href="' + $aiCoreBase + '\LiveCharts.dll"/>')
        $badVerRehomeCur  = $validTransitionXml.Replace('<codeBase version="0.9.7.0" href="' + $uaBase + '\LiveCharts.dll"/>', '<codeBase version="0.9.6.0" href="' + $uaBase + '\LiveCharts.dll"/>')
        & $setCustomBaseline $badVerRehomeBase
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $badVerRehomeCur, $utf8NoBomChan)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectRehomeVersionMismatchVsPkgdef' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        # 15.4b-7 Structurally valid rehome of LiveCharts with mismatched publicKeyToken vs pkgdefs
        $badPktRehomeBase = $baseCfgXml.Replace('<assemblyIdentity name="LiveCharts" publicKeyToken="0bc1f845d1ebb8df" culture="neutral"/>', '<assemblyIdentity name="LiveCharts" publicKeyToken="1111111111111111" culture="neutral"/>')
        $badPktRehomeCur  = $validTransitionXml.Replace('<assemblyIdentity name="LiveCharts" publicKeyToken="0bc1f845d1ebb8df" culture="neutral"/>', '<assemblyIdentity name="LiveCharts" publicKeyToken="1111111111111111" culture="neutral"/>')
        & $setCustomBaseline $badPktRehomeBase
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $badPktRehomeCur, $utf8NoBomChan)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectRehomePublicKeyTokenMismatchVsPkgdef' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'
        # 15.5 Other binding-field mismatches still fail closed even with a legitimate config transition
        $null = & $resetRebindBaseline
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $validTransitionXml, $utf8NoBomChan)
        $rbFx.state.hostCompatScan.hostInstanceId = 'deadbeef'
        Write-VbNextJsonFile -Path $rbFx.paths.stateFilePath -Object $rbFx.state
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectOtherFieldMismatchDuringValidTransition_HostId' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'
        $rbFx.state.hostCompatScan.hostInstanceId = [string]$supportedVs.instanceId
        $rbFx.state.hostCompatScan.installedExtensionsDigest = '0000000000000000000000000000000000000000000000000000000000000000'
        Write-VbNextJsonFile -Path $rbFx.paths.stateFilePath -Object $rbFx.state
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectOtherFieldMismatchDuringValidTransition_Inventory' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        # 15.6 Failed compatibility scan (blocking > 0 and nonzero exit)
        $null = & $resetRebindBaseline
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $validTransitionXml, $utf8NoBomChan)
        $realScanBackup = Join-Path $work 'HostCompatScan.real.exe'
        Copy-Item -LiteralPath $rbFx.paths.hostCompatScanExe -Destination $realScanBackup -Force
        $stubBlockingCs = 'using System.IO; public class Program { public static int Main(string[] a) { File.WriteAllText(a[2], "blocking"); File.WriteAllText(a[3], "{\"blocking\":1,\"boundedRazor\":0,\"outsideScanRoot\":0,\"outOfProcess\":0,\"advisory\":0,\"findingCount\":1}"); return 0; } }'
        $stubFailCs     = 'public class Program { public static int Main(string[] a) { return 2; } }'
        Add-Type -TypeDefinition $stubBlockingCs -OutputAssembly $rbFx.paths.hostCompatScanExe -OutputType ConsoleApplication
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectRebindWhenHostCompatScanHasBlockingFindings' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BLOCKING]'
        Remove-Item -LiteralPath $rbFx.paths.hostCompatScanExe -Force
        Add-Type -TypeDefinition $stubFailCs -OutputAssembly $rbFx.paths.hostCompatScanExe -OutputType ConsoleApplication
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectRebindWhenHostCompatScanExitsNonZero' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_FAILED]'
        Copy-Item -LiteralPath $realScanBackup -Destination $rbFx.paths.hostCompatScanExe -Force

        # 15.7 Interrupted or inconsistent rebinding
        # 15.7a Missing baseline snapshot
        $null = & $resetRebindBaseline
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $validTransitionXml, $utf8NoBomChan)
        Remove-Item -LiteralPath $rbFx.paths.baselineMergedConfigPath -Force
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectRebindWhenBaselineSnapshotMissing' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        # 15.7b Tampered baseline snapshot
        $null = & $resetRebindBaseline
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $validTransitionXml, $utf8NoBomChan)
        [System.IO.File]::WriteAllText($rbFx.paths.baselineMergedConfigPath, $validTransitionXml, $utf8NoBomChan)
        Assert-ScriptRejects -ScriptPath $launcher -Name 'RejectRebindWhenBaselineSnapshotTampered' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_BINDING_MISMATCH]'

        # 15.7c Interrupted before commit (clean abort, prior state preserved, no pending marker)
        $baseShaPre = & $resetRebindBaseline
        [System.IO.File]::WriteAllText($rbFx.paths.mergedConfig, $validTransitionXml, $utf8NoBomChan)
        $faultCfgPath = Join-Path $rbFx.paths.stateRoot 'fault-rebind.json'
        $prevFaultEnv = $env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG
        try {
            Write-VbNextJsonFile -Path $faultCfgPath -Object ([ordered]@{ testHarness = 'Test-VbNextVsInstaller'; stage = 'LauncherRebindBeforeCommit'; oneShot = $true; token = '[SIMULATED_REBIND_PRECOMMIT_FAULT]' })
            $env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG = $faultCfgPath
            $preThrew = $false
            try {
                $stObj = Get-Content -LiteralPath $rbFx.paths.stateFilePath -Raw | ConvertFrom-Json
                $pnObj = Get-Content -LiteralPath $rbFx.paths.pinFilePath -Raw | ConvertFrom-Json
                $null = Invoke-VbNextValidatedMergedConfigRebind -Paths $rbFx.paths -VsInstance $supportedVs -State $stObj -Pin $pnObj -VsixVersion '1.0.0.5' -InstalledExtensionsDigest $rbFx.extDigest -LiveMergedConfigSha256 $transSha
            } catch {
                if ($_.Exception.Message -like '*[SIMULATED_REBIND_PRECOMMIT_FAULT]*') { $preThrew = $true } else { throw }
            }
            if (-not $preThrew -or (Test-Path -LiteralPath $rbFx.paths.rebindPendingPath)) { throw 'SAFETY_TEST_FAILED [PreCommitFault]: Expected clean abort without pending marker!' }
            $stAfterPre = Get-Content -LiteralPath $rbFx.paths.stateFilePath -Raw | ConvertFrom-Json
            if ($stAfterPre.hostCompatScan.mergedConfigSha256 -ine $baseShaPre) { throw 'SAFETY_TEST_FAILED [PreCommitFault]: Prior state was modified!' }
            $passCount++
            Write-Output 'SAFETY_TEST_PASS [InterruptedRebindBeforeCommitPreservesPriorState]: Clean abort, prior state intact'

            # 15.7d Interrupted mid-commit (pending marker remains -> subsequent launch fails closed)
            Write-VbNextJsonFile -Path $faultCfgPath -Object ([ordered]@{ testHarness = 'Test-VbNextVsInstaller'; stage = 'LauncherRebindMidCommit'; oneShot = $true; token = '[SIMULATED_REBIND_MIDCOMMIT_FAULT]' })
            $midThrew = $false
            try {
                $stObj = Get-Content -LiteralPath $rbFx.paths.stateFilePath -Raw | ConvertFrom-Json
                $pnObj = Get-Content -LiteralPath $rbFx.paths.pinFilePath -Raw | ConvertFrom-Json
                $null = Invoke-VbNextValidatedMergedConfigRebind -Paths $rbFx.paths -VsInstance $supportedVs -State $stObj -Pin $pnObj -VsixVersion '1.0.0.5' -InstalledExtensionsDigest $rbFx.extDigest -LiveMergedConfigSha256 $transSha
            } catch {
                if ($_.Exception.Message -like '*[SIMULATED_REBIND_MIDCOMMIT_FAULT]*') { $midThrew = $true } else { throw }
            }
            if (-not $midThrew -or -not (Test-Path -LiteralPath $rbFx.paths.rebindPendingPath)) { throw 'SAFETY_TEST_FAILED [MidCommitFault]: Expected pending marker to remain on mid-commit interruption!' }
            Assert-ScriptRejects -ScriptPath $launcher -Name 'LaunchFailsClosedOnInterruptedRebindPendingMarker' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_REBIND_INTERRUPTED]'

            # 15.7e Even if pending marker were removed, state/pin mergedConfigSha256 disagreement still fails closed
            Remove-Item -LiteralPath $rbFx.paths.rebindPendingPath -Force
            Assert-ScriptRejects -ScriptPath $launcher -Name 'LaunchFailsClosedOnStatePinMergedConfigInconsistency' -ArgList @('-RootSuffix', $rebindSuffix, '-VsInstallPath', [string]$supportedVs.installationPath, '-StateRoot', $rebindStateRoot, '-DryRun') -ExpectedToken '[HOSTCOMPATSCAN_STATE_INCONSISTENT]'
        } finally {
            if ($null -eq $prevFaultEnv) { Remove-Item Env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG -ErrorAction SilentlyContinue } else { $env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG = $prevFaultEnv }
        }
    } finally {
        Remove-SyntheticFixture -Fx $rbFx
    }

    Write-Output "ALL_INSTALLER_SAFETY_TESTS_PASSED: $passCount/$passCount"
} finally {
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
}
