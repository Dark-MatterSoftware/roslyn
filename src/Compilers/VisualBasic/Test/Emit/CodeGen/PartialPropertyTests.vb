' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    Public Class PartialPropertyTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)
        Private Shared ReadOnly Vb17_13 As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VisualBasic17_13)

        <Fact>
        Public Sub PartialProperty_DefinitionAndImplementationMatch()
            Dim compilation = CreateCompilation("
Partial Class Program
    Private _label As String
    Partial Property Label As String
End Class
Partial Class Program
    Partial Property Label As String
        Get
            Return _label
        End Get
        Set(value As String)
            _label = value
        End Set
    End Property
    Shared Sub Main()
        Dim p As New Program()
        p.Label = ""ok""
        System.Console.Write(p.Label)
    End Sub
End Class
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)

            CompileAndVerify(compilation, expectedOutput:="ok").VerifyDiagnostics()

            Dim prop = DirectCast(compilation.GetTypeByMetadataName("Program").GetMembers("Label").Single(), IPropertySymbol)
            Assert.False(prop.IsPartialDefinition)
            Dim definition = prop.PartialDefinitionPart
            Assert.NotNull(definition)
            Assert.True(definition.IsPartialDefinition)
            Assert.Same(prop, definition.PartialImplementationPart)
            Assert.Null(prop.PartialImplementationPart)
            Assert.Null(definition.PartialDefinitionPart)
        End Sub

        <Fact>
        Public Sub PartialProperty_AccessorsSplitAcrossParts()
            Dim compilation = CreateCompilation("
Partial Class Program
    Private _label As String
    Partial Property Label As String
        Get
            Return _label
        End Get
    End Property
End Class
Partial Class Program
    Partial Property Label As String
        Set(value As String)
            _label = value
        End Set
    End Property
    Shared Sub Main()
        Dim p As New Program()
        p.Label = ""ok""
        System.Console.Write(p.Label)
    End Sub
End Class
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)

            CompileAndVerify(compilation, expectedOutput:="ok").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub PartialProperty_TypeMismatch()
            Dim compilation = CreateCompilation("
Partial Class Program
    Partial ReadOnly Property Label As String
    Partial ReadOnly Property Label As Integer
        Get
            Return 1
        End Get
    End Property
End Class
", parseOptions:=VbNext)

            compilation.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_PartialPropertyTypeMismatch, "Label").WithArguments("Label").WithLocation(4, 31))
        End Sub

        <Fact>
        Public Sub PartialProperty_ModifierMismatch()
            Dim compilation = CreateCompilation("
Partial Class Program
    Partial ReadOnly Property Label As String
    Partial Property Label As String
        Get
            Return ""ok""
        End Get
        Set(value As String)
        End Set
    End Property
End Class
", parseOptions:=VbNext)

            compilation.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_PartialPropertyModifierMismatch, "Label").WithArguments("Label").WithLocation(4, 22))
        End Sub

        <Fact>
        Public Sub PartialProperty_MissingImplementation()
            Dim compilation = CreateCompilation("
Partial Class Program
    Partial Property Label As String
End Class
", parseOptions:=VbNext)

            compilation.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_PartialPropertyDeclarationMismatch, "Label").WithArguments("Label").WithLocation(3, 22))
        End Sub

        <Fact>
        Public Sub PartialProperty_RejectedOn17_13()
            Dim compilation = CreateCompilation("
Partial Class Program
    Partial Property Label As String
End Class
", parseOptions:=Vb17_13)

            compilation.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_BadPropertyFlags1, "Partial").WithArguments("Partial").WithLocation(3, 5))
        End Sub

        <Fact>
        Public Sub PartialDefaultProperty_ReadWrite_NamedAndDefaultAccess()
            Dim compilation = CreateCompilation("
Partial Class Buffer
    Private _values As Integer()
    Public Sub New()
        _values = {1, 2, 3}
    End Sub
    Partial Default Property Item(index As Integer) As Integer
End Class
Partial Class Buffer
    Partial Default Property Item(index As Integer) As Integer
        Get
            Return _values(index)
        End Get
        Set(value As Integer)
            _values(index) = value
        End Set
    End Property
    Shared hits As Integer
    Shared box As Buffer
    Shared Function GetBuffer() As Buffer
        hits += 1
        If box Is Nothing Then box = New Buffer()
        Return box
    End Function
    Shared Sub Main()
        GetBuffer()(1) = 7
        System.Console.Write(hits)
        System.Console.Write(box.Item(1))
        Dim attribute = DirectCast(GetType(Buffer).GetCustomAttributes(GetType(System.Reflection.DefaultMemberAttribute), False)(0), System.Reflection.DefaultMemberAttribute)
        System.Console.Write(attribute.MemberName)
    End Sub
End Class
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)

            CompileAndVerify(compilation, expectedOutput:="17Item").VerifyDiagnostics()

            Dim members = compilation.GetTypeByMetadataName("Buffer").GetMembers("Item")
            Assert.Single(members)
            Dim prop = DirectCast(members.Single(), Microsoft.CodeAnalysis.VisualBasic.Symbols.PropertySymbol)
            Assert.True(prop.IsDefault)
            Assert.False(prop.IsPartialDefinition)
            Assert.NotNull(prop.PartialDefinitionPart)
            Assert.True(prop.PartialDefinitionPart.IsPartialDefinition)
            Assert.Same(prop, prop.PartialDefinitionPart.PartialImplementationPart)
            Assert.Equal(1, prop.Parameters.Length)
            Assert.Equal("index", prop.Parameters(0).Name)
            Assert.Equal(SpecialType.System_Int32, prop.Type.SpecialType)
        End Sub

        <Fact>
        Public Sub PartialDefaultProperty_ReadOnlyAndWriteOnly()
            Dim readOnlyCompilation = CreateCompilation("
Partial Class Buffer
    Private _values As Integer()
    Public Sub New()
        _values = {1, 2, 3}
    End Sub
    Partial Default ReadOnly Property Item(index As Integer) As Integer
End Class
Partial Class Buffer
    Partial Default ReadOnly Property Item(index As Integer) As Integer
        Get
            Return _values(index)
        End Get
    End Property
    Shared Sub Main()
        Dim b As New Buffer()
        System.Console.Write(b(1))
        System.Console.Write(b.Item(0))
    End Sub
End Class
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(readOnlyCompilation, expectedOutput:="21").VerifyDiagnostics()

            Dim writeOnlyCompilation = CreateCompilation("
Partial Class Buffer
    Private _values(1) As Integer
    Partial Default WriteOnly Property Item(index As Integer) As Integer
End Class
Partial Class Buffer
    Partial Default WriteOnly Property Item(index As Integer) As Integer
        Set(value As Integer)
            _values(index) = value
        End Set
    End Property
    Function Stored(index As Integer) As Integer
        Return _values(index)
    End Function
    Shared Sub Main()
        Dim b As New Buffer()
        b(0) = 4
        System.Console.Write(b.Stored(0))
    End Sub
End Class
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(writeOnlyCompilation, expectedOutput:="4").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub PartialDefaultProperty_OverloadsAndSeparateTrees()
            Dim definition = "
Partial Class Buffer
    Partial Default Property Item(index As Integer) As Integer
    Partial Default Property Item(name As String) As Integer
End Class
"
            Dim implementation = "
Partial Class Buffer
    Partial Default Property Item(index As Integer) As Integer
        Get
            Return index
        End Get
        Set(value As Integer)
        End Set
    End Property
    Partial Default Property Item(name As String) As Integer
        Get
            Return name.Length
        End Get
        Set(value As Integer)
        End Set
    End Property
    Shared Sub Main()
        Dim b As New Buffer()
        System.Console.Write(b(2))
        System.Console.Write(b(""ab""))
    End Sub
End Class
"
            Dim compilation = CreateCompilation({definition, implementation}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(compilation, expectedOutput:="22").VerifyDiagnostics()
            Assert.Equal(2, compilation.GetTypeByMetadataName("Buffer").GetMembers("Item").Length)
        End Sub

        <Fact>
        Public Sub PartialDefaultProperty_Mismatches()
            Dim typeMismatch = CreateCompilation("
Partial Class Buffer
    Partial Default Property Item(index As Integer) As Integer
    Partial Default Property Item(index As Integer) As String
        Get
            Return ""x""
        End Get
        Set(value As String)
        End Set
    End Property
End Class
", parseOptions:=VbNext)
            typeMismatch.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_PartialPropertyTypeMismatch, "Item").WithArguments("Item").WithLocation(4, 30))

            Dim missing = CreateCompilation("
Partial Class Buffer
    Partial Default Property Item(index As Integer) As Integer
End Class
", parseOptions:=VbNext)
            missing.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_PartialPropertyDeclarationMismatch, "Item").WithArguments("Item").WithLocation(3, 30))

            Dim defaultMismatch = CreateCompilation("
Partial Class Buffer
    Partial Default Property Item(index As Integer) As Integer
    Partial Property Item(index As Integer) As Integer
        Get
            Return index
        End Get
        Set(value As Integer)
        End Set
    End Property
End Class
", parseOptions:=VbNext)
            defaultMismatch.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_DefaultMissingFromProperty2, "Item").WithArguments("Public Default Property Item(index As Integer) As Integer", "Public Property Item(index As Integer) As Integer").WithLocation(4, 22),
                Diagnostic(ERRID.ERR_PartialPropertyModifierMismatch, "Item").WithArguments("Item").WithLocation(4, 22))

            Dim parameters = CreateCompilation("
Partial Class Buffer
    Partial Default Property Item(index As Integer) As Integer
    Partial Default Property Item(index As String) As Integer
        Get
            Return 1
        End Get
        Set(value As Integer)
        End Set
    End Property
End Class
", parseOptions:=VbNext)
            parameters.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_PartialPropertyDeclarationMismatch, "Item").WithArguments("Item").WithLocation(3, 30),
                Diagnostic(ERRID.ERR_PartialPropertyDeclarationMismatch, "Item").WithArguments("Item").WithLocation(4, 30))
        End Sub

        <Fact>
        Public Sub PartialDefaultProperty_LegacyVersionsKeepThePreviousDiagnostics()
            Dim source = "
Partial Class Buffer
    Partial Default Property Item(index As Integer) As Integer
End Class
Partial Class Buffer
    Partial Default Property Item(index As Integer) As Integer
        Get
            Return index
        End Get
        Set(value As Integer)
            Return
        End Set
    End Property
End Class
"
            For Each options In {TestOptions.Regular, TestOptions.RegularLatest, Vb17_13}
                Dim compilation = CreateCompilation(source, parseOptions:=options)
                compilation.VerifyDiagnostics(
                    Diagnostic(ERRID.ERR_EndProp, "Partial Default Property Item(index As Integer) As Integer").WithLocation(3, 5),
                    Diagnostic(ERRID.ERR_BadPropertyFlags1, "Partial").WithArguments("Partial").WithLocation(3, 5),
                    Diagnostic(ERRID.ERR_PropMustHaveGetSet, "Item").WithLocation(3, 30),
                    Diagnostic(ERRID.ERR_BadPropertyFlags1, "Partial").WithArguments("Partial").WithLocation(6, 5),
                    Diagnostic(ERRID.ERR_DuplicateProcDef1, "Item").WithArguments("Public Default Property Item(index As Integer) As Integer").WithLocation(3, 30))
            Next
        End Sub

        <Fact>
        Public Sub OrdinaryDefaultProperty_StillRequiresABody()
            Dim compilation = CreateCompilation("
Class Buffer
    Default Property Item(index As Integer) As Integer
End Class
", parseOptions:=VbNext)
            compilation.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_EndProp, "Default Property Item(index As Integer) As Integer").WithLocation(3, 5),
                Diagnostic(ERRID.ERR_PropMustHaveGetSet, "Item").WithLocation(3, 22))
        End Sub
    End Class
End Namespace
