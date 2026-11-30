' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis.Operations
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Microsoft.CodeAnalysis.VisualBasic.Syntax
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests.Emit

    Public Class GenericExtensionBlockTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)

        Private Function CSharpLibrary() As MetadataReference
            Return CreateCSharpCompilation("
using System.Collections.Generic;

namespace Gen
{
    public static class ListExtensions
    {
        extension<T>(List<T> list)
        {
            public T Tail => list[list.Count - 1];
            public static List<T> Empty() => new List<T>();
            public static string Kind => typeof(T).Name;
        }

        extension<T>(IEnumerable<T> items)
        {
            public int Size { get { var n = 0; foreach (var item in items) n++; return n; } }
        }

        extension<T>(T value) where T : struct
        {
            public T Self => value;
        }
    }
}
", parseOptions:=CSharp.CSharpParseOptions.Default.WithLanguageVersion(CSharp.LanguageVersion.Preview),
   referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net90)).EmitToImageReference()
        End Function

        <ConditionalFact(GetType(CoreClrOnly))>
        Public Sub ReadsGenericExtensionBlocks()
            Dim compilation = CreateCompilation("
Imports System
Imports System.Collections.Generic
Imports Gen

Module Program
    Sub Main()
        Dim numbers As New List(Of Integer) From {1, 2, 3}
        Dim empty = List(Of Integer).Empty()
        Console.Write(numbers.Tail & "" "" & empty.Count & "" "" & List(Of String).Kind & "" "" & numbers.Size)
        Console.Write("" "" & (New Integer() {4, 5}).Size & "" "" & (7).Self)
    End Sub
End Module
", targetFramework:=TargetFramework.Net90, references:={CSharpLibrary()}, options:=TestOptions.ReleaseExe.WithOptionStrict(OptionStrict.On).WithOptionInfer(True), parseOptions:=VbNext)

            CompileAndVerify(compilation, expectedOutput:="3 0 String 3 2 7", verify:=Verification.Skipped).VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub GenericExtensionBlockErrors()
            Dim compilation = CreateCompilation("
Imports Gen

Module Program
    Function Use() As String
        Return ""text"".Self
    End Function
End Module
", targetFramework:=TargetFramework.Net90, references:={CSharpLibrary()}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)

            compilation.AssertTheseDiagnostics(
<expected>
BC30456: 'Self' is not a member of 'String'.
        Return "text".Self
               ~~~~~~~~~~~
</expected>)
        End Sub

        <ConditionalFact(GetType(CoreClrOnly))>
        Public Sub ConsumesGenericMembersOfGenericExtensionBlocks()
            Dim compilation = CreateCompilation("
Imports System
Imports System.Collections.Generic
Imports Gen

Module Program
    Sub Main()
        Dim numbers As New List(Of Integer) From {1, 2}
        Dim wrapped = numbers.Wrap(""a"")
        Dim paired = numbers.Pair(""b"")
        Dim picked = List(Of Integer).Pick(""c"")
        Dim explicitPick = List(Of Integer).Pick(Of String)(""d"")
        Dim combined = List(Of Integer).Combine(""e"")
        Dim kind = List(Of Integer).Kind
        Dim left As New Box(Of Integer) With {.Value = 1}
        Dim right As New Box(Of Integer) With {.Value = 2}
        Dim sum = left + right
        Console.Write(wrapped & "","" & paired.Key & "","" & paired.Value & "","" & picked & "","" & explicitPick & "","" & combined.Value & "","" & kind & "","" & sum.Value)
    End Sub
End Module
", targetFramework:=TargetFramework.Net90, references:={GenericMemberLibrary()}, options:=TestOptions.ReleaseExe.WithOptionStrict(OptionStrict.On).WithOptionInfer(True), parseOptions:=VbNext)

            Dim verifier = CompileAndVerify(compilation, expectedOutput:="a,1,b,c,d,e,Int32,2", verify:=Verification.Skipped)
            Dim tree = compilation.SyntaxTrees.Single()
            Dim model = compilation.GetSemanticModel(tree)
            Dim explicitCall = tree.GetRoot().DescendantNodes().OfType(Of InvocationExpressionSyntax)().Single(Function(node) node.ToString().Contains("Pick(Of String)"))
            Dim symbol = DirectCast(model.GetSymbolInfo(explicitCall).Symbol, IMethodSymbol)
            Assert.Equal("Pick", symbol.Name)
            Assert.Equal(SpecialType.System_Int32, symbol.TypeArguments(0).SpecialType)
            Assert.Equal("String", symbol.TypeArguments(1).Name)
            Assert.Equal(SpecialType.System_String, symbol.ReturnType.SpecialType)
            Assert.Equal(2, symbol.OriginalDefinition.TypeParameters.Length)
            Assert.Null(symbol.ReducedFrom)
            Dim operation = model.GetOperation(explicitCall)
            Assert.Equal(OperationKind.Invocation, operation.Kind)
            Assert.Same(symbol, DirectCast(operation, IInvocationOperation).TargetMethod)
            verifier.VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub GenericExtensionMemberConstraintIsEnforced()
            Dim compilation = CreateCompilation("
Imports System.Collections.Generic
Imports Gen

Module Program
    Function Use(value As Integer) As Integer
        Return List(Of Integer).ClassOnly(value)
    End Function
End Module
", targetFramework:=TargetFramework.Net90, references:={GenericMemberLibrary()}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)

            compilation.AssertTheseDiagnostics(
<expected>
BC32106: Type argument 'Integer' does not satisfy the 'Class' constraint for type parameter 'U'.
        Return List(Of Integer).ClassOnly(value)
                                ~~~~~~~~~
</expected>)
        End Sub

        <Fact>
        Public Sub GenericExtensionMembersNeedVbNext()
            Dim compilation = CreateCompilation("
Imports System.Collections.Generic
Imports Gen

Module Program
    Function Use() As String
        Return List(Of Integer).Pick(""c"")
    End Function
End Module
", targetFramework:=TargetFramework.Net90, references:={GenericMemberLibrary()}, options:=TestOptions.ReleaseDll, parseOptions:=TestOptions.Regular17_13)

            compilation.AssertTheseDiagnostics(
<expected>
BC30456: 'Pick' is not a member of 'List(Of Integer)'.
        Return List(Of Integer).Pick("c")
               ~~~~~~~~~~~~~~~~~~~~~
</expected>)
        End Sub

        Private Function GenericMemberLibrary() As MetadataReference
            Return CreateCSharpCompilation("
using System.Collections.Generic;

namespace Gen
{
    public struct Box<T> { public T Value; }

    public static class ListMembers
    {
        extension<T>(List<T> list)
        {
            public U Wrap<U>(U value) => value;
            public KeyValuePair<T, U> Pair<U>(U value) => new(list[0], value);
            public static U Pick<U>(U value) => value;
            public static KeyValuePair<T, U> Combine<U>(U value) => new(default, value);
            public static U ClassOnly<U>(U value) where U : class => value;
            public static string Kind => typeof(T).Name;
        }

        extension<T>(Box<T> box)
        {
            public static Box<T> operator +(Box<T> left, Box<T> right) => right;
        }
    }
}
", parseOptions:=CSharp.CSharpParseOptions.Default.WithLanguageVersion(CSharp.LanguageVersion.Preview),
   referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net90)).EmitToImageReference()
        End Function

        <Fact>
        Public Sub GenericExtensionBlocksNeedVbNext()
            Dim compilation = CreateCompilation("
Imports System.Collections.Generic
Imports Gen

Module Program
    Function Use(numbers As List(Of Integer)) As Integer
        Return numbers.Tail
    End Function
End Module
", targetFramework:=TargetFramework.Net90, references:={CSharpLibrary()}, options:=TestOptions.ReleaseDll, parseOptions:=TestOptions.Regular17_13)

            compilation.AssertTheseDiagnostics(
<expected>
BC30456: 'Tail' is not a member of 'List(Of Integer)'.
        Return numbers.Tail
               ~~~~~~~~~~~~
</expected>)
        End Sub

        <ConditionalFact(GetType(CoreClrOnly))>
        Public Sub ConsumesConstructedGenericExtensionProperties()
            Dim csharp = GenericPropertyLibrary()
            Assert.Empty(csharp.GetDiagnostics().Where(Function(diagnostic) diagnostic.Severity = DiagnosticSeverity.Error))
            Dim source = "
Imports System
Imports System.Collections.Generic
Imports Gen

Module Program
    Sub Main()
        Dim box As New Box(Of Integer)(5)
        Dim words As New Box(Of String)(""hi"")
        Dim pair As New Pair(Of String, Object)(""L"", ""R"")
        Dim nested As New Box(Of List(Of Integer))(New List(Of Integer) From {1, 2, 3})
        Dim derived As New IntBox(9)
        Dim dog As New Dog(""rex"")
        Dim note As New Note(""tag"")
        Dim named As New NamedBox(Of Integer)(6)
        words.Label = ""set""
        Console.Write(box.Value & "" "" & box.Items(0) & "" "" & box.Copies(0) & "" "" & words.Title & "" "" & words.Label)
        words.Sink = ""sink""
        Console.Write("" "" & Extensions.LastSink)
        Console.Write("" "" & pair.Left & "" "")
        Console.Write(pair.Right)
        Console.Write("" "")
        Console.Write(pair.AsBase)
        Console.Write("" "" & nested.NestedCount & "" "" & derived.Value & "" "" & dog.Species & "" "" & dog.Ref.Name)
        Console.Write("" "" & note.Mark & "" "" & (4).Copy & "" "" & (New List(Of Integer) From {8}).Counted)
        Console.Write("" "" & (New List(Of Integer)()).Fresh.Count & "" "" & named.Value & "" "" & box.Echo())
    End Sub
End Module
"
            Dim compilation = CreateCompilation(source, targetFramework:=TargetFramework.Net90, references:={csharp.EmitToImageReference()}, options:=TestOptions.ReleaseExe.WithOptionStrict(OptionStrict.On).WithOptionInfer(True).WithNullableContext(NullableContextOptions.Enable), parseOptions:=VbNext)
            Dim model = compilation.GetSemanticModel(compilation.SyntaxTrees.Single())
            Dim title = model.GetSymbolInfo(compilation.SyntaxTrees.Single().GetRoot().DescendantNodes().Single(Function(node) node.ToString() = "words.Title")).Symbol
            Assert.Equal(NullableAnnotation.Annotated, DirectCast(title, IPropertySymbol).NullableAnnotation)
            Dim metadataOnly = CreateCompilation("
Imports Gen
Module Program
    Function Use(box As Box(Of Integer)) As Integer
        Return box.Value
    End Function
End Module
", targetFramework:=TargetFramework.Net90, references:={MetadataReference.CreateFromImage(csharp.EmitToArray(options:=New Microsoft.CodeAnalysis.Emit.EmitOptions(metadataOnly:=True)))}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            metadataOnly.AssertNoDiagnostics()
            CompileAndVerify(compilation, expectedOutput:="5 5 5 hi set sink L R L 3 9 Dog rex tag 4 1 0 0 5", verify:=Verification.Skipped).VerifyDiagnostics()
        End Sub

        <Fact>
        Public Sub GenericExtensionPropertyConstraintsRejectInapplicableReceivers()
            Dim csharp = GenericPropertyLibrary()
            Dim compilation = CreateCompilation("
Imports Gen

Module Program
    Function ClassConstraint() As String
        Return (1).Ref
    End Function
    Function StructConstraint() As Dog
        Return New Dog(""rex"").Copy
    End Function
    Function NewConstraint() As Box(Of Integer)
        Return New Box(Of Integer)(1).Fresh
    End Function
    Function InterfaceConstraint() As String
        Return ""text"".Mark
    End Function
    Function BaseConstraint() As String
        Return ""text"".Species
    End Function
    Function RelationConstraint() As String
        Return New Pair(Of Object, String)(New Object(), ""x"").AsBase
    End Function
End Module
", targetFramework:=TargetFramework.Net90, references:={csharp.EmitToImageReference()}, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)
            Dim messages = compilation.GetDiagnostics().Select(Function(diagnostic) diagnostic.GetMessage())
            Assert.Contains(messages, Function(message) message.Contains("'Ref' is not a member of 'Integer'"))
            Assert.Contains(messages, Function(message) message.Contains("'Copy' is not a member of 'Dog'"))
            Assert.Contains(messages, Function(message) message.Contains("'Fresh' is not a member of 'Box(Of Integer)'"))
            Assert.Contains(messages, Function(message) message.Contains("'Mark' is not a member of 'String'"))
            Assert.Contains(messages, Function(message) message.Contains("'Species' is not a member of 'String'"))
            Assert.Contains(messages, Function(message) message.Contains("'AsBase' is not a member of 'Pair(Of Object, String)'"))
        End Sub

        Private Function GenericPropertyLibrary() As CSharp.CSharpCompilation
            Return CreateCSharpCompilation("
#nullable enable
using System.Collections.Generic;

namespace Gen
{
    public class Box<T>
    {
        public T Item { get; }
        public Box(T item) => Item = item;
    }

    public sealed class IntBox : Box<int>
    {
        public IntBox(int item) : base(item) { }
    }

    public sealed class NamedBox<T> : Box<T>
    {
        public T Value { get; }
        public NamedBox(T item) : base(item) { Value = default!; }
    }

    public sealed class Pair<T, U>
    {
        public T First { get; }
        public U Second { get; }
        public Pair(T first, U second) { First = first; Second = second; }
    }

    public class Animal
    {
        public string Name { get; }
        public Animal(string name) => Name = name;
    }

    public sealed class Dog : Animal
    {
        public Dog(string name) : base(name) { }
    }

    public interface ITagged
    {
        string Tag { get; }
    }

    public sealed class Note : ITagged
    {
        public string Tag { get; }
        public Note(string tag) => Tag = tag;
    }

    public static class Extensions
    {
        public static string LastSink { get; set; } = """";

        extension<T>(Box<T> box)
        {
            public T Value => box.Item;
            public List<T> Items => new() { box.Item };
            public T[] Copies => new[] { box.Item };
            public string? Title => box.Item == null ? null : box.Item.ToString();
            public string Label { get => LastSink; set { LastSink = value; } }
            public string Sink { set { LastSink = value; } }
        }

        extension<T, U>(Pair<T, U> pair)
        {
            public T Left => pair.First;
            public U Right => pair.Second;
        }

        extension<T, U>(Pair<T, U> pair) where T : U
        {
            public U AsBase => pair.First;
        }

        extension<T>(Box<List<T>> box)
        {
            public int NestedCount => box.Item.Count;
        }

        extension<T>(T value) where T : class
        {
            public T Ref => value;
        }

        extension<T>(T value) where T : struct
        {
            public T Copy => value;
        }

        extension<T>(T value) where T : new()
        {
            public T Fresh => new T();
        }

        extension<T>(T value) where T : ITagged
        {
            public string Mark => value.Tag;
        }

        extension<T>(T value) where T : Animal
        {
            public string Species => value.GetType().Name;
        }

        extension<T>(IEnumerable<T> items)
        {
            public int Counted { get { var n = 0; foreach (var item in items) n++; return n; } }
        }
    }

    public static class Methods
    {
        public static T Echo<T>(this Box<T> box) => box.Item;
    }
}
", parseOptions:=CSharp.CSharpParseOptions.Default.WithLanguageVersion(CSharp.LanguageVersion.Preview),
   compilationOptions:=New CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary).WithNullableContextOptions(NullableContextOptions.Enable),
   referencedAssemblies:=TargetFrameworkUtil.GetReferences(TargetFramework.Net90))
        End Function
    End Class
End Namespace
