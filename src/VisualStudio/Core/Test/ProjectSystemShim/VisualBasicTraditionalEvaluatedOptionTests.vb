' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Diagnostics
Imports System.IO
Imports System.Reflection
Imports System.Text
Imports System.Threading
Imports Microsoft.CodeAnalysis
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic
Imports Microsoft.VisualStudio.LanguageServices.CSharp.ProjectSystemShim
Imports Microsoft.VisualStudio.LanguageServices.Implementation.ProjectSystem.Legacy
Imports Microsoft.VisualStudio.LanguageServices.UnitTests.CSharpHelpers
Imports Microsoft.VisualStudio.LanguageServices.UnitTests.ProjectSystemShim.Framework
Imports Microsoft.VisualStudio.LanguageServices.UnitTests.ProjectSystemShim.VisualBasicHelpers
Imports Microsoft.VisualStudio.LanguageServices.VisualBasic.ProjectSystemShim
Imports Microsoft.VisualStudio.Shell.Interop
Imports Roslyn.Test.Utilities

Namespace Microsoft.VisualStudio.LanguageServices.UnitTests.ProjectSystemShim
    <[UseExportProvider]>
    <Trait(Traits.Feature, Traits.Features.ProjectSystemShims)>
    Public Class VisualBasicTraditionalEvaluatedOptionTests
        <WpfFact>
        Public Sub VbNextWithNullableResponseFile()
            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "VbNextRsp")
                Dim projectDirectory = GetProjectDirectory(hierarchy)
                File.WriteAllText(Path.Combine(projectDirectory, "nullable.rsp"), "/nullable:enable" & vbCrLf)
                hierarchy.SetBuildProperty("LangVersion", "vbnext")
                hierarchy.SetBuildProperty("CompilerResponseFile", "nullable.rsp")

                Dim project = CreateVisualBasicProject(environment, "VbNextRsp", hierarchy)
                project.SetCompilerOptions(CreateMinimalCompilerOptions(project))

                AssertWorkspace(environment, LanguageVersion.VbNext, NullableContextOptions.Enable)
                project.Disconnect()
                File.Delete(Path.Combine(projectDirectory, "nullable.rsp"))
            End Using
        End Sub

        <WpfFact>
        Public Sub VbNextWithoutNullableConfiguration()
            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "VbNextOnly")
                hierarchy.SetBuildProperty("LangVersion", "vbnext")

                Dim project = CreateVisualBasicProject(environment, "VbNextOnly", hierarchy)
                project.SetCompilerOptions(CreateMinimalCompilerOptions(project))

                AssertWorkspace(environment, LanguageVersion.VbNext, NullableContextOptions.Disable)
                project.Disconnect()
            End Using
        End Sub

        <WpfFact>
        Public Sub VisualBasic1713AndDefaultLatestStayOn1713()
            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "Vb1713")
                hierarchy.SetBuildProperty("LangVersion", "17.13")

                Dim project = CreateVisualBasicProject(environment, "Vb1713", hierarchy)
                Dim host = DirectCast(project, Implementation.ProjectSystem.Interop.ICompilerOptionsHostObject)
                Dim supported As Boolean
                host.SetCompilerOptions("/langversion:17.13", supported)

                AssertWorkspace(environment, LanguageVersion.VisualBasic17_13, NullableContextOptions.Disable)
                project.Disconnect()
            End Using

            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "VbDefault")
                hierarchy.SetBuildProperty("LangVersion", "default")

                Dim project = CreateVisualBasicProject(environment, "VbDefault", hierarchy)
                project.SetCompilerOptions(CreateMinimalCompilerOptions(project))

                Dim options = GetParseOptions(environment)
                Assert.Equal(LanguageVersion.Default.MapSpecifiedToEffectiveVersion(), options.LanguageVersion)
                Assert.Equal(LanguageVersion.VisualBasic17_13, options.LanguageVersion)
                Assert.Equal(NullableContextOptions.Disable, GetCompilationOptions(environment).NullableContext)
                project.Disconnect()
            End Using

            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "VbLatest")
                hierarchy.SetBuildProperty("LangVersion", "latest")

                Dim project = CreateVisualBasicProject(environment, "VbLatest", hierarchy)
                project.SetCompilerOptions(CreateMinimalCompilerOptions(project))

                Dim options = GetParseOptions(environment)
                Assert.Equal(LanguageVersion.Latest, options.SpecifiedLanguageVersion)
                Assert.Equal(LanguageVersion.VisualBasic17_13, options.LanguageVersion)
                project.Disconnect()
            End Using
        End Sub

        <WpfFact>
        Public Sub ConditionalAndImportedPropertiesReachTheWorkspace()
            Dim root = CreateTempDirectory()
            Try
                Dim imported = Path.Combine(root, "imported.props")
                File.WriteAllText(imported,
"<Project>
  <PropertyGroup>
    <LangVersion>vbnext</LangVersion>
    <CompilerResponseFile>nullable.rsp</CompilerResponseFile>
  </PropertyGroup>
</Project>")
                File.WriteAllText(Path.Combine(root, "nullable.rsp"), "/nullable:enable" & vbCrLf)

                Dim projectFile = Path.Combine(root, "Imported.vbproj")
                File.WriteAllText(projectFile,
"<Project>
  <Import Project=""imported.props"" />
  <PropertyGroup Condition=""'$(Configuration)|$(Platform)' == 'Release|AnyCPU'"">
    <LangVersion>15.5</LangVersion>
    <CompilerResponseFile></CompilerResponseFile>
  </PropertyGroup>
</Project>")

                Dim debugLang = EvaluateProperty(projectFile, "LangVersion", "Debug", "AnyCPU")
                Dim debugRsp = EvaluateProperty(projectFile, "CompilerResponseFile", "Debug", "AnyCPU")
                Dim releaseLang = EvaluateProperty(projectFile, "LangVersion", "Release", "AnyCPU")
                Dim releaseRsp = EvaluateProperty(projectFile, "CompilerResponseFile", "Release", "AnyCPU")

                Assert.Equal("vbnext", debugLang)
                Assert.Equal("nullable.rsp", debugRsp)
                Assert.Equal("15.5", releaseLang)
                Assert.True(String.IsNullOrEmpty(releaseRsp))

                Using environment = New TestEnvironment()
                    Dim hierarchy = CreateHierarchy(environment, "Imported")
                    Dim projectDirectory = GetProjectDirectory(hierarchy)
                    File.WriteAllText(Path.Combine(projectDirectory, "nullable.rsp"), "/nullable:enable" & vbCrLf)
                    hierarchy.SetBuildProperty("LangVersion", debugLang, "Debug|AnyCPU")
                    hierarchy.SetBuildProperty("CompilerResponseFile", debugRsp, "Debug|AnyCPU")
                    hierarchy.SetBuildProperty("LangVersion", releaseLang, "Release|AnyCPU")
                    hierarchy.SetBuildProperty("CompilerResponseFile", If(releaseRsp, ""), "Release|AnyCPU")

                    Dim project = CreateVisualBasicProject(environment, "Imported", hierarchy)
                    project.SetCompilerOptions(CreateMinimalCompilerOptions(project))
                    AssertWorkspace(environment, LanguageVersion.VbNext, NullableContextOptions.Enable)

                    hierarchy.SetBuildProperty("Configuration", "Release")
                    hierarchy.SetBuildProperty("Platform", "AnyCPU")
                    hierarchy.FireRootPropertyChanged()
                    project.SetCompilerOptions(CreateMinimalCompilerOptions(project))
                    AssertWorkspace(environment, LanguageVersion.VisualBasic15_5, NullableContextOptions.Disable)

                    project.Disconnect()
                    File.Delete(Path.Combine(projectDirectory, "nullable.rsp"))
                End Using
            Finally
                Directory.Delete(root, recursive:=True)
            End Try
        End Sub

        <WpfFact>
        Public Sub ResponseFileWinsOverNullableProperty()
            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "Conflict")
                Dim projectDirectory = GetProjectDirectory(hierarchy)
                File.WriteAllText(Path.Combine(projectDirectory, "nullable.rsp"), "/nullable:enable" & vbCrLf)
                hierarchy.SetBuildProperty("LangVersion", "vbnext")
                hierarchy.SetBuildProperty("Nullable", "disable")
                hierarchy.SetBuildProperty("CompilerResponseFile", "nullable.rsp")

                Dim project = CreateVisualBasicProject(environment, "Conflict", hierarchy)
                project.SetCompilerOptions(CreateMinimalCompilerOptions(project))
                AssertWorkspace(environment, LanguageVersion.VbNext, NullableContextOptions.Enable)

                File.WriteAllText(Path.Combine(projectDirectory, "nullable.rsp"), "/nullable:enable" & vbCrLf & "/nullable:warnings" & vbCrLf)
                hierarchy.FireRootPropertyChanged()
                project.SetCompilerOptions(CreateMinimalCompilerOptions(project))
                Assert.Equal(NullableContextOptions.Warnings, GetCompilationOptions(environment).NullableContext)

                project.Disconnect()
                File.Delete(Path.Combine(projectDirectory, "nullable.rsp"))
            End Using
        End Sub

        <WpfFact>
        Public Sub EmptyEvaluatedPropertiesPreserveHostSuppliedOptions()
            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "HostPreserve")
                Dim project = CreateVisualBasicProject(environment, "HostPreserve", hierarchy)
                Dim host = DirectCast(project, Implementation.ProjectSystem.Interop.ICompilerOptionsHostObject)
                Dim supported As Boolean
                host.SetCompilerOptions("/langversion:15.5 /nullable:warnings", supported)

                AssertWorkspace(environment, LanguageVersion.VisualBasic15_5, NullableContextOptions.Warnings)
                project.Disconnect()
            End Using
        End Sub

        <WpfFact>
        Public Sub SnapshotIsReusedUntilInvalidated()
            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "Snapshot")
                hierarchy.SetBuildProperty("LangVersion", "vbnext")

                Dim project = CreateVisualBasicProject(environment, "Snapshot", hierarchy)
                project.SetCompilerOptions(CreateMinimalCompilerOptions(project))
                Assert.Equal(LanguageVersion.VbNext, GetParseOptions(environment).SpecifiedLanguageVersion)

                hierarchy.SetBuildProperty("LangVersion", "15.5")
                project.AddImport("System")
                Assert.Equal(LanguageVersion.VbNext, GetParseOptions(environment).SpecifiedLanguageVersion)

                hierarchy.FireRootPropertyChanged()
                Assert.Equal(LanguageVersion.VisualBasic15_5, GetParseOptions(environment).SpecifiedLanguageVersion)

                project.Disconnect()
            End Using
        End Sub

        <WpfFact>
        Public Sub RemovedOverlayRestoresHostOptions()
            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "Stale")
                Dim projectDirectory = GetProjectDirectory(hierarchy)
                File.WriteAllText(Path.Combine(projectDirectory, "nullable.rsp"), "/nullable:enable" & vbCrLf)
                hierarchy.SetBuildProperty("LangVersion", "vbnext")
                hierarchy.SetBuildProperty("CompilerResponseFile", "nullable.rsp")

                Dim project = CreateVisualBasicProject(environment, "Stale", hierarchy)
                Dim host = DirectCast(project, Implementation.ProjectSystem.Interop.ICompilerOptionsHostObject)
                Dim supported As Boolean
                host.SetCompilerOptions("/langversion:15.5 /nullable:warnings", supported)
                AssertWorkspace(environment, LanguageVersion.VbNext, NullableContextOptions.Enable)

                hierarchy.RemoveBuildProperty("LangVersion")
                hierarchy.RemoveBuildProperty("CompilerResponseFile")
                hierarchy.FireRootPropertyChanged()
                host.SetCompilerOptions("/langversion:15.5 /nullable:warnings", supported)
                AssertWorkspace(environment, LanguageVersion.VisualBasic15_5, NullableContextOptions.Warnings)

                project.Disconnect()
                File.Delete(Path.Combine(projectDirectory, "nullable.rsp"))
            End Using
        End Sub

        <WpfFact>
        Public Async Function ResponseFileModificationAndRemoval() As Task
            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "RspWatch")
                Dim projectDirectory = GetProjectDirectory(hierarchy)
                Dim responseFile = Path.Combine(projectDirectory, "nullable.rsp")
                File.WriteAllText(responseFile, "/nullable:enable" & vbCrLf)
                hierarchy.SetBuildProperty("LangVersion", "vbnext")
                hierarchy.SetBuildProperty("CompilerResponseFile", "nullable.rsp")

                Dim project = CreateVisualBasicProject(environment, "RspWatch", hierarchy)
                project.SetCompilerOptions(CreateMinimalCompilerOptions(project))
                Assert.Equal(NullableContextOptions.Enable, GetCompilationOptions(environment).NullableContext)
                Await environment.GetFileChangeServiceAsync()

                File.WriteAllText(responseFile, "/nullable:disable" & vbCrLf)
                Await environment.RaiseFileChangeAsync(responseFile)
                Assert.Equal(NullableContextOptions.Disable, GetCompilationOptions(environment).NullableContext)

                hierarchy.RemoveBuildProperty("CompilerResponseFile")
                hierarchy.FireRootPropertyChanged()
                Assert.Equal(NullableContextOptions.Disable, GetCompilationOptions(environment).NullableContext)
                Assert.Equal(LanguageVersion.VbNext, GetParseOptions(environment).SpecifiedLanguageVersion)

                project.Disconnect()
                File.Delete(responseFile)
            End Using
        End Function

        <WpfFact>
        Public Sub ProjectReloadRestoresEvaluatedOptions()
            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "Reload")
                Dim projectDirectory = GetProjectDirectory(hierarchy)
                File.WriteAllText(Path.Combine(projectDirectory, "nullable.rsp"), "/nullable:enable" & vbCrLf)
                hierarchy.SetBuildProperty("LangVersion", "vbnext")
                hierarchy.SetBuildProperty("CompilerResponseFile", "nullable.rsp")

                Dim project = CreateVisualBasicProject(environment, "Reload", hierarchy)
                project.SetCompilerOptions(CreateMinimalCompilerOptions(project))
                AssertWorkspace(environment, LanguageVersion.VbNext, NullableContextOptions.Enable)
                project.Disconnect()

                Dim reloaded = CreateVisualBasicProject(environment, "Reload", hierarchy)
                reloaded.SetCompilerOptions(CreateMinimalCompilerOptions(reloaded))
                AssertWorkspace(environment, LanguageVersion.VbNext, NullableContextOptions.Enable)
                reloaded.Disconnect()
                File.Delete(Path.Combine(projectDirectory, "nullable.rsp"))
            End Using
        End Sub

        <WpfFact>
        Public Async Function ProjectDisposalStopsWatchers() As Task
            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "Dispose")
                Dim projectDirectory = GetProjectDirectory(hierarchy)
                Dim responseFile = Path.Combine(projectDirectory, "nullable.rsp")
                File.WriteAllText(responseFile, "/nullable:enable" & vbCrLf)
                hierarchy.SetBuildProperty("LangVersion", "vbnext")
                hierarchy.SetBuildProperty("CompilerResponseFile", "nullable.rsp")

                Dim project = CreateVisualBasicProject(environment, "Dispose", hierarchy)
                Try
                    project.SetCompilerOptions(CreateMinimalCompilerOptions(project))
                    Assert.Equal(NullableContextOptions.Enable, GetCompilationOptions(environment).NullableContext)
                    Await environment.GetFileChangeServiceAsync()

                    project.Disconnect()
                    Assert.Empty(environment.Workspace.CurrentSolution.ProjectIds)

                    Dim watcherDisposed = False
                    Try
                        Await environment.RaiseFileChangeAsync(responseFile)
                    Catch ex As InvalidOperationException
                        watcherDisposed = True
                    End Try

                    Assert.True(watcherDisposed)
                Finally
                    If File.Exists(responseFile) Then
                        File.Delete(responseFile)
                    End If
                End Try
            End Using
        End Function

        <WpfFact>
        Public Sub RenameProjectUpdatesDisplayName()
            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "Rename")
                Dim project = CreateVisualBasicProject(environment, "Rename", hierarchy)
                project.SetCompilerOptions(CreateMinimalCompilerOptions(project))

                Assert.Equal("Rename", environment.Workspace.CurrentSolution.Projects.Single().Name)

                hierarchy.RenameProject("Rename2")

                Assert.Equal("Rename2", environment.Workspace.CurrentSolution.Projects.Single().Name)
                project.Disconnect()
            End Using
        End Sub

        <WpfFact>
        Public Sub ProjectFilePathChangeUpdatesWorkspaceAndResponseFileResolution()
            Dim movedRoot = CreateTempDirectory()
            Try
                Using environment = New TestEnvironment()
                    Dim hierarchy = CreateHierarchy(environment, "PathChange")
                    Dim originalDirectory = GetProjectDirectory(hierarchy)
                    Dim originalResponseFile = Path.Combine(originalDirectory, "nullable.rsp")
                    Try
                        File.WriteAllText(originalResponseFile, "/nullable:enable" & vbCrLf)
                        File.WriteAllText(Path.Combine(movedRoot, "nullable.rsp"), "/nullable:disable" & vbCrLf)
                        hierarchy.SetBuildProperty("LangVersion", "vbnext")
                        hierarchy.SetBuildProperty("CompilerResponseFile", "nullable.rsp")

                        Dim project = CreateVisualBasicProject(environment, "PathChange", hierarchy)
                        project.SetCompilerOptions(CreateMinimalCompilerOptions(project))
                        AssertWorkspace(environment, LanguageVersion.VbNext, NullableContextOptions.Enable)

                        Dim movedProjectFile = Path.Combine(movedRoot, "PathChange.vbproj")
                        File.WriteAllText(movedProjectFile, "<Project></Project>")
                        hierarchy.SetProjectFilePath(movedProjectFile)

                        Dim workspaceProject = environment.Workspace.CurrentSolution.Projects.Single()
                        Assert.Equal(movedProjectFile, workspaceProject.FilePath)
                        Assert.Equal(NullableContextOptions.Disable, GetCompilationOptions(environment).NullableContext)
                        Assert.Equal(LanguageVersion.VbNext, GetParseOptions(environment).SpecifiedLanguageVersion)

                        project.Disconnect()
                    Finally
                        If File.Exists(originalResponseFile) Then
                            File.Delete(originalResponseFile)
                        End If
                    End Try
                End Using
            Finally
                If Directory.Exists(movedRoot) Then
                    Directory.Delete(movedRoot, recursive:=True)
                End If
            End Try
        End Sub

        <WpfFact>
        Public Sub HierarchyChangeInvalidatesSnapshot()
            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "HierarchyInvalidate")
                hierarchy.SetBuildProperty("LangVersion", "vbnext")

                Dim project = CreateVisualBasicProject(environment, "HierarchyInvalidate", hierarchy)
                project.SetCompilerOptions(CreateMinimalCompilerOptions(project))
                Assert.Equal(LanguageVersion.VbNext, GetParseOptions(environment).SpecifiedLanguageVersion)

                hierarchy.SetBuildProperty("LangVersion", "15.5")
                project.AddImport("System")
                Assert.Equal(LanguageVersion.VbNext, GetParseOptions(environment).SpecifiedLanguageVersion)

                hierarchy.RenameProject("HierarchyInvalidate2")
                Assert.Equal(LanguageVersion.VisualBasic15_5, GetParseOptions(environment).SpecifiedLanguageVersion)
                Assert.Equal("HierarchyInvalidate2", environment.Workspace.CurrentSolution.Projects.Single().Name)

                project.Disconnect()
            End Using
        End Sub

        <WpfFact>
        Public Sub CSharpRenamePreservesHierarchyEventBehavior()
            Using environment = New TestEnvironment()
                Dim project = CreateCSharpProject(environment, "CSharpRename")
                Dim hierarchy = DirectCast(project.Hierarchy, MockHierarchy)

                Assert.Equal("CSharpRename", environment.Workspace.CurrentSolution.Projects.Single().Name)

                hierarchy.RenameProject("CSharpRename2")

                Assert.Equal("CSharpRename2", environment.Workspace.CurrentSolution.Projects.Single().Name)
                project.Disconnect()
            End Using
        End Sub

        <WpfFact>
        Public Sub VisualBasicProjectKeepsBaseHierarchyEventDispatch()
            Dim map = GetType(VisualBasicProject).GetInterfaceMap(GetType(IVsHierarchyEvents))
            For i = 0 To map.InterfaceMethods.Length - 1
                Assert.Equal(GetType(AbstractLegacyProject), map.TargetMethods(i).DeclaringType)
            Next
        End Sub

        <WpfFact>
        Public Sub EvaluatedPropertyReadsStayOnTheUiThread()
            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "UiThread")
                hierarchy.SetBuildProperty("LangVersion", "vbnext")

                Dim project = CreateVisualBasicProject(environment, "UiThread", hierarchy)
                project.SetCompilerOptions(CreateMinimalCompilerOptions(project))
                Assert.Equal(LanguageVersion.VbNext, GetParseOptions(environment).SpecifiedLanguageVersion)

                Dim uiThreadId = Thread.CurrentThread.ManagedThreadId
                Assert.NotEmpty(hierarchy.PropertyAccessThreadIds)
                For Each threadId In hierarchy.PropertyAccessThreadIds
                    Assert.Equal(uiThreadId, threadId)
                Next

                project.Disconnect()
            End Using
        End Sub

        <WpfFact>
        Public Sub HierarchyEventsAfterDisconnectAreIgnored()
            Using environment = New TestEnvironment()
                Dim hierarchy = CreateHierarchy(environment, "DisconnectEvents")
                hierarchy.SetBuildProperty("LangVersion", "vbnext")

                Dim project = CreateVisualBasicProject(environment, "DisconnectEvents", hierarchy)
                project.SetCompilerOptions(CreateMinimalCompilerOptions(project))
                project.Disconnect()

                Assert.Empty(environment.Workspace.CurrentSolution.ProjectIds)
                hierarchy.SetBuildProperty("LangVersion", "15.5")
                hierarchy.FireRootPropertyChanged()
                Assert.Empty(environment.Workspace.CurrentSolution.ProjectIds)
            End Using
        End Sub

        Private Shared Function CreateHierarchy(environment As TestEnvironment, projectName As String) As MockHierarchy
            Return DirectCast(environment.CreateHierarchy(projectName, Path.GetTempPath(), Nothing, "VB"), MockHierarchy)
        End Function

        Private Shared Function GetProjectDirectory(hierarchy As MockHierarchy) As String
            Dim projectFile As String = Nothing
            hierarchy.GetCanonicalName(CUInt(VSConstants.VSITEMID.Root), projectFile)
            Return Path.GetDirectoryName(projectFile)
        End Function

        Private Shared Sub AssertWorkspace(environment As TestEnvironment, languageVersion As LanguageVersion, nullableContext As NullableContextOptions)
            Dim parseOptions = GetParseOptions(environment)
            Assert.Equal(languageVersion, parseOptions.SpecifiedLanguageVersion)
            Assert.Equal(nullableContext, GetCompilationOptions(environment).NullableContext)
        End Sub

        Private Shared Function GetParseOptions(environment As TestEnvironment) As VisualBasicParseOptions
            Return DirectCast(environment.Workspace.CurrentSolution.Projects.Single().ParseOptions, VisualBasicParseOptions)
        End Function

        Private Shared Function GetCompilationOptions(environment As TestEnvironment) As VisualBasicCompilationOptions
            Return DirectCast(environment.Workspace.CurrentSolution.Projects.Single().CompilationOptions, VisualBasicCompilationOptions)
        End Function

        Private Shared Function CreateTempDirectory() As String
            Dim directory = Path.Combine(Path.GetTempPath(), "vbnext-eval-" & Guid.NewGuid().ToString("N"))
            System.IO.Directory.CreateDirectory(directory)
            Return directory
        End Function

        Private Shared Function EvaluateProperty(projectFile As String, propertyName As String, configuration As String, platform As String) As String
            Dim startInfo As New ProcessStartInfo With {
                .FileName = "dotnet",
                .Arguments = "msbuild """ & projectFile & """ -nologo -getProperty:" & propertyName & " -p:Configuration=" & configuration & " -p:Platform=" & platform,
                .RedirectStandardOutput = True,
                .RedirectStandardError = True,
                .UseShellExecute = False,
                .CreateNoWindow = True
            }

            Dim msbuildProcess As Process = Process.Start(startInfo)
            Try
                Dim output = msbuildProcess.StandardOutput.ReadToEnd()
                Dim errorText = msbuildProcess.StandardError.ReadToEnd()
                msbuildProcess.WaitForExit()
                Assert.True(msbuildProcess.ExitCode = 0, errorText & output)
                Return output.Trim()
            Finally
                msbuildProcess.Dispose()
            End Try
        End Function
    End Class
End Namespace
