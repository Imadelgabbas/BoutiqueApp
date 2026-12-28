#!/usr/bin/env bash
set -euo pipefail
ns=${1:?Environnement manquant}
[[ "$ns" == recette || "$ns" == production ]]
prefix="ghcr.io/${GITHUB_REPOSITORY,,}@sha256:"
[[ "$IMAGE" == "$prefix"* && "${IMAGE#"$prefix"}" =~ ^[a-f0-9]{64}$ ]]
: "${KUBE_CONFIG_B64:?Configurer le secret de cet environnement}"
umask 077
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
export KUBECONFIG="$work/config"
printf '%s' "$KUBE_CONFIG_B64" | base64 --decode > "$KUBECONFIG"
unset KUBE_CONFIG_B64
k() { kubectl --namespace "$ns" --request-timeout=120s "$@"; }
# Échec immédiat si le contexte ne permet pas de lire ce déploiement.
old=$(k get deployment boutiqueapp --ignore-not-found -o jsonpath='{.metadata.annotations.deployment\.kubernetes\.io/revision}')
kubectl set image --local -f k8s/deployment.yaml boutiqueapp="$IMAGE" -o yaml > "$work/deployment.yaml"
k apply -f k8s/service.yaml
k apply -f "$work/deployment.yaml"
if ! k rollout status deployment/boutiqueapp --timeout=100s; then
  if [[ "$old" =~ ^[0-9]+$ ]]; then
    echo "Déploiement en échec, restauration de la révision $old"
    k rollout undo deployment/boutiqueapp --to-revision="$old"
    k rollout status deployment/boutiqueapp --timeout=100s
  else
    echo "Premier déploiement : aucune révision précédente."
  fi
  exit 1
fi
[[ "$(k get deployment boutiqueapp -o jsonpath='{.spec.template.spec.containers[0].image}')" == "$IMAGE" ]]
