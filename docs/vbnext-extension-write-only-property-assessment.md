# Write-only reduced extension-property parameters

This is an assessment of an existing compiler defect. It does not approve a correction. The detail is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-EXTENSION-WRITE-ONLY-PROPERTY-ASSESSMENT-REPORT.md`.

## Confirmed defect

`ReducedExtensionPropertySymbol.Parameters` returns the reduced getter's parameters. A write-only property has no getter, so the reduced parameter list is empty. `ParameterCount` still counts the indexes, and `IsDefault` is still true. Overload resolution uses the empty list, so named and default assignment both report BC30057. The setter already contains the indexes followed by the value parameter.

The empty list is confirmed for the same compilation, a compilation reference, implementation PE, metadata-only PE, and a retargeted compilation reference. The retargeted symbol's `ReducedFrom` is `RetargetingPropertySymbol` and its receiver version is 1.0.1.0. Class, interface, structure, and closed generic receivers show the same loss.

## Unaffected behavior

A non-parameterized write-only extension property binds, and reading it is BC30524. Ordinary write-only properties keep their index parameters. Read-only and read/write extension properties expose the getter's index parameters. Explicit 17.13, default, and latest stay on the accepted language-version gate. An ordinary default property still wins. C# can assign the emitted VB indexer with `box[0] = "indexed"`, so the defect is VB reduction rather than emission.

A generic C# `extension<T>` indexer is not consumed. That limit stays outside this defect.

## Recommendation

The recommendation below is the assessment record. The owner has since accepted it.

Alternative A was recommended. Keep the getter path. When the getter is absent, use the reduced setter parameters without the final value parameter. The only anticipated production method is `ReducedExtensionPropertySymbol.Parameters`. No new syntax, diagnostic, metadata change, nullable change, or lowering change was proposed.

## Acceptance

The owner formally accepts this assessment, including the original net47 probe's two non-assembly references. Alternative A is approved. Alternative B is not approved. Alternative C found no suitable helper. Alternative D is not selected. The approved production boundary is `ReducedExtensionPropertySymbol.Parameters` only. Existing diagnostics, metadata, nullable architecture, and language-version policy stay unchanged. That acceptance authorized implementation. The implementation record follows. The correction is now formally owner-accepted within that scope. VB-039 stays open.

## Implementation

`9169ceff04eb7be5c0a7e96d459f2b01bb16d149` changes `ReducedExtensionPropertySymbol.Parameters` only. A getter still supplies the parameter list. A write-only property uses the reduced setter list without the final value parameter. The receiver is already absent from that setter list. Permanent tests went from 13 failures and 6 passes to 19 passes. The surrounding suites passed: extension properties 66, nullable emission 8, extension methods 37, property symbols 156, and retargeting 24 with one skip. Clean net47 compilation used four managed reference assemblies and did not report BC31076 or BC31519. .NET 11 execution printed `REWSREFWTRXC` and `REWS`. Producer images from the preserved compiler and the corrected compiler match. The corrected net10.0 compiler is SHA-256 `D67A8236111EACEE7139268078519D84BF1F9B6B46DFCA237751355ECCF7FC5E`. The corrected netstandard2.0 compiler is SHA-256 `AC8A757FAE812C9F6CEF2AB942F35CC15F873269BC7A9FDAFA99FCB4DFF53B01`.

A ByVal structure assignment remains BC30068. The closeout compared the preserved compilers. Read/write extension assignment to a structure is BC30068 on both. Write-only assignment was BC30057 before the correction and BC30068 after it. An ordinary structure property assigns through a local, a ByVal parameter, and a ByRef parameter. A temporary ordinary receiver is BC30068. `Extension(ByRef ...)` is BC30651. An optional index reaches an existing unreachable path in `SourcePropertyClonedParameterSymbolForAccessors` and was not changed. On the pre-correction compiler that same call has an empty parameter list and compiles. ParamArray indexes work. The reduced annotation `None`, shared `DefaultMemberAttribute` grouping, generic C# extension-block consumption, and mixed-module coverage stay open.

## Formal acceptance

The owner formally accepts the correction at `9169ceff04eb7be5c0a7e96d459f2b01bb16d149`, including the documented limitations. Alternative A is permanent. Reduced write-only parameters are the reduced setter's index parameters. A structure extension assignment stays under the existing BC30068 rule and is not a successful store. The optional-index exception remains a separate priority candidate. VB-039 stays open.

## Optional-index qualification

A later assessment, recorded in `docs/vbnext-extension-optional-indexer-assessment.md`, does not revoke this acceptance. Read-only and read/write omitted optional indexes already throw on the pre-correction compiler. The write-only omitted call compiled before this correction only because the parameter list was empty. After the correction, that call throws `InvalidOperationException` from the unchanged accessor-clone path. The owner accepts that assessment and authorizes delegation of the four caller-info properties. This write-only Alternative A stays accepted. The later implementation `c40d476e92cb60d8c46ff93d93cf9cd7d6803c38` delegates those four properties and does not edit `ReducedExtensionPropertySymbol.Parameters`. The omitted write-only call now prints `74`. This Alternative A remains accepted. The optional-index correction is now formally owner-accepted within its approved scope. It does not edit `ReducedExtensionPropertySymbol.Parameters`. The acceptance record is `docs/vbnext-extension-optional-indexer-assessment.md`.
