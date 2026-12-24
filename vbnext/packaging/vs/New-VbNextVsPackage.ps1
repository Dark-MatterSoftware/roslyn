<#
.SYNOPSIS
    Builds a deterministic VB.Next Visual Studio distribution bundle from compiled VSIX packages
    using packaging-time manifest and catalog/inventory transformations (without modifying tracked upstream manifests).
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ProductVersion,

    [Parameter(Mandatory = $true)]
    [string]$OutputRoot,

    [string]$VsixInputDirectory = '',

    [string]$HostCompatScanDirectory = '',

    [string]$VsixVersion = '',

    [ValidateSet('development', 'release')]
    [string]$BuildChannel = 'development',

    [string]$SourceCommit = '',

    [string]$SdkVersion = '',

    [scriptblock]$SignCallback = $null
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Resolve-VbNextProductAlignedVsixVersion {
    param([Parameter(Mandatory = $true)][string]$ProductVer)

    if ($ProductVer -notmatch '^(\d+)\.(\d+)\.(\d+)(?:-(preview|rc)\.(\d+))?$') {
        throw "ProductVersion '$ProductVer' does not match supported format Major.Minor.Patch[-preview.N|-rc.N]."
    }
    $maj = [int]$Matches[1]
    $min = [int]$Matches[2]
    $pat = [int]$Matches[3]
    $preKind = $Matches[4]
    $preNum = if ($Matches[5]) { [int]$Matches[5] } else { 0 }

    if ($maj -lt 0 -or $maj -gt 65535 -or $min -lt 0 -or $min -gt 65535 -or $pat -lt 0 -or $pat -gt 65535) {
        throw "ProductVersion components must be within 0..65535: '$ProductVer'"
    }

    $rev = 0
    if (-not $preKind) {
        $rev = 10000
    } elseif ($preKind -eq 'preview') {
        if ($preNum -lt 1 -or $preNum -gt 9000) {
            throw "Preview number must be in 1..9000: '$ProductVer'"
        }
        $rev = $preNum
    } elseif ($preKind -eq 'rc') {
        if ($preNum -lt 1 -or $preNum -gt 999) {
            throw "RC number must be in 1..999: '$ProductVer'"
        }
        $rev = 9000 + $preNum
    } else {
        throw "Unsupported prerelease kind '$preKind' in '$ProductVer'."
    }

    if ($rev -lt 0 -or $rev -gt 65535) {
        throw "Computed VSIX revision $rev out of 0..65535 range."
    }
    return "$maj.$min.$pat.$rev"
}

function Assert-ValidVsixVersion {
    param([Parameter(Mandatory = $true)][string]$Ver, [string]$ExpectedAlignedVer = '')
    if ($Ver -notmatch '^(\d+)\.(\d+)\.(\d+)\.(\d+)$') {
        throw "VsixVersion must be a 4-part numeric version (Major.Minor.Patch.Revision): '$Ver'"
    }
    foreach ($i in 1..4) {
        $part = [int64]$Matches[$i]
        if ($part -lt 0 -or $part -gt 65535) {
            throw "VsixVersion component $i ($part) exceeds VSIX 0..65535 range: '$Ver'"
        }
    }
    $revPart = [int64]$Matches[4]
    if ($revPart -eq 0 -or $revPart -gt 10000) {
        throw "VsixVersion revision ($revPart) is reserved (allowed: 1..9000 preview, 9001..9999 RC, 10000 stable; 0 and >10000 reserved): '$Ver'"
    }
    if ($Ver -eq '42.42.42.4242424' -or $Ver -like '42.42.42.*') {
        throw "Temporary development placeholder version '$Ver' is disallowed for public packaging."
    }
    if ($ExpectedAlignedVer -and $Ver -ne $ExpectedAlignedVer) {
        throw "VsixVersion '$Ver' does not match product-aligned version '$ExpectedAlignedVer' (no same-version repack or arbitrary override allowed)."
    }
}

$repoRoot = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..'))
if (-not $VsixInputDirectory) {
    $VsixInputDirectory = Join-Path $repoRoot 'artifacts\VSSetup\Release'
}
if (-not (Test-Path -LiteralPath $VsixInputDirectory -PathType Container)) {
    throw "VsixInputDirectory does not exist: $VsixInputDirectory"
}

$alignedVsixVersion = Resolve-VbNextProductAlignedVsixVersion -ProductVer $ProductVersion
$effectiveVsixVersion = if ($VsixVersion) { $VsixVersion } else { $alignedVsixVersion }
Assert-ValidVsixVersion -Ver $effectiveVsixVersion -ExpectedAlignedVer $alignedVsixVersion
$versionPolicyLabel = if ($VsixVersion) { 'explicit-override-product-aligned' } else { 'product-aligned-major-minor-patch-revision' }

if (-not $SourceCommit) {
    $SourceCommit = (& git -C $repoRoot rev-parse HEAD).Trim()
}
if ($SourceCommit -notmatch '^[0-9a-fA-F]{40}$') {
    throw "SourceCommit must be a 40-character hex commit SHA: '$SourceCommit'"
}
$shortCommit = $SourceCommit.Substring(0, 8).ToLowerInvariant()
$branch = (& git -C $repoRoot rev-parse --abbrev-ref HEAD).Trim()
$gitStatusLines = @(& git -C $repoRoot status --short --untracked-files=all)
$workingTreeClean = ($gitStatusLines.Count -eq 0)

if (-not $SdkVersion) {
    $dotnetExe = Join-Path $repoRoot '.dotnet\dotnet.exe'
    if (Test-Path -LiteralPath $dotnetExe -PathType Leaf) {
        $SdkVersion = (& $dotnetExe --version).Trim()
    } else {
        $SdkVersion = 'unknown'
    }
}

$isPublishedRelease = ($BuildChannel -eq 'release')
$buildIdentity = if ($isPublishedRelease) { $ProductVersion } else { "$ProductVersion-dev.$shortCommit" }
$releaseDisclosure = if ($isPublishedRelease) {
    "Release build for VB.Next $ProductVersion from source commit $SourceCommit."
} else {
    "Unreleased development build derived from source commit $SourceCommit ($branch); NOT the original published Preview 4 release."
}

$publisher = 'Dark Matter Software'
$supportUrl = 'https://github.com/Dark-MatterSoftware/roslyn/issues'
$utf8NoBom = [System.Text.UTF8Encoding]::new($false)

# Ordered dependency sequence verified in t552u: Deps -> Compilers -> ServiceHub -> Setup -> EE
$extensionSpecs = @(
    [ordered]@{
        Order                  = 1
        Key                    = 'Dependencies'
        VsixFile               = 'Roslyn.VisualStudio.Setup.Dependencies.vsix'
        ExpectedId             = '7b9f8160-9d62-48cd-9674-b487b1e17c1f'
        ExpectedOrigDisplay    = 'Roslyn Dependencies'
        ExpectedPackageId      = 'Microsoft.CodeAnalysis.VisualStudio.Setup.Dependencies'
        NewDisplayName         = 'VB.Next Dependencies'
        NewDescription         = 'VB.Next dependencies for isolated Visual Studio deployment (independent community fork of Roslyn; not affiliated with Microsoft).'
        DeterministicExtDir    = $null
    },
    [ordered]@{
        Order                  = 2
        Key                    = 'Compilers'
        VsixFile               = 'Roslyn.Compilers.Extension.vsix'
        ExpectedId             = '7922692f-f018-45e7-8f3f-d3b7c0262841'
        ExpectedOrigDisplay    = 'Roslyn Compilers'
        ExpectedPackageId      = $null
        NewDisplayName         = 'VB.Next Compilers'
        NewDescription         = 'VB.Next compilers for isolated Visual Studio builds (independent community fork of Roslyn; not affiliated with Microsoft).'
        DeterministicExtDir    = '[installdir]\Common7\IDE\Extensions\Dark Matter Software\VB.Next Compilers'
    },
    [ordered]@{
        Order                  = 3
        Key                    = 'ServiceHub'
        VsixFile               = 'Roslyn.VisualStudio.ServiceHub.Setup.x64.vsix'
        ExpectedId             = '77E1B4B1-51C4-4B24-9CA2-3CFAC4943DFF'
        ExpectedOrigDisplay    = 'Roslyn ServiceHub Services'
        ExpectedPackageId      = 'Microsoft.CodeAnalysis.VisualStudio.ServiceHub.Setup.x64'
        NewDisplayName         = 'VB.Next ServiceHub Services'
        NewDescription         = 'VB.Next ServiceHub language services for isolated Visual Studio deployment (independent community fork of Roslyn; not affiliated with Microsoft).'
        DeterministicExtDir    = $null
    },
    [ordered]@{
        Order                  = 4
        Key                    = 'LanguageServices'
        VsixFile               = 'Roslyn.VisualStudio.Setup.vsix'
        ExpectedId             = '0b5e8ddb-f12d-4131-a71d-77acc26a798f'
        ExpectedOrigDisplay    = 'Roslyn Language Services'
        ExpectedPackageId      = 'Microsoft.CodeAnalysis.VisualStudio.Setup'
        NewDisplayName         = 'VB.Next Language Services'
        NewDescription         = 'VB.Next Visual Basic and C# language services for isolated Visual Studio deployment (independent community fork of Roslyn; not affiliated with Microsoft).'
        DeterministicExtDir    = $null
    },
    [ordered]@{
        Order                  = 5
        Key                    = 'ExpressionEvaluators'
        VsixFile               = 'ExpressionEvaluatorPackage.vsix'
        ExpectedId             = '21BAC26D-2935-4D0D-A282-AD647E2592B5'
        ExpectedOrigDisplay    = 'Roslyn Expression Evaluators'
        ExpectedPackageId      = 'Microsoft.CodeAnalysis.ExpressionEvaluator'
        NewDisplayName         = 'VB.Next Expression Evaluators'
        NewDescription         = 'VB.Next expression evaluators for isolated Visual Studio debugging (independent community fork of Roslyn; not affiliated with Microsoft).'
        DeterministicExtDir    = $null
    }
)

$licenseSrc = Join-Path $repoRoot 'License.txt'
$thirdPartySrc = Join-Path $repoRoot 'THIRD-PARTY-NOTICES.TXT'
$unsignedNoticeSrc = Join-Path $PSScriptRoot 'UNSIGNED-PREVIEW-NOTICE.txt'
foreach ($req in @($licenseSrc, $thirdPartySrc, $unsignedNoticeSrc)) {
    if (-not (Test-Path -LiteralPath $req -PathType Leaf)) {
        throw "Required license/notice file missing: $req"
    }
}

$OutputRoot = [System.IO.Path]::GetFullPath($OutputRoot)
if (-not (Test-Path -LiteralPath $OutputRoot)) {
    New-Item -ItemType Directory -Path $OutputRoot -Force | Out-Null
}
$stageDir = Join-Path $OutputRoot 'staged-bundle'
if (Test-Path -LiteralPath $stageDir) {
    Remove-Item -LiteralPath $stageDir -Recurse -Force
}
New-Item -ItemType Directory -Path $stageDir -Force | Out-Null

# Copy root legal/notice files
Copy-Item -LiteralPath $licenseSrc -Destination (Join-Path $stageDir 'LICENSE.txt') -Force
Copy-Item -LiteralPath $thirdPartySrc -Destination (Join-Path $stageDir 'THIRD-PARTY-NOTICES.txt') -Force
Copy-Item -LiteralPath $unsignedNoticeSrc -Destination (Join-Path $stageDir 'UNSIGNED-PREVIEW-NOTICE.txt') -Force

$noticeText = @(
    'VB.Next Visual Studio Extension Bundle'
    'Publisher: Dark Matter Software'
    'Support & Issue Tracker: https://github.com/Dark-MatterSoftware/roslyn/issues'
    ''
    'VB.Next is an independent community fork derived from the .NET Compiler Platform (Roslyn).'
    'VB.Next is not affiliated with, endorsed by, or supported by Microsoft Corporation.'
    ''
    'Upstream Copyright & License:'
    '  Copyright (c) .NET Foundation and Contributors. All rights reserved.'
    '  Licensed under the MIT License. See LICENSE.txt and THIRD-PARTY-NOTICES.txt.'
    ''
    'Security & Isolation Disclosure:'
    '  The VSIX Experimental="true" attribute is preserved for Visual Studio extension compatibility'
    '  only and is NOT an isolation or security control. Installation targets an isolated Visual'
    '  Studio root suffix (VbNext) managed by the VB.Next installer.'
    ''
    "Build Provenance:"
    "  Build Identity: $buildIdentity ($BuildChannel)"
    "  $releaseDisclosure"
) -join "`n"
[System.IO.File]::WriteAllText((Join-Path $stageDir 'NOTICE.md'), $noticeText + "`n", $utf8NoBom)

$extRoot = Join-Path $stageDir 'extensions'
New-Item -ItemType Directory -Path $extRoot -Force | Out-Null

$extensionRecords = @()
$languageServicesTargetVer = $null

foreach ($spec in $extensionSpecs) {
    $vsixPath = Join-Path $VsixInputDirectory $spec.VsixFile
    if (-not (Test-Path -LiteralPath $vsixPath -PathType Leaf)) {
        throw "Expected VSIX not found: $vsixPath"
    }
    $sourceVsixHash = (Get-FileHash -LiteralPath $vsixPath -Algorithm SHA256).Hash
    $sourceVsixBytes = (Get-Item -LiteralPath $vsixPath).Length

    $tempExtract = Join-Path $OutputRoot ("_tmp_extract_" + $spec.Key)
    if (Test-Path -LiteralPath $tempExtract) { Remove-Item -LiteralPath $tempExtract -Recurse -Force }
    [System.IO.Compression.ZipFile]::ExtractToDirectory($vsixPath, $tempExtract)

    # Remove OPC packaging metadata files that do not belong in an unpacked VS Extensions folder
    foreach ($opc in @('[Content_Types].xml', 'EULA.rtf')) {
        $p = Join-Path $tempExtract $opc
        if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Force }
    }

    $manifestPath = Join-Path $tempExtract 'extension.vsixmanifest'
    if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
        throw "extension.vsixmanifest missing inside $($spec.VsixFile)"
    }

    # Parse XML fail-closed
    [xml]$xml = Get-Content -LiteralPath $manifestPath -Raw
    $nsMgr = New-Object System.Xml.XmlNamespaceManager($xml.NameTable)
    $ns = $xml.DocumentElement.NamespaceURI
    if (-not $ns) { throw "Unexpected extension.vsixmanifest without XML namespace in $($spec.VsixFile)" }
    $nsMgr.AddNamespace('v', $ns)

    $idNode = $xml.SelectSingleNode('/v:PackageManifest/v:Metadata/v:Identity', $nsMgr)
    $dnNode = $xml.SelectSingleNode('/v:PackageManifest/v:Metadata/v:DisplayName', $nsMgr)
    $descNode = $xml.SelectSingleNode('/v:PackageManifest/v:Metadata/v:Description', $nsMgr)
    $licNode = $xml.SelectSingleNode('/v:PackageManifest/v:Metadata/v:License', $nsMgr)
    $moreInfoNode = $xml.SelectSingleNode('/v:PackageManifest/v:Metadata/v:MoreInfo', $nsMgr)
    $instNode = $xml.SelectSingleNode('/v:PackageManifest/v:Installation', $nsMgr)
    if (-not $idNode -or -not $dnNode -or -not $descNode -or -not $instNode) {
        throw "Unexpected manifest structure in $($spec.VsixFile): missing required Metadata or Installation elements."
    }

    # Fail-closed input validation
    $origId = $idNode.GetAttribute('Id')
    $origVer = $idNode.GetAttribute('Version')
    $origPub = $idNode.GetAttribute('Publisher')
    $origDn = $dnNode.InnerText
    if ($origId -ine $spec.ExpectedId) {
        throw "Unexpected Identity Id in $($spec.VsixFile): got '$origId', expected '$($spec.ExpectedId)'"
    }
    if ($origPub -ne 'Microsoft') {
        throw "Unexpected upstream Publisher in $($spec.VsixFile): got '$origPub', expected 'Microsoft'"
    }
    if ($origDn -ne $spec.ExpectedOrigDisplay) {
        throw "Unexpected upstream DisplayName in $($spec.VsixFile): got '$origDn', expected '$($spec.ExpectedOrigDisplay)'"
    }
    $origExp = $instNode.GetAttribute('Experimental')
    if ($origExp -ne 'true') {
        throw "Expected Experimental='true' in $($spec.VsixFile), got '$origExp'"
    }

    # Transform extension.vsixmanifest
    $idNode.SetAttribute('Publisher', $publisher)
    $idNode.SetAttribute('Version', $effectiveVsixVersion)
    $dnNode.InnerText = $spec.NewDisplayName
    $descNode.InnerText = $spec.NewDescription

    if ($licNode) {
        $licNode.InnerText = 'LICENSE.txt'
    } else {
        $newLic = $xml.CreateElement('License', $ns)
        $newLic.InnerText = 'LICENSE.txt'
        $xml.SelectSingleNode('/v:PackageManifest/v:Metadata', $nsMgr).AppendChild($newLic) | Out-Null
    }
    Copy-Item -LiteralPath $licenseSrc -Destination (Join-Path $tempExtract 'LICENSE.txt') -Force

    if ($moreInfoNode) {
        $moreInfoNode.InnerText = $supportUrl
    } else {
        $newMore = $xml.CreateElement('MoreInfo', $ns)
        $newMore.InnerText = $supportUrl
        $xml.SelectSingleNode('/v:PackageManifest/v:Metadata', $nsMgr).AppendChild($newMore) | Out-Null
    }

    if ($spec.Key -eq 'LanguageServices') {
        $languageServicesTargetVer = $effectiveVsixVersion
    }

    # Transform Expression Evaluator -> Language Services dependency
    $eeDepVersionAfter = $null
    if ($spec.Key -eq 'ExpressionEvaluators') {
        $depNode = $xml.SelectSingleNode("/v:PackageManifest/v:Dependencies/v:Dependency[@Id='0b5e8ddb-f12d-4131-a71d-77acc26a798f']", $nsMgr)
        if (-not $depNode) {
            throw "Expected Language Services dependency (0b5e8ddb-f12d-4131-a71d-77acc26a798f) missing in $($spec.VsixFile)"
        }
        $depNode.SetAttribute('DisplayName', 'VB.Next Language Services')
        $depNode.SetAttribute('Version', "[$effectiveVsixVersion,)")
        $eeDepVersionAfter = $depNode.GetAttribute('Version')
    }

    # Save transformed extension.vsixmanifest deterministically (UTF-8 without BOM, LF)
    $xmlSettings = New-Object System.Xml.XmlWriterSettings
    $xmlSettings.Encoding = $utf8NoBom
    $xmlSettings.Indent = $true
    $xmlSettings.IndentChars = '  '
    $xmlSettings.NewLineChars = "`n"
    $xmlSettings.NewLineHandling = [System.Xml.NewLineHandling]::Replace
    $xw = [System.Xml.XmlWriter]::Create($manifestPath, $xmlSettings)
    try {
        $xml.Save($xw)
    } finally {
        $xw.Dispose()
    }

    # Transform manifest.json (fail closed if missing or unexpected)
    $mfJsonPath = Join-Path $tempExtract 'manifest.json'
    if (-not (Test-Path -LiteralPath $mfJsonPath -PathType Leaf)) {
        throw "manifest.json missing inside $($spec.VsixFile)"
    }
    $mfObj = Get-Content -LiteralPath $mfJsonPath -Raw | ConvertFrom-Json
    if ($mfObj.vsixId -ine $spec.ExpectedId) {
        throw "manifest.json vsixId mismatch in $($spec.VsixFile): '$($mfObj.vsixId)'"
    }
    $mfObj.version = $effectiveVsixVersion

    $origExtDir = $mfObj.extensionDir
    if ($spec.DeterministicExtDir) {
        $mfObj.extensionDir = $spec.DeterministicExtDir
    } elseif ($mfObj.extensionDir -match '\\[a-z0-9]{8}\.[a-z0-9]{3}$') {
        throw "Unexpected nondeterministic extensionDir in $($spec.VsixFile): '$($mfObj.extensionDir)'"
    }

    # Replace /EULA.rtf with /LICENSE.txt in manifest.json files array & verify complete disk alignment
    $replacedEula = $false
    $newFileEntries = @()
    foreach ($fe in $mfObj.files) {
        if ($fe.fileName -ieq '/EULA.rtf') {
            $newFileEntries += [ordered]@{ fileName = '/LICENSE.txt'; sha256 = $null }
            $replacedEula = $true
        } else {
            $newFileEntries += [ordered]@{ fileName = $fe.fileName; sha256 = $fe.sha256 }
        }
    }
    if (-not $replacedEula) {
        throw "Expected /EULA.rtf entry not found in manifest.json of $($spec.VsixFile)"
    }
    $mfObj.files = $newFileEntries

    # Verify every file in manifest.json exists on disk and recompute installSizes.targetDrive
    $calcTargetDrive = [int64]0
    $listedSet = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    foreach ($fe in $mfObj.files) {
        $relPath = $fe.fileName.TrimStart('/').Replace('/', '\')
        $fullPath = Join-Path $tempExtract $relPath
        if (-not (Test-Path -LiteralPath $fullPath -PathType Leaf)) {
            throw "manifest.json in $($spec.VsixFile) references missing file: $($fe.fileName)"
        }
        $calcTargetDrive += (Get-Item -LiteralPath $fullPath).Length
        [void]$listedSet.Add($fe.fileName)
    }
    $diskPayloadFiles = Get-ChildItem -LiteralPath $tempExtract -Recurse -File | ForEach-Object {
        '/' + $_.FullName.Substring($tempExtract.Length + 1).Replace('\', '/')
    }
    foreach ($df in $diskPayloadFiles) {
        if ($df -ieq '/catalog.json' -or $df -ieq '/manifest.json') { continue }
        if (-not $listedSet.Contains($df)) {
            throw "Disk file '$df' in $($spec.VsixFile) is missing from manifest.json files inventory."
        }
    }
    $mfObj.installSizes.targetDrive = $calcTargetDrive

    $mfJsonOut = ($mfObj | ConvertTo-Json -Depth 10 -Compress) + "`n"
    [System.IO.File]::WriteAllText($mfJsonPath, $mfJsonOut, $utf8NoBom)

    # Transform catalog.json (fail closed if missing or unexpected)
    $catJsonPath = Join-Path $tempExtract 'catalog.json'
    if (-not (Test-Path -LiteralPath $catJsonPath -PathType Leaf)) {
        throw "catalog.json missing inside $($spec.VsixFile)"
    }
    $catObj = Get-Content -LiteralPath $catJsonPath -Raw | ConvertFrom-Json
    if (-not $catObj.info -or -not $catObj.info.id) {
        throw "catalog.json missing info.id in $($spec.VsixFile)"
    }
    $catObj.info.id = [regex]::Replace($catObj.info.id, ',version=[^,]+', ",version=$effectiveVsixVersion")

    foreach ($pkg in $catObj.packages) {
        $pkg.version = $effectiveVsixVersion
        if ($pkg.PSObject.Properties['dependencies'] -and $pkg.dependencies) {
            foreach ($depProp in $pkg.dependencies.PSObject.Properties) {
                if ($depProp.Value -eq $origVer) {
                    $depProp.Value = $effectiveVsixVersion
                }
            }
        }
        if ($pkg.PSObject.Properties['localizedResources'] -and $pkg.localizedResources) {
            foreach ($lr in $pkg.localizedResources) {
                $lr.title = $spec.NewDisplayName
                $lr.description = $spec.NewDescription
            }
        }
        if ($pkg.PSObject.Properties['extensionDir'] -and $pkg.extensionDir) {
            if ($spec.DeterministicExtDir) {
                $pkg.extensionDir = $spec.DeterministicExtDir
            } elseif ($pkg.extensionDir -match '\\[a-z0-9]{8}\.[a-z0-9]{3}$') {
                throw "Unexpected nondeterministic extensionDir in catalog.json of $($spec.VsixFile): '$($pkg.extensionDir)'"
            }
        }
        if ($pkg.PSObject.Properties['installSizes'] -and $pkg.installSizes -and $pkg.installSizes.PSObject.Properties['targetDrive']) {
            $pkg.installSizes.targetDrive = $calcTargetDrive
        }
    }

    $catJsonOut = ($catObj | ConvertTo-Json -Depth 10 -Compress) + "`n"
    [System.IO.File]::WriteAllText($catJsonPath, $catJsonOut, $utf8NoBom)

    # Move into deterministic publisher-derived layout: extensionsDark Matter SoftwareVB.Next <Component><version>
    $relExtPath = "extensions\$publisher\$($spec.NewDisplayName)\$effectiveVsixVersion"
    $destExtDir = Join-Path $stageDir $relExtPath
    $destParent = Split-Path -Parent $destExtDir
    if (-not (Test-Path -LiteralPath $destParent)) {
        New-Item -ItemType Directory -Path $destParent -Force | Out-Null
    }
    Move-Item -LiteralPath $tempExtract -Destination $destExtDir

    $transformedManifestHash = (Get-FileHash -LiteralPath (Join-Path $destExtDir 'extension.vsixmanifest') -Algorithm SHA256).Hash
    $transformedCatalogHash = (Get-FileHash -LiteralPath (Join-Path $destExtDir 'catalog.json') -Algorithm SHA256).Hash
    $transformedMfJsonHash = (Get-FileHash -LiteralPath (Join-Path $destExtDir 'manifest.json') -Algorithm SHA256).Hash

    $extensionRecords += [ordered]@{
        order                     = $spec.Order
        key                       = $spec.Key
        sourceVsix                = $spec.VsixFile
        sourceVsixBytes           = $sourceVsixBytes
        sourceVsixSha256          = $sourceVsixHash
        identityId                = $origId
        publisher                 = $publisher
        displayName               = $spec.NewDisplayName
        description               = $spec.NewDescription
        originalInternalVersion   = $origVer
        internalVsixVersion       = $effectiveVsixVersion
        experimentalAttribute     = 'true'
        experimentalSecurityNote  = 'Not an isolation or security control.'
        packageIdPreserved        = $spec.ExpectedPackageId
        licenseFile               = 'LICENSE.txt'
        moreInfoUrl               = $supportUrl
        eeLanguageServicesDep     = $eeDepVersionAfter
        originalExtensionDir      = $origExtDir
        packagedExtensionDir      = $mfObj.extensionDir
        targetInstallRelativePath = "Extensions\$publisher\$($spec.NewDisplayName)\$effectiveVsixVersion"
        bundleRelativePath        = $relExtPath.Replace('\', '/')
        manifestSha256            = $transformedManifestHash
        catalogJsonSha256         = $transformedCatalogHash
        manifestJsonSha256        = $transformedMfJsonHash
        payloadFileCount          = $mfObj.files.Count
        installSizeBytes          = $calcTargetDrive
    }
}

# Include HostCompatScan tool
$hostCompatDir = $HostCompatScanDirectory
if (-not $hostCompatDir) {
    $candidateBin = Join-Path $repoRoot 'artifacts\bin\HostCompatScan\Release\net472'
    if (Test-Path -LiteralPath $candidateBin -PathType Container) { $hostCompatDir = $candidateBin }
}
if (-not $hostCompatDir -or -not (Test-Path -LiteralPath (Join-Path $hostCompatDir 'HostCompatScan.exe') -PathType Leaf)) {
    throw "HostCompatScan.exe not found. Pass -HostCompatScanDirectory pointing to the Release build output."
}
$toolsDest = Join-Path $stageDir 'tools\HostCompatScan'
New-Item -ItemType Directory -Path $toolsDest -Force | Out-Null
Get-ChildItem -LiteralPath $hostCompatDir -File | Where-Object { $_.Extension -in @('.exe', '.dll', '.config') } | ForEach-Object {
    Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $toolsDest $_.Name) -Force
}

if ($SignCallback) {
    & $SignCallback $stageDir
}

# Write VERSION.txt
$versionTxt = @(
    "ProductVersion=$ProductVersion"
    "BuildChannel=$BuildChannel"
    "IsPublishedRelease=$isPublishedRelease"
    "BuildIdentity=$buildIdentity"
    "InternalVsixVersion=$effectiveVsixVersion"
    "InternalVsixVersionPolicy=$versionPolicyLabel"
    "SourceCommit=$SourceCommit"
    "SourceBranch=$branch"
    "SdkVersion=$SdkVersion"
    "SigningStatus=unsigned-preview"
    "ReleaseDisclosure=$releaseDisclosure"
) -join "`n"
[System.IO.File]::WriteAllText((Join-Path $stageDir 'VERSION.txt'), $versionTxt + "`n", $utf8NoBom)

# Build deterministic per-file SHA-256 inventory (excluding bundle-manifest.json itself)
$allFiles = Get-ChildItem -LiteralPath $stageDir -File -Recurse | Sort-Object { $_.FullName.Substring($stageDir.Length + 1).Replace('\', '/') }
$fileRecords = @()
$digestLines = New-Object System.Collections.Generic.List[string]
$totalBytes = [int64]0
foreach ($f in $allFiles) {
    $rel = $f.FullName.Substring($stageDir.Length + 1).Replace('\', '/')
    $hash = (Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256).Hash
    $fileRecords += [ordered]@{
        path   = $rel
        bytes  = $f.Length
        sha256 = $hash
    }
    $digestLines.Add("$rel|$($f.Length)|$hash")
    $totalBytes += $f.Length
}
$sha256Alg = [System.Security.Cryptography.SHA256]::Create()
try {
    $digestBytes = $utf8NoBom.GetBytes(($digestLines -join "`n"))
    $inventoryDigest = ([System.BitConverter]::ToString($sha256Alg.ComputeHash($digestBytes))).Replace('-', '')
} finally {
    $sha256Alg.Dispose()
}

$bundleManifest = [ordered]@{
    schemaVersion               = '1.1'
    productName                 = 'VB.Next Visual Studio Integration'
    publisher                   = $publisher
    supportUrl                  = $supportUrl
    productVersion              = $ProductVersion
    buildChannel                = $BuildChannel
    isPublishedRelease          = $isPublishedRelease
    buildIdentity               = $buildIdentity
    releaseDisclosure           = $releaseDisclosure
    internalVsixVersion         = $effectiveVsixVersion
    internalVsixVersionPolicy   = $versionPolicyLabel
    immutabilityPolicy          = 'Published release artifacts are immutable; changed public release artifacts require a product version increment (no same-version repack or hotfix revision).'
    publicIsolatedRootSuffix    = 'VbNext'
    sourceProvenance            = [ordered]@{
        commit           = $SourceCommit
        shortCommit      = $shortCommit
        branch           = $branch
        workingTreeClean = $workingTreeClean
        sourceTreeStatus = $(if ($workingTreeClean) { 'clean' } else { 'dirty' })
        sdkVersion       = $SdkVersion
    }
    supportedHostConfigurations = @(
        [ordered]@{
            visualStudioVersion = '18.13.12503.80'
            architecture        = 'amd64'
            requiredWorkloads   = @('.NET desktop development')
            minimumNetFramework = '4.7.2'
            note                = 'Compatibility claims are limited strictly to verified host configurations.'
        }
    )
    signing                     = [ordered]@{
        status                     = 'unsigned-preview'
        disclosureFile             = 'UNSIGNED-PREVIEW-NOTICE.txt'
        integrityMethod            = 'SHA-256'
        futureSigningHookSupported = $true
    }
    upgradeAndRollbackIdentity  = [ordered]@{
        primaryIdentity         = 'inventoryDigest'
        note                    = 'Internal VSIX version is not used as the sole upgrade or rollback identity.'
        historicalMigrationNote = 'Historical dev installs used 42.42.42.4242424 under Extensions\Microsoft\...; Stage 3 installer must handle explicit downgrade-by-version migration to Extensions\Dark Matter Software\...\<product-aligned-version>.'
    }
    extensions                  = $extensionRecords
    inventory                   = [ordered]@{
        fileCount       = $fileRecords.Count
        totalBytes      = $totalBytes
        inventoryDigest = $inventoryDigest
    }
    files                       = $fileRecords
}

$bundleManifestPath = Join-Path $stageDir 'bundle-manifest.json'
$bundleJson = ($bundleManifest | ConvertTo-Json -Depth 10) -replace "`r`n", "`n"
[System.IO.File]::WriteAllText($bundleManifestPath, $bundleJson + "`n", $utf8NoBom)

# Create deterministic ZIP (sorted entries, fixed UTC timestamp 2026-01-01T00:00:00Z)
$zipName = "VbNext-VS-$buildIdentity-win-x64.zip"
$zipPath = Join-Path $OutputRoot $zipName
if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }

$fixedTimestamp = [DateTimeOffset]::new(2026, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
$zipFiles = Get-ChildItem -LiteralPath $stageDir -File -Recurse | Sort-Object { $_.FullName.Substring($stageDir.Length + 1).Replace('\', '/') }

$fs = [System.IO.File]::Open($zipPath, [System.IO.FileMode]::CreateNew, [System.IO.FileAccess]::Write)
try {
    $archive = New-Object System.IO.Compression.ZipArchive($fs, [System.IO.Compression.ZipArchiveMode]::Create, $false)
    try {
        foreach ($zf in $zipFiles) {
            $entryName = $zf.FullName.Substring($stageDir.Length + 1).Replace('\', '/')
            $entry = $archive.CreateEntry($entryName, [System.IO.Compression.CompressionLevel]::Optimal)
            $entry.LastWriteTime = $fixedTimestamp
            $inStream = [System.IO.File]::OpenRead($zf.FullName)
            try {
                $outStream = $entry.Open()
                try {
                    $inStream.CopyTo($outStream)
                } finally {
                    $outStream.Dispose()
                }
            } finally {
                $inStream.Dispose()
            }
        }
    } finally {
        $archive.Dispose()
    }
} finally {
    $fs.Dispose()
}

$zipHash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash
$zipLen = (Get-Item -LiteralPath $zipPath).Length
$sha256File = "$zipPath.sha256"
[System.IO.File]::WriteAllText($sha256File, "$zipHash *$zipName`n", $utf8NoBom)

Write-Output "PACKAGE_BUILT: $zipPath"
Write-Output "ZIP_BYTES: $zipLen"
Write-Output "ZIP_SHA256: $zipHash"
Write-Output "CHECKSUM_FILE: $sha256File"
Write-Output "INVENTORY_DIGEST: $inventoryDigest ($($fileRecords.Count) files, $totalBytes B)"
Write-Output "PRODUCT_VERSION: $ProductVersion | BUILD_IDENTITY: $buildIdentity ($BuildChannel) | INTERNAL_VSIX_VERSION: $effectiveVsixVersion ($versionPolicyLabel)"
