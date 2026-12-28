#If Not SCRIPTDEBUGGER Then
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Collections.Generic
#End If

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
