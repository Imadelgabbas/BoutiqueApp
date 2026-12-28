#!/usr/bin/env bash
set -euo pipefail
export COMPOSE_PROJECT_NAME="ci-${GITHUB_RUN_ID}-${GITHUB_RUN_ATTEMPT}-$(openssl rand -hex 4)"
export BOUTIQUE_PORT=15088
MONGO_ROOT_PASSWORD=$(openssl rand -hex 24)
BOUTIQUE_DB_PASSWORD=$(openssl rand -hex 24)
export MONGO_ROOT_PASSWORD BOUTIQUE_DB_PASSWORD
trap 'docker compose down --volumes --remove-orphans' EXIT
docker compose up -d --build --wait --wait-timeout 150
for route in health/live health/ready '' Produits Users/Login css/site.css; do
  code=$(curl --max-time 15 -sS -w '%{http_code}' -o "${RUNNER_TEMP:?}/response.tmp" "http://127.0.0.1:$BOUTIQUE_PORT/$route")
  echo "/$route $code"
  [[ "$code" == 200 ]]
done
docker compose exec -T boutiqueapp sh -ec 'test "$(id -u)" != 0 && test ! -e /app/.env && test ! -e /app/appsettings.json'
docker tag "$COMPOSE_PROJECT_NAME-boutiqueapp:latest" boutique-ci:tested
