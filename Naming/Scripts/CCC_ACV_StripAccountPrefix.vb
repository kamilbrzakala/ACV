#If Not SCRIPTDEBUGGER Then
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Collections.Generic
#End If

' ------------------------------------------------------------------------------
' 3. CCC_ACV_StripAccountPrefix  ("ext-japeet2" -> "japeet2")
' ------------------------------------------------------------------------------
Public Function CCC_ACV_StripAccountPrefix(ByVal accountName As String) As String
    If String.IsNullOrEmpty(accountName) Then Return String.Empty
    Dim a As String = accountName.ToLowerInvariant()
    For Each p As String In New String() {"ext-", "adm-", "axt-", "pam-"}
        If a.StartsWith(p) Then Return a.Substring(p.Length)
    Next
    Return a
End Function
