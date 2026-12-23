' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Generic
Imports System.Linq
Imports Microsoft.CodeAnalysis.Emit
Imports Microsoft.CodeAnalysis.ExpressionEvaluator
Imports Microsoft.CodeAnalysis.ExpressionEvaluator.UnitTests
Imports Microsoft.CodeAnalysis.VisualBasic.UnitTests
Imports Microsoft.VisualStudio.Debugger.Evaluation
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.ExpressionEvaluator.UnitTests
    ''' <summary>
    ''' Regression tests for Defect 1 (t583u): Portable PDB compilation-level nullable context recording
    ''' and expression evaluator recovery across all four nullable modes, Visual Basic 17.13 controls,
    ''' Windows PDB controls, missing/malformed PDB options, and Edit and Continue version fallback.
    ''' </summary>
    Public Class VbNextIde3dNullableContextTests
        Inherits ExpressionCompilerTestBase

        Private Shared ReadOnly s_vbNext As VisualBasicParseOptions =
            TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)

        Private Shared ReadOnly s_vb17_13 As VisualBasicParseOptions =
            TestOptions.Regular.WithLanguageVersion(LanguageVersion.VisualBasic17_13)

        Private Const Source = "
Imports System.Collections.Generic

Class C
    Shared Sub M(obj As Object)
        System.Console.WriteLine(obj)
    End Sub
End Class
"

        Private Function CreateRuntime(
            parseOptions As VisualBasicParseOptions,
            nullableContext As NullableContextOptions,
            debugFormat As DebugInformationFormat) As RuntimeInstance

            Dim options = TestOptions.DebugDll.WithNullableContext(nullableContext)
            Dim comp = CreateCompilationWithMscorlib40(
                {Source},
                references:={MsvbRef, ValueTupleRef, SystemRuntimeFacadeRef},
                options:=options,
                parseOptions:=parseOptions)
            Return CreateRuntimeInstance(
                comp,
                references:={MscorlibRef, MsvbRef, ValueTupleRef, SystemRuntimeFacadeRef},
                debugFormat:=debugFormat)
        End Function

        <Theory>
        <InlineData(NullableContextOptions.Enable, "Enable", True)>
        <InlineData(NullableContextOptions.Annotations, "Annotations", True)>
        <InlineData(NullableContextOptions.Warnings, "Warnings", False)>
        <InlineData(NullableContextOptions.Disable, Nothing, False)>
        Public Sub PortablePdb_VbNext_AllFourNullableModes_PreserveRecordedAnnotationContext(
            nullableContext As NullableContextOptions,
            expectedPdbValue As String,
            expectNullableCastsAllowed As Boolean)

            Dim runtime = CreateRuntime(s_vbNext, nullableContext, DebugInformationFormat.PortablePdb)
            Dim symReader = runtime.Modules.Single(Function(m) m.SymReader IsNot Nothing).SymReader

            Assert.Equal("vbnext", PdbCompilationOptions.TryGetLanguageVersion(symReader, 1))
            Assert.Equal(expectedPdbValue, PdbCompilationOptions.TryGetNullableContextOptions(symReader, 1))

            Dim context = CreateMethodContext(runtime, "C.M")
            For Each expr In {
                "CType(obj, String?)",
                "DirectCast(obj, String?)",
                "TryCast(obj, String?)",
                "CType(obj, List(Of String?))",
                "CType(obj, String?())",
                "CType(obj, (Integer, String?))"
            }
                Dim errorMessage As String = Nothing
                Dim result = context.CompileExpression(
                    expr,
                    DkmEvaluationFlags.TreatAsExpression,
                    NoAliases,
                    errorMessage)

                If expectNullableCastsAllowed Then
                    Assert.True(errorMessage Is Nothing, $"{nullableContext} / {expr}: {errorMessage}")
                    Assert.NotNull(result)
                Else
                    Assert.NotNull(errorMessage)
                    Assert.Contains("BC33101", errorMessage)
                End If
            Next
        End Sub

        <Theory>
        <InlineData(NullableContextOptions.Disable)>
        <InlineData(NullableContextOptions.Enable)>
        <InlineData(NullableContextOptions.Annotations)>
        <InlineData(NullableContextOptions.Warnings)>
        Public Sub PortablePdb_Vb17_13_OmitsNullableOptionAndRejectsNullableReferenceCasts(
            nullableContext As NullableContextOptions)

            Dim runtime = CreateRuntime(s_vb17_13, nullableContext, DebugInformationFormat.PortablePdb)
            Dim symReader = runtime.Modules.Single(Function(m) m.SymReader IsNot Nothing).SymReader

            Assert.Equal("17.13", PdbCompilationOptions.TryGetLanguageVersion(symReader, 1))
            Assert.Null(PdbCompilationOptions.TryGetNullableContextOptions(symReader, 1))

            Dim context = CreateMethodContext(runtime, "C.M")
            Dim errorMessage As String = Nothing
            context.CompileExpression(
                "CType(obj, String?)",
                DkmEvaluationFlags.TreatAsExpression,
                NoAliases,
                errorMessage)

            Assert.NotNull(errorMessage)
            Assert.Contains("BC33101", errorMessage)
        End Sub

        <Fact>
        Public Sub WindowsPdb_VbNextEnable_RecordsNoNullableOptionAndRejectsNullableReferenceCasts()
            Dim runtime = CreateRuntime(s_vbNext, NullableContextOptions.Enable, DebugInformationFormat.Pdb)
            Dim symReader = runtime.Modules.Single(Function(m) m.SymReader IsNot Nothing).SymReader

            Assert.Null(PdbCompilationOptions.TryGetLanguageVersion(symReader, 1))
            Assert.Null(PdbCompilationOptions.TryGetNullableContextOptions(symReader, 1))

            Dim context = CreateMethodContext(runtime, "C.M")
            Dim errorMessage As String = Nothing
            context.CompileExpression(
                "CType(obj, String?)",
                DkmEvaluationFlags.TreatAsExpression,
                NoAliases,
                errorMessage)

            Assert.NotNull(errorMessage)
            Assert.Contains("BC33101", errorMessage)
        End Sub

        <Theory>
        <InlineData(Nothing, NullableContextOptions.Disable)>
        <InlineData("", NullableContextOptions.Disable)>
        <InlineData("Disable", NullableContextOptions.Disable)>
        <InlineData("Warnings", NullableContextOptions.Warnings)>
        <InlineData("Annotations", NullableContextOptions.Annotations)>
        <InlineData("Enable", NullableContextOptions.Enable)>
        <InlineData("annotations", NullableContextOptions.Annotations)>
        <InlineData("InvalidValue", NullableContextOptions.Disable)>
        <InlineData("99", NullableContextOptions.Disable)>
        Public Sub GetRecordedNullableContext_HandlesMissingValidAndMalformedPdbOptions(
            recordedValue As String,
            expected As NullableContextOptions)

            Dim actual = EvaluationContext.GetRecordedNullableContext(
                s_vbNext,
                Function(version) If(version = 1, recordedValue, Nothing),
                methodVersion:=1)

            Assert.Equal(expected, actual)
        End Sub

        <Fact>
        Public Sub GetRecordedNullableContext_Vb17_13_AlwaysReturnsDisable()
            Dim called = False
            Dim actual = EvaluationContext.GetRecordedNullableContext(
                s_vb17_13,
                Function(version)
                    called = True
                    Return "Enable"
                End Function,
                methodVersion:=1)

            Assert.Equal(NullableContextOptions.Disable, actual)
            Assert.False(called)
        End Sub

        <Fact>
        Public Sub GetRecordedNullableContext_EditAndContinueDeltaFallsBackToBaselineVersion1()
            Dim requested = New List(Of Integer)()
            Dim actual = EvaluationContext.GetRecordedNullableContext(
                s_vbNext,
                Function(version)
                    requested.Add(version)
                    Return If(version = 1, "Annotations", Nothing)
                End Function,
                methodVersion:=2)

            Assert.Equal(NullableContextOptions.Annotations, actual)
            Assert.Equal({2, 1}, requested.ToArray())
        End Sub

        <Fact>
        Public Sub PortablePdb_VbNextEnable_MethodVersion2_UsesBaselineNullableOption()
            Dim runtime = CreateRuntime(s_vbNext, NullableContextOptions.Enable, DebugInformationFormat.PortablePdb)
            Dim symReader = runtime.Modules.Single(Function(m) m.SymReader IsNot Nothing).SymReader

            Dim actual = EvaluationContext.GetRecordedNullableContext(
                s_vbNext,
                Function(version) PdbCompilationOptions.TryGetNullableContextOptions(symReader, version),
                methodVersion:=2)

            Assert.Equal(NullableContextOptions.Enable, actual)
        End Sub
    End Class
End Namespace
