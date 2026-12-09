' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Generic
Imports System.Collections.Immutable
Imports System.Linq
Imports System.Reflection.Metadata
Imports System.Reflection.PortableExecutable
Imports System.Threading.Tasks
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-2K.1: the generated WindowsForms My infrastructure states its real nullable contract when the compilation
    ''' uses VB.Next with nullable annotations enabled. <c>Dispose__Instance__</c> takes <c>ByRef instance As T?</c>,
    ''' because it sets the instance to Nothing. Every other language version and nullable option keeps the
    ''' original template text. These tests use the actual embedded My template.
    ''' </summary>
    Public Class NullableMyTemplateContractTests
        Inherits BasicTestBase

        Private Const FormSource As String = "
Public Class Form1
    Inherits System.Windows.Forms.Form
End Class
"

        Public Shared ReadOnly Iterator Property Contexts As IEnumerable(Of Object())
            Get
                Yield {"vbnext", "Enable", "Annotated"}
                Yield {"vbnext", "Annotations", "Annotated"}
                Yield {"vbnext", "Warnings", "None"}
                Yield {"vbnext", "Disable", "None"}
                Yield {"vbnext", "omitted", "None"}
                Yield {"17.13", "Enable", "None"}
                Yield {"default", "Enable", "None"}
                Yield {"latest", "Enable", "None"}
            End Get
        End Property

        <Theory>
        <MemberData(NameOf(Contexts))>
        Public Sub WindowsFormsMy_ContractFollowsLanguageAndAnnotationContext(version As String, nullable As String, expected As String)
            Dim compilation = WindowsFormsMy(version, nullable)

            ' The original template reported a location-less BC42510 for "instance = Nothing" under Enable.
            compilation.AssertNoDiagnostics()
            Assert.Equal(expected, DisposeParameterAnnotation(compilation))
            ' The template text holds both declarations; the compiler-owned symbol selects the annotated one.
            Assert.Equal(expected = "Annotated", compilation.MyTemplate.Options.PreprocessorSymbolNames.Contains("_MYNULLABLEANNOTATIONS"))
        End Sub

        <Fact>
        Public Sub WindowsFormsMy_SynthesizedFormPropertySetterIsClean()
            Dim source = FormSource & "
Public Module Use
    Public Sub Reset()
        My.Forms.Form1 = Nothing
    End Sub
End Module
"
            ' Only the user's own assignment on line 8 may report; nothing comes from the generated My code or the
            ' synthesized Form1 property.
            Dim diagnostics = WindowsFormsMy("vbnext", "Enable", source).GetDiagnostics()
            Assert.All(diagnostics, Sub(d) Assert.True(d.Location.IsInSource AndAlso Not DirectCast(d.Location.SourceTree, VisualBasicSyntaxTree).IsMyTemplate AndAlso
                                                        d.Location.GetLineSpan().StartLinePosition.Line + 1 = 8, d.ToString()))
        End Sub

        <Fact>
        Public Sub UserEquivalentContracts_StillWarn()
            Dim source = "
Public Class Holder
    Public Sub Dispose__Instance__(Of T As {Class, System.IDisposable})(ByRef instance As T)
        instance.Dispose()
        instance = Nothing
    End Sub

    Public ReadOnly Property Request As String
        Get
            Return Nothing
        End Get
    End Property
End Class
"
            Dim compilation = CreateCompilation(source, options:=TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable),
                                                parseOptions:=TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext))
            Assert.Equal({"10:42511", "5:42510"}, Codes(compilation.GetDiagnostics()))
        End Sub

        <Fact>
        Public Sub TemplateCache_IsSeparatedByAnnotationContext()
            ' Same parse options, different nullable options: each compilation gets the template for its own context,
            ' in either creation order, and compilations in the same context share the cached tree.
            Dim plainFirst = WindowsFormsMy("vbnext", "Disable")
            Dim annotated = WindowsFormsMy("vbnext", "Enable")
            Dim plainAgain = WindowsFormsMy("vbnext", "Disable")
            ' Enable and Annotations select different template trees since WF-3b (Enable also defines _MYNULLABLEWARNINGS).
            Dim annotatedAgain = WindowsFormsMy("vbnext", "Enable")

            Assert.Equal("None", DisposeParameterAnnotation(plainFirst))
            Assert.Equal("Annotated", DisposeParameterAnnotation(annotated))
            Assert.Equal("None", DisposeParameterAnnotation(plainAgain))
            Assert.Equal("Annotated", DisposeParameterAnnotation(annotatedAgain))

            Assert.NotSame(plainFirst.MyTemplate, annotated.MyTemplate)
            Assert.Same(plainFirst.MyTemplate, plainAgain.MyTemplate)
            Assert.Same(annotated.MyTemplate, annotatedAgain.MyTemplate)
        End Sub

        <Fact>
        Public Sub TemplateSelection_IsIsolatedAcrossConcurrentCompilations()
            Dim cases = Contexts.ToArray()
            Dim failures As New System.Collections.Concurrent.ConcurrentBag(Of String)()
            Parallel.For(0, 64, Sub(i)
                                    Dim [case] = cases(i Mod cases.Length)
                                    Dim compilation = WindowsFormsMy(CStr([case](0)), CStr([case](1)))
                                    Dim actual = DisposeParameterAnnotation(compilation)
                                    If actual <> CStr([case](2)) OrElse Not compilation.GetDiagnostics().IsEmpty Then
                                        failures.Add($"{[case](0)}/{[case](1)}: {actual}")
                                    End If
                                End Sub)
            Assert.Empty(failures)
        End Sub

        <Fact>
        Public Sub UserDefinedSelectionSymbol_DoesNotSelectTheAnnotatedTemplate()
            ' The selection symbol is owned by the compiler. A same-named project define cannot select the annotated
            ' text for a legacy compilation, and cannot remove it from an annotated one.
            Dim legacy = WindowsFormsMy("17.13", "omitted", extraDefine:=True)
            legacy.AssertNoDiagnostics()
            Assert.Equal("None", DisposeParameterAnnotation(legacy))

            Dim disabled = WindowsFormsMy("vbnext", "Disable", extraDefine:=True)
            disabled.AssertNoDiagnostics()
            Assert.Equal("None", DisposeParameterAnnotation(disabled))

            Dim annotated = WindowsFormsMy("vbnext", "Enable", extraDefine:=False, extraDefineValue:=False)
            annotated.AssertNoDiagnostics()
            Assert.Equal("Annotated", DisposeParameterAnnotation(annotated))
        End Sub

        <Fact>
        Public Sub LegacyTemplate_IsTheOriginalEmbeddedText()
            For Each [case] In {("17.13", "omitted"), ("vbnext", "Disable"), ("vbnext", "Warnings"), ("vbnext", "omitted")}
                Dim text = WindowsFormsMy([case].Item1, [case].Item2).MyTemplate.ToString()
                Assert.Equal(EmbeddedResources.VbMyTemplateText, text)
            Next
        End Sub

        <Fact>
        Public Sub EmittedContract_KeepsTheClrSignature()
            Dim annotatedImage = WindowsFormsMy("vbnext", "Enable").EmitToArray()
            Dim legacyImage = WindowsFormsMy("17.13", "omitted").EmitToArray()

            Assert.Equal(DisposeSignature(legacyImage), DisposeSignature(annotatedImage))

            ' The annotated parameter is recorded in nullable metadata; the legacy image has no nullable metadata.
            Dim imported = CreateCompilationWithMscorlib40AndVBRuntimeAndReferences(
                <compilation><file name="b.vb">Class B : End Class</file></compilation>,
                {SystemWindowsFormsRef, SystemDrawingRef, MetadataReference.CreateFromImage(annotatedImage)},
                TestOptions.ReleaseDll.WithMetadataImportOptions(MetadataImportOptions.All),
                TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext))
            Dim forms = imported.GetTypeByMetadataName("My.MyProject+MyForms")
            Dim parameter = DirectCast(forms.GetMember(Of MethodSymbol)("Dispose__Instance__").Parameters(0), IParameterSymbol)
            Assert.Equal(NullableAnnotation.Annotated, parameter.NullableAnnotation)

            Assert.False(HasTypeNamed(legacyImage, "NullableAttribute"))
        End Sub

        <ConditionalFact(GetType(DesktopOnly))>
        Public Sub DisposeInstance_RuntimeBehaviorMatchesTheLegacyTemplate()
            ' Setting a form to Nothing disposes it and clears the field, and calling Dispose__Instance__ with Nothing
            ' throws the same NullReferenceException before anything is changed.
            Dim source = FormSource & "
Public Module Program
    Public Sub Main()
        Dim first = My.Forms.Form1
        My.Forms.Form1 = Nothing
        System.Console.WriteLine(first.IsDisposed & "" "" & (first IsNot My.Forms.Form1))

        Dim method = GetType(My.MyProject.MyForms).GetMethod(""Dispose__Instance__"", System.Reflection.BindingFlags.NonPublic Or System.Reflection.BindingFlags.Instance).MakeGenericMethod(GetType(Form1))
        Dim arguments(0) As Object
        Try
            method.Invoke(My.Forms, arguments)
        Catch ex As System.Reflection.TargetInvocationException
            System.Console.WriteLine(ex.InnerException.GetType().FullName & "": "" & ex.InnerException.Message & "" "" & (arguments(0) Is Nothing))
        End Try
    End Sub
End Module
"
            Dim expected = "True True" & vbCrLf & "System.NullReferenceException: Object reference not set to an instance of an object. True" & vbCrLf
            For Each [case] In {("17.13", "omitted"), ("vbnext", "Enable"), ("vbnext", "Warnings"), ("vbnext", "Annotations"), ("vbnext", "Disable")}
                Dim compilation = WindowsFormsMy([case].Item1, [case].Item2, source, OutputKind.ConsoleApplication, "WindowsFormsWithCustomSubMain")
                Assert.Empty(compilation.GetDiagnostics().Where(Function(d) d.Severity = DiagnosticSeverity.Error))
                CompileAndVerify(compilation, expectedOutput:=expected)
            Next
        End Sub

        ''' <summary>
        ''' Stand-ins for the Windows desktop types the template names: Form is annotated, as System.Windows.Forms is;
        ''' the Microsoft.VisualBasic.Forms types are oblivious. The core types the template uses (Object, Exception and
        ''' the rest) come from the annotated .NET 10 reference assemblies.
        ''' </summary>
        Private Const ModernDesktopStandIns As String = "
#nullable enable
namespace System.Windows.Forms
{
    public class Form : System.ComponentModel.Component
    {
        public bool IsDisposed => false;
    }
}
// Microsoft.VisualBasic.Forms is written in Visual Basic and carries no nullable annotations.
#nullable disable
namespace Microsoft.VisualBasic.MyServices.Internal
{
    public class ContextValue<T>
    {
        public T Value { get; set; }
    }
}
namespace Microsoft.VisualBasic.ApplicationServices
{
    public class ApplicationBase { }
    public class ConsoleApplicationBase : ApplicationBase { }
    public class WindowsFormsApplicationBase : ConsoleApplicationBase { }
    public class User { }
}
namespace Microsoft.VisualBasic.Devices
{
    public class Computer { }
}
"

        Public Shared ReadOnly Iterator Property ModernContexts As IEnumerable(Of Object())
            Get
                For Each myType In {"WindowsForms", "WindowsFormsWithCustomSubMain"}
                    For Each [case] In Contexts
                        Yield {myType, [case](0), [case](1), [case](2)}
                    Next
                Next
            End Get
        End Property

        <Theory>
        <MemberData(NameOf(ModernContexts))>
        Public Sub ModernReferences_TemplateIsCleanInEveryContext(myType As String, version As String, nullable As String, expected As String)
            ' Against annotated references the template overrides Object.Equals and Object.ToString and reads
            ' TargetInvocationException.InnerException. Each of these reported a location-less warning before the
            ' annotated text stated the real contracts. The disabled and legacy contexts are valid controls: the
            ' template keeps its original text and the user source has no nullable reference syntax.
            ' WF-3b: Warnings without annotations reported a location-less BC42512 for InnerException from the original
            ' handler text. The compiler-owned _MYNULLABLEWARNINGS symbol selects the flow-safe handler there, without
            ' selecting any annotated declaration.
            Dim compilation = ModernWindowsFormsMy(version, nullable, myType)
            AssertNoDiagnostics(compilation)
            Assert.Equal(expected, DisposeParameterAnnotation(compilation))
        End Sub

        <Theory>
        <InlineData("WindowsForms")>
        <InlineData("WindowsFormsWithCustomSubMain")>
        Public Sub ModernReferences_OverridesStateTheOverriddenContracts(myType As String)
            For Each [case] In {("vbnext", "Enable", "Annotated"), ("vbnext", "Annotations", "Annotated"), ("vbnext", "Disable", "None"), ("17.13", "omitted", "None")}
                Dim compilation = ModernWindowsFormsMy([case].Item1, [case].Item2, myType)
                For Each typeName In {"My.MyProject+MyForms", "My.MyProject+MyWebServices"}
                    Dim type = compilation.GetTypeByMetadataName(typeName)
                    Dim equalsParameter = DirectCast(type.GetMember(Of MethodSymbol)("Equals").Parameters(0), IParameterSymbol)
                    Dim toStringMethod = DirectCast(type.GetMember(Of MethodSymbol)("ToString"), IMethodSymbol)
                    Assert.Equal([case].Item3, equalsParameter.NullableAnnotation.ToString())
                    Assert.Equal([case].Item3, toStringMethod.ReturnNullableAnnotation.ToString())
                Next
            Next
        End Sub

        <Fact>
        Public Sub DesktopReferences_CustomSubMainTemplateIsClean()
            For Each [case] In Contexts
                Dim compilation = WindowsFormsMy(CStr([case](0)), CStr([case](1)), myType:="WindowsFormsWithCustomSubMain")
                AssertNoDiagnostics(compilation)
                Assert.Equal(CStr([case](2)), DisposeParameterAnnotation(compilation))
            Next
        End Sub

        <ConditionalFact(GetType(DesktopOnly))>
        Public Sub CreateInstance_InnerExceptionBehaviorMatchesTheLegacyTemplate()
            ' A form whose constructor throws is reported as InvalidOperationException wrapping the original exception.
            Dim source = "
Public Class Broken
    Inherits System.Windows.Forms.Form
    Public Sub New()
        Throw New System.ApplicationException(""broken form"")
    End Sub
End Class
Public Module Program
    Public Sub Main()
        Try
            Dim f = My.Forms.Broken
        Catch ex As System.InvalidOperationException
            System.Console.WriteLine(ex.InnerException.GetType().FullName & "": "" & ex.InnerException.Message & "" "" & ex.Message.Contains(""broken form""))
        End Try
    End Sub
End Module
"
            Dim expected = "System.ApplicationException: broken form True" & vbCrLf
            For Each [case] In {("17.13", "omitted"), ("vbnext", "Enable"), ("vbnext", "Warnings"), ("vbnext", "Annotations"), ("vbnext", "Disable")}
                Dim compilation = WindowsFormsMy([case].Item1, [case].Item2, source, OutputKind.ConsoleApplication, "WindowsFormsWithCustomSubMain")
                Assert.Empty(compilation.GetDiagnostics().Where(Function(d) d.Severity = DiagnosticSeverity.Error))
                CompileAndVerify(compilation, expectedOutput:=expected)
            Next
        End Sub

        <Fact>
        Public Sub DesktopEmit_OverrideAndCreateSignaturesAreUnchanged()
            ' Nullable annotations are metadata attributes; the CLR signatures of the annotated members stay identical.
            Dim legacy = WindowsFormsMy("17.13", "omitted").EmitToArray()
            Dim annotated = WindowsFormsMy("vbnext", "Enable").EmitToArray()
            Dim warnings = WindowsFormsMy("vbnext", "Warnings").EmitToArray()
            For Each name In {"Equals", "ToString", "Create__Instance__", "Dispose__Instance__"}
                Assert.Equal(MethodSignatures(legacy, name), MethodSignatures(annotated, name))
                Assert.Equal(MethodSignatures(legacy, name), MethodSignatures(warnings, name))
            Next
        End Sub

        <Theory>
        <MemberData(NameOf(Contexts))>
        Public Sub TemplateFlowSymbol_FollowsTheWarningsContext(version As String, nullable As String, expected As String)
            ' The flow symbol is defined exactly when VB.Next reports nullable warnings (Enable, Warnings); it never
            ' implies annotations, which stay selected by _MYNULLABLEANNOTATIONS alone.
            Dim symbols = WindowsFormsMy(version, nullable).MyTemplate.Options.PreprocessorSymbolNames
            Dim warns = version = "vbnext" AndAlso (nullable = "Enable" OrElse nullable = "Warnings")
            Assert.Equal(warns, symbols.Contains("_MYNULLABLEWARNINGS"))
            Assert.Equal(expected = "Annotated", symbols.Contains("_MYNULLABLEANNOTATIONS"))
        End Sub

        <Fact>
        Public Sub TemplateCache_IsSeparatedByWarningsContext()
            Dim disabled = WindowsFormsMy("vbnext", "Disable")
            Dim warnings = WindowsFormsMy("vbnext", "Warnings")
            Dim warningsAgain = WindowsFormsMy("vbnext", "Warnings")
            Dim enabled = WindowsFormsMy("vbnext", "Enable")
            Dim annotations = WindowsFormsMy("vbnext", "Annotations")
            Assert.NotSame(disabled.MyTemplate, warnings.MyTemplate)
            Assert.Same(warnings.MyTemplate, warningsAgain.MyTemplate)
            Assert.NotSame(warnings.MyTemplate, enabled.MyTemplate)
            Assert.NotSame(enabled.MyTemplate, annotations.MyTemplate)
            Assert.Equal("None", DisposeParameterAnnotation(warnings))
        End Sub

        <Fact>
        Public Sub UserDefinedFlowSymbol_IsNotPassedToTheTemplate()
            ' A same-named project define can neither select the flow-safe handler for a legacy, disabled or
            ' annotations-only compilation nor remove it from a Warnings one.
            For Each [case] In {("17.13", "omitted"), ("vbnext", "Disable"), ("vbnext", "Annotations")}
                Dim compilation = WindowsFormsMy([case].Item1, [case].Item2, extraDefine:=True, extraDefineName:="_MYNULLABLEWARNINGS")
                compilation.AssertNoDiagnostics()
                Assert.False(compilation.MyTemplate.Options.PreprocessorSymbolNames.Contains("_MYNULLABLEWARNINGS"), [case].ToString())
            Next
            Dim warnings = WindowsFormsMy("vbnext", "Warnings", extraDefine:=False, extraDefineValue:=False, extraDefineName:="_MYNULLABLEWARNINGS")
            warnings.AssertNoDiagnostics()
            Assert.True(warnings.MyTemplate.Options.PreprocessorSymbolNames.Contains("_MYNULLABLEWARNINGS"))
        End Sub

        <Fact>
        Public Sub CompilerOwnedSymbols_AreNotVisibleToUserCode()
            Dim source = FormSource & "
#If _MYNULLABLEWARNINGS OrElse _MYNULLABLEANNOTATIONS Then
This line is not valid Visual Basic.
#End If
"
            For Each nullable In {"Enable", "Warnings", "Annotations"}
                WindowsFormsMy("vbnext", nullable, source).AssertNoDiagnostics()
                AssertNoDiagnostics(ModernWindowsFormsMy("vbnext", nullable, "WindowsForms", source))
            Next
        End Sub

        <Theory>
        <InlineData("Enable")>
        <InlineData("Warnings")>
        Public Sub UserCode_InnerExceptionInFilteredHandler_StillWarnsWithALocation(nullable As String)
            ' The same shape in user code keeps its diagnostic: an exception filter's null test does not flow into the
            ' handler (a general flow-analysis limitation, recorded separately), and the warning has a location.
            Dim source = FormSource & "
Public Module UserFilter
    Public Function Describe(ex As System.Reflection.TargetInvocationException) As String
        Try
            Throw ex
        Catch e As System.Reflection.TargetInvocationException When e.InnerException IsNot Nothing
            Return e.InnerException.Message
        End Try
        Return """"
    End Function
End Module
"
            Dim compilation = ModernWindowsFormsMy("vbnext", nullable, "WindowsForms", source)
            Assert.Equal({"BC42512 at 11: 'InnerException' may be Nothing."}, Described(compilation))

            For Each [case] In {("vbnext", "Disable"), ("17.13", "omitted")}
                AssertNoDiagnostics(ModernWindowsFormsMy([case].Item1, [case].Item2, "WindowsForms", source))
            Next
        End Sub

        Private Shared Function MethodSignatures(image As ImmutableArray(Of Byte), name As String) As String
            Using reader = New PEReader(image)
                Dim metadata = reader.GetMetadataReader()
                Dim methods = metadata.MethodDefinitions.Select(Function(h) metadata.GetMethodDefinition(h)).
                    Where(Function(m) metadata.GetString(m.Name) = name).
                    Select(Function(m) metadata.GetString(metadata.GetTypeDefinition(m.GetDeclaringType()).Name) & "." &
                                       BitConverter.ToString(metadata.GetBlobBytes(m.Signature)) & "/" & m.Attributes.ToString() & "/" &
                                       m.ImplAttributes.ToString() & "/" & m.GetGenericParameters().Count).
                    OrderBy(Function(s) s, StringComparer.Ordinal).ToArray()
                Assert.NotEmpty(methods)
                Return String.Join(";", methods)
            End Using
        End Function
        Private Function ModernWindowsFormsMy(version As String, nullable As String, myType As String, Optional source As String = FormSource) As VisualBasicCompilation
            Dim standIns = CreateCSharpCompilation(ModernDesktopStandIns,
                                                   compilationOptions:=New CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions:=NullableContextOptions.Enable),
                                                   assemblyName:="ModernDesktopStandIns",
                                                   referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net100))
            standIns.VerifyDiagnostics()

            Dim kind = OutputKind.DynamicallyLinkedLibrary
            Dim defines = PredefinedPreprocessorSymbols.AddPredefinedPreprocessorSymbols(kind).Add(KeyValuePair.Create("_MyType", CObj(myType)))
            Dim languageVersion As LanguageVersion
            Assert.True(LanguageVersionFacts.TryParse(version, languageVersion))
            Dim parseOptions = New VisualBasicParseOptions(languageVersion:=languageVersion, preprocessorSymbols:=defines)
            Dim options = New VisualBasicCompilationOptions(kind, optimizationLevel:=OptimizationLevel.Release, deterministic:=True).WithParseOptions(parseOptions)
            If nullable <> "omitted" Then
                options = options.WithNullableContext(CType([Enum].Parse(GetType(NullableContextOptions), nullable), NullableContextOptions))
            End If

            Return CreateCompilation(source, references:={standIns.EmitToImageReference()}, options:=options, parseOptions:=parseOptions,
                                     targetFramework:=TargetFramework.Net100)
        End Function

        Private Shared Sub AssertNoDiagnostics(compilation As VisualBasicCompilation)
            Dim described = NullableMyTemplateContractTests.Described(compilation)
            Assert.True(described.Length = 0, "Unexpected diagnostics:" & vbLf & String.Join(vbLf, described))
        End Sub

        Private Shared Function Described(compilation As VisualBasicCompilation) As String()
            Return compilation.GetDiagnostics().Where(Function(d) d.Severity <> DiagnosticSeverity.Hidden).
                Select(Function(d)
                           Dim where = If(d.Location.IsInSource, (d.Location.GetLineSpan().StartLinePosition.Line + 1).ToString() & If(d.Location.SourceTree Is compilation.MyTemplate, " (My template: " & d.Location.SourceTree.GetText().Lines(d.Location.GetLineSpan().StartLinePosition.Line).ToString().Trim() & ")", ""), "none")
                           Return d.Id & " at " & where & ": " & d.GetMessage()
                       End Function).
                OrderBy(Function(s) s, StringComparer.Ordinal).ToArray()
        End Function

        Private Shared Function WindowsFormsMy(version As String, nullable As String, Optional source As String = FormSource,
                                               Optional kind As OutputKind = OutputKind.DynamicallyLinkedLibrary,
                                               Optional myType As String = "WindowsForms",
                                               Optional extraDefine As Boolean = False,
                                               Optional extraDefineValue As Boolean = True,
                                               Optional extraDefineName As String = "_MYNULLABLEANNOTATIONS") As VisualBasicCompilation
            Dim defines = PredefinedPreprocessorSymbols.AddPredefinedPreprocessorSymbols(kind).Add(KeyValuePair.Create("_MyType", CObj(myType)))
            If extraDefine OrElse Not extraDefineValue Then
                defines = defines.Add(KeyValuePair.Create(extraDefineName, CObj(extraDefineValue)))
            End If

            Dim languageVersion As LanguageVersion
            Assert.True(LanguageVersionFacts.TryParse(version, languageVersion))
            Dim parseOptions = New VisualBasicParseOptions(languageVersion:=languageVersion, preprocessorSymbols:=defines)
            Dim options = New VisualBasicCompilationOptions(kind, optimizationLevel:=OptimizationLevel.Release, deterministic:=True).WithParseOptions(parseOptions)
            If nullable <> "omitted" Then
                options = options.WithNullableContext(CType([Enum].Parse(GetType(NullableContextOptions), nullable), NullableContextOptions))
            End If

            Return CreateCompilationWithMscorlib40AndVBRuntimeAndReferences(
                <compilation><file name="a.vb"><%= source %></file></compilation>,
                {SystemWindowsFormsRef, SystemDrawingRef}, options, parseOptions)
        End Function

        Private Shared Function DisposeParameterAnnotation(compilation As VisualBasicCompilation) As String
            Dim forms = compilation.GetTypeByMetadataName("My.MyProject+MyForms")
            Assert.NotNull(forms)
            Dim parameter = DirectCast(forms.GetMember(Of MethodSymbol)("Dispose__Instance__").Parameters(0), IParameterSymbol)
            Return parameter.NullableAnnotation.ToString()
        End Function

        Private Shared Function DisposeSignature(image As ImmutableArray(Of Byte)) As String
            Using reader = New PEReader(image)
                Dim metadata = reader.GetMetadataReader()
                ' MyForms and MyWebServices each declare one; compare both, by declaring type.
                Dim methods = metadata.MethodDefinitions.Select(Function(h) metadata.GetMethodDefinition(h)).
                    Where(Function(m) metadata.GetString(m.Name) = "Dispose__Instance__").
                    Select(Function(m) metadata.GetString(metadata.GetTypeDefinition(m.GetDeclaringType()).Name) & "." &
                                       BitConverter.ToString(metadata.GetBlobBytes(m.Signature)) & "/" & m.Attributes.ToString() & "/" &
                                       m.GetGenericParameters().Count).
                    OrderBy(Function(s) s, StringComparer.Ordinal).ToArray()
                Assert.Equal(2, methods.Length)
                Return String.Join(";", methods)
            End Using
        End Function

        Private Shared Function HasTypeNamed(image As ImmutableArray(Of Byte), name As String) As Boolean
            Using reader = New PEReader(image)
                Dim metadata = reader.GetMetadataReader()
                Return metadata.TypeDefinitions.Any(Function(h) metadata.GetString(metadata.GetTypeDefinition(h).Name) = name)
            End Using
        End Function

        Private Shared Function Codes(diagnostics As ImmutableArray(Of Diagnostic)) As String()
            Return diagnostics.Where(Function(d) d.Severity <> DiagnosticSeverity.Hidden).
                Select(Function(d) (d.Location.GetLineSpan().StartLinePosition.Line + 1).ToString() & ":" & d.Code.ToString()).
                OrderBy(Function(s) s, StringComparer.Ordinal).ToArray()
        End Function
    End Class
End Namespace
