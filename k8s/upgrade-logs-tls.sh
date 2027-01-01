#!/usr/bin/env bash
# Encrypt Alloy/Grafana -> Loki, scoped to existing lab monitoring namespace.
set -euo pipefail
umask 077
k(){ k3s kubectl -n monitoring "$@"; }
tmp=$(mktemp -d /dev/shm/boutique-logs-tls.XXXXXXXX)
pid=0
changed=0
saved=0
committed=0
cleanup(){
 local rc=$?
 trap - EXIT
 if [[ $pid -gt 0 ]]; then kill "$pid" 2>/dev/null || true; fi
 if [[ $rc != 0 && $changed == 1 && $saved == 1 && $committed == 0 ]]; then
  echo LOGS_TLS_ROLLBACK
  set +e
  for n in loki alloy grafana; do
    k patch configmap "$(cat "$tmp/$n.name")" --type=json --patch-file="$tmp/$n.original" >/dev/null
  done
  for n in loki alloy; do k patch deploy "$n" --type=json --patch-file="$tmp/$n.deploy-original" >/dev/null; done
  k rollout restart deploy/supervision-grafana >/dev/null
  for n in loki alloy supervision-grafana; do k rollout status deploy/"$n" --timeout=180s >/dev/null; done
  echo LOGS_TLS_ROLLBACK_ATTEMPTED
 fi
 rm -rf -- "$tmp"
 echo "LOGS_TLS_EXIT=$rc"
 exit "$rc"
}
trap cleanup EXIT
test -z "$(k get secret boutique-loki-tls --ignore-not-found -o name)"
python3 -c 'import yaml' || { echo 'PyYAML unavailable'; exit 2; }
for n in loki alloy; do k get cm "$n" -o json > "$tmp/$n.cm"; k get deploy "$n" -o json > "$tmp/$n.dep"; done
k get cm -l grafana_datasource=1 -o json > "$tmp/grafana.list"
openssl req -x509 -newkey rsa:2048 -nodes -days 180 -sha256 -subj '/CN=loki.monitoring.svc' -addext 'subjectAltName=DNS:loki,DNS:loki.monitoring.svc,DNS:loki.monitoring.svc.cluster.local' -keyout "$tmp/tls.key" -out "$tmp/tls.crt" 2>/dev/null
python3 - "$tmp" <<'PY'
import pathlib,sys,json,yaml
p=pathlib.Path(sys.argv[1])
def patch(n,data,new):
 (p/f"{n}.name").write_text(data["metadata"]["name"])
 (p/f"{n}.original").write_text(json.dumps([{"op":"replace","path":"/data","value":data["data"]}]))
 (p/f"{n}.patch").write_text(json.dumps([{"op":"replace","path":"/data","value":new}]))
l=json.loads((p/"loki.cm").read_text());d=dict(l["data"]);conf=yaml.safe_load(d["loki.yaml"]);assert conf["server"]["http_listen_port"]==3100
conf["server"]["http_tls_config"]={"cert_file":"/tls/tls.crt","key_file":"/tls/tls.key"}
d["loki.yaml"]=yaml.safe_dump(conf,sort_keys=False);patch("loki",l,d)
a=json.loads((p/"alloy.cm").read_text());d=dict(a["data"]);s=d["config.alloy"]
assert 'url = "http://loki:3100/loki/api/v1/push"' in s
s=s.replace('url = "http://loki:3100/loki/api/v1/push"','url = "https://loki:3100/loki/api/v1/push"\n        tls_config {\n          ca_file = "/tls/tls.crt"\n          insecure_skip_verify = false\n        }')
d["config.alloy"]=s;patch("alloy",a,d)
matches=[]
for item in json.loads((p/"grafana.list").read_text())["items"]:
 for key,value in item.get("data",{}).items():
  try: parsed=yaml.safe_load(value) or {}
  except yaml.YAMLError: continue
  if not isinstance(parsed,dict): continue
  for ds in parsed.get("datasources",[]):
   if ds.get("uid")=="loki":
    matches.append((item,key,parsed,ds))
assert len(matches)==1, f"Expected unique Loki datasource, got {len(matches)}"
item,key,parsed,ds=matches[0]
assert ds["url"]=="http://loki:3100"
ds["url"]="https://loki:3100"
ds.setdefault("jsonData",{}).update({"tlsAuthWithCACert":True,"tlsSkipVerify":False})
ds.setdefault("secureJsonData",{})["tlsCACert"]=(p/"tls.crt").read_text()
d=dict(item["data"]);d[key]=yaml.safe_dump(parsed,sort_keys=False);patch("grafana",item,d)
for n in ("loki","alloy"):
 data=json.loads((p/f"{n}.dep").read_text());template=data["spec"]["template"]
 (p/f"{n}.deploy-original").write_text(json.dumps([{"op":"replace","path":"/spec/template","value":template}]))
 c=template["spec"]["containers"][0]
 template["spec"]["volumes"].append({"name":"loki-tls","secret":{"secretName":"boutique-loki-tls" if n=="loki" else "boutique-loki-ca","defaultMode":288 if n=="loki" else 420}})
 c["volumeMounts"].append({"name":"loki-tls","mountPath":"/tls","readOnly":True})
 if n=="loki":c["readinessProbe"]["httpGet"]["scheme"]="HTTPS"
 (p/f"{n}.dep-patch").write_text(json.dumps([{"op":"replace","path":"/spec/template","value":template}]))
PY
saved=1
k create secret tls boutique-loki-tls --cert="$tmp/tls.crt" --key="$tmp/tls.key" >/dev/null
k create secret generic boutique-loki-ca --from-file=tls.crt="$tmp/tls.crt" >/dev/null
for n in loki alloy grafana; do k patch cm "$(cat "$tmp/$n.name")" --type=json --patch-file="$tmp/$n.patch" --dry-run=server >/dev/null; done
for n in loki alloy; do k patch deploy "$n" --type=json --patch-file="$tmp/$n.dep-patch" --dry-run=server >/dev/null; done
changed=1
k patch cm loki --type=json --patch-file="$tmp/loki.patch" >/dev/null
k patch deploy loki --type=json --patch-file="$tmp/loki.dep-patch" >/dev/null
k rollout status deploy/loki --timeout=180s >/dev/null
echo LOKI_HTTPS_READY
# Use Kubernetes port-forward and check the certificate as the correct DNS name.
k port-forward svc/loki 13100:3100 >"$tmp/loki-forward.log" 2>&1 &
pid=$!
for i in $(seq 1 10); do grep -q Forwarding "$tmp/loki-forward.log" && break; sleep 1; done
curl -fsS --retry 12 --retry-all-errors --retry-delay 2 --max-time 10 --cacert "$tmp/tls.crt" --resolve loki.monitoring.svc:13100:127.0.0.1 https://loki.monitoring.svc:13100/ready -o /dev/null
code=$(curl -sS --max-time 5 http://127.0.0.1:13100/ready -o /dev/null -w '%{http_code}' || true)
test "$code" != 200
kill "$pid" 2>/dev/null || true
pid=0
echo LOKI_PLAINTEXT_REJECTED
k patch cm alloy --type=json --patch-file="$tmp/alloy.patch" >/dev/null
k patch deploy alloy --type=json --patch-file="$tmp/alloy.dep-patch" >/dev/null
k rollout status deploy/alloy --timeout=180s >/dev/null
k patch cm "$(cat "$tmp/grafana.name")" --type=json --patch-file="$tmp/grafana.patch" >/dev/null
k rollout restart deploy/supervision-grafana >/dev/null
k rollout status deploy/supervision-grafana --timeout=180s >/dev/null
ok=0
for i in $(seq 1 18); do
 if python3 /home/azureuser/boutique-emsi/k8s/check-grafana.py > "$tmp/grafana-check" 2>"$tmp/grafana-error"; then ok=1; break; fi
 sleep 4
done
test "$ok" = 1 || { echo GRAFANA_CHECK_TIMEOUT; exit 1; }
cat "$tmp/grafana-check"
echo ALLOY_AND_GRAFANA_LOKI_TLS_VERIFIED
committed=1
echo LOGS_TLS_OK
