#If Not SCRIPTDEBUGGER Then
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Collections.Generic
#End If

' ------------------------------------------------------------------------------
' 1. CCC_ACV_NormaliseNamePart
'    Diacritics removed, lowercase, only a-z and 0-9 kept.
'    Spaces, apostrophes and hyphens are removed (design 3.5).
'    keepHyphen = True is only meant for the e-mail local part.   ' KAMIL: e-mail hyphen rule
' ------------------------------------------------------------------------------
Public Function CCC_ACV_NormaliseNamePart(ByVal raw As String, _
        Optional ByVal keepHyphen As Boolean = False) As String

    If String.IsNullOrEmpty(raw) Then Return String.Empty

    Dim s As String = CCC_StripDiacritics(raw).ToLowerInvariant()
    Dim sb As New StringBuilder(s.Length)

    For Each c As Char In s
        If (c >= "a"c AndAlso c <= "z"c) OrElse (c >= "0"c AndAlso c <= "9"c) Then
            sb.Append(c)
        ElseIf keepHyphen AndAlso c = "-"c Then
            sb.Append(c)
        End If
    Next

    ' no leading/trailing or double hyphens
    Dim result As String = sb.ToString().Trim("-"c)
    While result.Contains("--")
        result = result.Replace("--", "-")
    End While
    Return result
End Function
