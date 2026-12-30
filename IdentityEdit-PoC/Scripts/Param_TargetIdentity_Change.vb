' Fills the current and new value fields when an identity is picked.
' Not on initialization: a reloaded form must keep the values the editor typed.
If Not DbVal.ConvertTo(Of Boolean)(Variables("IsInit")) Then
	Dim uidTarget As String = Convert.ToString(Value)
	Dim phone As String = "", mobile As String = "", room As String = ""
	If Not String.IsNullOrWhiteSpace(uidTarget) Then
		Dim p As IEntity = Session.Source().Get("Person", uidTarget)
		phone = p.GetValue("Phone").String
		mobile = p.GetValue("PhoneMobile").String
		room = p.GetValue("Room").String
	End If
	ParameterSet("OldPhone").Value = phone
	ParameterSet("NewPhone").Value = phone
	ParameterSet("OldPhoneMobile").Value = mobile
	ParameterSet("NewPhoneMobile").Value = mobile
	ParameterSet("OldRoom").Value = room
	ParameterSet("NewRoom").Value = room
End If
