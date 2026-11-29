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

Authorization is recorded. The production change, permanent tests, and verification evidence are recorded by the implementation and verification commits that follow this document. Formal acceptance remains pending. The mixed-case named-call defect remains open and is not part of this implementation.
