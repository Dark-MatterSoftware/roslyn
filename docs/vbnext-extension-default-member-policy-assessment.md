# VB-039 DefaultMemberAttribute interoperability policy

This assessment does not change the compiler. The grouping-parameter correction stays closed. VB-039 stays open. The evidence is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-EXTENSION-DEFAULT-MEMBER-POLICY-ASSESSMENT-REPORT.md`, 11,033 bytes, SHA-256 `4B349523192243ADD5DA5A2B7997361430C36229AA0B99588EADDB23DB830C7B`.

`ExtensionGroupingBuilder.Build` groups parameterized extension properties by receiver type. One grouping receives one `DefaultMemberAttribute`, naming the first property that has an index parameter. Visual Basic default lookup does not read that attribute, so `box(4)` and `box("abc")` both bind. C# treats only the named property as an indexer.

Executed order variants:

- `Item`, then `At`: C# `box[4]` prints `40`; `box["abc"]` is CS0021.
- `At`, then `Item`: C# `box["abc"]` prints `abc`; `box[4]` is CS0021.
- `Cell` first: C# `box[true]` prints `1`.
- Partial files follow the same rule. The grouping hash stays `<G>$8D07098A8288F079`.

The owner later replaced first-declared selection with Variant B. The production record is [vbnext-extension-property-family-grouping-implementation.md](vbnext-extension-property-family-grouping-implementation.md). Formal acceptance is pending. This assessment remains the policy record.

Same-name overloads of `Item` are all C# indexers. Two modules, and therefore two attributes, make both `box[4]` and `box["abc"]` run. Two extension blocks in one module do not. C# source puts every indexer in one grouping under the metadata name `Item`; that is a C# choice, not a rule VB must copy. `box.At("abc")` is CS1061, so the C# surface for these properties is indexer syntax.

The recommendation is separate groupings, one per property family, with same-name overloads left together. The key would add a culture-invariant case-folded property name to the existing hash. Implementation accessor names stay. Synthesized grouping and marker names change. The C# importer already walks every grouping-shaped nested type, but this compiler has not yet emitted two groupings from one module. That emission proof is the next assignment and is not authorized here.

Retaining the first-declared name is deterministic and still makes declaration order a cross-language break. A canonical name would not expose the other properties. An alias property and a ban on multiple VB names are rejected. `DefaultMemberAttribute` does not allow multiple instances.

Owner decisions A through H in this assessment were the policy questions. The later proof is recorded in [vbnext-extension-property-family-grouping-proof.md](vbnext-extension-property-family-grouping-proof.md). It was an authorized experiment, not permanent approval. Variant B is the recommended architecture and is not approved. The historical results above are unchanged. No production source was published.

The owner later rejected treating the proof's multi-parameter CS0021 as an accepted limitation. The investigation in [vbnext-extension-property-family-multiparameter-investigation.md](vbnext-extension-property-family-multiparameter-investigation.md) found that the call fails when two parameterized properties have the same parameter types and both become indexers. Distinct signatures, including an optional index beside a differently typed family, still bind. Permanent architecture approval remains deferred.
