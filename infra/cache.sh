#!/bin/bash
set -euo pipefail
role=$1
case "$role" in
  agent) unit=k3s-agent.service ;;
  server) unit=k3s.service ;;
  *) exit 2 ;;
esac
install -d -m 755 /opt/boutique-cache
install -m 644 cache.py relay.py /opt/boutique-cache/
cat >/etc/systemd/system/boutique-cache.service <<EOF
[Unit]
Description=Chargement OCI BoutiqueApp ($role)
After=network-online.target $unit
Wants=network-online.target
[Service]
Type=oneshot
StateDirectory=boutique-cache
StateDirectoryMode=0700
WorkingDirectory=/opt/boutique-cache
ExecStart=/usr/bin/python3 -B -E -s /opt/boutique-cache/cache.py $role
UMask=0077
NoNewPrivileges=yes
PrivateTmp=yes
ProtectHome=yes
ProtectSystem=strict
TimeoutStartSec=260
EOF
cat >/etc/systemd/system/boutique-cache.timer <<'EOF'
[Timer]
OnActiveSec=5
OnUnitInactiveSec=25
AccuracySec=2
[Install]
WantedBy=timers.target
EOF
systemctl daemon-reload
systemctl enable --now boutique-cache.timer
systemctl start boutique-cache.service
systemctl is-active boutique-cache.timer
