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
    ''' IDE-3C-X1 / X1-S1 (t504u section 5): removed-argument and erased-call effect tests, written before the X1-S1
    ''' production correction. Each scenario is run in four variants: (1) no call, (2) an equivalent executable
    ''' ordinary method call, (3) an implemented partial-method call, (4) an erased partial-method call (definition
    ''' only; the compiler removes the call and its argument expressions). Expectations are the sound results: the
    ''' executable variants show the state change the existing analysis models, and the erased kind shows the
    ''' same state as no call, because nothing in it executes.
    ''' </summary>
    Public Class NullablePartialMethodArgumentEffectTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)

        Private Const AttributeSource As String = "
Namespace System.Diagnostics.CodeAnalysis
    <AttributeUsage(AttributeTargets.Method Or AttributeTargets.Property, AllowMultiple:=True, Inherited:=False)>
    Public NotInheritable Class MemberNotNullAttribute
        Inherits Attribute
        Public Sub New(member As String)
        End Sub
        Public Sub New(ParamArray members As String())
        End Sub
    End Class
    <AttributeUsage(AttributeTargets.Parameter Or AttributeTargets.Property Or AttributeTargets.Field Or AttributeTargets.ReturnValue, Inherited:=False)>
    Public NotInheritable Class NotNullAttribute
        Inherits Attribute
    End Class
    <AttributeUsage(AttributeTargets.Parameter, Inherited:=False)>
    Public NotInheritable Class DoesNotReturnIfAttribute
        Inherits Attribute
        Public Sub New(parameterValue As Boolean)
        End Sub
    End Class
End Namespace
"

        ''' <summary>One scenario: the target parameter list, the call arguments, the body of the executable target.</summary>
        Private NotInheritable Class Scenario
            Public Members As String   ' extra members of C
            Public Body As String      ' body of M; {CALL} marks the call site
            Public Parameters As String
            Public ParametersPlain As String ' implementation-part parameters (attributes are declared on the definition)
            Public Arguments As String
            Public TargetBody As String
            Public IsConstructor As Boolean
        End Class

        Private Shared Function GetScenario(name As String) As Scenario
            Dim s As New Scenario()
            Select Case name
                Case "NestedMemberContractArgument"
                    ' The argument calls a method whose declared MemberNotNull postcondition establishes _f.
                    s.Members = "    Private _f As String?
    <MemberNotNull(NameOf(_f))>
    Private Function Prepare() As Integer
        _f = ""x""
        Return 1
    End Function
"
                    s.Body = "        {CALL}
        Return _f.Length"
                    s.Parameters = "x As Integer" : s.ParametersPlain = "x As Integer" : s.Arguments = "Prepare()" : s.TargetBody = ""
                Case "NestedByRefArgument"
                    ' The argument calls a method whose <NotNull> ByRef parameter establishes the local.
                    s.Members = "    Private Shared Function SetIt(<NotNull> ByRef x As String?) As Integer
        x = ""x""
        Return 1
    End Function
"
                    s.Body = "        Dim s As String? = Nothing
        {CALL}
        Return s.Length"
                    s.Parameters = "y As Integer" : s.ParametersPlain = "y As Integer" : s.Arguments = "SetIt(s)" : s.TargetBody = ""
                Case "NestedNotNullValueArgument"
                    ' The argument calls a guard whose <NotNull> by-value parameter establishes the local (direct local-state change).
                    s.Members = "    Private Shared Function CheckNotNull(<NotNull> x As String?) As Integer
        If x Is Nothing Then Throw New System.ArgumentNullException()
        Return 1
    End Function
"
                    s.Body = "        Dim s As String? = Nothing
        {CALL}
        Return s.Length"
                    s.Parameters = "y As Integer" : s.ParametersPlain = "y As Integer" : s.Arguments = "CheckNotNull(s)" : s.TargetBody = ""
                Case "OwnByRefPostcondition"
                    ' The target's own declared <NotNull> ByRef postcondition.
                    s.Members = ""
                    s.Body = "        Dim s As String? = Nothing
        {CALL}
        Return s.Length"
                    s.Parameters = "<NotNull> ByRef x As String?" : s.ParametersPlain = "ByRef x As String?" : s.Arguments = "s" : s.TargetBody = "        x = ""x"""
                Case "OwnDoesNotReturnIf"
                    ' The target's own declared <DoesNotReturnIf(False)> parameter contract (an assertion).
                    s.Members = ""
                    s.Body = "        Dim s As String? = Nothing
        {CALL}
        Return s.Length"
                    s.Parameters = "<DoesNotReturnIf(False)> condition As Boolean" : s.ParametersPlain = "condition As Boolean" : s.Arguments = "s IsNot Nothing" : s.TargetBody = "        If Not condition Then Throw New System.InvalidOperationException()"
                Case "ConstructorByRefMemberArgument"
                    ' A ByRef member argument in a constructor: the existing analysis treats it as possibly clearing the member.
                    s.Members = "    Private _f As String
"
                    s.Body = "        _f = ""x""
        {CALL}"
                    s.Parameters = "ByRef x As String?" : s.ParametersPlain = "ByRef x As String?" : s.Arguments = "_f" : s.TargetBody = ""
                    s.IsConstructor = True
                Case Else
                    Throw New System.ArgumentException(name)
            End Select
            Return s
        End Function

        Private Shared Function Sources(s As Scenario, kind As String) As String()
            Dim callText As String
            Dim extra As String = ""
            Dim partialPart As String = Nothing
            Select Case kind
                Case "NoCall"
                    callText = ""
                Case "Ordinary"
                    callText = "Ordinary(" & s.Arguments & ")"
                    extra = "    Private Sub Ordinary(" & s.Parameters & ")
" & s.TargetBody & "
    End Sub
"
                Case "Implemented"
                    callText = "Target(" & s.Arguments & ")"
                    extra = "    Partial Private Sub Target(" & s.Parameters & ")
    End Sub
"
                    partialPart = "
Partial Public Class C
    Private Sub Target(" & s.ParametersPlain & ")
" & s.TargetBody & "
    End Sub
End Class
"
                Case "Erased"
                    callText = "Target(" & s.Arguments & ")"
                    extra = "    Partial Private Sub Target(" & s.Parameters & ")
    End Sub
"
                Case Else
                    Throw New System.ArgumentException(kind)
            End Select

            Dim header = If(s.IsConstructor, "    Public Sub New()", "    Public Function M() As Integer")
            Dim footer = If(s.IsConstructor, "    End Sub", "    End Function")
            Dim main = "
Imports System.Diagnostics.CodeAnalysis
Partial Public Class C
" & s.Members & extra & header & "
" & s.Body.Replace("{CALL}", callText) & "
" & footer & "
End Class
"
            If partialPart Is Nothing Then
                Return {main}
            End If
            Return {main, partialPart}
        End Function

        Private Shared Function Run(texts As String()) As String()
            Dim trees = texts.Select(Function(t, i) VisualBasicSyntaxTree.ParseText(t, VbNext, "Part" & (i + 1) & ".vb", System.Text.Encoding.UTF8)).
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
            Return diagnostics.Where(Function(d) d.Severity = DiagnosticSeverity.Warning).Select(Function(d) d.Id & " " & d.GetMessage()).OrderBy(Function(x) x, System.StringComparer.Ordinal).ToArray()
        End Function

        ''' <summary>The sound expected warning count for each kind, per scenario.</summary>
        <Theory>
        <InlineData("NestedByRefArgument", "NoCall", False, "'s' may be Nothing", 1)>
        <InlineData("NestedByRefArgument", "Ordinary", False, "'s' may be Nothing", 0)>
        <InlineData("NestedByRefArgument", "Implemented", False, "'s' may be Nothing", 0)>
        <InlineData("NestedByRefArgument", "Implemented", True, "'s' may be Nothing", 0)>
        <InlineData("NestedByRefArgument", "Erased", False, "'s' may be Nothing", 1)>
        <InlineData("NestedNotNullValueArgument", "NoCall", False, "'s' may be Nothing", 1)>
        <InlineData("NestedNotNullValueArgument", "Ordinary", False, "'s' may be Nothing", 0)>
        <InlineData("NestedNotNullValueArgument", "Implemented", False, "'s' may be Nothing", 0)>
        <InlineData("NestedNotNullValueArgument", "Implemented", True, "'s' may be Nothing", 0)>
        <InlineData("NestedNotNullValueArgument", "Erased", False, "'s' may be Nothing", 1)>
        <InlineData("OwnByRefPostcondition", "NoCall", False, "'s' may be Nothing", 1)>
        <InlineData("OwnByRefPostcondition", "Ordinary", False, "'s' may be Nothing", 0)>
        <InlineData("OwnByRefPostcondition", "Implemented", False, "'s' may be Nothing", 0)>
        <InlineData("OwnByRefPostcondition", "Implemented", True, "'s' may be Nothing", 0)>
        <InlineData("OwnByRefPostcondition", "Erased", False, "'s' may be Nothing", 1)>
        <InlineData("OwnDoesNotReturnIf", "NoCall", False, "'s' may be Nothing", 1)>
        <InlineData("OwnDoesNotReturnIf", "Ordinary", False, "'s' may be Nothing", 0)>
        <InlineData("OwnDoesNotReturnIf", "Implemented", False, "'s' may be Nothing", 0)>
        <InlineData("OwnDoesNotReturnIf", "Implemented", True, "'s' may be Nothing", 0)>
        <InlineData("OwnDoesNotReturnIf", "Erased", False, "'s' may be Nothing", 1)>
        <InlineData("ConstructorByRefMemberArgument", "NoCall", False, "BC42517", 0)>
        <InlineData("ConstructorByRefMemberArgument", "Ordinary", False, "BC42517", 1)>
        <InlineData("ConstructorByRefMemberArgument", "Implemented", False, "BC42517", 1)>
        <InlineData("ConstructorByRefMemberArgument", "Implemented", True, "BC42517", 1)>
        <InlineData("ConstructorByRefMemberArgument", "Erased", False, "BC42517", 0)>
        Public Sub ArgumentEffects(scenarioName As String, kind As String, implementationFirst As Boolean, pattern As String, expected As Integer)
            Dim texts = Sources(GetScenario(scenarioName), kind)
            If implementationFirst AndAlso texts.Length = 2 Then
                texts = {texts(1), texts(0)}
            End If
            Dim result = Run(texts)
            Dim path = System.Environment.GetEnvironmentVariable("VBNEXT_SUPP_OBSERVATIONS")
            If Not String.IsNullOrEmpty(path) Then
                System.IO.File.AppendAllText(path, scenarioName & "/" & kind & "/implFirst=" & implementationFirst & ": " & If(result.Length = 0, "(no warnings)", String.Join(" | ", result)) & System.Environment.NewLine)
            End If
            Dim actual = result.Count(Function(d) d.Contains(pattern))
            Assert.True(expected = actual, scenarioName & "/" & kind & ": expected " & expected & " warning(s) matching '" & pattern & "', actual " & actual & ": " & String.Join(" | ", result))
        End Sub

        ''' <summary>
        ''' NON-DISCRIMINATING (r1 result, t504u section 5): with a MemberNotNull method called inside an argument, the
        ''' existing analysis reports '_f' may be Nothing for every variant, including the executable ordinary and
        ''' implemented controls, so this scenario cannot show a removed-argument effect. It is kept as an observation
        ''' that all four variants agree; no verification is claimed from it.
        ''' </summary>
        <Fact>
        Public Sub NonDiscriminating_NestedMemberContractArgument_AllVariantsAgree()
            Dim counts = {"NoCall", "Ordinary", "Implemented", "Erased"}.Select(Function(k) Run(Sources(GetScenario("NestedMemberContractArgument"), k)).Count(Function(d) d.Contains("'_f' may be Nothing"))).ToArray()
            Assert.True(counts.Distinct().Count() = 1, "variants differ: " & String.Join(",", counts))
        End Sub
    End Class
End Namespace
