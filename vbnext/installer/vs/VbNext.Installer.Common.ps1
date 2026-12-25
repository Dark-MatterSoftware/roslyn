<#
.SYNOPSIS
    Shared internal infrastructure for the self-contained VB.Next Visual Studio public
    installer, launcher, rollback, and uninstall scripts (IDE-4 Stage 4).
#>

Set-StrictMode -Version Latest

$script:VbNextUtf8NoBom = [System.Text.UTF8Encoding]::new($false)
$script:VbNextSupportedVsVersions = @('18.13.12503.80', '18.13.12514.329')
$script:VbNextProtectedSuffixes = @('VbNextStable', 'RoslynDev', 'VbNextP2')

$script:VbNextExtensionRegistrations = @(
    @{ Id = '7b9f8160-9d62-48cd-9674-b487b1e17c1f'; Name = 'VB.Next Dependencies' },
    @{ Id = '7922692f-f018-45e7-8f3f-d3b7c0262841'; Name = 'VB.Next Compilers' },
    @{ Id = '77E1B4B1-51C4-4B24-9CA2-3CFAC4943DFF'; Name = 'VB.Next ServiceHub Services' },
    @{ Id = '0b5e8ddb-f12d-4131-a71d-77acc26a798f'; Name = 'VB.Next Language Services' },
    @{ Id = '21BAC26D-2935-4D0D-A282-AD647E2592B5'; Name = 'VB.Next Expression Evaluators' }
)

function Test-VbNextSafeRootSuffix {
    param([string]$Suffix)
    if ([string]::IsNullOrWhiteSpace($Suffix)) {
        throw '[INVALID_ROOT_SUFFIX] RootSuffix cannot be empty (would target the ordinary Visual Studio hive).'
    }
    if ($Suffix -notmatch '^[A-Za-z][A-Za-z0-9_]{1,40}$') {
        throw "[INVALID_ROOT_SUFFIX] RootSuffix '$Suffix' contains invalid characters or length."
    }
    foreach ($protected in $script:VbNextProtectedSuffixes) {
        if ($Suffix -ieq $protected) {
            throw "[PROTECTED_HIVE] RootSuffix '$Suffix' is a protected pre-existing environment and cannot be modified."
        }
    }
}

function Write-VbNextJsonFile {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)]$Object,
        [int]$Depth = 10
    )
    $parent = Split-Path -Parent $Path
    if (-not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Path $parent -Force | Out-Null
    }
    $crlf = [string]([char]13) + [string]([char]10)
    $lf = [string]([char]10)
    $json = (($Object | ConvertTo-Json -Depth $Depth) -replace $crlf, $lf) + $lf
    $tmp = "$Path.tmp.$([Guid]::NewGuid().ToString('N'))"
    [System.IO.File]::WriteAllText($tmp, $json, $script:VbNextUtf8NoBom)
    if (Test-Path -LiteralPath $Path) {
        Remove-Item -LiteralPath $Path -Force
    }
    Move-Item -LiteralPath $tmp -Destination $Path -Force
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
        $dig = ([System.BitConverter]::ToString($alg.ComputeHash($script:VbNextUtf8NoBom.GetBytes(($lines -join [char]10))))).Replace('-', '')
    } finally { $alg.Dispose() }
    return [ordered]@{ exists = $true; fileCount = $files.Count; bytes = $total; digest = $dig }
}

function Resolve-VbNextTargetVsInstance {
    param(
        [string]$ReqInstanceId = '',
        [string]$ReqPath = '',
        [string[]]$SupportedVersions = $script:VbNextSupportedVsVersions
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

function Get-VbNextInstallPaths {
    param(
        [Parameter(Mandatory = $true)][string]$InstanceId,
        [Parameter(Mandatory = $true)][int]$MajorVersion,
        [Parameter(Mandatory = $true)][string]$RootSuffix,
        [string]$StateRoot = '',
        [string]$MsBuildUserRoot = ''
    )
    Test-VbNextSafeRootSuffix -Suffix $RootSuffix
    $hiveLeaf = "$MajorVersion.0_$InstanceId$RootSuffix"
    $roslynHive = "VisualStudio.$hiveLeaf"
    if ([string]::IsNullOrWhiteSpace($StateRoot)) {
        $StateRoot = Join-Path $env:LOCALAPPDATA "VbNext\installs\$InstanceId$RootSuffix"
    }
    if ([string]::IsNullOrWhiteSpace($MsBuildUserRoot)) {
        $MsBuildUserRoot = Join-Path $env:LOCALAPPDATA 'Microsoft\MSBuild\Current'
    }
    $hiveLocal = Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\$hiveLeaf"
    $hiveRoam  = Join-Path $env:APPDATA "Microsoft\VisualStudio\$hiveLeaf"
    $settingsDir = Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\$RootSuffix"
    $ordinaryHiveExt = Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\$MajorVersion.0_$InstanceId\Extensions"

    return [ordered]@{
        hiveLeaf            = $hiveLeaf
        roslynHive          = $roslynHive
        stateRoot           = $StateRoot
        stateFilePath       = Join-Path $StateRoot 'install-state.json'
        pinFilePath         = Join-Path $StateRoot 'host-pin.json'
        hostApprovalPath    = Join-Path $StateRoot 'host-approval.json'
        rollbackDir         = Join-Path $StateRoot 'rollback'
        prevSnapshotDir     = Join-Path $StateRoot 'rollback\previous-verified'
        toolsDir            = Join-Path $StateRoot 'tools\HostCompatScan'
        hostCompatScanExe        = Join-Path $StateRoot 'tools\HostCompatScan\HostCompatScan.exe'
        baselineMergedConfigPath = Join-Path $StateRoot 'hostcompat-baseline-devenv.exe.config'
        rebindPendingPath        = Join-Path $StateRoot 'hostcompat-rebind-pending.json'
        hiveLocal           = $hiveLocal
        hiveRoam            = $hiveRoam
        extRoot             = Join-Path $hiveLocal 'Extensions'
        dmsTarget           = Join-Path $hiveLocal 'Extensions\Dark Matter Software'
        mefCache            = Join-Path $hiveLocal 'ComponentModelCache'
        mergedConfig        = Join-Path $hiveLocal 'devenv.exe.config'
        ownerMarkerPath     = Join-Path $hiveLocal 'VBNEXT_HIVE_OWNER.json'
        settingsDirPath     = $settingsDir
        ordinaryHiveExt     = $ordinaryHiveExt
        msBuildUserRoot     = $MsBuildUserRoot
        msBuildImportFiles  = @(
            (Join-Path $MsBuildUserRoot "Imports\Microsoft.Common.props\ImportBefore\Roslyn.Compilers.Extension.$roslynHive.props"),
            (Join-Path $MsBuildUserRoot "Microsoft.CSharp.targets\ImportBefore\Roslyn.Compilers.Extension.$roslynHive.targets"),
            (Join-Path $MsBuildUserRoot "Microsoft.VisualBasic.targets\ImportBefore\Roslyn.Compilers.Extension.$roslynHive.targets")
        )
    }
}

function Assert-VbNextHiveOwned {
    param(
        [Parameter(Mandatory = $true)][string]$HiveLocalPath,
        [Parameter(Mandatory = $true)][string]$ExpectedRootSuffix,
        [string]$ExpectedHiveLeaf = '',
        [string]$ExpectedInstanceId = ''
    )
    $ownerMarkerPath = Join-Path $HiveLocalPath 'VBNEXT_HIVE_OWNER.json'
    if (-not (Test-Path -LiteralPath $HiveLocalPath -PathType Container)) {
        throw "[HIVE_MISSING] Owned target hive directory does not exist: '$HiveLocalPath'."
    }
    if (-not (Test-Path -LiteralPath $ownerMarkerPath -PathType Leaf)) {
        throw "[HIVE_COLLISION_UNOWNED] Target hive '$HiveLocalPath' exists without a VB.Next ownership marker ('$ownerMarkerPath'). Refusing to proceed."
    }
    try {
        $owner = Get-Content -LiteralPath $ownerMarkerPath -Raw | ConvertFrom-Json
    } catch {
        throw "[HIVE_OWNER_CORRUPT] Ownership marker at '$ownerMarkerPath' is unreadable or invalid JSON: $($_.Exception.Message)"
    }
    if ($owner.managedBy -ne 'VB.Next-Installer' -or $owner.rootSuffix -ne $ExpectedRootSuffix) {
        throw "[HIVE_OWNERSHIP_MISMATCH] Ownership marker at '$ownerMarkerPath' does not match RootSuffix '$ExpectedRootSuffix' (managedBy='$($owner.managedBy)', rootSuffix='$($owner.rootSuffix)')."
    }
    if (-not [string]::IsNullOrWhiteSpace($ExpectedHiveLeaf) -and $owner.hiveLeaf -ne $ExpectedHiveLeaf) {
        throw "[HIVE_OWNERSHIP_MISMATCH] Ownership marker hiveLeaf '$($owner.hiveLeaf)' does not match expected '$ExpectedHiveLeaf'."
    }
    if (-not [string]::IsNullOrWhiteSpace($ExpectedInstanceId) -and ($owner.PSObject.Properties.Name -contains 'hostInstanceId') -and -not [string]::IsNullOrWhiteSpace([string]$owner.hostInstanceId)) {
        if ([string]$owner.hostInstanceId -ine $ExpectedInstanceId) {
            throw "[HIVE_OWNERSHIP_MISMATCH] Ownership marker hostInstanceId '$($owner.hostInstanceId)' does not match expected '$ExpectedInstanceId'."
        }
    }
    return $owner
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
        [System.IO.File]::WriteAllText($full, $pair.Content + [char]10, $script:VbNextUtf8NoBom)
        $written += $full
    }
    return $written
}

function Assert-VbNextMsBuildRoutingValid {
    param(
        [Parameter(Mandatory = $true)][string]$HiveName,
        [Parameter(Mandatory = $true)][string]$ExpectedCompilerDir,
        [Parameter(Mandatory = $true)][string]$MsBuildUserRoot
    )
    foreach ($reqBin in @('vbc.exe', 'csc.exe', 'Microsoft.Build.Tasks.CodeAnalysis.dll')) {
        $p = Join-Path $ExpectedCompilerDir $reqBin
        if (-not (Test-Path -LiteralPath $p -PathType Leaf)) {
            throw "[COMPILER_ROUTING_INVALID] Expected VB.Next compiler binary missing: '$p'."
        }
    }
    $relFiles = @(
        "Imports\Microsoft.Common.props\ImportBefore\Roslyn.Compilers.Extension.$HiveName.props",
        "Microsoft.CSharp.targets\ImportBefore\Roslyn.Compilers.Extension.$HiveName.targets",
        "Microsoft.VisualBasic.targets\ImportBefore\Roslyn.Compilers.Extension.$HiveName.targets"
    )
    $condLiteral = "'" + '$(RoslynHive)' + "' == '$HiveName'"
    foreach ($rel in $relFiles) {
        $full = Join-Path $MsBuildUserRoot $rel
        if (-not (Test-Path -LiteralPath $full -PathType Leaf)) {
            throw "[COMPILER_ROUTING_MISSING] Required hive-scoped MSBuild ImportBefore file missing: '$full'."
        }
        $txt = Get-Content -LiteralPath $full -Raw
        if ($txt.IndexOf($condLiteral, [System.StringComparison]::Ordinal) -lt 0) {
            throw "[COMPILER_ROUTING_UNSCOPED] MSBuild ImportBefore file '$full' is missing strict RoslynHive condition ($condLiteral)."
        }
        if ($txt.IndexOf($ExpectedCompilerDir, [System.StringComparison]::OrdinalIgnoreCase) -lt 0) {
            throw "[COMPILER_ROUTING_MISMATCH] MSBuild ImportBefore file '$full' does not route to expected compiler directory '$ExpectedCompilerDir'."
        }
    }
}

function Register-VbNextFiveExtensions {
    param(
        [Parameter(Mandatory = $true)][string]$VsRegEditPath,
        [Parameter(Mandatory = $true)][string]$VsInstallPath,
        [Parameter(Mandatory = $true)][string]$RootSuffix,
        [Parameter(Mandatory = $true)][string]$DmsTargetDir,
        [Parameter(Mandatory = $true)][string]$VsixVersion
    )
    $registered = @()
    foreach ($r in $script:VbNextExtensionRegistrations) {
        $dir = Join-Path $DmsTargetDir "$($r.Name)\$VsixVersion"
        if (-not (Test-Path -LiteralPath $dir -PathType Container)) {
            throw "[INSTALL_MISSING_EXT] Expected installed extension directory missing: $dir"
        }
        $valName = "$($r.Id),$VsixVersion"
        $prevEap = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            $regOut = & $VsRegEditPath set $VsInstallPath $RootSuffix HKCU 'ExtensionManager\EnabledExtensions' $valName string $dir 2>&1
            $regExit = $LASTEXITCODE
        } finally { $ErrorActionPreference = $prevEap }
        if ($regExit -ne 0) {
            throw "[REGISTRATION_FAILED] VSRegEdit failed for $valName : $($regOut -join ' ')"
        }
        $registered += [ordered]@{ id = $r.Id; name = $r.Name; version = $VsixVersion; valueName = $valName; path = $dir }
    }
    return $registered
}

function Clear-VbNextIsolatedMefCache {
    param(
        [Parameter(Mandatory = $true)][string]$HiveLocalPath,
        [Parameter(Mandatory = $true)][string]$ExpectedRootSuffix
    )
    $null = Assert-VbNextHiveOwned -HiveLocalPath $HiveLocalPath -ExpectedRootSuffix $ExpectedRootSuffix
    $mefCache = Join-Path $HiveLocalPath 'ComponentModelCache'
    if (Test-Path -LiteralPath $mefCache) {
        Remove-Item -LiteralPath $mefCache -Recurse -Force
    }
    $extRoot = Join-Path $HiveLocalPath 'Extensions'
    if (Test-Path -LiteralPath $extRoot -PathType Container) {
        [System.IO.File]::WriteAllText((Join-Path $extRoot 'extensions.configurationchanged'), (Get-Date).ToUniversalTime().ToString('o'), $script:VbNextUtf8NoBom)
    }
}

function Invoke-VbNextUpdateConfiguration {
    param(
        [Parameter(Mandatory = $true)][string]$DevEnvPath,
        [Parameter(Mandatory = $true)][string]$RootSuffix,
        [Parameter(Mandatory = $true)][string]$LogPath,
        [Parameter(Mandatory = $true)][string]$ExpectedMergedConfigPath,
        [int]$TimeoutMs = 180000
    )
    $proc = Start-Process -FilePath $DevEnvPath -ArgumentList @('/RootSuffix', $RootSuffix, '/updateconfiguration', '/log', $LogPath) -PassThru
    $exited = $proc.WaitForExit($TimeoutMs)
    if (-not $exited) {
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
        throw "[UPDATECONFIG_TIMEOUT] devenv /updateconfiguration timed out after $($TimeoutMs / 1000)s."
    }
    if ($proc.ExitCode -ne 0) {
        throw "[UPDATECONFIG_FAILED] devenv /updateconfiguration exited with code $($proc.ExitCode)."
    }
    if (-not (Test-Path -LiteralPath $ExpectedMergedConfigPath -PathType Leaf)) {
        throw "[MERGED_CONFIG_MISSING] Visual Studio did not generate merged devenv.exe.config at $ExpectedMergedConfigPath"
    }
}

function Invoke-VbNextHostCompatScan {
    param(
        [Parameter(Mandatory = $true)][string]$ScanExePath,
        [Parameter(Mandatory = $true)][string]$VsInstallPath,
        [Parameter(Mandatory = $true)][string]$DmsTargetDir,
        [Parameter(Mandatory = $true)][string]$MergedConfigPath,
        [Parameter(Mandatory = $true)][string]$OutTxtPath,
        [Parameter(Mandatory = $true)][string]$OutJsonPath,
        [Parameter(Mandatory = $true)][string]$HostInstanceId,
        [Parameter(Mandatory = $true)][string]$HostVersion,
        [Parameter(Mandatory = $true)][string]$InternalVsixVersion,
        [Parameter(Mandatory = $true)][string]$InstalledExtensionsDigest
    )
    if (-not (Test-Path -LiteralPath $ScanExePath -PathType Leaf)) {
        throw "[HOSTCOMPATSCAN_MISSING] HostCompatScan.exe not found at '$ScanExePath'."
    }
    if (-not (Test-Path -LiteralPath $MergedConfigPath -PathType Leaf)) {
        throw "[MERGED_CONFIG_MISSING] Merged devenv.exe.config not found at '$MergedConfigPath'."
    }
    if (Test-Path -LiteralPath $OutTxtPath) { Remove-Item -LiteralPath $OutTxtPath -Force }
    if (Test-Path -LiteralPath $OutJsonPath) { Remove-Item -LiteralPath $OutJsonPath -Force }
    $prevEap = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $scanOut = & $ScanExePath $VsInstallPath $DmsTargetDir $OutTxtPath $OutJsonPath $MergedConfigPath 2>&1
        $scanExit = $LASTEXITCODE
    } finally { $ErrorActionPreference = $prevEap }
    if ($scanExit -ne 0) {
        throw "[HOSTCOMPATSCAN_FAILED] HostCompatScan.exe failed with exit code $scanExit : $($scanOut -join ' ')"
    }
    $scanObj = Get-Content -LiteralPath $OutJsonPath -Raw | ConvertFrom-Json
    $mergedConfigSha256 = (Get-FileHash -LiteralPath $MergedConfigPath -Algorithm SHA256).Hash
    $normHostPath = [System.IO.Path]::GetFullPath($VsInstallPath).TrimEnd('\')
    $summary = [ordered]@{
        blocking                  = [int]$scanObj.blocking
        boundedRazor              = [int]$scanObj.boundedRazor
        outsideScanRoot           = [int]$scanObj.outsideScanRoot
        outOfProcess              = [int]$scanObj.outOfProcess
        advisory                  = [int]$scanObj.advisory
        findingCount              = [int]$scanObj.findingCount
        hostInstanceId            = $HostInstanceId
        hostVersion               = $HostVersion
        hostInstallationPath      = $normHostPath
        internalVsixVersion       = $InternalVsixVersion
        installedExtensionsDigest = $InstalledExtensionsDigest
        mergedConfigSha256        = $mergedConfigSha256
        scannedAtUtc              = (Get-Date).ToUniversalTime().ToString('o')
        jsonPath                  = $OutJsonPath
        textPath                  = $OutTxtPath
    }
    if ($summary.blocking -gt 0) {
        throw "[HOSTCOMPATSCAN_BLOCKING] HostCompatScan reported $($summary.blocking) blocking finding(s)."
    }
    return $summary
}

function Get-VbNextProtectedSnapshot {
    param(
        [Parameter(Mandatory = $true)][string]$OrdinaryHiveExtPath,
        [Parameter(Mandatory = $true)][string]$VsInstallPath
    )
    $vsProgDms = Join-Path $VsInstallPath 'Common7\IDE\Extensions\Dark Matter Software'
    return [ordered]@{
        ordinaryHiveExt = Get-VbNextDirectoryDigest -DirPath $OrdinaryHiveExtPath
        vsProgDmsExists = (Test-Path -LiteralPath $vsProgDms)
        vsProgDmsPath   = $vsProgDms
    }
}

function Assert-VbNextProtectedUnchanged {
    param(
        [Parameter(Mandatory = $true)]$Before,
        [Parameter(Mandatory = $true)][string]$OrdinaryHiveExtPath,
        [Parameter(Mandatory = $true)][string]$VsInstallPath
    )
    $after = Get-VbNextProtectedSnapshot -OrdinaryHiveExtPath $OrdinaryHiveExtPath -VsInstallPath $VsInstallPath
    if ($after.ordinaryHiveExt.digest -ne $Before.ordinaryHiveExt.digest) {
        throw "[PROTECTED_HIVE_MODIFIED] Ordinary hive Extensions digest changed ($($Before.ordinaryHiveExt.digest) -> $($after.ordinaryHiveExt.digest))!"
    }
    if ($after.vsProgDmsExists -ne $Before.vsProgDmsExists) {
        throw "[VS_PROGRAM_DIR_MODIFIED] Visual Studio program directory Extensions\Dark Matter Software state changed!"
    }
}

function Invoke-VbNextInternalTestFaultHook {
    param(
        [Parameter(Mandatory = $true)][string]$Stage,
        [Parameter(Mandatory = $true)][string]$StateRoot
    )
    $testHooksPath = Join-Path $PSScriptRoot 'VbNext.Installer.TestHooks.ps1'
    if (-not (Test-Path -LiteralPath $testHooksPath -PathType Leaf)) {
        return
    }
    . $testHooksPath
    Invoke-VbNextInternalTestFaultHookImpl -Stage $Stage -StateRoot $StateRoot
}

function Initialize-VbNextRestartManagerHelper {
    if ('VbNext.Installer.RestartManagerHelper' -as [type]) { return }
    $src = @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace VbNext.Installer
{
    public sealed class LockingProcessInfo
    {
        public int Pid { get; set; }
        public string Name { get; set; }
    }

    public static class RestartManagerHelper
    {
        private const int ERROR_MORE_DATA = 234;
        private const int CCH_RM_MAX_APP_NAME = 255;
        private const int CCH_RM_MAX_SVC_NAME = 63;

        [StructLayout(LayoutKind.Sequential)]
        private struct RM_UNIQUE_PROCESS
        {
            public int dwProcessId;
            public System.Runtime.InteropServices.ComTypes.FILETIME ProcessStartTime;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct RM_PROCESS_INFO
        {
            public RM_UNIQUE_PROCESS Process;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCH_RM_MAX_APP_NAME + 1)]
            public string strAppName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = CCH_RM_MAX_SVC_NAME + 1)]
            public string strServiceShortName;
            public int ApplicationType;
            public uint AppStatus;
            public uint TSSessionId;
            [MarshalAs(UnmanagedType.Bool)]
            public bool bRestartable;
        }

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        private static extern int RmStartSession(out uint pSessionHandle, int dwSessionFlags, string strSessionKey);

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        private static extern int RmRegisterResources(uint pSessionHandle, uint nFiles, string[] rgsFilenames, uint nApplications, IntPtr rgApplications, uint nServices, string[] rgsServiceNames);

        [DllImport("rstrtmgr.dll")]
        private static extern int RmGetList(uint dwSessionHandle, out uint pnProcInfoNeeded, ref uint pnProcInfo, [In, Out] RM_PROCESS_INFO[] rgAffectedApps, ref uint lpdwRebootReasons);

        [DllImport("rstrtmgr.dll")]
        private static extern int RmEndSession(uint pSessionHandle);

        public static List<LockingProcessInfo> GetLockingProcesses(string[] filePaths)
        {
            var results = new List<LockingProcessInfo>();
            if (filePaths == null || filePaths.Length == 0) return results;

            uint handle;
            string key = Guid.NewGuid().ToString("N");
            if (RmStartSession(out handle, 0, key) != 0) return results;
            try
            {
                if (RmRegisterResources(handle, (uint)filePaths.Length, filePaths, 0, IntPtr.Zero, 0, null) != 0)
                    return results;

                uint needed = 0;
                uint count = 0;
                uint rebootReasons = 0;
                int res = RmGetList(handle, out needed, ref count, null, ref rebootReasons);
                if (res == ERROR_MORE_DATA && needed > 0)
                {
                    var infos = new RM_PROCESS_INFO[needed];
                    count = needed;
                    res = RmGetList(handle, out needed, ref count, infos, ref rebootReasons);
                    if (res == 0)
                    {
                        var seen = new HashSet<int>();
                        for (int i = 0; i < count; i++)
                        {
                            int pid = infos[i].Process.dwProcessId;
                            if (seen.Add(pid))
                            {
                                results.Add(new LockingProcessInfo
                                {
                                    Pid = pid,
                                    Name = infos[i].strAppName ?? string.Empty
                                });
                            }
                        }
                    }
                }
            }
            finally
            {
                RmEndSession(handle);
            }
            return results;
        }
    }
}
"@
    Add-Type -TypeDefinition $src -Language CSharp -ErrorAction Stop
}

function Get-VbNextTargetLockReport {
    param(
        [Parameter(Mandatory = $true)][AllowEmptyCollection()][string[]]$TargetPaths,
        [Parameter(Mandatory = $true)][string]$RootSuffix,
        [string]$HiveLeaf = ''
    )

    $normDirs = New-Object System.Collections.Generic.List[string]
    $explicitFiles = New-Object System.Collections.Generic.List[string]
    foreach ($tp in $TargetPaths) {
        if ([string]::IsNullOrWhiteSpace($tp)) { continue }
        if (Test-Path -LiteralPath $tp -PathType Container) {
            $norm = [System.IO.Path]::GetFullPath($tp).TrimEnd('\') + '\'
            if (-not $normDirs.Contains($norm)) { $normDirs.Add($norm) }
        } elseif (Test-Path -LiteralPath $tp -PathType Leaf) {
            $normF = [System.IO.Path]::GetFullPath($tp)
            if (-not $explicitFiles.Contains($normF)) { $explicitFiles.Add($normF) }
        }
    }

    # 1) Non-destructive file-availability probe (never modifies file contents or attributes)
    $lockedFiles = New-Object System.Collections.Generic.List[string]
    $filesToProbe = New-Object System.Collections.Generic.List[System.IO.FileInfo]
    foreach ($d in $normDirs) {
        foreach ($f in @(Get-ChildItem -LiteralPath $d -File -Recurse -ErrorAction SilentlyContinue)) {
            $filesToProbe.Add($f)
        }
    }
    foreach ($ef in $explicitFiles) {
        try { $filesToProbe.Add((Get-Item -LiteralPath $ef -ErrorAction Stop)) } catch { }
    }

    foreach ($f in $filesToProbe) {
        $isReadOnly = (($f.Attributes -band [System.IO.FileAttributes]::ReadOnly) -ne 0)
        $access = if ($isReadOnly) { [System.IO.FileAccess]::Read } else { [System.IO.FileAccess]::ReadWrite }
        $fs = $null
        try {
            $fs = [System.IO.File]::Open($f.FullName, [System.IO.FileMode]::Open, $access, [System.IO.FileShare]::None)
        } catch [System.IO.IOException] {
            $lockedFiles.Add($f.FullName)
        } catch [System.UnauthorizedAccessException] {
            $lockedFiles.Add($f.FullName)
        } finally {
            if ($null -ne $fs) { $fs.Dispose() }
        }
    }

    # 2) Query Windows Restart Manager for exact processes holding locked files (best-effort, read-only)
    $rmHoldersByPid = @{}
    if ($lockedFiles.Count -gt 0) {
        try {
            Initialize-VbNextRestartManagerHelper
            $sample = @($lockedFiles | Select-Object -First 20)
            $rmList = [VbNext.Installer.RestartManagerHelper]::GetLockingProcesses([string[]]$sample)
            foreach ($item in $rmList) {
                if ($item.Pid -ne $PID) {
                    $rmHoldersByPid[[int]$item.Pid] = [string]$item.Name
                }
            }
        } catch {
            # Best-effort; fall back to Win32_Process + Process.Modules observation
        }
    }

    # 3) Observe relevant processes without terminating any process
    $confirmedBlocking = New-Object System.Collections.Generic.List[object]
    $uncertainBuildProcesses = New-Object System.Collections.Generic.List[object]
    $seenConfirmedPids = New-Object 'System.Collections.Generic.HashSet[int]'

    $allProcs = @()
    try {
        $allProcs = @(Get-CimInstance -ClassName Win32_Process -ErrorAction SilentlyContinue)
    } catch {
        $allProcs = @()
    }
    $procByPid = @{}
    foreach ($p in $allProcs) {
        $procByPid[[int]$p.ProcessId] = $p
    }

    # Add Restart Manager identified holders first
    foreach ($kv in $rmHoldersByPid.GetEnumerator()) {
        $holderPid = [int]$kv.Key
        if ($seenConfirmedPids.Add($holderPid)) {
            $wp = if ($procByPid.ContainsKey($holderPid)) { $procByPid[$holderPid] } else { $null }
            $pName = if ($null -ne $wp) { [string]$wp.Name } else { [string]$kv.Value }
            $pCmd = if ($null -ne $wp) { [string]$wp.CommandLine } else { '' }
            $pExe = if ($null -ne $wp) { [string]$wp.ExecutablePath } else { '' }
            $confirmedBlocking.Add([ordered]@{
                pid            = $holderPid
                name           = $pName
                ownership      = 'ConfirmedFileLockHolder'
                reason         = 'RestartManager reported active lock on target file(s)'
                executablePath = $pExe
                commandLine    = $pCmd
            })
        }
    }

    $suffixPattern = '(?i)(?:^|\s)[/-]RootSuffix(?:=|\s+)"?' + [regex]::Escape($RootSuffix) + '"?(?:\s|$)'
    $relevantNames = @('devenv.exe', 'msbuild.exe', 'vbcscompiler.exe')

    foreach ($p in $allProcs) {
        $procId = [int]$p.ProcessId
        if ($procId -eq $PID) { continue }
        $pName = [string]$p.Name
        $pNameLower = $pName.ToLowerInvariant()
        $pExe = [string]$p.ExecutablePath
        $pCmd = [string]$p.CommandLine

        $exeInTarget = $false
        if (-not [string]::IsNullOrWhiteSpace($pExe)) {
            foreach ($d in $normDirs) {
                if ($pExe.StartsWith($d, [System.StringComparison]::OrdinalIgnoreCase)) {
                    $exeInTarget = $true
                    break
                }
            }
        }

        if ($exeInTarget) {
            if ($seenConfirmedPids.Add($procId)) {
                $confirmedBlocking.Add([ordered]@{
                    pid            = $procId
                    name           = $pName
                    ownership      = 'ConfirmedTargetHive'
                    reason         = 'Executable runs directly from target hive directory'
                    executablePath = $pExe
                    commandLine    = $pCmd
                })
            }
            continue
        }

        if ($pNameLower -eq 'devenv.exe' -and -not [string]::IsNullOrWhiteSpace($pCmd) -and ($pCmd -match $suffixPattern)) {
            if ($seenConfirmedPids.Add($procId)) {
                $confirmedBlocking.Add([ordered]@{
                    pid            = $procId
                    name           = $pName
                    ownership      = 'ConfirmedTargetHive'
                    reason         = "Visual Studio running against /RootSuffix $RootSuffix"
                    executablePath = $pExe
                    commandLine    = $pCmd
                })
            }
            continue
        }

        $isBuildOrIde = ($relevantNames -contains $pNameLower) -or $pNameLower.StartsWith('servicehub.')
        if ($isBuildOrIde -and $normDirs.Count -gt 0) {
            $loadedFromTarget = $null
            try {
                $gp = Get-Process -Id $procId -ErrorAction Stop
                foreach ($m in @($gp.Modules)) {
                    $mf = [string]$m.FileName
                    if ([string]::IsNullOrWhiteSpace($mf)) { continue }
                    foreach ($d in $normDirs) {
                        if ($mf.StartsWith($d, [System.StringComparison]::OrdinalIgnoreCase)) {
                            $loadedFromTarget = $mf
                            break
                        }
                    }
                    if ($null -ne $loadedFromTarget) { break }
                }
            } catch {
                # Module inspection may be unavailable for elevated or exited processes; treat ownership as uncertain
            }

            if ($null -ne $loadedFromTarget) {
                if ($seenConfirmedPids.Add($procId)) {
                    $confirmedBlocking.Add([ordered]@{
                        pid            = $procId
                        name           = $pName
                        ownership      = 'ConfirmedTargetHive'
                        reason         = "Loaded module from target hive: $loadedFromTarget"
                        executablePath = $pExe
                        commandLine    = $pCmd
                    })
                }
                continue
            }

            if ($pNameLower -in @('msbuild.exe', 'vbcscompiler.exe') -and -not $seenConfirmedPids.Contains($procId)) {
                $uncertainBuildProcesses.Add([ordered]@{
                    pid            = $procId
                    name           = $pName
                    ownership      = 'UncertainOwnership'
                    reason         = 'Observable MSBuild/compiler process whose hive ownership is uncertain (not terminated)'
                    executablePath = $pExe
                    commandLine    = $pCmd
                })
            }
        }
    }

    return [ordered]@{
        isBlocked               = ($lockedFiles.Count -gt 0 -or $confirmedBlocking.Count -gt 0)
        lockedFiles             = $lockedFiles.ToArray()
        confirmedBlocking       = $confirmedBlocking.ToArray()
        uncertainBuildProcesses = $uncertainBuildProcesses.ToArray()
    }
}

function Assert-VbNextTargetResourcesAvailable {
    param(
        [Parameter(Mandatory = $true)][ValidateSet('Install', 'Upgrade', 'Rollback', 'Uninstall', 'RefreshForVsUpdate')][string]$Operation,
        [Parameter(Mandatory = $true)][AllowEmptyCollection()][string[]]$TargetPaths,
        [Parameter(Mandatory = $true)][string]$RootSuffix,
        [string]$HiveLeaf = ''
    )

    $report = Get-VbNextTargetLockReport -TargetPaths $TargetPaths -RootSuffix $RootSuffix -HiveLeaf $HiveLeaf
    if (-not $report.isBlocked) {
        return
    }

    $parts = New-Object System.Collections.Generic.List[string]
    $parts.Add("[TARGET_RESOURCES_LOCKED] $Operation deferred before modifying existing installation for RootSuffix '$RootSuffix' (existing installation preserved unchanged; no processes were terminated).")

    if ($report.lockedFiles.Count -gt 0) {
        $shown = @($report.lockedFiles | Select-Object -First 8)
        $more = if ($report.lockedFiles.Count -gt 8) { " (+$($report.lockedFiles.Count - 8) more)" } else { '' }
        $parts.Add("LockedFiles($($report.lockedFiles.Count)): $($shown -join '; ')$more.")
    }

    if ($report.confirmedBlocking.Count -gt 0) {
        $bpDesc = @($report.confirmedBlocking | ForEach-Object { "PID=$($_.pid) Name=$($_.name) Ownership=$($_.ownership) Reason=$($_.reason)" })
        $parts.Add("BlockingProcesses($($report.confirmedBlocking.Count)): $($bpDesc -join ' | ').")
    }

    if ($report.uncertainBuildProcesses.Count -gt 0) {
        $upDesc = @($report.uncertainBuildProcesses | ForEach-Object { "PID=$($_.pid) Name=$($_.name) Ownership=$($_.ownership)" })
        $parts.Add("ObservableUncertainBuildProcesses($($report.uncertainBuildProcesses.Count)): $($upDesc -join ' | ').")
    }

    $parts.Add("Action: Close Visual Studio instances using /RootSuffix $RootSuffix, allow or cleanly stop any MSBuild (/nodeReuse) or VBCSCompiler build nodes holding target files (verify ownership before stopping any process), then re-run $Operation.")
    throw ($parts -join ' ')
}

function Test-VbNextHostApprovalRecord {
    param(
        [Parameter(Mandatory = $true)][string]$ApprovalPath,
        [Parameter(Mandatory = $true)][string]$ExpectedInstanceId,
        [Parameter(Mandatory = $true)][string]$ExpectedHostVersion,
        [Parameter(Mandatory = $true)][string]$ExpectedInstallPath
    )
    if ([string]::IsNullOrWhiteSpace($ApprovalPath) -or -not (Test-Path -LiteralPath $ApprovalPath -PathType Leaf)) {
        throw "[HOST_APPROVAL_MISSING] Host compatibility approval record not found at '$ApprovalPath'."
    }
    try {
        $doc = Get-Content -LiteralPath $ApprovalPath -Raw | ConvertFrom-Json
    } catch {
        throw "[HOST_APPROVAL_INVALID] Host compatibility approval record '$ApprovalPath' is invalid JSON: $($_.Exception.Message)"
    }
    if ($null -eq $doc) {
        throw "[HOST_APPROVAL_INVALID] Host compatibility approval record '$ApprovalPath' is empty."
    }
    $props = @($doc.PSObject.Properties.Name)
    foreach ($req in @('schemaVersion', 'decision', 'hostInstanceId', 'hostVersion', 'hostInstallationPath', 'approvedBy', 'approvedUtc', 'classification', 'reason')) {
        if ($props -notcontains $req -or [string]::IsNullOrWhiteSpace([string]$doc.$req)) {
            throw "[HOST_APPROVAL_INVALID] Host compatibility approval record '$ApprovalPath' is missing required field '$req'."
        }
    }
    if ([string]$doc.schemaVersion -ne '1.0') {
        throw "[HOST_APPROVAL_INVALID] Unsupported host approval schemaVersion '$($doc.schemaVersion)' (expected '1.0')."
    }
    if ([string]$doc.decision -ne 'Approved') {
        throw "[HOST_APPROVAL_REJECTED] Host compatibility approval decision is '$($doc.decision)' (expected 'Approved')."
    }
    $normExpected = [System.IO.Path]::GetFullPath($ExpectedInstallPath).TrimEnd('\')
    $normActual   = [System.IO.Path]::GetFullPath([string]$doc.hostInstallationPath).TrimEnd('\')
    if ([string]$doc.hostInstanceId -ine $ExpectedInstanceId -or
        [string]$doc.hostVersion -ne $ExpectedHostVersion -or
        $normActual -ine $normExpected) {
        throw "[HOST_APPROVAL_MISMATCH] Host approval record (instanceId='$($doc.hostInstanceId)', version='$($doc.hostVersion)', path='$normActual') does not match live host (instanceId='$ExpectedInstanceId', version='$ExpectedHostVersion', path='$normExpected')."
    }
    $sha = (Get-FileHash -LiteralPath $ApprovalPath -Algorithm SHA256).Hash
    return [ordered]@{
        source               = 'ExplicitApprovalRecord'
        schemaVersion        = '1.0'
        decision             = 'Approved'
        hostInstanceId       = $ExpectedInstanceId
        hostVersion          = $ExpectedHostVersion
        hostInstallationPath = $normExpected
        approvedBy           = [string]$doc.approvedBy
        approvedUtc          = [string]$doc.approvedUtc
        classification       = [string]$doc.classification
        reason               = [string]$doc.reason
        approvalFileSha256   = $sha
    }
}

function Resolve-VbNextHostCompatibilityDecision {
    param(
        [Parameter(Mandatory = $true)]$VsInstance,
        [string[]]$SupportedVersions = $script:VbNextSupportedVsVersions,
        [string]$HostApprovalPath = ''
    )
    $normPath = [System.IO.Path]::GetFullPath([string]$VsInstance.installationPath).TrimEnd('\')
    if (-not [string]::IsNullOrWhiteSpace($HostApprovalPath)) {
        return (Test-VbNextHostApprovalRecord -ApprovalPath $HostApprovalPath -ExpectedInstanceId ([string]$VsInstance.instanceId) -ExpectedHostVersion ([string]$VsInstance.installationVersion) -ExpectedInstallPath $normPath)
    }
    if ($SupportedVersions -contains [string]$VsInstance.installationVersion) {
        return [ordered]@{
            source               = 'BuiltInVerifiedHostList'
            schemaVersion        = '1.0'
            decision             = 'Approved'
            hostInstanceId       = [string]$VsInstance.instanceId
            hostVersion          = [string]$VsInstance.installationVersion
            hostInstallationPath = $normPath
            approvedBy           = 'VbNextSupportedVsVersions'
            approvedUtc          = (Get-Date).ToUniversalTime().ToString('o')
            classification       = 'BuiltInVerifiedHost'
            reason               = 'Host version is in built-in verified host list.'
            approvalFileSha256   = $null
        }
    }
    throw "[UNVERIFIED_HOST_VERSION] Visual Studio version '$($VsInstance.installationVersion)' at '$($VsInstance.installationPath)' is not in the verified host list ($($SupportedVersions -join ', ')) and no verified host compatibility approval record was supplied (-HostApprovalPath)."
}

function Assert-VbNextFiveExtensionsRegistered {
    param(
        [Parameter(Mandatory = $true)][string]$VsRegEditPath,
        [Parameter(Mandatory = $true)][string]$VsInstallPath,
        [Parameter(Mandatory = $true)][string]$RootSuffix,
        [Parameter(Mandatory = $true)][string]$DmsTargetDir,
        [Parameter(Mandatory = $true)][string]$VsixVersion
    )
    foreach ($r in $script:VbNextExtensionRegistrations) {
        $dir = Join-Path $DmsTargetDir "$($r.Name)\$VsixVersion"
        if (-not (Test-Path -LiteralPath $dir -PathType Container)) {
            throw "[INSTALL_MISSING_EXT] Expected installed extension directory missing: $dir"
        }
        $valName = "$($r.Id),$VsixVersion"
        $prevEap = $ErrorActionPreference
        $ErrorActionPreference = 'Continue'
        try {
            $readOut = (& $VsRegEditPath read $VsInstallPath $RootSuffix HKCU 'ExtensionManager\EnabledExtensions' $valName string 2>&1) -join ' '
            $readExit = $LASTEXITCODE
        } finally { $ErrorActionPreference = $prevEap }
        if ($readExit -ne 0 -or $readOut.IndexOf($valName, [System.StringComparison]::OrdinalIgnoreCase) -lt 0 -or $readOut.IndexOf($dir, [System.StringComparison]::OrdinalIgnoreCase) -lt 0) {
            throw "[REGISTRATION_MISSING_OR_INVALID] Extension registration verification failed for $valName (expected '$dir'): $readOut"
        }
    }
}

function Save-VbNextBaselineMergedConfig {
    param(
        [Parameter(Mandatory = $true)][string]$MergedConfigPath,
        [Parameter(Mandatory = $true)][string]$BaselinePath,
        [Parameter(Mandatory = $true)][string]$ExpectedSha256
    )
    if (-not (Test-Path -LiteralPath $MergedConfigPath -PathType Leaf)) {
        throw "[MERGED_CONFIG_MISSING] Merged devenv.exe.config not found at '$MergedConfigPath'."
    }
    $parent = Split-Path -Parent $BaselinePath
    if (-not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Path $parent -Force | Out-Null
    }
    $tmp = "$BaselinePath.tmp.$([Guid]::NewGuid().ToString('N'))"
    try {
        Copy-Item -LiteralPath $MergedConfigPath -Destination $tmp -Force
        $actualSha = (Get-FileHash -LiteralPath $tmp -Algorithm SHA256).Hash
        if ($actualSha -ine $ExpectedSha256) {
            throw "[HOSTCOMPATSCAN_BASELINE_MISMATCH] Baseline merged config SHA-256 '$actualSha' does not match expected '$ExpectedSha256'."
        }
        if (Test-Path -LiteralPath $BaselinePath -PathType Leaf) {
            Remove-Item -LiteralPath $BaselinePath -Force
        }
        Move-Item -LiteralPath $tmp -Destination $BaselinePath -Force
        return $actualSha
    } catch {
        if (Test-Path -LiteralPath $tmp -PathType Leaf) {
            Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
        }
        throw
    }
}

function Read-VbNextXmlDocumentStrict {
    param([Parameter(Mandatory = $true)][string]$Path)
    $settings = New-Object System.Xml.XmlReaderSettings
    $settings.DtdProcessing = [System.Xml.DtdProcessing]::Prohibit
    $settings.XmlResolver = $null
    $settings.IgnoreWhitespace = $false
    $settings.IgnoreComments = $false
    $doc = New-Object System.Xml.XmlDocument
    $doc.XmlResolver = $null
    $doc.PreserveWhitespace = $false
    $stream = [System.IO.File]::OpenRead($Path)
    try {
        $reader = [System.Xml.XmlReader]::Create($stream, $settings)
        try {
            $doc.Load($reader)
        } finally {
            $reader.Dispose()
        }
    } finally {
        $stream.Dispose()
    }
    return $doc
}

function Get-VbNextCanonicalXmlString {
    param(
        [Parameter(Mandatory = $true)][System.Xml.XmlNode]$Node,
        [switch]$SkipDependentAssembly
    )
    switch ($Node.NodeType) {
        ([System.Xml.XmlNodeType]::Element) {
            if ($SkipDependentAssembly -and $Node.LocalName -eq 'dependentAssembly' -and $Node.NamespaceURI -eq 'urn:schemas-microsoft-com:asm.v1') {
                return ''
            }
            $sb = New-Object System.Text.StringBuilder
            [void]$sb.Append('<').Append($Node.LocalName)
            if (-not [string]::IsNullOrEmpty($Node.NamespaceURI)) {
                [void]$sb.Append('{').Append($Node.NamespaceURI).Append('}')
            }
            $attrs = @()
            if ($null -ne $Node.Attributes) {
                foreach ($a in $Node.Attributes) {
                    if ($a.Name -eq 'xmlns' -or $a.Prefix -eq 'xmlns') { continue }
                    $attrs += "$($a.Name)=$($a.Value)"
                }
            }
            if ($attrs.Count -gt 0) {
                $sortedAttrs = $attrs | Sort-Object
                [void]$sb.Append('[').Append(($sortedAttrs -join ';')).Append(']')
            }
            [void]$sb.Append('>')
            foreach ($c in $Node.ChildNodes) {
                [void]$sb.Append((Get-VbNextCanonicalXmlString -Node $c -SkipDependentAssembly:$SkipDependentAssembly))
            }
            [void]$sb.Append('</').Append($Node.LocalName).Append('>')
            return $sb.ToString()
        }
        ([System.Xml.XmlNodeType]::Text) {
            if (-not [string]::IsNullOrWhiteSpace($Node.Value)) {
                return "TEXT($($Node.Value))"
            }
            return ''
        }
        ([System.Xml.XmlNodeType]::CDATA) {
            return "CDATA($($Node.Value))"
        }
        ([System.Xml.XmlNodeType]::Comment) {
            return "COMMENT($($Node.Value))"
        }
        ([System.Xml.XmlNodeType]::ProcessingInstruction) {
            return "PI($($Node.Name):$($Node.Value))"
        }
        default {
            return ''
        }
    }
}

function Test-VbNextLocalPathUnderRoot {
    param(
        [Parameter(Mandatory = $true)][string]$CandidatePath,
        [Parameter(Mandatory = $true)][string]$RootDir
    )
    if ([string]::IsNullOrWhiteSpace($CandidatePath)) { return $false }
    if ($CandidatePath -notmatch '^[A-Za-z]:\\') { return $false }
    if ($CandidatePath -match '(^|[\\/])\.\.([\\/]|$)') { return $false }
    try {
        $fullCand = [System.IO.Path]::GetFullPath($CandidatePath)
        $fullRoot = [System.IO.Path]::GetFullPath($RootDir).TrimEnd('\') + '\'
        return $fullCand.StartsWith($fullRoot, [System.StringComparison]::OrdinalIgnoreCase)
    } catch {
        return $false
    }
}

function Test-VbNextAppInsightsCoreHostExclusion {
    param(
        [Parameter(Mandatory = $true)][string]$VsInstallPath,
        [Parameter(Mandatory = $true)][string]$HostVersion
    )
    $manifestPath = Join-Path $VsInstallPath 'Common7\IDE\Extensions\Microsoft\AppInsights\Core\extension.vsixmanifest'
    if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
        return [ordered]@{ valid = $false; reason = "Host AppInsights Core extension.vsixmanifest not found at '$manifestPath'." }
    }
    try {
        $hostMajor = [int]($HostVersion.Split('.')[0])
        $doc = Read-VbNextXmlDocumentStrict -Path $manifestPath
        $ns = New-Object System.Xml.XmlNamespaceManager($doc.NameTable)
        $ns.AddNamespace('v', 'http://schemas.microsoft.com/developer/vsx-schema/2011')
        $ident = $doc.SelectSingleNode('/v:PackageManifest/v:Metadata/v:Identity', $ns)
        $pkgId = $doc.SelectSingleNode('/v:PackageManifest/v:Metadata/v:PackageId', $ns)
        $inst = $doc.SelectSingleNode('/v:PackageManifest/v:Installation', $ns)
        $targets = $doc.SelectNodes('/v:PackageManifest/v:Installation/v:InstallationTarget', $ns)
        if ($null -eq $ident -or $null -eq $pkgId -or $null -eq $inst -or $null -eq $targets -or $targets.Count -eq 0) {
            return [ordered]@{ valid = $false; reason = 'Host AppInsights Core manifest is missing required metadata or installation targets.' }
        }
        if ([string]$ident.GetAttribute('Publisher') -ne 'Microsoft Corporation' -or
            [string]$pkgId.InnerText.Trim() -ne 'Microsoft.VisualStudio.ApplicationInsights' -or
            [string]$inst.GetAttribute('AllUsers') -ine 'true' -or
            [string]$inst.GetAttribute('SystemComponent') -ine 'true') {
            return [ordered]@{ valid = $false; reason = 'Host AppInsights Core manifest does not match expected Microsoft system component identity.' }
        }
        foreach ($t in $targets) {
            $verRange = [string]$t.GetAttribute('Version')
            if ($verRange -match '^[\[\(](\d+)\.\d+\s*,\s*(\d+)\.\d+\)$') {
                $upperExclMajor = [int]$Matches[2]
                if ($hostMajor -lt $upperExclMajor) {
                    return [ordered]@{ valid = $false; reason = "Host AppInsights Core target range '$verRange' includes live host major version $hostMajor." }
                }
            } elseif ($verRange -match '^[\[\(](\d+)\.\d+\s*,\s*(\d+)\.\d+\]$') {
                $upperInclMajor = [int]$Matches[2]
                if ($hostMajor -le $upperInclMajor) {
                    return [ordered]@{ valid = $false; reason = "Host AppInsights Core target range '$verRange' includes live host major version $hostMajor." }
                }
            } else {
                return [ordered]@{ valid = $false; reason = "Host AppInsights Core target range '$verRange' has unrecognized version format." }
            }
        }
        return [ordered]@{ valid = $true; reason = "Verified host system component Microsoft.VisualStudio.ApplicationInsights excludes VS $hostMajor." }
    } catch {
        return [ordered]@{ valid = $false; reason = "Failed to verify host AppInsights Core manifest: $($_.Exception.Message)" }
    }
}

function Get-VbNextDependentAssemblyMap {
    param([Parameter(Mandatory = $true)][System.Xml.XmlDocument]$Doc)
    $ns = New-Object System.Xml.XmlNamespaceManager($Doc.NameTable)
    $ns.AddNamespace('ab', 'urn:schemas-microsoft-com:asm.v1')
    $runtimes = $Doc.SelectNodes('/configuration/runtime')
    if ($null -eq $runtimes -or $runtimes.Count -ne 1) {
        throw 'Expected exactly one /configuration/runtime element.'
    }
    $abs = $runtimes[0].SelectNodes('ab:assemblyBinding', $ns)
    if ($null -eq $abs -or $abs.Count -ne 1) {
        throw 'Expected exactly one /configuration/runtime/assemblyBinding element.'
    }
    $map = [ordered]@{}
    foreach ($dep in $abs[0].SelectNodes('ab:dependentAssembly', $ns)) {
        if ($null -ne $dep.Attributes) {
            foreach ($a in $dep.Attributes) {
                if ($a.Name -eq 'xmlns' -or $a.Prefix -eq 'xmlns') { continue }
                throw "Unexpected attribute '$($a.Name)' on dependentAssembly."
            }
        }
        $ident = $null
        $redirects = [System.Collections.Generic.List[string]]::new()
        $codeBases = [System.Collections.Generic.List[object]]::new()
        foreach ($child in $dep.ChildNodes) {
            if ($child.NodeType -eq [System.Xml.XmlNodeType]::Whitespace -or
                $child.NodeType -eq [System.Xml.XmlNodeType]::SignificantWhitespace -or
                $child.NodeType -eq [System.Xml.XmlNodeType]::Comment) {
                continue
            }
            if ($child.NodeType -ne [System.Xml.XmlNodeType]::Element) {
                throw "Unexpected XML node type '$($child.NodeType)' inside dependentAssembly."
            }
            if ($child.NamespaceURI -ne 'urn:schemas-microsoft-com:asm.v1') {
                throw "Unexpected namespace '$($child.NamespaceURI)' on child '$($child.LocalName)' inside dependentAssembly."
            }
            switch ($child.LocalName) {
                'assemblyIdentity' {
                    if ($null -ne $ident) { throw 'Multiple assemblyIdentity elements inside dependentAssembly.' }
                    $ident = $child
                }
                'bindingRedirect' {
                    $redirects.Add((Get-VbNextCanonicalXmlString -Node $child))
                }
                'codeBase' {
                    $cbAttrNames = @()
                    foreach ($a in $child.Attributes) {
                        if ($a.Name -eq 'xmlns' -or $a.Prefix -eq 'xmlns') { continue }
                        $cbAttrNames += $a.Name
                    }
                    foreach ($an in $cbAttrNames) {
                        if ($an -ne 'version' -and $an -ne 'href') {
                            throw "Unexpected attribute '$an' on codeBase element."
                        }
                    }
                    if ($child.ChildNodes.Count -gt 0) {
                        throw 'Unexpected child nodes inside codeBase element.'
                    }
                    $codeBases.Add([ordered]@{
                        version   = [string]$child.GetAttribute('version')
                        href      = [string]$child.GetAttribute('href')
                        canonical = (Get-VbNextCanonicalXmlString -Node $child)
                    })
                }
                default {
                    throw "Unexpected element '$($child.LocalName)' inside dependentAssembly."
                }
            }
        }
        if ($null -eq $ident) { throw 'dependentAssembly missing assemblyIdentity.' }
        $name = [string]$ident.GetAttribute('name')
        if ([string]::IsNullOrWhiteSpace($name)) { throw 'assemblyIdentity missing name.' }
        $identAttrNames = @()
        if ($null -ne $ident.Attributes) {
            foreach ($ia in $ident.Attributes) {
                if ($ia.Name -eq 'xmlns' -or $ia.Prefix -eq 'xmlns') { continue }
                $identAttrNames += $ia.Name
            }
        }
        $key = Get-VbNextCanonicalXmlString -Node $ident
        if ($map.Contains($key)) {
            throw "Ambiguous duplicate dependentAssembly entry for '$name' ($key)."
        }
        $map[$key] = [ordered]@{
            key            = $key
            name           = $name
            publicKeyToken = [string]$ident.GetAttribute('publicKeyToken')
            culture        = [string]$ident.GetAttribute('culture')
            attrNames      = @($identAttrNames | Sort-Object)
            redirects      = @($redirects)
            codeBases      = @($codeBases)
        }
    }
    return $map
}

function Get-VbNextPkgdefCodeBaseRegistrations {
    param(
        [Parameter(Mandatory = $true)][string]$PkgdefPath,
        [Parameter(Mandatory = $true)][string]$PackageFolder
    )
    if (-not (Test-Path -LiteralPath $PkgdefPath -PathType Leaf)) {
        return [ordered]@{ valid = $false; reason = "Host pkgdef not found at '$PkgdefPath'."; entries = $null }
    }
    if (-not (Test-Path -LiteralPath $PackageFolder -PathType Container)) {
        return [ordered]@{ valid = $false; reason = "Host package folder not found at '$PackageFolder'."; entries = $null }
    }
    $fullPkgFolder = [System.IO.Path]::GetFullPath($PackageFolder).TrimEnd('\')
    $entries = [ordered]@{}
    $inCodeBaseSection = $false
    $currentSectionHeader = $null
    $currentFields = $null

    $flushSection = {
        if (-not $inCodeBaseSection) { return $null }
        $required = @('name', 'publicKeyToken', 'culture', 'version', 'codeBase')
        foreach ($rk in $required) {
            if (-not $currentFields.Contains($rk) -or [string]::IsNullOrWhiteSpace([string]$currentFields[$rk])) {
                return "Malformed pkgdef codeBase section '$currentSectionHeader' in '$PkgdefPath': missing required field '$rk'."
            }
        }
        $rawCb = [string]$currentFields['codeBase']
        if ($rawCb -notmatch '^\$PackageFolder\$\\(.+)$') {
            return "Unsupported pkgdef codeBase path '$rawCb' in '$PkgdefPath' (must be rooted at PackageFolder)."
        }
        $relPath = $Matches[1]
        if ($relPath -match '(^|[\\/])\.\.([\\/]|$)') {
            return "Unsupported traversal in pkgdef codeBase path '$rawCb' in '$PkgdefPath'."
        }
        $resolvedHref = [System.IO.Path]::GetFullPath((Join-Path $fullPkgFolder $relPath))
        if (-not (Test-VbNextLocalPathUnderRoot -CandidatePath $resolvedHref -RootDir $fullPkgFolder)) {
            return "Resolved pkgdef codeBase path '$resolvedHref' escapes package folder '$fullPkgFolder'."
        }
        $asmName = [string]$currentFields['name']
        $pkt = ([string]$currentFields['publicKeyToken']).ToLowerInvariant()
        $cult = ([string]$currentFields['culture']).ToLowerInvariant()
        $ver = [string]$currentFields['version']
        $idKey = "$asmName|$pkt|$cult"
        if ($entries.Contains($idKey)) {
            return "Ambiguous duplicate pkgdef codeBase registration for '$asmName' ($idKey) in '$PkgdefPath'."
        }
        $entries[$idKey] = [ordered]@{
            idKey          = $idKey
            name           = $asmName
            publicKeyToken = $pkt
            culture        = $cult
            version        = $ver
            href           = $resolvedHref
            section        = $currentSectionHeader
        }
        return $null
    }

    try {
        $rawLines = [System.IO.File]::ReadAllLines($PkgdefPath)
        foreach ($rawLine in $rawLines) {
            $trimmed = $rawLine.Trim()
            if ([string]::IsNullOrEmpty($trimmed) -or $trimmed.StartsWith(';') -or $trimmed.StartsWith('//')) {
                continue
            }
            if ($trimmed.StartsWith('[') -and $trimmed.EndsWith(']')) {
                $err = & $flushSection
                if ($null -ne $err) {
                    return [ordered]@{ valid = $false; reason = $err; entries = $null }
                }
                if ($trimmed -imatch '^\[(?:\$RootKey\$)\\RuntimeConfiguration\\dependentAssembly\\codeBase\\[^\]\r\n]+\]$') {
                    $inCodeBaseSection = $true
                    $currentSectionHeader = $trimmed
                    $currentFields = [ordered]@{}
                } else {
                    $inCodeBaseSection = $false
                    $currentSectionHeader = $null
                    $currentFields = $null
                }
                continue
            }
            if ($inCodeBaseSection) {
                if ($trimmed -match '^"([^"]+)"\s*=\s*"([^"]*)"$') {
                    $fk = $Matches[1]
                    $fv = $Matches[2]
                    if ($currentFields.Contains($fk)) {
                        return [ordered]@{ valid = $false; reason = "Duplicate field '$fk' in pkgdef section '$currentSectionHeader' of '$PkgdefPath'."; entries = $null }
                    }
                    $currentFields[$fk] = $fv
                } else {
                    return [ordered]@{ valid = $false; reason = "Unrecognized line '$trimmed' inside pkgdef codeBase section '$currentSectionHeader' of '$PkgdefPath'."; entries = $null }
                }
            }
        }
        $err = & $flushSection
        if ($null -ne $err) {
            return [ordered]@{ valid = $false; reason = $err; entries = $null }
        }
    } catch {
        return [ordered]@{ valid = $false; reason = "Failed to parse host pkgdef '$PkgdefPath': $($_.Exception.Message)"; entries = $null }
    }

    if ($entries.Count -eq 0) {
        return [ordered]@{ valid = $false; reason = "No RuntimeConfiguration dependentAssembly codeBase registrations found in '$PkgdefPath'."; entries = $null }
    }
    return [ordered]@{ valid = $true; reason = "Parsed $($entries.Count) codeBase registrations from '$PkgdefPath'."; entries = $entries }
}

function Test-VbNextSafeMergedConfigTransition {
    param(
        [Parameter(Mandatory = $true)][string]$BaselineConfigPath,
        [Parameter(Mandatory = $true)][string]$CurrentConfigPath,
        [Parameter(Mandatory = $true)][string]$ExpectedBaselineSha256,
        [Parameter(Mandatory = $true)][string]$ExpectedCurrentSha256,
        [Parameter(Mandatory = $true)][string]$VsInstallPath,
        [Parameter(Mandatory = $true)][string]$HostVersion
    )
    if (-not (Test-Path -LiteralPath $BaselineConfigPath -PathType Leaf)) {
        return [ordered]@{ valid = $false; reason = "Baseline merged config snapshot missing at '$BaselineConfigPath'." }
    }
    $actualBaseSha = (Get-FileHash -LiteralPath $BaselineConfigPath -Algorithm SHA256).Hash
    if ($actualBaseSha -ine $ExpectedBaselineSha256) {
        return [ordered]@{ valid = $false; reason = "Baseline merged config snapshot SHA-256 '$actualBaseSha' does not match recorded '$ExpectedBaselineSha256'." }
    }
    if (-not (Test-Path -LiteralPath $CurrentConfigPath -PathType Leaf)) {
        return [ordered]@{ valid = $false; reason = "Current merged config missing at '$CurrentConfigPath'." }
    }
    $actualCurSha = (Get-FileHash -LiteralPath $CurrentConfigPath -Algorithm SHA256).Hash
    if ($actualCurSha -ine $ExpectedCurrentSha256) {
        return [ordered]@{ valid = $false; reason = "Current merged config SHA-256 '$actualCurSha' changed during validation." }
    }

    try {
        $baseDoc = Read-VbNextXmlDocumentStrict -Path $BaselineConfigPath
        $curDoc  = Read-VbNextXmlDocumentStrict -Path $CurrentConfigPath
    } catch {
        return [ordered]@{ valid = $false; reason = "Merged config XML parse failed: $($_.Exception.Message)" }
    }

    if ($null -eq $baseDoc.DocumentElement -or $baseDoc.DocumentElement.Name -ne 'configuration' -or
        $null -eq $curDoc.DocumentElement -or $curDoc.DocumentElement.Name -ne 'configuration') {
        return [ordered]@{ valid = $false; reason = 'Merged config root element is not <configuration>.' }
    }

    $baseOuter = Get-VbNextCanonicalXmlString -Node $baseDoc.DocumentElement -SkipDependentAssembly
    $curOuter  = Get-VbNextCanonicalXmlString -Node $curDoc.DocumentElement -SkipDependentAssembly
    if ($baseOuter -cne $curOuter) {
        return [ordered]@{ valid = $false; reason = 'Unauthorized configuration change outside runtime/assemblyBinding/dependentAssembly.' }
    }

    try {
        $baseMap = Get-VbNextDependentAssemblyMap -Doc $baseDoc
        $curMap  = Get-VbNextDependentAssemblyMap -Doc $curDoc
    } catch {
        return [ordered]@{ valid = $false; reason = "DependentAssembly validation error: $($_.Exception.Message)" }
    }

    foreach ($k in $curMap.Keys) {
        if (-not $baseMap.Contains($k)) {
            return [ordered]@{ valid = $false; reason = "Unexpected dependentAssembly addition for '$($curMap[$k].name)'." }
        }
    }

    $hostExcl = Test-VbNextAppInsightsCoreHostExclusion -VsInstallPath $VsInstallPath -HostVersion $HostVersion
    if (-not $hostExcl.valid) {
        return [ordered]@{ valid = $false; reason = $hostExcl.reason }
    }

    $appInsightsRoot = Join-Path $VsInstallPath 'Common7\IDE\Extensions\Microsoft\AppInsights\Core'
    $upgradeAssistRoot = Join-Path $VsInstallPath 'Common7\IDE\Extensions\Microsoft\UpgradeAssistant'
    $aiPkgdefPath = Join-Path $appInsightsRoot 'Microsoft.VisualStudio.ApplicationInsights.pkgdef'
    $uaPkgdefPath = Join-Path $upgradeAssistRoot 'Microsoft.UpgradeAssistant.VS.pkgdef'

    $aiRegsRes = Get-VbNextPkgdefCodeBaseRegistrations -PkgdefPath $aiPkgdefPath -PackageFolder $appInsightsRoot
    if (-not $aiRegsRes.valid) {
        return [ordered]@{ valid = $false; reason = "Cannot verify excluded AppInsights Core pkgdef registrations: $($aiRegsRes.reason)" }
    }
    $uaRegsRes = Get-VbNextPkgdefCodeBaseRegistrations -PkgdefPath $uaPkgdefPath -PackageFolder $upgradeAssistRoot
    if (-not $uaRegsRes.valid) {
        return [ordered]@{ valid = $false; reason = "Cannot verify UpgradeAssistant pkgdef registrations: $($uaRegsRes.reason)" }
    }
    $aiRegs = $aiRegsRes.entries
    $uaRegs = $uaRegsRes.entries

    $protectedAsmPattern = '^(Microsoft\.CodeAnalysis|VbNext|DarkMatter|Microsoft\.VisualBasic)'
    $expectedIdentAttrs = 'culture|name|publicKeyToken'

    $removed = [System.Collections.Generic.List[string]]::new()
    $rehomed = [System.Collections.Generic.List[string]]::new()

    foreach ($k in $baseMap.Keys) {
        $bEntry = $baseMap[$k]
        if (-not $curMap.Contains($k)) {
            if ($bEntry.redirects.Count -ne 0 -or $bEntry.codeBases.Count -ne 1) {
                return [ordered]@{ valid = $false; reason = "Unauthorized dependentAssembly removal for '$($bEntry.name)' (must be single codeBase with zero bindingRedirects)." }
            }
            if ($bEntry.name -match $protectedAsmPattern) {
                return [ordered]@{ valid = $false; reason = "Unauthorized removal of protected assembly '$($bEntry.name)'." }
            }
            if (($bEntry.attrNames -join '|') -cne $expectedIdentAttrs -or
                [string]::IsNullOrWhiteSpace($bEntry.publicKeyToken) -or
                [string]::IsNullOrWhiteSpace($bEntry.culture)) {
                return [ordered]@{ valid = $false; reason = "Unauthorized dependentAssembly removal for '$($bEntry.name)' (assemblyIdentity attributes must be exact name, publicKeyToken, culture)." }
            }
            $bHref = [string]$bEntry.codeBases[0].href
            if (-not (Test-VbNextLocalPathUnderRoot -CandidatePath $bHref -RootDir $appInsightsRoot)) {
                return [ordered]@{ valid = $false; reason = "Unauthorized dependentAssembly removal for '$($bEntry.name)' (href '$bHref' is outside host AppInsights\Core)." }
            }
            $idKey = "$($bEntry.name)|$($bEntry.publicKeyToken.ToLowerInvariant())|$($bEntry.culture.ToLowerInvariant())"
            if (-not $aiRegs.Contains($idKey)) {
                return [ordered]@{ valid = $false; reason = "Unauthorized dependentAssembly removal for '$($bEntry.name)' (assembly identity '$idKey' is not registered in host AppInsights\Core pkgdef)." }
            }
            if ($uaRegs.Contains($idKey)) {
                return [ordered]@{ valid = $false; reason = "Unauthorized dependentAssembly removal for '$($bEntry.name)' (assembly '$idKey' is registered in host UpgradeAssistant pkgdef; expected rehome rather than removal)." }
            }
            $aiReg = $aiRegs[$idKey]
            $bFullHref = [System.IO.Path]::GetFullPath($bHref)
            if ($bEntry.codeBases[0].version -cne $aiReg.version -or $bFullHref -ine $aiReg.href) {
                return [ordered]@{ valid = $false; reason = "Unauthorized dependentAssembly removal for '$($bEntry.name)' (baseline codeBase '$($bEntry.codeBases[0].version)'/'$bFullHref' does not match host AppInsights\Core pkgdef registration '$($aiReg.version)'/'$($aiReg.href)')." }
            }
            $removed.Add("$($bEntry.name)@$($bEntry.codeBases[0].version)")
            continue
        }

        $cEntry = $curMap[$k]
        if (($bEntry.redirects -join '|') -cne ($cEntry.redirects -join '|')) {
            return [ordered]@{ valid = $false; reason = "Unauthorized bindingRedirect change for '$($bEntry.name)'." }
        }

        $bCbCanon = ($bEntry.codeBases | ForEach-Object { $_.canonical }) -join '|'
        $cCbCanon = ($cEntry.codeBases | ForEach-Object { $_.canonical }) -join '|'
        if ($bCbCanon -ceq $cCbCanon) {
            continue
        }

        if ($bEntry.redirects.Count -ne 0 -or $bEntry.codeBases.Count -ne 1 -or $cEntry.codeBases.Count -ne 1) {
            return [ordered]@{ valid = $false; reason = "Unauthorized codeBase structure change for '$($bEntry.name)'." }
        }
        if ($bEntry.name -match $protectedAsmPattern) {
            return [ordered]@{ valid = $false; reason = "Unauthorized codeBase change for protected assembly '$($bEntry.name)'." }
        }
        if (($bEntry.attrNames -join '|') -cne $expectedIdentAttrs -or
            ($cEntry.attrNames -join '|') -cne $expectedIdentAttrs -or
            [string]::IsNullOrWhiteSpace($bEntry.publicKeyToken) -or
            [string]::IsNullOrWhiteSpace($bEntry.culture)) {
            return [ordered]@{ valid = $false; reason = "Unauthorized codeBase change for '$($bEntry.name)' (assemblyIdentity attributes must be exact name, publicKeyToken, culture)." }
        }
        $bCb = $bEntry.codeBases[0]
        $cCb = $cEntry.codeBases[0]
        if ($bCb.version -cne $cCb.version) {
            return [ordered]@{ valid = $false; reason = "Unauthorized codeBase version change for '$($bEntry.name)' ('$($bCb.version)' -> '$($cCb.version)')." }
        }
        $bLeaf = Split-Path -Leaf $bCb.href
        $cLeaf = Split-Path -Leaf $cCb.href
        if ($bLeaf -ine $cLeaf -or -not $cLeaf.EndsWith('.dll', [System.StringComparison]::OrdinalIgnoreCase)) {
            return [ordered]@{ valid = $false; reason = "Unauthorized codeBase target filename change for '$($bEntry.name)' ('$bLeaf' -> '$cLeaf')." }
        }
        if (-not (Test-VbNextLocalPathUnderRoot -CandidatePath $bCb.href -RootDir $appInsightsRoot)) {
            return [ordered]@{ valid = $false; reason = "Unauthorized codeBase change for '$($bEntry.name)' (baseline href '$($bCb.href)' is outside host AppInsights\Core)." }
        }
        if (-not (Test-VbNextLocalPathUnderRoot -CandidatePath $cCb.href -RootDir $upgradeAssistRoot)) {
            return [ordered]@{ valid = $false; reason = "Unauthorized codeBase change for '$($bEntry.name)' (target href '$($cCb.href)' is outside host UpgradeAssistant)." }
        }
        if (-not (Test-Path -LiteralPath $cCb.href -PathType Leaf)) {
            return [ordered]@{ valid = $false; reason = "Unauthorized codeBase change for '$($bEntry.name)' (target DLL '$($cCb.href)' does not exist on host)." }
        }
        $idKey = "$($bEntry.name)|$($bEntry.publicKeyToken.ToLowerInvariant())|$($bEntry.culture.ToLowerInvariant())"
        if (-not $aiRegs.Contains($idKey)) {
            return [ordered]@{ valid = $false; reason = "Unauthorized codeBase rehome for '$($bEntry.name)' (baseline assembly identity '$idKey' is not registered in host AppInsights\Core pkgdef)." }
        }
        if (-not $uaRegs.Contains($idKey)) {
            return [ordered]@{ valid = $false; reason = "Unauthorized codeBase rehome for '$($bEntry.name)' (target assembly identity '$idKey' is not registered in host UpgradeAssistant pkgdef)." }
        }
        $aiReg = $aiRegs[$idKey]
        $uaReg = $uaRegs[$idKey]
        $bFullHref = [System.IO.Path]::GetFullPath($bCb.href)
        $cFullHref = [System.IO.Path]::GetFullPath($cCb.href)
        if ($bCb.version -cne $aiReg.version -or $bFullHref -ine $aiReg.href) {
            return [ordered]@{ valid = $false; reason = "Unauthorized codeBase rehome for '$($bEntry.name)' (baseline codeBase '$($bCb.version)'/'$bFullHref' does not match host AppInsights\Core pkgdef registration '$($aiReg.version)'/'$($aiReg.href)')." }
        }
        if ($cCb.version -cne $uaReg.version -or $cFullHref -ine $uaReg.href) {
            return [ordered]@{ valid = $false; reason = "Unauthorized codeBase rehome for '$($bEntry.name)' (target codeBase '$($cCb.version)'/'$cFullHref' does not match host UpgradeAssistant pkgdef registration '$($uaReg.version)'/'$($uaReg.href)')." }
        }
        $rehomed.Add("$($bEntry.name)@$($cCb.version)->UpgradeAssistant")
    }

    if ($removed.Count -eq 0 -and $rehomed.Count -eq 0) {
        return [ordered]@{ valid = $false; reason = 'Merged config digest changed with no characterized semantic transition (unexplained non-semantic or whitespace/encoding modification).' }
    }

    $summary = "AppInsightsCoreFirstStartExclusion(removed=$($removed.Count):[$($removed -join ',')];rehomed=$($rehomed.Count):[$($rehomed -join ',')])"
    return [ordered]@{
        valid   = $true
        reason  = "$($hostExcl.reason) Verified against host AppInsights\Core ($($aiRegs.Count) regs) and UpgradeAssistant ($($uaRegs.Count) regs) pkgdefs."
        removed = @($removed)
        rehomed = @($rehomed)
        summary = $summary
    }
}
function Invoke-VbNextValidatedMergedConfigRebind {
    param(
        [Parameter(Mandatory = $true)]$Paths,
        [Parameter(Mandatory = $true)]$VsInstance,
        [Parameter(Mandatory = $true)]$State,
        [Parameter(Mandatory = $true)]$Pin,
        [Parameter(Mandatory = $true)][string]$VsixVersion,
        [Parameter(Mandatory = $true)][string]$InstalledExtensionsDigest,
        [Parameter(Mandatory = $true)][string]$LiveMergedConfigSha256,
        [switch]$DryRun
    )
    $prevSha = [string]$State.hostCompatScan.mergedConfigSha256
    $transition = Test-VbNextSafeMergedConfigTransition -BaselineConfigPath $Paths.baselineMergedConfigPath -CurrentConfigPath $Paths.mergedConfig -ExpectedBaselineSha256 $prevSha -ExpectedCurrentSha256 $LiveMergedConfigSha256 -VsInstallPath $VsInstance.installationPath -HostVersion $VsInstance.installationVersion

    if (-not $transition.valid) {
        throw "[HOSTCOMPATSCAN_BINDING_MISMATCH] Recorded HostCompatScan is not bound to current host identity ($($VsInstance.instanceId)), version ($($VsInstance.installationVersion)), VSIX version ($VsixVersion), installed inventory ($InstalledExtensionsDigest), and merged config ($LiveMergedConfigSha256). Rebind rejected: $($transition.reason)"
    }

    $runId = [Guid]::NewGuid().ToString('N')
    $tmpScanTxt  = Join-Path $Paths.stateRoot "hostcompat-scan.rebind.$runId.txt"
    $tmpScanJson = Join-Path $Paths.stateRoot "hostcompat-scan.rebind.$runId.json"
    $tmpBaseline = "$($Paths.baselineMergedConfigPath).tmp.$runId"
    $tmpState    = "$($Paths.stateFilePath).tmp.$runId"
    $tmpPin      = "$($Paths.pinFilePath).tmp.$runId"
    $commitStarted = $false

    try {
        $freshScan = Invoke-VbNextHostCompatScan -ScanExePath $Paths.hostCompatScanExe -VsInstallPath $VsInstance.installationPath -DmsTargetDir $Paths.dmsTarget -MergedConfigPath $Paths.mergedConfig -OutTxtPath $tmpScanTxt -OutJsonPath $tmpScanJson -HostInstanceId $VsInstance.instanceId -HostVersion $VsInstance.installationVersion -InternalVsixVersion $VsixVersion -InstalledExtensionsDigest $InstalledExtensionsDigest

        $normLivePath = [System.IO.Path]::GetFullPath($VsInstance.installationPath).TrimEnd('\')
        if ([int]$freshScan.blocking -ne 0 -or
            [string]$freshScan.hostInstanceId -ine $VsInstance.instanceId -or
            [string]$freshScan.hostVersion -ne $VsInstance.installationVersion -or
            [string]$freshScan.hostInstallationPath -ine $normLivePath -or
            [string]$freshScan.internalVsixVersion -ne $VsixVersion -or
            [string]$freshScan.installedExtensionsDigest -ne $InstalledExtensionsDigest -or
            [string]$freshScan.mergedConfigSha256 -ine $LiveMergedConfigSha256) {
            throw "[HOSTCOMPATSCAN_REBIND_FAILED] Fresh HostCompatScan did not produce a clean, consistently bound result for merged config '$LiveMergedConfigSha256'."
        }

        if ($DryRun) {
            return [ordered]@{
                rebound         = $false
                dryRunValidated = $true
                transition      = $transition
                scanSummary     = $freshScan
            }
        }

        $finalScanTxt  = Join-Path $Paths.stateRoot 'hostcompat-scan.txt'
        $finalScanJson = Join-Path $Paths.stateRoot 'hostcompat-scan.json'
        $freshScan.textPath = $finalScanTxt
        $freshScan.jsonPath = $finalScanJson

        Copy-Item -LiteralPath $Paths.mergedConfig -Destination $tmpBaseline -Force
        $stagedBaseSha = (Get-FileHash -LiteralPath $tmpBaseline -Algorithm SHA256).Hash
        if ($stagedBaseSha -ine $LiveMergedConfigSha256) {
            throw "[HOSTCOMPATSCAN_REBIND_FAILED] Staged baseline config SHA-256 '$stagedBaseSha' does not match validated merged config '$LiveMergedConfigSha256'."
        }

        $nowUtc = (Get-Date).ToUniversalTime().ToString('o')
        $newState = ($State | ConvertTo-Json -Depth 12) | ConvertFrom-Json
        $newState.hostCompatScan = $freshScan
        $rebindRecord = [ordered]@{
            reboundAtUtc               = $nowUtc
            previousMergedConfigSha256 = $prevSha
            newMergedConfigSha256      = $LiveMergedConfigSha256
            transitionSummary          = $transition.summary
            hostCompatBlocking         = [int]$freshScan.blocking
        }
        $hist = [System.Collections.Generic.List[object]]::new()
        if ($newState.PSObject.Properties.Name -contains 'configRebindHistory' -and $null -ne $newState.configRebindHistory) {
            foreach ($h in @($newState.configRebindHistory)) { $hist.Add($h) }
        }
        $hist.Add($rebindRecord)
        if ($newState.PSObject.Properties.Name -contains 'configRebindHistory') {
            $newState.configRebindHistory = @($hist)
        } else {
            $newState | Add-Member -MemberType NoteProperty -Name 'configRebindHistory' -Value @($hist)
        }

        $newPin = ($Pin | ConvertTo-Json -Depth 12) | ConvertFrom-Json
        $newPin | Add-Member -MemberType NoteProperty -Name 'hostCompatScanBlocking' -Value ([int]$freshScan.blocking) -Force
        $newPin | Add-Member -MemberType NoteProperty -Name 'updatedUtc' -Value $nowUtc -Force
        $newPin | Add-Member -MemberType NoteProperty -Name 'mergedConfigSha256' -Value $LiveMergedConfigSha256 -Force

        $crlf = [string]([char]13) + [string]([char]10)
        $lf = [string]([char]10)
        [System.IO.File]::WriteAllText($tmpState, ((($newState | ConvertTo-Json -Depth 12) -replace $crlf, $lf) + $lf), $script:VbNextUtf8NoBom)
        [System.IO.File]::WriteAllText($tmpPin, ((($newPin | ConvertTo-Json -Depth 12) -replace $crlf, $lf) + $lf), $script:VbNextUtf8NoBom)

        Invoke-VbNextInternalTestFaultHook -Stage 'LauncherRebindBeforeCommit' -StateRoot $Paths.stateRoot

        Write-VbNextJsonFile -Path $Paths.rebindPendingPath -Object ([ordered]@{
            startedAtUtc               = $nowUtc
            previousMergedConfigSha256 = $prevSha
            targetMergedConfigSha256   = $LiveMergedConfigSha256
            transitionSummary          = $transition.summary
        })
        $commitStarted = $true

        if (Test-Path -LiteralPath $Paths.baselineMergedConfigPath -PathType Leaf) { Remove-Item -LiteralPath $Paths.baselineMergedConfigPath -Force }
        Move-Item -LiteralPath $tmpBaseline -Destination $Paths.baselineMergedConfigPath -Force

        if (Test-Path -LiteralPath $finalScanTxt -PathType Leaf) { Remove-Item -LiteralPath $finalScanTxt -Force }
        Move-Item -LiteralPath $tmpScanTxt -Destination $finalScanTxt -Force

        if (Test-Path -LiteralPath $finalScanJson -PathType Leaf) { Remove-Item -LiteralPath $finalScanJson -Force }
        Move-Item -LiteralPath $tmpScanJson -Destination $finalScanJson -Force

        if (Test-Path -LiteralPath $Paths.stateFilePath -PathType Leaf) { Remove-Item -LiteralPath $Paths.stateFilePath -Force }
        Move-Item -LiteralPath $tmpState -Destination $Paths.stateFilePath -Force

        Invoke-VbNextInternalTestFaultHook -Stage 'LauncherRebindMidCommit' -StateRoot $Paths.stateRoot

        if (Test-Path -LiteralPath $Paths.pinFilePath -PathType Leaf) { Remove-Item -LiteralPath $Paths.pinFilePath -Force }
        Move-Item -LiteralPath $tmpPin -Destination $Paths.pinFilePath -Force

        if (Test-Path -LiteralPath $Paths.rebindPendingPath -PathType Leaf) {
            Remove-Item -LiteralPath $Paths.rebindPendingPath -Force
        }

        return [ordered]@{
            rebound         = $true
            dryRunValidated = $false
            transition      = $transition
            scanSummary     = $freshScan
        }
    } catch {
        foreach ($f in @($tmpScanTxt, $tmpScanJson, $tmpBaseline, $tmpState, $tmpPin)) {
            if (Test-Path -LiteralPath $f -PathType Leaf) {
                Remove-Item -LiteralPath $f -Force -ErrorAction SilentlyContinue
            }
        }
        if (-not $commitStarted -and (Test-Path -LiteralPath $Paths.rebindPendingPath -PathType Leaf)) {
            Remove-Item -LiteralPath $Paths.rebindPendingPath -Force -ErrorAction SilentlyContinue
        }
        throw
    } finally {
        if ($DryRun) {
            foreach ($f in @($tmpScanTxt, $tmpScanJson)) {
                if (Test-Path -LiteralPath $f -PathType Leaf) {
                    Remove-Item -LiteralPath $f -Force -ErrorAction SilentlyContinue
                }
            }
        }
    }
}
