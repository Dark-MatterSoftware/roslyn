' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Concurrent
Imports System.Collections.Generic
Imports System.Collections.Immutable
Imports System.Linq
Imports System.Threading.Tasks
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-2L.1, VB-030: a declared tuple whose ValueTuple shape is the shared generic definition itself (an identity
    ''' tuple) keeps its own element annotations on the tuple wrapper. Neither source binding nor the public
    ''' CreateTupleTypeSymbol overloads write annotations onto a shared source or metadata definition.
    ''' </summary>
    Public Class NullableTupleOwnershipTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)

        Private Shared ReadOnly NullableOptions As VisualBasicCompilationOptions = TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable)

        ' A source-defined ValueTuple: every tuple written over T1 and T2 inside it binds the definition itself.
        Private Const IdentityFixture As String = "
Namespace System
    Public Structure ValueTuple(Of T1 As Class, T2)
        Public Item1 As T1
        Public Item2 As T2
        Public Sub New(item1 As T1, item2 As T2)
            Me.Item1 = item1
            Me.Item2 = item2
        End Sub
        Public Shared Function Declared(first As T1, second As T2) As Object
            Dim t As (T1?, T2) = New ValueTuple(Of T1, T2)(first, second)
            Return t
        End Function
        Public Shared Function Other(first As T1, second As T2) As Object
            Dim u As (T1, T2) = New ValueTuple(Of T1, T2)(first, second)
            Return u
        End Function
        Public Shared Function Inferred(first As T1?, second As T2) As Object
            Dim v = (first, second)
            Return v
        End Function
        Public Shared Function SigA() As (T1?, T2)
            Return Nothing
        End Function
        Public Shared Function SigN() As (T1, T2)
            Return Nothing
        End Function
        Public Shared Function Nested() As (T1, (T1?, T2))
            Return Nothing
        End Function
        Public Shared Function Long9() As (String?, String, String, String, String, String, String, T1?, T2)
            Return Nothing
        End Function
        Public Shared Function Named() As (A As T1?, B As T2)
            Return Nothing
        End Function
    End Structure
    Public Structure ValueTuple(Of T1, T2, T3, T4, T5, T6, T7, TRest As Structure)
        Public Item1 As T1
        Public Item2 As T2
        Public Item3 As T3
        Public Item4 As T4
        Public Item5 As T5
        Public Item6 As T6
        Public Item7 As T7
        Public Rest As TRest
        Public Sub New(item1 As T1, item2 As T2, item3 As T3, item4 As T4, item5 As T5, item6 As T6, item7 As T7, rest As TRest)
            Me.Item1 = item1 : Me.Item2 = item2 : Me.Item3 = item3 : Me.Item4 = item4
            Me.Item5 = item5 : Me.Item6 = item6 : Me.Item7 = item7 : Me.Rest = rest
        End Sub
    End Structure
End Namespace
Namespace System.Runtime.CompilerServices
    <AttributeUsage(AttributeTargets.All)>
    Public NotInheritable Class TupleElementNamesAttribute
        Inherits Attribute
        Public Sub New(transformNames As String())
        End Sub
    End Class
End Namespace
Public Class Consumer
    Public Shared Function Closed() As (String?, Integer)
        Return Nothing
    End Function
End Class
"

        <Theory>
        <InlineData(False)>
        <InlineData(True)>
        Public Sub SourceRoute_DeclaredIdentityTuples_KeepTheirOwnAnnotations_InEitherQueryOrder(reversed As Boolean)
            Dim compilation = CompileFixture()
            Dim definition = ValueTuple2(compilation)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim order = If(reversed, {"u", "t"}, {"t", "u"})
            Dim expected = New Dictionary(Of String, String) From {{"t", "Annotated,None"}, {"u", "NotAnnotated,None"}}
            For Each local In order
                Dim type = DeclaredLocal(model, tree, local).Type
                Assert.Equal(expected(local), Elements(type))
                Assert.Same(PublicTypeProjection.Unwrap(definition), InternalTuple(type).TupleUnderlyingType)
                AssertDefinitionUnannotated(definition)
            Next

            Dim signatures = If(reversed, {"SigN", "SigA"}, {"SigA", "SigN"})
            For Each name In signatures
                ReturnType(definition, name)
                AssertDefinitionUnannotated(definition)
            Next

            ' Results do not depend on what else was bound in between.
            For Each local In order
                Assert.Equal(expected(local), Elements(DeclaredLocal(model, tree, local).Type))
            Next

            Assert.Equal("Annotated,None", Elements(ReturnType(definition, "SigA")))
            Assert.Equal("NotAnnotated,None", Elements(ReturnType(definition, "SigN")))
            compilation.GetDiagnostics()
            Assert.Equal("Annotated,None", Elements(ReturnType(definition, "SigA")))
            Assert.Equal("NotAnnotated,None", Elements(ReturnType(definition, "SigN")))
            AssertDefinitionUnannotated(definition)
        End Sub

        <Fact>
        Public Sub SourceRoute_DefaultEqualityHashingAndClrIdentityAreUnchanged()
            Dim compilation = CompileFixture()
            Dim definition = ValueTuple2(compilation)
            Dim annotated = ReturnType(definition, "SigA")
            Dim plain = ReturnType(definition, "SigN")
            Assert.True(annotated.Equals(plain, SymbolEqualityComparer.Default))
            Assert.Equal(SymbolEqualityComparer.Default.GetHashCode(annotated), SymbolEqualityComparer.Default.GetHashCode(plain))
            Assert.True(compilation.ClassifyConversion(annotated, plain).IsIdentity)
            Assert.Same(PublicTypeProjection.Unwrap(definition), InternalTuple(annotated).TupleUnderlyingType)
            Assert.Same(PublicTypeProjection.Unwrap(definition), InternalTuple(plain).TupleUnderlyingType)
            Assert.True(InternalTuple(annotated).Equals(InternalTuple(plain)))

            ' The public underlying type reports the tuple's own annotations without changing identity.
            Dim publicUnderlying = annotated.TupleUnderlyingType
            Assert.True(publicUnderlying.Equals(definition, SymbolEqualityComparer.Default))
            Assert.Equal(SymbolEqualityComparer.Default.GetHashCode(definition), SymbolEqualityComparer.Default.GetHashCode(publicUnderlying))
            Assert.Equal({NullableAnnotation.Annotated, NullableAnnotation.None}, publicUnderlying.TypeArgumentNullableAnnotations.ToArray())
            Assert.Equal({NullableAnnotation.NotAnnotated, NullableAnnotation.None}, plain.TupleUnderlyingType.TypeArgumentNullableAnnotations.ToArray())
            Assert.Equal({NullableAnnotation.None, NullableAnnotation.None}, definition.TypeArgumentNullableAnnotations.ToArray())
            AssertDefinitionUnannotated(definition)
        End Sub

        <Fact>
        Public Sub SourceRoute_NestedLongAndNamedIdentityTuples()
            Dim compilation = CompileFixture()
            Dim definition = ValueTuple2(compilation)
            ' Bind a NotAnnotated identity tuple first, so a shared write would be visible.
            ReturnType(definition, "SigN")
            Assert.Equal("(T1/NotAnnotated, (T1?/Annotated, T2/None)/None)", Deep(ReturnType(definition, "Nested")))
            Assert.Equal("(String/Annotated, String/NotAnnotated, String/NotAnnotated, String/NotAnnotated, String/NotAnnotated, String/NotAnnotated, String/NotAnnotated, T1?/Annotated, T2/None)",
                         Deep(ReturnType(definition, "Long9")))
            Assert.Equal("(A:T1?/Annotated, B:T2/None)", Deep(ReturnType(definition, "Named")))
            Assert.Equal("(String/Annotated, Integer/None)", Deep(ReturnType(compilation.GetTypeByMetadataName("Consumer"), "Closed")))
            ReturnType(definition, "SigN")
            Assert.Equal("(T1/NotAnnotated, (T1?/Annotated, T2/None)/None)", Deep(ReturnType(definition, "Nested")))
            Assert.Equal("T1?/Annotated", Deep(ReturnType(definition, "Long9")).Split({", "}, StringSplitOptions.None)(7))
            AssertDefinitionUnannotated(definition)
        End Sub

        <Theory>
        <InlineData(False)>
        <InlineData(True)>
        Public Sub SourceRoute_InferredIdentityTupleStaysUnannotated(declaredFirst As Boolean)
            ' IDE-2I: an inferred literal whose chain reaches a shared definition is left unannotated. A declared identity
            ' tuple bound first must not leak its annotations into it.
            Dim compilation = CompileFixture()
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            If declaredFirst Then
                DeclaredLocal(model, tree, "u").Type.ToString()
            End If

            Assert.Equal("None,None", Elements(DeclaredLocal(model, tree, "v").Type))
            DeclaredLocal(model, tree, "t").Type.ToString()
            Assert.Equal("None,None", Elements(DeclaredLocal(model, tree, "v").Type))
            AssertDefinitionUnannotated(ValueTuple2(compilation))
        End Sub

        <Fact>
        Public Sub SourceRoute_ConcurrentAndRepeatedQueries()
            Dim compilation = CompileFixture()
            Dim definition = ValueTuple2(compilation)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim expected = New Dictionary(Of String, String) From {{"t", "Annotated,None"}, {"u", "NotAnnotated,None"}, {"SigA", "Annotated,None"}, {"SigN", "NotAnnotated,None"}}
            Dim keys = expected.Keys.ToArray()
            Dim failures = New ConcurrentBag(Of String)()
            Parallel.For(0, 64, Sub(i)
                                    Dim key = keys(i Mod keys.Length)
                                    Dim actual As String
                                    If key.StartsWith("Sig", StringComparison.Ordinal) Then
                                        actual = Elements(ReturnType(definition, key))
                                    Else
                                        actual = Elements(DeclaredLocal(compilation.GetSemanticModel(tree), tree, key).Type)
                                    End If

                                    If actual <> expected(key) Then
                                        failures.Add(key & "=" & actual)
                                    End If
                                End Sub)
            Assert.Empty(failures)
            For round = 1 To 4
                For Each key In keys
                    If key.StartsWith("Sig", StringComparison.Ordinal) Then
                        Assert.Equal(expected(key), Elements(ReturnType(definition, key)))
                    Else
                        Assert.Equal(expected(key), Elements(DeclaredLocal(compilation.GetSemanticModel(tree), tree, key).Type))
                    End If
                Next
            Next

            AssertDefinitionUnannotated(definition)
        End Sub

        <Fact>
        Public Sub SourceRoute_MetadataEmissionAndImportPreserveIdentityTupleAnnotations()
            Dim library = CompileFixture()
            ' Bind the NotAnnotated tuple last, so emission would show a shared write.
            ReturnType(ValueTuple2(library), "SigA")
            ReturnType(ValueTuple2(library), "SigN")
            library.VerifyEmitDiagnostics()
            Dim reference = MetadataReference.CreateFromImage(library.EmitToArray())
            Dim importer = CreateCompilationWithMscorlib40("Public Class Importer : End Class", references:={reference}, options:=NullableOptions, parseOptions:=VbNext)
            Dim imported = ValueTuple2(importer)
            Assert.Equal("(T1/Annotated, T2/None)", Deep(ReturnType(imported, "SigA")))
            Assert.Equal("(T1/NotAnnotated, T2/None)", Deep(ReturnType(imported, "SigN")))
            Assert.Equal("(T1/NotAnnotated, (T1/Annotated, T2/None)/None)", Deep(ReturnType(imported, "Nested")))
            Assert.Equal("T1/Annotated", Deep(ReturnType(imported, "Long9")).Split({", "}, StringSplitOptions.None)(7))
            Assert.Equal("(A:T1/Annotated, B:T2/None)", Deep(ReturnType(imported, "Named")))
            Assert.Equal("(String/Annotated, Integer/None)", Deep(ReturnType(importer.GetTypeByMetadataName("Consumer"), "Closed")))
            Assert.Equal("(T1/Annotated, T2/None)", Deep(ReturnType(imported, "SigA")))
            AssertDefinitionUnannotated(imported)
        End Sub

        <Fact>
        Public Sub PublicApiRoute_ElementTypesOverload_DoesNotMutateSharedMetadataDefinition()
            Dim reference = FixtureReference()
            Dim first = CompileWith(reference, "A")
            Dim definition = ValueTuple2(first)
            Dim identity = ImmutableArray.Create(Of ITypeSymbol)(definition.TypeParameters(0), definition.TypeParameters(1))

            Dim made = first.CreateTupleTypeSymbol(identity, elementNullableAnnotations:=ImmutableArray.Create(NullableAnnotation.Annotated, NullableAnnotation.NotAnnotated))
            Assert.Equal("Annotated,NotAnnotated", Elements(made))
            Assert.Same(PublicTypeProjection.Unwrap(definition), InternalTuple(made).TupleUnderlyingType)
            AssertDefinitionUnannotated(definition)

            Dim plain = first.CreateTupleTypeSymbol(identity)
            Assert.Equal("None,None", Elements(plain))
            Assert.Equal("Annotated,NotAnnotated", Elements(made))
            Assert.True(made.Equals(plain, SymbolEqualityComparer.Default))
            Assert.Equal(SymbolEqualityComparer.Default.GetHashCode(made), SymbolEqualityComparer.Default.GetHashCode(plain))

            ' A second compilation sharing the same reference object shares the definition symbol, not the annotations.
            Dim second = CompileWith(reference, "B")
            Dim secondDefinition = ValueTuple2(second)
            Assert.Same(definition, secondDefinition)
            Dim secondPlain = second.CreateTupleTypeSymbol(ImmutableArray.Create(Of ITypeSymbol)(secondDefinition.TypeParameters(0), secondDefinition.TypeParameters(1)))
            Assert.Equal("None,None", Elements(secondPlain))

            ' A separate reference object over the same image is a separate definition and stays isolated.
            Dim separate = CompileWith(FixtureReference(), "C")
            Assert.NotSame(definition, ValueTuple2(separate))
            AssertDefinitionUnannotated(ValueTuple2(separate))
            AssertDefinitionUnannotated(definition)
        End Sub

        <Fact>
        Public Sub PublicApiRoute_UnderlyingTypeOverload_DoesNotMutateSharedMetadataDefinition()
            Dim reference = FixtureReference()
            Dim first = CompileWith(reference, "A")
            Dim definition = ValueTuple2(first)

            Dim rebuilt = first.CreateTupleTypeSymbol(definition, elementNullableAnnotations:=ImmutableArray.Create(NullableAnnotation.NotAnnotated, NullableAnnotation.Annotated))
            Assert.Equal("NotAnnotated,Annotated", Elements(rebuilt))
            AssertDefinitionUnannotated(definition)
            Dim plain = first.CreateTupleTypeSymbol(definition)
            Assert.Equal("None,None", Elements(plain))
            Assert.Equal("NotAnnotated,Annotated", Elements(rebuilt))
            Dim named = first.CreateTupleTypeSymbol(definition, ImmutableArray.Create("A", "B"), elementNullableAnnotations:=ImmutableArray.Create(NullableAnnotation.Annotated, NullableAnnotation.None))
            Assert.Equal("Annotated,None", Elements(named))
            Assert.Equal("A,B", String.Join(",", named.TupleElements.Select(Function(e) e.Name)))

            Dim second = CompileWith(reference, "B")
            Assert.Equal("None,None", Elements(second.CreateTupleTypeSymbol(ValueTuple2(second))))
            AssertDefinitionUnannotated(definition)
        End Sub

        <Fact>
        Public Sub PublicApiRoute_ConcurrentCreationIsStable_AndNestedIdentityTuples()
            Dim compilation = CompileWith(FixtureReference(), "A")
            Dim definition = ValueTuple2(compilation)
            Dim identity = ImmutableArray.Create(Of ITypeSymbol)(definition.TypeParameters(0), definition.TypeParameters(1))
            Dim failures = New ConcurrentBag(Of String)()
            Parallel.For(0, 64, Sub(i)
                                    Dim annotations = If(i Mod 2 = 0,
                                        ImmutableArray.Create(NullableAnnotation.Annotated, NullableAnnotation.NotAnnotated),
                                        ImmutableArray.Create(NullableAnnotation.NotAnnotated, NullableAnnotation.Annotated))
                                    Dim made = If(i Mod 4 < 2,
                                        compilation.CreateTupleTypeSymbol(identity, elementNullableAnnotations:=annotations),
                                        compilation.CreateTupleTypeSymbol(definition, elementNullableAnnotations:=annotations))
                                    For k = 1 To 8
                                        Dim actual = Elements(made)
                                        If actual <> String.Join(",", annotations) Then
                                            failures.Add(String.Join(",", annotations) & "->" & actual)
                                        End If
                                    Next
                                End Sub)
            Assert.Empty(failures)

            Dim inner = compilation.CreateTupleTypeSymbol(identity, elementNullableAnnotations:=ImmutableArray.Create(NullableAnnotation.Annotated, NullableAnnotation.None))
            Dim outer = compilation.CreateTupleTypeSymbol(ImmutableArray.Create(Of ITypeSymbol)(definition.TypeParameters(0), inner), elementNullableAnnotations:=ImmutableArray.Create(NullableAnnotation.NotAnnotated, NullableAnnotation.None))
            Assert.Equal("(T1/NotAnnotated, (T1/Annotated, T2/None)/None)", Deep(outer))
            AssertDefinitionUnannotated(definition)
        End Sub

        <Fact>
        Public Sub OrdinaryClosedTuples_AreUnchanged()
            Dim compilation = CompileWith(FixtureReference(), "A")
            Dim stringType = compilation.GetSpecialType(SpecialType.System_String)
            Dim intType = compilation.GetSpecialType(SpecialType.System_Int32)
            Dim closed = compilation.CreateTupleTypeSymbol(ImmutableArray.Create(Of ITypeSymbol)(stringType, intType), elementNullableAnnotations:=ImmutableArray.Create(NullableAnnotation.Annotated, NullableAnnotation.None))
            Assert.Equal("Annotated,None", Elements(closed))
            Assert.False(InternalTuple(closed).TupleUnderlyingType.IsDefinition)
            Assert.Equal({NullableAnnotation.Annotated, NullableAnnotation.None}, closed.TupleUnderlyingType.TypeArgumentNullableAnnotations.ToArray())
            AssertDefinitionUnannotated(ValueTuple2(compilation))
        End Sub

        <Theory>
        <InlineData(LanguageVersion.VisualBasic17_13)>
        <InlineData(LanguageVersion.Default)>
        <InlineData(LanguageVersion.Latest)>
        Public Sub LegacyLanguageVersions_LeaveIdentityTuplesUnannotated(version As LanguageVersion)
            Dim source = IdentityFixture.Replace("T1?", "T1").Replace("String?", "String")
            Dim compilation = CreateCompilationWithMscorlib40(source, options:=TestOptions.ReleaseDll, parseOptions:=TestOptions.Regular.WithLanguageVersion(version))
            Dim definition = ValueTuple2(compilation)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Assert.Equal("None,None", Elements(DeclaredLocal(model, tree, "t").Type))
            Assert.Equal("None,None", Elements(ReturnType(definition, "SigA")))
            Assert.Empty(compilation.GetDiagnostics().Where(Function(d) d.Severity = DiagnosticSeverity.Error))
            AssertDefinitionUnannotated(definition)
        End Sub

        Private Shared Function CompileFixture() As VisualBasicCompilation
            Return CreateCompilationWithMscorlib40(IdentityFixture, options:=NullableOptions, parseOptions:=VbNext)
        End Function

        Private Shared Function FixtureReference() As MetadataReference
            Dim library = CompileFixture()
            library.VerifyEmitDiagnostics()
            Return MetadataReference.CreateFromImage(library.EmitToArray())
        End Function

        Private Shared Function CompileWith(reference As MetadataReference, name As String) As VisualBasicCompilation
            Return CreateCompilationWithMscorlib40("Public Class " & name & " : End Class", references:={reference}, options:=NullableOptions, parseOptions:=VbNext)
        End Function

        Private Shared Function ValueTuple2(compilation As Compilation) As INamedTypeSymbol
            Dim definition = compilation.GetTypeByMetadataName("System.ValueTuple`2")
            Assert.NotNull(definition)
            Return definition
        End Function

        Private Shared Function ReturnType(type As INamedTypeSymbol, name As String) As INamedTypeSymbol
            Return DirectCast(DirectCast(type.GetMembers(name).Single(), IMethodSymbol).ReturnType, INamedTypeSymbol)
        End Function

        Private Shared Function DeclaredLocal(model As SemanticModel, tree As SyntaxTree, local As String) As ILocalSymbol
            Dim identifier = tree.GetRoot().DescendantNodes().OfType(Of ModifiedIdentifierSyntax)().Single(Function(n) n.Identifier.ValueText = local)
            Return DirectCast(model.GetDeclaredSymbol(identifier), ILocalSymbol)
        End Function

        Private Shared Function Elements(type As ITypeSymbol) As String
            Return String.Join(",", DirectCast(type, INamedTypeSymbol).TupleElements.Select(Function(e) e.NullableAnnotation.ToString()))
        End Function

        Private Shared Function Deep(type As ITypeSymbol) As String
            Dim named = TryCast(type, INamedTypeSymbol)
            If named Is Nothing OrElse Not named.IsTupleType Then
                Return type.ToDisplayString()
            End If

            Return "(" & String.Join(", ", named.TupleElements.Select(Function(e) If(e.IsExplicitlyNamedTupleElement, e.Name & ":", "") & Deep(e.Type) & "/" & e.NullableAnnotation.ToString())) & ")"
        End Function

        Private Shared Function InternalTuple(type As ITypeSymbol) As TupleTypeSymbol
            Dim tuple = TryCast(PublicTypeProjection.Unwrap(type), TupleTypeSymbol)
            Assert.NotNull(tuple)
            Return tuple
        End Function

        Private Shared Sub AssertDefinitionUnannotated(definition As ITypeSymbol)
            Dim internalDefinition = DirectCast(PublicTypeProjection.Unwrap(definition), NamedTypeSymbol)
            Assert.True(internalDefinition.IsDefinition)
            Assert.Equal(String.Join(",", Enumerable.Repeat("None", internalDefinition.Arity)), String.Join(",", internalDefinition.GetTypeArgumentNullableAnnotations()))
        End Sub
    End Class
End Namespace
