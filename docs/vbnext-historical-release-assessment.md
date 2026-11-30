# Historical release assessment

An investigation note for this independent fork, which is not affiliated with, endorsed by, or supported by Microsoft. It does not change [vbnext-release-plan.md](vbnext-release-plan.md) or [vbnext-roadmap.md](vbnext-roadmap.md). The recommendations below are waiting for the owner.

The full record is `D:\Development\VBNext\Evidence\ReleaseEngineering\VBNEXT-HISTORICAL-RELEASE-RECOVERY-VSIX-ASSESSMENT-AND-ROADMAP-RECONCILIATION-REPORT.md`.

## What is already public

| Release | Published (UTC) | Commit | Compiler |
| --- | --- | --- | --- |
| GitHub pre-release `vbnext-v1.0.0-preview.1` | 2026-11-04 | `e5afdaecd0eadab48d93eeb23c9ce3d0bf7f4dd2` | ZIP hash recorded by VS-1: `9d1e7297af844111f91d9c61e345adc38e2683a31510dfbaa54cd10bddf9ca84` |
| NuGet `VbNext.Compilers.Toolset` `1.0.0-preview.2-rc.2` | 2026-11-13 | `101f42ec0399bd5a94e563afad33528c558c4180` | Visual Basic SHA-256 `83F1B3C3FC368B40A7F0D745151DF4BB96A480D5DD4EFC9DB0F8A0296D896054` |
| NuGet `VbNext.Compilers.Toolset` `1.0.0-preview.2` | 2026-11-19 | `ee01c107231b49b791a40678bc67fb9d0d7fbc05` | Visual Basic SHA-256 `D8F6640B1B5CFC11703DAED9FA9B7E9B7B341379139115C1A2C8A9EBD5E7EFFE` |

The accepted engineering ZIP, SHA-256 `A74D5E4C0C0FC4C56D201AE963AF11CE2E15FC67220E5E733950606F32AC5773`, is a different compiler and is not published. Its Visual Basic assembly is SHA-256 `25D7D233B51DC8159C7AF03246F646BF76D84D7E6C8ACF988884E2DF4CB508AA`.

`vbnext/packaging/nuget/New-VbNextNuGetPackage.ps1` packs a ZIP stage without building the compiler. The package imports `build\VbNext.Compilers.Toolset.props` and `.targets`, forwards to the shared toolset, and errors if a ZIP toolset is also imported.

## Visual Studio

The four Roslyn extension projects are the existing VSIX source. Historical RoslynDev designer and debugging runs are in [vbnext-desktop-validation.md](vbnext-desktop-validation.md). Stock Visual Studio builds through the old ZIP are in [vbnext-vs1-validation.md](vbnext-vs1-validation.md). The in-box editor does not understand `vbnext`. The deploy and launch scripts are local owner files and were not committed or run by this assessment. None of the IDE evidence used the accepted compiler.

## Proposed corrections

These are not adopted:

1. Record the November 4 GitHub release and the two NuGet packages as history, instead of describing NuGet as work that has not started.
2. Keep the accepted ZIP as an engineering artifact. Do not upload it over the existing `1.0.0-preview.1` release.
3. Let the owner choose the next public version. It needs to sort after `1.0.0-preview.2`. Packing the accepted bytes without a rebuild leaves the informational version at `1.0.0-preview.1+ca782c5ee599…`. Matching that string requires a new compiler build, which is not authorized.
4. Run P5 on the exact bytes chosen for publication, then P3 after a download from the release page. Both gates stay open. P5 was not waived.

A custom SDK is not required for the desktop scope.
