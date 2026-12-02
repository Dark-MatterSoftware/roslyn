' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Generic
Imports System.IO
Imports System.Linq
Imports System.Reflection.Metadata
Imports System.Reflection.PortableExecutable
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.UnitTests
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.CommandLine.UnitTests

    ''' <summary>
    ''' IDE-2K.1: the built compiler, the actual embedded My template, and the real .NET Framework Web and Windows
    ''' Forms assemblies. With VB.Next and nullable annotations enabled, My.Request and My.Response are declared
    ''' HttpRequest? and HttpResponse?, and MyForms.Dispose__Instance__ takes ByRef T?. Other modes keep the original
    ''' template text.
    ''' </summary>
    Public Class NullableMyTemplateContractProcessTests
        Inherits BasicTestBase

        Private Shared ReadOnly s_basicCompilerExecutable As String = Path.Combine(
            Path.GetDirectoryName(GetType(NullableMyTemplateContractProcessTests).Assembly.Location),
            Path.Combine("dependency", "vbc.exe"))

        Private Const References As String = "/r:System.dll /r:System.Core.dll /r:System.Web.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Configuration.dll /r:System.Deployment.dll"

        Private Const FormSource As String = "
Public Class Form1
    Inherits System.Windows.Forms.Form
End Class
"

        <ConditionalTheory(GetType(WindowsOnly))>
        <InlineData("Web", "vbnext", "/nullable:enable")>
        <InlineData("Web", "vbnext", "/nullable:annotations")>
        <InlineData("Web", "vbnext", "/nullable:warnings")>
        <InlineData("Web", "vbnext", "/nullable:disable")>
        <InlineData("Web", "vbnext", "")>
        <InlineData("Web", "17.13", "")>
        <InlineData("Web", "default", "")>
        <InlineData("Web", "latest", "")>
        <InlineData("WindowsForms", "vbnext", "/nullable:enable")>
        <InlineData("WindowsForms", "vbnext", "/nullable:annotations")>
        <InlineData("WindowsForms", "vbnext", "/nullable:warnings")>
        <InlineData("WindowsForms", "vbnext", "/nullable:disable")>
        <InlineData("WindowsForms", "vbnext", "")>
        <InlineData("WindowsForms", "17.13", "")>
        Public Sub GeneratedMy_HasNoGeneratedNullableWarnings(myType As String, version As String, nullable As String)
            ' The original template reported a location-less BC42510 (WindowsForms) or two BC42511 (Web) under enable.
            Dim result = Compile(FormSource, $"/t:library /langversion:{version} {nullable} /define:_MYTYPE=\""{myType}\""", "a.dll")
            Assert.Equal("", result.Output.Trim())
        End Sub

        <ConditionalFact(GetType(WindowsOnly))>
        Public Sub WebMy_RuntimeAndSignatureMatchTheLegacyTemplate()
            Dim source = "
Public Module Program
    Public Sub Main()
        System.Console.WriteLine((My.Request Is Nothing) & "" "" & (My.Response Is Nothing))
    End Sub
End Module
"
            Dim legacy = Compile(source, "/t:exe /langversion:17.13 /define:_MYTYPE=\""Web\""", "legacy.exe")
            Dim annotated = Compile(source, "/t:exe /langversion:vbnext /nullable:enable /define:_MYTYPE=\""Web\""", "annotated.exe")

            ' Outside ASP.NET, HttpContext.Current is Nothing, so both return Nothing exactly as before.
            For Each image In {legacy.Image, annotated.Image}
                Dim run = ProcessUtilities.Run(image, "")
                Assert.Equal("True True", run.Output.Trim())
            Next

            Assert.Equal(Signatures(legacy.Image), Signatures(annotated.Image))
            Assert.False(HasTypeNamed(legacy.Image, "NullableAttribute"))
            Assert.True(HasTypeNamed(annotated.Image, "NullableAttribute"))
        End Sub

        Private Function Compile(source As String, options As String, output As String) As (Output As String, Image As String)
            Dim directory = Temp.CreateDirectory()
            Dim file = directory.CreateFile("a.vb").WriteAllText(source)
            Dim image = Path.Combine(directory.Path, output)
            Dim arguments = $"/nologo /noconfig /preferreduilang:en /deterministic {References} {options} /out:""{image}"" ""{file.Path}"""
            Dim result = ProcessUtilities.Run(s_basicCompilerExecutable, arguments, workingDirectory:=directory.Path)
            Dim description = $"{s_basicCompilerExecutable} {arguments}{Environment.NewLine}exit 0x{result.ExitCode:X8}{Environment.NewLine}{result}"

            Assert.True(result.ExitCode = 0, description)
            Assert.True(result.Errors.Length = 0, description)
            Return (result.Output, image)
        End Function

        ''' <summary>Signature blobs of the Web My members, and of the MyProject members, by name.</summary>
        Private Shared Function Signatures(image As String) As String
            Using reader = New PEReader(File.OpenRead(image))
                Dim metadata = reader.GetMetadataReader()
                Dim methods = metadata.MethodDefinitions.Select(Function(h) metadata.GetMethodDefinition(h)).
                    Where(Function(m) {"get_Request", "get_Response"}.Contains(metadata.GetString(m.Name))).
                    Select(Function(m) metadata.GetString(m.Name) & "=" & Describe(metadata, m.Signature) & "/" & m.Attributes.ToString())
                Dim properties = metadata.PropertyDefinitions.Select(Function(h) metadata.GetPropertyDefinition(h)).
                    Where(Function(p) {"Request", "Response"}.Contains(metadata.GetString(p.Name))).
                    Select(Function(p) metadata.GetString(p.Name) & "=" & Describe(metadata, p.Signature))
                Dim all = methods.Concat(properties).OrderBy(Function(s) s, StringComparer.Ordinal).ToArray()
                Assert.Equal(4, all.Length)
                Return String.Join(";", all)
            End Using
        End Function

        ''' <summary>
        ''' A signature with each type token replaced by the type's full name, because token row numbers differ when
        ''' the annotated image references the nullable attribute types.
        ''' </summary>
        Private Shared Function Describe(metadata As MetadataReader, signature As BlobHandle) As String
            Dim reader = metadata.GetBlobReader(signature)
            Dim parts = New List(Of String) From {reader.ReadByte().ToString("X2"), reader.ReadCompressedInteger().ToString()}
            While reader.RemainingBytes > 0
                Dim code = reader.ReadByte()
                If code = &H11 OrElse code = &H12 Then
                    Dim handle = reader.ReadTypeHandle()
                    Dim name As String
                    If handle.Kind = HandleKind.TypeReference Then
                        Dim reference = metadata.GetTypeReference(CType(handle, TypeReferenceHandle))
                        name = metadata.GetString(reference.Namespace) & "." & metadata.GetString(reference.Name)
                    Else
                        Dim definition = metadata.GetTypeDefinition(CType(handle, TypeDefinitionHandle))
                        name = metadata.GetString(definition.Namespace) & "." & metadata.GetString(definition.Name)
                    End If
                    parts.Add(code.ToString("X2") & ":" & name)
                Else
                    parts.Add(code.ToString("X2"))
                End If
            End While
            Return String.Join(" ", parts)
        End Function

        Private Shared Function HasTypeNamed(image As String, name As String) As Boolean
            Using reader = New PEReader(File.OpenRead(image))
                Dim metadata = reader.GetMetadataReader()
                Return metadata.TypeDefinitions.Any(Function(h) metadata.GetString(metadata.GetTypeDefinition(h).Name) = name)
            End Using
        End Function
    End Class

End Namespace
