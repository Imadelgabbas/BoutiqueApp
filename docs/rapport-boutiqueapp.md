## BoutiqueApp sur Azure

### Objectif

Automatiser la livraison de Maison Cuir, une application ASP.NET Core MVC avec MongoDB. Le périmètre vérifié comprend le développement et la recette. L’espace production est réservé à une mise en service après approbation.

### Du code au cluster

GitHub Actions a compilé et testé le commit a4951c1. Pour la démonstration, Docker a construit l’image sur le PC. Le transfert par SSH a alimenté le stockage local des images de chaque nœud K3s. Le chemin GitHub vers le cluster reste à tester.

### Réseau et accès

Azure héberge deux VM Ubuntu 24.04 en France centrale, zone 3. Chaque B2as_v2 dispose de 2 vCPU, 8 Gio et un SSD de 64 Gio. Une règle /32 limite SSH et HTTPS à l’adresse du poste. L’API Kubernetes reste privée. WireGuard chiffre le trafic du réseau de pods entre machines.

### Limites de disponibilité

Les deux machines partagent la même zone. Le serveur unique et les volumes locaux sont des points de défaillance. Trois réplicas de l’application peuvent dépendre du même nœud de stockage. La disponibilité de 99,5 % reste à mesurer sur une période représentative.

## Infrastructure reproductible

### Terraform

Le déploiement a créé onze ressources, dont un groupe, un réseau, un sous-réseau, un groupe de sécurité et son association, deux adresses publiques, deux interfaces et deux VM. Le module node décrit les deux machines. Le stockage Azure Blob séparé conserve les versions de l’état. Le verrou a été acquis puis libéré pendant le plan.

### Ansible

L’inventaire provient de terraform output. Le serveur initialise le cluster. L’agent le rejoint par son IP privée avec un jeton dédié. Le binaire K3s v1.37.4+k3s1 est vérifié par SHA-256. Les deux nœuds sont passés à Ready, puis le scénario a contrôlé CoreDNS.

### Deux exécutions réelles

Le premier passage a réalisé neuf changements sur chaque VM. Le deuxième a indiqué zéro changement, zéro échec et zéro hôte inaccessible. Ce test montre que la configuration peut être rejouée sur ces deux machines.

### Coûts et reprise

Le calcul des deux VM représente environ 0,17 USD par heure au tarif consulté. La désallocation arrête le calcul. Les deux disques et les deux IP représentent encore environ 0,20 USD par huit heures, hors opérations et autres services. Le scénario complet de destruction puis recréation n’a pas été exécuté.

## Tests de livraison

### Applications et données

Les namespaces dev et recette ont chacun une base MongoDB de test, leurs secrets et leurs volumes. Sur chacun, les pages d’accueil, catalogue, connexion et santé ont renvoyé HTTP 200. Le service de messagerie est simulé par une configuration locale sans envoi réel. La base personnelle n’a pas été transférée.

### Isolation

Chaque application a pu joindre sa base sur le port 27017. Les deux connexions croisées ont échoué. Le compte de déploiement de développement a le droit de corriger le déploiement BoutiqueApp et ne peut pas lire directement les secrets.

### Retour arrière en recette

La modification temporaire d’une variable a créé une révision Kubernetes. Le premier retour à la révision précédente a pris 10 s avec une réponse 502 transitoire. Après ajout d’un délai d’arrêt et d’une attente de disponibilité, le second test a pris 7 s jusqu’au contrôle HTTPS réussi. Il s’agit d’un retour de configuration, pas d’une restauration de base.

### Charge du catalogue

Depuis la VM serveur, quatre clients ont interrogé /Produits pendant 90 s, à 40 requêtes/s maximum au total. Le test a enregistré 3 543 réponses HTTP 200, zéro erreur, 95 % des réponses en 30,57 ms ou moins. Le HPA est passé de 1 à 2 puis 3 réplicas. Cette mesure sur données de test ne représente pas la latence Internet.

## Supervision et limites

### Sept panneaux Grafana

Prometheus collecte les mesures du cluster et du routeur Traefik. Le tableau BoutiqueApp regroupe instances, CPU, mémoire, latence p95, erreurs HTTP, alertes et logs centralisés par Alloy et Loki. Les sept requêtes ont été exécutées depuis Grafana. Les mesures HTTPS couvrent le point d’entrée commun.

### Incident contrôlé en développement

La mise à zéro temporaire du déploiement MongoDB de dev a déclenché trois alertes visibles dans Alertmanager. La recette est restée disponible pendant le contrôle. Après restauration du déploiement, les sondes de santé ont réussi et les alertes sont revenues à zéro.

### Première observation dans Alertmanager

BoutiqueErreursHTTP à 16 s, MongoIndisponible à 46 s et BoutiqueIndisponible à 76 s. La fenêtre glissante des erreurs HTTP peut inclure des requêtes antérieures. Aucun e-mail ou message Slack n’a été envoyé.

### À terminer avant remise

Valider la protection GitHub, la livraison automatique en recette sur le réseau privé, l’approbation et la publication en production. Ajouter la notification externe, les certificats de confiance, le chiffrement interne complet, la sauvegarde et le test de recréation. Compléter par des captures et un bilan personnel.
