# Test volontairement séparé du contrôle courant car il interrompt le site local.
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $marker = [Guid]::NewGuid().ToString('N')
    function Invoke-BoutiqueProbe([string] $command) {
        $script = "const d=db.getSiblingDB('BoutiqueDevOps'); d.auth('boutique', process.env.BOUTIQUE_DB_PASSWORD); const probe=d.getCollection('Probe_$marker'); " + $command
        docker compose exec -T mongodb mongosh --quiet --eval $script
        if ($LASTEXITCODE -ne 0) { throw 'Échec du contrôle MongoDB' }
    }
    Invoke-BoutiqueProbe "probe.insertOne({_id: '$marker'})"
    docker compose up -d --force-recreate --no-build --wait --wait-timeout 150
    if ($LASTEXITCODE -ne 0) { throw 'Échec de la recréation des services' }
    Invoke-BoutiqueProbe "if (!probe.findOne({_id: '$marker'})) throw Error('Document absent'); probe.drop()"
    Write-Output 'Document retrouvé après recréation des conteneurs. Collection temporaire supprimée.'
}
finally { Pop-Location }
