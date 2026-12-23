' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols.Metadata.PE
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax

Namespace Microsoft.CodeAnalysis.VisualBasic.ExpressionEvaluator

    Friend NotInheritable Class MayHaveSideEffectsVisitor
        Inherits BoundTreeWalkerWithStackGuardWithoutRecursionOnTheLeftOfBinaryOperator

        Private _mayHaveSideEffects As Boolean

        Private Sub New()
        End Sub

        Friend Shared Function MayHaveSideEffects(node As BoundNode) As Boolean
            Dim visitor = New MayHaveSideEffectsVisitor()
            visitor.Visit(node)
            Return visitor._mayHaveSideEffects
        End Function

        Public Overrides Function Visit(node As BoundNode) As BoundNode
            If _mayHaveSideEffects Then
                Return Nothing
            End If

            Return MyBase.Visit(node)
        End Function

        Public Overrides Function VisitAssignmentOperator(node As BoundAssignmentOperator) As BoundNode
            Return SetMayHaveSideEffects()
        End Function

        ' Calls are treated as having side effects, but properties are
        ' not. (Since this visitor is run on the bound tree before
        ' lowering, properties are not represented as calls.)
        Public Overrides Function VisitCall(node As BoundCall) As BoundNode
            Return SetMayHaveSideEffects()
        End Function

        Public Overrides Function VisitLateInvocation(node As BoundLateInvocation) As BoundNode
            Return SetMayHaveSideEffects()
        End Function

        ' In Visual Basic, a parameterless method can be called without specifying an argument list,
        ' so we will treat every method group as a potential Call.  This is not strictly true (in the
        ' case where the parent is an AddressOf), but it doesn't seem worth any extra effort to handle
        ' that case differently (the consequence of saying that something may have side effects is
        ' simply that you may have to re-evaluate the expression manually).  The far more common case
        ' is encountered when getting the DataTip for a method invocation (the argument list is not
        ' included in the expression text).  We want to prevent automatic evaluation in that case.  
        Public Overrides Function VisitMethodGroup(node As BoundMethodGroup) As BoundNode
            Return SetMayHaveSideEffects()
        End Function

        Public Overrides Function VisitObjectInitializerExpression(node As BoundObjectInitializerExpression) As BoundNode
            For Each initializer In node.Initializers
                ' Do not treat initializer assignment as a side effect since it is
                ' part of an object creation. In short, visit the RHS only.
                Dim expr = If(initializer.Kind = BoundKind.AssignmentOperator,
                    DirectCast(initializer, BoundAssignmentOperator).Right,
                    initializer)
                Visit(expr)
            Next
            Return Nothing
        End Function

        Public Overrides Function VisitSequence(node As BoundSequence) As BoundNode
            If TryVisitArrayRangeSequence(node) OrElse TryVisitWithCopySequence(node) Then
                Return Nothing
            End If

            Return MyBase.VisitSequence(node)
        End Function

        ''' <summary>
        ''' Recognizes the exact BoundSequence shape produced by Binder.BindArrayRange:
        ''' synthesized lowering temps, temp assignments, and System.Array.Copy into the freshly
        ''' allocated result array. Visits all RHS expressions and copy arguments so genuine user
        ''' side effects in the receiver or bounds are preserved.
        ''' </summary>
        Private Function TryVisitArrayRangeSequence(node As BoundSequence) As Boolean
            If Not (TypeOf node.Syntax Is InvocationExpressionSyntax) Then
                Return False
            End If

            Dim arrayType = TryCast(node.Type, ArrayTypeSymbol)
            Dim resultLocal = TryCast(node.ValueOpt, BoundLocal)
            Dim sideEffects = node.SideEffects
            If arrayType Is Nothing OrElse Not arrayType.IsSZArray OrElse resultLocal Is Nothing OrElse sideEffects.Length < 2 Then
                Return False
            End If

            If Not AreAllLoweringTemps(node.Locals) OrElse Not node.Locals.Contains(resultLocal.LocalSymbol) Then
                Return False
            End If

            Dim copyCall = TryCast(sideEffects(sideEffects.Length - 1), BoundCall)
            If copyCall Is Nothing OrElse
               copyCall.ReceiverOpt IsNot Nothing OrElse
               copyCall.Arguments.Length <> 5 OrElse
               Not String.Equals(copyCall.Method.Name, "Copy", StringComparison.Ordinal) OrElse
               copyCall.Method.ContainingType Is Nothing OrElse
               copyCall.Method.ContainingType.SpecialType <> SpecialType.System_Array Then
                Return False
            End If

            Dim destinationArg = UnwrapConversion(copyCall.Arguments(2))
            Dim destLocal = TryCast(destinationArg, BoundLocal)
            If destLocal Is Nothing OrElse Not destLocal.LocalSymbol.Equals(resultLocal.LocalSymbol) Then
                Return False
            End If

            For i = 0 To sideEffects.Length - 2
                Dim assignment = TryCast(sideEffects(i), BoundAssignmentOperator)
                Dim lhsLocal = TryCast(assignment?.Left, BoundLocal)
                If assignment Is Nothing OrElse lhsLocal Is Nothing OrElse Not node.Locals.Contains(lhsLocal.LocalSymbol) Then
                    Return False
                End If
            Next

            For i = 0 To sideEffects.Length - 2
                Visit(DirectCast(sideEffects(i), BoundAssignmentOperator).Right)
            Next

            For Each arg In copyCall.Arguments
                Visit(arg)
            Next

            Visit(node.ValueOpt)
            Return True
        End Function

        ''' <summary>
        ''' Recognizes the exact BoundSequence shapes produced by Binder.BindStructureWithCopy and
        ''' Binder.BindAnonymousTypeWithCopy: synthesized lowering temps, copy/original capture,
        ''' and assignments to sequence temps, fields of the fresh copy, or compiler-generated
        ''' auto-property setters of the fresh copy. Genuine user-written property setters,
        ''' user-defined operators, and side-effecting receiver/initializer expressions still
        ''' trigger PotentialSideEffect.
        ''' </summary>
        Private Function TryVisitWithCopySequence(node As BoundSequence) As Boolean
            If Not (TypeOf node.Syntax Is WithExpressionSyntax) Then
                Return False
            End If

            Dim sideEffects = node.SideEffects
            If sideEffects.IsEmpty OrElse Not AreAllLoweringTemps(node.Locals) Then
                Return False
            End If

            ' First side effect captures receiver into a sequence lowering temp.
            Dim firstAssign = TryCast(sideEffects(0), BoundAssignmentOperator)
            Dim firstTarget = TryCast(firstAssign?.Left, BoundLocal)
            If firstAssign Is Nothing OrElse firstTarget Is Nothing OrElse Not node.Locals.Contains(firstTarget.LocalSymbol) Then
                Return False
            End If

            ' Validate result expression matches BindStructureWithCopy or BindAnonymousTypeWithCopy.
            Dim valueLocal = TryCast(node.ValueOpt, BoundLocal)
            Dim isStructWith = valueLocal IsNot Nothing AndAlso node.Locals.Contains(valueLocal.LocalSymbol)
            Dim isAnonWith = TypeOf node.ValueOpt Is BoundAnonymousTypeCreationExpression OrElse
                             (TypeOf node.ValueOpt Is BoundObjectCreationExpression AndAlso
                              node.ValueOpt.WasCompilerGenerated AndAlso
                              node.Type IsNot Nothing AndAlso
                              GeneratedNameParser.GetKind(node.Type.Name) = GeneratedNameKind.AnonymousType)
            If Not isStructWith AndAlso Not isAnonWith Then
                Return False
            End If

            For i = 1 To sideEffects.Length - 1
                Dim assign = TryCast(sideEffects(i), BoundAssignmentOperator)
                If assign Is Nothing Then
                    Return False
                End If

                Dim lhsLocal = TryCast(assign.Left, BoundLocal)
                If lhsLocal IsNot Nothing AndAlso node.Locals.Contains(lhsLocal.LocalSymbol) Then
                    Continue For
                End If

                If isStructWith Then
                    Dim fieldAccess = TryCast(assign.Left, BoundFieldAccess)
                    If fieldAccess IsNot Nothing Then
                        Dim recv = TryCast(fieldAccess.ReceiverOpt, BoundLocal)
                        If recv IsNot Nothing AndAlso recv.LocalSymbol.Equals(valueLocal.LocalSymbol) Then
                            Continue For
                        End If
                    End If

                    Dim propAccess = TryCast(assign.Left, BoundPropertyAccess)
                    If propAccess IsNot Nothing AndAlso propAccess.Arguments.IsEmpty Then
                        Dim recv = TryCast(propAccess.ReceiverOpt, BoundLocal)
                        If recv IsNot Nothing AndAlso
                           recv.LocalSymbol.Equals(valueLocal.LocalSymbol) AndAlso
                           IsCompilerGeneratedAutoPropertySetter(propAccess.PropertySymbol) Then
                            Continue For
                        End If
                    End If
                End If

                Return False
            Next

            For Each sideEffect In sideEffects
                Visit(DirectCast(sideEffect, BoundAssignmentOperator).Right)
            Next

            Visit(node.ValueOpt)
            Return True
        End Function

        Private Shared Function AreAllLoweringTemps(locals As ImmutableArray(Of LocalSymbol)) As Boolean
            If locals.IsEmpty Then
                Return False
            End If

            For Each local In locals
                Dim synthesized = TryCast(local, SynthesizedLocal)
                If synthesized Is Nothing OrElse synthesized.SynthesizedKind <> SynthesizedLocalKind.LoweringTemp Then
                    Return False
                End If
            Next

            Return True
        End Function

        Private Shared Function UnwrapConversion(expr As BoundExpression) As BoundExpression
            Dim current = expr
            While current IsNot Nothing AndAlso current.Kind = BoundKind.Conversion
                current = DirectCast(current, BoundConversion).Operand
            End While
            Return current
        End Function

        Private Shared Function IsCompilerGeneratedAutoPropertySetter(prop As PropertySymbol) As Boolean
            If prop Is Nothing Then
                Return False
            End If

            Dim sourceProp = TryCast(prop, SourcePropertySymbol)
            If sourceProp IsNot Nothing Then
                Return sourceProp.IsAutoProperty
            End If

            Dim setMethod = prop.SetMethod
            If setMethod Is Nothing Then
                Return False
            End If

            Dim peMethod = TryCast(setMethod.OriginalDefinition, PEMethodSymbol)
            If peMethod Is Nothing Then
                Return False
            End If

            For Each attr In peMethod.GetAttributes()
                Dim attrClass = attr.AttributeClass
                If attrClass IsNot Nothing AndAlso
                   String.Equals(attrClass.Name, "CompilerGeneratedAttribute", StringComparison.Ordinal) AndAlso
                   attrClass.ContainingNamespace IsNot Nothing AndAlso
                   String.Equals(attrClass.ContainingNamespace.ToDisplayString(), "System.Runtime.CompilerServices", StringComparison.Ordinal) Then
                    Return True
                End If
            Next

            Return False
        End Function

        Private Function SetMayHaveSideEffects() As BoundNode
            _mayHaveSideEffects = True
            Return Nothing
        End Function

    End Class

End Namespace
