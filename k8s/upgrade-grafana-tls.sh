#!/usr/bin/env bash
set -euo pipefail
umask 077
k(){ k3s kubectl -n monitoring "$@"; }
tmp=$(mktemp -d /dev/shm/boutique-grafana-tls.XXXXXXXX)
changed=0;done_ok=0
cleanup(){
 rc=$?;trap - EXIT
 if [[ $rc != 0 && $changed == 1 && $done_ok == 0 ]]; then
  set +e
  k patch deploy supervision-grafana --type=json --patch-file="$tmp/deploy-original.json" >/dev/null
  k patch servicemonitor supervision-grafana --type=json --patch-file="$tmp/monitor-original.json" >/dev/null
  k rollout status deploy/supervision-grafana --timeout=180s >/dev/null
  echo GRAFANA_TLS_RESTORE_ATTEMPTED
 fi
 rm -rf -- "$tmp";echo "GRAFANA_TLS_EXIT=$rc";exit "$rc"
}
trap cleanup EXIT
test -z "$(k get secret boutique-grafana-web-tls --ignore-not-found -o name)"
test -z "$(k get cm boutique-grafana-web-ca --ignore-not-found -o name)"
k get deploy supervision-grafana -o json > "$tmp/deploy.json"
k get servicemonitor supervision-grafana -o json > "$tmp/monitor.json"
name=supervision-grafana.monitoring.svc
openssl req -x509 -newkey rsa:2048 -nodes -days 180 -sha256 -subj "/CN=$name" -addext "subjectAltName=DNS:$name,DNS:$name.cluster.local,DNS:supervision-grafana,DNS:localhost,IP:127.0.0.1" -keyout "$tmp/tls.key" -out "$tmp/tls.crt" 2>/dev/null
python3 - "$tmp" <<'PY'
import pathlib,sys,json,copy
p=pathlib.Path(sys.argv[1])
o=json.loads((p/"deploy.json").read_text());t=o["spec"]["template"]
def write(n,d):(p/n).write_text(json.dumps(d))
write("deploy-original.json",[{"op":"replace","path":"/spec/template","value":t}])
c=next(c for c in t["spec"]["containers"] if c["name"]=="grafana")
assert not any(x["name"]=="GF_SERVER_PROTOCOL" for x in c.get("env",[]))
# Existing sidecars have no HTTP reload URL; fail closed if this differs.
assert all(not any(e["name"]=="REQ_URL" and e.get("value","").startswith("http://") for e in x.get("env",[])) for x in t["spec"]["containers"] if x["name"]!="grafana")
c.setdefault("env",[]).extend([{"name":"GF_SERVER_PROTOCOL","value":"https"},{"name":"GF_SERVER_CERT_FILE","value":"/tls/tls.crt"},{"name":"GF_SERVER_CERT_KEY","value":"/tls/tls.key"}])
c.setdefault("volumeMounts",[]).append({"name":"grafana-web-tls","mountPath":"/tls","readOnly":True})
t["spec"].setdefault("volumes",[]).append({"name":"grafana-web-tls","secret":{"secretName":"boutique-grafana-web-tls","defaultMode":288}})
for pkey in ("readinessProbe","livenessProbe","startupProbe"):
 if "httpGet" in c.get(pkey,{}):c[pkey]["httpGet"]["scheme"]="HTTPS"
write("deploy-patch.json",[{"op":"replace","path":"/spec/template","value":t}])
d=json.loads((p/"monitor.json").read_text())["spec"]["endpoints"];new=copy.deepcopy(d)
for e in new:
 e["scheme"]="https";e["tlsConfig"]={"ca":{"configMap":{"name":"boutique-grafana-web-ca","key":"tls.crt"}},"serverName":"supervision-grafana.monitoring.svc","insecureSkipVerify":False}
write("monitor-original.json",[{"op":"replace","path":"/spec/endpoints","value":d}])
write("monitor-patch.json",[{"op":"replace","path":"/spec/endpoints","value":new}])
PY
k create secret tls boutique-grafana-web-tls --cert="$tmp/tls.crt" --key="$tmp/tls.key" >/dev/null
k create cm boutique-grafana-web-ca --from-file=tls.crt="$tmp/tls.crt" >/dev/null
k patch deploy supervision-grafana --type=json --patch-file="$tmp/deploy-patch.json" --dry-run=server >/dev/null
k patch servicemonitor supervision-grafana --type=json --patch-file="$tmp/monitor-patch.json" --dry-run=server >/dev/null
changed=1
k patch servicemonitor supervision-grafana --type=json --patch-file="$tmp/monitor-patch.json" >/dev/null
k patch deploy supervision-grafana --type=json --patch-file="$tmp/deploy-patch.json" >/dev/null
k rollout status deploy/supervision-grafana --timeout=180s >/dev/null
ip=$(k get svc supervision-grafana -o jsonpath='{.spec.clusterIP}')
curl -fsS --retry 12 --retry-all-errors --retry-delay 3 --max-time 10 --cacert "$tmp/tls.crt" --resolve "$name:80:$ip" "https://$name:80/api/health" -o /dev/null
code=$(curl -sS --max-time 3 "http://$ip/api/health" -o /dev/null -w '%{http_code}' || true);test "$code" != 200
echo GRAFANA_HTTPS_READY_HTTP_REJECTED
cat > "$tmp/check.py" <<'PY'
import subprocess,json,base64,urllib.request as req,urllib.parse as parse,http.client,ssl,socket
def kube(*args):
    return subprocess.check_output(['sudo','k3s','kubectl','-n','monitoring',*args]).decode().strip()
ip=kube('get','service','supervision-grafana','-o','jsonpath={.spec.clusterIP}')
proto=kube('get','deploy','supervision-grafana','-o','jsonpath={.spec.template.spec.containers[?(@.name=="grafana")].env[?(@.name=="GF_SERVER_PROTOCOL")].value}')
def secret(field):
    return base64.b64decode(kube('get','secret','supervision-grafana','-o','jsonpath={.data.'+field+'}'))
auth='Basic '+base64.b64encode(secret('admin-user')+b':'+secret('admin-password')).decode()
if proto=='https':
    name='supervision-grafana.monitoring.svc'
    context=ssl.create_default_context(cadata=kube('get','cm','boutique-grafana-web-ca','-o','jsonpath={.data.tls\\.crt}'))
    class DirectTLS(http.client.HTTPSConnection):
        def connect(self):
            self.sock=context.wrap_socket(socket.create_connection((ip,80),self.timeout),server_hostname=name)
    def get(path):
        conn=DirectTLS(name,80,timeout=12,context=context)
        try:
            conn.request('GET',path,headers={'Authorization':auth})
            response=conn.getresponse()
            if response.status!=200: raise RuntimeError(f'Grafana HTTPS status {response.status}')
            return json.loads(response.read())
        finally: conn.close()
else:
    def get(path):
        return json.load(req.urlopen(req.Request('http://'+ip+path,headers={'Authorization':auth}),timeout=12))
d=get('/api/dashboards/uid/boutique-emsi')['dashboard']
print('Grafana',d['title'],len(d['panels']),'protocol',proto or 'http')
for panel in d['panels']:
    uid=panel['datasource']['uid']
    suffix='/api/v1/query?query=' if uid=='prometheus' else '/loki/api/v1/query_range?limit=1&query='
    data=get('/api/datasources/proxy/uid/'+uid+suffix+parse.quote(panel['targets'][0]['expr']))['data']
    print(panel['title'],len(data['result']))

PY
ok=0
for i in $(seq 1 18); do
 if python3 "$tmp/check.py" > "$tmp/result" 2>"$tmp/errors"; then ok=1; break; fi
 sleep 4
done
test "$ok" = 1
cat "$tmp/result"
# Preserve the existing checker's location on the real server, now TLS-aware.
if [[ -f /home/azureuser/boutique-emsi/k8s/check-grafana.py ]]; then
 install -m 644 "$tmp/check.py" /home/azureuser/boutique-emsi/k8s/check-grafana.py
fi
done_ok=1
echo GRAFANA_TLS_OK
