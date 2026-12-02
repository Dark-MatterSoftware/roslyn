' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Linq
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-2M.1: the per-thread record of method bodies in progress is emptied when analysis ends, whether it ends
    ''' normally or through a semantic-model query.
    ''' </summary>
    Public Class NullableAnalysisTrackingTests
        Inherits BasicTestBase

        <Fact>
        Public Sub CompilationDiagnostics_LeaveNoBodyInProgress()
            For Each concurrentBuild In {False, True}
                Dim compilation = NullableConcurrentAnalysisTests.Compile(NullableConcurrentAnalysisTests.CrossTypeCycles, Nothing, concurrentBuild)
                compilation.GetDiagnostics()
                Assert.Equal(0, NullableFlowAnalysis.ThreadsWithBodiesInProgressForTesting(compilation))
            Next
        End Sub

        <Fact>
        Public Sub SemanticModelQueries_LeaveNoBodyInProgress()
            Dim compilation = NullableConcurrentAnalysisTests.Compile(NullableConcurrentAnalysisTests.CrossTypeCycles, Nothing, concurrent:=True)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            For Each statement In tree.GetRoot().DescendantNodes().OfType(Of ReturnStatementSyntax)()
                model.GetTypeInfo(statement.Expression)
                Assert.Equal(0, NullableFlowAnalysis.ThreadsWithBodiesInProgressForTesting(compilation))
            Next

            model.GetDiagnostics()
            Assert.Equal(0, NullableFlowAnalysis.ThreadsWithBodiesInProgressForTesting(compilation))
        End Sub

    End Class

End Namespace
