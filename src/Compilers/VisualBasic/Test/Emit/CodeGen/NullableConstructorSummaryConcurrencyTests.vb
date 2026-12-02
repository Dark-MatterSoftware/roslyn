' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Generic
Imports System.Collections.Immutable
Imports System.Linq
Imports System.Threading
Imports System.Threading.Tasks
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-2M.2: a constructor that chains to another constructor of its type with Me.New reads what that constructor
    ''' establishes. A constructor that another thread is analyzing at the same time is not a Me.New cycle, so it must
    ''' not read as establishing nothing. An editor analyzes the files of a partial class on different threads.
    ''' </summary>
    Public Class NullableConstructorSummaryConcurrencyTests
        Inherits BasicTestBase

        Private Const Iterations As Integer = 200

        Private Const Chaining As String = "
Partial Public Class C
    Public Name As String
    Public Sub New()
        Me.New(""x"")
    End Sub
End Class
"

        ' Chaining with a method of <paramref name="statements"/> statements before New(), which shifts when New() reaches
        ' Me.New relative to the analysis of New(s) in the other file.
        Private Shared Function ChainingAfter(statements As Integer) As String
            Return "
Partial Public Class C
    Public Name As String
    Public Sub Delay(s As String)
" & String.Concat(Enumerable.Range(0, statements).Select(Function(i) "        Dim u" & i & " As String = s & """ & i & """" & vbCrLf)) & "    End Sub
    Public Sub New()
        Me.New(""x"")
    End Sub
End Class
"
        End Function

        ' The padding only lengthens the analysis of New(s), so that the two files overlap in time.
        Private Shared ReadOnly Chained As String = "
Partial Public Class C
    Public Sub New(s As String)
" & String.Concat(Enumerable.Range(0, 200).Select(Function(i) "        Dim t" & i & " As String = s & """ & i & """" & vbCrLf)) & "        Name = s
    End Sub
End Class
"

        <Fact>
        Public Sub PartialClass_ParallelFileDiagnostics_ChainedConstructorIsNotACycle()
            Dim hits = 0
            For i = 1 To Iterations
                Dim compilation = Compile(ChainingAfter((i Mod 16) * 2), Chained)
                Dim first = compilation.GetSemanticModel(compilation.SyntaxTrees(0))
                Dim second = compilation.GetSemanticModel(compilation.SyntaxTrees(1))
                Dim firstDiagnostics As ImmutableArray(Of Diagnostic) = Nothing
                Dim secondDiagnostics As ImmutableArray(Of Diagnostic) = Nothing
                Using barrier As New Barrier(2)
                    Dim one = Task.Factory.StartNew(Sub()
                                                         barrier.SignalAndWait()
                                                         firstDiagnostics = first.GetDiagnostics()
                                                     End Sub, TaskCreationOptions.LongRunning)
                    Dim two = Task.Factory.StartNew(Sub()
                                                         barrier.SignalAndWait()
                                                         secondDiagnostics = second.GetDiagnostics()
                                                     End Sub, TaskCreationOptions.LongRunning)
                    Task.WaitAll(one, two)
                End Using

                If firstDiagnostics.Concat(secondDiagnostics).Any(Function(d) d.Code = ERRID.WRN_UninitializedNonNullableMember) Then
                    hits += 1
                End If

                Assert.Equal(0, NullableFlowAnalysis.ThreadsWithBodiesInProgressForTesting(compilation))
            Next

            Assert.True(hits = 0, "BC42517 was reported in " & hits & " of " & Iterations & " parallel analyses.")
        End Sub

        <Fact>
        Public Sub PartialClass_SequentialFileDiagnostics_InEitherOrder_NoWarning()
            For Each order In {New Integer() {0, 1}, New Integer() {1, 0}}
                Dim compilation = Compile(Chaining, Chained)
                Dim diagnostics = New List(Of Diagnostic)()
                For Each index In order
                    diagnostics.AddRange(compilation.GetSemanticModel(compilation.SyntaxTrees(index)).GetDiagnostics())
                Next

                Assert.DoesNotContain(diagnostics, Function(d) d.Code = ERRID.WRN_UninitializedNonNullableMember)
                Assert.DoesNotContain(compilation.GetDiagnostics(), Function(d) d.Code = ERRID.WRN_UninitializedNonNullableMember)
                Assert.Equal(0, NullableFlowAnalysis.ThreadsWithBodiesInProgressForTesting(compilation))
            Next
        End Sub

        <Fact>
        Public Sub PartialClass_ChainedConstructorThatDoesNotAssign_StillWarns()
            Const doesNotAssign = "
Partial Public Class C
    Public Sub New(s As String)
    End Sub
End Class
"
            Dim compilation = Compile(Chaining, doesNotAssign)
            Dim warnings = compilation.GetDiagnostics().Where(Function(d) d.Code = ERRID.WRN_UninitializedNonNullableMember).ToArray()
            Assert.Equal(2, warnings.Length)
        End Sub

        Private Shared Function Compile(ParamArray sources As String()) As VisualBasicCompilation
            Dim options = TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable)
            Dim parseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)
            Return CreateCompilationWithMscorlib40(sources.Select(Function(text, i) VisualBasicSyntaxTree.ParseText(text, parseOptions, path:="f" & i & ".vb")).ToArray(), options:=options)
        End Function

    End Class

End Namespace
