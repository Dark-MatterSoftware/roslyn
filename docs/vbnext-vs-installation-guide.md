# VB.Next Visual Studio Installation & Operations Guide (Preview)

> **Independent Community Project:** VB.Next is an independent community effort by Dark Matter Software. It is not affiliated with, endorsed by, sponsored by, or supported by Microsoft Corporation. Report VB.Next issues at [https://github.com/Dark-MatterSoftware/roslyn/issues](https://github.com/Dark-MatterSoftware/roslyn/issues) — do not report VB.Next issues to Microsoft.

> **Unsigned Preview Disclosure:** This preview distribution is **unsigned** (no Authenticode or VSIX publisher certificate). SHA-256 checksums verify download integrity only and do not establish cryptographic publisher signing. See [Unsigned Preview Notice](vbnext-vs-unsigned-preview-notice.md) and `UNSIGNED-PREVIEW-NOTICE.txt`.

---

## 1. System Requirements and Verified Visual Studio Versions

### System Requirements
- **Operating System:** 64-bit (x64 / amd64) Windows.
- **Shell:** Windows PowerShell 5.1 or later.
- **Visual Studio:** A complete, launchable installation of **Visual Studio 18 (Community / Release)** on a verified host version listed below, with the **.NET desktop development** workload (and Visual Basic support) installed.
- **Isolation:** VB.Next installs exclusively into an isolated Visual Studio root-suffix hive (default: `VbNext`). Your ordinary Visual Studio hive is never modified.

### Officially Verified Visual Studio Host Versions

| Visual Studio Channel / Release | Full `installationVersion` | Status | Verification Scope |
|---|---|---|---|
| Visual Studio 18.13.0 (Release) | `18.13.12503.80` | **Verified** (built-in) | Full isolated install, upgrade, rollback, uninstall, live CLI/IDE/debugger verification |
| Visual Studio 18.13.2 (Release) | `18.13.12514.329` | **Verified** (built-in) | Servicing-update verification (`18.13.0` -> `18.13.2`), fail-closed refusal, `RefreshForVsUpdate`, live CLI/IDE/debugger verification |
| Visual Studio Insiders (`18.14.*`) | All Insiders builds | **Not Supported** | Rejected fail-closed with `[UNVERIFIED_HOST_VERSION]` |
| Any other Visual Studio version | Unlisted versions | **Unverified** | Rejected fail-closed with `[UNVERIFIED_HOST_VERSION]` |

**Qualification on Visual Studio Updates:** Compatibility between `18.13.12503.80` and `18.13.12514.329` has been verified as a **servicing update** (`18.13.0` -> `18.13.2`). **Minor-version Visual Studio update compatibility** (for example, `18.13.x` -> `18.14.x`) has **not** yet been verified and remains an outstanding qualification.

---

## 2. Package Download and Integrity Verification

Official preview distributions are published via **GitHub Releases** at:
- [https://github.com/Dark-MatterSoftware/roslyn/releases](https://github.com/Dark-MatterSoftware/roslyn/releases)

Visual Studio Marketplace distribution is **deferred** for this preview phase.

### Step 1: Verify Distribution Checksums (`SHA256SUMS.txt`)
After downloading and extracting the distribution archive, verify file integrity from the extracted distribution root using PowerShell:

```powershell
Get-Content .\SHA256SUMS.txt | ForEach-Object {
    if ($_ -match '^([0-9A-Fa-f]{64})\s+\*?(.+)$') {
        $expected = $Matches[1].ToUpperInvariant()
        $relPath  = $Matches[2].Trim()
        $actual   = (Get-FileHash -Algorithm SHA256 -LiteralPath $relPath).Hash.ToUpperInvariant()
        if ($actual -ne $expected) {
            throw "CHECKSUM MISMATCH for $relPath (expected $expected, got $actual)"
        }
        Write-Output "OK  $relPath"
    }
}
```

You can also verify the payload archive directly against its companion `.sha256` file:

```powershell
Get-FileHash -Algorithm SHA256 .\payload\VbNext-VS-*.zip
Get-Content .\payload\VbNext-VS-*.zip.sha256
```

### Step 2: Run the Package Integrity Verifier
Run `Test-VbNextVsPackage.ps1` to validate the archive checksum, `bundle-manifest.json`, `VERSION.txt`, per-file SHA-256 inventory, and all five VSIX manifests (`extension.vsixmanifest`, `catalog.json`, `manifest.json`):

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Test-VbNextVsPackage.ps1 `
    -ZipPath .\payload\VbNext-VS-1.0.0-preview.5-win-x64.zip `
    -ExpectedBuildChannel release
```

*(Note: `Install-VbNextVS.ps1` also runs `Test-VbNextVsPackage.ps1` automatically before making any changes.)*

---

## 3. First-Time Installation

Close any running Visual Studio, MSBuild, or `VBCSCompiler.exe` processes targeting the destination hive, then run `Install-VbNextVS.ps1` from the extracted distribution root:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Install-VbNextVS.ps1 `
    -BundleZipPath .\payload\VbNext-VS-1.0.0-preview.5-win-x64.zip `
    -RootSuffix VbNext `
    -ExpectedBuildChannel release
```

### Optional Parameters
- `-RootSuffix <name>`: Isolated hive suffix (default: `VbNext`; must start with a letter, 2–41 alphanumeric/underscore characters, never empty).
- `-ExpectedBuildChannel <release|development>`: Explicit build-channel contract forwarded to `Test-VbNextVsPackage.ps1`. Pass `-ExpectedBuildChannel release` when installing a public release-channel bundle such as Preview 5; authorized development builds use `-ExpectedBuildChannel development` (the default for repository development workflows). Mismatched, missing, unknown, or inconsistent channel metadata fails closed before any installation state is modified.
- `-InstanceId <id>` or `-VsInstallPath <path>`: Explicitly select a Visual Studio instance when multiple instances are installed.
- `-DryRunValidationOnly`: Validate prerequisites, host version, and package integrity without modifying disk state.

### What First-Time Installation Does
1. Verifies 64-bit Windows, safe `RootSuffix`, and a built-in verified Visual Studio host version.
2. Verifies the bundle archive and every file inside it via `Test-VbNextVsPackage.ps1`.
3. Checks hive ownership and runs a file-lock preflight (Restart Manager) without terminating any processes.
4. Extracts all five VB.Next extensions into the isolated `%LOCALAPPDATA%\Microsoft\VisualStudio\18.0_<InstanceId><RootSuffix>\Extensions\Dark Matter Software\` directory.
5. Registers all five extensions via `VsRegEdit`, writes hive-scoped MSBuild `ImportBefore` compiler-routing files, invalidates only the isolated hive's `ComponentModelCache`, regenerates the isolated merged `devenv.exe.config`, and runs `HostCompatScan.exe` (requiring `0` blocking findings).
6. Writes `install-state.json` and `host-pin.json` with `status=Verified` and `launchReady=true` only after all checks pass.

---

## 4. Launching VB.Next and Selecting the `vbnext` Language Version

### Launching Visual Studio with VB.Next
Always launch through the fail-closed public launcher:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Launch-VbNextVS.ps1 `
    -RootSuffix VbNext
```

To open a specific solution or project:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Launch-VbNextVS.ps1 `
    -RootSuffix VbNext `
    -Project C:\Path\To\MySolution.sln
```

To verify launch readiness without starting Visual Studio, pass `-DryRun`.

### First-Start Visual Studio Configuration Transition and Validated Rebinding
On normal launches where the isolated hive's merged `devenv.exe.config` SHA-256 matches the recorded `HostCompatScan` binding, `Launch-VbNextVS.ps1` takes the **exact-hash fast path** (`ConfigBinding=ExactHashFastPath`).

During the **first interactive Visual Studio 18 startup** of a newly installed isolated hive, Visual Studio regenerates the hive's merged `devenv.exe.config` without contributions from the host's excluded `Microsoft.VisualStudio.ApplicationInsights` (`AppInsights\Core`) system component (whose manifest targets `[16.0,17.0)`). On verified host `18.13.12514.329`, this transition changes only four `dependentAssembly` entries under `configuration/runtime/assemblyBinding`:
- Removes `Microsoft.ApplicationInsights` (`2.4.0.0`) and `Microsoft.VisualStudio.ApplicationInsights` (`18.0.0.0`) `codeBase` entries contributed by `AppInsights\Core`.
- Rehomes `LiveCharts` (`0.9.7.0`) and `LiveCharts.Wpf` (`0.9.7.0`) `codeBase` entries from `AppInsights\Core` to `UpgradeAssistant`.

When `Launch-VbNextVS.ps1` detects a merged configuration hash mismatch on a subsequent launch, it permits **validated rebinding** (`ConfigBinding=ValidatedRebind`) **only** when all of the following succeed:
1. Host instance ID, host version, installation path, internal VSIX version, and installed extensions inventory digest all match the recorded install state.
2. The stored baseline merged configuration snapshot exists and matches its recorded SHA-256.
3. Strict semantic XML validation confirms zero changes outside `runtime/assemblyBinding/dependentAssembly`, zero `bindingRedirect` changes, zero unexpected additions/removals, and verifies every removed entry against the host `AppInsights\Core` `.pkgdef` (and absent from `UpgradeAssistant`) and every rehomed entry against both the host `AppInsights\Core` and `UpgradeAssistant` `.pkgdef` registrations (exact assembly name, `publicKeyToken`, `culture`, `version`, resolved `$PackageFolder$` path, and target DLL existence).
4. A fresh `HostCompatScan.exe` run against the live merged configuration exits `0` with `0` blocking findings.

Rebinding commits updated baseline, scan, `install-state.json`, and `host-pin.json` atomically using a pending marker and records an audit entry in `configRebindHistory`. Any unauthorized, ambiguous, or uncharacterized configuration change fails closed (`[HOSTCOMPATSCAN_BINDING_MISMATCH]`), as do blocking scans (`[HOSTCOMPATSCAN_BLOCKING]`) and interrupted or inconsistent rebinds (`[HOSTCOMPATSCAN_REBIND_INTERRUPTED]` / `[HOSTCOMPATSCAN_STATE_INCONSISTENT]`). There is no public bypass switch, automatic reinstall, or unconditional refresh.

- **Host-Version Qualification:** This first-start configuration transition and validated rebinding path have been characterized and end-to-end verified on Visual Studio 18.13.2 Release (`18.13.12514.329`). Other Visual Studio host versions remain unverified for this transition; any uncharacterized configuration rewrite fails closed.

### Selecting the `vbnext` Language Version
In your Visual Basic project file (`.vbproj`), set `<LangVersion>` to `vbnext` (and optionally enable nullable reference types):

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <LangVersion>vbnext</LangVersion>
    <Nullable>enable</Nullable>
  </PropertyGroup>
</Project>
```

When invoking `vbc.exe` directly from the command line, pass `/langversion:vbnext` (and optionally `/nullable:enable`).

---

## 5. Upgrading an Existing Installation

To upgrade an existing owned VB.Next installation to a newer verified bundle, close Visual Studio and run `Install-VbNextVS.ps1` targeting the same `-RootSuffix`:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Install-VbNextVS.ps1 `
    -BundleZipPath .\payload\VbNext-VS-<new-version>-win-x64.zip `
    -RootSuffix VbNext `
    -ExpectedBuildChannel release
```

Before replacing files, the installer:
1. Verifies the new bundle integrity and runs a file-lock preflight.
2. Captures a self-contained **rollback snapshot** of the currently verified installation (extensions, state, pin, and compiler routing).
3. Replaces the extension payloads, updates all five registrations and compiler routing, rebuilds the isolated MEF cache and merged `devenv.exe.config`, and validates with `HostCompatScan.exe`.

---

## 6. Refreshing After a Visual Studio Update

When Visual Studio updates to a new build, the public launcher **fails closed** with `[HOST_VERSION_DRIFT]` or `[UNVERIFIED_HOST_VERSION]` until the isolated VB.Next installation is refreshed and re-verified against the updated host.

### Refreshing on a Built-In Verified Host Version
After updating Visual Studio to a version in the built-in verified host list (for example, updating from `18.13.12503.80` to `18.13.12514.329`):

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Restore-VbNextVS.ps1 `
    -Action RefreshForVsUpdate `
    -RootSuffix VbNext
```

*(Equivalent direct script: `.\scripts\Refresh-VbNextVS.ps1 -RootSuffix VbNext`.)*

### What `RefreshForVsUpdate` Does
1. Detects the live Visual Studio instance identity and version and enforces the host compatibility decision gate.
2. Verifies hive ownership and installed extension inventory integrity (SHA-256 digest match).
3. Runs a file-lock preflight without terminating processes.
4. Marks `install-state.json` and `host-pin.json` as `RefreshInProgress` / `launchReady=false` (while preserving any existing rollback snapshot).
5. Invalidates only the owned isolated `ComponentModelCache`, verifies all five extension registrations and hive-scoped compiler routing, regenerates merged `devenv.exe.config`, and runs a fresh `HostCompatScan` bound to the updated host identity, version, inventory digest, and merged configuration SHA-256.
6. Restores `status=Verified` and `launchReady=true` only after all checks succeed with zero blocking findings.

---

## 7. Rolling Back to a Previous Version

If an upgrade introduces an issue and a rollback snapshot is present, close Visual Studio and run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Restore-VbNextVS.ps1 `
    -Action Rollback `
    -RootSuffix VbNext
```

*(Equivalent direct script: `.\scripts\Rollback-VbNextVS.ps1 -RootSuffix VbNext`.)*

Rollback verifies hive ownership and file locks, restores the previous extension payloads, registrations, compiler routing, and state, rebuilds the isolated MEF cache and merged configuration, and runs `HostCompatScan` before re-enabling `launchReady=true`.

---

## 8. Uninstalling Safely

To completely remove an owned isolated VB.Next installation without affecting your ordinary Visual Studio hive or unrelated environments, close Visual Studio and run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Restore-VbNextVS.ps1 `
    -Action Uninstall `
    -RootSuffix VbNext
```

*(Equivalent direct script: `.\scripts\Uninstall-VbNextVS.ps1 -RootSuffix VbNext`.)*

Uninstall establishes ownership before deleting anything, then removes only resources belonging to that installation:
- The isolated local and roaming Visual Studio hive folders for `<InstanceId><RootSuffix>`.
- The hive-scoped MSBuild `ImportBefore` compiler-routing files (preserving any unrelated `ImportBefore` files).
- The installation state directory (including rollback snapshots and tools), host pin file, and owned shortcuts.

---

## 9. Locked-File Troubleshooting

Before modifying files during install, upgrade, refresh, rollback, or uninstall, VB.Next runs a Windows Restart Manager preflight check.

If a target file is locked, the operation fails closed with `[TARGET_RESOURCES_LOCKED]` and prints:
- The locked file paths (for example, `Microsoft.Build.Tasks.CodeAnalysis.dll` or `VBCSCompiler.exe`).
- Confirmed blocking process names and PIDs.
- Any observable uncertain build processes.

**Policy:** VB.Next scripts **never** force-terminate Visual Studio, MSBuild, or compiler server processes.

### How to Resolve
1. Save your work and close Visual Studio normally.
2. Wait a few seconds for background `MSBuild.exe` and `VBCSCompiler.exe` processes to exit.
3. If a lingering compiler server or build node remains, stop it cleanly (for example, `dotnet build-server shutdown` or closing the reported PID in Task Manager once you confirm it is safe).
4. Re-run the install, upgrade, refresh, rollback, or uninstall command. Existing installation state and pins remain unchanged after a lock rejection.

---

## 10. Failed or Interrupted Operation Recovery

All lifecycle operations are designed to **fail closed**:
- If an install, upgrade, refresh, or rollback is interrupted or fails a validation step (such as `[HOSTCOMPATSCAN_BLOCKING]` or an unexpected interruption after MEF cache invalidation), the state and pin are recorded as non-verified (for example, `RefreshFailed`, `RollbackFailed`, or `Failed`) with `launchReady=false`.
- `Launch-VbNextVS.ps1` refuses to start Visual Studio (`[LAUNCH_BLOCKED_NOT_VERIFIED]` or `[LAUNCH_BLOCKED_PIN_NOT_READY]`) until a clean verified state is restored.
- Existing rollback snapshots are **preserved** during failed refresh attempts.

### Recovery Steps
1. Read the error token in the console output (for example, `[TARGET_RESOURCES_LOCKED]`, `[UNVERIFIED_HOST_VERSION]`, `[HOSTCOMPATSCAN_BLOCKING]`, or `[INSTALLED_INVENTORY_MISMATCH]`).
2. Resolve the underlying cause (close locked processes, verify host version, or inspect the `HostCompatScan` report under the state root).
3. For an interrupted or failed refresh, re-run `Restore-VbNextVS.ps1 -Action RefreshForVsUpdate`.
4. For a failed upgrade (or if you want to return to the prior verified bundle), run `Restore-VbNextVS.ps1 -Action Rollback`.
5. If installed files were corrupted outside the installer, uninstall cleanly with `Restore-VbNextVS.ps1 -Action Uninstall` and perform a fresh install from a verified bundle.

---

## 11. Unsupported Host Behavior and Local Compatibility Testing

### Fail-Closed Behavior on Unverified Hosts
If your Visual Studio instance is not in the built-in verified host list, `Install-VbNextVS.ps1`, `Launch-VbNextVS.ps1`, `Rollback-VbNextVS.ps1`, and `Refresh-VbNextVS.ps1` reject the operation fail-closed with:

```text
[UNVERIFIED_HOST_VERSION] Visual Studio version '<version>' at '<path>' is not in the verified host list (18.13.12503.80, 18.13.12514.329).
```

No Visual Studio process is launched and no installation state is modified.

### Locally Authorized Compatibility Testing (`-HostApprovalPath`)
Advanced users or maintainers who wish to test an updated, unverified Visual Studio host on an existing isolated installation can pass a local JSON approval record to `RefreshForVsUpdate`:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Restore-VbNextVS.ps1 `
    -Action RefreshForVsUpdate `
    -RootSuffix VbNext `
    -HostApprovalPath .\my-local-host-approval.json
```

Required JSON fields in the approval record:

```json
{
  "schemaVersion": "1.0",
  "decision": "Approved",
  "hostInstanceId": "<vswhere-instance-id>",
  "hostVersion": "<exact-installationVersion>",
  "hostInstallationPath": "<exact-installationPath>",
  "approvedBy": "<local-tester-name>",
  "approvedUtc": "2026-12-24T22:00:00Z",
  "classification": "LocalCompatibilityTest",
  "reason": "Local compatibility testing on an unverified Visual Studio update"
}
```

### Important Security and Support Distinctions
1. **Approval-record hashes establish consistency, NOT authenticated publisher approval:** When a refresh uses `-HostApprovalPath`, the scripts persist a copy of the approval record (`host-approval.json`) and record its SHA-256 hash in `install-state.json` and `host-pin.json`. The launcher re-checks that hash before starting Visual Studio (`[HOST_APPROVAL_TAMPERED]` on mismatch). That SHA-256 hash proves only **local file consistency and tamper detection** between the persisted approval file and the installation state — it is **not** a cryptographic signature and does **not** represent authenticated publisher approval from Dark Matter Software or Microsoft.
2. **Locally authorized compatibility testing vs. officially supported host versions:** Supplying `-HostApprovalPath` authorizes **local compatibility testing only**. It never modifies the built-in verified host list, and a host tested via a local approval record is **not** an officially supported or verified Visual Studio version until it has been formally verified and promoted into the built-in verified host list in a published VB.Next release.

---

## 12. Known Limitations, Versioning Policy, and Support Reporting

### Known Limitations & Policies
- **Unsigned Preview:** Binaries, VSIX payloads, and PowerShell scripts are unsigned. Windows SmartScreen or PowerShell execution policy may prompt before execution.
- **Servicing-Update Qualification:** Verified host promotion covers the `18.13.0` -> `18.13.2` servicing update. Minor-version Visual Studio update compatibility remains unverified.
- **Distribution Channel:** Preview releases are distributed via **GitHub Releases** only. Visual Studio Marketplace distribution is deferred.
- **Product-Aligned Versioning:** Public product versions follow semantic preview naming (for example, `1.0.0-preview.5`), while internal VSIX manifest versions use monotonic four-part numeric mapping (`Major.Minor.Patch.Revision`, where Preview `N` maps to `1..9000`, RC `N` maps to `9001..9999`, and Stable maps to `10000`; for example, Preview 5 uses internal VSIX version `1.0.0.5`).
- **Isolated Hive Only:** Installation into the ordinary Visual Studio hive is intentionally blocked.
- **Historical Stage 7 Development Payload vs. Preview 5 Release-Channel Artifact:** The earlier validated Stage 7 payload (`VbNext-VS-1.0.0-preview.4-dev.91296de8-win-x64.zip`, internal VSIX version `1.0.0.4`, historical) was a development snapshot built on the Preview 4 baseline. The Preview 5 release-channel payload is `VbNext-VS-1.0.0-preview.5-win-x64.zip` (internal VSIX version `1.0.0.5`). Standalone public distributions are assembled reproducibly from a verified bundle ZIP via `vbnext/packaging/Build-VbNextPublicDistribution.ps1`.

- **Traditional non-SDK Visual Basic projects and `vbnext`:** A traditional (non-SDK) Visual Basic project that stores `<LangVersion>vbnext</LangVersion>` continues to receive the Microsoft project-system warning `Load of property 'LangVersion' failed. The specified language version is invalid.` The warning comes from proprietary legacy Visual Basic project-system validation (`msvbprj.dll` / `msvbprjui.dll`), not from the VB.Next compiler. The stored project-file value remains `vbnext`, and existing evidence demonstrates successful VB.Next compilation. This is an accepted compatibility qualification, not a fixed defect. The existing workspace alignment does not suppress, hide, or remove the warning. Legacy project-automation reads of `LangVersion` can fail and remain a documented limitation. SDK-style projects do not use that legacy validator. Do not modify Microsoft binaries, suppress the warning as a substitute for remediation, or migrate projects to SDK-style format to avoid the warning.

### Reporting Issues
Report bugs, compatibility findings, or installation errors at:
- **[https://github.com/Dark-MatterSoftware/roslyn/issues](https://github.com/Dark-MatterSoftware/roslyn/issues)**

Do **not** report VB.Next issues to Microsoft.

When filing an issue, please include:
1. Visual Studio edition, channel, and exact `installationVersion` (from `vswhere.exe`).
2. The VB.Next bundle filename and `VERSION.txt` contents.
3. The exact command you ran and the full error token/output (e.g., `[HOSTCOMPATSCAN_BLOCKING]`, `[TARGET_RESOURCES_LOCKED]`).
4. Relevant diagnostic logs from your state root (such as the `HostCompatScan` JSON/text summary or `updateconfiguration-activitylog.xml`), excluding any personal or sensitive paths.
