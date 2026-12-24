<#
.SYNOPSIS
    Self-contained VB.Next Visual Studio public installer (IDE-4 Stage 3).
    Installs verified VB.Next distribution bundles into an isolated Visual Studio root-suffix hive
    with fail-closed host verification, ownership/collision protection, explicit 5-extension
    registration, isolated MEF cache invalidation, HostCompatScan validation, and hive-scoped
    MSBuild/compiler routing.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$BundleZipPath,

    [string]$RootSuffix = 'VbNext',

    [string]$InstanceId = '',

    [string]$StateRoot = '',

    [string]$VsInstallPath = '',

    [switch]$DryRunValidationOnly,

    [ValidateSet('None', 'BeforeMutation', 'AfterExtensionCopy')]
    [string]$FailureInjectionStage = 'None'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$utf8NoBom = [System.Text.UTF8Encoding]::new($false)
$supportedVsVersions = @('18.13.12503.80')

function Test-VbNextSafeRootSuffix {
    param([string]$Suffix)
    if ([string]::IsNullOrWhiteSpace($Suffix)) {
        throw '[INVALID_ROOT_SUFFIX] RootSuffix cannot be empty (would target the ordinary Visual Studio hive).'
    }
    if ($Suffix -notmatch '^[A-Za-z][A-Za-z0-9_]{1,40}$') {
        throw "[INVALID_ROOT_SUFFIX] RootSuffix '$Suffix' contains invalid characters or length."
    }
    if ($Suffix -ieq 'VbNextStable') {
        throw "[PROTECTED_HIVE] RootSuffix 'VbNextStable' is a protected pre-existing environment and cannot be modified by this installer."
    }
}

function Get-VbNextDirectoryDigest {
    param([string]$DirPath)
    if (-not (Test-Path -LiteralPath $DirPath -PathType Container)) {
        return [ordered]@{ exists = $false; fileCount = 0; bytes = [int64]0; digest = 'ABSENT' }
    }
    $files = @(Get-ChildItem -LiteralPath $DirPath -File -Recurse | Sort-Object { $_.FullName.Substring($DirPath.Length + 1).Replace('\', '/').ToLowerInvariant() })
    $lines = New-Object System.Collections.Generic.List[string]
    $total = [int64]0
    foreach ($f in $files) {
        $rel = $f.FullName.Substring($DirPath.Length + 1).Replace('\', '/')
        $h = (Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash
        $lines.Add("$rel|$($f.Length)|$h")
        $total += $f.Length
    }
    $alg = [System.Security.Cryptography.SHA256]::Create()
    try {
        $dig = ([System.BitConverter]::ToString($alg.ComputeHash($utf8NoBom.GetBytes(($lines -join [char]10))))).Replace('-', '')
    } finally { $alg.Dispose() }
    return [ordered]@{ exists = $true; fileCount = $files.Count; bytes = $total; digest = $dig }
}

function Resolve-VbNextTargetVsInstance {
    param(
        [string]$ReqInstanceId,
        [string]$ReqPath,
        [string[]]$SupportedVersions
    )
    $pf86 = [Environment]::GetEnvironmentVariable('ProgramFiles(x86)')
    $vswhere = Join-Path $pf86 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (-not (Test-Path -LiteralPath $vswhere -PathType Leaf)) {
        throw '[PREREQ_MISSING] vswhere.exe not found; verified Visual Studio 18.x installation required.'
    }
    $rawJson = (& $vswhere -all -prerelease -products * -format json) -join [char]10
    if ([string]::IsNullOrWhiteSpace($rawJson)) {
        throw '[PREREQ_MISSING] vswhere.exe returned no Visual Studio installations.'
    }
    $parsedInstances = $rawJson | ConvertFrom-Json
    $allInstances = @()
    if ($null -ne $parsedInstances) {
        foreach ($inst in $parsedInstances) { $allInstances += $inst }
    }
    $cands = @($allInstances | Where-Object { [string]$_.installationVersion -like '18.*' })
    if ($cands.Count -eq 0) {
        throw '[PREREQ_MISSING] No Visual Studio 18.x instance found via vswhere.exe.'
    }

    $sel = $null
    if (-not [string]::IsNullOrWhiteSpace($ReqPath)) {
        if (-not (Test-Path -LiteralPath $ReqPath -PathType Container)) {
            throw "[UNVERIFIED_HOST_PATH] Explicit VsInstallPath '$ReqPath' does not exist."
        }
        $normReq = [System.IO.Path]::GetFullPath($ReqPath).TrimEnd('\')
        $pathMatches = @($cands | Where-Object {
            -not [string]::IsNullOrWhiteSpace([string]$_.installationPath) -and
            ([System.IO.Path]::GetFullPath([string]$_.installationPath).TrimEnd('\') -ieq $normReq)
        })
        if ($pathMatches.Count -eq 0) {
            throw "[UNVERIFIED_HOST_PATH] Explicit VsInstallPath '$ReqPath' is not a verified Visual Studio 18.x installation registered with vswhere."
        }
        $sel = $pathMatches[0]
        if (-not [string]::IsNullOrWhiteSpace($ReqInstanceId) -and ([string]$sel.instanceId -ine $ReqInstanceId)) {
            throw "[HOST_IDENTITY_MISMATCH] Explicit VsInstallPath '$ReqPath' resolved to instance '$($sel.instanceId)', which does not match requested InstanceId '$ReqInstanceId'."
        }
    } elseif (-not [string]::IsNullOrWhiteSpace($ReqInstanceId)) {
        $idMatches = @($cands | Where-Object { [string]$_.instanceId -ieq $ReqInstanceId })
        if ($idMatches.Count -eq 0) {
            throw "[PREREQ_MISSING] No Visual Studio 18.x instance found matching InstanceId='$ReqInstanceId'."
        }
        $sel = $idMatches[0]
    } else {
        $supportedMatches = @($cands | Where-Object { $SupportedVersions -contains [string]$_.installationVersion })
        if ($supportedMatches.Count -gt 0) {
            $sel = $supportedMatches[0]
        } else {
            $sel = $cands[0]
        }
    }

    $resolvedPath = [string]$sel.installationPath
    $resolvedVer  = [string]$sel.installationVersion
    $resolvedId   = [string]$sel.instanceId
    if ([string]::IsNullOrWhiteSpace($resolvedId) -or [string]::IsNullOrWhiteSpace($resolvedVer) -or [string]::IsNullOrWhiteSpace($resolvedPath)) {
        throw '[UNVERIFIED_HOST_IDENTITY] vswhere returned incomplete Visual Studio instance metadata.'
    }

    return [ordered]@{
        instanceId          = $resolvedId
        installationPath    = $resolvedPath
        installationVersion = $resolvedVer
        productId           = [string]$sel.productId
        devEnv              = Join-Path $resolvedPath 'Common7\IDE\devenv.exe'
        vsRegEdit           = Join-Path $resolvedPath 'Common7\IDE\VSRegEdit.exe'
    }
}

function Write-VbNextMsBuildImportBeforeFiles {
    param(
        [Parameter(Mandatory = $true)][string]$HiveName,
        [Parameter(Mandatory = $true)][string]$CompilerDir,
        [Parameter(Mandatory = $true)][string]$MsBuildUserRoot
    )
    $propsRel = "Imports\Microsoft.Common.props\ImportBefore\Roslyn.Compilers.Extension.$HiveName.props"
    $csRel    = "Microsoft.CSharp.targets\ImportBefore\Roslyn.Compilers.Extension.$HiveName.targets"
    $vbRel    = "Microsoft.VisualBasic.targets\ImportBefore\Roslyn.Compilers.Extension.$HiveName.targets"
    $rhExpr   = '$(RoslynHive)'

    $propsContent = @(
        '<?xml version="1.0" encoding="utf-8"?>'
        '<Project xmlns="http://schemas.microsoft.com/developer/msbuild/2003">'
        "  <PropertyGroup Condition=""'$rhExpr' == '$HiveName'"">"
        "    <CSharpCoreTargetsPath>$CompilerDir\Microsoft.CSharp.Core.targets</CSharpCoreTargetsPath>"
        "    <VisualBasicCoreTargetsPath>$CompilerDir\Microsoft.VisualBasic.Core.targets</VisualBasicCoreTargetsPath>"
        '  </PropertyGroup>'
        "  <UsingTask TaskName=""Microsoft.CodeAnalysis.BuildTasks.Csc"" AssemblyFile=""$CompilerDir\Microsoft.Build.Tasks.CodeAnalysis.dll"" Condition=""'$rhExpr' == '$HiveName'"" />"
        "  <UsingTask TaskName=""Microsoft.CodeAnalysis.BuildTasks.Vbc"" AssemblyFile=""$CompilerDir\Microsoft.Build.Tasks.CodeAnalysis.dll"" Condition=""'$rhExpr' == '$HiveName'"" />"
        '</Project>'
    ) -join [char]10

    $targetsContent = @(
        '<?xml version="1.0" encoding="utf-8"?>'
        '<Project xmlns="http://schemas.microsoft.com/developer/msbuild/2003">'
        "  <PropertyGroup Condition=""'$rhExpr' == '$HiveName'"">"
        "    <CscToolPath>$CompilerDir</CscToolPath>"
        '    <CscToolExe>csc.exe</CscToolExe>'
        "    <VbcToolPath>$CompilerDir</VbcToolPath>"
        '    <VbcToolExe>vbc.exe</VbcToolExe>'
        '    <UseSharedCompilation>false</UseSharedCompilation>'
        "    <CSharpCoreTargetsPath>$CompilerDir\Microsoft.CSharp.Core.targets</CSharpCoreTargetsPath>"
        "    <VisualBasicCoreTargetsPath>$CompilerDir\Microsoft.VisualBasic.Core.targets</VisualBasicCoreTargetsPath>"
        '  </PropertyGroup>'
        "  <UsingTask TaskName=""Microsoft.CodeAnalysis.BuildTasks.Csc"" AssemblyFile=""$CompilerDir\Microsoft.Build.Tasks.CodeAnalysis.dll"" Condition=""'$rhExpr' == '$HiveName'"" />"
        "  <UsingTask TaskName=""Microsoft.CodeAnalysis.BuildTasks.Vbc"" AssemblyFile=""$CompilerDir\Microsoft.Build.Tasks.CodeAnalysis.dll"" Condition=""'$rhExpr' == '$HiveName'"" />"
        '</Project>'
    ) -join [char]10

    $written = @()
    foreach ($pair in @(
        @{ Rel = $propsRel; Content = $propsContent },
        @{ Rel = $csRel;    Content = $targetsContent },
        @{ Rel = $vbRel;    Content = $targetsContent }
    )) {
        $full = Join-Path $MsBuildUserRoot $pair.Rel
        $parent = Split-Path -Parent $full
        if (-not (Test-Path -LiteralPath $parent)) { New-Item -ItemType Directory -Path $parent -Force | Out-Null }
        [System.IO.File]::WriteAllText($full, $pair.Content + [char]10, $utf8NoBom)
        $written += $full
    }
    return $written
}

# --- 1) Validate RootSuffix & Prerequisites (Fail-Closed) ---
Test-VbNextSafeRootSuffix -Suffix $RootSuffix
if (-not [Environment]::Is64BitOperatingSystem) {
    throw '[PREREQ_UNSUPPORTED] 64-bit (amd64) Windows is required.'
}

$vs = Resolve-VbNextTargetVsInstance -ReqInstanceId $InstanceId -ReqPath $VsInstallPath -SupportedVersions $supportedVsVersions
if ($supportedVsVersions -notcontains $vs.installationVersion) {
    throw "[UNVERIFIED_HOST_VERSION] Visual Studio version '$($vs.installationVersion)' at '$($vs.installationPath)' is not in the verified host list ($($supportedVsVersions -join ', '))."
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
$verifierPath = Join-Path $PSScriptRoot '..\..\packaging\vs\Test-VbNextVsPackage.ps1'
if (-not (Test-Path -LiteralPath $verifierPath -PathType Leaf)) {
    throw "[VERIFIER_MISSING] Expected package verifier not found: $verifierPath"
}
$prevEap = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
try {
    $verifyOut = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $verifierPath -ZipPath $BundleZipPath 2>&1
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
$hiveLeaf = "$major.0_$($vs.instanceId)$RootSuffix"
$roslynHiveName = "VisualStudio.$hiveLeaf"

if (-not $StateRoot) {
    $StateRoot = Join-Path $env:LOCALAPPDATA "VbNext\installs\$($vs.instanceId)$RootSuffix"
}
$hiveLocal = Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\$hiveLeaf"
$hiveRoam  = Join-Path $env:APPDATA "Microsoft\VisualStudio\$hiveLeaf"
$settingsDirPath = Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\$RootSuffix"
$ordinaryHiveExt = Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\$major.0_$($vs.instanceId)\Extensions"
$vsProgDms = Join-Path $vs.installationPath 'Common7\IDE\Extensions\Dark Matter Software'
$ownerMarkerPath = Join-Path $hiveLocal 'VBNEXT_HIVE_OWNER.json'

$priorHiveExisted = (Test-Path -LiteralPath $hiveLocal)
if ($priorHiveExisted) {
    if (-not (Test-Path -LiteralPath $ownerMarkerPath -PathType Leaf)) {
        Remove-Item -LiteralPath $tmpStage -Recurse -Force -ErrorAction SilentlyContinue
        throw "[HIVE_COLLISION_UNOWNED] Target hive '$hiveLocal' already exists without a VB.Next ownership marker ('$ownerMarkerPath'). Refusing to modify."
    }
    $existingOwner = Get-Content -LiteralPath $ownerMarkerPath -Raw | ConvertFrom-Json
    if ($existingOwner.managedBy -ne 'VB.Next-Installer' -or $existingOwner.rootSuffix -ne $RootSuffix) {
        Remove-Item -LiteralPath $tmpStage -Recurse -Force -ErrorAction SilentlyContinue
        throw "[HIVE_OWNERSHIP_MISMATCH] Ownership marker at '$ownerMarkerPath' does not match RootSuffix '$RootSuffix'. Refusing to modify."
    }
}

$ordinaryBefore = Get-VbNextDirectoryDigest -DirPath $ordinaryHiveExt
$vsProgDmsBefore = (Test-Path -LiteralPath $vsProgDms)

if (-not (Test-Path -LiteralPath $StateRoot)) {
    New-Item -ItemType Directory -Path $StateRoot -Force | Out-Null
}
$stateFilePath = Join-Path $StateRoot 'install-state.json'
$rollbackDir = Join-Path $StateRoot 'rollback'
if (-not (Test-Path -LiteralPath $rollbackDir)) { New-Item -ItemType Directory -Path $rollbackDir -Force | Out-Null }

$completedSteps = New-Object System.Collections.Generic.List[string]
$stateDoc = [ordered]@{
    schemaVersion        = '1.0'
    status               = 'InProgress'
    launchReady          = $false
    startedUtc           = (Get-Date).ToUniversalTime().ToString('o')
    completedUtc         = $null
    rootSuffix           = $RootSuffix
    hiveLeaf             = $hiveLeaf
    roslynHive           = $roslynHiveName
    hiveLocalPath        = $hiveLocal
    hiveRoamPath         = $hiveRoam
    settingsDirPath      = $settingsDirPath
    hostInstanceId       = $vs.instanceId
    hostVersion          = $vs.installationVersion
    hostInstallationPath = $vs.installationPath
    bundleZipPath        = $BundleZipPath
    bundleZipSha256      = (Get-FileHash -LiteralPath $BundleZipPath -Algorithm SHA256).Hash
    productVersion       = [string]$bm.productVersion
    buildIdentity        = [string]$bm.buildIdentity
    internalVsixVersion  = $vsixVer
    inventoryDigest      = $inventoryDigest
    sourceCommit         = [string]$bm.sourceProvenance.commit
    priorState           = $(if ($priorHiveExisted) { 'ExistingOwnedHive' } else { 'PriorAbsence' })
    rollbackSnapshotPath = $null
    completedSteps       = @()
    msbuildImportFiles   = @()
    hostCompatScan       = $null
    failureReason        = $null
}
[System.IO.File]::WriteAllText($stateFilePath, (($stateDoc | ConvertTo-Json -Depth 10) -replace "
", [char]10) + [char]10, $utf8NoBom)

$msBuildUserRoot = Join-Path $env:LOCALAPPDATA 'Microsoft\MSBuild\Current'

try {
    if ($FailureInjectionStage -eq 'BeforeMutation') {
        throw '[SIMULATED_FAILURE] Simulated mid-install failure before hive mutation for recoverability verification.'
    }

    if ($DryRunValidationOnly) {
        $dryMsBuild = Join-Path $StateRoot 'dryrun-msbuild'
        $compDir = Join-Path $hiveLocal "Extensions\Dark Matter Software\VB.Next Compilers\$vsixVer"
        $stateDoc.msbuildImportFiles = @(Write-VbNextMsBuildImportBeforeFiles -HiveName $roslynHiveName -CompilerDir $compDir -MsBuildUserRoot $dryMsBuild)
        $stateDoc.status = 'DryRunValidated'
        $stateDoc.launchReady = $false
        $stateDoc.completedUtc = (Get-Date).ToUniversalTime().ToString('o')
        [System.IO.File]::WriteAllText($stateFilePath, (($stateDoc | ConvertTo-Json -Depth 10) -replace "
", [char]10) + [char]10, $utf8NoBom)
        Write-Output "DRYRUN_VALIDATED: RootSuffix=$RootSuffix | VsixVersion=$vsixVer | InventoryDigest=$inventoryDigest"
        return
    }

    $extRoot = Join-Path $hiveLocal 'Extensions'
    if ($priorHiveExisted -and (Test-Path -LiteralPath $extRoot)) {
        $snapDir = Join-Path $rollbackDir ("snapshot-" + (Get-Date).ToUniversalTime().ToString('yyyyMMddTHHmmssZ'))
        Copy-Item -LiteralPath $extRoot -Destination $snapDir -Recurse -Force
        $stateDoc.rollbackSnapshotPath = $snapDir
    }

    New-Item -ItemType Directory -Path $extRoot -Force | Out-Null
    $ownerDoc = [ordered]@{
        managedBy     = 'VB.Next-Installer'
        createdUtc    = (Get-Date).ToUniversalTime().ToString('o')
        rootSuffix    = $RootSuffix
        hiveLeaf      = $hiveLeaf
        roslynHive    = $roslynHiveName
        stateRoot     = $StateRoot
        vsixVersion   = $vsixVer
        sourceCommit  = [string]$bm.sourceProvenance.commit
    }
    [System.IO.File]::WriteAllText($ownerMarkerPath, (($ownerDoc | ConvertTo-Json -Depth 6) -replace "
", [char]10) + [char]10, $utf8NoBom)
    $completedSteps.Add('HiveOwnerWritten')
    $stateDoc.completedSteps = @($completedSteps)

    # Explicit downgrade-by-version migration: remove legacy Microsoft-publisher Roslyn dev folders if present in this owned hive
    $legacyMsDir = Join-Path $extRoot 'Microsoft'
    if (Test-Path -LiteralPath $legacyMsDir) {
        foreach ($legacyName in @('Roslyn Compilers','Roslyn Dependencies','Roslyn Expression Evaluators','Roslyn Language Services','Roslyn ServiceHub Services')) {
            $lp = Join-Path $legacyMsDir $legacyName
            if (Test-Path -LiteralPath $lp) { Remove-Item -LiteralPath $lp -Recurse -Force }
        }
    }

    $dmsTarget = Join-Path $extRoot 'Dark Matter Software'
    if (Test-Path -LiteralPath $dmsTarget) { Remove-Item -LiteralPath $dmsTarget -Recurse -Force }
    Copy-Item -LiteralPath (Join-Path $tmpStage 'extensions\Dark Matter Software') -Destination $dmsTarget -Recurse -Force
    $completedSteps.Add('ExtensionsCopied')
    $stateDoc.completedSteps = @($completedSteps)

    if ($FailureInjectionStage -eq 'AfterExtensionCopy') {
        throw '[SIMULATED_FAILURE_POST_MUTATION] Controlled failure injected after owned hive mutation (ownership marker and extension payload written, before registration and configuration).'
    }

    # Explicit registration of all 5 extensions via VSRegEdit.exe (never VSIXInstaller.exe)
    $regOrder = @(
        @{ Id = '7b9f8160-9d62-48cd-9674-b487b1e17c1f'; Name = 'VB.Next Dependencies' },
        @{ Id = '7922692f-f018-45e7-8f3f-d3b7c0262841'; Name = 'VB.Next Compilers' },
        @{ Id = '77E1B4B1-51C4-4B24-9CA2-3CFAC4943DFF'; Name = 'VB.Next ServiceHub Services' },
        @{ Id = '0b5e8ddb-f12d-4131-a71d-77acc26a798f'; Name = 'VB.Next Language Services' },
        @{ Id = '21BAC26D-2935-4D0D-A282-AD647E2592B5'; Name = 'VB.Next Expression Evaluators' }
    )
    foreach ($r in $regOrder) {
        $dir = Join-Path $dmsTarget "$($r.Name)\$vsixVer"
        if (-not (Test-Path -LiteralPath $dir -PathType Container)) {
            throw "[INSTALL_MISSING_EXT] Expected installed extension directory missing: $dir"
        }
        $valName = "$($r.Id),$vsixVer"
        $regOut = & $vs.vsRegEdit set $vs.installationPath $RootSuffix HKCU 'ExtensionManager\EnabledExtensions' $valName string $dir 2>&1
        if ($LASTEXITCODE -ne 0) {
            throw "[REGISTRATION_FAILED] VSRegEdit failed for $valName : $($regOut -join ' ')"
        }
    }
    $completedSteps.Add('ExtensionsRegistered')
    $stateDoc.completedSteps = @($completedSteps)

    # Invalidate isolated hive ComponentModelCache & touch extensions.configurationchanged
    $mefCache = Join-Path $hiveLocal 'ComponentModelCache'
    if (Test-Path -LiteralPath $mefCache) { Remove-Item -LiteralPath $mefCache -Recurse -Force }
    [System.IO.File]::WriteAllText((Join-Path $extRoot 'extensions.configurationchanged'), (Get-Date).ToUniversalTime().ToString('o'), $utf8NoBom)
    $completedSteps.Add('MefCacheInvalidated')
    $stateDoc.completedSteps = @($completedSteps)

    # Generate fresh merged configuration via devenv /RootSuffix <RootSuffix> /updateconfiguration
    $updateLog = Join-Path $StateRoot 'updateconfiguration-activitylog.xml'
    $proc = Start-Process -FilePath $vs.devEnv -ArgumentList @('/RootSuffix', $RootSuffix, '/updateconfiguration', '/log', $updateLog) -PassThru
    $exited = $proc.WaitForExit(180000)
    if (-not $exited) {
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
        throw '[UPDATECONFIG_TIMEOUT] devenv /updateconfiguration timed out after 180s.'
    }
    if ($proc.ExitCode -ne 0) {
        throw "[UPDATECONFIG_FAILED] devenv /updateconfiguration exited with code $($proc.ExitCode)."
    }
    $completedSteps.Add('ConfigurationUpdated')
    $stateDoc.completedSteps = @($completedSteps)

    # Validate freshly regenerated merged devenv.exe.config with bundled HostCompatScan.exe
    $mergedCfg = Join-Path $hiveLocal 'devenv.exe.config'
    if (-not (Test-Path -LiteralPath $mergedCfg -PathType Leaf)) {
        throw "[MERGED_CONFIG_MISSING] Visual Studio did not generate merged devenv.exe.config at $mergedCfg"
    }
    $scanExe = Join-Path $tmpStage 'tools\HostCompatScan\HostCompatScan.exe'
    $scanTxt = Join-Path $StateRoot 'hostcompat-scan.txt'
    $scanJson = Join-Path $StateRoot 'hostcompat-scan.json'
    & $scanExe $vs.installationPath $dmsTarget $scanTxt $scanJson $mergedCfg
    if ($LASTEXITCODE -ne 0) {
        throw "[HOSTCOMPATSCAN_FAILED] HostCompatScan.exe failed with exit code $LASTEXITCODE."
    }
    $scanObj = Get-Content -LiteralPath $scanJson -Raw | ConvertFrom-Json
    $stateDoc.hostCompatScan = [ordered]@{
        blocking        = $scanObj.blocking
        boundedRazor    = $scanObj.boundedRazor
        outsideScanRoot = $scanObj.outsideScanRoot
        outOfProcess    = $scanObj.outOfProcess
        advisory        = $scanObj.advisory
        findingCount    = $scanObj.findingCount
        jsonPath        = $scanJson
        textPath        = $scanTxt
    }
    if ([int]$scanObj.blocking -gt 0) {
        throw "[HOSTCOMPATSCAN_BLOCKING] HostCompatScan reported $($scanObj.blocking) blocking finding(s)."
    }
    $completedSteps.Add('HostCompatScanPassed')
    $stateDoc.completedSteps = @($completedSteps)

    # Write hive-scoped MSBuild ImportBefore files for VB.Next compiler routing (reusing IDE-3 CompilerPackage.cs contract)
    $compilerDir = Join-Path $dmsTarget "VB.Next Compilers\$vsixVer"
    $stateDoc.msbuildImportFiles = @(Write-VbNextMsBuildImportBeforeFiles -HiveName $roslynHiveName -CompilerDir $compilerDir -MsBuildUserRoot $msBuildUserRoot)
    $completedSteps.Add('MsBuildImportBeforeWritten')
    $stateDoc.completedSteps = @($completedSteps)

    # Assert protected environments were NOT modified
    $ordinaryAfter = Get-VbNextDirectoryDigest -DirPath $ordinaryHiveExt
    if ($ordinaryAfter.digest -ne $ordinaryBefore.digest) {
        throw "[PROTECTED_HIVE_MODIFIED] Ordinary hive Extensions digest changed ($($ordinaryBefore.digest) -> $($ordinaryAfter.digest))!"
    }
    $vsProgDmsAfter = (Test-Path -LiteralPath $vsProgDms)
    if ($vsProgDmsAfter -ne $vsProgDmsBefore) {
        throw "[VS_PROGRAM_DIR_MODIFIED] Visual Studio program directory Extensions\Dark Matter Software state changed!"
    }
    $completedSteps.Add('ProtectedEnvironmentsVerified')
    $stateDoc.completedSteps = @($completedSteps)

    $stateDoc.status = 'Verified'
    $stateDoc.launchReady = $true
    $stateDoc.completedUtc = (Get-Date).ToUniversalTime().ToString('o')
    [System.IO.File]::WriteAllText($stateFilePath, (($stateDoc | ConvertTo-Json -Depth 10) -replace "
", [char]10) + [char]10, $utf8NoBom)

    Write-Output "INSTALL_VERIFIED: RootSuffix=$RootSuffix | Hive=$hiveLocal | RoslynHive=$roslynHiveName | VsixVersion=$vsixVer | HostCompatBlocking=$($scanObj.blocking) | InventoryDigest=$inventoryDigest"
} catch {
    $stateDoc.status = 'Failed'
    $stateDoc.launchReady = $false
    $stateDoc.completedSteps = @($completedSteps)
    $stateDoc.failureReason = $_.Exception.Message
    $stateDoc.completedUtc = (Get-Date).ToUniversalTime().ToString('o')
    [System.IO.File]::WriteAllText($stateFilePath, (($stateDoc | ConvertTo-Json -Depth 10) -replace "
", [char]10) + [char]10, $utf8NoBom)
    throw
} finally {
    if (Test-Path -LiteralPath $tmpStage) { Remove-Item -LiteralPath $tmpStage -Recurse -Force -ErrorAction SilentlyContinue }
}
