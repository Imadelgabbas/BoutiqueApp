#!/usr/bin/env bash
# Local SAST, no account, token, source upload, or hosted scan.
set -euo pipefail
umask 077
mkdir -p reports
work=$(mktemp -d)
trap 'rm -rf -- "$work"' EXIT
python3 -m venv "$work/venv"
"$work/venv/bin/python" -m pip install --disable-pip-version-check --quiet 'semgrep==1.190.0'
"$work/venv/bin/semgrep" scan --config p/csharp --config p/owasp-top-ten \
  --metrics off --disable-version-check --exclude 'wwwroot/lib/**' \
  --exclude 'wwwroot/vendor/**' --exclude 'bin/**' --exclude 'obj/**' \
  --json --output "$work/full.json" BoutiqueApp ci k8s infra
python3 ci/sast-summary.py "$work/full.json" reports/sast.json
if [[ -n ${GITHUB_STEP_SUMMARY:-} ]]; then
  python3 - <<'PY' >> "$GITHUB_STEP_SUMMARY"
import json
s=json.load(open('reports/sast.json'))
print('### Analyse SAST Semgrep')
print(f"{s['targets_scanned']} fichiers ; {s['counts']} ; erreurs analyse : {s['scan_errors']}.")
print('Les résultats INFO/WARNING sont revus séparément. ERROR et erreurs d’analyse bloquent la CI.')
PY
fi
