#!/usr/bin/env bash
# Simulation sans connexion au cluster et sans identifiant réel.
set -euo pipefail
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
export GITHUB_REPOSITORY=Test/BoutiqueApp
export IMAGE="ghcr.io/test/boutiqueapp@sha256:$(printf '%064d' 1)"
export KUBE_CONFIG_B64 STATE="$tmp/current" PATH="$tmp:$PATH"
KUBE_CONFIG_B64=$(printf 'simulation' | base64)
cat > "$tmp/kubectl" <<'EOF'
#!/usr/bin/env bash
set -eu
echo call >> "$STATE.calls"
[[ "$1" == --namespace && "$2" == "$EXPECTED" && "$3" == --request-timeout=120s ]]
[[ -s "$KUBECONFIG" ]]
shift 3
case "$1 $2" in
  'get deployment/boutiqueapp') cat "$STATE" ;;
  'set image')
    [[ "$3" == deployment/boutiqueapp && "$4" == boutiqueapp=* ]]
    echo "${4#boutiqueapp=}" > "$STATE"
    echo change >> "$STATE.log" ;;
  'rollout status')
    if [[ "$(cat "$STATE")" == "$IMAGE" ]]; then
      if [[ "$SCENARIO" == concurrent ]]; then echo newer > "$STATE"; exit 1; fi
      if [[ "$SCENARIO" == broken ]]; then exit 1; fi
    fi ;;
  *) exit 2 ;;
esac
EOF
chmod +x "$tmp/kubectl"
export EXPECTED=recette SCENARIO=ok
echo initial > "$STATE"
bash ci/deploy.sh recette
[[ "$(cat "$STATE")" == "$IMAGE" ]]
bash ci/deploy.sh recette
[[ $(wc -l < "$STATE.log") -eq 1 ]]
export EXPECTED=production SCENARIO=broken
echo initial > "$STATE"
if bash ci/deploy.sh production; then exit 1; fi
[[ "$(cat "$STATE")" == initial && $(wc -l < "$STATE.log") -eq 3 ]]
export SCENARIO=concurrent
if bash ci/deploy.sh production; then exit 1; fi
[[ "$(cat "$STATE")" == newer ]]
calls=$(wc -l < "$STATE.calls")
if bash ci/deploy.sh dev; then exit 1; fi
if IMAGE=example.invalid/boutique:latest bash ci/deploy.sh production; then exit 1; fi
[[ $(wc -l < "$STATE.log") -eq 4 && $(wc -l < "$STATE.calls") -eq "$calls" ]]
echo "6 contrôles de livraison réussis"
