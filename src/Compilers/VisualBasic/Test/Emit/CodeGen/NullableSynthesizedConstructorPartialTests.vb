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
    ''' IDE-3C defect X-2 (t502u): equivalent partial-class source trees must not lose applicable nullable diagnostics
    ''' of a synthesized constructor because the tree order changes. Separate from G-1 and X-1 tests. Written before
    ''' the production correction (tests first). The other part never uses a generated-code file name.
    ''' </summary>
    Public Class NullableSynthesizedConstructorPartialTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)
        Private Shared ReadOnly Vb1713 As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VisualBasic17_13)

        ' The other partial declaration: no directive and no field with a nullable obligation.
        Private Const OtherPart As String = "
Partial Public Class Form1
    Private _count As Integer
End Class
"

        Private Shared Function Tree(text As String, path As String, Optional parse As VisualBasicParseOptions = Nothing) As SyntaxTree
            Return VisualBasicSyntaxTree.ParseText(text, If(parse, VbNext), path, System.Text.Encoding.UTF8)
        End Function

        Private Function Diagnose(userText As String, userFirst As Boolean, project As NullableContextOptions, Optional parse As VisualBasicParseOptions = Nothing) As ImmutableArray(Of Diagnostic)
            Dim user = Tree(userText, "Form1.vb", parse)
            Dim other = Tree(OtherPart, "Form1.Part2.vb", parse)
            Dim trees = If(userFirst, {user, other}, {other, user})
            Return CreateCompilation(trees, options:=TestOptions.ReleaseDll.WithNullableContext(project)).GetDiagnostics()
        End Function

        Private Shared Function Uninit(d As ImmutableArray(Of Diagnostic)) As String()
            Return d.Where(Function(x) x.Code = 42517).
                Select(Function(x) x.Location.SourceTree.FilePath & "|" & x.Location.GetLineSpan().StartLinePosition.Line & "|" & x.GetMessage()).
                OrderBy(Function(s) s, StringComparer.Ordinal).ToArray()
        End Function

        Private Shared Function Reports(d As ImmutableArray(Of Diagnostic), member As String) As Boolean
            Return d.Any(Function(x) x.Code = 42517 AndAlso x.GetMessage().Contains("'" & member & "'"))
        End Function

        ''' <summary>Both tree orders give the same BC42517 set, and '_user' is reported exactly when expected.</summary>
        Private Sub AssertBothOrders(userText As String, project As NullableContextOptions, expectUser As Boolean)
            Dim userFirst = Diagnose(userText, True, project)
            Dim otherFirst = Diagnose(userText, False, project)
            Assert.Equal(expectUser, Reports(userFirst, "_user"))
            Assert.Equal(expectUser, Reports(otherFirst, "_user"))
            Assert.Equal(Uninit(userFirst), Uninit(otherFirst))
            Assert.Empty(otherFirst.Where(Function(x) x.Severity = DiagnosticSeverity.Error))
        End Sub

        ''' <summary>
        ''' X-2 matrix. Each case gives the user part text, the project context and whether '_user' (a reference field
        ''' with no initializer) has an applicable BC42517 obligation at its declaration. A VB #Nullable Warnings or #Nullable
        ''' Annotations directive sets the whole context (corrected expectation, fault X2-F1 in the r1 baseline run).
        ''' </summary>
        <Theory>
        <InlineData("ProjectDisable_UserEnable", "#Nullable Enable", NullableContextOptions.Disable, True)>
        <InlineData("ProjectEnable_NoDirective", "", NullableContextOptions.Enable, True)>
        <InlineData("ProjectAnnotations_UserWarnings_DirectiveReplacesContext", "#Nullable Warnings", NullableContextOptions.Annotations, False)>
        <InlineData("ProjectWarnings_UserAnnotations_DirectiveReplacesContext", "#Nullable Annotations", NullableContextOptions.Warnings, False)>
        <InlineData("ProjectDisable_UserWarningsOnly_Oblivious", "#Nullable Warnings", NullableContextOptions.Disable, False)>
        <InlineData("ProjectDisable_UserAnnotationsOnly_NoWarnings", "#Nullable Annotations", NullableContextOptions.Disable, False)>
        <InlineData("ProjectDisable_EnableThenRestore", "#Nullable Enable" & vbCrLf & "#Nullable Restore", NullableContextOptions.Disable, False)>
        <InlineData("ProjectDisable_EnableThenDisable", "#Nullable Enable" & vbCrLf & "#Nullable Disable", NullableContextOptions.Disable, False)>
        <InlineData("ProjectEnable_UserDisable", "#Nullable Disable", NullableContextOptions.Enable, False)>
        <InlineData("ProjectDisable_InactiveEnable", "#If False Then" & vbCrLf & "#Nullable Enable" & vbCrLf & "#End If", NullableContextOptions.Disable, False)>
        <InlineData("ProjectDisable_NoDirective", "", NullableContextOptions.Disable, False)>
        Public Sub X2_SynthesizedConstructor_UserField_OrderIndependent(name As String, directive As String, project As NullableContextOptions, expectUser As Boolean)
            Assert.NotNull(name)
            Dim userText = directive & vbCrLf & "Partial Public Class Form1
    Private _user As String
End Class
"
            AssertBothOrders(userText, project, expectUser)
        End Sub

        ''' <summary>X-2: a directive transition inside the user part applies by location: only the enabled field is reported.</summary>
        <Fact>
        Public Sub X2_DirectiveTransition_ByLocation()
            Dim userText = "Partial Public Class Form1
    Private _before As String
#Nullable Enable
    Private _user As String
#Nullable Restore
    Private _after As String
End Class
"
            For Each userFirst In {True, False}
                Dim d = Diagnose(userText, userFirst, NullableContextOptions.Disable)
                Assert.True(Reports(d, "_user"), "userFirst=" & userFirst)
                Assert.False(Reports(d, "_before"), "userFirst=" & userFirst)
                Assert.False(Reports(d, "_after"), "userFirst=" & userFirst)
            Next
        End Sub

        ''' <summary>X-2: fields without an applicable obligation are not reported in either order.</summary>
        <Fact>
        Public Sub X2_FieldsWithoutObligation_NotReported()
            Dim userText = "#Nullable Enable
Partial Public Class Form1
    Private _n As Integer
    Private _s As String = """"
    Private _maybe As String?
End Class
"
            For Each userFirst In {True, False}
                Assert.Empty(Uninit(Diagnose(userText, userFirst, NullableContextOptions.Disable)))
            Next
        End Sub

        ''' <summary>X-2: three partial declarations; the enabled part is reported in every rotation.</summary>
        <Fact>
        Public Sub X2_MultiplePartialDeclarations_AllRotations()
            Dim a = "Partial Public Class Form1
    Private _a As Integer
End Class
"
            Dim b = "#Nullable Enable
Partial Public Class Form1
    Private _user As String
End Class
"
            Dim c = "Partial Public Class Form1
    Private _c As String
End Class
"
            Dim texts = {a, b, c}
            Dim results As New System.Collections.Generic.List(Of String())()
            For rotation = 0 To 2
                Dim trees = Enumerable.Range(0, 3).Select(Function(i) Tree(texts((i + rotation) Mod 3), "P" & ((i + rotation) Mod 3) & ".vb")).ToArray()
                Dim d = CreateCompilation(trees, options:=TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Disable)).GetDiagnostics()
                Assert.True(Reports(d, "_user"), "rotation " & rotation)
                Assert.False(Reports(d, "_c"), "rotation " & rotation)
                results.Add(Uninit(d))
            Next
            Assert.Equal(results(0), results(1))
            Assert.Equal(results(0), results(2))
        End Sub

        ''' <summary>X-2: synthesized shared constructor (forced by a shared initializer): same result in both orders.</summary>
        <Fact>
        Public Sub X2_SynthesizedSharedConstructor_OrderIndependent()
            Dim userText = "#Nullable Enable
Partial Public Class Form1
    Private Shared _init As Integer = 1
    Private Shared _shared As String
    Private _user As String
End Class
"
            Dim userFirst = Diagnose(userText, True, NullableContextOptions.Disable)
            Dim otherFirst = Diagnose(userText, False, NullableContextOptions.Disable)
            Assert.Equal(Uninit(userFirst), Uninit(otherFirst))
            Assert.True(Reports(otherFirst, "_user"))
        End Sub

        ''' <summary>X-2 control: a source-declared constructor in the user part is unaffected (reported in both orders).</summary>
        <Fact>
        Public Sub X2_Control_SourceConstructor()
            Dim userText = "#Nullable Enable
Partial Public Class Form1
    Private _user As String
    Public Sub New()
    End Sub
End Class
"
            AssertBothOrders(userText, NullableContextOptions.Disable, True)
        End Sub

        ''' <summary>X-2 control: VB 17.13 reports no nullable diagnostics in either order.</summary>
        <Fact>
        Public Sub X2_VB1713_NoNullableDiagnostics()
            Dim userText = "Partial Public Class Form1
    Private _user As String
End Class
"
            For Each userFirst In {True, False}
                Dim d = Diagnose(userText, userFirst, NullableContextOptions.Disable, Vb1713)
                Assert.Empty(d.Where(Function(x) x.Severity <> DiagnosticSeverity.Hidden))
            Next
        End Sub
    End Class

End Namespace
