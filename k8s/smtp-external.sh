#!/usr/bin/env bash
# Run interactively on K3s server. Never pass an SMTP password as a CLI argument.
set -euo pipefail
umask 077
k(){ k3s kubectl -n monitoring "$@"; }
tmp=$(mktemp -d /dev/shm/boutique-smtp.XXXXXXXX)
trap 'rm -rf -- "$tmp"' EXIT
dryrun=0
case "${1:-}" in --dry-run) dryrun=1;; "") ;; *) exit 2;; esac
sender=${SMTP_SENDER:-}
recipient=${SMTP_RECIPIENT:-}
if [[ $dryrun == 1 ]]; then sender=sender@example.invalid; recipient=recipient@example.invalid; fi
if [[ -z "$sender" ]]; then read -rp 'Adresse expéditeur SMTP dédiée : ' sender; fi
if [[ -z "$recipient" ]]; then read -rp 'Adresse de réception (autorisée) : ' recipient; fi
[[ "$sender" =~ ^[^[:space:]@]+@[^[:space:]@]+\.[^[:space:]@]+$ ]]
[[ "$recipient" =~ ^[^[:space:]@]+@[^[:space:]@]+\.[^[:space:]@]+$ ]]
if [[ $dryrun == 1 ]]; then password=validation-placeholder; else read -rsp 'Mot de passe d’application SMTP (non affiché) : ' password; echo; fi
[[ -n "$password" ]]
printf '%s' "$password" > "$tmp/password"
unset password
k create secret generic boutique-smtp-external --from-file=password="$tmp/password" --dry-run=client -o yaml > "$tmp/secret"
# Confirm this operator supports the intended namespace-limited selector and external email config.
k explain alertmanagerconfig.spec.receivers.emailConfigs.authPassword >/dev/null
k explain alertmanager.spec.alertmanagerConfigMatcherStrategy >/dev/null
# Existing Alertmanager selected by exact name, never mutate an unrelated instance.
test "$(k get alertmanager boutique-alertmanager -o name)" = alertmanager.monitoring.coreos.com/boutique-alertmanager
k3s kubectl get crd alertmanagerconfigs.monitoring.coreos.com -o json > "$tmp/crd.json"
python3 - "$sender" "$recipient" "$tmp" <<'PY'
import json,sys,pathlib
sender,to,d=sys.argv[1:]
crd=json.loads(pathlib.Path(d,"crd.json").read_text())
versions=[v for v in crd["spec"]["versions"] if v.get("served")]
version=next((v for v in versions if v.get("storage")),versions[0])
props=version["schema"]["openAPIV3Schema"]["properties"]["spec"]["properties"]["route"]["properties"]["matchers"]["items"]["properties"]
matcher={"name":"alertname","value":"BoutiqueIndisponible|MongoIndisponible|BoutiqueErreursHTTP|BoutiqueTestSMTPExternal.*"}
if "matchType" in props: matcher["matchType"]="=~"
elif "regex" in props: matcher["regex"]=True
else: raise RuntimeError("Regex matcher not supported")
o={"apiVersion":"monitoring.coreos.com/"+version["name"],"kind":"AlertmanagerConfig","metadata":{"name":"boutique-external-email","namespace":"monitoring","labels":{"boutique-alerts":"external"}},"spec":{"route":{"receiver":"courriel-externe","groupBy":["alertname","namespace"],"groupWait":"5s","groupInterval":"30s","repeatInterval":"4h","continue":True,"matchers":[matcher]},"receivers":[{"name":"courriel-externe","emailConfigs":[{"to":to,"from":sender,"smarthost":"smtp.gmail.com:587","authUsername":sender,"authPassword":{"name":"boutique-smtp-external","key":"password"},"requireTLS":True,"sendResolved":True,"tlsConfig":{"serverName":"smtp.gmail.com","insecureSkipVerify":False}}]}]}}
pathlib.Path(d,"external.json").write_text(json.dumps(o))
PY
# Dry-run validates the resources before selecting the route. No credentials are printed.
k apply --dry-run=server -f "$tmp/secret" >/dev/null
k apply --dry-run=server -f "$tmp/external.json" >/dev/null
patch='{"spec":{"alertmanagerConfigSelector":{"matchLabels":{"boutique-alerts":"external"}},"alertmanagerConfigMatcherStrategy":{"type":"OnNamespaceExceptForAlertmanagerNamespace"}}}'
k patch alertmanager boutique-alertmanager --type=merge --patch "$patch" --dry-run=server >/dev/null
if [[ $dryrun == 1 ]]; then echo EXTERNAL_SMTP_DRY_RUN_OK; exit 0; fi
test -z "$(k get secret boutique-smtp-external --ignore-not-found -o name)"
test -z "$(k get alertmanagerconfig boutique-external-email --ignore-not-found -o name)"
k apply -f "$tmp/secret" >/dev/null
k apply -f "$tmp/external.json" >/dev/null
k patch alertmanager boutique-alertmanager --type=merge --patch "$patch" >/dev/null
echo 'EXTERNAL_SMTP_CONFIGURED. Vérifier la réception réelle avant de déclarer le test réussi.'
