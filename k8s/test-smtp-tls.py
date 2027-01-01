"""Inject one synthetic warning via TLS Alertmanager and check the local Mailpit receipt."""
import datetime as dt
import json
import secrets
import subprocess
import tempfile
import pathlib
import socket
import time
import urllib.request
import contextlib
def kube(*args):
    return subprocess.check_output(["k3s","kubectl","-n","monitoring",*args],text=True).strip()
def service(n):
    return kube("get","svc",n,"-o","jsonpath={.spec.clusterIP}")
marker="BoutiqueTestSMTP"+secrets.token_hex(6)
now=dt.datetime.now(dt.timezone.utc)
a=[{"labels":{"alertname":marker,"namespace":"dev","severity":"warning"},"startsAt":now.isoformat(),"endsAt":(now+dt.timedelta(minutes=2)).isoformat()}]
with tempfile.TemporaryDirectory(dir="/dev/shm",prefix="boutique-alert-check.") as td:
    p=pathlib.Path(td)
    (p/"ca.crt").write_text(kube("get","cm","boutique-monitoring-ca","-o","jsonpath={.data.alertmanager\\.crt}")+"\n")
    (p/"alert.json").write_text(json.dumps(a))
    with socket.socket() as s:
        s.bind(("127.0.0.1",0));port=s.getsockname()[1]
    log=(p/"forward.log").open("w")
    proc=subprocess.Popen(["k3s","kubectl","-n","monitoring","port-forward","svc/mailpit",f"{port}:8025"],stdout=log,stderr=log)
    try:
        for _ in range(20):
            if "Forwarding from" in (p/"forward.log").read_text():break
            if proc.poll() is not None: raise RuntimeError("Mailpit port-forward failed")
            time.sleep(0.5)
        start=time.monotonic()
        host="boutique-alertmanager.monitoring.svc"
        result=subprocess.run(["curl","-fsS","--max-time","10","--cacert",str(p/"ca.crt"),"--resolve",f"{host}:9093:{service('boutique-alertmanager')}","-H","Content-Type: application/json","-X","POST","--data-binary","@"+str(p/"alert.json"),f"https://{host}:9093/api/v2/alerts","-o","/dev/null","-w","%{http_code}"],capture_output=True,text=True,check=True)
        print("ALERTMANAGER_HTTPS",result.stdout,marker)
        for _ in range(45):
            try:
                with urllib.request.urlopen(f"http://127.0.0.1:{port}/api/v1/messages?limit=50",timeout=5) as r:
                    messages=json.load(r)["messages"]
                if any(m["Subject"]==f"[firing] {marker} / dev" and m["To"][0]["Address"]=="exploitation@boutique.test" for m in messages):
                    print("MAILPIT_TLS_SMTP_RECEIVED",round(time.monotonic()-start,2),"s");break
            except OSError: pass
            time.sleep(2)
        else: raise RuntimeError("Notification locale non confirmée")
    finally:
        proc.terminate()
        with contextlib.suppress(subprocess.TimeoutExpired):proc.wait(5)
        if proc.poll() is None:proc.kill()
        log.close()
