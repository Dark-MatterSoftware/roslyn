' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports Microsoft.CodeAnalysis.CodeRefactorings
Imports Microsoft.CodeAnalysis.CodeRefactorings.ExtractMethod
Imports Microsoft.CodeAnalysis.Editor.UnitTests.CodeActions

Namespace Microsoft.CodeAnalysis.Editor.VisualBasic.UnitTests.CodeRefactorings.ExtractMethod
    ''' <summary>
    ''' Extract method on the Vb.Next forms.
    ''' </summary>
    <Trait(Traits.Feature, Traits.Features.CodeActionsExtractMethod)>
    Public NotInheritable Class VbNextExtractMethodTests
        Inherits AbstractVisualBasicCodeActionTest_NoEditor

        Protected Overrides Function CreateCodeRefactoringProvider(workspace As TestWorkspace, parameters As TestParameters) As CodeRefactoringProvider
            Return New ExtractMethodCodeRefactoringProvider()
        End Function

        Private Shared Function InVbNext(code As String) As String
            Return "<Workspace><Project Language=""Visual Basic"" CommonReferencesNet9=""true"" LanguageVersion=""vbnext""><Document><![CDATA[" & code & "]]></Document></Project></Workspace>"
        End Function

        <Fact>
        Public Async Function TestInInterfaceMember() As Task
            Await TestInRegularAndScriptAsync(InVbNext(
"Interface IGreeter
    Function Greet(name As String) As String
        Return [|""hello "" & name|]
    End Function
End Interface"),
"Interface IGreeter
    Function Greet(name As String) As String
        Return {|Rename:NewMethod|}(name)
    End Function

    Private Shared Function NewMethod(name As String) As String
        Return ""hello "" & name
    End Function
End Interface")
        End Function

        <Fact>
        Public Async Function TestInSharedInterfaceMember() As Task
            Await TestInRegularAndScriptAsync(InVbNext(
"Interface INamed
    Shared Function DefaultName(prefix As String) As String
        Return [|prefix & ""unnamed""|]
    End Function
End Interface"),
"Interface INamed
    Shared Function DefaultName(prefix As String) As String
        Return {|Rename:NewMethod|}(prefix)
    End Function

    Private Shared Function NewMethod(prefix As String) As String
        Return prefix & ""unnamed""
    End Function
End Interface")
        End Function

        <Fact>
        Public Async Function TestInExtensionBlock() As Task
            Await TestInRegularAndScriptAsync(InVbNext(
"Module StringExtensions
    Extension(s As String)
        Public ReadOnly Property WordCount As Integer
            Get
                Return [|s.Split("" ""c).Length|]
            End Get
        End Property
    End Extension
End Module"),
"Module StringExtensions
    Extension(s As String)
        Public ReadOnly Property WordCount As Integer
            Get
                Return {|Rename:GetLength|}(s)
            End Get
        End Property
    End Extension

    Private Function GetLength(s As String) As Integer
        Return s.Split("" ""c).Length
    End Function
End Module")
        End Function

        <Fact>
        Public Async Function TestNotOnForEachDeconstructionNames() As Task
            Await TestMissingAsync(InVbNext(
"Imports System.Collections.Generic

Class C
    Sub M(prices As Dictionary(Of String, Decimal))
        For Each ([|item|], price) In prices
            System.Console.WriteLine(item)
        Next
    End Sub
End Class"))
        End Function

        <Fact>
        Public Async Function TestForEachDeconstructionLoop() As Task
            Await TestInRegularAndScriptAsync(InVbNext(
"Imports System.Collections.Generic

Class C
    Sub M(prices As Dictionary(Of String, Decimal))
        [|For Each (item, price) In prices
            System.Console.WriteLine(item & price)
        Next|]
    End Sub
End Class"),
"Imports System.Collections.Generic

Class C
    Sub M(prices As Dictionary(Of String, Decimal))
        {|Rename:NewMethod|}(prices)
    End Sub

    Private Shared Sub NewMethod(prices As Dictionary(Of String, Decimal))
        For Each (item, price) In prices
            System.Console.WriteLine(item & price)
        Next
    End Sub
End Class")
        End Function

        <Fact>
        Public Async Function TestAwaitEachDeconstructionLoop() As Task
            Await TestInRegularAndScriptAsync(InVbNext(
"Imports System.Collections.Generic
Imports System.Threading.Tasks

Class C
    Async Function M(prices As IAsyncEnumerable(Of (String, Decimal))) As Task
        [|Await Each (item, price) In prices
            System.Console.WriteLine(item & price)
        Next|]
    End Function
End Class"),
"Imports System.Collections.Generic
Imports System.Threading.Tasks

Class C
    Async Function M(prices As IAsyncEnumerable(Of (String, Decimal))) As Task
        Await {|Rename:NewMethod|}(prices)
    End Function

    Private Shared Async Function NewMethod(prices As IAsyncEnumerable(Of (String, Decimal))) As Task
        Await Each (item, price) In prices
            System.Console.WriteLine(item & price)
        Next
    End Function
End Class")
        End Function

        <Fact>
        Public Async Function TestIndexFromTheEnd() As Task
            Await TestInRegularAndScriptAsync(InVbNext(
"Imports System.Collections.Generic

Class C
    Function M(items As List(Of Integer), depth As Integer) As Integer
        Return items([|^depth|])
    End Function
End Class"),
"Imports System.Collections.Generic

Class C
    Function M(items As List(Of Integer), depth As Integer) As Integer
        Return items({|Rename:NewMethod|}(depth))
    End Function

    Private Shared Function NewMethod(depth As Integer) As Index
        Return ^depth
    End Function
End Class")
        End Function

        <Fact>
        Public Async Function TestCollectionLiteral() As Task
            Await TestInRegularAndScriptAsync(InVbNext(
"Imports System.Collections.Generic

Class C
    Function M(head As Integer()) As List(Of Integer)
        Dim all As List(Of Integer) = [|{..head, 3}|]
        Return all
    End Function
End Class"),
"Imports System.Collections.Generic

Class C
    Function M(head As Integer()) As List(Of Integer)
        Dim all As List(Of Integer) = {|Rename:GetAll|}(head)
        Return all
    End Function

    Private Shared Function GetAll(head() As Integer) As List(Of Integer)
        Return {..head, 3}
    End Function
End Class")
        End Function

        Private Const XmlItems As String = "Imports System.Xml.Linq

Class C
    Function Items(names As String()) As XElement
        Return <ul>
                   <%= {0} %>
               </ul>
    End Function
End Class"

        <Fact>
        Public Async Function TestNotOnTheForEachOfAnXmlEmbeddedBlock() As Task
            Await TestMissingAsync(InVbNext(String.Format(XmlItems,
"[|For Each name As String In names
                           Yield <li><%= name %></li>
                       Next|]")))
        End Function

        <Fact>
        Public Async Function TestNotOnAYieldInAnXmlEmbeddedBlock() As Task
            Await TestMissingAsync(InVbNext(String.Format(XmlItems,
"For Each name As String In names
                           [|Yield <li><%= name %></li>|]
                       Next")))
        End Function

        <Fact>
        Public Async Function TestNotOnAnIfWhoseTypeOfIntoNameIsUsedAfter() As Task
            Await TestMissingAsync(InVbNext(
"Class C
    Function Label(value As Object) As String
        [|If TypeOf value IsNot String Into text Then Return ""not text""|]

        Return $""text of length {text.Length}""
    End Function
End Class"))
        End Function

        <Fact>
        Public Async Function TestNotOnATypeOfIntoWhoseNameIsUsedAfter() As Task
            Await TestMissingAsync(InVbNext(
"Class C
    Function Label(value As Object) As String
        If [|TypeOf value IsNot String Into text|] Then Return ""not text""

        Return $""text of length {text.Length}""
    End Function
End Class"))
        End Function

        <Fact>
        Public Async Function TestNotOnAReturnOfAByRefStructure() As Task
            Await TestMissingAsync(InVbNext(
"ByRef Structure Tally
    Private ByRef _total As Integer

    Sub New(ByRef total As Integer)
        _total = ByRef total
    End Sub
End Structure

Class C
    Function Track(ByRef total As Integer) As Tally
        [|Return New Tally(total)|]
    End Function
End Class"))
        End Function

        <Fact>
        Public Async Function TestNullableReferenceTupleDeclaration() As Task
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Class Program
    Sub Main()
        Dim name As String? = Nothing
        [|Dim x As (Id As Integer, Name As String?) = (1, name)|]
        System.Console.WriteLine(x.Name)
    End Sub
End Class"),
"Class Program
    Sub Main()
        Dim name As String? = Nothing
        Dim x As (Id As Integer, Name As String?) = {|Rename:NewMethod|}(name)
        System.Console.WriteLine(x.Name)
    End Sub

    Private Shared Function NewMethod(name As String?) As (Id As Integer, Name As String?)
        Return (1, name)
    End Function
End Class")
        End Function

        <Fact>
        Public Async Function TestMixedNullableTupleDeclaration() As Task
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Class Program
    Sub Main()
        Dim name As String? = Nothing
        [|Dim x As (Integer?, String?, Boolean) = (1, name, True)|]
        System.Console.WriteLine(x)
    End Sub
End Class"),
"Class Program
    Sub Main()
        Dim name As String? = Nothing
        Dim x As (Integer?, String?, Boolean) = {|Rename:NewMethod|}(name)
        System.Console.WriteLine(x)
    End Sub

    Private Shared Function NewMethod(name As String?) As (Integer?, String?, Boolean)
        Return (1, name, True)
    End Function
End Class")
        End Function

        <Fact>
        Public Async Function TestNullableReferenceObjectCreationTypeArgument() As Task
            ' IDE-2O.3, VB-030: the generated return type keeps the type-argument annotation of the object creation.
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Imports System.Collections.Generic

Class Program
    Sub Main()
        Dim names = [|New List(Of String?)()|]
        System.Console.WriteLine(names.Count)
    End Sub
End Class"),
"Imports System.Collections.Generic

Class Program
    Sub Main()
        Dim names = {|Rename:GetNames|}()
        System.Console.WriteLine(names.Count)
    End Sub

    Private Shared Function GetNames() As List(Of String?)
        Return New List(Of String?)()
    End Function
End Class")
        End Function

        <Fact>
        Public Async Function TestNullableReferenceArrayCreationElement() As Task
            ' IDE-2O.3, VB-030: the generated types keep the element annotation of the array creation.
            ' Statement extraction is used because extracting an array-creation expression hits a known limitation that predates
            ' IDE-2O.3: the expression's flow state is reported as MaybeNull and the type generator cannot write a top-level
            ' annotated array, even for New String() {"x"}.
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Class Program
    Sub Main()
        [|Dim cells = New String?() {Nothing}|]
        System.Console.WriteLine(cells.Length)
    End Sub
End Class"),
"Class Program
    Sub Main()
        Dim cells As String?() = {|Rename:NewMethod|}()
        System.Console.WriteLine(cells.Length)
    End Sub

    Private Shared Function NewMethod() As String?()
        Return New String?() {Nothing}
    End Function
End Class")
        End Function

        <Fact>
        Public Async Function TestNestedNullableTupleDeclaration() As Task
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Class Program
    Sub Main()
        Dim name As String? = Nothing
        [|Dim x As (Outer As (Integer, String?), Count As Integer) = ((1, name), 2)|]
        System.Console.WriteLine(x.Count)
    End Sub
End Class"),
"Class Program
    Sub Main()
        Dim name As String? = Nothing
        Dim x As (Outer As (Integer, String?), Count As Integer) = {|Rename:NewMethod|}(name)
        System.Console.WriteLine(x.Count)
    End Sub

    Private Shared Function NewMethod(name As String?) As (Outer As (Integer, String?), Count As Integer)
        Return ((1, name), 2)
    End Function
End Class")
        End Function

        <Fact>
        Public Async Function TestNullableReferenceGenericArgument() As Task
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Imports System.Collections.Generic

Class Program
    Sub Main(source As List(Of String?))
        [|Dim box As List(Of String?) = source|]
        System.Console.WriteLine(box)
    End Sub
End Class"),
"Imports System.Collections.Generic

Class Program
    Sub Main(source As List(Of String?))
        Dim box As List(Of String?) = {|Rename:NewMethod|}(source)
        System.Console.WriteLine(box)
    End Sub

    Private Shared Function NewMethod(source As List(Of String?)) As List(Of String?)
        Return source
    End Function
End Class")
        End Function

        <Fact>
        Public Async Function TestNullableDisabledDoesNotInventAReferenceMarker() As Task
            Await TestInRegularAndScriptAsync(InVbNextOptions("Disable",
"Class Program
    Sub Main()
        [|Dim x As (Id As Integer, Name As String) = (1, ""name"")|]
        System.Console.WriteLine(x.Name)
    End Sub
End Class"),
"Class Program
    Sub Main()
        Dim x As (Id As Integer, Name As String) = {|Rename:NewMethod|}()
        System.Console.WriteLine(x.Name)
    End Sub

    Private Shared Function NewMethod() As (Id As Integer, Name As String)
        Return (1, ""name"")
    End Function
End Class")
        End Function

        <Theory>
        <InlineData("17.13")>
        <InlineData("default")>
        <InlineData("latest")>
        Public Async Function TestLegacyLanguageKeepsNullableValueTupleElement(version As String) As Task
            Await TestInRegularAndScriptAsync(InLegacy(version,
"Class Program
    Sub Main()
        [|Dim x As (Id As Integer?, Name As String) = (1, ""name"")|]
        System.Console.WriteLine(x.Name)
    End Sub
End Class"),
"Class Program
    Sub Main()
        Dim x As (Id As Integer?, Name As String) = {|Rename:NewMethod|}()
        System.Console.WriteLine(x.Name)
    End Sub

    Private Shared Function NewMethod() As (Id As Integer?, Name As String)
        Return (1, ""name"")
    End Function
End Class")
        End Function

        <Fact>
        Public Async Function TestNamedTupleLiteralKeepsNullableParameter() As Task
            ' The tuple literal element has no flow state in the Visual Basic semantic model; the declared String?
            ' contract must survive, or the call site gets BC42513.
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Class Program
    Shared Function GetName() As String?
        Return Nothing
    End Function

    Sub Main()
        Dim name As String? = GetName()
        [|Dim pair As (Name As String?, Id As Integer) = (Name:=name, Id:=1)|]
        System.Console.WriteLine(pair.Name)
    End Sub
End Class"),
"Class Program
    Shared Function GetName() As String?
        Return Nothing
    End Function

    Sub Main()
        Dim name As String? = GetName()
        Dim pair As (Name As String?, Id As Integer) = {|Rename:NewMethod|}(name)
        System.Console.WriteLine(pair.Name)
    End Sub

    Private Shared Function NewMethod(name As String?) As (Name As String?, Id As Integer)
        Return (Name:=name, Id:=1)
    End Function
End Class")
        End Function

        <Fact>
        Public Async Function TestNonNullableReferenceTupleElementStaysNotAnnotated() As Task
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Class Program
    Sub Main()
        Dim name As String = ""name""
        [|Dim pair As (Name As String, Id As Integer) = (Name:=name, Id:=1)|]
        System.Console.WriteLine(pair.Name)
    End Sub
End Class"),
"Class Program
    Sub Main()
        Dim name As String = ""name""
        Dim pair As (Name As String, Id As Integer) = {|Rename:NewMethod|}(name)
        System.Console.WriteLine(pair.Name)
    End Sub

    Private Shared Function NewMethod(name As String) As (Name As String, Id As Integer)
        Return (Name:=name, Id:=1)
    End Function
End Class")
        End Function

        <Fact>
        Public Async Function TestMaybeNullFlowStateKeepsNullableParameter() As Task
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Class Program
    Sub Main()
        Dim name As String? = Nothing
        [|System.Console.WriteLine(name)|]
    End Sub
End Class"),
"Class Program
    Sub Main()
        Dim name As String? = Nothing
        {|Rename:NewMethod|}(name)
    End Sub

    Private Shared Sub NewMethod(name As String?)
        System.Console.WriteLine(name)
    End Sub
End Class")
        End Function

        <Fact>
        Public Async Function TestKnownNotNothingFlowStateStillNarrowsParameter() As Task
            ' Existing behavior: where the flow state is known to be not Nothing, the parameter is not annotated.
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Class Program
    Sub Main()
        Dim name As String? = ""name""
        [|System.Console.WriteLine(name)|]
    End Sub
End Class"),
"Class Program
    Sub Main()
        Dim name As String? = ""name""
        {|Rename:NewMethod|}(name)
    End Sub

    Private Shared Sub NewMethod(name As String)
        System.Console.WriteLine(name)
    End Sub
End Class")
        End Function

        ' IDE-2F: expression selections (IDE-2E restricted these tests to statement selections because the
        ' expression path threw InvalidCastException from VisualBasicExtensions.ClassifyConversion).
        ' IDE-2I: a tuple literal's natural type keeps the declared annotation of each local or parameter element, so
        ' an expression selection of a tuple literal with a nullable reference element keeps the nullable contract.

        <Fact>
        Public Async Function TestExpressionSelection_NamedTupleLiteralKeepsNullableContract() As Task
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Class Program
    Shared Function GetName() As String?
        Return Nothing
    End Function

    Sub Main()
        Dim name As String? = GetName()
        Dim pair As (Name As String?, Id As Integer) = [|(Name:=name, Id:=1)|]
        System.Console.WriteLine(pair.Name)
    End Sub
End Class"),
"Class Program
    Shared Function GetName() As String?
        Return Nothing
    End Function

    Sub Main()
        Dim name As String? = GetName()
        Dim pair As (Name As String?, Id As Integer) = {|Rename:GetPair|}(name)
        System.Console.WriteLine(pair.Name)
    End Sub

    Private Shared Function GetPair(name As String?) As (Name As String?, Id As Integer)
        Return (Name:=name, Id:=1)
    End Function
End Class")
        End Function

        <Fact>
        Public Async Function TestExpressionSelection_NestedNullableTupleLiteral() As Task
            ' The generated signature uses the selected literal's natural tuple type, so its element names are the
            ' literal's: no Outer or Count, and the inferred inner name. Visual Basic 17.13 generates the same names for
            ' this selection. Only the annotation is new: the inner element keeps String? from the declared local.
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Class Program
    Sub Main()
        Dim name As String? = Nothing
        Dim x As (Outer As (Integer, String?), Count As Integer) = [|((1, name), 2)|]
        System.Console.WriteLine(x.Count)
    End Sub
End Class"),
"Class Program
    Sub Main()
        Dim name As String? = Nothing
        Dim x As (Outer As (Integer, String?), Count As Integer) = {|Rename:GetX|}(name)
        System.Console.WriteLine(x.Count)
    End Sub

    Private Shared Function GetX(name As String?) As ((Integer, name As String?), Integer)
        Return ((1, name), 2)
    End Function
End Class")
        End Function


        <Fact>
        Public Async Function TestExpressionSelection_NonNullableTupleLiteralStaysNotAnnotated() As Task
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Class Program
    Sub Main()
        Dim name As String = ""name""
        Dim pair As (Name As String, Id As Integer) = [|(Name:=name, Id:=1)|]
        System.Console.WriteLine(pair.Name)
    End Sub
End Class"),
"Class Program
    Sub Main()
        Dim name As String = ""name""
        Dim pair As (Name As String, Id As Integer) = {|Rename:GetPair|}(name)
        System.Console.WriteLine(pair.Name)
    End Sub

    Private Shared Function GetPair(name As String) As (Name As String, Id As Integer)
        Return (Name:=name, Id:=1)
    End Function
End Class")
        End Function

        <Fact>
        Public Async Function TestExpressionSelection_ArithmeticInNullableProject() As Task
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Class Program
    Sub Main(count As Integer)
        Dim total As Integer = [|count + 1|]
        System.Console.WriteLine(total)
    End Sub
End Class"),
"Class Program
    Sub Main(count As Integer)
        Dim total As Integer = {|Rename:GetTotal|}(count)
        System.Console.WriteLine(total)
    End Sub

    Private Shared Function GetTotal(count As Integer) As Integer
        Return count + 1
    End Function
End Class")
        End Function

        <Fact>
        Public Async Function TestExpressionSelection_WideningArithmeticInNullableProject() As Task
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Class Program
    Sub Main(count As Integer)
        Dim total As Long = [|count + 1|]
        System.Console.WriteLine(total)
    End Sub
End Class"),
"Class Program
    Sub Main(count As Integer)
        Dim total As Long = {|Rename:GetTotal|}(count)
        System.Console.WriteLine(total)
    End Sub

    Private Shared Function GetTotal(count As Integer) As Long
        Return count + 1
    End Function
End Class")
        End Function


        <Fact>
        Public Async Function TestExpressionSelection_NullableReferenceGenericArgument() As Task
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Imports System.Collections.Generic

Class Program
    Shared Function Echo(Of T)(value As T) As T
        Return value
    End Function

    Sub Main(source As List(Of String?))
        Dim box As List(Of String?) = [|Echo(source)|]
        System.Console.WriteLine(box)
    End Sub
End Class"),
"Imports System.Collections.Generic

Class Program
    Shared Function Echo(Of T)(value As T) As T
        Return value
    End Function

    Sub Main(source As List(Of String?))
        Dim box As List(Of String?) = {|Rename:GetBox|}(source)
        System.Console.WriteLine(box)
    End Sub

    Private Shared Function GetBox(source As List(Of String?)) As List(Of String?)
        Return Echo(source)
    End Function
End Class")
        End Function

        <Fact>
        Public Async Function TestExpressionSelection_NullableValueType() As Task
            Await TestInRegularAndScriptAsync(InNullableVbNext(
"Class Program
    Sub Main(value As Integer?)
        Dim following As Integer? = [|value.GetValueOrDefault() + 1|]
        System.Console.WriteLine(following)
    End Sub
End Class"),
"Class Program
    Sub Main(value As Integer?)
        Dim following As Integer? = {|Rename:GetFollowing|}(value)
        System.Console.WriteLine(following)
    End Sub

    Private Shared Function GetFollowing(value As Integer?) As Integer
        Return value.GetValueOrDefault() + 1
    End Function
End Class")
        End Function

        <Theory>
        <InlineData("17.13", Nothing)>
        <InlineData("default", Nothing)>
        <InlineData("latest", Nothing)>
        <InlineData("vbnext", "Disable")>
        Public Async Function TestExpressionSelection_TupleLiteralWithoutNullableAnnotations(version As String, nullable As String) As Task
            Await TestInRegularAndScriptAsync(InVersion(version, nullable,
"Class Program
    Sub Main(count As Integer)
        Dim name As String = ""name""
        Dim pair As (Name As String, Id As Integer) = [|(Name:=name, Id:=count + 1)|]
        System.Console.WriteLine(pair.Name)
    End Sub
End Class"),
"Class Program
    Sub Main(count As Integer)
        Dim name As String = ""name""
        Dim pair As (Name As String, Id As Integer) = {|Rename:GetPair|}(count, name)
        System.Console.WriteLine(pair.Name)
    End Sub

    Private Shared Function GetPair(count As Integer, name As String) As (Name As String, Id As Integer)
        Return (Name:=name, Id:=count + 1)
    End Function
End Class")
        End Function

        <Theory>
        <InlineData("17.13", Nothing)>
        <InlineData("default", Nothing)>
        <InlineData("latest", Nothing)>
        <InlineData("vbnext", "Disable")>
        <InlineData("vbnext", "Enable")>
        Public Async Function TestExpressionSelection_ArithmeticAcrossModes(version As String, nullable As String) As Task
            Await TestInRegularAndScriptAsync(InVersion(version, nullable,
"Class Program
    Function M(a As Integer, b As Integer) As Long
        Return [|a * b + 1|]
    End Function
End Class"),
"Class Program
    Function M(a As Integer, b As Integer) As Long
        Return {|Rename:NewMethod|}(a, b)
    End Function

    Private Shared Function NewMethod(a As Integer, b As Integer) As Long
        Return a * b + 1
    End Function
End Class")
        End Function

        Private Shared Function InVersion(version As String, nullable As String, code As String) As String
            Dim options = If(nullable Is Nothing, "", "<CompilationOptions Nullable=""" & nullable & """ />")
            Return "<Workspace><Project Language=""Visual Basic"" CommonReferencesNet9=""true"" LanguageVersion=""" & version & """>" & options & "<Document><![CDATA[" & code & "]]></Document></Project></Workspace>"
        End Function

        Private Shared Function InNullableVbNext(code As String) As String
            Return InVbNextOptions("Enable", code)
        End Function

        Private Shared Function InVbNextOptions(nullable As String, code As String) As String
            Return "<Workspace><Project Language=""Visual Basic"" CommonReferencesNet9=""true"" LanguageVersion=""vbnext""><CompilationOptions Nullable=""" & nullable & """ /><Document><![CDATA[" & code & "]]></Document></Project></Workspace>"
        End Function

        Private Shared Function InLegacy(version As String, code As String) As String
            Return "<Workspace><Project Language=""Visual Basic"" CommonReferencesNet9=""true"" LanguageVersion=""" & version & """><Document><![CDATA[" & code & "]]></Document></Project></Workspace>"
        End Function
    End Class
End Namespace
