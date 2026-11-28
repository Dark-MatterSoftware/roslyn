# Default extension-indexer lookup

The owner formally accepts this assessment, including its documented verification limitations. Acceptance of the investigation is not implementation of the correction. The CompilationReference language-version correction stays accepted. VB-039 stays open.

The mission is [vbnext-mission.md](vbnext-mission.md). The metadata history is [vbnext-extension-metadata-architecture.md](vbnext-extension-metadata-architecture.md).

## What was approved

Slices 9c, 9d, and 9e approve a parameterized extension property used as `box(index)` when the receiver has no default property. That is source behavior. Cross-assembly default lookup was left open when metadata emission was accepted.

## What the accepted compiler does

The compiler is SHA-256 `7A41BCCDF076943D79573E17CC80A8C3A8DFA9EBFE5D20530E4F6DD9AE558B68`, from `ed1bf941010ae22278ad0c0e01f69e4fe7abaed1`.

On `vbnext`, the same compilation and a compilation reference bind `box(0)` for a class, a structure, a generic class with no instance default property, and a class that implements an interface. An interface-typed variable is BC30547. Named access binds in every case.

An implementation reference and a metadata-only reference bind the name and reject `box(0)` with BC30367 for a class, BC30690 for a structure, and BC30547 for an interface. There is no candidate.

On 17.13, default, and latest, a compilation reference rejects the name with BC30456 and still binds `box(0)`. A PE reference rejects both. An ordinary instance default property wins. Three parameterized properties make `box(0)` BC30521 in source. A write-only property reports BC30057 for both forms in the same compilation because the reduced property drops its parameters when it has no getter.

## Cause

`AppendProbableExtensionDefaultProperties` walks `GetMembers()`. Reconstructed PE extension properties are not in that list. Named lookup adds them in `PENamedTypeSymbol.AppendProbableExtensionProperties`. Default lookup has no matching override.

`LookupDefaultPropertyInInterface` never calls `LookupForExtensionDefaultProperties`. The class path does, after the instance search fails.

`LookupForExtensionDefaultProperties` does not test the consumer language version.

## Recommended correction

The investigation recommended adding the PE instance extension properties to default collection, calling the same lookup from the interface path when no instance default property is found, and skipping candidates when the consumer language version is below `vbnext`.

## Formal acceptance

The owner permanently approves Alternative A. Reconstructed PE extension properties participate in the existing default-candidate collection. The consumer's effective language version gates both named and default extension-property binding. An interface-typed receiver may use an applicable extension property when ordinary default-member lookup finds none. Every eligible parameterized extension property is a candidate. `DefaultMemberAttribute` does not choose among them. Existing overload resolution decides, including an existing ambiguity. `ExtensionProperty_PeReference_DefaultIndexRemainsUnresolved` may be replaced by a positive `vbnext` expectation. The write-only reduced-parameter loss stays a separate defect and is not part of this correction. Metadata emission is not redesigned.

This acceptance does not by itself mark the correction implemented. The implementation is recorded below. VB-039 stays open.

## Implementation

Alternative A is implemented, verified, and formally owner-accepted within this correction's scope. `PENamedTypeSymbol.AppendProbableExtensionDefaultProperties` adds reconstructed parameterized extension properties. `LookupForExtensionDefaultProperties` returns below `vbnext`. `LookupDefaultPropertyInInterface` calls that lookup when no ordinary default member was found. Implementation `8e81af6bf6d86f28e9c68cf1560306346854b19a`.

`ExtensionPropertyTests` passed 47. `NullableMetadataEmissionTests` passed 8. `ExtensionMethodTests` passed 37. `PropertyTests` passed 156. Deterministic producer images are byte-identical. A PE consumer printed `zzz` on .NET 11. Exact net47 compilation matches. The corrected net10.0 compiler is SHA-256 `F97EC8035E74A7C34791C10354DC6ABA86B8AE4E70B63A1F0FD098A39E405F2A`. The write-only BC30057 defect and the single-`DefaultMemberAttribute` candidate stay separate. A closeout confirmed compilation-reference `RetargetingPropertySymbol` behavior, unchanged ordinary interface precedence, and matching same-compilation and PE evaluation. The full failing-before filter was not repeated after two test-span corrections. The pre-correction netstandard2.0 binary was not preserved. VB-039 stays open.

The evidence is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-EXTENSION-DEFAULT-INDEXER-ASSESSMENT-REPORT.md`.
