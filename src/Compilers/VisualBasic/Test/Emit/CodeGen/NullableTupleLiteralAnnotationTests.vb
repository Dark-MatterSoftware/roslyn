' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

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
    ''' IDE-2I, VB-030: an inferred tuple literal element keeps the declared annotation that its local or parameter
    ''' contributes, by the rule generic method type inference uses. Other element expressions contribute None, and
    ''' flow state does not refine the element.
    ''' </summary>
    Public Class NullableTupleLiteralAnnotationTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)

        Private Const Shapes As String = "
Imports System.Collections.Generic
Class C
    Private _field As String?
    Shared Function GetName() As String?
        Return Nothing
    End Function
    Sub M(maybe As String?, known As String, n As Integer?, list As List(Of String?), arr As String?())
        Dim name As String? = GetName()
        Dim text As String = ""text""
        Dim named = (Name:=name, Id:=1)
        Dim unnamed = (name, 1)
        Dim mixed = (Name:=name, 2)
        Dim nonNullable = (Name:=text, Id:=1)
        Dim parameters = (maybe, known)
        Dim nested = ((Name:=name, Id:=1), text)
        Dim nothingElement = (CType(Nothing, String), 1)
        Dim valueTypes = (n, maybe)
        Dim declaredValueTypes As (n As Integer?, maybe As String?) = Nothing
        Dim constructed = (list, arr)
        Dim longTuple = (1, 2, 3, 4, 5, 6, 7, maybe, text, name)
        Dim parenthesized = ((name), CType(text, Object))
        Dim otherCategories = (_field, GetName())
    End Sub
End Class
"

        <Theory>
        <InlineData("named", "Annotated,None")>
        <InlineData("unnamed", "Annotated,None")>
        <InlineData("mixed", "Annotated,None")>
        <InlineData("nonNullable", "NotAnnotated,None")>
        <InlineData("parameters", "Annotated,NotAnnotated")>
        <InlineData("nested", "None,NotAnnotated")>
        <InlineData("nothingElement", "None,None")>
        <InlineData("constructed", "NotAnnotated,NotAnnotated")>
        <InlineData("longTuple", "None,None,None,None,None,None,None,Annotated,NotAnnotated,Annotated")>
        <InlineData("parenthesized", "Annotated,NotAnnotated")>
        <InlineData("otherCategories", "None,None")>
        Public Sub InferredElementsKeepDeclaredContribution(local As String, expected As String)
            Dim compilation = Compile(Shapes)
            compilation.VerifyDiagnostics()
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim literal = Initializer(tree, local)

            ' Internal logical annotations, public TypeInfo.Type and ConvertedType, and the inferred local agree.
            Assert.Equal(expected, InternalElements(model, literal))
            Dim info = model.GetTypeInfo(literal)
            Assert.Equal(expected, PublicElements(info.Type))
            Assert.Equal(expected, PublicElements(info.ConvertedType))
            Assert.Equal(expected, PublicElements(DeclaredLocal(model, tree, local).Type))
        End Sub

        <Fact>
        Public Sub NestedTuple_InnerElementsKeepTheirOwnContribution()
            Dim compilation = Compile(Shapes)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim outer = DirectCast(model.GetTypeInfo(Initializer(tree, "nested")).Type, INamedTypeSymbol)
            Dim inner = DirectCast(outer.TupleElements(0).Type, INamedTypeSymbol)
            Assert.Equal("Annotated,None", PublicElements(inner))
            Assert.Equal({"Name", "Id"}, inner.TupleElements.Select(Function(e) e.Name).ToArray())
            Assert.Equal("Annotated,None", PublicElements(DirectCast(DeclaredLocal(model, tree, "nested").Type, INamedTypeSymbol).TupleElements(0).Type))
        End Sub

        <Fact>
        Public Sub ConstructedElements_KeepNestedArgumentAnnotations()
            Dim compilation = Compile(Shapes)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim tuple = DirectCast(model.GetTypeInfo(Initializer(tree, "constructed")).Type, INamedTypeSymbol)
            Assert.Equal(NullableAnnotation.Annotated, DirectCast(tuple.TupleElements(0).Type, INamedTypeSymbol).TypeArgumentNullableAnnotations.Single())
            Assert.Equal(NullableAnnotation.Annotated, DirectCast(tuple.TupleElements(1).Type, IArrayTypeSymbol).ElementNullableAnnotation)
        End Sub

        <Fact>
        Public Sub NullableValueTypeElements_MatchTheDeclaredTupleType()
            Dim compilation = Compile(Shapes)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim inferred = DirectCast(model.GetTypeInfo(Initializer(tree, "valueTypes")).Type, INamedTypeSymbol)
            Dim declared = DirectCast(DeclaredLocal(model, tree, "declaredValueTypes").Type, INamedTypeSymbol)
            Assert.Equal(PublicElements(declared), PublicElements(inferred))
            Assert.Equal(SpecialType.System_Nullable_T, inferred.TupleElements(0).Type.OriginalDefinition.SpecialType)
            Assert.True(inferred.Equals(declared, SymbolEqualityComparer.IncludeNullability))
        End Sub

        <Fact>
        Public Sub LongTuple_RestChainCarriesTheAnnotations()
            Dim compilation = Compile(Shapes)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim tuple = InternalTuple(model, Initializer(tree, "longTuple"))
            Dim rest = DirectCast(tuple.TupleUnderlyingType.TypeArgumentsNoUseSiteDiagnostics(TupleTypeSymbol.RestPosition - 1), NamedTypeSymbol)
            Dim restShape = If(rest.IsTupleType, rest.TupleUnderlyingType, rest)
            Assert.Equal("Annotated,NotAnnotated,Annotated", String.Join(",", restShape.GetTypeArgumentNullableAnnotations()))
            Assert.Equal("None,None,None,None,None,None,None,None", String.Join(",", tuple.TupleUnderlyingType.GetTypeArgumentNullableAnnotations()))
        End Sub

        <Fact>
        Public Sub ExplicitDestination_AndConversions_KeepTargetTyping()
            Dim source = "
Class C
    Sub M(name As String?, text As String)
        Dim target As (Name As String?, Id As Integer) = (Name:=name, Id:=1)
        Dim widened As (Object, String?) = (text, name)
        Dim boxed As Object = (name, 1)
    End Sub
End Class
"
            Dim compilation = Compile(source)
            compilation.VerifyDiagnostics()
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)

            Dim target = model.GetTypeInfo(Initializer(tree, "target"))
            Assert.Equal("Annotated,None", PublicElements(target.Type))
            Assert.Equal(PublicElements(DeclaredLocal(model, tree, "target").Type), PublicElements(target.ConvertedType))
            Assert.Equal({"Name", "Id"}, DirectCast(target.ConvertedType, INamedTypeSymbol).TupleElements.Select(Function(e) e.Name).ToArray())

            Dim widened = model.GetTypeInfo(Initializer(tree, "widened"))
            Assert.Equal("NotAnnotated,Annotated", PublicElements(widened.Type))
            Assert.Equal(PublicElements(DeclaredLocal(model, tree, "widened").Type), PublicElements(widened.ConvertedType))
            Assert.Equal(SpecialType.System_Object, DirectCast(widened.ConvertedType, INamedTypeSymbol).TupleElements(0).Type.SpecialType)

            Dim boxed = model.GetTypeInfo(Initializer(tree, "boxed"))
            Assert.Equal("Annotated,None", PublicElements(boxed.Type))
            Assert.Equal(SpecialType.System_Object, boxed.ConvertedType.SpecialType)
        End Sub

        <Fact>
        Public Sub GenericInferenceThroughTupleArgument_KeepsElementAnnotation()
            Dim source = "
Class C
    Shared Function Echo(Of T)(value As T) As T
        Return value
    End Function
    Sub M(name As String?, text As String)
        Dim echoed = Echo((Name:=name, Id:=1))
        Dim plain = Echo((Name:=text, Id:=1))
    End Sub
End Class
"
            Dim compilation = Compile(source)
            compilation.VerifyDiagnostics()
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim echoed = model.GetSymbolInfo(Initializer(tree, "echoed")).Symbol
            Dim plain = model.GetSymbolInfo(Initializer(tree, "plain")).Symbol
            Assert.Equal("Annotated,None", PublicElements(DirectCast(echoed, IMethodSymbol).TypeArguments.Single()))
            Assert.Equal("NotAnnotated,None", PublicElements(DirectCast(plain, IMethodSymbol).TypeArguments.Single()))
            Assert.Equal("Annotated,None", PublicElements(DeclaredLocal(model, tree, "echoed").Type))
            Assert.Equal("NotAnnotated,None", PublicElements(DeclaredLocal(model, tree, "plain").Type))
        End Sub

        <Fact>
        Public Sub OriginalMissedWarning_IsRestored()
            Dim source = "
Class C
    Private _field As String?
    Shared Function GetName() As String?
        Return Nothing
    End Function
    Shared Function Echo(Of T)(value As T) As T
        Return value
    End Function
    Sub M(text As String)
        Dim name As String? = GetName()
        Dim person = (Name:=name, Id:=1)
        System.Console.WriteLine(person.Name.Length)
        Dim other = (Name:=text, Id:=1)
        System.Console.WriteLine(other.Name.Length)
        Dim echoed = Echo((Name:=name, Id:=1))
        System.Console.WriteLine(echoed.Name.Length)
        If name IsNot Nothing Then
            Dim guarded = (Name:=name, Id:=1)
            System.Console.WriteLine(guarded.Name.Length)
        End If
        Dim viaField = (Name:=_field, Id:=1)
        System.Console.WriteLine(viaField.Name.Length)
        Dim viaCall = (Name:=GetName(), Id:=1)
        System.Console.WriteLine(viaCall.Name.Length)
    End Sub
End Class
"
            Dim compilation = Compile(source)
            ' Line 13 is the original missed warning, line 17 its generic inference counterpart, and line 20 the
            ' approved conservative guarded case. Fields and call results keep the accepted oblivious contribution.
            Assert.Equal({"13:WRN_PossibleNullReference", "17:WRN_PossibleNullReference", "20:WRN_PossibleNullReference"},
                         Describe(compilation.GetDiagnostics()))
        End Sub

        <Theory>
        <InlineData(NullableContextOptions.Enable, "Annotated,None", "NotAnnotated,None")>
        <InlineData(NullableContextOptions.Annotations, "Annotated,None", "NotAnnotated,None")>
        <InlineData(NullableContextOptions.Warnings, Nothing, "None,None")>
        <InlineData(NullableContextOptions.Disable, Nothing, "None,None")>
        Public Sub NullableContexts_FollowTheDeclarationAnnotation(context As NullableContextOptions, nullableExpected As String, plainExpected As String)
            Dim source = "
Class C
    Sub M(text As String)
        Dim name As String? = Nothing
        Dim person = (Name:=name, Id:=1)
        Dim other = (Name:=text, Id:=1)
        System.Console.WriteLine(person.Name.Length)
    End Sub
End Class
"
            Dim compilation = CreateCompilation(source, options:=TestOptions.ReleaseDll.WithNullableContext(context), parseOptions:=VbNext)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim declared = DeclaredLocal(model, tree, "name").NullableAnnotation
            ' The element always carries exactly what the declaration contributes in that context.
            Assert.Equal(declared.ToString() & ",None", PublicElements(model.GetTypeInfo(Initializer(tree, "person")).Type))
            If nullableExpected IsNot Nothing Then
                Assert.Equal(nullableExpected, PublicElements(model.GetTypeInfo(Initializer(tree, "person")).Type))
            End If

            Assert.Equal(plainExpected, PublicElements(model.GetTypeInfo(Initializer(tree, "other")).Type))
            Dim warnings = Describe(compilation.GetDiagnostics()).Where(Function(d) d.EndsWith("WRN_PossibleNullReference")).ToArray()
            If context = NullableContextOptions.Enable Then
                Assert.Equal({"7:WRN_PossibleNullReference"}, warnings)
            Else
                Assert.Empty(warnings)
            End If
        End Sub

        <Fact>
        Public Sub NullableOmitted_IsDisabled()
            Dim source = "
Class C
    Sub M(text As String)
        Dim other = (Name:=text, Id:=1)
    End Sub
End Class
"
            Dim compilation = CreateCompilation(source, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            compilation.VerifyDiagnostics()
            Dim tree = compilation.SyntaxTrees.Single()
            Assert.Equal("None,None", PublicElements(compilation.GetSemanticModel(tree).GetTypeInfo(Initializer(tree, "other")).Type))
        End Sub

        <Fact>
        Public Sub NullableDirectives_UseTheDeclarationContext()
            Dim source = "
Class C
    Sub M()
#Nullable Disable
        Dim oblivious As String = ""a""
#Nullable Enable
        Dim annotated As String? = Nothing
        Dim plain As String = ""b""
        Dim inEnabled = (oblivious, annotated, plain)
#Nullable Disable
        Dim inDisabled = (oblivious, annotated, plain)
#Nullable Enable
    End Sub
End Class
"
            Dim compilation = CreateCompilation(source, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Assert.Equal("None,Annotated,NotAnnotated", PublicElements(model.GetTypeInfo(Initializer(tree, "inEnabled")).Type))
            Assert.Equal("None,Annotated,NotAnnotated", PublicElements(model.GetTypeInfo(Initializer(tree, "inDisabled")).Type))
        End Sub

        <Theory>
        <InlineData(LanguageVersion.VisualBasic17_13)>
        <InlineData(LanguageVersion.Default)>
        <InlineData(LanguageVersion.Latest)>
        Public Sub LegacyLanguageVersions_DoNotAnnotate(version As LanguageVersion)
            Dim source = "
Class C
    Sub M(text As String, count As Integer?)
        Dim other = (Name:=text, Id:=count)
        Dim nested = ((text, 1), text)
    End Sub
End Class
"
            Dim compilation = CreateCompilation(source, options:=TestOptions.ReleaseDll, parseOptions:=TestOptions.Regular.WithLanguageVersion(version))
            compilation.VerifyDiagnostics()
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim other = model.GetTypeInfo(Initializer(tree, "other")).Type
            Assert.Equal("None,None", PublicElements(other))
            Assert.Equal("None,None", InternalElements(model, Initializer(tree, "other")))
            Assert.Equal("None,None", PublicElements(model.GetTypeInfo(Initializer(tree, "nested")).Type))
            Assert.Equal(SpecialType.System_Nullable_T, DirectCast(other, INamedTypeSymbol).TupleElements(1).Type.OriginalDefinition.SpecialType)
        End Sub

        ' Ownership and isolation: the ValueTuple chain under a literal's natural type is constructed for that literal,
        ' so CLR-identical tuples with different annotations never share annotation storage.

        Private Const Isolation As String = "
Class C
    Sub First(name As String?, text As String)
        Dim a = (V:=name, W:=1)
        Dim b = (V:=text, W:=1)
        Dim c = (V:=name, W:=1)
        Dim longA = (1, 2, 3, 4, 5, 6, 7, name, 9)
        Dim longB = (1, 2, 3, 4, 5, 6, 7, text, 9)
        Dim nestedA = ((name, 1), text)
        Dim nestedB = ((text, 1), name)
    End Sub
    Sub Second(name As String?, text As String)
        Dim d = (V:=text, W:=1)
        Dim e = (V:=name, W:=1)
    End Sub
    Sub Third()
        Dim declaredA As (V As String?, W As Integer) = Nothing
        Dim declaredB As (V As String, W As Integer) = (""b"", 1)
    End Sub
End Class
"

        Private Shared ReadOnly IsolationExpected As New Dictionary(Of String, String) From {
            {"a", "Annotated,None"}, {"b", "NotAnnotated,None"}, {"c", "Annotated,None"},
            {"longA", "None,None,None,None,None,None,None,Annotated,None"},
            {"longB", "None,None,None,None,None,None,None,NotAnnotated,None"},
            {"nestedA", "None,NotAnnotated"}, {"nestedB", "None,Annotated"},
            {"d", "NotAnnotated,None"}, {"e", "Annotated,None"}}

        <Fact>
        Public Sub Isolation_SameAndDifferentMethods_InEitherQueryOrder()
            Dim forward = Compile(Isolation)
            forward.VerifyDiagnostics()
            Dim forwardTree = forward.SyntaxTrees.Single()
            Dim forwardModel = forward.GetSemanticModel(forwardTree)
            For Each entry In IsolationExpected
                Assert.Equal(entry.Value, PublicElements(forwardModel.GetTypeInfo(Initializer(forwardTree, entry.Key)).Type))
            Next

            Dim reversed = Compile(Isolation)
            Dim reversedTree = reversed.SyntaxTrees.Single()
            Dim reversedModel = reversed.GetSemanticModel(reversedTree)
            For Each entry In IsolationExpected.Reverse()
                Assert.Equal(entry.Value, PublicElements(reversedModel.GetTypeInfo(Initializer(reversedTree, entry.Key)).Type))
            Next

            ' Emitting binds every method body again; the semantic model results are unchanged afterwards.
            reversed.VerifyEmitDiagnostics()
            For Each entry In IsolationExpected
                Assert.Equal(entry.Value, PublicElements(reversedModel.GetTypeInfo(Initializer(reversedTree, entry.Key)).Type))
                Assert.Equal(entry.Value, InternalElements(reversed.GetSemanticModel(reversedTree), Initializer(reversedTree, entry.Key)))
            Next
        End Sub

        <Fact>
        Public Sub Isolation_DistinctUnderlyingConstructions_AndDefaultIdentityPreserved()
            Dim compilation = Compile(Isolation)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim a = InternalTuple(model, Initializer(tree, "a"))
            Dim b = InternalTuple(model, Initializer(tree, "b"))
            Dim c = InternalTuple(model, Initializer(tree, "c"))
            Assert.NotSame(a.TupleUnderlyingType, b.TupleUnderlyingType)
            Assert.NotSame(a.TupleUnderlyingType, c.TupleUnderlyingType)
            Assert.False(a.TupleUnderlyingType.IsDefinition)

            ' Default equality and hashing ignore the annotations. IncludeNullability treats an inferred literal exactly as
            ' it treats the declared tuple types with the same element annotations.
            Dim publicA = model.GetTypeInfo(Initializer(tree, "a")).Type
            Dim publicB = model.GetTypeInfo(Initializer(tree, "b")).Type
            Dim publicC = model.GetTypeInfo(Initializer(tree, "c")).Type
            Assert.True(publicA.Equals(publicB, SymbolEqualityComparer.Default))
            Assert.Equal(SymbolEqualityComparer.Default.GetHashCode(publicA), SymbolEqualityComparer.Default.GetHashCode(publicB))
            Dim declaredA = DeclaredLocal(model, tree, "declaredA").Type
            Dim declaredB = DeclaredLocal(model, tree, "declaredB").Type
            Assert.Equal(PublicElements(declaredA), PublicElements(publicA))
            Assert.Equal(PublicElements(declaredB), PublicElements(publicB))
            Assert.Equal(declaredA.Equals(declaredB, SymbolEqualityComparer.IncludeNullability), publicA.Equals(publicB, SymbolEqualityComparer.IncludeNullability))
            Assert.True(publicA.Equals(publicC, SymbolEqualityComparer.IncludeNullability))
            Assert.True(a.Equals(b))
            Assert.True(compilation.ClassifyConversion(publicA, publicB).IsIdentity)

            ' The shared well-known definition is never annotated.
            Dim definition = compilation.GetWellKnownType(WellKnownType.System_ValueTuple_T2)
            Assert.Same(definition, a.TupleUnderlyingType.OriginalDefinition)
            Assert.True(definition.GetTypeArgumentNullableAnnotations().All(Function(x) x = NullableAnnotation.None))

            Dim longA = InternalTuple(model, Initializer(tree, "longA"))
            Dim longB = InternalTuple(model, Initializer(tree, "longB"))
            Assert.NotSame(longA.TupleUnderlyingType.TypeArgumentsNoUseSiteDiagnostics(7), longB.TupleUnderlyingType.TypeArgumentsNoUseSiteDiagnostics(7))
        End Sub

        <Fact>
        Public Sub Isolation_RepeatedQueries_AndFreshModels()
            Dim compilation = Compile(Isolation)
            Dim tree = compilation.SyntaxTrees.Single()
            For round = 1 To 3
                Dim model = compilation.GetSemanticModel(tree)
                For Each entry In IsolationExpected
                    Dim literal = Initializer(tree, entry.Key)
                    Assert.Equal(entry.Value, PublicElements(model.GetTypeInfo(literal).Type))
                    Assert.Equal(entry.Value, PublicElements(model.GetTypeInfo(literal).Type))
                Next
            Next
        End Sub

        <Fact>
        Public Sub Isolation_SeparateCompilationsSharingReferences()
            Dim annotatedSource = "
Class C
    Sub M(name As String?)
        Dim t = (name, 1)
    End Sub
End Class
"
            Dim plainSource = "
Class C
    Sub M(name As String)
        Dim t = (name, 1)
    End Sub
End Class
"
            Dim annotated = Compile(annotatedSource)
            Dim plain = VisualBasicCompilation.Create("Plain", {VisualBasicSyntaxTree.ParseText(plainSource, VbNext)}, annotated.References, TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable))
            Dim annotatedTree = annotated.SyntaxTrees.Single()
            Dim plainTree = plain.SyntaxTrees.Single()
            Dim annotatedModel = annotated.GetSemanticModel(annotatedTree)
            Dim plainModel = plain.GetSemanticModel(plainTree)

            Assert.Equal("Annotated,None", PublicElements(annotatedModel.GetTypeInfo(Initializer(annotatedTree, "t")).Type))
            Assert.Equal("NotAnnotated,None", PublicElements(plainModel.GetTypeInfo(Initializer(plainTree, "t")).Type))
            Assert.Equal("Annotated,None", PublicElements(annotatedModel.GetTypeInfo(Initializer(annotatedTree, "t")).Type))

            Dim definition = annotated.GetWellKnownType(WellKnownType.System_ValueTuple_T2)
            Assert.Same(definition, plain.GetWellKnownType(WellKnownType.System_ValueTuple_T2))
            Assert.True(definition.GetTypeArgumentNullableAnnotations().All(Function(x) x = NullableAnnotation.None))
        End Sub

        <Fact>
        Public Sub Isolation_ConcurrentSemanticQueries()
            Dim compilation = Compile(Isolation)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim keys = IsolationExpected.Keys.ToArray()
            Dim failures = New System.Collections.Concurrent.ConcurrentBag(Of String)()
            Parallel.For(0, 64, Sub(i)
                                    Dim key = keys(i Mod keys.Length)
                                    Dim model = compilation.GetSemanticModel(tree)
                                    Dim actual = PublicElements(model.GetTypeInfo(Initializer(tree, key)).Type)
                                    If actual <> IsolationExpected(key) Then
                                        failures.Add(key & "=" & actual)
                                    End If
                                End Sub)
            Assert.Empty(failures)
        End Sub

        <Fact>
        Public Sub IdentityConstruction_LeavesTheDefinitionUnannotated()
            ' Inside ValueTuple's own source, a literal of its own type parameters binds the definition itself.
            Dim source = "
Namespace System
    Public Structure ValueTuple(Of T1, T2)
        Public Item1 As T1
        Public Item2 As T2
        Public Sub New(item1 As T1, item2 As T2)
            Me.Item1 = item1
            Me.Item2 = item2
        End Sub
        Public Shared Function Make(first As T1, second As T2) As Object
            Dim t = (first, second)
            Return t
        End Function
    End Structure
End Namespace
"
            Dim compilation = CreateCompilationWithMscorlib40(source, options:=TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable), parseOptions:=VbNext)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim tuple = InternalTuple(model, Initializer(tree, "t"))
            Dim definition = compilation.GetWellKnownType(WellKnownType.System_ValueTuple_T2)
            Assert.Same(definition, tuple.TupleUnderlyingType)
            Assert.True(definition.GetTypeArgumentNullableAnnotations().All(Function(x) x = NullableAnnotation.None))
            Assert.Equal("None,None", InternalElements(model, Initializer(tree, "t")))
        End Sub

        ' Metadata and runtime: locals carry no nullable metadata, so the emitted image is unchanged.

        <Fact>
        Public Sub InferredTupleLocal_EmitsTheSameImage()
            Dim template = "
Class C
    Shared Function M() As Integer
        Dim name As String{0} = Nothing
        Dim person = (Name:=name, Id:=1)
        Return person.Id
    End Function
End Class
"
            Dim options = TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable).WithDeterministic(True)
            Dim annotated = CreateCompilation(String.Format(template, "?"), options:=options, parseOptions:=VbNext, assemblyName:="TupleImage")
            Dim plain = CreateCompilation(String.Format(template, ""), options:=options, parseOptions:=VbNext, assemblyName:="TupleImage")
            Dim annotatedImage = annotated.EmitToArray()
            Dim plainImage = plain.EmitToArray()
            Assert.Equal(plainImage.ToArray(), annotatedImage.ToArray())
        End Sub

        <Fact>
        Public Sub InferredTupleLiteral_RuntimeRepresentationUnchanged()
            Dim source = "
Class C
    Shared Sub Main()
        Dim name As String? = Nothing
        Dim person = (Name:=name, Id:=1)
        System.Console.WriteLine(person.GetType().Name & "" "" & (person.Name Is Nothing).ToString() & "" "" & person.Id.ToString())
    End Sub
End Class
"
            Dim compilation = CreateCompilation(source, options:=TestOptions.ReleaseExe.WithNullableContext(NullableContextOptions.Enable), parseOptions:=VbNext)
            CompileAndVerify(compilation, expectedOutput:="ValueTuple`2 True 1")
        End Sub

        <Fact>
        Public Sub GeneratedSignature_RoundTripsThroughMetadata()
            ' The declaration Extract Method generates for the restored tuple case compiles and keeps its annotation.
            Dim library = "
Public Class Extracted
    Public Shared Function GetPair(name As String?) As (Name As String?, Id As Integer)
        Return (Name:=name, Id:=1)
    End Function
End Class
"
            Dim compilation = Compile(library)
            compilation.VerifyEmitDiagnostics()
            Dim consumer = CreateCompilation("
Class Use
    Sub M()
        System.Console.WriteLine(Extracted.GetPair(Nothing).Name.Length)
    End Sub
End Class
", references:={compilation.EmitToImageReference()}, options:=TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable), parseOptions:=VbNext)
            Dim method = consumer.GetMember(Of MethodSymbol)("Extracted.GetPair")
            Dim returnType = DirectCast(DirectCast(method, IMethodSymbol).ReturnType, INamedTypeSymbol)
            Assert.Equal("Annotated,None", PublicElements(returnType))
            Assert.Equal({"4:WRN_PossibleNullReference"}, Describe(consumer.GetDiagnostics()))
        End Sub

        Private Shared Function Compile(source As String) As VisualBasicCompilation
            Return CreateCompilation(source, options:=TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable), parseOptions:=VbNext)
        End Function

        Private Shared Function Initializer(tree As SyntaxTree, local As String) As ExpressionSyntax
            Return tree.GetRoot().DescendantNodes().OfType(Of VariableDeclaratorSyntax)().
                Single(Function(d) d.Names(0).Identifier.ValueText = local).Initializer.Value
        End Function

        Private Shared Function DeclaredLocal(model As SemanticModel, tree As SyntaxTree, local As String) As ILocalSymbol
            Dim identifier = tree.GetRoot().DescendantNodes().OfType(Of ModifiedIdentifierSyntax)().Single(Function(n) n.Identifier.ValueText = local)
            Return DirectCast(model.GetDeclaredSymbol(identifier), ILocalSymbol)
        End Function

        Private Shared Function PublicElements(type As ITypeSymbol) As String
            Return String.Join(",", DirectCast(type, INamedTypeSymbol).TupleElements.Select(Function(e) e.NullableAnnotation.ToString()))
        End Function

        Private Shared Function InternalTuple(model As SemanticModel, expression As ExpressionSyntax) As TupleTypeSymbol
            Dim tuple = TryCast(PublicTypeProjection.Unwrap(model.GetTypeInfo(expression).Type), TupleTypeSymbol)
            Assert.NotNull(tuple)
            Return tuple
        End Function

        Private Shared Function InternalElements(model As SemanticModel, expression As ExpressionSyntax) As String
            Dim tuple = InternalTuple(model, expression)
            Return String.Join(",", Enumerable.Range(0, tuple.TupleElementTypes.Length).Select(Function(i) tuple.GetLogicalElementAnnotation(i).ToString()))
        End Function

        Private Shared Function Describe(diagnostics As ImmutableArray(Of Diagnostic)) As String()
            Return diagnostics.Where(Function(d) d.Severity <> DiagnosticSeverity.Hidden).
                Select(Function(d) (d.Location.GetLineSpan().StartLinePosition.Line + 1).ToString() & ":" & CType(d.Code, ERRID).ToString()).
                OrderBy(Function(s) s, StringComparer.Ordinal).ToArray()
        End Function
    End Class
End Namespace
