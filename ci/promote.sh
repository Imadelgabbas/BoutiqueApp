#!/usr/bin/env bash
set -euo pipefail
[[ "$IMAGE" =~ ^ghcr\.io/imadelgabbas/boutiqueapp@sha256:[a-f0-9]{64}$ ]]
k() { kubectl -n production --request-timeout=120s "$@"; }
# Le compte de production peut uniquement lire ce déploiement en recette.
kubectl -n recette rollout status deployment/boutiqueapp --timeout=45s
tested=$(kubectl -n recette get deploy/boutiqueapp -o 'jsonpath={.spec.template.spec.containers[?(@.name=="boutiqueapp")].image}')
[[ "$tested" == "$IMAGE" ]] || { echo "La recette a changé, promotion refusée"; exit 1; }
previous=$(k get deployment/boutiqueapp -o jsonpath='{.spec.template.spec.containers[0].image}')
if [[ "$previous" != example.invalid/boutiqueapp:pending ]]; then
  exec bash "$(dirname "$0")/deploy.sh" production
fi

# Première livraison uniquement. Une seule opération pour activer l’image approuvée.
patch() {
  local expected=$1 next=$2 count=$3
  k patch deployment/boutiqueapp --type=json -p="[
    {\"op\":\"test\",\"path\":\"/spec/template/spec/containers/0/image\",\"value\":\"$expected\"},
    {\"op\":\"replace\",\"path\":\"/spec/template/spec/containers/0/image\",\"value\":\"$next\"},
    {\"op\":\"replace\",\"path\":\"/spec/replicas\",\"value\":$count}]"
}
patch "$previous" "$IMAGE" 1
if ! k rollout status deployment/boutiqueapp --timeout=100s; then
  patch "$IMAGE" "$previous" 0
  exit 1
fi
[[ $(k get deployment/boutiqueapp -o jsonpath='{.spec.template.spec.containers[0].image}') == "$IMAGE" ]]
[[ $(k get deployment/boutiqueapp -o jsonpath='{.status.availableReplicas}') -ge 1 ]]
