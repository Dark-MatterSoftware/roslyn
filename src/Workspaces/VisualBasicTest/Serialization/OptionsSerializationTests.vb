' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.IO
Imports System.Threading
Imports Microsoft.CodeAnalysis.Serialization
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Roslyn.Test.Utilities
Imports Roslyn.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests.Serialization
    <UseExportProvider>
    Public NotInheritable Class OptionsSerializationTests
        <Fact, WorkItem("https://devdiv.visualstudio.com/DevDiv/_workitems/edit/2325692")>
        Public Sub TestNullGlobalImport()
            Dim options = New VisualBasicCompilationOptions(
                OutputKind.ConsoleApplication,
                "module",
                globalImports:={Nothing})

            Using workspace = New AdhocWorkspace()
                Dim service = workspace.Services.GetLanguageServices(LanguageNames.VisualBasic).GetService(Of IOptionsSerializationService)()

                Using stream = New MemoryStream()
                    Dim writer = New ObjectWriter(stream, leaveOpen:=True)
                    service.WriteTo(options, writer, CancellationToken.None)
                    stream.Position = 0

                    Dim reader = ObjectReader.TryGetReader(stream, leaveOpen:=True)
                    Dim serializedOptions = DirectCast(
                        service.ReadCompilationOptionsFrom(reader, CancellationToken.None),
                        VisualBasicCompilationOptions)

                    Assert.Empty(serializedOptions.GlobalImports)
                End Using
            End Using
        End Sub

        <Fact>
        Public Sub NullableContextSurvivesWorkspaceSerialization()
            Dim baseDirectory = Path.Combine(Path.GetTempPath(), "vbnext-nullable-" & Guid.NewGuid().ToString("N"))
            System.IO.Directory.CreateDirectory(baseDirectory)
            Try
                File.WriteAllText(Path.Combine(baseDirectory, "nullable.rsp"), "/nullable:enable" & Environment.NewLine)

                Dim fromResponse = ParseOptions({"/langversion:vbnext", "@nullable.rsp", "test.vb"}, baseDirectory)
                Assert.Equal(NullableContextOptions.Enable, fromResponse.NullableContext)
                Assert.Equal(LanguageVersion.VbNext, fromResponse.ParseOptions.SpecifiedLanguageVersion)

                Dim fromSwitch = ParseOptions({"/langversion:vbnext", "/nullable:enable", "test.vb"}, baseDirectory)
                Assert.Equal(NullableContextOptions.Enable, fromSwitch.NullableContext)

                Dim disabled = ParseOptions({"/langversion:vbnext", "/nullable:disable", "test.vb"}, baseDirectory)
                Assert.Equal(NullableContextOptions.Disable, disabled.NullableContext)

                Dim omitted = ParseOptions({"/langversion:vbnext", "test.vb"}, baseDirectory)
                Assert.Equal(NullableContextOptions.Disable, omitted.NullableContext)

                Dim responseOverridesSwitch = ParseOptions({"/langversion:vbnext", "/nullable:disable", "@nullable.rsp", "test.vb"}, baseDirectory)
                Assert.Equal(NullableContextOptions.Enable, responseOverridesSwitch.NullableContext)

                Dim switchOverridesResponse = ParseOptions({"/langversion:vbnext", "@nullable.rsp", "/nullable:disable", "test.vb"}, baseDirectory)
                Assert.Equal(NullableContextOptions.Disable, switchOverridesResponse.NullableContext)

                Dim legacy = ParseOptions({"/langversion:17.13", "/nullable:enable", "test.vb"}, baseDirectory)
                Assert.Equal(LanguageVersion.VisualBasic17_13, legacy.ParseOptions.SpecifiedLanguageVersion)
                Assert.Equal(NullableContextOptions.Enable, legacy.NullableContext)

                Using workspace = New AdhocWorkspace()
                    Dim service = workspace.Services.GetLanguageServices(LanguageNames.VisualBasic).GetService(Of IOptionsSerializationService)()

                    Assert.Equal(NullableContextOptions.Enable, RoundTrip(service, fromResponse).NullableContext)
                    Assert.Equal(LanguageVersion.VbNext, RoundTrip(service, fromResponse).ParseOptions.SpecifiedLanguageVersion)
                    Assert.Equal(NullableContextOptions.Enable, RoundTrip(service, fromSwitch).NullableContext)
                    Assert.Equal(NullableContextOptions.Disable, RoundTrip(service, disabled).NullableContext)
                    Assert.Equal(NullableContextOptions.Disable, RoundTrip(service, omitted).NullableContext)
                    Assert.Equal(NullableContextOptions.Warnings, RoundTrip(service, fromSwitch.WithNullableContext(NullableContextOptions.Warnings)).NullableContext)
                    Assert.Equal(NullableContextOptions.Annotations, RoundTrip(service, fromSwitch.WithNullableContext(NullableContextOptions.Annotations)).NullableContext)
                    Assert.Equal(LanguageVersion.VisualBasic17_13, RoundTrip(service, legacy).ParseOptions.SpecifiedLanguageVersion)
                    Assert.Equal(NullableContextOptions.Enable, RoundTrip(service, legacy).NullableContext)

                    Dim enabledBytes = Serialize(service, fromSwitch)
                    Dim disabledBytes = Serialize(service, disabled)
                    Assert.NotEqual(enabledBytes, disabledBytes)
                End Using
            Finally
                System.IO.Directory.Delete(baseDirectory, recursive:=True)
            End Try
        End Sub

        Private Shared Function ParseOptions(arguments As String(), directory As String) As VisualBasicCompilationOptions
            Dim parsed = VisualBasicCommandLineParser.Default.Parse(
                arguments,
                baseDirectory:=directory,
                sdkDirectory:=System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(),
                additionalReferenceDirectories:=Nothing)
            Return DirectCast(parsed.CompilationOptions, VisualBasicCompilationOptions)
        End Function

        Private Shared Function RoundTrip(service As IOptionsSerializationService, options As VisualBasicCompilationOptions) As VisualBasicCompilationOptions
            Using stream = New MemoryStream(Serialize(service, options))
                Dim reader = ObjectReader.TryGetReader(stream)
                Return DirectCast(service.ReadCompilationOptionsFrom(reader, CancellationToken.None), VisualBasicCompilationOptions)
            End Using
        End Function

        Private Shared Function Serialize(service As IOptionsSerializationService, options As VisualBasicCompilationOptions) As Byte()
            Using stream = New MemoryStream()
                Dim writer = New ObjectWriter(stream, leaveOpen:=True)
                service.WriteTo(options, writer, CancellationToken.None)
                writer.Dispose()
                Return stream.ToArray()
            End Using
        End Function
    End Class
End Namespace
