# Preview 4 verification

This independent fork is not affiliated with, endorsed by, or supported by Microsoft. This page records the acceptance of the `1.0.0-preview.4` corrective preview. The construction procedure is [vbnext-preview4-construction.md](vbnext-preview4-construction.md). The release notes are [vbnext-preview4-release-notes.md](vbnext-preview4-release-notes.md). Version rules are [vbnext-versioning-policy.md](vbnext-versioning-policy.md).

## Identities

| Role | Value |
| --- | --- |
| Compiler construction and packaging-input commit | `1654e94a2d56cba858ded683ee8f2e944540c11f` |
| Production correction | `95164405f72043a0991be62f6bb05d0a69e57098` |
| Record regression tests | `2498117029b920623990da688717d6e43270daae` |
| PDB test correction | `5f9495b5676cb58c7f52c58fe58ca7e46da2cc28` |
| Compiler informational version | `1.0.0-preview.4+1654e94a2d56cba858ded683ee8f2e944540c11f` (tied to the construction commit) |
| Publication commit and tag target | `49058b0f84baca446f72154c9b19a0f9b9324528` (documentation only); annotated tag `vbnext-v1.0.0-preview.4`, object `5b76d93ef943fce61f5f89ce753a5d317772f85b` |
| Rejected candidate | `32878a0f75e3d5084524f1cdf759e9329762b0a8`, permanently non-distributable |

The publication commit changes documentation only. Production source, `eng/`, `global.json`, `vbnext/`, templates and build and packaging inputs are identical to `1654e94a2d5`.

## Frozen artifacts

| File | Bytes | SHA-256 |
| --- | ---: | --- |
| `VbNext-1.0.0-preview.4-win-net472.zip` | 9,994,303 | `6FA2C6AC3CA31D22DF652E1E10303D472FB71DAC5B3DA896F1A4438691B8238C` |
| `VbNext-1.0.0-preview.4-SHA256SUMS.txt` | 105 | `E1B71BB9E874C7D966D18859B2F0920807D3023E2BAF6493A9C5AF31412FCD6D` |
| `VbNext.Compilers.Toolset.1.0.0-preview.4.nupkg` (before NuGet.org repository signing) | 10,129,736 | `839165C66BCA56A71239EAD03C0A945F66CF491B89D67E917B8DA8F54FAED526` |

The ZIP manifest verifies 88 of 88 entries. The 47 compiler files are identical across the accepted candidate, the ZIP and the package.

## Acceptance matrix

56 rows: 52 PASS, 0 FAIL, 0 PENDING, 4 NOT APPLICABLE. The four NOT APPLICABLE rows keep their meaning: Authenticode (the compiler is unsigned by design), the .NET 10 default and Console `My` command-line rows (the `My` types are absent from that reference pack, identically on both compilers), the original .NET Framework 4.7 CLR runtime (never claimed), and Visual Studio designers, debugger and Hot Reload (the IDE-3 boundary).

## Clean machine

Row 45 passed in Windows Sandbox on December 8, 2026, run `20261208-134804`, executed by the owner with the standalone harness. The Sandbox had networking off, a 6,144 MiB memory cap and only SDK 10.0.403 (runtimes 10.0.14); the host had 9,310 MiB available at launch against the 8,192 MiB gate. 85 obligations: 76 passed, 6 not applicable, 3 informational Preview 3 controls, 0 failed. It covered the artifact hashes inside Sandbox, the ZIP compiler and its version, the complete HelloVbNext output (byte-identical to the expected file, including `greet 2`) through the ZIP and a fresh local-feed restore, record value equality on .NET 10 with 0 failures, the constructor, initializer and method-call chain (depth 500 and 4,000) reproductions, `vbnext` opt-in and `17.13`, `default` and `latest` isolation, removal restoring the SDK compiler, application output, and compilation against the in-box .NET Framework 4.x assemblies with a separate run on the in-box CLR 4.8. The Preview 3 controls still overflowed (`0xC00000FD`). The not-applicable rows are .NET 11, the original .NET Framework 4.7 runtime, a separate `net48` restore (NU1100 offline), Windows Forms and WPF execution, and Visual Studio designers.

The harness's host-side validation ran 2 seconds after launch, because `WindowsSandbox.exe` returns before the Sandbox session ends, and reported the not-yet-written results as missing. The designed recovery, `-CheckRun`, re-validated the completed run as PASS and is the authoritative result. The harness was corrected afterwards without another Sandbox run.

## Boundaries

The ZIP and `VbNext.Compilers.Toolset` are command-line compiler distributions. They do not install or update Visual Studio language services. The experimental RoslynDev deployment has not been updated with the record equality correction `95164405f72`; the accepted IDE-2 live session is evidence for its tested deployment only. IDE-3 is not started. The annotations-only Extract Method deferral stays for reassessment before stable 1.0. Preview 4 is not a stable or production release.
## Publication

Published on December 8, 2026 (CST) and formally closed.

- Tag `vbnext-v1.0.0-preview.4`: annotated, object `5b76d93ef943fce61f5f89ce753a5d317772f85b`, target `49058b0f84baca446f72154c9b19a0f9b9324528`, pushed once. The Preview 3 tag `f59db49f2b60fce563c420c891eb412df03fbbdc` still points at `25469cfc69718129514c605d1c6b26a9449a82f6`.
- GitHub prerelease: https://github.com/Dark-MatterSoftware/roslyn/releases/tag/vbnext-v1.0.0-preview.4, release id 474499261, published 2026-12-09T00:10:21Z (6:10 PM CST). Assets `VbNext-1.0.0-preview.4-win-net472.zip` and `VbNext-1.0.0-preview.4-SHA256SUMS.txt`; anonymous downloads are byte-identical to the frozen files. The extracted ZIP verifies MANIFEST 88/88 and the 47 compiler files against the candidate manifest. The release body is [vbnext-preview4-release-notes.md](vbnext-preview4-release-notes.md) without its final newline.
- NuGet.org: https://www.nuget.org/packages/VbNext.Compilers.Toolset/1.0.0-preview.4, pushed by the owner at about 6:17 PM CST, published 2026-12-09T00:18:03Z, listed, prerelease. The served package is 10,142,832 bytes, SHA-256 `7CD1A74CA058FF87ADA04688FA9F8A616D96293D88614D90CF5E6C81D62AF6C2`. It differs from the frozen upload only by the added `.signature.p7s`; all 60 other entries are identical and the 47 compiler files match the candidate manifest. `dotnet nuget verify --all` succeeds with a NuGet.org repository signature (CN=NuGet.org Repository by Microsoft, DigiCert timestamp 6:23:52 PM CST). The package is not author-signed and the compiler is not Authenticode-signed.
- Public restore on the development machine (not a clean-machine check): a fresh folder restoring only from nuget.org with an isolated package cache passed 21 of 21 checks: HelloVbNext byte-identical including `greet 2`, record equality with 0 failures in three configurations, the constructor and initializer reproductions and method-call chains of depth 500 and 4,000 without overflow, selection of the packaged `vbc.exe`, `vbnext` opt-in with `17.13`, `default` and `latest` isolation, and no compiler files in application output. The published Preview 3 compiler still overflowed on the constructor reproducer and the depth-500 chain.
- Issue #1 follow-up: https://github.com/Dark-MatterSoftware/roslyn/issues/1#issuecomment-7536189868. The issue stays open.