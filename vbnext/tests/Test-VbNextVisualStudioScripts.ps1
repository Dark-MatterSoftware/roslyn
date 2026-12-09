<#
    Self-contained tests for VbNext.VisualStudio.ps1 (host profiles, exact host resolution, root-suffix and hive
    guards, host pins, launch decisions, recovery guard, and child-process environment isolation).

    Every test uses mock vswhere instances and fixture files under a new work folder. LOCALAPPDATA is pointed at
    that folder for the duration of the run (this process only) and restored afterwards, so no real Visual Studio
    instance, hive, pin, or environment variable is read or changed. Nothing is launched except one child
    PowerShell process that prints its environment.

    Exit code 0 when every test passes, 1 otherwise. Usage:
      powershell -NoProfile -ExecutionPolicy Bypass -File vbnext\tests\Test-VbNextVisualStudioScripts.ps1
#>
[CmdletBinding()]
param(
    [string]$WorkRoot = (Join-Path ([System.IO.Path]::GetTempPath()) ("VbNextScriptTests\" + [Guid]::NewGuid().ToString('N')))
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\VbNext.VisualStudio.ps1')

$script:passed = 0
$script:failed = 0
$script:results = New-Object System.Collections.Generic.List[string]

function Test-Case([string]$Name, [scriptblock]$Body, [string]$Throws) {
    $outcome = $null
    try {
        & $Body | Out-Null
        if ($Throws) { $outcome = "FAIL (expected an error matching '$Throws', none was thrown)" } else { $outcome = 'PASS' }
    }
    catch {
        $message = $_.Exception.Message
        if ($Throws -and $message -match $Throws) { $outcome = 'PASS' }
        elseif ($Throws) { $outcome = "FAIL (error did not match '$Throws': $message)" }
        else { $outcome = "FAIL ($message)" }
    }
    if ($outcome -eq 'PASS') { $script:passed++ } else { $script:failed++ }
    $line = "$outcome  $Name"
    $script:results.Add($line)
    Write-Host $line
}
function Assert-True($Condition, [string]$Message) { if (-not $Condition) { throw "Assertion failed: $Message" } }

if (Test-Path -LiteralPath $WorkRoot) { throw "Work folder '$WorkRoot' already exists." }
[void](New-Item -ItemType Directory -Path $WorkRoot)
$savedLocalAppData = $env:LOCALAPPDATA
$env:LOCALAPPDATA = Join-Path $WorkRoot 'local'
[void](New-Item -ItemType Directory -Path $env:LOCALAPPDATA)
$stateRoot = Join-Path $WorkRoot 'state'

function New-FixtureInstall([string]$Path, [string]$Tag) {
    $files = @('Common7\IDE\devenv.exe', 'MSBuild\Current\Bin\amd64\MSBuild.exe', 'MSBuild\Current\Bin\Roslyn\csc.exe') + $script:VbNextHostRoslynFiles + $script:VbNextHostProjectSystemFiles + @($script:VbNextHostConfigurationFile)
    foreach ($f in $files) {
        $full = Join-Path $Path $f
        [void](New-Item -ItemType Directory -Force -Path (Split-Path $full -Parent))
        [System.IO.File]::WriteAllText($full, "fixture $Tag $f")
    }
}
function New-FixtureDeployment([string]$Hive, [string]$Tag) {
    $root = Join-Path $Hive 'Extensions\Microsoft'
    foreach ($c in $script:VbNextDeployedComponents) {
        $full = Join-Path $root "$($c.Extension)\42.42.42.4242424\$($c.File)"
        [void](New-Item -ItemType Directory -Force -Path (Split-Path $full -Parent))
        [System.IO.File]::WriteAllText($full, "deployed $Tag $($c.File)")
    }
}

try {
    $stablePath = Join-Path $WorkRoot 'vs\Community'
    $insidersPath = Join-Path $WorkRoot 'vs\Insiders'
    New-FixtureInstall $stablePath 'stable'
    New-FixtureInstall $insidersPath 'insiders'
    $stableMock = [pscustomobject]@{ instanceId = 'aaaa0001'; installationPath = $stablePath; installationVersion = '18.13.12503.80'; channelId = 'VisualStudio.18.Release'; productId = 'Microsoft.VisualStudio.Product.Community'; isPrerelease = $false }
    $insidersMock = [pscustomobject]@{ instanceId = 'bbbb0002'; installationPath = $insidersPath; installationVersion = '18.14.12504.191'; channelId = 'VisualStudio.18.Preview'; productId = 'Microsoft.VisualStudio.Product.Community'; isPrerelease = $true }
    $mocks = @($stableMock, $insidersMock)
    $community = 'Microsoft.VisualStudio.Product.Community'
    $resolveStable = { Resolve-VbNextHostInstance -HostProfile Stable -InstanceId 'aaaa0001' -InstallationPath $stablePath -ProductId $community -InstallationVersion '18.13.12503.80' -Instances $mocks }

    # ---------------- Resolution ----------------
    Test-Case 'Stable resolution selects the exact Release instance' { $vs = & $resolveStable; Assert-True ($vs.InstanceId -eq 'aaaa0001' -and $vs.ChannelId -eq 'VisualStudio.18.Release' -and $vs.HostProfile -eq 'Stable') 'stable instance' }
    Test-Case 'Insiders resolution selects the exact Preview instance' { $vs = Resolve-VbNextHostInstance -HostProfile Insiders -InstanceId 'bbbb0002' -InstallationPath $insidersPath -ProductId $community -InstallationVersion '18.14.12504.191' -Instances $mocks; Assert-True ($vs.InstanceId -eq 'bbbb0002' -and $vs.IsPrerelease) 'insiders instance' }
    Test-Case 'Wrong instance ID is refused (no other instance is selected)' { Resolve-VbNextHostInstance -HostProfile Stable -InstanceId 'cccc0003' -InstallationPath $stablePath -ProductId $community -InstallationVersion '18.13.12503.80' -Instances $mocks } 'Expected exactly one Visual Studio instance'
    Test-Case 'Wrong channel is refused (Stable profile on the Insiders instance; no Stable-to-Insiders fallback)' { Resolve-VbNextHostInstance -HostProfile Stable -InstanceId 'bbbb0002' -InstallationPath $insidersPath -ProductId $community -InstallationVersion '18.14.12504.191' -Instances $mocks } "channel is 'VisualStudio.18.Preview'"
    Test-Case 'Wrong channel is refused (Insiders profile on the Release instance)' { Resolve-VbNextHostInstance -HostProfile Insiders -InstanceId 'aaaa0001' -InstallationPath $stablePath -ProductId $community -InstallationVersion '18.13.12503.80' -Instances $mocks } "channel is 'VisualStudio.18.Release'"
    Test-Case 'Wrong installation path is refused' { Resolve-VbNextHostInstance -HostProfile Stable -InstanceId 'aaaa0001' -InstallationPath $insidersPath -ProductId $community -InstallationVersion '18.13.12503.80' -Instances $mocks } 'installation path is'
    Test-Case 'Changed installation version is refused' { Resolve-VbNextHostInstance -HostProfile Stable -InstanceId 'aaaa0001' -InstallationPath $stablePath -ProductId $community -InstallationVersion '18.13.12503.79' -Instances $mocks } 'installation version is'
    Test-Case 'Wrong product is refused' { Resolve-VbNextHostInstance -HostProfile Stable -InstanceId 'aaaa0001' -InstallationPath $stablePath -ProductId 'Microsoft.VisualStudio.Product.Enterprise' -InstallationVersion '18.13.12503.80' -Instances $mocks } 'product is'
    Test-Case 'Duplicate instance IDs are refused' { Resolve-VbNextHostInstance -HostProfile Stable -InstanceId 'aaaa0001' -InstallationPath $stablePath -ProductId $community -InstallationVersion '18.13.12503.80' -Instances @($stableMock, $stableMock) } 'found 2'
    Test-Case 'No automatic fallback: a newer Release instance is never chosen for a mismatched request' {
        $newer = [pscustomobject]@{ instanceId = 'dddd0004'; installationPath = $insidersPath; installationVersion = '18.15.1.1'; channelId = 'VisualStudio.18.Release'; productId = $community; isPrerelease = $false }
        Resolve-VbNextHostInstance -HostProfile Stable -InstanceId 'aaaa0001' -InstallationPath $stablePath -ProductId $community -InstallationVersion '18.13.99999.1' -Instances @($stableMock, $newer)
    } 'No other instance is selected'
    Test-Case 'Unknown or wrong-case profile is refused' { Get-VbNextHostProfile 'stable' } 'Unknown host profile'

    # ---------------- Root suffix and hive guards ----------------
    $vsStable = & $resolveStable
    $vsInsiders = Resolve-VbNextHostInstance -HostProfile Insiders -InstanceId 'bbbb0002' -InstallationPath $insidersPath -ProductId $community -InstallationVersion '18.14.12504.191' -Instances $mocks
    Test-Case 'Stable profile uses VbNextStable by default' { Assert-True ((Resolve-VbNextProfileRootSuffix Stable '') -ceq 'VbNextStable') 'suffix' }
    Test-Case 'Insiders profile uses RoslynDev by default' { Assert-True ((Resolve-VbNextProfileRootSuffix Insiders '') -ceq 'RoslynDev') 'suffix' }
    Test-Case 'October hive refusal: RoslynDev suffix on the Stable profile' { Resolve-VbNextProfileRootSuffix Stable 'RoslynDev' } 'Unexpected root suffix'
    Test-Case 'October hive refusal: <release id>RoslynDev is not the Stable target hive' { Assert-VbNextExperimentalHiveTarget $vsStable 'VbNextStable' (Join-Path $env:LOCALAPPDATA 'Microsoft\VisualStudio\18.0_aaaa0001RoslynDev') } 'is not the experimental hive'
    Test-Case 'Unexpected root suffix is refused' { Resolve-VbNextProfileRootSuffix Stable 'VbNextP2' } 'Unexpected root suffix'
    Test-Case 'Wrong-case root suffix is refused' { Resolve-VbNextProfileRootSuffix Stable 'vbnextstable' } 'Unexpected root suffix'
    Test-Case 'Normal-hive refusal: empty suffix' { Test-VbNextRootSuffix '' } 'normal Visual Studio hive'
    Test-Case 'Normal-hive refusal: normal hive path' { Assert-VbNextExperimentalHiveTarget $vsStable 'VbNextStable' (Join-Path $env:LOCALAPPDATA 'Microsoft\VisualStudio\18.0_aaaa0001') } 'is not the experimental hive'
    Test-Case 'Unsafe suffix with a path separator is refused' { Test-VbNextRootSuffix '..\x' } 'not a safe'
    Test-Case 'Stable hive path is <major>.0_<id>VbNextStable' { Assert-True ((Split-Path (Get-VbNextHivePath $vsStable 'VbNextStable') -Leaf) -ceq '18.0_aaaa0001VbNextStable') 'hive leaf' }
    Test-Case 'Protected hives exclude only the target' {
        foreach ($h in '18.0_aaaa0001', '18.0_aaaa0001RoslynDev', '18.0_bbbb0002RoslynDev', '18.0_aaaa0001VbNextStable') { [void](New-Item -ItemType Directory -Force -Path (Join-Path $env:LOCALAPPDATA "Microsoft\VisualStudio\$h")) }
        $p = @(Get-VbNextProtectedHives $vsStable 'VbNextStable' | ForEach-Object { Split-Path $_ -Leaf })
        Assert-True ($p.Count -eq 3 -and $p -notcontains '18.0_aaaa0001VbNextStable' -and $p -contains '18.0_aaaa0001RoslynDev' -and $p -contains '18.0_aaaa0001') "protected: $($p -join ',')"
    }

    # ---------------- Pins ----------------
    $stableHive = Get-VbNextHivePath $vsStable 'VbNextStable'
    New-FixtureDeployment $stableHive 'stable'
    $hostIdentity = Get-VbNextHostIdentity $vsStable
    $deploymentIdentity = Get-VbNextDeploymentIdentity $stableHive
    $commit = '0123456789abcdef0123456789abcdef01234567'
    function New-TestPin { New-VbNextPin -HostProfile Stable -HostIdentity (Get-VbNextHostIdentity $vsStable) -RootSuffix 'VbNextStable' -HivePath $stableHive -SourceCommit $commit -SourceTreeClean $true -DeploymentIdentity (Get-VbNextDeploymentIdentity $stableHive) -RollbackKind 'PriorAbsence' -RollbackLocation 'absent before deployment' }
    $pinPath = Get-VbNextPinPath 'aaaa0001' 'VbNextStable' $stateRoot

    Test-Case 'A new pin is Unverified and round-trips through an atomic write' {
        $written = Write-VbNextPin $pinPath (New-TestPin)
        Assert-True ($written.verification.status -ceq 'Unverified') 'status'
        $again = Read-VbNextPin $pinPath
        Assert-True ($again.host.instanceId -ceq 'aaaa0001' -and $again.deployment.rootSuffix -ceq 'VbNextStable' -and @($again.deployment.components).Count -eq $script:VbNextDeployedComponents.Count) 'content'
        Assert-True (@(Get-ChildItem -LiteralPath $stateRoot -Force -Filter '*.tmp').Count -eq 0) 'no temporary files left'
    }
    Test-Case 'Pin records every required field group' {
        $p = Read-VbNextPin $pinPath
        Assert-True ($p.schemaVersion -eq 1 -and $p.hostProfile -and $p.host.channelId -and $p.host.productId -and $p.host.installationPath -and $p.host.installationVersion) 'host identity'
        Assert-True (@($p.host.inBoxRoslyn).Count -eq $script:VbNextHostRoslynFiles.Count -and @($p.host.projectSystem).Count -eq 2 -and $p.host.hostConfiguration.sha256) 'host files'
        Assert-True ($p.deployment.hivePath -and $p.deployment.sourceCommit -and $p.deployment.inventoryDigest -and $p.rollback.kind -and $p.rollback.location -and $p.createdAt -and $p.verification.statusAt) 'deployment and rollback'
    }
    Test-Case 'Missing pin fails closed' { Read-VbNextPin (Join-Path $stateRoot 'none.pin.json') } 'No host pin exists'
    Test-Case 'Malformed pin fails closed' { $bad = Join-Path $stateRoot 'malformed.pin.json'; [System.IO.File]::WriteAllText($bad, '{ "schemaVersion": 1, "host": '); Read-VbNextPin $bad } 'malformed'
    Test-Case 'Incomplete pin (no in-box Roslyn identities) fails closed' {
        $p = ConvertTo-VbNextMutablePin (Read-VbNextPin $pinPath); $p.host.PSObject.Properties.Remove('inBoxRoslyn')
        $bad = Join-Path $stateRoot 'incomplete1.pin.json'; [System.IO.File]::WriteAllText($bad, ($p | ConvertTo-Json -Depth 30)); Read-VbNextPin $bad
    } 'incomplete or invalid'
    Test-Case 'Incomplete pin (no source commit) fails closed' {
        $p = ConvertTo-VbNextMutablePin (Read-VbNextPin $pinPath); $p.deployment.sourceCommit = ''
        $bad = Join-Path $stateRoot 'incomplete2.pin.json'; [System.IO.File]::WriteAllText($bad, ($p | ConvertTo-Json -Depth 30)); Read-VbNextPin $bad
    } 'sourceCommit'
    Test-Case 'Pin with an unexpected root suffix is invalid' {
        $p = ConvertTo-VbNextMutablePin (Read-VbNextPin $pinPath); $p.deployment.rootSuffix = 'RoslynDev'
        $bad = Join-Path $stateRoot 'suffix.pin.json'; [System.IO.File]::WriteAllText($bad, ($p | ConvertTo-Json -Depth 30)); Read-VbNextPin $bad
    } 'rootSuffix'
    Test-Case 'Pin with an unknown status is invalid' {
        $p = ConvertTo-VbNextMutablePin (Read-VbNextPin $pinPath); $p.verification.status = 'Accepted'
        $bad = Join-Path $stateRoot 'status.pin.json'; [System.IO.File]::WriteAllText($bad, ($p | ConvertTo-Json -Depth 30)); Read-VbNextPin $bad
    } 'not a verification state'
    Test-Case 'Pin claiming OwnerSmokeAccepted without acceptance evidence is invalid' {
        $p = ConvertTo-VbNextMutablePin (Read-VbNextPin $pinPath); Add-VbNextPinHistory $p 'OwnerSmokeAccepted' 'test' 'forged'
        $bad = Join-Path $stateRoot 'forged.pin.json'; [System.IO.File]::WriteAllText($bad, ($p | ConvertTo-Json -Depth 30)); Read-VbNextPin $bad
    } 'requires StaticCompatibilityScan evidence'
    Test-Case 'An invalid pin is never written and the existing pin is unchanged' {
        $before = (Get-FileHash -LiteralPath $pinPath).Hash
        $p = ConvertTo-VbNextMutablePin (Read-VbNextPin $pinPath); $p.host.instanceId = 'XYZ'
        $threw = $false; try { [void](Write-VbNextPin $pinPath $p) } catch { $threw = $true }
        Assert-True $threw 'write refused'
        Assert-True ((Get-FileHash -LiteralPath $pinPath).Hash -eq $before) 'pin unchanged'
        Assert-True (@(Get-ChildItem -LiteralPath $stateRoot -Force -Filter '*.tmp').Count -eq 0) 'no temporary files left'
    }

    # ---------------- Launch decisions ----------------
    $evidence = Join-Path $WorkRoot 'scan-meta.json'
    [System.IO.File]::WriteAllText($evidence, '{"blocking":0}')
    function Get-Decision($Pin, $Mode, $Reason, $Ack, $HostId, $DeploymentId) {
        if (-not $HostId) { $HostId = Get-VbNextHostIdentity $vsStable }
        if (-not $DeploymentId) { $DeploymentId = Get-VbNextDeploymentIdentity $stableHive }
        Get-VbNextLaunchDecision -Pin $Pin -CurrentHostIdentity $HostId -CurrentDeploymentIdentity $DeploymentId -Mode $Mode -Reason $Reason -Acknowledgement $Ack
    }
    $reason = 'H3 owner smoke verification of the Stable deployment'

    Test-Case 'Unverified pin: ordinary launch refused' { $d = Get-Decision (Read-VbNextPin $pinPath) 'Ordinary'; Assert-True (-not $d.Allowed -and ($d.Refusals -join ' ') -match 'require OwnerSmokeAccepted') 'refused' }
    Test-Case 'Unverified pin: verification launch refused (no static evidence)' { $d = Get-Decision (Read-VbNextPin $pinPath) 'Verification' $reason; Assert-True (-not $d.Allowed -and ($d.Refusals -join ' ') -match 'StaticCompatibilityScan') 'refused' }
    Test-Case 'Static scan with blocking findings does not record StaticChecked' { Set-VbNextPinStaticChecked -PinPath $pinPath -CurrentHostIdentity $hostIdentity -CurrentDeploymentIdentity $deploymentIdentity -ScanReportPath $evidence -BlockingFindings 1 -Summary 'x' } 'blocking finding'
    Test-Case 'Static scan records StaticChecked, never OwnerSmokeAccepted' { $p = Set-VbNextPinStaticChecked -PinPath $pinPath -CurrentHostIdentity $hostIdentity -CurrentDeploymentIdentity $deploymentIdentity -ScanReportPath $evidence -BlockingFindings 0 -Summary 'clean'; Assert-True ($p.verification.status -ceq 'StaticChecked') 'status' }
    Test-Case 'StaticChecked pin: ordinary launch refused' { $d = Get-Decision (Read-VbNextPin $pinPath) 'Ordinary'; Assert-True (-not $d.Allowed) 'refused' }
    Test-Case 'StaticChecked pin: verification launch allowed with reason, evidence, and matching identity' { $d = Get-Decision (Read-VbNextPin $pinPath) 'Verification' $reason; Assert-True ($d.Allowed) "allowed: $($d.Refusals -join '; ')" }
    Test-Case 'Verification launch requires a reason' { $d = Get-Decision (Read-VbNextPin $pinPath) 'Verification' 'short'; Assert-True (-not $d.Allowed -and ($d.Refusals -join ' ') -match 'Reason') 'refused' }
    Test-Case 'Verification launch refused when the static evidence changed' {
        [System.IO.File]::WriteAllText($evidence, '{"blocking":0,"edited":true}')
        try { $d = Get-Decision (Read-VbNextPin $pinPath) 'Verification' $reason; Assert-True (-not $d.Allowed -and ($d.Refusals -join ' ') -match 'changed after it was recorded') 'refused' }
        finally { [System.IO.File]::WriteAllText($evidence, '{"blocking":0}') }
    }
    Test-Case 'Diagnostic launch requires the exact acknowledgement' { $d = Get-Decision (Read-VbNextPin $pinPath) 'Diagnostic' $reason 'DIAGNOSTIC aaaa0001'; Assert-True (-not $d.Allowed) 'refused' }
    Test-Case 'Diagnostic launch requires a reason' { $d = Get-Decision (Read-VbNextPin $pinPath) 'Diagnostic' '' 'DIAGNOSTIC aaaa0001VbNextStable'; Assert-True (-not $d.Allowed) 'refused' }
    Test-Case 'Recorded launch session moves StaticChecked to DiagnosticLaunched, unaccepted' {
        $d = Get-Decision (Read-VbNextPin $pinPath) 'Verification' $reason
        $p = Add-VbNextPinSession $pinPath $d $reason 'devenv /rootSuffix VbNextStable /log' $null
        Assert-True ($p.verification.status -ceq 'DiagnosticLaunched' -and @($p.sessions).Count -eq 1 -and $p.sessions[0].accepted -eq $false) 'session'
    }
    Test-Case 'A recorded session keeps its ActivityLog file in sessionRecord and is not accepted (no automatic acceptance)' {
        $d = Get-Decision (Read-VbNextPin $pinPath) 'Verification' $reason
        $log = Join-Path $stateRoot 'logs\aaaa0001VbNextStable\ActivityLog-verification-20261209T120000000Z-0123456789ab.xml'
        $p = Add-VbNextPinSession $pinPath $d $reason "`"devenv.exe`" /rootSuffix VbNextStable `"C:\Fixture\P.vbproj`" /log `"$log`"" $log
        $last = @($p.sessions)[-1]
        Assert-True (@($p.sessions).Count -eq 2 -and $last.sessionRecord -ceq $log -and $last.accepted -eq $false) 'session record'
        Assert-True ($p.verification.status -ceq 'DiagnosticLaunched' -and -not (@($p.verification.history) | Where-Object { $_.status -ceq 'OwnerSmokeAccepted' })) 'status not accepted'
    }
    Test-Case 'DiagnosticLaunched pin: ordinary launch still refused' { $d = Get-Decision (Read-VbNextPin $pinPath) 'Ordinary'; Assert-True (-not $d.Allowed) 'refused' }
    Test-Case 'Owner acceptance refuses a wrong confirmation' { $smoke = Join-Path $WorkRoot 'smoke.md'; [System.IO.File]::WriteAllText($smoke, 'smoke'); Set-VbNextHostOwnerSmokeAccepted -PinPath $pinPath -CurrentHostIdentity $hostIdentity -CurrentDeploymentIdentity $deploymentIdentity -AcceptedBy 'Owner' -SmokeResultsPath $smoke -Confirmation 'yes' } 'exact confirmation'
    Test-Case 'Owner acceptance refuses an Unverified pin' {
        $other = Get-VbNextPinPath 'aaaa0001' 'VbNextStable' (Join-Path $WorkRoot 'state2')
        [void](Write-VbNextPin $other (New-TestPin))
        Set-VbNextHostOwnerSmokeAccepted -PinPath $other -CurrentHostIdentity $hostIdentity -CurrentDeploymentIdentity $deploymentIdentity -AcceptedBy 'Owner' -SmokeResultsPath (Join-Path $WorkRoot 'smoke.md') -Confirmation 'I ACCEPT OWNER SMOKE FOR aaaa0001VbNextStable'
    } 'requires StaticChecked or DiagnosticLaunched'
    $acceptedPin = Join-Path $WorkRoot 'accepted.pin.json'
    Test-Case 'Explicit owner acceptance (fixture only) records OwnerSmokeAccepted' {
        Copy-Item -LiteralPath $pinPath -Destination $acceptedPin
        $p = Set-VbNextHostOwnerSmokeAccepted -PinPath $acceptedPin -CurrentHostIdentity $hostIdentity -CurrentDeploymentIdentity $deploymentIdentity -AcceptedBy 'Owner' -SmokeResultsPath (Join-Path $WorkRoot 'smoke.md') -Confirmation 'I ACCEPT OWNER SMOKE FOR aaaa0001VbNextStable'
        Assert-True ($p.verification.status -ceq 'OwnerSmokeAccepted' -and $p.verification.ownerAcceptance.acceptedBy -ceq 'Owner') 'accepted'
    }
    Test-Case 'OwnerSmokeAccepted pin with matching identity: ordinary launch allowed' { $d = Get-Decision (Read-VbNextPin $acceptedPin) 'Ordinary'; Assert-True ($d.Allowed) "allowed: $($d.Refusals -join '; ')" }
    Test-Case 'Changed in-box Roslyn hash invalidates ordinary launch' {
        $file = Join-Path $stablePath $script:VbNextHostRoslynFiles[0]; $orig = [System.IO.File]::ReadAllText($file)
        [System.IO.File]::WriteAllText($file, 'patched by an update')
        try { $d = Get-Decision (Read-VbNextPin $acceptedPin) 'Ordinary'; Assert-True (-not $d.Allowed -and @($d.HostDifferences | Where-Object { $_ -match 'inBoxRoslyn\[0\]\.sha256' }).Count -eq 1) "refused: $($d.HostDifferences -join '; ')" }
        finally { [System.IO.File]::WriteAllText($file, $orig) }
    }
    Test-Case 'Changed host version invalidates ordinary launch' {
        $h = Get-VbNextHostIdentity $vsStable; $h.installationVersion = '18.13.99999.1'
        $d = Get-Decision (Read-VbNextPin $acceptedPin) 'Ordinary' -HostId $h; Assert-True (-not $d.Allowed -and ($d.HostDifferences -join ' ') -match 'installationVersion') 'refused'
    }
    Test-Case 'Changed host configuration invalidates ordinary launch' {
        $file = Join-Path $stablePath $script:VbNextHostConfigurationFile; $orig = [System.IO.File]::ReadAllText($file)
        [System.IO.File]::WriteAllText($file, 'changed config')
        try { $d = Get-Decision (Read-VbNextPin $acceptedPin) 'Ordinary'; Assert-True (-not $d.Allowed -and ($d.HostDifferences -join ' ') -match 'hostConfiguration') 'refused' }
        finally { [System.IO.File]::WriteAllText($file, $orig) }
    }
    Test-Case 'Changed deployment identity invalidates ordinary launch' {
        $file = Join-Path $stableHive 'Extensions\Microsoft\Roslyn Compilers\42.42.42.4242424\vbc.exe'; $orig = [System.IO.File]::ReadAllText($file)
        [System.IO.File]::WriteAllText($file, 'redeployed')
        try { $d = Get-Decision (Read-VbNextPin $acceptedPin) 'Ordinary'; Assert-True (-not $d.Allowed -and $d.DeploymentDifferences.Count -gt 0) 'refused' }
        finally { [System.IO.File]::WriteAllText($file, $orig) }
    }
    Test-Case 'Extra deployed file invalidates ordinary launch' {
        $file = Join-Path $stableHive 'Extensions\Microsoft\Roslyn Compilers\42.42.42.4242424\extra.dll'
        [System.IO.File]::WriteAllText($file, 'extra')
        try { $d = Get-Decision (Read-VbNextPin $acceptedPin) 'Ordinary'; Assert-True (-not $d.Allowed -and ($d.DeploymentDifferences -join ' ') -match 'inventory') 'refused' }
        finally { Remove-Item -LiteralPath $file }
    }
    Test-Case 'Diagnostic launch on a changed host is allowed with acknowledgement and reports the differences' {
        $h = Get-VbNextHostIdentity $vsStable; $h.installationVersion = '18.13.99999.1'
        $d = Get-Decision (Read-VbNextPin $acceptedPin) 'Diagnostic' $reason 'DIAGNOSTIC aaaa0001VbNextStable' -HostId $h
        Assert-True ($d.Allowed -and $d.HostDifferences.Count -gt 0) 'allowed with differences'
    }
    Test-Case 'Diagnostic session on a changed identity does not change the status' {
        $copy = Join-Path $WorkRoot 'diag.pin.json'; Copy-Item -LiteralPath $acceptedPin -Destination $copy
        $h = Get-VbNextHostIdentity $vsStable; $h.installationVersion = '18.13.99999.1'
        $d = Get-Decision (Read-VbNextPin $copy) 'Diagnostic' $reason 'DIAGNOSTIC aaaa0001VbNextStable' -HostId $h
        $p = Add-VbNextPinSession $copy $d $reason 'devenv' $null
        Assert-True ($p.verification.status -ceq 'OwnerSmokeAccepted' -and $p.sessions[@($p.sessions).Count - 1].hostMatched -eq $false) 'status kept, mismatch recorded'
    }

    # ---------------- Insiders 18.14 (known incompatible) ----------------
    $insidersHive = Get-VbNextHivePath $vsInsiders 'RoslynDev'
    New-FixtureDeployment $insidersHive 'insiders'
    $insidersPinPath = Get-VbNextPinPath 'bbbb0002' 'RoslynDev' $stateRoot
    Test-Case 'Insiders 18.14 with an accepted pin: ordinary launch refused as known incompatible' {
        $p = New-VbNextPin -HostProfile Insiders -HostIdentity (Get-VbNextHostIdentity $vsInsiders) -RootSuffix 'RoslynDev' -HivePath $insidersHive -SourceCommit $commit -SourceTreeClean $true -DeploymentIdentity (Get-VbNextDeploymentIdentity $insidersHive) -RollbackKind 'PriorAbsence' -RollbackLocation 'fixture'
        [void](Write-VbNextPin $insidersPinPath $p)
        [void](Set-VbNextPinStaticChecked -PinPath $insidersPinPath -CurrentHostIdentity (Get-VbNextHostIdentity $vsInsiders) -CurrentDeploymentIdentity (Get-VbNextDeploymentIdentity $insidersHive) -ScanReportPath $evidence -BlockingFindings 0 -Summary 'fixture')
        [void](Set-VbNextHostOwnerSmokeAccepted -PinPath $insidersPinPath -CurrentHostIdentity (Get-VbNextHostIdentity $vsInsiders) -CurrentDeploymentIdentity (Get-VbNextDeploymentIdentity $insidersHive) -AcceptedBy 'Owner' -SmokeResultsPath (Join-Path $WorkRoot 'smoke.md') -Confirmation 'I ACCEPT OWNER SMOKE FOR bbbb0002RoslynDev')
        $d = Get-VbNextLaunchDecision -Pin (Read-VbNextPin $insidersPinPath) -CurrentHostIdentity (Get-VbNextHostIdentity $vsInsiders) -CurrentDeploymentIdentity (Get-VbNextDeploymentIdentity $insidersHive) -Mode Ordinary
        Assert-True (-not $d.Allowed -and $d.KnownIncompatible -and ($d.Refusals -join ' ') -match 'known incompatible') 'refused'
    }
    Test-Case 'Insiders 18.14: verification launch refused as known incompatible' {
        $d = Get-VbNextLaunchDecision -Pin (Read-VbNextPin $insidersPinPath) -CurrentHostIdentity (Get-VbNextHostIdentity $vsInsiders) -CurrentDeploymentIdentity (Get-VbNextDeploymentIdentity $insidersHive) -Mode Verification -Reason $reason
        Assert-True (-not $d.Allowed -and $d.KnownIncompatible) 'refused'
    }
    Test-Case 'Insiders 18.14: diagnostic launch allowed only with acknowledgement' {
        $d1 = Get-VbNextLaunchDecision -Pin (Read-VbNextPin $insidersPinPath) -CurrentHostIdentity (Get-VbNextHostIdentity $vsInsiders) -CurrentDeploymentIdentity (Get-VbNextDeploymentIdentity $insidersHive) -Mode Diagnostic -Reason $reason
        $d2 = Get-VbNextLaunchDecision -Pin (Read-VbNextPin $insidersPinPath) -CurrentHostIdentity (Get-VbNextHostIdentity $vsInsiders) -CurrentDeploymentIdentity (Get-VbNextDeploymentIdentity $insidersHive) -Mode Diagnostic -Reason $reason -Acknowledgement 'DIAGNOSTIC bbbb0002RoslynDev'
        Assert-True ((-not $d1.Allowed) -and $d2.Allowed) 'diagnostic gate'
    }

    # ---------------- Recovery guard ----------------
    Test-Case 'Cross-instance rollback is refused (Insiders generation onto Stable)' { Assert-VbNextRecoveryApplicable (Read-VbNextPin $pinPath) ([pscustomobject]@{ instanceId = 'bbbb0002'; rootSuffix = 'RoslynDev' }) } 'Cross-instance rollback is refused'
    Test-Case 'Cross-suffix rollback is refused (October RoslynDev generation onto VbNextStable)' { Assert-VbNextRecoveryApplicable (Read-VbNextPin $pinPath) ([pscustomobject]@{ instanceId = 'aaaa0001'; rootSuffix = 'RoslynDev' }) } 'Cross-instance rollback is refused'
    Test-Case 'Recovery record without identity is refused' { Assert-VbNextRecoveryApplicable (Read-VbNextPin $pinPath) ([pscustomobject]@{ path = 'x' }) } 'no instance ID'
    Test-Case 'Matching recovery record is accepted by the guard' { Assert-VbNextRecoveryApplicable (Read-VbNextPin $pinPath) ([pscustomobject]@{ instanceId = 'aaaa0001'; rootSuffix = 'VbNextStable' }) }

    # ---------------- Environment isolation ----------------
    Test-Case 'Launch environment names the Vb.Next SDK and the Stable hive' {
        $e = Get-VbNextLaunchEnvironment $vsStable 'VbNextStable' 'D:\sdk' 'C:\Windows'
        Assert-True ($e['DOTNET_ROOT'] -eq 'D:\sdk' -and $e['DOTNET_MULTILEVEL_LOOKUP'] -eq '0' -and $e['PATH'] -eq 'D:\sdk;C:\Windows' -and $e['RoslynHive'] -ceq 'VisualStudio.18.0_aaaa0001VbNextStable' -and $e['DOTNET_MSBUILD_SDK_RESOLVER_CLI_DIR'] -eq 'D:\sdk') 'environment'
    }
    Test-Case 'Child process inherits the launch environment and the caller gets its values back' {
        $marker = 'VbNextTest_' + [Guid]::NewGuid().ToString('N')
        $before = [Environment]::GetEnvironmentVariable('RoslynHive', 'Process')
        $values = [ordered]@{ RoslynHive = $marker; DOTNET_MULTILEVEL_LOOKUP = '0' }
        $hostExe = (Get-Process -Id $PID).Path
        $seen = Invoke-VbNextWithProcessEnvironment $values { & $hostExe -NoProfile -Command '[Environment]::GetEnvironmentVariable(''RoslynHive'')' }
        Assert-True ("$seen".Trim() -eq $marker) "child saw '$seen'"
        Assert-True ([Environment]::GetEnvironmentVariable('RoslynHive', 'Process') -eq $before) 'restored'
    }
    Test-Case 'Environment is restored when the launch fails' {
        $before = [Environment]::GetEnvironmentVariable('DOTNET_ROOT', 'Process')
        $threw = $false
        try { Invoke-VbNextWithProcessEnvironment ([ordered]@{ DOTNET_ROOT = 'X:\none' }) { throw 'launch failed' } } catch { $threw = $true }
        Assert-True ($threw -and [Environment]::GetEnvironmentVariable('DOTNET_ROOT', 'Process') -eq $before) 'restored after failure'
    }
    Test-Case 'Absent variables stay absent after restore' {
        $name = 'VBNEXT_TEST_ABSENT_' + [Guid]::NewGuid().ToString('N')
        Invoke-VbNextWithProcessEnvironment ([ordered]@{ $name = 'set' }) { }
        Assert-True ($null -eq [Environment]::GetEnvironmentVariable($name, 'Process')) 'absent'
    }

    # ---------------- No acceptance through deployment or scanning ----------------
    Test-Case 'New pins are always Unverified' { $p = New-TestPin; Assert-True ($p.verification.status -ceq 'Unverified' -and @($p.verification.history).Count -eq 1) 'unverified' }
    Test-Case 'Static evidence on an accepted pin is added without changing status' {
        $p = Set-VbNextPinStaticChecked -PinPath $acceptedPin -CurrentHostIdentity $hostIdentity -CurrentDeploymentIdentity $deploymentIdentity -ScanReportPath $evidence -BlockingFindings 0 -Summary 'rescan'
        Assert-True ($p.verification.status -ceq 'OwnerSmokeAccepted') 'status unchanged'
    }
    Test-Case 'Static scan refuses to record on a changed deployment' {
        $file = Join-Path $stableHive 'Extensions\Microsoft\Roslyn Compilers\42.42.42.4242424\csc.exe'; $orig = [System.IO.File]::ReadAllText($file)
        [System.IO.File]::WriteAllText($file, 'changed')
        try { Set-VbNextPinStaticChecked -PinPath $pinPath -CurrentHostIdentity $hostIdentity -CurrentDeploymentIdentity (Get-VbNextDeploymentIdentity $stableHive) -ScanReportPath $evidence -BlockingFindings 0 -Summary 'x' }
        finally { [System.IO.File]::WriteAllText($file, $orig) }
    } 'does not match the pin'
    Test-Case 'Library exposes no generic status setter or force switch' {
        $names = @(Get-Command -CommandType Function | Where-Object { $_.Name -like '*VbNext*' } | ForEach-Object { $_.Name })
        Assert-True (-not ($names | Where-Object { $_ -match 'Force|SetStatus|Set-VbNextPinStatus|Bypass' })) "functions: $($names -join ',')"
        foreach ($n in $names) { foreach ($p in (Get-Command $n).Parameters.Keys) { if ($p -match '^(Force|Bypass|SkipVerification|AcceptUnverified)$') { throw "$n has parameter $p" } } }
    }
}
finally {
    $env:LOCALAPPDATA = $savedLocalAppData
}

Write-Host ''
Write-Host "Tests: $($script:passed + $script:failed), passed: $script:passed, failed: $script:failed"
Write-Host "Work folder (fixtures only): $WorkRoot"
if ($script:failed) { exit 1 }
exit 0
