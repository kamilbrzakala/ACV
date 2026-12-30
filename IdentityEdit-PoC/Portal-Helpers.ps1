# Portal-Helpers.ps1 - calls the DEV API server (default localhost:8182, set $api first for another one) the way the Web Portal does, as a test identity.
# Needs a session from Connect-OneIMLab.ps1 -Dev. Test passwords are random, set at each run and kept in memory only.
if (-not $api) { $api = 'http://localhost:8182' }
function Get-Poc($last) { @(Get-Entity -Type Person -Filter "FirstName = N'PoC' and LastName = N'$last'")[0] }
function Connect-Portal($last) {
    $p = Get-Poc $last
    $pw = 'Aa1!' + [guid]::NewGuid().ToString('N')
    $null = Set-Entity -Type Person -Identity $p.UID_Person -Properties @{ DialogUserPassword = $pw }
    $s = New-Object Microsoft.PowerShell.Commands.WebRequestSession
    $b = @{ Module = 'RoleBasedPerson'; User = $p.CentralAccount; Password = $pw } | ConvertTo-Json
    $r = Invoke-WebRequest "$api/imx/login/portal" -Method Post -Body $b -ContentType 'application/json' -WebSession $s -SkipHttpErrorCheck
    if ($r.StatusCode -ne 200) { throw "login $last : $($r.StatusCode) $($r.Content)" }
    [pscustomobject]@{ Name = $last; Uid = $p.UID_Person; Session = $s }
}
function Portal($who, $method, $path, $body) {
    $h = @{}
    $c = $who.Session.Cookies.GetCookies("$api/") | Where-Object Name -eq 'XSRF-TOKEN'
    if ($c) { $h['X-XSRF-TOKEN'] = $c.Value }
    $a = @{ Uri = "$api/portal/$path"; Method = $method; WebSession = $who.Session; Headers = $h; SkipHttpErrorCheck = $true }
    if ($null -ne $body) { $a.Body = ($body | ConvertTo-Json -Depth 20); $a.ContentType = 'application/json' }
    $r = Invoke-WebRequest @a
    $j = $null; try { $j = $r.Content | ConvertFrom-Json -Depth 50 } catch {}
    [pscustomobject]@{ Status = [int]$r.StatusCode; Data = $j; Raw = [string]$r.Content }
}