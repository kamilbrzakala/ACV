# ==============================================================================
# Build-IdentityEditPoC.ps1 - "Change identity data" IT Shop request (proof of concept)
# Target: OneIM_DEV only. Can be run again: existing objects are found by name and updated.
# Compile the database afterwards.
# ==============================================================================
$ErrorActionPreference = 'Stop'
. "$env:USERPROFILE\Documents\Claude\OneIdentity\Tools\Connect-OneIMLab.ps1" -Dev
if ([string](Get-EntityColumnValue -Entity @(Get-Entity -Type DialogDatabase -Filter "IsMainDatabase = 1")[0] -Column ConnectionString) -notmatch 'OneIM_DEV') { Remove-IdentityManagerSession; throw 'Stopped: this is not the OneIM_DEV database. Nothing was changed.' }
$src = Join-Path $PSScriptRoot 'Scripts'
function Src($f) { (Get-Content (Join-Path $src $f) -Raw -Encoding UTF8).TrimEnd() }
# one company rule (Scope_Rule.sql), used by the picker, the approval step, the script and the process
$rule = Src 'Scope_Rule.sql'
function Rule($text, $editor) { $text.Replace('@RULE@', $rule.Replace('@EDITOR@', $editor)) }
$ruleVb = ($rule -replace '\s+', ' ')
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

Write-Host '1 configuration parameter'
$cust = @(Get-Entity -Type DialogConfigParm -Filter "FullPath='Custom'")[0]
$p1 = Ensure DialogConfigParm "FullPath='Custom\IdentityEdit'" @{ UID_ParentConfigparm = $cust.UID_ConfigParm; ConfigParm = 'IdentityEdit'; Value = '1'; Enabled = $true; Description = 'Change identity data request (proof of concept)' }
$p2 = Ensure DialogConfigParm "FullPath='Custom\IdentityEdit\RequireApproval'" @{ UID_ParentConfigparm = $p1.UID_ConfigParm; ConfigParm = 'RequireApproval'; Value = '1'; Enabled = $true; Description = 'Set: change requests need approval by Custom\Identity data approvers. Not set: approved automatically after the company check.' } -NoUpdate

Write-Host '2 application roles'
$par = 'QER-AEROLE-CUSTOMADMIN'
$rEd = Ensure AERole "FullPath='Custom\Identity data editors'" @{ Ident_AERole = 'Identity data editors'; UID_ParentAERole = $par; Description = 'Parent of the editor roles. One role below it per editor group.' }
$rAp = Ensure AERole "FullPath='Custom\Identity data approvers'" @{ Ident_AERole = 'Identity data approvers'; UID_ParentAERole = $par; Description = 'Approve identity data changes when approval is required' }

$rFl = Ensure AERole "FullPath='Custom\Identity data editors\Flexso editors'" @{ Ident_AERole = 'Flexso editors'; UID_ParentAERole = $rEd.UID_AERole; Description = 'May request changes to identities of the companies assigned to this role as extended properties' }
# companies per role: extended property (name = company name) assigned to the application role
$rolesCompanies = @{ 'Flexso editors' = @('AMAZON', 'GOOGLE') }   # sample companies of the DEV system
$xg = Ensure ExtendedAttributeGroup "Ident_ExtendedAttributeGroup='Identity editor companies'" @{ Ident_ExtendedAttributeGroup = 'Identity editor companies'; Description = 'One property per company. Assign it to an application role below Custom\Identity data editors.' }
foreach ($c in $rolesCompanies['Flexso editors']) {
    $x = Ensure ExtendedAttribute "Ident_ExtendedAttribute='$(Q $c)' and UID_ExtendedAttributeGroup='$($xg.UID_ExtendedAttributeGroup)'" @{ Ident_ExtendedAttribute = $c; UID_ExtendedAttributeGroup = $xg.UID_ExtendedAttributeGroup }
    $null = Ensure ObjectHasExtendedAttribute "UID_ExtendedAttribute='$($x.UID_ExtendedAttribute)' and ObjectKeyOfObject='$(Q $rFl.XObjectKey)'" @{ UID_ExtendedAttribute = $x.UID_ExtendedAttribute; ObjectKeyOfObject = $rFl.XObjectKey } -NoUpdate
}

Write-Host '3 script'
$null = Ensure DialogScript "ScriptName='CCC_IdentityEdit_InScope'" @{ ScriptName = 'CCC_IdentityEdit_InScope'; ScriptCode = (Src 'CCC_IdentityEdit_InScope.vb').Replace('@RULE_VB@', $ruleVb); Description = 'Identity edit request: may this editor change this identity?' }

Write-Host '4 request form'
$cat = Ensure AccProductParamCategory "Ident_AccProductParamCategory='Change identity data'" @{ Ident_AccProductParamCategory = 'Change identity data'; IsOldStyle = $false }
$set = Ensure DialogParameterSet "ObjectKeyUsedBy='$(Q $cat.XObjectKey)'" @{ ObjectKeyUsedBy = $cat.XObjectKey; DisplayName = 'Change identity data'; Category = 'Request properties (AccProductParamCategory)' }
$phoneVal = Src 'Param_Phone_Validation.vb'
$ro = 'ParameterSet("{0}").IsReadOnly = True'
$params = @(
  @{ N='TargetIdentity'; D='Identity'; S='10'; M=1; X=@{ DataSourceType='Table'; UID_DialogColumnQuery=(ColUid Person UID_Person); QueryWhereClause=(Rule (Src 'Picker_Condition.sql') "'%useruid%'"); DataDisplayPattern='%InternalName% (%CentralAccount%)'; ValidationScript=(Src 'Param_TargetIdentity_Validation.vb'); OnPropertyChangedScript=(Src 'Param_TargetIdentity_Change.vb') } },
  @{ N='OldPhone';       D='Current phone';        S='20'; M=0; X=@{ OnPropertyChangedScript=($ro -f 'OldPhone') } },
  @{ N='NewPhone';       D='New phone';            S='21'; M=0; X=@{ ValidationScript=$phoneVal } },
  @{ N='OldPhoneMobile'; D='Current mobile phone'; S='30'; M=0; X=@{ OnPropertyChangedScript=($ro -f 'OldPhoneMobile') } },
  @{ N='NewPhoneMobile'; D='New mobile phone';     S='31'; M=0; X=@{ ValidationScript=$phoneVal } },
  @{ N='OldRoom';        D='Current room';         S='40'; M=0; X=@{ OnPropertyChangedScript=($ro -f 'OldRoom') } },
  @{ N='NewRoom';        D='New room';             S='41'; M=0; X=@{} }
)
foreach ($p in $params) {
    $h = @{ UID_DialogParameterSet=$set.UID_DialogParameterSet; ParameterName=$p.N; ParameterType='Query'; DisplayName=$p.D; SortOrder=$p.S; IsMandatory=$p.M; IsVisibleForChildren=1; IsOverridable=1 }
    foreach ($k in $p.X.Keys) { $h[$k] = $p.X[$k] }
    $null = Ensure DialogParameter "UID_DialogParameterSet='$($set.UID_DialogParameterSet)' and ParameterName='$($p.N)'" $h
}

Write-Host '5 approval workflow and policy'
$wf = Ensure PWODecisionSubMethod "Ident_PWODecisionSubMethod='Change identity data'" @{ Ident_PWODecisionSubMethod='Change identity data'; UsageArea='I'; Description='Company check, then optional approval' }
$w = $wf.UID_PWODecisionSubMethod
$steps = @(
  @{ L=0; N='Check editor and company'; P=1; G=0; R='QER-PWODecisionRule-CD'; X=@{ WhereClause=(Rule (Src 'Approval_ScopeCheck.sql') 'PersonWantsOrg.UID_PersonInserted'); CountApprover=0 } },
  @{ L=1; N='Approval not required?';   P=0; G=1; R='QER-PWODecisionRule-CD'; X=@{ WhereClause=(Src 'Approval_AutoApprove.sql'); CountApprover=0 } },
  @{ L=2; N='Identity data approver';   P=0; G=0; R='QER-PWODecisionRule-OR'; X=@{ ObjectKeyOfAssignedOrg=$rAp.XObjectKey; CountApprover=1 } }
)
# the workflow is validated on every save, so first create all levels, then link them
foreach ($s in $steps) {
    $h = @{ UID_PWODecisionSubMethod=$w; Ident_PWODecisionStep=$s.N; LevelNumber=$s.L; SubLevelNumber=0; UID_PWODecisionRule=$s.R; UsageArea='I' }
    foreach ($k in $s.X.Keys) { $h[$k] = $s.X[$k] }
    $null = Ensure PWODecisionStep "UID_PWODecisionSubMethod='$w' and Ident_PWODecisionStep='$(Q $s.N)'" $h -NoUpdate
}
foreach ($s in $steps) {
    $h = @{ UID_PWODecisionSubMethod=$w; Ident_PWODecisionStep=$s.N; LevelNumber=$s.L; SubLevelNumber=0; PositiveSteps=$s.P; NegativeSteps=$s.G; UID_PWODecisionRule=$s.R; UsageArea='I' }
    foreach ($k in $s.X.Keys) { $h[$k] = $s.X[$k] }
    $null = Ensure PWODecisionStep "UID_PWODecisionSubMethod='$w' and Ident_PWODecisionStep='$(Q $s.N)'" $h
}
$pol = Ensure PWODecisionMethod "Ident_PWODecisionMethod='Change identity data'" @{ Ident_PWODecisionMethod='Change identity data'; UsageArea='I'; UID_SubMethodOrderProduct=$w }

Write-Host '6 product'
$ag = Ensure AccProductGroup "Ident_AccProductGroup='Identity data'" @{ Ident_AccProductGroup = 'Identity data' }   # the portal shows only products with a service category
$acc = Ensure AccProduct "Ident_AccProduct='Change identity data'" @{ Ident_AccProduct='Change identity data'; Description='Request a change of phone, mobile phone or room for an identity of the companies you look after.'; UID_AccProductGroup=$ag.UID_AccProductGroup; UID_AccProductParamCategory=$cat.UID_AccProductParamCategory; UID_PWODecisionMethod=$pol.UID_PWODecisionMethod }
$res = Ensure QERReuse "Ident_QERReuse='Change identity data'" @{ Ident_QERReuse='Change identity data'; IsForITShop=$true; IsITShopOnly=$true; UID_AccProduct=$acc.UID_AccProduct }

Write-Host '7 shop'
$sh = Ensure ITShopOrg "Ident_Org='Identity maintenance' and ITShopInfo='SH'" @{ Ident_Org='Identity maintenance'; ITShopInfo='SH' }
$bo = Ensure ITShopOrg "Ident_Org='Identity data' and UID_ParentITShopOrg='$($sh.UID_ITShopOrg)'" @{ Ident_Org='Identity data'; ITShopInfo='BO'; UID_ParentITShopOrg=$sh.UID_ITShopOrg }
$cu = Ensure ITShopOrg "Ident_Org='Identity data editors' and UID_ParentITShopOrg='$($sh.UID_ITShopOrg)'" @{ Ident_Org='Identity data editors'; ITShopInfo='CU'; UID_ParentITShopOrg=$sh.UID_ITShopOrg }
$null = Ensure ITShopOrgHasQERReuse "UID_ITShopOrg='$($bo.UID_ITShopOrg)' and UID_QERReuse='$($res.UID_QERReuse)'" @{ UID_ITShopOrg=$bo.UID_ITShopOrg; UID_QERReuse=$res.UID_QERReuse } -NoUpdate
$dynWhere = "exists (select 1 from PersonInAERole r join AERole a on a.UID_AERole = r.UID_AERole where r.UID_Person = Person.UID_Person and r.XOrigin > 0 and a.FullPath like N'Custom\Identity data editors\%')"
$null = Ensure DynamicGroup "ObjectKeyBaseTree='$(Q $cu.XObjectKey)'" @{ ObjectKeyBaseTree=$cu.XObjectKey; UID_DialogTableObjectClass='QER-T-Person'; UID_DialogSchedule='QER-B78E7C59F09D487085506ED339F0257D'; DisplayName='Identity data editors (shop customers)'; WhereClause=$dynWhere; IsCalculateImmediately=$true }

Write-Host '8 process'
$pn = 'CCC_PersonWantsOrg_ChangeIdentityData'
$jc = Ensure JobChain "Name='$pn'" @{ Name=$pn; UID_DialogTable='QER-T-PersonWantsOrg'; Description='Writes the approved values of the request "Change identity data" to the identity'; GenCondition="Value = `$FK(UID_Org).UID_AccProduct`$ = `"$($acc.UID_AccProduct)`""; PreCode=(Src 'Process_PreCode.vb') }
$jb = Ensure Job "UID_JobChain='$($jc.UID_JobChain)'" @{ UID_JobChain=$jc.UID_JobChain; Name='Update identity'; UID_JobTask='QBM-3D5999755A46448EBE44789C1F2A0486'; UID_QBMServerTag='QBM-ST-SQLProcessingEnabled' }
$val = Src 'Process_Value.vb'
$jp = @(
  @('QBM-20F1B6BBC1554264BA3CB283DB863A65','ObjectType','Value = "Person"'),
  @('QBM-554C0E8346814B0694FE18C16FEB3143','WhereClause',(Src 'Process_WhereClause.vb')),
  @('QBM-7BAF40BE628D4C70868802C9D5CCAC58','AuthenticationString','Value = ConnectionInfo.AuthString'),
  @('QBM-934FB4ED3C074D8AB529C46D703BC90D','ConnectionString','Value = ConnectionInfo.ConnectionString'),
  @('QBM-ADD2F3B7C7534AF08524C11F65253518','ConnectionProvider','Value = ConnectionInfo.ConnectionProvider'),
  @('QBM-D9EC83CA88D04A4DBBA403EDB6CF6977','val_Phone',$val.Replace('@COL@','Phone')),
  @('QBM-8260FBC888674B7A98F78C1E34BF6F3D','val_PhoneMobile',$val.Replace('@COL@','PhoneMobile')),
  @('QBM-547121FD9AA94A06939B32BCBEC57052','val_Room',$val.Replace('@COL@','Room'))
)
foreach ($x in $jp) {
    $sec = $x[1] -in 'AuthenticationString','ConnectionString'
    $null = Ensure JobRunParameter "UID_Job='$($jb.UID_Job)' and UID_JobParameter='$($x[0])'" @{ UID_Job=$jb.UID_Job; UID_JobParameter=$x[0]; Name=$x[1]; ValueTemplate=$x[2]; IsCrypted=$sec; IsHidden=$sec }
}
$null = Set-Entity -Type JobChain -Identity $jc.UID_JobChain -Properties @{ UID_Job=$jb.UID_Job }
$null = Ensure JobEventGen "UID_JobChain='$($jc.UID_JobChain)'" @{ UID_JobChain=$jc.UID_JobChain; UID_QBMEvent='QER-ECE6997D73C249DFCC78267F52B8C4B9'; OrderNr=0 }

Write-Host '9 change logging (normally already on through Common\ProcessState\PropertyLog\AllDefaultPropertiesForModel)'
foreach ($c in 'Phone','PhoneMobile','Room') {
    $u = ColUid Person $c
    $on = [bool](Get-Entity -Type DialogColumn -Identity $u).IsToWatch
    if (-not $on) { $null = Set-Entity -Type DialogColumn -Identity $u -Properties @{ IsToWatch=$true } }
    Write-Host "  Person.$c log changes: $(if ($on) { 'was on' } else { 'switched on' })"
}
Remove-IdentityManagerSession
'BUILD DONE'
