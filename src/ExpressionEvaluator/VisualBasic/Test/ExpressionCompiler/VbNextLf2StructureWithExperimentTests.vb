' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.IO
Imports System.Reflection
Imports Microsoft.CodeAnalysis.CodeGen
Imports Microsoft.CodeAnalysis.Debugging
Imports Microsoft.CodeAnalysis.Emit
Imports Microsoft.CodeAnalysis.ExpressionEvaluator
Imports Microsoft.CodeAnalysis.ExpressionEvaluator.UnitTests
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.UnitTests
Imports Microsoft.VisualStudio.Debugger.Evaluation
Imports Microsoft.VisualStudio.Debugger.Evaluation.ClrCompilation
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.ExpressionEvaluator.UnitTests

    Public Class VbNextLf2StructureWithExperimentTests
        Inherits ExpressionCompilerTestBase

        Private Shared ReadOnly s_vbNext As VisualBasicParseOptions =
            TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)

        Private Shared ReadOnly s_vb17_13 As VisualBasicParseOptions =
            TestOptions.Regular.WithLanguageVersion(LanguageVersion.VisualBasic17_13)

        Private Shared Function CompileAndLoadDebuggee(comp As VisualBasicCompilation) As Assembly
            Using stream = New MemoryStream()
                Dim emitResult = comp.Emit(stream)
                Assert.True(emitResult.Success, String.Join(vbCrLf, emitResult.Diagnostics))
                Return Assembly.Load(stream.ToArray())
            End Using
        End Function

        Private Shared Function ExecuteEvaluatedMethod(
            debuggeeAssembly As Assembly,
            compileResult As CompileResult,
            ParamArray args As Object()
        ) As Object
            Dim resolver As ResolveEventHandler =
                Function(sender, e)
                    Dim requested = New AssemblyName(e.Name)
                    If String.Equals(e.Name, debuggeeAssembly.FullName, StringComparison.OrdinalIgnoreCase) OrElse
                       String.Equals(requested.Name, debuggeeAssembly.GetName().Name, StringComparison.OrdinalIgnoreCase) Then
                        Return debuggeeAssembly
                    End If
                    Return Nothing
                End Function

            AddHandler System.AppDomain.CurrentDomain.AssemblyResolve, resolver
            Try
                Dim evalAsm = Assembly.Load(compileResult.Assembly.ToArray())
                Dim evalType = evalAsm.GetType(compileResult.TypeName, throwOnError:=True)
                Dim evalMethod = evalType.GetMethod(compileResult.MethodName, BindingFlags.Static Or BindingFlags.Public Or BindingFlags.NonPublic)
                Assert.NotNull(evalMethod)
                Return evalMethod.Invoke(Nothing, args)
            Finally
                RemoveHandler System.AppDomain.CurrentDomain.AssemblyResolve, resolver
            End Try
        End Function

        <Fact>
        Public Sub LF2_RewrittenAndHelperIL_NoGetObjectValue_And_BaselineComparison()
            Const source = "
Option Strict On
Option Infer On
Option Explicit On

Public Structure PointRecord
    Public Property X As Integer
    Public Property Y As Integer
End Structure

Public Class C
    Public Shared Function MakePoint(x As Integer, y As Integer) As PointRecord
        Return New PointRecord With {.X = x, .Y = y}
    End Function

    Public Shared Sub M(pt As PointRecord)
    End Sub
End Class"
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)
            Dim debuggeeAsm = CompileAndLoadDebuggee(comp)

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = DirectCast(CreateMethodContext(runtime, "C.M"), EvaluationContext)
                Assert.True(context.IsStructureWithPropertyHelperEnabled)

                ' 1. Baseline (helper OFF) preserves direct ldloca.s + call set_X.
                Dim baseTd = New CompilationTestData()
                Dim baseDiags = DiagnosticBag.GetInstance()
                Dim baseProps As ResultProperties = Nothing
                Dim baseRes = context.CompileExpressionCore("pt With {.X = 99}", DkmEvaluationFlags.TreatAsExpression, NoAliases, baseDiags, baseProps, baseTd, useArraySliceLoop:=True, useStructureWithPropertyHelper:=False)
                Assert.Empty(baseDiags.AsEnumerable())
                baseDiags.Free()
                Assert.NotNull(baseRes)
                baseTd.GetMethodData("<>x.<>m0").VerifyIL(
"{
  // Code size       13 (0xd)
  .maxstack  2
  .locals init (PointRecord V_0)
  IL_0000:  ldarg.0
  IL_0001:  stloc.0
  IL_0002:  ldloca.s   V_0
  IL_0004:  ldc.i4.s   99
  IL_0006:  call       ""Sub PointRecord.set_X(Integer)""
  IL_000b:  ldloc.0
  IL_000c:  ret
}")

                ' 2. Rewritten (helper ON) boxes copy, calls <>StructureWithSetProperty with MethodBase handle, unboxes, and emits NO GetObjectValue.
                Dim rwTd = New CompilationTestData()
                Dim rwErr As String = Nothing
                Dim rwProps As ResultProperties = Nothing
                Dim rwMiss As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim rwRes = context.CompileExpression("pt With {.X = 99}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, rwProps, rwErr, rwMiss, Nothing, rwTd)
                Assert.Null(rwErr)
                Assert.NotNull(rwRes)

                ' Side-effect classification is preserved identically.
                Assert.Equal(baseProps.Flags, rwProps.Flags)

                Dim m0IL = rwTd.GetMethodData("<>x.<>m0").GetMethodIL()
                Assert.DoesNotContain("GetObjectValue", m0IL)
                Assert.Contains("<>x.<>StructureWithSetProperty", m0IL)
                Assert.Contains("PointRecord.set_X", m0IL)
                Assert.Contains("box", m0IL)
                Assert.Contains("unbox.any", m0IL)

                Dim helperIL = rwTd.GetMethodData("<>x.<>StructureWithSetProperty").GetMethodIL()
                Assert.DoesNotContain("GetObjectValue", helperIL)
                Assert.Contains("System.Reflection.MethodBase.Invoke", helperIL)
                Assert.Contains("System.Reflection.TargetInvocationException", helperIL)

                ' 3 & 4. In-process execution verifies X=99, Y=2 and original X=1, Y=2.
                Dim containerType = debuggeeAsm.GetType("C", throwOnError:=True)
                Dim ptType = debuggeeAsm.GetType("PointRecord", throwOnError:=True)
                Dim ptOrig = containerType.GetMethod("MakePoint").Invoke(Nothing, New Object() {1, 2})

                Dim ptCopy = ExecuteEvaluatedMethod(debuggeeAsm, rwRes, ptOrig)
                Assert.Equal(99, CInt(ptType.GetProperty("X").GetValue(ptCopy)))
                Assert.Equal(2, CInt(ptType.GetProperty("Y").GetValue(ptCopy)))
                Assert.Equal(1, CInt(ptType.GetProperty("X").GetValue(ptOrig)))
                Assert.Equal(2, CInt(ptType.GetProperty("Y").GetValue(ptOrig)))
            End Using
        End Sub

        <Fact>
        Public Sub LF2_UserDefinedSetter_Invoked_TransformsValue_And_PropagatesException()
            Const source = "
Option Strict On
Option Infer On
Option Explicit On
Imports System

Public Structure ValidatedPoint
    Private _x As Integer
    Public Shared SetterCalls As Integer

    Public Property X As Integer
        Get
            Return _x
        End Get
        Set(value As Integer)
            SetterCalls += 1
            If value < 0 Then
                Throw New InvalidOperationException(""X must be non-negative"")
            End If
            _x = value * 10
        End Set
    End Property

    Public Property Y As Integer
End Structure

Public Class C
    Public Shared Function Make(x As Integer, y As Integer) As ValidatedPoint
        Dim p As New ValidatedPoint()
        p.X = x
        p.Y = y
        ValidatedPoint.SetterCalls = 0
        Return p
    End Function

    Public Shared Sub M(pt As ValidatedPoint)
    End Sub
End Class"
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)
            Dim debuggeeAsm = CompileAndLoadDebuggee(comp)

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = CreateMethodContext(runtime, "C.M")
                Dim containerType = debuggeeAsm.GetType("C", throwOnError:=True)
                Dim vpType = debuggeeAsm.GetType("ValidatedPoint", throwOnError:=True)
                Dim setterCallsField = vpType.GetField("SetterCalls")
                Dim orig = containerType.GetMethod("Make").Invoke(Nothing, New Object() {1, 2})
                Assert.Equal(0, CInt(setterCallsField.GetValue(Nothing)))

                ' User-defined setter transforms 7 -> 70 and increments SetterCalls.
                Dim err1 As String = Nothing
                Dim props1 As ResultProperties = Nothing
                Dim miss1 As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim res1 = context.CompileExpression("pt With {.X = 7}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props1, err1, miss1, Nothing, Nothing)
                Assert.Null(err1)
                Dim copy1 = ExecuteEvaluatedMethod(debuggeeAsm, res1, orig)
                Assert.Equal(1, CInt(setterCallsField.GetValue(Nothing)))
                Assert.Equal(70, CInt(vpType.GetProperty("X").GetValue(copy1)))
                Assert.Equal(2, CInt(vpType.GetProperty("Y").GetValue(copy1)))
                Assert.Equal(10, CInt(vpType.GetProperty("X").GetValue(orig)))

                ' User-defined setter exception is unwrapped from TargetInvocationException inside helper.
                Dim err2 As String = Nothing
                Dim props2 As ResultProperties = Nothing
                Dim miss2 As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim res2 = context.CompileExpression("pt With {.X = -1}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props2, err2, miss2, Nothing, Nothing)
                Assert.Null(err2)
                Dim outerTie = Assert.Throws(Of TargetInvocationException)(Function() ExecuteEvaluatedMethod(debuggeeAsm, res2, orig))
                Dim directEx = Assert.IsType(Of InvalidOperationException)(outerTie.InnerException)
                Assert.Equal("X must be non-negative", directEx.Message)
                Assert.Equal(2, CInt(setterCallsField.GetValue(Nothing)))
            End Using
        End Sub

        <Fact>
        Public Sub LF2_SequentialInitializerEvaluation_ReadsEarlierMembers_And_PreservesOrder()
            Const source = "
Option Strict On
Option Infer On
Option Explicit On

Public Structure TrackedPoint
    Private _x As Integer
    Private _y As Integer
    Public Shared Trace As String = """"

    Public Property X As Integer
        Get
            Return _x
        End Get
        Set(value As Integer)
            Trace &= ""set_X("" & value & "");""
            _x = value
        End Set
    End Property

    Public Property Y As Integer
        Get
            Return _y
        End Get
        Set(value As Integer)
            Trace &= ""set_Y("" & value & "");""
            _y = value
        End Set
    End Property
End Structure

Public Class C
    Public Shared Function EvalArg(tag As String, v As Integer) As Integer
        TrackedPoint.Trace &= tag & "";""
        Return v
    End Function

    Public Shared Function Make(x As Integer, y As Integer) As TrackedPoint
        Dim p As New TrackedPoint()
        p.X = x
        p.Y = y
        TrackedPoint.Trace = """"
        Return p
    End Function

    Public Shared Sub M(pt As TrackedPoint)
    End Sub
End Class"
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)
            Dim debuggeeAsm = CompileAndLoadDebuggee(comp)

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = CreateMethodContext(runtime, "C.M")
                Dim containerType = debuggeeAsm.GetType("C", throwOnError:=True)
                Dim tpType = debuggeeAsm.GetType("TrackedPoint", throwOnError:=True)
                Dim traceField = tpType.GetField("Trace")
                Dim orig = containerType.GetMethod("Make").Invoke(Nothing, New Object() {1, 2})

                Dim td = New CompilationTestData()
                Dim err As String = Nothing
                Dim props As ResultProperties = Nothing
                Dim miss As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim res = context.CompileExpression("pt With {.X = C.EvalArg(""rhsX"", 99), .Y = C.EvalArg(""rhsY"", .X + 1)}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props, err, miss, Nothing, td)
                Assert.Null(err)
                Assert.DoesNotContain("GetObjectValue", td.GetMethodData("<>x.<>m0").GetMethodIL())

                Dim copy = ExecuteEvaluatedMethod(debuggeeAsm, res, orig)
                Assert.Equal(99, CInt(tpType.GetProperty("X").GetValue(copy)))
                Assert.Equal(100, CInt(tpType.GetProperty("Y").GetValue(copy)))
                Assert.Equal(1, CInt(tpType.GetProperty("X").GetValue(orig)))
                Assert.Equal(2, CInt(tpType.GetProperty("Y").GetValue(orig)))
                Assert.Equal("rhsX;set_X(99);rhsY;set_Y(100);", CStr(traceField.GetValue(Nothing)))
            End Using
        End Sub

        <Fact>
        Public Sub LF2_FieldOnly_And_MixedFieldProperty_LeaveDirectFieldsUntouched()
            Const source = "
Option Strict On
Option Infer On
Option Explicit On

Public Structure MixedPoint
    Public FieldX As Integer
    Public Property PropY As Integer
End Structure

Public Class C
    Public Shared Function Make(x As Integer, y As Integer) As MixedPoint
        Return New MixedPoint With {.FieldX = x, .PropY = y}
    End Function

    Public Shared Sub M(mp As MixedPoint)
    End Sub
End Class"
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)
            Dim debuggeeAsm = CompileAndLoadDebuggee(comp)

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = CreateMethodContext(runtime, "C.M")
                Dim containerType = debuggeeAsm.GetType("C", throwOnError:=True)
                Dim mpType = debuggeeAsm.GetType("MixedPoint", throwOnError:=True)
                Dim orig = containerType.GetMethod("Make").Invoke(Nothing, New Object() {1, 2})

                ' Field-only: no helper call, no box, no GetObjectValue.
                Dim fieldTd = New CompilationTestData()
                Dim fieldErr As String = Nothing
                Dim fieldProps As ResultProperties = Nothing
                Dim fieldMiss As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim fieldRes = context.CompileExpression("mp With {.FieldX = 99}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, fieldProps, fieldErr, fieldMiss, Nothing, fieldTd)
                Assert.Null(fieldErr)
                Dim fieldIL = fieldTd.GetMethodData("<>x.<>m0").GetMethodIL()
                Assert.DoesNotContain("<>StructureWithSetProperty", fieldIL)
                Assert.DoesNotContain("GetObjectValue", fieldIL)
                Assert.Contains("stfld", fieldIL)
                Dim fieldCopy = ExecuteEvaluatedMethod(debuggeeAsm, fieldRes, orig)
                Assert.Equal(99, CInt(mpType.GetField("FieldX").GetValue(fieldCopy)))
                Assert.Equal(2, CInt(mpType.GetProperty("PropY").GetValue(fieldCopy)))
                Assert.Equal(1, CInt(mpType.GetField("FieldX").GetValue(orig)))

                ' Mixed: FieldX uses direct stfld, PropY uses <>StructureWithSetProperty and sees updated FieldX.
                Dim mixedTd = New CompilationTestData()
                Dim mixedErr As String = Nothing
                Dim mixedProps As ResultProperties = Nothing
                Dim mixedMiss As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim mixedRes = context.CompileExpression("mp With {.FieldX = 10, .PropY = .FieldX + 5}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, mixedProps, mixedErr, mixedMiss, Nothing, mixedTd)
                Assert.Null(mixedErr)
                Dim mixedIL = mixedTd.GetMethodData("<>x.<>m0").GetMethodIL()
                Assert.Contains("stfld", mixedIL)
                Assert.Contains("<>StructureWithSetProperty", mixedIL)
                Assert.DoesNotContain("GetObjectValue", mixedIL)
                Dim mixedCopy = ExecuteEvaluatedMethod(debuggeeAsm, mixedRes, orig)
                Assert.Equal(10, CInt(mpType.GetField("FieldX").GetValue(mixedCopy)))
                Assert.Equal(15, CInt(mpType.GetProperty("PropY").GetValue(mixedCopy)))
                Assert.Equal(1, CInt(mpType.GetField("FieldX").GetValue(orig)))
                Assert.Equal(2, CInt(mpType.GetProperty("PropY").GetValue(orig)))
            End Using
        End Sub

        <Fact>
        Public Sub LF2_NestedAndChainedValueTypes_PreserveCopySemantics()
            Const source = "
Option Strict On
Option Infer On
Option Explicit On

Public Structure InnerPoint
    Public Property X As Integer
    Public Property Y As Integer
End Structure

Public Structure OuterBox
    Public Property Inner As InnerPoint
    Public Property Tag As Integer
End Structure

Public Class C
    Public Shared Function MakeOuter(x As Integer, y As Integer, tag As Integer) As OuterBox
        Return New OuterBox With {.Inner = New InnerPoint With {.X = x, .Y = y}, .Tag = tag}
    End Function

    Public Shared Sub M(box As OuterBox)
    End Sub
End Class"
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)
            Dim debuggeeAsm = CompileAndLoadDebuggee(comp)

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = CreateMethodContext(runtime, "C.M")
                Dim containerType = debuggeeAsm.GetType("C", throwOnError:=True)
                Dim outerType = debuggeeAsm.GetType("OuterBox", throwOnError:=True)
                Dim innerType = debuggeeAsm.GetType("InnerPoint", throwOnError:=True)
                Dim orig = containerType.GetMethod("MakeOuter").Invoke(Nothing, New Object() {1, 2, 7})

                Dim td = New CompilationTestData()
                Dim err As String = Nothing
                Dim props As ResultProperties = Nothing
                Dim miss As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim res = context.CompileExpression("(box With {.Inner = .Inner With {.X = 99}}) With {.Tag = 42}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props, err, miss, Nothing, td)
                Assert.Null(err)
                Assert.DoesNotContain("GetObjectValue", td.GetMethodData("<>x.<>m0").GetMethodIL())

                Dim copy = ExecuteEvaluatedMethod(debuggeeAsm, res, orig)
                Dim copyInner = outerType.GetProperty("Inner").GetValue(copy)
                Dim origInner = outerType.GetProperty("Inner").GetValue(orig)
                Assert.Equal(99, CInt(innerType.GetProperty("X").GetValue(copyInner)))
                Assert.Equal(2, CInt(innerType.GetProperty("Y").GetValue(copyInner)))
                Assert.Equal(42, CInt(outerType.GetProperty("Tag").GetValue(copy)))
                Assert.Equal(1, CInt(innerType.GetProperty("X").GetValue(origInner)))
                Assert.Equal(7, CInt(outerType.GetProperty("Tag").GetValue(orig)))
            End Using
        End Sub

        <Fact>
        Public Sub LF2_GenericStructure_UsesTwoArgGetMethodFromHandle()
            Const source = "
Option Strict On
Option Infer On
Option Explicit On

Public Structure GenericPair(Of T)
    Public Property Label As String
    Public Property Value As T
End Structure

Public Class C
    Public Shared Function Make(label As String, value As Integer) As GenericPair(Of Integer)
        Return New GenericPair(Of Integer) With {.Label = label, .Value = value}
    End Function

    Public Shared Sub M(gp As GenericPair(Of Integer))
    End Sub
End Class"
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)
            Dim debuggeeAsm = CompileAndLoadDebuggee(comp)

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = CreateMethodContext(runtime, "C.M")
                Dim containerType = debuggeeAsm.GetType("C", throwOnError:=True)
                Dim gpType = debuggeeAsm.GetType("GenericPair`1", throwOnError:=True).MakeGenericType(GetType(Integer))
                Dim orig = containerType.GetMethod("Make").Invoke(Nothing, New Object() {"answer", 7})

                Dim td = New CompilationTestData()
                Dim err As String = Nothing
                Dim props As ResultProperties = Nothing
                Dim miss As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim res = context.CompileExpression("gp With {.Value = 42}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props, err, miss, Nothing, td)
                Assert.Null(err)
                Dim m0IL = td.GetMethodData("<>x.<>m0").GetMethodIL()
                Assert.Contains("GetMethodFromHandle(System.RuntimeMethodHandle, System.RuntimeTypeHandle)", m0IL)
                Assert.Contains("<>StructureWithSetProperty", m0IL)
                Assert.DoesNotContain("GetObjectValue", m0IL)

                Dim copy = ExecuteEvaluatedMethod(debuggeeAsm, res, orig)
                Assert.Equal("answer", CStr(gpType.GetProperty("Label").GetValue(copy)))
                Assert.Equal(42, CInt(gpType.GetProperty("Value").GetValue(copy)))
                Assert.Equal(7, CInt(gpType.GetProperty("Value").GetValue(orig)))
            End Using
        End Sub

        <Fact>
        Public Sub LF2_NonBoxableByRefLikeStructure_SkippedGracefully()
            Const source = "
Option Strict On
Option Infer On
Option Explicit On

Namespace System.Runtime.CompilerServices
    <AttributeUsage(AttributeTargets.Struct)>
    Public NotInheritable Class IsByRefLikeAttribute
        Inherits Attribute
    End Class
End Namespace

<System.Runtime.CompilerServices.IsByRefLike>
Public Structure RefLikePoint
    Public Property X As Integer
End Structure

Public Class C
    Public Shared Sub M(rs As RefLikePoint)
    End Sub
End Class"
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = CreateMethodContext(runtime, "C.M")
                Dim td = New CompilationTestData()
                Dim err As String = Nothing
                Dim props As ResultProperties = Nothing
                Dim miss As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim res = context.CompileExpression("rs With {.X = 99}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props, err, miss, Nothing, td)
                Assert.Null(err)
                Assert.NotNull(res)
                Dim m0IL = td.GetMethodData("<>x.<>m0").GetMethodIL()
                Assert.DoesNotContain("<>StructureWithSetProperty", m0IL)
                Assert.DoesNotContain("box", m0IL)
                Assert.Contains("RefLikePoint.set_X", m0IL)
            End Using
        End Sub

        <Fact>
        Public Sub LF2_OrdinaryInitializer_Legacy1713_And_OrdinaryCompiled_Unchanged()
            Const source = "
Option Strict On
Option Infer On
Option Explicit On

Public Structure PointRecord
    Public Property X As Integer
    Public Property Y As Integer
End Structure

Public Class C
    Public Shared Function CompiledWith(pt As PointRecord) As PointRecord
        Return pt With {.X = 99}
    End Function

    Public Shared Sub M(pt As PointRecord)
    End Sub
End Class"
            ' 1. Ordinary compiled VB.Next IL is completely unchanged (no EE helper, no MethodBase.Invoke).
            Dim compiled = CompileAndVerify(
                CreateCompilationWithMscorlib40({Parse(source, s_vbNext)}, references:={MsvbRef}, options:=TestOptions.ReleaseDll))
            compiled.VerifyIL("C.CompiledWith",
"{
  // Code size       13 (0xd)
  .maxstack  2
  .locals init (PointRecord V_0)
  IL_0000:  ldarg.0
  IL_0001:  stloc.0
  IL_0002:  ldloca.s   V_0
  IL_0004:  ldc.i4.s   99
  IL_0006:  call       ""Sub PointRecord.set_X(Integer)""
  IL_000b:  ldloc.0
  IL_000c:  ret
}")

            ' 2. Ordinary structure initializer in VB.Next EE (New PointRecord With {.X = 99, .Y = 2}) is NOT rewritten.
            Dim compVbNext = CreateCompilationWithMscorlib40(
                {Parse(source, s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)
            Using runtime = CreateRuntimeInstance(compVbNext, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = CreateMethodContext(runtime, "C.M")
                Dim initTd = New CompilationTestData()
                Dim initErr As String = Nothing
                Dim initProps As ResultProperties = Nothing
                Dim initMiss As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim initRes = context.CompileExpression("New PointRecord With {.X = 99, .Y = 2}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, initProps, initErr, initMiss, Nothing, initTd)
                Assert.Null(initErr)
                Dim initIL = initTd.GetMethodData("<>x.<>m0").GetMethodIL()
                Assert.DoesNotContain("<>StructureWithSetProperty", initIL)
                Assert.Contains("PointRecord.set_X", initIL)
                Assert.Contains("PointRecord.set_Y", initIL)
            End Using

            ' 3. Legacy VB 17.13 EE context does NOT enable the helper and does NOT emit <>StructureWithSetProperty.
            Const legacySource = "
Option Strict On
Public Structure PointRecord
    Public Property X As Integer
End Structure
Public Class C
    Public Shared Sub M(pt As PointRecord)
    End Sub
End Class"
            Dim comp1713 = CreateCompilationWithMscorlib40(
                {Parse(legacySource, s_vb17_13)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)
            Using runtime1713 = CreateRuntimeInstance(comp1713, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context1713 = DirectCast(CreateMethodContext(runtime1713, "C.M"), EvaluationContext)
                Assert.False(context1713.IsStructureWithPropertyHelperEnabled)
                Dim td1713 = New CompilationTestData()
                Dim err1713 As String = Nothing
                Dim props1713 As ResultProperties = Nothing
                Dim miss1713 As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim res1713 = context1713.CompileExpression("New PointRecord With {.X = 99}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props1713, err1713, miss1713, Nothing, td1713)
                Assert.Null(err1713)
                Assert.False(td1713.Methods.Keys.Any(Function(k) k.Name.Contains("<>StructureWithSetProperty")))
            End Using
        End Sub

        <Fact>
        Public Sub LF2_UserDefinedSetter_PropagatesException_WithoutMicrosoftVisualBasicReference()
            Const source = "
Option Strict On
Option Infer On
Option Explicit On
Imports System

Public Structure ValidatedPointNoVb
    Private _x As Integer
    Public Shared SetterCalls As Integer

    Public Property X As Integer
        Get
            Return _x
        End Get
        Set(value As Integer)
            SetterCalls += 1
            If value < 0 Then
                Throw New InvalidOperationException(""X must be non-negative"")
            End If
            _x = value * 10
        End Set
    End Property

    Public Property Y As Integer
End Structure

Public Class C
    Public Shared Function Make(x As Integer, y As Integer) As ValidatedPointNoVb
        Dim p As New ValidatedPointNoVb()
        p.X = x
        p.Y = y
        ValidatedPointNoVb.SetterCalls = 0
        Return p
    End Function

    Public Shared Sub M(pt As ValidatedPointNoVb)
    End Sub
End Class"
            ' Compile debuggee WITHOUT Microsoft.VisualBasic reference (mscorlib only).
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vbNext)},
                references:=Array.Empty(Of MetadataReference)(),
                options:=TestOptions.DebugDll)
            Dim debuggeeAsm = CompileAndLoadDebuggee(comp)

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = CreateMethodContext(runtime, "C.M")
                Dim containerType = debuggeeAsm.GetType("C", throwOnError:=True)
                Dim vpType = debuggeeAsm.GetType("ValidatedPointNoVb", throwOnError:=True)
                Dim setterCallsField = vpType.GetField("SetterCalls")
                Dim orig = containerType.GetMethod("Make").Invoke(Nothing, New Object() {1, 2})
                Assert.Equal(0, CInt(setterCallsField.GetValue(Nothing)))

                ' Successful mutation without Microsoft.VisualBasic reference.
                Dim td1 = New CompilationTestData()
                Dim err1 As String = Nothing
                Dim props1 As ResultProperties = Nothing
                Dim miss1 As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim res1 = context.CompileExpression("pt With {.X = 7}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props1, err1, miss1, Nothing, td1)
                Assert.Null(err1)
                Dim helperIL = td1.GetMethodData("<>x.<>StructureWithSetProperty").GetMethodIL()
                Assert.DoesNotContain("GetObjectValue", helperIL)
                Assert.DoesNotContain("ProjectData", helperIL)
                Assert.Contains("System.Reflection.TargetInvocationException", helperIL)
                Assert.Contains("get_InnerException", helperIL)

                Dim copy1 = ExecuteEvaluatedMethod(debuggeeAsm, res1, orig)
                Assert.Equal(1, CInt(setterCallsField.GetValue(Nothing)))
                Assert.Equal(70, CInt(vpType.GetProperty("X").GetValue(copy1)))
                Assert.Equal(2, CInt(vpType.GetProperty("Y").GetValue(copy1)))
                Assert.Equal(10, CInt(vpType.GetProperty("X").GetValue(orig)))

                ' Throwing setter must unwrap TargetInvocationException even without Microsoft.VisualBasic reference.
                Dim err2 As String = Nothing
                Dim props2 As ResultProperties = Nothing
                Dim miss2 As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim res2 = context.CompileExpression("pt With {.X = -1}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props2, err2, miss2, Nothing, Nothing)
                Assert.Null(err2)
                Dim outerTie = Assert.Throws(Of TargetInvocationException)(Function() ExecuteEvaluatedMethod(debuggeeAsm, res2, orig))
                Dim directEx = Assert.IsType(Of InvalidOperationException)(outerTie.InnerException)
                Assert.Equal("X must be non-negative", directEx.Message)
                Assert.Equal(2, CInt(setterCallsField.GetValue(Nothing)))
            End Using
        End Sub

        <Fact>
        Public Sub LF2_NestedStructureInGenericOuterType_UsesTwoArgGetMethodFromHandle()
            Const source = "
Option Strict On
Option Infer On
Option Explicit On

Public Class Outer(Of T)
    Public Structure Inner
        Public Property Value As T
        Public Property Tag As Integer
    End Structure
End Class

Public Class C
    Public Shared Function Make(v As String, tag As Integer) As Outer(Of String).Inner
        Return New Outer(Of String).Inner With {.Value = v, .Tag = tag}
    End Function

    Public Shared Sub M(s As Outer(Of String).Inner)
    End Sub
End Class"
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)
            Dim debuggeeAsm = CompileAndLoadDebuggee(comp)

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = CreateMethodContext(runtime, "C.M")
                Dim containerType = debuggeeAsm.GetType("C", throwOnError:=True)
                Dim outerType = debuggeeAsm.GetType("Outer`1", throwOnError:=True).MakeGenericType(GetType(String))
                Dim innerType = outerType.GetNestedType("Inner", BindingFlags.Public).MakeGenericType(GetType(String))
                Dim orig = containerType.GetMethod("Make").Invoke(Nothing, New Object() {"initial", 5})

                Dim td = New CompilationTestData()
                Dim err As String = Nothing
                Dim props As ResultProperties = Nothing
                Dim miss As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim res = context.CompileExpression("s With {.Value = ""updated""}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props, err, miss, Nothing, td)
                Assert.Null(err)
                Dim m0IL = td.GetMethodData("<>x.<>m0").GetMethodIL()
                Assert.Contains("GetMethodFromHandle(System.RuntimeMethodHandle, System.RuntimeTypeHandle)", m0IL)
                Assert.Contains("<>StructureWithSetProperty", m0IL)
                Assert.DoesNotContain("GetObjectValue", m0IL)

                Dim copy = ExecuteEvaluatedMethod(debuggeeAsm, res, orig)
                Assert.Equal("updated", CStr(innerType.GetProperty("Value").GetValue(copy)))
                Assert.Equal(5, CInt(innerType.GetProperty("Tag").GetValue(copy)))
                Assert.Equal("initial", CStr(innerType.GetProperty("Value").GetValue(orig)))
                Assert.Equal(5, CInt(innerType.GetProperty("Tag").GetValue(orig)))
            End Using
        End Sub

        <Fact>
        Public Sub LF2_RestrictedAndByRefLikeParameterBoundaries_SkippedGracefully()
            Const source = "
Option Strict On
Option Infer On
Option Explicit On
Imports System

Namespace System.Runtime.CompilerServices
    <AttributeUsage(AttributeTargets.Struct)>
    Public NotInheritable Class IsByRefLikeAttribute
        Inherits Attribute
    End Class
End Namespace

<System.Runtime.CompilerServices.IsByRefLike>
Public Structure RefLikeVal
    Public Field As Integer
End Structure

Public Structure BoundaryHolder
    Public Property Normal As Integer
    Public WriteOnly Property RefLikeProp As RefLikeVal
        Set(value As RefLikeVal)
        End Set
    End Property
End Structure

Public Class C
    Public Shared Sub M(h As BoundaryHolder, rlv As RefLikeVal)
    End Sub
End Class"
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = CreateMethodContext(runtime, "C.M")

                ' 1. ByRefLike-only property assignment is skipped gracefully (no boxing, no helper call).
                Dim td1 = New CompilationTestData()
                Dim err1 As String = Nothing
                Dim props1 As ResultProperties = Nothing
                Dim miss1 As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim res1 = context.CompileExpression("h With {.RefLikeProp = rlv}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props1, err1, miss1, Nothing, td1)
                Assert.Null(err1)
                Assert.NotNull(res1)
                Dim il1 = td1.GetMethodData("<>x.<>m0").GetMethodIL()
                Assert.DoesNotContain("<>StructureWithSetProperty", il1)
                Assert.DoesNotContain("box", il1)
                Assert.Contains("BoundaryHolder.set_RefLikeProp", il1)

                ' 2. Mixed With expression: normal property is rewritten via helper while ByRefLike property stays direct.
                Dim td2 = New CompilationTestData()
                Dim err2 As String = Nothing
                Dim props2 As ResultProperties = Nothing
                Dim miss2 As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim res2 = context.CompileExpression("h With {.Normal = 11, .RefLikeProp = rlv}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props2, err2, miss2, Nothing, td2)
                Assert.Null(err2)
                Assert.NotNull(res2)
                Dim il2 = td2.GetMethodData("<>x.<>m0").GetMethodIL()
                Assert.Contains("<>StructureWithSetProperty", il2)
                Assert.Contains("BoundaryHolder.set_Normal", il2)
                Assert.Contains("BoundaryHolder.set_RefLikeProp", il2)
                Assert.DoesNotContain("GetObjectValue", il2)
            End Using
        End Sub

    End Class
End Namespace
