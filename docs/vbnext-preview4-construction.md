# Preview 4 construction

This procedure is for this independent fork, which is not affiliated with, endorsed by, or supported by Microsoft. It records how the `1.0.0-preview.4` corrective candidate is constructed. It does not authorize a tag, a GitHub release, a NuGet upload, or a deployment. The version rules are [vbnext-versioning-policy.md](vbnext-versioning-policy.md). The Preview 3 procedure it follows is [vbnext-preview3-construction.md](vbnext-preview3-construction.md).

## What Preview 4 is

Preview 4 is a corrective preview. It ships the accepted IDE-2 compiler corrections that Preview 3 lacks:

- `ba022a13f21`: nullable constructor initializer recursion, the stack overflow of the December 1 Preview 3 known issue (issue #1).
- `236d2053a9f`: declared nullable annotations in inferred tuple literals, the missed warnings named in the same notice.
- `292e6e22007`: nullable body proofs per call-graph component, the deep method-call-chain stack overflow of the December 2 notice.

It also carries every other accepted compiler change between the Preview 3 construction commit `05004873e854b2a09a7ed379a321a1c861cd8084` and the accepted IDE-2 baseline `933de77b17d07571afb8f9f4938609e38c1d73d3`, and one correction made during the unpublished Preview 4 preparation:

- `95164405f72`: record equality against modern .NET references. `a08832fda4a` (IDE-2O.1), which came after Preview 3, made synthesized record `Equals` return `True` and `GetHashCode` ignore the components when the references carry nullable metadata (.NET 5 and later). Preview 3 is not affected. Regression tests: `2498117029b`. It adds no language feature, no syntax, and no language-version mapping change. `vbnext` stays the opt-in. `default` and `latest` stay `17.13`.

## Baseline

The first construction commit, `32878a0f75e3d5084524f1cdf759e9329762b0a8`, was rejected for distribution because of the record equality defect. Its compiler and staged ZIP are kept only as rejected engineering evidence and are never packaging inputs.

Production compiler source, `eng/`, and `global.json` at the replacement construction commit equal `95164405f72043a0991be62f6bb05d0a69e57098`: the IDE-2 baseline `933de77b17d0`, the PDB test correction `5f9495b5676`, the record regression tests `2498117029b` and the record correction `95164405f72`. The replacement construction commit changes only this document. Record the full 40-character construction commit.

Expected informational version: `1.0.0-preview.4+<construction commit>`. Assembly version stays `42.42.42.42`. Token stays `31BF3856AD364E35`. `vbc /version` prints `1.0.0-preview.4 (<developer build>)`.

## Steps

1. Preflight: initialize the environment, record free space and memory, and stop below the local thresholds.
2. Add a worktree of the construction commit outside the main checkout. Confirm it is clean, that `git diff 95164405f72 HEAD -- src eng global.json` is empty, and that `global.json` pins the compiler SDK.
3. Build one compiler with the pinned SDK: `dotnet build src\Compilers\VisualBasic\vbc\AnyCpu\vbc.csproj -c Release -f net472 -p:InformationalVersion=1.0.0-preview.4+<commit> -p:DeterministicSourcePaths=true`.
4. Accept the binary before packaging: version text, product versions, assembly version and token, the 47-file inventory, path scans, and a file-by-file comparison with the Preview 3 candidate. Changed compiler files are expected for this release; record which ones changed.
5. Run `vbnext\packaging\validation\Test-VbNextPackage.ps1` against the accepted compiler. It is a mandatory step: HelloVbNext must compile and print its complete expected output, including `greet 2`. Also run the modern .NET record equality runtime check from the acceptance matrix with the actual target references. Do not change the script or the expected output.
6. Stage the ZIP with `vbnext\packaging\New-VbNextPreviewPackage.ps1 -Version 1.0.0-preview.4 -CompilerDir <accepted output>`.
7. Pack with `vbnext\packaging\nuget\New-VbNextNuGetPackage.ps1 -Version 1.0.0-preview.4 -SourceStage <stage>`. Compare every `compiler/net472` hash in the nupkg with the stage.
8. Repeat the validation script and the record equality check against the extracted ZIP and the locally restored package.
9. Freeze the ZIP, checksum file, nupkg and manifest in the evidence record. Stop. Publication is a separate owner decision.

## Distribution boundary

The ZIP and `VbNext.Compilers.Toolset` contain the command-line compiler only. They do not install or update Visual Studio language services, and they do not include a VSIX. The corrected editor services exist only in the experimental RoslynDev deployment.

## Verification and publication status

Recorded December 8, 2026. The frozen artifacts passed development-machine verification and the clean-machine check (row 45, Windows Sandbox run `20261208-134804`); the acceptance matrix is 52 PASS, 0 FAIL, 0 PENDING, 4 NOT APPLICABLE. See [vbnext-preview4-verification.md](vbnext-preview4-verification.md). The owner authorized publication conditionally. The documentation-only commit that adds the verification page and [vbnext-preview4-release-notes.md](vbnext-preview4-release-notes.md) is the tag target; the informational version stays tied to the construction commit. The tag, GitHub prerelease and NuGet upload follow only after the owner's authenticated check for an existing GitHub draft.

Published on December 8, 2026: tag `vbnext-v1.0.0-preview.4` (object `5b76d93ef943fce61f5f89ce753a5d317772f85b`) on `49058b0f84baca446f72154c9b19a0f9b9324528`, GitHub prerelease https://github.com/Dark-MatterSoftware/roslyn/releases/tag/vbnext-v1.0.0-preview.4 and NuGet.org https://www.nuget.org/packages/VbNext.Compilers.Toolset/1.0.0-preview.4. Public verification passed and publication is formally closed; see [vbnext-preview4-verification.md](vbnext-preview4-verification.md#publication).
