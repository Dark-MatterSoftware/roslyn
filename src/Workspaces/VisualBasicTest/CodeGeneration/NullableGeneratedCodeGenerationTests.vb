' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.Threading
Imports Microsoft.CodeAnalysis.CodeGeneration
Imports Microsoft.CodeAnalysis.Formatting
Imports Microsoft.CodeAnalysis.Host.Mef
Imports Microsoft.CodeAnalysis.Simplification
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests.CodeGeneration

    <[UseExportProvider]>
    Public Class NullableGeneratedCodeGenerationTests

        Private Const ContractSource As String = "
Imports System.Collections.Generic
Public Interface IContract
    Function Compute(name As String?, items As String()?, nested As List(Of String?), count As Integer?) As String?
    Property Title As String?
    ReadOnly Property Count As Integer?
    Event Changed(sender As Object?, message As String?)
End Interface
Public Class FieldCarrier
    Public Label As String?
    Public Number As Integer?
End Class
"

        Private Shared Function CreateWorkspace(
            destinationFilePath As String,
            destinationSource As String,
            languageVersion As LanguageVersion,
            projectNullable As NullableContextOptions) As (Workspace As AdhocWorkspace, DestinationDocument As Document)

            Dim ws = New AdhocWorkspace(MefHostServices.DefaultHost)
            Dim parseOptions = VisualBasicParseOptions.Default.WithLanguageVersion(languageVersion)
            Dim compilationOptions = New VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary) _
                .WithNullableContext(projectNullable) _
                .WithParseOptions(parseOptions)

            Dim info = ProjectInfo.Create(
                ProjectId.CreateNewId(),
                VersionStamp.Default,
                "VbNextCodeGenTest",
                "VbNextCodeGenTest.dll",
                LanguageNames.VisualBasic,
                compilationOptions:=compilationOptions,
                parseOptions:=parseOptions,
                metadataReferences:={NetFramework.mscorlib})

            Dim project = ws.AddProject(info)
            project = project.AddDocument("Contract.vb", ContractSource, filePath:="Contract.vb").Project
            Dim destDoc = project.AddDocument(destinationFilePath, destinationSource, filePath:=destinationFilePath)
            Return (ws, destDoc)
        End Function

        Private Shared Async Function NormalizeAsync(document As Document) As Task(Of Document)
            Dim reduced = Await Simplifier.ReduceAsync(document)
            Return Await Formatter.FormatAsync(reduced)
        End Function

        Private Shared Async Function AssertNoBC33101Async(document As Document) As Task
            Dim compilation = Await document.Project.GetCompilationAsync()
            Dim tree = Await document.GetSyntaxTreeAsync()
            Dim diagnostics = compilation.GetDiagnostics().Where(Function(d) d.Location.SourceTree Is tree AndAlso d.Id = "BC33101").ToArray()
            Assert.Empty(diagnostics)
        End Function

        <Theory>
        <InlineData("Form1.Designer.vb")>
        <InlineData("Form1.g.vb")>
        Public Async Function GeneratedFileByName_AddMembers_OmitsReferenceQuestionMark_PreservesValueNullable_NoBC33101(filePath As String) As Task
            Dim destSource = "
Imports System.Collections.Generic
Public Class Target
End Class
"
            Dim setup = CreateWorkspace(filePath, destSource, LanguageVersion.VbNext, NullableContextOptions.Enable)
            Using setup.Workspace
                Dim compilation = Await setup.DestinationDocument.Project.GetCompilationAsync()
                Dim contractType = compilation.GetTypeByMetadataName("IContract")
                Dim carrierType = compilation.GetTypeByMetadataName("FieldCarrier")
                Dim targetType = compilation.GetTypeByMetadataName("Target")

                Dim members = New List(Of ISymbol)()
                members.AddRange(contractType.GetMembers())
                members.Add(carrierType.GetMembers("Label").Single())
                members.Add(carrierType.GetMembers("Number").Single())

                Dim service = setup.DestinationDocument.Project.LanguageServices.GetRequiredService(Of ICodeGenerationService)()
                Dim updatedDoc = Await service.AddMembersAsync(
                    New CodeGenerationSolutionContext(setup.DestinationDocument.Project.Solution, CodeGenerationContext.Default),
                    targetType,
                    members,
                    CancellationToken.None)

                updatedDoc = Await NormalizeAsync(updatedDoc)
                Dim text = (Await updatedDoc.GetTextAsync()).ToString()
                Assert.DoesNotContain("#Nullable", text, StringComparison.OrdinalIgnoreCase)
                Assert.DoesNotContain("String?", text, StringComparison.Ordinal)
                Assert.DoesNotContain("Object?", text, StringComparison.Ordinal)
                Assert.DoesNotContain("()?", text, StringComparison.Ordinal)
                Assert.Contains("items() As", text, StringComparison.Ordinal)
                Assert.Contains("Integer?", text, StringComparison.Ordinal)
                Await AssertNoBC33101Async(updatedDoc)
            End Using
        End Function

        <Fact>
        Public Async Function GeneratedFileByHeader_AddMethod_OmitsReferenceQuestionMark_NoBC33101() As Task
            Dim destSource = "' <auto-generated>
Imports System.Collections.Generic
Public Class Target
End Class
"
            Dim setup = CreateWorkspace("OrdinaryName.vb", destSource, LanguageVersion.VbNext, NullableContextOptions.Enable)
            Using setup.Workspace
                Dim compilation = Await setup.DestinationDocument.Project.GetCompilationAsync()
                Dim computeMethod = DirectCast(compilation.GetTypeByMetadataName("IContract").GetMembers("Compute").Single(), IMethodSymbol)
                Dim targetType = compilation.GetTypeByMetadataName("Target")

                Dim service = setup.DestinationDocument.Project.LanguageServices.GetRequiredService(Of ICodeGenerationService)()
                Dim updatedDoc = Await service.AddMethodAsync(
                    New CodeGenerationSolutionContext(setup.DestinationDocument.Project.Solution, CodeGenerationContext.Default),
                    targetType,
                    computeMethod,
                    CancellationToken.None)

                updatedDoc = Await NormalizeAsync(updatedDoc)
                Dim text = (Await updatedDoc.GetTextAsync()).ToString()
                Assert.DoesNotContain("#Nullable", text, StringComparison.OrdinalIgnoreCase)
                Assert.DoesNotContain("String?", text, StringComparison.Ordinal)
                Assert.DoesNotContain("()?", text, StringComparison.Ordinal)
                Assert.Contains("Integer?", text, StringComparison.Ordinal)
                Await AssertNoBC33101Async(updatedDoc)
            End Using
        End Function

        <Theory>
        <InlineData("#Nullable Enable")>
        <InlineData("#Nullable Annotations")>
        <InlineData("#Nullable Restore")>
        Public Async Function GeneratedFile_WithExplicitEnablingDirective_PreservesReferenceAnnotations(directive As String) As Task
            Dim destSource = $"{directive}
Imports System.Collections.Generic
Public Class Target
End Class
"
            Dim setup = CreateWorkspace("Form1.Designer.vb", destSource, LanguageVersion.VbNext, NullableContextOptions.Enable)
            Using setup.Workspace
                Dim compilation = Await setup.DestinationDocument.Project.GetCompilationAsync()
                Dim computeMethod = DirectCast(compilation.GetTypeByMetadataName("IContract").GetMembers("Compute").Single(), IMethodSymbol)
                Dim targetType = compilation.GetTypeByMetadataName("Target")

                Dim service = setup.DestinationDocument.Project.LanguageServices.GetRequiredService(Of ICodeGenerationService)()
                Dim updatedDoc = Await service.AddMethodAsync(
                    New CodeGenerationSolutionContext(setup.DestinationDocument.Project.Solution, CodeGenerationContext.Default),
                    targetType,
                    computeMethod,
                    CancellationToken.None)

                updatedDoc = Await NormalizeAsync(updatedDoc)
                Dim text = (Await updatedDoc.GetTextAsync()).ToString()
                Assert.Contains("name As", text, StringComparison.Ordinal)
                Assert.Contains("String?", text, StringComparison.Ordinal)
                Assert.Contains("String()?", text, StringComparison.Ordinal)
                Assert.Contains("List(Of", text, StringComparison.Ordinal)
                Assert.Contains("Integer?", text, StringComparison.Ordinal)
                Await AssertNoBC33101Async(updatedDoc)
            End Using
        End Function

        <Fact>
        Public Async Function OrdinaryFile_DisabledRegion_OmitsReferenceQuestionMark_AndEnabledRegion_Preserves() As Task
            Dim destSource = "
Imports System.Collections.Generic
Public Class Target
    Public Anchor As Integer
#Nullable Disable
    Public DisabledAnchor As Integer
End Class
"
            Dim setup = CreateWorkspace("Target.vb", destSource, LanguageVersion.VbNext, NullableContextOptions.Enable)
            Using setup.Workspace
                Dim compilation = Await setup.DestinationDocument.Project.GetCompilationAsync()
                Dim computeMethod = DirectCast(compilation.GetTypeByMetadataName("IContract").GetMembers("Compute").Single(), IMethodSymbol)
                Dim targetType = compilation.GetTypeByMetadataName("Target")
                Dim root = Await setup.DestinationDocument.GetSyntaxRootAsync()
                Dim fields = root.DescendantNodes().OfType(Of FieldDeclarationSyntax)().ToArray()
                Dim enabledAnchor = fields(0)
                Dim disabledAnchor = fields(1)

                Dim service = setup.DestinationDocument.Project.LanguageServices.GetRequiredService(Of ICodeGenerationService)()

                ' Inserting at end (inside #Nullable Disable) must omit reference ?
                Dim disabledDoc = Await service.AddMethodAsync(
                    New CodeGenerationSolutionContext(setup.DestinationDocument.Project.Solution, New CodeGenerationContext(afterThisLocation:=disabledAnchor.GetLocation())),
                    targetType,
                    computeMethod,
                    CancellationToken.None)
                disabledDoc = Await NormalizeAsync(disabledDoc)
                Dim disabledText = (Await disabledDoc.GetTextAsync()).ToString()
                Assert.DoesNotContain("String?", disabledText, StringComparison.Ordinal)
                Assert.DoesNotContain("()?", disabledText, StringComparison.Ordinal)
                Assert.Contains("Integer?", disabledText, StringComparison.Ordinal)
                Await AssertNoBC33101Async(disabledDoc)

                ' Inserting after enabledAnchor (before #Nullable Disable) must preserve reference ?
                Dim enabledDoc = Await service.AddMethodAsync(
                    New CodeGenerationSolutionContext(setup.DestinationDocument.Project.Solution, New CodeGenerationContext(afterThisLocation:=enabledAnchor.GetLocation())),
                    targetType,
                    computeMethod,
                    CancellationToken.None)
                enabledDoc = Await NormalizeAsync(enabledDoc)
                Dim enabledText = (Await enabledDoc.GetTextAsync()).ToString()
                Assert.Contains("String?", enabledText, StringComparison.Ordinal)
                Assert.Contains("String()?", enabledText, StringComparison.Ordinal)
                Assert.Contains("Integer?", enabledText, StringComparison.Ordinal)
                Await AssertNoBC33101Async(enabledDoc)
            End Using
        End Function

        <Fact>
        Public Async Function OrdinaryFile_EnabledControl_PreservesReferenceArrayGenericAndValueAnnotations() As Task
            Dim destSource = "
Imports System.Collections.Generic
Public Class Target
End Class
"
            Dim setup = CreateWorkspace("Target.vb", destSource, LanguageVersion.VbNext, NullableContextOptions.Enable)
            Using setup.Workspace
                Dim compilation = Await setup.DestinationDocument.Project.GetCompilationAsync()
                Dim computeMethod = DirectCast(compilation.GetTypeByMetadataName("IContract").GetMembers("Compute").Single(), IMethodSymbol)
                Dim targetType = compilation.GetTypeByMetadataName("Target")

                Dim service = setup.DestinationDocument.Project.LanguageServices.GetRequiredService(Of ICodeGenerationService)()
                Dim updatedDoc = Await service.AddMethodAsync(
                    New CodeGenerationSolutionContext(setup.DestinationDocument.Project.Solution, CodeGenerationContext.Default),
                    targetType,
                    computeMethod,
                    CancellationToken.None)

                updatedDoc = Await NormalizeAsync(updatedDoc)
                Dim text = (Await updatedDoc.GetTextAsync()).ToString()
                Assert.Contains("String?", text, StringComparison.Ordinal)
                Assert.Contains("String()?", text, StringComparison.Ordinal)
                Assert.Contains("Integer?", text, StringComparison.Ordinal)
                Await AssertNoBC33101Async(updatedDoc)
            End Using
        End Function

        <Theory>
        <InlineData(LanguageVersion.VisualBasic17_13)>
        <InlineData(LanguageVersion.Default)>
        <InlineData(LanguageVersion.Latest)>
        Public Async Function LegacyLanguageVersions_NeverEmitReferenceQuestionMark_PreserveValueNullable(langVersion As LanguageVersion) As Task
            Dim legacyContract = "
Imports System.Collections.Generic
Public Interface ILegacy
    Function Compute(name As String, items As String(), count As Integer?) As String
End Interface
"
            Dim destSource = "
Imports System.Collections.Generic
Public Class Target
End Class
"
            Dim ws = New AdhocWorkspace(MefHostServices.DefaultHost)
            Using ws
                Dim parseOptions = VisualBasicParseOptions.Default.WithLanguageVersion(langVersion)
                Dim compilationOptions = New VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary) _
                    .WithNullableContext(NullableContextOptions.Enable) _
                    .WithParseOptions(parseOptions)

                Dim project = ws.AddProject(ProjectInfo.Create(
                    ProjectId.CreateNewId(),
                    VersionStamp.Default,
                    "LegacyTest",
                    "LegacyTest.dll",
                    LanguageNames.VisualBasic,
                    compilationOptions:=compilationOptions,
                    parseOptions:=parseOptions,
                    metadataReferences:={NetFramework.mscorlib}))

                project = project.AddDocument("Legacy.vb", legacyContract, filePath:="Legacy.vb").Project
                Dim destDoc = project.AddDocument("Target.vb", destSource, filePath:="Target.vb")

                Dim compilation = Await destDoc.Project.GetCompilationAsync()
                Dim computeMethod = DirectCast(compilation.GetTypeByMetadataName("ILegacy").GetMembers("Compute").Single(), IMethodSymbol)
                Dim targetType = compilation.GetTypeByMetadataName("Target")

                Dim service = destDoc.Project.LanguageServices.GetRequiredService(Of ICodeGenerationService)()
                Dim updatedDoc = Await service.AddMethodAsync(
                    New CodeGenerationSolutionContext(destDoc.Project.Solution, CodeGenerationContext.Default),
                    targetType,
                    computeMethod,
                    CancellationToken.None)

                updatedDoc = Await NormalizeAsync(updatedDoc)
                Dim text = (Await updatedDoc.GetTextAsync()).ToString()
                Assert.DoesNotContain("String?", text, StringComparison.Ordinal)
                Assert.DoesNotContain("()?", text, StringComparison.Ordinal)
                Assert.Contains("items() As", text, StringComparison.Ordinal)
                Assert.Contains("Integer?", text, StringComparison.Ordinal)
                Await AssertNoBC33101Async(updatedDoc)
            End Using
        End Function
    End Class
End Namespace
