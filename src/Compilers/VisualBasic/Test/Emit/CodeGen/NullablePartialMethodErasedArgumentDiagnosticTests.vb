' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.Linq
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-3C Q-S6 (t507u section 2): compile-time nullable diagnostics inside the arguments of an erased partial-method
    ''' invocation are preserved, while the removed runtime effects of that invocation and of its argument evaluation do
    ''' not alter subsequent nullable state. Variants: no call, executable ordinary method, implemented partial method
    ''' (both tree orders), erased partial method (definition only). Exact diagnostic IDs and locations are asserted.
    ''' </summary>
    Public Class NullablePartialMethodErasedArgumentDiagnosticTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)

        Private Const AttributeSource As String = "
Namespace System.Diagnostics.CodeAnalysis
    <AttributeUsage(AttributeTargets.Parameter Or AttributeTargets.Property Or AttributeTargets.Field Or AttributeTargets.ReturnValue, Inherited:=False)>
    Public NotInheritable Class NotNullAttribute
        Inherits Attribute
    End Class
End Namespace
"

        Private Shared Sub Observe(text As String)
            Dim path = System.Environment.GetEnvironmentVariable("VBNEXT_SUPP_OBSERVATIONS")
            If Not String.IsNullOrEmpty(path) Then
                System.IO.File.AppendAllText(path, text & System.Environment.NewLine)
            End If
        End Sub

        ' scenario -> (target parameters, call arguments, expected argument diagnostic id)
        Private Shared Function Parameters(scenario As String) As String
            Return If(scenario = "DereferenceInArgument", "a As Integer, b As Integer", "a As String, b As Integer")
        End Function

        Private Shared Function Arguments(scenario As String) As String
            Return If(scenario = "DereferenceInArgument", "u.Length, CheckNotNull(s)", "u, CheckNotNull(s)")
        End Function

        Private Shared Function ArgumentDiagnosticId(scenario As String) As String
            Return If(scenario = "DereferenceInArgument", "BC42512", "BC42513")
        End Function

        <Theory>
        <InlineData("DereferenceInArgument", "NoCall", False)>
        <InlineData("DereferenceInArgument", "Ordinary", False)>
        <InlineData("DereferenceInArgument", "Implemented", False)>
        <InlineData("DereferenceInArgument", "Implemented", True)>
        <InlineData("DereferenceInArgument", "Erased", False)>
        <InlineData("NothingToNonNullableParameter", "NoCall", False)>
        <InlineData("NothingToNonNullableParameter", "Ordinary", False)>
        <InlineData("NothingToNonNullableParameter", "Implemented", False)>
        <InlineData("NothingToNonNullableParameter", "Implemented", True)>
        <InlineData("NothingToNonNullableParameter", "Erased", False)>
        Public Sub ErasedCallArgumentDiagnostics(scenario As String, kind As String, implementationFirst As Boolean)
            Dim callText = If(kind = "NoCall", "", If(kind = "Ordinary", "Ordinary(", "Target(") & Arguments(scenario) & ")")
            Dim targetDeclaration As String
            Select Case kind
                Case "Ordinary"
                    targetDeclaration = "    Private Sub Ordinary(" & Parameters(scenario) & ")" & vbCrLf & "    End Sub" & vbCrLf
                Case "Implemented", "Erased"
                    targetDeclaration = "    Partial Private Sub Target(" & Parameters(scenario) & ")" & vbCrLf & "    End Sub" & vbCrLf
                Case Else
                    targetDeclaration = ""
            End Select
            Dim mainLines = {
                "Imports System.Diagnostics.CodeAnalysis",
                "Partial Public Class C",
                "    Public Function M(u As String?) As Integer",
                "        Dim s As String? = Nothing",
                "        " & callText,
                "        Return s.Length",
                "    End Function",
                "    Private Shared Function CheckNotNull(<NotNull> x As String?) As Integer",
                "        If x Is Nothing Then Throw New System.ArgumentNullException()",
                "        Return 1",
                "    End Function",
                targetDeclaration & "End Class"}
            Dim main = String.Join(vbCrLf, mainLines) & vbCrLf
            Const CallLine As Integer = 5, ReturnLine As Integer = 6
            Dim argumentColumn = mainLines(CallLine - 1).IndexOf("(u", System.StringComparison.Ordinal) + 2
            Dim returnColumn = mainLines(ReturnLine - 1).IndexOf("s.Length", System.StringComparison.Ordinal) + 1

            Dim texts As New System.Collections.Generic.List(Of (String, String))()
            Dim implementation = (("Impl.vb", "Partial Public Class C" & vbCrLf & "    Private Sub Target(" & Parameters(scenario) & ")" & vbCrLf & "    End Sub" & vbCrLf & "End Class" & vbCrLf))
            If kind = "Implemented" AndAlso implementationFirst Then texts.Add(implementation)
            texts.Add(("Main.vb", main))
            If kind = "Implemented" AndAlso Not implementationFirst Then texts.Add(implementation)
            Dim trees = texts.Select(Function(t) VisualBasicSyntaxTree.ParseText(t.Item2, VbNext, t.Item1, System.Text.Encoding.UTF8)).
                Concat({VisualBasicSyntaxTree.ParseText(AttributeSource, VbNext, "Attributes.vb", System.Text.Encoding.UTF8)}).ToArray()
            Dim c = CreateCompilation(trees, options:=TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable))
            Dim diagnostics As ImmutableArray(Of Diagnostic)
            Try
                diagnostics = c.GetDiagnostics()
            Catch ex As System.Exception
                Assert.True(False, "compilation threw " & ex.GetType().FullName & ": " & ex.Message)
                Throw
            End Try
            Dim errors = diagnostics.Where(Function(d) d.Severity = DiagnosticSeverity.Error).ToArray()
            Assert.True(errors.Length = 0, "unexpected errors: " & String.Join(" | ", errors.Select(Function(d) d.ToString())))
            Dim actual = diagnostics.Where(Function(d) d.Severity = DiagnosticSeverity.Warning).
                Select(Function(d) d.Id & "@" & System.IO.Path.GetFileName(d.Location.SourceTree.FilePath) & ":" & (d.Location.GetLineSpan().StartLinePosition.Line + 1) & ":" & (d.Location.GetLineSpan().StartLinePosition.Character + 1)).
                OrderBy(Function(x) x, System.StringComparer.Ordinal).ToArray()
            Observe("QS6 " & scenario & "/" & kind & "/implFirst=" & implementationFirst & ": " & If(diagnostics.Length = 0, "(none)", String.Join(" | ", diagnostics.Select(Function(d) d.Id & "@" & System.IO.Path.GetFileName(d.Location.SourceTree.FilePath) & ":" & (d.Location.GetLineSpan().StartLinePosition.Line + 1) & ":" & (d.Location.GetLineSpan().StartLinePosition.Character + 1) & " " & d.GetMessage()))))

            Dim argumentDiagnostic = ArgumentDiagnosticId(scenario) & "@Main.vb:" & CallLine & ":" & argumentColumn
            Dim laterDereference = "BC42512@Main.vb:" & ReturnLine & ":" & returnColumn
            Dim expected As String()
            Select Case kind
                Case "NoCall"
                    ' Nothing establishes s; no argument exists.
                    expected = {laterDereference}
                Case "Ordinary", "Implemented"
                    ' Executable: the argument diagnostic is reported and CheckNotNull(s) establishes s.
                    expected = {argumentDiagnostic}
                Case Else
                    ' Erased: the argument diagnostic is preserved (compile-time), but the removed CheckNotNull(s)
                    ' evaluation must not establish s, so the later dereference still warns (same state as no call).
                    expected = {argumentDiagnostic, laterDereference}
            End Select
            expected = expected.OrderBy(Function(x) x, System.StringComparer.Ordinal).ToArray()
            Assert.True(expected.SequenceEqual(actual), "expected [" & String.Join(", ", expected) & "] actual [" & String.Join(", ", actual) & "]")
        End Sub
    End Class
End Namespace
