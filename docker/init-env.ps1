# À exécuter une seule fois. Ne jamais remplacer les identifiants d'un volume existant.
$ErrorActionPreference = 'Stop'
$path = Join-Path (Split-Path $PSScriptRoot) '.env'
if (Test-Path -LiteralPath $path) {
    Write-Output 'Configuration .env existante conservée.'
    return
}
function New-BoutiquePassword {
    $buffer = New-Object byte[] 24
    $generator = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $generator.GetBytes($buffer) }
    finally { $generator.Dispose() }
    return [BitConverter]::ToString($buffer).Replace('-', '')
}
$settings = @(
    "MONGO_ROOT_PASSWORD=$(New-BoutiquePassword)"
    "BOUTIQUE_DB_PASSWORD=$(New-BoutiquePassword)"
    "BOUTIQUE_PORT=5088"
)
$settings | Out-File -LiteralPath $path -Encoding ascii -NoClobber
