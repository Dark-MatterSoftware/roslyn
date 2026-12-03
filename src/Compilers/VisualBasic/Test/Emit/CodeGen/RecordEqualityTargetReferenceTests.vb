' Licensed to the .NET Foundation under one or more agreements.
' The .NET Foundation licenses this file to you under the MIT license.
' See the LICENSE file in the project root for more information.

Imports System.Linq
Imports Microsoft.CodeAnalysis.Test.Utilities
Imports Roslyn.Test.Utilities
Imports Xunit

Namespace Microsoft.CodeAnalysis.VisualBasic.UnitTests

    ''' <summary>
    ''' Record equality compiled against explicit desktop and modern .NET reference assemblies, not only the reference set
    ''' of the test host. The modern reference assemblies carry nullable metadata, which the desktop ones do not. Each
    ''' compilation is checked by its IL on every host and run where the host can execute it.
    ''' </summary>
    Public Class RecordEqualityTargetReferenceTests
        Inherits BasicTestBase

        Private Shared ReadOnly VbNext As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VbNext)
        Private Shared ReadOnly Vb17_13 As VisualBasicParseOptions = TestOptions.Regular.WithLanguageVersion(LanguageVersion.VisualBasic17_13)

        Private Const ExternalInit As String = "
Namespace System.Runtime.CompilerServices
    Public Class IsExternalInit
    End Class
End Namespace
"

        Private Const Records As String = "
Imports System
Imports System.Collections.Generic

Record Structure Seat(Row As Integer, Number As Integer)
End Structure

Record Class Ticket(Holder As String, Price As Decimal)
End Class

Record Class Box(Of T)(Value As T)
End Class

Record Structure Line(Start As Seat, Finish As Seat)
End Structure

Record Class Stamp(Moment As Date, Count As Integer?)
End Class

Record Class Empty
End Class

Record Class Animal(Name As String)
End Class

Record Class Dog(Name As String, Breed As String)
    Inherits Animal(Name)
End Class

Module Program
    Private Sub W(value As Boolean)
        Console.Write(If(value, ""T"", ""F""))
    End Sub

    Sub Main()
        Dim s11 As New Seat(1, 1), s12 As New Seat(1, 2), s21 As New Seat(2, 1), s11b As New Seat(1, 1)
        W(s11.Equals(s12)) : W(s11.Equals(s21)) : W(s11.Equals(s11b))
        W(CObj(s11).Equals(CObj(s12))) : W(CObj(s11).Equals(CObj(s11b)))
        W(s11 = s12) : W(s11 <> s12) : W(s11 = s11b)
        W(s11.GetHashCode() = s11b.GetHashCode())
        W(EqualityComparer(Of Seat).Default.Equals(s11, s12)) : W(EqualityComparer(Of Seat).Default.Equals(s11, s11b))
        W(New Seat().Equals(New Seat(0, 0))) : W(New Seat().Equals(New Seat(0, 1)))
        Console.Write(""|"")

        Dim a1 As New Ticket(""A"", 1D), a2 As New Ticket(""A"", 2D), b1 As New Ticket(""B"", 1D), a1b As New Ticket(""A"", 1D)
        Dim none As Ticket = Nothing
        W(a1.Equals(a2)) : W(a1.Equals(b1)) : W(a1.Equals(a1b))
        W(New Ticket(Nothing, 1D).Equals(New Ticket(Nothing, 1D))) : W(New Ticket(Nothing, 1D).Equals(a1))
        W(a1.Equals(none)) : W(none = Nothing) : W(a1 = none)
        W(a1 <> a2) : W(a1 = a1b)
        W(a1.GetHashCode() = a1b.GetHashCode())
        W(EqualityComparer(Of Ticket).Default.Equals(a1, a2)) : W(CObj(a1).Equals(CObj(a1b)))
        Console.Write(""|"")

        W(New Box(Of String)(""x"").Equals(New Box(Of String)(""y""))) : W(New Box(Of String)(""x"") = New Box(Of String)(""x""))
        W(New Box(Of Integer)(1) = New Box(Of Integer)(2))
        W(New Line(s11, s12).Equals(New Line(s11, s12))) : W(New Line(s11, s12).Equals(New Line(s11, s21)))
        Dim day As New Date(2026, 12, 2)
        W(New Stamp(day, 1).Equals(New Stamp(day, 2))) : W(New Stamp(day, Nothing).Equals(New Stamp(day, Nothing))) : W(New Stamp(day, Nothing).Equals(New Stamp(day, 1)))
        W(New Empty().Equals(New Empty())) : W(New Empty().GetHashCode() = New Empty().GetHashCode())
        W(New Dog(""Rex"", ""Lab"") = New Dog(""Rex"", ""Lab"")) : W(New Dog(""Rex"", ""Lab"") = New Dog(""Rex"", ""Pug""))
        W(CObj(New Dog(""Rex"", ""Lab"")).Equals(CObj(New Animal(""Rex""))))
        Console.Write(""|"")

        Dim seats As New HashSet(Of Seat) From {s11, s12, s11b}
        W(seats.Count = 2)
        Dim tickets As New Dictionary(Of Ticket, Integer) From {{a1, 1}}
        W(tickets.ContainsKey(a1b)) : W(tickets.ContainsKey(a2))
        Dim boxes As New HashSet(Of Box(Of String)) From {New Box(Of String)(""x""), New Box(Of String)(""y""), New Box(Of String)(""x"")}
        W(boxes.Count = 2)
    End Sub
End Module
"

        Private Const ExpectedOutput As String = "FFTFTFTTTFTTF|FFTTFFTFTTTFT|FTFTFFTFTTTFF|TTFT"

        Private Shared Function CanRun(targetFramework As TargetFramework) As Boolean
            Return If(targetFramework = TargetFramework.NetFramework, Not ExecutionConditionUtil.IsCoreClr, ExecutionConditionUtil.IsCoreClr)
        End Function

        Private Shared Function SourceFor(targetFramework As TargetFramework, source As String) As String
            ' The desktop reference assemblies have no IsExternalInit; the modern ones do.
            Return If(targetFramework = TargetFramework.NetFramework, source & ExternalInit, source)
        End Function

        Private Shared Function CountOf(text As String, value As String) As Integer
            Dim count = 0
            Dim index = text.IndexOf(value, StringComparison.Ordinal)
            While index >= 0
                count += 1
                index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal)
            End While
            Return count
        End Function

        <Theory>
        <InlineData(TargetFramework.NetFramework)>
        <InlineData(TargetFramework.NetCoreApp)>
        <InlineData(TargetFramework.Net100)>
        Public Sub WellKnownComparerMembersResolveForEveryReferenceSet(targetFramework As TargetFramework)
            Dim compilation = CreateCompilation("", targetFramework:=targetFramework, options:=TestOptions.ReleaseDll, parseOptions:=VbNext)

            Assert.NotNull(compilation.GetWellKnownTypeMember(WellKnownMember.System_Collections_Generic_EqualityComparer_T__get_Default))
            Assert.NotNull(compilation.GetWellKnownTypeMember(WellKnownMember.System_Collections_Generic_EqualityComparer_T__Equals))
            Assert.NotNull(compilation.GetWellKnownTypeMember(WellKnownMember.System_Collections_Generic_EqualityComparer_T__GetHashCode))
            Assert.NotNull(compilation.GetWellKnownTypeMember(WellKnownMember.System_Runtime_CompilerServices_AsyncTaskMethodBuilder_T__Create))
        End Sub

        <Theory>
        <InlineData(TargetFramework.NetFramework, False, False)>
        <InlineData(TargetFramework.NetFramework, True, True)>
        <InlineData(TargetFramework.NetCoreApp, False, False)>
        <InlineData(TargetFramework.NetCoreApp, True, True)>
        <InlineData(TargetFramework.Net100, False, False)>
        <InlineData(TargetFramework.Net100, True, False)>
        <InlineData(TargetFramework.Net100, False, True)>
        <InlineData(TargetFramework.Net100, True, True)>
        Public Sub RecordEqualityComparesComponents(targetFramework As TargetFramework, release As Boolean, nullableEnabled As Boolean)
            Dim options = If(release, TestOptions.ReleaseExe, TestOptions.DebugExe).
                WithNullableContext(If(nullableEnabled, NullableContextOptions.Enable, NullableContextOptions.Disable))
            Dim compilation = CreateCompilation(SourceFor(targetFramework, Records), targetFramework:=targetFramework, options:=options, parseOptions:=VbNext)
            ' Nullable warnings for the Nothing components are expected under nullable enable and are not part of this test.
            Assert.Empty(compilation.GetDiagnostics().Where(Function(d) d.Severity = DiagnosticSeverity.Error))

            Dim verifier = CompileAndVerify(compilation,
                                            expectedOutput:=If(CanRun(targetFramework), ExpectedOutput, Nothing),
                                            verify:=Verification.Skipped)

            ' Every component is compared and hashed through EqualityComparer(Of T).Default.
            Dim seatEquals = verifier.VisualizeIL("Seat.Equals(Seat)")
            Assert.Equal(2, CountOf(seatEquals, "EqualityComparer(Of Integer).get_Default()"))
            Assert.Equal(2, CountOf(seatEquals, "EqualityComparer(Of Integer).Equals(Integer, Integer)"))

            Dim seatHash = verifier.VisualizeIL("Seat.GetHashCode()")
            Assert.Equal(2, CountOf(seatHash, "EqualityComparer(Of Integer).GetHashCode(Integer)"))

            Dim ticketEquals = verifier.VisualizeIL("Ticket.Equals(Ticket)")
            Assert.Equal(1, CountOf(ticketEquals, "EqualityComparer(Of String).Equals(String, String)"))
            Assert.Equal(1, CountOf(ticketEquals, "EqualityComparer(Of Decimal).Equals(Decimal, Decimal)"))

            Dim ticketHash = verifier.VisualizeIL("Ticket.GetHashCode()")
            Assert.Equal(1, CountOf(ticketHash, "EqualityComparer(Of String).GetHashCode(String)"))
            Assert.Equal(1, CountOf(ticketHash, "EqualityComparer(Of Decimal).GetHashCode(Decimal)"))

            Dim boxEquals = verifier.VisualizeIL("Box(Of T).Equals(Box(Of T))")
            Assert.Equal(1, CountOf(boxEquals, "EqualityComparer(Of T).Equals(T, T)"))

            Dim lineEquals = verifier.VisualizeIL("Line.Equals(Line)")
            Assert.Equal(2, CountOf(lineEquals, "EqualityComparer(Of Seat).Equals(Seat, Seat)"))

            Dim stampEquals = verifier.VisualizeIL("Stamp.Equals(Stamp)")
            Assert.Equal(1, CountOf(stampEquals, "EqualityComparer(Of Date).Equals(Date, Date)"))
            Assert.Equal(1, CountOf(stampEquals, "EqualityComparer(Of Integer?).Equals(Integer?, Integer?)"))

            Dim dogEquals = verifier.VisualizeIL("Dog.Equals(Dog)")
            Assert.Equal(1, CountOf(dogEquals, "EqualityComparer(Of String).Equals(String, String)"))
        End Sub

        <Theory>
        <InlineData(TargetFramework.NetFramework)>
        <InlineData(TargetFramework.Net100)>
        Public Sub AsyncFunctionReturningGenericTaskCompiles(targetFramework As TargetFramework)
            Dim compilation = CreateCompilation("
Imports System.Threading.Tasks

Module Program
    Async Function AddOne(value As Integer) As Task(Of Integer)
        Await Task.Yield()
        Return value + 1
    End Function

    Sub Main()
        System.Console.Write(AddOne(41).Result)
    End Sub
End Module
", targetFramework:=targetFramework, options:=TestOptions.ReleaseExe, parseOptions:=VbNext)

            compilation.AssertNoDiagnostics()
            CompileAndVerify(compilation, expectedOutput:=If(CanRun(targetFramework), "42", Nothing), verify:=Verification.Skipped)
        End Sub

        <Theory>
        <InlineData(TargetFramework.NetFramework)>
        <InlineData(TargetFramework.Net100)>
        Public Sub RecordsAreRejectedOn17_13(targetFramework As TargetFramework)
            Dim compilation = CreateCompilation("
Record Class Point
    Public Property X As Integer
End Class
", targetFramework:=targetFramework, parseOptions:=Vb17_13)

            compilation.VerifyDiagnostics(
                Diagnostic(ERRID.ERR_ExpectedDeclaration, "Record").WithLocation(2, 1))
        End Sub
    End Class

End Namespace
