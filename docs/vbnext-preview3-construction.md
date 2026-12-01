# Preview 3 construction runbook

This runbook is for this independent fork, which is not affiliated with, endorsed by, or supported by Microsoft. It was executed once on November 30, 2026, at `05004873e854b2a09a7ed379a321a1c861cd8084`. Sections 1 through 3 were run. Sections 4 through 6 were not. Do not run it again unless the owner authorizes another construction. Do not tag, upload, or publish from these steps.

The version rules are [vbnext-versioning-policy.md](vbnext-versioning-policy.md). The checks are [vbnext-preview3-verification.md](vbnext-preview3-verification.md).

## Baseline this procedure builds

Production compiler source, `eng/`, and `global.json` are unchanged from the frozen implementation `d45ed475fb3` through `c7d1c76b782a4dce62e1f4596d02ef2bd3cb6307`. The only production source change since the accepted compiler construction `ca782c5ee5993e6e03348cfe5c847d846a9e1fd3` is `src/Workspaces/SharedUtilitiesAndExtensions/Workspace/VisualBasic/Extensions/TypeSyntaxGeneratorVisitor.vb`. `vbc` does not compile that file. P1 test fixes at `b64b4bc58da8c15bc3a43159bf43fdaf0f5289ec` are test sources. From that commit to `c7d1c76b782` there is no change under `src/`, `eng/`, or `global.json`.

The construction commit is the published commit of this preparation, once `git diff d45ed475fb3 HEAD` for production compiler paths is still empty. Record that full commit. Do not build the dirty main checkout: protected owner files are modified there, and `New-VbNextPreviewPackage.ps1` rejects a non-dev version on a dirty tree.

Expected informational version: `1.0.0-preview.3+<that commit>`. Assembly version stays `42.42.42.42`. Token stays `31BF3856AD364E35`. The accepted `vbc /version` text is `1.0.0-preview.1 (<developer build>)`. The new text is `1.0.0-preview.3 (<developer build>)`.

No packaging-script change is required. The existing scripts already take the version, set the informational version, map source paths, refuse to replace artifacts, and scan for machine paths.

## Resource preflight

Dot-source `D:\Development\VBNext\Initialize-DevelopmentEnvironment.ps1`. Record C: and D: free space and free physical memory. Stop below 10 GiB free on C:. The operational target for Windows Sandbox is 8 GiB free physical memory, and Sandbox is not part of construction. Do not install an SDK. The compiler SDK is already `%LOCALAPPDATA%\dotnet-vbnext` and reports `11.0.100-rc.1.26425.128`, the pin in `global.json`.

## 1. Clean worktree

Add a worktree of the construction commit outside the dirty checkout. Confirm `git status` is empty there. Confirm the production compiler diff against `d45ed475fb3` is empty. Confirm `global.json` still pins `11.0.100-rc.1.26425.128`.

## 2. Build one compiler

From the worktree, with `DOTNET_INSTALL_DIR` set to `%LOCALAPPDATA%\dotnet-vbnext`:

```text
dotnet build src\Compilers\VisualBasic\vbc\AnyCpu\vbc.csproj -c Release -f net472 -p:InformationalVersion=1.0.0-preview.3+<40-character-commit> -p:DeterministicSourcePaths=true
```

Use that worktree's `dotnet.exe`, not another installed SDK. `DeterministicSourcePaths` is false by default in `eng/targets/Settings.props`. The property makes `Microsoft.Managed.Core.targets` set `PathMap` from source roots, which is what removed `D:\Development\VBNext\Repo` from the accepted compiler. Output is `artifacts\bin\vbc\Release\net472`. The build must not change tracked files.

`vbc` compiles `src/Compilers/VisualBasic/vbc`, references `Microsoft.CodeAnalysis.csproj`, `Microsoft.CodeAnalysis.VisualBasic.vbproj`, and, for `net472`, `Microsoft.CodeAnalysis.ExternalAccess.RazorCompiler.csproj`, and compiles the shared build-client sources. That is the closure to compare.

## 3. Accept the binary before packaging

Record, and stop if any check fails:

- `vbc.exe /version` prints `1.0.0-preview.3 (<developer build>)`.
- File product version of `vbc.exe`, `Microsoft.CodeAnalysis.dll`, and `Microsoft.CodeAnalysis.VisualBasic.dll` is exactly `1.0.0-preview.3+<construction-commit>`.
- Assembly version `42.42.42.42` and token `31BF3856AD364E35` on both compiler assemblies.
- 21 files and 13 culture folders, 47 files, matching the Preview 1 inventory.
- ASCII and Unicode scans of every file find no repo path, user profile, or user name.
- SHA-256 of every file against the accepted 47-file manifest. Files that match are unchanged. Files that differ must contain the new informational version. The accepted compiler embeds `1.0.0-preview.1+ca782c5ee5993e6e03348cfe5c847d846a9e1fd3` once in each of `vbc.exe`, `Microsoft.CodeAnalysis.dll`, and `Microsoft.CodeAnalysis.VisualBasic.dll`. A differing file that does not contain the new version string is unexpected. Stop. Do not explain it away as version alignment.
- For an unexpected difference, compare strings, assembly attributes, referenced assembly names, and IL of the affected types. Do not promise byte-for-byte equality with the accepted compiler.

The accepted toolset stays where it is. Do not copy over it.

## 4. Stage the ZIP from that directory

After the binary checks pass, from the same clean worktree:

```text
vbnext\packaging\New-VbNextPreviewPackage.ps1 -Version 1.0.0-preview.3 -CompilerDir <the accepted output directory>
```

The script does not rebuild when `-CompilerDir` is set. It rejects a compiler whose product version does not start with `1.0.0-preview.3+`. It writes `artifacts\vbnext-release\VbNext-1.0.0-preview.3-win-net472.zip` and `VbNext-1.0.0-preview.3-SHA256SUMS.txt`. It refuses to replace an existing stage, ZIP, or checksum. `VERSION.txt` records `Package commit:` as the packaging-input commit and `Compiler construction commit:` as the compiler construction commit. Those two commits are not required to be equal. The source state for a non-development package is a clean package-input state. The construction commit is not `ca782c5ee599`.

## 5. Pack NuGet from that stage

From the same clean worktree, with a work directory outside the repo:

```text
vbnext\packaging\nuget\New-VbNextNuGetPackage.ps1 -Version 1.0.0-preview.3 -SourceStage <the stage directory>
```

The pack SDK default is `C:\Program Files\dotnet` at `10.0.400`. That SDK packs; it does not compile the compiler. The script copies the stage compiler byte for byte and checks `MANIFEST.sha256` before and after. Compare every `compiler/net472` hash in the stage with the same path inside the nupkg. They must match. Do not restore `1.0.0-preview.2` from nuget.org as a stand-in.

`New-VbNextNuGetPackage.ps1` reads the stage `VERSION.txt`. It accepts one packaging commit, either the current `Package commit:` line or the historical `Commit:` line, and rejects both together. For a version that is not a dev version it accepts `Source state: clean`, `Source state: package inputs clean`, and that same sentence plus the producer's `; <count> paths are outside the package and were not copied` suffix. The checkout must be clean and must be the packaging commit. The compiler construction commit stays the suffix of the informational version and is not required to equal the packaging commit.

## 6. Stop

Freeze the ZIP hash, the checksum file, and the nupkg hash in an evidence report. Do not tag, upload, or run Sandbox in the construction assignment unless that assignment explicitly includes the later gates. P5 uses these frozen bytes and is still a separate gate. A failed comparison does not get a second public version by editing the artifacts in place.

The development-machine packages were frozen after the packaging-contract correction. Packaging-input commit `6c503a14abcc209c793b5476294e1bd501c94373`. Compiler construction commit `05004873e854b2a09a7ed379a321a1c861cd8084`. ZIP `VbNext-1.0.0-preview.3-win-net472.zip`, 9,977,927 bytes, SHA-256 `0EB7454A3272B563B184384D99FF0EBF756D38716677807E4064D13CE6B39712`. Package `VbNext.Compilers.Toolset.1.0.0-preview.3.nupkg`, 10,112,253 bytes, SHA-256 `30562E8378AF6FEF9B74ECCABC50E5EC8E5ADBDAF544863682EC4BCE7ECD2B83`. All 47 compiler files match the accepted candidate in the ZIP and the nupkg. P5 and P3 are accepted. Tag `vbnext-v1.0.0-preview.3` points at publication commit `25469cfc69718129514c605d1c6b26a9449a82f6`.
