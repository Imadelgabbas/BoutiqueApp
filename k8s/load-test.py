"""Test borné de la page catalogue sur le seul environnement de recette."""
import concurrent.futures
import http.client
import socket
import ssl
import statistics
import subprocess
import time
import base64

def kube(*args):
    return subprocess.check_output(["k3s", "kubectl", "-n", "recette", *args]).decode().strip()

host = "recette.boutique.test"
pem = base64.b64decode(kube("get", "secret", "boutique-tls", "-o", "jsonpath={.data.tls\\.crt}"))
ctx = ssl.create_default_context(cadata=pem.decode())
end = time.monotonic() + 90

def client():
    timings = []
    errors = 0
    conn = http.client.HTTPSConnection(host, timeout=3, context=ctx)
    while time.monotonic() < end:
        t = time.monotonic()
        try:
            if conn.sock is None:
                raw = socket.create_connection(("10.30.1.10", 443), timeout=3)
                conn.sock = ctx.wrap_socket(raw, server_hostname=host)
            conn.request("GET", "/Produits")
            response = conn.getresponse()
            response.read()
            if response.status == 200:
                timings.append((time.monotonic() - t) * 1000)
            else:
                errors += 1
        except (OSError, http.client.HTTPException):
            conn.close()
            errors += 1
        if errors >= 5:
            break
        time.sleep(max(0, 0.1 - (time.monotonic() - t)))
    conn.close()
    return timings, errors

with concurrent.futures.ThreadPoolExecutor(4) as pool:
    tasks = [pool.submit(client) for _ in range(4)]
    while not all(t.done() for t in tasks):
        print(kube("get", "hpa", "boutiqueapp", "--no-headers"), flush=True)
        time.sleep(10)
    times = [n for t in tasks for n in t.result()[0]]
    failures = sum(t.result()[1] for t in tasks)
    print("HTTP 200", len(times), "erreurs", failures)
    if len(times) > 1:
        print("p95 ms", round(statistics.quantiles(times, n=100)[94], 2))
    if failures or not times:
        raise SystemExit(1)
