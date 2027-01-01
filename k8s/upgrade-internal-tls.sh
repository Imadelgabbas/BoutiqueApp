#!/usr/bin/env bash
# Upgrade one existing BoutiqueApp lab namespace using its existing data and image.
# Run only from K3s server; no database reset or credential logging.
set -euo pipefail
umask 077
ns=${1:?dev, recette ou production}
case "$ns" in dev|recette|production) ;; *) exit 2;; esac
kc(){ k3s kubectl "$@"; }
k(){ kc -n "$ns" "$@"; }
tmp=$(mktemp -d /dev/shm/boutique-upgrade.XXXXXXXX)
host="$ns.boutique.test"
changed=0
committed=0
saved=0
restore(){
 local rc=$?
 trap - EXIT
 if [[ $rc != 0 && $changed == 1 && $saved == 1 && $committed == 0 ]]; then
  echo "TLS_UPGRADE_FAILED restoring $ns"
  set +e
  k patch deploy mongodb --type=json --patch-file="$tmp/mongo-original.json" >/dev/null
  k rollout status deploy/mongodb --timeout=160s >/dev/null
  k patch deploy boutiqueapp --type=json --patch-file="$tmp/app-original.json" >/dev/null
  k rollout status deploy/boutiqueapp --timeout=180s >/dev/null
  if [[ -f "$tmp/service-original.json" ]]; then k patch service boutiqueapp --type=json --patch-file="$tmp/service-original.json" >/dev/null; fi
  k apply -f "$tmp/ingress-original.json" >/dev/null
  k delete ingressroute boutiqueapp-internal-tls --ignore-not-found >/dev/null
  k apply -f "$tmp/policy-original.json" >/dev/null
  # Keep generated secrets for safe recovery; no original secret modified.
  echo "TLS_ROLLBACK_ATTEMPTED $ns"
 fi
 rm -rf -- "$tmp"
 echo "TLS_UPGRADE_EXIT=$rc"
 exit "$rc"
}
trap restore EXIT
for x in secret/boutique-mongo-internal secret/boutique-app-internal secret/boutique-internal-settings secret/boutique-internal-ca service/boutiqueapp-internal-tls ingressroute/boutiqueapp-internal-tls serverstransport/boutique-internal; do
 [[ -z $(k get "$x" --ignore-not-found -o name) ]] || { echo "Existing TLS resource, refuse overwrite: $x"; exit 2; }
done
k rollout status deploy/mongodb --timeout=90s >/dev/null
k rollout status deploy/boutiqueapp --timeout=90s >/dev/null
k get deploy mongodb -o json > "$tmp/mongo.json"
k get deploy boutiqueapp -o json > "$tmp/app.json"
k get ingress boutiqueapp -o json > "$tmp/ingress.json"
k get service boutiqueapp -o json > "$tmp/service.json"
k get networkpolicy isolation -o json > "$tmp/policy.json"
k get secret boutique-tls -o jsonpath='{.data.tls\.crt}' | base64 -d > "$tmp/edge.crt"
openssl x509 -in "$tmp/edge.crt" -checkend 3600 -noout >/dev/null
for route in /health/ready / /Produits /Users/Login; do
 curl -fsS --cacert "$tmp/edge.crt" --resolve "$host:443:10.30.1.10" --max-time 15 "https://$host$route" -o /dev/null
done
python3 - "$tmp" <<'PY'
import json,sys,pathlib
p=pathlib.Path(sys.argv[1])
for name in ("mongo","app"):
 d=json.loads((p/f"{name}.json").read_text())
 assert d["spec"]["template"]["spec"]["containers"][0]["name"] == {"mongo":"mongodb","app":"boutiqueapp"}[name]
 (p/f"{name}-original.json").write_text(json.dumps([{"op":"replace","path":"/spec/template","value":d["spec"]["template"]}]))
d=json.loads((p/"service.json").read_text())
(p/"service-original.json").write_text(json.dumps([{"op":"replace","path":"/spec/ports","value":d["spec"]["ports"]}]))
(p/"service-secure.json").write_text(json.dumps([{"op":"replace","path":"/spec/ports","value":[{"name":"https","port":443,"targetPort":"https","protocol":"TCP"}]}]))
for name in ("ingress","policy"):
 d=json.loads((p/f"{name}.json").read_text())
 d["metadata"]={k:v for k,v in d["metadata"].items() if k in ("name","namespace","labels","annotations")}
 d.pop("status",None)
 (p/f"{name}-original.json").write_text(json.dumps(d))
PY
saved=1
openssl req -x509 -newkey rsa:2048 -nodes -days 365 -sha256 -subj "/CN=BoutiqueApp $ns internal CA" -addext 'basicConstraints=critical,CA:TRUE' -addext 'keyUsage=critical,keyCertSign,cRLSign' -keyout "$tmp/ca.key" -out "$tmp/ca.crt" 2>/dev/null
cert(){
 local name=$1 cn=$2 san=$3
 openssl req -new -newkey rsa:2048 -nodes -subj "/CN=$cn" -keyout "$tmp/$name.key" -out "$tmp/$name.csr" 2>/dev/null
 printf 'basicConstraints=critical,CA:FALSE\nkeyUsage=critical,digitalSignature,keyEncipherment\nextendedKeyUsage=serverAuth\nsubjectAltName=%s\n' "$san" > "$tmp/$name.ext"
 openssl x509 -req -in "$tmp/$name.csr" -CA "$tmp/ca.crt" -CAkey "$tmp/ca.key" -CAcreateserial -days 180 -sha256 -extfile "$tmp/$name.ext" -out "$tmp/$name.crt" 2>/dev/null
 openssl verify -CAfile "$tmp/ca.crt" "$tmp/$name.crt" >/dev/null
}
cert mongo "mongodb.$ns.svc" "DNS:mongodb.$ns.svc,DNS:mongodb.$ns.svc.cluster.local,DNS:mongodb,DNS:localhost,IP:127.0.0.1"
cert app "boutiqueapp.$ns.svc" "DNS:boutiqueapp.$ns.svc,DNS:boutiqueapp.$ns.svc.cluster.local,DNS:boutiqueapp"
cat "$tmp/mongo.crt" "$tmp/mongo.key" > "$tmp/mongo.pem"
cat /etc/ssl/certs/ca-certificates.crt "$tmp/ca.crt" > "$tmp/ca-bundle.crt"
openssl rand -hex 24 > "$tmp/pfx-pass"
openssl pkcs12 -export -out "$tmp/app.pfx" -inkey "$tmp/app.key" -in "$tmp/app.crt" -passout file:"$tmp/pfx-pass" >/dev/null 2>&1
uri=$(k get secret boutique-settings -o jsonpath='{.data.MongoDbSettings__ConnectionString}' | base64 -d)
[[ "$uri" == mongodb://boutique:*@mongodb:27017/BoutiqueDevOps\?authSource=BoutiqueDevOps ]] || { echo 'Unexpected Mongo connection format; refuse'; exit 2; }
printf 'MongoDbSettings__ConnectionString=%s&tls=true\nASPNETCORE_Kestrel__Certificates__Default__Password=%s\n' "$uri" "$(cat "$tmp/pfx-pass")" > "$tmp/settings"
unset uri
k create secret generic boutique-mongo-internal --from-file=server.pem="$tmp/mongo.pem" --from-file=ca.crt="$tmp/ca.crt" >/dev/null
k create secret generic boutique-app-internal --from-file=server.pfx="$tmp/app.pfx" --from-file=ca-bundle.crt="$tmp/ca-bundle.crt" >/dev/null
k create secret generic boutique-internal-ca --from-file=ca.crt="$tmp/ca.crt" >/dev/null
k create secret generic boutique-internal-settings --from-env-file="$tmp/settings" >/dev/null
python3 - "$tmp" <<'PY'
import json,sys,pathlib,copy
p=pathlib.Path(sys.argv[1])
def gen(name,template):
 (p/f"{name}.patch").write_text(json.dumps([{"op":"replace","path":"/spec/template","value":template}]))
m=json.loads((p/"mongo.json").read_text())["spec"]["template"]
c=m["spec"]["containers"][0]
assert "--tlsMode" not in c["args"]
c["args"] += ["--tlsMode","preferTLS","--tlsCertificateKeyFile","/tls/server.pem","--tlsCAFile","/tls/ca.crt","--tlsAllowConnectionsWithoutCertificates"]
c["volumeMounts"].append({"name":"internal-tls","mountPath":"/tls","readOnly":True})
m["spec"]["volumes"].append({"name":"internal-tls","secret":{"secretName":"boutique-mongo-internal","defaultMode":288}})
gen("mongo-prefer",m)
c["args"][c["args"].index("--tlsMode")+1]="requireTLS"
gen("mongo-require",m)
a=json.loads((p/"app.json").read_text())["spec"]["template"]
c=a["spec"]["containers"][0]
assert not any(v["name"]=="internal-tls" for v in a["spec"]["volumes"])
env={e["name"]:e for e in c.get("env",[])}
def literal(n,v):env[n]={"name":n,"value":v}
def secret(n):env[n]={"name":n,"valueFrom":{"secretKeyRef":{"name":"boutique-internal-settings","key":n}}}
literal("ASPNETCORE_URLS","http://+:8080;https://+:8443")
literal("ASPNETCORE_Kestrel__Certificates__Default__Path","/tls/server.pfx")
literal("SSL_CERT_FILE","/tls/ca-bundle.crt")
secret("ASPNETCORE_Kestrel__Certificates__Default__Password")
secret("MongoDbSettings__ConnectionString")
c["env"]=list(env.values())
c["ports"].append({"name":"https","containerPort":8443})
c["volumeMounts"].append({"name":"internal-tls","mountPath":"/tls","readOnly":True})
a["spec"]["volumes"].append({"name":"internal-tls","secret":{"secretName":"boutique-app-internal","defaultMode":288}})
gen("app-dual",a)
literal("ASPNETCORE_URLS","https://+:8443")
env.pop("ASPNETCORE_HTTP_PORTS",None)
c["env"]=list(env.values())
c["ports"]=[x for x in c["ports"] if x["name"]!="http"]
for probe in ("readinessProbe","livenessProbe"):
 c[probe]["httpGet"]["scheme"]="HTTPS";c[probe]["httpGet"]["port"]="https"
gen("app-secure",a)
n=json.loads((p/"policy-original.json").read_text())
for rule in n["spec"]["ingress"]:
 if any(x.get("port")==8080 for x in rule.get("ports",[])):
  rule["ports"].append({"port":8443})
(p/"policy-dual.json").write_text(json.dumps(n))
for rule in n["spec"]["ingress"]:
 rule["ports"]=[x for x in rule.get("ports",[]) if x.get("port")!=8080]
(p/"policy-secure.json").write_text(json.dumps(n))
PY
for x in mongo-prefer mongo-require; do k patch deploy mongodb --type=json --patch-file="$tmp/$x.patch" --dry-run=server >/dev/null; done
for x in app-dual app-secure; do k patch deploy boutiqueapp --type=json --patch-file="$tmp/$x.patch" --dry-run=server >/dev/null; done
changed=1
k apply -f "$tmp/policy-dual.json" >/dev/null
k patch deploy mongodb --type=json --patch-file="$tmp/mongo-prefer.patch" >/dev/null
k rollout status deploy/mongodb --timeout=180s >/dev/null
k exec deploy/mongodb -- /bin/bash -ec 'mongosh --quiet --host localhost --tls --tlsCAFile /tls/ca.crt --username boutique --password "$BOUTIQUE_DB_PASSWORD" --authenticationDatabase BoutiqueDevOps BoutiqueDevOps --eval "db.runCommand({ping:1}).ok"' | grep -x 1 >/dev/null
echo "$ns MONGODB_TLS_AUTH_PING=1"
k patch deploy boutiqueapp --type=json --patch-file="$tmp/app-dual.patch" >/dev/null
k rollout status deploy/boutiqueapp --timeout=180s >/dev/null
echo "$ns APP_DUAL_READY"
if kc explain serverstransport.spec.rootCAsSecrets >/dev/null 2>&1; then cafield='rootCAsSecrets: [boutique-internal-ca]'; else cafield='rootCAs: [{secret: boutique-internal-ca}]'; fi
cat > "$tmp/route.yaml" <<YAML
apiVersion: v1
kind: Service
metadata: {name: boutiqueapp-internal-tls}
spec:
  selector: {app: boutiqueapp}
  ports: [{name: https, port: 8443, targetPort: https}]
---
apiVersion: traefik.io/v1alpha1
kind: ServersTransport
metadata: {name: boutique-internal}
spec:
  serverName: boutiqueapp.$ns.svc
  insecureSkipVerify: false
  $cafield
---
apiVersion: traefik.io/v1alpha1
kind: IngressRoute
metadata: {name: boutiqueapp-internal-tls}
spec:
  entryPoints: [websecure]
  routes:
    - match: Host(\`$host\`)
      kind: Rule
      priority: 1000
      services:
        - {name: boutiqueapp-internal-tls, port: 8443, scheme: https, serversTransport: boutique-internal}
  tls: {secretName: boutique-tls}
YAML
k apply --dry-run=server -f "$tmp/route.yaml" >/dev/null
k apply -f "$tmp/route.yaml" >/dev/null
echo "$ns TLS_ROUTE_APPLIED"
check_routes(){
 for route in /health/ready / /Produits /Users/Login; do
  code=000
  for i in $(seq 1 18); do
   code=$(curl -sS --max-time 10 --cacert "$tmp/edge.crt" --resolve "$host:443:10.30.1.10" "https://$host$route" -o /dev/null -w '%{http_code}' 2>/dev/null) || code=000
   [[ "$code" == 200 ]] && break
   sleep 3
  done
  echo "$ns TLS $route $code"; [[ "$code" == 200 ]]
 done
}
check_routes
k patch deploy mongodb --type=json --patch-file="$tmp/mongo-require.patch" >/dev/null
k rollout status deploy/mongodb --timeout=180s >/dev/null
k exec deploy/mongodb -- /bin/bash -ec 'mongosh --quiet --host localhost --tls --tlsCAFile /tls/ca.crt --username boutique --password "$BOUTIQUE_DB_PASSWORD" --authenticationDatabase BoutiqueDevOps BoutiqueDevOps --eval "db.runCommand({ping:1}).ok"' | grep -x 1 >/dev/null
if k exec deploy/mongodb -- mongosh --quiet 'mongodb://localhost:27017/?serverSelectionTimeoutMS=3000' --eval 'db.runCommand({ping:1}).ok' >/dev/null 2>&1; then echo 'Unexpected plaintext Mongo access'; exit 1; fi
echo "$ns MONGODB_PLAINTEXT_REJECTED"
k patch deploy boutiqueapp --type=json --patch-file="$tmp/app-secure.patch" >/dev/null
k rollout status deploy/boutiqueapp --timeout=180s >/dev/null
k apply -f "$tmp/policy-secure.json" >/dev/null
k delete ingress boutiqueapp >/dev/null
check_routes
k rollout status deploy/boutiqueapp --timeout=60s >/dev/null
k get deploy mongodb boutiqueapp
test "$(k get serverstransport boutique-internal -o jsonpath='{.spec.insecureSkipVerify}')" = false
echo "$ns TRAEFIK_CERT_VERIFY=true"
k patch service boutiqueapp --type=json --patch-file="$tmp/service-secure.json" >/dev/null
committed=1
echo "TLS_UPGRADE_OK $ns"
