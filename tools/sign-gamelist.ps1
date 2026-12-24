# Signs gamelist.json so copies of Boxguy Launcher (v1.3 and later) accept it.
#
# Usage, from the repo folder, in PowerShell:
#   .\tools\sign-gamelist.ps1 -Key "C:\somewhere\safe\boxguy-gamelist-key.xml"
#
# It writes gamelist.sig next to gamelist.json. Commit both files; the launcher downloads them from the main branch.
# Remember to raise "Version" in gamelist.json (a date like 2026.12.20): a list is only used when its version is newer.
#
# The key file is PRIVATE. Never commit it, never share it. Anyone with it can publish a game list that every copy
# of the launcher trusts. If it is ever lost, a new key pair means a new launcher release with the new public key.
param([Parameter(Mandatory = $true)][string]$Key, [string]$List = "gamelist.json")
$ErrorActionPreference = "Stop"
$data = [System.IO.File]::ReadAllBytes((Resolve-Path $List))
$rsa = New-Object System.Security.Cryptography.RSACryptoServiceProvider
$rsa.PersistKeyInCsp = $false
$rsa.FromXmlString([System.IO.File]::ReadAllText((Resolve-Path $Key)))
$sig = [Convert]::ToBase64String($rsa.SignData($data, "SHA256"))
$out = Join-Path (Split-Path (Resolve-Path $List)) "gamelist.sig"
[System.IO.File]::WriteAllText($out, $sig)
Write-Host "Signed $List -> $out"
