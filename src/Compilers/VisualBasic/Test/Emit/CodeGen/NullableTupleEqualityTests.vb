' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Generic
Imports System.Collections.Immutable
Imports System.Linq
Imports Microsoft.CodeAnalysis.CSharp
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-2L.2 (IDE-2K K.5, VB-030). SymbolEqualityComparer.IncludeNullability compares a tuple's logical element
    ''' annotations, recursively, as C# does. Default equality and hashing are unchanged.
    ''' </summary>
    Public Class NullableTupleEqualityTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)
        Private Shared ReadOnly Enabled As VisualBasicCompilationOptions = TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable)
        Private Shared ReadOnly CSharpPreview As CSharpParseOptions = CSharpParseOptions.Default.WithLanguageVersion(Microsoft.CodeAnalysis.CSharp.LanguageVersion.Preview)
        Private Shared ReadOnly CSharpNullable As CSharpCompilationOptions =
            New CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary).WithNullableContextOptions(NullableContextOptions.Enable)

        Private Const VisualBasicDeclarations As String = "
Public Class Decls
    Public A1 As (String?, String)
    Public A2 As (String, String)
    Public A3 As (String?, String)
    Public N1 As (x As String?, y As String)
    Public D1 As ((String?, Integer), Integer)
    Public D2 As ((String, Integer), Integer)
    Public M1 As ((Integer, name As String?), Integer)
    Public M2 As ((Integer, name As String), Integer)
    Public G1 As System.Collections.Generic.List(Of (String?, Integer))
    Public G2 As System.Collections.Generic.List(Of (String, Integer))
    Public R1 As (String?, String)()
    Public R2 As (String, String)()
    Public L1 As (String, String, String, String, String, String, String, String?)
    Public L2 As (String, String, String, String, String, String, String, String)
    Public V1 As (Integer?, String)
    Public V2 As (Integer, String)
    Public C1 As System.Collections.Generic.List(Of String?)
    Public C2 As System.Collections.Generic.List(Of String)
#Nullable Disable
    Public O1 As (String, String)
#Nullable Restore
End Class
"

        Private Const CSharpDeclarations As String = "
#nullable enable
public class Decls
{
    public (string?, string) A1;
    public (string, string) A2;
    public (string?, string) A3;
    public (string? x, string y) N1;
    public ((string?, int), int) D1;
    public ((string, int), int) D2;
    public ((int, string? name), int) M1;
    public ((int, string name), int) M2;
    public System.Collections.Generic.List<(string?, int)> G1;
    public System.Collections.Generic.List<(string, int)> G2;
    public (string?, string)[] R1;
    public (string, string)[] R2;
    public (string, string, string, string, string, string, string, string?) L1;
    public (string, string, string, string, string, string, string, string) L2;
    public (int?, string) V1;
    public (int, string) V2;
    public System.Collections.Generic.List<string?> C1;
    public System.Collections.Generic.List<string> C2;
#nullable disable
    public (string, string) O1;
#nullable restore
}
"

        ''' <summary>
        ''' The IDE-2K.5 comparison matrix. Expected values are C#'s; the test also asserts C# still produces them.
        ''' </summary>
        <Theory>
        <InlineData("A1", "A2", True, False)>
        <InlineData("A1", "A3", True, True)>
        <InlineData("A1", "N1", False, False)>
        <InlineData("D1", "D2", True, False)>
        <InlineData("M1", "M2", True, False)>
        <InlineData("G1", "G2", True, False)>
        <InlineData("R1", "R2", True, False)>
        <InlineData("L1", "L2", True, False)>
        <InlineData("O1", "A2", True, False)>
        <InlineData("O1", "A1", True, False)>
        <InlineData("V1", "V2", False, False)>
        <InlineData("C1", "C2", True, False)>
        Public Sub IncludeNullability_MatchesCSharpForTupleElementAnnotations(left As String, right As String, expectedDefault As Boolean, expectedInclude As Boolean)
            Dim csharp = CreateCSharpCompilation(CSharpDeclarations, parseOptions:=CSharpPreview, compilationOptions:=CSharpNullable, referencedAssemblies:=Net100())
            Assert.Empty(Errors(csharp))
            Dim visualBasic = CreateCompilation(VisualBasicDeclarations, options:=Enabled, parseOptions:=VbNext, targetFramework:=TargetFramework.Net100)
            Assert.Empty(Errors(visualBasic))

            Dim csharpLeft = FieldType(csharp, left)
            Dim csharpRight = FieldType(csharp, right)
            Assert.Equal(expectedDefault, SymbolEqualityComparer.Default.Equals(csharpLeft, csharpRight))
            Assert.Equal(expectedInclude, SymbolEqualityComparer.IncludeNullability.Equals(csharpLeft, csharpRight))

            Dim vbLeft = FieldType(visualBasic, left)
            Dim vbRight = FieldType(visualBasic, right)
            AssertComparison(vbLeft, vbRight, expectedDefault, expectedInclude)
        End Sub

        <Fact>
        Public Sub IncludeNullability_ComparesOwnElementAnnotationsAcrossSourceMetadataDeclaredAndInferredTuples()
            Dim library = CreateCompilation("
Public Class Shapes
    Public Shared Plain As (Name As String, Id As Integer)
    Public Shared Marked As (Name As String?, Id As Integer)
    Public Shared Marked2 As (Name As String?, Id As Integer)
End Class
", options:=Enabled, parseOptions:=VbNext)
            library.VerifyEmitDiagnostics()
            Dim consumer = CreateCompilation("
Public Class LocalShapes
    Public Shared Plain As (Name As String, Id As Integer)
    Public Shared Marked As (Name As String?, Id As Integer)
    Public Shared Marked2 As (Name As String?, Id As Integer)
End Class
Public Class Use
    Public Shared Sub M(text As String, maybe As String?)
        Dim inferredPlain = (Name:=text, Id:=1)
        Dim inferredMarked = (Name:=maybe, Id:=1)
        Dim declaredPlain As (Name As String, Id As Integer) = (text, 1)
        Dim declaredMarked As (Name As String?, Id As Integer) = (maybe, 1)
    End Sub
End Class
", options:=Enabled, parseOptions:=VbNext, references:={MetadataReference.CreateFromImage(library.EmitToArray())})
            Assert.Empty(Errors(consumer))
            Dim tree = consumer.SyntaxTrees.Single()
            Dim model = consumer.GetSemanticModel(tree)
            Dim local = Function(name As String) DirectCast(model.GetDeclaredSymbol(tree.GetRoot().DescendantNodes().OfType(Of ModifiedIdentifierSyntax)().Single(Function(n) n.Identifier.ValueText = name)), ILocalSymbol).Type
            Dim field = Function(type As String, name As String) DirectCast(consumer.GetTypeByMetadataName(type).GetMembers(name).Single(), IFieldSymbol).Type

            Dim shapes = New List(Of KeyValuePair(Of String, ITypeSymbol)) From {
                New KeyValuePair(Of String, ITypeSymbol)("source.Plain", field("LocalShapes", "Plain")),
                New KeyValuePair(Of String, ITypeSymbol)("source.Marked", field("LocalShapes", "Marked")),
                New KeyValuePair(Of String, ITypeSymbol)("source.Marked2", field("LocalShapes", "Marked2")),
                New KeyValuePair(Of String, ITypeSymbol)("metadata.Plain", field("Shapes", "Plain")),
                New KeyValuePair(Of String, ITypeSymbol)("metadata.Marked", field("Shapes", "Marked")),
                New KeyValuePair(Of String, ITypeSymbol)("declared.Plain", local("declaredPlain")),
                New KeyValuePair(Of String, ITypeSymbol)("declared.Marked", local("declaredMarked")),
                New KeyValuePair(Of String, ITypeSymbol)("inferred.Plain", local("inferredPlain")),
                New KeyValuePair(Of String, ITypeSymbol)("inferred.Marked", local("inferredMarked"))}

            Dim wrong = New List(Of String)()
            Dim pairs = 0
            For i = 0 To shapes.Count - 1
                For j = i + 1 To shapes.Count - 1
                    pairs += 1
                    Dim left = shapes(i)
                    Dim right = shapes(j)
                    Dim expected = Elements(left.Value) = Elements(right.Value)
                    Dim forward = SymbolEqualityComparer.IncludeNullability.Equals(left.Value, right.Value)
                    Dim backward = SymbolEqualityComparer.IncludeNullability.Equals(right.Value, left.Value)
                    If forward <> expected OrElse backward <> expected Then
                        wrong.Add(left.Key & "/" & right.Key)
                    End If

                    Assert.True(SymbolEqualityComparer.Default.Equals(left.Value, right.Value))
                    Assert.Equal(SymbolEqualityComparer.Default.GetHashCode(left.Value), SymbolEqualityComparer.Default.GetHashCode(right.Value))
                    Assert.Equal(SymbolEqualityComparer.IncludeNullability.GetHashCode(left.Value), SymbolEqualityComparer.IncludeNullability.GetHashCode(right.Value))
                Next
            Next

            Assert.Equal(36, pairs)
            Assert.Empty(wrong)

            ' Transitivity over every triple.
            For Each a In shapes
                For Each b In shapes
                    For Each c In shapes
                        If SymbolEqualityComparer.IncludeNullability.Equals(a.Value, b.Value) AndAlso SymbolEqualityComparer.IncludeNullability.Equals(b.Value, c.Value) Then
                            Assert.True(SymbolEqualityComparer.IncludeNullability.Equals(a.Value, c.Value), a.Key & "/" & b.Key & "/" & c.Key)
                        End If
                    Next
                Next
            Next
        End Sub

        <Fact>
        Public Sub IncludeNullability_DistinguishesIdentityTuplesByTheirOwnAnnotations()
            Dim library = CreateCompilationWithMscorlib40(NullableTupleOwnershipTests.IdentityFixture, options:=Enabled, parseOptions:=VbNext)
            Dim definition = library.GetTypeByMetadataName("System.ValueTuple`2")
            Dim sigA = ReturnType(definition, "SigA")
            Dim sigN = ReturnType(definition, "SigN")
            AssertComparison(sigA, sigN, expectedDefault:=True, expectedInclude:=False)
            AssertComparison(sigA, ReturnType(definition, "SigA"), expectedDefault:=True, expectedInclude:=True)
            AssertComparison(ReturnType(definition, "Nested"), sigN, expectedDefault:=False, expectedInclude:=False)

            library.VerifyEmitDiagnostics()
            Dim importer = CreateCompilationWithMscorlib40("Public Class Importer : End Class", references:={MetadataReference.CreateFromImage(library.EmitToArray())}, options:=Enabled, parseOptions:=VbNext)
            Dim imported = importer.GetTypeByMetadataName("System.ValueTuple`2")
            AssertComparison(ReturnType(imported, "SigA"), ReturnType(imported, "SigN"), expectedDefault:=True, expectedInclude:=False)
            AssertComparison(ReturnType(imported, "SigA"), DirectCast(ReturnType(imported, "Nested"), INamedTypeSymbol).TupleElements(1).Type, expectedDefault:=True, expectedInclude:=True)

            Dim identity = ImmutableArray.Create(Of ITypeSymbol)(imported.TypeParameters(0), imported.TypeParameters(1))
            Dim made = importer.CreateTupleTypeSymbol(identity, elementNullableAnnotations:=ImmutableArray.Create(NullableAnnotation.Annotated, NullableAnnotation.NotAnnotated))
            Dim plain = importer.CreateTupleTypeSymbol(identity)
            Dim same = importer.CreateTupleTypeSymbol(identity, elementNullableAnnotations:=ImmutableArray.Create(NullableAnnotation.Annotated, NullableAnnotation.NotAnnotated))
            AssertComparison(made, plain, expectedDefault:=True, expectedInclude:=False)
            AssertComparison(made, same, expectedDefault:=True, expectedInclude:=True)
            Dim fromUnderlying = importer.CreateTupleTypeSymbol(imported, elementNullableAnnotations:=ImmutableArray.Create(NullableAnnotation.NotAnnotated, NullableAnnotation.Annotated))
            AssertComparison(made, fromUnderlying, expectedDefault:=True, expectedInclude:=False)
        End Sub

        <Fact>
        Public Sub IgnoringNullabilityComparisonsAreUnchanged()
            Dim visualBasic = CreateCompilation(VisualBasicDeclarations, options:=Enabled, parseOptions:=VbNext)
            Assert.Empty(Errors(visualBasic))
            Dim a1 = FieldType(visualBasic, "A1")
            Dim a2 = FieldType(visualBasic, "A2")
            Dim d1 = FieldType(visualBasic, "D1")
            Dim d2 = FieldType(visualBasic, "D2")
            Assert.True(SymbolEqualityComparer.Default.Equals(a1, a2))
            Assert.True(a1.Equals(a2, SymbolEqualityComparer.Default))
            Assert.True(SymbolEqualityComparer.Default.Equals(d1, d2))
            Assert.False(SymbolEqualityComparer.IncludeNullability.Equals(a1, a2))
            Assert.False(a1.Equals(a2, SymbolEqualityComparer.IncludeNullability))
            Assert.Equal(SymbolEqualityComparer.IncludeNullability.GetHashCode(a1), SymbolEqualityComparer.IncludeNullability.GetHashCode(a2))
        End Sub

        Private Shared Sub AssertComparison(left As ITypeSymbol, right As ITypeSymbol, expectedDefault As Boolean, expectedInclude As Boolean)
            Assert.Equal(expectedDefault, SymbolEqualityComparer.Default.Equals(left, right))
            Assert.Equal(expectedDefault, SymbolEqualityComparer.Default.Equals(right, left))
            Assert.Equal(expectedInclude, SymbolEqualityComparer.IncludeNullability.Equals(left, right))
            Assert.Equal(expectedInclude, SymbolEqualityComparer.IncludeNullability.Equals(right, left))
            If expectedInclude Then
                Assert.Equal(SymbolEqualityComparer.IncludeNullability.GetHashCode(left), SymbolEqualityComparer.IncludeNullability.GetHashCode(right))
            End If

            If expectedDefault Then
                Assert.Equal(SymbolEqualityComparer.Default.GetHashCode(left), SymbolEqualityComparer.Default.GetHashCode(right))
            End If
        End Sub

        Private Shared Function FieldType(compilation As Compilation, name As String) As ITypeSymbol
            Return DirectCast(compilation.GetTypeByMetadataName("Decls").GetMembers(name).Single(), IFieldSymbol).Type
        End Function

        Private Shared Function ReturnType(type As INamedTypeSymbol, name As String) As ITypeSymbol
            Return DirectCast(type.GetMembers(name).Single(), IMethodSymbol).ReturnType
        End Function

        Private Shared Function Elements(type As ITypeSymbol) As String
            Return String.Join(",", DirectCast(type, INamedTypeSymbol).TupleElements.Select(Function(e) e.NullableAnnotation.ToString()))
        End Function

        Private Shared Function Net100(ParamArray extra() As MetadataReference) As MetadataReference()
            Return TargetFrameworkUtil.GetReferences(TargetFramework.Net100).Concat(extra).ToArray()
        End Function

        Private Shared Function Errors(compilation As Compilation) As Diagnostic()
            Return compilation.GetDiagnostics().Where(Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error).ToArray()
        End Function
    End Class
End Namespace
