# BoutiqueApp sur K3s

[Rapport actualisé](rapport-boutiqueapp.md) · [PDF (instantané avant contrôle Cloudinary)](rapport-boutiqueapp-actualise.pdf) · [PDF initial](rapport-boutiqueapp.pdf) · [Mesures brutes du cluster](preuves/cluster.txt) · [CI du commit initial](https://github.com/Imadelgabbas/BoutiqueApp/actions/runs/52877758493)

## Reprendre la démonstration sous PowerShell 7.3 ou plus récent

Depuis la racine avec Azure CLI connecté à Azure for Students, vérifier que l’IP publique du PC correspond au /32 dans infra/azure/admin.auto.tfvars.json. Si elle a changé, corriger le CIDR et contrôler le plan Terraform avant une mise à jour de la règle. Ne pas ouvrir le pare-feu à tout Internet.

```powershell
pwsh -File infra/lab.ps1 -Action Status
pwsh -File infra/lab.ps1 -Action Start
pwsh -File infra/lab.ps1 -Action Grafana
```

Le démarrage relance la facturation du calcul. Attendre quelques minutes après le démarrage. Le tunnel Grafana reste au premier plan sur https://localhost:3000 (certificat Grafana à vérifier ; ne pas ignorer les avertissements du navigateur). Les identifiants administrateur sont dans le secret supervision-grafana du namespace monitoring. Ne jamais les montrer dans une capture. Ctrl+C ferme le tunnel. Pour la démonstration, utiliser un compte de lecture.

Depuis le serveur, les commandes suivantes vérifient l’état et les panneaux, sans révéler les identifiants.

```bash
cd ~/boutique-emsi
sudo k3s kubectl get nodes
sudo k3s kubectl get pods -A
sudo k3s kubectl get hpa -A
sudo bash k8s/verify-internal-tls.sh
sudo python3 k8s/check-grafana.py
```

Les noms dev.boutique.test, recette.boutique.test et production.boutique.test nécessitent une résolution locale vers l’IP publique du serveur. Pour chaque nom, récupérer uniquement le certificat public avec SSH vérifié et utiliser curl --cacert et --resolve. Les certificats autosignés expirent après 90 jours. Il faut renouveler les secrets TLS avant cette échéance.

## Tests qui modifient le labo

Sur le serveur, depuis ~/boutique-emsi, lancer séparément les tests. Éviter toute utilisation avec des données réelles.

- `sudo bash k8s/verify.sh` teste les routes, l’isolation et le rollback en recette.
- `sudo python3 k8s/load-test.py` sollicite le catalogue de recette pendant 90 secondes.
- `sudo bash k8s/alert-test.sh` suspend temporairement MongoDB de dev. En cas d’interruption, vérifier les pods et rétablir si nécessaire avec `sudo k3s kubectl -n dev scale deployment mongodb --replicas=1`.

Après la démonstration, depuis le PC, arrêter le calcul et vérifier deux lignes VM deallocated.

```powershell
pwsh -File infra/lab.ps1 -Action Stop
```

## Reconstituer le laboratoire

Les prérequis sont indiqués dans [Terraform](../infra/azure/README.md) et [Ansible](../infra/ansible/README.md). Le stockage distant, les clés et le fichier CIDR doivent exister. Les VM déjà créées et désallouées ont uniquement besoin de Start.

- Configure installe Ansible via Docker, configure les machines existantes en marche, importe une image locale et déploie le labo.
- Provision ajoute la création facturable des ressources Terraform manquantes avant Configure. La commande `pwsh -File infra/lab.ps1 -Action Provision` applique un plan sans nouvelle question. Elle refuse les modifications et suppressions. Vérifier le code, la cible, les quotas et les coûts avant utilisation. Le chemin complet n’a pas été rejoué depuis zéro.
- Les volumes local-path dépendent du disque de chaque VM. Avant de détruire ou remplacer une VM, sauvegarder les bases et les fichiers. Le stockage Terraform ne sauvegarde pas les données applicatives.

Le namespace production contient une application réellement déployée à partir du digest approuvé. La CI master #28 a validé la recette ; la production conserve son digest approuvé. Voir [la procédure de livraison](ci-cd.md). Ne jamais promouvoir implicitement une nouvelle version. Les VM sont désallouées après les contrôles pour préserver le crédit Azure.
