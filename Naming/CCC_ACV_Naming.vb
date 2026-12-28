' ==============================================================================
' ACV-CSC naming library (DialogScripts) - DRAFT v0.2 (17/12/2026), NOT COMPILED YET
' Author  : Kamil Brzakala / Resilient Security
' Source  : Solution Design v0.3 section 3.5 (AT-01, AT-02), 3.4.6 (LE-07), DD-09, DD-13, DD-20
' Reuses  : CCC_StripDiacritics (existing)
' Lines marked  ' KAMIL:  need a decision or a compile/test check.
' ==============================================================================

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


' ------------------------------------------------------------------------------
' 5. CCC_ACV_BuildAccountName  -> full account name (prefix included)
'    Used by the Person.CentralAccount template AND by request forms.
'
'    accountType (optional) - "" = derive from the identity:
'        STD  internal standard      -> japeet
'        EXT  external standard      -> ext-japeet
'        ADM  admin (sub-identity)   -> adm-japeet / axt-japeet (prefix from main identity)
'        AXT  same as ADM, forced external
'        PAM  pam- account           -> pam-japeet (only if ACV wants OIM to request pam-, see design 2.3)
'        SVC  service account        -> requestedName, validated, never calculated
'    requestedName (optional) - name typed in a request form (SVC, or PAM without main identity)
' ------------------------------------------------------------------------------
Public Function CCC_ACV_BuildAccountName(ByVal person As IEntity, _
        Optional ByVal accountType As String = "", _
        Optional ByVal requestedName As String = "") As String

    Dim f As ISqlFormatter = Session.SqlFormatter
    Dim uidPerson As String = person.GetValue("UID_Person").String
    Dim identityType As String = person.GetValue("IdentityType").String
    Dim isExternal As Boolean = person.GetValue("IsExternal").Bool
    Dim personnelNumber As String = person.GetValue("PersonnelNumber").String

    ' --- 5.1 account type -----------------------------------------------------
    If String.IsNullOrEmpty(accountType) Then
        Select Case identityType
            Case "Admin"
                accountType = "ADM"
            ' IdentityType values on TEST (checked 23/12/2026): Primary, Organizational, Admin,
            ' Sponsored, Shared, Service, Machine, Personal Account (custom)
            Case "Service", "Organizational", "Machine"
                accountType = "SVC"                   ' typed, validated, never calculated
            Case "Sponsored"
                accountType = "EXT"                   ' OIM-registered external (ID-03) -> ext-
            Case Else                                 ' Primary, Shared, Personal Account   ' KAMIL: K-25
                accountType = If(isExternal, "EXT", "STD")
        End Select
    End If
    accountType = accountType.ToUpperInvariant()

    Select Case accountType

        ' --- 5.2 service account: entered, validated, never calculated ----------
        Case "SVC"
            Dim svc As String = If(requestedName, "").Trim().ToLowerInvariant()
            If Not Regex.IsMatch(svc, "^svc_[a-z0-9]+_[a-z0-9]+$") Then
                Throw New ViException(String.Format("'{0}' does not follow svc_[application]_[function].", svc), _
                                      ExceptionRelevance.EndUser)
            End If
            If Not CCC_ACV_IsAccountNameFree(svc, uidPerson, personnelNumber) Then
                Throw New ViException(String.Format("Account name '{0}' is already in use or reserved.", svc), _
                                      ExceptionRelevance.EndUser)
            End If
            Return svc

        ' --- 5.3 admin / PAM: name part taken from the main identity -----------
        Case "ADM", "AXT", "PAM"
            Dim mainAccount As String = String.Empty
            Dim mainIsExternal As Boolean = isExternal
            Dim uidMain As String = person.GetValue("UID_PersonMasterIdentity").String

            If uidMain <> "" Then
                Dim main As IEntity = Session.Source().Get( _
                    Query.From("Person").Where(f.UidComparison("UID_Person", uidMain)) _
                         .Select("CentralAccount", "IsExternal", "PersonnelNumber"))
                mainAccount = main.GetValue("CentralAccount").String
                mainIsExternal = main.GetValue("IsExternal").Bool
                ' admin sub-identities have no own employee number: use the main one,
                ' so the leaver archive row of the person's own old adm-/axt- name is excluded
                If personnelNumber = "" Then personnelNumber = main.GetValue("PersonnelNumber").String
            End If

            Dim prefix As String
            If accountType = "PAM" Then
                prefix = "pam-"
            ElseIf accountType = "AXT" OrElse mainIsExternal Then
                prefix = "axt-"
            Else
                prefix = "adm-"
            End If

            Dim candidate As String
            If mainAccount <> "" Then
                ' japeet2 -> adm-japeet2 (never recalculated)
                candidate = prefix & CCC_ACV_StripAccountPrefix(mainAccount)
            ElseIf accountType = "PAM" AndAlso Not String.IsNullOrEmpty(requestedName) Then
                candidate = requestedName.Trim().ToLowerInvariant()
                If Not Regex.IsMatch(candidate, "^pam-[a-z0-9]+$") Then
                    Throw New ViException(String.Format("'{0}' is not a valid pam- account name.", candidate), _
                                          ExceptionRelevance.EndUser)
                End If
            Else
                Throw New ViException("Admin/PAM account: the main identity has no account name yet.", _
                                      ExceptionRelevance.EndUser)
            End If

            ' KAMIL: if adm-<name> is already taken by somebody else (should not happen, the
            '        main name is unique) we stop and let the IAM team decide instead of
            '        generating adm-japeet22.
            If Not CCC_ACV_IsAccountNameFree(candidate, uidPerson, personnelNumber) Then
                Throw New ViException(String.Format("Account name '{0}' is already in use or reserved.", candidate), _
                                      ExceptionRelevance.EndUser)
            End If
            Return candidate

        ' --- 5.4 standard internal / external ---------------------------------
        Case "STD", "EXT"
            Dim prefix As String = If(accountType = "EXT", "ext-", "")

            ' Rejoiner (LE-07): the account name of a deleted leaver with the SAME
            ' personnel number is given back (most recent deletion first).
            ' Normal rejoin (identity and CentralAccount still in OIM) never gets here:
            ' the template only runs while CentralAccount is empty.
            If personnelNumber <> "" Then
                ' only archive rows of the same account type: no adm-/axt-/pam-/svc_,
                ' and ext- only for an external (newest deletion first)
                Dim wArc As String = f.Comparison("CCC_PersonnelNumber", personnelNumber, ValType.String)
                For Each p As String In New String() {"adm-", "axt-", "pam-", "svc_"}
                    wArc = f.AndRelation(wArc, "CCC_AccountName NOT LIKE " & f.FormatValue(p & "%", ValType.String))
                Next
                If prefix = "" Then
                    wArc = f.AndRelation(wArc, "CCC_AccountName NOT LIKE " & f.FormatValue("ext-%", ValType.String))
                Else
                    wArc = f.AndRelation(wArc, f.Comparison("CCC_AccountName", prefix & "%", ValType.String, CompareOperator.Like))
                End If

                Dim archived As String = String.Empty
                If Session.Source().TryGetSingleValue(Of String)( _
                        Query.From("CCCLeaverArchive").Where(wArc) _
                             .OrderBy("CCC_DeletedDate DESC").Select("CCC_AccountName"), _
                        archived) Then
                    If archived <> "" AndAlso CCC_ACV_IsAccountNameFree(archived, uidPerson, personnelNumber) Then
                        Return archived.ToLowerInvariant()
                    End If
                End If
            End If

            ' Particles (van, de ...) are already part of LastName (design 3.5)
            Dim namePart As String = CCC_ACV_BuildNamePart( _
                    person.GetValue("FirstName").String, _
                    person.GetValue("LastName").String)

            Dim candidate As String = prefix & namePart
            If CCC_ACV_IsAccountNameFree(candidate, uidPerson, personnelNumber) Then Return candidate

            ' collision: japeet -> japeet2, japeet3 ... (no "1")
            For i As Integer = 2 To 99
                candidate = prefix & namePart & i.ToString()
                If CCC_ACV_IsAccountNameFree(candidate, uidPerson, personnelNumber) Then Return candidate
            Next

            Throw New ViException(String.Format("No free account name found for '{0}'.", namePart), _
                                  ExceptionRelevance.EndUser)

        Case Else
            Throw New ViException(String.Format("CCC_ACV_BuildAccountName: unknown account type '{0}'.", accountType), _
                                  ExceptionRelevance.EndUser)
    End Select
End Function


' ------------------------------------------------------------------------------
' 6. (removed 18/12/2026) CCCLeaverArchive is filled by the process
'    CCC_ADSAccount_ArchiveOnDelete (ADSAccount DELETE, HandleObjectComponent | Insert),
'    see CCC_ADSAccount_ArchiveOnDelete.xml - no script needed.
' ------------------------------------------------------------------------------


' ------------------------------------------------------------------------------
' 7. CCC_ACV_GetEmployerNaming  - UPN suffix / mail domain per employer (OP-13)
'    what = "UPNSuffix" | "MailDomain"
'    The employer is Person.UID_FirmPartner (AFAS CompanyCode, mapped in the
'    CCCperson -> Person sync); the caller passes it. The values are two OOTB
'    FirmPartner columns, maintained in Manager by the IAM team (AC-07):
'        FirmPartner.FirmPartnerURL (UPN suffix), FirmPartner.EMail (mail domain)
'    Empty -> fallback config parameter:
'        mail domain -> Custom\ACV\Naming\DefaultMailDomain
'        UPN suffix  -> Custom\ACV\Naming\DefaultUPNSuffix
' ------------------------------------------------------------------------------
Public Function CCC_ACV_GetEmployerNaming(ByVal uidFirmPartner As String, ByVal what As String) As String

    ' The caller passes UID_FirmPartner from the entity in memory: on a new Person
    ' (AFAS insert) the row is not in the database yet, so it cannot be read here.
    Dim f As ISqlFormatter = Session.SqlFormatter
    Dim result As String = String.Empty
    ' OOTB FirmPartner columns re-used (no schema extension, decided 17/12/2026):
    '   UPN suffix  -> FirmPartner.FirmPartnerURL  e.g. "acv-csc.be"
    '   mail domain -> FirmPartner.EMail           e.g. "@acv-csc.be" (leading @ is removed)
    Dim col As String = If(what = "UPNSuffix", "FirmPartnerURL", "EMail")

    If Not String.IsNullOrEmpty(uidFirmPartner) Then
        Session.Source().TryGetSingleValue(Of String)( _
            Query.From("FirmPartner").Where(f.UidComparison("UID_FirmPartner", uidFirmPartner)).Select(col), _
            result)
    End If

    If String.IsNullOrEmpty(result) Then
        result = Connection.GetConfigParm(If(what = "UPNSuffix", _
                    "Custom\ACV\Naming\DefaultUPNSuffix", "Custom\ACV\Naming\DefaultMailDomain"))
    End If
    Return If(result, "").TrimStart("@"c).ToLowerInvariant()
End Function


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


' ------------------------------------------------------------------------------
' 9. CCC_ACV_BuildEmailAddress  -> firstname.lastname@domain
'    Independent of the account name and of WHEN it is called: it always builds
'    the address from the current names. Whether it runs on a name change is
'    decided only in the Person.DefaultEmailAddress template.
'    onCollision = "Digit" (default, AFAS joiners - design 3.5): jan.peeters2@
'    onCollision = "Empty" (onboarding by request): return "" so the template never
'                  throws inside the Web Portal form; the requester fills the address
'                  and the Person OnSaving script rejects it if it is already in use.
'                  (same pattern as CCC_VI_BuildEmailAddress v7 at the other customer)
' ------------------------------------------------------------------------------
Public Function CCC_ACV_BuildEmailAddress(ByVal person As IEntity, ByVal domain As String, _
        Optional ByVal onCollision As String = "Digit") As String

    If String.IsNullOrEmpty(domain) Then Return String.Empty

    ' KAMIL: keep hyphens of double-barrelled names in the e-mail? (jan.peeters-claes@)
    Dim keepHyphen As Boolean = _
        Connection.GetConfigParm("Custom\ACV\Naming\MailKeepHyphen") = "1"

    ' KAMIL: legal first name or roepnaam (OP-14) - FirstName is used here
    Dim f As String = CCC_ACV_NormaliseNamePart(person.GetValue("FirstName").String, keepHyphen)
    Dim l As String = CCC_ACV_NormaliseNamePart(person.GetValue("LastName").String, keepHyphen)
    If f = "" OrElse l = "" Then Return String.Empty

    Dim f2 As ISqlFormatter = Session.SqlFormatter
    Dim uidPerson As String = person.GetValue("UID_Person").String
    Dim personnelNumber As String = person.GetValue("PersonnelNumber").String
    Dim dom As String = domain.TrimStart("@"c).ToLowerInvariant()

    ' Rejoiner: give the archived address back when it is still free
    ' (it is NOT free as long as the old shared mailbox still holds it, LE-03)   ' KAMIL: K-21
    If personnelNumber <> "" Then
        Dim archivedMail As String = String.Empty
        If Session.Source().TryGetSingleValue(Of String)( _
                Query.From("CCCLeaverArchive") _
                     .Where(f2.AndRelation(f2.Comparison("CCC_PersonnelNumber", personnelNumber, ValType.String), _
                                           f2.Comparison("CCC_EmailAddress", "", ValType.String, CompareOperator.NotEqual))) _
                     .OrderBy("CCC_DeletedDate DESC").Select("CCC_EmailAddress"), _
                archivedMail) Then
            If archivedMail <> "" AndAlso archivedMail.EndsWith("@" & dom) _
               AndAlso CCC_ACV_IsMailFree(archivedMail, uidPerson, personnelNumber) Then
                Return archivedMail
            End If
        End If
    End If

    Dim candidate As String = String.Format("{0}.{1}@{2}", f, l, dom)
    If CCC_ACV_IsMailFree(candidate, uidPerson, personnelNumber) Then Return candidate

    ' request onboarding: no automatic digit, no exception
    If String.Equals(onCollision, "Empty", StringComparison.OrdinalIgnoreCase) Then Return String.Empty

    For i As Integer = 2 To 99
        candidate = String.Format("{0}.{1}{2}@{3}", f, l, i, dom)
        If CCC_ACV_IsMailFree(candidate, uidPerson, personnelNumber) Then Return candidate
    Next

    Throw New ViException(String.Format("No free e-mail address found for '{0}.{1}@{2}'.", f, l, dom), _
                          ExceptionRelevance.EndUser)
End Function
