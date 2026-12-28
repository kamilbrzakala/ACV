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
