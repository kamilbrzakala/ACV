# Create-TestData.ps1 - six test identities and two companies for the "Change identity data" proof of concept (OneIM_DEV only)
# No department is set, so no accounts are created. Can be run again.
$ErrorActionPreference = 'Stop'
. "$env:USERPROFILE\Documents\Claude\OneIdentity\Tools\Connect-OneIMLab.ps1" -Dev
if ([string](Get-EntityColumnValue -Entity @(Get-Entity -Type DialogDatabase -Filter "IsMainDatabase = 1")[0] -Column ConnectionString) -notmatch 'OneIM_DEV') { Remove-IdentityManagerSession; throw 'Stopped: this is not the OneIM_DEV database. Nothing was changed.' }
function Fp($n) { $f = @(Get-Entity -Type FirmPartner -Filter "Ident_FirmPartner = N'$n' or Name1 = N'$n'"); if ($f.Count -ne 1) { throw "company $n : $($f.Count) matches" }; $f[0].UID_FirmPartner }
foreach ($n in 'FLEXSO', 'POC-OTHER') { if (-not @(Get-Entity -Type FirmPartner -Filter "Ident_FirmPartner = N'$n'")) { $null = New-Entity -Type FirmPartner -Properties @{ Ident_FirmPartner = $n } } }
$ama = Fp 'AMAZON'; $goo = Fp 'GOOGLE'; $fle = Fp 'FLEXSO'; $oth = Fp 'POC-OTHER'
$boss = 'a9743459-8ef0-426f-a772-c342b5b21f33'   # any existing manager, the DEV system requires one
$list = @(
  @{ L='Editor';     C=$fle; R='Identity data editors\Flexso editors' },
  @{ L='TargetIn';   C=$ama },
  @{ L='TargetIn2';  C=$goo },
  @{ L='TargetOut';  C=$oth },
  @{ L='NoEditor';   C=$fle },
  @{ L='Approver';   C=$fle; R='Identity data approvers' })
foreach ($p in $list) {
    $e = @(Get-Entity -Type Person -Filter "FirstName = N'PoC' and LastName = N'$($p.L)'")
    if (-not $e) {
        $null = New-Entity -Type Person -Properties @{ FirstName='PoC'; LastName=$p.L; UID_FirmPartner=$p.C; UID_PersonHead=$boss; Phone='+32 2 000 00 01'; PhoneMobile='+32 470 00 00 01'; Room='A-101' }
        $e = @(Get-Entity -Type Person -Filter "FirstName = N'PoC' and LastName = N'$($p.L)'")
    }
    if ([string]$e[0].UID_FirmPartner -ne $p.C) { $null = Set-Entity -Type Person -Identity $e[0].UID_Person -Properties @{ UID_FirmPartner = $p.C } }
    if ($p.R) {
        $r = @(Get-Entity -Type AERole -Filter "FullPath = N'Custom\$($p.R)'")[0]
        if (-not @(Get-Entity -Type PersonInAERole -Filter "UID_Person = '$($e[0].UID_Person)' and UID_AERole = '$($r.UID_AERole)'")) {
            $null = New-Entity -Type PersonInAERole -Properties @{ UID_Person=$e[0].UID_Person; UID_AERole=$r.UID_AERole }
        }
    }
    "{0,-10} {1} {2}" -f $p.L, $e[0].UID_Person, $e[0].CentralAccount
}
Remove-IdentityManagerSession
'TEST DATA DONE'