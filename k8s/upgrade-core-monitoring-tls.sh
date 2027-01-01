#!/usr/bin/env bash
# Native TLS for Prometheus and Alertmanager HTTP APIs and Grafana Prometheus data source.
set -euo pipefail
umask 077
kc(){ k3s kubectl "$@"; }
k(){ kc -n monitoring "$@"; }
tmp=$(mktemp -d /dev/shm/boutique-metrics-tls.XXXXXXXX)
changed=0; committed=0
cleanup(){
 rc=$?; trap - EXIT
 if [[ $rc != 0 && $changed == 1 && $committed == 0 ]]; then
  echo CORE_MONITORING_TLS_RESTORE
  set +e
  k patch prometheus boutique-prometheus --type=merge --patch-file="$tmp/prom-original.json" >/dev/null
  k patch alertmanager boutique-alertmanager --type=merge --patch-file="$tmp/am-original.json" >/dev/null
  for n in boutique-prometheus boutique-alertmanager; do k patch servicemonitor "$n" --type=json --patch-file="$tmp/$n-original.json" >/dev/null; done
  k patch cm boutique-grafana-datasource --type=json --patch-file="$tmp/grafana-original.json" >/dev/null
  k rollout restart deploy/supervision-grafana >/dev/null
  k rollout status statefulset/prometheus-boutique-prometheus --timeout=180s >/dev/null
  k rollout status statefulset/alertmanager-boutique-alertmanager --timeout=180s >/dev/null
  k rollout status deploy/supervision-grafana --timeout=180s >/dev/null
  echo CORE_MONITORING_TLS_RESTORE_ATTEMPTED
 fi
 rm -rf -- "$tmp"; echo "CORE_MONITORING_TLS_EXIT=$rc"; exit "$rc"
}
trap cleanup EXIT
for x in secret/boutique-prometheus-web-tls secret/boutique-alertmanager-web-tls configmap/boutique-monitoring-ca; do
 test -z "$(k get "$x" --ignore-not-found -o name)" || { echo "Existing $x; refuse overwrite"; exit 2; }
done
k get prometheus boutique-prometheus -o json > "$tmp/prom.json"
k get alertmanager boutique-alertmanager -o json > "$tmp/am.json"
for n in boutique-prometheus boutique-alertmanager; do k get servicemonitor "$n" -o json > "$tmp/$n.json"; done
k get cm boutique-grafana-datasource -o json > "$tmp/grafana.json"
for n in prometheus alertmanager; do
 host="boutique-$n.monitoring.svc"
 openssl req -x509 -newkey rsa:2048 -nodes -days 180 -sha256 -subj "/CN=$host" -addext "subjectAltName=DNS:$host,DNS:$host.cluster.local,DNS:boutique-$n" -keyout "$tmp/$n.key" -out "$tmp/$n.crt" 2>/dev/null
done
python3 - "$tmp" <<'PY'
import pathlib,sys,json,yaml,copy
p=pathlib.Path(sys.argv[1])
def read(n):return json.loads((p/f"{n}.json").read_text())
def save(n,d):(p/f"{n}.json").write_text(json.dumps(d))
def ca(n): return {"configMap":{"name":"boutique-monitoring-ca","key":n+".crt"}}
def client(n):return {"ca":ca(n),"serverName":"boutique-"+n+".monitoring.svc","insecureSkipVerify":False}
def web(n):return {"tlsConfig":{"cert":{"secret":{"name":"boutique-"+n+"-web-tls","key":"tls.crt"}},"keySecret":{"name":"boutique-"+n+"-web-tls","key":"tls.key"},"minVersion":"TLS12"}}
for file,n in (("prom","prometheus"),("am","alertmanager")):
 o=read(file);spec=o["spec"];assert not spec.get("web",{}).get("tlsConfig")
 old={"web":spec.get("web")};new={"web":dict(spec.get("web",{}),**web(n))}
 if file=="prom":
  old["alerting"]=copy.deepcopy(spec["alerting"])
  alert=copy.deepcopy(spec["alerting"]);assert len(alert["alertmanagers"])==1
  endpoint=alert["alertmanagers"][0];assert endpoint["name"]=="boutique-alertmanager"
  endpoint["scheme"]="https";endpoint["tlsConfig"]=client("alertmanager");new["alerting"]=alert
 save(file+"-original",{"spec":old});save(file+"-patch",{"spec":new})
for n in ("prometheus","alertmanager"):
 name="boutique-"+n;old=read(name)["spec"]["endpoints"];new=copy.deepcopy(old)
 for e in new:
  if e.get("port")=="http-web":
   e["scheme"]="https";e["tlsConfig"]=client(n)
 assert any(x.get("scheme")=="https" for x in new)
 save(name+"-original",[{"op":"replace","path":"/spec/endpoints","value":old}])
 save(name+"-patch",[{"op":"replace","path":"/spec/endpoints","value":new}])
old=read("grafana")["data"];new=dict(old);d=yaml.safe_load(new["datasource.yaml"]);found=0
for ds in d["datasources"]:
 if ds.get("uid")=="prometheus":
  assert ds["url"].startswith("http://")
  ds["url"]="https://boutique-prometheus.monitoring.svc:9090"
  ds.setdefault("jsonData",{}).update({"tlsAuthWithCACert":True,"tlsSkipVerify":False})
  ds.setdefault("secureJsonData",{})["tlsCACert"]=(p/"prometheus.crt").read_text()
  found+=1
assert found==1
new["datasource.yaml"]=yaml.safe_dump(d,sort_keys=False)
save("grafana-original",[{"op":"replace","path":"/data","value":old}])
save("grafana-patch",[{"op":"replace","path":"/data","value":new}])
PY
for n in prometheus alertmanager; do k create secret tls "boutique-$n-web-tls" --cert="$tmp/$n.crt" --key="$tmp/$n.key" >/dev/null; done
k create cm boutique-monitoring-ca --from-file=prometheus.crt="$tmp/prometheus.crt" --from-file=alertmanager.crt="$tmp/alertmanager.crt" >/dev/null
k patch prometheus boutique-prometheus --type=merge --patch-file="$tmp/prom-patch.json" --dry-run=server >/dev/null
k patch alertmanager boutique-alertmanager --type=merge --patch-file="$tmp/am-patch.json" --dry-run=server >/dev/null
for n in boutique-prometheus boutique-alertmanager; do k patch servicemonitor "$n" --type=json --patch-file="$tmp/$n-patch.json" --dry-run=server >/dev/null; done
k patch cm boutique-grafana-datasource --type=json --patch-file="$tmp/grafana-patch.json" --dry-run=server >/dev/null
changed=1
k patch alertmanager boutique-alertmanager --type=merge --patch-file="$tmp/am-patch.json" >/dev/null
k patch prometheus boutique-prometheus --type=merge --patch-file="$tmp/prom-patch.json" >/dev/null
for n in boutique-prometheus boutique-alertmanager; do k patch servicemonitor "$n" --type=json --patch-file="$tmp/$n-patch.json" >/dev/null; done
k patch cm boutique-grafana-datasource --type=json --patch-file="$tmp/grafana-patch.json" >/dev/null
k rollout status statefulset/prometheus-boutique-prometheus --timeout=240s >/dev/null
k rollout status statefulset/alertmanager-boutique-alertmanager --timeout=240s >/dev/null
for n in prometheus alertmanager; do
 host="boutique-$n.monitoring.svc";port=9090;[[ "$n" == alertmanager ]] && port=9093
 ip=$(k get svc "boutique-$n" -o jsonpath='{.spec.clusterIP}')
 curl -fsS --retry 15 --retry-all-errors --retry-delay 3 --max-time 10 --cacert "$tmp/$n.crt" --resolve "$host:$port:$ip" "https://$host:$port/-/ready" -o /dev/null
 code=$(curl -sS --max-time 5 "http://$ip:$port/-/ready" -o /dev/null -w '%{http_code}' || true)
 [[ "$code" != 200 ]]
 echo "$n TLS_READY HTTP_REJECTED"
done
k rollout restart deploy/supervision-grafana >/dev/null
k rollout status deploy/supervision-grafana --timeout=180s >/dev/null
host=boutique-prometheus.monitoring.svc;ip=$(k get svc boutique-prometheus -o jsonpath='{.spec.clusterIP}')
ready=0
for i in $(seq 1 20); do
 curl -fsS --max-time 10 --cacert "$tmp/prometheus.crt" --resolve "$host:9090:$ip" "https://$host:9090/api/v1/alertmanagers" > "$tmp/alertmanagers.json" || true
 curl -fsS --max-time 10 --cacert "$tmp/prometheus.crt" --resolve "$host:9090:$ip" "https://$host:9090/api/v1/targets" > "$tmp/targets.json" || true
 if python3 - "$tmp" <<'PY'
import sys,pathlib,json
p=pathlib.Path(sys.argv[1])
a=json.loads((p/"alertmanagers.json").read_text())["data"]["activeAlertmanagers"]
assert a and all(x["url"].startswith("https://") for x in a)
t=json.loads((p/"targets.json").read_text())["data"]["activeTargets"]
for job in ("boutique-prometheus","boutique-alertmanager"):
 matches=[x for x in t if x["labels"].get("job")==job and x["scrapeUrl"].startswith("https://") and x["health"]=="up"]
 assert matches,job
print("PROM_ALERTMANAGER_HTTPS_ACTIVE",len(a),"PROM_AND_ALERTMANAGER_SCRAPES_HTTPS_UP")
PY
 then
  if python3 /home/azureuser/boutique-emsi/k8s/check-grafana.py > "$tmp/grafana-check" 2>"$tmp/grafana-error"; then ready=1; break; fi
 fi
 sleep 4
done
test "$ready" = 1
cat "$tmp/grafana-check"
committed=1
echo CORE_MONITORING_TLS_OK
