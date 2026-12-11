' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.Linq
Imports System.Threading
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-3C-X2 supplemental (t504u section 11): CaptureExpressions eligibility for synthesized constructors.
    ''' Written before any run; tests only. The public semantic model never passes a synthesized constructor to
    ''' NullableFlowAnalysis.CaptureExpressions (a member semantic model is keyed by syntax, and a synthesized
    ''' constructor has none), so the changed eligibility is exercised through the existing internal entry point
    ''' (Friend, visible to this test assembly). The body passed is the bound body of a source method declared in the
    ''' directive-free partial tree; only the eligibility decision (Nothing = walker not run) is asserted.
    ''' Public GetTypeInfo nullability of field initializers is recorded as observation only.
    ''' </summary>
    Public Class NullableX2CaptureExpressionsTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)

        Private Const PlainPart As String = "
Partial Public Class C
    Private _a As String = ""a""
    Private Shared _sa As String = ""sa""
    Private Sub Helper()
        Dim y As String = ""y""
        Dim z = y.Length
    End Sub
End Class
"
        Private Const EnabledPart As String = "
#Nullable Enable
Partial Public Class C
    Private _b As String = ""b""
    Private Shared _sb As String = ""sb""
End Class
"
        Private Const PlainPartNoDirective As String = "
Partial Public Class C
    Private _b As String = ""b""
    Private Shared _sb As String = ""sb""
End Class
"
        Private Const SourceCtorPart As String = "
Partial Public Class C
    Private _a As String = ""a""
    Public Sub New()
        Dim y As String = ""y""
    End Sub
    Private Sub Helper()
        Dim y As String = ""y""
    End Sub
End Class
"

        Private Shared Function Make(project As NullableContextOptions, plainFirst As Boolean, plain As String, other As String) As VisualBasicCompilation
            Dim t1 = VisualBasicSyntaxTree.ParseText(plain, VbNext, "Plain.vb", System.Text.Encoding.UTF8)
            Dim t2 = VisualBasicSyntaxTree.ParseText(other, VbNext, "Other.vb", System.Text.Encoding.UTF8)
            Dim trees = If(plainFirst, {t1, t2}, {t2, t1})
            Dim c = CreateCompilation(trees, options:=TestOptions.ReleaseDll.WithNullableContext(project))
            Dim errors = c.GetDiagnostics().Where(Function(d) d.Severity = DiagnosticSeverity.Error).ToArray()
            Assert.True(errors.Length = 0, String.Join(" | ", errors.Select(Function(d) d.ToString())))
            Return c
        End Function

        Private Shared Function HelperBody(c As VisualBasicCompilation, name As String) As BoundBlock
            Dim type = c.GetTypeByMetadataName("C")
            Dim m = DirectCast(type.GetMembers(name).OfType(Of MethodSymbol)().First(Function(x) Not x.IsImplicitlyDeclared), MethodSymbol)
            Dim bag = BindingDiagnosticBag.GetInstance(withDiagnostics:=True, withDependencies:=False)
            Try
                Return m.GetBoundMethodBody(Nothing, bag)
            Finally
                bag.Free()
            End Try
        End Function

        Private Shared Function Eligible(c As VisualBasicCompilation, ctorKind As String, bodyOwner As String) As Boolean
            Dim type = c.GetTypeByMetadataName("C")
            Dim ctor As MethodSymbol
            Select Case ctorKind
                Case "instance"
                    ctor = type.InstanceConstructors.Single()
                Case "shared"
                    ctor = type.SharedConstructors.Single()
                Case "helper"
                    ctor = DirectCast(type.GetMembers("Helper").Single(), MethodSymbol)
                Case Else
                    Throw New System.ArgumentException(ctorKind)
            End Select
            Dim body = HelperBody(c, bodyOwner)
            Assert.NotNull(body)
            Dim result = NullableFlowAnalysis.CaptureExpressions(ctor, body, CancellationToken.None)
            Observe("CaptureExpressions(" & ctorKind & " implicit=" & ctor.IsImplicitlyDeclared & ", body of " & bodyOwner & ") = " & If(result Is Nothing, "Nothing", "captured " & result.Count))
            Return result IsNot Nothing
        End Function

        Private Shared Sub Observe(text As String)
            Dim path = System.Environment.GetEnvironmentVariable("VBNEXT_SUPP_OBSERVATIONS")
            If Not String.IsNullOrEmpty(path) Then
                System.IO.File.AppendAllText(path, text & System.Environment.NewLine)
            End If
        End Sub

        ' X-2 rows: project Disable, directive only in the other partial tree, synthesized constructors.
        <Theory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub Disable_DirectiveInOtherPart_SynthesizedInstanceConstructor_Eligible(plainFirst As Boolean)
            Assert.True(Eligible(Make(NullableContextOptions.Disable, plainFirst, PlainPart, EnabledPart), "instance", "Helper"))
        End Sub

        <Theory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub Disable_DirectiveInOtherPart_SynthesizedSharedConstructor_Eligible(plainFirst As Boolean)
            Assert.True(Eligible(Make(NullableContextOptions.Disable, plainFirst, PlainPart, EnabledPart), "shared", "Helper"))
        End Sub

        ' Controls.
        <Theory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub Disable_NoDirective_SynthesizedConstructors_NotEligible(plainFirst As Boolean)
            Dim c = Make(NullableContextOptions.Disable, plainFirst, PlainPart, PlainPartNoDirective)
            Assert.False(Eligible(c, "instance", "Helper"))
            Assert.False(Eligible(c, "shared", "Helper"))
        End Sub

        <Theory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub Enable_SynthesizedConstructors_Eligible(plainFirst As Boolean)
            Dim c = Make(NullableContextOptions.Enable, plainFirst, PlainPart, PlainPartNoDirective)
            Assert.True(Eligible(c, "instance", "Helper"))
            Assert.True(Eligible(c, "shared", "Helper"))
        End Sub

        <Theory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub Disable_DirectiveInOtherPart_SourceConstructor_NotEligible(plainFirst As Boolean)
            Dim c = Make(NullableContextOptions.Disable, plainFirst, SourceCtorPart, EnabledPart)
            Dim type = c.GetTypeByMetadataName("C")
            Dim ctor = type.InstanceConstructors.Single()
            Assert.False(ctor.IsImplicitlyDeclared)
            Dim result = NullableFlowAnalysis.CaptureExpressions(ctor, HelperBody(c, ".ctor"), CancellationToken.None)
            Observe("CaptureExpressions(source instance ctor, own body) = " & If(result Is Nothing, "Nothing", "captured " & result.Count))
            Assert.Null(result)
        End Sub

        <Theory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub Disable_DirectiveInOtherPart_OrdinaryMethod_NotEligible(plainFirst As Boolean)
            Assert.False(Eligible(Make(NullableContextOptions.Disable, plainFirst, PlainPart, EnabledPart), "helper", "Helper"))
        End Sub

        ''' <summary>OBSERVATION ONLY: public GetTypeInfo nullability of the field initializer values (existing public contract).</summary>
        <Theory>
        <InlineData("Disable", True)>
        <InlineData("Disable", False)>
        <InlineData("Enable", True)>
        Public Sub Observation_PublicFieldInitializerNullability(project As String, plainFirst As Boolean)
            Dim options = If(project = "Enable", NullableContextOptions.Enable, NullableContextOptions.Disable)
            Dim c = Make(options, plainFirst, PlainPart, EnabledPart)
            For Each tree In c.SyntaxTrees
                Dim model = c.GetSemanticModel(tree)
                For Each init In tree.GetRoot().DescendantNodes().OfType(Of EqualsValueSyntax)()
                    Dim info = model.GetTypeInfo(init.Value)
                    Observe("[" & project & " plainFirst=" & plainFirst & "] " & System.IO.Path.GetFileName(tree.FilePath) & " " & init.Parent.ToString().Trim() & " : annotation=" & info.Nullability.Annotation.ToString() & " flowState=" & info.Nullability.FlowState.ToString())
                Next
            Next
        End Sub
    End Class
End Namespace
