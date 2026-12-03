# Preview 4 construction

This procedure is for this independent fork, which is not affiliated with, endorsed by, or supported by Microsoft. It records how the `1.0.0-preview.4` corrective candidate is constructed. It does not authorize a tag, a GitHub release, a NuGet upload, or a deployment. The version rules are [vbnext-versioning-policy.md](vbnext-versioning-policy.md). The Preview 3 procedure it follows is [vbnext-preview3-construction.md](vbnext-preview3-construction.md).

## What Preview 4 is

Preview 4 is a corrective preview. It ships the accepted IDE-2 compiler corrections that Preview 3 lacks:

- `ba022a13f21`: nullable constructor initializer recursion, the stack overflow of the December 1 Preview 3 known issue (issue #1).
- `236d2053a9f`: declared nullable annotations in inferred tuple literals, the missed warnings named in the same notice.
- `292e6e22007`: nullable body proofs per call-graph component, the deep method-call-chain stack overflow of the December 2 notice.

It also carries every other accepted compiler change between the Preview 3 construction commit `05004873e854b2a09a7ed379a321a1c861cd8084` and the accepted IDE-2 baseline `933de77b17d07571afb8f9f4938609e38c1d73d3`. It adds no language feature, no syntax, and no language-version mapping change. `vbnext` stays the opt-in. `default` and `latest` stay `17.13`.

## Baseline

Production compiler source, `eng/`, and `global.json` at the construction commit equal `933de77b17d0` (and the IDE-2 closure commit `c383935b1a8c9a1bbd02568993274906b0f27e42`). The construction commit adds only this document and the version text of the packaging READMEs. Record the full 40-character construction commit.

Expected informational version: `1.0.0-preview.4+<construction commit>`. Assembly version stays `42.42.42.42`. Token stays `31BF3856AD364E35`. `vbc /version` prints `1.0.0-preview.4 (<developer build>)`.

## Steps

1. Preflight: initialize the environment, record free space and memory, and stop below the local thresholds.
2. Add a worktree of the construction commit outside the main checkout. Confirm it is clean, that `git diff 933de77b17d0 HEAD -- src eng global.json` is empty, and that `global.json` pins the compiler SDK.
3. Build one compiler with the pinned SDK: `dotnet build src\Compilers\VisualBasic\vbc\AnyCpu\vbc.csproj -c Release -f net472 -p:InformationalVersion=1.0.0-preview.4+<commit> -p:DeterministicSourcePaths=true`.
4. Accept the binary before packaging: version text, product versions, assembly version and token, the 47-file inventory, path scans, and a file-by-file comparison with the Preview 3 candidate. Changed compiler files are expected for this release; record which ones changed.
5. Stage the ZIP with `vbnext\packaging\New-VbNextPreviewPackage.ps1 -Version 1.0.0-preview.4 -CompilerDir <accepted output>`.
6. Pack with `vbnext\packaging\nuget\New-VbNextNuGetPackage.ps1 -Version 1.0.0-preview.4 -SourceStage <stage>`. Compare every `compiler/net472` hash in the nupkg with the stage.
7. Freeze the ZIP, checksum file, nupkg and manifest in the evidence record. Stop. Publication is a separate owner decision.

## Distribution boundary

The ZIP and `VbNext.Compilers.Toolset` contain the command-line compiler only. They do not install or update Visual Studio language services, and they do not include a VSIX. The corrected editor services exist only in the experimental RoslynDev deployment.
