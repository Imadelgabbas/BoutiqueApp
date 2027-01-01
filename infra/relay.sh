#!/bin/bash
set -euo pipefail
cd /opt/boutique-relay
id boutique-relay >/dev/null 2>&1 || useradd --system --no-create-home --shell /usr/sbin/nologin boutique-relay
install -d -m 750 -g boutique-relay /etc/boutique-relay
key=/etc/boutique-relay/sign.pem
if [ ! -f "$key" ]; then
  openssl genpkey -algorithm EC -pkeyopt ec_paramgen_curve:P-256 -out "$key"
fi
chown root:boutique-relay "$key"
chmod 640 "$key"
ln -sf /usr/local/bin/k3s /opt/boutique-relay/kubectl
cat > credentials <<'EOF'
#!/bin/bash
set -euo pipefail
umask 077
cert=$(base64 -w0 /var/lib/rancher/k3s/server/tls/server-ca.crt)
token=$(/usr/local/bin/k3s kubectl --kubeconfig=/etc/rancher/k3s/k3s.yaml -n recette create token boutique-deploy --duration=12m)
tmp=$(mktemp /run/boutique-relay/token.XXXXXX)
cat >"$tmp" <<CONFIG
apiVersion: v1
kind: Config
clusters:
- name: local
  cluster:
    server: https://127.0.0.1:6443
    certificate-authority-data: $cert
users:
- name: cd
  user:
    token: $token
contexts:
- name: recette
  context: {cluster: local, user: cd, namespace: recette}
current-context: recette
CONFIG
chown boutique-relay "$tmp"
mv -fT "$tmp" /run/boutique-relay/config
EOF
chmod 755 credentials
cat >/etc/systemd/system/boutique-relay.service <<'EOF'
[Unit]
Description=Contrôle privé BoutiqueApp recette
After=k3s.service network-online.target
Requires=k3s.service
[Service]
Type=oneshot
User=boutique-relay
Environment=PATH=/opt/boutique-relay:/usr/local/bin:/usr/bin:/bin
Environment=KUBECONFIG=/run/boutique-relay/config
RuntimeDirectory=boutique-relay
RuntimeDirectoryMode=0700
StateDirectory=boutique-relay
Environment=HOME=/var/lib/boutique-relay
ExecStartPre=+/opt/boutique-relay/credentials
ExecStart=/usr/bin/python3 -I /opt/boutique-relay/relay.py serve
TimeoutStartSec=400
NoNewPrivileges=yes
ProtectSystem=strict
ProtectHome=yes
PrivateTmp=yes
UMask=0077
EOF
cat >/etc/systemd/system/boutique-relay.timer <<'EOF'
[Timer]
OnActiveSec=5
OnUnitInactiveSec=30
AccuracySec=3
[Install]
WantedBy=timers.target
EOF
systemctl daemon-reload
systemctl enable --now boutique-relay.timer
systemctl start boutique-relay.service || { journalctl -u boutique-relay.service -n 10 -o cat; exit 1; }
openssl pkey -in "$key" -pubout
