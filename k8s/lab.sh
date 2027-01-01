#!/usr/bin/env bash
# Depuis la racine du projet sur le serveur K3s, avec sudo.
set -euo pipefail
umask 077
tmp=$(mktemp -d /dev/shm/boutique.XXXXXXXX)
trap 'rm -rf "$tmp"' EXIT
kc() { k3s kubectl "$@"; }
k() { kc -n "$ns" "$@"; }
image=${1:?Image préchargée sur les deux nœuds}
targets=(dev recette production)
if [[ ${2:-} == --prepare-production ]]; then
  [[ "$image" == example.invalid/boutiqueapp:pending ]]
  targets=(production)
fi
for ns in "${targets[@]}"; do
  kc create namespace "$ns" --dry-run=client -o yaml | kc apply -f -
  k apply -f k8s/access.yaml
  # Do not overwrite the secure workload template after the TLS migration.
  if k get ingressroute boutiqueapp-internal-tls >/dev/null 2>&1; then
    echo "Environment $ns already uses internal TLS; preserve its configuration."
    continue
  fi
  if [[ "$ns" == production && ${2:-} != --prepare-production ]]; then continue; fi
  if [[ -z $(k get secret mongo-init --ignore-not-found -o name) ]]; then
    [[ -z $(k get pvc mongo-data --ignore-not-found -o name) ]] || exit 1
    printf 'MONGO_INITDB_ROOT_USERNAME=admin\nMONGO_INITDB_ROOT_PASSWORD=%s\nBOUTIQUE_DB_PASSWORD=%s\n' "$(openssl rand -hex 24)" "$(openssl rand -hex 24)" > "$tmp/mongo"
    k create secret generic mongo-init --from-env-file="$tmp/mongo"
  fi
  if [[ -z $(k get secret boutique-settings --ignore-not-found -o name) ]]; then
    password=$(k get secret mongo-init -o jsonpath='{.data.BOUTIQUE_DB_PASSWORD}' | base64 -d)
    test -n "$password"
    printf 'MongoDbSettings__ConnectionString=mongodb://boutique:%s@mongodb:27017/BoutiqueDevOps?authSource=BoutiqueDevOps\nMongoDbSettings__DatabaseName=BoutiqueDevOps\n' "$password" > "$tmp/app"
    k create secret generic boutique-settings --from-env-file="$tmp/app"
  fi
  host="$ns.boutique.test"
  if [[ -z $(k get secret boutique-tls --ignore-not-found -o name) ]]; then
    openssl req -x509 -newkey rsa:3072 -nodes -days 90 -subj "/CN=$host" -addext "subjectAltName=DNS:$host" -keyout "$tmp/key" -out "$tmp/cert" 2>/dev/null
    k create secret tls boutique-tls --key="$tmp/key" --cert="$tmp/cert"
  fi
  k create configmap mongo-script --from-file=docker/init-mongo.js --dry-run=client -o yaml | k apply -f -
  k apply -f k8s/lab.yaml
  k apply -f k8s/service.yaml
  sed -e '/^      imagePullSecrets:/,+1d' -e '/^          envFrom:/a\            - configMapRef: {name: boutique-mail-test}' k8s/deployment.yaml > "$tmp/deployment.yaml"
  if [[ "$ns" == production ]]; then
    if [[ -z $(k get deployment boutiqueapp --ignore-not-found -o name) ]]; then
      sed -i '/^spec:$/a\  replicas: 0' "$tmp/deployment.yaml"
      kc set image --local -f "$tmp/deployment.yaml" boutiqueapp="$image" -o yaml | k create -f -
    fi
  else
    kc set image --local -f "$tmp/deployment.yaml" boutiqueapp="$image" -o yaml | k apply -f -
  fi
  k create ingress boutiqueapp --class=traefik --rule="$host/*=boutiqueapp:80,tls=boutique-tls" --annotation=traefik.ingress.kubernetes.io/router.entrypoints=websecure --dry-run=client -o yaml | k apply -f -
done
if [[ ${2:-} == --prepare-production ]]; then
  k rollout status deployment/mongodb --timeout=180s
  k get deploy,ingress,pvc,hpa
  exit 0
fi
for ns in dev recette; do
  k rollout status deployment/mongodb --timeout=180s
  k rollout status deployment/boutiqueapp --timeout=180s
  k get secret boutique-tls -o jsonpath='{.data.tls\.crt}' | base64 -d > "$tmp/cert"
  host="$ns.boutique.test"
  curl -fsS --retry 8 --retry-all-errors --retry-delay 3 --cacert "$tmp/cert" --resolve "$host:443:10.30.1.10" "https://$host/health/ready" -o /dev/null -w "$ns HTTP %{http_code}\n"
done
