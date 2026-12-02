' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Linq
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-2M.4, VB-030: substitution that changes a tuple's ValueTuple type arguments keeps the tuple's logical element
    ''' annotations, with the same member rule as type arguments: an annotated element stays annotated, and an element
    ''' that is a type parameter takes the annotation of the containing type's argument. The shared definition is not
    ''' written.
    ''' </summary>
    Public Class NullableTupleSubstitutionTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)

        Private Shared ReadOnly Enabled As VisualBasicCompilationOptions = TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable)

        Private Const HolderSource As String = "
Public Class Holder(Of T As Class)
    Public PairField As (T?, String)
    Public ReadOnly Property PairProperty As (T?, String)
        Get
            Return Nothing
        End Get
    End Property
    Public Function Pair() As (T?, String)
        Return Nothing
    End Function
    Public Function Other() As (T, String?)
        Return Nothing
    End Function
    Public Sub Take(p As (T?, String))
    End Sub
    Public Function Nested() As (T?, (T, String?))
        Return Nothing
    End Function
    Public Function Long9() As (T?, String, String, String, String, String, String, T, String?)
        Return Nothing
    End Function
    Public Function Named() As (A As T?, B As String)
        Return Nothing
    End Function
    Public Function Arr() As (T?, String)()
        Return Nothing
    End Function
    Public Function Listed() As System.Collections.Generic.List(Of (T?, String))
        Return Nothing
    End Function
End Class
"

        Private Const UseSource As String = "
Public Class Use
    Public Sub M(plain As Holder(Of String), annotated As Holder(Of String?))
        Dim inferred = plain.Pair()
    End Sub
End Class
"

        <Fact>
        Public Sub Source_PlainArgument_KeepsDeclaredElementAnnotations()
            Dim compilation = CreateCompilation({HolderSource, UseSource}, options:=Enabled, parseOptions:=VbNext, targetFramework:=TargetFramework.Net100)
            Assert.Empty(compilation.GetDiagnostics().Where(Function(d) d.Severity = DiagnosticSeverity.Error))
            Dim holder = compilation.GetTypeByMetadataName("Holder`1")
            Dim before = DefinitionPictures(holder)
            Dim plain = Argument(compilation, "plain")

            Assert.Equal("(String/Annotated, String/NotAnnotated)", Deep(MemberType(plain, "PairField")))
            Assert.Equal("(String/Annotated, String/NotAnnotated)", Deep(MemberType(plain, "PairProperty")))
            Assert.Equal("(String/Annotated, String/NotAnnotated)", Deep(MemberType(plain, "Pair")))
            Assert.Equal("(String/Annotated, String/NotAnnotated)", Deep(DirectCast(plain.GetMembers("Take").Single(), IMethodSymbol).Parameters.Single().Type))
            Assert.Equal("(String/NotAnnotated, String/Annotated)", Deep(MemberType(plain, "Other")))
            Assert.Equal("(String/Annotated, (String/NotAnnotated, String/Annotated)/None)", Deep(MemberType(plain, "Nested")))
            Assert.Equal("(String/Annotated, String/NotAnnotated, String/NotAnnotated, String/NotAnnotated, String/NotAnnotated, String/NotAnnotated, String/NotAnnotated, String/NotAnnotated, String/Annotated)", Deep(MemberType(plain, "Long9")))
            Assert.Equal("(A:String/Annotated, B:String/NotAnnotated)", Deep(MemberType(plain, "Named")))
            Assert.Equal("(String/Annotated, String/NotAnnotated)", Deep(DirectCast(MemberType(plain, "Arr"), IArrayTypeSymbol).ElementType))
            Assert.Equal("(String/Annotated, String/NotAnnotated)", Deep(DirectCast(MemberType(plain, "Listed"), INamedTypeSymbol).TypeArguments.Single()))

            ' The shared definition and its declared tuples are unchanged by substitution.
            Assert.Equal(before, DefinitionPictures(holder))
            Assert.Equal("None", String.Join(",", DirectCast(PublicTypeProjection.Unwrap(holder), NamedTypeSymbol).GetTypeArgumentNullableAnnotations()))
        End Sub

        <Fact>
        Public Sub Source_AnnotatedArgument_AnnotatesTypeParameterElements()
            Dim compilation = CreateCompilation({HolderSource, UseSource}, options:=Enabled, parseOptions:=VbNext, targetFramework:=TargetFramework.Net100)
            Dim annotated = Argument(compilation, "annotated")
            Assert.Equal("(String/Annotated, String/NotAnnotated)", Deep(MemberType(annotated, "Pair")))
            Assert.Equal("(String/Annotated, String/Annotated)", Deep(MemberType(annotated, "Other")))
            Assert.Equal("(String/Annotated, (String/Annotated, String/Annotated)/None)", Deep(MemberType(annotated, "Nested")))
        End Sub

        <Fact>
        Public Sub Source_InferredLocal_KeepsElementAnnotations()
            Dim compilation = CreateCompilation({HolderSource, UseSource}, options:=Enabled, parseOptions:=VbNext, targetFramework:=TargetFramework.Net100)
            Dim tree = compilation.SyntaxTrees(1)
            Dim model = compilation.GetSemanticModel(tree)
            Dim declarator = tree.GetRoot().DescendantNodes().OfType(Of Syntax.ModifiedIdentifierSyntax)().Single(Function(n) n.Identifier.ValueText = "inferred")
            Assert.Equal("(String/Annotated, String/NotAnnotated)", Deep(DirectCast(model.GetDeclaredSymbol(declarator), ILocalSymbol).Type))
        End Sub

        <Fact>
        Public Sub SubstitutedTuples_AreIndependent_AndEqualityIsUnchanged()
            Dim compilation = CreateCompilation({HolderSource, UseSource}, options:=Enabled, parseOptions:=VbNext, targetFramework:=TargetFramework.Net100)
            Dim plain = Argument(compilation, "plain")
            Dim annotated = Argument(compilation, "annotated")
            Dim pair = MemberType(plain, "Pair")
            Dim other = MemberType(plain, "Other")
            Dim annotatedPair = MemberType(annotated, "Pair")

            ' Two members whose substituted tuples have the same CLR type keep their own annotations.
            Assert.Equal("(String/Annotated, String/NotAnnotated)", Deep(pair))
            Assert.Equal("(String/NotAnnotated, String/Annotated)", Deep(other))

            Assert.True(SymbolEqualityComparer.Default.Equals(pair, other))
            Assert.Equal(SymbolEqualityComparer.Default.GetHashCode(pair), SymbolEqualityComparer.Default.GetHashCode(other))
            Assert.False(SymbolEqualityComparer.IncludeNullability.Equals(pair, other))
            Assert.True(SymbolEqualityComparer.IncludeNullability.Equals(pair, annotatedPair))
            Assert.Equal(DirectCast(pair, INamedTypeSymbol).TupleUnderlyingType.ToDisplayString(), DirectCast(other, INamedTypeSymbol).TupleUnderlyingType.ToDisplayString())
        End Sub

        <Fact>
        Public Sub Metadata_ImportedHolder_KeepsElementAnnotations_AcrossCompilations()
            Dim library = CreateCompilation(HolderSource, options:=Enabled, parseOptions:=VbNext, targetFramework:=TargetFramework.Net100)
            Dim reference = library.EmitToImageReference()
            For Each name In {"first", "second"}
                Dim consumer = CreateCompilation(UseSource, references:={reference}, options:=Enabled, parseOptions:=VbNext, targetFramework:=TargetFramework.Net100, assemblyName:=name)
                consumer.AssertNoDiagnostics()
                Dim holder = consumer.GetTypeByMetadataName("Holder`1")
                Dim before = DefinitionPictures(holder)
                Dim plain = Argument(consumer, "plain")
                Assert.Equal("(String/Annotated, String/NotAnnotated)", Deep(MemberType(plain, "Pair")))
                Assert.Equal("(String/NotAnnotated, String/Annotated)", Deep(MemberType(plain, "Other")))
                Assert.Equal("(String/Annotated, (String/NotAnnotated, String/Annotated)/None)", Deep(MemberType(plain, "Nested")))
                Assert.Equal("(String/Annotated, String/NotAnnotated, String/NotAnnotated, String/NotAnnotated, String/NotAnnotated, String/NotAnnotated, String/NotAnnotated, String/NotAnnotated, String/Annotated)", Deep(MemberType(plain, "Long9")))
                Assert.Equal(before, DefinitionPictures(holder))
            Next
        End Sub

        <Fact>
        Public Sub Legacy_LanguageVersion_HasNoElementAnnotations()
            Const legacyHolder = "
Public Class Holder(Of T As Class)
    Public Function Pair() As (T, String)
        Return Nothing
    End Function
End Class
Public Class Use
    Public Sub M(plain As Holder(Of String))
    End Sub
End Class
"
            Dim compilation = CreateCompilation(legacyHolder, parseOptions:=TestOptions.Regular.WithLanguageVersion(LanguageVersion.VisualBasic17_13), targetFramework:=TargetFramework.Net100)
            compilation.AssertNoDiagnostics()
            Assert.Equal("(String/None, String/None)", Deep(MemberType(Argument(compilation, "plain"), "Pair")))
        End Sub

        Private Shared Function Argument(compilation As Compilation, name As String) As INamedTypeSymbol
            Dim use = compilation.GetTypeByMetadataName("Use")
            Return DirectCast(DirectCast(use.GetMembers("M").Single(), IMethodSymbol).Parameters.Single(Function(p) p.Name = name).Type, INamedTypeSymbol)
        End Function

        Private Shared Function MemberType(type As INamedTypeSymbol, name As String) As ITypeSymbol
            Dim member = type.GetMembers(name).Single()
            Select Case member.Kind
                Case SymbolKind.Field
                    Return DirectCast(member, IFieldSymbol).Type
                Case SymbolKind.Property
                    Return DirectCast(member, IPropertySymbol).Type
                Case Else
                    Return DirectCast(member, IMethodSymbol).ReturnType
            End Select
        End Function

        Private Shared Function DefinitionPictures(holder As INamedTypeSymbol) As String
            Return String.Join(" | ", {"PairField", "Pair", "Other", "Nested", "Long9", "Named"}.Select(Function(name) name & "=" & Deep(MemberType(holder, name))))
        End Function

        Private Shared Function Deep(type As ITypeSymbol) As String
            Dim named = TryCast(type, INamedTypeSymbol)
            If named Is Nothing OrElse Not named.IsTupleType Then
                Return type.ToDisplayString()
            End If

            Return "(" & String.Join(", ", named.TupleElements.Select(Function(e) If(e.IsExplicitlyNamedTupleElement, e.Name & ":", "") & Deep(e.Type) & "/" & e.NullableAnnotation.ToString())) & ")"
        End Function

    End Class

End Namespace
