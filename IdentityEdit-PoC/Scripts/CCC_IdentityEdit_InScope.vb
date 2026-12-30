#If Not SCRIPTDEBUGGER Then
Imports System.Collections.Generic
#End If

' Identity edit request (proof of concept)
' Which identities may an editor change?
'   - the editor is a member of an application role below Custom\Identity data editors
'   - companies are assigned to that role as extended properties (property group
'     "Identity editor companies", property name = name of the company, FirmPartner)
'   - the identity belongs to one of these companies (Person.UID_FirmPartner)
' The rule text comes from Scope_Rule.sql. Build-IdentityEditPoC.ps1 puts the same text into
' this script, the identity picker of the form and the approval step.
Public Function CCC_IdentityEdit_ScopeWhere(ByVal uidEditor As String) As String
	If String.IsNullOrWhiteSpace(uidEditor) Then Return "1 = 0"
	Return "@RULE_VB@".Replace("@EDITOR@", Connection.SqlFormatter.FormatValue(uidEditor, ValType.String))
End Function

' True when the editor may change the target identity
Public Function CCC_IdentityEdit_InScope(ByVal uidTarget As String, ByVal uidEditor As String) As Boolean
	If String.IsNullOrWhiteSpace(uidTarget) OrElse String.IsNullOrWhiteSpace(uidEditor) Then Return False
	Dim f As ISqlFormatter = Connection.SqlFormatter
	Return Session.Source().Exists("Person", _
		f.AndRelation(f.UidComparison("UID_Person", uidTarget), CCC_IdentityEdit_ScopeWhere(uidEditor)))
End Function
