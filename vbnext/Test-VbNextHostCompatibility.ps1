<#
    Static compatibility scan between one exactly identified Visual Studio host and a Vb.Next experimental
    deployment (tools\HostCompatScan.cs). Metadata only: nothing is loaded into Visual Studio and nothing is launched.

    The scan covers assembly identities, fully qualified type identities (following type forwarders), member
    signatures, deployment .pkgdef binding redirects and their codeBase targets, host devenv.exe.config and in-box
    .pkgdef binding redirects (every entry, including both StreamJsonRpc ranges), and MEF export contract types where
    the attributes can be decoded, in both directions. Findings are classified as Blocking,
    BoundedKnownLimitation:Razor, OutsideScanRoot, or Advisory; every finding is reported.
    Static inspection does not establish runtime MEF composition or ServiceHub compatibility.

    Two ways to name the scan target:
      -HostProfile and -InstanceId only     the host and the experimental hive come from the machine-local host pin.
                                            -RecordStaticChecked records the result in the pin when the scan has no
                                            Blocking finding and the current identity matches the pin.
      plus -InstallationPath, -ProductId,   an explicit host and deployment folder (for example before a deployment).
      -InstallationVersion, -DeploymentPath Nothing is recorded.

    Binding model: in pin mode the hive's merged devenv.exe.config is used when it exists (Visual Studio writes it at
    the first launch of the hive); in explicit mode -MergedConfigPath may name one. Without it, references that a
    deployment redirect could retarget are reported as Advisory:BindingMergeUnknown and must be re-checked after the
    first launch.

    The scanner is compiled with the selected installation's own csc.exe (MSBuild\Current\Bin\Roslyn) against the
    System.Reflection.Metadata it ships, into a new work folder. -OutputDirectory must be new or empty.
#>
[CmdletBinding(DefaultParameterSetName = 'Pin')]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('Stable', 'Insiders')]
    [string]$HostProfile,
    [Parameter(Mandatory = $true)]
    [string]$InstanceId,
    [Parameter(Mandatory = $true, ParameterSetName = 'Explicit')]
    [string]$InstallationPath,
    [Parameter(Mandatory = $true, ParameterSetName = 'Explicit')]
    [string]$ProductId,
    [Parameter(Mandatory = $true, ParameterSetName = 'Explicit')]
    [string]$InstallationVersion,
    [Parameter(Mandatory = $true, ParameterSetName = 'Explicit')]
    [string]$DeploymentPath,
    [Parameter(ParameterSetName = 'Explicit')]
    [string]$MergedConfigPath,
    [Parameter(Mandatory = $true)]
    [string]$OutputDirectory,
    [Parameter(ParameterSetName = 'Pin')]
    [switch]$RecordStaticChecked,
    [string]$WorkDirectory = (Join-Path ([System.IO.Path]::GetTempPath()) ("VbNextHostCompat\" + [Guid]::NewGuid().ToString('N')))
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'VbNext.VisualStudio.ps1')

$rootSuffix = Resolve-VbNextProfileRootSuffix $HostProfile ''
$pin = $null
$pinPath = $null
if ($PSCmdlet.ParameterSetName -eq 'Pin') {
    $pinPath = Get-VbNextPinPath $InstanceId $rootSuffix
    $pin = Read-VbNextPin $pinPath
    if ($pin.hostProfile -cne $HostProfile -or $pin.host.instanceId -cne $InstanceId) { throw "The host pin '$pinPath' does not belong to $HostProfile $InstanceId. Refused." }
    $vs = Resolve-VbNextHostInstance -HostProfile $HostProfile -InstanceId $InstanceId -InstallationPath $pin.host.installationPath -ProductId $pin.host.productId -InstallationVersion $pin.host.installationVersion
    $hive = Get-VbNextHivePath $vs $rootSuffix
    Assert-VbNextExperimentalHiveTarget $vs $rootSuffix $hive
    $deploymentRoot = Join-Path $hive 'Extensions\Microsoft'
    # Visual Studio writes the hive's merged binding configuration when the hive is first configured (first launch).
    $hiveConfig = Join-Path $hive 'devenv.exe.config'
    $MergedConfigPath = if (Test-Path -LiteralPath $hiveConfig) { $hiveConfig } else { $null }
}
else {
    $vs = Resolve-VbNextHostInstance -HostProfile $HostProfile -InstanceId $InstanceId -InstallationPath $InstallationPath -ProductId $ProductId -InstallationVersion $InstallationVersion
    $deploymentRoot = ConvertTo-VbNextNormalizedPath $DeploymentPath
}
if (-not (Test-Path -LiteralPath $deploymentRoot -PathType Container)) { throw "The deployment folder '$deploymentRoot' does not exist." }

if (Test-Path -LiteralPath $OutputDirectory) {
    if (@(Get-ChildItem -LiteralPath $OutputDirectory -Force).Count) { throw "The output folder '$OutputDirectory' is not empty. Refused." }
}
else { [void](New-Item -ItemType Directory -Path $OutputDirectory) }
if (Test-Path -LiteralPath $WorkDirectory) { throw "The work folder '$WorkDirectory' already exists. Refused." }
[void](New-Item -ItemType Directory -Path $WorkDirectory)

# Build the scanner with the host's own compiler and metadata reader.
$csc = Join-Path $vs.InstallationPath 'MSBuild\Current\Bin\Roslyn\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { throw "csc.exe was not found at '$csc'." }
$referenceRoot = Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2'
if (-not (Test-Path -LiteralPath $referenceRoot)) { throw ".NET Framework 4.7.2 reference assemblies were not found at '$referenceRoot'." }
$publicAssemblies = Join-Path $vs.InstallationPath 'Common7\IDE\PublicAssemblies'
$dependencies = @('System.Reflection.Metadata', 'System.Collections.Immutable', 'System.Memory', 'System.Runtime.CompilerServices.Unsafe', 'System.Buffers', 'System.Numerics.Vectors')
$redirects = @()
$dependencyLines = @()
foreach ($d in $dependencies) {
    $file = Get-Item -LiteralPath (Join-Path $publicAssemblies "$d.dll") -ErrorAction SilentlyContinue
    if (-not $file) { $file = Get-ChildItem -LiteralPath (Join-Path $vs.InstallationPath 'Common7\IDE') -Recurse -Filter "$d.dll" -ErrorAction SilentlyContinue | Sort-Object FullName | Select-Object -First 1 }
    if (-not $file) { throw "Scanner dependency $d.dll was not found in '$($vs.InstallationPath)'." }
    Copy-Item -LiteralPath $file.FullName -Destination $WorkDirectory
    $name = [System.Reflection.AssemblyName]::GetAssemblyName((Join-Path $WorkDirectory "$d.dll"))
    $token = [System.BitConverter]::ToString($name.GetPublicKeyToken()).Replace('-', '').ToLowerInvariant()
    $redirects += "<dependentAssembly><assemblyIdentity name=`"$d`" publicKeyToken=`"$token`" culture=`"neutral`"/><bindingRedirect oldVersion=`"0.0.0.0-$($name.Version)`" newVersion=`"$($name.Version)`"/></dependentAssembly>"
    $dependencyLines += "$d $($name.Version) $($file.FullName) $((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash)"
}
$source = Join-Path $PSScriptRoot 'tools\HostCompatScan.cs'
$exe = Join-Path $WorkDirectory 'HostCompatScan.exe'
$references = @('mscorlib.dll', 'System.dll', 'System.Core.dll', 'System.Xml.dll', 'Facades\netstandard.dll', 'Facades\System.Runtime.dll') | ForEach-Object { "/r:$(Join-Path $referenceRoot $_)" }
$references += $dependencies | ForEach-Object { "/r:$(Join-Path $WorkDirectory "$_.dll")" }
$buildOutput = & $csc /nologo /noconfig /nostdlib /deterministic /t:exe /langversion:latest "/out:$exe" @references $source 2>&1
if ($LASTEXITCODE -ne 0) { throw "The scanner did not compile (exit $LASTEXITCODE):`n$($buildOutput -join "`n")" }
[System.IO.File]::WriteAllText("$exe.config", "<?xml version=`"1.0`"?><configuration><startup><supportedRuntime version=`"v4.0`" sku=`".NETFramework,Version=v4.7.2`"/></startup><runtime><assemblyBinding xmlns=`"urn:schemas-microsoft-com:asm.v1`">$($redirects -join '')</assemblyBinding></runtime></configuration>", [System.Text.UTF8Encoding]::new($false))

$textReport = Join-Path $OutputDirectory 'hostcompat-scan.txt'
$jsonReport = Join-Path $OutputDirectory 'hostcompat-scan.json'
$hostIdentity = Get-VbNextHostIdentity $vs
$deploymentIdentity = $null
if ($PSCmdlet.ParameterSetName -eq 'Pin') { $deploymentIdentity = Get-VbNextDeploymentIdentity $hive } else { $inventory = Get-VbNextFolderDigest $deploymentRoot }

$scanArguments = @($vs.InstallationPath, $deploymentRoot, $textReport, $jsonReport)
if ($MergedConfigPath) {
    if (-not (Test-Path -LiteralPath $MergedConfigPath -PathType Leaf)) { throw "The merged configuration '$MergedConfigPath' does not exist." }
    $scanArguments += (ConvertTo-VbNextNormalizedPath $MergedConfigPath)
}
& $exe @scanArguments
if ($LASTEXITCODE -ne 0) { throw "HostCompatScan failed with exit code $LASTEXITCODE." }
$result = Get-Content -LiteralPath $jsonReport -Raw | ConvertFrom-Json

$meta = [ordered]@{
    hostProfile         = $HostProfile
    mode                = $PSCmdlet.ParameterSetName
    host                = $hostIdentity
    deploymentRoot      = $deploymentRoot
    deploymentIdentity  = $deploymentIdentity
    deploymentInventory = $(if ($deploymentIdentity) { $deploymentIdentity.inventoryDigest } else { $inventory.Digest })
    scanner             = [ordered]@{ source = $source; sourceSha256 = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash; exeSha256 = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash; csc = $csc; cscFileVersion = (Get-Item -LiteralPath $csc).VersionInfo.FileVersion; dependencies = $dependencyLines }
    mergedConfig        = $(if ($MergedConfigPath) { [ordered]@{ path = $MergedConfigPath; sha256 = (Get-FileHash -LiteralPath $MergedConfigPath -Algorithm SHA256).Hash } } else { 'none: the hive has no merged devenv.exe.config yet (written at first launch); shared-dependency retargets are Advisory:BindingMergeUnknown' })
    reports             = [ordered]@{ text = $textReport; textSha256 = (Get-FileHash -LiteralPath $textReport -Algorithm SHA256).Hash; json = $jsonReport; jsonSha256 = (Get-FileHash -LiteralPath $jsonReport -Algorithm SHA256).Hash }
    result              = [ordered]@{ blocking = $result.blocking; boundedRazor = $result.boundedRazor; outsideScanRoot = $result.outsideScanRoot; outOfProcess = $result.outOfProcess; advisory = $result.advisory; findingCount = $result.findingCount }
    limitations         = 'Static metadata only. Runtime MEF composition, ServiceHub process compatibility, assembly-resolve handlers, and load-context behavior are not established by this scan.'
}
$metaPath = Join-Path $OutputDirectory 'hostcompat-scan-meta.json'
[System.IO.File]::WriteAllText($metaPath, ($meta | ConvertTo-Json -Depth 12), [System.Text.UTF8Encoding]::new($false))

Write-Host "Host:        $($vs.InstanceId) $($vs.InstallationVersion) $($vs.ChannelId) $($vs.ProductId)"
Write-Host "Deployment:  $deploymentRoot ($($meta.deploymentInventory))"
Write-Host "Merged:      $(if ($MergedConfigPath) { $MergedConfigPath } else { 'none (binding merge unknown until first launch)' })"
Write-Host "Result:      blocking=$($result.blocking) boundedRazor=$($result.boundedRazor) outsideScanRoot=$($result.outsideScanRoot) outOfProcess=$($result.outOfProcess) advisory=$($result.advisory) findings=$($result.findingCount)"
Write-Host "Reports:     $textReport"
Write-Host "             $jsonReport"
Write-Host "             $metaPath"

if ($RecordStaticChecked) {
    $summary = "HostCompatScan: blocking=$($result.blocking) boundedRazor=$($result.boundedRazor) outsideScanRoot=$($result.outsideScanRoot) outOfProcess=$($result.outOfProcess) advisory=$($result.advisory) mergedConfig=$(if ($MergedConfigPath) { 'yes' } else { 'none' }). Static only; runtime composition and ServiceHub not established."
    $updated = Set-VbNextPinStaticChecked -PinPath $pinPath -CurrentHostIdentity $hostIdentity -CurrentDeploymentIdentity $deploymentIdentity -ScanReportPath $metaPath -BlockingFindings ([int]$result.blocking) -Summary $summary
    Write-Host "Host pin:    $pinPath status $($updated.verification.status)"
}
