' ---------------------------------------------------------------------------------------------
' LegacyPosCalc.vb
'
' The pricing / labelling routines from the original VB.NET point-of-sale module, kept as-is.
'
' This project is frozen: it is NOT used by the application. It is referenced only by the
' characterization tests (tests/DispenseDesk.Tests/Legacy), which feed the same inputs to this
' module and to the C# port in DispenseDesk.Domain and check that the answers agree, apart from
' the deliberate fixes listed in docs/MIGRATION.md.
'
' Typical legacy traits on purpose: Double for money, Math.Round's default banker's rounding,
' CInt() conversions, and VB string helpers (UCase/Left).
' ---------------------------------------------------------------------------------------------
Option Strict On

Public Module LegacyPosCalc

    Public Const GST_DIVISOR As Double = 11

    ' Discount on a line, in dollars.
    Public Function CalcLineDiscount(unitPrice As Double, qty As Integer, discPct As Double) As Double
        Return Math.Round(unitPrice * qty * discPct / 100, 2)
    End Function

    ' Line total after discount, GST inclusive.
    Public Function CalcLineTotal(unitPrice As Double, qty As Integer, discPct As Double) As Double
        Return Math.Round(unitPrice * qty - CalcLineDiscount(unitPrice, qty, discPct), 2)
    End Function

    ' GST component of a GST-inclusive amount.
    Public Function CalcGst(lineTotal As Double, gstFree As Boolean) As Double
        If gstFree Then
            Return 0
        End If
        Return Math.Round(lineTotal / GST_DIVISOR, 2)
    End Function

    ' Round a cash total to the nearest 5 cents.
    Public Function RoundCash(total As Double) As Double
        Return Math.Round(total * 20) / 20
    End Function

    ' Days a supply lasts, printed on the label.
    Public Function DaysSupply(qty As Integer, dosesPerDay As Double) As Integer
        If dosesPerDay <= 0 Then
            Return 0
        End If
        Return CInt(qty / dosesPerDay)
    End Function

    ' "SMITH, J." for the label.
    Public Function FormatLabelName(firstName As String, lastName As String) As String
        Return UCase(Trim(lastName)) & ", " & UCase(Left(Trim(firstName), 1)) & "."
    End Function

End Module
