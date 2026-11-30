# Vb.Next 1.0.0-preview.1

**Vb.Next** is an independent community fork of Roslyn. It is not affiliated with, endorsed by, or supported by Microsoft. This package is not an official Microsoft compiler distribution. See `NOTICE.md`.

Desktop Preview 1 is a Windows compiler toolset for the opt-in language version `vbnext`. It is a preview for trying that language from the command line. It is not a production release, and it does not include a Visual Studio extension.

Setting `LangVersion` alone does not select this compiler. A project uses the ordinary compiler until it imports this toolset. Importing the toolset selects the compiler. `LangVersion` then selects the language. `TargetFramework` selects the reference assemblies used to compile. The runtime that executes the built application is a separate choice, made by the SDK or by the machine where the application runs.

## Requirements

- Windows, with .NET Framework 4.7.2 or later. `vbc.exe` is a .NET Framework program, whichever framework the project targets.
- A Microsoft .NET SDK, installed separately. The SDK supplies MSBuild and the Visual Basic build task. This package does not include or replace the SDK.

The release checks use the installed SDK 10.0.400, SDK 11.0.100, SDK 11.0.100-rc.2.26504.105, and Visual Studio 2026 Community MSBuild 18. The clean-machine check, when it can run, uses the existing .NET SDK 10.0.403 installer in Windows Sandbox. Other SDK bands are untested.

## Contents

| Path | Contents |
| --- | --- |
| `VbNext.Toolset.props` | Imported early. Finds `compiler\net472` beside this file and turns off the shared compiler server |
| `VbNext.Toolset.targets` | Imported late. Sets `VbcToolPath` and `VbcToolExe` to that compiler |
| `compiler\net472\` | `vbc.exe` and the compiler assemblies it needs |
| `samples\HelloVbNext\` | A sample console app |
| `VERSION.txt` | Package commit and compiler informational version |
| `MANIFEST.sha256` | SHA-256 of every other file in this folder |
| `LICENSE.txt`, `THIRD-PARTY-NOTICES.txt`, `NOTICE.md` | License and notices |

The checksum file published beside the ZIP is `VbNext-1.0.0-preview.1-SHA256SUMS.txt`. This Preview 1 distribution is unsigned. A strong-name token on a compiler assembly is not an Authenticode signature.

## Install

1. Check the ZIP: `Get-FileHash VbNext-1.0.0-preview.1-win-net472.zip -Algorithm SHA256`. The hash must match `VbNext-1.0.0-preview.1-SHA256SUMS.txt`.
2. Extract the ZIP to any folder, including a path that contains spaces. Example: `C:\Tools\Vb.Next Preview`.
3. If Windows marked the download as coming from the internet, run `Get-ChildItem -Recurse | Unblock-File` in that folder.

No machine-wide SDK, MSBuild, or Visual Studio change is required. Other projects stay on their ordinary compiler until they import these files.

## Use

Import `VbNext.Toolset.props` from a `Directory.Build.props`, and `VbNext.Toolset.targets` from a `Directory.Build.targets`, in the project folder or a folder above it:

```xml
<!-- Directory.Build.props -->
<Project>
  <Import Project="C:\Tools\Vb.Next Preview\VbNext-1.0.0-preview.1\VbNext.Toolset.props" />
</Project>
```

```xml
<!-- Directory.Build.targets -->
<Project>
  <Import Project="C:\Tools\Vb.Next Preview\VbNext-1.0.0-preview.1\VbNext.Toolset.targets" />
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

`VERSION.txt` names the package commit and the compiler informational version. The compiler construction commit is the suffix of that informational version. Those commits are not the same value. To check the compiler bytes, compare `compiler\net472\vbc.exe`, `Microsoft.CodeAnalysis.dll`, and `Microsoft.CodeAnalysis.VisualBasic.dll` with `MANIFEST.sha256`.

## Remove

Delete the two `Import` lines. Delete `LangVersion` `vbnext` if the ordinary compiler should not be asked for that version. The project then builds with the SDK's compiler, which rejects `vbnext`. Deleting the extracted folder removes the toolset from the machine. No other uninstall step is required.

## What this preview compiles

The packaged compiler accepts ordinary Visual Basic and, with `LangVersion` `vbnext`, the VB.Next syntax that the frozen desktop language implementation contains. The checked project types are a console app, a class library, Windows Forms, WPF, a mixed Visual Basic and C# solution, and a traditional .NET Framework project. The checked targets are the .NET Framework 4.7 reference assemblies, .NET Framework 4.7.2, .NET Framework 4.8, .NET Standard 2.0, .NET 10, and .NET 11. Those checks used SDK 10.0.400, SDK 11.0.100, SDK 11.0.100-rc.2.26504.105, and Visual Studio 2026 MSBuild 18.12.3.55912. Windows Forms and WPF were compiled and started as short processes. That is not Visual Studio designer verification.

Compiling against the .NET Framework 4.7 reference assemblies does not show that the application ran on an original CLR 4.7 installation. A successful build is a successful build. Execution is claimed only where a program was actually run.

## Known limitations

- Windows only.
- No Visual Studio IDE integration is included. In an ordinary Visual Studio editor, `vbnext` syntax can show squiggles even when this compiler builds the project.
- Edit and Continue, Hot Reload, designers, publishing, and a general claim of compatibility with every existing application are outside this package's verified scope.
- A WPF project that targets `net48` can need an explicit `mscorlib` reference under `dotnet build`, with this compiler and with the SDK compiler.
- `String?` is a nullable reference annotation only when `LangVersion` is `vbnext` and the compiler is given `/nullable:enable`. The stock SDK does not pass `<Nullable>enable</Nullable>` to `vbc`. Put `/nullable:enable` in a response file and name that file with `CompilerResponseFile`. Without the switch, `String?` is rejected with BC33101 because `?` is the value-type nullable form. `Integer?` remains `Nullable(Of Integer)` on `17.13` and on `vbnext`.
- The compiler assemblies keep the names `Microsoft.CodeAnalysis` and `Microsoft.CodeAnalysis.VisualBasic`, assembly version `42.42.42.42`, and the Roslyn public key token. They are loaded by this folder's `vbc.exe`. Those names do not mean Microsoft produced this build.
- The files are unsigned.

## Unsupported

- Linux and macOS. `vbc.exe` is a .NET Framework program.
- A custom .NET SDK, a NuGet compiler package, and a VSIX. Those are later release tracks.
- Replacing the C# compiler.
- Machine-wide installation into a Visual Studio or SDK directory.
- Production use. This is Desktop Preview 1.
