<#
.SYNOPSIS
    Self-contained VB.Next Visual Studio public launcher (IDE-4 Stage 4).
    Fail-closed launcher that enforces Verified installation status and launchReady=true,
    validates hive ownership, host identity, host version, installed package integrity,
    and hive-scoped compiler routing, and preserves the ordinary hive and existing environments.
#>
[CmdletBinding()]
param(
    [string]$RootSuffix = 'VbNext',

    [string]$InstanceId = '',

    [string]$VsInstallPath = '',

    [string]$StateRoot = '',

    [string]$Project = '',

    [switch]$NoProject,

    [switch]$DryRun,

    [switch]$PassThru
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
if (-not (Test-Path -LiteralPath $vs.devEnv -PathType Leaf)) {
    throw "[PREREQ_MISSING] devenv.exe not found at '$($vs.devEnv)'."
}

$major = [int]($vs.installationVersion.Split('.')[0])
$paths = Get-VbNextInstallPaths -InstanceId $vs.instanceId -MajorVersion $major -RootSuffix $RootSuffix -StateRoot $StateRoot

$isBuiltInVerifiedHost = ($script:VbNextSupportedVsVersions -contains $vs.installationVersion)
$liveApprovalRecord = $null
if (-not $isBuiltInVerifiedHost) {
    if (-not (Test-Path -LiteralPath $paths.hostApprovalPath -PathType Leaf)) {
        throw "[UNVERIFIED_HOST_VERSION] Visual Studio version '$($vs.installationVersion)' at '$($vs.installationPath)' is not in the verified host list ($($script:VbNextSupportedVsVersions -join ', '))."
    }
    $liveApprovalRecord = Test-VbNextHostApprovalRecord -ApprovalPath $paths.hostApprovalPath -ExpectedInstanceId $vs.instanceId -ExpectedHostVersion $vs.installationVersion -ExpectedInstallPath $vs.installationPath
}
$protectedBefore = Get-VbNextProtectedSnapshot -OrdinaryHiveExtPath $paths.ordinaryHiveExt -VsInstallPath $vs.installationPath

# --- 2) Validate Ownership ---
$owner = Assert-VbNextHiveOwned -HiveLocalPath $paths.hiveLocal -ExpectedRootSuffix $RootSuffix -ExpectedHiveLeaf $paths.hiveLeaf -ExpectedInstanceId $vs.instanceId

# --- 3) Enforce Verified Installation Status AND launchReady=true ---
if (Test-Path -LiteralPath $paths.rebindPendingPath -PathType Leaf) {
    throw "[HOSTCOMPATSCAN_REBIND_INTERRUPTED] A previous merged configuration rebind was interrupted (pending marker '$($paths.rebindPendingPath)'). Run Refresh-VbNextVS.ps1 before launching."
}
if (-not (Test-Path -LiteralPath $paths.stateFilePath -PathType Leaf)) {
    throw "[INSTALL_STATE_MISSING] Installation state file missing: '$($paths.stateFilePath)'."
}
try {
    $state = Get-Content -LiteralPath $paths.stateFilePath -Raw | ConvertFrom-Json
} catch {
    throw "[INSTALL_STATE_CORRUPT] Installation state file '$($paths.stateFilePath)' is invalid JSON: $($_.Exception.Message)"
}

if ([string]$state.status -ne 'Verified') {
    throw "[LAUNCH_BLOCKED_NOT_VERIFIED] Installation status is '$($state.status)' (expected 'Verified'). Refusing to launch."
}
if ($state.launchReady -ne $true) {
    throw "[LAUNCH_BLOCKED_NOT_READY] Installation launchReady is '$($state.launchReady)' (expected true). Refusing to launch."
}

if (-not (Test-Path -LiteralPath $paths.pinFilePath -PathType Leaf)) {
    throw "[HOST_PIN_MISSING] Host pin file missing: '$($paths.pinFilePath)'."
}
try {
    $pin = Get-Content -LiteralPath $paths.pinFilePath -Raw | ConvertFrom-Json
} catch {
    throw "[HOST_PIN_CORRUPT] Host pin file '$($paths.pinFilePath)' is invalid JSON: $($_.Exception.Message)"
}
if ([string]$pin.status -ne 'Verified' -or $pin.launchReady -ne $true) {
    throw "[LAUNCH_BLOCKED_PIN_NOT_READY] Host pin status='$($pin.status)', launchReady='$($pin.launchReady)' (expected Verified/true). Refusing to launch."
}

# --- 4) Validate Host Identity, Host Version & Path Agreement ---
if ([string]$state.hostInstanceId -ine $vs.instanceId -or [string]$pin.hostInstanceId -ine $vs.instanceId) {
    throw "[HOST_IDENTITY_MISMATCH] Recorded hostInstanceId (state='$($state.hostInstanceId)', pin='$($pin.hostInstanceId)') does not match live host '$($vs.instanceId)'."
}
if ([string]$state.hostVersion -ne $vs.installationVersion -or [string]$pin.hostVersion -ne $vs.installationVersion) {
    throw "[HOST_VERSION_DRIFT] Recorded hostVersion (state='$($state.hostVersion)', pin='$($pin.hostVersion)') does not match live Visual Studio version '$($vs.installationVersion)'. Run RefreshForVsUpdate or repair/reinstall before launching."
}
$stateNeedsApproval = (-not $isBuiltInVerifiedHost) -or ($state.PSObject.Properties.Name -contains 'hostCompatibilityDecision' -and $null -ne $state.hostCompatibilityDecision -and [string]$state.hostCompatibilityDecision.source -eq 'ExplicitApprovalRecord')
if ($stateNeedsApproval) {
    if ($null -eq $liveApprovalRecord) {
        if (-not (Test-Path -LiteralPath $paths.hostApprovalPath -PathType Leaf)) {
            throw "[HOST_APPROVAL_MISSING] Expected persisted host compatibility approval record missing at '$($paths.hostApprovalPath)'."
        }
        $liveApprovalRecord = Test-VbNextHostApprovalRecord -ApprovalPath $paths.hostApprovalPath -ExpectedInstanceId $vs.instanceId -ExpectedHostVersion $vs.installationVersion -ExpectedInstallPath $vs.installationPath
    }
    $recDecision = if ($state.PSObject.Properties.Name -contains 'hostCompatibilityDecision') { $state.hostCompatibilityDecision } else { $null }
    $pinDecisionSha = if ($pin.PSObject.Properties.Name -contains 'hostCompatibilityDecisionSha256') { [string]$pin.hostCompatibilityDecisionSha256 } else { '' }
    if ($null -eq $recDecision -or [string]$recDecision.approvalFileSha256 -ine [string]$liveApprovalRecord.approvalFileSha256 -or $pinDecisionSha -ine [string]$liveApprovalRecord.approvalFileSha256) {
        throw "[HOST_APPROVAL_TAMPERED] Persisted host compatibility approval record SHA-256 '$($liveApprovalRecord.approvalFileSha256)' does not match recorded state/pin approval digest."
    }
}
$normLivePath = [System.IO.Path]::GetFullPath($vs.installationPath).TrimEnd('\')
$normStatePath = [System.IO.Path]::GetFullPath([string]$state.hostInstallationPath).TrimEnd('\')
if ($normLivePath -ine $normStatePath) {
    throw "[HOST_PATH_MISMATCH] Recorded hostInstallationPath '$normStatePath' does not match live path '$normLivePath'."
}
if ([string]$state.rootSuffix -ne $RootSuffix -or [string]$state.hiveLeaf -ne $paths.hiveLeaf -or [string]$state.roslynHive -ne $paths.roslynHive) {
    throw "[HIVE_STATE_MISMATCH] State hive identity does not match target RootSuffix='$RootSuffix' / HiveLeaf='$($paths.hiveLeaf)'."
}

# --- 5) Validate Package / Installed Payload Integrity & Compatibility ---
$vsixVer = [string]$state.internalVsixVersion
if ([string]::IsNullOrWhiteSpace($vsixVer)) {
    throw '[INSTALL_STATE_INCOMPLETE] Missing internalVsixVersion in install-state.json.'
}
foreach ($ext in $script:VbNextExtensionRegistrations) {
    $extDir = Join-Path $paths.dmsTarget "$($ext.Name)\$vsixVer"
    $manifestPath = Join-Path $extDir 'extension.vsixmanifest'
    if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
        throw "[PACKAGE_CORRUPTED] Required extension manifest missing: '$manifestPath'."
    }
}
$expectedDigest = [string]$state.installedExtensionsDigest
if ([string]::IsNullOrWhiteSpace($expectedDigest) -or [string]$pin.installedExtensionsDigest -ne $expectedDigest) {
    throw "[INSTALL_STATE_INCOMPLETE] Missing or mismatched installedExtensionsDigest between install-state.json and host-pin.json."
}
$liveDigest = Get-VbNextDirectoryDigest -DirPath $paths.dmsTarget
if (-not $liveDigest.exists -or $liveDigest.digest -ne $expectedDigest) {
    throw "[PAYLOAD_CORRUPTED] Installed extensions digest mismatch: expected '$expectedDigest', actual '$($liveDigest.digest)'."
}
if (-not (Test-Path -LiteralPath $paths.mergedConfig -PathType Leaf)) {
    throw "[MERGED_CONFIG_MISSING] Merged devenv.exe.config missing at '$($paths.mergedConfig)'."
}
if ($null -eq $state.hostCompatScan -or [int]$state.hostCompatScan.blocking -ne 0) {
    throw "[HOSTCOMPATSCAN_NOT_CLEAN] Recorded HostCompatScan is missing or has blocking findings."
}
$compat = $state.hostCompatScan
$liveMergedConfigSha256 = (Get-FileHash -LiteralPath $paths.mergedConfig -Algorithm SHA256).Hash
if ($pin.PSObject.Properties.Name -contains 'mergedConfigSha256' -and -not [string]::IsNullOrWhiteSpace([string]$pin.mergedConfigSha256)) {
    if ([string]$pin.mergedConfigSha256 -ine [string]$compat.mergedConfigSha256) {
        throw "[HOSTCOMPATSCAN_STATE_INCONSISTENT] Recorded mergedConfigSha256 in host-pin.json ('$($pin.mergedConfigSha256)') does not match install-state.json ('$($compat.mergedConfigSha256)'). Run Refresh-VbNextVS.ps1 before launching."
    }
}
$compatHostPath = if ($compat.PSObject.Properties.Name -contains 'hostInstallationPath' -and -not [string]::IsNullOrWhiteSpace([string]$compat.hostInstallationPath)) { [System.IO.Path]::GetFullPath([string]$compat.hostInstallationPath).TrimEnd('\') } else { '' }
if ([string]$compat.hostInstanceId -ine $vs.instanceId -or
    [string]$compat.hostVersion -ne $vs.installationVersion -or
    $compatHostPath -ine $normLivePath -or
    [string]$compat.internalVsixVersion -ne $vsixVer -or
    [string]$compat.installedExtensionsDigest -ne $liveDigest.digest) {
    throw "[HOSTCOMPATSCAN_BINDING_MISMATCH] Recorded HostCompatScan is not bound to current host identity ($($vs.instanceId)), version ($($vs.installationVersion)), VSIX version ($vsixVer), installed inventory ($($liveDigest.digest)), and merged config ($liveMergedConfigSha256)."
}
$rebindResult = $null
if ([string]$compat.mergedConfigSha256 -ine $liveMergedConfigSha256) {
    $rebindResult = Invoke-VbNextValidatedMergedConfigRebind -Paths $paths -VsInstance $vs -State $state -Pin $pin -VsixVersion $vsixVer -InstalledExtensionsDigest $liveDigest.digest -LiveMergedConfigSha256 $liveMergedConfigSha256 -DryRun:$DryRun
}

# --- 6) Validate Compiler Routing ---
$compilerDir = Join-Path $paths.dmsTarget "VB.Next Compilers\$vsixVer"
Assert-VbNextMsBuildRoutingValid -HiveName $paths.roslynHive -ExpectedCompilerDir $compilerDir -MsBuildUserRoot $paths.msBuildUserRoot

# --- 7) Validate Optional Project Target ---
$launchArgs = @('/RootSuffix', $RootSuffix)
if (-not $NoProject -and -not [string]::IsNullOrWhiteSpace($Project)) {
    if ($Project.IndexOfAny([char[]]'"*?<>|') -ge 0 -or $Project -match '[\x00-\x1f]') {
        throw "[INVALID_PROJECT_PATH] Project path '$Project' contains invalid characters."
    }
    $fullProj = [System.IO.Path]::GetFullPath($Project)
    $ext = [System.IO.Path]::GetExtension($fullProj).ToLowerInvariant()
    if (@('.vbproj', '.csproj', '.sln', '.slnx') -notcontains $ext) {
        throw "[INVALID_PROJECT_PATH] '$fullProj' is not a .vbproj, .csproj, .sln, or .slnx file."
    }
    if (-not (Test-Path -LiteralPath $fullProj -PathType Leaf)) {
        throw "[PROJECT_NOT_FOUND] Project or solution file not found: '$fullProj'."
    }
    $launchArgs += $fullProj
}

# --- 8) Assert Protected Environments Unchanged ---
Assert-VbNextProtectedUnchanged -Before $protectedBefore -OrdinaryHiveExtPath $paths.ordinaryHiveExt -VsInstallPath $vs.installationPath

if ($DryRun) {
    $cfgMode = if ($null -ne $rebindResult -and $rebindResult.dryRunValidated) { 'ValidatedTransitionDryRun' } else { 'ExactHashFastPath' }
    Write-Output "LAUNCH_DRYRUN_APPROVED: RootSuffix=$RootSuffix | InstanceId=$($vs.instanceId) | HostVersion=$($vs.installationVersion) | VsixVersion=$vsixVer | RoslynHive=$($paths.roslynHive) | ConfigBinding=$cfgMode | DevEnv=$($vs.devEnv) | Args=$($launchArgs -join ' ')"
    return
}

# --- 9) Launch Isolated Visual Studio Hive with Scoped RoslynHive ---
$prevRoslynHive = $env:RoslynHive
try {
    $env:RoslynHive = $paths.roslynHive
    $proc = Start-Process -FilePath $vs.devEnv -ArgumentList $launchArgs -PassThru
    $cfgMode = if ($null -ne $rebindResult -and $rebindResult.rebound) { 'ValidatedRebind' } else { 'ExactHashFastPath' }
    Write-Output "LAUNCH_STARTED: PID=$($proc.Id) | RootSuffix=$RootSuffix | RoslynHive=$($paths.roslynHive) | VsixVersion=$vsixVer | ConfigBinding=$cfgMode"
    if ($PassThru) { return $proc }
} finally {
    if ($null -eq $prevRoslynHive) {
        Remove-Item Env:RoslynHive -ErrorAction SilentlyContinue
    } else {
        $env:RoslynHive = $prevRoslynHive
    }
}
