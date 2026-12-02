' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports Microsoft.CodeAnalysis.PooledObjects

Namespace Microsoft.CodeAnalysis.VisualBasic.Symbols

    ''' <summary>
    ''' Copies nullable annotations onto a type produced by substitution.
    ''' Annotations are not part of CLR type identity, so substitution builds a new
    ''' type that would otherwise drop them.
    ''' </summary>
    Friend Module NullableAnnotationSubstitution

        Friend Function Preserve(original As TypeSymbol, substituted As TypeSymbol, Optional containing As NamedTypeSymbol = Nothing, Optional method As MethodSymbol = Nothing) As TypeSymbol
            If original Is Nothing OrElse substituted Is Nothing OrElse original Is substituted Then
                Return substituted
            End If

            Return PreserveCore(original, substituted, containing, method)
        End Function

        ''' <summary>
        ''' Copies the annotations and returns the type to use, which is the substituted type unless substitution reduced an
        ''' annotated identity construction (VB-030), such as Box(Of T?) seen through a Box(Of T?) receiver, to the shared
        ''' definition. Such a type, and any type containing it, is replaced by a new construction that owns the
        ''' annotations. The shared definition is never written.
        ''' </summary>
        Private Function PreserveCore(original As TypeSymbol, substituted As TypeSymbol, containing As NamedTypeSymbol, method As MethodSymbol) As TypeSymbol
            If original Is Nothing OrElse substituted Is Nothing OrElse original Is substituted Then
                Return substituted
            End If

            Dim originalArray = TryCast(original, ArrayTypeSymbol)
            Dim substitutedArray = TryCast(substituted, ArrayTypeSymbol)
            If originalArray IsNot Nothing AndAlso substitutedArray IsNot Nothing Then
                Dim element = PreserveCore(originalArray.ElementType, substitutedArray.ElementType, containing, method)
                If element IsNot Nothing AndAlso element IsNot substitutedArray.ElementType Then
                    substitutedArray = substitutedArray.WithElementType(element)
                End If

                substitutedArray.SetElementNullableAnnotation(SubstituteMemberAnnotation(originalArray.ElementType, substitutedArray.ElementType, originalArray.ElementNullableAnnotation, containing, method))
                Return substitutedArray
            End If

            Dim originalNamed = TryCast(original, NamedTypeSymbol)
            Dim substitutedNamed = TryCast(substituted, NamedTypeSymbol)
            If originalNamed Is Nothing OrElse substitutedNamed Is Nothing Then
                Return substituted
            End If

            ' Substitution or retargeting can reduce a construction with annotations to a shared definition, for example
            ' Box(Of T?) seen through a Box(Of T?) receiver, or Box(Of U?) with U replaced by T inside Box(Of T). The
            ' definition is never written; a new identity construction takes the annotations instead.
            If substitutedNamed.IsDefinition AndAlso Not originalNamed.IsDefinition AndAlso
               substitutedNamed.IsGenericType AndAlso substitutedNamed.Arity = originalNamed.Arity AndAlso
               TypeOf substitutedNamed IsNot TupleTypeSymbol AndAlso TypeOf originalNamed IsNot TupleTypeSymbol AndAlso
               HasSignificantAnnotation(originalNamed) Then
                substitutedNamed = If(TryCast(substitutedNamed, InstanceTypeSymbol)?.ConstructAnnotatedIdentity(), substitutedNamed)
            End If

            If originalNamed.ContainingType IsNot Nothing AndAlso
               substitutedNamed.ContainingType IsNot Nothing AndAlso
               substitutedNamed.ContainingType IsNot originalNamed.ContainingType Then
                Dim container = TryCast(PreserveCore(originalNamed.ContainingType, substitutedNamed.ContainingType, containing, method), NamedTypeSymbol)
                If container IsNot Nothing AndAlso container IsNot substitutedNamed.ContainingType AndAlso TypeOf substitutedNamed IsNot TupleTypeSymbol Then
                    substitutedNamed = If(RebuildConstruction(substitutedNamed, container, Nothing), substitutedNamed)
                End If
            End If

            ' A tuple has no type arguments of its own: its element annotations are logical annotations on the tuple.
            ' Carry them with the same member rule as type arguments. The stamp writes the substituted tuple and its
            ' constructed shapes only, never a shared definition.
            Dim originalTuple = TryCast(originalNamed, TupleTypeSymbol)
            Dim substitutedTuple = TryCast(substitutedNamed, TupleTypeSymbol)
            If originalTuple IsNot Nothing AndAlso substitutedTuple IsNot Nothing Then
                Dim originalElements = originalTuple.TupleElementTypes
                Dim substitutedElements = substitutedTuple.TupleElementTypes
                If originalElements.Length = substitutedElements.Length Then
                    Dim elementAnnotations(substitutedElements.Length - 1) As NullableAnnotation
                    For i = 0 To substitutedElements.Length - 1
                        elementAnnotations(i) = SubstituteMemberAnnotation(originalElements(i), substitutedElements(i), originalTuple.GetLogicalElementAnnotation(i), containing, method)
                        PreserveCore(originalElements(i), substitutedElements(i), containing, method)
                    Next

                    TupleTypeSymbol.StampLogicalElementAnnotations(substitutedTuple, elementAnnotations.AsImmutableOrNull())
                End If

                Return substitutedTuple
            End If

            If originalNamed.Arity = 0 OrElse substitutedNamed.Arity <> originalNamed.Arity OrElse substitutedNamed.IsDefinition Then
                Return substitutedNamed
            End If

            Dim originalArguments = originalNamed.TypeArgumentsNoUseSiteDiagnostics
            Dim substitutedArguments = substitutedNamed.TypeArgumentsNoUseSiteDiagnostics
            Dim originalAnnotations = originalNamed.GetTypeArgumentNullableAnnotations()
            If originalArguments.Length <> substitutedArguments.Length OrElse
               originalAnnotations.IsDefault OrElse
               originalAnnotations.Length <> substitutedArguments.Length Then
                Return substitutedNamed
            End If

            Dim adjusted(substitutedArguments.Length - 1) As NullableAnnotation
            Dim replacedArguments As TypeSymbol() = Nothing
            For i = 0 To substitutedArguments.Length - 1
                adjusted(i) = SubstituteMemberAnnotation(originalArguments(i), substitutedArguments(i), originalAnnotations(i), containing, method)
                Dim argument = PreserveCore(originalArguments(i), substitutedArguments(i), containing, method)
                If argument IsNot Nothing AndAlso argument IsNot substitutedArguments(i) Then
                    If replacedArguments Is Nothing Then
                        replacedArguments = New TypeSymbol(substitutedArguments.Length - 1) {}
                    End If

                    replacedArguments(i) = argument
                End If
            Next

            If replacedArguments IsNot Nothing Then
                Dim rebuilt = RebuildConstruction(substitutedNamed, Nothing, replacedArguments)
                If rebuilt IsNot Nothing AndAlso Not rebuilt.IsDefinition Then
                    substitutedNamed = rebuilt
                End If
            End If

            substitutedNamed.SetTypeArgumentNullableAnnotations(adjusted.AsImmutableOrNull())
            Return substitutedNamed
        End Function

        Private Function HasSignificantAnnotation(named As NamedTypeSymbol) As Boolean
            Dim current = named
            While current IsNot Nothing
                If current.Arity > 0 Then
                    For Each annotation In current.GetTypeArgumentNullableAnnotations()
                        If annotation <> NullableAnnotation.None Then
                            Return True
                        End If
                    Next
                End If

                current = current.ContainingType
            End While

            Return False
        End Function

        ''' <summary>
        ''' True for a construction equal to its definition that owns the annotations of one identity use (VB-030).
        ''' </summary>
        Friend Function IsAnnotatedIdentity(type As NamedTypeSymbol) As Boolean
            If type Is Nothing OrElse type.IsDefinition Then
                Return False
            End If

            Dim substitution = type.TypeSubstitution
            Return substitution IsNot Nothing AndAlso substitution.IsAnnotationIdentity()
        End Function

        ''' <summary>
        ''' Rebuilds a type around a replaced containing type and/or replaced type arguments (a Nothing element keeps the
        ''' existing argument). The CLR identity is unchanged. Returns Nothing when the type cannot be found in the replaced
        ''' container.
        ''' </summary>
        Friend Function RebuildConstruction(named As NamedTypeSymbol, container As NamedTypeSymbol, arguments As TypeSymbol()) As NamedTypeSymbol
            Dim definition = named.OriginalDefinition
            Dim member As NamedTypeSymbol = definition
            If container Is Nothing Then
                container = named.ContainingType
            End If

            If container IsNot Nothing AndAlso Not container.IsDefinition Then
                member = Nothing
                For Each candidate In container.GetTypeMembers(definition.Name, definition.Arity)
                    If candidate.OriginalDefinition Is definition Then
                        member = candidate
                        Exit For
                    End If
                Next

                If member Is Nothing Then
                    Return Nothing
                End If
            End If

            If definition.Arity = 0 Then
                Return member
            End If

            Dim existing = named.TypeArgumentsNoUseSiteDiagnostics
            Dim newArguments = ArrayBuilder(Of TypeWithModifiers).GetInstance(existing.Length)
            For i = 0 To existing.Length - 1
                Dim argument = If(arguments Is Nothing OrElse arguments(i) Is Nothing, existing(i), arguments(i))
                newArguments.Add(New TypeWithModifiers(argument, If(named.HasTypeArgumentsCustomModifiers, named.GetTypeArgumentCustomModifiers(i), Nothing)))
            Next

            Dim argumentsWithModifiers = newArguments.ToImmutableAndFree()
            If member.IsDefinition Then
                Return definition.Construct(TypeSubstitution.Create(definition, definition.TypeParameters, argumentsWithModifiers, False))
            End If

            Dim specialized = TryCast(member, SubstitutedNamedType.SpecializedGenericType)
            If specialized Is Nothing Then
                Return Nothing
            End If

            Dim substitution = TypeSubstitution.Create(specialized.TypeSubstitution.Parent, definition, argumentsWithModifiers, allowAlphaRenamedTypeParametersAsArguments:=True)
            Return New SubstitutedNamedType.ConstructedSpecializedGenericType(specialized, substitution)
        End Function

        Friend Function AdjustTopLevel(originalType As TypeSymbol, substitutedType As TypeSymbol, annotation As NullableAnnotation) As NullableAnnotation
            ' T? is an annotation on T. Substituting a value type, including Nullable(Of T),
            ' drops that annotation and does not produce another Nullable(Of T).
            If originalType IsNot Nothing AndAlso
               originalType.TypeKind = TypeKind.TypeParameter AndAlso
               substitutedType IsNot Nothing AndAlso
               substitutedType.IsValueType Then
                Return NullableAnnotation.None
            End If

            Return annotation
        End Function

        Friend Function SubstituteMemberAnnotation(originalType As TypeSymbol, substitutedType As TypeSymbol, annotation As NullableAnnotation, containingType As NamedTypeSymbol, Optional method As MethodSymbol = Nothing) As NullableAnnotation
            Dim adjusted = AdjustTopLevel(originalType, substitutedType, annotation)
            If annotation = NullableAnnotation.Annotated AndAlso adjusted <> NullableAnnotation.None Then
                Return NullableAnnotation.Annotated
            End If

            Dim parameter = TryCast(originalType, TypeParameterSymbol)
            If parameter IsNot Nothing AndAlso method IsNot Nothing Then
                Dim methodOwner = TryCast(parameter.ContainingSymbol, MethodSymbol)
                If methodOwner IsNot Nothing AndAlso method.OriginalDefinition Is methodOwner.OriginalDefinition Then
                    Dim methodAnnotations = method.GetTypeArgumentNullableAnnotations()
                    If Not methodAnnotations.IsDefault AndAlso
                       parameter.Ordinal >= 0 AndAlso
                       parameter.Ordinal < methodAnnotations.Length AndAlso
                       methodAnnotations(parameter.Ordinal) <> NullableAnnotation.None Then
                        If substitutedType IsNot Nothing AndAlso substitutedType.IsValueType Then
                            Return NullableAnnotation.None
                        End If

                        Return methodAnnotations(parameter.Ordinal)
                    End If
                End If
            End If

            Dim owner = TryCast(If(parameter Is Nothing, Nothing, parameter.ContainingSymbol), NamedTypeSymbol)
            Dim current = containingType
            Dim guard = 0
            While parameter IsNot Nothing AndAlso owner IsNot Nothing AndAlso current IsNot Nothing AndAlso guard < 16
                guard += 1
                If current.OriginalDefinition Is owner Then
                    Dim annotations = current.GetTypeArgumentNullableAnnotations()
                    If parameter.Ordinal >= 0 AndAlso parameter.Ordinal < annotations.Length AndAlso annotations(parameter.Ordinal) <> NullableAnnotation.None Then
                        Return annotations(parameter.Ordinal)
                    End If

                    Exit While
                End If

                Dim baseType = current.BaseTypeNoUseSiteDiagnostics
                If baseType IsNot Nothing AndAlso baseType.SpecialType <> SpecialType.System_Object Then
                    current = baseType
                Else
                    current = current.ContainingType
                End If
            End While

            Return adjusted
        End Function

    End Module

End Namespace
