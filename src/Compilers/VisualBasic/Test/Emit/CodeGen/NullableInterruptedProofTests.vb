' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Generic
Imports System.Linq
Imports System.Threading
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-2N.3: a body proof whose computation ends with an exception proves nothing. Nothing may stay behind for it in
    ''' the compilation's shared proof cache, so a later analysis of the same compilation matches a fresh compilation.
    ''' The exception is raised during a semantic-model query: an exception that ends a whole compilation pass also
    ''' leaves the pooled diagnostic bags of that pass unreturned, which the test pool-leak check reports.
    ''' </summary>
    Public Class NullableInterruptedProofTests
        Inherits BasicTestBase

        ' U0 to U3 form an unguarded cycle: every member warns. G0 guards the value it gets from G1, so the guarded
        ' cycle proves that every member returns a value. Outside reads both cycles from outside.
        Private Const Source As String = "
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
        Return U3.M(n)
    End Function
End Class
Public Class U3
    Public Shared Function M(n As Integer) As String
        Return U0.M(n)
    End Function
End Class
Public Class G0
    Public Shared Function M(n As Integer) As String
        Dim r = G1.M(n)
        If r Is Nothing Then Return ""g""
        Return r
    End Function
End Class
Public Class G1
    Public Shared Function M(n As Integer) As String
        Return G2.M(n)
    End Function
End Class
Public Class G2
    Public Shared Function M(n As Integer) As String
        Return G3.M(n)
    End Function
End Class
Public Class G3
    Public Shared Function M(n As Integer) As String
        Return G0.M(n)
    End Function
End Class
Public Class Outside
    Public Shared Function UseU() As Integer
        Return U2.M(1).Length
    End Function
    Public Shared Function UseG() As Integer
        Return G2.M(1).Length
    End Function
End Class
"

        <Theory>
        <InlineData("U0")>
        <InlineData("U2")>
        <InlineData("U3")>
        Public Sub InterruptedProofOfUnguardedCycleMember_LaterAnalysisMatchesFreshCompilation(interruptedType As String)
            AssertLaterAnalysisMatchesFresh(interruptedType)
        End Sub

        <Theory>
        <InlineData("G0")>
        <InlineData("G2")>
        Public Sub InterruptedProofOfGuardedCycleMember_LaterAnalysisMatchesFreshCompilation(interruptedType As String)
            AssertLaterAnalysisMatchesFresh(interruptedType)
        End Sub

        Private Shared Sub AssertLaterAnalysisMatchesFresh(interruptedType As String)
            Dim expected = Picture(Compile())
            Assert.Contains("BC42511 U0.M", expected)
            Assert.DoesNotContain("BC42511 G0.M", expected)

            Dim compilation = Compile()
            Dim interruptions = 0
            NullableFlowAnalysis.SetProofStartingForTesting(
                compilation,
                Sub(method As MethodSymbol)
                    If method.ContainingType.Name = interruptedType AndAlso Interlocked.Exchange(interruptions, 1) = 0 Then
                        Throw New InterruptedProofException()
                    End If
                End Sub)

            Dim thrown = Record.Exception(Sub() FlowStates(compilation))
            NullableFlowAnalysis.SetProofStartingForTesting(compilation, Nothing)

            Assert.Equal(1, interruptions)
            Assert.True(IsInterruption(thrown), If(thrown Is Nothing, "no exception", thrown.ToString()))
            Assert.Equal(0, NullableFlowAnalysis.ThreadsWithBodiesInProgressForTesting(compilation))
            Assert.Equal(expected, Picture(compilation))
        End Sub

        Private Shared Function IsInterruption(thrown As System.Exception) As Boolean
            While thrown IsNot Nothing
                If TypeOf thrown Is InterruptedProofException Then
                    Return True
                End If

                Dim aggregate = TryCast(thrown, System.AggregateException)
                If aggregate IsNot Nothing AndAlso aggregate.InnerExceptions.Any(Function(inner) IsInterruption(inner)) Then
                    Return True
                End If

                thrown = thrown.InnerException
            End While

            Return False
        End Function

        ''' <summary>The warnings as "id Type.Member", then the flow state of every returned expression.</summary>
        Private Shared Function Picture(compilation As VisualBasicCompilation) As String()
            Dim warnings = compilation.GetDiagnostics().
                Where(Function(d) d.Severity = DiagnosticSeverity.Warning).
                Select(Function(d) "BC" & d.Code.ToString() & " " & MemberAt(d.Location.SourceTree.GetRoot().FindNode(d.Location.SourceSpan))).
                OrderBy(Function(line) line, System.StringComparer.Ordinal)
            Return warnings.Concat(FlowStates(compilation)).ToArray()
        End Function

        Private Shared Function FlowStates(compilation As VisualBasicCompilation) As String()
            Dim tree = compilation.SyntaxTrees.Single()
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

        Private Shared Function Compile() As VisualBasicCompilation
            Dim options = TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable).WithConcurrentBuild(False)
            Dim parseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)
            Return CreateCompilationWithMscorlib40({VisualBasicSyntaxTree.ParseText(Source, parseOptions, path:="a.vb")}, options:=options)
        End Function

        Private NotInheritable Class InterruptedProofException
            Inherits System.Exception
        End Class

    End Class

End Namespace
