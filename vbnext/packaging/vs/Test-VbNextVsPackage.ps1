<#
.SYNOPSIS
    Validates the complete VB.Next Visual Studio distribution bundle contract:
    archive checksum, bundle-manifest.json, VERSION.txt, per-file SHA-256 inventory,
    all 5 extension.vsixmanifest, catalog.json, and manifest.json files, and optional
    bounded negative tests on temporary copies.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ZipPath,

    [string]$ExpectedProductVersion = '',

    [string]$ExpectedInternalVsixVersion = '',

    [string]$ExpectedBuildChannel = 'development',

    [string]$ExpectedSourceCommit = '',

    [switch]$RunNegativeTests
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Test-VbNextBundleArchive {
    param(
        [Parameter(Mandatory = $true)][string]$ArchiveZipPath,
        [string]$ExpProductVer = '',
        [string]$ExpVsixVer = '',
        [string]$ExpChannel = '',
        [string]$ExpCommit = ''
    )

    if (-not (Test-Path -LiteralPath $ArchiveZipPath -PathType Leaf)) {
        throw "[MISSING_ZIP] Archive not found: $ArchiveZipPath"
    }

    $shaFile = "$ArchiveZipPath.sha256"
    if (-not (Test-Path -LiteralPath $shaFile -PathType Leaf)) {
        throw "[MISSING_CHECKSUM] Sibling SHA-256 file missing: $shaFile"
    }
    $shaLine = (Get-Content -LiteralPath $shaFile -Raw).Trim()
    if ($shaLine -notmatch '^([0-9A-Fa-f]{64})\s+\*?(.+)$') {
        throw "[MALFORMED_CHECKSUM] Invalid checksum line in $shaFile"
    }
    $expectedZipHash = $Matches[1].ToUpperInvariant()
    $actualZipHash = (Get-FileHash -LiteralPath $ArchiveZipPath -Algorithm SHA256).Hash.ToUpperInvariant()
    if ($actualZipHash -ne $expectedZipHash) {
        throw "[ZIP_HASH_MISMATCH] Expected $expectedZipHash, actual $actualZipHash"
    }

    $tmpDir = Join-Path ([System.IO.Path]::GetTempPath()) ("vbnext_verify_" + [Guid]::NewGuid().ToString('N'))
    try {
        [System.IO.Compression.ZipFile]::ExtractToDirectory($ArchiveZipPath, $tmpDir)

        foreach ($req in @('bundle-manifest.json', 'VERSION.txt', 'LICENSE.txt', 'NOTICE.md', 'THIRD-PARTY-NOTICES.txt', 'UNSIGNED-PREVIEW-NOTICE.txt', 'tools\HostCompatScan\HostCompatScan.exe')) {
            if (-not (Test-Path -LiteralPath (Join-Path $tmpDir $req) -PathType Leaf)) {
                throw "[MISSING_REQUIRED_FILE] Missing required bundle file: $req"
            }
        }

        $bm = Get-Content -LiteralPath (Join-Path $tmpDir 'bundle-manifest.json') -Raw | ConvertFrom-Json
        if ($bm.publisher -ne 'Dark Matter Software') {
            throw "[INVALID_PUBLISHER] Unexpected bundle publisher: $($bm.publisher)"
        }
        if ($ExpProductVer -and $bm.productVersion -ne $ExpProductVer) {
            throw "[PRODUCT_VERSION_MISMATCH] Expected '$ExpProductVer', got '$($bm.productVersion)'"
        }
        if ([string]::IsNullOrWhiteSpace($ExpChannel) -or $ExpChannel -notin @('development', 'release')) {
            throw "[INVALID_EXPECTED_BUILD_CHANNEL] ExpectedBuildChannel must be 'development' or 'release'; got '$ExpChannel'"
        }
        if ([string]::IsNullOrWhiteSpace([string]$bm.buildChannel) -or $bm.buildChannel -notin @('development', 'release')) {
            throw "[INVALID_BUILD_CHANNEL] Missing or unsupported buildChannel: '$($bm.buildChannel)'"
        }
        $expectedPublishedRelease = ($bm.buildChannel -eq 'release')
        if ($bm.isPublishedRelease -ne $expectedPublishedRelease) {
            throw "[INCONSISTENT_BUILD_CHANNEL] bundle-manifest.json isPublishedRelease ($($bm.isPublishedRelease)) disagrees with buildChannel '$($bm.buildChannel)'"
        }
        if ($bm.buildChannel -ne $ExpChannel) {
            throw "[BUILD_CHANNEL_MISMATCH] Expected '$ExpChannel', got '$($bm.buildChannel)'"
        }
        if ($ExpCommit -and $bm.sourceProvenance.commit -ine $ExpCommit) {
            throw "[PROVENANCE_MISMATCH] Expected commit '$ExpCommit', got '$($bm.sourceProvenance.commit)'"
        }
        if ($bm.sourceProvenance.commit -notmatch '^[0-9a-fA-F]{40}$') {
            throw "[INVALID_PROVENANCE] Invalid source commit SHA: '$($bm.sourceProvenance.commit)'"
        }

        $vsixVer = [string]$bm.internalVsixVersion
        if ($ExpVsixVer -and $vsixVer -ne $ExpVsixVer) {
            throw "[VSIX_VERSION_MISMATCH] Expected '$ExpVsixVer', got '$vsixVer'"
        }
        if ($vsixVer -notmatch '^(\d+)\.(\d+)\.(\d+)\.(\d+)$') {
            throw "[INVALID_VSIX_VERSION] Non-4-part VSIX version: '$vsixVer'"
        }
        foreach ($i in 1..4) {
            $p = [int64]$Matches[$i]
            if ($p -lt 0 -or $p -gt 65535) {
                throw "[VSIX_VERSION_RANGE] Component $i ($p) out of 0..65535 in '$vsixVer'"
            }
        }
        $revCheck = [int64]$Matches[4]
        if ($revCheck -eq 0 -or $revCheck -gt 10000) {
            throw "[RESERVED_VSIX_REVISION] VSIX revision $revCheck is reserved (0 and >10000 disallowed): '$vsixVer'"
        }
        if ($vsixVer -like '42.42.42.*' -or $vsixVer -like '100.*') {
            throw "[DISALLOWED_VSIX_VERSION] Disallowed VSIX version '$vsixVer'"
        }
        if ($bm.buildChannel -notin @('development', 'release')) {
            throw "[INVALID_BUILD_CHANNEL] Unsupported buildChannel: '$($bm.buildChannel)'"
        }
        if ($bm.sourceProvenance.sourceTreeStatus -notin @('clean', 'dirty')) {
            throw "[INVALID_SOURCE_TREE_STATUS] Missing or invalid sourceTreeStatus: '$($bm.sourceProvenance.sourceTreeStatus)'"
        }

        # Verify VERSION.txt agrees with bundle-manifest.json
        $verMap = @{}
        foreach ($line in (Get-Content -LiteralPath (Join-Path $tmpDir 'VERSION.txt'))) {
            if ($line -match '^([^=]+)=(.*)$') { $verMap[$Matches[1]] = $Matches[2] }
        }
        if (-not $verMap.ContainsKey('BuildChannel') -or [string]::IsNullOrWhiteSpace($verMap['BuildChannel']) -or
            $verMap['ProductVersion'] -ne $bm.productVersion -or
            $verMap['InternalVsixVersion'] -ne $vsixVer -or
            $verMap['BuildChannel'] -ne $bm.buildChannel -or
            $verMap['SourceCommit'] -ne $bm.sourceProvenance.commit) {
            throw "[VERSION_TXT_MISMATCH] VERSION.txt disagrees with bundle-manifest.json"
        }
        if ($verMap.ContainsKey('IsPublishedRelease') -and $verMap['IsPublishedRelease'] -ine $expectedPublishedRelease.ToString()) {
            throw "[INCONSISTENT_BUILD_CHANNEL] VERSION.txt IsPublishedRelease ('$($verMap['IsPublishedRelease'])') disagrees with buildChannel '$($bm.buildChannel)'"
        }

        # Verify per-file SHA-256 inventory and inventoryDigest
        $expectedMap = @{}
        $digestLines = New-Object System.Collections.Generic.List[string]
        $calcBytes = [int64]0
        foreach ($f in $bm.files) {
            $rel = [string]$f.path
            $full = Join-Path $tmpDir ($rel.Replace('/', '\'))
            if (-not (Test-Path -LiteralPath $full -PathType Leaf)) {
                throw "[INVENTORY_MISSING_FILE] Inventory lists missing file: $rel"
            }
            $fi = Get-Item -LiteralPath $full
            if ($fi.Length -ne [int64]$f.bytes) {
                throw "[PAYLOAD_SIZE_MISMATCH] Size mismatch for $rel : expected $($f.bytes), got $($fi.Length)"
            }
            $h = (Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash.ToUpperInvariant()
            if ($h -ne ([string]$f.sha256).ToUpperInvariant()) {
                throw "[PAYLOAD_HASH_MISMATCH] SHA-256 mismatch for $rel"
            }
            $expectedMap[$rel] = $true
            $digestLines.Add("$rel|$($fi.Length)|$h")
            $calcBytes += $fi.Length
        }
        $actualFiles = Get-ChildItem -LiteralPath $tmpDir -File -Recurse | ForEach-Object {
            $_.FullName.Substring($tmpDir.Length + 1).Replace('\', '/')
        }
        foreach ($af in $actualFiles) {
            if ($af -eq 'bundle-manifest.json') { continue }
            if (-not $expectedMap.ContainsKey($af)) {
                throw "[UNLISTED_FILE] Archive contains file not in bundle-manifest inventory: $af"
            }
        }
        $shaAlg = [System.Security.Cryptography.SHA256]::Create()
        try {
            $calcDigest = ([System.BitConverter]::ToString($shaAlg.ComputeHash([System.Text.UTF8Encoding]::new($false).GetBytes(($digestLines -join "`n"))))).Replace('-', '')
        } finally {
            $shaAlg.Dispose()
        }
        if ($calcDigest -ne $bm.inventory.inventoryDigest) {
            throw "[INVENTORY_DIGEST_MISMATCH] Expected $($bm.inventory.inventoryDigest), computed $calcDigest"
        }

        # Validate all 5 extensions: extension.vsixmanifest + catalog.json + manifest.json
        $expectedExts = @(
            @{ Key = 'Dependencies';         DN = 'VB.Next Dependencies';         Id = '7b9f8160-9d62-48cd-9674-b487b1e17c1f'; HasLoc = $true },
            @{ Key = 'Compilers';            DN = 'VB.Next Compilers';            Id = '7922692f-f018-45e7-8f3f-d3b7c0262841'; HasLoc = $true },
            @{ Key = 'ServiceHub';           DN = 'VB.Next ServiceHub Services';   Id = '77E1B4B1-51C4-4B24-9CA2-3CFAC4943DFF'; HasLoc = $true },
            @{ Key = 'LanguageServices';     DN = 'VB.Next Language Services';    Id = '0b5e8ddb-f12d-4131-a71d-77acc26a798f'; HasLoc = $false },
            @{ Key = 'ExpressionEvaluators'; DN = 'VB.Next Expression Evaluators';Id = '21BAC26D-2935-4D0D-A282-AD647E2592B5'; HasLoc = $false }
        )

        if ($bm.extensions.Count -ne 5) {
            throw "[EXTENSION_COUNT_MISMATCH] Expected 5 extensions, got $($bm.extensions.Count)"
        }

        $staleTitlePattern = '^(Roslyn Compilers|Roslyn Dependencies|Roslyn Expression Evaluators|Roslyn Language Services|Roslyn ServiceHub Services)$'
        $rand83Pattern = '\\[a-z0-9]{8}\.[a-z0-9]{3}$'

        foreach ($ex in $expectedExts) {
            $extDir = Join-Path $tmpDir ("extensions\Dark Matter Software\" + $ex.DN + "\" + $vsixVer)
            if (-not (Test-Path -LiteralPath $extDir -PathType Container)) {
                throw "[MISSING_EXT_DIR] Missing extension folder: $extDir"
            }
            if (Test-Path -LiteralPath (Join-Path $extDir 'EULA.rtf')) {
                throw "[OBSOLETE_EULA_PRESENT] EULA.rtf still exists in $($ex.DN)"
            }
            if (-not (Test-Path -LiteralPath (Join-Path $extDir 'LICENSE.txt') -PathType Leaf)) {
                throw "[MISSING_LICENSE] LICENSE.txt missing in $($ex.DN)"
            }

            # 1) extension.vsixmanifest
            $vmPath = Join-Path $extDir 'extension.vsixmanifest'
            [xml]$xml = Get-Content -LiteralPath $vmPath -Raw
            $nsMgr = New-Object System.Xml.XmlNamespaceManager($xml.NameTable)
            $nsMgr.AddNamespace('v', $xml.DocumentElement.NamespaceURI)
            $idNode = $xml.SelectSingleNode('/v:PackageManifest/v:Metadata/v:Identity', $nsMgr)
            $dnNode = $xml.SelectSingleNode('/v:PackageManifest/v:Metadata/v:DisplayName', $nsMgr)
            $licNode = $xml.SelectSingleNode('/v:PackageManifest/v:Metadata/v:License', $nsMgr)
            $moreNode = $xml.SelectSingleNode('/v:PackageManifest/v:Metadata/v:MoreInfo', $nsMgr)
            $instNode = $xml.SelectSingleNode('/v:PackageManifest/v:Installation', $nsMgr)

            if ($idNode.GetAttribute('Id') -ine $ex.Id) { throw "[INVALID_VSIX_ID] $($ex.DN) Id mismatch" }
            if ($idNode.GetAttribute('Publisher') -ne 'Dark Matter Software') { throw "[INVALID_VSIX_PUBLISHER] $($ex.DN) Publisher=$($idNode.GetAttribute('Publisher'))" }
            if ($idNode.GetAttribute('Version') -ne $vsixVer) { throw "[VSIX_MANIFEST_VERSION_MISMATCH] $($ex.DN) Version=$($idNode.GetAttribute('Version'))" }
            if ($dnNode.InnerText -ne $ex.DN) { throw "[INVALID_VSIX_DISPLAYNAME] $($ex.DN) DisplayName=$($dnNode.InnerText)" }
            if ($licNode.InnerText -ne 'LICENSE.txt') { throw "[INVALID_VSIX_LICENSE] $($ex.DN) License=$($licNode.InnerText)" }
            if ($moreNode.InnerText -ne 'https://github.com/Dark-MatterSoftware/roslyn/issues') { throw "[INVALID_MOREINFO] $($ex.DN)" }
            if ($instNode.GetAttribute('Experimental') -ne 'true') { throw "[INVALID_EXPERIMENTAL] $($ex.DN)" }

            if ($ex.Key -eq 'ExpressionEvaluators') {
                $dep = $xml.SelectSingleNode("/v:PackageManifest/v:Dependencies/v:Dependency[@Id='0b5e8ddb-f12d-4131-a71d-77acc26a798f']", $nsMgr)
                if (-not $dep) { throw "[INVALID_DEPENDENCY] Missing Language Services dependency in ExpressionEvaluators" }
                if ($dep.GetAttribute('DisplayName') -ne 'VB.Next Language Services') { throw "[INVALID_DEPENDENCY] Unexpected EE dependency DisplayName: $($dep.GetAttribute('DisplayName'))" }
                if ($dep.GetAttribute('Version') -ne "[$vsixVer,)") { throw "[INVALID_DEPENDENCY] Expected EE dependency version [$vsixVer,), got $($dep.GetAttribute('Version'))" }
            }

            # 2) manifest.json
            $mfPath = Join-Path $extDir 'manifest.json'
            if (-not (Test-Path -LiteralPath $mfPath -PathType Leaf)) { throw "[MISSING_MANIFEST_JSON] $($ex.DN)" }
            $mf = Get-Content -LiteralPath $mfPath -Raw | ConvertFrom-Json
            if ($mf.version -ne $vsixVer) { throw "[MANIFEST_JSON_VERSION_MISMATCH] $($ex.DN): $($mf.version)" }
            if ($mf.vsixId -ine $ex.Id) { throw "[MANIFEST_JSON_ID_MISMATCH] $($ex.DN): $($mf.vsixId)" }
            if ($mf.extensionDir -match $rand83Pattern) {
                throw "[NONDETERMINISTIC_EXTENSION_DIR] Random 8.3 extensionDir in $($ex.DN) manifest.json: $($mf.extensionDir)"
            }
            $hasLicenseInMf = $false
            $sumBytes = [int64]0
            $mfSet = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
            foreach ($fe in $mf.files) {
                if ($fe.fileName -ieq '/EULA.rtf') {
                    throw "[OBSOLETE_EULA_OR_MISSING_FILE] Obsolete /EULA.rtf referenced in $($ex.DN) manifest.json"
                }
                if ($fe.fileName -ieq '/LICENSE.txt') { $hasLicenseInMf = $true }
                $fp = Join-Path $extDir ($fe.fileName.TrimStart('/').Replace('/', '\'))
                if (-not (Test-Path -LiteralPath $fp -PathType Leaf)) {
                    throw "[OBSOLETE_EULA_OR_MISSING_FILE] manifest.json in $($ex.DN) references missing file: $($fe.fileName)"
                }
                $sumBytes += (Get-Item -LiteralPath $fp).Length
                [void]$mfSet.Add($fe.fileName)
            }
            if (-not $hasLicenseInMf) {
                throw "[MISSING_LICENSE_IN_MANIFEST_JSON] /LICENSE.txt missing in $($ex.DN) manifest.json"
            }
            $extDiskFiles = Get-ChildItem -LiteralPath $extDir -Recurse -File | ForEach-Object {
                '/' + $_.FullName.Substring($extDir.Length + 1).Replace('\', '/')
            }
            foreach ($edf in $extDiskFiles) {
                if ($edf -ieq '/catalog.json' -or $edf -ieq '/manifest.json') { continue }
                if (-not $mfSet.Contains($edf)) {
                    throw "[UNLISTED_EXT_FILE] Disk file '$edf' missing from $($ex.DN) manifest.json"
                }
            }
            if ([int64]$mf.installSizes.targetDrive -ne $sumBytes) {
                throw "[INSTALL_SIZE_MISMATCH] $($ex.DN) manifest.json targetDrive=$($mf.installSizes.targetDrive) != actual $sumBytes"
            }

            # 3) catalog.json
            $catPath = Join-Path $extDir 'catalog.json'
            if (-not (Test-Path -LiteralPath $catPath -PathType Leaf)) { throw "[MISSING_CATALOG_JSON] $($ex.DN)" }
            $cat = Get-Content -LiteralPath $catPath -Raw | ConvertFrom-Json
            if ($cat.info.id -notmatch (",version=" + [regex]::Escape($vsixVer) + "(,|$)")) {
                throw "[CATALOG_VERSION_MISMATCH] $($ex.DN) catalog.json info.id=$($cat.info.id)"
            }
            foreach ($pkg in $cat.packages) {
                if ($pkg.version -ne $vsixVer) {
                    throw "[CATALOG_PKG_VERSION_MISMATCH] $($ex.DN) catalog package $($pkg.id) version=$($pkg.version)"
                }
                if ($pkg.PSObject.Properties['localizedResources'] -and $pkg.localizedResources) {
                    foreach ($lr in $pkg.localizedResources) {
                        if ($lr.title -match $staleTitlePattern -or $lr.title -ne $ex.DN) {
                            throw "[STALE_CATALOG_TITLE] $($ex.DN) catalog.json title='$($lr.title)'"
                        }
                        if ($lr.description -notmatch 'VB\.Next') {
                            throw "[STALE_CATALOG_DESCRIPTION] $($ex.DN) catalog.json description='$($lr.description)'"
                        }
                    }
                }
                if ($pkg.PSObject.Properties['extensionDir'] -and $pkg.extensionDir) {
                    if ($pkg.extensionDir -match $rand83Pattern) {
                        throw "[NONDETERMINISTIC_EXTENSION_DIR] Random 8.3 extensionDir in $($ex.DN) catalog.json: $($pkg.extensionDir)"
                    }
                    if ($pkg.extensionDir -ne $mf.extensionDir) {
                        throw "[EXTENSION_DIR_MISMATCH] $($ex.DN) catalog.json extensionDir != manifest.json extensionDir"
                    }
                }
                if ($pkg.PSObject.Properties['installSizes'] -and $pkg.installSizes -and $pkg.installSizes.PSObject.Properties['targetDrive']) {
                    if ([int64]$pkg.installSizes.targetDrive -ne $sumBytes) {
                        throw "[CATALOG_INSTALL_SIZE_MISMATCH] $($ex.DN) catalog.json targetDrive != actual $sumBytes"
                    }
                }
            }
        }

        return [ordered]@{
            ZipHash         = $actualZipHash
            ProductVersion  = $bm.productVersion
            BuildIdentity   = $bm.buildIdentity
            BuildChannel    = $bm.buildChannel
            VsixVersion     = $vsixVer
            VsixPolicy      = $bm.internalVsixVersionPolicy
            SourceCommit    = $bm.sourceProvenance.commit
            FileCount       = $bm.files.Count
            TotalBytes      = $calcBytes
            InventoryDigest = $calcDigest
        }
    } finally {
        if (Test-Path -LiteralPath $tmpDir) { Remove-Item -LiteralPath $tmpDir -Recurse -Force }
    }
}

function Invoke-MutatedZipTest {
    param(
        [string]$Name,
        [string]$SourceZip,
        [string]$ExpectedErrorToken,
        [scriptblock]$MutateAction
    )
    $work = Join-Path ([System.IO.Path]::GetTempPath()) ("vbnext_neg_" + [Guid]::NewGuid().ToString('N'))
    try {
        New-Item -ItemType Directory -Path $work -Force | Out-Null
        $ext = Join-Path $work 'extracted'
        [System.IO.Compression.ZipFile]::ExtractToDirectory($SourceZip, $ext)

        & $MutateAction $ext

        # Re-pack mutated copy & write matching .sha256 so we test contract enforcement (not just outer ZIP hash)
        $mutZip = Join-Path $work 'mutated.zip'
        [System.IO.Compression.ZipFile]::CreateFromDirectory($ext, $mutZip, [System.IO.Compression.CompressionLevel]::Fastest, $false)
        $mutHash = (Get-FileHash -LiteralPath $mutZip -Algorithm SHA256).Hash
        [System.IO.File]::WriteAllText("$mutZip.sha256", "$mutHash *mutated.zip`n", [System.Text.UTF8Encoding]::new($false))

        $caught = $null
        try {
            $null = Test-VbNextBundleArchive -ArchiveZipPath $mutZip -ExpProductVer $ExpectedProductVersion -ExpVsixVer $ExpectedInternalVsixVersion -ExpChannel $ExpectedBuildChannel -ExpCommit $ExpectedSourceCommit
        } catch {
            $caught = $_.Exception.Message
        }
        if (-not $caught) {
            throw "NEGATIVE_TEST_FAILED [$Name]: verifier unexpectedly accepted mutated bundle!"
        }
        if ($caught -notmatch [regex]::Escape($ExpectedErrorToken)) {
            throw "NEGATIVE_TEST_WRONG_REASON [$Name]: expected '$ExpectedErrorToken', got '$caught'"
        }
        Write-Output "NEG_TEST_PASS [$Name]: rejected as expected -> $caught"
    } finally {
        if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
    }
}

if ([string]::IsNullOrWhiteSpace($ExpectedBuildChannel) -or $ExpectedBuildChannel -notin @('development', 'release')) {
    throw "[INVALID_EXPECTED_BUILD_CHANNEL] ExpectedBuildChannel must be 'development' or 'release'; got '$ExpectedBuildChannel'"
}
$res = Test-VbNextBundleArchive -ArchiveZipPath $ZipPath -ExpProductVer $ExpectedProductVersion -ExpVsixVer $ExpectedInternalVsixVersion -ExpChannel $ExpectedBuildChannel -ExpCommit $ExpectedSourceCommit

Write-Output "VERIFY_PASS: $ZipPath"
Write-Output "  ZIP_SHA256:            $($res.ZipHash)"
Write-Output "  PRODUCT_VERSION:       $($res.ProductVersion)"
Write-Output "  BUILD_IDENTITY:        $($res.BuildIdentity) ($($res.BuildChannel))"
Write-Output "  INTERNAL_VSIX_VERSION: $($res.VsixVersion) ($($res.VsixPolicy))"
Write-Output "  SOURCE_COMMIT:         $($res.SourceCommit)"
Write-Output "  FILES_VERIFIED:        $($res.FileCount) ($($res.TotalBytes) B)"
Write-Output "  INVENTORY_DIGEST:      $($res.InventoryDigest)"
Write-Output "  CONTRACT_VERIFIED:     5/5 extension.vsixmanifest + catalog.json + manifest.json + inventories + provenance + checksums"

if ($RunNegativeTests) {
    $v = $res.VsixVersion
    $utf8 = [System.Text.UTF8Encoding]::new($false)

    # Helper to refresh bundle-manifest.json hash for one edited metadata file so the specific metadata check is exercised
    $refreshBmHash = {
        param([string]$root, [string]$relSlash)
        $bmPath = Join-Path $root 'bundle-manifest.json'
        $bmObj = Get-Content -LiteralPath $bmPath -Raw | ConvertFrom-Json
        $full = Join-Path $root ($relSlash.Replace('/', '\'))
        $fi = Get-Item -LiteralPath $full
        $h = (Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash
        $digestLines = New-Object System.Collections.Generic.List[string]
        foreach ($f in $bmObj.files) {
            if ($f.path -eq $relSlash) { $f.bytes = $fi.Length; $f.sha256 = $h }
            $digestLines.Add("$($f.path)|$($f.bytes)|$($f.sha256)")
        }
        $alg = [System.Security.Cryptography.SHA256]::Create()
        try {
            $bmObj.inventory.inventoryDigest = ([System.BitConverter]::ToString($alg.ComputeHash($utf8.GetBytes(($digestLines -join "`n"))))).Replace('-', '')
        } finally { $alg.Dispose() }
        [System.IO.File]::WriteAllText($bmPath, (($bmObj | ConvertTo-Json -Depth 10) -replace "`r`n", "`n") + "`n", $utf8)
    }

    Invoke-MutatedZipTest -Name 'StaleCatalogTitle' -SourceZip $ZipPath -ExpectedErrorToken '[STALE_CATALOG_TITLE]' -MutateAction {
        param($root)
        $rel = "extensions/Dark Matter Software/VB.Next Compilers/$v/catalog.json"
        $p = Join-Path $root ($rel.Replace('/', '\'))
        $txt = (Get-Content -LiteralPath $p -Raw).Replace('"VB.Next Compilers"', '"Roslyn Compilers"')
        [System.IO.File]::WriteAllText($p, $txt, $utf8)
        & $refreshBmHash $root $rel
    }

    Invoke-MutatedZipTest -Name 'ObsoleteEulaReference' -SourceZip $ZipPath -ExpectedErrorToken '[OBSOLETE_EULA_OR_MISSING_FILE]' -MutateAction {
        param($root)
        $rel = "extensions/Dark Matter Software/VB.Next Dependencies/$v/manifest.json"
        $p = Join-Path $root ($rel.Replace('/', '\'))
        $txt = (Get-Content -LiteralPath $p -Raw).Replace('"/LICENSE.txt"', '"/EULA.rtf"')
        [System.IO.File]::WriteAllText($p, $txt, $utf8)
        & $refreshBmHash $root $rel
    }

    Invoke-MutatedZipTest -Name 'NondeterministicExtensionDir' -SourceZip $ZipPath -ExpectedErrorToken '[NONDETERMINISTIC_EXTENSION_DIR]' -MutateAction {
        param($root)
        $rel = "extensions/Dark Matter Software/VB.Next Compilers/$v/manifest.json"
        $p = Join-Path $root ($rel.Replace('/', '\'))
        $txt = (Get-Content -LiteralPath $p -Raw).Replace('Dark Matter Software\\VB.Next Compilers', 'ygg2zxm4.t2a')
        [System.IO.File]::WriteAllText($p, $txt, $utf8)
        & $refreshBmHash $root $rel
    }

    Invoke-MutatedZipTest -Name 'InvalidDependencyRange' -SourceZip $ZipPath -ExpectedErrorToken '[INVALID_DEPENDENCY]' -MutateAction {
        param($root)
        $rel = "extensions/Dark Matter Software/VB.Next Expression Evaluators/$v/extension.vsixmanifest"
        $p = Join-Path $root ($rel.Replace('/', '\'))
        $txt = (Get-Content -LiteralPath $p -Raw).Replace("[$v,)", '[42.42.42.4242424,)')
        [System.IO.File]::WriteAllText($p, $txt, $utf8)
        & $refreshBmHash $root $rel
    }

    Invoke-MutatedZipTest -Name 'AlteredBinaryPayload' -SourceZip $ZipPath -ExpectedErrorToken '[PAYLOAD_HASH_MISMATCH]' -MutateAction {
        param($root)
        $p = Join-Path $root 'tools\HostCompatScan\HostCompatScan.exe'
        $b = [System.IO.File]::ReadAllBytes($p)
        $b[$b.Length - 1] = $b[$b.Length - 1] -bxor 0xFF
        [System.IO.File]::WriteAllBytes($p, $b)
    }

    Write-Output "NEGATIVE_TESTS_ALL_PASSED: 5/5"
}
