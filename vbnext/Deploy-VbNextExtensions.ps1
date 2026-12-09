<#
    Builds the four Vb.Next Visual Studio extensions and deploys them into the experimental hive of one exactly
    identified Visual Studio instance, under a host profile (VbNext.VisualStudio.ps1):

      Stable    channel VisualStudio.18.Release, root suffix VbNextStable (the primary development host);
      Insiders  channel VisualStudio.18.Preview, root suffix RoslynDev (forward compatibility). Deployment to an
                Insiders version the profile marks known incompatible (18.14, FC-18.14) is refused.

    The instance is never chosen here. -InstanceId, -InstallationPath, -ProductId, and -InstallationVersion are
    required and must all match one installed instance exactly, with the profile's channel. There is no fallback to
    another instance, no newest-version selection, and no fallback from Stable to Insiders. The root suffix is the
    profile's suffix; any other suffix, an empty suffix (the normal hive), and a normal hive path are refused.

    eng\build.ps1 deploys with the MSBuild it finds: an injected _BuildToolPath, an MSBuild already chosen in the
    session, a Developer Command Prompt's MSBuild, or "vswhere -latest -prerelease" (eng\common\tools.ps1). None of
    these checks the channel. This script does not change that upstream code or any repo build file. Instead it:

      1. resolves the exact instance and refuses any other;
      2. verifies before any build that the MSBuild it will use is inside that installation;
      3. pins the deployment target: /p:DeployTargetInstanceId=<instance id> is the property the VSSDK deploy
         targets (Microsoft.VSSDK.BuildTools, GetVsixDeploymentPath) use to choose the instance, and
         -rootSuffix passes /p:VSSDKTargetPlatformRegRootSuffix as a global property;
      4. injects a guard target through /p:CustomAfterMicrosoftCommonTargets (a global property, which project
         files cannot override; the repo and the Arcade SDK do not use it). The guard runs after the VSSDK has
         resolved the deployment path and before DeployVsixExtensionFiles uninstalls, unzips, or enables anything.
         It fails the build unless the MSBuild running, the deployment instance, its installation directory, the
         root suffix, and the resolved deployment folder all belong to the selected experimental hive. It also
         blocks the raw-copy target CopyVsixExtensionFiles. The guard file is written to %TEMP% only for a real
         deploy and removed afterwards;
      5. runs each build in a new PowerShell process whose environment names only the selected instance, so no
         MSBuild choice cached by an earlier build is reused;
      6. after each build, requires one guard confirmation per deployed project, and stops if any non-target
         Visual Studio hive changed. The comparison hashes Extensions\Microsoft and records the size of the
         rest of Extensions. It does not hash caches or the rest of the hive, and it never deletes or cleans a hive;
      7. re-reads the host identity after the builds and stops if it changed;
      8. records a machine-local host pin (status Unverified) with the host identity, the deployment identity,
         the source commit, and the recovery record. A deployment never records any other verification state.

    Existing state. A target hive that exists without a pin is refused. -ExpectNewHive also refuses an existing
    local or roaming target hive; the recovery record of such a deployment is the hive's prior absence. An existing
    pin is refused unless -SupersedePin is given, which keeps a copy of the old pin beside it.

    -InitialSnapshotDirectory copies the deployed Extensions\Microsoft into a new folder and verifies it against
    the deployment inventory. It is a verified initial deployment snapshot, not a pre-deployment rollback copy.

    If any of these checks cannot be made, the script stops (fails closed). Nothing is removed, restored, or
    repaired automatically.

    -DryRun runs every check, then prints the selected instance, the guard, the environment, and the build
    commands. It builds, deploys, launches, and writes nothing, and changes no environment variable. A refusal
    is a refusal in a dry run too.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('Stable', 'Insiders')]
    [string]$HostProfile,
    [Parameter(Mandatory = $true)]
    [string]$InstanceId,
    [Parameter(Mandatory = $true)]
    [string]$InstallationPath,
    [Parameter(Mandatory = $true)]
    [string]$ProductId,
    [Parameter(Mandatory = $true)]
    [string]$InstallationVersion,
    [string]$RootSuffix,
    [string]$SdkDir = (Join-Path $env:LOCALAPPDATA 'dotnet-vbnext'),
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string[]]$Project = @(
        'src\Compilers\Extension\Roslyn.Compilers.Extension.csproj',
        'src\VisualStudio\Setup.ServiceHub\x64\Roslyn.VisualStudio.ServiceHub.Setup.x64.csproj',
        'src\VisualStudio\Setup\Roslyn.VisualStudio.Setup.csproj',
        'src\ExpressionEvaluator\Package\ExpressionEvaluatorPackage.csproj'),
    [switch]$ExpectNewHive,
    [switch]$SupersedePin,
    [string]$InitialSnapshotDirectory,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'VbNext.VisualStudio.ps1')

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$buildScript = Join-Path $repo 'eng\build.ps1'

if (-not (Test-Path (Join-Path $SdkDir 'dotnet.exe'))) {
    throw "The Vb.Next .NET SDK was not found in '$SdkDir'."
}
$hostProfileObject = Get-VbNextHostProfile $HostProfile
$RootSuffix = Resolve-VbNextProfileRootSuffix $HostProfile $RootSuffix

# Projects that deploy an extension in each build, keyed by the -solution root. Derived on 2026-11-10 from the
# project graph: every ProjectReference reachable from each root was evaluated with the Insiders MSBuild (no
# targets run), keeping projects whose DeployExtension and CreateVsixContainer are both 'true'.
# Roslyn.VisualStudio.Setup references Setup.Dependencies and ServiceHub.Setup.x64, and ExpressionEvaluatorPackage
# references Roslyn.VisualStudio.Setup. If project references change, derive this again; a mismatch stops the deploy.
$deployingProjects = @{
    'src\Compilers\Extension\Roslyn.Compilers.Extension.csproj' = @(
        'src\Compilers\Extension\Roslyn.Compilers.Extension.csproj')
    'src\VisualStudio\Setup.ServiceHub\x64\Roslyn.VisualStudio.ServiceHub.Setup.x64.csproj' = @(
        'src\VisualStudio\Setup.ServiceHub\x64\Roslyn.VisualStudio.ServiceHub.Setup.x64.csproj')
    'src\VisualStudio\Setup\Roslyn.VisualStudio.Setup.csproj' = @(
        'src\VisualStudio\Setup\Roslyn.VisualStudio.Setup.csproj',
        'src\VisualStudio\Setup.Dependencies\Roslyn.VisualStudio.Setup.Dependencies.csproj',
        'src\VisualStudio\Setup.ServiceHub\x64\Roslyn.VisualStudio.ServiceHub.Setup.x64.csproj')
    'src\ExpressionEvaluator\Package\ExpressionEvaluatorPackage.csproj' = @(
        'src\ExpressionEvaluator\Package\ExpressionEvaluatorPackage.csproj',
        'src\VisualStudio\Setup\Roslyn.VisualStudio.Setup.csproj',
        'src\VisualStudio\Setup.Dependencies\Roslyn.VisualStudio.Setup.Dependencies.csproj',
        'src\VisualStudio\Setup.ServiceHub\x64\Roslyn.VisualStudio.ServiceHub.Setup.x64.csproj')
}
foreach ($p in $Project) {
    if (-not $deployingProjects.ContainsKey($p)) {
        throw "'$p' has no verified list of deploying projects. Derive one before deploying it. Stopped."
    }
    foreach ($e in $deployingProjects[$p]) {
        if (-not (Test-Path -LiteralPath (Join-Path $repo $e))) { throw "Expected deploying project '$e' was not found. Stopped." }
    }
}

# Checks one build's guard confirmations: every expected project exactly once, and no other project.
function Assert-VbNextGuardConfirmations([object[]]$Lines, [string[]]$Expected, [string]$Label) {
    $pattern = [regex]::Escape($marker) + ' project=(?<name>\S+) file=(?<file>.+?) -> (?<path>.+)$'
    $seen = @{}
    foreach ($line in $Lines) {
        $text = "$line"
        if ($text -notmatch [regex]::Escape($marker)) { continue }
        if ($text -notmatch $pattern) { throw "Unreadable deploy guard confirmation in the build of ${Label}: '$text'. Stopped." }
        $file = [System.IO.Path]::GetFullPath($Matches['file'].Trim())
        if ($seen.ContainsKey($file)) { throw "The deploy guard confirmed '$file' more than once in the build of $Label. Stopped." }
        $seen[$file] = $Matches['path'].Trim()
    }
    $unexpected = @($seen.Keys | Where-Object { $Expected -notcontains $_ })
    if ($unexpected.Count) { throw "Unexpected project(s) deployed in the build of ${Label}: $($unexpected -join ', '). Stopped." }
    $missing = @($Expected | Where-Object { -not $seen.ContainsKey($_) })
    if ($missing.Count) { throw "No deploy guard confirmation for $($missing -join ', ') in the build of $Label, so its deployment target cannot be verified. Stopped." }
    foreach ($file in $Expected) { Write-Host "Verified: $file -> $($seen[$file])" }
}


# 1. The exact instance. Any mismatch throws; nothing else is selected.
$vs = Resolve-VbNextHostInstance -HostProfile $HostProfile -InstanceId $InstanceId -InstallationPath $InstallationPath -ProductId $ProductId -InstallationVersion $InstallationVersion
if ($hostProfileObject.KnownIncompatibleVersionPattern -and $vs.InstallationVersion -match $hostProfileObject.KnownIncompatibleVersionPattern) {
    throw "Visual Studio $($vs.InstallationVersion) is known incompatible with this deployment: $($hostProfileObject.KnownIncompatibleReason) Deployment refused."
}

# 2. The MSBuild that will run the builds must be inside that installation.
$installDir = "$($vs.InstallationPath)\"
if (-not (Test-Path $vs.MSBuild)) {
    throw "MSBuild.exe was not found under '$($vs.InstallationPath)'. Stopped."
}
$msbuildFull = [System.IO.Path]::GetFullPath($vs.MSBuild)
if (-not $msbuildFull.StartsWith($installDir, [StringComparison]::OrdinalIgnoreCase)) {
    throw "The selected MSBuild '$msbuildFull' is not inside the installation '$installDir'. Stopped."
}

$targetHive = Get-VbNextHivePath $vs $RootSuffix
Assert-VbNextExperimentalHiveTarget $vs $RootSuffix $targetHive
$targetExtensions = Join-Path $targetHive 'Extensions'
$roamingHive = Join-Path $env:APPDATA "Microsoft\VisualStudio\$(Split-Path $targetHive -Leaf)"
$marker = 'VBNEXT-DEPLOY-GUARD-OK'
$pinPath = Get-VbNextPinPath $vs.InstanceId $RootSuffix
$hiveExisted = Test-Path -LiteralPath $targetHive
$roamingExisted = Test-Path -LiteralPath $roamingHive
$pinExisted = Test-Path -LiteralPath $pinPath

# Existing state of the target. Each case fails closed.
if ($ExpectNewHive -and ($hiveExisted -or $roamingExisted)) {
    throw "-ExpectNewHive: the target hive already exists (local '$targetHive' exists: $hiveExisted; roaming '$roamingHive' exists: $roamingExisted). Stopped; nothing was changed."
}
if ($hiveExisted -and -not $pinExisted) {
    throw "The target hive '$targetHive' exists but has no host pin at '$pinPath'. An unregistered hive is not overwritten. Stopped."
}
if ($pinExisted -and -not $SupersedePin) {
    throw "A host pin already exists at '$pinPath'. Pass -SupersedePin to replace it after a new deployment (the old pin is kept beside it). Stopped."
}
if ($pinExisted) { [void](Read-VbNextPin $pinPath) }

if ($InitialSnapshotDirectory) {
    $InitialSnapshotDirectory = ConvertTo-VbNextNormalizedPath $InitialSnapshotDirectory
    if (Test-Path -LiteralPath $InitialSnapshotDirectory) { throw "The initial snapshot folder '$InitialSnapshotDirectory' already exists. Stopped." }
    if (-not (Test-Path -LiteralPath (Split-Path $InitialSnapshotDirectory -Parent) -PathType Container)) { throw "The parent of the initial snapshot folder '$InitialSnapshotDirectory' does not exist. Stopped." }
    if ($InitialSnapshotDirectory.StartsWith((Join-Path $env:LOCALAPPDATA 'Microsoft\VisualStudio'), [StringComparison]::OrdinalIgnoreCase)) { throw 'The initial snapshot folder must not be inside a Visual Studio hive folder. Stopped.' }
}

# Source identity. A real deploy requires a clean tree so the recorded commit describes the build input.
$sourceCommit = (& git -C $repo --no-optional-locks rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $sourceCommit -cnotmatch '^[0-9a-f]{40}$') { throw 'The source commit could not be read. Stopped.' }
$porcelain = @(& git -C $repo --no-optional-locks status --porcelain)
if ($LASTEXITCODE -ne 0) { throw 'git status failed. Stopped.' }
$treeClean = ($porcelain.Count -eq 0)

# Host identity before the build. Missing identity files fail closed.
$hostBefore = Get-VbNextHostIdentity $vs

# 4. The guard target. Values are fixed here, not read from the build, so a build cannot redirect them.
function Get-GuardXml {
    $esc = { param($s) [System.Security.SecurityElement]::Escape($s) }
    $installLower = $installDir.ToLowerInvariant()
    # The VSSDK resolves DeployTargetInstallationDirectory to the devenv folder, <installation root>\Common7\IDE\; the guard requires exactly that directory.
    $ideLower = [System.IO.Path]::GetFullPath((Join-Path $installDir 'Common7\IDE\')).ToLowerInvariant()
    $extensionsLower = "$targetExtensions\".ToLowerInvariant()
    return @"
<Project>
  <!-- Generated by vbnext\Deploy-VbNextExtensions.ps1 for one deploy run. Every check fails closed. -->
  <Target Name="VbNextVerifyDeploymentTarget"
          BeforeTargets="DeployVsixExtensionFiles"
          Condition="'`$(DeployExtension)'=='true' and '`$(CreateVsixContainer)'=='true'">
    <PropertyGroup>
      <_VbNextMSBuildBin>`$([System.IO.Path]::GetFullPath('`$(MSBuildBinPath)\').ToLowerInvariant())</_VbNextMSBuildBin>
      <_VbNextInstallDir>`$(DeployTargetInstallationDirectory)</_VbNextInstallDir>
      <_VbNextInstallDir Condition="'`$(_VbNextInstallDir)' != ''">`$([MSBuild]::EnsureTrailingSlash(`$([System.IO.Path]::GetFullPath('`$(_VbNextInstallDir)'))))</_VbNextInstallDir>
      <_VbNextInstallDir>`$(_VbNextInstallDir.ToLowerInvariant())</_VbNextInstallDir>
      <_VbNextDeployPath>`$(VsixDeploymentPath)</_VbNextDeployPath>
      <_VbNextDeployPath Condition="'`$(_VbNextDeployPath)' != ''">`$([System.IO.Path]::GetFullPath('`$(_VbNextDeployPath)').ToLowerInvariant())</_VbNextDeployPath>
      <!-- Both prefixes end in a backslash, so a sibling folder such as ...\Community2 or ...\Extensions2 does not match. -->
      <_VbNextMSBuildOk>`$(_VbNextMSBuildBin.StartsWith('$(& $esc $installLower)'))</_VbNextMSBuildOk>
      <_VbNextDeployPathOk>false</_VbNextDeployPathOk>
      <_VbNextDeployPathOk Condition="'`$(_VbNextDeployPath)' != '' and `$(_VbNextDeployPath.Length) &gt; $($extensionsLower.Length)">`$(_VbNextDeployPath.StartsWith('$(& $esc $extensionsLower)'))</_VbNextDeployPathOk>
    </PropertyGroup>
    <Error Condition="'`$(_VbNextMSBuildOk)' != 'true'"
           Text="Vb.Next deploy guard: MSBuild '`$(_VbNextMSBuildBin)' is not the MSBuild of the selected instance. Nothing was deployed." />
    <Error Condition="'`$(DeployTargetInstanceId)' != '$(& $esc $vs.InstanceId)'"
           Text="Vb.Next deploy guard: DeployTargetInstanceId is '`$(DeployTargetInstanceId)', expected '$(& $esc $vs.InstanceId)'. Nothing was deployed." />
    <Error Condition="'`$(_VbNextInstallDir)' == '' or '`$(_VbNextDeployPath)' == ''"
           Text="Vb.Next deploy guard: the deployment target was not resolved (instance directory '`$(_VbNextInstallDir)', deployment folder '`$(_VbNextDeployPath)'). Nothing was deployed." />
    <Error Condition="'`$(_VbNextInstallDir)' != '$(& $esc $ideLower)'"
           Text="Vb.Next deploy guard: the deployment instance directory is '`$(_VbNextInstallDir)', expected '$(& $esc $ideLower)'. Nothing was deployed." />
    <Error Condition="'`$(VSSDKTargetPlatformRegRootSuffix)' != '$(& $esc $RootSuffix)'"
           Text="Vb.Next deploy guard: the root suffix is '`$(VSSDKTargetPlatformRegRootSuffix)', expected '$(& $esc $RootSuffix)'. Nothing was deployed." />
    <Error Condition="'`$(_VbNextDeployPathOk)' != 'true'"
           Text="Vb.Next deploy guard: the deployment folder is '`$(_VbNextDeployPath)', which is not under '$(& $esc $extensionsLower)'. Nothing was deployed." />
    <Message Importance="high" Text="$marker project=`$(MSBuildProjectName) file=`$(MSBuildProjectFullPath) -> `$(_VbNextDeployPath)" />
  </Target>

  <Target Name="VbNextBlockRawCopy"
          BeforeTargets="CopyVsixExtensionFiles"
          Condition="'`$(CopyVsixExtensionFiles)'=='true'">
    <Error Text="Vb.Next deploy guard: CopyVsixExtensionFiles bypasses the deployment target check and is not allowed. Nothing was copied." />
  </Target>
</Project>
"@
}

$major = $vs.MajorVersion
$vssdkDir = Join-Path $installDir 'VSSDK\'
$environment = [ordered]@{
    '_BuildToolPath'         = $msbuildFull
    '_BuildToolCommand'      = ''
    'VSINSTALLDIR'           = $installDir
    'VisualStudioVersion'    = "$major.0"
    "VS$($major)0COMNTOOLS"  = Join-Path $installDir 'Common7\Tools\'
    'DevEnvDir'              = Join-Path $installDir 'Common7\IDE\'
    'DOTNET_INSTALL_DIR'     = $SdkDir
    'PATH'                   = "$(Split-Path $msbuildFull);$env:PATH"
}
if (Test-Path $vssdkDir) {
    $environment["VSSDK$($major)0Install"] = $vssdkDir
    $environment['VSSDKInstall'] = $vssdkDir
}

function Get-ProtectedHives {
    Get-VbNextProtectedHives $vs $RootSuffix
}

function Get-HiveStamp([string]$Hive) {
    Get-VbNextHiveStamp $Hive
}

$guardPath = Join-Path ([System.IO.Path]::GetTempPath()) "VbNext.DeployGuard.$PID.targets"
$hostExe = (Get-Process -Id $PID).Path
$commands = New-Object System.Collections.Generic.List[object]
foreach ($p in $Project) {
    $commands.Add([pscustomobject]@{
        Project   = $p
        Expected  = @($deployingProjects[$p] | ForEach-Object { [System.IO.Path]::GetFullPath((Join-Path $repo $_)) })
        Arguments = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $buildScript,
                      '-restore', '-build', '-configuration', $Configuration, '-deployExtensions', '-rootSuffix', $RootSuffix,
                      '-skipDocumentation', '-solution', $p, '/p:SkipRuntimesInstall=true',
                      "/p:DeployTargetInstanceId=$($vs.InstanceId)",
                      "/p:CustomAfterMicrosoftCommonTargets=$guardPath")
    })
}

Write-Host "Host profile:  $HostProfile"
Write-Host "Visual Studio: $(Format-VbNextInstance ([pscustomobject]@{ instanceId = $vs.InstanceId; installationVersion = $vs.InstallationVersion; channelId = $vs.ChannelId; productId = $vs.ProductId; isPrerelease = $vs.IsPrerelease; installationPath = $vs.InstallationPath }))"
Write-Host "MSBuild:       $msbuildFull (inside the selected installation: verified)"
Write-Host "Deploy target: DeployTargetInstanceId=$($vs.InstanceId), root suffix $RootSuffix"
Write-Host "Target hive:   $targetHive (exists: $hiveExisted; roaming exists: $roamingExisted)"
Write-Host "Host pin:      $pinPath (exists: $pinExisted)"
Write-Host "Source:        $sourceCommit (clean tree: $treeClean)"
Write-Host "Snapshot:      $(if ($InitialSnapshotDirectory) { $InitialSnapshotDirectory } else { 'none requested' })"
Write-Host "Guard file:    $guardPath (written only for a real deploy)"
Write-Host 'Host identity:'
foreach ($f in @($hostBefore.inBoxRoslyn + $hostBefore.projectSystem + @($hostBefore.hostConfiguration))) { Write-Host "  $($f.relativePath) $($f.assemblyVersion) $($f.fileVersion) $($f.sha256)" }
Write-Host 'Environment for each build:'
foreach ($key in $environment.Keys) {
    $value = if ($key -eq 'PATH') { "$(Split-Path $msbuildFull);..." } else { $environment[$key] }
    Write-Host "  $key=$value"
}
Write-Host 'Protected hives (a change stops the deploy):'
foreach ($hive in @(Get-ProtectedHives)) { Write-Host "  $hive [$(Get-HiveStamp $hive)]" }
Write-Host 'Commands:'
foreach ($c in $commands) { Write-Host "  `"$hostExe`" $($c.Arguments -join ' ')" }
Write-Host 'Projects expected to deploy, each confirmed exactly once by the guard:'
foreach ($c in $commands) { Write-Host "  $($c.Project): $(@($c.Expected | ForEach-Object { $_.Substring($repo.Length + 1) }) -join ', ')" }

if ($DryRun) {
    Write-Host 'Guard target that a real deploy would use:'
    Write-Host (Get-GuardXml)
    if (-not $treeClean) { Write-Host 'Note: the working tree is not clean; a real deploy would stop here.' }
    Write-Host 'Dry run: nothing was built, deployed, launched, or written, and no environment variable was changed.'
    return
}

if (-not $treeClean) { throw "The working tree is not clean ($($porcelain.Count) entries). A deployment records its source commit, so it requires a clean tree. Stopped." }

Push-Location $repo
$saved = @{}
foreach ($key in $environment.Keys) { $saved[$key] = [Environment]::GetEnvironmentVariable($key, 'Process') }
try {
    [System.IO.File]::WriteAllText($guardPath, (Get-GuardXml), [System.Text.UTF8Encoding]::new($false))
    foreach ($key in $environment.Keys) { [Environment]::SetEnvironmentVariable($key, $environment[$key], 'Process') }

    foreach ($c in $commands) {
        $before = @{}
        foreach ($hive in @(Get-ProtectedHives)) { $before[$hive] = Get-HiveStamp $hive }

        # 5. A new process, so a $global:_MSBuildExe cached by an earlier build in this session is not reused.
        & $hostExe @($c.Arguments) 2>&1 | Tee-Object -Variable lines | Out-Host
        $exitCode = $LASTEXITCODE

        # 6. Another instance's hive must be unchanged.
        foreach ($hive in @(Get-ProtectedHives)) {
            $after = Get-HiveStamp $hive
            if (-not $before.ContainsKey($hive) -or $before[$hive] -ne $after) {
                throw "The build changed '$hive', which is not the target hive ($($before[$hive]) -> $after). Stopped. Nothing was removed; inspect that hive by hand."
            }
        }
        if ($exitCode -ne 0) {
            throw "eng\build.ps1 failed with exit code $exitCode for $($c.Project). If a 'Vb.Next deploy guard' error is shown above, nothing was deployed for that project."
        }

        # 6. Exactly the expected deploying projects must have passed the guard, each once; anything else stops the deploy.
        Assert-VbNextGuardConfirmations -Lines $lines -Expected $c.Expected -Label $c.Project
    }
}
finally {
    foreach ($key in $saved.Keys) { [Environment]::SetEnvironmentVariable($key, $saved[$key], 'Process') }
    Remove-Item -LiteralPath $guardPath -ErrorAction SilentlyContinue
    Pop-Location
}

# 7. The host must be the one identified before the build.
$vsAfter = Resolve-VbNextHostInstance -HostProfile $HostProfile -InstanceId $InstanceId -InstallationPath $InstallationPath -ProductId $ProductId -InstallationVersion $InstallationVersion
$hostDiff = Compare-VbNextIdentity $hostBefore (Get-VbNextHostIdentity $vsAfter)
if ($hostDiff.Count) { throw "The host identity changed during the deployment. No pin was written. Stopped.`n  $($hostDiff -join "`n  ")" }

# 8. Deployment identity, optional initial snapshot, and the pin.
$deployment = Get-VbNextDeploymentIdentity $targetHive
Write-Host "Deployment inventory: $($deployment.inventoryFileCount) files, $($deployment.inventoryBytes) bytes, sha256 $($deployment.inventoryDigest)"
foreach ($component in $deployment.components) { Write-Host "  [$($component.role)] $($component.relativePath) $($component.assemblyVersion) $($component.fileVersion) $($component.sha256)" }

$snapshot = $null
if ($InitialSnapshotDirectory) {
    Copy-Item -LiteralPath (Join-Path $targetHive 'Extensions\Microsoft') -Destination $InitialSnapshotDirectory -Recurse
    $copied = Get-VbNextFolderDigest $InitialSnapshotDirectory
    if (-not $copied -or $copied.Digest -cne $deployment.inventoryDigest -or $copied.FileCount -ne $deployment.inventoryFileCount) {
        throw "The initial snapshot '$InitialSnapshotDirectory' does not match the deployment inventory. No pin was written. Stopped; nothing was removed."
    }
    $snapshot = [ordered]@{
        path = $InitialSnapshotDirectory; inventoryDigest = $copied.Digest; fileCount = [int64]$copied.FileCount; bytes = [int64]$copied.Bytes
        instanceId = $vs.InstanceId; rootSuffix = $RootSuffix; takenAt = (Get-VbNextUtcTimestamp)
        note = 'Verified initial deployment snapshot of Extensions\Microsoft. It is not a pre-deployment rollback copy.'
    }
    Write-Host "Initial snapshot verified: $InitialSnapshotDirectory ($($copied.FileCount) files, sha256 $($copied.Digest))"
}

if ($hiveExisted) {
    $archive = "$pinPath.superseded-$([DateTime]::UtcNow.ToString('yyyyMMddTHHmmssZ'))"
    Copy-Item -LiteralPath $pinPath -Destination $archive
    $rollbackKind = 'SupersededDeployment'
    $rollbackLocation = "The previous deployment was replaced in place; its pin is kept at '$archive'. No copy of the previous binaries was made by this script."
}
else {
    $rollbackKind = 'PriorAbsence'
    $rollbackLocation = "The target hive '$targetHive' did not exist before this deployment (roaming '$roamingHive' existed: $roamingExisted). Recovery is that prior absence; removal requires owner authorization."
}

$pin = New-VbNextPin -HostProfile $HostProfile -HostIdentity $hostBefore -RootSuffix $RootSuffix -HivePath $targetHive -SourceCommit $sourceCommit -SourceTreeClean $treeClean -DeploymentIdentity $deployment -RollbackKind $rollbackKind -RollbackLocation $rollbackLocation -InitialSnapshot $snapshot
$written = Write-VbNextPin $pinPath $pin
Write-Host "Host pin written: $pinPath (status $($written.verification.status)). Ordinary launches stay blocked until owner smoke acceptance."
