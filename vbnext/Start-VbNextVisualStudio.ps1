<#
    Starts the experimental instance of one exactly identified Visual Studio host with the .NET SDK that builds
    Vb.Next, under a host profile (VbNext.VisualStudio.ps1): Stable (root suffix VbNextStable) or Insiders
    (root suffix RoslynDev).

    The expected host and deployment identity come from the machine-local host pin that Deploy-VbNextExtensions.ps1
    wrote (%LOCALAPPDATA%\VbNext\hosts\<instance id><suffix>.pin.json). A missing, malformed, incomplete, or
    mismatched pin fails closed. Nothing is chosen by "newest version", there is no fallback to another instance,
    and there is no fallback from Stable to Insiders.

    Launch modes:
      (default)            ordinary launch. Requires pin status OwnerSmokeAccepted and an exact match of the
                           current host and deployment identity. Never for a host version the profile marks known
                           incompatible (Insiders 18.14, FC-18.14).
      -VerificationLaunch  unaccepted owner verification session. Requires -Reason, recorded static compatibility
                           evidence whose file still matches its hash (status StaticChecked or later), and an exact
                           identity match. Starts devenv with /log, prints an UNACCEPTED VERIFICATION SESSION
                           banner, and records the session in the pin. It never records owner acceptance.
      -Diagnostic          investigation of an unverified, changed, or incompatible host. Requires -Reason and
                           -DiagnosticAcknowledgement 'DIAGNOSTIC <instance id><suffix>'. Identity differences are
                           printed and recorded, not ignored. Starts devenv with /log. Not a general force-launch:
                           it needs an existing pin and uses only that pin's experimental hive.

    A verification or diagnostic launch on a matching identity moves StaticChecked to DiagnosticLaunched. Only
    Set-VbNextHostOwnerSmokeAccepted, with explicit owner acceptance evidence, records OwnerSmokeAccepted.

    The repo's global.json pins a .NET 11 preview SDK that lives in %LOCALAPPDATA%\dotnet-vbnext, not in Program
    Files. The launched process inherits that SDK selection and RoslynHive. The calling process gets its previous
    DOTNET_ROOT, DOTNET_MSBUILD_SDK_RESOLVER_CLI_DIR, DOTNET_MULTILEVEL_LOOKUP, PATH, and RoslynHive back,
    including when launch fails.

    -DryRun makes every check (a refusal is a refusal in a dry run too) and prints the decision and the devenv
    command without starting Visual Studio, writing the pin, or changing the environment.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('Stable', 'Insiders')]
    [string]$HostProfile,
    [Parameter(Mandatory = $true)]
    [string]$InstanceId,
    [string]$Project,
    [string]$SdkDir = (Join-Path $env:LOCALAPPDATA 'dotnet-vbnext'),
    [switch]$VerificationLaunch,
    [switch]$Diagnostic,
    [string]$Reason,
    [string]$DiagnosticAcknowledgement,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'VbNext.VisualStudio.ps1')

# $PSScriptRoot is empty in parameter defaults when Windows PowerShell 5.1 runs a script with -File, so the
# default project is resolved here.
if (-not $Project) { $Project = Join-Path $PSScriptRoot 'samples\HelloVbNext\HelloVbNext.vbproj' }

if ($VerificationLaunch -and $Diagnostic) { throw 'Choose either -VerificationLaunch or -Diagnostic, not both.' }
$mode = if ($VerificationLaunch) { 'Verification' } elseif ($Diagnostic) { 'Diagnostic' } else { 'Ordinary' }

$rootSuffix = Resolve-VbNextProfileRootSuffix $HostProfile ''
if (-not (Test-Path (Join-Path $SdkDir 'dotnet.exe'))) {
    throw "The Vb.Next .NET SDK was not found in '$SdkDir'."
}

# A host version the profile marks known incompatible is refused for ordinary and verification launches before
# anything else is read.
$hostProfileObject = Get-VbNextHostProfile $HostProfile
$instances = Get-VbNextVisualStudioInstances
$sameId = @($instances | Where-Object { $_.instanceId -ceq $InstanceId })
if ($mode -ne 'Diagnostic' -and $hostProfileObject.KnownIncompatibleVersionPattern) {
    foreach ($candidate in $sameId) {
        if ("$($candidate.installationVersion)" -match $hostProfileObject.KnownIncompatibleVersionPattern) {
            throw "Launch refused ($mode): Visual Studio $($candidate.installationVersion) ($InstanceId) is known incompatible with the $HostProfile deployment: $($hostProfileObject.KnownIncompatibleReason) Visual Studio was not started."
        }
    }
}

# The pin names the expected identity. Read-VbNextPin throws for a missing, malformed, or incomplete pin.
$pinPath = Get-VbNextPinPath $InstanceId $rootSuffix
$pin = Read-VbNextPin $pinPath
if ($pin.hostProfile -cne $HostProfile -or $pin.host.instanceId -cne $InstanceId -or $pin.deployment.rootSuffix -cne $rootSuffix) {
    throw "The host pin '$pinPath' records profile $($pin.hostProfile), instance $($pin.host.instanceId), suffix $($pin.deployment.rootSuffix); expected $HostProfile, $InstanceId, $rootSuffix. Refused."
}

# The instance with the pinned identity. Ordinary and verification launches need an exact match; a diagnostic
# launch accepts the same instance ID, channel, and path with a changed version or product, and reports it.
if ($mode -eq 'Diagnostic') {
    $same = $sameId
    if ($same.Count -ne 1) { throw "Expected exactly one Visual Studio instance with ID '$InstanceId', found $($same.Count). Refused." }
    $vs = Resolve-VbNextHostInstance -HostProfile $HostProfile -InstanceId $InstanceId -InstallationPath $pin.host.installationPath -ProductId $same[0].productId -InstallationVersion $same[0].installationVersion -Instances $instances
}
else {
    $vs = Resolve-VbNextHostInstance -HostProfile $HostProfile -InstanceId $InstanceId -InstallationPath $pin.host.installationPath -ProductId $pin.host.productId -InstallationVersion $pin.host.installationVersion -Instances $instances
}

$hive = Get-VbNextHivePath $vs $rootSuffix
Assert-VbNextExperimentalHiveTarget $vs $rootSuffix $hive
if ((ConvertTo-VbNextNormalizedPath $pin.deployment.hivePath) -ine (ConvertTo-VbNextNormalizedPath $hive)) {
    throw "The pin records hive '$($pin.deployment.hivePath)', but this instance's experimental hive is '$hive'. Refused."
}

$currentHost = Get-VbNextHostIdentity $vs
$currentDeployment = $null
$deploymentError = $null
try { $currentDeployment = Get-VbNextDeploymentIdentity $hive } catch { $deploymentError = $_.Exception.Message }

$decision = Get-VbNextLaunchDecision -Pin $pin -CurrentHostIdentity $currentHost -CurrentDeploymentIdentity $currentDeployment -Mode $mode -Reason $Reason -Acknowledgement $DiagnosticAcknowledgement

Write-Host "Host profile:  $HostProfile"
Write-Host "Visual Studio: $($vs.InstanceId) $($vs.InstallationVersion) channel=$($vs.ChannelId) product=$($vs.ProductId) path='$($vs.InstallationPath)'"
Write-Host "Hive:          $hive (exists: $(Test-Path $hive))"
Write-Host "Host pin:      $pinPath (status $($pin.verification.status))"
Write-Host "Mode:          $mode"
if ($deploymentError) { Write-Host "Deployment:    unreadable: $deploymentError" }
foreach ($d in $decision.HostDifferences) { Write-Host "Host changed:       $d" }
foreach ($d in $decision.DeploymentDifferences) { Write-Host "Deployment changed: $d" }

if (-not $decision.Allowed) {
    throw "Launch refused ($mode): $($decision.Refusals -join '; '). Visual Studio was not started."
}

$arguments = if ($mode -eq 'Ordinary') { "/rootSuffix $rootSuffix `"$Project`"" } else { "/rootSuffix $rootSuffix /log `"$Project`"" }
if ($mode -ne 'Ordinary') {
    Write-Host '=================================================================================='
    Write-Host " UNACCEPTED $($mode.ToUpperInvariant()) SESSION. This launch does not establish owner acceptance."
    Write-Host " Reason: $Reason"
    Write-Host " ActivityLog: $(Join-Path $env:APPDATA "Microsoft\VisualStudio\$(Split-Path $hive -Leaf)\ActivityLog.xml")"
    Write-Host '=================================================================================='
}
Write-Host "Command:       `"$($vs.DevEnv)`" $arguments"
Write-Host "SDK:           $SdkDir"

if ($DryRun) {
    Write-Host 'Dry run: Visual Studio was not started, the pin was not written, and no environment variable was changed.'
    return
}

if ($mode -ne 'Ordinary') {
    $updated = Add-VbNextPinSession $pinPath $decision $Reason "`"$($vs.DevEnv)`" $arguments" $null
    Write-Host "Session recorded in the pin (status $($updated.verification.status))."
}

$environment = Get-VbNextLaunchEnvironment $vs $rootSuffix $SdkDir ([Environment]::GetEnvironmentVariable('PATH', 'Process'))
Invoke-VbNextWithProcessEnvironment $environment {
    Start-Process -FilePath $vs.DevEnv -ArgumentList $arguments
}
