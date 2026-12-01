<#
    Starts the RoslynDev instance of Visual Studio 2026 Insiders with the .NET SDK that builds Vb.Next.

    The instance is chosen by channel ID (VisualStudio.18.Preview), not by "newest version", and the script
    refuses any other instance, such as Visual Studio 2026 Release. Pass -InstallationPath to name the Insiders
    instance explicitly; it must be an installed Insiders instance. Pass -DryRun to print the chosen instance and
    the devenv command without starting Visual Studio or changing the environment.

    The repo's global.json pins a .NET 11 preview SDK that lives in %LOCALAPPDATA%\dotnet-vbnext,
    not in Program Files. The launched process inherits that SDK selection and RoslynHive.
    The calling process gets its previous DOTNET_ROOT, DOTNET_MSBUILD_SDK_RESOLVER_CLI_DIR,
    DOTNET_MULTILEVEL_LOOKUP, PATH, and RoslynHive back, including when launch fails.
    An empty or unsafe root suffix is rejected before anything starts.
#>
[CmdletBinding()]
param(
    [string]$Project = (Join-Path $PSScriptRoot 'samples\HelloVbNext\HelloVbNext.vbproj'),
    [string]$RootSuffix = 'RoslynDev',
    [string]$SdkDir = (Join-Path $env:LOCALAPPDATA 'dotnet-vbnext'),
    [string]$InstallationPath,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'VbNext.VisualStudio.ps1')

Test-VbNextRootSuffix $RootSuffix

if (-not (Test-Path (Join-Path $SdkDir 'dotnet.exe'))) {
    throw "The Vb.Next .NET SDK was not found in '$SdkDir'."
}

$vs = Resolve-VbNextInsidersInstance -InstallationPath $InstallationPath
$hive = Get-VbNextHivePath $vs $RootSuffix
$arguments = "/rootSuffix $RootSuffix `"$Project`""

Write-Host "Visual Studio: $($vs.InstanceId) $($vs.InstallationVersion) channel=$($vs.ChannelId) path='$($vs.InstallationPath)'"
Write-Host "Hive:          $hive (exists: $(Test-Path $hive))"
Write-Host "Command:       `"$($vs.DevEnv)`" $arguments"
Write-Host "SDK:           $SdkDir"

if ($DryRun) {
    Write-Host 'Dry run: Visual Studio was not started and no environment variable was changed.'
    return
}

$environmentNames = @(
    'DOTNET_ROOT',
    'DOTNET_MSBUILD_SDK_RESOLVER_CLI_DIR',
    'DOTNET_MULTILEVEL_LOOKUP',
    'PATH',
    'RoslynHive')
$savedEnvironment = Get-VbNextProcessEnvironment $environmentNames
try {
    $major = [int]($vs.InstallationVersion.Split('.')[0])
    $previousPath = $savedEnvironment['PATH']
    $sdkPath = if ([string]::IsNullOrEmpty($previousPath)) { $SdkDir } else { "$SdkDir;$previousPath" }
    [Environment]::SetEnvironmentVariable('DOTNET_ROOT', $SdkDir, 'Process')
    [Environment]::SetEnvironmentVariable('DOTNET_MSBUILD_SDK_RESOLVER_CLI_DIR', $SdkDir, 'Process')
    [Environment]::SetEnvironmentVariable('DOTNET_MULTILEVEL_LOOKUP', '0', 'Process')
    [Environment]::SetEnvironmentVariable('PATH', $sdkPath, 'Process')
    [Environment]::SetEnvironmentVariable('RoslynHive', "VisualStudio.$major.0_$($vs.InstanceId)$RootSuffix", 'Process')
    Start-Process -FilePath $vs.DevEnv -ArgumentList $arguments
}
finally {
    Set-VbNextProcessEnvironment $savedEnvironment
}
