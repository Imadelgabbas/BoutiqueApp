#!/usr/bin/env bash
# Exercice volontaire sur le laboratoire, uniquement hors livraison en cours.
set -euo pipefail
[[ ${1:-} == --production-demo ]] || exit 2
umask 077
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT
k(){ k3s kubectl -n production "$@"; }
current(){ k get deploy/boutiqueapp -o jsonpath='{.spec.template.spec.containers[0].image}'; }
health(){
  curl -fsS --max-time 8 --cacert "$tmp/cert" --resolve production.boutique.test:443:10.30.1.10 \
    https://production.boutique.test/health/ready -o /dev/null -w '%{http_code}'
}
k rollout status deploy/boutiqueapp --timeout=60s
[[ $(k get deploy/boutiqueapp -o jsonpath='{.spec.strategy.rollingUpdate.maxUnavailable}') == 0 ]]
before=$(current)
[[ "$before" =~ ^ghcr\.io/imadelgabbas/boutiqueapp@sha256:[a-f0-9]{64}$ ]]
k get secret boutique-tls -o jsonpath='{.data.tls\.crt}' | base64 -d > "$tmp/cert"
[[ $(health) == 200 ]]
export GITHUB_REPOSITORY=Imadelgabbas/BoutiqueApp
export IMAGE="ghcr.io/imadelgabbas/boutiqueapp@sha256:$(printf '%064d' 0)"
# Compte limité à la livraison. Ne jamais transmettre le kubeconfig administrateur.
cert=$(base64 -w0 /var/lib/rancher/k3s/server/tls/server-ca.crt)
token=$(k create token boutique-deploy --duration=10m)
export KUBE_CONFIG_B64
KUBE_CONFIG_B64=$(base64 -w0 <<EOF
apiVersion: v1
kind: Config
clusters:
- name: k3s
  cluster: {server: "https://127.0.0.1:6443", certificate-authority-data: $cert}
users:
- name: cd
  user: {token: $token}
contexts:
- name: test
  context: {cluster: k3s, user: cd, namespace: production}
current-context: test
EOF
)
unset token
start=$SECONDS
rc=0
bash ci/deploy.sh production > "$tmp/result" 2>&1 || rc=$?
unset KUBE_CONFIG_B64
cat "$tmp/result"
if [[ $(current) == "$IMAGE" ]]; then
  echo "Restauration de secours nécessaire, test échoué" >&2
  k patch deployment/boutiqueapp --type=json -p="[
    {\"op\":\"test\",\"path\":\"/spec/template/spec/containers/0/image\",\"value\":\"$IMAGE\"},
    {\"op\":\"replace\",\"path\":\"/spec/template/spec/containers/0/image\",\"value\":\"$before\"}]"
  k rollout status deployment/boutiqueapp --timeout=100s
  exit 1
fi
[[ $rc == 1 && $(current) == "$before" ]]
grep -q 'restauration' "$tmp/result"
k rollout status deploy/boutiqueapp --timeout=45s
[[ $(k get deploy/boutiqueapp -o jsonpath='{.status.availableReplicas}') -ge 1 && $(health) == 200 ]]
elapsed=$((SECONDS-start))
echo "Production restaurée : $before, code=$rc HTTPS=200 durée totale=${elapsed}s"
((elapsed < 300))
