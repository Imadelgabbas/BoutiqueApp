#requires -Version 7.3
param([Parameter(Mandatory)][string]$Repository,[Parameter(Mandatory)][string]$Workspace,[string]$Commit='27473c9c421cb1328a571fba98223e8bc58d6ff3',[ValidateSet('italynorth','polandcentral','norwayeast')][string]$Region='polandcentral',[ValidateSet('auto','1','2','3')][string]$Zone='auto',[ValidateSet(1,2)][int]$Cycles=2,[switch]$PlanOnly,[Parameter(Mandatory)][string]$ExpectedSubscription)
$ErrorActionPreference='Stop';$PSNativeCommandUseErrorActionPreference=$true
$repo=(Resolve-Path -LiteralPath $Repository).Path
$full=[IO.Path]::GetFullPath($Workspace)
if((Split-Path $full -Leaf) -ne 'recreation-proof-20270101' -or (Test-Path -LiteralPath $full)){throw 'Workspace must be new and have exact proof folder name'}
if($Commit -notmatch '^[a-fA-F0-9]{40}$'){throw 'Commit must be exact SHA'}
if((git -C $repo rev-parse "$Commit^{commit}").Trim() -ne $Commit){throw 'Commit missing locally'}
if($full -like ($repo.TrimEnd('\')+'\*')){throw 'Workspace must be outside original checkout'}
$runner=Join-Path $PSScriptRoot 'recreate-proof-regional.ps1'
if(!(Test-Path -LiteralPath $runner)){throw 'Missing verified runner'}
New-Item -ItemType Directory -Path $full|Out-Null
$archive=Join-Path $full 'source.zip'
git -C $repo archive --format=zip -o $archive $Commit
Expand-Archive -LiteralPath $archive -DestinationPath "$full\source"
$tf="$full\source\infra\azure"
if((Resolve-Path -LiteralPath $tf).Path -ne $tf){throw 'Unexpected path'}
foreach($f in 'backend.tf','relay.tf'){Rename-Item -LiteralPath "$tf\$f" -NewName "$f.disabled"}
$utf=[Text.UTF8Encoding]::new($false)
$main=[IO.File]::ReadAllText("$tf\main.tf")
$main=$main.Replace('name     = "rg-boutiqueapp-emsi"','name     = "rg-boutiqueapp-recreate-proof-20270101"').Replace('location = "francecentral"','location = var.proof_region').Replace('tags     = { project = "BoutiqueApp", usage = "emsi" }','tags     = { project = "BoutiqueApp", usage = "recreation-proof-20270101" }').Replace('  relay_identity = azurerm_user_assigned_identity.actions[each.key].id',('  vm_size        = var.proof_vm_size'+[char]10+'  vm_zone        = var.proof_vm_zone'))
if($main.Contains('rg-boutiqueapp-emsi"') -or $main.Contains('relay_identity') -or !$main.Contains('rg-boutiqueapp-recreate-proof-20270101')){throw 'Isolation transform failed'}
[IO.File]::WriteAllText("$tf\main.tf",$main,$utf)
$node=[IO.File]::ReadAllText("$tf\modules\node\main.tf")
$node=$node.Replace('zone = "3"','zone = var.vm_zone == "auto" ? null : var.vm_zone').Replace('size                            = "Standard_B2as_v2"','size                            = var.vm_size').Replace('zones               = [local.zone]','zones               = local.zone == null ? null : [local.zone]')
$node=[regex]::Replace($node,'(?m)^  identity \{\r?\n    type         = "UserAssigned"\r?\n    identity_ids = \[var\.relay_identity\]\r?\n  \}\r?\n','')
$node=$node.Replace('variable "relay_identity" { type = string }',('variable "vm_size" { type = string }'+[char]10+'variable "vm_zone" { type = string }'))
if($node.Contains('relay_identity') -or $node.Contains('UserAssigned') -or !$node.Contains('var.vm_zone == "auto"')){throw 'Isolation transform failed'}
[IO.File]::WriteAllText("$tf\modules\node\main.tf",$node,$utf)
$vars="variable ""proof_region"" { type = string }"+[char]10+"variable ""proof_vm_size"" { type = string }"+[char]10+"variable ""proof_vm_zone"" { type = string }"+[char]10
[IO.File]::WriteAllText("$tf\proof.tf",$vars,$utf)
Copy-Item -LiteralPath $runner -Destination "$full\recreate-proof-regional.ps1"
terraform "-chdir=$tf" fmt -recursive
& "$full\recreate-proof-regional.ps1" -Region $Region -Zone $Zone -Cycles $Cycles -PlanOnly:$PlanOnly -ExpectedSubscription $ExpectedSubscription
