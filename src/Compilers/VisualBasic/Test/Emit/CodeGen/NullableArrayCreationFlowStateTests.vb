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
    ''' IDE-2P (t453u), VB-030: a successfully evaluated array creation is a new array and is never Nothing. The array
    ''' reference is NotNull. The element annotation stays on the array type and does not make any element non-Nothing.
    ''' CLR type identity and runtime behavior are unchanged.
    ''' </summary>
    Public Class NullableArrayCreationFlowStateTests
        Inherits BasicTestBase

        Private Shared Function Compile(source As String,
                                        Optional nullable As NullableContextOptions = NullableContextOptions.Enable,
                                        Optional languageVersion As LanguageVersion = LanguageVersion.VbNext,
                                        Optional options As VisualBasicCompilationOptions = Nothing) As VisualBasicCompilation
            Return CreateCompilation(source,
                                     options:=If(options, TestOptions.ReleaseDll).WithNullableContext(nullable).WithDeterministic(True),
                                     parseOptions:=TestOptions.Regular.WithLanguageVersion(languageVersion),
                                     assemblyName:="ArrayCreationFlowState")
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

        <Fact>
        Public Sub EveryArrayCreationFormIsNotNull_AndKeepsItsElementAnnotation()
            Dim source = "Imports System.Collections.Generic
Class F
    Sub M(n As Integer)
        Dim s1 = New String() {""x""}
        Dim s2 = New String?() {Nothing}
        Dim s3 = New Integer() {1}
        Dim s4 = New Integer?() {Nothing}
        Dim s5 = New String?()() {New String?() {Nothing}}
        Dim s6 = New String?(,) {{Nothing}}
        Dim s7 = New List(Of String?)() {}
        Dim s8 = New (String?, Integer)() {}
        Dim s9 = New String(n) {}
        Dim s10 = New String?(n - 1) {}
    End Sub
End Class
"
            Dim compilation = Compile(source)
            compilation.VerifyDiagnostics()
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            For i = 1 To 10
                Dim info = model.GetTypeInfo(Initializer(tree, "s" & i))
                Assert.Equal("s" & i & ":" & NullableFlowState.NotNull.ToString(), "s" & i & ":" & info.Nullability.FlowState.ToString())
            Next

            Dim cells = DirectCast(model.GetTypeInfo(Initializer(tree, "s2")).Type, IArrayTypeSymbol)
            Assert.Equal(NullableAnnotation.Annotated, cells.ElementType.NullableAnnotation)
            Assert.True(cells.Equals(compilation.CreateArrayTypeSymbol(compilation.GetSpecialType(SpecialType.System_String)), SymbolEqualityComparer.Default))
            Dim jagged = DirectCast(model.GetTypeInfo(Initializer(tree, "s5")).Type, IArrayTypeSymbol)
            Assert.Equal(NullableAnnotation.Annotated, DirectCast(jagged.ElementType, IArrayTypeSymbol).ElementType.NullableAnnotation)
            Dim tuples = DirectCast(model.GetTypeInfo(Initializer(tree, "s8")).Type, IArrayTypeSymbol)
            Assert.Equal(NullableAnnotation.Annotated, DirectCast(tuples.ElementType, INamedTypeSymbol).TupleElements(0).Type.NullableAnnotation)
        End Sub

        ' Line numbers are part of the expectation.
        Private Const Flow As String = "Class F
    Sub M(flag As Boolean, n As Integer, maybe As String()?)
        Dim a1 As String()?
        a1 = New String() {""x""}
        System.Console.WriteLine(a1.Length)
        Dim a2 As String?()?
        a2 = New String?() {Nothing}
        System.Console.WriteLine(a2.Length)
        System.Console.WriteLine(a2(0).Length)
        Dim a3 As String?(,)?
        a3 = New String?(,) {{Nothing}}
        System.Console.WriteLine(a3.Length)
        Dim a4 As String?()()?
        a4 = New String?()() {New String?() {Nothing}}
        System.Console.WriteLine(a4(0).Length)
        Dim a5 As Integer()?
        a5 = New Integer() {1}
        System.Console.WriteLine(a5.Length)
        Dim a6 As String()?
        a6 = {""x""}
        System.Console.WriteLine(a6.Length)
        Dim a7 As String()?
        a7 = New String(n) {}
        System.Console.WriteLine(a7.Length)
        Dim a8 As (String?, Integer)()?
        a8 = New (String?, Integer)() {}
        System.Console.WriteLine(a8.Length)
        Dim a9 As String()?
        a9 = If(maybe, New String() {})
        System.Console.WriteLine(a9.Length)
        Dim b1 As String()?
        b1 = If(flag, New String() {}, Nothing)
        System.Console.WriteLine(b1.Length)
        Dim b2 As String()?
        b2 = Nothing
        System.Console.WriteLine(b2.Length)
        System.Console.WriteLine(maybe.Length)
        Dim b3 = If(flag, New String() {}, maybe)
        System.Console.WriteLine(b3.Length)
        Dim b4 = New String?() {""x""}
        System.Console.WriteLine(b4.Length)
        System.Console.WriteLine(b4(0).Length)
    End Sub
End Class
"

        <Fact>
        Public Sub ArrayCreationRemovesOnlyTheArrayReferenceWarnings()
            ' Before IDE-2P every dereference of an annotated array local assigned an array creation reported BC42512
            ' (lines 5, 8, 12, 15, 18, 21, 24, 27 and 30). The remaining warnings are the nullable elements (9 and 42) and
            ' the array references that may be Nothing (33, 36, 37 and 39).
            Assert.Equal("9:BC42512 33:BC42512 36:BC42512 37:BC42512 39:BC42512 42:BC42512", Describe(Compile(Flow).GetDiagnostics()))
        End Sub

        <Fact>
        Public Sub ArraysThatMayBeNothingStayMaybeNull()
            Dim source = "Class F
    Sub M(flag As Boolean, maybe As String()?)
        Dim m1 = If(flag, New String() {}, Nothing)
        Dim m2 = If(flag, New String() {}, maybe)
        Dim m3 = maybe
        Dim m4 = TryCast(CObj(New String() {}), String())
        Dim n1 = If(maybe, New String() {})
    End Sub
End Class
"
            Dim compilation = Compile(source)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim state = Function(local As String) local & ":" & model.GetTypeInfo(Initializer(tree, local)).Nullability.FlowState.ToString()
            Assert.Equal("m1:MaybeNull m2:MaybeNull m3:MaybeNull m4:MaybeNull n1:NotNull", String.Join(" ", {"m1", "m2", "m3", "m4", "n1"}.Select(state)))
        End Sub

        <Fact>
        Public Sub AnnotationsOnlyAndLegacyReportNoFlowDiagnostics()
            Assert.Equal("", Describe(Compile(Flow, nullable:=NullableContextOptions.Annotations).GetDiagnostics()))
            Dim legacy = "Class F
    Sub M(n As Integer)
        Dim a1 As String() = New String() {""x""}
        System.Console.WriteLine(a1.Length)
        Dim a2 = New String(n) {}
        System.Console.WriteLine(a2.Length)
    End Sub
End Class
"
            Assert.Equal("", Describe(Compile(legacy, nullable:=NullableContextOptions.Disable, languageVersion:=LanguageVersion.VisualBasic17_13).GetDiagnostics()))
        End Sub

        Private Const Program As String = "Imports System
Module Program
    Sub Main()
        Dim cells = New String?() {""x"", Nothing}
        Console.WriteLine(cells.GetType() Is GetType(String()))
        Console.WriteLine(cells.Length)
        Console.WriteLine(cells(1) Is Nothing)
        Dim grid = New String?(,) {{""a""}, {Nothing}}
        Console.WriteLine(grid.Rank)
        Dim words As String()?
        words = {""y""}
        Console.WriteLine(words.Length)
    End Sub
End Module
"

        <Fact>
        Public Sub RuntimeBehaviorAndImageMatchTheUnannotatedProgram()
            Dim plain = Program.Replace("String?", "String").Replace("String()?", "String()")
            Assert.NotEqual(plain, Program)
            Dim annotated = Compile(Program, options:=TestOptions.ReleaseExe)
            annotated.VerifyDiagnostics()
            CompileAndVerify(annotated, expectedOutput:="True
2
True
2
1
")
            Assert.Equal(Compile(plain, options:=TestOptions.ReleaseExe).EmitToArray().ToArray(), annotated.EmitToArray().ToArray())
        End Sub
    End Class
End Namespace