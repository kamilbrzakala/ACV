' ==============================================================================
' ACV-CSC - column templates, formatting script and table script (DRAFT v0.2, 17/12/2026)
' Each block goes into Designer > Schema > <table> > <column> (or table scripts).
' ==============================================================================


' ------------------------------------------------------------------------------
' T1. Person.CentralAccount - Template  (replaces the QER default)
'     Full account name incl. prefix. SAMAccountName of the AD account takes it.
'     - calculated only while empty -> existing accounts are never renamed
'     - also runs during the AFAS import (FULLSYNC) when ImportSource = AFAS
'     - service / organisational identities: never calculated (typed or request form)
' ------------------------------------------------------------------------------
Dim importSource As String = $ImportSource$
If Not Entity.Columns.Item("CentralAccount").ChangeLevels.Get(0) _
    AndAlso String.IsNullOrEmpty(CStr(Value)) _
    AndAlso (Not CBool(Connection.Variables.Get("FULLSYNC")) OrElse importSource.StartsWith("AFAS")) Then

    ' dependencies for the template: $FirstName$ $LastName$ $IsExternal:Bool$ $UID_PersonMasterIdentity$
    Select Case $IdentityType$
        Case "Service", "Organizational", "Machine"
            ' never calculated - validated by the Person OnSaving script
        Case "Admin"
            If $UID_PersonMasterIdentity$ <> "" Then Value = CCC_ACV_BuildAccountName(Entity)
        Case Else
            If $FirstName$ <> "" AndAlso $LastName$ <> "" Then Value = CCC_ACV_BuildAccountName(Entity)
    End Select
End If


' ------------------------------------------------------------------------------
' T2. Person.CentralAccount - Formatting script
'     Character set and length only (the type-dependent rules are in the
'     OnSaving script, which can see the other columns).
' ------------------------------------------------------------------------------
If Not CBool(Connection.Variables("FULLSYNC")) Then
    Dim acc As String = Convert.ToString(Value)
    If acc.Length > 0 Then
        If acc.Length > 20 Then
            Throw New ViException(#LD("'{0}' is longer than 20 characters (sAMAccountName limit).", acc)#, ExceptionRelevance.EndUser)
        End If
        If Not System.Text.RegularExpressions.Regex.IsMatch(acc, "^[A-Za-z0-9_-]+$") Then
            Throw New ViException(#LD("'{0}' may only contain lowercase letters, digits, '-' and '_'.", acc)#, ExceptionRelevance.EndUser)
        End If
    End If
End If


' ------------------------------------------------------------------------------
' T3. Person.DefaultEmailAddress - Template
'     firstname.lastname@<mail domain of the employer>
'     The WHEN is decided here only; CCC_ACV_BuildEmailAddress just builds.
'     - new identity (value empty)          -> calculate
'     - name change (FirstName, LastName)   -> only if config parameter
'                                              Custom\ACV\Naming\RecalculateMailOnNameChange
'                                              is ticked (enabled); unticked -> never
'     - set by hand                         -> never overwritten
'     Admin / service identities get no e-mail address here.
' ------------------------------------------------------------------------------
' Ticked (enabled) parameter -> GetConfigParm returns its value; unticked -> "".
' Value "0" is treated as off as well, so ticked with 1 = on.
Dim recalcParm As String = Connection.GetConfigParm("Custom\ACV\Naming\RecalculateMailOnNameChange")
Dim RecalculateOnNameChange As Boolean = Not String.IsNullOrEmpty(recalcParm) AndAlso recalcParm.Trim() <> "0"

Dim importSourceMail As String = $ImportSource$
Dim isEmpty As Boolean = String.IsNullOrEmpty(CStr(Value))
Dim nameChanged As Boolean = $[IsLoaded]:Bool$ AndAlso _
        ($FirstName[o]$ <> $FirstName$ OrElse $LastName[o]$ <> $LastName$)

If Not Entity.Columns.Item("DefaultEmailAddress").ChangeLevels.Get(0) _
    AndAlso (isEmpty OrElse (RecalculateOnNameChange AndAlso nameChanged)) _
    AndAlso (Not CBool(Connection.Variables.Get("FULLSYNC")) OrElse importSourceMail.StartsWith("AFAS")) _
    AndAlso $IdentityType$ <> "Admin" AndAlso $IdentityType$ <> "Service" AndAlso $IdentityType$ <> "Organizational" _
    AndAlso $IdentityType$ <> "Machine" _
    AndAlso $FirstName$ <> "" AndAlso $LastName$ <> "" AndAlso $UID_Person$ <> "" Then

    Dim domain As String = CCC_ACV_GetEmployerNaming($UID_FirmPartner$, "MailDomain")
    ' AFAS joiner -> digit on collision; onboarding by request (portal) -> empty on collision
    Dim onCollision As String = If(importSourceMail.StartsWith("AFAS"), "Digit", "Empty")
    If domain <> "" Then
        Dim newMail As String = CCC_ACV_BuildEmailAddress(Entity, domain, onCollision)
        ' on a recalculation never replace a working address by an empty one
        If newMail <> "" OrElse isEmpty Then Value = newMail
    End If
End If


' ------------------------------------------------------------------------------
' T4. ADSAccount.UserPrincipalName - Template
'     <accountname>@<UPN suffix of the employer>; set once, never changed
'     (account names are never renamed - confirmed requirement - so the UPN is stable too)
' ------------------------------------------------------------------------------
If Not CBool(Variables("FULLSYNC")) AndAlso Not $[IsLoaded]:Bool$ _
    AndAlso $SAMAccountName$ <> "" AndAlso $UID_Person$ <> "" Then

    ' KAMIL: admin accounts - same suffix as the standard account?
    ' admin sub-identity: employer of the main identity
    Dim uidFirm As String = If($FK(UID_Person).UID_PersonMasterIdentity$ <> "", _
            $FK(UID_Person).FK(UID_PersonMasterIdentity).UID_FirmPartner$, $FK(UID_Person).UID_FirmPartner$)   ' KAMIL: compile check double FK
    Dim suffix As String = CCC_ACV_GetEmployerNaming(uidFirm, "UPNSuffix")
    ' K-26: lower case (CentralAccount is stored in upper case)
    If suffix <> "" Then Value = CStr($SAMAccountName$).ToLowerInvariant() & "@" & suffix.ToLowerInvariant()
End If


' ------------------------------------------------------------------------------
' T5. ADSAccount.DisplayName - Template
'     Linked account: takes Person.InternalName (T8, customer rule + recalculation
'     switch) according to the manage level of the account definition (OOTB pattern):
'       ITDataUsage  1 = update from the identity, -1 = only at creation, 0 = never.
'     Unlinked account: OOTB behaviour (GivenName Surname when the names change).
'     Not during synchronization (FULLSYNC): a value changed in AD is not overwritten.
' ------------------------------------------------------------------------------
If Not CBool(Variables("FULLSYNC")) Then
    If $UID_Person$ <> "" Then
        Dim dn As String = CStr($FK(UID_Person).InternalName$).Trim()
        If dn <> "" Then
            Select Case ($FK(UID_TSBBehavior).ITDataUsage:Int$)
                Case 0  ' do not get data from the identity
                Case -1 ' fill only when the account is created
                    If Not $[IsLoaded]:Bool$ Then Value = dn
                Case 1  ' update from the identity
                    Value = dn
            End Select
        End If
    ElseIf $GivenName[o]$ <> $GivenName$ OrElse $Surname[o]$ <> $Surname$ Then
        Dim dn As String = (CStr($GivenName$) & " " & CStr($Surname$)).Trim()
        If dn <> "" Then Value = dn
    End If
End If

' ------------------------------------------------------------------------------
' T6. ADSAccount.AccountExpires - Template
'     ext-/axt- and fixed-term contracts (Person.DateLastWorked, K-27). Admin accounts take the end date of
'     the main identity (ID-07). AD expires at the START of the date set, so
'     +1 day lets the person work on the last day D (DD-10).
' ------------------------------------------------------------------------------
If Not CBool(Variables("FULLSYNC")) Then
    Dim endDate As Date
    ' K-27 (Kamil): stays on Person.DateLastWorked (OOTB column for the account end)
    If $FK(UID_Person).UID_PersonMasterIdentity$ <> "" Then
        endDate = $FK(UID_Person).FK(UID_PersonMasterIdentity).DateLastWorked:Date$
    Else
        endDate = $FK(UID_Person).DateLastWorked:Date$
    End If

    If DbVal.IsEmpty(endDate, ValType.Date) Then
        Value = DbVal.MinDate        ' never expires
    Else
        Value = endDate.Date.AddDays(1)
    End If
End If


' ------------------------------------------------------------------------------
' T7. ADSAccount.SAMAccountName - Template  (OOTB template, ONE line changed, K-26)
'     The OOTB template copies Person.CentralAccount, which OneIM stores in upper case.
'     Only the last assignment changes:
'         OOTB:  Value = Acc
'         ACV:   Value = Acc.ToLowerInvariant()   ' K-26: AD logon name in lower case
'     Keep the rest of the OOTB template unchanged (re-check after a OneIM upgrade).
' ------------------------------------------------------------------------------

' ------------------------------------------------------------------------------
' S1. Person - OnSaving table script  -> REMOVED 24/12/2026 (K-29)
'     The CCC naming block refused identities created from AD during the initial
'     load (their AD account is not linked yet when the identity is saved) and
'     stopped request processes on a late e-mail collision. The checks now run
'     where the value is entered: request form properties (CCC_ACV_BuildEmailAddress,
'     CCC_ACV_IsMailFree, CCC_ACV_IsAccountNameFree; end date / sponsor / prefix /
'     svc_ rules) and the AFAS import validation. Person OnSaving is back to the
'     original customer code. Last version: Scripts\_removed\S1 Person - OnSaving table script.vb
' ------------------------------------------------------------------------------

' ------------------------------------------------------------------------------
' T8. Person.InternalName - Template  (customer display-name rule, single source)
'     ACV-CSC rule: FirstName LastName (the OOTB format "LastName, FirstName" is
'     replaced). ADSAccount.DisplayName (T5) and AADUser.DisplayName (T9) take this
'     value through the manage level, so the rule lives in one place.
'     Set when the identity is created; on a later name change recalculated only
'     when Custom\ACV\Naming\RecalculateDisplayNameOnNameChange is ticked.
'     Exceptions are kept (K-32): recalculated only while the stored value still equals
'     the old "FirstName LastName"; a value typed by hand or taken over from AD stays.
'     No FULLSYNC guard: AFAS name changes arrive through the synchronization.
' ------------------------------------------------------------------------------
If Not Entity.Columns.Item("InternalName").ChangeLevels.Get(0) _
    AndAlso CStr($Lastname$) <> "" AndAlso CStr($Firstname$) <> "" Then

    Dim recalcInParm As String = Connection.GetConfigParm("Custom\ACV\Naming\RecalculateDisplayNameOnNameChange")
    Dim recalcIn As Boolean = Not String.IsNullOrEmpty(recalcInParm) AndAlso recalcInParm.Trim() <> "0"

    ' Name change: only when the stored value is still the calculated one (K-32) - a value
    ' typed by hand or taken over from AD/MIM is an exception and is kept.
    Dim storedIn As String = CStr($InternalName[o]$).Trim()
    Dim oldCalcIn As String = (CStr($Firstname[o]$).Trim() & " " & CStr($Lastname[o]$).Trim()).Trim()

    If Not $[IsLoaded]:Bool$ OrElse storedIn = "" OrElse (recalcIn AndAlso storedIn = oldCalcIn) Then
        ' KAMIL: admin identities (K-19) - e.g. "Jan Peeters (adm)"?
        Value = (CStr($Firstname$).Trim() & " " & CStr($Lastname$).Trim()).Trim()
    End If
End If

' ------------------------------------------------------------------------------
' T9. AADUser.DisplayName - Template  (OOTB template, name source changed)
'     Linked Entra ID user: Person.InternalName (T8, customer rule + recalculation
'     switch) instead of GivenName Surname. Everything else is OOTB: manage level
'     (ITDataUsage), manual override, the OnPremisesSyncEnabled guard (users synced
'     from AD get their display name from AD, i.e. from ADSAccount.DisplayName / T5)
'     and the counter that keeps the name unique in the tenant.
'     Re-check after a OneIM upgrade.
' ------------------------------------------------------------------------------
If Not CBool(Connection.Variables("Fullsync")) AndAlso Not String.IsNullOrEmpty($UID_AADOrganization$) _
	AndAlso Not ($[IsLoaded]:Bool$ AndAlso $OnPremisesSyncEnabled:Bool$) Then
	
	' Create name in form firstname lastname if possible
	' if there is already a user with this name in this organization, append
	' a number

	Dim mnn = CStr(Value) 
	
	If Not Entity.Columns.Item("DisplayName").ChangeLevels.Get(0) _
			AndAlso ((Not $[IsLoaded]:Bool$ AndAlso ($FK(UID_TSBBehavior).ITDataUsage:Int$) < 1) _
					OrElse $FK(UID_TSBBehavior).ITDataUsage:Int$=1) Then
		
				'if the operator has not set the MailNickName manually
				'Unmanaged - only fill property initially)
				'fullmanaged - update property
		
				' ACV-CSC (T9): linked user takes Person.InternalName (customer rule, T8)
				If $UID_Person$ <> "" AndAlso CStr($FK(UID_Person).InternalName$).Trim() <> "" Then
					mnn = Left(CStr($FK(UID_Person).InternalName$).Trim(), 256)
				ElseIf ($GivenName$<>"" OrElse $Surname$<>"")  Then
					Dim strName = {$GivenName$, $Surname$}
					mnn = Left(String.Join(" ", strName.Where(Function(o) Not String.IsNullOrEmpty(o))), 256)
				ElseIf $MailNickName$<>"" Then
					mnn = $MailNickName$
				End If
				
	End If
	
	Dim objO3E as String = ""
	Dim f as ISqlFormatter = Connection.SqlFormatter
	
	If $DisplayName[o]$ <> mnn AndAlso mnn <> "" Then
		' make the name unique by appending a counter
		If Not $[IsLoaded]:Bool$ AndAlso Session.Source().Exists(	
						"QBMModuleDef", _
						f.UidComparison("UID_ModuleDef", "O3E-Moduledefinition", CompareOperator.Equal)) Then
			'ExchangeOnline is installed
			'get the UID of Exchange object assigned to this account
			
		    Dim myObj As IEntity = Nothing
	
			If Session.Source().TryGet(Query.From("O3EMailbox").Where(f.UidComparison("UID_AADUser", $UID_AADUser$)).SelectDisplays(), _
		                                                                                    EntityLoadType.Default, myObj) Then
	
		        objO3E =  myObj.GetValue("XObjectKey")
			ElseIf Session.Source().TryGet(Query.From("O3EMailUser").Where(f.UidComparison("UID_AADUser", $UID_AADUser$)).SelectDisplays(), _
		                                                                                    EntityLoadType.Default, myObj) Then
	
		        objO3E =  myObj.GetValue("XObjectKey")
				
			End If
		End If
		
		Dim i as Integer = 1
		Dim mnnNew = mnn
		
		Do While Session.Source().Exists(	
						"AADVElementName", _
						f.AndRelation( _
								f.UidComparison("XObjectKey", $XObjectKey$, CompareOperator.NotEqual), _
								f.UidComparison("XObjectKey", objO3E, CompareOperator.NotEqual), _
								f.UidComparison("UID_AADOrganization", $UID_AADOrganization$), _
								f.Comparison("DisplayName",mnnNew,ValType.String) _
						))

				If mnn.Length > 1024 - i.ToString().Length Then
					mnnNew = mnn.Substring(0, 1024-i.ToString().Length) & i.ToString()
				Else
					mnnNew = mnn & i.ToString()
				End If
				i = i + 1
		Loop

		Value = mnnNew

	End If
		
End If
