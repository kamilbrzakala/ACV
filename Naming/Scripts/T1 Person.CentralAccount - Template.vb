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
