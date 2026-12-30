Dim number As String = Convert.ToString(Value)
If Not String.IsNullOrWhiteSpace(number) Then
	If Not System.Text.RegularExpressions.Regex.IsMatch(number, "^\+?[0-9 ()/.\-]{3,40}$") Then
		Throw New ViException(#LD("'{0}' is not a valid phone number.", number)#, ExceptionRelevance.EndUser)
	End If
End If
