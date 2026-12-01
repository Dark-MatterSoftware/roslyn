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

## Current assignments

| Artifact | Product version | Standing |
| --- | --- | --- |
| GitHub ZIP of 2026-11-04 | `1.0.0-preview.1` | Published. Hash `9D1E7297AF844111F91D9C61E345ADC38E2683A31510DFBAA54CD10BDDF9CA84`. |
| NuGet `1.0.0-preview.2-rc.2` and `1.0.0-preview.2` | those versions | Published. Different compilers from each other and from the accepted compiler. |
| Engineering ZIP of 2026-11-30 | retained name `1.0.0-preview.1` | Internal. Hash `A74D5E4C0C0FC4C56D201AE963AF11CE2E15FC67220E5E733950606F32AC5773`. Not a public release. |
| Preview 3 | `1.0.0-preview.3` | Packaged on the development machine. Informational version `1.0.0-preview.3+05004873e854b2a09a7ed379a321a1c861cd8084`. Packaging-input commit `6c503a14abcc209c793b5476294e1bd501c94373`. P5 is accepted from clean-machine run `20261201-055836`. This is the publication commit for tag `vbnext-v1.0.0-preview.3`. P3 remains open. |
