' Written only when the editor changed the value. An emptied field clears the property.
Dim oldValue As String = Convert.ToString(values("pOld@COL@"))
Dim newValue As String = Convert.ToString(values("pNew@COL@"))
If Not String.Equals(oldValue, newValue) Then Value = newValue
