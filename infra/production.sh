#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
bash k8s/lab.sh example.invalid/boutiqueapp:pending --prepare-production
k3s kubectl apply -f k8s/production-review.yaml
install -d -m 755 /opt/boutique-production
install -m 644 ci/relay.py ci/deploy.sh ci/promote.sh /opt/boutique-production/
# Réutiliser le modèle systemd, avec un utilisateur, un jeton et une clé distincts.
sed -e 's/boutique-relay/boutique-production/g' -e 's/recette/production/g' \
    -e 's/relay.py serve$/relay.py serve-production/' infra/relay.sh > /opt/boutique-production/setup.sh
bash /opt/boutique-production/setup.sh
