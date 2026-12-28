# Vb.Next 1.0.0-preview.5 Release Notes

**Vb.Next** is an independent community fork of Roslyn. It is not affiliated with, endorsed by, or supported by Microsoft. This distribution is not an official Microsoft compiler or Visual Studio extension release. See `NOTICE.md`.

> **Candidate status:** These release notes describe the `1.0.0-preview.5` (internal VSIX component version `1.0.0.5`) release candidate. They do **not** claim completion of A4 validation, A5 clean-machine verification, or public release publication prior to owner acceptance.

## Overview and Implemented Capabilities

Preview 5 (`1.0.0-preview.5`) brings together the standalone VB.Next compiler toolset and the standalone IDE-4 Visual Studio integration distribution for Windows:

- **Standalone compiler ZIP (`VbNext-1.0.0-preview.5-win-net472.zip`):** Complete `net472` `vbc.exe` compiler toolset, `VbNext.Toolset.props` / `VbNext.Toolset.targets`, `HelloVbNext` sample project, `MANIFEST.sha256`, and `VbNext-1.0.0-preview.5-SHA256SUMS.txt`.
- **Compiler NuGet package (`VbNext.Compilers.Toolset` `1.0.0-preview.5`):** SDK-style `PackageReference` (`PrivateAssets="all"`) distribution carrying the exact same 47 compiler files as the standalone ZIP, accompanied by `VbNext.Compilers.Toolset.1.0.0-preview.5.nupkg.sha256`.
- **Standalone IDE-4 Visual Studio distribution (`VbNext-VS-1.0.0-preview.5-win-x64.zip`, internal VSIX version `1.0.0.5`):** Five product-aligned VSIX packages (`Roslyn.VisualStudio.Setup.Dependencies`, `Roslyn.Compilers.Extension`, `Roslyn.VisualStudio.ServiceHub.Setup.x64`, `Roslyn.VisualStudio.Setup`, `ExpressionEvaluatorPackage`), `HostCompatScan.exe`, installation/maintenance scripts, documentation, unsigned-preview notice, and `SHA256SUMS.txt`.
- **Compiler and IDE capabilities:** Opt-in `vbnext` language syntax, compiler, Visual Studio language service, and debugger expression evaluator working together in an isolated `VbNext` Visual Studio hive, including the API-1 restored syntax `Update(...)` backward-compatibility overloads.

## Verified Visual Studio Host Support

The standalone IDE-4 Visual Studio distribution is restricted to explicitly verified Visual Studio 18.13 release-channel hosts and installs **only** into the isolated `VbNext` hive (never the ordinary Visual Studio hive):

- **Verified hosts:** Visual Studio 18.13 builds `18.13.12503.80` and `18.13.12514.329` (Community, Professional, or Enterprise, release channel).
- **Fail-closed policy:** Unlisted hosts, newer minor versions, and Visual Studio Insiders builds fail closed during installation and update verification.

## Language Version Policy

- **`vbnext` opt-in:** `<LangVersion>vbnext</LangVersion>` is required to enable VB.Next syntax.
- **VB 17.13 preservation:** `17.13`, `default`, and `latest` remain Visual Basic 17.13 and continue to reject VB.Next-only syntax.
- **Community language generation `18.0`:** Any future mapping of community language generation `18.0` remains subject to formal review and is not enabled in Preview 5.

## Installation and Removal

### Standalone Compiler ZIP
1. Verify `VbNext-1.0.0-preview.5-win-net472.zip` against `VbNext-1.0.0-preview.5-SHA256SUMS.txt` (`Get-FileHash -Algorithm SHA256`).
2. Extract to a local directory (spaces supported) and run `Get-ChildItem -Recurse | Unblock-File` if downloaded from the internet.
3. Import `VbNext.Toolset.props` in `Directory.Build.props` and `VbNext.Toolset.targets` in `Directory.Build.targets`, and set `<LangVersion>vbnext</LangVersion>` in VB projects.
4. **Remove:** Delete the two `<Import>` elements and `<LangVersion>vbnext</LangVersion>`, then delete the extracted folder.

### NuGet Package (`VbNext.Compilers.Toolset`)
1. Verify `VbNext.Compilers.Toolset.1.0.0-preview.5.nupkg` against `VbNext.Compilers.Toolset.1.0.0-preview.5.nupkg.sha256` (note: NuGet.org repository signing, if published, changes the outer `.nupkg` hash while leaving the 47 compiler files unchanged).
2. Add `<PackageReference Include="VbNext.Compilers.Toolset" Version="1.0.0-preview.5" PrivateAssets="all" />` (or `PackageVersion` with Central Package Management) and `<LangVersion>vbnext</LangVersion>`. Do not combine with the standalone compiler ZIP in the same project.
3. **Remove:** Remove the `PackageReference` (and `PackageVersion`) and `<LangVersion>vbnext</LangVersion>`, then restore.

### Standalone Visual Studio Distribution
1. Verify all 18 distribution files against `SHA256SUMS.txt` and run `.\scripts\Test-VbNextVsPackage.ps1 -ZipPath .\payload\VbNext-VS-1.0.0-preview.5-win-x64.zip -ExpectedInternalVsixVersion 1.0.0.5 -ExpectedBuildChannel release`.
2. Install into the isolated `VbNext` hive with `.\scripts\Install-VbNextVS.ps1 -BundleZipPath .\payload\VbNext-VS-1.0.0-preview.5-win-x64.zip -ExpectedBuildChannel release`. See `docs/vbnext-vs-installation-guide.md` for full pre-flight, launch, update, and repair instructions.
3. **Remove:** Run `.\scripts\Uninstall-VbNextVS.ps1` to remove the isolated `VbNext` hive cleanly without affecting the ordinary Visual Studio installation.

## Unsigned-Preview Policy and Distribution Channel

- **Distribution channel:** GitHub Releases is the primary distribution channel for Preview 5. Visual Studio Marketplace distribution and stable code signing remain deferred until Stable 1.0 review.
- **Unsigned preview:** All Preview 5 artifacts are unsigned. A strong-name token (`31BF3856AD364E35`) on compiler assemblies is **not** an Authenticode publisher signature. Always verify SHA-256 checksums before use.
- **Packaging metadata note:** In `VbNext-VS-1.0.0-preview.5-win-x64.zip`, `VERSION.txt` and `bundle-manifest.json` record `IsPublishedRelease=True` because `-BuildChannel release` was used to produce a release-channel build identity (`1.0.0-preview.5` instead of `-dev.<shortCommit>`). That field identifies the build channel and does not by itself assert prior public release publication.

## Known Limitations and Preserved Accepted Qualifications

- **Windows only:** `vbc.exe` is an unsigned .NET Framework (`net472`) program; Visual Studio integration requires Windows and a verified VS 18.13 host.
- **Finding 1 — Traditional non-SDK Visual Basic projects (`msvbprj.dll` / `msvbprjui.dll`):** Accepted compatibility qualification. Traditional non-SDK VB projects storing `<LangVersion>vbnext</LangVersion>` continue to show the Microsoft legacy project-system warning (`Load of property 'LangVersion' failed. The specified language version is invalid.`), and legacy project-automation reads of `LangVersion` can fail. The stored project value remains `vbnext`. Prohibitions preserved: do not modify Microsoft binaries, suppress the warning as a substitute for remediation, or force migration to SDK-style projects.
- **Deferred IDE-3 items (preserved without reopening IDE-3):**
  - `net48` Edit and Continue rude-edit dialog discrepancy (`vsdebugui.dll`) remains an unresolved, deferred IDE-3 qualification.
  - `FC-18.14` Visual Studio Insiders forward-compatibility limitation remains deferred; Insiders hosts fail closed.
- **Design-time response-file dispositions:** `F1-RSP-1` and the `/noconfig` response-file warning disposition remain preserved as open/deferred design-time qualifications.
- **Nullable annotations:** `Integer?` is `Nullable(Of Integer)` on both `17.13` and `vbnext`. `String?` requires `<LangVersion>vbnext</LangVersion>` and `/nullable:enable` via a response file passed through `CompilerResponseFile` (the stock SDK does not forward `<Nullable>enable</Nullable>` to `vbc`).
- **Dependency security advisories:** Existing `NU1901`–`NU1904` build-time advisory warnings in upstream Roslyn/ServiceHub dependencies are preserved for Preview 5; formal dependency security assessment (`DS-1`) remains scheduled before Stable 1.0.
- **Scope exclusions:** Razor, VBHTML, and MAUI are not part of Preview 5.
- **Visual Studio first-start configuration transition and validated rebinding:** During first interactive startup of a newly installed Visual Studio 18 isolated hive, Visual Studio excludes the host `Microsoft.VisualStudio.ApplicationInsights` (`AppInsights\Core`) system component (`[16.0,17.0)`), removing two `ApplicationInsights` `codeBase` entries and rehoming `LiveCharts` and `LiveCharts.Wpf` to `UpgradeAssistant`. `Launch-VbNextVS.ps1` retains the exact-hash fast path and permits validated rebinding only after strict host/inventory checks, `.pkgdef`-backed semantic XML validation of every removed and rehomed entry, and a fresh `HostCompatScan` with `0` blocking findings; any unauthorized, ambiguous, or interrupted transition fails closed. Characterized and verified on Visual Studio 18.13.2 (`18.13.12514.329`); other host versions remain unverified.
- **Assembly identity:** Compiler assemblies retain `Microsoft.CodeAnalysis` / `Microsoft.CodeAnalysis.VisualBasic` names and assembly version `42.42.42.42`; those names do not indicate Microsoft produced or endorsed this build.

## Feedback

Report VB.Next issues at [https://github.com/Dark-MatterSoftware/roslyn/issues](https://github.com/Dark-MatterSoftware/roslyn/issues). Include `VERSION.txt`, `dotnet --version`, Visual Studio `installationVersion` (if applicable), and a minimal repro. Do **not** report VB.Next issues to Microsoft.

## Publication addendum — December 28, 2026

The text above this addendum is the original candidate release-note record and is preserved as written. Its candidate-status statement describes the notes before publication. It is not the current publication status.

- Preview 5 was published on December 25, 2026, at 19:05:12 CST, as a GitHub prerelease. The annotated tag `vbnext-v1.0.0-preview.5` points at `e7ed0fa1769832342914b73d4d5f546bf74b8c55`.
- GitHub Releases and NuGet.org are the approved official distribution channels. Visual Studio Marketplace publication remains deferred (Option C, December 26, 2026) and is not a mandatory RC1 or Stable release gate unless subsequently approved.
- A1–A7 are formally closed. A4 was closed as accepted, with the candidate-specific P1 owner exception retained. A5 was closed as accepted, with its documented scope qualifications retained. The retained qualifications include the candidate-specific Preview 5 P1 owner exception on `e7ed0fa1769832342914b73d4d5f546bf74b8c55` (33,128 passed, 2 failed, 298 skipped, 33,428 total; the two historical `NullableFrameworkReflectionTests` failures are not passes), the seven A5 scope exclusions (`J-fw-sdk-net48`, `vs-consecutive-launch-sandbox`, `framework-net11`, `framework-net47-clr`, `winforms-functional`, `wpf-functional`, and `designer-ide`), Finding 1, `F57-P1`, and `F30-K1`. The servicing-update host qualification (`18.13.0` to `18.13.2`) is retained, and minor-version updates remain unverified. These qualified results are not unconditional passes.
- The Preview 5 P1 exception is historical and candidate-specific. It does not transfer to RC1, Stable 1.0, or any future candidate. RC1-D1, completed at `29285b32b8442cca1edb9a69ac8824ef57b1b84f`, resolved the focused P1 failures; that later remediation does not change the historical Preview 5 result.
- The supported-host manifest discrepancy remains a pending RC1 packaging-metadata correction. The frozen `bundle-manifest.json` field `supportedHostConfigurations` lists only `18.13.12503.80`, while the installer common configuration and the verified-host list above list both `18.13.12503.80` and `18.13.12514.329`. The frozen Preview 5 artifacts are unchanged.
