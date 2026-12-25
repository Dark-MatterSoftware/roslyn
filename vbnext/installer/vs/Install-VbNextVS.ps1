<#
.SYNOPSIS
    Self-contained VB.Next Visual Studio public installer (IDE-4 Stage 3/4).
    Installs verified VB.Next distribution bundles into an isolated Visual Studio root-suffix hive
    with fail-closed host verification, ownership/collision protection, previous-version rollback
    snapshot integration, explicit 5-extension registration, isolated MEF cache invalidation,
    HostCompatScan validation, and hive-scoped MSBuild/compiler routing.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$BundleZipPath,

    [string]$RootSuffix = 'VbNext',

    [string]$InstanceId = '',

    [string]$StateRoot = '',

    [string]$VsInstallPath = '',

    [string]$ExpectedBuildChannel = 'development',

    [switch]$DryRunValidationOnly
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

. (Join-Path $PSScriptRoot 'VbNext.Installer.Common.ps1')

# --- 1) Validate RootSuffix & Prerequisites (Fail-Closed) ---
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

# --- 2) Verify Package Integrity BEFORE Any Target Hive Mutation ---
$BundleZipPath = [System.IO.Path]::GetFullPath($BundleZipPath)
if (-not (Test-Path -LiteralPath $BundleZipPath -PathType Leaf)) {
    throw "[PACKAGE_MISSING] Bundle ZIP not found: $BundleZipPath"
}
$coLocatedVerifier = Join-Path $PSScriptRoot 'Test-VbNextVsPackage.ps1'
$repoVerifier = Join-Path $PSScriptRoot '..\..\packaging\vs\Test-VbNextVsPackage.ps1'
if (Test-Path -LiteralPath $coLocatedVerifier -PathType Leaf) {
    $verifierPath = $coLocatedVerifier
} elseif (Test-Path -LiteralPath $repoVerifier -PathType Leaf) {
    $verifierPath = $repoVerifier
} else {
    throw "[VERIFIER_MISSING] Expected package verifier not found at '$coLocatedVerifier' or '$repoVerifier'."
}
$prevEap = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
if ([string]::IsNullOrWhiteSpace($ExpectedBuildChannel) -or $ExpectedBuildChannel -notin @('development', 'release')) {
    throw "[INVALID_EXPECTED_BUILD_CHANNEL] ExpectedBuildChannel must be 'development' or 'release'; got '$ExpectedBuildChannel'"
}
try {
    $verifyOut = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $verifierPath -ZipPath $BundleZipPath -ExpectedBuildChannel $ExpectedBuildChannel 2>&1
    $verifyExit = $LASTEXITCODE
} finally { $ErrorActionPreference = $prevEap }
if ($verifyExit -ne 0) {
    throw "[PACKAGE_INTEGRITY_FAILED] Bundle verification failed before install: $($verifyOut -join ' | ')"
}

$tmpStage = Join-Path ([System.IO.Path]::GetTempPath()) ("vbnext_inst_stage_" + [Guid]::NewGuid().ToString('N'))
[System.IO.Compression.ZipFile]::ExtractToDirectory($BundleZipPath, $tmpStage)
$bm = Get-Content -LiteralPath (Join-Path $tmpStage 'bundle-manifest.json') -Raw | ConvertFrom-Json
$vsixVer = [string]$bm.internalVsixVersion
$inventoryDigest = [string]$bm.inventory.inventoryDigest

# --- 3) Compute Paths, Protected Fingerprints & Hive Ownership / Collision Protection ---
$major = [int]($vs.installationVersion.Split('.')[0])
$paths = Get-VbNextInstallPaths -InstanceId $vs.instanceId -MajorVersion $major -RootSuffix $RootSuffix -StateRoot $StateRoot

$priorHiveExisted = (Test-Path -LiteralPath $paths.hiveLocal)
if ($priorHiveExisted) {
    try {
        $null = Assert-VbNextHiveOwned -HiveLocalPath $paths.hiveLocal -ExpectedRootSuffix $RootSuffix -ExpectedHiveLeaf $paths.hiveLeaf
    } catch {
        Remove-Item -LiteralPath $tmpStage -Recurse -Force -ErrorAction SilentlyContinue
        throw
    }
}

$protectedBefore = Get-VbNextProtectedSnapshot -OrdinaryHiveExtPath $paths.ordinaryHiveExt -VsInstallPath $vs.installationPath

if (-not (Test-Path -LiteralPath $paths.stateRoot)) {
    New-Item -ItemType Directory -Path $paths.stateRoot -Force | Out-Null
}
if (-not (Test-Path -LiteralPath $paths.rollbackDir)) {
    New-Item -ItemType Directory -Path $paths.rollbackDir -Force | Out-Null
}

# Preserve prior verified state info before overwriting install-state.json
$priorStateDoc = $null
if (Test-Path -LiteralPath $paths.stateFilePath -PathType Leaf) {
    try { $priorStateDoc = Get-Content -LiteralPath $paths.stateFilePath -Raw | ConvertFrom-Json } catch { $priorStateDoc = $null }
}
$existingPrevSnapshotPath = $null
if (Test-Path -LiteralPath (Join-Path $paths.prevSnapshotDir 'snapshot-manifest.json') -PathType Leaf) {
    $existingPrevSnapshotPath = $paths.prevSnapshotDir
}

# --- 3b) File-Availability & Process Lock Preflight BEFORE Mutating State or Hive ---
if (-not $DryRunValidationOnly) {
    $preflightTargets = New-Object System.Collections.Generic.List[string]
    foreach ($cand in @($paths.dmsTarget, $paths.toolsDir)) {
        if (Test-Path -LiteralPath $cand) { $preflightTargets.Add($cand) }
    }
    foreach ($mf in $paths.msBuildImportFiles) {
        if (Test-Path -LiteralPath $mf -PathType Leaf) { $preflightTargets.Add($mf) }
    }
    $legacyMsDirCheck = Join-Path $paths.extRoot 'Microsoft'
    if (Test-Path -LiteralPath $legacyMsDirCheck -PathType Container) {
        foreach ($legacyName in @('Roslyn Compilers','Roslyn Dependencies','Roslyn Expression Evaluators','Roslyn Language Services','Roslyn ServiceHub Services')) {
            $lp = Join-Path $legacyMsDirCheck $legacyName
            if (Test-Path -LiteralPath $lp) { $preflightTargets.Add($lp) }
        }
    }
    $preflightOp = if ($priorHiveExisted -and $null -ne $priorStateDoc -and $priorStateDoc.status -eq 'Verified' -and $priorStateDoc.launchReady -eq $true) { 'Upgrade' } else { 'Install' }
    Assert-VbNextTargetResourcesAvailable -Operation $preflightOp -TargetPaths @($preflightTargets) -RootSuffix $RootSuffix -HiveLeaf $paths.hiveLeaf
}
$completedSteps = New-Object System.Collections.Generic.List[string]
$stateDoc = [ordered]@{
    schemaVersion             = '1.1'
    status                    = 'InProgress'
    launchReady               = $false
    startedUtc                = (Get-Date).ToUniversalTime().ToString('o')
    completedUtc              = $null
    rootSuffix                = $RootSuffix
    hiveLeaf                  = $paths.hiveLeaf
    roslynHive                = $paths.roslynHive
    hiveLocalPath             = $paths.hiveLocal
    hiveRoamPath              = $paths.hiveRoam
    settingsDirPath           = $paths.settingsDirPath
    hostInstanceId            = $vs.instanceId
    hostVersion               = $vs.installationVersion
    hostInstallationPath      = $vs.installationPath
    bundleZipPath             = $BundleZipPath
    bundleZipSha256           = (Get-FileHash -LiteralPath $BundleZipPath -Algorithm SHA256).Hash
    productVersion            = [string]$bm.productVersion
    buildIdentity             = [string]$bm.buildIdentity
    buildChannel              = [string]$bm.buildChannel
    expectedBuildChannel      = $ExpectedBuildChannel
    internalVsixVersion       = $vsixVer
    inventoryDigest           = $inventoryDigest
    installedExtensionsDigest = $null
    sourceCommit              = [string]$bm.sourceProvenance.commit
    priorState                = $(if ($priorHiveExisted) { 'ExistingOwnedHive' } else { 'PriorAbsence' })
    rollbackSnapshotPath      = $existingPrevSnapshotPath
    hostPinPath               = $paths.pinFilePath
    toolsDir                  = $paths.toolsDir
    shortcuts                 = @()
    registeredExtensions      = @()
    completedSteps            = @()
    msbuildImportFiles        = @()
    hostCompatScan            = $null
    failureReason             = $null
}
Write-VbNextJsonFile -Path $paths.stateFilePath -Object $stateDoc

$pinDoc = [ordered]@{
    schemaVersion             = '1.0'
    status                    = 'InProgress'
    launchReady               = $false
    updatedUtc                = (Get-Date).ToUniversalTime().ToString('o')
    rootSuffix                = $RootSuffix
    hiveLeaf                  = $paths.hiveLeaf
    roslynHive                = $paths.roslynHive
    hostInstanceId            = $vs.instanceId
    hostVersion               = $vs.installationVersion
    hostInstallationPath      = $vs.installationPath
    productVersion            = [string]$bm.productVersion
    buildIdentity             = [string]$bm.buildIdentity
    buildChannel              = [string]$bm.buildChannel
    expectedBuildChannel      = $ExpectedBuildChannel
    internalVsixVersion       = $vsixVer
    inventoryDigest           = $inventoryDigest
    installedExtensionsDigest = $null
    hostCompatScanBlocking    = $null
    mergedConfigSha256        = $null
}
Write-VbNextJsonFile -Path $paths.pinFilePath -Object $pinDoc

try {
    Invoke-VbNextInternalTestFaultHook -Stage 'BeforeMutation' -StateRoot $paths.stateRoot

    if ($DryRunValidationOnly) {
        $dryMsBuild = Join-Path $paths.stateRoot 'dryrun-msbuild'
        $compDir = Join-Path $paths.dmsTarget "VB.Next Compilers\$vsixVer"
        $stateDoc.msbuildImportFiles = @(Write-VbNextMsBuildImportBeforeFiles -HiveName $paths.roslynHive -CompilerDir $compDir -MsBuildUserRoot $dryMsBuild)
        $stateDoc.status = 'DryRunValidated'
        $stateDoc.launchReady = $false
        $stateDoc.completedUtc = (Get-Date).ToUniversalTime().ToString('o')
        Write-VbNextJsonFile -Path $paths.stateFilePath -Object $stateDoc
        $pinDoc.status = 'DryRunValidated'
        $pinDoc.launchReady = $false
        $pinDoc.updatedUtc = (Get-Date).ToUniversalTime().ToString('o')
        Write-VbNextJsonFile -Path $paths.pinFilePath -Object $pinDoc
        Write-Output "DRYRUN_VALIDATED: RootSuffix=$RootSuffix | VsixVersion=$vsixVer | InventoryDigest=$inventoryDigest"
        return
    }

    # --- 4) Previous-Version Rollback Snapshot Integration ---
    if ($priorHiveExisted -and $null -ne $priorStateDoc -and $priorStateDoc.status -eq 'Verified' -and $priorStateDoc.launchReady -eq $true -and (Test-Path -LiteralPath $paths.dmsTarget -PathType Container)) {
        $snapStage = Join-Path $paths.rollbackDir ("previous-verified.staging." + [Guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $snapStage -Force | Out-Null
        $snapExtDir = Join-Path $snapStage 'extensions'
        Copy-Item -LiteralPath $paths.dmsTarget -Destination $snapExtDir -Recurse -Force
        $snapExtDigest = Get-VbNextDirectoryDigest -DirPath $snapExtDir

        Write-VbNextJsonFile -Path (Join-Path $snapStage 'install-state.json') -Object $priorStateDoc
        if (Test-Path -LiteralPath $paths.ownerMarkerPath -PathType Leaf) {
            Copy-Item -LiteralPath $paths.ownerMarkerPath -Destination (Join-Path $snapStage 'VBNEXT_HIVE_OWNER.json') -Force
        }
        $snapMsBuildDir = Join-Path $snapStage 'msbuild-imports'
        New-Item -ItemType Directory -Path $snapMsBuildDir -Force | Out-Null
        $copiedImports = @()
        foreach ($mf in $paths.msBuildImportFiles) {
            if (Test-Path -LiteralPath $mf -PathType Leaf) {
                $destName = (Split-Path -Leaf (Split-Path -Parent (Split-Path -Parent $mf))) + '__' + (Split-Path -Leaf $mf)
                Copy-Item -LiteralPath $mf -Destination (Join-Path $snapMsBuildDir $destName) -Force
                $copiedImports += $mf
            }
        }
        $snapManifest = [ordered]@{
            schemaVersion               = '1.0'
            verified                    = $true
            createdUtc                  = (Get-Date).ToUniversalTime().ToString('o')
            rootSuffix                  = $RootSuffix
            hiveLeaf                    = $paths.hiveLeaf
            roslynHive                  = $paths.roslynHive
            hostInstanceId              = [string]$priorStateDoc.hostInstanceId
            hostVersion                 = [string]$priorStateDoc.hostVersion
            hostInstallationPath        = [string]$priorStateDoc.hostInstallationPath
            previousProductVersion      = [string]$priorStateDoc.productVersion
            previousBuildIdentity       = [string]$priorStateDoc.buildIdentity
            previousInternalVsixVersion = [string]$priorStateDoc.internalVsixVersion
            previousInventoryDigest     = [string]$priorStateDoc.inventoryDigest
            previousSourceCommit        = [string]$priorStateDoc.sourceCommit
            extensionsDigest            = $snapExtDigest.digest
            extensionsFileCount         = $snapExtDigest.fileCount
            extensionsBytes             = $snapExtDigest.bytes
            copiedMsBuildImports        = $copiedImports
        }
        Write-VbNextJsonFile -Path (Join-Path $snapStage 'snapshot-manifest.json') -Object $snapManifest

        if (Test-Path -LiteralPath $paths.prevSnapshotDir) {
            Remove-Item -LiteralPath $paths.prevSnapshotDir -Recurse -Force
        }
        Move-Item -LiteralPath $snapStage -Destination $paths.prevSnapshotDir -Force
        $stateDoc.rollbackSnapshotPath = $paths.prevSnapshotDir
        $completedSteps.Add('PreviousVersionSnapshotCaptured')
        $stateDoc.completedSteps = @($completedSteps)
        Write-VbNextJsonFile -Path $paths.stateFilePath -Object $stateDoc
    }

    # Persist HostCompatScan tool into StateRoot for self-contained rollback/verification
    if (Test-Path -LiteralPath $paths.toolsDir) {
        Remove-Item -LiteralPath $paths.toolsDir -Recurse -Force
    }
    New-Item -ItemType Directory -Path (Split-Path -Parent $paths.toolsDir) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $tmpStage 'tools\HostCompatScan') -Destination $paths.toolsDir -Recurse -Force
    $completedSteps.Add('SelfContainedToolsStaged')
    $stateDoc.completedSteps = @($completedSteps)

    New-Item -ItemType Directory -Path $paths.extRoot -Force | Out-Null
    $ownerDoc = [ordered]@{
        managedBy      = 'VB.Next-Installer'
        createdUtc     = (Get-Date).ToUniversalTime().ToString('o')
        rootSuffix     = $RootSuffix
        hiveLeaf       = $paths.hiveLeaf
        roslynHive     = $paths.roslynHive
        hostInstanceId = $vs.instanceId
        stateRoot      = $paths.stateRoot
        vsixVersion    = $vsixVer
        sourceCommit   = [string]$bm.sourceProvenance.commit
    }
    Write-VbNextJsonFile -Path $paths.ownerMarkerPath -Object $ownerDoc -Depth 6
    $completedSteps.Add('HiveOwnerWritten')
    $stateDoc.completedSteps = @($completedSteps)

    # Explicit downgrade-by-version migration: remove legacy Microsoft-publisher Roslyn dev folders if present in this owned hive
    $legacyMsDir = Join-Path $paths.extRoot 'Microsoft'
    if (Test-Path -LiteralPath $legacyMsDir) {
        foreach ($legacyName in @('Roslyn Compilers','Roslyn Dependencies','Roslyn Expression Evaluators','Roslyn Language Services','Roslyn ServiceHub Services')) {
            $lp = Join-Path $legacyMsDir $legacyName
            if (Test-Path -LiteralPath $lp) { Remove-Item -LiteralPath $lp -Recurse -Force }
        }
    }

    if (Test-Path -LiteralPath $paths.dmsTarget) { Remove-Item -LiteralPath $paths.dmsTarget -Recurse -Force }
    Copy-Item -LiteralPath (Join-Path $tmpStage 'extensions\Dark Matter Software') -Destination $paths.dmsTarget -Recurse -Force
    $installedDigest = Get-VbNextDirectoryDigest -DirPath $paths.dmsTarget
    $stateDoc.installedExtensionsDigest = $installedDigest.digest
    $pinDoc.installedExtensionsDigest = $installedDigest.digest
    $completedSteps.Add('ExtensionsCopied')
    $stateDoc.completedSteps = @($completedSteps)

    Invoke-VbNextInternalTestFaultHook -Stage 'AfterExtensionCopy' -StateRoot $paths.stateRoot

    # Explicit registration of all 5 extensions via VSRegEdit.exe (never VSIXInstaller.exe)
    $stateDoc.registeredExtensions = @(Register-VbNextFiveExtensions -VsRegEditPath $vs.vsRegEdit -VsInstallPath $vs.installationPath -RootSuffix $RootSuffix -DmsTargetDir $paths.dmsTarget -VsixVersion $vsixVer)
    $completedSteps.Add('ExtensionsRegistered')
    $stateDoc.completedSteps = @($completedSteps)

    # Invalidate isolated hive ComponentModelCache & touch extensions.configurationchanged
    Clear-VbNextIsolatedMefCache -HiveLocalPath $paths.hiveLocal -ExpectedRootSuffix $RootSuffix
    $completedSteps.Add('MefCacheInvalidated')
    $stateDoc.completedSteps = @($completedSteps)

    # Generate fresh merged configuration via devenv /RootSuffix <RootSuffix> /updateconfiguration
    $updateLog = Join-Path $paths.stateRoot 'updateconfiguration-activitylog.xml'
    Invoke-VbNextUpdateConfiguration -DevEnvPath $vs.devEnv -RootSuffix $RootSuffix -LogPath $updateLog -ExpectedMergedConfigPath $paths.mergedConfig
    $completedSteps.Add('ConfigurationUpdated')
    $stateDoc.completedSteps = @($completedSteps)

    # Validate freshly regenerated merged devenv.exe.config with persisted HostCompatScan.exe
    $scanTxt = Join-Path $paths.stateRoot 'hostcompat-scan.txt'
    $scanJson = Join-Path $paths.stateRoot 'hostcompat-scan.json'
    $scanSummary = Invoke-VbNextHostCompatScan -ScanExePath $paths.hostCompatScanExe -VsInstallPath $vs.installationPath -DmsTargetDir $paths.dmsTarget -MergedConfigPath $paths.mergedConfig -OutTxtPath $scanTxt -OutJsonPath $scanJson -HostInstanceId $vs.instanceId -HostVersion $vs.installationVersion -InternalVsixVersion $vsixVer -InstalledExtensionsDigest $installedDigest.digest
    $stateDoc.hostCompatScan = $scanSummary
    $pinDoc.hostCompatScanBlocking = $scanSummary.blocking
    $pinDoc.mergedConfigSha256 = $scanSummary.mergedConfigSha256
    $null = Save-VbNextBaselineMergedConfig -MergedConfigPath $paths.mergedConfig -BaselinePath $paths.baselineMergedConfigPath -ExpectedSha256 $scanSummary.mergedConfigSha256
    $completedSteps.Add('HostCompatScanPassed')
    $stateDoc.completedSteps = @($completedSteps)

    # Write hive-scoped MSBuild ImportBefore files for VB.Next compiler routing
    $compilerDir = Join-Path $paths.dmsTarget "VB.Next Compilers\$vsixVer"
    $stateDoc.msbuildImportFiles = @(Write-VbNextMsBuildImportBeforeFiles -HiveName $paths.roslynHive -CompilerDir $compilerDir -MsBuildUserRoot $paths.msBuildUserRoot)
    Assert-VbNextMsBuildRoutingValid -HiveName $paths.roslynHive -ExpectedCompilerDir $compilerDir -MsBuildUserRoot $paths.msBuildUserRoot
    $completedSteps.Add('MsBuildImportBeforeWritten')
    $stateDoc.completedSteps = @($completedSteps)

    # Assert protected environments were NOT modified
    Assert-VbNextProtectedUnchanged -Before $protectedBefore -OrdinaryHiveExtPath $paths.ordinaryHiveExt -VsInstallPath $vs.installationPath
    $completedSteps.Add('ProtectedEnvironmentsVerified')
    $stateDoc.completedSteps = @($completedSteps)

    $stateDoc.status = 'Verified'
    $stateDoc.launchReady = $true
    $stateDoc.completedUtc = (Get-Date).ToUniversalTime().ToString('o')
    Write-VbNextJsonFile -Path $paths.stateFilePath -Object $stateDoc

    $pinDoc.status = 'Verified'
    $pinDoc.launchReady = $true
    $pinDoc.updatedUtc = (Get-Date).ToUniversalTime().ToString('o')
    Write-VbNextJsonFile -Path $paths.pinFilePath -Object $pinDoc
    if (Test-Path -LiteralPath $paths.rebindPendingPath -PathType Leaf) { Remove-Item -LiteralPath $paths.rebindPendingPath -Force }

    Write-Output "INSTALL_VERIFIED: RootSuffix=$RootSuffix | Hive=$($paths.hiveLocal) | RoslynHive=$($paths.roslynHive) | VsixVersion=$vsixVer | HostCompatBlocking=$($scanSummary.blocking) | InventoryDigest=$inventoryDigest | InstalledDigest=$($installedDigest.digest)"
} catch {
    $stateDoc.status = 'Failed'
    $stateDoc.launchReady = $false
    $stateDoc.completedSteps = @($completedSteps)
    $stateDoc.failureReason = $_.Exception.Message
    $stateDoc.completedUtc = (Get-Date).ToUniversalTime().ToString('o')
    Write-VbNextJsonFile -Path $paths.stateFilePath -Object $stateDoc

    $pinDoc.status = 'Failed'
    $pinDoc.launchReady = $false
    $pinDoc.updatedUtc = (Get-Date).ToUniversalTime().ToString('o')
    Write-VbNextJsonFile -Path $paths.pinFilePath -Object $pinDoc
    throw
} finally {
    if (Test-Path -LiteralPath $tmpStage) { Remove-Item -LiteralPath $tmpStage -Recurse -Force -ErrorAction SilentlyContinue }
}
