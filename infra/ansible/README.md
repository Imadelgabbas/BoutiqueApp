# Installer K3s sur les deux VM de BoutiqueApp

Depuis la racine du dépôt, utiliser PowerShell 7 et Docker Desktop en mode conteneurs Linux. Le contrôleur Ansible tourne sur le PC dans un conteneur jetable. Sa première construction télécharge Python, OpenSSH et Ansible Core.

## Tester sans créer de VM

```powershell
pwsh -NoProfile -File ./infra/ansible/run.ps1
```

Sans option, le conteneur de test est isolé du réseau. Il vérifie la syntaxe de site.yml et les modèles du serveur et de l’agent. Le test utilise deux IP fictives. Il ne valide ni la connexion SSH ni l’installation sur Ubuntu.

## Installer uniquement après la création des VM

1. Vérifier que la sortie `terraform -chdir=infra/azure output -json k3s_nodes` contient le serveur et l’agent attendus. Le script lit cette sortie sans modifier les ressources. Les deux VM Ubuntu doivent accepter SSH depuis l’IP autorisée par Terraform.
2. Utiliser la clé privée correspondant à la clé publique des VM. Vérifier les empreintes SSH auprès d’Azure avant de les accepter sur le PC. Pour chaque VM, comparer l’empreinte présentée par `ssh azureuser@IP_PUBLIQUE` à celle obtenue dans Azure Run Command avec `ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub` pour une clé hôte Ed25519. Ansible exige des hôtes connus.
3. Dans un terminal interactif, lancer la commande suivante. Adapter les chemins si nécessaire.

```powershell
pwsh -NoProfile -File ./infra/ansible/run.ps1 -Install -PrivateKey "$HOME/.ssh/boutiqueapp/id_rsa" -KnownHosts "$HOME/.ssh/known_hosts"
```

Le conteneur monte uniquement les deux fichiers SSH en lecture seule et le répertoire Ansible. La copie de travail de la clé est en mémoire. Entrer la phrase secrète si ssh-add la demande. Ne jamais placer de clé privée ou de jeton dans le dépôt.

Le serveur 10.30.1.10 démarre en premier. L’agent 10.30.1.11 rejoint son API privée sur TCP 6443 avec un jeton dédié. Flannel utilise WireGuard sur UDP 51820 et les métriques utilisent TCP 10250. Le binaire Linux x86-64 est fixé dans site.yml avec son empreinte SHA-256. Mettre à jour ces deux valeurs ensemble.

## Contrôler le résultat

Le scénario attend les deux nœuds Ready puis le déploiement de CoreDNS. Sur le serveur, vérifier avec `sudo /usr/local/bin/k3s kubectl get nodes -o wide`. Relancer le scénario sans modification et vérifier le récapitulatif Ansible pour démontrer l’idempotence réelle. Le serveur unique ne fournit pas de haute disponibilité du plan de contrôle.

Ce scénario prépare Kubernetes. L’installation des environnements de BoutiqueApp, du stockage applicatif et de la supervision vient ensuite.

