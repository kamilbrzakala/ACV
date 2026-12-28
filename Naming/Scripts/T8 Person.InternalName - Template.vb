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
