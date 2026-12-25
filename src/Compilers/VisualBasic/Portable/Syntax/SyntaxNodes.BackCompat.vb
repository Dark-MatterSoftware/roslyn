' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Namespace Microsoft.CodeAnalysis.VisualBasic.Syntax

    Partial Public Class InheritsStatementSyntax

        Public Function Update(inheritsKeyword As SyntaxToken, types As SeparatedSyntaxList(Of TypeSyntax)) As InheritsStatementSyntax
            Return Update(inheritsKeyword, types, Me.ArgumentList)
        End Function

    End Class

    Partial Public Class UsingStatementSyntax

        Public Function Update(usingKeyword As SyntaxToken, expression As ExpressionSyntax, variables As SeparatedSyntaxList(Of VariableDeclaratorSyntax)) As UsingStatementSyntax
            Return Update(Me.AsyncKeyword, usingKeyword, expression, variables)
        End Function

    End Class

    Partial Public Class WithStatementSyntax

        Public Function Update(withKeyword As SyntaxToken, expression As ExpressionSyntax) As WithStatementSyntax
            Return Update(withKeyword, Me.DimKeyword, Me.Identifier, Me.AsClause, Me.EqualsToken, expression)
        End Function

    End Class

    Partial Public Class ForEachStatementSyntax

        Public Function Update(forKeyword As SyntaxToken, eachKeyword As SyntaxToken, controlVariable As VisualBasicSyntaxNode, inKeyword As SyntaxToken, expression As ExpressionSyntax) As ForEachStatementSyntax
            Return Update(forKeyword, eachKeyword, Me.ByRefKeyword, controlVariable, Me.WithKeyword, Me.Index, inKeyword, expression)
        End Function

    End Class

End Namespace
