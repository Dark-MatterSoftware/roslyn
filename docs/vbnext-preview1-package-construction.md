# Preview 1 package construction

Status on November 30, 2026: a path-clean Release `net472` toolset was built and was not accepted. P1 remains failed after classification. No compiler source change is proposed, and the toolset does not need a rebuild. No ZIP was built. This note is for this independent fork, which is not affiliated with, endorsed by, or supported by Microsoft.

## Frozen compiler

The approved desktop language implementation is complete and frozen. Implementation `d45ed475fb3`. Documentation HEAD at the start of this work was `5d2e6f7670424ea9f4f5e079ef27f77df093179c`. The accepted compiler directory is `D:\Development\VBNext\Evidence\LanguageCompletion\VB117GenericExtensionMemberCompletion\candidate-compiler`. Assembly version `42.42.42.42`. Public key token `31BF3856AD364E35`.

The public package version in [vbnext-release-plan.md](vbnext-release-plan.md) remains `1.0.0-preview.1`. That version is not the assembly version. The historical ZIP named by decision D15, from commit `e5afdaecd0e`, is an earlier candidate. It was not overwritten, and it is not this compiler.

## Deterministic toolset

The owner authorized a Release `net472` build with `-p:DeterministicSourcePaths=true` and `-p:InformationalVersion=1.0.0-preview.1+<commit>`. That property maps caller paths through `PathMap`. The preserved toolset is `D:\Development\VBNext\Evidence\ReleaseEngineering\DesktopPreview1DeterministicRelease\release-toolset`.

`Microsoft.CodeAnalysis.VisualBasic.dll` is 6,580,224 bytes, SHA-256 `25D7D233B51DC8159C7AF03246F646BF76D84D7E6C8ACF988884E2DF4CB508AA`. It contains no `D:\Development\VBNext\Repo`. Its 78 caller paths use the `/_/` prefix. The engineering compiler was not overwritten.

## Why it was not accepted

Release gate P1 requires the seven Visual Basic suites on `net472` with no failures. Release `net472` at this commit: Syntax 4,197 passed; Semantic 5,682 passed and 17 skipped; Symbol 3,398 passed and 11 skipped; Emit 5,520 passed, 187 skipped, and 19 failed; Features 4,234 passed, 54 skipped, and 3 failed; EditorFeatures 8,875 passed and 22 skipped; Workspaces 507 passed. The same sampled failures also fail in Debug.

Seventeen emit failures are desktop PEVerify reporting "Type load failed" for extension-property tests. One looks for .NET 11 references under `C:\Windows\packs`. One reports a duplicate `mscorlib`. Three extract-method tests write `System.Int32` where the test expects `Integer` in a tuple. No production source was changed. The package script was not run.

The later assessment did not change that disposition. The seventeen failures are the desktop CLR loading `System.Object` from `System.Runtime` 10.0.0.0. The duplicate `mscorlib` is the fixture. The pack path is the fixture, and the same helper skips `ExactNet11_UsesPredefinedAttributeAndRunsOnNet11`. The tuple spelling is a Visual Basic simplifier annotation dropped by `5fe4bcd873a`. The assessment report is `D:\Development\VBNext\Evidence\ReleaseEngineering\VBNEXT-DESKTOP-PREVIEW1-P1-FAILURE-ROOT-CAUSE-ASSESSMENT-REPORT.md`, 25,577 bytes, SHA-256 `4A8F4E0FFB4FD9F713654CBB01FF5F988B017D29514B67ACBBE3B911626CEE79`.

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
