' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.IO
Imports System.Reflection
Imports System.Runtime.InteropServices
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

    Public Class VbNextIde3dRemediationTests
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
            Return ExecuteEvaluatedMethodWithExtraAssemblies(
                New Assembly() {debuggeeAssembly},
                compileResult,
                args)
        End Function

        Private Shared Function ExecuteEvaluatedMethodWithExtraAssemblies(
            extraAssemblies As Assembly(),
            compileResult As CompileResult,
            ParamArray args As Object()
        ) As Object
            Dim resolver As ResolveEventHandler =
                Function(sender, e)
                    Dim requested = New AssemblyName(e.Name)
                    For Each asm In extraAssemblies
                        If asm Is Nothing Then
                            Continue For
                        End If
                        If String.Equals(e.Name, asm.FullName, StringComparison.OrdinalIgnoreCase) OrElse
                           String.Equals(requested.Name, asm.GetName().Name, StringComparison.OrdinalIgnoreCase) Then
                            Return asm
                        End If
                    Next
                    Return Nothing
                End Function

            AddHandler System.AppDomain.CurrentDomain.AssemblyResolve, resolver
            Try
                Dim evalAsm = Assembly.Load(compileResult.Assembly.ToArray())
                Dim evalType = evalAsm.GetType(compileResult.TypeName, throwOnError:=True)
                Dim evalMethod = evalType.GetMethod(compileResult.MethodName, BindingFlags.Public Or BindingFlags.NonPublic Or BindingFlags.Static)
                Assert.NotNull(evalMethod)
                Return evalMethod.Invoke(Nothing, args)
            Finally
                RemoveHandler System.AppDomain.CurrentDomain.AssemblyResolve, resolver
            End Try
        End Function

        Private Shared Function ThrowMissingMetadata(identity As AssemblyIdentity) As IntPtr
            Throw New COMException("Missing metadata: " & identity.GetDisplayName(), DkmExceptionUtilities.CORDBG_E_MISSING_METADATA)
        End Function

        <Fact>
        Public Sub LF1_MissingRuntimeHelper_MicrosoftVisualBasicCore_RetryAndExecutionSucceeds()
            Const vbCoreSource = "
Imports System

Namespace Microsoft.VisualBasic.CompilerServices
    Public NotInheritable Class Operators
        Public Shared Function CompareString(Left As String, Right As String, TextCompare As Boolean) As Integer
            Return String.Compare(Left, Right, If(TextCompare, StringComparison.OrdinalIgnoreCase, StringComparison.Ordinal))
        End Function
    End Class

    Public NotInheritable Class Conversions
        Public Overloads Shared Function ToString(Value As Object) As String
            If Value Is Nothing Then
                Return Nothing
            End If
            Return Value.ToString()
        End Function
    End Class

    <AttributeUsage(AttributeTargets.Class)>
    Public NotInheritable Class StandardModuleAttribute
        Inherits Attribute
    End Class
End Namespace"
            Dim vbCoreComp = CreateCompilationWithMscorlib40(
                {Parse(vbCoreSource)},
                options:=TestOptions.ReleaseDll,
                assemblyName:="Microsoft.VisualBasic.Core")
            Dim vbCoreRef = vbCoreComp.EmitToImageReference()
            Dim vbCoreModule = vbCoreRef.ToModuleInstance()
            Dim vbCoreAsm = CompileAndLoadDebuggee(vbCoreComp)

            Const debuggeeSource = "
Option Strict On
Option Infer On
Option Explicit On

Imports System

Module Program
    Sub Main(items As String(), boxed As Object, i As Integer)
    End Sub
End Module"
            Dim debuggeeComp = CreateCompilationWithMscorlib40(
                {Parse(debuggeeSource, s_vbNext)},
                references:={vbCoreRef},
                options:=TestOptions.DebugDll.WithNullableContext(NullableContextOptions.Enable))
            Dim debuggeeAsm = CompileAndLoadDebuggee(debuggeeComp)

            Using runtime = CreateRuntimeInstance(debuggeeComp, references:={MscorlibRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim initialBlocks = runtime.Modules.Select(Function(m) m.MetadataBlock).ToImmutableArray()
                Dim itemsMatch = New String() {"alpha", "beta", "gamma", "delta"}
                Dim itemsOther = New String() {"alpha", "beta", "gamma", "omega"}
                Dim itemsCase = New String() {"alpha", "beta", "gamma", "DELTA"}

                For Each expr In {
                    "items(^1) = ""delta"" AndAlso i = 2",
                    "CType(boxed, String?)",
                    "CType(boxed, String)",
                    "CStr(boxed)"
                }
                    Dim initialContext = CreateMethodContext(runtime, "Program.Main")
                    Dim initProps As ResultProperties = Nothing
                    Dim initError As String = Nothing
                    Dim initMissing As ImmutableArray(Of AssemblyIdentity) = Nothing
                    initialContext.CompileExpression(
                        expr,
                        DkmEvaluationFlags.TreatAsExpression,
                        NoAliases,
                        DebuggerDiagnosticFormatter.Instance,
                        initProps,
                        initError,
                        initMissing,
                        EnsureEnglishUICulture.PreferredOrNull,
                        testData:=Nothing)
                    Assert.NotNull(initError)
                    Assert.Contains("BC35000", initError)
                    Assert.Contains(initMissing, Function(id) String.Equals(id.Name, "Microsoft.VisualBasic.Core", StringComparison.OrdinalIgnoreCase))

                    Dim retryError As String = Nothing
                    Dim retryTestData As CompilationTestData = Nothing
                    Dim requestedNames = New List(Of String)()
                    Dim retryResult = ExpressionCompilerTestHelpers.CompileExpressionWithRetry(
                        initialBlocks,
                        expr,
                        ImmutableArray(Of [Alias]).Empty,
                        Function(blocks, useReferencedModulesOnly)
                            Dim updatedRuntime = New RuntimeInstance(
                                blocks.Select(Function(b)
                                                  If b.Pointer = vbCoreModule.MetadataBlock.Pointer Then
                                                      Return vbCoreModule
                                                  End If
                                                  Return runtime.Modules.First(Function(m) m.MetadataBlock.Pointer = b.Pointer)
                                              End Function).ToImmutableArray(),
                                DebugInformationFormat.PortablePdb)
                            Return CreateMethodContext(updatedRuntime, "Program.Main")
                        End Function,
                        Function(assemblyIdentity As AssemblyIdentity, ByRef uSize As UInteger)
                            requestedNames.Add(assemblyIdentity.GetDisplayName())
                            If String.Equals(assemblyIdentity.Name, "Microsoft.VisualBasic.Core", StringComparison.OrdinalIgnoreCase) Then
                                uSize = CUInt(vbCoreModule.MetadataBlock.Size)
                                Return vbCoreModule.MetadataBlock.Pointer
                            End If
                            Return ThrowMissingMetadata(assemblyIdentity)
                        End Function,
                        errorMessage:=retryError,
                        testData:=retryTestData)

                    Assert.True(retryError Is Nothing, $"{expr}: {retryError}")
                    Assert.NotNull(retryResult)
                    Assert.Contains(requestedNames, Function(n) n.StartsWith("Microsoft.VisualBasic.Core", StringComparison.OrdinalIgnoreCase))
                    Dim il = retryTestData.GetMethodData("<>x.<>m0").GetMethodIL()
                    If expr.Contains("=") Then
                        Assert.Contains("Operators.CompareString", il)
                        Assert.DoesNotContain("String.Equals", il)
                        Assert.Equal(True, CBool(ExecuteEvaluatedMethodWithExtraAssemblies({debuggeeAsm, vbCoreAsm}, retryResult, itemsMatch, "hello-nullable", 2)))
                        Assert.Equal(False, CBool(ExecuteEvaluatedMethodWithExtraAssemblies({debuggeeAsm, vbCoreAsm}, retryResult, itemsMatch, "hello-nullable", 1)))
                        Assert.Equal(False, CBool(ExecuteEvaluatedMethodWithExtraAssemblies({debuggeeAsm, vbCoreAsm}, retryResult, itemsOther, "hello-nullable", 2)))
                        Assert.Equal(False, CBool(ExecuteEvaluatedMethodWithExtraAssemblies({debuggeeAsm, vbCoreAsm}, retryResult, itemsCase, "hello-nullable", 2)))
                    Else
                        Assert.Contains("Conversions.ToString", il)
                        Assert.Equal("hello-nullable", CStr(ExecuteEvaluatedMethodWithExtraAssemblies({debuggeeAsm, vbCoreAsm}, retryResult, itemsMatch, CObj("hello-nullable"), 2)))
                        Assert.Null(ExecuteEvaluatedMethodWithExtraAssemblies({debuggeeAsm, vbCoreAsm}, retryResult, itemsMatch, Nothing, 2))
                        Assert.Equal("42", CStr(ExecuteEvaluatedMethodWithExtraAssemblies({debuggeeAsm, vbCoreAsm}, retryResult, itemsMatch, CObj(42), 2)))
                    End If
                Next
            End Using
        End Sub

        <Fact>
        Public Sub LF1_MissingRuntimeHelper_NetFramework_FullAssemblyRefIdentityRetryAndExecutionSucceeds()
            Const debuggeeSource = "
Option Strict On
Option Infer On
Option Explicit On

Imports System

Module Program
    Sub Main(items As String(), boxed As Object, i As Integer)
    End Sub
End Module"
            Dim debuggeeComp = CreateCompilationWithMscorlib40(
                {Parse(debuggeeSource, s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll.WithNullableContext(NullableContextOptions.Enable))
            Dim debuggeeAsm = CompileAndLoadDebuggee(debuggeeComp)

            Dim msvbModule = MsvbRef.ToModuleInstance()
            Using runtime = CreateRuntimeInstance(debuggeeComp, references:={MscorlibRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim initialBlocks = runtime.Modules.Select(Function(m) m.MetadataBlock).ToImmutableArray()
                Dim itemsMatch = New String() {"alpha", "beta", "gamma", "delta"}
                Dim itemsOther = New String() {"alpha", "beta", "gamma", "omega"}
                Dim itemsCase = New String() {"alpha", "beta", "gamma", "DELTA"}

                For Each expr In {
                    "items(^1) = ""delta"" AndAlso i = 2",
                    "CType(boxed, String?)",
                    "CType(boxed, String)",
                    "CStr(boxed)"
                }
                    Dim retryError As String = Nothing
                    Dim retryTestData As CompilationTestData = Nothing
                    Dim requestedIdentities = New List(Of AssemblyIdentity)()
                    Dim retryResult = ExpressionCompilerTestHelpers.CompileExpressionWithRetry(
                        initialBlocks,
                        expr,
                        ImmutableArray(Of [Alias]).Empty,
                        Function(blocks, useReferencedModulesOnly)
                            Dim updatedRuntime = New RuntimeInstance(
                                blocks.Select(Function(b)
                                                  If b.Pointer = msvbModule.MetadataBlock.Pointer Then
                                                      Return msvbModule
                                                  End If
                                                  Return runtime.Modules.First(Function(m) m.MetadataBlock.Pointer = b.Pointer)
                                              End Function).ToImmutableArray(),
                                DebugInformationFormat.PortablePdb)
                            Return CreateMethodContext(updatedRuntime, "Program.Main")
                        End Function,
                        Function(assemblyIdentity As AssemblyIdentity, ByRef uSize As UInteger)
                            requestedIdentities.Add(assemblyIdentity)
                            If String.Equals(assemblyIdentity.Name, "Microsoft.VisualBasic", StringComparison.OrdinalIgnoreCase) AndAlso
                               (assemblyIdentity.HasPublicKey OrElse Not assemblyIdentity.PublicKeyToken.IsEmpty) Then
                                uSize = CUInt(msvbModule.MetadataBlock.Size)
                                Return msvbModule.MetadataBlock.Pointer
                            End If
                            Return ThrowMissingMetadata(assemblyIdentity)
                        End Function,
                        errorMessage:=retryError,
                        testData:=retryTestData)

                    Assert.True(retryError Is Nothing, $"{expr}: Retry failed: {retryError}; requested: {String.Join("; ", requestedIdentities.Select(Function(id) id.GetDisplayName()))}")
                    Assert.NotNull(retryResult)
                    Assert.Contains(requestedIdentities, Function(id) String.Equals(id.Name, "Microsoft.VisualBasic", StringComparison.OrdinalIgnoreCase) AndAlso Not id.PublicKeyToken.IsEmpty)
                    Dim il = retryTestData.GetMethodData("<>x.<>m0").GetMethodIL()
                    If expr.Contains("=") Then
                        Assert.Contains("Operators.CompareString", il)
                        Assert.DoesNotContain("String.Equals", il)
                        Assert.Equal(True, CBool(ExecuteEvaluatedMethod(debuggeeAsm, retryResult, itemsMatch, "hello-nullable", 2)))
                        Assert.Equal(False, CBool(ExecuteEvaluatedMethod(debuggeeAsm, retryResult, itemsMatch, "hello-nullable", 1)))
                        Assert.Equal(False, CBool(ExecuteEvaluatedMethod(debuggeeAsm, retryResult, itemsOther, "hello-nullable", 2)))
                        Assert.Equal(False, CBool(ExecuteEvaluatedMethod(debuggeeAsm, retryResult, itemsCase, "hello-nullable", 2)))
                    Else
                        Assert.Contains("Conversions.ToString", il)
                        Assert.Equal("hello-nullable", CStr(ExecuteEvaluatedMethod(debuggeeAsm, retryResult, itemsMatch, CObj("hello-nullable"), 2)))
                        Assert.Null(ExecuteEvaluatedMethod(debuggeeAsm, retryResult, itemsMatch, Nothing, 2))
                        Assert.Equal("42", CStr(ExecuteEvaluatedMethod(debuggeeAsm, retryResult, itemsMatch, CObj(42), 2)))
                    End If
                Next
            End Using
        End Sub

        <Fact>
        Public Sub LF1_MissingRuntimeHelper_PreservesVbRuntimeSemanticsAndVb17_13()
            Const source = "
Module Program
    Sub Main(a As String, b As String)
    End Sub
End Module"
            Dim debuggeeComp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vb17_13)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)
            Dim debuggeeAsm = CompileAndLoadDebuggee(debuggeeComp)
            Dim msvbModule = MsvbRef.ToModuleInstance()

            Using runtime = CreateRuntimeInstance(debuggeeComp, references:={MscorlibRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim initialBlocks = runtime.Modules.Select(Function(m) m.MetadataBlock).ToImmutableArray()
                Dim retryError As String = Nothing
                Dim retryTestData As CompilationTestData = Nothing
                Dim retryResult = ExpressionCompilerTestHelpers.CompileExpressionWithRetry(
                    initialBlocks,
                    "a = b",
                    ImmutableArray(Of [Alias]).Empty,
                    Function(blocks, useReferencedModulesOnly)
                        Dim updatedRuntime = New RuntimeInstance(
                            blocks.Select(Function(b)
                                              If b.Pointer = msvbModule.MetadataBlock.Pointer Then
                                                  Return msvbModule
                                              End If
                                              Return runtime.Modules.First(Function(m) m.MetadataBlock.Pointer = b.Pointer)
                                          End Function).ToImmutableArray(),
                            DebugInformationFormat.PortablePdb)
                        Return CreateMethodContext(updatedRuntime, "Program.Main")
                    End Function,
                    Function(assemblyIdentity As AssemblyIdentity, ByRef uSize As UInteger)
                        If String.Equals(assemblyIdentity.Name, "Microsoft.VisualBasic", StringComparison.OrdinalIgnoreCase) AndAlso
                           Not assemblyIdentity.PublicKeyToken.IsEmpty Then
                            uSize = CUInt(msvbModule.MetadataBlock.Size)
                            Return msvbModule.MetadataBlock.Pointer
                        End If
                        Return ThrowMissingMetadata(assemblyIdentity)
                    End Function,
                    errorMessage:=retryError,
                    testData:=retryTestData)

                Assert.Null(retryError)
                Assert.NotNull(retryResult)
                Dim il = retryTestData.GetMethodData("<>x.<>m0").GetMethodIL()
                Assert.Contains("Operators.CompareString", il)
                Assert.DoesNotContain("String.Equals", il)
                Assert.Contains("ldc.i4.0", il)

                ' Execute VB runtime string equality: Option Compare Binary semantics + VB Nothing = "" equivalence
                Assert.Equal(True, CBool(ExecuteEvaluatedMethod(debuggeeAsm, retryResult, "delta", "delta")))
                Assert.Equal(False, CBool(ExecuteEvaluatedMethod(debuggeeAsm, retryResult, "delta", "DELTA")))
                Assert.Equal(True, CBool(ExecuteEvaluatedMethod(debuggeeAsm, retryResult, Nothing, String.Empty)))
            End Using
        End Sub

        <Fact>
        Public Sub LF2_StructureWith_PropertyAndFieldBased_ILAndExecution()
            Const source = "
Option Strict On
Option Infer On
Option Explicit On

Public Structure PointRecord
    Public Property X As Integer
    Public Property Y As Integer
End Structure

Public Structure FieldPoint
    Public X As Integer
    Public Y As Integer
End Structure

Public Class C
    Public Shared Function MakePoint(x As Integer, y As Integer) As PointRecord
        Return New PointRecord With {.X = x, .Y = y}
    End Function

    Public Shared Function MakeFieldPoint(x As Integer, y As Integer) As FieldPoint
        Return New FieldPoint With {.X = x, .Y = y}
    End Function

    Public Shared Sub M(pt As PointRecord, fp As FieldPoint)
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
                Dim ptType = debuggeeAsm.GetType("PointRecord", throwOnError:=True)
                Dim ptOrig = containerType.GetMethod("MakePoint").Invoke(Nothing, New Object() {1, 2})

                Dim fpType = debuggeeAsm.GetType("FieldPoint", throwOnError:=True)
                Dim fpOrig = containerType.GetMethod("MakeFieldPoint").Invoke(Nothing, New Object() {1, 2})

                Dim propTd = New CompilationTestData()
                Dim propErr As String = Nothing
                Dim propProps As ResultProperties = Nothing
                Dim propMiss As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim propRes = context.CompileExpression("pt With {.X = 99}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, propProps, propErr, propMiss, Nothing, propTd)
                Assert.Null(propErr)
                Assert.NotNull(propRes)
                propTd.GetMethodData("<>x.<>m0").VerifyIL(
"{
  // Code size       48 (0x30)
  .maxstack  6
  .locals init (Object V_0,
                Integer V_1)
  IL_0000:  ldarg.0
  IL_0001:  ldc.i4.s   99
  IL_0003:  stloc.1
  IL_0004:  box        ""PointRecord""
  IL_0009:  stloc.0
  IL_000a:  ldloc.0
  IL_000b:  ldtoken    ""Sub PointRecord.set_X(Integer)""
  IL_0010:  call       ""Function System.Reflection.MethodBase.GetMethodFromHandle(System.RuntimeMethodHandle) As System.Reflection.MethodBase""
  IL_0015:  ldc.i4.1
  IL_0016:  newarr     ""Object""
  IL_001b:  dup
  IL_001c:  ldc.i4.0
  IL_001d:  ldloc.1
  IL_001e:  box        ""Integer""
  IL_0023:  stelem.ref
  IL_0024:  call       ""Sub <>x.<>StructureWithSetProperty(Object, System.Reflection.MethodBase, Object())""
  IL_0029:  ldloc.0
  IL_002a:  unbox.any  ""PointRecord""
  IL_002f:  ret
}")
                Dim ptCopy = ExecuteEvaluatedMethod(debuggeeAsm, propRes, ptOrig, fpOrig)
                Assert.Equal(99, CInt(ptType.GetProperty("X").GetValue(ptCopy)))
                Assert.Equal(2, CInt(ptType.GetProperty("Y").GetValue(ptCopy)))
                Assert.Equal(1, CInt(ptType.GetProperty("X").GetValue(ptOrig)))
                Assert.Equal(2, CInt(ptType.GetProperty("Y").GetValue(ptOrig)))

                Dim propMemberErr As String = Nothing
                Dim propMemberProps As ResultProperties = Nothing
                Dim propMemberMiss As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim propMemberRes = context.CompileExpression("(pt With {.X = 99}).X", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, propMemberProps, propMemberErr, propMemberMiss, Nothing, Nothing)
                Assert.Null(propMemberErr)
                Assert.Equal(99, CInt(ExecuteEvaluatedMethod(debuggeeAsm, propMemberRes, ptOrig, fpOrig)))
                Assert.Equal(1, CInt(ptType.GetProperty("X").GetValue(ptOrig)))

                Dim fieldTd = New CompilationTestData()
                Dim fieldErr As String = Nothing
                Dim fieldProps As ResultProperties = Nothing
                Dim fieldMiss As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim fieldRes = context.CompileExpression("fp With {.X = 99}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, fieldProps, fieldErr, fieldMiss, Nothing, fieldTd)
                Assert.Null(fieldErr)
                Assert.NotNull(fieldRes)
                fieldTd.GetMethodData("<>x.<>m0").VerifyIL(
"{
  // Code size       13 (0xd)
  .maxstack  2
  .locals init (FieldPoint V_0)
  IL_0000:  ldarg.1
  IL_0001:  stloc.0
  IL_0002:  ldloca.s   V_0
  IL_0004:  ldc.i4.s   99
  IL_0006:  stfld      ""FieldPoint.X As Integer""
  IL_000b:  ldloc.0
  IL_000c:  ret
}")
                Dim fpCopy = ExecuteEvaluatedMethod(debuggeeAsm, fieldRes, ptOrig, fpOrig)
                Assert.Equal(99, CInt(fpType.GetField("X").GetValue(fpCopy)))
                Assert.Equal(2, CInt(fpType.GetField("Y").GetValue(fpCopy)))
                Assert.Equal(1, CInt(fpType.GetField("X").GetValue(fpOrig)))
                Assert.Equal(2, CInt(fpType.GetField("Y").GetValue(fpOrig)))
            End Using
        End Sub

        <Fact>
        Public Sub LF3_AnonymousWith_MetadataDefinedLocal_UpdatesAndPreservesOriginal()
            Const source = "
Option Strict On
Option Infer On
Option Explicit On

Public Class C
    Public Shared Function CreateAnon() As Object
        Return New With {.Tag = ""v1"", .Count = 10}
    End Function

    Public Shared Function CreateKeyed() As Object
        Return New With {Key .Id = 7, .Label = ""orig""}
    End Function

    Public Shared Sub M()
        Dim anon = New With {.Tag = ""v1"", .Count = 10}
        Dim keyed = New With {Key .Id = 7, .Label = ""orig""}
        System.Console.WriteLine(anon.Tag & keyed.Label)
    End Sub
End Class"
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)
            Dim debuggeeAsm = CompileAndLoadDebuggee(comp)

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = CreateMethodContext(runtime, "C.M")

                For Each expr In {
                    "anon With {.Count = 99}",
                    "(anon With {.Count = 99}).Tag",
                    "(anon With {.Count = 99}).Count",
                    "keyed With {.Label = ""updated""}"
                }
                    Dim err As String = Nothing
                    Dim props As ResultProperties = Nothing
                    Dim miss As ImmutableArray(Of AssemblyIdentity) = Nothing
                    Dim res = context.CompileExpression(expr, DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props, err, miss, Nothing, Nothing)
                    Assert.True(err Is Nothing, $"{expr}: {err}")
                    Assert.NotNull(res)
                Next

                Dim containerType = debuggeeAsm.GetType("C", throwOnError:=True)
                Dim anonOrig = containerType.GetMethod("CreateAnon").Invoke(Nothing, Nothing)
                Dim keyedOrig = containerType.GetMethod("CreateKeyed").Invoke(Nothing, Nothing)

                Dim ilTd = New CompilationTestData()
                Dim ilErr As String = Nothing
                Dim ilProps As ResultProperties = Nothing
                Dim ilMiss As ImmutableArray(Of AssemblyIdentity) = Nothing
                context.CompileExpression("anon With {.Count = 99}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, ilProps, ilErr, ilMiss, Nothing, ilTd)
                Assert.Null(ilErr)
                Dim il = ilTd.GetMethodData("<>x.<>m0").GetMethodIL()
                Assert.Contains("get_Tag", il)
                Assert.Contains("ldc.i4.s   99", il)
                Assert.Contains("newobj", il)
                Assert.Contains("VB$AnonymousType_0", il)

                Assert.Equal("v1", CStr(anonOrig.GetType().GetProperty("Tag").GetValue(anonOrig)))
                Assert.Equal(10, CInt(anonOrig.GetType().GetProperty("Count").GetValue(anonOrig)))
                Assert.Equal(7, CInt(keyedOrig.GetType().GetProperty("Id").GetValue(keyedOrig)))
                Assert.Equal("orig", CStr(keyedOrig.GetType().GetProperty("Label").GetValue(keyedOrig)))
            End Using
        End Sub

        <Fact>
        Public Sub LF3_AnonymousWith_MetadataDefinedType_ExecutionUpdatesAndPreservesOriginal()
            Const closureBody = "
Option Strict On
Option Infer On
Option Explicit On

Imports System
Imports System.Runtime.CompilerServices
{0}

Public Class C
    Public Shared Function Run() As Object()
        Dim anon = New With {{.Tag = ""v1"", .Count = 10}}
        Dim keyed = New With {{Key .Id = 7, .Label = ""orig""}}
        Dim fn As Func(Of Object()) = Function() New Object() {{anon, keyed}}
        Return fn()
    End Function
End Class"
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(String.Format(closureBody, String.Empty), s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll,
                assemblyName:="AnonWithExecDebuggee")

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim probeAsm = CompileAndLoadDebuggee(comp)
                Dim probeClosure = probeAsm.GetTypes().First(Function(t) t.Name.Contains("Closure"))
                Dim probeLambda = probeClosure.GetMethods(BindingFlags.Public Or BindingFlags.NonPublic Or BindingFlags.Instance).First(Function(m) m.Name.Contains("Lambda"))
                Dim fullMethodName = $"{probeClosure.FullName.Replace("+", ".")}.{probeLambda.Name}"
                Dim context = CreateMethodContext(runtime, fullMethodName)

                Dim err1 As String = Nothing
                Dim props1 As ResultProperties = Nothing
                Dim miss1 As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim res1 = context.CompileExpression("anon With {.Count = 99}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props1, err1, miss1, Nothing, Nothing)
                Assert.Null(err1)
                Assert.NotNull(res1)
                Assert.Equal(DkmClrCompilationResultFlags.ReadOnlyResult, props1.Flags)

                Dim err2 As String = Nothing
                Dim props2 As ResultProperties = Nothing
                Dim miss2 As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim res2 = context.CompileExpression("keyed With {.Label = ""updated""}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props2, err2, miss2, Nothing, Nothing)
                Assert.Null(err2)
                Assert.NotNull(res2)
                Assert.Equal(DkmClrCompilationResultFlags.ReadOnlyResult, props2.Flags)

                Dim evalAsm1Name = Assembly.Load(res1.Assembly.ToArray()).GetName().Name
                Dim evalAsm2Name = Assembly.Load(res2.Assembly.ToArray()).GetName().Name
                Dim ivt = $"<Assembly: InternalsVisibleTo(""{evalAsm1Name}"")>" & vbCrLf &
                          $"<Assembly: InternalsVisibleTo(""{evalAsm2Name}"")>"
                Dim execComp = CreateCompilationWithMscorlib40(
                    {Parse(String.Format(closureBody, ivt), s_vbNext)},
                    references:={MsvbRef},
                    options:=TestOptions.DebugDll,
                    assemblyName:="AnonWithExecDebuggee")
                Dim debuggeeAsm = CompileAndLoadDebuggee(execComp)

                Dim displayClassType = debuggeeAsm.GetTypes().First(Function(t) t.Name.Contains("Closure"))
                Dim dcInstance = Activator.CreateInstance(displayClassType)
                Dim arr = DirectCast(debuggeeAsm.GetType("C").GetMethod("Run").Invoke(Nothing, Nothing), Object())
                Dim anonOrig = arr(0)
                Dim keyedOrig = arr(1)
                For Each f In displayClassType.GetFields(BindingFlags.Public Or BindingFlags.NonPublic Or BindingFlags.Instance)
                    If f.FieldType.IsInstanceOfType(anonOrig) Then
                        f.SetValue(dcInstance, anonOrig)
                    ElseIf f.FieldType.IsInstanceOfType(keyedOrig) Then
                        f.SetValue(dcInstance, keyedOrig)
                    End If
                Next

                Dim anonCopy = ExecuteEvaluatedMethod(debuggeeAsm, res1, dcInstance)
                Assert.NotNull(anonCopy)
                Assert.False(Object.ReferenceEquals(anonOrig, anonCopy))
                Assert.Equal("v1", CStr(anonCopy.GetType().GetProperty("Tag").GetValue(anonCopy)))
                Assert.Equal(99, CInt(anonCopy.GetType().GetProperty("Count").GetValue(anonCopy)))
                Assert.Equal("v1", CStr(anonOrig.GetType().GetProperty("Tag").GetValue(anonOrig)))
                Assert.Equal(10, CInt(anonOrig.GetType().GetProperty("Count").GetValue(anonOrig)))

                Dim keyedCopy = ExecuteEvaluatedMethod(debuggeeAsm, res2, dcInstance)
                Assert.NotNull(keyedCopy)
                Assert.False(Object.ReferenceEquals(keyedOrig, keyedCopy))
                Assert.Equal(7, CInt(keyedCopy.GetType().GetProperty("Id").GetValue(keyedCopy)))
                Assert.Equal("updated", CStr(keyedCopy.GetType().GetProperty("Label").GetValue(keyedCopy)))
                Assert.Equal(7, CInt(keyedOrig.GetType().GetProperty("Id").GetValue(keyedOrig)))
                Assert.Equal("orig", CStr(keyedOrig.GetType().GetProperty("Label").GetValue(keyedOrig)))
            End Using
        End Sub

        <Fact>
        Public Sub LF3_AnonymousWith_OrdinaryNamedTypes_NotClassifiedAsAnonymous()
            Const source = "
Option Strict On
Option Infer On
Option Explicit On

Imports System.Runtime.CompilerServices

Public NotInheritable Class OrdinaryPair(Of T0, T1)
    Public ReadOnly Property Tag As T0
    Public ReadOnly Property Count As T1
    Public Sub New(Tag As T0, Count As T1)
        Me.Tag = Tag
        Me.Count = Count
    End Sub
End Class

<CompilerGenerated>
Public NotInheritable Class CompilerGeneratedOrdinaryPair(Of T0, T1)
    Public ReadOnly Property Tag As T0
    Public ReadOnly Property Count As T1
    Public Sub New(Tag As T0, Count As T1)
        Me.Tag = Tag
        Me.Count = Count
    End Sub
End Class

Public Class C
    Public Shared Sub M(p As OrdinaryPair(Of String, Integer), cg As CompilerGeneratedOrdinaryPair(Of String, Integer))
    End Sub
End Class"
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = CreateMethodContext(runtime, "C.M")
                For Each expr In {"p With {.Count = 99}", "cg With {.Count = 99}"}
                    Dim err As String = Nothing
                    Dim props As ResultProperties = Nothing
                    Dim miss As ImmutableArray(Of AssemblyIdentity) = Nothing
                    Dim res = context.CompileExpression(expr, DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props, err, miss, Nothing, Nothing)
                    Assert.Null(res)
                    Assert.NotNull(err)
                    Assert.Contains("BC37377", err)
                Next
            End Using
        End Sub

        <Fact>
        Public Sub LF3_AnonymousWith_Vb17_13_Rejected()
            Const source = "
Public Class C
    Public Shared Sub M()
        Dim anon = New With {.Tag = ""v1"", .Count = 10}
        System.Console.WriteLine(anon.Tag)
    End Sub
End Class"
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vb17_13)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = CreateMethodContext(runtime, "C.M")
                Dim err As String = Nothing
                Dim props As ResultProperties = Nothing
                Dim miss As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim res = context.CompileExpression("anon With {.Count = 99}", DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props, err, miss, Nothing, Nothing)
                Assert.Null(res)
                Assert.NotNull(err)
            End Using
        End Sub

        <Fact>
        Public Sub LF4_CompositeExpressions_PureVsSideEffectFlags()
            Const source = "
Option Strict On
Option Infer On
Option Explicit On

Public Structure PointRecord
    Public Property X As Integer
    Public Property Y As Integer
End Structure

Public Structure FieldPoint
    Public X As Integer
    Public Y As Integer
End Structure

Public Structure CustomSetterPoint
    Private _x As Integer
    Public Property X As Integer
        Get
            Return _x
        End Get
        Set(value As Integer)
            _x = value
        End Set
    End Property
End Structure

Public Structure UserOpInt
    Public Value As Integer
    Public Shared Operator +(a As UserOpInt, b As UserOpInt) As Integer
        Return a.Value + b.Value
    End Operator
    Public Shared Operator -(a As UserOpInt) As Integer
        Return -a.Value
    End Operator
    Public Shared Widening Operator CType(a As UserOpInt) As Integer
        Return a.Value
    End Operator
End Structure

Public Class C
    Public Shared Function GetIdx() As Integer
        Return 1
    End Function

    Public Shared Function GetItems() As String()
        Return New String() {""a"", ""b"", ""c"", ""d""}
    End Function

    Public Shared Function GetPt() As PointRecord
        Return New PointRecord With {.X = 1, .Y = 2}
    End Function

    Public Shared Sub M(items As String(), pt As PointRecord, fp As FieldPoint, cp As CustomSetterPoint, u As UserOpInt)
        Dim anon = New With {.Tag = ""v1"", .Count = 10}
        System.Console.WriteLine(anon.Tag)
    End Sub
End Class"
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = CreateMethodContext(runtime, "C.M")

                ' Pure expressions must NOT report PotentialSideEffect
                CheckFlags(context, "items(1..3)", DkmClrCompilationResultFlags.ReadOnlyResult)
                CheckFlags(context, "items(1..3)(0)", DkmClrCompilationResultFlags.None)
                CheckFlags(context, "pt With {.X = 99}", DkmClrCompilationResultFlags.ReadOnlyResult)
                CheckFlags(context, "(pt With {.X = 99}).X", DkmClrCompilationResultFlags.ReadOnlyResult)
                CheckFlags(context, "fp With {.X = 99}", DkmClrCompilationResultFlags.ReadOnlyResult)
                CheckFlags(context, "anon With {.Count = 99}", DkmClrCompilationResultFlags.ReadOnlyResult)

                ' Genuine user-code side effects MUST preserve PotentialSideEffect
                CheckFlags(context, "GetItems()(1..3)", DkmClrCompilationResultFlags.PotentialSideEffect Or DkmClrCompilationResultFlags.ReadOnlyResult)
                CheckFlags(context, "items(GetIdx()..3)", DkmClrCompilationResultFlags.PotentialSideEffect Or DkmClrCompilationResultFlags.ReadOnlyResult)
                CheckFlags(context, "pt With {.X = GetIdx()}", DkmClrCompilationResultFlags.PotentialSideEffect Or DkmClrCompilationResultFlags.ReadOnlyResult)
                CheckFlags(context, "GetPt() With {.X = 99}", DkmClrCompilationResultFlags.PotentialSideEffect Or DkmClrCompilationResultFlags.ReadOnlyResult)
                CheckFlags(context, "cp With {.X = 99}", DkmClrCompilationResultFlags.PotentialSideEffect Or DkmClrCompilationResultFlags.ReadOnlyResult)
                CheckFlags(context, "pt With {.X = u + u}", DkmClrCompilationResultFlags.PotentialSideEffect Or DkmClrCompilationResultFlags.ReadOnlyResult)
                CheckFlags(context, "pt With {.X = -u}", DkmClrCompilationResultFlags.PotentialSideEffect Or DkmClrCompilationResultFlags.ReadOnlyResult)
                CheckFlags(context, "pt With {.X = u}", DkmClrCompilationResultFlags.PotentialSideEffect Or DkmClrCompilationResultFlags.ReadOnlyResult)
                CheckFlags(context, "anon With {.Count = GetIdx()}", DkmClrCompilationResultFlags.PotentialSideEffect Or DkmClrCompilationResultFlags.ReadOnlyResult)
            End Using
        End Sub

        <Fact>
        Public Sub SelectCaseExpression_MultiLineSupported_SingleLineColonObservation()
            Const source = "
Public Class C
    Public Shared Sub M(n As Integer)
    End Sub
End Class"
            Dim comp = CreateCompilationWithMscorlib40(
                {Parse(source, s_vbNext)},
                references:={MsvbRef},
                options:=TestOptions.DebugDll)
            Dim debuggeeAsm = CompileAndLoadDebuggee(comp)

            Using runtime = CreateRuntimeInstance(comp, references:={MscorlibRef, MsvbRef}, debugFormat:=DebugInformationFormat.PortablePdb)
                Dim context = CreateMethodContext(runtime, "C.M")

                Dim multiLine = "Select Case n" & vbCrLf & "Case Is >= 40" & vbCrLf & """high""" & vbCrLf & "Case Else" & vbCrLf & """low""" & vbCrLf & "End Select"
                Dim mlErr As String = Nothing
                Dim mlProps As ResultProperties = Nothing
                Dim mlMiss As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim mlRes = context.CompileExpression(multiLine, DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, mlProps, mlErr, mlMiss, Nothing, Nothing)
                Assert.Null(mlErr)
                Assert.NotNull(mlRes)
                Assert.Equal("high", CStr(ExecuteEvaluatedMethod(debuggeeAsm, mlRes, 42)))
                Assert.Equal("low", CStr(ExecuteEvaluatedMethod(debuggeeAsm, mlRes, 10)))

                Dim singleLine = "Select Case n : Case Is >= 40 : ""high"" : Case Else : ""low"" : End Select"
                Dim slErr As String = Nothing
                Dim slProps As ResultProperties = Nothing
                Dim slMiss As ImmutableArray(Of AssemblyIdentity) = Nothing
                Dim slRes = context.CompileExpression(singleLine, DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, slProps, slErr, slMiss, Nothing, Nothing)
                Assert.Null(slRes)
                Assert.NotNull(slErr)
                Assert.Contains("BC30095", slErr)
            End Using
        End Sub

        Private Shared Sub CheckFlags(context As EvaluationContext, expr As String, expectedFlags As DkmClrCompilationResultFlags)
            Dim err As String = Nothing
            Dim props As ResultProperties = Nothing
            Dim miss As ImmutableArray(Of AssemblyIdentity) = Nothing
            Dim res = context.CompileExpression(expr, DkmEvaluationFlags.TreatAsExpression, NoAliases, DebuggerDiagnosticFormatter.Instance, props, err, miss, Nothing, Nothing)
            Assert.True(err Is Nothing, $"{expr}: {err}")
            Assert.NotNull(res)
            Assert.True(expectedFlags = props.Flags, $"{expr}: expected {expectedFlags}, actual {props.Flags}")
        End Sub

    End Class
End Namespace

