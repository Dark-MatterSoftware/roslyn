# Vb.Next phases and slices

**Vb.Next** is an independent community effort. It is not affiliated with, endorsed by, or supported by Microsoft. This note slices the backlog in [vbnext-missing-features.md](vbnext-missing-features.md). It does not approve syntax, and it does not implement a language feature.

The approved desktop language implementation is frozen at `d45ed475fb3`. Completed language slices stay closed. Preview 3 is published and P3 is accepted. The record is [vbnext-release-plan.md](vbnext-release-plan.md). IDE-1, including IDE-1a, IDE-1b, and IDE-1c, is formally owner-accepted and closed. That acceptance covers the experimental RoslynDev deployment, project-local compiler selection, and the live editor result that an enabled nullable reference reports `BC42512` for an unguarded use. IDE-2's editor and language-service verification is recorded and is not formally closed. The supported launcher sets a process-scoped `RoslynHive` and restores the caller's previous value. That launcher change is published in `eda58d5e39c` with the guarded RoslynDev deployment script. IDE-2E engineering is owner-accepted; IDE-2 itself is not formally accepted. IDE-2F (`d1d4e86f75b`) made the Visual Basic public conversion and lookup entry points accept the public nullable type projections returned by `GetTypeInfo`: expression-selection Extract Method no longer throws in nullable-enabled projects, and member completion on a projected receiver is no longer empty. IDE-2G is owner-accepted and closed. IDE-2I (`236d2053a9f`) gives a tuple literal's natural type the declared annotation of each local or parameter element, as [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md) records, so an extracted tuple literal with a nullable reference element now keeps `?` in its return type; flow-state refinement of tuple elements stays deferred. VB.Next 1.0 is the planned product release and 18.0 the proposed community language generation; `vbnext` stays the opt-in and `default` and `latest` stay `17.13` ([vbnext-versioning-policy.md](vbnext-versioning-policy.md)). Preview 3 has a known issue, [issue #1](https://github.com/Dark-MatterSoftware/roslyn/issues/1): with `vbnext` and nullable warnings enabled, its compiler can overflow the stack on an explicit instance constructor with an instance `As New` initializer. That includes the generated `My` namespace (`MyType` other than Empty) and ordinary code in SDK-style projects. IDE-2H (`ba022a13f21`) corrects it on `vbnext/main`; the correction is not in a published build. A corrective Preview 4 is planned and not constructed. On December 1, 2026, the owner formally accepted IDE-2H and IDE-2I. The owner also accepted the Visual Basic 17.13 tuple naming that Extract Method writes for a nested result, `As ((Integer, name As String?), Integer)`; the earlier draft `As (Outer As (Integer, String?), Count As Integer)` is not the requirement. IDE-2K.1 (`78a3c1ef0db`) corrects the nullable contracts of the generated `My` namespace, as [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md) records, so Windows Forms `My` no longer reports a `BC42510` without a source location and Web `My` no longer reports `BC42511`. IDE-2K also investigated four compiler observations: a constructor `BC42517` after an instance method call (the WPF case), an intermittent `BC42511` under concurrent compilation, `IncludeNullability` for tuple element annotations, and annotation of a shared tuple definition. Each is a demonstrated defect. On December 2, 2026, the owner accepted and closed IDE-2K.1, accepted the WPF `BC42517` as the approved LC-1F.4 conservative constructor-analysis limitation with documented workarounds, reopened residual risk C, and selected Preview 4 scope Option C: correct the tuple ownership, tuple `IncludeNullability`, and concurrency defects before a corrective Preview 4 is constructed. IDE-2L.1 (`ef570d46222`) keeps identity tuple annotations on the tuple that owns them, and IDE-2L.2 (`ba37e930b3e`) makes `IncludeNullability` compare tuple element annotations, as [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md) records. The concurrent `BC42511` has an established cause and a proposed correction; it is not corrected, and the correction awaits owner review. On December 2, 2026, the owner formally accepted IDE-2L.1 (`ef570d46222`) and IDE-2L.2 (`ba37e930b3e`) within their bounded scopes and accepted the established K.3 root cause. IDE-2M then corrected the concurrency defects (`45eac038e04`, `7f703323e5a`, `7ae85ad8998`) and the tuple substitution gap (`793160ad321`), as [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md) records; residual risk C is technically corrected and owner closure is pending, and annotation of a shared generic definition awaits an owner decision. On December 2, 2026, by IDE-2N, the owner formally accepted those corrections, closed residual risk C within its demonstrated scope, and required the shared generic definition defect to be corrected before Preview 4; that correction and the IDE-2M.1b proof cost remain open. IDE-2N.3 (`a186bc52b06`) keeps an interrupted nullable body proof out of the shared proof cache. On December 2, 2026, by IDE-2O, the owner formally accepted IDE-2N.3 and authorized the remaining corrections. IDE-2O.1 (`a08832fda4a`) gives annotated identity uses of a generic name their own per-use owners, so the shared generic definition is no longer written. IDE-2O.2 (`292e6e22007`) computes nullable body proofs per call-graph component to a fixed point without recursion along call chains, which corrects the proof recursion stack overflow and the IDE-2M.1b proof cost for the measured rings. IDE-2O.3 (`e4556fc8d49`, `ca3acc62db6`) makes `?` an annotation in array-creation element types, object-creation type arguments, and `CType`, `DirectCast` and `TryCast` targets. Owner acceptance of IDE-2O is pending. The published Preview 3 compiler has the proof recursion depth defect, and a proposed known-issue addition awaits owner review. The record is the IDE-2O section of [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md). On December 2, 2026, by IDE-2P, the owner formally accepted IDE-2O.1 through IDE-2O.6 within their stated scopes and closed IDE-2M.3, the IDE-2M.1b performance obligation and the deep body-proof stack overflow within their demonstrated scopes. IDE-2P generates nullable array types in Extract Method (`7d60a7b7e1f`), makes a successful array creation `NotNull` (`34a713562cb`), keeps the top-level `?` of generated array parameters (`7d60a7b7e1f`), and parses `?` on an array type before a declaration initializer (`16fa79ff2a0`). The Preview 3 known-issue notice for the proof recursion stack overflow is published. The record is the IDE-2P section of [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md). On December 2, 2026, by t455u, the owner formally accepted the IDE-2P corrections and the owner-supervised Visual Studio session (12 of 12 stages passed within their documented evidence scope) and closed IDE-2 within its approved scope. This supersedes the earlier statements that IDE-2 remains open. The five preserved limitations and every earlier accepted limitation stay in force. The next authorized planning boundary is Preview 4 corrective release preparation, subject to a separate owner authorization; Preview 4 is not constructed, packaged or published, and IDE-3 is not started. The record is the IDE-2 formal closure section of [vbnext-vb030-syntax.md](vbnext-vb030-syntax.md#ide-2-formal-closure-t455u). Preview 4 is not constructed. IDE-2 remains open. The published Preview 3 package still needs a compiler response file to forward a property-only `Nullable` setting on an ordinary SDK build. Preview 3 is a compiler distribution version. P5 is accepted from clean-machine run `20261201-055836`. It does not reopen VB-030, VB-039, VB-107, VB-117, or VB-187. IDE-3B is formally closed (December 8, 2026, t470u), with the owner reporting 10 of 10 live smoke items passing on the deployment from `6a96c712443`. IDE-3C is authorized as an assessment only. On December 10, 2026 (t496u), the owner formally accepted IDE-3C-H3 on the stable Visual Studio 18.13 host and closed the H1–H3 Stable host work; the VB response-file directory reference search difference is an accepted pre-existing design-time limitation (classification A), not fixed. IDE-3C remains open and assessment-only, and IDE-3C Phase B is the next authorized assessment candidate. The record is [vbnext-agent-handoff.md](vbnext-agent-handoff.md). On December 22, 2026 (t578u), the owner formally accepted IDE-3C G-1 overall as closed with qualifications; PKG-1 remains unverified and is carried forward to IDE-3C for final disposition, and the loaded-provenance limitations are accepted as permanent historical qualifications. IDE-3C remains open. Preview 4 remains the current preview release, and Preview 5 remains blocked. On December 22, 2026 (t580u), the owner formally accepted MI-1-IDE as closed with qualifications within its established scope (17 fresh test executions, 4,895 passed, 0 failed, 54 not run, fresh build provenance for 30 assemblies, malformed-metadata assessment with 12 of 12 supplemental tests passing, retaining c10 as a runtime-unverified branch coverage qualification and preserving F17-E1/O-2). IDE-3C remains open; PKG-1 remains unverified and carried forward to IDE-3C for final disposition; Preview 4 remains the current preview release, and Preview 5 remains blocked. On December 22, 2026 (t581u), the owner formally accepted IDE-3C overall as closed with qualifications within its approved engineering and verification scope. Final IDE-3C dispositions: PKG-1 (FormsPreviewerPackage) is accepted as an unverified IDE-3C qualification and is not classified as verified; F56-B1 is accepted as a historical static-scan qualification, preserving the limitation involving the December 10 merged devenv.exe.config, and verification of the current merged configuration is not claimed; F52-R1 is accepted as an offline extension-registration verification qualification, preserving the distinction between inferred registration and independently verified registration; F30-K1 is carried forward as a mandatory IDE-4 deliverable, and rollback is not represented as currently executable or verified; O-4/O-5 remain separate outstanding documentation obligations outside IDE-3C closure. G-1 overall and MI-1-IDE remain closed with qualifications. Finding 1 and API-1 remain Preview 5 blockers. F57-P1 remains unsatisfied. Preview 4 remains the current preview release, and Preview 5 remains blocked.

A **phase** is a stretch of the implementation order that ends in a usable compiler increment. A **slice** is one change inside a phase: compiler tests for that behavior, gated by the experimental language version, with no IDE work required to call the slice done. IDE support is a follow-up slice and does not block the compiler slice. A done slice is not a finished feature: the completion statuses, from design accepted to documented and released, are in [vbnext-mission.md](vbnext-mission.md#completion-status), and the principles that a phase's design follows are there too.

`default` and `latest` stay on `17.13` until a later, explicit decision says otherwise. Every slice after 0b is rejected on `17.13`.

Phase 84a reads properties and static methods of generic blocks. Operators of those blocks are phase 92. Generic static members of generic blocks are accepted with VB-117. Visual Basic still has no generic `Extension(Of T)` declaration.

While a slice is in progress, its local test is the Visual Basic project under `src/Compilers/VisualBasic/Test/` that owns the layer just changed. A slice is done when the seven Visual Basic suites pass: Syntax, Semantic, Symbol, and Emit under `src/Compilers/VisualBasic/Test/`, and the Visual Basic Features, EditorFeatures, and Workspaces tests.

## Phase map

| Phase | Rows | Outcome when the phase ends |
| --- | --- | --- |
| 0. Gate | 1 | An opt-in version exists. `default` and `latest` are unchanged. |
| 1. Prove the gate | 2–6 | Five small features use that version. No new statement form. |
| 2. Shorthand | 7–12 | Target typing, `Using`, and assignment sugar parse and bind. |
| 3. Construction | 13–17 | Init-only, required, generic attributes, readonly structures, `nint`. |
| 4. Index and text | 18–21 | Ranges, covariant returns, raw strings, UTF-8 strings. |
| 5. Matching | 22–23 | Deconstruction, then a first `Select Case` pattern slice. |
| 6. Type shape | 24–26 | Partial members and primary constructors. |
| 7. Collections and memory | 27–30 | Collection expressions, ref returns, ref structs, collection `ParamArray`. |
| 8. Records | 31 | Record classes, then `With` copies, then record structs. |
| 9. Interfaces | 32–34 | Default interface methods, extension blocks, static abstract members. |
| 10. Nullability | 35 | Annotations, then flow, then metadata. |
| 11. List patterns | VB-004, after phase 7 | `Case Is { }` matches an array, then a list. |
| 12. TypeOf lists | VB-054, pulled in from wave 4 | `TypeOf value Is {T1, T2}` matches any listed type. |
| 13. GUID literals | VB-052, pulled in from wave 4 | `&G{...}` is a `System.Guid` value. |
| 14. For Each index | VB-055, pulled in from wave 4 | `For Each item With index In items` numbers each item. |
| 15. Optional End Namespace | VB-059, pulled in from wave 4 | A namespace may run to the end of the file. |
| 16. With variable | VB-053, pulled in from wave 4 | A `With` block that declares its variable. |
| 17. For Each ByRef | VB-056, pulled in from wave 4 | A loop variable that refers to each array element. |
| 18. Compact members | VB-050, pulled in from wave 4 | A member whose body is one expression. |
| 19. Unchecked arithmetic | VB-057, pulled in from wave 4 | `Unchecked(expression)` wraps integer overflow. |
| 20. Concise lambdas | VB-051, pulled in from wave 4 | A shorter way to write a one-parameter lambda. |
| 21. XML statement blocks | VB-060, pulled in from wave 4 | Statements inside `<%= %>`. |
| 22. Sub chains | VB-058, pulled in from wave 4 | Calling a `Sub` again with new arguments. |
| 23. IDE | All `vbnext` syntax | The Visual Basic editor understands the forms above. |
| 24. Real projects | All `vbnext` syntax | `dotnet build` compiles a project with `LangVersion` `vbnext`, with analyzers on. |
| 25. Runtime interop | VB-064, VB-065, wave 5 | `SyncLock` uses `System.Threading.Lock`, and `$"..."` passes to an interpolated string handler. |
| 26. Asynchronous streams | VB-061, VB-062, VB-063, wave 5 | VB releases `IAsyncDisposable` resources, iterates `IAsyncEnumerable(Of T)`, and authors one. |
| 27. Pattern variables | VB-066, wave 5 | A type pattern names its result for the code it guards. |
| 28. Property backing fields | VB-067, wave 5 | A property with a body stores its value without a declared field. |
| 29. IDE for wave 5 | Phases 25 to 28 | The editor understands the forms above, as phase 23 did for earlier syntax. |
| 30. Configured asynchronous streams | VB-068, wave 6 | `Await Each` and `Async Using` take `WithCancellation` and `ConfigureAwait`. |
| 31. Await in Catch and Finally | VB-069, wave 6 | An `Async` method awaits in `Catch` and `Finally`. |
| 32. Task-like returns | VB-070, wave 6 | An `Async Function` returns `ValueTask`, `ValueTask(Of T)`, or a type with a method builder. |
| 33. Async lambdas and guards | VB-071, VB-072, wave 6 | Design notes for async iterator lambdas and for a type test that guards the rest of a block, then the locked forms. |
| 34. IDE for wave 6 | Phases 30 to 33 | The editor understands any syntax that phase 33 locks. |
| 35. Read-only references | VB-073, wave 7 | Code reads `ReadOnlySpan(Of T)` elements and other `ref readonly` returns. |
| 36. Using on ref structures | VB-074, wave 7 | `Using` releases a ref structure through its `Dispose`. |
| 37. Ref structures in async code | VB-075, wave 7 | `Async` and `Iterator` methods declare span locals that do not cross `Await` or `Yield`. |
| 38. Lambda parameter attributes | VB-076, wave 7 | A lambda parameter carries attributes, including `EnumeratorCancellation`. |
| 39. Deconstructing loops | VB-077, wave 7 | A design note for deconstruction in `For Each`, then the locked form. |
| 40. IDE for wave 7 | Phases 35 to 39 | The editor understands any syntax that phase 39 locks. |
| 41. Shared abstract implementations | VB-078, wave 8 | A type that implements `Shared MustOverride` members, or `IParsable(Of T)`, loads and runs on .NET. |
| 42. Shared abstract access | VB-079, VB-083, wave 8 | `T.Zero` and `T.CreateChecked(x)` read and call shared abstract and shared virtual members through a type parameter, and `value.ToString()` works on such a type parameter. |
| 43. Generic math operators | VB-080, wave 8 | `a + b` and `a > b` bind to the shared abstract operators of a type parameter's constraints. |
| 44. Writing through references | VB-081, wave 8 | `AsSpan(list)(0) = 5` writes through a `ByRef` return whose receiver is a value. |
| 45. ByRef locals | VB-082, wave 8 | A design note for `ByRef` locals, then the locked form. |
| 46. IDE for wave 8 | Phases 41 to 45 | The editor understands any syntax that phase 45 locks. |
| 47. Shared virtual defaults | VB-084, wave 9 | A type implements an interface without supplying its shared virtual members that have a default body. |
| 48. Shared property implementations | VB-085, wave 9 | A `Shared` property implements a shared abstract property, such as `AdditiveIdentity`. |
| 49. Operator implementations | VB-086, wave 9 | A design note for implementing interface operators, then the locked form. |
| 50. Ref fields | VB-087, wave 9 | A design note for ref fields in a `ByRef Structure`, then the locked form. |
| 51. Inline arrays | VB-088, wave 9 | Code indexes, slices, and iterates an `<InlineArray>` structure. |
| 52. IDE for wave 9 | Phases 47 to 51 | The editor understands any syntax that phases 49 and 50 lock. |
| 53. `AddressOf` through type parameters | VB-089, wave 10 | `AddressOf T.Parse` makes a delegate to a shared abstract or virtual member. |
| 54. Inline array values | VB-090, wave 10 | Code reads and iterates the elements of an inline array that is a value, such as a function result. |
| 55. Ref fields from metadata | VB-091, wave 10 | Code reads and writes `ref` and `ref readonly` fields declared in C#. |
| 56. `ByRef` local lifetime | VB-092, wave 10 | A design note extends the slice 50a rules to `ByRef` locals, then the check. |
| 57. Returning ref field structures | VB-093, wave 10 | A design note for returning a structure that holds a ref field, then the locked rules. |
| 58. IDE for wave 10 | Phases 53 to 57 | The editor understands any syntax that phases 56 and 57 lock. |
| 59. `NameOf` unbound generics | VB-095, wave 11 | `NameOf(List(Of))` is `"List"`. |
| 60. Shared virtual interface members | VB-096, wave 11 | A design note for declaring them, then the locked form. |
| 61. `ByRef ReadOnly` functions | VB-097, wave 11 | A design note for declaring `ref readonly` returns, then the locked form. |
| 62. `ByRef ReadOnly` parameters | VB-098, wave 11 | A design note for declaring `ref readonly` parameters, then the locked form. |
| 63. IDE for wave 11 | Phases 59 to 62 | The editor understands any syntax that phases 60 to 62 lock. |
| 64. `in` parameters from metadata | VB-099, wave 12 | Code calls, overrides, and implements C# members with `in` parameters. |
| 65. Qualified `NameOf` unbound generics | VB-101, wave 12 | `NameOf(System.Collections.Generic.List(Of))` is `"List"`. |
| 66. Lambdas for `ByRef ReadOnly` delegates | VB-100, wave 12 | A lambda converts to a delegate with `ByRef ReadOnly` parameters. |
| 67. `ByRef ReadOnly` operator operands | VB-103, wave 12 | An operator takes `ByRef ReadOnly` operands. |
| 68. Shared interface properties | VB-102, wave 12 | A VB interface declares shared abstract and shared virtual properties. |
| 69. Interface operators | VB-104, wave 12 | A design note for declaring operators in an interface, then the locked form. |
| 70. Read-only structure members | VB-105, wave 12 | A design note for read-only structure members, then the locked form. |
| 71. IDE for wave 12 | Phases 64 to 70 | The editor understands any syntax that phases 69 and 70 lock. |
| 72. Calling `params` collections | VB-106, wave 13 | Code calls C# `params ReadOnlySpan(Of T)` and other `params` collection methods with separate arguments. |
| 73. `NameOf` unbound generic members | VB-113, wave 13 | `NameOf(List(Of).Count)` is `"Count"`. |
| 74. `ByRef ReadOnly` conversions and lifting | VB-112, wave 13 | Conversions, `IsTrue`, and `IsFalse` take `ByRef ReadOnly` operands, and such operators lift to `Nullable`. |
| 75. Instance interface properties | VB-109, wave 13 | An interface declares instance properties with a default body. |
| 76. Shared non-virtual interface members | VB-110, wave 13 | An interface declares `Shared` members with a body that are not virtual. |
| 77. Generic attributes | VB-108, wave 13 | Code applies and declares attributes with type parameters. |
| 78. C# 14 extension members | VB-107, wave 13 | Code reads C# 14 extension properties and static extension members. |
| 79. Interface conversion operators | VB-111, wave 13 | A design note for conversion operators in interfaces and conversions through type parameters, then the locked form. |
| 80. IDE for wave 13 | Phases 72 to 79 | The editor understands any syntax that phase 79 locks, and shows the wave 13 forms. |
| 81. Other `params` collections | VB-114, wave 14 | Code calls C# `params` collections of the other types C# 13 allows, and VB's own `ParamArray` takes them. |
| 82. Compound assignment operators | VB-115, wave 14 | `c += 5` calls the instance `+=` operator that C# 14 declares. |
| 83. Extension operators | VB-116, wave 14 | Code uses the operators that C# 14 extension blocks declare. |
| 84. Generic extension blocks | VB-117, wave 14 | Code reads the members of generic C# 14 extension blocks. |
| 85. Ref structures for interface constraints | VB-118, wave 14 | A `ByRef Structure` that implements an interface is a type argument where C# 13 allows ref structures. |
| 86. `allows ref struct` type parameters | VB-119, wave 14 | Type parameters take ref structures, with the form slice 7m already declares. |
| 87. IDE for wave 14 | Phases 81 to 86 | The editor understands any syntax that phase 86 locks, and shows the wave 14 forms. |
| 88. Interface member accessibility | VB-120, wave 15 | Interface members with a body may be `Private`, `Friend`, or `Protected`. |
| 89. Shared interface fields and constructors | VB-121, wave 15 | An interface declares `Shared` fields and a `Shared Sub New`. |
| 90. Interface custom events | VB-122, wave 15 | An interface declares a `Custom Event` with default accessors. |
| 91. Lambda optional and ParamArray parameters | VB-123, wave 15 | Lambda parameters may be `Optional` with a default value, or `ParamArray`. |
| 92. Generic extension operators | VB-124, wave 15 | Code uses the operators of generic C# 14 extension blocks. |
| 93. Tuple type aliases | VB-125, wave 15 | An `Imports` alias names a tuple type. |
| 94. IDE for wave 15 | Phases 88 to 93 | The editor shows the wave 15 forms. |
| 95. Aliases for predefined and array types | VB-126, wave 16 | An `Imports` alias names `Integer`, `Integer()`, and other types that are not names. |
| 96. Tuple equality | VB-127, wave 16 | `=` and `<>` compare tuples element by element. |
| 97. `With` on structures | VB-128, wave 16 | `With` copies any structure. |
| 98. `With` on anonymous types | VB-129, wave 16 | `With` copies an anonymous type. |
| 99. Null-conditional compound assignment | VB-130, wave 16 | `b?.Count += 1` assigns when `b` is not `Nothing`. |
| 100. Array literals for collection types | VB-131, wave 16 | An array literal converts to `List(Of T)`, `HashSet(Of T)`, `ImmutableArray(Of T)`, and other collection types. |
| 101. IDE for wave 16 | Phases 95 to 100 | The editor shows the wave 16 forms. |
| 102. Spreads in array literals | VB-133, wave 17 | `{..a, 3}` spreads `a` into a collection, as `(..a, 3)` does. |
| 103. Nullable tuple equality | VB-135, wave 17 | `=` and `<>` compare nullable tuples. |
| 104. Null-conditional nothing-coalescing assignment | VB-134, wave 17 | `box?.Name ?= "x"` assigns when `box` is not `Nothing` and `Name` is. |
| 105. Span receivers for extension methods | VB-136, wave 17 | An array calls extension methods declared on `ReadOnlySpan(Of T)` and `Span(Of T)`. |
| 106. Collection literals as arguments | VB-132, wave 17 | `{1, 2}` and `(1, 2)` pass to collection parameters. |
| 107. IDE for wave 17 | Phases 102 to 106 | The editor shows the wave 17 forms. |
| 108. Spreads into collections without `AddRange` | VB-137, wave 18 | `{..a, 3}` spreads into `HashSet(Of Integer)` and other types with only `Add`. |
| 109. Collection literals as named arguments | VB-139, wave 18 | `values:={2, 3}` passes to a collection parameter. |
| 110. Collection literals in `If` | VB-140, wave 18 | `If(flag, {1}, {2, 3})` builds the target collection. |
| 111. Type inference from collection literal arguments | VB-138, wave 18 | `Generic({1, 2})` infers `T` for a `List(Of T)` parameter. |
| 112. IDE for wave 18 | Phases 108 to 111 | The editor shows the wave 18 forms. |
| 113. Positional parameters of inherited properties | VB-142, wave 19 | A derived positional record reuses the properties it inherits. |
| 114. Record `=` and `<>` | VB-143, wave 19 | Records compare with `=` and `<>`. |
| 115. Equality of records that inherit records | VB-141, wave 19 | Records of different runtime types are not equal, through `EqualityContract`. |
| 116. `AddressOf` without a target type | VB-144, wave 19 | `Dim handler = AddressOf Hello` infers an anonymous delegate type. |
| 117. IDE for wave 19 | Phases 113 to 116 | The editor shows the wave 19 forms. |
| 118. `AddressOf` to `Object` and `[Delegate]` | VB-146, wave 20 | `AddressOf` converts to `Object`, `[Delegate]`, and `MulticastDelegate`. |
| 119. `AddressOf` in `If` and array literals | VB-147, wave 20 | `If` and array literals infer their type from `AddressOf`. |
| 120. Visual Basic records that inherit C# records | VB-148, wave 20 | C# records from metadata are records, so VB records inherit them and `With` copies them. |
| 121. C# records that inherit Visual Basic records | VB-145, wave 20 | VB records declare `PrintMembers`, so C# records inherit them. |
| 122. IDE for wave 20 | Phases 118 to 121 | The editor shows the wave 20 forms. |
| 123. `IEquatable(Of T)` on records | VB-150, wave 21 | Records implement `IEquatable(Of R)`. |
| 124. Unread positional parameters | VB-151, wave 21 | A positional parameter that the record never reads is a warning. |
| 125. Lambda return types from `AddressOf` | VB-149, wave 21 | A lambda that returns `AddressOf` infers its return type. |
| 126. IDE for wave 21 | Phases 123 to 125 | The editor shows the wave 21 forms. |
| 127. Records under a sealed `ToString` | VB-152, wave 22 | A record keeps a sealed base `ToString`. |
| 128. Declared typed `Equals` on records | VB-153, wave 22 | A declared `Equals(other As R)` implements `IEquatable(Of R)`. |
| 129. IDE for wave 22 | Phases 127 and 128 | The editor shows the wave 22 forms. |
| 130. `[Delegate]` and `MulticastDelegate` constraints | VB-154, wave 23 | Type parameters take `[Delegate]` and `MulticastDelegate` constraints. |
| 131. IDE for wave 23 | Phase 130 | The editor shows the wave 23 forms. |
| 132. CoreCLR runs | Compiler tests, wave 24 | The compiler suites pass on CoreCLR. |
| 133. Operation trees and control flow | IOperation, wave 24 | The recent forms have operation trees and control flow graphs. |
| 134. Visual Studio smoke tests | Visual Studio, wave 24 | The sample opens in Visual Studio with quick info, completion, and classification. |
| 135. Operations for `With` on structures and anonymous types | VB-155, wave 25 | `With` on structures and anonymous types is an `IWithOperation`. |
| 136. Deferred syntax proposals | VB-051, wave 25 | VB-051 is reviewed and stays deferred. |
| 137. `NameOf` of parameters in attributes | VB-156, wave 26 | A method's attributes name its parameters with `NameOf`. |
| 138. Index and range on lists and strings | VB-157, wave 26 | `list(^1)` and `s(1..3)` index and slice lists, strings, and types with `Count` or `Length`. |
| 139. IDE for wave 26 | Phases 137 and 138 | The editor shows the wave 26 forms. |
| 140. Index and range values | VB-158, wave 27 | `^1` and `1..3` are values of type `Index` and `Range`. |
| 141. Range on types without an indexer | VB-159, wave 27 | `mem(1..2)` slices a type with `Slice` and no default property. |
| 142. `NameOf` of property parameters in attributes | VB-160, wave 27 | A property's attributes name its parameters with `NameOf`. |
| 143. IDE for wave 27 | Phases 140 to 142 | The editor shows the wave 27 forms. |
| 144. Lifted index and range | VB-161, wave 28 | `^n` and ranges over nullable operands are `Index?` and `Range?`. |
| 145. IDE for wave 28 | Phase 144 | The editor shows the wave 28 forms. |
| 146. Operations for index and range | VB-162, wave 29 | Analyzers see `Hat`, range, and implicit indexer operations. |
| 147. Empty slots in `For Each` deconstruction | VB-164, wave 30 | `For Each (k, ) In pairs` skips the empty slot. |
| 148. Deconstruction into properties, fields, and array elements | VB-165, wave 30 | `(box.Width, cells(1)) = value` assigns each element. |
| 149. Nested deconstruction | VB-166, wave 30 | `Dim ((x, y), label) = value` and `For Each ((x, y), label)` take each level apart. |
| 150. IDE for wave 30 | Phases 147 to 149 | The editor shows the wave 30 forms. |
| 151. `As` clauses in `Dim` deconstruction | VB-167, wave 31 | `Dim (x As Long, y As String) = value` declares each name with its type. |
| 152. IDE for wave 31 | Phase 151 | The editor shows the wave 31 forms. |
| 153. Operations for deconstruction | VB-168, wave 32 | Analyzers see deconstruction as `IDeconstructionAssignmentOperation` and the `For Each` loop variable. |
| 154. Operations for positional patterns | VB-169, wave 32 | Analyzers see positional patterns with constant values as recursive patterns. |
| 155. Cascading BC37251 in interpolated strings | VB-170, wave 32 | An error-typed interpolation reports only its own error. |
| 156. Date literals as `DateOnly` and `TimeOnly` | VB-172, wave 33 | Withdrawn after its semantics were locked, under the language and framework API boundary. |
| 157. `Static` locals in `Async` and `Iterator` methods | VB-173, wave 33 | `Async` and `Iterator` methods declare `Static` locals. |
| 158. Relational tests in positional patterns | VB-171, wave 33 | `Case Is (> 0, "open")` and `Case Is (1 To 9, "draft")`, proposed and approved first. |
| 159. Review of adopted symbolic spellings | VB-174, wave 33 | The four symbolic spellings stay, two flagged for a keyword alternative. |
| 160. IDE for wave 33 | Phases 157 and 158 | The editor shows the wave 33 forms. |

Wave 4 stays off this line. A pulled-in item uses the "fits after" row in the backlog and becomes one extra slice in that phase.

## Phase 0 — Gate

| Slice | Work | Done when |
| --- | --- | --- |
| 0a | Design note. Trace `Feature.UnmanagedConstraint` from `ParserFeature.vb` through `VisualBasicParseOptions`, `/langversion` in `VisualBasicCommandLineParser.vb`, the `ERRID`, and an existing command-line test. | The note names the experimental version spelling and lists every file a new version touches. No code change. |
| 0b | Add the version value. Parse it from `/langversion`. Map `default` and `latest` to `VisualBasic17_13` still. | A command-line test accepts the new spelling and rejects it as `latest`. No syntax is enabled yet. The spelling chosen in [vbnext-language-version.md](vbnext-language-version.md) is `vbnext` (`LanguageVersion.VbNext = 9999`). |

## Phase 1 — Prove the gate

Each row is already one slice. Land them in order. Each one is the pattern the next copies.

| Slice | Id | Done when |
| --- | --- | --- |
| 1a | VB-008 `Enum` constraint | Done. `As {Structure, Enum}` and `As Enum` are legal on `vbnext`. The same syntax reports BC36716 on `17.13`. |
| 1b | VB-009 async entry point | Done. `Async Function Main() As Task` and `As Task(Of Integer)` compile on `vbnext` and the process waits for them. `Async Sub Main` still reports `ERR_AsyncSubMain`, including on `17.13`. |
| 1c | VB-012 Module initializers | Done. A `Shared` parameterless `Sub` marked `<ModuleInitializer>` runs before `Main` on `vbnext`. The same attribute still reports BC42381 on `17.13` and does not run. |
| 1d | VB-013 `SkipLocalsInit` | Done. On `vbnext`, the attribute on a method, property, type, nested type, or module omits `.locals init`. Visual Basic 17.13 still reports BC42381 and keeps local initialization. |
| 1e | VB-022 `UnmanagedCallersOnly` | Done. On `vbnext`, a Shared ordinary method may be marked `<UnmanagedCallersOnly>`, including a `CallConv` calling convention. Managed code cannot call it, and it cannot be `Main` or a module initializer. Visual Basic 17.13 still reports BC37316. |

## Phase 2 — Shorthand

| Slice | Id | Done when |
| --- | --- | --- |
| 2a | VB-001 | Done. `Dim p As Point = New(1, 2)` binds on `vbnext` and calls the matching constructor. Visual Basic 17.13 still parses that form as a tuple type. |
| 2b | VB-001 | Done. On `vbnext`, `New(arguments)` takes its type from an assignment, a `Return`, or an argument. |
| 2c | VB-007 | Done. On `vbnext`, `Default` in a local `As` clause, an assignment, a `Return`, or an argument is the default of that type. Visual Basic 17.13 still reports an expected-expression error. |
| 2d | VB-010 | Done. On `vbnext`, `x ?= y` assigns `y` when `x` is `Nothing` and leaves `x` unchanged otherwise. It lowers to `x = If(x, y)`. Visual Basic 17.13 reports BC36716. |
| 2e | VB-023 | Done. On `vbnext`, a `Using` with no `End Using` disposes at the end of the enclosing block. An explicit `End Using` still releases the resource there. Visual Basic 17.13 still expects `End Using`. |
| 2f | VB-025 | Done. On `vbnext`, `$"..."` is a constant when every hole is a string constant and no hole has an alignment or format. A number hole stays non-constant. Visual Basic 17.13 still requires a constant expression. |
| 2g | VB-024 | Done. On `vbnext`, `receiver?.Member = value` assigns only when the receiver is not `Nothing`, and the right-hand side runs only then. Visual Basic 17.13 still requires an assignable left side. |

2d uses `?=`. The backlog did not lock the spelling.

## Phase 3 — Construction

| Slice | Id | Done when |
| --- | --- | --- |
| 3a | VB-002 | Done. On `vbnext`, `Public InitOnly Property Name As String` is an auto-property whose setter is init-only, and a constructor can assign it. Visual Basic 17.13 reports BC36716. |
| 3b | VB-002 | Done. On `vbnext`, assigning an `InitOnly` property outside a constructor or object initializer is an error. An interface can declare one, and an implementing property must use an init-only setter. |
| 3c | VB-011 | Done. On `vbnext`, `Public Required Property Name As String` must be set in an object initializer. A constructor assignment does not count. Visual Basic 17.13 reports BC36716. |
| 3d | VB-011 | Done. On `vbnext`, `<SetsRequiredMembers>` on a constructor lets callers skip the object initializer. Visual Basic 17.13 reports BC42381 and still requires the initializer. |
| 3e | VB-014 | Done. On `vbnext`, an attribute class may be generic, and a use site may pass type arguments, as in `<Info(Of String)>`. Visual Basic 17.13 still rejects both. |
| 3f | VB-018 | Done. On `vbnext`, `ReadOnly Structure Point` is a readonly structure. Instance fields must be ReadOnly, auto-implemented instance properties must be ReadOnly, and field-like instance events are errors. Visual Basic 17.13 reports that ReadOnly is not valid on a Structure. |
| 3g | VB-020 | Done. On `vbnext`, `nint` is `System.IntPtr` and `nuint` is `System.UIntPtr`. `Integer` and `Long` convert with `nint`, and `UInteger` and `ULong` convert with `nuint`, through the conversions those types already have. Visual Basic 17.13 reports an undefined type. A type already named `nint` still wins. |

## Phase 4 — Index and text

| Slice | Id | Done when |
| --- | --- | --- |
| 4a | VB-006 | Done. On `vbnext`, `items(^1)` is the last element of an array and `items(^2)` is the second to last. A receiver with side effects is evaluated once. `^` between two operands is still exponentiation. Visual Basic 17.13 reports an expected-expression error. Using `^n` other than as an array index is an error. |
| 4b | VB-006 | Done. On `vbnext`, `items(1..4)` is a slice of a one-dimensional array. The start is inclusive and the end is exclusive. Either side may be omitted, and either side may be an index from the end. A receiver with side effects is evaluated once. Visual Basic 17.13 still reports an expected-identifier error. Using a range other than to slice a one-dimensional array is an error. `Span` slicing stays in phase 7. |
| 4c | VB-017 | Done. On `vbnext`, an override may narrow a class return type when the return converts by a widening reference conversion and the runtime supports covariant returns. The emitted method keeps the narrower return, a new slot, a method implementation of the base method, and `PreserveBaseOverridesAttribute`. Visual Basic 17.13 still reports that the methods differ by their return types. A runtime without that support does the same. |
| 4d | VB-033 | Done. On `vbnext`, `r"""text"""` is a string. Quotes inside it are characters, and a multi-line raw string drops the whitespace that precedes the closing quotes. `{name}` stays text. `"""hello"""` is still a normal string whose value contains a quote. Visual Basic 17.13 still treats `r` as a name. |
| 4e | VB-033 | Done. On `vbnext`, `$r"""Hello {name}"""` is an interpolated raw string. A single `{` starts a hole, `{{` is a literal brace, and quotes inside the text are characters. A multi-line form drops the whitespace that precedes the closing quotes. Visual Basic 17.13 still reports an illegal `$`. |
| 4f | VB-034 | Done. On `vbnext`, `"hi"u8` is a `Byte()` of the UTF-8 bytes, with no byte-order mark. A raw string takes the same suffix. Visual Basic 17.13 still reports an expected end of statement on `u8`. The `ReadOnlySpan(Of Byte)` form waits for phase 7. |

## Phase 5 — Matching

Deconstruction finishes before pattern matching. Records in phase 8 use both.

| Slice | Id | Done when |
| --- | --- | --- |
| 5a | VB-005 | Done. On `vbnext`, `Dim (x, y) = point` declares locals from a tuple. The tuple is evaluated once, and each name takes the element in that position. A value that is not a tuple of the same length is an error. The form infers each type, so under `Option Infer Off` it reports BC37388, and code declares the variables with `As` clauses and assigns them with `(x, y) = point`. Visual Basic 17.13 still treats the parentheses as array bounds. |
| 5b | VB-005 | Done. On `vbnext`, `(x, y) = point` assigns each element into an existing variable. The tuple is evaluated once. A value that is not a tuple of the same length is an error. Visual Basic 17.13 still reports a syntax error on `(`. |
| 5c | VB-005 | Done. On `vbnext`, `Dim (x, , z) = point` and `(x, , z) = point` skip the empty slot. The empty slot still counts toward the tuple length, and the tuple is evaluated once. Visual Basic 17.13 still treats the parentheses as array bounds or a syntax error. |
| 5d | VB-005 | Done. On `vbnext`, a type that is not a tuple is deconstructed by an accessible method named `Deconstruct` whose `ByRef` parameters match the slots. An extension method is used when the type has no instance method of that name. The value is evaluated once, and an empty slot is still passed to the method. A value that is neither a tuple of that length nor a match for `Deconstruct` is an error. |
| 5e | VB-004 | Done. On `vbnext`, `Case Is TypeOf Integer AndAlso Is > 0` matches when the Select expression has that type and passes the relational test. The relational test compares the value as the tested type, so it compiles under `Option Strict On`. `Case Is TypeOf String` is the type test alone. The Select expression is evaluated once. Visual Basic 17.13 still reports an expected relational operator. |
| 5f | VB-004 | Done. On `vbnext`, `Case Is TypeOf Customer AndAlso .Balance Is > 0 AndAlso .Name = "A"` reads those members after the type test. The Select expression is evaluated once. |
| 5g | VB-004 | Done. On `vbnext`, `Case Is (1, 2)` compares tuple elements, and `Case Is TypeOf Point(1, 2)` compares the `ByRef` results of `Deconstruct`. The Select expression is evaluated once. |
| 5h | VB-004 | Done. On `vbnext`, `Dim label = Select Case order` followed by `Case` arms and `End Select` produces the matching arm. The Select expression is evaluated once. `Case Else` supplies the value when nothing earlier matches. Visual Basic 17.13 still reports an expected expression, and the following `Case` and `End Select` lines stay outside a Select statement. List patterns wait until phase 7. |

5e through 5h use the spelling locked in `docs/vbnext-vb004-syntax.md`. 6e through 6g use the spelling locked in `docs/vbnext-vb032-syntax.md`. 7a through 7c use the spelling locked in `docs/vbnext-vb035-syntax.md`.

## Phase 6 — Type shape

| Slice | Id | Done when |
| --- | --- | --- |
| 6a | VB-015 | Done. On `vbnext`, `Partial Property Label As String` is the defining declaration, and a second `Partial Property Label As String` with `Get` and `Set` is the implementing declaration. The declarations must have the same type and modifiers, and the implementing declaration supplies the accessors. Visual Basic 17.13 still reports that a property cannot be declared `Partial`. |
| 6b | VB-015 | Done. On `vbnext`, the `Get` and `Set` of a partial property may be declared on different parts. The parts must have the same type and modifiers. A read-write property still needs both accessors once the parts are combined. |
| 6c | VB-016 | Done. On `vbnext`, `Partial Event Click As Action` is the defining declaration, and `Partial Custom Event Click As Action` with `AddHandler`, `RemoveHandler`, and `RaiseEvent` is the implementing declaration. The declarations must have the same type and modifiers. Visual Basic 17.13 still reports that an event cannot be declared `Partial`. |
| 6d | VB-016 | Done. On `vbnext`, `Partial Sub New()` is the defining declaration and must be empty. A second `Sub New` with the same parameters supplies the body. The declarations must have the same modifiers. Visual Basic 17.13 still reports that a constructor cannot be declared `Partial`. |
| 6e | VB-032 | Done. On `vbnext`, a class parameter list is a constructor, and an instance field or auto-property initializer may name those parameters. The constructor argument is evaluated once. A shared initializer cannot use the parameter, and the parameter is not a property. Visual Basic 17.13 still rejects the list. |
| 6f | VB-032 | Done. On `vbnext`, `Inherits Base(arguments)` passes those arguments to the base constructor, and the arguments may name primary constructor parameters. `Inherits Base` with no argument list stays the existing form. An explicit constructor may chain to the primary constructor with `Me.New`. Visual Basic 17.13 still treats the argument list as a generic type. |
| 6g | VB-032 | Done. On `vbnext`, a structure parameter list is a constructor, and an instance field or auto-property initializer may name those parameters. The parameterless constructor remains and zeroes the structure. A shared initializer cannot use the parameter, and the parameter is not a property. Visual Basic 17.13 still rejects the list. |

On November 29, 2026, the owner approved partial default properties within VB-015. This uses the existing `Partial`, `Default`, and `Property` modifiers. On `vbnext`, `Partial Default Property Item(index As Integer) As Integer` is the defining declaration, and a second declaration with `Get` and `Set` is the implementing declaration. `Default` must match, along with the existing type, parameter, and modifier rules. Visual Basic 17.13, `default`, and `latest` keep the previous diagnostics, including BC30025. Slices 6a and 6b remain the scalar partial-property contract. This extension does not by itself formally close VB-015. The closeout is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-CSHARP13-CSHARP14-CLOSEOUT-REPORT.md`. The later acceptance formally closes VB-015 within slices 6a, 6b, and this default-property extension. The record is `D:\Development\VBNext\Evidence\LanguageCompletion\VBNEXT-VB015-CONSOLIDATED-FINAL-ACCEPTANCE-REPORT.md`.

## Phase 7 — Collections and memory

| Slice | Id | Done when |
| --- | --- | --- |
| 7a | VB-035 | Done. On `vbnext`, `(1, 2, 3)` builds an array when the target type is an array. `(1, 2)` with no target type stays a tuple. `()` is an empty array when the target type is an array. Square brackets stay escaped identifiers. Visual Basic 17.13 still treats the parentheses as a tuple. |
| 7b | VB-035 | Done. On `vbnext`, `(1, 2, 3)` creates a type that already accepts a collection initializer and adds each element. `()` creates an empty instance. A parenthesized value that already converts to that type stays that value. Visual Basic 17.13 still treats the parentheses as a tuple. |
| 7c | VB-035 | Done. On `vbnext`, `.. items` inside the parentheses copies an array or a list through `AddRange`. An array target is that list converted with `ToArray`. A parenthesized range stays a range. Visual Basic 17.13 still rejects the range. |
| 7d | VB-026 | Done. On `vbnext`, `ParamArray values As List(Of T)` and `ParamArray values As IEnumerable(Of T)` accept an expanded argument list. One argument that already converts to the parameter type is passed as that value. Visual Basic 17.13 still requires an array. |
| 7e | VB-019 | Done. On `vbnext`, `ByRef Function First(items As Integer()) As Integer` returns an assignable value. `Return items(0)` returns that element, and `First(items) = 9` writes through the returned address. Visual Basic 17.13 still rejects `ByRef` before `Function`. |
| 7f | VB-019 | Done. On `vbnext`, `ByRef ReadOnly Property First As Integer` returns an assignable value. `Return items(0)` returns that element, and `First = 9` writes through the returned address. A `ByRef ReadOnly` auto-property returns its backing field. Visual Basic 17.13 still rejects `ByRef` before `Property`. |
| 7g | VB-037 | Done. On `vbnext`, `ByRef Structure Buffer` is a ref-like structure. It can be a local and a field of another ByRef structure. It cannot be boxed, stored as a field of a class, or lifted into an iterator, an async method, or a lambda. Visual Basic 17.13 still rejects `ByRef` before `Structure`. |
| 7h | VB-037 | Done. On `vbnext`, `Span(Of T)` is a ref-like type. A local of that type is legal and can be emitted. It cannot be boxed or stored as a field of a class. A method that a ref-like type overrides, such as `ToString` on `ReadOnlySpan(Of Char)` or on a `ByRef Structure`, calls the override; before a fix found in wave 7, overload resolution reported BC30521 there, because the override and `ValueType.ToString` could not shadow by receiver type. Visual Basic 17.13 still reports that the type is obsolete. |
| 7i | VB-006 | Done. On `vbnext`, `values(^1)` and `values(1..4)` index and slice a `Span(Of T)` or `ReadOnlySpan(Of T)`. The start is inclusive and the end is exclusive. `values(^1) = 9` writes through the span indexer. |
| 7j | VB-034 | Done. On `vbnext`, `"hi"u8` has type `ReadOnlySpan(Of Byte)` when that type is available. The value is the UTF-8 bytes, with no byte-order mark. When that type is not available, the literal stays a `Byte()`. |
| 7k | VB-035 | Done. On `vbnext`, `(1, 2, 3)` creates a `Span(Of Integer)` when that is the target, and `(1, ..items)` copies the spread into a `ReadOnlySpan(Of Integer)`. The elements are stored in an array and passed to the span constructor. |
| 7l | VB-026 | Done. On `vbnext`, `ParamArray values As Span(Of Integer)` accepts an expanded argument list. The arguments are stored in an array and passed to the span constructor. |
| 7m | VB-037 | Done. On `vbnext`, `Sub Use(Of T As ByRef)(value As T)` allows a ByRef structure or `Span(Of T)` as the type argument. Without `ByRef`, that type argument is rejected. A type parameter with this constraint cannot be boxed or stored as a field of a class. Visual Basic 17.13 still rejects `ByRef` in the constraint. |

## Phase 8 — Records

Depends on phase 3 (init-only, required) and slice 5d (deconstruction). Positional records also depend on slice 6e.

| Slice | Id | Done when |
| --- | --- | --- |
| 8a | VB-031 | Done. On `vbnext`, `Record Class Point` with public properties emits value equality, `GetHashCode`, and `ToString` of the form `Point { X = 1, Y = 2 }`. Visual Basic 17.13 still rejects `Record` before `Class`. |
| 8b | VB-031 | Done. On `vbnext`, `a With { .Y = 3 }` copies record `a` and assigns the listed members. An init-only property can be set on the copy, and the original record is unchanged. A record class has a `Protected` copy constructor that copies every field without running field initializers, and a public `<Clone>$` method that calls it, the names C# uses. `With` calls `<Clone>$`, so it works on a positional record, copies private state from outside the class, and keeps the runtime type of a derived record. Visual Basic 17.13 still rejects `With` after an expression. |
| 8c | VB-031 | Done. On `vbnext`, `Record Class Point(X As Integer, Y As Integer)` stores each parameter in an init-only property. `New Point(1, 2)` constructs it, and `Dim (x, y) = point` deconstructs it. |
| 8d | VB-031 | Done. On `vbnext`, `Record Structure Point` emits value equality, `GetHashCode`, and `ToString` of the form `Point { X = 1, Y = 2 }`. `a With { .Y = 3 }` copies it and can assign an init-only property. Visual Basic 17.13 still rejects `Record` before `Structure`. |

## Phase 9 — Interfaces

| Slice | Id | Done when |
| --- | --- | --- |
| 9a | VB-038 | Done. On `vbnext`, an interface method may have a body. A class that implements the interface and does not supply the method uses that body. The class may still supply its own with `Implements`. A method without a body still must be implemented. Visual Basic 17.13 still rejects a body inside an interface. |
| 9b | VB-038 | Done. On `vbnext`, when a class implements a derived interface, the most specific default body is the implementation. A derived body covers an abstract base method. Two equally specific bodies still leave the base method unimplemented. |
| 9c | VB-039 | Done. On `vbnext`, `Extension(s As String)` ... `End Extension` inside a module may declare a property. `text.WordCount` calls that property with `text` as the receiver. Visual Basic 17.13 does not parse `Extension` as a block. |
| 9d | VB-039 | Done. On `vbnext`, an extension block may declare a parameterized property. `box(index)` calls it when the type has no default property of its own, and both the receiver and the index are passed. |
| 9e | VB-039 | Done. On `vbnext`, an extension block may declare a `Shared` method or property. `String.Twice("hi")` and `String.Marker` call those members. The receiver parameter is not passed. |
| 9f | VB-036 | Done. On `vbnext`, an interface may declare `Shared MustOverride Function`. A class supplies it with `Public Shared Function ... Implements`. Visual Basic 17.13 still rejects `Shared` on an interface method. |
| 9g | VB-036 | Done. On `vbnext`, `T.GetName()` calls a `Shared MustOverride` member when `T` is constrained to that interface. The call is emitted as `constrained.` followed by `call`. |

## Phase 10 — Nullability

The spelling is locked in `docs/vbnext-vb030-syntax.md`. `?` on a value type remains `Nullable(Of T)`.

| Slice | Id | Done when |
| --- | --- | --- |
| 10a | VB-030 | Done. `docs/vbnext-vb030-syntax.md` locks `?` as the reference annotation and `/nullable:` as the project switch. `Integer?` remains `Nullable(Of Integer)`. The default switch is `disable`. |
| 10b | VB-030 | Done. On `vbnext`, `/nullable:enable` or `/nullable:annotations` stores an annotation on a local, a parameter, and a method return type. `As String?` stays `String` and is annotated. `As String` is not annotated. `Integer?` remains `Nullable(Of Integer)`. Visual Basic 17.13, and `vbnext` with annotations off, still reject `String?`. No warnings yet. |
| 10c | VB-030 | Done. On `vbnext`, `/nullable:enable` warns when Nothing reaches a non-nullable local, parameter, return, or member access. `If x IsNot Nothing` treats `x` as not null in that branch. `#Nullable Enable|Disable|Warnings|Annotations|Restore` overrides the project switch for the rest of the file. Visual Basic 17.13 still reports `#Nullable` as an unrecognized directive. |
| 10d | VB-030 | Done. On `vbnext`, a method whose return type and parameters carry annotations emits `NullableContextAttribute` when every flag agrees, and `NullableAttribute` with one byte per return value and parameter when they differ. `1` is not annotated and `2` is annotated. Annotations off emits neither attribute. |
| 10e | VB-030 | Done. On `vbnext`, `/nullable:annotations` stores a class-constrained `T?` as `T`. `List(Of String?)` records the type-argument annotation, `List(Of String)?` annotates the list, and `String?()` is an array of nullable strings. An overriding method keeps the annotations written on its signature. A structure-constrained `T?` stays `Nullable(Of T)`. An unconstrained `T?`, and any of these forms with annotations off, still report the structure-constraint error. |
| 10f | VB-030 | Owner-accepted on November 26, 2026, including the conservative limitations recorded in `docs/vbnext-vb030-syntax.md`. The accepted baseline is `5c6c95fb7ae92a6abafa2628f610eecd7befe8a9`. The flow policies approved the same day stay in force: inferred generic method arguments keep nullable annotations, including a reduced extension receiver; ordinary callers use declared contracts while cycle bodies are not proved by those contracts; `On Error` and `Resume` conservatively invalidate nullable facts a handler can write; and `NotNull` wins over `MaybeNull` on the same output. A non-null argument state does not prove an inferred `T` result. This slice does not finish VB-030. The owner approved `docs/vbnext-lc1g-integration-plan.md` and authorized LC-1G.1 the same day. The owner accepted LC-1G.1 on November 26, 2026. The accepted baseline is `613f195758d5cdd19d932d244bf1254ee59b2e2b`. On November 27, 2026, at 02:30:28 UTC, the owner accepted LC-1G.2, including LC-1G.2a and its documented limitations, and authorized LC-1G.3 only. The accepted LC-1G.2 baseline is `6b937cd7cbcb283d5abe4eeb8c492ccd0858b766`. On November 27, 2026, at 02:59:36 UTC, the owner accepted LC-1G.3, including its documented limitations, and authorized LC-1G.4 implementation only. The accepted LC-1G.3 verification baseline is `1a8941af87fb9c48025566550132697547e81b78`. LC-1G.3 did not modify production compiler code. LC-1G.4 is authorized and is not owner-accepted. Implementation stopped before a production change because a shared compiler type cannot carry one annotated use. On November 27, 2026, at 03:20:43 UTC, the owner approved an immutable public annotation projection outside the compiler symbol hierarchy and authorized LC-1G.4a only. LC-1G.4a implemented `PublicTypeProjection` for named types, error types, arrays, and type parameters. On November 27, 2026, at 04:04:57 UTC, the owner accepted that proof, including its documented limitations, at `58b0360cc9cbde3e1af0ecc3d8e2f71db27bd8bf`, and authorized LC-1G.4b only. On November 27, 2026, at 13:55:57 UTC, the owner accepted LC-1G.4b.1, including its documented proof limitations, and permanently approved Option A for LC-1G.4b. That acceptance authorizes LC-1G.4b.2 only. LC-1G.4b.2 completed that closeout at `39bf619009098ea2f760d95c8b2e8d020ed66c5e`, with the reduced-receiver correction at `9731dc6e58353cfd5ecc75358a4bba41e860de16`. LC-1G.4b is technically ready for formal owner acceptance and is not owner-accepted. Public `TypeInfo` nullability remains LC-1G.4c. LC-1G.4 is not complete. LC-1G.4c and LC-1G.5 through LC-1G.7 remain unauthorized. Public nullable symbol APIs, IDE and analyzer integration, and nullable Edit and Continue remain outstanding. `NullablePublicOnly` stays deferred. LC-4 stays deferred. On November 27, 2026, at 15:41:31 UTC, the owner formally accepted LC-1G.4b, including LC-1G.4b.2 and LC-1G.4b.3, on `46674f536be83dc47ca00c66b1c3dae9ae07e4d3`, and authorized LC-1G.4c only. LC-1G.4c is implemented and technically verified, and is not owner-accepted. LC-1G.4 is technically complete pending that acceptance. LC-1G.4c.2 corrected nullable lambda parameter binding. LC-1G.4c.4 preserves that annotation on the synthesized anonymous Invoke parameter and on a multiline lambda return, and restores BC42513 for a nonnullable inferred delegate. Default equality, hashing, and the shared delegate template are unchanged. On November 27, 2026, the owner formally accepted LC-1G.4c and closed LC-1G.4 on production commit `7adc9912ca072ef937cd1e6d040ac2cceb76a2aa`. A single-line lambda `As` clause remains a future consistency review and is not authorized work. On November 27, 2026, the owner formally accepted LC-1G.5, including its six tooling obligations, documented semantic limitations, and bounded verification limitations. The accepted production commit is `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. The accepted Release net10.0 compiler is 6,553,600 bytes, SHA-256 `A1E4AEB0DE2C91EA98F12A62A6D2B4CD11E8832B0A1723309F8BDC62B1397E44`, written 2026-11-27 18:54:18 UTC. Three intermittent observations remain open for LC-1G.7 and are not resolved by this acceptance. This acceptance authorizes LC-1G.6 implementation and verification only. On November 27, 2026, the owner formally accepted LC-1G.6, including its nine authoritative obligations, the permanent tests at `ac0c1565c326b94de3322e43695c282293b12e48`, and the documented verification limitations. No production correction was required. The production sources remain `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. The accepted verification compiler is the Release `net10.0` assembly, 6,553,600 bytes, written 2026-11-27 19:54:48 UTC, SHA-256 `EFDEA4D051DF0E91215A13236B9031ACCD694A74B7713BD1544F37634A4E4EA7`, rebuilt from those unchanged sources. It is distinct from the historical LC-1G.5 artifact `A1E4AEB0DE2C91EA98F12A62A6D2B4CD11E8832B0A1723309F8BDC62B1397E44`. Accepted verification limitations: live Hot Reload was not executed; the Visual Studio debugger was not executed; metadata deltas were not applied to a running process; dedicated nullable multi-generation verification was not executed; local-slot bytes were not separately inspected; nullable-specific async and iterator fixtures were not added; nullable-specific active-statement fixtures were not added; separate nested-generic EnC fixtures were not added; and the C# EnC regression suites were not repeated because shared production infrastructure was unchanged. Three intermittent observations remain unresolved for the authorized LC-1G.7 review: the LC-1G.2a substitution BC42512, the unexplained test-host crash, and the one-time LC-1G.5 BC42511 in `ExactNet47_FixtureSuppliedNotNullIsRecognized`. This acceptance authorizes LC-1G.7 consolidated integration verification and narrowly scoped corrections to demonstrated defects within the previously accepted nullable implementation. It does not accept LC-1G.7, LC-1G as a whole, or VB-030. The evidence is `LanguageCompletion/LC-1G.6-NULLABLE-EDIT-AND-CONTINUE-INTEGRATION-REPORT.md`, 31,374 bytes, SHA-256 `EAA08825F65C810A9AC256DD2A2D8FC55285B0AA5556018DD8D2C6A893BB61D7`. On November 27, 2026, the owner formally accepted LC-1G.7 and formally closed LC-1G, including the consolidated inventory of 48 obligations and the nine Edit and Continue obligations represented by their existing inventory row. No production correction was required. The permanent cross-language tests are `c44f1db3be20a6ea65a6ffbdbb7400f0a5ddc216`. The accepted compiler is the Release `net10.0` assembly, 6,553,600 bytes, written 2026-11-27 20:38:02 UTC, SHA-256 `3DBDC692E7D1F8FA3E0EBBF6643561E04A8FD0042285938FA6E33E75A952AB70`, rebuilt from unchanged production sources `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. The accepted nine-group baseline is 1,659 passed, 0 failed, and 35 skipped, including the final nullable filter of 518 passed and 6 skipped. The owner accepts the three residual intermittent risks. Their root causes remain unknown, and none is recorded as resolved. `Substitution_EveryConstructedSymbolKeepsItsArgument` is not selected by `FullyQualifiedName~Nullable`. Previously accepted semantic and verification limitations remain accepted, including the limitation that a separate representative analyzer allocation benchmark was not reported. VB-030 is not complete. At that closure, LC-4, `NullablePublicOnly`, the deferred single-line lambda `As` clause, and subsequent slices remained unauthorized. Later, on November 27, 2026, the owner authorized LC-4. The LC-4 documentation reconciliation is technically complete and awaits formal owner acceptance. It does not complete VB-030. `NullablePublicOnly` and the single-line lambda `As` clause remain deferred. That was the status at `e6c68048aba647eb0740fd8367a8c298a2b2aeb3`. On November 27, 2026, the owner formally accepted LC-4, including LC4-1 through LC4-8, by VB030-OD-CLOSURE-1, and formally closed VB-030 within its approved VB.Next 1.0 scope by VB030-OD-CLOSURE-6. `NullablePublicOnly` and the single-line lambda `As` clause remain deferred, unassigned, and explicitly nonblocking, by VB030-OD-CLOSURE-2 and VB030-OD-CLOSURE-3. A `notnull`-style constraint remains an unapproved design candidate and does not block closure, by VB030-OD-CLOSURE-4. The mission stays unchanged, by VB030-OD-CLOSURE-5. Accepted limitations and residual risks A, B, and C remain. The accepted production sources remain `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. No subsequent slice is authorized. The current normative description is in `docs/vbnext-vb030-syntax.md`. The consolidated evidence is `LanguageCompletion/LC-1G.7-CONSOLIDATED-NULLABLE-INTEGRATION-VERIFICATION-REPORT.md`. The closure record is `LanguageCompletion/LC-1G-FORMAL-OWNER-ACCEPTANCE-AND-CLOSURE-REPORT.md`. |

Rows 10d and 10e record the behavior of those slices. Two later owner decisions, recorded in `docs/vbnext-vb030-syntax.md`, supersede parts of those rows: emission uses per-site `NullableAttribute` and does not emit `NullableContextAttribute`, and unconstrained `T?` is a nullable reference annotation when annotations are enabled on `vbnext`.

The owner-acceptance record for slice 10f is in `docs/vbnext-vb030-syntax.md`. The integration sequence is in `docs/vbnext-lc1g-integration-plan.md`. LC-1G.3 is owner-accepted. LC-1G.4 implementation is authorized and is not owner-accepted. It stopped before a production change because a shared compiler type cannot carry one annotated use. On November 27, 2026, at 03:20:43 UTC, the owner approved Option A and authorized LC-1G.4a only. LC-1G.4a implemented `PublicTypeProjection` for named types, error types, arrays, and type parameters. On November 27, 2026, at 04:04:57 UTC, the owner accepted that proof, including its documented limitations, at `58b0360cc9cbde3e1af0ecc3d8e2f71db27bd8bf`, and authorized LC-1G.4b only. On November 27, 2026, at 13:55:57 UTC, the owner accepted LC-1G.4b.1, including its documented proof limitations, and permanently approved Option A for LC-1G.4b. That acceptance authorizes LC-1G.4b.2 only. LC-1G.4b.2 completed that closeout at `39bf619009098ea2f760d95c8b2e8d020ed66c5e`, with the reduced-receiver correction at `9731dc6e58353cfd5ecc75358a4bba41e860de16`. LC-1G.4b is technically ready for formal owner acceptance and is not owner-accepted. Public `TypeInfo` nullability remains LC-1G.4c. LC-1G.4 is not complete. LC-1G.4c remains unauthorized. Later slices still need a separate authorization. On November 27, 2026, at 15:41:31 UTC, the owner formally accepted LC-1G.4b, including LC-1G.4b.2 and LC-1G.4b.3, on `46674f536be83dc47ca00c66b1c3dae9ae07e4d3`, and authorized LC-1G.4c only. LC-1G.4c is implemented and technically verified, and is not owner-accepted. LC-1G.4 is technically complete pending that acceptance. LC-1G.4c.2 corrected nullable lambda parameter binding. LC-1G.4c.4 preserves that annotation on the synthesized anonymous Invoke parameter and on a multiline lambda return, and restores BC42513 for a nonnullable inferred delegate. Default equality, hashing, and the shared delegate template are unchanged. On November 27, 2026, the owner formally accepted LC-1G.4c and closed LC-1G.4 on production commit `7adc9912ca072ef937cd1e6d040ac2cceb76a2aa`. A single-line lambda `As` clause remains a future consistency review and is not authorized work. On November 27, 2026, the owner formally accepted LC-1G.5, including its six tooling obligations, documented semantic limitations, and bounded verification limitations. The accepted production commit is `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. The accepted Release net10.0 compiler is 6,553,600 bytes, SHA-256 `A1E4AEB0DE2C91EA98F12A62A6D2B4CD11E8832B0A1723309F8BDC62B1397E44`, written 2026-11-27 18:54:18 UTC. Three intermittent observations remain open for LC-1G.7 and are not resolved by this acceptance. This acceptance authorizes LC-1G.6 implementation and verification only. On November 27, 2026, the owner formally accepted LC-1G.6, including its nine authoritative obligations, the permanent tests at `ac0c1565c326b94de3322e43695c282293b12e48`, and the documented verification limitations. No production correction was required. The production sources remain `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. The accepted verification compiler is the Release `net10.0` assembly, 6,553,600 bytes, written 2026-11-27 19:54:48 UTC, SHA-256 `EFDEA4D051DF0E91215A13236B9031ACCD694A74B7713BD1544F37634A4E4EA7`, rebuilt from those unchanged sources. It is distinct from the historical LC-1G.5 artifact `A1E4AEB0DE2C91EA98F12A62A6D2B4CD11E8832B0A1723309F8BDC62B1397E44`. Accepted verification limitations: live Hot Reload was not executed; the Visual Studio debugger was not executed; metadata deltas were not applied to a running process; dedicated nullable multi-generation verification was not executed; local-slot bytes were not separately inspected; nullable-specific async and iterator fixtures were not added; nullable-specific active-statement fixtures were not added; separate nested-generic EnC fixtures were not added; and the C# EnC regression suites were not repeated because shared production infrastructure was unchanged. Three intermittent observations remain unresolved for the authorized LC-1G.7 review: the LC-1G.2a substitution BC42512, the unexplained test-host crash, and the one-time LC-1G.5 BC42511 in `ExactNet47_FixtureSuppliedNotNullIsRecognized`. This acceptance authorizes LC-1G.7 consolidated integration verification and narrowly scoped corrections to demonstrated defects within the previously accepted nullable implementation. It does not accept LC-1G.7, LC-1G as a whole, or VB-030. The evidence is `LanguageCompletion/LC-1G.6-NULLABLE-EDIT-AND-CONTINUE-INTEGRATION-REPORT.md`, 31,374 bytes, SHA-256 `EAA08825F65C810A9AC256DD2A2D8FC55285B0AA5556018DD8D2C6A893BB61D7`. On November 27, 2026, the owner formally accepted LC-1G.7 and formally closed LC-1G, including the consolidated inventory of 48 obligations and the nine Edit and Continue obligations represented by their existing inventory row. No production correction was required. The permanent cross-language tests are `c44f1db3be20a6ea65a6ffbdbb7400f0a5ddc216`. The accepted compiler is the Release `net10.0` assembly, 6,553,600 bytes, written 2026-11-27 20:38:02 UTC, SHA-256 `3DBDC692E7D1F8FA3E0EBBF6643561E04A8FD0042285938FA6E33E75A952AB70`, rebuilt from unchanged production sources `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. The accepted nine-group baseline is 1,659 passed, 0 failed, and 35 skipped, including the final nullable filter of 518 passed and 6 skipped. The owner accepts the three residual intermittent risks. Their root causes remain unknown, and none is recorded as resolved. `Substitution_EveryConstructedSymbolKeepsItsArgument` is not selected by `FullyQualifiedName~Nullable`. Previously accepted semantic and verification limitations remain accepted, including the limitation that a separate representative analyzer allocation benchmark was not reported. VB-030 is not complete. At that closure, LC-4, `NullablePublicOnly`, the deferred single-line lambda `As` clause, and subsequent slices remained unauthorized. Later, on November 27, 2026, the owner authorized LC-4. The LC-4 documentation reconciliation is technically complete and awaits formal owner acceptance. It does not complete VB-030. `NullablePublicOnly` and the single-line lambda `As` clause remain deferred. That was the status at `e6c68048aba647eb0740fd8367a8c298a2b2aeb3`. On November 27, 2026, the owner formally accepted LC-4, including LC4-1 through LC4-8, by VB030-OD-CLOSURE-1, and formally closed VB-030 within its approved VB.Next 1.0 scope by VB030-OD-CLOSURE-6. `NullablePublicOnly` and the single-line lambda `As` clause remain deferred, unassigned, and explicitly nonblocking, by VB030-OD-CLOSURE-2 and VB030-OD-CLOSURE-3. A `notnull`-style constraint remains an unapproved design candidate and does not block closure, by VB030-OD-CLOSURE-4. The mission stays unchanged, by VB030-OD-CLOSURE-5. Accepted limitations and residual risks A, B, and C remain. The accepted production sources remain `5fe4bcd873a37433ae512da60adbc80a1cd6eb13`. No subsequent slice is authorized. The current normative description is in `docs/vbnext-vb030-syntax.md`. The consolidated evidence is `LanguageCompletion/LC-1G.7-CONSOLIDATED-NULLABLE-INTEGRATION-VERIFICATION-REPORT.md`. The closure record is `LanguageCompletion/LC-1G-FORMAL-OWNER-ACCEPTANCE-AND-CLOSURE-REPORT.md`.

## Phase 11 — List patterns

Deferred from slice 5h until collection expressions existed. The spelling is in `docs/vbnext-vb004-syntax.md`. Braces are the list pattern. Parentheses stay positional.

| Slice | Id | Done when |
| --- | --- | --- |
| 11a | VB-004 | Done. On `vbnext`, `Case Is {1, 2}` matches a one-dimensional array of that length, and `Case Is {}` matches an empty array. The array is evaluated once. A value that is not a one-dimensional array is an error. Visual Basic 17.13 still reports an expected relational operator. |
| 11b | VB-004 | Done. On `vbnext`, `Case Is {1, 2}` matches a `List(Of T)` whose count is 2 and whose indexer returns those values. `Case Is {}` matches an empty list. The list is evaluated once. A value that is neither a one-dimensional array nor a collection with a count and an indexer is still an error. |

## Phase 12 — TypeOf lists

Pulled in from wave 4. The spelling is in `docs/vbnext-vb054-syntax.md`.

| Slice | Id | Done when |
| --- | --- | --- |
| 12a | VB-054 | Done. On `vbnext`, `TypeOf value Is {Customer, Order}` is true when the value is either type, and `TypeOf value IsNot {Customer, Order}` is true when it is neither. The value is evaluated once. Visual Basic 17.13 still rejects the brace list. |

## Phase 13 — GUID literals

Pulled in from wave 4. The spelling is in `docs/vbnext-vb052-syntax.md`.

| Slice | Id | Done when |
| --- | --- | --- |
| 13a | VB-052 | Done. `docs/vbnext-vb052-syntax.md` locks `&G{936DA01F-9ABD-4d9d-80C7-02AF85C822A8}` and the compact `&G{936DA01F9ABD4d9d80C702AF85C822A8}`. The value's type is `System.Guid`. `#` stays a date, and square brackets stay escaped identifiers. |
| 13b | VB-052 | Done. On `vbnext`, `&G{936DA01F-9ABD-4d9d-80C7-02AF85C822A8}` and `&G{936DA01F9ABD4d9d80C702AF85C822A8}` are `System.Guid` values. A malformed literal is an error. `&Goo` stays concatenation. Visual Basic 17.13 still treats `&G{...}` as concatenation. |

## Phase 14 — For Each index

Pulled in from wave 4. The spelling is in `docs/vbnext-vb055-syntax.md`.

| Slice | Id | Done when |
| --- | --- | --- |
| 14a | VB-055 | Done. `docs/vbnext-vb055-syntax.md` locks `For Each item With index In items`. The index is an `Integer` that starts at 0. |
| 14b | VB-055 | Done. On `vbnext`, `For Each item With index In items` numbers each item from 0, and `Continue For` still advances the index. The index can live across an `Await`, including in a Debug build. A name already used by the loop variable or by an enclosing local or parameter is an error. Visual Basic 17.13 still expects `In`. |

## Phase 15 — Optional End Namespace

Pulled in from wave 4. The spelling is in `docs/vbnext-vb059-syntax.md`.

| Slice | Id | Done when |
| --- | --- | --- |
| 15a | VB-059 | Done. `docs/vbnext-vb059-syntax.md` locks a namespace that runs to the end of the file. A second `Namespace` before `End Namespace` still nests. |
| 15b | VB-059 | Done. On `vbnext`, a namespace with no `End Namespace` runs to the end of the file. A second `Namespace` still nests. `End Namespace` remains valid. Visual Basic 17.13 still expects `End Namespace`. |

## Phase 16 — With variable

Pulled in from wave 4. The note is in `docs/vbnext-vb053-syntax.md`.

| Slice | Id | Done when |
| --- | --- | --- |
| 16a | VB-053 | Done. `docs/vbnext-vb053-syntax.md` locks `With Dim name = expression` and `With Dim name As Type = expression`. `With X = expr` stays an equality test. |
| 16b | VB-053 | Done. On `vbnext`, `With Dim name = expression` and `With Dim name As Type = expression` declare a local scoped to the block and use it as the `With` object. The initial value binds against an enclosing `With`. `With X = expr` stays an equality test. Visual Basic 17.13 still reports an expected expression after `With`. |

## Phase 17 — For Each ByRef

Pulled in from wave 4. The spelling is in `docs/vbnext-vb056-syntax.md`.

| Slice | Id | Done when |
| --- | --- | --- |
| 17a | VB-056 | Done. `docs/vbnext-vb056-syntax.md` locks `For Each ByRef item In values`. The loop variable refers to each element of a one-dimensional array. |
| 17b | VB-056 | Done. On `vbnext`, `For Each ByRef item In values` writes each element of a one-dimensional array. An existing variable, a collection that is not that array, and a lambda capture are errors. Visual Basic 17.13 still rejects `ByRef`. |

## Phase 18 — Compact members

Pulled in from wave 4. The note is in `docs/vbnext-vb050-syntax.md`.

| Slice | Id | Done when |
| --- | --- | --- |
| 18a | VB-050 | Done. `docs/vbnext-vb050-syntax.md` locks `= Get expression` on a read-only property, `= Return expression` on a `Function`, and `= Call invocation` on a `Sub`. `ReadOnly Property P As T = expr` stays an auto-property initializer. |
| 18b | VB-050 | Done. On `vbnext`, `ReadOnly Property P As T = Get expr`, `Function F() As T = Return expr`, and `Sub S() = Call M()` compile to a `Get` block, a function body, and a sub body. The compact body comes after any `Implements` or `Handles` clause, and an `Async` function can `Await` in it. A keyword that belongs to another member kind reports BC37386. Visual Basic 17.13 still reports an expected end of statement after the header. |

## Phase 19 — Unchecked arithmetic

Pulled in from wave 4. The spelling is in `docs/vbnext-vb057-syntax.md`.

| Slice | Id | Done when |
| --- | --- | --- |
| 19a | VB-057 | Done. `docs/vbnext-vb057-syntax.md` locks `Unchecked(expression)`. `Unchecked` stays an identifier, and the operator applies only when that name refers to nothing in scope. The `Option` and block forms are not locked. |
| 19b | VB-057 | Done. On `vbnext`, `Unchecked(expression)` wraps integer overflow at run time and in constant expressions. A symbol named `Unchecked` keeps its meaning. Visual Basic 17.13 still reports that `Unchecked` is not declared. |

## Phase 20 — Concise lambdas

Pulled in from wave 4. The note is in `docs/vbnext-vb051-syntax.md`.

| Slice | Id | Done when |
| --- | --- | --- |
| 20a | VB-051 | Done. `docs/vbnext-vb051-syntax.md` records that `_`, `$1`, `Fn`, and a leading `.` were left open. `Function(c) c.Name` keeps its meaning. |

VB-051 is deferred. There is no implementation slice.

## Phase 21 — XML statement blocks

Pulled in from wave 4. The spelling is in `docs/vbnext-vb060-syntax.md`.

| Slice | Id | Done when |
| --- | --- | --- |
| 21a | VB-060 | Done. `docs/vbnext-vb060-syntax.md` locks a statement block inside `<%= %>` that starts with a statement keyword. `Return` and `Yield` are scoped to the block. `Let` and `Set` assignment forms are not locked. |
| 21b | VB-060 | Done. On `vbnext`, a statement block inside `<%= %>` produces the value of its `Return`, or a sequence of its `Yield` values. Visual Basic 17.13 still expects an expression. |

## Phase 22 — Sub chains

Pulled in from wave 4. The note is in `docs/vbnext-vb058-syntax.md`.

| Slice | Id | Done when |
| --- | --- | --- |
| 22a | VB-058 | Done. `docs/vbnext-vb058-syntax.md` records that `F(a)(b)`, `: (b)`, and `Call F With (a), (b)` were left open. |

VB-058 is rejected. There is no implementation slice.

## Phase 23 — IDE

The editor work for the syntax above. Tests live under `src/EditorFeatures/VisualBasicTest/` and `src/Features/VisualBasicTest/`, with `vbnext` parse options.

| Slice | Area | Done when |
| --- | --- | --- |
| 23a | End constructs | Done. On `vbnext`, Enter after `Extension(s As String)` inserts `End Extension`, and Enter after `Dim x = Select Case value` inserts `End Select`. `Record Class` and `Record Structure` get `End Class` and `End Structure`. A compact member gets no `End`, and Enter after a `Using` statement inserts no `End Using`, because the `Using` is a declaration. Visual Basic 17.13 still inserts `End Using`. An unfinished Select Case expression ends at its own line instead of taking the `End` of the enclosing block. The IDE layers build against the `vbnext` syntax API. |
| 23b | Classification | Done. On `vbnext`, `InitOnly`, `Required`, `Record`, and `Extension` classify as keywords. A GUID literal classifies as a number instead of stopping classification for the file. Raw strings and UTF-8 strings classify as strings, and `..` and `?=` classify as operators. |
| 23c | Keyword completion | Done. On `vbnext`, completion offers `InitOnly` and `Required` where a property can start, `Record` where a class or structure can start, and `Extension` at the start of a module member. After `Record` it offers only `Class` and `Structure`, and after `InitOnly` or `Required` it offers `Property`. Visual Basic 17.13 does not offer them. |
| 23d | Outlining and indentation | Done. On `vbnext`, extension blocks and Select Case expressions collapse like the blocks they resemble. Formatting indents extension members one level and lays out a Select Case expression like a Select Case statement, with `End Select` under `Select`. Enter inside either block indents to the member, arm, or arm value level. A Select Case expression keeps blank and comment lines between its arms instead of ending at the first one. |
| 23e | Pretty listing | Done. On `vbnext`, committing a line pretty lists compact members like other members. Statements after a `Using` with no `End Using`, and members of a namespace that runs to the end of the file, stay at the level of the header. Visual Basic 17.13 still indents after a `Using` with no `End Using`. Inside an XML statement block, committing a line keeps the statements and adds no parentheses, and the block's body indents from its first statement. |

## Phase 24 — Real projects

A project outside this repo compiles with the Vb.Next compiler. The steps are in [vbnext-toolset.md](vbnext-toolset.md).

| Slice | Area | Done when |
| --- | --- | --- |
| 24a | Toolset | Done. `vbnext/VbNext.Toolset.props` points the SDK's `Vbc` task at the `vbc.exe` built from this repo. `vbnext/samples/HelloVbNext` builds with `dotnet build` and runs a record, an extension property, a compact member, a Select Case expression, an XML statement block, and a `Using` declaration. The sample also builds with every .NET analyzer on. |
| 24b | Analyzers and IOperation | Done. Analyzers run on `vbnext` code, and the toolset leaves them on. A sequence, a from-end index, a range, and an array length have an operation. Nodes that a binder synthesizes from the user's syntax are compiler generated, so each piece of syntax has one explicit operation. A Select Case pattern's value is its whole test. A local declared by `With Dim` or tuple deconstruction has an operation without a declarator. A record `With` copy uses only syntax from the compilation. A `For Each` index binds in a semantic model. `VbNextOperationTests.vb` builds the operation tree and the control flow graph for each construct. Every `vbnext` compiler test passes with `ROSLYN_TEST_IOPERATION` set: a block declares the temporaries of the sequences in its statements, `Dim (x, y)` declares `x` and `y` in its statement list like `Dim x, y`, and the control flow graph verifier knows a `With Dim` target and a collection expression the way it knows `With expression` and `From { }`. |
| 24c | Editor in Visual Studio | Done. The language service, the out-of-process analysis host, and the compiler extension built from this repo deploy into the `RoslynDev` hive of Visual Studio 2026 Insiders 18.12, with the steps in [vbnext-toolset.md](vbnext-toolset.md). Visual Studio 2026 18.10 could not load them, because the repo builds against Visual Studio 18.12 packages. `HelloVbNext` opens in that instance with no squiggles or errors on `vbnext` syntax, and the .NET analyzers report on it, such as CA1861 for a constant array argument. |

## Phase 25 — Runtime interop

Wave 5 rows 1 and 2 in [vbnext-missing-features.md](vbnext-missing-features.md#wave-5-order). Neither adds syntax. Tests use the real .NET types.

| Slice | Id | Done when |
| --- | --- | --- |
| 25a | VB-064 | Done. On `vbnext`, `SyncLock` on a `System.Threading.Lock` enters through `Lock.EnterScope` and leaves by disposing the scope, on normal exit, on `Exit Sub`, and when the body throws. The IL matches the C# `lock` statement. A `Yield` inside such a block reports BC37052, because the scope cannot cross it, and a Debug build of an `Async` method does not hoist the scope. A `Lock` without the expected members, and Visual Basic 17.13, still report BC37329. Converting a `Lock` to `Object` still warns with BC42508. |
| 25b | VB-065 | Done. On `vbnext`, an interpolated string converts to a type with the interpolated string handler attribute. The handler is constructed with the literal length and hole count, then its `AppendLiteral` and `AppendFormatted` calls run in order, with `alignment` and `format` passed by name. A constructor that ends with a `ByRef Boolean` can skip the appends, and `Boolean` appends stop at the first `False`. Overload resolution prefers a handler parameter to `String` for a string with holes, and a constant string still picks `String`. Arguments named by the handler argument attribute, and `""` for the instance, are evaluated once, in order, and passed to the constructor. A name that is not the instance or an earlier `ByVal` parameter reports BC37387. Tests call `Debug.Assert` and `StringBuilder.Append` from .NET 9, `DefaultInterpolatedStringHandler`, and custom handlers. Visual Basic 17.13 still reports BC30311. |

## Phase 26 — Asynchronous streams

Wave 5 rows 3 to 5. The spelling comes first, because all three forms share it.

| Slice | Id | Done when |
| --- | --- | --- |
| 26a | VB-061, VB-062, VB-063 | Done. [vbnext-vb061-syntax.md](vbnext-vb061-syntax.md) locks `Async Using` for asynchronous disposal, `Await Each ... Next` for asynchronous iteration, with `Exit For` and `Continue For`, and `Async Iterator Function` for async iterators. `Await Using` and `Await For Each` are not adopted. No code change. |
| 26b | VB-061 | Done. On `vbnext`, `Async Using` awaits `DisposeAsync` on a resource that implements `IAsyncDisposable`, in a block and in a `Using` declaration, with several resources released innermost first and a resource of `Nothing` skipped. The resource is released when the body completes, throws, returns a value, or leaves through `Exit` or `Continue`, and an exception keeps its stack trace. Because Visual Basic cannot await in `Finally`, lowering catches the exception, awaits the release after the `Try`, and then rethrows or continues the jump. Outside an `Async` method it reports BC37389, a resource that is not `IAsyncDisposable` reports BC37390, and inside `Catch`, `Finally`, or `SyncLock` it reports BC36943. The operation is an asynchronous `IUsingOperation`. Visual Basic 17.13 reports that `Async Using` is not available. |
| 26c | VB-062 | Done. On `vbnext`, `Await Each ... Next` iterates an `IAsyncEnumerable(Of T)`: it calls `GetAsyncEnumerator`, awaits `MoveNextAsync` for each item, reads `Current`, and awaits the enumerator's `DisposeAsync` when the loop ends, including on `Exit For`, `Return`, and exceptions. `Continue For` and `With index` work as in `For Each`, and a declared loop variable compiles under `Option Strict On` and `Option Infer Off`. The release uses the slice 26b lowering. The statement is a `ForEachStatementSyntax` whose first keyword is `Await` rather than `For`, and its operation is an asynchronous `IForEachLoopOperation`. Outside an `Async` method it reports BC37391, a collection that is not `IAsyncEnumerable(Of T)` reports BC37392, and inside `Catch`, `Finally`, or `SyncLock` it reports BC36943. Visual Basic 17.13 reports that `Await Each` is not available. |
| 26d | VB-063 | Done. On `vbnext`, an `Async Iterator Function` returning `IAsyncEnumerable(Of T)` or `IAsyncEnumerator(Of T)` can both `Await` and `Yield`, and the slice 26c loop consumes it. The state machine follows the C# design: a class driven by `AsyncIteratorMethodBuilder` that returns `MoveNextAsync` and `DisposeAsync` as `ValueTask`s backed by `ManualResetValueTaskSourceCore(Of Boolean)`. `Return` ends the iteration. When the consumer stops early, for example with `Exit For`, `DisposeAsync` resumes the function in a disposal mode that runs its `Finally` blocks and releases its `Async Using` resources and `Await Each` enumerators. `GetAsyncEnumerator` on the creating thread reuses the instance, and each enumeration starts from the original argument values. A `CancellationToken` parameter marked `<EnumeratorCancellation>` receives the token passed to `GetAsyncEnumerator`, linked with the argument when both are given. Another return type reports BC37393, and Visual Basic 17.13 keeps BC36936. More than one `EnumeratorCancellation` parameter reports BC37398, a `CancellationToken` parameter without it reports warning BC42514, and the attribute where it has no effect reports warning BC42515. Edit and Continue treats the function as both async and an iterator, and counts `Await Each` and `Async Using` as suspension points. Async iterator lambdas are not part of this slice. |

## Phase 27 — Pattern variables

Wave 5 row 6. Extends the `Select Case` patterns of phase 5 and phase 11.

| Slice | Id | Done when |
| --- | --- | --- |
| 27a | VB-066 | Done. [vbnext-vb066-syntax.md](vbnext-vb066-syntax.md) locks `Into` after the tested type, as in `Case Is TypeOf Customer Into c` and `If TypeOf value Is Customer Into c Then`. In `Select Case` the name is in scope in that `Case` body. In `If` it is in scope in the rest of its `AndAlso` chain and in that `Then` block, not in `ElseIf`, `Else`, or after `End If`. `Case c As Customer`, the C# order `Is Customer c`, `Dim c` after the type, and narrowing the tested variable are not adopted. `IsNot` with `Into` is not locked. No code change. |
| 27b | VB-066 | Done. On `vbnext`, `Case Is TypeOf T Into name` and, in the condition of an `If` or `ElseIf`, `TypeOf value Is T Into name` declare a local of the tested type. The value is evaluated once, a value type is unboxed into the local, and the local can be assigned. It is definitely assigned in that `Case` body, in the rest of the `AndAlso` chain, and in that `Then` block, and it is out of scope in other `Case` blocks, in a later `ElseIf`, in `Else`, and after `End If`. Positional tests and member filters after the `Case` test read the local, a query inside the condition keeps its own `Into`, and the forms compile under `Option Strict On` and `Option Infer Off`. Another clause in the same `Case` reports BC37395, `Into` with `IsNot`, a type list, `Not`, `OrElse`, or in a `Select Case` expression reports BC37396, and a name that repeats or hides another local or a parameter reports the existing errors. The operation is an `IIsPatternOperation` with a declaration pattern. Visual Basic 17.13 reports that `Into` after a type test is not available. |

## Phase 28 — Property backing fields

Wave 5 row 7.

| Slice | Id | Done when |
| --- | --- | --- |
| 28a | VB-067 | Done. [vbnext-vb067-syntax.md](vbnext-vb067-syntax.md) locks `Field` for storage that the compiler declares for a property with a `Get` or `Set` body, as in `Set : Field = Value : End Set`. An existing local, parameter, member, or type named `Field` keeps its meaning, so code that compiles today does not change. The storage has a name that code cannot write, so it is not the `_Name` field of an auto-implemented property and never conflicts with a member. The implicit `_Name` of vblang #196, `WithBacking _name`, and the property's own name are not adopted. No code change. |
| 28b | VB-067 | Done. On `vbnext`, `Field` in the `Get` or `Set` body of a property reads and writes storage of the property's type that the compiler declares, including in a `ReadOnly` `Get`, a `WriteOnly` `Set`, a `Shared` property, a `Structure`, and a lambda in an accessor, and under `Option Strict On`, `Option Infer Off`, and `Option Explicit Off`. A local, parameter, member, inherited member, or type named `Field` keeps its meaning, and `[Field]` is an ordinary name. The storage is a `Private` field named `<Name>k__BackingField`, so a type can still declare `_Name`. `Field` in a property with parameters reports BC37397. `Field` outside a property body, and on Visual Basic 17.13, is an undeclared name. |

## Phase 29 — IDE for wave 5

| Slice | Area | Done when |
| --- | --- | --- |
| 29a | Editor | Done. On `vbnext`, Enter after `Await Each item In source` inserts `Next`, and after `Async Iterator Function` inserts `End Function`. Enter after `Async Using` inserts no `End Using`, because the statement is a declaration, as `Using` is from slice 23a. `Async`, `Await`, `Each`, and `Into` classify as keywords, and `Field` in a property body classifies as a keyword. Completion offers `Each` after an `Await` that starts a statement, `Using` after an `Async` that starts a statement, `Iterator` after `Async` and `Async` after `Iterator`, `Into` after the type of `Case Is TypeOf` and of a `TypeOf ... Is` that names its result in an `If` or `ElseIf` condition, and `Field` in the `Get` and `Set` bodies of a property without parameters. Visual Basic 17.13 does not offer them. Formatting and smart indentation indent the bodies of `Async Using` and `Await Each` and the `Case` and `Then` blocks that use `Into`. |

## Phase 30 — Configured asynchronous streams

Wave 6 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 30a | VB-068 | Done. On `vbnext`, `Await Each` iterates a collection by pattern first, as C# does: an accessible `GetAsyncEnumerator` function that can be called without arguments, whose result has a `MoveNextAsync` function that awaits to `Boolean` and a readable `Current` property. `ConfiguredCancelableAsyncEnumerable(Of T)` matches, so `Await Each n In source.WithCancellation(token)` passes the token to the iterator and `source.ConfigureAwait(False)` resumes without the captured context. The enumerator is released through `IAsyncDisposable` when it implements it, through its own awaitable `DisposeAsync` otherwise, and not at all when it has neither. Members that return `Task` and `Task(Of Boolean)` also match. A collection that matches neither the pattern nor `IAsyncEnumerable(Of T)` still reports BC37392. |
| 30b | VB-068 | Done. On `vbnext`, `Async Using` releases a resource that does not convert to `IAsyncDisposable` by pattern, as C# does: an accessible `DisposeAsync` function that can be called without arguments and is awaited, as `ConfiguredAsyncDisposable` from `ConfigureAwait(False)` has. `Async Using stream.ConfigureAwait(False)` releases the stream without the captured context. A structure is released without a `Nothing` check, a class with one. A resource that implements `IAsyncDisposable` is unchanged, and a resource with neither still reports BC37390. The operation reports the `DisposeAsync` that is called. |

## Phase 31 — Await in Catch and Finally

Wave 6 row 2. No new syntax. [vblang #37](https://github.com/dotnet/vblang/issues/37).

| Slice | Id | Done when |
| --- | --- | --- |
| 31a | VB-069 | Done. On `vbnext`, `Await` in a `Catch` block of an `Async` method or lambda awaits, and the exception variable keeps its value across the `Await`. The `Catch` body runs after the protected region, as C# lowers it, so a bare `Throw` rethrows the caught exception with its original stack trace, `When` filters and several handlers still choose the handler, a `Finally` runs after the `Catch` body, and `Exit Try`, `Return`, and nested `Try` blocks behave as before. `GoTo` from the `Catch` back into its `Try` still works. `Err` is set when the `Catch` body starts and cleared when it ends; after an `Await` it follows the thread the method resumes on, as it does after any `Await`. `Await` in a `When` filter still reports BC36943. Visual Basic 17.13 still reports BC36943. |
| 31b | VB-069 | Done. On `vbnext`, `Await` in a `Finally` block awaits, and the `Finally` still runs when the `Try` completes, throws, or leaves through `Exit`, `Continue`, `Return`, or `GoTo`. The `Finally` body runs after the protected region, as the slice 26b `Async Using` lowering releases its resource: an exception from the `Try` or a `Catch` is rethrown after the `Finally` with its original stack trace, a `Return` value is computed before the `Finally` runs, and nested `Try` blocks and `Await` in a `Catch` of the same `Try` work together. Disposing an `Async Iterator` while it is suspended in the `Try` runs the `Finally`. `Await` in `SyncLock` still reports BC36943. Visual Basic 17.13 still reports BC36943. |

## Phase 32 — Task-like returns

Wave 6 row 3. No new syntax. [dotnet/roslyn #72241](https://github.com/dotnet/roslyn/issues/72241).

| Slice | Id | Done when |
| --- | --- | --- |
| 32a | VB-070 | Done. On `vbnext`, an `Async Function` or async lambda returns `ValueTask` or `ValueTask(Of T)` and builds the result with the builder that the return type names in its `AsyncMethodBuilderAttribute`, which is `AsyncValueTaskMethodBuilder`, so it can implement `IAsyncDisposable.DisposeAsync`. A `Return` in it takes the same operand as in a function that returns `Task` or `Task(Of T)`, a lambda converts to a delegate that returns either type, and a method that completes without suspending returns a completed `ValueTask`. Visual Basic 17.13 still reports BC36945. |
| 32b | VB-070 | Done. On `vbnext`, an `Async Function` or async lambda returns any type that names its builder with `AsyncMethodBuilderAttribute`, as C# does: a type without type parameters names a builder without them, a type with one names an open generic builder with one, and the builder has the same accessibility as the type. `AsyncMethodBuilderAttribute` on an `Async Function` chooses its builder instead, for any return type an `Async Function` can return. A builder needs a `Public Shared Function Create()` that returns it and a `Public` property `Task` of the return type, or BC37402 names it; the other builder members are found by name, as they are for the built-in builders. BC37399 replaces BC36945 on `vbnext` and names task-like types, and for a return type other than `Task` and `Task(Of T)`, BC37400 and BC37401 replace BC36952 and BC37055 and name the actual return type. Visual Basic 17.13 still reports BC36945 and ignores the attribute on a method. |

## Phase 33 — Async lambdas and guards

Wave 6 rows 4 and 5.

| Slice | Id | Done when |
| --- | --- | --- |
| 33a | VB-071 | Done. `docs/vbnext-vb071-syntax.md` locks `Async Iterator Function(...) ... End Function` as a multi-line lambda, in the same modifier order as the method form, and infers `IAsyncEnumerable(Of T)` from the `Yield` operands when there is no target delegate type or `As` clause. No code change. |
| 33b | VB-072 | Done. `docs/vbnext-vb072-syntax.md` locks `If TypeOf value IsNot T Into name Then ...` as the whole condition of a single-line or block `If` with no `Else` or `ElseIf`, whose `Then` part always leaves. The name is in scope from after the `If` to the end of the enclosing block. No code change. |
| 33c | VB-071 | Done. On `vbnext`, a multi-line `Async Iterator Function` lambda both awaits and yields, using the slice 26d lowering. Without a target delegate type or an `As` clause it infers `IAsyncEnumerable(Of T)` from its `Yield` operands, or `IAsyncEnumerable(Of Object)` without one, and generic type inference digs into it as it does into `IEnumerable(Of T)`. A target delegate or `As` clause that returns `IAsyncEnumerable(Of T)` or `IAsyncEnumerator(Of T)` supplies the type, and any other return type, or `Async Iterator Sub`, reports BC37393. The lambda captures locals, and `Try`, `Finally` with `Await`, and `Exit For` from `Await Each` work in it. Visual Basic 17.13 still reports BC36936. |
| 33d | VB-072 | Done. On `vbnext`, `If TypeOf value IsNot T Into name Then ...`, on a single line or in a block and through parentheses, declares a name that is in scope from the statement after the `If` to the end of the enclosing block, including nested blocks and lambdas there, and is definitely assigned there. It is not in scope before the `If`, in its condition, or in its `Then` part. A `Then` part whose last statement is not `Return`, `Exit`, `Continue`, `Throw`, or `GoTo` reports BC37403, and an `Else` or `ElseIf` reports BC37404. A name that an enclosing block or a later statement in the block also declares reports the usual hiding or duplicate error, and `IsNot ... Into` elsewhere, such as in an `ElseIf`, still reports BC37396. The semantic model finds the name after the guard. |

## Phase 34 — IDE for wave 6

| Slice | Area | Done when |
| --- | --- | --- |
| 34a | Editor | Done. On `vbnext`, completion offers `Iterator` after an `Async` that starts a lambda, beside `Function` and `Sub`, and `Into` after the type of a `TypeOf ... IsNot` that is the whole condition of an `If`, through parentheses, but not in an `ElseIf` or an `AndAlso` chain. Visual Basic 17.13 does not offer them. Enter after `Async Iterator Function()` in an expression inserts `End Function`, `Async`, `Iterator`, and `Into` classify as keywords, and smart indentation indents the lambda body and the `Then` block of a guard and keeps the statement after a single-line guard at the block's indentation. |

## Phase 35 — Read-only references

Wave 7 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 35a | VB-073 | Done. On `vbnext`, a property, indexer, or function from metadata that returns `ref readonly T` reads as a value of type `T`, so `span(i)` on a `ReadOnlySpan(Of T)`, `chars(0)` on a `ReadOnlySpan(Of Char)`, and `For Each` over a `ReadOnlySpan(Of T)`, whose enumerator's `Current` returns `ref readonly T`, compile and read the element. The result is a value, not a variable: assigning to it reports BC30526 or BC30068, passing it `ByRef` passes a copy, and calling a method on a structure it returns calls it on a copy, as C# does. A delegate whose `Invoke` returns `ref readonly` is still unsupported, because a lambda cannot return `ByRef`. Visual Basic 17.13 still reports BC30643 for such a property and BC30657 for such a method, and overload resolution still skips them there. |

## Phase 36 — Using on ref structures

Wave 7 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 36a | VB-074 | Done. On `vbnext`, the block and declaration forms of `Using`, with an expression or a declared variable, release a ref structure that has an accessible `Dispose` `Sub` that can be called without arguments, as C# does, so `Using gate.EnterScope()` on a .NET 9 `Lock` exits the lock when the block ends, including when it ends with an exception. The operation reports the `Dispose` that is called. A ref structure without such a `Dispose`, and any other resource that does not implement `IDisposable`, still reports BC36010, and Visual Basic 17.13 still reports BC36010 for a ref structure. |

## Phase 37 — Ref structures in async code

Wave 7 row 3. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 37a | VB-075 | Done. On `vbnext`, an `Async` method or lambda declares a local of a ref structure type, such as `Span(Of T)` or `ReadOnlySpan(Of Char)`, uses it, and iterates it with `For Each`, when no `Await` falls between an assignment of the local and a read of it, in Release and Debug builds. A local whose value is live across an `Await`, the enumerator of a `For Each` over a span whose body awaits, and a ref structure value that an expression would have to keep while it awaits, as in `span.Slice(Await F())`, report BC37405 where the value is used. The scope of a `SyncLock` on a `Lock` that is held across a `Yield` reports BC37405 too, in place of BC37052. Visual Basic 17.13 still reports BC37052 at the declaration. |
| 37b | VB-075 | Done. On `vbnext`, the rule from 37a applies to `Yield` in an `Iterator` or `Async Iterator` method or lambda: a span local whose value is not live across a `Yield` or `Await` compiles and runs in Release and Debug builds, and one that is live across a `Yield`, or the enumerator of a `For Each` over a span whose body yields, reports BC37405. Visual Basic 17.13 still reports BC37052. |

## Phase 38 — Lambda parameter attributes

Wave 7 row 4.

| Slice | Id | Done when |
| --- | --- | --- |
| 38a | VB-076 | Done. On `vbnext`, attributes on the parameters of a lambda bind with the lambda, report their errors there, such as BC30002 for an undefined attribute and BC30662 for one that is not valid on a parameter, and are emitted on the parameters of the method the lambda becomes, so reflection over the delegate's `Method`, as an ASP.NET Core minimal API handler uses, sees them. This holds for `Function` and `Sub` lambdas, for a parameter whose type comes from the target delegate, and for a lambda that captures locals. The semantic model reports them on the lambda parameter. Attributes that change how a call binds, such as `<ParamArray>` and caller information, are not covered. Visual Basic 17.13 still reports BC36634. |
| 38b | VB-076 | Done. On `vbnext`, `<EnumeratorCancellation>` on a `CancellationToken` parameter of an `Async Iterator Function` lambda that returns `IAsyncEnumerable(Of T)` receives the token passed to `GetAsyncEnumerator`, combined with the argument as on a method, so `WithCancellation` cancels the lambda's loop. Two marked parameters report BC37398, and the attribute on any other parameter, or on a lambda that is not an `Async Iterator` returning `IAsyncEnumerable(Of T)`, reports BC42515. |

## Phase 39 — Deconstructing loops

Wave 7 row 5.

| Slice | Id | Done when |
| --- | --- | --- |
| 39a | VB-077 | Done. `docs/vbnext-vb077-syntax.md` locks `For Each (a, b) In collection`, where each name follows the `For Each` control variable rule, so a new name is declared and an existing local is assigned, each name may have its own `As` clause, and `Await Each (a, b) In source` takes the same form. No code change. |
| 39b | VB-077 | Done. On `vbnext`, `For Each (a, b) In collection` deconstructs each item, from the elements of a tuple or the `ByRef` parameters of a `Deconstruct` method, as slices 5a to 5d do, so `For Each (item, price) In prices` over a `Dictionary` works through `KeyValuePair.Deconstruct`. Under `Option Infer On` a name that is not already a variable is declared with the type of its element, a name that is already a variable is assigned, and a name with an `As` clause is declared with that type, the element converting to it. Each iteration has its own names, so a lambda captures that iteration's values. An item that is not a tuple of that many elements and has no such `Deconstruct` reports BC37363, a name with an `As` clause that hides a variable reports BC30616, and a new name under `Option Infer Off` reports BC30451. The semantic model gives each name its type. Visual Basic 17.13 parses the list as a tuple expression, as before. |
| 39c | VB-077 | Done. On `vbnext`, `Await Each (a, b) In source` deconstructs each item of an `IAsyncEnumerable(Of T)` as slice 39b does, and the names keep their values across an `Await` in the body, in Debug and Release builds. A deconstruction statement from slices 5a to 5d in an `Async` method, which tripped a compiler assertion when its temporaries were kept across an `Await`, now compiles. |

## Phase 40 — IDE for wave 7

| Slice | Area | Done when |
| --- | --- | --- |
| 40a | Editor | Done. On `vbnext`, completion offers `In` after the closing parenthesis of `For Each (a, b)` and `As` after a name in the list, and Visual Basic 17.13 does not offer `In` there. Enter after `For Each (a, b) In items` inserts `Next`, smart indentation indents the loop body, the names classify as a `For Each` control variable does, and their uses classify as locals. An attribute on a lambda parameter classifies as a class. Renaming a name the loop declares updates its uses and reports a conflict with a variable outside the loop, and Convert For Each to For is not offered for a deconstructing loop. |

## Phase 41 — Shared abstract implementations

Wave 8 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 41a | VB-078 | Done. On `vbnext`, a class or structure that supplies a `Shared MustOverride` member with `Public Shared Function ... Implements`, from an interface declared in VB or from .NET, such as `IParsable(Of T)`, is emitted with a method implementation record and a shared method that is not virtual, final, or a new slot, and the interface member is abstract, virtual, and shared, as .NET requires. .NET loads the type, a call through slice 9g reaches it, and the interface map of `IParsable(Of Money)` names `Money.Parse` and `Money.TryParse`. The tests run on .NET, not only on .NET Framework, which cannot load such a type. Calling `T.Parse` on a .NET interface through a type parameter still reports BC37314 until phase 42. |

## Phase 42 — Shared abstract access

Wave 8 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 42a | VB-079 | Done. On `vbnext`, a shared abstract member of a type parameter's interface constraint, from any assembly, is reached through the type parameter: `T.Zero` and `T.One` on `INumber(Of T)` read through `constrained.` calls to the getter, `T.Parse(text, provider)` on `IParsable(Of T)` calls through `constrained.`, and a shared abstract property with a setter, declared in C#, is assigned and read. Reaching such a member through the interface itself, as in `IShape(Of Circle).Create()`, reports BC37314 for an interface declared in VB too, as C# reports CS8926, because the runtime cannot call it there. `AddressOf T.Create` still reports BC37314. Visual Basic 17.13 still reports BC37314 for a member from another assembly and BC32098 for `T.Zero`. |
| 42b | VB-079 | Done. On `vbnext`, a shared virtual member with a default body, declared in C# and used both as written and as a structure overrides it, and generic shared members such as `T.CreateChecked(2)`, with `Of Integer` inferred, and `T.CreateSaturating(Of Long)(value)`, are called through `constrained.`, as is `T.IsEvenInteger(value)`. The rule from 42a already covered them, so this slice adds tests. Visual Basic 17.13 still reports BC32098. |
| 42c | VB-083 | Done. On `vbnext`, when a type parameter has no class constraint and its interface constraints declare instance methods of a name, the methods of that name in `Object`, or `ValueType` for a `Structure` constraint, join them as overloads, as in C#. So `value.ToString()` on a `T As INumber(Of T)` or `T As IFormattable` calls `Object.ToString` in place of reporting BC30455 for `IFormattable.ToString(format, formatProvider)`, and `value.ToString("N1", culture)` still calls the interface. A base method with the same signature as a constraint's method stays hidden, so `ToString()` declared by an interface constraint is still called through that interface. On a `T As IEquatable(Of T)`, `value.Equals(CObj(other))` now calls `Object.Equals(Object)`, an exact match, where Visual Basic 17.13 with `Option Strict Off` narrows the argument to `T` for `IEquatable(Of T).Equals`. Visual Basic 17.13 still reports BC30455. |

## Phase 43 — Generic math operators

Wave 8 row 3. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 43a | VB-080 | Done. On `vbnext`, an operand whose type is a type parameter offers the shared abstract operators that its interface constraints and their base interfaces declare, so `+`, `-`, `*`, `/`, `Mod`, unary `-` and `+`, `=`, `<>`, `<`, `>`, `<=`, `>=`, `And`, `Or`, `Xor`, `Not`, `<<`, and `>>` on a `T As INumber(Of T)`, `IBinaryInteger(Of T)`, or `IComparisonOperators(Of T, T, Boolean)` bind and are emitted as `constrained.` calls, and a generic `Sum`, `Average`, and `Larger` compile and run. An operator in an interface is now read from metadata as an operator when it targets `TSelf`, a type parameter constrained to the interface, and a shift operator may take its count as a type parameter, as C# reads them; because reading metadata does not depend on the language version, Visual Basic 17.13 now names such a member as an operator, as in `Widening Operator CType(x As T) As Integer` in BC37315, in place of `Function op_Implicit(x As T) As Integer`. Constraints that declare no such operator still report BC30452, and an `Object` operand with a type parameter that has no class constraint is still late bound. Visual Basic 17.13 still reports BC30452 and BC30487. |
| 43b | VB-080 | Done. On `vbnext`, compound assignment such as `total += value`, `-=`, `*=`, and `/=` on a type parameter uses the operators from 43a. With integer overflow checks on, as they are by default, `+`, `-`, `*`, `/`, and unary `-` from a constraint call the checked form that the same interface declares, such as `op_CheckedAddition`, so a generic sum of `Integer` or `Byte` values and negating `Integer.MinValue` throw `OverflowException` as `Integer` arithmetic does, and with checks off they wrap. Conversion operators of the constraints are not covered: no interface in the .NET 11 core libraries declares one, generic math converts through `CreateChecked`, `CreateSaturating`, and `CreateTruncating` from 42b, and a conversion operator on an interface declared in C# still reports BC30311. |

## Phase 44 — Writing through references

Wave 8 row 4. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 44a | VB-081 | Done. On `vbnext`, assigning to, compound assigning, and passing `ByRef` a `ByRef` property or indexer whose receiver is a value, such as `CollectionsMarshal.AsSpan(list)(0) = 5`, `CollectionsMarshal.AsSpan(list)(1) += 10`, `Increment(CollectionsMarshal.AsSpan(list)(2))`, `whole.Slice(1)(0) = 7`, and `whole.Slice(1)(1) *= 3`, write through the returned reference into the list or array, in Release and Debug builds. A property with a setter whose receiver is a value still reports BC30068, because the write would be lost, and so does a `ref readonly` return from phase 35, such as an element of `MemoryExtensions.AsSpan("ab")`. Visual Basic 17.13 still reports BC30068. |

## Phase 45 — ByRef locals

Wave 8 row 5.

| Slice | Id | Done when |
| --- | --- | --- |
| 45a | VB-082 | Done. On `vbnext`, `ByRef` before `Dim`, `Static`, or `Const` locals, which compiled and was ignored, reports BC30247, "'ByRef' is not valid on a local variable declaration", until slice 45c gives it a meaning. The same hole on other declarations is closed with their existing messages: a field reports BC30235, an event BC30243, a `Sub` or `Sub New` BC30242, a `Declare` BC30244, and an operator BC33013. `ByRef Function`, `ByRef ReadOnly Property`, and `ByRef Structure` keep their meaning from phase 7. Visual Basic 17.13 still reports BC30183 for `Dim ByRef`. |
| 45b | VB-082 | Done. `docs/vbnext-vb082-syntax.md` locks `Dim ByRef name [As type] = reference`. The initializer is required and must be a variable or a `ByRef` function, property, or indexer result, with no conversion, assignment always writes through and the local cannot refer to another variable later, `Dim ByRef ReadOnly` refers to a variable or a `ref readonly` result without allowing writes, a lambda cannot capture such a local, and in `Async` and `Iterator` methods it follows the phase 37 rule for span locals. No code change. |
| 45c | VB-082 | Done. On `vbnext`, `Dim ByRef name [As type] = reference` declares a local that refers to the array element, local, structure or class field, `ByRef Function` result, or `ByRef` indexer result it is initialized from, and reading, assigning, compound assigning, and passing it `ByRef` act on that variable, in Release and Debug builds, so `slot += 1` on a slot from `CollectionsMarshal.GetValueRefOrAddDefault` counts words in a dictionary and `head = 9` on `CollectionsMarshal.AsSpan(list)(0)` changes the list. A `ByRef` local may be initialized from another, and the semantic model reports it with `IsRef` and `RefKind.Ref`. A missing initializer, `As New`, a constant, a computed value, a property with a setter, and a `ReadOnly` field report BC37406, a type that differs from the referenced variable's reports BC37407, a lambda that uses the local reports BC37384, and `Static ByRef` keeps BC30247 from 45a. |
| 45d | VB-082 | Done. On `vbnext`, `Dim ByRef ReadOnly name [As type] = reference` refers to a variable, a `ReadOnly` field, another `ByRef ReadOnly` local, or a `ref readonly` result such as an element of `text.AsSpan()` or of a `ReadOnlySpan(Of Integer)` over an array, and reading it sees later writes to that variable, without copying it. Assigning or compound assigning it reports BC30064, and passing it `ByRef` passes a copy, as a `ReadOnly` field does. A plain `Dim ByRef` initialized from a `ReadOnly` field, a `ByRef ReadOnly` local, or a `ref readonly` result reports BC37406, and `ReadOnly` on a local without `ByRef` still reports BC30247. The semantic model reports `RefKind.RefReadOnly`. Referring to a `ReadOnly` field takes its address, as C# does for `ref readonly`, which PEVerify does not accept. |
| 45e | VB-082 | Done. On `vbnext`, a lambda that uses a `ByRef` local reports BC37384, from slice 45c. In an `Async` or `Iterator` method, a `Dim ByRef` or `For Each ByRef` local that is set and used between suspensions compiles and runs in Release and Debug builds, and one whose reference is live across an `Await` or `Yield` reports BC37408, "'ByRef' local cannot be used across an 'Await' or 'Yield'", where it is used after the suspension, as phase 37 does for span locals with BC37405. Setting the reference does not count as a use, and a Debug build no longer tries to keep such a local in the state machine. |

## Phase 46 — IDE for wave 8

| Slice | Area | Done when |
| --- | --- | --- |
| 46a | Editor | Done. On `vbnext`, completion offers `ByRef` after `Dim` and `ReadOnly` after `Dim ByRef` in a local declaration, but not after `Static` or `Const`, and Visual Basic 17.13 does not offer them. `Dim`, `ByRef`, and `ReadOnly` classify as keywords and the name as a local. Quick info shows `(local variable) ByRef first As Integer` and `ByRef ReadOnly`, because the symbol display now writes `ByRef` and `ByRef ReadOnly` for a `ByRef` local when its format asks for it; symbol display does not depend on the language version, so a C# `ref readonly` local shown through Visual Basic reads `ByRef ReadOnly r3 As R` with `IncludeRef`, in place of `r3 As R`. After `T.`, completion lists the shared abstract and shared virtual properties and methods of `T`'s interface constraints, and not their instance members, and Visual Basic 17.13 lists nothing there, as before. |

## Phase 47 — Shared virtual defaults

Wave 9 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 47a | VB-084 | Done. On `vbnext`, a class or structure that implements an interface does not have to supply a shared virtual member that has a default body, such as `op_CheckedAddition` on `IAdditionOperators(Of TSelf, TOther, TResult)` or a C# `static virtual` method, and BC37315 is reported only for the shared abstract members that it does not supply. A call through a type parameter reaches the default body when the type does not supply the member, and the type's own member when it does. Visual Basic 17.13 still reports BC37315 for both kinds. |

## Phase 48 — Shared property implementations

Wave 9 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 48a | VB-085 | Done. On `vbnext`, `Public Shared ReadOnly Property AdditiveIdentity As Meters Implements IAdditiveIdentity(Of Meters, Meters).AdditiveIdentity` supplies a shared abstract property from .NET, and a `Shared Property` with a setter supplies one declared in C# with `get` and `set`. Their accessors are emitted as slice 41a emits shared implementing methods, so `T.AdditiveIdentity` and `T.Count = 2` reach them through a type parameter on .NET. Visual Basic 17.13 still reports BC30505 and BC37315. |

## Phase 49 — Operator implementations

Wave 9 row 3.

| Slice | Id | Done when |
| --- | --- | --- |
| 49a | VB-086 | Done. `docs/vbnext-vb086-syntax.md` locks implicit implementation by signature: an operator declared in a class or structure supplies the same operator of every implemented interface whose parameter and return types match after substitution, with no new syntax, and is emitted with method implementation records. Checked forms come from the interfaces' default bodies, and `++`, `--`, and `>>>`, which VB cannot declare, are supplied with the slice 9f form, a `Shared` function that implements `op_Increment`, `op_Decrement`, or `op_UnsignedRightShift`. No code change. |
| 49b | VB-086 | Done. On `vbnext`, a `Shared Operator` in a structure or class supplies the operators of the same metadata name, parameter types, and return type that its implemented interfaces declare, as 49a locks, emitted with method implementation records. A VB `Money` structure with `+`, `=`, and `<>`, a `Shared ReadOnly Property AdditiveIdentity` from 48a, and a `Shared Function op_Increment` from slice 9f implements `IAdditionOperators`, `IAdditiveIdentity`, `IEqualityOperators`, and `IIncrementOperators`, works with a generic `Sum`, `a = b`, and `T.op_Increment` through type parameters on .NET, and checked addition runs through the interface's default body. An operator with another signature, such as `Money + Integer`, does not implement `+`, which still reports BC37315. Visual Basic 17.13 still reports BC37315 for the interface's operators. |

## Phase 50 — Ref fields

Wave 9 row 4.

| Slice | Id | Done when |
| --- | --- | --- |
| 50a | VB-087 | Done. `docs/vbnext-vb087-syntax.md` locks `Private ByRef _value As Integer` in a `ByRef Structure`, set only in its `Sub New` with `_value = ByRef value` from a `ByRef` parameter of that `Sub New`, an array element, a class field, or a `ByRef` result, while a plain assignment writes through. `Private ByRef ReadOnly` refers without allowing writes. A structure that holds a ref field cannot be returned or assigned to a `ByRef` parameter, and ref fields need .NET 7 or later. No code change. |
| 50b | VB-087 | Done. On `vbnext`, `ByRef` declares a ref field in a `ByRef Structure`, `field = ByRef reference` in its `Sub New` sets it from the sources 50a allows, and reading, assigning, compound assigning, and passing it `ByRef` act on the referenced variable, on .NET 7 or later. A ref field outside a `ByRef Structure` or on a `Shared` field (BC30235), on an older runtime (BC37409), `= ByRef` outside `Sub New` or on another field (BC37410), from another source (BC37411), and a type mismatch (BC37412) are errors. Ref fields from other assemblies, such as C# `ref` fields, are still reported as unsupported. |
| 50c | VB-087 | Done. On `vbnext`, `Private ByRef ReadOnly` declares a ref field that cannot be written through, set from a `ReadOnly` field of a class or a `ref readonly` result as well. Assigning or compound assigning it reports BC30064, passing it `ByRef` passes a copy, and only `Dim ByRef ReadOnly` can refer to it. A plain ref field set from a `ReadOnly` field or a `ref readonly` result reports BC37413. The field is emitted with `IsReadOnlyAttribute`, so C# reads it as `ref readonly`. A plain ref field is written through even when the structure that holds it is a value, such as a function result. Fields of a class may be `Shared`. |
| 50d | VB-087 | Done. On `vbnext`, a structure that holds a ref field, by declaring one or through an instance field of such a structure, cannot be the return type of a `Function`, operator, or property (BC37414), or be assigned to a `ByRef` parameter or to a field of a structure reached through a `ByRef` parameter or `Me` (BC37415), as 50a locks. Only ref fields declared in Visual Basic count, so `Span(Of T)` can still be returned. A `Dim ByRef` local that refers to such a structure is not covered by the note and is not checked. |

## Phase 51 — Inline arrays

Wave 9 row 5. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 51a | VB-088 | Done. On `vbnext`, an element of a structure marked `<InlineArray(n)>` can be read and assigned with `buffer(i)`, the structure converts to `Span(Of T)` and `ReadOnlySpan(Of T)`, and `For Each` iterates its elements. A span is built as C# 12 builds it, with `MemoryMarshal.CreateSpan(Unsafe.As(Of TBuffer, T)(buffer), n)`, called directly instead of through a private helper method. `buffer(i)` indexes that span, so a variable index is checked at run time, and a constant index outside the buffer reports BC37417. A writable variable gives `Span(Of T)` and an assignable element, while a `ReadOnly` variable gives `ReadOnlySpan(Of T)`. The buffer must be a variable: indexing or iterating a value such as a function result reports BC37416, where C# allows reading it. Slicing with a range is not covered. |

## Phase 52 — IDE for wave 9

| Slice | Area | Done when |
| --- | --- | --- |
| 52a | Editor | Done. For the forms locked in phases 49 and 50: on `vbnext`, completion offers `ByRef` before a field of a `ByRef Structure`, `ReadOnly` after it, and `ByRef` after `=` in its `Sub New`, and none of them elsewhere or on 17.13. `ByRef`, `ReadOnly`, and `= ByRef` classify as keywords, and quick info shows a ref field as `ByRef` or `ByRef ReadOnly`. Phase 49 adds no keyword. |

## Phase 53 — `AddressOf` through type parameters

Wave 10 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 53a | VB-089 | Done. On `vbnext`, `AddressOf T.Parse`, where `T` is constrained to an interface that declares `Parse` as a shared abstract or shared virtual method, makes a delegate that calls the type argument's member, emitted with `constrained. ldftn` as C# 11 emits it. When the delegate's signature needs a relaxation stub, such as a `T` result returned as `Object`, the stub calls the member through `T` as slice 42a does. Visual Basic 17.13 still reports BC37314. |

## Phase 54 — Inline array values

Wave 10 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 54a | VB-090 | Done. On `vbnext`, `Make()(i)` and `For Each v In Make()` read the elements of an inline array that is a value, through a `ReadOnlySpan(Of T)` over a temporary. The temporary is never reused within the method, so a nested `Make(20)(Make(0)(1))` and nested loops over values read the right elements. Assigning an element of a value reports BC30068, and BC37416 is gone. Converting a value to a span with `Dim s As ReadOnlySpan(Of Integer) = Make()` is still not a conversion. |

## Phase 55 — Ref fields from metadata

Wave 10 row 3. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 55a | VB-091 | Done. On `vbnext`, a `ref` field declared in C# reads, assigns, compound assigns, and passes `ByRef` through the variable it refers to, including through a generic `ref struct`, and a `ref readonly` field, which C# marks with `IsReadOnlyAttribute`, reads but reports BC30068 when assigned, as phase 50 does for VB ref fields. Quick info shows them as `ByRef` and `ByRef ReadOnly`. Metadata fields now carry their ref kind and ref custom modifiers in place of the unsupported placeholder modifier, so field references emit and match by signature with them. Substituted and retargeted fields now pass the ref kind through, so a ref field of a generic VB `ByRef Structure` writes through as well. A structure with a ref field is managed, so it no longer satisfies an `unmanaged` constraint, and BC37332 is reported as C# reports CS8377; before, the placeholder's BC30656 stood in for that check. Visual Basic 17.13 still reports BC30656. Only ref fields declared in this compilation count for the slice 50d lifetime rules. |

## Phase 56 — `ByRef` local lifetime

Wave 10 row 4.

| Slice | Id | Done when |
| --- | --- | --- |
| 56a | VB-092 | Done. `docs/vbnext-vb092-syntax.md` locks that a write through a `Dim ByRef` local follows its referent: assigning a structure that holds a ref field to the local, or to a field of a structure reached through it, is BC37415 when the local refers to a `ByRef` parameter, or to a field reached through one or through `Me`, following `ByRef` locals in turn. No code change. |
| 56b | VB-092 | Done. On `vbnext`, the rules that 56a locks are checked: BC37415 is reported for `r = New Cell(local)` and `q.First = New Cell(local)` when `r` or `q` is a `Dim ByRef` local over a `ByRef` parameter, and for a `ByRef` local over such a local, while a `ByRef` local over a local of the method or a `ByVal` parameter may still be assigned. The declaration records what the local refers to, so the check runs where the write is bound. |

## Phase 57 — Returning ref field structures

Wave 10 row 5.

| Slice | Id | Done when |
| --- | --- | --- |
| 57a | VB-093, VB-094 | Done. `docs/vbnext-vb093-syntax.md` locks when a ref structure value refers to local storage: a span over a local, `ByVal`, `Me`, or temporary inline array, a `New` or call whose `ByRef` arguments or ref structure arguments do, and any local given such a value anywhere in the method. Such a value cannot be returned or assigned to a `ByRef` parameter or through `Me` (new BC37418), and BC37414 is lifted so that a function may return a structure that holds a ref field when it refers only to the caller's storage. No code change. |
| 57b | VB-093, VB-094 | Done. On `vbnext`, the rules that 57a locks are checked by a pass over each method body after binding, which finds the locals that hold a value over local storage before it reports, so a local returned in a loop before a later assignment is caught. BC37418 is reported for `Return New Cell(local)`, `Return New Cell(byValValue)`, `Return b` and `Return s.Slice(1)` over a local inline array, assigning the function name, and `target = b` into a `ByRef` span parameter. `Return New Cell(byRefValue)`, `Return New Cell(items(0))`, a span over an array, and a span over a `ByRef` inline array parameter may leave the method. BC37414 is removed. |

## Phase 58 — IDE for wave 10

| Slice | Area | Done when |
| --- | --- | --- |
| 58a | Editor | Done, with no change. Phases 56 and 57 lock rules and no syntax, so there are no new keywords to classify or complete. BC37418 reaches the editor as any compiler error does, and quick info already shows C# ref fields as `ByRef` and `ByRef ReadOnly` since slice 55a. |

## Phase 59 — `NameOf` unbound generics

Wave 11 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 59a | VB-095 | Done. On `vbnext`, `NameOf(List(Of))` and `NameOf(Dictionary(Of ,))` give the type's name, as C# 14 gives it for `nameof(List<>)`, including in a `Const`. The argument is parsed as `GetType` parses its type when it has a type argument list with no types, and bound as `GetType` binds an unbound type, so a wrong count reports BC32043. A qualified name such as `NameOf(System.Collections.Generic.List(Of))` is not covered. Visual Basic 17.13 still reports BC30182. |

## Phase 60 — Shared virtual interface members

Wave 11 row 2.

| Slice | Id | Done when |
| --- | --- | --- |
| 60a | VB-096 | Done. `docs/vbnext-vb096-syntax.md` locks `Shared Overridable` for a shared interface member with a default body, which a type may supply with `Shared ... Implements` or leave out, reached through a type parameter. No code change. |
| 60b | VB-096 | Done for `Function` and `Sub`. On `vbnext`, `Shared Overridable` with a body declares the member, emitted as a static virtual method that C# reads as `static virtual`. A type may supply its own with `Shared ... Implements` or leave it out, and `T.DefaultName()` reaches the type's member or the default body. `Shared Overridable` without a body, a plain `Shared` method with a body, and a call through the interface's name report BC30270, BC30270, and BC37314. A `Shared Overridable Property` is not done yet, because interfaces do not yet declare shared properties in VB. |

## Phase 61 — `ByRef ReadOnly` functions

Wave 11 row 3.

| Slice | Id | Done when |
| --- | --- | --- |
| 61a | VB-097 | Done. `docs/vbnext-vb097-syntax.md` locks `ByRef ReadOnly Function` for a `ref readonly` return, whose `Return` may also name a variable that cannot be written, and whose result callers read but cannot write through. `ByRef ReadOnly Property` keeps its meaning, so `ref readonly` properties are left for a later note. No code change. |
| 61b | VB-097 | Done. On `vbnext`, `ByRef ReadOnly Function` is emitted with the `InAttribute` required modifier on its return and `IsReadOnlyAttribute` on its return value, so C# and slice 35a read it as `ref readonly`, and the result cannot be written through: assigning it reports BC30068 and `Dim ByRef` over it BC37406, while `Dim ByRef ReadOnly` over it refers to the variable. `Return` may name a `ReadOnly` field, whose own address is returned, and reports BC30068 for a value. `IMethodSymbol.RefKind` and `IPropertySymbol.RefKind` now report `RefReadOnly` for any `ref readonly` member, and symbol display writes `ByRef ReadOnly Function`. |

## Phase 62 — `ByRef ReadOnly` parameters

Wave 11 row 4.

| Slice | Id | Done when |
| --- | --- | --- |
| 62a | VB-098 | Done. `docs/vbnext-vb098-syntax.md` locks `ByRef ReadOnly` parameters, emitted as C# `in`: read as `ReadOnly` variables in the body, passed by reference from a variable, and copied into a temporary from a value. No code change. |
| 62b | VB-098 | Done. On `vbnext`, `ByRef ReadOnly` parameters are emitted as C# emits `in`: the metadata `In` flag, `IsReadOnlyAttribute`, and the `InAttribute` required modifier on interface, virtual, and delegate members, so C# calls them with `in` and implements a VB interface member with an `in` parameter. In the body the parameter reads as a `ReadOnly` variable: assigning or compound assigning it reports BC30064, `Dim ByRef` over it BC37406, and a structure method called on it works on a copy. A caller passes a variable, including a `ReadOnly` field, by reference without a copy, and a value through a temporary. `ReadOnly` without `ByRef`, or on a lambda parameter, reports BC37419. `IParameterSymbol.RefKind` is `In` for these parameters; C# `in` parameters read from metadata are unchanged. |

## Phase 63 — IDE for wave 11

| Slice | Area | Done when |
| --- | --- | --- |
| 63a | Editor | Done. For the forms locked in phases 60 to 62: on `vbnext`, completion offers `ReadOnly` after a parameter's `ByRef` but not a lambda parameter's, `ReadOnly` and `Function` after a member's `ByRef`, `Function` after `ByRef ReadOnly`, and `Overridable` after `Shared` in an interface, and none of them on 17.13. The new forms classify as keywords, and quick info shows `ByRef ReadOnly Function` and `ByRef ReadOnly` parameters. `IMethodSymbol.ReturnsByRefReadonly` and `IPropertySymbol.ReturnsByRefReadonly` now report `ref readonly` members instead of always `False`. |

## Phase 64 — `in` parameters from metadata

Wave 12 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 64a | VB-099 | Done. On `vbnext`, methods, indexers, and delegates from another assembly whose `in` parameters carry the `InAttribute` required modifier are called as slice 62b calls `ByRef ReadOnly` parameters, including a `ReadOnly` field passed without a copy, and a `ByRef ReadOnly` parameter overrides or implements them, so C# calls the VB member through its own type. This covers C# abstract, virtual, and interface members and the VB members that slice 62b emits, read back from metadata. `in` and `ref readonly` parameters from metadata, which C# marks with `IsReadOnlyAttribute` or `RequiresLocationAttribute`, now report `RefKind.In` and display as `ByRef ReadOnly`. A plain `ByRef` parameter that overrides or implements a `ByRef ReadOnly` one, or the other way round, reports BC37420 or BC37421, as C# requires `in` to match; before, VB copied the modifier silently and the override could write through it. Visual Basic 17.13 still reports BC30657 and BC30643 for such members, and still copies a `ReadOnly` field passed to an `in` parameter. |

## Phase 65 — Qualified `NameOf` unbound generics

Wave 12 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 65a | VB-101 | Done. On `vbnext`, `NameOf(System.Collections.Generic.List(Of))` gives `"List"`, as slice 59a does for `NameOf(List(Of))`, including with `Global.`, an `Imports` alias, a nested type such as `NameOf(Dictionary(Of ,).KeyCollection)`, and in a `Const`. The name binds as `GetType` binds it, so a wrong count reports BC32043 and an unknown type BC30002, and the semantic model gives the unbound type. A member of an unbound type, such as `NameOf(List(Of).Count)`, which C# 14 accepts, is not covered and reports BC30002. Visual Basic 17.13 still reports BC30182. |

## Phase 66 — Lambdas for `ByRef ReadOnly` delegates

Wave 12 row 3. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 66a | VB-100 | Done. On `vbnext`, a lambda whose parameters have no modifiers, typed or not, converts to a delegate with `ByRef ReadOnly` parameters, declared in VB or C# with `in`, including as an argument, and those parameters read as `ReadOnly` variables in the lambda's body, as slice 62b's do in a method: assigning one reports BC30064, `Dim ByRef` over it BC37406, and a structure method called on it works on a copy. A lambda parameter written `ByRef` also takes `ReadOnly` from the delegate; before, it converted with a parameter that could write through the caller's reference. `ByVal` written on the parameter still reports BC36532, and `ReadOnly` written on it BC37419. The semantic model reports `RefKind.In` for such a parameter. |

## Phase 67 — `ByRef ReadOnly` operator operands

Wave 12 row 4. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 67a | VB-103 | Done. On `vbnext`, unary, arithmetic, comparison, and logical operators take `ByRef ReadOnly` operands, emitted as C# emits `in` operator parameters, and an operator expression, a compound assignment, and `AndAlso` over such an `And` pass them as slice 62b passes arguments: a variable or `ReadOnly` field by reference, a value through a temporary. C# operators with `in` parameters, and VB ones read back from metadata, are now operators. `ByRef` without `ReadOnly` still reports BC30651, as does `ByRef ReadOnly` on a conversion, `IsTrue`, or `IsFalse`, which VB calls without that argument passing; BC37419 is no longer reported beside BC30651. Such operators are not lifted to `Nullable` operands. Before `vbnext` they are not operators, so `a + b` still reports BC30452, while `op_Addition` can still be called by name. |

## Phase 68 — Shared interface properties

Wave 12 row 5. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 68a | VB-102 | Done. On `vbnext`, a VB interface declares `Shared MustOverride` properties, emitted as static abstract, and `Shared Overridable` properties with `Get` and `Set` bodies, emitted as static virtual, as slice 60b declares functions and subs; C# reads them as `static abstract` and `static virtual`. A type supplies them with `Shared ... Implements` as slice 48a lets it, or leaves out a `Shared Overridable` one, and `T.Zero` and `T.Label = ...` reach the type's property or the default body through a type parameter. `Shared Overridable` without a body reports BC30273, a type that leaves out a `Shared MustOverride` property BC37315, and access through the interface's name BC37314. Visual Basic 17.13 still reports BC30273 and BC30502. |

## Phase 69 — Interface operators

Wave 12 row 6.

| Slice | Id | Done when |
| --- | --- | --- |
| 69a | VB-104 | Done. `docs/vbnext-vb104-syntax.md` locks `Shared MustOverride Operator` for a shared abstract interface operator and `Shared Overridable Operator ... End Operator` for a shared virtual one, the spelling of phases 60 and 68, for every operator VB declares except conversions. No code change. |
| 69b | VB-104 | Done. On `vbnext`, `Shared MustOverride Operator` in a VB interface declares a static abstract operator and `Shared Overridable Operator ... End Operator` a static virtual one with its default body, which C# reads as `static abstract` and `static virtual`, implements, and calls. A type supplies them by signature as phase 49 does, or leaves out a `Shared Overridable` one, and `a + b`, `-a`, and `a = b` over a type parameter call the type's operator or the default body as phase 43 does. Operators in interfaces are now checked as in classes: pairs such as `<` with `>` report BC33033, and the containing-type rule accepts a type parameter constrained to the interface. A plain `Shared Operator` in an interface still reports BC30603, a conversion operator BC33013, and a type that leaves out a `Shared MustOverride` operator BC37315. Visual Basic 17.13 still reports BC30603 and BC33013. |

## Phase 70 — Read-only structure members

Wave 12 row 7.

| Slice | Id | Done when |
| --- | --- | --- |
| 70a | VB-105 | Done. `docs/vbnext-vb105-syntax.md` locks `ReadOnly Function` and `ReadOnly Sub` for read-only structure methods and `ReadOnly Get` for read-only getters, keeps `ReadOnly Property` as a property without a setter, and makes auto-implemented getters in structures read-only without a mark. No code change. |
| 70b | VB-105 | Done. On `vbnext`, `ReadOnly Function` and `ReadOnly Sub` in a structure, `ReadOnly Get`, and the `Get` of an auto-implemented structure property are emitted with `IsReadOnlyAttribute`, so C# and `IMethodSymbol.IsReadOnly` read them as `readonly` members, and C# `readonly` members from metadata read as read-only too. In such a member, assigning a field of `Me` reports BC30068, and a member that may change the structure, called on `Me` or on a structure field of `Me`, works on a copy, as C# does. A call to a read-only member on a `ReadOnly` field or a `ByRef ReadOnly` parameter passes the structure without a copy. `ReadOnly` on a `Shared` member or a class member reports BC30242, on `Set` or a class `Get` BC31099, and where `IsReadOnlyAttribute` is missing BC35000; an auto-implemented getter there stays as before. Visual Basic 17.13 still reports BC30242. |

## Phase 71 — IDE for wave 12

| Slice | Area | Done when |
| --- | --- | --- |
| 71a | Editor | Done. For the forms locked in phases 69 and 70, and the shared interface members of phase 68: on `vbnext`, completion offers `Function`, `Sub`, `Property`, and `Operator` after `Shared MustOverride` or `Shared Overridable` in an interface, where before it offered only `Async`; `Function` and `Sub` after `ReadOnly` in a structure but not in a class or after `Shared`; and `Get` after `ReadOnly` where a structure property's accessor starts, and none of them on 17.13. The new forms classify as keywords, and quick info and symbol display write `ReadOnly Function` for read-only methods, as C# writes `readonly` with the ref options. |

## Phase 72 — Calling `params` collections

Wave 13 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 72a | VB-106 | Done. On `vbnext`, a call passes separate arguments, or none, to a C# 13 `params` parameter of type `ReadOnlySpan(Of T)`, `Span(Of T)`, `List(Of T)`, or `IEnumerable(Of T)`, the collection types VB's own `ParamArray` takes, building the collection as VB does for its own, and a generic method infers `T` from those arguments. Where a library declares both `params T()` and `params ReadOnlySpan(Of T)`, as `String.Concat` and `Path.Combine` do, VB still picks the array overload, so existing calls do not change, and an overload with fixed parameters, such as `String.Format(format, arg0)`, still beats an expanded `params ReadOnlySpan(Of Object)`, as it beats an expanded array, including for interpolated strings. VB's own `ParamArray` of a collection type is now emitted with `ParamCollectionAttribute`, so C# calls it with separate arguments. `IParameterSymbol.IsParamsCollection` and `IsParamsArray` now tell the two apart, and symbol display writes `ParamArray` for both. Other collection types that C# 13 allows are not covered. Visual Basic 17.13 still reports BC30057 for separate arguments, and passes the collection itself, positionally or by name, as before. |

## Phase 73 — `NameOf` unbound generic members

Wave 13 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 73a | VB-113 | Done. On `vbnext`, `NameOf(List(Of).Count)`, `NameOf(System.Collections.Generic.Dictionary(Of ,).Keys)`, `NameOf(List(Of).Add)`, and `NameOf(List(Of).Enumerator.Current)` give the member's name, as C# 14 gives `nameof(List<>.Count)`, including in a `Const`. The qualifier binds as `GetType` binds it, and the last name is looked up in the generic type's definition; a nested type such as `NameOf(Dictionary(Of ,).KeyCollection)` still binds as a type. A member that does not exist reports BC30456 in place of the misleading BC30002 or BC31424, and one that is not accessible reports the usual accessibility error. |

## Phase 74 — `ByRef ReadOnly` conversions and lifting

Wave 13 row 3. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 74a | VB-112 | Done. On `vbnext`, `Widening` and `Narrowing` conversions, `IsTrue`, and `IsFalse` take `ByRef ReadOnly` operands, and they work in `CType`, `CInt`, assignments, `If` conditions, and `AndAlso` over such an `And`. An operator with `ByRef ReadOnly` operands lifts to `Nullable` operands, so `a + b` over `Vec?` gives `Nothing` when an operand is `Nothing`. C# conversions with `in` parameters from metadata are conversions. A value that the lowering of a lifted operator or conversion passes to a `ByRef ReadOnly` parameter is copied into a temporary that is freed after the call. `ByRef` without `ReadOnly` on any operator still reports BC30651. Before `vbnext` such a conversion still reports BC30311 where it would be used. |

## Phase 75 — Instance interface properties

Wave 13 row 4. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 75a | VB-109 | Done. On `vbnext`, an interface declares an instance property with `Get` and `Set` bodies, its default implementation, emitted as a virtual property that is not abstract, as interfaces already declare instance methods with a body. A class may supply its own with `Implements` or leave it out, a call through the interface reaches the class's property or the default body, and C# reads it as a default interface property. A property without a body stays abstract, and an abstract property with parameters no longer meets the auto-property check. A plain `Shared` property with a body reports BC30273, and a class that leaves out an abstract property BC30149. Visual Basic 17.13 still reports BC30603. |

## Phase 76 — Shared non-virtual interface members

Wave 13 row 5. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 76a | VB-110 | Done. On `vbnext`, a `Shared Function`, `Sub`, or `Property` with a body in an interface declares a static member that is not abstract or virtual, which C# reads and calls as a static interface member, called through the interface's name as `IFactory.Describe()` or `IFactory.Version`, as the rejected form of `docs/vbnext-vb096-syntax.md` keeps it. A type cannot implement it (BC30401), and reaching it through a type parameter reports BC32098, as C# reports for non-virtual static members. Visual Basic 17.13 still reports BC30270. |

## Phase 77 — Generic attributes

Wave 13 row 6. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 77a | VB-108 | Done. On `vbnext`, `<Tag(Of Integer)>` finds `TagAttribute(Of T)` without the `Attribute` suffix, as `<Tag>` finds `TagAttribute`, for simple and qualified names, so a generic attribute declared in C# or VB is applied as either `<Tag(Of Integer)>` or `<TagAttribute(Of Integer)>`, with named arguments. Declaring a VB generic attribute class and applying it with its full name already worked on `vbnext`. A type argument that uses a type parameter still reports BC32067, as C# 11 forbids. `SyntaxFacts.IsAttributeName` now also recognizes generic names. |

## Phase 78 — C# 14 extension members

Wave 13 row 7. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 78a | VB-107 | Done. On `vbnext`, an extension property that C# 14 declares, read-only or read-write, reads and writes as a property of the receiver, as `text.WordCount` and `text.Shout = "!"`, and a static extension property or method of a C# 14 extension block reads as a member of the extended type, as `String.Empty2` and `String.Repeat(3)`, as VB extension blocks already declare them. VB reads the extension block's declarations from the grouping type C# emits and calls the implementation methods C# emits beside it. Generic extension blocks, such as `extension<T>(List<T> list)`, and extension indexers are not covered. Visual Basic 17.13 still reports BC30456. |

## Phase 79 — Interface conversion operators

Wave 13 row 8.

| Slice | Id | Done when |
| --- | --- | --- |
| 79a | VB-111 | Done. `docs/vbnext-vb111-syntax.md` locks `Shared MustOverride` and `Shared Overridable` `Widening` and `Narrowing` `Operator CType` in interfaces, the phase 69 spelling, and lets a conversion between a type parameter and another type use the conversions its interface constraints declare, `Widening` implicitly and `Narrowing` explicitly, as VB classifies a class's conversions. No code change. |
| 79b | VB-111 | Done. On `vbnext`, `Shared MustOverride` and `Shared Overridable` `Widening` and `Narrowing` `Operator CType` declare static abstract and static virtual conversion operators in an interface that C# reads and uses, a structure or class supplies them by signature as phase 49 lets it, and a conversion between a type parameter and another type finds the conversions its interface constraints declare and calls them constrained to the type parameter, as `Dim result As T = n` and `CType(value, Integer)`. `Widening` converts implicitly and `Narrowing` only explicitly under `Option Strict On`. Such conversions, and any other call to a shared abstract or virtual interface member, inside an expression tree report BC36534, because the tree could only name the interface's own method. Visual Basic 17.13 still reports BC30603 and BC33013 for the declarations and does not search constraints for conversions. |

## Phase 80 — IDE for wave 13

| Slice | Area | Done when |
| --- | --- | --- |
| 80a | Editor | Done. For the wave 13 forms: on `vbnext`, completion offers `Widening` and `Narrowing` after `Shared MustOverride` or `Shared Overridable` in an interface, `Operator` after them, and `Get` and `Set` inside an interface property, and none of them on 17.13. `Function`, `Sub`, and `Property` after `Shared` in an interface were already offered. The new forms classify as keywords. Quick info shows a C# `params` collection parameter as `ParamArray values As IEnumerable(Of Integer)`, a C# 14 extension property as a property of the class that declares it, as VB's own extension properties show, and a generic attribute applied by its short name as the attribute class, as the full name shows. |

## Phase 81 — Other `params` collections

Wave 14 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 81a | VB-114 | Done. On `vbnext`, a call passes separate arguments, or none, to a C# 13 `params` parameter of a type that names a builder with `CollectionBuilderAttribute`, such as `ImmutableArray(Of T)`, built by the builder's `Create` from a `ReadOnlySpan(Of T)`; of a structure or class with a public parameterless constructor and an `Add` method, such as `HashSet(Of T)` or a collection that is not generic, created and filled with `Add`; of `ICollection(Of T)` or `IList(Of T)`, given a `List(Of T)` as C# gives one; or of `IReadOnlyCollection(Of T)` or `IReadOnlyList(Of T)`, given an array. The element type is the `T` of the one `IEnumerable(Of T)` such a class implements, and a generic method infers its type arguments from the elements. VB's own `ParamArray` takes the same types and C# calls it with separate arguments; `String`, and a class without `Add` such as `Stack(Of T)`, still report BC30050. Visual Basic 17.13 still reports BC30311 and BC30057 for the calls and BC30050 for the declarations. |

## Phase 82 — Compound assignment operators

Wave 14 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 82a | VB-115 | Done. On `vbnext`, `c += 5` calls the instance `operator +=` that C# 14 declares on `c`'s type, `op_AdditionAssignment`, and `-=`, `*=`, `/=`, `<<=`, and `>>=` call theirs, in place of `c = c + 5`, even where the type also declares `+`. `c` is a class instance, read once, so it may be a `ReadOnly` property, or a variable of a structure type, changed in place. With integer overflow checks on, the `checked` form is called where C# declares one. Where no such operator applies, as for a structure property, a value of another type, or VB's `&=`, `^=`, and `\=`, which C# has no operators for, `c = c + 5` applies as before. Visual Basic 17.13 still reports BC30452, and BC30657 for a call to `op_AdditionAssignment` by name. |

## Phase 83 — Extension operators

Wave 14 row 3. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 83a | VB-116 | Done. On `vbnext`, `a + b`, `-a`, `a = b`, and the other unary and binary operators find the operators that C# 14 extension blocks in scope declare, through the namespaces a file imports as extension methods are found, when the operand types and their constraints declare no operator of that kind, so a type's own operator still wins. An extension block applies when an operand converts to the type it extends by identity, reference, or boxing conversion, as a `Circle` reaches an operator for `Shape`, and its operators lift to `Nullable` operands as other operators do. VB reads the operator declarations from the grouping type C# emits and calls the static implementation methods beside it. Generic extension blocks are not covered. Without the import, and in Visual Basic 17.13, `a + b` still reports BC30452. |

## Phase 84 — Generic extension blocks

Wave 14 row 4. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 84a | VB-117 | Done. On `vbnext`, the extension properties, static extension properties, and static extension methods of a generic C# 14 extension block read as phase 78 reads blocks that are not generic: `numbers.Tail`, `List(Of Integer).Empty()`, and `List(Of String).Kind` for `extension<T>(List<T> list)`, `numbers.Size` and `values.Size` over a list and an array for `extension<T>(IEnumerable<T> items)`, and `(7).Self` for `extension<T>(T value) where T : struct`. The block's type arguments are inferred from the receiver or the type: from the type itself, else its nearest base type that matches, else the one interface that matches; the implementations C# emits are constructed with them, and a block whose constraints they do not satisfy does not apply, so `"text".Self` reports BC30456. Generic members of generic blocks, and operators of generic blocks, are not covered. Visual Basic 17.13 still reports BC30456. |

## Phase 85 — Ref structures for interface constraints

Wave 14 row 5. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 85a | VB-118 | Done. On `vbnext`, a `ByRef Structure` that implements an interface meets that interface constraint, as C# 13 checks it, because a ref structure cannot be boxed: `Generic.Use(New Wrapper())`, where C# declares `Use<T>(T value) where T : IDisposable, allows ref struct`, compiles, and the generic method calls the interface members on the structure. A `Structure` constraint is met as before. Where the type parameter does not allow ref structures, only BC37376 is reported, and a ref structure that does not implement the interface still reports BC32044. Visual Basic 17.13 still reports BC32044. |

## Phase 86 — `allows ref struct` type parameters

Wave 14 row 6.

| Slice | Id | Done when |
| --- | --- | --- |
| 86a | VB-119 | Done. `docs/vbnext-vb119-syntax.md` records that slice 7m already declares type parameters that take ref structures, as C# 13's `allows ref struct`, with `ByRef` in the constraint: `Function Echo(Of T As ByRef)(value As T) As T` and `Sub Close(Of T As {IDisposable, ByRef})(value As T)`. The wave 14 probe declared `Echo(Of T)` without it. `(Of ByRef T)`, which this slice first locked, is withdrawn so that VB has one spelling. No code change. |
| 86b | VB-119 | Done. No new code: a test checks that, on `vbnext`, `Echo(Of T As ByRef)` takes a `Span(Of Integer)` and an `Integer`, that `Close(Of T As {IDisposable, ByRef})` takes a `ByRef Structure` that implements `IDisposable`, with phase 85, and that C# reads the type parameter as `allows ref struct`. |

## Phase 87 — IDE for wave 14

| Slice | Area | Done when |
| --- | --- | --- |
| 87a | Editor | Done. For the wave 14 forms, which add no syntax: on `vbnext`, completion offers slice 7m's `ByRef` constraint after `As` and in a `{...}` constraint list, but not after `Class` or a `ByRef` already listed, and not on 17.13. Quick info and symbol display show the implementation of a C# 14 extension operator as an operator, `Operator VecOperators.+(a As Vec, b As Vec) As Vec`, where it showed the `op_Addition` method, and a generic extension property with the block's type argument substituted, `ReadOnly Property ListExtensions.Tail As Integer`. Compound assignment statements show no quick info, for C# 14 operators as for other operators. |

## Phase 88 — Interface member accessibility

Wave 15 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 88a | VB-120 | Done. On `vbnext`, an interface method or property with a body may be `Private`, emitted as an instance method that is not virtual and called only from the interface's other bodies, or `Friend` or `Protected`, emitted as default implementations, as C# 8 declares them, and `Public` may be written. A `Protected` member is called from the bodies of interfaces that inherit it; from elsewhere it reports BC30390, and a class cannot implement a `Private` member (BC30401). A member without a body that is not `Public` still reports BC30270 or BC30273, because a type must implement it. A body in an interface now reaches the members of the interfaces it inherits through the implicit `Me`, where it reported BC30469. C# reads the accessibility. Visual Basic 17.13 still reports BC30270. |

## Phase 89 — Shared interface fields and constructors

Wave 15 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 89a | VB-121 | Done. On `vbnext`, an interface declares `Shared` fields, including `Shared ReadOnly`, with or without an initializer, `Const` constants, and a `Shared Sub New`, which runs once before the interface's shared members are first used, after the field initializers, as C# 8 declares static fields, constants, and static constructors. Fields and constants of an interface are `Public` unless they say otherwise, and C# reads them. An initializer without a `Shared Sub New` is run by the shared constructor VB emits for it. Instance fields, as `Dim Other As Integer`, still report BC30602, and an instance `Sub New` BC30363. Visual Basic 17.13 still reports BC30602, BC30270, and BC30363. |

## Phase 90 — Interface custom events

Wave 15 row 3. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 90a | VB-122 | Done. On `vbnext`, an interface declares a `Custom Event` with an `As` clause and `AddHandler`, `RemoveHandler`, and `RaiseEvent` bodies. `AddHandler` and `RemoveHandler` are its default implementation, emitted as virtual accessors that C# subscribes through, so a class may leave the event out or supply its own `Custom Event ... Implements`, as C# 8 declares default event accessors. `RaiseEvent` stays a private helper of the interface that is not virtual, and a class's `RaiseEvent` does not implement it. A `Custom Event` without an `As` clause still reports BC31121, and a missing accessor BC31131 or BC31132, as in a class. Visual Basic 17.13 still reports BC31121. |

## Phase 91 — Lambda optional and ParamArray parameters

Wave 15 row 4. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 91a | VB-123 | Done. On `vbnext`, a lambda parameter with an `As` clause may be `Optional` with a constant default, and the last one `ParamArray` of a one-dimensional array, so `Dim f = Function(Optional x As Integer = 3) x * 2` calls as `f()` and `f(5)`, and `Function(ParamArray xs() As Integer) xs.Length` as `g()` and `g(1, 2, 3)`, through the anonymous delegate VB infers for the lambda, whose `Invoke` takes the default and the `ParamArray`, as C# 12 allows default values and `params` in lambdas. Lambdas whose defaults differ get different anonymous delegates. Converted to a delegate type such as `Func(Of Integer, Integer)`, the lambda takes that type's parameters. An `Optional` parameter without an `As` clause still reports BC33010, a missing default BC30812, a default that is not constant BC30059, a `ParamArray` that is not an array BC30050, and one that is not last BC30192. Visual Basic 17.13 still reports BC33010 and BC33009. |

## Phase 92 — Generic extension operators

Wave 15 row 5. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 92a | VB-124 | Done. On `vbnext`, the operators of a generic C# 14 extension block, such as `+`, unary `-`, and `=` in `extension<T>(Box<T>)`, apply to `Box(Of Integer)` and `Box(Of String)` operands, with `T` inferred from the first operand that matches the extended type as phase 84 infers it, and the implementation C# emits constructed with it, as phase 83 applies the operators of blocks that are not generic. They lift to `Nullable` operands. Operands that do not fit the constructed operator, as `Box(Of Integer) + Box(Of String)`, report BC30311. Visual Basic 17.13 still reports BC30452. |

## Phase 93 — Tuple type aliases

Wave 15 row 6. No new keyword. A new syntax node, `TypeAliasImportsClauseSyntax`, holds the alias and a type that is not a name, and `SimpleImportsClauseSyntax` stays as it is.

| Slice | Id | Done when |
| --- | --- | --- |
| 93a | VB-125 | Done. On `vbnext`, `Imports Pair = (Left As Integer, Right As Integer)` names a tuple type, with its element names, as C# 12 aliases any type, and `Dim p As Pair` declares one. An alias whose target starts with `(` parses as a `TypeAliasImportsClauseSyntax`, so `Imports MaybePair = (Integer, Integer)?` names a nullable tuple, and an alias may be a type argument, as in `List(Of Named)`. `GetDeclaredSymbol` on the clause returns the alias, and `GetAliasInfo` finds it where it is used. A duplicate alias still reports BC30572, and an undefined element type BC30002. Visual Basic 17.13 parses the clause as before and still reports BC30203. |

## Phase 94 — IDE for wave 15

| Slice | Area | Done when |
| --- | --- | --- |
| 94a | Editor | Done. For the wave 15 forms, only on `vbnext`: completion offers `Public`, `Private`, `Friend`, `Protected`, and `Protected Friend` for interface members, and `Friend` after `Protected`, `Optional` and `ParamArray` for lambda parameters, with only `Optional` after an optional one, and `Custom Event` in interfaces, with `Event` after `Custom`. Quick info on the alias in `Imports Pair = (Left As Integer, Right As Integer)` shows `(Left As Integer, Right As Integer)`, as C# shows a tuple alias in its `using` directive, and on an optional lambda parameter shows its default, `(parameter) x As Integer = 3`, as for a method's optional parameter. Visual Basic 17.13 offers none of these keywords. |

## Phase 95 — Aliases for predefined and array types

Wave 16 row 1. No new syntax: the alias uses phase 93's `TypeAliasImportsClauseSyntax`.

| Slice | Id | Done when |
| --- | --- | --- |
| 95a | VB-126 | Done. On `vbnext`, `Imports Num = Integer`, `Imports Ints = Integer()`, `Imports Grid = Integer(,)`, `Imports MaybeNum = Integer?`, `Imports MaybeDay = System.DayOfWeek?`, and `Imports Lists = System.Collections.Generic.List(Of String)()` name the type, as C# 12 aliases any type, and `Dim n As Num` declares one. An alias that starts with a predefined type keyword or `(`, or a name followed by `?` or `()`, parses as a `TypeAliasImportsClauseSyntax`, and a plain name stays a `SimpleImportsClauseSyntax`. As for any alias, the target binds without the file's other `Imports`, so a generic element type is written in full. Native and portable PDBs record the alias, where an alias of an array type made emit fail. Visual Basic 17.13 still reports BC30183 for a keyword and BC30205 for `()`. |

## Phase 96 — Tuple equality

Wave 16 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 96a | VB-127 | Done. On `vbnext`, `(a, b) = (c, d)` means `a = c AndAlso b = d`, and `(a, b) <> (c, d)` means `a <> c OrElse b <> d`, for two tuples of the same length, as C# 7.3 compares tuples. Both operands are evaluated once, left to right, before any element is compared. Each element uses its own `=` or `<>`, so `(1, 2) = (1L, 2L)` widens, nested tuples compare element by element, tuples longer than seven elements compare through `Rest`, and a `Nothing` in an `Integer?` element gives a `Boolean?` result, as `AndAlso` gives over lifted comparisons. `Case (1, 2)` matches a tuple in `Select Case`, and the comparison works in field initializers. Tuples of different lengths, and elements without `=`, still report BC30452, and inside an expression tree the comparison reports BC36534 once. Visual Basic 17.13 still reports BC30452. |

## Phase 97 — `With` on structures

Wave 16 row 3. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 97a | VB-128 | Done. On `vbnext`, `p With {.Y = 5}` copies any structure that is not a record, including tuples such as `t With {.Count = 3}`, and sets the named fields and properties on the copy, as C# 10 copies structures with `with`. The whole value is copied, so private fields carry over, the original does not change, `InitOnly` properties may be set, and `.X` in a value reads the copy. A member that is not there reports BC30456, a member set twice BC30989, a `ReadOnly` field BC30064, a `ReadOnly` property BC30526, and a method BC30990; a class that is not a record still reports BC37377. `New Point() With {...} With {...}` still parses the second `With` as part of the creation, so the creation needs parentheses. Visual Basic 17.13 still reports BC30205. |

## Phase 98 — `With` on anonymous types

Wave 16 row 4. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 98a | VB-129 | Done. On `vbnext`, `a With {.Y = 5}` on an anonymous type creates a new value of the same anonymous type, with the listed properties set and the others read from the original, as C# 10 copies anonymous types with `with`. `Key` properties may be set too, since the copy is a new value. The original is evaluated first, then the listed values in the order they are written, each converted to its property's type, and `.X` in a value reads the original. A property that is not there reports BC30456, a property set twice BC30989, and a value that does not convert BC30512 under `Option Strict On`. Visual Basic 17.13 still reports BC30205. |

## Phase 99 — Null-conditional compound assignment

Wave 16 row 5. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 99a | VB-130 | Done. On `vbnext`, `b?.Count += 1` and the other compound assignments, `-=`, `*=`, `/=`, `\=`, `^=`, `<<=`, `>>=`, and `&=`, evaluate `b` once and read and write the member only when `b` is not `Nothing`, as `b?.Name = value` already does and as C# 14 allows. When `b` is `Nothing`, the right side is not evaluated. Fields, properties, array elements such as `b?.Items(1) += 10`, and chains such as `b?.Inner?.Count += 1` work. Each `?.` in the target now binds as its own conditional access, which also fixes `b?.Inner?.Count = 1`: before, its operation tree failed the flow analysis checks. A `ReadOnly` property still reports BC30526, and a value that does not convert BC30512. A compound assignment that only a C# 14 `+=` operator supports is not tried through `?.`. Visual Basic 17.13 still reports BC30068. |

## Phase 100 — Array literals for collection types

Wave 16 row 6. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 100a | VB-131 | Done. On `vbnext`, a one-dimensional array literal such as `{1, 2, 3}` converts to a type with a collection initializer, such as `List(Of Integer)`, `HashSet(Of Integer)`, or a class of its own with `Add`, and to a type with a `CollectionBuilder`, such as `ImmutableArray(Of Integer)` and `ImmutableList(Of String)`, as C# 12 collection expressions build them, the way phase 81 builds `params` collections and the parenthesized `(1, 2, 3)` builds collections. It applies wherever the target type is known, as in `Dim`, assignment, `Return`, and field initializers, and `{}` builds an empty collection. Each element converts to the element type, so `{"text"}` for `List(Of Integer)` reports BC30512 under `Option Strict On`. A literal that already converts keeps that conversion, so arrays, spans, `IEnumerable(Of T)`, and `IList(Of T)` still get an array. A literal with more than one dimension, and a type that is not a collection, still report BC30311. An argument to a method still reported BC30311 here, as the parenthesized form did; phase 106 passes both forms as arguments. Visual Basic 17.13 still reports BC30311. |

## Phase 101 — IDE for wave 16

| Slice | Area | Done when |
| --- | --- | --- |
| 101a | Editor | Done. For the wave 16 forms, on `vbnext`: completion after `With {.` lists the members a copy can set, for a structure its writable fields and properties, for an anonymous type all its properties, `Key` ones included, and for a record its properties, leaving out members already set and offering nothing on 17.13. Quick info on the alias in `Imports Num = Integer` shows `Structure System.Int32`, and in `Imports Ints = Integer()` shows `Integer()`; an alias of a constructed type, such as `Integer?`, shows its definition, as for other aliases. Semantic classification no longer fails on an alias of a type that is not a name, which cast its clause to `SimpleImportsClauseSyntax` since phase 93, and colors such an alias as the structure, array, or tuple it names. The wave 16 forms classify as other VB code does. |

## Phase 102 — Spreads in array literals

Wave 17 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 102a | VB-133 | Done. On `vbnext`, `{..a, 3}` converted to a collection type or a one-dimensional array spreads the elements of `a`, as `(..a, 3)` does and as C# 12 spreads with `..`: into `List(Of Integer)` and other types with `Add` and `AddRange`, into `Integer()`, `IEnumerable(Of Integer)`, and the other read-only interfaces through an array, into `IList(Of Integer)` and `ICollection(Of Integer)` through a `List(Of Integer)`, into spans, and into `ImmutableArray(Of Integer)` through its collection builder. The source may be an array or a list. A spread with nothing to spread into, as in `Dim b = {..a}`, `Dim c As String = {..a}`, `Dim f As Object = {..a}`, or a two-dimensional array, reports BC37359 once, and a type without `AddRange`, such as `HashSet(Of Integer)`, reported BC30456, as the parenthesized form did, until phase 108. Visual Basic 17.13 does not parse `..a` and still reports BC30157. |

## Phase 103 — Nullable tuple equality

Wave 17 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 103a | VB-135 | Done. On `vbnext`, `=` and `<>` compare a nullable tuple with a tuple or another nullable tuple, on either side, and lift as VB lifts `=` and `<>` on nullable values: the result is a `Boolean?`, `Nothing` when either side is `Nothing`, so `n = (1, 2)` and `n = n` are `Nothing` for a `Nothing` tuple `n`, and otherwise the values compare element by element as phase 96 compares them. `If t = (1, 2) Then` takes the branch only when the result is `True`. C# instead treats two null tuples as equal and returns a `bool`; this slice keeps VB's rules, so that a lifted tuple comparison means what lifted `=` means everywhere else in VB. Tuples of different lengths still report BC30452. Visual Basic 17.13 still reports BC30452. |

## Phase 104 — Null-conditional nothing-coalescing assignment

Wave 17 row 3. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 104a | VB-134 | Done. On `vbnext`, `box?.Name ?= "x"` evaluates `box` once and, when `box` is not `Nothing`, applies `Name ?= "x"` to it, as C# 14 allows `??=` through `?.`: `Name` becomes `"x"` only when it is `Nothing`, and, as for any `?=` in this tree, `Name = If(Name, "x")` writes the value back otherwise. When `box` is `Nothing`, the value is not evaluated. Fields, properties, and chains such as `box?.Inner?.Name ?= "x"` work. The statement binds as a block that stores each receiver in a temporary and tests it with an `If`, because a conditional access around `?=` would read its receiver twice, which the flow analysis does not accept; the shared flow analysis code does not change. Visual Basic 17.13 still reports BC30068. |

## Phase 105 — Span receivers for extension methods

Wave 17 row 4. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 105a | VB-136 | Done. On `vbnext`, a one-dimensional array calls an extension method whose first parameter is `ReadOnlySpan(Of T)` or `Span(Of T)`, a `Span(Of T)` calls one on `ReadOnlySpan(Of T)`, and a `String` calls one on `ReadOnlySpan(Of Char)`, as C# 14 first-class spans do, with `T` inferred from the element type and the receiver converted to the span, so `a.FillWith(7)` through a `Span(Of Integer)` writes into the array. Span extensions are considered only when no other extension method of that name applies to the receiver, so code that binds today keeps its extension: `a.Contains(2)` still calls `Enumerable.Contains`, where C# 14 prefers `MemoryExtensions.Contains`. A multidimensional array or a type without such a conversion, such as `List(Of Integer)`, still reports BC30456. Visual Basic 17.13 still reports BC30456. |

## Phase 106 — Collection literals as arguments

Wave 17 row 5. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 106a | VB-132 | Done. On `vbnext`, `{1, 2}`, `(1, 2)`, `()`, and spreads such as `{..a, 9}` pass to a parameter of a collection type, such as `List(Of Integer)`, `HashSet(Of String)`, or `ImmutableArray(Of Integer)`, in module functions, instance methods, and extension methods, as C# 12 passes collection expressions. When overload resolution finds no applicable method, each such argument is built as the one parameter type at its position that can build it, and resolution runs again, so a call that resolves today keeps its overload: `Kind({1, 2})` still calls an `Integer()` overload over a `List(Of Integer)` one. Two collection overloads at the same position, such as `List(Of Integer)` and `HashSet(Of Integer)`, still report BC30518, a parameter whose type uses the method's type parameters, such as `List(Of T)`, reported BC36645 until phase 111 inferred `T` from the literal, elements that do not convert keep BC30311, and named arguments were not rebuilt until phase 109. Visual Basic 17.13 still reports BC30311. |

## Phase 107 — IDE for wave 17

| Slice | Area | Done when |
| --- | --- | --- |
| 107a | Editor | Done. For the wave 17 forms, on `vbnext`: quick info on a call whose collection literal argument picks an overload, such as `Count({1, 2})`, shows that overload, `Function M.Count(values As List(Of Integer)) As Integer (+ 1 overload)`, completion after an array lists the extension methods on `ReadOnlySpan(Of T)` and `Span(Of T)` it can call, such as `CountOf`, and not on 17.13, and quick info on such a call shows the extension on the span, `<Extension> Function ReadOnlySpan(Of Integer).CountOf(value As Integer) As Integer`. Both come from the binding of phases 105 and 106, so no editor code changes; the tests declare a small `ReadOnlySpan(Of T)` in their C# library, because the editor tests reference .NET Framework. |

## Phase 108 — Spreads into collections without `AddRange`

Wave 18 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 108a | VB-137 | Done. On `vbnext`, `{..a, 3}` and `(..a, 3)` spread into a collection type that has `Add` but not `AddRange`, such as `HashSet(Of Integer)` and `SortedSet(Of Integer)`, as C# 12 does: the elements are gathered in a `List(Of T)` and passed to the type's public constructor that takes an `IEnumerable(Of T)`, so a set drops repeated elements as its `Add` would. Types with `AddRange` keep it. A type with neither `AddRange` nor such a constructor still reports BC30456; C# adds each element with `Add` there, which a collection initializer here cannot express. Visual Basic 17.13 does not parse the spread. |

## Phase 109 — Collection literals as named arguments

Wave 18 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 109a | VB-139 | Done. On `vbnext`, `Join(separator:="-", values:={6, 7})`, `Join(values:=(8, 9), separator:="+")`, and `Join("/", values:={1, 2})` build each named collection literal as the type of the parameter its name selects, matched without regard to case, when no overload applies otherwise and exactly one such parameter type can build it, as phase 106 does for positional arguments. A name that matches no parameter still reports BC30272 and BC30455. Visual Basic 17.13 still reports BC30311. |

## Phase 110 — Collection literals in `If`

Wave 18 row 3. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 110a | VB-140 | Done. On `vbnext`, `If(flag, {1}, {2, 3})` converted to a collection type, in `Dim`, `Return`, and the other places a target type is known, builds each `{...}` or `(...)` branch as the target, as C# 12 target-types a conditional expression, so `If(flag, {1}, (2, 2, 3))` builds a `HashSet(Of Integer)`. A literal branch next to a branch of a collection type, as in `If(flag, items, {4, 5})` and `If(items, {7})`, builds as that type, so `If(items, {7})` falls back to a new list only when `items` is `Nothing`. An `If` that already widens to the target keeps its conversion, so an `Integer()` target still gets an array, while the narrowing from `Object` that a mixed `If({1}, (2, 3))` infers no longer fails at run time. Branches with no common type, such as `{1}` and `{"text"}`, still report BC36913. Visual Basic 17.13 still reports BC30311. |

## Phase 111 — Type inference from collection literal arguments

Wave 18 row 4. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 111a | VB-138 | Done. On `vbnext`, `Generic({1, 2})`, where `Generic(Of T)` takes a `List(Of T)`, a `HashSet(Of T)`, or another collection type whose one type argument is `T`, builds the literal as that type constructed with the literal's element type, from which `T` is inferred, as C# 12 infers from collection expressions, when no overload applies otherwise. The element type is the one VB gives the literal, so `Generic((1, 2L, 3))` infers `Long`, and `Generic({1, "a"})` infers `Object`, as `Dim x = {1, "a"}` gives `Object()`, where C# finds no best type. A second argument may fix `T` too, as in `Merge(first, {2, 3})`. An empty literal, a literal with a spread, and a parameter whose type argument is not just `T` still report BC36645. Visual Basic 17.13 still reports BC36645. |

## Phase 112 — IDE for wave 18

| Slice | Area | Done when |
| --- | --- | --- |
| 112a | Editor | Done. For the wave 18 forms, on `vbnext`: quick info on `Generic({1, 2})` shows the method constructed with the type argument the literal infers, `Function M.Generic(Of Integer)(values As List(Of Integer)) As Integer`, from the binding of phase 111. Left from phase 94, completion offers `Shared` and `Const` for interface members, for the shared members, fields, and constants of phases 76 and 89, but not `Const` after `Shared`, and neither on 17.13. Phases 108 to 110 add no syntax and need no other editor change. |

## Phase 113 — Positional parameters of inherited properties

Wave 19 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 113a | VB-142 | Done. On `vbnext`, in `Record Class Dog(Name As String, Breed As String)` that `Inherits Animal(Name)`, the parameter `Name` declares no property, because the nearest base type with a member of that name has an accessible instance property `Name` of the same type, as C# 9 reuses it, so `a With {.Name = "Max"}` through an `Animal` reference changes the one `Name` that `Dog` has, and neither BC40003 is reported. The synthesized `Deconstruct` reads inherited properties and hides the base `Deconstruct` as `Overloads`. So that dropping the second property loses no member from equality, a derived record's `Equals` also calls the base record's `Equals` through `MyBase`, its `GetHashCode` starts from the base hash code, and its `ToString` prints the base record's members first, `Puppy { Name = Bo, Breed = Pug, Age = 1 }`, for records that are not positional too. A parameter whose type differs from the inherited property's still declares its own property with BC40003, where C# reports an error, and a parameter that is not passed to the base constructor is dropped without a warning. Only records declared in Visual Basic count as base records. Visual Basic 17.13 does not parse records. |

## Phase 114 — Record `=` and `<>`

Wave 19 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 114a | VB-143 | Done. On `vbnext`, every record declares `Public Shared Overloads Operator =(left, right) As Boolean` and `<>`, emitted as `op_Equality` and `op_Inequality`, so C# code uses them as `==` and `!=`. For a record class `=` is `left Is right OrElse (left IsNot Nothing AndAlso left.Equals(right))`, as C# 9 defines `==`, so `Nothing` equals only `Nothing`; for a record structure it is `left.Equals(right)`, and a `Point?` operand lifts it the VB way, to `Nothing` when either side is `Nothing`. `<>` is `Not (left = right)`. A record that declares either operator with its own type for both operands gets neither, and its own operators keep VB's rule that they come in pairs. Visual Basic 17.13 does not parse records. |

## Phase 115 — Equality of records that inherit records

Wave 19 row 3. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 115a | VB-141 | Done. On `vbnext`, records of different runtime types are not equal, as in C# 9: every record class declares `Protected Overridable ReadOnly Property EqualityContract As Type`, which returns its own type and which a derived record overrides, not `Overridable` in a `NotInheritable` record that inherits no record. The typed `Equals(other As R)` is `Overridable`; a record that inherits no record compares `EqualityContract` with `other.EqualityContract`, and a derived record calls its base record's `Equals` through `MyBase`, as phase 113 does, and declares `NotOverridable Overrides Function Equals(other As Base) As Boolean`, which returns `Equals(CObj(other))`, so a comparison through a base reference reaches the derived members. So `New Animal("Rex").Equals(dog)`, `dog.Equals(New Animal("Rex"))`, and `animal = dogAsAnimal` are `False`, `dogAsAnimal.Equals(otherDogAsAnimal)` compares `Breed` too, and the hash code of a record that inherits no record includes its `EqualityContract`. Phase 113 brings the base record's members into `Equals`, `GetHashCode`, and `ToString`. C# 9 can now find the `EqualityContract`, `<Clone>$`, and copy constructor it needs to derive `record Cat(string Name, int Lives) : Animal(Name)` from a Visual Basic record, but still reports CS0115 for the `PrintMembers(StringBuilder)` it overrides, which Visual Basic records do not declare, VB-145. Visual Basic 17.13 does not parse records. |

## Phase 116 — `AddressOf` without a target type

Wave 19 row 4. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 116a | VB-144 | Done. On `vbnext`, with `Option Infer On`, `Dim handler = AddressOf Hello` infers VB's anonymous delegate type for the one method of that name, the type `Dim f = Sub() Hello()` already infers, chosen over C# 10's `Action` and `Func` so that `AddressOf` and lambdas agree: `Dim t = AddressOf Twice` gets `Function <generated method>(x As Integer) As Integer`, the same type `Function(x As Integer) x * 2` gets. The delegate keeps the method's `ByRef`, `Optional`, and `ParamArray` parameters, and the group may be an instance method, an extension method, or a generic method with its type arguments, as in `AddressOf Echo(Of String)`. A group with more than one method, including overloads and extension methods together, a generic method without type arguments, and a method that returns `ByRef` still report BC30581, as C# gives no natural type to such groups. Only `Dim` infers it; until phase 118, `Option Infer Off` and an `AddressOf` passed to `Object` or `[Delegate]` still reported BC30581. Visual Basic 17.13 still reports BC30581. |

## Phase 117 — IDE for wave 19

| Slice | Area | Done when |
| --- | --- | --- |
| 117a | Editor | Done. For the wave 19 forms, on `vbnext`: quick info on `a = b` between records shows the synthesized operator, `Operator Point.=(left As Point, right As Point) As Boolean`, and on `Me.EqualityContract` in a derived record shows `ReadOnly Property Dog.EqualityContract As Type`; completion offers `EqualityContract` inside a derived record but not after a record from outside, and offers the inherited `Name` after a derived positional record. Quick info on a local set from `AddressOf Twice` shows `t As 'a`, where `'a` is `Delegate Function (x As Integer) As Integer`, as for a lambda local, and completion offers `Invoke` after it, but not on 17.13. All of it comes from the binding of phases 113 to 116, so no editor code changes. |

## Phase 118 — `AddressOf` to `Object` and `[Delegate]`

Wave 20 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 118a | VB-146 | Done. On `vbnext`, `Dim o As Object = AddressOf Hello`, `Run(AddressOf Twice)`, where `Run` takes a `[Delegate]` or a `MulticastDelegate`, `CType(AddressOf Twice, Object)`, and `TryCast(AddressOf Twice, [Delegate])` create the anonymous delegate phase 116 infers and convert it, as a lambda converts to `Object`. As for a lambda, such a target is worse than any delegate type, so `Pick(AddressOf Hello)` still calls `Pick(a As Action)` over `Pick(o As Object)`. Under `Option Infer Off`, `Dim h = AddressOf Hello` now stores the delegate in an `Object`, as `Dim h = Sub() Hello()` does. Groups phase 116 gives no type, such as overloads, still report BC30581 and BC30939. Visual Basic 17.13 still reports both. |

## Phase 119 — `AddressOf` in `If` and array literals

Wave 20 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 119a | VB-147 | Done. On `vbnext`, the dominant type of `If(flag, AddressOf Hello, AddressOf Bye)` and of `{AddressOf Hello, AddressOf Bye}` counts each `AddressOf` as the anonymous delegate type phase 116 infers, as it counts a lambda, so both infer that type, as C# 10 infers `Action` for `flag ? Hello : Bye`. `AddressOf` and lambdas mix when their signatures and parameter names agree, as in `{AddressOf Twice, AddressOf Square, Function(x As Integer) x + 1}`. Methods with different signatures have no common type, as lambdas with different signatures have none: `Object` is assumed, and `Option Strict On` reports BC36912 and BC36914. Visual Basic 17.13 still reports BC36911, BC36717, and BC30581. |

## Phase 120 — Visual Basic records that inherit C# records

Wave 20 row 3. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 120a | VB-148 | Done. A class from metadata with an instance `<Clone>$` method without parameters is a record, as C# 9 recognizes one, so `IsRecord` is `True` for C# record classes, including generic ones, and stays `False` for C# record structures, which `With` already copies as structures, and for other classes. On `vbnext`, `Record Class VbDog(Name As String, Breed As String)` that `Inherits CsAnimal(Name)` therefore reuses the C# `Name`, overrides the C# `EqualityContract` without BC40005, seals an override of the C# `Equals(CsAnimal)`, chains `Equals` and `GetHashCode` to the C# record through `MyBase`, overrides its `<Clone>$`, and prints `VbDog { Name = Rex, Breed = Lab }`, so `New CsAnimal("Rex").Equals(dogAsAnimal)` is `False` both ways and `dogAsAnimal With {.Name = "Max"}` stays a `VbDog`. `tom With {.Name = "Kit"}` on a C# record copies it through its `<Clone>$` method and protected copy constructor, as for a Visual Basic record, instead of reporting BC37377, and `With` on a generic Visual Basic record, such as `Box(Of Integer)`, no longer reports BC30517. Printing a member whose type is a type parameter, as in `Box(Of Integer)`, showed nothing until phase 121. Visual Basic 17.13 does not parse records. |

## Phase 121 — C# records that inherit Visual Basic records

Wave 20 row 4. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 121a | VB-145 | Done. On `vbnext`, every record class declares `Protected Overridable Overloads Function PrintMembers(builder As StringBuilder) As Boolean`, `Private` and not `Overridable` in a `NotInheritable` record that inherits no record, which overrides the base record's, Visual Basic or C#, as C# 9 declares it. It calls `MyBase.PrintMembers(builder)` first and appends `, ` when that printed anything, appends `Name = ` and each public member as an `Object`, and returns whether it printed anything; a record without members of its own returns the base result. `ToString` builds `Name { `, calls `PrintMembers` and appends a space when it returns `True`, then `}`, in a `StringBuilder`; a record structure appends its members inline, as it has no `PrintMembers`. So `public record Cat(string Name, int Lives) : Animal(Name)` compiles against a Visual Basic `Animal` without CS0115, and a Visual Basic program prints `Cat { Name = Tom, Lives = 9 }`, compares it, and copies it with `With`. Because each member is appended as an `Object`, `Box(Of Integer)` prints `Box { Value = 5 }` instead of an empty value, and a member that is `Nothing` prints as empty instead of throwing `NullReferenceException`. A record without members prints `Empty { }`, as in C#, instead of `Empty {  }`. Visual Basic 17.13 does not parse records. |

## Phase 122 — IDE for wave 20

| Slice | Area | Done when |
| --- | --- | --- |
| 122a | Editor | Done. For the wave 20 forms, on `vbnext`: quick info on a local set from `If(flag, AddressOf Hello, AddressOf Bye)` shows `pick As 'a`, and on one set from `{AddressOf Hello, AddressOf Bye}` shows `handlers As 'a()`, where `'a` is `Delegate Sub ()`; quick info on `Me.PrintMembers` in a derived record shows `Function Dog.PrintMembers(builder As Text.StringBuilder) As Boolean (+ 1 overload)`, the overload count Visual Basic shows for any declared `Overrides` method; and completion offers `PrintMembers` inside a derived record but not after a record from outside. Quick info on a C# record from metadata shows `Class CsAnimal`, as for a Visual Basic record, `Class Animal`. All of it comes from the binding of phases 118 to 121, so no editor code changes. |

## Phase 123 — `IEquatable(Of T)` on records

Wave 21 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 123a | VB-150 | Done. On `vbnext`, every record class and record structure lists `IEquatable(Of R)` among its interfaces, and its synthesized `Equals(other As R)` implements `IEquatable(Of R).Equals`, as C# 9 records implement `IEquatable<R>`. So `Same(New Point(1, 2), New Point(1, 2))`, where `Same(Of T As IEquatable(Of T))`, takes a record structure, a record class, or a generic record, and a call through `IEquatable(Of Animal)` on a `Dog` still keeps records of different runtime types apart. A derived record implements `IEquatable(Of Dog)` as well as the `IEquatable(Of Animal)` it inherits. Until phase 128, a record that declared its own `Equals(other As R)` had to add `Implements IEquatable(Of R).Equals`, as any Visual Basic implementation must, or it got BC30149 at the record's name. Visual Basic 17.13 does not parse records. |

## Phase 124 — Unread positional parameters

Wave 21 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 124a | VB-151 | Done. On `vbnext`, a positional parameter that declares no property, because the record declares a member of that name or reuses an inherited property, and that neither an `Inherits` argument nor a field or property initializer of the record names, gets the new warning BC42516, "Parameter 'Owner' is never read. Initialize the member named 'Owner' from it, as in '= Owner', or pass it to the base record.", as C# 9 reports CS8907. So `Record Class Account(Id As Integer, Owner As String)` with its own `Public Property Owner As String` warns, `Public Property Owner As String = Owner` and `Public Count As Integer = Count` keep the value without a warning, and a derived record that passes `Inherits Animal("fixed")` instead of `Inherits Animal(Name)` warns about `Name`. The check reads the names in those places, so `Me.Owner` does not count as reading the parameter. Visual Basic 17.13 does not parse records. |

## Phase 125 — Lambda return types from `AddressOf`

Wave 21 row 3. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 125a | VB-149 | Done. On `vbnext`, a single-line lambda that returns `AddressOf Hello`, or `(AddressOf Twice)`, infers the type phase 116 infers as its return type, so `Dim factory = Function() AddressOf Hello` can be called as `factory()()`, as C# 10 infers `Func<Action>`, and `Pick(Function() AddressOf Twice)`, where `Pick(Of R)` takes a `Func(Of R)`, infers `R` as that delegate type. A multi-line lambda's `Return AddressOf Twice` infers it through the dominant type, as phase 119 made possible. A group with more than one method, such as an overloaded `Log`, still infers `Object` and reports BC30581. Visual Basic 17.13 still infers `Object` and reports BC30581 and BC30454. |

## Phase 126 — IDE for wave 21

| Slice | Area | Done when |
| --- | --- | --- |
| 126a | Editor | Done. For the wave 21 forms, on `vbnext`: quick info on a local set from `Function() AddressOf Hello` shows `factory As 'a`, where `'a` is `Delegate Function () As 'b` and `'b` is `Delegate Sub ()`, and completion offers `Invoke` after `factory().`; quick info on `Same(New Point(1, 2), New Point(1, 2))`, where `Same(Of T As IEquatable(Of T))`, shows `Function M.Same(Of Point)(a As Point, b As Point) As Boolean`, as the record now meets the constraint. BC42516 reaches the editor as any compiler warning does. All of it comes from the binding of phases 123 to 125, so no editor code changes. |

## Phase 127 — Records under a sealed `ToString`

Wave 22 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 127a | VB-152 | Done. On `vbnext`, a record whose nearest inherited `ToString()` is `NotOverridable`, declared in Visual Basic as `NotOverridable Overrides` or in C# 10 as `sealed override`, declares no `ToString`, as C# 10 does, so `Record Class Derived(Id As Integer, Extra As String)` that `Inherits SealedBase(Id)` compiles without BC30267 and prints `SealedBase#1` through the base `ToString`, and so does a record two levels down. Such a record still declares `PrintMembers`, which chains to the base record's, so `PrintMembers(builder)` writes `Id = 1, Extra = x`. Visual Basic 17.13 does not parse records. |

## Phase 128 — Declared typed `Equals` on records

Wave 22 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 128a | VB-153 | Done. Settled: a record's declared `Equals(other As R)` implements `IEquatable(Of R).Equals` without an `Implements` clause, as in C# 9, because the record declares `IEquatable(Of R)` itself. On `vbnext`, an instance method of a record class or structure named `Equals` that takes one `R`, not `ByRef`, and returns `Boolean`, and has no `Implements` clause, implements it, so `Record Class Loose` with its own `Public Overloads Function Equals(other As Loose) As Boolean` compiles without BC30149, and a call through `IEquatable(Of Loose)` and the record's `=` reach the declared method. An `Implements IEquatable(Of R).Equals` clause still works, and other overloads of `Equals` implement nothing. Declaring an `Equals` or a `Deconstruct` beside the synthesized ones also no longer fails in emit, where unifying the metadata names of a member's overloads reached the synthesized members. Visual Basic 17.13 does not parse records. |

## Phase 129 — IDE for wave 22

| Slice | Area | Done when |
| --- | --- | --- |
| 129a | Editor | Done. For the wave 22 forms, on `vbnext`: quick info on `d.ToString()`, where `d` is a record under a `NotOverridable` base `ToString`, shows the base method, `Function SealedBase.ToString() As String (+ 1 overload)`, and completion still offers `PrintMembers` inside such a record. A record's declared `Equals(other As R)` no longer gets the BC30149 squiggle, as the compiler of phase 128 reports none. All of it comes from the binding of phases 127 and 128, so no editor code changes. |

## Phase 130 — `[Delegate]` and `MulticastDelegate` constraints

Wave 23 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 130a | VB-154 | Done. On `vbnext`, `[Delegate]` and `MulticastDelegate` can constrain a type parameter, as C# 7.3 allows, so `Combine(Of T As [Delegate])(a As T, b As T) As T` compiles, `Combine(Of Action)(...)` combines two lambdas, `Combine(New Action(AddressOf Hello), New Action(AddressOf Hello))` infers `T` as `Action`, and `Function MethodName(Of T As MulticastDelegate)(d As T)` reads `d.Method`. `Combine(Of Integer)` reports BC32044, as a type argument that does not derive from the constraint does, and `{Structure, [Delegate]}` reports BC32108, as `Structure` with any class constraint does. `Object`, `ValueType`, and `Array` still report BC32061. Visual Basic 17.13 still reports BC32061. |

## Phase 131 — IDE for wave 23

| Slice | Area | Done when |
| --- | --- | --- |
| 131a | Editor | Done. For the wave 23 forms, on `vbnext`: quick info on `Combine(New Action(AddressOf Hello), New Action(AddressOf Hello))`, where `Combine(Of T As [Delegate])`, shows `Function M.Combine(Of Action)(a As Action, b As Action) As Action`, and completion after a parameter of type `T As [Delegate]` offers the members of `[Delegate]`, such as `DynamicInvoke`. It comes from the binding of phase 130, so no editor code changes. |

## Wave 24 — hardening

Wave 24 adds no language features. It checks the `vbnext` forms of waves 1 to 23 where the per-slice loop does not: on CoreCLR, through the operation trees and control flow graphs that analyzers read, and in Visual Studio.

### Phase 132 — CoreCLR runs

| Slice | Area | Done when |
| --- | --- | --- |
| 132a | Compiler tests | Done. The Syntax, Semantic, Symbol, and Emit suites run on `net10.0` as well as `net472`, which runs the tests marked `CoreClrOnly`, those that need .NET 7 or later, in about 40 Emit test files. Two of them failed, both in the tests: `ReadOnlyMembersDoNotChangeTheStructure` expected IL that displays `Function Point2.Length()`, from before read-only structure members displayed as `ReadOnly Function`, and `CSharpRecord_DerivesFromAVisualBasicRecord` compiled its C# record against `mscorlib` while the Visual Basic record it derives from used the CoreCLR references, so C# reported CS8869. Both now pass on both runtimes; apart from `CodepageOptionUnicodeMembers01`, as on `net472` until slice 133b, every test passes on `net10.0`. |

### Phase 133 — Operation trees and control flow

| Slice | Area | Done when |
| --- | --- | --- |
| 133a | IOperation | Done. One test binds an `Imports` tuple alias, tuple `=` and `<>`, nullable tuple `=`, `With` on a structure and on an anonymous type, `?.` compound and `?=` assignment, collection literals with spreads into `List(Of T)` and `HashSet(Of T)`, as positional, named, and inferred arguments, and in `If`, an `Optional` lambda parameter, record `=`, `<>`, and `With`, and `AddressOf` in `Dim`, to `Object`, in `If`, in an array literal, and returned from a lambda, then checks the operation tree and control flow graph of each method and lists every `OperationKind.None`. Tuple `=` and `<>`, including the lifted comparison of nullable tuples, bound to a sequence that the operation factory reported as `None`; they now report `ITupleBinaryOperation` with the two operands, as C# reports `==` and `!=` on tuples, recognized from the sequence that stores the operands before comparing their elements. `With` on a structure or an anonymous type still reports `None`, a known limitation, as the copy is a sequence of a temporary and member assignments for which C# reports `IWithOperation`; the test locks that list to exactly those two forms. Every other form already maps to an existing operation. |
| 133b | IOperation | Done. `MethodTests.CodepageOptionUnicodeMembers01`, which failed in every run of the Symbol suite since target-typed `New` and was taken for a code page problem, failed because its `Return New à–¾(Ÿü)`, whose `–` ends the type name, parses as `New` without a type, as target-typed `New` is written; the return type `à–¾` is an error type, so no conversion binds it, and the placeholder that waits for a target type reached the operation tree, where the control flow graph builder asserts on placeholders it does not know. Such a placeholder, for a `New` whose type is missing, is now an `IInvalidOperation`, as an expression that failed to bind, so `Return New(1)` to an undefined type, `Dim x As Undefined = New(2)`, and the code page test build their control flow graphs, and every suite passes. |

### Phase 134 — Visual Studio smoke tests

| Slice | Area | Done when |
| --- | --- | --- |
| 134a | Visual Studio | Done. With the extensions deployed after wave 22, `vbnext\Start-VbNextVisualStudio.ps1` opens `HelloVbNext` in the `RoslynDev` instance of Visual Studio 2026 Insiders, and the Error List shows 0 errors and 0 warnings for the solution, under Build + IntelliSense, across its 22 files with the `vbnext` forms of waves 5 to 22. In `WaveTwentyTwo.vb`, `Record Class`, `NotOverridable Overrides`, and the records' members classify as in source, CodeLens counts their references, quick info on `Matches(New Sku("ab-1"), New Sku("AB-1"))` shows `Function WaveTwentyTwo.Matches(Of Sku)(a As Sku, b As Sku) As Boolean`, and completion after `vip.`, a `VipBadge`, lists `Deconstruct`, `Equals`, `GetHashCode`, `GetType`, `Level`, `Name` once, and `ToString`, without the protected `EqualityContract` and `PrintMembers`. In `WaveTwenty.vb`, quick info on `pick`, set from `If(..., AddressOf Dbl, AddressOf Inc)`, shows `pick As 'a`, where `'a` is `Delegate Function (value As Integer) As Integer`, and CodeLens counts the `AddressOf` uses of `Inc`. The wave 23 constraint has no sample yet, so it is covered by the editor tests of phase 131. |

## Wave 25

Wave 25 takes the one gap that wave 24 left open, VB-155, then returns to the syntax proposals that earlier waves deferred.

### Phase 135 — Operations for `With` on structures and anonymous types

Wave 25 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 135a | VB-155 | Done. `spot With {.X = .Y + 1}` on a structure and `anon With {.B = 3}` on an anonymous type report `IWithOperation`, as C# reports `with` on both, instead of `OperationKind.None`: the operand is the original, the clone method is `Nothing`, and the initializer assigns each listed member of the implicit receiver, with `.Y` in a value of a structure copy reading the implicit receiver too, so no synthesized temporary appears in the tree, and `GetOperation` on the `With` returns it. The operation factory recognizes the sequence that phases 97 and 98 bind, which stores the original in a temporary, and those sequences are no longer compiler generated. An anonymous type's `With` whose value reads the original, as `anon With {.B = .A + 10}` does, still reports `OperationKind.None`, because C# cannot read the original in that initializer, so the control flow graph builder has no receiver there. |

### Phase 136 — Deferred syntax proposals

| Slice | Id | Done when |
| --- | --- | --- |
| 136a | VB-051 | Done. After wave 24, every syntax proposal is either implemented or rejected except VB-051, concise lambdas. Reviewed again against `docs/vbnext-vb051-syntax.md`: `_.Name` collides with line continuation, `Fn(c) c.Name` with an invocation followed by an index, and a leading `.Name` with the object of a `With` block, and no other spelling has been proposed. It stays deferred; `Function(c) c.Name` stays the spelling. |

## Wave 26

### Phase 137 — `NameOf` of parameters in attributes

Wave 26 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 137a | VB-156 | Done. On `vbnext`, `NameOf(value)` in an attribute on a method, on one of its parameters, or on its return type finds the method's parameter `value`, as C# 11 finds it, so `<NotNullIfNotNull(NameOf(value))>` on a parameter or a return type and `<Note(NameOf(count))>` on a method compile and store the parameter's name, and the semantic model gives the parameter for the `NameOf` argument. The attribute binders of such methods, for compilation and for the semantic model, look the method's parameters up only for a lookup inside a `NameOf` argument, so `<Note(text)>` still reports BC30451, and so does `NameOf(value)` in an attribute on a field. Visual Basic 17.13 still reports BC30451. |

### Phase 138 — Index and range on lists and strings

Wave 26 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 138a | VB-157 | Done. On `vbnext`, `list(^1)` and `s(^1)` index from the end of any type with a `Count` or `Length` and an `Integer` indexer, and `list(1..3)` and `s(1..3)` slice any type with a `Count` or `Length` and a `Slice(start, length)` method, and a `String` through `Substring`, evaluating the receiver once, as C# 8 does. `list(^1) = 40` writes through the indexer. `List(Of T)` slices only on .NET 8 or later, where it has `Slice`. A type with no `Count` or `Length` still reports BC37358, and a type with no `Slice` still reports BC37359. Visual Basic 17.13 still reports BC37358 and BC37359. |

### Phase 139 — IDE for wave 26

| Slice | Area | Done when |
| --- | --- | --- |
| 139a | Editor | Done. For the wave 26 forms, on `vbnext`: quick info shows the parameter that `NameOf(count)` in an attribute names and the type of `s(1..3)`, classification marks that `count` as a parameter, and completion offers element members after `values(^1).` and string members after `s(1..3).`. Completion inside `NameOf(` in an attribute on a method offers the method's parameters, because the semantic model now treats a position inside the parentheses of a `NameOf` as a lookup for `NameOf`, and the attribute binder lists the parameters there. Visual Basic 17.13 still does not offer them. |

## Wave 27

### Phase 140 — Index and range values

Wave 27 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 140a | VB-158 | Done. On `vbnext`, where the framework declares `System.Index` and `System.Range`, `^1` is an expression of type `Index` and `1..3`, `..2`, and `^2..` are expressions of type `Range` wherever an expression may appear, as in C# 8, so `Dim i As Index = ^1`, `Dim j = ^2`, `Dim r As Range = 1..3`, `(^3).Value`, an argument for an `Index` or `Range` parameter, overload resolution between `Integer`, `Index`, and `Range` parameters, and an expression tree lambda that returns `^1` compile and run. A value that no index or slice consumes becomes `New Index(n, True)` or `New Range(start, end)`. An index or slice still consumes `arr(^1)` and `s(1..3)` directly. Where no conversion to the target exists, `Dim x As Integer = ^1` still reports BC37358 and `Dim y As String = 1..2` BC37359, and an argument reports BC30311, "Value of type 'System.Index' cannot be converted to 'Integer'". Visual Basic 17.13 still reports BC37358 and BC37359. |
| 140b | VB-158 | Done. On `vbnext`, an index or slice of an array, a span, or a phase 138 type takes a value of type `Index` or `Range`, and a range takes a bound of type `Index`, so `arr(i)`, `list(i)`, `s(i)`, `span(i)`, `arr(r)`, `list(r)`, `s(r)`, `span(r)`, `arr(fromStart..i)`, `s(i..)`, and `span(..i)` with variables compile and run as `arr(^1)` and `s(1..3)` do, as in C# 8; `arr(i) = 40` and `list(i) = 30` write through. An index is `i.GetOffset(length)`, and a range is stored once and sliced from `r.Start.GetOffset(length)` to `r.End.GetOffset(length)`, so `Make()(Last())` calls each function once. A type whose default property itself takes an `Index` or a `Range` binds that property instead of the pattern, as C# 8 does. The semantic model gives the variable for `i` in `list(i)` and `r` in `s(r)`. |

### Phase 141 — Range on types without an indexer

Wave 27 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 141a | VB-159 | Done. On `vbnext`, `mem(1..3)` slices a `Memory(Of T)` or a `ReadOnlyMemory(Of T)`, and any type with a `Count` or `Length` and a `Slice(start, length)` method, though it has no default property, as C# 8 slices it, with a range written in place or a `Range` value, so `mem(r)`, `ro(^2..)`, `c(..^3)`, `Make()(1..^1)`, which calls `Make` once, and `(Held)(2..)` through a property compile and run. An index from the end on such a type still reports BC30367, "Class 'Chunk' cannot be indexed because it has no default property", because it has no indexer. |

### Phase 142 — `NameOf` of property parameters in attributes

Wave 27 row 3. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 142a | VB-160 | Done. On `vbnext`, `NameOf(key)` in an attribute on a property with parameters or on one of its parameters, such as `Default ReadOnly Property Item(<Note(NameOf(key))> key As String)`, finds the parameter `key`, as C# 11 finds an indexer's parameters, and `NameOf(count)` on one parameter finds another. The semantic model gives the parameter for `NameOf` in attributes on a property, its parameters, and the parameters of a `Delegate` declaration, as compilation already did for delegates. A default property checks that it has a required parameter once its parameters are stored, because that check binds their attributes, so `Default ReadOnly Property Item(Optional key As String = Nothing)` still reports BC31048. Outside `NameOf`, `<Note(key)>` still reports BC30451. Visual Basic 17.13 still reports BC30451. |

### Phase 143 — IDE for wave 27

| Slice | Area | Done when |
| --- | --- | --- |
| 143a | Editor | Done. For the wave 27 forms, on `vbnext`, against .NET 6 or later: quick info shows `fromEnd As Index` for `Dim fromEnd = ^1`, `part As Memory(Of Integer)` for `Dim part = mem(r)`, and the parameter that `NameOf(key)` names in an attribute on a property parameter and `NameOf(value)` on a `Delegate` parameter; completion offers `IsFromEnd` after an `Index` value, `Start` after a `Range` value, `Span` after `mem(1..3).`, and the parameters inside `NameOf(` in those attributes; and classification marks those `NameOf` arguments as parameters. No editor code changes. |

## Wave 28

### Phase 144 — Lifted index and range

Wave 28 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 144a | VB-161 | Done. On `vbnext`, with `n As Integer?`, `^n` is an `Index?` and `..n`, `n..`, `1..n`, `^n..`, and a range with an `Index?` bound are a `Range?`, as C# 8 lifts them: the value is `Nothing` when an operand is `Nothing`, and otherwise the `Index` or `Range` of phase 140, so `^n` prints `^2` and `..n` prints `0..2`. Every operand is evaluated once, in order, even when another is `Nothing`, so `Count(none)..Count(3)` calls `Count` twice. An index or slice does not take a lifted value: `arr(^n)` reports BC30311, "Value of type 'System.Index?' cannot be converted to 'Integer'", and `s(..n)` the same for `System.Range?`, as C# reports. Visual Basic 17.13 still reports BC37358 and BC37359. |

### Phase 145 — IDE for wave 28

| Slice | Area | Done when |
| --- | --- | --- |
| 145a | Editor | Done. For the wave 28 forms, on `vbnext`, against .NET 6 or later: quick info shows `maybe As Index?` for `Dim maybe = ^n` and `span As Range?` for `Dim span = ..n` with `n As Integer?`, and completion offers `HasValue` after both. No editor code changes. |

## Wave 29

### Phase 146 — Operations for index and range

Wave 29 row 1. No new syntax, and no editor slice, because operations add no syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 146a | VB-162 | Done. On `vbnext`, where the framework declares `System.Index` and `System.Range`, `^1` that no index consumes is an `IUnaryOperation` of kind `Hat` and type `Index`, lifted to `Index?` for `^n` of a nullable `n`, and `1..^n`, `..2`, and `(3..)` are an `IRangeOperation` of type `Range`, lifted to `Range?` for a nullable bound, as C# reports them, with the `Range` member that C# names: the constructor for `1..^n`, `EndAt` for `..2`, and `StartAt` for `(3..)`. The operands are the bounds as bound, so an `Integer` bound is not wrapped in a conversion to `Index`. A control flow graph builds for them. Without `System.Index`, or in an error, they stay `OperationKind.None`. |
| 146b | VB-162 | Done. On `vbnext`, where the framework declares `System.Index` and `System.Range`, `list(^1)`, `list(i)`, `s(1..3)`, `span(^2)`, `span(r)`, `mem(1..2)`, and `Make()(^1)` are an `IImplicitIndexerReferenceOperation`, as C# reports them, with the receiver as written, the `^1`, range, or `Index` or `Range` argument as written, the `Count` or `Length` property, and the default property, `Item`, `Slice`, or `Substring`; `list(^1) = 4` is one as an assignment target. `arr(^1)` and `arr(i)` stay an `IArrayElementReferenceOperation`, with the index as written. To keep them, the binder wraps the offset an index takes in a `BoundIndexOffset` and a slice by the pattern in a `BoundPatternSlice`, which hold the source receiver and argument beside the value they bind to; lowering and flow analysis use only the value, and the semantic model records the `^1` and range so that they give their operations and types. Flow analysis now also reads the operands of `^n` and `a..b` that no index consumes. A control flow graph builds for them. |

## Wave 30

### Phase 147 — Empty slots in `For Each` deconstruction

Wave 30 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 147a | VB-164 | Done. On `vbnext`, `For Each (k, ) In pairs`, `For Each (, v) In pairs`, `For Each (a, , c) In triples`, and `Await Each (, word) In stream` skip the empty slot, as slice 5c skips it in `Dim (x, , z) = point`; the slot still counts toward the tuple length, and a type deconstructed by `Deconstruct` gets a temporary for it, so `For Each (x, ) In points` and `For Each (, y As Long) In points` compile and run. Visual Basic 17.13 still reports BC30451 and BC30201. |

### Phase 148 — Deconstruction into properties, fields, and array elements

Wave 30 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 148a | VB-165 | Done. On `vbnext`, `(box.Width, box.Height, cells(1), spot.X, spots(1).Y, list(0)) = (1, 2, 3, 4, 5, "z")` assigns each element into a field, a property, an array element, a field of a structure variable or array element, or a default property, as C# 7 assigns them, and `(box.Width, box.Height) = point` does the same through `Deconstruct`, with a temporary for a property. The receivers and indexes of the targets are evaluated once, left to right, before the value, so `(cells(Pick("i", 0)), cells(Pick("j", 2))) = (Pick("v", 7), Pick("w", 9))` calls `Pick` for `i`, `j`, `v`, and `w` in that order, and the elements are assigned left to right; a structure receiver stays a variable, so its field is assigned in place. The parser reads such a statement as an assignment to a tuple expression; a list of names alone or empty slots keeps the deconstruction statement of slice 5b. A target that cannot be assigned reports the error that an assignment to it reports: BC30526 for a `ReadOnly` property and BC30068 for a function call. Visual Basic 17.13 still reports BC30035. |

### Phase 149 — Nested deconstruction

Wave 30 row 3. New syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 149a | VB-166 | Done. `docs/vbnext-vb166-syntax.md` locks `Dim ((x, y), label) = value`, `((x, y), label) = value`, and `For Each ((x, y), label) In values`: a slot of a deconstruction list may itself be a parenthesized deconstruction list, as C# 7 nests them, at any depth. Each level is deconstructed by a tuple or `Deconstruct`, the value is evaluated once, and the elements are assigned left to right, depth first. Empty slots nest with it, and the assignment form takes the slice 148a targets in nested lists, with their receivers and indexes evaluated before the value. `As` clauses stay with `For Each`. |
| 149b | VB-166 | Done. On `vbnext`, `Dim ((x, y), label) = Nested()`, `Dim ((first, ), ) = Nested()`, `Dim (p, (q, r)) = (1, New Point(4, 5))`, and `Dim ((a, b), (c, d)) = ((1, 2), (3, 4))` declare their names with the types of their elements, `((m, n), box.Label) = Nested()` and `((box.Height, ), ) = Nested()` assign existing targets, and `(box.Width, ) = (9, "skip")` skips a slot beside a member target, as `docs/vbnext-vb166-syntax.md` locks. Each level is deconstructed by a tuple or `Deconstruct`, the value is evaluated once, and a nested list of another length reports BC37363 on that list. The nested `Dim` form is a new `DeconstructionDeclarationStatementSyntax` whose `DeconstructionListSyntax` holds `DeconstructionSlotSyntax` slots, each a name, a nested list, or empty; a flat list keeps the slice 5a statement. The semantic model gives each nested name its local and type. Visual Basic 17.13 still reports a syntax error. |
| 149c | VB-166 | Done. On `vbnext`, `For Each ((x, y), label) In pairs`, `For Each ((first, ), ) In pairs`, `For Each ((big As Long, small), name As String) In pairs`, `For Each (n, (px, py)) In points` through `Deconstruct`, and `Await Each ((a, b), word) In stream` take each item apart at every level, as `docs/vbnext-vb166-syntax.md` locks; a name declares a local, with the type of its element or of its `As` clause, or refers to a variable outside the loop, as in `For Each ((a, b), lastLabel) In pairs`, by the rule of phase 39. The nested list is the `DeconstructionListSyntax` of slice 149b as the control variable; a list that does not nest keeps the phase 39 syntax, even with a parenthesis inside an `As` clause, as in `For Each (k As Dictionary(Of String, Integer), v) In items`. Visual Basic 17.13 still reports BC30451. |

### Phase 150 — IDE for wave 30

| Slice | Area | Done when |
| --- | --- | --- |
| 150a | Editor | Done. For the wave 30 forms, on `vbnext`: quick info shows `label As String` for a name of `Dim ((x, y), label) = value` and `y As Integer` for a name of `For Each ((x, y), label) In items`; completion offers `Length` after such a `label`; and classification marks the member target of `(box.Width, ) = value` as a field and the nested names as locals where they are used. No editor code changes. |

## Wave 31

### Phase 151 — `As` clauses in `Dim` deconstruction

Wave 31 row 1. No new syntax: the `For Each` spelling of phase 39.

| Slice | Id | Done when |
| --- | --- | --- |
| 151a | VB-167 | Done. `docs/vbnext-vb166-syntax.md` is revised: an `As` clause may follow any name at any level of a `Dim` deconstruction, as phase 39 allows in `For Each`, such as `Dim (count As Long, word As String) = Pair()` and `Dim ((a As Long, b), label As String) = Nested()`; a name with one has that type and its element converts to it, and a name without one still infers its type. |
| 151b | VB-167 | Done. On `vbnext`, `Dim (x As Long, y As String) = Pair()` and `Dim ((a As Long, b), label As String) = value` declare each name with its `As` clause's type, converting its element as an assignment converts it, and a name without one infers its type, so under `Option Infer Off` a list whose names all have `As` clauses compiles without BC37388. The value is evaluated once. Visual Basic 17.13 still reports a syntax error. |

### Phase 152 — IDE for wave 31

| Slice | Area | Done when |
| --- | --- | --- |
| 152a | Editor | Done. For the wave 31 forms, on `vbnext`: quick info shows `count As Long` for a name of `Dim (count As Long, word As String) = value` and `b As Integer` for a name without an `As` clause in `Dim ((a As Long, b), label As Object) = value`; completion offers `Length` after such a `word` and types after `As` in a slot; and classification marks a slot's `As` type as a class. No editor code changes. |

## Wave 32

No editor slice, because operations and diagnostics add no syntax.

### Phase 153 — Operations for deconstruction

Wave 32 row 1. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 153a | VB-168 | Done. On `vbnext`, `Dim (n, s) = Pair()`, `Dim (first, ) = Pair()`, `Dim ((x, y), label As String) = value`, `(n, s) = Pair()`, `(box.Width, cells(1)) = value`, `(box.Width, ) = value`, and `((x, y), box.Label) = value` are an `IDeconstructionAssignmentOperation` in an `IExpressionStatementOperation`, as C# reports them: for `Dim`, the target is an `IDeclarationExpressionOperation` over an `ITupleOperation` of the new locals, nested for a nested list; for an assignment, the target is an `ITupleOperation` of the targets as written, nested for a nested list; an empty slot is an `IDiscardOperation` with the type of its element; and the value is the value as written, also when `Deconstruct` takes it apart. The tuple type names each element after its target, as C# names them, so `(box.Width, ) = Pair()` has type `(Width As Integer, String)`. To keep them, the binder wraps the block that takes the value apart in a `BoundDeconstructionStatement`, which holds the targets as written and the value beside it; lowering and flow analysis use only the block. A deconstruction with errors stays the block it was. A control flow graph builds for them. |
| 153b | VB-168 | Done. On `vbnext`, the loop variable of `For Each (k, v) In items`, `For Each (k, ) In items`, `For Each ((x, y), label As String) In items`, `For Each (px, py) In points` through `Deconstruct`, `For Each (key, value) In dict`, and `Await Each (a, b) In stream` is an `IDeclarationExpressionOperation` over an `ITupleOperation`, as C# reports `foreach (var (k, v) in items)`; the loop's locals are the names it declares, and its body no longer starts with the assignments that take the item apart, so no declarator without a name and no reference to the item's temporary is reported. Where a name refers to a variable outside the loop, as in `For Each (outer, name) In pairs`, the loop variable is an `ITupleOperation` of the targets, and each name that the loop declares is an implicit `IDeclarationExpressionOperation`, as C# 10 reports `(outer, var name)`. A control flow graph builds for them. |

### Phase 154 — Operations for positional patterns

Wave 32 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 154a | VB-169 | Done. On `vbnext`, `Case Is (1, "a")`, `Case Is ((1, 2), "a")`, `Case Is (3, Color.Green)`, `Case Is TypeOf Point(0, 1)`, and `Case Is TypeOf Point(2, 3) Into pt` are an `IPatternCaseClauseOperation` whose pattern is an `IRecursivePatternOperation`, as C# reports them: an `IConstantPatternOperation` for each value, a nested `IRecursivePatternOperation` for a tuple of values against a tuple element, the matched type, the `Deconstruct` method for a type that has one, and the local that `Into` declares. That is the shape only where VB compares the values as C# compares a constant pattern: each value is a constant of an intrinsic type or an enumeration, not `Nothing`, of its element's type or numeric beside a numeric element, and not a string under `Option Compare Text`. Any other positional pattern, such as `Case Is (k, "b")` with a variable `k`, `Case Is (2, Nothing)`, or one with member filters such as `Case Is TypeOf Point(4, 5) AndAlso .X Is > 0`, keeps the case clause it had. To keep the shape, the binder wraps the condition in a `BoundPositionalPattern`, which holds the subpatterns beside it; lowering and flow analysis use only the condition. A control flow graph builds for them. |

### Phase 155 — Cascading BC37251 in interpolated strings

Wave 32 row 3. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 155a | VB-170 | Done. On `vbnext`, `$"plain {x}"` and `Dim f As FormattableString = $"formattable {x}"`, where `x` has an error type, report only the error that gave `x` that type, such as BC30451 for `Dim x = Undefined`, and not BC37251 for `String.Format` or `FormattableStringFactory.Create`. An interpolated string converted to a handler type reports neither BC37251 nor the BC36645 that binding `AppendFormatted` would add, when an interpolation already has an error or an error type. A handler that cannot take the string, such as one without `AppendFormatted`, still reports BC37251. Visual Basic 17.13 still reports both errors. |

## Wave 33

Planned from a probe of the shapes that VB application code meets in current libraries, judged by [vbnext-mission.md](vbnext-mission.md).

### Phase 156 — Date literals as `DateOnly` and `TimeOnly`

Wave 33 row 1. No new syntax; the semantics are locked first.

| Slice | Id | Done when |
| --- | --- | --- |
| 156a | VB-172 | Done. `docs/vbnext-vb172-syntax.md` locks, with the project's decisions, that only a date literal converts: a date-only literal such as `#2024-01-15#` to `DateOnly`, and a time-only literal such as `#10:30 AM#` to `TimeOnly`, decided by the literal's text; the conversion is widening, so it compiles under `Option Strict On`, and lifts to a nullable target; a literal with both a date and a time of day converts to neither and reports BC30311; a `Date` variable or `Const` still needs `FromDateTime`; the converted value is not a constant; and `Dim d = #2024-01-15#` still infers `Date`, so overload resolution keeps its meaning. |
| 156b | VB-172 | Withdrawn before it started. After slice 156a, the project adopted the [language and framework API boundary](vbnext-mission.md#language-and-framework-api-boundary), and VB-172 was rejected under it: the conversions would make `DateOnly` and `TimeOnly` part of the language, and the API is already available through the target framework. Nothing was implemented. |

### Phase 157 — `Static` locals in `Async` and `Iterator` methods

Wave 33 row 2. No new syntax.

| Slice | Id | Done when |
| --- | --- | --- |
| 157a | VB-173 | Done. On `vbnext`, an `Async` or `Iterator` method, and an `Async Iterator Function`, declares `Static` locals that keep their values across calls and across `Await` and `Yield`, as in other methods, one value per instance in an instance method, with their initializer run once; lowering stores them in the fields it already uses for `Static` locals before the state machine is built, so they are not hoisted into it. The initializer runs inside the lock that guards it, so an `Await` in it, as in `Static first As Integer = Await Load()` or `Static box As New Box(Await Load())`, reports the new BC37422, "'Await' cannot be used in the initializer of a 'Static' local", as the project chose; an `Await` inside a lambda in the initializer is allowed. A `Static` local in any lambda still reports BC36672, and one in a generic method BC32068. Visual Basic 17.13 still reports BC36955. |

### Phase 158 — Proposal for relational tests in positional patterns

Wave 33 row 3. New syntax: a proposal first, then the implementation the project approved.

| Slice | Id | Done when |
| --- | --- | --- |
| 158a | VB-171 | Done. `docs/vbnext-vb171-proposal.md` proposes relational and range elements in positional patterns in the form that [vbnext-mission.md](vbnext-mission.md#proposal-template) sets out, with its "Why this is VB" section, three spellings, and its alternatives, and records the project's decision: approved with the operator alone and `To` for a range, as in `Case Is (> 0, "open")` and `Case Is (1 To 9, "draft")`. |
| 158b | VB-171 | Done. On `vbnext`, `Case Is (> 100, "open")`, `Case Is (1 To 9, "draft")`, `Case Is ((> 0, <= 0), "q")`, and `Case Is TypeOf Point(> 0, 1 To 3) Into pt` match as `docs/vbnext-vb171-proposal.md` approves, and `docs/vbnext-vb004-syntax.md` gains the forms: an element of a positional pattern, at any level and after a type test, may be `=`, `<>`, `<`, `<=`, `>`, or `>=` and a value, or a range `a To b`, compared as a `Case Is` or `Case a To b` clause compares a value, with VB's conversions and `Option Compare`; an element without an operator keeps the `=` comparison of slice 5g. Where slice 154a's rules for constants hold, a relational element is an `IRelationalPatternOperation` and a range an `IBinaryPatternOperation` of two relational patterns. The parser reads a relational element as a `RelationalPatternExpressionSyntax` and a range as a `RangePatternExpressionSyntax`; a parenthesized element that holds one at some level is a tuple expression of its elements, and any other parenthesized element, such as `(2 + 3)` or `(1, 2)`, parses as before. Visual Basic 17.13, which has no positional pattern, still reports BC30239. |

### Phase 159 — Review of adopted symbolic spellings

Wave 33 row 4. No code change.

| Slice | Id | Done when |
| --- | --- | --- |
| 159a | VB-174 | Done. `docs/vbnext-vb174-review.md` reviews `^1`, `a..b`, `?=`, and `..` in literals against the keyword preference in [vbnext-mission.md](vbnext-mission.md#direction), with what each means, where it was adopted, and the case for and against it, and records the project's decision: all four stay; `a..b` and `?=` are settled, because `To` is inclusive where a `Range` is not and `?=` follows VB's compound assignments; `^n` and `..items` stay flagged as candidates for a keyword alternative in a later proposal. No code changes. |

### Phase 160 — IDE for wave 33

| Slice | Area | Done when |
| --- | --- | --- |
| 160a | Editor | Done. For the wave 33 forms, on `vbnext`: quick info shows `count As Integer` for a `Static` local of an `Async Function` and `limit As Integer` for the value of `Case Is (> limit, "open")`; completion offers `CompareTo` after such a `Static` local, and parameters after `>` in a relational element, after `To` in a range element, and at an element of a positional pattern, as in `Case Is (1, $$)`; and classification marks the `Static` local as a local and static, and the values of relational and range elements as parameters. The editor change is that the open parenthesis and commas of `Case Is (...)` and of `Case Is TypeOf T(...)`, the operator of a relational element, and the `To` of a range element are now expression contexts; before it, completion offered nothing there, including in the positional patterns of slice 5g. |

## Wave 34

A hardening wave, planned from a probe of the debugger, Edit and Continue, and formatting on the Vb.Next forms. No new syntax, and no editor slice of its own, because the wave is about the tools.

### Phase 161 — Vb.Next forms in the debugger

Wave 34 row 1.

| Slice | Id | Done when |
| --- | --- | --- |
| 161a | VB-176 | Done. As the project decided, the expression evaluator parses with the language version of the module it stops in: the `language-version` that the compiler records in the compilation options of every portable PDB, and Visual Basic 17.13 when the PDB is a Windows PDB or records none. So, in a module built with `vbnext`, the Watch and Immediate windows evaluate `a(^1)`, `a(1..2)`, `s With {.X = 5}`, a `Select Case` expression, and the other Vb.Next expression forms, and `With` after an expression is no longer read as a format specifier; in a module built with Visual Basic 17.13, they report what they report today. Format specifiers such as `, h` keep working, as in `a(^1), h`. A recorded version is used only where it is newer than 17.13, so a module built with an older version keeps the syntax the evaluator took before. The evaluator reads the version from the module's compilation options through the PDB reader, gives the parser those options, and gives its compilation an empty tree with them, so that the binder accepts what that version accepts. |

### Phase 162 — Edit and Continue beside a `Select Case` expression

Wave 34 row 2.

| Slice | Id | Done when |
| --- | --- | --- |
| 162a | VB-177 | Done. Editing a method that has a `Select Case` expression is analyzed without `MemberBodyInternalError`: an edit beside the expression, an edit to the value of an arm, and an inserted arm report no rude edit. The `Case` statements and clauses of a `Select Case` expression belong to the expression, so the statement comparer no longer matches them as statements of the method body, whose labels require a `Select Case` block above them; an edit inside the expression is an update of the statement that holds it. Edits beside nested and typed deconstruction, relational elements in positional patterns, `For Each` deconstruction, index and range, `?=`, and `With` on anonymous types are tested too. |

### Phase 163 — Formatting of `^n` and `a..b`

Wave 34 row 3.

| Slice | Id | Done when |
| --- | --- | --- |
| 163a | VB-178 | Done. Formatting writes `items(^ 1)` as `items(^1)` and `items(1 .. 2)` as `items(1..2)`, including open ranges such as `items( .. 2)`, `items(3 .. )`, `items(1 .. ^ 1)`, and `(1 .. n)`, keeps the spaces of `n ^ 2`, and leaves the spacing of a spread, a range with no start that is an element of an array literal or a parenthesized collection, `{..items, 3}` or `{.. items, 3}`, as written, as the project decided, because neither is a settled style. |

### Phase 164 — Code fixes and refactorings on Vb.Next forms

Wave 34 row 4.

| Slice | Id | Done when |
| --- | --- | --- |
| 164a | VB-179 | Done. A probe ran the 55 Visual Basic refactorings, the 84 code fixes, and rename on the Vb.Next forms of the sample, and `docs/vbnext-vb179-review.md` lists what threw or added errors. As the project decided, the slice fixes the compiler bugs, the exceptions, and the wrong edits on Vb.Next forms: data flow analysis of a region in an index, a slice, or a collection literal, and the reads of a parameter through `list(^1)`; extract method in an interface member, in an extension block, and on deconstruction; rename of an alias of a tuple or an array, and of a property that an anonymous type's `With` copy sets; and the accessibility, named argument, invert `If`, generate `Equals`, encapsulate field, method and property, tuple to struct, introduce variable and parameter, and simplify interpolation fixes. Exceptions fell from 94 to 11, all upstream. The review records the upstream Visual Basic bugs, and VB-181 to VB-183 follow. |

### Phase 165 — Review of the pattern surface

Wave 34 row 5. No code change.

| Slice | Id | Done when |
| --- | --- | --- |
| 165a | VB-180 | Done. `docs/vbnext-vb180-review.md` lists the eleven pattern forms of VB-004, VB-066, VB-072, VB-054, and VB-171, how the parser chooses each from one or two tokens, the one place it rewinds, a nested element of a positional pattern, and what the forms cost in syntax, binding, tooling, and tests. The project decided to keep every form and to freeze the surface: a new pattern form needs a proposal whose complexity section weighs the review, as `docs/vbnext-mission.md` now says. |

## Wave 35

Vb.Next follow-ups from VB-179, a probe of assignment through an index from the end, and the Visual Studio session of `docs/vbnext-wave34-validation.md`. The upstream defects that VB-179 and the session found are listed apart in `docs/vbnext-missing-features.md` and are not part of the wave. No new syntax.

### Phase 166 — Assignment through an index from the end of a call or a property

Wave 35 row 1.

| Slice | Id | Done when |
| --- | --- | --- |
| 166a | VB-181 | Done. On `vbnext`, `Make()(^1) = 20`, `Make()(^2) += 5`, and `Items(^3) = 30`, on a list that a function or a property returns, compile and assign the element that `Make()(Make().Count - 1)` would, with the receiver evaluated once, as an array from a call already does. The assignment statement takes the default property access out of the sequence that stores the receiver and assigns it after the store, so the receiver, the index, and the value are evaluated in the order of `Make()(1) = 20`, and a `ReadOnly` default property reports BC30526 as it does there. The operation of the statement is the assignment to the implicit indexer reference. |

### Phase 167 — Find references and rename on Vb.Next declarations

Wave 35 row 2.

| Slice | Id | Done when |
| --- | --- | --- |
| 167a | VB-182 | Done. Find references finds the uses of an alias of a tuple or an array, and rename renames them without conflicts; rename of a record's positional property renames its parameter and its uses, and rename of the parameter renames the property. Find references already found the alias's uses; rename skipped them because the set of alias names that it checks a use against left out `Imports Span2 = (...)`, and now includes it. A record's positional property is declared by its parameter, at the parameter's name, and that parameter is not implicitly declared, as in C#, so rename cascades between them. The semantic model now returns the primary constructor's parameter for the parameter's syntax and for a name in the arguments of `Inherits Shape(X)`. The shadowing warning on a positional property is now reported on its name. |

### Phase 168 — Extract method and introduce variable on the remaining Vb.Next forms

Wave 35 row 3.

| Slice | Id | Done when |
| --- | --- | --- |
| 168a | VB-183 | Done. On the `For Each ... Yield ... Next` expression in an XML literal, on `If TypeOf x IsNot T Into name Then Return` with `name` used after it, and on a `Return` of a ByRef Structure, extract method and introduce variable produce code that compiles, or are not offered. They are not offered: extract method on a selection that holds the `Yield` of an XML embedded block or a `Return` of a ByRef Structure, and introduce variable on the embedded block. The guard `If` needed a compiler fix: the semantic model bound the statements after it without its name, because the binder that it wraps around a statement list hid the guard's binder, so `GetSymbolInfo` found nothing for `name` and data flow analysis did not see it read; and the region analysis did not record the `Into` local as assigned. Extract method also checks its Vb.Next rules before it checks the selection's code paths, which it skipped for a selection whose code paths do not all return. |

### Phase 169 — Deploy the debugger's expression evaluator with the other extensions

Wave 35 row 4.

| Slice | Id | Done when |
| --- | --- | --- |
| 169a | VB-184 | Done. The expression evaluator builds and deploys from the repo path, space included, and the deploy in `docs/vbnext-toolset.md` includes it, so the Watch and Immediate windows of the experimental instance evaluate the Vb.Next forms without a drive letter mapped with `subst`. The result providers list their `.vsdconfigxml` files relative to the importing project, which `VSDConfigTool` reads without quotes. The toolset note also says how to clear the caches that a build from another path for the same tree leaves under `artifacts\obj`. |

## Wave 36

Vb.Next follow-ups from the wave 35 validation, with one upstream defect assessed for a separate decision. Tooling on the Vb.Next forms for desktop and server code; no new syntax. The other upstream defects, the VB Razor, VBHTML, and MAUI stacks, and new syntax are not part of the wave, as `docs/vbnext-missing-features.md` records.

### Phase 170 — The name of a call whose result is indexed from the end

Wave 36 row 1.

| Slice | Id | Done when |
| --- | --- | --- |
| 170a | VB-185 | Done. The cause is in the semantic model's map from syntax to bound nodes: since slice 164a, the receiver and the argument that an index offset or a pattern slice keeps are recorded with compiler generated nodes allowed for everything under them, so the implicit `Me` or module receiver of `Make`, of a field such as `items`, or of a property such as `Depth` in `^Depth` is recorded for the name, and the name reads as `Me` or the module. The bound trees, the call, the whole access, and their operations are right. `docs/vbnext-vb185-review.md` proposes to allow compiler generated nodes only for the kept receiver or argument itself. An investigation; no fix. `docs/vbnext-vb185-review.md` reproduces `Make()(^3)` beside `Make()(2)`, in a read and as a target, and compares the bound trees, the symbol info and type info of `Make`, `Make()`, and the whole access, and their IOperation trees, and names the actual cause, with the place in the binder or the semantic model where the two differ. It then proposes a fix, with what else the fix changes, for the project to choose before 170b. |
| 170b | VB-185 | Done, with option A of the review: the semantic model's map builder allows a compiler generated node only for the receiver or the argument that an index offset or a pattern slice keeps, and the nodes under it follow the rule of the rest of the tree, so the names in `Make()(^3)`, `Make()(^2) += 5`, `Items(^1)`, `items(^Depth)`, and `items(1..Depth)` have the symbols and types that they have without the index, and the operations of the indexes are unchanged. Introduce parameter on `Depth` in `items(^Depth)` threw, because `IsImplicitlyCallable` read the method of an operand of a unary operator that binds to no method; it now checks for one. Introduce variable is not offered on the operand of `^n` or `a..b`, as on the operand of another unary operator, which it does not take as replaceable; it is offered on the receivers. Tests: `VbNextIndexNameTests` for the semantic model and the operations, `VbNextIndexNameRefactoringTests` for extract method, introduce variable, and introduce parameter against the forms without the index, and in EditorFeatures2 go to definition, find references, and rename, and quick info. The fix that 170a proposes and the project chooses. The semantic model gives `Make` in `Make()(^3)`, `Make()(^2) += 5`, and `Items(^1)` the symbol and type that it gives in `Make()(2)`, and leaves the IOperation of the index from the end as it is. Tests: the semantic model for those forms, and a `List(Of T)` from a call and from a property; rename, find references, go to definition, and quick info of `Make` from and to those uses; and extract method, introduce variable, and introduce parameter on `Make` in them, which write code that compiles, or are not offered where they are not offered on `Make()(2)`. |

### Phase 171 — Introduce parameter on a type test that names its result

Wave 36 row 2.

| Slice | Id | Done when |
| --- | --- | --- |
| 171a | VB-186 | Done. The Visual Basic introduce parameter service withholds the refactoring on an expression that holds a `TypeOf ... Into`, or that is the test inside one, through `IsValidLanguageSpecificExpression`, a hook in the shared service whose default, `True`, keeps C# as it is. It is still offered on `TypeOf value IsNot String`, on the operand of a named type test, as in `TypeOf Make() IsNot String Into text`, and on the other expressions of the method. Tests: `VbNextIntroduceParameterTests`, not offered on a guard test whose name is used after it, on one whose name is not used, on the test inside one, on a condition that holds one, in an `ElseIf`, and in a method with a caller; offered, with its six choices, on a plain type test, where with a caller updating the call sites, the extracted method, and the new overload write the expected code. The targeted runs pass: 50 Visual Basic introduce parameter tests and 73 C# ones. The seven suites pass on net472: 31,737 passed, 305 skipped, none failed; the compiler suites were not rerun on net10.0, since the slice changes no compiler code. Not covered: `Case Is TypeOf T Into name` is a case clause, not an expression the refactoring can select, so no test exercises the rule there; the all occurrences choices are checked only as offered, not by their edits. Introduce parameter is not offered on an expression that holds a type test naming its result with `Into`, as in `TypeOf value IsNot String Into text`: a parameter passed in from the call sites cannot declare the name for the code after the test, and the test cannot move to a call site, where `Into` is not allowed (BC37396). The rule is in the Visual Basic introduce parameter service only, and it leaves introduce parameter on `TypeOf value IsNot String`, and on the other expressions of a method with such a test, as they are. Tests for each of the refactoring's choices, with the name used after the test and not used. |

### Phase 172 — Assessment of introduce parameter in a `Module`, an upstream defect

Wave 36 row 3.

| Slice | Id | Done when |
| --- | --- | --- |
| 172a | VB-187 | Formally owner-accepted and complete on November 27, 2026. Disposition B is accepted. VB-187a is addressed by `24c4d6fb7ba1544ba9084b20af6383bcf95bdbb6`: the extracted-method and new-overload choices no longer insert `Shared` on a method of a `Module`. VB-187b is addressed by `05cd8208345f03a94ef10ae5c2b4091ad6479c63`: generated generic invocations keep required type arguments. The two causes are independent. The assessment is `docs/vbnext-vb187-review.md`, commit `907a6383a5aa259cf229d203bf7ded0d6a1f3585`. No fresh executable verification was performed. A combined generic-method-in-a-`Module` unit test remains an optional, nonblocking coverage candidate. No further corrective slice is authorized. VB-187 is formally closed. |

## What starts now

The direction in `docs/vbnext-roadmap.md` adopts VB-050, VB-053, and VB-060, rejects VB-058, and defers VB-051. Slices 16b, 18b, and 21b are done. Every adopted wave 4 proposal now has an implementation on `vbnext`. Phase 23 brings the editor along, and slices 23a through 23e are done. Phase 24 is done: a real project compiles with the Vb.Next compiler, with analyzers on, and the editor runs in Visual Studio 2026 Insiders.

Wave 5 is planned as phases 25 to 29. Phase 25 is done. Phase 26 is done: slice 26a locks the asynchronous stream spellings, slice 26b adds `Async Using`, slice 26c adds `Await Each`, and slice 26d adds `Async Iterator Function`. Phase 27 is done: slice 27a locks `Into` for pattern variables, and slice 27b implements it. Phase 28 is done: slice 28a locks `Field` for property backing storage, and slice 28b implements it. Phase 29 is done: slice 29a brings the editor along for the wave 5 forms. Wave 5 is done.

Wave 6 is planned as phases 30 to 34, from the gaps that wave 5 code meets next. Phase 30 is done: slice 30a lets `Await Each` take `WithCancellation` and `ConfigureAwait`, and slice 30b lets `Async Using` take `ConfigureAwait`. Phase 31 is done: slice 31a lets a `Catch` block await, and slice 31b lets a `Finally` block await. Phase 32 is done: slice 32a lets an `Async Function` return `ValueTask` and `ValueTask(Of T)`, and slice 32b lets it return any task-like type and choose its builder. Slices 33a and 33b are done: `Async Iterator Function` is locked for lambdas, and `If TypeOf value IsNot T Into name Then ...` is locked as a guard. Phase 33 is done: slice 33c lets an `Async Iterator Function` lambda await and yield, and slice 33d adds the `IsNot ... Into` guard. Phase 34 is done: slice 34a brings the editor along for the wave 6 forms. Wave 6 is done.

Wave 7 is planned as phases 35 to 40, from the gaps that wave 6 code meets next. Phase 35 is done: slice 35a reads `ref readonly` returns, including `ReadOnlySpan(Of T)` elements. Phase 36 is done: slice 36a releases a ref structure in `Using` through its `Dispose`. Phase 37 is done: slice 37a lets an `Async` method declare span locals that do not cross an `Await`, and slice 37b applies the same rule to `Yield`. Phase 38 is done: slice 38a lets lambda parameters carry attributes, and slice 38b lets `EnumeratorCancellation` reach an `Async Iterator Function` lambda. Phase 39 is done: slice 39a locks `For Each (a, b) In collection`, slice 39b deconstructs each item of a `For Each`, and slice 39c does the same for `Await Each`. Phase 40 is done: slice 40a brings the editor along for the wave 7 forms. Wave 7 is done.

Wave 8 is planned as phases 41 to 46, from the gaps that wave 7 code meets next. Phase 41 is done: slice 41a emits implementations of shared abstract members that .NET can load. Phase 42 is done: slices 42a and 42b reach shared abstract, shared virtual, and generic shared members from any assembly through a type parameter, and slice 42c lets `Object` members such as `ToString()` overload the constraint's members. Phase 43 is done: slice 43a binds operators through a type parameter's constraints, and slice 43b adds compound assignment and checked operators. Phase 44 is done: slice 44a writes through a `ByRef` return whose receiver is a value. Phase 45 is done: slices 45a to 45e make `ByRef` where it has no meaning an error, lock `Dim ByRef name = reference`, declare locals that refer to variables, add `Dim ByRef ReadOnly`, and apply the phase 37 rule in `Async` and `Iterator` methods. Phase 46 is done: slice 46a brings the editor along for the wave 8 forms. Wave 8 is done.

Wave 9 is planned as phases 47 to 52, from the gaps that wave 8 code meets next. Phase 47 is done: slice 47a no longer requires shared virtual members that have a default body. Phase 48 is done: slice 48a lets `Shared` properties implement shared abstract properties. Phase 49 is done: slice 49a locks implicit implementation of interface operators by signature, and slice 49b implements it. Slice 50a is done: ref fields are locked as `Private ByRef _value As Integer`, set with `_value = ByRef value` in `Sub New`. Slice 50b is done: a `ByRef Structure` declares ref fields, sets them in `Sub New`, and reads and writes through them on .NET 7 or later. Slice 50c is done: `ByRef ReadOnly` ref fields refer to a variable without writing through it. Phase 50 is done: slice 50d keeps a structure that holds a ref field from outliving the variables it refers to. Phase 51 is done: slice 51a indexes, converts, and iterates inline arrays. Phase 52 is done: slice 52a brings the editor along for the wave 9 forms. Wave 9 is done.

Wave 10 is planned as phases 53 to 58, from the gaps that wave 9 code meets next. Phase 53 is done: slice 53a makes delegates to shared abstract and virtual members through a type parameter. Phase 54 is done: slice 54a reads the elements of inline array values. Phase 55 is done: slice 55a reads and writes ref fields declared in C#. Phase 56 is done: slice 56a locks that a write through a `Dim ByRef` local follows its referent, and slice 56b checks it. Phase 57 is done: slice 57a locks when a ref structure value refers to local storage, and slice 57b keeps such values from leaving the method and lets factories return structures that hold ref fields. Phase 58 is done: slice 58a needs no editor change, because phases 56 and 57 add no syntax. Wave 10 is done.

Wave 11 is planned as phases 59 to 63, from the gaps that wave 10 code meets next. Phase 59 is done: slice 59a names unbound generic types. Phase 60 is done for methods: slice 60a locks `Shared Overridable`, and slice 60b declares shared virtual interface functions and subs. Phase 61 is done: slice 61a locks `ByRef ReadOnly Function`, and slice 61b declares it. Phase 62 is done: slice 62a locks `ByRef ReadOnly` parameters, and slice 62b declares them. Phase 63 is done: slice 63a brings the editor along for the wave 11 forms. Wave 11 is done.

Wave 12 is planned as phases 64 to 71, from the gaps that wave 11 code meets next. Phase 64 is done: slice 64a calls, overrides, and implements members from other assemblies with `in` parameters. Phase 65 is done: slice 65a names qualified unbound generic types. Phase 66 is done: slice 66a converts lambdas to delegates with `ByRef ReadOnly` parameters. Phase 67 is done: slice 67a lets operators take `ByRef ReadOnly` operands. Phase 68 is done: slice 68a declares shared abstract and shared virtual properties in interfaces. Phase 69 is done: slice 69a locks `Shared MustOverride Operator` and `Shared Overridable Operator` for interface operators, and slice 69b declares them. Phase 70 is done: slice 70a locks `ReadOnly Function`, `ReadOnly Sub`, and `ReadOnly Get` for read-only structure members, and slice 70b declares them. Phase 71 is done: slice 71a brings the editor along for the wave 12 forms. Wave 12 is done.

Wave 13 is planned as phases 72 to 80, from the gaps that wave 12 code meets next. Phase 72 is done: slice 72a calls C# `params` collections with separate arguments. Phase 73 is done: slice 73a names members of unbound generic types. Phase 74 is done: slice 74a lets conversions, `IsTrue`, and `IsFalse` take `ByRef ReadOnly` operands and lifts such operators. Phase 75 is done: slice 75a declares instance interface properties with a default body. Phase 76 is done: slice 76a declares shared interface members with a body that are not virtual. Phase 77 is done: slice 77a applies generic attributes by their short names. Phase 78 is done: slice 78a reads C# 14 extension properties and static extension members. Phase 79 is done: slice 79a locks interface conversion operators with the phase 69 spelling, and slice 79b declares them and converts through type parameters with them. Phase 80 is done: slice 80a brings the editor along for the wave 13 forms. Wave 13 is done.

Wave 14 is planned as phases 81 to 87, from the gaps that wave 13 code meets next. Phase 81 is done: slice 81a calls and declares the other `params` collection types. Phase 82 is done: slice 82a calls C# 14 compound assignment operators. Phase 83 is done: slice 83a uses C# 14 extension operators. Phase 84 is done: slice 84a reads generic C# 14 extension blocks. Phase 85 is done: slice 85a lets ref structures meet interface constraints. Phase 86 is done: slice 86a finds that slice 7m's `Of T As ByRef` already declares type parameters that take ref structures and withdraws `Of ByRef T`, and slice 86b tests it with phase 85. Phase 87 is done: slice 87a brings the editor along for the wave 14 forms. Wave 14 is done.

Wave 15 is planned as phases 88 to 94, from the gaps that wave 14 code meets next. Phase 88 is done: slice 88a lets interface members with a body be `Private`, `Friend`, or `Protected`. Phase 89 is done: slice 89a declares shared fields, constants, and a shared constructor in interfaces. Phase 90 is done: slice 90a declares custom events with default accessors in interfaces. Phase 91 is done: slice 91a lets lambda parameters be `Optional` and `ParamArray`. Phase 92 is done: slice 92a uses the operators of generic C# 14 extension blocks. Phase 93 is done: slice 93a names tuple types with `Imports` aliases. Phase 94 is done: slice 94a brings the editor along for the wave 15 forms. Wave 15 is done.

Wave 16 is planned as phases 95 to 101, from the gaps that wave 15 code meets next. Phase 95 is done: slice 95a names predefined, array, and nullable types with `Imports` aliases. Phase 96 is done: slice 96a compares tuples with `=` and `<>`. Phase 97 is done: slice 97a copies any structure with `With`. Phase 98 is done: slice 98a copies anonymous types with `With`. Phase 99 is done: slice 99a assigns with compound operators through `?.`. Phase 100 is done: slice 100a builds collection types from array literals. Phase 101 is done: slice 101a brings the editor along for the wave 16 forms. Wave 16 is done.

Wave 17 is planned as phases 102 to 107, from the gaps that wave 16 code meets next. Phase 102 is done: slice 102a spreads into collections from array literals. Phase 103 is done: slice 103a compares nullable tuples with VB's lifted `=` and `<>`. Phase 104 is done: slice 104a assigns with `?=` through `?.`. Phase 105 is done: slice 105a calls span extension methods on arrays, spans, and strings. Phase 106 is done: slice 106a passes collection literals to collection parameters. Phase 107 is done: slice 107a brings the editor along for the wave 17 forms. Wave 17 is done.

Wave 18 is planned as phases 108 to 112, from the gaps that wave 17 code meets next. Phase 108 is done: slice 108a spreads into collections that have an `IEnumerable(Of T)` constructor instead of `AddRange`. Phase 109 is done: slice 109a passes collection literals as named arguments. Phase 110 is done: slice 110a gives collection literals in `If` the target type. Phase 111 is done: slice 111a infers type arguments from collection literal arguments. Phase 112 is done: slice 112a brings the editor along for the wave 18 forms. Wave 18 is done.

Wave 19 is planned as phases 113 to 117, from the gaps that wave 18 code meets next, in records that inherit records and in `AddressOf`. Phase 113 is done: slice 113a lets a derived positional record reuse the properties it inherits and brings the base record's members into its equality and `ToString`. Phase 114 is done: slice 114a declares `=` and `<>` on records. Phase 115 is done: slice 115a keeps records of different runtime types from being equal, through `EqualityContract`. Phase 116 is done: slice 116a infers VB's anonymous delegate type for `Dim handler = AddressOf Hello`. Phase 117 is done: slice 117a brings the editor along for the wave 19 forms. Wave 19 is done.

Wave 20 is planned as phases 118 to 122, from the gaps that wave 19 code meets next, in `AddressOf` outside `Dim` and in records that cross between Visual Basic and C#. Phase 118 is done: slice 118a converts `AddressOf` to `Object`, `[Delegate]`, and `MulticastDelegate`. Phase 119 is done: slice 119a infers the type of `If` and array literals from `AddressOf`. Phase 120 is done: slice 120a recognizes C# records from metadata, so Visual Basic records inherit them and `With` copies them. Phase 121 is done: slice 121a declares `PrintMembers`, so C# records inherit Visual Basic records. Phase 122 is done: slice 122a brings the editor along for the wave 20 forms. Wave 20 is done.

Wave 21 is planned as phases 123 to 126, from the gaps that wave 20 code meets next, in records and in lambdas that return `AddressOf`. Phase 123 is done: slice 123a implements `IEquatable(Of R)` on records. Phase 124 is done: slice 124a warns about positional parameters that a record never reads. Phase 125 is done: slice 125a infers the return type of lambdas that return `AddressOf`. Phase 126 is done: slice 126a brings the editor along for the wave 21 forms. Wave 21 is done.

Wave 22 is planned as phases 127 to 129, from the gaps that wave 21 code meets next, in records under a sealed `ToString` and in a record's declared typed `Equals`. Phase 127 is done: slice 127a keeps a sealed base `ToString` in records that derive from it. Phase 128 is done: slice 128a lets a record's declared `Equals(other As R)` implement `IEquatable(Of R)` without an `Implements` clause. Phase 129 is done: slice 129a brings the editor along for the wave 22 forms. Wave 22 is done.

Wave 23 is planned as phases 130 and 131, from the gaps that newer C# and .NET code meets next, in `[Delegate]` and `MulticastDelegate` constraints. Phase 130 is done: slice 130a allows `[Delegate]` and `MulticastDelegate` constraints. Phase 131 is done: slice 131a brings the editor along for the wave 23 forms. Wave 23 is done.

Wave 24 is a hardening wave, planned as phases 132 to 134. Phase 132 is done: slice 132a runs the compiler suites on CoreCLR and fixes the two tests that failed only there. Phase 133 is done: slice 133a checks the operation trees of the recent forms and reports tuple comparisons as `ITupleBinaryOperation`; `With` on structures and anonymous types still reports `OperationKind.None`, and slice 133b reports an unbound target-typed `New` as invalid, which fixes the long-failing `CodepageOptionUnicodeMembers01`. Phase 134 is done: slice 134a opens the sample in Visual Studio with no errors and checks quick info, completion, and classification on recent forms. Wave 24 is done.

Wave 25 starts with phase 135: slice 135a reports `With` on structures and anonymous types as `IWithOperation`. Phase 136 is done: slice 136a reviews VB-051, the last deferred syntax proposal, which stays deferred. Wave 25 is done.

Wave 26 is planned as phases 137 to 139, from a probe of C# 8 to 14 and .NET 8 to 11 features, in `NameOf` of parameters in attributes and in index and range on lists and strings. Phase 137 is done: slice 137a puts a method's parameters in scope for `NameOf` in its attributes. Phase 138 is done: slice 138a indexes from the end and slices lists, strings, and other types with `Count` or `Length`. Phase 139 is done: slice 139a brings the editor along for the wave 26 forms. Wave 26 is done.

Wave 27 is planned as phases 140 to 143, from the gaps that wave 26 code meets next, in index and range values, in ranges on types without an indexer, and in `NameOf` of property parameters in attributes. Phase 140 is done: slice 140a makes `^1` and `1..3` values of type `Index` and `Range`, and slice 140b indexes and slices with such values. Phase 141 is done: slice 141a slices `Memory(Of T)` and other types with a `Slice` method but no default property. Phase 142 is done: slice 142a puts a property's parameters in scope for `NameOf` in its attributes. Phase 143 is done: slice 143a brings the editor along for the wave 27 forms. Wave 27 is done.

Wave 28 is planned as phases 144 and 145, from the gaps that wave 27 code meets next, in index and range over nullable operands. Phase 144 is done: slice 144a lifts `^n` and ranges with a nullable bound to `Index?` and `Range?`. Phase 145 is done: slice 145a brings the editor along for the wave 28 forms. Wave 28 is done.

Wave 29 is planned as phase 146, from a probe of pattern-based shapes that found no new language gaps, in the operations that analyzers see for index and range. Phase 146 is done: slice 146a makes `^1` and `1..3` `Hat` and range operations, and slice 146b makes index and slice accesses implicit indexer references. Wave 29 is done.

Wave 30 is planned as phases 147 to 150, from a probe of the deconstruction shapes that C# 7 code writes, in empty slots in `For Each`, deconstruction into properties, fields, and array elements, and nested deconstruction. Phase 147 is done: slice 147a skips empty slots in `For Each` and `Await Each` deconstruction. Phase 148 is done: slice 148a deconstructs into properties, fields, and array elements. Slice 149a is done: nested deconstruction is locked as `Dim ((x, y), label) = value`. Slice 149b is done: `Dim` and assignments deconstruct nested lists, and assignments skip empty slots beside member targets. Phase 149 is done: slice 149c deconstructs nested lists in `For Each` and `Await Each`. Phase 150 is done: slice 150a brings the editor along for the wave 30 forms. Wave 30 is done.

Wave 31 is planned as phases 151 and 152, from the deconstruction shapes that wave 30 code writes next, in `As` clauses in `Dim` deconstruction; VB-163 is reviewed and stays as it is. Phase 151 is done: slice 151a locks `As` clauses for `Dim` deconstruction at every level, and slice 151b declares each name with its `As` clause's type. Phase 152 is done: slice 152a brings the editor along for the wave 31 forms. Wave 31 is done.

Wave 32 is planned as phases 153 to 155, from a probe of the deconstruction shapes that wave 31 code writes next and of the operation trees that analyzers see for them, in the operations for deconstruction and positional patterns and in a cascading error in interpolated strings; VB-171, relational tests inside positional patterns, is logged and not yet planned. Phase 153 is done: slice 153a makes `Dim` and assignment deconstruction `IDeconstructionAssignmentOperation`, and slice 153b makes the deconstruction of `For Each` and `Await Each` the loop variable. Phase 154 is done: slice 154a makes positional patterns with constant values recursive patterns. Phase 155 is done: slice 155a stops the cascading BC37251 after an error in an interpolated string. Wave 32 is done.

Wave 33 is planned as phases 156 to 160, from a probe of the shapes that VB application code meets in current libraries, judged by `docs/vbnext-mission.md`: date literals as `DateOnly` and `TimeOnly`, `Static` locals in `Async` and `Iterator` methods, a proposal for relational tests in positional patterns, and a review of the adopted symbolic spellings; VB-175, positional patterns through `ITuple`, is deferred. Slice 156a is done: the conversions of date literals to `DateOnly` and `TimeOnly` are locked. Phase 156 is withdrawn: under the language and framework API boundary that `docs/vbnext-mission.md` then adopted, VB-172 is rejected, and slice 156b will not be implemented. Phase 157 is done: slice 157a declares `Static` locals in `Async` and `Iterator` methods. Phase 158 is done: slice 158a approves VB-171 with the spelling `Case Is (> 0, "open")` and `Case Is (1 To 9, "draft")`, and slice 158b implements it. Phase 159 is done: slice 159a keeps the four adopted symbolic spellings, two of them flagged for a possible keyword alternative. Phase 160 is done: slice 160a brings the editor along for the wave 33 forms. Wave 33 is done.

After wave 33, `docs/vbnext-drift-review-wave33.md` reviews the project against `docs/vbnext-mission.md` and records the project's decisions: wave 34 is a hardening wave, for the debugger expression evaluator, formatting, Edit and Continue, and code fixes on the Vb.Next forms, and it reviews the pattern surface; the VB Razor, VBHTML, and MAUI stacks of the Direction stay open for a later decision. Wave 34 is planned as phases 161 to 165, from a probe of the debugger, Edit and Continue, and formatting on the Vb.Next forms: the debugger's expression evaluator, Edit and Continue beside a `Select Case` expression, formatting of `^n` and `a..b`, code fixes and refactorings, and a review of the pattern surface. Phase 161 is done: slice 161a evaluates Vb.Next forms in the debugger for a module built with `vbnext`. Phase 162 is done: slice 162a analyzes edits beside and inside a `Select Case` expression. Phase 163 is done: slice 163a formats `^1` and `1..2` without spaces. Phase 164 is done: slice 164a probes the code fixes and refactorings on the Vb.Next forms, fixes the compiler bugs, exceptions, and wrong edits it found on them, and records the rest in `docs/vbnext-vb179-review.md`, with VB-181 to VB-183 to follow. Phase 165 is done: slice 165a reviews the pattern surface in `docs/vbnext-vb180-review.md`, and the project keeps every form and freezes the surface, so a new pattern form needs a proposal that weighs the review. Wave 34 is done. `docs/vbnext-wave34-validation.md` records the audit at its end, the automated runs, and a Visual Studio session in the experimental instance: the debugger rows pass once this repo's expression evaluator is deployed, and the formatting and code fix rows pass. The two Edit and Continue rows stay Pending, because that Visual Studio loads no Hot Reload language service from upstream Roslyn, so the Edit and Continue work of wave 34 is not yet validated in Visual Studio and the session is not complete. Wave 35 is planned as phases 166 to 169, for VB-181, VB-182, and VB-183, the Vb.Next follow-ups of VB-179, and VB-184, deploying the expression evaluator with the other extensions; the upstream defects that VB-179 and the session found are kept apart. Phase 166 is done: slice 166a assigns through an index from the end of a call or a property, as in `Make()(^1) = 20`, `Make()(^2) += 5`, and `Items(^3) = 30`. Phase 167 is done: slice 167a renames an alias of a tuple or an array with its uses, and renames a record's positional property and its parameter together. Phase 168 is done: slice 168a stops extract method and introduce variable from breaking the `For Each ... Yield ... Next` of an XML literal, a guard `If` whose name is used after it, and a `Return` of a ByRef Structure, and the semantic model now binds the name of a guard `If` in the statements after it. Phase 169 is done: slice 169a deploys the debugger's expression evaluator from the repo path with the other three extensions. Wave 35 is done. `docs/vbnext-wave35-validation.md` records the audit at its end, the automated runs, the sample's wave 35 module, and a rerun of the VB-179 probe: the breaks that wave 35 targeted are gone, and it found two Vb.Next follow-ups, VB-185 and VB-186, and two upstream defects, recorded apart. Wave 36 is planned as phases 170 to 172: VB-185, the name of a call whose result is indexed from the end, which starts with an investigation of its cause in slice 170a before a fix in 170b; VB-186, introduce parameter on a type test that names its result; and VB-187, an assessment of the upstream defect where introduce parameter adds `Shared` in a `Module`, for a separate decision. The other upstream defects, the VB Razor, VBHTML, and MAUI stacks, and new syntax stay separate decisions. Slice 170a is done: `docs/vbnext-vb185-review.md` finds that the semantic model records the implicit `Me` or module receiver of a name in the receiver or the operand of `^n`, so that names such as `Make`, a field, or a property read as `Me` or the module there, and proposes a fix for the project to choose before slice 170b. Phase 170 is done: slice 170b records only the stored receiver or argument itself among compiler generated nodes, so those names have the symbols and types that they have without the index in the semantic model, rename, find references, go to definition, quick info, and the refactorings. Phase 171 is done: slice 171a stops introduce parameter on an expression that holds a type test naming its result with `Into`, and leaves it on a plain type test and on the operand of a named one. Phase 172 is formally closed: on November 27, 2026, the owner accepted slice 172a and disposition B, and accepted the existing corrections `24c4d6fb7ba1544ba9084b20af6383bcf95bdbb6` and `05cd8208345f03a94ef10ae5c2b4091ad6479c63`. No further VB-187 slice is authorized. The Edit and Continue rows of the wave 34 Visual Studio session stay Pending until a Visual Studio whose Hot Reload components match the repo's is installed. On December 22, 2026 (t584u), the owner accepted the t583u IDE-3D correction and verification report and formally accepted both demonstrated defect corrections within their verified scope: the bounded Option B Portable PDB compilation-level nullable context recovery, published in 78c5464626b with the IDE-3D regression tests, and the exception-safe SymbolDisplay pooled resource cleanup, published in 55f075bb791. The automated evaluator verification is accepted: 484/484 Visual Basic ExpressionCompiler tests and 122/122 Visual Basic ResultProvider tests passing in Debug on net472. Per-file #Nullable directives and generated-code defaults remain outstanding debugger context limitations, and existing Portable PDBs without the nullable entry, including Preview 4 builds, evaluate as Disable until recompiled with the updated compiler. The DebuggerDisplay CreateTypeContext discovery is a separate source-inspection finding with runtime behavior unverified. EE-5 remains a separate IDE-3D decision, and EE-6 remains assigned to IDE-3E. IDE-3D remains open; live IDE verification is not complete. IDE-3C remains closed with qualifications. Finding 1 and API-1 remain Preview 5 blockers. F57-P1 remains unsatisfied. Preview 4 remains the current preview release, and Preview 5 remains blocked. On December 23, 2026 (t594u), the owner accepted t592u and t593u as the completed automated IDE-3D remediation evidence, subject to the recorded qualifications, and authorized publication of the remediation in one atomic commit, 382919fd07c, with this documentation commit recording the acceptance. LF-1, LF-3, and LF-4 automated corrections are accepted; LF-2 emitted IL and CLR execution evidence is accepted, and the LF-2 live discrepancy remains open. Live re-verification of LF-1 through LF-4 together requires a separately authorized Release build, host shutdown and update resolution, and controlled deployment. IDE-3D remains open; both original live sessions remain not accepted. Finding 1 and API-1 remain Preview 5 blockers. Preview 4 remains the current preview release, and Preview 5 remains blocked. Later on December 23, 2026 (t621u), after isolated EE-only LF-2 remediation (t614u/t615u), controlled deployment of Release candidate 10AC2CDE898F00C2FF4643E1734B3AE1AB0A88F192308D7BEE8E5ABA20FCADA3 (t616u/t617u), and passing cross-framework live verification on net48 (t618u) and net10 (t620u), the owner formally accepted LF-2 within its demonstrated automated and cross-framework live verification scope and authorized publication: LF-2 OWNER ACCEPTED (t621u). All four live remediation findings (LF-1 through LF-4) are now complete within demonstrated scope. The LF-2 remediation was published as atomic implementation-and-test commit 53e8568c1dfcbd8669a390b1382f7ce37737f3eb (6 production files + 2 test files); all 6 production files and VbNextLf2StructureWithExperimentTests.vb remain byte-identical to the tested t615u source, while VbNextIde3dRemediationTests.vb includes only the authorized t621u CRLF-to-LF correction on lines 411-435 (no post-correction Release build performed; post-correction focused tests 21/21 pass). Historical failure records (t589u/t591u, t607u/t609u, t612u, t613u) and all qualifications (net48 console-output line-59 qualification, ordinary structure initializers outside LF-2 scope, non-boxable ByRefLike/restricted structure and setter boundaries, recurring VC MEF errors, pending VS 18.13.2 update) are preserved. IDE-3D formal closure pending (do not begin IDE-3E). Preview 4 current. Preview 5 blocked (Finding 1 and API-1 remain blockers). Later on December 23, 2026 (t622u), the owner accepted t621u as the completed LF-2 publication record and formally accepted IDE-3D within its demonstrated automated and live verification scope: IDE-3D: CLOSED WITH QUALIFICATIONS. All four live remediation findings, LF-1 through LF-4, are accepted within their demonstrated scope. The closure is documentation-only. Historical records preserved unchanged: the t589u `net10` and t591u `net48` original live sessions (COMPLETED WITH FAILURES — NOT ACCEPTED), the t607u `net10` and t609u `net48` reverifications on `03295724` (NOT ACCEPTED due to LF-2), the t612u boxed-copy reflection probe (FAILED), and the t613u `Array.ConvertAll` single-evaluation probe (INCONCLUSIVE), together with the accepted t614u/t615u automated remediation evidence and the passing net48 (t618u) and net10 (t620u) live sessions. Source-to-candidate distinction preserved: accepted deployed Release candidate `10AC2CDE898F00C2FF4643E1734B3AE1AB0A88F192308D7BEE8E5ABA20FCADA3` was built in t615u from pre-correction source; publication commit `53e8568c1dfcbd8669a390b1382f7ce37737f3eb` differs only by the authorized t621u CRLF-to-LF correction on lines 411–435 of `VbNextIde3dRemediationTests.vb`, and no post-correction Release build was performed. Retained qualifications and limitations: (1) net48 (t618u) LF-2 live verification: final total 19 was verified through console output, no separate line 59 inspection was supplied, and the exact number of breakpoint hits was not independently established; (2) ordinary structure initializer debugger limitation (`New PointRecord With {.X = 99, .Y = 2}`) is outside LF-2 scope and remains documented; (3) non-boxable `ByRefLike`/restricted structure boundaries and `ByRef`/`ByRefLike`/restricted setter parameter boundaries remain on the unrewritten path; (4) DebuggerDisplay `CreateTypeContext` remains runtime-unverified; (5) per-file `#Nullable` directives and generated-code defaults remain outstanding debugger context limitations; (6) EE-5 retains its accepted disposition, closed with documented limitation: Windows-format PDB modules evaluate as VB 17.13 with nullable Disable, and full VB.Next debugger expression support requires Portable or Embedded PDB compilation-options information; (7) EE-6 remains assigned to IDE-3E; (8) recurring Visual C++ MEF component DLL errors and the recurring Copilot.Interactions duplicate-registration error remain recorded; (9) the Visual Studio update `18.13.2` (`18.13.12514.329`) remains downloaded and pending while the installed version stays `18.13.12503.80`; (10) all IDE-3C carryforward qualifications remain preserved: PKG-1 unverified, F56-B1 historical static-scan qualification (including the December 10 merged `devenv.exe.config` limitation), F52-R1 offline extension-registration qualification, F30-K1 mandatory IDE-4 rollback deliverable, and the O-4/O-5 documentation obligations; (11) IDE-4 public installation, publisher identity, update and rollback obligations remain outstanding, including F30-K1 as a mandatory IDE-4 rollback deliverable (rollback is not represented as currently executable or verified). All Preview 5 blockers are preserved, including Finding 1 and API-1; IDE-3D closure does not constitute release readiness. IDE-3E is the next authorized roadmap phase and is not started; its implementation or investigation requires separate work and is not begun under this closure. The host pin remains `DiagnosticLaunched` and `OwnerSmokeAccepted` is not written; the deployed candidate, rollback generations and pending Visual Studio update are unchanged by this documentation-only closure. IDE-3E: NEXT — NOT STARTED. Preview 4: Current. Preview 5: Blocked. t561u: Remains paused. On December 24, 2026 (t630u), Donny formally accepted IDE-3E closure with the recorded qualifications ("I ACCEPT IDE-3E CLOSURE WITH THE RECORDED QUALIFICATIONS.") and authorized one documentation-only closure commit and fast-forward push to `vbnext/main`. Automated baseline at `816e2442f353ee491b174c0535a7ad58c1752fcf` (`net472`, repo-local SDK `11.0.100-rc.1.26425.128`): EE-6 `9/9` PASS (t623u); Features EnC `40/40` PASS reconciled (`39/39` in t623u + `1/1` `TopLevelEditingTests.Field_TypeUpdate_NullableUnchanged` in t624u, excluded by the t623u filter); Emit EnC `6/6` PASS (t623u). Live verification on Stable VS 18.13 (`63d3154bVbNextStable`, deployed candidate `10AC2CDE898F00C2FF4643E1734B3AE1AB0A88F192308D7BEE8E5ABA20FCADA3`) across Sessions 1–3 (`t626u`, `t627u`, `t629u`): Stable Hot Reload availability PASS, Wave 34 rows 4–5 PASS, ENC-3 PASS, ENC-4 `net10` PASS and `net48` PASS (qualified), ENC-5 PASS with t625u upstream Roslyn assessment, EE-6 `net10` PASS and `net48` PASS (qualified), HR-2 PASS, HR-3 PASS (Ctrl+F5 without debugger), HR-6 PASS (WPF fixture, no XAML limitation demonstrated), HR-4 N/A (.NET Framework runtime limitation), HR-5 N/A (`dotnet watch` out of scope). Retained qualifications preserved without weakening: `net48` rude-edit dialog discrepancy remains UNRESOLVED; `net48` uninterrupted multi-generation EE-6 verification was not fully established; synchronous `Using` acceptance reflects upstream Roslyn behavior (t625u); initial `net48` post-update EE-6 `6/7` explained by undo setting `.X = 0` (corrected `.X = 20` passed `7/7`); `22:42:12` unexpected Hot Reload error preserved without assigned root cause; Session 1 `items(1..^1)` expectation correction and `"default-ENC"` input deviation preserved; t628u NuGet HTTP cache updates preserved as fixture-build side effects; HR-6 process identity observations preserved without claiming equivalence (owner-reported XAML diagnostics PID `14360` at `05:59:02.14` vs verified running PID `21928` started `06:02:10` CST after a `06:02:10` rebuild); all carried IDE-3A..3D qualifications (PKG-1, F56-B1, F52-R1, F30-K1 mandatory IDE-4 executable rollback deliverable, O-4/O-5, EE-5 Windows PDB limitation, debugger context/structure boundaries, recurring VC MEF/Copilot ActivityLog errors, pending VS update `18.13.2`, source-to-candidate distinction) preserved. IDE-4 handoff scope (PKG-1 public installation/packaging, publisher identity/signing, F30-K1 executable rollback, VS update resilience, F56-B1/F52-R1 disposition, O-4/O-5 documentation) is recorded without starting implementation. All Preview 5 blockers (including Finding 1 and API-1) remain separate; host pin remains `DiagnosticLaunched`. IDE-3E: CLOSED WITH QUALIFICATIONS. IDE-3: CLOSED WITH QUALIFICATIONS. IDE-4: NEXT — NOT STARTED. Preview 4: Current. Preview 5: Blocked. t561u: Remains paused.

IDE-4 (Public Visual Studio identity, packaging, installer lifecycle, servicing-update compatibility, standalone distribution, and user documentation — Stages 0–8) is formally **CLOSED WITH EXPLICIT QUALIFICATIONS** on December 24, 2026 (`t645u`; Stage 0–7 commits `91296de8`, `5fc6f4e1`, `3df7565c`, `75e39264`, `f39cdcf7`, `0b960650`, `9d1525e0`; full closure matrix in `docs/vbnext-ide4-decision-record.md`). All 11 approved IDE-4 requirements are reconciled as satisfied or covered by explicitly accepted qualifications, including `PKG-1` public packaging (distinguished from historical unverified `FormsPreviewerPackage`), `F30-K1` executable rollback, `F56-B1` merged `devenv.exe.config` verification, `F52-R1` extension registration readback, `O-4/O-5` documentation reconciliation, `Dark Matter Software` publisher/MIT notices, unsigned-preview policy, `RefreshForVsUpdate` servicing-update verification (`18.13.0` -> `18.13.2`), built-in verified host matrix (`18.13.12503.80` and `18.13.12514.329`), and reproducible standalone distribution (`vbnext/packaging/Build-VbNextPublicDistribution.ps1`) + user documentation. Retained qualifications preserved without weakening: servicing-update only (minor-version VS update compatibility outstanding), MEF/config managed assembly provenance (no complete direct runtime enumeration claim), historical `FormsPreviewerPackage` unresolved, unsigned preview only (no stable-release signing readiness claim), validated Stage 7 development payload distinguished from future Preview 5 artifact, `VbNextStable` preserved untouched and requiring refresh before use on `18.13.12514.329`, and all Stage 2–5 and IDE-3 qualifications preserved. Existing Preview 5 and desktop release-readiness blockers (`Finding 1`, `API-1`, `F57-P1`, `t561u`, Roadmap item 13 Desktop and server production readiness) remain separate and unchanged in scope and status. **IDE-4: CLOSED WITH EXPLICIT QUALIFICATIONS. Preview 4: Current. Preview 5: Blocked. t561u: Remains paused.**


On December 24, 2026 (`t647u`), Donny accepted the bounded `API-1` remediation under `t646u` and authorized formal `API-1` closure and publication. `API-1` is formally **CLOSED** and is removed from the outstanding Preview 5 blocker list. Published tested files: `TypeStatementSyntax.vb`, `SyntaxNodes.BackCompat.vb`, `NullableFlowAnalysis.vb`, `PublicAPI.Unshipped.txt`, and `Api1BackCompatTests.vb`. Recorded `t646u` facts: all eight shipped `Update(...)` signatures restored; `433` intentional public API declarations reconciled and two obsolete unshipped `SyntaxFactory.TypeCaseClause` declarations removed; five `RS0030` violations corrected; zero remaining `RS0016`, `RS0017`, or `RS0030` diagnostics on `net10.0` and `netstandard2.0`; zero newly introduced normalized diagnostics; `Api1BackCompatTests` `11/11` passed; syntax tests `157` passed, `0` failed, `2` pre-existing skipped; nullable tests `21/21` passed; `PublicAPI.Shipped.txt`, generated files, and unrelated diagnostic dispositions preserved. Evidence: `D:\Development\VBNext\Evidence\API1\api1-remediation-t646u\api1-remediation-consolidated-report-t646u.md` (`13,524` B, SHA-256 `120E57DAC35C2E87B1E2C4B2766FB3A3914C7A8ED9D79C8E9A73CD471BADFBFE`). Remaining outstanding Preview 5 and desktop release-readiness obligations: `Finding 1` (open, requires disposition before Preview 5), `F57-P1` (unsatisfied), `t561u` (remains paused), Roadmap item 13 (Desktop and server production readiness), and deferred IDE-3 items. **API-1: CLOSED. Finding 1: OPEN. Preview 4: Current. Preview 5: Blocked. t561u: Remains paused.**

On December 24, 2026 (`t648u`), Donny accepted the `t647u` API-1 closure and publication and authorized Finding 1 formal disposition and publication. Finding 1 is closed as an **ACCEPTED COMPATIBILITY QUALIFICATION** of the proprietary legacy Visual Basic project system, not as a fixed defect, and is removed from the active Preview 5 blocker list while its historical evidence and qualification are preserved. Recorded qualification: (1) Traditional non-SDK Visual Basic projects storing `LangVersion=vbnext` continue to receive the Microsoft project-system warning: `Load of property 'LangVersion' failed. The specified language version is invalid.` (2) The warning originates from proprietary `msvbprj.dll` / `msvbprjui.dll` validation, not the Roslyn compiler. (3) The stored project-file value remains `vbnext`. (4) Existing evidence demonstrates successful VB.Next compilation. (5) The traditional evaluated-option overlay (`470dedf458e363fce45d4f9056ea8ed26e0e2f46`) aligns Roslyn workspace options with the evaluated project-file language version. (6) The overlay does not suppress, hide, or remove the Microsoft warning. (7) Legacy DTE `LangVersion` read limitations remain documented. (8) SDK-style CPS projects do not encounter this proprietary legacy validator. (9) No supported Roslyn-side remediation for the warning itself has been identified. Preserved prohibitions: no modification of proprietary Microsoft binaries, no warning suppression as a substitute for remediation, and no forced SDK-style migration. Remaining outstanding Preview 5 and desktop release-readiness obligations: `F57-P1` (unsatisfied), `t561u` (remains paused), Roadmap item 13 (Desktop and server production readiness), and deferred IDE-3 items. **Finding 1: CLOSED AS ACCEPTED COMPATIBILITY QUALIFICATION. API-1: CLOSED. F57-P1: unsatisfied. Preview 4: Current. Preview 5: Blocked. t561u: Remains paused.**

On December 24, 2026 (`t649u`), Donny accepted the `t648u` Finding 1 closure and publication and authorized formal `F57-P1` disposition and `t561u` supersession. `F57-P1` is closed administratively as an **ACCEPTED UNRESOLVED HISTORICAL QUALIFICATION** and is removed from the active Preview 5 blocker list, while the original unsatisfied technical result is preserved permanently. Recorded explicitly: (1) the original `F57-P1` acceptance requirement remains `UNSATISFIED`; (2) required historical evidence is permanently unavailable according to the established evidence records; (3) byte-exact historical reconstruction cannot be established; (4) the original acceptance rule and date window (`12/14/2026` through `12/19/2026`) remain unchanged; (5) no replacement baseline is adopted; (6) missing historical bytes are not classified as reconstructed, verified, or harmless; (7) subsequent successful preservation evidence does not retroactively satisfy `F57-P1`. The paused `t561u` execution state is closed as **SUPERSEDED BY SUBSEQUENT ACCEPTED WORK**, referencing the existing accepted dispositions for all 28 assembly comparisons (`t560u` + `t561u-r3`), M1-a synthetic verification (rescored PASS at R4, short-lived-process sampling limitation preserved), WF8-B4, F59-M1, WF8-B5 and the 1,085 passing CodeModel (`1,043/1,043`) and contained-language (`42/42`) tests, and the WF8-B6 qualified owner exception (`t565u`). The original R4 bounded stop, historical execution limitations, and unverified loaded compiler provenance are preserved. The original `t561u` execution is not classified as a successful completed run, and its consumed verification work is not resumed or repeated. Closure of the historical Preview 5 blockers (`API-1`, Finding 1, and `F57-P1`) does not establish Preview 5 release readiness. Remaining release-readiness obligations: Roadmap item 13 (Desktop and server production readiness), deferred IDE-3 items (including the unresolved `net48` rude-edit dialog discrepancy and `FC-18.14` Insiders forward-compatibility), existing qualifications, and existing security advisory dispositions. **F57-P1: ACCEPTED UNRESOLVED HISTORICAL QUALIFICATION; original requirement UNSATISFIED. t561u: SUPERSEDED BY SUBSEQUENT ACCEPTED WORK. Finding 1: CLOSED AS ACCEPTED COMPATIBILITY QUALIFICATION. API-1: CLOSED. Preview 4: Current. Preview 5: Not released and not authorized.**
