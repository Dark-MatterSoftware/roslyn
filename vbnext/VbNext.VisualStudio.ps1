<#
    Shared helpers for the Vb.Next experimental Visual Studio scripts. Dot-source this file; it runs nothing itself.

    Host profiles. Every script names a host profile (Stable or Insiders). A profile fixes the channel, the
    prerelease flag, the major version, and the one experimental root suffix that profile may use. The exact
    machine identity (instance ID, installation path, product ID, installation version) is never chosen here: it is
    passed explicitly by the caller (deployment) or read from the machine-local host pin (launch). Resolution
    accepts exactly one instance with exactly that identity and otherwise throws. There is no fallback to another
    instance, no "newest version" selection, and no fallback from Stable to Insiders.

    Host pins. A pin is a machine-local JSON record (default %LOCALAPPDATA%\VbNext\hosts\<instance id><suffix>.pin.json,
    never in the repository) that ties one experimental deployment to one exact host identity. A missing, malformed,
    incomplete, or mismatched pin fails closed. Pins are written atomically. Verification states, in order:
      Unverified          written by a deployment;
      StaticChecked       set only by Test-VbNextHostCompatibility.ps1 when its static scan has no blocking finding;
      DiagnosticLaunched  set when a verification or diagnostic launch is attempted on the matching identity;
      OwnerSmokeAccepted  set only by Set-VbNextHostOwnerSmokeAccepted with explicit owner acceptance evidence.
    Ordinary launches require OwnerSmokeAccepted and an exact match of the current host and deployment identity.

    The read-only helpers run vswhere and read files; they change no Visual Studio instance, hive, or environment
    variable. Only Write-VbNextPin and the functions that call it write, and only below the host state root.
#>

$script:VbNextVisualStudioMajorVersion = 18
$script:VbNextPinSchemaVersion = 1
$script:VbNextVerificationStates = @('Unverified', 'StaticChecked', 'DiagnosticLaunched', 'OwnerSmokeAccepted')
$script:VbNextMinimumReasonLength = 20

$script:VbNextHostProfiles = [ordered]@{
    Stable = [pscustomobject]@{
        Name                           = 'Stable'
        ChannelId                      = 'VisualStudio.18.Release'
        IsPrerelease                   = $false
        MajorVersion                   = 18
        RootSuffix                     = 'VbNextStable'
        KnownIncompatibleVersionPattern = $null
        KnownIncompatibleReason        = $null
    }
    Insiders = [pscustomobject]@{
        Name                           = 'Insiders'
        ChannelId                      = 'VisualStudio.18.Preview'
        IsPrerelease                   = $true
        MajorVersion                   = 18
        RootSuffix                     = 'RoslynDev'
        KnownIncompatibleVersionPattern = '^18\.14\.'
        KnownIncompatibleReason        = 'Insiders 18.14 ships Roslyn 5.14, whose managed project system needs the ExternalAccess.ProjectSystem contracts (upstream e5a98139) that the Roslyn 5.13-based Vb.Next deployment lacks (IDE-3C finding A1, work item FC-18.14).'
    }
}

# Files whose identity defines the host for a pin, relative to the installation root.
$script:VbNextHostRoslynFiles = @(
    'Common7\IDE\CommonExtensions\Microsoft\VBCSharp\LanguageServices\Microsoft.CodeAnalysis.dll',
    'Common7\IDE\CommonExtensions\Microsoft\VBCSharp\LanguageServices\Microsoft.CodeAnalysis.VisualBasic.dll',
    'Common7\IDE\CommonExtensions\Microsoft\VBCSharp\LanguageServices\Microsoft.CodeAnalysis.Workspaces.dll',
    'Common7\IDE\CommonExtensions\Microsoft\VBCSharp\LanguageServices\Microsoft.VisualStudio.LanguageServices.dll',
    'Common7\IDE\CommonExtensions\Microsoft\VBCSharp\LanguageServices\Microsoft.VisualStudio.LanguageServices.ExternalAccess.dll',
    'MSBuild\Current\Bin\Roslyn\Microsoft.CodeAnalysis.dll',
    'MSBuild\Current\Bin\Roslyn\Microsoft.CodeAnalysis.VisualBasic.dll')
$script:VbNextHostProjectSystemFiles = @(
    'Common7\IDE\Extensions\Microsoft\ManagedProjectSystem\Microsoft.VisualStudio.ProjectSystem.Managed.VS.dll',
    'Common7\IDE\Extensions\Microsoft\ManagedProjectSystem\Microsoft.VisualStudio.ProjectSystem.Managed.dll')
$script:VbNextHostConfigurationFile = 'Common7\IDE\devenv.exe.config'

# Deployed components recorded in a pin, by extension folder (relative to Extensions\Microsoft) and file name.
$script:VbNextDeployedComponents = @(
    @{ Role = 'compiler';            Extension = 'Roslyn Compilers';             File = 'vbc.exe' },
    @{ Role = 'compiler';            Extension = 'Roslyn Compilers';             File = 'csc.exe' },
    @{ Role = 'compiler';            Extension = 'Roslyn Compilers';             File = 'Microsoft.CodeAnalysis.dll' },
    @{ Role = 'compiler';            Extension = 'Roslyn Compilers';             File = 'Microsoft.CodeAnalysis.VisualBasic.dll' },
    @{ Role = 'compiler';            Extension = 'Roslyn Compilers';             File = 'Microsoft.CodeAnalysis.CSharp.dll' },
    @{ Role = 'workspace';           Extension = 'Roslyn Language Services';     File = 'Microsoft.CodeAnalysis.Workspaces.dll' },
    @{ Role = 'workspace';           Extension = 'Roslyn Language Services';     File = 'Microsoft.CodeAnalysis.VisualBasic.Workspaces.dll' },
    @{ Role = 'languageService';     Extension = 'Roslyn Language Services';     File = 'Microsoft.VisualStudio.LanguageServices.dll' },
    @{ Role = 'languageService';     Extension = 'Roslyn Language Services';     File = 'Microsoft.VisualStudio.LanguageServices.VisualBasic.dll' },
    @{ Role = 'expressionEvaluator'; Extension = 'Roslyn Expression Evaluators'; File = 'Microsoft.CodeAnalysis.ExpressionEvaluator.ExpressionCompiler.dll' },
    @{ Role = 'expressionEvaluator'; Extension = 'Roslyn Expression Evaluators'; File = 'Microsoft.CodeAnalysis.VisualBasic.ExpressionEvaluator.ExpressionCompiler.dll' },
    @{ Role = 'expressionEvaluator'; Extension = 'Roslyn Expression Evaluators'; File = 'Microsoft.CodeAnalysis.VisualBasic.ExpressionEvaluator.ResultProvider.dll' })

function ConvertTo-VbNextNormalizedPath([string]$Path) {
    return [System.IO.Path]::GetFullPath($Path).TrimEnd('\', '/')
}

function Get-VbNextVisualStudioInstances {
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (-not (Test-Path $vswhere)) {
        throw "vswhere.exe was not found at '$vswhere'. Install the Visual Studio Installer."
    }

    $json = & $vswhere -all -prerelease -products * -format json -utf8
    if ($LASTEXITCODE -ne 0) {
        throw "vswhere failed with exit code $LASTEXITCODE."
    }

    $parsed = ConvertFrom-Json -InputObject ($json -join "`n")
    $instances = @()
    foreach ($instance in $parsed) { $instances += $instance }
    return ,$instances
}

function Format-VbNextInstance($Instance) {
    return "$($Instance.instanceId) $($Instance.installationVersion) channel=$($Instance.channelId) product=$($Instance.productId) prerelease=$($Instance.isPrerelease) path='$($Instance.installationPath)'"
}

# Returns the named profile. The name must match exactly (case-sensitive).
function Get-VbNextHostProfile([string]$Name) {
    foreach ($key in $script:VbNextHostProfiles.Keys) {
        if ($key -ceq $Name) { return $script:VbNextHostProfiles[$key] }
    }
    throw "Unknown host profile '$Name'. Valid profiles: $(@($script:VbNextHostProfiles.Keys) -join ', ')."
}

<#
    Returns the one instance whose identity matches exactly, or throws. Every expected value is required.
    -Instances replaces vswhere (tests). Nothing else is ever selected: a mismatch reports the mismatch and stops.
#>
function Resolve-VbNextHostInstance {
    param(
        [Parameter(Mandatory = $true)][string]$HostProfile,
        [Parameter(Mandatory = $true)][string]$InstanceId,
        [Parameter(Mandatory = $true)][string]$InstallationPath,
        [Parameter(Mandatory = $true)][string]$ProductId,
        [Parameter(Mandatory = $true)][string]$InstallationVersion,
        [object[]]$Instances
    )
    $hostProfileObject = Get-VbNextHostProfile $HostProfile
    if ($InstanceId -cnotmatch '^[0-9a-f]{8}$') { throw "Instance ID '$InstanceId' is not an 8-digit lowercase hexadecimal Visual Studio instance ID." }
    if ([string]::IsNullOrWhiteSpace($InstallationPath) -or [string]::IsNullOrWhiteSpace($ProductId) -or [string]::IsNullOrWhiteSpace($InstallationVersion)) {
        throw 'Installation path, product ID, and installation version are all required.'
    }
    $all = if ($PSBoundParameters.ContainsKey('Instances')) { @($Instances) } else { Get-VbNextVisualStudioInstances }

    $matching = @($all | Where-Object { $_.instanceId -ceq $InstanceId })
    if ($matching.Count -ne 1) {
        throw "Expected exactly one Visual Studio instance with ID '$InstanceId', found $($matching.Count). No other instance is selected. Installed instances:`n  " + (($all | ForEach-Object { Format-VbNextInstance $_ }) -join "`n  ")
    }
    $selected = $matching[0]
    $problems = New-Object System.Collections.Generic.List[string]
    if ($selected.channelId -cne $hostProfileObject.ChannelId) { $problems.Add("channel is '$($selected.channelId)', profile $HostProfile requires '$($hostProfileObject.ChannelId)'") }
    if ([bool]$selected.isPrerelease -ne [bool]$hostProfileObject.IsPrerelease) { $problems.Add("prerelease is '$($selected.isPrerelease)', profile $HostProfile requires '$($hostProfileObject.IsPrerelease)'") }
    if ($selected.productId -cne $ProductId) { $problems.Add("product is '$($selected.productId)', expected '$ProductId'") }
    if ($selected.installationVersion -cne $InstallationVersion) { $problems.Add("installation version is '$($selected.installationVersion)', expected '$InstallationVersion'") }
    $actualPath = ConvertTo-VbNextNormalizedPath $selected.installationPath
    if ($actualPath -ine (ConvertTo-VbNextNormalizedPath $InstallationPath)) { $problems.Add("installation path is '$actualPath', expected '$InstallationPath'") }
    $major = 0
    if (-not [int]::TryParse(("$($selected.installationVersion)".Split('.')[0]), [ref]$major) -or $major -ne $hostProfileObject.MajorVersion) { $problems.Add("major version is '$major', profile $HostProfile requires $($hostProfileObject.MajorVersion)") }
    if ($problems.Count) {
        throw "Refusing Visual Studio instance $(Format-VbNextInstance $selected) for profile ${HostProfile}: $($problems -join '; '). No other instance is selected."
    }

    $devenv = Join-Path $actualPath 'Common7\IDE\devenv.exe'
    if (-not (Test-Path -LiteralPath $devenv)) { throw "devenv.exe was not found at '$devenv'." }
    $msbuild = Join-Path $actualPath 'MSBuild\Current\Bin\amd64\MSBuild.exe'
    if (-not (Test-Path -LiteralPath $msbuild)) { $msbuild = Join-Path $actualPath 'MSBuild\Current\Bin\MSBuild.exe' }

    return [pscustomobject]@{
        HostProfile         = $HostProfile
        InstanceId          = $selected.instanceId
        InstallationPath    = $actualPath
        InstallationVersion = $selected.installationVersion
        ChannelId           = $selected.channelId
        ProductId           = $selected.productId
        IsPrerelease        = [bool]$selected.isPrerelease
        MajorVersion        = $hostProfileObject.MajorVersion
        DevEnv              = $devenv
        MSBuild             = $msbuild
    }
}

# An experimental root suffix is one path segment. An empty value is the normal hive.
# Path separators, traversal, and other file-name characters are rejected.
function Test-VbNextRootSuffix([string]$RootSuffix) {
    if ([string]::IsNullOrWhiteSpace($RootSuffix) -or $RootSuffix.Trim() -ne $RootSuffix) {
        throw "Root suffix '$RootSuffix' is not a safe experimental hive suffix. An empty suffix selects the normal Visual Studio hive."
    }

    $forbidden = @('\', '/', ':', '*', '?', '"', '<', '>', '|', '.')
    foreach ($character in $forbidden) {
        if ($RootSuffix.Contains($character)) {
            throw "Root suffix '$RootSuffix' is not a safe experimental hive suffix."
        }
    }

    if ($RootSuffix.IndexOfAny([System.IO.Path]::GetInvalidFileNameChars()) -ge 0 -or $RootSuffix -notmatch '^[A-Za-z][A-Za-z0-9_]{0,40}$') {
        throw "Root suffix '$RootSuffix' is not a supported experimental suffix."
    }
}

# The root suffix a profile uses. A requested suffix must equal the profile's suffix exactly.
function Resolve-VbNextProfileRootSuffix([string]$HostProfile, [string]$RootSuffix) {
    $hostProfileObject = Get-VbNextHostProfile $HostProfile
    if ([string]::IsNullOrEmpty($RootSuffix)) { $RootSuffix = $hostProfileObject.RootSuffix }
    Test-VbNextRootSuffix $RootSuffix
    if ($RootSuffix -cne $hostProfileObject.RootSuffix) {
        throw "Unexpected root suffix '$RootSuffix' for profile ${HostProfile}: this profile uses only '$($hostProfileObject.RootSuffix)'."
    }
    return $RootSuffix
}

# The per-instance experimental hive folder, for example %LOCALAPPDATA%\Microsoft\VisualStudio\18.0_63d3154bVbNextStable.
function Get-VbNextHivePath($Instance, [string]$RootSuffix) {
    Test-VbNextRootSuffix $RootSuffix
    $major = [int]("$($Instance.InstallationVersion)".Split('.')[0])
    $instanceId = if ($Instance.InstanceId) { $Instance.InstanceId } else { $Instance.instanceId }
    return Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\$major.0_$instanceId$RootSuffix"
}

# Throws unless the hive path is the experimental hive <major>.0_<instance><suffix> under LOCALAPPDATA, never a normal hive.
function Assert-VbNextExperimentalHiveTarget($Instance, [string]$RootSuffix, [string]$HivePath) {
    Test-VbNextRootSuffix $RootSuffix
    $expected = ConvertTo-VbNextNormalizedPath (Get-VbNextHivePath $Instance $RootSuffix)
    $actual = ConvertTo-VbNextNormalizedPath $HivePath
    if ($actual -ine $expected) { throw "Hive '$HivePath' is not the experimental hive '$expected'." }
    $leaf = Split-Path $actual -Leaf
    if ($leaf -match '^\d+\.0_[0-9a-f]{8}$') { throw "Hive '$HivePath' is a normal Visual Studio hive. Refused." }
    if ($leaf -notmatch '^\d+\.0_[0-9a-f]{8}[A-Za-z][A-Za-z0-9_]*$') { throw "Hive '$HivePath' is not an experimental hive name. Refused." }
}

# Saves process-scoped values. A missing variable is stored as $null and restored as absent.
function Get-VbNextProcessEnvironment([string[]]$Names) {
    $saved = @{}
    foreach ($name in $Names) {
        $saved[$name] = [Environment]::GetEnvironmentVariable($name, 'Process')
    }
    return $saved
}

function Set-VbNextProcessEnvironment($Saved) {
    foreach ($name in @($Saved.Keys)) {
        [Environment]::SetEnvironmentVariable($name, $Saved[$name], 'Process')
    }
}

# The process environment a launched Visual Studio inherits: the Vb.Next SDK and the experimental hive name.
function Get-VbNextLaunchEnvironment($Instance, [string]$RootSuffix, [string]$SdkDir, [string]$CurrentPath) {
    Test-VbNextRootSuffix $RootSuffix
    $major = [int]("$($Instance.InstallationVersion)".Split('.')[0])
    $sdkPath = if ([string]::IsNullOrEmpty($CurrentPath)) { $SdkDir } else { "$SdkDir;$CurrentPath" }
    return [ordered]@{
        'DOTNET_ROOT'                         = $SdkDir
        'DOTNET_MSBUILD_SDK_RESOLVER_CLI_DIR' = $SdkDir
        'DOTNET_MULTILEVEL_LOOKUP'            = '0'
        'PATH'                                = $sdkPath
        'RoslynHive'                          = "VisualStudio.$major.0_$($Instance.InstanceId)$RootSuffix"
    }
}

# Runs the script block with the values set in this process only, then restores every value, also on failure.
function Invoke-VbNextWithProcessEnvironment([System.Collections.IDictionary]$Values, [scriptblock]$ScriptBlock) {
    $saved = Get-VbNextProcessEnvironment @($Values.Keys)
    try {
        foreach ($key in $Values.Keys) { [Environment]::SetEnvironmentVariable($key, $Values[$key], 'Process') }
        & $ScriptBlock
    }
    finally {
        Set-VbNextProcessEnvironment $saved
    }
}

# Every Visual Studio hive except the selected experimental target.
function Get-VbNextProtectedHives($Instance, [string]$RootSuffix) {
    Test-VbNextRootSuffix $RootSuffix
    $root = Join-Path $env:LOCALAPPDATA 'Microsoft\VisualStudio'
    if (-not (Test-Path $root)) { return }
    $target = ConvertTo-VbNextNormalizedPath (Get-VbNextHivePath $Instance $RootSuffix)
    Get-ChildItem -Path $root -Directory -ErrorAction SilentlyContinue |
        Where-Object { (ConvertTo-VbNextNormalizedPath $_.FullName) -ine $target } |
        ForEach-Object { $_.FullName }
}

# Digest of a folder: SHA-256 over sorted "relative|length|sha256" lines. Returns $null when the folder is absent.
function Get-VbNextFolderDigest([string]$Folder) {
    if (-not (Test-Path -LiteralPath $Folder -PathType Container)) { return $null }
    $root = ConvertTo-VbNextNormalizedPath $Folder
    $files = @(Get-ChildItem -LiteralPath $root -Recurse -File -Force -ErrorAction Stop | Sort-Object FullName)
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $builder = New-Object System.Text.StringBuilder
        $bytes = [int64]0
        foreach ($file in $files) {
            $relative = $file.FullName.Substring($root.Length).TrimStart('\')
            $hash = [System.BitConverter]::ToString($sha.ComputeHash([System.IO.File]::ReadAllBytes($file.FullName))).Replace('-', '')
            $bytes += $file.Length
            [void]$builder.Append("$relative|$($file.Length)|$hash`n")
        }
        $digest = [System.BitConverter]::ToString($sha.ComputeHash([System.Text.UTF8Encoding]::new($false).GetBytes($builder.ToString()))).Replace('-', '')
        return [pscustomobject]@{ Digest = $digest; FileCount = $files.Count; Bytes = $bytes }
    }
    finally {
        $sha.Dispose()
    }
}

# Byte-for-byte identity of Extensions\Microsoft, plus the size of the rest of Extensions.
# The remainder of the hive, including caches and settings, is not hashed.
function Get-VbNextHiveStamp([string]$Hive) {
    $extensions = Join-Path $Hive 'Extensions'
    if (-not (Test-Path $extensions)) { return 'none' }

    $all = @(Get-ChildItem -Path $extensions -Recurse -File -ErrorAction SilentlyContinue)
    $microsoftRoot = Join-Path $extensions 'Microsoft'
    $microsoft = @($all | Where-Object { $_.FullName.StartsWith($microsoftRoot, [StringComparison]::OrdinalIgnoreCase) })
    $otherBytes = [int64]0
    foreach ($file in $all) {
        if (-not $file.FullName.StartsWith($microsoftRoot, [StringComparison]::OrdinalIgnoreCase)) {
            $otherBytes += $file.Length
        }
    }

    if ($microsoft.Count -eq 0) {
        return "$($all.Count) extension files, $otherBytes other bytes, no Microsoft extensions"
    }

    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $ms = New-Object System.IO.MemoryStream
        $writer = New-Object System.IO.StreamWriter($ms, [System.Text.UTF8Encoding]::new($false))
        $microsoftBytes = [int64]0
        foreach ($file in ($microsoft | Sort-Object FullName)) {
            $relative = $file.FullName.Substring($microsoftRoot.Length).TrimStart('\')
            $hash = [System.BitConverter]::ToString($sha.ComputeHash([System.IO.File]::ReadAllBytes($file.FullName))).Replace('-', '')
            $microsoftBytes += $file.Length
            $writer.WriteLine("$relative|$($file.Length)|$hash")
        }
        $writer.Flush()
        $ms.Position = 0
        $digest = [System.BitConverter]::ToString($sha.ComputeHash($ms)).Replace('-', '')
        return "$($all.Count) extension files, Microsoft $($microsoft.Count) files $microsoftBytes bytes sha256 $digest, other $otherBytes bytes"
    }
    finally {
        $sha.Dispose()
    }
}

# ---------------------------------------------------------------------------------------------------------------
# Identities
# ---------------------------------------------------------------------------------------------------------------

function Get-VbNextFileIdentity([string]$Root, [string]$RelativePath) {
    $path = Join-Path $Root $RelativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Identity file is missing: '$path'. Fails closed." }
    $item = Get-Item -LiteralPath $path
    $assemblyVersion = 'not-an-assembly'
    try { $assemblyVersion = [System.Reflection.AssemblyName]::GetAssemblyName($path).Version.ToString() } catch { $assemblyVersion = 'not-an-assembly' }
    return [ordered]@{
        relativePath    = $RelativePath
        assemblyVersion = $assemblyVersion
        fileVersion     = $(if ("$($item.VersionInfo.FileVersion)") { "$($item.VersionInfo.FileVersion)" } else { 'none' })
        productVersion  = $(if ("$($item.VersionInfo.ProductVersion)") { "$($item.VersionInfo.ProductVersion)" } else { 'none' })
        length          = [int64]$item.Length
        sha256          = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
    }
}

# The identity of a resolved host instance, as recorded in a pin. Missing identity files fail closed.
function Get-VbNextHostIdentity($Instance) {
    $root = $Instance.InstallationPath
    return [ordered]@{
        instanceId          = $Instance.InstanceId
        channelId           = $Instance.ChannelId
        productId           = $Instance.ProductId
        installationPath    = $Instance.InstallationPath
        installationVersion = $Instance.InstallationVersion
        inBoxRoslyn         = @($script:VbNextHostRoslynFiles | ForEach-Object { Get-VbNextFileIdentity $root $_ })
        projectSystem       = @($script:VbNextHostProjectSystemFiles | ForEach-Object { Get-VbNextFileIdentity $root $_ })
        hostConfiguration   = Get-VbNextFileIdentity $root $script:VbNextHostConfigurationFile
    }
}

# The single version folder of one deployed extension, for example ...\Roslyn Compilers\42.42.42.4242424.
function Get-VbNextExtensionVersionFolder([string]$MicrosoftRoot, [string]$Extension) {
    $extensionRoot = Join-Path $MicrosoftRoot $Extension
    $folders = @(Get-ChildItem -LiteralPath $extensionRoot -Directory -ErrorAction SilentlyContinue)
    if ($folders.Count -ne 1) { throw "Expected exactly one version folder under '$extensionRoot', found $($folders.Count). Fails closed." }
    return "$Extension\$($folders[0].Name)"
}

# The identity of a deployed experimental hive: inventory digest of Extensions\Microsoft and key components.
function Get-VbNextDeploymentIdentity([string]$HivePath) {
    $microsoftRoot = Join-Path $HivePath 'Extensions\Microsoft'
    $inventory = Get-VbNextFolderDigest $microsoftRoot
    if (-not $inventory) { throw "The deployment folder '$microsoftRoot' does not exist. Fails closed." }
    $components = @()
    foreach ($c in $script:VbNextDeployedComponents) {
        $folder = Get-VbNextExtensionVersionFolder $microsoftRoot $c.Extension
        $identity = Get-VbNextFileIdentity $microsoftRoot (Join-Path $folder $c.File)
        $identity.Insert(0, 'role', $c.Role)
        $components += $identity
    }
    return [ordered]@{
        inventoryDigest    = $inventory.Digest
        inventoryFileCount = [int64]$inventory.FileCount
        inventoryBytes     = [int64]$inventory.Bytes
        components         = $components
    }
}

# Flattens an object into "path=value" pairs for field-by-field comparison.
function ConvertTo-VbNextFlatMap($Value, [string]$Prefix = '') {
    $map = [ordered]@{}
    if ($null -eq $Value) { $map[$Prefix] = '<null>'; return $map }
    if ($Value -is [System.Collections.IDictionary]) {
        foreach ($key in $Value.Keys) { $inner = ConvertTo-VbNextFlatMap $Value[$key] ($(if ($Prefix) { "$Prefix.$key" } else { "$key" })); foreach ($k in $inner.Keys) { $map[$k] = $inner[$k] } }
        return $map
    }
    if ($Value -is [System.Management.Automation.PSCustomObject]) {
        foreach ($p in $Value.PSObject.Properties) { $inner = ConvertTo-VbNextFlatMap $p.Value ($(if ($Prefix) { "$Prefix.$($p.Name)" } else { $p.Name })); foreach ($k in $inner.Keys) { $map[$k] = $inner[$k] } }
        return $map
    }
    if (($Value -is [System.Collections.IEnumerable]) -and -not ($Value -is [string])) {
        $i = 0
        foreach ($item in $Value) { $inner = ConvertTo-VbNextFlatMap $item "$Prefix[$i]"; foreach ($k in $inner.Keys) { $map[$k] = $inner[$k] }; $i++ }
        $map["$Prefix.count"] = "$i"
        return $map
    }
    $map[$Prefix] = "$Value"
    return $map
}

# Differences between a recorded identity and the current one, as "field: recorded -> current" lines.
function Compare-VbNextIdentity($Recorded, $Current) {
    $a = ConvertTo-VbNextFlatMap $Recorded
    $b = ConvertTo-VbNextFlatMap $Current
    $differences = New-Object System.Collections.Generic.List[string]
    foreach ($key in $a.Keys) {
        if (-not $b.Contains($key)) { $differences.Add("${key}: '$($a[$key])' -> <absent>") }
        elseif ($key -like '*installationPath') { if ((ConvertTo-VbNextNormalizedPath $a[$key]) -ine (ConvertTo-VbNextNormalizedPath $b[$key])) { $differences.Add("${key}: '$($a[$key])' -> '$($b[$key])'") } }
        elseif ($a[$key] -cne $b[$key]) { $differences.Add("${key}: '$($a[$key])' -> '$($b[$key])'") }
    }
    foreach ($key in $b.Keys) { if (-not $a.Contains($key)) { $differences.Add("${key}: <absent> -> '$($b[$key])'") } }
    return ,$differences.ToArray()
}

# ---------------------------------------------------------------------------------------------------------------
# Host pins
# ---------------------------------------------------------------------------------------------------------------

function Get-VbNextHostStateRoot {
    return Join-Path $env:LOCALAPPDATA 'VbNext\hosts'
}

function Get-VbNextPinPath([string]$InstanceId, [string]$RootSuffix, [string]$StateRoot = (Get-VbNextHostStateRoot)) {
    if ($InstanceId -cnotmatch '^[0-9a-f]{8}$') { throw "Instance ID '$InstanceId' is not valid." }
    Test-VbNextRootSuffix $RootSuffix
    return Join-Path $StateRoot "$InstanceId$RootSuffix.pin.json"
}

function Get-VbNextUtcTimestamp { return [DateTime]::UtcNow.ToString('o') }

# Returns the list of schema problems of a pin object (empty when valid).
function Test-VbNextPin($Pin) {
    $errors = New-Object System.Collections.Generic.List[string]
    function Req($object, [string]$name, [string]$path) {
        if ($null -eq $object) { $errors.Add("missing $path"); return $null }
        $p = $object.PSObject.Properties[$name]
        if ($null -eq $p -or $null -eq $p.Value -or ($p.Value -is [string] -and [string]::IsNullOrWhiteSpace($p.Value))) { $errors.Add("missing $path.$name"); return $null }
        return $p.Value
    }
    function Hex($value, [string]$path) { if ($null -ne $value -and "$value" -cnotmatch '^[0-9A-F]{64}$') { $errors.Add("$path is not an uppercase SHA-256") } }
    function Stamp($value, [string]$path) { $t = [DateTime]::MinValue; if ($null -ne $value -and -not [DateTime]::TryParse("$value", [ref]$t)) { $errors.Add("$path is not a timestamp") } }
    function FileIds($list, [string]$path, [int]$minimum) {
        $items = @($list)
        if ($items.Count -lt $minimum) { $errors.Add("$path has $($items.Count) entries, requires at least $minimum") }
        $i = 0
        foreach ($f in $items) {
            foreach ($n in 'relativePath', 'assemblyVersion', 'fileVersion', 'length') { [void](Req $f $n "$path[$i]") }
            Hex (Req $f 'sha256' "$path[$i]") "$path[$i].sha256"
            $i++
        }
    }

    if ($null -eq $Pin) { $errors.Add('pin is empty'); return ,$errors.ToArray() }
    $schema = Req $Pin 'schemaVersion' 'pin'
    if ($null -ne $schema -and "$schema" -ne "$script:VbNextPinSchemaVersion") { $errors.Add("schemaVersion is '$schema', expected $script:VbNextPinSchemaVersion") }
    $hostProfileName = Req $Pin 'hostProfile' 'pin'
    $hostProfileObject = $null
    if ($hostProfileName) { try { $hostProfileObject = Get-VbNextHostProfile $hostProfileName } catch { $errors.Add("hostProfile '$hostProfileName' is unknown") } }

    $h = Req $Pin 'host' 'pin'
    if ($h) {
        $id = Req $h 'instanceId' 'pin.host'
        if ($id -and "$id" -cnotmatch '^[0-9a-f]{8}$') { $errors.Add('pin.host.instanceId is not an instance ID') }
        $channel = Req $h 'channelId' 'pin.host'
        if ($channel -and $hostProfileObject -and $channel -cne $hostProfileObject.ChannelId) { $errors.Add("pin.host.channelId '$channel' does not match profile $hostProfileName") }
        foreach ($n in 'productId', 'installationPath', 'installationVersion') { [void](Req $h $n 'pin.host') }
        FileIds (Req $h 'inBoxRoslyn' 'pin.host') 'pin.host.inBoxRoslyn' 1
        FileIds (Req $h 'projectSystem' 'pin.host') 'pin.host.projectSystem' 1
        $cfg = Req $h 'hostConfiguration' 'pin.host'
        if ($cfg) { FileIds @($cfg) 'pin.host.hostConfiguration' 1 }
    }

    $d = Req $Pin 'deployment' 'pin'
    if ($d) {
        $suffix = Req $d 'rootSuffix' 'pin.deployment'
        if ($suffix -and $hostProfileObject -and $suffix -cne $hostProfileObject.RootSuffix) { $errors.Add("pin.deployment.rootSuffix '$suffix' is not the suffix of profile $hostProfileName") }
        $hive = Req $d 'hivePath' 'pin.deployment'
        if ($hive -and $h -and $h.instanceId -and $suffix) {
            $leaf = Split-Path "$hive" -Leaf
            if ($leaf -notmatch "^\d+\.0_$([regex]::Escape($h.instanceId))$([regex]::Escape($suffix))$") { $errors.Add("pin.deployment.hivePath '$hive' does not name the hive of $($h.instanceId)$suffix") }
        }
        $commit = Req $d 'sourceCommit' 'pin.deployment'
        if ($commit -and "$commit" -cnotmatch '^[0-9a-f]{40}$') { $errors.Add('pin.deployment.sourceCommit is not a full commit ID') }
        [void](Req $d 'sourceTreeClean' 'pin.deployment')
        Hex (Req $d 'inventoryDigest' 'pin.deployment') 'pin.deployment.inventoryDigest'
        [void](Req $d 'inventoryFileCount' 'pin.deployment')
        $components = @(Req $d 'components' 'pin.deployment')
        FileIds $components 'pin.deployment.components' 3
        foreach ($role in 'compiler', 'workspace', 'expressionEvaluator') {
            if (-not @($components | Where-Object { $_.role -ceq $role }).Count) { $errors.Add("pin.deployment.components has no $role identity") }
        }
    }

    $v = Req $Pin 'verification' 'pin'
    if ($v) {
        $status = Req $v 'status' 'pin.verification'
        if ($status -and $script:VbNextVerificationStates -cnotcontains $status) { $errors.Add("pin.verification.status '$status' is not a verification state") }
        Stamp (Req $v 'statusAt' 'pin.verification') 'pin.verification.statusAt'
        $history = @(Req $v 'history' 'pin.verification')
        if ($history.Count -lt 1) { $errors.Add('pin.verification.history is empty') }
        elseif ($status -and $history[$history.Count - 1].status -cne $status) { $errors.Add('pin.verification.status does not match the last history entry') }
        $evidence = $v.PSObject.Properties['evidence']
        if ($null -eq $evidence) { $errors.Add('missing pin.verification.evidence') }
        foreach ($e in @($v.evidence)) { if ($null -ne $e) { [void](Req $e 'kind' 'pin.verification.evidence'); [void](Req $e 'path' 'pin.verification.evidence'); Hex (Req $e 'sha256' 'pin.verification.evidence') 'pin.verification.evidence.sha256' } }
        if ($status -ceq 'StaticChecked' -or $status -ceq 'DiagnosticLaunched' -or $status -ceq 'OwnerSmokeAccepted') {
            if (-not @(@($v.evidence) | Where-Object { $_ -and $_.kind -ceq 'StaticCompatibilityScan' }).Count) { $errors.Add("status $status requires StaticCompatibilityScan evidence") }
        }
        if ($status -ceq 'OwnerSmokeAccepted') {
            $acceptance = Req $v 'ownerAcceptance' 'pin.verification'
            if ($acceptance) { foreach ($n in 'acceptedBy', 'acceptedAt', 'smokeResultsPath') { [void](Req $acceptance $n 'pin.verification.ownerAcceptance') }; Hex (Req $acceptance 'smokeResultsSha256' 'pin.verification.ownerAcceptance') 'pin.verification.ownerAcceptance.smokeResultsSha256' }
        }
    }

    $r = Req $Pin 'rollback' 'pin'
    if ($r) { [void](Req $r 'kind' 'pin.rollback'); [void](Req $r 'location' 'pin.rollback') }
    Stamp (Req $Pin 'createdAt' 'pin') 'pin.createdAt'
    Stamp (Req $Pin 'updatedAt' 'pin') 'pin.updatedAt'
    $sessions = $Pin.PSObject.Properties['sessions']
    if ($null -eq $sessions) { $errors.Add('missing pin.sessions') }
    return ,$errors.ToArray()
}

# Reads and validates a pin. Missing, malformed, or incomplete pins throw (fail closed).
function Read-VbNextPin([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { throw "No host pin exists at '$Path'. Fails closed: the host and deployment are unverified." }
    $text = [System.IO.File]::ReadAllText($Path)
    try { $pin = ConvertFrom-Json -InputObject $text -ErrorAction Stop }
    catch { throw "The host pin '$Path' is malformed JSON. Fails closed. $($_.Exception.Message)" }
    $errors = Test-VbNextPin $pin
    if ($errors.Count) { throw "The host pin '$Path' is incomplete or invalid. Fails closed: $($errors -join '; ')." }
    return $pin
}

# Validates, then writes atomically: a temporary file in the same folder, flushed, re-read, validated, and moved
# over the target. The target is never left partially written.
function Write-VbNextPin([string]$Path, $Pin) {
    $normalized = ConvertFrom-Json -InputObject ($Pin | ConvertTo-Json -Depth 30)
    $errors = Test-VbNextPin $normalized
    if ($errors.Count) { throw "Refusing to write an invalid host pin: $($errors -join '; ')." }
    $json = $normalized | ConvertTo-Json -Depth 30
    $folder = Split-Path $Path -Parent
    if (-not (Test-Path -LiteralPath $folder)) { [void](New-Item -ItemType Directory -Path $folder) }
    $temp = Join-Path $folder (".{0}.{1}.tmp" -f (Split-Path $Path -Leaf), [Guid]::NewGuid().ToString('N'))
    $bytes = [System.Text.UTF8Encoding]::new($false).GetBytes($json)
    $stream = New-Object System.IO.FileStream($temp, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write, [System.IO.FileShare]::None, 4096, [System.IO.FileOptions]::WriteThrough)
    try { $stream.Write($bytes, 0, $bytes.Length); $stream.Flush($true) } finally { $stream.Dispose() }
    try {
        [void](Read-VbNextPin $temp)
        if (Test-Path -LiteralPath $Path) { [System.IO.File]::Replace($temp, $Path, [NullString]::Value) } else { [System.IO.File]::Move($temp, $Path) }
    }
    finally {
        if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp -Force }
    }
    $written = [System.IO.File]::ReadAllBytes($Path)
    if ([System.BitConverter]::ToString($written) -ne [System.BitConverter]::ToString($bytes)) { throw "The host pin '$Path' does not read back as written." }
    return (Read-VbNextPin $Path)
}

function New-VbNextVerificationEntry([string]$Status, [string]$By, [string]$Note) {
    return [ordered]@{ status = $Status; at = (Get-VbNextUtcTimestamp); by = $By; note = $Note }
}

# A new pin for a fresh deployment. Its status is always Unverified.
function New-VbNextPin {
    param(
        [Parameter(Mandatory = $true)][string]$HostProfile,
        [Parameter(Mandatory = $true)]$HostIdentity,
        [Parameter(Mandatory = $true)][string]$RootSuffix,
        [Parameter(Mandatory = $true)][string]$HivePath,
        [Parameter(Mandatory = $true)][string]$SourceCommit,
        [Parameter(Mandatory = $true)][bool]$SourceTreeClean,
        [Parameter(Mandatory = $true)]$DeploymentIdentity,
        [Parameter(Mandatory = $true)][string]$RollbackKind,
        [Parameter(Mandatory = $true)][string]$RollbackLocation,
        $InitialSnapshot,
        [string]$CreatedBy = 'Deploy-VbNextExtensions.ps1'
    )
    $now = Get-VbNextUtcTimestamp
    $deployment = [ordered]@{
        rootSuffix         = $RootSuffix
        hivePath           = $HivePath
        sourceCommit       = $SourceCommit
        sourceTreeClean    = $SourceTreeClean
        sourceCommitNote   = 'The commit the deployment was built from. The binaries do not embed this commit; their product version is 5.13.0-dev.'
        inventoryDigest    = $DeploymentIdentity.inventoryDigest
        inventoryFileCount = $DeploymentIdentity.inventoryFileCount
        inventoryBytes     = $DeploymentIdentity.inventoryBytes
        components         = $DeploymentIdentity.components
    }
    return [ordered]@{
        schemaVersion = $script:VbNextPinSchemaVersion
        hostProfile   = $HostProfile
        host          = $HostIdentity
        deployment    = $deployment
        verification  = [ordered]@{
            status   = 'Unverified'
            statusAt = $now
            history  = @(New-VbNextVerificationEntry 'Unverified' $CreatedBy 'Recorded by deployment. A deployment never establishes any other state.')
            evidence = @()
        }
        sessions      = @()
        rollback      = [ordered]@{ kind = $RollbackKind; location = $RollbackLocation; initialSnapshot = $InitialSnapshot }
        createdAt     = $now
        updatedAt     = $now
    }
}

function ConvertTo-VbNextMutablePin($Pin) {
    # A deep copy through JSON so updates never alias the pin that was read.
    return ConvertFrom-Json -InputObject ($Pin | ConvertTo-Json -Depth 30)
}

function Add-VbNextPinHistory($Pin, [string]$Status, [string]$By, [string]$Note) {
    $entry = New-VbNextVerificationEntry $Status $By $Note
    $Pin.verification.history = @(@($Pin.verification.history) + (ConvertFrom-Json -InputObject ($entry | ConvertTo-Json)))
    $Pin.verification.status = $Status
    $Pin.verification.statusAt = $entry.at
}

function Get-VbNextEvidenceRecord([string]$Kind, [string]$Path, [string]$Summary) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) { throw "Evidence file '$Path' does not exist." }
    return [pscustomobject]([ordered]@{ kind = $Kind; path = (ConvertTo-VbNextNormalizedPath $Path); sha256 = (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash; recordedAt = (Get-VbNextUtcTimestamp); summary = $Summary })
}

# Records static scan evidence. Unverified becomes StaticChecked; a higher state keeps its status and gains the
# evidence. Requires the current host and deployment identity to match the pin. Never sets OwnerSmokeAccepted.
function Set-VbNextPinStaticChecked {
    param(
        [Parameter(Mandatory = $true)][string]$PinPath,
        [Parameter(Mandatory = $true)]$CurrentHostIdentity,
        [Parameter(Mandatory = $true)]$CurrentDeploymentIdentity,
        [Parameter(Mandatory = $true)][string]$ScanReportPath,
        [Parameter(Mandatory = $true)][int]$BlockingFindings,
        [Parameter(Mandatory = $true)][string]$Summary
    )
    $pin = ConvertTo-VbNextMutablePin (Read-VbNextPin $PinPath)
    if ($BlockingFindings -ne 0) { throw "The static scan has $BlockingFindings blocking finding(s). StaticChecked is not recorded." }
    $hostDiff = Compare-VbNextIdentity $pin.host $CurrentHostIdentity
    $deploymentDiff = Compare-VbNextIdentity (Get-VbNextPinDeploymentComparable $pin) (Get-VbNextDeploymentComparable $CurrentDeploymentIdentity)
    if ($hostDiff.Count -or $deploymentDiff.Count) { throw "The current identity does not match the pin; StaticChecked is not recorded.`n  $(@($hostDiff + $deploymentDiff) -join "`n  ")" }
    $pin.verification.evidence = @(@($pin.verification.evidence) + (Get-VbNextEvidenceRecord 'StaticCompatibilityScan' $ScanReportPath $Summary))
    if ($pin.verification.status -ceq 'Unverified') {
        Add-VbNextPinHistory $pin 'StaticChecked' 'Test-VbNextHostCompatibility.ps1' $Summary
    }
    $pin.updatedAt = Get-VbNextUtcTimestamp
    return (Write-VbNextPin $PinPath $pin)
}

# Owner acceptance of the smoke results. The only way to reach OwnerSmokeAccepted. Requires: the current identity
# matches the pin; status StaticChecked or DiagnosticLaunched; an existing smoke results file; the owner's name;
# and the exact confirmation text "I ACCEPT OWNER SMOKE FOR <instance id><suffix>".
function Set-VbNextHostOwnerSmokeAccepted {
    param(
        [Parameter(Mandatory = $true)][string]$PinPath,
        [Parameter(Mandatory = $true)]$CurrentHostIdentity,
        [Parameter(Mandatory = $true)]$CurrentDeploymentIdentity,
        [Parameter(Mandatory = $true)][string]$AcceptedBy,
        [Parameter(Mandatory = $true)][string]$SmokeResultsPath,
        [Parameter(Mandatory = $true)][string]$Confirmation
    )
    $pin = ConvertTo-VbNextMutablePin (Read-VbNextPin $PinPath)
    $expected = "I ACCEPT OWNER SMOKE FOR $($pin.host.instanceId)$($pin.deployment.rootSuffix)"
    if ($Confirmation -cne $expected) { throw "Owner acceptance requires the exact confirmation '$expected'. Nothing was recorded." }
    if ([string]::IsNullOrWhiteSpace($AcceptedBy)) { throw 'Owner acceptance requires the name of the accepting owner.' }
    if ($pin.verification.status -cne 'StaticChecked' -and $pin.verification.status -cne 'DiagnosticLaunched') { throw "Owner acceptance requires StaticChecked or DiagnosticLaunched; the pin is $($pin.verification.status)." }
    $hostDiff = Compare-VbNextIdentity $pin.host $CurrentHostIdentity
    $deploymentDiff = Compare-VbNextIdentity (Get-VbNextPinDeploymentComparable $pin) (Get-VbNextDeploymentComparable $CurrentDeploymentIdentity)
    if ($hostDiff.Count -or $deploymentDiff.Count) { throw "The current identity does not match the pin; acceptance is refused.`n  $(@($hostDiff + $deploymentDiff) -join "`n  ")" }
    $record = Get-VbNextEvidenceRecord 'OwnerSmokeResults' $SmokeResultsPath "Owner smoke results accepted by $AcceptedBy"
    $pin.verification.evidence = @(@($pin.verification.evidence) + $record)
    $acceptance = [pscustomobject]([ordered]@{ acceptedBy = $AcceptedBy; acceptedAt = (Get-VbNextUtcTimestamp); smokeResultsPath = $record.path; smokeResultsSha256 = $record.sha256 })
    $pin.verification | Add-Member -NotePropertyName ownerAcceptance -NotePropertyValue $acceptance -Force
    Add-VbNextPinHistory $pin 'OwnerSmokeAccepted' $AcceptedBy 'Explicit owner acceptance of the required smoke results.'
    $pin.updatedAt = Get-VbNextUtcTimestamp
    return (Write-VbNextPin $PinPath $pin)
}

# Deployment fields that define identity (inventory and components), excluding provenance notes.
function Get-VbNextDeploymentComparable($DeploymentIdentity) {
    return [ordered]@{
        inventoryDigest    = $DeploymentIdentity.inventoryDigest
        inventoryFileCount = "$($DeploymentIdentity.inventoryFileCount)"
        inventoryBytes     = "$($DeploymentIdentity.inventoryBytes)"
        components         = $DeploymentIdentity.components
    }
}
function Get-VbNextPinDeploymentComparable($Pin) { return Get-VbNextDeploymentComparable $Pin.deployment }

# Throws unless a recovery record belongs to the pin's exact instance and root suffix. Rollback generations of one
# instance are never applied to another.
function Assert-VbNextRecoveryApplicable($Pin, $RecoveryRecord) {
    if ($null -eq $RecoveryRecord -or -not $RecoveryRecord.instanceId -or -not $RecoveryRecord.rootSuffix) { throw 'The recovery record has no instance ID or root suffix. Refused.' }
    if ($RecoveryRecord.instanceId -cne $Pin.host.instanceId -or $RecoveryRecord.rootSuffix -cne $Pin.deployment.rootSuffix) {
        throw "Recovery record for $($RecoveryRecord.instanceId)$($RecoveryRecord.rootSuffix) cannot be applied to $($Pin.host.instanceId)$($Pin.deployment.rootSuffix). Cross-instance rollback is refused."
    }
}

<#
    Decides whether a launch is allowed. Modes:
      Ordinary      status OwnerSmokeAccepted and exact host and deployment match; never for a known-incompatible host.
      Verification  unaccepted owner verification: a reason, StaticChecked evidence on file with a matching hash,
                    status StaticChecked or later, exact host and deployment match; never for a known-incompatible host.
      Diagnostic    investigation of an unverified, changed, or incompatible host: a reason and the exact
                    acknowledgement "DIAGNOSTIC <instance id><suffix>"; differences are reported, not ignored.
    Every mode requires a valid pin and its experimental hive.
#>
function Get-VbNextLaunchDecision {
    param(
        [Parameter(Mandatory = $true)]$Pin,
        [Parameter(Mandatory = $true)]$CurrentHostIdentity,
        $CurrentDeploymentIdentity,
        [Parameter(Mandatory = $true)][ValidateSet('Ordinary', 'Verification', 'Diagnostic')][string]$Mode,
        [string]$Reason,
        [string]$Acknowledgement
    )
    $refusals = New-Object System.Collections.Generic.List[string]
    $hostProfileObject = Get-VbNextHostProfile $Pin.hostProfile
    $hostDiff = Compare-VbNextIdentity $Pin.host $CurrentHostIdentity
    if ($null -eq $CurrentDeploymentIdentity) { $deploymentDiff = [string[]]@('deployment: the experimental hive has no readable deployment') }
    else { $deploymentDiff = Compare-VbNextIdentity (Get-VbNextPinDeploymentComparable $Pin) (Get-VbNextDeploymentComparable $CurrentDeploymentIdentity) }
    $status = $Pin.verification.status
    $incompatible = $hostProfileObject.KnownIncompatibleVersionPattern -and ("$($CurrentHostIdentity.installationVersion)" -match $hostProfileObject.KnownIncompatibleVersionPattern)
    $reasonOk = (-not [string]::IsNullOrWhiteSpace($Reason)) -and ($Reason.Trim().Length -ge $script:VbNextMinimumReasonLength)

    switch ($Mode) {
        'Ordinary' {
            if ($incompatible) { $refusals.Add("host $($CurrentHostIdentity.installationVersion) is known incompatible with this deployment: $($hostProfileObject.KnownIncompatibleReason)") }
            if ($status -cne 'OwnerSmokeAccepted') { $refusals.Add("verification status is $status; ordinary launches require OwnerSmokeAccepted") }
            if ($hostDiff.Count) { $refusals.Add('the host changed since the pin was recorded') }
            if ($deploymentDiff.Count) { $refusals.Add('the deployment changed since the pin was recorded') }
        }
        'Verification' {
            if ($incompatible) { $refusals.Add("host $($CurrentHostIdentity.installationVersion) is known incompatible with this deployment: $($hostProfileObject.KnownIncompatibleReason)") }
            if (-not $reasonOk) { $refusals.Add("a verification launch requires -Reason of at least $script:VbNextMinimumReasonLength characters") }
            if (@('StaticChecked', 'DiagnosticLaunched', 'OwnerSmokeAccepted') -cnotcontains $status) { $refusals.Add("verification status is $status; a verification launch requires StaticChecked static compatibility evidence") }
            $scans = @(@($Pin.verification.evidence) | Where-Object { $_ -and $_.kind -ceq 'StaticCompatibilityScan' })
            if (-not $scans.Count) { $refusals.Add('no StaticCompatibilityScan evidence is recorded') }
            else {
                $last = $scans[$scans.Count - 1]
                if (-not (Test-Path -LiteralPath $last.path -PathType Leaf)) { $refusals.Add("the static scan evidence '$($last.path)' is missing") }
                elseif ((Get-FileHash -LiteralPath $last.path -Algorithm SHA256).Hash -cne $last.sha256) { $refusals.Add("the static scan evidence '$($last.path)' changed after it was recorded") }
            }
            if ($hostDiff.Count) { $refusals.Add('the host changed since the pin was recorded') }
            if ($deploymentDiff.Count) { $refusals.Add('the deployment changed since the pin was recorded') }
        }
        'Diagnostic' {
            if (-not $reasonOk) { $refusals.Add("a diagnostic launch requires -Reason of at least $script:VbNextMinimumReasonLength characters") }
            $expected = "DIAGNOSTIC $($Pin.host.instanceId)$($Pin.deployment.rootSuffix)"
            if ($Acknowledgement -cne $expected) { $refusals.Add("a diagnostic launch requires -DiagnosticAcknowledgement '$expected'") }
        }
    }
    return [pscustomobject]@{
        Mode                 = $Mode
        Allowed              = ($refusals.Count -eq 0)
        Refusals             = $refusals.ToArray()
        Status               = $status
        KnownIncompatible    = [bool]$incompatible
        HostDifferences      = $hostDiff
        DeploymentDifferences = $deploymentDiff
    }
}

# Records a verification or diagnostic launch attempt in the pin. StaticChecked becomes DiagnosticLaunched only when
# host and deployment match. No launch ever records OwnerSmokeAccepted.
function Add-VbNextPinSession([string]$PinPath, $Decision, [string]$Reason, [string]$Command, [string]$SessionRecordPath) {
    $pin = ConvertTo-VbNextMutablePin (Read-VbNextPin $PinPath)
    $session = [pscustomobject]([ordered]@{
        mode = $Decision.Mode; at = (Get-VbNextUtcTimestamp); reason = $Reason; command = $Command
        hostMatched = ($Decision.HostDifferences.Count -eq 0); deploymentMatched = ($Decision.DeploymentDifferences.Count -eq 0)
        differences = @($Decision.HostDifferences + $Decision.DeploymentDifferences); sessionRecord = $SessionRecordPath
        accepted = $false; note = 'An unaccepted verification or diagnostic session. It does not establish OwnerSmokeAccepted.' })
    $pin.sessions = @(@($pin.sessions) + $session)
    if ($pin.verification.status -ceq 'StaticChecked' -and $session.hostMatched -and $session.deploymentMatched) {
        Add-VbNextPinHistory $pin 'DiagnosticLaunched' 'Start-VbNextVisualStudio.ps1' "$($Decision.Mode) launch attempted: $Reason"
    }
    $pin.updatedAt = Get-VbNextUtcTimestamp
    return (Write-VbNextPin $PinPath $pin)
}
