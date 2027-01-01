#!/usr/bin/env bash
# Exercice limité à la base vide de développement.
set -euo pipefail
k(){ k3s kubectl "$@"; }
test "$(k -n dev get deploy mongodb -o jsonpath='{.spec.replicas}')" = 1
am=$(k -n monitoring get svc boutique-alertmanager -o jsonpath='{.spec.clusterIP}')
cert=$(mktemp)
amcert=$(mktemp)
k -n monitoring get cm boutique-monitoring-ca -o jsonpath='{.data.alertmanager\.crt}' > "$amcert"
k -n dev get secret boutique-tls -o jsonpath='{.data.tls\.crt}'|base64 -d > "$cert"
check(){ curl --max-time 5 -sS --cacert "$cert" --resolve dev.boutique.test:443:10.30.1.10 -w '%{http_code}' -o /dev/null https://dev.boutique.test/health/ready; }
test "$(check)" = 200
restore(){ k -n dev scale deployment mongodb --replicas=1; rm -f "$cert" "$amcert"; }
trap restore EXIT
start=$SECONDS
k -n dev scale deployment mongodb --replicas=0
for i in $(seq 1 32); do
  code=$(check || true)
  active=$(curl -fsS --cacert "$amcert" --resolve "boutique-alertmanager.monitoring.svc:9093:$am" "https://boutique-alertmanager.monitoring.svc:9093/api/v2/alerts" | python3 -c 'import sys,json; print(" ".join(sorted(set(a["labels"]["alertname"] for a in json.load(sys.stdin) if a["status"]["state"]=="active" and a["labels"].get("namespace","dev")=="dev"))))')
  echo "$((SECONDS-start)) s HTTP $code $active"
  if [[ "$active" == *BoutiqueErreursHTTP* && "$active" == *BoutiqueIndisponible* && "$active" == *MongoIndisponible* ]]; then break; fi
  sleep 5
done
restore
trap - EXIT
k -n dev rollout status deploy/mongodb --timeout=120s
k -n dev wait --for=condition=Ready pod -l app=boutiqueapp --timeout=150s
[[ "$active" == *BoutiqueErreursHTTP* && "$active" == *BoutiqueIndisponible* && "$active" == *MongoIndisponible* ]]
