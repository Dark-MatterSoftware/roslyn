' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.Collections.ObjectModel
Imports System.Linq
Imports Microsoft.CodeAnalysis.CodeGen
Imports Microsoft.CodeAnalysis.Emit
Imports Microsoft.CodeAnalysis.ExpressionEvaluator
Imports Microsoft.CodeAnalysis.ExpressionEvaluator.UnitTests
Imports Microsoft.CodeAnalysis.PooledObjects
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Microsoft.CodeAnalysis.VisualBasic.UnitTests
Imports Microsoft.VisualStudio.Debugger.Evaluation
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.ExpressionEvaluator.UnitTests
    ''' <summary>
    ''' IDE-3D automated expression evaluator regression tests covering EE-7 through EE-11:
    ''' VB.Next tuples, nullable-annotated casts, deconstruction locals, pattern locals,
    ''' Watch/Immediate/DataTip evaluation flags, conditional breakpoint expressions,
    ''' and 17.13 / Windows-PDB opt-in controls.
    ''' </summary>
    Public Class VbNextIde3dExpressionTests
        Inherits ExpressionCompilerTestBase

        Private Shared ReadOnly s_vbNext As VisualBasicParseOptions =
            TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)

        Private Shared ReadOnly s_vb17_13 As VisualBasicParseOptions =
            TestOptions.Regular.WithLanguageVersion(LanguageVersion.VisualBasic17_13)

        Private Shared ReadOnly s_debugNullableDll As VisualBasicCompilationOptions =
            TestOptions.DebugDll.WithNullableContext(NullableContextOptions.Enable)

        Private Const ExpressionsSource = "
Imports System.Collections.Generic

Structure Spot
    Public X As Integer
    Public Y As Integer
End Structure

Class C
    Shared Sub M(a As Integer(), s As Spot, n As Integer, obj As Object, text As String?, items As List(Of String?))
        Dim point As (X As Integer, Y As Integer) = (10, 20)
        Dim nested = ((1, ""a""), 3)
        System.Console.WriteLine(point.X + nested.Item2)
    End Sub
End Class
"

        Private Function CreateExpressionsContext(
            parseOptions As VisualBasicParseOptions,
            debugFormat As DebugInformationFormat,
            Optional compilationOptions As VisualBasicCompilationOptions = Nothing) As EvaluationContext

            Dim comp = CreateCompilationWithMscorlib40(
                {ExpressionsSource},
                references:={MsvbRef, ValueTupleRef, SystemRuntimeFacadeRef},
                options:=If(compilationOptions, s_debugNullableDll),
                parseOptions:=parseOptions)
            Dim runtime = CreateRuntimeInstance(
                comp,
                references:={MscorlibRef, MsvbRef, ValueTupleRef, SystemRuntimeFacadeRef},
                debugFormat:=debugFormat)
            Return CreateMethodContext(runtime, "C.M")
        End Function

        <Fact>
        Public Sub EE11_VbNextModule_TupleEqualityAndNamedAccess()
            Dim context = CreateExpressionsContext(s_vbNext, DebugInformationFormat.PortablePdb)

            Dim booleanExpressions = {
                "(1, 2) = (1, 2)",
                "(1, 2) <> (1, 3)",
                "point = (10, 20)",
                "nested = ((1, ""a""), 3)",
                "(1, 2, 3, 4, 5, 6, 7, 8) = (1, 2, 3, 4, 5, 6, 7, 8)"
            }

            For Each expr In booleanExpressions
                Dim errorMessage As String = Nothing
                Dim testData = New CompilationTestData()
                Dim result = context.CompileExpression(
                    expr,
                    DkmEvaluationFlags.TreatAsExpression,
                    NoAliases,
                    errorMessage,
                    testData)
                Assert.True(errorMessage Is Nothing, expr & ": " & errorMessage)
                Assert.NotNull(result)
                Dim method = DirectCast(testData.GetMethodData("<>x.<>m0").Method, MethodSymbol)
                Assert.Equal(SpecialType.System_Boolean, method.ReturnType.SpecialType)
            Next

            ' Named tuple literal preserves TupleElementNamesAttribute in a vbnext module.
            Dim literalError As String = Nothing
            Dim literalTestData = New CompilationTestData()
            Dim literalResult = context.CompileExpression(
                "(A:=1, B:=""hi"")",
                DkmEvaluationFlags.TreatAsExpression,
                NoAliases,
                literalError,
                literalTestData)
            Assert.Null(literalError)
            Dim typeInfo As ReadOnlyCollection(Of Byte) = Nothing
            Dim typeInfoId = literalResult.GetCustomTypeInfo(typeInfo)
            Assert.NotNull(typeInfo)
            Dim dynamicFlags As ReadOnlyCollection(Of Byte) = Nothing
            Dim tupleElementNames As ReadOnlyCollection(Of String) = Nothing
            CustomTypeInfo.Decode(typeInfoId, typeInfo, dynamicFlags, tupleElementNames)
            Assert.Equal({"A", "B"}, tupleElementNames)
            Dim literalMethod = literalTestData.GetMethodData("<>x.<>m0").Method
            Assert.True(literalMethod.ReturnType.IsTupleType)
            CheckAttribute(literalResult.Assembly, literalMethod, AttributeDescription.TupleElementNamesAttribute, expected:=True)

            ' Named element access on frame tuple local.
            Dim accessError As String = Nothing
            Dim accessTestData = New CompilationTestData()
            Dim accessResult = context.CompileExpression(
                "point.X + point.Y",
                DkmEvaluationFlags.TreatAsExpression,
                NoAliases,
                accessError,
                accessTestData)
            Assert.Null(accessError)
            Assert.NotNull(accessResult)
            Dim accessMethod = DirectCast(accessTestData.GetMethodData("<>x.<>m0").Method, MethodSymbol)
            Assert.Equal(SpecialType.System_Int32, accessMethod.ReturnType.SpecialType)
        End Sub

        <Theory>
        <InlineData(LanguageVersion.VisualBasic17_13, DebugInformationFormat.PortablePdb)>
        <InlineData(LanguageVersion.VbNext, DebugInformationFormat.Pdb)>
        Public Sub EE11_Vb17_13AndWindowsPdb_RejectVbNextTupleEquality(
            languageVersion As LanguageVersion,
            debugFormat As DebugInformationFormat)

            Dim source = "
Class C
    Shared Sub M()
        Dim point As (X As Integer, Y As Integer) = (10, 20)
        System.Console.WriteLine(point.X)
    End Sub
End Class
"
            Dim parseOptions = TestOptions.Regular.WithLanguageVersion(languageVersion)
            Dim comp = CreateCompilationWithMscorlib40(
                {source},
                references:={MsvbRef, ValueTupleRef, SystemRuntimeFacadeRef},
                options:=TestOptions.DebugDll,
                parseOptions:=parseOptions)
            Dim runtime = CreateRuntimeInstance(
                comp,
                references:={MscorlibRef, MsvbRef, ValueTupleRef, SystemRuntimeFacadeRef},
                debugFormat:=debugFormat)
            Dim context = CreateMethodContext(runtime, "C.M")

            Dim errorMessage As String = Nothing
            Dim result = context.CompileExpression(
                "(1, 2) = (1, 2)",
                DkmEvaluationFlags.TreatAsExpression,
                NoAliases,
                errorMessage)
            Assert.Null(result)
            Assert.NotNull(errorMessage)
        End Sub

        <Fact>
        Public Sub EE11_VbNextModule_NullableAnnotatedCasts()
            Dim context = CreateExpressionsContext(s_vbNext, DebugInformationFormat.PortablePdb)

            Dim castExpressions = {
                "CType(obj, String?)",
                "DirectCast(obj, String?)",
                "TryCast(obj, String?)",
                "DirectCast(obj, List(Of String?))",
                "CType(obj, String?())",
                "DirectCast(obj, (Integer, String?))",
                "CType((1, ""hi""), (Integer, String?))"
            }

            For Each expr In castExpressions
                Dim errorMessage As String = Nothing
                Dim testData = New CompilationTestData()
                Dim result = context.CompileExpression(
                    expr,
                    DkmEvaluationFlags.TreatAsExpression,
                    NoAliases,
                    errorMessage,
                    testData)
                Assert.True(errorMessage Is Nothing, expr & ": " & errorMessage)
                Assert.NotNull(result)
            Next
        End Sub

        <Theory>
        <InlineData(LanguageVersion.VisualBasic17_13, DebugInformationFormat.PortablePdb)>
        <InlineData(LanguageVersion.VbNext, DebugInformationFormat.Pdb)>
        Public Sub EE11_Vb17_13AndWindowsPdb_RejectNullableAnnotatedCasts(
            languageVersion As LanguageVersion,
            debugFormat As DebugInformationFormat)

            Dim source = "
Class C
    Shared Sub M(obj As Object)
    End Sub
End Class
"
            Dim parseOptions = TestOptions.Regular.WithLanguageVersion(languageVersion)
            Dim comp = CreateCompilationWithMscorlib40(
                {source},
                options:=TestOptions.DebugDll,
                parseOptions:=parseOptions)
            Dim runtime = CreateRuntimeInstance(comp, debugFormat:=debugFormat)
            Dim context = CreateMethodContext(runtime, "C.M")

            For Each expr In {"CType(obj, String?)", "DirectCast(obj, String?)"}
                Dim errorMessage As String = Nothing
                Dim result = context.CompileExpression(
                    expr,
                    DkmEvaluationFlags.TreatAsExpression,
                    NoAliases,
                    errorMessage)
                Assert.Null(result)
                Assert.NotNull(errorMessage)
            Next
        End Sub

        <Fact>
        Public Sub EE8_VbNextModule_Locals_TupleAndCustomDeconstruction()
            Const source = "
Class Pair
    Public ReadOnly First As Integer
    Public ReadOnly Second As Integer
    Public Sub New(first As Integer, second As Integer)
        Me.First = first
        Me.Second = second
    End Sub
    Public Sub Deconstruct(ByRef first As Integer, ByRef second As Integer)
        first = Me.First
        second = Me.Second
    End Sub
End Class

Class C
    Shared Sub M()
        Dim point = (X:=10, Y:=20)
        Dim (x, y) = point
        Dim (a, (b, c)) = (1, (""two"", 3))
        Dim (px, py) = New Pair(7, 8)
#ExternalSource(""test"", 999)
        System.Console.WriteLine(x + y + a + b.Length + c + px + py)
#End ExternalSource
    End Sub
End Class
"
            Dim comp = CreateCompilationWithMscorlib40(
                {source},
                references:={MsvbRef, ValueTupleRef, SystemRuntimeFacadeRef},
                options:=TestOptions.DebugDll,
                parseOptions:=s_vbNext)
            Dim runtime = CreateRuntimeInstance(
                comp,
                references:={MscorlibRef, MsvbRef, ValueTupleRef, SystemRuntimeFacadeRef},
                debugFormat:=DebugInformationFormat.PortablePdb)
            Dim context = CreateMethodContext(runtime, "C.M", atLineNumber:=999)

            Dim testData = New CompilationTestData()
            Dim locals = ArrayBuilder(Of LocalAndMethod).GetInstance()
            Try
                Dim typeName As String = Nothing
                Dim assembly = context.CompileGetLocals(locals, argumentsOnly:=False, typeName:=typeName, testData:=testData)
                Assert.NotNull(assembly)
                Assert.NotEmpty(assembly)

                Dim localNames = locals.Select(Function(l) l.LocalName).ToArray()
                For Each expected In {"point", "x", "y", "a", "b", "c", "px", "py"}
                    Assert.Contains(expected, localNames)
                Next
                Assert.DoesNotContain(localNames, Function(name) name.StartsWith("$VB$", StringComparison.Ordinal))
            Finally
                locals.Free()
            End Try

            For Each expr In {"x + y", "b.Length", "px + py"}
                Dim errorMessage As String = Nothing
                Dim result = context.CompileExpression(expr, DkmEvaluationFlags.TreatAsExpression, NoAliases, errorMessage)
                Assert.True(errorMessage Is Nothing, expr & ": " & errorMessage)
                Assert.NotNull(result)
            Next
        End Sub

        <Fact>
        Public Sub EE8_VbNextModule_Locals_SelectCasePatternVariables()
            Const source = "
Public Class Circle
    Public Radius As Double
    Public Sub New(radius As Double)
        Me.Radius = radius
    End Sub
End Class

Class C
    Shared Function Describe(value As Object) As String
        Select Case value
            Case Is TypeOf Circle Into c
#ExternalSource(""test"", 101)
                Return c.Radius.ToString()
#End ExternalSource
            Case Is TypeOf Integer Into n
#ExternalSource(""test"", 102)
                Return (n + 1).ToString()
#End ExternalSource
            Case Else
                Return ""other""
        End Select
    End Function
End Class
"
            Dim comp = CreateCompilationWithMscorlib40(
                {source},
                options:=TestOptions.DebugDll,
                parseOptions:=s_vbNext)
            Dim runtime = CreateRuntimeInstance(comp, debugFormat:=DebugInformationFormat.PortablePdb)

            ' Paused inside Circle pattern Case block
            Dim circleContext = CreateMethodContext(runtime, "C.Describe", atLineNumber:=101)
            Dim circleLocals = ArrayBuilder(Of LocalAndMethod).GetInstance()
            Try
                Dim typeName As String = Nothing
                Dim assembly = circleContext.CompileGetLocals(circleLocals, argumentsOnly:=False, typeName:=typeName, testData:=New CompilationTestData())
                Assert.NotNull(assembly)
                Assert.NotEmpty(assembly)
                Dim names = circleLocals.Select(Function(l) l.LocalName).ToArray()
                Assert.Contains("value", names)
                Assert.Contains("c", names)
                Assert.DoesNotContain(names, Function(name) name.StartsWith("$VB$", StringComparison.Ordinal))
            Finally
                circleLocals.Free()
            End Try

            Dim circleError As String = Nothing
            Assert.NotNull(circleContext.CompileExpression("c.Radius", DkmEvaluationFlags.TreatAsExpression, NoAliases, circleError))
            Assert.Null(circleError)

            ' Paused inside Integer pattern Case block
            Dim intContext = CreateMethodContext(runtime, "C.Describe", atLineNumber:=102)
            Dim intLocals = ArrayBuilder(Of LocalAndMethod).GetInstance()
            Try
                Dim typeName As String = Nothing
                Dim assembly = intContext.CompileGetLocals(intLocals, argumentsOnly:=False, typeName:=typeName, testData:=New CompilationTestData())
                Assert.NotNull(assembly)
                Assert.NotEmpty(assembly)
                Dim names = intLocals.Select(Function(l) l.LocalName).ToArray()
                Assert.Contains("value", names)
                Assert.Contains("n", names)
                Assert.DoesNotContain(names, Function(name) name.StartsWith("$VB$", StringComparison.Ordinal))
            Finally
                intLocals.Free()
            End Try

            Dim intError As String = Nothing
            Assert.NotNull(intContext.CompileExpression("n + 1", DkmEvaluationFlags.TreatAsExpression, NoAliases, intError))
            Assert.Null(intError)
        End Sub

        <Fact>
        Public Sub EE8_VbNextModule_Locals_IfPatternVariable()
            Const source = "
Public Class Square
    Public Side As Double
    Public Sub New(side As Double)
        Me.Side = side
    End Sub
End Class

Class C
    Shared Function Measure(value As Object) As Double
        If TypeOf value Is Square Into s AndAlso s.Side > 10 Then
#ExternalSource(""test"", 201)
            Return s.Side
#End ExternalSource
        End If
        Return 0
    End Function
End Class
"
            Dim comp = CreateCompilationWithMscorlib40(
                {source},
                options:=TestOptions.DebugDll,
                parseOptions:=s_vbNext)
            Dim runtime = CreateRuntimeInstance(comp, debugFormat:=DebugInformationFormat.PortablePdb)
            Dim context = CreateMethodContext(runtime, "C.Measure", atLineNumber:=201)

            Dim locals = ArrayBuilder(Of LocalAndMethod).GetInstance()
            Try
                Dim typeName As String = Nothing
                Dim assembly = context.CompileGetLocals(locals, argumentsOnly:=False, typeName:=typeName, testData:=New CompilationTestData())
                Assert.NotNull(assembly)
                Assert.NotEmpty(assembly)
                Dim names = locals.Select(Function(l) l.LocalName).ToArray()
                Assert.Contains("value", names)
                Assert.Contains("s", names)
                Assert.DoesNotContain(names, Function(name) name.StartsWith("$VB$", StringComparison.Ordinal))
            Finally
                locals.Free()
            End Try

            Dim errorMessage As String = Nothing
            Assert.NotNull(context.CompileExpression("s.Side", DkmEvaluationFlags.TreatAsExpression, NoAliases, errorMessage))
            Assert.Null(errorMessage)
        End Sub

        <Fact>
        Public Sub EE8_VbNextModule_Locals_NullableAndNullableTupleLocals()
            Const source = "
Class C
    Shared Sub M()
        Dim label As String? = ""hi""
        Dim entry As (Name As String?, Count As Integer) = (""hi"", 1)
#ExternalSource(""test"", 301)
        System.Console.WriteLine(If(label, """") & entry.Count.ToString())
#End ExternalSource
    End Sub
End Class
"
            Dim comp = CreateCompilationWithMscorlib40(
                {source},
                references:={MsvbRef, ValueTupleRef, SystemRuntimeFacadeRef},
                options:=s_debugNullableDll,
                parseOptions:=s_vbNext)
            Dim runtime = CreateRuntimeInstance(
                comp,
                references:={MscorlibRef, MsvbRef, ValueTupleRef, SystemRuntimeFacadeRef},
                debugFormat:=DebugInformationFormat.PortablePdb)
            Dim context = CreateMethodContext(runtime, "C.M", atLineNumber:=301)

            Dim locals = ArrayBuilder(Of LocalAndMethod).GetInstance()
            Try
                Dim typeName As String = Nothing
                Dim assembly = context.CompileGetLocals(locals, argumentsOnly:=False, typeName:=typeName, testData:=New CompilationTestData())
                Assert.NotNull(assembly)
                Assert.NotEmpty(assembly)
                Dim names = locals.Select(Function(l) l.LocalName).ToArray()
                Assert.Contains("label", names)
                Assert.Contains("entry", names)
            Finally
                locals.Free()
            End Try

            For Each expr In {"label", "entry.Name", "entry.Count"}
                Dim errorMessage As String = Nothing
                Assert.NotNull(context.CompileExpression(expr, DkmEvaluationFlags.TreatAsExpression, NoAliases, errorMessage))
                Assert.Null(errorMessage)
            Next
        End Sub

        <Fact>
        Public Sub EE7_VbNextModule_WatchImmediateFormatSpecifiersAndAssignment()
            Dim context = CreateExpressionsContext(s_vbNext, DebugInformationFormat.PortablePdb)

            Dim forms = {
                "a(^1)",
                "a(1..2)",
                "s With {.X = 5}",
                "New With {.A = 1} With {.A = 2}",
                "Select Case n" & vbCrLf & "Case Is > 0" & vbCrLf & """positive""" & vbCrLf & "Case Else" & vbCrLf & """other""" & vbCrLf & "End Select",
                "point = (10, 20)"
            }

            ' Watch / Immediate expression evaluation (TreatAsExpression)
            For Each expr In forms
                Dim errorMessage As String = Nothing
                Dim result = context.CompileExpression(expr, DkmEvaluationFlags.TreatAsExpression, NoAliases, errorMessage)
                Assert.True(errorMessage Is Nothing, $"TreatAsExpression | {expr}: {errorMessage}")
                Assert.NotNull(result)
            Next

            ' Immediate statement evaluation (DkmEvaluationFlags.None) with VB.Next forms
            For Each stmt In {
                "s = s With {.X = 5}",
                "System.Console.WriteLine(a(^1))",
                "System.Console.WriteLine(point = (10, 20))"
            }
                Dim errorMessage As String = Nothing
                Dim result = context.CompileExpression(stmt, DkmEvaluationFlags.None, NoAliases, errorMessage)
                Assert.True(errorMessage Is Nothing, $"None | {stmt}: {errorMessage}")
                Assert.NotNull(result)
            Next

            ' Format specifiers in Watch mode (TreatAsExpression)
            For Each pair In {
                ("a(^1), h", "h"),
                ("point = (10, 20), nq", "nq")
            }
                Dim errorMessage As String = Nothing
                Dim result = context.CompileExpression(pair.Item1, DkmEvaluationFlags.TreatAsExpression, NoAliases, errorMessage)
                Assert.True(errorMessage Is Nothing, pair.Item1 & ": " & errorMessage)
                Assert.NotNull(result)
                Assert.Equal({pair.Item2}, result.FormatSpecifiers)
            Next

            ' Immediate / Watch assignment with VB.Next RHS expression
            Dim assignError As String = Nothing
            Dim assignResult = context.CompileAssignment(
                "s",
                "s With {.X = 5}",
                assignError,
                formatter:=DebuggerDiagnosticFormatter.Instance)
            Assert.True(assignError Is Nothing, "s = s With {.X = 5}: " & assignError)
            Assert.NotNull(assignResult)
        End Sub

        <Fact>
        Public Sub EE9_VbNextModule_DataTipEvaluation_NoSideEffects()
            Const source = "
Public Class Circle
    Public Radius As Double
    Public Sub New(radius As Double)
        Me.Radius = radius
    End Sub
End Class

Class C
    Shared Sub M(a As Integer(), value As Object)
        Dim point As (X As Integer, Y As Integer) = (10, 20)
        Dim (x, y) = point
        Dim label As String? = ""hi""
        If TypeOf value Is Circle Into c Then
#ExternalSource(""test"", 401)
            System.Console.WriteLine(x + y + c.Radius + If(label, """").Length + a(^1))
#End ExternalSource
        End If
    End Sub
End Class
"
            Dim comp = CreateCompilationWithMscorlib40(
                {source},
                references:={MsvbRef, ValueTupleRef, SystemRuntimeFacadeRef},
                options:=s_debugNullableDll,
                parseOptions:=s_vbNext)
            Dim runtime = CreateRuntimeInstance(
                comp,
                references:={MscorlibRef, MsvbRef, ValueTupleRef, SystemRuntimeFacadeRef},
                debugFormat:=DebugInformationFormat.PortablePdb)
            Dim context = CreateMethodContext(runtime, "C.M", atLineNumber:=401)

            Dim dataTipFlags = DkmEvaluationFlags.TreatAsExpression Or DkmEvaluationFlags.NoSideEffects
            For Each expr In {"x", "c", "c.Radius", "point", "point.X", "label", "a(^1)"}
                Dim errorMessage As String = Nothing
                Dim result = context.CompileExpression(
                    expr,
                    dataTipFlags,
                    NoAliases,
                    errorMessage)
                Assert.True(errorMessage Is Nothing, expr & ": " & errorMessage)
                Assert.NotNull(result)
            Next
        End Sub

        <Fact>
        Public Sub EE10_VbNextModule_ConditionalBreakpointExpressions()
            Dim context = CreateExpressionsContext(s_vbNext, DebugInformationFormat.PortablePdb)

            Dim conditions = {
                "a(^1) = 50",
                "a(1..^1).Length = 3",
                "point = (10, 20)",
                "(s With {.X = 5}).X = 5",
                "Select Case n" & vbCrLf & "Case Is > 0" & vbCrLf & "True" & vbCrLf & "Case Else" & vbCrLf & "False" & vbCrLf & "End Select"
            }

            For Each expr In conditions
                Dim errorMessage As String = Nothing
                Dim testData = New CompilationTestData()
                Dim result = context.CompileExpression(
                    expr,
                    DkmEvaluationFlags.TreatAsExpression,
                    NoAliases,
                    errorMessage,
                    testData)
                Assert.True(errorMessage Is Nothing, expr & ": " & errorMessage)
                Assert.NotNull(result)
                Dim method = DirectCast(testData.GetMethodData("<>x.<>m0").Method, MethodSymbol)
                Assert.Equal(SpecialType.System_Boolean, method.ReturnType.SpecialType)
            Next
        End Sub

        <Fact>
        Public Sub EE10_VbNextModule_ConditionalBreakpoint_NullableAnnotatedCasts()
            Dim context = CreateExpressionsContext(s_vbNext, DebugInformationFormat.PortablePdb)

            For Each expr In {
                "CType(obj, String?) IsNot Nothing",
                "TryCast(obj, String?) Is Nothing"
            }
                Dim errorMessage As String = Nothing
                Dim testData = New CompilationTestData()
                Dim result = context.CompileExpression(
                    expr,
                    DkmEvaluationFlags.TreatAsExpression,
                    NoAliases,
                    errorMessage,
                    testData)
                Assert.True(errorMessage Is Nothing, expr & ": " & errorMessage)
                Assert.NotNull(result)
                Dim method = DirectCast(testData.GetMethodData("<>x.<>m0").Method, MethodSymbol)
                Assert.Equal(SpecialType.System_Boolean, method.ReturnType.SpecialType)
            Next
        End Sub

        <Theory>
        <InlineData(LanguageVersion.VisualBasic17_13, DebugInformationFormat.PortablePdb)>
        <InlineData(LanguageVersion.VbNext, DebugInformationFormat.Pdb)>
        Public Sub EE10_Vb17_13AndWindowsPdb_RejectVbNextConditionalBreakpoints(
            languageVersion As LanguageVersion,
            debugFormat As DebugInformationFormat)

            Dim source = "
Class C
    Shared Sub M(a As Integer(), obj As Object)
        Dim point As (X As Integer, Y As Integer) = (10, 20)
        System.Console.WriteLine(point.X + a.Length)
    End Sub
End Class
"
            Dim parseOptions = TestOptions.Regular.WithLanguageVersion(languageVersion)
            Dim comp = CreateCompilationWithMscorlib40(
                {source},
                references:={MsvbRef, ValueTupleRef, SystemRuntimeFacadeRef},
                options:=TestOptions.DebugDll,
                parseOptions:=parseOptions)
            Dim runtime = CreateRuntimeInstance(
                comp,
                references:={MscorlibRef, MsvbRef, ValueTupleRef, SystemRuntimeFacadeRef},
                debugFormat:=debugFormat)
            Dim context = CreateMethodContext(runtime, "C.M")

            For Each expr In {
                "a(^1) = 50",
                "point = (10, 20)",
                "CType(obj, String?) IsNot Nothing"
            }
                Dim errorMessage As String = Nothing
                Dim result = context.CompileExpression(
                    expr,
                    DkmEvaluationFlags.TreatAsExpression,
                    NoAliases,
                    errorMessage)
                Assert.Null(result)
                Assert.NotNull(errorMessage)
            Next
        End Sub
    End Class
End Namespace
