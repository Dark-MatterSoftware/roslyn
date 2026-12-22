' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable

Namespace Microsoft.VisualStudio.LanguageServices.VisualBasic.ProjectSystemShim
    ''' <summary>
    ''' Immutable evaluated compiler-option snapshot for one traditional Visual Basic project.
    ''' </summary>
    Friend NotInheritable Class TraditionalVisualBasicEvaluatedOptionSnapshot
        Public Shared ReadOnly Empty As New TraditionalVisualBasicEvaluatedOptionSnapshot(
            configurationIdentity:="",
            projectFilePath:="",
            projectDirectory:="",
            langVersion:="",
            nullable:="",
            compilerResponseFile:="",
            watchedFiles:=ImmutableArray(Of String).Empty)

        Public Sub New(
            configurationIdentity As String,
            projectFilePath As String,
            projectDirectory As String,
            langVersion As String,
            nullable As String,
            compilerResponseFile As String,
            watchedFiles As ImmutableArray(Of String))

            Me.ConfigurationIdentity = If(configurationIdentity, "")
            Me.ProjectFilePath = If(projectFilePath, "")
            Me.ProjectDirectory = If(projectDirectory, "")
            Me.LangVersion = If(langVersion, "")
            Me.Nullable = If(nullable, "")
            Me.CompilerResponseFile = If(compilerResponseFile, "")
            Me.WatchedFiles = If(watchedFiles.IsDefault, ImmutableArray(Of String).Empty, watchedFiles)
        End Sub

        Public ReadOnly Property ConfigurationIdentity As String
        Public ReadOnly Property ProjectFilePath As String
        Public ReadOnly Property ProjectDirectory As String
        Public ReadOnly Property LangVersion As String
        Public ReadOnly Property Nullable As String
        Public ReadOnly Property CompilerResponseFile As String
        Public ReadOnly Property WatchedFiles As ImmutableArray(Of String)

        Public ReadOnly Property HasOverlay As Boolean
            Get
                Return LangVersion.Length > 0 OrElse Nullable.Length > 0 OrElse CompilerResponseFile.Length > 0
            End Get
        End Property
    End Class
End Namespace
