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

            Dim candidateMap As New Dictionary(Of TypeParameterSymbol, TypeSymbol)()
            Dim closedMap As New Dictionary(Of TypeParameterSymbol, TypeSymbol)()
            If Not MatchTypes(baseType, closedType, candidate, candidateMap, closedMap) Then
                Return Nothing
            End If

            Return SubstituteCandidate(candidate, candidateMap)
        End Function

        Private Shared Function MatchTypes(
            basePart As TypeSymbol,
            closedPart As TypeSymbol,
            candidate As NamedTypeSymbol,
            candidateMap As Dictionary(Of TypeParameterSymbol, TypeSymbol),
            closedMap As Dictionary(Of TypeParameterSymbol, TypeSymbol)) As Boolean

            If basePart Is Nothing OrElse closedPart Is Nothing Then
                Return False
            End If

            If TypeSymbol.Equals(basePart, closedPart, TypeCompareKind.CLRSignatureCompareOptions) Then
                Return True
            End If

            If basePart.TypeKind = TypeKind.TypeParameter Then
                Dim parameter = DirectCast(basePart, TypeParameterSymbol)
                If IsOwnedByCandidate(parameter, candidate) Then
                    If closedPart.TypeKind = TypeKind.Pointer Then
                        Return False
                    End If

                    If ContainsTypeParameter(closedPart, parameter) Then
                        Return False
                    End If

                    Return Bind(candidateMap, parameter.OriginalDefinition, closedPart)
                End If
            End If

            If closedPart.TypeKind = TypeKind.TypeParameter Then
                Dim parameter = DirectCast(closedPart, TypeParameterSymbol)
                If Not IsOwnedByCandidate(parameter, candidate) Then
                    Return Bind(closedMap, parameter.OriginalDefinition, basePart)
                End If
            End If

            If basePart.TypeKind = TypeKind.Array OrElse closedPart.TypeKind = TypeKind.Array Then
                Dim baseArray = TryCast(basePart, ArrayTypeSymbol)
                Dim closedArray = TryCast(closedPart, ArrayTypeSymbol)
                If baseArray Is Nothing OrElse closedArray Is Nothing OrElse baseArray.Rank <> closedArray.Rank OrElse baseArray.IsSZArray <> closedArray.IsSZArray Then
                    Return False
                End If

                Return MatchTypes(baseArray.ElementType, closedArray.ElementType, candidate, candidateMap, closedMap)
            End If

            If basePart.TypeKind = TypeKind.Pointer OrElse closedPart.TypeKind = TypeKind.Pointer Then
                If basePart.TypeKind <> closedPart.TypeKind Then
                    Return False
                End If

                Return MatchTypes(DirectCast(basePart, PointerTypeSymbol).PointedAtType, DirectCast(closedPart, PointerTypeSymbol).PointedAtType, candidate, candidateMap, closedMap)
            End If

            Dim baseNamed = TryCast(basePart, NamedTypeSymbol)
            Dim closedNamed = TryCast(closedPart, NamedTypeSymbol)
            If baseNamed Is Nothing OrElse closedNamed Is Nothing OrElse baseNamed.Arity <> closedNamed.Arity Then
                Return False
            End If

            If Not TypeSymbol.Equals(baseNamed.OriginalDefinition, closedNamed.OriginalDefinition, TypeCompareKind.ConsiderEverything) Then
                Return False
            End If

            Dim baseArguments = baseNamed.TypeArgumentsNoUseSiteDiagnostics
            Dim closedArguments = closedNamed.TypeArgumentsNoUseSiteDiagnostics
            For index = 0 To baseArguments.Length - 1
                If Not MatchTypes(baseArguments(index), closedArguments(index), candidate, candidateMap, closedMap) Then
                    Return False
                End If
            Next

            If baseNamed.ContainingType Is Nothing AndAlso closedNamed.ContainingType Is Nothing Then
                Return True
            End If

            If baseNamed.ContainingType Is Nothing OrElse closedNamed.ContainingType Is Nothing Then
                Return False
            End If

            Return MatchTypes(baseNamed.ContainingType, closedNamed.ContainingType, candidate, candidateMap, closedMap)
        End Function

        Private Shared Function IsOwnedByCandidate(parameter As TypeParameterSymbol, candidate As NamedTypeSymbol) As Boolean
            Dim owner = parameter.OriginalDefinition.ContainingSymbol
            Dim current As NamedTypeSymbol = candidate
            While current IsNot Nothing
                If owner Is current Then
                    Return True
                End If

                current = current.ContainingType
            End While

            Return False
        End Function

        Private Shared Function Bind(map As Dictionary(Of TypeParameterSymbol, TypeSymbol), parameter As TypeParameterSymbol, target As TypeSymbol) As Boolean
            Dim existing As TypeSymbol = Nothing
            If map.TryGetValue(parameter, existing) Then
                Return TypeSymbol.Equals(existing, target, TypeCompareKind.CLRSignatureCompareOptions)
            End If

            map.Add(parameter, target)
            Return True
        End Function

        Private Shared Function ContainsTypeParameter(type As TypeSymbol, parameter As TypeParameterSymbol) As Boolean
            If type Is Nothing Then
                Return False
            End If

            If type.TypeKind = TypeKind.TypeParameter Then
                Return DirectCast(type, TypeParameterSymbol).OriginalDefinition Is parameter.OriginalDefinition
            End If

            Dim named = TryCast(type, NamedTypeSymbol)
            If named IsNot Nothing Then
                For Each argument In named.TypeArgumentsNoUseSiteDiagnostics
                    If ContainsTypeParameter(argument, parameter) Then
                        Return True
                    End If
                Next

                Return ContainsTypeParameter(named.ContainingType, parameter)
            End If

            Dim arrayType = TryCast(type, ArrayTypeSymbol)
            If arrayType IsNot Nothing Then
                Return ContainsTypeParameter(arrayType.ElementType, parameter)
            End If

            If type.TypeKind = TypeKind.Pointer Then
                Return ContainsTypeParameter(DirectCast(type, PointerTypeSymbol).PointedAtType, parameter)
            End If

            Return False
        End Function

        Private Shared Function SubstituteCandidate(candidate As NamedTypeSymbol, map As Dictionary(Of TypeParameterSymbol, TypeSymbol)) As NamedTypeSymbol
            If map.Count = 0 Then
                Return candidate
            End If

            Dim parameters = ArrayBuilder(Of TypeParameterSymbol).GetInstance()
            CollectParameters(candidate, parameters)
            Dim arguments = ArrayBuilder(Of TypeSymbol).GetInstance(parameters.Count)
            Dim changed = False
            For Each parameter In parameters
                Dim mapped As TypeSymbol = Nothing
                If map.TryGetValue(parameter, mapped) Then
                    arguments.Add(mapped)
                    changed = changed OrElse Not TypeSymbol.Equals(mapped, parameter, TypeCompareKind.CLRSignatureCompareOptions)
                Else
                    arguments.Add(parameter)
                End If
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
