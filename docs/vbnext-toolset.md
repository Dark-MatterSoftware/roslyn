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

### Host profiles

The extension projects deploy into `%LOCALAPPDATA%\Microsoft\VisualStudio\18.0_<instance id><root suffix>`. `eng\build.ps1` does not check the channel. Use `vbnext\Deploy-VbNextExtensions.ps1` instead. The scripts select a host through a named profile in `vbnext\VbNext.VisualStudio.ps1`:

| Profile | Channel | Root suffix | Note |
| --- | --- | --- | --- |
| `Stable` | `VisualStudio.18.Release` | `VbNextStable` | Candidate host from IDE-3C-H2. |
| `Insiders` | `VisualStudio.18.Preview` | `RoslynDev` | Host of IDE-1, IDE-2 and IDE-3B. Version 18.14 is marked known incompatible (FC-18.14): deployment and ordinary or verification launches are refused. |

Every script call names the profile and the exact instance ID. Deployment also names the installation path, product ID and installation version. The instance must match all of them and the profile's channel. Nothing is chosen by newest version, there is no fallback to another instance, and `Stable` never falls back to `Insiders`. No machine-specific value is committed; it is passed as a parameter or read from the machine-local host pin.

The root suffix is one identifier such as `VbNextStable` or `RoslynDev`, and it must equal the profile's suffix. The scripts reject an empty or whitespace suffix, a suffix that would select the normal hive, and a suffix containing a path separator, `.`, or another character that can escape the hive name.

### Host pin

A deployment writes a machine-local pin to `%LOCALAPPDATA%\VbNext\hosts\<instance id><root suffix>.pin.json`. It is not part of the repository. It records the profile, instance, channel, product, path and exact version; the identities and SHA-256 of the in-box Roslyn assemblies, the managed project system and the host `devenv.exe.config`; the root suffix and hive; the source commit; the deployed compiler, workspace, language service and expression evaluator identities; the deployment inventory digest; the verification status; evidence references; the rollback location; and timestamps. The pin is schema-validated and written atomically. A missing, malformed, incomplete or mismatched pin fails closed. There is no switch that accepts an unverified host.

Verification status moves through `Unverified` (written by a deployment), `StaticChecked` (a static compatibility scan with no Blocking finding on a matching identity), `DiagnosticLaunched` (a verification or diagnostic launch on a matching identity) and `OwnerSmokeAccepted`. Only `Set-VbNextHostOwnerSmokeAccepted`, given the owner's explicit acceptance and the confirmation text `I ACCEPT OWNER SMOKE FOR <instance id><root suffix>`, records `OwnerSmokeAccepted`. No script records it automatically.

### Deploy

The script refuses a host version the profile marks known incompatible. It checks that its MSBuild is inside the selected installation, pins `DeployTargetInstanceId`, and imports a guard through `CustomAfterMicrosoftCommonTargets`. The guard runs after the deployment folder is resolved and before files are copied. It fails unless the MSBuild, instance, installation directory, root suffix, and deployment folder all belong to the selected experimental hive, and it blocks `CopyVsixExtensionFiles`. Each extension build runs in its own process. The script restores that process environment afterwards.

`-ExpectNewHive` refuses an existing local or roaming target hive. An existing hive without a pin is refused, and an existing pin is refused unless `-SupersedePin` is given. A real deployment requires a clean working tree, because it records the source commit. The host identity is captured before the builds and compared after them. `-InitialSnapshotDirectory` copies the new `Extensions\Microsoft` folder to a new folder and verifies it against the deployment inventory. That snapshot is a verified copy of the initial deployment, not a rollback copy of an earlier state. The pin is then written with status `Unverified`.

Before and after each build it compares every Visual Studio hive except the selected experimental hive. That includes normal hives, other experimental hives, and hives of other instances. For each of those hives it hashes the files under `Extensions\Microsoft` and records the total size of the other files under `Extensions`. It does not hash MEF caches, settings, or the rest of the hive, so this is not a byte-for-byte check of the whole hive. A change in the recorded stamp stops the deploy. The script does not delete or repair a hive.

`-DryRun` makes the same checks and prints the instance, host identity, guard, environment, protected hives, and commands. It does not build, deploy, write a pin, or change the process environment. A refusal is a refusal in a dry run too.

```powershell
.\vbnext\Deploy-VbNextExtensions.ps1 -HostProfile Stable -InstanceId <id> -InstallationPath <path> -ProductId <product> -InstallationVersion <version> -ExpectNewHive -DryRun
```

The rollback copies taken before the earlier Insiders deployments remain the recovery points for the `18.0_e34b10deRoslynDev` hive. These scripts do not restore, remove or archive a deployment, and a recovery copy of one instance is never applied to another instance.

### Static compatibility scan

```powershell
.\vbnext\Test-VbNextHostCompatibility.ps1 -HostProfile Stable -InstanceId <id> -OutputDirectory <new folder> [-RecordStaticChecked]
```

The scan compares the host installation with the deployment by metadata only: assembly identities, type identities including type forwarders, member signatures, binding redirects and codeBase targets, and MEF export contract types, in both directions. Findings are classified as Blocking, BoundedKnownLimitation:Razor, OutsideScanRoot, OutOfProcessComponent, Advisory or Advisory:BindingMergeUnknown, and every finding is reported. Before the first launch of a hive there is no merged `devenv.exe.config`, so shared-dependency retargets are reported as Advisory:BindingMergeUnknown and have to be checked again after that launch. A static scan does not establish runtime MEF composition or ServiceHub compatibility.

### Launch

```powershell
.\vbnext\Start-VbNextVisualStudio.ps1 -HostProfile Stable -InstanceId <id> -DryRun
.\vbnext\Start-VbNextVisualStudio.ps1 -HostProfile Stable -InstanceId <id> -VerificationLaunch -Reason '<why>'
```

An ordinary launch requires pin status `OwnerSmokeAccepted` and an exact match of the current host and deployment identity. `-VerificationLaunch` starts an unaccepted owner verification session: it requires a reason, recorded static compatibility evidence, and a matching identity, starts Visual Studio with `/log` and a new ActivityLog file, prints an unaccepted-session banner, and records the session in the pin. `-Diagnostic` is for investigating an unverified, changed or incompatible host: it requires a reason and the acknowledgement `DIAGNOSTIC <instance id><root suffix>`, prints and records every identity difference, and uses only the pinned experimental hive. It is not a general force-launch. `-DryRun` makes every check and prints the command and the ActivityLog file. It starts nothing and creates no folder, file, or pin record.

The devenv command line is `devenv.exe /rootSuffix <suffix> "<project or solution>" /log "<ActivityLog file>"`. `/log` takes the next argument as its log file and has to be the last switch ([devenv /Log](https://learn.microsoft.com/en-us/visualstudio/ide/reference/log-devenv-exe)), so the project comes first and `/log` gets its own file name. Before IDE-3C-H3-F1 the launcher put `/log` before the project, and Visual Studio wrote its ActivityLog over the project file. Verification and diagnostic launches write the ActivityLog to a new file, `%LOCALAPPDATA%\VbNext\hosts\logs\<instance id><root suffix>\ActivityLog-<mode>-<UTC time>-<random>.xml`, whose name never comes from the project. The launcher refuses the launch when that path would leave the folder, pass through a junction or symbolic link, not be a generated `.xml` name, equal the project or solution, or already exist. There is no parameter for another log path. The session record in the pin names the ActivityLog file. The session is not accepted when Visual Studio starts.

For the child process the launcher sets `DOTNET_ROOT`, `DOTNET_MSBUILD_SDK_RESOLVER_CLI_DIR`, `DOTNET_MULTILEVEL_LOOKUP`, `PATH`, and `RoslynHive`. `RoslynHive` is `VisualStudio.<major>.0_<instance id><root suffix>`, taken from the selected installation. The calling PowerShell process gets the previous value of each of those five variables back after a successful launch, a failed launch, and a dry run. A variable that was absent stays absent. User and machine environment variables are not changed. Pass `-Project` to open an existing `.vbproj`, `.csproj`, `.sln`, or `.slnx` file, or `-NoProject` to open nothing. Without either, the launcher opens `vbnext\samples\HelloVbNext\HelloVbNext.vbproj`. The SDK directory is the repository build SDK in `%LOCALAPPDATA%\dotnet-vbnext`. It is not a product VB.Next SDK. No custom .NET SDK has been authorized.

A normal Visual Studio instance, and any experimental hive other than the one launched, is left alone. The launcher does not deploy.

### Script tests

`vbnext\tests\Test-VbNextVisualStudioScripts.ps1` tests profile resolution, the root-suffix rule, pin validation and atomic writes, verification states and launch decisions with fixtures and mock instances. It points `LOCALAPPDATA` at a temporary folder for its pins and restores it afterwards. It does not launch Visual Studio or deploy.

`vbnext\tests\Test-VbNextLauncherArguments.ps1` tests the devenv command line and the ActivityLog destination. It reads the launcher's argument construction and functions with the PowerShell parser, splits each command line with the Windows command-line rules, and checks that the project or solution is opened rather than taken by `/log`, that `/log` is last with its own file, and that unsafe log paths are refused. Its fixture projects are empty files in a temporary folder. `-DefectOnly -LauncherPath <launcher>` runs only the construction tests against another copy of the launcher.

The four deployed extensions are the compiler extension, the out-of-process analysis host, the language service, and the expression evaluator. The packages this repo builds against are Visual Studio 18.12 (`VisualStudioEditorPackagesVersion` in `eng/Packages.props`). An older Visual Studio can fail to load those parts.

`/p:SkipRuntimesInstall=true` skips a test runtime the extensions do not need. A path that contains a space still has to be quoted by the build steps that consume it. A build from a substituted drive letter can leave that path in `artifacts\obj`, and a later build from the real path can then fail. Those caches are regenerated after the stale folders are removed. The historical Hot Reload observation is in `docs/vbnext-wave34-validation.md` and is not IDE-3 acceptance.
