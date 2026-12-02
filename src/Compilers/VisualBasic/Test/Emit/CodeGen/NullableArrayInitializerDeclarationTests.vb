' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.Linq
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-2P (t454u), VB-030: a ? after an array rank annotates the array in a declaration As clause, also when an
    ''' initializer or a default value follows. ?. and the ?= Nothing-coalescing assignment after an expression term are
    ''' unchanged, and so is every language version before vbnext.
    ''' </summary>
    Public Class NullableArrayInitializerDeclarationTests
        Inherits BasicTestBase

        Private Shared Function Compile(source As String,
                                        Optional nullable As NullableContextOptions = NullableContextOptions.Enable,
                                        Optional languageVersion As LanguageVersion = LanguageVersion.VbNext) As VisualBasicCompilation
            Return CreateCompilation(source,
                                     options:=TestOptions.ReleaseDll.WithNullableContext(nullable),
                                     parseOptions:=TestOptions.Regular.WithLanguageVersion(languageVersion),
                                     assemblyName:="ArrayInitializerDeclarations")
        End Function

        Private Shared Function Ids(diagnostics As ImmutableArray(Of Diagnostic)) As String
            Return String.Join(" ", diagnostics.Where(Function(d) d.Severity <> DiagnosticSeverity.Hidden).
                Select(Function(d) (d.Location.GetLineSpan().StartLinePosition.Line + 1).ToString() & ":" & d.Id))
        End Function

        ''' <summary>The type with every annotation: ? for Annotated, ~ for None on a type that is not a value type.</summary>
        Private Shared Function FullShape(type As ITypeSymbol) As String
            Return Shape(type) & Mark(type, type.NullableAnnotation)
        End Function

        Private Shared Function Shape(type As ITypeSymbol) As String
            If type.TypeKind = TypeKind.Array Then
                Dim array = DirectCast(type, IArrayTypeSymbol)
                Return Shape(array.ElementType) & Mark(array.ElementType, array.ElementNullableAnnotation) & "(" & New String(","c, array.Rank - 1) & ")"
            End If

            Dim named = TryCast(type, INamedTypeSymbol)
            If named IsNot Nothing AndAlso named.IsTupleType Then
                Return "(" & String.Join(", ", named.TupleElements.Select(Function(e) Shape(e.Type) & Mark(e.Type, e.NullableAnnotation))) & ")"
            End If

            If type.OriginalDefinition.SpecialType = SpecialType.System_Nullable_T Then
                Return type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
            End If

            If named IsNot Nothing AndAlso named.Arity > 0 Then
                Dim annotations = named.TypeArgumentNullableAnnotations
                Return named.Name & "(Of " & String.Join(", ", Enumerable.Range(0, named.Arity).Select(
                    Function(i) Shape(named.TypeArguments(i)) & Mark(named.TypeArguments(i), If(annotations.IsDefault, NullableAnnotation.None, annotations(i))))) & ")"
            End If

            Dim display = type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)
            Return If(type.IsValueType, display, display.TrimEnd("?"c))
        End Function

        Private Shared Function Mark(type As ITypeSymbol, annotation As NullableAnnotation) As String
            If annotation = NullableAnnotation.Annotated Then
                Return "?"
            End If

            Return If(annotation = NullableAnnotation.None AndAlso Not type.IsValueType, "~", "")
        End Function

        ' Each entry: the name, the declared type with its initializer, and the expected shape.
        Private Shared ReadOnly s_declarations As String()() = {
            New String() {"words", "As String()? = Nothing", "String()?"},
            New String() {"both", "As String?()? = Nothing", "String?()?"},
            New String() {"names", "As String?() = New String?() {Nothing}", "String?()"},
            New String() {"plain", "As String() = New String() {""x""}", "String()"},
            New String() {"numbers", "As Integer()? = Nothing", "Integer()?"},
            New String() {"maybeNumbers", "As Integer?()? = Nothing", "Integer?()?"},
            New String() {"jagged", "As String?()()? = Nothing", "String?()()?"},
            New String() {"inner", "As String()?() = {Nothing}", "String()?()"},
            New String() {"grid", "As String?(,)? = Nothing", "String?(,)?"},
            New String() {"lists", "As List(Of String?)()? = Nothing", "List(Of String?)()?"},
            New String() {"pairs", "As (String?, Integer)()? = Nothing", "(String?, Integer)()?"},
            New String() {"touching", "As String()?= Nothing", "String()?"},
            New String() {"spaced", "As String() ?   =   Nothing", "String()?"},
            New String() {"assigned", "As String()? = New String() {""x""}", "String()?"},
            New String() {"noInitializer", "As String()?", "String()?"}}

        Private Shared Function Source(memberPrefix As String, localPrefix As String) As String
            Dim fields = String.Join(vbCrLf, s_declarations.Select(Function(d) "    " & memberPrefix & " F_" & d(0) & " " & d(1)))
            Dim locals = String.Join(vbCrLf, s_declarations.Select(Function(d) "        " & localPrefix & " " & d(0) & " " & d(1) & vbCrLf & If(d(1).Contains("="), "", "        " & d(0) & " = Nothing" & vbCrLf) & "        System.Console.WriteLine(" & d(0) & " Is Nothing)"))
            Return "Imports System.Collections.Generic
Class C
" & fields & "
    Public Property P As String()? = Nothing
    Public Property Q As String?()? = New String?() {Nothing}
    Sub M(Optional p1 As String()? = Nothing, Optional p2 As String?()? = Nothing, Optional p3 As Integer()? = Nothing)
" & locals & "
        Static kept As String()? = Nothing
        System.Console.WriteLine(kept Is Nothing)
        Dim continued As String()? =
            Nothing
        System.Console.WriteLine(continued Is Nothing)
    End Sub
End Class
"
        End Function

        <Fact>
        Public Sub InitializedNullableArrayDeclarationsParseBindAndCompile()
            Dim compilation = Compile(Source("Public", "Dim"))
            compilation.AssertNoDiagnostics()
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim type = compilation.GetTypeByMetadataName("C")

            For Each d In s_declarations
                Dim field = type.GetMembers("F_" & d(0)).OfType(Of IFieldSymbol)().Single()
                Assert.Equal("F_" & d(0) & ":" & d(2), "F_" & d(0) & ":" & FullShape(field.Type))
                Dim identifier = tree.GetRoot().DescendantNodes().OfType(Of ModifiedIdentifierSyntax)().Single(Function(n) n.Identifier.ValueText = d(0))
                Dim local = DirectCast(model.GetDeclaredSymbol(identifier), ILocalSymbol)
                Assert.Equal(d(0) & ":" & d(2), d(0) & ":" & FullShape(local.Type))
            Next

            Dim method = type.GetMembers("M").OfType(Of IMethodSymbol)().Single()
            Assert.Equal("String()? String?()? Integer()?", String.Join(" ", method.Parameters.Select(Function(p) FullShape(p.Type))))
            Assert.True(method.Parameters.All(Function(p) p.IsOptional AndAlso p.HasExplicitDefaultValue AndAlso p.ExplicitDefaultValue Is Nothing))
            Assert.Equal("String()?", FullShape(type.GetMembers("P").OfType(Of IPropertySymbol)().Single().Type))
            Assert.Equal("String?()?", FullShape(type.GetMembers("Q").OfType(Of IPropertySymbol)().Single().Type))

            ' CLR identity is unchanged and the program emits.
            Dim words = type.GetMembers("F_words").OfType(Of IFieldSymbol)().Single().Type
            Assert.True(words.Equals(compilation.CreateArrayTypeSymbol(compilation.GetSpecialType(SpecialType.System_String)), SymbolEqualityComparer.Default))
            compilation.EmitToArray()
        End Sub

        <Theory>
        <InlineData("Dim words As String()? = Nothing", "words", SyntaxKind.NothingLiteralExpression)>
        <InlineData("Dim words As String()?= Nothing", "words", SyntaxKind.NothingLiteralExpression)>
        <InlineData("Dim words As String()?=Nothing", "words", SyntaxKind.NothingLiteralExpression)>
        <InlineData("Dim words As String() ? = Nothing", "words", SyntaxKind.NothingLiteralExpression)>
        <InlineData("Dim words As String?()? = Nothing", "words", SyntaxKind.NothingLiteralExpression)>
        <InlineData("Dim words As String()? = {""x""}", "words", SyntaxKind.CollectionInitializer)>
        <InlineData("Public F As String()? = Nothing", "F", SyntaxKind.NothingLiteralExpression)>
        Public Sub TheQuestionMarkAnnotatesTheArrayBeforeTheInitializer(declaration As String, name As String, valueKind As SyntaxKind)
            Dim code = "Class C" & vbCrLf & "    Sub M()" & vbCrLf & "    End Sub" & vbCrLf & "End Class"
            code = If(declaration.StartsWith("Public"), code.Replace("    Sub M()", "    " & declaration & vbCrLf & "    Sub M()"), code.Replace("    End Sub", "        " & declaration & vbCrLf & "    End Sub"))
            Dim tree = VisualBasicSyntaxTree.ParseText(code, TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext))
            Assert.Empty(tree.GetDiagnostics())
            Assert.Equal(code, tree.GetRoot().ToFullString())
            Dim declarator = tree.GetRoot().DescendantNodes().OfType(Of VariableDeclaratorSyntax)().Single()
            Assert.Equal(name, declarator.Names.Single().Identifier.ValueText)
            Dim type = DirectCast(declarator.AsClause, SimpleAsClauseSyntax).Type
            Assert.Equal(SyntaxKind.NullableType, type.Kind())
            Assert.Equal(SyntaxKind.ArrayType, DirectCast(type, NullableTypeSyntax).ElementType.Kind())
            Assert.Equal(valueKind, declarator.Initializer.Value.Kind())
        End Sub

        <Theory>
        <InlineData(NullableContextOptions.Enable)>
        <InlineData(NullableContextOptions.Annotations)>
        <InlineData(NullableContextOptions.Warnings)>
        <InlineData(NullableContextOptions.Disable)>
        Public Sub ParsingDoesNotDependOnTheNullableContext(nullable As NullableContextOptions)
            Dim compilation = Compile(Source("Public", "Dim"), nullable)
            Assert.Empty(compilation.SyntaxTrees.Single().GetDiagnostics())
            Dim diagnostics = compilation.GetDiagnostics()
            If (nullable And NullableContextOptions.Annotations) <> 0 Then
                Assert.Empty(diagnostics)
            Else
                ' With annotations off, ? on a reference type keeps the existing BC33101, with or without an initializer.
                ' The ? still makes a Nullable(Of T()) that an array creation does not convert to, so those lines keep the
                ' BC30311 that the same assignment reports without an initializer (verified at HEAD, IDE-2P).
                Assert.NotEmpty(diagnostics)
                Assert.All(diagnostics, Sub(d) Assert.Contains(d.Id, {"BC33101", "BC30311"}))
                Dim lines = compilation.SyntaxTrees.Single().GetText().Lines
                Dim expected = Enumerable.Range(0, lines.Count).Where(Function(i) lines(i).ToString().Contains(")? = New ")).Select(Function(i) i + 1)
                Dim actual = diagnostics.Where(Function(d) d.Id = "BC30311").Select(Function(d) d.Location.GetLineSpan().StartLinePosition.Line + 1).OrderBy(Function(i) i)
                Assert.Equal(expected, actual)
            End If
        End Sub

        <Fact>
        Public Sub InitializersAreAnalyzedWithTheDeclaredAnnotation()
            Dim source = "Class C
    Sub M()
        Dim words As String()? = Nothing
        System.Console.WriteLine(words.Length)
        Dim names As String?() = New String?() {Nothing}
        System.Console.WriteLine(names.Length)
        System.Console.WriteLine(names(0).Length)
        Dim created As String()? = New String() {""x""}
        System.Console.WriteLine(created.Length)
    End Sub
End Class
"
            Assert.Equal("4:BC42512 7:BC42512", Ids(Compile(source).GetDiagnostics()))
        End Sub

        <Theory>
        <InlineData(LanguageVersion.VisualBasic17_13)>
        <InlineData(LanguageVersion.Default)>
        <InlineData(LanguageVersion.Latest)>
        Public Sub EarlierLanguageVersionsKeepTheExistingDiagnostics(languageVersion As LanguageVersion)
            ' Before vbnext a ? after an array rank is not a type annotation, with or without an initializer.
            Dim source = "Class C
    Public F As String()? = Nothing
    Public G As String()?
    Sub M()
        Dim words As String()? = Nothing
        Dim plain As String() = New String() {""x""}
        System.Console.WriteLine(plain.Length)
    End Sub
End Class
"
            Dim tree = VisualBasicSyntaxTree.ParseText(source, TestOptions.Regular.WithLanguageVersion(languageVersion))
            Assert.Equal("2:BC30205 3:BC30205 5:BC30205", Ids(tree.GetDiagnostics().ToImmutableArray()))
        End Sub

        <Fact>
        Public Sub NothingCoalescingAssignmentAndConditionalAccessAreUnchanged()
            Dim source = "Class C
    Sub M(words As String()?, names As String?(), grid As String()?(), flag As Boolean)
        words ?= New String() {""x""}
        names(0) ?= ""y""
        grid(0) ?= {""z""}
        Dim count = words?.Length
        Dim known As String()? = Nothing
        known ?= {""w""}
        System.Console.WriteLine(known.Length & "" "" & count)
    End Sub
End Class
"
            Dim compilation = Compile(source)
            Dim tree = compilation.SyntaxTrees.Single()
            Assert.Empty(tree.GetDiagnostics())
            Dim statements = tree.GetRoot().DescendantNodes().OfType(Of AssignmentStatementSyntax)().ToArray()
            Assert.Equal(4, statements.Length)
            Assert.All(statements, Sub(s) Assert.Equal(SyntaxKind.NothingCoalescingAssignmentStatement, s.Kind()))
            Assert.Equal(1, tree.GetRoot().DescendantNodes().OfType(Of ConditionalAccessExpressionSyntax)().Count())
            compilation.AssertNoDiagnostics()
        End Sub
    End Class
End Namespace