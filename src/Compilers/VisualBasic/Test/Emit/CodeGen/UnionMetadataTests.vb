' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis.CSharp
Imports Microsoft.CodeAnalysis.Emit
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Roslyn.Test.Utilities

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    Public Class UnionMetadataTests
        Inherits BasicTestBase

        Private Const UnionLibrary As String = "
namespace System.Runtime.CompilerServices
{
    public class UnionAttribute : System.Attribute
    {
    }
}

[System.Runtime.CompilerServices.Union]
public struct Choice
{
    public int Stored;
    public Choice(int value) { Stored = value; }
    public Choice(string label) { Stored = label.Length; }
    public object Value => Stored;
}

[System.Runtime.CompilerServices.Union]
public struct Choice<T>
{
    public T Stored;
    public Choice(T value) { Stored = value; }
    public Choice(string label) { Stored = default; }
    public object Value => Stored;
}

[System.Runtime.CompilerServices.Union]
public struct FactoryChoice : FactoryChoice.IUnionMembers
{
    public FactoryChoice(int ignored) { }
    public object Value => null;

    public interface IUnionMembers
    {
        object Value { get; }
        public static FactoryChoice Create(string value) => throw null;
        public static FactoryChoice Create(bool value) => throw null;
    }
}

[System.Runtime.CompilerServices.Union]
public interface IMarked
{
}

public struct Plain
{
    public Plain(int value) { }
    public object Value => null;
    public static Plain Create(string value) => throw null;
}
"

        Private Function CreateUnionLibrary() As CSharpCompilation
            Return CreateCSharpCompilation(
                UnionLibrary,
                parseOptions:=CSharpParseOptions.Default.WithLanguageVersion(CSharp.LanguageVersion.CSharp15),
                compilationOptions:=New CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
                referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net90),
                assemblyName:="UnionLibrary")
        End Function

        Private Shared Function CaseNames(type As INamedTypeSymbol) As String
            Return String.Join(",", type.UnionCaseTypes.Select(Function(caseType) caseType.ToDisplayString()))
        End Function

        <Fact>
        Public Sub ImportedUnion_IsRecognizedOnEveryLanguageVersion()
            Dim library = CreateUnionLibrary()
            library.VerifyDiagnostics()

            For Each version In {VisualBasic.LanguageVersion.VbNext, VisualBasic.LanguageVersion.VisualBasic17_13, VisualBasic.LanguageVersion.Default, VisualBasic.LanguageVersion.Latest}
                Dim compilation = CreateCompilation(
                    "",
                    references:={library.EmitToImageReference()},
                    targetFramework:=TargetFramework.Net90,
                    parseOptions:=TestOptions.Regular.WithLanguageVersion(version))

                Dim choice = DirectCast(compilation, Compilation).GetTypeByMetadataName("Choice")
                Assert.True(choice.IsUnion)
                Assert.Equal("Integer,String", CaseNames(choice))

                Dim openChoice = DirectCast(compilation, Compilation).GetTypeByMetadataName("Choice`1")
                Assert.True(openChoice.IsUnion)
                Assert.Equal("T,String", CaseNames(openChoice))

                Dim constructed = openChoice.Construct(compilation.GetSpecialType(SpecialType.System_Int32))
                Assert.True(constructed.IsUnion)
                Assert.Equal("Integer,String", CaseNames(constructed))

                Dim factory = DirectCast(compilation, Compilation).GetTypeByMetadataName("FactoryChoice")
                Assert.True(factory.IsUnion)
                Assert.Equal("String,Boolean", CaseNames(factory))

                Dim marked = DirectCast(compilation, Compilation).GetTypeByMetadataName("IMarked")
                Assert.False(marked.IsUnion)
                Assert.Empty(marked.UnionCaseTypes)

                Dim plain = DirectCast(compilation, Compilation).GetTypeByMetadataName("Plain")
                Assert.False(plain.IsUnion)
                Assert.Empty(plain.UnionCaseTypes)
            Next
        End Sub

        <Fact>
        Public Sub ImportedUnion_MetadataOnlyReferenceKeepsTheSameCases()
            Dim library = CreateUnionLibrary()
            Dim compilation = CreateCompilation(
                "",
                references:={library.EmitToImageReference(options:=New EmitOptions(metadataOnly:=True))},
                targetFramework:=TargetFramework.Net90)

            Dim choice = DirectCast(compilation, Compilation).GetTypeByMetadataName("Choice")
            Assert.True(choice.IsUnion)
            Assert.Equal("Integer,String", CaseNames(choice))
        End Sub

        <Fact>
        Public Sub ImportedUnion_OrdinaryConstructionAndValueAccess()
            Dim library = CreateUnionLibrary()
            Dim compilation = CreateCompilation("
Module Program
    Sub Main()
        Dim value As New Choice(7)
        System.Console.Write(value.Stored.ToString() & "" "" & value.Value.ToString())
    End Sub
End Module
",
                references:={library.EmitToImageReference()},
                targetFramework:=TargetFramework.Net90,
                options:=TestOptions.ReleaseExe,
                parseOptions:=TestOptions.Regular.WithLanguageVersion(VisualBasic.LanguageVersion.VisualBasic17_13))

            Dim model = compilation.GetSemanticModel(compilation.SyntaxTrees.Single())
            Dim creation = compilation.SyntaxTrees.Single().GetRoot().DescendantNodes().OfType(Of VisualBasic.Syntax.ObjectCreationExpressionSyntax)().Single()
            Dim created = DirectCast(model.GetTypeInfo(creation).Type, INamedTypeSymbol)
            Assert.True(created.IsUnion)
            Assert.Equal("Integer,String", CaseNames(created))
        End Sub

        <ConditionalFact(GetType(CoreClrOnly))>
        Public Sub ImportedUnion_OrdinaryConstructionAndValueAccess_Executes()
            Dim library = CreateUnionLibrary()
            Dim compilation = CreateCompilation("
Module Program
    Sub Main()
        Dim value As New Choice(7)
        System.Console.Write(value.Stored.ToString() & "" "" & value.Value.ToString())
    End Sub
End Module
",
                references:={library.EmitToImageReference()},
                targetFramework:=TargetFramework.Net90,
                options:=TestOptions.ReleaseExe,
                parseOptions:=TestOptions.Regular.WithLanguageVersion(VisualBasic.LanguageVersion.VisualBasic17_13))

            CompileAndVerify(compilation, expectedOutput:="7 7", verify:=Verification.Skipped).VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ImportedUnion_SurvivesAVisualBasicSignature()
            Dim library = CreateUnionLibrary()
            Dim holder = CreateCompilation("
Public Class Holder
    Public Shared Function Make(value As Integer) As Choice
        Return New Choice(value)
    End Function
End Class
",
                references:={library.EmitToImageReference()},
                targetFramework:=TargetFramework.Net90,
                assemblyName:="Holder")
            holder.VerifyDiagnostics()

            Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim value = Holder.Make(4)
        System.Console.Write(value.Stored.ToString())
    End Sub
End Module
",
                references:={library.EmitToImageReference(), holder.EmitToImageReference()},
                targetFramework:=TargetFramework.Net90,
                options:=TestOptions.ReleaseExe)

            Dim method = DirectCast(consumer, Compilation).GetTypeByMetadataName("Holder").GetMembers("Make").OfType(Of IMethodSymbol)().Single()
            Dim returned = DirectCast(method.ReturnType, INamedTypeSymbol)
            Assert.True(returned.IsUnion)
            Assert.Equal("Integer,String", CaseNames(returned))
        End Sub

        <ConditionalFact(GetType(CoreClrOnly))>
        Public Sub ImportedUnion_SurvivesAVisualBasicSignature_Executes()
            Dim library = CreateUnionLibrary()
            Dim holder = CreateCompilation("
Public Class Holder
    Public Shared Function Make(value As Integer) As Choice
        Return New Choice(value)
    End Function
End Class
",
                references:={library.EmitToImageReference()},
                targetFramework:=TargetFramework.Net90,
                assemblyName:="Holder")
            Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim value = Holder.Make(4)
        System.Console.Write(value.Stored.ToString())
    End Sub
End Module
",
                references:={library.EmitToImageReference(), holder.EmitToImageReference()},
                targetFramework:=TargetFramework.Net90,
                options:=TestOptions.ReleaseExe)

            CompileAndVerify(consumer, expectedOutput:="4", verify:=Verification.Skipped).VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub MalformedUnionMetadata_DoesNotInventCaseTypes()
            Dim ilSource = "
.class public auto ansi beforefieldinit System.Runtime.CompilerServices.UnionAttribute
       extends [mscorlib]System.Attribute
{
    .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
    {
        .maxstack 1
        ldarg.0
        call instance void [mscorlib]System.Attribute::.ctor()
        ret
    }

    .method public hidebysig specialname rtspecialname instance void .ctor(int32) cil managed
    {
        .maxstack 1
        ldarg.0
        call instance void [mscorlib]System.Attribute::.ctor()
        ret
    }
}

.class public auto ansi beforefieldinit Broken
       extends [mscorlib]System.Object
{
    .custom instance void System.Runtime.CompilerServices.UnionAttribute::.ctor() = ( 01 00 00 00 )
    .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
    {
        .maxstack 1
        ldarg.0
        call instance void [mscorlib]System.Object::.ctor()
        ret
    }
}

.class public auto ansi beforefieldinit WrongSignature
       extends [mscorlib]System.Object
{
    .custom instance void System.Runtime.CompilerServices.UnionAttribute::.ctor(int32) = ( 01 00 01 00 00 00 00 00 )
    .method public hidebysig specialname rtspecialname instance void .ctor(int32) cil managed
    {
        .maxstack 1
        ldarg.0
        call instance void [mscorlib]System.Object::.ctor()
        ret
    }
}
"
            Dim compilation = CompilationUtils.CreateCompilationWithCustomILSource(
                <compilation>
                    <file name="a.vb">
Class Consumer
    Public Parameterless As Broken
    Public Mismatched As WrongSignature
End Class
                    </file>
                </compilation>, ilSource)

            Dim broken = DirectCast(compilation, Compilation).GetTypeByMetadataName("Broken")
            Assert.True(broken.IsUnion)
            Assert.Empty(broken.UnionCaseTypes)

            Dim mismatched = DirectCast(compilation, Compilation).GetTypeByMetadataName("WrongSignature")
            Assert.False(mismatched.IsUnion)
            Assert.Empty(mismatched.UnionCaseTypes)
        End Sub

        <Fact>
        Public Sub Constructor_ModreqInAttributeAlone_DoesNotContributeACase()
            AssertCases("ModreqOnly", "")
        End Sub

        <Fact>
        Public Sub Constructor_RequiresLocationAttribute_DoesNotContributeACase()
            AssertCases("RequiresLocationOnly", "")
        End Sub

        <Fact>
        Public Sub Constructor_IsReadOnlyAttribute_ContributesItsCase()
            AssertCases("IsReadOnlyOnly", "System_Int32")
        End Sub

        <Fact>
        Public Sub Constructor_ByValue_ContributesItsCase()
            AssertCases("ByValue", "System_Int32")
        End Sub

        <Fact>
        Public Sub Constructor_PlainByRefAndOut_DoNotContributeCases()
            AssertCases("PlainByRef", "")
            AssertCases("OutOnly", "")
        End Sub

        <Fact>
        Public Sub Constructor_RequiresLocationWinsOverIsReadOnly()
            AssertCases("BothAttributes", "")
        End Sub

        <Fact>
        Public Sub Constructor_OutFlagWinsOverIsReadOnly()
            AssertCases("OutAndIsReadOnly", "")
        End Sub

        <Fact>
        Public Sub Constructor_ByValueIgnoresRequiresLocationMetadata()
            AssertCases("ByValueRequiresLocation", "System_Int32")
        End Sub

        <Fact>
        Public Sub Constructor_ModreqDoesNotRemoveIsReadOnlyEligibility()
            AssertCases("ModreqAndIsReadOnly", "System_Int32")
        End Sub

        <Fact>
        Public Sub Factory_ModreqInAttributeAlone_DoesNotContributeACase()
            AssertCases("FactoryModreq", "")
        End Sub

        <Fact>
        Public Sub Factory_RequiresLocationAttribute_DoesNotContributeACase()
            AssertCases("FactoryRequiresLocation", "")
        End Sub

        <Fact>
        Public Sub Factory_IsReadOnlyAttribute_ContributesItsCase()
            AssertCases("FactoryIsReadOnly", "System_Int32")
        End Sub

        Private Sub AssertCases(typeName As String, expected As String)
            Dim reference = CompileIL(ConstructorEncodings)
            Dim visualBasic = CreateCompilation("", references:={reference}, targetFramework:=TargetFramework.Mscorlib40)
            Dim csharp = CreateCSharpCompilation(
                "",
                referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Mscorlib40).Concat({reference}),
                compilationOptions:=New CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
                assemblyName:="UnionOracle")

            Dim vbType = DirectCast(visualBasic, Compilation).GetTypeByMetadataName(typeName)
            Dim csType = csharp.GetTypeByMetadataName(typeName)
            Assert.NotNull(vbType)
            Assert.NotNull(csType)
            Assert.Equal(csType.IsUnion, vbType.IsUnion)
            Assert.True(vbType.IsUnion)
            Assert.Equal(CaseIdentity(csType), CaseIdentity(vbType))
            Assert.Equal(expected, CaseIdentity(vbType))
        End Sub

        Private Shared Function CaseIdentity(type As INamedTypeSymbol) As String
            Return String.Join(",", type.UnionCaseTypes.Select(Function(caseType) DirectCast(caseType, INamedTypeSymbol).SpecialType.ToString()))
        End Function

        Private Const ConstructorEncodings As String = "
.namespace System.Runtime.CompilerServices
{
.class public auto ansi beforefieldinit UnionAttribute
       extends [mscorlib]System.Attribute
{
  .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .maxstack 1
    ldarg.0
    call instance void [mscorlib]System.Attribute::.ctor()
    ret
  }
}
.class public auto ansi beforefieldinit IsReadOnlyAttribute
       extends [mscorlib]System.Attribute
{
  .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .maxstack 1
    ldarg.0
    call instance void [mscorlib]System.Attribute::.ctor()
    ret
  }
}
.class public auto ansi beforefieldinit RequiresLocationAttribute
       extends [mscorlib]System.Attribute
{
  .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .maxstack 1
    ldarg.0
    call instance void [mscorlib]System.Attribute::.ctor()
    ret
  }
}
}

.class public auto ansi beforefieldinit ModreqOnly
       extends [mscorlib]System.Object
{
  .custom instance void System.Runtime.CompilerServices.UnionAttribute::.ctor() = ( 01 00 00 00 )
  .method public hidebysig specialname rtspecialname instance void .ctor(int32& modreq([mscorlib]System.Runtime.InteropServices.InAttribute)) cil managed
  {
    .maxstack 1
    ldarg.0
    call instance void [mscorlib]System.Object::.ctor()
    ret
  }
}

.class public auto ansi beforefieldinit RequiresLocationOnly
       extends [mscorlib]System.Object
{
  .custom instance void System.Runtime.CompilerServices.UnionAttribute::.ctor() = ( 01 00 00 00 )
  .method public hidebysig specialname rtspecialname instance void .ctor(int32&) cil managed
  {
    .param [1]
    .custom instance void System.Runtime.CompilerServices.RequiresLocationAttribute::.ctor() = ( 01 00 00 00 )
    .maxstack 1
    ldarg.0
    call instance void [mscorlib]System.Object::.ctor()
    ret
  }
}

.class public auto ansi beforefieldinit IsReadOnlyOnly
       extends [mscorlib]System.Object
{
  .custom instance void System.Runtime.CompilerServices.UnionAttribute::.ctor() = ( 01 00 00 00 )
  .method public hidebysig specialname rtspecialname instance void .ctor(int32&) cil managed
  {
    .param [1]
    .custom instance void System.Runtime.CompilerServices.IsReadOnlyAttribute::.ctor() = ( 01 00 00 00 )
    .maxstack 1
    ldarg.0
    call instance void [mscorlib]System.Object::.ctor()
    ret
  }
}

.class public auto ansi beforefieldinit ByValue
       extends [mscorlib]System.Object
{
  .custom instance void System.Runtime.CompilerServices.UnionAttribute::.ctor() = ( 01 00 00 00 )
  .method public hidebysig specialname rtspecialname instance void .ctor(int32) cil managed
  {
    .maxstack 1
    ldarg.0
    call instance void [mscorlib]System.Object::.ctor()
    ret
  }
}

.class public auto ansi beforefieldinit PlainByRef
       extends [mscorlib]System.Object
{
  .custom instance void System.Runtime.CompilerServices.UnionAttribute::.ctor() = ( 01 00 00 00 )
  .method public hidebysig specialname rtspecialname instance void .ctor(int32&) cil managed
  {
    .maxstack 1
    ldarg.0
    call instance void [mscorlib]System.Object::.ctor()
    ret
  }
}

.class public auto ansi beforefieldinit OutOnly
       extends [mscorlib]System.Object
{
  .custom instance void System.Runtime.CompilerServices.UnionAttribute::.ctor() = ( 01 00 00 00 )
  .method public hidebysig specialname rtspecialname instance void .ctor([out] int32&) cil managed
  {
    .maxstack 1
    ldarg.0
    call instance void [mscorlib]System.Object::.ctor()
    ret
  }
}

.class public auto ansi beforefieldinit BothAttributes
       extends [mscorlib]System.Object
{
  .custom instance void System.Runtime.CompilerServices.UnionAttribute::.ctor() = ( 01 00 00 00 )
  .method public hidebysig specialname rtspecialname instance void .ctor(int32&) cil managed
  {
    .param [1]
    .custom instance void System.Runtime.CompilerServices.RequiresLocationAttribute::.ctor() = ( 01 00 00 00 )
    .custom instance void System.Runtime.CompilerServices.IsReadOnlyAttribute::.ctor() = ( 01 00 00 00 )
    .maxstack 1
    ldarg.0
    call instance void [mscorlib]System.Object::.ctor()
    ret
  }
}

.class public auto ansi beforefieldinit OutAndIsReadOnly
       extends [mscorlib]System.Object
{
  .custom instance void System.Runtime.CompilerServices.UnionAttribute::.ctor() = ( 01 00 00 00 )
  .method public hidebysig specialname rtspecialname instance void .ctor([out] int32&) cil managed
  {
    .param [1]
    .custom instance void System.Runtime.CompilerServices.IsReadOnlyAttribute::.ctor() = ( 01 00 00 00 )
    .maxstack 1
    ldarg.0
    call instance void [mscorlib]System.Object::.ctor()
    ret
  }
}

.class public auto ansi beforefieldinit ByValueRequiresLocation
       extends [mscorlib]System.Object
{
  .custom instance void System.Runtime.CompilerServices.UnionAttribute::.ctor() = ( 01 00 00 00 )
  .method public hidebysig specialname rtspecialname instance void .ctor(int32) cil managed
  {
    .param [1]
    .custom instance void System.Runtime.CompilerServices.RequiresLocationAttribute::.ctor() = ( 01 00 00 00 )
    .maxstack 1
    ldarg.0
    call instance void [mscorlib]System.Object::.ctor()
    ret
  }
}

.class public auto ansi beforefieldinit ModreqAndIsReadOnly
       extends [mscorlib]System.Object
{
  .custom instance void System.Runtime.CompilerServices.UnionAttribute::.ctor() = ( 01 00 00 00 )
  .method public hidebysig specialname rtspecialname instance void .ctor(int32& modreq([mscorlib]System.Runtime.InteropServices.InAttribute)) cil managed
  {
    .param [1]
    .custom instance void System.Runtime.CompilerServices.IsReadOnlyAttribute::.ctor() = ( 01 00 00 00 )
    .maxstack 1
    ldarg.0
    call instance void [mscorlib]System.Object::.ctor()
    ret
  }
}

.class public auto ansi beforefieldinit FactoryModreq
       extends [mscorlib]System.Object
       implements FactoryModreq/IUnionMembers
{
  .custom instance void System.Runtime.CompilerServices.UnionAttribute::.ctor() = ( 01 00 00 00 )
  .class interface nested public abstract auto ansi IUnionMembers
  {
    .method public static hidebysig class FactoryModreq Create(int32& modreq([mscorlib]System.Runtime.InteropServices.InAttribute)) cil managed
    {
      .maxstack 1
      ldnull
      ret
    }
  }
}

.class public auto ansi beforefieldinit FactoryRequiresLocation
       extends [mscorlib]System.Object
       implements FactoryRequiresLocation/IUnionMembers
{
  .custom instance void System.Runtime.CompilerServices.UnionAttribute::.ctor() = ( 01 00 00 00 )
  .class interface nested public abstract auto ansi IUnionMembers
  {
    .method public static hidebysig class FactoryRequiresLocation Create(int32&) cil managed
    {
      .param [1]
      .custom instance void System.Runtime.CompilerServices.RequiresLocationAttribute::.ctor() = ( 01 00 00 00 )
      .maxstack 1
      ldnull
      ret
    }
  }
}

.class public auto ansi beforefieldinit FactoryIsReadOnly
       extends [mscorlib]System.Object
       implements FactoryIsReadOnly/IUnionMembers
{
  .custom instance void System.Runtime.CompilerServices.UnionAttribute::.ctor() = ( 01 00 00 00 )
  .class interface nested public abstract auto ansi IUnionMembers
  {
    .method public static hidebysig class FactoryIsReadOnly Create(int32&) cil managed
    {
      .param [1]
      .custom instance void System.Runtime.CompilerServices.IsReadOnlyAttribute::.ctor() = ( 01 00 00 00 )
      .maxstack 1
      ldnull
      ret
    }
  }
}
"
    End Class

End Namespace
