# Livrer Maison Cuir avec GitHub Actions

## Ce qui se passe après un push

1. Le workflow `ci.yml` démarre sur les push et les pull requests. Les branches de travail n’ont accès à aucun identifiant Kubernetes.
2. Gitleaks inspecte les fichiers et les nouveaux commits. Pour une nouvelle branche, la comparaison part de l’ancêtre commun avec `origin/master`. Un audit complet de l’historique et la révocation des anciens secrets restent des opérations distinctes.
3. Trivy vérifie les dépendances et la configuration. Le SDK .NET 10 restaure les paquets, exécute les analyseurs .NET en mode recommandé et compile en Release. Les avertissements de qualité sont consignés dans `build.log`. NU1904 et les résultats critiques de Trivy bloquent le pipeline.
4. `Tests/CashDelivery.Tests.csproj` est un exécutable. Le pipeline lance sa DLL avec dotnet-coverage et vérifie le message de réussite. Télécharger l’artefact **rapports** dans Actions pour lire les résultats et `coverage.xml` au format Cobertura. La synthèse indique la couverture du code applicatif.
5. Compose démarre un projet temporaire sur le port 15088. Les contrôles vérifient MongoDB, les pages HTTP et le compte non root. Le script supprime ensuite uniquement les volumes de cette exécution. Trivy analyse l’image finale.
6. Seul un push validé sur `master` déclenche un job de publication disposant de `packages: write`. La publication sur GHCR utilise le jeton temporaire de GitHub et le tag `sha-<commit>`. Le déploiement utilise le digest immuable `sha256`.

## Activation progressive

La livraison de recette sur master dépend de RECETTE_ENABLED. La production exige une approbation GitHub. Sans configuration Kubernetes, un push sur master peut donc publier sur GHCR, mais il ne déploie rien. Le workflow Azure App Service historique est retiré de cette branche. Il existe encore sur les branches non fusionnées.

Avant la première publication, révoquer les anciens secrets exposés et contrôler le contenu de la branche distante. Intégrer le remplacement de l’ancien workflow avant tout push sur master qui risquerait de déclencher Azule. Protéger master, exiger une pull request et le contrôle **checks**. Les paramètres GitHub sont à configurer dans le dépôt distant.

### Images privées de recette

Après Terraform et K3s, installer une fois le relais et les deux services avec `pwsh -File infra/install-relay.ps1` et `pwsh -File infra/install-cache.ps1`. Les deux VM doivent être en marche. Leurs services démarrent ensuite automatiquement. Le poste local ne participe plus au transfert d'une version de recette.

1. Le job de publication reconstruit le candidat, teste le site avec MongoDB, contrôle l’image puis publie son digest OCI sur GHCR. Aucun fichier tar de l’image ne figure dans les artefacts publics.
2. Le job de recette lit le digest depuis GHCR avec le jeton temporaire de GitHub. Il dépose l’archive dans le conteneur privé Azure boutique-recette via OIDC. Un seul emplacement cache.tar est réutilisé.
3. Sur chaque nœud, le service boutique-cache consulte Azure toutes les 25 secondes avec son identité managée. Il vérifie le SHA-256, le manifeste et les fichiers avant import dans containerd. Le serveur et l’agent confirment séparément le digest visible via CRI.
4. Les deux confirmations doivent correspondre à la même demande. En cas de délai dépassé, le workflow échoue avant la mise à jour. Sinon le relais exécute la livraison et signe son résultat.

Pour diagnostiquer un nœud, consulter `sudo journalctl -u boutique-cache.service -n 30`. Vérifier aussi le relais sur le serveur. Les demandes expirent après cinq minutes. Relancer la livraison si les VM étaient arrêtées. La procédure de production reste séparée.

### Liaison privée de recette

Terraform sépare les demandes, les réponses et le stockage tfstate. Toutes les 30 secondes, le serveur vérifie les demandes. Seule la branche master peut proposer une image GHCR du dépôt par digest. Le canal devops/ci-cd permet un contrôle en lecture seule. Les demandes expirent après 150 secondes. GitHub vérifie la signature du serveur et un identifiant aléatoire unique.

Après installation de K3s et du compte boutique-deploy en recette, exécuter `pwsh -File infra/install-relay.ps1` pour réinstaller le relais. La clé privée reste sur le serveur. Contrôler ci/relay.pub lors du remplacement du serveur. Pour tester avec les VM démarrées, inclure `[test-k3s]` dans le dernier message de commit poussé sur devops/ci-cd ou relancer le test GitHub existant. Désallouer les VM après la démonstration.

### Production du laboratoire EMSI

Après Terraform et l’installation de K3s, exécuter `pwsh -File infra/production.ps1` depuis la racine avec les deux VM en marche. Ce script initialise une base MongoDB séparée, les secrets et les volumes de production, le service et l’entrée TLS `production.boutique.test`. Le certificat est autosigné et les e-mails sont simulés. Le volume boutique-hero attend le premier pod. Un nouveau déploiement reste à zéro instance tant que la première version n’a pas été approuvée. Relancer la préparation ne remplace pas une version déjà déployée.

Dans GitHub, l’environnement `production` exige la validation du propriétaire Imadelgabbas. Seule la branche `devops/ci-cd` est autorisée et le contournement administrateur est désactivé. L’approbation par le demandeur reste possible pour le projet individuel. Le relais de production dispose de son propre jeton limité, de sa propre clé de signature et d’une identité Azure liée à l’environnement GitHub. Ne pas placer de configuration administrateur du cluster sur GitHub.

### Livraison et approbation

1. En recette, le pipeline habituel utilise master et la variable de dépôt `RECETTE_ENABLED=true`. Une recette réussie produit un justificatif valable 30 jours. Pour la première démonstration, la recette [53073550139](https://github.com/Imadelgabbas/BoutiqueApp/actions/runs/53073550139) est autorisée explicitement par son numéro, son commit et son digest.
2. Inscrire le numéro dans `ci/production-run.txt` et pousser ce changement sur devops/ci-cd. Le workflow vérifie le justificatif. Un push ne suffit pas pour mettre la version en service.
3. Avant toute approbation, démarrer les deux VM avec `pwsh -File infra/lab.ps1 -Action Start`. Attendre la disponibilité de la recette et des deux services de transfert. Les deux nœuds doivent disposer de l’image de recette.
4. Dans Actions → BoutiqueApp production, ouvrir la demande, contrôler la version puis utiliser **Review deployments**, sélectionner **production** et choisir **Approve and deploy** ou refuser. Le relais contrôle que la recette actuelle correspond toujours au digest validé avant de lancer la même image. Une demande envoyée aux VM expire en 150 secondes.
5. Vérifier le déploiement K3s et le site HTTPS. Pour arrêter le laboratoire, exécuter `pwsh -File infra/lab.ps1 -Action Stop` et vérifier que les deux VM sont désallouées.

### Retour arrière

Si le premier déploiement échoue pendant la surveillance, le script tente de remettre la production à zéro instance. Pour les mises à jour suivantes, il tente de restaurer l’image précédente après échec, sans écraser une autre livraison. Il ne restaure pas les données. Pour revenir volontairement à une version antérieure, la revalider en recette puis faire approuver son justificatif.
