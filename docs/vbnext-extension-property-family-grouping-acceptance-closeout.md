# VB-039 property-family grouping acceptance closeout

Targeted verification closeout for the published Variant B implementation. This record does not formally accept the compiler. VB-039 remains open. The mission is [`docs/vbnext-mission.md`](vbnext-mission.md).

The implementation itself remains [`vbnext-extension-property-family-grouping-implementation.md`](vbnext-extension-property-family-grouping-implementation.md). This closeout does not rewrite that record.

## What was reconciled

The earlier verification matrix summarized the implementation. This closeout inspected that evidence, recovered controls that were already executed, and ran only the controls the earlier evidence did not establish.

No production source, permanent test, or compiler rebuild was made. The production diff remains 39 insertions and 1 deletion in `ExtensionGroupingBuilder.Build`.

## Regression totals

The implementation totals stay as reported: focused RED 16 failed and 13 passed; focused GREEN 29 passed; Release selection 424 passed, 0 failed, and 11 skipped.

`NullableAnalysisAttributeTests` was not in that selection. The historical grouping-parameter correction ran it as 13 tests. This closeout ran the existing Release assembly with `--no-build`. The test host loaded the candidate compiler `C91773DDC7A87242B132CFA229D57FD99C85185F38C800F05F445C635B3CCB68`. All 13 passed. None of those identities are in the 424.

The consolidated unique total is 437 passed, 0 failed, and 11 skipped. The skips remain ten `WindowsDesktopOnly` optional-argument tests (issue 28046) and `RetargetingTests.Retarget_Events` (issue 79350). Skipped tests are not passes.

## Exact net47

Package `Microsoft.NETFramework.ReferenceAssemblies.net47` 1.0.3, `mscorlib.dll` SHA-256 `D33B4C6F04319D41348244F2506BB787ABE7AFA0E2EE464693082817D4124DE1`. The candidate compiler compiled a multi-family producer. An explicit `vbnext` consumer bound named access, default indexing, omitted and explicit optional arguments, ParamArray expansion, the setter, the nonparameterized property, and `WordCount`, with zero errors.

Explicit 17.13, `default`, and `latest` are effective `VisualBasic17_13`. The same extension-property uses report BC30456, and default indexing reports BC30367. Ordinary `Name` and `WordCount` compile with zero errors. The accepted compiler reports the same diagnostics. This is compilation only. No CLR 4.7 run is claimed.

## Accepted companion C#

The accepted C# compiler `22179E3F834FD1C58EA53F72444F5E4BF1F3454109D4C4C35CA59497E4619D12` and accepted common compiler `5366FD3F871D3481A8204061B4E4D706573EE1DF486C026DDD48BB81B4CF44EA` compiled consumers against the candidate implementation image and the candidate metadata-only image. Selected symbols are the `Item` indexer, the `At` indexer, the required pair, the ParamArray indexer, and `WordCount`. The implementation-image consumer printed `I4:2I4:9AabR1xyP3I1:2Z4:22` on .NET 11.0.0 and exited 0. The metadata-only image was not executed.

## Reflection, determinism, and replacement

On .NET 11.0.0, the exact single-family `Box` fixture still reflects `<G>$8D07098A8288F079` and `<M>$7F93D3209D6E48BB` for both compilers, including an optional Integer default of 7. Multi-family images use separate groupings. Grouping index parameters, grouping accessor parameters, and implementation parameters are distinct: the implementation accessor includes the receiver. Decimal default 1.5 and Date default 2020-01-02 are present. ParamArray is present. Read-write and write-only setters expose the value parameter. This is not universal reflection compatibility.

A zero-family producer emitted twice is byte-identical, and those hashes match the accepted compiler. A mixed module emitted twice is byte-identical on the candidate. Family groupings, markers, default members, and ordinary members are present. Reordered-source tests from the implementation run were not repeated. Reordered source is not required to be byte-identical.

Eight optional-argument and setter replacements, without recompiling consumers, printed `I4:2|I4:9|I1:2S4:3` and exited 0. Consumer hashes were unchanged. Call sites reference `get_Item` and `set_Item`, and the IL supplies 2 for the omitted argument and 9 for the explicit argument.

## Retained candidates

The mixed-case `box.Item("abc")` defect remains separate. It was not corrected.

The Debug assertion `ObsoleteState should be true or false now` remains separate. The preserved raw log shows it in three candidate Debug compilation-reference tests, at `Symbol.ForceCompleteObsoleteAttribute` in `Symbol_Attributes.vb` line 641. The corresponding Release run passed. A dedicated raw log of the unchanged-Build rerun was not preserved, so this closeout does not treat the assertion as proven pre-existing. The root cause is not established. Correction is not authorized. It is not an accepted permanent limitation.

## Acceptance

Formal acceptance remains pending. The candidate is recommended for owner review. The accepted compiler designation is unchanged. Wave 37 was not started.

The owner subsequently accepted this implementation on 2026-11-29 04:42:48 UTC. That acceptance is [`vbnext-extension-property-family-grouping-acceptance.md`](vbnext-extension-property-family-grouping-acceptance.md). The sentences above remain the closeout record.
