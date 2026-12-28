# Vb.Next release plan

A plan for distributing Vb.Next to other developers. It is a plan for this independent fork, which is not affiliated with, endorsed by, or supported by Microsoft. Written on November 3, 2026, at `vbnext/main` commit `c4ffca9d60c`, when the project moved from feature work to release preparation. The November 3 draft said that nothing was implemented and that the first NuGet package would be `1.0.0-beta.1`. That draft remains below. This status supersedes it where they disagree.

No language feature, syntax, or development wave is added by this plan. The language surface is the one [vbnext-missing-features.md](vbnext-missing-features.md) records. Under [vbnext-mission.md](vbnext-mission.md#completion-status), no feature is yet "Documented and released." A compiler preview is not that status, and it is not a complete Visual Studio product.

## Current status — December 28, 2026

This dated section is the current project status. The dated sections below, including "Current status — November 30, 2026" and the desktop validation status "As of November 13, 2026", are historical records and are preserved as written.

- Preview 5 (`1.0.0-preview.5`, internal VSIX version `1.0.0.5`) was published on December 25, 2026, at 19:05:12 CST, as a GitHub prerelease. The annotated tag `vbnext-v1.0.0-preview.5` points at `e7ed0fa1769832342914b73d4d5f546bf74b8c55`. A1–A7 are formally closed, and every recorded qualification is retained: the candidate-specific Preview 5 P1 owner exception on `e7ed0fa1769832342914b73d4d5f546bf74b8c55` (33,128 passed, 2 failed, 298 skipped, 33,428 total; the two failures are not passes), the seven A5 scope exclusions, Finding 1, `F57-P1`, `F30-K1`, and the servicing-update host qualification (`18.13.0` to `18.13.2`, with minor-version updates unverified). These qualified results are not unconditional passes. See [vbnext-preview5-release-notes.md](vbnext-preview5-release-notes.md).
- GitHub Releases and NuGet.org are the approved official distribution channels. Visual Studio Marketplace publication remains deferred (Option C, December 26, 2026) and is not a mandatory RC1 or Stable release gate unless subsequently approved. Stable signing under decision D7 remains open.
- The RC1 product version `1.0.0-rc.1` and the corresponding VSIX version `1.0.0.9001` are approved, under the permanent VSIX revision scheme recorded in [vbnext-versioning-policy.md](vbnext-versioning-policy.md). The Stable product version `1.0.0` and Stable VSIX version `1.0.0.10000` remain proposed; owner approval is outstanding. The formal language-generation versioning review remains outstanding.
- RC1-D1 is complete at `29285b32b8442cca1edb9a69ac8824ef57b1b84f`, and the focused P1 failures are resolved. The Preview 5 P1 exception remains historical and does not transfer to RC1 or Stable. Formal C3 acceptance remains open: C3 requires the seven suites on `net472`, the compiler suites on `net10.0`, and the sample to pass at the RC commit, and that acceptance has not been given.
- DS-1 is a mandatory RC1 publication gate. `System.Text.Json` 10.0.10 is affected by `GHSA-jhxf-6qff-p2jg` and `GHSA-mr7c-36pq-2g89`. It is present in distributed Visual Studio components (three copies in the Preview 5 Visual Studio bundle) and is absent from the compiler ZIP and the NuGet `.nupkg`. No dependency upgrade is authorized by this record.
- The supported-host manifest discrepancy is a pending RC1 packaging-metadata correction. The frozen Preview 5 `bundle-manifest.json` field `supportedHostConfigurations` lists only `18.13.12503.80`, while `VbNext.Installer.Common.ps1` and the Preview 5 release notes list both `18.13.12503.80` and `18.13.12514.329`. The manifest field is descriptive. The frozen Preview 5 artifacts are not modified by this record.
- Desktop validation: the November 13, 2026 desktop status below predates the later qualified closeouts of November 24 and 25, 2026. The dated reconciliation in [vbnext-desktop-validation.md](vbnext-desktop-validation.md) records those closeouts with their qualifications. It does not expand supported-platform claims, and VB.Next 1.0 desktop release signoff is not declared.
- Razor/VBHTML and MAUI are post-1.0 roadmap items.

## Current status — November 30, 2026

The owner accepted the historical assessment at `c7d1c76b782a4dce62e1f4596d02ef2bd3cb6307`. The record is `D:\Development\VBNext\Evidence\ReleaseEngineering\VBNEXT-HISTORICAL-RELEASE-RECOVERY-VSIX-ASSESSMENT-AND-ROADMAP-RECONCILIATION-REPORT.md`, 14,377 bytes, SHA-256 `75585FE366DF1A817BAFC61FFBCA3285C738972F0CF9BE695676C962991E6B0F`. Version rules are in [vbnext-versioning-policy.md](vbnext-versioning-policy.md). Preview 3 preparation is in [vbnext-preview3-construction.md](vbnext-preview3-construction.md).

The approved desktop language implementation, including VB-117, is complete and frozen at implementation `d45ed475fb3`. That is a language milestone. It is not product readiness and it is not 1.0.

Public releases already exist. None of them contains the accepted compiler.

| Release | When (UTC) | Commit | Identity |
| --- | --- | --- | --- |
| GitHub pre-release `1.0.0-preview.1`, tag `vbnext-v1.0.0-preview.1` | 2026-11-04 | `e5afdaecd0eadab48d93eeb23c9ce3d0bf7f4dd2` | Downloaded ZIP SHA-256 `9D1E7297AF844111F91D9C61E345ADC38E2683A31510DFBAA54CD10BDDF9CA84` |
| NuGet `VbNext.Compilers.Toolset` `1.0.0-preview.2-rc.2` | 2026-11-13 21:10:32 | `101f42ec0399bd5a94e563afad33528c558c4180` | Visual Basic SHA-256 `83F1B3C3FC368B40A7F0D745151DF4BB96A480D5DD4EFC9DB0F8A0296D896054` |
| NuGet `VbNext.Compilers.Toolset` `1.0.0-preview.2` | 2026-11-19 14:31:28 | `ee01c107231b49b791a40678bc67fb9d0d7fbc05` | Visual Basic SHA-256 `D8F6640B1B5CFC11703DAED9FA9B7E9B7B341379139115C1A2C8A9EBD5E7EFFE` |

The November 30 engineering ZIP is an internal artifact, not another public Preview 1. It is `VbNext-1.0.0-preview.1-win-net472.zip`, 9,978,383 bytes, SHA-256 `A74D5E4C0C0FC4C56D201AE963AF11CE2E15FC67220E5E733950606F32AC5773`. Its compiler informational version is `1.0.0-preview.1+ca782c5ee5993e6e03348cfe5c847d846a9e1fd3`. Its Visual Basic assembly is SHA-256 `25D7D233B51DC8159C7AF03246F646BF76D84D7E6C8ACF988884E2DF4CB508AA`. Do not upload it over the November 4 release, and do not rename it. The version string collides with the public Preview 1.

The next public version is `1.0.0-preview.3`. The version-aligned compiler was constructed at `05004873e854b2a09a7ed379a321a1c861cd8084`. Its informational version is `1.0.0-preview.3+05004873e854b2a09a7ed379a321a1c861cd8084`. The seven Release `net472` suites at that commit match the accepted P1 counts: 32,449 passed, 0 failed, 290 skipped, 32,739 results. The ZIP and `VbNext.Compilers.Toolset` nupkg were built from that compiler at packaging-input commit `6c503a14abcc209c793b5476294e1bd501c94373`. Development-machine distribution checks passed. P5 is formally accepted from clean-machine run `20261201-055836`: 40 passed, 0 failed, 0 blocked, and 6 not applicable. The annotated tag `vbnext-v1.0.0-preview.3` points at publication commit `25469cfc69718129514c605d1c6b26a9449a82f6`. The GitHub pre-release is https://github.com/Dark-MatterSoftware/roslyn/releases/tag/vbnext-v1.0.0-preview.3. The package page is https://www.nuget.org/packages/VbNext.Compilers.Toolset/1.0.0-preview.3. P3 is accepted. The downloaded ZIP matches the frozen ZIP. NuGet.org repository signing changes the outer package hash and leaves the 47 compiler files unchanged. Assembly version `42.42.42.42` and public key token `31BF3856AD364E35` stay as they are.

Preview 4 (`1.0.0-preview.4`) is a corrective preview for the two published Preview 3 stack-overflow defects, constructed and packaged from `1654e94a2d56cba858ded683ee8f2e944540c11f` with the record equality correction `95164405f72` found during unpublished preparation. It passed the clean-machine check on December 8, 2026 and was published as a prerelease the same day: annotated tag `vbnext-v1.0.0-preview.4` (object `5b76d93ef943fce61f5f89ce753a5d317772f85b`) on the documentation-only publication commit `49058b0f84baca446f72154c9b19a0f9b9324528`, GitHub release https://github.com/Dark-MatterSoftware/roslyn/releases/tag/vbnext-v1.0.0-preview.4, and NuGet.org https://www.nuget.org/packages/VbNext.Compilers.Toolset/1.0.0-preview.4. Preview 4 publication is formally closed. See [vbnext-preview4-verification.md](vbnext-preview4-verification.md).

P1 at `b64b4bc58da8c15bc3a43159bf43fdaf0f5289ec` remains the accepted suite result for the implementation it covered: 32,449 passed, 0 failed, 290 skipped, 32,739 results. A new compiler binary needs its own acceptance. P5 is formally accepted for those exact bytes from clean-machine run `20261201-055836`. The November 4 clean-machine pass does not satisfy it. P3 remains mandatory after publication: the SHA-256 on the release page must match the ZIP downloaded from that page. Neither gate is waived.

NuGet distribution is the existing `VbNext.Compilers.Toolset` package, not unstarted Beta 1 work. A custom SDK is not required. Visual Studio integration is the existing experimental RoslynDev track. IDE-1, including IDE-1a, IDE-1b, and IDE-1c, is formally owner-accepted and closed. Classification, completion, Quick Info, and Go To Definition were observed. Live 17.13 `Into` reports `BC36716`. The experimental targets put `Nullable` on the design-time command line, and the live editor agrees with the build: `String?` is accepted and an unguarded use reports `BC42512`. IDE-2 is not formally closed. The supported launcher and the guarded RoslynDev deployment script are published. Extract Method keeps nullable reference annotations for statement selections. IDE-2E engineering is owner-accepted; IDE-2 itself is not formally accepted. IDE-2F (`d1d4e86f75b`) made the Visual Basic public conversion and lookup entry points accept the public nullable type projections returned by `GetTypeInfo`: expression-selection Extract Method no longer throws in nullable-enabled projects, and member completion on a projected receiver is no longer empty. IDE-2G is owner-accepted and closed. IDE-2I (`236d2053a9f`) gives a tuple literal's natural type the declared annotation of each local or parameter element, as [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md) records, so an extracted tuple literal with a nullable reference element now keeps `?` in its return type; flow-state refinement of tuple elements stays deferred. VB.Next 1.0 is the planned product release and 18.0 the proposed community language generation; `vbnext` stays the opt-in and `default` and `latest` stay `17.13` ([vbnext-versioning-policy.md](vbnext-versioning-policy.md)). Preview 3 has a known issue, [issue #1](https://github.com/Dark-MatterSoftware/roslyn/issues/1): with `vbnext` and nullable warnings enabled, its compiler can overflow the stack on an explicit instance constructor with an instance `As New` initializer. That includes the generated `My` namespace (`MyType` other than Empty) and ordinary code in SDK-style projects. IDE-2H (`ba022a13f21`) corrects it on `vbnext/main`; the correction is not in a published build. A corrective Preview 4 is planned and not constructed. On December 1, 2026, the owner formally accepted IDE-2H and IDE-2I. The owner also accepted the Visual Basic 17.13 tuple naming that Extract Method writes for a nested result, `As ((Integer, name As String?), Integer)`; the earlier draft `As (Outer As (Integer, String?), Count As Integer)` is not the requirement. IDE-2K.1 (`78a3c1ef0db`) corrects the nullable contracts of the generated `My` namespace, as [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md) records, so Windows Forms `My` no longer reports a `BC42510` without a source location and Web `My` no longer reports `BC42511`. IDE-2K also investigated four compiler observations: a constructor `BC42517` after an instance method call (the WPF case), an intermittent `BC42511` under concurrent compilation, `IncludeNullability` for tuple element annotations, and annotation of a shared tuple definition. Each is a demonstrated defect. On December 2, 2026, the owner accepted and closed IDE-2K.1, accepted the WPF `BC42517` as the approved LC-1F.4 conservative constructor-analysis limitation with documented workarounds, reopened residual risk C, and selected Preview 4 scope Option C: correct the tuple ownership, tuple `IncludeNullability`, and concurrency defects before a corrective Preview 4 is constructed. IDE-2L.1 (`ef570d46222`) keeps identity tuple annotations on the tuple that owns them, and IDE-2L.2 (`ba37e930b3e`) makes `IncludeNullability` compare tuple element annotations, as [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md) records. The concurrent `BC42511` has an established cause and a proposed correction; it is not corrected, and the correction awaits owner review. On December 2, 2026, the owner formally accepted IDE-2L.1 (`ef570d46222`) and IDE-2L.2 (`ba37e930b3e`) within their bounded scopes and accepted the established K.3 root cause. IDE-2M then corrected the concurrency defects (`45eac038e04`, `7f703323e5a`, `7ae85ad8998`) and the tuple substitution gap (`793160ad321`), as [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md) records; residual risk C is technically corrected and owner closure is pending, and annotation of a shared generic definition awaits an owner decision. On December 2, 2026, by IDE-2N, the owner formally accepted those corrections, closed residual risk C within its demonstrated scope, and required the shared generic definition defect to be corrected before Preview 4; that correction and the IDE-2M.1b proof cost remain open. IDE-2N.3 (`a186bc52b06`) keeps an interrupted nullable body proof out of the shared proof cache. On December 2, 2026, by IDE-2O, the owner formally accepted IDE-2N.3 and authorized the remaining corrections. IDE-2O.1 (`a08832fda4a`) gives annotated identity uses of a generic name their own per-use owners, so the shared generic definition is no longer written. IDE-2O.2 (`292e6e22007`) computes nullable body proofs per call-graph component to a fixed point without recursion along call chains, which corrects the proof recursion stack overflow and the IDE-2M.1b proof cost for the measured rings. IDE-2O.3 (`e4556fc8d49`, `ca3acc62db6`) makes `?` an annotation in array-creation element types, object-creation type arguments, and `CType`, `DirectCast` and `TryCast` targets. Owner acceptance of IDE-2O is pending. The published Preview 3 compiler has the proof recursion depth defect, and a proposed known-issue addition awaits owner review. The record is the IDE-2O section of [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md). On December 2, 2026, by IDE-2P, the owner formally accepted IDE-2O.1 through IDE-2O.6 within their stated scopes and closed IDE-2M.3, the IDE-2M.1b performance obligation and the deep body-proof stack overflow within their demonstrated scopes. IDE-2P generates nullable array types in Extract Method (`7d60a7b7e1f`), makes a successful array creation `NotNull` (`34a713562cb`), keeps the top-level `?` of generated array parameters (`7d60a7b7e1f`), and parses `?` on an array type before a declaration initializer (`16fa79ff2a0`). The Preview 3 known-issue notice for the proof recursion stack overflow is published. The record is the IDE-2P section of [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md). On December 2, 2026, by t455u, the owner formally accepted the IDE-2P corrections and the owner-supervised Visual Studio session (12 of 12 stages passed within their documented evidence scope) and closed IDE-2 within its approved scope. This supersedes the earlier statements that IDE-2 remains open. The five preserved limitations and every earlier accepted limitation stay in force. The next authorized planning boundary is Preview 4 corrective release preparation, subject to a separate owner authorization; Preview 4 is not constructed, packaged or published, and IDE-3 is not started. The record is the IDE-2 formal closure section of [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md#ide-2-formal-closure-t455u). Preview 4 is not constructed. IDE-2 remains open. The published Preview 3 package does not forward a property-only `Nullable` setting during an ordinary SDK build; a compiler response file remains the supported way to enable it in that package. The experimental targets are not a change to the published package. Historical designer and debugging evidence used the older compiler. A public VSIX is not complete.

## 1. Release strategy

| Release | What ships | Purpose | Status |
| --- | --- | --- | --- |
| 1.0.0-preview.1 | A Windows ZIP of an older compiler | First public compiler preview | Published on GitHub, 2026-11-04. Decision D15. |
| 1.0.0-preview.2-rc.2 and 1.0.0-preview.2 | NuGet `VbNext.Compilers.Toolset` | Project-local install and removal | Published 2026-11-13 and 2026-11-19. The package id in the November 3 draft was `VbNext.Compiler.Toolset`; the published id has the plural `Compilers`. |
| Engineering ZIP named 1.0.0-preview.1 | The accepted path-clean compiler | Development-machine verification | Internal. Not a second public Preview 1. |
| 1.0.0-preview.3 | One new compiler, in both the ZIP and the NuGet package | Next public compiler preview | Packaged from construction commit `05004873e854b2a09a7ed379a321a1c861cd8084` and packaging-input commit `6c503a14abcc209c793b5476294e1bd501c94373`. P5 is accepted from clean-machine run `20261201-055836`. Published. Tag `vbnext-v1.0.0-preview.3` points at `25469cfc69718129514c605d1c6b26a9449a82f6`. P3 is accepted. |
| 1.0.0-preview.4 | One corrective compiler, in both the ZIP and the NuGet package | Corrects both published Preview 3 stack-overflow defects | Constructed and packaged from `1654e94a2d56cba858ded683ee8f2e944540c11f`. Clean-machine check passed (run `20261208-134804`). Matrix 52 PASS, 0 FAIL, 0 PENDING, 4 NOT APPLICABLE. Published December 8, 2026. Tag `vbnext-v1.0.0-preview.4` (object `5b76d93ef943fce61f5f89ce753a5d317772f85b`) points at `49058b0f84baca446f72154c9b19a0f9b9324528`. NuGet.org repository signature verified; public restore passed. Formally closed. See [vbnext-preview4-verification.md](vbnext-preview4-verification.md). |
| 1.0.0-rc.1, then 1.0 | The supported compiler distribution | Compatibility matrix, signing, and a support policy | Later. The November 3 draft called the first NuGet package `1.0.0-beta.1`; that name is not the next release. |
| Visual Studio track | Experimental RoslynDev deployment of the four existing extensions | Editor and debugger work | Existing and experimental. Not a gate for Preview 3. A public VSIX is a later decision. |

The compiler releases use the existing Microsoft .NET SDK and never a custom SDK. `vbnext/VbNext.Toolset.props` already swaps the compiler through the SDK's own `Vbc` task properties ([vbnext-toolset.md](vbnext-toolset.md)), so a custom SDK would add an installer, a rebase on every SDK release, and a support burden without a capability the props lack.

## 2. Preview 1 requirements

| # | Requirement | How it is met |
| --- | --- | --- |
| R1 | Use an existing Microsoft .NET SDK | The props sets `VbcToolPath` and `VbcToolExe`; the SDK and its `Vbc` task are unchanged. |
| R2 | No custom .NET SDK | Out of scope for every release in this plan. |
| R3 | Package the compiler and its dependencies | The inventory in section 3. |
| R4 | MSBuild integration through `VbNext.Toolset.props` | Imported per project or from a `Directory.Build.props`. |
| R5 | Opt in with `LangVersion` `vbnext` | `default` and `latest` stay Visual Basic 17.13 ([vbnext-language-version.md](vbnext-language-version.md)). |
| R6 | Ordinary VB.NET behavior is preserved | Gated on `LanguageVersion.VbNext`; verified by the suites, and on a clean machine by gate P5. |
| R7 | C# compilation is not changed | The props touches only the `Vbc` task. It also sets `UseSharedCompilation=false`, which turns off the compiler server for any C# project that imports it; the docs say to import it only into VB projects. |
| R8 | Installation, usage, and removal instructions | A `README.md` in the ZIP, written from [vbnext-toolset.md](vbnext-toolset.md). Removal is deleting the import. |
| R9 | Windows and SDK limitations documented | Section 4 and the README's Known limitations. |
| R10 | A clean-machine installation test | Gate P5; the first task in section 6. |

## 3. Distribution design

### ZIP contents

```text
VbNext-1.0.0-preview.1-win-net472.zip
  VbNext/
    README.md                  installation, usage, removal, limitations
    LICENSE.txt                the repo's License.txt (MIT)
    THIRD-PARTY-NOTICES.txt    the repo's notices
    NOTICE.md                  Vb.Next disclaimer, source commit, trademark note
    VERSION.txt                release version, commit, SDK used to build
    MANIFEST.sha256            SHA-256 of every other file
    VbNext.Toolset.props
    VbNext.Toolset.targets     sets VbcToolPath after the Visual Basic targets
    compiler/net472/           vbc.exe and the files in the inventory
    samples/HelloVbNext/       the sample, with its Directory.Build.props
```

Under D2, the props uses a `compiler\net472\` folder beside itself when there is one, so the extracted folder works from any path; `VbNextCompilerDir` still overrides it, and in the repo the props falls back to `..\artifacts\bin\vbc\Release\net472\`. The props sits at the root so that the samples' `Directory.Build.props` finds it at `..\VbNext.Toolset.props`, as in the repo. `vbnext/packaging/New-VbNextPreviewPackage.ps1` builds the ZIP, and `vbnext/packaging/validation/` holds the validation kit; [vbnext-preview1-validation.md](vbnext-preview1-validation.md) records the first candidate.

### Compiler dependency inventory

From `artifacts\bin\vbc\Release\net472`, built from `src\Compilers\VisualBasic\vbc\AnyCpu\vbc.csproj`: 21 files and 13 culture folders.

| Files | Role |
| --- | --- |
| `vbc.exe`, `vbc.exe.config`, `vbc.rsp` | The compiler, its binding redirects, its default response file |
| `Microsoft.CodeAnalysis.dll`, `Microsoft.CodeAnalysis.VisualBasic.dll` | The Vb.Next compiler |
| `Microsoft.CodeAnalysis.ExternalAccess.RazorCompiler.dll` | Shipped with `vbc` upstream; kept unless proven unused |
| `System.Buffers`, `System.Collections.Immutable`, `System.Memory`, `System.Numerics.Vectors`, `System.Reflection.Metadata`, `System.Runtime.CompilerServices.Unsafe`, `System.Text.Encoding.CodePages`, `System.Threading.Tasks.Extensions` | .NET Framework support libraries |
| `Microsoft.DiaSymReader.Native.{x86,amd64,arm64}.dll` | Windows PDB writing |
| `cs` ... `zh-Hant` folders | Localized compiler messages |
| `*.xml` | API documentation; not needed to compile, candidates to drop |

Host requirements: Windows, .NET Framework 4.7.2 or later, and a .NET SDK, which provides MSBuild and the `Vbc` task. `vbc.exe` reports version `5.13.0-dev`, upstream's numbering, and the assemblies keep the `Microsoft.CodeAnalysis` names ([vbnext-roadmap.md](vbnext-roadmap.md#public-api-and-package-identity)). They run in the `vbc.exe` process, out of the SDK's process; whether that identity is acceptable for a preview is decision D4.

### Versions and names

- Release version: SemVer, `1.0.0-preview.1`, `1.0.0-beta.1`, `1.0.0-rc.1`, `1.0.0`. It is independent of the Roslyn assembly version.
- Git tag: `vbnext-v1.0.0-preview.1`, annotated, on `vbnext/main`. The prefix keeps it apart from upstream tags.
- Artifacts: `VbNext-<version>-win-net472.zip` and `VbNext-<version>-SHA256SUMS.txt`.
- `VERSION.txt` records the version, the full commit SHA, and the SDK version from `global.json`.

### GitHub Releases

Preview 1 is published by hand. The GitHub CLI is not installed on the development machine, so the release is created on the web.

1. Tag the release commit on `vbnext/main` and push the tag only.
2. Create a release from the tag, marked as a pre-release, with notes: what `vbnext` adds, the limitations, and the disclaimer.
3. Upload the ZIP and the checksum file.
4. Download both from the release page and verify the checksum (gate P3).

### SHA-256 checksums

`Get-FileHash -Algorithm SHA256` of each artifact, written as `<hash>  <file>` lines. The file is published beside the ZIP, and the release notes repeat the ZIP's hash.

### Licensing and notices

The repo has `License.txt` (MIT) and `THIRD-PARTY-NOTICES.txt` from upstream. Every artifact carries both, plus `NOTICE.md`: the project's independence from Microsoft, the source commit, and a statement that ".NET" and "Visual Basic" are Microsoft trademarks used to describe compatibility. The wording is decision D5.

### Reproducible builds

- Build from a clean checkout of the tagged commit, with the SDK `global.json` pins (`11.0.100-rc.1.26425.128`).
- The one build command in the November 3 draft is `dotnet build src\Compilers\VisualBasic\vbc\AnyCpu\vbc.csproj -c Release -f net472`, from a path the README names. Preview 3 adds `-p:InformationalVersion=1.0.0-preview.3+<commit>` and `-p:DeterministicSourcePaths=true`, as [vbnext-preview3-construction.md](vbnext-preview3-construction.md) records. Those two properties are how the accepted engineering compiler was built.
- Preview 1: a written build record in the release notes. Beta 1: a build in GitHub Actions, and two builds of the same commit whose compiler assemblies have equal hashes. The compiler is built deterministically upstream; this is not yet checked for this fork.

### NuGet package

The November 3 draft below described this package as future Beta 1 work. The package exists and has been published. Preview 3 reuses it. The draft's later items, a CoreCLR `vbc` and a packaged build task, are not Preview 3 work.

- The package id is `VbNext.Compilers.Toolset`. The `Microsoft.` prefix is reserved on nuget.org (decision D6). The November 3 spelling `VbNext.Compiler.Toolset` was not the published id.
- `build/VbNext.Compilers.Toolset.props` and `.targets` forward to the shared toolset. The compiler is `compiler/net472/`, the same bytes as the ZIP. The November 3 draft said `tools/net472/`; that path was not used.
- A development dependency, so it does not flow to consumers of a library.
- Overrides only the Visual Basic compiler. Upstream's `src/NuGet/Microsoft.Net.Compilers.Toolset` package replaces the C# targets and tasks too, so it is a reference, not a template.
- Later, a CoreCLR `vbc` for builds on Linux and macOS, and Roslyn's build task in the package, so the compiler does not depend on the build task of the user's SDK.

### Visual Studio VSIX track

This track is existing work, not an unstarted initiative. The four extensions in [vbnext-toolset.md](vbnext-toolset.md) replace Roslyn for C# and Visual Basic in a Visual Studio instance. Their manifests keep upstream's ids and `Publisher="Microsoft"` (`src/VisualStudio/Setup/source.extension.vsixmanifest`, `src/Compilers/Extension/source.extension.vsixmanifest`, `src/ExpressionEvaluator/Package/source.extension.vsixmanifest`). Historical validation used the `RoslynDev` hive of Visual Studio 2026 Insiders, 18.12 for the wave 34 checklist and 18.13 for the desktop designer runs ([vbnext-desktop-validation.md](vbnext-desktop-validation.md#visual-studio-designer-validation-dr-3)). That evidence used the older compiler. It does not verify the accepted engineering compiler, and Edit and Continue is not generally working. In that hive a build can use the extension's compiler instead of the project-local compiler ([known limitations](vbnext-desktop-validation.md#known-limitations)). A public VSIX needs its own identity and publisher, signing, a Visual Studio version range limited to tested builds, and a design for living beside the in-box Roslyn. Changing the publisher string is not that design. Stock Visual Studio can build with the ZIP or the NuGet package and its editor does not understand `vbnext`. The deploy and launch scripts are local owner files and are not part of Preview 3.

## 4. Release quality gates

### What is verified, assumed, and untested

| Capability | Status | Evidence |
| --- | --- | --- |
| `dotnet build` and `dotnet run` of a `vbnext` project through the props | Verified on the development machine | HelloVbNext row, [vbnext-wave35-validation.md](vbnext-wave35-validation.md) |
| The seven suites on `net472` at `c4ffca9d60c` | Verified: 31,737 passed, 305 skipped, none failed | Slice 171a, [vbnext-phases.md](vbnext-phases.md) |
| The compiler suites on `net10.0` | Verified at wave 35, not rerun since | [vbnext-wave35-validation.md](vbnext-wave35-validation.md) |
| `default` and `latest` stay 17.13 | Verified by design and tests | [vbnext-language-version.md](vbnext-language-version.md) |
| A clean machine with only a stock SDK | Verified for the November 4 ZIP only: 12 of 12 checks in Windows Sandbox with SDK 10.0.403. Not run for the November 30 engineering ZIP or for Preview 3 | [vbnext-preview1-validation.md](vbnext-preview1-validation.md) |
| SDKs other than the pinned .NET 11 preview | Verified with SDK 10.0.403 on a clean machine, and with SDK 10.0.400 for the desktop samples; other SDK bands untested | [vbnext-preview1-validation.md](vbnext-preview1-validation.md), [vbnext-desktop-validation.md](vbnext-desktop-validation.md) |
| Targets other than `net11.0` | Verified for the sample on `net10.0`, and for the desktop samples on `net10.0-windows` and `net48`; `net472` and `net47` untested | [vbnext-preview1-validation.md](vbnext-preview1-validation.md), [vbnext-desktop-validation.md](vbnext-desktop-validation.md) |
| C# projects in the same solution use the stock compiler | Verified for the tested solutions only: the mixed solution of phase 1 on the development machine, the P5 check on a clean machine with SDK 10.0.403, and the VS-1 solution built from the command line with Visual Studio 18.11's MSBuild. Not shown for other SDKs or for builds started inside the IDE | [vbnext-preview1-validation.md](vbnext-preview1-validation.md), [vbnext-vs1-validation.md](vbnext-vs1-validation.md) |
| Removing the import restores the stock compiler | Verified from the command line on a clean machine with SDK 10.0.403 (phase 2). Phase 1 and VS-1's automated checks show only that projects without the import use the SDK's compiler; removing the import inside the IDE, VS-1 rows 15 and 16, is Pending | [vbnext-preview1-validation.md](vbnext-preview1-validation.md), [vbnext-vs1-validation.md](vbnext-vs1-validation.md) |
| Ordinary VB code compiles to the same output as with the stock compiler | Verified only for the desktop samples: identical metadata and IL in four pairs | [vbnext-desktop-validation.md](vbnext-desktop-validation.md) |
| Windows Forms and WPF on `net10.0-windows` and `net48` with `dotnet build`, SDK 10.0.400 | Verified from the command line for the DR-1 samples; `net48` WPF needs an explicit `mscorlib` reference | [vbnext-desktop-validation.md](vbnext-desktop-validation.md) |
| Windows Forms and WPF designers in Visual Studio | Verified for the tested workflows only, in the `RoslynDev` experimental instance of Visual Studio 2026 Insiders 18.13 (DR-3B to DR-3D.4): the code editor, the Windows Forms designer with a property edit and save, and the WPF designer after a build, with a property edit and save. Partly backed by build logs and file comparisons, partly by the owner's observation; DR-3D.4 is user-reported only | [vbnext-desktop-validation.md](vbnext-desktop-validation.md#visual-studio-designer-validation-dr-3) |
| Debugging desktop applications in Visual Studio | Verified for the tested workflows only: breakpoints, stepping, Locals, Watch, and Immediate for the Preview 1-built `net10.0-windows` Windows Forms and WPF samples, in the `RoslynDev` instance of Visual Studio 2026 Insiders 18.13, under `/debugexe` with Managed (.NET Core) (DR-4B to DR-4D). `net48` and F5 from a project untested | [vbnext-desktop-validation.md](vbnext-desktop-validation.md#visual-studio-debugging-and-edit-and-continue-dr-4-dr-5) |
| Edit and Continue and Hot Reload for desktop applications | Two tested edits, each applied to a running Windows Forms application by attach: one ordinary VB method-body edit (DR-5B), and one Vb.Next-specific edit, `_stages(^1)` to `_stages(^2)`, which passed (DR-5D). After the DR-5D update the Immediate window failed on `_stages(^1)` with `BC30201`, an evaluator defect later corrected in source by `e6f8b1bcc4b` (automated tests only; live re-check pending). Other edits of Vb.Next forms, rude edits, Hot Reload in general, WPF and XAML Hot Reload, and stock Visual Studio untested; not a general Edit and Continue or Hot Reload claim | [vbnext-desktop-validation.md](vbnext-desktop-validation.md#visual-studio-debugging-and-edit-and-continue-dr-4-dr-5) |
| My Project and the generated application infrastructure for desktop applications | Partial: DR-6 P2-A and P2-B passed from the command line for the Windows Forms sample on `net10.0-windows` and `net48`, ordinary VB and `vbnext`, with hand-written designer files: equivalent generated-style `My` infrastructure, `My.Resources`, and one user-scoped `My.Settings` value saved and reloaded across processes. The Visual Studio generators, My Project pages, application framework edges, and P2-C through P2-F untested | [vbnext-desktop-validation.md](vbnext-desktop-validation.md#my-project-and-the-generated-application-infrastructure-dr-6) |
| Publishing for desktop applications | Untested | [vbnext-desktop-validation.md](vbnext-desktop-validation.md#untested) |
| Linux and macOS | Not supported: `vbc.exe` is .NET Framework | `vbc.csproj` |
| Builds inside Visual Studio use Vb.Next | Verified for stock Visual Studio 18.11 through its MSBuild from the command line (VS-1); in the `RoslynDev` experimental instance a build can use the extension's compiler instead (DR-3B.3, DR-3B.4) | [vbnext-vs1-validation.md](vbnext-vs1-validation.md), [vbnext-desktop-validation.md](vbnext-desktop-validation.md#known-limitations) |

### Desktop validation status

As of November 13, 2026:

- Complete: the command-line matrix of Windows Forms and WPF on `net10.0-windows` and `net48`, with `vbnext` and as ordinary VB (DR-1); the tested Windows Forms and WPF designer workflows (DR-3); and basic debugging of the `net10.0-windows` Windows Forms and WPF samples for the tested workflows (DR-4), all in the `RoslynDev` experimental instance where Visual Studio is involved, as [vbnext-desktop-validation.md](vbnext-desktop-validation.md) records with the evidence for each run.
- Partly complete: Edit and Continue. One ordinary VB method-body edit applied to a running Windows Forms application without a restart (DR-5B). The tested Vb.Next-specific scenario, an edit of `_stages(^1)` to `_stages(^2)` in a running Windows Forms application (DR-5D), passed: the update was valid and applied, the new code ran in the same process without a save, rebuild, or restart, and its shutdown integrity check passed. After that update, the Immediate window failed on `_stages(^1)` with `BC30201`; this evaluator defect, for which a missing language version in the delta PDB was the hypothesis, was later corrected in source by `e6f8b1bcc4b` with automated tests; it has not been re-verified live. Other edits of Vb.Next forms are untested, and Edit and Continue in general, Hot Reload in general, and WPF and XAML Hot Reload are unvalidated. DR-5B's shutdown integrity check failed: the source was saved and an IDE build using the RoslynDev compiler followed, rebuilding the isolated copy; that the save caused the build is inferred. The evidence is preserved.
- Partly complete: My Project and the generated application infrastructure (DR-6). P2-A: the IL of the generated-style `My` infrastructure of the Windows Forms sample is identical as ordinary VB and with `vbnext`, on `net10.0-windows` and `net48`, and the smoke runs pass; the one difference, VB-065, is outside `My` code. P2-B: `My.Resources` and one user-scoped `My.Settings` value, saved and then reloaded in a separate process, passed in all four cells. The designer files were written by hand; the Visual Studio generators, My Project pages, application framework edges, and P2-C through P2-F are untested.
- Not complete: Visual Studio integration as a whole, and desktop readiness. Vb.Next is a preview and is not production-ready.
- Remaining requirements: Edit and Continue of other Vb.Next forms, the live re-check of the evaluator after an Edit and Continue update (the defect is corrected in source by `e6f8b1bcc4b`), and Hot Reload in general, including WPF and XAML Hot Reload; the rest of My Project and the generated application infrastructure, DR-6 P2-C through P2-F, including the Visual Studio generators and My Project pages; `net472` and `net47`; publishing and platform configurations; and the [known limitations](vbnext-desktop-validation.md#known-limitations), among them the compiler routing of the experimental instance, the compiler check that does not see which compiler MSBuild ran, the opt-in array-slice workaround, and VB-065 regression coverage.
- Next: the [proposed next milestone](vbnext-desktop-validation.md#proposed-next-milestone) names My Project and the generated application infrastructure as the next desktop milestone; DR-6 P2-A and P2-B are done, and P2-C through P2-F each need the owner's approval. The evaluator defect seen in DR-5D is corrected in source by `e6f8b1bcc4b`; its live re-check is pending. Desktop stays first; Razor and VBHTML, and MAUI, are not advanced.
### Preview 1

- P1: The release commit is on `vbnext/main` and pushed; the seven suites pass on `net472` at that commit, with counts recorded.
- P2: The ZIP matches the inventory and layout in section 3, and `VERSION.txt` names the commit.
- P3: The published SHA-256 matches the downloaded ZIP.
- P4: README, removal steps, limitations, `LICENSE.txt`, `THIRD-PARTY-NOTICES.txt`, and `NOTICE.md` are in the ZIP.
- P5: A clean Windows machine with only a stock .NET SDK passes all of these:
  - a new console project outside the repo, with `LangVersion` `vbnext`, builds and runs;
  - the sample builds and prints its expected output;
  - a VB project without `vbnext` builds and runs with the toolset;
  - a C# project in the same solution builds with the SDK's compiler, shown in a build log;
  - without the import, `vbnext` is rejected by the SDK's compiler.
- P6: The known limitations are listed: Windows only, the SDK versions tested, editor squiggles in a normal Visual Studio, Edit and Continue unvalidated, and the upstream defects in [vbnext-missing-features.md](vbnext-missing-features.md).

Status on November 30, 2026, after gate closure, for the internal engineering ZIP only: P1 and that compiler are owner-accepted. P2, P4, and P6 pass for SHA-256 `A74D5E4C0C0FC4C56D201AE963AF11CE2E15FC67220E5E733950606F32AC5773`, 89 files. That ZIP was not published. P3 for it was never started, and it must not be uploaded onto the November 4 release page. P5 for it was not started. Those gates are not waived. Preview 3 has its own artifacts and must pass P5 before publication and P3 after publication.

Rows in the capability table that cite November 4 or November 11–13 evidence describe those older artifacts. They do not verify the accepted engineering compiler or Preview 3. The November 4 gate table below is the historical record of that candidate.

Status of the Preview 1 gates on November 4, 2026, for the candidate from `e5afdaecd0e`:

| Gate | Status |
| --- | --- |
| P1 | Met by equivalence, accepted by the owner (D12): the suites passed at `c4ffca9d60c`, and nothing under `src/`, `eng/`, or `global.json` changed since |
| P2 | Met: 87 files in the layout of section 3; `VERSION.txt` names the commit, source state clean |
| P3 | Open until publication: the downloaded ZIP is checked against the published SHA-256 |
| P4 | Met: README with install, use, and removal, the limitations, `LICENSE.txt`, `THIRD-PARTY-NOTICES.txt`, `NOTICE.md` |
| P5 | Met for .NET 10: 12 of 12 checks in Windows Sandbox with SDK 10.0.403 |
| P6 | Met in the README for the package; the release notes add Edit and Continue and the upstream defects |

### Beta 1

- B1: The NuGet package installs and uninstalls through `PackageReference` in a new project, and uninstalling restores the stock compiler.
- B2: The P5 scenarios pass with the package on two SDK bands, the pinned .NET 11 SDK and the current .NET 10 LTS SDK.
- B3: The package and the ZIP are built by GitHub Actions from a tag, and two builds of one commit have equal compiler hashes.
- B4: A library that references the package does not pass it to its consumers.

### RC1

- C1: A compatibility matrix passes, with the target frameworks, project types (console, class library, Windows Forms, ASP.NET Core), and analyzers the owner chooses.
- C2: A set of existing VB projects, built without `vbnext`, compiles with the same diagnostics, and the same output where builds are deterministic, as with the stock compiler.
- C3: The seven suites on `net472`, the compiler suites on `net10.0`, and the sample pass at the RC commit.
- C4: No open defect the owner marks as release-blocking.

### Stable 1.0

- S1: The artifacts are signed, under decision D7.
- S2: User documentation for each `vbnext` form, a support and versioning policy, and `SECURITY.md` for the fork.
- S3: A release is fully automated from a tag, including checksums and notes.
- S4: An RC with no release-blocking defect for an agreed period.

## 5. Release blockers

Preview 1, from repository evidence, as first recorded and as of November 4, 2026:

1. **No release layout.** Resolved: the props finds a `compiler\net472` folder beside itself, and `vbnext/packaging/New-VbNextPreviewPackage.ps1` assembles the ZIP.
2. **No clean-machine validation.** Resolved for .NET 10: the release candidate passed in Windows Sandbox with only SDK 10.0.403 ([vbnext-preview1-validation.md](vbnext-preview1-validation.md)). The .NET 11 SDK is validated only on the development machine.
3. **Identity, provisionally accepted.** The assemblies keep Microsoft's names, with the developer-build assembly version `42.42.42.42`; the product version is now `1.0.0-preview.1+<commit>`. The roadmap requires own ids and versions before anyone installs a Vb.Next build ([vbnext-roadmap.md](vbnext-roadmap.md#public-api-and-package-identity)). D4 accepts this for Preview 1, with the disclaimer, and it is revisited before Beta 1.
4. **No Vb.Next notice.** Resolved: `NOTICE.md` is in the ZIP, beside `LICENSE.txt` and `THIRD-PARTY-NOTICES.txt`.
5. **No release process.** Resolved for Preview 1 as a manual process: the package script, `VERSION.txt`, `MANIFEST.sha256`, and the checksum file. A release workflow stays a Beta 1 item.

Still open for publishing Preview 1, found in the release-readiness review:

6. **No place to report problems.** Resolved: the owner turned on GitHub issues, and the release notes point to https://github.com/Dark-MatterSoftware/roslyn/issues. Discussions stay off.
7. **The security policy is upstream's.** Resolved on November 4, 2026: the owner turned on GitHub private vulnerability reporting, and the release notes send Vb.Next reports to https://github.com/Dark-MatterSoftware/roslyn/security/advisories/new. `SECURITY.md`, the same on `main` and `vbnext/main` and unchanged since the fork point, is the upstream Roslyn policy: it sends reports to the Microsoft Security Response Center and asks for no public issues. GitHub shows the policy of the default branch, `main`, which stays a clean upstream sync, so the file is left as it is. Reports of problems that also occur with Microsoft's own compiler still belong to Microsoft, as that file says.
8. **Gate P1 by equivalence.** Resolved: the owner accepts the suites at `c4ffca9d60c` for Preview 1, since the release commit `e5afdaecd0e` changes nothing under `src/`, `eng/`, or `global.json`.

Not Preview 1 blockers, recorded as known limitations:

- Edit and Continue in Visual Studio: the missing `IHotReloadComponentLoader` condition that [vbnext-wave34-validation.md](vbnext-wave34-validation.md#why-edit-and-continue-did-not-run) recorded for Visual Studio 18.12 is no longer observed in 18.13, which does not mean that all Hot Reload issues are resolved, one ordinary edit applied in DR-5B, and one edit of `_stages(^1)` to `_stages(^2)` applied in DR-5D, after which the Immediate window failed on `_stages(^1)`, a defect later corrected in source by `e6f8b1bcc4b` with its live re-check pending ([vbnext-desktop-validation.md](vbnext-desktop-validation.md#visual-studio-debugging-and-edit-and-continue-dr-4-dr-5)); wave 34's rows 4 and 5, and other edits of Vb.Next forms, remain unvalidated.
- The VSIX track as a whole.
- VB-187 (slice 172a) was a known limitation here on November 4, 2026. On November 27, 2026, it was formally closed: both defect mechanisms are addressed by the existing corrections `24c4d6fb7ba1544ba9084b20af6383bcf95bdbb6` and `05cd8208345f03a94ef10ae5c2b4091ad6479c63`, and it is not a Preview 1 blocker. The other upstream defects listed apart in [vbnext-missing-features.md](vbnext-missing-features.md) remain separate decisions. No fresh VB-187 probe was rerun. This closure does not make VB.Next 1.0 release-ready.
- Introduce variable not offered on the operand of `^n` or `a..b` (slice 170b).
- Linux and macOS.

## 6. First implementation task

**Clean-machine validation of the existing compiler, without new packaging.**

On a clean Windows machine, such as Windows Sandbox or a fresh virtual machine, with only a stock .NET SDK installed:

1. Copy `artifacts\bin\vbc\Release\net472` and `vbnext\VbNext.Toolset.props` from the release candidate commit.
2. Run the P5 scenarios with `VbNextCompilerDir` set, once with a .NET 10 LTS SDK and once with the pinned .NET 11 SDK (D3).
3. Record the results in a new `docs/vbnext-preview1-validation.md`.

It changes no code, needs no new infrastructure, and settles blocker 2 and the layout question in blocker 1. It is one session of work.

## 7. Project management

### Release checklist for Preview 1

1. The owner records decisions D1 to D9. Done on November 3, 2026; D3, D4, and D6 are provisional.
2. Clean-machine validation passes (section 6).
3. The release layout is settled, and the props default is changed if D2 chooses it.
4. `README.md`, `NOTICE.md`, and `VERSION.txt` for the ZIP are written.
5. The release commit is chosen; the seven suites pass there (P1).
6. The compiler is built from a clean checkout of that commit.
7. The ZIP is assembled and checked against the inventory (P2).
8. The checksum file is written.
9. P5 runs once more against the assembled ZIP.
10. The tag is created and pushed.
11. The GitHub pre-release is published with the ZIP, the checksums, and the notes.
12. The download is verified (P3).
13. The handoff and this plan record the release.

### Owner decisions

Recorded on November 3, 2026. "Provisional" means the decision holds until the validation it names confirms it.

| # | Decision | Status |
| --- | --- | --- |
| D1 | Version `1.0.0-preview.1`, tag `vbnext-v1.0.0-preview.1`. | Decided. |
| D2 | A portable ZIP whose props finds the compiler by a path relative to itself, `..\compiler\net472\`. | Decided. The one-line change to the release copy of the props is a later checklist item. |
| D3 | .NET 10 LTS is the supported baseline; the pinned .NET 11 configuration is validated too. | Decided for .NET 10: the clean-machine validation passed with SDK 10.0.403, and the sample targets `net10.0`. The .NET 11 RC1 SDK is validated only on the development machine, so Preview 1 lists it as tested, not supported. |
| D4 | Preview 1 keeps the existing Roslyn assembly identities where compatibility needs them. The current VSIX files are not distributed. | Provisional for the identities, to be revisited before Beta 1. Decided for the VSIX files. |
| D5 | The ZIP includes `LICENSE.txt`, `THIRD-PARTY-NOTICES.txt`, the Vb.Next disclaimer in `NOTICE.md`, and the HelloVbNext sample. | Decided. The trademark wording is written with the release docs. |
| D6 | The Beta 1 package id is `VbNext.Compiler.Toolset`. | Provisional, to be checked for availability on nuget.org. |
| D7 | The Preview ZIP is unsigned, with SHA-256 checksums. | Decided for previews; signing for Stable 1.0 stays open. |
| D8 | A new, validated release commit is made later; it is not `c4ffca9d60c`. | Decided. An upstream sync, if any, lands on `main` first under the [branch policy](vbnext-roadmap.md#branch-policy). |
| D9 | VB-187 (slice 172a) is deferred and is not a Preview 1 blocker. | Decided on November 3, 2026. Superseded for feature status on November 27, 2026: formally closed by the existing corrections `24c4d6fb7ba1544ba9084b20af6383bcf95bdbb6` and `05cd8208345f03a94ef10ae5c2b4091ad6479c63`. It remains not a Preview 1 blocker. The November 3 deferral is the historical decision. No fresh executable verification was performed. |

Recorded on November 4, 2026, after the clean-machine validation:

| # | Decision | Status |
| --- | --- | --- |
| D10 | GitHub issues are the public feedback channel; discussions stay off. | Decided. Issues are on. |
| D11 | Security reports about Vb.Next go to a Vb.Next channel, not to Microsoft. | Decided. The channel is GitHub private vulnerability reporting, turned on. |
| D12 | The suites at `c4ffca9d60c` stand for Preview 1; no rerun at `e5afdaecd0e`. | Decided. |
| D13 | The ZIP is not rebuilt to add a feedback link to its README; the release notes carry it. | Decided. |
| D14 | The default branch stays `main`. | Decided. |
| D15 | The tag `vbnext-v1.0.0-preview.1` is on `e5afdaecd0eadab48d93eeb23c9ce3d0bf7f4dd2`, and the release ZIP is the one with SHA-256 `9d1e7297af844111f91d9c61e345adc38e2683a31510dfbaa54cd10bddf9ca84`. | Decided. This is the public Preview 1. It is not the November 30 engineering ZIP. |

Recorded on November 30, 2026, after the historical assessment. These labels are the owner's reconciliation decisions. They do not replace D1 through D15.

| # | Decision | Status |
| --- | --- | --- |
| R-D1 | The recovered release and Visual Studio assessment is accepted. | Decided. |
| R-D2 | This plan, the roadmap, and the status notes record that history. Historical test reports stay as written. | Decided. |
| R-D3 | The next public version is `1.0.0-preview.3` for the product, the NuGet package, the ZIP, the tag `vbnext-v1.0.0-preview.3`, and the compiler informational version. | Decided. The compiler was later constructed at that version. Packaging remains unauthorized. |
| R-D4 | Preview 3 is a version-aligned compiler construction. The informational version must not stay `1.0.0-preview.1`. The rebuild itself is not authorized by this decision. | Decided. The later construction assignment built that version. This decision did not authorize the build. |
| R-D5 | RoslynDev on Visual Studio 2026 Insiders remains the experimental IDE track. A public VSIX needs its own later decision. | Decided. |
| R-D6 | Preview 3 reuses the existing NuGet package layout. | Decided. |
| R-D7 | P5 stays mandatory before publication. P3 stays mandatory after publication. | Decided. |
| R-D8 | A custom SDK is not required for the desktop scope. | Decided. |

### Tentative schedule

| Week | Work |
| --- | --- |
| 1 | Owner decisions; clean-machine validation |
| 2 | Release docs, layout, and a dry run of the ZIP |
| 3 | Preview 1 published |
| 4–9 | Beta 1: the NuGet package and a GitHub Actions build |
| 10–13 | RC1: the compatibility matrix and the comparison with the stock compiler |
| After RC1 | Stable 1.0, after an agreed period without release-blocking defects |

The dates move with the owner's decisions; no date is a commitment.

### Keeping tasks small

- One task per session: one checklist item, or one gate.
- A task names the files it reads and the one file it writes.
- Validation runs record counts in a document and do not repeat the suites unless code changed.
- New language work and new waves stay outside this plan unless the owner decides otherwise. Phase 172a was formally closed on November 27, 2026, and is not release work.
