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

## Implementation

`c40d476e92cb60d8c46ff93d93cf9cd7d6803c38` replaces the four unreachable getters with delegation to `_originalParam`. The production diff is those four members in `SourcePropertyClonedParameterSymbolForAccessors.vb`. No other production file changed. The write-only `Parameters` getter was not edited.

Before the production edit, the permanent tests failed 11 and passed 5. The 11 failures were `InvalidOperationException` with the unreachable message at line 15. After the edit, the same filter passed 21, including read-only output `7457`, read/write output `1134`, write-only output `74`, default omitted output `7`, multiple optional output `1234`, required-plus-optional output `28`, and default values `ISNBEDT`. Ordinary BC31048 remains. Explicit 17.13, default, and latest stay effective `VisualBasic17_13` and still reject the extension block.

Caller line, member, and file on an extension property print `lineMainpath`. `CallerArgumentExpression("second")` prints `2 + 3`, so the stored index includes the receiver and the existing reduced wrapper's subtraction selects the reduced argument. A reference to the receiver name stores index 0, reduces to -1, and the property overload-resolution path does not supply the receiver expression, so the declared default `?` remains. BC42505 is not reported because the receiver is a real property parameter. Changing that substitution would edit overload resolution, which this correction does not do. Invalid names remain BC42505 and self-reference remains BC42504.

The extension method's `index` parameter is Optional and HasDefault. The grouping setter's `index` parameter is None. Those rows match the accepted compiler. C# reports CS1066 for an optional indexer parameter and still emits a default that VB consumes as output `74`. C# `box[4]` and `box[index: 5]` compile. C# `box[]` is CS1001. BC30300 and BC30455 remain for optional-versus-required overloads.

`ExtensionPropertyTests` passed 87. Extension methods passed 37, property symbols 156, retargeting 24 with the existing `Retarget_Events` skip for Roslyn issue 79350, nullable emission 8, optional-argument tests 43 with one Windows-desktop skip for Roslyn issue 28046, and caller-argument-expression tests 52. Those unique totals are 407 passed, 0 failed, and 2 skipped. The historical write-only total of 291 is not included.

Net47 package 1.0.3 compilation succeeded for `vbnext` and rejected 17.13, default, and latest. The 4.7 CLR was not run. A net11 executable printed `74` and exited 0 on Microsoft.NETCore.App 11.0.0. The net472 emit project built and its tests were not executed. The sentence that formal correction acceptance remained pending is superseded by the next section. VB-039 stays open.

## Formal acceptance

The owner accepts implementation `c40d476e92cb60d8c46ff93d93cf9cd7d6803c38` within its approved scope. The production change remains the four delegations to `_originalParam`. The confirmed RED log is 11 failed and 5 passed, total 16. The final green log is 21 passed. The difference is five tests, not four. Those five are `OverloadDiagnostics`, `DefaultAndLatestStayLegacy`, `MetadataFlags`, `CSharpProducer`, and `CSharpConsumer`. They have no failing-before log. The 11 unreachable failures remain the defect evidence.

New verification used the preserved compilers and did not rebuild them. Closed `Holder(Of String)` substitution printed `kxef04`. Explicit-only programs printed `xef` on both compilers. Deterministic implementation images are byte-identical, SHA-256 `5802F9F44550C16B9CA9061943002D78A3E8DE29B43F9511C03E7441C53D0232`, 3,584 bytes. Deterministic metadata-only images are byte-identical, SHA-256 `29E9D11D5155994A3CD37721E9FA623B0B3A3AA93F263DD97098953AC4E07CC4`, 3,584 bytes, and were not executed. The same-compilation evaluation trace is `Reg12|RIeg42|RVws71|RAes5|RegCes13|RXYZes9|PQSos9|RLMNes8|RBcaught|REFws23`. Required-plus-optional evaluation printed `RHJps28`. Explicit 17.13, default, and latest stay effective `VisualBasic17_13` and still report BC30456 and BC30367. Explicit `vbnext` consumes the supported property.

The grouping setter still omits Optional and HasDefault. That difference is retained for the metadata interoperability assessment. `CallerArgumentExpression` receiver-name substitution still yields the declared default `?` and remains a separate candidate. Reduced nullable annotation `None` is unchanged. Previously accepted corrections stay accepted. The historical 407 passing tests were not rerun. The final report is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-EXTENSION-OPTIONAL-INDEXER-FINAL-ACCEPTANCE-REPORT.md`, 28,665 bytes, SHA-256 `65DBFFCB71F3E3488019D6B01181DC2B0BAB08BACAFA5880C903A6C7B3B16DFE`. VB-039 stays open. The retained grouping flag difference is assessed in `docs/vbnext-extension-parameterized-property-metadata-assessment.md`. Grouping getters and setters both omit the flags. Visual Basic still reads the implementation methods. A parameter-forwarding correction is recommended and is not approved.

The retained grouping flag difference is assessed in `docs/vbnext-extension-parameterized-property-metadata-assessment.md`. Grouping getters and setters both omit the flags. Visual Basic still reads the implementation methods. A parameter-forwarding correction is recommended and is not approved.
