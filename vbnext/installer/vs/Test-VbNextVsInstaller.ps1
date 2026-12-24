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

foreach ($s in @($installer, $launcher, $rollback, $uninstall, $restore)) {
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
$supportedVs = @($vs18 | Where-Object { [string]$_.installationVersion -eq '18.13.12503.80' }) | Select-Object -First 1
if (-not $supportedVs) { throw "Verified VS 18.13.12503.80 instance not found for safety test suite." }
$unverifiedVs = @($vs18 | Where-Object { [string]$_.installationVersion -ne '18.13.12503.80' }) | Select-Object -First 1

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
        [string]$RecordedHostVersion = '18.13.12503.80'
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
        $fx.state.hostVersion = '18.13.12503.80'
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
            hostVersion                 = '18.13.12503.80'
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
    Write-Output "ALL_INSTALLER_SAFETY_TESTS_PASSED: $passCount/$passCount"
} finally {
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
}
