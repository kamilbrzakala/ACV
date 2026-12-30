# Test-IdentityEditPoC.ps1 - end-to-end test of the "Change identity data" request (OneIM_DEV)
# Run Create-TestData.ps1 first. Everything goes through the portal API as a test identity, so also without the form.
param([string]$Api = 'http://localhost:8182')
. "$PSScriptRoot\Test-Common.ps1" -Api $Api
$ErrorActionPreference = 'Stop'
$msg = 'companies you look after'
Set-Approval $true
Reset TargetIn AMAZON; Reset TargetIn2 GOOGLE; Reset TargetOut POC-OTHER; Reset NoEditor FLEXSO
foreach ($e in @((Portal $ed GET 'cartitem?PageSize=100').Data.Entities)) { if ($e) { $null = Portal $ed DELETE "cartitem/$($e.Keys[0])" } }

'--- Who sees the product'
$pr = { param($w) @((Portal $w GET "shop/serviceitems?PageSize=200&UID_Person=$($w.Uid)").Data.Entities | Where-Object Display -eq 'Change identity data').Count }
Check '1  editor sees the product' ((& $pr $ed) -eq 1)
Check '2  someone without the role does not see it' ((& $pr $no) -eq 0)
$x = New-CartItem $no
$sub = if ($x.Cart) { $r = Set-Field $no $x 'TargetIdentity' (Get-Poc TargetIn).UID_Person; $r.Raw } else { $x.Raw }
Check '3  someone without the role is refused when calling the API directly' ($x.Status -notin 200,201 -or $r.Status -ne 200) "cart $($x.Status), pick: $($sub.Substring(0, [Math]::Min(110, $sub.Length)))"
if ($x.Key) { Remove-CartItem $no $x }

'--- Which identities can be picked'
$it = New-CartItem $ed
$c = Portal $ed POST 'cartitem/interactive/parameter/TargetIdentity/candidates/Person?PageSize=500' @{ Commit=$false; EntityId=$it.Id; Keys=@($it.Key); Data=@(); State=$it.State }
$names = @($c.Data.Entities.Display)
$want = @(Get-Entity -Type Person -Filter "UID_FirmPartner in (select UID_FirmPartner from FirmPartner where Ident_FirmPartner in (N'AMAZON', N'GOOGLE'))").Count
Check '4  the list has only identities of the assigned companies' ($c.Status -eq 200 -and $names.Count -eq $want -and ($names -match 'TargetIn2') -and -not ($names -match 'TargetOut|Editor|Approver')) ($names -join '; ')
$r = Set-Field $ed $it 'TargetIdentity' (Get-Poc TargetOut).UID_Person
Check '5  identity of another company is refused (API call, list bypassed)' ($r.Status -ne 200 -and $r.Raw -match $msg) $r.Raw
$r = Set-Field $ed $it 'TargetIdentity' (Get-Poc NoEditor).UID_Person
Check "6  identity of the editor's own company is refused (FLEXSO is not assigned)" ($r.Status -ne 200 -and $r.Raw -match $msg) $r.Raw
$r = Set-Field $ed $it 'TargetIdentity' (Get-Poc TargetIn).UID_Person
Check '7  identity of an assigned company is accepted' ($r.Status -eq 200)
$r = Set-Field $ed $it 'NewPhone' 'abc'
Check '8  invalid phone number is refused' ($r.Status -ne 200 -and $r.Raw -match 'not a valid phone') $r.Raw
Remove-CartItem $ed $it

'--- Change with approval'
$q = Request-Change $ed TargetIn2 @{ NewPhone='+32 2 555 02 02'; NewPhoneMobile=''; NewRoom='C-303' }
$p = Wait-Pwo $q.Pwo $atApprover
Check '9  request waits for the approver, nothing changed yet' ($p.DecisionLevel -eq 2 -and (Vals TargetIn2) -eq $start) "level $($p.DecisionLevel), $(Vals TargetIn2)"
$r = Decide $ed $q.Pwo $true 'own approval'
Check '10 the editor cannot approve the request' ($r.Status -notin 200,204) "$($r.Status) $($r.Raw)"
$r = Decide $ap $q.Pwo $true 'PoC approved'
$v = Wait-Vals TargetIn2 '+32 2 555 02 02||C-303'
Check '11 after approval the identity is updated, an emptied field is cleared' ($v -eq '+32 2 555 02 02||C-303') $v
$uid = (Get-Poc TargetIn2).UID_Person
$gen = @(Get-Entity -Type DialogProcess -Filter "ObjectKey like '%$($q.Pwo)%'")
$op = @(Get-Entity -Type DialogWatchOperation -Filter "ObjectKeyOfRow like '%$uid%' and GenProcID in (select GenProcID from DialogProcess where ObjectKey like '%$($q.Pwo)%')")
$old = @($op | ForEach-Object { Get-Entity -Type DialogWatchProperty -Filter "UID_DialogWatchOperation='$($_.UID_DialogWatchOperation)'" } | ForEach-Object { $_.ContentShort } | Sort-Object)
Check '12 change log has the 3 old values and points to the request' ($old.Count -eq 3 -and ($old -contains 'A-101')) "old values: $($old -join '; '), requested by $(@($gen.XUserInserted) | Select-Object -Unique)"
$h = @(Get-Entity -Type PWODecisionHistory -Filter "UID_PersonWantsOrg='$($q.Pwo)'" | Sort-Object { [datetime]$_.DateHead } | ForEach-Object { "$($_.DecisionType) $($_.DisplayPersonHead)" })
Check '13 the request shows who asked and who approved' (($h -join ',') -match 'Order PoC Editor' -and ($h -join ',') -match 'Grant PoC Approver') ($h -join ', ')

'--- Refused and moved'
$q = Request-Change $ed TargetIn @{ NewRoom='X-1' }; $null = Wait-Pwo $q.Pwo $atApprover
$null = Decide $ap $q.Pwo $false 'PoC denied'; $p = Wait-Pwo $q.Pwo $done; Start-Sleep 15
Check '14 denied request changes nothing' ($p.OrderState -eq 'Dismissed' -and (Vals TargetIn) -eq $start) "$($p.OrderState), $(Vals TargetIn)"
$q = Request-Change $ed TargetIn @{ NewRoom='X-2' } 'POC-OTHER'
if ($q.Pwo) { $p = Wait-Pwo $q.Pwo $done; $how = "request $($p.OrderState) at level $($p.DecisionLevel)" } else { $how = "portal refused to submit, invalid field: Identity" }
Check '15 identity moves to another company before submit: no change' ((Vals TargetIn) -eq $start -and ($(if ($q.Pwo) { $p.OrderState -eq 'Dismissed' } else { $q.Raw -match 'HasInvalidParameters...true' }))) $how
if ($q.Item.Key) { Remove-CartItem $ed $q.Item }
Reset TargetIn AMAZON
$q = Request-Change $ed TargetIn @{ NewRoom='X-3' }; $null = Wait-Pwo $q.Pwo $atApprover
SetP TargetIn @{ UID_FirmPartner = (Company 'POC-OTHER') }
$null = Decide $ap $q.Pwo $true 'PoC approved'; $p = Wait-Pwo $q.Pwo $done; Start-Sleep 40
Check '16 identity moves while waiting for approval: approved, but no change' ((Vals TargetIn) -eq $start) "$($p.OrderState), $(Vals TargetIn)"
Reset TargetIn AMAZON

$q = Request-Change $ed TargetIn @{ NewRoom='X-4' }
SetP TargetIn @{ UID_FirmPartner = (Company 'POC-OTHER') }   # before the DBQueue has evaluated the first approval step
$p = Wait-Pwo $q.Pwo $atApprover; $h = @(Get-Entity -Type PWODecisionHistory -Filter "UID_PersonWantsOrg='$($q.Pwo)' and Ident_PWODecisionStep='Check editor and company'")
Check '17 identity moves right after submit: company step denies the request' ($p.OrderState -eq 'Dismissed' -and $h[0].DecisionType -eq 'Dismiss' -and (Vals TargetIn) -eq $start) "$($p.OrderState), step: $($h[0].DecisionType)"
Reset TargetIn AMAZON

'--- Without approval'
Set-Approval $false
try {
    $q = Request-Change $ed TargetIn @{ NewRoom='D-404' }
    $v = Wait-Vals TargetIn '+32 2 000 00 01|+32 470 00 00 01|D-404'
    Check '18 approval switched off: change is made after the company check only' ($v -eq '+32 2 000 00 01|+32 470 00 00 01|D-404') $v
} finally { Set-Approval $true }

"`n$($script:n) checks, $($script:bad) failed"
Remove-IdentityManagerSession