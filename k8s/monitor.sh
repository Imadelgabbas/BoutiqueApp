#!/usr/bin/env bash
set -euo pipefail
k(){ k3s kubectl "$@"; }
# Avoid resetting the verified HTTPS Loki/Grafana/Alloy settings to HTTP.
if k -n monitoring get secret boutique-loki-tls >/dev/null 2>&1; then
  k -n monitoring get deploy loki -o jsonpath='{.spec.template.spec.volumes[?(@.name=="loki-tls")].name}' | grep -q loki-tls || { echo 'TLS migration incomplete; inspect before reprovision.'; exit 2; }
  for app in supervision-grafana loki alloy; do k -n monitoring rollout status deploy/$app --timeout=180s; done
  python3 k8s/check-grafana.py
  exit 0
fi
bash k8s/smtp.sh
k apply -f k8s/monitoring.yaml
for i in {1..90}; do
  if k -n monitoring get deployment boutique-operator >/dev/null 2>&1; then break; fi
  sleep 4
done
k -n monitoring rollout status deploy/boutique-operator --timeout=180s
k apply -f k8s/alerts.yaml -f k8s/logs.yaml
k -n monitoring create configmap boutique-dashboard --from-file=k8s/dashboard.json --dry-run=client -o yaml | k apply -f -
k -n monitoring label configmap boutique-dashboard grafana_dashboard=1 --overwrite
for app in supervision-grafana loki alloy; do
  k -n monitoring rollout status deploy/$app --timeout=240s
done
