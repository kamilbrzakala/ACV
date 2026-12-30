# Test-Common.ps1 - functions for Test-IdentityEditPoC.ps1, the end-to-end test of the "Change identity data" request through the portal API (OneIM_DEV)
# Run Create-TestData.ps1 first. Resets the test identities at the start. -Api: address of the portal to test.
param([string]$Api = 'http://localhost:8182')
$ErrorActionPreference = 'Stop'
. "$env:USERPROFILE\Documents\Claude\OneIdentity\Tools\Connect-OneIMLab.ps1" -Dev
. "$PSScriptRoot\Portal-Helpers.ps1"
$script:bad = 0; $script:n = 0
function Check($name, $ok, $info) { $script:n++; if (-not $ok) { $script:bad++ }; "{0}  {1}   {2}" -f $(if ($ok) { 'OK    ' } else { 'FAILED' }), $name, $info }
function Company($n) { @(Get-Entity -Type FirmPartner -Filter "Ident_FirmPartner = N'$n'")[0].UID_FirmPartner }
function Vals($last) { $p = Get-Poc $last; "$($p.Phone)|$($p.PhoneMobile)|$($p.Room)" }
function SetP($last, $h) { $null = Set-Entity -Type Person -Identity (Get-Poc $last).UID_Person -Properties $h }
$start = '+32 2 000 00 01|+32 470 00 00 01|A-101'
function Reset($last, $company) { SetP $last @{ Phone='+32 2 000 00 01'; PhoneMobile='+32 470 00 00 01'; Room='A-101'; UID_FirmPartner=(Company $company) } }
$product = @(Get-Entity -Type ITShopOrg -Filter "ITShopInfo='PR' and UID_AccProduct in (select UID_AccProduct from AccProduct where Ident_AccProduct='Change identity data')")[0].UID_ITShopOrg

function New-CartItem($who) {
    $r = Portal $who POST 'cartitem' @{ Reload=$false; Objects=@(@{ Data=@(@{ Name='UID_PersonOrdered'; OldValue=''; Value=$who.Uid }, @{ Name='UID_ITShopOrg'; OldValue=''; Value=$product }) }) }
    if ($r.Status -notin 200, 201) { return [pscustomobject]@{ Status=$r.Status; Raw=$r.Raw } }
    $key = $r.Data.Entities[0].Keys[0]
    $g = Portal $who GET "cartitem/interactive/$key"
    [pscustomobject]@{ Status=$g.Status; Key=$key; Cart=$r.Data.Entities[0].Columns.UID_ShoppingCartOrder.Value; Id=$g.Data.EntityId; State=$g.Data.State; Raw=$g.Raw }
}
function Set-Field($who, $it, $name, $value, [bool]$commit = $false) {
    $r = Portal $who PUT 'cartitem/interactive' @{ Keys=@($it.Key); EntityId=$it.Id; Data=@(); State=$it.State; Commit=$commit; ResetColumnNames=$null; Reload=$commit; ExtendedData=@{ DialogParameter=@(,@(@{ Name=$name; Value=$value })) } }
    if ($r.Status -in 200, 201) { $e = $r.Data; if ($e.State) { $it.State = $e.State }; if ($e.EntityId) { $it.Id = $e.EntityId } }
    $r
}
function Remove-CartItem($who, $it) { $null = Portal $who DELETE "cartitem/$($it.Key)" }
# request a change; $moveTo: company the target gets after the item is in the cart
function Request-Change($who, $target, $fields, $moveTo) {
    $it = New-CartItem $who
    $r = Set-Field $who $it 'TargetIdentity' (Get-Poc $target).UID_Person; if ($r.Status -ne 200) { throw $r.Raw }
    $k = @($fields.Keys)
    for ($i = 0; $i -lt $k.Count; $i++) { $r = Set-Field $who $it $k[$i] $fields[$k[$i]] ($i -eq $k.Count - 1); if ($r.Status -ne 200) { throw "$($k[$i]) $($r.Raw)" } }
    if ($moveTo) { SetP $target @{ UID_FirmPartner = (Company $moveTo) } }
    $before = @(Get-Entity -Type PersonWantsOrg -Filter "UID_PersonOrdered='$($who.Uid)'").Count
    $s = Portal $who POST "cart/submit/$($it.Cart)" @{ Mode = 0 }
    $s2 = Portal $who POST "cart/submit/$($it.Cart)" @{ Mode = 2 }
    Start-Sleep 2
    $all = @(Get-Entity -Type PersonWantsOrg -Filter "UID_PersonOrdered='$($who.Uid)'" | Sort-Object { [datetime]$_.OrderDate })
    [pscustomobject]@{ Pwo = $(if ($all.Count -gt $before) { $all[-1].UID_PersonWantsOrg }); Submit = "$($s.Status)/$($s2.Status)"; Raw = "$($s.Raw) $($s2.Raw)"; Item = $it }
}
function Wait-Pwo($uid, [scriptblock]$until, $sec = 150) {
    $t = (Get-Date).AddSeconds($sec)
    do { $p = @(Get-Entity -Type PersonWantsOrg -Filter "UID_PersonWantsOrg='$uid'")[0]; if (& $until $p) { return $p }; Start-Sleep 3 } while ((Get-Date) -lt $t); $p
}
function Wait-Vals($last, $want, $sec = 120) { $t = (Get-Date).AddSeconds($sec); do { $v = Vals $last; if ($v -eq $want) { break }; Start-Sleep 3 } while ((Get-Date) -lt $t); $v }
function Set-Approval([bool]$on) { $c = @(Get-Entity -Type DialogConfigParm -Filter "FullPath='Custom\IdentityEdit\RequireApproval'")[0]; $null = Set-Entity -Type DialogConfigParm -Identity $c.UID_ConfigParm -Properties @{ Enabled = $on } }
$atApprover = { param($p) $p.DecisionLevel -eq 2 -or $p.OrderState -in 'Dismissed','Assigned','Aborted' }
$done = { param($p) $p.OrderState -in 'Assigned','Dismissed','Aborted','Unsubscribed' }
function Decide($who, $uid, $yes, $why) { Portal $who POST "itshop/decide/$uid" @{ Decision=$yes; Reason=$why } }

$ed = Connect-Portal Editor; $ap = Connect-Portal Approver; $no = Connect-Portal NoEditor