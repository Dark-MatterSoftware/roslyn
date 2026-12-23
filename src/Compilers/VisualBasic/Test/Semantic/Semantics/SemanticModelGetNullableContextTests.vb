' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Threading
Imports Microsoft.CodeAnalysis.Diagnostics
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    Public Class SemanticModelGetNullableContextTests
        Inherits BasicTestBase

        Private Shared ReadOnly s_vbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)

        Private NotInheritable Class FixedGeneratedProvider
            Inherits SyntaxTreeOptionsProvider

            Private ReadOnly _kind As GeneratedKind

            Public Sub New(kind As GeneratedKind)
                _kind = kind
            End Sub

            Public Overrides Function IsGenerated(tree As SyntaxTree, cancellationToken As CancellationToken) As GeneratedKind
                Return _kind
            End Function

            Public Overrides Function TryGetDiagnosticValue(tree As SyntaxTree, diagnosticId As String, cancellationToken As CancellationToken, ByRef severity As ReportDiagnostic) As Boolean
                severity = ReportDiagnostic.Default
                Return False
            End Function

            Public Overrides Function TryGetGlobalDiagnosticValue(diagnosticId As String, cancellationToken As CancellationToken, ByRef severity As ReportDiagnostic) As Boolean
                severity = ReportDiagnostic.Default
                Return False
            End Function
        End Class

        Private Shared Function ExpectedInherited(project As NullableContextOptions) As NullableContext
            Dim result = NullableContext.ContextInherited
            If (project And NullableContextOptions.Warnings) <> 0 Then
                result = result Or NullableContext.WarningsEnabled
            End If
            If (project And NullableContextOptions.Annotations) <> 0 Then
                result = result Or NullableContext.AnnotationsEnabled
            End If
            Return result
        End Function

        Private Shared Function CreateModel(
            source As String,
            filePath As String,
            project As NullableContextOptions,
            Optional parseOptions As VisualBasicParseOptions = Nothing,
            Optional provider As SyntaxTreeOptionsProvider = Nothing) As SemanticModel

            Dim effectiveParse = If(parseOptions, s_vbNext)
            Dim tree = VisualBasicSyntaxTree.ParseText(source, options:=effectiveParse, path:=filePath)
            Dim options = TestOptions.ReleaseDll.WithNullableContext(project)
            If provider IsNot Nothing Then
                options = options.WithSyntaxTreeOptionsProvider(provider)
            End If

            Dim compilation = CreateCompilation({tree}, options:=options)
            Return compilation.GetSemanticModel(tree)
        End Function

        Private Shared Function PositionOf(source As String, marker As String) As Integer
            Dim index = source.IndexOf(marker, StringComparison.Ordinal)
            Assert.True(index >= 0, $"Marker '{marker}' not found.")
            Return index
        End Function

        <Theory>
        <InlineData(NullableContextOptions.Disable)>
        <InlineData(NullableContextOptions.Warnings)>
        <InlineData(NullableContextOptions.Annotations)>
        <InlineData(NullableContextOptions.Enable)>
        Public Sub OrdinaryFile_InheritsProjectSetting(project As NullableContextOptions)
            Dim source = "
Public Class C
    Public Name As String = """"
End Class
"
            Dim model = CreateModel(source, "C.vb", project)
            Dim expected = ExpectedInherited(project)

            Dim actual = model.GetNullableContext(PositionOf(source, "Public Name"))
            Assert.Equal(expected, actual)
            Assert.True(NullableContextExtensions.WarningsInherited(actual))
            Assert.True(NullableContextExtensions.AnnotationsInherited(actual))
            Assert.Equal((project And NullableContextOptions.Warnings) <> 0, NullableContextExtensions.WarningsEnabled(actual))
            Assert.Equal((project And NullableContextOptions.Annotations) <> 0, NullableContextExtensions.AnnotationsEnabled(actual))
        End Sub

        <Theory>
        <InlineData("Form1.Designer.vb", NullableContextOptions.Disable)>
        <InlineData("Form1.Designer.vb", NullableContextOptions.Warnings)>
        <InlineData("Form1.Designer.vb", NullableContextOptions.Annotations)>
        <InlineData("Form1.Designer.vb", NullableContextOptions.Enable)>
        <InlineData("Form1.g.vb", NullableContextOptions.Enable)>
        Public Sub GeneratedFileByName_StartsDisabledAndInherited(filePath As String, project As NullableContextOptions)
            Dim source = "
Public Class Form1
    Public components As Object
End Class
"
            Dim model = CreateModel(source, filePath, project)
            Dim actual = model.GetNullableContext(PositionOf(source, "Public components"))

            Assert.Equal(NullableContext.Disabled Or NullableContext.ContextInherited, actual)
            Assert.False(NullableContextExtensions.WarningsEnabled(actual))
            Assert.False(NullableContextExtensions.AnnotationsEnabled(actual))
            Assert.True(NullableContextExtensions.WarningsInherited(actual))
            Assert.True(NullableContextExtensions.AnnotationsInherited(actual))
        End Sub

        <Fact>
        Public Sub GeneratedFileByHeader_StartsDisabledAndInherited()
            Dim source = "' <auto-generated>
Public Class Gen
    Public Value As String
End Class
"
            Dim model = CreateModel(source, "OrdinaryName.vb", NullableContextOptions.Enable)
            Dim actual = model.GetNullableContext(PositionOf(source, "Public Value"))

            Assert.Equal(NullableContext.Disabled Or NullableContext.ContextInherited, actual)
        End Sub

        <Fact>
        Public Sub SyntaxTreeOptionsProvider_OverridesGeneratedClassification()
            Dim source = "
Public Class C
    Public Value As String
End Class
"
            Dim markedGenerated = CreateModel(
                source,
                "Ordinary.vb",
                NullableContextOptions.Enable,
                provider:=New FixedGeneratedProvider(GeneratedKind.MarkedGenerated))
            Assert.Equal(
                NullableContext.Disabled Or NullableContext.ContextInherited,
                markedGenerated.GetNullableContext(PositionOf(source, "Public Value")))

            Dim markedNotGenerated = CreateModel(
                source,
                "Form1.g.vb",
                NullableContextOptions.Enable,
                provider:=New FixedGeneratedProvider(GeneratedKind.NotGenerated))
            Assert.Equal(
                NullableContext.Enabled Or NullableContext.ContextInherited,
                markedNotGenerated.GetNullableContext(PositionOf(source, "Public Value")))
        End Sub

        <Theory>
        <InlineData(NullableContextOptions.Disable)>
        <InlineData(NullableContextOptions.Warnings)>
        <InlineData(NullableContextOptions.Annotations)>
        <InlineData(NullableContextOptions.Enable)>
        Public Sub OrdinaryFile_ExplicitDirectivesAndRestore(project As NullableContextOptions)
            Dim source = "
Public Class C
    Public F0 As String = """"
#If False Then
#Nullable Enable
#End If
    Public F1 As String = """"
#Nullable Enable
    Public F2 As String = """"
#Nullable Disable
    Public F3 As String = """"
#Nullable Warnings
    Public F4 As String = """"
#Nullable Annotations
    Public F5 As String = """"
#Nullable Restore
    Public F6 As String = """"
End Class
"
            Dim model = CreateModel(source, "C.vb", project)
            Dim expectedProject = ExpectedInherited(project)

            Assert.Equal(expectedProject, model.GetNullableContext(PositionOf(source, "Public F0")))
            Assert.Equal(expectedProject, model.GetNullableContext(PositionOf(source, "Public F1")))

            Dim f2 = model.GetNullableContext(PositionOf(source, "Public F2"))
            Assert.Equal(NullableContext.Enabled, f2)
            Assert.False(NullableContextExtensions.WarningsInherited(f2))
            Assert.False(NullableContextExtensions.AnnotationsInherited(f2))

            Dim f3 = model.GetNullableContext(PositionOf(source, "Public F3"))
            Assert.Equal(NullableContext.Disabled, f3)
            Assert.False(NullableContextExtensions.WarningsInherited(f3))
            Assert.False(NullableContextExtensions.AnnotationsInherited(f3))

            Dim f4 = model.GetNullableContext(PositionOf(source, "Public F4"))
            Assert.Equal(NullableContext.WarningsEnabled, f4)
            Assert.True(NullableContextExtensions.WarningsEnabled(f4))
            Assert.False(NullableContextExtensions.AnnotationsEnabled(f4))
            Assert.False(NullableContextExtensions.WarningsInherited(f4))
            Assert.False(NullableContextExtensions.AnnotationsInherited(f4))

            Dim f5 = model.GetNullableContext(PositionOf(source, "Public F5"))
            Assert.Equal(NullableContext.AnnotationsEnabled, f5)
            Assert.False(NullableContextExtensions.WarningsEnabled(f5))
            Assert.True(NullableContextExtensions.AnnotationsEnabled(f5))
            Assert.False(NullableContextExtensions.WarningsInherited(f5))
            Assert.False(NullableContextExtensions.AnnotationsInherited(f5))

            Dim f6 = model.GetNullableContext(PositionOf(source, "Public F6"))
            Assert.Equal(expectedProject, f6)
            Assert.True(NullableContextExtensions.WarningsInherited(f6))
            Assert.True(NullableContextExtensions.AnnotationsInherited(f6))
        End Sub

        <Theory>
        <InlineData(NullableContextOptions.Disable)>
        <InlineData(NullableContextOptions.Warnings)>
        <InlineData(NullableContextOptions.Annotations)>
        <InlineData(NullableContextOptions.Enable)>
        Public Sub GeneratedFile_ExplicitDirectivesAndRestore(project As NullableContextOptions)
            Dim source = "
Public Class Gen
    Public F0 As String = """"
#If False Then
#Nullable Enable
#End If
    Public F1 As String = """"
#Nullable Enable
    Public F2 As String = """"
#Nullable Disable
    Public F3 As String = """"
#Nullable Restore
    Public F4 As String = """"
#Nullable Annotations
    Public F5 As String = """"
#Nullable Warnings
    Public F6 As String = """"
End Class
"
            Dim model = CreateModel(source, "Gen.g.vb", project)
            Dim expectedRestored = ExpectedInherited(project)

            Assert.Equal(NullableContext.Disabled Or NullableContext.ContextInherited, model.GetNullableContext(PositionOf(source, "Public F0")))
            Assert.Equal(NullableContext.Disabled Or NullableContext.ContextInherited, model.GetNullableContext(PositionOf(source, "Public F1")))
            Assert.Equal(NullableContext.Enabled, model.GetNullableContext(PositionOf(source, "Public F2")))
            Assert.Equal(NullableContext.Disabled, model.GetNullableContext(PositionOf(source, "Public F3")))
            Assert.Equal(expectedRestored, model.GetNullableContext(PositionOf(source, "Public F4")))
            Assert.Equal(NullableContext.AnnotationsEnabled, model.GetNullableContext(PositionOf(source, "Public F5")))
            Assert.Equal(NullableContext.WarningsEnabled, model.GetNullableContext(PositionOf(source, "Public F6")))
        End Sub

        <Fact>
        Public Sub PositionBoundaries_BeforeAtAndAfterDirectiveAndOutOfRange()
            Dim source = "Public Class C
    Public Before As String = """"
#Nullable Disable
    Public After As String = """"
End Class"
            Dim model = CreateModel(source, "C.vb", NullableContextOptions.Enable)
            Dim directiveStart = PositionOf(source, "#Nullable Disable")

            Assert.Equal(NullableContext.Enabled Or NullableContext.ContextInherited, model.GetNullableContext(-1))
            Assert.Equal(NullableContext.Enabled Or NullableContext.ContextInherited, model.GetNullableContext(0))
            Assert.Equal(NullableContext.Enabled Or NullableContext.ContextInherited, model.GetNullableContext(directiveStart - 1))
            Assert.Equal(NullableContext.Disabled, model.GetNullableContext(directiveStart))
            Assert.Equal(NullableContext.Disabled, model.GetNullableContext(source.Length))
            Assert.Equal(NullableContext.Disabled, model.GetNullableContext(source.Length + 10))
        End Sub

        <Theory>
        <InlineData(LanguageVersion.VisualBasic17_13)>
        <InlineData(LanguageVersion.Default)>
        <InlineData(LanguageVersion.Latest)>
        <InlineData(LanguageVersion.VisualBasic16_9)>
        Public Sub LegacyLanguageVersions_AlwaysReturnDisabledAndInherited(langVersion As LanguageVersion)
            Dim source = "
Public Class C
    Public Value As String = """"
End Class
"
            Dim parseOptions = TestOptions.Regular.WithLanguageVersion(langVersion)
            Dim model = CreateModel(source, "C.vb", NullableContextOptions.Enable, parseOptions:=parseOptions)
            Dim actual = model.GetNullableContext(PositionOf(source, "Public Value"))

            Assert.Equal(NullableContext.Disabled Or NullableContext.ContextInherited, actual)
        End Sub
    End Class
End Namespace
