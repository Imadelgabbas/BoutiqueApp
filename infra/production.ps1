#requires -Version 7.3
param([switch]$NewServer)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location (Split-Path $PSScriptRoot)
$nodes = terraform -chdir=infra/azure output -json k3s_nodes | ConvertFrom-Json
$opts = @('-o','BatchMode=yes','-o','StrictHostKeyChecking=yes','-o','HostKeyAlgorithms=ssh-ed25519',
    '-o','IdentitiesOnly=yes','-i',"$HOME/.ssh/boutiqueapp/id_rsa")
$vm = "azureuser@$($nodes.server.ansible_host)"
$remote = ssh @opts $vm 'mktemp -d /tmp/boutique-prod.XXXXXXXX'
if ($remote -notmatch '^/tmp/boutique-prod\.[a-zA-Z0-9]{8}$') { throw 'Dossier inattendu' }
$tmp = New-TemporaryFile
try {
    tar -cf $tmp.FullName infra/production.sh infra/relay.sh k8s/access.yaml k8s/lab.sh k8s/lab.yaml k8s/deployment.yaml k8s/service.yaml k8s/production-review.yaml docker/init-mongo.js ci/relay.py ci/deploy.sh ci/promote.sh
    scp -q @opts $tmp.FullName "${vm}:$remote/prod.tar"
    $output = ssh @opts $vm "cd $remote && tar -xf prod.tar && sed -i 's/\r$//' ci/* infra/* k8s/* docker/* && sudo bash infra/production.sh"
    $msg = $output -join "`n"
    if ($msg -notmatch '(?s)-----BEGIN PUBLIC KEY-----[A-Za-z0-9+/=\r\n]+-----END PUBLIC KEY-----') { throw 'Clé publique absente' }
    $pub = $Matches[0].Trim()
    if (!$NewServer -and (Test-Path ci/production.pub)) {
        if ((Get-Content ci/production.pub -Raw).Replace("`r","").Trim() -cne $pub) { throw 'Changement de clé à vérifier' }
    } else {
        [IO.File]::WriteAllText((Join-Path (Get-Location) 'ci/production.pub'),$pub+"`n")
    }
    $output | Select-String 'deployment|mongodb|boutiqueapp|volumes|production.boutique'
} finally { Remove-Item -LiteralPath $tmp.FullName }
