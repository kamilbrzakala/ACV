Dim uidTarget As String = Convert.ToString(Value)
If Not String.IsNullOrWhiteSpace(uidTarget) Then
	If Not CCC_IdentityEdit_InScope(uidTarget, Connection.User.Uid) Then
		Throw New ViException(#LD("You can only change identities of the companies you look after.")#, ExceptionRelevance.EndUser)
	End If
End If
