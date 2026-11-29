# Named extension-property overload resolution correction

The owner authorized this correction on November 29, 2026, after the mixed-case binding assessment. The owner formally accepted the correction on 2026-11-29T13:42:27Z. VB-039 remains open. The sections below keep the implementation and closeout record. The formal acceptance section is the current status.

The assessment classified the defect as incorrect candidate collection. `LookupForExtensionProperties` keeps the first viable property. Default extension-property lookup keeps the overload group. Capitalization is not the cause. The internal candidate list was not instrumented.

## Owner decisions

Decision A approves replacing `MergePrioritized` inside `LookupForExtensionProperties` with `MergeOverloadedOrPrioritized(..., checkIfCurrentHasOverloads:=False)`. The other arguments and the lookup-result lifecycle stay as they are.

Decision B approves collecting eligible in-scope extension-property overloads into that group, consistent with default extension-property lookup. It does not authorize bypassing precedence, accessibility, or `Imports`, combining candidates that existing rules keep separate, or letting an extension property override an ordinary instance member.

Decision C preserves accepted grouping and marker identities, property metadata names, implementation accessor identities, and C# indexer interoperability. No metadata architecture change is authorized.

Decision D preserves ordinary Visual Basic lookup, overload resolution, identifier comparison, and the `Overloads` requirement for ordinary properties.

Decision E approves the assessment's permanent regression coverage and the safeguards in the implementation assignment.

Decision F keeps the Debug `ObsoleteState` assertion a separate unresolved candidate. This correction does not investigate it.

## Implementation boundary

The only production file is `src/Compilers/VisualBasic/Portable/Binding/Binder_Lookup.vb`. The only production method is `LookupForExtensionProperties`. The reference invocation is the existing call in `LookupForExtensionDefaultProperties`. Extension properties do not use the ordinary `Overloads` modifier, so `checkIfCurrentHasOverloads` stays false, matching the default path.

No change is authorized in `LookupResult.vb`, default extension-property lookup, grouping construction, metadata emission, parameter forwarding, reduced symbols, or C# source.

## Implementation result

The correction is implemented in `4d32834dbbac4459a650cc454037a2050c057120`, parent `a8c9e161289d7b661085fc2944afdd05ac7ff50b`. `LookupForExtensionProperties` now calls the existing `MergeOverloadedOrPrioritized` helper with `checkIfCurrentHasOverloads:=False`. The viability arguments are unchanged. Extension properties do not require the ordinary `Overloads` modifier, so the helper must not demand that modifier.

Focused Release tests were 19 failed and 12 passed before the change, then 31 passed after it. Two assertion fixtures were corrected and re-run against the old compiler before that green run. An existing optional-overload diagnostic expected BC30455 because the discarded overload left an omitted-argument error. After both overloads remain candidates, the supplied call is BC30521 and BC30300 remains. That expectation was corrected and the old compiler still reports BC30300 and BC30455.

Release regression totals are 468 passed, 0 failed, and 11 skipped. At verification, the candidate compiler was not yet accepted. The compiler then designated accepted was `C91773DDC7A87242B132CFA229D57FD99C85185F38C800F05F445C635B3CCB68`. VB-039 remains open. The Debug `ObsoleteState` candidate was not investigated.

## Verification closeout

The targeted closeout started from `9f46f09fbc8268823318206937c4b0c890b475d7`. It did not change production source, permanent tests, or compiler binaries. Distinct containing binders select the applicable extension property, including a farther applicable property. Equivalent extension properties across those binders are ambiguous, which matches default extension-property lookup. Equivalent extension methods still select the nearer method. Formal acceptance should ratify that property result. No proximity rule was added.

BC30300 remains on the optional-overload declaration. BC30521 replaces BC30455 because both members stay candidates. A valid equivalent pair with no declaration error is also BC30521 in both orders. Competing nonparameterized properties are ambiguous in one scope. Same-assembly Friend overloads select by argument. An ordinary instance member with an invalid argument list does not fall back to an extension. Ordinary methods, properties, default properties, and extension methods select by argument under explicit `vbnext` and Visual Basic 17.13.

Accepted companion C#, candidate companion C#, and SDK `csc.dll` `F468D8DC285BCCF5EA3B7FBB415AA6D8B42A6BF80BE9A91D5E91530A40F274EB` bind separate read-write and write-only indexers. Exact net47 package 1.0.3 compiles the requested overload, optional, ParamArray, setter, extension-method, and legacy-rejection controls. Original CLR 4.7 was not executed. Producer images remain byte-identical. An already compiled incorrect consumer still fails after producer replacement.

RED remains 19 failed and 12 passed. GREEN remains 31 passed. Release remains 468 passed, 0 failed, and 11 skipped. Those runs record the compiler path and do not record an in-process hash. The closeout probes record the loaded hashes. No additional lookup suite was warranted. The Debug `ObsoleteState` candidate remains separate. The closeout left formal acceptance pending. The detail is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-NAMED-EXTENSION-PROPERTY-OVERLOAD-ACCEPTANCE-CLOSEOUT-REPORT.md`.

## Formal acceptance

The owner formally accepted this correction on 2026-11-29T13:42:27Z. The accepted production implementation is `4d32834dbbac4459a650cc454037a2050c057120`. Implementation verification is `9f46f09fbc8268823318206937c4b0c890b475d7`. Targeted closeout is `1511d67d8d29d8e069a1f04252bd081353a28359`. The acceptance documentation commit is separate and does not identify the compiler build.

The accepted compiler is the preserved candidate at `D:\Development\VBNext\Evidence\LanguageCompletion\NamedExtensionPropertyOverloadCorrection\candidate-compiler`. Net10.0 is 6,575,104 bytes, SHA-256 `51739C3BCBC377CA0F342D54647E1CA31C0039A50AC88953357EF538A532B69D`. Netstandard2.0 is 6,572,544 bytes, SHA-256 `56520CF2C3BA5634E4AD32ECE9405D66801019E89AE15CF5B499D82C70E6A6AC`. Companions are `3DEB514BA9E5411EC698E773DF9A6D3101F4719D4DAFFB2FDBF64364879B0E98` and `6CBF1E6DE1732E0C6C28F390DBE047BAF600482010EDFA94942381BB75F7B9F4`. Version `42.42.42.42`, token `31bf3856ad364e35`. The directory name is unchanged.

The previous accepted compiler remains the historical baseline. Net10.0 `C91773DDC7A87242B132CFA229D57FD99C85185F38C800F05F445C635B3CCB68`. Netstandard2.0 `9E730D8AD8ABA351F96E3F477B75BEAD545A71C60A17A59D65AAAC9BA9EEF83B`.

Decision A accepts the one merge change. Decision B ratifies cross-binder overload collection: a farther applicable property may be selected, and equivalent eligible properties are BC30521. Extension methods still select the nearer equivalent method. Decision C accepts representative metadata and C# indexer evidence, including `<G>$8D07098A8288F079` and `<M>$7F93D3209D6E48BB`. Decision D accepts ordinary Visual Basic behavior under explicit `vbnext` and 17.13, including instance precedence. Decision E accepts RED 19/12, GREEN 31/0/0, and Release 468/0/11/479, with the historical in-process hash limitation. Three permanent tests stay deferred: nested-binder overload selection, same-assembly Friend overload selection, and write-only default assignment. Decision F leaves the Debug `ObsoleteState` assertion unresolved and outside the accepted limitations. A later correction completes obsolete state for a reduced extension property and its accessors, and recognizes attributes declared inside an extension block. The owner formally accepts that implementation and the subsequent attribute-metadata correction. The accepted compiler is the attribute-metadata candidate, net10.0 `1680422A6B4F563428D426D571DA7B396A4924B0D9F1D7168B589AB157A6E0DB` and netstandard2.0 `9C90823DACA360C8F6CAB9421C42D1E088EFC9FACEC52273E5D29E8BDC299DE5`. The records are `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-DEBUG-OBSOLETESTATE-CORRECTNESS-REPORT.md` and `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-EXTENSION-PROPERTY-ATTRIBUTE-METADATA-CORRECTION-REPORT.md`.

BC30300 remains. BC30521 replaces BC30455 in the optional-overload fixture, which also has a declaration error. Genuine ambiguity is independently established. Exact net47 compilation is accepted. Original CLR 4.7 execution was not performed. Old consumer IL is not repaired by producer replacement. No Visual Studio deployment was performed. The detail is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-NAMED-EXTENSION-PROPERTY-OVERLOAD-FINAL-ACCEPTANCE-REPORT.md`.
