#If Not SCRIPTDEBUGGER Then
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Collections.Generic
#End If

' ------------------------------------------------------------------------------
' 8. CCC_ACV_IsMailFree
'    Checks: Person.DefaultEmailAddress, AD mail, AD contacts and mail-enabled
'    groups, Exchange hybrid remote mailboxes (EXHRemoteMailbox.EmailAddresses,
'    K-22), Entra ID (Mail, ProxyAddresses), leaver archive (except the same
'    personnel number).
' ------------------------------------------------------------------------------
Public Function CCC_ACV_IsMailFree(ByVal address As String, ByVal uidPerson As String, _
        Optional ByVal personnelNumber As String = "") As Boolean

    Dim f As ISqlFormatter = Session.SqlFormatter
    Dim a As String = address.ToLowerInvariant()

    Dim notSelf As String = String.Empty
    Dim notSelfOrUnlinked As String = String.Empty
    If Not String.IsNullOrEmpty(uidPerson) Then
        notSelf = f.UidComparison("UID_Person", uidPerson, CompareOperator.NotEqual)
        notSelfOrUnlinked = "(UID_Person IS NULL OR " & notSelf & ")"
    End If

    Dim w As String

    ' Person default e-mail
    w = f.Comparison("DefaultEmailAddress", a, ValType.String)
    If notSelf <> "" Then w = f.AndRelation(w, notSelf)
    If Session.Source().Exists("Person", w) Then Return False

    ' AD mail (the AD proxyAddresses are checked through EXHRemoteMailbox below)
    w = f.Comparison("Mail", a, ValType.String)
    If notSelfOrUnlinked <> "" Then w = f.AndRelation(w, notSelfOrUnlinked)
    If Session.Source().Exists("ADSAccount", w) Then Return False

    ' contacts and mail-enabled groups
    If Session.Source().Exists("ADSContact", f.Comparison("Mail", a, ValType.String)) Then Return False
    If Session.Source().Exists("ADSGroup", f.Comparison("Mail", a, ValType.String)) Then Return False

    ' Exchange hybrid (on-prem Exchange connector, K-22): remote mailboxes, all addresses
    ' (SMTP:primary / smtp:alias). Only when the Exchange hybrid module is installed,
    ' so the function also runs in databases without it (lab).
    If Session.Source().Exists("DialogTable", f.Comparison("TableName", "EXHRemoteMailbox", ValType.String)) Then
        w = f.Comparison("EmailAddresses", "%smtp:" & a & "%", ValType.String, CompareOperator.Like)
        If notSelfOrUnlinked <> "" Then w = f.AndRelation(w, notSelfOrUnlinked)   ' KAMIL: EXHRemoteMailbox.UID_Person - verify on TEST
        If Session.Source().Exists("EXHRemoteMailbox", w) Then Return False
    End If

    ' Entra ID: primary address and all aliases (smtp:/SMTP:) - covers shared mailboxes
    w = f.OrRelation(f.Comparison("Mail", a, ValType.String), _
                     f.Comparison("ProxyAddresses", "%smtp:" & a & "%", ValType.String, CompareOperator.Like))
    If notSelfOrUnlinked <> "" Then w = f.AndRelation("(" & w & ")", notSelfOrUnlinked)
    If Session.Source().Exists("AADUser", w) Then Return False

    ' leaver archive
    w = f.Comparison("CCC_EmailAddress", a, ValType.String)
    If Not String.IsNullOrEmpty(personnelNumber) Then
        w = f.AndRelation(w, "(CCC_PersonnelNumber IS NULL OR " & _
                f.Comparison("CCC_PersonnelNumber", personnelNumber, ValType.String, CompareOperator.NotEqual) & ")")
    End If
    If Session.Source().Exists("CCCLeaverArchive", w) Then Return False

    Return True
End Function
