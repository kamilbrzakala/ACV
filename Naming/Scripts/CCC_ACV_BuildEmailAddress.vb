#If Not SCRIPTDEBUGGER Then
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Collections.Generic
#End If

' ------------------------------------------------------------------------------
' 9. CCC_ACV_BuildEmailAddress  -> firstname.lastname@domain
'    Independent of the account name and of WHEN it is called: it always builds
'    the address from the current names. Whether it runs on a name change is
'    decided only in the Person.DefaultEmailAddress template.
'    onCollision = "Digit" (default, AFAS joiners - design 3.5): jan.peeters2@
'    onCollision = "Empty" (onboarding by request): return "" so the template never
'                  throws inside the Web Portal form; the requester fills the address
'                  and the Person OnSaving script rejects it if it is already in use.
'                  (same pattern as CCC_VI_BuildEmailAddress v7 at the other customer)
' ------------------------------------------------------------------------------
Public Function CCC_ACV_BuildEmailAddress(ByVal person As IEntity, ByVal domain As String, _
        Optional ByVal onCollision As String = "Digit") As String

    If String.IsNullOrEmpty(domain) Then Return String.Empty

    ' KAMIL: keep hyphens of double-barrelled names in the e-mail? (jan.peeters-claes@)
    Dim keepHyphen As Boolean = _
        Connection.GetConfigParm("Custom\ACV\Naming\MailKeepHyphen") = "1"

    ' KAMIL: legal first name or roepnaam (OP-14) - FirstName is used here
    Dim f As String = CCC_ACV_NormaliseNamePart(person.GetValue("FirstName").String, keepHyphen)
    Dim l As String = CCC_ACV_NormaliseNamePart(person.GetValue("LastName").String, keepHyphen)
    If f = "" OrElse l = "" Then Return String.Empty

    Dim f2 As ISqlFormatter = Session.SqlFormatter
    Dim uidPerson As String = person.GetValue("UID_Person").String
    Dim personnelNumber As String = person.GetValue("PersonnelNumber").String
    Dim dom As String = domain.TrimStart("@"c).ToLowerInvariant()

    ' Rejoiner: give the archived address back when it is still free
    ' (it is NOT free as long as the old shared mailbox still holds it, LE-03)   ' KAMIL: K-21
    If personnelNumber <> "" Then
        Dim archivedMail As String = String.Empty
        If Session.Source().TryGetSingleValue(Of String)( _
                Query.From("CCCLeaverArchive") _
                     .Where(f2.AndRelation(f2.Comparison("CCC_PersonnelNumber", personnelNumber, ValType.String), _
                                           f2.Comparison("CCC_EmailAddress", "", ValType.String, CompareOperator.NotEqual))) _
                     .OrderBy("CCC_DeletedDate DESC").Select("CCC_EmailAddress"), _
                archivedMail) Then
            If archivedMail <> "" AndAlso archivedMail.EndsWith("@" & dom) _
               AndAlso CCC_ACV_IsMailFree(archivedMail, uidPerson, personnelNumber) Then
                Return archivedMail
            End If
        End If
    End If

    Dim candidate As String = String.Format("{0}.{1}@{2}", f, l, dom)
    If CCC_ACV_IsMailFree(candidate, uidPerson, personnelNumber) Then Return candidate

    ' request onboarding: no automatic digit, no exception
    If String.Equals(onCollision, "Empty", StringComparison.OrdinalIgnoreCase) Then Return String.Empty

    For i As Integer = 2 To 99
        candidate = String.Format("{0}.{1}{2}@{3}", f, l, i, dom)
        If CCC_ACV_IsMailFree(candidate, uidPerson, personnelNumber) Then Return candidate
    Next

    Throw New ViException(String.Format("No free e-mail address found for '{0}.{1}@{2}'.", f, l, dom), _
                          ExceptionRelevance.EndUser)
End Function
