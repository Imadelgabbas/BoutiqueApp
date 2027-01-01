# TLS interne du laboratoire BoutiqueApp

Le pilote isolé a validé la chaîne Traefik → application → MongoDB. Le script `k8s/upgrade-internal-tls.sh` applique ensuite la migration à un environnement **existant et sain** (dev, recette ou production), sans changer l'image ni réinitialiser MongoDB.

## Exécution
Depuis la racine du dépôt sur le serveur K3s, après la création du laboratoire et la première livraison de l'environnement :
```bash
sudo bash k8s/upgrade-internal-tls.sh dev
sudo bash k8s/upgrade-internal-tls.sh recette
# Uniquement après la première livraison de production approuvée :
sudo bash k8s/upgrade-internal-tls.sh production
```
Chaque passage crée une CA et des certificats spécifiques, utilise des Secrets Kubernetes et passe MongoDB en preferTLS, puis requireTLS après la migration de l'application. La validation du certificat est conservée. Le serveur Traefik utilise un IngressRoute et ServersTransport avec vérification du certificat du backend, une politique réseau limite les ports. Les données et images des déploiements existants ne sont pas modifiées. En cas d'échec, une restauration du template initial et de l'Ingress est tentée ; vérifier la santé avant toute nouvelle tentative. Le script refuse d'écraser des certificats préexistants. La CA privée éphémère n'est pas conservée : prévoir une rotation contrôlée avant expiration (180 jours pour les certificats).

L'ancienne commande de provisionnement ne doit pas réécrire un environnement sécurisé. La garde dans lab.sh détecte le nouvel IngressRoute. La CI recette modifie uniquement le digest de l'image ; le template TLS reste en place.

Les tests de succès attendus comprennent auth ping TLS, refus du MongoDB clair, quatre routes HTTPS 200, vérification Traefik active, app et DB Ready. Le trafic interne de supervision est une question séparée : ne pas confondre TLS sur les trois parcours métier avec chiffrement de toutes les communications Prometheus/Grafana/Alloy.


## TLS de la collecte des journaux
La migration réelle `k8s/upgrade-logs-tls.sh` a réussi après deux essais restaurés : Loki HTTPS Ready, requête HTTP refusée, Alloy et Grafana configurés pour vérifier le certificat Loki. La requête Grafana du tableau de bord à 7 panneaux a réussi y compris Journaux. Le monitoring reste privé ; le TLS de tous les échanges internes Prometheus/collecteurs n'est pas généralisé. La collecte Alloy existante couvre dev et recette. Ne pas réappliquer silencieusement les manifests HTTP après cette migration. Exécuter le script après l'installation initiale de la supervision, et prévoir une rotation des certificats avant expiration.

## Supervision de production et TLS principal
Les scripts `k8s/upgrade-monitoring-coverage.sh`, `k8s/upgrade-core-monitoring-tls.sh`, `k8s/upgrade-grafana-tls.sh` et `k8s/upgrade-exporter-tls.sh` travaillent sur un laboratoire existant en préservant les configurations et les images de l'application. Les certificats sont créés dans les Secrets Kubernetes ; les CA publiques sont utilisées pour vérifier les scrapes. Ne pas relancer une migration si ses Secrets existent sans vérifier l'état réel.

Le journal de production synthétique est retrouvé par Alloy → Loki → Grafana. Le huitième panneau affiche la disponibilité observée sur les échantillons présents (au moins une réplique prête), avec cible 99,5 %. Les périodes de VM désallouées ne constituent pas une mesure SLA continue. Les mesures durant les tests sont inférieures à la cible.

Prometheus et Alertmanager acceptent HTTPS et rejettent HTTP ; Prometheus découvre l'Alertmanager par HTTPS, les scrapes des services principaux utilisent leur CA, Grafana répond en HTTPS et les huit panneaux sont vérifiés. Le test Mailpit via HTTPS Alertmanager reçoit une alerte en 6,18 s. Le TLS natif node-exporter et kube-state-metrics a été vérifié. Ne pas confondre ces preuves avec un chiffrement total de chaque flux interne du cluster : les collecteurs secondaires et les métriques système doivent être évalués séparément.

Pour une nouvelle installation, installer le monitoring initial puis exécuter les migrations progressivement, en vérifiant l'état après chaque script. En cas de restauration automatique, vérifier les déploiements avant un nouveau test. Le certificat Grafana comprend localhost ; pour le navigateur, récupérer uniquement la CA/certificat public et la faire vérifier, sans contourner l'avertissement TLS.

### Extension Traefik et nœuds
`k8s/upgrade-traefik-metrics-tls.sh` sécurise l'entrypoint métriques Traefik et vérifie les douze routes métier après le redémarrage. Le test réel a réussi. Les endpoints reloader ont été testés avec HTTPS, puis restaurés car non confirmés. Les scrapes CoreDNS restent HTTP privé ; les deux scrapes reloader HTTP sont down. Le chiffrement des principaux flux métier et de supervision est prouvé, mais le TLS de chaque collecteur système n'est pas intégral. La règle NSG node-exporter autorise TCP 9100 uniquement entre les deux adresses privées des nœuds ; le test final relève 2/2 cibles HTTPS Up. Ne jamais ouvrir ces ports publiquement.
