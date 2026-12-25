<#
.SYNOPSIS
    Self-contained VB.Next Visual Studio rollback script (IDE-4 Stage 4).
    Restores the previous verified VB.Next installation from the captured snapshot,
    restores matching registration, compiler routing, configuration, and installation state,
    invalidates only the owned isolated MEF cache, verifies restored inventory and HostCompatScan
    compatibility before allowing launch, and handles interrupted rollback safely.
#>
[CmdletBinding()]
param(
    [string]$RootSuffix = 'VbNext',

    [string]$InstanceId = '',

    [string]$VsInstallPath = '',

    [string]$StateRoot = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

. (Join-Path $PSScriptRoot 'VbNext.Installer.Common.ps1')

# --- 1) Safe RootSuffix, Live Host Verification & Ownership ---
Test-VbNextSafeRootSuffix -Suffix $RootSuffix
if (-not [Environment]::Is64BitOperatingSystem) {
    throw '[PREREQ_UNSUPPORTED] 64-bit (amd64) Windows is required.'
}

$vs = Resolve-VbNextTargetVsInstance -ReqInstanceId $InstanceId -ReqPath $VsInstallPath -SupportedVersions $script:VbNextSupportedVsVersions
if ($script:VbNextSupportedVsVersions -notcontains $vs.installationVersion) {
    throw "[UNVERIFIED_HOST_VERSION] Visual Studio version '$($vs.installationVersion)' at '$($vs.installationPath)' is not in the verified host list ($($script:VbNextSupportedVsVersions -join ', '))."
}
foreach ($bin in @($vs.devEnv, $vs.vsRegEdit)) {
    if (-not (Test-Path -LiteralPath $bin -PathType Leaf)) {
        throw "[PREREQ_MISSING] Required Visual Studio binary missing: $bin"
    }
}

$major = [int]($vs.installationVersion.Split('.')[0])
$paths = Get-VbNextInstallPaths -InstanceId $vs.instanceId -MajorVersion $major -RootSuffix $RootSuffix -StateRoot $StateRoot
$null = Assert-VbNextHiveOwned -HiveLocalPath $paths.hiveLocal -ExpectedRootSuffix $RootSuffix -ExpectedHiveLeaf $paths.hiveLeaf -ExpectedInstanceId $vs.instanceId

# --- 2) Validate Rollback Snapshot Integrity Before Any Mutation ---
$snapDir = $paths.prevSnapshotDir
$snapManifestPath = Join-Path $snapDir 'snapshot-manifest.json'
$snapExtDir = Join-Path $snapDir 'extensions'
$snapStatePath = Join-Path $snapDir 'install-state.json'

if (-not (Test-Path -LiteralPath $snapManifestPath -PathType Leaf)) {
    throw "[ROLLBACK_SNAPSHOT_MISSING] No previous verified rollback snapshot found at '$snapDir'."
}
try {
    $snapManifest = Get-Content -LiteralPath $snapManifestPath -Raw | ConvertFrom-Json
} catch {
    throw "[ROLLBACK_SNAPSHOT_INVALID] Rollback snapshot manifest is unreadable or invalid JSON: $($_.Exception.Message)"
}
if ($snapManifest.verified -ne $true) {
    throw '[ROLLBACK_SNAPSHOT_INVALID] Rollback snapshot is not marked verified.'
}
if ([string]$snapManifest.rootSuffix -ne $RootSuffix -or [string]$snapManifest.hiveLeaf -ne $paths.hiveLeaf -or [string]$snapManifest.hostInstanceId -ine $vs.instanceId) {
    throw "[ROLLBACK_SNAPSHOT_MISMATCH] Snapshot identity ($($snapManifest.hiveLeaf) / $($snapManifest.hostInstanceId)) does not match target ($($paths.hiveLeaf) / $($vs.instanceId))."
}
if ([string]$snapManifest.hostVersion -ne $vs.installationVersion) {
    throw "[ROLLBACK_HOST_VERSION_DRIFT] Snapshot hostVersion '$($snapManifest.hostVersion)' does not match live host '$($vs.installationVersion)'."
}
if (-not (Test-Path -LiteralPath $snapExtDir -PathType Container) -or -not (Test-Path -LiteralPath $snapStatePath -PathType Leaf)) {
    throw "[ROLLBACK_SNAPSHOT_INCOMPLETE] Snapshot payload or state file missing in '$snapDir'."
}
$actualSnapDigest = Get-VbNextDirectoryDigest -DirPath $snapExtDir
if (-not $actualSnapDigest.exists -or $actualSnapDigest.digest -ne [string]$snapManifest.extensionsDigest) {
    throw "[ROLLBACK_SNAPSHOT_CORRUPTED] Snapshot extensions digest mismatch: expected '$($snapManifest.extensionsDigest)', actual '$($actualSnapDigest.digest)'."
}
if (-not (Test-Path -LiteralPath $paths.hostCompatScanExe -PathType Leaf)) {
    throw "[HOSTCOMPATSCAN_MISSING] Persisted HostCompatScan.exe missing at '$($paths.hostCompatScanExe)'."
}

$snapPriorState = Get-Content -LiteralPath $snapStatePath -Raw | ConvertFrom-Json
$restoredVsixVer = [string]$snapManifest.previousInternalVsixVersion
if ([string]::IsNullOrWhiteSpace($restoredVsixVer)) {
    throw '[ROLLBACK_SNAPSHOT_INVALID] Snapshot missing previousInternalVsixVersion.'
}

# Read current state if present (to know if a different VSIX version needs stale registration cleanup)
$currentVsixVer = ''
if (Test-Path -LiteralPath $paths.stateFilePath -PathType Leaf) {
    try {
        $curState = Get-Content -LiteralPath $paths.stateFilePath -Raw | ConvertFrom-Json
        $currentVsixVer = [string]$curState.internalVsixVersion
    } catch { $currentVsixVer = '' }
}

$protectedBefore = Get-VbNextProtectedSnapshot -OrdinaryHiveExtPath $paths.ordinaryHiveExt -VsInstallPath $vs.installationPath

# --- 2b) File-Availability & Process Lock Preflight BEFORE Mutating State or Hive ---
$rbPreflightTargets = New-Object System.Collections.Generic.List[string]
if (Test-Path -LiteralPath $paths.dmsTarget) { $rbPreflightTargets.Add($paths.dmsTarget) }
foreach ($mf in $paths.msBuildImportFiles) {
    if (Test-Path -LiteralPath $mf -PathType Leaf) { $rbPreflightTargets.Add($mf) }
}
Assert-VbNextTargetResourcesAvailable -Operation 'Rollback' -TargetPaths @($rbPreflightTargets) -RootSuffix $RootSuffix -HiveLeaf $paths.hiveLeaf
# --- 3) Mark RollingBack / launchReady=false BEFORE Mutation (Safe Interrupted Rollback) ---
$completedSteps = New-Object System.Collections.Generic.List[string]
$rollbackStateDoc = [ordered]@{
    schemaVersion             = '1.1'
    status                    = 'RollingBack'
    launchReady               = $false
    startedUtc                = (Get-Date).ToUniversalTime().ToString('o')
    completedUtc              = $null
    restoredFromRollbackUtc   = $null
    rootSuffix                = $RootSuffix
    hiveLeaf                  = $paths.hiveLeaf
    roslynHive                = $paths.roslynHive
    hiveLocalPath             = $paths.hiveLocal
    hiveRoamPath              = $paths.hiveRoam
    settingsDirPath           = $paths.settingsDirPath
    hostInstanceId            = $vs.instanceId
    hostVersion               = $vs.installationVersion
    hostInstallationPath      = $vs.installationPath
    bundleZipPath             = [string]$snapPriorState.bundleZipPath
    bundleZipSha256           = [string]$snapPriorState.bundleZipSha256
    productVersion            = [string]$snapManifest.previousProductVersion
    buildIdentity             = [string]$snapManifest.previousBuildIdentity
    internalVsixVersion       = $restoredVsixVer
    inventoryDigest           = [string]$snapManifest.previousInventoryDigest
    installedExtensionsDigest = $null
    sourceCommit              = [string]$snapManifest.previousSourceCommit
    priorState                = 'RollbackRestore'
    rollbackSnapshotPath      = $snapDir
    hostPinPath               = $paths.pinFilePath
    toolsDir                  = $paths.toolsDir
    shortcuts                 = @()
    registeredExtensions      = @()
    completedSteps            = @()
    msbuildImportFiles        = @()
    hostCompatScan            = $null
    failureReason             = $null
}
Write-VbNextJsonFile -Path $paths.stateFilePath -Object $rollbackStateDoc

$rollbackPinDoc = [ordered]@{
    schemaVersion             = '1.0'
    status                    = 'RollingBack'
    launchReady               = $false
    updatedUtc                = (Get-Date).ToUniversalTime().ToString('o')
    rootSuffix                = $RootSuffix
    hiveLeaf                  = $paths.hiveLeaf
    roslynHive                = $paths.roslynHive
    hostInstanceId            = $vs.instanceId
    hostVersion               = $vs.installationVersion
    hostInstallationPath      = $vs.installationPath
    productVersion            = [string]$snapManifest.previousProductVersion
    buildIdentity             = [string]$snapManifest.previousBuildIdentity
    internalVsixVersion       = $restoredVsixVer
    inventoryDigest           = [string]$snapManifest.previousInventoryDigest
    installedExtensionsDigest = $null
    hostCompatScanBlocking    = $null
    mergedConfigSha256        = $null
}
Write-VbNextJsonFile -Path $paths.pinFilePath -Object $rollbackPinDoc

try {
    # --- 4) Restore Extension Payload & Verify Restored Inventory Digest ---
    New-Item -ItemType Directory -Path $paths.extRoot -Force | Out-Null
    if (Test-Path -LiteralPath $paths.dmsTarget) {
        Remove-Item -LiteralPath $paths.dmsTarget -Recurse -Force
    }
    Copy-Item -LiteralPath $snapExtDir -Destination $paths.dmsTarget -Recurse -Force

    $restoredDigest = Get-VbNextDirectoryDigest -DirPath $paths.dmsTarget
    if (-not $restoredDigest.exists -or $restoredDigest.digest -ne [string]$snapManifest.extensionsDigest) {
        throw "[ROLLBACK_RESTORE_DIGEST_MISMATCH] Restored extensions digest '$($restoredDigest.digest)' does not match snapshot digest '$($snapManifest.extensionsDigest)'."
    }
    $rollbackStateDoc.installedExtensionsDigest = $restoredDigest.digest
    $rollbackPinDoc.installedExtensionsDigest = $restoredDigest.digest
    $completedSteps.Add('PayloadRestoredAndVerified')
    $rollbackStateDoc.completedSteps = @($completedSteps)

    Invoke-VbNextInternalTestFaultHook -Stage 'RollbackAfterPayloadRestore' -StateRoot $paths.stateRoot

    # Restore ownership marker with restored metadata
    $ownerDoc = [ordered]@{
        managedBy      = 'VB.Next-Installer'
        createdUtc     = (Get-Date).ToUniversalTime().ToString('o')
        rootSuffix     = $RootSuffix
        hiveLeaf       = $paths.hiveLeaf
        roslynHive     = $paths.roslynHive
        hostInstanceId = $vs.instanceId
        stateRoot      = $paths.stateRoot
        vsixVersion    = $restoredVsixVer
        sourceCommit   = [string]$snapManifest.previousSourceCommit
    }
    Write-VbNextJsonFile -Path $paths.ownerMarkerPath -Object $ownerDoc -Depth 6
    $completedSteps.Add('OwnerMarkerRestored')
    $rollbackStateDoc.completedSteps = @($completedSteps)

    # --- 5) Restore Extension Registration (and remove stale version entries if version changed) ---
    if (-not [string]::IsNullOrWhiteSpace($currentVsixVer) -and $currentVsixVer -ne $restoredVsixVer) {
        foreach ($r in $script:VbNextExtensionRegistrations) {
            $staleVal = "$($r.Id),$currentVsixVer"
            & $vs.vsRegEdit remove $vs.installationPath $RootSuffix HKCU 'ExtensionManager\EnabledExtensions' $staleVal 2>&1 | Out-Null
        }
    }
    $rollbackStateDoc.registeredExtensions = @(Register-VbNextFiveExtensions -VsRegEditPath $vs.vsRegEdit -VsInstallPath $vs.installationPath -RootSuffix $RootSuffix -DmsTargetDir $paths.dmsTarget -VsixVersion $restoredVsixVer)
    $completedSteps.Add('ExtensionsRegistered')
    $rollbackStateDoc.completedSteps = @($completedSteps)

    # --- 6) Invalidate ONLY the Owned Isolated MEF Cache ---
    Clear-VbNextIsolatedMefCache -HiveLocalPath $paths.hiveLocal -ExpectedRootSuffix $RootSuffix
    $completedSteps.Add('IsolatedMefCacheInvalidated')
    $rollbackStateDoc.completedSteps = @($completedSteps)

    # --- 7) Regenerate Merged Configuration ---
    $updateLog = Join-Path $paths.stateRoot 'rollback-updateconfiguration-activitylog.xml'
    Invoke-VbNextUpdateConfiguration -DevEnvPath $vs.devEnv -RootSuffix $RootSuffix -LogPath $updateLog -ExpectedMergedConfigPath $paths.mergedConfig
    $completedSteps.Add('ConfigurationUpdated')
    $rollbackStateDoc.completedSteps = @($completedSteps)

    Invoke-VbNextInternalTestFaultHook -Stage 'RollbackBeforeVerify' -StateRoot $paths.stateRoot

    # --- 8) Verify Restored Compatibility via HostCompatScan ---
    $scanTxt = Join-Path $paths.stateRoot 'rollback-hostcompat-scan.txt'
    $scanJson = Join-Path $paths.stateRoot 'rollback-hostcompat-scan.json'
    $scanSummary = Invoke-VbNextHostCompatScan -ScanExePath $paths.hostCompatScanExe -VsInstallPath $vs.installationPath -DmsTargetDir $paths.dmsTarget -MergedConfigPath $paths.mergedConfig -OutTxtPath $scanTxt -OutJsonPath $scanJson -HostInstanceId $vs.instanceId -HostVersion $vs.installationVersion -InternalVsixVersion $restoredVsixVer -InstalledExtensionsDigest $restoredDigest.digest
    $rollbackStateDoc.hostCompatScan = $scanSummary
    $rollbackPinDoc.hostCompatScanBlocking = $scanSummary.blocking
    $rollbackPinDoc.mergedConfigSha256 = $scanSummary.mergedConfigSha256
    $null = Save-VbNextBaselineMergedConfig -MergedConfigPath $paths.mergedConfig -BaselinePath $paths.baselineMergedConfigPath -ExpectedSha256 $scanSummary.mergedConfigSha256
    $completedSteps.Add('HostCompatScanPassed')
    $rollbackStateDoc.completedSteps = @($completedSteps)

    # --- 9) Restore & Verify Matching Compiler Routing ---
    $compilerDir = Join-Path $paths.dmsTarget "VB.Next Compilers\$restoredVsixVer"
    $rollbackStateDoc.msbuildImportFiles = @(Write-VbNextMsBuildImportBeforeFiles -HiveName $paths.roslynHive -CompilerDir $compilerDir -MsBuildUserRoot $paths.msBuildUserRoot)
    Assert-VbNextMsBuildRoutingValid -HiveName $paths.roslynHive -ExpectedCompilerDir $compilerDir -MsBuildUserRoot $paths.msBuildUserRoot
    $completedSteps.Add('CompilerRoutingRestoredAndVerified')
    $rollbackStateDoc.completedSteps = @($completedSteps)

    # --- 10) Assert Protected Environments Unchanged ---
    Assert-VbNextProtectedUnchanged -Before $protectedBefore -OrdinaryHiveExtPath $paths.ordinaryHiveExt -VsInstallPath $vs.installationPath
    $completedSteps.Add('ProtectedEnvironmentsVerified')
    $rollbackStateDoc.completedSteps = @($completedSteps)

    $nowUtc = (Get-Date).ToUniversalTime().ToString('o')
    $rollbackStateDoc.status = 'Verified'
    $rollbackStateDoc.launchReady = $true
    $rollbackStateDoc.completedUtc = $nowUtc
    $rollbackStateDoc.restoredFromRollbackUtc = $nowUtc
    Write-VbNextJsonFile -Path $paths.stateFilePath -Object $rollbackStateDoc

    $rollbackPinDoc.status = 'Verified'
    $rollbackPinDoc.launchReady = $true
    $rollbackPinDoc.updatedUtc = $nowUtc
    Write-VbNextJsonFile -Path $paths.pinFilePath -Object $rollbackPinDoc
    if (Test-Path -LiteralPath $paths.rebindPendingPath -PathType Leaf) { Remove-Item -LiteralPath $paths.rebindPendingPath -Force }

    Write-Output "ROLLBACK_VERIFIED: RootSuffix=$RootSuffix | RestoredProduct=$($rollbackStateDoc.productVersion) | RestoredVsixVersion=$restoredVsixVer | RestoredDigest=$($restoredDigest.digest) | HostCompatBlocking=$($scanSummary.blocking)"
} catch {
    $nowUtc = (Get-Date).ToUniversalTime().ToString('o')
    $rollbackStateDoc.status = 'RollbackFailed'
    $rollbackStateDoc.launchReady = $false
    $rollbackStateDoc.completedSteps = @($completedSteps)
    $rollbackStateDoc.failureReason = $_.Exception.Message
    $rollbackStateDoc.completedUtc = $nowUtc
    Write-VbNextJsonFile -Path $paths.stateFilePath -Object $rollbackStateDoc

    $rollbackPinDoc.status = 'RollbackFailed'
    $rollbackPinDoc.launchReady = $false
    $rollbackPinDoc.updatedUtc = $nowUtc
    Write-VbNextJsonFile -Path $paths.pinFilePath -Object $rollbackPinDoc
    throw
}
