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
