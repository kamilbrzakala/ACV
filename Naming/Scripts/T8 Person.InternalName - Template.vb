' ------------------------------------------------------------------------------
' T8. Person.InternalName - Template  (customer display-name rule, single source)
'     ACV-CSC rule: FirstName LastName (the OOTB format "LastName, FirstName" is
'     replaced). ADSAccount.DisplayName (T5) and AADUser.DisplayName (T9) take this
'     value through the manage level, so the rule lives in one place.
'     Set when the identity is created; on a later name change recalculated only
'     when Custom\ACV\Naming\RecalculateDisplayNameOnNameChange is ticked.
'     Value typed by hand: kept while the switch is unticked; with the switch ticked
'     the next name change overwrites it (the OOTB guard covers only that save; K-32).
'     No FULLSYNC guard: AFAS name changes arrive through the synchronization.
' ------------------------------------------------------------------------------
If Not Entity.Columns.Item("InternalName").ChangeLevels.Get(0) _
    AndAlso CStr($Lastname$) <> "" AndAlso CStr($Firstname$) <> "" Then

    Dim recalcInParm As String = Connection.GetConfigParm("Custom\ACV\Naming\RecalculateDisplayNameOnNameChange")
    Dim recalcIn As Boolean = Not String.IsNullOrEmpty(recalcInParm) AndAlso recalcInParm.Trim() <> "0"

    If Not $[IsLoaded]:Bool$ OrElse CStr($InternalName[o]$) = "" OrElse recalcIn Then
        ' KAMIL: admin identities (K-19) - e.g. "Jan Peeters (adm)"?
        Value = (CStr($Firstname$).Trim() & " " & CStr($Lastname$).Trim()).Trim()
    End If
End If
