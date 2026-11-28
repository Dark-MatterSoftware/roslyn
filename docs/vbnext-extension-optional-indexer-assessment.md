# Optional extension-property index parameters

This note records the VB-039 assessment of the optional extension-property index exception. The mission remains `docs/vbnext-mission.md`.

## Confirmed exception

On the accepted write-only compiler, an omitted optional index throws `InvalidOperationException` from `SourcePropertyClonedParameterSymbolForAccessors.IsCallerLineNumber`. The message is that the program location is unreachable. Line 15 is the throw. Parsing, declaration diagnostics, and parameter queries do not throw. Explicit and named arguments do not throw. The same throw occurs for read-only, read/write, and write-only extension properties, and for default omitted access. Ordinary optional properties do not throw.

## Approved contract

Slices 9c, 9d, and 9e approve parameterized extension properties. They do not name `Optional` index parameters and they do not prohibit them. An index inherits ordinary property-parameter rules. `ByRef` remains BC30651. `Optional` on an extension-method receiver remains a separate restriction. An ordinary property cannot be declared `Default` when it has no required parameter (BC31048). That rule is not a ban on `Optional`.

## Root cause

`GetArgumentForParameterDefaultValue` reads the caller-info properties for every omitted optional parameter that has a constant default. The accessor clone throws from those properties. `SourceClonedParameterSymbol` and the C# accessor clone delegate to the original parameter. Reduced extension parameters wrap the accessor clone, so the query reaches the throw. The optional flag and the default are already present on the clone. The failure is the unreachable assumption, not a missing default.

## Historical causality

Commit `af4b1e1446b22519d5c83b6b7af0a76446cb7b38` introduced the throw in 2021. Read-only and read/write omitted calls throw on the pre-correction compiler as well. That is a pre-existing observable defect. Write-only omitted calls compiled on that compiler with parameter count 0. That success was the empty-parameter defect, not valid optional support. The accepted write-only correction makes those setter parameters visible, so the omitted write-only call now throws. Both facts apply: a latent defect became observable, and the recorded write-only call changed from an incorrect successful compile to an exception. The throw site was not edited. Alternative A is not reverted.

## Recommendation

Delegate the four caller-info properties on `SourcePropertyClonedParameterSymbolForAccessors` to the original parameter. Do not change `ReducedExtensionPropertySymbol.Parameters`, metadata grouping, overload resolution, or ordinary optional parameters. Do not add a diagnostic. The grouping setter does not repeat the Optional flag that the extension method already stores. VB metadata consumers still recover the default. That flag difference is a verification item, not part of the proposed boundary.

The evidence is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-EXTENSION-OPTIONAL-INDEXER-ASSESSMENT-REPORT.md` (11,836 bytes, SHA-256 `936C0B0C6D0C33D96331FC05EE15DE3FF14B4C134EFC98C82BD4DFBEE41A274D`), `VBNEXT-EXTENSION-OPTIONAL-INDEXER-VERIFICATION-MATRIX.md` (3,617 bytes, SHA-256 `1FCB7BC21D8391A87B869F335CA4684F58BE2C5805FF8D0175C40A0886EC2644`), `VBNEXT-EXTENSION-OPTIONAL-INDEXER-CORRECTION-PROPOSAL.md` (4,205 bytes, SHA-256 `8E0ADD0B2107B336CC9526A9E320F282DDF79F9664BC66DE53F93A318A763FF5`), and `VBNEXT-EXTENSION-OPTIONAL-INDEXER-OWNER-DECISION-MATRIX.md` (2,781 bytes, SHA-256 `63E56B66BE2611C4ADA75D7C56EB30B6680D0386FF0F25C5B3B9453FCE681D76`).

## Owner authorization

The owner accepts this assessment, including its verification limitations and the historical causality above. Alternative A is the behavioral objective: preserve existing Visual Basic optional property parameter semantics. Alternative C is the implementation approach: correct the shared accessor-clone invariant. The authorized production members are `IsCallerLineNumber`, `IsCallerMemberName`, `IsCallerFilePath`, and `CallerArgumentExpressionParameterIndex` on `SourcePropertyClonedParameterSymbolForAccessors`. Each delegates to the original parameter, matching `SourceClonedParameterSymbol`.

`CallerArgumentExpressionParameterIndex` is an index into the parameter list that still contains the receiver. `ReducedParameterSymbolBase` already subtracts one after the receiver is removed. A reduced index of -1 means the removed receiver, which the binder already handles. Direct forwarding does not require another ordinal translation or a production change outside those four members. Caller-information attributes are decoded on source parameters, including property parameters. Unsupported names remain BC42504 and BC42505. This authorization does not add attribute placements.

The grouped setter's missing Optional flag stays a metadata candidate. The write-only correction stays accepted. Alternative B and Alternative D are not approved. Formal acceptance of the implemented correction requires a later owner review. This section authorizes the correction. It does not record that the correction is implemented. VB-039 stays open.
