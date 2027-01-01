#!/usr/bin/env bash
# Extend monitoring to production and add a sampled readiness availability indicator.
# Preserve existing TLS on Loki, current images, databases, and alert routing.
set -euo pipefail
umask 077
kc(){ k3s kubectl "$@"; }
k(){ kc -n monitoring "$@"; }
tmp=$(mktemp -d /dev/shm/boutique-monitoring.XXXXXXXX)
changed=0; created=0; ok=0
cleanup(){
 rc=$?; trap - EXIT
 if [[ $rc != 0 && $changed == 1 && $ok == 0 ]]; then
  set +e
  k patch cm alloy --type=json --patch-file="$tmp/alloy.original.json" >/dev/null
  k patch cm boutique-dashboard --type=json --patch-file="$tmp/dashboard.original.json" >/dev/null
  k rollout restart deploy/alloy >/dev/null
  k rollout status deploy/alloy --timeout=120s >/dev/null
  if [[ $created == 1 ]]; then kc -n production delete rolebinding boutique-logs --ignore-not-found >/dev/null; fi
  echo MONITORING_COVERAGE_RESTORE_ATTEMPTED
 fi
 rm -rf -- "$tmp"
 echo "MONITORING_COVERAGE_EXIT=$rc"; exit "$rc"
}
trap cleanup EXIT
k rollout status deploy/alloy --timeout=90s >/dev/null
k rollout status deploy/loki --timeout=90s >/dev/null
kc -n production rollout status deployment/boutiqueapp --timeout=90s >/dev/null
k get cm alloy -o json > "$tmp/alloy.cm"
k get cm boutique-dashboard -o json > "$tmp/dashboard.cm"
python3 - "$tmp" <<'PY'
import pathlib,sys,json
p=pathlib.Path(sys.argv[1])
def save(n,o):
 (p/f"{n}.json").write_text(json.dumps(o))
def patch(n,old,new):
 save(n+".original",[{"op":"replace","path":"/data","value":old}])
 save(n+".patch",[{"op":"replace","path":"/data","value":new}])
a=json.loads((p/"alloy.cm").read_text())["data"]; new=dict(a);s=new["config.alloy"]
assert "https://loki:3100/loki/api/v1/push" in s and "insecure_skip_verify = false" in s, "TLS not configured"
old='names = ["dev", "recette"]'; upgraded='names = ["dev", "recette", "production"]'
assert old in s or upgraded in s, "Unexpected discovery namespaces"
new["config.alloy"]=s.replace(old,upgraded)
patch("alloy",a,new)
d=json.loads((p/"dashboard.cm").read_text())["data"];new=dict(d);dash=json.loads(d["dashboard.json"])
assert dash["uid"]=="boutique-emsi"
logs=next(x for x in dash["panels"] if x["id"]==7)
logs["targets"][0]["expr"]=' {namespace=~"dev|recette|production",container="boutiqueapp"}'
panel={"id":8,"title":"Disponibilité observée (24 h)","description":"Part des échantillons disponibles avec au moins une instance prête. Objectif 99,5 %. Les périodes sans télémétrie (VM arrêtées) ne sont pas comptées : ce n’est pas une mesure de SLA de bout en bout.","type":"timeseries","datasource":{"type":"prometheus","uid":"prometheus"},"targets":[{"refId":"A","expr":'100 * avg_over_time((max by(namespace) (kube_deployment_status_replicas_available{namespace=~"dev|recette|production",deployment="boutiqueapp"}) > bool 0)[24h:1m])',"legendFormat":"{{namespace}}"}],"gridPos":{"x":0,"y":32,"w":24,"h":8},"fieldConfig":{"defaults":{"unit":"percent","min":0,"max":100,"thresholds":{"mode":"absolute","steps":[{"color":"red","value":None},{"color":"green","value":99.5}]}},"overrides":[]}}
dash["panels"]=[x for x in dash["panels"] if x["id"]!=8]+[panel]
new["dashboard.json"]=json.dumps(dash,ensure_ascii=False)
patch("dashboard",d,new)
PY
k patch cm alloy --type=json --patch-file="$tmp/alloy.patch.json" --dry-run=server >/dev/null
k patch cm boutique-dashboard --type=json --patch-file="$tmp/dashboard.patch.json" --dry-run=server >/dev/null
kc -n production create rolebinding boutique-logs --clusterrole=boutique-logs --serviceaccount=monitoring:alloy --dry-run=client -o yaml > "$tmp/rbac.yaml"
kc apply --dry-run=server -f "$tmp/rbac.yaml" >/dev/null
if [[ -n "$(kc -n production get rolebinding boutique-logs --ignore-not-found -o name)" ]]; then
 test "$(kc -n production get rolebinding boutique-logs -o jsonpath='{.roleRef.name}')" = boutique-logs
 test "$(kc -n production get rolebinding boutique-logs -o jsonpath='{.subjects[0].name}')" = alloy
else
 created=1
fi
changed=1
kc apply -f "$tmp/rbac.yaml" >/dev/null
kc auth can-i get pods/log --as=system:serviceaccount:monitoring:alloy -n production | grep -x yes >/dev/null
k patch cm alloy --type=json --patch-file="$tmp/alloy.patch.json" >/dev/null
k rollout restart deploy/alloy >/dev/null
k rollout status deploy/alloy --timeout=150s >/dev/null
k patch cm boutique-dashboard --type=json --patch-file="$tmp/dashboard.patch.json" >/dev/null
echo PRODUCTION_ALLOY_RBAC_READY
marker="BOUTIQUE_PROD_LOG_PROOF_$(date +%s)"
pod=$(kc -n production get pod -l app=boutiqueapp --field-selector=status.phase=Running -o jsonpath='{.items[0].metadata.name}')
kc -n production exec "$pod" -- sh -c 'printf "%s\n" "$1" > /proc/1/fd/1' -- "$marker"
kc -n production logs "$pod" --since=2m | grep -F "$marker" >/dev/null
python3 - "$marker" <<'PY'
import subprocess,json,base64,urllib.request as req,urllib.parse as parse,sys,time
def kube(*args):return subprocess.check_output(['k3s','kubectl','-n','monitoring',*args]).decode().strip()
g=kube('get','service','supervision-grafana','-o','jsonpath={.spec.clusterIP}')
def secret(field):return base64.b64decode(kube('get','secret','supervision-grafana','-o','jsonpath={.data.'+field+'}'))
auth='Basic '+base64.b64encode(secret('admin-user')+b':'+secret('admin-password')).decode()
def get(path):
 return json.load(req.urlopen(req.Request('http://'+g+path,headers={'Authorization':auth}),timeout=10))
for _ in range(20):
 try:
  dash=get('/api/dashboards/uid/boutique-emsi')['dashboard']
  panel=next(p for p in dash['panels'] if p['id']==8)
  data=get('/api/datasources/proxy/uid/prometheus/api/v1/query?'+ parse.urlencode({'query':panel['targets'][0]['expr']}))['data']['result']
  q='{namespace="production",container="boutiqueapp"} |= "'+sys.argv[1]+'"'
  p=parse.urlencode({'query':q,'limit':10,'start':str(int((time.time()-180)*1e9)),'end':str(int(time.time()*1e9))})
  logs=get('/api/datasources/proxy/uid/loki/loki/api/v1/query_range?'+p)['data']['result']
  count=sum(len(x.get('values',[])) for x in logs)
  values={x['metric'].get('namespace'):x['value'][1] for x in data}
  if count>0 and all(n in values for n in ['dev','recette','production']):
   print('GRAFANA_PANELS',len(dash['panels']),'PRODUCTION_FRESH_LOG',count,'READINESS_AVAILABILITY_SAMPLED',values)
   break
 except Exception: pass
 time.sleep(4)
else: raise SystemExit("Production log or availability not confirmed")
PY
ok=1
echo MONITORING_COVERAGE_OK
