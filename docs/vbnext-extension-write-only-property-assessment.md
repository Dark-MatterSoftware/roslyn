# Write-only reduced extension-property parameters

This is an assessment of an existing compiler defect. It does not approve a correction. The detail is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-EXTENSION-WRITE-ONLY-PROPERTY-ASSESSMENT-REPORT.md`.

## Confirmed defect

`ReducedExtensionPropertySymbol.Parameters` returns the reduced getter's parameters. A write-only property has no getter, so the reduced parameter list is empty. `ParameterCount` still counts the indexes, and `IsDefault` is still true. Overload resolution uses the empty list, so named and default assignment both report BC30057. The setter already contains the indexes followed by the value parameter.

The empty list is confirmed for the same compilation, a compilation reference, implementation PE, metadata-only PE, and a retargeted compilation reference. The retargeted symbol's `ReducedFrom` is `RetargetingPropertySymbol` and its receiver version is 1.0.1.0. Class, interface, structure, and closed generic receivers show the same loss.

## Unaffected behavior

A non-parameterized write-only extension property binds, and reading it is BC30524. Ordinary write-only properties keep their index parameters. Read-only and read/write extension properties expose the getter's index parameters. Explicit 17.13, default, and latest stay on the accepted language-version gate. An ordinary default property still wins. C# can assign the emitted VB indexer with `box[0] = "indexed"`, so the defect is VB reduction rather than emission.

A generic C# `extension<T>` indexer is not consumed. That limit stays outside this defect.

## Recommendation

Alternative A is recommended and not approved. Keep the getter path. When the getter is absent, use the reduced setter parameters without the final value parameter. The only anticipated production method is `ReducedExtensionPropertySymbol.Parameters`. No new syntax, diagnostic, metadata change, nullable change, or lowering change is proposed.

The owner must authorize any implementation separately. VB-039 stays open.
