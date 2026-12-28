# VB.Next versioning policy

This policy is for this independent fork, which is not affiliated with, endorsed by, or supported by Microsoft. It records the relationship among the identities used to release a compiler. It does not authorize a build, a package, a tag, or a publication. The current plan is [vbnext-release-plan.md](vbnext-release-plan.md).

## Identities

| Identity | What it names | Rule |
| --- | --- | --- |
| Public product version | The release a person installs, such as `1.0.0-preview.3` | SemVer. A published version is never used again for different compiler bytes. Versions increase. |
| NuGet package version | `VbNext.Compilers.Toolset` | The same public product version as the ZIP of that release. |
| ZIP distribution version | `VbNext-<product-version>-win-net472.zip` and `VbNext-<product-version>-SHA256SUMS.txt` | The same public product version. The ZIP and the package contain the same accepted compiler files. |
| Compiler informational version | File product version, `vbc /version`, and `VERSION.txt` | `<product-version>+<construction-commit>`. The commit is the full 40-character commit that was built. No placeholder. |
| Compiler assembly version | `AssemblyName.Version` | Stays `42.42.42.42` until a separate owner decision. It is not the product version. |
| Public key token | The token of the compiler assemblies | Stays `31BF3856AD364E35` until a separate owner decision. |
| Git tag | `vbnext-v<product-version>` | Annotated, on the publication commit of `vbnext/main`, and only after the artifacts are accepted. A tag is not moved onto different bytes. |
| Compiler construction commit | The commit whose source was compiled | Real, recorded in the informational version. A clean checkout of that commit. |
| Package construction commit | The commit whose packaging files and `VERSION.txt` were used | Recorded in `VERSION.txt` as `Package commit`. It may differ from the compiler construction commit. It must not be written into the compiler informational version. |
| Verification commit | The commit whose docs record the acceptance | Recorded in the evidence report. It does not replace the construction commit inside the compiler. |
| Release publication record | The GitHub pre-release and the nuget.org package | Written after upload. P3 compares the published ZIP hash with a download. The published package is compared with the accepted nupkg. |

## Rules

- The ZIP and the NuGet package of one release are built from one accepted compiler directory. Their compiler file hashes match.
- Package construction copies those bytes. It does not compile a second compiler and it does not rewrite the informational version.
- A published ZIP or nupkg is not replaced to repair a failed upload. The next public version is a new version.
- Historical artifacts keep the names and hashes they already have. The November 30 engineering ZIP stays `VbNext-1.0.0-preview.1-win-net472.zip` even though that version is also the November 4 public release.
- Preview 3 does not reuse `1.0.0-preview.1`, `1.0.0-preview.2-rc.2`, or `1.0.0-preview.2`.
- A public VSIX version is not assigned by this policy. That track is experimental until its own identity decision.

## Product and language generation

VB.Next is an independent continuation of Visual Basic. It is not a new language. The product is **VB.Next**, and its first stable product release is planned as **VB.Next 1.0**. The positioning line is "VB.Next — The Next Generation of Visual Basic", shown with "Product 1.0 · Community Language 18.0".

**18.0** is the proposed community language generation for VB.Next. Microsoft did not assign it. It is a designation proposed by this fork, which remains independent and is not affiliated with, endorsed by, or supported by Microsoft. The language baseline is Visual Basic 17.13, the last Microsoft language version.

These identities are distinct and must not be substituted for one another:

| Identity | Current value | Rule |
| --- | --- | --- |
| Product version | `1.0.0-preview.3` published; `1.0` is the planned stable product | SemVer, as in the identities table above. The product version is not a language version. |
| Language version | `LanguageVersion.VbNext`, selected with `vbnext` | `vbnext` is the opt-in. `default` and `latest` stay `17.13`. There is no `VisualBasic18` member and `<LangVersion>18.0</LangVersion>` is not accepted. The proposed 18.0 generation is a name, not an implemented language version. |
| Compiler assembly version | `42.42.42.42` | Unchanged; a separate owner decision. |
| Compiler informational version | `<product-version>+<construction-commit>` | Unchanged. |
| NuGet package version | `VbNext.Compilers.Toolset` at the product version | The package id and its versioning are unchanged. |
| Visual Studio extension version | Experimental RoslynDev extensions only | Not assigned by this policy. No public VSIX identity exists. |
| Historical Microsoft Visual Basic versions | Visual Basic 9 through 16.9 and 17.13 language versions; Microsoft's Visual Basic product names | Microsoft's. VB.Next does not renumber, reuse, or claim them. |

### Language-version mapping review before a stable release

Before VB.Next 1.0 is called stable, a formal owner review must decide the language-version mapping. Until then nothing in this list is implemented or changed:

1. Whether a numeric `18.0` language version is added beside `vbnext`, and what `LanguageVersion` value it uses.
2. Whether `vbnext` remains a permanent alias, and what it means after a numeric version exists.
3. How a future Microsoft-assigned Visual Basic version number would be handled if it conflicts with 18.0.
4. Command-line `-langversion` parsing and error text.
5. MSBuild `LangVersion` handling and the experimental targets.
6. Project configuration and property pages.
7. Workspace and options serialization of the language version.
8. Debugger and expression-evaluator recovery of the language version from a compilation.
9. Public API enumeration of `LanguageVersion` values and display strings.
10. Compatibility and migration for projects that already use `vbnext`.

## Current assignments

| Artifact | Product version | Standing |
| --- | --- | --- |
| GitHub ZIP of 2026-11-04 | `1.0.0-preview.1` | Published. Hash `9D1E7297AF844111F91D9C61E345ADC38E2683A31510DFBAA54CD10BDDF9CA84`. |
| NuGet `1.0.0-preview.2-rc.2` and `1.0.0-preview.2` | those versions | Published. Different compilers from each other and from the accepted compiler. |
| Engineering ZIP of 2026-11-30 | retained name `1.0.0-preview.1` | Internal. Hash `A74D5E4C0C0FC4C56D201AE963AF11CE2E15FC67220E5E733950606F32AC5773`. Not a public release. |
| Preview 3 | `1.0.0-preview.3` | Published. Informational version `1.0.0-preview.3+05004873e854b2a09a7ed379a321a1c861cd8084`. Packaging-input commit `6c503a14abcc209c793b5476294e1bd501c94373`. Tag `vbnext-v1.0.0-preview.3` points at publication commit `25469cfc69718129514c605d1c6b26a9449a82f6`. P5 and P3 are accepted. |

## Current status — December 28, 2026

This dated section records later owner decisions. The statements above that a public VSIX version is not assigned by this policy, that the Visual Studio extension track is experimental, and that no public VSIX identity exists, are historical and are preserved as written. For VSIX identity they are superseded by the permanent scheme below.

Permanent VSIX revision scheme (`Major.Minor.Patch.Revision`), approved in `t635u` and recorded in [vbnext-ide4-decision-record.md](vbnext-ide4-decision-record.md):

- Preview N, for N from 1 through 9000: revision `N`. Preview 5 is `1.0.0.5`.
- Release candidate N: revision `9000 + N`. RC N therefore uses revisions 9001 through 9999.
- Stable: revision `10000`.
- Revision `0` and revisions greater than `10000` are reserved and rejected.

| Artifact | Version | Standing |
| --- | --- | --- |
| Preview 4 product | `1.0.0-preview.4` | Published. |
| Preview 5 product | `1.0.0-preview.5` | Published December 25, 2026. |
| Preview 5 VSIX | `1.0.0.5` | Published with Preview 5. |
| RC1 product | `1.0.0-rc.1` | Approved. |
| RC1 VSIX | `1.0.0.9001` | Approved, corresponding to RC1. |
| Stable product | `1.0.0` | Proposed. Owner approval remains outstanding. |
| Stable VSIX | `1.0.0.10000` | Proposed. Owner approval remains outstanding. |

The formal language-generation versioning review remains outstanding. `18.0` remains the proposed community language generation. `vbnext` remains the opt-in, and `default` and `latest` remain Visual Basic 17.13. This section does not implement or change that mapping.
