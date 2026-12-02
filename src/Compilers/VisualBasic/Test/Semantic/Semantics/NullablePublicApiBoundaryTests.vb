' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports Microsoft.CodeAnalysis.CSharp
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-2F: public VB entry points must accept the public nullable type projections that the
    ''' compiler itself returns (for example <c>model.GetTypeInfo(expression).ConvertedType</c>) and
    ''' must classify or look up exactly as for the underlying compiler symbols.
    ''' </summary>
    Public Class NullablePublicApiBoundaryTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNextParse As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)
        Private Shared ReadOnly LegacyParse As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VisualBasic17_13)

        Private Const ArithmeticSource As String = "
Class C
    Sub M()
        Dim target As Integer = 1 + 2
    End Sub
End Class
"

        Private Const TupleSource As String = "
Class C
    Sub M()
        Dim name As String? = Nothing
        Dim target As (Name As String?, Id As Integer) = (Name:=name, Id:=1)
    End Sub
End Class
"

        <Fact>
        Public Sub ClassifyConversion_ArithmeticConvertedType_AllPublicOverloads()
            Dim compilation = Compile(ArithmeticSource, NullableContextOptions.Enable, VbNextParse)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim expression = TargetExpression(tree)
            Dim info = model.GetTypeInfo(expression)
            Dim destination = info.ConvertedType

            ' The valid public destination returned by the compiler is a public projection, not an internal type.
            Assert.Equal(NullableAnnotation.NotAnnotated, destination.NullableAnnotation)
            Assert.False(TypeOf destination Is TypeSymbol)

            Dim byExpression = VisualBasicExtensions.ClassifyConversion(model, expression, destination)
            Dim byPosition = VisualBasicExtensions.ClassifyConversion(model, expression.SpanStart, expression, destination)
            Dim byType = VisualBasicExtensions.ClassifyConversion(DirectCast(compilation, Compilation), info.Type, destination)

            Assert.True(byExpression.IsIdentity)
            Assert.True(byPosition.IsIdentity)
            Assert.True(byType.IsIdentity)

            Dim canonical = compilation.GetSpecialType(SpecialType.System_Int32)
            Assert.Equal(VisualBasicExtensions.ClassifyConversion(model, expression, canonical), byExpression)
            Assert.Equal(VisualBasicExtensions.ClassifyConversion(model, expression.SpanStart, expression, canonical), byPosition)
            Assert.Equal(VisualBasicExtensions.ClassifyConversion(DirectCast(compilation, Compilation), canonical, canonical), byType)
            Assert.Equal(NullableAnnotation.NotAnnotated, destination.NullableAnnotation)
        End Sub

        <Fact>
        Public Sub ClassifyConversion_NullableTupleConvertedType_AllPublicOverloads()
            Dim compilation = Compile(TupleSource, NullableContextOptions.Enable, VbNextParse)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim expression = TargetExpression(tree)
            Assert.IsType(Of TupleExpressionSyntax)(expression)
            Dim info = model.GetTypeInfo(expression)
            Dim destination = info.ConvertedType
            Assert.False(TypeOf destination Is TypeSymbol)

            Dim byExpression = VisualBasicExtensions.ClassifyConversion(model, expression, destination)
            Dim byPosition = VisualBasicExtensions.ClassifyConversion(model, expression.SpanStart, expression, destination)
            Dim byType = VisualBasicExtensions.ClassifyConversion(DirectCast(compilation, Compilation), info.Type, destination)

            ' Same classification as the instance APIs, which already normalize projections.
            Dim vbModel = DirectCast(model, VBSemanticModel)
            Assert.Equal(vbModel.ClassifyConversion(expression, destination), byExpression)
            Assert.Equal(vbModel.ClassifyConversion(expression.SpanStart, expression, destination), byPosition)
            Assert.Equal(compilation.ClassifyConversion(info.Type, destination), byType)
            Assert.True(byExpression.Exists)
            Assert.True(byExpression.IsWidening OrElse byExpression.IsIdentity)

            ' Same classification as the annotation-free (nullable-disabled) compilation of the same code.
            Dim expected = ClassifyAll(Compile(Unannotated(TupleSource), NullableContextOptions.Disable, VbNextParse))
            Assert.Equal(expected.ByExpression, byExpression.ToString())
            Assert.Equal(expected.ByPosition, byPosition.ToString())
            Assert.Equal(expected.ByType, byType.ToString())
        End Sub

        Public Shared ReadOnly Iterator Property ConversionCases As IEnumerable(Of Object())
            Get
                Yield New Object() {"Identity", "Integer", "i + 1"}
                Yield New Object() {"WideningNumeric", "Long", "i"}
                Yield New Object() {"NarrowingNumeric", "Integer", "l"}
                Yield New Object() {"WideningReference", "Object", "s"}
                Yield New Object() {"NarrowingReference", "String?", "o"}
                Yield New Object() {"AnnotationOnly", "String", "s"}
                Yield New Object() {"WideningNullableValue", "Integer?", "i"}
                Yield New Object() {"NarrowingNullableValue", "Integer", "n"}
                Yield New Object() {"Tuple", "(Object, Long)", "(s, i)"}
                Yield New Object() {"NamedTuple", "(Name As String?, Id As Integer)", "(Name:=s, Id:=1)"}
                Yield New Object() {"NestedTuple", "(Outer As (Name As String?, Id As Integer), Flag As Boolean)", "(Outer:=(Name:=s, Id:=1), Flag:=True)"}
                Yield New Object() {"ConstructedGeneric", "IEnumerable(Of String?)", "list"}
                Yield New Object() {"ConstructedGenericIdentity", "List(Of String?)", "list"}
                Yield New Object() {"Array", "Object()", "arr"}
                Yield New Object() {"ArrayIdentity", "String?()", "arr"}
                Yield New Object() {"TypeParameter", "Object", "x"}
                Yield New Object() {"TypeParameterIdentity", "T", "x"}
                Yield New Object() {"UserDefined", "Wrapper", "s"}
                Yield New Object() {"NothingLiteral", "String?", "Nothing"}
                Yield New Object() {"NothingToValue", "Integer?", "Nothing"}
                Yield New Object() {"ErrorRecovery", "Missing", "s"}
            End Get
        End Property

        <Theory>
        <MemberData(NameOf(ConversionCases))>
        Public Sub ClassifyConversion_ProjectedDestinations_MatchUnderlyingClassification(name As String, targetType As String, expressionText As String)
            Dim source = CaseSource(targetType, expressionText)
            Dim compilation = Compile(source, NullableContextOptions.Enable, VbNextParse)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim expression = TargetExpression(tree)
            Dim info = model.GetTypeInfo(expression)
            Dim destination = info.ConvertedType
            Assert.NotNull(destination)
            Dim annotationBefore = destination.NullableAnnotation
            Dim displayBefore = destination.ToTestDisplayString()

            Dim actual = ClassifyAll(compilation)

            ' Public extension results agree with the normalizing instance APIs for the same projected destination.
            Dim vbModel = DirectCast(model, VBSemanticModel)
            Assert.Equal(vbModel.ClassifyConversion(expression, destination).ToString(), actual.ByExpression)
            Assert.Equal(vbModel.ClassifyConversion(expression.SpanStart, expression, destination).ToString(), actual.ByPosition)
            If info.Type IsNot Nothing Then
                Assert.Equal(compilation.ClassifyConversion(info.Type, destination).ToString(), actual.ByType)
            End If

            ' And with the annotation-free compilations (nullable disabled, and VB 17.13) of the same code.
            Dim plainSource = Unannotated(source)
            Dim disabled = ClassifyAll(Compile(plainSource, NullableContextOptions.Disable, VbNextParse))
            Dim legacy = ClassifyAll(Compile(plainSource, NullableContextOptions.Disable, LegacyParse))
            Assert.Equal(disabled, actual)
            Assert.Equal(legacy, actual)

            Dim conversion = VisualBasicExtensions.ClassifyConversion(model, expression, destination)
            Select Case name
                Case "Identity", "AnnotationOnly", "ConstructedGenericIdentity", "ArrayIdentity", "TypeParameterIdentity"
                    Assert.True(conversion.IsIdentity, name)
                Case "WideningNumeric"
                    Assert.True(conversion.IsWidening AndAlso conversion.IsNumeric, name)
                Case "NarrowingNumeric"
                    Assert.True(conversion.IsNarrowing AndAlso conversion.IsNumeric, name)
                Case "WideningReference", "ConstructedGeneric"
                    Assert.True(conversion.IsWidening AndAlso conversion.IsReference, name)
                Case "NarrowingReference"
                    Assert.True(conversion.IsNarrowing AndAlso conversion.IsReference, name)
                Case "WideningNullableValue"
                    Assert.True(conversion.IsWidening AndAlso conversion.IsNullableValueType, name)
                Case "NarrowingNullableValue"
                    Assert.True(conversion.IsNarrowing AndAlso conversion.IsNullableValueType, name)
                Case "Tuple", "NamedTuple", "NestedTuple", "Array", "TypeParameter", "NothingLiteral", "NothingToValue"
                    Assert.True(conversion.IsWidening, name)
                Case "UserDefined"
                    Assert.True(conversion.IsUserDefined AndAlso conversion.IsWidening, name)
                    Assert.Equal("op_Implicit", conversion.Method.Name)
                Case "ErrorRecovery"
                    ' VB reports the expression's own type as the converted type when the target type is unresolved.
                    Assert.Equal(SpecialType.System_String, destination.SpecialType)
                    AssertErrorTypeDestination(compilation, model, expression)
                Case Else
                    Throw New InvalidOperationException(name)
            End Select

            ' Classification neither strips nor mutates the projected destination.
            Assert.Equal(annotationBefore, destination.NullableAnnotation)
            Assert.Equal(displayBefore, destination.ToTestDisplayString())
            Assert.Equal(annotationBefore, model.GetTypeInfo(expression).ConvertedType.NullableAnnotation)
        End Sub

        <Fact>
        Public Sub ClassifyConversion_ExplicitProjections_NoneAnnotatedNotAnnotated()
            Dim compilation = Compile("Class C : End Class", NullableContextOptions.Enable, VbNextParse)
            Dim publicCompilation = DirectCast(compilation, Compilation)
            Dim text = DirectCast(compilation.GetSpecialType(SpecialType.System_String), ITypeSymbol)
            Dim obj = DirectCast(compilation.GetSpecialType(SpecialType.System_Object), ITypeSymbol)
            Dim int32 = DirectCast(compilation.GetSpecialType(SpecialType.System_Int32), ITypeSymbol)
            Dim expectedWidening = VisualBasicExtensions.ClassifyConversion(publicCompilation, text, obj)
            Dim expectedIdentity = VisualBasicExtensions.ClassifyConversion(publicCompilation, text, text)
            Dim expectedNarrowing = VisualBasicExtensions.ClassifyConversion(publicCompilation, obj, text)
            Assert.True(expectedWidening.IsWidening AndAlso expectedWidening.IsReference)
            Assert.True(expectedIdentity.IsIdentity)
            Assert.True(expectedNarrowing.IsNarrowing)

            For Each sourceAnnotation In {NullableAnnotation.None, NullableAnnotation.NotAnnotated, NullableAnnotation.Annotated}
                For Each destinationAnnotation In {NullableAnnotation.None, NullableAnnotation.NotAnnotated, NullableAnnotation.Annotated}
                    Dim source = text.WithNullableAnnotation(sourceAnnotation)
                    Dim widenTo = obj.WithNullableAnnotation(destinationAnnotation)
                    Dim sameTo = text.WithNullableAnnotation(destinationAnnotation)
                    Assert.Equal(expectedWidening, VisualBasicExtensions.ClassifyConversion(publicCompilation, source, widenTo))
                    Assert.Equal(expectedIdentity, VisualBasicExtensions.ClassifyConversion(publicCompilation, source, sameTo))
                    Assert.Equal(expectedNarrowing, VisualBasicExtensions.ClassifyConversion(publicCompilation, obj.WithNullableAnnotation(sourceAnnotation), sameTo))
                    Assert.Equal(sourceAnnotation, source.NullableAnnotation)
                    Assert.Equal(destinationAnnotation, widenTo.NullableAnnotation)
                Next
            Next

            Dim valueIdentity = VisualBasicExtensions.ClassifyConversion(publicCompilation, int32.WithNullableAnnotation(NullableAnnotation.NotAnnotated), int32)
            Assert.True(valueIdentity.IsIdentity)
        End Sub

        <Fact>
        Public Sub ClassifyConversion_NestedAnnotationsSurviveClassification()
            Dim compilation = Compile("Class C : End Class", NullableContextOptions.Enable, VbNextParse)
            Dim publicCompilation = DirectCast(compilation, Compilation)
            Dim text = DirectCast(compilation.GetSpecialType(SpecialType.System_String), ITypeSymbol)
            Dim int32 = DirectCast(compilation.GetSpecialType(SpecialType.System_Int32), ITypeSymbol)
            Dim annotatedTuple = publicCompilation.CreateTupleTypeSymbol(ImmutableArray.Create(text, int32), elementNullableAnnotations:=ImmutableArray.Create(NullableAnnotation.Annotated, NullableAnnotation.NotAnnotated))
            Dim plainTuple = publicCompilation.CreateTupleTypeSymbol(ImmutableArray.Create(text, int32))
            Dim displayBefore = annotatedTuple.ToTestDisplayString()

            Dim conversion = VisualBasicExtensions.ClassifyConversion(publicCompilation, annotatedTuple, plainTuple)
            Assert.True(conversion.IsIdentity)
            Assert.Equal(conversion, VisualBasicExtensions.ClassifyConversion(publicCompilation, plainTuple, annotatedTuple))
            Assert.Equal(NullableAnnotation.Annotated, annotatedTuple.TupleElements(0).Type.NullableAnnotation)
            Assert.Equal(NullableAnnotation.NotAnnotated, annotatedTuple.TupleElements(1).Type.NullableAnnotation)
            Assert.Equal(displayBefore, annotatedTuple.ToTestDisplayString())
            Assert.True(SymbolEqualityComparer.Default.Equals(annotatedTuple, plainTuple))
        End Sub

        <Fact>
        Public Sub ClassifyConversion_InvalidArgumentsKeepExistingBehavior()
            Dim compilation = Compile(ArithmeticSource, NullableContextOptions.Enable, VbNextParse)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim expression = TargetExpression(tree)
            Dim publicCompilation = DirectCast(compilation, Compilation)
            Dim int32 = DirectCast(compilation.GetSpecialType(SpecialType.System_Int32), ITypeSymbol)

            ' Nothing is rejected by the underlying APIs exactly as before.
            Assert.Throws(Of ArgumentNullException)(Function() VisualBasicExtensions.ClassifyConversion(publicCompilation, int32, Nothing))
            Assert.Throws(Of ArgumentNullException)(Function() VisualBasicExtensions.ClassifyConversion(publicCompilation, Nothing, int32))
            Assert.Throws(Of ArgumentNullException)(Function() VisualBasicExtensions.ClassifyConversion(model, expression.SpanStart, expression, Nothing))
            Assert.Equal(
                ExceptionTypeOf(Function() DirectCast(model, VBSemanticModel).ClassifyConversion(expression, Nothing)),
                ExceptionTypeOf(Function() VisualBasicExtensions.ClassifyConversion(model, expression, Nothing)))

            ' Symbols from another language are still rejected by these extension overloads as before.
            Dim csharp = CSharpCompilation.Create("c", references:={MetadataReference.CreateFromFile(GetType(Integer).Assembly.Location)})
            Dim foreign = csharp.GetSpecialType(SpecialType.System_Int32)
            Assert.Throws(Of InvalidCastException)(Function() VisualBasicExtensions.ClassifyConversion(publicCompilation, foreign, int32))
            Assert.Throws(Of InvalidCastException)(Function() VisualBasicExtensions.ClassifyConversion(publicCompilation, int32, foreign))
            Assert.Throws(Of InvalidCastException)(Function() VisualBasicExtensions.ClassifyConversion(model, expression, foreign))
            Assert.Throws(Of InvalidCastException)(Function() VisualBasicExtensions.ClassifyConversion(model, expression.SpanStart, expression, foreign))
            Dim annotatedForeign = foreign.WithNullableAnnotation(CodeAnalysis.NullableAnnotation.Annotated)
            Assert.Throws(Of InvalidCastException)(Function() VisualBasicExtensions.ClassifyConversion(model, expression, annotatedForeign))

            ' A non-VB compilation or semantic model still yields the default conversion.
            Assert.False(VisualBasicExtensions.ClassifyConversion(DirectCast(csharp, Compilation), int32, int32).Exists)
            Dim csTree = CSharpSyntaxTree.ParseText("class C { int F = 1 + 2; }")
            Dim csModel = CSharpCompilation.Create("c2", {csTree}).GetSemanticModel(csTree)
            Assert.False(VisualBasicExtensions.ClassifyConversion(csModel, expression, int32).Exists)
            Assert.False(VisualBasicExtensions.ClassifyConversion(csModel, 0, expression, int32).Exists)
        End Sub

        <Fact>
        Public Sub ClassifyConversion_NullableDisabledAndLegacyUnchanged()
            For Each parseOptions In {VbNextParse, LegacyParse}
                Dim compilation = Compile(ArithmeticSource, NullableContextOptions.Disable, parseOptions)
                Dim tree = compilation.SyntaxTrees.Single()
                Dim model = compilation.GetSemanticModel(tree)
                Dim expression = TargetExpression(tree)
                Dim destination = model.GetTypeInfo(expression).ConvertedType
                Assert.Equal(NullableAnnotation.None, destination.NullableAnnotation)
                Assert.True(TypeOf destination Is TypeSymbol)
                Assert.True(VisualBasicExtensions.ClassifyConversion(model, expression, destination).IsIdentity)
                Assert.True(VisualBasicExtensions.ClassifyConversion(model, expression.SpanStart, expression, destination).IsIdentity)
                Assert.True(VisualBasicExtensions.ClassifyConversion(DirectCast(compilation, Compilation), destination, destination).IsIdentity)
            Next
        End Sub

        Public Shared ReadOnly Iterator Property LookupCases As IEnumerable(Of Object())
            Get
                Yield New Object() {"s", "Length"}
                Yield New Object() {"i + 1", "CompareTo"}
                Yield New Object() {"list", "Add"}
                Yield New Object() {"arr", "Length"}
                Yield New Object() {"(Name:=s, Id:=1)", "Name"}
                Yield New Object() {"x", "ToString"}
            End Get
        End Property

        <Theory>
        <MemberData(NameOf(LookupCases))>
        Public Sub Lookup_ContainerFromTypeInfo_MatchesUnderlyingContainer(expressionText As String, memberName As String)
            Dim source = CaseSource("Object", expressionText)
            Dim compilation = Compile(source, NullableContextOptions.Enable, VbNextParse)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim expression = TargetExpression(tree)
            Dim container = model.GetTypeInfo(expression).Type
            Dim annotationBefore = container.NullableAnnotation
            Dim underlying = DirectCast(PublicTypeProjection.Unwrap(container), NamespaceOrTypeSymbol)
            Dim position = expression.SpanStart

            AssertSameSymbols(model.LookupSymbols(position, underlying, memberName), model.LookupSymbols(position, container, memberName))
            AssertSameSymbols(model.LookupSymbols(position, underlying), model.LookupSymbols(position, container))
            AssertSameSymbols(model.LookupSymbols(position, underlying, includeReducedExtensionMethods:=True), model.LookupSymbols(position, container, includeReducedExtensionMethods:=True))
            AssertSameSymbols(model.LookupStaticMembers(position, underlying), model.LookupStaticMembers(position, container))
            AssertSameSymbols(model.LookupNamespacesAndTypes(position, underlying), model.LookupNamespacesAndTypes(position, container))
            Assert.NotEmpty(model.LookupSymbols(position, container, memberName))
            Assert.Equal(annotationBefore, container.NullableAnnotation)

            ' The annotation-free compilation finds the same members.
            Dim plain = Compile(Unannotated(source), NullableContextOptions.Disable, VbNextParse)
            Dim plainTree = plain.SyntaxTrees.Single()
            Dim plainModel = plain.GetSemanticModel(plainTree)
            Dim plainExpression = TargetExpression(plainTree)
            Dim plainContainer = plainModel.GetTypeInfo(plainExpression).Type
            Assert.Equal(
                plainModel.LookupSymbols(plainExpression.SpanStart, plainContainer, memberName).Length,
                model.LookupSymbols(position, container, memberName).Length)
            Assert.Equal(
                plainModel.LookupStaticMembers(plainExpression.SpanStart, plainContainer).Length,
                model.LookupStaticMembers(position, container).Length)
        End Sub

        <Fact>
        Public Sub Lookup_InvalidContainersKeepExistingBehavior()
            Dim compilation = Compile(CaseSource("Object", "s"), NullableContextOptions.Enable, VbNextParse)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim position = TargetExpression(tree).SpanStart
            Dim csharp = CSharpCompilation.Create("c", references:={MetadataReference.CreateFromFile(GetType(Integer).Assembly.Location)})
            Dim foreign = csharp.GetSpecialType(SpecialType.System_String)

            Assert.Throws(Of ArgumentException)(Function() model.LookupSymbols(position, foreign))
            Assert.Throws(Of ArgumentException)(Function() model.LookupStaticMembers(position, foreign))
            Assert.Throws(Of ArgumentException)(Function() model.LookupNamespacesAndTypes(position, foreign))
            Assert.Throws(Of ArgumentException)(Function() model.LookupSymbols(position, DirectCast(foreign.WithNullableAnnotation(CodeAnalysis.NullableAnnotation.Annotated), INamespaceOrTypeSymbol)))
            Assert.Contains(model.LookupSymbols(position, container:=Nothing, name:="s"), Function(symbol) symbol.Kind = SymbolKind.Parameter)
        End Sub

        <Fact>
        Public Sub Lookup_NullableDisabledAndLegacyUnchanged()
            For Each parseOptions In {VbNextParse, LegacyParse}
                Dim compilation = Compile(Unannotated(CaseSource("Object", "s")), NullableContextOptions.Disable, parseOptions)
                Dim tree = compilation.SyntaxTrees.Single()
                Dim model = compilation.GetSemanticModel(tree)
                Dim expression = TargetExpression(tree)
                Dim container = model.GetTypeInfo(expression).Type
                Assert.True(TypeOf container Is TypeSymbol)
                Assert.Single(model.LookupSymbols(expression.SpanStart, container, "Length"))
            Next
        End Sub

        Private Structure Classification
            Public ByExpression As String
            Public ByPosition As String
            Public ByType As String
        End Structure

        Private Shared Function ClassifyAll(compilation As VisualBasicCompilation) As Classification
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim expression = TargetExpression(tree)
            Dim info = model.GetTypeInfo(expression)
            Dim destination = info.ConvertedType
            Return New Classification With {
                .ByExpression = VisualBasicExtensions.ClassifyConversion(model, expression, destination).ToString(),
                .ByPosition = VisualBasicExtensions.ClassifyConversion(model, expression.SpanStart, expression, destination).ToString(),
                .ByType = If(info.Type Is Nothing, "(no type)", VisualBasicExtensions.ClassifyConversion(DirectCast(compilation, Compilation), info.Type, destination).ToString())
            }
        End Function

        ''' <summary>Classifies to the unresolved declared type, raw and as an annotated error-type projection.</summary>
        Private Shared Sub AssertErrorTypeDestination(compilation As VisualBasicCompilation, model As SemanticModel, expression As ExpressionSyntax)
            Dim declarator = DirectCast(expression.Parent.Parent, VariableDeclaratorSyntax)
            Dim errorType = model.GetTypeInfo(DirectCast(declarator.AsClause, SimpleAsClauseSyntax).Type).Type
            Assert.Equal(TypeKind.Error, errorType.TypeKind)
            Dim projected = errorType.WithNullableAnnotation(NullableAnnotation.Annotated)
            Assert.IsAssignableFrom(Of IErrorTypeSymbol)(projected)
            Assert.False(TypeOf projected Is TypeSymbol)
            Dim publicCompilation = DirectCast(compilation, Compilation)
            Dim source = model.GetTypeInfo(expression).Type
            Assert.Equal(VisualBasicExtensions.ClassifyConversion(model, expression, errorType), VisualBasicExtensions.ClassifyConversion(model, expression, projected))
            Assert.Equal(VisualBasicExtensions.ClassifyConversion(model, expression.SpanStart, expression, errorType), VisualBasicExtensions.ClassifyConversion(model, expression.SpanStart, expression, projected))
            Assert.Equal(VisualBasicExtensions.ClassifyConversion(publicCompilation, source, errorType), VisualBasicExtensions.ClassifyConversion(publicCompilation, source, projected))
            Assert.False(VisualBasicExtensions.ClassifyConversion(publicCompilation, source, projected).Exists)
            Assert.Equal(NullableAnnotation.Annotated, projected.NullableAnnotation)
        End Sub

        Private Shared Function CaseSource(targetType As String, expressionText As String) As String
            Return "
Imports System
Imports System.Collections.Generic
Class Wrapper
    Public Shared Widening Operator CType(value As String) As Wrapper
        Return New Wrapper()
    End Operator
End Class
Class C
    Sub M(Of T)(i As Integer, l As Long, s As String?, o As Object, n As Integer?, list As List(Of String?), arr As String?(), x As T)
        Dim target As " & targetType & " = " & expressionText & "
    End Sub
End Class
"
        End Function

        ''' <summary>Removes nullable reference annotations; nullable value types (Integer?) are kept.</summary>
        Private Shared Function Unannotated(source As String) As String
            Return source.Replace("String?", "String")
        End Function

        Private Shared Function Compile(source As String, nullable As NullableContextOptions, languageOptions As VisualBasicParseOptions) As VisualBasicCompilation
            Return CreateCompilation(source, options:=TestOptions.ReleaseDll.WithNullableContext(nullable), parseOptions:=languageOptions)
        End Function

        Private Shared Function TargetExpression(tree As SyntaxTree) As ExpressionSyntax
            Return tree.GetRoot().DescendantNodes().OfType(Of VariableDeclaratorSyntax)().
                First(Function(d) d.Names(0).Identifier.ValueText = "target").Initializer.Value
        End Function

        Private Shared Function ExceptionTypeOf(action As Func(Of Object)) As Type
            Try
                action()
                Return Nothing
            Catch ex As Exception
                Return ex.GetType()
            End Try
        End Function

        Private Shared Sub AssertSameSymbols(expected As ImmutableArray(Of ISymbol), actual As ImmutableArray(Of ISymbol))
            Assert.Equal(expected.Length, actual.Length)
            Assert.Equal(
                expected.Select(Function(s) s.ToTestDisplayString()).OrderBy(Function(s) s),
                actual.Select(Function(s) s.ToTestDisplayString()).OrderBy(Function(s) s))
            For Each symbol In actual
                Assert.Contains(expected, Function(e) SymbolEqualityComparer.Default.Equals(e, symbol))
            Next
        End Sub
    End Class
End Namespace
