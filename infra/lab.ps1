#requires -Version 7.3
param(
    [ValidateSet('Status','Start','Stop','Configure','Provision','Grafana')]
    [string]$Action = 'Status'
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
Set-Location (Split-Path $PSScriptRoot)
$account = az account show -o json | ConvertFrom-Json
if ($account.name -ne 'Azure for Students' -or $account.state -ne 'Enabled') { throw 'Vérifier Azure for Students.' }
$env:ARM_SUBSCRIPTION_ID = $account.id
$env:ARM_TENANT_ID = $account.tenantId
$rg = 'rg-boutiqueapp-emsi'
$names = @('boutique-k3s-server','boutique-k3s-agent')
function Show-BoutiqueMachines {
    az vm list -g $rg -d --query '[].[name,powerState]' -o table
}
if ($Action -eq 'Status') { Show-BoutiqueMachines; exit 0 }
if ($Action -in 'Start','Stop') {
    $operation = if ($Action -eq 'Start') {'start'} else {'deallocate'}
    $target = if ($Action -eq 'Start') {'VM running'} else {'VM deallocated'}
    foreach ($n in $names) { az vm $operation -g $rg -n $n --no-wait }
    foreach ($i in 1..40) {
        $vms = az vm list -g $rg -d -o json | ConvertFrom-Json
        if (@($vms | Where-Object {$_.name -in $names -and $_.powerState -eq $target}).Count -eq 2) {
            Show-BoutiqueMachines
            exit 0
        }
        Start-Sleep -Seconds 8
    }
    throw "État à vérifier dans Azure : $target"
}

$key = "$HOME/.ssh/boutiqueapp/id_rsa"
$kh = "$HOME/.ssh/known_hosts"
$opts = @('-o','StrictHostKeyChecking=yes','-o','HostKeyAlgorithms=ssh-ed25519','-o','IdentitiesOnly=yes','-i',$key)
if ($Action -eq 'Grafana') {
    $serverIp = az network public-ip show -g $rg -n pip-boutique-k3s-server --query ipAddress -o tsv
    if (!$serverIp) {throw 'IP manquante'}
    ssh @opts -o ExitOnForwardFailure=yes -L 127.0.0.1:3000:127.0.0.1:3000 "azureuser@$serverIp" 'sudo k3s kubectl -n monitoring port-forward svc/supervision-grafana 3000:80'
    exit $LASTEXITCODE
}

# Les fichiers locaux Terraform contiennent la référence du backend, la clé publique et le CIDR.
foreach ($file in 'azure.tfbackend','admin.auto.tfvars.json','ssh.auto.tfvars.json') {
    if (!(Test-Path "infra/azure/$file")) { throw "Fichier manquant : $file" }
}
if (!(Test-Path $key)) { throw 'Clé SSH privée manquante.' }
$pub = (Get-Content infra/azure/ssh.auto.tfvars.json -Raw | ConvertFrom-Json).ssh_public_key
if ((ssh-keygen -y -f $key).Split(' ')[1] -ne $pub.Split(' ')[1]) { throw 'Clé SSH incompatible.' }
$cidr = (Get-Content infra/azure/admin.auto.tfvars.json -Raw | ConvertFrom-Json).admin_cidr
if ($cidr -ne ((Invoke-RestMethod https://api.ipify.org -TimeoutSec 15).Trim() + '/32')) {
    throw 'IP différente du CIDR autorisé. Vérifier la règle avant toute modification.'
}
$newServer = $false
$work = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString()))
try {
    terraform -chdir=infra/azure init -input=false "-backend-config=azure.tfbackend" -lockfile=readonly
    if ($Action -eq 'Provision') {
        # Refuser tout remplacement, toute modification et toute suppression.
        $plan = Join-Path $work.FullName 'lab.tfplan'
        terraform -chdir=infra/azure plan -input=false "-out=$plan"
        . "$PSScriptRoot/plan.ps1"
        $p = terraform -chdir=infra/azure show -json $plan | ConvertFrom-Json -Depth 100 -AsHashtable
        $newServer = Test-BoutiquePlan $p
        terraform -chdir=infra/azure apply -input=false $plan
    }
    $nodes = terraform -chdir=infra/azure output -json k3s_nodes | ConvertFrom-Json
    foreach ($role in 'server','agent') {
        $name = "boutique-k3s-$role"
        $addr = az network public-ip show -g $rg -n "pip-$name" --query ipAddress -o tsv
        if (!$addr -or $addr -ne $nodes.$role.ansible_host) {throw 'IP Azure incohérente'}
        $msg = az vm run-command invoke -g $rg -n $name --command-id RunShellScript --scripts 'cat /etc/ssh/ssh_host_ed25519_key.pub' -o json | ConvertFrom-Json
        if (($msg.value.message -join ' ') -notmatch '(ssh-ed25519 AAAA[A-Za-z0-9+/=]{50,120})') {throw 'Empreinte absente'}
        $line = "$addr " + $Matches[1]
        if (!(Test-Path $kh) -or !(Get-Content $kh | Where-Object {$_ -eq $line})) {
            if ((Test-Path $kh) -and (Select-String -LiteralPath $kh -SimpleMatch "$addr ")) {throw 'Clé hôte à vérifier'}
            [IO.File]::AppendAllText($kh,"`n$line`n",[Text.UTF8Encoding]::new($false))
        }
    }
    pwsh -NoProfile -File infra/ansible/run.ps1 -Install
    $server = 'azureuser@' + $nodes.server.ansible_host
    docker build --iidfile "$work/image.id" .
    $iid = (Get-Content "$work/image.id").Trim()
    $image = 'boutiqueapp:' + $iid.Substring(7,12)
    docker tag $iid $image
    docker save -o "$work/app.tar" $image
    $assets = Get-ChildItem -File k8s | Where-Object Extension -in '.yaml','.json','.sh','.py' | ForEach-Object {"k8s/"+$_.Name}
    tar -cf "$work/lab.tar" @assets docker/init-mongo.js
    foreach ($vm in $server,('azureuser@' + $nodes.agent.ansible_host)) {
        scp -q @opts "$work/app.tar" "${vm}:boutique-image.tar"
        ssh @opts $vm 'sudo k3s ctr images import --no-unpack boutique-image.tar && rm boutique-image.tar'
    }
    scp -q @opts "$work/lab.tar" "${server}:lab.tar"
    ssh @opts $server "mkdir -p boutique-emsi && tar -xf lab.tar -C boutique-emsi && cd boutique-emsi && sed -i 's/\r$//' k8s/*.sh docker/init-mongo.js && sudo bash k8s/lab.sh $image && sudo bash k8s/monitor.sh"
    # Un serveur neuf génère ses propres clés. Les autres doivent rester épinglées.
    $renew = if ($newServer) { @('-NewServer') } else { @() }
    pwsh -NoProfile -File infra/install-cache.ps1
    pwsh -NoProfile -File infra/install-relay.ps1 @renew
    pwsh -NoProfile -File infra/production.ps1 @renew
    $ids = terraform -chdir=infra/azure output -json relay | ConvertFrom-Json
    $file = Join-Path (Get-Location) 'ci/relay.py'
    $source = [IO.File]::ReadAllText($file)
    if (!$source.Contains(('TENANT = "{0}"' -f $ids.tenant))) { throw 'Tenant Azure inattendu.' }
    $clients = foreach ($role in 'production','probe','recette') {
        '"{0}": "{1}"' -f $role,([guid]$ids.clients.$role)
    }
    $updated = $source -creplace '(?m)^CLIENTS = \{[^\r\n]*\}', ('CLIENTS = {' + ($clients -join ', ') + '}')
    if ($updated -cne $source) { [IO.File]::WriteAllText($file,$updated) }
    Write-Host 'Contrôler et publier les références publiques modifiées avant la prochaine livraison.'
    git diff --stat -- ci/relay.py ci/relay.pub ci/production.pub
} finally {
    foreach ($f in 'app.tar','lab.tar','image.id','lab.tfplan') {
        $item = Join-Path $work.FullName $f
        if (Test-Path -LiteralPath $item) { Remove-Item -LiteralPath $item }
    }
    [IO.Directory]::Delete($work.FullName)
}
