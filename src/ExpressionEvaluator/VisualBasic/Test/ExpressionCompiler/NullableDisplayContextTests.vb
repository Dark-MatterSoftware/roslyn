' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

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
    End Class
End Namespace