<#
    Shared helpers for the Vb.Next experimental Visual Studio scripts. Dot-source this file; it runs nothing itself.

    Resolve-VbNextInsidersInstance selects Visual Studio 2026 Insiders by channel ID, never by "newest version",
    and throws when the selection is ambiguous or is not an Insiders instance. It only reads: it runs vswhere and
    tests paths, and it changes no Visual Studio instance, hive, or environment variable.
#>

$script:VbNextInsidersChannelId = 'VisualStudio.18.Preview'
$script:VbNextVisualStudioMajorVersion = 18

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
    return "$($Instance.instanceId) $($Instance.installationVersion) channel=$($Instance.channelId) prerelease=$($Instance.isPrerelease) path='$($Instance.installationPath)'"
}

function Test-VbNextInsidersInstance($Instance) {
    return ($Instance.channelId -eq $script:VbNextInsidersChannelId) -and
           ($Instance.isPrerelease -eq $true) -and
           ($Instance.channelId -notmatch '\.Release$') -and
           ([int]($Instance.installationVersion.Split('.')[0]) -eq $script:VbNextVisualStudioMajorVersion)
}

<#
    Returns the one Visual Studio 2026 Insiders instance, or throws.
    -InstallationPath, when given, must be the path of an installed Insiders instance.
#>
function Resolve-VbNextInsidersInstance([string]$InstallationPath) {
    $all = Get-VbNextVisualStudioInstances

    if ($InstallationPath) {
        $wanted = ConvertTo-VbNextNormalizedPath $InstallationPath
        $byPath = @($all | Where-Object { (ConvertTo-VbNextNormalizedPath $_.installationPath) -ieq $wanted })
        if ($byPath.Count -eq 0) {
            throw "No Visual Studio instance is installed at '$InstallationPath'. Installed instances:`n  " + (($all | ForEach-Object { Format-VbNextInstance $_ }) -join "`n  ")
        }
        $candidates = $byPath
    }
    else {
        $candidates = @($all | Where-Object { $_.channelId -eq $script:VbNextInsidersChannelId })
        if ($candidates.Count -eq 0) {
            throw "No Visual Studio 2026 Insiders instance (channel '$script:VbNextInsidersChannelId') is installed. Vb.Next experimental integration runs only in Insiders."
        }
        if ($candidates.Count -gt 1) {
            throw "More than one Insiders instance is installed. Pass -InstallationPath with one of:`n  " + (($candidates | ForEach-Object { Format-VbNextInstance $_ }) -join "`n  ")
        }
    }

    $selected = $candidates[0]
    if (-not (Test-VbNextInsidersInstance $selected)) {
        throw "Refusing to use $(Format-VbNextInstance $selected). Vb.Next experimental integration targets only Visual Studio 2026 Insiders (channel '$script:VbNextInsidersChannelId', prerelease, version 18)."
    }

    $installDir = ConvertTo-VbNextNormalizedPath $selected.installationPath
    $devenv = Join-Path $installDir 'Common7\IDE\devenv.exe'
    if (-not (Test-Path $devenv)) {
        throw "devenv.exe was not found at '$devenv'."
    }

    $msbuild = Join-Path $installDir 'MSBuild\Current\Bin\amd64\MSBuild.exe'
    if (-not (Test-Path $msbuild)) {
        $msbuild = Join-Path $installDir 'MSBuild\Current\Bin\MSBuild.exe'
    }

    return [pscustomobject]@{
        InstanceId          = $selected.instanceId
        InstallationPath    = $installDir
        InstallationVersion = $selected.installationVersion
        ChannelId           = $selected.channelId
        IsPrerelease        = $selected.isPrerelease
        MajorVersion        = $script:VbNextVisualStudioMajorVersion
        DevEnv              = $devenv
        MSBuild             = $msbuild
        All                 = $all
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

# The per-instance experimental hive folder, for example %LOCALAPPDATA%\Microsoft\VisualStudio\18.0_e34b10deRoslynDev.
function Get-VbNextHivePath($Instance, [string]$RootSuffix) {
    Test-VbNextRootSuffix $RootSuffix
    $major = [int]($Instance.InstallationVersion.Split('.')[0])
    if (-not $major) { $major = [int]($Instance.installationVersion.Split('.')[0]) }
    $instanceId = if ($Instance.InstanceId) { $Instance.InstanceId } else { $Instance.instanceId }
    return Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\$major.0_$instanceId$RootSuffix"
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
