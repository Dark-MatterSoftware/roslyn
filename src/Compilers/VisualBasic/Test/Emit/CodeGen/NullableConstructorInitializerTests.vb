' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' Instance initializers are analyzed once, when the chained base-constructor call returns. Object creation,
    ''' including creation inside an initializer, does not end the constructor prologue. The process-terminating
    ''' form of the former defect is covered out of process by NullableConstructorInitializerProcessTests.
    ''' </summary>
    Public Class NullableConstructorInitializerTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)

        Private Const Reproducer As String = "
Class Provider
    Public Sub New()
    End Sub

    Private ReadOnly sb As New System.Text.StringBuilder()
End Class
"

        <Theory>
        <InlineData(NullableContextOptions.Enable)>
        <InlineData(NullableContextOptions.Warnings)>
        <InlineData(NullableContextOptions.Annotations)>
        <InlineData(NullableContextOptions.Disable)>
        Public Sub Reproducer_HasNoDiagnostics(nullable As NullableContextOptions)
            Dim compilation = Compile(Reproducer, nullable)
            compilation.VerifyDiagnostics()
            compilation.VerifyEmitDiagnostics()
        End Sub

        <Fact>
        Public Sub Reproducer_LegacyLanguageVersion_HasNoDiagnostics()
            Dim compilation = CreateCompilation(Reproducer, options:=TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable), parseOptions:=TestOptions.Regular.WithLanguageVersion(LanguageVersion.VisualBasic17_13))
            compilation.VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ConstructorForms_ApplyInitializersWithoutRecursion()
            ' Parameterized, implicit and explicit MyBase.New, MyBase.New with an object-creation argument, Me.New,
            ' field and auto-property As New initializers, several initializers, and creation in the body.
            Dim compilation = Compile("
Public Class Holder
    Public Sub New(value As Object)
    End Sub
End Class
Public Class WithParameters
    Private ReadOnly _items As New System.Collections.Generic.List(Of String)()
    Private _name As String
    Public Sub New(name As String)
        _name = name
    End Sub
End Class
Public Class ExplicitBase
    Inherits Holder
    Private ReadOnly _builder As New System.Text.StringBuilder()
    Public Sub New(value As Object)
        MyBase.New(value)
    End Sub
End Class
Public Class BaseWithCreationArgument
    Inherits Holder
    Private ReadOnly _builder As New System.Text.StringBuilder()
    Public Sub New()
        MyBase.New(New System.Text.StringBuilder())
    End Sub
End Class
Public Class Chained
    Private ReadOnly _builder As New System.Text.StringBuilder()
    Public Sub New()
    End Sub
    Public Sub New(seed As String)
        Me.New()
        _builder.Append(seed)
    End Sub
End Class
Public Class MultipleInitializers
    Private ReadOnly _first As New System.Text.StringBuilder()
    Private ReadOnly _second As New System.Collections.Generic.List(Of String)()
    Public Property Third As New System.Text.StringBuilder()
    Public Sub New()
        Dim local As New System.Text.StringBuilder()
        local.Append(_first.ToString())
        _second.Add(Third.ToString())
    End Sub
End Class
")
            compilation.VerifyDiagnostics()
            compilation.VerifyEmitDiagnostics()
        End Sub

        <Fact>
        Public Sub Initializers_AreNotSkipped_UninitializedMemberStillWarns()
            ' The As New and literal initializers satisfy their members; the member without one still warns once per
            ' constructor, as it does when no As New initializer is present.
            Dim compilation = Compile("
Public Class Customer
    Private s As String = ""x""
    Private ReadOnly sb As New System.Text.StringBuilder()
    Private t As String
    Public Sub New()
    End Sub
    Public Sub New(value As Integer)
        MyBase.New()
    End Sub
End Class
")
            Dim diagnostics = compilation.GetDiagnostics()
            Assert.Equal({"7:WRN_UninitializedNonNullableMember:t", "10:WRN_UninitializedNonNullableMember:t"}, Describe(diagnostics))
        End Sub

        <Fact>
        Public Sub Initializers_AreAppliedOnce()
            ' A Nothing-producing initializer is reported once even when another initializer creates an object.
            Dim compilation = Compile("
Public Class Customer
    Private Shared Function Find() As String?
        Return Nothing
    End Function
    Private _name As String = Find()
    Private ReadOnly _sb As New System.Text.StringBuilder()
    Public Sub New()
    End Sub
End Class
")
            Assert.Equal({"6:WRN_PossibleNullAssignment:_name", "9:WRN_UninitializedNonNullableMember:_name"}, Describe(compilation.GetDiagnostics()))
        End Sub

        <Fact>
        Public Sub InitializerFacts_AreVisibleAfterTheBaseCall()
            Dim source = "
Public Class Provider
    Private ReadOnly sb As New System.Text.StringBuilder()
    Private note As String?
    Public Sub New()
        MyBase.New()
        Dim a = sb.Length
        Dim b = note.Length
    End Sub
End Class
"
            Dim compilation = Compile(source)
            Assert.Equal({"8:WRN_PossibleNullReference:note"}, Describe(compilation.GetDiagnostics()))

            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim names = tree.GetRoot().DescendantNodes().OfType(Of IdentifierNameSyntax)().ToArray()
            Dim builder = names.Single(Function(name) name.Identifier.ValueText = "sb" AndAlso TypeOf name.Parent Is MemberAccessExpressionSyntax)
            Dim note = names.Single(Function(name) name.Identifier.ValueText = "note" AndAlso TypeOf name.Parent Is MemberAccessExpressionSyntax)
            Assert.Equal(NullableFlowState.NotNull, model.GetTypeInfo(builder).Nullability.FlowState)
            Assert.Equal(NullableFlowState.MaybeNull, model.GetTypeInfo(note).Nullability.FlowState)
        End Sub

        <Fact>
        Public Sub SemanticQueriesInAnotherMethod_Complete()
            ' Querying a caller analyzes the constructor through its body proof, the path the editor uses.
            Dim source = Reproducer & "
Class Consumer
    Function Make() As Integer
        Dim p = New Provider()
        Return p.GetHashCode()
    End Function
End Class
"
            Dim compilation = Compile(source)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim creation = tree.GetRoot().DescendantNodes().OfType(Of ObjectCreationExpressionSyntax)().Single(Function(node) node.Type.ToString() = "Provider")
            Assert.Equal(NullableFlowState.NotNull, model.GetTypeInfo(creation).Nullability.FlowState)
            Assert.Empty(model.GetDiagnostics())
        End Sub

        Private Shared Function Describe(diagnostics As IEnumerable(Of Diagnostic)) As String()
            Return diagnostics.
                OrderBy(Function(diagnostic) diagnostic.Location.SourceSpan.Start).
                Select(Function(diagnostic) $"{diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1}:{CType(diagnostic.Code, ERRID)}:{diagnostic.GetMessage().Split("'"c)(1)}").
                ToArray()
        End Function

        Private Function Compile(source As String, Optional nullable As NullableContextOptions = NullableContextOptions.Enable) As VisualBasicCompilation
            Return CreateCompilation(source, options:=TestOptions.ReleaseDll.WithNullableContext(nullable), parseOptions:=VbNext)
        End Function
    End Class

End Namespace
