' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.IO
Imports Microsoft.Build.Framework
Imports TaskItem = Microsoft.Build.Utilities.TaskItem
Imports Microsoft.CodeAnalysis.BuildTasks
Imports Microsoft.CodeAnalysis.ProjectSystem
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.Workspaces.AnalyzerRedirecting
Imports Microsoft.CodeAnalysis.Workspaces.ProjectSystem
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests.WorkspaceProjectSystem
    ''' <summary>
    ''' Follows the design-time sequence that failed for the H3RspOnly fixture (IDE-3C-H3-D2-F2):
    ''' <list type="number">
    ''' <item>the real Vbc/Csc task runs as CPS runs it for a design-time build (ProvideCommandLineArgs and
    ''' SkipCompilerExecution) and produces CommandLineArgs;</item>
    ''' <item>an EMULATED copy of the Visual Studio managed project system's CommandLineArgumentFilter contract removes the
    ''' arguments it treats as redundant. This is a transcription of the filter as decompiled from
    ''' Microsoft.VisualStudio.ProjectSystem.Managed 18.13.32.61244; these tests never execute that installed Microsoft
    ''' binary;</item>
    ''' <item>the existing <see cref="ProjectSystemProjectOptionsProcessor"/> receives the evaluation-time command line and
    ''' then the design-time update, as CPSProject does;</item>
    ''' <item>the effective compilation and parse options, and the diagnostics they produce, are checked.</item>
    ''' </list>
    ''' Running the task needs the .NET host the build tasks locate, so these tests run on .NET only.
    ''' </summary>
    <UseExportProvider>
    Public NotInheritable Class DesignTimeResponseFileCompositionTests
        Implements IDisposable

        ' The H3RspOnly fixture's Program.vb, unchanged, so the line numbers match the owner's observations.
        Private Const H3Program As String = "Option Strict On

Module Program
    ' Smoke 5: hover ""FindName"" and ""found""; Quick Info should show String? for both.
    Function FindName(key As Integer) As String?
        If key = 1 Then Return ""one""
        Return Nothing
    End Function

    ' Smoke 6: the dereference below should show warning BC42512 ('value' may be Nothing) at this line, with a location.
    ' The method is never called, so the program does not throw.
    Sub ShowLength(value As String?)
        Console.WriteLine(value.Length)
    End Sub

    Sub Main()
        Dim found As String? = FindName(2)
        Console.WriteLine(If(found Is Nothing, ""found is Nothing"", found))

        ' Smoke 7: index from the end; no error or warning is expected on these lines.
        Dim stages = New List(Of String) From {""designer"", ""framework"", ""vbnext""}
        Dim last = stages(^1)
        Dim previous = stages(^2)
        Console.WriteLine(""VbNextSmoke "" & last & "" "" & previous)
    End Sub
End Module
"

        ' What the owner observed in IntelliSense for H3RspOnly (OWNER-REPORTED, IDE-3C-H3-D2-F2): code and 1-based line.
        Private Shared ReadOnly s_h3RspOnlyDisabledDiagnostics As String() = {"BC30311:6", "BC30456:13", "BC33101:12", "BC33101:17", "BC33101:5", "BC36912:18"}

        Private ReadOnly _root As String

        Public Sub New()
            _root = Path.Combine(Path.GetTempPath(), "vbnext composition " & Guid.NewGuid().ToString("N"))
            System.IO.Directory.CreateDirectory(_root)
        End Sub

        Public Sub Dispose() Implements IDisposable.Dispose
            System.IO.Directory.Delete(_root, recursive:=True)
        End Sub

        <ConditionalFact(GetType(CoreClrOnly))>
        Public Async Function H3RspOnlyWithoutExpansionReproducesTheIntelliSenseFailure() As Task
            ' The design-time arguments as they reach the workspace today: the filter removes @nullable.rsp.
            Dim result = Await RunVisualBasicAsync("H3RspOnly", nullableProperty:=Nothing, responseFile:=("nullable.rsp", "/nullable:enable"), expand:=False)
            Assert.Contains("@nullable.rsp", result.DesignTimeArguments)
            Assert.DoesNotContain("@nullable.rsp", result.FilteredArguments)
            Assert.Equal(NullableContextOptions.Enable, result.EvaluationNullable)
            Assert.Equal(NullableContextOptions.Disable, result.FinalNullable)
            AssertErrors(s_h3RspOnlyDisabledDiagnostics, result)
        End Function

        <ConditionalFact(GetType(CoreClrOnly))>
        Public Async Function H3RspOnlyWithExpansionKeepsTheResponseFileOptions() As Task
            Dim result = Await RunVisualBasicAsync("H3RspOnly", nullableProperty:=Nothing, responseFile:=("nullable.rsp", "/nullable:enable"), expand:=True)
            Assert.DoesNotContain(result.DesignTimeArguments, Function(a) a.StartsWith("@", StringComparison.Ordinal))
            Assert.Equal("/nullable:enable", result.FilteredArguments.Last())
            Assert.Equal(NullableContextOptions.Enable, result.EvaluationNullable)
            Assert.Equal(NullableContextOptions.Enable, result.FinalNullable)
            AssertErrors({}, result)
            Assert.Contains("BC42512:13", result.Warnings)
        End Function

        <ConditionalTheory(GetType(CoreClrOnly))>
        <InlineData(False)>
        <InlineData(True)>
        Public Async Function H3PropertyOnlyIsUnaffected(expand As Boolean) As Task
            Dim result = Await RunVisualBasicAsync("H3PropertyOnly", nullableProperty:="enable", responseFile:=Nothing, expand:=expand)
            Assert.Equal(NullableContextOptions.Enable, result.FinalNullable)
            AssertErrors({}, result)
            Assert.Contains("BC42512:13", result.Warnings)
        End Function

        <ConditionalTheory(GetType(CoreClrOnly))>
        <InlineData(False)>
        <InlineData(True)>
        Public Async Function VbNextSmokeBothPathsIsUnaffected(expand As Boolean) As Task
            Dim result = Await RunVisualBasicAsync("VbNextSmoke", nullableProperty:="enable", responseFile:=("nullable.rsp", "/nullable:enable"), expand:=expand)
            Assert.Equal(NullableContextOptions.Enable, result.FinalNullable)
            AssertErrors({}, result)
            Assert.Contains("BC42512:13", result.Warnings)
        End Function

        <ConditionalTheory(GetType(CoreClrOnly))>
        <InlineData("disable", "enable", NullableContextOptions.Enable)>
        <InlineData("enable", "disable", NullableContextOptions.Disable)>
        <InlineData("annotations", "warnings", NullableContextOptions.Warnings)>
        <InlineData("warnings", "annotations", NullableContextOptions.Annotations)>
        Public Async Function ConflictingPropertyAndResponseFileKeepTheCompilerPrecedence(propertyMode As String, responseMode As String, expected As NullableContextOptions) As Task
            ' The Vbc task writes the response files after /nullable:, so the response file wins, as in a real build.
            Dim result = Await RunVisualBasicAsync("Conflict", nullableProperty:=propertyMode, responseFile:=("nullable.rsp", "/nullable:" & responseMode), expand:=True)
            Assert.Equal(expected, result.FinalNullable)
            Assert.Equal(expected, result.CompilerNullable)
        End Function

        <ConditionalFact(GetType(CoreClrOnly))>
        Public Async Function CSharpResponseFileOnlyWithoutAndWithExpansion() As Task
            Dim without = Await RunCSharpAsync("CSharpRspOnly", expand:=False)
            Assert.Equal(NullableContextOptions.Disable, without.FinalNullable)
            Dim withExpansion = Await RunCSharpAsync("CSharpRspOnlyExpanded", expand:=True)
            Assert.Equal(NullableContextOptions.Enable, withExpansion.FinalNullable)
            Assert.Equal(NullableContextOptions.Enable, withExpansion.CompilerNullable)
        End Function

        ''' <summary>
        ''' IDE-3C-H3-D2-F2 review: VB response files in the project directory, in another directory and nested, with
        ''' /reference, /link, /addmodule and /analyzer names that the compiler resolves through the response file directories.
        ''' Before the expansion (pre-F2) the filter removes the '@' arguments, so none of their contents reach the workspace.
        ''' After it, the options and the /link and /addmodule arguments reach the workspace and /reference and /analyzer are
        ''' removed. In both cases the options processor creates no metadata or analyzer references from the command line
        ''' (CPS delivers them separately), so the compiler's response-file search path is never used by the workspace.
        ''' </summary>
        <ConditionalFact(GetType(CoreClrOnly))>
        Public Async Function ResponseFileDirectoryReferencesAreNotUsedByTheWorkspaceBeforeOrAfterExpansion() As Task
            Dim before = Await RunVisualBasicWithReferenceResponseFilesAsync("RspDirsBefore", expand:=False)
            Dim after = Await RunVisualBasicWithReferenceResponseFilesAsync("RspDirsAfter", expand:=True)

            Assert.Equal(2, before.DesignTimeArguments.Count(Function(a) a.StartsWith("@", StringComparison.Ordinal)))
            Assert.DoesNotContain(before.FilteredArguments, Function(a) a.StartsWith("@", StringComparison.Ordinal) OrElse a.StartsWith("/link:", StringComparison.Ordinal) OrElse a.StartsWith("/addmodule:", StringComparison.Ordinal) OrElse a.Contains("FROM_"))
            Assert.DoesNotContain("FROM_SHARED", before.FinalPreprocessorSymbols)

            Assert.DoesNotContain(after.DesignTimeArguments, Function(a) a.StartsWith("@", StringComparison.Ordinal))
            For Each expected In {"/link:LocalInterop.dll", "/link:SharedInterop.dll", "/addmodule:SharedModule.netmodule", "/addmodule:NestedModule.netmodule"}
                Assert.Contains(expected, after.FilteredArguments)
            Next
            Assert.Contains("/reference:SharedLib.dll", after.DesignTimeArguments)
            Assert.Contains("/analyzer:SharedAnalyzer.dll", after.DesignTimeArguments)
            Assert.DoesNotContain("/reference:SharedLib.dll", after.FilteredArguments)
            Assert.DoesNotContain("/analyzer:SharedAnalyzer.dll", after.FilteredArguments)
            For Each symbol In {"FROM_LOCAL", "FROM_SHARED", "FROM_NESTED"}
                Assert.Contains(symbol, after.FinalPreprocessorSymbols)
            Next

            For Each result In {before, after}
                Assert.Equal(0, result.WorkspaceMetadataReferenceCount)
                Assert.Equal(0, result.WorkspaceAnalyzerReferenceCount)
                AssertErrors({}, result)
            Next
        End Function

        ''' <summary>
        ''' Transcription of Microsoft.VisualStudio.ProjectSystem.LanguageServices.CommandLineArgumentFilter.IsRedundantArgument
        ''' (decompiled IL, ProjectSystem.Managed 18.13.32.61244). Emulation for contract tests only.
        ''' </summary>
        Friend Shared Function IsRedundantArgumentEmulated(argument As String) As Boolean
            For Each prefix In {"/reference:", "-reference:", "--reference:", "/r:", "-r:", "/analyzer:", "-analyzer:", "/a:", "-a:", "/additionalfile:", "-additionalfile:", "/analyzerconfig:", "-analyzerconfig:"}
                If argument.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) Then
                    Return True
                End If
            Next

            Return Not IsOptionEmulated(argument)
        End Function

        Private Shared Function IsOptionEmulated(argument As String) As Boolean
            If argument.Length = 0 OrElse (argument(0) <> "/"c AndAlso argument(0) <> "-"c) Then
                Return False
            End If

            If argument(0) = "-"c Then
                Return True
            End If

            Dim colon = argument.IndexOf(":"c, 1)
            Dim slash = If(colon >= 0, argument.IndexOf("/"c, 1, colon - 1), argument.IndexOf("/"c, 1))
            Return slash < 0
        End Function

        Private NotInheritable Class CompositionResult
            Public DesignTimeArguments As String()
            Public FilteredArguments As String()
            Public EvaluationNullable As NullableContextOptions
            Public FinalNullable As NullableContextOptions
            Public CompilerNullable As NullableContextOptions
            Public Errors As String()
            Public FinalPreprocessorSymbols As String()
            Public WorkspaceMetadataReferenceCount As Integer
            Public WorkspaceAnalyzerReferenceCount As Integer
            Public Warnings As String()
            Public Details As String
        End Class

        Private Async Function RunVisualBasicAsync(projectName As String, nullableProperty As String, responseFile As (Name As String, Content As String)?, expand As Boolean) As Task(Of CompositionResult)
            Dim projectDirectory = Path.Combine(_root, projectName)
            System.IO.Directory.CreateDirectory(projectDirectory)
            File.WriteAllText(Path.Combine(projectDirectory, "Program.vb"), H3Program)
            If responseFile.HasValue Then
                File.WriteAllText(Path.Combine(projectDirectory, responseFile.Value.Name), responseFile.Value.Content & Environment.NewLine)
            End If

            Dim engine = New RecordingBuildEngine()
            Dim vbc = New Vbc() With {
                .BuildEngine = engine,
                .TaskEnvironment = TaskEnvironment.CreateWithProjectDirectoryAndEnvironment(projectDirectory),
                .Sources = {New TaskItem("Program.vb")},
                .ResponseFiles = If(responseFile.HasValue, {New TaskItem(responseFile.Value.Name)}, Nothing),
                .Nullable = nullableProperty,
                .LangVersion = "vbnext",
                .TargetType = "exe",
                .RootNamespace = projectName,
                .DefineConstants = "CONFIG=""Debug"",DEBUG=-1,TRACE=-1,PLATFORM=""AnyCPU"",_MyType=""Empty"",NET=-1,NETCOREAPP=-1",
                .Imports = {"Microsoft.VisualBasic", "System", "System.Collections", "System.Collections.Generic", "System.Diagnostics", "System.Linq", "System.Xml.Linq", "System.Threading.Tasks"}.Select(Function(n) DirectCast(New TaskItem(n), ITaskItem)).ToArray(),
                .NoConfig = True,
                .OptionCompare = "Binary",
                .OptionExplicit = True,
                .OptionStrictType = "custom",
                .OptionInfer = True,
                .DisabledWarnings = "41999,42016,42017,42018,42019,42020,42021,42022,42032,42036",
                .OutputAssembly = New TaskItem(Path.Combine("obj", projectName & ".dll")),
                .ProvideCommandLineArgs = True,
                .SkipCompilerExecution = True}
            vbc.ExpandResponseFilesInCommandLineArgs = expand
            Assert.True(vbc.Execute(), String.Join(Environment.NewLine, engine.Messages))
            Dim designTime = vbc.CommandLineArgs.Select(Function(i) i.ItemSpec).ToArray()

            ' The task inputs above mirror the SDK-generated inputs captured for the live fixtures (IDE-3C-H3-D2-F2
            ' live-dtb-args), except references, analyzers and the VB runtime path, which CPS delivers separately.
            ' What CommandLineArgsForDesignTimeEvaluation holds for these projects (Microsoft.VisualBasic.Core.targets).
            Dim evaluation = "-langversion:vbnext -define:CONFIG=""Debug"",DEBUG=-1,TRACE=-1,PLATFORM=""AnyCPU""" &
                If(nullableProperty Is Nothing, "", " -nullable:" & nullableProperty) &
                If(responseFile.HasValue, " @""" & responseFile.Value.Name & """", "")

            Return Await DeliverAsync(LanguageNames.VisualBasic, projectDirectory, projectName & ".vbproj", evaluation, designTime, H3Program, "Program.vb")
        End Function

        Private Async Function RunVisualBasicWithReferenceResponseFilesAsync(projectName As String, expand As Boolean) As Task(Of CompositionResult)
            Const program As String = "Module Program
    Sub Main()
#If FROM_LOCAL AndAlso FROM_SHARED AndAlso FROM_NESTED Then
        Console.WriteLine(""all"")
#End If
    End Sub
End Module
"
            Dim projectDirectory = Path.Combine(_root, projectName)
            Dim otherDirectory = Path.Combine(_root, projectName & " shared")
            System.IO.Directory.CreateDirectory(Path.Combine(projectDirectory, "nested"))
            System.IO.Directory.CreateDirectory(otherDirectory)
            File.WriteAllText(Path.Combine(projectDirectory, "Program.vb"), program)
            File.WriteAllText(Path.Combine(projectDirectory, "local.rsp"), "/define:FROM_LOCAL=True /link:LocalInterop.dll" & Environment.NewLine)
            File.WriteAllText(Path.Combine(otherDirectory, "shared.rsp"), "/define:FROM_SHARED=True /reference:SharedLib.dll /link:SharedInterop.dll /addmodule:SharedModule.netmodule /analyzer:SharedAnalyzer.dll @" & Path.Combine("nested", "nested.rsp") & Environment.NewLine)
            File.WriteAllText(Path.Combine(projectDirectory, "nested", "nested.rsp"), "/define:FROM_NESTED=True /addmodule:NestedModule.netmodule" & Environment.NewLine)
            Dim sharedResponseFile = Path.Combine(otherDirectory, "shared.rsp")

            Dim engine = New RecordingBuildEngine()
            Dim vbc = New Vbc() With {
                .BuildEngine = engine,
                .TaskEnvironment = TaskEnvironment.CreateWithProjectDirectoryAndEnvironment(projectDirectory),
                .Sources = {New TaskItem("Program.vb")},
                .ResponseFiles = {New TaskItem("local.rsp"), New TaskItem(sharedResponseFile)},
                .LangVersion = "vbnext",
                .TargetType = "exe",
                .RootNamespace = projectName,
                .DefineConstants = "CONFIG=""Debug"",DEBUG=-1,TRACE=-1,PLATFORM=""AnyCPU"",_MyType=""Empty"",NET=-1,NETCOREAPP=-1",
                .Imports = {"Microsoft.VisualBasic", "System"}.Select(Function(n) DirectCast(New TaskItem(n), ITaskItem)).ToArray(),
                .NoConfig = True,
                .OptionInfer = True,
                .OutputAssembly = New TaskItem(Path.Combine("obj", projectName & ".dll")),
                .ProvideCommandLineArgs = True,
                .SkipCompilerExecution = True}
            vbc.ExpandResponseFilesInCommandLineArgs = expand
            Assert.True(vbc.Execute(), String.Join(Environment.NewLine, engine.Messages))
            Dim designTime = vbc.CommandLineArgs.Select(Function(i) i.ItemSpec).ToArray()
            Dim evaluation = "-langversion:vbnext @""local.rsp"" @""" & sharedResponseFile & """"
            Return Await DeliverAsync(LanguageNames.VisualBasic, projectDirectory, projectName & ".vbproj", evaluation, designTime, program, "Program.vb")
        End Function

        Private Async Function RunCSharpAsync(projectName As String, expand As Boolean) As Task(Of CompositionResult)
            Dim projectDirectory = Path.Combine(_root, projectName)
            System.IO.Directory.CreateDirectory(projectDirectory)
            Const program As String = "class C { static string? M() => null; static void Main() { System.Console.WriteLine(M()); } }"
            File.WriteAllText(Path.Combine(projectDirectory, "Program.cs"), program)
            File.WriteAllText(Path.Combine(projectDirectory, "nullable.rsp"), "/nullable:enable" & Environment.NewLine)

            Dim engine = New RecordingBuildEngine()
            Dim csc = New Csc() With {
                .BuildEngine = engine,
                .TaskEnvironment = TaskEnvironment.CreateWithProjectDirectoryAndEnvironment(projectDirectory),
                .Sources = {New TaskItem("Program.cs")},
                .ResponseFiles = {New TaskItem("nullable.rsp")},
                .TargetType = "exe",
                .OutputAssembly = New TaskItem(Path.Combine("obj", projectName & ".dll")),
                .ProvideCommandLineArgs = True,
                .SkipCompilerExecution = True}
            csc.ExpandResponseFilesInCommandLineArgs = expand
            Assert.True(csc.Execute(), String.Join(Environment.NewLine, engine.Messages))
            Dim designTime = csc.CommandLineArgs.Select(Function(i) i.ItemSpec).ToArray()

            ' Microsoft.CSharp.Core.targets does not put the response file in CommandLineArgsForDesignTimeEvaluation.
            Return Await DeliverAsync(LanguageNames.CSharp, projectDirectory, projectName & ".csproj", "-langversion:latest", designTime, program, "Program.cs")
        End Function

        Private Shared Async Function DeliverAsync(language As String, projectDirectory As String, projectFileName As String, evaluation As String, designTime As String(), source As String, sourceName As String) As Task(Of CompositionResult)
            Dim result = New CompositionResult With {.DesignTimeArguments = designTime}
            result.FilteredArguments = designTime.Where(Function(a) Not IsRedundantArgumentEmulated(a)).ToArray()

            ' The compiler's own view of the unfiltered design-time arguments, for comparison.
            Dim compilerOptions As CompilationOptions = If(language = LanguageNames.VisualBasic,
                DirectCast(VisualBasicCommandLineParser.Default.Parse(designTime, projectDirectory, sdkDirectory:=Nothing).CompilationOptions, CompilationOptions),
                Microsoft.CodeAnalysis.CSharp.CSharpCommandLineParser.Default.Parse(designTime, projectDirectory, sdkDirectory:=Nothing).CompilationOptions)
            result.CompilerNullable = compilerOptions.NullableContextOptions

            Using workspace = New AdhocWorkspace()
                Dim projectFile = Path.Combine(projectDirectory, projectFileName)
                File.WriteAllText(projectFile, "<Project Sdk=""Microsoft.NET.Sdk"" />")
                Dim factory = New ProjectSystemProjectFactory(workspace, New NoOpFileChangeWatcher(), Function(isAsync, paths) Task.CompletedTask, Sub(project)
                                                                                                                                                End Sub)
                Dim created = Await factory.CreateAndAddToWorkspaceAsync(Path.GetFileNameWithoutExtension(projectFileName), language,
                    New ProjectSystemProjectCreationInfo With {.FilePath = projectFile},
                    New ProjectSystemHostInfo(ImmutableArray(Of IAnalyzerAssemblyRedirector).Empty))

                Using processor = New ProjectSystemProjectOptionsProcessor(created, workspace.Services.SolutionServices)
                    ' CPSProjectFactory: SetOptions(CommandLineArgsForDesignTimeEvaluation), unfiltered.
                    processor.SetCommandLine(evaluation)
                    result.EvaluationNullable = workspace.CurrentSolution.GetProject(created.Id).CompilationOptions.NullableContextOptions

                    ' RoslynProjectUpdateSubscription: SetOptions(filtered design-time arguments).
                    processor.SetCommandLine(ImmutableArray.Create(result.FilteredArguments))
                    Dim project = workspace.CurrentSolution.GetProject(created.Id)
                    result.FinalNullable = project.CompilationOptions.NullableContextOptions
                    result.FinalPreprocessorSymbols = project.ParseOptions.PreprocessorSymbolNames.ToArray()
                    result.WorkspaceMetadataReferenceCount = project.MetadataReferences.Count
                    result.WorkspaceAnalyzerReferenceCount = project.AnalyzerReferences.Count

                    project = project.AddMetadataReferences(NetCoreApp.References).AddDocument(sourceName, source).Project
                    Dim compilation = Await project.GetCompilationAsync()
                    Dim diagnostics = compilation.GetDiagnostics()
                    result.Errors = diagnostics.Where(Function(d) d.Severity = DiagnosticSeverity.Error).Select(Function(d) d.Id & ":" & (d.Location.GetLineSpan().StartLinePosition.Line + 1)).OrderBy(Function(s) s, StringComparer.Ordinal).ToArray()
                    result.Warnings = diagnostics.Where(Function(d) d.Severity = DiagnosticSeverity.Warning).Select(Function(d) d.Id & ":" & (d.Location.GetLineSpan().StartLinePosition.Line + 1)).OrderBy(Function(s) s, StringComparer.Ordinal).ToArray()
                    result.Details = String.Join(Environment.NewLine, diagnostics.Select(Function(d) d.ToString())) & Environment.NewLine & "Filtered: " & String.Join(" ", result.FilteredArguments)
                End Using
            End Using

            Return result
        End Function

        Private Shared Sub AssertErrors(expected As String(), result As CompositionResult)
            Assert.True(expected.SequenceEqual(result.Errors), "Expected errors: " & String.Join(", ", expected) & Environment.NewLine & "Actual errors: " & String.Join(", ", result.Errors) & Environment.NewLine & result.Details)
        End Sub

        Private NotInheritable Class RecordingBuildEngine
            Implements IBuildEngine

            Public ReadOnly Messages As New List(Of String)

            Public ReadOnly Property ContinueOnError As Boolean Implements IBuildEngine.ContinueOnError
                Get
                    Return False
                End Get
            End Property

            Public ReadOnly Property LineNumberOfTaskNode As Integer Implements IBuildEngine.LineNumberOfTaskNode
                Get
                    Return 0
                End Get
            End Property

            Public ReadOnly Property ColumnNumberOfTaskNode As Integer Implements IBuildEngine.ColumnNumberOfTaskNode
                Get
                    Return 0
                End Get
            End Property

            Public ReadOnly Property ProjectFileOfTaskNode As String Implements IBuildEngine.ProjectFileOfTaskNode
                Get
                    Return ""
                End Get
            End Property

            Public Sub LogErrorEvent(e As BuildErrorEventArgs) Implements IBuildEngine.LogErrorEvent
                Messages.Add("error " & e.Code & ": " & e.Message)
            End Sub

            Public Sub LogWarningEvent(e As BuildWarningEventArgs) Implements IBuildEngine.LogWarningEvent
                Messages.Add("warning " & e.Code & ": " & e.Message)
            End Sub

            Public Sub LogMessageEvent(e As BuildMessageEventArgs) Implements IBuildEngine.LogMessageEvent
                Messages.Add("message: " & e.Message)
            End Sub

            Public Sub LogCustomEvent(e As CustomBuildEventArgs) Implements IBuildEngine.LogCustomEvent
                Messages.Add("custom: " & e.Message)
            End Sub

            Public Function BuildProjectFile(projectFileName As String, targetNames() As String, globalProperties As IDictionary, targetOutputs As IDictionary) As Boolean Implements IBuildEngine.BuildProjectFile
                Return False
            End Function
        End Class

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
