' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Generic
Imports System.Collections.Immutable
Imports System.Globalization
Imports System.Runtime.CompilerServices
Imports System.Threading
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax

Namespace Microsoft.CodeAnalysis.VisualBasic

    ''' <summary>
    ''' Nullable flow state for locals, parameters, and stable member storage.
    ''' Declared annotations stay on the symbols.
    ''' This walker does not change definite assignment, reachability diagnostics, or generated IL.
    '''
    ''' Member slots are (receiver, path), not the field or property symbol alone.
    ''' Me, MyClass, and MyBase share the current instance. Shared members use one slot.
    ''' A local or parameter receiver is stable storage for that variable.
    ''' Nested paths hang off that receiver and are dropped when a parent is replaced.
    ''' Reference assignments between locals link aliases; a write through one alias
    ''' drops non-null facts on the others. Calls, awaits, and lambdas drop facts only
    ''' for receivers they can reach. Auto-properties are field-like. Other getters are
    ''' calls and do not keep a fact across reads. Array indices and parameterized
    ''' properties are not stable slots; their element contracts come from the
    ''' substituted annotation or accessor.
    '''
    ''' Constructor initialization is separate from the declared annotation.
    ''' A non-nullable field or auto-property starts MaybeNull until an initializer
    ''' or assignment proves NotNull. The declaration itself is not that proof.
    ''' Initializers run only for a constructor that does not delegate with Me.New,
    ''' and they run after a base constructor returns. Shared constructors use the
    ''' shared initializer list. A normal exit is a reachable Return, Exit Sub,
    ''' Exit Function, Exit Property, or fall-through. Throw does not establish
    ''' a member postcondition. MemberNotNull is applied to the callee receiver
    ''' after invalidation. A method's own attribute is not evidence that its body
    ''' satisfies that attribute.
    ''' </summary>
    Friend NotInheritable Class NullableFlowAnalysis
        Inherits BoundTreeWalkerWithStackGuard

        Private Enum FlowNullability
            Unknown
            NotNull
            MaybeNull
        End Enum

        Private NotInheritable Class MemberSlot
            Implements IEquatable(Of MemberSlot)

            Friend ReadOnly Receiver As Symbol
            Friend ReadOnly IsShared As Boolean
            Private ReadOnly _path As Symbol()
            Private ReadOnly _hash As Integer

            Friend Sub New(receiver As Symbol, isShared As Boolean, path As Symbol())
                Me.Receiver = receiver
                Me.IsShared = isShared
                _path = path
                Dim hash = If(isShared, 17, 23)
                If receiver IsNot Nothing Then
                    hash = (hash * 31) Xor receiver.GetHashCode()
                End If

                For Each item In path
                    hash = (hash * 31) Xor If(item Is Nothing, 0, item.GetHashCode())
                Next

                _hash = hash
            End Sub

            Friend ReadOnly Property LeafSymbol As Symbol
                Get
                    Return _path(_path.Length - 1)
                End Get
            End Property

            Friend ReadOnly Property Depth As Integer
                Get
                    Return _path.Length
                End Get
            End Property

            Friend Function WithReceiver(receiver As Symbol) As MemberSlot
                Return New MemberSlot(receiver, IsShared, _path)
            End Function

            Friend Function SamePath(other As MemberSlot) As Boolean
                If other Is Nothing OrElse IsShared <> other.IsShared OrElse _path.Length <> other._path.Length Then
                    Return False
                End If

                For index = 0 To _path.Length - 1
                    If Not SameSymbol(_path(index), other._path(index)) Then
                        Return False
                    End If
                Next

                Return True
            End Function

            Friend Function Prefix(count As Integer) As MemberSlot
                If count <= 0 OrElse count > _path.Length Then
                    Return Nothing
                End If

                Dim path(count - 1) As Symbol
                Array.Copy(_path, path, count)
                Return New MemberSlot(Receiver, IsShared, path)
            End Function

            Friend Function Suffix(skip As Integer) As Symbol()
                Dim length = _path.Length - skip
                If length <= 0 Then
                    Return Array.Empty(Of Symbol)()
                End If

                Dim path(length - 1) As Symbol
                Array.Copy(_path, skip, path, 0, length)
                Return path
            End Function

            Friend Function StartsWith(prefix As MemberSlot) As Boolean
                If IsShared <> prefix.IsShared OrElse Not SameSymbol(Receiver, prefix.Receiver) OrElse prefix._path.Length > _path.Length Then
                    Return False
                End If

                For index = 0 To prefix._path.Length - 1
                    If Not SameSymbol(_path(index), prefix._path(index)) Then
                        Return False
                    End If
                Next

                Return True
            End Function

            Public Overloads Function Equals(other As MemberSlot) As Boolean Implements IEquatable(Of MemberSlot).Equals
                If other Is Nothing OrElse IsShared <> other.IsShared OrElse _path.Length <> other._path.Length OrElse Not SameSymbol(Receiver, other.Receiver) Then
                    Return False
                End If

                For index = 0 To _path.Length - 1
                    If Not SameSymbol(_path(index), other._path(index)) Then
                        Return False
                    End If
                Next

                Return True
            End Function

            Public Overrides Function Equals(obj As Object) As Boolean
                Return Equals(TryCast(obj, MemberSlot))
            End Function

            Public Overrides Function GetHashCode() As Integer
                Return _hash
            End Function

            Private Shared Function SameSymbol(left As Symbol, right As Symbol) As Boolean
                If left Is right Then
                    Return True
                End If

                If left Is Nothing OrElse right Is Nothing Then
                    Return False
                End If

                Return left.Equals(right)
            End Function
        End Class

        Private NotInheritable Class FlowSnapshot
            Friend ReadOnly Reachable As Boolean
            Friend ReadOnly Slots As Dictionary(Of Symbol, FlowNullability)
            Friend ReadOnly Members As Dictionary(Of MemberSlot, FlowNullability)
            Friend ReadOnly Escaped As HashSet(Of Symbol)
            Friend ReadOnly Published As HashSet(Of Symbol)
            Friend ReadOnly Original As Dictionary(Of Symbol, FlowNullability)
            Friend ReadOnly Carriers As Dictionary(Of Symbol, Symbol)
            Friend ReadOnly Stores As Dictionary(Of MemberSlot, Symbol)

            Friend Sub New(reachable As Boolean, slots As Dictionary(Of Symbol, FlowNullability), members As Dictionary(Of MemberSlot, FlowNullability), escaped As HashSet(Of Symbol), published As HashSet(Of Symbol), original As Dictionary(Of Symbol, FlowNullability), carriers As Dictionary(Of Symbol, Symbol), stores As Dictionary(Of MemberSlot, Symbol))
                Me.Reachable = reachable
                Me.Slots = slots
                Me.Members = members
                Me.Escaped = escaped
                Me.Published = published
                Me.Original = If(original, New Dictionary(Of Symbol, FlowNullability)())
                Me.Carriers = If(carriers, New Dictionary(Of Symbol, Symbol)())
                Me.Stores = If(stores, New Dictionary(Of MemberSlot, Symbol)())
            End Sub
        End Class

        Private NotInheritable Class ConditionSplit
            Friend WhenTrue As FlowSnapshot
            Friend WhenFalse As FlowSnapshot
        End Class

        Private Const MaxLoopIterations As Integer = 8
        Private Const MaxGotoPasses As Integer = 4

        Private ReadOnly _method As MethodSymbol
        Private _returnMethod As MethodSymbol
        Private ReadOnly _diagnostics As DiagnosticBag
        Private ReadOnly _project As NullableContextOptions
        Private _reachable As Boolean
        Private _state As Dictionary(Of Symbol, FlowNullability)
        Private _members As Dictionary(Of MemberSlot, FlowNullability)
        Private _escaped As HashSet(Of Symbol)
        Private _published As HashSet(Of Symbol)
        Private ReadOnly _aliases As Dictionary(Of Symbol, Symbol)
        Private ReadOnly _memberWrites As Dictionary(Of MemberSlot, Integer)
        Private ReadOnly _jumps As Dictionary(Of LabelSymbol, FlowSnapshot)
        Private ReadOnly _captured As HashSet(Of Symbol)
        Private ReadOnly _visitedLabels As HashSet(Of LabelSymbol)
        Private ReadOnly _reported As HashSet(Of String)
        Private ReadOnly _writes As Dictionary(Of Symbol, Integer)
        Private _original As Dictionary(Of Symbol, FlowNullability)
        Private _carriers As Dictionary(Of Symbol, Symbol)
        Private _stores As Dictionary(Of MemberSlot, Symbol)
        Private _returnPreserved As HashSet(Of Symbol)
        Private _hasReturnPreserved As Boolean
        Private _sawCycle As Boolean
        Private _cancellationToken As CancellationToken
        Private _proofResult As BodyProof
        Private _activeHandler As LabelSymbol
        Private _resumeNext As Boolean
        Private ReadOnly _handlerNulls As New HashSet(Of Symbol)()
        Private ReadOnly _handlerNullNames As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Private ReadOnly _handlerMutated As New HashSet(Of Symbol)()
        Private ReadOnly _handlersWithResume As New HashSet(Of LabelSymbol)()
        Private ReadOnly _exceptionStates As List(Of FlowSnapshot)
        Private _writeClock As Integer
        Private _isolation As Integer
        Private _needsRewalk As Boolean
        Private _summaryOnly As Boolean
        Private _summaryEntered As Boolean
        Private _captureOnly As Boolean
        Private _expressions As Dictionary(Of BoundExpression, NullabilityInfo)
        Private _bodyProof As Boolean
        Private _initializerPass As Boolean
        Private _applyInitializersAfterBase As Boolean
        Private _initializerClock As Integer
        Private _initializersApplied As Boolean
        Private _userMayHaveMutated As Boolean
        Private _body As BoundBlock
        Private _pendingContracts As List(Of Symbol)
        Private ReadOnly _normalExits As New List(Of NormalExit)()

        Private Structure NormalExit
            Friend Snapshot As FlowSnapshot
            Friend Syntax As SyntaxNode
            Friend Sense As ExitSense
            Friend HasReturn As Boolean
            Friend ReturnState As FlowNullability
            Friend Preserved As HashSet(Of Symbol)
            Friend Unwritten As HashSet(Of Symbol)
        End Structure

        Private Enum ExitSense
            Any
            WhenTrue
            WhenFalse
            UnknownBoolean
        End Enum

        Private NotInheritable Class ConstructorFacts
            Friend ReadOnly Established As New Dictionary(Of MethodSymbol, HashSet(Of Symbol))()
            Friend ReadOnly Completes As New Dictionary(Of MethodSymbol, Boolean)()
            Friend ReadOnly Initializers As New Dictionary(Of Symbol, Dictionary(Of MemberSlot, FlowNullability))()
            Friend ReadOnly InitializersBound As New Dictionary(Of Symbol, ImmutableArray(Of BoundInitializer))()
            Friend ReadOnly ContractCallees As New Dictionary(Of MethodSymbol, ImmutableArray(Of MethodSymbol))()
            Friend ReadOnly BodyProofs As New Dictionary(Of MethodSymbol, BodyProof)()

            ''' <summary>
            ''' Tests only: called with each method just before its body proof is computed, so a test can end a proof
            ''' computation with an exception. Every access holds the lock on this object.
            ''' </summary>
            Friend ProofStartingForTesting As Action(Of MethodSymbol)

            ''' <summary>
            ''' The method bodies each thread is analyzing, keyed by managed thread id. Recursion is a property of one
            ''' call chain, so only the calling thread's own chain can form a cycle. A body that another thread is
            ''' analyzing at the same time is not a cycle. Every access holds the lock on this object. A chain is
            ''' removed when its last body leaves, so a reused thread id never observes an earlier thread's chain.
            ''' </summary>
            Private ReadOnly _bodyChains As New Dictionary(Of Integer, BodyChain)()

            ''' <summary>
            ''' Enters <paramref name="key"/> on the calling thread's chain. Returns False, and changes nothing, when the
            ''' body is already in progress on this thread. Call while holding the lock.
            ''' </summary>
            Friend Function TryEnterBody(key As MethodSymbol) As Boolean
                Dim thread = Environment.CurrentManagedThreadId
                Dim chain As BodyChain = Nothing
                If Not _bodyChains.TryGetValue(thread, chain) Then
                    chain = New BodyChain()
                    _bodyChains.Add(thread, chain)
                End If

                If Not chain.InProgress.Add(key) Then
                    Return False
                End If

                chain.Stack.Add(key)
                Return True
            End Function

            ''' <summary>
            ''' Leaves a body that <see cref="TryEnterBody"/> entered on the calling thread. Call while holding the lock.
            ''' </summary>
            Friend Sub LeaveBody(key As MethodSymbol)
                Dim thread = Environment.CurrentManagedThreadId
                Dim chain As BodyChain = Nothing
                If Not _bodyChains.TryGetValue(thread, chain) Then
                    Return
                End If

                chain.InProgress.Remove(key)
                Dim index = chain.Stack.LastIndexOf(key)
                If index >= 0 Then
                    chain.Stack.RemoveAt(index)
                End If

                If chain.Stack.Count = 0 Then
                    _bodyChains.Remove(thread)
                End If
            End Sub

            ''' <summary>
            ''' Tests only: the number of proof schedulings that started while an evaluation of the same compilation was in
            ''' progress on the calling thread, meaning that dependency discovery did not anticipate a dependency. Every
            ''' access holds the lock on this object.
            ''' </summary>
            Friend NestedSchedulingsForTesting As Integer

            ''' <summary>
            ''' Publishes the proofs of one completed component at once. A proof that another analysis published first is
            ''' kept: a component's proofs do not depend on which analysis computed them. Call while holding the lock.
            ''' </summary>
            Friend Sub PublishProofs(proofs As List(Of KeyValuePair(Of MethodSymbol, BodyProof)))
                For Each pair In proofs
                    If Not BodyProofs.ContainsKey(pair.Key) Then
                        BodyProofs.Add(pair.Key, pair.Value)
                    End If
                Next
            End Sub

            ''' <summary>
            ''' The constructors each thread is summarizing, keyed by managed thread id. As with bodies, only the calling
            ''' thread's own summaries form a Me.New cycle; a constructor that another thread is summarizing is summarized
            ''' again. Every access holds the lock on this object. An empty set is removed.
            ''' </summary>
            Private ReadOnly _summaryChains As New Dictionary(Of Integer, HashSet(Of MethodSymbol))()

            ''' <summary>
            ''' Starts summarizing <paramref name="constructor"/> on the calling thread. Returns False, and changes nothing,
            ''' when this thread is already summarizing it. Call while holding the lock.
            ''' </summary>
            Friend Function TryEnterSummary(constructor As MethodSymbol) As Boolean
                Dim thread = Environment.CurrentManagedThreadId
                Dim chain As HashSet(Of MethodSymbol) = Nothing
                If Not _summaryChains.TryGetValue(thread, chain) Then
                    chain = New HashSet(Of MethodSymbol)()
                    _summaryChains.Add(thread, chain)
                End If

                Return chain.Add(constructor)
            End Function

            ''' <summary>Ends a summary that <see cref="TryEnterSummary"/> started on the calling thread. Call while holding the lock.</summary>
            Friend Sub LeaveSummary(constructor As MethodSymbol)
                Dim thread = Environment.CurrentManagedThreadId
                Dim chain As HashSet(Of MethodSymbol) = Nothing
                If _summaryChains.TryGetValue(thread, chain) AndAlso chain.Remove(constructor) AndAlso chain.Count = 0 Then
                    _summaryChains.Remove(thread)
                End If
            End Sub

            ''' <summary>The number of threads summarizing a constructor. Call while holding the lock.</summary>
            Friend ReadOnly Property ThreadsWithSummariesInProgress As Integer
                Get
                    Return _summaryChains.Count
                End Get
            End Property

            ''' <summary>The number of threads with a body in progress. Call while holding the lock.</summary>
            Friend ReadOnly Property ThreadsWithBodiesInProgress As Integer
                Get
                    Return _bodyChains.Count
                End Get
            End Property
        End Class

        Private NotInheritable Class BodyChain
            Friend ReadOnly InProgress As New HashSet(Of MethodSymbol)()
            Friend ReadOnly Stack As New List(Of MethodSymbol)()
        End Class

        ''' <summary>
        ''' What a method body proves about every execution of the method: it never completes normally, every normal
        ''' return yields a non-Nothing reference, and the listed ByRef parameters are non-Nothing at every normal exit.
        ''' The empty proof claims nothing. A proof of a member of a recursive component carries that component; only
        ''' another member of the same component reads its facts instead of the declared contract.
        ''' </summary>
        Private NotInheritable Class BodyProof
            ''' <summary>Claims nothing; reaches a cycle without belonging to the caller's component.</summary>
            Friend Shared ReadOnly Cyclic As New BodyProof() With {.ReachesCycle = True}
            Friend NoNormalExit As Boolean
            Friend ReturnNotNull As Boolean
            Friend ReachesCycle As Boolean
            Friend NotNullParameters As HashSet(Of Integer)
            Friend Component As ProofComponent

            ''' <summary>The union of two fact sets. Each fact of either set holds, so every fact of the union holds.</summary>
            Friend Shared Function Join(left As BodyProof, right As BodyProof, component As ProofComponent) As BodyProof
                Dim parameters As New HashSet(Of Integer)()
                If left.NotNullParameters IsNot Nothing Then
                    parameters.UnionWith(left.NotNullParameters)
                End If

                If right.NotNullParameters IsNot Nothing Then
                    parameters.UnionWith(right.NotNullParameters)
                End If

                Return New BodyProof With {
                    .NoNormalExit = left.NoNormalExit OrElse right.NoNormalExit,
                    .ReturnNotNull = left.ReturnNotNull OrElse right.ReturnNotNull,
                    .ReachesCycle = True,
                    .NotNullParameters = parameters,
                    .Component = component
                }
            End Function

            Friend Function SameFacts(other As BodyProof) As Boolean
                Return NoNormalExit = other.NoNormalExit AndAlso
                    ReturnNotNull = other.ReturnNotNull AndAlso
                    Count(NotNullParameters) = Count(other.NotNullParameters) AndAlso
                    (NotNullParameters Is Nothing OrElse other.NotNullParameters Is Nothing OrElse NotNullParameters.SetEquals(other.NotNullParameters))
            End Function

            Private Shared Function Count(parameters As HashSet(Of Integer)) As Integer
                Return If(parameters Is Nothing, 0, parameters.Count)
            End Function
        End Class

        ''' <summary>The members of one recursive component whose proofs were evaluated together.</summary>
        Private NotInheritable Class ProofComponent
            Friend ReadOnly Members As HashSet(Of MethodSymbol)

            Friend Sub New(members As HashSet(Of MethodSymbol))
                Me.Members = members
            End Sub
        End Class

        ''' <summary>
        ''' Collects the source methods a body can call: every call and object-creation constructor, including those in
        ''' unreachable code. This is a superset of the calls the flow walker reaches.
        ''' </summary>
        Private NotInheritable Class ProofDependencyWalker
            Inherits BoundTreeWalkerWithStackGuard

            Private ReadOnly _compilation As VisualBasicCompilation
            Private ReadOnly _self As MethodSymbol
            Private ReadOnly _seen As New HashSet(Of MethodSymbol)()
            Friend ReadOnly Callees As New List(Of MethodSymbol)()

            Friend Sub New(compilation As VisualBasicCompilation, self As MethodSymbol)
                _compilation = compilation
                _self = self
            End Sub

            Private Sub Add(method As MethodSymbol)
                If method Is Nothing Then
                    Return
                End If

                ' X-1: a call to a partial method depends on its executable implementation part; a call to a partial
                ' method without an implementation is removed by the compiler and has no body to depend on.
                Dim key = ExecutableMethod(method.OriginalDefinition)
                If key IsNot Nothing AndAlso TypeOf key Is SourceMethodSymbol AndAlso key.DeclaringCompilation Is _compilation AndAlso Not key.Equals(_self) AndAlso _seen.Add(key) Then
                    Callees.Add(key)
                End If
            End Sub

            Public Overrides Function VisitCall(node As BoundCall) As BoundNode
                Add(node.Method)
                Return MyBase.VisitCall(node)
            End Function

            Public Overrides Function VisitObjectCreationExpression(node As BoundObjectCreationExpression) As BoundNode
                Add(node.ConstructorOpt)
                Return MyBase.VisitObjectCreationExpression(node)
            End Function
        End Class

        ''' <summary>
        ''' The component evaluation in progress on the calling thread: the current approximation of each member of the
        ''' part being evaluated, and the methods whose proofs are not complete yet.
        ''' </summary>
        Private NotInheritable Class ProofEvaluation
            Friend ReadOnly Compilation As VisualBasicCompilation
            Friend ReadOnly Outer As ProofEvaluation
            Friend ReadOnly Scheduler As ProofScheduler
            Friend Values As Dictionary(Of MethodSymbol, BodyProof)
            Friend Reached As HashSet(Of MethodSymbol)
            Friend CurrentMember As MethodSymbol

            Friend Sub New(compilation As VisualBasicCompilation, outer As ProofEvaluation, scheduler As ProofScheduler)
                Me.Compilation = compilation
                Me.Outer = outer
                Me.Scheduler = scheduler
            End Sub

            ''' <summary>
            ''' The approximation of a member of the part being evaluated, which records the call as reached; the claim-
            ''' nothing proof of a method whose proof is still incomplete; otherwise Nothing.
            ''' </summary>
            Friend Function TryRead(key As MethodSymbol) As BodyProof
                Dim value As BodyProof = Nothing
                If Values IsNot Nothing AndAlso Values.TryGetValue(key, value) Then
                    Reached?.Add(key)
                    Return value
                End If

                Return If(Scheduler.IsIncomplete(key), BodyProof.Cyclic, Nothing)
            End Function
        End Class

        <ThreadStatic>
        Private Shared s_activeEvaluation As ProofEvaluation

        ''' <summary>
        ''' Computes body proofs without recursion proportional to the call chain. Dependency discovery is an iterative
        ''' Tarjan walk over the syntactic call graph, so each strongly connected component completes after every
        ''' component it calls. A component of one method is walked once. A recursive component is evaluated by a
        ''' worklist that starts from the empty proof and joins each new result into the member's value, so every value
        ''' is derived from values that were already sound. When the calls actually reached in the converged evaluation do
        ''' not connect the whole component, it is split along the reached calls and each part is evaluated again, so a
        ''' cycle that closes only through unreachable code is not a cycle. All state is local to one scheduler; a
        ''' component's proofs are published together only after the component converged.
        ''' </summary>
        Private NotInheritable Class ProofScheduler
            Private NotInheritable Class Node
                Friend ReadOnly Method As MethodSymbol
                Friend ReadOnly Index As Integer
                Friend LowLink As Integer
                Friend OnStack As Boolean
                Friend Done As Boolean
                Friend Callees As List(Of MethodSymbol)
                Friend NextCallee As Integer
                Friend Body As BoundBlock
                Friend Binding As BindingDiagnosticBag

                Friend Sub New(method As MethodSymbol, index As Integer)
                    Me.Method = method
                    Me.Index = index
                    LowLink = index
                End Sub
            End Class

            Private ReadOnly _compilation As VisualBasicCompilation
            Private ReadOnly _stored As ConstructorFacts
            Private ReadOnly _project As NullableContextOptions
            Private ReadOnly _cancellationToken As CancellationToken
            Private ReadOnly _outer As ProofEvaluation
            Private ReadOnly _nodes As New Dictionary(Of MethodSymbol, Node)()
            Private ReadOnly _tarjan As New Stack(Of Node)()
            Private ReadOnly _results As New Dictionary(Of MethodSymbol, BodyProof)()

            Private Sub New(compilation As VisualBasicCompilation, stored As ConstructorFacts, project As NullableContextOptions, cancellationToken As CancellationToken)
                _compilation = compilation
                _stored = stored
                _project = project
                _cancellationToken = cancellationToken
                _outer = s_activeEvaluation
            End Sub

            Friend Shared Function Compute(key As MethodSymbol, stored As ConstructorFacts, project As NullableContextOptions, cancellationToken As CancellationToken) As BodyProof
                Dim scheduler As New ProofScheduler(key.DeclaringCompilation, stored, project, cancellationToken)
                If scheduler.IsNestedInSameCompilation() Then
                    SyncLock stored
                        stored.NestedSchedulingsForTesting += 1
                    End SyncLock
                End If

                Return scheduler.Run(key)
            End Function

            Private Function IsNestedInSameCompilation() As Boolean
                Dim active = _outer
                While active IsNot Nothing
                    If active.Compilation Is _compilation Then
                        Return True
                    End If

                    active = active.Outer
                End While

                Return False
            End Function

            ''' <summary>A method discovered by this scheduler whose proof is not complete.</summary>
            Friend Function IsIncomplete(key As MethodSymbol) As Boolean
                Dim node As Node = Nothing
                Return _nodes.TryGetValue(key, node) AndAlso Not node.Done
            End Function

            Private Function IsIncompleteOutside(key As MethodSymbol) As Boolean
                Dim active = _outer
                While active IsNot Nothing
                    If active.Compilation Is _compilation AndAlso active.Scheduler.IsIncomplete(key) Then
                        Return True
                    End If

                    active = active.Outer
                End While

                Return False
            End Function

            Private Function TryGetPublished(key As MethodSymbol, ByRef proof As BodyProof) As Boolean
                If _results.TryGetValue(key, proof) Then
                    Return True
                End If

                SyncLock _stored
                    Return _stored.BodyProofs.TryGetValue(key, proof)
                End SyncLock
            End Function

            Private Function Run(root As MethodSymbol) As BodyProof
                Dim result As BodyProof = Nothing
                If TryGetPublished(root, result) Then
                    Return result
                End If

                Try
                    Dim frames As New Stack(Of Node)()
                    frames.Push(Discover(root))
                    While frames.Count > 0
                        Dim frame = frames.Peek()
                        If frame.NextCallee < frame.Callees.Count Then
                            Dim callee = frame.Callees(frame.NextCallee)
                            frame.NextCallee += 1
                            Dim known As Node = Nothing
                            Dim published As BodyProof = Nothing
                            If _nodes.TryGetValue(callee, known) Then
                                If known.OnStack Then
                                    frame.LowLink = Math.Min(frame.LowLink, known.Index)
                                End If
                            ElseIf Not TryGetPublished(callee, published) AndAlso Not IsIncompleteOutside(callee) Then
                                frames.Push(Discover(callee))
                            End If

                            Continue While
                        End If

                        frames.Pop()
                        If frames.Count > 0 Then
                            Dim parent = frames.Peek()
                            parent.LowLink = Math.Min(parent.LowLink, frame.LowLink)
                        End If

                        If frame.LowLink = frame.Index Then
                            Dim members As New List(Of Node)()
                            Dim member As Node
                            Do
                                member = _tarjan.Pop()
                                member.OnStack = False
                                members.Add(member)
                            Loop Until member Is frame

                            EvaluateComponent(members)
                        End If
                    End While
                Finally
                    For Each node In _nodes.Values
                        node.Body = Nothing
                        If node.Binding IsNot Nothing Then
                            node.Binding.Free()
                            node.Binding = Nothing
                        End If
                    Next
                End Try

                If Not TryGetPublished(root, result) Then
                    result = New BodyProof()
                End If

                Return result
            End Function

            Private Function Discover(method As MethodSymbol) As Node
                _cancellationToken.ThrowIfCancellationRequested()
                Dim node As New Node(method, _nodes.Count)
                _nodes.Add(method, node)
                _tarjan.Push(node)
                node.OnStack = True
                node.Callees = New List(Of MethodSymbol)()

                Dim sourceMethod = TryCast(method, SourceMethodSymbol)
                If sourceMethod IsNot Nothing AndAlso sourceMethod.BlockSyntax IsNot Nothing Then
                    node.Binding = BindingDiagnosticBag.GetInstance(withDiagnostics:=True, withDependencies:=False)
                    node.Body = method.GetBoundMethodBody(Nothing, node.Binding)
                    If node.Body IsNot Nothing Then
                        Dim walker As New ProofDependencyWalker(_compilation, method)
                        walker.Visit(node.Body)
                        If method.MethodKind = MethodKind.Constructor OrElse method.MethodKind = MethodKind.SharedConstructor Then
                            For Each initializer In BindInitializersForDiscovery(method, node.Binding)
                                walker.Visit(initializer)
                            Next
                        End If

                        node.Callees.AddRange(walker.Callees)
                    End If
                End If

                Return node
            End Function

            Private Sub EvaluateComponent(members As List(Of Node))
                Dim parts As New Stack(Of List(Of Node))()
                parts.Push(Canonical(members))
                While parts.Count > 0
                    Dim part = parts.Pop()
                    If part.Count = 1 Then
                        Dim lone = part(0)
                        Dim proof = Walk(lone, Nothing, Nothing)
                        Complete(part, New Dictionary(Of MethodSymbol, BodyProof) From {{lone.Method, proof}})
                        Continue While
                    End If

                    Dim reached As Dictionary(Of MethodSymbol, HashSet(Of MethodSymbol)) = Nothing
                    Dim values = Converge(part, reached)
                    Dim split = ReachedComponents(part, reached)
                    If split.Count = 1 Then
                        Complete(part, values)
                    Else
                        ' Tarjan lists sinks first; evaluate them first.
                        For index = split.Count - 1 To 0 Step -1
                            parts.Push(Canonical(split(index)))
                        Next
                    End If
                End While
            End Sub

            Private Function Converge(part As List(Of Node), ByRef reached As Dictionary(Of MethodSymbol, HashSet(Of MethodSymbol))) As Dictionary(Of MethodSymbol, BodyProof)
                Dim memberSet As New HashSet(Of MethodSymbol)(part.Select(Function(n) n.Method))
                Dim component As New ProofComponent(memberSet)
                Dim values As New Dictionary(Of MethodSymbol, BodyProof)()
                Dim callers As New Dictionary(Of MethodSymbol, List(Of Node))()
                For Each node In part
                    values(node.Method) = New BodyProof With {.ReachesCycle = True, .NotNullParameters = New HashSet(Of Integer)(), .Component = component}
                    callers(node.Method) = New List(Of Node)()
                Next

                For Each node In part
                    For Each callee In node.Callees
                        If memberSet.Contains(callee) Then
                            callers(callee).Add(node)
                        End If
                    Next
                Next

                reached = New Dictionary(Of MethodSymbol, HashSet(Of MethodSymbol))()
                Dim sawCycle As New Dictionary(Of MethodSymbol, Boolean)()
                Dim queue As New Queue(Of Node)(part)
                Dim queued As New HashSet(Of MethodSymbol)(memberSet)
                While queue.Count > 0
                    Dim node = queue.Dequeue()
                    queued.Remove(node.Method)
                    Dim calls As New HashSet(Of MethodSymbol)()
                    Dim proof = Walk(node, values, calls)
                    reached(node.Method) = calls
                    sawCycle(node.Method) = proof.ReachesCycle
                    Dim joined = BodyProof.Join(values(node.Method), proof, component)
                    If Not joined.SameFacts(values(node.Method)) Then
                        values(node.Method) = joined
                        For Each caller In callers(node.Method)
                            If queued.Add(caller.Method) Then
                                queue.Enqueue(caller)
                            End If
                        Next
                    End If
                End While

                Dim converged As New Dictionary(Of MethodSymbol, BodyProof)()
                For Each node In part
                    Dim value = values(node.Method)
                    converged(node.Method) = New BodyProof With {
                        .NoNormalExit = value.NoNormalExit,
                        .ReturnNotNull = value.ReturnNotNull,
                        .NotNullParameters = value.NotNullParameters,
                        .ReachesCycle = sawCycle(node.Method),
                        .Component = component
                    }
                Next

                Return converged
            End Function

            ''' <summary>The strongly connected components of the calls reached between members of the part, sinks first.</summary>
            Private Shared Function ReachedComponents(part As List(Of Node), reached As Dictionary(Of MethodSymbol, HashSet(Of MethodSymbol))) As List(Of List(Of Node))
                Dim byMethod = part.ToDictionary(Function(n) n.Method)
                Dim index As New Dictionary(Of MethodSymbol, Integer)()
                Dim low As New Dictionary(Of MethodSymbol, Integer)()
                Dim onStack As New HashSet(Of MethodSymbol)()
                Dim stack As New Stack(Of Node)()
                Dim result As New List(Of List(Of Node))()
                For Each start In part
                    If index.ContainsKey(start.Method) Then
                        Continue For
                    End If

                    Dim frames As New Stack(Of KeyValuePair(Of Node, IEnumerator(Of MethodSymbol)))()
                    index(start.Method) = index.Count
                    low(start.Method) = index(start.Method)
                    stack.Push(start)
                    onStack.Add(start.Method)
                    frames.Push(New KeyValuePair(Of Node, IEnumerator(Of MethodSymbol))(start, Successors(start, reached, byMethod).GetEnumerator()))
                    While frames.Count > 0
                        Dim frame = frames.Peek()
                        If frame.Value.MoveNext() Then
                            Dim target = frame.Value.Current
                            If Not index.ContainsKey(target) Then
                                index(target) = index.Count
                                low(target) = index(target)
                                Dim targetNode = byMethod(target)
                                stack.Push(targetNode)
                                onStack.Add(target)
                                frames.Push(New KeyValuePair(Of Node, IEnumerator(Of MethodSymbol))(targetNode, Successors(targetNode, reached, byMethod).GetEnumerator()))
                            ElseIf onStack.Contains(target) Then
                                low(frame.Key.Method) = Math.Min(low(frame.Key.Method), index(target))
                            End If

                            Continue While
                        End If

                        frames.Pop()
                        Dim method = frame.Key.Method
                        If frames.Count > 0 Then
                            Dim parent = frames.Peek().Key.Method
                            low(parent) = Math.Min(low(parent), low(method))
                        End If

                        If low(method) = index(method) Then
                            Dim members As New List(Of Node)()
                            Dim member As Node
                            Do
                                member = stack.Pop()
                                onStack.Remove(member.Method)
                                members.Add(member)
                            Loop Until member Is frame.Key

                            result.Add(members)
                        End If
                    End While
                Next

                Return result
            End Function

            Private Shared Function Successors(node As Node, reached As Dictionary(Of MethodSymbol, HashSet(Of MethodSymbol)), byMethod As Dictionary(Of MethodSymbol, Node)) As IEnumerable(Of MethodSymbol)
                Dim calls As HashSet(Of MethodSymbol) = Nothing
                If Not reached.TryGetValue(node.Method, calls) Then
                    Return Enumerable.Empty(Of MethodSymbol)()
                End If

                ' Discovery order keeps the walk deterministic.
                Return node.Callees.Where(Function(callee) calls.Contains(callee) AndAlso byMethod.ContainsKey(callee)).ToArray()
            End Function

            ''' <summary>
            ''' Walks one member with the existing flow walker and the same pass driver as <see cref="Analyze"/>. Members
            ''' of <paramref name="values"/> read their current approximation.
            ''' </summary>
            Private Function Walk(node As Node, values As Dictionary(Of MethodSymbol, BodyProof), reached As HashSet(Of MethodSymbol)) As BodyProof
                _cancellationToken.ThrowIfCancellationRequested()
                Dim starting As Action(Of MethodSymbol)
                SyncLock _stored
                    starting = _stored.ProofStartingForTesting
                End SyncLock

                If starting IsNot Nothing Then
                    starting(node.Method)
                End If

                If node.Body Is Nothing Then
                    Return New BodyProof()
                End If

                Dim evaluation As New ProofEvaluation(_compilation, s_activeEvaluation, Me) With {
                    .Values = values,
                    .Reached = reached,
                    .CurrentMember = node.Method
                }
                Dim previous = s_activeEvaluation
                Dim diagnostics = DiagnosticBag.GetInstance()
                s_activeEvaluation = evaluation
                Try
                    Dim walker = New NullableFlowAnalysis(node.Method, diagnostics, _project)
                    walker._summaryOnly = True
                    walker._bodyProof = True
                    walker._cancellationToken = _cancellationToken
                    walker.Prepare(node.Body)
                    walker.RunPasses(node.Body)
                    Return If(walker._proofResult, New BodyProof())
                Finally
                    s_activeEvaluation = previous
                    diagnostics.Free()
                End Try
            End Function

            Private Sub Complete(part As List(Of Node), proofs As Dictionary(Of MethodSymbol, BodyProof))
                Dim published As New List(Of KeyValuePair(Of MethodSymbol, BodyProof))()
                For Each node In part
                    Dim proof = proofs(node.Method)
                    published.Add(New KeyValuePair(Of MethodSymbol, BodyProof)(node.Method, proof))
                Next

                SyncLock _stored
                    _stored.PublishProofs(published)
                    For Each node In part
                        _results(node.Method) = _stored.BodyProofs(node.Method)
                    Next
                End SyncLock

                For Each node In part
                    node.Done = True
                    node.Body = Nothing
                    If node.Binding IsNot Nothing Then
                        node.Binding.Free()
                        node.Binding = Nothing
                    End If
                Next
            End Sub

            ''' <summary>Members in source order, independent of the method that started the analysis.</summary>
            Private Shared Function Canonical(members As List(Of Node)) As List(Of Node)
                Return members.OrderBy(Function(n) SortPath(n.Method), StringComparer.Ordinal).
                    ThenBy(Function(n) SortPosition(n.Method)).
                    ThenBy(Function(n) n.Method.ToDisplayString(), StringComparer.Ordinal).
                    ToList()
            End Function

            Private Shared Function SortPath(method As MethodSymbol) As String
                Dim locations = method.Locations
                Return If(locations.IsEmpty OrElse locations(0).SourceTree Is Nothing, String.Empty, locations(0).SourceTree.FilePath)
            End Function

            Private Shared Function SortPosition(method As MethodSymbol) As Integer
                Dim locations = method.Locations
                Return If(locations.IsEmpty, -1, locations(0).SourceSpan.Start)
            End Function
        End Class

        Private NotInheritable Class ContractCalleeWalker
            Inherits BoundTreeWalkerWithStackGuard

            Friend ReadOnly Callees As New List(Of MethodSymbol)()

            Public Overrides Function VisitCall(node As BoundCall) As BoundNode
                ' X1-S1: an erased partial-method call is removed by the compiler and contributes no executable dependency.
                If node.Method IsNot Nothing AndAlso Not node.Method.IsPartialWithoutImplementation() AndAlso HasMemberContract(node.Method) Then
                    Callees.Add(node.Method)
                End If

                Return MyBase.VisitCall(node)
            End Function
        End Class

        Private Shared ReadOnly Facts As New ConditionalWeakTable(Of VisualBasicCompilation, ConstructorFacts)()

        Private Sub New(method As MethodSymbol, diagnostics As DiagnosticBag, project As NullableContextOptions)
            _method = method
            _returnMethod = method
            _diagnostics = diagnostics
            _project = project
            _state = New Dictionary(Of Symbol, FlowNullability)()
            _members = New Dictionary(Of MemberSlot, FlowNullability)()
            _escaped = New HashSet(Of Symbol)()
            _published = New HashSet(Of Symbol)()
            _aliases = New Dictionary(Of Symbol, Symbol)()
            _memberWrites = New Dictionary(Of MemberSlot, Integer)()
            _jumps = New Dictionary(Of LabelSymbol, FlowSnapshot)()
            _captured = New HashSet(Of Symbol)()
            _visitedLabels = New HashSet(Of LabelSymbol)()
            _reported = New HashSet(Of String)()
            _writes = New Dictionary(Of Symbol, Integer)()
            _original = New Dictionary(Of Symbol, FlowNullability)()
            _carriers = New Dictionary(Of Symbol, Symbol)()
            _stores = New Dictionary(Of MemberSlot, Symbol)()
            _exceptionStates = New List(Of FlowSnapshot)()
        End Sub

        ''' <summary>
        ''' Whether the nullable walker runs for <paramref name="method"/>: the project enables warnings, or the tree of
        ''' the body has a nullable directive. X-2: a synthesized instance or shared constructor has no syntax of its own;
        ''' its body syntax is one arbitrary partial declaration of the containing type, while the member obligations it
        ''' checks are declared in every partial declaration. It is therefore also eligible when any partial declaration
        ''' of its containing type has a nullable directive. This only decides whether the walker runs; each diagnostic
        ''' still applies only where the nullable context at its own location enables it.
        ''' </summary>
        Private Shared Function IsAnalysisEligible(method As MethodSymbol, bodyTree As SyntaxTree, project As NullableContextOptions) As Boolean
            If (project And NullableContextOptions.Warnings) <> 0 OrElse NullableContextFacts.ForTree(bodyTree, project).HasDirective Then
                Return True
            End If

            If Not method.IsImplicitlyDeclared OrElse
                (method.MethodKind <> MethodKind.Constructor AndAlso method.MethodKind <> MethodKind.SharedConstructor) OrElse
                method.ContainingType Is Nothing Then
                Return False
            End If

            For Each reference In method.ContainingType.DeclaringSyntaxReferences
                Dim tree = reference.SyntaxTree
                If tree IsNot Nothing AndAlso tree IsNot bodyTree AndAlso NullableContextFacts.ForTree(tree, project).HasDirective Then
                    Return True
                End If
            Next

            Return False
        End Function

        Public Shared Sub Analyze(method As MethodSymbol, body As BoundBlock, diagnostics As DiagnosticBag)
            Dim compilation = method.DeclaringCompilation
            If compilation Is Nothing OrElse compilation.LanguageVersion < LanguageVersion.VbNext Then
                Return
            End If

            If body Is Nothing OrElse body.Syntax Is Nothing OrElse body.Syntax.SyntaxTree Is Nothing Then
                Return
            End If

            Dim project = DirectCast(compilation.Options, VisualBasicCompilationOptions).NullableContext
            If Not IsAnalysisEligible(method, body.Syntax.SyntaxTree, project) Then
                Return
            End If

            Dim walker = New NullableFlowAnalysis(method, diagnostics, project)
            walker.Prepare(body)
            If walker.SkipBecauseInitializersAreCached() Then
                Return
            End If

            Dim proofKey = method.OriginalDefinition
            Dim stored = Facts.GetOrCreateValue(compilation)
            Dim entered As Boolean
            SyncLock stored
                entered = stored.TryEnterBody(proofKey)
            End SyncLock

            Try
                walker.RunPasses(body)
            Finally
                If entered OrElse walker._summaryEntered Then
                    SyncLock stored
                        If entered Then
                            stored.LeaveBody(proofKey)
                        End If

                        ' A constructor whose analysis ended before publishing its summary is no longer in progress.
                        If walker._summaryEntered Then
                            stored.LeaveSummary(walker._method)
                            walker._summaryEntered = False
                        End If
                    End SyncLock
                End If
            End Try
        End Sub

        ''' <summary>
        ''' Visits <paramref name="body"/> until its backward jumps converge, widens them if they do not within
        ''' <see cref="MaxGotoPasses"/>, and finishes the last pass.
        ''' </summary>
        Private Sub RunPasses(body As BoundBlock)
            BeginPass()
            Visit(body)
            Dim pass = 1
            While _needsRewalk AndAlso pass < MaxGotoPasses
                _needsRewalk = False
                BeginPass()
                Visit(body)
                pass += 1
            End While

            If _needsRewalk Then
                ' The backward edges did not converge. Drop non-null facts carried by those
                ' jumps and visit once more so the widened state is actually diagnosed.
                WidenJumps()
                _needsRewalk = False
                BeginPass()
                Visit(body)
            End If

            FinishPass()
        End Sub

        ''' <summary>
        ''' Tests only: the number of proof schedulings of <paramref name="compilation"/> that started while an evaluation
        ''' of the same compilation was in progress on the same thread.
        ''' </summary>
        Friend Shared Function NestedProofSchedulingsForTesting(compilation As VisualBasicCompilation) As Integer
            Dim stored = Facts.GetOrCreateValue(compilation)
            SyncLock stored
                Return stored.NestedSchedulingsForTesting
            End SyncLock
        End Function

        ''' <summary>
        ''' Tests only: <paramref name="callback"/> is called with each method of <paramref name="compilation"/> just before
        ''' its body proof is computed. Nothing removes the callback.
        ''' </summary>
        Friend Shared Sub SetProofStartingForTesting(compilation As VisualBasicCompilation, callback As Action(Of MethodSymbol))
            Dim stored = Facts.GetOrCreateValue(compilation)
            SyncLock stored
                stored.ProofStartingForTesting = callback
            End SyncLock
        End Sub

        ''' <summary>
        ''' The number of threads that have a method body in progress in the nullable analysis of
        ''' <paramref name="compilation"/>. Zero whenever no analysis is running.
        ''' </summary>
        Friend Shared Function ThreadsWithBodiesInProgressForTesting(compilation As VisualBasicCompilation) As Integer
            Dim stored As ConstructorFacts = Nothing
            If compilation Is Nothing OrElse Not Facts.TryGetValue(compilation, stored) Then
                Return 0
            End If

            SyncLock stored
                Return stored.ThreadsWithBodiesInProgress + stored.ThreadsWithSummariesInProgress
            End SyncLock
        End Function

        ''' <summary>
        ''' Runs the same walker as <see cref="Analyze"/> and retains the final expression result.
        ''' Diagnostics and constructor facts are not published. The last pass replaces earlier passes.
        ''' </summary>
        Friend Shared Function CaptureExpressions(method As MethodSymbol, body As BoundBlock, cancellationToken As CancellationToken) As Dictionary(Of BoundExpression, NullabilityInfo)
            cancellationToken.ThrowIfCancellationRequested()
            If method Is Nothing OrElse body Is Nothing OrElse method.DeclaringCompilation Is Nothing OrElse method.DeclaringCompilation.LanguageVersion < LanguageVersion.VbNext Then
                Return Nothing
            End If

            If body.Syntax Is Nothing OrElse body.Syntax.SyntaxTree Is Nothing Then
                Return Nothing
            End If

            Dim compilation = method.DeclaringCompilation
            Dim project = DirectCast(compilation.Options, VisualBasicCompilationOptions).NullableContext
            If Not IsAnalysisEligible(method, body.Syntax.SyntaxTree, project) Then
                Return Nothing
            End If

            Dim diagnostics = DiagnosticBag.GetInstance()
            Try
                Dim results = New Dictionary(Of BoundExpression, NullabilityInfo)(BoundExpressionReferenceComparer.Instance)
                Dim walker = New NullableFlowAnalysis(method, diagnostics, project)
                walker._captureOnly = True
                walker._expressions = results
                walker._cancellationToken = cancellationToken
                walker.Prepare(body)
                walker.BeginPass()
                walker.Visit(body)
                Dim pass = 1
                While walker._needsRewalk AndAlso pass < MaxGotoPasses
                    walker._needsRewalk = False
                    walker.BeginPass()
                    walker.Visit(body)
                    pass += 1
                End While

                If walker._needsRewalk Then
                    walker.WidenJumps()
                    walker._needsRewalk = False
                    walker.BeginPass()
                    walker.Visit(body)
                End If

                walker.FinishPass()
                cancellationToken.ThrowIfCancellationRequested()
                Return results
            Finally
                diagnostics.Free()
            End Try
        End Function

        Private NotInheritable Class BoundExpressionReferenceComparer
            Implements IEqualityComparer(Of BoundExpression)

            Friend Shared ReadOnly Instance As New BoundExpressionReferenceComparer()

            Private Sub New()
            End Sub

            Public Overloads Function Equals(x As BoundExpression, y As BoundExpression) As Boolean Implements IEqualityComparer(Of BoundExpression).Equals
                Return x Is y
            End Function

            Public Overloads Function GetHashCode(obj As BoundExpression) As Integer Implements IEqualityComparer(Of BoundExpression).GetHashCode
                Return RuntimeHelpers.GetHashCode(obj)
            End Function
        End Class

        Private Sub BeginPass()
            _reachable = True
            _state = New Dictionary(Of Symbol, FlowNullability)()
            _members = New Dictionary(Of MemberSlot, FlowNullability)()
            _escaped = New HashSet(Of Symbol)()
            _published = New HashSet(Of Symbol)()
            _aliases.Clear()
            _memberWrites.Clear()
            _captured.Clear()
            _visitedLabels.Clear()
            _writes.Clear()
            _original = New Dictionary(Of Symbol, FlowNullability)()
            _carriers = New Dictionary(Of Symbol, Symbol)()
            _stores = New Dictionary(Of MemberSlot, Symbol)()
            _sawCycle = False
            _activeHandler = Nothing
            _resumeNext = False
            _hasReturnPreserved = False
            _exceptionStates.Clear()
            _isolation = 0
            _normalExits.Clear()
            _applyInitializersAfterBase = False
            _initializersApplied = False
            _userMayHaveMutated = False
            If _expressions IsNot Nothing Then
                _expressions.Clear()
            End If
            If IsConstructor(_method) AndAlso Not _initializerPass Then
                SeedConstructorMembers()
                If _method.IsShared Then
                    ' A shared constructor has no base call. Compiler-generated calls may drop
                    ' shared facts; a later user call is a possible mutation and is not restored.
                    ApplyInitializers(publish:=Not _summaryOnly AndAlso Not _captureOnly)
                    _initializerClock = _writeClock
                    _initializersApplied = True
                Else
                    Dim chained = FirstConstructorCallTarget()
                    If chained IsNot Nothing AndAlso IsSameTypeConstructor(chained) Then
                        ' Me.New runs the target constructor, including its initializers.
                    ElseIf chained IsNot Nothing Then
                        ' Initializers run after the base constructor returns.
                        _applyInitializersAfterBase = True
                    Else
                        ApplyInitializers(publish:=Not _summaryOnly AndAlso Not _captureOnly)
                        _initializerClock = _writeClock
                        _initializersApplied = True
                    End If
                End If
            End If

            For Each parameter In _method.Parameters
                If parameter.IsMe Then
                    Continue For
                End If

                If IsTrackedReference(parameter) Then
                    Dim initial = InitialNullability(parameter)
                    _state(parameter) = initial
                    ' Unknown means the original argument was proven null. A maybe-null
                    ' parameter still imposes a NotNullIfNotNull obligation until a test proves otherwise.
                    _original(parameter) = If(initial = FlowNullability.NotNull, FlowNullability.NotNull, FlowNullability.MaybeNull)
                End If

                If IsReferenceSymbol(parameter) Then
                    ' A parameter is reachable by the caller, so it may be the same object as another compatible parameter.
                    _escaped.Add(parameter)
                End If
            Next
        End Sub

        Public Overrides Function VisitIfStatement(node As BoundIfStatement) As BoundNode
            If Not _reachable Then
                Visit(node.Consequence)
                Visit(node.AlternativeOpt)
                Return Nothing
            End If

            Dim split = SplitCondition(node.Condition)
            SetSnapshot(split.WhenTrue)
            Visit(node.Consequence)
            Dim afterThen = Capture()
            SetSnapshot(split.WhenFalse)
            If node.AlternativeOpt IsNot Nothing Then
                Visit(node.AlternativeOpt)
            End If

            Dim afterElse = Capture()
            SetSnapshot(MergeSnapshots(afterThen, afterElse))
            Return Nothing
        End Function

        Public Overrides Function VisitSelectStatement(node As BoundSelectStatement) As BoundNode
            If Not _reachable Then
                For Each block In node.CaseBlocks
                    Visit(block.Body)
                Next
                Return Nothing
            End If

            Visit(node.ExpressionStatement)
            Dim afterSelector = Capture()
            Dim join = Unreachable()
            Dim sawElse = False
            For Each block In node.CaseBlocks
                If block.CaseStatement.Syntax IsNot Nothing AndAlso block.CaseStatement.Syntax.Kind = SyntaxKind.CaseElseStatement Then
                    sawElse = True
                End If

                SetSnapshot(CloneSnapshot(afterSelector))
                If block.CaseStatement.ConditionOpt IsNot Nothing Then
                    Evaluate(block.CaseStatement.ConditionOpt)
                End If

                Visit(block.Body)
                join = MergeSnapshots(join, Capture())
            Next

            If Not sawElse Then
                join = MergeSnapshots(join, afterSelector)
            End If

            join = MergeSnapshots(join, JumpSnapshot(node.ExitLabel))
            SetSnapshot(join)
            Return Nothing
        End Function

        Public Overrides Function VisitWhileStatement(node As BoundWhileStatement) As BoundNode
            If Not _reachable Then
                Visit(node.Body)
                Return Nothing
            End If

            VisitPretestedLoop(node.Condition, node.Body, node.ContinueLabel, node.ExitLabel, untilCondition:=False)
            Return Nothing
        End Function

        Public Overrides Function VisitDoLoopStatement(node As BoundDoLoopStatement) As BoundNode
            If Not _reachable Then
                Visit(node.Body)
                Return Nothing
            End If

            If node.TopConditionOpt Is Nothing AndAlso node.BottomConditionOpt Is Nothing Then
                VisitOpenLoop(node.Body, node.ContinueLabel, node.ExitLabel)
            ElseIf node.ConditionIsTop Then
                VisitPretestedLoop(node.ConditionOpt, node.Body, node.ContinueLabel, node.ExitLabel, node.ConditionIsUntil)
            Else
                VisitPosttestedLoop(node.ConditionOpt, node.Body, node.ContinueLabel, node.ExitLabel, node.ConditionIsUntil)
            End If

            Return Nothing
        End Function

        Public Overrides Function VisitForToStatement(node As BoundForToStatement) As BoundNode
            If Not _reachable Then
                Visit(node.Body)
                Return Nothing
            End If

            Dim initial = Evaluate(node.InitialValue)
            Evaluate(node.LimitValue)
            Evaluate(node.StepValue)
            Dim control = TrackedSymbol(node.ControlVariable)
            If control IsNot Nothing Then
                Assign(control, initial, node.InitialValue)
            ElseIf node.DeclaredOrInferredLocalOpt IsNot Nothing AndAlso IsTrackedReference(node.DeclaredOrInferredLocalOpt) Then
                Assign(node.DeclaredOrInferredLocalOpt, initial, node.InitialValue)
            End If

            VisitRepeatableBody(node.Body, node.ContinueLabel, node.ExitLabel, Nothing, FlowNullability.NotNull)
            Return Nothing
        End Function

        Public Overrides Function VisitForEachStatement(node As BoundForEachStatement) As BoundNode
            If Not _reachable Then
                Visit(node.Body)
                Return Nothing
            End If

            Dim collectionState = Evaluate(node.Collection)
            If collectionState = FlowNullability.MaybeNull Then
                WarnReceiverSyntax(node.Collection)
            End If

            Dim control As Symbol = node.DeclaredOrInferredLocalOpt
            If control Is Nothing Then
                control = TrackedSymbol(node.ControlVariable)
            End If

            Dim elementState = FlowNullability.NotNull
            If control IsNot Nothing AndAlso IsTrackedReference(control) Then
                elementState = ElementFlow(node, control)
            Else
                control = Nothing
            End If

            VisitRepeatableBody(node.Body, node.ContinueLabel, node.ExitLabel, control, elementState)
            Return Nothing
        End Function

        Public Overrides Function VisitBlock(node As BoundBlock) As BoundNode
            For Each statement In node.Statements
                If _reachable Then
                    ObserveException()
                End If

                Visit(statement)
            Next

            Return Nothing
        End Function

        Public Overrides Function VisitTryStatement(node As BoundTryStatement) As BoundNode
            If Not _reachable Then
                Visit(node.TryBlock)
                For Each catchBlock In node.CatchBlocks
                    Visit(catchBlock.Body)
                Next
                Visit(node.FinallyBlockOpt)
                Return Nothing
            End If

            Dim entry = Capture()
            Dim exitsAtTry = _normalExits.Count
            _exceptionStates.Add(Unreachable())
            ObserveException()
            Visit(node.TryBlock)
            If _reachable Then
                ObserveException()
            End If

            Dim exceptional = _exceptionStates(_exceptionStates.Count - 1)
            _exceptionStates.RemoveAt(_exceptionStates.Count - 1)
            Dim tryEnd = Capture()
            Dim tryExits = If(node.ExitLabelOpt Is Nothing, Unreachable(), JumpSnapshot(node.ExitLabelOpt))
            Dim catchJoin = Unreachable()
            Dim handlerState = If(exceptional.Reachable, exceptional, entry)
            For Each catchBlock In node.CatchBlocks
                ' Every reachable state in the try can reach the handler, including a null
                ' assignment that a later statement overwrites on the normal path.
                SetSnapshot(CloneSnapshot(handlerState))
                If catchBlock.LocalOpt IsNot Nothing AndAlso IsTrackedReference(catchBlock.LocalOpt) Then
                    _state(catchBlock.LocalOpt) = FlowNullability.NotNull
                End If

                If catchBlock.ExceptionFilterOpt IsNot Nothing Then
                    Evaluate(catchBlock.ExceptionFilterOpt)
                End If

                Visit(catchBlock.Body)
                catchJoin = MergeSnapshots(catchJoin, Capture())
            Next

            Dim leaving = MergeSnapshots(tryEnd, tryExits)
            If node.CatchBlocks.Length > 0 Then
                leaving = MergeSnapshots(leaving, catchJoin)
            End If

            If node.FinallyBlockOpt IsNot Nothing Then
                Dim clock = _writeClock
                Dim exitsBeforeFinally = _normalExits.Count
                SetSnapshot(MergeSnapshots(handlerState, leaving))
                Visit(node.FinallyBlockOpt)
                Dim finallyCompleted = _reachable
                If leaving.Reachable AndAlso finallyCompleted Then
                    ApplyFinallyWrites(leaving, clock)
                Else
                    _reachable = False
                End If

                If Not finallyCompleted Then
                    ' A Finally that does not complete cancels exits recorded in this Try.
                    While _normalExits.Count > exitsAtTry
                        _normalExits.RemoveAt(_normalExits.Count - 1)
                    End While

                    ApplyFinallyToExits(_normalExits.Count, clock)
                Else
                    ApplyFinallyToExits(exitsBeforeFinally, clock)
                End If
            Else
                SetSnapshot(leaving)
            End If

            Return Nothing
        End Function

        Public Overrides Function VisitReturnStatement(node As BoundReturnStatement) As BoundNode
            If Not _reachable Then
                Return Nothing
            End If

            Dim sense = ExitSense.Any
            If node.ExpressionOpt IsNot Nothing Then
                Dim result = Evaluate(node.ExpressionOpt)
                If result = FlowNullability.MaybeNull AndAlso ReturnDisallowsNull() Then
                    Warn(ERRID.WRN_PossibleNullReturn, node.ExpressionOpt.Syntax)
                End If

                sense = ReturnSense(node.ExpressionOpt)
                _hasReturnPreserved = True
                _returnPreserved = PreservedBy(node.ExpressionOpt)
                NoteNormalExit(node.Syntax, sense, hasReturn:=True, returnState:=result)
                _hasReturnPreserved = False
            Else
                NoteNormalExit(node.Syntax, sense)
            End If
            _reachable = False
            Return Nothing
        End Function

        Public Overrides Function VisitThrowStatement(node As BoundThrowStatement) As BoundNode
            If Not _reachable Then
                Return Nothing
            End If

            Evaluate(node.ExpressionOpt)
            ' On Error can resume at or after the failing statement, so the following
            ' statements stay reachable while a handler or Resume Next is active.
            If _activeHandler Is Nothing AndAlso Not _resumeNext Then
                _reachable = False
            End If

            Return Nothing
        End Function

        Public Overrides Function VisitExitStatement(node As BoundExitStatement) As BoundNode
            If _reachable Then
                If IsMethodExit(node) Then
                    Dim hasReturn = _method IsNot Nothing AndAlso _method.MethodKind = MethodKind.Ordinary AndAlso _method.ReturnType IsNot Nothing AndAlso _method.ReturnType.SpecialType <> SpecialType.System_Void
                    NoteNormalExit(node.Syntax, ExitSense.Any, hasReturn, If(hasReturn, FunctionReturnState(Capture()), FlowNullability.NotNull))
                End If

                AddJump(node.Label, Capture())
                _reachable = False
            End If

            Return Nothing
        End Function

        Public Overrides Function VisitContinueStatement(node As BoundContinueStatement) As BoundNode
            If _reachable Then
                AddJump(node.Label, Capture())
                _reachable = False
            End If

            Return Nothing
        End Function

        Public Overrides Function VisitOnErrorStatement(node As BoundOnErrorStatement) As BoundNode
            If Not _reachable Then
                Return Nothing
            End If

            Select Case node.OnErrorKind
                Case OnErrorStatementKind.GoToLabel
                    _activeHandler = node.LabelOpt
                    _resumeNext = False
                    If node.LabelOpt IsNot Nothing Then
                        AddJump(node.LabelOpt, Capture())
                    End If
                Case OnErrorStatementKind.ResumeNext
                    _activeHandler = Nothing
                    _resumeNext = True
                Case Else
                    _activeHandler = Nothing
                    _resumeNext = False
            End Select

            Return Nothing
        End Function

        Public Overrides Function VisitResumeStatement(node As BoundResumeStatement) As BoundNode
            ' Resume transfers elsewhere. Do not keep walking later source statements as if
            ' they were the normal continuation of the handler.
            _reachable = False
            Return Nothing
        End Function

        Public Overrides Function VisitGotoStatement(node As BoundGotoStatement) As BoundNode
            If _reachable Then
                AddJump(node.Label, Capture())
                _reachable = False
            End If

            Return Nothing
        End Function

        Public Overrides Function VisitLabelStatement(node As BoundLabelStatement) As BoundNode
            _visitedLabels.Add(node.Label)
            Dim incoming As FlowSnapshot = Nothing
            If _jumps.TryGetValue(node.Label, incoming) AndAlso incoming.Reachable Then
                If _reachable Then
                    SetSnapshot(MergeSnapshots(Capture(), incoming))
                Else
                    SetSnapshot(CloneSnapshot(incoming))
                End If
            End If

            Return Nothing
        End Function

        Public Overrides Function VisitLocalDeclaration(node As BoundLocalDeclaration) As BoundNode
            If Not _reachable Then
                Return Nothing
            End If

            If node.LocalSymbol.IsStatic AndAlso IsTrackedReference(node.LocalSymbol) Then
                _captured.Add(node.LocalSymbol)
            End If

                If node.DeclarationInitializerOpt IsNot Nothing Then
                Dim value = Evaluate(node.DeclarationInitializerOpt)
                NoteReceiverIdentity(node.LocalSymbol, node.DeclarationInitializerOpt)
                Assign(node.LocalSymbol, value, node.DeclarationInitializerOpt)
            ElseIf node.IdentifierInitializerOpt IsNot Nothing Then
                Evaluate(node.IdentifierInitializerOpt)
                If IsTrackedReference(node.LocalSymbol) Then
                    _state(node.LocalSymbol) = FlowNullability.NotNull
                End If
            ElseIf node.InitializedByAsNew Then
                If IsTrackedReference(node.LocalSymbol) Then
                    _state(node.LocalSymbol) = FlowNullability.NotNull
                End If
            ElseIf IsTrackedReference(node.LocalSymbol) Then
                Dim initial = InitialNullability(node.LocalSymbol)
                If AnnotationOf(node.LocalSymbol) = NullableAnnotation.Annotated Then
                    initial = FlowNullability.MaybeNull
                End If

                _state(node.LocalSymbol) = initial
            End If

            If node.LocalSymbol.IsStatic AndAlso IsTrackedReference(node.LocalSymbol) Then
                _state(node.LocalSymbol) = FlowNullability.MaybeNull
            End If

            Return Nothing
        End Function

        Public Overrides Function VisitAssignmentOperator(node As BoundAssignmentOperator) As BoundNode
            If Not _reachable Then
                Return Nothing
            End If

            Dim target = TrackedSymbol(node.Left)
            Dim compound = node.LeftOnTheRightOpt IsNot Nothing
            If compound OrElse target Is Nothing Then
                Evaluate(node.Left)
            End If

            Dim value = Evaluate(node.Right)
            If compound AndAlso node.Type IsNot Nothing AndAlso node.Type.SpecialType = SpecialType.System_String Then
                value = FlowNullability.NotNull
            End If

            If target IsNot Nothing Then
                NoteReceiverIdentity(target, node.Right)
                Assign(target, value, node.Right)
            ElseIf Not AssignStorage(node.Left, value, node.Right) Then
                AfterInvocation()
            End If

            Return Nothing
        End Function

        Public Overrides Function VisitBinaryOperator(node As BoundBinaryOperator) As BoundNode
            Evaluate(node)
            Return Nothing
        End Function

        Public Overrides Function VisitUnaryOperator(node As BoundUnaryOperator) As BoundNode
            Evaluate(node)
            Return Nothing
        End Function

        Public Overrides Function VisitCall(node As BoundCall) As BoundNode
            Evaluate(node)
            Return Nothing
        End Function

        Public Overrides Function VisitAwaitOperator(node As BoundAwaitOperator) As BoundNode
            Evaluate(node)
            Return Nothing
        End Function

        Public Overrides Function VisitPropertyAccess(node As BoundPropertyAccess) As BoundNode
            Evaluate(node)
            Return Nothing
        End Function

        Public Overrides Function VisitFieldInitializer(node As BoundFieldInitializer) As BoundNode
            If Not _reachable Then
                Return Nothing
            End If

            Dim value = Evaluate(node.InitialValue)
            For Each field In node.InitializedFields
                If field Is Nothing OrElse IsBackingField(field) Then
                    Continue For
                End If

                AssignMember(SlotFor(field), value, node.InitialValue, report:=True)
            Next

            Return Nothing
        End Function

        Public Overrides Function VisitPropertyInitializer(node As BoundPropertyInitializer) As BoundNode
            If Not _reachable Then
                Return Nothing
            End If

            Dim value = Evaluate(node.InitialValue)
            For Each [property] In node.InitializedProperties
                If [property] Is Nothing OrElse Not IsAutoLike([property]) Then
                    Continue For
                End If

                AssignMember(SlotFor([property]), value, node.InitialValue, report:=True)
            Next

            Return Nothing
        End Function

        Public Overrides Function VisitLambda(node As BoundLambda) As BoundNode
            ' The existing return check reads the method that owns the return. A lambda return
            ' is owned by the lambda, so the check uses the lambda's declaration annotation.
            Dim savedReturn = _returnMethod
            _returnMethod = node.LambdaSymbol
            VisitIsolated(node.Body, node.LambdaSymbol.Parameters)
            _returnMethod = savedReturn
            InvalidateCapturedReceivers()
            Return Nothing
        End Function

        Public Overrides Function VisitQueryLambda(node As BoundQueryLambda) As BoundNode
            If Not _reachable Then
                Return Nothing
            End If

            Dim saved = Capture()
            NoteCaptured(node.Expression)
            AssumeCapturedMayBeNull()
            Evaluate(node.Expression)
            SetSnapshot(saved)
            InvalidateCapturedReceivers()
            Return Nothing
        End Function

        Private Sub VisitPretestedLoop(condition As BoundExpression, body As BoundStatement, continueLabel As LabelSymbol, exitLabel As LabelSymbol, untilCondition As Boolean)
            Dim entry = Capture()
            Dim head = CloneSnapshot(entry)
            Dim exitState = Unreachable()
            Dim stable = False
            For iteration = 1 To MaxLoopIterations
                Dim newHead = StepPretested(entry, head, condition, body, continueLabel, untilCondition, exitState)
                If Same(newHead, head) Then
                    stable = True
                    Exit For
                End If

                head = newHead
            Next

            If Not stable Then
                StepPretested(entry, Widen(head), condition, body, continueLabel, untilCondition, exitState)
            End If

            SetSnapshot(MergeSnapshots(exitState, JumpSnapshot(exitLabel)))
        End Sub

        Private Function StepPretested(entry As FlowSnapshot, head As FlowSnapshot, condition As BoundExpression, body As BoundStatement, continueLabel As LabelSymbol, untilCondition As Boolean, ByRef exitState As FlowSnapshot) As FlowSnapshot
            SetSnapshot(CloneSnapshot(head))
            Dim split = SplitCondition(condition)
            Dim enter = If(untilCondition, split.WhenFalse, split.WhenTrue)
            Dim leave = If(untilCondition, split.WhenTrue, split.WhenFalse)
            exitState = MergeSnapshots(exitState, leave)
            SetSnapshot(enter)
            Visit(body)
            Dim back = MergeSnapshots(Capture(), JumpSnapshot(continueLabel))
            Return MergeSnapshots(entry, back)
        End Function

        Private Sub VisitPosttestedLoop(condition As BoundExpression, body As BoundStatement, continueLabel As LabelSymbol, exitLabel As LabelSymbol, untilCondition As Boolean)
            Dim entry = Capture()
            Dim head = CloneSnapshot(entry)
            Dim exitState = Unreachable()
            Dim stable = False
            For iteration = 1 To MaxLoopIterations
                Dim newHead = StepPosttested(entry, head, condition, body, continueLabel, untilCondition, exitState)
                If Same(newHead, head) Then
                    stable = True
                    Exit For
                End If

                head = newHead
            Next

            If Not stable Then
                StepPosttested(entry, Widen(head), condition, body, continueLabel, untilCondition, exitState)
            End If

            SetSnapshot(MergeSnapshots(exitState, JumpSnapshot(exitLabel)))
        End Sub

        Private Function StepPosttested(entry As FlowSnapshot, head As FlowSnapshot, condition As BoundExpression, body As BoundStatement, continueLabel As LabelSymbol, untilCondition As Boolean, ByRef exitState As FlowSnapshot) As FlowSnapshot
            SetSnapshot(CloneSnapshot(head))
            Visit(body)
            Dim afterBody = MergeSnapshots(Capture(), JumpSnapshot(continueLabel))
            SetSnapshot(afterBody)
            Dim split = SplitCondition(condition)
            Dim back = If(untilCondition, split.WhenFalse, split.WhenTrue)
            Dim leave = If(untilCondition, split.WhenTrue, split.WhenFalse)
            exitState = MergeSnapshots(exitState, leave)
            Return MergeSnapshots(entry, back)
        End Function

        Private Sub VisitOpenLoop(body As BoundStatement, continueLabel As LabelSymbol, exitLabel As LabelSymbol)
            Dim entry = Capture()
            Dim head = CloneSnapshot(entry)
            Dim stable = False
            For iteration = 1 To MaxLoopIterations
                Dim newHead = StepOpen(entry, head, body, continueLabel)
                If Same(newHead, head) Then
                    stable = True
                    Exit For
                End If

                head = newHead
            Next

            If Not stable Then
                StepOpen(entry, Widen(head), body, continueLabel)
            End If

            SetSnapshot(JumpSnapshot(exitLabel))
        End Sub

        Private Function StepOpen(entry As FlowSnapshot, head As FlowSnapshot, body As BoundStatement, continueLabel As LabelSymbol) As FlowSnapshot
            SetSnapshot(CloneSnapshot(head))
            Visit(body)
            Dim back = MergeSnapshots(Capture(), JumpSnapshot(continueLabel))
            Return MergeSnapshots(entry, back)
        End Function

        ''' <summary>
        ''' A For or For Each may execute zero times. The body state is merged with the entry state,
        ''' and a reference iteration variable is maybe-null after the loop because an empty collection
        ''' leaves it unset.
        ''' </summary>
        Private Sub VisitRepeatableBody(body As BoundStatement, continueLabel As LabelSymbol, exitLabel As LabelSymbol, control As Symbol, elementState As FlowNullability)
            Dim entry = Capture()
            Dim head = CloneSnapshot(entry)
            Dim exitState = Unreachable()
            Dim stable = False
            For iteration = 1 To MaxLoopIterations
                Dim newHead = StepRepeatable(entry, head, body, continueLabel, control, elementState, exitState)
                If Same(newHead, head) Then
                    stable = True
                    Exit For
                End If

                head = newHead
            Next

            If Not stable Then
                StepRepeatable(entry, Widen(head), body, continueLabel, control, elementState, exitState)
            End If

            exitState = MergeSnapshots(exitState, entry)
            exitState = MergeSnapshots(exitState, JumpSnapshot(exitLabel))
            If control IsNot Nothing AndAlso exitState.Reachable Then
                exitState = CloneSnapshot(exitState)
                exitState.Slots(control) = FlowNullability.MaybeNull
            End If

            SetSnapshot(exitState)
        End Sub

        Private Function StepRepeatable(entry As FlowSnapshot, head As FlowSnapshot, body As BoundStatement, continueLabel As LabelSymbol, control As Symbol, elementState As FlowNullability, ByRef exitState As FlowSnapshot) As FlowSnapshot
            SetSnapshot(CloneSnapshot(head))
            If control IsNot Nothing Then
                _state(control) = elementState
            End If

            Visit(body)
            Dim afterBody = MergeSnapshots(Capture(), JumpSnapshot(continueLabel))
            exitState = MergeSnapshots(exitState, afterBody)
            Return MergeSnapshots(entry, afterBody)
        End Function

        Private Sub VisitIsolated(body As BoundNode, parameters As ImmutableArray(Of ParameterSymbol))
            If Not _reachable OrElse body Is Nothing Then
                Return
            End If

            Dim saved = Capture()
            NoteCaptured(body)
            _isolation += 1
            For Each parameter In parameters
                If IsTrackedReference(parameter) Then
                    _state(parameter) = InitialNullability(parameter)
                End If
            Next

            AssumeCapturedMayBeNull()
            Visit(body)
            _isolation -= 1
            SetSnapshot(saved)
        End Sub

        Private Function SplitCondition(expr As BoundExpression) As ConditionSplit
            Dim split As New ConditionSplit()
            If expr Is Nothing OrElse Not _reachable Then
                split.WhenTrue = Unreachable()
                split.WhenFalse = Unreachable()
                Return split
            End If

            expr = Unwrap(expr)
            If expr.Kind = BoundKind.NullableIsTrueOperator Then
                Dim operand = DirectCast(expr, BoundNullableIsTrueOperator).Operand
                If operand IsNot Nothing AndAlso operand.Type IsNot Nothing AndAlso operand.Type.SpecialType = SpecialType.System_Boolean Then
                    Return SplitCondition(operand)
                End If

                Evaluate(operand)
                Dim snapped = Capture()
                split.WhenTrue = snapped
                split.WhenFalse = CloneSnapshot(snapped)
                Return split
            End If

            If expr.ConstantValueOpt IsNot Nothing AndAlso expr.ConstantValueOpt.IsBoolean Then
                Dim here = Capture()
                Dim dead = Unreachable()
                If expr.ConstantValueOpt.BooleanValue Then
                    split.WhenTrue = here
                    split.WhenFalse = dead
                Else
                    split.WhenTrue = dead
                    split.WhenFalse = here
                End If

                Return split
            End If

            Dim unary = TryCast(expr, BoundUnaryOperator)
            If unary IsNot Nothing AndAlso IsBuiltInNot(unary) Then
                Dim inner = SplitCondition(unary.Operand)
                split.WhenTrue = inner.WhenFalse
                split.WhenFalse = inner.WhenTrue
                Return split
            End If

            Dim shortCircuit = TryCast(expr, BoundUserDefinedShortCircuitingOperator)
            If shortCircuit IsNot Nothing Then
                Evaluate(shortCircuit.LeftOperand)
                Evaluate(shortCircuit.LeftTest)
                Evaluate(shortCircuit.BitwiseOperator)
                Dim here = Capture()
                split.WhenTrue = here
                split.WhenFalse = CloneSnapshot(here)
                Return split
            End If

            Dim binary = TryCast(expr, BoundBinaryOperator)
            If binary IsNot Nothing Then
                Dim kind = binary.OperatorKind
                Dim op = kind And BinaryOperatorKind.OpMask
                Dim ordinary = (kind And (BinaryOperatorKind.Lifted Or BinaryOperatorKind.UserDefined)) = 0
                If ordinary AndAlso (op = BinaryOperatorKind.AndAlso OrElse op = BinaryOperatorKind.OrElse) Then
                    Dim left = SplitCondition(binary.Left)
                    If op = BinaryOperatorKind.AndAlso Then
                        SetSnapshot(left.WhenTrue)
                        Dim right = SplitCondition(binary.Right)
                        split.WhenTrue = right.WhenTrue
                        split.WhenFalse = MergeSnapshots(left.WhenFalse, right.WhenFalse)
                    Else
                        SetSnapshot(left.WhenFalse)
                        Dim right = SplitCondition(binary.Right)
                        split.WhenTrue = MergeSnapshots(left.WhenTrue, right.WhenTrue)
                        split.WhenFalse = right.WhenFalse
                    End If

                    Return split
                End If

                If ordinary AndAlso (op = BinaryOperatorKind.Is OrElse op = BinaryOperatorKind.IsNot) Then
                    Dim tested As Symbol = Nothing
                    Dim trueWhenNull = False
                    Evaluate(binary.Left)
                    Evaluate(binary.Right)
                    Dim memberTest As MemberSlot = Nothing
                    If TryGetNullTest(binary, tested, trueWhenNull) Then
                        Dim baseState = Capture()
                        SetSnapshot(CloneSnapshot(baseState))
                        Learn(tested, trueWhenNull)
                        split.WhenTrue = Capture()
                        SetSnapshot(CloneSnapshot(baseState))
                        Learn(tested, Not trueWhenNull)
                        split.WhenFalse = Capture()
                        Return split
                    End If

                    If TryGetMemberNullTest(binary, memberTest, trueWhenNull) Then
                        Dim baseState = Capture()
                        SetSnapshot(CloneSnapshot(baseState))
                        LearnMember(memberTest, trueWhenNull)
                        split.WhenTrue = Capture()
                        SetSnapshot(CloneSnapshot(baseState))
                        LearnMember(memberTest, Not trueWhenNull)
                        split.WhenFalse = Capture()
                        Return split
                    End If

                    Dim here = Capture()
                    split.WhenTrue = here
                    split.WhenFalse = CloneSnapshot(here)
                    Return split
                End If

                If ordinary AndAlso (op = BinaryOperatorKind.And OrElse op = BinaryOperatorKind.Or) Then
                    ' Both operands run. A fact from the left is kept only when the right does not write that slot.
                    Dim left = SplitCondition(binary.Left)
                    SetSnapshot(MergeSnapshots(left.WhenTrue, left.WhenFalse))
                    Dim leftWrites = New Dictionary(Of Symbol, Integer)(_writes)
                    Dim right = SplitCondition(binary.Right)
                    Dim after = MergeSnapshots(right.WhenTrue, right.WhenFalse)
                    Dim strengthenLeft = If(op = BinaryOperatorKind.And, left.WhenTrue, left.WhenFalse)
                    Dim strengthenRight = If(op = BinaryOperatorKind.And, right.WhenTrue, right.WhenFalse)
                    Dim otherRight = If(op = BinaryOperatorKind.And, right.WhenFalse, right.WhenTrue)
                    Dim strengthened = OverlayStable(after, strengthenLeft, leftWrites)
                    strengthened = ApplyBranchDelta(strengthened, strengthenRight, otherRight)
                    If op = BinaryOperatorKind.And Then
                        split.WhenTrue = strengthened
                        split.WhenFalse = CloneSnapshot(after)
                    Else
                        split.WhenTrue = CloneSnapshot(after)
                        split.WhenFalse = strengthened
                    End If

                    SetSnapshot(after)
                    Return split
                End If
            End If

            Dim typeOfNode = TryCast(expr, BoundTypeOf)
            If typeOfNode IsNot Nothing Then
                Return SplitTypeOf(typeOfNode.Operand, typeOfNode.IsTypeOfIsNotExpression, Nothing)
            End If

            Dim typeOfDeclaration = TryCast(expr, BoundTypeOfDeclaration)
            If typeOfDeclaration IsNot Nothing Then
                Return SplitTypeOf(typeOfDeclaration.Operand, isNotExpression:=False, typeOfDeclaration.Local)
            End If

            Dim callNode = TryCast(expr, BoundCall)
            If callNode IsNot Nothing Then
                Return SplitCall(callNode)
            End If

            Dim propertyAccess = TryCast(expr, BoundPropertyAccess)
            If propertyAccess IsNot Nothing Then
                EvaluateProperty(propertyAccess)
                Dim propertySplit As New ConditionSplit()
                Dim afterProperty = Capture()
                propertySplit.WhenTrue = CloneSnapshot(afterProperty)
                propertySplit.WhenFalse = CloneSnapshot(afterProperty)
                Dim getter = If(propertyAccess.PropertySymbol Is Nothing, Nothing, propertyAccess.PropertySymbol.GetMethod)
                If getter IsNot Nothing AndAlso Not SameMethod(getter, _method) Then
                    ApplyConditionalMembers(getter, propertyAccess.ReceiverOpt, propertySplit.WhenTrue, sense:=True)
                    ApplyConditionalMembers(getter, propertyAccess.ReceiverOpt, propertySplit.WhenFalse, sense:=False)
                End If

                Return propertySplit
            End If

            Evaluate(expr)
            Dim current = Capture()
            split.WhenTrue = current
            split.WhenFalse = CloneSnapshot(current)
            Return split
        End Function

        Private Function SplitTypeOf(operand As BoundExpression, isNotExpression As Boolean, declared As LocalSymbol) As ConditionSplit
            Evaluate(operand)
            Dim unchanged = Capture()
            Dim symbol = TrackedSymbol(operand)
            If symbol IsNot Nothing Then
                Learn(symbol, isNull:=False)
            End If

            If declared IsNot Nothing AndAlso IsTrackedReference(declared) Then
                _state(declared) = FlowNullability.NotNull
            End If

            Dim whenMatched = Capture()
            Dim split As New ConditionSplit()
            If isNotExpression Then
                split.WhenTrue = unchanged
                split.WhenFalse = whenMatched
            Else
                split.WhenTrue = whenMatched
                split.WhenFalse = unchanged
            End If

            Return split
        End Function

        Private Function Evaluate(expr As BoundExpression) As FlowNullability
            If expr Is Nothing OrElse Not _reachable Then
                Return FlowNullability.NotNull
            End If

            Dim result = EvaluateCore(expr)
            RecordExpression(expr, result)
            Return result
        End Function

        Private Sub RecordExpression(expr As BoundExpression, state As FlowNullability)
            If _expressions Is Nothing OrElse expr Is Nothing Then
                Return
            End If

            _expressions(expr) = New NullabilityInfo(DeclaredAnnotation(expr), PublicFlow(expr, state))
        End Sub

        Private Shared Function PublicFlow(expr As BoundExpression, state As FlowNullability) As NullableFlowState
            If state = FlowNullability.MaybeNull Then
                Return NullableFlowState.MaybeNull
            End If

            If state = FlowNullability.NotNull Then
                Return NullableFlowState.NotNull
            End If

            If expr.Type IsNot Nothing AndAlso expr.Type.IsReferenceType Then
                Return NullableFlowState.MaybeNull
            End If

            Return NullableFlowState.NotNull
        End Function

        Private Function DeclaredAnnotation(expr As BoundExpression) As NullableAnnotation
            Select Case expr.Kind
                Case BoundKind.Local
                    Return AnnotationOf(DirectCast(expr, BoundLocal).LocalSymbol)
                Case BoundKind.Parameter
                    Return AnnotationOf(DirectCast(expr, BoundParameter).ParameterSymbol)
                Case BoundKind.Call
                    Dim method = DirectCast(expr, BoundCall).Method
                    If method IsNot Nothing Then
                        Return AnnotationOf(method)
                    End If
                Case BoundKind.FieldAccess
                    Return DirectCast(DirectCast(expr, BoundFieldAccess).FieldSymbol, IFieldSymbol).NullableAnnotation
                Case BoundKind.PropertyAccess
                    Return DirectCast(DirectCast(expr, BoundPropertyAccess).PropertySymbol, IPropertySymbol).NullableAnnotation
                Case BoundKind.Literal
                    If expr.ConstantValueOpt IsNot Nothing AndAlso expr.ConstantValueOpt.IsNothing Then
                        Return NullableAnnotation.Annotated
                    End If

                    If expr.Type IsNot Nothing AndAlso expr.Type.IsReferenceType Then
                        Return NullableAnnotation.NotAnnotated
                    End If

                    Return NullableAnnotation.None
                Case BoundKind.Conversion, BoundKind.DirectCast, BoundKind.TryCast
                    If IsAnnotatedCastTarget(expr) Then
                        Return NullableAnnotation.Annotated
                    End If
            End Select

            If expr.Type Is Nothing OrElse Not expr.Type.IsReferenceType Then
                Return NullableAnnotation.None
            End If

            Return NullableAnnotation.NotAnnotated
        End Function

        ''' <summary>
        ''' True for CType(value, String?), DirectCast(value, T?) and TryCast(value, Customer?) bound with annotations on
        ''' (VB-030, IDE-2O.3). The target keeps the reference type or the non-Structure type parameter, so the ? is the
        ''' declared annotation of the cast. With annotations off, or for a value type, the ? binds Nullable(Of T), a value
        ''' type. The annotation never changes the flow state, which follows the operand.
        ''' </summary>
        Private Shared Function IsAnnotatedCastTarget(expr As BoundExpression) As Boolean
            Dim cast = TryCast(expr.Syntax, CastExpressionSyntax)
            If cast Is Nothing OrElse expr.WasCompilerGenerated OrElse cast.Type Is Nothing OrElse cast.Type.Kind <> SyntaxKind.NullableType Then
                Return False
            End If

            Return expr.Type IsNot Nothing AndAlso Not expr.Type.IsErrorType() AndAlso Not expr.Type.IsValueType
        End Function

        Private Function EvaluateCore(expr As BoundExpression) As FlowNullability
            If expr Is Nothing OrElse Not _reachable Then
                Return FlowNullability.NotNull
            End If

            Select Case expr.Kind
                Case BoundKind.Parenthesized
                    Return Evaluate(DirectCast(expr, BoundParenthesized).Expression)
                Case BoundKind.Literal
                    If expr.ConstantValueOpt IsNot Nothing AndAlso expr.ConstantValueOpt.IsNothing Then
                        Return FlowNullability.MaybeNull
                    End If

                    Return FlowNullability.NotNull
                Case BoundKind.Local, BoundKind.Parameter
                    Return StateOf(TrackedSymbol(expr))
                Case BoundKind.Conversion, BoundKind.DirectCast
                    Dim inner = Evaluate(DirectCast(expr, BoundConversionOrCast).Operand)
                    If expr.Type Is Nothing OrElse Not expr.Type.IsReferenceType Then
                        Return FlowNullability.NotNull
                    End If

                    Return inner
                Case BoundKind.UserDefinedConversion
                    Return EvaluateUserDefinedConversion(DirectCast(expr, BoundUserDefinedConversion))
                Case BoundKind.TryCast
                    Evaluate(DirectCast(expr, BoundTryCast).Operand)
                    If expr.Type IsNot Nothing AndAlso expr.Type.IsReferenceType Then
                        Return FlowNullability.MaybeNull
                    End If

                    Return FlowNullability.NotNull
                Case BoundKind.Call
                    Return EvaluateCall(DirectCast(expr, BoundCall))
                Case BoundKind.BadExpression
                    Return EvaluateBadExpression(DirectCast(expr, BoundBadExpression))
                Case BoundKind.PropertyAccess
                    Return EvaluateProperty(DirectCast(expr, BoundPropertyAccess))
                Case BoundKind.FieldAccess
                    Return EvaluateField(DirectCast(expr, BoundFieldAccess))
                Case BoundKind.ArrayAccess
                    Return EvaluateArray(DirectCast(expr, BoundArrayAccess))
                Case BoundKind.AwaitOperator
                    Return EvaluateAwait(DirectCast(expr, BoundAwaitOperator))
                Case BoundKind.ObjectCreationExpression
                    Return EvaluateObjectCreation(DirectCast(expr, BoundObjectCreationExpression))
                Case BoundKind.BinaryOperator
                    Return EvaluateBinary(DirectCast(expr, BoundBinaryOperator))
                Case BoundKind.UnaryOperator
                    Dim unary = DirectCast(expr, BoundUnaryOperator)
                    If IsBuiltInNot(unary) Then
                        Dim split = SplitCondition(expr)
                        SetSnapshot(MergeSnapshots(split.WhenTrue, split.WhenFalse))
                        Return FlowNullability.NotNull
                    End If

                    Dim operand = Evaluate(unary.Operand)
                    If expr.Type IsNot Nothing AndAlso expr.Type.IsReferenceType Then
                        Return operand
                    End If

                    Return FlowNullability.NotNull
                Case BoundKind.UserDefinedShortCircuitingOperator, BoundKind.NullableIsTrueOperator
                    Dim conditional = SplitCondition(expr)
                    SetSnapshot(MergeSnapshots(conditional.WhenTrue, conditional.WhenFalse))
                    Return FlowNullability.NotNull
                Case BoundKind.UserDefinedBinaryOperator
                    Evaluate(DirectCast(expr, BoundUserDefinedBinaryOperator).UnderlyingExpression)
                    Return If(expr.Type IsNot Nothing AndAlso expr.Type.IsReferenceType, FlowNullability.Unknown, FlowNullability.NotNull)
                Case BoundKind.UserDefinedUnaryOperator
                    Evaluate(DirectCast(expr, BoundUserDefinedUnaryOperator).UnderlyingExpression)
                    Return If(expr.Type IsNot Nothing AndAlso expr.Type.IsReferenceType, FlowNullability.Unknown, FlowNullability.NotNull)
                Case BoundKind.TernaryConditionalExpression
                    Return EvaluateTernary(DirectCast(expr, BoundTernaryConditionalExpression))
                Case BoundKind.BinaryConditionalExpression
                    Return EvaluateIfOperator(DirectCast(expr, BoundBinaryConditionalExpression))
                Case BoundKind.ConditionalAccess
                    Return EvaluateConditionalAccess(DirectCast(expr, BoundConditionalAccess))
                Case BoundKind.TypeOf, BoundKind.TypeOfDeclaration
                    Dim split = SplitCondition(expr)
                    SetSnapshot(MergeSnapshots(split.WhenTrue, split.WhenFalse))
                    Return FlowNullability.NotNull
                Case BoundKind.Lambda
                    VisitLambda(DirectCast(expr, BoundLambda))
                    Return FlowNullability.NotNull
                Case BoundKind.QueryLambda
                    VisitQueryLambda(DirectCast(expr, BoundQueryLambda))
                    Return FlowNullability.NotNull
                Case BoundKind.ArrayCreation
                    ' VB-030, IDE-2P (t453u): a successfully evaluated array creation, including a converted array literal,
                    ' is a new array and never Nothing. The element annotation stays on the array type. It does not make any
                    ' element non-Nothing.
                    Visit(expr)
                    Return FlowNullability.NotNull
                Case Else
                    Visit(expr)
                    If expr.Type IsNot Nothing AndAlso expr.Type.IsReferenceType Then
                        Return FlowNullability.Unknown
                    End If

                    Return FlowNullability.NotNull
            End Select
        End Function

        Private Function EvaluateBinary(node As BoundBinaryOperator) As FlowNullability
            Dim op = node.OperatorKind And BinaryOperatorKind.OpMask
            If op = BinaryOperatorKind.AndAlso OrElse op = BinaryOperatorKind.OrElse OrElse
               op = BinaryOperatorKind.And OrElse op = BinaryOperatorKind.Or OrElse
               op = BinaryOperatorKind.Is OrElse op = BinaryOperatorKind.IsNot Then
                Dim split = SplitCondition(node)
                SetSnapshot(MergeSnapshots(split.WhenTrue, split.WhenFalse))
                Return FlowNullability.NotNull
            End If

            Dim left = Evaluate(node.Left)
            Dim right = Evaluate(node.Right)
            If op = BinaryOperatorKind.Concatenate Then
                Return FlowNullability.NotNull
            End If

            If node.Type IsNot Nothing AndAlso node.Type.IsReferenceType Then
                Return MergeNull(left, right)
            End If

            Return FlowNullability.NotNull
        End Function

        Private Function EvaluateCall(node As BoundCall) As FlowNullability
            If IsErasedPartialCall(node) Then
                Return EvaluateErasedPartialCall(node)
            End If

            EvaluateReceiver(node.ReceiverOpt)
            Dim effect = AnalyzeInvocation(node.Method, node.Arguments, node.DefaultArguments, node.ReceiverOpt, node.WasCompilerGenerated)
            SetSnapshot(MergeSnapshots(effect.WhenTrue, effect.WhenFalse))
            Return ApplyExtensionReceiverAnnotation(effect.Result, ExtensionReturnAnnotation(node.Method, node.ReceiverOpt, node.Arguments), node.Method)
        End Function

        ''' <summary>
        ''' X1-S1: whether <paramref name="node"/> calls a partial method without an implementation part. The compiler
        ''' removes such a call together with its receiver and argument expressions (the existing omitted-call rule,
        ''' <see cref="MethodSymbolExtensions.IsPartialWithoutImplementation"/>, also used by definite assignment).
        ''' </summary>
        Private Shared Function IsErasedPartialCall(node As BoundCall) As Boolean
            Return node IsNot Nothing AndAlso node.Method IsNot Nothing AndAlso node.Method.IsPartialWithoutImplementation()
        End Function

        ''' <summary>
        ''' X1-S1: an erased partial-method call executes nothing, so it has no runtime nullable-state effect. The receiver
        ''' and arguments are still analyzed so that the diagnostics reported for them are unchanged, and then the state
        ''' before the call is restored, as definite assignment does for an omitted call. No body proof, declared member
        ''' or parameter postcondition, DoesNotReturn contract or argument effect of the call is kept.
        ''' </summary>
        Private Function EvaluateErasedPartialCall(node As BoundCall) As FlowNullability
            Dim saved = Capture()
            Dim savedMutated = _userMayHaveMutated
            EvaluateReceiver(node.ReceiverOpt)
            AnalyzeInvocation(node.Method, node.Arguments, node.DefaultArguments, node.ReceiverOpt, node.WasCompilerGenerated)
            SetSnapshot(saved)
            _userMayHaveMutated = savedMutated
            Return FlowNullability.NotNull
        End Function

        Private Shared Function ReceiverAnnotation(expr As BoundExpression) As NullableAnnotation
            Dim current = expr
            While current IsNot Nothing
                Select Case current.Kind
                    Case BoundKind.Parenthesized
                        current = DirectCast(current, BoundParenthesized).Expression
                    Case BoundKind.Conversion, BoundKind.DirectCast
                        current = DirectCast(current, BoundConversionOrCast).Operand
                    Case BoundKind.Local
                        Return DirectCast(DirectCast(current, BoundLocal).LocalSymbol, ILocalSymbol).NullableAnnotation
                    Case BoundKind.Parameter
                        Return DirectCast(DirectCast(current, BoundParameter).ParameterSymbol, IParameterSymbol).NullableAnnotation
                    Case Else
                        Return NullableAnnotation.None
                End Select
            End While

            Return NullableAnnotation.None
        End Function

        Private Shared Function ApplyExtensionReceiverAnnotation(result As FlowNullability, contributed As NullableAnnotation, method As MethodSymbol) As FlowNullability
            ' A declared NotNull postcondition still wins. Any other result follows the receiver contribution.
            If contributed = NullableAnnotation.Annotated AndAlso result <> FlowNullability.NotNull AndAlso Not DeclaredReturnIsNotNull(method) Then
                Return FlowNullability.MaybeNull
            End If

            Return result
        End Function

        Private Shared Function DeclaredReturnIsNotNull(method As MethodSymbol) As Boolean
            Dim current = method
            Dim guard = 0
            While current IsNot Nothing AndAlso guard < 6
                guard += 1
                If HasContract(current.ReturnTypeFlowAnalysisAnnotations, FlowAnalysisAnnotations.NotNull) OrElse
                   current.GetReturnNullableAnnotation() = NullableAnnotation.NotAnnotated Then
                    Return True
                End If

                If current.ReducedFrom IsNot Nothing AndAlso current.ReducedFrom IsNot current Then
                    current = current.ReducedFrom
                ElseIf current.OriginalDefinition IsNot Nothing AndAlso current.OriginalDefinition IsNot current Then
                    current = current.OriginalDefinition
                Else
                    current = Nothing
                End If
            End While

            Return False
        End Function

        Private Function EvaluateBadExpression(node As BoundBadExpression) As FlowNullability
            Dim receiver As BoundExpression = Nothing
            Dim arguments = ImmutableArray(Of BoundExpression).Empty
            If Not node.ChildBoundNodes.IsDefault Then
                Dim extra As New List(Of BoundExpression)()
                For Each child In node.ChildBoundNodes
                    Dim group = TryCast(child, BoundMethodGroup)
                    If group IsNot Nothing Then
                        receiver = group.ReceiverOpt
                        Continue For
                    End If

                    Dim expression = TryCast(child, BoundExpression)
                    If expression IsNot Nothing Then
                        extra.Add(expression)
                        Evaluate(expression)
                    End If
                Next

                arguments = extra.ToImmutableArray()
            End If

            Dim method As MethodSymbol = Nothing
            If Not node.Symbols.IsDefault Then
                For Each symbol In node.Symbols
                    Dim candidate = TryCast(symbol, MethodSymbol)
                    If candidate IsNot Nothing Then
                        method = candidate
                        Exit For
                    End If
                Next
            End If

            Dim contributed = ExtensionReturnAnnotation(method, receiver, arguments)
            Dim result = FlowNullability.Unknown
            If node.Type Is Nothing OrElse Not node.Type.IsReferenceType Then
                result = FlowNullability.NotNull
            End If

            Return ApplyExtensionReceiverAnnotation(result, contributed, method)
        End Function

        Private Shared Function ExtensionReturnAnnotation(method As MethodSymbol, receiver As BoundExpression, arguments As ImmutableArray(Of BoundExpression)) As NullableAnnotation
            Dim reduced = method
            If reduced IsNot Nothing AndAlso Not reduced.IsReducedExtensionMethod Then
                reduced = reduced.OriginalDefinition
            End If

            If reduced Is Nothing OrElse Not reduced.IsReducedExtensionMethod OrElse reduced.ReducedFrom Is Nothing Then
                Return NullableAnnotation.None
            End If

            Dim source = reduced.ReducedFrom.OriginalDefinition
            If source Is Nothing OrElse source.ParameterCount = 0 OrElse source.Arity = 0 Then
                Return NullableAnnotation.None
            End If

            Dim annotations(source.Arity - 1) As NullableAnnotation
            Dim seen(source.Arity - 1) As Boolean
            If receiver IsNot Nothing Then
                ContributeExtensionAnnotation(source.Parameters(0).Type, ReceiverAnnotation(receiver), source, annotations, seen)
                ContributeConstructedAnnotations(source.Parameters(0).Type, receiver.Type, source, annotations, seen)
            End If

            If Not arguments.IsDefault Then
                For index = 0 To arguments.Length - 1
                    Dim parameterIndex = index + 1
                    If parameterIndex >= source.ParameterCount Then
                        Exit For
                    End If

                    Dim argument = arguments(index)
                    If argument Is Nothing OrElse argument.Kind = BoundKind.OmittedArgument Then
                        Continue For
                    End If

                    ContributeExtensionAnnotation(source.Parameters(parameterIndex).Type, ReceiverAnnotation(argument), source, annotations, seen)
                    ContributeConstructedAnnotations(source.Parameters(parameterIndex).Type, argument.Type, source, annotations, seen)
                Next
            End If

            Dim returnParameter = TryCast(source.ReturnType, TypeParameterSymbol)
            Dim returnOwner = TryCast(If(returnParameter Is Nothing, Nothing, returnParameter.ContainingSymbol), MethodSymbol)
            If returnParameter Is Nothing OrElse returnOwner Is Nothing OrElse returnOwner.OriginalDefinition IsNot source.OriginalDefinition Then
                Return NullableAnnotation.None
            End If

            If returnParameter.Ordinal < 0 OrElse returnParameter.Ordinal >= annotations.Length OrElse Not seen(returnParameter.Ordinal) Then
                Return NullableAnnotation.None
            End If

            Return annotations(returnParameter.Ordinal)
        End Function

        Private Shared Sub ContributeExtensionAnnotation(parameterType As TypeSymbol, annotation As NullableAnnotation, source As MethodSymbol, annotations As NullableAnnotation(), seen As Boolean())
            Dim typeParameter = TryCast(parameterType, TypeParameterSymbol)
            If typeParameter Is Nothing Then
                Return
            End If

            Dim owner = TryCast(typeParameter.ContainingSymbol, MethodSymbol)
            If owner Is Nothing OrElse owner.OriginalDefinition IsNot source.OriginalDefinition Then
                Return
            End If

            If typeParameter.Ordinal < 0 OrElse typeParameter.Ordinal >= annotations.Length Then
                Return
            End If

            CombineExtensionAnnotation(annotations, seen, typeParameter.Ordinal, annotation)
        End Sub

        Private Shared Sub ContributeConstructedAnnotations(parameterType As TypeSymbol, argumentType As TypeSymbol, source As MethodSymbol, annotations As NullableAnnotation(), seen As Boolean())
            Dim parameterNamed = TryCast(parameterType, NamedTypeSymbol)
            Dim argumentNamed = TryCast(argumentType, NamedTypeSymbol)
            If parameterNamed IsNot Nothing AndAlso argumentNamed IsNot Nothing AndAlso
               parameterNamed.Arity > 0 AndAlso parameterNamed.Arity = argumentNamed.Arity AndAlso
               parameterNamed.OriginalDefinition Is argumentNamed.OriginalDefinition Then
                Dim parameterArguments = parameterNamed.TypeArgumentsNoUseSiteDiagnostics
                Dim argumentAnnotations = argumentNamed.GetTypeArgumentNullableAnnotations()
                For index = 0 To parameterNamed.Arity - 1
                    Dim inner = NullableAnnotation.None
                    If Not argumentAnnotations.IsDefault AndAlso index < argumentAnnotations.Length Then
                        inner = argumentAnnotations(index)
                    End If

                    ContributeExtensionAnnotation(parameterArguments(index), inner, source, annotations, seen)
                    Dim argumentArguments = argumentNamed.TypeArgumentsNoUseSiteDiagnostics
                    ContributeConstructedAnnotations(parameterArguments(index), argumentArguments(index), source, annotations, seen)
                Next
            End If

            Dim parameterArray = TryCast(parameterType, ArrayTypeSymbol)
            Dim argumentArray = TryCast(argumentType, ArrayTypeSymbol)
            If parameterArray IsNot Nothing AndAlso argumentArray IsNot Nothing Then
                ContributeExtensionAnnotation(parameterArray.ElementType, argumentArray.ElementNullableAnnotation, source, annotations, seen)
                ContributeConstructedAnnotations(parameterArray.ElementType, argumentArray.ElementType, source, annotations, seen)
            End If
        End Sub

        Private Shared Sub CombineExtensionAnnotation(annotations As NullableAnnotation(), seen As Boolean(), ordinal As Integer, incoming As NullableAnnotation)
            If Not seen(ordinal) Then
                annotations(ordinal) = incoming
                seen(ordinal) = True
                Return
            End If

            If annotations(ordinal) = NullableAnnotation.Annotated OrElse incoming = NullableAnnotation.Annotated Then
                annotations(ordinal) = NullableAnnotation.Annotated
            ElseIf annotations(ordinal) = NullableAnnotation.NotAnnotated AndAlso incoming = NullableAnnotation.NotAnnotated Then
                annotations(ordinal) = NullableAnnotation.NotAnnotated
            Else
                annotations(ordinal) = NullableAnnotation.None
            End If
        End Sub

        Private Function EvaluateProperty(node As BoundPropertyAccess) As FlowNullability
            EvaluateReceiver(node.ReceiverOpt)
            If Not node.Arguments.IsDefault Then
                For Each argument In node.Arguments
                    Evaluate(argument)
                Next
            End If

            Dim slot = TryBuildSlot(node)
            Dim result = If(slot Is Nothing, PropertyResult(node.PropertySymbol), StateOfMember(slot))
            If HandlerTaints(node.PropertySymbol) OrElse HandlerMutates(TrackedSymbol(node.ReceiverOpt)) Then
                result = FlowNullability.MaybeNull
            End If
            If slot Is Nothing Then
                InvalidatePropertyEffects(node.PropertySymbol, node.ReceiverOpt)
            End If

            Dim getter = If(node.PropertySymbol Is Nothing, Nothing, node.PropertySymbol.GetMethod)
            If getter IsNot Nothing AndAlso Not SameMethod(getter, _method) Then
                ApplyUnconditionalMembers(getter, node.ReceiverOpt)
            End If

            Return result
        End Function

        Private Function EvaluateField(node As BoundFieldAccess) As FlowNullability
            EvaluateReceiver(node.ReceiverOpt)
            If HandlerTaints(node.FieldSymbol) Then
                Return FlowNullability.MaybeNull
            End If

            If HandlerMutates(TrackedSymbol(node.ReceiverOpt)) Then
                Return FlowNullability.MaybeNull
            End If

            Dim slot = TryBuildSlot(node)
            If slot Is Nothing Then
                Return FromAnnotation(node.FieldSymbol.GetNullableAnnotation())
            End If

            Return StateOfMember(slot)
        End Function

        Private Function EvaluateObjectCreation(node As BoundObjectCreationExpression) As FlowNullability
            _pendingContracts = Nothing
            Dim effect = AnalyzeInvocation(node.ConstructorOpt, node.Arguments, node.DefaultArguments, receiver:=Nothing, compilerGenerated:=node.WasCompilerGenerated)
            SetSnapshot(MergeSnapshots(effect.WhenTrue, effect.WhenFalse))
            If node.ConstructorOpt IsNot Nothing Then
                _pendingContracts = ResolvedMembers(node.ConstructorOpt, node.ConstructorOpt.NotNullMembers)
            End If
            If _reachable AndAlso node.InitializerOpt IsNot Nothing Then
                Visit(node.InitializerOpt)
            End If

            Return FlowNullability.NotNull
        End Function

        Private Function EvaluateTernary(node As BoundTernaryConditionalExpression) As FlowNullability
            Dim split = SplitCondition(node.Condition)
            SetSnapshot(split.WhenTrue)
            Dim whenTrue = Evaluate(node.WhenTrue)
            Dim afterTrue = Capture()
            SetSnapshot(split.WhenFalse)
            Dim whenFalse = Evaluate(node.WhenFalse)
            Dim afterFalse = Capture()
            SetSnapshot(MergeSnapshots(afterTrue, afterFalse))
            If Not afterTrue.Reachable Then
                Return whenFalse
            End If

            If Not afterFalse.Reachable Then
                Return whenTrue
            End If

            Return MergeNull(whenTrue, whenFalse)
        End Function

        Private Function EvaluateIfOperator(node As BoundBinaryConditionalExpression) As FlowNullability
            Dim test = Evaluate(node.TestExpression)
            If node.TestExpression IsNot Nothing AndAlso node.TestExpression.ConstantValueOpt IsNot Nothing AndAlso node.TestExpression.ConstantValueOpt.IsNothing Then
                Return Evaluate(node.ElseExpression)
            End If

            If test = FlowNullability.NotNull Then
                Return FlowNullability.NotNull
            End If

            Dim whenPresent = Capture()
            Dim symbol = TrackedSymbol(node.TestExpression)
            If symbol IsNot Nothing Then
                Learn(symbol, isNull:=False)
            End If

            Dim present = Capture()
            SetSnapshot(whenPresent)
            If symbol IsNot Nothing Then
                Learn(symbol, isNull:=True)
            End If

            Dim alternative = Evaluate(node.ElseExpression)
            Dim absent = Capture()
            SetSnapshot(MergeSnapshots(present, absent))
            Return MergeNull(FlowNullability.NotNull, alternative)
        End Function

        Private Function EvaluateConditionalAccess(node As BoundConditionalAccess) As FlowNullability
            ' Conditional access does not dereference a null receiver, so the receiver itself is not a warning.
            Dim receiver = Evaluate(node.Receiver)
            Dim whenAbsent = Capture()
            Dim symbol = TrackedSymbol(node.Receiver)
            If symbol IsNot Nothing Then
                Learn(symbol, isNull:=False)
            End If

            Dim access = Evaluate(node.AccessExpression)
            Dim whenPresent = Capture()
            If receiver = FlowNullability.NotNull Then
                SetSnapshot(whenPresent)
                Return access
            End If

            SetSnapshot(MergeSnapshots(whenAbsent, whenPresent))
            Return FlowNullability.MaybeNull
        End Function

        Private Function EvaluateReceiver(receiver As BoundExpression) As FlowNullability
            If receiver Is Nothing OrElse Not _reachable Then
                Return FlowNullability.NotNull
            End If

            Select Case receiver.Kind
                Case BoundKind.TypeExpression, BoundKind.MeReference, BoundKind.MyBaseReference, BoundKind.MyClassReference
                    Return FlowNullability.NotNull
            End Select

            Dim state = Evaluate(receiver)
            If state = FlowNullability.MaybeNull AndAlso receiver.Type IsNot Nothing AndAlso receiver.Type.IsReferenceType Then
                WarnReceiverSyntax(receiver)
            End If

            Return state
        End Function

        Private Sub WarnReceiverSyntax(receiver As BoundExpression)
            Warn(ERRID.WRN_PossibleNullReference, receiver.Syntax, DisplayName(receiver))
        End Sub

        Private Structure InvocationEffect
            Friend Result As FlowNullability
            Friend WhenTrue As FlowSnapshot
            Friend WhenFalse As FlowSnapshot
        End Structure

        Private Structure ArgumentRecord
            Friend Parameter As ParameterSymbol
            Friend Slot As Symbol
            Friend Value As FlowNullability
            Friend Stamp As Integer
            Friend HasSlot As Boolean
            Friend Syntax As SyntaxNode
            Friend Member As MemberSlot
        End Structure

        Private Function SplitCall(node As BoundCall) As ConditionSplit
            If IsErasedPartialCall(node) Then
                EvaluateErasedPartialCall(node)
                Dim erased As New ConditionSplit()
                erased.WhenTrue = Capture()
                erased.WhenFalse = Capture()
                Return erased
            End If

            EvaluateReceiver(node.ReceiverOpt)
            Dim effect = AnalyzeInvocation(node.Method, node.Arguments, node.DefaultArguments, node.ReceiverOpt, node.WasCompilerGenerated)
            Dim split As New ConditionSplit()
            split.WhenTrue = effect.WhenTrue
            split.WhenFalse = effect.WhenFalse
            Return split
        End Function

        ''' <summary>
        ''' Evaluates arguments in bound formal order. Runtime execution of reordered named
        ''' arguments follows that order, and copy-back of ByRef temps is emitted last formal first.
        ''' Successful-return postconditions are applied only when a later argument has not
        ''' written the slot. They are not copied into exceptional snapshots.
        ''' </summary>
        Private Function AnalyzeInvocation(method As MethodSymbol, arguments As ImmutableArray(Of BoundExpression), defaultArguments As BitVector, receiver As BoundExpression, compilerGenerated As Boolean) As InvocationEffect
            Dim effect As InvocationEffect
            If Not _reachable Then
                effect.Result = FlowNullability.NotNull
                effect.WhenTrue = Unreachable()
                effect.WhenFalse = Unreachable()
                Return effect
            End If

            Dim records As New List(Of ArgumentRecord)()
            Dim survivors As New List(Of FlowSnapshot)()
            Dim survivorWrites As New List(Of Dictionary(Of Symbol, Integer))()
            Dim dependentNotNull = False
            Dim booleanReturn = method IsNot Nothing AndAlso method.ReturnType IsNot Nothing AndAlso method.ReturnType.SpecialType = SpecialType.System_Boolean
            Dim dependencyNames = If(method Is Nothing, Nothing, method.ReturnNotNullIfParameterNotNull)
            Dim argumentCount = If(arguments.IsDefault, 0, arguments.Length)

            For i = 0 To argumentCount - 1
                Dim parameter As ParameterSymbol = Nothing
                If method IsNot Nothing AndAlso i < method.ParameterCount Then
                    parameter = method.Parameters(i)
                End If

                Dim argument = arguments(i)
                Dim annotations = If(parameter Is Nothing, FlowAnalysisAnnotations.None, EffectiveAnnotations(parameter, booleanReturn))
                Dim value As FlowNullability
                If parameter IsNot Nothing AndAlso Not parameter.IsByRef AndAlso HasConditionalNonReturn(annotations) Then
                    ' Later arguments still run. The filtered snapshot is the successful return.
                    Dim split = SplitCondition(ArgumentValue(argument))
                    Dim survivor As FlowSnapshot
                    If (annotations And FlowAnalysisAnnotations.DoesNotReturn) = FlowAnalysisAnnotations.DoesNotReturn Then
                        survivor = Unreachable()
                    ElseIf HasContract(annotations, FlowAnalysisAnnotations.DoesNotReturnIfTrue) Then
                        survivor = split.WhenFalse
                    Else
                        survivor = split.WhenTrue
                    End If

                    survivors.Add(survivor)
                    survivorWrites.Add(New Dictionary(Of Symbol, Integer)(_writes))
                    SetSnapshot(MergeSnapshots(split.WhenTrue, split.WhenFalse))
                    value = FlowNullability.NotNull
                Else
                    value = Evaluate(ArgumentValue(argument))
                End If

                If Not _reachable Then
                    effect.Result = FlowNullability.NotNull
                    effect.WhenTrue = Unreachable()
                    effect.WhenFalse = Unreachable()
                    Return effect
                End If

                Dim isDefault = Not defaultArguments.IsNull AndAlso defaultArguments(i)
                If parameter IsNot Nothing AndAlso Not isDefault AndAlso value = FlowNullability.MaybeNull AndAlso ArgumentDisallowsNull(parameter) Then
                    Warn(ERRID.WRN_PossibleNullArgument, argument.Syntax, parameter.Name)
                End If

                If dependencyNames IsNot Nothing AndAlso parameter IsNot Nothing AndAlso dependencyNames.Contains(parameter.Name) AndAlso value = FlowNullability.NotNull Then
                    dependentNotNull = True
                End If

                Dim record As ArgumentRecord
                record.Parameter = parameter
                record.Value = value
                record.Syntax = argument.Syntax
                record.Slot = DirectArgumentSlot(argument)
                record.HasSlot = record.Slot IsNot Nothing
                record.Stamp = 0
                If record.HasSlot Then
                    _writes.TryGetValue(record.Slot, record.Stamp)
                End If

                record.Member = TryBuildSlot(ArgumentValue(argument))

                records.Add(record)
                If parameter IsNot Nothing AndAlso parameter.IsByRef AndAlso IsConstructor(_method) Then
                    NoteByRefMember(ArgumentValue(argument))
                End If
            Next

            For index = 0 To survivors.Count - 1
                Dim survivor = survivors(index)
                If survivor Is Nothing OrElse Not survivor.Reachable Then
                    effect.Result = FlowNullability.NotNull
                    effect.WhenTrue = Unreachable()
                    effect.WhenFalse = Unreachable()
                    SetSnapshot(effect.WhenTrue)
                    Return effect
                End If

                Dim overlaid = OverlayStable(Capture(), survivor, survivorWrites(index))
                SetSnapshot(overlaid)
            Next

            Dim observed = If(SameMethod(method, _method), Nothing, ObservedProof(method))
            If observed IsNot Nothing AndAlso Not ParticipatesInCycle(observed) Then
                ' An ordinary caller uses the declared contract. A cycle proof stays available
                ' only while the method being checked is itself part of that cycle.
                observed = Nothing
            End If
            Dim doesNotReturn = If(observed IsNot Nothing, observed.NoNormalExit, method IsNot Nothing AndAlso Not SameMethod(method, _method) AndAlso HasContract(method.FlowAnalysisAnnotations, FlowAnalysisAnnotations.DoesNotReturn))
            If doesNotReturn Then
                effect.Result = FlowNullability.NotNull
                effect.WhenTrue = Unreachable()
                effect.WhenFalse = Unreachable()
                SetSnapshot(effect.WhenTrue)
                Return effect
            End If

            For Each record In records
                If record.HasSlot AndAlso record.Parameter IsNot Nothing AndAlso record.Parameter.IsByRef Then
                    WeakenExceptionSlot(record.Slot)
                End If
            Next

            Dim whenTrue = Capture()
            Dim whenFalse = CloneSnapshot(whenTrue)
            Dim appliedTrue As New Dictionary(Of Symbol, FlowNullability)()
            Dim appliedFalse As New Dictionary(Of Symbol, FlowNullability)()
            Dim stamped As New HashSet(Of Symbol)()
            For Each record In records
                If record.Parameter Is Nothing OrElse Not record.HasSlot Then
                    Continue For
                End If

                Dim now = 0
                If _writes.TryGetValue(record.Slot, now) AndAlso now <> record.Stamp Then
                    Continue For
                End If

                Dim annotations = EffectiveAnnotations(record.Parameter, booleanReturn)
                If SameMethod(method, _method) AndAlso HasConditionalOutput(annotations) Then
                    Continue For
                End If

                If observed IsNot Nothing Then
                    If observed.NotNullParameters IsNot Nothing AndAlso observed.NotNullParameters.Contains(record.Parameter.Ordinal) Then
                        appliedTrue(record.Slot) = FlowNullability.NotNull
                        appliedFalse(record.Slot) = FlowNullability.NotNull
                        whenTrue.Slots(record.Slot) = FlowNullability.NotNull
                        whenFalse.Slots(record.Slot) = FlowNullability.NotNull
                    End If
                Else
                    ApplyOutput(whenTrue, appliedTrue, record, annotations, sense:=True)
                    ApplyOutput(whenFalse, appliedFalse, record, annotations, sense:=False)
                End If
                If appliedTrue.ContainsKey(record.Slot) OrElse appliedFalse.ContainsKey(record.Slot) Then
                    stamped.Add(record.Slot)
                End If
            Next

            For Each symbol In stamped
                ' Successful-return writes invalidate earlier Boolean facts without entering exceptional states.
                _writeClock += 1
                _writes(symbol) = _writeClock
            Next

            InvalidateCaptured(whenTrue, appliedTrue)
            InvalidateCaptured(whenFalse, appliedFalse)
            InvalidateCallSnapshots(method, receiver, records, whenTrue, whenFalse)
            NoteCalleeEffects(method, receiver, whenTrue, whenFalse, compilerGenerated)
            ApplyByRefMembers(records, booleanReturn, whenTrue, whenFalse)
            effect.WhenTrue = whenTrue
            effect.WhenFalse = whenFalse
            effect.Result = CallResult(method, dependentNotNull)
            If SameMethod(method, _method) AndAlso method.ReturnType IsNot Nothing AndAlso method.ReturnType.IsReferenceType Then
                effect.Result = FlowNullability.MaybeNull
            ElseIf observed IsNot Nothing AndAlso method.ReturnType IsNot Nothing AndAlso method.ReturnType.IsReferenceType AndAlso Not dependentNotNull Then
                effect.Result = If(observed.ReturnNotNull, FlowNullability.NotNull, FlowNullability.MaybeNull)
            End If

            If (HandlerResumes() OrElse _resumeNext) AndAlso effect.Result = FlowNullability.NotNull AndAlso method IsNot Nothing AndAlso method.ReturnType IsNot Nothing AndAlso method.ReturnType.IsReferenceType Then
                ' A resume can continue after a call that never completed, so a postcondition
                ' that applies only to normal completion is not consumed on that path.
                effect.Result = FlowNullability.MaybeNull
            End If

            SetSnapshot(MergeSnapshots(whenTrue, whenFalse))
            Return effect
        End Function

        Private Sub ApplyOutput(snapshot As FlowSnapshot, applied As Dictionary(Of Symbol, FlowNullability), record As ArgumentRecord, annotations As FlowAnalysisAnnotations, sense As Boolean)
            Dim state As FlowNullability
            If Not TryOutputState(record.Parameter, annotations, sense, state) Then
                Return
            End If

            Dim previous As FlowNullability
            If applied.TryGetValue(record.Slot, previous) Then
                state = MergeNull(previous, state)
            End If

            applied(record.Slot) = state
            snapshot.Slots(record.Slot) = state
            If sense AndAlso state = FlowNullability.MaybeNull AndAlso AnnotationOf(record.Slot) = NullableAnnotation.NotAnnotated AndAlso record.Parameter.IsByRef Then
                Warn(ERRID.WRN_PossibleNullAssignment, record.Syntax, record.Slot.Name)
            End If
        End Sub

        Private Sub ApplyByRefMembers(records As List(Of ArgumentRecord), booleanReturn As Boolean, whenTrue As FlowSnapshot, whenFalse As FlowSnapshot)
            If records Is Nothing Then
                Return
            End If

            For Each record In records
                If record.Parameter Is Nothing OrElse Not record.Parameter.IsByRef OrElse record.Member Is Nothing Then
                    Continue For
                End If

                Dim annotations = EffectiveAnnotations(record.Parameter, booleanReturn)
                Dim trueState As FlowNullability
                If Not TryOutputState(record.Parameter, annotations, sense:=True, trueState) Then
                    trueState = FlowNullability.MaybeNull
                End If

                Dim falseState As FlowNullability
                If Not TryOutputState(record.Parameter, annotations, sense:=False, falseState) Then
                    falseState = trueState
                End If

                WriteMember(whenTrue, record.Member, trueState)
                WriteMember(whenFalse, record.Member, falseState)
                WeakenExceptionMember(record.Member)
            Next
        End Sub

        Private Sub WriteMember(snapshot As FlowSnapshot, slot As MemberSlot, value As FlowNullability)
            If snapshot Is Nothing OrElse Not snapshot.Reachable OrElse slot Is Nothing OrElse snapshot.Members Is Nothing Then
                Return
            End If

            For Each receiver In AliasReceivers(slot.Receiver)
                Dim aliased = If(receiver Is slot.Receiver, slot, slot.WithReceiver(receiver))
                snapshot.Members(aliased) = value
            Next
        End Sub

        Private Sub WeakenExceptionMember(slot As MemberSlot)
            If slot Is Nothing Then
                Return
            End If

            For index = 0 To _exceptionStates.Count - 1
                WriteMember(_exceptionStates(index), slot, FlowNullability.MaybeNull)
            Next
        End Sub

        Private Shared Function TryOutputState(parameter As ParameterSymbol, annotations As FlowAnalysisAnnotations, sense As Boolean, ByRef state As FlowNullability) As Boolean
            Dim notNullWhen = If(sense, HasContract(annotations, FlowAnalysisAnnotations.NotNullWhenTrue), HasContract(annotations, FlowAnalysisAnnotations.NotNullWhenFalse))
            Dim maybeWhen = If(sense, HasContract(annotations, FlowAnalysisAnnotations.MaybeNullWhenTrue), HasContract(annotations, FlowAnalysisAnnotations.MaybeNullWhenFalse))
            Dim maybeOther = If(sense, HasContract(annotations, FlowAnalysisAnnotations.MaybeNullWhenFalse), HasContract(annotations, FlowAnalysisAnnotations.MaybeNullWhenTrue))
            If parameter.IsByRef Then
                If maybeWhen AndAlso Not (maybeOther AndAlso notNullWhen) Then
                    state = FlowNullability.MaybeNull
                    Return True
                End If

                If notNullWhen Then
                    state = FlowNullability.NotNull
                    Return True
                End If

                If AnnotationOf(parameter) = NullableAnnotation.NotAnnotated Then
                    state = FlowNullability.NotNull
                Else
                    state = FlowNullability.MaybeNull
                End If

                Return True
            End If

            If maybeWhen Then
                state = FlowNullability.MaybeNull
                Return True
            End If

            If notNullWhen Then
                state = FlowNullability.NotNull
                Return True
            End If

            Return False
        End Function

        Private Shared Function EffectiveAnnotations(parameter As ParameterSymbol, booleanReturn As Boolean) As FlowAnalysisAnnotations
            Dim annotations = parameter.FlowAnalysisAnnotations
            If booleanReturn Then
                Return annotations
            End If

            Dim notNull = annotations And FlowAnalysisAnnotations.NotNull
            If notNull <> FlowAnalysisAnnotations.None AndAlso notNull <> FlowAnalysisAnnotations.NotNull Then
                annotations = annotations And Not FlowAnalysisAnnotations.NotNull
            End If

            Dim maybeNull = annotations And FlowAnalysisAnnotations.MaybeNull
            If maybeNull <> FlowAnalysisAnnotations.None AndAlso maybeNull <> FlowAnalysisAnnotations.MaybeNull Then
                annotations = annotations And Not FlowAnalysisAnnotations.MaybeNull
            End If

            Return annotations
        End Function

        Private Shared Function HasConditionalNonReturn(annotations As FlowAnalysisAnnotations) As Boolean
            Return (annotations And FlowAnalysisAnnotations.DoesNotReturn) <> FlowAnalysisAnnotations.None
        End Function

        Private Sub InvalidateCaptured(snapshot As FlowSnapshot, applied As Dictionary(Of Symbol, FlowNullability))
            If snapshot Is Nothing OrElse Not snapshot.Reachable Then
                Return
            End If

            For Each symbol In _captured
                If IsTrackedReference(symbol) AndAlso Not applied.ContainsKey(symbol) Then
                    snapshot.Slots(symbol) = FlowNullability.MaybeNull
                End If
            Next
        End Sub

        Private Sub WeakenExceptionSlot(symbol As Symbol)
            For index = 0 To _exceptionStates.Count - 1
                Dim snapshot = _exceptionStates(index)
                If snapshot Is Nothing OrElse Not snapshot.Reachable Then
                    Continue For
                End If

                Dim copy = CloneSnapshot(snapshot)
                copy.Slots(symbol) = FlowNullability.MaybeNull
                _exceptionStates(index) = copy
            Next
        End Sub

        Private Function OverlayStable(base As FlowSnapshot, overlay As FlowSnapshot, baseline As Dictionary(Of Symbol, Integer)) As FlowSnapshot
            Dim result = CloneSnapshot(base)
            If overlay Is Nothing OrElse Not overlay.Reachable OrElse Not result.Reachable Then
                Return result
            End If

            For Each pair In overlay.Slots
                Dim thenStamp = 0
                baseline.TryGetValue(pair.Key, thenStamp)
                Dim nowStamp = 0
                _writes.TryGetValue(pair.Key, nowStamp)
                If nowStamp = thenStamp Then
                    result.Slots(pair.Key) = pair.Value
                End If
            Next

            If overlay.Members IsNot Nothing Then
                For Each pair In overlay.Members
                    result.Members(pair.Key) = pair.Value
                Next
            End If

            Return result
        End Function

        Private Shared Function ApplyBranchDelta(base As FlowSnapshot, branch As FlowSnapshot, other As FlowSnapshot) As FlowSnapshot
            Dim result = CloneSnapshot(base)
            If branch Is Nothing OrElse Not branch.Reachable OrElse Not result.Reachable Then
                Return result
            End If

            For Each pair In branch.Slots
                Dim otherState As FlowNullability
                Dim differs = other Is Nothing OrElse Not other.Reachable OrElse Not other.Slots.TryGetValue(pair.Key, otherState) OrElse otherState <> pair.Value
                If differs Then
                    result.Slots(pair.Key) = pair.Value
                End If
            Next

            If branch.Members IsNot Nothing Then
                For Each pair In branch.Members
                    Dim otherState As FlowNullability
                    Dim differs = other Is Nothing OrElse Not other.Reachable OrElse other.Members Is Nothing OrElse Not other.Members.TryGetValue(pair.Key, otherState) OrElse otherState <> pair.Value
                    If differs Then
                        result.Members(pair.Key) = pair.Value
                    End If
                Next
            End If

            Return result
        End Function

        Private Shared Function DirectArgumentSlot(argument As BoundExpression) As Symbol
            Dim current = argument
            If current IsNot Nothing AndAlso current.Kind = BoundKind.ByRefArgumentWithCopyBack Then
                current = DirectCast(current, BoundByRefArgumentWithCopyBack).OriginalArgument
            End If

            Return TrackedSymbol(current)
        End Function

        Private Shared Function ArgumentValue(argument As BoundExpression) As BoundExpression
            If argument IsNot Nothing AndAlso argument.Kind = BoundKind.ByRefArgumentWithCopyBack Then
                Return DirectCast(argument, BoundByRefArgumentWithCopyBack).OriginalArgument
            End If

            Return argument
        End Function

        Private Sub AfterInvocation()
            If Not _reachable OrElse _captured.Count = 0 Then
                Return
            End If

            For Each symbol In _captured
                If IsTrackedReference(symbol) Then
                    _state(symbol) = FlowNullability.MaybeNull
                    NoteWrite(symbol)
                End If
            Next
        End Sub

        Private Sub AssumeCapturedMayBeNull()
            For Each symbol In _captured
                If IsTrackedReference(symbol) AndAlso symbol.ContainingSymbol Is _method Then
                    _state(symbol) = FlowNullability.MaybeNull
                End If
            Next
        End Sub

        Private Sub NoteCaptured(node As BoundNode)
            If node Is Nothing Then
                Return
            End If

            Dim walker As New CaptureWalker(_method, _captured)
            walker.Visit(node)
        End Sub

        Private Sub ApplyFacts(expr As BoundExpression, sense As Boolean, baseline As Dictionary(Of Symbol, Integer))
            expr = Unwrap(expr)
            If expr Is Nothing Then
                Return
            End If

            Dim unary = TryCast(expr, BoundUnaryOperator)
            If unary IsNot Nothing AndAlso IsBuiltInNot(unary) Then
                ApplyFacts(unary.Operand, Not sense, baseline)
                Return
            End If

            Dim binary = TryCast(expr, BoundBinaryOperator)
            If binary IsNot Nothing Then
                Dim kind = binary.OperatorKind
                If (kind And (BinaryOperatorKind.Lifted Or BinaryOperatorKind.UserDefined)) <> 0 Then
                    Return
                End If

                Dim op = kind And BinaryOperatorKind.OpMask
                If op = BinaryOperatorKind.And OrElse op = BinaryOperatorKind.AndAlso Then
                    If sense Then
                        ApplyFacts(binary.Left, True, baseline)
                        ApplyFacts(binary.Right, True, baseline)
                    End If

                    Return
                End If

                If op = BinaryOperatorKind.Or OrElse op = BinaryOperatorKind.OrElse Then
                    If Not sense Then
                        ApplyFacts(binary.Left, False, baseline)
                        ApplyFacts(binary.Right, False, baseline)
                    End If

                    Return
                End If

                Dim tested As Symbol = Nothing
                Dim trueWhenNull = False
                Dim memberTest As MemberSlot = Nothing
                If TryGetNullTest(binary, tested, trueWhenNull) Then
                    LearnIfStable(tested, If(sense, trueWhenNull, Not trueWhenNull), baseline)
                ElseIf TryGetMemberNullTest(binary, memberTest, trueWhenNull) Then
                    LearnMemberIfStable(memberTest, If(sense, trueWhenNull, Not trueWhenNull), baseline)
                End If

                Return
            End If

            Dim typeOfNode = TryCast(expr, BoundTypeOf)
            If typeOfNode IsNot Nothing AndAlso sense <> typeOfNode.IsTypeOfIsNotExpression Then
                LearnIfStable(TrackedSymbol(typeOfNode.Operand), isNull:=False, baseline)
            End If
        End Sub

        Private Sub LearnIfStable(symbol As Symbol, isNull As Boolean, baseline As Dictionary(Of Symbol, Integer))
            If symbol IsNot Nothing AndAlso baseline IsNot Nothing Then
                Dim thenStamp = 0
                baseline.TryGetValue(symbol, thenStamp)
                Dim nowStamp = 0
                _writes.TryGetValue(symbol, nowStamp)
                If nowStamp <> thenStamp Then
                    Return
                End If
            End If

            Learn(symbol, isNull)
        End Sub

        Private Sub Learn(symbol As Symbol, isNull As Boolean)
            If symbol Is Nothing OrElse Not IsTrackedReference(symbol) Then
                Return
            End If

            _state(symbol) = If(isNull, FlowNullability.MaybeNull, FlowNullability.NotNull)
            Dim parameter = TryCast(symbol, ParameterSymbol)
            If parameter IsNot Nothing AndAlso Not _writes.ContainsKey(parameter) Then
                ' A later assignment must not erase whether the original argument was null.
                _original(parameter) = If(isNull, FlowNullability.Unknown, FlowNullability.NotNull)
            End If
        End Sub

        Private Sub Assign(target As Symbol, value As FlowNullability, syntaxExpr As BoundExpression)
            If target Is Nothing OrElse Not IsTrackedReference(target) Then
                Return
            End If

            Dim effective = value
            If effective = FlowNullability.Unknown AndAlso AnnotationOf(target) = NullableAnnotation.Annotated Then
                effective = FlowNullability.MaybeNull
            End If

            If effective = FlowNullability.MaybeNull AndAlso AnnotationOf(target) = NullableAnnotation.NotAnnotated Then
                Warn(ERRID.WRN_PossibleNullAssignment, syntaxExpr.Syntax, target.Name)
            End If

            _state(target) = effective
            NoteWrite(target)
            UpdateCarrier(target, TrackedSymbol(syntaxExpr))
        End Sub

        Private Function StateOf(symbol As Symbol) As FlowNullability
            If symbol Is Nothing OrElse Not IsTrackedReference(symbol) Then
                Return FlowNullability.NotNull
            End If

            If HandlerTaints(symbol) Then
                Return FlowNullability.MaybeNull
            End If

            Dim state As FlowNullability
            If _state.TryGetValue(symbol, state) Then
                Return state
            End If

            Return InitialNullability(symbol)
        End Function

        Private Function InitialNullability(symbol As Symbol) As FlowNullability
            Dim parameter = TryCast(symbol, ParameterSymbol)
            If parameter IsNot Nothing Then
                Dim annotations = parameter.FlowAnalysisAnnotations
                ' AllowNull is the entry state when both input attributes are present.
                If HasContract(annotations, FlowAnalysisAnnotations.AllowNull) Then
                    Return FlowNullability.MaybeNull
                End If

                If HasContract(annotations, FlowAnalysisAnnotations.DisallowNull) Then
                    Return FlowNullability.NotNull
                End If
            End If

            Return FromAnnotation(AnnotationOf(symbol))
        End Function

        Private Shared Function FromAnnotation(annotation As NullableAnnotation) As FlowNullability
            Select Case annotation
                Case NullableAnnotation.Annotated
                    Return FlowNullability.MaybeNull
                Case NullableAnnotation.NotAnnotated
                    Return FlowNullability.NotNull
                Case Else
                    Return FlowNullability.Unknown
            End Select
        End Function

        Private Shared Function CallResult(method As MethodSymbol, dependentNotNull As Boolean) As FlowNullability
            If method Is Nothing Then
                Return FlowNullability.Unknown
            End If

            If method.ReturnType IsNot Nothing AndAlso Not method.ReturnType.IsReferenceType Then
                Return FlowNullability.NotNull
            End If

            If dependentNotNull Then
                Return FlowNullability.NotNull
            End If

            Dim annotations = method.ReturnTypeFlowAnalysisAnnotations
            If HasContract(annotations, FlowAnalysisAnnotations.NotNull) Then
                Return FlowNullability.NotNull
            End If

            If HasContract(annotations, FlowAnalysisAnnotations.MaybeNull) Then
                Return FlowNullability.MaybeNull
            End If

            Return FromAnnotation(AnnotationOf(method))
        End Function

        Private Function ReturnDisallowsNull() As Boolean
            Return DisallowsNull(AnnotationOf(_returnMethod) = NullableAnnotation.NotAnnotated, _returnMethod.ReturnTypeFlowAnalysisAnnotations, outputContract:=True)
        End Function

        Private Function ArgumentDisallowsNull(parameter As ParameterSymbol) As Boolean
            Return DisallowsNull(AnnotationOf(parameter) = NullableAnnotation.NotAnnotated, parameter.FlowAnalysisAnnotations, outputContract:=False)
        End Function

        Private Shared Function DisallowsNull(declaredNotNull As Boolean, annotations As FlowAnalysisAnnotations, outputContract As Boolean) As Boolean
            Dim allow = If(outputContract, FlowAnalysisAnnotations.MaybeNull, FlowAnalysisAnnotations.AllowNull)
            Dim disallow = If(outputContract, FlowAnalysisAnnotations.NotNull, FlowAnalysisAnnotations.DisallowNull)
            If HasContract(annotations, allow) AndAlso Not HasContract(annotations, disallow) Then
                Return False
            End If

            If HasContract(annotations, disallow) Then
                Return True
            End If

            Return declaredNotNull
        End Function

        Private Shared Function HasContract(annotations As FlowAnalysisAnnotations, contract As FlowAnalysisAnnotations) As Boolean
            Return (annotations And contract) = contract
        End Function

        Private Shared Function IsTrackedReference(symbol As Symbol) As Boolean
            Dim local = TryCast(symbol, LocalSymbol)
            If local IsNot Nothing Then
                Return Not local.IsConst AndAlso local.Type IsNot Nothing AndAlso local.Type.IsReferenceType
            End If

            Dim parameter = TryCast(symbol, ParameterSymbol)
            If parameter IsNot Nothing Then
                Return parameter.Type IsNot Nothing AndAlso parameter.Type.IsReferenceType
            End If

            Return False
        End Function

        Private Shared Function TrackedSymbol(expr As BoundExpression) As Symbol
            Dim current = expr
            While current IsNot Nothing
                Select Case current.Kind
                    Case BoundKind.Local
                        Return DirectCast(current, BoundLocal).LocalSymbol
                    Case BoundKind.Parameter
                        Return DirectCast(current, BoundParameter).ParameterSymbol
                    Case BoundKind.Parenthesized
                        current = DirectCast(current, BoundParenthesized).Expression
                    Case BoundKind.Conversion, BoundKind.DirectCast
                        current = DirectCast(current, BoundConversionOrCast).Operand
                    Case Else
                        Return Nothing
                End Select
            End While

            Return Nothing
        End Function

        Private Shared Function AnnotationOf(symbol As Symbol) As NullableAnnotation
            Dim local = TryCast(symbol, ILocalSymbol)
            If local IsNot Nothing Then
                Return local.NullableAnnotation
            End If

            Dim parameter = TryCast(symbol, IParameterSymbol)
            If parameter IsNot Nothing Then
                Return parameter.NullableAnnotation
            End If

            Dim method = TryCast(symbol, IMethodSymbol)
            If method IsNot Nothing Then
                Return method.ReturnNullableAnnotation
            End If

            Return NullableAnnotation.None
        End Function

        Private Shared Function TryGetNullTest(condition As BoundExpression, ByRef symbol As Symbol, ByRef trueWhenNull As Boolean) As Boolean
            Dim binary = TryCast(Unwrap(condition), BoundBinaryOperator)
            If binary Is Nothing Then
                Return False
            End If

            Dim kind = binary.OperatorKind
            If (kind And (BinaryOperatorKind.Lifted Or BinaryOperatorKind.UserDefined)) <> 0 Then
                Return False
            End If

            Dim op = kind And BinaryOperatorKind.OpMask
            If op <> BinaryOperatorKind.Is AndAlso op <> BinaryOperatorKind.IsNot Then
                Return False
            End If

            Dim tested As Symbol = Nothing
            If IsNothing(binary.Right) Then
                tested = TrackedSymbol(binary.Left)
            ElseIf IsNothing(binary.Left) Then
                tested = TrackedSymbol(binary.Right)
            End If

            If tested Is Nothing OrElse Not IsTrackedReference(tested) Then
                Return False
            End If

            symbol = tested
            trueWhenNull = op = BinaryOperatorKind.Is
            Return True
        End Function

        Private Shared Function StripFlow(expr As BoundExpression) As BoundExpression
            Dim current = Unwrap(expr)
            While current IsNot Nothing
                Select Case current.Kind
                    Case BoundKind.Conversion, BoundKind.DirectCast, BoundKind.TryCast
                        current = Unwrap(DirectCast(current, BoundConversionOrCast).Operand)
                    Case Else
                        Return current
                End Select
            End While

            Return current
        End Function

        Private Shared Function CopyStates(source As Dictionary(Of Symbol, FlowNullability)) As Dictionary(Of Symbol, FlowNullability)
            If source Is Nothing Then
                Return New Dictionary(Of Symbol, FlowNullability)()
            End If

            Return New Dictionary(Of Symbol, FlowNullability)(source)
        End Function

        Private Shared Function CopyCarriers(source As Dictionary(Of Symbol, Symbol)) As Dictionary(Of Symbol, Symbol)
            If source Is Nothing Then
                Return New Dictionary(Of Symbol, Symbol)()
            End If

            Return New Dictionary(Of Symbol, Symbol)(source)
        End Function

        Private Shared Function CopyStores(source As Dictionary(Of MemberSlot, Symbol)) As Dictionary(Of MemberSlot, Symbol)
            If source Is Nothing Then
                Return New Dictionary(Of MemberSlot, Symbol)()
            End If

            Return New Dictionary(Of MemberSlot, Symbol)(source)
        End Function

        Private Shared Function StoreCount(snapshot As FlowSnapshot) As Integer
            If snapshot Is Nothing OrElse snapshot.Stores Is Nothing Then
                Return 0
            End If

            Return snapshot.Stores.Count
        End Function

        Private Shared Function MergeStores(left As Dictionary(Of MemberSlot, Symbol), right As Dictionary(Of MemberSlot, Symbol), members As Dictionary(Of MemberSlot, FlowNullability)) As Dictionary(Of MemberSlot, Symbol)
            Dim result As New Dictionary(Of MemberSlot, Symbol)()
            Dim uncertain As New HashSet(Of Symbol)()
            Dim keys As New HashSet(Of MemberSlot)()
            If left IsNot Nothing Then
                For Each key In left.Keys
                    keys.Add(key)
                Next
            End If

            If right IsNot Nothing Then
                For Each key In right.Keys
                    keys.Add(key)
                Next
            End If

            For Each key In keys
                Dim leftSymbol As Symbol = Nothing
                Dim rightSymbol As Symbol = Nothing
                Dim hasLeft = left IsNot Nothing AndAlso left.TryGetValue(key, leftSymbol)
                Dim hasRight = right IsNot Nothing AndAlso right.TryGetValue(key, rightSymbol)
                If hasLeft AndAlso hasRight AndAlso leftSymbol IsNot Nothing AndAlso leftSymbol.Equals(rightSymbol) Then
                    result(key) = leftSymbol
                Else
                    If hasLeft AndAlso leftSymbol IsNot Nothing Then
                        uncertain.Add(leftSymbol)
                    End If

                    If hasRight AndAlso rightSymbol IsNot Nothing Then
                        uncertain.Add(rightSymbol)
                    End If
                End If
            Next

            If members IsNot Nothing AndAlso uncertain.Count > 0 Then
                Dim memberKeys = members.Keys.ToArray()
                For Each member In memberKeys
                    If member.Receiver IsNot Nothing AndAlso uncertain.Contains(member.Receiver) Then
                        members.Remove(member)
                    End If
                Next
            End If

            Return result
        End Function

        Private Shared Function MergeOriginal(left As Dictionary(Of Symbol, FlowNullability), right As Dictionary(Of Symbol, FlowNullability)) As Dictionary(Of Symbol, FlowNullability)
            Dim result As New Dictionary(Of Symbol, FlowNullability)()
            If left IsNot Nothing Then
                For Each pair In left
                    Dim other As FlowNullability
                    If right IsNot Nothing AndAlso right.TryGetValue(pair.Key, other) Then
                        result(pair.Key) = If(pair.Value = other, pair.Value, FlowNullability.MaybeNull)
                    Else
                        result(pair.Key) = FlowNullability.MaybeNull
                    End If
                Next
            End If

            If right IsNot Nothing Then
                For Each pair In right
                    If Not result.ContainsKey(pair.Key) Then
                        result(pair.Key) = FlowNullability.MaybeNull
                    End If
                Next
            End If

            Return result
        End Function

        Private Shared Function MergeCarriers(left As Dictionary(Of Symbol, Symbol), right As Dictionary(Of Symbol, Symbol)) As Dictionary(Of Symbol, Symbol)
            Dim result As New Dictionary(Of Symbol, Symbol)()
            If left Is Nothing OrElse right Is Nothing Then
                Return result
            End If

            For Each pair In left
                Dim other As Symbol = Nothing
                If right.TryGetValue(pair.Key, other) AndAlso other IsNot Nothing AndAlso other.Equals(pair.Value) Then
                    result(pair.Key) = pair.Value
                End If
            Next

            Return result
        End Function

        Private Sub UpdateCarrier(target As Symbol, source As Symbol)
            If target Is Nothing Then
                Return
            End If

            Dim carried As Symbol = Nothing
            Dim parameter = TryCast(source, ParameterSymbol)
            If parameter IsNot Nothing AndAlso Not _writes.ContainsKey(parameter) Then
                _carriers(target) = parameter
            ElseIf source IsNot Nothing AndAlso _carriers.TryGetValue(source, carried) Then
                _carriers(target) = carried
            Else
                _carriers.Remove(target)
            End If
        End Sub

        Private Function PreservedFunctionValue() As HashSet(Of Symbol)
            Dim result As New HashSet(Of Symbol)()
            For Each pair In _carriers
                Dim local = TryCast(pair.Key, LocalSymbol)
                If local IsNot Nothing AndAlso local.IsFunctionValue AndAlso pair.Value IsNot Nothing Then
                    result.Add(pair.Value)
                End If
            Next

            Return result
        End Function

        Private Function UnwrittenParameters() As HashSet(Of Symbol)
            Dim result As New HashSet(Of Symbol)()
            If _method Is Nothing Then
                Return result
            End If

            For Each parameter In _method.Parameters
                If Not parameter.IsMe AndAlso Not _writes.ContainsKey(parameter) Then
                    result.Add(parameter)
                End If
            Next

            Return result
        End Function

        Private Function PreservedBy(expr As BoundExpression) As HashSet(Of Symbol)
            Dim result As New HashSet(Of Symbol)()
            If expr Is Nothing Then
                Return result
            End If

            AddPreservedSymbol(result, TrackedSymbol(expr))
            Dim conditional = TryCast(Unwrap(expr), BoundBinaryConditionalExpression)
            If conditional IsNot Nothing Then
                ' If(left, right) returns the first non-null operand, so each original input remains a valid result.
                AddPreservedSymbol(result, TrackedSymbol(conditional.TestExpression))
                AddPreservedSymbol(result, TrackedSymbol(conditional.ElseExpression))
            End If

            Dim invocation = TryCast(Unwrap(expr), BoundCall)
            If invocation Is Nothing OrElse invocation.Method Is Nothing OrElse SameMethod(invocation.Method, _method) Then
                Return result
            End If

            If ObservedProof(invocation.Method) IsNot Nothing OrElse invocation.Method.ReturnNotNullIfParameterNotNull.IsEmpty Then
                Return result
            End If

            For index = 0 To invocation.Arguments.Length - 1
                If index >= invocation.Method.ParameterCount Then
                    Exit For
                End If

                Dim parameter = invocation.Method.Parameters(index)
                If parameter IsNot Nothing AndAlso NamesMatch(invocation.Method.ReturnNotNullIfParameterNotNull, parameter.Name) Then
                    AddPreservedSymbol(result, TrackedSymbol(invocation.Arguments(index)))
                End If
            Next

            Return result
        End Function

        Private Sub AddPreservedSymbol(result As HashSet(Of Symbol), symbol As Symbol)
            Dim parameter = TryCast(symbol, ParameterSymbol)
            If parameter IsNot Nothing AndAlso Not _writes.ContainsKey(parameter) Then
                result.Add(parameter)
                Return
            End If

            Dim carried As Symbol = Nothing
            If symbol IsNot Nothing AndAlso _carriers.TryGetValue(symbol, carried) AndAlso carried IsNot Nothing Then
                result.Add(carried)
            End If
        End Sub

        Private Shared Function OriginalObligates(wayOut As NormalExit, input As Symbol) As Boolean
            Dim state As FlowNullability
            If wayOut.Snapshot IsNot Nothing AndAlso wayOut.Snapshot.Original IsNot Nothing AndAlso wayOut.Snapshot.Original.TryGetValue(input, state) Then
                Return state <> FlowNullability.Unknown
            End If

            Return True
        End Function

        Private Shared Function OutputPreserves(wayOut As NormalExit, output As Symbol, input As Symbol) As Boolean
            If wayOut.Unwritten IsNot Nothing AndAlso wayOut.Unwritten.Contains(output) AndAlso output.Equals(input) Then
                Return True
            End If

            Dim carried As Symbol = Nothing
            Return wayOut.Snapshot IsNot Nothing AndAlso wayOut.Snapshot.Carriers IsNot Nothing AndAlso wayOut.Snapshot.Carriers.TryGetValue(output, carried) AndAlso carried IsNot Nothing AndAlso carried.Equals(input)
        End Function

        ''' <summary>
        ''' A recursive component's proof replaces the declared contract only for another member of that component.
        ''' </summary>
        Private Function ParticipatesInCycle(observed As BodyProof) As Boolean
            If _method Is Nothing OrElse observed Is Nothing OrElse observed.Component Is Nothing Then
                Return False
            End If

            Return observed.Component.Members.Contains(_method.OriginalDefinition)
        End Function

        Private Function HandlerTaints(symbol As Symbol) As Boolean
            If symbol Is Nothing Then
                Return False
            End If

            If _handlerNulls.Contains(symbol) Then
                Return True
            End If

            Dim local = TryCast(symbol, LocalSymbol)
            Return local IsNot Nothing AndAlso local.Name IsNot Nothing AndAlso _handlerNullNames.Contains(local.Name)
        End Function

        Private Function HandlerResumes() As Boolean
            Return _activeHandler IsNot Nothing AndAlso _handlersWithResume.Contains(_activeHandler)
        End Function

        Private Sub NoteHandlerTarget(symbol As Symbol)
            If symbol Is Nothing Then
                Return
            End If

            _handlerNulls.Add(symbol)
            Dim local = TryCast(symbol, LocalSymbol)
            If local IsNot Nothing AndAlso local.Name IsNot Nothing Then
                _handlerNullNames.Add(local.Name)
            End If
        End Sub

        Private Function HandlerMutates(symbol As Symbol) As Boolean
            If symbol Is Nothing OrElse _handlerMutated.Count = 0 Then
                Return False
            End If

            If _handlerMutated.Contains(symbol) Then
                Return True
            End If

            Dim root = AliasRoot(symbol)
            Return root IsNot Nothing AndAlso _handlerMutated.Contains(root)
        End Function

        Private Sub CollectHandlerNulls(body As BoundBlock)
            If body Is Nothing Then
                Return
            End If

            _handlerNulls.Clear()
            _handlerNullNames.Clear()
            _handlerMutated.Clear()
            _handlersWithResume.Clear()
            Dim collector As New HandlerNullCollector()
            collector.Visit(body)
            collector.Finish()
            If collector.HandlerLabels.Count = 0 Then
                Return
            End If

            For Each symbol In collector.AssignedNulls
                NoteHandlerTarget(symbol)
            Next

            For Each label In collector.HandlerLabels
                Dim symbols As HashSet(Of Symbol) = Nothing
                If collector.NullsByLabel.TryGetValue(label, symbols) Then
                    For Each symbol In symbols
                        NoteHandlerTarget(symbol)
                    Next
                End If

                Dim mutated As HashSet(Of Symbol) = Nothing
                If collector.MutatedByLabel.TryGetValue(label, mutated) Then
                    For Each symbol In mutated
                        _handlerMutated.Add(symbol)
                    Next
                End If

                If collector.SawResume OrElse collector.ResumeLabels.Contains(label) Then
                    _handlersWithResume.Add(label)
                End If
            Next

            If body.Syntax IsNot Nothing Then
                Dim syntaxText = body.Syntax.ToString()
                For Each local In LocalsIn(body)
                    If local Is Nothing OrElse local.Name Is Nothing Then
                        Continue For
                    End If

                    If syntaxText.IndexOf(local.Name & " = Nothing", StringComparison.OrdinalIgnoreCase) >= 0 Then
                        _handlerNulls.Add(local)
                        _handlerNullNames.Add(local.Name)
                    End If
                Next
            End If
        End Sub

        Private Shared Function LocalsIn(node As BoundNode) As List(Of LocalSymbol)
            Dim locals As New List(Of LocalSymbol)()
            CollectLocals(node, locals)
            Return locals
        End Function

        Private Shared Sub CollectLocals(node As BoundNode, locals As List(Of LocalSymbol))
            Dim block = TryCast(node, BoundBlock)
            If block IsNot Nothing Then
                For Each local In block.Locals
                    locals.Add(local)
                Next

                For Each statement In block.Statements
                    CollectLocals(statement, locals)
                Next

                Return
            End If

            Dim handler = TryCast(node, BoundUnstructuredExceptionHandlingStatement)
            If handler IsNot Nothing Then
                CollectLocals(handler.Body, locals)
            End If
        End Sub

        Private NotInheritable Class HandlerNullCollector
            Inherits BoundTreeWalkerWithStackGuard

            Friend ReadOnly HandlerLabels As New HashSet(Of LabelSymbol)()
            Friend ReadOnly NullsByLabel As New Dictionary(Of LabelSymbol, HashSet(Of Symbol))()
            Friend ReadOnly ResumeLabels As New HashSet(Of LabelSymbol)()
            Friend ReadOnly AssignedNulls As New HashSet(Of Symbol)()
            Friend ReadOnly MutatedByLabel As New Dictionary(Of LabelSymbol, HashSet(Of Symbol))()
            Friend SawResume As Boolean
            Private _label As LabelSymbol
            Private _region As HashSet(Of Symbol)
            Private _mutated As HashSet(Of Symbol)
            Private _regionHasResume As Boolean

            Public Overrides Function VisitLabelStatement(node As BoundLabelStatement) As BoundNode
                FinishRegion()
                _label = node.Label
                _region = New HashSet(Of Symbol)()
                _mutated = New HashSet(Of Symbol)()
                _regionHasResume = False
                Return Nothing
            End Function

            Public Overrides Function VisitOnErrorStatement(node As BoundOnErrorStatement) As BoundNode
                If node.OnErrorKind = OnErrorStatementKind.GoToLabel AndAlso node.LabelOpt IsNot Nothing Then
                    HandlerLabels.Add(node.LabelOpt)
                End If

                Return Nothing
            End Function

            Public Overrides Function VisitResumeStatement(node As BoundResumeStatement) As BoundNode
                _regionHasResume = True
                SawResume = True
                Return Nothing
            End Function

            Public Overrides Function VisitAssignmentOperator(node As BoundAssignmentOperator) As BoundNode
                Dim nullableWrite = AssignedNothing(node.Right) OrElse (_region IsNot Nothing AndAlso Not ProvenNonNull(node.Right))
                If nullableWrite Then
                    Dim symbol = TrackedSymbol(node.Left)
                    If symbol Is Nothing Then
                        symbol = AssignedSymbol(node.Left)
                    End If

                    If symbol IsNot Nothing Then
                        AssignedNulls.Add(symbol)
                        If _region IsNot Nothing Then
                            _region.Add(symbol)
                        End If
                    End If

                    Dim receiver = AssignedSymbol(ReceiverOf(node.Left))
                    If receiver IsNot Nothing AndAlso _mutated IsNot Nothing Then
                        _mutated.Add(receiver)
                    End If
                End If

                Return MyBase.VisitAssignmentOperator(node)
            End Function

            Public Overrides Function VisitCall(node As BoundCall) As BoundNode
                If _region IsNot Nothing AndAlso _mutated IsNot Nothing Then
                    Dim receiver = AssignedSymbol(node.ReceiverOpt)
                    If receiver Is Nothing Then
                        receiver = TrackedSymbol(node.ReceiverOpt)
                    End If

                    If receiver IsNot Nothing Then
                        _mutated.Add(receiver)
                    End If

                    If Not node.Arguments.IsDefault AndAlso node.Method IsNot Nothing Then
                        For index = 0 To node.Arguments.Length - 1
                            Dim argument = UnwrapArgument(node.Arguments(index))
                            Dim symbol = AssignedSymbol(argument)
                            If symbol Is Nothing Then
                                symbol = TrackedSymbol(argument)
                            End If

                            If symbol Is Nothing Then
                                Continue For
                            End If

                            If index < node.Method.ParameterCount AndAlso node.Method.Parameters(index).IsByRef Then
                                AssignedNulls.Add(symbol)
                                _region.Add(symbol)
                            Else
                                _mutated.Add(symbol)
                            End If
                        Next
                    End If
                End If

                Return MyBase.VisitCall(node)
            End Function

            Friend Sub Finish()
                FinishRegion()
            End Sub

            Private Sub FinishRegion()
                If _label Is Nothing OrElse _region Is Nothing Then
                    Return
                End If

                NullsByLabel(_label) = _region
                MutatedByLabel(_label) = If(_mutated, New HashSet(Of Symbol)())
                If _regionHasResume Then
                    ResumeLabels.Add(_label)
                End If

                _label = Nothing
                _region = Nothing
                _mutated = Nothing
            End Sub

            Private Shared Function ReceiverOf(expr As BoundExpression) As BoundExpression
                Dim field = TryCast(expr, BoundFieldAccess)
                If field IsNot Nothing Then
                    Return field.ReceiverOpt
                End If

                Dim [property] = TryCast(expr, BoundPropertyAccess)
                If [property] IsNot Nothing Then
                    Return [property].ReceiverOpt
                End If

                Return Nothing
            End Function

            Private Shared Function UnwrapArgument(expr As BoundExpression) As BoundExpression
                Dim copyBack = TryCast(expr, BoundByRefArgumentWithCopyBack)
                If copyBack IsNot Nothing Then
                    Return copyBack.OriginalArgument
                End If

                Return expr
            End Function

            Private Shared Function ProvenNonNull(expr As BoundExpression) As Boolean
                Dim current = expr
                While current IsNot Nothing
                    Select Case current.Kind
                        Case BoundKind.Parenthesized
                            current = DirectCast(current, BoundParenthesized).Expression
                        Case BoundKind.Conversion, BoundKind.DirectCast
                            current = DirectCast(current, BoundConversionOrCast).Operand
                        Case BoundKind.Literal
                            Return current.ConstantValueOpt Is Nothing OrElse Not current.ConstantValueOpt.IsNothing
                        Case BoundKind.ObjectCreationExpression
                            Return True
                        Case BoundKind.MeReference, BoundKind.MyClassReference, BoundKind.MyBaseReference
                            Return True
                        Case BoundKind.Local
                            Return DirectCast(DirectCast(current, BoundLocal).LocalSymbol, ILocalSymbol).NullableAnnotation = NullableAnnotation.NotAnnotated
                        Case BoundKind.Parameter
                            Return DirectCast(DirectCast(current, BoundParameter).ParameterSymbol, IParameterSymbol).NullableAnnotation = NullableAnnotation.NotAnnotated
                        Case Else
                            Return False
                    End Select
                End While

                Return False
            End Function

            Private Shared Function AssignedSymbol(expr As BoundExpression) As Symbol
                Dim current = expr
                While current IsNot Nothing
                    Select Case current.Kind
                        Case BoundKind.Local
                            Return DirectCast(current, BoundLocal).LocalSymbol
                        Case BoundKind.Parameter
                            Return DirectCast(current, BoundParameter).ParameterSymbol
                        Case BoundKind.FieldAccess
                            Return DirectCast(current, BoundFieldAccess).FieldSymbol
                        Case BoundKind.PropertyAccess
                            Return DirectCast(current, BoundPropertyAccess).PropertySymbol
                        Case BoundKind.Parenthesized
                            current = DirectCast(current, BoundParenthesized).Expression
                        Case BoundKind.Conversion, BoundKind.DirectCast
                            current = DirectCast(current, BoundConversionOrCast).Operand
                        Case Else
                            Return Nothing
                    End Select
                End While

                Return Nothing
            End Function

            Private Shared Function AssignedNothing(expr As BoundExpression) As Boolean
                If expr Is Nothing Then
                    Return False
                End If

                If expr.IsStrictNothingLiteral() Then
                    Return True
                End If

                If expr.ConstantValueOpt IsNot Nothing AndAlso expr.ConstantValueOpt.IsNothing Then
                    Return True
                End If

                Dim literal = TryCast(expr, BoundLiteral)
                If literal IsNot Nothing AndAlso literal.Value.IsNothing Then
                    Return True
                End If

                If expr.Syntax IsNot Nothing AndAlso expr.Syntax.ToString().IndexOf("Nothing", StringComparison.OrdinalIgnoreCase) >= 0 Then
                    Return True
                End If

                Dim converted = TryCast(expr, BoundConversionOrCast)
                If converted IsNot Nothing Then
                    Return AssignedNothing(converted.Operand)
                End If

                Dim parenthesized = TryCast(expr, BoundParenthesized)
                If parenthesized IsNot Nothing Then
                    Return AssignedNothing(parenthesized.Expression)
                End If

                Return False
            End Function
        End Class

        Private Function ObservedProof(method As MethodSymbol) As BodyProof
            If method Is Nothing OrElse SameMethod(method, _method) Then
                Return Nothing
            End If

            Dim proof = ReadBodyProof(method)
            If proof Is Nothing OrElse Not proof.ReachesCycle Then
                Return Nothing
            End If

            _sawCycle = True
            Return proof
        End Function

        ''' <summary>
        ''' The completed proof of <paramref name="method"/>, computed by <see cref="ProofScheduler"/> when no analysis
        ''' has published it yet. During a component evaluation, a member of the part being evaluated reads its current
        ''' approximation and a method whose proof is incomplete reads the proof that claims nothing.
        ''' </summary>
        Private Function ReadBodyProof(method As MethodSymbol) As BodyProof
            If method Is Nothing OrElse method.DeclaringCompilation Is Nothing OrElse Not TypeOf method.OriginalDefinition Is SourceMethodSymbol Then
                Return Nothing
            End If

            ' X-1: the proof of a partial method is the proof of its executable implementation part. A partial method
            ' without an implementation has no executable body (its calls are removed), so it proves nothing.
            Dim key = ExecutableMethod(method.OriginalDefinition)
            If key Is Nothing Then
                Return Nothing
            End If

            Dim compilation = key.DeclaringCompilation
            Dim active = s_activeEvaluation
            While active IsNot Nothing
                If active.Compilation Is compilation Then
                    Dim current = active.TryRead(key)
                    If current IsNot Nothing Then
                        Return current
                    End If
                End If

                active = active.Outer
            End While

            Dim stored = Facts.GetOrCreateValue(compilation)
            Dim cached As BodyProof = Nothing
            SyncLock stored
                If stored.BodyProofs.TryGetValue(key, cached) Then
                    Return cached
                End If
            End SyncLock

            Return ProofScheduler.Compute(key, stored, _project, _cancellationToken)
        End Function

        Private Sub PublishBodyProof()
            If Not _bodyProof OrElse _method Is Nothing OrElse _method.DeclaringCompilation Is Nothing Then
                Return
            End If

            ' The scheduler that runs this walker publishes the proof once its component has converged.
            _proofResult = New BodyProof With {
                .NoNormalExit = _normalExits.Count = 0,
                .ReturnNotNull = ExitsProveReturnNotNull(),
                .ReachesCycle = _sawCycle,
                .NotNullParameters = ParametersProvenNotNull()
            }
        End Sub

        Private Function ExitsProveReturnNotNull() As Boolean
            Dim sawReturn = False
            For Each wayOut In _normalExits
                If Not wayOut.HasReturn Then
                    Continue For
                End If

                sawReturn = True
                If wayOut.ReturnState <> FlowNullability.NotNull Then
                    Return False
                End If
            Next

            Return sawReturn
        End Function

        Private Function ParametersProvenNotNull() As HashSet(Of Integer)
            Dim result As New HashSet(Of Integer)()
            If _method Is Nothing OrElse _normalExits.Count = 0 Then
                Return result
            End If

            For Each parameter In _method.Parameters
                If parameter.IsMe OrElse Not parameter.IsByRef OrElse Not IsTrackedReference(parameter) Then
                    Continue For
                End If

                Dim proven = True
                For Each wayOut In _normalExits
                    If SnapshotState(wayOut.Snapshot, parameter) <> FlowNullability.NotNull Then
                        proven = False
                        Exit For
                    End If
                Next

                If proven Then
                    result.Add(parameter.Ordinal)
                End If
            Next

            Return result
        End Function

        Private Shared Function Unwrap(expr As BoundExpression) As BoundExpression
            Dim current = expr
            While current IsNot Nothing AndAlso current.Kind = BoundKind.Parenthesized
                current = DirectCast(current, BoundParenthesized).Expression
            End While

            Return current
        End Function

        Private Shared Function IsNothing(expr As BoundExpression) As Boolean
            Return expr IsNot Nothing AndAlso expr.ConstantValueOpt IsNot Nothing AndAlso expr.ConstantValueOpt.IsNothing
        End Function

        Private Shared Function IsBuiltInNot(node As BoundUnaryOperator) As Boolean
            Dim kind = node.OperatorKind
            If (kind And (UnaryOperatorKind.UserDefined Or UnaryOperatorKind.Lifted)) <> 0 Then
                Return False
            End If

            Return (kind And UnaryOperatorKind.IntrinsicOpMask) = UnaryOperatorKind.Not
        End Function

        Private Sub Warn(code As ERRID, syntax As SyntaxNode, ParamArray args As Object())
            If Not _reachable OrElse _summaryOnly OrElse _captureOnly OrElse syntax Is Nothing OrElse Not WarningsEnabled(syntax) Then
                Return
            End If

            Dim location = syntax.GetLocation()
            Dim key = CInt(code).ToString(CultureInfo.InvariantCulture) & ":" & location.SourceSpan.Start.ToString(CultureInfo.InvariantCulture) & ":" & location.SourceSpan.Length.ToString(CultureInfo.InvariantCulture)
            If Not _reported.Add(key) Then
                Return
            End If

            _diagnostics.Add(New VBDiagnostic(ErrorFactory.ErrorInfo(code, args), location))
        End Sub

        Private Function WarningsEnabled(node As SyntaxNode) As Boolean
            If node.SyntaxTree Is Nothing Then
                Return False
            End If

            Dim context = NullableContextFacts.ContextAt(If(_method IsNot Nothing, _method.DeclaringCompilation, Nothing), node.SyntaxTree, node.SpanStart, _project)
            Return (context And NullableContextOptions.Warnings) <> 0
        End Function

        Private Function Capture() As FlowSnapshot
            Return New FlowSnapshot(_reachable, New Dictionary(Of Symbol, FlowNullability)(_state), New Dictionary(Of MemberSlot, FlowNullability)(_members), New HashSet(Of Symbol)(_escaped), New HashSet(Of Symbol)(_published), CopyStates(_original), CopyCarriers(_carriers), CopyStores(_stores))
        End Function

        Private Shared Function CloneSnapshot(snapshot As FlowSnapshot) As FlowSnapshot
            If snapshot Is Nothing Then
                Return Unreachable()
            End If

            Return New FlowSnapshot(snapshot.Reachable, New Dictionary(Of Symbol, FlowNullability)(snapshot.Slots), New Dictionary(Of MemberSlot, FlowNullability)(snapshot.Members), New HashSet(Of Symbol)(snapshot.Escaped), New HashSet(Of Symbol)(snapshot.Published), CopyStates(snapshot.Original), CopyCarriers(snapshot.Carriers), CopyStores(snapshot.Stores))
        End Function

        Private Shared Function Unreachable() As FlowSnapshot
            Return New FlowSnapshot(False, New Dictionary(Of Symbol, FlowNullability)(), New Dictionary(Of MemberSlot, FlowNullability)(), New HashSet(Of Symbol)(), New HashSet(Of Symbol)(), New Dictionary(Of Symbol, FlowNullability)(), New Dictionary(Of Symbol, Symbol)(), New Dictionary(Of MemberSlot, Symbol)())
        End Function

        Private Sub SetSnapshot(snapshot As FlowSnapshot)
            If snapshot Is Nothing OrElse Not snapshot.Reachable Then
                _reachable = False
                Return
            End If

            _reachable = True
            _state = New Dictionary(Of Symbol, FlowNullability)(snapshot.Slots)
            _members = New Dictionary(Of MemberSlot, FlowNullability)(snapshot.Members)
            _escaped = New HashSet(Of Symbol)(snapshot.Escaped)
            _published = New HashSet(Of Symbol)(snapshot.Published)
            _original = CopyStates(snapshot.Original)
            _carriers = CopyCarriers(snapshot.Carriers)
            _stores = CopyStores(snapshot.Stores)
        End Sub

        Private Shared Function MergeSnapshots(left As FlowSnapshot, right As FlowSnapshot) As FlowSnapshot
            If left Is Nothing OrElse Not left.Reachable Then
                Return If(right Is Nothing, Unreachable(), right)
            End If

            If right Is Nothing OrElse Not right.Reachable Then
                Return left
            End If

            Dim slots As New Dictionary(Of Symbol, FlowNullability)()
            For Each key In left.Slots.Keys
                slots(key) = left.Slots(key)
            Next

            For Each key In right.Slots.Keys
                Dim other = right.Slots(key)
                Dim current As FlowNullability
                If Not slots.TryGetValue(key, current) Then
                    current = FlowNullability.Unknown
                End If

                slots(key) = MergeNull(current, other)
            Next

            For Each key In left.Slots.Keys
                If Not right.Slots.ContainsKey(key) Then
                    slots(key) = MergeNull(left.Slots(key), FlowNullability.Unknown)
                End If
            Next

            Dim members = MergeMembers(left.Members, right.Members)
            Dim escaped As New HashSet(Of Symbol)(left.Escaped)
            escaped.UnionWith(right.Escaped)
            Dim published As New HashSet(Of Symbol)(left.Published)
            published.UnionWith(right.Published)
            Return New FlowSnapshot(True, slots, members, escaped, published, MergeOriginal(left.Original, right.Original), MergeCarriers(left.Carriers, right.Carriers), MergeStores(left.Stores, right.Stores, members))
        End Function

        Private Shared Function MergeMembers(left As Dictionary(Of MemberSlot, FlowNullability), right As Dictionary(Of MemberSlot, FlowNullability)) As Dictionary(Of MemberSlot, FlowNullability)
            Dim members As New Dictionary(Of MemberSlot, FlowNullability)()
            If left IsNot Nothing Then
                For Each pair In left
                    Dim other As FlowNullability
                    If right IsNot Nothing AndAlso right.TryGetValue(pair.Key, other) Then
                        members(pair.Key) = MergeNull(pair.Value, other)
                    ElseIf pair.Value = FlowNullability.MaybeNull Then
                        members(pair.Key) = FlowNullability.MaybeNull
                    End If
                Next
            End If

            If right IsNot Nothing Then
                For Each pair In right
                    If pair.Value = FlowNullability.MaybeNull AndAlso Not members.ContainsKey(pair.Key) Then
                        members(pair.Key) = FlowNullability.MaybeNull
                    End If
                Next
            End If

            Return members
        End Function

        Private Shared Function MergeNull(left As FlowNullability, right As FlowNullability) As FlowNullability
            If left = FlowNullability.MaybeNull OrElse right = FlowNullability.MaybeNull Then
                Return FlowNullability.MaybeNull
            End If

            If left = FlowNullability.Unknown OrElse right = FlowNullability.Unknown Then
                Return FlowNullability.Unknown
            End If

            Return FlowNullability.NotNull
        End Function

        Private Function EvaluateUserDefinedConversion(node As BoundUserDefinedConversion) As FlowNullability
            Dim result = Evaluate(node.UnderlyingExpression)
            Dim method = ConversionOperator(node.UnderlyingExpression)
            If method Is Nothing Then
                Return FlowNullability.Unknown
            End If

            If method.ReturnType IsNot Nothing AndAlso Not method.ReturnType.IsReferenceType Then
                Return FlowNullability.NotNull
            End If

            ' The operator call already applied its return contract, including NotNullIfNotNull.
            If node.UnderlyingExpression IsNot Nothing AndAlso node.UnderlyingExpression.Kind = BoundKind.Call Then
                Return result
            End If

            Return CallResult(method, dependentNotNull:=False)
        End Function

        Private Shared Function ConversionOperator(expr As BoundExpression) As MethodSymbol
            Dim current = expr
            While current IsNot Nothing
                Select Case current.Kind
                    Case BoundKind.Call
                        Return DirectCast(current, BoundCall).Method
                    Case BoundKind.Parenthesized
                        current = DirectCast(current, BoundParenthesized).Expression
                    Case BoundKind.Conversion, BoundKind.DirectCast, BoundKind.TryCast
                        current = DirectCast(current, BoundConversionOrCast).Operand
                    Case BoundKind.UserDefinedConversion
                        current = DirectCast(current, BoundUserDefinedConversion).UnderlyingExpression
                    Case Else
                        Return Nothing
                End Select
            End While

            Return Nothing
        End Function

        Private Sub NoteWrite(symbol As Symbol)
            If symbol Is Nothing OrElse Not IsTrackedReference(symbol) Then
                Return
            End If

            _writeClock += 1
            _writes(symbol) = _writeClock
            ObserveException()
        End Sub

        Private Sub ObserveException()
            If _isolation > 0 OrElse Not _reachable OrElse _exceptionStates.Count = 0 Then
                Return
            End If

            Dim current = Capture()
            For index = 0 To _exceptionStates.Count - 1
                _exceptionStates(index) = MergeSnapshots(_exceptionStates(index), current)
            Next
        End Sub

        Private Sub ApplyFinallyWrites(leaving As FlowSnapshot, clock As Integer)
            Dim after = Capture()
            Dim result = CloneSnapshot(leaving)
            For Each pair In _writes
                Dim written As FlowNullability
                If pair.Value > clock AndAlso after.Slots.TryGetValue(pair.Key, written) Then
                    result.Slots(pair.Key) = written
                End If
            Next

            For Each pair In _memberWrites
                Dim written As FlowNullability
                If pair.Value > clock AndAlso after.Members.TryGetValue(pair.Key, written) Then
                    result.Members(pair.Key) = written
                End If
            Next

            SetSnapshot(result)
        End Sub

        Private Sub ApplyFinallyToExits(exitCount As Integer, clock As Integer)
            Dim after = Capture()
            For index = 0 To exitCount - 1
                Dim wayOut = _normalExits(index)
                If wayOut.Snapshot Is Nothing OrElse wayOut.Snapshot.Members Is Nothing Then
                    Continue For
                End If

                For Each pair In _memberWrites
                    Dim written As FlowNullability
                    If pair.Value > clock AndAlso after.Members.TryGetValue(pair.Key, written) Then
                        wayOut.Snapshot.Members(pair.Key) = written
                    End If
                Next

                If wayOut.Snapshot.Slots IsNot Nothing Then
                    For Each pair In _writes
                        Dim written As FlowNullability
                        If pair.Value > clock AndAlso after.Slots.TryGetValue(pair.Key, written) Then
                            wayOut.Snapshot.Slots(pair.Key) = written
                        End If
                    Next
                End If
            Next
        End Sub

        Private Sub WidenJumps()
            Dim labels = _jumps.Keys.ToArray()
            For Each label In labels
                _jumps(label) = Widen(_jumps(label))
            Next
        End Sub

        Private Shared Function Widen(snapshot As FlowSnapshot) As FlowSnapshot
            Dim slots = New Dictionary(Of Symbol, FlowNullability)(snapshot.Slots)
            Dim keys = slots.Keys.ToArray()
            For Each key In keys
                slots(key) = FlowNullability.MaybeNull
            Next

            Dim members = New Dictionary(Of MemberSlot, FlowNullability)(snapshot.Members)
            Dim memberKeys = members.Keys.ToArray()
            For Each key In memberKeys
                members(key) = FlowNullability.MaybeNull
            Next

            Dim original = CopyStates(snapshot.Original)
            Dim originalKeys = original.Keys.ToArray()
            For Each key In originalKeys
                original(key) = FlowNullability.MaybeNull
            Next

            Return New FlowSnapshot(snapshot.Reachable, slots, members, New HashSet(Of Symbol)(snapshot.Escaped), New HashSet(Of Symbol)(snapshot.Published), original, New Dictionary(Of Symbol, Symbol)(), New Dictionary(Of MemberSlot, Symbol)())
        End Function

        Private Shared Function Same(left As FlowSnapshot, right As FlowSnapshot) As Boolean
            If left Is Nothing OrElse right Is Nothing Then
                Return left Is right
            End If

            If left.Reachable <> right.Reachable Then
                Return False
            End If

            If Not left.Reachable Then
                Return True
            End If

            If left.Slots.Count <> right.Slots.Count OrElse left.Members.Count <> right.Members.Count OrElse left.Escaped.Count <> right.Escaped.Count OrElse left.Published.Count <> right.Published.Count OrElse left.Original.Count <> right.Original.Count OrElse left.Carriers.Count <> right.Carriers.Count OrElse StoreCount(left) <> StoreCount(right) Then
                Return False
            End If

            For Each pair In left.Slots
                Dim other As FlowNullability
                If Not right.Slots.TryGetValue(pair.Key, other) OrElse other <> pair.Value Then
                    Return False
                End If
            Next

            For Each pair In left.Members
                Dim other As FlowNullability
                If Not right.Members.TryGetValue(pair.Key, other) OrElse other <> pair.Value Then
                    Return False
                End If
            Next

            For Each symbol In left.Escaped
                If Not right.Escaped.Contains(symbol) Then
                    Return False
                End If
            Next

            For Each symbol In left.Published
                If Not right.Published.Contains(symbol) Then
                    Return False
                End If
            Next

            For Each pair In left.Original
                Dim other As FlowNullability
                If Not right.Original.TryGetValue(pair.Key, other) OrElse other <> pair.Value Then
                    Return False
                End If
            Next

            For Each pair In left.Carriers
                Dim other As Symbol = Nothing
                If Not right.Carriers.TryGetValue(pair.Key, other) OrElse Not other.Equals(pair.Value) Then
                    Return False
                End If
            Next

            If left.Stores IsNot Nothing Then
                For Each pair In left.Stores
                    Dim other As Symbol = Nothing
                    If right.Stores Is Nothing OrElse Not right.Stores.TryGetValue(pair.Key, other) OrElse Not pair.Value.Equals(other) Then
                        Return False
                    End If
                Next
            End If

            Return True
        End Function

        Private Sub AddJump(label As LabelSymbol, snapshot As FlowSnapshot)
            If label Is Nothing OrElse snapshot Is Nothing OrElse Not snapshot.Reachable Then
                Return
            End If

            Dim existing As FlowSnapshot = Nothing
            If _jumps.TryGetValue(label, existing) Then
                Dim merged = MergeSnapshots(existing, snapshot)
                If Not Same(existing, merged) Then
                    _jumps(label) = merged
                    If _visitedLabels.Contains(label) Then
                        _needsRewalk = True
                    End If
                End If
            Else
                _jumps(label) = CloneSnapshot(snapshot)
                If _visitedLabels.Contains(label) Then
                    _needsRewalk = True
                End If
            End If
        End Sub

        Private Function JumpSnapshot(label As LabelSymbol) As FlowSnapshot
            Dim existing As FlowSnapshot = Nothing
            If label IsNot Nothing AndAlso _jumps.TryGetValue(label, existing) Then
                Return CloneSnapshot(existing)
            End If

            Return Unreachable()
        End Function

        Private Function ElementFlow(node As BoundForEachStatement, control As Symbol) As FlowNullability
            Dim produced = CollectionElementState(node)
            Dim declared = InitialNullability(control)
            Dim local = TryCast(control, LocalSymbol)
            Dim inferred = local IsNot Nothing AndAlso local.HasInferredType
            If inferred Then
                If produced = FlowNullability.Unknown Then
                    produced = declared
                End If

                If produced = FlowNullability.Unknown Then
                    Return FlowNullability.MaybeNull
                End If

                Return produced
            End If

            If produced = FlowNullability.MaybeNull AndAlso AnnotationOf(control) = NullableAnnotation.NotAnnotated Then
                Warn(ERRID.WRN_PossibleNullAssignment, node.Collection.Syntax, control.Name)
                Return FlowNullability.MaybeNull
            End If

            If declared = FlowNullability.Unknown Then
                Return If(produced = FlowNullability.Unknown, FlowNullability.MaybeNull, produced)
            End If

            Return declared
        End Function

        Private Function CollectionElementState(node As BoundForEachStatement) As FlowNullability
            Dim collectionType = If(node.Collection Is Nothing, Nothing, node.Collection.Type)
            Dim arrayType = TryCast(collectionType, ArrayTypeSymbol)
            If arrayType IsNot Nothing Then
                Return AnnotatedReferenceState(arrayType.ElementType, arrayType.ElementNullableAnnotation)
            End If

            Dim info = node.EnumeratorInfo
            Dim currentState = FlowNullability.Unknown
            If info IsNot Nothing AndAlso info.Current IsNot Nothing Then
                Dim current = info.Current
                If current.Kind = BoundKind.PropertyAccess Then
                    currentState = PropertyResult(DirectCast(current, BoundPropertyAccess).PropertySymbol)
                ElseIf current.Kind = BoundKind.Call Then
                    currentState = CallResult(DirectCast(current, BoundCall).Method, dependentNotNull:=False)
                End If
            End If

            Dim elementType = If(info Is Nothing, Nothing, info.ElementType)
            Dim argumentState = TypeArgumentState(collectionType, elementType)
            If currentState = FlowNullability.Unknown Then
                Return argumentState
            End If

            If argumentState = FlowNullability.Unknown Then
                Return currentState
            End If

            Return MergeNull(currentState, argumentState)
        End Function

        Private Function EvaluateArray(node As BoundArrayAccess) As FlowNullability
            Dim receiver = Evaluate(node.Expression)
            If receiver = FlowNullability.MaybeNull Then
                WarnReceiverSyntax(node.Expression)
            End If

            If Not node.Indices.IsDefault Then
                For Each index In node.Indices
                    Evaluate(index)
                Next
            End If

            Dim arrayType = TryCast(If(node.Expression Is Nothing, Nothing, node.Expression.Type), ArrayTypeSymbol)
            If arrayType Is Nothing Then
                Return FlowNullability.Unknown
            End If

            Return AnnotatedReferenceState(arrayType.ElementType, arrayType.ElementNullableAnnotation)
        End Function

        Private Function EvaluateAwait(node As BoundAwaitOperator) As FlowNullability
            Dim operand = Evaluate(node.Operand)
            InvalidateOurMembers()
            InvalidateParameterMembers()
            Dim result = AwaitResult(node)
            InvalidateEscapedMembers()

            If operand = FlowNullability.MaybeNull AndAlso result = FlowNullability.NotNull Then
                Return FlowNullability.MaybeNull
            End If

            Return result
        End Function

        Private Shared Function TypeArgumentState(container As TypeSymbol, resultType As TypeSymbol) As FlowNullability
            Dim named = TryCast(container, NamedTypeSymbol)
            If named Is Nothing OrElse resultType Is Nothing Then
                Return FlowNullability.Unknown
            End If

            Dim arguments = named.TypeArgumentsNoUseSiteDiagnostics
            Dim annotations = named.GetTypeArgumentNullableAnnotations()
            If arguments.IsDefault OrElse annotations.IsDefault Then
                Return FlowNullability.Unknown
            End If

            For index = 0 To Math.Min(arguments.Length, annotations.Length) - 1
                If annotations(index) <> NullableAnnotation.None AndAlso resultType.IsSameTypeIgnoringAll(arguments(index)) Then
                    Return FromAnnotation(annotations(index))
                End If
            Next

            Return FlowNullability.Unknown
        End Function

        Private Shared Function AwaitResult(node As BoundAwaitOperator) As FlowNullability
            Dim method = AwaitResultMethod(node)
            If method IsNot Nothing Then
                Dim annotations = method.ReturnTypeFlowAnalysisAnnotations
                If HasContract(annotations, FlowAnalysisAnnotations.NotNull) Then
                    Return FlowNullability.NotNull
                End If

                If HasContract(annotations, FlowAnalysisAnnotations.MaybeNull) Then
                    Return FlowNullability.MaybeNull
                End If

                Dim carried = CarriedAwaitAnnotation(node, method)
                If carried = NullableAnnotation.None Then
                    carried = InferredAwaitAnnotation(node)
                End If

                If carried <> NullableAnnotation.None Then
                    Return FromAnnotation(carried)
                End If

                Return CallResult(method, dependentNotNull:=False)
            End If

            If node.Type IsNot Nothing AndAlso Not node.Type.IsReferenceType Then
                Return FlowNullability.NotNull
            End If

            Return FlowNullability.Unknown
        End Function

        Private Shared Function AwaitResultMethod(node As BoundAwaitOperator) As MethodSymbol
            Dim current = node.GetResult
            While current IsNot Nothing
                Select Case current.Kind
                    Case BoundKind.Call
                        Return DirectCast(current, BoundCall).Method
                    Case BoundKind.Parenthesized
                        current = DirectCast(current, BoundParenthesized).Expression
                    Case BoundKind.Conversion, BoundKind.DirectCast
                        current = DirectCast(current, BoundConversionOrCast).Operand
                    Case Else
                        Return Nothing
                End Select
            End While

            Return Nothing
        End Function

        ''' <summary>
        ''' GetResult may return a type parameter of the awaiter. That parameter is the same
        ''' position in the type returned by the bound GetAwaiter method, whose type argument
        ''' comes from the awaited value. An unrelated type argument is not consulted.
        ''' </summary>
        Private Shared Function CarriedAwaitAnnotation(node As BoundAwaitOperator, method As MethodSymbol) As NullableAnnotation
            Dim parameter = TryCast(method.OriginalDefinition.ReturnType, TypeParameterSymbol)
            If parameter Is Nothing OrElse parameter.ContainingType Is Nothing Then
                Return NullableAnnotation.None
            End If

            Dim getter = AwaiterMethod(node.GetAwaiter)
            Dim operand = TryCast(If(node.Operand Is Nothing, Nothing, node.Operand.Type), NamedTypeSymbol)
            Dim originalReturn = If(getter Is Nothing, Nothing, TryCast(getter.OriginalDefinition.ReturnType, NamedTypeSymbol))
            If getter Is Nothing OrElse operand Is Nothing OrElse originalReturn Is Nothing OrElse parameter.Ordinal >= originalReturn.Arity Then
                Return NullableAnnotation.None
            End If

            Dim source = TryCast(originalReturn.TypeArgumentsNoUseSiteDiagnostics(parameter.Ordinal), TypeParameterSymbol)
            Dim owner = TryCast(If(source Is Nothing, Nothing, source.ContainingSymbol), NamedTypeSymbol)
            If source Is Nothing OrElse owner Is Nothing OrElse operand.OriginalDefinition IsNot owner Then
                Return NullableAnnotation.None
            End If

            Dim annotations = operand.GetTypeArgumentNullableAnnotations()
            If source.Ordinal < 0 OrElse source.Ordinal >= annotations.Length Then
                Return NullableAnnotation.None
            End If

            Return annotations(source.Ordinal)
        End Function

        Private Shared Function InferredAwaitAnnotation(node As BoundAwaitOperator) As NullableAnnotation
            Dim current = node.Operand
            While current IsNot Nothing
                Select Case current.Kind
                    Case BoundKind.Parenthesized
                        current = DirectCast(current, BoundParenthesized).Expression
                    Case BoundKind.Conversion, BoundKind.DirectCast
                        current = DirectCast(current, BoundConversionOrCast).Operand
                    Case Else
                        Exit While
                End Select
            End While

            Dim invocation = TryCast(current, BoundCall)
            If invocation Is Nothing OrElse invocation.Method Is Nothing OrElse node.Type Is Nothing Then
                Return NullableAnnotation.None
            End If

            Dim originalReturn = TryCast(invocation.Method.OriginalDefinition.ReturnType, NamedTypeSymbol)
            Dim annotations = invocation.Method.GetTypeArgumentNullableAnnotations()
            If originalReturn Is Nothing OrElse annotations.IsDefault Then
                Return NullableAnnotation.None
            End If

            Dim arguments = originalReturn.TypeArgumentsNoUseSiteDiagnostics
            For index = 0 To Math.Min(originalReturn.Arity, arguments.Length) - 1
                Dim typeParameter = TryCast(arguments(index), TypeParameterSymbol)
                Dim owner = TryCast(If(typeParameter Is Nothing, Nothing, typeParameter.ContainingSymbol), MethodSymbol)
                If typeParameter Is Nothing OrElse owner Is Nothing OrElse owner.OriginalDefinition IsNot invocation.Method.OriginalDefinition Then
                    Continue For
                End If

                If typeParameter.Ordinal < 0 OrElse typeParameter.Ordinal >= annotations.Length Then
                    Continue For
                End If

                Dim substituted = invocation.Method.ReturnType
                Dim substitutedNamed = TryCast(substituted, NamedTypeSymbol)
                If substitutedNamed Is Nothing OrElse index >= substitutedNamed.TypeArgumentsNoUseSiteDiagnostics.Length Then
                    Continue For
                End If

                If node.Type.IsSameTypeIgnoringAll(substitutedNamed.TypeArgumentsNoUseSiteDiagnostics(index)) Then
                    Return annotations(typeParameter.Ordinal)
                End If
            Next

            Return NullableAnnotation.None
        End Function

        Private Shared Function AwaiterMethod(expr As BoundExpression) As MethodSymbol
            Dim current = expr
            While current IsNot Nothing
                Select Case current.Kind
                    Case BoundKind.Call
                        Return DirectCast(current, BoundCall).Method
                    Case BoundKind.Parenthesized
                        current = DirectCast(current, BoundParenthesized).Expression
                    Case BoundKind.Conversion, BoundKind.DirectCast
                        current = DirectCast(current, BoundConversionOrCast).Operand
                    Case Else
                        Return Nothing
                End Select
            End While

            Return Nothing
        End Function

        Private Function AssignStorage(target As BoundExpression, value As FlowNullability, syntaxExpr As BoundExpression) As Boolean
            target = Unwrap(target)
            Dim arrayAccess = TryCast(target, BoundArrayAccess)
            If arrayAccess IsNot Nothing Then
                AssignArrayElement(arrayAccess, value, syntaxExpr)
                Return True
            End If

            Dim propertyAccess = TryCast(target, BoundPropertyAccess)
            If propertyAccess IsNot Nothing Then
                AssignProperty(propertyAccess, value, syntaxExpr)
                Return True
            End If

            Dim slot = TryBuildSlot(target)
            If slot Is Nothing Then
                Return False
            End If

            AssignMember(slot, value, syntaxExpr, report:=True)
            Return True
        End Function

        Private Sub AssignArrayElement(access As BoundArrayAccess, value As FlowNullability, syntaxExpr As BoundExpression)
            Dim arrayType = TryCast(If(access.Expression Is Nothing, Nothing, access.Expression.Type), ArrayTypeSymbol)
            If arrayType Is Nothing Then
                Return
            End If

            If value = FlowNullability.MaybeNull AndAlso DisallowsAnnotatedElement(arrayType.ElementType, arrayType.ElementNullableAnnotation) AndAlso IsSourceExpression(syntaxExpr) Then
                Warn(ERRID.WRN_PossibleNullAssignment, syntaxExpr.Syntax, DisplayName(access))
            End If
        End Sub

        Private Sub AssignProperty(access As BoundPropertyAccess, value As FlowNullability, syntaxExpr As BoundExpression)
            Dim [property] = access.PropertySymbol
            Dim setter = If([property] Is Nothing, Nothing, [property].SetMethod)
            If setter IsNot Nothing AndAlso setter.ParameterCount > 0 Then
                Dim parameter = setter.Parameters(setter.ParameterCount - 1)
                If value = FlowNullability.MaybeNull AndAlso ArgumentDisallowsNull(parameter) AndAlso IsSourceExpression(syntaxExpr) Then
                    Warn(ERRID.WRN_PossibleNullAssignment, syntaxExpr.Syntax, [property].Name)
                End If
            End If

            Dim slot = TryBuildSlot(access)
            If slot IsNot Nothing Then
                AssignMember(slot, value, syntaxExpr, report:=False)
            Else
                Dim stored = TrackedSymbol(syntaxExpr)
                If stored IsNot Nothing AndAlso IsReferenceSymbol(stored) Then
                    _published.Add(stored)
                    _escaped.Add(stored)
                    InvalidateReceiverMembers(stored)
                End If

                InvalidatePropertyEffects([property], access.ReceiverOpt)
                If IsConstructor(_method) Then
                    ' The setter body is not inlined, so a field initializer is no longer proof.
                    _userMayHaveMutated = True
                End If
            End If
        End Sub

        Private Sub AssignMember(slot As MemberSlot, value As FlowNullability, syntaxExpr As BoundExpression, report As Boolean)
            Dim annotation = MemberAnnotation(slot)
            If value = FlowNullability.Unknown AndAlso annotation = NullableAnnotation.Annotated Then
                value = FlowNullability.MaybeNull
            End If

            If report AndAlso value = FlowNullability.MaybeNull AndAlso annotation = NullableAnnotation.NotAnnotated AndAlso IsSourceExpression(syntaxExpr) Then
                Warn(ERRID.WRN_PossibleNullAssignment, syntaxExpr.Syntax, slot.LeafSymbol.Name)
            End If

            RemoveDescendants(slot)
            _members(slot) = value
            MirrorBackingField(slot, value)
            NoteMemberWrite(slot)
            If slot.Depth > 1 Then
                ' A nested reference can be shared even when the root locals are distinct.
                WeakenSamePath(slot)
            End If

            If value = FlowNullability.NotNull Then
                CopyProvenAliasMembers(slot, value)
            Else
                CopyAliasMembers(slot, value)
            End If

            Dim stored = TrackedSymbol(syntaxExpr)
            If stored IsNot Nothing AndAlso IsReferenceSymbol(stored) Then
                _stores(slot) = stored
                _published.Add(stored)
                _escaped.Add(stored)
            ElseIf _stores.ContainsKey(slot) Then
                _stores.Remove(slot)
            End If

            PropagateStoredWrite(slot, If(_members.ContainsKey(slot), _members(slot), value))
        End Sub

        Private Sub NoteReceiverIdentity(target As Symbol, value As BoundExpression)
            If target Is Nothing OrElse Not IsReceiverSymbol(target) Then
                Return
            End If

            ClearReceiverMembers(target)
            Unlink(target)
            If Not IsReferenceSymbol(target) Then
                Return
            End If

            If IsFreshAllocation(value) Then
                _escaped.Remove(target)
                _published.Remove(target)
                ApplyPendingContracts(target)
                Return
            End If

            Dim source = TrackedSymbol(value)
            If source IsNot Nothing AndAlso source IsNot target AndAlso IsReferenceSymbol(source) Then
                Link(target, source)
                CopyReceiverMembers(source, target)
                If _escaped.Contains(source) Then
                    _escaped.Add(target)
                Else
                    _escaped.Remove(target)
                End If

                If _published.Contains(source) Then
                    _published.Add(target)
                End If

                Return
            End If

            ' A call or other reference result may be an object the caller already holds.
            _escaped.Add(target)
        End Sub

        Private Sub LearnMember(slot As MemberSlot, isNull As Boolean)
            If slot Is Nothing Then
                Return
            End If

            _members(slot) = If(isNull, FlowNullability.MaybeNull, FlowNullability.NotNull)
            If isNull Then
                CopyAliasMembers(slot, FlowNullability.MaybeNull)
            End If
        End Sub

        Private Sub LearnMemberIfStable(slot As MemberSlot, isNull As Boolean, baseline As Dictionary(Of Symbol, Integer))
            If slot Is Nothing Then
                Return
            End If

            If slot.Receiver IsNot Nothing AndAlso baseline IsNot Nothing Then
                Dim thenStamp = 0
                baseline.TryGetValue(slot.Receiver, thenStamp)
                Dim nowStamp = 0
                _writes.TryGetValue(slot.Receiver, nowStamp)
                If nowStamp <> thenStamp Then
                    Return
                End If
            End If

            LearnMember(slot, isNull)
        End Sub

        Private Function StateOfMember(slot As MemberSlot) As FlowNullability
            If slot IsNot Nothing AndAlso (HandlerMutates(slot.Receiver) OrElse HandlerTaints(slot.LeafSymbol)) Then
                Return FlowNullability.MaybeNull
            End If

            Dim state As FlowNullability
            If slot IsNot Nothing AndAlso _members.TryGetValue(slot, state) AndAlso state <> FlowNullability.Unknown Then
                Return state
            End If

            Return FromAnnotation(MemberAnnotation(slot))
        End Function

        Private Shared Function MemberAnnotation(slot As MemberSlot) As NullableAnnotation
            If slot Is Nothing OrElse slot.LeafSymbol Is Nothing Then
                Return NullableAnnotation.None
            End If

            Dim field = TryCast(slot.LeafSymbol, FieldSymbol)
            If field IsNot Nothing Then
                Return field.GetNullableAnnotation()
            End If

            Dim [property] = TryCast(slot.LeafSymbol, PropertySymbol)
            If [property] IsNot Nothing Then
                Return [property].GetNullableAnnotation()
            End If

            Return NullableAnnotation.None
        End Function

        Private Shared Function PropertyResult([property] As PropertySymbol) As FlowNullability
            If [property] Is Nothing Then
                Return FlowNullability.Unknown
            End If

            Dim getter = [property].GetMethod
            If getter IsNot Nothing Then
                Return CallResult(getter, dependentNotNull:=False)
            End If

            Return FromAnnotation([property].GetNullableAnnotation())
        End Function

        Private Shared Function AnnotatedReferenceState(elementType As TypeSymbol, annotation As NullableAnnotation) As FlowNullability
            If elementType IsNot Nothing AndAlso Not elementType.IsReferenceType Then
                Return FlowNullability.NotNull
            End If

            Dim state = FromAnnotation(annotation)
            If state = FlowNullability.Unknown Then
                Return FlowNullability.NotNull
            End If

            Return state
        End Function

        Private Shared Function DisallowsAnnotatedElement(elementType As TypeSymbol, annotation As NullableAnnotation) As Boolean
            Return elementType IsNot Nothing AndAlso elementType.IsReferenceType AndAlso annotation = NullableAnnotation.NotAnnotated
        End Function

        Private Function TryBuildSlot(expr As BoundExpression) As MemberSlot
            Dim path As New List(Of Symbol)()
            Dim current = StripFlow(expr)
            Dim isShared = False
            While current IsNot Nothing
                If current.Kind = BoundKind.FieldAccess Then
                    Dim field = DirectCast(current, BoundFieldAccess)
                    If field.FieldSymbol Is Nothing Then
                        Return Nothing
                    End If

                    path.Insert(0, field.FieldSymbol)
                    isShared = field.FieldSymbol.IsShared
                    current = If(isShared, Nothing, StripFlow(field.ReceiverOpt))
                ElseIf current.Kind = BoundKind.PropertyAccess Then
                    Dim access = DirectCast(current, BoundPropertyAccess)
                    If Not IsStableProperty(access.PropertySymbol) Then
                        Return Nothing
                    End If

                    path.Insert(0, access.PropertySymbol)
                    isShared = access.PropertySymbol.IsShared
                    current = If(isShared, Nothing, StripFlow(access.ReceiverOpt))
                Else
                    Exit While
                End If
            End While

            If path.Count = 0 Then
                Return Nothing
            End If

            Dim receiver As Symbol = Nothing
            If Not isShared Then
                If current Is Nothing Then
                    Return Nothing
                End If

                Select Case current.Kind
                    Case BoundKind.MeReference, BoundKind.MyClassReference, BoundKind.MyBaseReference
                        receiver = Nothing
                    Case Else
                        receiver = TrackedSymbol(current)
                        If Not IsReceiverSymbol(receiver) Then
                            Return Nothing
                        End If
                End Select
            End If

            Return New MemberSlot(receiver, isShared, path.ToArray())
        End Function

        Private Shared Function IsStableProperty([property] As PropertySymbol) As Boolean
            If [property] Is Nothing OrElse [property].ParameterCount <> 0 OrElse [property].IsOverridable OrElse [property].IsMustOverride Then
                Return False
            End If

            Dim source = TryCast([property].OriginalDefinition, SourcePropertySymbol)
            Return source IsNot Nothing AndAlso source.IsAutoProperty
        End Function

        Private Shared Function IsReceiverSymbol(symbol As Symbol) As Boolean
            Dim local = TryCast(symbol, LocalSymbol)
            If local IsNot Nothing Then
                Return Not local.IsConst
            End If

            Return TypeOf symbol Is ParameterSymbol
        End Function

        Private Shared Function IsReferenceSymbol(symbol As Symbol) As Boolean
            Dim local = TryCast(symbol, LocalSymbol)
            If local IsNot Nothing Then
                Return local.Type IsNot Nothing AndAlso local.Type.IsReferenceType
            End If

            Dim parameter = TryCast(symbol, ParameterSymbol)
            Return parameter IsNot Nothing AndAlso parameter.Type IsNot Nothing AndAlso parameter.Type.IsReferenceType
        End Function

        Private Sub Link(left As Symbol, right As Symbol)
            Dim leftRoot = AliasRoot(left)
            Dim rightRoot = AliasRoot(right)
            If leftRoot IsNot rightRoot Then
                _aliases(leftRoot) = rightRoot
            End If
        End Sub

        Private Sub Unlink(symbol As Symbol)
            If symbol Is Nothing OrElse Not _aliases.ContainsKey(symbol) Then
                Dim stale = _aliases.Where(Function(pair) pair.Value Is symbol).Select(Function(pair) pair.Key).ToArray()
                For Each key In stale
                    _aliases.Remove(key)
                Next

                Return
            End If

            Dim parent = _aliases(symbol)
            _aliases.Remove(symbol)
            Dim children = _aliases.Where(Function(pair) pair.Value Is symbol).Select(Function(pair) pair.Key).ToArray()
            For Each child In children
                _aliases(child) = parent
            Next
        End Sub

        Private Function AliasRoot(symbol As Symbol) As Symbol
            Dim current = symbol
            While current IsNot Nothing AndAlso _aliases.ContainsKey(current)
                current = _aliases(current)
            End While

            Return current
        End Function

        Private Function AliasGroup(symbol As Symbol) As List(Of Symbol)
            Dim root = AliasRoot(symbol)
            Dim group As New List(Of Symbol)()
            group.Add(root)
            For Each pair In _aliases
                If AliasRoot(pair.Key) Is root Then
                    group.Add(pair.Key)
                End If
            Next

            Return group
        End Function

        Private Sub InvalidateAliasMembers(slot As MemberSlot)
            If slot Is Nothing OrElse slot.IsShared Then
                Return
            End If

            For Each other In AliasReceivers(slot.Receiver)
                If other Is slot.Receiver Then
                    Continue For
                End If

                Dim aliased = slot.WithReceiver(other)
                RemoveDescendants(aliased)
                _members(aliased) = FlowNullability.MaybeNull
            Next
        End Sub

        Private Sub CopyAliasMembers(slot As MemberSlot, value As FlowNullability)
            If slot Is Nothing OrElse slot.IsShared Then
                Return
            End If

            For Each other In AliasReceivers(slot.Receiver)
                If other Is slot.Receiver Then
                    Continue For
                End If

                Dim aliased = slot.WithReceiver(other)
                RemoveDescendants(aliased)
                _members(aliased) = value
            Next
        End Sub

        Private Sub WeakenSamePath(slot As MemberSlot)
            Dim keys = _members.Keys.ToArray()
            For Each key In keys
                If key.SamePath(slot) AndAlso Not key.Equals(slot) Then
                    _members(key) = FlowNullability.MaybeNull
                End If
            Next
        End Sub

        Private Function AliasReceivers(receiver As Symbol) As List(Of Symbol)
            Dim result As New List(Of Symbol)()
            If receiver IsNot Nothing Then
                result.AddRange(AliasGroup(receiver))
            End If

            For Each symbol In _escaped
                If receiver Is Nothing Then
                    If MayAliasMe(symbol) Then
                        result.Add(symbol)
                    End If
                ElseIf symbol IsNot receiver AndAlso MayAlias(receiver, symbol) Then
                    result.Add(symbol)
                End If
            Next

            If receiver IsNot Nothing AndAlso MayAliasMe(receiver) Then
                result.Add(Nothing)
            End If

            Return result
        End Function

        Private Function MayAlias(left As Symbol, right As Symbol) As Boolean
            If left Is right Then
                Return True
            End If

            If left IsNot Nothing AndAlso right IsNot Nothing AndAlso AliasRoot(left) Is AliasRoot(right) AndAlso ( _aliases.ContainsKey(left) OrElse _aliases.ContainsKey(right)) Then
                Return True
            End If

            If left Is Nothing Then
                Return MayAliasMe(right)
            End If

            If right Is Nothing Then
                Return MayAliasMe(left)
            End If

            Return _escaped.Contains(left) AndAlso _escaped.Contains(right) AndAlso TypesMayAlias(SymbolType(left), SymbolType(right))
        End Function

        Private Function MayAliasMe(symbol As Symbol) As Boolean
            If symbol Is Nothing OrElse Not _escaped.Contains(symbol) Then
                Return False
            End If

            Dim container = _method.ContainingType
            If container Is Nothing OrElse Not container.IsReferenceType Then
                Return False
            End If

            Return TypesMayAlias(SymbolType(symbol), container)
        End Function

        Private Shared Function SymbolType(symbol As Symbol) As TypeSymbol
            Dim local = TryCast(symbol, LocalSymbol)
            If local IsNot Nothing Then
                Return local.Type
            End If

            Dim parameter = TryCast(symbol, ParameterSymbol)
            If parameter IsNot Nothing Then
                Return parameter.Type
            End If

            Return Nothing
        End Function

        Private Shared Function TypesMayAlias(left As TypeSymbol, right As TypeSymbol) As Boolean
            If left Is Nothing OrElse right Is Nothing OrElse Not left.IsReferenceType OrElse Not right.IsReferenceType Then
                Return False
            End If

            If left.SpecialType = SpecialType.System_Object OrElse right.SpecialType = SpecialType.System_Object OrElse left.IsInterfaceType() OrElse right.IsInterfaceType() Then
                Return True
            End If

            Return IsSameOrBase(left, right) OrElse IsSameOrBase(right, left)
        End Function

        Private Shared Function IsSameOrBase(candidate As TypeSymbol, derived As TypeSymbol) As Boolean
            Dim current = derived
            While current IsNot Nothing
                If current.Equals(candidate) Then
                    Return True
                End If

                current = current.BaseTypeNoUseSiteDiagnostics
            End While

            Return False
        End Function

        Private Shared Function IsFreshAllocation(expr As BoundExpression) As Boolean
            expr = StripFlow(expr)
            Return expr IsNot Nothing AndAlso (expr.Kind = BoundKind.ObjectCreationExpression OrElse expr.Kind = BoundKind.NewT)
        End Function

        Private Sub ClearReceiverMembers(receiver As Symbol)
            Dim keys = _members.Keys.ToArray()
            For Each key In keys
                If key.Receiver Is receiver Then
                    _members.Remove(key)
                End If
            Next
        End Sub

        Private Sub RemoveDescendants(slot As MemberSlot)
            Dim keys = _members.Keys.ToArray()
            For Each key In keys
                If key.StartsWith(slot) AndAlso key.Depth > slot.Depth Then
                    _members.Remove(key)
                End If
            Next

            If _stores Is Nothing OrElse slot Is Nothing Then
                Return
            End If

            Dim storeKeys = _stores.Keys.ToArray()
            For Each key In storeKeys
                If key.StartsWith(slot) AndAlso key.Depth > slot.Depth Then
                    _stores.Remove(key)
                End If
            Next
        End Sub

        Private Sub PropagateStoredWrite(slot As MemberSlot, value As FlowNullability)
            If slot Is Nothing OrElse slot.Depth < 2 OrElse _stores Is Nothing Then
                Return
            End If

            For length = slot.Depth - 1 To 1 Step -1
                Dim prefix = slot.Prefix(length)
                Dim stored As Symbol = Nothing
                If prefix IsNot Nothing AndAlso _stores.TryGetValue(prefix, stored) AndAlso stored IsNot Nothing Then
                    AssignStoredMember(New MemberSlot(stored, False, slot.Suffix(length)), value)
                    Return
                End If
            Next
        End Sub

        Private Sub AssignStoredMember(slot As MemberSlot, value As FlowNullability)
            If slot Is Nothing Then
                Return
            End If

            RemoveDescendants(slot)
            _members(slot) = value
            If value = FlowNullability.NotNull Then
                CopyProvenAliasMembers(slot, value)
            Else
                CopyAliasMembers(slot, value)
            End If
        End Sub

        Private Sub CopyReceiverMembers(source As Symbol, target As Symbol)
            If source Is Nothing OrElse target Is Nothing Then
                Return
            End If

            Dim keys = _members.Keys.ToArray()
            For Each key In keys
                If key.Receiver Is source Then
                    _members(key.WithReceiver(target)) = _members(key)
                End If
            Next
        End Sub

        Private Sub CopyProvenAliasMembers(slot As MemberSlot, value As FlowNullability)
            If slot Is Nothing OrElse slot.Receiver Is Nothing Then
                Return
            End If

            For Each other In AliasGroup(slot.Receiver)
                If other Is slot.Receiver Then
                    Continue For
                End If

                Dim aliased = slot.WithReceiver(other)
                RemoveDescendants(aliased)
                _members(aliased) = value
            Next
        End Sub

        Private Sub InvalidateParameterMembers()
            If _method Is Nothing Then
                Return
            End If

            For Each parameter In _method.Parameters
                If parameter Is Nothing OrElse parameter.IsMe Then
                    Continue For
                End If

                InvalidateReceiverMembers(parameter)
            Next
        End Sub

        Private Sub InvalidateReceiverMembers(receiver As Symbol)
            If receiver Is Nothing Then
                Return
            End If

            For Each symbol In AliasReceivers(receiver)
                Dim keys = _members.Keys.ToArray()
                For Each key In keys
                    If key.Receiver Is symbol Then
                        _members.Remove(key)
                    End If
                Next
            Next
        End Sub

        Private Sub InvalidateOurMembers()
            Dim keys = _members.Keys.ToArray()
            For Each key In keys
                If key.IsShared OrElse key.Receiver Is Nothing Then
                    _members.Remove(key)
                End If
            Next
        End Sub

        Private Sub InvalidateCapturedReceivers()
            InvalidateOurMembers()
            For Each symbol In _captured
                InvalidateReceiverMembers(symbol)
            Next
        End Sub

        Private Sub InvalidateCallSnapshots(method As MethodSymbol, receiver As BoundExpression, records As List(Of ArgumentRecord), whenTrue As FlowSnapshot, whenFalse As FlowSnapshot)
            Dim touched As New List(Of Symbol)()
            Dim touchOurs = ReceiverIsInstance(receiver) OrElse MethodCanTouchOurState(method, receiver) OrElse (method IsNot Nothing AndAlso method.MethodKind = MethodKind.DelegateInvoke)
            touched.AddRange(_published)
            Dim receiverSymbol = TrackedSymbol(receiver)
            If receiverSymbol IsNot Nothing Then
                touched.AddRange(AliasReceivers(receiverSymbol))
            End If

            If records IsNot Nothing Then
                For Each record In records
                    If record.HasSlot AndAlso IsReferenceSymbol(record.Slot) Then
                        touched.AddRange(AliasReceivers(record.Slot))
                    End If
                Next
            End If

            If method IsNot Nothing AndAlso method.MethodKind = MethodKind.DelegateInvoke Then
                touched.AddRange(_captured)
            End If

            StripMembers(whenTrue, touchOurs, touched)
            StripMembers(whenFalse, touchOurs, touched)
            If records IsNot Nothing Then
                For Each record In records
                    If record.HasSlot AndAlso IsReferenceSymbol(record.Slot) Then
                        _published.Add(record.Slot)
                        _escaped.Add(record.Slot)
                        If whenTrue IsNot Nothing AndAlso whenTrue.Reachable Then
                            whenTrue.Published.Add(record.Slot)
                            whenTrue.Escaped.Add(record.Slot)
                        End If

                        If whenFalse IsNot Nothing AndAlso whenFalse.Reachable Then
                            whenFalse.Published.Add(record.Slot)
                            whenFalse.Escaped.Add(record.Slot)
                        End If
                    End If
                Next
            End If
        End Sub

        Private Sub InvalidateEscapedMembers()
            Dim keys = _members.Keys.ToArray()
            For Each key In keys
                If key.IsShared OrElse key.Receiver Is Nothing OrElse (key.Receiver IsNot Nothing AndAlso _escaped.Contains(key.Receiver)) Then
                    _members.Remove(key)
                End If
            Next
        End Sub

        Private Shared Sub StripMembers(snapshot As FlowSnapshot, touchOurs As Boolean, touched As List(Of Symbol))
            If snapshot Is Nothing OrElse Not snapshot.Reachable Then
                Return
            End If

            Dim keys = snapshot.Members.Keys.ToArray()
            For Each key In keys
                Dim drop = key.IsShared OrElse (touchOurs AndAlso key.Receiver Is Nothing) OrElse Touches(key.Receiver, touched)
                If drop Then
                    snapshot.Members.Remove(key)
                End If
            Next
        End Sub

        Private Shared Function Touches(receiver As Symbol, touched As List(Of Symbol)) As Boolean
            If receiver Is Nothing Then
                Return touched.Contains(Nothing)
            End If

            For Each symbol In touched
                If symbol Is receiver Then
                    Return True
                End If
            Next

            Return False
        End Function

        Private Sub InvalidatePropertyEffects([property] As PropertySymbol, receiver As BoundExpression)
            If [property] IsNot Nothing AndAlso [property].IsShared AndAlso [property].ContainingType Is _method.ContainingType Then
                InvalidateOurMembers()
            End If

            If ReceiverIsInstance(receiver) Then
                InvalidateOurMembers()
                Return
            End If

            Dim receiverSymbol = TrackedSymbol(receiver)
            If receiverSymbol IsNot Nothing Then
                InvalidateReceiverMembers(receiverSymbol)
            End If
        End Sub

        Private Function MethodCanTouchOurState(method As MethodSymbol, receiver As BoundExpression) As Boolean
            If method Is Nothing Then
                Return ReceiverIsInstance(receiver)
            End If

            If method.MethodKind = MethodKind.DelegateInvoke Then
                Return True
            End If

            If Not method.IsShared Then
                Return False
            End If

            Dim container = method.ContainingType
            Return container IsNot Nothing AndAlso (container Is _method.ContainingType OrElse container.Equals(_method.ContainingType))
        End Function

        Private Shared Function ReceiverIsInstance(receiver As BoundExpression) As Boolean
            receiver = Unwrap(receiver)
            If receiver Is Nothing Then
                Return False
            End If

            Select Case receiver.Kind
                Case BoundKind.MeReference, BoundKind.MyClassReference, BoundKind.MyBaseReference
                    Return True
                Case Else
                    Return False
            End Select
        End Function

        Private Sub NoteMemberWrite(slot As MemberSlot)
            _writeClock += 1
            _memberWrites(slot) = _writeClock
            ObserveException()
        End Sub

        Private Function TryGetMemberNullTest(condition As BoundExpression, ByRef slot As MemberSlot, ByRef trueWhenNull As Boolean) As Boolean
            slot = Nothing
            Dim binary = TryCast(Unwrap(condition), BoundBinaryOperator)
            If binary Is Nothing Then
                Return False
            End If

            Dim kind = binary.OperatorKind
            If (kind And (BinaryOperatorKind.Lifted Or BinaryOperatorKind.UserDefined)) <> 0 Then
                Return False
            End If

            Dim op = kind And BinaryOperatorKind.OpMask
            If op <> BinaryOperatorKind.Is AndAlso op <> BinaryOperatorKind.IsNot Then
                Return False
            End If

            Dim tested As BoundExpression = Nothing
            If IsNothing(binary.Right) Then
                tested = binary.Left
            ElseIf IsNothing(binary.Left) Then
                tested = binary.Right
            End If

            slot = TryBuildSlot(tested)
            If slot Is Nothing Then
                Return False
            End If

            trueWhenNull = op = BinaryOperatorKind.Is
            Return True
        End Function

        Private Shared Function IsSourceExpression(expr As BoundExpression) As Boolean
            Return expr IsNot Nothing AndAlso Not expr.WasCompilerGenerated AndAlso expr.Syntax IsNot Nothing AndAlso expr.Syntax.Span.Length > 0
        End Function

        Private Function DisplayName(expr As BoundExpression) As String
            Dim symbol = TrackedSymbol(expr)
            If symbol IsNot Nothing Then
                Return symbol.Name
            End If

            expr = Unwrap(expr)
            Dim field = TryCast(expr, BoundFieldAccess)
            If field IsNot Nothing Then
                Return field.FieldSymbol.Name
            End If

            Dim [property] = TryCast(expr, BoundPropertyAccess)
            If [property] IsNot Nothing Then
                Return [property].PropertySymbol.Name
            End If

            Dim arrayAccess = TryCast(expr, BoundArrayAccess)
            If arrayAccess IsNot Nothing AndAlso arrayAccess.Syntax IsNot Nothing Then
                Return arrayAccess.Syntax.ToString()
            End If

            Return "expression"
        End Function

        Private Sub Prepare(body As BoundBlock)
            _body = body
            _initializerPass = IsInitializerOnly(body)
            CollectHandlerNulls(body)
            If IsConstructor(_method) AndAlso Not _initializerPass AndAlso Not _bodyProof AndAlso Not _captureOnly AndAlso _method.DeclaringCompilation IsNot Nothing Then
                Dim stored = Facts.GetOrCreateValue(_method.DeclaringCompilation)
                SyncLock stored
                    _summaryEntered = stored.TryEnterSummary(_method)
                End SyncLock
            End If
        End Sub

        Private Function SkipBecauseInitializersAreCached() As Boolean
            Return _initializerPass AndAlso LookupInitializerCache() IsNot Nothing
        End Function

        Private Sub FinishPass()
            If _captureOnly Then
                Return
            End If

            If _initializerPass Then
                If Not _summaryOnly Then
                    PublishInitializerCache()
                End If

                Return
            End If

            If _reachable Then
                Dim hasReturn = _method IsNot Nothing AndAlso _method.ReturnType IsNot Nothing AndAlso _method.ReturnType.IsReferenceType AndAlso _method.ReturnType.SpecialType <> SpecialType.System_Void
                NoteNormalExit(If(_body Is Nothing, Nothing, _body.Syntax), ExitSense.Any, hasReturn, If(hasReturn, FunctionReturnState(Capture()), FlowNullability.NotNull))
            End If

            If _summaryOnly Then
                PublishBodyProof()
            End If

            If IsConstructor(_method) AndAlso Not _bodyProof Then
                CheckConstructorExits()
                PublishSummary()
            End If

            CheckMemberContracts()
            CheckValuePostconditions()
            ValidateMemberNames()
            ValidateParameterContractNames()
        End Sub

        Private Sub NoteNormalExit(syntax As SyntaxNode, sense As ExitSense, Optional hasReturn As Boolean = False, Optional returnState As FlowNullability = FlowNullability.Unknown)
            If Not _reachable Then
                Return
            End If

            Dim preserved = If(_hasReturnPreserved, If(_returnPreserved, New HashSet(Of Symbol)()), PreservedFunctionValue())
            _normalExits.Add(New NormalExit With {
                .Snapshot = Capture(),
                .Syntax = syntax,
                .Sense = sense,
                .HasReturn = hasReturn,
                .ReturnState = returnState,
                .Preserved = preserved,
                .Unwritten = UnwrittenParameters()
            })
        End Sub

        Private Function ReturnSense(expr As BoundExpression) As ExitSense
            If _method.ReturnType Is Nothing OrElse _method.ReturnType.SpecialType <> SpecialType.System_Boolean Then
                Return ExitSense.Any
            End If

            If expr IsNot Nothing AndAlso expr.ConstantValueOpt IsNot Nothing AndAlso expr.ConstantValueOpt.IsBoolean Then
                Return If(expr.ConstantValueOpt.BooleanValue, ExitSense.WhenTrue, ExitSense.WhenFalse)
            End If

            Return ExitSense.UnknownBoolean
        End Function

        Private Shared Function IsMethodExit(node As BoundExitStatement) As Boolean
            If node.Syntax Is Nothing Then
                Return False
            End If

            Select Case node.Syntax.Kind
                Case SyntaxKind.ExitSubStatement, SyntaxKind.ExitFunctionStatement, SyntaxKind.ExitPropertyStatement
                    Return True
                Case Else
                    Return False
            End Select
        End Function

        Private Shared Function IsConstructor(method As MethodSymbol) As Boolean
            Return method IsNot Nothing AndAlso (method.MethodKind = MethodKind.Constructor OrElse method.MethodKind = MethodKind.SharedConstructor)
        End Function

        Private Shared Function IsInitializerOnly(body As BoundBlock) As Boolean
            If body Is Nothing OrElse body.Statements.IsDefaultOrEmpty Then
                Return False
            End If

            For Each statement In body.Statements
                If statement.Kind <> BoundKind.FieldInitializer AndAlso statement.Kind <> BoundKind.PropertyInitializer AndAlso statement.Kind <> BoundKind.GlobalStatementInitializer Then
                    Return False
                End If
            Next

            Return True
        End Function

        Private Function FirstConstructorCallTarget() As MethodSymbol
            If _body Is Nothing OrElse _body.Statements.IsDefaultOrEmpty Then
                Return Nothing
            End If

            Dim statement = TryCast(_body.Statements(0), BoundExpressionStatement)
            If statement Is Nothing Then
                Return Nothing
            End If

            Dim called = TryCast(statement.Expression, BoundCall)
            If called Is Nothing OrElse called.Method Is Nothing OrElse called.Method.MethodKind <> MethodKind.Constructor Then
                Return Nothing
            End If

            Return called.Method
        End Function

        Private Function IsSameTypeConstructor(method As MethodSymbol) As Boolean
            Return method IsNot Nothing AndAlso
                method.MethodKind = MethodKind.Constructor AndAlso
                Not method.IsShared AndAlso
                Not _method.IsShared AndAlso
                method.ContainingType IsNot Nothing AndAlso
                _method.ContainingType IsNot Nothing AndAlso
                method.ContainingType.OriginalDefinition.Equals(_method.ContainingType.OriginalDefinition)
        End Function

        Private Sub SeedConstructorMembers()
            For Each member In _method.ContainingType.GetMembers()
                If IsObligation(member) Then
                    _members(SlotFor(member)) = FlowNullability.MaybeNull
                End If
            Next
        End Sub

        Private Function IsObligation(member As Symbol) As Boolean
            Dim field = TryCast(member, FieldSymbol)
            Dim [property] = TryCast(member, PropertySymbol)
            Dim memberType As TypeSymbol
            Dim annotation As NullableAnnotation
            Dim isShared As Boolean
            If field IsNot Nothing Then
                If field.IsConst OrElse IsBackingField(field) Then
                    Return False
                End If

                memberType = field.Type
                annotation = field.GetNullableAnnotation()
                isShared = field.IsShared
            ElseIf [property] IsNot Nothing AndAlso IsAutoLike([property]) Then
                memberType = [property].Type
                annotation = [property].GetNullableAnnotation()
                isShared = [property].IsShared
            Else
                Return False
            End If

            Return isShared = _method.IsShared AndAlso annotation = NullableAnnotation.NotAnnotated AndAlso memberType IsNot Nothing AndAlso memberType.IsReferenceType
        End Function

        Private Shared Function IsBackingField(field As FieldSymbol) As Boolean
            Return TypeOf field.AssociatedSymbol Is PropertySymbol
        End Function

        Private Shared Function IsAutoLike([property] As PropertySymbol) As Boolean
            If [property] Is Nothing OrElse [property].ParameterCount <> 0 Then
                Return False
            End If

            Dim source = TryCast([property].OriginalDefinition, SourcePropertySymbol)
            If source IsNot Nothing Then
                Return source.IsAutoProperty
            End If

            Return TypeOf [property].OriginalDefinition Is SynthesizedRecordPositionalPropertySymbol
        End Function

        Private Function SlotFor(member As Symbol) As MemberSlot
            member = Canonical(member)
            Dim isShared = member.IsShared
            Return New MemberSlot(Nothing, isShared, {member})
        End Function

        Private Function Canonical(member As Symbol) As Symbol
            If member Is Nothing OrElse _method Is Nothing OrElse _method.ContainingType Is Nothing Then
                Return member
            End If

            If member.ContainingType IsNot Nothing AndAlso member.ContainingType.OriginalDefinition.Equals(_method.ContainingType.OriginalDefinition) Then
                For Each candidate In _method.ContainingType.GetMembers(member.Name)
                    If candidate.Kind = member.Kind Then
                        Return candidate
                    End If
                Next
            End If

            Return member
        End Function

        Private Function SlotForReceiver(member As Symbol, receiver As Symbol) As MemberSlot
            If member.IsShared Then
                Return New MemberSlot(Nothing, True, {member})
            End If

            Return New MemberSlot(receiver, False, {member})
        End Function

        Private Sub MirrorBackingField(slot As MemberSlot, value As FlowNullability)
            If slot Is Nothing OrElse slot.Depth <> 1 Then
                Return
            End If

            Dim field = TryCast(slot.LeafSymbol, FieldSymbol)
            Dim [property] = TryCast(If(field Is Nothing, Nothing, field.AssociatedSymbol), PropertySymbol)
            If [property] Is Nothing Then
                Return
            End If

            _members(New MemberSlot(slot.Receiver, slot.IsShared, {[property]})) = value
        End Sub

        Private Sub RestoreProvenInitializers(Optional snapshot As FlowSnapshot = Nothing)
            Dim cached = LookupInitializerCache()
            If cached Is Nothing Then
                Return
            End If

            For Each pair In cached
                If pair.Value <> FlowNullability.NotNull OrElse WasWrittenAfterInitializer(pair.Key) Then
                    Continue For
                End If

                If snapshot Is Nothing Then
                    _members(pair.Key) = FlowNullability.NotNull
                Else
                    snapshot.Members(pair.Key) = FlowNullability.NotNull
                End If
            Next
        End Sub

        Private Shared Function SyntaxInitializerIsNotNull(member As Symbol) As Boolean
            Dim field = TryCast(member, SourceFieldSymbol)
            Dim syntax As VisualBasicSyntaxNode = If(field Is Nothing, Nothing, field.EqualsValueOrAsNewInitOpt)
            If syntax Is Nothing Then
                Return False
            End If

            If syntax.Kind = SyntaxKind.AsNewClause Then
                Return True
            End If

            Dim equalsValue = TryCast(syntax, EqualsValueSyntax)
            Dim value = If(equalsValue Is Nothing, Nothing, equalsValue.Value)
            If value Is Nothing Then
                Return False
            End If

            If value.Kind = SyntaxKind.NothingLiteralExpression Then
                Return False
            End If

            Return value.Kind = SyntaxKind.StringLiteralExpression OrElse
                value.Kind = SyntaxKind.CharacterLiteralExpression OrElse
                value.Kind = SyntaxKind.NumericLiteralExpression OrElse
                value.Kind = SyntaxKind.TrueLiteralExpression OrElse
                value.Kind = SyntaxKind.FalseLiteralExpression
        End Function

        Private Function WasWrittenAfterInitializer(slot As MemberSlot) As Boolean
            Dim stamp = 0
            Return _memberWrites.TryGetValue(slot, stamp) AndAlso stamp > _initializerClock
        End Function

        Private Sub ApplyInitializers(publish As Boolean)
            Dim cached = LookupInitializerCache()
            If cached IsNot Nothing Then
                For Each pair In cached
                    _members(pair.Key) = pair.Value
                Next

                Return
            End If

            For Each initializer In BindInitializers()
                Visit(initializer)
            Next

            If publish Then
                PublishInitializerCache()
            End If
        End Sub

        ''' <summary>
        ''' The initializers a constructor of <paramref name="method"/>'s type runs, bound for dependency discovery only.
        ''' The shared initializer cache is neither read nor written, so discovery cannot change which bound initializers
        ''' an analysis observes.
        ''' </summary>
        Private Shared Function BindInitializersForDiscovery(method As MethodSymbol, bag As BindingDiagnosticBag) As ImmutableArray(Of BoundInitializer)
            Dim source = TryCast(method.ContainingType, SourceMemberContainerTypeSymbol)
            If source Is Nothing OrElse source.IsScriptClass Then
                Return ImmutableArray(Of BoundInitializer).Empty
            End If

            Dim syntax = If(method.IsShared, source.StaticInitializers, source.InstanceInitializers)
            If syntax.IsDefaultOrEmpty Then
                Return ImmutableArray(Of BoundInitializer).Empty
            End If

            Return Binder.BindFieldAndPropertyInitializers(source, syntax, Nothing, bag)
        End Function

        Private Function BindInitializers() As ImmutableArray(Of BoundInitializer)
            Dim source = TryCast(_method.ContainingType, SourceMemberContainerTypeSymbol)
            If source Is Nothing OrElse source.IsScriptClass Then
                Return ImmutableArray(Of BoundInitializer).Empty
            End If

            Dim stored = Facts.GetOrCreateValue(_method.DeclaringCompilation)
            Dim key = InitializerKey()
            Dim cached As ImmutableArray(Of BoundInitializer) = Nothing
            SyncLock stored
                If stored.InitializersBound.TryGetValue(key, cached) Then
                    Return cached
                End If
            End SyncLock

            Dim syntax = If(_method.IsShared, source.StaticInitializers, source.InstanceInitializers)
            If syntax.IsDefaultOrEmpty Then
                cached = ImmutableArray(Of BoundInitializer).Empty
            Else
                Dim bag = BindingDiagnosticBag.GetInstance(withDiagnostics:=True, withDependencies:=False)
                Try
                    cached = Binder.BindFieldAndPropertyInitializers(source, syntax, Nothing, bag)
                Finally
                    bag.Free()
                End Try
            End If

            SyncLock stored
                stored.InitializersBound(key) = cached
            End SyncLock

            Return cached
        End Function

        Private Function InitializerKey() As Symbol
            Return _method.ContainingType
        End Function

        Private Function LookupInitializerCache() As Dictionary(Of MemberSlot, FlowNullability)
            If _method.DeclaringCompilation Is Nothing OrElse _method.ContainingType Is Nothing Then
                Return Nothing
            End If

            Dim stored = Facts.GetOrCreateValue(_method.DeclaringCompilation)
            Dim found As Dictionary(Of MemberSlot, FlowNullability) = Nothing
            Dim key = If(_method.IsShared, DirectCast(_method, Symbol), _method.ContainingType)
            SyncLock stored
                stored.Initializers.TryGetValue(key, found)
            End SyncLock

            Return found
        End Function

        Private Sub PublishInitializerCache()
            If _method.DeclaringCompilation Is Nothing Then
                Return
            End If

            Dim copy As New Dictionary(Of MemberSlot, FlowNullability)()
            For Each pair In _members
                If pair.Key.Receiver Is Nothing Then
                    copy(pair.Key) = pair.Value
                End If
            Next

            Dim stored = Facts.GetOrCreateValue(_method.DeclaringCompilation)
            SyncLock stored
                stored.Initializers(If(_method.IsShared, DirectCast(_method, Symbol), _method.ContainingType)) = copy
            End SyncLock
        End Sub

        Private Sub PublishSummary()
            If _method.DeclaringCompilation Is Nothing Then
                Return
            End If

            Dim stored = Facts.GetOrCreateValue(_method.DeclaringCompilation)
            Dim established As HashSet(Of Symbol) = Nothing
            Dim completes = _normalExits.Count > 0
            If completes Then
                Dim first = True
                For Each wayOut In _normalExits
                    Dim here As New HashSet(Of Symbol)()
                    For Each pair In wayOut.Snapshot.Members
                        If pair.Value = FlowNullability.NotNull AndAlso pair.Key.Receiver Is Nothing AndAlso pair.Key.Depth = 1 Then
                            here.Add(pair.Key.LeafSymbol)
                        End If
                    Next

                    If first Then
                        established = here
                        first = False
                    Else
                        established.IntersectWith(here)
                    End If
                Next
            End If

            If established Is Nothing Then
                established = New HashSet(Of Symbol)()
            End If

            SyncLock stored
                stored.Established(_method) = established
                stored.Completes(_method) = completes
                If _summaryEntered Then
                    stored.LeaveSummary(_method)
                    _summaryEntered = False
                End If
            End SyncLock
        End Sub

        Private Function ReadSummary(method As MethodSymbol) As HashSet(Of Symbol)
            Dim completes As Boolean
            Return ReadSummary(method, completes)
        End Function

        Private Function ReadSummary(method As MethodSymbol, ByRef completes As Boolean) As HashSet(Of Symbol)
            completes = True
            If method Is Nothing OrElse method.DeclaringCompilation Is Nothing Then
                Return New HashSet(Of Symbol)()
            End If

            Dim stored = Facts.GetOrCreateValue(method.DeclaringCompilation)
            Dim established As HashSet(Of Symbol) = Nothing
            SyncLock stored
                If stored.Established.TryGetValue(method, established) Then
                    stored.Completes.TryGetValue(method, completes)
                    Return established
                End If

                If Not stored.TryEnterSummary(method) Then
                    ' Only this thread's own summaries form a Me.New cycle.
                    Return New HashSet(Of Symbol)()
                End If
            End SyncLock

            Dim binding = BindingDiagnosticBag.GetInstance(withDiagnostics:=True, withDependencies:=False)
            Dim diagnostics = DiagnosticBag.GetInstance()
            Try
                Dim body = method.GetBoundMethodBody(Nothing, binding)
                If body IsNot Nothing Then
                    Dim walker = New NullableFlowAnalysis(method, diagnostics, _project)
                    walker._summaryOnly = True
                    walker._cancellationToken = _cancellationToken
                    walker.Prepare(body)
                    walker.BeginPass()
                    walker.Visit(body)
                    walker.FinishPass()
                End If

                SyncLock stored
                    If stored.Established.TryGetValue(method, established) Then
                        stored.Completes.TryGetValue(method, completes)
                        Return established
                    End If
                End SyncLock
            Finally
                SyncLock stored
                    stored.LeaveSummary(method)
                    If Not stored.Established.ContainsKey(method) Then
                        stored.Established(method) = New HashSet(Of Symbol)()
                        stored.Completes(method) = True
                    End If
                End SyncLock

                diagnostics.Free()
                binding.Free()
            End Try

            Return New HashSet(Of Symbol)()
        End Function

        Private Shared Function HasMemberContract(method As MethodSymbol) As Boolean
            If method Is Nothing Then
                Return False
            End If

            Return Not method.NotNullMembers.IsDefaultOrEmpty OrElse
                Not method.NotNullWhenTrueMembers.IsDefaultOrEmpty OrElse
                Not method.NotNullWhenFalseMembers.IsDefaultOrEmpty
        End Function

        Private Function ContractCycle(caller As MethodSymbol, callee As MethodSymbol) As Boolean
            If Not HasMemberContract(caller) OrElse Not HasMemberContract(callee) Then
                Return False
            End If

            Dim seen As New HashSet(Of MethodSymbol)()
            Dim pending As New Stack(Of MethodSymbol)()
            pending.Push(callee)
            While pending.Count > 0
                Dim current = pending.Pop()
                If Not seen.Add(current) Then
                    Continue While
                End If

                If current.Equals(caller) Then
                    Return True
                End If

                For Each nextMethod In MemberContractCallees(current)
                    pending.Push(nextMethod)
                Next
            End While

            Return False
        End Function

        Private Function MemberContractCallees(method As MethodSymbol) As ImmutableArray(Of MethodSymbol)
            If method Is Nothing OrElse method.DeclaringCompilation Is Nothing OrElse Not TypeOf method Is SourceMethodSymbol Then
                Return ImmutableArray(Of MethodSymbol).Empty
            End If

            Dim stored = Facts.GetOrCreateValue(method.DeclaringCompilation)
            Dim cached As ImmutableArray(Of MethodSymbol) = Nothing
            SyncLock stored
                If stored.ContractCallees.TryGetValue(method, cached) Then
                    Return cached
                End If
            End SyncLock

            cached = ImmutableArray(Of MethodSymbol).Empty
            ' X-1: bind the executable implementation part of a partial method, never its definition part.
            Dim executable = ExecutableMethod(method)
            Dim binding = BindingDiagnosticBag.GetInstance(withDiagnostics:=True, withDependencies:=False)
            Try
                Dim body = If(executable Is Nothing, Nothing, executable.GetBoundMethodBody(Nothing, binding))
                If body IsNot Nothing Then
                    Dim walker As New ContractCalleeWalker()
                    walker.Visit(body)
                    cached = walker.Callees.Distinct().ToImmutableArray()
                End If
            Finally
                binding.Free()
            End Try

            SyncLock stored
                stored.ContractCallees(method) = cached
            End SyncLock

            Return cached
        End Function

        Private Sub NoteByRefMember(argument As BoundExpression)
            Dim slot = TryBuildSlot(argument)
            If slot Is Nothing Then
                Return
            End If

            ' A ByRef argument can clear the member without an assignment in this method.
            AssignMember(slot, FlowNullability.MaybeNull, argument, report:=False)
            _userMayHaveMutated = True
        End Sub

        Private Sub NoteCalleeEffects(method As MethodSymbol, receiver As BoundExpression, ByRef whenTrue As FlowSnapshot, ByRef whenFalse As FlowSnapshot, compilerGenerated As Boolean)
            If method Is Nothing OrElse whenTrue Is Nothing OrElse whenFalse Is Nothing Then
                Return
            End If

            If IsConstructor(_method) AndAlso Not compilerGenerated AndAlso Not IsConstructor(method) Then
                ' A user call can mutate members indirectly. The base or Me constructor call
                ' is the prologue and does not by itself undo an initializer.
                _userMayHaveMutated = True
            End If

            If _method.IsShared AndAlso IsConstructor(_method) Then
                SetSnapshot(MergeSnapshots(whenTrue, whenFalse))
                If Not _userMayHaveMutated Then
                    RestoreProvenInitializers()
                End If

                OverlayOurMembers(whenTrue)
                OverlayOurMembers(whenFalse)
            End If

            ' Only the chained base-constructor call ends the constructor prologue: an explicit or implicit MyBase.New binds a
            ' MyBase receiver. Object creation has no instance receiver, including creation evaluated while the initializers
            ' themselves are analyzed. Clearing the guard first applies the initializers exactly once.
            If _applyInitializersAfterBase AndAlso IsConstructor(method) AndAlso Not IsSameTypeConstructor(method) AndAlso ReceiverIsInstance(receiver) Then
                _applyInitializersAfterBase = False
                SetSnapshot(MergeSnapshots(whenTrue, whenFalse))
                ApplyInitializers(publish:=Not _summaryOnly AndAlso Not _captureOnly)
                OverlayOurMembers(whenTrue)
                OverlayOurMembers(whenFalse)
                _initializerClock = _writeClock
                _initializersApplied = True
            End If

            If IsConstructor(_method) AndAlso IsSameTypeConstructor(method) AndAlso ReceiverIsInstance(receiver) Then
                Dim completes As Boolean
                Dim established = ReadSummary(method, completes)
                If Not completes Then
                    whenTrue = Unreachable()
                    whenFalse = Unreachable()
                    Return
                End If

                For Each member In established
                    SetMember(whenTrue, SlotFor(member), FlowNullability.NotNull)
                    SetMember(whenFalse, SlotFor(member), FlowNullability.NotNull)
                Next
            End If

            If SameMethod(method, _method) OrElse Not whenTrue.Reachable OrElse ContractCycle(_method, method) Then
                Return
            End If

            ApplyUnconditionalMembers(method, receiver, whenTrue)
            ApplyUnconditionalMembers(method, receiver, whenFalse)
            ApplyConditionalMembers(method, receiver, whenTrue, sense:=True)
            ApplyConditionalMembers(method, receiver, whenFalse, sense:=False)
        End Sub

        Private Sub ApplyUnconditionalMembers(method As MethodSymbol, receiver As BoundExpression)
            ApplyUnconditionalMembers(method, receiver, snapshot:=Nothing)
        End Sub

        Private Sub ApplyUnconditionalMembers(method As MethodSymbol, receiver As BoundExpression, snapshot As FlowSnapshot)
            For Each member In ResolvedMembers(method, method.NotNullMembers)
                Dim slot = ContractSlot(member, receiver)
                If slot Is Nothing Then
                    Continue For
                End If

                If snapshot Is Nothing Then
                    _members(slot) = FlowNullability.NotNull
                Else
                    SetMember(snapshot, slot, FlowNullability.NotNull)
                End If
            Next
        End Sub

        Private Sub ApplyConditionalMembers(method As MethodSymbol, receiver As BoundExpression, snapshot As FlowSnapshot, sense As Boolean)
            If snapshot Is Nothing OrElse Not snapshot.Reachable Then
                Return
            End If

            Dim names = If(sense, method.NotNullWhenTrueMembers, method.NotNullWhenFalseMembers)
            For Each member In ResolvedMembers(method, names)
                Dim slot = ContractSlot(member, receiver)
                If slot IsNot Nothing Then
                    SetMember(snapshot, slot, FlowNullability.NotNull)
                End If
            Next
        End Sub

        Private Sub ApplyPendingContracts(target As Symbol)
            If _pendingContracts Is Nothing OrElse target Is Nothing Then
                Return
            End If

            For Each member In _pendingContracts
                If Not member.IsShared Then
                    _members(SlotForReceiver(member, target)) = FlowNullability.NotNull
                End If
            Next

            _pendingContracts = Nothing
        End Sub

        Private Function ContractSlot(member As Symbol, receiver As BoundExpression) As MemberSlot
            If member Is Nothing Then
                Return Nothing
            End If

            If member.IsShared Then
                Return SlotFor(member)
            End If

            If ReceiverIsInstance(receiver) Then
                Return SlotFor(member)
            End If

            Dim symbol = TrackedSymbol(receiver)
            If symbol Is Nothing OrElse Not IsReceiverSymbol(symbol) Then
                Return Nothing
            End If

            Return SlotForReceiver(member, symbol)
        End Function

        Private Shared Sub SetMember(snapshot As FlowSnapshot, slot As MemberSlot, value As FlowNullability)
            If snapshot IsNot Nothing AndAlso snapshot.Reachable AndAlso slot IsNot Nothing Then
                snapshot.Members(slot) = value
            End If
        End Sub

        Private Sub OverlayOurMembers(snapshot As FlowSnapshot)
            If snapshot Is Nothing OrElse Not snapshot.Reachable Then
                Return
            End If

            For Each pair In _members
                If pair.Key.Receiver Is Nothing Then
                    snapshot.Members(pair.Key) = pair.Value
                End If
            Next
        End Sub

        Private Sub CheckConstructorExits()
            If _summaryOnly Then
                Return
            End If

            For Each wayOut In _normalExits
                If _method.IsShared AndAlso Not _userMayHaveMutated Then
                    RestoreProvenInitializers(wayOut.Snapshot)
                End If

                For Each member In _method.ContainingType.GetMembers()
                    If Not IsObligation(member) Then
                        Continue For
                    End If

                    If MemberState(wayOut.Snapshot, SlotFor(member)) = FlowNullability.NotNull Then
                        Continue For
                    End If

                    If Not _userMayHaveMutated AndAlso Not WasWrittenAfterInitializer(SlotFor(member)) AndAlso SyntaxInitializerIsNotNull(member) Then
                        Continue For
                    End If

                    Dim syntax = If(_method.IsImplicitlyDeclared, MemberSyntax(member), wayOut.Syntax)
                    Report(ERRID.WRN_UninitializedNonNullableMember, syntax, member.Name)
                Next
            Next
        End Sub

        Private Sub CheckValuePostconditions()
            If _summaryOnly OrElse _initializerPass OrElse _method Is Nothing Then
                Return
            End If

            If HasContract(_method.FlowAnalysisAnnotations, FlowAnalysisAnnotations.DoesNotReturn) Then
                For Each wayOut In _normalExits
                    Report(ERRID.WRN_ShouldNotReturn, If(wayOut.Syntax, If(_body Is Nothing, Nothing, _body.Syntax)))
                Next
            End If

            For Each wayOut In _normalExits
                For Each parameter In _method.Parameters
                    If parameter.IsMe OrElse Not IsTrackedReference(parameter) Then
                        Continue For
                    End If

                    Dim state = SnapshotState(wayOut.Snapshot, parameter)
                    If HasContract(parameter.FlowAnalysisAnnotations, FlowAnalysisAnnotations.NotNull) AndAlso state <> FlowNullability.NotNull Then
                        Report(ERRID.WRN_ParameterDisallowsNull, If(wayOut.Syntax, _body.Syntax), parameter.Name)
                    End If

                    If parameter.IsByRef Then
                        ReportConditionalParameter(parameter, wayOut, state)
                    End If

                    ReportParameterRelation(parameter, wayOut, state)
                Next

                ReportReturnRelation(wayOut)
            Next
        End Sub

        Private Sub ReportConditionalParameter(parameter As ParameterSymbol, wayOut As NormalExit, state As FlowNullability)
            Dim annotations = parameter.FlowAnalysisAnnotations
            Dim trueRequired = wayOut.Sense = ExitSense.WhenTrue OrElse wayOut.Sense = ExitSense.UnknownBoolean
            Dim falseRequired = wayOut.Sense = ExitSense.WhenFalse OrElse wayOut.Sense = ExitSense.UnknownBoolean
            Dim declaredNotNull = AnnotationOf(parameter) = NullableAnnotation.NotAnnotated
            If trueRequired AndAlso HasContract(annotations, FlowAnalysisAnnotations.NotNullWhenTrue) AndAlso state <> FlowNullability.NotNull Then
                Report(ERRID.WRN_ParameterConditionallyDisallowsNull, If(wayOut.Syntax, _body.Syntax), parameter.Name, "True")
            End If

            If falseRequired AndAlso HasContract(annotations, FlowAnalysisAnnotations.NotNullWhenFalse) AndAlso state <> FlowNullability.NotNull Then
                Report(ERRID.WRN_ParameterConditionallyDisallowsNull, If(wayOut.Syntax, _body.Syntax), parameter.Name, "False")
            End If

            If trueRequired AndAlso HasContract(annotations, FlowAnalysisAnnotations.MaybeNullWhenFalse) AndAlso declaredNotNull AndAlso state <> FlowNullability.NotNull Then
                Report(ERRID.WRN_ParameterConditionallyDisallowsNull, If(wayOut.Syntax, _body.Syntax), parameter.Name, "True")
            End If

            If falseRequired AndAlso HasContract(annotations, FlowAnalysisAnnotations.MaybeNullWhenTrue) AndAlso declaredNotNull AndAlso state <> FlowNullability.NotNull Then
                Report(ERRID.WRN_ParameterConditionallyDisallowsNull, If(wayOut.Syntax, _body.Syntax), parameter.Name, "False")
            End If
        End Sub

        Private Sub ReportParameterRelation(parameter As ParameterSymbol, wayOut As NormalExit, state As FlowNullability)
            If parameter.NotNullIfParameterNotNull.IsEmpty OrElse state = FlowNullability.NotNull Then
                Return
            End If

            For Each input In _method.Parameters
                If input.IsMe OrElse Not NamesMatch(parameter.NotNullIfParameterNotNull, input.Name) Then
                    Continue For
                End If

                If Not OriginalObligates(wayOut, input) OrElse OutputPreserves(wayOut, parameter, input) Then
                    Continue For
                End If

                Report(ERRID.WRN_ParameterNotNullIfNotNull, If(wayOut.Syntax, _body.Syntax), parameter.Name, input.Name)
            Next
        End Sub

        Private Sub ReportReturnRelation(wayOut As NormalExit)
            If Not wayOut.HasReturn OrElse wayOut.ReturnState = FlowNullability.NotNull OrElse _method.ReturnNotNullIfParameterNotNull.IsEmpty Then
                Return
            End If

            For Each input In _method.Parameters
                If input.IsMe OrElse Not NamesMatch(_method.ReturnNotNullIfParameterNotNull, input.Name) Then
                    Continue For
                End If

                If Not OriginalObligates(wayOut, input) OrElse (wayOut.Preserved IsNot Nothing AndAlso wayOut.Preserved.Contains(input)) Then
                    Continue For
                End If

                Report(ERRID.WRN_ReturnNotNullIfNotNull, If(wayOut.Syntax, _body.Syntax), input.Name)
            Next
        End Sub

        Private Sub ValidateParameterContractNames()
            If _summaryOnly OrElse _initializerPass OrElse _method Is Nothing OrElse _method.IsImplicitlyDeclared Then
                Return
            End If

            Dim names = _method.ReturnNotNullIfParameterNotNull
            If Not names.IsEmpty Then
                ReportUnknownParameterNames(names, If(_body Is Nothing, Nothing, _body.Syntax))
            End If

            For Each parameter In _method.Parameters
                If Not parameter.NotNullIfParameterNotNull.IsEmpty Then
                    ReportUnknownParameterNames(parameter.NotNullIfParameterNotNull, If(_body Is Nothing, Nothing, _body.Syntax))
                End If
            Next
        End Sub

        Private Sub ReportUnknownParameterNames(names As ImmutableHashSet(Of String), syntax As SyntaxNode)
            For Each name In names
                Dim found = False
                For Each parameter In _method.Parameters
                    If Not parameter.IsMe AndAlso String.Equals(parameter.Name, name, StringComparison.Ordinal) Then
                        found = True
                        Exit For
                    End If
                Next

                If Not found Then
                    Report(ERRID.WRN_BadNullableParameterName, syntax, name)
                End If
            Next
        End Sub

        Private Shared Function NamesMatch(names As ImmutableHashSet(Of String), parameterName As String) As Boolean
            If names.IsEmpty OrElse parameterName Is Nothing Then
                Return False
            End If

            For Each name In names
                If String.Equals(name, parameterName, StringComparison.Ordinal) Then
                    Return True
                End If
            Next

            Return False
        End Function

        Private Shared Function SnapshotState(snapshot As FlowSnapshot, symbol As Symbol) As FlowNullability
            Dim state As FlowNullability
            If snapshot IsNot Nothing AndAlso snapshot.Slots IsNot Nothing AndAlso snapshot.Slots.TryGetValue(symbol, state) Then
                Return state
            End If

            Return FlowNullability.MaybeNull
        End Function

        Private Function FunctionReturnState(snapshot As FlowSnapshot) As FlowNullability
            If snapshot IsNot Nothing AndAlso snapshot.Slots IsNot Nothing Then
                For Each pair In snapshot.Slots
                    Dim local = TryCast(pair.Key, LocalSymbol)
                    If local IsNot Nothing AndAlso local.IsFunctionValue Then
                        Return pair.Value
                    End If
                Next
            End If

            Return FlowNullability.MaybeNull
        End Function

        Private Shared Function HasConditionalOutput(annotations As FlowAnalysisAnnotations) As Boolean
            Return HasContract(annotations, FlowAnalysisAnnotations.NotNullWhenTrue) OrElse
                HasContract(annotations, FlowAnalysisAnnotations.NotNullWhenFalse) OrElse
                HasContract(annotations, FlowAnalysisAnnotations.MaybeNullWhenTrue) OrElse
                HasContract(annotations, FlowAnalysisAnnotations.MaybeNullWhenFalse)
        End Function

        Private Sub CheckMemberContracts()
            If _summaryOnly OrElse _initializerPass Then
                Return
            End If

            For Each wayOut In _normalExits
                For Each member In ResolvedMembers(_method, _method.NotNullMembers)
                    If MemberState(wayOut.Snapshot, SlotFor(member)) <> FlowNullability.NotNull Then
                        Report(ERRID.WRN_MemberContractNotSatisfied, If(wayOut.Syntax, MemberSyntax(_method)), member.Name)
                    End If
                Next

                Dim trueRequired = wayOut.Sense = ExitSense.WhenTrue OrElse wayOut.Sense = ExitSense.UnknownBoolean
                Dim falseRequired = wayOut.Sense = ExitSense.WhenFalse OrElse wayOut.Sense = ExitSense.UnknownBoolean
                If trueRequired Then
                    For Each member In ResolvedMembers(_method, _method.NotNullWhenTrueMembers)
                        If MemberState(wayOut.Snapshot, SlotFor(member)) <> FlowNullability.NotNull Then
                            Report(ERRID.WRN_MemberContractNotSatisfiedWhen, If(wayOut.Syntax, MemberSyntax(_method)), member.Name, "True")
                        End If
                    Next
                End If

                If falseRequired Then
                    For Each member In ResolvedMembers(_method, _method.NotNullWhenFalseMembers)
                        If MemberState(wayOut.Snapshot, SlotFor(member)) <> FlowNullability.NotNull Then
                            Report(ERRID.WRN_MemberContractNotSatisfiedWhen, If(wayOut.Syntax, MemberSyntax(_method)), member.Name, "False")
                        End If
                    Next
                End If
            Next
        End Sub

        Private Shared Function MemberState(snapshot As FlowSnapshot, slot As MemberSlot) As FlowNullability
            Dim state As FlowNullability
            If snapshot IsNot Nothing AndAlso snapshot.Members IsNot Nothing AndAlso snapshot.Members.TryGetValue(slot, state) Then
                Return state
            End If

            Return FlowNullability.MaybeNull
        End Function

        Private Sub ValidateMemberNames()
            If _summaryOnly OrElse _initializerPass OrElse _method.DeclaringCompilation Is Nothing OrElse _method.IsImplicitlyDeclared Then
                Return
            End If

            Dim seen As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            For Each attribute In ContractAttributes(_method)
                If Not IsMemberContractAttribute(attribute) Then
                    Continue For
                End If

                Dim names = AttributeMemberNames(attribute)
                If names.Count = 0 Then
                    Report(ERRID.WRN_BadNullableMemberName, AttributeSyntax(attribute), "")
                    Continue For
                End If

                For Each name In names
                    If String.IsNullOrEmpty(name) Then
                        Report(ERRID.WRN_BadNullableMemberName, AttributeSyntax(attribute), "")
                        Continue For
                    End If

                    If Not seen.Add(name) Then
                        Report(ERRID.WRN_BadNullableMemberName, AttributeSyntax(attribute), name)
                        Continue For
                    End If

                    If ResolveMemberName(_method, name) Is Nothing Then
                        Report(ERRID.WRN_BadNullableMemberName, AttributeSyntax(attribute), name)
                    End If
                Next
            Next
        End Sub

        Private Shared Function ContractAttributes(method As MethodSymbol) As List(Of VisualBasicAttributeData)
            Dim result As New List(Of VisualBasicAttributeData)()
            result.AddRange(method.GetAttributes())
            Dim [property] = TryCast(method.AssociatedSymbol, PropertySymbol)
            If [property] IsNot Nothing Then
                result.AddRange([property].GetAttributes())
            End If

            Return result
        End Function

        Private Shared Function IsMemberContractAttribute(attribute As VisualBasicAttributeData) As Boolean
            Dim name = If(attribute Is Nothing OrElse attribute.AttributeClass Is Nothing, Nothing, attribute.AttributeClass.Name)
            Return name = "MemberNotNullAttribute" OrElse name = "MemberNotNullWhenAttribute"
        End Function

        Private Shared Function AttributeMemberNames(attribute As VisualBasicAttributeData) As List(Of String)
            Dim names As New List(Of String)()
            If attribute Is Nothing OrElse attribute.CommonConstructorArguments.IsDefaultOrEmpty Then
                Return names
            End If

            Dim start = 0
            If attribute.AttributeClass IsNot Nothing AndAlso attribute.AttributeClass.Name.StartsWith("MemberNotNullWhen", StringComparison.Ordinal) Then
                start = 1
            End If

            If start >= attribute.CommonConstructorArguments.Length Then
                Return names
            End If

            Dim payload = attribute.CommonConstructorArguments(start)
            CollectNames(payload, names)
            Return names
        End Function

        Private Shared Sub CollectNames(argument As TypedConstant, names As List(Of String))
            If argument.Kind = TypedConstantKind.Array Then
                For Each item In argument.Values
                    CollectNames(item, names)
                Next

                Return
            End If

            Dim name = TryCast(argument.ValueInternal, String)
            names.Add(If(name, ""))
        End Sub

        Private Shared Function AttributeSyntax(attribute As VisualBasicAttributeData) As SyntaxNode
            Dim reference = attribute.ApplicationSyntaxReference
            If reference Is Nothing Then
                Return Nothing
            End If

            Return reference.GetSyntax()
        End Function

        Private Shared Function ResolveMemberName(method As MethodSymbol, name As String) As Symbol
            If method Is Nothing OrElse String.IsNullOrEmpty(name) OrElse method.ContainingType Is Nothing Then
                Return Nothing
            End If

            Dim current As NamedTypeSymbol = method.ContainingType
            While current IsNot Nothing
                Dim matched As Symbol = Nothing
                Dim blocked = False
                For Each member In current.GetMembers()
                    If Not String.Equals(member.Name, name, StringComparison.OrdinalIgnoreCase) Then
                        Continue For
                    End If

                    Dim field = TryCast(member, FieldSymbol)
                    Dim [property] = TryCast(member, PropertySymbol)
                    If field Is Nothing AndAlso ([property] Is Nothing OrElse [property].ParameterCount <> 0) Then
                        blocked = True
                        Continue For
                    End If

                    If method.IsShared AndAlso Not member.IsShared Then
                        blocked = True
                        Continue For
                    End If

                    If Not IsMemberAccessible(method, member) Then
                        blocked = True
                        Continue For
                    End If

                    matched = member
                    Exit For
                Next

                If matched IsNot Nothing Then
                    Return matched
                End If

                If blocked Then
                    Return Nothing
                End If

                current = current.BaseTypeNoUseSiteDiagnostics
            End While

            Return Nothing
        End Function

        Private Function ResolvedMembers(method As MethodSymbol, names As ImmutableArray(Of String)) As List(Of Symbol)
            Dim result As New List(Of Symbol)()
            If method Is Nothing OrElse names.IsDefaultOrEmpty Then
                Return result
            End If

            For Each name In names
                Dim member = ResolveMemberOn(method, name)
                If member IsNot Nothing AndAlso Not result.Contains(member) Then
                    result.Add(member)
                End If
            Next

            Return result
        End Function

        Private Shared Function ResolveMemberOn(method As MethodSymbol, name As String) As Symbol
            Return ResolveMemberName(method, name)
        End Function

        Private Shared Function IsMemberAccessible(method As MethodSymbol, member As Symbol) As Boolean
            If member.DeclaredAccessibility = Accessibility.Private Then
                Return member.ContainingType.OriginalDefinition.Equals(method.ContainingType.OriginalDefinition)
            End If

            Return True
        End Function

        ''' <summary>
        ''' X-1: the method whose body executes for a call bound to <paramref name="method"/>. A call to a partial method
        ''' binds to its definition part, whose empty block is never bound or emitted; the body that runs is the
        ''' implementation part. A partial method without an implementation has no executable body, because the compiler
        ''' removes its calls, so the result is Nothing. Any other method is returned unchanged.
        ''' </summary>
        Private Shared Function ExecutableMethod(method As MethodSymbol) As MethodSymbol
            Dim source = TryCast(method, SourceMemberMethodSymbol)
            If source IsNot Nothing AndAlso source.IsPartialDefinition Then
                Return source.SourcePartialImplementation
            End If

            Return method
        End Function

        Private Shared Function SameMethod(left As MethodSymbol, right As MethodSymbol) As Boolean
            If left Is Nothing OrElse right Is Nothing Then
                Return False
            End If

            Return left.OriginalDefinition.Equals(right.OriginalDefinition)
        End Function

        Private Sub Report(code As ERRID, syntax As SyntaxNode, ParamArray args As Object())
            If _summaryOnly OrElse _captureOnly OrElse syntax Is Nothing OrElse syntax.SyntaxTree Is Nothing OrElse Not WarningsEnabled(syntax) Then
                Return
            End If

            Dim location = syntax.GetLocation()
            Dim key = CInt(code).ToString(CultureInfo.InvariantCulture) & ":" & location.SourceSpan.Start.ToString(CultureInfo.InvariantCulture) & ":" & String.Join("|", args)
            If Not _reported.Add(key) Then
                Return
            End If

            _diagnostics.Add(New VBDiagnostic(ErrorFactory.ErrorInfo(code, args), location))
        End Sub

        Private Shared Function MemberSyntax(member As Symbol) As SyntaxNode
            Dim location = member.Locations.FirstOrDefault()
            If location Is Nothing OrElse location.SourceTree Is Nothing Then
                Return Nothing
            End If

            Return location.SourceTree.GetRoot().FindNode(location.SourceSpan)
        End Function

        Private NotInheritable Class CaptureWalker
            Inherits BoundTreeWalkerWithStackGuard

            Private ReadOnly _owner As MethodSymbol
            Private ReadOnly _captured As HashSet(Of Symbol)

            Friend Sub New(owner As MethodSymbol, captured As HashSet(Of Symbol))
                _owner = owner
                _captured = captured
            End Sub

            Public Overrides Function VisitLocal(node As BoundLocal) As BoundNode
                If node.LocalSymbol IsNot Nothing AndAlso node.LocalSymbol.ContainingSymbol Is _owner Then
                    _captured.Add(node.LocalSymbol)
                End If

                Return Nothing
            End Function

            Public Overrides Function VisitParameter(node As BoundParameter) As BoundNode
                If node.ParameterSymbol IsNot Nothing AndAlso node.ParameterSymbol.ContainingSymbol Is _owner Then
                    _captured.Add(node.ParameterSymbol)
                End If

                Return Nothing
            End Function
        End Class
    End Class

End Namespace
