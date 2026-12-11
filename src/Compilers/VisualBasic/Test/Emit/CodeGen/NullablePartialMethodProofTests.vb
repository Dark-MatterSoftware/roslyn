' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Generic
Imports System.Collections.Immutable
Imports System.Linq
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-3C defect X-1 (t502u): a valid call to a partial method must not crash compilation when nullable
    ''' reference analysis is enabled. Separate from the G-1 tests (NullableGeneratedCodeContextTests).
    ''' Written before the production correction (tests first).
    ''' </summary>
    Public Class NullablePartialMethodProofTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)
        Private Shared ReadOnly Vb1713 As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VisualBasic17_13)

        Private Const Definition As String = "
Partial Public Class PM
    Partial Private Sub M(s As String)
    End Sub
End Class
"
        Private Const Implementation As String = "
Partial Public Class PM
    Private Sub M(s As String)
        Dim t = s
    End Sub
End Class
"
        Private Const CallerCalls As String = "
Partial Public Class PM
    Public Function Caller() As String
        M(""x"")
        Return """"
    End Function
End Class
"
        Private Const CallerNoCall As String = "
Partial Public Class PM
    Public Function Caller() As String
        Return """"
    End Function
End Class
"

        Private Shared Function Tree(text As String, path As String, Optional parse As VisualBasicParseOptions = Nothing) As SyntaxTree
            Return VisualBasicSyntaxTree.ParseText(text, If(parse, VbNext), path, System.Text.Encoding.UTF8)
        End Function

        Private Function Compile(trees As SyntaxTree(), nullable As NullableContextOptions) As VisualBasicCompilation
            Return CreateCompilation(trees, options:=TestOptions.ReleaseDll.WithNullableContext(nullable))
        End Function

        ''' <summary>All diagnostics (warnings and errors). Fails the test with the exception text if analysis throws.</summary>
        Private Shared Function DiagnosticsNoCrash(c As VisualBasicCompilation) As ImmutableArray(Of Diagnostic)
            Try
                Return c.GetDiagnostics()
            Catch ex As Exception
                Assert.True(False, "X-1: compilation threw " & ex.GetType().FullName & ": " & ex.Message)
                Throw
            End Try
        End Function

        Private Shared Sub AssertCompilesAndEmits(c As VisualBasicCompilation)
            Dim d = DiagnosticsNoCrash(c)
            Assert.Empty(d.Where(Function(x) x.Severity = DiagnosticSeverity.Error).Select(Function(x) x.ToString()))
            Using stream As New System.IO.MemoryStream()
                Dim result As Microsoft.CodeAnalysis.Emit.EmitResult
                Try
                    result = c.Emit(stream)
                Catch ex As Exception
                    Assert.True(False, "X-1: emit threw " & ex.GetType().FullName & ": " & ex.Message)
                    Throw
                End Try
                Assert.True(result.Success, String.Join(";", result.Diagnostics.Select(Function(x) x.ToString())))
            End Using
        End Sub

        Private Shared Function Codes(d As ImmutableArray(Of Diagnostic), code As Integer) As String()
            Return d.Where(Function(x) x.Code = code).
                Select(Function(x) If(x.Location.SourceTree IsNot Nothing, x.Location.SourceTree.FilePath, "<none>") & "|" & x.Location.GetLineSpan().StartLinePosition.Line.ToString()).
                OrderBy(Function(s) s, StringComparer.Ordinal).ToArray()
        End Function

        Public Shared Iterator Function Matrix() As IEnumerable(Of Object())
            For Each hasImplementation In {True, False}
                For Each layout In {0, 1, 2}
                    For Each project In {NullableContextOptions.Enable, NullableContextOptions.Warnings, NullableContextOptions.Annotations, NullableContextOptions.Disable}
                        For Each called In {True, False}
                            Yield New Object() {hasImplementation, layout, project, called}
                        Next
                    Next
                Next
            Next
        End Function

        ''' <summary>
        ''' X-1 matrix: implementation present or absent; layout 0 = one tree, 1 = definition tree first,
        ''' 2 = implementation/caller tree first (reversed order); project Enable, Warnings, Annotations, Disable;
        ''' called or uncalled. Ordinary file names, no generated-code recognition.
        ''' </summary>
        <Theory>
        <MemberData(NameOf(Matrix))>
        Public Sub X1_PartialMethodCall_DoesNotCrash(hasImplementation As Boolean, layout As Integer, project As NullableContextOptions, called As Boolean)
            Dim rest = If(hasImplementation, Implementation, "") & If(called, CallerCalls, CallerNoCall)
            Dim trees As SyntaxTree()
            Select Case layout
                Case 0
                    trees = {Tree(Definition & rest, "PM.vb")}
                Case 1
                    trees = {Tree(Definition, "PMDef.vb"), Tree(rest, "PMImpl.vb")}
                Case Else
                    trees = {Tree(rest, "PMImpl.vb"), Tree(Definition, "PMDef.vb")}
            End Select
            AssertCompilesAndEmits(Compile(trees, project))
        End Sub

        ''' <summary>X-1 explicit directives: the analysis context comes from a directive, not the project.</summary>
        <Theory>
        <InlineData(NullableContextOptions.Disable, "#Nullable Enable", True)>
        <InlineData(NullableContextOptions.Disable, "#Nullable Enable", False)>
        <InlineData(NullableContextOptions.Disable, "#Nullable Warnings", True)>
        <InlineData(NullableContextOptions.Disable, "#Nullable Warnings", False)>
        <InlineData(NullableContextOptions.Disable, "#Nullable Annotations", True)>
        <InlineData(NullableContextOptions.Enable, "#Nullable Disable", True)>
        <InlineData(NullableContextOptions.Enable, "#Nullable Disable", False)>
        Public Sub X1_ExplicitDirective_DoesNotCrash(project As NullableContextOptions, directive As String, directiveInCallerTree As Boolean)
            Dim defText = If(directiveInCallerTree, Definition, directive & vbCrLf & Definition)
            Dim restText = If(directiveInCallerTree, directive & vbCrLf, "") & Implementation & CallerCalls
            AssertCompilesAndEmits(Compile({Tree(defText, "PMDef.vb"), Tree(restText, "PMImpl.vb")}, project))
        End Sub

        ''' <summary>X-1 existing VB behavior: VB 17.13 partial-method calls are unaffected.</summary>
        <Fact>
        Public Sub X1_VB1713_PartialMethodCall()
            Dim c = CreateCompilation({Tree(Definition & Implementation & CallerCalls, "PM.vb", Vb1713)}, options:=TestOptions.ReleaseDll)
            AssertCompilesAndEmits(c)
            Assert.Empty(DiagnosticsNoCrash(c))
        End Sub

        ' Proof discovery through a partial-method call that closes a recursive cycle. The definition is in its own tree
        ' after the code tree, so line numbers in the code tree are identical for the partial and ordinary shapes.
        Private Const CycleCode As String = "
Partial Public Class PM
    Public Function F(n As Integer) As String
        P(n)
        Return Nothing
    End Function
    Private Sub P(n As Integer)
        Dim s = F(n - 1)
        BODY
    End Sub
End Class
"
        Private Const CycleDefinition As String = "
Partial Public Class PM
    Partial Private Sub P(n As Integer)
    End Sub
End Class
"
        Private Const CycleNoDefinition As String = "
Partial Public Class PM
End Class
"

        Private Function CycleDiagnostics(partialMethod As Boolean, body As String, definitionFirst As Boolean) As ImmutableArray(Of Diagnostic)
            Dim code = Tree(CycleCode.Replace("BODY", body), "PMCode.vb")
            Dim other = Tree(If(partialMethod, CycleDefinition, CycleNoDefinition), "PMOther.vb")
            Dim trees = If(definitionFirst, {other, code}, {code, other})
            Return DiagnosticsNoCrash(Compile(trees, NullableContextOptions.Enable))
        End Function

        ''' <summary>
        ''' X-1 proof discovery: a partial method with an implementation is proved from its executable implementation,
        ''' exactly like an ordinary method with the same body (normal exit and never-normal exit), in both tree orders.
        ''' BC42511 after the call is the observable consequence of the callee proof.
        ''' </summary>
        <Theory>
        <InlineData("Dim u = 1", False)>
        <InlineData("Dim u = 1", True)>
        <InlineData("Throw New System.Exception()", False)>
        <InlineData("Throw New System.Exception()", True)>
        Public Sub X1_ProofDiscovery_PartialMatchesOrdinaryMethod(body As String, definitionFirst As Boolean)
            Dim ordinary = CycleDiagnostics(False, body, definitionFirst)
            Dim partialShape = CycleDiagnostics(True, body, definitionFirst)
            Assert.Equal(Codes(ordinary, 42511), Codes(partialShape, 42511))
            Assert.Empty(partialShape.Where(Function(x) x.Severity = DiagnosticSeverity.Error))
            If body.StartsWith("Dim", StringComparison.Ordinal) Then
                ' P exits normally, so Return Nothing in F is reachable and must be reported (no unsound proof).
                Assert.Equal({"PMCode.vb|4"}, Codes(partialShape, 42511))
            End If
        End Sub

        ''' <summary>
        ''' X-1 proof discovery: a call to a partial method without an implementation is removed by the compiler, so it
        ''' proves nothing about the caller; the following Return Nothing remains reachable and reported.
        ''' </summary>
        <Theory>
        <InlineData(False)>
        <InlineData(True)>
        Public Sub X1_ProofDiscovery_ErasedCallProvesNothing(definitionFirst As Boolean)
            Dim code = Tree("
Partial Public Class PM
    Public Function F(n As Integer) As String
        P(n)
        Return Nothing
    End Function
End Class
", "PMCode.vb")
            Dim other = Tree(CycleDefinition, "PMOther.vb")
            Dim d = DiagnosticsNoCrash(Compile(If(definitionFirst, {other, code}, {code, other}), NullableContextOptions.Enable))
            Assert.Equal({"PMCode.vb|4"}, Codes(d, 42511))
        End Sub

        ''' <summary>X-1 related path: a recursive partial implementation that calls itself through its definition.</summary>
        <Fact>
        Public Sub X1_SelfRecursivePartialImplementation()
            Dim c = Compile({Tree("
Partial Public Class PM
    Partial Private Sub P(n As Integer)
    End Sub
    Private Sub P(n As Integer)
        If n > 0 Then P(n - 1)
    End Sub
    Public Function F() As String
        P(3)
        Return """"
    End Function
End Class
", "PM.vb")}, NullableContextOptions.Enable)
            AssertCompilesAndEmits(c)
        End Sub
    End Class

End Namespace
