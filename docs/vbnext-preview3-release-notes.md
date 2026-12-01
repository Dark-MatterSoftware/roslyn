# VB.Next 1.0.0 Preview 3

Release title: **VB.Next 1.0.0 Preview 3**. Tag: `vbnext-v1.0.0-preview.3`, annotated on this publication commit of `vbnext/main`. This is a pre-release.

---

**Vb.Next** is an independent community project that extends Visual Basic. It is built on the open-source Roslyn compiler and is not affiliated with, endorsed by, or supported by Microsoft. This is not an official Microsoft compiler distribution.

Preview 3 publishes one accepted compiler in two forms: a Windows ZIP and the NuGet package `VbNext.Compilers.Toolset` version `1.0.0-preview.3`. New Visual Basic forms are available only when a project sets `LangVersion` to `vbnext` and selects this compiler. `17.13`, `default`, and `latest` stay Visual Basic 17.13.

This is a preview for trying the language from the command line and from SDK-style projects. It is not VB.Next 1.0, and it is not a production release.

## What this preview is for

- The same compiler bytes in the ZIP and in the NuGet package.
- Project-local activation. The .NET SDK is not replaced, and projects that do not opt in keep the SDK compiler.
- Removal that returns a project to the SDK compiler.
- A clean-machine check of that compiler on Windows with SDK 10.0.403.

The language forms themselves are the accepted VB.Next work already in this repository. The feature inventory is [docs/vbnext-missing-features.md](https://github.com/Dark-MatterSoftware/roslyn/blob/vbnext/main/docs/vbnext-missing-features.md). Preview 3 does not claim that every C# feature has a Visual Basic equivalent.

## Requirements

- Windows, with .NET Framework 4.7.2 or later.
- A Microsoft .NET SDK, installed separately. SDK 10.0.403 is the clean-machine configuration that was tested.

## ZIP

1. Check `VbNext-1.0.0-preview.3-win-net472.zip`. Its SHA-256 is below.
2. Extract it and, if Windows blocked the download, run `Get-ChildItem -Recurse | Unblock-File` in that folder.
3. Import `VbNext.Toolset.props` from `Directory.Build.props` and `VbNext.Toolset.targets` from `Directory.Build.targets`.
4. Set `LangVersion` to `vbnext` in the Visual Basic project.
5. Build with `dotnet build`. The sample is `samples\HelloVbNext\HelloVbNext.vbproj`.

To remove it, delete those two imports. An ordinary Visual Basic project then builds with the SDK compiler, and `vbnext` is rejected.

## NuGet

Add a package reference to `VbNext.Compilers.Toolset` version `1.0.0-preview.3` with `PrivateAssets="all"`. Set `LangVersion` to `vbnext`. With Central Package Management, put the version only in `Directory.Packages.props`.

Use either the ZIP imports or the package, not both. Using both stops the build and names the two toolsets.

To remove the package, delete the reference and restore. The SDK compiler is used again.

## What was checked

On a clean Windows machine with only SDK 10.0.403, the frozen ZIP and package passed the Preview 3 clean-machine check: 40 passed, 0 failed, 0 blocked, and 6 not applicable. The not-applicable rows are .NET 11, the original .NET Framework 4.7 runtime, a separate `net48` restore, Windows Forms and WPF execution, and Visual Studio designers. Development-machine checks of the same bytes also passed. Those checks do not make this a general-availability release.

## Known limitations

- Windows only. The compiler is an unsigned .NET Framework program. The checksum is an integrity check, not a publisher signature.
- The assemblies keep the Roslyn names and assembly version `42.42.42.42`. `vbc /version` prints `1.0.0-preview.3 (<developer build>)`. The full product version names the compiler construction commit.
- Visual Studio does not provide a complete VB.Next editor, designer, debugger, or Hot Reload experience. No Visual Studio extension is in this release.
- `net48` needs the .NET Framework reference assemblies. The clean SDK 10.0.403 install used for the check did not contain them.
- Razor, VBHTML, and MAUI are not part of this preview.

## Feedback

Report Vb.Next issues at https://github.com/Dark-MatterSoftware/roslyn/issues. Include `VERSION.txt`, `dotnet --version`, and a small project that shows the problem. Do not report Vb.Next problems to Microsoft.

A security problem that appears only with this compiler or with `LangVersion` `vbnext` can be reported privately at https://github.com/Dark-MatterSoftware/roslyn/security/advisories/new. A problem that also occurs with Microsoft's compiler belongs to Microsoft, as `SECURITY.md` describes.

## Provenance and checksum

- Compiler construction commit: `05004873e854b2a09a7ed379a321a1c861cd8084`
- Packaging-input commit: `6c503a14abcc209c793b5476294e1bd501c94373`
- `VbNext-1.0.0-preview.3-win-net472.zip`, 9,977,927 bytes
- SHA-256: `0eb7454a3272b563b184384d99ff0ebf756d38716677807e4064d13ce6b39712`
- NuGet package: `VbNext.Compilers.Toolset` `1.0.0-preview.3`
- Frozen package SHA-256: `30562e8378af6fef9b74eccabc50e5ec8e5adbdaf544863682ec4bce7ecd2b83`
- Served package SHA-256: `b004c781784881a5edc0ff80ed67005fbd2f5c6e6631799e368fe1deae01849d`
- NuGet.org adds a repository signature. The 47 compiler files are unchanged.
