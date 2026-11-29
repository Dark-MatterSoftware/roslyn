# VB-039 property-family multi-parameter interoperability

The owner authorized a targeted investigation of the multi-parameter C# CS0021 result recorded by the property-family grouping proof. Permanent architecture approval and production implementation remain deferred. No compiler was rebuilt, and no production source or permanent test was changed. The accepted grouping-parameter correction stays closed. VB-039 stays open.

The proof's historical fixture is `Item(index, Optional column = 2)`, write-only `Sink(index, Optional column = 7)`, and `Spread(ParamArray)`. On the accepted compiler, C# `new Box()[4]` and `new Box()[4, 2]` bind `Item` and print `42`. On Variant A and Variant B, the same expressions are CS0021. That result is reproduced with the preserved companion C# compiler and SDK 11.0.100 `csc`.

The cause is not the parameter count, the optional flag, or ParamArray. A sole optional `Item` still prints `42` for `box[4]`, `42` for `box[4, 2]`, and `43` for `box[4, 3]` on the accepted compiler, Variant A, and Variant B. `Item` plus `Spread` also selects `Item` and prints those values. The failure appears when a second property has the same parameter types. `Item` plus write-only `Sink` is CS0021 for the read and the write, in either declaration order, in one block, in two blocks, and in two modules. Two readable properties with that same signature are also CS0021. Visual Basic already reports the pair as BC30521, with both properties "not most specific." Native C# rejects the pair at the declaration with CS0111.

C# reports the failed extension-indexer overload resolution as CS0021. `TryBindExtensionIndexerCandidates` in `Binder_Expressions.cs` discards the resolution result when it does not succeed, and `BadIndexerExpression` then emits `ERR_BadIndexLHS`. The public semantic model therefore has no symbol and no candidates. That empty candidate list does not show that the internal set was empty. Both properties are imported, both are `IsIndexer`, and each one binds when it is compiled alone.

Variant B is now the authorized production architecture inside `ExtensionGroupingBuilder.Build`. The implementation record is [vbnext-extension-property-family-grouping-implementation.md](vbnext-extension-property-family-grouping-implementation.md). Formal acceptance is pending. The text above is the investigation record and was not rewritten. Experimental compiler hashes identify the preserved artifacts only. A production compiler is not required to match them.

`GetDefaultMembers` on .NET 11.0.0 returns `Item` for a single-family grouping and one named member for each separated grouping. Optional `column` is `IsOptional` and `HasDefaultValue`, with default `2`. This is not a universal reflection claim.

The mixed-case `Item`/`ITEM` consumer throws `InvalidCastException` on the accepted compiler and on Variant B. Named `box.Item("abc")` binds the Integer overload and the call-site IL contains `ToInteger`. Default `box("abc")` binds `ITEM` and prints `abc`. The consistent-case control prints `40|abc|40|abc`. This remains an open binding candidate. It is not an accepted limitation, and it was not corrected.

The evidence is `D:\Development\VBNext\Evidence\LanguageCompletion\ExtensionPropertyFamilyMultiParameterInvestigation`. The canonical mission object is unchanged.
