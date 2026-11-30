' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.Reflection
Imports System.Reflection.Metadata
Imports System.Reflection.PortableExecutable
Imports Microsoft.CodeAnalysis.Emit
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    Public Class ExtensionPropertyTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)
        Private Shared ReadOnly Vb17_13 As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VisualBasic17_13)

        <Fact>
        Public Sub ExtensionProperty_ReceiverIsPassed()
            Dim compilation = CreateCompilation("
Module StringExtensions
    Extension(s As String)
        Public ReadOnly Property WordCount As Integer
            Get
                Return s.Length
            End Get
        End Property
    End Extension
End Module

Module Program
    Sub Main()
        System.Console.Write(""hi"".WordCount)
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)

            CompileAndVerify(compilation, expectedOutput:="2").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionIndexer_ReceiverAndIndexArePassed()
            Dim compilation = CreateCompilation("
Class Box
    Public Value As String
End Class

Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Item(index As Integer) As Char
            Get
                Return box.Value(index)
            End Get
        End Property
    End Extension
End Module

Module Program
    Sub Main()
        Dim box As New Box()
        box.Value = ""hi""
        System.Console.Write(box(0))
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)

            CompileAndVerify(compilation, expectedOutput:="h").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionSharedMember_CalledOnExtendedType()
            Dim compilation = CreateCompilation("
Module StringExtensions
    Extension(s As String)
        Public Shared Function Twice(value As String) As String
            Return value & value
        End Function

        Public Shared ReadOnly Property Marker As String
            Get
                Return ""!""
            End Get
        End Property
    End Extension
End Module

Module Program
    Sub Main()
        System.Console.Write(String.Twice(""hi""))
        System.Console.Write(String.Marker)
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)

            CompileAndVerify(compilation, expectedOutput:="hihi!").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_RejectedOutsideModule()
            Dim compilation = CreateCompilation("
Class C
    Extension(s As String)
        Public ReadOnly Property WordCount As Integer
            Get
                Return s.Length
            End Get
        End Property
    End Extension
End Class
", parseOptions:=VbNext)

            compilation.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_ExtensionMethodNotInModule, "Extension(s As String)").WithLocation(3, 5))
        End Sub

        <Fact>
        Public Sub ExtensionProperty_RejectedOn17_13()
            Dim compilation = CreateCompilation("
Module StringExtensions
    Extension(s As String)
        Public ReadOnly Property WordCount As Integer
            Get
                Return s.Length
            End Get
        End Property
    End Extension
End Module
", parseOptions:=Vb17_13)

            compilation.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_ExpectedDeclaration, "Extension").WithLocation(3, 5),
                Diagnostic(ERRID.ERR_NameNotDeclared1, "s").WithArguments("s").WithLocation(6, 24),
                Diagnostic(ERRID.ERR_UnrecognizedEnd, "End").WithLocation(9, 5))
        End Sub

        <Fact>
        Public Sub ExtensionProperty_DeclaredSymbols()
            Dim compilation = CreateCompilation("
Module StringExtensions
    Extension(s As String)
        Public ReadOnly Property WordCount As Integer
            Get
                Return s.Length
            End Get
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)

            compilation.AssertNoDiagnostics()
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim propertyBlock = tree.GetRoot().DescendantNodes().OfType(Of Microsoft.CodeAnalysis.VisualBasic.Syntax.PropertyBlockSyntax)().Single()
            Dim wordCount = model.GetDeclaredSymbol(propertyBlock.PropertyStatement)
            Assert.Equal("ReadOnly Property StringExtensions.WordCount(s As System.String) As System.Int32", wordCount.ToTestDisplayString())
            Dim getter = model.GetDeclaredSymbol(propertyBlock.Accessors.Single().AccessorStatement)
            Assert.Same(DirectCast(wordCount, IPropertySymbol).GetMethod, getter)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_MetadataReference_NamedAccessAndExtensionMethod()
            Dim producer = ExtensionProducer()
            Dim consumer = CreateCompilation(ExtensionConsumer(includeDefaultIndex:=False), references:={producer.EmitToImageReference()}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(consumer, expectedOutput:="!h2").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_ReferenceAssembly_NamedAccess()
            Dim producer = ExtensionProducer()
            Dim image = producer.EmitToArray(options:=New EmitOptions(metadataOnly:=True))
            Dim sawGrouping = False
            Dim sawMarker = False
            Dim sawGroupingProperty = False
            Dim sawImplementation = False
            Dim sawModuleProperty = False
            Using stream = New IO.MemoryStream(image.ToArray())
                Using pe = New PEReader(stream)
                    Dim reader = pe.GetMetadataReader()
                    For Each handle In reader.TypeDefinitions
                        Dim type = reader.GetTypeDefinition(handle)
                        Dim name = reader.GetString(type.Name)
                        If name = "BoxExtensions" Then
                            For Each propertyHandle In type.GetProperties()
                                If reader.GetString(reader.GetPropertyDefinition(propertyHandle).Name) = "Marker" Then
                                    sawModuleProperty = True
                                End If
                            Next

                            For Each methodHandle In type.GetMethods()
                                If reader.GetString(reader.GetMethodDefinition(methodHandle).Name) = "get_Marker" Then
                                    sawImplementation = True
                                End If
                            Next
                        ElseIf name.StartsWith("<G>$", StringComparison.Ordinal) Then
                            sawGrouping = True
                            For Each propertyHandle In type.GetProperties()
                                If reader.GetString(reader.GetPropertyDefinition(propertyHandle).Name) = "Marker" Then
                                    sawGroupingProperty = True
                                End If
                            Next

                            For Each nestedHandle In type.GetNestedTypes()
                                If reader.GetString(reader.GetTypeDefinition(nestedHandle).Name).StartsWith("<M>$", StringComparison.Ordinal) Then
                                    sawMarker = True
                                End If
                            Next
                        End If
                    Next
                End Using
            End Using

            Assert.True(sawGrouping)
            Assert.True(sawMarker)
            Assert.True(sawGroupingProperty)
            Assert.True(sawImplementation)
            Assert.False(sawModuleProperty)

            Dim reference = MetadataReference.CreateFromImage(image)
            Dim consumer = CreateCompilation(ExtensionConsumer(includeDefaultIndex:=False), references:={reference}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            consumer.VerifyDiagnostics()
            Dim tree = consumer.SyntaxTrees.Single()
            Dim model = consumer.GetSemanticModel(tree)
            Dim markerAccess = tree.GetRoot().DescendantNodes().OfType(Of Syntax.MemberAccessExpressionSyntax)().Single(Function(access) access.Name.Identifier.ValueText = "Marker")
            Assert.Equal("Marker", model.GetSymbolInfo(markerAccess).Symbol.Name)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_CSharpConsumesNamedPropertyAndIndexer()
            Dim producer = ExtensionProducer()
            Dim csharp = CreateCSharpCompilation("
class Program
{
    static void Main()
    {
        var box = new Box();
        box.Value = ""hi"";
        System.Console.Write(box.Marker);
        System.Console.Write(box[0]);
    }
}
", referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net100).Concat({producer.EmitToImageReference()}),
               compilationOptions:=New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.ConsoleApplication))
            VerifyNet100CSharpConsumer(csharp, "!h")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_PeReference_DefaultIndexBinds()
            Dim producer = ExtensionProducer()
            Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        box.Value = ""hi""
        System.Console.Write(box(0))
        System.Console.Write(box.Item(0))
    End Sub
End Module
", references:={producer.EmitToImageReference()}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)

            CompileAndVerify(consumer, expectedOutput:="hh").VerifyDiagnostics()
            AssertDefaultProperty(consumer, "box(0)", "Item")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_MetadataOnly_DefaultIndexBinds()
            Dim producer = ExtensionProducer()
            Dim reference = MetadataReference.CreateFromImage(producer.EmitToArray(options:=New EmitOptions(metadataOnly:=True)))
            Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        Dim value = box(0)
    End Sub
End Module
", references:={reference}, parseOptions:=VbNext)

            consumer.VerifyDiagnostics()
            AssertDefaultProperty(consumer, "box(0)", "Item")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_PeReference_ReadWriteDefaultAccessBinds()
            Dim producer = CreateCompilation("
Public Class Box
    Public Value As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public Property Item(index As Integer) As Char
            Get
                Return box.Value(index)
            End Get
            Set(value As Char)
                box.Value = value
            End Set
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        box.Value = ""hi""
        box(0) = ""z""c
        System.Console.Write(box.Value)
        box.Item(0) = ""y""c
        System.Console.Write(box.Value)
        System.Console.Write(box(0))
    End Sub
End Module
", references:={producer.EmitToImageReference()}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)

            CompileAndVerify(consumer, expectedOutput:="zyy").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_InterfaceDefaultIndexBinds()
            Dim producer = CreateCompilation("
Public Interface IText
    Function Text() As String
End Interface
Public Class NamedText
    Implements IText
    Public Function Text() As String Implements IText.Text
        Return ""cat""
    End Function
End Class
Public Module TextExtensions
    Extension(text As IText)
        Public ReadOnly Property Item(index As Integer) As Char
            Get
                Return text.Text()(index)
            End Get
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim source = "
Module Program
    Sub Main()
        Dim text As IText = New NamedText()
        System.Console.Write(text(0))
        Dim concrete As New NamedText()
        System.Console.Write(concrete(0))
    End Sub
End Module
"
            CompileAndVerify(CreateCompilation(producer.SyntaxTrees.Single().ToString() & source, options:=TestOptions.ReleaseExe, parseOptions:=VbNext), expectedOutput:="cc").VerifyDiagnostics()
            Dim consumer = CreateCompilation(source, references:={producer.EmitToImageReference()}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(consumer, expectedOutput:="cc").VerifyDiagnostics()
            AssertDefaultProperty(consumer, "text(0)", "Item")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_StructurePeDefaultIndexBinds()
            Dim producer = CreateCompilation("
Public Structure Pair
    Public N As Integer
End Structure
Public Module PairExtensions
    Extension(pair As Pair)
        Public ReadOnly Property Item(index As Integer) As Integer
            Get
                Return pair.N + index
            End Get
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim pair As Pair
        pair.N = 2
        System.Console.Write(pair(1))
    End Sub
End Module
", references:={producer.EmitToImageReference()}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)

            CompileAndVerify(consumer, expectedOutput:="3").VerifyDiagnostics()
            AssertDefaultProperty(consumer, "pair(1)", "Item")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_GenericPeDefaultIndexBinds()
            Dim producer = CreateCompilation("
Public Class Holder(Of T)
    Public Value As T
End Class
Public Module HolderExtensions
    Extension(holder As Holder(Of Integer))
        Public ReadOnly Property Item(index As Integer) As Integer
            Get
                Return holder.Value + index
            End Get
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim holder As New Holder(Of Integer)()
        holder.Value = 4
        System.Console.Write(holder(1))
    End Sub
End Module
", references:={producer.EmitToImageReference()}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)

            CompileAndVerify(consumer, expectedOutput:="5").VerifyDiagnostics()
            AssertDefaultProperty(consumer, "holder(1)", "Item")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_CompilationReference_DefaultIndexRejectedBelowVbNext()
            Dim producer = ExtensionProducer()
            For Each parseOptions In LegacyParseOptions()
                Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        Dim value = box(0)
        Dim count = ""ab"".WordCount()
    End Sub
End Module
", references:={producer.ToMetadataReference()}, parseOptions:=parseOptions)
                Assert.Equal(LanguageVersion.VisualBasic17_13, consumer.LanguageVersion)
                consumer.VerifyDiagnostics(
                    Diagnostic(ERRID.ERR_NoDefaultNotExtend1, "box").WithArguments("Box").WithLocation(5, 21))
                Assert.Null(consumer.GetSemanticModel(consumer.SyntaxTrees.Single()).GetSymbolInfo(DefaultInvocation(consumer, "box(0)")).Symbol)
                AssertBoundName(consumer, "WordCount")
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_RetargetedPe_DefaultIndexFollowsConsumerLanguageVersion()
            Dim lib1 = CreateCompilation("
<Assembly: System.Reflection.AssemblyVersion(""1.0.0.0"")>
Public Class Box
    Public Value As String
End Class
", assemblyName:="Lib", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim lib2 = CreateCompilation("
<Assembly: System.Reflection.AssemblyVersion(""1.0.1.0"")>
Public Class Box
    Public Value As String
End Class
", assemblyName:="Lib", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim producer = CreateCompilation("
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Item(index As Integer) As Char
            Get
                Return box.Value(index)
            End Get
        End Property
    End Extension
    <System.Runtime.CompilerServices.Extension>
    Public Function WordCount(box As Box) As Integer
        Return box.Value.Length
    End Function
End Module
", references:={lib1.EmitToImageReference()}, assemblyName:="RetargetProducer", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim source = "
Module Program
    Sub Main()
        Dim box As New Box()
        box.Value = ""hi""
        Dim named = box.Item(0)
        Dim value = box(0)
        Dim count = box.WordCount()
    End Sub
End Module
"
            Dim legacy = CreateCompilation(source, references:={lib2.EmitToImageReference(), producer.EmitToImageReference()}, assemblyName:="RetargetConsumer", parseOptions:=Vb17_13)
            Assert.Equal(LanguageVersion.VisualBasic17_13, legacy.LanguageVersion)
            legacy.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_NameNotMember2, "box.Item").WithArguments("Item", "Box").WithLocation(6, 21),
                Diagnostic(ERRID.ERR_NoDefaultNotExtend1, "box").WithArguments("Box").WithLocation(7, 21))
            AssertBoundName(legacy, "WordCount")

            Dim current = CreateCompilation(source, references:={lib2.EmitToImageReference(), producer.EmitToImageReference()}, assemblyName:="RetargetConsumer", parseOptions:=VbNext)
            current.VerifyDiagnostics()
            AssertDefaultProperty(current, "box(0)", "Item")
            Dim [property] = DirectCast(current.GetSemanticModel(current.SyntaxTrees.Single()).GetSymbolInfo(DefaultInvocation(current, "box(0)")).Symbol, IPropertySymbol)
            Dim reducedFrom = [property].GetType().GetProperty("ReducedFrom", BindingFlags.Instance Or BindingFlags.Public Or BindingFlags.NonPublic).GetValue([property])
            Assert.Contains("PEExtensionPropertySymbol", reducedFrom.GetType().Name)
            Dim receiver = [property].GetType().GetProperty("ReceiverType", BindingFlags.Instance Or BindingFlags.Public Or BindingFlags.NonPublic).GetValue([property])
            Dim receiverType = DirectCast(receiver, ITypeSymbol)
            Assert.Equal("Lib", receiverType.ContainingAssembly.Name)
            Assert.Equal(New Version(1, 0, 1, 0), receiverType.ContainingAssembly.Identity.Version)
            Assert.NotNull([property].GetMethod)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_FriendPeDefaultIndexBinds()
            Dim producer = CreateCompilation("
<Assembly: System.Runtime.CompilerServices.InternalsVisibleTo(""FriendConsumer"")>
Public Class Box
    Public Value As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Friend ReadOnly Property Item(index As Integer) As Char
            Get
                Return box.Value(index)
            End Get
        End Property
    End Extension
End Module
", assemblyName:="FriendProducer", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        box.Value = ""hi""
        System.Console.Write(box(0))
    End Sub
End Module
", references:={producer.EmitToImageReference()}, assemblyName:="FriendConsumer", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)

            CompileAndVerify(consumer, expectedOutput:="h").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_UnauthorizedFriendDefaultIndexIsRejected()
            Dim producer = CreateCompilation("
<Assembly: System.Runtime.CompilerServices.InternalsVisibleTo(""FriendConsumer"")>
Public Class Box
    Public Value As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Friend ReadOnly Property Item(index As Integer) As Char
            Get
                Return box.Value(index)
            End Get
        End Property
    End Extension
End Module
", assemblyName:="FriendProducer", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        Dim value = box(0)
    End Sub
End Module
", references:={producer.EmitToImageReference()}, assemblyName:="OtherConsumer", parseOptions:=VbNext)
            Assert.Null(consumer.GetSemanticModel(consumer.SyntaxTrees.Single()).GetSymbolInfo(DefaultInvocation(consumer, "box(0)")).Symbol)
            Assert.Contains(consumer.GetDiagnostics(), Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_PeMultipleParameterizedPropertiesAreAmbiguous()
            For Each order In {New String() {"Item", "At", "Cell"}, New String() {"Cell", "At", "Item"}}
                Dim properties = String.Join(Environment.NewLine, order.Select(Function(name) "
        Public ReadOnly Property " & name & "(index As Integer) As Char
            Get
                Return box.Value(index)
            End Get
        End Property"))
                Dim producer = CreateCompilation("
Public Class Box
    Public Value As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
" & properties & "
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
                Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        Dim named = box.At(0)
        Dim value = box(0)
    End Sub
End Module
", references:={producer.EmitToImageReference()}, parseOptions:=VbNext)
                AssertBoundName(consumer, "At")
                Dim info = consumer.GetSemanticModel(consumer.SyntaxTrees.Single()).GetSymbolInfo(DefaultInvocation(consumer, "box(0)"))
                Assert.Null(info.Symbol)
                Assert.Equal(CandidateReason.OverloadResolutionFailure, info.CandidateReason)
                Assert.Equal(3, info.CandidateSymbols.Length)
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_PeDifferentSignaturesResolve()
            Dim producer = CreateCompilation("
Public Class Box
    Public Value As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Item(index As Integer) As Char
            Get
                Return box.Value(index)
            End Get
        End Property
        Public ReadOnly Property At(name As String) As Char
            Get
                Return name(0)
            End Get
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        box.Value = ""hi""
        Dim byIndex = box(0)
        Dim byName = box(""ab"")
    End Sub
End Module
", references:={producer.EmitToImageReference()}, parseOptions:=VbNext)
            consumer.VerifyDiagnostics()
            AssertDefaultProperty(consumer, "box(0)", "Item")
            AssertDefaultProperty(consumer, "box(""ab"")", "At")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_InstanceDefaultPropertyWinsOverExtension()
            Dim compilation = CreateCompilation("
Public Class Box
    Default Public ReadOnly Property Slot(index As Integer) As Char
        Get
            Return ""s""c
        End Get
    End Property
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Item(index As Integer) As Char
            Get
                Return ""e""c
            End Get
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        Dim value = box(0)
    End Sub
End Module
", parseOptions:=VbNext)
            compilation.VerifyDiagnostics()
            AssertDefaultProperty(compilation, "box(0)", "Slot")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_ArrayAndDelegateAreNotExtensionDefaults()
            Dim compilation = CreateCompilation("
Option Strict On
Public Class Box
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Item(index As Integer) As Char
            Get
                Return ""e""c
            End Get
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim letters() As String = {""ab""}
        Dim grid(,) As Integer = {{1}}
        Dim callback As System.Func(Of Integer, Integer) = Function(n) n
        Dim late As Object = New Box()
        Dim letter = letters(0)
        Dim cell = grid(0, 0)
        Dim called = callback(1)
        Dim rejected = late(0)
    End Sub
End Module
", parseOptions:=VbNext)
            compilation.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_StrictDisallowsLateBinding, "late").WithLocation(23, 24))
            Assert.Null(compilation.GetSemanticModel(compilation.SyntaxTrees.Single()).GetSymbolInfo(DefaultInvocation(compilation, "letters(0)")).Symbol)
            Assert.Equal("Invoke", compilation.GetSemanticModel(compilation.SyntaxTrees.Single()).GetSymbolInfo(DefaultInvocation(compilation, "callback(1)")).Symbol.Name)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_PeReference_NotBoundOn17_13()
            Dim producer = ExtensionProducer()
            Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        Dim marker = box.Marker
        Dim count = ""ab"".WordCount()
    End Sub
End Module
", references:={producer.EmitToImageReference()}, parseOptions:=Vb17_13)

            consumer.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_NameNotMember2, "box.Marker").WithArguments("Marker", "Box").WithLocation(5, 22))
        End Sub

        <Fact>
        Public Sub ExtensionProperty_CompilationReference_RejectedBelowVbNext()
            ' Replaces ExtensionProperty_CompilationReference_BindsWithoutVbNextGate.
            ' That test expected a 17.13 compilation reference to bind Marker. The owner accepted
            ' that result as a defect. Legacy consumers now reject the property through every reference kind.
            Dim producer = ExtensionProducer()
            Dim implementation = producer.EmitToImageReference()
            Dim metadataOnly = MetadataReference.CreateFromImage(producer.EmitToArray(options:=New EmitOptions(metadataOnly:=True)))
            For Each parseOptions In LegacyParseOptions()
                For Each reference In {producer.ToMetadataReference(), implementation, metadataOnly}
                    Dim consumer = CreateMarkerConsumer(reference, parseOptions)
                    Assert.Equal(LanguageVersion.VisualBasic17_13, consumer.LanguageVersion)
                    consumer.VerifyDiagnostics(
                        Diagnostic(ERRID.ERR_NameNotMember2, "box.Marker").WithArguments("Marker", "Box").WithLocation(5, 22))
                    Dim access = consumer.SyntaxTrees.Single().GetRoot().DescendantNodes().OfType(Of Syntax.MemberAccessExpressionSyntax)().Single()
                    Dim info = consumer.GetSemanticModel(consumer.SyntaxTrees.Single()).GetSymbolInfo(access)
                    Assert.Null(info.Symbol)
                    Assert.Empty(info.CandidateSymbols)
                Next
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_VbNext_BindsAcrossReferenceKinds()
            Dim producer = ExtensionProducer()
            Dim implementation = producer.EmitToImageReference()
            Dim metadataOnly = MetadataReference.CreateFromImage(producer.EmitToArray(options:=New EmitOptions(metadataOnly:=True)))
            For Each reference In {producer.ToMetadataReference(), implementation, metadataOnly}
                Dim consumer = CreateMarkerConsumer(reference, VbNext)
                Assert.Equal(LanguageVersion.VbNext, consumer.LanguageVersion)
                consumer.VerifyDiagnostics()
                AssertMarkerSymbol(consumer, producer.AssemblyName)
            Next

            Dim same = CreateCompilation(ExtensionProducerSource() & "
Module Program
    Sub Main()
        Dim box As New Box()
        Dim marker = box.Marker
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            same.VerifyDiagnostics()
            AssertMarkerSymbol(same, same.AssemblyName)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_LegacyCompilationReference_RejectsRepresentativeForms()
            Dim producer = FormsProducer()
            Dim consumer = CreateCompilation(FormsConsumerSource(), references:={producer.ToMetadataReference()}, parseOptions:=Vb17_13)
            Assert.Equal(LanguageVersion.VisualBasic17_13, consumer.LanguageVersion)
            AssertRejectedForms(consumer)
            AssertBoundName(consumer, "InstanceName")
            AssertBoundName(consumer, "WordCount")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_DefaultAndLatestCompilationReference_RejectRepresentativeForms()
            For Each parseOptions In {VisualBasicParseOptions.Default, New VisualBasicParseOptions(LanguageVersion.Latest)}
                Dim producer = FormsProducer()
                Dim consumer = CreateCompilation(FormsConsumerSource(), references:={producer.ToMetadataReference()}, parseOptions:=parseOptions)
                Assert.Equal(LanguageVersion.VisualBasic17_13, consumer.LanguageVersion)
                AssertRejectedForms(consumer)
                AssertBoundName(consumer, "WordCount")
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_VbNextCompilationReference_BindsRepresentativeForms()
            Dim producer = FormsProducer()
            Dim consumer = CreateCompilation(FormsConsumerSource(), references:={producer.ToMetadataReference()}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            consumer.VerifyDiagnostics()
            For Each name In {"Marker", "Sink", "ValueText", "Item", "Initial", "Doubled", "FirstOrZero", "InstanceName", "WordCount"}
                AssertBoundName(consumer, name)
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_CompilationReference_CompletesObsoleteState()
            Dim producer = CreateCompilation("
Imports System
Public Class Box
End Class
Public Module BoxExtensions
    Extension(box As Box)
        <Obsolete(""retired"")>
        Public ReadOnly Property Tag As String
            Get
                Return ""tag""
            End Get
        End Property
        <Obsolete(""do not write"", True)>
        Public WriteOnly Property Sink As String
            Set(value As String)
            End Set
        End Property
        Public ReadOnly Property Plain As String
            Get
                Return ""plain""
            End Get
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            producer.VerifyDiagnostics()

            Dim consumerSource = "
Module Program
    Sub Main()
        Dim box As New Box()
        Dim plain = box.Plain
        Dim tag = box.Tag
        box.Sink = ""x""
    End Sub
End Module
"
            Dim consumer = CreateCompilation(consumerSource, references:={producer.ToMetadataReference()}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            consumer.VerifyDiagnostics(
                Diagnostic(ERRID.WRN_UseOfObsoleteSymbol2, "box.Tag").WithArguments("Public ReadOnly Property Tag As String", "retired").WithLocation(6, 19),
                Diagnostic(ERRID.ERR_UseOfObsoleteSymbol2, "box.Sink").WithArguments("Public WriteOnly Property Sink As String", "do not write").WithLocation(7, 9))

            Dim together = producer.AddSyntaxTrees(VisualBasicSyntaxTree.ParseText(consumerSource, options:=VbNext))
            Dim togetherDiagnostics = together.GetDiagnostics()
            Assert.Contains(togetherDiagnostics, Function(diagnostic) diagnostic.Code = ERRID.WRN_UseOfObsoleteSymbol2)
            Assert.Contains(togetherDiagnostics, Function(diagnostic) diagnostic.Code = ERRID.ERR_UseOfObsoleteSymbol2)

            Dim emitted = producer.EmitToArray()
            Assert.Contains("ObsoleteAttribute", MemberAttributeNames(emitted, "Tag", grouping:=True, isProperty:=True))
            Assert.Contains("ObsoleteAttribute", MemberAttributeNames(emitted, "Sink", grouping:=True, isProperty:=True))
            Assert.DoesNotContain("ObsoleteAttribute", MemberAttributeNames(emitted, "Plain", grouping:=True, isProperty:=True))

            Dim image = producer.EmitToImageReference()
            Dim fromImage = CreateCompilation(consumerSource, references:={image}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            fromImage.VerifyDiagnostics(
                Diagnostic(ERRID.WRN_UseOfObsoleteSymbol2, "box.Tag").WithArguments("Public ReadOnly Property Tag As String", "retired").WithLocation(6, 19),
                Diagnostic(ERRID.ERR_UseOfObsoleteSymbol2, "box.Sink").WithArguments("Public WriteOnly Property Sink As String", "do not write").WithLocation(7, 9))

            Dim metadataOnly = MetadataReference.CreateFromImage(producer.EmitToArray(options:=New EmitOptions(metadataOnly:=True)))
            Dim fromMetadata = CreateCompilation(consumerSource, references:={metadataOnly}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            fromMetadata.VerifyDiagnostics(
                Diagnostic(ERRID.WRN_UseOfObsoleteSymbol2, "box.Tag").WithArguments("Public ReadOnly Property Tag As String", "retired").WithLocation(6, 19),
                Diagnostic(ERRID.ERR_UseOfObsoleteSymbol2, "box.Sink").WithArguments("Public WriteOnly Property Sink As String", "do not write").WithLocation(7, 9))

            Dim csharp = CreateCSharpCompilation("
class Program
{
    static void Main()
    {
        var box = new Box();
        var plain = box.Plain;
        var tag = box.Tag;
        box.Sink = ""x"";
    }
}
", referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net100).Concat({image}),
               compilationOptions:=New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            Dim csharpDiagnostics = csharp.GetDiagnostics()
            Assert.Contains(csharpDiagnostics, Function(diagnostic) diagnostic.Id = "CS0618" AndAlso diagnostic.GetMessage().Contains("retired"))
            Assert.Contains(csharpDiagnostics, Function(diagnostic) diagnostic.Id = "CS0619" AndAlso diagnostic.GetMessage().Contains("do not write"))
            Assert.DoesNotContain(csharpDiagnostics, Function(diagnostic) diagnostic.GetMessage().Contains("Plain"))
        End Sub

        <Fact>
        Public Sub ExtensionProperty_MetadataPreservesPropertyAndAccessorAttributes()
            Dim producer = CreateCompilation("
Imports System
<AttributeUsage(AttributeTargets.Property, AllowMultiple:=True)>
Public Class NoteAttribute
    Inherits Attribute
    Public Sub New(text As String)
    End Sub
    Public Property Extra As Integer
End Class
<AttributeUsage(AttributeTargets.Method, AllowMultiple:=True)>
Public Class AccessorNoteAttribute
    Inherits Attribute
    Public Sub New(text As String)
    End Sub
End Class
Public Class Box
End Class
Public Module BoxExtensions
    Extension(box As Box)
        <Note(""kept"", Extra:=4)>
        <Note(""also"")>
        Public Property Item(index As Integer) As String
            <AccessorNote(""read"")>
            Get
                Return ""value""
            End Get
            <AccessorNote(""write"")>
            Set(value As String)
            End Set
        End Property
        Public ReadOnly Property Plain As String
            Get
                Return ""plain""
            End Get
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll.WithDeterministic(True), parseOptions:=VbNext)
            producer.VerifyDiagnostics()

            Dim emitted = producer.EmitToArray()
            Dim groupingProperty = MemberAttributeNames(emitted, "Item", grouping:=True, isProperty:=True)
            Assert.Equal("ExtensionMarkerAttribute,NoteAttribute,NoteAttribute", groupingProperty)
            Assert.Equal(0, AttributeCount(groupingProperty, "AccessorNoteAttribute"))
            Assert.Contains("AccessorNoteAttribute", MemberAttributeNames(emitted, "get_Item", grouping:=True, isProperty:=False))
            Assert.Contains("AccessorNoteAttribute", MemberAttributeNames(emitted, "set_Item", grouping:=True, isProperty:=False))
            Assert.Contains("AccessorNoteAttribute", MemberAttributeNames(emitted, "get_Item", grouping:=False, isProperty:=False))
            Assert.Contains("AccessorNoteAttribute", MemberAttributeNames(emitted, "set_Item", grouping:=False, isProperty:=False))
            Assert.Equal(0, AttributeCount(MemberAttributeNames(emitted, "Plain", grouping:=True, isProperty:=True), "NoteAttribute"))

            Dim consumerSource = "
Module Program
    Sub Main()
        Dim box As New Box()
        Dim plain = box.Plain
        Dim named = box.Item(1)
        Dim defaultValue = box(1)
        box.Item(1) = ""named""
        box(1) = ""default""
    End Sub
End Module
"
            Dim fromImage = CreateCompilation(consumerSource, references:={producer.EmitToImageReference()}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            fromImage.VerifyDiagnostics()
            Dim model = fromImage.GetSemanticModel(fromImage.SyntaxTrees.Single())
            Dim itemAccess = fromImage.SyntaxTrees.Single().GetRoot().DescendantNodes().OfType(Of Syntax.MemberAccessExpressionSyntax)().First(Function(access) access.Name.Identifier.ValueText = "Item")
            Dim item = DirectCast(model.GetSymbolInfo(itemAccess).Symbol, IPropertySymbol)
            Dim notes = item.GetAttributes().Where(Function(attribute) attribute.AttributeClass.Name = "NoteAttribute").ToArray()
            Assert.Equal(2, notes.Length)
            Assert.Equal(1, item.GetAttributes().Count(Function(attribute) attribute.AttributeClass.Name = "ExtensionMarkerAttribute"))
            Assert.Equal("kept", notes(0).ConstructorArguments(0).Value)
            Assert.Equal(4, notes(0).NamedArguments(0).Value.Value)
            Assert.Equal("also", notes(1).ConstructorArguments(0).Value)
            Assert.Equal("read", item.GetMethod.GetAttributes().Single(Function(attribute) attribute.AttributeClass.Name = "AccessorNoteAttribute").ConstructorArguments(0).Value)
            Assert.Equal("write", item.SetMethod.GetAttributes().Single(Function(attribute) attribute.AttributeClass.Name = "AccessorNoteAttribute").ConstructorArguments(0).Value)
            Dim plainAttributes = BoundProperty(fromImage, "Plain").GetAttributes()
            Assert.Equal(1, plainAttributes.Length)
            Assert.Equal("ExtensionMarkerAttribute", plainAttributes.Single().AttributeClass.Name)
            Dim repeat = CreateCompilation(producer.SyntaxTrees.Single().GetText().ToString(), options:=TestOptions.ReleaseDll.WithDeterministic(True), parseOptions:=VbNext, assemblyName:=producer.AssemblyName)
            Assert.Equal(emitted.ToArray(), repeat.EmitToArray().ToArray())
        End Sub

        <Fact>
        Public Sub ExtensionProperty_ReducedNullableAnnotation_FollowsDeclaration()
            Dim options = TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable)
            Dim producer = CreateCompilation("
Public Class Box
    Public ReadOnly Property Ordinary As String?
        Get
            Return Nothing
        End Get
    End Property
    Public ReadOnly Property OrdinaryCount As Integer?
        Get
            Return Nothing
        End Get
    End Property
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Title As String
            Get
                Return ""title""
            End Get
        End Property
        Public ReadOnly Property TitleOrNull As String?
            Get
                Return Nothing
            End Get
        End Property
        Public ReadOnly Property Total As Integer?
            Get
                Return Nothing
            End Get
        End Property
        Public ReadOnly Property Names As String?()
            Get
                Return Nothing
            End Get
        End Property
        Public Property Item(index As String?) As String?
            Get
                Return index
            End Get
            Set(value As String?)
            End Set
        End Property
        Public WriteOnly Property Sink As String?
            Set(value As String?)
            End Set
        End Property
    End Extension
    <System.Runtime.CompilerServices.Extension>
    Public Function Word(value As String?) As String?
        Return value
    End Function
End Module
", options:=options, parseOptions:=VbNext)
            Assert.Empty(producer.GetDiagnostics().Where(Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error))
            Dim producerTree = producer.SyntaxTrees.Single()
            Dim producerModel = producer.GetSemanticModel(producerTree)
            Dim declaredSyntax = producerTree.GetRoot().DescendantNodes().OfType(Of Syntax.PropertyBlockSyntax)().Single(Function(block) block.PropertyStatement.Identifier.ValueText = "TitleOrNull")
            Dim declared = DirectCast(producerModel.GetDeclaredSymbol(declaredSyntax.PropertyStatement), IPropertySymbol)
            Assert.Equal(NullableAnnotation.Annotated, declared.NullableAnnotation)

            Dim consumerSource = "
Module Program
    Sub Main()
        Dim box As New Box()
        Dim ordinary = box.Ordinary
        Dim ordinaryCount = box.OrdinaryCount
        Dim title = box.Title
        Dim titleOrNull = box.TitleOrNull
        Dim total = box.Total
        Dim names = box.Names
        Dim named = box.Item(Nothing)
        Dim defaultValue = box(Nothing)
        box.Sink = Nothing
        Dim length = titleOrNull.Length
        Dim word = ""a"".Word()
    End Sub
End Module
"
            AssertNullableConsumption(CreateCompilation(consumerSource, references:={producer.ToMetadataReference()}, options:=options, parseOptions:=VbNext))
            AssertNullableConsumption(CreateCompilation(consumerSource, references:={producer.EmitToImageReference()}, options:=options, parseOptions:=VbNext))
            Dim metadataOnly = MetadataReference.CreateFromImage(producer.EmitToArray(options:=New EmitOptions(metadataOnly:=True)))
            AssertNullableConsumption(CreateCompilation(consumerSource, references:={metadataOnly}, options:=options, parseOptions:=VbNext))
        End Sub

        Private Shared Sub AssertNullableConsumption(compilation As VisualBasicCompilation)
            Dim ordinary = BoundProperty(compilation, "Ordinary")
            Dim ordinaryCount = BoundProperty(compilation, "OrdinaryCount")
            Dim title = BoundProperty(compilation, "Title")
            Dim titleOrNull = BoundProperty(compilation, "TitleOrNull")
            Dim total = BoundProperty(compilation, "Total")
            Dim names = BoundProperty(compilation, "Names")
            Dim item = BoundProperty(compilation, "Item")
            Dim sink = BoundProperty(compilation, "Sink")
            Assert.Equal(NullableAnnotation.Annotated, ordinary.NullableAnnotation)
            Assert.Equal(NullableAnnotation.NotAnnotated, title.NullableAnnotation)
            Assert.Equal(NullableAnnotation.Annotated, titleOrNull.NullableAnnotation)
            Assert.Equal(ordinaryCount.NullableAnnotation, total.NullableAnnotation)
            Assert.Equal(ordinaryCount.Type.NullableAnnotation, total.Type.NullableAnnotation)
            Assert.Equal(NullableAnnotation.Annotated, DirectCast(names.Type, IArrayTypeSymbol).ElementType.NullableAnnotation)
            Assert.Equal(NullableAnnotation.Annotated, item.NullableAnnotation)
            Assert.Equal(NullableAnnotation.Annotated, item.Parameters.Single(Function(parameter) parameter.Name = "index").NullableAnnotation)
            Assert.Equal(NullableAnnotation.Annotated, item.SetMethod.Parameters.Single(Function(parameter) parameter.Name = "value").NullableAnnotation)
            Assert.Equal(NullableAnnotation.Annotated, titleOrNull.GetMethod.ReturnNullableAnnotation)
            Assert.Equal(NullableAnnotation.Annotated, sink.SetMethod.Parameters.Single().NullableAnnotation)
            Dim model = compilation.GetSemanticModel(compilation.SyntaxTrees.Single())
            Dim word = model.GetSymbolInfo(MemberAccess(compilation, "Word")).Symbol
            Assert.Equal(NullableAnnotation.Annotated, DirectCast(word, IMethodSymbol).ReturnNullableAnnotation)
            Dim typeInfo = model.GetTypeInfo(MemberAccess(compilation, "TitleOrNull"))
            Assert.Equal(NullableAnnotation.Annotated, typeInfo.Nullability.Annotation)
            Assert.Contains(compilation.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.WRN_PossibleNullReference)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_CSharpNullableAnnotation_IsProjected()
            Dim csharp = CreateCSharpCompilation("
#nullable enable
public class Box {}
public static class BoxExtensions
{
    extension(Box box)
    {
        public string Title => ""t"";
        public string? TitleOrNull => null;
    }
}
", referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net100),
               compilationOptions:=New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary).WithNullableContextOptions(NullableContextOptions.Enable))
            Assert.Empty(csharp.GetDiagnostics().Where(Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error))
            Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        Dim title = box.Title
        Dim titleOrNull = box.TitleOrNull
    End Sub
End Module
", references:={csharp.EmitToImageReference()}, options:=TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable), parseOptions:=VbNext, targetFramework:=TargetFramework.Net100)
            Assert.Equal(NullableAnnotation.NotAnnotated, BoundProperty(consumer, "Title").NullableAnnotation)
            Assert.Equal(NullableAnnotation.Annotated, BoundProperty(consumer, "TitleOrNull").NullableAnnotation)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_Friend_VbNextBindsAcrossReferenceKinds()
            Dim producer = FriendProducer()
            Dim implementation = producer.EmitToImageReference()
            Dim metadataOnly = MetadataReference.CreateFromImage(producer.EmitToArray(options:=New EmitOptions(metadataOnly:=True)))
            For Each reference In {producer.ToMetadataReference(), implementation, metadataOnly}
                Dim consumer = CreateFriendConsumer(reference, VbNext, "FriendConsumer")
                consumer.VerifyDiagnostics()
                Dim hidden = BoundProperty(consumer, "Hidden")
                Assert.Equal(Accessibility.Friend, hidden.DeclaredAccessibility)
                Assert.Equal(Accessibility.Friend, hidden.GetMethod.DeclaredAccessibility)
                Assert.Equal(producer.AssemblyName, hidden.ContainingAssembly.Name)
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_Friend_LegacyCompilationReferenceRejectsExtensionProperty()
            Dim producer = FriendProducer()
            For Each parseOptions In LegacyParseOptions()
                Dim consumer = CreateFriendConsumer(producer.ToMetadataReference(), parseOptions, "FriendConsumer")
                Assert.Equal(LanguageVersion.VisualBasic17_13, consumer.LanguageVersion)
                consumer.VerifyDiagnostics(
                    Diagnostic(ERRID.ERR_NameNotMember2, "box.Shown").WithArguments("Shown", "Box").WithLocation(5, 21),
                    Diagnostic(ERRID.ERR_NameNotMember2, "box.Hidden").WithArguments("Hidden", "Box").WithLocation(6, 22))
                AssertBoundName(consumer, "Secret")
                AssertBoundName(consumer, "FriendWord")
                Dim access = MemberAccess(consumer, "Hidden")
                Dim info = consumer.GetSemanticModel(consumer.SyntaxTrees.Single()).GetSymbolInfo(access)
                Assert.Null(info.Symbol)
                Assert.Empty(info.CandidateSymbols)
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_Friend_UnauthorizedCompilationReferenceIsRejected()
            Dim producer = FriendProducer()
            For Each assemblyName In {"OtherConsumer", "FriendCompilationConsumer"}
                Dim consumer = CreateFriendConsumer(producer.ToMetadataReference(), VbNext, assemblyName)
                Dim errors = consumer.GetDiagnostics().Where(Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error).Select(Function(diagnostic) diagnostic.Id).ToArray()
                Assert.Contains("BC30389", errors)
                Assert.Contains("BC30390", errors)
                Assert.Null(consumer.GetSemanticModel(consumer.SyntaxTrees.Single()).GetSymbolInfo(MemberAccess(consumer, "Hidden")).Symbol)
                AssertBoundName(consumer, "Shown")
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_RetargetedReference_FollowsConsumerLanguageVersion()
            Dim lib1 = CreateCompilation("
<Assembly: System.Reflection.AssemblyVersion(""1.0.0.0"")>
Public Class Box
    Public Value As String
End Class
", assemblyName:="Lib", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim lib2 = CreateCompilation("
<Assembly: System.Reflection.AssemblyVersion(""1.0.1.0"")>
Public Class Box
    Public Value As String
End Class
", assemblyName:="Lib", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim producer = CreateCompilation("
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Marker As String
            Get
                Return box.Value
            End Get
        End Property
    End Extension
    <System.Runtime.CompilerServices.Extension>
    Public Function WordCount(s As String) As Integer
        Return s.Length
    End Function
End Module
", references:={lib1.EmitToImageReference()}, assemblyName:="RetargetProducer", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            producer.VerifyDiagnostics()

            Dim legacy = CreateRetargetConsumer(producer, lib2, Vb17_13)
            Assert.Equal(LanguageVersion.VisualBasic17_13, legacy.LanguageVersion)
            legacy.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_NameNotMember2, "box.Marker").WithArguments("Marker", "Box").WithLocation(5, 22))
            AssertBoundName(legacy, "WordCount")

            Dim current = CreateRetargetConsumer(producer, lib2, VbNext)
            current.VerifyDiagnostics()
            Dim marker = BoundProperty(current, "Marker")
            Dim reducedFrom = marker.GetType().GetProperty("ReducedFrom", BindingFlags.Instance Or BindingFlags.Public Or BindingFlags.NonPublic).GetValue(marker)
            Assert.Contains("RetargetingPropertySymbol", reducedFrom.GetType().Name)
            Dim receiver = marker.GetType().GetProperty("ReceiverType", BindingFlags.Instance Or BindingFlags.Public Or BindingFlags.NonPublic).GetValue(marker)
            Dim receiverType = DirectCast(receiver, ITypeSymbol)
            Assert.Equal("Lib", receiverType.ContainingAssembly.Name)
            Assert.Equal(New Version(1, 0, 1, 0), receiverType.ContainingAssembly.Identity.Version)
            Assert.Equal(Accessibility.Public, marker.GetMethod.DeclaredAccessibility)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_FriendIsNotVisibleToAnotherAssembly()
            Dim producer = CreateCompilation("
Public Class Box
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Friend ReadOnly Property Hidden As Integer
            Get
                Return 1
            End Get
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            producer.AssertNoDiagnostics()
            Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        Dim hidden = box.Hidden
    End Sub
End Module
", references:={producer.EmitToImageReference()}, parseOptions:=VbNext)

            consumer.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_NameNotMember2, "box.Hidden").WithArguments("Hidden", "Box").WithLocation(5, 22))
        End Sub

        <Fact>
        Public Sub ExtensionProperty_EmitsGroupingInsteadOfModuleProperty()
            Dim producer = ExtensionProducer()
            Dim image = producer.EmitToArray()
            Using stream = New IO.MemoryStream(image.ToArray())
                Using pe = New PEReader(stream)
                    Dim reader = pe.GetMetadataReader()
                    Dim sawModuleProperty = False
                    Dim sawGrouping = False
                    Dim moduleIsAbstract = False
                    For Each handle In reader.TypeDefinitions
                        Dim type = reader.GetTypeDefinition(handle)
                        Dim name = reader.GetString(type.Name)
                        If name = "BoxExtensions" Then
                            moduleIsAbstract = (type.Attributes And TypeAttributes.Abstract) <> 0
                            For Each propertyHandle In type.GetProperties()
                                If reader.GetString(reader.GetPropertyDefinition(propertyHandle).Name) = "Marker" Then
                                    sawModuleProperty = True
                                End If
                            Next
                        ElseIf name.StartsWith("<G>$", StringComparison.Ordinal) Then
                            sawGrouping = True
                        End If
                    Next

                    Assert.True(moduleIsAbstract)
                    Assert.True(sawGrouping)
                    Assert.False(sawModuleProperty)
                End Using
            End Using
        End Sub

        <Fact>
        Public Sub OrdinaryModule_IsNotMarkedAbstract()
            Dim compilation = CreateCompilation("
Public Module Ordinary
    Public Function Value() As Integer
        Return 1
    End Function
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            compilation.AssertNoDiagnostics()
            Dim image = compilation.EmitToArray()
            Using stream = New IO.MemoryStream(image.ToArray())
                Using pe = New PEReader(stream)
                    Dim reader = pe.GetMetadataReader()
                    For Each handle In reader.TypeDefinitions
                        Dim type = reader.GetTypeDefinition(handle)
                        If reader.GetString(type.Name) = "Ordinary" Then
                            Assert.Equal(TypeAttributes.NotPublic, type.Attributes And TypeAttributes.Abstract)
                            Return
                        End If
                    Next
                End Using
            End Using

            Assert.Fail("Ordinary module was not emitted.")
        End Sub

        <Fact>
        Public Sub ExtensionMarker_ParameterlessConstructor_ReportsMissingHelper()
            AssertUnusableMarker("Public Sub New()" & vbCrLf & "End Sub")
        End Sub

        <Fact>
        Public Sub ExtensionMarker_WrongParameterType_ReportsMissingHelper()
            AssertUnusableMarker("Public Sub New(value As Integer)" & vbCrLf & "End Sub")
        End Sub

        <Fact>
        Public Sub ExtensionMarker_InaccessibleConstructor_ReportsMissingHelper()
            AssertUnusableMarker("Private Sub New(name As String)" & vbCrLf & "End Sub")
        End Sub

        <Fact>
        Public Sub ExtensionMarker_ReferencedStringConstructor_EmitsAndConsumes()
            Dim attribute = MarkerAttributeReference("Public Sub New(name As String)" & vbCrLf & "End Sub")
            Dim producer = MarkerProducer(attribute)
            producer.VerifyDiagnostics()
            Dim image = producer.EmitToArray()
            Assert.False(ImageDefinesMarkerAttribute(image))
            AssertMarkerConsumed(image, attribute)
        End Sub

        <Fact>
        Public Sub ExtensionMarker_MissingAttribute_EmbedsAndConsumes()
            Dim producer = MarkerProducer(Nothing)
            producer.VerifyDiagnostics()
            Dim image = producer.EmitToArray()
            Assert.True(ImageDefinesMarkerAttribute(image))
            AssertMarkerConsumed(image, Nothing)
        End Sub

        <Fact>
        Public Sub ExtensionMarker_AdditionalConstructor_UsesRequiredConstructor()
            Dim attribute = MarkerAttributeReference("Public Sub New()" & vbCrLf & "End Sub" & vbCrLf & "Public Sub New(name As String)" & vbCrLf & "End Sub")
            Dim producer = MarkerProducer(attribute)
            producer.VerifyDiagnostics()
            Assert.True(producer.Emit(New IO.MemoryStream()).Success)
        End Sub

        <Fact>
        Public Sub ExtensionMarker_UnrelatedCompilation_IgnoresUnusableAttribute()
            Dim compilation = CreateCompilation("
Public Module Ordinary
    Public Function Value() As Integer
        Return 1
    End Function
End Module
", references:={MarkerAttributeReference("Public Sub New()" & vbCrLf & "End Sub")}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext, targetFramework:=TargetFramework.NetFramework)
            compilation.VerifyDiagnostics()
            Assert.True(compilation.Emit(New IO.MemoryStream()).Success)
        End Sub

        <Fact>
        Public Sub ExtensionMarker_Legacy17_13_IgnoresUnusableAttribute()
            Dim compilation = CreateCompilation("
Public Module Ordinary
    Public Function Value() As Integer
        Return 1
    End Function
End Module
", references:={MarkerAttributeReference("Public Sub New()" & vbCrLf & "End Sub")}, options:=TestOptions.ReleaseDll, parseOptions:=Vb17_13, targetFramework:=TargetFramework.NetFramework)
            compilation.VerifyDiagnostics()
            Assert.False(compilation.GetDiagnostics().Any(Function(diagnostic) diagnostic.Code = ERRID.ERR_MissingRuntimeHelper))
        End Sub

        <Fact>
        Public Sub ExtensionMarker_ExtensionSyntaxRemainsRejectedOn17_13()
            Dim compilation = CreateCompilation("
Public Class Box
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Marker As String
            Get
                Return ""!""
            End Get
        End Property
    End Extension
End Module
", references:={MarkerAttributeReference("Public Sub New()" & vbCrLf & "End Sub")}, options:=TestOptions.ReleaseDll, parseOptions:=Vb17_13, targetFramework:=TargetFramework.NetFramework)
            Assert.False(compilation.GetDiagnostics().Any(Function(diagnostic) diagnostic.Code = ERRID.ERR_MissingRuntimeHelper))
            Assert.Contains(compilation.GetDiagnostics(), Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error)
        End Sub

        <Fact>
        Public Sub ExtensionMarker_CSharpWrongParameterType_IsNotEmitted()
            AssertCSharpMarkerRejected("public ExtensionMarkerAttribute(int value) {}")
        End Sub

        <Fact>
        Public Sub ExtensionMarker_CSharpInaccessibleConstructor_IsNotEmitted()
            AssertCSharpMarkerRejected("private ExtensionMarkerAttribute(string name) {}")
        End Sub

        Private Sub AssertUnusableMarker(constructor As String)
            Dim producer = MarkerProducer(MarkerAttributeReference(constructor))
            producer.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_MissingRuntimeHelper, "Marker").WithArguments("System.Runtime.CompilerServices.ExtensionMarkerAttribute..ctor"))
            Assert.False(producer.Emit(New IO.MemoryStream()).Success)
            Assert.False(producer.Emit(New IO.MemoryStream(), options:=New EmitOptions(metadataOnly:=True)).Success)
        End Sub

        Private Sub AssertCSharpMarkerRejected(constructor As String)
            Dim attribute = CreateCSharpCompilation("
namespace System.Runtime.CompilerServices
{
    public class ExtensionMarkerAttribute : System.Attribute
    {
        " & constructor & "
    }
}
", referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.NetFramework),
               compilationOptions:=New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            attribute.VerifyDiagnostics()
            Dim producer = CreateCSharpCompilation("
public class Box {}
public static class BoxExtensions
{
    extension(Box box)
    {
        public string Marker => ""!"";
    }
}
", referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.NetFramework).Concat({attribute.EmitToImageReference()}),
               compilationOptions:=New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            Assert.Contains(producer.GetDiagnostics(), Function(diagnostic) diagnostic.Id = "CS0656")
            Assert.False(producer.Emit(New IO.MemoryStream()).Success)
        End Sub

        Private Function MarkerAttributeReference(constructor As String) As MetadataReference
            Dim compilation = CreateCompilation("
Namespace System.Runtime.CompilerServices
    Public Class ExtensionMarkerAttribute
        Inherits Global.System.Attribute
        " & constructor & "
    End Class
End Namespace
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext, targetFramework:=TargetFramework.NetFramework)
            compilation.VerifyDiagnostics()
            Return compilation.EmitToImageReference()
        End Function

        Private Function MarkerProducer(attribute As MetadataReference) As VisualBasicCompilation
            Dim references = If(attribute Is Nothing, Array.Empty(Of MetadataReference)(), {attribute})
            Return CreateCompilation("
Public Class Box
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Marker As String
            Get
                Return ""!""
            End Get
        End Property
    End Extension
End Module
", references:=references, options:=TestOptions.ReleaseDll, parseOptions:=VbNext, targetFramework:=TargetFramework.NetFramework)
        End Function

        Private Sub AssertMarkerConsumed(image As ImmutableArray(Of Byte), attribute As MetadataReference)
            Dim references As MetadataReference() = {MetadataReference.CreateFromImage(image)}
            If attribute IsNot Nothing Then
                references = {references(0), attribute}
            End If

            Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        Dim marker = box.Marker
    End Sub
End Module
", references:=references, options:=TestOptions.ReleaseDll, parseOptions:=VbNext, targetFramework:=TargetFramework.NetFramework)
            consumer.VerifyDiagnostics()
        End Sub

        Private Shared Function ImageDefinesMarkerAttribute(image As ImmutableArray(Of Byte)) As Boolean
            Using stream = New IO.MemoryStream(image.ToArray())
                Using pe = New PEReader(stream)
                    Dim reader = pe.GetMetadataReader()
                    For Each handle In reader.TypeDefinitions
                        If reader.GetString(reader.GetTypeDefinition(handle).Name) = "ExtensionMarkerAttribute" Then
                            Return True
                        End If
                    Next
                End Using
            End Using

            Return False
        End Function

        Private Shared Function LegacyParseOptions() As IEnumerable(Of VisualBasicParseOptions)
            Return {
                New VisualBasicParseOptions(LanguageVersion.VisualBasic17_13),
                VisualBasicParseOptions.Default,
                New VisualBasicParseOptions(LanguageVersion.Latest)
            }
        End Function

        Private Shared Function ExtensionProducerSource() As String
            Return "
Public Class Box
    Public Value As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Marker As String
            Get
                Return ""!""
            End Get
        End Property
        Public ReadOnly Property Item(index As Integer) As Char
            Get
                Return box.Value(index)
            End Get
        End Property
    End Extension
    <System.Runtime.CompilerServices.Extension>
    Public Function WordCount(s As String) As Integer
        Return s.Length
    End Function
End Module
"
        End Function

        Private Function CreateMarkerConsumer(reference As MetadataReference, parseOptions As VisualBasicParseOptions) As VisualBasicCompilation
            Return CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        Dim marker = box.Marker
    End Sub
End Module
", references:={reference}, parseOptions:=parseOptions)
        End Function

        Private Sub AssertMarkerSymbol(compilation As VisualBasicCompilation, assemblyName As String)
            Dim marker = BoundProperty(compilation, "Marker")
            Assert.Equal("Marker", marker.Name)
            Assert.Equal(Accessibility.Public, marker.DeclaredAccessibility)
            Assert.Equal(Accessibility.Public, marker.GetMethod.DeclaredAccessibility)
            Assert.Null(marker.SetMethod)
            Assert.Equal(assemblyName, marker.ContainingAssembly.Name)
            Dim info = compilation.GetSemanticModel(compilation.SyntaxTrees.Single()).GetTypeInfo(MemberAccess(compilation, "Marker"))
            Assert.Equal(SpecialType.System_String, info.Type.SpecialType)
        End Sub

        Private Shared Function FormsProducer() As VisualBasicCompilation
            Return CreateCompilation("
Public Class Box
    Public InstanceName As String
    Public Value As String
End Class
Public Interface IText
    Function Text() As String
End Interface
Public Class NamedText
    Implements IText
    Public Function Text() As String Implements IText.Text
        Return ""cat""
    End Function
End Class
Public Structure Pair
    Public N As Integer
End Structure
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Marker As String
            Get
                Return ""!""
            End Get
        End Property
        Public WriteOnly Property Sink As String
            Set(value As String)
                box.Value = value
            End Set
        End Property
        Public Property ValueText As String
            Get
                Return box.Value
            End Get
            Set(value As String)
                box.Value = value
            End Set
        End Property
        Public ReadOnly Property Item(index As Integer) As Char
            Get
                Return box.Value(index)
            End Get
        End Property
    End Extension
    Extension(text As IText)
        Public ReadOnly Property Initial As Char
            Get
                Return text.Text()(0)
            End Get
        End Property
    End Extension
    Extension(pair As Pair)
        Public ReadOnly Property Doubled As Integer
            Get
                Return pair.N * 2
            End Get
        End Property
    End Extension
    Extension(items As System.Collections.Generic.List(Of Integer))
        Public ReadOnly Property FirstOrZero As Integer
            Get
                Return If(items.Count = 0, 0, items(0))
            End Get
        End Property
    End Extension
    <System.Runtime.CompilerServices.Extension>
    Public Function WordCount(s As String) As Integer
        Return s.Length
    End Function
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
        End Function

        Private Shared Function FormsConsumerSource() As String
            Return "
Module Program
    Sub Main()
        Dim box As New Box()
        box.Value = ""hi""
        Dim name = box.InstanceName
        Dim marker = box.Marker
        box.Sink = ""H""
        Dim value = box.ValueText
        Dim item = box.Item(0)
        Dim text As IText = New NamedText()
        Dim initial = text.Initial
        Dim pair As Pair
        Dim doubled = pair.Doubled
        Dim items As New System.Collections.Generic.List(Of Integer)()
        Dim first = items.FirstOrZero
        Dim count = ""ab"".WordCount()
    End Sub
End Module
"
        End Function

        Private Sub AssertRejectedForms(compilation As VisualBasicCompilation)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim rejected = {"Marker", "Sink", "ValueText", "Item", "Initial", "Doubled", "FirstOrZero"}
            For Each name In rejected
                Dim info = model.GetSymbolInfo(MemberAccess(compilation, name))
                Assert.Null(info.Symbol)
                Assert.Empty(info.CandidateSymbols)
            Next

            Dim errors = compilation.GetDiagnostics().Where(Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error).ToArray()
            Assert.Equal(rejected.Length, errors.Length)
            Assert.All(errors, Sub(diagnostic) Assert.Equal("BC30456", diagnostic.Id))
        End Sub

        Private Function FriendProducer() As VisualBasicCompilation
            Return CreateCompilation("
<Assembly: System.Runtime.CompilerServices.InternalsVisibleTo(""FriendConsumer"")>
Public Class Box
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Shown As Integer
            Get
                Return 1
            End Get
        End Property
        Friend ReadOnly Property Hidden As Integer
            Get
                Return 2
            End Get
        End Property
    End Extension
    Friend Function Secret() As Integer
        Return 4
    End Function
    <System.Runtime.CompilerServices.Extension>
    Friend Function FriendWord(box As Box) As String
        Return ""f""
    End Function
End Module
", assemblyName:="FriendProducer", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
        End Function

        Private Function CreateFriendConsumer(reference As MetadataReference, parseOptions As VisualBasicParseOptions, assemblyName As String) As VisualBasicCompilation
            Return CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        Dim shown = box.Shown
        Dim hidden = box.Hidden
        Dim secret = BoxExtensions.Secret()
        Dim friendWord = box.FriendWord()
    End Sub
End Module
", references:={reference}, assemblyName:=assemblyName, parseOptions:=parseOptions)
        End Function

        Private Function CreateRetargetConsumer(producer As VisualBasicCompilation, lib2 As VisualBasicCompilation, parseOptions As VisualBasicParseOptions) As VisualBasicCompilation
            Return CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        Dim marker = box.Marker
        Dim count = ""ab"".WordCount()
    End Sub
End Module
", references:={lib2.EmitToImageReference(), producer.ToMetadataReference()}, assemblyName:="RetargetConsumer", parseOptions:=parseOptions)
        End Function

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_SameCompilationAssigns()
            Dim compilation = CreateCompilation("
Public Class Box
    Public Storage As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public WriteOnly Property Item(index As Integer) As String
            Set(value As String)
                box.Storage = value
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box.Item(0) = ""named""
        box(0) = ""default""
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            compilation.VerifyDiagnostics()
            AssertWriteOnlyIndexes(AssignedProperty(compilation, "box.Item(0)"), "index")
            AssertWriteOnlyIndexes(AssignedProperty(compilation, "box(0)"), "index")
            Dim model = compilation.GetSemanticModel(compilation.SyntaxTrees.Single())
            Dim invocation = DefaultInvocation(compilation, "box.Item(0)")
            Dim info = model.GetSymbolInfo(invocation)
            Assert.Equal(CandidateReason.None, info.CandidateReason)
            Assert.Empty(info.CandidateSymbols)
            Assert.Equal("String", model.GetTypeInfo(invocation).Type.Name)
            Assert.Equal(OperationKind.PropertyReference, model.GetOperation(invocation).Kind)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyCell_AssignsTwoIndexes()
            Dim compilation = CreateCompilation("
Public Class Box
    Public Storage As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public WriteOnly Property Cell(row As Integer, column As Integer) As String
            Set(value As String)
                box.Storage = value
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box.Cell(0, 1) = ""value""
        box(0, 1) = ""value""
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            compilation.VerifyDiagnostics()
            AssertWriteOnlyIndexes(AssignedProperty(compilation, "box.Cell(0, 1)"), "row", "column")
            AssertWriteOnlyIndexes(AssignedProperty(compilation, "box(0, 1)"), "row", "column")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_ReferenceKinds()
            Dim producer = WriteOnlyProducer()
            Dim implementation = producer.EmitToImageReference()
            Dim metadataOnly = MetadataReference.CreateFromImage(producer.EmitToArray(options:=New EmitOptions(metadataOnly:=True)))
            For Each reference In {producer.ToMetadataReference(), implementation, metadataOnly}
                Dim consumer = CreateCompilation(WriteOnlyConsumer(), references:={reference}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
                consumer.VerifyDiagnostics()
                AssertWriteOnlyIndexes(AssignedProperty(consumer, "box.Item(0)"), "index")
                AssertWriteOnlyIndexes(AssignedProperty(consumer, "box(0)"), "index")
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_RetargetedCompilationReference()
            Dim lib1 = CreateCompilation("
<Assembly: System.Reflection.AssemblyVersion(""1.0.0.0"")>
Public Class Box
    Public Storage As String
End Class
", assemblyName:="Lib", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim lib2 = CreateCompilation("
<Assembly: System.Reflection.AssemblyVersion(""1.0.1.0"")>
Public Class Box
    Public Storage As String
End Class
", assemblyName:="Lib", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim producer = CreateCompilation("
Public Module BoxExtensions
    Extension(box As Box)
        Public WriteOnly Property Item(index As Integer) As String
            Set(value As String)
                box.Storage = value
            End Set
        End Property
    End Extension
    <System.Runtime.CompilerServices.Extension>
    Public Function Word(box As Box) As String
        Return box.Storage
    End Function
End Module
", references:={lib1.EmitToImageReference()}, assemblyName:="RetargetProducer", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim current = CreateCompilation(WriteOnlyConsumer("Dim word = box.Word()"), references:={lib2.EmitToImageReference(), producer.ToMetadataReference()}, assemblyName:="RetargetConsumer", parseOptions:=VbNext)
            current.VerifyDiagnostics()
            Dim [property] = AssignedProperty(current, "box(0)")
            AssertWriteOnlyIndexes([property], "index")
            Dim reducedFrom = [property].GetType().GetProperty("ReducedFrom", BindingFlags.Instance Or BindingFlags.Public Or BindingFlags.NonPublic).GetValue([property])
            Assert.Contains("RetargetingPropertySymbol", reducedFrom.GetType().Name)
            Dim receiver = DirectCast([property].GetType().GetProperty("ReceiverType", BindingFlags.Instance Or BindingFlags.Public Or BindingFlags.NonPublic).GetValue([property]), ITypeSymbol)
            Assert.Equal(New Version(1, 0, 1, 0), receiver.ContainingAssembly.Identity.Version)
            AssertBoundName(current, "Word")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_Receivers()
            Dim interfaceReceiver = CreateCompilation("
Public Interface IText
End Interface
Public Module Extensions
    Extension(text As IText)
        Public WriteOnly Property Item(index As Integer) As String
            Set(value As String)
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim text As IText = Nothing
        text.Item(0) = ""named""
        text(0) = ""default""
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            interfaceReceiver.VerifyDiagnostics()
            AssertWriteOnlyIndexes(AssignedProperty(interfaceReceiver, "text.Item(0)"), "index")
            AssertWriteOnlyIndexes(AssignedProperty(interfaceReceiver, "text(0)"), "index")

            Dim structureReceiver = CreateCompilation("
Public Structure Pair
    Public N As Integer
End Structure
Public Module Extensions
    Extension(pair As Pair)
        Public WriteOnly Property Item(index As Integer) As Integer
            Set(value As Integer)
                pair.N = value
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim pair As Pair
        pair.Item(0) = 1
        pair(0) = 2
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim structureCodes = structureReceiver.GetDiagnostics().Where(Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error).Select(Function(diagnostic) diagnostic.Code).ToArray()
            Assert.Equal(2, structureCodes.Length)
            Assert.All(structureCodes, Sub(code) Assert.Equal(ERRID.ERR_LValueRequired, code))
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_ClosedGenericReceiver()
            Dim compilation = CreateCompilation("
Public Class Holder(Of T)
    Public Storage As T
End Class
Public Module HolderExtensions
    Extension(holder As Holder(Of String))
        Public WriteOnly Property Item(key As String) As String
            Set(value As String)
                holder.Storage = value
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim holder As New Holder(Of String)()
        holder.Item(""k"") = ""v""
        holder(""k"") = ""v""
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            compilation.VerifyDiagnostics()
            Dim [property] = AssignedProperty(compilation, "holder.Item(""k"")")
            AssertWriteOnlyIndexes([property], "key")
            Assert.Equal("String", [property].Parameters(0).Type.Name)
            Assert.Equal("String", [property].SetMethod.Parameters(0).Type.Name)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_AmbiguityAndBetterMatch()
            Dim ambiguous = CreateCompilation("
Public Class Box
    Public Storage As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public WriteOnly Property Item(index As Integer) As String
            Set(value As String)
            End Set
        End Property
        Public WriteOnly Property At(index As Integer) As String
            Set(value As String)
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box(0) = ""value""
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Assert.Contains(ambiguous.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NoMostSpecificOverload2)
            Dim ambiguousInfo = ambiguous.GetSemanticModel(ambiguous.SyntaxTrees.Single()).GetSymbolInfo(DefaultInvocation(ambiguous, "box(0)"))
            Assert.Null(ambiguousInfo.Symbol)
            Assert.Equal(CandidateReason.NotAVariable, ambiguousInfo.CandidateReason)
            Assert.Equal(2, ambiguousInfo.CandidateSymbols.Length)

            Dim better = CreateCompilation("
Public Class Box
    Public Storage As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public WriteOnly Property Item(index As Integer) As String
            Set(value As String)
            End Set
        End Property
        Public WriteOnly Property Item(name As String) As String
            Set(value As String)
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box.Item(0) = ""value""
        box(""name"") = ""value""
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            better.VerifyDiagnostics()
            Assert.Equal(SpecialType.System_Int32, AssignedProperty(better, "box.Item(0)").Parameters(0).Type.SpecialType)
            Assert.Equal(SpecialType.System_String, AssignedProperty(better, "box(""name"")").Parameters(0).Type.SpecialType)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_NamedAndInvalidArguments()
            Dim valid = CreateCompilation("
Public Class Box
    Public Storage As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public WriteOnly Property Item(index As Integer) As String
            Set(value As String)
                box.Storage = value
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box.Item(index:=0) = ""named""
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            valid.VerifyDiagnostics()
            AssertWriteOnlyIndexes(AssignedProperty(valid, "box.Item(index:=0)"), "index")

            Dim invalid = CreateCompilation("
Option Strict On
Public Class Box
    Public Storage As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public WriteOnly Property Item(index As Integer) As String
            Set(value As String)
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box.Item(0, 1) = ""extra""
        box.Item(""x"") = ""bad""
        box.Item(missing:=0) = ""unknown""
        Dim read = box.Item(0)
        box.Item(0) += ""compound""
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim codes = invalid.GetDiagnostics().Where(Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error).Select(Function(diagnostic) diagnostic.Code).ToArray()
            Assert.Contains(ERRID.ERR_TooManyArgs1, codes)
            Assert.Contains(ERRID.ERR_NarrowingConversionDisallowed2, codes)
            Assert.Contains(ERRID.ERR_NamedParamNotFound2, codes)
            Assert.Contains(ERRID.ERR_NoGetProperty1, codes)
            Assert.Contains("index As Integer", invalid.GetDiagnostics().Single(Function(diagnostic) diagnostic.Code = ERRID.ERR_TooManyArgs1).GetMessage())
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_RuntimeOrder()
            Dim compilation = CreateCompilation("
Imports System
Public Class Box
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public WriteOnly Property Item(index As Integer) As String
            Set(value As String)
                Console.Write(""S"")
            End Set
        End Property
        Public WriteOnly Property Cell(row As Integer, column As Integer) As String
            Set(value As String)
                Console.Write(""T"")
            End Set
        End Property
    End Extension
End Module
Module Program
    Function Make() As Box
        Console.Write(""R"")
        Return New Box()
    End Function
    Function Mark(name As String) As Integer
        Console.Write(name)
        Return name.Length
    End Function
    Function Text(name As String) As String
        Console.Write(name)
        Return name
    End Function
    Function Boom() As Integer
        Console.Write(""X"")
        Throw New Exception()
    End Function
    Sub Main()
        Make().Item(Mark(""E"")) = Text(""W"")
        Make().Cell(Mark(""E""), Mark(""F"")) = Text(""W"")
        Try
            Make().Cell(Boom(), Mark(""Y"")) = Text(""Z"")
        Catch
            Console.Write(""C"")
        End Try
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(compilation, expectedOutput:="REWSREFWTRXC").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_PeRuntimeOrder()
            Dim producer = CreateCompilation("
Imports System
Public Class Box
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public WriteOnly Property Item(index As Integer) As String
            Set(value As String)
                Console.Write(""S"")
            End Set
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim consumer = CreateCompilation("
Imports System
Module Program
    Function Make() As Box
        Console.Write(""R"")
        Return New Box()
    End Function
    Function Mark(name As String) As Integer
        Console.Write(name)
        Return 0
    End Function
    Function Text(name As String) As String
        Console.Write(name)
        Return name
    End Function
    Sub Main()
        Make().Item(Mark(""E"")) = Text(""W"")
    End Sub
End Module
", references:={producer.EmitToImageReference()}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(consumer, expectedOutput:="REWS").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_ParamArray()
            Dim paramArrayProperty = CreateCompilation("
Public Class Box
    Public Storage As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public WriteOnly Property Item(ParamArray indexes() As Integer) As String
            Set(value As String)
                box.Storage = value
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box.Item(1, 2) = ""values""
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            paramArrayProperty.VerifyDiagnostics()
            Assert.True(AssignedProperty(paramArrayProperty, "box.Item(1, 2)").Parameters.Single().IsParams)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_AuthorizedFriend()
            Dim producer = CreateCompilation("
<Assembly: System.Runtime.CompilerServices.InternalsVisibleTo(""FriendConsumer"")>
Public Class Box
    Public Storage As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Friend WriteOnly Property Item(index As Integer) As String
            Set(value As String)
                box.Storage = value
            End Set
        End Property
    End Extension
End Module
", assemblyName:="FriendProducer", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim authorized = CreateCompilation(WriteOnlyConsumer(), references:={producer.EmitToImageReference()}, assemblyName:="FriendConsumer", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            authorized.VerifyDiagnostics()
            AssertWriteOnlyIndexes(AssignedProperty(authorized, "box.Item(0)"), "index")
            Dim unauthorized = CreateCompilation(WriteOnlyConsumer(), references:={producer.EmitToImageReference()}, assemblyName:="OtherConsumer", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Assert.Contains(unauthorized.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NameNotMember2)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlySink_AssignsAndRejectsRead()
            Dim compilation = CreateCompilation("
Public Class Box
    Public Storage As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public WriteOnly Property Sink As String
            Set(value As String)
                box.Storage = value
            End Set
        End Property
    End Extension
    <System.Runtime.CompilerServices.Extension>
    Public Function Word(box As Box) As String
        Return box.Storage
    End Function
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box.Sink = ""sink""
        Dim read = box.Sink
        Dim word = box.Word()
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            compilation.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_NoGetProperty1, "box.Sink").WithArguments("Sink").WithLocation(22, 20))
            Dim sink = AssignedProperty(compilation, "box.Sink")
            Assert.Empty(sink.Parameters)
            Assert.Null(sink.GetMethod)
            Assert.Equal("value", sink.SetMethod.Parameters.Single().Name)
            AssertBoundName(compilation, "Word")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_ReadWriteControls()
            Dim compilation = CreateCompilation("
Public Class Box
    Public Storage As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Mark(index As Integer) As Char
            Get
                Return ""m""c
            End Get
        End Property
        Public Property Text(index As Integer) As Char
            Get
                Return ""t""c
            End Get
            Set(value As Char)
                box.Storage = value
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        Dim mark = box.Mark(0)
        box.Mark(0) = ""x""c
        Dim text = box.Text(0)
        box.Text(0) = ""z""c
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            compilation.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_NoSetProperty1, "box.Mark(0) = ""x""c").WithArguments("Mark").WithLocation(26, 9))
            Dim markInvocation = compilation.SyntaxTrees.Single().GetRoot().DescendantNodes().OfType(Of Syntax.InvocationExpressionSyntax)().First(Function(invocation) invocation.ToString() = "box.Mark(0)")
            Dim mark = DirectCast(compilation.GetSemanticModel(compilation.SyntaxTrees.Single()).GetSymbolInfo(markInvocation).Symbol, IPropertySymbol)
            Assert.Equal("index", mark.Parameters.Single().Name)
            Assert.Equal(mark.GetMethod.Parameters.Single().Name, mark.Parameters.Single().Name)
            Assert.Null(mark.SetMethod)
            Dim text = AssignedProperty(compilation, "box.Text(0)")
            Assert.Equal("index", text.Parameters.Single().Name)
            Assert.Equal(text.GetMethod.Parameters.Single().Name, text.Parameters.Single().Name)
            Assert.Equal("value", text.SetMethod.Parameters.Last().Name)
            Assert.Equal(2, text.SetMethod.Parameters.Length)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_OrdinaryControls()
            Dim compilation = CreateCompilation("
Public Class Box
    Public Storage As String
    Public WriteOnly Property OrdinarySink As String
        Set(value As String)
            Storage = value
        End Set
    End Property
End Class
Public Class Plain
    Public Storage As String
    Public WriteOnly Default Property OrdinaryItem(index As Integer) As String
        Set(value As String)
            Storage = value
        End Set
    End Property
End Class
Module Program
    Sub Main()
        Dim box As New Box()
        box.OrdinarySink = ""sink""
        Dim plain As New Plain()
        plain(0) = ""default""
        plain.OrdinaryItem(1) = ""named""
        plain(0) += ""compound""
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Assert.Contains(compilation.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NoGetProperty1)
            Assert.Equal("index", AssignedProperty(compilation, "plain(0)").Parameters.Single().Name)
            Assert.Empty(AssignedProperty(compilation, "box.OrdinarySink").Parameters)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_LegacyRejection()
            Dim producer = WriteOnlyProducer()
            Dim consumerSource = WriteOnlyConsumer("Dim word = box.Word()")
            For Each parseOptions In LegacyParseOptions()
                Dim consumer = CreateCompilation(consumerSource, references:={producer.ToMetadataReference()}, parseOptions:=parseOptions)
                Assert.Equal(LanguageVersion.VisualBasic17_13, consumer.LanguageVersion)
                Assert.Contains(consumer.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NameNotMember2)
                Assert.Contains(consumer.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NoDefaultNotExtend1)
                AssertBoundName(consumer, "Word")
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_PrecedenceAndImports()
            Dim precedence = CreateCompilation("
Public Class Box
    Public Storage As String
    Public WriteOnly Default Property Slot(index As Integer) As String
        Set(value As String)
            Storage = value
        End Set
    End Property
End Class
Public Interface IText
    Default WriteOnly Property Slot(index As Integer) As String
End Interface
Public Module Extensions
    Extension(box As Box)
        Public WriteOnly Property Item(index As Integer) As String
            Set(value As String)
            End Set
        End Property
    End Extension
    Extension(text As IText)
        Public WriteOnly Property Item(index As Integer) As String
            Set(value As String)
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box(0) = ""ordinary""
        Dim text As IText = Nothing
        text(0) = ""ordinary""
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            precedence.VerifyDiagnostics()
            Assert.Equal("Slot", AssignedProperty(precedence, "box(0)").Name)
            Assert.Equal("Slot", AssignedProperty(precedence, "text(0)").Name)

            Dim missingImports = CreateCompilation("
Namespace Outer
    Public Class Box
        Public Storage As String
    End Class
    Public Module BoxExtensions
        Extension(box As Box)
            Public WriteOnly Property Item(index As Integer) As String
                Set(value As String)
                End Set
            End Property
        End Extension
    End Module
End Namespace
Module Program
    Sub Main()
        Dim box As New Outer.Box()
        box.Item(0) = ""named""
        box(0) = ""default""
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Assert.Contains(missingImports.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NameNotMember2)
            Assert.Contains(missingImports.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NoDefaultNotExtend1)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_CSharpConsumer()
            Dim producer = WriteOnlyProducer()
            Dim assignment = CreateCSharpCompilation("
class Program
{
    static void Main()
    {
        var box = new Box();
        box[0] = ""indexed"";
    }
}
", referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net100).Concat({producer.EmitToImageReference()}),
               compilationOptions:=New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            assignment.VerifyDiagnostics()
            Dim read = CreateCSharpCompilation("
class Program
{
    static void Main()
    {
        var box = new Box();
        char text = box[0];
    }
}
", referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net100).Concat({producer.EmitToImageReference()}),
               compilationOptions:=New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            Assert.Contains(read.GetDiagnostics(), Function(diagnostic) diagnostic.Id = "CS0154")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyIndex_CSharpProducer()
            Dim csharp = CreateCSharpCompilation("
public class Box { public string Storage; }
public static class BoxExtensions
{
    extension(Box box)
    {
        public string this[int index]
        {
            set { box.Storage = value; }
        }
    }
}
", compilationOptions:=New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            csharp.VerifyDiagnostics()
            Dim consumer = CreateCompilation(WriteOnlyConsumer(), references:={csharp.EmitToImageReference()}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            consumer.VerifyDiagnostics()
            Dim [property] = AssignedProperty(consumer, "box(0)")
            AssertWriteOnlyIndexes([property], "index")
            Assert.Null([property].GetMethod)
        End Sub

        Private Shared Function WriteOnlyProducer() As VisualBasicCompilation
            Return CreateCompilation("
Public Class Box
    Public Storage As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public WriteOnly Property Item(index As Integer) As String
            Set(value As String)
                box.Storage = value
            End Set
        End Property
    End Extension
    <System.Runtime.CompilerServices.Extension>
    Public Function Word(box As Box) As String
        Return box.Storage
    End Function
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
        End Function

        Private Shared Function WriteOnlyConsumer(Optional extra As String = "") As String
            Return "
Module Program
    Sub Main()
        Dim box As New Box()
        box.Item(0) = ""named""
        box(0) = ""default""
        " & extra & "
    End Sub
End Module
"
        End Function

        Private Shared Function AssignedProperty(compilation As VisualBasicCompilation, left As String) As IPropertySymbol
            Dim assignment = compilation.SyntaxTrees.Single().GetRoot().DescendantNodes().OfType(Of Syntax.AssignmentStatementSyntax)().First(Function(node) node.Left.ToString() = left)
            Return DirectCast(compilation.GetSemanticModel(compilation.SyntaxTrees.Single()).GetSymbolInfo(assignment.Left).Symbol, IPropertySymbol)
        End Function

        Private Shared Sub AssertWriteOnlyIndexes(propertySymbol As IPropertySymbol, ParamArray names() As String)
            Assert.Null(propertySymbol.GetMethod)
            Assert.NotNull(propertySymbol.SetMethod)
            Assert.Equal(names.Length, propertySymbol.Parameters.Length)
            Assert.Equal(names.Length + 1, propertySymbol.SetMethod.Parameters.Length)
            Assert.Equal("value", propertySymbol.SetMethod.Parameters.Last().Name)
            For index = 0 To names.Length - 1
                Dim parameter = propertySymbol.Parameters(index)
                Assert.Equal(names(index), parameter.Name)
                Assert.Equal(index, parameter.Ordinal)
                Assert.Empty(parameter.CustomModifiers)
                Assert.Equal(propertySymbol.SetMethod.Parameters(index).Name, parameter.Name)
                Assert.Equal(propertySymbol.SetMethod.Parameters(index).Ordinal, parameter.Ordinal)
                Assert.Equal(SymbolKind.Method, parameter.ContainingSymbol.Kind)
            Next
        End Sub

        Private Shared Function DefaultInvocation(compilation As VisualBasicCompilation, text As String) As Syntax.InvocationExpressionSyntax
            Return compilation.SyntaxTrees.Single().GetRoot().DescendantNodes().OfType(Of Syntax.InvocationExpressionSyntax)().Single(Function(invocation) invocation.ToString() = text)
        End Function

        Private Shared Sub AssertDefaultProperty(compilation As VisualBasicCompilation, text As String, propertyName As String)
            Dim info = compilation.GetSemanticModel(compilation.SyntaxTrees.Single()).GetSymbolInfo(DefaultInvocation(compilation, text))
            Assert.NotNull(info.Symbol)
            Assert.Equal(propertyName, info.Symbol.Name)
            Assert.Equal(SymbolKind.Property, info.Symbol.Kind)
        End Sub

        Private Shared Function MemberAccess(compilation As VisualBasicCompilation, name As String) As Syntax.MemberAccessExpressionSyntax
            Return compilation.SyntaxTrees.Single().GetRoot().DescendantNodes().OfType(Of Syntax.MemberAccessExpressionSyntax)().Single(Function(access) access.Name.Identifier.ValueText = name)
        End Function

        Private Shared Sub AssertBoundName(compilation As VisualBasicCompilation, name As String)
            Dim info = compilation.GetSemanticModel(compilation.SyntaxTrees.Single()).GetSymbolInfo(MemberAccess(compilation, name))
            Assert.NotNull(info.Symbol)
            Assert.Equal(name, info.Symbol.Name)
        End Sub

        Private Shared Function BoundProperty(compilation As VisualBasicCompilation, name As String) As IPropertySymbol
            Return DirectCast(compilation.GetSemanticModel(compilation.SyntaxTrees.Single()).GetSymbolInfo(MemberAccess(compilation, name)).Symbol, IPropertySymbol)
        End Function

        Private Shared Function ExtensionProducer() As VisualBasicCompilation
            Return CreateCompilation("
Public Class Box
    Public Value As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Marker As String
            Get
                Return ""!""
            End Get
        End Property
        Public ReadOnly Property Item(index As Integer) As Char
            Get
                Return box.Value(index)
            End Get
        End Property
    End Extension
    <System.Runtime.CompilerServices.Extension>
    Public Function WordCount(s As String) As Integer
        Return s.Length
    End Function
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
        End Function

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_ReadOnlyOmitted()
            Dim compilation = CreateCompilation(OptionalReadOnlySource(), options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(compilation, expectedOutput:="7457").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_ReadWriteOmitted()
            Dim compilation = CreateCompilation(OptionalReadWriteSource(), options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(compilation, expectedOutput:="1134").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_WriteOnlyOmitted()
            Dim compilation = CreateCompilation(OptionalWriteOnlySource(), options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(compilation, expectedOutput:="74").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_DefaultOmitted()
            Dim compilation = CreateCompilation("
Public Class Box
    Public N As Integer
End Class
Public Module Extensions
    Extension(box As Box)
        Public WriteOnly Property Item(Optional index As Integer = 7) As Integer
            Set(value As Integer)
                box.N = index
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box() = 1
        System.Console.Write(box.N)
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(compilation, expectedOutput:="7").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_CompilationReferenceOmitted()
            Dim producer = CreateCompilation(OptionalWriteOnlyDeclaration(), options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            producer.VerifyDiagnostics()
            Dim consumer = CreateCompilation(OptionalWriteOnlyConsumer(), references:={producer.ToMetadataReference()}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(consumer, expectedOutput:="74").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_ExplicitNamedAndMultiple()
            Dim compilation = CreateCompilation("
Public Class Box
    Public N As Integer
End Class
Public Module Extensions
    Extension(box As Box)
        Public WriteOnly Property Item(Optional row As Integer = 1, Optional column As Integer = 2) As Integer
            Set(value As Integer)
                box.N = row * 10 + column
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box.Item() = 0
        System.Console.Write(box.N)
        box.Item(column:=4, row:=3) = 0
        System.Console.Write(box.N)
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(compilation, expectedOutput:="1234").VerifyDiagnostics()
            Dim [property] = AssignedProperty(compilation, "box.Item()")
            Assert.Equal(2, [property].Parameters.Length)
            Assert.True([property].Parameters(0).IsOptional)
            Assert.Equal(1, [property].Parameters(0).ExplicitDefaultValue)
            Assert.True([property].Parameters(1).IsOptional)
            Assert.Equal(2, [property].Parameters(1).ExplicitDefaultValue)
            Assert.Equal("value", [property].SetMethod.Parameters.Last().Name)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_RequiredThenOptional()
            Dim compilation = CreateCompilation("
Public Class Box
    Public N As Integer
End Class
Public Module Extensions
    Extension(box As Box)
        Public WriteOnly Property Item(index As Integer, Optional extra As Integer = 8) As Integer
            Set(value As Integer)
                box.N = index * 10 + extra
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box.Item(2) = 0
        System.Console.Write(box.N)
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(compilation, expectedOutput:="28").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_DefaultValueTypes()
            Dim compilation = CreateCompilation("
Public Enum Shade
    Red = 1
End Enum
Public Class Box
End Class
Public Module Extensions
    Extension(box As Box)
        Public WriteOnly Property Item(Optional index As Integer = 1, Optional name As String = ""a"", Optional missing As String = Nothing, Optional flag As Boolean = True, Optional shade As Shade = Shade.Red, Optional amount As Decimal = 1.5D, Optional started As Date = #2000-01-01#) As Integer
            Set(value As Integer)
                If index = 1 Then System.Console.Write(""I"")
                If name = ""a"" Then System.Console.Write(""S"")
                If missing Is Nothing Then System.Console.Write(""N"")
                If flag Then System.Console.Write(""B"")
                If shade = Shade.Red Then System.Console.Write(""E"")
                If amount = 1.5D Then System.Console.Write(""D"")
                If started = #2000-01-01# Then System.Console.Write(""T"")
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box.Item() = 0
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(compilation, expectedOutput:="ISNBEDT").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_RequiredAndParamArrayControls()
            Dim required = CreateCompilation("
Public Class Box
    Public N As Integer
End Class
Public Module Extensions
    Extension(box As Box)
        Public WriteOnly Property Item(index As Integer) As Integer
            Set(value As Integer)
                box.N = index
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box.Item(4) = 0
        System.Console.Write(box.N)
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(required, expectedOutput:="4").VerifyDiagnostics()
            Dim expanded = CreateCompilation("
Public Class Box
    Public N As Integer
End Class
Public Module Extensions
    Extension(box As Box)
        Public WriteOnly Property Item(ParamArray indexes() As Integer) As Integer
            Set(value As Integer)
                box.N = indexes.Length
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box.Item(1, 2) = 0
        System.Console.Write(box.N)
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(expanded, expectedOutput:="2").VerifyDiagnostics()
            Assert.True(AssignedProperty(expanded, "box.Item(1, 2)").Parameters.Single().IsParams)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_OrdinaryDefaultStillRejected()
            Dim compilation = CreateCompilation("
Public Class Box
    Public Default WriteOnly Property Item(Optional index As Integer = 1) As String
        Set(value As String)
        End Set
    End Property
End Class
", options:=TestOptions.ReleaseDll, parseOptions:=Vb17_13)
            compilation.VerifyDiagnostics(Diagnostic(ERRID.ERR_DefaultPropertyWithNoParams, "Item").WithLocation(3, 39))
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_LegacyDoesNotThrow()
            Dim compilation = CreateCompilation(OptionalWriteOnlySource(), options:=TestOptions.ReleaseDll, parseOptions:=Vb17_13)
            Assert.Equal(LanguageVersion.VisualBasic17_13, compilation.LanguageVersion)
            Dim ids = compilation.GetDiagnostics().Where(Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error).Select(Function(diagnostic) diagnostic.Id).Distinct()
            Assert.Contains("BC30188", ids)
            Assert.Contains("BC30678", ids)
            Assert.Contains("BC30456", ids)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_CallerInformation()
            Dim ordinary = CreateCompilation("
Imports System.Runtime.CompilerServices
Public Class Box
    Public ReadOnly Property Item(<CallerLineNumber> Optional line As Integer = -1, <CallerMemberName> Optional member As String = ""?"", <CallerFilePath> Optional path As String = ""?"") As String
        Get
            Return If(line = -1, ""bad-line"", ""line"") & If(member = ""Main"", ""Main"", ""bad-member"") & If(path = ""?"", ""bad-path"", ""path"")
        End Get
    End Property
End Class
Module Program
    Sub Main()
        System.Console.Write(New Box().Item())
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=Vb17_13)
            CompileAndVerify(ordinary, expectedOutput:="lineMainpath").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_ExtensionCallerInformation()
            Dim extension = CreateCompilation("
Imports System.Runtime.CompilerServices
Public Class Box
End Class
Public Module Extensions
    Extension(box As Box)
        Public ReadOnly Property Item(<CallerLineNumber> Optional line As Integer = -1, <CallerMemberName> Optional member As String = ""?"", <CallerFilePath> Optional path As String = ""?"") As String
            Get
                Return If(line = -1, ""bad-line"", ""line"") & If(member = ""Main"", ""Main"", ""bad-member"") & If(path = ""?"", ""bad-path"", ""path"")
            End Get
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        System.Console.Write(New Box().Item())
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(extension, expectedOutput:="lineMainpath").VerifyDiagnostics()
        End Sub

        <ConditionalFact(GetType(CoreClrOnly))>
        Public Sub ExtensionProperty_OptionalIndex_CallerArgumentExpressionOrdinal()
            Dim compilation = CreateCompilation("
Imports System.Runtime.CompilerServices
Public Class Box
End Class
Public Module Extensions
    Extension(box As Box)
        Public ReadOnly Property Item(first As Integer, second As Integer, <CallerArgumentExpression(""second"")> Optional text As String = ""?"") As String
            Get
                Return text
            End Get
        End Property
        Public ReadOnly Property FromReceiver(<CallerArgumentExpression(""box"")> Optional text As String = ""?"") As String
            Get
                Return text
            End Get
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim total As New Box()
        System.Console.Write(total.Item(1, 2 + 3))
        System.Console.Write(""|"")
        System.Console.Write(total.FromReceiver())
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext, targetFramework:=TargetFramework.Net50)
            Dim verifier = CompileAndVerify(compilation, expectedOutput:="2 + 3|total")
            Assert.DoesNotContain("BC42505", verifier.Diagnostics.Select(Function(diagnostic) diagnostic.Id))
        End Sub

        <ConditionalFact(GetType(CoreClrOnly))>
        Public Sub ExtensionProperty_CallerArgumentExpression_UsesReceiverExpression()
            Dim compilation = CreateCompilation("
Imports System.Runtime.CompilerServices
Public Class Box
    Public Stored As String
    Public Shared Count As Integer
End Class
Public Class Holder
    Public Value As Box
End Class
Public Class Slot
End Class
Public Module Extensions
    Extension(box As Box)
        Public ReadOnly Property FromReceiver(<CallerArgumentExpression(""box"")> Optional text As String = ""?"") As String
            Get
                Return text
            End Get
        End Property
        Public ReadOnly Property At(index As Integer, <CallerArgumentExpression(""box"")> Optional fromReceiver As String = ""?"", <CallerArgumentExpression(""index"")> Optional fromIndex As String = ""?"") As String
            Get
                Return fromReceiver & ""/"" & fromIndex
            End Get
        End Property
        Public Property Label(<CallerArgumentExpression(""box"")> Optional text As String = ""?"") As String
            Get
                Return text
            End Get
            Set(value As String)
                box.Stored = text & ""="" & value
            End Set
        End Property
        Public WriteOnly Property Sink(<CallerArgumentExpression(""box"")> Optional text As String = ""?"") As Integer
            Set(value As Integer)
                box.Stored = text & "":"" & value
            End Set
        End Property
    End Extension
    Extension(slot As Slot)
        Public ReadOnly Property Item(<CallerArgumentExpression(""slot"")> Optional text As String = ""?"") As String
            Get
                Return text
            End Get
        End Property
    End Extension
    Public Function Make() As Box
        Box.Count += 1
        Return New Box()
    End Function
End Module
Module Program
    Sub Main()
        Dim total As New Box()
        Dim holder As New Holder()
        holder.Value = total
        Dim value As Object = total
        Dim slot As New Slot()
        System.Console.Write(total.FromReceiver())
        System.Console.Write(""|"")
        System.Console.Write(holder.Value.FromReceiver())
        System.Console.Write(""|"")
        System.Console.Write((total).FromReceiver())
        System.Console.Write(""|"")
        System.Console.Write(Make().FromReceiver())
        System.Console.Write(""|"")
        System.Console.Write(Box.Count)
        System.Console.Write(""|"")
        System.Console.Write(New Box().FromReceiver())
        System.Console.Write(""|"")
        System.Console.Write(CType(value, Box).FromReceiver())
        System.Console.Write(""|"")
        System.Console.Write(total.At(2 + 3))
        System.Console.Write(""|"")
        System.Console.Write(total.At(2 + 3, ""explicit""))
        System.Console.Write(""|"")
        System.Console.Write(total.At(index:=2 + 3, fromReceiver:=""named""))
        System.Console.Write(""|"")
        System.Console.Write(slot())
        System.Console.Write(""|"")
        System.Console.Write(total.Label)
        total.Label = ""v""
        System.Console.Write(""|"")
        System.Console.Write(total.Stored)
        total.Sink = 4
        System.Console.Write(""|"")
        System.Console.Write(total.Stored)
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext, targetFramework:=TargetFramework.Net50)
            CompileAndVerify(compilation, expectedOutput:="total|holder.Value|(total)|Make()|1|New Box()|CType(value, Box)|total/2 + 3|explicit/2 + 3|named/2 + 3|slot|total|total=v|total:4").VerifyDiagnostics()
        End Sub

        <ConditionalFact(GetType(CoreClrOnly))>
        Public Sub ExtensionProperty_CallerArgumentExpression_ReceiverAcrossReferences()
            Dim producer = CreateCompilation("
Imports System.Runtime.CompilerServices
Public Class Box
End Class
Public Module Extensions
    Extension(box As Box)
        Public ReadOnly Property FromReceiver(<CallerArgumentExpression(""box"")> Optional text As String = ""?"") As String
            Get
                Return text
            End Get
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext, targetFramework:=TargetFramework.Net50)
            Dim consumer = "
Module Program
    Sub Main()
        Dim total As New Box()
        System.Console.Write(total.FromReceiver())
    End Sub
End Module
"
            CompileAndVerify(CreateCompilation(consumer, references:={producer.ToMetadataReference()}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext, targetFramework:=TargetFramework.Net50), expectedOutput:="total").VerifyDiagnostics()
            CompileAndVerify(CreateCompilation(consumer, references:={producer.EmitToImageReference()}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext, targetFramework:=TargetFramework.Net50), expectedOutput:="total").VerifyDiagnostics()
            Dim metadataOnly = MetadataReference.CreateFromImage(producer.EmitToArray(options:=New EmitOptions(metadataOnly:=True)))
            Dim metadataConsumer = CreateCompilation(consumer, references:={metadataOnly}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext, targetFramework:=TargetFramework.Net50)
            metadataConsumer.VerifyDiagnostics()
            Dim image = metadataConsumer.EmitToArray()
            Dim needle = System.Text.Encoding.Unicode.GetBytes("total")
            Dim found = False
            For index = 0 To image.Length - needle.Length
                found = True
                For offset = 0 To needle.Length - 1
                    If image(index + offset) <> needle(offset) Then
                        found = False
                        Exit For
                    End If
                Next
                If found Then
                    Exit For
                End If
            Next
            Assert.True(found)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_CallerArgumentExpressionRejectedNames()
            Dim compilation = CreateCompilation("
Imports System.Runtime.CompilerServices
Public Class Box
End Class
Public Module Extensions
    Extension(box As Box)
        Public ReadOnly Property Item(<CallerArgumentExpression(""missing"")> Optional text As String = ""?"", <CallerArgumentExpression(""echo"")> Optional echo As String = ""?"") As String
            Get
                Return text & echo
            End Get
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext, targetFramework:=TargetFramework.Net50)
            Dim ids = compilation.GetDiagnostics().Select(Function(diagnostic) diagnostic.Id).Distinct()
            Assert.Contains("BC42505", ids)
            Assert.Contains("BC42504", ids)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_ReferenceKindsAndRetarget()
            Dim producer = CreateCompilation(OptionalWriteOnlyDeclaration(), options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim implementation = producer.EmitToImageReference()
            Dim metadataOnly = MetadataReference.CreateFromImage(producer.EmitToArray(options:=New EmitOptions(metadataOnly:=True)))
            Dim implementationConsumer = CreateCompilation(OptionalWriteOnlyConsumer(), references:={implementation}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(implementationConsumer, expectedOutput:="74").VerifyDiagnostics()
            Dim metadataConsumer = CreateCompilation(OptionalWriteOnlyConsumer(), references:={metadataOnly}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            metadataConsumer.VerifyDiagnostics()
            Dim imported = AssignedProperty(metadataConsumer, "box.Item()")
            Assert.True(imported.Parameters.Single().IsOptional)
            Assert.Equal(7, imported.Parameters.Single().ExplicitDefaultValue)

            Dim lib1 = CreateCompilation("
<Assembly: System.Reflection.AssemblyVersion(""1.0.0.0"")>
Public Class Box
    Public N As Integer
End Class
", assemblyName:="Lib", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim lib2 = CreateCompilation("
<Assembly: System.Reflection.AssemblyVersion(""1.0.1.0"")>
Public Class Box
    Public N As Integer
End Class
", assemblyName:="Lib", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim retargetProducer = CreateCompilation("
Public Module Extensions
    Extension(box As Box)
        Public WriteOnly Property Item(Optional index As Integer = 7) As Integer
            Set(value As Integer)
                box.N = index
            End Set
        End Property
    End Extension
End Module
", references:={lib1.EmitToImageReference()}, assemblyName:="RetargetProducer", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim current = CreateCompilation(OptionalWriteOnlyConsumer(), references:={lib2.EmitToImageReference(), retargetProducer.ToMetadataReference()}, assemblyName:="RetargetConsumer", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            current.VerifyDiagnostics()
            Assert.NotEmpty(current.EmitToArray())
            Dim [property] = AssignedProperty(current, "box.Item()")
            Assert.True([property].Parameters.Single().IsOptional)
            Assert.Equal(7, [property].Parameters.Single().ExplicitDefaultValue)
            Dim reducedFrom = [property].GetType().GetProperty("ReducedFrom", BindingFlags.Instance Or BindingFlags.Public Or BindingFlags.NonPublic).GetValue([property])
            Assert.Contains("RetargetingPropertySymbol", reducedFrom.GetType().Name)
            Dim receiver = DirectCast([property].GetType().GetProperty("ReceiverType", BindingFlags.Instance Or BindingFlags.Public Or BindingFlags.NonPublic).GetValue([property]), ITypeSymbol)
            Assert.Equal(New Version(1, 0, 1, 0), receiver.ContainingAssembly.Identity.Version)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_OverloadDiagnostics()
            Dim compilation = CreateCompilation("
Public Class Box
End Class
Public Module Extensions
    Extension(box As Box)
        Public ReadOnly Property Item(index As Integer) As Integer
            Get
                Return index
            End Get
        End Property
        Public ReadOnly Property Item(Optional index As Integer = 1) As Integer
            Get
                Return index
            End Get
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        Dim omitted = box.Item()
        Dim supplied = box.Item(4)
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim ids = compilation.GetDiagnostics().Select(Function(diagnostic) diagnostic.Id).Distinct()
            ' Both overloads remain candidates. The supplied argument is ambiguous.
            ' The omitted call can use the optional overload, so BC30455 is not reported.
            Assert.Contains("BC30300", ids)
            Assert.Contains("BC30521", ids)
            Assert.DoesNotContain("BC30455", ids)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_DefaultAndLatestStayLegacy()
            For Each version In {LanguageVersion.Default, LanguageVersion.Latest}
                Dim compilation = CreateCompilation(OptionalWriteOnlySource(), options:=TestOptions.ReleaseDll, parseOptions:=TestOptions.Regular.WithLanguageVersion(version))
                Assert.Equal(LanguageVersion.VisualBasic17_13, compilation.LanguageVersion)
                Dim ids = compilation.GetDiagnostics().Where(Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error).Select(Function(diagnostic) diagnostic.Id).Distinct()
                Assert.Contains("BC30188", ids)
                Assert.Contains("BC30456", ids)
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_MetadataFlags()
            Dim producer = CreateCompilation(OptionalWriteOnlyDeclaration(), options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            AssertOptionalIndexMetadata(producer.EmitToArray())
            AssertOptionalIndexMetadata(producer.EmitToArray(options:=New EmitOptions(metadataOnly:=True)))
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_CSharpProducer()
            Dim csharp = CreateCSharpCompilation("
public class Box { public int N; }
public static class BoxExtensions
{
    extension(Box box)
    {
        public int this[int index = 7]
        {
            set { box.N = index; }
        }
    }
}
", compilationOptions:=New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            Assert.Contains("CS1066", csharp.GetDiagnostics().Select(Function(diagnostic) diagnostic.Id))
            Dim consumer = CreateCompilation(OptionalWriteOnlyConsumer(), references:={csharp.EmitToImageReference()}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(consumer, expectedOutput:="74").VerifyDiagnostics()
            Dim imported = AssignedProperty(consumer, "box.Item()")
            Assert.True(imported.Parameters.Single().IsOptional)
            Assert.Equal(7, imported.Parameters.Single().ExplicitDefaultValue)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_OptionalIndex_CSharpConsumer()
            Dim producer = CreateCompilation(OptionalWriteOnlyDeclaration(), options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim references = TargetFrameworkUtil.GetReferences(TargetFramework.Net100).Concat({producer.EmitToImageReference()})
            Dim options = New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            Dim explicitIndex = CreateCSharpCompilation("
class Program
{
    static void Main()
    {
        var box = new Box();
        box[4] = 1;
        box[index: 5] = 2;
    }
}
", referencedAssemblies:=references, compilationOptions:=options)
            explicitIndex.VerifyDiagnostics()
            Dim omitted = CreateCSharpCompilation("
class Program
{
    static void Main()
    {
        var box = new Box();
        box[] = 1;
    }
}
", referencedAssemblies:=references, compilationOptions:=options)
            Dim ids = omitted.GetDiagnostics().Select(Function(diagnostic) diagnostic.Id).Distinct()
            Assert.Contains("CS1001", ids)
        End Sub

        Private Shared Function OptionalReadOnlySource() As String
            Return "
Public Class Box
End Class
Public Module Extensions
    Extension(box As Box)
        Public ReadOnly Property Item(Optional index As Integer = 7) As Integer
            Get
                Return index
            End Get
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box.Item())
        System.Console.Write(box.Item(4))
        System.Console.Write(box.Item(index:=5))
        System.Console.Write(box())
    End Sub
End Module
"
        End Function

        Private Shared Function OptionalReadWriteSource() As String
            Return "
Public Class Box
    Public N As Integer
    Public Gets As Integer
    Public Sets As Integer
End Class
Public Module Extensions
    Extension(box As Box)
        Public Property Item(Optional index As Integer = 3) As Integer
            Get
                box.Gets += 1
                Return index
            End Get
            Set(value As Integer)
                box.Sets += 1
                box.N = index * 10 + value
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        box.Item() += 1
        System.Console.Write(box.Gets)
        System.Console.Write(box.Sets)
        System.Console.Write(box.N)
    End Sub
End Module
"
        End Function

        Private Shared Function OptionalWriteOnlyDeclaration() As String
            Return "
Public Class Box
    Public N As Integer
End Class
Public Module Extensions
    Extension(box As Box)
        Public WriteOnly Property Item(Optional index As Integer = 7) As Integer
            Set(value As Integer)
                box.N = index
            End Set
        End Property
    End Extension
End Module
"
        End Function

        Private Shared Function OptionalWriteOnlyConsumer() As String
            Return "
Module Program
    Sub Main()
        Dim box As New Box()
        box.Item() = 1
        System.Console.Write(box.N)
        box.Item(4) = 1
        System.Console.Write(box.N)
    End Sub
End Module
"
        End Function

        Private Shared Function OptionalWriteOnlySource() As String
            Return OptionalWriteOnlyDeclaration() & OptionalWriteOnlyConsumer()
        End Function

        Private Shared Sub AssertOptionalIndexMetadata(image As ImmutableArray(Of Byte))
            Dim implementationOptional = False
            Dim groupingUnmarked = False
            Using stream = New IO.MemoryStream(image.ToArray())
                Using pe = New PEReader(stream)
                    Dim reader = pe.GetMetadataReader()
                    For Each handle In reader.MethodDefinitions
                        Dim method = reader.GetMethodDefinition(handle)
                        If reader.GetString(method.Name) <> "set_Item" Then
                            Continue For
                        End If

                        Dim typeName = reader.GetString(reader.GetTypeDefinition(method.GetDeclaringType()).Name)
                        For Each parameterHandle In method.GetParameters()
                            Dim parameter = reader.GetParameter(parameterHandle)
                            If reader.GetString(parameter.Name) <> "index" Then
                                Continue For
                            End If

                            If typeName = "Extensions" Then
                                Assert.Equal(ParameterAttributes.Optional Or ParameterAttributes.HasDefault, parameter.Attributes)
                                implementationOptional = True
                            ElseIf typeName.StartsWith("<G>$", StringComparison.Ordinal) Then
                                Assert.Equal(ParameterAttributes.Optional Or ParameterAttributes.HasDefault, parameter.Attributes)
                                groupingUnmarked = True
                            End If
                        Next
                    Next
                End Using
            End Using

            Assert.True(implementationOptional)
            Assert.True(groupingUnmarked)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_GroupingParameter_OptionalConstants()
            AssertGroupingParametersMatch("
Public Enum Shade
    Red = 1
End Enum
Public Class Box
End Class
Public Module Extensions
    Extension(box As Box)
        Public Property Item(Optional number As Integer = 1, Optional name As String = ""a"", Optional missing As String = Nothing, Optional flag As Boolean = True, Optional shade As Shade = Shade.Red) As Integer
            Get
                Return number
            End Get
            Set(value As Integer)
            End Set
        End Property
    End Extension
End Module
", "get_Item", "set_Item", {"number", "name", "missing", "flag", "shade"}, "value")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_GroupingParameter_DecimalAndDate()
            AssertGroupingParametersMatch("
Public Class Box
End Class
Public Module Extensions
    Extension(box As Box)
        Public ReadOnly Property Item(Optional amount As Decimal = 1.5D, Optional started As Date = #2000-01-01#) As Integer
            Get
                Return 1
            End Get
        End Property
    End Extension
End Module
", "get_Item", Nothing, {"amount", "started"}, Nothing)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_GroupingParameter_RequiredThenOptional()
            AssertGroupingParametersMatch("
Public Class Box
End Class
Public Module Extensions
    Extension(box As Box)
        Public ReadOnly Property Item(index As Integer, Optional extra As Integer = 8, Optional tail As Integer = 9) As Integer
            Get
                Return index + extra + tail
            End Get
        End Property
    End Extension
End Module
", "get_Item", Nothing, {"index", "extra", "tail"}, Nothing)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_GroupingParameter_ParamArray()
            AssertGroupingParametersMatch("
Public Class Box
End Class
Public Module Extensions
    Extension(box As Box)
        Public ReadOnly Property ReadItem(ParamArray indexes() As Integer) As Integer
            Get
                Return indexes.Length
            End Get
        End Property
        Public Property BothItem(ParamArray indexes() As Integer) As Integer
            Get
                Return indexes.Length
            End Get
            Set(value As Integer)
            End Set
        End Property
        Public WriteOnly Property WriteItem(ParamArray indexes() As Integer) As Integer
            Set(value As Integer)
            End Set
        End Property
    End Extension
End Module
", "get_ReadItem", Nothing, {"indexes"}, Nothing)
            Dim image = EmitGroupingImage(ParamArraySource())
            AssertGroupingParametersMatch(image, "get_BothItem", "set_BothItem", {"indexes"}, "value")
            AssertGroupingParametersMatch(image, Nothing, "set_WriteItem", {"indexes"}, "value")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_GroupingParameter_CallerInformation()
            AssertGroupingParametersMatch(True, "
Imports System.Runtime.CompilerServices
Public Class Box
End Class
Public Module Extensions
    Extension(box As Box)
        Public ReadOnly Property Item(first As Integer, second As Integer, <CallerLineNumber> Optional line As Integer = -1, <CallerMemberName> Optional member As String = ""?"", <CallerFilePath> Optional path As String = ""?"", <CallerArgumentExpression(""second"")> Optional text As String = ""?"") As String
            Get
                Return text
            End Get
        End Property
    End Extension
End Module
", "get_Item", Nothing, {"line", "member", "path", "text"}, Nothing)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_GroupingParameter_ReceiverCallerArgumentStaysOnImplementation()
            Dim image = EmitGroupingImage("
Imports System.Runtime.CompilerServices
Public Class Box
End Class
Public Module Extensions
    Extension(box As Box)
        Public ReadOnly Property FromReceiver(<CallerArgumentExpression(""box"")> Optional text As String = ""?"") As String
            Get
                Return text
            End Get
        End Property
    End Extension
End Module
", useCallerReferences:=True)
            Dim implementation = FindObservedParameter(image, "get_FromReceiver", "text", grouping:=False)
            Dim grouping = FindObservedParameter(image, "get_FromReceiver", "text", grouping:=True)
            Assert.Contains("CallerArgumentExpressionAttribute", implementation.CustomAttributes, StringComparison.Ordinal)
            Assert.DoesNotContain("CallerArgumentExpressionAttribute", grouping.CustomAttributes, StringComparison.Ordinal)
        End Sub

        Private Shared Function ParamArraySource() As String
            Return "
Public Class Box
End Class
Public Module Extensions
    Extension(box As Box)
        Public ReadOnly Property ReadItem(ParamArray indexes() As Integer) As Integer
            Get
                Return indexes.Length
            End Get
        End Property
        Public Property BothItem(ParamArray indexes() As Integer) As Integer
            Get
                Return indexes.Length
            End Get
            Set(value As Integer)
            End Set
        End Property
        Public WriteOnly Property WriteItem(ParamArray indexes() As Integer) As Integer
            Set(value As Integer)
            End Set
        End Property
    End Extension
End Module
"
        End Function

        Private Shared Sub AssertGroupingParametersMatch(source As String, getter As String, setter As String, indexNames As String(), valueName As String)
            AssertGroupingParametersMatch(EmitGroupingImage(source), getter, setter, indexNames, valueName)
        End Sub

        Private Shared Sub AssertGroupingParametersMatch(useCallerReferences As Boolean, source As String, getter As String, setter As String, indexNames As String(), valueName As String)
            AssertGroupingParametersMatch(EmitGroupingImage(source, useCallerReferences), getter, setter, indexNames, valueName)
        End Sub

        Private Shared Sub AssertGroupingParametersMatch(image As ImmutableArray(Of Byte), getter As String, setter As String, indexNames As String(), valueName As String)
            If getter IsNot Nothing Then
                For Each name In indexNames
                    AssertParameterMetadataMatches(image, getter, name)
                Next
            End If

            If setter IsNot Nothing Then
                For Each name In indexNames
                    AssertParameterMetadataMatches(image, setter, name)
                Next

                If valueName IsNot Nothing Then
                    Dim value = FindObservedParameter(image, setter, valueName, grouping:=True)
                    Assert.True(value.Found)
                    Assert.Equal(ParameterAttributes.None, value.Attributes)
                    Assert.Equal("", value.CustomAttributes)
                End If
            End If
        End Sub

        Private Shared Sub AssertParameterMetadataMatches(image As ImmutableArray(Of Byte), methodName As String, parameterName As String)
            Dim implementation = FindObservedParameter(image, methodName, parameterName, grouping:=False)
            Dim grouping = FindObservedParameter(image, methodName, parameterName, grouping:=True)
            Assert.True(implementation.Found)
            Assert.True(grouping.Found)
            Assert.Equal(implementation.Attributes, grouping.Attributes)
            Assert.Equal(implementation.Constant, grouping.Constant)
            Assert.Equal(implementation.CustomAttributes, grouping.CustomAttributes)
            Assert.Equal(implementation.Sequence - 1, grouping.Sequence)
        End Sub

        Private Shared Function EmitGroupingImage(source As String, Optional useCallerReferences As Boolean = False) As ImmutableArray(Of Byte)
            Dim compilation = If(useCallerReferences,
                CreateCompilation(source, options:=TestOptions.ReleaseDll, parseOptions:=VbNext, targetFramework:=TargetFramework.Net50),
                CreateCompilation(source, options:=TestOptions.ReleaseDll, parseOptions:=VbNext))
            compilation.VerifyDiagnostics()
            Return compilation.EmitToArray()
        End Function

        Private Structure ObservedParameter
            Public Found As Boolean
            Public Attributes As ParameterAttributes
            Public Sequence As Integer
            Public Constant As String
            Public CustomAttributes As String
        End Structure

        Private Shared Function FindObservedParameter(image As ImmutableArray(Of Byte), methodName As String, parameterName As String, grouping As Boolean) As ObservedParameter
            Using stream = New IO.MemoryStream(image.ToArray())
                Using pe = New PEReader(stream)
                    Dim reader = pe.GetMetadataReader()
                    For Each handle In reader.MethodDefinitions
                        Dim method = reader.GetMethodDefinition(handle)
                        If reader.GetString(method.Name) <> methodName Then
                            Continue For
                        End If

                        Dim typeName = reader.GetString(reader.GetTypeDefinition(method.GetDeclaringType()).Name)
                        Dim isGrouping = typeName.StartsWith("<G>$", StringComparison.Ordinal)
                        If isGrouping <> grouping Then
                            Continue For
                        End If

                        For Each parameterHandle In method.GetParameters()
                            Dim parameter = reader.GetParameter(parameterHandle)
                            If reader.GetString(parameter.Name) <> parameterName Then
                                Continue For
                            End If

                            Return New ObservedParameter With {
                                .Found = True,
                                .Attributes = parameter.Attributes,
                                .Sequence = parameter.SequenceNumber,
                                .Constant = ConstantText(reader, parameter),
                                .CustomAttributes = AttributeText(reader, parameter)
                            }
                        Next
                    Next
                End Using
            End Using

            Return New ObservedParameter With {.Constant = "", .CustomAttributes = ""}
        End Function

        Private Shared Function ConstantText(reader As MetadataReader, parameter As Parameter) As String
            Dim handle = parameter.GetDefaultValue()
            If handle.IsNil Then
                Return ""
            End If

            Dim constant = reader.GetConstant(handle)
            Return constant.TypeCode.ToString() & ":" & BitConverter.ToString(reader.GetBlobBytes(constant.Value))
        End Function

        Private Shared Function AttributeText(reader As MetadataReader, parameter As Parameter) As String
            Dim names As New List(Of String)
            For Each handle In parameter.GetCustomAttributes()
                names.Add(AttributeTypeName(reader, reader.GetCustomAttribute(handle)))
            Next

            names.Sort(StringComparer.Ordinal)
            Return String.Join(",", names)
        End Function

        Private Shared Function MemberAttributeNames(image As ImmutableArray(Of Byte), memberName As String, grouping As Boolean, isProperty As Boolean) As String
            Using stream = New IO.MemoryStream(image.ToArray())
                Using pe = New PEReader(stream)
                    Dim reader = pe.GetMetadataReader()
                    Dim names As New List(Of String)
                    If isProperty Then
                        For Each handle In reader.PropertyDefinitions
                            Dim definition = reader.GetPropertyDefinition(handle)
                            If reader.GetString(definition.Name) <> memberName OrElse PropertyIsGrouping(reader, handle) <> grouping Then
                                Continue For
                            End If

                            For Each attributeHandle In definition.GetCustomAttributes()
                                names.Add(AttributeTypeName(reader, reader.GetCustomAttribute(attributeHandle)))
                            Next
                        Next
                    Else
                        For Each handle In reader.MethodDefinitions
                            Dim method = reader.GetMethodDefinition(handle)
                            If reader.GetString(method.Name) <> memberName Then
                                Continue For
                            End If

                            Dim typeName = reader.GetString(reader.GetTypeDefinition(method.GetDeclaringType()).Name)
                            If typeName.StartsWith("<G>$", StringComparison.Ordinal) <> grouping Then
                                Continue For
                            End If

                            For Each attributeHandle In method.GetCustomAttributes()
                                names.Add(AttributeTypeName(reader, reader.GetCustomAttribute(attributeHandle)))
                            Next
                        Next
                    End If

                    names.Sort(StringComparer.Ordinal)
                    Return String.Join(",", names)
                End Using
            End Using
        End Function

        Private Shared Function PropertyIsGrouping(reader As MetadataReader, propertyHandle As PropertyDefinitionHandle) As Boolean
            For Each handle In reader.TypeDefinitions
                Dim type = reader.GetTypeDefinition(handle)
                For Each candidate In type.GetProperties()
                    If candidate <> propertyHandle Then
                        Continue For
                    End If

                    Return reader.GetString(type.Name).StartsWith("<G>$", StringComparison.Ordinal)
                Next
            Next

            Return False
        End Function

        Private Shared Function AttributeCount(attributes As String, name As String) As Integer
            If attributes.Length = 0 Then
                Return 0
            End If

            Dim count = 0
            For Each attribute In attributes.Split(","c)
                If attribute = name Then
                    count += 1
                End If
            Next

            Return count
        End Function

        Private Shared Function AttributeTypeName(reader As MetadataReader, attribute As CustomAttribute) As String
            Dim constructor = attribute.Constructor
            If constructor.Kind = HandleKind.MemberReference Then
                Return TypeHandleName(reader, reader.GetMemberReference(CType(constructor, MemberReferenceHandle)).Parent)
            End If

            If constructor.Kind = HandleKind.MethodDefinition Then
                Dim method = reader.GetMethodDefinition(CType(constructor, MethodDefinitionHandle))
                Return reader.GetString(reader.GetTypeDefinition(method.GetDeclaringType()).Name)
            End If

            Return constructor.Kind.ToString()
        End Function

        Private Shared Function TypeHandleName(reader As MetadataReader, handle As EntityHandle) As String
            If handle.Kind = HandleKind.TypeReference Then
                Return reader.GetString(reader.GetTypeReference(CType(handle, TypeReferenceHandle)).Name)
            End If

            If handle.Kind = HandleKind.TypeDefinition Then
                Return reader.GetString(reader.GetTypeDefinition(CType(handle, TypeDefinitionHandle)).Name)
            End If

            Return handle.Kind.ToString()
        End Function

        <Fact>
        Public Sub ExtensionProperty_DistinctFamilies_ExposeBothCSharpIndexers()
            Dim producer = FamilyProducer(ItemProperty() & AtProperty())
            VerifyFamilyCSharp(producer, "System.Console.Write(box[""abc""]);", "abc")
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4]);", "40")
            VerifyFamilyVb(FamilyModule(ItemProperty() & AtProperty()) & FamilyProgram("
        System.Console.Write(box.Item(4))
        System.Console.Write(box.At(""abc""))
        System.Console.Write(box(4))
        System.Console.Write(box(""abc""))"), "40abc40abc")
            AssertFamilies(producer, "At", "<G>$D7E216227B50A201", "<M>$73244CD89C36C983", "Item", "<G>$3911407031E8B6B9", "<M>$4805D0364C30A62B")
            AssertImplementationCount(producer, "get_Item", 1)
            AssertImplementationCount(producer, "get_At", 1)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_DistinctFamilies_ReversedOrder_ExposeBothCSharpIndexers()
            Dim producer = FamilyProducer(AtProperty() & ItemProperty())
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4]);", "40")
            VerifyFamilyCSharp(producer, "System.Console.Write(box[""abc""]);", "abc")
            AssertFamilies(producer, "At", "<G>$D7E216227B50A201", "<M>$73244CD89C36C983", "Item", "<G>$3911407031E8B6B9", "<M>$4805D0364C30A62B")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_ThreeFamilies_ExposeEachCSharpIndexer()
            Dim producer = FamilyProducer(ItemProperty() & AtProperty() & FlagProperty())
            VerifyFamilyCSharp(producer, "System.Console.Write(box[true]);", "yes")
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4]);", "40")
            VerifyFamilyCSharp(producer, "System.Console.Write(box[""abc""]);", "abc")
            Assert.Equal(3, ReadFamilies(producer.EmitToArray()).Length)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_DistinctFamilies_SeparateBlocks_ExposeBothCSharpIndexers()
            Dim producer = CreateCompilation(FamilyBox() & "
Public Module BoxExtensions
    Extension(box As Box)
" & ItemProperty() & "
    End Extension
    Extension(box As Box)
" & AtProperty() & "
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            producer.VerifyDiagnostics()
            VerifyFamilyCSharp(producer, "System.Console.Write(box[""abc""]);", "abc")
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4]);", "40")
            AssertFamilies(producer, "At", "<G>$D7E216227B50A201", "<M>$73244CD89C36C983", "Item", "<G>$3911407031E8B6B9", "<M>$4805D0364C30A62B")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_DistinctFamilies_PartialModules_AreOrderIndependent()
            Dim first = PartialFamilyCompilation(ItemProperty(), AtProperty())
            Dim reversed = PartialFamilyCompilation(AtProperty(), ItemProperty())
            VerifyFamilyCSharp(first, "System.Console.Write(box[""abc""]);", "abc")
            VerifyFamilyCSharp(reversed, "System.Console.Write(box[4]);", "40")
            AssertFamilies(first, "At", "<G>$D7E216227B50A201", "<M>$73244CD89C36C983", "Item", "<G>$3911407031E8B6B9", "<M>$4805D0364C30A62B")
            AssertFamilies(reversed, "At", "<G>$D7E216227B50A201", "<M>$73244CD89C36C983", "Item", "<G>$3911407031E8B6B9", "<M>$4805D0364C30A62B")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_SingleFamily_PreservesHistoricalGroupingAndMarker()
            Dim producer = FamilyProducer(ItemProperty())
            AssertFamilies(producer, "Item", "<G>$8D07098A8288F079", "<M>$7F93D3209D6E48BB")
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4]);", "40")
            VerifyFamilyVb(FamilyModule(ItemProperty()) & FamilyProgram("
        System.Console.Write(box.Item(4))
        System.Console.Write(box(4))"), "4040")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_SameNameOverloads_StayOneFamily()
            Dim producer = FamilyProducer("
        Public ReadOnly Property Item(index As Integer) As Integer
            Get
                Return index * 10
            End Get
        End Property
        Public ReadOnly Property Item(index As Integer, column As Integer) As Integer
            Get
                Return index * 100 + column
            End Get
        End Property")
            AssertFamilies(producer, "Item", "<G>$8D07098A8288F079", "<M>$7F93D3209D6E48BB")
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4]);", "40")
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4, 3]);", "403")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_CaseVariants_StayOneFamily()
            Dim producer = FamilyProducer("
        Public ReadOnly Property Item(index As Integer) As Integer
            Get
                Return index * 10
            End Get
        End Property
        Public ReadOnly Property ITEM(key As String) As String
            Get
                Return key
            End Get
        End Property")
            AssertFamilies(producer, "Item", "<G>$8D07098A8288F079", "<M>$7F93D3209D6E48BB")
            VerifyFamilyVb(FamilyModule("
        Public ReadOnly Property Item(index As Integer) As Integer
            Get
                Return index * 10
            End Get
        End Property
        Public ReadOnly Property ITEM(key As String) As String
            Get
                Return key
            End Get
        End Property") & FamilyProgram("
        System.Console.Write(box(4))
        System.Console.Write(box(""abc""))"), "40abc")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_BetterCandidate_SelectsNewlyExposedFamily()
            Dim producer = FamilyProducer(OptionalItemProperty() & ExactAtProperty())
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4]);", "A4")
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4, 2]);", "I4:2")
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4, 3]);", "I4:3")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_BetterCandidate_ReversedOrder_SelectsNewlyExposedFamily()
            Dim producer = FamilyProducer(ExactAtProperty() & OptionalItemProperty())
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4]);", "A4")
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4, 2]);", "I4:2")
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4, 3]);", "I4:3")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_IdenticalReadableFamilies_RemainAmbiguous()
            Dim properties = "
        Public ReadOnly Property Item(index As Integer) As String
            Get
                Return ""I""
            End Get
        End Property
        Public ReadOnly Property At(index As Integer) As String
            Get
                Return ""A""
            End Get
        End Property"
            VerifyFamilyVb(FamilyModule(properties) & FamilyProgram("
        System.Console.Write(box.Item(1))
        System.Console.Write(box.At(1))"), "IA")
            Dim ambiguous = CreateCompilation(FamilyModule(properties) & FamilyProgram("
        Dim value = box(1)"), options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Assert.Contains(ambiguous.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NoMostSpecificOverload2)
            Dim csharp = FamilyCSharp(FamilyProducer(properties), "System.Console.Write(box[1]);")
            Assert.Contains("CS0021", csharp.GetDiagnostics().Select(Function(diagnostic) diagnostic.Id))
        End Sub

        <Fact>
        Public Sub ExtensionProperty_ReadableAndWriteOnlyFamilies_RemainAmbiguous()
            Dim properties = "
        Public ReadOnly Property Item(index As Integer) As String
            Get
                Return ""I""
            End Get
        End Property
        Public WriteOnly Property Sink(index As Integer) As String
            Set(value As String)
            End Set
        End Property"
            VerifyFamilyVb(FamilyModule(properties) & FamilyProgram("
        System.Console.Write(box.Item(1))
        box.Sink(1) = ""z"""), "I")
            Dim ambiguous = CreateCompilation(FamilyModule(properties) & FamilyProgram("
        Dim value = box(1)"), options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Assert.Contains(ambiguous.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NoMostSpecificOverload2)
            Dim csharp = FamilyCSharp(FamilyProducer(properties), "var value = box[1];")
            Assert.Contains("CS0021", csharp.GetDiagnostics().Select(Function(diagnostic) diagnostic.Id))
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NoncompetingWriteOnlyFamily_Binds()
            Dim producer = FamilyProducer("
        Public ReadOnly Property Item(index As Integer) As String
            Get
                Return ""I"" & index.ToString()
            End Get
        End Property
        Public WriteOnly Property Sink(key As String) As String
            Set(value As String)
                System.Console.Write(""S"" & key & value)
            End Set
        End Property")
            VerifyFamilyCSharp(producer, "
        System.Console.Write(box[4]);
        box[""ab""] = ""z"";", "I4Sabz")
            VerifyFamilyVb(FamilyModule("
        Public ReadOnly Property Item(index As Integer) As String
            Get
                Return ""I"" & index.ToString()
            End Get
        End Property
        Public WriteOnly Property Sink(key As String) As String
            Set(value As String)
                System.Console.Write(""S"" & key & value)
            End Set
        End Property") & FamilyProgram("
        System.Console.Write(box(4))
        box(""ab"") = ""z"""), "I4Sabz")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_ParamArrayFamily_DefersToBetterOptionalSignature()
            Dim producer = FamilyProducer(OptionalItemProperty() & "
        Public ReadOnly Property Spread(ParamArray values As Integer()) As String
            Get
                Return ""P"" & values.Length.ToString()
            End Get
        End Property")
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4]);", "I4:2")
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4, 5, 6]);", "P3")
            VerifyFamilyCSharp(producer, "System.Console.Write(box[new int[] { 4, 5 }]);", "P2")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_MixedModule_PreservesOrdinaryMembers()
            Dim properties = "
        Public ReadOnly Property Marker As String
            Get
                Return ""M""
            End Get
        End Property
" & ItemProperty() & AtProperty()
            Dim source = FamilyBox() & "
Public Module BoxExtensions
    <System.Runtime.CompilerServices.Extension>
    Public Function WordCount(value As String) As Integer
        Return value.Length
    End Function
    Extension(box As Box)
" & properties & "
    End Extension
End Module
"
            Dim producer = CreateCompilation(source, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            producer.VerifyDiagnostics()
            VerifyFamilyCSharp(producer, "
        System.Console.Write(box.Marker);
        System.Console.Write(box[4]);
        System.Console.Write(box[""ab""]);
        System.Console.Write(""hi"".WordCount());", "M40ab2")
            VerifyFamilyVb(source & FamilyProgram("
        System.Console.Write(box.Marker)
        System.Console.Write(box.Item(4))
        System.Console.Write(box.At(""ab""))
        System.Console.Write(""hi"".WordCount())"), "M40ab2")
            Dim families = ReadFamilies(producer.EmitToArray())
            Assert.Equal(2, families.Length)
            Assert.Contains(ReadGroupingNames(producer.EmitToArray()), Function(name) name = "<G>$8D07098A8288F079")
            AssertImplementationCount(producer, "get_Item", 1)
            AssertImplementationCount(producer, "get_At", 1)
            AssertImplementationCount(producer, "get_Marker", 1)
            AssertImplementationCount(producer, "WordCount", 1)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_MultiFamilyOptionalParameter_PreservesHasDefault()
            Dim image = FamilyProducer(ItemProperty() & "
        Public ReadOnly Property At(index As Integer, Optional column As Integer = 2) As Integer
            Get
                Return column
            End Get
        End Property").EmitToArray()
            Dim parameter = FindObservedParameter(image, "get_At", "column", grouping:=True)
            Assert.True(parameter.Found)
            Assert.Equal(ParameterAttributes.Optional Or ParameterAttributes.HasDefault, parameter.Attributes)
            Assert.Equal("Int32:02-00-00-00", parameter.Constant)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_FriendFamily_RespectsInternalsVisibleTo()
            Dim producer = CreateCompilation("
<Assembly: System.Runtime.CompilerServices.InternalsVisibleTo(""FriendConsumer"")>
" & FamilyModule(ItemProperty() & "
        Friend ReadOnly Property At(key As String) As String
            Get
                Return key
            End Get
        End Property"), assemblyName:="FriendProducer", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            producer.VerifyDiagnostics()
            Dim consumer = CreateCompilation(FamilyProgram("
        System.Console.Write(box(4))
        System.Console.Write(box(""abc""))"), references:={producer.EmitToImageReference()}, assemblyName:="FriendConsumer", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(consumer, expectedOutput:="40abc").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_UnauthorizedAssembly_RejectsFriendFamily()
            Dim producer = CreateCompilation("
<Assembly: System.Runtime.CompilerServices.InternalsVisibleTo(""FriendConsumer"")>
" & FamilyModule(ItemProperty() & "
        Friend ReadOnly Property At(key As String) As String
            Get
                Return key
            End Get
        End Property"), assemblyName:="FriendProducer", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim consumer = CreateCompilation(FamilyProgram("
        Dim hidden = box.At(""abc"")"), references:={producer.EmitToImageReference()}, assemblyName:="OtherConsumer", parseOptions:=VbNext)
            Assert.Null(consumer.GetSemanticModel(consumer.SyntaxTrees.Single()).GetSymbolInfo(MemberAccess(consumer, "At")).Symbol)
            Assert.Contains(consumer.GetDiagnostics(), Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error)
            VerifyFamilyCSharp(producer, "System.Console.Write(box[4]);", "40")
            Dim hidden = FamilyCSharp(producer, "System.Console.Write(box[""abc""]);")
            Assert.Contains(hidden.GetDiagnostics(), Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_InterfaceFamilies_ExposeBothCSharpIndexers()
            Dim producer = CreateCompilation("
Public Interface IText
    Function Text() As String
End Interface
Public Class NamedText
    Implements IText
    Public Function Text() As String Implements IText.Text
        Return ""cat""
    End Function
End Class
Public Module TextExtensions
    Extension(text As IText)
        Public ReadOnly Property Item(index As Integer) As String
            Get
                Return ""I"" & index.ToString()
            End Get
        End Property
        Public ReadOnly Property At(key As String) As String
            Get
                Return key
            End Get
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            producer.VerifyDiagnostics()
            Dim csharp = CreateCSharpCompilation("
class Program
{
    static void Main()
    {
        IText text = new NamedText();
        System.Console.Write(text[4]);
        System.Console.Write(text[""ab""]);
    }
}
", referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net100).Concat({producer.EmitToImageReference()}),
               compilationOptions:=New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.ConsoleApplication))
            VerifyNet100CSharpConsumer(csharp, "I4ab")
            Assert.Equal(2, ReadFamilies(producer.EmitToArray()).Length)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_StructureFamilies_ExposeBothCSharpIndexers()
            Dim producer = CreateCompilation("
Public Structure Pair
    Public N As Integer
End Structure
Public Module PairExtensions
    Extension(pair As Pair)
        Public ReadOnly Property Item(index As Integer) As Integer
            Get
                Return pair.N + index
            End Get
        End Property
        Public ReadOnly Property At(key As String) As String
            Get
                Return key
            End Get
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            producer.VerifyDiagnostics()
            Dim csharp = CreateCSharpCompilation("
class Program
{
    static void Main()
    {
        var pair = new Pair();
        pair.N = 3;
        System.Console.Write(pair[4]);
        System.Console.Write(pair[""ab""]);
    }
}
", referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net100).Concat({producer.EmitToImageReference()}),
               compilationOptions:=New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.ConsoleApplication))
            VerifyNet100CSharpConsumer(csharp, "7ab")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_ConstructedGenericFamilies_ExposeBothCSharpIndexers()
            Dim producer = CreateCompilation("
Public Class Holder(Of T)
    Public Value As T
End Class
Public Module HolderExtensions
    Extension(holder As Holder(Of Integer))
        Public ReadOnly Property Item(index As Integer) As Integer
            Get
                Return holder.Value + index
            End Get
        End Property
        Public ReadOnly Property At(key As String) As String
            Get
                Return key
            End Get
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            producer.VerifyDiagnostics()
            Dim csharp = CreateCSharpCompilation("
class Program
{
    static void Main()
    {
        var holder = new Holder<int>();
        holder.Value = 3;
        System.Console.Write(holder[4]);
        System.Console.Write(holder[""ab""]);
    }
}
", referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net100).Concat({producer.EmitToImageReference()}),
               compilationOptions:=New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.ConsoleApplication))
            VerifyNet100CSharpConsumer(csharp, "7ab")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_InstanceMember_PrecedesExtensionFamily()
            Dim compilation = CreateCompilation("
Public Class Box
    Public ReadOnly Property Item(index As Integer) As String
        Get
            Return ""native""
        End Get
    End Property
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Item(index As Integer) As String
            Get
                Return ""extension""
            End Get
        End Property
        Public ReadOnly Property At(key As String) As String
            Get
                Return key
            End Get
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box.Item(1))
        System.Console.Write(box.At(""ab""))
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(compilation, expectedOutput:="nativeab").VerifyDiagnostics()
            AssertBoundName(compilation, "Item")
            Dim item = BoundProperty(compilation, "Item")
            Assert.Equal("Box", item.ContainingType.Name)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WithoutImports_HidesFamilies()
            Dim producer = CreateCompilation(FamilyBox() & "
Namespace Outer
Public Module BoxExtensions
    Extension(box As Box)
" & ItemProperty() & AtProperty() & "
    End Extension
End Module
End Namespace
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim hidden = CreateCompilation(FamilyProgram("
        Dim value = box.Item(4)"), references:={producer.EmitToImageReference()}, parseOptions:=VbNext)
            Assert.Contains(hidden.GetDiagnostics(), Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error)
            Dim imported = CreateCompilation("
Imports Outer
" & FamilyProgram("
        System.Console.Write(box.Item(4))
        System.Console.Write(box.At(""ab""))"), references:={producer.EmitToImageReference()}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(imported, expectedOutput:="40ab").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_Families_MetadataOnlyReference_BindsBoth()
            Dim producer = FamilyProducer(ItemProperty() & AtProperty())
            Dim reference = MetadataReference.CreateFromImage(producer.EmitToArray(options:=New EmitOptions(metadataOnly:=True)))
            Dim consumer = CreateCompilation(FamilyProgram("
        System.Console.Write(box.Item(4))
        System.Console.Write(box.At(""ab""))
        System.Console.Write(box(4))
        System.Console.Write(box(""ab""))"), references:={reference}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            consumer.VerifyDiagnostics()
            AssertBoundName(consumer, "Item")
            AssertBoundName(consumer, "At")
            AssertDefaultProperty(consumer, "box(4)", "Item")
            AssertDefaultProperty(consumer, "box(""ab"")", "At")
            Assert.Equal(2, ReadFamilies(producer.EmitToArray(options:=New EmitOptions(metadataOnly:=True))).Length)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_Families_CompilationReference_BindsBoth()
            Dim producer = FamilyProducer(ItemProperty() & AtProperty())
            Dim consumer = CreateCompilation(FamilyProgram("
        System.Console.Write(box.Item(4))
        System.Console.Write(box.At(""ab""))
        System.Console.Write(box(4))
        System.Console.Write(box(""ab""))"), references:={producer.ToMetadataReference()}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(consumer, expectedOutput:="40ab40ab").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_Families_RetargetedReference_FollowsLanguageVersion()
            Dim lib1 = CreateCompilation("
<Assembly: System.Reflection.AssemblyVersion(""1.0.0.0"")>
" & FamilyBox(), assemblyName:="Lib", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim lib2 = CreateCompilation("
<Assembly: System.Reflection.AssemblyVersion(""1.0.1.0"")>
" & FamilyBox(), assemblyName:="Lib", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim producer = CreateCompilation("
Public Module BoxExtensions
    Extension(box As Box)
" & ItemProperty() & AtProperty() & "
    End Extension
    <System.Runtime.CompilerServices.Extension>
    Public Function WordCount(value As String) As Integer
        Return value.Length
    End Function
End Module
", references:={lib1.EmitToImageReference()}, assemblyName:="RetargetProducer", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            producer.VerifyDiagnostics()
            Dim source = "
Module Program
    Sub Main()
        Dim box As New Box()
        Dim item = box.Item(4)
        Dim at = box.At(""ab"")
        Dim count = ""ab"".WordCount()
    End Sub
End Module
"
            Dim legacy = CreateCompilation(source, references:={lib2.EmitToImageReference(), producer.ToMetadataReference()}, assemblyName:="RetargetConsumer", parseOptions:=Vb17_13)
            Assert.Contains(legacy.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NameNotMember2)
            AssertBoundName(legacy, "WordCount")
            Dim current = CreateCompilation(source, references:={lib2.EmitToImageReference(), producer.ToMetadataReference()}, assemblyName:="RetargetConsumer", parseOptions:=VbNext)
            current.VerifyDiagnostics()
            Dim item = BoundProperty(current, "Item")
            Dim reducedFrom = item.GetType().GetProperty("ReducedFrom", BindingFlags.Instance Or BindingFlags.Public Or BindingFlags.NonPublic).GetValue(item)
            Assert.Contains("RetargetingPropertySymbol", reducedFrom.GetType().Name)
            Dim receiver = item.GetType().GetProperty("ReceiverType", BindingFlags.Instance Or BindingFlags.Public Or BindingFlags.NonPublic).GetValue(item)
            Dim receiverType = DirectCast(receiver, ITypeSymbol)
            Assert.Equal("Lib", receiverType.ContainingAssembly.Name)
            Assert.Equal(New Version(1, 0, 1, 0), receiverType.ContainingAssembly.Identity.Version)
            AssertBoundName(current, "At")
        End Sub

        <Fact>
        Public Sub ExtensionProperty_Families_RepeatedEmission_IsDeterministic()
            Dim source = FamilyModule(ItemProperty() & AtProperty())
            Dim options = TestOptions.ReleaseDll.WithDeterministic(True)
            Dim first = CreateCompilation(source, options:=options, parseOptions:=VbNext, assemblyName:="FamilyDeterminism")
            Dim second = CreateCompilation(source, options:=options, parseOptions:=VbNext, assemblyName:="FamilyDeterminism")
            first.VerifyDiagnostics()
            second.VerifyDiagnostics()
            Assert.Equal(first.EmitToArray().ToArray(), second.EmitToArray().ToArray())
            Dim metadataOptions = New EmitOptions(metadataOnly:=True)
            Assert.Equal(first.EmitToArray(options:=metadataOptions).ToArray(), second.EmitToArray(options:=metadataOptions).ToArray())
            Dim singleFamily = CreateCompilation(FamilyModule(ItemProperty()), options:=options, parseOptions:=VbNext, assemblyName:="FamilyDeterminism")
            Assert.Equal(singleFamily.EmitToArray().ToArray(), CreateCompilation(FamilyModule(ItemProperty()), options:=options, parseOptions:=VbNext, assemblyName:="FamilyDeterminism").EmitToArray().ToArray())
        End Sub

        <Fact>
        Public Sub ExtensionProperty_LegacyConsumer_DoesNotBindSeparatedFamilies()
            Dim producer = CreateCompilation(FamilyBox() & "
Public Module BoxExtensions
    Extension(box As Box)
" & ItemProperty() & AtProperty() & "
    End Extension
    <System.Runtime.CompilerServices.Extension>
    Public Function WordCount(value As String) As Integer
        Return value.Length
    End Function
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            producer.VerifyDiagnostics()
            For Each parseOptions In {Vb17_13, TestOptions.Regular.WithLanguageVersion(LanguageVersion.Default), TestOptions.Regular.WithLanguageVersion(LanguageVersion.Latest)}
                Dim consumer = CreateCompilation(FamilyProgram("
        Dim item = box.Item(4)
        Dim at = box.At(""ab"")
        Dim count = ""ab"".WordCount()"), references:={producer.EmitToImageReference()}, parseOptions:=parseOptions)
                Assert.Contains(consumer.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NameNotMember2)
                AssertBoundName(consumer, "WordCount")
                Assert.Equal(LanguageVersion.VisualBasic17_13, consumer.LanguageVersion)
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NonparameterizedProperty_RemainsOnReceiverGrouping()
            Dim producer = FamilyProducer("
        Public ReadOnly Property Marker As String
            Get
                Return ""M""
            End Get
        End Property
" & ItemProperty())
            AssertFamilies(producer, "Item", "<G>$8D07098A8288F079", "<M>$7F93D3209D6E48BB")
            Assert.Equal(1, ReadGroupingNames(producer.EmitToArray()).Length)
        End Sub

        Private Function PartialFamilyCompilation(firstProperties As String, secondProperties As String) As VisualBasicCompilation
            Dim compilation = CreateCompilation(FamilyBox() & "
Partial Public Module BoxExtensions
    Extension(box As Box)
" & firstProperties & "
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            compilation = compilation.AddSyntaxTrees(VisualBasicSyntaxTree.ParseText("
Partial Public Module BoxExtensions
    Extension(box As Box)
" & secondProperties & "
    End Extension
End Module
", VbNext))
            compilation.VerifyDiagnostics()
            Return compilation
        End Function

        Private Shared Function FamilyBox() As String
            Return "
Public Class Box
    Public N As Integer
    Public Tag As Integer = 7
End Class
"
        End Function

        Private Shared Function FamilyModule(properties As String) As String
            Return FamilyBox() & "
Public Module BoxExtensions
    Extension(box As Box)
" & properties & "
    End Extension
End Module
"
        End Function

        Private Shared Function FamilyProgram(statements As String) As String
            Return "
Module Program
    Sub Main()
        Dim box As New Box()
" & statements & "
    End Sub
End Module
"
        End Function

        Private Shared Function ItemProperty() As String
            Return "
        Public ReadOnly Property Item(index As Integer) As Integer
            Get
                Return index * 10
            End Get
        End Property"
        End Function

        Private Shared Function AtProperty() As String
            Return "
        Public ReadOnly Property At(key As String) As String
            Get
                Return key
            End Get
        End Property"
        End Function

        Private Shared Function FlagProperty() As String
            Return "
        Public ReadOnly Property Flag(enabled As Boolean) As String
            Get
                Return If(enabled, ""yes"", ""no"")
            End Get
        End Property"
        End Function

        Private Shared Function OptionalItemProperty() As String
            Return "
        Public ReadOnly Property Item(index As Integer, Optional column As Integer = 2) As String
            Get
                Return ""I"" & index.ToString() & "":"" & column.ToString()
            End Get
        End Property"
        End Function

        Private Shared Function ExactAtProperty() As String
            Return "
        Public ReadOnly Property At(index As Integer) As String
            Get
                Return ""A"" & index.ToString()
            End Get
        End Property"
        End Function

        Private Function FamilyProducer(properties As String) As VisualBasicCompilation
            Dim compilation = CreateCompilation(FamilyModule(properties), options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            compilation.VerifyDiagnostics()
            Return compilation
        End Function

        Private Sub VerifyFamilyVb(source As String, expected As String)
            CompileAndVerify(CreateCompilation(source, options:=TestOptions.ReleaseExe, parseOptions:=VbNext), expectedOutput:=expected).VerifyDiagnostics()
        End Sub

        Private Sub VerifyFamilyCSharp(producer As VisualBasicCompilation, statements As String, expected As String)
            VerifyNet100CSharpConsumer(FamilyCSharp(producer, statements), expected)
        End Sub

        Private Sub VerifyNet100CSharpConsumer(compilation As Microsoft.CodeAnalysis.CSharp.CSharpCompilation, expected As String)
            compilation.VerifyDiagnostics()
            If ExecutionConditionUtil.IsCoreClr Then
                CompileAndVerify(compilation, expectedOutput:=expected).VerifyDiagnostics()
                Return
            End If

            ' Desktop CLR cannot load System.Object from System.Runtime 10.0.0.0.
            ' Emission is checked here. Execution and PEVerify remain on CoreCLR.
            Assert.NotEmpty(compilation.EmitToArray())
        End Sub

        Private Function FamilyCSharp(producer As VisualBasicCompilation, statements As String) As Microsoft.CodeAnalysis.CSharp.CSharpCompilation
            Return CreateCSharpCompilation("
class Program
{
    static void Main()
    {
        var box = new Box();
" & statements & "
    }
}
", referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net100).Concat({producer.EmitToImageReference()}),
               compilationOptions:=New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.ConsoleApplication))
        End Function

        Private Structure FamilyRecord
            Public DefaultMember As String
            Public Grouping As String
            Public Marker As String
        End Structure

        Private Shared Function ReadFamilies(image As ImmutableArray(Of Byte)) As FamilyRecord()
            Dim records As New List(Of FamilyRecord)
            Using stream = New IO.MemoryStream(image.ToArray())
                Using pe = New PEReader(stream)
                    Dim reader = pe.GetMetadataReader()
                    For Each handle In reader.TypeDefinitions
                        Dim type = reader.GetTypeDefinition(handle)
                        Dim name = reader.GetString(type.Name)
                        If Not name.StartsWith("<G>$", StringComparison.Ordinal) Then
                            Continue For
                        End If

                        Dim defaultMember = ReadDefaultMember(reader, type)
                        If defaultMember Is Nothing Then
                            Continue For
                        End If

                        Dim marker = ""
                        For Each nestedHandle In type.GetNestedTypes()
                            Dim nestedName = reader.GetString(reader.GetTypeDefinition(nestedHandle).Name)
                            If nestedName.StartsWith("<M>$", StringComparison.Ordinal) Then
                                marker = nestedName
                            End If
                        Next

                        records.Add(New FamilyRecord With {.DefaultMember = defaultMember, .Grouping = name, .Marker = marker})
                    Next
                End Using
            End Using

            Return records.OrderBy(Function(record) record.DefaultMember, StringComparer.Ordinal).ToArray()
        End Function

        Private Shared Function ReadDefaultMember(reader As MetadataReader, type As TypeDefinition) As String
            For Each handle In type.GetCustomAttributes()
                Dim attribute = reader.GetCustomAttribute(handle)
                If attribute.Constructor.Kind <> HandleKind.MemberReference Then
                    Continue For
                End If

                Dim constructor = reader.GetMemberReference(CType(attribute.Constructor, MemberReferenceHandle))
                If constructor.Parent.Kind <> HandleKind.TypeReference Then
                    Continue For
                End If

                Dim parent = reader.GetTypeReference(CType(constructor.Parent, TypeReferenceHandle))
                If reader.GetString(parent.Name) <> "DefaultMemberAttribute" Then
                    Continue For
                End If

                Dim blob = reader.GetBlobReader(attribute.Value)
                blob.ReadUInt16()
                Return blob.ReadSerializedString()
            Next

            Return Nothing
        End Function

        Private Shared Function ReadGroupingNames(image As ImmutableArray(Of Byte)) As String()
            Dim names As New List(Of String)
            Using stream = New IO.MemoryStream(image.ToArray())
                Using pe = New PEReader(stream)
                    Dim reader = pe.GetMetadataReader()
                    For Each handle In reader.TypeDefinitions
                        Dim name = reader.GetString(reader.GetTypeDefinition(handle).Name)
                        If name.StartsWith("<G>$", StringComparison.Ordinal) Then
                            names.Add(name)
                        End If
                    Next
                End Using
            End Using

            names.Sort(StringComparer.Ordinal)
            Return names.ToArray()
        End Function

        Private Shared Sub AssertFamilies(producer As VisualBasicCompilation, ParamArray expected() As String)
            Dim actual = ReadFamilies(producer.EmitToArray())
            Assert.Equal(expected.Length \ 3, actual.Length)
            For index = 0 To actual.Length - 1
                Assert.Equal(expected(index * 3), actual(index).DefaultMember)
                Assert.Equal(expected(index * 3 + 1), actual(index).Grouping)
                Assert.Equal(expected(index * 3 + 2), actual(index).Marker)
            Next
        End Sub

        Private Shared Sub AssertImplementationCount(producer As VisualBasicCompilation, methodName As String, expected As Integer)
            Dim count = 0
            Using stream = New IO.MemoryStream(producer.EmitToArray().ToArray())
                Using pe = New PEReader(stream)
                    Dim reader = pe.GetMetadataReader()
                    For Each handle In reader.MethodDefinitions
                        Dim method = reader.GetMethodDefinition(handle)
                        If reader.GetString(method.Name) <> methodName Then
                            Continue For
                        End If

                        Dim typeName = reader.GetString(reader.GetTypeDefinition(method.GetDeclaringType()).Name)
                        If typeName = "BoxExtensions" Then
                            count += 1
                        End If
                    Next
                End Using
            End Using

            Assert.Equal(expected, count)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_HistoricalMixedCaseSelectsByArgument()
            Dim compilation = NamedOverloadCompilation(NamedHistoricalProgram().Replace("Module Program", NamedHistoricalSource() & "Module Program"))
            AssertNamedSelection(compilation, "box.Item(4)", SpecialType.System_Int32)
            AssertNamedSelection(compilation, "box.Item(""abc"")", SpecialType.System_String)
            AssertNamedSelection(compilation, "box.Item(""4"")", SpecialType.System_String)
            AssertNamedSelection(compilation, "box(4)", SpecialType.System_Int32)
            AssertNamedSelection(compilation, "box(""abc"")", SpecialType.System_String)
            AssertNamedSelection(compilation, "box(""4"")", SpecialType.System_String)
            Dim verifier = CompileAndVerify(compilation, expectedOutput:="40|abc|4|40|abc|4")
            Assert.DoesNotContain("ToInteger", verifier.VisualizeIL("Program.Main"), StringComparison.Ordinal)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_IdenticalCapitalizationSelectsByArgument()
            Dim compilation = NamedOverloadCompilation(FamilyModule(NamedPair("Item", "Integer", "Item", "String")) & NamedCalls())
            AssertNamedSelection(compilation, "box.Item(4)", SpecialType.System_Int32)
            AssertNamedSelection(compilation, "box.Item(""abc"")", SpecialType.System_String)
            CompileAndVerify(compilation, expectedOutput:="40|abc|4").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_ReversedDeclarationSelectsByArgument()
            Dim compilation = NamedOverloadCompilation(FamilyModule(NamedPair("ITEM", "String", "Item", "Integer")) & NamedCalls())
            AssertNamedSelection(compilation, "box.Item(4)", SpecialType.System_Int32)
            AssertNamedSelection(compilation, "box.Item(""abc"")", SpecialType.System_String)
            CompileAndVerify(compilation, expectedOutput:="40|abc|4").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_AccessCapitalizationDoesNotChangeSelection()
            Dim producer = FamilyProducer(NamedPair("Item", "Integer", "ITEM", "String"))
            For Each spelling In {"Item", "ITEM", "item", "ItEm"}
                Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box." & spelling & "(4))
        System.Console.Write(box." & spelling & "(""abc""))
    End Sub
End Module
", references:={producer.EmitToImageReference()}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
                AssertNamedSelection(consumer, "box." & spelling & "(4)", SpecialType.System_Int32)
                AssertNamedSelection(consumer, "box." & spelling & "(""abc"")", SpecialType.System_String)
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_StrictOnSelectsStringOverload()
            Dim compilation = NamedOverloadCompilation(FamilyModule(NamedPair("Item", "Integer", "ITEM", "String")) & NamedCalls(), TestOptions.ReleaseExe.WithOptionStrict(OptionStrict.On))
            compilation.VerifyDiagnostics()
            AssertNamedSelection(compilation, "box.Item(""abc"")", SpecialType.System_String)
            AssertNamedSelection(compilation, "box.Item(""4"")", SpecialType.System_String)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_StrictOffAndCustomSelectString()
            For Each strict In {OptionStrict.Off, OptionStrict.Custom}
                Dim compilation = NamedOverloadCompilation(FamilyModule(NamedPair("Item", "Integer", "ITEM", "String")) & NamedCalls(), TestOptions.ReleaseExe.WithOptionStrict(strict))
                compilation.VerifyDiagnostics()
                AssertNamedSelection(compilation, "box.Item(""abc"")", SpecialType.System_String)
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_CompareTextDoesNotChangeSelection()
            For Each compareText In {False, True}
                Dim compilation = NamedOverloadCompilation(FamilyModule(NamedPair("Item", "Integer", "ITEM", "String")) & NamedCalls(), TestOptions.ReleaseExe.WithOptionCompareText(compareText))
                AssertNamedSelection(compilation, "box.Item(""abc"")", SpecialType.System_String)
                AssertNamedSelection(compilation, "box.Item(4)", SpecialType.System_Int32)
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_StrictOnPreservesNarrowingDiagnostic()
            Dim compilation = NamedOverloadCompilation(FamilyModule(NamedPair("Item", "Integer", "At", "String")) & "
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box.Item(""abc""))
    End Sub
End Module
", TestOptions.ReleaseDll.WithOptionStrict(OptionStrict.On))
            Assert.Contains(compilation.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NarrowingConversionDisallowed2)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_ReferenceKindsSelectString()
            Dim producer = CreateCompilation(NamedHistoricalSource(), options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            producer.VerifyDiagnostics()
            Dim implementation = producer.EmitToImageReference()
            Dim metadataOnly = MetadataReference.CreateFromImage(producer.EmitToArray(options:=New EmitOptions(metadataOnly:=True)))
            Dim executable As VisualBasicCompilation = Nothing
            For Each reference In {producer.ToMetadataReference(), implementation, metadataOnly}
                Dim consumer = CreateCompilation(NamedHistoricalProgram(), references:={reference}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
                consumer.VerifyDiagnostics()
                AssertNamedSelection(consumer, "box.Item(""abc"")", SpecialType.System_String)
                AssertNamedSelection(consumer, "box.Item(""4"")", SpecialType.System_String)
                AssertNamedSelection(consumer, "box(""abc"")", SpecialType.System_String)
                If reference Is implementation Then
                    executable = consumer.WithOptions(TestOptions.ReleaseExe)
                End If
            Next

            CompileAndVerify(executable, expectedOutput:="40|abc|4|40|abc|4").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_SeparateBlocksSelectByArgument()
            Dim source = FamilyBox() & "
Public Module BoxExtensions
    Extension(box As Box)
" & NamedOne("Item", "Integer") & "
    End Extension
    Extension(box As Box)
" & NamedOne("ITEM", "String") & "
    End Extension
End Module
" & NamedCalls()
            Dim compilation = NamedOverloadCompilation(source)
            AssertNamedSelection(compilation, "box.Item(""abc"")", SpecialType.System_String)
            CompileAndVerify(compilation, expectedOutput:="40|abc|4").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_PartialModulesSelectByArgument()
            Dim producer = PartialFamilyCompilation(NamedOne("Item", "Integer"), NamedOne("ITEM", "String"))
            Dim consumer = CreateCompilation(NamedCalls(), references:={producer.ToMetadataReference()}, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            AssertNamedSelection(consumer, "box.Item(""4"")", SpecialType.System_String)
            CompileAndVerify(consumer, expectedOutput:="40|abc|4").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_SeparateModulesSelectByArgument()
            Dim source = FamilyBox() & "
Public Module FirstExtensions
    Extension(box As Box)
" & NamedOne("Item", "Integer") & "
    End Extension
End Module
Public Module SecondExtensions
    Extension(box As Box)
" & NamedOne("ITEM", "String") & "
    End Extension
End Module
" & NamedCalls()
            Dim compilation = NamedOverloadCompilation(source)
            AssertNamedSelection(compilation, "box.Item(""abc"")", SpecialType.System_String)
            Dim reversed = NamedOverloadCompilation(FamilyBox() & "
Public Module SecondExtensions
    Extension(box As Box)
" & NamedOne("ITEM", "String") & "
    End Extension
End Module
Public Module FirstExtensions
    Extension(box As Box)
" & NamedOne("Item", "Integer") & "
    End Extension
End Module
" & NamedCalls())
            AssertNamedSelection(reversed, "box.Item(4)", SpecialType.System_Int32)
            AssertNamedSelection(reversed, "box.Item(""abc"")", SpecialType.System_String)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_ArgumentCountSelectsApplicableOverload()
            Dim properties = "
        Public ReadOnly Property Item(index As Integer) As Integer
            Get
                Return index * 10
            End Get
        End Property
        Public ReadOnly Property Item(index As Integer, column As Integer) As Integer
            Get
                Return index * 100 + column
            End Get
        End Property"
            Dim compilation = NamedOverloadCompilation(FamilyModule(properties) & "
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box.Item(4))
        System.Console.Write(""|"")
        System.Console.Write(box.Item(4, 3))
        System.Console.Write(""|"")
        System.Console.Write(box(4, 3))
    End Sub
End Module
")
            Assert.Equal(1, BoundCall(compilation, "box.Item(4)").Parameters.Length)
            Assert.Equal(2, BoundCall(compilation, "box.Item(4, 3)").Parameters.Length)
            CompileAndVerify(compilation, expectedOutput:="40|403|403").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_OptionalBetterCandidateSelectsExact()
            Dim properties = "
        Public ReadOnly Property Item(index As Integer, Optional column As Integer = 2) As String
            Get
                Return ""I"" & index.ToString() & "":"" & column.ToString()
            End Get
        End Property
        Public ReadOnly Property Item(index As Integer) As String
            Get
                Return ""E"" & index.ToString()
            End Get
        End Property"
            Dim compilation = NamedOverloadCompilation(FamilyModule(properties) & "
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box.Item(4))
        System.Console.Write(box.Item(4, 9))
        System.Console.Write(box.Item(column:=3, index:=4))
    End Sub
End Module
")
            Assert.Equal(1, BoundCall(compilation, "box.Item(4)").Parameters.Length)
            CompileAndVerify(compilation, expectedOutput:="E4I4:9I4:3").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_SingleOptionalStillOmitsDefault()
            Dim compilation = NamedOverloadCompilation(FamilyModule(OptionalItemProperty()) & "
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box.Item(4))
        System.Console.Write(box.Item(4, 9))
    End Sub
End Module
")
            CompileAndVerify(compilation, expectedOutput:="I4:2I4:9").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_ParamArrayDefersToFixedArity()
            Dim properties = "
        Public ReadOnly Property Item(ParamArray values As Integer()) As String
            Get
                Return ""P"" & values.Length.ToString()
            End Get
        End Property
        Public ReadOnly Property Item(index As Integer) As String
            Get
                Return ""F"" & index.ToString()
            End Get
        End Property"
            Dim compilation = NamedOverloadCompilation(FamilyModule(properties) & "
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box.Item(4))
        System.Console.Write(box.Item(1, 2, 3))
        System.Console.Write(box.Item(New Integer() {8, 9}))
    End Sub
End Module
")
            Assert.Equal(SpecialType.System_Int32, BoundCall(compilation, "box.Item(4)").Parameters.Single().Type.SpecialType)
            CompileAndVerify(compilation, expectedOutput:="F4P3P2").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_ReadWriteSetterSelectsStringIndex()
            Dim compilation = NamedOverloadCompilation(NamedMutableProperties(setterOnly:=False) & "
Module Program
    Sub Main()
        Dim box As New Box()
        box.Item(""abc"") = ""zz""
        System.Console.Write(box.Last)
        box.Item(4) = 3
        System.Console.Write(box.Last)
    End Sub
End Module
")
            Dim stringSetter = AssignedProperty(compilation, "box.Item(""abc"")")
            Assert.Equal(SpecialType.System_String, stringSetter.Parameters.Single().Type.SpecialType)
            Assert.Equal("text", stringSetter.SetMethod.Parameters.Last().Name)
            CompileAndVerify(compilation, expectedOutput:="SzzI3").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_WriteOnlySetterSelectsStringIndex()
            Dim compilation = NamedOverloadCompilation(NamedMutableProperties(setterOnly:=True) & "
Module Program
    Sub Main()
        Dim box As New Box()
        box.ITEM(""abc"") = ""zz""
        System.Console.Write(box.Last)
    End Sub
End Module
")
            Dim setter = AssignedProperty(compilation, "box.ITEM(""abc"")")
            Assert.Null(setter.GetMethod)
            Assert.Equal(SpecialType.System_String, setter.Parameters.Single().Type.SpecialType)
            Assert.Equal("text", setter.SetMethod.Parameters.Last().Name)
            CompileAndVerify(compilation, expectedOutput:="Szz").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_DefaultSetterSelectsStringIndex()
            Dim compilation = NamedOverloadCompilation(NamedMutableProperties(setterOnly:=False) & "
Module Program
    Sub Main()
        Dim box As New Box()
        box(""abc"") = ""yy""
        System.Console.Write(box.Last)
        box(4) = 8
        System.Console.Write(box.Last)
    End Sub
End Module
")
            Dim stringSetter = AssignedProperty(compilation, "box(""abc"")")
            Assert.Equal(SpecialType.System_String, stringSetter.Parameters.Single().Type.SpecialType)
            CompileAndVerify(compilation, expectedOutput:="SyyI8").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_EquivalentSignaturesAreAmbiguous()
            Dim source = FamilyBox() & "
Public Module FirstExtensions
    Extension(box As Box)
        Public ReadOnly Property Item(index As Integer) As String
            Get
                Return ""A""
            End Get
        End Property
    End Extension
End Module
Public Module SecondExtensions
    Extension(box As Box)
        Public ReadOnly Property ITEM(index As Integer) As String
            Get
                Return ""B""
            End Get
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        Dim value = box.Item(1)
    End Sub
End Module
"
            Dim forward = NamedOverloadCompilation(source, TestOptions.ReleaseDll)
            Dim reversed = NamedOverloadCompilation(FamilyBox() & "
Public Module SecondExtensions
    Extension(box As Box)
        Public ReadOnly Property ITEM(index As Integer) As String
            Get
                Return ""B""
            End Get
        End Property
    End Extension
End Module
Public Module FirstExtensions
    Extension(box As Box)
        Public ReadOnly Property Item(index As Integer) As String
            Get
                Return ""A""
            End Get
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        Dim value = box.Item(1)
    End Sub
End Module
", TestOptions.ReleaseDll)
            Assert.Contains(forward.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NoMostSpecificOverload2)
            Assert.Contains(reversed.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NoMostSpecificOverload2)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_OrdinaryMethodsSelectByArgument()
            For Each parseOptions In {VbNext, Vb17_13}
                Dim compilation = CreateCompilation("
Public Class Box
End Class
Public Class Holder
    Public Function Item(index As Integer) As Integer
        Return index * 10
    End Function
    Public Function ITEM(key As String) As String
        Return key
    End Function
End Class
Module Program
    Sub Main()
        Dim box As New Holder()
        System.Console.Write(box.Item(4))
        System.Console.Write(box.Item(""abc""))
        System.Console.Write(box.Item(""4""))
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=parseOptions)
                Assert.Equal(SpecialType.System_String, BoundMethod(compilation, "box.Item(""abc"")").Parameters.Single().Type.SpecialType)
                CompileAndVerify(compilation, expectedOutput:="40abc4").VerifyDiagnostics()
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_OrdinaryPropertiesSelectByArgument()
            Dim compilation = CreateCompilation(NamedOrdinaryProperties(isDefault:=False) & "
Module Program
    Sub Main()
        Dim box As New Holder()
        System.Console.Write(box.Item(""abc""))
        System.Console.Write(box.ITEM(4))
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=Vb17_13)
            Assert.Equal(SpecialType.System_String, BoundCall(compilation, "box.Item(""abc"")").Parameters.Single().Type.SpecialType)
            CompileAndVerify(compilation, expectedOutput:="abc40").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_OrdinaryDefaultPropertiesSelectByArgument()
            For Each parseOptions In {VbNext, Vb17_13}
                Dim compilation = CreateCompilation(NamedOrdinaryProperties(isDefault:=True) & "
Module Program
    Sub Main()
        Dim box As New Holder()
        System.Console.Write(box.Item(""abc""))
        System.Console.Write(box(""4""))
        System.Console.Write(box(4))
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=parseOptions)
                Assert.Equal(SpecialType.System_String, BoundCall(compilation, "box.Item(""abc"")").Parameters.Single().Type.SpecialType)
                Assert.Equal(SpecialType.System_String, BoundCall(compilation, "box(""4"")").Parameters.Single().Type.SpecialType)
                CompileAndVerify(compilation, expectedOutput:="abc440").VerifyDiagnostics()
            Next
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_OrdinaryExtensionMethodsSelectByArgument()
            Dim compilation = CreateCompilation("
Imports System.Runtime.CompilerServices
Public Class Box
End Class
Public Module Extensions
    <Extension>
    Public Function Item(box As Box, index As Integer) As Integer
        Return index * 10
    End Function
    <Extension>
    Public Function ITEM(box As Box, key As String) As String
        Return key
    End Function
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box.Item(""abc""))
        System.Console.Write(box.Item(4))
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=Vb17_13)
            Assert.Equal(SpecialType.System_String, BoundMethod(compilation, "box.Item(""abc"")").Parameters.Single().Type.SpecialType)
            CompileAndVerify(compilation, expectedOutput:="abc40").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_InstancePropertyHidesExtension()
            Dim compilation = NamedOverloadCompilation("
Public Class Box
    Public ReadOnly Property Item(index As Integer) As Integer
        Get
            Return index
        End Get
    End Property
End Class
Public Module BoxExtensions
    Extension(box As Box)
" & NamedOne("ITEM", "String") & "
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box.Item(""abc""))
    End Sub
End Module
", TestOptions.ReleaseDll.WithOptionStrict(OptionStrict.Off))
            Dim [property] = BoundCall(compilation, "box.Item(""abc"")")
            Assert.Equal("Box", [property].ContainingType.Name)
            Assert.Equal(SpecialType.System_Int32, [property].Parameters.Single().Type.SpecialType)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_MissingImportsIsRejected()
            Dim producer = CreateCompilation(NamedHistoricalSource(), options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim consumer = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box.Item(""abc""))
    End Sub
End Module
", references:={producer.EmitToImageReference()}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Assert.Contains(consumer.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NameNotMember2)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_UnauthorizedFriendIsRejected()
            Dim producer = CreateCompilation("
<Assembly: System.Runtime.CompilerServices.InternalsVisibleTo(""FriendConsumer"")>
" & FamilyBox() & "
Public Module BoxExtensions
    Extension(box As Box)
        Friend ReadOnly Property Item(index As Integer) As Integer
            Get
                Return index * 10
            End Get
        End Property
        Friend ReadOnly Property ITEM(key As String) As String
            Get
                Return key
            End Get
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            producer.VerifyDiagnostics()
            Dim consumer = CreateCompilation(NamedCalls(), references:={producer.EmitToImageReference()}, assemblyName:="OtherConsumer", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Assert.Contains(consumer.GetDiagnostics(), Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_InternalsVisibleToSelectsStringIndex()
            Dim producer = CreateCompilation("
<Assembly: System.Runtime.CompilerServices.InternalsVisibleTo(""FriendConsumer"")>
" & FamilyBox() & "
Public Module BoxExtensions
    Extension(box As Box)
        Friend ReadOnly Property Item(index As Integer) As Integer
            Get
                Return index * 10
            End Get
        End Property
        Friend ReadOnly Property ITEM(key As String) As String
            Get
                Return key
            End Get
        End Property
    End Extension
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim consumer = CreateCompilation(NamedCalls(), references:={producer.EmitToImageReference()}, assemblyName:="FriendConsumer", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            AssertNamedSelection(consumer, "box.Item(""abc"")", SpecialType.System_String)
            CompileAndVerify(consumer, expectedOutput:="40|abc|4").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_NonparameterizedPropertyStillBinds()
            Dim compilation = NamedOverloadCompilation("
Public Module TextExtensions
    Extension(source As String)
        Public ReadOnly Property WordCount As Integer
            Get
                Return source.Length
            End Get
        End Property
        Public Property Text As String
            Get
                Return source
            End Get
            Set(replacement As String)
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        System.Console.Write(""hi"".WordCount)
        System.Console.Write(""ab"".Text)
    End Sub
End Module
")
            CompileAndVerify(compilation, expectedOutput:="2ab").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_MixedModulePreservesEachMember()
            Dim compilation = NamedOverloadCompilation(FamilyBox() & "
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Marker As String
            Get
                Return ""M""
            End Get
        End Property
" & NamedPair("Item", "Integer", "ITEM", "String") & "
    End Extension
    <System.Runtime.CompilerServices.Extension>
    Public Function Word(box As Box) As String
        Return ""W""
    End Function
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box.Marker)
        System.Console.Write(box.Word())
        System.Console.Write(box.Item(4))
        System.Console.Write(box.Item(""abc""))
    End Sub
End Module
")
            AssertNamedSelection(compilation, "box.Item(""abc"")", SpecialType.System_String)
            CompileAndVerify(compilation, expectedOutput:="MW40abc").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_NamedOverload_LegacyVersionsRejectExtensionProperties()
            Dim producer = FamilyProducer(NamedPair("Item", "Integer", "ITEM", "String"))
            For Each parseOptions In {Vb17_13, TestOptions.Regular.WithLanguageVersion(LanguageVersion.Default), TestOptions.Regular.WithLanguageVersion(LanguageVersion.Latest)}
                Dim consumer = CreateCompilation(NamedCalls(), references:={producer.EmitToImageReference()}, options:=TestOptions.ReleaseDll, parseOptions:=parseOptions)
                Assert.Equal(LanguageVersion.VisualBasic17_13, consumer.LanguageVersion)
                Assert.Contains(consumer.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NameNotMember2)
            Next
        End Sub

        Private Function NamedOverloadCompilation(source As String, Optional options As VisualBasicCompilationOptions = Nothing) As VisualBasicCompilation
            Dim compilation = CreateCompilation(source, options:=If(options, TestOptions.ReleaseExe), parseOptions:=VbNext)
            Return compilation
        End Function

        Private Shared Function NamedHistoricalSource() As String
            Return "
Public Class Box
    Public N As Integer
    Public Tag As Integer = 7
End Class
Namespace Demo
Public Module CaseExtensions
    Extension(box As Box)
        Public ReadOnly Property Item(index As Integer) As Integer
            Get
                Return index * 10
            End Get
        End Property
        Public ReadOnly Property ITEM(key As String) As String
            Get
                Return key
            End Get
        End Property
    End Extension
End Module
End Namespace
"
        End Function

        Private Shared Function NamedHistoricalProgram() As String
            Return "
Imports Demo
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box.Item(4))
        System.Console.Write(""|"")
        System.Console.Write(box.Item(""abc""))
        System.Console.Write(""|"")
        System.Console.Write(box.Item(""4""))
        System.Console.Write(""|"")
        System.Console.Write(box(4))
        System.Console.Write(""|"")
        System.Console.Write(box(""abc""))
        System.Console.Write(""|"")
        System.Console.Write(box(""4""))
    End Sub
End Module
"
        End Function

        <Fact>
        Public Sub ExtensionProperty_NestedBinder_SelectsApplicableProperty()
            Dim selected = CreateCompilation(NestedBinderSource(
                nearProperty:="Public ReadOnly Property Item(key As String) As String" & vbCrLf &
                    "            Get" & vbCrLf &
                    "                Return ""near""",
                farProperty:="Public ReadOnly Property Item(index As Integer) As String" & vbCrLf &
                    "            Get" & vbCrLf &
                    "                Return ""far""",
                nearMethod:="Public Function Describe(box As Box, key As String) As String" & vbCrLf &
                    "        Return ""near-method""",
                farMethod:="Public Function Describe(box As Box, index As Integer) As String" & vbCrLf &
                    "        Return ""far-method""",
                body:="
                System.Console.Write(box.Item(4))
                System.Console.Write(box.Item(""ab""))
                System.Console.Write(box(4))
                System.Console.Write(box(""ab""))
                System.Console.Write(box.Describe(4))
                System.Console.Write(box.Describe(""ab""))"), options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(selected, expectedOutput:="farnearfarnearfar-methodnear-method").VerifyDiagnostics()

            Dim reversed = CreateCompilation(NestedBinderSource(
                nearProperty:="Public ReadOnly Property Item(index As Integer) As String" & vbCrLf &
                    "            Get" & vbCrLf &
                    "                Return ""near""",
                farProperty:="Public ReadOnly Property Item(key As String) As String" & vbCrLf &
                    "            Get" & vbCrLf &
                    "                Return ""far""",
                nearMethod:="Public Function Describe(box As Box, index As Integer) As String" & vbCrLf &
                    "        Return ""near-method""",
                farMethod:="Public Function Describe(box As Box, key As String) As String" & vbCrLf &
                    "        Return ""far-method""",
                body:="
                System.Console.Write(box.Item(4))
                System.Console.Write(box.Item(""ab""))
                System.Console.Write(box(4))
                System.Console.Write(box(""ab""))"), options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(reversed, expectedOutput:="nearfarnearfar").VerifyDiagnostics()

            Dim better = CreateCompilation(NestedBinderSource(
                nearProperty:="Public ReadOnly Property Item(amount As Long) As String" & vbCrLf &
                    "            Get" & vbCrLf &
                    "                Return ""near-long""",
                farProperty:="Public ReadOnly Property Item(index As Integer) As String" & vbCrLf &
                    "            Get" & vbCrLf &
                    "                Return ""far-int""",
                nearMethod:="Public Function Describe(box As Box, amount As Long) As String" & vbCrLf &
                    "        Return ""near-method""",
                farMethod:="Public Function Describe(box As Box, index As Integer) As String" & vbCrLf &
                    "        Return ""far-method""",
                body:="
                System.Console.Write(box.Item(1))
                System.Console.Write(box.Describe(1))"), options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(better, expectedOutput:="far-intfar-method").VerifyDiagnostics()

            Dim ambiguous = CreateCompilation(NestedBinderSource(
                nearProperty:="Public ReadOnly Property Item(index As Integer) As String" & vbCrLf &
                    "            Get" & vbCrLf &
                    "                Return ""near""",
                farProperty:="Public ReadOnly Property Item(index As Integer) As String" & vbCrLf &
                    "            Get" & vbCrLf &
                    "                Return ""far""",
                nearMethod:="Public Function Describe(box As Box, index As Integer) As String" & vbCrLf &
                    "        Return ""near-method""",
                farMethod:="Public Function Describe(box As Box, index As Integer) As String" & vbCrLf &
                    "        Return ""far-method""",
                body:="
                Dim value = box.Item(1)
                System.Console.Write(box.Describe(1))"), options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Assert.Contains(ambiguous.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NoMostSpecificOverload2)
            Dim invocation = ambiguous.SyntaxTrees.Single().GetRoot().DescendantNodes().OfType(Of Syntax.InvocationExpressionSyntax)().First(Function(node) node.ToString() = "box.Describe(1)")
            Dim method = DirectCast(ambiguous.GetSemanticModel(ambiguous.SyntaxTrees.Single()).GetSymbolInfo(invocation).Symbol, IMethodSymbol)
            Assert.Equal("NearExtensions", method.ContainingType.Name)

            Dim markers = CreateCompilation("
Namespace Outer
    Public Module FarExtensions
        Extension(source As String)
            Public ReadOnly Property Marker As String
                Get
                    Return ""far""
                End Get
            End Property
        End Extension
    End Module
    Namespace Inner
        Public Module NearExtensions
            Extension(source As String)
                Public ReadOnly Property Marker As String
                    Get
                        Return ""near""
                    End Get
                End Property
            End Extension
        End Module
        Module Program
            Sub Main()
                Dim value = ""ab"".Marker
            End Sub
        End Module
    End Namespace
End Namespace
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Assert.Contains(markers.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NoMostSpecificOverload2)

            Dim hidden = CreateCompilation("
Namespace Outer
    Public Class Box
    End Class
    Public Module FarExtensions
        Extension(box As Box)
            Public ReadOnly Property Item(index As Integer) As String
                Get
                    Return ""far""
                End Get
            End Property
        End Extension
    End Module
End Namespace
Module Program
    Sub Main()
        Dim box As New Outer.Box()
        Dim value = box.Item(4)
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Assert.Contains(hidden.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NameNotMember2)

            Dim instance = CreateCompilation("
Public Class Box
    Public ReadOnly Default Property Item(index As Integer) As String
        Get
            Return ""instance""
        End Get
    End Property
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public ReadOnly Property Item(index As Integer) As String
            Get
                Return ""extension""
            End Get
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box.Item(4))
        System.Console.Write(box(4))
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(instance, expectedOutput:="instanceinstance").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_FriendOverload_SameAssemblySelectsByArgument()
            Dim forward = FriendOverloadCompilation(stringFirst:=False)
            CompileAndVerify(forward, expectedOutput:="40abSI4=9SSab=z40ab").VerifyDiagnostics()
            Dim reversed = FriendOverloadCompilation(stringFirst:=True)
            CompileAndVerify(reversed, expectedOutput:="40abSI4=9SSab=z40ab").VerifyDiagnostics()

            Dim producer = CreateCompilation(FriendOverloadSource(stringFirst:=False), options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim external = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        Dim value = box.Item(4)
    End Sub
End Module
", references:={producer.EmitToImageReference()}, assemblyName:="OtherConsumer", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Assert.Contains(external.GetDiagnostics(), Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_WriteOnlyDefault_AssignsSelectedOverload()
            Dim compilation = CreateCompilation(WriteOnlyDefaultSource(stringFirst:=False), options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(compilation, expectedOutput:="RI4=d;RSab=e;RI4=n;RSab=m;").VerifyDiagnostics()
            CompileAndVerify(CreateCompilation(WriteOnlyDefaultSource(stringFirst:=True), options:=TestOptions.ReleaseExe, parseOptions:=VbNext), expectedOutput:="RI4=d;RSab=e;RI4=n;RSab=m;").VerifyDiagnostics()

            Dim reading = CreateCompilation("
Public Class Box
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public WriteOnly Property Item(index As Integer) As String
            Set(value As String)
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        Dim value = box(1)
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Assert.Contains(reading.GetDiagnostics(), Function(diagnostic) diagnostic.Code = ERRID.ERR_NoGetProperty1)
        End Sub

        <Fact>
        Public Sub ExtensionProperty_MixedModule_PreservesFlagsAndForms()
            Dim compilation = CreateCompilation("
Public Class Box
    Public Last As String
End Class
Public Module OrdinaryOnly
    Public Function OrdinaryMethod() As Integer
        Return 1
    End Function
    Public ReadOnly Property OrdinaryProperty As String
        Get
            Return ""P""
        End Get
    End Property
End Module
Public Module MethodsOnly
    <System.Runtime.CompilerServices.Extension>
    Public Function Count(box As Box) As String
        Return ""W""
    End Function
End Module
Public Module Mixed
    Public Function OrdinaryMethod() As Integer
        Return 2
    End Function
    Public ReadOnly Property OrdinaryProperty As String
        Get
            Return ""Q""
        End Get
    End Property
    <System.Runtime.CompilerServices.Extension>
    Public Function Word(box As Box) As String
        Return ""T""
    End Function
    <System.Runtime.CompilerServices.Extension>
    Public Function Tail(box As Box, Optional count As Integer = 3) As Integer
        Return count
    End Function
    <System.Runtime.CompilerServices.Extension>
    Public Function Parts(box As Box, ParamArray values() As String) As Integer
        Return values.Length
    End Function
    Extension(box As Box)
        Public Shared Function Tag() As String
            Return ""G""
        End Function
        Public ReadOnly Property Marker As String
            Get
                Return ""M""
            End Get
        End Property
        Public ReadOnly Property Item(index As Integer) As Integer
            Get
                Return index
            End Get
        End Property
        Public ReadOnly Property At(key As String) As String
            Get
                Return key
            End Get
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(OrdinaryOnly.OrdinaryMethod())
        System.Console.Write(OrdinaryOnly.OrdinaryProperty)
        System.Console.Write(Mixed.OrdinaryMethod())
        System.Console.Write(Mixed.OrdinaryProperty)
        System.Console.Write(box.Word())
        System.Console.Write(Mixed.Tag())
        System.Console.Write(box.Marker)
        System.Console.Write(box.Item(4))
        System.Console.Write(box.At(""ab""))
        System.Console.Write(box(4))
        System.Console.Write(box(""ab""))
        System.Console.Write(box.Tail())
        System.Console.Write(box.Parts(""a"", ""b""))
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
            CompileAndVerify(compilation, expectedOutput:="1P2QTGM4ab4ab32").VerifyDiagnostics()
            Dim image = compilation.EmitToArray()
            AssertModuleFlags(image, "OrdinaryOnly", abstractModule:=False)
            AssertModuleFlags(image, "MethodsOnly", abstractModule:=False)
            AssertModuleFlags(image, "Mixed", abstractModule:=True)
            Assert.True(ReadGroupingNames(image).Any(Function(name) name.StartsWith("<G>$", StringComparison.Ordinal)))
            Assert.Contains("<M>$", ReadMarkerNames(image))

            Dim legacy = CreateCompilation("
Imports System.Runtime.CompilerServices
Public Module OrdinaryOnly
    Public Function OrdinaryMethod() As Integer
        Return 1
    End Function
    <Extension>
    Public Function Word(value As String) As Integer
        Return value.Length
    End Function
End Module
Module Program
    Sub Main()
        System.Console.Write(OrdinaryOnly.OrdinaryMethod())
        System.Console.Write(""ab"".Word())
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=Vb17_13)
            CompileAndVerify(legacy, expectedOutput:="12").VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub ExtensionProperty_ReturnTypeAttribute_StaysOnGetterReturn()
            Dim producer = CreateCompilation("
Imports System
<AttributeUsage(AttributeTargets.ReturnValue, AllowMultiple:=False)>
Public Class ReturnNoteAttribute
    Inherits Attribute
    Public Sub New(text As String)
    End Sub
    Public Property Extra As Integer
End Class
<AttributeUsage(AttributeTargets.Property)>
Public Class NoteAttribute
    Inherits Attribute
    Public Sub New(text As String)
    End Sub
End Class
<AttributeUsage(AttributeTargets.Method)>
Public Class AccessorNoteAttribute
    Inherits Attribute
    Public Sub New(text As String)
    End Sub
End Class
Public Class Box
    <Note(""ordinary-property"")>
    Public ReadOnly Property Ordinary As <ReturnNote(""ordinary"", Extra:=2)> String
        <AccessorNote(""ordinary-read"")>
        Get
            Return ""o""
        End Get
    End Property
End Class
Public Module BoxExtensions
    Extension(box As Box)
        <Note(""kept"")>
        Public Property Item(index As Integer) As <ReturnNote(""item"", Extra:=3)> String
            <AccessorNote(""read"")>
            Get
                Return ""v""
            End Get
            <AccessorNote(""write"")>
            Set(value As String)
            End Set
        End Property
    End Extension
End Module
Module Program
    Sub Main()
        Dim box As New Box()
        Dim ordinary = box.Ordinary
        Dim named = box.Item(1)
    End Sub
End Module
", options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            producer.VerifyDiagnostics()
            Dim reduced = BoundProperty(producer, "Item")
            AssertReturnNote(reduced.GetMethod.GetReturnTypeAttributes(), "item", 3)
            AssertReturnNote(reduced.GetMethod.ReducedFrom.GetReturnTypeAttributes(), "item", 3)
            Assert.DoesNotContain(reduced.GetAttributes(), Function(attribute) attribute.AttributeClass.Name = "ReturnNoteAttribute")
            Assert.Equal("kept", reduced.GetAttributes().Single(Function(attribute) attribute.AttributeClass.Name = "NoteAttribute").ConstructorArguments(0).Value)
            Assert.Empty(reduced.SetMethod.GetReturnTypeAttributes())
            Assert.Equal("write", reduced.SetMethod.GetAttributes().Single(Function(attribute) attribute.AttributeClass.Name = "AccessorNoteAttribute").ConstructorArguments(0).Value)
            Assert.Equal("read", reduced.GetMethod.GetAttributes().Single(Function(attribute) attribute.AttributeClass.Name = "AccessorNoteAttribute").ConstructorArguments(0).Value)
            Dim ordinary = BoundProperty(producer, "Ordinary")
            AssertReturnNote(ordinary.GetMethod.GetReturnTypeAttributes(), "ordinary", 2)
            Assert.DoesNotContain(ordinary.GetAttributes(), Function(attribute) attribute.AttributeClass.Name = "ReturnNoteAttribute")

            Dim emitted = producer.EmitToArray()
            Assert.Equal("ReturnNoteAttribute", ReturnParameterAttributeNames(emitted, "get_Item", grouping:=False))
            Assert.Equal("ReturnNoteAttribute", ReturnParameterAttributeNames(emitted, "get_Item", grouping:=True))
            Assert.Equal("", ReturnParameterAttributeNames(emitted, "set_Item", grouping:=False))
            Assert.Equal("", ReturnParameterAttributeNames(emitted, "set_Item", grouping:=True))
            Assert.Equal(0, AttributeCount(MemberAttributeNames(emitted, "Item", grouping:=True, isProperty:=True), "ReturnNoteAttribute"))
            Assert.Equal(0, AttributeCount(MemberAttributeNames(emitted, "<Extension>$", grouping:=False, isProperty:=False), "ReturnNoteAttribute"))
            Assert.Contains("NoteAttribute", MemberAttributeNames(emitted, "Item", grouping:=True, isProperty:=True))
            Assert.Contains("AccessorNoteAttribute", MemberAttributeNames(emitted, "get_Item", grouping:=True, isProperty:=False))
            Assert.Contains("AccessorNoteAttribute", MemberAttributeNames(emitted, "set_Item", grouping:=True, isProperty:=False))

            Dim metadataOnly = CreateCompilation("
Module Program
    Sub Main()
        Dim box As New Box()
        Dim named = box.Item(1)
        Dim ordinary = box.Ordinary
    End Sub
End Module
", references:={MetadataReference.CreateFromImage(producer.EmitToArray(options:=New EmitOptions(metadataOnly:=True)))}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            metadataOnly.VerifyDiagnostics()
            AssertReturnNote(BoundProperty(metadataOnly, "Item").GetMethod.GetReturnTypeAttributes(), "item", 3)
            AssertReturnNote(BoundProperty(metadataOnly, "Ordinary").GetMethod.GetReturnTypeAttributes(), "ordinary", 2)
            Assert.Empty(BoundProperty(metadataOnly, "Item").SetMethod.GetReturnTypeAttributes())

            Dim csharp = CreateCSharpCompilation("
class Program
{
    static void Main()
    {
        var box = new Box();
        var named = box[1];
        var ordinary = box.Ordinary;
    }
}
", referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net100).Concat({producer.EmitToImageReference()}),
               compilationOptions:=New Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            csharp.VerifyDiagnostics()
            Dim tree = csharp.SyntaxTrees.Single()
            Dim model = csharp.GetSemanticModel(tree)
            Dim indexed = tree.GetRoot().DescendantNodes().OfType(Of Microsoft.CodeAnalysis.CSharp.Syntax.ElementAccessExpressionSyntax)().Single()
            AssertReturnNote(DirectCast(model.GetSymbolInfo(indexed).Symbol, IPropertySymbol).GetMethod.GetReturnTypeAttributes(), "item", 3)
            Dim ordinaryAccess = tree.GetRoot().DescendantNodes().OfType(Of Microsoft.CodeAnalysis.CSharp.Syntax.MemberAccessExpressionSyntax)().Single(Function(access) access.Name.Identifier.ValueText = "Ordinary")
            AssertReturnNote(DirectCast(model.GetSymbolInfo(ordinaryAccess).Symbol, IPropertySymbol).GetMethod.GetReturnTypeAttributes(), "ordinary", 2)
        End Sub

        Private Shared Function NestedBinderSource(nearProperty As String, farProperty As String, nearMethod As String, farMethod As String, body As String) As String
            Return "
Namespace Outer
    Public Class Box
    End Class
    Public Module FarExtensions
        Extension(box As Box)
            " & farProperty & "
            End Get
            End Property
        End Extension
        <System.Runtime.CompilerServices.Extension>
        " & farMethod & "
        End Function
    End Module
    Namespace Inner
        Public Module NearExtensions
            Extension(box As Box)
                " & nearProperty & "
            End Get
            End Property
            End Extension
            <System.Runtime.CompilerServices.Extension>
            " & nearMethod & "
        End Function
        End Module
        Module Program
            Sub Main()
                Dim box As New Box()
                " & body & "
            End Sub
        End Module
    End Namespace
End Namespace
"
        End Function

        Private Shared Function FriendOverloadCompilation(stringFirst As Boolean) As VisualBasicCompilation
            Return CreateCompilation(FriendOverloadSource(stringFirst) & "
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box.Item(4))
        System.Console.Write(box.Item(""ab""))
        box.Item(4) = 9
        System.Console.Write(box.Last)
        box.Item(""ab"") = ""z""
        System.Console.Write(box.Last)
        System.Console.Write(box(4))
        System.Console.Write(box(""ab""))
    End Sub
End Module
", options:=TestOptions.ReleaseExe, parseOptions:=VbNext)
        End Function

        Private Shared Function FriendOverloadSource(stringFirst As Boolean) As String
            Dim integerProperty = "
        Friend Property Item(index As Integer) As Integer
            Get
                box.Last = ""GI"" & index.ToString()
                Return index * 10
            End Get
            Set(value As Integer)
                box.Last = ""SI"" & index.ToString() & ""="" & value.ToString()
            End Set
        End Property
"
            Dim stringProperty = "
        Friend Property ITEM(key As String) As String
            Get
                box.Last = ""GS"" & key
                Return key
            End Get
            Set(value As String)
                box.Last = ""SS"" & key & ""="" & value
            End Set
        End Property
"
            Return "
Public Class Box
    Public Last As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
" & If(stringFirst, stringProperty & integerProperty, integerProperty & stringProperty) & "
    End Extension
End Module
"
        End Function

        Private Shared Function WriteOnlyDefaultSource(stringFirst As Boolean) As String
            Dim integerProperty = "
        Public WriteOnly Property Item(index As Integer) As String
            Set(value As String)
                Box.Log &= ""I"" & index.ToString() & ""="" & value & "";""
            End Set
        End Property
"
            Dim stringProperty = "
        Public WriteOnly Property ITEM(key As String) As String
            Set(value As String)
                Box.Log &= ""S"" & key & ""="" & value & "";""
            End Set
        End Property
"
            Return "
Public Class Box
    Public Shared Log As String = """"
    Public Shared Function Make() As Box
        Log &= ""R""
        Return New Box()
    End Function
End Class
Public Module BoxExtensions
    Extension(box As Box)
" & If(stringFirst, stringProperty & integerProperty, integerProperty & stringProperty) & "
    End Extension
End Module
Module Program
    Sub Main()
        Box.Make()(4) = ""d""
        Box.Make()(""ab"") = ""e""
        Box.Make().Item(4) = ""n""
        Box.Make().Item(""ab"") = ""m""
        System.Console.Write(Box.Log)
    End Sub
End Module
"
        End Function

        Private Shared Sub AssertModuleFlags(image As ImmutableArray(Of Byte), moduleName As String, abstractModule As Boolean)
            Using stream = New IO.MemoryStream(image.ToArray())
                Using reader = New PEReader(stream)
                    Dim metadata = reader.GetMetadataReader()
                    For Each handle In metadata.TypeDefinitions
                        Dim type = metadata.GetTypeDefinition(handle)
                        If metadata.GetString(type.Name) <> moduleName Then
                            Continue For
                        End If

                        Assert.Equal(abstractModule, (type.Attributes And TypeAttributes.Abstract) <> 0)
                        Assert.Equal(TypeAttributes.Sealed, type.Attributes And TypeAttributes.Sealed)
                        Return
                    Next
                End Using
            End Using

            Assert.Fail(moduleName & " was not emitted.")
        End Sub

        Private Shared Function ReadMarkerNames(image As ImmutableArray(Of Byte)) As String
            Dim names As New List(Of String)
            Using stream = New IO.MemoryStream(image.ToArray())
                Using reader = New PEReader(stream)
                    Dim metadata = reader.GetMetadataReader()
                    For Each handle In metadata.TypeDefinitions
                        Dim name = metadata.GetString(metadata.GetTypeDefinition(handle).Name)
                        If name.StartsWith("<M>$", StringComparison.Ordinal) Then
                            names.Add(name)
                        End If
                    Next
                End Using
            End Using

            Return String.Join(",", names)
        End Function

        Private Shared Sub AssertReturnNote(attributes As ImmutableArray(Of AttributeData), text As String, extra As Integer)
            Dim note = attributes.Single(Function(attribute) attribute.AttributeClass.Name = "ReturnNoteAttribute")
            Assert.Equal(text, note.ConstructorArguments(0).Value)
            Assert.Equal(extra, note.NamedArguments.Single().Value.Value)
        End Sub

        Private Shared Function ReturnParameterAttributeNames(image As ImmutableArray(Of Byte), methodName As String, grouping As Boolean) As String
            Using stream = New IO.MemoryStream(image.ToArray())
                Using reader = New PEReader(stream)
                    Dim metadata = reader.GetMetadataReader()
                    Dim names As New List(Of String)
                    For Each handle In metadata.MethodDefinitions
                        Dim method = metadata.GetMethodDefinition(handle)
                        If metadata.GetString(method.Name) <> methodName Then
                            Continue For
                        End If

                        Dim typeName = metadata.GetString(metadata.GetTypeDefinition(method.GetDeclaringType()).Name)
                        If typeName.StartsWith("<G>$", StringComparison.Ordinal) <> grouping Then
                            Continue For
                        End If

                        For Each parameterHandle In method.GetParameters()
                            Dim parameter = metadata.GetParameter(parameterHandle)
                            If parameter.SequenceNumber <> 0 Then
                                Continue For
                            End If

                            For Each attributeHandle In parameter.GetCustomAttributes()
                                names.Add(AttributeTypeName(metadata, metadata.GetCustomAttribute(attributeHandle)))
                            Next
                        Next
                    Next

                    names.Sort(StringComparer.Ordinal)
                    Return String.Join(",", names)
                End Using
            End Using
        End Function

        Private Shared Function NamedCalls() As String
            Return "
Module Program
    Sub Main()
        Dim box As New Box()
        System.Console.Write(box.Item(4))
        System.Console.Write(""|"")
        System.Console.Write(box.Item(""abc""))
        System.Console.Write(""|"")
        System.Console.Write(box.Item(""4""))
    End Sub
End Module
"
        End Function

        Private Shared Function NamedPair(firstName As String, firstType As String, secondName As String, secondType As String) As String
            Return NamedOne(firstName, firstType) & NamedOne(secondName, secondType)
        End Function

        Private Shared Function NamedOne(name As String, typeName As String) As String
            If typeName = "Integer" Then
                Return "
        Public ReadOnly Property " & name & "(index As Integer) As Integer
            Get
                Return index * 10
            End Get
        End Property
"
            End If

            Return "
        Public ReadOnly Property " & name & "(key As String) As String
            Get
                Return key
            End Get
        End Property
"
        End Function

        Private Shared Function NamedMutableProperties(setterOnly As Boolean) As String
            If setterOnly Then
                Return "
Public Class Box
    Public Last As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public WriteOnly Property Item(index As Integer) As Integer
            Set(amount As Integer)
                box.Last = ""I"" & amount.ToString()
            End Set
        End Property
        Public WriteOnly Property ITEM(key As String) As String
            Set(text As String)
                box.Last = ""S"" & text
            End Set
        End Property
    End Extension
End Module
"
            End If

            Return "
Public Class Box
    Public Last As String
End Class
Public Module BoxExtensions
    Extension(box As Box)
        Public Property Item(index As Integer) As Integer
            Get
                Return index * 10
            End Get
            Set(amount As Integer)
                box.Last = ""I"" & amount.ToString()
            End Set
        End Property
        Public Property ITEM(key As String) As String
            Get
                Return key
            End Get
            Set(text As String)
                box.Last = ""S"" & text
            End Set
        End Property
    End Extension
End Module
"
        End Function

        Private Shared Function NamedOrdinaryProperties(isDefault As Boolean) As String
            Dim modifier = If(isDefault, "Default ", "")
            Return "
Public Class Holder
    Public Overloads " & modifier & "ReadOnly Property Item(index As Integer) As Integer
        Get
            Return index * 10
        End Get
    End Property
    Public Overloads " & modifier & "ReadOnly Property ITEM(key As String) As String
        Get
            Return key
        End Get
    End Property
End Class
"
        End Function

        Private Shared Sub AssertNamedSelection(compilation As VisualBasicCompilation, text As String, parameterType As SpecialType)
            Dim [property] = BoundCall(compilation, text)
            Assert.Equal(parameterType, [property].Parameters.Single().Type.SpecialType)
        End Sub

        Private Shared Function BoundMethod(compilation As VisualBasicCompilation, text As String) As IMethodSymbol
            For Each tree In compilation.SyntaxTrees
                Dim invocation = tree.GetRoot().DescendantNodes().OfType(Of Syntax.InvocationExpressionSyntax)().FirstOrDefault(Function(node) node.ToString() = text)
                If invocation IsNot Nothing Then
                    Return DirectCast(compilation.GetSemanticModel(tree).GetSymbolInfo(invocation).Symbol, IMethodSymbol)
                End If
            Next

            Throw New InvalidOperationException(text)
        End Function

        Private Shared Function BoundCall(compilation As VisualBasicCompilation, text As String) As IPropertySymbol
            For Each tree In compilation.SyntaxTrees
                Dim invocation = tree.GetRoot().DescendantNodes().OfType(Of Syntax.InvocationExpressionSyntax)().FirstOrDefault(Function(node) node.ToString() = text)
                If invocation IsNot Nothing Then
                    Dim symbol = compilation.GetSemanticModel(tree).GetSymbolInfo(invocation).Symbol
                    Assert.NotNull(symbol)
                    Return DirectCast(symbol, IPropertySymbol)
                End If
            Next

            Throw New InvalidOperationException(text)
        End Function

        Private Shared Function ExtensionConsumer(includeDefaultIndex As Boolean) As String
            Return "
Module Program
    Sub Main()
        Dim box As New Box()
        box.Value = ""hi""
        System.Console.Write(box.Marker)
        System.Console.Write(box.Item(0))
        System.Console.Write(""ab"".WordCount())
    End Sub
End Module
"
        End Function
    End Class

End Namespace
