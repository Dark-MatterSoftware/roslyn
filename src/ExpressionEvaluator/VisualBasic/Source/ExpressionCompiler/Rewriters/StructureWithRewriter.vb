' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports Microsoft.CodeAnalysis.PooledObjects
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax

Namespace Microsoft.CodeAnalysis.VisualBasic.ExpressionEvaluator

    ''' <summary>
    ''' Rewrites debugger-only VB.Next structure <c>With</c> property-setter assignments to invoke the actual
    ''' property setter on a boxed copy via <see cref="StructureWithSetPropertyHelperSymbol"/> with
    ''' <c>suppressObjectClone:=True</c>, then unbox the mutated value back into the structure copy local.
    ''' Direct field assignments, ordinary structure initializers (<c>New S With {...}</c>), non-boxable
    ''' (<c>ByRefLike</c>/restricted) structures, and ordinary compiler lowering are untouched.
    ''' </summary>
    Friend NotInheritable Class StructureWithRewriter

        Friend Shared Function Rewrite(
            compilation As VisualBasicCompilation,
            method As EEMethodSymbol,
            body As BoundBlock) As BoundBlock

            Dim helper = FindHelper(TryCast(method.ContainingType, EENamedTypeSymbol))
            If helper Is Nothing Then
                Return body
            End If

            Dim rewriter = New StructureWithExpressionRewriter(compilation, method, helper)
            Dim rewritten = DirectCast(rewriter.Visit(body), BoundBlock)
            Return If(rewriter.RewroteAny, rewritten, body)
        End Function

        Private Shared Function FindHelper(container As EENamedTypeSymbol) As MethodSymbol
            If container Is Nothing Then
                Return Nothing
            End If

            For Each member In container.Methods
                If member.Name = StructureWithSetPropertyHelperSymbol.MethodName Then
                    Return member
                End If
            Next

            Return Nothing
        End Function

        Private NotInheritable Class StructureWithExpressionRewriter
            Inherits BoundTreeRewriterWithStackGuardWithoutRecursionOnTheLeftOfBinaryOperator

            Private ReadOnly _compilation As VisualBasicCompilation
            Private ReadOnly _containingMethod As MethodSymbol
            Private ReadOnly _helper As MethodSymbol
            Private ReadOnly _objectType As TypeSymbol
            Private ReadOnly _int32Type As TypeSymbol
            Private ReadOnly _objectArrayType As ArrayTypeSymbol

            Friend Sub New(
                compilation As VisualBasicCompilation,
                containingMethod As MethodSymbol,
                helper As MethodSymbol)

                _compilation = compilation
                _containingMethod = containingMethod
                _helper = helper
                _objectType = compilation.GetSpecialType(SpecialType.System_Object)
                _int32Type = compilation.GetSpecialType(SpecialType.System_Int32)
                _objectArrayType = compilation.CreateArrayTypeSymbol(_objectType)
            End Sub

            Friend Property RewroteAny As Boolean

            Public Overrides Function VisitSequence(node As BoundSequence) As BoundNode
                ' Visit children first so nested/chained structure With expressions rewrite inner-first.
                Dim visited = DirectCast(MyBase.VisitSequence(node), BoundSequence)

                ' Restrict strictly to VB.Next BindStructureWithCopy sequences (WithExpressionSyntax).
                ' Ordinary New S With {...} object initializers have ObjectMemberInitializerSyntax and are untouched.
                If Not (TypeOf visited.Syntax Is WithExpressionSyntax) Then
                    Return visited
                End If

                If visited.Locals.Length <> 1 OrElse visited.SideEffects.Length < 2 OrElse visited.ValueOpt Is Nothing Then
                    Return visited
                End If

                Dim copyLocal = visited.Locals(0)
                Dim structureType = TryCast(copyLocal.Type, NamedTypeSymbol)
                If structureType Is Nothing OrElse Not structureType.IsStructureType() OrElse structureType.IsRecord Then
                    Return visited
                End If

                ' Non-boxable structures (ByRefLike / restricted types such as Span(Of T), TypedReference) cannot be boxed.
                If structureType.IsRefLikeType OrElse structureType.IsRestrictedType() Then
                    Return visited
                End If

                ' Confirm trailing result is the copy local and first side effect initializes the copy local.
                Dim resultLocal = TryCast(visited.ValueOpt, BoundLocal)
                If resultLocal Is Nothing OrElse Not resultLocal.LocalSymbol.Equals(copyLocal) Then
                    Return visited
                End If

                Dim initAssign = TryCast(visited.SideEffects(0), BoundAssignmentOperator)
                Dim initLeft = TryCast(initAssign?.Left, BoundLocal)
                If initLeft Is Nothing OrElse Not initLeft.LocalSymbol.Equals(copyLocal) Then
                    Return visited
                End If

                Dim newLocals = ArrayBuilder(Of LocalSymbol).GetInstance()
                newLocals.Add(copyLocal)
                Dim newSideEffects = ArrayBuilder(Of BoundExpression).GetInstance()
                newSideEffects.Add(visited.SideEffects(0))

                Dim boxedLocal As LocalSymbol = Nothing
                Dim rewroteThisSequence = False

                For i = 1 To visited.SideEffects.Length - 1
                    Dim sideEffect = visited.SideEffects(i)
                    Dim setMethod As MethodSymbol = Nothing
                    Dim getMethodFromHandle As MethodSymbol = Nothing
                    Dim propAccess As BoundPropertyAccess = Nothing
                    Dim assignment As BoundAssignmentOperator = Nothing

                    If Not TryMatchPropertySetterAssignment(sideEffect, copyLocal, assignment, propAccess, setMethod, getMethodFromHandle) Then
                        ' Leave direct field assignments and any non-rewritable assignments untouched.
                        newSideEffects.Add(sideEffect)
                        Continue For
                    End If

                    If boxedLocal Is Nothing Then
                        boxedLocal = New SynthesizedLocal(_containingMethod, _objectType, SynthesizedLocalKind.LoweringTemp)
                        newLocals.Add(boxedLocal)
                    End If

                    Dim syntax = assignment.Syntax
                    Dim argExprs = ArrayBuilder(Of BoundExpression).GetInstance()

                    ' 1. Evaluate any property index arguments in source order into temps.
                    For Each idxArg In propAccess.Arguments
                        Dim idxTemp As LocalSymbol = New SynthesizedLocal(_containingMethod, idxArg.Type, SynthesizedLocalKind.LoweringTemp)
                        newLocals.Add(idxTemp)
                        Dim suppressIdxClone = idxArg.Type.SpecialType <> SpecialType.System_Object
                        newSideEffects.Add(New BoundAssignmentOperator(
                            syntax,
                            New BoundLocal(syntax, idxTemp, isLValue:=True, type:=idxArg.Type).MakeCompilerGenerated(),
                            idxArg,
                            suppressObjectClone:=suppressIdxClone,
                            type:=idxArg.Type).MakeCompilerGenerated())
                        argExprs.Add(ConvertToObject(syntax, New BoundLocal(syntax, idxTemp, isLValue:=False, type:=idxArg.Type).MakeCompilerGenerated()))
                    Next

                    ' 2. Evaluate RHS in source order into a temp (reads of earlier members on copyLocal see prior unboxed state).
                    Dim rhs = assignment.Right
                    Dim rhsTemp As LocalSymbol = New SynthesizedLocal(_containingMethod, rhs.Type, SynthesizedLocalKind.LoweringTemp)
                    newLocals.Add(rhsTemp)
                    Dim suppressRhsClone = rhs.Type.SpecialType <> SpecialType.System_Object
                    newSideEffects.Add(New BoundAssignmentOperator(
                        syntax,
                        New BoundLocal(syntax, rhsTemp, isLValue:=True, type:=rhs.Type).MakeCompilerGenerated(),
                        rhs,
                        suppressObjectClone:=suppressRhsClone,
                        type:=rhs.Type).MakeCompilerGenerated())
                    argExprs.Add(ConvertToObject(syntax, New BoundLocal(syntax, rhsTemp, isLValue:=False, type:=rhs.Type).MakeCompilerGenerated()))

                    ' 3. Box copyLocal into boxedLocal (suppressObjectClone:=True on the synthesized store).
                    Dim boxedCopy = New BoundConversion(
                        syntax,
                        New BoundLocal(syntax, copyLocal, isLValue:=False, type:=structureType).MakeCompilerGenerated(),
                        ConversionKind.WideningValue,
                        checked:=False,
                        explicitCastInCode:=False,
                        constantValueOpt:=Nothing,
                        extendedInfoOpt:=Nothing,
                        type:=_objectType).MakeCompilerGenerated()
                    newSideEffects.Add(New BoundAssignmentOperator(
                        syntax,
                        New BoundLocal(syntax, boxedLocal, isLValue:=True, type:=_objectType).MakeCompilerGenerated(),
                        boxedCopy,
                        suppressObjectClone:=True,
                        type:=_objectType).MakeCompilerGenerated())

                    ' 4. Build MethodBase handle (1-arg or 2-arg for generic declaring types) and Object() args array.
                    Dim methodInfoExpr = New BoundMethodInfo(
                        syntax,
                        setMethod,
                        getMethodFromHandle,
                        getMethodFromHandle.ReturnType).MakeCompilerGenerated()

                    Dim argsInit = New BoundArrayInitialization(syntax, argExprs.ToImmutableAndFree(), _objectArrayType).MakeCompilerGenerated()
                    Dim argsArray = New BoundArrayCreation(
                        syntax,
                        isParamArrayArgument:=False,
                        bounds:=ImmutableArray.Create(Of BoundExpression)(
                            New BoundLiteral(syntax, ConstantValue.Create(argsInit.Initializers.Length), _int32Type).MakeCompilerGenerated()),
                        initializerOpt:=argsInit,
                        arrayLiteralOpt:=Nothing,
                        arrayLiteralConversion:=Nothing,
                        type:=_objectArrayType).MakeCompilerGenerated()

                    ' 5. Invoke <>StructureWithSetProperty(boxedLocal, methodInfoExpr, argsArray) with suppressObjectClone:=True.
                    newSideEffects.Add(New BoundCall(
                        syntax,
                        _helper,
                        methodGroupOpt:=Nothing,
                        receiverOpt:=Nothing,
                        arguments:=ImmutableArray.Create(Of BoundExpression)(
                            New BoundLocal(syntax, boxedLocal, isLValue:=False, type:=_objectType).MakeCompilerGenerated(),
                            methodInfoExpr,
                            argsArray),
                        constantValueOpt:=Nothing,
                        suppressObjectClone:=True,
                        type:=_helper.ReturnType).MakeCompilerGenerated())

                    ' 6. Unbox mutated boxedLocal back into copyLocal before any subsequent initializer or return.
                    Dim unboxedCopy = New BoundDirectCast(
                        syntax,
                        New BoundLocal(syntax, boxedLocal, isLValue:=False, type:=_objectType).MakeCompilerGenerated(),
                        ConversionKind.NarrowingValue,
                        suppressVirtualCalls:=False,
                        constantValueOpt:=Nothing,
                        relaxationLambdaOpt:=Nothing,
                        type:=structureType).MakeCompilerGenerated()
                    newSideEffects.Add(New BoundAssignmentOperator(
                        syntax,
                        New BoundLocal(syntax, copyLocal, isLValue:=True, type:=structureType).MakeCompilerGenerated(),
                        unboxedCopy,
                        suppressObjectClone:=True,
                        type:=structureType).MakeCompilerGenerated())

                    rewroteThisSequence = True
                Next

                If Not rewroteThisSequence Then
                    newLocals.Free()
                    newSideEffects.Free()
                    Return visited
                End If

                RewroteAny = True
                Return visited.Update(
                    newLocals.ToImmutableAndFree(),
                    newSideEffects.ToImmutableAndFree(),
                    visited.ValueOpt,
                    visited.Type)
            End Function

            Private Function TryMatchPropertySetterAssignment(
                sideEffect As BoundExpression,
                copyLocal As LocalSymbol,
                ByRef assignment As BoundAssignmentOperator,
                ByRef propAccess As BoundPropertyAccess,
                ByRef setMethod As MethodSymbol,
                ByRef getMethodFromHandle As MethodSymbol) As Boolean

                assignment = TryCast(sideEffect, BoundAssignmentOperator)
                If assignment Is Nothing OrElse assignment.HasErrors Then
                    Return False
                End If

                propAccess = TryCast(assignment.Left, BoundPropertyAccess)
                If propAccess Is Nothing OrElse propAccess.HasErrors Then
                    Return False
                End If

                Dim receiverLocal = TryCast(propAccess.ReceiverOpt, BoundLocal)
                If receiverLocal Is Nothing OrElse Not receiverLocal.LocalSymbol.Equals(copyLocal) Then
                    Return False
                End If

                Dim prop = propAccess.PropertySymbol
                If prop Is Nothing OrElse prop.IsShared Then
                    Return False
                End If

                setMethod = prop.SetMethod
                If setMethod Is Nothing OrElse setMethod.IsShared Then
                    Return False
                End If

                ' Cannot box ByRefLike/restricted parameter types into Object() for MethodBase.Invoke.
                For Each p In setMethod.Parameters
                    If p.IsByRef OrElse p.Type.IsRefLikeType OrElse p.Type.IsRestrictedType() Then
                        Return False
                    End If
                Next

                If assignment.Right Is Nothing OrElse assignment.Right.Type Is Nothing OrElse
                   assignment.Right.Type.IsRefLikeType OrElse assignment.Right.Type.IsRestrictedType() Then
                    Return False
                End If

                Dim containingType = TryCast(setMethod.ContainingType.GetTupleUnderlyingTypeOrSelf(), NamedTypeSymbol)
                If containingType Is Nothing Then
                    Return False
                End If

                Dim isInGenericType = containingType.IsGenericType OrElse setMethod.ContainingType.IsAnonymousType
                getMethodFromHandle = TryCast(
                    _compilation.GetWellKnownTypeMember(
                        If(isInGenericType,
                            WellKnownMember.System_Reflection_MethodBase__GetMethodFromHandle2,
                            WellKnownMember.System_Reflection_MethodBase__GetMethodFromHandle)),
                    MethodSymbol)

                If getMethodFromHandle Is Nothing Then
                    getMethodFromHandle = TryCast(
                        _compilation.GetSpecialTypeMember(
                            If(isInGenericType,
                                SpecialMember.System_Reflection_MethodBase__GetMethodFromHandle2,
                                SpecialMember.System_Reflection_MethodBase__GetMethodFromHandle)),
                        MethodSymbol)
                End If

                Return getMethodFromHandle IsNot Nothing
            End Function

            Private Function ConvertToObject(syntax As SyntaxNode, expr As BoundExpression) As BoundExpression
                If expr.Type.SpecialType = SpecialType.System_Object Then
                    Return expr
                End If

                Dim kind As ConversionKind = If(expr.Type.IsValueType, ConversionKind.WideningValue, ConversionKind.WideningReference)
                Return New BoundConversion(
                    syntax,
                    expr,
                    kind,
                    checked:=False,
                    explicitCastInCode:=False,
                    constantValueOpt:=Nothing,
                    extendedInfoOpt:=Nothing,
                    type:=_objectType).MakeCompilerGenerated()
            End Function
        End Class
    End Class
End Namespace
