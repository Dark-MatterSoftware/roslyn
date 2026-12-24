# VB-030 Nullable reference annotations

This note locks the spelling for slices 10b through 10e and records the later owner decisions that extend it. The current normative description is [Current accepted behavior](#current-accepted-behavior). Earlier sections and the owner-acceptance chronology keep the order in which decisions were made. A later decision supersedes an earlier sentence. Formal closure of the approved feature is recorded in [Formal closure](#formal-closure). That closure does not complete VB.Next 1.0.

It is a design note for this independent fork. It is not a Microsoft language proposal, and this project is not affiliated with, endorsed by, or supported by Microsoft. The mission remains [vbnext-mission.md](vbnext-mission.md).

The annotation is `?` after a type. On a value type, `?` remains `Nullable(Of T)`.

## Annotation

```vb
Dim name As String? = Nothing

Function Find(id As Integer) As Customer?
End Function

Sub Save(customer As Customer?)
End Sub
```

`String?` is still `String`. It is not `Nullable(Of String)`. The `?` records that the value may be `Nothing`.

`String?()` is an array of nullable strings, in the same position as `Integer?()`. `List(Of String?)` is a list of nullable strings. `List(Of String)?` is a list that may itself be `Nothing`.

`Nothing` stays the null literal. `Is Nothing` and `IsNot Nothing` stay the null tests.

## Value types

```vb
Dim count As Integer? = Nothing
```

`Integer?` is `Nullable(Of Integer)`. That meaning does not change when the project switch is on or off. A type parameter constrained to `Structure` follows the same rule: `T?` is `Nullable(Of T)`.

## Project switch

The compiler switch is `/nullable:` followed by one of these words:

| Value | Annotations | Warnings |
| --- | --- | --- |
| `disable` | off | off |
| `annotations` | on | off |
| `warnings` | off | on |
| `enable` | on | on |

`disable` is the default, including on `vbnext`. The MSBuild property is `Nullable`, with the same four words.

The switch has no effect unless the language version is `vbnext`. `default` and `latest` stay on Visual Basic 17.13.

A source directive `#Nullable Enable`, `#Nullable Disable`, `#Nullable Warnings`, `#Nullable Annotations`, or `#Nullable Restore` sets the context for the rest of the file. `Restore` returns to the project switch. Before the first directive, a file uses the project switch, except that on `vbnext/main` (IDE-3C G-1, not yet in published Preview 4) a recognized generated file starts disabled (see [Generated code (IDE-3C G-1)](#generated-code-ide-3c-g-1)). Slice 10c parses the directive and warns. Slice 10b stored annotations from the project switch only.

## Annotations off

`String?` keeps today's error: the type does not satisfy the structure constraint of `Nullable(Of T)`. Reference types stay oblivious. Their nullable annotation is `None`.

## Annotations on

A reference type written without `?` is not annotated (`NotAnnotated`). A reference type written with `?` is annotated (`Annotated`). No warning is reported for either form in slice 10b.

An unconstrained type parameter written with `?` stays an error in this original slice. That sentence is superseded by owner decision NRT-OD-1, accepted for LC-1D: on `vbnext`, with annotations enabled, unconstrained `T?` is a nullable annotation of `T` and is not `Nullable(Of T)`. A type parameter constrained to `Class`, written with `?`, is an annotation of that type parameter. Storing that annotation is slice 10e. A type parameter constrained to `Structure` remains `Nullable(Of T)` in either case.

`!` remains the dictionary operator. This note does not add a null-forgiving postfix.

## What each slice stores

Slice 10b stores the annotation on locals, parameters, and return types. It does not warn, and it does not change fields or properties.

Slice 10c warns from flow analysis on the experimental version.

Slice 10d emits the nullable metadata attributes.

Slice 10e stores annotations on generics and on overridden signatures.

Those four sentences describe the slices as they were locked. LC-1D later stores annotations on fields, properties, delegate returns, unconstrained `T?`, and nullable array references. LC-1B later emits a per-site `NullableAttribute` and does not emit `NullableContextAttribute`. The current rules are in [Current accepted behavior](#current-accepted-behavior). The slice rows in [vbnext-phases.md](vbnext-phases.md) keep the historical slice descriptions.

## Flow policies approved on November 26, 2026

These decisions apply when the language version is `vbnext` and nullable warnings are enabled. `default` and `latest` stay on Visual Basic 17.13. They do not change emitted IL, runtime method identity, or overload ranking.

Inferred method type arguments keep the existing inferred CLR types. A nullable annotation is added from the arguments that contributed to each method type parameter. An annotated contribution wins over a non-annotated one. An oblivious contribution does not become a non-null guarantee. A non-null flow state on an argument does not by itself prove that an inferred `T` result is non-null, because a method that returns `T` is not known to be an identity. Declared `NotNull` and `NotNullIfNotNull` postconditions still apply. A reduced extension call uses the same contribution rules for the receiver: the CLR type fixed during reduction stays as it is, and the receiver's annotation is applied to the method type parameter that reduction inferred from that receiver, including a nested type argument. A type parameter of the containing type is not treated as a method type parameter. `value.Echo(Of String?)()` remains BC36907 when reduction has already fixed every type parameter, because the reduced method has no free type parameters. The unreduced call `Echo(Of String?)(value)` still carries the explicit annotation.

An ordinary caller uses the method's declared nullable contract, whether the callee was compiled from source or imported from metadata. The callee's body is checked on its own. A method that is inside a recursive cycle does not treat that cycle's declared contracts as proof that its own body meets them. A caller outside the cycle still uses the declared contract. Conservative warnings inside a recursive body remain.

`On Error` and `Resume` keep their existing runtime behavior. While a handler that can resume is active, a local, field, or property the handler may write with a nullable value is not treated as proven non-null. That includes an assignment of `Nothing`, of a nullable local or call, a `ByRef` argument, a write through another variable that names the same field, and a call that receives the object. A write of a literal or a `New` expression does not invalidate the target. The same name match used when the bound local cannot be identified also invalidates another local of that name in the method; Visual Basic does not allow two locals of one method to share a name, and a lambda is a separate method. A non-null reassignment or a null check later in the method does not remove that handler fact. That is a conservative false positive, not a missing warning. A reference result reached under `On Error Resume Next`, or under a handler that resumes, does not consume a normal-completion `NotNull` postcondition. `On Error GoTo 0` ends that exceptional continuation. `On Error Resume Next` does not, by itself, discard every nullable fact in the method. A `Resume` does not fall through into the statements written after it. Nullable analysis is not disabled for the whole procedure.

When `MaybeNull` and `NotNull` are both declared on the same output, `NotNull` wins, in either attribute order. The metadata attributes are unchanged. A valid `NotNull` on a return type, including `As <NotNull> T`, is a postcondition of normal completion. The substituted type may still be nullable. An ordinary caller may rely on that postcondition. A body that returns `Nothing` is still diagnosed.

## Owner acceptance

On November 26, 2026 the owner formally accepted LC-1F, including the conservative limitations below. That acceptance covers the nullable flow implementation. It does not complete VB-030. The same day the owner approved the LC-1G plan and authorized LC-1G.1 only. Public symbol APIs, framework compatibility, IDE and analyzer integration, diagnostic display, and nullable Edit and Continue remain outstanding in [vbnext-lc1g-integration-plan.md](vbnext-lc1g-integration-plan.md). LC-4 historical reconciliation stays deferred.

The accepted published baseline is `5c6c95fb7ae92a6abafa2628f610eecd7befe8a9`. The final LC-1F.6d implementation commit is `710bdbc87a5ce2a5d152af20d9001ec1e4acb877`. The technical review is the closeout report `LanguageCompletion/LC-1F.6d-TARGETED-FLOW-CORRECTNESS-CLOSEOUT-REPORT.md`, SHA-256 `65249FCC29849BD4EB9B79256CC2886A6558949269F2B327B11F2FB5698982D9`. That review recommended acceptance and did not itself record it. No missing warning remained in the fixtures assigned to that closeout.

On November 26, 2026 the owner formally accepted LC-1G.1, including its documented limitations, and authorized LC-1G.2 only. The accepted compiler baseline is `613f195758d5cdd19d932d244bf1254ee59b2e2b`. The technical review is `LanguageCompletion/LC-1G.1a-INTERNAL-SYMBOL-VERIFICATION-REPORT.md`, SHA-256 `3F6F37DD672DB0E04DF066F690AC982A23131A607F13CDB50B1F2A51FF5DFE7F`. The implementation evidence is `LanguageCompletion/LC-1G.1-INTERNAL-SYMBOL-INTEGRATION-REPORT.md`, SHA-256 `35ACDFC0F35DF86212E3D7DC8E0469C9D4E25B1D0B019F80690DB7C5BC5353DD`. That review recommended acceptance and did not itself record it. This paragraph records the acceptance. It does not complete VB-030 and it does not accept LC-1G.2.

The accepted internal behavior is: constructed and substituted annotations stay on the symbol that carries them; a reduced extension stores original-arity annotations and later constructions of one partial reduction do not overwrite each other; a class constraint captures a declaration annotation and does not by itself prove a non-null result; `As <NotNull> T` remains a normal-completion postcondition independent of the substituted annotation; retargeting forwards stored annotations; an event declaration captures nested type-argument annotations; `IEventSymbol.NullableAnnotation` and `IMethodSymbol.TypeArgumentNullableAnnotations` stay `None`; default symbol equality is unchanged. The documented limitations that remain are the LC-1F limitations below, the absence of `Class?`, and the absence of public nullable API exposure. The metadata behavior is accepted in the following paragraph. LC-1G.1 does not complete VB-030.

On November 27, 2026, at 02:30:28 UTC, the owner formally accepted LC-1G.2, including LC-1G.2a and its documented limitations, and authorized LC-1G.3 only. The accepted compiler baseline is `6b937cd7cbcb283d5abe4eeb8c492ccd0858b766`. The original implementation is `440c44bb68ae20091da0aab62ec5673e5e898a67`. The closeout implementation is the accepted baseline. The implementation evidence is `LanguageCompletion/LC-1G.2-NULLABLE-METADATA-INTEGRATION-REPORT.md`, SHA-256 `5E05D3B5D21DD41E17B278143594F8B480D8C3CAFC1F23A909EE596880E49445`. The technical review is `LanguageCompletion/LC-1G.2a-METADATA-CORRECTNESS-CLOSEOUT-REPORT.md`, SHA-256 `96E4741455A59BA95CCB0EF5F077B9F569F29594C604FB695CF5880FE948B984`. That review recommended acceptance and did not itself record it. This paragraph records the acceptance. It does not complete VB-030 and it does not accept LC-1G.3.

The accepted metadata behavior is: tuple element annotations, including long-tuple `Rest`, round-trip through standard `NullableAttribute` bytes; nested generic and array annotations are preserved; an event emits and decodes its constructed type without a public event annotation; an imported reference constraint keeps its annotation; a missing predefined `NullableAttribute` is embedded; a predefined `NullableAttribute` that exists but lacks either standard constructor reports `ERR_MissingRuntimeHelper` and is not replaced by a second definition; a netmodule declaration keeps a nested annotation. These limitations stay accepted:

- A predefined `NullableAttribute` with both standard constructors and an incorrect base type follows the existing inspected compiler-contract behavior.
- VB.Next does not currently emit `NullableContextAttribute`.
- An unrecognized malformed attribute blob may leave a valid enclosing nullable context in force.
- A recognized unusable nullable transform recovers under the established decoder policy.
- Public nullable symbol API integration remains incomplete.
- `NullablePublicOnly` retains its deferred disposition.

On November 27, 2026, at 02:59:36 UTC, the owner formally accepted LC-1G.3, including its documented limitations, and authorized LC-1G.4 implementation only. The accepted verification baseline is `1a8941af87fb9c48025566550132697547e81b78`. LC-1G.3 changed tests and documentation only. It did not modify production compiler code. The technical review is `LanguageCompletion/LC-1G.3-FRAMEWORK-REFLECTION-COMPATIBILITY-REPORT.md`, 27251 bytes, SHA-256 `51C43C7C887CA47297C594CC08A4578EC6BEBD8A093756AFA23F38046789D912`. That review recommended acceptance and did not itself record it. This paragraph records the acceptance. It does not complete VB-030 and it does not accept LC-1G.4.

The seven framework obligations are accepted with these dispositions. Exact modern .NET nullable attribute behavior passed for the existing .NET 10 emit references and for exact .NET 11. Exact .NET Framework 4.7 attribute compilation and reference behavior passed for compilation, diagnostics, metadata, import, and IL. Compiler-generated attributes are embedded only where the target does not already supply a compatible definition: .NET Framework 4.7 and 4.7.2 embed one `NullableAttribute`, and .NET 11 uses the predefined type. The previously recorded .NET Framework 4.7.2 `NullabilityInfoContext` test-project failure was a test-architecture correction. Those facts compile only for the modern host, and the net472 emit-test build completed with zero errors. Reflection interpretation passed on the .NET 11 runtime with `NullabilityInfoContext` and on the net10.0 host through the existing reflection facts. Analysis does not require a modern framework API, and the portable compiler does not reference `NullabilityInfoContext`. Older-target fallback passed, including the exact .NET 11 reference and runtime check.

Exact .NET Framework 4.7 verification used `microsoft.netframework.referenceassemblies.net47` 1.0.3. Exact .NET 11 verification used the installed `Microsoft.NETCore.App.Ref` 11.0.0 reference pack, whose `System.Runtime` identity is 11.0.0.0, and ran on `Microsoft.NETCore.App` 11.0.0. Existing .NET 10 reflection verification remains the net10.0 host facts. The successful net472 command is `dotnet build src/Compilers/VisualBasic/Test/Emit/Microsoft.CodeAnalysis.VisualBasic.Emit.UnitTests.vbproj -c Release -f net472 --nologo --no-restore`.

These LC-1G.3 limitations stay accepted:

- Exact .NET Framework 4.7 CLR execution was not performed.
- Exact 4.7 reference compilation is not equivalent to exact historical runtime execution.
- The 4.7 reference pack does not contain `System.ValueTuple`.
- No additional tuple dependency was introduced.
- `NullabilityInfoContext` is unavailable on the older framework targets.
- Older-target metadata inspection used a metadata reader.
- Individual older-target flow-attribute fixtures were not all repeated.
- A separate exact .NET 11 C# consumer matrix was not repeated.
- The historical prebuilt net11 image read against net10 references remains distinct from the exact .NET 11 verification.
- One intentionally stopped additional scan produced no result.

Supplemental owner-provided evidence is a string presence check, not a complete assembly API inventory. The .NET 11 `System.Runtime` image contains the v11.0 target identity, `NullableAttribute`, and `NullabilityInfoContext`. The .NET 10 `System.Runtime` image contains the v10.0 identity and the same two type names. Neither scanned net47 nor net472 `mscorlib` contains those strings. The net472 emit-test build completed with zero errors.

LC-1G.5 through LC-1G.7 remain unauthorized. LC-1G.4 is authorized for implementation and is not owner-accepted. Implementation stopped before a production change: a shared compiler type cannot carry one annotated use, and a public projection was not introduced. The evidence is `LanguageCompletion/LC-1G.4-PUBLIC-NULLABLE-API-INTEGRATION-REPORT.md`. That report does not accept LC-1G.4.

On November 27, 2026, at 03:20:43 UTC, the owner approved Option A: an immutable public annotation projection outside the compiler symbol hierarchy. The architecture-stop baseline is `669b63edb3fc898558d7564b0af2fb07aae16089`. A compiler `TypeSymbol` subclass is not the selected approach. The projection carries an immutable annotation, preserves the specialized public interface of the underlying type, unwraps to the compiler symbol on re-entry, and preserves applicable annotations when a public operation needs them. Default equality and hash behavior stay on CLR identity. This authorizes LC-1G.4a, the public annotation projection architecture proof, only. LC-1G.4b is public symbol API integration and was not authorized by that decision. LC-1G.4c is semantic-model nullability and consolidated public API verification and was not authorized by that decision. Those names subdivide the existing LC-1G.4 phase. They are not new language features. LC-1G.4 is not complete. Semantic-model flow integration is not part of LC-1G.4a.

LC-1G.4a implemented that projection as `PublicTypeProjection` in `src/Compilers/VisualBasic/Portable/Symbols/PublicTypeProjection.vb`. It is not a `TypeSymbol`. `WithNullableAnnotation` returns the projection for `Annotated` and `NotAnnotated`, and returns the existing compiler symbol for `None`. Named types, error types, arrays, and type parameters keep `INamedTypeSymbol`, `IErrorTypeSymbol`, `IArrayTypeSymbol`, and `ITypeParameterSymbol`. `EnsureVbSymbolOrNothing` unwraps a projection before the existing cast. Public `ISymbol.Equals` recognizes a projection. `SymbolEqualityComparer.Default` ignores reference nullable annotations. `SymbolEqualityComparer.IncludeNullability` observes the projection annotation and stored nested type-argument and array-element annotations. Internal `TypeSymbol.Equals` is unchanged. Public named-type `Construct` records annotations on a newly constructed type and does not stamp the shared definition. LC-1G.4 is not complete. The evidence is `LanguageCompletion/LC-1G.4a-PUBLIC-PROJECTION-ARCHITECTURE-PROOF-REPORT.md`.

On November 27, 2026, at 04:04:57 UTC, the owner formally accepted LC-1G.4a, including its documented limitations. The accepted implementation is `58b0360cc9cbde3e1af0ecc3d8e2f71db27bd8bf`. The accepted architecture is the immutable public annotation projection outside the compiler symbol hierarchy. Accepted limitations include the absence of separate fixtures for tuples, unbound generics, and anonymous types; pointer-like metadata remaining an error type; `VisualBasicSymbolVisitor` not accepting a projection; repeated `WithNullableAnnotation` allocating; and identity construction not stamping a shared definition. This acceptance does not accept LC-1G.4 or the rest of the public nullable API surface. The owner authorized LC-1G.4b only. LC-1G.4c, LC-1G.5 through LC-1G.7, LC-4, and `NullablePublicOnly` remain unauthorized. The report is 34843 bytes, SHA-256 `38CA2A44931193B6FDE3A2037B9185935B0322CEFA86998DCF3090FBCCDAD4CF`.

On November 27, 2026, at 13:55:57 UTC, the owner formally accepted LC-1G.4b.1, including its documented proof limitations, and permanently approved Option A as the public annotation projection architecture for LC-1G.4b. The accepted evidence is `LanguageCompletion/LC-1G.4b.1-IDENTITY-CONSTRUCTION-ARCHITECTURE-RESOLUTION-REPORT.md`, 39230 bytes, SHA-256 `E551DDD5CDFD7BDF55B16D871FE79239F80C87A224C0F0944AC76F78BC3371E1`. Accepted proof limitations include member views for fields, properties, methods, and parameters, with events and unrecognized members still forwarded; per-call member allocation; and the method view remaining a bounded representation at the time of that proof. This acceptance authorizes LC-1G.4b.2 only. It does not accept LC-1G.4b or LC-1G.4. LC-1G.4c, LC-1G.5 through LC-1G.7, LC-4, and `NullablePublicOnly` remain unauthorized.

LC-1G.4b.2 completed the public symbol API on Option A. The implementation commit is `39bf619009098ea2f760d95c8b2e8d020ed66c5e`. The reduced-receiver correction is `9731dc6e58353cfd5ecc75358a4bba41e860de16`. Named-type and method identity construction, member and event projection, reduced-extension public argument mapping, anonymous member annotations, arrays, tuples, containing types, imported constraints, retargeted public symbols, and compiler re-entry preserve the requested annotations. Default equality, `IncludeNullability`, and hash behavior stay on the proved contracts. An unadorned Visual Basic type parameter remains `NullableAnnotation.None`. An event's top-level annotation remains `None`; annotations inside its delegate type are preserved. `Nullable(Of T)` is not a nullable reference annotation. Public `TypeInfo` nullability remains LC-1G.4c. LC-1G.4b is technically ready for formal owner acceptance and is not owner-accepted. LC-1G.4 is not complete. LC-1G.4c, LC-1G.5 through LC-1G.7, LC-4, and `NullablePublicOnly` remain unauthorized. The evidence is `LanguageCompletion/LC-1G.4b.2-PUBLIC-SYMBOL-API-INTEGRATION-CLOSEOUT-REPORT.md`.

On November 27, 2026, at 15:41:31 UTC, the owner formally accepted LC-1G.4b, including LC-1G.4b.2, LC-1G.4b.3, and their documented limitations, on published baseline `46674f536be83dc47ca00c66b1c3dae9ae07e4d3`. The accepted verification report is `LanguageCompletion/LC-1G.4b.3-FINAL-PUBLISHED-BASELINE-VERIFICATION-REPORT.md`, 41582 bytes, SHA-256 `50D9EE177D11F52D5C3C81DDE6EA3EB96857BB8344D8A618755DCD820CF4BF22`. Option A remains the approved immutable public annotation projection. This acceptance authorizes LC-1G.4c only. It does not accept LC-1G.4c or LC-1G.4. LC-1G.5 through LC-1G.7, LC-4, and `NullablePublicOnly` remain unauthorized. Both LC-1G.2a observations remain open for LC-1G.7. The LC-1G.4b.3 performance observations stay recorded for later verification and are not an optimization task.

LC-1G.4c is implemented and technically verified. It is not owner-accepted. `GetTypeInfo` reports expression nullability from the existing nullable-flow walker. The member semantic model captures that result for its own bound method block, does not publish diagnostics or constructor facts, and does not introduce a second walker. `VisualBasicTypeInfo` supplies the original and converted `NullabilityInfo`. The public type annotation is the flow state applied with `WithNullableAnnotation`, reusing the approved projection. A standalone speculative expression remains `NullableFlowState.None` because that API does not have the enclosing method body. The historical matrix on this implementation is 1,654 passed, 0 failed, and 35 skipped. Twenty-one new semantic-model tests passed. LC-1G.4 is technically complete and is awaiting owner acceptance of LC-1G.4c. LC-1G.5 through LC-1G.7, LC-4, and `NullablePublicOnly` remain unauthorized.

LC-1G.4c.1 found that an explicit lambda parameter written `As String?` still bound as `Nullable(Of String)`, reported BC33101, and exposed annotation `None` and flow `NotNull`. That binding originated in LC-1D and was not an accepted language decision. LC-1G.4c.2 stores the declaration annotation on the lambda parameter. `As String?` is `String` with annotation `Annotated`, initial flow `MaybeNull`, and an unchecked use warns BC42512. An inferred parameter receives the delegate parameter annotation. An explicit parameter keeps the annotation written on it. `Integer?` remains `Nullable(Of Integer)`. Internal `Unknown` on a reference remains public `MaybeNull` and still does not warn.

LC-1G.4c.3 demonstrated that the lambda parameter kept its declaration annotation while the synthesized anonymous delegate Invoke parameter reported `None`. A nonnullable inferred delegate therefore did not warn BC42513. LC-1G.4c.4 carries that existing annotation through anonymous delegate construction. `As String?` is Annotated, `As String` is NotAnnotated, and `As Integer?` stays oblivious. A multiline lambda return uses the slice 10b declaration path: `As String?` is a nullable reference, and `As Integer?` remains `Nullable(Of Integer)`. The existing flow walker reads that return annotation. Default equality, hashing, CLR identity, and the emitted delegate template stay shared. The shared template cannot encode two conflicting nullable attributes; a named delegate still emits `NullableAttribute`, and the inaccessible anonymous template does not. `CreateArrayTypeSymbol` defaults an omitted element annotation to `None`. An explicit argument preserves it. On November 27, 2026, the owner formally accepted LC-1G.4c, including LC-1G.4c.1 through LC-1G.4c.4 and their documented limitations, on production commit `7adc9912ca072ef937cd1e6d040ac2cceb76a2aa`. The acceptance documentation baseline is `58ef71ebf9b15ac18b3838a76e9f429c1e032acb`. LC-1G.4, including the accepted LC-1G.4a projection and LC-1G.4b public symbol integration, is formally closed. The accepted compiler is Release net10.0, 6,551,552 bytes, SHA-256 `0C464DDDDC3B96A53B082B14359D652EA9A02E03DED16ACFEE95F70DF14B149E`, written 2026-11-27 17:44:22 UTC. Public API obligations 1 through 12 are accepted. LC-1G is not complete. A single-line lambda still does not bind its `As` clause. That pre-existing gap is a future consistency review and is not an authorized implementation. Body-inferred returns stay `None`. Initializer expressions do not receive method-body flow. Standalone speculation stays flow `None`. The shared anonymous template still cannot carry contradictory nullable attributes. Mid-capture cancellation remains an accepted verification limitation. On November 27, 2026, the owner formally accepted LC-1G.5, including its six tooling obligations, documented semantic limitations, and bounded verification limitations. The accepted production commit is `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. The accepted Release net10.0 compiler is 6,553,600 bytes, SHA-256 `A1E4AEB0DE2C91EA98F12A62A6D2B4CD11E8832B0A1723309F8BDC62B1397E44`, written 2026-11-27 18:54:18 UTC. A `vbnext` compilation with annotations enabled shows a nullable reference as `String?` in symbol display, Quick Info, and generated signatures. Visual Basic 17.13 text does not gain that marker. Completion, rename, and Signature Help suites were not executed. The existing compiler remains the semantic authority, and the existing nullable-flow analysis remains the only flow authority. Three intermittent observations remain open for LC-1G.7 and are not resolved by this acceptance: the LC-1G.2a substitution BC42512, the unexplained test-host crash, and the one-time LC-1G.5 BC42511 in `ExactNet47_FixtureSuppliedNotNullIsRecognized`. This acceptance authorizes LC-1G.6 implementation and verification only. LC-1G.7, LC-4, and `NullablePublicOnly` remain unauthorized. The evidence is `LanguageCompletion/LC-1G.5-IDE-ANALYZER-AND-DIAGNOSTIC-INTEGRATION-REPORT.md`, 35,189 bytes, 75 sections, SHA-256 `0675A69AA2A468BF4A9C27920C49182E46FA20CB017742AF52594BD7B14DE39E`. On November 27, 2026, the owner formally accepted LC-1G.6, including its nine authoritative obligations, the permanent tests at `ac0c1565c326b94de3322e43695c282293b12e48`, and the documented verification limitations. No production correction was required. The production sources remain `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. The accepted verification compiler is the Release `net10.0` assembly, 6,553,600 bytes, written 2026-11-27 19:54:48 UTC, SHA-256 `EFDEA4D051DF0E91215A13236B9031ACCD694A74B7713BD1544F37634A4E4EA7`, rebuilt from those unchanged sources. It is distinct from the historical LC-1G.5 artifact `A1E4AEB0DE2C91EA98F12A62A6D2B4CD11E8832B0A1723309F8BDC62B1397E44`. Accepted verification limitations: live Hot Reload was not executed; the Visual Studio debugger was not executed; metadata deltas were not applied to a running process; dedicated nullable multi-generation verification was not executed; local-slot bytes were not separately inspected; nullable-specific async and iterator fixtures were not added; nullable-specific active-statement fixtures were not added; separate nested-generic EnC fixtures were not added; and the C# EnC regression suites were not repeated because shared production infrastructure was unchanged. Three intermittent observations remain unresolved for the authorized LC-1G.7 review: the LC-1G.2a substitution BC42512, the unexplained test-host crash, and the one-time LC-1G.5 BC42511 in `ExactNet47_FixtureSuppliedNotNullIsRecognized`. This acceptance authorizes LC-1G.7 consolidated integration verification and narrowly scoped corrections to demonstrated defects within the previously accepted nullable implementation. It does not accept LC-1G.7, LC-1G as a whole, or VB-030. The evidence is `LanguageCompletion/LC-1G.6-NULLABLE-EDIT-AND-CONTINUE-INTEGRATION-REPORT.md`, 31,374 bytes, SHA-256 `EAA08825F65C810A9AC256DD2A2D8FC55285B0AA5556018DD8D2C6A893BB61D7`. On November 27, 2026, the owner formally accepted LC-1G.7 and formally closed LC-1G, including the consolidated inventory of 48 obligations and the nine Edit and Continue obligations represented by their existing inventory row. No production correction was required. The permanent cross-language tests are `c44f1db3be20a6ea65a6ffbdbb7400f0a5ddc216`. The accepted compiler is the Release `net10.0` assembly, 6,553,600 bytes, written 2026-11-27 20:38:02 UTC, SHA-256 `3DBDC692E7D1F8FA3E0EBBF6643561E04A8FD0042285938FA6E33E75A952AB70`, rebuilt from unchanged production sources `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. The accepted nine-group baseline is 1,659 passed, 0 failed, and 35 skipped, including the final nullable filter of 518 passed and 6 skipped. The owner accepts the three residual intermittent risks. Their root causes remain unknown, and none is recorded as resolved. `Substitution_EveryConstructedSymbolKeepsItsArgument` is not selected by `FullyQualifiedName~Nullable`. Previously accepted semantic and verification limitations remain accepted, including the limitation that a separate representative analyzer allocation benchmark was not reported. VB-030 is not complete. At that closure, LC-4, `NullablePublicOnly`, the deferred single-line lambda `As` clause, and subsequent slices remained unauthorized. Later, on November 27, 2026, the owner authorized LC-4. The LC-4 documentation reconciliation is technically complete and awaits formal owner acceptance. It does not complete VB-030. `NullablePublicOnly` and the single-line lambda `As` clause remain deferred. That was the status at `e6c68048aba647eb0740fd8367a8c298a2b2aeb3`. On November 27, 2026, the owner formally accepted LC-4, including LC4-1 through LC4-8, by VB030-OD-CLOSURE-1, and formally closed VB-030 within its approved VB.Next 1.0 scope by VB030-OD-CLOSURE-6. `NullablePublicOnly` and the single-line lambda `As` clause remain deferred, unassigned, and explicitly nonblocking, by VB030-OD-CLOSURE-2 and VB030-OD-CLOSURE-3. A `notnull`-style constraint remains an unapproved design candidate and does not block closure, by VB030-OD-CLOSURE-4. The mission stays unchanged, by VB030-OD-CLOSURE-5. Accepted limitations and residual risks A, B, and C remain. The accepted production sources remain `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. No subsequent slice is authorized. The current normative description is [Current accepted behavior](#current-accepted-behavior). The consolidated evidence is `LanguageCompletion/LC-1G.7-CONSOLIDATED-NULLABLE-INTEGRATION-VERIFICATION-REPORT.md`. The closure record is `LanguageCompletion/LC-1G-FORMAL-OWNER-ACCEPTANCE-AND-CLOSURE-REPORT.md`.

The approved sequence is in [vbnext-lc1g-integration-plan.md](vbnext-lc1g-integration-plan.md): LC-1G.4 is public Roslyn nullable APIs, LC-1G.5 is IDE, analyzer, and diagnostic integration, LC-1G.6 is Edit and Continue, and LC-1G.7 is consolidated acceptance. `NullablePublicOnly` is not one of those slices. Two observations from the LC-1G.2a regression stay open for LC-1G.7 and are not confirmed defects: `Substitution_EveryConstructedSymbolKeepsItsArgument` once reported an unexpected BC42512 on `methodText` under a parallel run and then passed in isolation, with `xUnit.MaxParallelThreads=1`, and in the recorded default run; the first full nullable filter after the missing-constructor diagnostic aborted with a test-host crash and no dump, and the crash cause was not established. The evidence is `LanguageCompletion/LC-1G.2a-METADATA-CORRECTNESS-CLOSEOUT-REPORT.md`, section 16. LC-1G.4c.4 ran the named substitution test independently and it passed. That test is not selected by `FullyQualifiedName~Nullable`. Neither observation has a root-cause resolution. LC-1G.7 must include both when it is separately authorized.

These limitations stay accepted. A later missing warning is not one of them.

- A handler taint stays after a later non-null reassignment, and it stays inside a later null check.
- Handler recovery still falls back to matching a local by name when the bound symbols are not the same object.
- Recursive base-case inference is incomplete.
- Member initialization through an alias is incomplete.
- Nested-condition diagnostics stay conservative.
- A custom setter invalidates a member fact.
- A possible alias invalidates a member fact.
- Loop widening drops original-input distinction and value carriers.
- `DoesNotReturnIf` body verification is absent.
- Accessor-only `MaybeNull` and `NotNull` attributes are not flow annotations.
- `value.Echo(Of String?)()` remains BC36907 when reduction has already fixed every type parameter. That is existing Visual Basic behavior, not an accepted nullable defect.

## Current accepted behavior

This section is the normative description of nullable reference types after LC-1G closure and the LC-4 documentation reconciliation. It does not add syntax, diagnostics, or semantics. It does not accept LC-4 and it does not complete VB-030. Evidence that is outside this repository is under `D:\Development\VBNext\Evidence\LanguageCompletion\`. The examples below are the forms already locked by this note or by permanent tests named with them. They were not recompiled for LC-4.

### Purpose

On `LanguageVersion.VbNext`, a reference type written with `?` may be `Nothing`. A reference type written without `?` is a non-nullable reference for nullable analysis. The feature is a modernization of Visual Basic. It is not a translation of C# nullable reference types, and it does not claim the same warnings or the same exhaustiveness.

### Activation and compatibility

`default` and `latest` stay on Visual Basic 17.13. Choosing `vbnext` does not turn nullable analysis on. The `/nullable:` values remain `disable`, `annotations`, `warnings`, and `enable`, and `disable` is the default on `vbnext`. The MSBuild property is `Nullable`, with the same four words. The switch is ignored unless the language version is `vbnext`. An unrecognized value is BC2014, `the value '{1}' is invalid for option '{0}'`.

`#Nullable Enable`, `#Nullable Disable`, `#Nullable Warnings`, `#Nullable Annotations`, and `#Nullable Restore` set the context for the rest of the file. `Restore` returns to the project switch. Before the first directive, a file uses the project switch, except that on `vbnext/main` (IDE-3C G-1, not yet in published Preview 4) a recognized generated file starts disabled (see [Generated code (IDE-3C G-1)](#generated-code-ide-3c-g-1)). A bad setting is BC37379, `#Nullable must be followed by Enable, Disable, Warnings, Annotations, or Restore.` Visual Basic 17.13 reports `#Nullable` as an unrecognized directive.

There is no null-forgiving postfix. `!` remains the dictionary operator. `Nothing`, `Is Nothing`, and `IsNot Nothing` keep their existing meanings. `Integer?` remains `Nullable(Of Integer)` whether annotations are on or off.

With annotations off, `String?` is still BC33101: the type must be a value type or a type argument constrained to `Structure` in order to be used with `Nullable` or the nullable modifier. Reference types stay oblivious (`NullableAnnotation.None`).

### Syntax

With annotations on, the accepted forms are the existing `?` after a type:

```vb
Dim name As String? = Nothing

Function Find(id As Integer) As Customer?
End Function

Sub Save(customer As Customer?)
End Sub

Class Box(Of T)
    Public Value As T?
    Public Property Item As T?
    Public Function Id(value As T?) As T?
    End Function
End Class
```

`String?` is still `String`. The `?` is an annotation. It does not create `Nullable(Of String)` and it does not change CLR type identity. `Function Id(Of T)(value As T?) As T?` is the unconstrained form covered by `NullableAnnotationTests`. A `Structure` constraint still means `Nullable(Of T)`.

`String?()` is an array of nullable strings. `String()?` is an array reference that may be `Nothing`. A `?` before an array rank annotates the element. A `?` after an array rank annotates that array. `Public A()? As String` does not parse; the permanent test is `NullableDeclarationTests`. Write `As String()?`. `List(Of String?)` annotates the type argument. `List(Of String)?` annotates the list. In a declaration `As` clause the array `?` may be followed by an initializer or a default value, as in `Dim words As String()? = Nothing`, `Public F As String()? = Nothing` and `Optional p As String()? = Nothing`; there `=` always starts the initializer. After an expression, `?=` and `?.` keep their meaning (IDE-2P).

The same `?` is accepted, when annotations are on, for parameters, returns, fields, properties, locals, array elements, generic type arguments, tuple elements, delegate returns, lambda parameters, and a multiline lambda return. A single-line lambda still does not bind an `As` clause. That form is deferred and is not implemented. Nested constructions use the same marker on the type that carries the annotation. An inferred local may keep declaration annotation `None` while flow state describes the initializer. An inferred field without an `As` clause stays oblivious.

#### Expression type contexts (IDE-2O.3)

Owner authorization t450u (IDE-2O, December 2, 2026) extends the accepted syntax to the expression type contexts below. The extension is bounded. No other context and no new spelling is approved.

With `vbnext` and annotations on (`enable` or `annotations`), the existing `?` is also an annotation in these contexts, including positions nested inside them:

- The element type of an array creation, including tuple elements: `New String?() {}`, `New String?(n - 1) {}`, `New (String?, Integer)() {}`, `New (T?, String)() {}`, `New List(Of String?)() {}`.
- Generic type arguments inside the type of an object creation: `New List(Of String?)()`, `New Dictionary(Of String, List(Of String?))()`.
- The target type of `CType`, `DirectCast` and `TryCast`: `CType(value, String?)`, `DirectCast(value, List(Of String?))`, `TryCast(value, Customer?)`.

Type parameters follow the declaration rules:
- A reference-constrained or unconstrained `T?` is an annotation.
- A `Structure`-constrained `T?`, and a value type such as `Integer?`, remain `Nullable(Of T)` in every context.

Semantics:
- **Array creation.** The resulting compile-time array type keeps the element annotation. `New String?() {}` has type `String?()`. A successfully evaluated array creation, including a converted array literal, has flow state `NotNull`. The element annotation is unchanged, and no element is inferred non-`Nothing` (IDE-2P).
- **Object creation.** The constructed type keeps nested type-argument annotations. A successfully created reference object is not `Nothing`, by the existing flow rules.
- **Casts.** A cast target annotation is a compile-time type contract. It does not change the CLR cast operation.
  - The result's flow state follows the existing cast rules. The annotation never makes a result non-`Nothing`.
  - `TryCast` keeps accounting for a failed conversion and for `Nothing`.
- Conversion classification and overload resolution are unchanged. The annotation information affects only nullable analysis.

Excluded contexts keep their existing behavior and diagnostics:
- **The instantiated type itself.** `?` directly on the reference type being instantiated is not an annotation. `New Customer?()` is still rejected with BC33101.
  - Nullable value-type construction such as `New Integer?()` is unchanged.
  - The nullable array element types above are unaffected.
- **Runtime type tests.** `GetType(…)` and `TypeOf … Is …` are not annotation contexts, including any reference annotation nested in them. They keep BC33101.
- **Method-call type arguments.** They keep their existing accepted support.
- **Annotations off, and older language versions.** With annotations off (`warnings`, `disable`) and in Visual Basic 17.13, `default` and `latest`, these contexts keep their existing diagnostics: BC33101, as at any other reference position. `default` and `latest` are Visual Basic 17.13.

### Declaration annotations and flow state

A declared annotation is part of the signature the author wrote or the metadata that was imported. Flow state is a fact about one use. A variable declared `String?` may be flow-proven non-`Nothing` after `If name IsNot Nothing`. That refinement does not change the declaration symbol and does not change the CLR type. A declared non-nullable reference (`String` with annotations on) is `NotAnnotated`. An oblivious reference is `None`: nullable analysis does not treat it as a promise. Flow-proven non-`Nothing` and potentially `Nothing` are states of the nullable flow analysis. The analysis is conservative. It does not prove that every value is non-`Nothing`.

`NullableFlowAnalysis` is the only flow authority. Compiler binding remains the declaration authority. No second flow engine, IDE nullable model, or Edit and Continue nullable model was added.

The flow policies approved on November 26, 2026 stay in force, including inferred generic method arguments, reduced extension receivers, declared contracts for ordinary callers, recursive bodies that are not proved by their own contracts, conservative `On Error` and `Resume` invalidation, and `NotNull` winning over `MaybeNull`. Assignment, initialization, conditional tests, `Is Nothing` and `IsNot Nothing`, calls, returns, loops, and constructor initialization use that engine. Exceptional flow and recursive contracts stay conservative, as the accepted limitations record.

### Inferred tuple literal elements

The owner approved this rule on December 1, 2026 (IDE-2I). On `vbnext`, the natural type of a tuple literal keeps the declared annotation that each element contributes, by the rule generic method type inference already uses. A local or parameter declared with an annotated reference type, such as `As String?`, contributes `Annotated`. A local or parameter declared with a non-annotated reference type, such as `As String` with annotations on, contributes `NotAnnotated`. Parentheses and conversions around the local or parameter are looked through. Every other element expression contributes `None`, as before. Nested annotations inside a constructed element type, such as `List(Of String?)` or `String?()`, are part of that element type and are kept.

```vb
Dim name As String? = GetName()
Dim person = (Name:=name, Id:=1)       ' (Name As String?, Id As Integer)
Console.WriteLine(person.Name.Length)  ' BC42512
```

The contribution is the declaration annotation, not the flow state. A guarded nullable reference still contributes `Annotated`, so this is the same as an explicitly declared `(Name As String?, Id As Integer)`:

```vb
If name IsNot Nothing Then
    Dim person = (Name:=name, Id:=1)
    Console.WriteLine(person.Name.Length)  ' BC42512
End If
```

Tuple-element flow refinement is deferred. The annotation lives in the accepted logical element storage on the `ValueTuple` chain that binding constructs for that literal, including `Rest`. CLR tuple identity, the emitted image, default equality, and hashing are unchanged. Visual Basic 17.13, `default`, and `latest` are unchanged, and a disabled or oblivious declaration contributes `None`.

### Generated My namespace

The generated `My` namespace follows the compilation's nullable annotation context. On `vbnext`, when `/nullable:enable` or `/nullable:annotations` turns annotations on, the template declares the parameter of the Windows Forms `MyForms.Dispose__Instance__` as `ByRef instance As T?`, because the method sets it to `Nothing`. It declares Web `My.Request` and `My.Response` as `HttpRequest?` and `HttpResponse?`, because they return `Nothing` when no `HttpContext` is current. The annotated `Dispose__Instance__` throws `NullReferenceException` for a `Nothing` argument, as the original did. The generated form setter never passes `Nothing`. With `/nullable:warnings`, `/nullable:disable`, an omitted option, or Visual Basic 17.13, `default`, or `latest`, the original template is used, and the output is byte-identical to the compiler before the correction. Warnings-only mode has annotations off, so the original declarations are oblivious and report nothing. The compiler selects the template with a compiler-owned conditional-compilation symbol that a project cannot define, and caches each template by its parse options, so compilations with different settings never share one. CLR signatures and runtime behavior are unchanged. User code that declares the same incorrect contracts still reports `BC42510` and `BC42511`. With warnings enabled, an unchecked use of `My.Request` or `My.Response` can now report that the value may be `Nothing`.

### Designer-generated constructors

This subsection is the accepted IDE-3C K-1+K-3 guidance. It applies to Preview 4 and to the integrated G-1 implementation on `vbnext/main`, except where a sentence names G-1. It changes no rule. The accepted LC-1F.4 boundary stays in force, the specification is unchanged, and no framework-specific rule is added.

The terms below are kept apart:

- A source constructor is a `Sub New` written in a project source file, such as the Visual Studio template constructor in `Form2.vb` or `Window2.xaml.vb`.
- A synthesized constructor is the constructor the compiler supplies when the type has no source `Sub New`. For a designer-generated form or window, it contains a compiler-injected `InitializeComponent()` call.
- Generated designer members are declared in designer-generated source, such as `components`, the `WithEvents` control fields, and `InitializeComponent` itself.
- User fields are declared in the user's own file, such as a non-nullable `Private ReadOnly _stages As String()` with an initializer.
- An `InitializeComponent()` call from a constructor is a call to an instance method of the same type.

Under the accepted LC-1F.4 conservative rule, a call from a constructor to an instance method of the same type discards established member facts, and `InitializeComponent()` is such a call. A source `Sub New` that calls `InitializeComponent()` can therefore report BC42517 for a non-nullable member that was initialized before the call, including by its field initializer. A form or window without a source constructor uses the synthesized constructor. Its injected `InitializeComponent()` call is not treated that way, so it does not report BC42517 for members initialized by their initializers. This difference between source and synthesized constructors is accepted. The compiler gives `InitializeComponent` no special meaning. It does not assume that `InitializeComponent` establishes non-null state or initializes any particular member.

For example, this Windows Forms code-behind, abridged from the IDE-3C fixtures, reports BC42517 at `End Sub` under `/nullable:enable`: `Non-nullable member '_stages' is not assigned a non-null value on every path out of this constructor.` The same form without the source `Sub New` reports no `_stages` warning.

```vb
Partial Class Form2
    Private ReadOnly _stages As String() = {"vb", "vbnext"}

    Public Sub New()

        ' This call is required by the designer.
        InitializeComponent()

        ' Add any initialization after the InitializeComponent() call.

    End Sub
End Class
```

Workarounds. None of these is safe in every case. Do not weaken a correct contract to remove the warning.

- Initialize the member at the constructor boundary. When the form or window has no source constructor, the field initializer is enough. In a source `Sub New`, assign the member after the `InitializeComponent()` call. Do this only when the assigned value is the intended value and the designer code does not depend on the member. Assigning before the call does not help.
- Declare the member with a nullable reference annotation (`As T?`) only where `Nothing` is a valid state of the member. Flow analysis then tracks it, and a use where its state may be `Nothing` reports a nullable warning until a check or an assignment establishes a value. Do not annotate a member only to silence BC42517.
- Omit an unnecessary source `Sub New`, one that only contains the template call. The form or window then uses the synthesized constructor. Its injected `InitializeComponent()` call is not modelled, so this is not proof that the members are non-null.
- Disable BC42517 around the constructor. Suppressing BC42517 does not establish a non-null state. Constructor-wide suppression may also hide warnings for other members reported at the same location.
- In Preview 4, as an interim measure only, add an explicit `#Nullable` directive in generated source. The limits on editing generated files below apply.

Editing generated files. Designer tools may regenerate a file and overwrite any manual edit, including a `#Nullable` directive. Whether the Windows Forms designer keeps such a directive is unverified. Manual changes to WPF `obj\*.g.vb` files are not durable, because markup compilation regenerates them on every build. Visual Basic 17.13 rejects `#Nullable`. Under G-1, a directive placed in a generated file overrides its disabled starting context, so a directive written there can also bring nullable warnings back.

Windows Forms and WPF differ:

- Windows Forms. `InitializeComponent`, `components` and the control fields are in the form's `.Designer.vb` file, which is a project source file that the designer rewrites. Under G-1, unless an explicit `generated_code` setting says otherwise, the `.Designer.vb` file is recognized as generated, so `components` is oblivious and no longer reports BC42517.
- WPF. `InitializeComponent` and the named-element fields are in `obj\*.g.vb` files that markup compilation writes on every build. The temporary markup-compile assembly also compiles `GeneratedInternalTypeHelper.g.vb`. The `.xaml.vb` code-behind is an ordinary file. Under G-1, unless an explicit `generated_code` setting says otherwise, the `.g.vb` files are recognized as generated, so BC42511 in `GeneratedInternalTypeHelper.g.vb` is no longer reported.
- In both, a user field in the code-behind keeps its BC42517 obligation in a source constructor that calls `InitializeComponent()`. G-1 does not change constructor proof semantics.

Evidence. The IDE-3C G-1 S4 fixture builds support this description. With and without G-1, `_stages` reported BC42517 at `Form2.vb(12,5)` and `Window2.xaml.vb(14,5)`, and `Form1` and `MainWindow`, which have no source constructor, reported no `_stages` warning. Under G-1, the `components` BC42517 and the `GeneratedInternalTypeHelper.g.vb` BC42511 warnings were no longer reported. Those S4 fixture runs were command-line builds outside Visual Studio. Subsequent G1-S6 live Visual Studio verification (8 of 8 Windows Forms and WPF sessions, Stable host 18.13.12503.80, deployment 72B74CF8) was formally accepted with qualifications (recommendation C17C1005, acceptance 2F613638). Together they are supporting evidence within their qualified scope, not a guarantee for every project, designer, or framework version, and not final G-1 publication acceptance. The workaround examples were not recompiled for this documentation. The optional `ReadOnly` refinement is deferred.

### Diagnostics

Warnings are reported only on `vbnext` when the nullable context enables warnings. The accepted identifiers and messages are:

| Id | Message |
| --- | --- |
| BC42510 | Possible Nothing assignment to '{0}'. |
| BC42511 | This function may return Nothing. |
| BC42512 | '{0}' may be Nothing. |
| BC42513 | Possible Nothing argument for '{0}'. |
| BC42517 | Non-nullable member '{0}' is not assigned a non-null value on every path out of this constructor. |
| BC42518 | Member '{0}' is not non-null on every path that returns from this method. |
| BC42519 | Member '{0}' is not non-null on every path that returns {1}. |
| BC42520 | '{0}' is not an accessible field or property for this member contract. |
| BC42521 | '{0}' returns a weaker nullable contract than the member it overrides. |
| BC42522 | Parameter '{0}' does not match the nullable contract of the overridden parameter. |
| BC42523 | '{0}' returns a weaker nullable contract than the interface member it implements. |
| BC42524 | Parameter '{0}' does not match the nullable contract of the implemented parameter. |
| BC42525 | '{0}' does not promise to never return, unlike the member it overrides or implements. |
| BC42526 | Setter parameter '{0}' has a different nullable annotation from property '{1}'. |
| BC42527 | Parameter '{0}' must be non-null when this method returns. |
| BC42528 | Parameter '{0}' must be non-null when this method returns {1}. |
| BC42529 | The result must be non-null when parameter '{0}' is non-null. |
| BC42530 | Parameter '{0}' must be non-null when parameter '{1}' is non-null. |
| BC42531 | '{0}' is not a parameter of this method. |
| BC42532 | Method marked with 'DoesNotReturn' should not return. |

BC42514, BC42515, and BC42516 are not nullable-reference diagnostics. Existing warning suppression is unchanged. This reconciliation does not add a suppression syntax. These warnings do not by themselves establish C# equivalence. Overload resolution, generic inference, lambda inference, delegate relaxation, overrides, interface implementation, and extension methods keep existing Visual Basic rules except where an accepted VB-030 rule above applies. A nullable annotation is not an overload-resolution rank and is not a distinct CLR type.

The standard `System.Diagnostics.CodeAnalysis` attributes `AllowNull`, `DisallowNull`, `MaybeNull`, `NotNull`, `MaybeNullWhen`, `NotNullWhen`, `NotNullIfNotNull`, `MemberNotNull`, `MemberNotNullWhen`, `DoesNotReturn`, and `DoesNotReturnIf` are compiler analysis contracts. They are not runtime enforcement, and a declared attribute is not proof that the method body meets it. They are recognized by namespace, name, and constructor signature.

### Metadata, generics, and interoperability

The supported metadata contract is `System.Runtime.CompilerServices.NullableAttribute` with the standard byte encoding: `0` oblivious, `1` not annotated, `2` annotated, including nested type arguments and array elements. VB.Next does not currently emit `NullableContextAttribute`. The decoder still reads a `NullableContextAttribute` emitted by another compiler. A target that does not define a compatible `NullableAttribute` receives one embedded definition when nullable metadata is emitted. A predefined attribute that lacks either standard constructor reports the existing missing-runtime-helper diagnostic and is not replaced by a second definition. A predefined attribute with both constructors and an incorrect base type follows the existing compiler-contract inspection.

The flat method-level `NullableAttribute(Byte())` emitted by VB.Next preview assemblies before LC-1B (`cf80f28e8aa65e42f8e0f52c6c1fddf6d54657f0`) is not a supported contract. Those assemblies need recompilation. No second decoder was added.

Imported annotations are metadata facts. They are visible to the compiler on Visual Basic 17.13, and that language version does not gain nullable warnings or a `?` in display text from them. Parameterless metadata display without an applicable VB.Next compilation does not invent `?`. This is the same class of metadata fact already described in the mission for records, `In` parameters, and `ByRef` display. This assignment does not edit the mission document. The fact is recorded here.

Annotations on generic arguments, constructed types, constructed methods, substituted symbols, reduced extension methods, nested types, array elements, and tuple elements are stored beside CLR identity. Default equality and hashing ignore them. `SymbolEqualityComparer.IncludeNullability` observes them. An annotation does not create a distinct CLR type or a distinct compiler-symbol identity. IDE-2K found that this does not yet hold for tuple element annotations: `IncludeNullability` treats tuple types that differ only in element annotations as equal. That is an open defect awaiting an owner decision. Default equality is unaffected.

A named delegate emits `NullableAttribute`. A shared anonymous delegate template cannot carry two contradictory nullable attributes. Explicit lambda parameters keep the annotation written on them. Target-inferred lambda parameters receive the delegate parameter annotation. A multiline lambda return uses the declaration path. A body-inferred lambda return keeps the previously accepted annotation behavior and may stay `None`.

`NullablePublicOnly` is not a Visual Basic compiler option. Imported `NullablePublicOnlyAttribute` metadata is honored. The switch stays deferred.

Reference compilation was verified for `microsoft.netframework.referenceassemblies.net47` 1.0.3 and for the installed `Microsoft.NETCore.App.Ref` 11.0.0 pack. Reflection with `NullabilityInfoContext` was run on the .NET 11 runtime. Exact .NET Framework 4.7 CLR execution was not performed. Reference compilation is not a claim of universal framework compatibility. The compiler does not take a dependency on `NullabilityInfoContext`.

### Public API, tooling, and Edit and Continue

Public nullability uses `NullableAnnotation`, `NullableFlowState`, and `NullabilityInfo`. `TypeInfo.Nullability` and `TypeInfo.ConvertedNullability` carry that `NullabilityInfo`. `TypeInfo.Type` and `TypeInfo.ConvertedType` are the corresponding types, with the flow annotation applied through `WithNullableAnnotation` when the public annotation differs. `WithNullableAnnotation` returns an immutable projection for `Annotated` and `NotAnnotated` and returns the compiler symbol for `None`. The projection preserves the specialized public interface and unwraps before compiler re-entry. It is not a compiler `TypeSymbol` subclass. Default equality stays on CLR identity. Declaration annotations and flow-derived annotations stay distinct. A standalone speculative expression remains `NullableFlowState.None` because that API does not have the enclosing method body. `IEventSymbol.NullableAnnotation` remains `None`. Annotations inside an event's delegate type are preserved.

On `vbnext` with annotations enabled, symbol display, Quick Info, and generated signatures show a nullable reference as `String?`. An explicit local's public type carries that declaration annotation, so `Dim label As String?` displays `label As String?`. Visual Basic 17.13 text does not gain that marker. `CompilationOptions.NullableContextOptions` reports the same value as `VisualBasicCompilationOptions.NullableContext`. Analyzer consumption uses the public annotations. Completion, rename, Signature Help, and the broad refactoring suites were not executed for this display correction, so those surfaces are not an exhaustive tooling guarantee.

An annotation-only edit is a metadata delta. A CLR signature change remains an existing rude edit. Runtime capability checks stay the existing checks. Live Hot Reload and the Visual Studio debugger were not executed. Metadata deltas were not applied to a running process. An emitted delta is not evidence of live application.

Accepted cross-language coverage is a VB nullable interface implemented by C#, reduced extension annotations crossing VB and C#, long-tuple element metadata, and public method type-argument annotations on an imported constructed method. The permanent class `NullableConsolidatedCrossLanguageTests` contains three tests. Those three supplement existing long-tuple coverage. They are not four new tests, and they are not universal cross-language equivalence.

### Accepted limitations

Semantic limitations that stay accepted:

- `IEventSymbol.NullableAnnotation` remains `None`.
- A shared anonymous delegate template cannot encode contradictory nullable attributes.
- Body-inferred lambda returns keep the previously accepted annotation.
- Inferred locals may keep declaration annotation `None`.
- A tuple literal element contributes only the declared annotation of a local or parameter. A field, property, call result, or other expression contributes `None`, and flow state does not refine a tuple element, so a guarded nullable reference keeps `Annotated` and can report BC42512.
- Initializer expressions do not receive method-body flow.
- Standalone speculative expressions stay `NullableFlowState.None`.
- Internal `Unknown` may surface as public `MaybeNull` without a separate diagnostic.
- `On Error` and `Resume` can invalidate nullable facts, and a cycle does not prove its own body.
- Parameterless metadata display without an applicable VB.Next compilation does not invent `?`.
- An omitted public array element annotation stays `None`.
- `NotNull` wins over `MaybeNull`.
- The conservative flow limitations listed above this section stay in force.
- An unadorned Visual Basic type parameter remains `NullableAnnotation.None`.
- `Integer?` remains `Nullable(Of Integer)`.

Verification limitations that stay accepted, and that do not mean the language behavior is absent:

- Mid-capture cancellation was not reproduced.
- Concurrency verification was finite and representative.
- Some contexts have representative rather than exhaustive coverage.
- Exact .NET Framework 4.7 verification was reference compilation.
- Live Hot Reload, the Visual Studio debugger, and application of metadata deltas to a running process were not performed.
- Dedicated nullable multi-generation, local-slot, async, iterator, active-statement, and nested-generic Edit and Continue fixtures were not added.
- Separate C# Edit and Continue suites were not repeated.
- Complete completion, rename, Signature Help, and broad refactoring suites were not executed.
- Representative IL comparisons do not establish complete assembly identity.
- A separate representative analyzer allocation benchmark was not reported.

Three residual verification risks were recorded. Risks A and B stay owner-accepted: neither was reproduced after bounded investigation, no common cause was established, and neither is resolved. Risk C is closed:

- A. Unexpected BC42512 in `Substitution_EveryConstructedSymbolKeepsItsArgument`.
- B. A historical broad nullable test-host crash, whose original log was not preserved.
- C. Unexpected BC42511 in `NullableFrameworkReflectionTests.ExactNet47_FixtureSuppliedNotNullIsRecognized`. Reopened on December 2, 2026; see [IDE-2L corrections and reopened obligations](#ide-2l-corrections-and-reopened-obligations). Technically corrected by IDE-2M and formally closed by the owner within its demonstrated scope on December 2, 2026. See [IDE-2M corrections](#ide-2m-corrections) and [IDE-2N decisions and corrections](#ide-2n-decisions-and-corrections).

The accepted nine-group regression matrix is 1,659 passed, 0 failed, and 35 skipped. Overlapping selections are not unique tests. The additional accepted counts are recorded in the LC-1G.7 evidence and are not rerun here. Performance figures from that evidence are observations and future baselines, not thresholds. Performance regression has not been conclusively ruled out.

### IDE-2L corrections and reopened obligations

On December 2, 2026, the owner accepted and closed IDE-2K.1, reopened residual risk C, and authorized two bounded tuple corrections. Only the VB-030 and LC-1G obligations named here are reopened. The mission, the versioning policy, the nullable syntax, and every other accepted item are unchanged.

- Identity tuple ownership (IDE-2L.1, `ef570d46222`). A tuple whose `ValueTuple` shape is its own generic definition, such as `(T1?, T2)` inside a source-defined `System.ValueTuple(Of T1, T2)`, or one created by either `CreateTupleTypeSymbol` overload over identity type arguments, wrote its element annotations into the shared definition. The tuple symbol now owns those annotations, and shared source and metadata definitions are never written. Reads, emitted `NullableAttribute` data, metadata import, retargeting, element-name changes, and identity substitution carry the tuple's own annotations. The public `TupleUnderlyingType` presents them through the immutable identity projection. CLR identity, default equality, and hashing are unchanged. An inferred tuple literal over an identity chain still contributes no annotation. A generic substitution that changes a tuple's type arguments still does not carry its element annotations; that existing gap applies to every tuple and is unchanged.
- Tuple `IncludeNullability` (IDE-2L.2, `ba37e930b3e`). `SymbolEqualityComparer.IncludeNullability` compares each tuple element's annotation and, recursively, its element type, as C# does. Default equality, hashing, and comparisons that ignore nullability are unchanged. Unequal tuples can still share a nullable-aware hash code.
- WPF constructors (corrected by IDE-3C K-1+K-3). Under the accepted LC-1F.4 conservative rule, a constructor call to a same-type instance method discards established member facts. The generated WPF `InitializeComponent()` is such a call, so a WPF window or user control whose source `Sub New` calls `InitializeComponent()` can report BC42517 under `enable` for a member initialized before the call. A WPF window without a source constructor uses the synthesized constructor and does not report BC42517 for members initialized by their initializers. The earlier wording, that every WPF window or user control with an instance field initializer reports BC42517, was inaccurate. The specification is unchanged, and no framework-specific rule is added. The workarounds and their limits are in [Designer-generated constructors](#designer-generated-constructors). Assigning before the call does not help. The optional `ReadOnly` refinement is deferred.
- Residual risk C is reopened as a demonstrated concurrency defect. It reproduces under concurrent compilation without any flow attribute. IDE-2L.3 established the cause: nullable flow analysis treated a method body that another thread was analyzing as a recursion cycle, so a call to it was treated as maybe-null. A correction is proposed and is not authorized. Residual risks A and B stay accepted and unchanged.

### IDE-2M corrections

On December 2, 2026, the owner formally accepted IDE-2L.1 (`ef570d46222`) and IDE-2L.2 (`ba37e930b3e`) within their bounded scopes and accepted the established K.3 root cause, which supersedes the IDE-2K refutation of the `BodyInProgress` hypothesis, and authorized the bounded IDE-2M correctness closeout. IDE-2M changes only the obligations named here. The mission, the versioning policy, the nullable syntax, and every other accepted item are unchanged.

- Residual risk C (IDE-2M.1a, `45eac038e04`; IDE-2M.1b, `7f703323e5a`). Nullable flow analysis tracks the method bodies in progress for each analysis thread separately. A call to a body that another thread is analyzing is no longer treated as a recursion cycle, so concurrent compilation reports the same warnings as sequential compilation. A proof that depends on a recursion cycle is kept for the one analysis chain that computed it and is not shared, so the warnings in and around a cycle no longer depend on query order, declaration order, or thread timing. A genuine cycle still does not prove its own body, and the conservative warnings inside it remain. Risk C is technically corrected; the owner formally closed it within its demonstrated scope under IDE-2N. Residual risks A and B stay accepted and unchanged; no causal link to risk C was established.
- Constructor summaries (IDE-2M.2, `7ae85ad8998`). Constructor summaries in progress are tracked for each analysis thread. When the files of a partial class were analyzed in parallel, a chained constructor that another thread was summarizing was treated as a cycle and reported `BC42517` at `New()`. That no longer happens; a chained constructor that does not assign a member still reports `BC42517`. The LC-1F.4 conservative constructor rule, including the WPF consequence above, is unchanged.
- Tuple element annotations under generic substitution (IDE-2M.4, `793160ad321`). When a generic substitution changes a tuple's type arguments, the substituted tuple now carries each element's annotation, recursively for nested tuples. This closes the gap recorded under IDE-2L.1. Shared definitions are never written, and CLR identity, default equality, and hashing are unchanged. An inferred tuple literal over an identity chain still contributes no annotation.
- Shared generic definition annotation (IDE-2M.3). Binding `Box(Of T?)` or `Box(Of T)` written inside `Box(Of T)` writes the type argument annotations onto the shared definition, so the annotation that later queries and emitted `NullableAttribute` data see depends on query order. The defect is demonstrated and is not corrected. A correct fix needs a per-use internal identity symbol or annotation threading for generic names, which is a broader generic symbol representation change. Under IDE-2N the owner required its correction before Preview 4 and did not accept it as a limitation; the correction is not yet authorized.
- Display (IDE-2M.5). The display contract above holds after these corrections. `SymbolDisplayFormat.FullyQualifiedFormat` does not add `?`, as in C#. No display code changed.

The IDE-2L.4 regression selections were rerun on `f2e7be8177b` for .NET Framework 4.7.2 and .NET 10 with no failures, and the IDE-2H application matrix and the deployed compiler checks matched IDE-2K. Concurrency verification remains finite and representative.

Keeping cycle-dependent proofs per analysis chain costs time and memory that grow quadratically with the size of a strongly connected group of mutually recursive methods. On a guarded 200-method ring, analysis took 1,706 ms and allocated 1,206.7 MB, against 42 ms and 20.5 MB before; on an unguarded 200-method ring it took 1,631 ms and allocated 1,204.3 MB, against 43 ms and 20.5 MB before. Peak working set was about 496 MB against about 119 MB. Rings of 25 methods or fewer stayed under 40 ms. These are single IDE-2M observations, not thresholds. The owner did not accept this cost as a permanent limitation; it remains an open obligation, and a redesign is not authorized.

### IDE-2N decisions and corrections

On December 2, 2026, the owner formally accepted IDE-2M.1a, the IDE-2M.1b correctness correction, IDE-2M.2, and IDE-2M.4 within its demonstrated tuple substitution scope, and accepted the IDE-2M.5 no-change disposition. Residual risk C is formally closed within its demonstrated scope. Residual risks A and B keep their accepted status. IDE-2 remains open, and Preview 4 is not constructed. The mission, the versioning policy, and the nullable syntax are unchanged.

- Interrupted body proofs (IDE-2N.3, `a186bc52b06`, tests `7d23735c332`). A nested body proof that ended with an exception recorded an empty proof for its method, and later analysis of the same compilation reused it, so warnings inside an unguarded cycle could disappear. An interrupted computation now records nothing and is computed again. A method with no body to walk still records the empty proof. This does not reopen residual risk C.
- Open obligations. The shared generic definition defect (IDE-2M.3) must be corrected before Preview 4. The quadratic cost of cycle-dependent proofs (IDE-2M.1b) is open. Neither correction is authorized yet.
- Proof recursion depth. Body proofs are computed by nested recursion along call chains. With nullable warnings enabled, an acyclic chain of 1,000 calls between source methods overflows the stack of a default 1 MB thread, including on the command line. The defect predates IDE-2M. With nullable analysis disabled the same source compiles. It is open, and its correction needs an owner decision.
- Type syntax in expressions. With annotations on, `?` on a reference type or a non-`Structure` type parameter reports BC33101 in array creation (`New String?() {}`, `New (T?, String)() {}`), in object creation type arguments (`New List(Of String?)()`), and in `CType`, `DirectCast`, and `GetType`. Tuple and non-tuple element types behave the same. The positions listed under [Syntax](#syntax) do not name these contexts, so no binding change was made. Whether they are annotation contexts was an open specification decision. The owner decided it in IDE-2O; see [Expression type contexts](#expression-type-contexts-ide-2o3).

### IDE-2O decisions and corrections

On December 2, 2026, by owner authorization t450u, the owner formally accepted IDE-2N.3 (`a186bc52b06`, tests `7d23735c332`) and authorized the corrections below. The A1 bound-tree memoization experiment is not approved for production and is not published. Residual risk C stays closed within its demonstrated scope. Residual risks A and B keep their accepted status. IDE-2 remains open, and Preview 4 is not constructed. The mission and the versioning policy are unchanged.

- **Generic-name annotation ownership** (IDE-2O.1, `a08832fda4a`, tests `45866922c7c`). This implements the approved IDE-2M.3 architecture (approach A) and corrects IDE-2M.3.
  - An annotated use of a generic name inside its own definition is a per-use identity construction equal to the definition. Examples are `Box(Of T?)` or `Box(Of T)` inside `Box(Of T)`, including generic types nested in generic types and their containing types.
  - The shared source or metadata definition is never written.
  - Each use keeps its own annotations through binding, metadata import, member substitution, retargeting and constraint checking. Emission translates the use to its definition, keeps the CLR signature, and is independent of declaration and query order.
  - Default equality, hashing and CLR identity are those of the definition. `IncludeNullability` distinguishes differently annotated uses.
- **Body proofs** (IDE-2O.2, `292e6e22007`, tests `b9fc749e676`). This corrects the IDE-2N proof recursion depth defect and the IDE-2M.1b quadratic cost for the measured rings.
  - A body proof (non-`Nothing` return, no normal exit, parameters not `Nothing` on exit) is a set of guarantees whose initial state is the empty proof.
  - Proofs are computed per strongly connected component of the source call graph, callees before callers. The graph is a syntactic over-approximation of the reachable calls in each body, and it is discovered iteratively.
  - Each component is re-analysed with the existing flow walker in a deterministic worklist, and each result is joined into the previous one until nothing grows. A backward `GoTo` is walked to convergence.
  - A component publishes all of its results at once, after convergence. A cancelled or interrupted computation publishes nothing.
  - No recursion grows with the length of a call chain, and no depth limit, thread-stack enlargement or lock held during analysis is used.
  - Precision boundary: a guarantee is published only if a full analysis supports it under weaker callee assumptions. A cycle cannot establish a guarantee that no path supports. A larger component can only make a result more conservative. This does not claim that every compiler stack overflow is eliminated; deep expression nesting is separate.
  - The intentional flow differences:
    - A member of a guarded cycle is proved instead of conservatively warned.
    - A result that depends on a backward `GoTo` inside a cycle now warns (`BC42511`, `BC42510`), where the earlier single pass missed it.
- **Expression type contexts** (IDE-2O.3, specification `e4556fc8d49`, production `ca3acc62db6`, tests `2e43c8d5389`). These are implemented as described in [Expression type contexts](#expression-type-contexts-ide-2o3). With annotations off, and in 17.13, `default` and `latest`, the diagnostics are unchanged. The annotated and unannotated programs emit byte-identical deterministic images.
- **Limitations recorded by IDE-2O:**
  - An array-creation expression has no flow state of its own, and its type information reports `MaybeNull`. This predates IDE-2O. IDE-2P corrects it; see [IDE-2P decisions and corrections](#ide-2p-decisions-and-corrections).
  - For the same reason, Extract Method on an array-creation expression throws in the type generator, even for `New String() {"x"}`. Statement extraction keeps `String?()`. This predates IDE-2O and is not corrected. A bounded generator correction would need an owner decision. The owner authorized that correction in IDE-2P, which also found that the throwing call was introduced by VB.Next `5fe4bcd873a`; see [IDE-2P decisions and corrections](#ide-2p-decisions-and-corrections).
  - The published Preview 3 compiler has the proof recursion depth defect. A proposed known-issue addition awaits owner review, and the public notice is unchanged. The owner authorized the addition in IDE-2P, and it is published.
    - Through the compiler API on a default 1 MB thread, a 750-method chain overflows the stack, while 500 compiles.
    - With `_MYTYPE=Empty`, `vbc.exe` compiles 2,000 and overflows at 4,000. With `/parallel-`, it overflows at 1,000.
    - With nullable analysis disabled, 4,000 compiles.
    - With the default `My` template, Preview 3 overflows even on a trivial file. That is the constructor defect of issue #1, which IDE-2H corrects.
- **Remaining before owner review** (as of IDE-2O; the owner decisions are recorded in [IDE-2P decisions and corrections](#ide-2p-decisions-and-corrections), and the live editor session has since been completed, see the IDE-2 formal closure section):
  - The live editor session for the IDE-2O deployment (`2e43c8d5389`) is pending.
  - The proposed Preview 3 notice addition needs an owner decision.
  - Owner acceptance of IDE-2O.1 to IDE-2O.3 is pending.

### IDE-2P decisions and corrections

On December 2, 2026, by owner authorizations t452u, t453u and t454u, the owner formally accepted, within their stated scopes, IDE-2O.1 generic annotation ownership, including nested generic identity constructions; IDE-2O.2 stack-safe body-proof scheduling and its demonstrated performance correction; the two documented backward `GoTo` soundness corrections; the guarded-cycle precision improvement; the IDE-2O.3 expression type context specification and implementation; the IDE-2O.4 Preview 3 reproduction evidence; the IDE-2O.5 verification as executed; and the IDE-2O.6 guarded experimental deployment as executed. IDE-2M.3 and the IDE-2M.1b performance obligation are closed within their demonstrated scopes, and so is the demonstrated deep body-proof stack overflow. IDE-2N.3 and residual risk C stay accepted and closed within their existing scopes. Residual risks A and B are unchanged. The Extract Method array-expression exception was not accepted as a permanent limitation. IDE-2 remains open, and Preview 4 is not constructed. The mission and the versioning policy are unchanged.

IDE-2P makes five bounded corrections. None adds a spelling or changes CLR identity.

- **Array type syntax generation** (workspace `7d60a7b7e1f`). The type syntax generator built `String()?` with `SyntaxFactory.NullableType`, which rejects an array element type, so Extract Method on an array expression threw `ArgumentException` (`elementType`) with `vbnext` and nullable `enable`. With `annotations`, `warnings`, `disable` or 17.13 it did not throw. The throwing call was introduced by VB.Next `5fe4bcd873a`; it is not inherited from upstream Roslyn (source history; no upstream binary was run). The generator now produces the parser's shape for `String()?` and keeps `String()`, `String?()`, `String()?` and `String?()?` and nested, jagged, multidimensional, generic and tuple element annotations.
- **Array-creation flow state** (compiler `34a713562cb`). A successfully evaluated array creation, including a converted array literal, is `NotNull`. Elements stay governed by the element annotation and are never inferred non-`Nothing`. Proof scheduling, component evaluation, generic ownership and other flow rules are unchanged. The intentional diagnostic difference: `BC42512` is no longer reported on a dereference of an annotated array variable whose value is a new array or an array literal. An element dereference, `Nothing`, a `String()?` parameter, `If(flag, New String() {}, Nothing)` and `If(flag, New String() {}, maybe)` still warn. `If(maybe, New String() {})` is now `NotNull`.
- **ParameterGenerator annotation preservation** (workspace `7d60a7b7e1f`). Generating a parameter for an annotated array no longer moves the ranks to the name and drops the top-level `?`. With `vbnext` and annotations on, a `String()?` parameter stays `As String()?`. Other cases keep the legacy `words() As String` shape.
- **Extract Method fixture naming** (tests `933de77b17d`). The original expression-selection fixture is restored. Its expected method name is `GetCells`, the established name for `Dim cells = [|...|]`. This is an expected-output correction only. The statement-selection test (`NewMethod`) is kept separately.
- **Initialized nullable array declarations** (compiler `16fa79ff2a0`). Under `vbnext`, `Dim words As String()? = Nothing`, `Public F As String()? = Nothing`, `Static` locals, auto-property initializers and `Optional p As String()? = Nothing` reported `BC30205`. LC-1D (`8779d586`) refused the array `?` before `=` to protect a `?=` Nothing-coalescing assignment, which the parser composes only after an expression term from `?` and `=` without trivia; the scanner has no `?=` token. In a declaration `As` clause `=` always starts the initializer or default value, so the parser now accepts the suffix there only. Lexical rules, `?=`, `?.`, array ranks, recovery elsewhere, and 17.13, `default` and `latest` are unchanged. This implements approved syntax; it is not a specification extension. A query `Let` with an `As` clause is not a VB-030 annotation context and is unchanged.

Extract Method on an array expression now generates valid, compiling signatures that keep the element annotations and the non-`Nothing` result, and a genuinely nullable array keeps its top-level `?`. Observed and unchanged: with `annotations` only, extracting a use of a declared `String()?` parameter generates `words() As String`, because the type information carries no annotation in that context.

On December 2, 2026, the authorized known-issue addition for the proof recursion stack overflow was published in the Preview 3 release notes and in issue #1. The owner accepted its Markdown formatting. The tag, assets and package are unchanged.

The RoslynDev extensions were redeployed once from `933de77b17d0`. The owner-supervised live editor session for that deployment was completed afterwards and is recorded in [IDE-2 formal closure](#ide-2-formal-closure-t455u).

### IDE-2 formal closure (t455u)

On December 2, 2026, by owner authorization t455u, the owner formally accepted the IDE-2P production corrections and the owner-supervised Visual Studio acceptance session, and closed IDE-2 within its approved scope. This is a documentation record. It changes no production code, test, syntax, framework dependency, release asset, tag or policy. The mission and versioning policy are unchanged. The next authorized planning boundary is Preview 4 corrective release preparation, subject to a separate owner authorization. Preview 4 is not constructed, packaged or published, and IDE-3 is not started.

Accepted baseline: `vbnext/main` at `da46069683898bf4ca04ad9106e41af245df7a6f` before this record. The experimental deployment is the IDE-2P deployment from `933de77b17d` into Visual Studio 2026 Insiders `e34b10de`, hive `18.0_e34b10deRoslynDev`. Only documents changed after that deployment.

**Evidence provenance.** The twelve observations below are owner-supervised observations. The owner and ChatGPT conducted the session on December 2, 2026, from about 7:48 to 8:22 PM CST. They were verified through owner-provided screenshots, PowerShell output and direct owner confirmation. The agent that wrote this record did not perform the editor operations, and the screenshots and raw output were not supplied to it, so it retains none of them. Automated verification (IDE-2P, 21 runs, 0 failed), owner-supervised editor observations, file-holder evidence and direct managed-module enumeration are separate kinds of evidence, and this record does not merge them.

- **LIVE-01, launch (PASS).** The experimental Insiders instance opened `IDE2MSmoke.sln`. Both `IDE2MSmoke` and `LegacyIsolation` loaded. The initial Error List showed zero errors, warnings and messages.
- **LIVE-02, deployment fingerprints (PASS within the prescribed evidence scope).** Visual Studio PID 10144, DevHub PID 17744. `Get-LoadedHolders-K7.ps1` identified 57 held files. The first invocation omitted the required `Out` argument and saved nothing; the corrected invocation succeeded. All four complete SHA-256 fingerprints of the Visual Basic compiler and Visual Basic Workspaces assemblies, across the Visual Studio and ServiceHub hosts, matched the IDE-2P checklist, and the files were held from the RoslynDev hive. Restart Manager file-holder evidence is not direct managed-module enumeration, and it is not upgraded here. The script's hardcoded IDE-2K heading was historical labeling, not the deployed baseline.
- **LIVE-03, reopening (PASS).** The owner closed and reopened the solution. Both projects loaded and the Error List stayed clean.
- **LIVE-04, tuple Quick Info (PASS).** `pair As (String?, String)`; `named As (First As String?, Second As String)`; `Function Holder(Of String).Pair() As (String?, String)`.
- **LIVE-05, generic annotation ownership (PASS).** `Function Box(Of T).Self() As Box(Of T?)`; `Function Box(Of T).Plain() As Box(Of T)`; `a As IDE2MSmoke.Box(Of String?)`; `b As IDE2MSmoke.Box(Of String)`. The declaration hovers were repeated in reverse order (Plain, then Self) and both kept their annotations. No contamination was observed. A first hover over the wrong target showed a class-definition tooltip; the correct local-variable hover was verified afterwards.
- **LIVE-06, expression-context annotations (PASS).** `names As List(Of String?)`; `cells As String?()`; `text As String`; `maybe As String`; `known As String`. The last three are consistent with the accepted inferred-local policy. IDE0059 informational suggestions appeared and are not compiler defects.
- **LIVE-07, nullable diagnostics and legacy isolation (PASS).** Four live controls: (A) `Dim n = maybe.Length` after `TryCast` gave BC42512; (B) guarding with `If maybe IsNot Nothing Then` removed it; (C) `New Expressions?()` gave the expected BC33101; (D) `Dim t As String? = Nothing` in `LegacyIsolation` gave BC33101 while the existing `Integer?` declaration stayed valid. Not every nullable configuration mode was independently toggled in this session.
- **LIVE-08, Extract Method on an array expression (PASS).** Selecting `New String?() {Nothing}` in `Arrays.vb`, `CountCells`, produced the call site `Dim cells = GetCells()` and `Private Shared Function GetCells() As String?()` returning `New String?() {Nothing}`. Quick Info confirmed `String?()`. The Error List showed zero errors and warnings, and no exception occurred. The first keyboard shortcut entered a pending chord; the owner then invoked the refactoring. This verifies the IDE-2P array-expression correction in the live editor.
- **LIVE-09, Extract Method on a statement (PASS).** Selecting `Dim cells = New String?() {Nothing}` in `Expressions.vb` produced `Dim cells As String?() = NewMethod()` and `Private Shared Function NewMethod() As String?()`. Zero errors and warnings, no exception. `NewMethod` is acceptable for statement extraction.
- **LIVE-10, initialized nullable array declarations (PASS).** `words As String()?`; `both As String?()?`; `names As String?()`; `created As String()?`; field `F As String()?`; optional parameter `input As String()? = Nothing`. The whole-solution diagnostics then showed zero errors and warnings.
- **LIVE-11, deep-chain responsiveness (PASS).** The owner opened `Chain.vb`, went to line 5001, and Quick Info showed `Function C997.M(k As Integer) As String`. Zero errors and warnings; the single IDE0060 message was acceptable. The owner confirmed smooth scrolling and normal responsiveness. No crash, freeze or feature-disabled notification was reported. ServiceHub process continuity was not independently verified.
- **LIVE-12, shutdown (PASS).** The owner closed Visual Studio normally. `Get-Process -Id 10144,17744 -ErrorAction SilentlyContinue | Select-Object Id, ProcessName, StartTime` returned no output. That shows neither original process remained at that check. It does not show that no other Visual Studio or ServiceHub process exists.

Result: 12 of 12 stages passed within their documented evidence scope, with no newly discovered defect, no reported editor crash, and zero final errors and warnings.

**Limitations preserved.**

1. Annotations-only Extract Method of a declared nullable array parameter yields `words() As String`. It remains outstanding, is accepted for deferral during Preview 4, and must be reassessed before stable VB.Next 1.0.
2. Direct managed-module enumeration was not performed. The prescribed file-holder and fingerprint checks passed.
3. ServiceHub process continuity throughout the session was not independently verified.
4. Live acceptance of the debugger, designers, Watch and Immediate, Edit and Continue and Hot Reload remains with the later IDE phases.
5. Public Visual Studio distribution identity, installation, update and rollback readiness are outside IDE-2 closure.

Every earlier accepted limitation and residual risk stays in force, including the query `Let` annotation context, the annotations-off BC30311 pairing, the limitations recorded in the earlier sections of this document, and the published Preview 3 known issues. The feature-service matrix keeps its 90 PASS classifications with their original meaning; that count is not a universal production-readiness verdict, and IDE-2 closure does not authorize Preview 4, packaging, publication or IDE-3.

### Deferred items and completion

`NullablePublicOnly` remains deferred and is not assigned to a slice. LC-1A recommended that deferral because it is a library-publishing switch and is not required to make public signatures correct. NRT-OD-3 accepts that it is not a new VB compiler option. The LC-1G closure does not decide whether that deferral blocks a future VB-030 closure.

The single-line lambda `As` clause remains a deferred specification item. Multiline lambda returns already use the declaration path. LC-1G.4c recorded the single-line gap as a future consistency review and did not authorize implementation. The LC-1G closure does not decide whether that item blocks VB-030 closure.

A C# `notnull` constraint cannot be expressed with existing Visual Basic constraint syntax. No such syntax is approved. LC-1D recorded that as unresolved documentation, not as a blocker to continuing the nullable work.

At LC-4 technical readiness, VB-030 was not complete. Slices 10a through 10e are historically Done. Slice 10f and LC-1F are owner-accepted. LC-1B through LC-1E are published implementation. LC-1G, including its 48 inventory obligations, is formally accepted and closed. LC-4 documentation is the reconciliation in this section and in the status documents. At that point, formal owner acceptance of LC-4 was still pending, and the two deferred items above still needed an owner decision before VB-030 could be closed.

### Formal closure

On November 27, 2026, the owner formally accepted LC-4 and closed VB-030 within its approved scope. The accepted documentation commit is `e6c68048aba647eb0740fd8367a8c298a2b2aeb3`. The accepted production sources remain `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. This section does not change nullable syntax, semantics, diagnostics, metadata, or public APIs. Accepted limitations and residual risks A, B, and C remain.

- VB030-OD-CLOSURE-1. LC-4 is formally owner-accepted. LC4-1 through LC4-8 are accepted as satisfied. LC4-7 accepts the documentation of an unapproved design candidate. LC4-3 does not require a mission edit. No corrective implementation is required.
- VB030-OD-CLOSURE-2. `NullablePublicOnly` remains deferred and unassigned. It does not block VB-030 closure or VB.Next 1.0 nullable-reference completion. NRT-OD-3 remains in force: it is not a VB compiler option, and imported `NullablePublicOnlyAttribute` metadata is honored. No new compiler option is authorized.
- VB030-OD-CLOSURE-3. The single-line lambda `As` clause remains deferred and unassigned. It does not block VB-030 closure. Existing single-line lambda syntax is unchanged. No new spelling is introduced. A future consistency review needs a separate authorization.
- VB030-OD-CLOSURE-4. A generic constraint that accepts both nonnullable reference types and value types remains an unapproved design candidate. No syntax is approved. It is outside the approved VB-030 implementation scope and does not block closure.
- VB030-OD-CLOSURE-5. The mission document stays unchanged. Its metadata-facts paragraph is not required to name imported nullable annotations. The accepted metadata behavior is this note.
- VB030-OD-CLOSURE-6. VB-030 is formally complete and closed within its approved VB.Next 1.0 feature scope, including the accepted semantic limitations, verification limitations, and residual verification risks. Nullable reference types are an accepted VB.Next 1.0 language feature. This closure does not complete VB.Next 1.0, does not claim C# nullable equivalence, and does not authorize a subsequent slice.

The closure record is `LanguageCompletion/VB-030-FORMAL-OWNER-ACCEPTANCE-AND-CLOSURE-REPORT.md`.

## IDE-3C G-1 integrated development

This section records IDE-3C G-1 work integrated on `vbnext/main`. It is not in published Preview 4, adds no syntax, and changes no accepted language rule. G1-S6 live verification is formally accepted with qualifications. On December 22, 2026 (t578u), Donny formally accepted G-1 overall as closed with qualifications; IDE-3C remains open. The final G-1 acceptance records are in [Final G-1 acceptance records](#final-g-1-acceptance-records) at the end of this section.

### Generated code (IDE-3C G-1)

Status. This subsection records the IDE-3C generated-code decision (G-1) as integrated on `vbnext/main`. G1-S6 live verification (8 of 8 Windows Forms and WPF sessions on Stable host 18.13.12503.80, deployment 72B74CF8, host pin OwnerSmokeAccepted DEDC5037) is formally accepted with qualifications (recommendation C17C1005, formal acceptance 2F613638). G-1 is not in published Preview 4, Preview 5 is not authorized, and IDE-3C remains open. On December 22, 2026 (t578u), Donny formally accepted G-1 overall as closed with qualifications. Open obligations and preserved qualifications remain in force: Finding 1 (traditional VB project-system LangVersion validation) remains open and requires disposition before Preview 5; Finding 2 (traditional VB evaluated-option overlay) is closed with qualifications; F57-P1 remains unsatisfied; OBL-G1-WS and OBL-G1-SM were owner-accepted and closed by Donny in t575u within the approved implementation scope; PKG-1 remains unverified and was accepted by Donny in t578u as an unverified G-1 qualification, carried forward to IDE-3C for final disposition; loaded-provenance limitations were accepted by Donny in t578u as permanent historical qualifications, consistent with t565u and the WF-8 qualified closure, and remain preserved together with recorded forced-shutdown exceptions, unresolved discrepancies, and the pending Visual Studio update 18.13.2 risk; and historical VB-030 closure is unchanged. In Preview 4, and in any build without G-1, every file starts with the project switch, including generated files. The interim guidance in "Before G-1" at the end of this subsection applies to those builds.

Starting context. On `vbnext` with G-1, an ordinary source file starts with the project's nullable context, and a source file that is recognized as generated starts with the nullable context disabled. A `#Nullable` directive in a generated file applies as in any other file and sets the context for the rest of the file. `#Nullable Restore` returns to the project switch, not to the disabled starting context. A project that leaves the switch at `disable` sees no difference, because every file already starts disabled. Visual Basic 17.13, `default`, and `latest` are unchanged. They gain no nullable behavior and no `vbnext` syntax, and 17.13 still reports `#Nullable` as an unrecognized directive.

Recognition. The compiler uses the shared Roslyn generated-code mechanism. VB.Next defines no file-name list of its own, and the rules below describe the shared mechanism as it is implemented today. They are applied in this order:

1. An explicit `generated_code` analyzer-configuration setting for the file takes precedence when the host supplies one. `generated_code = true` makes the file generated, and `generated_code = false` makes it ordinary, whatever its name or header.
2. Otherwise, the file is generated when its file name starts with `TemporaryGeneratedFile_`, or when the file name has an extension and the name without that extension ends with `.designer`, `.generated`, `.g`, or `.g.i`. Both comparisons ignore case. `Form1.Designer.vb`, `Form1.designer.vb`, `MainWindow.g.vb`, `MainWindow.g.i.vb`, `Model.generated.vb`, and `TemporaryGeneratedFile_Model.vb` are generated. `Designer.vb`, `FormDesigner.vb`, `Model.gen.vb`, and `Model.vb` are not.
3. Otherwise, the file is generated when a comment before the first token of the file, that is, before any `Option`, `Imports`, or declaration, contains `<auto-generated` or `<autogenerated`. That text comparison is case-sensitive. The forms covered by tests are `' <auto-generated>` and `' <autogenerated />`.

Attributes such as `<DesignerGenerated>` do not take part in classification, and no framework receives a special rule.

The compiler-owned `My` template and the embedded Visual Basic runtime are excluded by identity. They keep their established behavior and follow the project switch, as described in [Generated My namespace](#generated-my-namespace). Files that a project contains under `My Project`, such as `Settings.Designer.vb` or `Resources.Designer.vb`, are not compiler-owned. They are classified by the rules above like any other file, so their `.Designer.vb` names make them generated unless an explicit `generated_code = false` setting makes them ordinary.

Effect. Before any directive, a recognized generated file behaves as if the project switch were `disable`:

- Reference types declared there are oblivious. The symbol API reports `NullableAnnotation.None` for them, and a consumer that references the compiled assembly also sees them as oblivious.
- No nullable warnings are reported for code in that part of the file.
- A `?` on a reference type is BC33101, as in any file whose context has annotations off. A generator or tool that writes reference annotations must first write `#Nullable Enable` or `#Nullable Annotations`.

A partial part of the same type in an ordinary file keeps the project context, and members declared there keep their annotations and warnings. For example, with `/nullable:enable`:

```vb
' <auto-generated>
Partial Class Model
    Public Name As String          ' oblivious: no annotation, no nullable warning
End Class
```

Classification is not a general suppression mechanism. It sets only the starting nullable context of the file. It does not suppress other errors or warnings, it does not change diagnostics in ordinary files, and nullable warnings return wherever a directive enables them. Giving a hand-written file a generated name or header removes nullable annotations and checking from that file. It is not a substitute for correct annotations.

Hosts and providers. Classification can differ between hosts:

- On the command line, analyzer-configuration settings do not reach source-generator output, so `generated_code` does not apply to it. Generator output is classified by the name it is added under, which is the generator's output folder followed by its hint name, and by its header. In Visual Studio, the workspace looks up analyzer configuration by the generated file's path, so a `generated_code` section that matches that path can apply in the IDE but not in a command-line build. C# behaves the same way, and G-1 does not change it.
- Generator output whose hint name has no recognized suffix, and whose text has no recognized header, is ordinary even though a generator produced it. Not all source-generator output is classified as generated under every host.
- IDE code generation (workspace member/parameter generation, Extract Method, and Introduce Variable) consults the effective nullable context at the destination file and insertion position via `SemanticModel.GetNullableContext`. In a recognized generated file without an enabling directive, or inside a `#Nullable Disable` region, nullable reference `?` syntax is omitted (while value-type `T?` syntax is preserved), avoiding BC33101 without inserting `#Nullable` directives automatically. Explicit `#Nullable Enable`, `#Nullable Annotations`, and `#Nullable Restore` (when project annotations are enabled) restore nullable reference annotation generation. (OBL-G1-WS implementation-verified; owner-accepted and closed by Donny in t575u within the approved implementation scope.)
- `SemanticModel.GetNullableContext(position)` reports the effective `NullableContext` (including `WarningsEnabled`, `AnnotationsEnabled`, and `ContextInherited`) on `vbnext` using the authoritative `NullableContextFacts` resolution (respecting project defaults, generated-file classification, explicit `#Nullable` directives, and `#Nullable Restore`). Legacy language versions below `vbnext` (17.13, `default`, `latest`) continue to return `Disabled Or ContextInherited`. (OBL-G1-SM implementation-verified; owner-accepted and closed by Donny in t575u within the approved implementation scope.)
- Symbol display shows `?` only for an annotation that a symbol carries. It never derives an annotation from the project setting alone. When the project switch enables annotations, display follows the symbol's own annotation, so an oblivious generated member is shown without `?`. Otherwise, display uses the context at the display position, which in a generated file includes the disabled start and any directive. The display text in a generated file was observed in tests, not asserted.

Partial methods (D4/R-6 Option A; O-4/O-5). When a partial method's definition and implementation parts appear in different nullable contexts (for example, a definition in a recognized generated file and an implementation in an ordinary `#Nullable Enable` file, or two enabled files with different parameter annotations), VB.Next preserves existing partial-method nullable semantics under the owner-approved Option A contract:

1. The partial-method definition governs the exposed callable nullable contract.
2. Invocation diagnostics (such as `BC42513` for a possible null argument) follow that callable contract from the definition.
3. Effective emitted nullable metadata follows the definition part.
4. The implementation part retains its own declaration annotation context; its parameters keep the annotations declared in the implementation's file and nullable context, and body diagnostics (such as `BC42512`) follow those annotations.
5. Executable member-not-null proof discovery analyzes the actual implementation part.
6. An erased partial-method call (a partial definition with no implementation part) is removed by the compiler, emits no method metadata, and establishes no runtime nullable proof.
7. Syntax-tree ordering does not change any of these results.

Neither a cross-part annotation-mismatch diagnostic (Option B) nor automatic propagation of definition annotations onto implementation parameters (Option C) is part of this contract. Using `?` on a reference-type parameter in a `#Nullable Disable` or unannotated generated part remains `BC33101` (which prevents the two parts from pairing and causes consequential overload or member errors).

Two annotation-boundary limitations follow directly from this contract (O-5):

- **Oblivious-boundary limitation (`DefDisabled_ImplEnabled`):** If a partial-method definition is declared in a disabled or recognized generated file (so `s As String` is oblivious, `NullableAnnotation.None`) and its implementation is declared in a `#Nullable Enable` ordinary file (so `s As String` is `NotAnnotated`), callers may pass `Nothing` or a nullable `String?` without a `BC42513` warning because the definition is oblivious, while the implementation body treats `s` as non-null and dereferences it without a `BC42512` warning.
- **Enabled-context annotation-mismatch hole (`DefEnabledQ_ImplEnabledPlain`):** Even when both parts are in `#Nullable Enable` contexts, if the definition declares `s As String?` (`Annotated`) and the implementation declares `s As String` (`NotAnnotated`), callers may pass `Nothing` without warning while the implementation dereferences `s` without a `BC42512` warning, because Option A retains the implementation's own annotation and does not emit a mismatch diagnostic. Authors who want null-dereference checking inside the implementation body must write `String?` on the implementation parameter as well (or enable annotations and match signatures across both parts).

Limitations of G-1, unchanged by this documentation:

- An explicit `#Nullable` directive may be needed where a generated file must carry annotations or warnings.
- Visual Basic 17.13 does not gain `vbnext` syntax.
- Classification can differ between hosts and providers.
- Warnings for user fields in a source constructor stay meaningful. See [Designer-generated constructors](#designer-generated-constructors).
- Partial methods spanning generated/disabled and enabled contexts follow D4/R-6 Option A and retain the oblivious-boundary and enabled-context annotation-mismatch limitations documented above (O-4/O-5).
- G-1 is verified by compiler regression tests, command-line fixture builds, and G1-S6 live Visual Studio verification (8 of 8 Windows Forms and WPF sessions formally accepted with qualifications under C17C1005 / 2F613638). Qualified G1-S6 acceptance is not itself final G-1 acceptance. On December 22, 2026 (t578u), Donny formally accepted G-1 overall as closed with qualifications; IDE-3C remains open.

Before G-1. In Preview 4, and in any build without G-1, a `vbnext` project with `/nullable:enable` can report nullable warnings in generated files. Examples are BC42517 for the Windows Forms designer `components` field and BC42511 in the WPF `GeneratedInternalTypeHelper.g.vb` of the temporary markup-compile assembly. None of the following workarounds is safe in every case:

- An explicit `#Nullable Disable` at the top of a `*.Designer.vb` file stops these warnings for that file. The designer may regenerate the file and drop the directive, and whether the Windows Forms designer keeps it is unverified. Visual Basic 17.13 rejects `#Nullable`.
- Manual changes to WPF `obj\*.g.vb` files are not durable, because markup compilation regenerates them on every build.

### Final G-1 acceptance records

On December 22, 2026 (t578u), Donny formally accepted G-1 overall as closed with qualifications. These are the final G-1 acceptance records.

- G-1 implemented. The G-1 generated-code nullable-context implementation and its compiler regression tests were integrated on `vbnext/main` on December 22, 2026 in `c3a53304e97e68c92e235ae34f10bf95823508ad`, together with the Finding 2 traditional VB evaluated-option overlay (`470dedf458e363fce45d4f9056ea8ed26e0e2f46`) and the documentation reconciliation (`0856c78f83eadbc026e4f308a56b448bf2159044`). The OBL-G1-SM correction (`6809e64650e1894bd4a5f57c8cfb0fac9028d135`), the OBL-G1-WS correction (`df893b8c964ba279954953727526eec4ba63f846`), and the t575u closure documentation (`e9d0e161576d4cf416b4a0315700fc69b40cd74d`) followed on the same day. At `0856c78f83e`, the three G-1 compiler regression suites passed 76 of 76 on net10.0 and 76 of 76 on net472 (`NullableGeneratedCodeContextTests` 52, `NullableGeneratedCodeResolverTests` 22, `NullableGeneratedCodeSourceGeneratorBoundaryTests` 2), and the `ProjectSystemShim` tests passed 127 of 127 on net472, including 18 of 18 traditional evaluated-option tests. G1-S6 live Visual Studio verification (8 of 8 Windows Forms and WPF sessions) is formally accepted with qualifications (C17C1005, 2F613638).
- Phase B accepted. On December 10, 2026 (t500u), the owner formally accepted the completed IDE-3C Phase B assessment within its authorized scope.
- Decisions (t500u, December 10, 2026). The owner approved the generated-code nullable context policy G-1 as a `vbnext`-only compiler compatibility policy. The owner approved K-1+K-3 for the DesignerGenerated constructor asymmetry as preservation of an established compiler contract; K-2a and K-2b were not authorized. The accepted K-1+K-3 guidance is documentation, recorded in [Designer-generated constructors](#designer-generated-constructors); it changes no constructor-analysis rule.

Qualifications of the G-1 overall closure (t578u):

- PKG-1 (FormsPreviewerPackage) is accepted as an unverified G-1 qualification and carried forward to IDE-3C for final disposition. PKG-1 remains unverified.
- The loaded-provenance limitations are accepted as permanent historical qualifications, consistent with t565u and the WF-8 qualified closure.
- Documentation reconciliation did not need to precede final acceptance and was completed as part of the final G-1 closure operation. O-4/O-5, the partial-method oblivious-boundary documentation, remain separate outstanding obligations and are not written here.

This closure preserves every earlier qualification, exception, discrepancy, and outstanding obligation. IDE-3C remains open. Finding 1 remains open and requires disposition before Preview 5. Finding 2 is closed with qualifications. F57-P1 remains unsatisfied. API-1 remains outstanding. MI-1-IDE remains to be resolved before IDE-3C closure and Preview 5. Preview 4 remains the current preview release, and Preview 5 remains blocked.

### MI-1-IDE acceptance records

On December 22, 2026 (t580u), Donny accepted the t579u MI-1-IDE verification report and formally accepted MI-1-IDE as closed with qualifications within its established scope. This record supersedes the t578u status sentence above regarding MI-1-IDE; the t578u G-1 closure record itself is unchanged.

- Accepted verification evidence (t579u, at `c0b6ca57d9b381274261c31b1e1585804ba55c53`): 17 fresh test executions totaling 4,895 passed, 0 failed, and 54 not run (Item 1 Features Edit and Continue: 1,565 passed and 26 not run on `net10.0-windows` and on `net472`; Item 2 Quick Info: 243 of 243 on `net472`; Item 3 implement-interface nullable signature test: 1 of 1 on `net10.0-windows` and on `net472`; Item 4 `SemanticModelAPITests`: 81 of 81 on `net10.0` and on `net472`; Item 5 nine compiler regression groups on `net472`: 1,346 passed and 2 not run; Item 7 supplemental PE malformed-metadata tests on `net472`: 12 of 12), fresh build provenance for all 30 recorded assemblies, the previously accepted standalone MI-1 compiler verification and metadata scan (`84ec028092c1`), and the malformed-metadata code-path assessment.
- Retained qualification (`c10`): `c10` (malformed base-token decode throwing `BadImageFormatException` inside `IsValueTypeWithoutDeclaredBaseResolution` for a nullable-annotated self-referential base) is retained as an explicitly documented runtime-unverified branch coverage qualification. The code-path assessment is accepted without representing it as direct runtime verification, and no additional `c10` test or production correction is authorized.
- Preserved historical evidence and qualifications: all earlier historical evidence and qualifications are preserved, including `F17-E1/O-2` (`NullableFrameworkReflectionTests`).

G-1 overall remains closed with qualifications (t578u); PKG-1 (`FormsPreviewerPackage`) remains unverified and carried forward to IDE-3C for final disposition; loaded-provenance limitations remain permanent historical qualifications; O-4/O-5 remain separate outstanding obligations. IDE-3C remains open. Finding 1 remains open and requires disposition before Preview 5. Finding 2 is closed with qualifications. F57-P1 remains unsatisfied. API-1 remains outstanding. Preview 4 remains the current preview release, and Preview 5 remains blocked.

### IDE-3C final acceptance records

On December 22, 2026 (t581u), Donny accepted the t580u MI-1-IDE closure, publication, and IDE-3C closure-readiness assessment and formally accepted IDE-3C overall as closed with qualifications within its approved engineering and verification scope. This record supersedes the earlier status sentences above that say IDE-3C remains open; those records are unchanged.

- Accepted basis. The t580u IDE-3C closure-readiness assessment, accepted in t581u, found the technical IDE-3C work complete and accepted with qualifications: the H1–H3 Stable host work, Phase B, the G1-S6 live designer verification, G-1 overall, and MI-1-IDE. What remained was owner disposition, not further verification.
- G-1 overall remains closed with qualifications (t578u), and MI-1-IDE remains closed with qualifications (t580u).

Final IDE-3C dispositions (t581u):

- PKG-1 (`FormsPreviewerPackage`) is accepted as an unverified IDE-3C qualification. `FormsPreviewerPackage` is not classified as verified.
- F56-B1 is accepted as a historical static-scan qualification. The limitation involving the December 10 merged `devenv.exe.config` is preserved. Verification of the current merged configuration is not claimed.
- F52-R1 is accepted as an offline extension-registration verification qualification. The distinction between inferred registration and independently verified registration is preserved.
- F30-K1 is carried forward as a mandatory IDE-4 deliverable. An executable and verified rollback procedure is required before public Visual Studio distribution. Rollback is not represented as currently executable or verified. Separate authorization is required before any intervening deployment that depends on rollback readiness.
- O-4/O-5, the partial-method oblivious-boundary documentation, are carried forward as separate outstanding documentation obligations outside IDE-3C closure. They are not written here.

This closure preserves every earlier qualification, exception, unresolved discrepancy, and outstanding obligation, including the MI-1-IDE `c10` runtime-unverified branch coverage qualification, `F17-E1/O-2`, the loaded-provenance limitations, the qualified G1-S6 acceptance, and the forced-shutdown exceptions. G-1 overall and MI-1-IDE remain closed with qualifications. Finding 1 and API-1 remain open and are Preview 5 blockers. Finding 2 is closed with qualifications. F57-P1 remains unsatisfied. The six IDE-3B carry-forward obligations and the H1–H3 deferred items are preserved. Preview 4 remains the current preview release, and Preview 5 remains blocked.

### IDE-3D acceptance and publication records

On December 22, 2026 (t584u), Donny accepted the t583u IDE-3D correction and verification report and formally accepted both demonstrated defect corrections within their verified scope. IDE-3D remains open: automated evaluator verification is accepted, and live IDE verification is not complete.

- Defect 1: the bounded Option B Portable PDB compilation-level nullable context recovery. The Visual Basic compiler records `CompilationOptionNames.Nullable` (`nullable`) in the Portable PDB compilation options when the language version is `vbnext` and the nullable context is not `Disable`. The Visual Basic expression evaluator reads that entry, falls back from an Edit and Continue delta PDB to baseline version 1, maps missing, malformed, or undefined values to `Disable`, and applies the recovered context only for `vbnext`. No new PDB schema, custom debugger protocol, framework API dependency, or nullable-flow implementation is introduced. Published in `78c5464626b`.
- Defect 2: the exception-safe `SymbolDisplay` pooled resource cleanup. `ToDisplayString` frees its pooled `ArrayBuilder(Of SymbolDisplayPart)` and `PopulateDisplayParts` frees its pooled `SymbolDisplayVisitor` in `Try ... Finally` blocks. Original exceptions, successful display results, public API signatures, and Visual Basic 17.13 behavior are unchanged. Published in `55f075bb791`.
- Regression tests: `src/ExpressionEvaluator/VisualBasic/Test/ExpressionCompiler/VbNextIde3dExpressionTests.vb`, the original t582u IDE-3D evaluator tests for EE-7 through EE-11, preserved byte-identical, and `src/ExpressionEvaluator/VisualBasic/Test/ExpressionCompiler/VbNextIde3dNullableContextTests.vb`, the Defect 1 regression tests. Both are committed with the Defect 1 correction. Neither file contains a test specific to Defect 2; the covering tests are the existing `TypeContextFrame_DisplaysWithoutReadingLocations` cases in `NullableDisplayContextTests.vb`, which are unchanged. No test was duplicated or rewritten to separate the commits.
- Accepted automated verification (t583u, Debug, `net472`, accepted in t584u): focused RED-to-GREEN 4/4; focused new regression 21/21; Visual Basic ExpressionCompiler 484/484; Visual Basic ResultProvider 122/122.
- Retained RED evidence (t582u): Visual Basic ExpressionCompiler Debug `net472` 463 total, 459 passed, 4 failed; Visual Basic ResultProvider 122/122.
- Build provenance (t583u, Debug, not rebuilt for publication): `Microsoft.CodeAnalysis.VisualBasic.dll` `8B32418CB604D44622F5CBF23BDFBE5B18D25B0A806FC4643B984141ABA8DF3E`; `Microsoft.CodeAnalysis.ExpressionEvaluator.ExpressionCompiler.dll` `F844D9A1F10F0D7E8D9BECD1D38EFE8FD75E6CCE77699739A31061D292881B2E`; `Microsoft.CodeAnalysis.VisualBasic.ExpressionEvaluator.ExpressionCompiler.dll` `260E639CE00765372EF13A728BDEC9F42070BBF6B601767BC7C423427A542EA0`; ExpressionCompiler unit tests `64229652755475E57739232E67C43E39F8E74BCF684AB6435AA6D1FF46DA77F8`.

Limitation dispositions (t584u):

- Compilation-level nullable context recovery is accepted as the implemented scope. Per-file `#Nullable` directives and generated-code defaults are outstanding debugger context limitations. Complete effective source-context recovery is not claimed.
- The conservative `Disable` fallback for existing Portable PDBs without the `nullable` entry, including Preview 4 builds, is accepted. Recompilation with the updated compiler is required to recover the compilation-level nullable setting.
- The DebuggerDisplay `CreateTypeContext` discovery is recorded as a separate source-inspection finding with runtime behavior unverified. DebuggerDisplay expressions are compiled in a type context that has no symbol reader and therefore recovers neither the recorded language version nor the nullable option. It is not classified as a demonstrated runtime defect, and no correction is implemented.
- EE-5 remains a separate IDE-3D decision. EE-6 remains assigned to IDE-3E.

Matrix status: at the evaluator layer, EE-3 is green, and EE-7 through EE-11 are verified within the compilation-level scope above. The live status of EE-2 and EE-7 through EE-11 on Stable Visual Studio 18.13 (`VbNextStable`), the primary live acceptance host, remains pending and owner-operated, for `net10.0-windows` and `net48`. No live IDE verification is claimed.

IDE-3C remains closed with qualifications (t581u). G-1 overall and MI-1-IDE remain closed with qualifications. All accepted IDE-3C qualifications are preserved, including PKG-1, F56-B1, and F52-R1, and F30-K1 remains a mandatory IDE-4 deliverable; rollback is not represented as currently executable or verified. O-4/O-5 remain separate outstanding documentation obligations. Finding 1 and API-1 remain open and are Preview 5 blockers. F57-P1 remains unsatisfied. Preview 4 remains the current preview release, and Preview 5 remains blocked.

#### IDE-3D automated remediation acceptance and publication (t594u, December 23, 2026)

On December 23, 2026 (t594u, resumed under t595u), Donny accepted t592u and t593u as the completed automated remediation evidence for the IDE-3D live findings LF-1 through LF-4, subject to the recorded qualifications.

- Publication: `382919fd07c9d4462a9515896868ae9b2ffd10dc`, "fix(vbnext): correct IDE-3D evaluator runtime retry, anonymous With and side-effect classification", one atomic commit containing the five production files (`src/ExpressionEvaluator/Core/Source/ExpressionCompiler/EvaluationContextBase.cs`, `src/ExpressionEvaluator/Core/Source/ExpressionCompiler/DkmUtilities.cs`, `src/ExpressionEvaluator/VisualBasic/Source/ExpressionCompiler/EvaluationContext.vb`, `src/Compilers/VisualBasic/Portable/Binding/Binder_ObjectInitializer.vb`, `src/ExpressionEvaluator/VisualBasic/Source/ExpressionCompiler/Rewriters/MayHaveSideEffectsVisitor.vb`) and both regression test files (`src/ExpressionEvaluator/VisualBasic/Test/ExpressionCompiler/VbNextIde3dRemediationTests.vb`, `src/ExpressionEvaluator/VisualBasic/Test/ResultProvider/VbNextIde3dResultProviderTests.vb`). The committed contents match the accepted worktree byte for byte, including the mixed line endings of the two new test files. This documentation commit records the acceptance.
- LF-1: automated correction and executed-value regression coverage accepted. Live Concord metadata retrieval remains unverified. The synthetic `Microsoft.VisualBasic.Core` test assembly qualification is preserved.
- LF-2: emitted IL and CLR execution evidence accepted. The live discrepancy remains open. No workaround or host-limitation classification is authorized.
- LF-3: automated correction accepted.
- LF-4: automated correction accepted. Live Watch expansion and its causal relationship to side-effect classification remain unverified.
- Select Case BC30095: observation retained.
- Existing property-getter side-effect classification limitation: retained as pre-existing behavior. No scope expansion authorized.
- Accepted automated verification, reused without rerunning unchanged suites: targeted remediation 10/10 and full Visual Basic ExpressionCompiler 494/494 (t593u); Visual Basic ResultProvider 124/124, affected compiler emit 55/55 on net472 and on net10.0, and C# expression evaluator MissingAssemblyTests 27/27 (t592u).
- Evidence: `D:\Development\VBNext\Evidence\IDEIntegration\IDE-3D\ide3d-session2-consolidation-t591u` (t591u consolidated findings and source assessment), `...\ide3d-remediation-t592u` (t592u remediation report and logs), `...\ide3d-remediation-completion-t593u` (t593u completion report and logs), and `...\ide3d-remediation-publication-t594u` (t594u correction record and publication report). The t594u correction record corrects the t593u description of the intermediate pass1 failures: the Microsoft.VisualBasic.Core LF-1 test failed at the assertion on line 140, which expected BC35000 but got BC33101, and the .NET Framework LF-1 test failed on the `CType(boxed, String?)` retry with BC33101. The t593u and t592u reports are preserved unmodified. The intermediate pass1 test source was not preserved, so the pass1 reconciliation rests on the earlier run record.
- Remaining obligations: live re-verification of LF-1, LF-2, LF-3, and LF-4 together, after a separately authorized Release build, host shutdown and update resolution, and controlled deployment; the LF-2 live discrepancy remains open; the Visual Studio shutdown and pending update decision remains pending.

IDE-3D remains open. Both original live sessions remain not accepted. IDE-3C, G-1 overall, and MI-1-IDE remain closed with qualifications, and their accepted qualifications are preserved. Finding 1 and API-1 remain Preview 5 blockers. Preview 4 remains the current preview release, and Preview 5 remains blocked. t561u remains paused.

### December 23, 2026 — Formal LF-2 acceptance and publication (t621u)

- **Status:** **LF-2 OWNER ACCEPTED (t621u). IDE-3D formal closure pending. Preview 4 current. Preview 5 blocked.** Do not begin IDE-3E until IDE-3D receives formal owner closure.
- **Owner acceptance:** On December 23, 2026 (t621u), Donny accepted t620u and formally accepted LF-2 within its demonstrated automated and cross-framework live verification scope against deployed Release candidate `10AC2CDE898F00C2FF4643E1734B3AE1AB0A88F192308D7BEE8E5ABA20FCADA3` (1,221 files, 260,572,685 B; `Microsoft.CodeAnalysis.VisualBasic.ExpressionEvaluator.ExpressionCompiler.dll` 166,400 B, `E1FD1845078AA414C79223DE73CCF067E2BA6A15F12C323C882A29D78BC1777E`). All four IDE-3D live remediation findings (LF-1, LF-2, LF-3, LF-4) are now complete within their demonstrated scope.
- **Atomic implementation-and-test commit:** `53e8568c1dfcbd8669a390b1382f7ce37737f3eb` (8 LF-2 files: modified `CompilationContext.vb`, `EvaluationContext.vb`, `Symbols/EEMethodSymbol.vb`, `Symbols/EENamedTypeSymbol.vb`, `Test/.../VbNextIde3dRemediationTests.vb`; added `Rewriters/StructureWithRewriter.vb`, `Symbols/StructureWithSetPropertyHelperSymbol.vb`, `Test/.../VbNextLf2StructureWithExperimentTests.vb`). Local `.git/info/attributes` `-text` byte-identity safeguards were extended to all 8 paths and every committed blob was verified byte-identical to the publication source.
- **Tested-source vs publication-source reconciliation:** Candidate `10AC2CDE` was built in t615u from pre-correction source (`d058b772` + 8 uncommitted LF-2 files). In t621u, all 6 production files and `VbNextLf2StructureWithExperimentTests.vb` remain byte-identical to the t615u tested source; the only source difference in publication commit `53e8568c1df` is the authorized CRLF-to-LF line-ending correction on lines 411–435 of `VbNextIde3dRemediationTests.vb` (25 CR bytes removed; line 851 trailing CRLF and UTF-8 BOM preserved; 44,318 B `CC482C6F...B146` -> 44,293 B `5EF983F4...938F`). No post-correction Release build was performed.
- **Automated verification:** Post-correction focused LF-2 + IDE-3D tests passed 21/21 on `net472` using repo-local SDK `11.0.100-rc.1.26425.128` (zero source rewrites); reused t615u full suites: 505/505 Visual Basic ExpressionCompiler, 124/124 Visual Basic ResultProvider (t614u isolated experiment: 54/54).
- **Cross-framework live verification (candidate `10AC2CDE`):**
  - `net48` (t618u, VS PID 17860, debuggee PID 18456): conditional breakpoint `i=2, current="gamma", total=14`, LF-2 Immediate 9/9 PASS, LF-2 Watch 2/2 expanded with correct values (`X=99, Y=2` and `X=99, Y=100`; original `pt` unchanged `X=1, Y=2`), LF-1 6/6 PASS, LF-3 4/4 PASS, LF-4 3/3 Watch expansions PASS, console summary `total=19`, exit code 0.
  - `net10` (t620u, VS PID 27644, debuggee PID 19652): identical passes across LF-1/LF-2/LF-3/LF-4, final line 59 `total=19` explicitly verified, console summary `total=19`, exit code 0; ActivityLog copy preserved byte-identical (496,972 B, 643 entries, 0 `InvalidMEFCache`).
- **Qualifications and documented limitations retained:**
  - `net48` (t618u): final total 19 verified through console output; separate line 59 inspection not supplied; exact number of breakpoint hits not independently established.
  - Ordinary structure initializers (`New PointRecord With {.X = 99, .Y = 2}`): deliberately excluded / outside LF-2 scope.
  - Non-boxable structure boundaries: `ByRefLike`/restricted structures (`IsRefLikeType` / `IsRestrictedType()`) and property setters with `ByRef` or `ByRefLike`/restricted parameters/RHS types cannot be boxed and are left on the unrewritten `call set_Prop` path.
  - Recurring Visual C++ MEF component DLL errors (3 missing VC MEF DLLs: `VC.RecommendationProvider`, `CppSvc.Internal`, `VCProjectEngine`) and recurring `Copilot.Interactions (0.3)` duplicate-registration error in ActivityLog.
  - Pending Visual Studio update: `18.13.2` (`18.13.12514.329`) downloaded (`updateDownloadComplete=1`) while installed version remains `18.13.12503.80`.
- **Historical failure records preserved unchanged:** t589u `net10` and t591u `net48` original sessions (COMPLETED WITH FAILURES — NOT ACCEPTED), t607u `net10` and t609u `net48` reverifications on `03295724` (NOT ACCEPTED due to LF-2), t612u boxed-copy reflection probe (FAILED), and t613u `Array.ConvertAll` single-evaluation probe (INCONCLUSIVE).
- **Evidence roots:** `D:\Development\VBNext\Evidence\IDEIntegration\IDE-3D\ide3d-lf2-experiment-t614u`, `...\ide3d-lf2-candidate-t615u`, `...\ide3d-lf2-deployment-t616u`, and `...\ide3d-lf2-publication-t621u` (preservation manifest + pre-correction backup + post-correction test log + publication report).
- **Remaining IDE-3D requirements & Preview 5 blockers:** Formal IDE-3D owner closure decision pending (host pin remains `DiagnosticLaunched`, `OwnerSmokeAccepted` not written); DebuggerDisplay runtime behavior unverified; EE-5 Windows-PDB limitation retained; EE-6 assigned to IDE-3E; IDE-3C carried qualifications (PKG-1, F56-B1, F52-R1, F30-K1, O-4/O-5) preserved; Finding 1 and API-1 remain Preview 5 blockers; t561u remains paused.

### December 23, 2026 — Formal IDE-3D closure (t622u)

- **Status:** **IDE-3D: CLOSED WITH QUALIFICATIONS. IDE-3E: NEXT — NOT STARTED. Preview 4: Current. Preview 5: Blocked. t561u: Remains paused.**
- **Owner decision:** On December 23, 2026 (t622u), Donny accepted t621u as the completed LF-2 publication record, noted that remote publication had been independently verified through read-only GitHub access, and formally accepted IDE-3D within its demonstrated automated and live verification scope: IDE-3D: CLOSED WITH QUALIFICATIONS. All four live remediation findings, LF-1 through LF-4, are accepted within their demonstrated scope. The owner authorized documentation-only closure of IDE-3D. [OWNER-DECISION]
- **Publication basis:** LF-2 implementation-and-test commit `53e8568c1dfcbd8669a390b1382f7ce37737f3eb` and documentation commit `a8bca88ec41253da65865c09ccad00ac7acceb5c`, published on `origin/vbnext/main` (t621u).
- **Historical records and source distinction:** Historical records preserved unchanged: the t589u `net10` and t591u `net48` original live sessions (COMPLETED WITH FAILURES — NOT ACCEPTED), the t607u `net10` and t609u `net48` reverifications on `03295724` (NOT ACCEPTED due to LF-2), the t612u boxed-copy reflection probe (FAILED), and the t613u `Array.ConvertAll` single-evaluation probe (INCONCLUSIVE), together with the accepted t614u/t615u automated remediation evidence and the passing net48 (t618u) and net10 (t620u) live sessions. Source-to-candidate distinction preserved: accepted deployed Release candidate `10AC2CDE898F00C2FF4643E1734B3AE1AB0A88F192308D7BEE8E5ABA20FCADA3` was built in t615u from pre-correction source; publication commit `53e8568c1dfcbd8669a390b1382f7ce37737f3eb` differs only by the authorized t621u CRLF-to-LF correction on lines 411–435 of `VbNextIde3dRemediationTests.vb`, and no post-correction Release build was performed.
- **Retained qualifications:** Retained qualifications and limitations: (1) net48 (t618u) LF-2 live verification: final total 19 was verified through console output, no separate line 59 inspection was supplied, and the exact number of breakpoint hits was not independently established; (2) ordinary structure initializer debugger limitation (`New PointRecord With {.X = 99, .Y = 2}`) is outside LF-2 scope and remains documented; (3) non-boxable `ByRefLike`/restricted structure boundaries and `ByRef`/`ByRefLike`/restricted setter parameter boundaries remain on the unrewritten path; (4) DebuggerDisplay `CreateTypeContext` remains runtime-unverified; (5) per-file `#Nullable` directives and generated-code defaults remain outstanding debugger context limitations; (6) EE-5 retains its accepted disposition, closed with documented limitation: Windows-format PDB modules evaluate as VB 17.13 with nullable Disable, and full VB.Next debugger expression support requires Portable or Embedded PDB compilation-options information; (7) EE-6 remains assigned to IDE-3E; (8) recurring Visual C++ MEF component DLL errors and the recurring Copilot.Interactions duplicate-registration error remain recorded; (9) the Visual Studio update `18.13.2` (`18.13.12514.329`) remains downloaded and pending while the installed version stays `18.13.12503.80`; (10) all IDE-3C carryforward qualifications remain preserved: PKG-1 unverified, F56-B1 historical static-scan qualification (including the December 10 merged `devenv.exe.config` limitation), F52-R1 offline extension-registration qualification, F30-K1 mandatory IDE-4 rollback deliverable, and the O-4/O-5 documentation obligations; (11) IDE-4 public installation, publisher identity, update and rollback obligations remain outstanding, including F30-K1 as a mandatory IDE-4 rollback deliverable (rollback is not represented as currently executable or verified).
- **Preview 5 and next phase:** All Preview 5 blockers are preserved, including Finding 1 and API-1; IDE-3D closure does not constitute release readiness. IDE-3E is the next authorized roadmap phase and is not started; its implementation or investigation requires separate work and is not begun under this closure. The host pin remains `DiagnosticLaunched` and `OwnerSmokeAccepted` is not written; the deployed candidate, rollback generations and pending Visual Studio update are unchanged by this documentation-only closure.

## IDE-3E Acceptance and Consolidation Records

### December 24, 2026 — Formal IDE-3E closure with qualifications (t630u)

- **Status:** **IDE-3E: CLOSED WITH QUALIFICATIONS. IDE-3: CLOSED WITH QUALIFICATIONS. IDE-4: NEXT — NOT STARTED. Preview 4: Current. Preview 5: Blocked. t561u: Remains paused.**
- **Owner decision:** On December 24, 2026 (t630u), Donny formally accepted IDE-3E closure with the recorded qualifications (`"I ACCEPT IDE-3E CLOSURE WITH THE RECORDED QUALIFICATIONS."`) and authorized one documentation-only closure commit and fast-forward push to `vbnext/main`. No production source changes, compiler rebuild, deployment, installer changes, Visual Studio restart, release, tag, or version change is performed. [OWNER-DECISION]
- **Automated baseline & 40/40 EnC inventory reconciliation:** Executed at `HEAD 816e2442f353ee491b174c0535a7ad58c1752fcf` on `net472` with repo-local SDK `11.0.100-rc.1.26425.128`: EE-6 `9/9` PASS (`VbNextLanguageVersionAfterUpdateTests`, t623u); Features EnC `40/40` PASS reconciled (`39/39` in t623u: 35 `VbNextEditAndContinueTests` + 4 `VbNextStateMachineInfoTests`, plus `1/1` `TopLevelEditingTests.Field_TypeUpdate_NullableUnchanged` in t624u, `src\Features\VisualBasicTest\EditAndContinue\TopLevelEditingTests.vb` line 7936, which was excluded by the t623u filter; `39 + 1 = 40/40`); Emit EnC `6/6` PASS (`VbNextEditAndContinueEmitTests`, t623u). [AUTOMATED / VERIFIED; HISTORICAL]
- **Live verification summary (Sessions 1–3 on Stable VS 18.13 `63d3154bVbNextStable`, candidate `10AC2CDE898F00C2FF4643E1734B3AE1AB0A88F192308D7BEE8E5ABA20FCADA3`):**
  - Session 1 (`t626u`, `net10.0-windows`): Stable Hot Reload availability PASS; Wave 34 rows 4 and 5 PASS (`label40=rest`, inserted `Console.WriteLine(all.Count)` printing `4`); ENC-3 PASS; ENC-4 `net10` PASS; ENC-5 PASS with `t625u` upstream Roslyn assessment (`ENC0060` rude edit fired as expected; synchronous `Using` acceptance reflects upstream Roslyn behavior); EE-6 `net10` PASS (`7/7`, owner-reported); HR-2 PASS.
  - Session 2 (`t627u`, `net48`): EE-6 baseline `3/3` PASS (owner-reported); ENC-4 `net48` successful edits `4/4` PASS (console screenshots verified; Hot Reload timestamps owner-reported); `ENC0060` PASS at line 101 (screenshot-verified); rude-edit dialog QUALIFIED (unresolved discrepancy); initial post-update EE-6 `6/7` explained by undo setting `.X = 0`, corrected `.X = 20` returning `X:20, Y:2` (screenshot-verified), final EE-6 `7/7` PASS (owner-reported except `ptMoved`).
  - Session 3 (`t629u`, `net10.0-windows` & WPF): HR-3 PASS (owner-confirmed Ctrl+F5 without debugger; baseline rounds 10–11 `sync-v2`, updated rounds 51–52 `sync-hr3`, Hot Reload `05:55:05.16 Code changes were successfully applied.`, screenshot-verified); HR-6 PASS (dedicated WPF fixture `VbNextIde3eWpfHr6`, baseline `hr6-v1` at `05:59:12` and updated `hr6-xaml` at `06:00:22` with XAML debugging toolbar retained, screenshot-verified; XAML output at `05:59:02.14` and continuous-process confirmation owner-reported; no XAML limitation demonstrated). HR-4 N/A (.NET Framework runtime limitation, historical) and HR-5 N/A (`dotnet watch` out of scope, historical).
  - HR-6 process identity observations: Owner-reported XAML diagnostics at `05:59:02.14` connected to `VbNextIde3eWpfHr6.exe` PID `14360` (matching the `05:58:49–05:58:50` fixture build and `05:59:12`/`06:00:22` screenshots), whereas the running `VbNextIde3eWpfHr6.exe` PID `21928` observed during `t629u`/`t630u` started at `06:02:10` CST under `devenv.exe` PID `27644` immediately after a `06:02:10.035–06:02:10.435` rebuild of `MainWindow.g.vb`, `MainWindow.baml`, `VbNextIde3eWpfHr6.dll`, and `VbNextIde3eWpfHr6.exe`. `ActivityLog-stable-post-session3-t629u.xml` records neither PID. Both observations are preserved as distinct launches without claiming equivalence or speculating on the `06:02:10` relaunch trigger. [VERIFIED for PID 21928 and rebuild timestamps; OWNER-REPORTED for PID 14360; INFERRED distinct launches]
- **Retained IDE-3E and carried IDE-3A..3D qualifications:** (1) `net48` rude-edit dialog discrepancy remains **UNRESOLVED** (two attempts produced the `vsdebugui.dll` source-file mismatch message instead of the Hot Reload unsupported-changes dialog; neither inherited debugger limitation nor VB.Next regression is established); (2) `net48` uninterrupted multi-generation EE-6 verification was not fully established; (3) ENC-5 synchronous `Using` acceptance reflects upstream Roslyn behavior as assessed in `t625u` (original Step 13 expectation was a verification-instruction error, not a compiler defect); (4) initial `net48` post-update EE-6 `6/7` explained by undo setting `.X = 0`; (5) `22:42:12` unexpected Hot Reload error preserved without assigned root cause; (6) Session 1 `items(1..^1)` expectation correction and `"default-ENC"` input deviation preserved; (7) `t628u` NuGet HTTP cache updates (4 files under user profile) preserved as fixture-build side effects; (8) all carried IDE-3A..3D qualifications preserved unchanged: PKG-1 unverified, F56-B1 historical static-scan/merged `devenv.exe.config` limitation, F52-R1 offline extension-registration qualification, F30-K1 mandatory IDE-4 executable rollback deliverable (rollback is not represented as currently executable or verified), O-4/O-5 documentation obligations, EE-5 Windows-format PDB limitation, ordinary structure initializer debugger limitation, non-boxable `ByRefLike`/`ByRef` EE boundaries, DebuggerDisplay `CreateTypeContext` runtime-unverified status, per-file `#Nullable` and generated-code debugger context limitations, recurring Visual C++ MEF and Copilot ActivityLog errors, pending VS update `18.13.2` (`18.13.12514.329`), source-to-candidate distinction (`10AC2CDE` vs `53e8568c`), and annotations-only Extract Method deferral.
- **Evidence roots:** `D:\Development\VBNext\Evidence\IDEIntegration\IDE-3E\ide3e-baseline-t623u`, `...\ide3e-live-t624u`, `...\ide3e-enc5-assessment-t625u`, `...\ide3e-session1-consolidation-t626u`, `...\ide3e-session2-consolidation-t627u`, `...\ide3e-session3-prep-t628u`, `...\ide3e-session3-consolidation-t629u` (`ide3e-session3-consolidation-t629u.md` 13,646 B SHA256 `7F99DDCE8D205EC87AB7F1B389CEF35F6CD091BC612E889E1F145B0D6D0A8BEE`, `ide3e-closure-matrix-and-assessment-t629u.md` 12,884 B SHA256 `85EE8D467B58B36885FCA7229F0F823A76838E616BBBBDD69D438FB5EAC4AC42`, `proposed-ide3e-closure-and-ide4-handoff-t629u.md` 6,331 B SHA256 `39EB025923DCA04860D73D74457BE35BB91194A5B0006A132CE18C1EFDDCF065`), and `...\ide3e-closure-publication-t630u`.
- **IDE-4 handoff scope, Preview 5 blockers, and host state:** IDE-4 is recorded as the next authorized roadmap phase and is **NOT STARTED**; its handoff scope is limited to carried obligations (PKG-1 public installation/packaging, publisher identity/signing, F30-K1 mandatory executable/tested rollback, VS update resilience, F56-B1/F52-R1 disposition, and O-4/O-5 documentation obligations). Deferred IDE-3 items (including the unresolved `net48` rude-edit dialog discrepancy) remain outside IDE-4 packaging scope. All Preview 5 blockers (including Finding 1 and API-1) remain separate; IDE-3E / IDE-3 closure does not constitute release readiness. Host pin remains `DiagnosticLaunched` (`OwnerSmokeAccepted` not written); deployed candidate `10AC2CDE`, rollback generations (`03295724`, `E9EF7B34`, `72B74CF8`), and pending Visual Studio update remain unchanged.
