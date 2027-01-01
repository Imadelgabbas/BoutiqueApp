"""Recette BoutiqueApp. Deux canaux séparés par les droits Azure."""
import base64
import tempfile
import json
import os
import re
import secrets
import subprocess
import sys
import time
from pathlib import Path
from urllib.error import HTTPError
from urllib.parse import urlencode
from urllib.request import Request, urlopen

ACCOUNT = "https://stboutiquee4ef607e651c.blob.core.windows.net"
TENANT = "f93d5f40-88c0-4650-b8f2-cc4ec3ef6a10"
CLIENTS = {"probe": "acacda42-f147-4666-97af-75d3a80a07b7", "recette": "ffc654c4-e2b6-4f51-a2bd-992098f72755"}
IMAGE = r"ghcr\.io/imadelgabbas/boutiqueapp@sha256:[a-f0-9]{64}"
REF = {"probe": "refs/heads/devops/ci-cd", "recette": "refs/heads/master"}


def fetch(url, headers, data=None):
    with urlopen(Request(url, data, headers, method="PUT" if data else "GET"), timeout=12) as r:
        return json.load(r) if data is None else None


def login(channel):
    if not channel:
        return fetch("http://169.254.169.254/metadata/identity/oauth2/token?"
                     "api-version=2018-02-01&resource=https%3A%2F%2Fstorage.azure.com%2F"
                     "&client_id=d717de89-ccd3-4f14-81f0-52498a091171", {"Metadata": "true"})["access_token"]
    assertion = fetch(os.environ["ACTIONS_ID_TOKEN_REQUEST_URL"] +
                      "&audience=api%3A%2F%2FAzureADTokenExchange",
                      {"Authorization": "Bearer " + os.environ["ACTIONS_ID_TOKEN_REQUEST_TOKEN"]})["value"]
    form = urlencode(dict(client_id=CLIENTS[channel], grant_type="client_credentials",
                           scope="https://storage.azure.com/.default", client_assertion=assertion,
                           client_assertion_type="urn:ietf:params:oauth:client-assertion-type:jwt-bearer"))
    url = f"https://login.microsoftonline.com/{TENANT}/oauth2/v2.0/token"
    with urlopen(url, form.encode(), timeout=15) as r:
        return json.load(r)["access_token"]


def blob(token, channel, data=None, name="latest"):
    url = f"{ACCOUNT}/boutique-{channel}/{name}.json"
    headers = {"Authorization": "Bearer " + token, "x-ms-version": "2023-11-03"}
    if data:
        headers["x-ms-blob-type"] = "BlockBlob"
    try:
        return fetch(url, headers, json.dumps(data).encode() if data else None)
    except HTTPError as e:
        if e.code != 404 or data:
            raise


def send(channel):
    if (os.environ["GITHUB_REF"] != REF[channel] or os.environ["GITHUB_EVENT_NAME"] != "push"
            or os.environ["GITHUB_REPOSITORY"] != "Imadelgabbas/BoutiqueApp"):
        sys.exit("Contexte GitHub interdit")
    token = login(channel)
    nonce = secrets.token_hex(24)
    image = os.getenv("IMAGE", "") if channel == "recette" else ""
    if channel == "recette" and not re.fullmatch(IMAGE, image):
        sys.exit("Image non valide")
    blob(token, channel, dict(id=nonce, timestamp=int(time.time()), image=image))
    print("Demande envoyée à K3s", flush=True)
    for _ in range(65):
        time.sleep(8)
        result = blob(token, "response", name=channel)
        if result and result.get("id") == nonce and result.get("image") == image:
            verify(result)
            if result.get("ready") is not True:
                sys.exit("Échec en recette, consulter le journal du serveur")
            print("K3s a confirmé que BoutiqueApp est prête en recette")
            return
    sys.exit("Aucune confirmation du cluster")


def message(result):
    return json.dumps([result["id"], result["image"], result["ready"]]).encode()


def verify(result):
    with tempfile.NamedTemporaryFile() as sig:
        sig.write(base64.b64decode(result["signature"], validate=True))
        sig.flush()
        subprocess.run(["openssl", "dgst", "-sha256", "-verify", "ci/relay.pub",
                        "-signature", sig.name], input=message(result), check=True)


def serve():
    token = login(None)
    for channel in ("recette", "probe"):
        req = blob(token, channel)
        if not isinstance(req, dict) or not re.fullmatch("[0-9a-f]{48}", str(req.get("id"))):
            continue
        marker = Path("/var/lib/boutique-relay") / channel
        if marker.exists() and marker.read_text() == req["id"]:
            continue
        if type(req.get("timestamp")) is not int or not -30 <= time.time()-req["timestamp"] <= 150:
            continue
        image = req.get("image")
        if channel == "probe" and image == "":
            command = ["kubectl", "-n", "recette", "rollout", "status", "deployment/boutiqueapp", "--timeout=65s"]
        elif channel == "recette" and isinstance(image, str) and re.fullmatch(IMAGE, image):
            command = ["bash", "/opt/boutique-relay/deploy.sh", "recette"]
        else:
            continue
        os.environ["KUBE_CONFIG_B64"] = base64.b64encode(Path(os.environ["KUBECONFIG"]).read_bytes()).decode()
        print("Contrôle", channel, flush=True)
        status = subprocess.run(command, env=dict(os.environ, IMAGE=image,
                                GITHUB_REPOSITORY="Imadelgabbas/BoutiqueApp"), timeout=320)
        result = dict(id=req["id"], image=image, ready=status.returncode == 0)
        signature = subprocess.check_output(["openssl", "dgst", "-sha256", "-sign",
                                             "/etc/boutique-relay/sign.pem"], input=message(result))
        result["signature"] = base64.b64encode(signature).decode()
        blob(token, "response", result, name=channel)
        marker.write_text(req["id"])
        break


if __name__ == "__main__":
    if sys.argv[1:] == ["serve"]:
        serve()
    else:
        send(sys.argv[1])
