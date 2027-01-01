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
  'patch deployment/boutiqueapp')
    [[ "$3" == --type=json ]]
    python3 - "${4#-p=}" "$STATE" <<'PY'
import json, os, pathlib, sys
name, check, change = json.loads(sys.argv[1])
base = "/spec/template/spec/containers/0/"
assert name == dict(op="test", path=base+"name", value="boutiqueapp")
assert check["op"]=="test" and change["op"]=="replace"
assert check["path"] == change["path"] == base+"image"
state = pathlib.Path(sys.argv[2])
if os.environ["SCENARIO"]=="race" and check["value"]==os.environ["IMAGE"]:
    state.write_text("newer")
if state.read_text().strip()!=check["value"]:
    sys.exit(1)
state.write_text(change["value"])
PY
    echo change >> "$STATE.log" ;;
  'rollout status')
    if [[ "$(cat "$STATE")" == "$IMAGE" ]]; then
      if [[ "$SCENARIO" == concurrent ]]; then echo newer > "$STATE"; exit 1; fi
      if [[ "$SCENARIO" == broken || "$SCENARIO" == race ]]; then exit 1; fi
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
export SCENARIO=race
echo initial > "$STATE"
if bash ci/deploy.sh production; then exit 1; fi
[[ "$(cat "$STATE")" == newer && $(wc -l < "$STATE.log") -eq 5 ]]
echo "7 contrôles de livraison réussis"
