<#
.SYNOPSIS
    Assembles the self-contained, standalone VB.Next Visual Studio public distribution directory.

.DESCRIPTION
    Reproducibly constructs the 18-file standalone public distribution from a verified VB.Next
    Visual Studio bundle ZIP and repository-tracked installer, verifier, license, notice, and
    user documentation files.

    Excludes test hooks, test suites, development-only artifacts, credentials, repository
    dependencies, and development-machine paths. Generates SHA256SUMS.txt and performs
    built-in inventory, cleanliness, AST, and SHA-256 verification before completing.

    NOTE: Assembling a distribution with a development payload (for example,
    VbNext-VS-1.0.0-preview.4-dev.<commit>-win-x64.zip) produces a validated development
    distribution artifact, NOT a Preview 5 or stable release artifact.

.PARAMETER PayloadZipPath
    Path to the verified VB.Next Visual Studio bundle ZIP archive.

.PARAMETER OutputDir
    Parent directory where the standalone distribution folder will be created.

.PARAMETER DistributionName
    Optional folder name under OutputDir. Defaults to "<ZipBaseName>-public-dist"
    (or derived from the payload filename when omitted).

.PARAMETER RepoRoot
    Optional path to the VB.Next repository root. Defaults to two levels above this script.

.PARAMETER Force
    Overwrite an existing target distribution directory if present.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$PayloadZipPath,

    [Parameter(Mandatory = $true)]
    [string]$OutputDir,

    [Parameter(Mandatory = $false)]
    [string]$DistributionName,

    [Parameter(Mandatory = $false)]
    [string]$RepoRoot,

    [Parameter(Mandatory = $false)]
    [string]$ExpectedBuildChannel = '',

    [Parameter(Mandatory = $false)]
    [switch]$Force
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

if ([string]::IsNullOrWhiteSpace($RepoRoot)) {
    $RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
} else {
    $RepoRoot = (Resolve-Path $RepoRoot).Path
}

if (-not (Test-Path -LiteralPath $PayloadZipPath -PathType Leaf)) {
    throw "Payload ZIP not found: $PayloadZipPath"
}
$resolvedZip = (Resolve-Path -LiteralPath $PayloadZipPath).Path
$zipFileName = Split-Path -Leaf $resolvedZip
$zipBaseName = [System.IO.Path]::GetFileNameWithoutExtension($zipFileName)

if ([string]::IsNullOrWhiteSpace($DistributionName)) {
    $DistributionName = "$zipBaseName-public-dist"
}

$distRoot = Join-Path $OutputDir $DistributionName
if (Test-Path -LiteralPath $distRoot) {
    if (-not $Force) {
        throw "Target distribution directory already exists (use -Force to replace): $distRoot"
    }
    Remove-Item -LiteralPath $distRoot -Recurse -Force
}

$payloadDir = Join-Path $distRoot 'payload'
$scriptsDir = Join-Path $distRoot 'scripts'
$docsDir    = Join-Path $distRoot 'docs'

New-Item -ItemType Directory -Path $payloadDir -Force | Out-Null
New-Item -ItemType Directory -Path $scriptsDir -Force | Out-Null
New-Item -ItemType Directory -Path $docsDir    -Force | Out-Null

# 1. Copy payload ZIP and write sibling .sha256 sidecar
$destZip = Join-Path $payloadDir $zipFileName
Copy-Item -LiteralPath $resolvedZip -Destination $destZip -Force
$zipHash = (Get-FileHash -LiteralPath $destZip -Algorithm SHA256).Hash.ToUpperInvariant()
$destZipSha = "$destZip.sha256"
[System.IO.File]::WriteAllText($destZipSha, "$zipHash  $zipFileName`n", $utf8NoBom)

# 2. Copy the 8 public scripts (explicitly excluding TestHooks and Test-VbNextVsInstaller)
$installerDir = Join-Path $RepoRoot 'vbnext\installer\vs'
$publicInstallerScripts = @(
    'Install-VbNextVS.ps1',
    'Launch-VbNextVS.ps1',
    'Refresh-VbNextVS.ps1',
    'Restore-VbNextVS.ps1',
    'Rollback-VbNextVS.ps1',
    'Uninstall-VbNextVS.ps1',
    'VbNext.Installer.Common.ps1'
)
foreach ($name in $publicInstallerScripts) {
    $src = Join-Path $installerDir $name
    if (-not (Test-Path -LiteralPath $src -PathType Leaf)) {
        throw "Required installer script missing: $src"
    }
    Copy-Item -LiteralPath $src -Destination (Join-Path $scriptsDir $name) -Force
}

$pkgVerifierSrc = Join-Path $RepoRoot 'vbnext\packaging\vs\Test-VbNextVsPackage.ps1'
if (-not (Test-Path -LiteralPath $pkgVerifierSrc -PathType Leaf)) {
    throw "Required package verifier missing: $pkgVerifierSrc"
}
Copy-Item -LiteralPath $pkgVerifierSrc -Destination (Join-Path $scriptsDir 'Test-VbNextVsPackage.ps1') -Force

# 3. Copy legal, attribution, and unsigned-preview notices
$legalMap = [ordered]@{
    (Join-Path $RepoRoot 'License.txt')                                   = (Join-Path $distRoot 'LICENSE.txt')
    (Join-Path $RepoRoot 'vbnext\packaging\NOTICE.md')                  = (Join-Path $distRoot 'NOTICE.md')
    (Join-Path $RepoRoot 'THIRD-PARTY-NOTICES.txt')                       = (Join-Path $distRoot 'THIRD-PARTY-NOTICES.txt')
    (Join-Path $RepoRoot 'vbnext\packaging\vs\UNSIGNED-PREVIEW-NOTICE.txt') = (Join-Path $distRoot 'UNSIGNED-PREVIEW-NOTICE.txt')
}
foreach ($kv in $legalMap.GetEnumerator()) {
    if (-not (Test-Path -LiteralPath $kv.Key -PathType Leaf)) {
        throw "Required legal/notice file missing: $($kv.Key)"
    }
    Copy-Item -LiteralPath $kv.Key -Destination $kv.Value -Force
}

# 4. Copy user-facing documentation
$userDocs = @(
    'vbnext-vs-installation-guide.md',
    'vbnext-vs-unsigned-preview-notice.md'
)
foreach ($docName in $userDocs) {
    $src = Join-Path (Join-Path $RepoRoot 'docs') $docName
    if (-not (Test-Path -LiteralPath $src -PathType Leaf)) {
        throw "Required user documentation missing: $src"
    }
    Copy-Item -LiteralPath $src -Destination (Join-Path $docsDir $docName) -Force
}

# 5. Generate standalone README.md
$isDevPayload = $zipFileName -match '-dev\.'
if ([string]::IsNullOrWhiteSpace($ExpectedBuildChannel)) {
    $distChannel = if ($isDevPayload) { 'development' } else { 'release' }
} elseif ($ExpectedBuildChannel -in @('development', 'release')) {
    $distChannel = $ExpectedBuildChannel
} else {
    throw "[INVALID_EXPECTED_BUILD_CHANNEL] ExpectedBuildChannel must be 'development' or 'release'; got '$ExpectedBuildChannel'"
}
$payloadStatusNote = if ($isDevPayload) {
    "> **Payload Status:** This distribution carries a validated development payload (`$zipFileName`), NOT a published Preview 5 or stable release artifact."
} else {
    "> **Payload Status:** Verify the payload filename and SHA-256 digest against the corresponding GitHub Release before installation."
}

$readmeContent = @"
# VB.Next Visual Studio Standalone Public Distribution (Preview)

**Publisher:** Dark Matter Software (independent community project; not affiliated with or supported by Microsoft)  
**Support & Issues:** [https://github.com/Dark-MatterSoftware/roslyn/issues](https://github.com/Dark-MatterSoftware/roslyn/issues)  
**Distribution Channel:** GitHub Releases (Visual Studio Marketplace distribution deferred)  
**Signing Status:** **UNSIGNED PREVIEW** — see `UNSIGNED-PREVIEW-NOTICE.txt` and `docs/vbnext-vs-unsigned-preview-notice.md`.

$payloadStatusNote

## Verified Visual Studio Host Versions (Built-In)
- Visual Studio 18.13.0 Release (`18.13.12503.80`)
- Visual Studio 18.13.2 Release (`18.13.12514.329`) — servicing-update verified; minor-version update compatibility remains an outstanding qualification.
- Visual Studio Insiders and other unlisted versions are **not supported** and fail closed with `[UNVERIFIED_HOST_VERSION]`.

## Quick Start

1. **Verify SHA-256 checksums** against `SHA256SUMS.txt` (see `docs/vbnext-vs-installation-guide.md` Section 2).
2. **Verify the extension bundle**:
   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Test-VbNextVsPackage.ps1 `
       -ZipPath .\payload\$zipFileName `
       -ExpectedBuildChannel $distChannel
   ```
3. **Install into an isolated Visual Studio hive** (default `VbNext`; ordinary VS hive is never modified):
   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Install-VbNextVS.ps1 `
       -BundleZipPath .\payload\$zipFileName `
       -RootSuffix VbNext `
       -ExpectedBuildChannel $distChannel
   ```
4. **Launch Visual Studio with VB.Next**:
   ```powershell
   powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Launch-VbNextVS.ps1 `
       -RootSuffix VbNext
   ```

## Lifecycle Operations
- **Upgrade:** Re-run `scripts\Install-VbNextVS.ps1` with the newer bundle zip, the same `-RootSuffix`, and `-ExpectedBuildChannel $distChannel`.
- **Refresh after Visual Studio update:** `scripts\Restore-VbNextVS.ps1 -Action RefreshForVsUpdate -RootSuffix VbNext`
- **Rollback to previous version:** `scripts\Restore-VbNextVS.ps1 -Action Rollback -RootSuffix VbNext`
- **Uninstall safely:** `scripts\Restore-VbNextVS.ps1 -Action Uninstall -RootSuffix VbNext`

## Distribution Layout
- `payload/` — Verified VB.Next Visual Studio extension & `HostCompatScan` bundle (`.zip` + `.sha256`).
- `scripts/` — Self-contained installer, launcher, upgrade, refresh, rollback, uninstall, package verifier, and shared infrastructure.
- `docs/` — Full installation, operations, troubleshooting, and unsigned-preview documentation.
- `LICENSE.txt`, `NOTICE.md`, `THIRD-PARTY-NOTICES.txt`, `UNSIGNED-PREVIEW-NOTICE.txt`, `SHA256SUMS.txt` — Licensing, notices, unsigned-preview disclosure, and SHA-256 integrity manifest.
"@

[System.IO.File]::WriteAllText((Join-Path $distRoot 'README.md'), $readmeContent + "`n", $utf8NoBom)

# 6. Generate SHA256SUMS.txt for all 17 other files
$allNonManifest = Get-ChildItem -LiteralPath $distRoot -Recurse -File | Sort-Object FullName
$sumLines = New-Object System.Collections.Generic.List[string]
foreach ($f in $allNonManifest) {
    $rel = $f.FullName.Substring($distRoot.Length + 1).Replace('\', '/')
    $h = (Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash.ToUpperInvariant()
    $sumLines.Add("$h  $rel")
}
$shaPath = Join-Path $distRoot 'SHA256SUMS.txt'
[System.IO.File]::WriteAllText($shaPath, ($sumLines -join "`n") + "`n", $utf8NoBom)

# 7. Built-in post-assembly verification
$allFiles = @(Get-ChildItem -LiteralPath $distRoot -Recurse -File | Sort-Object FullName)
if ($allFiles.Count -ne 18) {
    throw "Expected exactly 18 files in standalone distribution, found $($allFiles.Count)."
}

$forbiddenRegex = '(TestHooks|Test-VbNextVsInstaller|\.pdb$|\.git|\.pfx$|\.snk$|\.key$|\.env$)'
$forbiddenHits = @($allFiles | Where-Object { $_.FullName -match $forbiddenRegex })
if ($forbiddenHits.Count -gt 0) {
    throw "Forbidden artifact(s) detected in distribution: $(($forbiddenHits | ForEach-Object Name) -join ', ')"
}

# Verify SHA256SUMS.txt entries
$manifestLines = @(Get-Content -LiteralPath $shaPath | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
if ($manifestLines.Count -ne 17) {
    throw "Expected 17 entries in SHA256SUMS.txt, found $($manifestLines.Count)."
}
foreach ($line in $manifestLines) {
    if ($line -notmatch '^([0-9A-F]{64})  (.+)$') {
        throw "Malformed SHA256SUMS.txt line: $line"
    }
    $expectedHash = $Matches[1]
    $relPath = $Matches[2].Replace('/', '\')
    $targetPath = Join-Path $distRoot $relPath
    if (-not (Test-Path -LiteralPath $targetPath -PathType Leaf)) {
        throw "Missing file listed in SHA256SUMS.txt: $relPath"
    }
    $actualHash = (Get-FileHash -LiteralPath $targetPath -Algorithm SHA256).Hash.ToUpperInvariant()
    if ($actualHash -ne $expectedHash) {
        throw "SHA-256 mismatch for $relPath (expected $expectedHash, actual $actualHash)"
    }
}

# Verify all 8 scripts parse cleanly with PowerShell AST
$psScripts = @(Get-ChildItem -LiteralPath $scriptsDir -Filter '*.ps1' -File)
if ($psScripts.Count -ne 8) {
    throw "Expected 8 scripts in scripts/, found $($psScripts.Count)."
}
foreach ($s in $psScripts) {
    $tokens = $null
    $errors = $null
    [void][System.Management.Automation.Language.Parser]::ParseFile($s.FullName, [ref]$tokens, [ref]$errors)
    if ($errors -and $errors.Count -gt 0) {
        throw "PowerShell AST parse errors in $($s.Name): $($errors[0].Message)"
    }
}

# Cleanliness scan on text files (no dev-machine paths, internal hives, or secrets)
$cleanRegex = '(D:\\Development|C:\\Users\\darkm|VbNextT639|VbNextT640|VbNextT642|VbNextT643|VbNextLS|ghp_[A-Za-z0-9]{20,}|BEGIN PRIVATE KEY)'
$textFiles = @($allFiles | Where-Object { $_.Extension -in @('.ps1', '.md', '.txt', '.sha256') })
foreach ($tf in $textFiles) {
    $raw = [System.IO.File]::ReadAllText($tf.FullName)
    if ($raw -match $cleanRegex) {
        throw "Cleanliness scan failed in $($tf.Name): matched '$($Matches[0])'"
    }
}

# Verify assembled payload against explicit distribution build channel
$assembledVerifier = Join-Path $scriptsDir 'Test-VbNextVsPackage.ps1'
$prevEapDist = $ErrorActionPreference
$ErrorActionPreference = 'Continue'
try {
    $distVerifyOut = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $assembledVerifier -ZipPath $destZip -ExpectedBuildChannel $distChannel 2>&1
    $distVerifyExit = $LASTEXITCODE
} finally { $ErrorActionPreference = $prevEapDist }
if ($distVerifyExit -ne 0) {
    throw "Post-assembly payload verification failed for ExpectedBuildChannel='$distChannel': $($distVerifyOut -join ' | ')"
}

[PSCustomObject]@{
    Status            = 'DISTRIBUTION_ASSEMBLED_AND_VERIFIED'
    BuildChannel      = $distChannel
    DistributionRoot  = $distRoot
    FileCount         = $allFiles.Count
    Sha256Entries     = $manifestLines.Count
    ScriptsParsed     = $psScripts.Count
    PayloadFile       = $zipFileName
    PayloadSha256     = $zipHash
    Sha256SumsSha256  = (Get-FileHash -LiteralPath $shaPath -Algorithm SHA256).Hash.ToUpperInvariant()
} | Format-List
