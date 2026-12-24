' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.Reflection.Metadata
Imports System.Runtime.InteropServices
Imports Microsoft.CodeAnalysis.CodeGen
Imports Microsoft.CodeAnalysis.Emit
Imports Microsoft.CodeAnalysis.VisualBasic.Emit
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Utilities

Namespace Microsoft.CodeAnalysis.VisualBasic.ExpressionEvaluator

    ''' <summary>
    ''' Shared helper emitted beside &lt;&gt;m0 for debugger VB.Next structure With property assignments.
    ''' Invokes the real property setter on a boxed copy via <see cref="System.Reflection.MethodBase.Invoke(Object, Object())"/>
    ''' without <c>RuntimeHelpers.GetObjectValue</c> cloning, and emits a plain CLR <c>try/catch</c> handler for
    ''' <see cref="System.Reflection.TargetInvocationException"/> directly via <see cref="ILBuilder"/> so user setter
    ''' exceptions propagate faithfully without requiring <c>Microsoft.VisualBasic.CompilerServices.ProjectData</c>.
    ''' </summary>
    Friend NotInheritable Class StructureWithSetPropertyHelperSymbol
        Inherits SynthesizedMethodBase

        Friend Const MethodName As String = "<>StructureWithSetProperty"

        Private ReadOnly _parameters As ImmutableArray(Of ParameterSymbol)
        Private ReadOnly _voidType As TypeSymbol
        Private ReadOnly _objectType As TypeSymbol
        Private ReadOnly _methodBaseType As NamedTypeSymbol
        Private ReadOnly _objectArrayType As ArrayTypeSymbol
        Private ReadOnly _invokeMethod As MethodSymbol
        Private ReadOnly _targetInvocationExceptionType As NamedTypeSymbol
        Private ReadOnly _exceptionType As NamedTypeSymbol
        Private ReadOnly _getInnerException As MethodSymbol
        Private ReadOnly _ediCapture As MethodSymbol
        Private ReadOnly _ediThrow As MethodSymbol
        Private ReadOnly _syntax As SyntaxNode

        Friend Shared Function TryCreate(container As NamedTypeSymbol, compilation As VisualBasicCompilation) As StructureWithSetPropertyHelperSymbol
            Dim methodBaseType = compilation.GetTypeByMetadataName("System.Reflection.MethodBase")
            If methodBaseType Is Nothing OrElse methodBaseType.IsErrorType() Then
                Return Nothing
            End If

            Dim invokeMethod = FindMethodBaseInvoke(methodBaseType)
            If invokeMethod Is Nothing Then
                Return Nothing
            End If

            Return New StructureWithSetPropertyHelperSymbol(container, compilation, methodBaseType, invokeMethod)
        End Function

        Private Sub New(
            container As NamedTypeSymbol,
            compilation As VisualBasicCompilation,
            methodBaseType As NamedTypeSymbol,
            invokeMethod As MethodSymbol)

            MyBase.New(container)

            _syntax = SyntaxFactory.IdentifierName(SyntaxFactory.MissingToken(SyntaxKind.IdentifierToken))
            _voidType = compilation.GetSpecialType(SpecialType.System_Void)
            _objectType = compilation.GetSpecialType(SpecialType.System_Object)
            _methodBaseType = methodBaseType
            _objectArrayType = compilation.CreateArrayTypeSymbol(_objectType)
            _invokeMethod = invokeMethod

            _targetInvocationExceptionType = compilation.GetTypeByMetadataName("System.Reflection.TargetInvocationException")
            _exceptionType = compilation.GetTypeByMetadataName("System.Exception")
            If _targetInvocationExceptionType IsNot Nothing AndAlso Not _targetInvocationExceptionType.IsErrorType() AndAlso
               _exceptionType IsNot Nothing AndAlso Not _exceptionType.IsErrorType() Then
                _getInnerException = FindGetInnerException(_exceptionType)
                If _getInnerException IsNot Nothing Then
                    _ediCapture = TryCast(compilation.GetWellKnownTypeMember(WellKnownMember.System_Runtime_ExceptionServices_ExceptionDispatchInfo__Capture), MethodSymbol)
                    _ediThrow = TryCast(compilation.GetWellKnownTypeMember(WellKnownMember.System_Runtime_ExceptionServices_ExceptionDispatchInfo__Throw), MethodSymbol)
                End If
            End If

            _parameters = ImmutableArray.Create(Of ParameterSymbol)(
                New SynthesizedParameterSymbol(Me, _objectType, 0, False, "boxedTarget"),
                New SynthesizedParameterSymbol(Me, _methodBaseType, 1, False, "setter"),
                New SynthesizedParameterSymbol(Me, _objectArrayType, 2, False, "args"))
        End Sub

        Private Shared Function FindMethodBaseInvoke(methodBaseType As NamedTypeSymbol) As MethodSymbol
            For Each member In methodBaseType.GetMembers("Invoke")
                Dim method = TryCast(member, MethodSymbol)
                If method Is Nothing OrElse method.IsShared OrElse method.ParameterCount <> 2 Then
                    Continue For
                End If

                Dim p0 = method.Parameters(0).Type
                Dim p1 = TryCast(method.Parameters(1).Type, ArrayTypeSymbol)
                If p0.SpecialType = SpecialType.System_Object AndAlso
                   p1 IsNot Nothing AndAlso p1.IsSZArray AndAlso p1.ElementType.SpecialType = SpecialType.System_Object Then
                    Return method
                End If
            Next

            Return Nothing
        End Function

        Private Shared Function FindGetInnerException(exceptionType As NamedTypeSymbol) As MethodSymbol
            For Each member In exceptionType.GetMembers("get_InnerException")
                Dim method = TryCast(member, MethodSymbol)
                If method IsNot Nothing AndAlso Not method.IsShared AndAlso method.ParameterCount = 0 Then
                    Return method
                End If
            Next

            Return Nothing
        End Function

        Public Overrides ReadOnly Property Name As String
            Get
                Return MethodName
            End Get
        End Property

        Public Overrides ReadOnly Property MetadataName As String
            Get
                Return MethodName
            End Get
        End Property

        Public Overrides ReadOnly Property DeclaredAccessibility As Accessibility
            Get
                Return Accessibility.Friend
            End Get
        End Property

        Public Overrides ReadOnly Property IsShared As Boolean
            Get
                Return True
            End Get
        End Property

        Public Overrides ReadOnly Property IsSub As Boolean
            Get
                Return True
            End Get
        End Property

        Public Overrides ReadOnly Property IsMustOverride As Boolean
            Get
                Return False
            End Get
        End Property

        Public Overrides ReadOnly Property IsNotOverridable As Boolean
            Get
                Return False
            End Get
        End Property

        Public Overrides ReadOnly Property IsOverridable As Boolean
            Get
                Return False
            End Get
        End Property

        Public Overrides ReadOnly Property IsOverrides As Boolean
            Get
                Return False
            End Get
        End Property

        Public Overrides ReadOnly Property IsOverloads As Boolean
            Get
                Return False
            End Get
        End Property

        Public Overrides Function GetOverloadResolutionPriority() As Integer
            Return 0
        End Function

        Public Overrides ReadOnly Property MethodKind As MethodKind
            Get
                Return MethodKind.Ordinary
            End Get
        End Property

        Public Overrides ReadOnly Property Locations As ImmutableArray(Of Location)
            Get
                Return ImmutableArray(Of Location).Empty
            End Get
        End Property

        Public Overrides ReadOnly Property DeclaringSyntaxReferences As ImmutableArray(Of SyntaxReference)
            Get
                Return ImmutableArray(Of SyntaxReference).Empty
            End Get
        End Property

        Public Overrides ReadOnly Property Parameters As ImmutableArray(Of ParameterSymbol)
            Get
                Return _parameters
            End Get
        End Property

        Public Overrides ReadOnly Property ReturnType As TypeSymbol
            Get
                Return _voidType
            End Get
        End Property

        Public Overrides ReadOnly Property ReturnTypeCustomModifiers As ImmutableArray(Of CustomModifier)
            Get
                Return ImmutableArray(Of CustomModifier).Empty
            End Get
        End Property

        Public Overrides ReadOnly Property TypeParameters As ImmutableArray(Of TypeParameterSymbol)
            Get
                Return ImmutableArray(Of TypeParameterSymbol).Empty
            End Get
        End Property

        Public Overrides ReadOnly Property TypeArguments As ImmutableArray(Of TypeSymbol)
            Get
                Return ImmutableArray(Of TypeSymbol).Empty
            End Get
        End Property

        Friend Overrides ReadOnly Property HasSpecialName As Boolean
            Get
                Return True
            End Get
        End Property

        Friend Overrides ReadOnly Property GenerateDebugInfoImpl As Boolean
            Get
                Return False
            End Get
        End Property

        Friend Overrides Function CalculateLocalSyntaxOffset(localPosition As Integer, localTree As SyntaxTree) As Integer
            Throw ExceptionUtilities.Unreachable
        End Function

        Friend Overrides Function GetBoundMethodBody(compilationState As TypeCompilationState, diagnostics As BindingDiagnosticBag, <Out> ByRef Optional methodBodyBinder As Binder = Nothing) As BoundBlock
            ' Emitted directly via EmitPlainClrMethodBody so CLR catch handling does not depend on ProjectData.
            Throw ExceptionUtilities.Unreachable
        End Function

        Friend Function EmitPlainClrMethodBody(moduleBuilder As PEModuleBuilder, diagnostics As DiagnosticBag) As MethodBody
            Dim compilation = moduleBuilder.Compilation
            Dim localSlotManager = New LocalSlotManager(slotAllocator:=Nothing)
            Dim optimizations = compilation.Options.OptimizationLevel
            Dim builder = New ILBuilder(moduleBuilder, localSlotManager, diagnostics, optimizations, Me.AreLocalsZeroed)

            Try
                Dim invokeRef = moduleBuilder.Translate(_invokeMethod, _syntax, diagnostics, needDeclaration:=False)

                If _getInnerException IsNot Nothing Then
                    Dim tieTypeRef = moduleBuilder.Translate(_targetInvocationExceptionType, _syntax, diagnostics)
                    Dim exceptionTypeRef = moduleBuilder.Translate(_exceptionType, _syntax, diagnostics)
                    Dim getInnerRef = moduleBuilder.Translate(_getInnerException, _syntax, diagnostics, needDeclaration:=False)
                    Dim innerLocal = localSlotManager.AllocateSlot(exceptionTypeRef, LocalSlotConstraints.None)
                    Dim exitLabel = New Object()
                    Dim rethrowLabel = New Object()

                    builder.OpenLocalScope(ScopeType.TryCatchFinally)
                    builder.OpenLocalScope(ScopeType.Try)

                    ' setter.Invoke(boxedTarget, args) — direct pass of boxedTarget with no GetObjectValue cloning.
                    builder.EmitLoadArgumentOpcode(1)
                    builder.EmitLoadArgumentOpcode(0)
                    builder.EmitLoadArgumentOpcode(2)
                    builder.EmitOpCode(ILOpCode.Callvirt, -2)
                    builder.EmitToken(DirectCast(invokeRef, Microsoft.Cci.IReference), _syntax)
                    builder.EmitOpCode(ILOpCode.Pop)
                    builder.EmitBranch(ILOpCode.Br, exitLabel)

                    builder.CloseLocalScope() ' Try

                    builder.OpenLocalScope(ScopeType.Catch, tieTypeRef)
                    builder.AdjustStack(1)

                    ' Dim inner = caught.InnerException
                    builder.EmitOpCode(ILOpCode.Callvirt, 0)
                    builder.EmitToken(DirectCast(getInnerRef, Microsoft.Cci.IReference), _syntax)
                    builder.EmitLocalStore(innerLocal)

                    ' If inner Is Nothing Then rethrow
                    builder.EmitLocalLoad(innerLocal)
                    builder.EmitBranch(ILOpCode.Brfalse, rethrowLabel)

                    If _ediCapture IsNot Nothing AndAlso _ediThrow IsNot Nothing Then
                        Dim ediCaptureRef = moduleBuilder.Translate(_ediCapture, _syntax, diagnostics, needDeclaration:=False)
                        Dim ediThrowRef = moduleBuilder.Translate(_ediThrow, _syntax, diagnostics, needDeclaration:=False)
                        builder.EmitLocalLoad(innerLocal)
                        builder.EmitOpCode(ILOpCode.Call, 0)
                        builder.EmitToken(DirectCast(ediCaptureRef, Microsoft.Cci.IReference), _syntax)
                        builder.EmitOpCode(ILOpCode.Callvirt, -1)
                        builder.EmitToken(DirectCast(ediThrowRef, Microsoft.Cci.IReference), _syntax)
                    Else
                        builder.EmitLocalLoad(innerLocal)
                        builder.EmitThrow(isRethrow:=False)
                    End If

                    builder.MarkLabel(rethrowLabel)
                    builder.EmitThrow(isRethrow:=True)

                    builder.CloseLocalScope() ' Catch
                    builder.CloseLocalScope() ' TryCatchFinally

                    builder.MarkLabel(exitLabel)
                    builder.EmitRet(isVoid:=True)
                Else
                    builder.EmitLoadArgumentOpcode(1)
                    builder.EmitLoadArgumentOpcode(0)
                    builder.EmitLoadArgumentOpcode(2)
                    builder.EmitOpCode(ILOpCode.Callvirt, -2)
                    builder.EmitToken(DirectCast(invokeRef, Microsoft.Cci.IReference), _syntax)
                    builder.EmitOpCode(ILOpCode.Pop)
                    builder.EmitRet(isVoid:=True)
                End If

                builder.Realize()

                If diagnostics.HasAnyErrors() Then
                    Return Nothing
                End If

                moduleBuilder.TestData?.SetMethodILBuilder(Me, builder.GetSnapshot())

                Return New MethodBody(
                    builder.RealizedIL,
                    builder.MaxStack,
                    Me.GetCciAdapter(),
                    New DebugId(DebugId.UndefinedOrdinal, moduleBuilder.CurrentGenerationOrdinal),
                    builder.LocalSlotManager.LocalsInOrder(),
                    builder.RealizedSequencePoints,
                    debugDocumentProvider:=Nothing,
                    builder.RealizedExceptionHandlers,
                    areLocalsZeroed:=builder.AreLocalsZeroed,
                    hasStackalloc:=False,
                    builder.GetAllScopes(),
                    hasDynamicLocalVariables:=False,
                    importScopeOpt:=Nothing,
                    lambdaDebugInfo:=ImmutableArray(Of EncLambdaInfo).Empty,
                    orderedLambdaRuntimeRudeEdits:=ImmutableArray(Of LambdaRuntimeRudeEditInfo).Empty,
                    closureDebugInfo:=ImmutableArray(Of EncClosureInfo).Empty,
                    stateMachineTypeNameOpt:=Nothing,
                    stateMachineHoistedLocalScopes:=Nothing,
                    stateMachineHoistedLocalSlots:=Nothing,
                    stateMachineAwaiterSlots:=Nothing,
                    stateMachineStatesDebugInfo:=StateMachineStatesDebugInfo.Create(Nothing, ImmutableArray(Of StateMachineStateDebugInfo).Empty),
                    stateMachineMoveNextDebugInfoOpt:=Nothing,
                    codeCoverageSpans:=ImmutableArray(Of SourceSpan).Empty,
                    isPrimaryConstructor:=False)
            Finally
                builder.FreeBasicBlocks()
            End Try
        End Function
    End Class
End Namespace
