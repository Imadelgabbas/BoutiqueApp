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
current_image() {
  k get deployment/boutiqueapp -o 'jsonpath={.spec.template.spec.containers[?(@.name=="boutiqueapp")].image}'
}
# Tester et remplacer la même image en une seule requête au serveur API.
swap_image() {
  local expected=$1 next=$2
  [[ "$expected" =~ ^[a-zA-Z0-9._/@:-]+$ && "$next" =~ ^[a-zA-Z0-9._/@:-]+$ ]]
  k patch deployment/boutiqueapp --type=json -p="[
    {\"op\":\"test\",\"path\":\"/spec/template/spec/containers/0/name\",\"value\":\"boutiqueapp\"},
    {\"op\":\"test\",\"path\":\"/spec/template/spec/containers/0/image\",\"value\":\"$expected\"},
    {\"op\":\"replace\",\"path\":\"/spec/template/spec/containers/0/image\",\"value\":\"$next\"}]"
}
wait_ready() {
  k rollout status deployment/boutiqueapp --timeout=100s
}
# Le socle Kubernetes et ses paramètres appartiennent à chaque environnement.
previous=$(current_image)
[[ -n "$previous" ]]
if [[ "$previous" == "$IMAGE" ]]; then
  wait_ready
  exit 0
fi
swap_image "$previous" "$IMAGE"
if wait_ready && [[ "$(current_image)" == "$IMAGE" ]]; then
  exit 0
fi
# Ne pas écraser une autre livraison intervenue entre-temps.
if [[ "$(current_image)" == "$IMAGE" ]]; then
  echo "Échec de la livraison, restauration de l’image précédente." >&2
  swap_image "$IMAGE" "$previous"
  wait_ready
  [[ "$(current_image)" == "$previous" ]]
fi
exit 1
