' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.UnitTests
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.CommandLine.UnitTests

    ''' <summary>
    ''' VB.Next nullable analysis of constructor instance initializers once recursed without bound and terminated the
    ''' compiler with a stack overflow, which cannot be caught. These cases therefore run the built compiler in a child
    ''' process, so a regression fails the test instead of terminating the test run.
    ''' </summary>
    Public Class NullableConstructorInitializerProcessTests
        Inherits BasicTestBase

        Private Shared ReadOnly s_basicCompilerExecutable As String = Path.Combine(
            Path.GetDirectoryName(GetType(NullableConstructorInitializerProcessTests).Assembly.Location),
            Path.Combine("dependency", "vbc.exe"))

        Private Const References As String = "/r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Configuration.dll /r:System.Deployment.dll"
        Private Const EmptyMy As String = "/define:_MYTYPE=\""Empty\"""

        Private Const EmptyClass As String = "
Class Customer
End Class
"

        Private Const FieldInitializer As String = "
Class Provider
    Public Sub New()
    End Sub

    Private ReadOnly sb As New System.Text.StringBuilder()
End Class
"

        Private Const PropertyInitializer As String = "
Class Provider
    Public Sub New()
    End Sub

    Public ReadOnly Property Items As New System.Collections.Generic.List(Of String)()
End Class
"

        <ConditionalTheory(GetType(WindowsOnly))>
        <InlineData("enable", False)>
        <InlineData("warnings", False)>
        <InlineData("enable", True)>
        Public Sub GeneratedMyLibrary_CompilesInChildProcess(nullable As String, console As Boolean)
            ' The generated My template's ThreadSafeObjectProvider(Of T) has an explicit constructor and, for a
            ' library, an instance field initialized As New.
            Dim myType = If(console, "/define:_MYTYPE=\""Console\""", "")
            VerifyChildCompilation(EmptyClass, $"/nullable:{nullable} {myType} /t:library")
        End Sub

        <ConditionalFact(GetType(WindowsOnly))>
        Public Sub UserFieldInitializer_CompilesInChildProcess()
            VerifyChildCompilation(FieldInitializer, $"/nullable:enable {EmptyMy} /t:library")
        End Sub

        <ConditionalFact(GetType(WindowsOnly))>
        Public Sub UserAutoPropertyInitializer_CompilesInChildProcess()
            VerifyChildCompilation(PropertyInitializer, $"/nullable:enable {EmptyMy} /t:library")
        End Sub

        <ConditionalFact(GetType(WindowsOnly))>
        Public Sub NullableDirective_CompilesInChildProcess()
            VerifyChildCompilation("#Nullable Enable" & vbCrLf & FieldInitializer, $"{EmptyMy} /t:library")
        End Sub

        Private Sub VerifyChildCompilation(source As String, options As String)
            Dim directory = Temp.CreateDirectory()
            Dim file = directory.CreateFile("a.vb").WriteAllText(source)
            Dim arguments = $"/nologo /noconfig /preferreduilang:en /langversion:vbnext {References} {options} /out:{Path.Combine(directory.Path, "a.dll")} ""{file.Path}"""
            Dim result = ProcessUtilities.Run(s_basicCompilerExecutable, arguments, workingDirectory:=directory.Path)
            Dim description = $"{s_basicCompilerExecutable} {arguments}{Environment.NewLine}exit 0x{result.ExitCode:X8}{Environment.NewLine}{result}"

            Assert.False(result.Output.Contains("StackOverflow") OrElse result.Errors.Contains("StackOverflow"), description)
            Assert.True(result.ExitCode = 0, description)
            Assert.True(result.Errors.Length = 0, description)
            Assert.DoesNotContain(": error ", result.Output)
        End Sub
    End Class

End Namespace
