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
