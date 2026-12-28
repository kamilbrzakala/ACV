#If Not SCRIPTDEBUGGER Then
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Collections.Generic
#End If

' ------------------------------------------------------------------------------
' 2. CCC_ACV_BuildNamePart  -> the 6-character name part ("japeet")
'    2 letters of the first name + 4 letters of the last name.
'    Particles (van, de, van den ...) are part of the last name. OIM-Get-Identities
'    already delivers them inside Lastname ("Van xxxx"), so LastName is used as is.
'    Last name shorter than 4 -> more letters of the first name fill up to 6.
' ------------------------------------------------------------------------------
Public Function CCC_ACV_BuildNamePart(ByVal firstName As String, ByVal lastName As String) As String

    Dim f As String = CCC_ACV_NormaliseNamePart(firstName)
    Dim l As String = CCC_ACV_NormaliseNamePart(lastName)

    If f.Length = 0 OrElse l.Length = 0 Then
        Throw New ViException("CCC_ACV_BuildNamePart: first or last name is empty after normalisation.", _
                              ExceptionRelevance.EndUser)
    End If

    Dim lastPart As String = Left(l, 4)
    Dim firstPart As String = Left(f, 6 - lastPart.Length)

    ' KAMIL: if first + last name together have fewer than 6 letters (e.g. "Li Wu" -> "liwu")
    '        the result is shorter than 6. Design 3.5 does not say what to do. Current behaviour:
    '        accept the shorter name.
    Return firstPart & lastPart
End Function
