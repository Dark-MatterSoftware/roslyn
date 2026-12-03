# Compiling a project with Vb.Next

**Vb.Next** is an independent community effort. It is not affiliated with, endorsed by, or supported by Microsoft.

The .NET SDK compiles Visual Basic with the compiler it ships. That compiler rejects `LangVersion` `vbnext`. `vbnext/VbNext.Toolset.props` and `vbnext/VbNext.Toolset.targets` point the SDK's `Vbc` task at the compiler built from this repo instead. No package is involved, so nothing here can replace the Microsoft compiler by accident.

## Build the compiler

From the repo root:

```powershell
dotnet build src\Compilers\VisualBasic\vbc\AnyCpu\vbc.csproj -c Release -f net472
```

This writes `artifacts\bin\vbc\Release\net472\vbc.exe`. Rebuild it after pulling new compiler changes.

## Use it from a project

Import `VbNext.Toolset.props` early, from a `Directory.Build.props`, and `VbNext.Toolset.targets` late, from a `Directory.Build.targets`, in the project's folder or a folder above it:

```xml
<!-- Directory.Build.props -->
<Project>
  <Import Project="C:\path\to\VB.Next\vbnext\VbNext.Toolset.props" />
</Project>
```

```xml
<!-- Directory.Build.targets -->
<Project>
  <Import Project="C:\path\to\VB.Next\vbnext\VbNext.Toolset.targets" />
</Project>
```

Then set the language version in the project:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net11.0</TargetFramework>
    <LangVersion>vbnext</LangVersion>
  </PropertyGroup>
</Project>
```

The targets file must be read after the SDK's Visual Basic targets. MSBuild files read before them, such as the per-user `ImportBefore` files of the RoslynDev compiler extension, can change the compiler path. A `Directory.Build.targets` is late enough. The end of a project file with an `Sdk` attribute is not, because the SDK's targets are imported after it.

Set `VbNextCompilerDir` before the props import to use a `vbc.exe` from another folder. Without it, the props uses a `compiler\net472` folder beside itself, as in the release ZIP, and then the compiler built in this repo. The build stops with an error, before it compiles, if `vbc.exe` is missing, if the targets file was not imported, or if a later import points `VbcToolPath` or `VbcToolExe` at another compiler.

`vbnext/samples/HelloVbNext` is a working example. Its `Directory.Build.props` and `Directory.Build.targets` import the toolset, so it builds on its own:

```powershell
dotnet run --project vbnext\samples\HelloVbNext\HelloVbNext.vbproj
```

The sample targets `net10.0`, so running it needs a .NET 10 runtime. The SDK that `global.json` pins in `%LOCALAPPDATA%\dotnet-vbnext` does not contain the .NET 10 runtime: it builds the sample but cannot run it. Run it with the installed stock .NET 10 SDK and runtime, for example `& 'C:\Program Files\dotnet\dotnet.exe' vbnext\samples\HelloVbNext\bin\Debug\net10.0\HelloVbNext.dll`.

`vbnext/packaging/New-VbNextPreviewPackage.ps1` builds the preview ZIP in `artifacts\vbnext-release`, and `vbnext/packaging/validation/` checks an extracted ZIP; see `docs/vbnext-release-plan.md`.

## What the toolset sets

| Property | Value | Why |
| --- | --- | --- |
| `VbcToolPath`, `VbcToolExe` | The Vb.Next `vbc.exe`, set in `VbNext.Toolset.targets` | The `Vbc` task runs this compiler. |
| `UseSharedCompilation` | `false` | The SDK's compiler server would compile with the SDK's compiler. |
| `UseHostCompilerIfAvailable` | `false` | Visual Studio's in-process compiler would compile with the Roslyn build inside Visual Studio. |

Analyzers stay on. The sample builds with `-p:AnalysisMode=All`, which turns on every .NET analyzer.

## Public Preview 3

Preview 3 is a published compiler distribution. It is not an editor, and it is not the compiler currently built from this repository.

- GitHub release: `https://github.com/Dark-MatterSoftware/roslyn/releases/tag/vbnext-v1.0.0-preview.3`
- NuGet toolset: `https://www.nuget.org/packages/VbNext.Compilers.Toolset/1.0.0-preview.3`
- The release also contains a standalone compiler ZIP. That ZIP is the frozen compiler, not a Visual Studio extension.
- A repository build of `vbc.exe` can be newer than the frozen Preview 3 compiler. Do not treat those binaries as the same compiler.
- The experimental Visual Studio compiler extension, language service, and out-of-process analysis host are a separate deployment into an experimental hive. Installing the NuGet package does not install them.

`LangVersion` must be `vbnext` for the new syntax. `default` and `latest` stay on Visual Basic 17.13. An ordinary project that does not reference the toolset keeps the SDK compiler. A project that references `VbNext.Compilers.Toolset` uses that package's compiler for its own build. The selection is project-local: `VbcToolPath` stays empty for an ordinary Visual Basic project, and an ordinary C# project keeps its compiler and shared compilation.

The published Preview 3 package does not forward a property-only `<Nullable>enable</Nullable>` on an ordinary SDK build. The supported package configuration is a compiler response file:

```xml
<PropertyGroup>
  <LangVersion>vbnext</LangVersion>
  <Nullable>enable</Nullable>
  <CompilerResponseFile>nullable.rsp</CompilerResponseFile>
</PropertyGroup>
```

`nullable.rsp` contains `/nullable:enable`. The last `/nullable:` switch wins. The experimental RoslynDev targets forward `<Nullable>` when `RoslynHive` is set. That forwarding is not in the published package. It is input for a later coordinated distribution. Preview 3 has not been rebuilt or republished for it.

## Visual Studio

An ordinary build in Visual Studio uses the same project compiler selection as `dotnet build`. The editor in a normal Visual Studio instance does not load this repository's language service.

### Experimental editor

IDE-1 is accepted. In the experimental Insiders hive, classification, completion, Quick Info, and Go To Definition were observed, and Visual Basic 17.13 reports `BC36716` for `Into`. IDE-2 verified nullable Quick Info, nullable diagnostics including `BC42512`, formatting of index and range syntax, and cross-project navigation to a nullable signature. Those are representative Visual Studio checks plus the automated editor suites. They are not a claim that every editor interaction was exercised by hand, and they are not stable production Visual Studio support. On December 2, 2026, the owner formally closed IDE-2 after an owner-supervised session in the experimental Insiders hive (12 of 12 stages passed within their documented evidence scope); that closure is not a public Visual Studio distribution, installation, update or rollback claim. See [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md#ide-2-formal-closure-t455u).

Automated refactoring and code-fix suites passed. A live Extract Method edit and a live code fix were not part of that Visual Studio session. The live rename of a nullable local updated both uses and kept `As String?`, but the committed name was not the name that was typed. The workspace rename test is the reliable result for the requested name.

WinForms designers, WPF designers, debugger integration, Watch, Immediate, Edit and Continue, and Hot Reload are IDE-3 and are not accepted. An earlier observation that Insiders Hot Reload did not load the repository language service is historical evidence in `docs/vbnext-wave34-validation.md`. It is not current debugger or Hot Reload acceptance. Public VSIX installation is IDE-4 and is not accepted.

The expression evaluator extension is deployed with the other three so the experimental hive has one source baseline. Deploying it does not accept Watch or Immediate.

### Which instance a deploy goes to

The extension projects deploy into `%LOCALAPPDATA%\Microsoft\VisualStudio\18.0_<instance id><root suffix>`. `eng\build.ps1` does not check the channel. Use `vbnext\Deploy-VbNextExtensions.ps1` instead. It selects Insiders by channel ID `VisualStudio.18.Preview` and refuses a Release instance or another installation path. The approved experimental instance in the recorded verification is `e34b10de`, root suffix `RoslynDev`, hive `18.0_e34b10deRoslynDev`.

The root suffix is one identifier such as `RoslynDev`. Both scripts reject an empty or whitespace suffix, a suffix that would select the normal hive, and a suffix containing a path separator, `.`, or another character that can escape the hive name. `RoslynDev` remains valid. The helper is `vbnext\VbNext.VisualStudio.ps1`.

### Deploy

The script checks that its MSBuild is inside the selected Insiders installation, pins `DeployTargetInstanceId`, and imports a guard through `CustomAfterMicrosoftCommonTargets`. The guard runs after the deployment folder is resolved and before files are copied. It fails unless the MSBuild, instance, installation directory, root suffix, and deployment folder all belong to the selected experimental hive, and it blocks `CopyVsixExtensionFiles`. Each extension build runs in its own process. The script restores that process environment afterwards.

Before and after each build it compares every Visual Studio hive except the selected experimental hive. That includes the Insiders normal hive, other Insiders experimental hives, and hives of other instances. For each of those hives it hashes the files under `Extensions\Microsoft` and records the total size of the other files under `Extensions`. It does not hash MEF caches, settings, or the rest of the hive, so this is not a byte-for-byte check of the whole hive. A change in the recorded stamp stops the deploy. The script does not delete or repair a hive. Activity in a normal Visual Studio instance can change that hive's extensions while a deploy is running; the script then stops, and the difference has to be read as a change, not automatically as deploy damage.

`-DryRun` prints the instance, guard, environment, protected hives, and commands. It does not build, deploy, or change the process environment.

```powershell
.\vbnext\Deploy-VbNextExtensions.ps1 -DryRun
.\vbnext\Deploy-VbNextExtensions.ps1
```

The rollback copy taken before the experimental deployment remains the recovery point for the RoslynDev hive. These scripts do not restore it.

### Launch

```powershell
.\vbnext\Start-VbNextVisualStudio.ps1 -DryRun
.\vbnext\Start-VbNextVisualStudio.ps1
```

The launcher uses the same Insiders selection and root-suffix rule. For the child process it sets `DOTNET_ROOT`, `DOTNET_MSBUILD_SDK_RESOLVER_CLI_DIR`, `DOTNET_MULTILEVEL_LOOKUP`, `PATH`, and `RoslynHive`. `RoslynHive` is `VisualStudio.<major>.0_<instance id><root suffix>`, taken from the selected installation rather than a hardcoded instance. The calling PowerShell process gets the previous value of each of those five variables back after a successful launch, a failed launch, and a dry run. A variable that was absent stays absent. User and machine environment variables are not changed.

`-DryRun` prints the instance and command and changes nothing. Pass `-Project` to open a project. The SDK directory is the repository build SDK in `%LOCALAPPDATA%\dotnet-vbnext`. It is not a product VB.Next SDK. No custom .NET SDK has been authorized.

A normal Visual Studio instance, and any experimental hive other than the one just launched, is left alone. The launcher does not deploy.

The four deployed extensions are the compiler extension, the out-of-process analysis host, the language service, and the expression evaluator. The packages this repo builds against are Visual Studio 18.12 (`VisualStudioEditorPackagesVersion` in `eng/Packages.props`). An older Visual Studio can fail to load those parts.

`/p:SkipRuntimesInstall=true` skips a test runtime the extensions do not need. A path that contains a space still has to be quoted by the build steps that consume it. A build from a substituted drive letter can leave that path in `artifacts\obj`, and a later build from the real path can then fail. Those caches are regenerated after the stale folders are removed. The historical Hot Reload observation is in `docs/vbnext-wave34-validation.md` and is not IDE-3 acceptance.
