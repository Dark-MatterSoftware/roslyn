# VB extension property-family grouping implementation

Owner authorization for the permanent Variant B implementation. Formal acceptance is separate and has not been given. VB-039 remains open. The mission is [`docs/vbnext-mission.md`](vbnext-mission.md).

## Authorization

The owner reviewed the architectural proof, the multi-parameter investigation, the verification matrices, the root-cause assessment, and the revised implementation proposal, and authorized a bounded production implementation of Variant B. This record does not accept the completed implementation.

## Decisions

- **A.** Replace first-declared `DefaultMemberAttribute` selection. Declaration order must not choose which parameterized families C# can discover.
- **B.** Variant A is retired as an implementation candidate. Its historical evidence stays preserved.
- **C.** Variant B is approved inside the production boundary below. Keep the existing receiver grouping when a receiver has zero or one parameterized family. Separate differently named parameterized families when more than one exists for that receiver in the containing module.
- **D.** Use the existing Visual Basic identifier normalization, including `IdentifierComparison.ToLower`.
- **E.** Use the receiver key, and the length-prefixed family key when separation is required.
- **F.** Keep the existing marker allocation. Do not add a marker contract.
- **G.** Zero or one parameterized family, including same-name overloads, keeps the existing grouping and marker identities.
- **H.** Adding a second differently named family may change the synthesized identity of the original family. That metadata identity transition is accepted. Reflection-visible identities are not all unchanged.
- **I.** Identical applicable signatures across differently named families may fail C# source recompilation. Visual Basic reports BC30521. The existing C# binder reports CS0021. Do not hide a family and do not change the C# diagnostic.
- **J.** A newly exposed family may become the better overload. For `Item(index As Integer, Optional column As Integer = 2)` and `At(index As Integer)`, `box[4]` selects `At`, and `box[4, 2]` and `box[4, 3]` select `Item`. Compiled consumers keep their implementation accessor associations.
- **K.** The accepted optional-parameter and grouping-parameter metadata corrections stay closed.
- **L.** Single-family reflection identities stay. Multi-family identity changes and `GetDefaultMembers` consequences are documented.
- **M.** No C# importer, binder, overload-resolution, diagnostic, or emission change is authorized.
- **N.** The mixed-case Visual Basic binding defect stays a separate open correctness candidate. It is not corrected here and it is not an accepted limitation.
- **O.** Production compiler hashes are recorded independently. They are not required to match either experimental compiler.
- **P.** Formal implementation acceptance is deferred.

## Production boundary

The only authorized production file is `src/Compilers/VisualBasic/Portable/Symbols/SynthesizedSymbols/ExtensionGroupingSymbols.vb`. The only authorized production member is `ExtensionGroupingBuilder.Build`.

`AllocateName`, `StableHash`, `ExtensionGroupingTypeSymbol.Create`, `ExtensionGroupingMethodSymbol.CopyParameter`, and `ExtensionGroupingForwardedParameterSymbol` stay unchanged. Parameter metadata forwarding, the Visual Basic binder, the C# compiler, language-version gating, public APIs, and framework recognition stay unchanged.

## Approved behavior

Each extension property is still associated with the receiver display string from `SymbolDisplayFormat.FullyQualifiedFormat`. Parameterized properties are those whose parameter list is longer than the receiver parameter. Distinct parameterized names are compared with `IdentifierComparison.ToLower`, so same-name overloads and casing variants are one family.

When that count is zero or one, every property for the receiver keeps the receiver key. When the count is greater than one, each parameterized family uses `P|`, the invariant decimal length of the receiver key, `|`, the receiver key, `|`, and the lowered metadata name. Nonparameterized properties and ordinary extension methods stay on the receiver-key path. Existing grouping creation emits one `DefaultMemberAttribute` for each separated family. Empty groupings are not created. Members are not duplicated, and declaration order does not choose the exposed family.

The length prefix keeps a receiver key from being confused with another receiver key plus a family name. The existing allocation and collision handling remain. This does not claim that a hash collision is impossible.

## Accepted consequences

A second differently named family moves the original parameterized family off the historical receiver-key identity. For the established `Box` fixture, one parameterized family remains grouping `<G>$8D07098A8288F079` and marker `<M>$7F93D3209D6E48BB`. Those names are not expected for a different receiver.

The historical accepted producer exposed only the first-declared parameterized property as a C# indexer. Exposing every family changes C# source binding for the approved better-candidate and identical-signature cases. Existing compiled calls that already name an implementation accessor stay associated with that accessor.

## Status

Variant B is implemented in `ExtensionGroupingBuilder.Build` only. The production diff is 39 insertions and 1 deletion. `AllocateName`, `StableHash`, `Create`, `CopyParameter`, and `ExtensionGroupingForwardedParameterSymbol` are unchanged. No C# source, Visual Basic binder, language-version policy, or public API changed.

Focused tests were added to `ExtensionPropertyTests` and run on the unchanged compiler first. On net10.0 Debug, 16 of 29 failed because the second family was not a C# indexer, including the reversed declaration order, and 13 controls passed. After the `Build` change, the same 29 tests passed.

For the established `Box` fixture, one parameterized family still emits grouping `<G>$8D07098A8288F079` and marker `<M>$7F93D3209D6E48BB`. That implementation image is byte-identical to the accepted compiler, SHA-256 `3EDFEC6492629E8AEB7C24930088D00ECAB9A19F8B4BA50480468847651E22C5`. With `Item` and `At`, the families are `<G>$3911407031E8B6B9` / `<M>$4805D0364C30A62B` and `<G>$D7E216227B50A201` / `<M>$73244CD89C36C983`. Adding the second family changes the original family's synthesized identity. That transition is the approved consequence in decision H.

Identical readable signatures stay BC30521 in Visual Basic and CS0021 in C#. `Item(index, Optional column = 2)` with `At(index)` selects `At` for `box[4]` and `Item` for `box[4, 2]` and `box[4, 3]`. Compiled consumers continue to call the implementation accessors after the producer is replaced. The mixed-case named call remains a separate open candidate and was not corrected.

Release regression on net10.0 passed `ExtensionPropertyTests` (122), `NullableMetadataEmissionTests` (8), `DeterministicTests` (6), `PropertyTests` (156), and the combined extension-method and retargeting filter (61 passed, 1 skip). Optional-argument and caller-expression tests passed 71 with 10 desktop-only skips. A Debug run of three existing compilation-reference tests hits `ObsoleteState should be true or false now` on the unchanged `Build` as well, so that assert is not a new regression. The Release run of those tests passed.

The candidate net10.0 compiler is 6,575,104 bytes, SHA-256 `C91773DDC7A87242B132CFA229D57FD99C85185F38C800F05F445C635B3CCB68`, version 42.42.42.42, public key token `31bf3856ad364e35`. The candidate netstandard2.0 compiler is 6,572,544 bytes, SHA-256 `9E730D8AD8ABA351F96E3F477B75BEAD545A71C60A17A59D65AAAC9BA9EEF83B`. Neither matches the accepted or experimental compilers. The accepted compilers remain the designated baseline. Exact net47 compilation with `microsoft.netframework.referenceassemblies.net47` 1.0.3 succeeded. No CLR 4.7 execution is claimed. .NET 11.0.0 reflection confirms the identities above. Formal acceptance is pending. VB-039 remains open. Wave 37 was not started.

A later targeted acceptance closeout reconciled all 95 implementation obligations without changing this implementation. The closeout is [vbnext-extension-property-family-grouping-acceptance-closeout.md](vbnext-extension-property-family-grouping-acceptance-closeout.md). It does not replace the results above. The Debug `ObsoleteState` sentence in this status is the implementation report. The closeout did not find a preserved raw log of the unchanged-Build rerun, so that sentence is not treated as a raw proof that the assertion is pre-existing.

The owner formally accepted this Variant B implementation on 2026-11-29 04:42:48 UTC. The accepted compiler is the production candidate `C91773DDC7A87242B132CFA229D57FD99C85185F38C800F05F445C635B3CCB68`. The previous compiler `B7C97C8A63993CC5312084B8FC1C9317399EC4ABD6B674382C662B23CA61F9B2` remains historical. The acceptance record is [vbnext-extension-property-family-grouping-acceptance.md](vbnext-extension-property-family-grouping-acceptance.md). VB-039 remains open. The Debug assertion and the mixed-case binding candidate remain unresolved.
