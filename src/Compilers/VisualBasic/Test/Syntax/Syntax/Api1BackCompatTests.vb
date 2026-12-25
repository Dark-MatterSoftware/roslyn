' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    Public Class Api1BackCompatTests

        Private Shared Sub AssertShippedUpdateMethod(nodeType As Type, parameterTypes As Type())
            Dim method = nodeType.GetMethod(
                "Update",
                Global.System.Reflection.BindingFlags.Public Or Global.System.Reflection.BindingFlags.Instance Or Global.System.Reflection.BindingFlags.DeclaredOnly,
                binder:=Nothing,
                types:=parameterTypes,
                modifiers:=Nothing)
            Assert.NotNull(method)
            Assert.Equal(nodeType, method.ReturnType)
        End Sub

        <Fact>
        Public Sub ClassStatementSyntax_ShippedUpdate_BinarySignatureAndForwarding()
            AssertShippedUpdateMethod(
                GetType(ClassStatementSyntax),
                {
                    GetType(SyntaxList(Of AttributeListSyntax)),
                    GetType(SyntaxTokenList),
                    GetType(SyntaxToken),
                    GetType(SyntaxToken),
                    GetType(TypeParameterListSyntax)
                })

            Dim vb17Tree = VisualBasicSyntaxTree.ParseText("Public Class C" & vbCrLf & "End Class", VisualBasicParseOptions.Default.WithLanguageVersion(LanguageVersion.VisualBasic17_13))
            Dim vb17Node = vb17Tree.GetRoot().DescendantNodes().OfType(Of ClassStatementSyntax)().Single()
            Assert.Same(vb17Node, vb17Node.Update(vb17Node.AttributeLists, vb17Node.Modifiers, vb17Node.ClassKeyword, vb17Node.Identifier, vb17Node.TypeParameterList))
            Dim renamed = vb17Node.Update(vb17Node.AttributeLists, vb17Node.Modifiers, vb17Node.ClassKeyword, SyntaxFactory.Identifier("D"), vb17Node.TypeParameterList)
            Assert.Equal("D", renamed.Identifier.Text)
            Assert.Null(renamed.ParameterList)

            Dim vbNextTree = VisualBasicSyntaxTree.ParseText("Public Class C(x As Integer)" & vbCrLf & "End Class", VisualBasicParseOptions.Default.WithLanguageVersion(LanguageVersion.VbNext))
            Dim vbNextNode = vbNextTree.GetRoot().DescendantNodes().OfType(Of ClassStatementSyntax)().Single()
            Assert.NotNull(vbNextNode.ParameterList)
            Dim updatedVbNext = vbNextNode.Update(vbNextNode.AttributeLists, vbNextNode.Modifiers, vbNextNode.ClassKeyword, SyntaxFactory.Identifier("E"), vbNextNode.TypeParameterList)
            Assert.Equal("E", updatedVbNext.Identifier.Text)
            Assert.NotNull(updatedVbNext.ParameterList)
            Assert.Equal("(x As Integer)", updatedVbNext.ParameterList.ToFullString().Trim())
        End Sub

        <Fact>
        Public Sub StructureStatementSyntax_ShippedUpdate_BinarySignatureAndForwarding()
            AssertShippedUpdateMethod(
                GetType(StructureStatementSyntax),
                {
                    GetType(SyntaxList(Of AttributeListSyntax)),
                    GetType(SyntaxTokenList),
                    GetType(SyntaxToken),
                    GetType(SyntaxToken),
                    GetType(TypeParameterListSyntax)
                })

            Dim vb17Tree = VisualBasicSyntaxTree.ParseText("Public Structure S" & vbCrLf & "End Structure", VisualBasicParseOptions.Default.WithLanguageVersion(LanguageVersion.VisualBasic17_13))
            Dim vb17Node = vb17Tree.GetRoot().DescendantNodes().OfType(Of StructureStatementSyntax)().Single()
            Assert.Same(vb17Node, vb17Node.Update(vb17Node.AttributeLists, vb17Node.Modifiers, vb17Node.StructureKeyword, vb17Node.Identifier, vb17Node.TypeParameterList))

            Dim vbNextTree = VisualBasicSyntaxTree.ParseText("Public Structure S(x As Integer)" & vbCrLf & "End Structure", VisualBasicParseOptions.Default.WithLanguageVersion(LanguageVersion.VbNext))
            Dim vbNextNode = vbNextTree.GetRoot().DescendantNodes().OfType(Of StructureStatementSyntax)().Single()
            Assert.NotNull(vbNextNode.ParameterList)
            Dim updated = vbNextNode.Update(vbNextNode.AttributeLists, vbNextNode.Modifiers, vbNextNode.StructureKeyword, SyntaxFactory.Identifier("S2"), vbNextNode.TypeParameterList)
            Assert.Equal("S2", updated.Identifier.Text)
            Assert.NotNull(updated.ParameterList)
        End Sub

        <Fact>
        Public Sub ModuleStatementSyntax_ShippedUpdate_BinarySignatureAndForwarding()
            AssertShippedUpdateMethod(
                GetType(ModuleStatementSyntax),
                {
                    GetType(SyntaxList(Of AttributeListSyntax)),
                    GetType(SyntaxTokenList),
                    GetType(SyntaxToken),
                    GetType(SyntaxToken),
                    GetType(TypeParameterListSyntax)
                })

            Dim vb17Tree = VisualBasicSyntaxTree.ParseText("Public Module M" & vbCrLf & "End Module", VisualBasicParseOptions.Default.WithLanguageVersion(LanguageVersion.VisualBasic17_13))
            Dim vb17Node = vb17Tree.GetRoot().DescendantNodes().OfType(Of ModuleStatementSyntax)().Single()
            Assert.Same(vb17Node, vb17Node.Update(vb17Node.AttributeLists, vb17Node.Modifiers, vb17Node.ModuleKeyword, vb17Node.Identifier, vb17Node.TypeParameterList))
            Dim updated = vb17Node.Update(vb17Node.AttributeLists, vb17Node.Modifiers, vb17Node.ModuleKeyword, SyntaxFactory.Identifier("M2"), vb17Node.TypeParameterList)
            Assert.Equal("M2", updated.Identifier.Text)
            Assert.Null(updated.ParameterList)
        End Sub

        <Fact>
        Public Sub InterfaceStatementSyntax_ShippedUpdate_BinarySignatureAndForwarding()
            AssertShippedUpdateMethod(
                GetType(InterfaceStatementSyntax),
                {
                    GetType(SyntaxList(Of AttributeListSyntax)),
                    GetType(SyntaxTokenList),
                    GetType(SyntaxToken),
                    GetType(SyntaxToken),
                    GetType(TypeParameterListSyntax)
                })

            Dim vb17Tree = VisualBasicSyntaxTree.ParseText("Public Interface I" & vbCrLf & "End Interface", VisualBasicParseOptions.Default.WithLanguageVersion(LanguageVersion.VisualBasic17_13))
            Dim vb17Node = vb17Tree.GetRoot().DescendantNodes().OfType(Of InterfaceStatementSyntax)().Single()
            Assert.Same(vb17Node, vb17Node.Update(vb17Node.AttributeLists, vb17Node.Modifiers, vb17Node.InterfaceKeyword, vb17Node.Identifier, vb17Node.TypeParameterList))
            Dim updated = vb17Node.Update(vb17Node.AttributeLists, vb17Node.Modifiers, vb17Node.InterfaceKeyword, SyntaxFactory.Identifier("I2"), vb17Node.TypeParameterList)
            Assert.Equal("I2", updated.Identifier.Text)
            Assert.Null(updated.ParameterList)
        End Sub

        <Fact>
        Public Sub InheritsStatementSyntax_ShippedUpdate_BinarySignatureAndForwarding()
            AssertShippedUpdateMethod(
                GetType(InheritsStatementSyntax),
                {
                    GetType(SyntaxToken),
                    GetType(SeparatedSyntaxList(Of TypeSyntax))
                })

            Dim vb17Tree = VisualBasicSyntaxTree.ParseText("Class C" & vbCrLf & "Inherits B" & vbCrLf & "End Class", VisualBasicParseOptions.Default.WithLanguageVersion(LanguageVersion.VisualBasic17_13))
            Dim vb17Node = vb17Tree.GetRoot().DescendantNodes().OfType(Of InheritsStatementSyntax)().Single()
            Assert.Same(vb17Node, vb17Node.Update(vb17Node.InheritsKeyword, vb17Node.Types))
            Assert.Null(vb17Node.ArgumentList)

            Dim vbNextTree = VisualBasicSyntaxTree.ParseText("Class C(x As Integer)" & vbCrLf & "Inherits B(x)" & vbCrLf & "End Class", VisualBasicParseOptions.Default.WithLanguageVersion(LanguageVersion.VbNext))
            Dim vbNextNode = vbNextTree.GetRoot().DescendantNodes().OfType(Of InheritsStatementSyntax)().Single()
            Assert.NotNull(vbNextNode.ArgumentList)
            Dim updated = vbNextNode.Update(vbNextNode.InheritsKeyword, SyntaxFactory.SingletonSeparatedList(Of TypeSyntax)(SyntaxFactory.IdentifierName("B2")))
            Assert.Equal("B2", updated.Types.Single().ToString())
            Assert.NotNull(updated.ArgumentList)
        End Sub

        <Fact>
        Public Sub UsingStatementSyntax_ShippedUpdate_BinarySignatureAndForwarding()
            AssertShippedUpdateMethod(
                GetType(UsingStatementSyntax),
                {
                    GetType(SyntaxToken),
                    GetType(ExpressionSyntax),
                    GetType(SeparatedSyntaxList(Of VariableDeclaratorSyntax))
                })

            Dim vb17Tree = VisualBasicSyntaxTree.ParseText("Class C" & vbCrLf & "Sub M()" & vbCrLf & "Using x" & vbCrLf & "End Using" & vbCrLf & "End Sub" & vbCrLf & "End Class", VisualBasicParseOptions.Default.WithLanguageVersion(LanguageVersion.VisualBasic17_13))
            Dim vb17Node = vb17Tree.GetRoot().DescendantNodes().OfType(Of UsingStatementSyntax)().Single()
            Assert.Same(vb17Node, vb17Node.Update(vb17Node.UsingKeyword, vb17Node.Expression, vb17Node.Variables))

            Dim vbNextTree = VisualBasicSyntaxTree.ParseText("Class C" & vbCrLf & "Async Sub M()" & vbCrLf & "Async Using x" & vbCrLf & "End Using" & vbCrLf & "End Sub" & vbCrLf & "End Class", VisualBasicParseOptions.Default.WithLanguageVersion(LanguageVersion.VbNext))
            Dim vbNextNode = vbNextTree.GetRoot().DescendantNodes().OfType(Of UsingStatementSyntax)().Single()
            Assert.Equal(SyntaxKind.AsyncKeyword, vbNextNode.AsyncKeyword.Kind())
            Dim updated = vbNextNode.Update(vbNextNode.UsingKeyword, SyntaxFactory.IdentifierName("y"), vbNextNode.Variables)
            Assert.Equal(SyntaxKind.AsyncKeyword, updated.AsyncKeyword.Kind())
            Assert.Equal("y", updated.Expression.ToString())
        End Sub

        <Fact>
        Public Sub WithStatementSyntax_ShippedUpdate_BinarySignatureAndForwarding()
            AssertShippedUpdateMethod(
                GetType(WithStatementSyntax),
                {
                    GetType(SyntaxToken),
                    GetType(ExpressionSyntax)
                })

            Dim vb17Tree = VisualBasicSyntaxTree.ParseText("Class C" & vbCrLf & "Sub M()" & vbCrLf & "With x" & vbCrLf & "End With" & vbCrLf & "End Sub" & vbCrLf & "End Class", VisualBasicParseOptions.Default.WithLanguageVersion(LanguageVersion.VisualBasic17_13))
            Dim vb17Node = vb17Tree.GetRoot().DescendantNodes().OfType(Of WithStatementSyntax)().Single()
            Assert.Same(vb17Node, vb17Node.Update(vb17Node.WithKeyword, vb17Node.Expression))

            Dim vbNextTree = VisualBasicSyntaxTree.ParseText("Class C" & vbCrLf & "Sub M()" & vbCrLf & "With Dim a = x" & vbCrLf & "End With" & vbCrLf & "End Sub" & vbCrLf & "End Class", VisualBasicParseOptions.Default.WithLanguageVersion(LanguageVersion.VbNext))
            Dim vbNextNode = vbNextTree.GetRoot().DescendantNodes().OfType(Of WithStatementSyntax)().Single()
            Assert.Equal(SyntaxKind.DimKeyword, vbNextNode.DimKeyword.Kind())
            Dim updated = vbNextNode.Update(vbNextNode.WithKeyword, SyntaxFactory.IdentifierName("y"))
            Assert.Equal(SyntaxKind.DimKeyword, updated.DimKeyword.Kind())
            Assert.Equal("a", updated.Identifier.Identifier.Text)
            Assert.Equal("y", updated.Expression.ToString())
        End Sub

        <Fact>
        Public Sub ForEachStatementSyntax_ShippedUpdate_BinarySignatureAndForwarding()
            AssertShippedUpdateMethod(
                GetType(ForEachStatementSyntax),
                {
                    GetType(SyntaxToken),
                    GetType(SyntaxToken),
                    GetType(VisualBasicSyntaxNode),
                    GetType(SyntaxToken),
                    GetType(ExpressionSyntax)
                })

            Dim vb17Tree = VisualBasicSyntaxTree.ParseText("Class C" & vbCrLf & "Sub M()" & vbCrLf & "For Each x In xs" & vbCrLf & "Next" & vbCrLf & "End Sub" & vbCrLf & "End Class", VisualBasicParseOptions.Default.WithLanguageVersion(LanguageVersion.VisualBasic17_13))
            Dim vb17Node = vb17Tree.GetRoot().DescendantNodes().OfType(Of ForEachStatementSyntax)().Single()
            Assert.Same(vb17Node, vb17Node.Update(vb17Node.ForKeyword, vb17Node.EachKeyword, vb17Node.ControlVariable, vb17Node.InKeyword, vb17Node.Expression))

            Dim vbNextTree = VisualBasicSyntaxTree.ParseText("Class C" & vbCrLf & "Sub M()" & vbCrLf & "For Each x With i In xs" & vbCrLf & "Next" & vbCrLf & "End Sub" & vbCrLf & "End Class", VisualBasicParseOptions.Default.WithLanguageVersion(LanguageVersion.VbNext))
            Dim vbNextNode = vbNextTree.GetRoot().DescendantNodes().OfType(Of ForEachStatementSyntax)().Single()
            Assert.Equal(SyntaxKind.WithKeyword, vbNextNode.WithKeyword.Kind())
            Assert.Equal("i", vbNextNode.Index.Text)
            Dim updated = vbNextNode.Update(vbNextNode.ForKeyword, vbNextNode.EachKeyword, vbNextNode.ControlVariable, vbNextNode.InKeyword, SyntaxFactory.IdentifierName("ys"))
            Assert.Equal(SyntaxKind.WithKeyword, updated.WithKeyword.Kind())
            Assert.Equal("i", updated.Index.Text)
            Assert.Equal("ys", updated.Expression.ToString())
        End Sub

        <Fact>
        Public Sub NullableContextOptions_DefaultAndRoundTrip()
            Dim defaultOptions = New VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
            Assert.Equal(NullableContextOptions.Disable, defaultOptions.NullableContext)

            Dim enabled = defaultOptions.WithNullableContext(NullableContextOptions.Enable)
            Assert.Equal(NullableContextOptions.Enable, enabled.NullableContext)
            Assert.Same(enabled, enabled.WithNullableContext(NullableContextOptions.Enable))

            Dim warningsOnly = enabled.WithNullableContext(NullableContextOptions.Warnings)
            Assert.Equal(NullableContextOptions.Warnings, warningsOnly.NullableContext)
        End Sub

        <Fact>
        Public Sub SyntaxFacts_VbNextGeneratedHelpers()
            Assert.True(SyntaxFacts.IsRelationalPatternExpressionOperatorToken(SyntaxKind.LessThanToken))
            Assert.False(SyntaxFacts.IsRelationalPatternExpressionOperatorToken(SyntaxKind.PlusToken))

            Assert.True(SyntaxFacts.IsPropertyCaseClauseOperatorToken(SyntaxKind.EqualsToken))
            Assert.False(SyntaxFacts.IsPropertyCaseClauseOperatorToken(SyntaxKind.PlusToken))

            Assert.True(SyntaxFacts.IsForStatementForKeyword(SyntaxKind.ForKeyword))
            Assert.True(SyntaxFacts.IsForStatementForKeyword(SyntaxKind.AwaitKeyword))
            Assert.False(SyntaxFacts.IsForStatementForKeyword(SyntaxKind.IfKeyword))

            Assert.True(SyntaxFacts.IsForEachStatementForKeyword(SyntaxKind.ForKeyword))
            Assert.True(SyntaxFacts.IsForEachStatementForKeyword(SyntaxKind.AwaitKeyword))
            Assert.False(SyntaxFacts.IsForEachStatementForKeyword(SyntaxKind.IfKeyword))

            Assert.True(SyntaxFacts.IsTypeOfListExpression(SyntaxKind.TypeOfIsListExpression))
            Assert.True(SyntaxFacts.IsTypeOfListExpression(SyntaxKind.TypeOfIsNotListExpression))
            Assert.False(SyntaxFacts.IsTypeOfListExpression(SyntaxKind.AddExpression))

            Assert.True(SyntaxFacts.IsTypeOfListExpressionOperatorToken(SyntaxKind.IsKeyword))
            Assert.True(SyntaxFacts.IsTypeOfListExpressionOperatorToken(SyntaxKind.IsNotKeyword))
            Assert.False(SyntaxFacts.IsTypeOfListExpressionOperatorToken(SyntaxKind.EqualsToken))
        End Sub

        <Fact>
        Public Sub TypeCaseClause_CurrentUnshippedFactories()
            Dim clause1 = SyntaxFactory.TypeCaseClause(SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.StringKeyword)))
            Assert.NotNull(clause1)
            Assert.Equal(SyntaxKind.TypeCaseClause, clause1.Kind())

            Dim clause2 = SyntaxFactory.TypeCaseClause(
                SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.StringKeyword)),
                Nothing,
                SyntaxFactory.Identifier("s"),
                Nothing)
            Assert.Equal("s", clause2.Identifier.Text)
        End Sub

    End Class

End Namespace
