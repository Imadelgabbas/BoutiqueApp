#!/usr/bin/env bash
# Native exporter-toolkit TLS for Kube State Metrics and Node Exporter.
set -euo pipefail
umask 077
kind=${1:?ksm or node}
case "$kind" in
 ksm) resource=deployment; name=supervision-kube-state-metrics; container=kube-state-metrics; flag=--tls-config; job=kube-state-metrics; port=8080;;
 node) resource=daemonset; name=supervision-prometheus-node-exporter; container=node-exporter; flag=--web.config.file; job=node-exporter; port=9100;;
 *) exit 2;;
esac
k(){ k3s kubectl -n monitoring "$@"; }
tmp=$(mktemp -d /dev/shm/boutique-exporter-tls.XXXXXXXX)
changed=0;done_ok=0
cleanup(){
 rc=$?;trap - EXIT
 if [[ $rc != 0 && $changed == 1 && $done_ok == 0 ]]; then
  echo "$kind RESTORE"
  set +e
  k patch "$resource" "$name" --type=json --patch-file="$tmp/workload-original.json" >/dev/null
  k patch servicemonitor "$name" --type=json --patch-file="$tmp/monitor-original.json" >/dev/null
  k rollout status "$resource/$name" --timeout=140s >/dev/null
  echo "$kind RESTORE_ATTEMPTED"
 fi
 rm -rf -- "$tmp";echo "$kind EXIT=$rc";exit "$rc"
}
trap cleanup EXIT
secret="boutique-$kind-exporter-tls";ca="boutique-$kind-exporter-ca"
test -z "$(k get secret "$secret" --ignore-not-found -o name)"
test -z "$(k get cm "$ca" --ignore-not-found -o name)"
k get "$resource" "$name" -o json > "$tmp/workload.json"
k get servicemonitor "$name" -o json > "$tmp/monitor.json"
host="$name.monitoring.svc"
openssl req -x509 -newkey rsa:2048 -nodes -days 180 -sha256 -subj "/CN=$host" -addext "subjectAltName=DNS:$host,DNS:$host.cluster.local,DNS:$name" -keyout "$tmp/tls.key" -out "$tmp/tls.crt" 2>/dev/null
cat > "$tmp/web.yaml" <<'YAML'
tls_server_config:
  cert_file: /tls/tls.crt
  key_file: /tls/tls.key
  min_version: TLS12
YAML
k get cm boutique-monitoring-ca -o jsonpath='{.data.prometheus\.crt}' > "$tmp/prometheus.crt"
promip=$(k get svc boutique-prometheus -o jsonpath='{.spec.clusterIP}')
targets(){ curl -fsS --cacert "$tmp/prometheus.crt" --resolve "boutique-prometheus.monitoring.svc:9090:$promip" "https://boutique-prometheus.monitoring.svc:9090/api/v1/targets" -o "$tmp/targets.json"; }
targets
baseline=$(python3 - "$tmp/targets.json" "$job" <<'PY'
import json,sys
t=json.load(open(sys.argv[1]))["data"]["activeTargets"]
print(sum(x["labels"].get("job")==sys.argv[2] and x["health"]=="up" for x in t))
PY
)
test "$baseline" -ge 1
python3 - "$tmp" "$kind" "$name" "$container" "$flag" "$secret" "$ca" "$host" <<'PY'
import json,sys,pathlib,copy
p=pathlib.Path(sys.argv[1]);kind,name,container,flag,secret,ca,host=sys.argv[2:]
def save(n,o):(p/n).write_text(json.dumps(o))
o=json.loads((p/"workload.json").read_text());t=o["spec"]["template"]
save("workload-original.json",[{"op":"replace","path":"/spec/template","value":t}])
c=next(c for c in t["spec"]["containers"] if c["name"]==container)
assert not any(x.startswith(flag) for x in c.get("args",[]))
c.setdefault("args",[]).append(flag+"=/tls/web.yaml")
c.setdefault("volumeMounts",[]).append({"name":"exporter-tls","mountPath":"/tls","readOnly":True})
t["spec"].setdefault("volumes",[]).append({"name":"exporter-tls","secret":{"secretName":secret,"defaultMode":288}})
for probe in ("readinessProbe","livenessProbe","startupProbe"):
 if "httpGet" in c.get(probe,{}):c[probe]["httpGet"]["scheme"]="HTTPS"
save("workload-patch.json",[{"op":"replace","path":"/spec/template","value":t}])
m=json.loads((p/"monitor.json").read_text());old=m["spec"]["endpoints"];new=copy.deepcopy(old)
save("monitor-original.json",[{"op":"replace","path":"/spec/endpoints","value":old}])
for e in new:
 e["scheme"]="https";e["tlsConfig"]={"ca":{"configMap":{"name":ca,"key":"tls.crt"}},"serverName":host,"insecureSkipVerify":False}
save("monitor-patch.json",[{"op":"replace","path":"/spec/endpoints","value":new}])
PY
k create secret generic "$secret" --from-file=tls.crt="$tmp/tls.crt" --from-file=tls.key="$tmp/tls.key" --from-file=web.yaml="$tmp/web.yaml" >/dev/null
k create cm "$ca" --from-file=tls.crt="$tmp/tls.crt" >/dev/null
k patch "$resource" "$name" --type=json --patch-file="$tmp/workload-patch.json" --dry-run=server >/dev/null
k patch servicemonitor "$name" --type=json --patch-file="$tmp/monitor-patch.json" --dry-run=server >/dev/null
changed=1
k patch servicemonitor "$name" --type=json --patch-file="$tmp/monitor-patch.json" >/dev/null
k patch "$resource" "$name" --type=json --patch-file="$tmp/workload-patch.json" >/dev/null
k rollout status "$resource/$name" --timeout=180s >/dev/null
ip=$(k get svc "$name" -o jsonpath='{.spec.clusterIP}')
curl -fsS --retry 8 --retry-all-errors --retry-delay 3 --max-time 10 --cacert "$tmp/tls.crt" --resolve "$host:$port:$ip" "https://$host:$port/metrics" -o /dev/null
code=$(curl -sS --max-time 3 "http://$ip:$port/metrics" -o /dev/null -w '%{http_code}' || true);test "$code" != 200
echo "$kind HTTPS_METRICS_READY HTTP_REJECTED"
ok=0
for i in $(seq 1 25); do
 targets
 if python3 - "$tmp/targets.json" "$job" "$baseline" <<'PY'
import json,sys
targets=[x for x in json.load(open(sys.argv[1]))["data"]["activeTargets"] if x["labels"].get("job")==sys.argv[2]]
up=sum(t["health"]=="up" and t["scrapeUrl"].startswith("https://") for t in targets)
assert up>=int(sys.argv[3]) and all(t["scrapeUrl"].startswith("https://") for t in targets)
print("HTTPS_SCRAPES_UP",sys.argv[2],up,"of",len(targets),"baseline",sys.argv[3])
PY
 then ok=1;break;fi
 sleep 4
done
if [[ "$ok" != 1 ]]; then
 python3 - "$tmp/targets.json" "$job" <<'PY'
import json,sys
for x in json.load(open(sys.argv[1]))["data"]["activeTargets"]:
 if x["labels"].get("job")==sys.argv[2]: print("TARGET_DIAG",x["scrapeUrl"].split(":")[0],x["health"],x.get("lastError","")[:180])
PY
fi
test "$ok" = 1
done_ok=1
echo "$kind EXPORTER_TLS_OK"
