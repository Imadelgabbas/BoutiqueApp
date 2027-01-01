#!/usr/bin/env bash
# Isolated TLS proof using synthetic data; never changes dev/recette/production.
set -euo pipefail
umask 077
ns=boutique-tls-pilot
host=tls-pilot.boutique.test
kc(){ k3s kubectl "$@"; }
k(){ kc -n "$ns" "$@"; }
[[ -z $(kc get ns "$ns" --ignore-not-found -o name) ]] || { echo 'Pilot namespace already exists; refuse to overwrite'; exit 2; }
image=$(kc -n recette get deploy boutiqueapp -o jsonpath='{.spec.template.spec.containers[0].image}')
[[ "$image" =~ ^ghcr\.io/imadelgabbas/boutiqueapp@sha256:[0-9a-f]{64}$ ]]
tmp=$(mktemp -d /dev/shm/boutique-tls.XXXXXXXX)
created=0
cleanup(){
 local rc=$?
 if [[ $created == 1 ]]; then
   # Only this script's uniquely created disposable namespace; never delete an existing environment.
   if [[ $(kc get ns "$ns" -o jsonpath='{.metadata.labels.purpose}' 2>/dev/null) == 'boutique-tls-proof' ]]; then
     kc delete ns "$ns" --wait=false >/dev/null || true
   fi
 fi
 rm -rf -- "$tmp"
 echo "TLS_PILOT_EXIT=$rc"
}
trap cleanup EXIT
kc create ns "$ns" >/dev/null
created=1
kc label ns "$ns" purpose=boutique-tls-proof >/dev/null
openssl req -x509 -newkey rsa:2048 -nodes -days 7 -sha256 -subj '/CN=BoutiqueApp TLS pilot CA' -addext 'basicConstraints=critical,CA:TRUE' -addext 'keyUsage=critical,keyCertSign,cRLSign' -keyout "$tmp/ca.key" -out "$tmp/ca.crt" 2>/dev/null
cert(){
 local name=$1 cn=$2 san=$3
 openssl req -new -newkey rsa:2048 -nodes -subj "/CN=$cn" -keyout "$tmp/$name.key" -out "$tmp/$name.csr" 2>/dev/null
 printf 'basicConstraints=critical,CA:FALSE\nkeyUsage=critical,digitalSignature,keyEncipherment\nextendedKeyUsage=serverAuth\nsubjectAltName=%s\n' "$san" > "$tmp/$name.ext"
 openssl x509 -req -in "$tmp/$name.csr" -CA "$tmp/ca.crt" -CAkey "$tmp/ca.key" -CAcreateserial -days 7 -sha256 -extfile "$tmp/$name.ext" -out "$tmp/$name.crt" 2>/dev/null
 openssl verify -CAfile "$tmp/ca.crt" "$tmp/$name.crt" >/dev/null
}
cert mongo mongodb.boutique-tls-pilot.svc 'DNS:mongodb.boutique-tls-pilot.svc,DNS:mongodb,DNS:localhost,IP:127.0.0.1'
cert app boutiqueapp.boutique-tls-pilot.svc 'DNS:boutiqueapp.boutique-tls-pilot.svc,DNS:boutiqueapp'
cert edge "$host" "DNS:$host"
cat "$tmp/mongo.crt" "$tmp/mongo.key" > "$tmp/mongo.pem"
openssl rand -hex 24 > "$tmp/pfx-pass"
openssl pkcs12 -export -out "$tmp/app.pfx" -inkey "$tmp/app.key" -in "$tmp/app.crt" -passout file:"$tmp/pfx-pass" >/dev/null 2>&1
password=$(openssl rand -hex 24)
printf 'BOUTIQUE_DB_PASSWORD=%s\n' "$password" > "$tmp/mongo.env"
printf 'MongoDbSettings__ConnectionString=mongodb://boutique:%s@mongodb.boutique-tls-pilot.svc:27017/BoutiqueDevOps?authSource=BoutiqueDevOps&tls=true\nMongoDbSettings__DatabaseName=BoutiqueDevOps\nASPNETCORE_Kestrel__Certificates__Default__Password=%s\n' "$password" "$(cat "$tmp/pfx-pass")" > "$tmp/app.env"
unset password
k create secret generic mongo-pilot --from-env-file="$tmp/mongo.env" >/dev/null
k create secret generic app-pilot --from-env-file="$tmp/app.env" >/dev/null
k create secret generic mongo-tls --from-file=server.pem="$tmp/mongo.pem" --from-file=ca.crt="$tmp/ca.crt" >/dev/null
k create secret generic app-tls --from-file=server.pfx="$tmp/app.pfx" --from-file=ca.crt="$tmp/ca.crt" >/dev/null
k create secret generic pilot-ca --from-file=ca.crt="$tmp/ca.crt" >/dev/null
k create secret tls pilot-edge --cert="$tmp/edge.crt" --key="$tmp/edge.key" >/dev/null
cat > "$tmp/lab.yaml" <<'YAML'
apiVersion: networking.k8s.io/v1
kind: NetworkPolicy
metadata: {name: isolate-pilot}
spec:
  podSelector: {}
  policyTypes: [Ingress]
  ingress:
    - from: [{podSelector: {matchLabels: {app: boutiqueapp}}}]
      ports: [{port: 27017}]
    - from:
        - namespaceSelector: {matchLabels: {kubernetes.io/metadata.name: kube-system}}
          podSelector: {matchLabels: {app.kubernetes.io/name: traefik}}
      ports: [{port: 8443}]
---
apiVersion: v1
kind: Service
metadata: {name: mongodb}
spec:
  selector: {app: mongodb}
  ports: [{port: 27017}]
---
apiVersion: apps/v1
kind: Deployment
metadata: {name: mongodb}
spec:
  replicas: 1
  selector: {matchLabels: {app: mongodb}}
  template:
    metadata: {labels: {app: mongodb}}
    spec:
      automountServiceAccountToken: false
      securityContext: {runAsUser: 999, runAsGroup: 999, fsGroup: 999, runAsNonRoot: true, seccompProfile: {type: RuntimeDefault}}
      initContainers:
        - name: seed
          image: mongo:8.0
          securityContext: {allowPrivilegeEscalation: false, capabilities: {drop: [ALL]}}
          envFrom: [{secretRef: {name: mongo-pilot}}]
          command: ["/bin/bash", "-ec"]
          args:
            - |
              mongod --dbpath /data/db --bind_ip 127.0.0.1 --port 27018 --wiredTigerCacheSizeGB 0.25 > /tmp/seed.log 2>&1 &
              pid=$!
              trap 'kill "$pid" 2>/dev/null || true; wait "$pid" 2>/dev/null || true' EXIT
              for i in {1..30}; do mongosh --quiet --port 27018 --eval 'db.runCommand({ping:1}).ok' >/dev/null 2>&1 && break; sleep 1; done
              mongosh --quiet --port 27018 --eval 'db.getSiblingDB("BoutiqueDevOps").createUser({user:"boutique",pwd:process.env.BOUTIQUE_DB_PASSWORD,roles:[{role:"readWrite",db:"BoutiqueDevOps"}]})' >/dev/null
          resources: {requests: {memory: 384Mi, cpu: 100m}, limits: {memory: 1Gi, cpu: "1"}}
          volumeMounts: [{name: data, mountPath: /data/db}]
      containers:
        - name: mongodb
          image: mongo:8.0
          command: ["mongod"]
          args: ["--dbpath", "/data/db", "--bind_ip_all", "--auth", "--wiredTigerCacheSizeGB", "0.25", "--tlsMode", "requireTLS", "--tlsCertificateKeyFile", "/tls/server.pem", "--tlsCAFile", "/tls/ca.crt", "--tlsAllowConnectionsWithoutCertificates"]
          securityContext: {allowPrivilegeEscalation: false, capabilities: {drop: [ALL]}}
          envFrom: [{secretRef: {name: mongo-pilot}}]
          readinessProbe: {tcpSocket: {port: 27017}, periodSeconds: 5}
          resources: {requests: {memory: 384Mi, cpu: 100m}, limits: {memory: 1Gi, cpu: "1"}}
          volumeMounts: [{name: data, mountPath: /data/db}, {name: tls, mountPath: /tls, readOnly: true}]
      volumes: [{name: data, emptyDir: {}}, {name: tls, secret: {secretName: mongo-tls, defaultMode: 0440}}]
---
apiVersion: v1
kind: Service
metadata: {name: boutiqueapp}
spec:
  selector: {app: boutiqueapp}
  ports: [{name: https, port: 8443, targetPort: 8443}]
---
apiVersion: apps/v1
kind: Deployment
metadata: {name: boutiqueapp}
spec:
  replicas: 1
  selector: {matchLabels: {app: boutiqueapp}}
  template:
    metadata: {labels: {app: boutiqueapp}}
    spec:
      automountServiceAccountToken: false
      securityContext: {runAsUser: 1654, runAsGroup: 1654, fsGroup: 1654, runAsNonRoot: true, seccompProfile: {type: RuntimeDefault}}
      containers:
        - name: boutiqueapp
          image: IMAGE_PLACEHOLDER
          imagePullPolicy: Never
          securityContext: {allowPrivilegeEscalation: false, capabilities: {drop: [ALL]}}
          ports: [{name: https, containerPort: 8443}]
          envFrom: [{secretRef: {name: app-pilot}}]
          env:
            - {name: ASPNETCORE_URLS, value: "https://+:8443"}
            - {name: ASPNETCORE_ENVIRONMENT, value: Production}
            - {name: ASPNETCORE_Kestrel__Certificates__Default__Path, value: /tls/server.pfx}
            - {name: SSL_CERT_FILE, value: /tls/ca.crt}
            - {name: SmtpSettings__Host, value: localhost}
            - {name: SmtpSettings__Port, value: "1025"}
            - {name: SmtpSettings__User, value: ""}
            - {name: SmtpSettings__Password, value: ""}
            - {name: SmtpSettings__FromEmail, value: demo@example.invalid}
          readinessProbe: {httpGet: {scheme: HTTPS, path: /health/ready, port: https}, periodSeconds: 5, timeoutSeconds: 5}
          livenessProbe: {httpGet: {scheme: HTTPS, path: /health/live, port: https}, initialDelaySeconds: 15, periodSeconds: 10}
          resources: {requests: {memory: 128Mi, cpu: 100m}, limits: {memory: 512Mi, cpu: 750m}}
          volumeMounts: [{name: tls, mountPath: /tls, readOnly: true}, {name: hero, mountPath: /app/wwwroot/images/hero}]
      volumes: [{name: tls, secret: {secretName: app-tls, defaultMode: 0440}}, {name: hero, emptyDir: {}}]
YAML
sed -i "s|IMAGE_PLACEHOLDER|$image|" "$tmp/lab.yaml"
k apply --dry-run=server -f "$tmp/lab.yaml" >/dev/null
k apply -f "$tmp/lab.yaml" >/dev/null
k rollout status deploy/mongodb --timeout=180s
k rollout status deploy/boutiqueapp --timeout=180s
# MongoDB must authenticate a TLS client and reject plaintext.
k exec deploy/mongodb -- /bin/bash -ec 'mongosh --quiet --host localhost --tls --tlsCAFile /tls/ca.crt --username boutique --password "$BOUTIQUE_DB_PASSWORD" --authenticationDatabase BoutiqueDevOps BoutiqueDevOps --eval "db.runCommand({ping:1}).ok"' | grep -x 1 >/dev/null
echo 'MONGODB_TLS_AUTH_PING=1'
if k exec deploy/mongodb -- mongosh --quiet 'mongodb://localhost:27017/?serverSelectionTimeoutMS=3000' --eval 'db.runCommand({ping:1}).ok' >/dev/null 2>&1; then echo 'Unexpected plaintext access'; exit 1; fi
echo 'MONGODB_PLAINTEXT_REJECTED'
# Inspect installed CRD schema before choosing the documented CA field.
if kc explain serverstransport.spec.rootCAsSecrets >/dev/null 2>&1; then cafield='rootCAsSecrets: [pilot-ca]'; else cafield='rootCAs: [{secret: pilot-ca}]'; fi
cat > "$tmp/route.yaml" <<YAML
apiVersion: traefik.io/v1alpha1
kind: ServersTransport
metadata: {name: pilot-transport}
spec:
  serverName: boutiqueapp.boutique-tls-pilot.svc
  insecureSkipVerify: false
  $cafield
---
apiVersion: traefik.io/v1alpha1
kind: IngressRoute
metadata: {name: boutiqueapp}
spec:
  entryPoints: [websecure]
  routes:
    - match: Host(\`tls-pilot.boutique.test\`)
      kind: Rule
      services:
        - {name: boutiqueapp, port: 8443, scheme: https, serversTransport: pilot-transport}
  tls: {secretName: pilot-edge}
YAML
k apply --dry-run=server -f "$tmp/route.yaml" >/dev/null
k apply -f "$tmp/route.yaml" >/dev/null
for route in /health/ready / /Produits /Users/Login; do
 code=$(curl -sS --retry 8 --retry-all-errors --retry-delay 3 --max-time 10 --cacert "$tmp/ca.crt" --resolve "$host:443:10.30.1.10" "https://$host$route" -o /dev/null -w '%{http_code}')
 [[ "$code" == 200 ]]; echo "END_TO_END_TLS $route $code"
done
k get deploy boutiqueapp mongodb
k get serverstransport pilot-transport -o jsonpath='{.spec.insecureSkipVerify}'; echo
# Independently check no live namespace was altered by this proof.
for n in dev recette production; do kc -n "$n" get deploy boutiqueapp mongodb -o custom-columns=NAME:.metadata.name,READY:.status.readyReplicas --no-headers; done
echo TLS_PILOT_OK
