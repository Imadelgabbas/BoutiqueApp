param([string]$PublicKey)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$account = az account show -o json | ConvertFrom-Json
if ($account.name -ne 'Azure for Students' -or $account.state -ne 'Enabled') {
    throw 'Vérifier le compte Azure étudiant.'
}
$env:ARM_SUBSCRIPTION_ID = $account.id
if ($PublicKey) { $env:TF_VAR_ssh_public_key = $PublicKey }
$env:TF_VAR_admin_cidr = '192.0.2.10/32'
terraform plan -input=false -no-color
exit $LASTEXITCODE
