' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.Linq
Imports System.Threading
Imports Microsoft.CodeAnalysis.CSharp
Imports Microsoft.CodeAnalysis.Emit
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Test.Utilities

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    Public Class ClosedHierarchyMetadataTests
        Inherits BasicTestBase

        Private Const ClosedAttribute As String = "
namespace System.Runtime.CompilerServices
{
    [System.AttributeUsage(System.AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class IsClosedTypeAttribute : System.Attribute
    {
        public System.Type[] DerivedTypes { get; set; }
    }
}
"

        Private Const ClosedLibrary As String = "
public closed class Gate
{
    public virtual int Kind => 0;
}

public class Open : Gate
{
    public override int Kind => 1;
}

public class Side : Gate
{
    public override int Kind => 2;
}

public class Ordinary
{
    public int Kind => 3;
}

public sealed class SealedValue
{
}

public abstract class AbstractValue
{
}

public closed class Box<T>
{
    public virtual T Item => default;
}

public class Holder<T> : Box<T>
{
    public override T Item => default;
}

public class TextBox : Box<string>
{
    public override string Item => """";
}

public class ArrayHolder<T> : Box<T[]>
{
    public override T[] Item => null;
}

public class Nested
{
    public closed class Inner
    {
        public virtual int Kind => 0;
    }

    public class Child : Inner
    {
        public override int Kind => 1;
    }
}
"

        Private Function CreateClosedLibrary() As CSharpCompilation
            Return CreateCSharpCompilation(
                ClosedAttribute & ClosedLibrary,
                parseOptions:=CSharpParseOptions.Default.WithLanguageVersion(CSharp.LanguageVersion.CSharp15),
                compilationOptions:=New CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
                referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net90),
                assemblyName:="ClosedLibrary")
        End Function

        Private Function EmitClosedLibrary() As MetadataReference
            Dim library = CreateClosedLibrary()
            library.VerifyDiagnostics()
            Return library.EmitToImageReference()
        End Function

        Private Function CreateVisualBasic(reference As MetadataReference, source As String, version As VisualBasic.LanguageVersion) As VisualBasicCompilation
            Return CreateCompilation(
                source,
                references:={reference},
                targetFramework:=TargetFramework.Net90,
                parseOptions:=TestOptions.Regular.WithLanguageVersion(version))
        End Function

        Private Function CreateCSharpConsumer(reference As MetadataReference) As CSharpCompilation
            Return CreateCSharpCompilation(
                "",
                parseOptions:=CSharpParseOptions.Default.WithLanguageVersion(CSharp.LanguageVersion.CSharp15),
                compilationOptions:=New CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
                referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net90).Concat({reference}),
                assemblyName:="ClosedConsumer")
        End Function

        <Fact>
        Public Sub ImportedClosedType_IsClosedOnEveryLanguageVersion()
            Dim reference = EmitClosedLibrary()
            Dim csCompilation = CreateCSharpConsumer(reference)
            AssertClosed(csCompilation, "Gate", expected:=True)
            AssertClosed(csCompilation, "Box`1", expected:=True)
            AssertClosed(csCompilation, "Nested+Inner", expected:=True)
            AssertClosed(csCompilation, "Ordinary", expected:=False)
            AssertClosed(csCompilation, "SealedValue", expected:=False)
            AssertClosed(csCompilation, "AbstractValue", expected:=False)
            AssertClosed(csCompilation, "Open", expected:=False)

            For Each version In {VisualBasic.LanguageVersion.VbNext, VisualBasic.LanguageVersion.VisualBasic17_13, VisualBasic.LanguageVersion.Default, VisualBasic.LanguageVersion.Latest}
                Dim vbCompilation = CreateVisualBasic(reference, "", version)
                AssertClosed(vbCompilation, "Gate", expected:=True)
                AssertClosed(vbCompilation, "Box`1", expected:=True)
                AssertClosed(vbCompilation, "Nested+Inner", expected:=True)
                AssertClosed(vbCompilation, "Ordinary", expected:=False)
                AssertClosed(vbCompilation, "SealedValue", expected:=False)
                AssertClosed(vbCompilation, "AbstractValue", expected:=False)
                AssertClosed(vbCompilation, "Open", expected:=False)

                Dim constructed = DirectCast(vbCompilation, Compilation).GetTypeByMetadataName("Box`1").Construct(vbCompilation.GetSpecialType(SpecialType.System_Int32))
                Assert.True(constructed.IsClosed)
            Next
        End Sub

        <Fact>
        Public Sub ImportedClosedType_DerivedTypesMatchCSharp()
            Dim reference = EmitClosedLibrary()
            Dim csCompilation = CreateCSharpConsumer(reference)
            Dim vbCompilation = CreateVisualBasic(reference, "", VisualBasic.LanguageVersion.VbNext)

            AssertDerivedEqual(csCompilation, vbCompilation, "Gate")
            AssertDerivedEqual(csCompilation, vbCompilation, "Ordinary")
            AssertDerivedEqual(csCompilation, vbCompilation, "Open")
            AssertDerivedEqual(csCompilation, vbCompilation, "Nested+Inner")
            AssertDerivedEqual(csCompilation, vbCompilation, "Box`1")

            Dim csBox = DirectCast(csCompilation, Compilation).GetTypeByMetadataName("Box`1")
            Dim vbBox = DirectCast(vbCompilation, Compilation).GetTypeByMetadataName("Box`1")
            AssertDerivedEqual(csBox.Construct(csCompilation.GetSpecialType(SpecialType.System_String)), vbBox.Construct(vbCompilation.GetSpecialType(SpecialType.System_String)))
            AssertDerivedEqual(csBox.Construct(csCompilation.GetSpecialType(SpecialType.System_Int32)), vbBox.Construct(vbCompilation.GetSpecialType(SpecialType.System_Int32)))
        End Sub

        <Fact>
        Public Sub HandAppliedMarker_IsNotAVisualBasicClosedDeclaration()
            Dim compilation = CreateCompilation("
Namespace System.Runtime.CompilerServices
    <System.AttributeUsage(System.AttributeTargets.Class, AllowMultiple:=False, Inherited:=False)>
    Public Class IsClosedTypeAttribute
        Inherits System.Attribute
    End Class
End Namespace

<System.Runtime.CompilerServices.IsClosedType>
Public MustInherit Class Gate
End Class

Public Class Open
    Inherits Gate
End Class
", targetFramework:=TargetFramework.Net90, parseOptions:=TestOptions.Regular.WithLanguageVersion(VisualBasic.LanguageVersion.VbNext))

            compilation.VerifyDiagnostics()
            Dim gate = DirectCast(compilation, Compilation).GetTypeByMetadataName("Gate")
            Assert.False(gate.IsClosed)
            Assert.Throws(Of InvalidOperationException)(Function() gate.GetClosedDerivedTypeInfo(CancellationToken.None))
        End Sub

        <Fact>
        Public Sub ImportedClosedType_MetadataOnlyReferenceKeepsDerivedTypes()
            Dim library = CreateClosedLibrary()
            Dim reference = library.EmitToImageReference(options:=New EmitOptions(metadataOnly:=True))
            Dim csCompilation = CreateCSharpConsumer(reference)
            Dim vbCompilation = CreateVisualBasic(reference, "", VisualBasic.LanguageVersion.Default)
            AssertDerivedEqual(csCompilation, vbCompilation, "Gate")
            AssertDerivedEqual(csCompilation, vbCompilation, "Box`1")
        End Sub

        <Fact>
        Public Sub ImportedClosedType_SurvivesAVisualBasicSignature()
            Dim reference = EmitClosedLibrary()
            Dim holder = CreateVisualBasic(reference, "
Public Class Holder
    Public Shared Function Make() As Gate
        Return New Open()
    End Function

    Public Shared Function Wrap(value As Box(Of Integer)) As Box(Of Integer)
        Return value
    End Function
End Class
", VisualBasic.LanguageVersion.VisualBasic17_13)
            holder.VerifyDiagnostics()
            Dim holderReference = holder.EmitToImageReference()

            Dim consumer = CreateCompilation("
Public Class Consumer
    Public Shared Function Make() As Gate
        Return Holder.Make()
    End Function
End Class
", references:={reference, holderReference}, targetFramework:=TargetFramework.Net90)
            consumer.VerifyDiagnostics()
            Assert.True(DirectCast(consumer, Compilation).GetTypeByMetadataName("Gate").IsClosed)

            Dim csCompilation = CreateCSharpCompilation("
public class CsConsumer
{
    public static Gate Make() => Holder.Make();
}
",
                parseOptions:=CSharpParseOptions.Default.WithLanguageVersion(CSharp.LanguageVersion.CSharp15),
                compilationOptions:=New CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
                referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net90).Concat({reference, holderReference}))
            csCompilation.VerifyDiagnostics()
            Assert.True(DirectCast(csCompilation, Compilation).GetTypeByMetadataName("Gate").IsClosed)
        End Sub

        <ConditionalFact(GetType(CoreClrOnly))>
        Public Sub PermittedDescendant_OrdinaryConsumptionExecutes()
            Dim reference = EmitClosedLibrary()
            Dim compilation = CreateCompilation("
Public Class Consumer
    Public Shared Sub Main()
        Dim value As Gate = New Open()
        Dim side As Gate = New Side()
        System.Console.Write(value.Kind.ToString() & side.Kind.ToString() & value.GetType().Name)
    End Sub
End Class
",
                references:={reference},
                targetFramework:=TargetFramework.Net90,
                options:=TestOptions.ReleaseExe,
                parseOptions:=TestOptions.Regular.WithLanguageVersion(VisualBasic.LanguageVersion.Latest))
            CompileAndVerify(compilation, expectedOutput:="12Open", verify:=Verification.Skipped).VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub MalformedClosedMetadata_MatchesCSharpAndDoesNotCrash()
            Dim reference = CompileIL(MalformedImage)
            AssertMatchesCSharp(reference, "IMarked")
            AssertMatchesCSharp(reference, "Marked")
            AssertMatchesCSharp(reference, "Derived")
        End Sub

        <Fact>
        Public Sub OrdinaryType_IsNotClosedAndDerivedInfoThrows()
            Dim reference = EmitClosedLibrary()
            For Each version In {VisualBasic.LanguageVersion.VbNext, VisualBasic.LanguageVersion.VisualBasic17_13, VisualBasic.LanguageVersion.Default, VisualBasic.LanguageVersion.Latest}
                Dim vbCompilation = CreateVisualBasic(reference, "", version)
                For Each name In {"Ordinary", "SealedValue", "AbstractValue", "Open", "Side"}
                    Dim type = DirectCast(vbCompilation, Compilation).GetTypeByMetadataName(name)
                    Assert.False(type.IsClosed)
                    Assert.Throws(Of InvalidOperationException)(Function() type.GetClosedDerivedTypeInfo(CancellationToken.None))
                Next
            Next
        End Sub

        <Fact>
        Public Sub InheritanceFromClosedType_RemainsUnsupported()
            Dim reference = EmitClosedLibrary()
            For Each version In {VisualBasic.LanguageVersion.VbNext, VisualBasic.LanguageVersion.VisualBasic17_13, VisualBasic.LanguageVersion.Default, VisualBasic.LanguageVersion.Latest}
                Dim closed = CreateVisualBasic(reference, "
Public Class External
    Inherits Gate
End Class
", version)
                AssertUnsupportedClosedClasses(closed)

                Dim generic = CreateVisualBasic(reference, "
Public Class External(Of T)
    Inherits Box(Of T)
End Class
", version)
                AssertUnsupportedClosedClasses(generic)

                Dim nested = CreateVisualBasic(reference, "
Public Class External
    Inherits Nested.Inner
End Class
", version)
                AssertUnsupportedClosedClasses(nested)
            Next
        End Sub

        <Fact>
        Public Sub InheritanceFromPermittedDescendantAndOrdinaryType_RemainsAllowed()
            Dim reference = EmitClosedLibrary()
            Dim compilation = CreateVisualBasic(reference, "
Public Class MoreOpen
    Inherits Open
End Class

Public Class MoreOrdinary
    Inherits Ordinary
End Class

Public Class MoreSide
    Inherits Side
End Class
", VisualBasic.LanguageVersion.VisualBasic17_13)
            compilation.VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub PermittedDescendant_OrdinaryConsumptionCompiles()
            Dim reference = EmitClosedLibrary()
            For Each version In {VisualBasic.LanguageVersion.VbNext, VisualBasic.LanguageVersion.VisualBasic17_13, VisualBasic.LanguageVersion.Default, VisualBasic.LanguageVersion.Latest}
                Dim compilation = CreateVisualBasic(reference, "
Public Class Consumer
    Public Shared Function Make() As Gate
        Dim value As Gate = New Open()
        Dim side As Gate = New Side()
        Dim text As Box(Of String) = New TextBox()
        Dim held As Box(Of Integer) = New Holder(Of Integer)()
        Return If(value.Kind = side.Kind, value, side)
    End Function
End Class
", version)
                compilation.VerifyDiagnostics()

                Dim model = compilation.GetSemanticModel(compilation.SyntaxTrees.Single())
                Dim creation = compilation.SyntaxTrees.Single().GetRoot().DescendantNodes().OfType(Of ObjectCreationExpressionSyntax)().First()
                Dim created = DirectCast(model.GetTypeInfo(creation).Type, INamedTypeSymbol)
                Assert.Equal("Open", created.MetadataName)
                Assert.False(created.IsClosed)

                Dim gateSyntax = compilation.SyntaxTrees.Single().GetRoot().DescendantNodes().OfType(Of SimpleAsClauseSyntax)().First().Type
                Dim gate = DirectCast(model.GetTypeInfo(gateSyntax).Type, INamedTypeSymbol)
                Assert.Equal("Gate", gate.MetadataName)
                Assert.True(gate.IsClosed)
            Next
        End Sub

        <Fact>
        Public Sub MarkerWithoutFeatureRequired_IsClosedAndDoesNotInventInheritanceProtection()
            Dim reference = CompileIL(MarkerOnlyImage)
            AssertMatchesCSharp(reference, "Marked")
            AssertMatchesCSharp(reference, "Plain")

            Dim compilation = CreateCompilation("
Public Class External
    Inherits Marked
End Class
", references:={reference}, targetFramework:=TargetFramework.Mscorlib40)
            Assert.DoesNotContain(compilation.GetDiagnostics(), Function(diagnostic) diagnostic.Id = "BC37319")
            compilation.VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub FeatureRequiredWithoutMarker_IsNotClosedAndStaysUnsupported()
            Dim reference = CompileIL(FeatureOnlyImage)
            AssertMatchesCSharp(reference, "FeatureOnly")

            Dim compilation = CreateCompilation("
Public Class External
    Inherits FeatureOnly
End Class
", references:={reference}, targetFramework:=TargetFramework.Mscorlib40)
            AssertUnsupportedClosedClasses(compilation)
        End Sub

        <Fact>
        Public Sub OpenRepeatedParameter_IncludesSameOfSecondParameter()
            Dim csCompilation As CSharpCompilation = Nothing
            Dim vbCompilation As VisualBasicCompilation = Nothing
            CreatePairConsumers(csCompilation, vbCompilation)
            AssertDerivedEqual(csCompilation, vbCompilation, "Pair`2")
        End Sub

        <Fact>
        Public Sub ConstructedRepeatedParameter_IncludesSameOfInteger()
            Dim csCompilation As CSharpCompilation = Nothing
            Dim vbCompilation As VisualBasicCompilation = Nothing
            CreatePairConsumers(csCompilation, vbCompilation)
            AssertConstructedEqual(csCompilation, vbCompilation, "Pair`2", SpecialType.System_Int32, SpecialType.System_Int32)
        End Sub

        <Fact>
        Public Sub IncompatibleRepeatedParameter_ExcludesSame()
            Dim csCompilation As CSharpCompilation = Nothing
            Dim vbCompilation As VisualBasicCompilation = Nothing
            CreatePairConsumers(csCompilation, vbCompilation)
            AssertConstructedEqual(csCompilation, vbCompilation, "Pair`2", SpecialType.System_Int32, SpecialType.System_String)
        End Sub

        <Fact>
        Public Sub RepeatedParameterInsideArray_RemainsUnspeakable()
            Dim csCompilation As CSharpCompilation = Nothing
            Dim vbCompilation As VisualBasicCompilation = Nothing
            CreatePairConsumers(csCompilation, vbCompilation, includeNested:=True)
            AssertDerivedEqual(csCompilation, vbCompilation, "Pair`2")
        End Sub

        <Fact>
        Public Sub ConstructedClosedType_ExcludesModifiedArguments()
            Dim csCompilation As Compilation = Nothing
            Dim vbCompilation As Compilation = Nothing
            CreateModifierConsumers(csCompilation, vbCompilation)
            AssertConstructedEqual(csCompilation, vbCompilation, "C`1", SpecialType.System_Int32)
        End Sub

        <Fact>
        Public Sub OpenClosedType_ModifiedArgumentsMatchCSharp()
            Dim csCompilation As Compilation = Nothing
            Dim vbCompilation As Compilation = Nothing
            CreateModifierConsumers(csCompilation, vbCompilation)
            AssertDerivedEqual(csCompilation, vbCompilation, "C`1")
        End Sub

        <Fact>
        Public Sub UnspeakableArraySubstitution_RemainsIncomplete()
            Dim reference = EmitClosedLibrary()
            Dim csCompilation = CreateCSharpConsumer(reference)
            Dim vbCompilation = CreateVisualBasic(reference, "", VisualBasic.LanguageVersion.VbNext)
            AssertDerivedEqual(csCompilation, vbCompilation, "Box`1")
            Dim info = csCompilation.GetTypeByMetadataName("Box`1").GetClosedDerivedTypeInfo(CancellationToken.None)
            Assert.False(info.IsComplete)
        End Sub

        <Fact>
        Public Sub SixteenStepRepeatedChain_IncludesLinkOfLastParameter()
            AssertResolvedRepeatedChain(16)
        End Sub

        <Fact>
        Public Sub SeventeenStepRepeatedChain_IncludesLinkOfLastParameter()
            AssertResolvedRepeatedChain(17)
        End Sub

        <Fact>
        Public Sub ThirtyTwoStepRepeatedChain_IncludesLinkOfLastParameter()
            AssertResolvedRepeatedChain(32)
        End Sub

        <Fact>
        Public Sub SixtyFourStepRepeatedChain_IncludesLinkOfLastParameter()
            AssertResolvedRepeatedChain(64)
        End Sub

        <Fact>
        Public Sub ThirtyTwoStepChain_WithADifferentFinalArgument_IncludesThePriorParameter()
            AssertResolvedRepeatedChain(32, terminalArgument:="int", resolvedArgument:="T30")
        End Sub

        <Fact>
        Public Sub IndependentTypeParameters_DoNotFormALongChain()
            Dim names = JoinParameters(64)
            Dim source = ClosedAttribute & "
public closed class Flat<" & names & ">;
public class Identity<" & names & "> : Flat<" & names & ">;
"
            Dim csCompilation As CSharpCompilation = Nothing
            Dim vbCompilation As VisualBasicCompilation = Nothing
            CreateClosedConsumers(source, "IndependentChain", csCompilation, vbCompilation)
            AssertDerivedEqual(csCompilation, vbCompilation, "Flat`64")
        End Sub

        <Fact>
        Public Sub OccursCheck_LeavesTheHierarchyIncomplete()
            Dim source = ClosedAttribute & "
public closed class Box<T>;
public class Holder<U> : Box<Holder<U>>;
public class Plain : Box<int>;
"
            Dim csCompilation As CSharpCompilation = Nothing
            Dim vbCompilation As VisualBasicCompilation = Nothing
            CreateClosedConsumers(source, "OccursChain", csCompilation, vbCompilation)
            AssertDerivedEqual(csCompilation, vbCompilation, "Box`1")
            Dim visualBasic As Compilation = vbCompilation
            Assert.False(visualBasic.GetTypeByMetadataName("Box`1").GetClosedDerivedTypeInfo(CancellationToken.None).IsComplete)
        End Sub

        Private Sub AssertResolvedRepeatedChain(parameterCount As Integer, Optional terminalArgument As String = Nothing, Optional resolvedArgument As String = Nothing)
            Dim vbCompilation As VisualBasicCompilation = Nothing
            Dim csCompilation As CSharpCompilation = Nothing
            CreateClosedConsumers(ClosedAttribute & RepeatedChainLibrary(parameterCount, terminalArgument), "Chain" & parameterCount & If(terminalArgument, "Open"), csCompilation, vbCompilation)
            Dim visualBasic As Compilation = vbCompilation
            Dim info = visualBasic.GetTypeByMetadataName("Chain`" & parameterCount).GetClosedDerivedTypeInfo(CancellationToken.None)
            Dim lastArgument = If(resolvedArgument, If(terminalArgument = "int", "System.Int32", "T" & (parameterCount - 1)))
            Dim expected = "Link`1(" & lastArgument & "),Direct`" & parameterCount & "(" & String.Join(",", Enumerable.Range(0, parameterCount).Select(Function(index) "T" & index)) & ")|complete=True"
            Assert.Equal(expected, Describe(info))
        End Sub

        Private Shared Function RepeatedChainLibrary(parameterCount As Integer, Optional terminalArgument As String = Nothing) As String
            Dim names = JoinParameters(parameterCount)
            Dim repeated = Enumerable.Repeat("U", If(terminalArgument Is Nothing, parameterCount, parameterCount - 1))
            Dim arguments = String.Join(", ", If(terminalArgument Is Nothing, repeated, repeated.Append(terminalArgument)))
            Return "
public closed class Chain<" & names & ">;
public class Link<U> : Chain<" & arguments & ">;
public class Direct<" & names & "> : Chain<" & names & ">;
"
        End Function

        Private Shared Function JoinParameters(count As Integer) As String
            Return String.Join(", ", Enumerable.Range(0, count).Select(Function(index) "T" & index))
        End Function

        Private Sub CreateClosedConsumers(source As String, assemblyName As String, ByRef csCompilation As CSharpCompilation, ByRef vbCompilation As VisualBasicCompilation)
            Dim library = CreateCSharpCompilation(
                source,
                parseOptions:=CSharpParseOptions.Default.WithLanguageVersion(CSharp.LanguageVersion.CSharp15),
                compilationOptions:=New CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
                referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net90),
                assemblyName:=assemblyName)
            library.VerifyDiagnostics()
            Dim reference = library.EmitToImageReference()
            csCompilation = CreateCSharpConsumer(reference)
            vbCompilation = CreateVisualBasic(reference, "", VisualBasic.LanguageVersion.VbNext)
        End Sub

        Private Sub CreatePairConsumers(ByRef csCompilation As CSharpCompilation, ByRef vbCompilation As VisualBasicCompilation, Optional includeNested As Boolean = False)
            Dim source = ClosedAttribute & PairLibrary
            If includeNested Then
                source &= NestedRepeatedLibrary
            End If

            Dim library = CreateCSharpCompilation(
                source,
                parseOptions:=CSharpParseOptions.Default.WithLanguageVersion(CSharp.LanguageVersion.CSharp15),
                compilationOptions:=New CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary),
                referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net90),
                assemblyName:="PairLibrary")
            library.VerifyDiagnostics()
            Dim reference = library.EmitToImageReference()
            csCompilation = CreateCSharpConsumer(reference)
            vbCompilation = CreateVisualBasic(reference, "", VisualBasic.LanguageVersion.VbNext)
        End Sub

        Private Sub CreateModifierConsumers(ByRef csCompilation As Compilation, ByRef vbCompilation As Compilation)
            Dim reference = CompileIL(ModifierImage)
            vbCompilation = CreateCompilation("", references:={reference}, targetFramework:=TargetFramework.Mscorlib40)
            csCompilation = CreateCSharpCompilation(
                "",
                referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Mscorlib40).Concat({reference}),
                parseOptions:=CSharpParseOptions.Default.WithLanguageVersion(CSharp.LanguageVersion.CSharp15),
                compilationOptions:=New CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
        End Sub

        Private Shared Sub AssertConstructedEqual(csCompilation As Compilation, vbCompilation As Compilation, metadataName As String, ParamArray specials() As SpecialType)
            Dim csType = csCompilation.GetTypeByMetadataName(metadataName).Construct(specials.Select(Function(special) csCompilation.GetSpecialType(special)).ToArray())
            Dim vbType = vbCompilation.GetTypeByMetadataName(metadataName).Construct(specials.Select(Function(special) vbCompilation.GetSpecialType(special)).ToArray())
            AssertDerivedEqual(csType, vbType)
        End Sub

        Private Shared Sub AssertClosed(compilation As Compilation, metadataName As String, expected As Boolean)
            Dim type = compilation.GetTypeByMetadataName(metadataName)
            Assert.NotNull(type)
            Assert.Equal(expected, type.IsClosed)
        End Sub

        Private Shared Sub AssertDerivedEqual(csCompilation As Compilation, vbCompilation As Compilation, metadataName As String)
            AssertDerivedEqual(csCompilation.GetTypeByMetadataName(metadataName), vbCompilation.GetTypeByMetadataName(metadataName))
        End Sub

        Private Shared Sub AssertDerivedEqual(csCompilation As INamedTypeSymbol, vbCompilation As INamedTypeSymbol)
            Assert.Equal(csCompilation.IsClosed, vbCompilation.IsClosed)
            If Not csCompilation.IsClosed Then
                Assert.Throws(Of InvalidOperationException)(Function() vbCompilation.GetClosedDerivedTypeInfo(CancellationToken.None))
                Assert.Throws(Of InvalidOperationException)(Function() csCompilation.GetClosedDerivedTypeInfo(CancellationToken.None))
                Return
            End If

            Dim csInfo = csCompilation.GetClosedDerivedTypeInfo(CancellationToken.None)
            Dim vbInfo = vbCompilation.GetClosedDerivedTypeInfo(CancellationToken.None)
            Assert.Equal(Describe(csInfo), Describe(vbInfo))
        End Sub

        Private Shared Function Describe(info As ClosedDerivedTypeInfo) As String
            Return String.Join(",", info.ClosedDerivedTypes.Select(Function(derived) Identity(derived))) & "|complete=" & info.IsComplete.ToString()
        End Function

        Private Shared Function Identity(type As ITypeSymbol) As String
            Dim named = TryCast(type, INamedTypeSymbol)
            If named Is Nothing Then
                Return type.MetadataName
            End If

            Dim prefix = ""
            If named.ContainingType IsNot Nothing Then
                prefix = Identity(named.ContainingType) & "+"
            ElseIf named.ContainingNamespace IsNot Nothing AndAlso Not named.ContainingNamespace.IsGlobalNamespace Then
                prefix = named.ContainingNamespace.ToDisplayString() & "."
            End If

            Dim suffix = If(named.TypeArguments.IsEmpty, "", "(" & String.Join(",", named.TypeArguments.Select(Function(argument) Identity(argument))) & ")")
            Return prefix & named.MetadataName & suffix
        End Function

        Private Sub AssertMatchesCSharp(reference As MetadataReference, metadataName As String)
            Dim vbCompilation = CreateCompilation("", references:={reference}, targetFramework:=TargetFramework.Mscorlib40)
            Dim csCompilation = CreateCSharpCompilation(
                "",
                referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Mscorlib40).Concat({reference}),
                parseOptions:=CSharpParseOptions.Default.WithLanguageVersion(CSharp.LanguageVersion.CSharp15),
                compilationOptions:=New CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            AssertDerivedEqual(csCompilation, vbCompilation, metadataName)
        End Sub

        Private Shared Sub AssertUnsupportedClosedClasses(compilation As VisualBasicCompilation)
            Dim diagnostics = compilation.GetDiagnostics()
            Assert.Contains(diagnostics, Function(diagnostic) diagnostic.Id = "BC37319" AndAlso diagnostic.GetMessage().Contains("ClosedClasses"))
        End Sub

        Private Const PairLibrary As String = "
public closed class Pair<A, B>;
public class Same<T> : Pair<T, T>;
public class Flip<X, Y> : Pair<Y, X>;
public class Left<T> : Pair<T, string>;
public class Fixed : Pair<int, string>;
"

        Private Const NestedRepeatedLibrary As String = "
public class Holder<T> { }
public class SameArray<T> : Pair<T[], T[]>;
public class NestedSame<T> : Pair<Holder<T>, Holder<T>>;
"

        Private Const ModifierImage As String = "
.namespace System.Runtime.CompilerServices
{
.class public auto ansi beforefieldinit IsClosedTypeAttribute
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
.class public abstract auto ansi beforefieldinit C`1<T>
       extends [mscorlib]System.Object
{
  .custom instance void System.Runtime.CompilerServices.IsClosedTypeAttribute::.ctor() = (01 00 00 00)
  .method family hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .maxstack 8
    ldarg.0
    call instance void [mscorlib]System.Object::.ctor()
    ret
  }
}
.class public auto ansi beforefieldinit Plain
       extends class C`1<int32>
{
  .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .maxstack 8
    ldarg.0
    call instance void class C`1<int32>::.ctor()
    ret
  }
}
.class public auto ansi beforefieldinit Modified
       extends class C`1<int32 modopt([mscorlib]System.Runtime.CompilerServices.IsConst)>
{
  .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .maxstack 8
    ldarg.0
    call instance void class C`1<int32 modopt([mscorlib]System.Runtime.CompilerServices.IsConst)>::.ctor()
    ret
  }
}
.class public auto ansi beforefieldinit ModifiedRequired
       extends class C`1<int32 modreq([mscorlib]System.Runtime.CompilerServices.IsConst)>
{
  .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .maxstack 8
    ldarg.0
    call instance void class C`1<int32 modreq([mscorlib]System.Runtime.CompilerServices.IsConst)>::.ctor()
    ret
  }
}
.class public auto ansi beforefieldinit ModifiedBoth
       extends class C`1<int32 modopt([mscorlib]System.Runtime.CompilerServices.IsConst) modopt([mscorlib]System.Runtime.CompilerServices.IsLong)>
{
  .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .maxstack 8
    ldarg.0
    call instance void class C`1<int32 modopt([mscorlib]System.Runtime.CompilerServices.IsConst) modopt([mscorlib]System.Runtime.CompilerServices.IsLong)>::.ctor()
    ret
  }
}
.class public auto ansi beforefieldinit ModifiedReversed
       extends class C`1<int32 modopt([mscorlib]System.Runtime.CompilerServices.IsLong) modopt([mscorlib]System.Runtime.CompilerServices.IsConst)>
{
  .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .maxstack 8
    ldarg.0
    call instance void class C`1<int32 modopt([mscorlib]System.Runtime.CompilerServices.IsLong) modopt([mscorlib]System.Runtime.CompilerServices.IsConst)>::.ctor()
    ret
  }
}
.class public auto ansi beforefieldinit ModGeneric`1<T>
       extends class C`1<!0 modopt([mscorlib]System.Runtime.CompilerServices.IsLong)>
{
  .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .maxstack 8
    ldarg.0
    call instance void class C`1<!0 modopt([mscorlib]System.Runtime.CompilerServices.IsLong)>::.ctor()
    ret
  }
}
.class public auto ansi beforefieldinit ArrayMod`1<T>
       extends class C`1<!0 modopt([mscorlib]System.Runtime.CompilerServices.IsConst)[]>
{
  .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .maxstack 8
    ldarg.0
    call instance void class C`1<!0 modopt([mscorlib]System.Runtime.CompilerServices.IsConst)[]>::.ctor()
    ret
  }
}
"

        Private Const MarkerOnlyImage As String = "
.namespace System.Runtime.CompilerServices
{
.class public auto ansi beforefieldinit IsClosedTypeAttribute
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
.class public abstract auto ansi beforefieldinit Marked
       extends [mscorlib]System.Object
{
  .custom instance void System.Runtime.CompilerServices.IsClosedTypeAttribute::.ctor() = (01 00 00 00)
  .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .maxstack 8
    ldarg.0
    call instance void [mscorlib]System.Object::.ctor()
    ret
  }
}
.class public auto ansi beforefieldinit Plain
       extends [mscorlib]System.Object
{
  .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .maxstack 8
    ldarg.0
    call instance void [mscorlib]System.Object::.ctor()
    ret
  }
}
"

        Private Const FeatureOnlyImage As String = "
.namespace System.Runtime.CompilerServices
{
.class public auto ansi beforefieldinit CompilerFeatureRequiredAttribute
       extends [mscorlib]System.Attribute
{
  .method public hidebysig specialname rtspecialname instance void .ctor(string feature) cil managed
  {
    .maxstack 1
    ldarg.0
    call instance void [mscorlib]System.Attribute::.ctor()
    ret
  }
}
}
.class public auto ansi beforefieldinit FeatureOnly
       extends [mscorlib]System.Object
{
  .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .custom instance void System.Runtime.CompilerServices.CompilerFeatureRequiredAttribute::.ctor(string) = (01 00 0D 43 6C 6F 73 65 64 43 6C 61 73 73 65 73 00 00)
    .maxstack 8
    ldarg.0
    call instance void [mscorlib]System.Object::.ctor()
    ret
  }
}
"

        Private Const MalformedImage As String = "
.namespace System.Runtime.CompilerServices
{
.class public auto ansi beforefieldinit IsClosedTypeAttribute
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
.class interface public abstract auto ansi IMarked
{
  .custom instance void System.Runtime.CompilerServices.IsClosedTypeAttribute::.ctor() = (01 00 00 00)
}
.class public abstract auto ansi beforefieldinit Marked
       extends [mscorlib]System.Object
{
  .custom instance void System.Runtime.CompilerServices.IsClosedTypeAttribute::.ctor() = (01 00 00 00)
  .method family hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .maxstack 8
    ldarg.0
    call instance void [mscorlib]System.Object::.ctor()
    ret
  }
}
.class public auto ansi beforefieldinit Derived
       extends Marked
{
  .method public hidebysig specialname rtspecialname instance void .ctor() cil managed
  {
    .maxstack 8
    ldarg.0
    call instance void Marked::.ctor()
    ret
  }
}
"
    End Class

End Namespace
