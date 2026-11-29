# Named extension-property overload resolution correction

The owner authorized this correction on November 29, 2026, after the mixed-case binding assessment. Formal acceptance of the resulting compiler is deferred. VB-039 remains open.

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

Release regression totals are 468 passed, 0 failed, and 11 skipped. The candidate compiler is not accepted. The accepted compiler remains `C91773DDC7A87242B132CFA229D57FD99C85185F38C800F05F445C635B3CCB68`. VB-039 remains open. The Debug `ObsoleteState` candidate was not investigated.

## Verification closeout

The targeted closeout started from `9f46f09fbc8268823318206937c4b0c890b475d7`. It did not change production source, permanent tests, or compiler binaries. Distinct containing binders select the applicable extension property, including a farther applicable property. Equivalent extension properties across those binders are ambiguous, which matches default extension-property lookup. Equivalent extension methods still select the nearer method. Formal acceptance should ratify that property result. No proximity rule was added.

BC30300 remains on the optional-overload declaration. BC30521 replaces BC30455 because both members stay candidates. A valid equivalent pair with no declaration error is also BC30521 in both orders. Competing nonparameterized properties are ambiguous in one scope. Same-assembly Friend overloads select by argument. An ordinary instance member with an invalid argument list does not fall back to an extension. Ordinary methods, properties, default properties, and extension methods select by argument under explicit `vbnext` and Visual Basic 17.13.

Accepted companion C#, candidate companion C#, and SDK `csc.dll` `F468D8DC285BCCF5EA3B7FBB415AA6D8B42A6BF80BE9A91D5E91530A40F274EB` bind separate read-write and write-only indexers. Exact net47 package 1.0.3 compiles the requested overload, optional, ParamArray, setter, extension-method, and legacy-rejection controls. Original CLR 4.7 was not executed. Producer images remain byte-identical. An already compiled incorrect consumer still fails after producer replacement.

RED remains 19 failed and 12 passed. GREEN remains 31 passed. Release remains 468 passed, 0 failed, and 11 skipped. Those runs record the compiler path and do not record an in-process hash. The closeout probes record the loaded hashes. No additional lookup suite was warranted. The Debug `ObsoleteState` candidate remains separate. The candidate is not accepted. The detail is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-NAMED-EXTENSION-PROPERTY-OVERLOAD-ACCEPTANCE-CLOSEOUT-REPORT.md`.
