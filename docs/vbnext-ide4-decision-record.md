# IDE-4 Decision Record (Stage 0 — t632u)

- **Task:** `t632u` — IDE-4 Stages 0 and 1 (Decision Record, O-4/O-5 Documentation, Stage 2 Manifest & Packaging Scope)
- **Date:** 2026-12-24 (America/Chicago, CST / UTC-6)
- **Baseline Commit:** `538dac8d4bdb6cc04ebdc12f7c8f266565608522` (`vbnext/main`; parent `816e2442f353ee491b174c0535a7ad58c1752fcf`) `[VERIFIED]`
- **Authorization:** Owner `t632u` accepting `t631u` IDE-4 assessment and ordered plan and authorizing Stages 0 and 1 together (recorded in this documentation-only commit under t633u; no production source changes, manifest edits, deployment, installer changes, VS update, signing purchase, release, or version change). `[OWNER-DECISION]`
- **Evidence Labels:** `[VERIFIED]`, `[HISTORICAL]`, `[INFERRED]`, `[UNVERIFIED]`, `[OWNER-REPORTED]`, `[OWNER-DECISION]`

---

## 1. Recorded Owner Decisions `[OWNER-DECISION]`

| Area | Decision | Implementation Consequence for IDE-4 |
|---|---|---|
| **Publisher Identity** | `Dark Matter Software` | Replace `Publisher="Microsoft"` in all five packaged VSIX manifests with `Dark Matter Software`. |
| **Product Name** | `VB.Next` | Use `VB.Next` as the product name across manifests, installer UX, shortcuts, and documentation. |
| **VSIX Display Names** | `VB.Next` followed by the respective component name | `VB.Next Compilers`, `VB.Next Dependencies`, `VB.Next Expression Evaluators`, `VB.Next Language Services`, `VB.Next ServiceHub Services`. |
| **Support URL** | `https://github.com/Dark-MatterSoftware/roslyn/issues` | Set as `<MoreInfo>` / support link in manifests and installer/user documentation; do not direct VB.Next issues to Microsoft. |
| **Licensing & Attribution** | Preserve applicable upstream MIT licensing, copyright, attribution, and third-party notices | Bundle upstream `LICENSE.txt`, `THIRD-PARTY-NOTICES.txt`, and `vbnext/packaging/NOTICE.md` (plus an independent VB.Next MIT/attribution license file replacing Microsoft's proprietary `EULA.rtf` in the packaged VSIXes). |
| **Signing Policy** | Unsigned preview distribution with explicit disclosure and SHA-256 integrity verification; design for future signing; **no certificate purchase authorized**; stable signing remains subject to formal review | Package SHA-256 provenance manifests (`bundle-manifest.json`) and explicit unsigned-preview disclosure (matching Preview 4). Structure build/packaging scripts with clean signing hook points (`SignTool` / `vsixsigntool`) that remain disabled until separately authorized. |
| **Distribution Channel** | GitHub Releases first; Visual Studio Marketplace deferred | Deliver a versioned, self-contained GitHub Releases installer ZIP bundle; do not target Visual Studio Marketplace in IDE-4 preview. |
| **Public Isolated Root Suffix** | `VbNext` | Install strictly into `%LOCALAPPDATA%\Microsoft\VisualStudio\18.0_<InstanceId>VbNext` (and matching `%APPDATA%` hive). Never modify the ordinary hive `18.0_<InstanceId>`. |
| **Hive Ownership & Collision Safety** | Installer must establish ownership of an existing hive before modifying it; unknown ownership or naming collisions must fail safely | Write and verify a VB.Next ownership marker + host pin inside the managed hive/state directory. If a `18.0_<InstanceId>VbNext` folder already exists without a valid VB.Next ownership marker, refuse to modify it and exit cleanly with actionable guidance. |
| **Historical `PKG-1` vs. IDE-4 Public Packaging** | Distinguish historical `PKG-1` (`FormsPreviewerPackage`) from IDE-4 public packaging; retain the historical `FormsPreviewerPackage` `PKG-1` qualification; resolve it through planned registration verification if evidence permits; **no separate investigation authorized** | Track two separate items: (1) **IDE-4 Public Packaging** (the primary IDE-4 installer/packaging deliverable), and (2) **Historical IDE-3C `PKG-1` (`FormsPreviewerPackage`)** (retained unverified; opportunistically checked only via planned Stage 5 registration verification if observed, with zero separate investigation). |
| **Recoverability & Fail-Closed Execution** | Installation, upgrade, and rollback must be recoverable operations; validate staged packages before modifying the isolated environment; interrupted or incomplete installations must fail closed at launch; preserve the ordinary hive and its cache | (a) Verify all staged bundle files against `bundle-manifest.json` SHA-256s before mutating any hive file; (b) capture automatic pre-upgrade rollback snapshot before swapping files; (c) mark pin/hive state `InProgress` / `Unverified` during mutation so any interrupted install/upgrade/rollback fails closed in `Launch-VbNextVS`; (d) unconditionally invalidate only the isolated `VbNext` hive's `ComponentModelCache` (`t587u`/`t605u`/`t616u`); (e) fingerprint the ordinary hive and its `ComponentModelCache` before and after and assert zero mutations. |
| **Compatibility Claims** | Limit public compatibility claims strictly to supported and verified host configurations | Public docs and installer metadata claim compatibility only with explicitly verified Visual Studio 18.x (`amd64`) versions/workloads; fail closed on unverified VS version drift with guided `RefreshForVsUpdate` verification. |

---

## 2. Carried IDE-4 Obligations & Preserved Boundaries `[VERIFIED]`

### 2.1 Carried IDE-4 Obligations (from `t631u`)
1. **IDE-4 Public Packaging** (distinguished from historical `PKG-1`): self-contained GitHub Releases installer bundle targeting isolated root suffix `VbNext`.
2. **Publisher Identity & Unsigned-Preview Provenance:** `Dark Matter Software` / `VB.Next` metadata, upstream MIT/third-party attribution, SHA-256 verification, future signing hooks.
3. **`F30-K1` (Mandatory Executable Ordinary-Developer Rollback):** self-contained `Restore-VbNextVS` in `%LOCALAPPDATA%\VbNext\bin\` supporting `Rollback`, `Uninstall` (`PriorAbsence`), and `RefreshForVsUpdate`, with zero repo/evidence dependency and unconditional isolated-hive `ComponentModelCache` invalidation.
4. **Visual Studio Update Compatibility:** fail-closed detection + guided `RefreshForVsUpdate` (`/updateConfiguration` + MEF cache clear + prebuilt `HostCompatScan`), verified across a real VS minor update when separately authorized.
5. **`F56-B1`:** static compatibility scan against freshly regenerated merged `devenv.exe.config` on the isolated hive.
6. **`F52-R1`:** explicit per-hive extension registration and independent loaded-provenance verification on a clean hive (not inferred from prior VSSDK runs).
7. **`O-4` / `O-5`:** D4/R-6 Option A partial-method oblivious-boundary documentation (recorded in `docs/vbnext-vb030-syntax.md` in this documentation-only commit (`t633u`)).
8. **Historical `PKG-1` (`FormsPreviewerPackage`):** preserved verbatim as unverified IDE-3C qualification; resolved only if planned Stage 5 registration verification provides direct evidence.

### 2.2 Preserved Non-Scope Boundaries
- **All IDE-3A..3E qualifications preserved without weakening**, including the **UNRESOLVED `net48` rude-edit dialog discrepancy** (deferred outside IDE-4 scope), `net48` uninterrupted multi-generation EE-6 qualification, ENC-5 synchronous `Using` upstream Roslyn assessment (`t625u`), `22:42:12` unexpected Hot Reload error without assigned root cause, HR-6 distinct PID observations (`14360` vs `21928`), EE-5 Windows PDB limitation, and all earlier IDE-3A..3D qualifications.
- **Preview 4 remains Current.**
- **Preview 5 remains Blocked** on separate non-IDE-4 blockers (**Finding 1**, **API-1**, **F57-P1**).
- **`t561u` remains paused.**
---

## 3. Stage 2 Closure, Permanent VSIX Versioning & Compatibility Verification (`t635u`) `[OWNER-DECISION / VERIFIED]`

- **Permanent VSIX Versioning Policy (`t635u`):** `Major.Minor.Patch.Revision` shared across all five packages (`0..65535` per part):
  - Preview `1..9000` -> `Major.Minor.Patch.N` (current `1.0.0-preview.4` -> `1.0.0.4`)
  - Release Candidate `1..999` -> `Major.Minor.Patch.(9000 + N)` (`9001..9999`)
  - Stable -> `Major.Minor.Patch.10000`
  - Revision `0` and revisions `> 10000` are permanently reserved and rejected.
  - Changed public release artifacts require an appropriate product version increment (no same-version repack or hotfix revision scheme; published release artifacts are immutable).
  - Unreleased development builds use `<ProductVersion>-dev.<shortSha>` (e.g., `1.0.0-preview.4-dev.91296de8`) with full commit provenance, source-tree status, and `inventoryDigest`, preserving accurate source-package provenance even when independent-build input VSIX container hashes prevent outer ZIP equality.
- **Disposable-Hive Compatibility Test (`18.0_63d3154bVbNextT635`, VS `18.13.12503.80`) `[VERIFIED]`:**
  - All 5 `1.0.0.4` extensions registered in `ExtensionManager\EnabledExtensions` under `Extensions\Dark Matter Software\VB.Next *\1.0.0.4`.
  - In-box Roslyn (`5.13.0.2658003`) effectively excluded: `ExcludedDirectories.lst` excluded all 3 `CommonExtensions\Microsoft\VBCSharp\*` directories; `devenv.exe.config` bound `54` codeBases to `Dark Matter Software\VB.Next *\1.0.0.4` and `0` to in-box Roslyn; MEF `Default.catalogs` composed `26` assemblies from `Dark Matter Software\VB.Next *\1.0.0.4` and `0` from in-box Roslyn.
  - Deployed `VB.Next Compilers\1.0.0.4\vbc.exe` compiled and executed VB.Next nullable reference type syntax under `/langversion:vbnext /nullable:enable`; `0` Roslyn/VB.Next package-load errors; MEF `Default.err` matched accepted `VbNextStable` parity (`46` optional ExternalAccess lines); `0` writes into VS Program Files; owned disposable hive safely removed afterward.
- **Stage 3 Installer Handoff Note:** Stage 3 (not yet authorized) must explicitly handle downgrade-by-version migration from legacy `Extensions\Microsoft\Roslyn *\42.42.42.4242424` to `Extensions\Dark Matter Software\VB.Next *\<version>`, register all 5 extensions in `ExtensionManager\EnabledExtensions`, and continue using `inventoryDigest` (never VSIX version alone) for upgrade/rollback identity.
### 3.1 Stage 2 Closure Qualifications & Mandatory Stage 3 Integration Carry-Over (t636u) [OWNER-DECISION / VERIFIED]

The following qualifications from t635u are explicitly recorded for Stage 2 closure and carried into Stage 3:

1. **Intermediate MEF Discovery Failure vs. Final Configuration ([VERIFIED]):** During t635u Pass 2 (before registering the five 1.0.0.4 extensions in ExtensionManager\EnabledExtensions), ComponentModelCache\Microsoft.VisualStudio.Default.err reached 3,407,188 B with Microsoft.CodeAnalysis.Workspaces FileNotFoundException failures because in-box Roslyn was excluded while per-user VB.Next extensions were not yet enabled. After explicit VSRegEdit.exe registration in Pass 3, Default.err dropped to 71,199 B (46 optional ExternalAccess lines, matching accepted VbNextStable parity).
2. **Failed IDE Project Build (BC2014) Carried as Mandatory Stage 3 Requirement ([VERIFIED]):** In t635u, headless devenv /RootSuffix VbNextT635 VbNextT635Smoke.vbproj /Build failed with "vbc : error BC2014: the value 'vbnext' is invalid for option 'langversion'" (devenv-build-out.txt) because RoslynHive was not set in the process environment and the hive-scoped MSBuild ImportBefore files were not yet written before the first headless build, causing MSBuild to select VS's in-box C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\Roslyn\vbc.exe (5.13.0-1.26580.3). This is NOT an accepted permanent limitation; Stage 3 must resolve MSBuild/compiler routing and verify an IDE project build using /langversion:vbnext.
3. **Configured Bindings vs. Runtime-Loaded Assembly Provenance ([VERIFIED]):** t635u verified configured assembly binding paths (54 devenv.exe.config codeBase entries and 26 MEF Default.catalogs assembly URLs under Dark Matter Software\VB.Next *\1.0.0.4, 0 in-box), which is distinct from runtime-loaded module provenance inside a live running process. Stage 3 acceptance requires verified runtime-loaded assembly provenance.
4. **Incomplete Command-Line Compiler Evidence ([VERIFIED]):** t635u did not persist a dedicated command transcript recording the exact deployed vbc.exe path and full arguments used to compile ProgramVbNext.exe. Stage 3 acceptance requires recorded command-line path, arguments, and output.
5. **Unresolved Historical PKG-1 (FormsPreviewerPackage) Qualification ([HISTORICAL / UNVERIFIED]):** The historical IDE-3C FormsPreviewerPackage (PKG-1) qualification remains unresolved and preserved verbatim.

---

## 4. Stage 3 Closure & Explicit Qualifications (`t638u`) `[OWNER-DECISION / VERIFIED]`

Owner `t638u` accepts IDE-4 Stage 3 (`t636u` / `t637u`) as closed with explicit qualifications and authorizes scoped Stage 3 publication followed by Stage 4 implementation.

### 4.1 Recorded Stage 3 Verification Results `[VERIFIED]`

- **CLI and IDE Compilation, Execution & Debugger Evaluation:** Successful command-line compilation, IDE project build under `/langversion:vbnext`, execution, and debugger evaluation (resolving the Stage 2 `BC2014` carry-over requirement).
- **Direct Extension Registration:** Direct registration evidence recorded for all five `1.0.0.4` extensions (`VB.Next Dependencies`, `VB.Next Compilers`, `VB.Next ServiceHub Services`, `VB.Next Language Services`, `VB.Next Expression Evaluators`) in `ExtensionManager\EnabledExtensions`.
- **Runtime Assembly Provenance:** Verified runtime-loaded assembly provenance in `devenv.exe` and `ServiceHub` processes.
- **Host-Validation Remediation & Safety Suite:** Host-validation bypasses removed; strict `vswhere` host identity, path, and verified-version enforcement validated with `14/14` automated installer safety tests passing.
- **Partial-Install Failure & Recovery:** Actual post-mutation partial-install failure and recovery verified with `install-state.json` recording `Failed` / `launchReady=false` and subsequent clean recovery.
- **Disposable-Environment Cleanup & Protected Baselines:** Complete cleanup of disposable hives, settings folders, and hive-scoped MSBuild `ImportBefore` files verified; protected environments (`VbNextStable`, ordinary hive, VS Program Files, existing `ImportBefore` files) preserved unchanged.

### 4.2 Accepted Qualifications `[OWNER-DECISION]`

- **`VBCSCompiler.exe` Runtime Provenance (`[OWNER-DECISION / UNVERIFIED]`):** Missing `VBCSCompiler.exe` runtime provenance is accepted as a Stage 3 qualification. Capture during planned Stage 5 lifecycle verification if observable; no dedicated session is authorized.
- **`FunctionResolver.dll` (`[UNVERIFIED]`):** Retained as unobserved.
- **Historical `BC2014` Compiler Identity (`[INFERRED]`):** The historical `t635u` `BC2014` compiler identity remains recorded as inferred.
- **Historical `PKG-1` (`FormsPreviewerPackage`) (`[HISTORICAL / UNVERIFIED]`):** Retained as unresolved.

### 4.3 Mandatory Carry-Over Requirements for Stage 4 `[OWNER-DECISION]`

- **`launchReady` Enforcement:** The Stage 4 launcher must enforce both `Verified` installation status and `launchReady = true` (failing closed on incomplete, failed, incompatible, or corrupted installations).
- **Removal of Public `-FailureInjectionStage` Parameter:** Remove `FailureInjectionStage` from the public `Install-VbNextVS.ps1` interface while retaining controlled failure testing through an isolated test mechanism.
---

## 5. Stage 4 Closure & Explicit Qualifications (`t639u`) `[OWNER-DECISION / VERIFIED]`

Owner `t639u` accepts IDE-4 Stage 4 (`t638u`) as closed with explicit qualifications and authorizes scoped Stage 4 publication followed by Stage 5 clean-hive lifecycle verification.

### 5.1 Verified Stage 3 Publication Identity `[VERIFIED]`

- **Stage 3 Publication Commit:** `3df7565c1830f6fb91269287b49c415b3a6299ed` (parent `5fc6f4e14d1f2a1be8ce7d8295bfbc4b4fa597c7`, committed `2026-12-24 09:42:18 -0600` CST, branch `vbnext/main`).
- **Committed Scope:** `M docs/vbnext-ide4-decision-record.md`, `A vbnext/installer/vs/Install-VbNextVS.ps1`, `A vbnext/installer/vs/Test-VbNextVsInstaller.ps1`.
- **HEAD Agreement Prior to Stage 4 Publication:** Local, tracking (`origin/vbnext/main`), and remote (`refs/heads/vbnext/main`) all verified at `3df7565c1830f6fb91269287b49c415b3a6299ed`.

### 5.2 Recorded Stage 4 Implementation Results `[VERIFIED]`

- **Scoped Stage 4 Deliverables:** Shared installer common module (`VbNext.Installer.Common.ps1`), updated installer (`Install-VbNextVS.ps1`), fail-closed public launcher (`Launch-VbNextVS.ps1`), previous-version rollback script (`Rollback-VbNextVS.ps1`), compatibility alias (`Restore-VbNextVS.ps1`), clean owned-resource uninstaller (`Uninstall-VbNextVS.ps1`), and expanded safety test suite (`Test-VbNextVsInstaller.ps1`).
- **Stage 3 Carry-Over Fulfillment:** `Launch-VbNextVS.ps1` enforces both `status = Verified` and `launchReady = true` across `install-state.json` and host pin; public `-FailureInjectionStage` parameter removed from `Install-VbNextVS.ps1`.
- **Safety Test Suite:** `40/40` automated installer/launcher/rollback/uninstall safety tests passing (exit code `0`).
- **Interrupted Rollback Recovery:** Interrupted rollback failure state (`RollbackFailed` / `launchReady = false`) and subsequent clean rollback recovery verified against an owned disposable hive.
- **Protected Environments & Cleanup:** Complete cleanup of `t638u` disposable environment verified; protected baselines (`VbNextStable`, host pin, ordinary hive, VS Program Files, 12 existing `ImportBefore` files) and four excluded untracked files preserved unchanged.

### 5.3 Accepted Stage 4 Qualifications `[OWNER-DECISION / VERIFIED]`

- **Same-Version Rollback Exercise Only (`[VERIFIED]`):** The `t638u` bounded disposable test exercised rollback of `1.0.0.4` over `1.0.0.4` (same package); distinct previous-version upgrade and rollback remain to be verified in Stage 5.
- **Launcher Exercised in `-DryRun` Mode Only (`[VERIFIED]`):** `Launch-VbNextVS.ps1` was exercised with `-DryRun` only during `t638u`; live GUI launch through the public launcher remains to be verified in Stage 5.
- **No Post-Rollback Direct Registration Export (`[UNVERIFIED]`):** Direct `vsregedit` registration export was not saved for the restored post-rollback state during `t638u`; required in Stage 5.
- **Recorded Compatibility Check in Launcher (`[VERIFIED]`):** `Launch-VbNextVS.ps1` checks the `HostCompatScan` summary recorded in `install-state.json` rather than executing a fresh scan; Stage 5 must verify that recorded compatibility results are bound to current host identity, version, and installed inventory.
- **Environment-Variable Fault Hook (`[VERIFIED]`):** Controlled failure injection uses `VBNEXT_INTERNAL_TEST_FAULT_CONFIG` pointing to a JSON file inside the target `StateRoot` with `testHarness = Test-VbNextVsInstaller`. Although removed from public parameters, a caller who sets this environment variable can still trigger it; Stage 5 must ensure deliberate failure injection is disabled or excluded from public distribution artifacts while remaining available to controlled test infrastructure.
- **Synthetic Fixtures for Negative Safety Cases (`[VERIFIED]`):** Negative launcher, rollback, and uninstall cases in the `40/40` safety suite run against synthetic owned fixtures rather than full real installs.
- **Preserved Historical Qualifications:** `VBCSCompiler.exe` runtime provenance (`[OWNER-DECISION / UNVERIFIED]`, capture opportunistically during Stage 5 if observable); `FunctionResolver.dll` (`[UNVERIFIED]`, retain as unobserved if not naturally loaded); historical `t635u` `BC2014` compiler identity (`[INFERRED]`); historical `PKG-1` `FormsPreviewerPackage` (`[HISTORICAL / UNVERIFIED]`).

### 5.4 F30-K1 Disposition `[OWNER-DECISION]`

- **F30-K1 (Executable and Tested Public Rollback):** Final acceptance is explicitly **preserved as pending Stage 5 clean-hive lifecycle verification** (distinct-version upgrade, rollback, post-rollback registration and compatibility verification, live launch, and clean uninstall).

---

## 6. Stage 5 Closure & Explicit Qualifications (`t641u`) `[OWNER-DECISION / VERIFIED]`

Owner `t641u` accepts the `t640u` IDE-4 Stage 5 functional results with explicit evidence qualifications, and authorizes evidence reconciliation, conditional scoped Stage 5 publication, and Stage 6 preparation.

### 6.1 Publication Identities `[VERIFIED]`

- **Stage 3 Publication Commit:** `3df7565c1830f6fb91269287b49c415b3a6299ed` (parent `5fc6f4e14d1f2a1be8ce7d8295bfbc4b4fa597c7`, committed `2026-12-24 09:42:18 -0600` CST).
- **Stage 4 Publication Commit:** `75e39264037342fbc14a506bd1acb9f03b80d862` (parent `3df7565c1830f6fb91269287b49c415b3a6299ed`, committed `2026-12-24 10:42:28 -0600` CST). Local, tracking, and remote `vbnext/main` were verified at this commit before Stage 5 publication.

### 6.2 Protected-Environment Digest Reconciliation `[VERIFIED]`

- The `t640u` `baseline-before.json` recorded `VbNextStable` digest `38EF2CB7D3C29684442EB6079C05CBC426775889F12ABB9D43E8C683444CA66F`, while `baseline-after.json` recorded `0B4EB9571E5B86D1C72E060A31C0EF783CB7BDDEA6B401E93DB4B1906F3B85CE`; `t639u` recorded `10AC2CDE898F00C2FF4643E1734B3AE1AB0A88F192308D7BEE8E5ABA20FCADA3`.
- Read-only recomputation against the current `VbNextStable` `Extensions\Microsoft` folder (1,221 files, 260,572,685 bytes, newest file `2026-12-23 19:39:52`) reproduces all three values from the same content: `Get-VbNextFolderDigest` (backslash separators, trailing LF) = `10AC2CDE...`; backslash separators without trailing LF = `38EF2CB7...`; `Get-VbNextDirectoryDigest` (forward-slash separators, no trailing LF) = `0B4EB957...`.
- The ordinary hive likewise reproduces `276C4C1D...` (`t639u`) and `2388A46A...` (both `t640u` baselines). The discrepancy is a hashing-methodology difference (path separator and trailing line feed), not an inventory-scope or content difference. No unauthorized modification of the protected environment is established.

### 6.3 Recorded Stage 5 Results `[VERIFIED as recorded / OWNER-DECISION]`

- `t639u`: distinct-version upgrade `1.0.0.4` -> `1.0.0.9000` and rollback to `1.0.0.4` with restored inventory digest, restored registrations, live public-launcher execution, `VBCSCompiler.exe` runtime provenance, and clean uninstall (accepted by `t640u`).
- Stage 5 bound recorded `hostCompatScan` results to live host identity, version, path, VSIX version, installed inventory digest, and merged config SHA-256; separated the controlled fault hook into test-only `VbNext.Installer.TestHooks.ps1`, excluded from public distribution.
- `t640u`: non-destructive target file-lock preflight (`[TARGET_RESOURCES_LOCKED]`) added to upgrade, rollback, and uninstall before any state mutation; safety suite `54/54`; bounded `VbNextT640` run passed locked-upgrade rejection, upgrade, rollback, and uninstall with zero retries.

### 6.4 Accepted Stage 5 Qualifications `[OWNER-DECISION]`

- **Missing post-rejection state and pin byte-comparison evidence:** the `t640u` report states `install-state.json` and `host-pin.json` were byte-identical after the rejected locked upgrade, but no post-rejection copy or hash was saved.
- **Missing standalone lock-release evidence:** `t640u` Step 4 (lock release) has no saved evidence file.
- **Controlled PowerShell lock:** the `t640u` lock holder was an owned `powershell.exe` process holding an exclusive `FileStream`, not a real MSBuild node.
- **Historical `t639u` upgrade failure and unauthorized continuation:** the first `t639u` upgrade failed because lingering MSBuild nodes locked `Microsoft.Build.Tasks.CodeAnalysis.dll`; stopping those nodes and retrying exceeded the authorized stopping boundary. The Stage 5 lifecycle is not represented as an uninterrupted pass.
- **Launch evidence split:** live public-launcher execution evidence is from `t639u`; `t640u` launcher checks were `-DryRun` only.
- **`t640u` report digest statement:** the `t640u` report described the `VbNextStable` digest as unchanged before versus after at `0B4EB957...`, which `baseline-before.json` does not show; reconciled in 6.2 as a methodology difference.
- **Preserved historical qualifications:** `FunctionResolver.dll` remains unobserved; historical `BC2014` identity remains inferred; historical `PKG-1` `FormsPreviewerPackage` remains unverified; approved permanent VSIX versioning and separate Preview 5 blockers remain unchanged.

### 6.5 F30-K1 Disposition `[OWNER-DECISION]`

- **F30-K1 (Executable and Tested Public Rollback):** closed as **accepted** with the Stage 5 qualifications recorded in 6.4, per owner `t641u`.

---

## 7. Stage 6 Closure, Verified Host Promotion & Explicit Qualifications (`t644u`) `[OWNER-DECISION / VERIFIED]`

Per owner authorization `t644u`, IDE-4 Stage 6 (Visual Studio update-resilience implementation, real servicing-update verification, and host-compatibility refresh) is accepted as **closed with explicit qualifications** based on `t642u` and `t643u`.

### 7.1 Stage 5 Publication Baseline `[VERIFIED]`

- **Stage 5 Publication Commit:** `f39cdcf7be0c555616ff68099b00267031bb1b50` on `vbnext/main` (parent `75e39264037`).

### 7.2 Recorded Stage 6 Verification Results (`t642u` / `t643u`) `[VERIFIED]`

- **Real Visual Studio servicing update:** Community Release instance `63d3154b` transitioned from `18.13.12503.80` (`18.13.0`) to `18.13.12514.329` (`18.13.2`) on 2026-12-24 at 3:51:40 PM CST (`isComplete=true`, `isLaunchable=true`, `isRebootRequired=false`).
- **Fail-closed launcher refusal before approval:** `Launch-VbNextVS.ps1` against disposable `VbNextT642` exited `1` with `[UNVERIFIED_HOST_VERSION]` prior to approval, launching zero `devenv.exe` processes and leaving `install-state.json` (`281DC0DC...`) and `host-pin.json` (`611D709F...`) byte-for-byte unchanged.
- **Scoped compatibility refresh & bound `HostCompatScan`:** With owner-authorized scoped approval record (`classification=ServicingUpdateCompatibilityTest`, SHA-256 `36DB449F...`), `Restore-VbNextVS.ps1 -Action RefreshForVsUpdate` exited `0` with `REFRESH_VERIFIED`, regenerating merged `devenv.exe.config` (`C89218EA...`, 54 `Dark Matter Software` `codeBase` hrefs), verifying all five extension registrations and three hive-scoped `ImportBefore` compiler-routing files, invalidating and rebuilding only `VbNextT642\ComponentModelCache`, running a fresh `HostCompatScan` with `blocking=0` bound to `63d3154b` / `18.13.12514.329` / `47CDB3D1...` / `C89218EA...`, and restoring `Verified` / `launchReady=true`.
- **Live post-update functionality:** Reusing the established smoke fixtures on `VbNextT642`, `vbc.exe` CLI compilation and execution passed (`VBNEXT_T642_CLI_SMOKE_OK`), public launcher started `devenv.exe` PID `12604`, IDE solution build (`LastBuildInfo=0`) and execution passed (`SMOKE_OK:VB.Next-t639u`), and basic debugger expression evaluation passed (`maybeMsg` = `"SMOKE_OK:VB.Next-t639u"`, `maybeMsg.Length` = `22`).
- **Runtime provenance:** `VBCSCompiler.exe` ran live at PID `13796` from `18.0_63d3154bVbNextT642\Extensions\Dark Matter Software\VB.Next Compilers\1.0.0.4\VBCSCompiler.exe` (SHA-256 `F2673865...`). Zero VB.Next, VisualBasic, or ExpressionEvaluator errors appeared in `Microsoft.VisualStudio.Default.err` or `refresh-updateconfiguration-activitylog.xml`.
- **Disposable cleanup & protected-environment preservation:** `Uninstall-VbNextVS.ps1` removed `VbNextT642` completely (`RemovedCount=7`, `UnrelatedImportsPreserved=12`). Protected `VbNextStable` (`10AC2CDE...`, 1,221 files, 260,572,685 B) and its host pin (`08C104DB...`) remained untouched.

### 7.3 Verified Host Promotion (`t644u`) `[OWNER-DECISION / VERIFIED]`

- **Promoted built-in verified host list:** `$script:VbNextSupportedVsVersions = @('18.13.12503.80', '18.13.12514.329')` in `vbnext/installer/vs/VbNext.Installer.Common.ps1`.
- **Retained:** `18.13.12503.80` (`18.13.0`) remains verified.
- **Not approved:** Visual Studio Insiders (`18.14.12504.191`, `18.14.12515.351`) and all other unlisted versions remain unverified and fail closed with `[UNVERIFIED_HOST_VERSION]`.
- **Explicit compatibility-testing mechanism preserved:** `-HostApprovalPath` / `host-approval.json` remains intact for locally authorized compatibility testing without mutating the built-in verified host list.
- **Automated verification:** `Test-VbNextVsInstaller.ps1` passed `80/80` tests (exit code `0`, log SHA-256 `49AF07F35130F45F94B5AFE0B7491FB896704B3112CEBE6B2C7F88DA428E67BB`), including focused tests confirming both `18.13.12503.80` and `18.13.12514.329` are accepted, Insiders `18.14.12515.351` and unlisted `18.13.12599.0` are rejected fail-closed, and explicit approval records remain functional.

### 7.4 Retained Stage 6 Qualifications `[OWNER-DECISION]`

- **Servicing update, not minor-version update:** `18.13.12503.80` -> `18.13.12514.329` (`18.13.0` -> `18.13.2`) is a servicing-update verification. Minor-version Visual Studio update compatibility remains an outstanding qualification.
- **Concurrent Insiders update:** Insiders instance `e34b10de` concurrently updated from `18.14.12504.191` to `18.14.12515.351` at 3:57:43 PM CST; all three Insiders custom hives (`RoslynDev`, `VbNextLS`, `VbNextP2`) remained untouched.
- **Expected Microsoft ordinary-hive metadata cache changes:** Ordinary Community hive `18.0_63d3154b\Extensions` refreshed only Microsoft's extension metadata caches (`extensions.configurationchanged`, `ExtensionMetadata2.0.mpack`, `ExtensionMetadataCache.mpack`), with zero VB.Next files present.
- **Managed assembly provenance scope:** Managed VB.Next assembly loading is supported by MEF cache evidence (`Microsoft.VisualStudio.Default.err`, 24 `Dark Matter Software` assemblies) and merged `devenv.exe.config` (`54` `codeBase` hrefs) rather than complete direct Win32 runtime module enumeration (Win32 `Process.Modules` does not enumerate IL-only managed assemblies).
- **`VbNextStable` refresh requirement:** `VbNextStable` was intentionally preserved without modification and requires an appropriate refresh before use on the updated `18.13.12514.329` host.
- **Preserved historical qualifications and separate Preview 5 blockers:** All earlier IDE-4 qualifications (Stages 2–5) and separate Preview 5 blockers remain unchanged.

---

## 8. Stage 7 Standalone Distribution, User Documentation & Reproducible Assembly (`t644u` / `t645u`) `[OWNER-DECISION / VERIFIED]`

On December 24, 2026 (`t645u`), the owner formally accepted IDE-4 Stage 7 as closed based on the `t644u` distribution and documentation validation and authorized Stage 7 publication prior to Stage 8 formal IDE-4 closure. `[OWNER-DECISION]`

### 8.1 Stage 6 Publication Baseline `[VERIFIED]`

- **Stage 6 Publication Commit:** `0b960650deab7b283191e87c12ed15a42ee55604` (parent `f39cdcf7be0c555616ff68099b00267031bb1b50`, 2026-12-24 16:42:37 CST).

### 8.2 Stage 7 Artifact Inventory, Integrity & Standalone Validation `[VERIFIED]`

- **Validated Standalone Distribution Structure (18 files):**
  - `payload/`: `VbNext-VS-1.0.0-preview.4-dev.91296de8-win-x64.zip` (`108,567,009` B, SHA-256 `27B67B2845915A040F1A010540E80827DBF631E66E0A5D245687D801A2EEDF05`, containing all 5 VSIX payloads at `1.0.0.4`, `tools/HostCompatScan/*`, `bundle-manifest.json`, `VERSION.txt`, and legal notices) plus its sibling `.sha256` sidecar.
  - `scripts/` (8 public scripts): `Install-VbNextVS.ps1`, `Launch-VbNextVS.ps1`, `Refresh-VbNextVS.ps1`, `Restore-VbNextVS.ps1`, `Rollback-VbNextVS.ps1`, `Uninstall-VbNextVS.ps1`, `VbNext.Installer.Common.ps1`, and `Test-VbNextVsPackage.ps1`. Test hooks (`VbNext.Installer.TestHooks.ps1`), test suites (`Test-VbNextVsInstaller.ps1`), `.pdb`, `.git`, credentials, and development-machine paths are explicitly excluded.
  - Root legal, disclosure, and integrity files: `README.md`, `LICENSE.txt` (upstream MIT), `NOTICE.md`, `THIRD-PARTY-NOTICES.txt`, `UNSIGNED-PREVIEW-NOTICE.txt`, and `SHA256SUMS.txt` (17 entries covering all other files).
  - `docs/`: `docs/vbnext-vs-installation-guide.md` and `docs/vbnext-vs-unsigned-preview-notice.md`.
- **`t644u` Standalone Validation Results:** `stage7-distribution-validation-t644u.json` reported `STAGE7_ALL_PASSED=True` — `18/18` required files, `0` forbidden files, `17/17` `SHA256SUMS.txt` hashes matched live `Get-FileHash`, `8/8` scripts parsed with `0` PowerShell AST errors, isolated `%TEMP%` copy outside the repo passed `Test-VbNextVsPackage.ps1` (exit `0`) and `Install-VbNextVS.ps1 -DryRunValidationOnly` (exit `0` on `18.13.12514.329`), `0` development-machine path or secret hits, and `12/12` required user-documentation topics verified.

### 8.3 Reproducible Standalone Distribution Assembly Procedure `[VERIFIED]`

- **Assembly Infrastructure:** `vbnext/packaging/Build-VbNextPublicDistribution.ps1` reproducibly assembles the complete 18-file standalone distribution from any verified VB.Next bundle ZIP and repository-tracked scripts, legal notices, and user documentation, generates `README.md` and `SHA256SUMS.txt`, and executes built-in post-assembly inventory, forbidden-artifact, cleanliness, AST, and SHA-256 verification.
- **Usage:**
  ```powershell
  powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\vbnext\packaging\Build-VbNextPublicDistribution.ps1 `
      -PayloadZipPath <path-to-verified-bundle.zip> `
      -OutputDir <target-output-directory> `
      -Force
  ```
- **`t645u` Reproducibility Verification:** Running `Build-VbNextPublicDistribution.ps1` against `VbNext-VS-1.0.0-preview.4-dev.91296de8-win-x64.zip` exited `0` (`DISTRIBUTION_ASSEMBLED_AND_VERIFIED`, `18` files, `17/17` `SHA256SUMS.txt` entries verified, `SHA256SUMS.txt` SHA-256 `A5C2BA770B22C3BCCEBF53549F1776FC8EED3A44032FBE4C8F75BBC1DA440B40`, `8/8` scripts parsed, `0` forbidden/cleanliness hits), and the assembled `scripts\Test-VbNextVsPackage.ps1` exited `0` against the assembled payload (`stage7-assembly-repro-check-t645u.log`, `3,540` B, SHA-256 `2BA9A6C837A2194566D40D05008134737421E7673CB268E7D72F14942E8A0E68`).

### 8.4 Preserved Policies & Development Payload Distinction `[OWNER-DECISION]`

- **Development Payload vs. Future Preview 5 Artifact:** The validated Stage 7 payload (`VbNext-VS-1.0.0-preview.4-dev.91296de8-win-x64.zip`, internal VSIX version `1.0.0.4`) is a **validated development payload** built on the Preview 4 baseline. It is **not** a published Preview 5 release artifact, does not advance the product version, and does not resolve separate Preview 5 blockers.
- **Verified Host Matrix Preserved:** Built-in verified hosts remain `18.13.12503.80` (18.13.0 Release) and `18.13.12514.329` (18.13.2 Release — servicing-update verified; minor-version update compatibility remains an outstanding qualification). Insiders and unlisted versions fail closed with `[UNVERIFIED_HOST_VERSION]`. Approval-record hashes (`-HostApprovalPath`) establish local consistency/tamper detection only, not authenticated publisher approval, and locally authorized compatibility testing does not confer official support status.
- **Unsigned-Preview Distribution Policy Preserved:** GitHub Releases first, Visual Studio Marketplace deferred, product-aligned semantic versioning, explicit unsigned-preview disclosure with SHA-256 integrity verification, and no claim of stable-release code-signing readiness.

---

## 9. Stage 8 Formal IDE-4 Closure (`t645u`) `[OWNER-DECISION / VERIFIED]`

- **Final IDE-4 Status:** **CLOSED WITH EXPLICIT QUALIFICATIONS** (December 24, 2026, `t645u`) `[OWNER-DECISION]`
- **Authorization:** Owner `t645u` accepting IDE-4 Stage 7 and authorizing Stage 8 formal IDE-4 closure based on reconciliation of all original approved IDE-4 requirements against existing Stage 0–7 evidence (no regression rerun, no additional lifecycle session, no repository-wide audit, no `VbNextStable` modification, no Preview 5 build/release, no tag, no version advancement).

### 9.1 Stage 0–7 Publication Commit Chain `[VERIFIED]`

| Stage | Scope | Commit SHA | Timestamp (CST) |
|---|---|---|---|
| Baseline | IDE-3E / IDE-3 formal closure (`t630u`) | `538dac8d4bdb6cc04ebdc12f7c8f266565608522` | 2026-12-24 06:15:31 -0600 |
| Stages 0–1 | Decision record & O-4/O-5 documentation (`t633u`) | `91296de8b6f670e12044c4a0cf33356e3afc44df` | 2026-12-24 06:55:24 -0600 |
| Stage 2 | Deterministic VS packaging & permanent VSIX versioning (`t635u`) | `5fc6f4e14d1f2a1be8ce7d8295bfbc4b4fa597c7` | 2026-12-24 08:11:43 -0600 |
| Stage 3 | VS installer, safety tests & Stage 3 closure (`t638u`) | `3df7565c1830f6fb91269287b49c415b3a6299ed` | 2026-12-24 09:42:18 -0600 |
| Stage 4 | Launcher, rollback, uninstall & safety suite (`t639u`) | `75e39264037342fbc14a506bd1acb9f03b80d862` | 2026-12-24 10:42:28 -0600 |
| Stage 5 | Host-compat binding, file-lock preflight & F30-K1 closure (`t641u`) | `f39cdcf7be0c555616ff68099b00267031bb1b50` | 2026-12-24 13:30:14 -0600 |
| Stage 6 | `RefreshForVsUpdate`, 18.13.2 servicing-update verification & host promotion (`t644u`) | `0b960650deab7b283191e87c12ed15a42ee55604` | 2026-12-24 16:42:37 -0600 |
| Stage 7 | Reproducible standalone distribution assembly & user documentation (`t645u`) | `9d1525e0af24253d1c6a9ed2d8689b7359555e7a` | 2026-12-24 17:29:23 -0600 |

### 9.2 Stage 8 Requirements Reconciliation Matrix `[VERIFIED]`

| # | Approved IDE-4 Requirement | Status | Supporting Evidence & Commits | Retained Qualifications |
|---|---|---|---|---|
| 1 | `PKG-1` public installation and packaging | **Satisfied with qualification** | Stage 2 (`5fc6f4e1`), Stage 3 (`3df7565c`), Stage 7 (`9d1525e0`); `Build-VbNextPublicDistribution.ps1` repro check exit `0` | Historical IDE-3C `PKG-1` (`FormsPreviewerPackage`) remains unverified/unresolved; Stage 2 build reproducibility qualification preserved |
| 2 | `F30-K1` accepted rollback obligation | **Satisfied with qualification** | Stage 4 (`75e39264`), Stage 5 (`f39cdcf7`); executable `Rollback-VbNextVS.ps1` / `Restore-VbNextVS.ps1 -Action Rollback` accepted in `t641u` | Stage 5 accepted qualifications preserved (controlled lock vs real MSBuild lock, `t640u` evidence boundaries) |
| 3 | `F56-B1` merged configuration verification | **Satisfied** | Stages 3–6 (`3df7565c`–`0b960650`); regenerated `devenv.exe.config` bound to `HostCompatScan` (`t643u`: `390,328` B, `54` Dark Matter Software `codeBase` hrefs, `0` blocking) | Historical Dec 10 `F56-B1` static-scan limitation preserved as historical record |
| 4 | `F52-R1` extension registration verification | **Satisfied** | Stages 3, 5, 6 (`3df7565c`, `f39cdcf7`, `0b960650`); all 5 extension IDs verified via `VsRegEdit` readback | Historical `F52-R1` offline-registration qualification preserved as historical record |
| 5 | `O-4/O-5` documentation reconciliation | **Satisfied** | Stage 1 (`91296de8`, `docs/vbnext-vb030-syntax.md`) and Stage 7 user documentation (`9d1525e0`) | Both O-5 limitations remain explicitly documented |
| 6 | Publisher identity and licensing | **Satisfied** | Stage 0 (`91296de8`), Stage 2 (`5fc6f4e1`), Stage 7 (`9d1525e0`): `Dark Matter Software`, `VB.Next`, 5 component VSIX names, GitHub Issues support URL, MIT `LICENSE.txt`, `NOTICE.md`, `THIRD-PARTY-NOTICES.txt` | None |
| 7 | Unsigned-preview distribution policy | **Satisfied with qualification** | Stage 0 (`91296de8`), Stage 7 (`9d1525e0`): GitHub Releases primary channel, deferred Marketplace, product-aligned versioning, `UNSIGNED-PREVIEW-NOTICE.txt`, `SHA256SUMS.txt` | Unsigned preview only; **no stable-release code-signing readiness claimed**; no certificate purchased |
| 8 | Installation, upgrade, rollback, uninstall, and interrupted-operation recovery | **Satisfied with qualification** | Stages 3–6 (`3df7565c`–`0b960650`); `Test-VbNextVsInstaller.ps1` `80/80` PASS (`t644u`); live & disposable-hive evidence (`t639u`, `t640u`, `t643u`); user guide Sections 3–10 | Stage 5 accepted qualifications preserved |
| 9 | Visual Studio servicing-update detection and compatibility refresh | **Satisfied with qualification** | Stage 6 (`0b960650`, `t642u`/`t643u`): fail-closed `[UNVERIFIED_HOST_VERSION]` pre-approval refusal, `RefreshForVsUpdate`, fresh bound `HostCompatScan` (`blocking=0`), live launcher/CLI/IDE/debugger/`VBCSCompiler.exe` verification on `18.13.12503.80` -> `18.13.12514.329` | **Servicing update only**; minor-version update compatibility remains outstanding; managed assembly provenance supported by MEF/config rather than complete direct runtime enumeration |
| 10 | Verified host matrix | **Satisfied with qualification** | Stage 6 (`0b960650`): `18.13.12503.80` & `18.13.12514.329` built-in verified; Insiders & unlisted fail closed; `-HostApprovalPath` local testing preserved | Approval-record hashes establish local consistency only, not authenticated publisher approval; local compatibility testing does not confer official support |
| 11 | Standalone distribution and user documentation | **Satisfied with qualification** | Stage 7 (`9d1525e0`, `t644u`/`t645u`): 18-file standalone distribution (`STAGE7_ALL_PASSED=True`), reproducible `Build-VbNextPublicDistribution.ps1`, 12-topic installation guide, unsigned-preview notice | Validated payload (`VbNext-VS-1.0.0-preview.4-dev.91296de8-win-x64.zip`) is a development payload, **not** a future Preview 5 release artifact |

### 9.3 Retained Qualifications & Explicit Non-Claims `[OWNER-DECISION]`

IDE-4 closure explicitly preserves all historical and Stage 0–7 qualifications without weakening:
- **No minor-version update compatibility claim:** Only the `18.13.0` -> `18.13.2` servicing update was verified; minor-version Visual Studio update compatibility remains an outstanding qualification.
- **No complete direct managed runtime assembly enumeration claim:** Managed VB.Next assembly provenance is supported by MEF cache evidence (`Microsoft.VisualStudio.Default.err`, 24 assemblies) and merged `devenv.exe.config` (`54` `codeBase` hrefs) rather than complete direct Win32 runtime module enumeration.
- **No resolution of historical `PKG-1` `FormsPreviewerPackage` issue:** Remains unverified/unresolved; `FunctionResolver.dll` remains unobserved; historical `BC2014` identity remains inferred.
- **No stable-release code-signing readiness claim:** Distribution remains unsigned preview with SHA-256 verification; EV/trusted signing certificate purchase and stable-release signing review remain deferred.
- **Host & protected-environment state:** `VbNextStable` remains preserved untouched (`10AC2CDE...`, `1,221` files, `260,572,685` B; pin `08C104DB...`) and **requires an appropriate refresh before use on the updated Visual Studio host (`18.13.12514.329`)**. Concurrent Insiders update (`18.14.12504.191` -> `18.14.12515.351`, custom hives untouched) and expected Microsoft ordinary-hive metadata cache changes remain recorded.
- **Stage 2–5 qualifications preserved:** Stage 2 build reproducibility qualification; Stage 5 `t640u` evidence boundaries (controlled lock vs real MSBuild lock, post-rejection byte comparison, standalone lock-release evidence, launch evidence split) and historical `t639u` upgrade failure record; validated Stage 7 development payload distinguished from any future Preview 5 release artifact.
- **Existing Preview 5 and desktop release-readiness blockers preserved unchanged:** `Finding 1` (open, requires disposition before Preview 5), `API-1` (outstanding Preview 5 blocker), `F57-P1` (unsatisfied), `t561u` (paused), Roadmap item 13 (Desktop and server production readiness), and deferred IDE-3 items (including unresolved `net48` rude-edit dialog discrepancy and `FC-18.14` Insiders forward-compatibility) remain outside IDE-4 closure and unchanged in scope and status.


## 10. API-1 Formal Closure and Publication (`t647u`) `[OWNER-DECISION / VERIFIED]`

On December 24, 2026 (`t647u`), Donny accepted the bounded `API-1` remediation under `t646u` and authorized formal `API-1` closure and publication. This section records that later closure. Section 9 and every earlier IDE-4 record remain unchanged, including the historical statement that `API-1` was an outstanding Preview 5 blocker at IDE-4 closure.

- **Status:** `API-1` is formally **CLOSED** and removed from the outstanding Preview 5 blocker list.
- **Published tested files:** `src/Compilers/VisualBasic/Portable/Syntax/TypeStatementSyntax.vb` (`7,676` B, SHA-256 `707E0109C54108505AA98BCEC2DE616F1E3EC96ACD254711A2E1FEF0815D6D0A`); `src/Compilers/VisualBasic/Portable/Syntax/SyntaxNodes.BackCompat.vb` (`1,678` B, SHA-256 `E235FBB7D32FC6D5DD3B5DF27AB692D4D280CD9FAC6D4173321DD82A17F248B2`); `src/Compilers/VisualBasic/Portable/Analysis/NullableFlowAnalysis.vb` (`308,426` B, SHA-256 `EB61942766CAB87B469E603E113FEF8A146B8E56FC1B65156D552D0C597020E1`); `src/Compilers/VisualBasic/Portable/PublicAPI.Unshipped.txt` (`121,713` B, SHA-256 `C769D40A1B8278BB5638D8BCAB5F513261E942C9D0D7BD8DF5623CAC5AB77DD2`); `src/Compilers/VisualBasic/Test/Syntax/Syntax/Api1BackCompatTests.vb` (`16,475` B, SHA-256 `D7A617F8BDF2BC6F600F429C2C202981C8734D9299A4BA446EE757BDDD098A2E`).
- **Restoration of shipped signatures:** all eight shipped `Update(...)` signatures were restored through compatible forwarding overloads in `TypeStatementSyntax.vb` and `SyntaxNodes.BackCompat.vb`.
- **Public API reconciliation:** `433` intentional public API declarations were reconciled in `PublicAPI.Unshipped.txt`, and two obsolete unshipped `SyntaxFactory.TypeCaseClause` declarations were removed.
- **RS0030 correction:** five `RS0030` violations in `NullableFlowAnalysis.vb` were corrected by passing `CultureInfo.InvariantCulture`.
- **Analyzer results:** zero remaining `RS0016`, `RS0017`, or `RS0030` diagnostics on both `net10.0` and `netstandard2.0`; zero newly introduced normalized diagnostics.
- **Focused tests:** `Api1BackCompatTests` `11/11` passed; syntax tests `157` passed, `0` failed, `2` pre-existing skipped; nullable tests `21/21` passed.
- **Preservation:** `PublicAPI.Shipped.txt`, generated files, and unrelated diagnostic dispositions (`IDE0055`, `CA1802`, `IDE0051`, `BC42305`, `IDE0036`, `IDE0044`, `VSTHRD200`, `NU1901`-`NU1904`) are preserved.
- **Evidence:** `D:\Development\VBNext\Evidence\API1\api1-remediation-t646u\api1-remediation-consolidated-report-t646u.md` (`13,524` B, SHA-256 `120E57DAC35C2E87B1E2C4B2766FB3A3914C7A8ED9D79C8E9A73CD471BADFBFE`).
- **Remaining Preview 5 blockers:** `Finding 1` (open, requires disposition before Preview 5), `F57-P1` (unsatisfied), `t561u` (remains paused), Roadmap item 13, and deferred IDE-3 items. Preview 4 remains current. Preview 5 remains blocked. Finding 1 is not closed by this record.


## 11. Finding 1 Formal Disposition and Publication (`t648u`) `[OWNER-DECISION]`

On December 24, 2026 (`t648u`), Donny accepted the `t647u` API-1 closure and publication and authorized Finding 1 formal disposition and publication. This section records that later disposition. Section 10 and every earlier IDE-4 record remain unchanged, including the historical statement that Finding 1 was an open Preview 5 blocker after API-1 closure.

- **Status:** Finding 1 is closed as an **ACCEPTED COMPATIBILITY QUALIFICATION** of the proprietary legacy Visual Basic project system. It is not closed as a fixed defect. Finding 1 is removed from the active Preview 5 blocker list. Its historical evidence and this qualification are preserved.
1. Traditional non-SDK Visual Basic projects storing `LangVersion=vbnext` continue to receive the Microsoft project-system warning: `Load of property 'LangVersion' failed. The specified language version is invalid.`
2. The warning originates from proprietary `msvbprj.dll` / `msvbprjui.dll` validation, not the Roslyn compiler.
3. The stored project-file value remains `vbnext`.
4. Existing evidence demonstrates successful VB.Next compilation.
5. The traditional evaluated-option overlay (`470dedf458e363fce45d4f9056ea8ed26e0e2f46`) aligns Roslyn workspace options with the evaluated project-file language version.
6. The overlay does not suppress, hide, or remove the Microsoft warning.
7. Legacy DTE `LangVersion` read limitations remain documented.
8. SDK-style CPS projects do not encounter this proprietary legacy validator.
9. No supported Roslyn-side remediation for the warning itself has been identified.
- **Preserved prohibitions:** No modification of proprietary Microsoft binaries, no warning suppression as a substitute for remediation, and no forced SDK-style migration.
- **Remaining Preview 5 blockers:** `F57-P1` (unsatisfied), `t561u` (remains paused), Roadmap item 13, and deferred IDE-3 items. Preview 4 remains current. Preview 5 remains blocked. `F57-P1` is not closed, and `t561u` is not resumed, by this record.

## 12. F57-P1 Formal Disposition and t561u Formal Supersession (`t649u`) `[OWNER-DECISION]`

On December 24, 2026 (`t649u`), Donny accepted the `t648u` Finding 1 closure and publication and authorized formal `F57-P1` disposition and `t561u` supersession. This section records those later dispositions. Section 11 and every earlier IDE-4 record remain unchanged, including the historical statements that `F57-P1` was unsatisfied and that `t561u` remained paused.

- **F57-P1 status:** Closed administratively as an **ACCEPTED UNRESOLVED HISTORICAL QUALIFICATION** and removed from the active Preview 5 blocker list. The original unsatisfied technical result is preserved permanently.
  1. The original `F57-P1` acceptance requirement remains `UNSATISFIED`.
  2. Required historical evidence is permanently unavailable according to the established evidence records.
  3. Byte-exact historical reconstruction cannot be established.
  4. The original acceptance rule and date window (`12/14/2026` through `12/19/2026`) remain unchanged.
  5. No replacement baseline is adopted.
  6. Missing historical bytes are not classified as reconstructed, verified, or harmless.
  7. Subsequent successful preservation evidence does not retroactively satisfy `F57-P1`.
- **t561u status:** The paused `t561u` execution state is closed as **SUPERSEDED BY SUBSEQUENT ACCEPTED WORK**. Referenced existing accepted dispositions: all 28 assembly comparisons (`t560u` + `t561u-r3`); M1-a synthetic verification (rescored PASS at R4, short-lived-process sampling limitation preserved); WF8-B4; F59-M1; WF8-B5 and the 1,085 passing CodeModel (`1,043/1,043`) and contained-language (`42/42`) tests; and the WF8-B6 qualified owner exception (`t565u`).
- **t561u preserved limitations:** The original R4 bounded stop, historical execution limitations, and unverified loaded compiler provenance are preserved. The original `t561u` execution is not classified as a successful completed run, and its consumed verification work is not resumed or repeated.
- **Release readiness:** Closure of the historical Preview 5 blockers (`API-1`, Finding 1, and `F57-P1`) and supersession of `t561u` do not establish Preview 5 release readiness. Preview 4 remains current. Preview 5 is not released and is not authorized. Roadmap item 13 (Desktop and server production readiness), deferred IDE-3 items (including the unresolved `net48` rude-edit dialog discrepancy and `FC-18.14` Insiders forward-compatibility), all retained qualifications, and existing security advisory dispositions remain in force. `VbNextStable` remains preserved untouched and requires an appropriate refresh before use on the updated Visual Studio host (`18.13.12514.329`).
