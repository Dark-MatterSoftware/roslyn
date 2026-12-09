' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System
Imports Microsoft.CodeAnalysis.CodeGen
Imports Microsoft.CodeAnalysis.ExpressionEvaluator.UnitTests
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Microsoft.CodeAnalysis.VisualBasic.UnitTests
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.ExpressionEvaluator.UnitTests
    ''' <summary>
    ''' Symbol display reads a nullable display context from the declaration that owns a symbol. Symbols that the
    ''' expression evaluator creates have no source declaration of their own, so displaying them must not depend
    ''' on their locations.
    ''' </summary>
    Public Class NullableDisplayContextTests
        Inherits ExpressionCompilerTestBase

        Private Const CapturedLocalSource = "
Imports System
Class C
    Shared Sub M(x As Integer)
        Dim f As Func(Of Integer) = Function() x
        f()
    End Sub
End Class
"

        Private Const GenericSource = "
Imports System
Class C
    Shared Sub M(Of T)(tt As T)
        Dim y As T = tt
        Dim f As Func(Of T) = Function() y
        f()
    End Sub
End Class
"

        <Fact>
        Public Sub CapturedLocal_DisplayClassFieldDisplays()
            Dim comp = CreateCompilationWithMscorlib40({CapturedLocalSource}, options:=TestOptions.DebugDll)
            WithRuntimeInstance(comp,
                Sub(runtime)
                    Dim context = CreateMethodContext(runtime, "C.M")
                    Dim errorMessage As String = Nothing
                    Dim testData = New CompilationTestData()
                    context.CompileExpression("x", errorMessage, testData)
                    Assert.Null(errorMessage)
                    Dim il = testData.GetMethodData("<>x.<>m0").GetMethodIL()
                    Assert.Contains(".$VB$Local_x As Integer""", il)
                End Sub)
        End Sub

        <Fact>
        Public Sub EvaluatorTypeParameter_Displays()
            Dim comp = CreateCompilationWithMscorlib40({GenericSource}, options:=TestOptions.DebugDll)
            WithRuntimeInstance(comp,
                Sub(runtime)
                    Dim context = CreateMethodContext(runtime, "C.M")
                    Dim errorMessage As String = Nothing
                    Dim testData = New CompilationTestData()
                    context.CompileExpression("tt", errorMessage, testData)
                    Assert.Null(errorMessage)
                    Dim method = DirectCast(testData.GetMethodData("<>x.<>m0(Of T)(T)").Method, MethodSymbol)
                    Dim typeParameter = DirectCast(method.Parameters(0).Type, EETypeParameterSymbol)
                    Assert.Equal("T", typeParameter.ToDisplayString())
                    Assert.Equal("tt As T", method.Parameters(0).ToDisplayString())
                End Sub)
        End Sub

        <Fact>
        Public Sub EvaluatorTypeParameter_DiagnosticMessage()
            Dim comp = CreateCompilationWithMscorlib40({GenericSource}, options:=TestOptions.DebugDll)
            WithRuntimeInstance(comp,
                Sub(runtime)
                    Dim context = CreateMethodContext(runtime, "C.M")
                    Dim errorMessage As String = Nothing
                    context.CompileExpression("tt + 1", errorMessage)
                    Assert.Equal("error BC30452: Operator '+' is not defined for types 'T' and 'Integer'.", errorMessage)
                End Sub)
        End Sub

        <Fact>
        Public Sub CapturedLocalOfEvaluatorTypeParameter_DiagnosticMessage()
            Dim comp = CreateCompilationWithMscorlib40({GenericSource}, options:=TestOptions.DebugDll)
            WithRuntimeInstance(comp,
                Sub(runtime)
                    Dim context = CreateMethodContext(runtime, "C.M")
                    Dim errorMessage As String = Nothing
                    context.CompileExpression("y + 1", errorMessage)
                    Assert.Equal("error BC30452: Operator '+' is not defined for types 'T' and 'Integer'.", errorMessage)
                End Sub)
        End Sub

        <Fact>
        Public Sub CapturedLocalOfEvaluatorTypeParameter_DisplayClassFieldDisplays()
            Dim comp = CreateCompilationWithMscorlib40({GenericSource}, options:=TestOptions.DebugDll)
            WithRuntimeInstance(comp,
                Sub(runtime)
                    Dim context = CreateMethodContext(runtime, "C.M")
                    Dim errorMessage As String = Nothing
                    Dim testData = New CompilationTestData()
                    context.CompileExpression("y", errorMessage, testData)
                    Assert.Null(errorMessage)
                    Dim il = testData.GetMethodData("<>x.<>m0(Of T)(T)").GetMethodIL()
                    Assert.Contains(".$VB$Local_y As T""", il)
                End Sub)
        End Sub

        Private Const TypeContextSource = "
Public Class C
    Public Function F() As String?
        Return Nothing
    End Function
    Public Function N(s As String?) As Integer
        Return 0
    End Function
End Class
Public Class G(Of T)
    Public Value As T
End Class
"

        Private Shared Function TypeContextCompilation(languageVersion As LanguageVersion) As VisualBasicCompilation
            Dim source = If(languageVersion = LanguageVersion.VbNext, TypeContextSource, TypeContextSource.Replace("String?", "String"))
            Dim options = TestOptions.DebugDll
            If languageVersion = LanguageVersion.VbNext Then
                options = options.WithNullableContext(NullableContextOptions.Enable)
            End If
            Return CreateCompilationWithMscorlib40({source}, options:=options, parseOptions:=TestOptions.Regular.WithLanguageVersion(languageVersion))
        End Function

        Private Shared ReadOnly s_noAccessibilityFormat As New SymbolDisplayFormat(
            typeQualificationStyle:=SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
            genericsOptions:=SymbolDisplayGenericsOptions.IncludeTypeParameters,
            memberOptions:=SymbolDisplayMemberOptions.IncludeContainingType Or SymbolDisplayMemberOptions.IncludeParameters Or SymbolDisplayMemberOptions.IncludeType,
            parameterOptions:=SymbolDisplayParameterOptions.IncludeType Or SymbolDisplayParameterOptions.IncludeName,
            miscellaneousOptions:=SymbolDisplayMiscellaneousOptions.UseSpecialTypes)

        Private Shared Function CurrentFrame(context As EvaluationContext) As MethodSymbol
            Dim field = GetType(EvaluationContext).GetField("_currentFrame", System.Reflection.BindingFlags.NonPublic Or System.Reflection.BindingFlags.Instance)
            Return DirectCast(field.GetValue(context), MethodSymbol)
        End Function

        ''' <summary>
        ''' IDE-3B section 5 (D1 residual): the frame of a type context (DebuggerDisplay binding) is a
        ''' SynthesizedContextMethodSymbol, whose Locations throws. Its container is always the metadata type of the
        ''' context, so the nullable display walk skips its own locations; displaying the frame, or anything the walk
        ''' reaches through it, does not read Locations.
        ''' </summary>
        <Theory>
        <InlineData(LanguageVersion.VisualBasic17_13)>
        <InlineData(LanguageVersion.VbNext)>
        Public Sub TypeContextFrame_DisplaysWithoutReadingLocations(languageVersion As LanguageVersion)
            WithRuntimeInstance(TypeContextCompilation(languageVersion),
                Sub(runtime)
                    For Each typeName In {"C", "G"}
                        Dim frame = CurrentFrame(CreateTypeContext(runtime, typeName))
                        Assert.IsType(Of SynthesizedContextMethodSymbol)(frame)
                        Assert.IsAssignableFrom(Of Symbols.Metadata.PE.PEModuleSymbol)(frame.ContainingModule)
                        Assert.Throws(Of InvalidOperationException)(Function() frame.Locations)
                        ' Formats without accessibility display the frame. The nullable display walk runs first in
                        ' VisitMethod, so it completed without reading Locations.
                        Dim display = frame.ToDisplayString(s_noAccessibilityFormat)
                        Assert.False(String.IsNullOrEmpty(display))
                        ' Pre-existing (upstream) behavior, unchanged here: formats that include accessibility throw for
                        ' the frame's NotApplicable accessibility after the walk, not from Locations.
                        Dim accessibilityError = Assert.Throws(Of InvalidOperationException)(Function() frame.ToDisplayString())
                        Assert.Contains("NotApplicable", accessibilityError.Message)
                    Next
                End Sub)
        End Sub

        <Theory>
        <InlineData(LanguageVersion.VisualBasic17_13)>
        <InlineData(LanguageVersion.VbNext)>
        Public Sub TypeContext_DiagnosticMessages(languageVersion As LanguageVersion)
            WithRuntimeInstance(TypeContextCompilation(languageVersion),
                Sub(runtime)
                    Dim cases = {
                        ("C", "N(Nothing, 1)", "error BC30057"),
                        ("C", "N()", "error BC30455"),
                        ("G", "Value + 1", "error BC30452")}
                    For Each [case] In cases
                        Dim errorMessage As String = Nothing
                        CreateTypeContext(runtime, [case].Item1).CompileExpression([case].Item2, errorMessage)
                        Assert.True(errorMessage IsNot Nothing AndAlso errorMessage.StartsWith([case].Item3, StringComparison.Ordinal), $"{[case].Item2}: {errorMessage}")
                    Next
                End Sub)
        End Sub
    End Class
End Namespace