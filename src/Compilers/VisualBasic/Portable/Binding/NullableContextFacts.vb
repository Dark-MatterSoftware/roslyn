' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Concurrent
Imports System.Runtime.CompilerServices
Imports System.Threading
Imports Microsoft.CodeAnalysis.VisualBasic.Symbols
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Utilities

Namespace Microsoft.CodeAnalysis.VisualBasic

    ''' <summary>
    ''' Nullable context for a syntax tree. <c>#Nullable</c> replaces the project switch from that point on.
    ''' <c>Restore</c> returns to the project switch.
    ''' </summary>
    Friend NotInheritable Class NullableContextMap
        Private Shared ReadOnly s_cache As New ConditionalWeakTable(Of SyntaxTree, NullableContextMap)

        Private ReadOnly _project As NullableContextOptions
        Private ReadOnly _positions As Integer()
        Private ReadOnly _contexts As NullableContextOptions()
        Private ReadOnly _inherited As Boolean()

        Private Sub New(project As NullableContextOptions, positions As Integer(), contexts As NullableContextOptions(), inherited As Boolean())
            _project = project
            _positions = positions
            _contexts = contexts
            _inherited = inherited
        End Sub

        Public ReadOnly Property HasDirective As Boolean
            Get
                Return _positions.Length > 0
            End Get
        End Property

        Public Shared Function ForTree(tree As SyntaxTree, project As NullableContextOptions) As NullableContextMap
            Dim cached As NullableContextMap = Nothing
            If s_cache.TryGetValue(tree, cached) AndAlso cached._project = project Then
                Return cached
            End If

            Dim created = Create(tree, project)
            Try
                s_cache.Add(tree, created)
            Catch ex As ArgumentException
            End Try

            Return created
        End Function

        Public Function GetContext(position As Integer) As NullableContextOptions
            Return GetContext(position, _project)
        End Function

        ''' <summary>
        ''' Context at <paramref name="position"/> when the tree starts in <paramref name="initial"/> (G-1). The stored
        ''' directive contexts are unchanged; <c>Restore</c> still means the project setting.
        ''' </summary>
        Public Function GetContext(position As Integer, initial As NullableContextOptions) As NullableContextOptions
            Dim inherited As Boolean = False
            Return GetContext(position, initial, inherited)
        End Function

        ''' <summary>
        ''' Context at <paramref name="position"/> when the tree starts in <paramref name="initial"/> (G-1), along with
        ''' whether the effective context is inherited (before any directive or after <c>#Nullable Restore</c>).
        ''' </summary>
        Public Function GetContext(position As Integer, initial As NullableContextOptions, ByRef inherited As Boolean) As NullableContextOptions
            Dim context = initial
            inherited = True
            For i = 0 To _positions.Length - 1
                If _positions(i) <= position Then
                    context = _contexts(i)
                    inherited = _inherited(i)
                Else
                    Exit For
                End If
            Next

            Return context
        End Function

        Private Shared Function Create(tree As SyntaxTree, project As NullableContextOptions) As NullableContextMap
            Dim positions As New List(Of Integer)()
            Dim contexts As New List(Of NullableContextOptions)()
            Dim inherited As New List(Of Boolean)()
            Collect(tree.GetRoot(), project, positions, contexts, inherited)
            Return New NullableContextMap(project, positions.ToArray(), contexts.ToArray(), inherited.ToArray())
        End Function

        Private Shared Sub Collect(node As SyntaxNode, project As NullableContextOptions, positions As List(Of Integer), contexts As List(Of NullableContextOptions), inherited As List(Of Boolean))
            CollectTrivia(node.GetLeadingTrivia(), project, positions, contexts, inherited)
            CollectTrivia(node.GetTrailingTrivia(), project, positions, contexts, inherited)

            For Each child In node.ChildNodesAndTokens()
                If child.IsNode Then
                    Collect(child.AsNode(), project, positions, contexts, inherited)
                Else
                    CollectTrivia(child.GetLeadingTrivia(), project, positions, contexts, inherited)
                    CollectTrivia(child.GetTrailingTrivia(), project, positions, contexts, inherited)
                End If
            Next
        End Sub

        Private Shared Sub CollectTrivia(triviaList As SyntaxTriviaList, project As NullableContextOptions, positions As List(Of Integer), contexts As List(Of NullableContextOptions), inherited As List(Of Boolean))
            For Each trivia In triviaList
                If trivia.Kind = SyntaxKind.DisabledTextTrivia Then
                    Continue For
                End If

                If trivia.Kind = SyntaxKind.NullableDirectiveTrivia Then
                    Dim directive = DirectCast(trivia.GetStructure(), NullableDirectiveTriviaSyntax)
                    Dim settingText = directive.SettingKeyword.ValueText
                    Dim setting = ContextOf(settingText, project)
                    If setting.HasValue Then
                        positions.Add(trivia.SpanStart)
                        contexts.Add(setting.Value)
                        inherited.Add(String.Equals(settingText, "Restore", StringComparison.OrdinalIgnoreCase))
                    End If
                End If
            Next
        End Sub

        Private Shared Function ContextOf(setting As String, project As NullableContextOptions) As NullableContextOptions?
            If String.Equals(setting, "Enable", StringComparison.OrdinalIgnoreCase) Then
                Return NullableContextOptions.Enable
            ElseIf String.Equals(setting, "Disable", StringComparison.OrdinalIgnoreCase) Then
                Return NullableContextOptions.Disable
            ElseIf String.Equals(setting, "Warnings", StringComparison.OrdinalIgnoreCase) Then
                Return NullableContextOptions.Warnings
            ElseIf String.Equals(setting, "Annotations", StringComparison.OrdinalIgnoreCase) Then
                Return NullableContextOptions.Annotations
            ElseIf String.Equals(setting, "Restore", StringComparison.OrdinalIgnoreCase) Then
                Return project
            End If

            Return Nothing
        End Function
    End Class

    Friend Module NullableContextFacts
        ' G-1 (P-4): generated status depends on the compilation's SyntaxTreeOptionsProvider, so it is cached per
        ' compilation (compilation options are immutable; every options/tree/reference change creates a new
        ' compilation and therefore a fresh cache). Entries are collected with the compilation. It is never stored
        ' in the tree-only directive map.
        Private ReadOnly s_generatedStatus As New ConditionalWeakTable(Of VisualBasicCompilation, ConcurrentDictionary(Of SyntaxTree, Boolean))

        ' G-1: the shared heuristic depends only on the tree object (file path and root leading trivia), so it is
        ' cached per tree object. Entries are collected with the tree.
        Private ReadOnly s_heuristic As New ConditionalWeakTable(Of SyntaxTree, StrongBox(Of Boolean))

        Public Function ForTree(tree As SyntaxTree, project As NullableContextOptions) As NullableContextMap
            Return NullableContextMap.ForTree(tree, project)
        End Function

        ''' <summary>
        ''' G-1: the nullable context before the first effective directive of <paramref name="tree"/>. For a vbnext
        ''' compilation it is <c>Disable</c> when the tree is recognized as generated and is not compiler-owned (My
        ''' template or embedded runtime tree, by identity); otherwise it is the project setting.
        ''' </summary>
        Public Function InitialContext(compilation As VisualBasicCompilation, tree As SyntaxTree, project As NullableContextOptions) As NullableContextOptions
            If compilation Is Nothing OrElse tree Is Nothing OrElse compilation.LanguageVersion < LanguageVersion.VbNext Then
                Return project
            End If

            If tree.IsEmbeddedOrMyTemplateTree() Then
                Return project
            End If

            Return If(IsGeneratedTree(compilation, tree), NullableContextOptions.Disable, project)
        End Function

        ''' <summary>
        ''' Context at <paramref name="position"/> of <paramref name="tree"/> with the G-1 initial context.
        ''' </summary>
        Public Function ContextAt(compilation As VisualBasicCompilation, tree As SyntaxTree, position As Integer, project As NullableContextOptions) As NullableContextOptions
            Return ForTree(tree, project).GetContext(position, InitialContext(compilation, tree, project))
        End Function

        ''' <summary>
        ''' Public <see cref="NullableContext"/> at <paramref name="position"/> of <paramref name="tree"/>.
        ''' Preserves exact legacy behavior for language versions below <see cref="LanguageVersion.VbNext"/>.
        ''' </summary>
        Public Function GetNullableContext(compilation As VisualBasicCompilation, tree As SyntaxTree, position As Integer) As NullableContext
            If compilation Is Nothing OrElse tree Is Nothing OrElse compilation.LanguageVersion < LanguageVersion.VbNext Then
                Return NullableContext.Disabled Or NullableContext.ContextInherited
            End If

            Dim project = compilation.Options.NullableContextOptions
            Dim initial = InitialContext(compilation, tree, project)
            Dim inherited As Boolean = False
            Dim effective = ForTree(tree, project).GetContext(position, initial, inherited)

            Dim result = NullableContext.Disabled
            If (effective And NullableContextOptions.Warnings) <> 0 Then
                result = result Or NullableContext.WarningsEnabled
            End If
            If (effective And NullableContextOptions.Annotations) <> 0 Then
                result = result Or NullableContext.AnnotationsEnabled
            End If
            If inherited Then
                result = result Or NullableContext.ContextInherited
            End If

            Return result
        End Function

        ''' <summary>
        ''' Explicit generated_code configuration (SyntaxTreeOptionsProvider) decides when present; otherwise the shared
        ''' GeneratedCodeUtilities heuristic with the VB comment-trivia predicate decides.
        ''' </summary>
        Friend Function IsGeneratedTree(compilation As VisualBasicCompilation, tree As SyntaxTree) As Boolean
            Dim perCompilation = s_generatedStatus.GetValue(compilation, Function(c) New ConcurrentDictionary(Of SyntaxTree, Boolean)())
            Dim result As Boolean
            If perCompilation.TryGetValue(tree, result) Then
                Return result
            End If

            result = ComputeIsGenerated(compilation, tree)
            Return perCompilation.GetOrAdd(tree, result)
        End Function

        Private Function ComputeIsGenerated(compilation As VisualBasicCompilation, tree As SyntaxTree) As Boolean
            Dim provider = compilation.Options.SyntaxTreeOptionsProvider
            If provider IsNot Nothing Then
                Select Case provider.IsGenerated(tree, CancellationToken.None)
                    Case GeneratedKind.MarkedGenerated
                        Return True
                    Case GeneratedKind.NotGenerated
                        Return False
                End Select
            End If

            Return s_heuristic.GetValue(tree, Function(t) New StrongBox(Of Boolean)(GeneratedCodeUtilities.IsGeneratedCode(t, VisualBasicCompilation.IsCommentTrivia, CancellationToken.None))).Value
        End Function
    End Module

End Namespace
