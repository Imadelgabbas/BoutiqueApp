# Validation master et TLS des trois environnements — 1 janvier 2027

## CI/CD
La [PR #2](https://github.com/Imadelgabbas/BoutiqueApp/pull/2) a été fusionnée dans master : 27524ca73e3fe6ff9dc24aeab5298d053565e5f7. [CI de master 53155421728](https://github.com/Imadelgabbas/BoutiqueApp/actions/runs/53155421728) : checks, publish, recette tous réussis. Le reçu d'artefact et la lecture Kubernetes indépendante confirment le digest recette 8c5b2e2a838e350396bc24f0c4b8f2f84c11ec1a0501250984a9cf2fa2378b3c. Production conserve le digest approuvé 2125b245ec20bf02d9a980dd2b8cdcf9cb7a4cf54cb61819a86442105562a544 ; aucune nouvelle promotion de production.

Les artefacts de cette CI (ZIP SHA256 ac068037f2c7204e6b7cbd005fad4e2b1e0e70d17ad2bee27b5115b4de8792e2) confirment 140 tests, couverture de lignes 11,08 %, branches 9,45 %, et Semgrep 218 cibles, 13 INFO, aucune erreur de scan.

## TLS métier réellement validé
Chaque environnement dev, recette, production, sur son déploiement existant : MongoDB TLS authentifié ping=1 ; MongoDB refuse le clair ; Traefik vérifie le certificat du backend (insecureSkipVerify=false) ; application à HTTPS uniquement et ports historiques alignés. Contrôle indépendant : 12 réponses HTTPS 200, sans ignorer la validation de certificat, pour /health/ready, /, /Produits et /Users/Login. Deux nœuds Ready, Loki/Alloy/Grafana Ready et sept panneaux Grafana accessibles. Première tentative dev restaurée puis corrigée (attente réconciliation Traefik) et réussie. Aucune base réinitialisée ; images existantes conservées. Script `k8s/upgrade-internal-tls.sh`, contrôle `k8s/verify-internal-tls.sh`.

## Limites
La configuration SMTP externe est préparée (Secrets et AlertmanagerConfig, CRD réellement disponible), mais nécessite un compte SMTP dédié et une réception vérifiée. Mailpit local reste fonctionnel ; aucun identifiant ancien réutilisé. La région France centrale ne permet pas une duplication (4/6 vCPU). West Europe dispose de 6 vCPU libres, mais aucun laboratoire supplémentaire n'est créé sans décision concernant les crédits. L'installation initiale réelle, l'idempotence Ansible, les deux tests Terraform simulés et le rollback 92 s restent des preuves distinctes d'une recréation complète. La disponibilité 99,5 % reste un objectif, pas une mesure dans la durée.

## Journalisation TLS

Migration Loki finale reussie : HTTPS Ready, HTTP refuse, Alloy et Grafana utilisent le certificat verifie ; les sept panneaux Grafana repondent. Un nouveau journal synthetique dev a ete ingere via Alloy et retrouve via le proxy Grafana (FRESH_TLS_ALLOY_LOG_VERIFIED 1). Loki, Alloy, Grafana 1/1. Les trois routes /health/ready restent 200 apres cette migration. Les echanges internes Prometheus/collecteurs ne sont pas tous TLS ; Alloy collecte dev et recette.
