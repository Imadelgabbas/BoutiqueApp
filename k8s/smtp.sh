#!/usr/bin/env bash
# À exécuter sur le serveur K3s. Seul le certificat public va à Alertmanager.
set -euo pipefail
umask 077
k(){ k3s kubectl -n monitoring "$@"; }
k3s kubectl create namespace monitoring --dry-run=client -o yaml | k3s kubectl apply -f -
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
if [[ -z $(k get secret boutique-smtp --ignore-not-found -o name) ]]; then
  openssl req -x509 -newkey rsa:3072 -nodes -days 365 -subj /CN=mailpit.monitoring.svc \
    -addext subjectAltName=DNS:mailpit.monitoring.svc -keyout "$tmp/tls.key" -out "$tmp/tls.crt" 2>/dev/null
  k create secret tls boutique-smtp --key="$tmp/tls.key" --cert="$tmp/tls.crt"
fi
k get secret boutique-smtp -o jsonpath='{.data.tls\.crt}' | base64 -d > "$tmp/tls.crt"
openssl x509 -in "$tmp/tls.crt" -checkend 86400 -noout
k create configmap boutique-smtp-ca --from-file="$tmp/tls.crt" --dry-run=client -o yaml | k apply -f -
k apply -f k8s/mailpit.yaml
k rollout status deploy/mailpit --timeout=180s
