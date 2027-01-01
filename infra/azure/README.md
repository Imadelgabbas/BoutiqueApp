# BoutiqueApp sur deux VM Azure pour K3s

Terraform prépare les machines et leur réseau. L’installation de K3s avec Ansible est une étape distincte. Le serveur et l’agent sont dans la même zone. Ce montage pédagogique ne garantit pas la haute disponibilité.

| Rôle | Adresse privée | Taille | Système |
| --- | --- | --- | --- |
| server | 10.30.1.10 | B2as_v2, 2 vCPU, 8 Gio | Ubuntu 24.04, SSD 64 Gio |
| agent | 10.30.1.11 | B2as_v2, 2 vCPU, 8 Gio | Ubuntu 24.04, SSD 64 Gio |

Le groupe `rg-boutiqueapp-emsi` est dédié à ce projet en France centrale, zone 3. Chaque VM dispose de sa propre IPv4 publique pour l’accès sortant. Le groupe de sécurité limite SSH et HTTPS à l’IPv4 de l’administrateur. Le port 6443 est accessible depuis l’agent vers le serveur sur le réseau privé. Les ports UDP 51820 et TCP 10250 sont réservés aux deux nœuds.

## État distant et clé SSH

Le groupe séparé `rg-boutiqueapp-tfstate` contient le stockage du projet. Ce groupe reste en place quand on recrée les VM. Le backend Azure utilise Microsoft Entra via Azure CLI, sans clé de stockage. Le conteneur privé `tfstate` conserve `boutiqueapp/k3s.tfstate`. Terraform verrouille ce blob pendant ses opérations. Ne pas supprimer le groupe ni remplacer le fichier manuellement. Le versionnement et la récupération après suppression sont activés. La rétention des éléments supprimés est de sept jours.

Sur ce PC, les fichiers locaux ci-dessous existent déjà. Pour réinitialiser le dossier après un nouveau clonage, utiliser le même abonnement et le même compte de stockage. Il faut le rôle Storage Blob Data Contributor sur le conteneur. Depuis ce dossier, avec PowerShell 7 et Azure CLI connecté au compte étudiant, vérifier que le nom retourné correspond à l’unique stockage du groupe.

```powershell
az account show --query name
$sa = @(az storage account list -g rg-boutiqueapp-tfstate --query "[].name" -o tsv)
if ($sa.Count -ne 1 -or !$sa[0]) { throw 'Stockage à vérifier' }
'storage_account_name = "' + $sa[0] + '"' | Set-Content azure.tfbackend -Encoding utf8NoBOM
$key = (Get-Content -Raw "$HOME/.ssh/boutiqueapp/id_rsa.pub" -ErrorAction Stop).Trim()
@{ssh_public_key=$key} | ConvertTo-Json | Set-Content ssh.auto.tfvars.json -Encoding utf8NoBOM
```

La clé privée reste sur le PC, sous `~/.ssh/boutiqueapp/id_rsa`. Ne jamais la copier dans le dépôt ou dans Terraform. Les fichiers azure.tfbackend et ssh.auto.tfvars.json sont ignorés par Git.

## Vérifier sans créer les VM

```powershell
terraform init "-backend-config=azure.tfbackend"
terraform fmt -check -recursive
terraform validate
pwsh -NoProfile -File ./preview.ps1
```

Le plan utilise une adresse fictive (192.0.2.10/32) pour simuler l’accès administrateur. Il ne réserve pas de capacité. Sur un projet vierge, attendre 11 créations dont deux VM.

## Avant un déploiement réel

- Fournir `admin_cidr` avec son IPv4 publique réelle suivie de /32. Refaire un plan avec cette valeur et vérifier les coûts avant toute création.

- Après création, lire `terraform output -json k3s_nodes` pour préparer l’inventaire Ansible. Configurer K3s avec les IP privées et Flannel `wireguard-native` sur le serveur, car le réseau n’autorise pas VXLAN. Ne pas publier le jeton du cluster.
- Prévoir un accès privé pour le déploiement depuis GitHub Actions et une entrée HTTPS adaptée à la démonstration. Voir [le guide CI/CD](../../docs/ci-cd.md).


## Images Cloudinary

Docker Compose lit CLOUDINARY_CLOUD_NAME, CLOUDINARY_API_KEY et CLOUDINARY_API_SECRET dans le fichier .env local à la racine. Après une rotation, exécuter `docker compose up -d --wait`. Ne jamais publier le fichier .env ni la sortie complète de docker compose config.

Pour Kubernetes, fournir les paramètres CloudinarySettings__CloudName, CloudinarySettings__ApiKey et CloudinarySettings__ApiSecret dans le secret boutique-settings de chaque environnement. Garder les valeurs hors du code et des fichiers Terraform.

