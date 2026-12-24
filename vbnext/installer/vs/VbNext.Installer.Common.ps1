<#
.SYNOPSIS
    Shared internal infrastructure for the self-contained VB.Next Visual Studio public
    installer, launcher, rollback, and uninstall scripts (IDE-4 Stage 4).
#>

Set-StrictMode -Version Latest

$script:VbNextUtf8NoBom = [System.Text.UTF8Encoding]::new($false)
$script:VbNextSupportedVsVersions = @('18.13.12503.80')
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
        rollbackDir         = Join-Path $StateRoot 'rollback'
        prevSnapshotDir     = Join-Path $StateRoot 'rollback\previous-verified'
        toolsDir            = Join-Path $StateRoot 'tools\HostCompatScan'
        hostCompatScanExe   = Join-Path $StateRoot 'tools\HostCompatScan\HostCompatScan.exe'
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
        [Parameter(Mandatory = $true)][string]$OutJsonPath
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
    $summary = [ordered]@{
        blocking        = [int]$scanObj.blocking
        boundedRazor    = [int]$scanObj.boundedRazor
        outsideScanRoot = [int]$scanObj.outsideScanRoot
        outOfProcess    = [int]$scanObj.outOfProcess
        advisory        = [int]$scanObj.advisory
        findingCount    = [int]$scanObj.findingCount
        jsonPath        = $OutJsonPath
        textPath        = $OutTxtPath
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
    $cfgPath = $env:VBNEXT_INTERNAL_TEST_FAULT_CONFIG
    if ([string]::IsNullOrWhiteSpace($cfgPath)) { return }
    if (-not (Test-Path -LiteralPath $cfgPath -PathType Leaf)) { return }
    $normCfg = [System.IO.Path]::GetFullPath($cfgPath)
    $normState = [System.IO.Path]::GetFullPath($StateRoot).TrimEnd('\') + '\'
    if (-not $normCfg.StartsWith($normState, [System.StringComparison]::OrdinalIgnoreCase)) {
        return
    }
    try {
        $cfg = Get-Content -LiteralPath $normCfg -Raw | ConvertFrom-Json
    } catch {
        return
    }
    if ($cfg.testHarness -ne 'Test-VbNextVsInstaller') { return }
    if ([string]$cfg.stage -ne $Stage) { return }
    if ($cfg.PSObject.Properties.Name -contains 'oneShot' -and $cfg.oneShot -eq $true) {
        Remove-Item -LiteralPath $normCfg -Force -ErrorAction SilentlyContinue
    }
    $token = if (-not [string]::IsNullOrWhiteSpace([string]$cfg.token)) { [string]$cfg.token } else { '[SIMULATED_FAILURE]' }
    $msg = if (-not [string]::IsNullOrWhiteSpace([string]$cfg.message)) { [string]$cfg.message } else { "Isolated test fault injected at stage '$Stage'." }
    throw "$token $msg"
}
