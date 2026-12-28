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
