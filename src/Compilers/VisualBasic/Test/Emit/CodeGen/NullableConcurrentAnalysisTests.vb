' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Generic
Imports System.Linq
Imports System.Reflection.Metadata
Imports System.Reflection.PortableExecutable
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-2M.1, residual risk C: nullable flow analysis of concurrently compiled method bodies. A callee body that another
    ''' thread is analyzing at the same time is not a recursion cycle, so its caller uses the callee's declared contract.
    ''' Genuine recursion on one thread's call chain is still a cycle. Each test compiles a fixed number of fresh
    ''' compilations with concurrent build and counts every unexpected warning; a count is not a probability.
    ''' </summary>
    Public Class NullableConcurrentAnalysisTests
        Inherits BasicTestBase

        Private Const Iterations As Integer = 200

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)

        ' The IDE-2K.3 V1 shape: no flow attribute. Ready is declared to return a non-null String, and Go is in another
        ' type, so the two bodies can be analyzed on different threads.
        Private Const AttributeIndependentSource As String = "
Public Class Api
    Public Function Ready() As String
        Return ""ready""
    End Function
End Class
Public Module Use
    Public Function Go(api As Api) As String
        Return api.Ready()
    End Function
End Module
"

        ' The original NullableFrameworkReflectionTests.ExactNet47_FixtureSuppliedNotNullIsRecognized fixture.
        Private Const FixtureSource As String = "
Namespace System.Diagnostics.CodeAnalysis
    <AttributeUsage(AttributeTargets.ReturnValue)>
    Public NotInheritable Class NotNullAttribute
        Inherits System.Attribute
    End Class
End Namespace
Public Class Api
    Public Function Ready() As <System.Diagnostics.CodeAnalysis.NotNull> String?
        Return ""ready""
    End Function
End Class
Public Module Use
    Public Function Go(api As Api) As String
        Return api.Ready()
    End Function
End Module
"

        ' Genuine cycles whose members are in different types: X.F and Y.G call each other, and P, Q and R form a ring.
        ' Each member returns a call into its own cycle, so each return warns. Outside callers use declared contracts.
        Friend Const CrossTypeCycles As String = "
Public Class X
    Public Shared Function F(n As Integer) As String
        Return Y.G(n)
    End Function
End Class
Public Class Y
    Public Shared Function G(n As Integer) As String
        Return X.F(n)
    End Function
End Class
Public Class P
    Public Shared Function M(n As Integer) As String
        Return Q.M(n)
    End Function
End Class
Public Class Q
    Public Shared Function M(n As Integer) As String
        Return R.M(n)
    End Function
End Class
Public Class R
    Public Shared Function M(n As Integer) As String
        Return P.M(n)
    End Function
End Class
Public Class Outside
    Public Shared Function Length() As Integer
        Return X.F(1).Length + P.M(1).Length
    End Function
End Class
"

        <Fact>
        Public Sub ConcurrentBuild_CalleeInAnotherType_IsNotARecursionCycle()
            Dim hits = CountCompilationsWithPossibleNullReturn(AttributeIndependentSource, Nothing)
            Assert.True(hits = 0, "BC42511 was reported in " & hits & " of " & Iterations & " concurrent compilations.")
        End Sub

        <ConditionalFact(GetType(ExactNet47Evidence))>
        Public Sub ExactNet47_FixtureSuppliedNotNull_ConcurrentBuild_IsNotARecursionCycle()
            Dim hits = CountCompilationsWithPossibleNullReturn(FixtureSource, Net47References())
            Assert.True(hits = 0, "BC42511 was reported in " & hits & " of " & Iterations & " concurrent compilations.")
        End Sub

        <Fact>
        Public Sub ConcurrentBuild_GenuineCyclesInDifferentTypes_StillWarn()
            Dim expected = Picture(Compile(CrossTypeCycles, Nothing, concurrent:=False))
            Assert.Equal(5, expected.Count(Function(line) line.StartsWith("BC42511", System.StringComparison.Ordinal)))
            Assert.DoesNotContain(expected, Function(line) line.StartsWith("BC42512", System.StringComparison.Ordinal))
            For i = 1 To 50
                Assert.Equal(expected, Picture(Compile(CrossTypeCycles, Nothing, concurrent:=True)))
            Next
        End Sub

        <Fact>
        Public Sub ConcurrentBuild_SelfAndSameTypeRecursion_StillWarn()
            Const source = "
Public Class Api
    Public Function Self(n As Integer) As String
        If n = 0 Then Return Nothing
        Return Self(n - 1)
    End Function
    Public Function Left() As String
        Return Right()
    End Function
    Public Function Right() As String
        Return Left()
    End Function
End Class
Public Class Caller
    Public Function Use(api As Api) As Integer
        Return api.Left().Length + api.Self(1).Length
    End Function
End Class
"
            Dim expected = Picture(Compile(source, Nothing, concurrent:=False))
            Assert.Equal(4, expected.Count(Function(line) line.StartsWith("BC42511", System.StringComparison.Ordinal)))
            For i = 1 To 50
                Assert.Equal(expected, Picture(Compile(source, Nothing, concurrent:=True)))
            Next
        End Sub

        Private Function CountCompilationsWithPossibleNullReturn(source As String, references As MetadataReference()) As Integer
            Dim hits = 0
            For i = 1 To Iterations
                Dim compilation = Compile(source, references, concurrent:=True)
                If compilation.GetDiagnostics().Any(Function(d) d.Code = ERRID.WRN_PossibleNullReturn) Then
                    hits += 1
                End If
            Next

            Return hits
        End Function

        Friend Shared Function Compile(source As String, references As MetadataReference(), concurrent As Boolean) As VisualBasicCompilation
            Dim options = TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable).WithConcurrentBuild(concurrent)
            If references Is Nothing Then
                Return CreateCompilationWithMscorlib40(source, options:=options, parseOptions:=VbNext)
            End If

            Return CreateEmptyCompilation(source, references:=references, options:=options, parseOptions:=VbNext)
        End Function

        Friend Shared Function Picture(compilation As VisualBasicCompilation) As String()
            Return compilation.GetDiagnostics().
                Select(Function(d) "BC" & d.Code.ToString() & " " & d.Location.GetLineSpan().StartLinePosition.ToString() & " " & d.GetMessage()).
                OrderBy(Function(line) line, System.StringComparer.Ordinal).
                ToArray()
        End Function

        Private Shared Function Net47References() As MetadataReference()
            Dim references = New List(Of MetadataReference)()
            For Each path In IO.Directory.GetFiles(ExactNet47Evidence.Directory(), "*.dll")
                Try
                    Using stream = IO.File.OpenRead(path)
                        Using pe As New PEReader(stream)
                            If Not pe.HasMetadata OrElse Not pe.GetMetadataReader().IsAssembly Then
                                Continue For
                            End If
                        End Using
                    End Using

                    references.Add(MetadataReference.CreateFromFile(path))
                Catch ex As System.BadImageFormatException
                End Try
            Next

            Return references.ToArray()
        End Function

    End Class

End Namespace
