<#
.SYNOPSIS
    Self-contained VB.Next Visual Studio compatibility refresh script (IDE-4 Stage 6).
    Refreshes an owned isolated VB.Next installation after a Visual Studio host update:
    detects actual host identity/version, requires an explicit verified host compatibility
    decision (built-in verified list or explicit approval record via -HostApprovalPath),
    validates hive ownership and installed inventory, runs file-lock preflight,
    marks launch blocked during refresh, invalidates only the owned isolated MEF cache,
    verifies all five extension registrations and compiler routing, regenerates merged
    devenv.exe.config, runs a fresh bound HostCompatScan, and restores launch readiness
    only after all validations succeed.
#>
[CmdletBinding()]
param(
    [string]$RootSuffix = 'VbNext',

    [string]$InstanceId = '',

    [string]$VsInstallPath = '',

    [string]$StateRoot = '',

    [string]$HostApprovalPath = ''
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

. (Join-Path $PSScriptRoot 'VbNext.Installer.Common.ps1')

# --- 1) Safe RootSuffix & Live Host Discovery ---
Test-VbNextSafeRootSuffix -Suffix $RootSuffix
if (-not [Environment]::Is64BitOperatingSystem) {
    throw '[PREREQ_UNSUPPORTED] 64-bit (amd64) Windows is required.'
}

$vs = Resolve-VbNextTargetVsInstance -ReqInstanceId $InstanceId -ReqPath $VsInstallPath -SupportedVersions $script:VbNextSupportedVsVersions
foreach ($bin in @($vs.devEnv, $vs.vsRegEdit)) {
    if (-not (Test-Path -LiteralPath $bin -PathType Leaf)) {
        throw "[PREREQ_MISSING] Required Visual Studio binary missing: $bin"
    }
}

# --- 2) Require Verified Host Compatibility Decision BEFORE Any Mutation ---
$hostDecision = Resolve-VbNextHostCompatibilityDecision -VsInstance $vs -SupportedVersions $script:VbNextSupportedVsVersions -HostApprovalPath $HostApprovalPath

$major = [int]($vs.installationVersion.Split('.')[0])
$paths = Get-VbNextInstallPaths -InstanceId $vs.instanceId -MajorVersion $major -RootSuffix $RootSuffix -StateRoot $StateRoot

# --- 3) Validate Ownership & Existing Installation State BEFORE Any Mutation ---
$null = Assert-VbNextHiveOwned -HiveLocalPath $paths.hiveLocal -ExpectedRootSuffix $RootSuffix -ExpectedHiveLeaf $paths.hiveLeaf -ExpectedInstanceId $vs.instanceId

if (-not (Test-Path -LiteralPath $paths.stateFilePath -PathType Leaf)) {
    throw "[INSTALL_STATE_MISSING] Installation state file missing: '$($paths.stateFilePath)'."
}
try {
    $priorState = Get-Content -LiteralPath $paths.stateFilePath -Raw | ConvertFrom-Json
} catch {
    throw "[INSTALL_STATE_CORRUPT] Installation state file '$($paths.stateFilePath)' is invalid JSON: $($_.Exception.Message)"
}

if ([string]$priorState.hostInstanceId -ine $vs.instanceId) {
    throw "[HOST_IDENTITY_MISMATCH] Recorded hostInstanceId '$($priorState.hostInstanceId)' does not match live host '$($vs.instanceId)'."
}
if ([string]$priorState.rootSuffix -ne $RootSuffix -or [string]$priorState.hiveLeaf -ne $paths.hiveLeaf -or [string]$priorState.roslynHive -ne $paths.roslynHive) {
    throw "[HIVE_STATE_MISMATCH] State hive identity does not match target RootSuffix='$RootSuffix' / HiveLeaf='$($paths.hiveLeaf)'."
}

$vsixVer = [string]$priorState.internalVsixVersion
if ([string]::IsNullOrWhiteSpace($vsixVer)) {
    throw '[INSTALL_STATE_INCOMPLETE] Missing internalVsixVersion in install-state.json.'
}
$expectedDigest = [string]$priorState.installedExtensionsDigest
if ([string]::IsNullOrWhiteSpace($expectedDigest)) {
    throw '[INSTALL_STATE_INCOMPLETE] Missing installedExtensionsDigest in install-state.json.'
}

# --- 4) File-Lock Preflight BEFORE Inventory Hashing or Any Mutation ---
$preflightTargets = New-Object System.Collections.Generic.List[string]
foreach ($p in @($paths.dmsTarget, $paths.mefCache, $paths.mergedConfig, $paths.stateFilePath, $paths.pinFilePath)) {
    if (-not [string]::IsNullOrWhiteSpace($p) -and (Test-Path -LiteralPath $p)) {
        $preflightTargets.Add($p)
    }
}
Assert-VbNextTargetResourcesAvailable -Operation 'RefreshForVsUpdate' -TargetPaths @($preflightTargets) -RootSuffix $RootSuffix -HiveLeaf $paths.hiveLeaf

# --- 5) Validate Installed Inventory & Compiler Routing BEFORE Any Mutation ---
$liveDigest = Get-VbNextDirectoryDigest -DirPath $paths.dmsTarget
if (-not $liveDigest.exists -or $liveDigest.digest -ne $expectedDigest) {
    throw "[INSTALLED_INVENTORY_MISMATCH] Live installed extensions digest '$($liveDigest.digest)' does not match recorded digest '$expectedDigest'. Reinstall required."
}
foreach ($r in $script:VbNextExtensionRegistrations) {
    $extDir = Join-Path $paths.dmsTarget "$($r.Name)\$vsixVer"
    if (-not (Test-Path -LiteralPath $extDir -PathType Container)) {
        throw "[INSTALL_MISSING_EXT] Expected installed extension directory missing: '$extDir'."
    }
}
$compilerDir = Join-Path $paths.dmsTarget "VB.Next Compilers\$vsixVer"
Assert-VbNextMsBuildRoutingValid -HiveName $paths.roslynHive -ExpectedCompilerDir $compilerDir -MsBuildUserRoot $paths.msBuildUserRoot

# --- 6) Capture Protected Baseline & Mark Refreshing / launchReady=false ---
$protectedBefore = Get-VbNextProtectedSnapshot -OrdinaryHiveExtPath $paths.ordinaryHiveExt -VsInstallPath $vs.installationPath

$priorHostVersion = if ($priorState.PSObject.Properties.Name -contains 'previousHostVersion' -and $priorState.status -eq 'RefreshFailed' -and -not [string]::IsNullOrWhiteSpace([string]$priorState.previousHostVersion)) {
    [string]$priorState.previousHostVersion
} else {
    [string]$priorState.hostVersion
}
$existingRollbackSnap = if ($priorState.PSObject.Properties.Name -contains 'rollbackSnapshotPath') { $priorState.rollbackSnapshotPath } else { $null }
$existingShortcuts = if ($priorState.PSObject.Properties.Name -contains 'shortcuts' -and $null -ne $priorState.shortcuts) { @($priorState.shortcuts) } else { @() }
$existingImports = if ($priorState.PSObject.Properties.Name -contains 'msbuildImportFiles' -and $null -ne $priorState.msbuildImportFiles) { @($priorState.msbuildImportFiles) } else { @($paths.msBuildImportFiles) }
$existingPriorState = if ($priorState.PSObject.Properties.Name -contains 'priorState') { [string]$priorState.priorState } else { 'ExistingOwnedHive' }

$completedSteps = New-Object System.Collections.Generic.List[string]
$startedUtc = (Get-Date).ToUniversalTime().ToString('o')

$refreshStateDoc = [ordered]@{
    schemaVersion             = '1.0'
    status                    = 'Refreshing'
    launchReady               = $false
    startedUtc                = $startedUtc
    completedUtc              = $null
    rootSuffix                = $RootSuffix
    hiveLeaf                  = $paths.hiveLeaf
    roslynHive                = $paths.roslynHive
    hiveLocalPath             = $paths.hiveLocal
    hiveRoamingPath           = $paths.hiveRoam
    settingsDirPath           = $paths.settingsDirPath
    hostInstanceId            = $vs.instanceId
    hostVersion               = $vs.installationVersion
    previousHostVersion       = $priorHostVersion
    hostInstallationPath      = $vs.installationPath
    productVersion            = [string]$priorState.productVersion
    buildIdentity             = [string]$priorState.buildIdentity
    internalVsixVersion       = $vsixVer
    inventoryDigest           = [string]$priorState.inventoryDigest
    installedExtensionsDigest = $liveDigest.digest
    sourceCommit              = [string]$priorState.sourceCommit
    priorState                = $existingPriorState
    rollbackSnapshotPath      = $existingRollbackSnap
    hostPinPath               = $paths.pinFilePath
    toolsDir                  = $paths.toolsDir
    shortcuts                 = $existingShortcuts
    registeredExtensions      = @()
    completedSteps            = @()
    msbuildImportFiles        = $existingImports
    hostCompatScan            = $null
    hostCompatibilityDecision = $null
    refreshedForVsUpdateUtc   = $null
    failureReason             = $null
}
Write-VbNextJsonFile -Path $paths.stateFilePath -Object $refreshStateDoc

$refreshPinDoc = [ordered]@{
    schemaVersion                  = '1.0'
    status                         = 'Refreshing'
    launchReady                    = $false
    updatedUtc                     = $startedUtc
    rootSuffix                     = $RootSuffix
    hiveLeaf                       = $paths.hiveLeaf
    roslynHive                     = $paths.roslynHive
    hostInstanceId                 = $vs.instanceId
    hostVersion                    = $vs.installationVersion
    hostInstallationPath           = $vs.installationPath
    productVersion                 = [string]$priorState.productVersion
    buildIdentity                  = [string]$priorState.buildIdentity
    internalVsixVersion            = $vsixVer
    inventoryDigest                = [string]$priorState.inventoryDigest
    installedExtensionsDigest      = $liveDigest.digest
    hostCompatScanBlocking         = $null
    mergedConfigSha256             = $null
    hostCompatibilityDecisionSha256 = $null
}
Write-VbNextJsonFile -Path $paths.pinFilePath -Object $refreshPinDoc

try {
    Invoke-VbNextInternalTestFaultHook -Stage 'RefreshBeforeMutation' -StateRoot $paths.stateRoot

    # --- 7) Invalidate ONLY Owned Isolated MEF Cache ---
    Clear-VbNextIsolatedMefCache -HiveLocalPath $paths.hiveLocal -ExpectedRootSuffix $RootSuffix
    $completedSteps.Add('IsolatedMefCacheCleared')
    $refreshStateDoc.completedSteps = @($completedSteps)
    Write-VbNextJsonFile -Path $paths.stateFilePath -Object $refreshStateDoc

    Invoke-VbNextInternalTestFaultHook -Stage 'RefreshAfterMefClear' -StateRoot $paths.stateRoot

    # --- 8) Register & Verify All Five Extensions ---
    $registered = Register-VbNextFiveExtensions -VsRegEditPath $vs.vsRegEdit -VsInstallPath $vs.installationPath -RootSuffix $RootSuffix -DmsTargetDir $paths.dmsTarget -VsixVersion $vsixVer
    Assert-VbNextFiveExtensionsRegistered -VsRegEditPath $vs.vsRegEdit -VsInstallPath $vs.installationPath -RootSuffix $RootSuffix -DmsTargetDir $paths.dmsTarget -VsixVersion $vsixVer
    $refreshStateDoc.registeredExtensions = $registered
    $completedSteps.Add('FiveExtensionsRegisteredAndVerified')
    $refreshStateDoc.completedSteps = @($completedSteps)
    Write-VbNextJsonFile -Path $paths.stateFilePath -Object $refreshStateDoc

    # --- 9) Regenerate Merged Configuration ---
    $updateLog = Join-Path $paths.stateRoot 'refresh-updateconfiguration-activitylog.xml'
    Invoke-VbNextUpdateConfiguration -DevEnvPath $vs.devEnv -RootSuffix $RootSuffix -LogPath $updateLog -ExpectedMergedConfigPath $paths.mergedConfig
    $completedSteps.Add('MergedConfigRegenerated')
    $refreshStateDoc.completedSteps = @($completedSteps)
    Write-VbNextJsonFile -Path $paths.stateFilePath -Object $refreshStateDoc

    Invoke-VbNextInternalTestFaultHook -Stage 'RefreshAfterUpdateConfig' -StateRoot $paths.stateRoot

    # --- 10) Re-Verify Compiler Routing & Installed Inventory ---
    Assert-VbNextMsBuildRoutingValid -HiveName $paths.roslynHive -ExpectedCompilerDir $compilerDir -MsBuildUserRoot $paths.msBuildUserRoot
    $postDigest = Get-VbNextDirectoryDigest -DirPath $paths.dmsTarget
    if (-not $postDigest.exists -or $postDigest.digest -ne $expectedDigest) {
        throw "[INSTALLED_INVENTORY_MISMATCH] Installed extensions digest changed during refresh ('$($postDigest.digest)' != '$expectedDigest')."
    }
    $completedSteps.Add('CompilerRoutingAndInventoryVerified')
    $refreshStateDoc.completedSteps = @($completedSteps)

    # --- 11) Run Fresh Bound HostCompatScan ---
    $scanTxt = Join-Path $paths.stateRoot 'refresh-hostcompat-scan.txt'
    $scanJson = Join-Path $paths.stateRoot 'refresh-hostcompat-scan.json'
    $scanSummary = Invoke-VbNextHostCompatScan -ScanExePath $paths.hostCompatScanExe -VsInstallPath $vs.installationPath -DmsTargetDir $paths.dmsTarget -MergedConfigPath $paths.mergedConfig -OutTxtPath $scanTxt -OutJsonPath $scanJson -HostInstanceId $vs.instanceId -HostVersion $vs.installationVersion -InternalVsixVersion $vsixVer -InstalledExtensionsDigest $postDigest.digest
    $refreshStateDoc.hostCompatScan = $scanSummary
    $refreshPinDoc.hostCompatScanBlocking = $scanSummary.blocking
    $refreshPinDoc.mergedConfigSha256 = $scanSummary.mergedConfigSha256
    $null = Save-VbNextBaselineMergedConfig -MergedConfigPath $paths.mergedConfig -BaselinePath $paths.baselineMergedConfigPath -ExpectedSha256 $scanSummary.mergedConfigSha256
    $completedSteps.Add('HostCompatScanPassed')
    $refreshStateDoc.completedSteps = @($completedSteps)
    Write-VbNextJsonFile -Path $paths.stateFilePath -Object $refreshStateDoc

    Invoke-VbNextInternalTestFaultHook -Stage 'RefreshAfterCompatScan' -StateRoot $paths.stateRoot

    # --- 12) Persist Explicit Host Compatibility Approval Record (If Supplied) ---
    if ($hostDecision.source -eq 'ExplicitApprovalRecord') {
        $srcFull = [System.IO.Path]::GetFullPath($HostApprovalPath)
        $dstFull = [System.IO.Path]::GetFullPath($paths.hostApprovalPath)
        if ($srcFull -ine $dstFull) {
            Copy-Item -LiteralPath $srcFull -Destination $dstFull -Force
        }
        $persistedSha = (Get-FileHash -LiteralPath $dstFull -Algorithm SHA256).Hash
        if ($persistedSha -ine [string]$hostDecision.approvalFileSha256) {
            throw "[HOST_APPROVAL_INVALID] Persisted host approval SHA-256 mismatch."
        }
        $refreshPinDoc.hostCompatibilityDecisionSha256 = $persistedSha
    } elseif (Test-Path -LiteralPath $paths.hostApprovalPath -PathType Leaf) {
        Remove-Item -LiteralPath $paths.hostApprovalPath -Force
    }
    $refreshStateDoc.hostCompatibilityDecision = $hostDecision

    # --- 13) Assert Protected Environments Unchanged ---
    Assert-VbNextProtectedUnchanged -Before $protectedBefore -OrdinaryHiveExtPath $paths.ordinaryHiveExt -VsInstallPath $vs.installationPath
    $completedSteps.Add('ProtectedEnvironmentsVerified')
    $refreshStateDoc.completedSteps = @($completedSteps)

    # --- 14) Restore Verified / launchReady=true Only After All Validation Succeeds ---
    $nowUtc = (Get-Date).ToUniversalTime().ToString('o')
    $refreshStateDoc.status = 'Verified'
    $refreshStateDoc.launchReady = $true
    $refreshStateDoc.completedUtc = $nowUtc
    $refreshStateDoc.refreshedForVsUpdateUtc = $nowUtc
    Write-VbNextJsonFile -Path $paths.stateFilePath -Object $refreshStateDoc

    $refreshPinDoc.status = 'Verified'
    $refreshPinDoc.launchReady = $true
    $refreshPinDoc.updatedUtc = $nowUtc
    Write-VbNextJsonFile -Path $paths.pinFilePath -Object $refreshPinDoc
    if (Test-Path -LiteralPath $paths.rebindPendingPath -PathType Leaf) { Remove-Item -LiteralPath $paths.rebindPendingPath -Force }

    Write-Output "REFRESH_VERIFIED: RootSuffix=$RootSuffix | InstanceId=$($vs.instanceId) | PreviousHostVersion=$priorHostVersion | HostVersion=$($vs.installationVersion) | VsixVersion=$vsixVer | InstalledDigest=$($postDigest.digest) | DecisionSource=$($hostDecision.source) | HostCompatBlocking=$($scanSummary.blocking)"
} catch {
    $nowUtc = (Get-Date).ToUniversalTime().ToString('o')
    $refreshStateDoc.status = 'RefreshFailed'
    $refreshStateDoc.launchReady = $false
    $refreshStateDoc.completedSteps = @($completedSteps)
    $refreshStateDoc.failureReason = $_.Exception.Message
    $refreshStateDoc.completedUtc = $nowUtc
    Write-VbNextJsonFile -Path $paths.stateFilePath -Object $refreshStateDoc

    $refreshPinDoc.status = 'RefreshFailed'
    $refreshPinDoc.launchReady = $false
    $refreshPinDoc.updatedUtc = $nowUtc
    Write-VbNextJsonFile -Path $paths.pinFilePath -Object $refreshPinDoc
    throw
}
