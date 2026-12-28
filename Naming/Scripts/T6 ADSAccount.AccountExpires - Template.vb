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
