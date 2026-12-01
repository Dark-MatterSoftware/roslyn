# Preview 3 verification

Checks for the `1.0.0-preview.3` artifacts. This independent fork is not affiliated with, endorsed by, or supported by Microsoft. The compiler identity checks and the seven Release `net472` suites were run at construction commit `05004873e854b2a09a7ed379a321a1c861cd8084`. The development-machine ZIP and NuGet checks below have been run on the frozen packages. P5 is accepted from clean-machine run `20261201-055836`. Preview 3 is published, and P3 is accepted. Historical rows are evidence about older compilers, not a pass for Preview 3.

## Development-machine result

Packaging-input commit `6c503a14abcc209c793b5476294e1bd501c94373`. The NuGet pack reads `Package commit:` and the producer's clean package-input state. It still accepts the historical `Commit:` and `Source state: clean` form. It rejects both commit fields together, a malformed commit, a dirty non-development checkout, and a source state that is not one of the producer's clean forms.

Frozen ZIP `VbNext-1.0.0-preview.3-win-net472.zip`, 9,977,927 bytes, SHA-256 `0EB7454A3272B563B184384D99FF0EBF756D38716677807E4064D13CE6B39712`. Frozen nupkg `VbNext.Compilers.Toolset.1.0.0-preview.3.nupkg`, 10,112,253 bytes, SHA-256 `30562E8378AF6FEF9B74ECCABC50E5EC8E5ADBDAF544863682EC4BCE7ECD2B83`. All 47 compiler files match the accepted candidate in both packages. The uploaded packages are unsigned. P3 is accepted. NuGet.org repository signing changes the served package hash.

The development-machine matrix passed for ZIP and NuGet activation and removal, Central Package Management, multi-targeting `net10.0` and `net48`, ZIP/NuGet conflict rejection, `VbNextCompilerDir` override, HelloVbNext (67 lines), `vbnext` against `17.13`, `default`, and `latest`, nullable reference types through `/nullable:enable`, generic extension consumption (`a1bcdInt3221`), class libraries, a mixed C# and Visual Basic build, a traditional MSBuild project, a path containing a space, Windows Forms (`form:preview:True` through the message loop), and WPF (`wpf:preview:clicked`). Compilation succeeded for `net47`, `net472`, `net48`, `netstandard2.0`, `net10.0`, and `net11.0`. Those framework rows are compilation, not execution. The original .NET Framework 4.7 CLR was not run. Designer verification was not run. Imported closed-type inheritance reports BC37319 on `17.13`, `default`, `latest`, and `vbnext`. `New Mid()` compiles. P5 and P3 are accepted.

The construction steps are [vbnext-preview3-construction.md](vbnext-preview3-construction.md). P1 in [vbnext-release-plan.md](vbnext-release-plan.md) still says the seven Release `net472` suites pass at the release commit. That wording is unchanged. Production compiler inputs are unchanged since the accepted P1 commit, so a narrower rerun is technically defensible and is not approved. Until the owner says otherwise, the construction assignment includes those seven suites on the new commit. They build their own test assemblies. They do not, by themselves, prove the packaged `vbc.exe` bytes. The binary checks do that.

## What carries forward

| Evidence | Applies to | Does not apply to |
| --- | --- | --- |
| P1, 32,449 passed, 0 failed, 290 skipped, at `b64b4bc58da` | That source and the suites as run there | A new binary, and a new release commit, under the current P1 wording |
| Accepted engineering ZIP development-machine checks, including 67 HelloVbNext lines and one Windows Forms message-loop click | That ZIP, SHA-256 `A74D5E4C…` | Preview 3 bytes |
| November 4 Sandbox, 12 of 12, SDK 10.0.403 | The published ZIP `9D1E7297…` | The engineering ZIP and Preview 3 |
| NuGet README results for console, Windows Forms, WPF, multi-target, and Central Package Management on SDK 10.0.400 | The published preview.2 compilers | The accepted compiler and Preview 3 |
| DR-3 designers, DR-4 debugging, DR-5 Edit and Continue | The older RoslynDev compiler | The accepted compiler, and not a complete IDE claim |

## Binary acceptance

Run before the ZIP is treated as a candidate. Fail closed.

| Check | Pass |
| --- | --- |
| Informational version | `1.0.0-preview.3+<actual construction commit>` on `vbc.exe` and both compiler assemblies |
| `vbc /version` | `1.0.0-preview.3 (<developer build>)` |
| Assembly version and token | `42.42.42.42`, `31BF3856AD364E35` |
| Closure | The `vbc` project references and the 47-file inventory. No IDE extension assemblies |
| Manifest | SHA-256 of every output file |
| Paths | No repo path, profile, or user name. Mapped caller paths, as in the accepted build |
| Comparison | Unchanged files match the accepted toolset. A changed file contains the new version string. Any other difference stops the run |

## Development-machine integration

Use the frozen Preview 3 ZIP or the frozen nupkg, not a rebuild in the same step. Record the compiler path from a detailed build log. Compilation is not execution. A smoke run is not a designer test.

| Check | ZIP | NuGet | Pass |
| --- | --- | --- | --- |
| SDK-style console and class library | Required | Required | Builds, and the log names the packaged `vbc.exe` |
| Traditional MSBuild VB project | Required | Historical limit: `packages.config` is unsupported | ZIP import builds. NuGet remains unsupported for `packages.config` and is not a new claim |
| Windows Forms and WPF, SDK-style | Required for the configurations the preview.2 README already lists | Same | Build. One Windows Forms run through the message loop, as in the engineering ZIP. Designer not claimed |
| Mixed VB and C# | Required | Required | C# log names the SDK `csc`, not `vbc` |
| Central Package Management | Not the ZIP mechanism | Required | Version only in `Directory.Packages.props` |
| Multi-target | Required where the sample already multi-targets | Required | Each target uses the same packaged compiler |
| Project-local activation | `Directory.Build` import | `PackageReference` with `PrivateAssets=all` | No machine-wide compiler replacement |
| Install and removal | Delete the import | Delete the reference and restore | `vbnext` is rejected again. Ordinary VB builds with the SDK compiler |
| ZIP and NuGet together | Required | Required | The package error names both toolsets and the build stops |
| Path with a space | Required | Required | The activation still selects the packaged compiler |
| `vbnext` | Required | Required | A representative accepted form compiles. `17.13`, `default`, and `latest` reject it |
| Nullable | Required | Required | `Integer?` is `Nullable(Of Integer)`. `String?` follows the documented `CompilerResponseFile` `/nullable:enable` mechanism. A new MSBuild property is not required |
| Framework targets | net47 compilation as previously scoped; net472 and net48 where the reference assemblies exist; netstandard2.0; net10.0; net11.0 on the pinned SDK | Same, except where the package README already says untested | Do not add a supported-target claim the log did not show. Execution is separate from compilation |
| HelloVbNext | Required | Required | All 67 output lines |
| Identity | Required | Required | Hashes match the frozen stage |

## P5

Formally accepted from clean-machine run `20261201-055836`: 40 passed, 0 failed, 0 blocked, and 6 not applicable. The result checker exited 0. The earlier November 30 preflight did not launch Sandbox. One Sandbox session may cover both channels if the steps stay in this order. On November 30, 2026 a later preflight measured 4,598 MiB free physical memory. Sandbox was not launched. Another 3,595 MiB of free physical memory is required before the session can start. The SDK installer is `D:\Development\VBNext\Archive\LegacyTestProjects\VbNextSandbox\input\dotnet-sdk-10.0.403-win-x64.exe`, SHA-256 `C71A1710BF3B931318E24A58C8414C1B4CC5D4FCAC4510C07965C64083846332`. Do not start Sandbox below 8 GiB free physical memory.

1. Record the clean environment. No VB.Next import, package, or experimental hive is present.
2. Install only that SDK. Do not install the host's other SDKs and do not copy the repo.
3. Before activation: an ordinary VB project builds with the SDK compiler, and `LangVersion` `vbnext` is rejected.
4. Check the frozen ZIP hash. Activate it by the documented import. The build log names that `vbc.exe`. Run the sample and one representative program. Check `17.13` and the nullable switch.
5. Remove the ZIP import. Ordinary VB works and `vbnext` is rejected again.
6. Add a `NuGet.config` whose only package source is a folder containing the frozen `1.0.0-preview.3` nupkg. Disable nuget.org for that session so restore cannot select `1.0.0-preview.2`.
7. Repeat the representative build, run, legacy-language, and nullable checks through `PackageReference`.
8. Import the ZIP and the package together. The build stops with the two-toolset error.
9. Remove the package and restore. The SDK compiler is back.
10. Record hashes, logs, and the SDK version. Do not mark P3 passed from this session.

Network is not required for the local package feed. Restoring the SDK's own targeting packs can require the packs inside that SDK installer. A target the installer does not contain is not a Preview 3 failure and is not a new supported target.

## Publication

Do this only after P5 and a separate owner authorization. Publish the ZIP first, because P3 is defined on that download and the nupkg is already frozen from the same stage.

1. Accept the compiler, the ZIP, the nupkg, and P5.
2. Tag `vbnext-v1.0.0-preview.3` on `vbnext/main`. Do not move the tag later.
3. Create the GitHub pre-release and upload the exact ZIP and checksum file.
4. Download the ZIP from the release page and match its SHA-256 to the published checksum. That is P3.
5. Push the exact accepted nupkg. Download it and match its hash and its `compiler/net472` hashes.
6. Record the tag, the release URL, the package URL, and both downloaded hashes.

If the GitHub upload fails before a download can be checked, stop. Do not delete and reuse the tag for different bytes. If the ZIP is public and the NuGet push fails, stop. Do not publish a rebuilt package as `1.0.0-preview.3`. Repair is a new owner-chosen version. The same rule applies if NuGet is published and the GitHub bytes cannot be made to match. Never overwrite a published version.

Published result: tag `vbnext-v1.0.0-preview.3` is annotated and points at `25469cfc69718129514c605d1c6b26a9449a82f6`. The pre-release is https://github.com/Dark-MatterSoftware/roslyn/releases/tag/vbnext-v1.0.0-preview.3. The downloaded ZIP is 9,977,927 bytes, SHA-256 `0EB7454A3272B563B184384D99FF0EBF756D38716677807E4064D13CE6B39712`. The package page is https://www.nuget.org/packages/VbNext.Compilers.Toolset/1.0.0-preview.3. The frozen upload is SHA-256 `30562E8378AF6FEF9B74ECCABC50E5EC8E5ADBDAF544863682EC4BCE7ECD2B83`. The served package is 10,125,349 bytes, SHA-256 `B004C781784881A5EDC0FF80ED67005FBD2F5C6E6631799E368FE1DEAE01849D`. The only added entry is `.signature.p7s`, a valid NuGet.org repository signature. All 47 `compiler/net472` files match. P3 is accepted.
