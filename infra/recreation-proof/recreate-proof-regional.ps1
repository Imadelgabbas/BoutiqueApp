#requires -Version 7.3
param([ValidateSet('italynorth','polandcentral','norwayeast')][string]$Region='polandcentral',[ValidateSet('auto','1','2','3')][string]$Zone='auto',[ValidateSet(1,2)][int]$Cycles=2,[switch]$PlanOnly,[Parameter(Mandatory)][string]$ExpectedSubscription)
$ErrorActionPreference='Stop';$PSNativeCommandUseErrorActionPreference=$true
$base=$PSScriptRoot;$src=Join-Path $base 'source';$tf=Join-Path $src 'infra\azure'
if($tf -ne (Resolve-Path -LiteralPath $tf).Path -or (Split-Path $base -Leaf) -ne 'recreation-proof-20270101'){throw 'Isolated path guard failed'}
$rg='rg-boutiqueapp-recreate-proof-20270101';$sub=$ExpectedSubscription;$label='recreation-proof-20270101'
$img='boutique-recreate:27473c9';$controller='boutique-ansible:recreate-proof'
$sshKey=Join-Path $base 'proof-key';$known=Join-Path $base 'known-hosts-proof';$utf8=[Text.UTF8Encoding]::new($false)
function Guard-Account {
 $a=az account show --only-show-errors -o json|ConvertFrom-Json
 if($a.id -ne $sub -or $a.name -ne 'Azure for Students'){throw 'Wrong subscription'}
 $env:ARM_SUBSCRIPTION_ID=$a.id;$env:ARM_TENANT_ID=$a.tenantId
}
function Check-Group {
 Guard-Account
 if((az group exists -n $rg --subscription $sub --only-show-errors).Trim() -eq 'true'){
  $g=az group show -n $rg --subscription $sub -o json --only-show-errors|ConvertFrom-Json
  if($g.name -ne $rg -or $g.location -ne $Region -or $g.tags.usage -ne $label){throw 'Group identity/tag mismatch; abandon destructive operation'}
  return $true
 }
 return $false
}
$addresses=@('azurerm_resource_group.boutique','azurerm_virtual_network.k3s','azurerm_subnet.nodes','azurerm_network_security_group.nodes','azurerm_subnet_network_security_group_association.nodes')
foreach($role in 'server','agent'){foreach($type in 'azurerm_public_ip','azurerm_network_interface','azurerm_linux_virtual_machine'){$addresses+=('module.node["{0}"].{1}.node' -f $role,$type)}}
function Assert-Plan([string]$plan,[string]$action){
 $p=(terraform "-chdir=$tf" show -json $plan | Out-String)|ConvertFrom-Json -Depth 100
 $changes=@($p.resource_changes);if($changes.Count -eq 0){throw 'Empty plan'}
 foreach($item in $changes){
  if($item.address -notin $addresses){throw "Unexpected plan resource $($item.address)"}
  if(($item.change.actions -join ',') -ne $action){throw "Unexpected action for $($item.address)"}
  $v=if($action -eq 'create'){$item.change.after}else{$item.change.before}
  if($item.type -eq 'azurerm_resource_group' -and ($v.name -ne $rg -or $v.location -ne $Region -or $v.tags.usage -ne $label)){throw 'Resource group plan mismatch'}
  if($v.resource_group_name -and $v.resource_group_name -ne $rg){throw 'Wrong resource group'}
  if($action -eq 'delete' -and !($v.id -ieq "/subscriptions/$sub/resourceGroups/$rg" -or $v.id -ilike "/subscriptions/$sub/resourceGroups/$rg/*")){throw 'Outside temporary group'}
  if($item.type -eq 'azurerm_linux_virtual_machine' -and ($v.size -ne 'Standard_B2as_v2' -or ($Zone -eq 'auto' -and $v.zone) -or ($Zone -ne 'auto' -and $v.zone -ne $Zone))){throw 'Unexpected VM size/zone'}
 }
 if($action -eq 'create' -and $changes.Count -ne $addresses.Count){throw 'Expected exact create-only plan of 11 resources'}
 $changes|ForEach-Object { "PLAN $action $($_.address)"}
}
function Cleanup-Proof {
 if(!(Check-Group)){Write-Output "CLEANUP_GROUP_ABSENT $rg";return}
 if(Test-Path -LiteralPath (Join-Path $tf 'terraform.tfstate')){
  try{
   $destroy=Join-Path $base 'destroy.tfplan'
   terraform "-chdir=$tf" plan -destroy -input=false -no-color "-out=$destroy"
   Assert-Plan $destroy 'delete'
   terraform "-chdir=$tf" apply -input=false -no-color $destroy
  }catch{Write-Warning 'Scoped Terraform cleanup incomplete; fallback to verified temporary group only.'}
 }
 if(Check-Group){az group delete -n $rg --subscription $sub --yes --only-show-errors}
 if(Check-Group){throw 'Temporary group still present'}
 Write-Output "CLEANUP_GROUP_ABSENT $rg"
}
Guard-Account
$policy=az policy assignment list --scope "/subscriptions/$sub" -o json --only-show-errors | ConvertFrom-Json
$allowed=($policy|Where-Object name -eq 'sys.regionrestriction').parameters.listOfAllowedLocations.value
if($Region -notin $allowed){throw 'Region not permitted by subscription policy'}
Write-Output "POLICY_REGION_ALLOWED $Region"
if(Check-Group){throw 'Temporary group existed before this proof'}
if(Test-Path -LiteralPath (Join-Path $tf 'terraform.tfstate')){$state=(terraform "-chdir=$tf" state list|Out-String).Trim();if($state){throw 'Nonempty proof state'}}
if(Test-Path -LiteralPath "$tf\backend.tf"){throw 'Remote backend must be disabled'}
$sku=az vm list-skus -l $Region --size Standard_B2as_v2 --all --query "[?name=='Standard_B2as_v2']" -o json --only-show-errors|ConvertFrom-Json
if(@($sku).Count -ne 1 -or $sku.restrictions.Count -ne 0 -or ($Zone -ne 'auto' -and $Zone -notin $sku.locationInfo.zones)){throw 'SKU restricted'}
$usage=az vm list-usage -l $Region --only-show-errors -o json|ConvertFrom-Json;$cpu=$usage|Where-Object {$_.name.value -eq 'cores'}
$family=$usage|Where-Object {$_.name.value -eq 'standardBasv2Family'}
if(($cpu.limit-$cpu.currentValue) -lt 4 -or ($family.limit-$family.currentValue) -lt 4){throw 'Quota insufficient'}
$addr=(Invoke-RestMethod 'https://api.ipify.org' -TimeoutSec 15).Trim()
if($addr -notmatch '^\d{1,3}(\.\d{1,3}){3}$' -or ($addr.Split('.')|Where-Object {[int]$_ -gt 255})){throw 'Bad public address'}
if(!(Test-Path -LiteralPath $sshKey)){ssh-keygen -q -t ed25519 -N '' -f $sshKey}
$pub=(Get-Content -LiteralPath "$sshKey.pub" -Raw).Trim()
$tfvars=[ordered]@{proof_region=$Region;proof_vm_size='Standard_B2as_v2';proof_vm_zone=$Zone;admin_cidr="$addr/32";ssh_public_key=$pub}
[IO.File]::WriteAllText("$tf\proof.auto.tfvars.json",($tfvars|ConvertTo-Json),$utf8)
terraform "-chdir=$tf" init -backend=false -input=false -lockfile=readonly -no-color
terraform "-chdir=$tf" validate -no-color
$plan=Join-Path $base 'create.tfplan'
terraform "-chdir=$tf" plan -input=false -no-color "-out=$plan"
Assert-Plan $plan 'create'
if($PlanOnly){Write-Output 'CREATE_ONLY_PLAN_VALIDATED';exit 0}
docker build -t $img $src
docker build -t $controller "$src\infra\ansible"
$artifact=Join-Path $base 'app.tar';$lab=Join-Path $base 'lab.tar'
docker save -o $artifact $img
tar -C $src -cf $lab k8s docker/init-mongo.js
for($cycle=1;$cycle -le $Cycles;$cycle++){
 $watch=[Diagnostics.Stopwatch]::StartNew()
 try{
  if(Check-Group){throw 'Group must be absent before recreation'}
  $plan=Join-Path $base "create-$cycle.tfplan"
  terraform "-chdir=$tf" plan -input=false -no-color "-out=$plan"
  Assert-Plan $plan 'create';Write-Output "CYCLE $cycle START"
  terraform "-chdir=$tf" apply -input=false -no-color $plan
  if(!(Check-Group)){throw 'Group creation unconfirmed'}
  $nodes=terraform "-chdir=$tf" output -json k3s_nodes|ConvertFrom-Json
  [IO.File]::WriteAllText($known,'',$utf8)
  foreach($role in 'server','agent'){
   $vm="boutique-k3s-$role"
   $actual=(az network public-ip show -g $rg -n "pip-$vm" --subscription $sub --query ipAddress -o tsv --only-show-errors).Trim()
   if($actual -ne $nodes.$role.ansible_host){throw 'IP does not match isolated group'}
   $msg=az vm run-command invoke -g $rg -n $vm --subscription $sub --command-id RunShellScript --scripts 'cat /etc/ssh/ssh_host_ed25519_key.pub' --query 'value[0].message' -o tsv --only-show-errors
   if(($msg -join ' ') -notmatch '(ssh-ed25519 AAAA[A-Za-z0-9+/=]{50,120})'){throw 'Cannot pin new host key'}
   [IO.File]::AppendAllText($known,("$actual "+$Matches[1]+[char]10),$utf8)
  }
  $inventory=$nodes|ConvertTo-Json -Depth 5 -Compress
  $ansArgs=@('run','--rm','--mount',"type=bind,src=$src\infra\ansible,dst=/work,readonly",'--tmpfs','/run/boutique:mode=0700','--mount',"type=bind,src=$sshKey,dst=/input/key,readonly",'--mount',"type=bind,src=$known,dst=/input/known_hosts,readonly",'-e',"K3S_NODES=$inventory",$controller,'python','controller.py')
  docker @ansArgs
  Write-Output "CYCLE $cycle ANSIBLE_K3S_OK"
  $opts=@('-o','StrictHostKeyChecking=yes','-o',"UserKnownHostsFile=$known",'-o','HostKeyAlgorithms=ssh-ed25519','-o','IdentitiesOnly=yes','-o','ConnectTimeout=20','-o','ServerAliveInterval=30','-o','ServerAliveCountMax=3','-i',$sshKey)
  foreach($role in 'server','agent'){
   $dest='azureuser@'+$nodes.$role.ansible_host
   scp -q @opts $artifact ($dest+':boutique-proof-image.tar')
   ssh @opts $dest 'sudo k3s ctr images import --no-unpack boutique-proof-image.tar && rm boutique-proof-image.tar'
  }
  $server='azureuser@'+$nodes.server.ansible_host
  scp -q @opts $lab ($server+':boutique-proof-lab.tar')
  $cmd='mkdir -p boutique-proof && tar -xf boutique-proof-lab.tar -C boutique-proof && cd boutique-proof && sed -i ''s/\r$//'' k8s/*.sh docker/init-mongo.js && sudo timeout 840 bash k8s/lab.sh boutique-recreate:27473c9 && sudo timeout 240 bash k8s/lab.sh example.invalid/boutiqueapp:pending --prepare-production && sudo k3s kubectl -n production set image deployment/boutiqueapp boutiqueapp=boutique-recreate:27473c9 && sudo k3s kubectl -n production scale deployment/boutiqueapp --replicas=1 && sudo k3s kubectl -n production rollout status deployment/boutiqueapp --timeout=180s && sudo k3s kubectl get nodes && sudo k3s kubectl get deployment -A'
  ssh @opts $server $cmd
  ssh @opts $server 'cd boutique-proof && for ns in dev recette production; do sudo timeout 360 bash k8s/upgrade-internal-tls.sh "$ns" || exit; done && sudo timeout 720 bash k8s/monitor.sh && sudo timeout 420 bash k8s/upgrade-logs-tls.sh && sudo timeout 240 bash k8s/verify-internal-tls.sh && sudo python3 k8s/check-grafana.py'
  Write-Output "CYCLE $cycle APPLICATION_AND_MONITORING_OK"
 }finally{
  Cleanup-Proof
  Write-Output "CYCLE $cycle ELAPSED_SECONDS=$([int]$watch.Elapsed.TotalSeconds)"
 }
}
Write-Output "RECREATION_PROOF_COMPLETE_CYCLES=$Cycles"
