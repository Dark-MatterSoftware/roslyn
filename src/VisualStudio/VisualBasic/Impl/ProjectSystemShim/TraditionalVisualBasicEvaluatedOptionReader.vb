' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.IO
Imports Microsoft.VisualStudio.Shell
Imports Microsoft.VisualStudio.Shell.Interop

Namespace Microsoft.VisualStudio.LanguageServices.VisualBasic.ProjectSystemShim
    ''' <summary>
    ''' Reads evaluated traditional-project properties from the Visual Studio project-system
    ''' <see cref="IVsBuildPropertyStorage"/> service. This does not load an MSBuild project.
    ''' </summary>
    Friend NotInheritable Class TraditionalVisualBasicEvaluatedOptionReader
        Private Sub New()
        End Sub

        Public Shared Function ReadConfigurationIdentity(hierarchy As IVsHierarchy) As String
            Dim storage = TryCast(hierarchy, IVsBuildPropertyStorage)
            If storage Is Nothing Then
                Return ""
            End If

            Dim configuration = ReadProperty(storage, "Configuration", Nothing)
            Dim platform = ReadProperty(storage, "Platform", Nothing)
            If configuration.Length = 0 OrElse platform.Length = 0 Then
                Return ""
            End If

            Return configuration & "|" & platform
        End Function

        Public Shared Function Read(hierarchy As IVsHierarchy, projectFilePath As String) As TraditionalVisualBasicEvaluatedOptionSnapshot
            Dim storage = TryCast(hierarchy, IVsBuildPropertyStorage)
            If storage Is Nothing Then
                Return TraditionalVisualBasicEvaluatedOptionSnapshot.Empty
            End If

            Try
                Dim configurationIdentity = ReadConfigurationIdentity(hierarchy)
                Dim configurationName = If(configurationIdentity.Length = 0, Nothing, configurationIdentity)
                Dim projectDirectory = ReadProperty(storage, "MSBuildProjectDirectory", configurationName)
                If projectDirectory.Length = 0 AndAlso Not String.IsNullOrEmpty(projectFilePath) Then
                    projectDirectory = Path.GetDirectoryName(projectFilePath)
                End If

                Dim langVersion = ReadProperty(storage, "LangVersion", configurationName)
                Dim nullable = ReadProperty(storage, "Nullable", configurationName)
                Dim compilerResponseFile = ReadProperty(storage, "CompilerResponseFile", configurationName)
                Dim watchedFiles = CollectWatchedFiles(storage, configurationName, projectFilePath, projectDirectory, compilerResponseFile)

                Return New TraditionalVisualBasicEvaluatedOptionSnapshot(
                    configurationIdentity,
                    projectFilePath,
                    projectDirectory,
                    langVersion,
                    nullable,
                    compilerResponseFile,
                    watchedFiles)
            Catch ex As Exception
                Return TraditionalVisualBasicEvaluatedOptionSnapshot.Empty
            End Try
        End Function

        Private Shared Function ReadProperty(storage As IVsBuildPropertyStorage, propertyName As String, configurationName As String) As String
            Dim value As String = Nothing
            If ErrorHandler.Failed(storage.GetPropertyValue(propertyName, configurationName, CUInt(_PersistStorageType.PST_PROJECT_FILE), value)) Then
                Return ""
            End If

            Return If(value, "").Trim()
        End Function

        Private Shared Function CollectWatchedFiles(
            storage As IVsBuildPropertyStorage,
            configurationName As String,
            projectFilePath As String,
            projectDirectory As String,
            compilerResponseFile As String) As ImmutableArray(Of String)

            Dim builder = ImmutableArray.CreateBuilder(Of String)()
            AddWatchedFile(builder, projectFilePath)

            Dim allProjects = ReadProperty(storage, "MSBuildAllProjects", configurationName)
            If allProjects.Length > 0 Then
                For Each entry In allProjects.Split(";"c)
                    AddWatchedFile(builder, entry.Trim())
                Next
            End If

            If compilerResponseFile.Length > 0 AndAlso Not String.IsNullOrEmpty(projectDirectory) Then
                Dim responseFilePath = compilerResponseFile
                If Not Path.IsPathRooted(responseFilePath) Then
                    responseFilePath = Path.Combine(projectDirectory, responseFilePath)
                End If

                AddWatchedFile(builder, responseFilePath)
            End If

            Return builder.ToImmutable()
        End Function

        Private Shared Sub AddWatchedFile(builder As ImmutableArray(Of String).Builder, filePath As String)
            If String.IsNullOrEmpty(filePath) Then
                Return
            End If

            For Each existing In builder
                If String.Equals(existing, filePath, StringComparison.OrdinalIgnoreCase) Then
                    Return
                End If
            Next

            builder.Add(filePath)
        End Sub
    End Class
End Namespace
