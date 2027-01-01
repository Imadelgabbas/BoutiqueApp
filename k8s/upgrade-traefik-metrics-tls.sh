#!/usr/bin/env bash
# Secure remaining Traefik metrics and reconcile reloader scrape schemes.
set -euo pipefail
umask 077
kc(){ k3s kubectl "$@"; }
k(){ kc -n monitoring "$@"; }
tmp=$(mktemp -d /dev/shm/boutique-traefik-tls.XXXXXXXX)
changed=0;ok=0;store=0
cleanup(){
 rc=$?;trap - EXIT
 if [[ $rc != 0 && $changed == 1 && $ok == 0 ]]; then
  set +e
  kc -n kube-system patch deploy traefik --type=json --patch-file="$tmp/traefik-original.json" >/dev/null
  k patch podmonitor traefik-boutique --type=json --patch-file="$tmp/podmonitor-original.json" >/dev/null
  kc -n kube-system rollout status deploy/traefik --timeout=150s >/dev/null
  if [[ $store == 1 ]]; then kc -n kube-system delete tlsstore default --ignore-not-found >/dev/null;fi
  echo TRAEFIK_RESTORE_ATTEMPTED
 fi
 rm -rf -- "$tmp"
 echo "METRICS_TLS_EXIT=$rc";exit "$rc"
}
trap cleanup EXIT
k get cm boutique-monitoring-ca -o jsonpath='{.data.prometheus\.crt}' > "$tmp/prom.crt"
promip=$(k get svc boutique-prometheus -o jsonpath='{.spec.clusterIP}')
targets(){ curl -fsS --max-time 10 --cacert "$tmp/prom.crt" --resolve "boutique-prometheus.monitoring.svc:9090:$promip" https://boutique-prometheus.monitoring.svc:9090/api/v1/targets > "$tmp/targets"; }
# The operator exposes both its main and reloader metrics over HTTPS when web TLS is enabled.
for n in prometheus alertmanager; do
 k get servicemonitor "boutique-$n" -o json > "$tmp/$n.json"
 python3 - "$tmp" "$n" <<'PY'
import pathlib,sys,json,copy
p=pathlib.Path(sys.argv[1]);n=sys.argv[2];d=json.loads((p/f"{n}.json").read_text());old=d["spec"]["endpoints"];new=copy.deepcopy(old)
for e in new:
 if e.get("port")=="reloader-web":
  e["scheme"]="https";e["tlsConfig"]={"ca":{"configMap":{"name":"boutique-monitoring-ca","key":n+".crt"}},"serverName":"boutique-"+n+".monitoring.svc","insecureSkipVerify":False}
for x,values in (("old",old),("new",new)):(p/f"{n}-{x}.patch").write_text(json.dumps([{"op":"replace","path":"/spec/endpoints","value":values}]))
PY
 k patch servicemonitor "boutique-$n" --type=json --patch-file="$tmp/$n-new.patch" --dry-run=server >/dev/null
 k patch servicemonitor "boutique-$n" --type=json --patch-file="$tmp/$n-new.patch" >/dev/null
done
good=0
for i in $(seq 1 20); do
 targets
 if python3 - "$tmp/targets" <<'PY'
import json,sys
t=json.load(open(sys.argv[1]))["data"]["activeTargets"]
for name in ("boutique-prometheus","boutique-alertmanager"):
 a=[x for x in t if x["labels"].get("job")==name]
 if not(a and all(x["scrapeUrl"].startswith("https://") and x["health"]=="up" for x in a)):sys.exit(1)
 print(name,"HTTPS_TARGETS",len(a))
PY
 then good=1;break;fi;sleep 3
done
if [[ $good != 1 ]]; then
 for n in prometheus alertmanager; do k patch servicemonitor "boutique-$n" --type=json --patch-file="$tmp/$n-old.patch" >/dev/null;done
 echo RELOADER_SCRAPE_RESTORE
else echo RELOADER_SCRAPE_TLS_OK;fi
# Change only the Traefik dedicated metrics entrypoint. Application routers retain their individual TLS secrets.
test -z "$(kc get tlsstore -A -o name)"
test -z "$(kc -n kube-system get secret boutique-traefik-metrics-tls --ignore-not-found -o name)"
test -z "$(k get cm boutique-traefik-metrics-ca --ignore-not-found -o name)"
kc -n kube-system get deploy traefik -o json > "$tmp/traefik.json"
k get podmonitor traefik-boutique -o json > "$tmp/podmonitor.json"
host=traefik-metrics.kube-system.svc
openssl req -x509 -newkey rsa:2048 -nodes -days 180 -sha256 -subj "/CN=$host" -addext "subjectAltName=DNS:$host,DNS:$host.cluster.local" -keyout "$tmp/tls.key" -out "$tmp/tls.crt" 2>/dev/null
python3 - "$tmp" <<'PY'
import json,pathlib,sys,copy
p=pathlib.Path(sys.argv[1]);d=json.loads((p/"traefik.json").read_text());t=d["spec"]["template"]
def save(n,x):(p/n).write_text(json.dumps(x))
save("traefik-original.json",[{"op":"replace","path":"/spec/template","value":t}])
c=t["spec"]["containers"][0]
assert "--metrics.prometheus.entrypoint=metrics" in c["args"]
assert "--entryPoints.metrics.http.tls=true" not in c["args"]
c["args"].append("--entryPoints.metrics.http.tls=true")
save("traefik-patch.json",[{"op":"replace","path":"/spec/template","value":t}])
d=json.loads((p/"podmonitor.json").read_text())["spec"]["podMetricsEndpoints"]
save("podmonitor-original.json",[{"op":"replace","path":"/spec/podMetricsEndpoints","value":d}])
new=copy.deepcopy(d)
for e in new:
 assert e.get("port")=="metrics"
 e["scheme"]="https";e["tlsConfig"]={"ca":{"configMap":{"name":"boutique-traefik-metrics-ca","key":"tls.crt"}},"serverName":"traefik-metrics.kube-system.svc","insecureSkipVerify":False}
save("podmonitor-patch.json",[{"op":"replace","path":"/spec/podMetricsEndpoints","value":new}])
PY
kc -n kube-system create secret tls boutique-traefik-metrics-tls --cert="$tmp/tls.crt" --key="$tmp/tls.key" >/dev/null
k create cm boutique-traefik-metrics-ca --from-file=tls.crt="$tmp/tls.crt" >/dev/null
cat > "$tmp/store.yaml" <<'YAML'
apiVersion: traefik.io/v1alpha1
kind: TLSStore
metadata: {name: default, namespace: kube-system}
spec:
  defaultCertificate:
    secretName: boutique-traefik-metrics-tls
YAML
kc apply --dry-run=server -f "$tmp/store.yaml" >/dev/null
kc -n kube-system patch deploy traefik --type=json --patch-file="$tmp/traefik-patch.json" --dry-run=server >/dev/null
k patch podmonitor traefik-boutique --type=json --patch-file="$tmp/podmonitor-patch.json" --dry-run=server >/dev/null
changed=1
kc apply -f "$tmp/store.yaml" >/dev/null
store=1
k patch podmonitor traefik-boutique --type=json --patch-file="$tmp/podmonitor-patch.json" >/dev/null
kc -n kube-system patch deploy traefik --type=json --patch-file="$tmp/traefik-patch.json" >/dev/null
kc -n kube-system rollout status deploy/traefik --timeout=150s >/dev/null
ip=$(kc -n kube-system get pod -l app.kubernetes.io/name=traefik --field-selector=status.phase=Running -o jsonpath='{.items[0].status.podIP}')
curl -fsS --retry 8 --retry-all-errors --retry-delay 3 --max-time 10 --cacert "$tmp/tls.crt" --resolve "$host:9100:$ip" "https://$host:9100/metrics" -o /dev/null
code=$(curl -sS --max-time 3 "http://$ip:9100/metrics" -o /dev/null -w '%{http_code}' || true);test "$code" != 200
echo TRAEFIK_METRICS_HTTPS_READY_HTTP_REJECTED
ready=0
for i in $(seq 1 20); do
 targets
 if python3 - "$tmp/targets" <<'PY'
import json,sys
t=json.load(open(sys.argv[1]))["data"]["activeTargets"]
a=[x for x in t if x["labels"].get("job")=="monitoring/traefik-boutique"]
if a and all(x["scrapeUrl"].startswith("https://") and x["health"]=="up" for x in a):print("TRAEFIK_HTTPS_SCRAPE_UP");sys.exit(0)
sys.exit(1)
PY
 then ready=1;break;fi;sleep 4
done
test "$ready" = 1
for ns in dev recette production; do
 kc -n "$ns" get secret boutique-tls -o jsonpath='{.data.tls\.crt}'|base64 -d > "$tmp/edge.crt"
 for route in /health/ready / /Produits /Users/Login; do curl -fsS --max-time 10 --cacert "$tmp/edge.crt" --resolve "$ns.boutique.test:443:10.30.1.10" "https://$ns.boutique.test$route" -o /dev/null -w "$ns $route %{http_code}\n"; done
done
targets
python3 - "$tmp/targets" <<'PY'
import json,sys
t=json.load(open(sys.argv[1]))["data"]["activeTargets"]
for x in t: print("TARGET",x["labels"].get("job"),x["scrapeUrl"].split(":")[0],x["health"])
a=[x for x in t if x["labels"].get("job")=="node-exporter"]
print("NODE_EXPORTER_UP",sum(x["health"]=="up" for x in a),len(a))
PY
python3 /home/azureuser/boutique-emsi/k8s/check-grafana.py
ok=1
echo TRAEFIK_METRICS_TLS_OK
