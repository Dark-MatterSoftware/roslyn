' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Concurrent
Imports System.Collections.Generic
Imports System.Collections.Immutable
Imports System.IO
Imports System.Linq
Imports System.Reflection.Metadata
Imports System.Reflection.PortableExecutable
Imports System.Threading.Tasks
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols.Retargeting
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-2O.1 (M.3 approach A): an identity use of a generic definition, such as Box(Of T?) or Box(Of T) inside
    ''' Box(Of T), owns its own annotations through a construction equal to the definition. The shared definition is
    ''' never written, so annotations do not depend on declaration order, query order, or concurrency.
    ''' </summary>
    Public Class NullableGenericNameOwnershipTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)

        Private Shared Function Fixture(reversed As Boolean) As String
            Dim members = New List(Of String) From {
                "    Public Function Self() As Box(Of T?)
        Return Me
    End Function
",
                "    Public Function Plain() As Box(Of T)
        Return Me
    End Function
",
                "    Public Function Nest() As Box(Of Box(Of T?))
        Return Nothing
    End Function
",
                "    Public Function Lst() As System.Collections.Generic.List(Of Box(Of T?))
        Return Nothing
    End Function
",
                "    Public Function Via() As Box(Of T?)
        Dim b As Box(Of T?) = Me
        Dim s = b.Self()
        Dim n = b.Nest()
        Dim l = b.Lst()
        Dim p = b.Plain()
        Dim g = Make(Of T)()
        Return s
    End Function
",
                "    Public Function Make(Of U As Class)() As Box(Of U?)
        Return Nothing
    End Function
"}
            Dim inner = New List(Of String) From {
                "        Public Function Own() As Inner(Of U?)
            Return Nothing
        End Function
",
                "        Public Function OwnPlain() As Inner(Of U)
            Return Nothing
        End Function
",
                "        Public Function OuterAnn() As Box(Of T?).Inner(Of U)
            Return Nothing
        End Function
",
                "        Public Function Both() As Box(Of T?).Inner(Of U?)
            Return Nothing
        End Function
",
                "        Public Function Neither() As Box(Of T).Inner(Of U)
            Return Nothing
        End Function
"}
            If reversed Then
                members.Reverse()
                inner.Reverse()
            End If

            Return "Public Class Box(Of T As Class)
    Public Value As T
" & String.Concat(members) & "    Public Class Inner(Of U As Class)
        Public Field As U
" & String.Concat(inner) & "    End Class
    Public Class Mid
        Public Function Up() As Box(Of T?).Mid
            Return Nothing
        End Function
    End Class
End Class
"
        End Function

        Private Shared Function Compile(source As String, Optional references As IEnumerable(Of MetadataReference) = Nothing, Optional options As NullableContextOptions = NullableContextOptions.Enable, Optional parseOptions As VisualBasicParseOptions = Nothing) As VisualBasicCompilation
            Return CreateCompilation(source, references:=references,
                                     options:=TestOptions.ReleaseDll.WithNullableContext(options).WithDeterministic(True),
                                     parseOptions:=If(parseOptions, VbNext))
        End Function

        Private Shared Function Levels(type As NamedTypeSymbol) As String
            Dim parts = New List(Of String)
            Dim current = type
            While current IsNot Nothing
                parts.Insert(0, current.Name & If(current.Arity > 0, "[" & String.Join(",", current.GetTypeArgumentNullableAnnotations()) & "]", ""))
                current = current.ContainingType
            End While

            Return String.Join(".", parts)
        End Function

        Private Shared Function Ret(type As NamedTypeSymbol, name As String) As NamedTypeSymbol
            Return DirectCast(type.GetMember(Of MethodSymbol)(name).ReturnType, NamedTypeSymbol)
        End Function

        Private Shared Function Stored(definition As NamedTypeSymbol) As String
            Return String.Join(",", definition.GetTypeArgumentNullableAnnotations())
        End Function

        Private Shared Function ReturnAttribute(image As ImmutableArray(Of Byte), typeName As String, methodName As String) As String
            Using pe = New PEReader(image)
                Dim reader = pe.GetMetadataReader()
                For Each typeHandle In reader.TypeDefinitions
                    Dim typeDefinition = reader.GetTypeDefinition(typeHandle)
                    If reader.GetString(typeDefinition.Name) <> typeName Then
                        Continue For
                    End If

                    For Each methodHandle In typeDefinition.GetMethods()
                        Dim method = reader.GetMethodDefinition(methodHandle)
                        If reader.GetString(method.Name) <> methodName Then
                            Continue For
                        End If

                        Dim result = "none"
                        For Each parameterHandle In method.GetParameters()
                            Dim parameter = reader.GetParameter(parameterHandle)
                            If parameter.SequenceNumber = 0 Then
                                For Each attributeHandle In parameter.GetCustomAttributes()
                                    result = BitConverter.ToString(reader.GetBlobBytes(reader.GetCustomAttribute(attributeHandle).Value))
                                Next
                            End If
                        Next

                        Return "sig=" & DecodeSignature(reader, method.Signature) & " attr=" & result
                    Next
                Next
            End Using

            Return "missing"
        End Function

        ''' <summary>
        ''' The signature blob with each TypeDefOrRef coded index replaced by the type's metadata name, so that two builds
        ''' whose TypeDef row numbers differ (an embedded NullableAttribute adds rows) compare by CLR identity.
        ''' </summary>
        Private Shared Function DecodeSignature(reader As MetadataReader, handle As BlobHandle) As String
            Dim blob = reader.GetBlobReader(handle)
            Dim parts = New List(Of String)()
            Dim header = blob.ReadSignatureHeader()
            parts.Add(header.RawValue.ToString("X2"))
            If header.IsGeneric Then
                parts.Add("g" & blob.ReadCompressedInteger())
            End If

            Dim count = blob.ReadCompressedInteger()
            parts.Add("n" & count)
            For i = 0 To count
                DecodeType(reader, blob, parts)
            Next

            Assert.Equal(0, blob.RemainingBytes)
            Return String.Join("-", parts)
        End Function

        Private Shared Sub DecodeType(reader As MetadataReader, ByRef blob As BlobReader, parts As List(Of String))
            Dim code = blob.ReadByte()
            parts.Add(code.ToString("X2"))
            Select Case code
                Case &H11, &H12 ' VALUETYPE, CLASS
                    parts.Add(TypeName(reader, blob.ReadTypeHandle()))
                Case &H13, &H1E ' VAR, MVAR
                    parts.Add(blob.ReadCompressedInteger().ToString())
                Case &H1D, &HF, &H10 ' SZARRAY, PTR, BYREF
                    DecodeType(reader, blob, parts)
                Case &H15 ' GENERICINST
                    parts.Add(blob.ReadByte().ToString("X2"))
                    parts.Add(TypeName(reader, blob.ReadTypeHandle()))
                    Dim arity = blob.ReadCompressedInteger()
                    parts.Add(arity.ToString())
                    For i = 1 To arity
                        DecodeType(reader, blob, parts)
                    Next
                Case &H1 To &HE, &H18, &H19, &H1C ' primitive element types
                Case Else
                    Throw New InvalidOperationException("Unexpected element type " & code.ToString("X2"))
            End Select
        End Sub

        Private Shared Function TypeName(reader As MetadataReader, handle As EntityHandle) As String
            Select Case handle.Kind
                Case HandleKind.TypeDefinition
                    Dim definition = reader.GetTypeDefinition(CType(handle, TypeDefinitionHandle))
                    Dim declaring = definition.GetDeclaringType()
                    Dim prefix = If(declaring.IsNil, reader.GetString(definition.Namespace) & ".", TypeName(reader, declaring) & "/")
                    Return "[" & prefix & reader.GetString(definition.Name) & "]"
                Case HandleKind.TypeReference
                    Dim reference = reader.GetTypeReference(CType(handle, TypeReferenceHandle))
                    Return "[" & reader.GetString(reference.Namespace) & "." & reader.GetString(reference.Name) & "]"
                Case Else
                    Throw New InvalidOperationException("Unexpected handle kind " & handle.Kind.ToString())
            End Select
        End Function

        Private Shared Function AttributeOnly(value As String) As String
            Return value.Substring(value.IndexOf("attr=", StringComparison.Ordinal))
        End Function

        Private Shared Function SignatureOnly(value As String) As String
            Return value.Substring(0, value.IndexOf(" attr=", StringComparison.Ordinal))
        End Function

        Private Shared Function Emit(compilation As VisualBasicCompilation) As ImmutableArray(Of Byte)
            Dim stream = New MemoryStream()
            Dim result = compilation.Emit(stream)
            Assert.True(result.Success, String.Join(" ", result.Diagnostics))
            Return ImmutableArray.Create(stream.ToArray())
        End Function

        Private Shared ReadOnly s_expectedSource As String() = {
            "Self=Box[Annotated]",
            "Plain=Box[NotAnnotated]",
            "Nest=Box[NotAnnotated]",
            "Lst=List[NotAnnotated]",
            "Own=Box[None].Inner[Annotated]",
            "OwnPlain=Box[None].Inner[NotAnnotated]",
            "OuterAnn=Box[Annotated].Inner[NotAnnotated]",
            "Both=Box[Annotated].Inner[Annotated]",
            "Neither=Box[NotAnnotated].Inner[NotAnnotated]",
            "Up=Box[Annotated].Mid"}

        Private Shared Function Describe(compilation As VisualBasicCompilation, order As IEnumerable(Of String)) As String()
            Dim box = compilation.GetTypeByMetadataName("Box`1")
            Dim inner = compilation.GetTypeByMetadataName("Box`1+Inner`1")
            Dim mid = compilation.GetTypeByMetadataName("Box`1+Mid")
            Dim results = New Dictionary(Of String, String)
            For Each name In order
                Dim owner = If({"Own", "OwnPlain", "OuterAnn", "Both", "Neither"}.Contains(name), inner, If(name = "Up", mid, box))
                results(name) = name & "=" & Levels(Ret(owner, name))
            Next

            Return s_expectedSource.Select(Function(e) results(e.Substring(0, e.IndexOf("="c)))).ToArray()
        End Function

        Private Shared ReadOnly s_queryOrder As String() = {"Self", "Plain", "Nest", "Lst", "Own", "OwnPlain", "OuterAnn", "Both", "Neither", "Up"}

        <Theory>
        <InlineData(False, False)>
        <InlineData(False, True)>
        <InlineData(True, False)>
        <InlineData(True, True)>
        Public Sub SourceIdentityUses_OwnTheirAnnotations_InEveryDeclarationAndQueryOrder(reversedDeclarations As Boolean, reversedQueries As Boolean)
            Dim compilation = Compile(Fixture(reversedDeclarations))
            Dim box = compilation.GetTypeByMetadataName("Box`1")
            Dim inner = compilation.GetTypeByMetadataName("Box`1+Inner`1")
            Assert.Equal("None", Stored(box))
            Dim order = If(reversedQueries, Enumerable.Reverse(s_queryOrder), s_queryOrder)
            Assert.Equal(s_expectedSource, Describe(compilation, order))
            Assert.Equal("None", Stored(box))
            Assert.Equal("None", Stored(inner))

            ' Nested type arguments own their annotations too.
            Assert.Equal("Box[Annotated]", Levels(DirectCast(Ret(box, "Nest").TypeArgumentsNoUseSiteDiagnostics.Single(), NamedTypeSymbol)))
            Assert.Equal("Box[Annotated]", Levels(DirectCast(Ret(box, "Lst").TypeArgumentsNoUseSiteDiagnostics.Single(), NamedTypeSymbol)))

            ' Only the expected nullable diagnostics: a Nothing return from a non-nullable signature.
            compilation.AssertNoErrors()
            Assert.Equal("None", Stored(box))
        End Sub

        <Fact>
        Public Sub IdentityConstructions_AreDistinctSymbolsEqualToTheDefinition()
            Dim compilation = Compile(Fixture(False))
            Dim box = compilation.GetTypeByMetadataName("Box`1")
            Dim inner = compilation.GetTypeByMetadataName("Box`1+Inner`1")
            Dim mid = compilation.GetTypeByMetadataName("Box`1+Mid")
            For Each pair In {(box, Ret(box, "Self")), (box, Ret(box, "Plain")), (inner, Ret(inner, "Own")), (inner, Ret(inner, "Both")), (inner, Ret(inner, "Neither")), (mid, Ret(mid, "Up"))}
                Dim definition = pair.Item1
                Dim use = pair.Item2
                Assert.NotSame(definition, use)
                Assert.False(use.IsDefinition)
                Assert.Same(definition, use.OriginalDefinition)
                For Each compareKind In {TypeCompareKind.ConsiderEverything, TypeCompareKind.AllIgnoreOptionsForVB}
                    Assert.True(use.Equals(definition, compareKind))
                    Assert.True(definition.Equals(use, compareKind))
                Next

                Assert.Equal(definition.GetHashCode(), use.GetHashCode())
                Assert.True(SymbolEqualityComparer.Default.Equals(DirectCast(use, INamedTypeSymbol), DirectCast(definition, INamedTypeSymbol)))
                Assert.Equal(SymbolEqualityComparer.Default.GetHashCode(DirectCast(use, INamedTypeSymbol)), SymbolEqualityComparer.Default.GetHashCode(DirectCast(definition, INamedTypeSymbol)))
                Assert.Equal(definition.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), use.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat))
            Next

            ' A non-identity construction stays a different type.
            Dim nest = Ret(box, "Nest")
            Assert.False(nest.Equals(box, TypeCompareKind.ConsiderEverything))
            Assert.False(box.Equals(nest, TypeCompareKind.ConsiderEverything))
        End Sub

        <Fact>
        Public Sub IncludeNullabilityEquality_SeparatesAnnotatedAndUnannotatedUses()
            Dim compilation = Compile("
Public Class Box(Of T As Class)
    Public Function A1() As Box(Of T?)
        Return Me
    End Function
    Public Function A2() As Box(Of T?)
        Return Me
    End Function
    Public Function P1() As Box(Of T)
        Return Me
    End Function
    Public Function P2() As Box(Of T)
        Return Me
    End Function
End Class
")
            Dim box = DirectCast(compilation.GetTypeByMetadataName("Box`1"), INamedTypeSymbol)
            Dim r = Function(name As String) DirectCast(DirectCast(box.GetMembers(name).Single(), IMethodSymbol).ReturnType, INamedTypeSymbol)
            Dim comparer = SymbolEqualityComparer.IncludeNullability
            Assert.True(comparer.Equals(r("A1"), r("A2")))
            Assert.Equal(comparer.GetHashCode(r("A1")), comparer.GetHashCode(r("A2")))
            Assert.True(comparer.Equals(r("P1"), r("P2")))
            Assert.Equal(comparer.GetHashCode(r("P1")), comparer.GetHashCode(r("P2")))
            Assert.False(comparer.Equals(r("A1"), r("P1")))
            Assert.True(SymbolEqualityComparer.Default.Equals(r("A1"), r("P1")))
            Assert.Equal(SymbolEqualityComparer.Default.GetHashCode(r("A1")), SymbolEqualityComparer.Default.GetHashCode(r("P1")))

            ' The public projections are immutable and report the annotations of their own use.
            Assert.Equal({CodeAnalysis.NullableAnnotation.Annotated}, r("A1").TypeArgumentNullableAnnotations.ToArray())
            Assert.Equal({CodeAnalysis.NullableAnnotation.NotAnnotated}, r("P1").TypeArgumentNullableAnnotations.ToArray())
            Assert.Equal({CodeAnalysis.NullableAnnotation.None}, box.TypeArgumentNullableAnnotations.ToArray())
        End Sub

        <Fact>
        Public Sub Emit_IsIndependentOfOrder_AndKeepsTheClrSignature()
            Dim methods = {"Box`1:Self", "Box`1:Plain", "Box`1:Nest", "Box`1:Lst", "Inner`1:Own", "Inner`1:OwnPlain", "Inner`1:OuterAnn", "Inner`1:Both", "Inner`1:Neither", "Mid:Up"}
            Dim images = New List(Of String())
            Dim signatures = New List(Of String())
            For Each reversed In {False, True}
                For Each queryFirst In {False, True}
                    Dim compilation = Compile(Fixture(reversed))
                    If queryFirst Then
                        Describe(compilation, Enumerable.Reverse(s_queryOrder))
                    End If

                    Dim image = Emit(compilation)
                    images.Add(methods.Select(Function(m) m & " " & AttributeOnly(ReturnAttribute(image, m.Split(":"c)(0), m.Split(":"c)(1)))).ToArray())
                    signatures.Add(methods.Select(Function(m) SignatureOnly(ReturnAttribute(image, m.Split(":"c)(0), m.Split(":"c)(1)))).ToArray())
                Next
            Next

            For Each image In images
                Assert.Equal(images(0), image)
            Next

            Assert.Equal({
                "Box`1:Self attr=01-00-02-00-00-00-01-02-00-00",
                "Box`1:Plain attr=01-00-01-00-00",
                "Box`1:Nest attr=01-00-03-00-00-00-01-01-02-00-00",
                "Box`1:Lst attr=01-00-03-00-00-00-01-01-02-00-00",
                "Inner`1:Own attr=01-00-03-00-00-00-01-00-02-00-00",
                "Inner`1:OwnPlain attr=01-00-03-00-00-00-01-00-01-00-00",
                "Inner`1:OuterAnn attr=01-00-03-00-00-00-01-02-01-00-00",
                "Inner`1:Both attr=01-00-03-00-00-00-01-02-02-00-00",
                "Inner`1:Neither attr=01-00-01-00-00",
                "Mid:Up attr=01-00-02-00-00-00-01-02-00-00"}, images(0))

            ' The CLR signatures are those of the same source without nullable annotations.
            Dim legacy = Emit(Compile(Fixture(False).Replace("?", ""), options:=NullableContextOptions.Disable))
            Dim legacySignatures = methods.Select(Function(m) SignatureOnly(ReturnAttribute(legacy, m.Split(":"c)(0), m.Split(":"c)(1)))).ToArray()
            For Each emitted In signatures
                Assert.Equal(legacySignatures, emitted)
            Next

            Assert.All(methods.Select(Function(m) ReturnAttribute(legacy, m.Split(":"c)(0), m.Split(":"c)(1))), Sub(x) Assert.EndsWith(" attr=none", x))
        End Sub

        <Fact>
        Public Sub PeIdentityUses_RoundTrip_InSeparateCompilationsSharingTheReference()
            Dim image = Emit(Compile(Fixture(False)))
            Dim reference = MetadataReference.CreateFromImage(image)
            For Each reversedQueries In {False, True}
                Dim importer = Compile("Public Class Importer : End Class", references:={reference})
                Dim box = importer.GetTypeByMetadataName("Box`1")
                Dim inner = importer.GetTypeByMetadataName("Box`1+Inner`1")
                Assert.IsAssignableFrom(Of Microsoft.CodeAnalysis.VisualBasic.Symbols.Metadata.PE.PENamedTypeSymbol)(box)
                Dim order = If(reversedQueries, Enumerable.Reverse(s_queryOrder), s_queryOrder)
                Assert.Equal(s_expectedSource, Describe(importer, order))
                Assert.Equal("Box[Annotated]", Levels(DirectCast(Ret(box, "Nest").TypeArgumentsNoUseSiteDiagnostics.Single(), NamedTypeSymbol)))
                Assert.Equal("Box[Annotated]", Levels(DirectCast(Ret(box, "Lst").TypeArgumentsNoUseSiteDiagnostics.Single(), NamedTypeSymbol)))
                Assert.Equal("None", Stored(box))
                Assert.Equal("None", Stored(inner))
                Assert.True(Ret(box, "Self").Equals(box, TypeCompareKind.ConsiderEverything))
                Assert.True(box.Equals(Ret(box, "Self"), TypeCompareKind.ConsiderEverything))
                Assert.Equal(box.GetHashCode(), Ret(box, "Self").GetHashCode())
            Next

            ' A re-emitted import keeps the same attributes.
            Dim reemit = Emit(Compile("
Public Class Consumer
    Public Function Get1(b As Box(Of String)) As Box(Of String?)
        Return b.Self()
    End Function
End Class", references:={reference}))
            Assert.Equal("attr=01-00-02-00-00-00-01-02-00-00", AttributeOnly(ReturnAttribute(reemit, "Consumer", "Get1")))
        End Sub

        <Fact>
        Public Sub ImportedIdentityDisplay_FollowsTheApprovedDisplayContract()
            Dim reference = MetadataReference.CreateFromImage(Emit(Compile(Fixture(False))))
            Dim importer = Compile("
Public Class Importer
    Public Sub M(b As Box(Of String))
        Dim x = b
    End Sub
End Class", references:={reference})
            Dim box = importer.GetTypeByMetadataName("Box`1")
            Dim self = DirectCast(Ret(box, "Self"), ITypeSymbol)
            Dim format = SymbolDisplayFormat.MinimallyQualifiedFormat.AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier)
            ' Parameterless metadata display without an applicable VB.Next compilation does not invent "?" (VB-030).
            Assert.Equal("Box(Of T)", self.ToDisplayString(format))
            ' With the importing VB.Next compilation as context, the stored annotation is shown.
            Dim tree = importer.SyntaxTrees.Single()
            Dim model = importer.GetSemanticModel(tree)
            Dim position = tree.GetText().ToString().IndexOf("Dim x", StringComparison.Ordinal)
            Assert.Equal("Box(Of T?)", self.ToMinimalDisplayString(model, position, format))
            Assert.Equal({CodeAnalysis.NullableAnnotation.Annotated}, DirectCast(self, INamedTypeSymbol).TypeArgumentNullableAnnotations.ToArray())
        End Sub

        <Fact>
        Public Sub MemberAccessThroughAnIdentityReceiver_KeepsEachMembersAnnotations()
            Dim compilation = Compile(Fixture(False))
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim local = Function(name As String) DirectCast(DirectCast(model.GetDeclaredSymbol(tree.GetRoot().DescendantNodes().OfType(Of ModifiedIdentifierSyntax)().Single(Function(n) n.Identifier.ValueText = name)), ILocalSymbol).Type, INamedTypeSymbol)
            Assert.Equal({CodeAnalysis.NullableAnnotation.Annotated}, local("s").TypeArgumentNullableAnnotations.ToArray())
            Assert.Equal({CodeAnalysis.NullableAnnotation.NotAnnotated}, local("p").TypeArgumentNullableAnnotations.ToArray())
            Assert.Equal({CodeAnalysis.NullableAnnotation.Annotated}, DirectCast(local("n").TypeArguments.Single(), INamedTypeSymbol).TypeArgumentNullableAnnotations.ToArray())
            Assert.Equal({CodeAnalysis.NullableAnnotation.Annotated}, DirectCast(local("l").TypeArguments.Single(), INamedTypeSymbol).TypeArgumentNullableAnnotations.ToArray())
            ' Box(Of U?) with U replaced by T inside Box(Of T) becomes an identity use that keeps the annotation.
            Assert.Equal({CodeAnalysis.NullableAnnotation.Annotated}, local("g").TypeArgumentNullableAnnotations.ToArray())
            Assert.Equal("None", Stored(compilation.GetTypeByMetadataName("Box`1")))
        End Sub

        <Fact>
        Public Sub IdentityUses_WorkWithLookupConstraintsInferenceAndOverriding()
            Dim compilation = Compile("
Public Class Box(Of T As Class)
    Private Secret As T?
    Protected Shared Count As Integer
    Public Function Pick(Of X)(a As X, b As X) As X
        Return a
    End Function
    Public Sub Need(Of V As Box(Of T))(value As V)
    End Sub
    Public Function Run() As Integer
        Dim b As Box(Of T?) = Me
        Dim c As Box(Of T) = b
        Dim secret = b.Secret
        Dim picked = Pick(Me, b)
        Need(Me)
        Need(b)
        Need(c)
        Return Box(Of T?).Count + If(picked Is c, 1, 0)
    End Function
    Public MustInherit Class Base
        Public MustOverride Function F() As Box(Of T?)
        Public MustOverride Sub G(value As Box(Of T))
    End Class
    Public Class Derived
        Inherits Base
        Public Overrides Function F() As Box(Of T?)
            Throw New System.NotSupportedException()
        End Function
        Public Overrides Sub G(value As Box(Of T))
        End Sub
    End Class
    Public Interface IHas
        Function H() As Box(Of T?)
    End Interface
    Public Class Impl
        Implements IHas
        Public Function H() As Box(Of T?) Implements IHas.H
            Throw New System.NotSupportedException()
        End Function
    End Class
End Class
")
            CompilationUtils.AssertTheseDiagnostics(compilation, <expected></expected>)
            Dim derived = compilation.GetTypeByMetadataName("Box`1+Derived")
            Assert.NotNull(derived.GetMember(Of MethodSymbol)("F").OverriddenMethod)
            Assert.NotNull(derived.GetMember(Of MethodSymbol)("G").OverriddenMethod)
            Assert.Single(compilation.GetTypeByMetadataName("Box`1+Impl").GetMember(Of MethodSymbol)("H").ExplicitInterfaceImplementations)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim picked = DirectCast(model.GetDeclaredSymbol(tree.GetRoot().DescendantNodes().OfType(Of ModifiedIdentifierSyntax)().Single(Function(n) n.Identifier.ValueText = "picked")), ILocalSymbol)
            Assert.True(SymbolEqualityComparer.Default.Equals(picked.Type, compilation.GetTypeByMetadataName("Box`1")))
            Assert.Equal("None", Stored(compilation.GetTypeByMetadataName("Box`1")))
            CompileAndVerify(compilation)
        End Sub

        <Fact>
        Public Sub RetargetedIdentityUses_KeepTheirAnnotations()
            Dim compilation = Compile(Fixture(False))
            Dim sourceAssembly = DirectCast(compilation.SourceModule.ContainingAssembly, SourceAssemblySymbol)
            Dim retargeting = New RetargetingAssemblySymbol(sourceAssembly, isLinked:=False)
            retargeting.SetCorLibrary(sourceAssembly.CorLibrary)
            Dim box = retargeting.GlobalNamespace.GetTypeMembers("Box").Single()
            Assert.IsType(Of RetargetingNamedTypeSymbol)(box)
            Dim inner = box.GetTypeMembers("Inner").Single()
            Assert.Equal("Box[Annotated]", Levels(Ret(box, "Self")))
            Assert.Equal("Box[NotAnnotated]", Levels(Ret(box, "Plain")))
            Assert.Equal("Box[None].Inner[Annotated]", Levels(Ret(inner, "Own")))
            Assert.Equal("Box[Annotated].Inner[Annotated]", Levels(Ret(inner, "Both")))
            Assert.True(Ret(box, "Self").Equals(box, TypeCompareKind.ConsiderEverything))
            Assert.True(box.Equals(Ret(box, "Self"), TypeCompareKind.ConsiderEverything))
            Assert.Equal("None", Stored(box))
            Assert.Equal("None", Stored(compilation.GetTypeByMetadataName("Box`1")))
        End Sub

        <Fact>
        Public Sub ConcurrentQueries_GiveTheSameAnnotations_AndNeverWriteTheDefinition()
            Dim outcomes = New ConcurrentBag(Of String)
            For k = 0 To 7
                Dim compilation = Compile(Fixture(k Mod 2 = 0))
                Dim box = compilation.GetTypeByMetadataName("Box`1")
                Parallel.For(0, 8, Sub(i)
                                       Dim order = If(i Mod 2 = 0, s_queryOrder, Enumerable.Reverse(s_queryOrder))
                                       outcomes.Add(String.Join(" ", Describe(compilation, order)))
                                   End Sub)
                outcomes.Add("stored=" & Stored(box))
            Next

            Assert.Equal(New HashSet(Of String) From {String.Join(" ", s_expectedSource), "stored=None"}, New HashSet(Of String)(outcomes))
        End Sub

        <Theory>
        <InlineData(LanguageVersion.VisualBasic17_13, NullableContextOptions.Disable)>
        <InlineData(LanguageVersion.VbNext, NullableContextOptions.Disable)>
        Public Sub LegacyAndDisabled_CreateNoIdentityConstructions(version As LanguageVersion, context As NullableContextOptions)
            Dim source = "
Public Class Box(Of T As Class)
    Public Function Plain() As Box(Of T)
        Return Me
    End Function
    Public Class Inner(Of U As Class)
        Public Function Own() As Inner(Of U)
            Return Nothing
        End Function
    End Class
End Class
"
            Dim compilation = Compile(source, options:=context, parseOptions:=TestOptions.Regular.WithLanguageVersion(version))
            compilation.AssertTheseDiagnostics(<expected></expected>)
            Dim box = compilation.GetTypeByMetadataName("Box`1")
            Assert.Same(box, Ret(box, "Plain"))
            Dim inner = compilation.GetTypeByMetadataName("Box`1+Inner`1")
            Assert.Same(inner, Ret(inner, "Own"))
            Dim image = Emit(compilation)
            Assert.Equal("attr=none", AttributeOnly(ReturnAttribute(image, "Box`1", "Plain")))
        End Sub

    End Class

End Namespace
