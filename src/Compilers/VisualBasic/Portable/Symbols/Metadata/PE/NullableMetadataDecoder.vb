' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.Reflection.Metadata
Imports Microsoft.CodeAnalysis.PooledObjects

Namespace Microsoft.CodeAnalysis.VisualBasic.Symbols.Metadata.PE

    ''' <summary>
    ''' Applies the standard .NET nullable metadata contract
    ''' (<c>NullableAttribute</c> and <c>NullableContextAttribute</c>) to a VB type tree.
    ''' Bytes are 0 oblivious, 1 not annotated, and 2 annotated. A single byte, or a context
    ''' byte, applies to every annotated position. A byte array is a preorder walk and must
    ''' be consumed exactly. Malformed metadata leaves the type oblivious.
    ''' </summary>
    Friend NotInheritable Class NullableMetadataDecoder

        Private Const MaxDepth As Integer = 512

        Private Sub New()
        End Sub

        Friend Shared Function ContextValue(symbol As Symbol) As Byte?
            Dim current = symbol
            While current IsNot Nothing
                Dim method = TryCast(current, PEMethodSymbol)
                If method IsNot Nothing Then
                    Return method.GetNullableContextValue()
                End If

                Dim type = TryCast(current, PENamedTypeSymbol)
                If type IsNot Nothing Then
                    Return type.GetNullableContextValue()
                End If

                current = current.ContainingType
            End While

            Return Nothing
        End Function

        Friend Shared Function Transform(
            metadataType As TypeSymbol,
            target As EntityHandle,
            moduleSymbol As PEModuleSymbol,
            accessSymbol As Symbol,
            contextSymbol As Symbol) As DecodedNullableType

            If metadataType Is Nothing OrElse moduleSymbol Is Nothing Then
                Return New DecodedNullableType(metadataType, NullableAnnotation.None)
            End If

            Dim defaultFlag As Byte = 0
            Dim transforms As ImmutableArray(Of Byte) = Nothing
            Dim hasAttribute As Boolean = False

            If Not target.IsNil Then
                hasAttribute = moduleSymbol.[Module].HasNullableAttribute(target, defaultFlag, transforms)
            End If

            If Not hasAttribute Then
                Dim context = ContextValue(contextSymbol)
                If Not context.HasValue Then
                    Return New DecodedNullableType(metadataType, NullableAnnotation.None)
                End If

                defaultFlag = context.Value
                transforms = Nothing
            End If

            If accessSymbol IsNot Nothing AndAlso Not moduleSymbol.ShouldDecodeNullableAttributes(accessSymbol) Then
                Return New DecodedNullableType(metadataType, NullableAnnotation.None)
            End If

            Dim position As Integer = 0
            Dim node = TryBuild(metadataType, defaultFlag, transforms, position, depth:=0)
            If node Is Nothing Then
                Return New DecodedNullableType(metadataType, NullableAnnotation.None)
            End If

            If Not transforms.IsDefault AndAlso position <> transforms.Length Then
                Return New DecodedNullableType(metadataType, NullableAnnotation.None)
            End If

            Return New DecodedNullableType(Commit(node), node.Annotation)
        End Function

        Private Shared Function TryBuild(
            type As TypeSymbol,
            defaultFlag As Byte,
            transforms As ImmutableArray(Of Byte),
            ByRef position As Integer,
            depth As Integer) As NullableTypeNode

            If type Is Nothing OrElse depth > MaxDepth Then
                Return Nothing
            End If

            ' Nullable(Of T) and other non-generic value types occupy no byte and have no annotated children.
            If IsNonGenericValueType(type) Then
                Return New NullableTypeNode(type, NullableAnnotation.None)
            End If

            Dim annotation As NullableAnnotation
            If Not TryTakeFlag(type, defaultFlag, transforms, position, annotation) Then
                Return Nothing
            End If

            Dim node As New NullableTypeNode(type, annotation)
            Dim current = node
            Dim currentType = type

            Do
                Dim pointer = TryCast(currentType, PointerTypeSymbol)
                If pointer IsNot Nothing Then
                    current.Element = TryBuild(pointer.PointedAtType, defaultFlag, transforms, position, depth + 1)
                    If current.Element Is Nothing Then
                        Return Nothing
                    End If

                    Return node
                End If

                Dim array = TryCast(currentType, ArrayTypeSymbol)
                If array Is Nothing Then
                    Exit Do
                End If

                Dim elementAnnotation As NullableAnnotation
                If Not TryTakeFlag(array.ElementType, defaultFlag, transforms, position, elementAnnotation) Then
                    Return Nothing
                End If

                Dim elementNode As New NullableTypeNode(array.ElementType, elementAnnotation)
                current.Element = elementNode
                current = elementNode
                currentType = array.ElementType
                depth += 1
                If depth > MaxDepth Then
                    Return Nothing
                End If
            Loop

            Dim named = TryCast(currentType, NamedTypeSymbol)
            If named IsNot Nothing Then
                If Not TryAttachNamedChildren(current, named, defaultFlag, transforms, position, depth) Then
                    Return Nothing
                End If
            End If

            Return node
        End Function

        Private Shared Function TryTakeFlag(
            type As TypeSymbol,
            defaultFlag As Byte,
            transforms As ImmutableArray(Of Byte),
            ByRef position As Integer,
            ByRef annotation As NullableAnnotation) As Boolean

            Dim flag As Byte
            If IsNonGenericValueType(type) Then
                flag = 0
            ElseIf transforms.IsDefault Then
                flag = defaultFlag
            ElseIf position < transforms.Length Then
                flag = transforms(position)
                position += 1
            Else
                annotation = NullableAnnotation.None
                Return False
            End If

            If flag > 2 Then
                annotation = NullableAnnotation.None
                Return False
            End If

            annotation = CType(flag, NullableAnnotation)
            Return True
        End Function

        ''' <summary>
        ''' A non-generic value type, including <c>Nullable(Of T)</c>, does not occupy a byte.
        ''' Type parameters, arrays, pointers, and other generic types do.
        ''' </summary>
        Private Shared Function IsNonGenericValueType(type As TypeSymbol) As Boolean
            If type Is Nothing OrElse TypeOf type Is PointerTypeSymbol OrElse TypeOf type Is ArrayTypeSymbol OrElse type.IsTupleType Then
                Return False
            End If

            Dim named = TryCast(type, NamedTypeSymbol)
            If named Is Nothing Then
                Return False
            End If

            If named.IsGenericType Then
                Return type.IsNullableType()
            End If

            ' A metadata type can be classified while its declared base is still being resolved (MI-1).
            Dim peType = TryCast(type, PENamedTypeSymbol)
            If peType IsNot Nothing Then
                Return peType.IsValueTypeWithoutDeclaredBaseResolution()
            End If

            Return type.IsValueType
        End Function

        Private Shared Function TryAttachNamedChildren(
            node As NullableTypeNode,
            named As NamedTypeSymbol,
            defaultFlag As Byte,
            transforms As ImmutableArray(Of Byte),
            ByRef position As Integer,
            depth As Integer) As Boolean

            Dim shape = named
            If named.IsTupleType AndAlso named.TupleUnderlyingType IsNot Nothing Then
                shape = named.TupleUnderlyingType
            End If

            Dim containing As NullableTypeNode = Nothing
            If shape.ContainingType IsNot Nothing Then
                If Not TryBuildContainer(shape.ContainingType, defaultFlag, transforms, position, depth + 1, containing) Then
                    Return False
                End If
            End If

            node.Containing = containing
            Return TryBuildArguments(shape, defaultFlag, transforms, position, depth + 1, node.Arguments)
        End Function

        ''' <summary>
        ''' Containing types contribute their type arguments, not a byte for the container itself.
        ''' </summary>
        Private Shared Function TryBuildContainer(
            container As NamedTypeSymbol,
            defaultFlag As Byte,
            transforms As ImmutableArray(Of Byte),
            ByRef position As Integer,
            depth As Integer,
            ByRef node As NullableTypeNode) As Boolean

            node = Nothing
            If container Is Nothing OrElse depth > MaxDepth Then
                Return container Is Nothing
            End If

            Dim containing As NullableTypeNode = Nothing
            If container.ContainingType IsNot Nothing Then
                If Not TryBuildContainer(container.ContainingType, defaultFlag, transforms, position, depth + 1, containing) Then
                    Return False
                End If
            End If

            Dim arguments As ImmutableArray(Of NullableTypeNode) = Nothing
            If Not TryBuildArguments(container, defaultFlag, transforms, position, depth + 1, arguments) Then
                Return False
            End If

            If containing Is Nothing AndAlso arguments.IsDefault Then
                Return True
            End If

            node = New NullableTypeNode(container, NullableAnnotation.None)
            node.Containing = containing
            node.Arguments = arguments
            Return True
        End Function

        Private Shared Function TryBuildArguments(
            named As NamedTypeSymbol,
            defaultFlag As Byte,
            transforms As ImmutableArray(Of Byte),
            ByRef position As Integer,
            depth As Integer,
            ByRef arguments As ImmutableArray(Of NullableTypeNode)) As Boolean

            arguments = Nothing
            If named Is Nothing OrElse named.Arity = 0 Then
                Return True
            End If

            Dim typeArguments = named.TypeArgumentsNoUseSiteDiagnostics
            If typeArguments.Length <> named.Arity Then
                Return False
            End If

            Dim built(typeArguments.Length - 1) As NullableTypeNode
            For i = 0 To typeArguments.Length - 1
                built(i) = TryBuild(typeArguments(i), defaultFlag, transforms, position, depth)
                If built(i) Is Nothing Then
                    Return False
                End If
            Next

            arguments = built.AsImmutable()
            Return True
        End Function

        ''' <summary>
        ''' Stores the decoded annotations and returns the type to use. The type is the one given, except where a
        ''' System.ValueTuple shape decoded as its own shared generic definition (an identity tuple inside a ValueTuple
        ''' member) carries annotations. A shared definition is never written (VB-030), so that occurrence is replaced by a
        ''' tuple that owns its annotations, and the types containing it are rebuilt around it. CLR identity is unchanged.
        ''' </summary>
        Private Shared Function Commit(node As NullableTypeNode) As TypeSymbol
            If node Is Nothing Then
                Return Nothing
            End If

            ' A containing type commits first. It is replaced when it was decoded as an identity use of its own generic
            ' definition with annotations (VB-030), and the type nested in it is then rebuilt around the replacement.
            ' System.ValueTuple types are never nested.
            Dim committedContainer As NamedTypeSymbol = Nothing
            If node.Containing IsNot Nothing Then
                committedContainer = TryCast(Commit(node.Containing), NamedTypeSymbol)
                If committedContainer Is node.Containing.Type Then
                    committedContainer = Nothing
                End If
            End If

            Dim array = TryCast(node.Type, ArrayTypeSymbol)
            If array IsNot Nothing AndAlso node.Element IsNot Nothing Then
                Dim element = Commit(node.Element)
                If element IsNot Nothing AndAlso element IsNot array.ElementType Then
                    array = array.WithElementType(element)
                End If

                array.SetElementNullableAnnotation(node.Element.Annotation)
                Return array
            End If

            If node.Element IsNot Nothing Then
                Commit(node.Element)
            End If

            If node.Arguments.IsDefault Then
                Dim nonGeneric = TryCast(node.Type, NamedTypeSymbol)
                If committedContainer IsNot Nothing AndAlso nonGeneric IsNot Nothing AndAlso Not nonGeneric.IsTupleType Then
                    Return If(NullableAnnotationSubstitution.RebuildConstruction(nonGeneric, committedContainer, Nothing), node.Type)
                End If

                Return node.Type
            End If

            Dim named = TryCast(node.Type, NamedTypeSymbol)
            If named Is Nothing Then
                Return node.Type
            End If

            Dim tuple As NamedTypeSymbol = Nothing
            If named.IsTupleType AndAlso named.TupleUnderlyingType IsNot Nothing Then
                tuple = named
                named = named.TupleUnderlyingType
            End If

            Dim committedArguments(node.Arguments.Length - 1) As TypeSymbol
            Dim argumentsReplaced = False
            For i = 0 To node.Arguments.Length - 1
                committedArguments(i) = Commit(node.Arguments(i))
                If committedArguments(i) IsNot Nothing AndAlso committedArguments(i) IsNot node.Arguments(i).Type Then
                    argumentsReplaced = True
                End If
            Next

            If node.Arguments.Length <> named.Arity Then
                Return node.Type
            End If

            Dim annotations(node.Arguments.Length - 1) As NullableAnnotation
            For i = 0 To node.Arguments.Length - 1
                annotations(i) = node.Arguments(i).Annotation
            Next

            If (argumentsReplaced AndAlso Not named.IsDefinition) OrElse committedContainer IsNot Nothing Then
                Dim rebuilt = NullableAnnotationSubstitution.RebuildConstruction(named, committedContainer, committedArguments)
                If rebuilt IsNot Nothing Then
                    named = rebuilt
                    tuple = If(tuple Is Nothing, Nothing, TupleTypeSymbol.Create(named, tuple.TupleElementNames))
                End If
            End If

            If Not named.IsDefinition Then
                named.SetTypeArgumentNullableAnnotations(annotations.AsImmutable())
                Return If(tuple, named)
            End If

            If tuple Is Nothing Then
                If HasSignificantAnnotation(annotations) AndAlso Not named.IsTupleCompatible() Then
                    ' An identity use of a generic definition, such as Box(Of T?) in a member of Box(Of T), decodes to its
                    ' own construction, equal to the definition, which owns the annotations. The definition is never written.
                    Dim identity = TryCast(named, InstanceTypeSymbol)?.ConstructAnnotatedIdentity()
                    If identity IsNot Nothing Then
                        identity.SetTypeArgumentNullableAnnotations(annotations.AsImmutable())
                        Return identity
                    End If
                End If

                If Not HasSignificantAnnotation(annotations) OrElse Not named.IsTupleCompatible() Then
                    Return node.Type
                End If

                tuple = TupleTypeSymbol.Create(named)
            End If

            ' A shared definition is never written. The tuple this signature decoded owns its annotations.
            TupleTypeSymbol.StampDecodedIdentityShapeAnnotations(tuple, annotations.AsImmutable())
            Return tuple
        End Function

        Private Shared Function HasSignificantAnnotation(annotations As NullableAnnotation()) As Boolean
            For Each annotation In annotations
                If annotation <> NullableAnnotation.None Then
                    Return True
                End If
            Next

            Return False
        End Function

        Private NotInheritable Class NullableTypeNode
            Public ReadOnly Type As TypeSymbol
            Public ReadOnly Annotation As NullableAnnotation
            Public Element As NullableTypeNode
            Public Containing As NullableTypeNode
            Public Arguments As ImmutableArray(Of NullableTypeNode)

            Public Sub New(type As TypeSymbol, annotation As NullableAnnotation)
                Me.Type = type
                Me.Annotation = annotation
            End Sub
        End Class

    End Class

    Friend Structure DecodedNullableType
        Public ReadOnly Type As TypeSymbol
        Public ReadOnly Annotation As NullableAnnotation

        Public Sub New(type As TypeSymbol, annotation As NullableAnnotation)
            Me.Type = type
            Me.Annotation = annotation
        End Sub
    End Structure

End Namespace
