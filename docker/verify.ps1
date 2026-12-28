$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $endpoint = docker compose port boutiqueapp 8080
    if ($LASTEXITCODE -ne 0 -or !$endpoint) { throw 'BoutiqueApp indisponible' }
    foreach ($route in '/health/live', '/health/ready', '/', '/Users/Login', '/css/site.css') {
        $response = Invoke-WebRequest -UseBasicParsing -Uri "http://$endpoint$route" -TimeoutSec 15
        if ($response.StatusCode -ne 200) { throw "Erreur HTTP sur $route" }
        Write-Output "HTTP 200 $route"
    }
    docker compose exec -T boutiqueapp sh -ec 'test "$(id -u)" != 0 && test ! -f /app/appsettings.json && test ! -f /app/.env'
    if ($LASTEXITCODE -ne 0) { throw 'Vérifier les permissions et les fichiers de configuration' }
    Write-Output 'Utilisateur non root et fichiers locaux absents du dossier applicatif.'
}
finally { Pop-Location }
