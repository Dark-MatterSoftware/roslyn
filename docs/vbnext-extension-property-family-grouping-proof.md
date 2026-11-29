# VB-039 property-family grouping proof

The owner authorized Alternative C as a bounded experimental proof. That authorization is not permanent approval. The grouping-parameter correction stays closed. VB-039 stays open.

The experiment edits only `ExtensionGroupingBuilder.Build` in a detached worktree of `0ccd4521652c72cc961fa9fdecf065f6dc1d886d`. The production tree and the accepted compiler were not changed. The key uses `IdentifierComparison.ToLower`, the compiler's existing Unicode-aware identifier mapping.

Variant A gives every parameterized property a receiver-plus-family key. Variant B keeps the receiver key when a receiver has zero or one parameterized family, and gives every parameterized family its own key when two or more names exist. Adding a second family changes the first family's identity. It does not leave the old identity on the first-declared family.

Both variants emit two groupings from one module. For `Item` and `At`, C# `box[4]` prints `40` and `box["abc"]` prints `abc` in both declaration orders, with the preserved companion compiler and the installed SDK compiler. Visual Basic still prints `40|abc|40|abc`. Equivalent signatures stay BC30521. C# reports CS0021 for those equivalent signatures on both orders and does not choose one. Same-name overloads stay together. Explicit 17.13, default, and latest stay on 17.13.

Variant B preserves `<G>$8D07098A8288F079` and `<M>$7F93D3209D6E48BB` for a single `Item` family. Variant A replaces that identity even when no second family exists. The recommended later architecture is Variant B. It is not approved.

The proof recorded CS0021 for a multi-parameter indexer once its family was separated from other parameterized names. A later investigation classified that result. Optional and ParamArray indexers still bind when they are the only applicable candidate. The failure appears when a second property has the same parameter types and is also emitted as an indexer. C# reports that competition as CS0021. Visual Basic already reports it as BC30521. The record is [vbnext-extension-property-family-multiparameter-investigation.md](vbnext-extension-property-family-multiparameter-investigation.md). No C# change was made. Compiled consumers call `get_Item` and `get_At`. Replacing the producer in either direction exited 0 for the executed `FamilyProducer` pair. Existing images remain consumable, and the accepted compiler already reads the new multi-family images.

The accepted net10.0 compiler remains SHA-256 `B7C97C8A63993CC5312084B8FC1C9317399EC4ABD6B674382C662B23CA61F9B2`. The Variant B proof compiler is SHA-256 `C965ADF1B8F642D11E0FA04014A3C2F4FCA31AD053E951FDA886E82EB2BC3B5B` and is not the baseline.

The owner later authorized Variant B as the permanent architecture inside `ExtensionGroupingBuilder.Build`. The production implementation and its verification are [vbnext-extension-property-family-grouping-implementation.md](vbnext-extension-property-family-grouping-implementation.md). Formal acceptance is pending. This proof is historical evidence and was not rewritten.

The report is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-EXTENSION-PROPERTY-FAMILY-GROUPING-PROOF-REPORT.md`. The raw evidence directory is `D:\Development\VBNext\Evidence\LanguageCompletion\ExtensionPropertyFamilyGroupingProof`. Permanent implementation requires a separate owner decision. Wave 37 was not started.
