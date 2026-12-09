<#
    Self-contained tests for the devenv command line that Start-VbNextVisualStudio.ps1 builds, and for its
    ActivityLog destination (IDE-3C-H3-F1).

    devenv reads /log as "/Log NameOfLogFile": the next argument is the log file, and the switch must be the last
    one on the command line (https://learn.microsoft.com/en-us/visualstudio/ide/reference/log-devenv-exe). The
    tests split each command line with the Windows CommandLineToArgvW rules, read the arguments the way devenv
    reads /rootSuffix and /log, and check that the project or solution is opened, not taken as the log file.

    The construction tests evaluate the launcher's own "$arguments = ..." assignment, read from the script with the
    PowerShell parser, on controlled values. -DefectOnly runs only those tests, so they can also be run against an
    earlier launcher with -LauncherPath. Fixture projects are empty files in a new work folder; nothing opens them.
    Nothing is launched, no real Visual Studio instance, hive, or pin is read, and LOCALAPPDATA points at the work
    folder for the duration of the run (this process only).

    Exit code 0 when every test passes, 1 otherwise. Usage:
      powershell -NoProfile -ExecutionPolicy Bypass -File vbnext\tests\Test-VbNextLauncherArguments.ps1
#>
[CmdletBinding()]
param(
    [string]$LauncherPath,
    [switch]$DefectOnly,
    [string]$WorkRoot = (Join-Path ([System.IO.Path]::GetTempPath()) ("VbNextLauncherTests\" + [Guid]::NewGuid().ToString('N')))
)

$ErrorActionPreference = 'Stop'
# $PSScriptRoot is empty in parameter defaults under Windows PowerShell 5.1 -File.
if (-not $LauncherPath) { $LauncherPath = Join-Path $PSScriptRoot '..\Start-VbNextVisualStudio.ps1' }
$LauncherPath = [System.IO.Path]::GetFullPath($LauncherPath)
. (Join-Path (Split-Path $LauncherPath -Parent) 'VbNext.VisualStudio.ps1')

# The launcher's functions and its single "$arguments = ..." assignment, read with the PowerShell parser. The
# script itself is not run.
$tokensOut = $null; $parseErrors = $null
$launcherAst = [System.Management.Automation.Language.Parser]::ParseFile($LauncherPath, [ref]$tokensOut, [ref]$parseErrors)
if ($parseErrors -and $parseErrors.Count) { throw "The launcher '$LauncherPath' does not parse: $($parseErrors[0].Message)" }
foreach ($f in $launcherAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.FunctionDefinitionAst] }, $false)) {
    . ([scriptblock]::Create($f.Extent.Text))
}
$argumentAssignments = @($launcherAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.AssignmentStatementAst] -and $n.Left.Extent.Text -eq '$arguments' }, $true))

Add-Type -Namespace VbNextTests -Name CommandLine -MemberDefinition @'
[DllImport("shell32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
static extern IntPtr CommandLineToArgvW(string lpCmdLine, out int pNumArgs);
[DllImport("kernel32.dll")]
static extern IntPtr LocalFree(IntPtr hMem);
public static string[] Split(string commandLine) {
    int count;
    IntPtr argv = CommandLineToArgvW(commandLine, out count);
    if (argv == IntPtr.Zero) { throw new System.ComponentModel.Win32Exception(); }
    try {
        string[] result = new string[count];
        for (int i = 0; i < count; i++) { result[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(argv, i * IntPtr.Size)); }
        return result;
    }
    finally { LocalFree(argv); }
}
'@

$script:passed = 0
$script:failed = 0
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
    Write-Host "$outcome  $Name"
}
function Assert-True($Condition, [string]$Message) { if (-not $Condition) { throw "Assertion failed: $Message" } }

# The arguments devenv receives for "devenv.exe <arguments>" (the program name is dropped).
function Split-DevenvArguments([string]$Arguments) {
    $all = [VbNextTests.CommandLine]::Split("`"C:\VS\Common7\IDE\devenv.exe`" $Arguments")
    if ($all.Count -le 1) { return , @() }
    return , @($all[1..($all.Count - 1)])
}

# How devenv reads the arguments: /rootSuffix and /log each take the next argument; anything else that is not a
# switch is a file to open.
function Read-DevenvArguments([string[]]$Arguments) {
    $result = [ordered]@{ RootSuffix = $null; LogFile = $null; LogIndex = -1; LogCount = 0; Open = @(); Count = $Arguments.Count }
    $i = 0
    while ($i -lt $Arguments.Count) {
        $a = $Arguments[$i]
        if ($a -ieq '/rootSuffix') { $result.RootSuffix = if ($i + 1 -lt $Arguments.Count) { $Arguments[$i + 1] } else { $null }; $i += 2; continue }
        if ($a -ieq '/log') {
            $result.LogCount++; $result.LogIndex = $i
            $result.LogFile = if ($i + 1 -lt $Arguments.Count) { $Arguments[$i + 1] } else { $null }
            $i += 2; continue
        }
        if (-not $a.StartsWith('/')) { $result.Open += $a }
        $i++
    }
    return [pscustomobject]$result
}

# The rule this correction restores, for one command line.
function Assert-DevenvCommandLine([string]$Arguments, [string]$Mode, [string]$RootSuffix, [string]$Target, [string]$LogPath) {
    $split = Split-DevenvArguments $Arguments
    $read = Read-DevenvArguments $split
    Assert-True ($read.RootSuffix -ceq $RootSuffix) "root suffix '$($read.RootSuffix)', expected '$RootSuffix' (arguments: $Arguments)"
    if ($Target) {
        Assert-True ($read.LogFile -ine $Target) "the project or solution '$Target' was consumed by /log as its log file (arguments: $Arguments)"
        Assert-True ($read.Open.Count -eq 1 -and $read.Open[0] -ceq $Target) "devenv would open [$($read.Open -join '|')], expected exactly '$Target' (arguments: $Arguments)"
    }
    else {
        Assert-True ($read.Open.Count -eq 0) "devenv would open [$($read.Open -join '|')], expected nothing (arguments: $Arguments)"
    }
    if ($Mode -eq 'Ordinary') {
        Assert-True ($read.LogCount -eq 0) "an ordinary launch has /log (arguments: $Arguments)"
    }
    else {
        Assert-True ($read.LogCount -eq 1) "expected one /log, found $($read.LogCount) (arguments: $Arguments)"
        Assert-True ($read.LogIndex -eq $read.Count - 2) "/log with its file name is not the last pair (arguments: $Arguments)"
        Assert-True ($read.LogFile -ceq $LogPath) "/log receives '$($read.LogFile)', expected its own file '$LogPath' (arguments: $Arguments)"
    }
}

# Evaluates the launcher's "$arguments = ..." right-hand side with the given values.
function Invoke-LauncherArgumentConstruction([string]$Mode, [string]$RootSuffix, [string]$Target, [string]$LogPath) {
    Assert-True ($argumentAssignments.Count -eq 1) "expected one `$arguments assignment in the launcher, found $($argumentAssignments.Count)"
    $right = $argumentAssignments[0].Right.Extent.Text
    $block = [scriptblock]::Create("param(`$mode, `$rootSuffix, `$Project, `$target, `$logPath)`r`n$right")
    $targetValue = if ($Target) { $Target } else { [NullString]::Value }
    $logValue = if ($LogPath) { $LogPath } else { [NullString]::Value }
    return [string](& $block $Mode $RootSuffix $targetValue $targetValue $logValue)
}

if (Test-Path -LiteralPath $WorkRoot) { throw "Work folder '$WorkRoot' already exists." }
[void](New-Item -ItemType Directory -Path $WorkRoot)
$savedLocalAppData = $env:LOCALAPPDATA
$env:LOCALAPPDATA = Join-Path $WorkRoot 'local'
[void](New-Item -ItemType Directory -Path $env:LOCALAPPDATA)

function New-FixtureFile([string]$Path) {
    [void](New-Item -ItemType Directory -Force -Path (Split-Path $Path -Parent))
    [System.IO.File]::WriteAllText($Path, '<!-- launcher argument test fixture; never opened -->')
    return [System.IO.Path]::GetFullPath($Path)
}

try {
    $unicode = 'Pr' + [char]0x00FC + 'fung ' + [char]0x6D4B + [char]0x8BD5 + ' ' + [char]0x0391 + [char]0x03A9 + ' ' + [char]0xD83D + [char]0xDE00
    $fixtures = Join-Path $WorkRoot 'fixtures'
    $plainProject = New-FixtureFile (Join-Path $fixtures 'Plain\Plain.vbproj')
    $spacedProject = New-FixtureFile (Join-Path $fixtures 'Folder With Spaces\My Smoke App.vbproj')
    $spacedSolution = New-FixtureFile (Join-Path $fixtures 'Folder With Spaces\My Smoke Solution.sln')
    $unicodeProject = New-FixtureFile (Join-Path $fixtures "$unicode\$unicode.vbproj")
    $unicodeSolution = New-FixtureFile (Join-Path $fixtures "$unicode\$unicode.slnx")
    $csProject = New-FixtureFile (Join-Path $fixtures 'Cs\Cs App.csproj')
    $controlLog = Join-Path $WorkRoot 'local\VbNext\hosts\logs\aaaa0001VbNextStable\ActivityLog-verification-20261209T120000000Z-0123456789ab.xml'

    # ---------------- The H2 defect and the launcher's construction ----------------
    Test-Case 'Oracle: the H2 command line /rootSuffix VbNextStable /log "<project>" hands the project to /log' {
        $read = Read-DevenvArguments (Split-DevenvArguments "/rootSuffix VbNextStable /log `"$spacedProject`"")
        Assert-True ($read.LogFile -ceq $spacedProject -and $read.Open.Count -eq 0) 'the oracle must recognize the defect'
    }
    $cases = @(
        @{ Name = 'verification launch with a project'; Mode = 'Verification'; Target = $plainProject },
        @{ Name = 'diagnostic launch with a project'; Mode = 'Diagnostic'; Target = $plainProject },
        @{ Name = 'verification launch with a project path containing spaces'; Mode = 'Verification'; Target = $spacedProject },
        @{ Name = 'verification launch with a solution path containing spaces'; Mode = 'Verification'; Target = $spacedSolution },
        @{ Name = 'diagnostic launch with a Unicode project path'; Mode = 'Diagnostic'; Target = $unicodeProject },
        @{ Name = 'verification launch with a Unicode .slnx solution path'; Mode = 'Verification'; Target = $unicodeSolution },
        @{ Name = 'verification launch with a .csproj'; Mode = 'Verification'; Target = $csProject },
        @{ Name = 'verification launch without a project or solution'; Mode = 'Verification'; Target = $null },
        @{ Name = 'diagnostic launch without a project or solution'; Mode = 'Diagnostic'; Target = $null },
        @{ Name = 'ordinary launch with a project path containing spaces'; Mode = 'Ordinary'; Target = $spacedProject },
        @{ Name = 'ordinary launch with a Unicode project path'; Mode = 'Ordinary'; Target = $unicodeProject },
        @{ Name = 'ordinary launch without a project or solution'; Mode = 'Ordinary'; Target = $null })
    foreach ($c in $cases) {
        $log = if ($c.Mode -eq 'Ordinary') { $null } else { $controlLog.Replace('-verification-', "-$($c.Mode.ToLowerInvariant())-") }
        $mode = $c.Mode; $target = $c.Target
        Test-Case "Launcher construction: $($c.Name): project not consumed by /log; /log last with its own file" {
            $arguments = Invoke-LauncherArgumentConstruction $mode 'VbNextStable' $target $log
            Assert-DevenvCommandLine $arguments $mode 'VbNextStable' $target $log
        }
    }

    if (-not $DefectOnly) {
        # ---------------- One argument string ----------------
        Test-Case 'The launcher assigns $arguments once and prints, records, and starts exactly that string' {
            Assert-True ($argumentAssignments.Count -eq 1) 'one assignment'
            $starts = @($launcherAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Start-Process' }, $true))
            Assert-True ($starts.Count -eq 1 -and $starts[0].Extent.Text -match '-ArgumentList \$arguments\s*$') "Start-Process: $($starts | ForEach-Object { $_.Extent.Text })"
            $shown = @($launcherAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Write-Host' -and $n.Extent.Text -match 'Command:' }, $true))
            Assert-True ($shown.Count -eq 1 -and $shown[0].Extent.Text -match '\$\(\$vs\.DevEnv\)`" \$arguments"$') "Command line: $($shown | ForEach-Object { $_.Extent.Text })"
            $recorded = @($launcherAst.FindAll({ param($n) $n -is [System.Management.Automation.Language.CommandAst] -and $n.GetCommandName() -eq 'Add-VbNextPinSession' }, $true))
            Assert-True ($recorded.Count -eq 1 -and $recorded[0].Extent.Text -match '\$\(\$vs\.DevEnv\)`" \$arguments" \$logPath$') "session: $($recorded | ForEach-Object { $_.Extent.Text })"
        }
        Test-Case 'The command-line string splits back into exactly the argument list (spaces and Unicode)' {
            foreach ($t in @($plainProject, $spacedProject, $spacedSolution, $unicodeProject, $unicodeSolution)) {
                $list = Get-VbNextDevenvArguments 'Verification' 'VbNextStable' $t $controlLog
                $split = Split-DevenvArguments (ConvertTo-VbNextCommandLine $list)
                Assert-True (($split -join [char]0) -ceq ($list -join [char]0)) "round trip for '$t': [$($split -join '|')]"
            }
        }
        Test-Case 'Argument order is /rootSuffix, suffix, target, /log, log file' {
            $list = Get-VbNextDevenvArguments 'Diagnostic' 'VbNextStable' $spacedProject $controlLog
            Assert-True ((@($list) -join '|') -ceq "/rootSuffix|VbNextStable|$spacedProject|/log|$controlLog") ($list -join '|')
        }
        Test-Case 'Ordinary arguments are /rootSuffix, suffix, target (no /log)' {
            $list = Get-VbNextDevenvArguments 'Ordinary' 'VbNextStable' $plainProject ''
            Assert-True ((@($list) -join '|') -ceq "/rootSuffix|VbNextStable|$plainProject") ($list -join '|')
        }
        Test-Case 'An ordinary launch with an ActivityLog path is refused' { Get-VbNextDevenvArguments 'Ordinary' 'VbNextStable' $plainProject $controlLog } 'does not write an ActivityLog'
        Test-Case 'A verification launch without an ActivityLog path is refused' { Get-VbNextDevenvArguments 'Verification' 'VbNextStable' $plainProject '' } 'needs an ActivityLog path'
        Test-Case 'A diagnostic launch without an ActivityLog path is refused' { Get-VbNextDevenvArguments 'Diagnostic' 'VbNextStable' $null '' } 'needs an ActivityLog path'
        Test-Case 'An unsafe root suffix is refused in the arguments' { Get-VbNextDevenvArguments 'Ordinary' '' $plainProject '' } 'not a safe experimental hive suffix'
        Test-Case 'A quote in an argument is refused' { ConvertTo-VbNextCommandLine @('/rootSuffix', 'VbNextStable', 'C:\a"b\P.vbproj') } 'quote or control character'
        Test-Case 'A trailing backslash in a quoted argument is refused' { ConvertTo-VbNextCommandLine @('/rootSuffix', 'VbNextStable', 'C:\a b\') } 'ends with a backslash'
        Test-Case 'An empty argument is refused' { ConvertTo-VbNextCommandLine @('/rootSuffix', '') } 'empty command-line argument'

        # ---------------- Launch target ----------------
        Test-Case 'Launch target: an existing .vbproj, .csproj, .sln, and .slnx resolve to their full paths' {
            foreach ($t in @($plainProject, $csProject, $spacedSolution, $unicodeSolution, $unicodeProject)) { Assert-True ((Resolve-VbNextLaunchTarget $t) -ceq $t) $t }
        }
        Test-Case 'Launch target: a missing project is refused' { Resolve-VbNextLaunchTarget (Join-Path $fixtures 'Missing\Missing.vbproj') } 'does not exist'
        Test-Case 'Launch target: a source file is refused' { Resolve-VbNextLaunchTarget (New-FixtureFile (Join-Path $fixtures 'Src\Program.vb')) } 'is not a .vbproj'
        Test-Case 'Launch target: an .xml file is refused' { Resolve-VbNextLaunchTarget (New-FixtureFile (Join-Path $fixtures 'Src\ActivityLog.xml')) } 'is not a .vbproj'
        Test-Case 'Launch target: a folder is refused' { Resolve-VbNextLaunchTarget "$fixtures\Plain\" } 'names a folder'
        Test-Case 'Launch target: a quote is refused' { Resolve-VbNextLaunchTarget 'C:\a"b.vbproj' } 'not allowed in a path'
        Test-Case 'Launch target: an empty path is refused' { Resolve-VbNextLaunchTarget '' } 'is empty'

        # ---------------- ActivityLog destination ----------------
        $stateRoot = Get-VbNextHostStateRoot
        $logDirectory = Get-VbNextActivityLogDirectory 'aaaa0001' 'VbNextStable' $stateRoot
        Test-Case 'ActivityLog folder is <state root>\logs\<instance id><suffix>, outside every Visual Studio hive' {
            Assert-True ($logDirectory -ceq (Join-Path $stateRoot 'logs\aaaa0001VbNextStable')) $logDirectory
            Assert-True ($logDirectory -notmatch '\\Microsoft\\VisualStudio\\') 'not in a hive'
        }
        Test-Case 'ActivityLog folder: an invalid instance ID or suffix is refused' { Get-VbNextActivityLogDirectory 'AAAA0001' 'VbNextStable' $stateRoot } 'is not valid'
        Test-Case 'ActivityLog name is generated per session, never from the project' {
            $a = New-VbNextActivityLogPath $logDirectory 'Verification'
            $b = New-VbNextActivityLogPath $logDirectory 'Verification'
            $c = New-VbNextActivityLogPath $logDirectory 'Diagnostic'
            Assert-True ($a -cne $b -and $a -cne $c -and $b -cne $c) 'distinct'
            foreach ($p in @($a, $b, $c)) {
                Assert-True ((Split-Path $p -Parent) -ceq $logDirectory) "folder of $p"
                Assert-True ((Split-Path $p -Leaf) -cmatch '^ActivityLog-(verification|diagnostic)-\d{8}T\d{9}Z-[0-9a-f]{12}\.xml$') "name of $p"
                Assert-True ($p -notmatch 'Plain|Smoke|vbproj|sln') "derived from a project: $p"
            }
        }
        Test-Case 'Repeated sessions receive distinct ActivityLog files (100 names)' {
            $names = @(1..100 | ForEach-Object { New-VbNextActivityLogPath $logDirectory 'Verification' })
            Assert-True (@($names | Sort-Object -Unique).Count -eq 100) 'unique'
        }
        Test-Case 'An ordinary launch gets no ActivityLog name' { New-VbNextActivityLogPath $logDirectory 'Ordinary' } 'does not write an ActivityLog'
        Test-Case 'A generated ActivityLog path is accepted and nothing is created (dry-run safety)' {
            $p = New-VbNextActivityLogPath $logDirectory 'Verification'
            Assert-True ((Assert-VbNextActivityLogPath $p $logDirectory $stateRoot $spacedProject) -ceq $p) 'accepted'
            Assert-True (-not (Test-Path -LiteralPath $logDirectory) -and -not (Test-Path -LiteralPath $stateRoot)) 'no folder or file was created'
        }
        $logName = 'ActivityLog-verification-20261209T120000000Z-0123456789ab'
        foreach ($ext in @('.vbproj', '.csproj', '.sln', '.slnx', '.vb', '.cs', '.txt', '.json', '.XML', '')) {
            $bad = Join-Path $logDirectory "$logName$ext"
            Test-Case "ActivityLog path with extension '$ext' is refused" { Assert-VbNextActivityLogPath $bad $logDirectory $stateRoot $plainProject } 'is not an \.xml file'
        }
        Test-Case 'ActivityLog path with a name that is not generated is refused' { Assert-VbNextActivityLogPath (Join-Path $logDirectory 'ActivityLog.xml') $logDirectory $stateRoot $plainProject } 'not a launcher-generated name'
        Test-Case 'ActivityLog path equal to the project or solution is refused' {
            $p = Join-Path $logDirectory "$logName.xml"
            Assert-VbNextActivityLogPath $p $logDirectory $stateRoot $p.ToUpperInvariant()
        } 'is the project or solution'
        Test-Case 'ActivityLog path outside the ActivityLog folder is refused (project folder)' { Assert-VbNextActivityLogPath (Join-Path (Split-Path $plainProject -Parent) "$logName.xml") $logDirectory $stateRoot $plainProject } 'not directly in the ActivityLog folder'
        Test-Case 'ActivityLog path in a subfolder of the ActivityLog folder is refused' { Assert-VbNextActivityLogPath (Join-Path $logDirectory "sub\$logName.xml") $logDirectory $stateRoot $plainProject } 'not directly in the ActivityLog folder'
        Test-Case 'ActivityLog path with .. traversal is refused' { Assert-VbNextActivityLogPath "$logDirectory\..\aaaa0001VbNextStable\$logName.xml" $logDirectory $stateRoot $plainProject } 'relative path segment'
        Test-Case 'ActivityLog folder outside the host state root is refused' {
            $outside = Join-Path $WorkRoot 'elsewhere'
            Assert-VbNextActivityLogPath (Join-Path $outside "$logName.xml") $outside $stateRoot $plainProject
        } 'not under the host state root'
        Test-Case 'An existing file is never overwritten (refused; content unchanged)' {
            $p = Join-Path $logDirectory "$logName.xml"
            [void](New-Item -ItemType Directory -Force -Path $logDirectory)
            [System.IO.File]::WriteAllText($p, 'unrelated evidence')
            try { Assert-VbNextActivityLogPath $p $logDirectory $stateRoot $plainProject; throw 'not refused' }
            catch { if ($_.Exception.Message -notmatch 'already exists') { throw } }
            Assert-True ([System.IO.File]::ReadAllText($p) -ceq 'unrelated evidence') 'content unchanged'
            Remove-Item -LiteralPath $p
        }
        Test-Case 'An ActivityLog folder that is a junction is refused (redirection)' {
            $junctionTarget = Join-Path $WorkRoot 'redirect-target'
            [void](New-Item -ItemType Directory -Force -Path $junctionTarget)
            $junction = Join-Path $stateRoot 'logs\bbbb0002VbNextStable'
            [void](New-Item -ItemType Directory -Force -Path (Split-Path $junction -Parent))
            $out = & cmd.exe /c mklink /J "$junction" "$junctionTarget" 2>&1
            Assert-True ([System.IO.Directory]::Exists($junction)) "junction not created: $out"
            try { Assert-VbNextActivityLogPath (Join-Path $junction "$logName.xml") $junction $stateRoot $plainProject }
            finally { [System.IO.Directory]::Delete($junction) }
        } 'junction or symbolic link'
        Test-Case 'A file in place of the ActivityLog folder is refused' {
            $fileDir = Join-Path $stateRoot 'logs\cccc0003VbNextStable'
            [void](New-Item -ItemType Directory -Force -Path (Split-Path $fileDir -Parent))
            [System.IO.File]::WriteAllText($fileDir, 'not a folder')
            Assert-VbNextActivityLogPath (Join-Path $fileDir "$logName.xml") $fileDir $stateRoot $plainProject
        } 'is a file, not a folder'

        # ---------------- Dry run and pin ----------------
        Test-Case 'The launcher creates the ActivityLog folder only after the dry-run return, and records the log path' {
            $text = $launcherAst.Extent.Text
            $dryReturn = $text.IndexOf("if (`$DryRun) {")
            $create = $text.IndexOf('New-Item -ItemType Directory -Path $logDirectory')
            $session = $text.IndexOf('Add-VbNextPinSession $pinPath')
            Assert-True ($dryReturn -gt 0 -and $create -gt $dryReturn -and $session -gt $create) "order: dryrun $dryReturn, create $create, session $session"
            Assert-True (@([regex]::Matches($text, 'New-Item')).Count -eq 1) 'one New-Item'
        }
        Test-Case 'The launcher has no user-supplied log path parameter, and no force or acceptance switch' {
            $names = @($launcherAst.ParamBlock.Parameters | ForEach-Object { $_.Name.VariablePath.UserPath })
            Assert-True (-not ($names | Where-Object { $_ -match 'Log|Force|Bypass|Accept|Skip' })) "parameters: $($names -join ',')"
        }
    }
}
finally {
    $env:LOCALAPPDATA = $savedLocalAppData
}

Write-Host ''
Write-Host "Launcher: $LauncherPath"
Write-Host "Tests: $($script:passed + $script:failed), passed: $script:passed, failed: $script:failed"
Write-Host "Work folder (fixtures only): $WorkRoot"
if ($script:failed) { exit 1 }
exit 0
