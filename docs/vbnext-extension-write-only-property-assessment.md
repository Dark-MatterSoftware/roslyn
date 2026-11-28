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

The owner formally accepts this assessment, including the original net47 probe's two non-assembly references. Alternative A is approved. Alternative B is not approved. Alternative C found no suitable helper. Alternative D is not selected. The approved production boundary is `ReducedExtensionPropertySymbol.Parameters` only. Existing diagnostics, metadata, nullable architecture, and language-version policy stay unchanged. That acceptance authorized implementation. The implementation record follows. Formal acceptance of the correction remains pending. VB-039 stays open.

## Implementation

`9169ceff04eb7be5c0a7e96d459f2b01bb16d149` changes `ReducedExtensionPropertySymbol.Parameters` only. A getter still supplies the parameter list. A write-only property uses the reduced setter list without the final value parameter. The receiver is already absent from that setter list. Permanent tests went from 13 failures and 6 passes to 19 passes. The surrounding suites passed: extension properties 66, nullable emission 8, extension methods 37, property symbols 156, and retargeting 24 with one skip. Clean net47 compilation used four managed reference assemblies and did not report BC31076 or BC31519. .NET 11 execution printed `REWSREFWTRXC` and `REWS`. Producer images from the preserved compiler and the corrected compiler match. The corrected net10.0 compiler is SHA-256 `D67A8236111EACEE7139268078519D84BF1F9B6B46DFCA237751355ECCF7FC5E`. The corrected netstandard2.0 compiler is SHA-256 `AC8A757FAE812C9F6CEF2AB942F35CC15F873269BC7A9FDAFA99FCB4DFF53B01`.

A ByVal structure assignment remains BC30068. An optional index reaches an existing unreachable path in `SourcePropertyClonedParameterSymbolForAccessors` and was not changed. ParamArray indexes work. The reduced annotation `None`, shared `DefaultMemberAttribute` grouping, generic C# extension-block consumption, and mixed-module coverage stay open. The correction is technically ready for formal owner acceptance. That acceptance has not been given. VB-039 stays open.
