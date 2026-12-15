' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Concurrent
Imports System.Threading.Tasks
Imports Microsoft.CodeAnalysis.CSharp
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols.Metadata.PE
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' MI-1: importing a type with nullable metadata whose base type is a generic instantiation over the type itself
    ''' (or over a type whose base is still being resolved) must not recurse through declared-base resolution.
    ''' On a compiler without the correction these tests terminate the test host with a stack overflow, so the
    ''' tests-first RED evidence for MI-1 is collected in isolated vbc child processes (t517u evidence), not here.
    ''' </summary>
    Public Class NullableMetadataSelfReferentialBaseTests
        Inherits BasicTestBase

        Private Shared ReadOnly CSharpPreview As CSharpParseOptions = CSharpParseOptions.Default.WithLanguageVersion(Microsoft.CodeAnalysis.CSharp.LanguageVersion.Preview)

        Private Const LibrarySource As String = "#nullable enable
using System;
using System.Collections.Generic;

namespace Mi1
{
    public class Anchor<T> where T : Anchor<T> { public T? Peer; }
    public class Dimension : Anchor<Dimension> { }
    public class AxisAnchor<T> : Anchor<T> where T : AxisAnchor<T> { }
    public class XAxis : AxisAnchor<XAxis> { }
    public class YAxis : AxisAnchor<YAxis> { }
    public class Box<T> { public T? Value; }
    public class Host { public class Inner : Box<Host.Inner> { } }
    public class GHost<U> { public class Inner : Box<GHost<U>.Inner> { } }
    public class CrossA : Box<CrossB> { }
    public class CrossB : Box<CrossA> { }
    public interface IAnchor<T> { T? Get(); }
    public class Both : Box<Both>, IAnchor<Both> { public Both? Get() => null; }
    public struct SelfEq : IEquatable<SelfEq>, IAnchor<SelfEq> { public bool Equals(SelfEq other) => true; public SelfEq Get() => default; }
    public class WithStruct : Box<SelfEq> { }
    public class WithGenStruct : Box<KeyValuePair<int, string?>> { }
    public class WithNullableStruct : Box<int?> { }
    public enum Color { Red }
    public class WithEnum : Box<Color> { }
    public class Plain : Box<string?> { }
}
"

        Private Shared ReadOnly LanguageVersions As LanguageVersion() = {LanguageVersion.VisualBasic17_13, LanguageVersion.VbNext}
        Private Shared ReadOnly NullableModes As NullableContextOptions() = {NullableContextOptions.Disable, NullableContextOptions.Annotations, NullableContextOptions.Warnings, NullableContextOptions.Enable}

        Private Const ConsumerSource As String = "
Public Class Consumer
    Public Shared Function Self(x As Mi1.Dimension) As Mi1.Anchor(Of Mi1.Dimension)
        Return x
    End Function
    Public Shared Function XAxis(x As Mi1.XAxis) As Mi1.AxisAnchor(Of Mi1.XAxis)
        Return x
    End Function
    Public Shared Function YAxis(x As Mi1.YAxis) As Mi1.Anchor(Of Mi1.YAxis)
        Return x
    End Function
    Public Shared Function Nested(x As Mi1.Host.Inner) As Mi1.Box(Of Mi1.Host.Inner)
        Return x
    End Function
    Public Shared Function NestedGeneric(x As Mi1.GHost(Of Integer).Inner) As Mi1.Box(Of Mi1.GHost(Of Integer).Inner)
        Return x
    End Function
    Public Shared Function Cross(x As Mi1.CrossA) As Mi1.Box(Of Mi1.CrossB)
        Return x
    End Function
    Public Shared Function BaseAndInterface(x As Mi1.Both) As Mi1.IAnchor(Of Mi1.Both)
        Return x
    End Function
    Public Shared Function StructInterface(x As Mi1.SelfEq) As System.IEquatable(Of Mi1.SelfEq)
        Return x
    End Function
    Public Shared Function EnumArgument(x As Mi1.WithEnum) As Mi1.Box(Of Mi1.Color)
        Return x
    End Function
End Class
"

        Private Function CompileLibrary(nullable As Boolean) As MetadataReference
            Dim source = If(nullable, LibrarySource, LibrarySource.Replace("#nullable enable", ""))
            Dim options = New CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary).WithNullableContextOptions(If(nullable, NullableContextOptions.Enable, NullableContextOptions.Disable))
            Dim compilation = CreateCSharpCompilation(source, parseOptions:=CSharpPreview, compilationOptions:=options, referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Mscorlib40))
            Dim errors = compilation.GetDiagnostics().Where(Function(d) d.Severity = DiagnosticSeverity.Error).ToArray()
            Assert.True(errors.Length = 0, String.Join(Environment.NewLine, errors.Select(Function(d) d.ToString())))
            Return compilation.EmitToImageReference()
        End Function

        Private Function Consume(reference As MetadataReference, language As LanguageVersion, nullable As NullableContextOptions, Optional source As String = ConsumerSource) As VisualBasicCompilation
            Return CreateCompilation(source, references:={reference}, options:=TestOptions.ReleaseDll.WithNullableContext(nullable), parseOptions:=TestOptions.Regular.WithLanguageVersion(language), targetFramework:=TargetFramework.Mscorlib40)
        End Function

        Private Shared Function BaseOf(compilation As VisualBasicCompilation, metadataName As String) As INamedTypeSymbol
            Return DirectCast(compilation.GetTypeByMetadataName(metadataName), INamedTypeSymbol).BaseType
        End Function

        <Fact>
        Public Sub SelfReferentialBase_AllLanguageVersionsAndNullableModes_Compile()
            Dim reference = CompileLibrary(nullable:=True)
            For Each language In LanguageVersions
                For Each nullable In NullableModes
                    Dim compilation = Consume(reference, language, nullable)
                    Dim errors = compilation.GetDiagnostics().Where(Function(d) d.Severity = DiagnosticSeverity.Error).ToArray()
                    If language = LanguageVersion.VbNext OrElse nullable = NullableContextOptions.Disable Then
                        Assert.True(errors.Length = 0, language.ToString() & "/" & nullable.ToString() & ": " & String.Join(Environment.NewLine, errors.Select(Function(d) d.ToString())))
                    End If
                    Dim emitted = compilation.Emit(New IO.MemoryStream())
                    If errors.Length = 0 Then
                        Assert.True(emitted.Success)
                    End If
                Next
            Next
        End Sub

        <Fact>
        Public Sub SelfReferentialBase_BaseTypesAndAnnotationsArePreserved()
            Dim compilation = Consume(CompileLibrary(nullable:=True), LanguageVersion.VbNext, NullableContextOptions.Enable)

            Dim dimension = compilation.GetTypeByMetadataName("Mi1.Dimension")
            Dim anchorOfDimension = BaseOf(compilation, "Mi1.Dimension")
            Assert.Equal("Mi1.Anchor(Of Mi1.Dimension)", anchorOfDimension.ToTestDisplayString())
            Assert.True(anchorOfDimension.TypeArguments(0).Equals(dimension))
            Assert.Equal(NullableAnnotation.NotAnnotated, anchorOfDimension.TypeArgumentNullableAnnotations(0))
            Assert.Equal(TypeKind.Class, dimension.TypeKind)
            Assert.False(dimension.IsValueType)
            Assert.Equal(NullableAnnotation.Annotated, DirectCast(anchorOfDimension.GetMembers("Peer").Single(), IFieldSymbol).NullableAnnotation)

            Dim xBase = BaseOf(compilation, "Mi1.XAxis")
            Assert.Equal("Mi1.AxisAnchor(Of Mi1.XAxis)", xBase.ToTestDisplayString())
            Assert.Equal(NullableAnnotation.NotAnnotated, xBase.TypeArgumentNullableAnnotations(0))
            Assert.Equal("Mi1.Anchor(Of Mi1.XAxis)", xBase.BaseType.ToTestDisplayString())
            Dim yBase = BaseOf(compilation, "Mi1.YAxis")
            Assert.Equal(NullableAnnotation.NotAnnotated, yBase.TypeArgumentNullableAnnotations(0))

            Dim nestedBase = BaseOf(compilation, "Mi1.Host+Inner")
            Assert.Equal("Mi1.Box(Of Mi1.Host.Inner)", nestedBase.ToTestDisplayString())
            Assert.Equal(NullableAnnotation.NotAnnotated, nestedBase.TypeArgumentNullableAnnotations(0))
            Dim genericNestedBase = BaseOf(compilation, "Mi1.GHost`1+Inner")
            Assert.Equal("Mi1.Box(Of Mi1.GHost(Of U).Inner)", genericNestedBase.ToTestDisplayString())

            Dim crossA = BaseOf(compilation, "Mi1.CrossA")
            Dim crossB = BaseOf(compilation, "Mi1.CrossB")
            Assert.Equal("Mi1.Box(Of Mi1.CrossB)", crossA.ToTestDisplayString())
            Assert.Equal("Mi1.Box(Of Mi1.CrossA)", crossB.ToTestDisplayString())
            Assert.Equal(NullableAnnotation.NotAnnotated, crossA.TypeArgumentNullableAnnotations(0))
            Assert.Equal(NullableAnnotation.NotAnnotated, crossB.TypeArgumentNullableAnnotations(0))

            Dim both = compilation.GetTypeByMetadataName("Mi1.Both")
            Assert.Equal("Mi1.Box(Of Mi1.Both)", both.BaseTypeNoUseSiteDiagnostics.ToTestDisplayString())
            Dim bothInterface = DirectCast(both.InterfacesNoUseSiteDiagnostics.Single(), INamedTypeSymbol)
            Assert.Equal("Mi1.IAnchor(Of Mi1.Both)", bothInterface.ToTestDisplayString())
            Assert.Equal(NullableAnnotation.NotAnnotated, bothInterface.TypeArgumentNullableAnnotations(0))

            Dim plainBase = BaseOf(compilation, "Mi1.Plain")
            Assert.Equal(NullableAnnotation.Annotated, plainBase.TypeArgumentNullableAnnotations(0))
        End Sub

        <Fact>
        Public Sub ValueTypesEnumsAndGenericValueTypes_KeepTheirKinds()
            Dim compilation = Consume(CompileLibrary(nullable:=True), LanguageVersion.VbNext, NullableContextOptions.Enable)

            Dim selfEq = compilation.GetTypeByMetadataName("Mi1.SelfEq")
            Assert.Equal(TypeKind.Structure, selfEq.TypeKind)
            Assert.True(selfEq.IsValueType)
            Assert.Equal(2, selfEq.InterfacesNoUseSiteDiagnostics.Length)
            Assert.Equal(TypeKind.Enum, compilation.GetTypeByMetadataName("Mi1.Color").TypeKind)

            Dim withStruct = BaseOf(compilation, "Mi1.WithStruct")
            Assert.Equal(TypeKind.Structure, withStruct.TypeArguments(0).TypeKind)
            Assert.Equal(NullableAnnotation.None, withStruct.TypeArgumentNullableAnnotations(0))
            Dim withEnum = BaseOf(compilation, "Mi1.WithEnum")
            Assert.Equal(TypeKind.Enum, withEnum.TypeArguments(0).TypeKind)
            Assert.Equal(NullableAnnotation.None, withEnum.TypeArgumentNullableAnnotations(0))
            Dim withNullable = BaseOf(compilation, "Mi1.WithNullableStruct")
            Assert.Equal(SpecialType.System_Nullable_T, withNullable.TypeArguments(0).OriginalDefinition.SpecialType)
            Dim withGeneric = BaseOf(compilation, "Mi1.WithGenStruct")
            Dim pair = DirectCast(withGeneric.TypeArguments(0), INamedTypeSymbol)
            Assert.Equal(TypeKind.Structure, pair.TypeKind)
            Assert.Equal(NullableAnnotation.Annotated, pair.TypeArgumentNullableAnnotations(1))
        End Sub

        <Fact>
        Public Sub ObliviousMetadata_HasNoAnnotations()
            Dim compilation = Consume(CompileLibrary(nullable:=False), LanguageVersion.VbNext, NullableContextOptions.Enable)
            compilation.AssertNoErrors()
            Dim anchorOfDimension = BaseOf(compilation, "Mi1.Dimension")
            Assert.Equal("Mi1.Anchor(Of Mi1.Dimension)", anchorOfDimension.ToTestDisplayString())
            Assert.Equal(NullableAnnotation.None, anchorOfDimension.TypeArgumentNullableAnnotations(0))
        End Sub

        <Fact>
        Public Sub MissingBaseAssembly_DoesNotRecurse()
            Dim baseLibrary = CreateCSharpCompilation("#nullable enable
public class Box<T> { public T? Value; }", parseOptions:=CSharpPreview, compilationOptions:=New CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary).WithNullableContextOptions(NullableContextOptions.Enable), referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Mscorlib40), assemblyName:="Mi1MissingBase")
            Dim derivedLibrary = CreateCSharpCompilation("#nullable enable
public class Derived : Box<Derived> { }", parseOptions:=CSharpPreview, compilationOptions:=New CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary).WithNullableContextOptions(NullableContextOptions.Enable), referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Mscorlib40).Concat({baseLibrary.EmitToImageReference()}), assemblyName:="Mi1Derived")
            Dim compilation = Consume(derivedLibrary.EmitToImageReference(), LanguageVersion.VbNext, NullableContextOptions.Enable, source:="")
            Dim derived = compilation.GetTypeByMetadataName("Derived")
            Assert.Equal(TypeKind.Class, derived.TypeKind)
            Assert.False(derived.IsValueType)
            Assert.NotNull(derived.BaseTypeNoUseSiteDiagnostics)
            Assert.Equal(TypeKind.Error, derived.BaseTypeNoUseSiteDiagnostics.TypeKind)
        End Sub

        <Fact>
        Public Sub RepeatedAndConcurrentImport_AreConsistent()
            Dim reference = CompileLibrary(nullable:=True)
            Dim results = New ConcurrentBag(Of String)()
            Parallel.For(0, 8, Sub(i)
                                   Dim compilation = Consume(reference, LanguageVersion.VbNext, NullableContextOptions.Enable)
                                   Dim names = {"Mi1.Dimension", "Mi1.CrossB", "Mi1.CrossA", "Mi1.XAxis", "Mi1.Both"}
                                   Dim parts = New List(Of String)()
                                   Parallel.ForEach(names, Sub(name)
                                                               Dim b = BaseOf(compilation, name)
                                                               SyncLock parts
                                                                   parts.Add(name & ":" & b.ToTestDisplayString() & ":" & b.TypeArgumentNullableAnnotations(0).ToString())
                                                               End SyncLock
                                                           End Sub)
                                   parts.Sort(StringComparer.Ordinal)
                                   results.Add(String.Join("|", parts))
                               End Sub)
            Assert.Equal(1, results.Distinct().Count())
            Assert.Contains("Mi1.Dimension:Mi1.Anchor(Of Mi1.Dimension):NotAnnotated", results.First())
        End Sub

        <Fact>
        Public Sub ValueTypeClassificationWithoutDeclaredBase_MatchesTypeKind()
            Dim compilation = Consume(CompileLibrary(nullable:=True), LanguageVersion.VbNext, NullableContextOptions.Enable)
            Dim checkedCount = 0
            Dim types = New List(Of NamedTypeSymbol)()
            types.AddRange(compilation.GlobalNamespace.GetNamespaceMembers().Single(Function(n) n.Name = "Mi1").GetTypeMembers())
            types.AddRange(compilation.GetSpecialType(SpecialType.System_Object).ContainingNamespace.GetTypeMembers())
            For Each typeSymbol In types
                Dim peType = TryCast(typeSymbol, PENamedTypeSymbol)
                If peType Is Nothing Then
                    Continue For
                End If
                ' Fresh compilation per symbol is not needed: the classification never reads the cached declared base.
                Dim beforeResolution = peType.IsValueTypeWithoutDeclaredBaseResolution()
                Assert.Equal(typeSymbol.IsValueType, beforeResolution)
                Assert.Equal(typeSymbol.IsValueType, peType.IsValueTypeWithoutDeclaredBaseResolution())
                checkedCount += 1
            Next
            Assert.True(checkedCount > 50, "checked " & checkedCount)
        End Sub

    End Class

End Namespace
