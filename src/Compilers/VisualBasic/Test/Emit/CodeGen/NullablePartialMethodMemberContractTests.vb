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
    ''' IDE-3C-X1 supplemental verification (t503u section 3): member-not-null contracts on partial methods and
    ''' erased partial-method calls. Tests only; written before any further production change.
    ''' Every expectation is the sound result: a call that is removed by the compiler executes nothing and must not
    ''' establish a member-not-null fact, and a partial method with an implementation must behave like the
    ''' equivalent ordinary method.
    ''' </summary>
    Public Class NullablePartialMethodMemberContractTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)

        Private Shared Function Tree(text As String, path As String) As SyntaxTree
            Return VisualBasicSyntaxTree.ParseText(text, VbNext, path, System.Text.Encoding.UTF8)
        End Function

        Private Shared Function Run(nullable As NullableContextOptions, ParamArray texts As String()) As String()
            ' r2: the default test references do not define MemberNotNullAttribute (r1 fault); it is declared in source,
            ' which is how the VB.Next attribute recognition (by name) sees it on both target frameworks.
            Dim trees = texts.Select(Function(t, i) Tree(t, "Part" & (i + 1) & ".vb")).Concat({Tree(AttributeSource, "Attributes.vb")}).ToArray()
            Dim c = CreateCompilation(trees, options:=TestOptions.ReleaseDll.WithNullableContext(nullable))
            Dim diagnostics As ImmutableArray(Of Diagnostic)
            Try
                diagnostics = c.GetDiagnostics()
            Catch ex As Exception
                Assert.True(False, "X-1: compilation threw " & ex.GetType().FullName & ": " & ex.Message)
                Throw
            End Try
            Dim errors = diagnostics.Where(Function(d) d.Severity = DiagnosticSeverity.Error).ToArray()
            Assert.True(errors.Length = 0, "unexpected errors: " & String.Join(" | ", errors.Select(Function(d) d.ToString())))
            Dim result = diagnostics.Where(Function(d) d.Severity = DiagnosticSeverity.Warning).Select(Function(d) d.Id & " " & d.GetMessage()).OrderBy(Function(s) s, StringComparer.Ordinal).ToArray()
            Dim path = System.Environment.GetEnvironmentVariable("VBNEXT_SUPP_OBSERVATIONS")
            If Not String.IsNullOrEmpty(path) Then
                System.IO.File.AppendAllText(path, "[" & nullable.ToString() & "] " & texts.Length & " tree(s): " & If(result.Length = 0, "(no warnings)", String.Join(" | ", result)) & System.Environment.NewLine)
            End If
            Return result
        End Function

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
End Namespace
"

        Private Shared Function Count(diagnostics As String(), id As String) As Integer
            Return diagnostics.Count(Function(d) d.StartsWith(id & " ", StringComparison.Ordinal))
        End Function

        Private Const CtorCallsInit As String = "
Imports System.Diagnostics.CodeAnalysis
Partial Public Class C
    Private _f As String
    Public Sub New()
        Init()
    End Sub
End Class
"
        Private Const DefinitionWithContract As String = "
Imports System.Diagnostics.CodeAnalysis
Partial Public Class C
    <MemberNotNull(NameOf(_f))>
    Partial Private Sub Init()
    End Sub
End Class
"
        Private Const DefinitionWithoutContract As String = "
Partial Public Class C
    Partial Private Sub Init()
    End Sub
End Class
"
        Private Const ImplementationAssigns As String = "
Partial Public Class C
    Private Sub Init()
        _f = ""x""
    End Sub
End Class
"
        Private Const ImplementationDoesNotAssign As String = "
Partial Public Class C
    Private Sub Init()
    End Sub
End Class
"
        Private Const ImplementationWithContractAssigns As String = "
Imports System.Diagnostics.CodeAnalysis
Partial Public Class C
    <MemberNotNull(NameOf(_f))>
    Private Sub Init()
        _f = ""x""
    End Sub
End Class
"
        Private Const CtorNoCall As String = "
Partial Public Class C
    Private _f As String
    Public Sub New()
    End Sub
End Class
"

        ''' <summary>Erased call (no implementation) whose definition declares MemberNotNull: the constructor must still report
        ''' the uninitialized member exactly as if the call were absent. Both tree orders.</summary>
        <Theory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub ErasedCall_DefinitionContract_DoesNotFabricateConstructorProof(callerFirst As Boolean)
            Dim control = Run(NullableContextOptions.Enable, CtorNoCall)
            Dim actual = If(callerFirst, Run(NullableContextOptions.Enable, CtorCallsInit, DefinitionWithContract), Run(NullableContextOptions.Enable, DefinitionWithContract, CtorCallsInit))
            Assert.Equal(1, Count(control, "BC42517"))
            Assert.Equal(Count(control, "BC42517"), Count(actual, "BC42517"))
        End Sub

        ''' <summary>Erased call whose definition declares MemberNotNull: a later dereference of the nullable member must still warn.</summary>
        <Theory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub ErasedCall_DefinitionContract_DoesNotFabricateDereferenceProof(callerFirst As Boolean)
            Const caller As String = "
Partial Public Class C
    Private _f As String?
    Public Function M() As Integer
        Init()
        Return _f.Length
    End Function
End Class
"
            Const noCall As String = "
Partial Public Class C
    Private _f As String?
    Public Function M() As Integer
        Return _f.Length
    End Function
End Class
"
            Dim control = Run(NullableContextOptions.Enable, noCall)
            Dim actual = If(callerFirst, Run(NullableContextOptions.Enable, caller, DefinitionWithContract), Run(NullableContextOptions.Enable, DefinitionWithContract, caller))
            Assert.True(Count(control, "BC42506") + Count(control, "BC42507") >= 1 OrElse control.Length >= 1, "control must warn: " & String.Join(" | ", control))
            Assert.Equal(control, actual.Where(Function(d) control.Contains(d) OrElse Not d.StartsWith("BC4251", StringComparison.Ordinal)).ToArray())
            Assert.Equal(control.Length, actual.Length)
        End Sub

        ''' <summary>Arguments of an erased call are not evaluated; an assignment made inside an argument must not prove the member.</summary>
        <Fact>
        Public Sub ErasedCall_ArgumentEffects_DoNotProveMember()
            Const withCall As String = "
Partial Public Class C
    Private _f As String?
    Public Function M() As Integer
        Consume(Assign())
        Return _f.Length
    End Function
    Private Function Assign() As String
        _f = ""x""
        Return ""y""
    End Function
    Partial Private Sub Consume(v As String)
    End Sub
End Class
"
            Const ordinaryCall As String = "
Partial Public Class C
    Private _f As String?
    Public Function M() As Integer
        Consume(Assign())
        Return _f.Length
    End Function
    Private Function Assign() As String
        _f = ""x""
        Return ""y""
    End Function
    Private Sub Consume(v As String)
    End Sub
End Class
"
            Const noCall As String = "
Partial Public Class C
    Private _f As String?
    Public Function M() As Integer
        Return _f.Length
    End Function
    Private Function Assign() As String
        _f = ""x""
        Return ""y""
    End Function
End Class
"
            Dim control = Run(NullableContextOptions.Enable, noCall)
            Dim ordinary = Run(NullableContextOptions.Enable, ordinaryCall)
            Dim erased = Run(NullableContextOptions.Enable, withCall)
            Assert.Equal(control, erased)
            Assert.True(control.Length >= 1, "control must warn on the dereference")
            ' Informational: an ordinary call evaluates Assign(), so the member may be proved there.
            Assert.NotNull(ordinary)
        End Sub

        ''' <summary>Partial definition carries the contract, implementation assigns: same as the ordinary method (no warnings for _f). Both orders.</summary>
        <Theory>
        <InlineData(0)>
        <InlineData(1)>
        <InlineData(2)>
        Public Sub Implemented_DefinitionContract_Assigns_MatchesOrdinary(order As Integer)
            Dim ordinary = Run(NullableContextOptions.Enable, "
Imports System.Diagnostics.CodeAnalysis
Public Class C
    Private _f As String
    Public Sub New()
        Init()
    End Sub
    <MemberNotNull(NameOf(_f))>
    Private Sub Init()
        _f = ""x""
    End Sub
End Class
")
            Dim actual = RunOrder(order, ImplementationAssigns)
            Assert.Equal(ordinary, actual)
            Assert.Equal(0, Count(actual, "BC42517"))
        End Sub

        Private Shared Function RunOrder(order As Integer, implementation As String, Optional definition As String = DefinitionWithContract) As String()
            Select Case order
                Case 0 : Return Run(NullableContextOptions.Enable, CtorCallsInit, definition, implementation)
                Case 1 : Return Run(NullableContextOptions.Enable, implementation, definition, CtorCallsInit)
                Case Else : Return Run(NullableContextOptions.Enable, definition, implementation, CtorCallsInit)
            End Select
        End Function

        ''' <summary>Partial definition carries the contract, implementation does not assign: the implementation must report the
        ''' unsatisfied contract exactly as the ordinary method does.</summary>
        <Theory>
        <InlineData(0)>
        <InlineData(1)>
        <InlineData(2)>
        Public Sub Implemented_DefinitionContract_Unfulfilled_MatchesOrdinary(order As Integer)
            Dim ordinary = Run(NullableContextOptions.Enable, "
Imports System.Diagnostics.CodeAnalysis
Public Class C
    Private _f As String
    Public Sub New()
        Init()
    End Sub
    <MemberNotNull(NameOf(_f))>
    Private Sub Init()
    End Sub
End Class
")
            Dim actual = RunOrder(order, ImplementationDoesNotAssign)
            Assert.Equal(ordinary, actual)
        End Sub

        ''' <summary>The implementation part carries the contract (VB merges attributes of both parts onto the partial method).</summary>
        <Theory>
        <InlineData(0)>
        <InlineData(1)>
        <InlineData(2)>
        Public Sub Implemented_ImplementationContract_MatchesOrdinary(order As Integer)
            Dim ordinary = Run(NullableContextOptions.Enable, "
Imports System.Diagnostics.CodeAnalysis
Public Class C
    Private _f As String
    Public Sub New()
        Init()
    End Sub
    <MemberNotNull(NameOf(_f))>
    Private Sub Init()
        _f = ""x""
    End Sub
End Class
")
            Dim actual = RunOrder(order, ImplementationWithContractAssigns, DefinitionWithoutContract)
            Assert.Equal(ordinary, actual)
        End Sub

        ''' <summary>Recursive member-contract dependency A -> B -> A where B is a partial method with an implementation. This reaches
        ''' ContractCycle -> MemberContractCallees(B); results must equal the same program with B as an ordinary method.</summary>
        <Theory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub RecursiveContract_PartialMatchesOrdinary(definitionFirst As Boolean)
            Const main As String = "
Imports System.Diagnostics.CodeAnalysis
Partial Public Class C
    Private _f As String
    Private _g As String
    Public Sub New()
        A()
    End Sub
    <MemberNotNull(NameOf(_f))>
    Private Sub A()
        B()
        _f = ""x""
    End Sub
End Class
"
            Const def As String = "
Imports System.Diagnostics.CodeAnalysis
Partial Public Class C
    <MemberNotNull(NameOf(_g))>
    Partial Private Sub B()
    End Sub
End Class
"
            Const impl As String = "
Partial Public Class C
    Private Sub B()
        A()
        _g = ""y""
    End Sub
End Class
"
            Const ordinaryB As String = "
Imports System.Diagnostics.CodeAnalysis
Partial Public Class C
    <MemberNotNull(NameOf(_g))>
    Private Sub B()
        A()
        _g = ""y""
    End Sub
End Class
"
            Dim ordinary = Run(NullableContextOptions.Enable, main, ordinaryB)
            Dim actual = If(definitionFirst, Run(NullableContextOptions.Enable, def, impl, main), Run(NullableContextOptions.Enable, main, impl, def))
            Assert.Equal(ordinary, actual)
        End Sub

        ''' <summary>Recursive contract where the partial B has no implementation: the erased call must not prove _g.</summary>
        <Fact>
        Public Sub RecursiveContract_ErasedPartial_DoesNotProveMember()
            Dim actual = Run(NullableContextOptions.Enable, "
Imports System.Diagnostics.CodeAnalysis
Partial Public Class C
    Private _f As String
    Private _g As String
    Public Sub New()
        A()
    End Sub
    <MemberNotNull(NameOf(_f))>
    Private Sub A()
        B()
        _f = ""x""
    End Sub
    <MemberNotNull(NameOf(_g))>
    Partial Private Sub B()
    End Sub
End Class
")
            Dim control = Run(NullableContextOptions.Enable, "
Imports System.Diagnostics.CodeAnalysis
Partial Public Class C
    Private _f As String
    Private _g As String
    Public Sub New()
        A()
    End Sub
    <MemberNotNull(NameOf(_f))>
    Private Sub A()
        _f = ""x""
    End Sub
End Class
")
            Assert.Equal(control, actual)
        End Sub

        ''' <summary>Existing directive behaviour: project Disable with #Nullable Enable in the caller tree behaves like project Enable
        ''' for the erased-call constructor case; project Disable without a directive reports nothing.</summary>
        <Fact>
        Public Sub Directives_ErasedCallContract()
            Dim enabledCaller = "#Nullable Enable" & CtorCallsInit
            Dim control = Run(NullableContextOptions.Disable, "#Nullable Enable" & CtorNoCall)
            Dim actual = Run(NullableContextOptions.Disable, enabledCaller, DefinitionWithContract)
            Assert.Equal(Count(control, "BC42517"), Count(actual, "BC42517"))
            Dim disabled = Run(NullableContextOptions.Disable, CtorCallsInit, DefinitionWithContract)
            Assert.Empty(disabled)
        End Sub
    End Class
End Namespace
