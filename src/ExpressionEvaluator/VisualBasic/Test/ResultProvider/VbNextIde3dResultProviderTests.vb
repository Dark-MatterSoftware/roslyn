' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.VisualStudio.Debugger.Evaluation
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.ExpressionEvaluator.UnitTests

    Public Class VbNextIde3dResultProviderTests
        Inherits VisualBasicResultProviderTestBase

        <Fact>
        Public Sub LF4_ArrayRangeSlice_ExpandsWithValidChildFullNames()
            Dim slice = New String() {"beta", "gamma"}
            Dim root = FormatResult("items(1..3)", CreateDkmClrValue(slice))
            Verify(root,
                EvalResult("items(1..3)", "{Length=2}", "String()", "items(1..3)", DkmEvaluationResultFlags.Expandable))

            Dim children = GetChildren(root)
            Verify(children,
                EvalResult("(0)", """beta""", "String", "items(1..3)(0)", DkmEvaluationResultFlags.RawString, editableValue:="""beta"""),
                EvalResult("(1)", """gamma""", "String", "items(1..3)(1)", DkmEvaluationResultFlags.RawString, editableValue:="""gamma"""))
        End Sub

        <Fact>
        Public Sub LF4_StructureWith_ExpandsWithParenthesizedChildFullNames()
            Const source = "
Public Structure PointRecord
    Public Property X As Integer
    Public Property Y As Integer
End Structure
Public Class Factory
    Public Shared Function Create() As PointRecord
        Return New PointRecord With {.X = 99, .Y = 2}
    End Function
End Class"
            Dim assembly = GetAssembly(source)
            Dim pt = assembly.GetType("Factory").GetMethod("Create").Invoke(Nothing, Nothing)
            Dim root = FormatResult("pt With {.X = 99}", CreateDkmClrValue(pt))
            Verify(root,
                EvalResult("pt With {.X = 99}", "{PointRecord}", "PointRecord", "pt With {.X = 99}", DkmEvaluationResultFlags.Expandable))

            Dim children = GetChildren(root)
            Verify(children,
                EvalResult("X", "99", "Integer", "(pt With {.X = 99}).X", DkmEvaluationResultFlags.CanFavorite),
                EvalResult("Y", "2", "Integer", "(pt With {.X = 99}).Y", DkmEvaluationResultFlags.CanFavorite),
                EvalResult("_X", "99", "Integer", "(pt With {.X = 99})._X", DkmEvaluationResultFlags.CanFavorite),
                EvalResult("_Y", "2", "Integer", "(pt With {.X = 99})._Y", DkmEvaluationResultFlags.CanFavorite))
        End Sub

    End Class
End Namespace

