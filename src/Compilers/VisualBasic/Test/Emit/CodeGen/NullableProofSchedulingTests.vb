' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Generic
Imports System.Linq
Imports System.Threading
Imports System.Threading.Tasks
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-2O.2: body proofs are scheduled over strongly connected components and evaluated by a worklist fixpoint, so a
    ''' proof does not depend on which method an analysis entered first, recursion is not proportional to the call chain,
    ''' and a ring is not re-walked once per entry.
    ''' </summary>
    Public Class NullableProofSchedulingTests
        Inherits BasicTestBase

        ' R0 guards the value it gets from R1, so every member of the ring returns a value.
        Private Const GuardedRing As String = "
Public Class R0
    Public Shared Function M(n As Integer) As String
        Dim r = R1.M(n)
        If r Is Nothing Then Return ""g""
        Return r
    End Function
End Class
Public Class R1
    Public Shared Function M(n As Integer) As String
        Return R2.M(n)
    End Function
End Class
Public Class R2
    Public Shared Function M(n As Integer) As String
        Return R3.M(n)
    End Function
End Class
Public Class R3
    Public Shared Function M(n As Integer) As String
        Return R0.M(n)
    End Function
End Class
"

        ' U0 to U2 form an unguarded ring; Q0 and Q1 form a second ring that calls the guarded ring from outside it.
        Private Const Components As String = "
Public Class U0
    Public Shared Function M(n As Integer) As String
        Return U1.M(n)
    End Function
End Class
Public Class U1
    Public Shared Function M(n As Integer) As String
        Return U2.M(n)
    End Function
End Class
Public Class U2
    Public Shared Function M(n As Integer) As String
        Return U0.M(n)
    End Function
End Class
Public Class Q0
    Public Shared Function M(n As Integer) As String
        Dim fromRing = R2.M(n)
        Return Q1.M(n)
    End Function
End Class
Public Class Q1
    Public Shared Function M(n As Integer) As String
        Return Q0.M(n - 1)
    End Function
End Class
Public Class Self
    Public Shared Function M(n As Integer) As String
        If n = 0 Then Return ""x""
        Return M(n - 1)
    End Function
End Class
Public Class T0
    Public Shared Function M(n As Integer) As String
        If n > 0 Then
            T1.M(n)
            Return Nothing
        End If
        Return ""x""
    End Function
End Class
Public Class T1
    Public Shared Function M(n As Integer) As String
        T0.M(n - 1)
        Throw New System.InvalidOperationException()
    End Function
End Class
Public Class P0
    Public Shared Sub M(ByRef s As String?, n As Integer)
        s = ""x""
        If n > 0 Then P1.M(s, n - 1)
    End Sub
End Class
Public Class P1
    Public Shared Function M(ByRef s As String?, n As Integer) As String
        P0.M(s, n)
        Return s
    End Function
End Class
"

        ' A's backward GoTo makes its return Nothing on the second pass. Cm reads A's proof inside the cycle.
        Private Const GotoCycle As String = "
Public Class G
    Public Shared Function A(flag As Boolean) As String
        Dim s As String = ""x""
L:
        If flag Then Return s
        s = Nothing
        If Cm(flag) Is Nothing Then Return ""y""
        GoTo L
    End Function
    Public Shared Function Cm(k As Boolean) As String
        Return A(Not k)
    End Function
End Class
"

        ' The only call that closes A -> B -> A follows a call that does not return.
        Private Const DeadCycle As String = "
Namespace Global.System.Diagnostics.CodeAnalysis
    <System.AttributeUsage(System.AttributeTargets.Method)>
    Public NotInheritable Class DoesNotReturnAttribute
        Inherits System.Attribute
    End Class
End Namespace
Public Class D
    <System.Diagnostics.CodeAnalysis.DoesNotReturn>
    Public Shared Sub Fail()
        Throw New System.InvalidOperationException()
    End Sub
    Public Shared Function A(n As Integer) As String
        If n > 0 Then
            Fail()
            Return B(n)
        End If
        Return Nothing
    End Function
    Public Shared Function B(n As Integer) As String
        Return A(n - 1)
    End Function
End Class
"

        <Fact>
        Public Sub GuardedRing_ProofIsIndependentOfTheEntry()
            ' Every member of the guarded ring returns a value, so the guard's input is not Nothing whichever member an
            ' analysis enters first. Before IDE-2O.2 the guard saw MaybeNull, because R0 was the member in progress.
            For Each entry In {"R0", "R1", "R2", "R3", "diagnostics"}
                Dim compilation = Compile(GuardedRing)
                Analyze(compilation, entry)
                Assert.Equal("NotNull", CallState(compilation, "R0", "R1.M(n)"))
                Assert.Empty(Warnings(compilation))
                Assert.True(FlowStates(compilation).All(Function(line) line.EndsWith(" NotNull", StringComparison.Ordinal)), String.Join(", ", FlowStates(compilation)))
            Next
        End Sub

        <Fact>
        Public Sub Components_GiveTheSameResultsInEveryEntryAndDeclarationOrder()
            Dim expected = Picture(Compile(GuardedRing, Components))
            Assert.Contains("BC42511 U0.M", expected)
            Assert.Contains("BC42511 U1.M", expected)
            Assert.Contains("BC42511 U2.M", expected)
            Assert.Contains("BC42511 Self.M", expected)
            Assert.DoesNotContain("BC42511 T0.M", expected)
            Assert.DoesNotContain("BC42511 R0.M", expected)
            For Each entry In {"U1", "Q1", "Q0", "T1", "P1", "R2", "diagnostics"}
                Dim compilation = Compile(GuardedRing, Components)
                Analyze(compilation, entry)
                Assert.Equal(expected, Picture(compilation))
                Assert.Equal(expected, Picture(Compile(Components, GuardedRing)))
                Assert.Equal(0, NullableFlowAnalysis.NestedProofSchedulingsForTesting(compilation))
            Next
        End Sub

        <Fact>
        Public Sub BackwardGoTo_IsWalkedToConvergence_InTheProof()
            Dim compilation = Compile(GotoCycle)
            Dim reported = Warnings(compilation)
            ' A's own analysis already re-walked the GoTo; Cm now reads a proof that saw the same back edge.
            Assert.Contains("BC42511 G.A", reported)
            Assert.Contains("BC42511 G.Cm", reported)
            Assert.Equal("MaybeNull", CallState(Compile(GotoCycle), "Cm", "A(Not k)"))
        End Sub

        <Fact>
        Public Sub CycleClosedOnlyByUnreachableCode_IsNotACycle()
            Dim compilation = Compile(DeadCycle)
            Assert.Equal({"BC42511 D.A"}, Warnings(compilation))
            Assert.Equal("NotNull", CallState(Compile(DeadCycle), "B", "A(n - 1)"))
        End Sub

        <Fact>
        Public Sub GuardedRing_ProofsAreNotRecomputedPerEntry()
            Const size = 40
            Dim compilation = Compile(Ring(size, guarded:=True))
            Dim walks = 0
            NullableFlowAnalysis.SetProofStartingForTesting(compilation, Sub(method As MethodSymbol) Interlocked.Increment(walks))
            Assert.Empty(Warnings(compilation))
            FlowStates(compilation)
            NullableFlowAnalysis.SetProofStartingForTesting(compilation, Nothing)
            Assert.InRange(walks, size, 4 * size)
        End Sub

        <Fact>
        Public Sub UnguardedRing_EveryMemberIsWalkedOnce()
            Const size = 40
            Dim compilation = Compile(Ring(size, guarded:=False))
            Dim walks = 0
            NullableFlowAnalysis.SetProofStartingForTesting(compilation, Sub(method As MethodSymbol) Interlocked.Increment(walks))
            Assert.Equal(size, Warnings(compilation).Length)
            NullableFlowAnalysis.SetProofStartingForTesting(compilation, Nothing)
            Assert.Equal(size, walks)
        End Sub

        <Fact>
        Public Sub CancelledProof_PublishesNothing_AndARerunMatchesAFreshCompilation()
            Dim expected = Picture(Compile(GuardedRing, Components))
            Dim compilation = Compile(GuardedRing, Components)
            Using source As New CancellationTokenSource()
                NullableFlowAnalysis.SetProofStartingForTesting(compilation, Sub(method As MethodSymbol) source.Cancel())
                Dim tree = compilation.SyntaxTrees.First()
                Dim model = compilation.GetSemanticModel(tree)
                Dim invocation = tree.GetRoot().DescendantNodes().OfType(Of InvocationExpressionSyntax)().First(Function(n) n.ToString() = "R1.M(n)")
                Assert.ThrowsAny(Of OperationCanceledException)(Sub() model.GetTypeInfo(invocation, source.Token))
                NullableFlowAnalysis.SetProofStartingForTesting(compilation, Nothing)
            End Using

            Assert.Equal(0, NullableFlowAnalysis.ThreadsWithBodiesInProgressForTesting(compilation))
            Assert.Equal(expected, Picture(compilation))
        End Sub

        <Fact>
        Public Sub ConcurrentAnalyses_MatchSequentialResults()
            Dim expected = Picture(Compile(GuardedRing, Components))
            For round = 1 To 5
                Dim compilation = Compile(GuardedRing, Components)
                Dim trees = compilation.SyntaxTrees.ToArray()
                Dim tasks = Enumerable.Range(0, 8).Select(
                    Function(i) Task.Run(Sub()
                                             Dim tree = trees(i Mod trees.Length)
                                             compilation.GetSemanticModel(tree).GetDiagnostics()
                                             FlowStatesOf(compilation, tree)
                                         End Sub)).ToArray()
                Task.WaitAll(tasks)
                Assert.Equal(0, NullableFlowAnalysis.ThreadsWithBodiesInProgressForTesting(compilation))
                Assert.Equal(expected, Picture(compilation))
            Next
        End Sub

        Private Shared Function Ring(size As Integer, guarded As Boolean) As String
            Dim builder As New System.Text.StringBuilder()
            builder.AppendLine("Public Class Ring")
            For index = 0 To size - 1
                Dim nextName = "M" & ((index + 1) Mod size).ToString()
                builder.AppendLine("    Public Shared Function M" & index.ToString() & "(n As Integer) As String")
                If guarded AndAlso index = 0 Then
                    builder.AppendLine("        Dim r = " & nextName & "(n)")
                    builder.AppendLine("        If r Is Nothing Then Return ""g""")
                    builder.AppendLine("        Return r")
                Else
                    builder.AppendLine("        Return " & nextName & "(n)")
                End If

                builder.AppendLine("    End Function")
            Next

            builder.AppendLine("End Class")
            Return builder.ToString()
        End Function

        Private Shared Sub Analyze(compilation As VisualBasicCompilation, entry As String)
            If entry = "diagnostics" Then
                compilation.GetDiagnostics()
                Return
            End If

            For Each tree In compilation.SyntaxTrees
                Dim model = compilation.GetSemanticModel(tree)
                For Each statement In tree.GetRoot().DescendantNodes().OfType(Of ReturnStatementSyntax)()
                    If statement.Expression IsNot Nothing AndAlso MemberAt(statement).StartsWith(entry & ".", StringComparison.Ordinal) Then
                        model.GetTypeInfo(statement.Expression)
                    End If
                Next
            Next
        End Sub

        Private Shared Function CallState(compilation As VisualBasicCompilation, member As String, text As String) As String
            For Each tree In compilation.SyntaxTrees
                Dim model = compilation.GetSemanticModel(tree)
                For Each invocation In tree.GetRoot().DescendantNodes().OfType(Of InvocationExpressionSyntax)()
                    If invocation.ToString() = text AndAlso (MemberAt(invocation).StartsWith(member & ".", StringComparison.Ordinal) OrElse MemberAt(invocation).EndsWith("." & member, StringComparison.Ordinal)) Then
                        Return model.GetTypeInfo(invocation).Nullability.FlowState.ToString()
                    End If
                Next
            Next

            Return "missing"
        End Function

        Private Shared Function Warnings(compilation As VisualBasicCompilation) As String()
            Return compilation.GetDiagnostics().
                Where(Function(d) d.Severity = DiagnosticSeverity.Warning).
                Select(Function(d) "BC" & d.Code.ToString() & " " & MemberAt(d.Location.SourceTree.GetRoot().FindNode(d.Location.SourceSpan))).
                OrderBy(Function(line) line, StringComparer.Ordinal).
                ToArray()
        End Function

        ''' <summary>The warnings, then the flow state of every returned expression in tree order.</summary>
        Private Shared Function Picture(compilation As VisualBasicCompilation) As String()
            Return Warnings(compilation).Concat(FlowStates(compilation).OrderBy(Function(line) line, StringComparer.Ordinal)).ToArray()
        End Function

        Private Shared Function FlowStates(compilation As VisualBasicCompilation) As String()
            Return compilation.SyntaxTrees.SelectMany(Function(tree) FlowStatesOf(compilation, tree)).ToArray()
        End Function

        Private Shared Function FlowStatesOf(compilation As VisualBasicCompilation, tree As SyntaxTree) As String()
            Dim model = compilation.GetSemanticModel(tree)
            Return tree.GetRoot().DescendantNodes().OfType(Of ReturnStatementSyntax)().
                Where(Function(statement) statement.Expression IsNot Nothing).
                Select(Function(statement) MemberAt(statement) & " " & statement.Expression.ToString() & " " & model.GetTypeInfo(statement.Expression).Nullability.FlowState.ToString()).
                ToArray()
        End Function

        Private Shared Function MemberAt(node As SyntaxNode) As String
            Dim method = node.AncestorsAndSelf().OfType(Of MethodBlockSyntax)().First()
            Dim type = method.Ancestors().OfType(Of TypeBlockSyntax)().First()
            Return type.BlockStatement.Identifier.ValueText & "." & method.SubOrFunctionStatement.Identifier.ValueText
        End Function

        Private Shared Function Compile(ParamArray sources As String()) As VisualBasicCompilation
            Dim options = TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable).WithConcurrentBuild(False)
            Dim parseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)
            Return CreateCompilationWithMscorlib40(sources.Select(Function(text, index) VisualBasicSyntaxTree.ParseText(text, parseOptions, path:="t" & index.ToString() & ".vb")).ToArray(), options:=options)
        End Function

    End Class

End Namespace
