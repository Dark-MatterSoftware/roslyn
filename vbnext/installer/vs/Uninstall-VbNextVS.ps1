<#
.SYNOPSIS
    Self-contained VB.Next Visual Studio uninstall script (IDE-4 Stage 4).
    Removes ONLY resources belonging to the owned VB.Next installation (scoped ImportBefore
    files, per-hive registration/extensions/MEF cache, residual settings folder, pin/state,
    and owned shortcuts), preserves unrelated installations and the ordinary hive, and
    fails safely when ownership cannot be established.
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

# --- 1) Safe RootSuffix & Host Resolution ---
Test-VbNextSafeRootSuffix -Suffix $RootSuffix
if ($RootSuffix -match '^[0-9]') {
    throw "[INVALID_ROOT_SUFFIX] RootSuffix '$RootSuffix' cannot start with a digit."
}

$vs = Resolve-VbNextTargetVsInstance -ReqInstanceId $InstanceId -ReqPath $VsInstallPath -SupportedVersions $script:VbNextSupportedVsVersions
$major = [int]($vs.installationVersion.Split('.')[0])
$paths = Get-VbNextInstallPaths -InstanceId $vs.instanceId -MajorVersion $major -RootSuffix $RootSuffix -StateRoot $StateRoot

# --- 2) Establish Ownership BEFORE Any Deletion (Fail-Closed) ---
$hiveExists = (Test-Path -LiteralPath $paths.hiveLocal -PathType Container)
$stateExists = (Test-Path -LiteralPath $paths.stateFilePath -PathType Leaf)
$stateDoc = $null

if ($hiveExists) {
    $null = Assert-VbNextHiveOwned -HiveLocalPath $paths.hiveLocal -ExpectedRootSuffix $RootSuffix -ExpectedHiveLeaf $paths.hiveLeaf -ExpectedInstanceId $vs.instanceId
}
if ($stateExists) {
    try {
        $stateDoc = Get-Content -LiteralPath $paths.stateFilePath -Raw | ConvertFrom-Json
    } catch {
        throw "[INSTALL_STATE_CORRUPT] Cannot establish state ownership because '$($paths.stateFilePath)' is invalid JSON."
    }
    if ([string]$stateDoc.rootSuffix -ne $RootSuffix -or [string]$stateDoc.hiveLeaf -ne $paths.hiveLeaf) {
        throw "[STATE_OWNERSHIP_MISMATCH] State file '$($paths.stateFilePath)' does not match RootSuffix='$RootSuffix' / HiveLeaf='$($paths.hiveLeaf)'."
    }
}
if (-not $hiveExists -and -not $stateExists) {
    throw "[OWNERSHIP_NOT_ESTABLISHED] Neither an owned hive ('$($paths.hiveLocal)') nor an owned installation state ('$($paths.stateFilePath)') exists for RootSuffix='$RootSuffix'. Refusing to delete."
}

# --- 3) Capture Protected Baselines & Unrelated MSBuild ImportBefore Inventory ---
$protectedBefore = Get-VbNextProtectedSnapshot -OrdinaryHiveExtPath $paths.ordinaryHiveExt -VsInstallPath $vs.installationPath
$ownedImportSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
foreach ($f in $paths.msBuildImportFiles) { [void]$ownedImportSet.Add([System.IO.Path]::GetFullPath($f)) }

$unrelatedImportsBefore = @{}
if (Test-Path -LiteralPath $paths.msBuildUserRoot -PathType Container) {
    Get-ChildItem -LiteralPath $paths.msBuildUserRoot -Recurse -File -ErrorAction SilentlyContinue | Where-Object { $_.FullName -like '*ImportBefore*' } | ForEach-Object {
        $fp = [System.IO.Path]::GetFullPath($_.FullName)
        if (-not $ownedImportSet.Contains($fp)) {
            $unrelatedImportsBefore[$fp] = (Get-FileHash -LiteralPath $fp -Algorithm SHA256).Hash
        }
    }
}

$removed = New-Object System.Collections.Generic.List[string]

# --- 3b) File-Availability & Process Lock Preflight BEFORE Removing Owned Resources ---
$unPreflightTargets = New-Object System.Collections.Generic.List[string]
foreach ($cand in @($paths.dmsTarget, $paths.hiveLocal, $paths.hiveRoam, $paths.settingsDirPath, $paths.stateRoot)) {
    if (Test-Path -LiteralPath $cand) { $unPreflightTargets.Add($cand) }
}
foreach ($mf in $paths.msBuildImportFiles) {
    if (Test-Path -LiteralPath $mf -PathType Leaf) { $unPreflightTargets.Add($mf) }
}
Assert-VbNextTargetResourcesAvailable -Operation 'Uninstall' -TargetPaths @($unPreflightTargets) -RootSuffix $RootSuffix -HiveLeaf $paths.hiveLeaf
# --- 4) Remove ONLY Owned Resources ---
# 4a) Scoped MSBuild ImportBefore files for this RoslynHive only
foreach ($mf in $paths.msBuildImportFiles) {
    if (Test-Path -LiteralPath $mf -PathType Leaf) {
        Remove-Item -LiteralPath $mf -Force
        $removed.Add("ImportBefore:$mf")
    }
}

# 4b) Owned shortcuts recorded in install-state.json (strictly .lnk files)
if ($null -ne $stateDoc -and ($stateDoc.PSObject.Properties.Name -contains 'shortcuts') -and $null -ne $stateDoc.shortcuts) {
    foreach ($sc in @($stateDoc.shortcuts)) {
        $scPath = [string]$sc
        if (-not [string]::IsNullOrWhiteSpace($scPath) -and $scPath.EndsWith('.lnk', [System.StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $scPath -PathType Leaf)) {
            Remove-Item -LiteralPath $scPath -Force
            $removed.Add("Shortcut:$scPath")
        }
    }
}

# 4c) Isolated Local & Roaming Hive directories (removes registration, extensions, isolated MEF cache)
if (Test-Path -LiteralPath $paths.hiveLocal) {
    Remove-Item -LiteralPath $paths.hiveLocal -Recurse -Force
    $removed.Add("HiveLocal:$($paths.hiveLocal)")
}
if (Test-Path -LiteralPath $paths.hiveRoam) {
    Remove-Item -LiteralPath $paths.hiveRoam -Recurse -Force
    $removed.Add("HiveRoam:$($paths.hiveRoam)")
}

# 4d) Residual settings directory under %LOCALAPPDATA%MicrosoftVisualStudio<RootSuffix>
if (Test-Path -LiteralPath $paths.settingsDirPath -PathType Container) {
    Remove-Item -LiteralPath $paths.settingsDirPath -Recurse -Force
    $removed.Add("SettingsDir:$($paths.settingsDirPath)")
}

# 4e) Owned installation state root (pin, install-state, rollback snapshots, persisted tools)
if (Test-Path -LiteralPath $paths.stateRoot) {
    Remove-Item -LiteralPath $paths.stateRoot -Recurse -Force
    $removed.Add("StateRoot:$($paths.stateRoot)")
}

# --- 5) Assert Protected Environments & Unrelated ImportBefore Files Unchanged ---
Assert-VbNextProtectedUnchanged -Before $protectedBefore -OrdinaryHiveExtPath $paths.ordinaryHiveExt -VsInstallPath $vs.installationPath

foreach ($kv in $unrelatedImportsBefore.GetEnumerator()) {
    if (-not (Test-Path -LiteralPath $kv.Key -PathType Leaf)) {
        throw "[UNRELATED_IMPORTBEFORE_DELETED] Unrelated MSBuild ImportBefore file disappeared during uninstall: '$($kv.Key)'!"
    }
    $afterHash = (Get-FileHash -LiteralPath $kv.Key -Algorithm SHA256).Hash
    if ($afterHash -ne $kv.Value) {
        throw "[UNRELATED_IMPORTBEFORE_MODIFIED] Unrelated MSBuild ImportBefore file hash changed: '$($kv.Key)'!"
    }
}

Write-Output "UNINSTALL_COMPLETED: RootSuffix=$RootSuffix | RemovedCount=$($removed.Count) | UnrelatedImportsPreserved=$($unrelatedImportsBefore.Count)"
