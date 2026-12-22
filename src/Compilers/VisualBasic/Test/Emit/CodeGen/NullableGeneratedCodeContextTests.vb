' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Collections.Immutable
Imports System.Threading
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' IDE-3C G-1 (vbnext-only generated-code nullable compatibility policy): recognized generated trees start
    ''' with nullable context Disabled. S0 tests written before the production change.
    ''' Categories: [G1] expected to fail before G-1, [COMPAT] must already pass, [OBS] observation only.
    ''' </summary>
    Public Class NullableGeneratedCodeContextTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)
        Private Shared ReadOnly Vb1713 As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VisualBasic17_13)

        Private Const UserPart As String = "
Partial Public Class Form1
    Private _user As String
End Class
"
        Private Const UserPartNoField As String = "
Partial Public Class Form1
End Class
"
        Private Const DesignerPart As String = "
Partial Public Class Form1
    Private components As System.ComponentModel.IContainer
    Private Sub InitializeComponent()
        components = New System.ComponentModel.Container()
    End Sub
End Class
"

        Private NotInheritable Class GeneratedOptionsProvider
            Inherits SyntaxTreeOptionsProvider

            Private ReadOnly _kinds As Dictionary(Of String, GeneratedKind)

            Public Sub New(kinds As Dictionary(Of String, GeneratedKind))
                _kinds = kinds
            End Sub

            Public Overrides Function IsGenerated(tree As SyntaxTree, cancellationToken As CancellationToken) As GeneratedKind
                Dim kind As GeneratedKind
                If tree IsNot Nothing AndAlso tree.FilePath IsNot Nothing AndAlso _kinds.TryGetValue(tree.FilePath, kind) Then
                    Return kind
                End If
                Return GeneratedKind.Unknown
            End Function

            Public Overrides Function TryGetDiagnosticValue(tree As SyntaxTree, diagnosticId As String, cancellationToken As CancellationToken, ByRef severity As ReportDiagnostic) As Boolean
                severity = ReportDiagnostic.Default
                Return False
            End Function

            Public Overrides Function TryGetGlobalDiagnosticValue(diagnosticId As String, cancellationToken As CancellationToken, ByRef severity As ReportDiagnostic) As Boolean
                severity = ReportDiagnostic.Default
                Return False
            End Function
        End Class

        Private Shared Function Tree(text As String, path As String, Optional parse As VisualBasicParseOptions = Nothing) As SyntaxTree
            Return VisualBasicSyntaxTree.ParseText(text, If(parse, VbNext), path, System.Text.Encoding.UTF8)
        End Function

        Private Function Compile(trees As SyntaxTree(), nullable As NullableContextOptions, Optional provider As SyntaxTreeOptionsProvider = Nothing) As VisualBasicCompilation
            Dim options = TestOptions.ReleaseDll.WithNullableContext(nullable)
            If provider IsNot Nothing Then
                options = options.WithSyntaxTreeOptionsProvider(provider)
            End If
            Return CreateCompilation(trees, options:=options)
        End Function

        ''' <summary>BC42517 diagnostics as "file|member" strings, sorted.</summary>
        Private Shared Function Uninit(c As VisualBasicCompilation) As String()
            Return Codes(c, 42517)
        End Function

        Private Shared Function Codes(c As VisualBasicCompilation, code As Integer) As String()
            Return c.GetDiagnostics().
                Where(Function(d) d.Code = code).
                Select(Function(d) If(d.Location.SourceTree IsNot Nothing, d.Location.SourceTree.FilePath, "<none>") & "|" & d.Location.GetLineSpan().StartLinePosition.Line.ToString()).
                OrderBy(Function(s) s, StringComparer.Ordinal).ToArray()
        End Function

        Private Shared Function MentionsMember(c As VisualBasicCompilation, code As Integer, member As String) As Boolean
            Return c.GetDiagnostics().Any(Function(d) d.Code = code AndAlso d.GetMessage().Contains("'" & member & "'"))
        End Function

        Private Shared Function FieldAnnotation(c As VisualBasicCompilation, type As String, field As String) As NullableAnnotation
            Dim pub As Compilation = c
            Return DirectCast(pub.GetTypeByMetadataName(type).GetMembers(field).Single(), IFieldSymbol).NullableAnnotation
        End Function

        Private Shared Sub Observe(line As String)
            Dim path = Environment.GetEnvironmentVariable("VBNEXT_G1_OBSERVATIONS")
            If Not String.IsNullOrEmpty(path) Then
                SyncLock GetType(NullableGeneratedCodeContextTests)
                    IO.File.AppendAllText(path, line & Environment.NewLine)
                End SyncLock
            End If
        End Sub

        ' ---------------- F1/F5/F6 and H-1 (mandatory gate) ----------------

        ''' <summary>[G1] F1: designer-owned components is not a BC42517 obligation under G-1, in both tree orders.</summary>
        <Theory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub G1_F1_DesignerField_NoUninitializedWarning(designerFirst As Boolean)
            Dim u = Tree(UserPartNoField, "Form1.vb")
            Dim d = Tree(DesignerPart, "Form1.Designer.vb")
            Dim c = Compile(If(designerFirst, {d, u}, {u, d}), NullableContextOptions.Enable)
            Assert.False(MentionsMember(c, 42517, "components"), String.Join(";", Uninit(c)))
        End Sub

        ''' <summary>[COMPAT] H-1/F5/F6: user field BC42517 for the synthesized constructor survives, in both tree orders and all warning modes.</summary>
        <Theory>
        <InlineData(True, NullableContextOptions.Enable)>
        <InlineData(False, NullableContextOptions.Enable)>
        <InlineData(True, NullableContextOptions.Disable)>
        <InlineData(False, NullableContextOptions.Disable)>
        Public Sub H1_SynthesizedConstructor_UserFieldStillReported(designerFirst As Boolean, nullable As NullableContextOptions)
            ' Project Disable rows enable the user file by directive (directive-mode H-1 coverage).
            Dim u = Tree(If(nullable = NullableContextOptions.Disable, "#Nullable Enable" & vbCrLf, "") & UserPart, "Form1.vb")
            Dim d = Tree(DesignerPart, "Form1.Designer.vb")
            Dim c = Compile(If(designerFirst, {d, u}, {u, d}), nullable)
            Assert.True(MentionsMember(c, 42517, "_user"), String.Join(";", Uninit(c)))
            Assert.Contains(Uninit(c), Function(s) s.StartsWith("Form1.vb|", StringComparison.Ordinal))
        End Sub

        ''' <summary>[G1] H-1: in the same compilation the designer field obligation is removed while the user one stays.</summary>
        <Theory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub G1_H1_SynthesizedConstructor_OnlyUserFieldReported(designerFirst As Boolean)
            Dim u = Tree(UserPart, "Form1.vb")
            Dim d = Tree(DesignerPart, "Form1.Designer.vb")
            Dim c = Compile(If(designerFirst, {d, u}, {u, d}), NullableContextOptions.Enable)
            Assert.Equal({"Form1.vb|2"}, Uninit(c))
        End Sub

        ''' <summary>[COMPAT] H-1: source-declared constructor in the user part still reports the user field (F2 shape).</summary>
        <Theory>
        <InlineData(True)>
        <InlineData(False)>
        Public Sub H1_SourceConstructorInUserPart_UserFieldStillReported(designerFirst As Boolean)
            Dim u = Tree("
Partial Public Class Form1
    Private _stages As String
    Public Sub New()
        InitializeComponent()
    End Sub
End Class
", "Form1.vb")
            Dim d = Tree(DesignerPart, "Form1.Designer.vb")
            Dim c = Compile(If(designerFirst, {d, u}, {u, d}), NullableContextOptions.Enable)
            Assert.True(MentionsMember(c, 42517, "_stages"), String.Join(";", Uninit(c)))
        End Sub

        ''' <summary>[G1] F2: with a user Sub New, only the user field is reported (components removed).</summary>
        <Fact>
        Public Sub G1_F2_SourceConstructorInUserPart_ComponentsNotReported()
            Dim u = Tree("
Partial Public Class Form1
    Private _stages As String
    Public Sub New()
        InitializeComponent()
    End Sub
End Class
", "Form1.vb")
            Dim d = Tree(DesignerPart, "Form1.Designer.vb")
            Dim c = Compile({u, d}, NullableContextOptions.Enable)
            Assert.False(MentionsMember(c, 42517, "components"), String.Join(";", Uninit(c)))
        End Sub

        ''' <summary>[OBS] F7: a source Sub New placed inside a recognized generated file, with a user field.</summary>
        <Fact>
        Public Sub OBS_F7_SourceConstructorInGeneratedPart()
            Dim u = Tree(UserPart, "Form1.vb")
            Dim d = Tree("
Partial Public Class Form1
    Private components As System.ComponentModel.IContainer
    Public Sub New()
    End Sub
End Class
", "Form1.Designer.vb")
            Dim c = Compile({u, d}, NullableContextOptions.Enable)
            Observe("F7 BC42517=" & String.Join(";", Uninit(c)) & " user=" & MentionsMember(c, 42517, "_user") & " components=" & MentionsMember(c, 42517, "components"))
        End Sub

        ''' <summary>[COMPAT] C10: project Disable, generated file with explicit #Nullable Enable is analyzed.</summary>
        <Fact>
        Public Sub C10_GeneratedExplicitEnable_ProjectDisable_Reported()
            Dim d = Tree("
#Nullable Enable
Public Class Gen
    Private _f As String
    Public Sub New()
    End Sub
End Class
", "Gen.Designer.vb")
            Dim c = Compile({d}, NullableContextOptions.Disable)
            Assert.True(MentionsMember(c, 42517, "_f"), String.Join(";", Uninit(c)))
        End Sub

        ' ---------------- A: language compatibility ----------------

        ''' <summary>[COMPAT] A1: VB 17.13 designer partials produce no nullable diagnostics.</summary>
        <Fact>
        Public Sub A1_VB1713_NoNullableDiagnostics()
            Dim u = Tree(UserPart, "Form1.vb", Vb1713)
            Dim d = Tree(DesignerPart, "Form1.Designer.vb", Vb1713)
            Dim c = Compile({u, d}, NullableContextOptions.Enable)
            Assert.Empty(Uninit(c))
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(c, "Form1", "components"))
        End Sub

        ''' <summary>[COMPAT] A3: vbnext project Disable: nothing reported in either part.</summary>
        <Fact>
        Public Sub A3_ProjectDisable_NoDiagnostics()
            Dim c = Compile({Tree(UserPart, "Form1.vb"), Tree(DesignerPart, "Form1.Designer.vb")}, NullableContextOptions.Disable)
            Assert.Empty(Uninit(c))
        End Sub

        ''' <summary>[COMPAT] A4: String? in a generated file with project Disable is BC33101.</summary>
        <Fact>
        Public Sub A4_AnnotationInGeneratedFile_ProjectDisable_BC33101()
            Dim c = Compile({Tree("
Public Class Gen
    Public F As String?
End Class
", "Gen.g.vb")}, NullableContextOptions.Disable)
            Assert.NotEmpty(Codes(c, 33101))
        End Sub

        ' ---------------- B: recognition ----------------

        ''' <summary>[G1] B2: names recognized by the shared recognizer start Disabled (member oblivious).</summary>
        <Theory>
        <InlineData("X.Designer.vb")>
        <InlineData("X.designer.vb")>
        <InlineData("X.g.vb")>
        <InlineData("X.g.i.vb")>
        <InlineData("X.generated.vb")>
        <InlineData("TemporaryGeneratedFile_X.vb")>
        Public Sub G1_B2_GeneratedNames_Oblivious(path As String)
            Dim c = Compile({Tree("
Public Class Gen
    Public F As String = """"
End Class
", path)}, NullableContextOptions.Enable)
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(c, "Gen", "F"))
        End Sub

        ''' <summary>[COMPAT] B3/B13: ordinary names keep the project context.</summary>
        <Theory>
        <InlineData("Designer.vb")>
        <InlineData("XDesigner.vb")>
        <InlineData("X.gen.vb")>
        <InlineData("X.vb")>
        <InlineData("")>
        Public Sub B3_OrdinaryNames_ProjectContext(path As String)
            Dim c = Compile({Tree("
Public Class Gen
    Public F As String = """"
End Class
", path)}, NullableContextOptions.Enable)
            Assert.Equal(NullableAnnotation.NotAnnotated, FieldAnnotation(c, "Gen", "F"))
        End Sub

        ''' <summary>[G1] B4: auto-generated header on an ordinary name.</summary>
        <Theory>
        <InlineData("' <auto-generated>")>
        <InlineData("' <autogenerated />")>
        Public Sub G1_B4_Header_Oblivious(header As String)
            Dim c = Compile({Tree(header & "
Public Class Gen
    Public F As String = """"
End Class
", "Gen.vb")}, NullableContextOptions.Enable)
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(c, "Gen", "F"))
        End Sub

        ''' <summary>[G1] B6: generated_code = true on an ordinary name.</summary>
        <Fact>
        Public Sub G1_B6_OptionTrue_Oblivious()
            Dim p = New GeneratedOptionsProvider(New Dictionary(Of String, GeneratedKind) From {{"Gen.vb", GeneratedKind.MarkedGenerated}})
            Dim c = Compile({Tree("
Public Class Gen
    Public F As String = """"
End Class
", "Gen.vb")}, NullableContextOptions.Enable, p)
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(c, "Gen", "F"))
        End Sub

        ''' <summary>[COMPAT] B7/B8: generated_code = false wins over the name and the header.</summary>
        <Theory>
        <InlineData("Gen.Designer.vb", "")>
        <InlineData("Gen.vb", "' <auto-generated>")>
        Public Sub B7_OptionFalse_ProjectContext(path As String, header As String)
            Dim p = New GeneratedOptionsProvider(New Dictionary(Of String, GeneratedKind) From {{path, GeneratedKind.NotGenerated}})
            Dim c = Compile({Tree(header & "
Public Class Gen
    Public F As String = """"
End Class
", path)}, NullableContextOptions.Enable, p)
            Assert.Equal(NullableAnnotation.NotAnnotated, FieldAnnotation(c, "Gen", "F"))
        End Sub

        ' ---------------- C: directives ----------------

        ''' <summary>[G1/COMPAT] C1–C8 in a generated file for each project mode. Field annotations after each directive.</summary>
        <Theory>
        <InlineData(NullableContextOptions.Disable)>
        <InlineData(NullableContextOptions.Annotations)>
        <InlineData(NullableContextOptions.Warnings)>
        <InlineData(NullableContextOptions.Enable)>
        Public Sub G1_C_DirectivesInGeneratedFile(project As NullableContextOptions)
            Dim c = Compile({Tree("
Public Class Gen
    Public F0 As String = """"
#If False Then
#Nullable Enable
#End If
    Public F1 As String = """"
#Nullable Enable
    Public F2 As String = """"
#Nullable Disable
    Public F3 As String = """"
#Nullable Restore
    Public F4 As String = """"
#Nullable Annotations
    Public F5 As String = """"
#Nullable Warnings
    Public F6 As String = """"
End Class
", "Gen.g.vb")}, project)
            Dim projectAnnotated = If((project And NullableContextOptions.Annotations) <> 0, NullableAnnotation.NotAnnotated, NullableAnnotation.None)
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(c, "Gen", "F0"))
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(c, "Gen", "F1"))
            Assert.Equal(NullableAnnotation.NotAnnotated, FieldAnnotation(c, "Gen", "F2"))
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(c, "Gen", "F3"))
            Assert.Equal(projectAnnotated, FieldAnnotation(c, "Gen", "F4"))
            Assert.Equal(NullableAnnotation.NotAnnotated, FieldAnnotation(c, "Gen", "F5"))
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(c, "Gen", "F6"))
        End Sub

        ''' <summary>[COMPAT] C9: the same directive sequence in an ordinary file starts at the project setting.</summary>
        <Theory>
        <InlineData(NullableContextOptions.Disable)>
        <InlineData(NullableContextOptions.Enable)>
        Public Sub C9_OrdinaryFile_StartsAtProject(project As NullableContextOptions)
            Dim c = Compile({Tree("
Public Class Gen
    Public F0 As String = """"
#Nullable Disable
    Public F1 As String = """"
#Nullable Restore
    Public F2 As String = """"
End Class
", "Gen.vb")}, project)
            Dim projectAnnotated = If((project And NullableContextOptions.Annotations) <> 0, NullableAnnotation.NotAnnotated, NullableAnnotation.None)
            Assert.Equal(projectAnnotated, FieldAnnotation(c, "Gen", "F0"))
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(c, "Gen", "F1"))
            Assert.Equal(projectAnnotated, FieldAnnotation(c, "Gen", "F2"))
        End Sub

        ' ---------------- D: partial types, partial methods, metadata ----------------

        ''' <summary>[G1] D1/D3: generated part member oblivious, user part member keeps the project context.</summary>
        <Fact>
        Public Sub G1_D3_PartialType_MixedContexts()
            Dim c = Compile({Tree(UserPart, "Form1.vb"), Tree(DesignerPart, "Form1.Designer.vb")}, NullableContextOptions.Enable)
            Assert.Equal(NullableAnnotation.NotAnnotated, FieldAnnotation(c, "Form1", "_user"))
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(c, "Form1", "components"))
        End Sub

        ''' <summary>[G1] D10: metadata round trip, consumer sees the generated member as oblivious.</summary>
        <Fact>
        Public Sub G1_D10_MetadataRoundTrip()
            Dim lib1 = Compile({Tree("
Partial Public Class P
    Public UserF As String = """"
End Class
", "P.vb"), Tree("
Partial Public Class P
    Public GenF As String = """"
End Class
", "P.Designer.vb")}, NullableContextOptions.Enable)
            lib1.VerifyEmitDiagnostics()
            Dim consumer = CreateCompilation({Tree("
Public Class C
End Class
", "C.vb")}, references:={lib1.EmitToImageReference()}, options:=TestOptions.ReleaseDll.WithNullableContext(NullableContextOptions.Enable))
            Dim pub As Compilation = consumer
            Dim p = pub.GetTypeByMetadataName("P")
            Assert.Equal(NullableAnnotation.NotAnnotated, DirectCast(p.GetMembers("UserF").Single(), IFieldSymbol).NullableAnnotation)
            Assert.Equal(NullableAnnotation.None, DirectCast(p.GetMembers("GenF").Single(), IFieldSymbol).NullableAnnotation)
        End Sub

        ''' <summary>[OBS] D4/R-6: partial method definition and implementation in different trees, both directions.</summary>
        <Theory>
        <InlineData(True, False, NullableContextOptions.Enable, True)>
        <InlineData(False, False, NullableContextOptions.Enable, True)>
        <InlineData(False, True, NullableContextOptions.Enable, True)>
        <InlineData(False, True, NullableContextOptions.Enable, False)>
        <InlineData(False, True, NullableContextOptions.Disable, True)>
        <InlineData(True, False, NullableContextOptions.Disable, True)>
        Public Sub OBS_D4_PartialMethodAcrossTrees(definitionInGenerated As Boolean, singleTree As Boolean, nullable As NullableContextOptions, withCaller As Boolean)
            Dim definition = "
Partial Public Class PM
    Partial Private Sub M(s As String)
    End Sub
End Class
"
            Dim implementation = "
Partial Public Class PM
    Private Sub M(s As String)
    End Sub
    Public Sub Caller()
        M(Nothing)
    End Sub
End Class
"
            If Not withCaller Then implementation = implementation.Replace("        M(Nothing)" & vbLf, "").Replace("        M(Nothing)" & vbCrLf, "")
            Dim label = "D4 definitionInGenerated=" & definitionInGenerated & " singleTree=" & singleTree & " project=" & nullable.ToString() & " withCaller=" & withCaller
            Dim defPath = If(definitionInGenerated, "PM.Designer.vb", "PM.vb")
            Dim implPath = If(definitionInGenerated, "PM.vb", "PM.Designer.vb")
            Dim c = If(singleTree,
                       Compile({Tree(definition & implementation, "PM.vb")}, nullable),
                       Compile({Tree(definition, defPath), Tree(implementation, implPath)}, nullable))
            Try
                c.GetDiagnostics()
            Catch ex As Exception
                Observe(label & " EXCEPTION " & ex.GetType().FullName & ": " & ex.Message.Replace(vbCr, " ").Replace(vbLf, " "))
                Return
            End Try
            Dim pub As Compilation = c
            Dim m = DirectCast(pub.GetTypeByMetadataName("PM").GetMembers("M").Single(), IMethodSymbol)
            Dim implAnn = If(m.PartialImplementationPart IsNot Nothing, m.PartialImplementationPart.Parameters(0).NullableAnnotation.ToString(), "n/a")
            Dim defAnn = If(m.PartialDefinitionPart IsNot Nothing, m.PartialDefinitionPart.Parameters(0).NullableAnnotation.ToString(), "n/a")
            Dim diags = String.Join(";", c.GetDiagnostics().Where(Function(d) d.Severity <> DiagnosticSeverity.Hidden).Select(Function(d) d.Id & "@" & d.Location.SourceTree.FilePath & ":" & d.Location.GetLineSpan().StartLinePosition.Line))
            Observe(label & " member=" & m.Parameters(0).NullableAnnotation.ToString() & " isDefinition=" & (m.PartialImplementationPart IsNot Nothing) & " implPart=" & implAnn & " defPart=" & defAnn & " diags=" & diags)
        End Sub

        ' ---------------- E: caches ----------------

        ''' <summary>[G1] E1: one tree, two compilations with different generated_code options, no stale result.</summary>
        <Fact>
        Public Sub G1_E1_SameTreeDifferentOptions_NoStaleCache()
            Dim t = Tree("
Public Class Gen
    Public F As String = """"
End Class
", "Gen.vb")
            Dim genP = New GeneratedOptionsProvider(New Dictionary(Of String, GeneratedKind) From {{"Gen.vb", GeneratedKind.MarkedGenerated}})
            Dim notP = New GeneratedOptionsProvider(New Dictionary(Of String, GeneratedKind) From {{"Gen.vb", GeneratedKind.NotGenerated}})
            Dim a = Compile({t}, NullableContextOptions.Enable, genP)
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(a, "Gen", "F"))
            Dim b = a.WithOptions(a.Options.WithSyntaxTreeOptionsProvider(notP))
            Assert.Equal(NullableAnnotation.NotAnnotated, FieldAnnotation(b, "Gen", "F"))
            Dim a2 = b.WithOptions(b.Options.WithSyntaxTreeOptionsProvider(genP))
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(a2, "Gen", "F"))
        End Sub

        ''' <summary>[G1] E2/E3: path and header changes produce new trees with fresh status.</summary>
        <Fact>
        Public Sub G1_E2_E3_PathAndHeaderChanges()
            Dim t = Tree("
Public Class Gen
    Public F As String = """"
End Class
", "Gen.vb")
            Assert.Equal(NullableAnnotation.NotAnnotated, FieldAnnotation(Compile({t}, NullableContextOptions.Enable), "Gen", "F"))
            Dim t2 = t.WithFilePath("Gen.Designer.vb")
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(Compile({t2}, NullableContextOptions.Enable), "Gen", "F"))
            Dim t3 = t2.WithFilePath("Gen.vb")
            Assert.Equal(NullableAnnotation.NotAnnotated, FieldAnnotation(Compile({t3}, NullableContextOptions.Enable), "Gen", "F"))
            Dim t4 = t3.WithChangedText(Text.SourceText.From("' <auto-generated>" & t3.GetText().ToString()))
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(Compile({t4}, NullableContextOptions.Enable), "Gen", "F"))
        End Sub

        ''' <summary>[G1] E4/E5/E6: option changes, incremental replace, concurrent compilations sharing trees.</summary>
        <Fact>
        Public Sub G1_E4_E5_E6_OptionsIncrementalConcurrent()
            Dim u = Tree(UserPart, "Form1.vb")
            Dim d = Tree(DesignerPart, "Form1.Designer.vb")
            Dim c = Compile({u, d}, NullableContextOptions.Enable)
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(c, "Form1", "components"))
            Dim c2 = c.WithOptions(c.Options.WithNullableContext(NullableContextOptions.Disable))
            Assert.Equal(NullableAnnotation.None, FieldAnnotation(c2, "Form1", "_user"))
            Assert.Empty(Uninit(c2))
            Dim u2 = Tree(UserPart.Replace("_user", "_user2"), "Form1.vb")
            Dim c3 = c.ReplaceSyntaxTree(u, u2)
            Assert.Equal({"Form1.vb|2"}, Uninit(c3))
            Dim results(19) As String
            Threading.Tasks.Parallel.For(0, 20, Sub(i)
                                                    Dim ci = Compile({u, d}, If(i Mod 2 = 0, NullableContextOptions.Enable, NullableContextOptions.Disable))
                                                    results(i) = String.Join(";", Uninit(ci))
                                                End Sub)
            For i = 0 To 19
                Assert.Equal(If(i Mod 2 = 0, "Form1.vb|2", ""), results(i))
            Next
        End Sub

        ' ---------------- F4 / P-5 ----------------

        ''' <summary>[G1] F4: GeneratedInternalTypeHelper shape (header) produces no BC42511.</summary>
        <Fact>
        Public Sub G1_F4_GeneratedHelper_NoPossibleNullReturn()
            Dim c = Compile({Tree("'------------------------------------------------------------------------------
' <auto-generated>
'     This code was generated by a tool.
' </auto-generated>
'------------------------------------------------------------------------------
Public Class Helper
    Public Function Create() As Object
        Return Nothing
    End Function
End Class
", "GeneratedInternalTypeHelper.g.vb")}, NullableContextOptions.Enable)
            Assert.Empty(Codes(c, 42511))
        End Sub

        ''' <summary>[COMPAT] F4 control: the same shape in an ordinary file still reports BC42511.</summary>
        <Fact>
        Public Sub F4_Control_OrdinaryFile_PossibleNullReturn()
            Dim c = Compile({Tree("
Public Class Helper
    Public Function Create() As Object
        Return Nothing
    End Function
End Class
", "Helper.vb")}, NullableContextOptions.Enable)
            Assert.NotEmpty(Codes(c, 42511))
        End Sub

        ''' <summary>[COMPAT] P-5: display of an Annotated member declared under explicit Annotations in a generated file, project Disable.</summary>
        <Fact>
        Public Sub P5_Display_MatchesDeclaration()
            Dim c = Compile({Tree("
#Nullable Annotations
Public Class Gen
    Public F As String?
End Class
", "Gen.g.vb")}, NullableContextOptions.Disable)
            Assert.Empty(Codes(c, 33101))
            Dim f = DirectCast(DirectCast(c, Compilation).GetTypeByMetadataName("Gen").GetMembers("F").Single(), IFieldSymbol)
            Assert.Equal(NullableAnnotation.Annotated, f.NullableAnnotation)
            Observe("P5 display=" & f.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat) & " type=" & f.Type.ToDisplayString())
        End Sub
    End Class

End Namespace
