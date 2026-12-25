# Vb.Next agent handoff

A starting point for a new agent conversation. It summarizes and points to the documents that hold the detail; read those before changing anything. Written on November 3, 2026, when development paused. This independent fork is not affiliated with, endorsed by, or supported by Microsoft.

## Current status — F57-P1 accepted as unresolved historical qualification; t561u superseded (December 24, 2026)

This section supersedes the earlier December 24, 2026 `t648u` Finding 1 disposition section below for what is current; that section and every earlier record are unchanged. **F57-P1: CLOSED ADMINISTRATIVELY AS ACCEPTED UNRESOLVED HISTORICAL QUALIFICATION; original acceptance requirement remains UNSATISFIED. t561u: SUPERSEDED BY SUBSEQUENT ACCEPTED WORK; the original execution is not a successful completed run. Finding 1: CLOSED AS ACCEPTED COMPATIBILITY QUALIFICATION. API-1: CLOSED. IDE-4: CLOSED WITH EXPLICIT QUALIFICATIONS. Preview 4: Current. Preview 5: Not released and not authorized.**

On December 24, 2026 (`t649u`), Donny accepted the `t648u` Finding 1 closure and publication and authorized formal `F57-P1` disposition and `t561u` supersession. `[OWNER-DECISION]`

**F57-P1 — owner disposition.** `F57-P1` is closed administratively as an **ACCEPTED UNRESOLVED HISTORICAL QUALIFICATION** and is removed from the active Preview 5 blocker list. The original unsatisfied technical result is preserved permanently. Recorded explicitly:

1. The original `F57-P1` acceptance requirement remains `UNSATISFIED`.
2. Required historical evidence is permanently unavailable according to the established evidence records.
3. Byte-exact historical reconstruction cannot be established.
4. The original acceptance rule and date window (`12/14/2026` through `12/19/2026`) remain unchanged.
5. No replacement baseline is adopted.
6. Missing historical bytes are not classified as reconstructed, verified, or harmless.
7. Subsequent successful preservation evidence does not retroactively satisfy `F57-P1`.

**t561u — formal supersession.** The paused `t561u` execution state is closed as **SUPERSEDED BY SUBSEQUENT ACCEPTED WORK**. This supersession references the existing accepted dispositions for: all 28 assembly comparisons (`t560u` + `t561u-r3`); M1-a synthetic verification (rescored PASS at R4, with the short-lived-process sampling limitation preserved); WF8-B4; F59-M1; WF8-B5 and the 1,085 passing CodeModel (`1,043/1,043`) and contained-language (`42/42`) tests; and the WF8-B6 qualified owner exception (`t565u`). The original R4 bounded stop, historical execution limitations, and unverified loaded compiler provenance are preserved. The original `t561u` execution is not classified as a successful completed run, and its consumed verification work is not resumed or repeated.

**Historical blocker closure is not Preview 5 release readiness.** The three historical Preview 5 blockers (`API-1`, Finding 1, and `F57-P1`) are closed or administratively disposed, and the paused `t561u` state is superseded. This does not establish Preview 5 release readiness. Preview 4 remains current. Preview 5 is not released and is not authorized. Remaining release-readiness obligations: Roadmap item 13 (Desktop and server production readiness), deferred IDE-3 items (including the unresolved `net48` rude-edit dialog discrepancy and `FC-18.14` Insiders forward-compatibility), all existing qualifications (including the retained IDE-4 qualifications and the Finding 1 accepted compatibility qualification), and existing security advisory dispositions. `VbNextStable` remains preserved untouched and requires an appropriate refresh before use on the updated Visual Studio host (`18.13.12514.329`).

## Current status — Finding 1 closed as accepted compatibility qualification (December 24, 2026)

This section supersedes the earlier December 24, 2026 `t647u` API-1 closure section below for what is current; that section and every earlier record are unchanged. **Finding 1: CLOSED AS ACCEPTED COMPATIBILITY QUALIFICATION, not as a fixed defect. API-1: CLOSED. IDE-4: CLOSED WITH EXPLICIT QUALIFICATIONS. F57-P1: unsatisfied. Preview 4: Current. Preview 5: Blocked. t561u: Remains paused.**

On December 24, 2026 (`t648u`), Donny accepted the `t647u` API-1 closure and publication and authorized Finding 1 formal disposition and publication, followed by a bounded `F57-P1` and `t561u` disposition review. Finding 1 is closed as an **ACCEPTED COMPATIBILITY QUALIFICATION** of the proprietary legacy Visual Basic project system. It is not closed as a fixed defect. `[OWNER-DECISION]`

Recorded qualification:

1. Traditional non-SDK Visual Basic projects storing `LangVersion=vbnext` continue to receive the Microsoft project-system warning: `Load of property 'LangVersion' failed. The specified language version is invalid.`
2. The warning originates from proprietary `msvbprj.dll` / `msvbprjui.dll` validation, not the Roslyn compiler.
3. The stored project-file value remains `vbnext`.
4. Existing evidence demonstrates successful VB.Next compilation.
5. The traditional evaluated-option overlay (`470dedf458e363fce45d4f9056ea8ed26e0e2f46`) aligns Roslyn workspace options with the evaluated project-file language version.
6. The overlay does not suppress, hide, or remove the Microsoft warning.
7. Legacy DTE `LangVersion` read limitations remain documented.
8. SDK-style CPS projects do not encounter this proprietary legacy validator.
9. No supported Roslyn-side remediation for the warning itself has been identified.

Preserved prohibitions: no modification of proprietary Microsoft binaries; no suppression of the warning as a substitute for remediation; no forced migration of projects to SDK-style formats. No Finding 1 remediation was implemented. The historical Finding 1 evidence and this qualification are preserved.

Finding 1 is removed from the active Preview 5 blocker list. Outstanding Preview 5 and desktop release-readiness obligations after this disposition: `F57-P1` (unsatisfied), `t561u` (remains paused), Roadmap item 13 (Desktop and server production readiness), and deferred IDE-3 items (including unresolved `net48` rude-edit dialog discrepancy and `FC-18.14` Insiders forward-compatibility). Preview 4 remains current. Preview 5 remains blocked. The bounded `F57-P1` and `t561u` review under `t648u` does not close `F57-P1` and does not resume `t561u`. `VbNextStable` remains preserved untouched and requires an appropriate refresh before use on the updated Visual Studio host (`18.13.12514.329`).

## Current status — API-1 formally closed and published (December 24, 2026)

This section supersedes the earlier December 24, 2026 `t645u` IDE-4 closure section below for what is current; that section and every earlier record are unchanged. **API-1: CLOSED. IDE-4: CLOSED WITH EXPLICIT QUALIFICATIONS. Finding 1: OPEN, requires disposition before Preview 5. Preview 4: Current. Preview 5: Blocked. t561u: Remains paused.**

On December 24, 2026 (`t647u`), Donny accepted the bounded `API-1` remediation under `t646u` and authorized formal `API-1` closure, publication of the five scoped remediation and test files, and a bounded Finding 1 disposition review. `API-1` is formally **CLOSED**. The five tested files are published unchanged from the accepted `t646u` working-tree contents: `src/Compilers/VisualBasic/Portable/Syntax/TypeStatementSyntax.vb` (`7,676` B, SHA-256 `707E0109C54108505AA98BCEC2DE616F1E3EC96ACD254711A2E1FEF0815D6D0A`), `src/Compilers/VisualBasic/Portable/Syntax/SyntaxNodes.BackCompat.vb` (`1,678` B, SHA-256 `E235FBB7D32FC6D5DD3B5DF27AB692D4D280CD9FAC6D4173321DD82A17F248B2`), `src/Compilers/VisualBasic/Portable/Analysis/NullableFlowAnalysis.vb` (`308,426` B, SHA-256 `EB61942766CAB87B469E603E113FEF8A146B8E56FC1B65156D552D0C597020E1`), `src/Compilers/VisualBasic/Portable/PublicAPI.Unshipped.txt` (`121,713` B, SHA-256 `C769D40A1B8278BB5638D8BCAB5F513261E942C9D0D7BD8DF5623CAC5AB77DD2`), and `src/Compilers/VisualBasic/Test/Syntax/Syntax/Api1BackCompatTests.vb` (`16,475` B, SHA-256 `D7A617F8BDF2BC6F600F429C2C202981C8734D9299A4BA446EE757BDDD098A2E`). `[OWNER-DECISION / VERIFIED]`

Recorded `t646u` remediation facts (`VERIFIED` in `D:\Development\VBNext\Evidence\API1\api1-remediation-t646u\api1-remediation-consolidated-report-t646u.md`, `13,524` B, SHA-256 `120E57DAC35C2E87B1E2C4B2766FB3A3914C7A8ED9D79C8E9A73CD471BADFBFE`): all eight shipped `Update(...)` signatures were restored through compatible forwarding overloads (`ModuleStatementSyntax`, `StructureStatementSyntax`, `ClassStatementSyntax`, and `InterfaceStatementSyntax` in `TypeStatementSyntax.vb`; `InheritsStatementSyntax`, `UsingStatementSyntax`, `WithStatementSyntax`, and `ForEachStatementSyntax` in `SyntaxNodes.BackCompat.vb`); `PublicAPI.Unshipped.txt` reconciled `433` intentional public API declarations and removed two obsolete unshipped `SyntaxFactory.TypeCaseClause` declarations; five `RS0030` violations in `NullableFlowAnalysis.vb` were corrected by passing `CultureInfo.InvariantCulture`; post-remediation analyzer builds reported zero remaining `RS0016`, `RS0017`, or `RS0030` diagnostics on both `net10.0` and `netstandard2.0`, and zero newly introduced normalized diagnostics; focused compatibility tests `Api1BackCompatTests` passed `11/11`; syntax tests (`Api1BackCompatTests | SyntaxFactoryTests | SyntaxFactsTest`) passed `157`, failed `0`, with `2` pre-existing skipped tests; nullable tests (`NullableAnnotationTests | NullableConcurrentAnalysisTests`) passed `21/21`. `PublicAPI.Shipped.txt`, generated files, and unrelated diagnostic dispositions (`IDE0055`, `CA1802`, `IDE0051`, `BC42305`, `IDE0036`, `IDE0044`, `VSTHRD200`, and `NU1901`–`NU1904`) are preserved. The tested `TypeStatementSyntax.vb` working-tree bytes do not include the UTF-8 BOM present in the pre-remediation `HEAD` blob; publication keeps those tested bytes and does not restore the BOM.

Outstanding Preview 5 and desktop release-readiness obligations after `API-1` closure (scope and status otherwise unchanged): `Finding 1` (open, requires disposition before Preview 5), `F57-P1` (unsatisfied), `t561u` (remains paused), Roadmap item 13 (Desktop and server production readiness), and deferred IDE-3 items (including unresolved `net48` rude-edit dialog discrepancy and `FC-18.14` Insiders forward-compatibility). `API-1` is removed from this outstanding Preview 5 blocker list. Preview 4 remains current. Preview 5 remains blocked. The bounded Finding 1 disposition review under `t647u` does not implement a Finding 1 remediation and does not close Finding 1. All IDE-4 retained qualifications remain preserved, including that `VbNextStable` remains preserved untouched and requires an appropriate refresh before use on the updated Visual Studio host (`18.13.12514.329`).

## Current status — IDE-4 formally closed with explicit qualifications (December 24, 2026)

This section supersedes the earlier December 24, 2026 `t630u` IDE-3E/IDE-3 closure section below for what is current; that section and every earlier record are unchanged. **IDE-4: CLOSED WITH EXPLICIT QUALIFICATIONS. IDE-3: CLOSED WITH QUALIFICATIONS. Preview 4: Current. Preview 5: Blocked. t561u: Remains paused.**

On December 24, 2026 (`t645u`), Donny accepted IDE-4 Stage 7 as closed based on the `t644u` distribution and documentation validation and authorized Stage 7 publication (`9d1525e0af24253d1c6a9ed2d8689b7359555e7a`) and Stage 8 formal IDE-4 closure. All 11 approved IDE-4 requirements (`PKG-1` public installation/packaging, `F30-K1` rollback, `F56-B1` merged configuration verification, `F52-R1` extension registration verification, `O-4/O-5` documentation reconciliation, publisher identity/licensing, unsigned-preview distribution policy, full install/upgrade/rollback/uninstall/recovery lifecycle, Visual Studio servicing-update detection and `RefreshForVsUpdate`, verified host matrix, and standalone distribution + user documentation) are reconciled as satisfied or covered by explicitly accepted qualifications across the Stage 0–7 publication chain (`91296de8` -> `5fc6f4e1` -> `3df7565c` -> `75e39264` -> `f39cdcf7` -> `0b960650` -> `9d1525e0`). Full closure matrix and details are in [vbnext-ide4-decision-record.md](vbnext-ide4-decision-record.md). `[OWNER-DECISION / VERIFIED]`

Retained IDE-4 qualifications and explicit non-claims (preserved without weakening): (1) Visual Studio `18.13.12514.329` (`18.13.2`) is a servicing-update verification only; minor-version Visual Studio update compatibility remains an outstanding qualification; (2) built-in verified hosts are `18.13.12503.80` and `18.13.12514.329` only (Insiders `18.14.*` and all unlisted versions fail closed with `[UNVERIFIED_HOST_VERSION]`; `-HostApprovalPath` hashes establish local consistency only, not authenticated publisher approval); (3) managed assembly provenance is supported by MEF cache evidence (`Microsoft.VisualStudio.Default.err`, 24 assemblies) and merged `devenv.exe.config` (`54` `codeBase` hrefs) rather than complete direct Win32 runtime module enumeration; (4) historical IDE-3C `PKG-1` (`FormsPreviewerPackage`) remains unverified/unresolved, `FunctionResolver.dll` remains unobserved, and historical `BC2014` identity remains inferred; (5) distribution remains unsigned preview (GitHub Releases first, Marketplace deferred) with no claim of stable-release code-signing readiness; (6) the validated Stage 7 payload (`VbNext-VS-1.0.0-preview.4-dev.91296de8-win-x64.zip`) is a development payload, not a Preview 5 release artifact; (7) `VbNextStable` remains preserved untouched and **requires an appropriate refresh before use on the updated Visual Studio host (`18.13.12514.329`)**; (8) concurrent Insiders update (`18.14.12504.191` -> `18.14.12515.351`, custom hives untouched), expected Microsoft ordinary-hive metadata cache changes, and all Stage 2–5 and IDE-3 qualifications remain preserved unchanged.

Existing outstanding Preview 5 and desktop release-readiness obligations (preserved unchanged in scope and status; no new audit phase or remediation started): `Finding 1` (open, requires disposition before Preview 5), `API-1` (outstanding Preview 5 blocker), `F57-P1` (unsatisfied), `t561u` (remains paused), Roadmap item 13 (Desktop and server production readiness), and deferred IDE-3 items (including unresolved `net48` rude-edit dialog discrepancy and `FC-18.14` Insiders forward-compatibility). Next roadmap track: resolve existing Preview 5 blockers (`Finding 1`, `API-1`, `F57-P1`) and proceed to Roadmap item 13 (Desktop and server production readiness) under separate owner authorization.

## Current status — IDE-3E and IDE-3 closed with qualifications; IDE-4 next, not started (December 24, 2026)

This section supersedes the earlier December 23, 2026 t622u IDE-3D closure section below for what is current; that section and every earlier record are unchanged. **IDE-3E: CLOSED WITH QUALIFICATIONS. IDE-3: CLOSED WITH QUALIFICATIONS. IDE-4: NEXT — NOT STARTED. Preview 4: Current. Preview 5: Blocked. t561u: Remains paused.**

On December 24, 2026 (t630u), Donny formally accepted IDE-3E closure with the recorded qualifications ("I ACCEPT IDE-3E CLOSURE WITH THE RECORDED QUALIFICATIONS.") and authorized one documentation-only closure commit and fast-forward push to `vbnext/main`. No production source changes, compiler rebuild, deployment, installer changes, Visual Studio restart, release, tag, or version change is performed. [OWNER-DECISION]

Automated baseline and 40/40 EnC inventory reconciliation (at `HEAD 816e2442f353ee491b174c0535a7ad58c1752fcf`, `net472`, repo-local SDK `11.0.100-rc.1.26425.128`): EE-6 `9/9` PASS (`VbNextLanguageVersionAfterUpdateTests`, t623u); Features EnC `40/40` PASS reconciled (`39/39` in t623u: 35 `VbNextEditAndContinueTests` + 4 `VbNextStateMachineInfoTests`, plus `1/1` `TopLevelEditingTests.Field_TypeUpdate_NullableUnchanged` in t624u, which had been excluded by the t623u filter; `39 + 1 = 40/40`); Emit EnC `6/6` PASS (`VbNextEditAndContinueEmitTests`, t623u). [AUTOMATED / VERIFIED; HISTORICAL]

Live verification across Sessions 1–3 on Stable Visual Studio 18.13 (`63d3154bVbNextStable`, deployed candidate `10AC2CDE898F00C2FF4643E1734B3AE1AB0A88F192308D7BEE8E5ABA20FCADA3`): Stable Hot Reload availability PASS; Wave 34 rows 4 and 5 PASS (Session 1, t626u); ENC-3 PASS; ENC-4 `net10` PASS (t626u) and `net48` PASS with qualifications (Session 2, t627u); ENC-5 PASS with the t625u upstream Roslyn assessment; EE-6 `net10` PASS (t626u) and `net48` PASS with qualifications (t627u); HR-2 PASS (t626u); HR-3 PASS (Session 3, t629u, Ctrl+F5 without debugger); HR-6 PASS (Session 3, t629u, dedicated WPF fixture `VbNextIde3eWpfHr6`, no XAML limitation demonstrated); HR-4 N/A (.NET Framework runtime limitation, historical) and HR-5 N/A (`dotnet watch` out of scope, historical). Owner-reported, screenshot-verified, automated, and independently verified evidence classes are preserved distinctly in the `t623u`–`t630u` records.

Retained IDE-3E qualifications and unresolved findings (preserved without weakening): (1) the `net48` rude-edit dialog discrepancy remains UNRESOLVED (two `net48` attempts produced the `vsdebugui.dll` source-file mismatch message instead of the Hot Reload unsupported-changes dialog while `ENC0060` itself fired at line 101; neither an inherited debugger limitation nor a VB.Next regression is established); (2) `net48` uninterrupted multi-generation EE-6 verification was not fully established (intervening debuggee restarts, undo/redo operations, and reverted `default-title` preserved); (3) ENC-5 synchronous `Using` acceptance reflects upstream Roslyn behavior as assessed in t625u (the original Step 13 expectation was a verification-instruction error, not a compiler defect); (4) initial `net48` post-update EE-6 `6/7` (`ptMoved` returning `(0,2)`) was explained by owner undo changing the initializer to `.X = 0`, with corrected `.X = 20` returning `X:20, Y:2` (screenshot-verified) and final EE-6 `7/7` PASS; (5) the `22:42:12` unexpected Hot Reload error during Session 2 is preserved without an assigned root cause; (6) Session 1 corrections and deviations are preserved (`items(1..^1)` expectation correction to `Length=1` containing `"beta"`, and `"default-ENC"` input deviation); (7) the four NuGet HTTP cache files updated under the user profile during the t628u fixture build are preserved as fixture-build side effects; (8) HR-6 process identity observations are preserved without claiming equivalence: owner-reported XAML diagnostics at `05:59:02.14` connected to `VbNextIde3eWpfHr6.exe` PID `14360` (matching the `05:58:49–05:58:50` build and `05:59:12`/`06:00:22` screenshots), whereas the running `VbNextIde3eWpfHr6.exe` PID `21928` started at `06:02:10` CST under `devenv.exe` PID `27644` after a `06:02:10.035–06:02:10.435` rebuild (distinct launches; no log establishes the trigger for the `06:02:10` relaunch); (9) all carried IDE-3A through IDE-3D qualifications remain preserved unchanged: PKG-1 unverified, F56-B1 historical static-scan and merged `devenv.exe.config` limitation, F52-R1 offline extension-registration qualification, F30-K1 mandatory IDE-4 executable rollback deliverable (rollback is not represented as currently executable or verified), O-4/O-5 documentation obligations, EE-5 Windows-format PDB limitation, ordinary structure initializer debugger limitation, non-boxable `ByRefLike`/`ByRef` EE boundaries, DebuggerDisplay `CreateTypeContext` runtime-unverified status, per-file `#Nullable` and generated-code debugger context limitations, recurring Visual C++ MEF and Copilot ActivityLog errors, pending Visual Studio update `18.13.2` (`18.13.12514.329`), source-to-candidate distinction (`10AC2CDE` vs `53e8568c`), and annotations-only Extract Method deferral.

IDE-4 handoff scope (NEXT — NOT STARTED; requires separate owner authorization): PKG-1 public installation and packaging, publisher identity and signing, F30-K1 mandatory executable and tested rollback, host update resilience across Visual Studio updates, disposition of F56-B1 and F52-R1, and O-4/O-5 documentation obligations. Deferred IDE-3 items (including the unresolved `net48` rude-edit dialog discrepancy) remain outside IDE-4 packaging scope. All Preview 5 blockers, including Finding 1 and API-1, remain separate; IDE-3E and consolidated IDE-3 closure does not constitute release readiness. The host pin remains `DiagnosticLaunched` (`OwnerSmokeAccepted` is not written); the deployed candidate, rollback generations, and pending Visual Studio update are unchanged. The detailed record is in [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md#ide-3e-acceptance-and-consolidation-records).

IDE-4 Stages 0–1 (t632u, December 24, 2026): Owner accepted the t631u IDE-4 assessment and ordered plan and locked Stage 0 decisions in [vbnext-ide4-decision-record.md](vbnext-ide4-decision-record.md): publisher `Dark Matter Software`, product `VB.Next`, display names `VB.Next <Component>`, support URL `https://github.com/Dark-MatterSoftware/roslyn/issues`, upstream MIT/attribution preservation, unsigned preview distribution with SHA-256 verification and future signing hooks (no certificate purchase), GitHub Releases first (Marketplace deferred), public isolated root suffix `VbNext` with hive-ownership verification, recoverable fail-closed install/upgrade/rollback preserving the ordinary hive and cache, and compatibility claims limited to verified hosts. Historical IDE-3C `PKG-1` (`FormsPreviewerPackage`, unverified) is explicitly distinguished from IDE-4 public packaging (no separate investigation authorized). The O-4/O-5 partial-method oblivious-boundary documentation (all seven D4/R-6 Option A rules and both O-5 limitations) is recorded in [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md) in this commit (t633u). Stage 2 packaging-time manifest transformation and deterministic packaging implementation is authorized in t633u (uncommitted; no deployment or host modification). All IDE-3 qualifications (including the unresolved `net48` rude-edit dialog discrepancy deferred outside IDE-4) and separate Preview 5 blockers remain preserved unchanged.

## Current status — IDE-3D closed with qualifications; IDE-3E next, not started (December 23, 2026)

This section supersedes the earlier December 23, 2026 t621u LF-2 acceptance section below for what is current; that section and every earlier record are unchanged. **IDE-3D: CLOSED WITH QUALIFICATIONS. IDE-3E: NEXT — NOT STARTED. Preview 4: Current. Preview 5: Blocked. t561u: Remains paused.**

On December 23, 2026 (t622u), Donny accepted t621u as the completed LF-2 publication record, noted that remote publication had been independently verified through read-only GitHub access, and formally accepted IDE-3D within its demonstrated automated and live verification scope: IDE-3D: CLOSED WITH QUALIFICATIONS. All four live remediation findings, LF-1 through LF-4, are accepted within their demonstrated scope. The closure is recorded as one documentation-only commit; no production code, build, deployment, version or release tag is changed. [OWNER-DECISION]

Historical records preserved unchanged: the t589u `net10` and t591u `net48` original live sessions (COMPLETED WITH FAILURES — NOT ACCEPTED), the t607u `net10` and t609u `net48` reverifications on `03295724` (NOT ACCEPTED due to LF-2), the t612u boxed-copy reflection probe (FAILED), and the t613u `Array.ConvertAll` single-evaluation probe (INCONCLUSIVE), together with the accepted t614u/t615u automated remediation evidence and the passing net48 (t618u) and net10 (t620u) live sessions. Source-to-candidate distinction preserved: accepted deployed Release candidate `10AC2CDE898F00C2FF4643E1734B3AE1AB0A88F192308D7BEE8E5ABA20FCADA3` was built in t615u from pre-correction source; publication commit `53e8568c1dfcbd8669a390b1382f7ce37737f3eb` differs only by the authorized t621u CRLF-to-LF correction on lines 411–435 of `VbNextIde3dRemediationTests.vb`, and no post-correction Release build was performed.

Retained qualifications and limitations: (1) net48 (t618u) LF-2 live verification: final total 19 was verified through console output, no separate line 59 inspection was supplied, and the exact number of breakpoint hits was not independently established; (2) ordinary structure initializer debugger limitation (`New PointRecord With {.X = 99, .Y = 2}`) is outside LF-2 scope and remains documented; (3) non-boxable `ByRefLike`/restricted structure boundaries and `ByRef`/`ByRefLike`/restricted setter parameter boundaries remain on the unrewritten path; (4) DebuggerDisplay `CreateTypeContext` remains runtime-unverified; (5) per-file `#Nullable` directives and generated-code defaults remain outstanding debugger context limitations; (6) EE-5 retains its accepted disposition, closed with documented limitation: Windows-format PDB modules evaluate as VB 17.13 with nullable Disable, and full VB.Next debugger expression support requires Portable or Embedded PDB compilation-options information; (7) EE-6 remains assigned to IDE-3E; (8) recurring Visual C++ MEF component DLL errors and the recurring Copilot.Interactions duplicate-registration error remain recorded; (9) the Visual Studio update `18.13.2` (`18.13.12514.329`) remains downloaded and pending while the installed version stays `18.13.12503.80`; (10) all IDE-3C carryforward qualifications remain preserved: PKG-1 unverified, F56-B1 historical static-scan qualification (including the December 10 merged `devenv.exe.config` limitation), F52-R1 offline extension-registration qualification, F30-K1 mandatory IDE-4 rollback deliverable, and the O-4/O-5 documentation obligations; (11) IDE-4 public installation, publisher identity, update and rollback obligations remain outstanding, including F30-K1 as a mandatory IDE-4 rollback deliverable (rollback is not represented as currently executable or verified).

All Preview 5 blockers are preserved, including Finding 1 and API-1; IDE-3D closure does not constitute release readiness. IDE-3E is the next authorized roadmap phase and is not started; its implementation or investigation requires separate work and is not begun under this closure. The host pin remains `DiagnosticLaunched` and `OwnerSmokeAccepted` is not written; the deployed candidate, rollback generations and pending Visual Studio update are unchanged by this documentation-only closure. The detailed record is in [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md#ide-3d-acceptance-and-publication-records).

## Current status — IDE-3D LF-2 formally accepted and published; all four live remediation findings complete; IDE-3D formal closure pending (December 23, 2026)

This section supersedes the earlier December 23, 2026 t594u IDE-3D automated remediation section below for what is current; that section and every earlier record are unchanged. **LF-2 OWNER ACCEPTED (t621u). IDE-3D formal closure pending. Preview 4 current. Preview 5 blocked.** Do not begin IDE-3E until IDE-3D receives formal owner closure.

On December 23, 2026 (t621u), Donny accepted t620u and formally accepted LF-2 within its demonstrated automated (t614u/t615u/t621u) and cross-framework live verification scope (net48 t618u, net10 t620u) against deployed Release candidate `10AC2CDE898F00C2FF4643E1734B3AE1AB0A88F192308D7BEE8E5ABA20FCADA3` (1,221 files, 260,572,685 B; `Microsoft.CodeAnalysis.VisualBasic.ExpressionEvaluator.ExpressionCompiler.dll` 166,400 B, `E1FD1845...777E`). With LF-1, LF-3, and LF-4 already accepted within demonstrated cross-framework scope (t609u) and re-verified on both net48 (t618u) and net10 (t620u), all four IDE-3D live remediation findings (LF-1 through LF-4) are complete within their demonstrated scope.

Publication (t621u): the LF-2 remediation was published in one atomic implementation-and-test commit, `53e8568c1dfcbd8669a390b1382f7ce37737f3eb`, containing the six production ExpressionCompiler files and both test files. Source distinction preserved: candidate `10AC2CDE` was built in t615u from pre-correction source (`d058b772` + 8 uncommitted LF-2 files); publication commit `53e8568c1df` includes only the authorized t621u CRLF-to-LF correction on lines 411–435 of `VbNextIde3dRemediationTests.vb` (25 CR bytes removed; line 851 trailing CRLF and UTF-8 BOM preserved; `44,318 B` `CC482C6F...B146` -> `44,293 B` `5EF983F4...938F`), while all six production files and `VbNextLf2StructureWithExperimentTests.vb` remain byte-identical to the tested t615u source. No post-correction Release build was performed. Post-correction focused tests passed 21/21 on net472 using repo-local SDK `11.0.100-rc.1.26425.128` (reusing t615u full suites: 505/505 ExpressionCompiler, 124/124 ResultProvider).

Qualifications, limitations, and historical records preserved: (1) net48 (t618u) final total 19 was verified through console output with no separate line 59 inspection supplied, and exact breakpoint hit count was not independently established; (2) ordinary structure initializers (`New PointRecord With {.X = 99, .Y = 2}`) are deliberately excluded / outside LF-2 scope; (3) non-boxable `ByRefLike`/restricted structures (`IsRefLikeType` / `IsRestrictedType()`) and property setters with `ByRef` or `ByRefLike`/restricted parameters/RHS types are skipped and left on the unrewritten `call set_Prop` path; (4) recurring Visual C++ MEF component DLL errors (3 missing VC MEF DLLs) and recurring Copilot.Interactions duplicate-registration error appear in ActivityLog; (5) Visual Studio update `18.13.2` (`18.13.12514.329`) remains downloaded and pending while installed version stays `18.13.12503.80`; (6) historical failures remain preserved unmodified (t589u/t591u sessions NOT ACCEPTED, t607u/t609u LF-2 failures on `03295724`, t612u FAILED probe, t613u INCONCLUSIVE probe). Remaining IDE-3D requirements and Preview 5 blockers: formal IDE-3D owner closure decision pending (host pin remains `DiagnosticLaunched`, `OwnerSmokeAccepted` not written), DebuggerDisplay runtime behavior unverified, EE-5 Windows-PDB limitation retained, EE-6 assigned to IDE-3E, IDE-3C carried qualifications (PKG-1, F56-B1, F52-R1, F30-K1, O-4/O-5) preserved, Finding 1 and API-1 remain Preview 5 blockers, and t561u remains paused. The detailed record is in [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md#ide-3d-acceptance-and-publication-records).

## Current status — IDE-3D automated remediation accepted and published; IDE-3D open (December 23, 2026)

This section supersedes the December 22, 2026 IDE-3D corrections section below for what is current; that section and every earlier record are unchanged. Preview 4 (`1.0.0-preview.4`) remains the current preview release, and Preview 5 remains blocked.

On December 23, 2026 (t594u, resumed under t595u after a connectivity interruption), Donny accepted t592u and t593u as the completed automated remediation evidence for the IDE-3D live findings, subject to the recorded qualifications, and authorized publication. The remediation was published in one atomic commit, `382919fd07c9d4462a9515896868ae9b2ffd10dc`, containing the five production files and both regression test files. This documentation commit records the acceptance, publication, and qualifications.

Dispositions (t594u): LF-1, the automated correction and executed-value regression coverage are accepted; live Concord metadata retrieval remains unverified, and the synthetic `Microsoft.VisualBasic.Core` test assembly qualification is preserved. LF-2, the emitted IL and CLR execution evidence is accepted; the live discrepancy remains open, and no workaround or host-limitation classification is authorized. LF-3, the automated correction is accepted. LF-4, the automated correction is accepted; live Watch expansion and its causal relationship to side-effect classification remain unverified. The Select Case BC30095 observation is retained. The existing property-getter side-effect classification limitation is retained as pre-existing behavior, with no scope expansion authorized.

Evidence: t591u consolidated findings in `Evidence\IDEIntegration\IDE-3D\ide3d-session2-consolidation-t591u`; t592u remediation evidence in `ide3d-remediation-t592u`; t593u completion record in `ide3d-remediation-completion-t593u`; and the t594u correction record for the t593u description of the intermediate pass1 failures in `ide3d-remediation-publication-t594u`. The t593u and t592u reports are preserved unmodified. Accepted automated verification, reused without rerunning unchanged suites: targeted remediation 10/10 and full Visual Basic ExpressionCompiler 494/494 (t593u); Visual Basic ResultProvider 124/124, affected compiler emit 55/55 on net472 and net10.0, and C# expression evaluator MissingAssemblyTests 27/27 (t592u).

Remaining obligations: live re-verification of LF-1, LF-2, LF-3, and LF-4 together requires a separately authorized Release build, host shutdown and update resolution, and controlled deployment. The LF-2 live discrepancy remains open. The Visual Studio shutdown and pending update decision remains pending. IDE-3D remains open, and both original live sessions remain not accepted. Finding 1 and API-1 remain Preview 5 blockers. t561u remains paused. The detailed record is in [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md#ide-3d-acceptance-and-publication-records).

## Current status — IDE-3D corrections accepted and published; IDE-3D open (December 22, 2026)

This section supersedes the December 22, 2026 IDE-3C overall closure section below for what is current; that section and every earlier record are unchanged. Preview 4 (`1.0.0-preview.4`) remains the current preview release, and Preview 5 remains blocked.

On December 22, 2026 (t582u), Donny accepted the t581u IDE-3C closure and publication and authorized IDE-3D to commence, with Stable Visual Studio 18.13 (`VbNextStable`) as the primary live acceptance host. The t582u automated inventory found two defects, retained as RED evidence (Visual Basic ExpressionCompiler Debug `net472`: 463 total, 459 passed, 4 failed). On December 22, 2026 (t583u), both defects were corrected within the authorized scope. On December 22, 2026 (t584u), Donny accepted the t583u correction and verification report and formally accepted both corrections within their verified scope: Defect 1, the bounded Option B Portable PDB compilation-level nullable context recovery, and Defect 2, the exception-safe `SymbolDisplay` pooled resource cleanup. He accepted the automated evaluator verification: 484/484 Visual Basic ExpressionCompiler tests and 122/122 Visual Basic ResultProvider tests passing in Debug on `net472`, including all four original failures and the 21 additional regression executions.

Publication (t584u): `78c5464626b` records the Portable PDB and expression evaluator context correction together with `VbNextIde3dExpressionTests.vb` (the original t582u tests, preserved byte-identical) and `VbNextIde3dNullableContextTests.vb`. `55f075bb791` records the `SymbolDisplay` exception-safe pooled resource correction; neither IDE-3D test file contains a test specific to that leak, whose covering tests are the existing `TypeContextFrame_DisplaysWithoutReadingLocations` cases, so no test was duplicated or rewritten to separate the commits. This documentation commit records the acceptance, verification, and limitations.

Limitation dispositions (t584u): (1) Compilation-level nullable context recovery is accepted as the implemented scope; per-file `#Nullable` directives and generated-code defaults are recorded as outstanding debugger context limitations, and complete effective source-context recovery is not claimed. (2) The conservative `Disable` fallback for existing Portable PDBs without the `nullable` entry, including Preview 4 builds, is accepted; recompilation with the updated compiler is required to recover the compilation-level nullable setting. (3) The DebuggerDisplay `CreateTypeContext` discovery, which has no symbol reader and therefore recovers neither the recorded language version nor the nullable option, is recorded as a separate source-inspection finding with runtime behavior unverified; it is not classified as a demonstrated runtime defect, and no correction is implemented. (4) EE-5 remains a separate IDE-3D decision, and EE-6 remains assigned to IDE-3E.

IDE-3D remains open. Automated evaluator verification is accepted; live IDE verification is not complete, and every live status on Stable Visual Studio 18.13 remains pending. IDE-3C, G-1 overall, and MI-1-IDE remain closed with qualifications, and their accepted qualifications are preserved, including PKG-1, F56-B1, F52-R1, and F30-K1, which remains a mandatory IDE-4 deliverable; rollback is not represented as currently executable or verified. O-4/O-5 remain separate outstanding documentation obligations. Finding 1 and API-1 remain open and are Preview 5 blockers. F57-P1 remains unsatisfied. The IDE-3D acceptance and publication records are in [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md#ide-3d-acceptance-and-publication-records). Every other outstanding obligation, historical qualification, exception, and unresolved discrepancy recorded below remains as recorded.

## Current status — IDE-3C overall closed with qualifications (December 22, 2026)

This section supersedes the December 22, 2026 IDE-3C MI-1-IDE section below for what is current; that section and every earlier record are unchanged. Preview 4 (`1.0.0-preview.4`) remains the current preview release, and Preview 5 remains blocked.

On December 22, 2026 (t581u), Donny accepted the t580u MI-1-IDE closure, publication, and IDE-3C closure-readiness assessment, and formally accepted IDE-3C overall as closed with qualifications within its approved engineering and verification scope, at `a7af42f3478bd27613c6626bdf4fa228adc894bc`. The accepted technical IDE-3C work comprises the H1–H3 Stable host work, Phase B, the G1-S6 live designer verification, G-1 overall, and MI-1-IDE.

Final IDE-3C dispositions (t581u): PKG-1 (`FormsPreviewerPackage`) is accepted as an unverified IDE-3C qualification and is not classified as verified. F56-B1 is accepted as a historical static-scan qualification; the limitation involving the December 10 merged `devenv.exe.config` is preserved, and verification of the current merged configuration is not claimed. F52-R1 is accepted as an offline extension-registration verification qualification; the distinction between inferred registration and independently verified registration is preserved. F30-K1 is carried forward as a mandatory IDE-4 deliverable: an executable and verified rollback procedure is required before public Visual Studio distribution; rollback is not represented as currently executable or verified, and separate authorization is required before any intervening deployment that depends on rollback readiness. O-4/O-5, the partial-method oblivious-boundary documentation, are carried forward as separate outstanding documentation obligations outside IDE-3C closure and are not written.

G-1 overall and MI-1-IDE remain closed with qualifications. Every earlier qualification, exception, unresolved discrepancy, and outstanding obligation is preserved, including the MI-1-IDE `c10` runtime-unverified branch coverage qualification, `F17-E1/O-2`, the loaded-provenance limitations, the qualified G1-S6 acceptance, and the forced-shutdown exceptions. Finding 1 and API-1 remain open and are Preview 5 blockers. F57-P1 remains unsatisfied. The six IDE-3B carry-forward obligations and the H1–H3 deferred items remain as recorded. IDE-3D, IDE-3E and IDE-4 are not started. The IDE-3C final acceptance records are in [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md#ide-3c-final-acceptance-records). Every other outstanding obligation, historical qualification, exception, and unresolved discrepancy recorded below remains as recorded.

## Current status — IDE-3C MI-1-IDE closed with qualifications; IDE-3C open (December 22, 2026)

This section supersedes the December 22, 2026 IDE-3C G-1 section below for what is current; that section and every earlier record are unchanged. Preview 4 (`1.0.0-preview.4`) remains the current preview release, and Preview 5 remains blocked.

On December 22, 2026 (t580u), Donny formally accepted MI-1-IDE as closed with qualifications within its established scope, accepting the t579u verification report at `c0b6ca57d9b381274261c31b1e1585804ba55c53`: 17 fresh test executions (4,895 passed, 0 failed, 54 not run across applicable `net10.0` / `net10.0-windows` and `net472` targets), fresh build provenance for all 30 recorded assemblies, the previously accepted standalone MI-1 compiler verification and metadata scan (`84ec028092c1`), and the malformed-metadata assessment with 12 of 12 supplemental PE tests passing.

Qualifications of the MI-1-IDE closure: `c10` (binary-patched `NullableAttribute` with a malformed base token triggering the `BadImageFormatException` catch branch in `IsValueTypeWithoutDeclaredBaseResolution`) is retained as an explicitly documented runtime-unverified branch coverage qualification; the code-path assessment is accepted without representing it as direct runtime verification, and no additional `c10` test or production correction is authorized. All preserved historical evidence and qualifications remain intact, including `F17-E1/O-2` (`NullableFrameworkReflectionTests`).

G-1 overall remains closed with qualifications (t578u), with PKG-1 (`FormsPreviewerPackage`) unverified and carried forward to IDE-3C for final disposition, loaded-provenance limitations accepted as permanent historical qualifications, and O-4/O-5 remaining separate outstanding obligations. IDE-3C remains open. Finding 1 remains open and requires disposition before Preview 5. F57-P1 remains unsatisfied. API-1 remains outstanding. The MI-1-IDE acceptance records and preserved qualifications are in [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md#mi-1-ide-acceptance-records). Every other outstanding obligation, historical qualification, exception, and unresolved discrepancy recorded below remains as recorded.

## Current status — IDE-3C G-1 overall closed with qualifications; IDE-3C open (December 22, 2026)

This section supersedes the December 10, 2026 IDE-3C H1–H3 section below for what is current; that section and every earlier record are unchanged. Preview 4 (`1.0.0-preview.4`) remains the current preview release, and Preview 5 remains blocked.

On December 22, 2026 (t578u), Donny formally accepted G-1 overall as closed with qualifications. The generated-code nullable context decision (G-1) is implemented on `vbnext/main`: `c3a53304e97e` (documentation `0856c78f83ea`), with the OBL-G1-SM and OBL-G1-WS corrections `6809e64650e1` and `df893b8c964b` (documentation `e9d0e161576d`). OBL-G1-SM and OBL-G1-WS were owner-accepted and closed by Donny in t575u within the approved implementation scope. The DesignerGenerated constructor asymmetry decision (K-1+K-3) is accepted documentation guidance, recorded in [Designer-generated constructors](vbnext-vb030-syntax.md#designer-generated-constructors); it is not a compiler change. The December 10 outstanding-obligations entry below that calls these two decisions "neither implemented" is historical and is superseded for current status by this section.

Qualifications of the closure: PKG-1 (FormsPreviewerPackage) is accepted as an unverified G-1 qualification and carried forward to IDE-3C for final disposition; PKG-1 remains unverified. The loaded-provenance limitations are accepted as permanent historical qualifications, consistent with t565u and the WF-8 qualified closure. O-4/O-5, the partial-method oblivious-boundary documentation, remain separate outstanding obligations and are not written.

IDE-3C remains open. Finding 1 remains open and requires disposition before Preview 5. F57-P1 remains unsatisfied. API-1 remains outstanding. MI-1-IDE remains to be resolved before IDE-3C closure and Preview 5. The final G-1 acceptance records and the preserved qualifications are in [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md#final-g-1-acceptance-records). Every other outstanding obligation, historical qualification, exception, and unresolved discrepancy recorded below remains as recorded.

## Current status — IDE-3C H1–H3 Stable host work formally closed; IDE-3C open (December 10, 2026)

This section supersedes the IDE-3B closure section below for what is current; that section and every earlier record are unchanged. Preview 4 (`1.0.0-preview.4`) remains the current preview release.

H1 to H3 were the Stable host work inside IDE-3C. H1 (t472u) made stable Visual Studio 18.13 the primary development and acceptance host, kept the Roslyn 5.13 compiler baseline, and made Insiders 18.14 a forward-compatibility track. H2 added explicit host profiles, machine-local host pins, launch modes and the static compatibility scan (`dfc6f89823e`, documentation `10e1ba8302d`). H3 corrected the launcher command line and ActivityLog destination (F1, `3d82550008a`, `854b4af390c`), supplied `RoslynHive` to CPS design-time builds (D2-F1, `fbf7d4b0d3a`, `144bcf25fb5`) and expanded response files in design-time command-line arguments (D2-F2, `59c0afa69a8`, tests `ddbd994ce80`, documentation `3f84d5dc532`); see [vbnext-ide-design-time-properties.md](vbnext-ide-design-time-properties.md).

On December 10, 2026 (t496u) the owner formally accepted IDE-3C-H3-D2-F2 retry 3 within its authorized scope, and with it closed the H1–H3 Stable host work. The acceptance was recorded at 12:11:38 PM CST by the documented mechanism, `Set-VbNextHostOwnerSmokeAccepted`, so the host pin of instance `63d3154b` (Visual Studio Community 18.13.12503.80, root suffix `VbNextStable`) is `OwnerSmokeAccepted`. Procedural qualification: the confirmation text passed to the mechanism was supplied by the agent from the documented constant, not typed by the owner. At 12:24 PM CST (t498u) the owner personally supplied the literal phrase and ratified the acceptance. That supplemental confirmation is a separate evidence record outside the repository; the mechanism was not rerun, and the qualification stays in the record. Future acceptance gates that need a literal phrase take it from the owner before they run.

Accepted evidence, with its classifications unchanged by the acceptance:
- 12 of 12 owner verification sessions PASS, from the reconstructed owner verification tables, which the owner accepted as the authoritative reconstructed record;
- 47 of 47 owner screenshots reviewed;
- 91 requirements: 67 independently verified, 15 partially verified, 4 owner-reported (valid owner observations, not promoted to verified), 5 not applicable, 0 missing;
- final isolation, repository integrity and deployment integrity checks passed; both rollback snapshots verified against their recorded baselines; the 12 session records, the 12 ActivityLogs and the evidence manifests preserved.

Accepted qualifications:
- Session 1 F12 navigation reached the `FindName` declaration at line 5, not the expected line 17; Session 2 owner-reported navigation supports the expected behavior; the explanation is unproven;
- column 27 was not visible, so IntelliSense column parity is not claimed as independently verified;
- MSB4064/MSB4131 in Sessions 1–4 rests on Build Only showing zero errors and successful rebuilds, without direct Output-pane evidence;
- an informational IntelliSense message stays unidentified (nonblocking in H3 scope);
- Session 1 ActivityLog findings are nonblocking in H3 scope only. Corrected error counts: Session 1, 17; Sessions 2–12, 3 each; warning counts unchanged. The first-launch package-cache explanation is inferred, not proven.

Classification A: the VB response-file directory reference search difference is accepted as a pre-existing design-time limitation, not a regression introduced by D2-F2. It is not fixed, and it is not a general waiver of design-time and build-time parity.

Accepted deployment: built from `3f84d5dc532`, 1,221 files, inventory digest `E39448BE122BF9153FA996957034F5D849A7DC1073D163A35CCEBA18875B49EF`; experimental and machine-local. The binaries report a developer build version and carry no embedded commit identity. Two rollback generations are kept outside the repository (before D2-F1 and before D2-F2). The evidence is kept outside the repository and is not duplicated here.

Outstanding obligations (none implemented or closed by this acceptance):
- F1-RSP-1: editing a response file's contents does not update workspace options until the arguments change or the project reloads;
- the design-time absence of CS2023/BC2025 for `/noconfig` inside response files;
- the accepted classification A limitation;
- the bounded Razor findings of the static compatibility scan;
- FC-18.14, the Insiders 18.14 forward-compatibility work item;
- publication of the upstream draft (not published);
- six Visual Studio packages not verified healthy: MsixProjectExtensionsPackage, FormsPreviewerPackage, TypeScriptPackage, the Windows Forms Remote Designer Hosting Package, XamlLanguagePackage and CSharpVsInteractiveWindowPackage, for verification when those components enter an authorized scope;
- the six IDE-3B carry-forward obligations in the section below;
- the generated-code nullable context decision and the DesignerGenerated constructor asymmetry decision (IDE-3C owner decisions; neither implemented);
- the incomplete IDE-3C Phase B designer assessment, stopped on December 9, 2026;
- the four response-file characterization tests: not part of this documentation change; their consolidation is authorized as a separate, test-only change;
- all historical faults and evidence qualifications, and both rollback snapshots.

IDE-3C (Windows Forms and WPF designer integration) remains open and assessment-only. The next authorized assessment candidate is IDE-3C Phase B, the designer assessment, on the accepted Stable host; it is not started and needs a separate owner authorization. IDE-3D, IDE-3E and IDE-4 are not started.

## Current status — IDE-3B formally closed; IDE-3C assessment authorized (December 8, 2026)

This section supersedes the IDE-3B section below for what is current; that section and every earlier record are unchanged. On December 8, 2026 (t470u) the owner formally accepted IDE-3B and closed it. The accepted items:
- D1 expression evaluator correction (`64991c83197`) and the D1 residual investigation (`6a96c712443`, tests only; `SynthesizedContextMethodSymbol.Locations` is not reachable from nullable display);
- D2 annotated `My` template correction (`2f24af91222`);
- the WF-3b Warnings-only `My` template correction and the compiler-owned `_MYNULLABLEWARNINGS` mechanism (`cbb0cce1fc3`);
- the automated regression verification;
- the final guarded experimental deployment;
- the owner-run live smoke checks.

Live results, as reported by the owner (OWNER-REPORTED; no screenshots or logs were collected by the agent): experimental launch, ordinary Visual Basic, ordinary C#, explicit VB.Next, Quick Info, nullable warning, index from end, record equality, the Warnings-only `My` template (supplementary W) and isolation. 10 PASS, 0 FAIL, 0 PENDING, no unexpected observations.

Final experimental deployment: the RoslynDev hive of Visual Studio Insiders `e34b10de` (18.13.12412.241), built from `6a96c712443` on December 8, 2026 at 23:02 CST. Accepted limitations:
- The binaries report `5.13.0-dev (<developer build>)` and carry no embedded commit identity; the source commit comes from the clean tree at deploy time.
- The deployment is experimental, for this machine only.
- Three rollback generations are kept outside the repository.

The correction to the historical Visual Studio Insiders update statement (18.13.12412.241 was installed November 18; the December 8 activity was background staging of 18.14) stays in force.

Carry-forward obligations:
- the general exception-filter nullable-flow limitation (a filter's null test does not flow into the handler), for reassessment before stable 1.0;
- the existing `SynthesizedContextMethodSymbol` accessibility-display exception, with no demonstrated product path;
- the annotations-only Extract Method limitation, for reassessment before stable 1.0;
- future genuine validation of the corrected Windows Sandbox launcher synchronization;
- the Windows-format PDB language-version investigation, during IDE-3D;
- public installation, publisher identity, update and rollback requirements, during IDE-4.

IDE-3C (Windows Forms and WPF designer integration) is authorized as an assessment only: no production correction or new language behavior is authorized, and tracked compiler, workspace and test source are not changed during it. IDE-3D, IDE-3E and IDE-4 are not started.

## Current status — IDE-3B repository corrections (December 8, 2026)

This section supersedes the IDE-3 sentence below; the Preview 4 publication record below is unchanged and stays closed. The owner authorized IDE-3B on December 8, 2026, after the IDE-3A baseline assessment. Two repository corrections were committed:

- D1, `64991c83197`: VB symbol display reads the nullable display context only from symbols that own a declaration site, so expression evaluator symbols without source locations (captured-local display class fields and evaluator type parameters) display, and evaluator diagnostics that name them no longer throw. The VB expression evaluator suite passes 443 of 443 on `net472`.
- D2, `2f24af91222`: inside the compiler-owned `_MYNULLABLEANNOTATIONS` branches only, the WindowsForms `My` template overrides state the contracts of `Object.Equals` (`Object?`) and `Object.ToString` (`String?`), and `Create__Instance__` reads `InnerException` into an `Exception?` local with an explicit guard. This removes the five location-less warnings (BC42511 x2, BC42512, BC42522 x2) seen against annotated .NET 10 references with nullable `Enable`. The original text is still selected in every other context. Residual, for an owner decision: with `vbnext` and nullable `Warnings`, the original text is selected by rule, and it still reports BC42512 for `InnerException` against annotated references.

The DR-5D evaluator status is reconciled: `e6f8b1bcc4b` corrected it in source with automated tests, and its live re-check in Visual Studio is still pending. IDE-3B also authorizes one guarded experimental RoslynDev deployment and owner-run smoke checks; they are recorded in the IDE-3B evidence, not in this commit, which precedes them. Owner decisions deferred to later stages: a generated-code nullable context design (IDE-3C), the DesignerGenerated constructor asymmetry investigation (IDE-3C), and Windows-PDB language-version propagation (IDE-3D); none is implemented. The Extract Method deferral and the future Sandbox launcher verification carry forward. IDE-3C is not started.
## Current status — Preview 4 published and formally closed

This section supersedes the Preview 4 status below. Preview 4 was published on December 8, 2026 and formally closed. Tag `vbnext-v1.0.0-preview.4` (object `5b76d93ef943fce61f5f89ce753a5d317772f85b`) points at the documentation-only publication commit `49058b0f84baca446f72154c9b19a0f9b9324528`. GitHub prerelease https://github.com/Dark-MatterSoftware/roslyn/releases/tag/vbnext-v1.0.0-preview.4 (release id 474499261). NuGet.org https://www.nuget.org/packages/VbNext.Compilers.Toolset/1.0.0-preview.4; served package SHA-256 `7CD1A74CA058FF87ADA04688FA9F8A616D96293D88614D90CF5E6C81D62AF6C2` with a NuGet.org repository signature. Public restore passed 21 of 21 checks. Issue #1 follow-up: https://github.com/Dark-MatterSoftware/roslyn/issues/1#issuecomment-7536189868; the issue stays open. Details: [vbnext-preview4-verification.md](vbnext-preview4-verification.md#publication).

Boundaries that remain: the experimental RoslynDev deployment does not include the record equality correction `95164405f72`, and the accepted IDE-2 live session is evidence only for its tested deployment. Do not perform another experimental deployment without authorization. IDE-3 and IDE-4 are not started. The annotations-only Extract Method deferral stays for reassessment before stable 1.0. No next assignment is authorized.

## Current status — Preview 4 accepted for publication

This section supersedes the older Preview 3 status sections below for what happens next. Preview 4 (`1.0.0-preview.4`) was constructed and packaged from `1654e94a2d56cba858ded683ee8f2e944540c11f`. Its frozen ZIP (SHA-256 `6FA2C6AC3CA31D22DF652E1E10303D472FB71DAC5B3DA896F1A4438691B8238C`) and nupkg (SHA-256 `839165C66BCA56A71239EAD03C0A945F66CF491B89D67E917B8DA8F54FAED526`) passed the clean-machine check (Windows Sandbox run `20261208-134804`), and the acceptance matrix is 52 PASS, 0 FAIL, 0 PENDING, 4 NOT APPLICABLE. The documentation-only commit that adds [vbnext-preview4-verification.md](vbnext-preview4-verification.md) and [vbnext-preview4-release-notes.md](vbnext-preview4-release-notes.md) is the tag target. Next: the owner's authenticated GitHub draft check, then the tag `vbnext-v1.0.0-preview.4`, the GitHub prerelease, the NuGet upload and public verification. The RoslynDev deployment does not have the record equality correction. Do not start IDE-3.

## Current status — Preview 3 P5 stopped before Sandbox

This section supersedes the statement that the next assignment is to start P5 when memory allows. The frozen packages remain accepted. P5 did not run.

On November 30, 2026 the preflight measured 4,598 MiB free physical memory. The Sandbox threshold is 8,192 MiB, so 3,595 MiB more free physical memory is required. Windows Sandbox was not launched. The SDK installer was not executed. The frozen ZIP and nupkg still match the accepted hashes, and the prepared P5 copies match those originals. No pagefile, virtualization, or host NuGet setting was changed.

P5 and P3 remain open. Preview 3 is not ready for public-release authorization. The next assignment is the same P5 session after the owner frees enough physical memory to meet the threshold immediately before launch.

## Current status — Preview 3 packaged, not published

This section supersedes the statement that packaging is not authorized. The compiler candidate and P1 remain accepted. The compiler was not rebuilt.

Packaging-input commit `6c503a14abcc209c793b5476294e1bd501c94373`. Compiler construction commit `05004873e854b2a09a7ed379a321a1c861cd8084`. The NuGet pack accepts the ZIP producer's `Package commit:` and `package inputs clean` provenance, and the historical `Commit:` and `Source state: clean` form. It rejects ambiguous, malformed, and dirty non-development provenance. The clean packaging worktree is `D:\Development\VBNext\Worktrees\preview3-package-6c503a14`. The construction worktree `D:\Development\VBNext\Worktrees\preview3-05004873` remains detached at the construction commit.

Frozen ZIP `VbNext-1.0.0-preview.3-win-net472.zip`, 9,977,927 bytes, SHA-256 `0EB7454A3272B563B184384D99FF0EBF756D38716677807E4064D13CE6B39712`. Frozen nupkg `VbNext.Compilers.Toolset.1.0.0-preview.3.nupkg`, 10,112,253 bytes, SHA-256 `30562E8378AF6FEF9B74ECCABC50E5EC8E5ADBDAF544863682EC4BCE7ECD2B83`. All 47 compiler files match the accepted candidate. Development-machine ZIP and NuGet checks passed, including removal, Central Package Management, conflict rejection, and BC37319 for imported closed-type inheritance. The packages are unsigned. No tag, GitHub release, NuGet.org push, or VSIX was created. P5 and P3 remain open. Sandbox was not started. The next assignment is owner review of these frozen bytes, then P5 when at least 8 GiB of physical memory is free.

## Current status — Preview 3 compiler constructed, packaging not authorized

This section supersedes the statement that Preview 3 is not built. The older section remains the record of the preparation assignment.

The version-aligned Release `net472` compiler was constructed from a clean detached worktree at `05004873e854b2a09a7ed379a321a1c861cd8084`. `vbc /version` prints `1.0.0-preview.3 (<developer build>)`. The informational version is `1.0.0-preview.3+05004873e854b2a09a7ed379a321a1c861cd8084`. Assembly version `42.42.42.42` and token `31BF3856AD364E35` are unchanged. Authenticode is NotSigned. Of the 47 candidate files, 17 match the accepted toolset and 30 differ by the new version string, the COFF timestamp, the module identifier, and the embedded portable PDB. Method IL, assembly references, and version-normalized resources and attributes match. The seven Release `net472` suites match the accepted P1 counts: 32,449 passed, 0 failed, 290 skipped, 32,739 results. The historical Emit intermittent did not recur. No ZIP, NuGet package, VSIX, tag, or public release was produced. P5 and P3 remain open. Owner acceptance of this candidate is pending. Packaging is the next assignment and is not authorized by this status.

## Current status — Preview 3 approved, construction not authorized

This section supersedes the statements that NuGet and Visual Studio work have not started, and that Preview 1 was never published. The older sections remain the historical record of those assignments.

Three public releases exist. GitHub `1.0.0-preview.1` was published on 2026-11-04 from `e5afdaecd0eadab48d93eeb23c9ce3d0bf7f4dd2`, downloaded ZIP SHA-256 `9D1E7297AF844111F91D9C61E345ADC38E2683A31510DFBAA54CD10BDDF9CA84`. NuGet `VbNext.Compilers.Toolset` `1.0.0-preview.2-rc.2` was published 2026-11-13 from `101f42ec0399bd5a94e563afad33528c558c4180`. NuGet `1.0.0-preview.2` was published 2026-11-19 from `ee01c107231b49b791a40678bc67fb9d0d7fbc05`. None of those compilers is the accepted engineering compiler.

The November 30 ZIP, SHA-256 `A74D5E4C0C0FC4C56D201AE963AF11CE2E15FC67220E5E733950606F32AC5773`, stays an internal engineering artifact. Its version string collides with the public Preview 1. Do not rename it or upload it. The next public version is `1.0.0-preview.3` for the product, the NuGet package, the ZIP, the tag `vbnext-v1.0.0-preview.3`, and the compiler informational version. It is not built. The rebuild is not authorized. Assembly version `42.42.42.42` and token `31BF3856AD364E35` stay.

The NuGet scripts and the RoslynDev experimental track already exist. A public VSIX does not. Historical IDE evidence used the older compiler. A custom SDK is not required. P5 is mandatory before Preview 3 publication, on the exact Preview 3 bytes. P3 is mandatory after publication. The construction procedure is [vbnext-preview3-construction.md](vbnext-preview3-construction.md). Do not start it from this status.

## Current status — Preview 1 gate closure, P5 still blocked

This section supersedes the development-machine ZIP identity. The owner accepted that verification. The compiler was not rebuilt.

The current unsigned ZIP is `D:\Development\VBNext\Evidence\ReleaseEngineering\DesktopPreview1\distribution\VbNext-1.0.0-preview.1-win-net472.zip`, 9,978,383 bytes, SHA-256 `A74D5E4C0C0FC4C56D201AE963AF11CE2E15FC67220E5E733950606F32AC5773`. `VERSION.txt` no longer names the four unrelated dirty paths. The previous ZIP is preserved as `VbNext-1.0.0-preview.1-win-net472-before-provenance.zip`, SHA-256 `4EB119023F28D5ED8DE3FC9918E6CC47463F7B73211E29978C23135117611B9C`. Final-ZIP smoke tests passed, including all 67 HelloVbNext lines and a Windows Forms click dispatched through the message loop. P3 remains the published-download checksum check. P5 was not started: free physical memory was 2.17 GiB. Public release remains unauthorized.

Report `D:\Development\VBNext\Evidence\ReleaseEngineering\VBNEXT-DESKTOP-PREVIEW1-FINAL-GATE-CLOSURE-AND-CLEAN-MACHINE-REPORT.md`.

## Current status — Preview 1 package verified on the development machine

This section supersedes the statement that the toolset is unaccepted and that no ZIP was built. P1 and the toolset are owner-accepted. The compiler was not rebuilt.

The final unsigned ZIP is `D:\Development\VBNext\Evidence\ReleaseEngineering\DesktopPreview1\distribution\VbNext-1.0.0-preview.1-win-net472.zip`, 9,978,431 bytes, SHA-256 `4EB119023F28D5ED8DE3FC9918E6CC47463F7B73211E29978C23135117611B9C`. All 47 compiler files match the accepted manifest. The package commit is `1364f5136ab981821693c09e72c247a125f8c7eb`. The compiler construction commit remains `ca782c5ee5993e6e03348cfe5c847d846a9e1fd3`. Development-machine SDK and MSBuild checks passed, including removal. P5 was not started: free physical memory was 2.64 GiB. Public release remains unauthorized.

Report `D:\Development\VBNext\Evidence\ReleaseEngineering\VBNEXT-DESKTOP-PREVIEW1-FINAL-PACKAGING-AND-RELEASE-READINESS-REPORT.md`.

## Current status — P1 technically satisfied

This section supersedes the statement that P1 remains failed. The failure classification remains the historical record. The failures are corrected.

P1 is technically satisfied at `b64b4bc58da8c15bc3a43159bf43fdaf0f5289ec` and is awaiting owner acceptance. Release `net472` recount: 32,449 passed, 0 failed, 290 skipped, 32,739 results. Seventeen extension-property tests no longer send a net10 consumer through the desktop CLR. The duplicate `mscorlib` fixture is gone. Exact .NET 11 discovery finds pack 11.0.0, and the previously skipped execution test now runs on the modern host. Tuple elements again carry the simplifier annotation, so Extract Method writes `Integer`. The tuple change is Visual Basic IDE tooling and is outside the compiler ZIP.

The deterministic toolset remains preserved and unaccepted. All 47 manifest files still match. The engineering compiler remains accepted. The desktop language freeze stays active. Do not rebuild the toolset. Do not construct the ZIP until the owner accepts P1 and the toolset. Preview 1 is not ready for public release.

Report `D:\Development\VBNext\Evidence\ReleaseEngineering\VBNEXT-DESKTOP-PREVIEW1-P1-STABILIZATION-AND-REGRESSION-GATE-REPORT.md`, 22,466 bytes, SHA-256 `E6CBBA92A2367D07EC4662D53BAC50CA659A9F28056BF3D1D75866283D3EAB5B`. Disposition `D:\Development\VBNext\Evidence\ReleaseEngineering\DesktopPreview1P1Stabilization\corrected-failure-disposition.tsv`.

## Current status — P1 failures classified

This section supersedes the request for owner review of the 22 failures. That review is the assessment below. The failures are not corrected.

P1 remains failed: 32,413 passed, 22 failed, 291 skipped. Four independent causes. No production compiler defect. Seventeen desktop PEVerify failures cannot load `System.Object` from `System.Runtime` 10.0.0.0; the representative test passes on net10.0. One fixture passes a second `mscorlib` and is not a VB-030 regression. One fixture derives the .NET 11 reference pack from the process corlib; the installed pack is elsewhere, and the related skipped test uses the same helper. Three Extract Method tests write `System.Int32` at the call site because `5fe4bcd873a` removed the simplifier annotation from tuple elements. The return type still says `Integer`. The deterministic toolset stays preserved and unaccepted. The engineering compiler stays accepted. The desktop language freeze stays active. The next assignment is one stabilization of those four corrections, then a new P1 run. Do not rebuild the toolset for that stabilization. Preview 1 is not ready.

Report `D:\Development\VBNext\Evidence\ReleaseEngineering\VBNEXT-DESKTOP-PREVIEW1-P1-FAILURE-ROOT-CAUSE-ASSESSMENT-REPORT.md`, 25,577 bytes, SHA-256 `4A8F4E0FFB4FD9F713654CBB01FF5F988B017D29514B67ACBBE3B911626CEE79`. Matrix `D:\Development\VBNext\Evidence\ReleaseEngineering\DesktopPreview1P1FailureAssessment\root-cause-matrix.tsv`.

## Current status — Preview 1 gate P1 failed

This section supersedes the statement that packaging stopped because the compiler embedded a checkout path. That path is gone from the new toolset. The toolset is not accepted.

The Release `net472` build used deterministic source paths. Visual Basic is 6,580,224 bytes, SHA-256 `25D7D233B51DC8159C7AF03246F646BF76D84D7E6C8ACF988884E2DF4CB508AA`. The seven suites on Release `net472` had 22 failures: 19 in Emit and 3 in Features. No ZIP was built. The engineering compiler is unchanged. The next step is owner review of those failures. Preview 1 is not technically ready.

## Current status — Preview 1 package blocked

This section supersedes the statement that the next assignment is the preview package and that it was not started. The package work started and stopped before a ZIP was built.

The approved desktop language scope is frozen at implementation `d45ed475fb3`. The accepted compiler is unchanged. Its assemblies embed `D:\Development\VBNext\Repo` in caller paths, so they cannot go into the Preview 1 ZIP. A deterministic rebuild was not authorized and was not run. No package, tag, or public release exists. Preview 1 is not technically ready. The next step is an owner decision on a path-clean compiler build. The record is [vbnext-preview1-package-construction.md](vbnext-preview1-package-construction.md).

## Current status — VB-117 accepted

This section supersedes the closeout's statement that the VB-117 remainder was not started. That section remains historical.

Generic static members of generic C# extension blocks are consumed on `vbnext`. Instance generic methods were already extension methods. Operators of generic blocks were phase 92. A generic operator is not valid C#. The candidate is `D:\Development\VBNext\Evidence\LanguageCompletion\VB117GenericExtensionMemberCompletion\candidate-compiler`, net10.0 Visual Basic `02698D240AFA9C05F55EC70A32B02AB56FD547E2EC752AB7EC80A331732DA0A7`. It was not deployed. Generic `Extension(Of T)` declarations were not added. Preview 1 and 1.0 are not complete. Wave 37 was not started.

## Current status — C# 15 closeout

This section supersedes earlier status sections that still treat union metadata, closed-hierarchy metadata, or collection-expression arguments as open. Those sections remain historical.

The November 30, 2026 closeout is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-CSHARP15-DOTNET11-CONSOLIDATED-CLOSEOUT-AND-DESKTOP-COMPLETION-GAP-REPORT.md`. The accepted compiler is `D:\Development\VBNext\Evidence\LanguageCompletion\ClosedHierarchySubstitutionBoundary\candidate-compiler`, net10.0 Visual Basic `18A0DFDFF2711FA6DAED4E8D281C77540E7A9CAD8767291D49F000D39F1AF139`. The owner accepted no new collection syntax. The next assignment is the VB-117 remainder and was not started. Desktop language completion, Preview 1, and 1.0 are not complete. Wave 37 was not started.

## Current status — corrected imported union metadata compiler accepted

This section supersedes the acceptance-blocker statement below. That section remains the historical record of the withheld acceptance.

The constructor-recognition defect is corrected. Union case eligibility follows the C# metadata contract: a by-value parameter, or a byref parameter whose decoded kind is `RefKind.In`. `RequiresLocationAttribute` and a byref parameter whose only marker is `modreq(InAttribute)` do not contribute a case. The same distinction applies to factory methods. `IsReadOnlyByRef` is unchanged.

The corrected compiler is formally accepted. Implementation `e6b1d17f0cc302de255542b1eb7b37a0ae61cfcf`. It was not deployed. Directory `D:\Development\VBNext\Evidence\LanguageCompletion\UnionConstructorRecognitionCorrection\candidate-compiler`. Net10.0 Visual Basic SHA-256 `AF633D45978E20644D11B64E752FEF8B8B974E707C50EDD16E59B5DCAF8401E3`. The defective candidate remains preserved at `D:\Development\VBNext\Evidence\LanguageCompletion\UnionMetadataConsumption\candidate-compiler`, net10.0 Visual Basic SHA-256 `2323D8B46C242172FFAA34F1DEAF8C62857598AD1F6B04DC5ADC811489E0BB15`. The previous accepted closeout compiler remains preserved. Imported union metadata recognition is complete within its approved scope. Closed hierarchy metadata is the next proposed assignment. It was not started. Wave 37 was not started. VB-015, VB-030, VB-039, and VB-187 remain closed.

## Current status — imported union metadata acceptance blocked

This section supersedes the pending-owner-review statement in the section below. That section remains the implementation record.

Consolidated verification did not formally accept the preserved candidate. The C# union constructor contract accepts a by-value parameter or a byref parameter marked with `IsReadOnlyAttribute`. The Visual Basic implementation also accepts a byref parameter that has only `modreq(InAttribute)`, and a byref parameter marked with `RequiresLocationAttribute`. On those two images C# reports an empty case list and Visual Basic reports `System.Int32`. The candidate was not corrected and was not rebuilt.

The candidate directory and the six recorded hashes are unchanged. The accepted compiler remains `D:\Development\VBNext\Evidence\LanguageCompletion\CSharp13CSharp14Closeout\candidate-compiler`. The verification record is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-UNION-METADATA-CONSOLIDATED-FINAL-ACCEPTANCE-REPORT.md`. Closed hierarchy metadata was not started. Wave 37 was not started. VB-015, VB-030, VB-039, and VB-187 remain closed.

## Current status — imported union metadata recognized

This section supersedes the statement below that C# 15 union metadata consumption was not started. The VB-015 closure and the accepted closeout compiler remain in force. That compiler was not rebuilt or overwritten.

Visual Basic now reports `IsUnion` and `UnionCaseTypes` for an imported class or structure marked with `System.Runtime.CompilerServices.UnionAttribute`. Case types come from a nested public `IUnionMembers` interface's `Create` methods when that interface is implemented, and otherwise from public single-argument instance constructors. Recognition is metadata, not a Visual Basic declaration, and it is not gated on `vbnext`. Explicit 17.13, `default`, and `latest` report the same symbol fact. No union keyword, conversion, pattern, or exhaustiveness behavior was added.

Implementation `7ace5dbfc9d`. Tests `d94afa481c2`. The candidate is pending owner review and was not deployed. Directory `D:\Development\VBNext\Evidence\LanguageCompletion\UnionMetadataConsumption\candidate-compiler`. Net10.0 Visual Basic SHA-256 `2323D8B46C242172FFAA34F1DEAF8C62857598AD1F6B04DC5ADC811489E0BB15`. Netstandard2.0 Visual Basic SHA-256 `8AEDF71FD941E89368BF726F0448C971F5FD4859693D3282B020EBCB3C12495B`. C# and Common production source are unchanged. Their rebuilt candidate hashes differ from the accepted compiler. The accepted compiler remains `D:\Development\VBNext\Evidence\LanguageCompletion\CSharp13CSharp14Closeout\candidate-compiler`, net10.0 Visual Basic SHA-256 `45DA2E683069A464D215D972A6053FBE11F94A150F18111C9381BE49EDF60502`.

The record is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-UNION-METADATA-CONSUMPTION-REPORT.md`. VB-015, VB-030, VB-039, and VB-187 remain closed. Closed hierarchy metadata is the next proposed interoperability assignment. It was not started. Wave 37 was not started.

## Current status — VB-015 closed and C# 13/14 closeout compiler accepted

This section supersedes the pending-candidate statement in the closeout section below. That section remains the historical closeout record.

The preserved C# 13/14 closeout compiler is formally accepted. Implementation `cf93681a4ed3594ea016bf5e949d253753baa5e8`. It was not rebuilt for this acceptance. Directory `D:\Development\VBNext\Evidence\LanguageCompletion\CSharp13CSharp14Closeout\candidate-compiler`. Net10.0 Visual Basic SHA-256 `45DA2E683069A464D215D972A6053FBE11F94A150F18111C9381BE49EDF60502`. Netstandard2.0 Visual Basic SHA-256 `B5830CF66E239616D804CCFC1381493ACA9AF5BF028370A7A4E38DE31689613E`. The previous accepted compiler remains preserved at `D:\Development\VBNext\Evidence\LanguageCompletion\StaticAbstractInterfaceRuntimeCompatibility\candidate-compiler`, net10.0 Visual Basic SHA-256 `FEB62853FBE72C310A76C10E6D13EB658C54870C44FF7CA77F1D38B737DBFF72`.

VB-015 is formally closed within slices 6a, 6b, and the approved partial default-property extension. No other approved VB-015 obligation is recorded. Overload-resolution priority remains the upstream Visual Basic 17.13 contract. The closeout sentence that Visual Basic has no collection-expression syntax means there is no C# collection expression. VB-131 remains the approved array-literal conversion to collection types, and it does not adopt the C# 13 span-versus-array betterness rule. No unfinished VB-131 obligation was found.

The acceptance record is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-VB015-CONSOLIDATED-FINAL-ACCEPTANCE-REPORT.md`. This acceptance was not deployed. Desktop development, Preview 1, and VB.Next 1.0 are not complete. VB-030, VB-039, and VB-187 remain closed. VB-107, the existing VB-117 classification, generic extension-block declarations, and generic array-element nullable substitution remain separately tracked. The next proposed assignment is C# 15 union metadata consumption. It was not started. Wave 37 was not started.

## Current status — C# 13 and C# 14 verification closeout

The closeout is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-CSHARP13-CSHARP14-CLOSEOUT-REPORT.md`. Implementation `cf93681a4ed3594ea016bf5e949d253753baa5e8` completes partial default properties within the existing VB-015 contract. There is no overload-resolution production change.

`Feature.OverloadResolutionPriority` stays on `LanguageVersion.VisualBasic17_13`. That mapping came from upstream commit `9c882b73d1ea4c92b850ce4309f3578a220cdcb2`. The SDK 11.0.100 Visual Basic compiler, SHA-256 `7C496611E89061481AE70C69F3733A63760DF0A5E9A9223C73756C89CA617C92`, returns 1 for the priority fixture on explicit 17.13, `default`, and `latest`. The assessment finding is reclassified as the existing upstream contract. Moving the feature to `VbNext` would remove genuine Visual Basic 17.13 behavior.

`Partial Default Property Item(index As Integer) As Integer` is a defining declaration on explicit `vbnext`. The implementing declaration supplies the accessors, and `Default` must match. Visual Basic 17.13, `default`, and `latest` keep BC30025, BC30124, BC30269, and BC30639. The approved VB-015 scope in `docs/vbnext-phases.md` is slices 6a and 6b plus this default-property extension. That scope is technically complete. This assignment does not formally close VB-015, and it does not complete desktop development, Preview 1, or VB.Next 1.0.

The candidate compiler is pending owner review and is not accepted. It was not deployed. Net10.0 Visual Basic SHA-256 `45DA2E683069A464D215D972A6053FBE11F94A150F18111C9381BE49EDF60502`. Netstandard2.0 Visual Basic SHA-256 `B5830CF66E239616D804CCFC1381493ACA9AF5BF028370A7A4E38DE31689613E`. The accepted compiler remains `57235a6f2a32ed13dacb429f55e1aa5487d86fe7`, net10.0 Visual Basic SHA-256 `FEB62853FBE72C310A76C10E6D13EB658C54870C44FF7CA77F1D38B737DBFF72`. C# and Common production source are unchanged since that accepted implementation. Their rebuilt hashes differ. VB-030, VB-039, and VB-187 remain closed. VB-107, the existing VB-117 classification, generic extension-block declaration syntax, and generic array-element nullable substitution remain separately tracked. Wave 37 was not started. Union metadata and closed-hierarchy metadata were not started.

The assessment section below remains the historical record. Its statement that overload-resolution priority is a confirmed defect, and that a partial default property is not accepted, is superseded by this section.

## Current status — C# 13 and C# 14 feature verification

The assessment is recorded in `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-CSHARP13-CSHARP14-FEATURE-VERIFICATION-REPORT.md`. The accepted compiler remains `57235a6f2a32ed13dacb429f55e1aa5487d86fe7`. One confirmed defect: `Feature.OverloadResolutionPriority` is available on Visual Basic 17.13, so `default` and `latest` also honor the attribute. Partial `Default Property` is not accepted. Extension indexers are C# 15 and remain VB-107. No production source or permanent tests changed. VB-030, VB-039, and VB-187 remain closed. Wave 37 was not started. This assessment is not release acceptance.

## Current status — static abstract interface runtime compatibility

The confirmed defect is corrected and formally accepted. Implementation `57235a6f2a32ed13dacb429f55e1aa5487d86fe7` is the accepted compiler. Net10.0 Visual Basic SHA-256 `FEB62853FBE72C310A76C10E6D13EB658C54870C44FF7CA77F1D38B737DBFF72`. Netstandard2.0 Visual Basic SHA-256 `3F383A40BD2C27BF024307A18C5F8EB2DDA9BE510BCE5B15002DA594146128CD`. `Shared MustOverride` and `Shared Overridable` interface members require `RuntimeCapability.VirtualStaticsInInterfaces`. An unsupported target reports BC37423 and does not emit. Plain Shared interface members and instance default interface members keep their existing contracts. The check uses the existing runtime-capability contract. It does not use a framework name or version. VB-030, VB-039, and VB-187 remain closed. This acceptance is not release acceptance and was not deployed. The record is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-STATIC-ABSTRACT-INTERFACE-RUNTIME-COMPATIBILITY-REPORT.md`.

## Current status — VB-039 closed

VB-039 is formally complete and closed within its approved scope. The formally accepted compiler implementation is `523baf520c35c532eb515d02a0ca2df0d5a4cc35`. Net10.0 Visual Basic SHA-256 `C17A2553AC98433C959444F09B153807E64CDE8611B3A61F77237CDC25051A44`. Netstandard2.0 Visual Basic SHA-256 `2EFED1828D74959CAA6E76E46679DF3DC7F8340556AF6E48AF5236048A4CA00F`. The approved scope is slices 9c, 9d, and 9e together with the accepted extension-member metadata architecture and the corrections accepted under VB-039. VB-030 and VB-187 remain closed. VB-107 and the existing VB-117 classification remain open and were not expanded. Generic extension-block declaration syntax was not started. Wave 37 was not started. This closure is not release acceptance. The sections below are historical and remain as written.

## Current status for named extension-property overload formal acceptance

The owner formally accepted the named extension-property overload correction on 2026-11-29T13:42:27Z. The accepted production implementation is `4d32834dbbac4459a650cc454037a2050c057120`. The accepted compiler is net10.0 `51739C3BCBC377CA0F342D54647E1CA31C0039A50AC88953357EF538A532B69D`. Equivalent properties across containing binders are BC30521, and that result is ratified. Extension methods still select the nearer equivalent method. VB-039 remains open. The detail is `docs/vbnext-named-extension-property-overload-correction.md`.

## Current status for named extension-property overload verification closeout

The closeout started from `9f46f09fbc8268823318206937c4b0c890b475d7`. Distinct containing binders select the applicable extension property. Equivalent properties across binders are ambiguous and match default lookup. Equivalent extension methods still select the nearer method. The candidate is not accepted. RED remains 19 failed and 12 passed. GREEN remains 31 passed. Release remains 468 passed, 0 failed, and 11 skipped. The accepted compiler remains `C91773DDC7A87242B132CFA229D57FD99C85185F38C800F05F445C635B3CCB68`. VB-039 remains open. The detail is `docs/vbnext-named-extension-property-overload-correction.md`.

## Current status for named extension-property overload correction — November 29, 2026

The correction is implemented in `4d32834dbbac4459a650cc454037a2050c057120`. Named extension-property lookup keeps the viable overload group. The accepted compiler is unchanged: `C91773DDC7A87242B132CFA229D57FD99C85185F38C800F05F445C635B3CCB68`. The candidate is not accepted. Release results are 468 passed, 0 failed, and 11 skipped. The detail is `docs/vbnext-named-extension-property-overload-correction.md`. VB-039 remains open.

## Current status for VB-187 — November 27, 2026

The status sections below are the November 3, 2026, record and are kept as written. They are not the current status of VB-187.

On November 27, 2026, at 7:22 PM (UTC-6), the owner formally accepted slice 172a and closed VB-187. Disposition B is accepted. The assessment commit is `907a6383a5aa259cf229d203bf7ded0d6a1f3585`. The existing corrections are accepted and were not replaced:

- VB-187a, invalid `Shared` in a `Module`: `24c4d6fb7ba1544ba9084b20af6383bcf95bdbb6`
- VB-187b, generic invocation generation: `05cd8208345f03a94ef10ae5c2b4091ad6479c63`

The November 3 statement that slice 172a is planned and not started, and that any fix needs a separate approval, is superseded for VB-187. Slice 171a (VB-186) was later committed as `c4ffca9d60c` and is Done; the "uncommitted" section below is the November 3 snapshot of that work. No further VB-187 implementation, test, or probe is required. The missing combined generic-method-in-a-`Module` test is optional and nonblocking. The historical 1,191-edit probe was not rerun. This note does not update unrelated features. The active repository is `D:\Development\VBNext\Repo` on `vbnext/main`. The working-rules path below is the November 3 path. The detail is `docs/vbnext-vb187-review.md`.

## Current status for the Introduce Parameter local-symbol correction — November 27, 2026

**Formally complete and closed — owner accepted.**

The owner formally accepted the shared local-symbol eligibility correction. `ShouldExpressionDisplayCodeActionAsync` uses `DescendantNodesAndSelf()`, so a selected local or range-variable identifier is examined by the existing `ILocalSymbol` and `IRangeVariableSymbol` rejection. No feature identifier, phase, slice, or wave was assigned. The detail is `docs/vbnext-introduce-parameter-foreach-review.md`.

The accepted results, not rerun for closure, are RED Visual Basic 13 discovered with 11 expected failures and 2 passes, RED C# 7 discovered with 5 expected failures and 2 passes, GREEN 13 and 7 passes, and Introduce Parameter suites of 69 and 82 passes. The 151 suite passes already include the focused tests. VB-187a and VB-187b coverage stayed passing. VB-030 and VB-187 remain closed.

A parameter or a field used as a loop control variable stays outside this closure. The preferred next step named at closure, a bounded assessment of those two cases, was not the assignment that followed. The November 3 "Next approved step" below is historical.

## Current status for cross-assembly extension metadata — November 28, 2026

**The VB-039 cross-assembly extension metadata emission correction and the required ExtensionMarkerAttribute contract correction are formally owner-accepted. VB-039 remains open.**

The owner accepted implementation `c9a6e26f4fe5fac8e104985069eb417a41c9827e` and verification closeout `05d3c91fbe647f2752f5f17433824b4f2e696b41`. Alternative A remains the approved architecture. Accepted results include the 14 matching accessor signatures, the unchanged caller output `!Hi2`, extension-method compatibility, the reflection-visible metadata change, abstract and sealed modules that contain extension properties, deterministic grouping names, class-receiver retargeting, authorized friend PE and metadata-only access, preserved nullable accessor metadata, reference assemblies, older-framework compilation, and 17.13 PE rejection. The separate regression runs were 274 passes, zero failures, and one skip.

Accepted limitations remain: previously emitted libraries need recompilation, the caller is a constructed C# fixture, retargeting coverage is the class receiver, the reduced nullable annotation is `None`, and exact 4.7 runtime execution was not established. Default PE `box(index)` and a second C# indexer in one grouping stay open.

Alternative B is formally accepted. An existing `ExtensionMarkerAttribute` that cannot supply the required string constructor reports BC35000 and emission fails, including metadata-only emission. A missing attribute still embeds. A valid definition is used and is not replaced. Accepted implementation `378bcaf0de8c35511aec76bf82d2b01835d2682b`. Accepted verification `f39746d45beb0e63ac004575d405fcb1645f3da1`. The accepted evidence is 3 failing-before tests and 8 passes, then 11 passes, and separate targeted runs of 258 passes, zero failures, and zero skips. Documented limitations include the unretested non-attribute shape, existing conflict resolution, no 4.7 CLR run, a net472 build without test execution, a representative metadata comparison, and no new standalone net11 runtime run. The detail is `docs/vbnext-extension-metadata-architecture.md`.

The CompilationReference language-version correction is formally accepted. Alternative A is permanent. `LookupForExtensionProperties` skips every extension-property candidate when the consumer language version is below `vbnext`. Explicit 17.13, default, and latest reject that binding through a compilation reference, an implementation reference, and a metadata-only reference. Explicit `vbnext` still binds. Default and latest stay on 17.13. The historical friend BC30389 stays out of the defect inventory. Implementation `ed1bf941010ae22278ad0c0e01f69e4fe7abaed1`. Verification `1ffbc4306e889463ba5b71c67ef96ce6e1675e34`. Accepted evidence is 5 failing-before tests and 4 passes, then 9 passes, and separate suites of 34, 37, and 8 passes. Those suites are 79 passes, zero failures, and zero skips. The nine focused tests are inside the 34. Accepted limitations are no 4.7 CLR run, a net472 build without test execution, no execution of metadata-only images, no Visual Studio session, a representative metadata comparison, and the unresolved reduced nullable annotation `None`. Default PE `box(index)`, a second parameterized property in one grouping, and remaining regression coverage stay open. The detail is `docs/vbnext-extension-compilationreference-assessment.md`.

## Current status for named extension-property overload authorization — November 29, 2026

The owner authorized a bounded correction in `LookupForExtensionProperties`: replace `MergePrioritized` with `MergeOverloadedOrPrioritized(..., checkIfCurrentHasOverloads:=False)`. Decisions A through F are recorded in `docs/vbnext-named-extension-property-overload-correction.md`. The correction is not implemented in this authorization. Formal acceptance of any resulting compiler is deferred. The Debug `ObsoleteState` candidate stays separate. VB-039 remains open.

## Current status for mixed-case extension property binding — November 29, 2026

The accepted production compiler reproduces the historical defect. `box.Item("abc")` selects the first declared property, `Item(Integer)`, converts the string, and throws `InvalidCastException`. `box("abc")` selects `ITEM(String)` and prints `abc`. The same selection occurs on the previous accepted compiler. Ordinary methods, parameterized properties, and extension methods select the String overload. Named extension-property lookup calls `LookupResult.MergePrioritized`, which keeps the first equally good symbol. Default extension-property lookup calls `MergeOverloadedOrPrioritized` and overload resolution then selects by argument type. Access spelling and Option Compare do not change the result. Declaration order does. The accepted grouping identities stay one family. C# `box[4]` and `box["abc"]` select the matching indexers when `Demo` is imported. No correction is implemented. The Debug `ObsoleteState` candidate was not investigated. VB-039 remains open. The evidence is outside the repository, under `D:\Development\VBNext\Evidence\LanguageCompletion\`.

## Current status for property-family grouping formal acceptance — November 29, 2026

**The owner formally accepted the permanent Variant B implementation on 2026-11-29 04:42:48 UTC. The accepted compiler is production candidate `C91773DDC7A87242B132CFA229D57FD99C85185F38C800F05F445C635B3CCB68`. VB-039 remains open. Wave 37 was not started.**

The production commit is `2fff8d0ffce454a2783618e100ca66e744b2c796`. The previous accepted compiler `B7C97C8A63993CC5312084B8FC1C9317399EC4ABD6B674382C662B23CA61F9B2` remains historical. Consolidated unique Release results are 437 passed, 0 failed, and 11 skipped. The Debug `ObsoleteState` assertion and the mixed-case `box.Item("abc")` candidate remain unresolved. The detail is `docs/vbnext-extension-property-family-grouping-acceptance.md`.

## Current status for property-family grouping acceptance closeout — November 28, 2026

This section is superseded as the current status by the formal acceptance section above. The closeout evidence is unchanged.

**The targeted acceptance closeout is published. All 95 implementation obligations are reconciled. Formal acceptance is pending. VB-039 remains open. Wave 37 was not started.**

The closeout did not change production source, permanent tests, or compiler artifacts. NullableAnalysisAttributeTests, which was outside the earlier 424, passed 13 on the Release candidate with `--no-build`. The unique total is 437 passed, 0 failed, and 11 skipped. Exact net47 compilation, the accepted companion C# compiler, reflection parameter metadata, zero-family and mixed-module determinism, and optional-argument setter binary replacement were executed where earlier evidence was not sufficient. The mixed-case binding defect remains separate. The Debug `ObsoleteState` assertion remains a separate candidate; a preserved raw baseline log was not found, so this closeout does not treat it as proven pre-existing. The detail is `docs/vbnext-extension-property-family-grouping-acceptance-closeout.md`.

## Current status for property-family grouping implementation — November 28, 2026

**Variant B is implemented inside `ExtensionGroupingBuilder.Build` and published. Formal acceptance is pending. VB-039 remains open. Wave 37 was not started.**

The production change is 39 insertions and 1 deletion in `Build`. Zero or one parameterized family keeps the receiver key. Two or more differently named families use a length-prefixed family key and `IdentifierComparison.ToLower`. The established `Box` fixture still emits `<G>$8D07098A8288F079` and `<M>$7F93D3209D6E48BB` when it has one parameterized family, and that image is byte-identical to the accepted compiler. `Item` and `At` become `<G>$3911407031E8B6B9` / `<M>$4805D0364C30A62B` and `<G>$D7E216227B50A201` / `<M>$73244CD89C36C983`. C# discovers both indexers. Identical signatures remain BC30521 and CS0021. `box[4]` selects `At` when `At(Integer)` competes with optional `Item`. Compiled consumers keep `get_Item` and `get_At` across producer replacement. The mixed-case named-call defect stays a separate open candidate. The candidate net10.0 compiler is SHA-256 `C91773DDC7A87242B132CFA229D57FD99C85185F38C800F05F445C635B3CCB68`. The accepted compiler designation is unchanged. The detail is `docs/vbnext-extension-property-family-grouping-implementation.md`.

## Current status for property-family multi-parameter interoperability — November 28, 2026

**Superseded as the current assignment by the property-family grouping implementation authorization above. The investigation evidence below is unchanged. Variant B was provisional when this section was written and is now the authorized production architecture. VB-039 remains open.**

The detail is [vbnext-extension-property-family-multiparameter-investigation.md](vbnext-extension-property-family-multiparameter-investigation.md). A sole optional indexer still prints `42` for `box[4]` and `43` for `box[4, 3]`. Adding a second property with the same parameter types makes both languages unable to choose: Visual Basic reports BC30521, and C# reports CS0021. Native C# rejects that pair with CS0111. The mixed-case `Item`/`ITEM` runtime exception remains an open candidate.

## Current status for property-family grouping — November 28, 2026

This section is superseded by the multi-parameter investigation above. **The separate property-family grouping proof is published. Variant B is the recommended architecture and is not approved. The experimental compiler is not the baseline. The grouping-parameter correction stays closed. VB-039 remains open. Wave 37 was not started.**

The proof emits one grouping per parameterized name when a module has two or more names. `Item` and `At` then both bind as C# indexers in either declaration order. Variant B keeps `<G>$8D07098A8288F079` when a receiver has only one parameterized family. Adding a second family changes that identity too. A multi-parameter C# indexer can still be CS0021. Compiled consumers call `get_Item` and `get_At`, and the executed producer replacements exited 0. The detail is `docs/vbnext-extension-property-family-grouping-proof.md`.

## Current status for DefaultMemberAttribute policy — November 28, 2026

This section is superseded by the property-family grouping proof above. **The policy assessment is published and is not an approved change. The recommendation is one grouping per parameterized property family. The emission proof is not authorized. The grouping-parameter correction stays closed. VB-039 remains open.**

The current compiler emits one `DefaultMemberAttribute` for the first indexed property. Fixtures that reverse `Item`, `At`, and `Cell` keep the VB result `40|abc|40|abc` and change which C# indexer compiles. Two modules already let `box[4]` print `40` and `box["abc"]` print `abc`. Same-name overloads of `Item` all work as C# indexers. The detail is `docs/vbnext-extension-default-member-policy-assessment.md`. Report `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-EXTENSION-DEFAULT-MEMBER-POLICY-ASSESSMENT-REPORT.md`, 11,033 bytes, SHA-256 `4B349523192243ADD5DA5A2B7997361430C36229AA0B99588EADDB23DB830C7B`. Wave 37 was not started.

## Current status for extension grouping parameter acceptance — November 28, 2026

This entry remains the record of the closed grouping-parameter correction. **The grouping-parameter metadata correction is formally owner-accepted within its approved scope. The private helper and wrapper are ratified for `15d7222575896117e1b11b675c648d6f672db515` only. `DefaultMemberAttribute` selection stays deferred. VB-039 remains open.**

Criterion 54 now passes. With `Imports Demo`, public named, default, omitted, and explicit access select the extension property and keep optional default 2 through the same compilation, `CompilationReference`, implementation PE, and metadata-only PE. Without `Imports`, `Item` is BC30456 and default access is BC30367. Friend access succeeds in the same assembly and in `FriendConsumer`, and `OtherConsumer` is rejected. Ordinary `Tag` and extension method `Word` are unchanged. Explicit 17.13, default, and latest stay on `VisualBasic17_13`. Both compilers print `42|47|42|44|word|tag`. Report `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-EXTENSION-GROUPING-PARAMETER-FINAL-ACCEPTANCE-REPORT.md`, 11,165 bytes, SHA-256 `97BB39B441F0EA70C4395273F8AEA6E781D6E58336FA0040B996779DC6B636D3`. Matrix `VBNEXT-EXTENSION-GROUPING-PARAMETER-FINAL-ACCEPTANCE-MATRIX.md`, 10,150 bytes, SHA-256 `70314B48D7E0EE869E91124B0DDAF108F7E00FD7FD9298310F90DE87694A367A`. The corrected net10.0 compiler `B7C97C8A63993CC5312084B8FC1C9317399EC4ABD6B674382C662B23CA61F9B2` is the accepted baseline. Wave 37 was not started.

## Current status for extension grouping parameter closeout — November 28, 2026

This entry is superseded by the acceptance section above. **The grouping-parameter closeout is complete and recommends formal acceptance, subject to the owner decisions in the closeout matrix. Formal acceptance is not recorded. The private wrapper is not ratified. `DefaultMemberAttribute` selection stays deferred. VB-039 remains open.**

The closeout did not change production source or permanent tests. `NeedsForwardedMetadata` and private `ExtensionGroupingForwardedParameterSymbol` exceed the original `CopyParameter` member boundary and stay in `ExtensionGroupingSymbols.vb`. Ordinary-index `CallerArgumentExpression("second")` maps implementation index 2 to grouping index 1. The receiver-name attribute is omitted and execution still prints `?`. The original BC30554 probe defined `Box` twice and fails on both preserved compilers. A CompilationReference retarget selects `RetargetingPropertySymbol` and Lib 1.0.1.0. The installed SDK consumer, loading the original producer bytes as `producer.dll`, printed `42|42|47|44`, exit 0. Explicit `box[4, 2]` already succeeds on the previous producer; CS0021 is the omitted `box[4]`. Report `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-EXTENSION-GROUPING-PARAMETER-CLOSEOUT-REPORT.md`, 16,717 bytes, SHA-256 `57A126CCDE6423A407816231858D3C83D0B6CDA14A46771821B4C11030948650`. Matrix `VBNEXT-EXTENSION-GROUPING-PARAMETER-CLOSEOUT-VERIFICATION-MATRIX.md`, 11,189 bytes, SHA-256 `4FA4C19152F1F3C99D4E26501EA5370B8C28B1F52147367AB3C0A8071AA595B5`. Owner decisions `VBNEXT-EXTENSION-GROUPING-PARAMETER-CLOSEOUT-OWNER-DECISION-MATRIX.md`, 5,015 bytes, SHA-256 `2AA30E471203178C4783FD4B4D4460253E9490385CED065EB8CD1BD32B844798`. Wave 37 was not started.

## Current status for extension grouping parameter metadata — November 28, 2026

This entry is superseded by the closeout section above. **Grouping-parameter forwarding is implemented and technically verified. It is not formally owner-accepted. `DefaultMemberAttribute` selection stays deferred. VB-039 remains open.**

Acceptance of the assessment is `5e7e7eac7faf2eaa11edff8fd911c0c166c3873d`. Production commit `15d7222575896117e1b11b675c648d6f672db515` changes `ExtensionGroupingMethodSymbol.CopyParameter` only. Net10.0 RED was 6 failed and 1 passed after the caller fixture used `TargetFramework.Net50`. GREEN was 7 passed. Unique regression total is 337 passed and 1 skipped (`Retarget_Events`). Corrected net10.0 compiler SHA-256 `B7C97C8A63993CC5312084B8FC1C9317399EC4ABD6B674382C662B23CA61F9B2`. VB runtime output is `42|47|43`. Companion C# output is `42|42|47|44`. The previous producer is CS0021 for that C# program. The report is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-EXTENSION-GROUPING-PARAMETER-CORRECTION-REPORT.md`, 6,424 bytes, SHA-256 `A0224CAD97AAC8A65D309D7CE46122BBA06028D635DB9E2D1FFF54A4C2E803F3`. Wave 37 was not started.

## Current status for extension grouping parameter authorization — November 28, 2026

This entry is superseded by the verification section above. **The owner accepts the multiple parameterized extension-property metadata assessment and authorizes grouping-parameter forwarding. The correction is not implemented or verified. `DefaultMemberAttribute` selection stays deferred. Earlier corrections stay accepted. VB-039 remains open.**

The authorized change is `ExtensionGroupingMethodSymbol.CopyParameter` only. It has not been written. Wave 37 was not started.

## Current status for parameterized extension-property metadata — November 28, 2026

This entry is superseded by the grouping-parameter authorization above. **The multiple parameterized extension-property metadata assessment is complete. No correction is approved or implemented. VB-039 remains open.**

Visual Basic reconstructs every parameterized property in a grouping. Equivalent default calls stay ambiguous. C# sees only the `DefaultMember` name: `box[4]` prints `I4`, and `box["ab"]` is CS0021 when that property is named `At`. Grouping parameters omit optional and default metadata that the implementation methods and the C# grouping declaration keep. The recommended correction is `ExtensionGroupingMethodSymbol.CopyParameter` forwarding. It awaits owner review. The report is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-EXTENSION-PARAMETERIZED-PROPERTY-METADATA-ASSESSMENT-REPORT.md`, 22,838 bytes, SHA-256 `02FADEBEA6995932A54531E482F6FAE21D51E16871E1C4AC72D07995C88C34F0`.

## Current status for optional extension-property index acceptance — November 28, 2026

This entry is superseded by the metadata assessment above. **The optional extension-property index correction is formally owner-accepted within its approved scope. VB-039 remains open.**

Implementation `c40d476e92cb60d8c46ff93d93cf9cd7d6803c38` remains the accepted production change. The parent verification commit is `3590250c9d507744d7e59f0276c5014b4849c5c5`. Confirmed RED is 11 failed and 5 passed, total 16. Final GREEN is 21 passed. The five tests without failing-before evidence are `OverloadDiagnostics`, `DefaultAndLatestStayLegacy`, `MetadataFlags`, `CSharpProducer`, and `CSharpConsumer`. New probes used the preserved compilers. Deterministic producer images match across the accepted and corrected compilers. The same-compilation evaluation trace is `Reg12|RIeg42|RVws71|RAes5|RegCes13|RXYZes9|PQSos9|RLMNes8|RBcaught|REFws23`. The grouping setter flag difference and the receiver-name caller-argument candidate remain open. The historical 407 tests were not rerun. The final report is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-EXTENSION-OPTIONAL-INDEXER-FINAL-ACCEPTANCE-REPORT.md`, 28,665 bytes, SHA-256 `65DBFFCB71F3E3488019D6B01181DC2B0BAB08BACAFA5880C903A6C7B3B16DFE`. The next assignment is the multiple parameterized property metadata interoperability assessment. It was not started.

## Current status for optional extension-property indexes — November 28, 2026

This entry is superseded by the acceptance section above. **The optional extension-property index correction is implemented and published. Formal correction acceptance remains pending. VB-039 remains open.**

The assessment acceptance above is retained. Implementation `c40d476e92cb60d8c46ff93d93cf9cd7d6803c38`, parent `1171d86f243cab205cd0a38f10ca74b41ee4e7e0`, delegates `IsCallerLineNumber`, `IsCallerMemberName`, `IsCallerFilePath`, and `CallerArgumentExpressionParameterIndex` to the original parameter. The permanent filter failed 11 and passed 5 before the edit, then passed 21. `ExtensionPropertyTests` passed 87. The other targeted suites are recorded in `docs/vbnext-extension-optional-indexer-assessment.md`. The corrected net10.0 compiler is SHA-256 `8A7B3E0A04C52781087C22AC1DBE718A8ACF40C40535D6EDCD6D660F31D3EDB6`. The corrected netstandard2.0 compiler is SHA-256 `390EE150E5DE17BE9A48B8BE32418976A6285CAE5968E123DF3359703AB21CB6`. The accepted write-only compilers were not overwritten. A reference to the extension receiver through `CallerArgumentExpression` still uses the declared default because property overload resolution does not supply the receiver expression. That behavior was not changed.

An omitted optional index throws `InvalidOperationException` from `SourcePropertyClonedParameterSymbolForAccessors.IsCallerLineNumber`. Explicit and named arguments bind. Ordinary optional properties bind, and a runtime control printed `74`. Read-only and read/write omitted calls throw on the pre-correction compiler too. The write-only omitted call compiled before the accepted correction only because its reduced parameter count was 0. That call now throws. The recommended correction delegates the four caller-info properties to the original parameter. The write-only correction stays accepted. The detail is `docs/vbnext-extension-optional-indexer-assessment.md`.

## Current status for default extension-indexer lookup — November 28, 2026

**The write-only reduced extension-property parameter correction is formally owner-accepted within its approved scope. The optional-index assessment above qualifies the omitted write-only call. VB-039 remains open.**

`9169ceff04eb7be5c0a7e96d459f2b01bb16d149` changes `ReducedExtensionPropertySymbol.Parameters` only. A getter still supplies the parameters. A write-only property uses the reduced setter parameters without the final value. Focused tests went from 13 failures and 6 passes to 19 passes. Extension properties passed 66, nullable emission 8, extension methods 37, property symbols 156, and retargeting 24 with one skip. Clean net47 compilation and .NET 11 execution succeeded. Producer bytes match the preserved compiler. The corrected net10.0 compiler is SHA-256 `D67A8236111EACEE7139268078519D84BF1F9B6B46DFCA237751355ECCF7FC5E`. The corrected netstandard2.0 compiler is SHA-256 `AC8A757FAE812C9F6CEF2AB942F35CC15F873269BC7A9FDAFA99FCB4DFF53B01`. A closeout found that structure extension assignment is the existing BC30068 value-receiver rule: read/write is BC30068 on both preserved compilers, and write-only was BC30057 before the correction. `Extension(ByRef ...)` is BC30651. An optional index reaches an existing unreachable path. The pre-correction compiler reports an empty parameter list and compiles that call. That path was not changed. The shared `DefaultMemberAttribute` grouping, the reduced annotation `None`, generic extension-block consumption, and mixed-module coverage stay open.

The pre-implementation record follows. `ReducedExtensionPropertySymbol.Parameters` returned an empty list when a write-only property had no getter. Named and default assignment report BC30057 on the same compilation, a compilation reference, implementation PE, metadata-only PE, and a retargeted compilation reference. Non-parameterized write-only properties, ordinary write-only properties, and read/write extension properties still bind. The detail is `docs/vbnext-extension-write-only-property-assessment.md`.

**The default extension-indexer lookup correction is formally owner-accepted within its approved scope. The assessment status is the paragraph above. VB-039 remains open.**

The implementation paragraph below is the implementation record. A closeout confirmed `RetargetingPropertySymbol` compilation-reference behavior, unchanged ordinary interface precedence, and identical same-compilation and PE evaluation output `REFGRIJWSKGLS3RXE`. The 47-test RED run was not repeated after two test-span corrections; the individual compiler failures and the adjusted retarget failure remain the failing-before evidence. The pre-correction netstandard2.0 binary was not preserved. The statement that the write-only assessment was not started is superseded by the status above. The detail is `docs/vbnext-extension-default-indexer-assessment.md`.

**The default extension-indexer lookup correction is implemented and verified. Formal acceptance is the paragraph above. VB-039 remains open.**

The assessment acceptance below remains the decision record. Implementation `8e81af6bf6d86f28e9c68cf1560306346854b19a` adds reconstructed PE properties to default collection, gates that lookup below `vbnext`, and calls it from interface lookup when no ordinary default member is found. `ExtensionPropertyTests` passed 47, nullable emission passed 8, extension methods passed 37, and property tests passed 156. Deterministic images are unchanged. The corrected net10.0 compiler is SHA-256 `F97EC8035E74A7C34791C10354DC6ABA86B8AE4E70B63A1F0FD098A39E405F2A`. The write-only parameter loss and the single-`DefaultMemberAttribute` candidate stay separate. The detail is `docs/vbnext-extension-default-indexer-assessment.md`.

**The default extension-indexer lookup assessment is formally accepted. Alternative A is permanently approved. The implementation status is the paragraph above. VB-039 remains open.**

The investigation record below is the pre-implementation behavior. Named PE access bound. Default `box(0)` through an implementation or metadata-only reference was BC30367 with no candidate. An interface variable was BC30547 even in the same compilation. A 17.13 compilation reference rejected the name and still bound `box(0)`. Those are the defects the implementation corrects. The write-only reduced-parameter loss stays separate. The detail is `docs/vbnext-extension-default-indexer-assessment.md`.

The verification closeout section below is the verification record. Its statement that formal acceptance was withheld is superseded by this acceptance. The November 27 section remains the implementation record.

## Verification closeout for cross-assembly extension metadata — November 28, 2026

**Verification record. Formal acceptance is recorded in the current status section above.**

The retained pre-implementation compiler and the published compiler were compared. Fourteen static-accessor signature blobs match. An unchanged C# caller printed `!Hi2` against both producers. Modules that contain an extension property are abstract and sealed. Ordinary modules stay sealed. Accessor nullable annotations match, and the reduced public annotation remains `None`. A present `ExtensionMarkerAttribute` with an unusable constructor was omitted, while C# reports CS0656 and does not emit. That omission is the defect Alternative B now authorizes correcting.

## Implementation record for cross-assembly extension metadata — November 27, 2026

**Implementation record. Formal acceptance is recorded in the current status section above.**

The owner accepted the architecture assessment and approved Alternative A under existing VB-039. The implemented compiler emits grouping and marker metadata, a type-level `ExtensionAttribute` for a property-only module, `ExtensionMarkerAttribute` by the existing contract, and `DefaultMemberAttribute` for a parameterized extension property. The module property that included the receiver is no longer emitted. Static accessors stay. No new identifier, phase, slice, or wave was assigned. VB-039 is not closed.

Named VB and C# consumption succeed, including C# `receiver[index]`, a metadata-only reference assembly, net47 compilation, a valid .NET Standard 2.0 reference set, and net11 runtime. `box(index)` through a metadata reference remains BC30367. A `CompilationReference` still binds on 17.13, default, and latest, and a metadata reference on those versions does not. Previously emitted libraries need recompilation. The detail is `docs/vbnext-extension-metadata-architecture.md`. VB-030, VB-187, and the Introduce Parameter closure stay closed.

## Current status for the C# 15 and .NET 11 verification — November 27, 2026

**Executable compatibility verification complete — pending owner implementation decisions.**

The owner accepted the static assessment and authorized bounded executable verification. The detail added to the assessment is section 21 of `docs/vbnext-csharp15-dotnet11-assessment.md`. Production implementation, permanent tests, new syntax, feature identifiers, phases, slices, and Wave 37 remain unauthorized. VB-030, VB-187, and the Introduce Parameter local-symbol closure remain closed.

Ordinary union construction and `Value` run on 17.13, default, latest, and vbnext. VB `IsUnion` stays false. Implicit and explicit union conversions and `Select Case` on the union are BC30311. Prohibited closed inheritance is BC37319 on 17.13, default, latest, and vbnext; permitted descendants run. Named C# extension members run on vbnext and are BC30456 on 17.13. Default extension access is BC30367 or BC30547. VB extension properties that work in one compilation are BC30456 from another assembly, including a non-indexed property, and C# does not bind them. Plain Shared interface members run against net11, net472, and net48 references; the net472 output ran on CLR 4.8. `Shared MustOverride` compiled against net472 and is static abstract, which C# rejects with CS8919. Nearest `Exit` and `Continue` behave as today's language. Partial default properties, index-from-end, expression-tree optional arguments, and an async entry point ran. net47 reference assemblies are not installed. Exact 4.7 runtime execution was not established.

The cross-assembly extension sentences in this November 27 section are the record from before the VB-039 emission correction. The November 28 closeout section is the current extension-metadata status. Default lookup for C# extension indexers is separate. Native unions and named `Exit`/`Continue` stay unapproved design candidates. The IDE candidates listed in the static section below were not investigated.

## Static assessment record for C# 15 and .NET 11 — November 27, 2026

**Static assessment complete — pending owner review and executable verification authorization.**

The paragraph above is the historical status of the static assessment. Executable verification was later authorized and is the current status section.

The owner authorized a documentation-only assessment of released C# 15 and the .NET 11 ecosystem. The detail is `docs/vbnext-csharp15-dotnet11-assessment.md`. No compiler source, test source, build, restore, executable probe, SDK installation, upstream merge, feature identifier, phase, slice, or wave was authorized or started. Wave 37 was not opened. VB-030, VB-187, and the Introduce Parameter local-symbol closure remain closed.

The six released C# 15 capabilities are union types, closed hierarchies, extension indexers, collection expression arguments, non-virtual static interface members on older runtimes, and labeled `break` and `continue`. Memory safety remains preview. This fork already contains the C# compiler implementation of those capabilities through the upstream merge `531d72d81e28e39628164102bd173f5b3afaf0a1` of `e4e2833be7abbc54776788ca35d5c4d2697b0261`. Visual Basic does not recognize union or closed metadata. C# extension indexers are not bound as default properties. Non-virtual static interface members are a VB-110 behavior whose older-runtime claim is source-supported and not freshly executed. Native syntax remains unapproved.

The remaining IDE candidates stay separate: a parameter or a field used as a loop control variable, mutation and expression relocation, unqualified call-site expressions, anonymous types or delegates typed as `Object`, global-qualified tuple conversion, Introduce Variable all-occurrences, Wave 34 Edit and Continue rows 4 and 5, and VB-175. Their deferral is not resolution.

## What Vb.Next is

A community fork of `dotnet/roslyn` that extends Visual Basic. The language version `vbnext` gates every new form; `default` and `latest` stay Visual Basic 17.13.

- Mission, Direction, and rules for proposals: `docs/vbnext-mission.md`. Classify every proposal; keep the boundary between language and framework API; a probe finds candidates but does not justify them.
- Language version policy: `docs/vbnext-language-version.md`.
- Roadmap and history: `docs/vbnext-roadmap.md`, `docs/vbnext-phases.md` (every phase and slice, and the "What starts now" paragraph at the end).
- Feature list, with ids `VB-nnn`, classifications, wave orders, upstream defects, and parked items: `docs/vbnext-missing-features.md`.
- Per-feature syntax notes and reviews: `docs/vbnext-vbNNN-syntax.md`, `docs/vbnext-vbNNN-review.md`.
- Toolset, sample, and Visual Studio deploy: `docs/vbnext-toolset.md`.
- Validation at the end of waves 34 and 35: `docs/vbnext-wave34-validation.md`, `docs/vbnext-wave35-validation.md`.
- Last drift review: `docs/vbnext-drift-review-wave33.md`.

## Release priorities

1. **Desktop and server applications first.** The next major objective is a usable Vb.Next desktop and server preview: the compiler, the language service, the debugger's expression evaluator, and the sample working together in Visual Studio, not more features.
2. VB Razor and VBHTML on the web, and VB MAUI and XAML, are later milestones. The Direction keeps them; the wave 33 drift review left the decision on them open.
3. Do not add new language features, new syntax, or new roadmap waves without the project owner's explicit decision.

## Architecture in brief

Vb.Next changes live in the Visual Basic compiler and the Visual Basic IDE layers of Roslyn, with a few shared files where a Visual Basic form needed a hook.

| Area | Paths |
| --- | --- |
| Syntax and parser | `src/Compilers/VisualBasic/Portable/Syntax/Syntax.xml`, `SyntaxKind.vb`, `src/Compilers/VisualBasic/Portable/Parser/` |
| Binding and semantic model | `src/Compilers/VisualBasic/Portable/Binding/`, `.../Compilation/` |
| Lowering and emit | `src/Compilers/VisualBasic/Portable/Lowering/`, `.../CodeGen/` |
| Flow analysis | `src/Compilers/VisualBasic/Portable/Analysis/FlowAnalysis/` |
| Operations (IOperation) | `src/Compilers/VisualBasic/Portable/Operations/` |
| Diagnostics and resources | `src/Compilers/VisualBasic/Portable/Errors/Errors.vb`, `VBResources.resx` |
| IDE features | `src/Features/VisualBasic/Portable/`, `src/Workspaces/VisualBasic/Portable/`, `src/Workspaces/SharedUtilitiesAndExtensions/**/VisualBasic/` |
| Debugger expression evaluator | `src/ExpressionEvaluator/` |
| Sample | `vbnext/samples/HelloVbNext/` (one module per wave, run from `Program.vb`) |
| Toolset | `vbnext/VbNext.Toolset.props`, `vbnext/Start-VbNextVisualStudio.ps1` |

Design decisions that later work must respect:

- Keyword forms over symbolic ones; XML literals stay in scope. The pattern surface is frozen (`docs/vbnext-vb180-review.md`): a new pattern form needs a proposal that weighs that review.
- Upstream Visual Basic defects are recorded apart from Vb.Next follow-ups (the upstream lists in `docs/vbnext-missing-features.md`). Fixing one is a separate decision.
- Shared code that C# also uses changes only through a narrow hook whose default keeps C# behavior, and the C# tests that cover it are run.

## Status

### Completed and committed

- Waves 1 to 35, as `docs/vbnext-phases.md` records. Wave 35 ended with `docs/vbnext-wave35-validation.md` (commit `4fd6c2042fc`).
- Wave 36 plan (`98395d5fef3`): phases 170 to 172.
- Slice 170a (`7b5bb0cbd81`): `docs/vbnext-vb185-review.md`, the cause of VB-185.
- Slice 170b (`8f72387ee0f`, HEAD): the fix for VB-185. Names in the receiver or the operand of `^n` and `a..b`, as in `Make()(^3)`, now have the symbol and type they have without the index, in the semantic model, rename, find references, go to definition, quick info, and the refactorings. Also a null check in `IsImplicitlyCallable`. Its suites passed before the commit.

### Uncommitted and unverified: slice 171a in progress

The working tree holds an implementation of slice 171a (VB-186) that is **not committed, not reviewed, and not yet tested**, and whose docs rows still say Open:

- `src/Features/Core/Portable/IntroduceParameter/AbstractIntroduceParameterCodeRefactoringProvider.cs`: a virtual `IsValidLanguageSpecificExpression` hook, default `True`.
- `src/Features/VisualBasic/Portable/IntroduceParameter/VisualBasicIntroduceParameterCodeRefactoringProvider.vb`: withholds introduce parameter on an expression that holds or is the test of a `TypeOf ... Into`.
- `src/Features/VisualBasicTest/VbNextRefactorings/VbNextRefactoringTests.vb`: tests for it.

Approval is needed before finishing, testing, or committing it.

### Planned, not started

- Slice 172a (VB-187): an assessment, no code, of the upstream defect where introduce parameter adds `Shared` in a `Module` and drops a generic method's type parameters. Any fix needs a separate approval.

### Not planned; separate decisions

- The other upstream defects (U2 to U5 of the wave 36 assessment), listed under "Not part of wave 36" in `docs/vbnext-missing-features.md`.
- The VB Razor, VBHTML, and MAUI stacks; new syntax.

### Known blockers

- **Edit and Continue in Visual Studio** is unvalidated: rows 4 and 5 of `docs/vbnext-wave34-validation.md` stay Pending. Visual Studio 2026 Insiders (HotReload.Components 18.12.29) lacks a type that upstream Roslyn's Hot Reload loader needs, so it loads no Hot Reload language service from this repo. Rerun those rows after a Visual Studio update.
- Introduce variable is not offered on the operand of `^n` or `a..b`, as on any unary operand (`docs/vbnext-phases.md`, slice 170b). Not a defect of the fix; recorded.

## Next approved step

None is approved. Slice 171a is the next slice of the plan, and work on it exists uncommitted; the project owner decides whether to review, test, and commit it, or set it aside. Do not start 172a, another wave, or new implementation without that decision.

## Working rules

- Use the repo at `C:\VB.Net Programs\VB.Next`, branch `vbnext/main`. Do not push without approval; commit only when asked.
- Each slice: implement, run its tests and the suites, update the slice row in `docs/vbnext-phases.md`, the "What starts now" paragraph, and the row in `docs/vbnext-missing-features.md`, then commit when approved.
- Do not invent spellings; take semantic choices to the project owner.
- Do not edit files while a deploy or a long build runs.
- The Grep tool fails on this path; use `rg` through the shell. `rg` skips `artifacts/` (git-ignored) unless given `--no-ignore`.
- Preserve the files' encoding; some have a UTF-8 BOM and some do not.

### Files not to modify without authorization

- **Never stage or commit** the three modified Razor test files under `src/Razor/` (paths too long for Git on this machine; their changes are unrelated). Do not restore them either.
- Do not commit `ExpressionLambdaRewriter.vb`. Do not mass-restore files that Git marks assume-unchanged.
- Do not change `Syntax.xml`, `SyntaxKind.vb`, the parser, `Errors.vb`, `VBResources.resx`, or the public API lists without an approved syntax or diagnostic change.
- Do not change git config, commit secrets, or hand-write `Co-authored-by` lines.

## Build and test

The SDK is in `%LOCALAPPDATA%\dotnet-vbnext`.

```powershell
$env:DOTNET_INSTALL_DIR = "$env:LOCALAPPDATA\dotnet-vbnext"
$env:ROSLYN_TEST_IOPERATION = "true"
$dotnet = "$env:DOTNET_INSTALL_DIR\dotnet.exe"
cmd /c "`"$dotnet`" test <project> -f net472 -m:1 -p:UseSharedCompilation=false --blame-hang-timeout 5m [--filter `"FullyQualifiedName~Name`"] > artifacts\harden\<log> 2>&1"
```

The seven suites (projects under these folders): `src/Compilers/VisualBasic/Test/Syntax`, `.../Semantic`, `.../Symbol`, `.../Emit`, `src/Features/VisualBasicTest`, `src/EditorFeatures/VisualBasicTest`, `src/Workspaces/VisualBasicTest`. Counts at slice 170b: Syntax 4,196; Semantic 5,611; Symbol 3,398; Emit 4,961; Features 4,178; EditorFeatures 8,874; Workspaces 507. The compiler suites also run on `-f net10.0`. When shared C# code changes, also run the relevant tests in `src/Workspaces/CSharpTest`, `src/Features/CSharpTest`, and `src/EditorFeatures/Test2` (rename, find references, go to definition).

Tests that need `System.Index` use `CommonReferencesNet9` (Features, EditorFeatures2) or `CommonReferencesNet6` (VB EditorFeatures).

Sample: `dotnet run --project vbnext\samples\HelloVbNext\HelloVbNext.vbproj`. It uses `artifacts\bin\vbc\Release\net472`; rebuild `src\Compilers\VisualBasic\vbc\AnyCpu\vbc.csproj` in Release after compiler changes.

Visual Studio: deploy the four extensions and start the experimental instance as `docs/vbnext-toolset.md` describes (the `RoslynDev` hive of Visual Studio 2026 Insiders, `18.0_e34b10deRoslynDev`).

The code fix and refactoring probe of VB-179 is `artifacts/probe164/VbNextCodeActionProbe.vb`; copy it into `src/Features/VisualBasicTest` to run it, and remove it afterwards. Its last report is `artifacts/probe35/report-wave35.txt`.
