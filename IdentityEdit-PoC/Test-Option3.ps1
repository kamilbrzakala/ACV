# Test-Option3.ps1 - checks option 3 (direct edit in the portal) on OneIM_DEV: through the portal API and, second part, against the permissions group alone.
# Run Build-Option3.ps1, restart the API server and set the portal settings first. Resets the test identities at the start. -Api: address of the portal to test.
param([string]$Api = 'http://localhost:8182')
$ErrorActionPreference = 'Stop'
. "$env:USERPROFILE\Documents\Claude\OneIdentity\Tools\Connect-OneIMLab.ps1" -Dev
. "$PSScriptRoot\Portal-Helpers.ps1"
$bad = 0; $n = 0
function Check($name, $ok, $info) { $script:n++; if (-not $ok) { $script:bad++ }; "{0} {1,2}  {2}   {3}" -f $(if ($ok) { 'OK    ' } else { 'FAILED' }), $script:n, $name, $info }
function Short($t) { $t = "$t" -replace '\s+', ' '; $t.Substring(0, [Math]::Min(170, $t.Length)) }
foreach ($l in 'TargetIn', 'TargetIn2', 'TargetOut') { $null = Set-Entity -Type Person -Identity (Get-Poc $l).UID_Person -Properties @{ Phone='+32 2 000 00 01'; PhoneMobile='+32 470 00 00 01'; Room='A-101' } }
$ed = Connect-Portal CompanyEditor; $no = Connect-Portal NoEditor

# open, change and save one identity the way the portal form does
function Edit-Person($who, $last, $col, $val) {
    $p = Get-Poc $last
    $g = Portal $who GET "admin/person/interactive/$($p.UID_Person)"
    if ($g.Status -ne 200) { return [pscustomobject]@{ Step='open'; Status=$g.Status; Raw=$g.Raw } }
    $e = $g.Data; if ($e.Entities) { $e0 = $e.Entities[0] } else { $e0 = $e }
    $can = $e0.Columns.$col.IsReadOnly
    $r = Portal $who PUT 'admin/person/interactive' @{ Keys=@($p.UID_Person); EntityId=$e.EntityId; Data=@(@{ Name=$col; OldValue=$e0.Columns.$col.Value; Value=$val }); State=$e.State; Commit=$true; ResetColumnNames=$null; Reload=$true }
    [pscustomobject]@{ Step='save'; Status=$r.Status; Raw=$r.Raw; ReadOnly=$can }
}
"--- portal, $Api"
$l = Portal $ed GET 'admin/person?PageSize=200'
$names = @($l.Data.Entities | ForEach-Object Display)
$want = @(Get-Entity -Type Person -Filter "UID_FirmPartner in (select UID_FirmPartner from FirmPartner where Ident_FirmPartner in (N'AMAZON', N'GOOGLE'))").Count
Check 'editor sees all identities of the assigned companies, no others' ($names.Count -eq $want -and -not ($names -match 'TargetOut')) "$($names.Count) of $want"
$fe = (Portal $ed GET 'features').Data.Features; $fn = (Portal $no GET 'features').Data.Features
Check 'editor has the Data Explorer page and not the manager page' ($fe -contains 'Portal_UI_PersonAdmin' -and $fe -notcontains 'Portal_UI_PersonManager') ''
$rep = Portal $ed GET 'person/reports?PageSize=20'
Check 'manager list stays empty for this editor' ($rep.Status -ne 200 -or @($rep.Data.Entities).Count -eq 0) "status $($rep.Status), $(@($rep.Data.Entities).Count) identities"
Check 'person without the role does not have the page' ($fn -notcontains 'Portal_UI_PersonAdmin') ''
$o = Portal $ed GET "admin/person/interactive/$((Get-Poc TargetOut).UID_Person)"
"INFO       identity of another company opened by its id: status $($o.Status), phone visible: $([bool]($o.Raw -match '000 00 01'))"
foreach ($x in @('Phone','+32 2 555 12 12'), @('PhoneMobile','+32 470 55 12 12'), @('Room','B-207')) {
    $r = Edit-Person $ed TargetIn $x[0] $x[1]
    Check "editor changes $($x[0]) of TargetIn" ($r.Status -eq 200 -and (Get-Poc TargetIn).($x[0]) -eq $x[1]) "$($r.Step) $($r.Status) -> $((Get-Poc TargetIn).($x[0]))" }
$pp = Get-Poc TargetIn; Check 'the record shows the editor as the person who changed it' ($pp.XUserUpdated -eq $ed.User -or $pp.XUserUpdated -eq 'POCOMP') $pp.XUserUpdated
$r = Edit-Person $ed TargetOut Phone '+32 2 666 66 66'
Check 'identity of another company refused' ((Get-Poc TargetOut).Phone -eq '+32 2 000 00 01' -and $r.Status -ne 200) "$($r.Step) $($r.Status) $(Short $r.Raw)"
$r = Edit-Person $ed TargetIn LastName 'Hacked'
Check 'last name (not in the permissions group) refused' ([bool](Get-Poc TargetIn)) "$($r.Step) $($r.Status) read-only=$($r.ReadOnly) $(Short $r.Raw)"
$old = (Get-Poc TargetIn).UID_FirmPartner; $r = Edit-Person $ed TargetIn UID_FirmPartner ''
Check 'company refused' ((Get-Poc TargetIn).UID_FirmPartner -eq $old) "$($r.Step) $($r.Status) $(Short $r.Raw)"
$g = Portal $ed GET 'admin/person/interactive'   # what "Create identity" opens
$cnt = @(Get-Entity -Type Person -Filter "LastName='PoCNew'").Count
if ($g.Status -eq 200) { $r = Portal $ed PUT 'admin/person/interactive' @{ Keys=@($g.Data.Keys); EntityId=$g.Data.EntityId; Data=@(@{ Name='LastName'; OldValue=''; Value='PoCNew' }, @{ Name='FirstName'; OldValue=''; Value='PoC' }); State=$g.Data.State; Commit=$true; Reload=$true } } else { $r = $g }
Check 'create identity refused' (@(Get-Entity -Type Person -Filter "LastName='PoCNew'").Count -eq $cnt) "$($r.Status) $(Short $r.Raw)"
$r = Edit-Person $no TargetIn Phone '+32 2 777 77 77'
# the Delete button is visible, so test it on an identity made for this check
$am = (Get-Poc TargetIn).UID_FirmPartner; $boss = (Get-Poc TargetIn).UID_PersonHead
if (-not (Get-Poc DeleteTest)) { $null = New-Entity -Type Person -Properties @{ FirstName='PoC'; LastName='DeleteTest'; UID_FirmPartner=$am; UID_PersonHead=$boss } }
$dt = Get-Poc DeleteTest
$del = Portal $ed DELETE "admin/person/$($dt.UID_Person)"
$after = Get-Poc DeleteTest
Check 'delete identity refused' ($del.Status -ne 200 -and $after -and -not $after.XMarkedForDeletion) "$($del.Status) $(Short $del.Raw)"
$pc = Portal $ed POST "person/passcode/$($dt.UID_Person)"
Check 'passcode for another identity refused' ($pc.Status -ne 200) "$($pc.Status) $(if ($pc.Status -ne 200) { Short $pc.Raw })"
if (Get-Poc DeleteTest) { $null = Remove-Entity -Type Person -Identity $dt.UID_Person }
Check 'person without the role refused' ((Get-Poc TargetIn).Phone -eq '+32 2 555 12 12' -and $r.Status -ne 200) "$($r.Step) $($r.Status) $(Short $r.Raw)"

'--- permissions group alone, without the portal (session of the editor directly on the database)'
$pw = 'Aa1!' + [guid]::NewGuid().ToString('N')
$null = Set-Entity -Type Person -Identity (Get-Poc CompanyEditor).UID_Person -Properties @{ DialogUserPassword = $pw }
$ids = @{ In = (Get-Poc TargetIn2).UID_Person; Out = (Get-Poc TargetOut).UID_Person }
Remove-IdentityManagerSession -ErrorAction SilentlyContinue
$null = New-IdentityManagerSession -ConnectionString $cs -AuthenticationString "Module=RoleBasedPerson;User=POCOMP;Password=$pw" -ModulesToAdd 'QBM','QER' -SkipFunctionGeneration -ErrorAction Stop @pfp
$res = @{}
foreach ($t in @('in-phone','In','Phone','+32 2 888 88 88'), @('out-phone','Out','Phone','+32 2 888 88 88'), @('in-last','In','LastName','Hacked')) {
    try { $null = Set-Entity -Type Person -Identity $ids[$t[1]] -Properties @{ $t[2] = $t[3] } -ErrorAction Stop; $res[$t[0]] = 'saved' } catch { $res[$t[0]] = Short $_.Exception.Message } }
Remove-IdentityManagerSession -ErrorAction SilentlyContinue
. "$env:USERPROFILE\Documents\Claude\OneIdentity\Tools\Connect-OneIMLab.ps1" -Dev
Check 'phone in the assigned company saved' ((Get-Poc TargetIn2).Phone -eq '+32 2 888 88 88') $res['in-phone']
Check 'phone in another company refused' ((Get-Poc TargetOut).Phone -eq '+32 2 000 00 01' -and $res['out-phone'] -ne 'saved') $res['out-phone']
Check 'last name refused' ([bool](Get-Poc TargetIn2) -and $res['in-last'] -ne 'saved') $res['in-last']
"$($n - $bad) of $n checks OK"
