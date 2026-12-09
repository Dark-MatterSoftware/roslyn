# VB.Next 1.0.0 Preview 4

Release title: **VB.Next 1.0.0 Preview 4**. Tag: `vbnext-v1.0.0-preview.4`, annotated on this publication commit of `vbnext/main`. This is a pre-release.

---

**VB.Next** is an independent community project that extends Visual Basic. It is built on the open-source Roslyn compiler and is not affiliated with, endorsed by, or supported by Microsoft. This is not an official Microsoft compiler distribution.

Preview 4 is a **corrective preview**. It publishes one compiler in two forms, a Windows ZIP and the NuGet package `VbNext.Compilers.Toolset` version `1.0.0-preview.4`. New Visual Basic forms are available only when a project sets `LangVersion` to `vbnext` and selects this compiler. `17.13`, `default`, and `latest` stay Visual Basic 17.13.

Preview 4 is not VB.Next 1.0, it is not a stable release, and it is not a production release.

## What Preview 4 corrects

Both Preview 3 known issues are corrected in this compiler:

1. **Stack overflow in constructors and instance initializers with nullable warnings enabled** (Preview 3 known issue of December 1, issue #1). With `vbnext` and nullable warnings enabled, Preview 3 could terminate with `StackOverflowException` (exit code `0xC00000FD`), including on a trivial file that uses the generated `My` code, for .NET Framework and modern .NET targets. Correction: `ba022a13f21`.
2. **Stack overflow during nullable analysis of deep method-call chains** (Preview 3 additional known issue of December 2). Nullable body proofs are now computed per call-graph component with an explicit worklist instead of nested recursion. Correction: `292e6e22007`.
3. **Missed nullable warnings for inferred tuple literals** (named in the December 1 notice). The natural type of a tuple literal now keeps each element's declared annotation. Correction: `236d2053a9f`.

### Correction made during Preview 4 preparation

While Preview 4 was being prepared, and before anything was published, its first build was found to miscompile VB.Next record value equality on modern .NET. With net10.0 or net11.0 reference assemblies, the generated `Equals` of a `Record Class` or `Record Structure` compared none of its members, so any two values of the same record type were reported equal, and the generated `GetHashCode` returned 0 for every value. That candidate was never published. This defect was found during unpublished Preview 4 preparation and **is not present in Preview 3**: Preview 3 compiles record equality correctly. Preview 4 is built with the correction (`95164405f72`) and with permanent tests that compile records against both .NET Framework and modern .NET reference assemblies (`2498117029b`).

Preview 4 also contains the other accepted nullable-analysis corrections made since Preview 3: tuple and generic annotation ownership in metadata, per-thread analysis state (the same warnings under concurrent and sequential compilation), nullable annotations in object-creation, array-creation, and cast type contexts, `NotNull` flow state for array creation, and parsing of `?` on an array type before a declaration initializer. Preview 4 adds no new language feature and no new syntax, and it does not change language-version mapping.

## Requirements

- Windows, with .NET Framework 4.7.2 or later. `vbc.exe` is a .NET Framework program, whichever framework the project targets.
- A Microsoft .NET SDK, installed separately. SDK 10.0.403 is the clean-machine configuration that was tested.

## ZIP

1. Check `VbNext-1.0.0-preview.4-win-net472.zip` against the SHA-256 below.
2. Extract it and, if Windows blocked the download, run `Get-ChildItem -Recurse | Unblock-File` in that folder.
3. Import `VbNext.Toolset.props` from `Directory.Build.props` and `VbNext.Toolset.targets` from `Directory.Build.targets`.
4. Set `LangVersion` to `vbnext` in the Visual Basic project.
5. Build with `dotnet build`. The sample is `samples\HelloVbNext\HelloVbNext.vbproj`.

To remove it, delete the two imports. An ordinary Visual Basic project then builds with the SDK compiler, and `vbnext` is rejected.

## NuGet

Add a package reference to `VbNext.Compilers.Toolset` version `1.0.0-preview.4` with `PrivateAssets="all"`, and set `LangVersion` to `vbnext`. With Central Package Management, put the version only in `Directory.Packages.props`. Use either the ZIP imports or the package, not both. To remove the package, delete the reference and restore.

The package changes which command-line compiler builds the project. **It does not install or update Visual Studio language services**, and it does not include a Visual Studio extension.

## Nullable reference annotations

`String?` is a nullable reference annotation only with `LangVersion` `vbnext` and `/nullable:enable`. The stock SDK does not pass `<Nullable>enable</Nullable>` to `vbc`; put `/nullable:enable` in a response file and name it with `CompilerResponseFile`. `Integer?` stays `Nullable(Of Integer)` on every language version.

## What was checked

On the maintainer's development machine, with the frozen Preview 4 ZIP and package:
- The Preview 4 compiler compiled every Preview 3 stack-overflow reproduction that the Preview 3 compiler overflowed on. That covers constructors and initializers with the generated `My` code, for .NET Framework and for SDK-style net10.0 projects, and method-call chains up to 4,000 members deep.
- Record value equality was checked on .NET Framework 4.8, .NET 10 and .NET 11 reference assemblies, through the ZIP and through the NuGet package.
- The compiler release test suites reported 0 failures. That covers 33,061 .NET Framework-hosted tests (32,771 passed, 290 skipped) and 19,270 .NET 10-hosted tests (19,050 passed, 220 skipped).
- The packaged validation script passed every check, and the HelloVbNext sample printed its complete expected output.

On a clean Windows machine (Windows Sandbox, networking off, no earlier .NET install) with only SDK 10.0.403, the frozen ZIP and package passed the Preview 4 clean-machine check: 76 passed, 0 failed, 0 blocked, and 6 not applicable. It checked the artifact hashes, the ZIP compiler and its version, the complete HelloVbNext output through the ZIP and through a fresh local-feed restore of the package, record value equality on .NET 10 with 0 failures, the constructor, initializer and deep method-call chain reproductions, `vbnext` opt-in with `17.13`, `default` and `latest` isolation, removal of the toolset, application output, and compilation against the in-box .NET Framework assemblies. In the same environment the published Preview 3 compiler still overflowed on those reproductions. The not-applicable rows are .NET 11, the original .NET Framework 4.7 runtime, a separate `net48` restore, Windows Forms and WPF execution, and Visual Studio designers. These checks do not make this a general-availability release.

## Known limitations

- Windows only. The compiler is an unsigned .NET Framework program. The checksum is an integrity check, not a publisher signature.
- The assemblies keep the Roslyn names and assembly version `42.42.42.42`. `vbc /version` prints `1.0.0-preview.4 (<developer build>)`.
- Visual Studio does not provide a complete VB.Next editor, designer, debugger, Edit and Continue, or Hot Reload experience (the IDE-3 boundary). No public Visual Studio extension is distributed (the IDE-4 boundary). The corrected editor services exist only in an experimental developer deployment.
- Extract Method on a selection whose only VB.Next content is a nullable annotation is an accepted, deferred limitation of that experimental editor work.
- `net48` needs the .NET Framework reference assemblies. The clean SDK 10.0.403 install used for the check did not contain them. Compiling against the .NET Framework 4.7 reference assemblies does not show that an application ran on an original CLR 4.7 installation.
- Razor, VBHTML, and MAUI are not part of this preview.

## Feedback

Report VB.Next issues at https://github.com/Dark-MatterSoftware/roslyn/issues. Include `VERSION.txt`, `dotnet --version`, and a small project that shows the problem. Do not report VB.Next problems to Microsoft.

## Provenance and checksum

- Compiler construction commit: `1654e94a2d56cba858ded683ee8f2e944540c11f`
- Packaging-input commit: `1654e94a2d56cba858ded683ee8f2e944540c11f`
- `VbNext-1.0.0-preview.4-win-net472.zip`, 9,994,303 bytes
- SHA-256: `6fa2c6ac3ca31d22df652e1e10303d472fb71dac5b3da896f1a4438691b8238c`
- NuGet package: `VbNext.Compilers.Toolset` `1.0.0-preview.4`
- Frozen package SHA-256 (before NuGet.org repository signing): `839165c66bca56a71239ead03c0a945f66cf491b89d67e917b8da8f54faed526`
