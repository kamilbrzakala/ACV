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
