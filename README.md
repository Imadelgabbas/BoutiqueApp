# BoutiqueApp

## TP DevOps · Lancer Maison Cuir avec Docker

Depuis le dossier contenant `docker-compose.yml`, ouvrir PowerShell et démarrer Docker Desktop en mode conteneurs Linux.

```powershell
./docker/init-env.ps1
docker compose config --quiet
docker compose up -d --build --wait
docker compose ps
./docker/verify.ps1
```

1. Le script crée deux mots de passe aléatoires dans `.env` uniquement si le fichier est absent. Conserver ce fichier localement et ne jamais le publier. Pour une installation manuelle, copier `.env.example` vers `.env` et définir deux secrets hexadécimaux distincts.
2. La validation avec `--quiet` vérifie la configuration sans afficher les identifiants.
3. Le Dockerfile compile le projet avec le SDK .NET 10. Seuls les fichiers publiés passent dans l'image ASP.NET finale. Le processus utilise le compte non privilégié `app`. Le fichier `.dockerignore` exclut notamment les paramètres locaux, les sauvegardes et les sorties de compilation Windows.
4. Compose crée un réseau privé au projet. Dans le conteneur web, `localhost` désigne le conteneur lui-même. L'application joint donc MongoDB via le nom de service `mongodb` sur le port 27017. Aucun port de la base n'est publié sur Windows.
5. Au premier démarrage sur un volume vide, MongoDB exécute `docker/init-mongo.js`. L'utilisateur applicatif dispose du rôle `readWrite` sur la seule base `BoutiqueDevOps`. Le mot de passe administrateur reste côté MongoDB.
6. Une fois MongoDB accessible, Compose démarre le site. Ouvrir [Maison Cuir](http://127.0.0.1:5088). Le port 5088 du PC mène au port 8080 du conteneur. Si 5088 est occupé, changer `BOUTIQUE_PORT` dans `.env` et relancer Compose.

### Vérifier le fonctionnement

Les deux services doivent afficher `healthy`. La route `/health/live` vérifie que le processus répond. La route `/health/ready` interroge MongoDB. Le script de vérification teste aussi l'accueil, la connexion et un fichier CSS.

Un nouveau volume démarre vide. Sur ce PC, le volume boutique-original_mongo_data contient une copie indépendante de BoutiqueDatabase au moment de l’import. Les modifications ne sont pas synchronisées. Les trois comptes de démonstration restent dans l’ancien volume boutique-emsi_mongo_data. Les comptes, produits et commandes de l'installation Windows restent séparés. L'envoi de courriels et le téléversement Cloudinary nécessitent des services externes qui ne sont pas configurés dans ce TP. Cette configuration HTTP locale est réservée au développement.

### Arrêter et reprendre

```powershell
docker compose down
docker compose up -d --wait
./docker/verify.ps1
```

Les volumes `mongo_data` et `hero_images` conservent la base et les images du bandeau. Éviter l'option `-v` qui supprime les volumes. Changer les mots de passe dans `.env` ne modifie pas les comptes déjà créés dans MongoDB. Après une modification du code, relancer avec `docker compose up -d --build --wait`.

Pour diagnostiquer un problème, consulter localement `docker compose logs --tail 50 boutiqueapp` ou `docker compose logs --tail 50 mongodb`. Masquer les informations sensibles avant de partager des journaux.

### Configuration des services externes

Garder les secrets hors du dépôt. Pour une exécution .NET hors Docker, fournir les paramètres suivants via les variables d’environnement du processus.

- Pour les images, utiliser `CloudinarySettings__CloudName`, `CloudinarySettings__ApiKey` et `CloudinarySettings__ApiSecret`.
- Pour les courriels, utiliser `SmtpSettings__Host`, `SmtpSettings__Port`, `SmtpSettings__User`, `SmtpSettings__Password` et `SmtpSettings__FromEmail`.

La configuration Compose de démonstration ne transmet pas ces identifiants. Le fichier `.env` local sert à initialiser MongoDB et à choisir le port web. Conserver les données de démonstration, les sauvegardes et les secrets en dehors des commits.

## GitHub Actions

Consulter le [guide CI/CD](docs/ci-cd.md) pour les contrôles, la publication sur GHCR, les prérequis Kubernetes et la promotion manuelle. Les déploiements restent désactivés tant que les environnements ne sont pas prêts.

## Laboratoire Azure et K3s

[Reprendre et arrêter la démonstration](docs/laboratoire.md) · [Rapport actualisé](docs/rapport-boutiqueapp.md) · [PDF (instantané avant contrôle Cloudinary)](docs/rapport-boutiqueapp-actualise.pdf) · [PDF initial](docs/rapport-boutiqueapp.pdf) · [Résultats Kubernetes](docs/preuves/cluster.txt)
