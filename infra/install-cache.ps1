#requires -Version 7.3
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location (Split-Path $PSScriptRoot)
$nodes = terraform -chdir=infra/azure output -json k3s_nodes | ConvertFrom-Json
$opts = @('-o','BatchMode=yes','-o','StrictHostKeyChecking=yes','-o','HostKeyAlgorithms=ssh-ed25519',
    '-o','IdentitiesOnly=yes','-i',"$HOME/.ssh/boutiqueapp/id_rsa")
foreach ($role in 'server','agent') {
    $vm = "azureuser@$($nodes.$role.ansible_host)"
    $remote = ssh @opts $vm 'mktemp -d /tmp/boutique-cache.XXXXXXXX'
    if ($remote -notmatch '^/tmp/boutique-cache\.[a-zA-Z0-9]{8}$') { throw 'Dossier distant inattendu' }
    scp -q @opts ci/cache.py ci/relay.py infra/cache.sh "${vm}:$remote/"
    ssh @opts $vm "cd $remote && sed -i 's/\r$//' cache.sh && sudo bash cache.sh $role && rm cache.sh cache.py relay.py && rmdir $remote"
}
