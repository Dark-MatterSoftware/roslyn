' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Generic
Imports System.Collections.Immutable
Imports System.Linq
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-2O.3, VB-030: with annotations on, array-creation element types (tuple elements included), generic type
    ''' arguments in object-creation types, and CType, DirectCast and TryCast targets are annotation contexts. A ?
    ''' directly on the instantiated type, GetType and TypeOf keep BC33101.
    ''' </summary>
    Public Class NullableExpressionTypeContextTests
        Inherits BasicTestBase

        ' Line numbers are part of the expectations below. Lines 32 to 40 are excluded contexts, and line 41 is an
        ' existing method-call type argument.
        Private Const Contexts As String = "Imports System.Collections.Generic
Public Class Customer
End Class
Public Class C(Of T As Class, U, V As Structure)
    Public Sub M(value As Object, n As Integer)
        Dim a1 = New String?() {}
        Dim a2 = New String?(n) {}
        Dim a3 = New String() {}
        Dim a4 = New String?()() {}
        Dim a5 = New (String?, Integer)() {}
        Dim a6 = New (T?, String)() {}
        Dim a7 = New U?() {}
        Dim a8 = New V?() {}
        Dim a9 = New Integer?() {}
        Dim a10 = New List(Of String?)() {}
        Dim o1 = New List(Of String?)()
        Dim o2 = New Dictionary(Of String, List(Of String?))()
        Dim o3 = New List(Of T?)()
        Dim o4 = New List(Of U?)()
        Dim o5 = New List(Of V?)()
        Dim o6 = New List(Of (String?, Integer))()
        Dim o7 = New List(Of String?())()
        Dim c1 = CType(value, String?)
        Dim c2 = DirectCast(value, List(Of String?))
        Dim c3 = TryCast(value, Customer?)
        Dim c4 = DirectCast(value, T?)
        Dim c5 = DirectCast(value, U?)
        Dim c6 = CType(value, V?)
        Dim c7 = CType(value, String?())
        Dim c8 = DirectCast(value, (String?, Integer))
        Dim c9 = TryCast(value, List(Of String?))
        Dim r1 = New Customer?()
        Dim r2 = New Integer?()
        Dim r3 = New Integer?(5)
        Dim g1 = GetType(String?)
        Dim g2 = GetType(List(Of String?))
        Dim g3 = GetType(String?())
        Dim t1 = TypeOf value Is String?
        Dim t2 = TypeOf value Is List(Of String?)
        Dim t3 = TypeOf value IsNot Customer?
        Dim k1 = Make(Of String?)()
    End Sub
    Public Shared Function Make(Of W)() As W
        Return Nothing
    End Function
End Class
"

        ' The approved contexts of Contexts without the excluded lines.
        Private Const Approved As String = "Imports System.Collections.Generic
Public Class Customer
End Class
Public Class C(Of T As Class, U, V As Structure)
    Public Sub M(value As Object, n As Integer)
        Dim a1 = New String?() {}
        Dim a2 = New String?(n) {}
        Dim a3 = New String() {}
        Dim a4 = New String?()() {}
        Dim a5 = New (String?, Integer)() {}
        Dim a6 = New (T?, String)() {}
        Dim a7 = New U?() {}
        Dim a8 = New V?() {}
        Dim a9 = New Integer?() {}
        Dim a10 = New List(Of String?)() {}
        Dim o1 = New List(Of String?)()
        Dim o2 = New Dictionary(Of String, List(Of String?))()
        Dim o3 = New List(Of T?)()
        Dim o4 = New List(Of U?)()
        Dim o5 = New List(Of V?)()
        Dim o6 = New List(Of (String?, Integer))()
        Dim o7 = New List(Of String?())()
        Dim c1 = CType(value, String?)
        Dim c2 = DirectCast(value, List(Of String?))
        Dim c3 = TryCast(value, Customer?)
        Dim c4 = DirectCast(value, T?)
        Dim c5 = DirectCast(value, U?)
        Dim c6 = CType(value, V?)
        Dim c7 = CType(value, String?())
        Dim c8 = DirectCast(value, (String?, Integer))
        Dim c9 = TryCast(value, List(Of String?))
        Dim d1 As New List(Of String?)()
        Dim d2 As New List(Of String)()
        Dim d3 As String?() = {}
        Dim d4 As String() = {}
    End Sub
End Class
"

        ' Recorded from the IDE-2O HEAD compiler (raw\O3-probe-head.txt) for every setting that leaves annotations off.
        Private Const LegacyDiagnostics As String = "6:BC33101 7:BC33101 9:BC33101 10:BC33101 11:BC33101 12:BC33101 15:BC33101 16:BC33101 17:BC33101 18:BC33101 19:BC33101 21:BC33101 22:BC33101 23:BC33101 24:BC33101 25:BC30792 25:BC33101 26:BC33101 27:BC33101 29:BC33101 30:BC33101 31:BC33101 32:BC33101 35:BC33101 36:BC33101 37:BC33101 38:BC33101 39:BC33101 40:BC33101 41:BC33101"

        ' Only the excluded contexts keep BC33101 when annotations are on.
        Private Const AnnotatedDiagnostics As String = "32:BC33101 35:BC33101 36:BC33101 37:BC33101 38:BC33101 39:BC33101 40:BC33101"

        Private Shared Function Compile(source As String,
                                        Optional nullable As NullableContextOptions = NullableContextOptions.Enable,
                                        Optional languageVersion As LanguageVersion = LanguageVersion.VbNext,
                                        Optional options As VisualBasicCompilationOptions = Nothing) As VisualBasicCompilation
            Return CreateCompilation(source,
                                     options:=If(options, TestOptions.ReleaseDll).WithNullableContext(nullable).WithDeterministic(True),
                                     parseOptions:=TestOptions.Regular.WithLanguageVersion(languageVersion),
                                     assemblyName:="ExpressionTypeContexts")
        End Function

        Private Shared Function Describe(diagnostics As ImmutableArray(Of Diagnostic)) As String
            Return String.Join(" ", diagnostics.Where(Function(d) d.Severity <> DiagnosticSeverity.Hidden).
                Select(Function(d) (d.Location.GetLineSpan().StartLinePosition.Line + 1).ToString() & ":" & d.Id).
                OrderBy(Function(s) Integer.Parse(s.Substring(0, s.IndexOf(":"c)))).ThenBy(Function(s) s, StringComparer.Ordinal))
        End Function

        Private Shared Function Initializer(tree As SyntaxTree, local As String) As ExpressionSyntax
            Return tree.GetRoot().DescendantNodes().OfType(Of VariableDeclaratorSyntax)().
                Single(Function(d) d.Names(0).Identifier.ValueText = local).Initializer.Value
        End Function

        Private Shared Function DeclaredLocal(model As SemanticModel, tree As SyntaxTree, local As String) As ILocalSymbol
            Dim identifier = tree.GetRoot().DescendantNodes().OfType(Of ModifiedIdentifierSyntax)().Single(Function(n) n.Identifier.ValueText = local)
            Return DirectCast(model.GetDeclaredSymbol(identifier), ILocalSymbol)
        End Function

        ''' <summary>
        ''' The public type with its nested annotations: ? for Annotated, ~ for None on a type that is not a value type.
        ''' </summary>
        Private Shared Function Shape(type As ITypeSymbol) As String
            Select Case type.TypeKind
                Case TypeKind.Array
                    Dim array = DirectCast(type, IArrayTypeSymbol)
                    Return Shape(array.ElementType) & Mark(array.ElementType, array.ElementNullableAnnotation) & "(" & New String(","c, array.Rank - 1) & ")"
            End Select

            Dim named = TryCast(type, INamedTypeSymbol)
            If named Is Nothing Then
                Return BaseName(type)
            End If

            If named.IsTupleType Then
                Return "(" & String.Join(", ", named.TupleElements.Select(Function(e) Shape(e.Type) & Mark(e.Type, e.NullableAnnotation))) & ")"
            End If

            If named.Arity = 0 Then
                Return BaseName(named)
            End If

            Dim annotations = named.TypeArgumentNullableAnnotations
            Return named.Name & "(Of " & String.Join(", ", Enumerable.Range(0, named.Arity).Select(
                Function(i) Shape(named.TypeArguments(i)) & Mark(named.TypeArguments(i), If(annotations.IsDefault, NullableAnnotation.None, annotations(i))))) & ")"
        End Function

        ''' <summary>
        ''' The display without the top-level reference annotation, which Mark reports separately.
        ''' </summary>
        Private Shared Function BaseName(type As ITypeSymbol) As String
            Dim display = type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
            Return If(type.IsValueType, display, display.TrimEnd("?"c))
        End Function

        Private Shared Function Mark(type As ITypeSymbol, annotation As NullableAnnotation) As String
            If annotation = NullableAnnotation.Annotated Then
                Return "?"
            End If

            Return If(annotation = NullableAnnotation.None AndAlso Not type.IsValueType, "~", "")
        End Function

        <Theory>
        <InlineData(LanguageVersion.VbNext, NullableContextOptions.Enable, AnnotatedDiagnostics)>
        <InlineData(LanguageVersion.VbNext, NullableContextOptions.Annotations, AnnotatedDiagnostics)>
        <InlineData(LanguageVersion.VbNext, NullableContextOptions.Warnings, LegacyDiagnostics)>
        <InlineData(LanguageVersion.VbNext, NullableContextOptions.Disable, LegacyDiagnostics)>
        <InlineData(LanguageVersion.VisualBasic17_13, NullableContextOptions.Disable, LegacyDiagnostics)>
        <InlineData(LanguageVersion.Default, NullableContextOptions.Disable, LegacyDiagnostics)>
        <InlineData(LanguageVersion.Latest, NullableContextOptions.Disable, LegacyDiagnostics)>
        Public Sub ApprovedContextsAreAnnotations_OnlyWithAnnotationsOn(languageVersion As LanguageVersion, nullable As NullableContextOptions, expected As String)
            Dim compilation = Compile(Contexts, nullable, languageVersion)
            Assert.Equal(expected, Describe(compilation.GetDiagnostics()))
        End Sub

        <Theory>
        <InlineData("a1", "String?()", NullableAnnotation.NotAnnotated)>
        <InlineData("a2", "String?()", NullableAnnotation.NotAnnotated)>
        <InlineData("a3", "String()", NullableAnnotation.NotAnnotated)>
        <InlineData("a4", "String?()()", NullableAnnotation.NotAnnotated)>
        <InlineData("a5", "(String?, Integer)()", NullableAnnotation.NotAnnotated)>
        <InlineData("a6", "(T?, String)()", NullableAnnotation.NotAnnotated)>
        <InlineData("a7", "U?()", NullableAnnotation.NotAnnotated)>
        <InlineData("a8", "Nullable(Of V)()", NullableAnnotation.NotAnnotated)>
        <InlineData("a9", "Nullable(Of Integer)()", NullableAnnotation.NotAnnotated)>
        <InlineData("a10", "List(Of String?)()", NullableAnnotation.NotAnnotated)>
        <InlineData("o1", "List(Of String?)", NullableAnnotation.NotAnnotated)>
        <InlineData("o2", "Dictionary(Of String, List(Of String?))", NullableAnnotation.NotAnnotated)>
        <InlineData("o3", "List(Of T?)", NullableAnnotation.NotAnnotated)>
        <InlineData("o4", "List(Of U?)", NullableAnnotation.NotAnnotated)>
        <InlineData("o5", "List(Of Nullable(Of V))", NullableAnnotation.NotAnnotated)>
        <InlineData("o6", "List(Of (String?, Integer))", NullableAnnotation.NotAnnotated)>
        <InlineData("o7", "List(Of String?())", NullableAnnotation.NotAnnotated)>
        <InlineData("c1", "String", NullableAnnotation.Annotated)>
        <InlineData("c2", "List(Of String?)", NullableAnnotation.NotAnnotated)>
        <InlineData("c3", "Customer", NullableAnnotation.Annotated)>
        <InlineData("c4", "T", NullableAnnotation.Annotated)>
        <InlineData("c5", "U", NullableAnnotation.Annotated)>
        <InlineData("c6", "Nullable(Of V)", NullableAnnotation.None)>
        <InlineData("c7", "String?()", NullableAnnotation.NotAnnotated)>
        <InlineData("c8", "(String?, Integer)", NullableAnnotation.None)>
        <InlineData("c9", "List(Of String?)", NullableAnnotation.NotAnnotated)>
        Public Sub ApprovedContextsRecordTheWrittenAnnotation(local As String, expectedShape As String, expectedAnnotation As NullableAnnotation)
            Dim compilation = Compile(Approved)
            compilation.VerifyDiagnostics()
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim info = model.GetTypeInfo(Initializer(tree, local))

            Assert.Equal(expectedShape, Shape(info.Type))
            Assert.Equal(expectedAnnotation, info.Nullability.Annotation)
            Assert.Equal(expectedShape, Shape(DeclaredLocal(model, tree, local).Type))
        End Sub

        <Fact>
        Public Sub CreatedTypesUseNullableAwareEquality_AndKeepClrIdentity()
            Dim compilation = Compile(Approved)
            compilation.VerifyDiagnostics()
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim created = model.GetTypeInfo(Initializer(tree, "o1")).Type
            Dim cast = model.GetTypeInfo(Initializer(tree, "c2")).Type
            ' Array creation has no flow state of its own (it stays Unknown, reported as MaybeNull), so TypeInfo.Type adds a
            ' top-level ?. The local's declared type is the created type with its nested annotations.
            Dim array = DeclaredLocal(model, tree, "a1").Type
            Dim annotatedList = DeclaredLocal(model, tree, "d1").Type
            Dim plainList = DeclaredLocal(model, tree, "d2").Type
            Dim annotatedArray = DeclaredLocal(model, tree, "d3").Type
            Dim plainArray = DeclaredLocal(model, tree, "d4").Type

            Assert.True(created.Equals(annotatedList, SymbolEqualityComparer.IncludeNullability))
            Assert.True(cast.Equals(annotatedList, SymbolEqualityComparer.IncludeNullability))
            Assert.False(created.Equals(plainList, SymbolEqualityComparer.IncludeNullability))
            Assert.True(created.Equals(plainList, SymbolEqualityComparer.Default))
            Assert.True(created.Equals(plainList))
            Assert.Equal(SymbolEqualityComparer.Default.GetHashCode(plainList), SymbolEqualityComparer.Default.GetHashCode(created))
            Assert.Same(plainList.OriginalDefinition, created.OriginalDefinition)

            ' An inferred local may keep top-level declaration annotation None (VB-030), so compare the arrays at the same top level.
            Dim sameTop = Function(t As ITypeSymbol) t.WithNullableAnnotation(NullableAnnotation.NotAnnotated)
            Assert.True(sameTop(array).Equals(sameTop(annotatedArray), SymbolEqualityComparer.IncludeNullability))
            Assert.False(sameTop(array).Equals(sameTop(plainArray), SymbolEqualityComparer.IncludeNullability))
            Assert.Equal(NullableAnnotation.Annotated, DirectCast(array, IArrayTypeSymbol).ElementNullableAnnotation)
            Assert.Equal(NullableAnnotation.NotAnnotated, DirectCast(plainArray, IArrayTypeSymbol).ElementNullableAnnotation)
            Assert.True(array.Equals(plainArray, SymbolEqualityComparer.Default))
            Assert.Equal(SymbolEqualityComparer.Default.GetHashCode(plainArray), SymbolEqualityComparer.Default.GetHashCode(array))
        End Sub

        <Fact>
        Public Sub DirectInstantiationAnnotationKeepsTheExistingResult()
            Dim compilation = Compile(Contexts)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)

            ' New Customer?() keeps the Nullable(Of Customer) it had before, with BC33101 (line 32). GetType(String?) is unchanged.
            Assert.Equal("Nullable(Of Customer~)", Shape(model.GetTypeInfo(Initializer(tree, "r1")).Type))
            Assert.Equal("Nullable(Of Integer)", Shape(model.GetTypeInfo(Initializer(tree, "r2")).Type))
            Assert.Equal("Nullable(Of Integer)", Shape(model.GetTypeInfo(Initializer(tree, "r3")).Type))
            Assert.Equal("Nullable(Of String~)", Shape(model.GetTypeInfo(DirectCast(Initializer(tree, "g1"), GetTypeExpressionSyntax).Type).Type))
        End Sub

        <Fact>
        Public Sub CastAnnotationsNeverManufactureANonNullState()
            Dim source = "Imports System.Collections.Generic
Class Customer
End Class
Class F
    Sub M(value As Object, maybe As String?, known As String)
        Dim s1 = CType(maybe, String?)
        Dim s2 = CType(known, String?)
        Dim s3 = DirectCast(known, String?)
        Dim s4 = TryCast(value, Customer?)
        Dim s5 = TryCast(value, String)
        Dim s6 = CType(Nothing, String?)
        Dim s7 = New List(Of String?)()
        Dim s8 = New String?() {}
        Dim s9 = DirectCast(maybe, String)
        Dim s10 = New String() {}
    End Sub
End Class
"
            Dim compilation = Compile(source)
            compilation.VerifyDiagnostics()
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim state = Function(i As Integer) model.GetTypeInfo(Initializer(tree, "s" & i)).Nullability.FlowState
            Dim states = String.Join(" ", {1, 2, 3, 4, 5, 6, 7, 9}.Select(Function(i) "s" & i & ":" & state(i).ToString()))

            Assert.Equal("s1:MaybeNull s2:NotNull s3:NotNull s4:MaybeNull s5:MaybeNull s6:MaybeNull s7:NotNull s9:MaybeNull", states)
            ' Array creation keeps the state it had without the annotation.
            Assert.Equal(state(10), state(8))
        End Sub

        <Fact>
        Public Sub CreatedAnnotationsDriveTheSameWarningsAsDeclarations()
            ' Each line of the created form has the same diagnostics as the same line of the declared form.
            Dim created = "Imports System.Collections.Generic
Class F
    Sub M(value As Object)
        Dim names = New List(Of String?)()
        Dim a = names(0).Length
        Dim plain = New List(Of String)()
        Dim b = plain(0).Length
        Dim cells = New String?() {""x""}
        Dim c = cells(0).Length
        Dim words = New String() {""x""}
        Dim d = words(0).Length
        Dim viaCast = DirectCast(value, List(Of String?))
        Dim e = viaCast(0).Length
    End Sub
End Class
"
            Dim declared = "Imports System.Collections.Generic
Class F
    Sub M(value As Object)
        Dim names As New List(Of String?)()
        Dim a = names(0).Length
        Dim plain As New List(Of String)()
        Dim b = plain(0).Length
        Dim cells As String?() = {""x""}
        Dim c = cells(0).Length
        Dim words As String() = {""x""}
        Dim d = words(0).Length
        Dim viaCast As List(Of String?) = DirectCast(value, List(Of String))
        Dim e = viaCast(0).Length
    End Sub
End Class
"
            Dim expected = Describe(Compile(declared).GetDiagnostics())
            Assert.Equal("5:BC42512 9:BC42512 13:BC42512", expected)
            Assert.Equal(expected, Describe(Compile(created).GetDiagnostics()))
        End Sub

        Private Const Program As String = "Imports System
Imports System.Collections.Generic
Module Program
    Sub Main()
        Dim list = New List(Of String?)()
        list.Add(Nothing)
        Console.WriteLine(list.GetType() Is GetType(List(Of String)))
        Console.WriteLine(list.Count)
        Dim cells = New String?() {""x"", Nothing}
        Console.WriteLine(cells.GetType() Is GetType(String()))
        Console.WriteLine(cells.Length)
        Dim value As Object = ""text""
        Console.WriteLine(CType(value, String?))
        Console.WriteLine(DirectCast(value, String?).Length)
        Console.WriteLine(TryCast(value, List(Of String?)) Is Nothing)
        Dim map = New Dictionary(Of String, List(Of String?))()
        Console.WriteLine(map.GetType() Is GetType(Dictionary(Of String, List(Of String))))
    End Sub
End Module
"

        <Fact>
        Public Sub RuntimeBehaviorAndImageMatchTheUnannotatedProgram()
            Dim plain = Program.Replace("String?", "String")
            Assert.NotEqual(plain, Program)
            Dim annotated = Compile(Program, options:=TestOptions.ReleaseExe)
            annotated.VerifyDiagnostics()
            CompileAndVerify(annotated, expectedOutput:="True
1
True
2
text
4
True
True
")

            ' The approved annotations add no metadata and change no IL: the deterministic images are identical.
            Dim plainImage = Compile(plain, options:=TestOptions.ReleaseExe).EmitToArray()
            Dim annotatedImage = annotated.EmitToArray()
            Assert.Equal(plainImage.ToArray(), annotatedImage.ToArray())
        End Sub
    End Class
End Namespace
