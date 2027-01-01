# Livrer Maison Cuir avec GitHub Actions

## Ce qui se passe après un push

1. Le workflow `ci.yml` démarre sur les push et les pull requests. Les branches de travail n’ont accès à aucun identifiant Kubernetes.
2. Gitleaks inspecte les fichiers et les nouveaux commits. Pour une nouvelle branche, la comparaison part de l’ancêtre commun avec `origin/master`. Un audit complet de l’historique et la révocation des anciens secrets restent des opérations distinctes.
3. Trivy vérifie les dépendances et la configuration. Le SDK .NET 10 restaure les paquets, exécute les analyseurs .NET en mode recommandé et compile en Release. Les avertissements de qualité sont consignés dans `build.log`. NU1904 et les résultats critiques de Trivy bloquent le pipeline.
4. `Tests/CashDelivery.Tests.csproj` est un exécutable. Le pipeline lance sa DLL avec dotnet-coverage et vérifie le message de réussite. Télécharger l’artefact **rapports** dans Actions pour lire les résultats et `coverage.xml` au format Cobertura. La synthèse indique la couverture du code applicatif.
5. Compose démarre un projet temporaire sur le port 15088. Les contrôles vérifient MongoDB, les pages HTTP et le compte non root. Le script supprime ensuite uniquement les volumes de cette exécution. Trivy analyse l’image finale.
6. Seul un push validé sur `master` déclenche un job de publication disposant de `packages: write`. La publication sur GHCR utilise le jeton temporaire de GitHub et le tag `sha-<commit>`. Le déploiement utilise le digest immuable `sha256`.

## Activation progressive

Les deux indicateurs de déploiement sont désactivés par défaut. Sans configuration Kubernetes, un push sur master peut donc publier sur GHCR, mais il ne déploie rien. Le workflow Azure App Service historique est retiré de cette branche. Il existe encore sur les branches non fusionnées.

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

La recette utilise le sujet OIDC de branche. Le secret KUBE_CONFIG_B64 et la connexion directe ci-dessous concernent uniquement la production qui reste désactivée.

### Prérequis

- Créer un environnement GitHub `production` avec une restriction de déploiement à master. Prévoir une approbation supplémentaire par reviewer pour la production si un encadrant est disponible.
- Préparer les namespaces recette et production. Pour la production uniquement, prévoir une API joignable par le runner. Utiliser un runner de déploiement dédié si l’API est privée. Ne pas publier l’API sans contrôle d’accès.
- Fournir dans chaque environnement le secret `KUBE_CONFIG_B64` contenant un kubeconfig autonome encodé en base64. Utiliser un compte dédié par namespace, sans droits administrateur. L’encodage base64 ne chiffre rien. Limiter les droits au Deployment boutiqueapp (lecture, suivi et modification). Protéger ce compte comme un accès sensible car modifier un pod peut donner accès aux secrets montés.
- Pour la production, créer le secret de tirage GHCR `ghcr-pull` et le volume persistant `boutique-hero` accessible à l’UID 1654. Pour une mise à jour avec chevauchement des pods, prévoir un stockage partagé compatible.
- Préparer le Secret Kubernetes `boutique-settings` avec les clés `MongoDbSettings__ConnectionString`, `MongoDbSettings__DatabaseName`, `SmtpSettings__Host`, `SmtpSettings__Port`, `SmtpSettings__FromEmail`, `SmtpSettings__User`, `SmtpSettings__Password` et, si besoin, les paramètres Cloudinary du README. Employer deux bases et deux comptes distincts. Ne pas réutiliser les données personnelles de la base locale.
- Les manifestes fournissent un Deployment et un Service interne. L’Ingress TLS, les règles réseau, la gestion des clés ASP.NET et des sessions partagées, le HPA et le monitoring relèvent des étapes infrastructure. Préparer ces éléments avant exposition publique.

### Recette et promotion

Dans Settings → Secrets and variables → Actions → Variables, créer la variable de dépôt `RECETTE_ENABLED` avec la valeur `true` seulement après préparation. La prochaine CI sur master attendra que le déploiement soit prêt. Elle conservera le digest dans un artefact `recette-<tentative>` pendant 30 jours. En cas de relance, relancer tous les jobs.

Après validation fonctionnelle, activer `PRODUCTION_ENABLED=true`. Dans Actions → BoutiqueApp production → Run workflow, choisir master et saisir le numéro situé après `/actions/runs/` dans l’URL de la CI de recette réussie. Le workflow manuel vérifie le dépôt, la branche, le type de déclenchement, le résultat et l’artefact. Il déploie la même image sans recompilation. Un push seul ne déclenche jamais la production.

### Retour arrière

Si le déploiement échoue pendant l’attente, le script tente de restaurer la révision précédente et garde le job en échec. Le premier déploiement doit déjà exister. La livraison remplace uniquement l’image du conteneur boutiqueapp. Elle préserve notamment la configuration SMTP de recette. En recette, conserver imagePullPolicy IfNotPresent pour utiliser le digest déjà chargé sur chaque nœud. Le script ne restaure pas une image si une autre livraison est détectée entre-temps. Une erreur métier détectée plus tard peut être corrigée en relançant le workflow manuel avec le numéro d’une ancienne recette valide dont l’artefact et l’image existent encore. Cette opération restaure l’image, pas les données ni les secrets. Les délais de contrôle sont de 100 secondes par tentative. Chronométrer un incident en recette avant de revendiquer un retour arrière en moins de cinq minutes.
