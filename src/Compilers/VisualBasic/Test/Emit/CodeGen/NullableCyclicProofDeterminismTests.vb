' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Generic
Imports System.Linq
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-2M.1: a proof that reaches a recursion cycle depends on which bodies were in progress when it was computed.
    ''' The warnings for a cycle must not depend on the order in which its members are analyzed, whether that order comes
    ''' from the semantic-model queries an editor makes or from the threads of a concurrent build.
    ''' </summary>
    Public Class NullableCyclicProofDeterminismTests
        Inherits BasicTestBase

        ' A guards the value it gets from B, so A, and through it C and B, never returns Nothing.
        Private Shared ReadOnly AsymmetricRing As String() = {"
Public Class TA
    Public Shared Function A(n As Integer) As String
        Dim r = TB.B(n)
        If r Is Nothing Then Return ""a""
        Return r
    End Function
End Class
", "
Public Class TB
    Public Shared Function B(n As Integer) As String
        Return TC.C(n)
    End Function
End Class
", "
Public Class TC
    Public Shared Function C(n As Integer) As String
        Return TA.A(n)
    End Function
End Class
"}

        Private Shared ReadOnly GuardedRingWithOutsideCaller As String() = {"
Public Class R1
    Public Shared Function M(n As Integer) As String
        Dim r = R2.M(n)
        If r Is Nothing Then Return ""g""
        Return r
    End Function
End Class
", "
Public Class R2
    Public Shared Function M(n As Integer) As String
        Return R3.M(n)
    End Function
End Class
", "
Public Class R3
    Public Shared Function M(n As Integer) As String
        Return R4.M(n)
    End Function
End Class
", "
Public Class R4
    Public Shared Function M(n As Integer) As String
        Return R1.M(n)
    End Function
End Class
", "
Public Class Outside
    Public Shared Function Use() As Integer
        Return R3.M(1).Length
    End Function
End Class
"}

        ' Unguarded cycles: every member returns a call into its own cycle, so every member warns in every order.
        Private Shared ReadOnly FigureEight As String() = {"
Public Class Hub
    Public Shared Function H(n As Integer) As String
        Dim r = Lx.L1(n)
        If r Is Nothing Then Return Ly.L2(n)
        Return r
    End Function
End Class
", "
Public Class Lx
    Public Shared Function L1(n As Integer) As String
        Return Hub.H(n)
    End Function
End Class
", "
Public Class Ly
    Public Shared Function L2(n As Integer) As String
        Return Hub.H(n)
    End Function
End Class
"}

        <Fact>
        Public Sub GuardedThreeMemberCycle_NoWarning_InEveryOrder()
            AssertSameInEveryOrder(AsymmetricRing, {})
        End Sub

        <Fact>
        Public Sub GuardedThreeMemberCycle_NoWarning_InEveryDeclarationOrder()
            For Each order In Permutations(AsymmetricRing.Length)
                AssertSameInEveryOrder(order.Select(Function(i) AsymmetricRing(i)).ToArray(), {})
            Next
        End Sub

        <Fact>
        Public Sub GuardedFourMemberCycle_NoWarning_InEveryOrder()
            AssertSameInEveryOrder(GuardedRingWithOutsideCaller, {})
        End Sub

        <Fact>
        Public Sub UnguardedCycle_EveryMemberWarns_InEveryOrder()
            AssertSameInEveryOrder(FigureEight, {"BC42511 Hub.H", "BC42511 Lx.L1", "BC42511 Ly.L2"})
        End Sub

        <Fact>
        Public Sub ConcurrentBuild_GuardedCycles_MatchSequential()
            For Each trees In {AsymmetricRing, GuardedRingWithOutsideCaller, FigureEight}
                Dim expected = Warnings(Compile(trees, concurrent:=False).GetDiagnostics())
                For i = 1 To 100
                    Assert.Equal(expected, Warnings(Compile(trees, concurrent:=True).GetDiagnostics()))
                Next
            Next
        End Sub

        ''' <summary>
        ''' For every order of the trees: the semantic-model diagnostics of each tree in that order, then the compilation's
        ''' diagnostics, equal <paramref name="expected"/> and a fresh compilation's diagnostics.
        ''' </summary>
        Private Shared Sub AssertSameInEveryOrder(trees As String(), expected As String())
            Dim sortedExpected = expected.OrderBy(Function(line) line, System.StringComparer.Ordinal).ToArray()
            Assert.Equal(sortedExpected, Warnings(Compile(trees, concurrent:=False).GetDiagnostics()))
            For Each order In Permutations(trees.Length)
                Dim compilation = Compile(trees, concurrent:=False)
                Dim perTree = New List(Of Diagnostic)()
                For Each index In order
                    perTree.AddRange(compilation.GetSemanticModel(compilation.SyntaxTrees(index)).GetDiagnostics())
                Next

                Dim label = "order " & String.Join("", order)
                Assert.True(sortedExpected.SequenceEqual(Warnings(perTree)), label & ": " & String.Join(", ", Warnings(perTree)))
                Assert.True(sortedExpected.SequenceEqual(Warnings(compilation.GetDiagnostics())), label & " then compilation: " & String.Join(", ", Warnings(compilation.GetDiagnostics())))
            Next
        End Sub

        Private Shared Function Compile(trees As String(), concurrent As Boolean) As VisualBasicCompilation
            Dim options = TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable).WithConcurrentBuild(concurrent)
            Dim parseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)
            Return CreateCompilationWithMscorlib40(trees.Select(Function(text, i) VisualBasicSyntaxTree.ParseText(text, parseOptions, path:="t" & i & ".vb")).ToArray(), options:=options)
        End Function

        ''' <summary>Warnings as "id Type.Member", independent of tree order and line numbers.</summary>
        Private Shared Function Warnings(diagnostics As IEnumerable(Of Diagnostic)) As String()
            Return diagnostics.
                Where(Function(d) d.Severity = DiagnosticSeverity.Warning).
                Select(Function(d) "BC" & d.Code.ToString() & " " & MemberAt(d)).
                OrderBy(Function(line) line, System.StringComparer.Ordinal).
                ToArray()
        End Function

        Private Shared Function MemberAt(d As Diagnostic) As String
            Dim node = d.Location.SourceTree.GetRoot().FindNode(d.Location.SourceSpan)
            Dim method = node.AncestorsAndSelf().OfType(Of Syntax.MethodBlockSyntax)().First()
            Dim type = method.Ancestors().OfType(Of Syntax.TypeBlockSyntax)().First()
            Return type.BlockStatement.Identifier.ValueText & "." & method.SubOrFunctionStatement.Identifier.ValueText
        End Function

        Private Shared Iterator Function Permutations(count As Integer) As IEnumerable(Of Integer())
            If count = 0 Then
                Yield New Integer() {}
                Return
            End If

            For Each rest In Permutations(count - 1)
                For position = 0 To rest.Length
                    Dim order = New List(Of Integer)(rest)
                    order.Insert(position, count - 1)
                    Yield order.ToArray()
                Next
            Next
        End Function

    End Class

End Namespace
