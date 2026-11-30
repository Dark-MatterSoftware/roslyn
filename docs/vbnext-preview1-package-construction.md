# Preview 1 package construction

Status on November 30, 2026: stopped before a ZIP was built. This note is for this independent fork, which is not affiliated with, endorsed by, or supported by Microsoft.

## Frozen compiler

The approved desktop language implementation is complete and frozen. Implementation `d45ed475fb3`. Documentation HEAD at the start of this work was `5d2e6f7670424ea9f4f5e079ef27f77df093179c`. The accepted compiler directory is `D:\Development\VBNext\Evidence\LanguageCompletion\VB117GenericExtensionMemberCompletion\candidate-compiler`. Assembly version `42.42.42.42`. Public key token `31BF3856AD364E35`.

The public package version in [vbnext-release-plan.md](vbnext-release-plan.md) remains `1.0.0-preview.1`. That version is not the assembly version. The historical ZIP named by decision D15, from commit `e5afdaecd0e`, is an earlier candidate. It was not overwritten, and it is not this compiler.

## Why the ZIP was not built

Preview 1 is a Windows ZIP of the `net472` compiler host. `vbc.exe` loads the `netstandard2.0` `Microsoft.CodeAnalysis.dll` and `Microsoft.CodeAnalysis.VisualBasic.dll`. Those are the accepted assemblies the package would have to carry.

Both accepted target frameworks embed the checkout path `D:\Development\VBNext\Repo` as Unicode caller paths:

| Assembly | Occurrences |
| --- | ---: |
| `Microsoft.CodeAnalysis.dll` | 29 |
| `Microsoft.CodeAnalysis.VisualBasic.dll` | 78 |

`vbnext/packaging/New-VbNextPreviewPackage.ps1` rejects a staged file that contains that path. The same strings are why that script builds with `-p:DeterministicSourcePaths=true`. A build with that flag produces different compiler bytes. This assignment does not authorize replacing the accepted compiler.

The script was not run. No new compiler was built. The accepted files were not modified.

## What a later package needs

An owner decision has to accept a new compiler identity before packaging:

1. Build `src\Compilers\VisualBasic\vbc\AnyCpu\vbc.csproj` in Release for `net472`, from the frozen commit, with deterministic source paths.
2. Record the new six-or-more file manifest, including `vbc.exe` and the support libraries.
3. Confirm no staged file contains a developer path.
4. Then run the existing package script. Do not invent a second packaging system.

Until that decision, the accepted compiler stays the language authority and stays out of a distribution ZIP.

## What Preview 1 does not include

The unpublished Visual Studio scripts are not part of this package. Decision D4 already keeps the VSIX files out of Preview 1. The package does not depend on those unpublished files.

Signing stays decision D7: the preview ZIP is unsigned, and the checksum file is the check. A public release, a tag, and a package upload were not authorized and were not done.
