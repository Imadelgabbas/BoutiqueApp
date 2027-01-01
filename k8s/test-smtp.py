"""Vérifie un vrai e-mail SMTP avec un identifiant unique, sans panne applicative."""
import datetime as dt
import json
import secrets
import subprocess
import sys
import time
import urllib.request


def service(name):
    return subprocess.check_output(["k3s", "kubectl", "-n", "monitoring", "get",
                                    "service", name, "-o", "jsonpath={.spec.clusterIP}"], text=True)


am, mail = sys.argv[1:] or (service("boutique-alertmanager"), service("mailpit"))
marker = "BoutiqueTestSMTP" + secrets.token_hex(6)
start = time.monotonic()
now = dt.datetime.now(dt.timezone.utc)
data = [{"labels": {"alertname": marker, "namespace": "dev", "severity": "warning"},
         "startsAt": now.isoformat(), "endsAt": (now + dt.timedelta(minutes=2)).isoformat()}]
req = urllib.request.Request(f"http://{am}:9093/api/v2/alerts", json.dumps(data).encode(),
                             {"Content-Type": "application/json"})
with urllib.request.urlopen(req, timeout=5) as response:
    print("Alertmanager", response.status, marker)
for _ in range(40):
    with urllib.request.urlopen(f"http://{mail}:8025/api/v1/messages?limit=50", timeout=5) as response:
        messages = json.load(response)["messages"]
    for msg in messages:
        if msg["Subject"] == f"[firing] {marker} / dev" and msg["To"][0]["Address"] == "exploitation@boutique.test":
            print("SMTP OK", msg["Subject"], round(time.monotonic() - start, 2), "s")
            sys.exit(0)
    time.sleep(2)
sys.exit("Notification SMTP absente")
