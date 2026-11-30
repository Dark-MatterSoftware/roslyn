# Historical release assessment

An investigation note for this independent fork, which is not affiliated with, endorsed by, or supported by Microsoft. The owner accepted this assessment on November 30, 2026, at `c7d1c76b782a4dce62e1f4596d02ef2bd3cb6307`. The accepted report is `D:\Development\VBNext\Evidence\ReleaseEngineering\VBNEXT-HISTORICAL-RELEASE-RECOVERY-VSIX-ASSESSMENT-AND-ROADMAP-RECONCILIATION-REPORT.md`, 14,377 bytes, SHA-256 `75585FE366DF1A817BAFC61FFBCA3285C738972F0CF9BE695676C962991E6B0F`.

The corrections proposed below are now recorded in [vbnext-release-plan.md](vbnext-release-plan.md), [vbnext-roadmap.md](vbnext-roadmap.md), and [vbnext-versioning-policy.md](vbnext-versioning-policy.md). This note stays the investigation record. It does not by itself authorize the Preview 3 compiler build.

## What is already public

| Release | Published (UTC) | Commit | Compiler |
| --- | --- | --- | --- |
| GitHub pre-release `vbnext-v1.0.0-preview.1` | 2026-11-04 | `e5afdaecd0eadab48d93eeb23c9ce3d0bf7f4dd2` | ZIP hash recorded by VS-1: `9d1e7297af844111f91d9c61e345adc38e2683a31510dfbaa54cd10bddf9ca84` |
| NuGet `VbNext.Compilers.Toolset` `1.0.0-preview.2-rc.2` | 2026-11-13 | `101f42ec0399bd5a94e563afad33528c558c4180` | Visual Basic SHA-256 `83F1B3C3FC368B40A7F0D745151DF4BB96A480D5DD4EFC9DB0F8A0296D896054` |
| NuGet `VbNext.Compilers.Toolset` `1.0.0-preview.2` | 2026-11-19 | `ee01c107231b49b791a40678bc67fb9d0d7fbc05` | Visual Basic SHA-256 `D8F6640B1B5CFC11703DAED9FA9B7E9B7B341379139115C1A2C8A9EBD5E7EFFE` |

The accepted engineering ZIP, SHA-256 `A74D5E4C0C0FC4C56D201AE963AF11CE2E15FC67220E5E733950606F32AC5773`, is a different compiler and is not published. Its Visual Basic assembly is SHA-256 `25D7D233B51DC8159C7AF03246F646BF76D84D7E6C8ACF988884E2DF4CB508AA`. Its version string collides with the public Preview 1. The next approved public version is `1.0.0-preview.3`.

`vbnext/packaging/nuget/New-VbNextNuGetPackage.ps1` packs a ZIP stage without building the compiler. The package imports `build\VbNext.Compilers.Toolset.props` and `.targets`, forwards to the shared toolset, and errors if a ZIP toolset is also imported.

## Visual Studio

The four Roslyn extension projects are the existing VSIX source. Historical RoslynDev designer and debugging runs are in [vbnext-desktop-validation.md](vbnext-desktop-validation.md). Stock Visual Studio builds through the old ZIP are in [vbnext-vs1-validation.md](vbnext-vs1-validation.md). The in-box editor does not understand `vbnext`. The deploy and launch scripts are local owner files and were not committed or run by this assessment. None of the IDE evidence used the accepted compiler.

## Corrections adopted from this assessment

1. The November 4 GitHub release and the two NuGet packages are history. NuGet is not unstarted Beta 1 work.
2. The accepted ZIP stays an engineering artifact. It is not uploaded over the existing `1.0.0-preview.1` release.
3. The owner chose `1.0.0-preview.3`. Packing the accepted bytes without a rebuild would leave the informational version at `1.0.0-preview.1+ca782c5ee599…`. Matching `1.0.0-preview.3+<commit>` requires a new compiler build. That build is not authorized by the acceptance of this note.
4. P5 runs on the exact Preview 3 bytes before publication. P3 runs after a download from the release page. Both gates stay open.

A custom SDK is not required for the desktop scope.
