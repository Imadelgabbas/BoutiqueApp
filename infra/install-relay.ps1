#requires -Version 7.3
param([switch]$NewServer)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location (Split-Path $PSScriptRoot)
if ((az account show --query name -o tsv) -ne 'Azure for Students') { throw 'Abonnement inattendu' }
$lines = @('set -eu','install -d -m 755 /opt/boutique-relay','cd /opt/boutique-relay')
foreach ($path in 'ci/relay.py','ci/deploy.sh','infra/relay.sh') {
    $name = Split-Path $path -Leaf
    $content = (Get-Content $path -Raw).Replace("`r`n","`n")
    $encoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($content))
    $lines += "printf %s '$encoded' | base64 -d > $name"
}
$lines += 'bash relay.sh'
$temp = New-TemporaryFile
try {
    [IO.File]::WriteAllText($temp.FullName,($lines -join "`n"))
    $r = az vm run-command invoke -g rg-boutiqueapp-emsi -n boutique-k3s-server --command-id RunShellScript --scripts "@$($temp.FullName)" -o json | ConvertFrom-Json
    $msg = $r.value[0].message
    if ($msg -notmatch '(?s)-----BEGIN PUBLIC KEY-----[A-Za-z0-9+/=\r\n]+-----END PUBLIC KEY-----') {
        throw $msg.Substring([Math]::Max(0,$msg.Length-550))
    }
    $pub = $Matches[0].Replace("`r","").Trim()
    if (!$NewServer -and (Test-Path ci/relay.pub)) {
        if ((Get-Content ci/relay.pub -Raw).Replace("`r","").Trim() -cne $pub) {throw 'Signature différente. Vérifier le serveur.'}
    } else {
        [IO.File]::WriteAllText((Join-Path (Get-Location) 'ci/relay.pub'),$pub+"`n")
    }
    'Relais installé et clé publique vérifiée'
} finally { Remove-Item -LiteralPath $temp.FullName }
