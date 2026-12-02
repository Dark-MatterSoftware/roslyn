// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

#nullable enable

using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis.VisualBasic;
using Roslyn.Test.Utilities;
using Xunit;

namespace Microsoft.CodeAnalysis.UnitTests;

/// <summary>
/// IDE-2O.1: a VB.Next identity use of a generic definition, such as Box(Of T?) inside Box(Of T), is its own construction.
/// Its symbol key resolves to a symbol equal to the original, in the same and in a separate compilation.
/// </summary>
public sealed class VisualBasicNullableIdentitySymbolKeyTests : TestBase
{
    private const string Source = """
        Public Class Box(Of T As Class)
            Public Function Self() As Box(Of T?)
                Return Me
            End Function
            Public Function Plain() As Box(Of T)
                Return Me
            End Function
            Public Sub Take(value As Box(Of T?))
            End Sub
            Public Class Inner(Of U As Class)
                Public Function Own() As Inner(Of U?)
                    Return Nothing
                End Function
                Public Function Both() As Box(Of T?).Inner(Of U?)
                    Return Nothing
                End Function
            End Class
        End Class
        """;

    private static Compilation Compile()
        => VisualBasicCompilation.Create(
            "Test",
            [VisualBasicSyntaxTree.ParseText(Source, new VisualBasicParseOptions(LanguageVersion.VbNext))],
            [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            new VisualBasicCompilationOptions(OutputKind.DynamicallyLinkedLibrary).WithNullableContext(NullableContextOptions.Enable));

    [Fact]
    public void IdentityUses_RoundTripThroughSymbolKey()
    {
        var compilation = Compile();
        var other = Compile();
        Assert.Empty(compilation.GetDiagnostics().Where(d => d.Severity == DiagnosticSeverity.Error));

        var box = compilation.GetTypeByMetadataName("Box`1")!;
        var inner = compilation.GetTypeByMetadataName("Box`1+Inner`1")!;
        var types = new[]
        {
            ((IMethodSymbol)box.GetMembers("Self").Single()).ReturnType,
            ((IMethodSymbol)box.GetMembers("Plain").Single()).ReturnType,
            ((IMethodSymbol)box.GetMembers("Take").Single()).Parameters.Single().Type,
            ((IMethodSymbol)inner.GetMembers("Own").Single()).ReturnType,
            ((IMethodSymbol)inner.GetMembers("Both").Single()).ReturnType,
        };

        foreach (var type in types)
        {
            Assert.False(ReferenceEquals(type, type.OriginalDefinition));
            Assert.True(SymbolEqualityComparer.Default.Equals(type, type.OriginalDefinition));

            var key = SymbolKey.Create(type, CancellationToken.None);
            var same = key.Resolve(compilation, ignoreAssemblyKey: false, CancellationToken.None).GetAnySymbol();
            Assert.True(SymbolEqualityComparer.Default.Equals(type, same));
            Assert.True(SymbolEqualityComparer.Default.Equals(type.OriginalDefinition, same));

            var separate = SymbolKey.Create(type, CancellationToken.None).Resolve(other, ignoreAssemblyKey: false, CancellationToken.None).GetAnySymbol();
            Assert.NotNull(separate);
            Assert.Equal(type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat), ((ITypeSymbol)separate!).ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat));
        }

        foreach (var member in new[] { box.GetMembers("Self").Single(), box.GetMembers("Take").Single(), inner.GetMembers("Both").Single() })
        {
            var resolved = SymbolKey.Create(member, CancellationToken.None).Resolve(other, ignoreAssemblyKey: false, CancellationToken.None).GetAnySymbol();
            Assert.NotNull(resolved);
            Assert.Equal(member.ToDisplayString(), resolved!.ToDisplayString());
        }
    }
}
