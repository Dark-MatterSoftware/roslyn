# Vb.Next 1.0.0-preview.5

**Vb.Next** is an independent community fork of Roslyn. It is not affiliated with, endorsed by, or supported by Microsoft. This package is not an official Microsoft compiler distribution. See `NOTICE.md`.

Preview 5 is a Windows compiler toolset preview for the opt-in language version `vbnext`. It is a preview for trying that language from the command line and from SDK-style projects. It is not a production 1.0 release. This compiler ZIP does not bundle a Visual Studio extension; standalone Visual Studio integration is distributed separately as `VbNext-VS-1.0.0-preview.5-win-x64.zip` (internal VSIX version `1.0.0.5`).

The same compiler is distributed as this ZIP and as the NuGet package `VbNext.Compilers.Toolset` version `1.0.0-preview.5`. Use one of those, not both, in a project.

Setting `LangVersion` alone does not select this compiler. A project uses the ordinary compiler until it imports this toolset or references that package. The toolset selects the compiler. `LangVersion` then selects the language. `TargetFramework` selects the reference assemblies used to compile. The runtime that executes the built application is a separate choice, made by the SDK or by the machine where the application runs.

## Requirements

- Windows, with .NET Framework 4.7.2 or later. `vbc.exe` is a .NET Framework program, whichever framework the project targets.
- A Microsoft .NET SDK, installed separately. The SDK supplies MSBuild and the Visual Basic build task. This package does not include or replace the SDK.

## Contents

| Path | Contents |
| --- | --- |
| `VbNext.Toolset.props` | Imported early. Finds `compiler\net472` beside this file and turns off the shared compiler server |
| `VbNext.Toolset.targets` | Imported late. Sets `VbcToolPath` and `VbcToolExe` to that compiler |
| `compiler\net472\` | `vbc.exe` and the compiler assemblies it needs |
| `samples\HelloVbNext\` | A sample console app |
| `VERSION.txt` | Package commit, compiler informational version, and compiler construction commit |
| `MANIFEST.sha256` | SHA-256 of every other file in this folder |
| `LICENSE.txt`, `THIRD-PARTY-NOTICES.txt`, `NOTICE.md` | License and notices |

The checksum file published beside the ZIP is `VbNext-1.0.0-preview.5-SHA256SUMS.txt`. This distribution is unsigned. A strong-name token on a compiler assembly is not an Authenticode signature. The manifest check compares file bytes. It does not authenticate a publisher.

`VERSION.txt` names the package commit and the compiler informational version. The compiler construction commit is the suffix of that informational version. Those commits are not the same value when a documentation-only commit follows construction.

## Install

1. Check the ZIP: `Get-FileHash VbNext-1.0.0-preview.5-win-net472.zip -Algorithm SHA256`. The hash must match `VbNext-1.0.0-preview.5-SHA256SUMS.txt`.
2. Extract the ZIP to any folder, including a path that contains spaces. Example: `C:\Tools\Vb.Next Preview`.
3. If Windows marked the download as coming from the internet, run `Get-ChildItem -Recurse | Unblock-File` in that folder.

No machine-wide SDK, MSBuild, or Visual Studio change is required. Other projects stay on their ordinary compiler until they import these files.

## Use

Import `VbNext.Toolset.props` from a `Directory.Build.props`, and `VbNext.Toolset.targets` from a `Directory.Build.targets`, in the project folder or a folder above it:

```xml
<!-- Directory.Build.props -->
<Project>
  <Import Project="C:\Tools\Vb.Next Preview\VbNext-1.0.0-preview.5\VbNext.Toolset.props" />
</Project>
```

```xml
<!-- Directory.Build.targets -->
<Project>
  <Import Project="C:\Tools\Vb.Next Preview\VbNext-1.0.0-preview.5\VbNext.Toolset.targets" />
</Project>
```

Use the path where you extracted the package. In an SDK-style project, the targets file must be imported from `Directory.Build.targets`. Importing it at the end of the project file is too early, because the SDK's targets are imported after the project.

Then select the language in the Visual Basic project:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <LangVersion>vbnext</LangVersion>
  </PropertyGroup>
</Project>
```

`vbnext` is required for VB.Next syntax. `17.13`, `default`, and `latest` stay Visual Basic 17.13. The build stops before it compiles if the targets file was not imported, or if another import points the project at a different Visual Basic compiler.

Import the toolset only into Visual Basic projects. It sets `UseSharedCompilation` and `UseHostCompilerIfAvailable` to false, which also turns off the compiler server for a C# project that imports it. A C# project that does not import the toolset keeps the SDK's C# compiler.

To build and run the sample with an SDK that can execute `net10.0`:

```powershell
dotnet run --project samples\HelloVbNext\HelloVbNext.vbproj
```

The sample's own `Directory.Build.props` and `Directory.Build.targets` import the toolset by a relative path, so the sample does not need `VbNextCompilerDir`.

To use a different Vb.Next compiler on purpose, set `VbNextCompilerDir` to that compiler's directory before these imports. Do not combine this ZIP with a `PackageReference` to `VbNext.Compilers.Toolset`. The build stops and names both toolsets.

## Remove

Delete the two `Import` lines. Delete `LangVersion` `vbnext` if the ordinary compiler should not be asked for that version. The project then builds with the SDK's compiler, which rejects `vbnext`. Deleting the extracted folder removes the toolset from the machine. No other uninstall step is required.

## Nullable annotations

`Integer?` is `Nullable(Of Integer)` on `17.13` and on `vbnext`. `String?` is a nullable reference annotation only when `LangVersion` is `vbnext` and the compiler is given `/nullable:enable`. The stock SDK does not pass `<Nullable>enable</Nullable>` to `vbc`. Put `/nullable:enable` in a response file and name that file with `CompilerResponseFile`. Without the switch, `String?` is rejected with BC33101.

## What this preview compiles

The packaged compiler accepts ordinary Visual Basic and, with `LangVersion` `vbnext`, the VB.Next syntax in the frozen desktop language implementation. Supported project types include console apps, class libraries, Windows Forms, WPF, mixed Visual Basic and C# solutions, and traditional .NET Framework projects. Supported targets include .NET Framework 4.7 reference assemblies, .NET Framework 4.7.2, .NET Framework 4.8, .NET Standard 2.0, .NET 10, and .NET 11 where the installed SDK provides those packs. A successful compile is not a claim that the program ran, and it is not Visual Studio designer verification.

Compiling against the .NET Framework 4.7 reference assemblies does not show that the application ran on an original CLR 4.7 installation.

## Known limitations

- Windows only.
- This compiler ZIP does not bundle Visual Studio IDE integration. In an ordinary Visual Studio editor, `vbnext` syntax can show squiggles even when this compiler builds the project. Standalone Visual Studio integration is distributed separately via `VbNext-VS-1.0.0-preview.5-win-x64.zip` (isolated `VbNext` hive only on verified VS 18.13 hosts).
- Edit and Continue, Hot Reload, designers, and debugging are not claims of this standalone compiler ZIP.
- Traditional non-SDK Visual Basic projects storing `<LangVersion>vbnext</LangVersion>` receive the Microsoft legacy project-system warning (`msvbprj.dll` / `msvbprjui.dll`). This is an accepted compatibility qualification; see `docs/vbnext-preview5-release-notes.md`.
- `String?` needs `vbnext` and `/nullable:enable`, as above.
- The compiler assemblies keep the names `Microsoft.CodeAnalysis` and `Microsoft.CodeAnalysis.VisualBasic`, assembly version `42.42.42.42`, and the Roslyn public key token. They are loaded by this folder's `vbc.exe`. Those names do not mean Microsoft produced this build.
- `compiler\net472` includes `Microsoft.CodeAnalysis.ExternalAccess.RazorCompiler.dll` because the compiler build references it. That file does not add Razor, VBHTML, or MAUI support.
- The files are unsigned. One build does not establish that a second build produces the same bytes.

## The NuGet package

`VbNext.Compilers.Toolset` version `1.0.0-preview.5` carries this same compiler for SDK-style projects that use `PackageReference` and `PrivateAssets="all"`. `packages.config` is not supported. Central Package Management puts the version in `Directory.Packages.props`. See the package README for restore, removal, and the conflict with this ZIP.
