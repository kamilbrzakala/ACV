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
