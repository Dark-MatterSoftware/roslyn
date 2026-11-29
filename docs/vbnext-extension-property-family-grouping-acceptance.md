# VB-039 property-family grouping formal acceptance

The owner formally accepted the permanent Variant B implementation on 2026-11-29 04:42:48 UTC, within its documented and verified scope. VB-039 remains open. The mission is [`docs/vbnext-mission.md`](vbnext-mission.md).

The production implementation is `2fff8d0ffce454a2783618e100ca66e744b2c796`. Verification is `5c73ec3439ba38f95318c17a42e6eb86ca9fac97`. The closeout is `c05d4bb2f6a17f9172f067ac439b3c46045d0d6d`. The implementation record is [`vbnext-extension-property-family-grouping-implementation.md`](vbnext-extension-property-family-grouping-implementation.md). The closeout record is [`vbnext-extension-property-family-grouping-acceptance-closeout.md`](vbnext-extension-property-family-grouping-acceptance-closeout.md).

## Accepted compiler

The accepted Visual Basic compiler is the production candidate. It was not rebuilt for this acceptance.

Net10.0: `D:\Development\VBNext\Evidence\LanguageCompletion\ExtensionPropertyFamilyGroupingImplementation\candidate-compiler\net10.0\Microsoft.CodeAnalysis.VisualBasic.dll`, 6,575,104 bytes, SHA-256 `C91773DDC7A87242B132CFA229D57FD99C85185F38C800F05F445C635B3CCB68`.

Netstandard2.0: `D:\Development\VBNext\Evidence\LanguageCompletion\ExtensionPropertyFamilyGroupingImplementation\candidate-compiler\netstandard2.0\Microsoft.CodeAnalysis.VisualBasic.dll`, 6,572,544 bytes, SHA-256 `9E730D8AD8ABA351F96E3F477B75BEAD545A71C60A17A59D65AAAC9BA9EEF83B`.

Version `42.42.42.42`, public key token `31bf3856ad364e35`. Production companions are `367FB13EE1B4EF66297DD65340D2683280D9822AA9C40C2F3258B33FD059B9D4` and `D7112E23203433E9BFD24702657CA50E169C9F286BA908D715B5DDF1BCA9E564`.

The previous accepted compiler, `B7C97C8A63993CC5312084B8FC1C9317399EC4ABD6B674382C662B23CA61F9B2` and `4F195C44547605B258AA9980699ABBE4DFACC45227FD55AC9B57431E54EAF6A2`, remains preserved historical evidence. The grouping-parameter correction stays closed. Experimental Variant A and Variant B remain proof artifacts and are not the accepted compiler.

## Accepted scope

Decisions A through O are accepted with their existing meanings. Decision P deferred acceptance until this authorization. That deferral is historical, and this authorization resolves it for Variant B only.

A second parameterized family may change synthesized identities. Recompiling a consumer can expose a new indexer, a new ambiguity, or a better candidate. `At(Integer)` beside optional `Item` can make `box[4]` select `At`. An already compiled consumer that calls `get_Item` or `set_Item` is a binary-replacement case, not that source-binding change. Universal binary compatibility is not claimed.

Consolidated unique Release results are 437 passed, 0 failed, and 11 skipped. The 11 skips were not executed. Focused RED was 16 failed and 13 passed. Focused GREEN was 29 passed. Those sets are not added to the Release total.

Obligation 24 in the final acceptance matrix cites `ExtensionProperty_SingleFamily_PreservesHistoricalGroupingAndMarker`: `Item(index As Integer)` and `box[4]` expect `40`. The closeout matrix still cites the omitted-optional `this[int, int]` result and was not rewritten.

## Boundaries and open candidates

Accepted verification boundaries are: no original CLR 4.7 execution, no net472 test execution, no execution of metadata-only images, representative binary replacement, representative reflection, non-exhaustive custom attributes, no instrumentation of the internal C# candidate set, 11 skipped tests not executed, and no Visual Studio deployment.

The Debug `ObsoleteState should be true or false now` assertion remains an unresolved candidate. Three named compilation-reference tests failed in Debug. The corresponding Release selection passed 136 tests. Pre-existence and a Variant B regression are not conclusively established. The root cause is unknown. It is not an accepted limitation, and the whole Debug suite is not described as passing.

The mixed-case `box.Item("abc")` Integer selection was a separate unresolved candidate at acceptance. It is not corrected by the grouping change and is not an accepted limitation. A later correctness assessment reproduced it on the accepted compiler and classified the named-lookup merge. That assessment does not implement a correction.

The final acceptance verification matrix keeps the historical obligation 95 wording that the candidate is not designated accepted. That wording recorded the earlier deferral. The deferral was satisfied by the implementation and closeout. Decision P was resolved by the formal acceptance on 2026-11-29 04:42:48 UTC. The permanent production compiler is formally accepted. VB-039 as a whole remains open. The hashed matrix was not rewritten.

Remaining VB-039 work is a separately authorized mixed-case binding correction, the Debug assertion assessment, reduced nullable extension-property projection, generic extension-block consumption, `CallerArgumentExpression` receiver-name substitution, remaining mixed-module regression coverage, and consolidated VB-039 acceptance. The mixed-case assessment is recorded. The correction was not started.
