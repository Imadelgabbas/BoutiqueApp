#!/usr/bin/env bash
set -euo pipefail
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
export PATH="$tmp:$PATH" STATE="$tmp/state"
export IMAGE="ghcr.io/imadelgabbas/boutiqueapp@sha256:$(printf '%064d' 1)"
export INITIAL=example.invalid/boutiqueapp:pending
cat > "$tmp/kubectl" <<'EOF'
#!/usr/bin/env bash
set -eu
if [[ "$2" == recette ]]; then
  if [[ "$3" == get ]]; then echo "$TESTED"; fi
  exit 0
fi
[[ "$2" == production ]]
case "$4" in
  get)
    if [[ "$*" == *availableReplicas* ]]; then echo 1; else cat "$STATE"; fi ;;
  patch)
    python3 - "${7#-p=}" "$STATE" <<'PY'
import json,sys,pathlib
ops=json.loads(sys.argv[1])
state=pathlib.Path(sys.argv[2])
assert state.read_text().strip()==ops[0]["value"]
assert ops[2]["value"] in (0,1)
state.write_text(ops[1]["value"])
PY
    ;;
  rollout) [[ "$SCENARIO" == ok ]] ;;
  *) exit 2 ;;
esac
EOF
chmod +x "$tmp/kubectl"
echo "$INITIAL" > "$STATE"
export SCENARIO=ok TESTED=other
if bash ci/promote.sh; then exit 1; fi
[[ $(cat "$STATE") == "$INITIAL" ]]
export TESTED="$IMAGE" SCENARIO=failed
if bash ci/promote.sh; then exit 1; fi
[[ $(cat "$STATE") == "$INITIAL" ]]
export SCENARIO=ok
bash ci/promote.sh
[[ $(cat "$STATE") == "$IMAGE" ]]
echo "Promotion initiale, refus et restauration vérifiés"
