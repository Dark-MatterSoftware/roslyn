' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Generic
Imports System.Collections.Immutable
Imports System.Threading
Imports Microsoft.CodeAnalysis.PooledObjects
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols.Metadata.PE

Namespace Microsoft.CodeAnalysis.VisualBasic.Symbols

    Friend NotInheritable Class ClosedDerivedTypeResult
        Friend Shared ReadOnly Empty As New ClosedDerivedTypeResult(ImmutableArray(Of NamedTypeSymbol).Empty, True)

        Private ReadOnly _types As ImmutableArray(Of NamedTypeSymbol)
        Private ReadOnly _complete As Boolean

        Friend ReadOnly Property Types As ImmutableArray(Of NamedTypeSymbol)
            Get
                Return _types
            End Get
        End Property

        Friend ReadOnly Property IsComplete As Boolean
            Get
                Return _complete
            End Get
        End Property

        Friend Sub New(derivedTypes As ImmutableArray(Of NamedTypeSymbol), complete As Boolean)
            _types = derivedTypes
            _complete = complete
        End Sub
    End Class

    ''' <summary>
    ''' Direct derived types of an imported closed type. The candidate definitions come from the
    ''' same-module base-type scan. Constructed closed types unify those definitions, matching the
    ''' C# public symbol contract. This does not authorize a Visual Basic declaration or a new
    ''' inheritance rule.
    ''' </summary>
    Friend NotInheritable Class ClosedHierarchy
        Private Sub New()
        End Sub

        Friend Shared Function Compute(closedType As NamedTypeSymbol, cancellationToken As CancellationToken) As ClosedDerivedTypeResult
            cancellationToken.ThrowIfCancellationRequested()
            Dim definition = TryCast(closedType.OriginalDefinition, PENamedTypeSymbol)
            If definition Is Nothing OrElse Not definition.IsClosed Then
                Return ClosedDerivedTypeResult.Empty
            End If

            Dim candidates = definition.CandidateClosedSubtypeDefinitions
            If Not closedType.IsGenericType AndAlso Not HasGenericCandidate(candidates) Then
                Return New ClosedDerivedTypeResult(candidates, True)
            End If

            Dim derived = ArrayBuilder(Of NamedTypeSymbol).GetInstance()
            Dim allowed As New HashSet(Of TypeParameterSymbol)()
            closedType.CollectReferencedTypeParameters(allowed)
            Dim complete = True
            For Each candidate In candidates
                cancellationToken.ThrowIfCancellationRequested()
                Dim unified = TryUnify(candidate, closedType)
                If unified Is Nothing Then
                    Continue For
                End If

                If unified.IsGenericType AndAlso unified.ReferencesTypeParameterNotInTheSet(allowed) Then
                    complete = False
                    Continue For
                End If

                derived.Add(unified)
            Next

            Return New ClosedDerivedTypeResult(derived.ToImmutableAndFree(), complete)
        End Function

        Private Shared Function HasGenericCandidate(candidates As ImmutableArray(Of NamedTypeSymbol)) As Boolean
            For Each candidate In candidates
                If candidate.IsGenericType Then
                    Return True
                End If
            Next

            Return False
        End Function

        Private Shared Function TryUnify(candidate As NamedTypeSymbol, closedType As NamedTypeSymbol) As NamedTypeSymbol
            Dim baseType = candidate.BaseTypeNoUseSiteDiagnostics
            If baseType Is Nothing OrElse
               Not TypeSymbol.Equals(baseType.OriginalDefinition, closedType.OriginalDefinition, TypeCompareKind.CLRSignatureCompareOptions) Then
                Return Nothing
            End If

            Dim unifier As New ClosedUnifier()
            If Not unifier.Unify(New TypeWithModifiers(baseType), New TypeWithModifiers(closedType)) Then
                Return Nothing
            End If

            Return unifier.SubstituteCandidate(candidate)
        End Function

        ''' <summary>
        ''' One substitution map applied to both sides, following the C# closed-subtype unifier.
        ''' The shared <see cref="TypeUnification"/> helper cannot be used: it discards the map,
        ''' rejects a non-generic container, and can only target one generic definition. Closed
        ''' bases bind type parameters from both the candidate and the closed type.
        ''' Each rewrite stops when a parameter is unbound, and the seen set rejects a cycle.
        ''' Chain length is the number of distinct parameters, not an arbitrary step cap.
        ''' </summary>
        Private NotInheritable Class ClosedUnifier
            Private ReadOnly _map As New Dictionary(Of TypeParameterSymbol, TypeWithModifiers)
            Private _failed As Boolean

            Friend Function Unify(left As TypeWithModifiers, right As TypeWithModifiers) As Boolean
                If _failed OrElse Not TryRewrite(left) OrElse Not TryRewrite(right) Then
                    Return False
                End If

                If left.IsSameType(right, TypeCompareKind.CLRSignatureCompareOptions) Then
                    Return True
                End If

                If left.Type.TypeKind <> TypeKind.TypeParameter AndAlso right.Type.TypeKind = TypeKind.TypeParameter Then
                    Dim swap = left
                    left = right
                    right = swap
                End If

                If left.Type.TypeKind = TypeKind.TypeParameter Then
                    If right.Type.SpecialType = SpecialType.System_Void OrElse TryCast(right.Type, PointerTypeSymbol) IsNot Nothing Then
                        Return False
                    End If

                    Dim parameter = DirectCast(left.Type, TypeParameterSymbol).OriginalDefinition
                    If Contains(right.Type, parameter) Then
                        Return False
                    End If

                    If left.CustomModifiers.IsDefaultOrEmpty Then
                        Return Bind(parameter, right)
                    End If

                    If left.CustomModifiers.SequenceEqual(right.CustomModifiers) Then
                        Return Bind(parameter, New TypeWithModifiers(right.Type))
                    End If

                    If left.CustomModifiers.Length < right.CustomModifiers.Length AndAlso
                       left.CustomModifiers.SequenceEqual(right.CustomModifiers.Take(left.CustomModifiers.Length)) Then
                        Return Bind(parameter, New TypeWithModifiers(right.Type, ImmutableArray.Create(right.CustomModifiers, left.CustomModifiers.Length, right.CustomModifiers.Length - left.CustomModifiers.Length)))
                    End If

                    If right.Type.TypeKind = TypeKind.TypeParameter Then
                        Dim other = DirectCast(right.Type, TypeParameterSymbol).OriginalDefinition
                        If right.CustomModifiers.IsDefaultOrEmpty Then
                            Return Bind(other, left)
                        End If

                        If right.CustomModifiers.Length < left.CustomModifiers.Length AndAlso
                           right.CustomModifiers.SequenceEqual(left.CustomModifiers.Take(right.CustomModifiers.Length)) Then
                            Return Bind(other, New TypeWithModifiers(left.Type, ImmutableArray.Create(left.CustomModifiers, right.CustomModifiers.Length, left.CustomModifiers.Length - right.CustomModifiers.Length)))
                        End If
                    End If

                    Return False
                End If

                Dim leftPointer = TryCast(left.Type, PointerTypeSymbol)
                Dim rightPointer = TryCast(right.Type, PointerTypeSymbol)
                If leftPointer IsNot Nothing OrElse rightPointer IsNot Nothing Then
                    If leftPointer Is Nothing OrElse rightPointer Is Nothing OrElse Not left.CustomModifiers.SequenceEqual(right.CustomModifiers) Then
                        Return False
                    End If

                    Return Unify(New TypeWithModifiers(leftPointer.PointedAtType, leftPointer.CustomModifiers), New TypeWithModifiers(rightPointer.PointedAtType, rightPointer.CustomModifiers))
                End If

                If left.Type.Kind = SymbolKind.ArrayType OrElse right.Type.Kind = SymbolKind.ArrayType Then
                    If left.Type.Kind <> right.Type.Kind OrElse Not left.CustomModifiers.SequenceEqual(right.CustomModifiers) Then
                        Return False
                    End If

                    Dim leftArray = DirectCast(left.Type, ArrayTypeSymbol)
                    Dim rightArray = DirectCast(right.Type, ArrayTypeSymbol)
                    If Not leftArray.HasSameShapeAs(rightArray) Then
                        Return False
                    End If

                    Return Unify(New TypeWithModifiers(leftArray.ElementType, leftArray.CustomModifiers), New TypeWithModifiers(rightArray.ElementType, rightArray.CustomModifiers))
                End If

                Dim leftNamed = TryCast(left.Type, NamedTypeSymbol)
                Dim rightNamed = TryCast(right.Type, NamedTypeSymbol)
                If leftNamed IsNot Nothing AndAlso rightNamed IsNot Nothing Then
                    If Not left.CustomModifiers.SequenceEqual(right.CustomModifiers) Then
                        Return False
                    End If

                    If leftNamed.IsTupleType OrElse rightNamed.IsTupleType Then
                        Return Unify(New TypeWithModifiers(leftNamed.GetTupleUnderlyingTypeOrSelf()), New TypeWithModifiers(rightNamed.GetTupleUnderlyingTypeOrSelf()))
                    End If

                    If Not leftNamed.IsGenericType OrElse Not rightNamed.IsGenericType OrElse leftNamed.Arity <> rightNamed.Arity OrElse
                       Not TypeSymbol.Equals(leftNamed.OriginalDefinition, rightNamed.OriginalDefinition, TypeCompareKind.ConsiderEverything) Then
                        Return False
                    End If

                    Dim leftArguments = leftNamed.TypeArgumentsNoUseSiteDiagnostics
                    Dim rightArguments = rightNamed.TypeArgumentsNoUseSiteDiagnostics
                    Dim leftHasModifiers = leftNamed.HasTypeArgumentsCustomModifiers
                    Dim rightHasModifiers = rightNamed.HasTypeArgumentsCustomModifiers
                    For index = 0 To leftArguments.Length - 1
                        If Not Unify(New TypeWithModifiers(leftArguments(index), If(leftHasModifiers, leftNamed.GetTypeArgumentCustomModifiers(index), Nothing)),
                                     New TypeWithModifiers(rightArguments(index), If(rightHasModifiers, rightNamed.GetTypeArgumentCustomModifiers(index), Nothing))) Then
                            Return False
                        End If
                    Next

                    If leftNamed.ContainingType Is Nothing AndAlso rightNamed.ContainingType Is Nothing Then
                        Return True
                    End If

                    If leftNamed.ContainingType Is Nothing OrElse rightNamed.ContainingType Is Nothing Then
                        Return False
                    End If

                    Return Unify(New TypeWithModifiers(leftNamed.ContainingType), New TypeWithModifiers(rightNamed.ContainingType))
                End If

                Return False
            End Function

            Friend Function SubstituteCandidate(candidate As NamedTypeSymbol) As NamedTypeSymbol
                If _map.Count = 0 OrElse _failed Then
                    Return If(_failed, Nothing, candidate)
                End If

                Dim parameters = ArrayBuilder(Of TypeParameterSymbol).GetInstance()
                CollectParameters(candidate, parameters)
                Dim arguments = ArrayBuilder(Of TypeWithModifiers).GetInstance(parameters.Count)
                Dim changed = False
                For Each parameter In parameters
                    Dim image As New TypeWithModifiers(parameter)
                    If Not TryRewrite(image) Then
                        parameters.Free()
                        arguments.Free()
                        Return Nothing
                    End If

                    arguments.Add(image)
                    changed = changed OrElse Not image.Is(parameter)
                Next

                If Not changed Then
                    parameters.Free()
                    arguments.Free()
                    Return candidate
                End If

                Dim substitution = TypeSubstitution.Create(candidate, parameters.ToImmutableAndFree(), arguments.ToImmutableAndFree(), allowAlphaRenamedTypeParametersAsArguments:=True)
                If substitution Is Nothing Then
                    Return candidate
                End If

                Return DirectCast(candidate.InternalSubstituteTypeParameters(substitution).AsTypeSymbolOnly(), NamedTypeSymbol)
            End Function

            Private Function TryRewrite(ByRef type As TypeWithModifiers) As Boolean
                Dim seen As HashSet(Of TypeParameterSymbol) = Nothing
                Do
                    If type.Type Is Nothing OrElse type.Type.TypeKind <> TypeKind.TypeParameter Then
                        Return True
                    End If

                    Dim parameter = DirectCast(type.Type, TypeParameterSymbol).OriginalDefinition
                    If seen Is Nothing Then
                        seen = New HashSet(Of TypeParameterSymbol)()
                    End If

                    ' A parameter can occur only once in an acyclic chain. This bounds the walk
                    ' by the number of distinct parameters and rejects a cyclic map.
                    If Not seen.Add(parameter) Then
                        _failed = True
                        Return False
                    End If

                    Dim mapped As TypeWithModifiers = Nothing
                    If Not _map.TryGetValue(parameter, mapped) Then
                        Return True
                    End If

                    type = New TypeWithModifiers(mapped.Type, type.CustomModifiers.Concat(mapped.CustomModifiers))
                Loop
            End Function

            Private Function Bind(parameter As TypeParameterSymbol, target As TypeWithModifiers) As Boolean
                Dim existing As TypeWithModifiers = Nothing
                If _map.TryGetValue(parameter, existing) Then
                    Return existing.IsSameType(target, TypeCompareKind.CLRSignatureCompareOptions)
                End If

                _map.Add(parameter, target)
                Return True
            End Function

            Private Shared Function Contains(type As TypeSymbol, parameter As TypeParameterSymbol) As Boolean
                If type Is Nothing Then
                    Return False
                End If

                If type.TypeKind = TypeKind.TypeParameter Then
                    Return DirectCast(type, TypeParameterSymbol).OriginalDefinition Is parameter
                End If

                Dim named = TryCast(type, NamedTypeSymbol)
                If named IsNot Nothing Then
                    For Each argument In named.TypeArgumentsNoUseSiteDiagnostics
                        If Contains(argument, parameter) Then
                            Return True
                        End If
                    Next

                    Return Contains(named.ContainingType, parameter)
                End If

                Dim arrayType = TryCast(type, ArrayTypeSymbol)
                If arrayType IsNot Nothing Then
                    Return Contains(arrayType.ElementType, parameter)
                End If

                Dim pointer = TryCast(type, PointerTypeSymbol)
                If pointer IsNot Nothing Then
                    Return Contains(pointer.PointedAtType, parameter)
                End If

                Return False
            End Function
        End Class

        Private Shared Sub CollectParameters(type As NamedTypeSymbol, parameters As ArrayBuilder(Of TypeParameterSymbol))
            If type.ContainingType IsNot Nothing Then
                CollectParameters(type.ContainingType, parameters)
            End If

            For Each parameter In type.TypeParameters
                parameters.Add(parameter)
            Next
        End Sub
    End Class

End Namespace
