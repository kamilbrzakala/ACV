#If Not SCRIPTDEBUGGER Then
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Collections.Generic
#End If

' ------------------------------------------------------------------------------
' 4. CCC_ACV_IsAccountNameFree
'    Uniqueness check on the FINAL name (prefix included), design 3.5:
'      a. AD sAMAccountName       (all accounts in OIM: disabled, exit OU, not linked to AFAS)
'      b. AD UPN prefix           (<name>@...)
'      c. Person.CentralAccount   (names reserved in OIM)
'      d. CCCLeaverArchive        (account name and UPN prefix of deleted leavers - never reused, LE-07)
'      e. Entra ID AADUser        (MailNickName = alias, UPN prefix)
'    Excluded: the identity itself (uidPerson) and, in the leaver archive, rows with
'    the same personnel number (a rejoiner may get his own old name back).
'    Precondition: the AD sync scope covers the whole domain (exit OU, pam-, svc_).
' ------------------------------------------------------------------------------
Public Function CCC_ACV_IsAccountNameFree(ByVal accountName As String, _
        ByVal uidPerson As String, _
        Optional ByVal personnelNumber As String = "") As Boolean

    Dim f As ISqlFormatter = Session.SqlFormatter
    Dim name As String = accountName.ToLowerInvariant()

    ' "not this identity" - unlinked accounts (UID_Person empty) always count
    Dim notSelfOrUnlinked As String = String.Empty
    Dim notSelf As String = String.Empty
    If Not String.IsNullOrEmpty(uidPerson) Then
        notSelf = f.UidComparison("UID_Person", uidPerson, CompareOperator.NotEqual)
        notSelfOrUnlinked = "(UID_Person IS NULL OR " & notSelf & ")"
    End If

    Dim w As String

    ' 4a. AD sAMAccountName
    w = f.Comparison("SAMAccountName", name, ValType.String)
    If notSelfOrUnlinked <> "" Then w = f.AndRelation(w, notSelfOrUnlinked)
    If Session.Source().Exists("ADSAccount", w) Then Return False

    ' 4b. AD UPN prefix
    w = f.Comparison("UserPrincipalName", name & "@%", ValType.String, CompareOperator.Like)   ' KAMIL: compile check CompareOperator.Like
    If notSelfOrUnlinked <> "" Then w = f.AndRelation(w, notSelfOrUnlinked)
    If Session.Source().Exists("ADSAccount", w) Then Return False

    ' 4c. CentralAccount of other identities
    w = f.Comparison("CentralAccount", name, ValType.String)
    If notSelf <> "" Then w = f.AndRelation(w, notSelf)
    If Session.Source().Exists("Person", w) Then Return False

    ' 4d. Leaver archive: account name or UPN prefix of a deleted leaver
    w = f.OrRelation(f.Comparison("CCC_AccountName", name, ValType.String), _
                     f.Comparison("CCC_UserPrincipalName", name & "@%", ValType.String, CompareOperator.Like))
    If Not String.IsNullOrEmpty(personnelNumber) Then
        w = f.AndRelation("(" & w & ")", _
                "(CCC_PersonnelNumber IS NULL OR " & _
                f.Comparison("CCC_PersonnelNumber", personnelNumber, ValType.String, CompareOperator.NotEqual) & ")")
    End If
    If Session.Source().Exists("CCCLeaverArchive", w) Then Return False

    ' 4e. Entra ID: alias (MailNickName) and UPN prefix
    '     (MailNickName is char(256) - SQL '=' ignores the trailing blanks)
    w = f.OrRelation(f.Comparison("MailNickName", name, ValType.String), _
                     f.Comparison("UserPrincipalName", name & "@%", ValType.String, CompareOperator.Like))
    If notSelfOrUnlinked <> "" Then w = f.AndRelation("(" & w & ")", notSelfOrUnlinked)
    If Session.Source().Exists("AADUser", w) Then Return False

    Return True
End Function
