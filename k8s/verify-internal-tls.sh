#!/usr/bin/env bash
# Read-only end-to-end verification on the live K3s server.
set -euo pipefail
umask 077
kc(){ k3s kubectl "$@"; }
tmp=$(mktemp -d /dev/shm/boutique-check.XXXXXXXX)
trap 'rm -rf -- "$tmp"' EXIT
kc get nodes
for ns in dev recette production; do
 k(){ kc -n "$ns" "$@"; }
 test "$(k get serverstransport boutique-internal -o jsonpath='{.spec.insecureSkipVerify}')" = false
 test "$(k get deploy boutiqueapp -o jsonpath='{.spec.template.spec.containers[0].ports[?(@.name=="https")].containerPort}')" = 8443
 test "$(k get svc boutiqueapp -o jsonpath='{.spec.ports[0].port}')" = 443
 k rollout status deploy boutiqueapp --timeout=60s >/dev/null
 k rollout status deploy mongodb --timeout=60s >/dev/null
 k get secret boutique-tls -o jsonpath='{.data.tls\.crt}' | base64 -d > "$tmp/edge.crt"
 host="$ns.boutique.test"
 for route in /health/ready / /Produits /Users/Login; do
  curl -fsS --max-time 10 --cacert "$tmp/edge.crt" --resolve "$host:443:10.30.1.10" "https://$host$route" -o /dev/null -w "$ns $route %{http_code}\n"
 done
 k exec deploy/mongodb -- /bin/bash -ec 'mongosh --quiet --host localhost --tls --tlsCAFile /tls/ca.crt --username boutique --password "$BOUTIQUE_DB_PASSWORD" --authenticationDatabase BoutiqueDevOps BoutiqueDevOps --eval "db.runCommand({ping:1}).ok"' | grep -x 1 >/dev/null
 if k exec deploy/mongodb -- mongosh --quiet 'mongodb://localhost:27017/?serverSelectionTimeoutMS=3000' --eval 'db.runCommand({ping:1}).ok' >/dev/null 2>&1; then exit 1; fi
 echo "$ns MONGODB_TLS_AUTH_PING=1; PLAINTEXT_REJECTED"
 echo "$ns image=$(k get deploy boutiqueapp -o jsonpath='{.spec.template.spec.containers[0].image}')"
done
kc -n monitoring get deploy loki alloy supervision-grafana
echo TLS_ALL_ENVIRONMENTS_VERIFIED
