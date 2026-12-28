#If Not SCRIPTDEBUGGER Then
Imports System.Text
Imports System.Text.RegularExpressions
Imports System.Collections.Generic
#End If

' ------------------------------------------------------------------------------
' 7. CCC_ACV_GetEmployerNaming  - UPN suffix / mail domain per employer (OP-13)
'    what = "UPNSuffix" | "MailDomain"
'    The employer is Person.UID_FirmPartner (AFAS CompanyCode, mapped in the
'    CCCperson -> Person sync); the caller passes it. The values are two OOTB
'    FirmPartner columns, maintained in Manager by the IAM team (AC-07):
'        FirmPartner.FirmPartnerURL (UPN suffix), FirmPartner.EMail (mail domain)
'    Empty -> fallback config parameter:
'        mail domain -> Custom\ACV\Naming\DefaultMailDomain
'        UPN suffix  -> Custom\ACV\Naming\DefaultUPNSuffix
' ------------------------------------------------------------------------------
Public Function CCC_ACV_GetEmployerNaming(ByVal uidFirmPartner As String, ByVal what As String) As String

    ' The caller passes UID_FirmPartner from the entity in memory: on a new Person
    ' (AFAS insert) the row is not in the database yet, so it cannot be read here.
    Dim f As ISqlFormatter = Session.SqlFormatter
    Dim result As String = String.Empty
    ' OOTB FirmPartner columns re-used (no schema extension, decided 17/12/2026):
    '   UPN suffix  -> FirmPartner.FirmPartnerURL  e.g. "acv-csc.be"
    '   mail domain -> FirmPartner.EMail           e.g. "@acv-csc.be" (leading @ is removed)
    Dim col As String = If(what = "UPNSuffix", "FirmPartnerURL", "EMail")

    If Not String.IsNullOrEmpty(uidFirmPartner) Then
        Session.Source().TryGetSingleValue(Of String)( _
            Query.From("FirmPartner").Where(f.UidComparison("UID_FirmPartner", uidFirmPartner)).Select(col), _
            result)
    End If

    If String.IsNullOrEmpty(result) Then
        result = Connection.GetConfigParm(If(what = "UPNSuffix", _
                    "Custom\ACV\Naming\DefaultUPNSuffix", "Custom\ACV\Naming\DefaultMailDomain"))
    End If
    Return If(result, "").TrimStart("@"c).ToLowerInvariant()
End Function
