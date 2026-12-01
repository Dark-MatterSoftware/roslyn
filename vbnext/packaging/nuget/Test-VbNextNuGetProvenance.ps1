<#
    Runs New-VbNextNuGetPackage.ps1 against temporary stages. The checks are the script's own
    throws and its successful pack, not a second copy of the parser.
#>
param([string]$CandidateDir = '')

$ErrorActionPreference = 'Stop'
$packScript = Join-Path $PSScriptRoot 'New-VbNextNuGetPackage.ps1'
$zipScript = Join-Path $PSScriptRoot '..\New-VbNextPreviewPackage.ps1'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$head = "$(git -C $repo rev-parse HEAD)".Trim()
$status = @(git -C $repo status --porcelain --untracked-files=all)
$dirty = $status.Count -ne 0
$packageInputs = @(
    'License.txt', 'THIRD-PARTY-NOTICES.txt', 'vbnext/VbNext.Toolset.props', 'vbnext/VbNext.Toolset.targets',
    'vbnext/packaging/README.md', 'vbnext/packaging/NOTICE.md'
)
$dirtyInputs = @($status | ForEach-Object { $_.Substring(3).Trim('"') } | Where-Object { $packageInputs -contains $_ -or $_.StartsWith('vbnext/samples/') })
$root = Join-Path ([IO.Path]::GetTempPath()) ('NuGetProvenance-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Force -Path $root | Out-Null
$results = New-Object System.Collections.Generic.List[string]
$script:failed = 0

function Add-Result([string]$name, [bool]$ok, [string]$detail) {
    if (-not $ok) { $script:failed++ }
    $statusText = if ($ok) { 'PASS' } else { 'FAIL' }
    $results.Add("$statusText  $name - $detail")
}

function New-Stage([string]$name, [string]$versionText, [string]$commitLine, [string]$stateLine, [string]$extraLine) {
    $stage = Join-Path $root "stage-$name"
    New-Item -ItemType Directory -Force -Path (Join-Path $stage 'compiler\net472') | Out-Null
    Set-Content -LiteralPath (Join-Path $stage 'VbNext.Toolset.props') -Value "<Project><VbNextToolsetPropsImported>true</VbNextToolsetPropsImported></Project>" -Encoding ascii
    Set-Content -LiteralPath (Join-Path $stage 'VbNext.Toolset.targets') -Value '<Project></Project>' -Encoding ascii
    Set-Content -LiteralPath (Join-Path $stage 'LICENSE.txt') -Value 'license' -Encoding ascii
    Set-Content -LiteralPath (Join-Path $stage 'THIRD-PARTY-NOTICES.txt') -Value 'notices' -Encoding ascii
    Set-Content -LiteralPath (Join-Path $stage 'NOTICE.md') -Value 'notice' -Encoding ascii
    Set-Content -LiteralPath (Join-Path $stage 'compiler\net472\vbc.exe') -Value 'vbc' -Encoding ascii
    $lines = @("Vb.Next $versionText", $commitLine, "Source state: $stateLine")
    if ($extraLine) { $lines += $extraLine }
    Set-Content -LiteralPath (Join-Path $stage 'VERSION.txt') -Value ($lines -join "`r`n") -Encoding ascii
    $manifest = foreach ($file in (Get-ChildItem $stage -Recurse -File | Sort-Object FullName)) {
        $rel = $file.FullName.Substring($stage.Length + 1).Replace('\', '/')
        '{0}  {1}' -f (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $rel
    }
    Set-Content -LiteralPath (Join-Path $stage 'MANIFEST.sha256') -Value ($manifest -join "`r`n") -Encoding ascii
    return $stage
}

function Invoke-Pack([string]$name, [string]$stage, [string]$version) {
    $out = Join-Path $root "out-$name"
    $work = Join-Path $root "work-$name"
    $log = Join-Path $root "$name.log"
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    & powershell.exe -NoProfile -File $packScript -Version $version -SourceStage $stage -OutDir $out -WorkDir $work *> $log
    $code = $LASTEXITCODE
    $ErrorActionPreference = $previous
    return @{ Exit = $code; Text = (Get-Content -LiteralPath $log -Raw) }
}

"HEAD=$head dirty=$dirty dirtyInputs=$($dirtyInputs.Count)"
$other = '0123456789abcdef0123456789abcdef01234567'
$zeros = '0000000000000000000000000000000000000000'

$current = New-Stage 'current' '1.0.0-preview.3-dev.1' "Package commit: $head" 'package inputs clean' "Compiler construction commit: $other"
$ran = Invoke-Pack 'current' $current '1.0.0-preview.3-dev.1'
Add-Result 'current-package-commit' ($ran.Exit -eq 0) "exit=$($ran.Exit)"

$historical = New-Stage 'historical' '1.0.0-preview.3-dev.2' "Commit: $head" 'clean' ''
$ran = Invoke-Pack 'historical' $historical '1.0.0-preview.3-dev.2'
Add-Result 'historical-commit' ($ran.Exit -eq 0) "exit=$($ran.Exit)"

$excluded = New-Stage 'excluded' '1.0.0-preview.3-dev.3' "Package commit: $head" 'package inputs clean; 4 paths are outside the package and were not copied' "Compiler construction commit: $other"
$ran = Invoke-Pack 'excluded' $excluded '1.0.0-preview.3-dev.3'
Add-Result 'excluded-path-state' ($ran.Exit -eq 0) "exit=$($ran.Exit)"

$devDirty = New-Stage 'devdirty' '1.0.0-preview.3-dev.4' "Package commit: $head" 'dirty, 2 changed paths: a.vb, b.vb' ''
$ran = Invoke-Pack 'devdirty' $devDirty '1.0.0-preview.3-dev.4'
Add-Result 'dev-dirty-state' ($ran.Exit -eq 0) "exit=$($ran.Exit)"

$missing = New-Stage 'missing' '1.0.0-preview.3' 'Source: example' 'package inputs clean' ''
# New-Stage always writes a commit line. Rewrite VERSION without one, then rebuild the manifest.
$stage = $missing
Set-Content -LiteralPath (Join-Path $stage 'VERSION.txt') -Value "Vb.Next 1.0.0-preview.3`r`nSource state: package inputs clean" -Encoding ascii
Remove-Item (Join-Path $stage 'MANIFEST.sha256')
$manifest = foreach ($file in (Get-ChildItem $stage -Recurse -File | Sort-Object FullName)) {
    $rel = $file.FullName.Substring($stage.Length + 1).Replace('\', '/')
    '{0}  {1}' -f (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $rel
}
Set-Content -LiteralPath (Join-Path $stage 'MANIFEST.sha256') -Value ($manifest -join "`r`n") -Encoding ascii
$ran = Invoke-Pack 'missing' $stage '1.0.0-preview.3'
Add-Result 'missing-commit' ($ran.Exit -ne 0 -and $ran.Text -match 'does not name a packaging') 'expected missing packaging commit'

$malformed = New-Stage 'malformed' '1.0.0-preview.3' 'Package commit: abc' 'package inputs clean' ''
$ran = Invoke-Pack 'malformed' $malformed '1.0.0-preview.3'
Add-Result 'malformed-commit' ($ran.Exit -ne 0 -and $ran.Text -match "malformed 'Package commit' line") 'expected malformed commit'

$duplicate = New-Stage 'duplicate' '1.0.0-preview.3' "Package commit: $head" 'package inputs clean' "Package commit: $head"
$ran = Invoke-Pack 'duplicate' $duplicate '1.0.0-preview.3'
Add-Result 'duplicate-commit' ($ran.Exit -ne 0 -and $ran.Text -match 'more than once') 'expected duplicate commit'

$ambiguous = New-Stage 'ambiguous' '1.0.0-preview.3' "Package commit: $head" 'package inputs clean' "Commit: $head"
$ran = Invoke-Pack 'ambiguous' $ambiguous '1.0.0-preview.3'
Add-Result 'ambiguous-commit' ($ran.Exit -ne 0 -and $ran.Text -match 'packaging commit is ambiguous') 'expected both commit fields'

$noState = New-Stage 'nostate' '1.0.0-preview.3' "Package commit: $head" 'package inputs clean' ''
Set-Content -LiteralPath (Join-Path $noState 'VERSION.txt') -Value "Vb.Next 1.0.0-preview.3`r`nPackage commit: $head" -Encoding ascii
Remove-Item (Join-Path $noState 'MANIFEST.sha256')
$manifest = foreach ($file in (Get-ChildItem $noState -Recurse -File | Sort-Object FullName)) {
    $rel = $file.FullName.Substring($noState.Length + 1).Replace('\', '/')
    '{0}  {1}' -f (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $rel
}
Set-Content -LiteralPath (Join-Path $noState 'MANIFEST.sha256') -Value ($manifest -join "`r`n") -Encoding ascii
$ran = Invoke-Pack 'nostate' $noState '1.0.0-preview.3'
Add-Result 'missing-source-state' ($ran.Exit -ne 0 -and $ran.Text -match 'does not name a source state') 'expected missing source state'

$badState = New-Stage 'badstate' '1.0.0-preview.3' "Package commit: $head" 'package inputs clean; please' ''
$ran = Invoke-Pack 'badstate' $badState '1.0.0-preview.3'
Add-Result 'unrecognized-source-state' ($ran.Exit -ne 0 -and $ran.Text -match 'clean package-input state') 'expected unrecognized state'

$zero = New-Stage 'zero' '1.0.0-preview.3' "Package commit: $head" 'package inputs clean; 0 paths are outside the package and were not copied' ''
$ran = Invoke-Pack 'zero' $zero '1.0.0-preview.3'
Add-Result 'zero-excluded-paths' ($ran.Exit -ne 0 -and $ran.Text -match 'clean package-input state') 'expected rejected zero count'

$wrongVersion = New-Stage 'version' '1.0.0-preview.3' "Package commit: $head" 'package inputs clean' ''
$ran = Invoke-Pack 'version' $wrongVersion '1.0.0-preview.9'
Add-Result 'version-mismatch' ($ran.Exit -ne 0 -and $ran.Text -match 'is not the stage version') 'expected version mismatch'

$wrongCommit = New-Stage 'wrongcommit' '1.0.0-preview.3' "Package commit: $zeros" 'package inputs clean' ''
$ran = Invoke-Pack 'wrongcommit' $wrongCommit '1.0.0-preview.3'
Add-Result 'wrong-checkout-commit' ($ran.Exit -ne 0 -and $ran.Text -match 'must be at the stage') 'expected checkout commit mismatch'

$sameCommit = New-Stage 'samecommit' '1.0.0-preview.3' "Package commit: $head" 'package inputs clean' "Compiler construction commit: $other"
$ran = Invoke-Pack 'samecommit' $sameCommit '1.0.0-preview.3'
if ($dirty) {
    Add-Result 'dirty-checkout' ($ran.Exit -ne 0 -and $ran.Text -match 'needs a clean checkout') 'expected dirty checkout'
} else {
    Add-Result 'clean-checkout-pack' ($ran.Exit -eq 0) "exit=$($ran.Exit)"
}

$payload = New-Stage 'payload' '1.0.0-preview.3-dev.5' "Package commit: $head" 'package inputs clean' ''
Set-Content -LiteralPath (Join-Path $payload 'compiler\net472\vbc.exe') -Value 'changed' -Encoding ascii
$ran = Invoke-Pack 'payload' $payload '1.0.0-preview.3-dev.5'
Add-Result 'modified-payload' ($ran.Exit -ne 0 -and $ran.Text -match 'does not match its manifest') 'expected manifest mismatch'

$once = New-Stage 'overwrite' '1.0.0-preview.3-dev.6' "Package commit: $head" 'clean' ''
$overwriteOut = Join-Path $root 'out-overwrite'
$overwriteWorkA = Join-Path $root 'work-overwrite-a'
$overwriteWorkB = Join-Path $root 'work-overwrite-b'
$logA = Join-Path $root 'overwrite-a.log'
$logB = Join-Path $root 'overwrite-b.log'
$previous = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
& powershell.exe -NoProfile -File $packScript -Version '1.0.0-preview.3-dev.6' -SourceStage $once -OutDir $overwriteOut -WorkDir $overwriteWorkA *> $logA
$first = $LASTEXITCODE
& powershell.exe -NoProfile -File $packScript -Version '1.0.0-preview.3-dev.6' -SourceStage $once -OutDir $overwriteOut -WorkDir $overwriteWorkB *> $logB
$second = $LASTEXITCODE
$ErrorActionPreference = $previous
$secondText = Get-Content -LiteralPath $logB -Raw
Add-Result 'overwrite-refused' ($first -eq 0 -and $second -ne 0 -and $secondText -match 'already exists') "first=$first second=$second"

if ($CandidateDir -and $dirtyInputs.Count -eq 0) {
    $log = Join-Path $root 'zip-version-mismatch.log'
    $previous = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    & powershell.exe -NoProfile -File $zipScript -Version '9.9.9-preview.1' -CompilerDir $CandidateDir *> $log
    $code = $LASTEXITCODE
    $ErrorActionPreference = $previous
    $text = Get-Content -LiteralPath $log -Raw
    Add-Result 'compiler-version-mismatch' ($code -ne 0 -and $text -match 'does not start with') 'expected compiler product-version rejection'
} else {
    Add-Result 'compiler-version-mismatch' $true 'not requested, or package inputs are dirty so the producer stops first'
}

$results | Set-Content -LiteralPath (Join-Path $root 'results.txt') -Encoding ascii
$results | ForEach-Object { $_ }
"RESULT pass=$((@($results | Where-Object { $_ -like 'PASS*' })).Count) fail=$($script:failed) dir=$root"
if ($script:failed -ne 0) { exit 1 }
