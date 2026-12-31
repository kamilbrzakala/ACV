# ==============================================================================
# Build-Option3.ps1 - option 3: editors change identities directly in the Web Portal (OneIM_DEV only)
# Creates the editor role, the permissions group and two test identities. The portal condition
# (Administration Portal, "Identities which can be edited by the current user") is set by hand, see README.
# Can be run again.
# ==============================================================================
$ErrorActionPreference = 'Stop'
. "$env:USERPROFILE\Documents\Claude\OneIdentity\Tools\Connect-OneIMLab.ps1" -Dev
if ([string](Get-EntityColumnValue -Entity @(Get-Entity -Type DialogDatabase -Filter "IsMainDatabase = 1")[0] -Column ConnectionString) -notmatch 'OneIM_DEV') { Remove-IdentityManagerSession; throw 'Stopped: this is not the OneIM_DEV database. Nothing was changed.' }
$src = Join-Path $PSScriptRoot 'Scripts'
function Q($s) { $s.Replace("'", "''") }
# find by filter, else create; returns the reloaded entity
function Ensure($Type, $Filter, $Props, [switch]$NoUpdate) {
    $e = @(Get-Entity -Type $Type -Filter $Filter)
    if ($e.Count -gt 1) { throw "$Type : more than one match for $Filter" }
    if ($e.Count -eq 1) {
        $chg = @{}   # write only what differs; some columns are read-only after creation
        if (-not $NoUpdate) { foreach ($k in $Props.Keys) {
            try { $cur = [string](Get-EntityColumnValue -Entity $e[0] -Column $k -ErrorAction Stop) } catch { continue }   # not visible in this state: leave alone
            if (($cur -replace "`r", '') -cne ([string]$Props[$k] -replace "`r", '')) { $chg[$k] = $Props[$k] } } }
        if ($chg.Count) { $null = Set-Entity -Type $Type -Identity $e[0].XObjectKey -Properties $chg }
        Write-Host "  = $Type  $Filter  changed: $($chg.Keys -join ',')"; return @(Get-Entity -Type $Type -Filter $Filter)[0]
    }
    $null = New-Entity -Type $Type -Properties $Props
    $n = @(Get-Entity -Type $Type -Filter $Filter)
    if ($n.Count -ne 1) { throw "$Type : not found after insert: $Filter" }
    Write-Host "  + $Type  $Filter"; return $n[0]
}
function ColUid($t, $c) { $tb = @(Get-Entity -Type DialogTable -Filter "TableName='$t'")[0]; @(Get-Entity -Type DialogColumn -Filter "UID_DialogTable='$($tb.UID_DialogTable)' and ColumnName='$c'")[0].UID_DialogColumn }


$rule = ([IO.File]::ReadAllText("$src\Scope_Rule.sql")).TrimEnd().Replace('@EDITOR@', "'%UserUID%'").Replace('Custom\Identity data editors\%', 'Custom\Identity company editors\%')
$tPerson = 'QER-T-Person'

Write-Host '1 permissions group'
$g = Ensure DialogGroup "GroupName='CCC_IdentityEdit_Company'" @{ GroupName='CCC_IdentityEdit_Company'; Description='Option 3: edit phone, mobile phone and room of identities of the assigned companies'; IsRoleBasedOnly=$true }
$null = Ensure DialogTableGroupRight "UID_DialogGroup='$($g.UID_DialogGroup)' and UID_DialogTable='$tPerson'" @{ UID_DialogGroup=$g.UID_DialogGroup; UID_DialogTable=$tPerson; CanSee=$true; CanEdit=$true; SelectWhereClause=$rule; UpdateWhereClause=$rule }
foreach ($c in 'Phone','PhoneMobile','Room') { $u = ColUid Person $c
    $null = Ensure DialogColumnGroupRight "UID_DialogGroup='$($g.UID_DialogGroup)' and UID_DialogColumn='$u'" @{ UID_DialogGroup=$g.UID_DialogGroup; UID_DialogColumn=$u; CanSee=$true; CanEdit=$true } }

# program function that shows the page for all identities (identity administrators) in the portal
$fm = @(Get-Entity -Type QBMFeature -Filter "Ident_DialogFeature='Portal_UI_PersonAdmin'")[0]
$null = Ensure DialogGroupHasFeature "UID_DialogGroup='$($g.UID_DialogGroup)' and UID_DialogFeature='$($fm.UID_DialogFeature)'" @{ UID_DialogGroup=$g.UID_DialogGroup; UID_DialogFeature=$fm.UID_DialogFeature } -NoUpdate

Write-Host '2 application role with companies'
$rp = Ensure AERole "FullPath='Custom\Identity company editors'" @{ Ident_AERole='Identity company editors'; UID_ParentAERole='QER-AEROLE-CUSTOMADMIN'; Description='Option 3. Parent of the roles that edit identities directly in the Web Portal.' }
$r = Ensure AERole "FullPath='Custom\Identity company editors\Flexso company editors'" @{ Ident_AERole='Flexso company editors'; UID_ParentAERole=$rp.UID_AERole; UID_DialogGroup=$g.UID_DialogGroup; Description='Option 3. May edit identities of the companies assigned as extended properties.' }
foreach ($c in 'AMAZON','GOOGLE') {
    $x = @(Get-Entity -Type ExtendedAttribute -Filter "Ident_ExtendedAttribute='$c' and UID_ExtendedAttributeGroup in (select UID_ExtendedAttributeGroup from ExtendedAttributeGroup where Ident_ExtendedAttributeGroup='Identity editor companies')")[0]
    $null = Ensure ObjectHasExtendedAttribute "UID_ExtendedAttribute='$($x.UID_ExtendedAttribute)' and ObjectKeyOfObject='$(Q $r.XObjectKey)'" @{ UID_ExtendedAttribute=$x.UID_ExtendedAttribute; ObjectKeyOfObject=$r.XObjectKey } -NoUpdate }

Write-Host '3 test identity'
$fl = @(Get-Entity -Type FirmPartner -Filter "Ident_FirmPartner='FLEXSO'")[0].UID_FirmPartner
foreach ($p in @{ L='CompanyEditor'; R=$r }) {
    $e = Ensure Person "FirstName='PoC' and LastName='$($p.L)'" @{ FirstName='PoC'; LastName=$p.L; UID_FirmPartner=$fl; UID_PersonHead='a9743459-8ef0-426f-a772-c342b5b21f33' } -NoUpdate
    $null = Ensure PersonInAERole "UID_Person='$($e.UID_Person)' and UID_AERole='$($p.R.UID_AERole)'" @{ UID_Person=$e.UID_Person; UID_AERole=$p.R.UID_AERole } -NoUpdate
    "$($p.L) $($e.CentralAccount) $($e.UID_Person)" }
Remove-IdentityManagerSession
'BUILD OPTION 3 DONE'