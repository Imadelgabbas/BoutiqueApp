#!/usr/bin/env bash
set -euo pipefail
k(){ k3s kubectl "$@"; }
cert=$(mktemp)
trap 'rm -f "$cert"' EXIT
for ns in dev recette; do
  k -n "$ns" get secret boutique-tls -o jsonpath='{.data.tls\.crt}'|base64 -d > "$cert"
  host="$ns.boutique.test"
  for route in / /Produits /Users/Login /health/ready; do
    curl -fsS --max-time 10 --cacert "$cert" --resolve "$host:443:10.30.1.10" "https://$host$route" -o /dev/null -w "$ns $route %{http_code} %{time_total}s\n"
  done
  other=dev
  if [[ $ns == dev ]]; then other=recette; fi
  k -n "$ns" exec deploy/boutiqueapp -- bash -c 'exec 3<>/dev/tcp/mongodb/27017'
  k -n "$ns" exec deploy/boutiqueapp -- getent hosts "mongodb.$other.svc.cluster.local" >/dev/null
  k -n "$other" exec deploy/boutiqueapp -- bash -c 'exec 3<>/dev/tcp/mongodb/27017'
  if result=$(k -n "$ns" exec deploy/boutiqueapp -- timeout 4 bash -c "exec 3<>/dev/tcp/mongodb.$other.svc.cluster.local/27017" 2>&1); then
    echo "Échec isolation $ns"; exit 1
  else
    [[ $? == 124 || "$result" == *"Connection refused"* ]] || exit 1
    echo "$ns -> MongoDB $other bloqué"
  fi
done
rev=$(k -n recette get deployment boutiqueapp -o jsonpath='{.metadata.annotations.deployment\.kubernetes\.io/revision}')
restore(){ k -n recette rollout undo deployment/boutiqueapp --to-revision="$rev"; }
trap 'restore; rm -f "$cert"' EXIT
k -n recette set env deployment/boutiqueapp TEST_ROLLBACK=1
k -n recette rollout status deployment/boutiqueapp --timeout=120s
start=$SECONDS
restore
trap 'rm -f "$cert"' EXIT
k -n recette rollout status deployment/boutiqueapp --timeout=120s
test -z "$(k -n recette get deploy boutiqueapp -o jsonpath='{.spec.template.spec.containers[0].env[?(@.name=="TEST_ROLLBACK")].value}')"
curl -fsS --retry 4 --retry-all-errors --cacert "$cert" --resolve recette.boutique.test:443:10.30.1.10 https://recette.boutique.test/health/ready -o /dev/null
echo "Rollback vérifié en $((SECONDS-start)) s"

