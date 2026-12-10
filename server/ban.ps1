# Ban (or unban) a player from Promised Ground online. The admin key is read from your user folder, never typed or shown.
#   Ban someone online right now, by the name the lobby shows:   .\ban.ps1 Rook
#   Lift a ban, by the id the ban printed:                      .\ban.ps1 -Id <id> -Lift
param([string]$Name = "", [string]$Id = "", [switch]$Lift)
$keyFile = Join-Path $env:USERPROFILE ".promised-ground\admin_key.txt"
if (-not (Test-Path $keyFile)) { Write-Host "No admin key at $keyFile. Ask Claude to set one."; exit 1 }
$server = (Get-Content (Join-Path $PSScriptRoot "..\data\online.json") -Raw | ConvertFrom-Json).server
$body = @{ ban = (-not $Lift) }
if ($Id) { $body.id = $Id } elseif ($Name) { $body.name = $Name } else { Write-Host "Give a name, or -Id <id>."; exit 1 }
try {
  $r = Invoke-RestMethod -Method Post -Uri "$server/admin/ban" -Headers @{ Authorization = "Bearer " + (Get-Content $keyFile -Raw).Trim() } -ContentType "application/json" -Body ($body | ConvertTo-Json -Compress)
  if ($Lift) { Write-Host "Ban lifted. id: $($r.id)" } else { Write-Host "Banned. Keep this id to lift it later: $($r.id)" }
} catch {
  $code = $_.Exception.Response.StatusCode.value__
  switch ($code) { 404 { Write-Host "Nobody with that name is online right now." } 401 { Write-Host "The server refused the admin key." } default { Write-Host "Failed: $($_.Exception.Message)" } }
  exit 1
}
