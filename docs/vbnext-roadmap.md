# Vb.Next roadmap

**Vb.Next** is an independent community effort to explore modern Visual Basic language features on top of the [Roslyn](https://github.com/dotnet/roslyn) compiler. It is not affiliated with, endorsed by, or supported by Microsoft. "Visual Basic", ".NET", and "Roslyn" are used here only to identify the upstream project this fork builds on.

The project name is tentative. This document is a planning note only. It does not specify a finished language design, and it does not implement a language feature.

VB-117 is accepted. The approved desktop language implementation reconciled on November 30, 2026 is complete and frozen at implementation `d45ed475fb3`. That language milestone is not desktop product readiness and it is not 1.0.

Public compiler releases already exist: GitHub `1.0.0-preview.1` on 2026-11-04, then NuGet `VbNext.Compilers.Toolset` `1.0.0-preview.2-rc.2` on 2026-11-13 and `1.0.0-preview.2` on 2026-11-19. The November 30 ZIP, SHA-256 `A74D5E4C0C0FC4C56D201AE963AF11CE2E15FC67220E5E733950606F32AC5773`, is an internal engineering artifact. It reuses the public Preview 1 version and it is not a second public release. The accepted compiler is in none of the three public distributions. The next public version is `1.0.0-preview.3`. The compiler was constructed at `05004873e854b2a09a7ed379a321a1c861cd8084`, and the seven Release `net472` suites match the accepted P1 counts. The ZIP and NuGet package were built from that frozen compiler at packaging-input commit `6c503a14abcc209c793b5476294e1bd501c94373`. P5 is accepted from clean-machine run `20261201-055836`. It is published. Tag `vbnext-v1.0.0-preview.3` points at `25469cfc69718129514c605d1c6b26a9449a82f6`, and P3 is accepted. The November 4 clean-machine result does not cover it. Details and the version rules are in [vbnext-release-plan.md](vbnext-release-plan.md) and [vbnext-versioning-policy.md](vbnext-versioning-policy.md).

Preview 4 (`1.0.0-preview.4`) is published: a corrective preview of one compiler in the ZIP and the NuGet package, constructed at `1654e94a2d56cba858ded683ee8f2e944540c11f`. Its clean-machine check passed on December 8, 2026 and it was published as a prerelease the same day (https://github.com/Dark-MatterSoftware/roslyn/releases/tag/vbnext-v1.0.0-preview.4; https://www.nuget.org/packages/VbNext.Compilers.Toolset/1.0.0-preview.4). The tag `vbnext-v1.0.0-preview.4` points at the documentation-only publication commit `49058b0f84baca446f72154c9b19a0f9b9324528`. It is not stable 1.0. See [vbnext-preview4-verification.md](vbnext-preview4-verification.md).

Release order from here:

1. Desktop language implementation — complete.
2. Compiler stabilization — accepted at P1 `b64b4bc58da8c15bc3a43159bf43fdaf0f5289ec`.
3. Historical release recovery — accepted at `c7d1c76b782a4dce62e1f4596d02ef2bd3cb6307`.
4. Documentation reconciliation — recorded with the Preview 3 preparation.
5. Preview 3 compiler construction — constructed at `05004873e854b2a09a7ed379a321a1c861cd8084`. Version alignment only. The candidate is accepted.
6. Coordinated ZIP and NuGet packaging — built from the frozen candidate.
7. Distribution verification — development-machine checks passed. P5 is accepted from clean-machine run `20261201-055836`.
8. Public Preview 3 publication — published. Tag `vbnext-v1.0.0-preview.3` points at `25469cfc69718129514c605d1c6b26a9449a82f6`.
9. P3 and the published NuGet identity check — accepted. The served package adds a NuGet.org repository signature and keeps the 47 compiler files.
10. RoslynDev verification of the current compiler — IDE-1, including IDE-1a, IDE-1b, and IDE-1c, is formally owner-accepted and closed. Classification, completion, Quick Info, and Go To Definition were observed, and 17.13 `Into` reports `BC36716`. The experimental targets forward `Nullable`, and the workspace serializer carries that context to the live editor. With nullable references enabled, `String?` is accepted and an unguarded use reports `BC42512`. Three integration limits were retained for IDE-2: local Quick Info omitted the reference marker, the base nullable-context property reported `Disable`, and the protected launch script does not set `RoslynHive`. The published Preview 3 package still needs a response file for a property-only `Nullable` setting.
11. Remaining IDE gaps: designers, debugging, Edit and Continue, and Hot Reload stay on a later IDE track. IDE-2's nullable option, local Quick Info, and launcher behavior were verified. IDE-2 is not formally closed. The launcher, its shared helper, and the guarded RoslynDev deployment script are published in `eda58d5e39c`. Extract Method keeps `?` on nullable reference tuple elements, generic arguments, parameters, and return types for statement selections (`f71a7e48041`). IDE-2E engineering is owner-accepted; IDE-2 itself was not formally accepted at that time; it was formally closed by t455u (see the IDE-2 formal closure section of [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md#ide-2-formal-closure-t455u)). IDE-2F (`d1d4e86f75b`) made the Visual Basic public conversion and lookup entry points accept the public nullable type projections returned by `GetTypeInfo`: expression-selection Extract Method no longer throws in nullable-enabled projects, and member completion on a projected receiver is no longer empty. IDE-2G is owner-accepted and closed. IDE-2I (`236d2053a9f`) gives a tuple literal's natural type the declared annotation of each local or parameter element, as [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md) records, so an extracted tuple literal with a nullable reference element now keeps `?` in its return type; flow-state refinement of tuple elements stays deferred. VB.Next 1.0 is the planned product release and 18.0 the proposed community language generation; `vbnext` stays the opt-in and `default` and `latest` stay `17.13` ([vbnext-versioning-policy.md](vbnext-versioning-policy.md)). Preview 3 has a known issue, [issue #1](https://github.com/Dark-MatterSoftware/roslyn/issues/1): with `vbnext` and nullable warnings enabled, its compiler can overflow the stack on an explicit instance constructor with an instance `As New` initializer. That includes the generated `My` namespace (`MyType` other than Empty) and ordinary code in SDK-style projects. IDE-2H (`ba022a13f21`) corrects it on `vbnext/main`; the correction is not in a published build. A corrective Preview 4 is planned and not constructed. On December 1, 2026, the owner formally accepted IDE-2H and IDE-2I. The owner also accepted the Visual Basic 17.13 tuple naming that Extract Method writes for a nested result, `As ((Integer, name As String?), Integer)`; the earlier draft `As (Outer As (Integer, String?), Count As Integer)` is not the requirement. IDE-2K.1 (`78a3c1ef0db`) corrects the nullable contracts of the generated `My` namespace, as [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md) records, so Windows Forms `My` no longer reports a `BC42510` without a source location and Web `My` no longer reports `BC42511`. IDE-2K also investigated four compiler observations: a constructor `BC42517` after an instance method call (the WPF case), an intermittent `BC42511` under concurrent compilation, `IncludeNullability` for tuple element annotations, and annotation of a shared tuple definition. Each is a demonstrated defect. On December 2, 2026, the owner accepted and closed IDE-2K.1, accepted the WPF `BC42517` as the approved LC-1F.4 conservative constructor-analysis limitation with documented workarounds, reopened residual risk C, and selected Preview 4 scope Option C: correct the tuple ownership, tuple `IncludeNullability`, and concurrency defects before a corrective Preview 4 is constructed. IDE-2L.1 (`ef570d46222`) keeps identity tuple annotations on the tuple that owns them, and IDE-2L.2 (`ba37e930b3e`) makes `IncludeNullability` compare tuple element annotations, as [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md) records. The concurrent `BC42511` has an established cause and a proposed correction; it is not corrected, and the correction awaits owner review. On December 2, 2026, the owner formally accepted IDE-2L.1 (`ef570d46222`) and IDE-2L.2 (`ba37e930b3e`) within their bounded scopes and accepted the established K.3 root cause. IDE-2M then corrected the concurrency defects (`45eac038e04`, `7f703323e5a`, `7ae85ad8998`) and the tuple substitution gap (`793160ad321`), as [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md) records; residual risk C is technically corrected and owner closure is pending, and annotation of a shared generic definition awaits an owner decision. On December 2, 2026, by IDE-2N, the owner formally accepted those corrections, closed residual risk C within its demonstrated scope, and required the shared generic definition defect to be corrected before Preview 4; that correction and the IDE-2M.1b proof cost remain open. IDE-2N.3 (`a186bc52b06`) keeps an interrupted nullable body proof out of the shared proof cache. On December 2, 2026, by IDE-2O, the owner formally accepted IDE-2N.3 and authorized the remaining corrections. IDE-2O.1 (`a08832fda4a`) gives annotated identity uses of a generic name their own per-use owners, so the shared generic definition is no longer written. IDE-2O.2 (`292e6e22007`) computes nullable body proofs per call-graph component to a fixed point without recursion along call chains, which corrects the proof recursion stack overflow and the IDE-2M.1b proof cost for the measured rings. IDE-2O.3 (`e4556fc8d49`, `ca3acc62db6`) makes `?` an annotation in array-creation element types, object-creation type arguments, and `CType`, `DirectCast` and `TryCast` targets. Owner acceptance of IDE-2O is pending. The published Preview 3 compiler has the proof recursion depth defect, and a proposed known-issue addition awaits owner review. The record is the IDE-2O section of [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md). On December 2, 2026, by IDE-2P, the owner formally accepted IDE-2O.1 through IDE-2O.6 within their stated scopes and closed IDE-2M.3, the IDE-2M.1b performance obligation and the deep body-proof stack overflow within their demonstrated scopes. IDE-2P generates nullable array types in Extract Method (`7d60a7b7e1f`), makes a successful array creation `NotNull` (`34a713562cb`), keeps the top-level `?` of generated array parameters (`7d60a7b7e1f`), and parses `?` on an array type before a declaration initializer (`16fa79ff2a0`). The Preview 3 known-issue notice for the proof recursion stack overflow is published. The record is the IDE-2P section of [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md). On December 2, 2026, by t455u, the owner formally accepted the IDE-2P corrections and the owner-supervised Visual Studio session (12 of 12 stages passed within their documented evidence scope) and closed IDE-2 within its approved scope. This supersedes the earlier statements that IDE-2 remains open. The five preserved limitations and every earlier accepted limitation stay in force. The next authorized planning boundary is Preview 4 corrective release preparation, subject to a separate owner authorization; Preview 4 is not constructed, packaged or published, and IDE-3 is not started. The record is the IDE-2 formal closure section of [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md#ide-2-formal-closure-t455u). Preview 4 is not constructed. IDE-2 remains open. The RoslynDev extensions were redeployed from `78a3c1ef0db`. The ServiceHub host loaded the redeployed Visual Basic compiler assembly from that hive, and Visual Studio held the redeployed in-process copy open. IDE-2M redeployed them once from `f2e7be8177b`; the live editor session for that deployment is pending. IDE-2O redeployed them once from `2e43c8d5389`; the live editor session for that deployment is pending. IDE-2P redeployed them once from `933de77b17d0`; the owner-supervised live editor session for that deployment passed 12 of 12 stages and IDE-2 is formally closed (t455u). The published Preview 3 package still needs a response file for a property-only `Nullable` setting. On December 8, 2026 (t470u), the owner formally accepted and closed IDE-3B (D1 `64991c83197`, D2 `2f24af91222`, WF-3b `cbb0cce1fc3` with the compiler-owned `_MYNULLABLEWARNINGS` symbol, and the D1 residual tests `6a96c712443`). The owner reported all ten live smoke items passing on the final experimental deployment from `6a96c712443`. IDE-3C (designers) is authorized as an assessment only; the six IDE-3B carry-forward obligations are in [vbnext-agent-handoff.md](vbnext-agent-handoff.md). On December 10, 2026 (t496u) the owner formally accepted IDE-3C-H3 and closed the H1–H3 Stable host work: the experimental deployment from `3f84d5dc532` on stable Visual Studio 18.13 (`63d3154b`, `VbNextStable`) passed 12 of 12 owner verification sessions, with the evidence classifications and qualifications recorded in [vbnext-agent-handoff.md](vbnext-agent-handoff.md). The VB response-file directory reference search difference is accepted as a pre-existing design-time limitation (classification A), not fixed. IDE-3C remains open and assessment-only; the next authorized assessment candidate is IDE-3C Phase B (designers), not started. Preview 4 remains the current preview release. On December 22, 2026 (t578u), the owner formally accepted IDE-3C G-1 overall as closed with qualifications; PKG-1 remains unverified and is carried forward to IDE-3C for final disposition, and the loaded-provenance limitations are accepted as permanent historical qualifications. IDE-3C remains open. Preview 4 remains the current preview release, and Preview 5 remains blocked.
12. Public Visual Studio identity and deployment — later, and not a Preview 3 gate.
13. Desktop and server production readiness.
14. VB.Next 1.0 — the first stable product release, positioned as "VB.Next — The Next Generation of Visual Basic", "Product 1.0 · Community Language 18.0". A language-version mapping review comes first (see the versioning policy).
15. Razor and VBHTML.
16. MAUI.

Preview 3 may ship as a compiler distribution without claiming a complete public Visual Studio experience. The experimental IDE track is the four existing extension projects deployed to the RoslynDev hive of Visual Studio 2026 Insiders, plus project-local compiler activation for stock Visual Studio. Historical designer and debugging notes used the older compiler. A custom SDK is not part of this order.

## Direction

The canonical mission and design principles, which include this direction, are in [vbnext-mission.md](vbnext-mission.md).

Vb.Next targets three stacks:

- Modern VB.NET on desktop and server
- VB Razor and VBHTML on the web
- VB MAUI on mobile and desktop

Language stability now matters more than feature density. A language decision is judged by these goals, in this order:

1. Readability
2. Keyword-based syntax
3. Parser simplicity
4. Razor compatibility
5. XAML and markup compatibility
6. Long-term tooling support

New syntax should look unmistakably like Visual Basic. A keyword form is preferred over a symbolic, C#-style form. XML literals are in scope, because VBHTML and markup generation depend on them.

Wave 4 decisions under this direction:

| Id | Decision | Note |
| --- | --- | --- |
| VB-050 | Adopted | `= Get` on a read-only property, `= Return` on a `Function`, `= Call` on a `Sub`. |
| VB-051 | Deferred | No concise lambda form. `Function(c) c.Name` stays the spelling. |
| VB-053 | Adopted | `With Dim name = expression`. |
| VB-058 | Rejected | A `Sub` call has no value to chain. |
| VB-060 | Adopted | Statement blocks inside `<%= %>`. |

## Branch policy

| Branch | Role |
| --- | --- |
| `main` | Clean sync of [dotnet/roslyn](https://github.com/dotnet/roslyn) `main`, as published on this fork. Do not land experiments here. |
| `vbnext/main` | Experimental Vb.Next work, including this roadmap. |

Upstream merges should land on `main` first. `vbnext/main` should take those updates by merge or rebase only after the experimental diff is understood. The files most likely to conflict are called out under [Compatibility risks](#compatibility-risks).

The tree inspected for this note is `main` commit `8bd473fe` (`Remove legacy pull diagnostics methods`). On that commit, `LanguageVersion.Latest` and `LanguageVersion.Default` both map to `VisualBasic17_13`.

## Where Visual Basic language features live

Visual Basic is a parallel compiler inside this repo, not a mode of the C# compiler. The implementation is concentrated in `src/Compilers/VisualBasic`. IDE, scripting, and the command-line host sit beside it and must be considered before a feature is treated as usable.

A new syntactic or semantic feature normally crosses these stages, in order:

1. **Language version gate.** `src/Compilers/VisualBasic/Portable/LanguageVersion.vb` defines `LanguageVersion`, parses `/langversion` strings, and maps `Default` and `Latest` to a concrete version. `VisualBasicParseOptions` stores the specified and effective versions. `src/Compilers/VisualBasic/Portable/Parser/ParserFeature.vb` is the feature enum: each `Feature` value names the `LanguageVersion` that enables it and the `ERRID` reported when it is used too early.
2. **Command line.** `src/Compilers/VisualBasic/Portable/CommandLine/VisualBasicCommandLineParser.vb` accepts `/langversion`. The `vbc` host under `src/Compilers/VisualBasic/vbc` is a thin driver over that parser.
3. **Scan.** `src/Compilers/VisualBasic/Portable/Scanner/` tokenizes source. `KeywordTable.vb` registers keyword kinds and the flags that say where a keyword may appear. Literals, interpolated strings, and XML tokens are special cases in this folder.
4. **Parse.** `src/Compilers/VisualBasic/Portable/Parser/` turns tokens into the green syntax tree (`Parser.vb`, `ParseStatement.vb`, `ParseExpression.vb`, and the specialized parse files). New grammar should be rejected here when the effective language version is too low.
5. **Syntax model.** `src/Compilers/VisualBasic/Portable/Syntax/Syntax.xml` is the source of truth for syntax node shape. `eng/generate-compiler-code.cmd` regenerates factories, visitors, and `SyntaxKind` from it. Hand-editing generated syntax files will drift from the XML.
6. **Declarations.** `src/Compilers/VisualBasic/Portable/Declarations/` builds the declaration tree that symbol binding consumes.
7. **Symbols.** `src/Compilers/VisualBasic/Portable/Symbols/`, especially `Symbols/Source/`, represents types, members, and synthesized members.
8. **Bind.** `src/Compilers/VisualBasic/Portable/Binding/` produces the bound tree. Conversions, overload resolution, and type inference live in `src/Compilers/VisualBasic/Portable/Semantics/`.
9. **Bound tree.** `src/Compilers/VisualBasic/Portable/BoundTree/BoundNodes.xml` describes bound nodes and is also regenerated by `eng/generate-compiler-code.cmd`.
10. **Lower.** `src/Compilers/VisualBasic/Portable/Lowering/` rewrites bound trees into a simpler form (lambdas, iterators, async, `With`, and similar).
11. **Emit.** `src/Compilers/VisualBasic/Portable/CodeGen/` and `Emit/` write IL. They sit on the shared compiler in `src/Compilers/Core` and `src/Compilers/Shared`.
12. **Diagnostics.** New errors need an `ERRID` in `src/Compilers/VisualBasic/Portable/Errors/Errors.vb`, text in `VBResources.resx`, and localization entries under `xlf/`.

Tests for that pipeline are split by layer:

- `src/Compilers/VisualBasic/Test/Syntax`
- `src/Compilers/VisualBasic/Test/Semantic`
- `src/Compilers/VisualBasic/Test/Symbol`
- `src/Compilers/VisualBasic/Test/Emit`
- `src/Compilers/VisualBasic/Test/CommandLine`
- `src/Compilers/VisualBasic/Test/IOperation`

`docs/Language Feature Status.md` records what upstream has already shipped. Its "Working Set VB" section is empty on this commit. The latest Visual Basic entries there are consumption-oriented: the `unmanaged` constraint and overload-resolution priority in the VB 17.13 / .NET 10 section, caller-argument-expression support in VB 17.0, and consumption of init-only setters in VB 16.9. `docs/features/` is mostly C# design notes. Visual Basic compiler notes live under `docs/compilers/Visual Basic/`.

## Compiler areas a feature is likely to touch

The areas below are the ones a Vb.Next change should expect to edit. Prefer to stay inside `src/Compilers/VisualBasic` until a feature truly needs shared infrastructure.

| Kind of change | Likely areas |
| --- | --- |
| Versioning only | `LanguageVersion.vb`, `ParserFeature.vb`, `VisualBasicParseOptions.vb`, `VisualBasicCommandLineParser.vb`, command-line tests |
| New keyword or literal | `Scanner/KeywordTable.vb`, `SyntaxKind` via `Syntax.xml`, parser, classifier in Workspaces |
| New expression or statement | `Parser/ParseExpression.vb` or `ParseStatement.vb`, `Syntax.xml`, `Binding/`, often `BoundNodes.xml`, lowering and codegen if the construct does not reuse an existing bound node |
| New type or member shape | `Declarations/`, `Symbols/Source/`, `Binding/`, `Emit/`, public API surface |
| New conversion or overload rule | `Semantics/Conversions.vb`, `Semantics/OverloadResolution.vb`, `Semantics/TypeInference/` |
| Diagnostic text | `Errors/Errors.vb`, `VBResources.resx`, `xlf/` |
| Public compiler API | `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt` on `Microsoft.CodeAnalysis.VisualBasic` |

Shared code in `src/Compilers/Core` is also the C# compiler's metadata reader, emitter, and well-known-member table. A Visual Basic feature that needs a new well-known attribute or a new IL pattern may need a Core change. That change can break C# in the same tree, so it should be isolated and tested on both languages.

## IDE and tooling that sit on the compiler

A compiler-only change can still leave the product unusable. These trees mirror Visual Basic and assume the current syntax and symbols:

- `src/Workspaces/VisualBasic/Portable` — classification, formatting, rename, code generation, simplification
- `src/Features/VisualBasic/Portable` — completion, quick info, signature help, code fixes, refactorings, Edit and Continue
- `src/EditorFeatures/VisualBasic` — End-construct insertion, line commit, brace completion, navigation
- `src/ExpressionEvaluator/VisualBasic` — the debugger expression evaluator
- `src/Scripting/VisualBasic` and `src/Interactive/vbi` — scripting and the interactive host
- `src/Compilers/VisualBasic/Portable/Emit/EditAndContinue` — compiler EnC deltas

`src/Compilers/VisualBasic/Portable/SourceGeneration/VisualBasicGeneratorDriver.vb` is the source-generator entry point. Generators written against today's syntax trees will break if node shape or `SyntaxKind` values change.

## First candidates to investigate

Historical: this section describes the project before wave 0 and is kept as written. Every item in it now has an implementation; the current plan is in [vbnext-phases.md](vbnext-phases.md), and the mission is in [vbnext-mission.md](vbnext-mission.md).

The sequenced project plan is [vbnext-missing-features.md](vbnext-missing-features.md). The short list below is the compiler-facing rationale for the first items on that plan. None of them is approved syntax. The first investigation should produce a short design note and tests of the existing gate, not a new construct.

1. **Language-version plumbing.** Confirm how `LanguageVersion`, `Feature`, `/langversion`, MSBuild `LangVersion`, and `PublicAPI.*.txt` move together. Upstream `Latest` is `17.13`. Any experimental version has to be opt-in so that `default` and existing projects keep today's behavior. This is the gate every later feature will use.
2. **Target-typed `New`.** Visual Basic already parses and binds `New`. A target-typed form is an expression-level change: parser, object-creation binding, and conversions. It is a useful first real feature because it can reuse `BoundObjectCreationExpression` instead of inventing a new declaration or metadata encoding. IDE impact is mostly completion and formatting.
3. **Declaring init-only properties.** VB 16.9 already *consumes* init-only setters (`Feature.InitOnlySettersUsage` in `ParserFeature.vb`). Declaring them is the next step and stays inside symbols, binding, and emit. It is a prerequisite for any later record-like design, and it has a metadata contract (`init` accessors, `IsExternalInit`) that must match the runtime the C# compiler already emits.
4. **Richer `Select Case` patterns.** `Binding/Binder_SelectCase.vb` and the case-clause bound nodes are the existing pattern surface. Extending them teaches the bound-tree and lowering path without taking on nullable reference types or records. Classification, highlighting, and formatting in Workspaces and Features will need a pass if the grammar grows.

Later, and only after the four items above are understood:

- **Raw string literals.** Scanner and interpolated-string parsing, plus classification. Visual Basic already has multiline string literals from VB 14, so the design has to say how a new literal differs.
- **Required members.** Symbol and emit work with an existing metadata attribute. Depends on object-initializer binding.
- **Nullable reference types and records.** These cut across symbols, binding, public API, IDE, and metadata. They are poor first features. Nullable annotations also collide with Visual Basic's existing `?` nullable value-type syntax, so the design problem is larger than the C# one. The fork's VB-030 flow policies are recorded in `docs/vbnext-vb030-syntax.md`. The owner accepted that flow implementation on November 26, 2026 and approved `docs/vbnext-lc1g-integration-plan.md` the same day. The owner accepted LC-1G.1 on November 26, 2026, including its documented limitations. On November 27, 2026, at 02:30:28 UTC, the owner accepted LC-1G.2, including LC-1G.2a and its documented limitations, and authorized LC-1G.3 only. The accepted LC-1G.2 baseline is `6b937cd7cbcb283d5abe4eeb8c492ccd0858b766`. On November 27, 2026, at 02:59:36 UTC, the owner accepted LC-1G.3, including its documented limitations, and authorized LC-1G.4 implementation only. The accepted LC-1G.3 verification baseline is `1a8941af87fb9c48025566550132697547e81b78`. LC-1G.3 did not modify production compiler code. Public nullable APIs, IDE and analyzer integration, and nullable Edit and Continue remain in that plan. LC-1G.4 is authorized and is not owner-accepted. Implementation stopped before a production change because a shared compiler type cannot carry one annotated use. On November 27, 2026, at 03:20:43 UTC, the owner approved an immutable public annotation projection outside the compiler symbol hierarchy and authorized LC-1G.4a only. LC-1G.4a implemented `PublicTypeProjection` for named types, error types, arrays, and type parameters. On November 27, 2026, at 04:04:57 UTC, the owner accepted that proof, including its documented limitations, at `58b0360cc9cbde3e1af0ecc3d8e2f71db27bd8bf`, and authorized LC-1G.4b only. On November 27, 2026, at 13:55:57 UTC, the owner accepted LC-1G.4b.1, including its documented proof limitations, and permanently approved Option A for LC-1G.4b. That acceptance authorizes LC-1G.4b.2 only. LC-1G.4b.2 completed that closeout at `39bf619009098ea2f760d95c8b2e8d020ed66c5e`, with the reduced-receiver correction at `9731dc6e58353cfd5ecc75358a4bba41e860de16`. LC-1G.4b is technically ready for formal owner acceptance and is not owner-accepted. Public `TypeInfo` nullability remains LC-1G.4c. LC-1G.4 is not complete. LC-1G.4c and LC-1G.5 through LC-1G.7 remain unauthorized. `NullablePublicOnly` stays deferred. On November 27, 2026, at 15:41:31 UTC, the owner formally accepted LC-1G.4b, including LC-1G.4b.2 and LC-1G.4b.3, on `46674f536be83dc47ca00c66b1c3dae9ae07e4d3`, and authorized LC-1G.4c only. LC-1G.4c is implemented and technically verified, and is not owner-accepted. LC-1G.4 is technically complete pending that acceptance. LC-1G.4c.2 corrected nullable lambda parameter binding. LC-1G.4c.4 preserves that annotation on the synthesized anonymous Invoke parameter and on a multiline lambda return, and restores BC42513 for a nonnullable inferred delegate. Default equality, hashing, and the shared delegate template are unchanged. On November 27, 2026, the owner formally accepted LC-1G.4c and closed LC-1G.4 on production commit `7adc9912ca072ef937cd1e6d040ac2cceb76a2aa`. A single-line lambda `As` clause remains a future consistency review and is not authorized work. On November 27, 2026, the owner formally accepted LC-1G.5, including its six tooling obligations, documented semantic limitations, and bounded verification limitations. The accepted production commit is `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. The accepted Release net10.0 compiler is 6,553,600 bytes, SHA-256 `A1E4AEB0DE2C91EA98F12A62A6D2B4CD11E8832B0A1723309F8BDC62B1397E44`, written 2026-11-27 18:54:18 UTC. Three intermittent observations remain open for LC-1G.7 and are not resolved by this acceptance. This acceptance authorizes LC-1G.6 implementation and verification only. On November 27, 2026, the owner formally accepted LC-1G.6, including its nine authoritative obligations, the permanent tests at `ac0c1565c326b94de3322e43695c282293b12e48`, and the documented verification limitations. No production correction was required. The production sources remain `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. The accepted verification compiler is the Release `net10.0` assembly, 6,553,600 bytes, written 2026-11-27 19:54:48 UTC, SHA-256 `EFDEA4D051DF0E91215A13236B9031ACCD694A74B7713BD1544F37634A4E4EA7`, rebuilt from those unchanged sources. It is distinct from the historical LC-1G.5 artifact `A1E4AEB0DE2C91EA98F12A62A6D2B4CD11E8832B0A1723309F8BDC62B1397E44`. Accepted verification limitations: live Hot Reload was not executed; the Visual Studio debugger was not executed; metadata deltas were not applied to a running process; dedicated nullable multi-generation verification was not executed; local-slot bytes were not separately inspected; nullable-specific async and iterator fixtures were not added; nullable-specific active-statement fixtures were not added; separate nested-generic EnC fixtures were not added; and the C# EnC regression suites were not repeated because shared production infrastructure was unchanged. Three intermittent observations remain unresolved for the authorized LC-1G.7 review: the LC-1G.2a substitution BC42512, the unexplained test-host crash, and the one-time LC-1G.5 BC42511 in `ExactNet47_FixtureSuppliedNotNullIsRecognized`. This acceptance authorizes LC-1G.7 consolidated integration verification and narrowly scoped corrections to demonstrated defects within the previously accepted nullable implementation. It does not accept LC-1G.7, LC-1G as a whole, or VB-030. The evidence is `LanguageCompletion/LC-1G.6-NULLABLE-EDIT-AND-CONTINUE-INTEGRATION-REPORT.md`, 31,374 bytes, SHA-256 `EAA08825F65C810A9AC256DD2A2D8FC55285B0AA5556018DD8D2C6A893BB61D7`. On November 27, 2026, the owner formally accepted LC-1G.7 and formally closed LC-1G, including the consolidated inventory of 48 obligations and the nine Edit and Continue obligations represented by their existing inventory row. No production correction was required. The permanent cross-language tests are `c44f1db3be20a6ea65a6ffbdbb7400f0a5ddc216`. The accepted compiler is the Release `net10.0` assembly, 6,553,600 bytes, written 2026-11-27 20:38:02 UTC, SHA-256 `3DBDC692E7D1F8FA3E0EBBF6643561E04A8FD0042285938FA6E33E75A952AB70`, rebuilt from unchanged production sources `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. The accepted nine-group baseline is 1,659 passed, 0 failed, and 35 skipped, including the final nullable filter of 518 passed and 6 skipped. The owner accepts the three residual intermittent risks. Their root causes remain unknown, and none is recorded as resolved. `Substitution_EveryConstructedSymbolKeepsItsArgument` is not selected by `FullyQualifiedName~Nullable`. Previously accepted semantic and verification limitations remain accepted, including the limitation that a separate representative analyzer allocation benchmark was not reported. VB-030 is not complete. At that closure, LC-4, `NullablePublicOnly`, the deferred single-line lambda `As` clause, and subsequent slices remained unauthorized. Later, on November 27, 2026, the owner authorized LC-4. The LC-4 documentation reconciliation is technically complete and awaits formal owner acceptance. It does not complete VB-030. `NullablePublicOnly` and the single-line lambda `As` clause remain deferred. That was the status at `e6c68048aba647eb0740fd8367a8c298a2b2aeb3`. On November 27, 2026, the owner formally accepted LC-4, including LC4-1 through LC4-8, by VB030-OD-CLOSURE-1, and formally closed VB-030 within its approved VB.Next 1.0 scope by VB030-OD-CLOSURE-6. `NullablePublicOnly` and the single-line lambda `As` clause remain deferred, unassigned, and explicitly nonblocking, by VB030-OD-CLOSURE-2 and VB030-OD-CLOSURE-3. A `notnull`-style constraint remains an unapproved design candidate and does not block closure, by VB030-OD-CLOSURE-4. The mission stays unchanged, by VB030-OD-CLOSURE-5. Accepted limitations and residual risks A, B, and C remain. The accepted production sources remain `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. No subsequent slice is authorized. The current normative description is in `docs/vbnext-vb030-syntax.md`. The consolidated evidence is `LanguageCompletion/LC-1G.7-CONSOLIDATED-NULLABLE-INTEGRATION-VERIFICATION-REPORT.md`. The closure record is `LanguageCompletion/LC-1G-FORMAL-OWNER-ACCEPTANCE-AND-CLOSURE-REPORT.md`.

`docs/Language Feature Status.md` should be treated as the upstream inventory. Vb.Next should not re-implement a feature that section already lists as merged for Visual Basic.

## Compatibility risks

### Keeping `main` buildable

Experiments belong on `vbnext/main` or on short-lived branches cut from it. `main` has to stay a branch that can fast-forward to upstream. Mixing experimental commits into `main` makes the sync unusable.

### Public API and package identity

`Microsoft.CodeAnalysis.VisualBasic` is a public NuGet surface. New `LanguageVersion` values, syntax nodes, and semantic APIs show up in `PublicAPI.Shipped.txt` / `PublicAPI.Unshipped.txt` (and in the matching files for Workspaces and Features). Downstream source generators, analyzers, and the IDE compile against that surface.

Shipping a fork under the same assembly and package identity as Microsoft.CodeAnalysis can be loaded in place of the official compiler by mistake. Vb.Next builds that leave this repo need their own package ids and versions before anyone is asked to install them. That packaging decision is out of scope for this note.

### SDK, `vbc`, and the compiler server

`dotnet build` does not use whatever compiler happens to be checked out here. The .NET SDK selects a compiler toolset. Until a project is pointed at a Vb.Next toolset, `/langversion` values this fork invents will be rejected by the stock `vbc`. The in-box compiler server (`src/Compilers/Server`) caches compiler builds; mixing a forked server with a stock one will produce confusing diagnostics.

### IDE and Edit and Continue

Visual Studio, the Visual Basic language service, and the debugger expression evaluator ship their own Roslyn build. A fork that changes syntax or bound-tree shape will not light up in that IDE. Completion, End-construct insertion, classification, and Edit and Continue can throw or mis-color code when they see nodes they do not know. EnC is especially sensitive to bound-node identity in `Emit/EditAndContinue`.

### Generated sources and resources

`Syntax.xml` and `BoundNodes.xml` must be regenerated with `eng/generate-compiler-code.cmd`. Error strings must stay consistent across `Errors.vb`, `VBResources.resx`, and `xlf/`. These files are also where upstream merges conflict most often.

### IL and cross-language metadata

New features should lower to IL and metadata the existing runtime already understands. Changing the encoding of constructs Visual Basic already emits will break assemblies compiled by the stock compiler, and it will break C# consumers of those assemblies. Shared edits under `src/Compilers/Core` need C# test coverage as well as Visual Basic coverage.

### Determinism and tests

The compiler has deterministic-build requirements (`VisualBasicDeterministicKeyBuilder`, `docs/compilers/Deterministic Inputs.md`). A feature that reads ambient state, or that emits members in an unstable order, will fail those checks. New behavior needs tests in the layer that implements it: syntax tests for the grammar, semantic tests for binding, emit tests for IL, and command-line tests for `/langversion`.

## Suggested next step

Historical: this section describes the project before wave 0 and is kept as written. The opt-in language version it calls for is `vbnext`, recorded in [vbnext-language-version.md](vbnext-language-version.md); the current plan is in [vbnext-phases.md](vbnext-phases.md).

The missing-feature inventory and wave order are in [vbnext-missing-features.md](vbnext-missing-features.md). After that list is accepted, trace one existing feature, `Feature.UnmanagedConstraint` or `Feature.InitOnlySettersUsage`, from `ParserFeature.vb` through parse options, binding, diagnostics, and tests. Use that trace to decide how an opt-in experimental language version would be spelled. Do not add syntax or a new `LanguageVersion` value until that note exists.
