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
                           identity match. Starts devenv with /log and a launcher-chosen ActivityLog file, prints an
                           UNACCEPTED VERIFICATION SESSION banner, and records the session in the pin. It never
                           records owner acceptance.
      -Diagnostic          investigation of an unverified, changed, or incompatible host. Requires -Reason and
                           -DiagnosticAcknowledgement 'DIAGNOSTIC <instance id><suffix>'. Identity differences are
                           printed and recorded, not ignored. Starts devenv with /log and a launcher-chosen
                           ActivityLog file. Not a general force-launch: it needs an existing pin and uses only that
                           pin's experimental hive.

    The launch target is -Project (a .vbproj, .csproj, .sln, or .slnx file that exists; the default is
    samples\HelloVbNext\HelloVbNext.vbproj) or, with -NoProject, nothing. The devenv command line is

      devenv.exe /rootSuffix <suffix> ["<project or solution>"] [/log "<ActivityLog file>"]

    /log takes the name of its log file as the next argument and must be the last switch on the command line
    (https://learn.microsoft.com/en-us/visualstudio/ide/reference/log-devenv-exe), so it always comes last,
    after the project, with its own file name. Verification and diagnostic launches write the ActivityLog to a
    new file in a launcher-controlled folder for the host,
    %LOCALAPPDATA%\VbNext\hosts\logs\<instance id><suffix>\ActivityLog-<mode>-<UTC time>-<random>.xml. The name
    is never derived from the project. The path is refused when it leaves that folder, passes through a
    junction or symbolic link, is not an .xml file with the generated name, equals the project or solution, or
    already exists; there is no user-supplied log path. The pin's session record names the ActivityLog file.

    A verification or diagnostic launch on a matching identity moves StaticChecked to DiagnosticLaunched. Only
    Set-VbNextHostOwnerSmokeAccepted, with explicit owner acceptance evidence, records OwnerSmokeAccepted.

    The repo's global.json pins a .NET 11 preview SDK that lives in %LOCALAPPDATA%\dotnet-vbnext, not in Program
    Files. The launched process inherits that SDK selection and RoslynHive. The calling process gets its previous
    DOTNET_ROOT, DOTNET_MSBUILD_SDK_RESOLVER_CLI_DIR, DOTNET_MULTILEVEL_LOOKUP, PATH, and RoslynHive back,
    including when launch fails.

    -DryRun makes every check (a refusal is a refusal in a dry run too) and prints the decision, the devenv
    command, and the ActivityLog file without starting Visual Studio, writing the pin, creating the log folder or
    file, or changing the environment.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('Stable', 'Insiders')]
    [string]$HostProfile,
    [Parameter(Mandatory = $true)]
    [string]$InstanceId,
    [string]$Project,
    [switch]$NoProject,
    [string]$SdkDir = (Join-Path $env:LOCALAPPDATA 'dotnet-vbnext'),
    [switch]$VerificationLaunch,
    [switch]$Diagnostic,
    [string]$Reason,
    [string]$DiagnosticAcknowledgement,
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'VbNext.VisualStudio.ps1')

# The launch target: the named project or solution, the default sample project, or nothing (-NoProject).
function Resolve-VbNextLaunchTarget([string]$Path) {
    if ([string]::IsNullOrWhiteSpace($Path)) { throw 'The project or solution path is empty. Refused.' }
    if ($Path.IndexOfAny([char[]]'"*?<>|') -ge 0 -or $Path -match '[\x00-\x1f]') { throw "The project or solution path '$Path' contains a character that is not allowed in a path. Refused." }
    $full = [System.IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path))
    if ($full.EndsWith('\')) { throw "The project or solution path '$Path' names a folder. Refused." }
    $extension = [System.IO.Path]::GetExtension($full).ToLowerInvariant()
    if (@('.vbproj', '.csproj', '.sln', '.slnx') -notcontains $extension) { throw "'$full' is not a .vbproj, .csproj, .sln, or .slnx file. Refused." }
    if (-not [System.IO.File]::Exists($full)) { throw "The project or solution '$full' does not exist. Refused." }
    return $full
}

# The folder that holds the ActivityLog files of one host and suffix. It is under the host state root and is
# never derived from the project.
function Get-VbNextActivityLogDirectory([string]$InstanceId, [string]$RootSuffix, [string]$StateRoot = (Get-VbNextHostStateRoot)) {
    if ($InstanceId -cnotmatch '^[0-9a-f]{8}$') { throw "Instance ID '$InstanceId' is not valid." }
    Test-VbNextRootSuffix $RootSuffix
    return Join-Path $StateRoot "logs\$InstanceId$RootSuffix"
}

# A new ActivityLog file name for one session: mode, UTC time to the millisecond, and a random part, so repeated
# sessions never share a file.
function New-VbNextActivityLogPath([string]$LogDirectory, [string]$Mode) {
    if (@('Verification', 'Diagnostic') -cnotcontains $Mode) { throw "Mode '$Mode' does not write an ActivityLog." }
    $stamp = [DateTime]::UtcNow.ToString('yyyyMMdd\THHmmssfff\Z', [System.Globalization.CultureInfo]::InvariantCulture)
    $unique = [Guid]::NewGuid().ToString('N').Substring(0, 12)
    return Join-Path $LogDirectory "ActivityLog-$($Mode.ToLowerInvariant())-$stamp-$unique.xml"
}

# Fails closed unless the ActivityLog path is a new, generated .xml file directly in the log folder, the folder is
# under the state root, nothing on the way is a junction or symbolic link, and the path is not the launch target.
function Assert-VbNextActivityLogPath([string]$LogPath, [string]$LogDirectory, [string]$StateRoot, [string]$TargetPath) {
    if ([string]::IsNullOrWhiteSpace($LogPath)) { throw 'No ActivityLog path was established. Refused.' }
    if ($LogPath.IndexOfAny([char[]]'"*?<>|') -ge 0 -or $LogPath -match '[\x00-\x1f]') { throw "The ActivityLog path '$LogPath' contains a character that is not allowed. Refused." }
    if ($LogPath -match '(^|[\\/])\.{1,2}([\\/]|$)') { throw "The ActivityLog path '$LogPath' contains a relative path segment. Refused." }
    $full = [System.IO.Path]::GetFullPath($LogPath)
    $directory = [System.IO.Path]::GetFullPath($LogDirectory).TrimEnd('\')
    $root = [System.IO.Path]::GetFullPath($StateRoot).TrimEnd('\')
    if (-not $directory.StartsWith("$root\", [StringComparison]::OrdinalIgnoreCase)) { throw "The ActivityLog folder '$directory' is not under the host state root '$root'. Refused." }
    if ([System.IO.Path]::GetDirectoryName($full) -ine $directory) { throw "The ActivityLog path '$full' is not directly in the ActivityLog folder '$directory'. Refused." }
    if ([System.IO.Path]::GetExtension($full) -cne '.xml') { throw "The ActivityLog path '$full' is not an .xml file. Refused." }
    if ([System.IO.Path]::GetFileName($full) -cnotmatch '^ActivityLog-(verification|diagnostic)-\d{8}T\d{9}Z-[0-9a-f]{12}\.xml$') { throw "The ActivityLog file name '$([System.IO.Path]::GetFileName($full))' is not a launcher-generated name. Refused." }
    if ($TargetPath -and $full -ieq [System.IO.Path]::GetFullPath($TargetPath)) { throw "The ActivityLog path '$full' is the project or solution. Refused." }
    $item = $directory
    while ($item.Length -ge $root.Length) {
        if ([System.IO.File]::Exists($item)) { throw "'$item' is a file, not a folder. Refused." }
        if ([System.IO.Directory]::Exists($item) -and (([System.IO.File]::GetAttributes($item) -band [System.IO.FileAttributes]::ReparsePoint) -ne 0)) {
            throw "'$item' is a junction or symbolic link; the ActivityLog folder must not be redirected. Refused."
        }
        $item = [System.IO.Path]::GetDirectoryName($item)
        if (-not $item) { break }
    }
    if ([System.IO.File]::Exists($full) -or [System.IO.Directory]::Exists($full)) { throw "The ActivityLog path '$full' already exists; an existing file is never overwritten. Refused." }
    return $full
}

# The devenv arguments, in order: /rootSuffix <suffix>, then the launch target, then /log <file> as the last pair.
function Get-VbNextDevenvArguments([string]$Mode, [string]$RootSuffix, [string]$TargetPath, [string]$LogPath) {
    if (@('Ordinary', 'Verification', 'Diagnostic') -cnotcontains $Mode) { throw "Mode '$Mode' is not valid." }
    Test-VbNextRootSuffix $RootSuffix
    if ($Mode -eq 'Ordinary' -and $LogPath) { throw 'An ordinary launch does not write an ActivityLog.' }
    if ($Mode -ne 'Ordinary' -and -not $LogPath) { throw "A $($Mode.ToLowerInvariant()) launch needs an ActivityLog path. Refused." }
    $tokens = New-Object System.Collections.Generic.List[string]
    $tokens.Add('/rootSuffix'); $tokens.Add($RootSuffix)
    if ($TargetPath) { $tokens.Add($TargetPath) }
    if ($LogPath) { $tokens.Add('/log'); $tokens.Add($LogPath) }
    return , $tokens.ToArray()
}

# One command-line string for the arguments. A token that is not a plain switch or word is quoted. A quote
# character, a control character, or a trailing backslash would change how the quoted token is read, so those
# are refused.
function ConvertTo-VbNextCommandLine([string[]]$Tokens) {
    $parts = foreach ($token in $Tokens) {
        if ([string]::IsNullOrEmpty($token)) { throw 'An empty command-line argument is not allowed. Refused.' }
        if ($token.Contains('"') -or $token -match '[\x00-\x1f]') { throw "The argument '$token' contains a quote or control character. Refused." }
        if ($token -cmatch '^[/A-Za-z0-9._-]+$') { $token }
        else {
            if ($token.EndsWith('\')) { throw "The argument '$token' ends with a backslash. Refused." }
            "`"$token`""
        }
    }
    return ($parts -join ' ')
}

if ($NoProject -and $Project) { throw 'Choose either -Project or -NoProject, not both.' }
# $PSScriptRoot is empty in parameter defaults when Windows PowerShell 5.1 runs a script with -File, so the
# default project is resolved here.
if (-not $NoProject -and -not $Project) { $Project = Join-Path $PSScriptRoot 'samples\HelloVbNext\HelloVbNext.vbproj' }
$target = if ($NoProject) { $null } else { Resolve-VbNextLaunchTarget $Project }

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

# Verification and diagnostic launches write the ActivityLog to a new launcher-chosen file. Nothing is created
# until after the dry-run return.
$stateRoot = Get-VbNextHostStateRoot
$logDirectory = $null
$logPath = $null
if ($mode -ne 'Ordinary') {
    $logDirectory = Get-VbNextActivityLogDirectory $InstanceId $rootSuffix $stateRoot
    $logPath = Assert-VbNextActivityLogPath (New-VbNextActivityLogPath $logDirectory $mode) $logDirectory $stateRoot $target
}
# The one argument string: printed, recorded in the pin, and passed to Start-Process unchanged.
$arguments = ConvertTo-VbNextCommandLine (Get-VbNextDevenvArguments $mode $rootSuffix $target $logPath)
if ($mode -ne 'Ordinary') {
    Write-Host '=================================================================================='
    Write-Host " UNACCEPTED $($mode.ToUpperInvariant()) SESSION. This launch does not establish owner acceptance."
    Write-Host " Reason: $Reason"
    Write-Host '=================================================================================='
}
Write-Host "Target:        $(if ($target) { $target } else { '(none)' })"
if ($logPath) { Write-Host "ActivityLog:   $logPath" }
Write-Host "Command:       `"$($vs.DevEnv)`" $arguments"
Write-Host "SDK:           $SdkDir"

if ($DryRun) {
    Write-Host 'Dry run: Visual Studio was not started, the pin was not written, no ActivityLog folder or file was created, and no environment variable was changed.'
    return
}

if ($mode -ne 'Ordinary') {
    if (-not [System.IO.Directory]::Exists($logDirectory)) { [void](New-Item -ItemType Directory -Path $logDirectory) }
    # Checked again now that the folder exists: still not redirected, and the file still does not exist.
    $logPath = Assert-VbNextActivityLogPath $logPath $logDirectory $stateRoot $target
    $updated = Add-VbNextPinSession $pinPath $decision $Reason "`"$($vs.DevEnv)`" $arguments" $logPath
    Write-Host "Session recorded in the pin (status $($updated.verification.status))."
}

$environment = Get-VbNextLaunchEnvironment $vs $rootSuffix $SdkDir ([Environment]::GetEnvironmentVariable('PATH', 'Process'))
Invoke-VbNextWithProcessEnvironment $environment {
    Start-Process -FilePath $vs.DevEnv -ArgumentList $arguments
}
