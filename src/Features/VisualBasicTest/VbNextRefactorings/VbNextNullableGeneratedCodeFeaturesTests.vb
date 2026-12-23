' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Threading
Imports Microsoft.CodeAnalysis.CodeActions
Imports Microsoft.CodeAnalysis.CodeRefactorings
Imports Microsoft.CodeAnalysis.CodeRefactorings.ExtractMethod
Imports Microsoft.CodeAnalysis.GenerateEqualsAndGetHashCodeFromMembers
Imports Microsoft.CodeAnalysis.IntroduceVariable
Imports Microsoft.CodeAnalysis.Text
Imports Roslyn.Test.Utilities

Namespace Microsoft.CodeAnalysis.Editor.VisualBasic.UnitTests.CodeRefactorings.VbNext

    <[UseExportProvider]>
    Public NotInheritable Class VbNextNullableGeneratedCodeFeaturesTests

        Private Const HelperSource As String = "
Public Module Helpers
    Public Function GetNullable() As String?
        Return Nothing
    End Function
    Public Function GetNullableArray() As String?()
        Return Array.Empty(Of String?)()
    End Function
End Module
"

        Private Shared Function CreateWorkspace(
            destinationFilePath As String,
            destinationCode As String,
            Optional languageVersion As LanguageVersion = LanguageVersion.VbNext,
            Optional projectNullable As NullableContextOptions = NullableContextOptions.Enable) As (Workspace As TestWorkspace, DocumentId As DocumentId, Span As TextSpan)

            Dim xml =
<Workspace>
    <Project Language="Visual Basic" CommonReferencesNet9="true">
        <Document FilePath="Helpers.vb"><%= HelperSource %></Document>
        <Document FilePath=<%= destinationFilePath %>><%= destinationCode %></Document>
    </Project>
</Workspace>

            Dim ws = TestWorkspace.Create(xml)
            Dim testDoc = ws.Documents.Single(Function(d) d.Name = destinationFilePath)
            Dim span = testDoc.SelectedSpans.Single()

            Dim project = ws.CurrentSolution.Projects.Single()
            Dim parseOptions = DirectCast(project.ParseOptions, VisualBasicParseOptions).WithLanguageVersion(languageVersion)
            Dim compOptions = DirectCast(project.CompilationOptions, VisualBasicCompilationOptions) _
                .WithNullableContext(projectNullable) _
                .WithParseOptions(parseOptions)

            ws.SetCurrentSolution(
                Function(s) s.WithProjectParseOptions(project.Id, parseOptions).WithProjectCompilationOptions(project.Id, compOptions),
                WorkspaceChangeKind.ProjectChanged)

            Return (ws, testDoc.Id, span)
        End Function

        Private Shared Async Function ApplyRefactoringAsync(
            provider As CodeRefactoringProvider,
            workspace As TestWorkspace,
            documentId As DocumentId,
            span As TextSpan,
            titlePredicate As Func(Of String, Boolean)) As Task(Of Document)

            Dim document = workspace.CurrentSolution.GetDocument(documentId)
            Dim actions = New List(Of CodeAction)()
            Dim context = New CodeRefactoringContext(document, span, Sub(a) actions.Add(a), CancellationToken.None)
            Await provider.ComputeRefactoringsAsync(context)

            Dim flat = New List(Of CodeAction)()
            For Each a In actions
                If a.NestedActions.Length > 0 Then
                    flat.AddRange(a.NestedActions)
                Else
                    flat.Add(a)
                End If
            Next

            Dim chosen = flat.FirstOrDefault(Function(a) titlePredicate(a.Title))
            Assert.True(chosen IsNot Nothing, "Expected refactoring action not found. Available: " & String.Join(", ", flat.Select(Function(a) a.Title)))

            Dim operations = Await chosen.GetOperationsAsync(workspace.CurrentSolution, CodeAnalysisProgress.None, CancellationToken.None)
            Dim applyOp = operations.OfType(Of ApplyChangesOperation)().Single()
            Return applyOp.ChangedSolution.GetDocument(documentId)
        End Function

        Private Shared Async Function AssertNoBC33101Async(document As Document) As Task
            Dim compilation = Await document.Project.GetCompilationAsync()
            Dim tree = Await document.GetSyntaxTreeAsync()
            Dim bc33101 = compilation.GetDiagnostics().Where(Function(d) d.Location.SourceTree Is tree AndAlso d.Id = "BC33101").ToArray()
            Assert.Empty(bc33101)
        End Function

        Private Shared Async Function AssertNoNullableDiagnosticsAsync(document As Document) As Task
            Dim compilation = Await document.Project.GetCompilationAsync()
            Dim tree = Await document.GetSyntaxTreeAsync()
            Dim nullableDiags = compilation.GetDiagnostics().Where(Function(d) d.Location.SourceTree Is tree AndAlso (d.Id = "BC33101" OrElse d.Id.StartsWith("BC425", StringComparison.Ordinal))).ToArray()
            Assert.Empty(nullableDiags)
        End Function

        <Fact>
        Public Async Function ExtractMethod_InGeneratedFile_OmitsReferenceQuestionMark_NoBC33101() As Task
            Dim code = "
Public Class Form1
    Public Sub Run()
        Dim s = [|GetNullable()|]
        If s IsNot Nothing Then
        End If
    End Sub
End Class
"
            Dim setup = CreateWorkspace("Form1.Designer.vb", code)
            Using setup.Workspace
                Dim updated = Await ApplyRefactoringAsync(
                    New ExtractMethodCodeRefactoringProvider(),
                    setup.Workspace,
                    setup.DocumentId,
                    setup.Span,
                    Function(t) t.IndexOf("Extract method", StringComparison.OrdinalIgnoreCase) >= 0)

                Dim text = (Await updated.GetTextAsync()).ToString()
                Assert.DoesNotContain("#Nullable", text, StringComparison.OrdinalIgnoreCase)
                Assert.DoesNotContain("String?", text, StringComparison.Ordinal)
                Await AssertNoBC33101Async(updated)
            End Using
        End Function

        <Fact>
        Public Async Function ExtractMethod_InOrdinaryFileEnabledControl_PreservesReferenceQuestionMark() As Task
            Dim code = "
Public Class Ordinary
    Public Sub Run()
        Dim s = [|GetNullable()|]
        If s IsNot Nothing Then
        End If
    End Sub
End Class
"
            Dim setup = CreateWorkspace("Ordinary.vb", code)
            Using setup.Workspace
                Dim updated = Await ApplyRefactoringAsync(
                    New ExtractMethodCodeRefactoringProvider(),
                    setup.Workspace,
                    setup.DocumentId,
                    setup.Span,
                    Function(t) t.IndexOf("Extract method", StringComparison.OrdinalIgnoreCase) >= 0)

                Dim text = (Await updated.GetTextAsync()).ToString()
                Assert.Contains("As String?", text, StringComparison.Ordinal)
                Await AssertNoBC33101Async(updated)
            End Using
        End Function

        <Fact>
        Public Async Function IntroduceLocal_InGeneratedFile_OmitsReferenceQuestionMark_NoBC33101() As Task
            Dim code = "
Public Class Form1
    Public Sub Run()
        Dim len = If([|GetNullable()|], """").Length
    End Sub
End Class
"
            Dim setup = CreateWorkspace("Form1.Designer.vb", code)
            Using setup.Workspace
                Dim updated = Await ApplyRefactoringAsync(
                    New IntroduceVariableCodeRefactoringProvider(),
                    setup.Workspace,
                    setup.DocumentId,
                    setup.Span,
                    Function(t) t.IndexOf("Introduce local", StringComparison.OrdinalIgnoreCase) >= 0)

                Dim text = (Await updated.GetTextAsync()).ToString()
                Assert.DoesNotContain("#Nullable", text, StringComparison.OrdinalIgnoreCase)
                Assert.DoesNotContain("String?", text, StringComparison.Ordinal)
                Await AssertNoBC33101Async(updated)
            End Using
        End Function

        <Fact>
        Public Async Function IntroduceLocal_InOrdinaryFileDisabledRegion_OmitsReferenceQuestionMark_NoBC33101() As Task
            Dim code = "
Public Class Ordinary
#Nullable Disable
    Public Sub Run()
        Dim len = If([|GetNullable()|], """").Length
    End Sub
End Class
"
            Dim setup = CreateWorkspace("Ordinary.vb", code)
            Using setup.Workspace
                Dim updated = Await ApplyRefactoringAsync(
                    New IntroduceVariableCodeRefactoringProvider(),
                    setup.Workspace,
                    setup.DocumentId,
                    setup.Span,
                    Function(t) t.IndexOf("Introduce local", StringComparison.OrdinalIgnoreCase) >= 0)

                Dim text = (Await updated.GetTextAsync()).ToString()
                Assert.DoesNotContain("String?", text, StringComparison.Ordinal)
                Await AssertNoBC33101Async(updated)
            End Using
        End Function

        <Fact>
        Public Async Function IntroduceLocal_InOrdinaryFileEnabledControl_PreservesReferenceQuestionMark() As Task
            Dim code = "
Public Class Ordinary
    Public Sub Run()
        Dim len = If([|GetNullable()|], """").Length
    End Sub
End Class
"
            Dim setup = CreateWorkspace("Ordinary.vb", code)
            Using setup.Workspace
                Dim updated = Await ApplyRefactoringAsync(
                    New IntroduceVariableCodeRefactoringProvider(),
                    setup.Workspace,
                    setup.DocumentId,
                    setup.Span,
                    Function(t) t.IndexOf("Introduce local", StringComparison.OrdinalIgnoreCase) >= 0)

                Dim text = (Await updated.GetTextAsync()).ToString()
                Assert.Contains("As String?", text, StringComparison.Ordinal)
                Await AssertNoBC33101Async(updated)
            End Using
        End Function

        <Fact>
        Public Async Function IntroduceField_InGeneratedFile_OmitsReferenceQuestionMark_NoBC33101() As Task
            Dim code = "
Public Class Form1
    Public Count As Integer = [|GetNullableArray()|].Length
End Class
"
            Dim setup = CreateWorkspace("Form1.Designer.vb", code)
            Using setup.Workspace
                Dim updated = Await ApplyRefactoringAsync(
                    New IntroduceVariableCodeRefactoringProvider(),
                    setup.Workspace,
                    setup.DocumentId,
                    setup.Span,
                    Function(t) t.IndexOf("Introduce field", StringComparison.OrdinalIgnoreCase) >= 0)

                Dim text = (Await updated.GetTextAsync()).ToString()
                Assert.DoesNotContain("#Nullable", text, StringComparison.OrdinalIgnoreCase)
                Assert.Contains("As String()", text, StringComparison.Ordinal)
                Assert.DoesNotContain("String?", text, StringComparison.Ordinal)
                Await AssertNoBC33101Async(updated)
            End Using
        End Function

        <Fact>
        Public Async Function IntroduceField_InOrdinaryFileDisabledDirective_OmitsReferenceQuestionMark_NoBC33101() As Task
            Dim code = "
#Nullable Disable
Public Class Ordinary
    Public Count As Integer = [|GetNullableArray()|].Length
End Class
"
            Dim setup = CreateWorkspace("Ordinary.vb", code)
            Using setup.Workspace
                Dim updated = Await ApplyRefactoringAsync(
                    New IntroduceVariableCodeRefactoringProvider(),
                    setup.Workspace,
                    setup.DocumentId,
                    setup.Span,
                    Function(t) t.IndexOf("Introduce field", StringComparison.OrdinalIgnoreCase) >= 0)

                Dim text = (Await updated.GetTextAsync()).ToString()
                Assert.Contains("As String()", text, StringComparison.Ordinal)
                Assert.DoesNotContain("String?", text, StringComparison.Ordinal)
                Await AssertNoBC33101Async(updated)
            End Using
        End Function

        <Fact>
        Public Async Function IntroduceField_InOrdinaryFileEnabledControl_PreservesReferenceQuestionMark() As Task
            Dim code = "
Public Class Ordinary
    Public Flag As Boolean = [|GetNullable()|] IsNot Nothing
End Class
"
            Dim setup = CreateWorkspace("Ordinary.vb", code)
            Using setup.Workspace
                Dim updated = Await ApplyRefactoringAsync(
                    New IntroduceVariableCodeRefactoringProvider(),
                    setup.Workspace,
                    setup.DocumentId,
                    setup.Span,
                    Function(t) t.IndexOf("Introduce field", StringComparison.OrdinalIgnoreCase) >= 0)

                Dim text = (Await updated.GetTextAsync()).ToString()
                Assert.Contains("Private Shared ReadOnly", text, StringComparison.Ordinal)
                Assert.Contains("As String?", text, StringComparison.Ordinal)
                Await AssertNoNullableDiagnosticsAsync(updated)
            End Using
        End Function

        <Fact>
        Public Async Function IntroduceField_InGeneratedFile_TopLevelNullable_OmitsReferenceQuestionMark_NoBC33101() As Task
            Dim code = "
Public Class Form1
    Public Flag As Boolean = [|GetNullable()|] IsNot Nothing
End Class
"
            Dim setup = CreateWorkspace("Form1.Designer.vb", code)
            Using setup.Workspace
                Dim updated = Await ApplyRefactoringAsync(
                    New IntroduceVariableCodeRefactoringProvider(),
                    setup.Workspace,
                    setup.DocumentId,
                    setup.Span,
                    Function(t) t.IndexOf("Introduce field", StringComparison.OrdinalIgnoreCase) >= 0)

                Dim text = (Await updated.GetTextAsync()).ToString()
                Assert.DoesNotContain("#Nullable", text, StringComparison.OrdinalIgnoreCase)
                Assert.Contains("As String =", text, StringComparison.Ordinal)
                Assert.DoesNotContain("String?", text, StringComparison.Ordinal)
                Await AssertNoBC33101Async(updated)
            End Using
        End Function

        <Fact>
        Public Async Function IntroduceField_InOrdinaryFileEnabledControl_NestedArray_PreservesReferenceQuestionMark() As Task
            Dim code = "
Public Class Ordinary
    Public Count As Integer = [|GetNullableArray()|].Length
End Class
"
            Dim setup = CreateWorkspace("Ordinary.vb", code)
            Using setup.Workspace
                Dim updated = Await ApplyRefactoringAsync(
                    New IntroduceVariableCodeRefactoringProvider(),
                    setup.Workspace,
                    setup.DocumentId,
                    setup.Span,
                    Function(t) t.IndexOf("Introduce field", StringComparison.OrdinalIgnoreCase) >= 0)

                Dim text = (Await updated.GetTextAsync()).ToString()
                Assert.Contains("Private Shared ReadOnly", text, StringComparison.Ordinal)
                Assert.Contains("As String?()", text, StringComparison.Ordinal)
                Await AssertNoNullableDiagnosticsAsync(updated)
            End Using
        End Function

        <Fact>
        Public Async Function GenerateEqualsAndGetHashCode_InGeneratedFile_NoReferenceQuestionMark_NoBC33101() As Task
            Dim code = "
Public Class Form1
    [|Public Id As Integer|]
End Class
"
            Dim setup = CreateWorkspace("Form1.Designer.vb", code)
            Using setup.Workspace
                Dim provider = setup.Workspace.ExportProvider.GetExportedValues(Of CodeRefactoringProvider)().OfType(Of GenerateEqualsAndGetHashCodeFromMembersCodeRefactoringProvider)().Single()
                Dim updated = Await ApplyRefactoringAsync(
                    provider,
                    setup.Workspace,
                    setup.DocumentId,
                    setup.Span,
                    Function(t) t.IndexOf("Equals", StringComparison.OrdinalIgnoreCase) >= 0)

                Dim text = (Await updated.GetTextAsync()).ToString()
                Assert.DoesNotContain("Form1?", text, StringComparison.Ordinal)
                Assert.DoesNotContain("Object?", text, StringComparison.Ordinal)
                Await AssertNoBC33101Async(updated)
            End Using
        End Function

        <Fact>
        Public Async Function GenerateEqualsAndGetHashCode_InOrdinaryFileEnabled_CompilesCleanly() As Task
            Dim code = "
Public Class Item
    [|Public Id As Integer|]
End Class
"
            Dim setup = CreateWorkspace("Item.vb", code)
            Using setup.Workspace
                Dim provider = setup.Workspace.ExportProvider.GetExportedValues(Of CodeRefactoringProvider)().OfType(Of GenerateEqualsAndGetHashCodeFromMembersCodeRefactoringProvider)().Single()
                Dim updated = Await ApplyRefactoringAsync(
                    provider,
                    setup.Workspace,
                    setup.DocumentId,
                    setup.Span,
                    Function(t) t.IndexOf("Equals", StringComparison.OrdinalIgnoreCase) >= 0)

                Dim text = (Await updated.GetTextAsync()).ToString()
                Assert.Contains("Equals", text, StringComparison.Ordinal)
                Await AssertNoBC33101Async(updated)
            End Using
        End Function
    End Class
End Namespace
