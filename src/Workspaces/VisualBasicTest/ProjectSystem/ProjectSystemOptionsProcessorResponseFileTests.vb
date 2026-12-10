' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.IO
Imports System.Threading
Imports Microsoft.CodeAnalysis.ProjectSystem
Imports Microsoft.CodeAnalysis.Serialization
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.Workspaces.AnalyzerRedirecting
Imports Microsoft.CodeAnalysis.Workspaces.ProjectSystem
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests.WorkspaceProjectSystem
    ''' <summary>
    ''' Drives the command line that a CPS project hands to IWorkspaceProjectContext.SetOptions through the real
    ''' <see cref="ProjectSystemProjectOptionsProcessor"/> (the processor CPSProject uses), and checks what the
    ''' workspace project ends up with. This covers the response file base directory, the "later argument wins"
    ''' precedence between /nullable: and a response file, and evaluation-then-design-time-build replacement.
    ''' </summary>
    <UseExportProvider>
    Public NotInheritable Class ProjectSystemOptionsProcessorResponseFileTests
        Implements IDisposable

        Private ReadOnly _root As String

        Public Sub New()
            _root = Path.Combine(Path.GetTempPath(), "vbnext options " & Guid.NewGuid().ToString("N"))
            System.IO.Directory.CreateDirectory(_root)
        End Sub

        Public Sub Dispose() Implements IDisposable.Dispose
            System.IO.Directory.Delete(_root, recursive:=True)
        End Sub

        Public Shared ReadOnly Modes As TheoryData(Of String, NullableContextOptions) = New TheoryData(Of String, NullableContextOptions) From {
            {"disable", NullableContextOptions.Disable},
            {"enable", NullableContextOptions.Enable},
            {"warnings", NullableContextOptions.Warnings},
            {"annotations", NullableContextOptions.Annotations}
        }

        <Theory, MemberData(NameOf(Modes))>
        Public Async Function PropertyOnly(mode As String, expected As NullableContextOptions) As Task
            Await AssertWorkspaceNullableAsync("PropertyOnly", Nothing, {"/langversion:vbnext", "/nullable:" & mode}, expected)
        End Function

        <Theory, MemberData(NameOf(Modes))>
        Public Async Function ResponseFileOnly(mode As String, expected As NullableContextOptions) As Task
            Await AssertWorkspaceNullableAsync("ResponseFileOnly", {("nullable.rsp", "/nullable:" & mode)}, {"/langversion:vbnext", "@nullable.rsp"}, expected)
        End Function

        <Theory, MemberData(NameOf(Modes))>
        Public Async Function ResponseFileOnlyQuotedAsTheVbcTaskEmitsIt(mode As String, expected As NullableContextOptions) As Task
            Await AssertWorkspaceNullableAsync("ResponseFileOnlyQuoted", {("nullable.rsp", "/nullable:" & mode)}, {"-langversion:vbnext", "@""nullable.rsp"""}, expected)
        End Function

        <Theory, MemberData(NameOf(Modes))>
        Public Async Function PropertyAndResponseFileAgree(mode As String, expected As NullableContextOptions) As Task
            ' The Vbc task writes /nullable: before the response files.
            Await AssertWorkspaceNullableAsync("Both", {("nullable.rsp", "/nullable:" & mode)}, {"-langversion:vbnext", "-nullable:" & mode, "@""nullable.rsp"""}, expected)
        End Function

        <Theory>
        <InlineData("disable", "enable", NullableContextOptions.Enable)>
        <InlineData("enable", "disable", NullableContextOptions.Disable)>
        <InlineData("annotations", "warnings", NullableContextOptions.Warnings)>
        <InlineData("warnings", "annotations", NullableContextOptions.Annotations)>
        Public Async Function ConflictKeepsLaterArgumentPrecedence(propertyMode As String, responseMode As String, expected As NullableContextOptions) As Task
            ' Established precedence: the response file follows /nullable: on the Vbc command line, so it wins.
            Await AssertWorkspaceNullableAsync("Conflict", {("nullable.rsp", "/nullable:" & responseMode)}, {"-langversion:vbnext", "-nullable:" & propertyMode, "@""nullable.rsp"""}, expected)
            ' And a switch after the response file wins over it.
            Await AssertWorkspaceNullableAsync("ConflictReversed", {("nullable.rsp", "/nullable:" & propertyMode)}, {"-langversion:vbnext", "@""nullable.rsp""", "-nullable:" & responseMode}, expected)
        End Function

        <Fact>
        Public Async Function NoneDefaultsToDisable() As Task
            Await AssertWorkspaceNullableAsync("None", Nothing, {"/langversion:vbnext"}, NullableContextOptions.Disable)
        End Function

        <Theory, MemberData(NameOf(Modes))>
        Public Async Function RelativeResponseFilePathsResolveAgainstTheProjectDirectory(mode As String, expected As NullableContextOptions) As Task
            Await AssertWorkspaceNullableAsync("RelativeSubdirectory", {(Path.Combine("config", "nullable.rsp"), "/nullable:" & mode)}, {"/langversion:vbnext", "@config\nullable.rsp"}, expected)
            Await AssertWorkspaceNullableAsync("RelativeParent", {(Path.Combine("..", "shared", "nullable.rsp"), "/nullable:" & mode)}, {"/langversion:vbnext", "@..\shared\nullable.rsp"}, expected)
        End Function

        <Theory, MemberData(NameOf(Modes))>
        Public Async Function PathsWithSpaces(mode As String, expected As NullableContextOptions) As Task
            Await AssertWorkspaceNullableAsync("Project With Spaces", {(Path.Combine("rsp files", "nullable settings.rsp"), "/nullable:" & mode)}, {"/langversion:vbnext", "@""rsp files\nullable settings.rsp"""}, expected)
            Await AssertWorkspaceNullableAsync("Project With Spaces Unquoted", {(Path.Combine("rsp files", "nullable settings.rsp"), "/nullable:" & mode)}, {"/langversion:vbnext", "@rsp files\nullable settings.rsp"}, expected)
        End Function

        <Theory, MemberData(NameOf(Modes))>
        Public Async Function CommandLineStringFormSplitsAndHonorsResponseFiles(mode As String, expected As NullableContextOptions) As Task
            Dim projectDirectory = Path.Combine(_root, "String Form")
            WriteFiles(projectDirectory, {(Path.Combine("rsp files", "nullable settings.rsp"), "/nullable:" & mode)})
            Using workspace = New AdhocWorkspace()
                Dim created = Await CreateProjectAsync(workspace, projectDirectory)
                Using processor = New ProjectSystemProjectOptionsProcessor(created, workspace.Services.SolutionServices)
                    processor.SetCommandLine("-langversion:vbnext @""rsp files\nullable settings.rsp""")
                    AssertProject(workspace, created, expected)
                End Using
            End Using
        End Function

        <Fact>
        Public Async Function DesignTimeBuildArgumentsReplaceEvaluationArguments() As Task
            Dim projectDirectory = Path.Combine(_root, "Ordering")
            WriteFiles(projectDirectory, {("nullable.rsp", "/nullable:enable")})
            Using workspace = New AdhocWorkspace()
                Dim created = Await CreateProjectAsync(workspace, projectDirectory)
                Using processor = New ProjectSystemProjectOptionsProcessor(created, workspace.Services.SolutionServices)
                    ' Evaluation: CommandLineArgsForDesignTimeEvaluation with the property and the response file.
                    processor.SetCommandLine(ImmutableArray.Create("-langversion:vbnext", "-nullable:enable", "@""nullable.rsp"""))
                    AssertProject(workspace, created, NullableContextOptions.Enable)

                    ' CompileDesignTime with only the response file: replacement, still Enable through the response file.
                    processor.SetCommandLine(ImmutableArray.Create("-langversion:vbnext", "@""nullable.rsp"""))
                    AssertProject(workspace, created, NullableContextOptions.Enable)

                    ' A design-time build from stock targets (no RoslynHive) carries neither: the workspace becomes Disable.
                    ' This is the H3 symptom the CPS design-time global property correction removes.
                    processor.SetCommandLine(ImmutableArray.Create("-langversion:vbnext"))
                    AssertProject(workspace, created, NullableContextOptions.Disable)

                    ' The next design-time build with the deployed targets restores it.
                    processor.SetCommandLine(ImmutableArray.Create("-langversion:vbnext", "-nullable:enable", "@""nullable.rsp"""))
                    AssertProject(workspace, created, NullableContextOptions.Enable)
                End Using
            End Using
        End Function

        <Fact>
        Public Async Function ResponseFileContentChangeWithIdenticalArgumentsIsNotReparsed() As Task
            ' Characterization of existing behavior (finding F1-RSP-1, not changed here): the processor only reparses
            ' when the argument list changes, so editing a response file without changing the arguments leaves the
            ' earlier options in place until the arguments change or the project reloads.
            Dim projectDirectory = Path.Combine(_root, "Edit")
            WriteFiles(projectDirectory, {("nullable.rsp", "/nullable:enable")})
            Using workspace = New AdhocWorkspace()
                Dim created = Await CreateProjectAsync(workspace, projectDirectory)
                Using processor = New ProjectSystemProjectOptionsProcessor(created, workspace.Services.SolutionServices)
                    Dim arguments = ImmutableArray.Create("-langversion:vbnext", "@""nullable.rsp""")
                    processor.SetCommandLine(arguments)
                    AssertProject(workspace, created, NullableContextOptions.Enable)

                    File.WriteAllText(Path.Combine(projectDirectory, "nullable.rsp"), "/nullable:disable")
                    processor.SetCommandLine(arguments)
                    AssertProject(workspace, created, NullableContextOptions.Enable)
                End Using
            End Using
        End Function

        <Fact>
        Public Async Function OrdinaryVisualBasicIsUnchanged() As Task
            Dim projectDirectory = Path.Combine(_root, "Ordinary")
            WriteFiles(projectDirectory, Nothing)
            Using workspace = New AdhocWorkspace()
                Dim created = Await CreateProjectAsync(workspace, projectDirectory)
                Using processor = New ProjectSystemProjectOptionsProcessor(created, workspace.Services.SolutionServices)
                    processor.SetCommandLine(ImmutableArray(Of String).Empty)
                    Dim parseOptions = DirectCast(workspace.CurrentSolution.GetProject(created.Id).ParseOptions, VisualBasicParseOptions)
                    Assert.Equal(LanguageVersion.VisualBasic17_13, parseOptions.LanguageVersion)
                    Assert.Equal(LanguageVersion.VisualBasic17_13, LanguageVersion.Default.MapSpecifiedToEffectiveVersion())
                    Assert.Equal(LanguageVersion.VisualBasic17_13, LanguageVersion.Latest.MapSpecifiedToEffectiveVersion())
                    Assert.Equal(NullableContextOptions.Disable, DirectCast(workspace.CurrentSolution.GetProject(created.Id).CompilationOptions, VisualBasicCompilationOptions).NullableContext)
                End Using
            End Using
        End Function

        Private Async Function AssertWorkspaceNullableAsync(projectName As String, files As (RelativePath As String, Content As String)(), arguments As String(), expected As NullableContextOptions) As Task
            Dim projectDirectory = Path.Combine(_root, projectName, "src")
            WriteFiles(projectDirectory, files)
            Using workspace = New AdhocWorkspace()
                Dim created = Await CreateProjectAsync(workspace, projectDirectory)
                Using processor = New ProjectSystemProjectOptionsProcessor(created, workspace.Services.SolutionServices)
                    processor.SetCommandLine(ImmutableArray.Create(arguments))
                    AssertProject(workspace, created, expected)
                End Using
            End Using
        End Function

        Private Shared Sub AssertProject(workspace As Workspace, created As ProjectSystemProject, expected As NullableContextOptions)
            Dim project = workspace.CurrentSolution.GetProject(created.Id)
            Dim options = DirectCast(project.CompilationOptions, VisualBasicCompilationOptions)
            Assert.Equal(expected, options.NullableContext)
            Assert.Equal(LanguageVersion.VbNext, DirectCast(project.ParseOptions, VisualBasicParseOptions).SpecifiedLanguageVersion)

            ' What the out-of-process workspace receives: the serialized options and their checksum follow the mode.
            Dim serializer = workspace.Services.GetRequiredService(Of ISerializerService)()
            Dim checksum = serializer.CreateChecksum(options, CancellationToken.None)
            For Each other In {NullableContextOptions.Disable, NullableContextOptions.Enable, NullableContextOptions.Warnings, NullableContextOptions.Annotations}
                Dim otherChecksum = serializer.CreateChecksum(options.WithNullableContext(other), CancellationToken.None)
                If other = expected Then
                    Assert.Equal(checksum, otherChecksum)
                Else
                    Assert.NotEqual(checksum, otherChecksum)
                End If
            Next
        End Sub

        Private Shared Sub WriteFiles(projectDirectory As String, files As (RelativePath As String, Content As String)())
            System.IO.Directory.CreateDirectory(projectDirectory)
            If files Is Nothing Then
                Return
            End If

            For Each file In files
                Dim fullPath = Path.GetFullPath(Path.Combine(projectDirectory, file.RelativePath))
                System.IO.Directory.CreateDirectory(Path.GetDirectoryName(fullPath))
                System.IO.File.WriteAllText(fullPath, file.Content & Environment.NewLine)
            Next
        End Sub

        Private Shared Async Function CreateProjectAsync(workspace As Workspace, projectDirectory As String) As Task(Of ProjectSystemProject)
            Dim projectFile = Path.Combine(projectDirectory, "VbNextSmoke.vbproj")
            System.IO.File.WriteAllText(projectFile, "<Project Sdk=""Microsoft.NET.Sdk"" />")
            Dim factory = New ProjectSystemProjectFactory(
                workspace,
                New NoOpFileChangeWatcher(),
                Function(isAsync, paths) Task.CompletedTask,
                Sub(project)
                End Sub)
            Return Await factory.CreateAndAddToWorkspaceAsync(
                "VbNextSmoke",
                LanguageNames.VisualBasic,
                New ProjectSystemProjectCreationInfo With {.FilePath = projectFile},
                New ProjectSystemHostInfo(ImmutableArray(Of IAnalyzerAssemblyRedirector).Empty))
        End Function

        Private NotInheritable Class NoOpFileChangeWatcher
            Implements IFileChangeWatcher

            Public Function CreateContext(watchedDirectories As ImmutableArray(Of WatchedDirectory)) As IFileChangeContext Implements IFileChangeWatcher.CreateContext
                Return New NoOpFileChangeContext()
            End Function
        End Class

        Private NotInheritable Class NoOpFileChangeContext
            Implements IFileChangeContext

            Public Event FileChanged As EventHandler(Of FileChangedEventArgs) Implements IFileChangeContext.FileChanged

            Public Function EnqueueWatchingFile(filePath As String) As IWatchedFile Implements IFileChangeContext.EnqueueWatchingFile
                Return NoOpWatchedFile.Instance
            End Function

            Public Sub Dispose() Implements IDisposable.Dispose
            End Sub
        End Class
    End Class
End Namespace
