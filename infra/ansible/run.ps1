# PowerShell 7. Sans -Install, aucune connexion SSH ni lecture d'Azure.
param(
    [switch]$Install,
    [string]$PrivateKey = "$HOME/.ssh/boutiqueapp/id_rsa",
    [string]$KnownHosts = "$HOME/.ssh/known_hosts"
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$image = 'boutique-ansible:local'
docker build -q -t $image $root
if ($LASTEXITCODE) { throw 'Construction du contrôleur Ansible impossible.' }

$run = @('run','--rm','--mount',"type=bind,src=$root,dst=/work,readonly",
         '--tmpfs','/run/boutique:mode=0700')
if ($Install) {
    $data = terraform "-chdir=$root/../azure" output -json k3s_nodes
    if ($LASTEXITCODE) { throw 'Sortie k3s_nodes absente. Vérifier le répertoire et l''état Terraform.' }
    $hostsJson = ($data -join "`n" | ConvertFrom-Json | ConvertTo-Json -Compress)
    if (![Console]::IsInputRedirected) { $run += '-it' }
    $run += @('--mount',"type=bind,src=$((Resolve-Path -LiteralPath $PrivateKey).Path),dst=/input/key,readonly",
                    '--mount',"type=bind,src=$((Resolve-Path -LiteralPath $KnownHosts).Path),dst=/input/known_hosts,readonly",
                    '-e',"K3S_NODES=$hostsJson")
} else {
    $run += @('--network','none')
}

docker @run $image python controller.py
if ($LASTEXITCODE) { throw 'Échec du contrôle ou de l''installation Ansible.' }

