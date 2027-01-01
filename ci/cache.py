"""Échange d'une seule image OCI privée entre GitHub Actions et les deux nœuds."""
import hashlib
import json
import os
import re
import secrets
import subprocess
import sys
import tarfile
import tempfile
import time
from pathlib import Path
from urllib.request import Request, urlopen

from relay import ACCOUNT, IMAGE, blob, login

REPO = "ghcr.io/imadelgabbas/boutiqueapp"
CHANNELS = {"server": "response", "agent": "agent-ack"}
URL = ACCOUNT + "/boutique-recette/cache.tar"
LIMIT = 768 * 1024 * 1024


def require(condition, message):
    if not condition:
        raise ValueError(message)


def request(token, method, **kwargs):
    headers = {"Authorization": "Bearer " + token, "x-ms-version": "2023-11-03"}
    if method == "PUT":
        headers.update({"x-ms-blob-type": "BlockBlob", "Content-Length": str(kwargs["size"])})
    return urlopen(Request(URL, kwargs.get("data"), headers, method=method), timeout=120)


def stage(path):
    image = os.environ["IMAGE"]
    require(re.fullmatch(IMAGE, image), "Image inattendue")
    token = login("recette")
    size = path.stat().st_size
    require(0 < size <= LIMIT, "Taille incorrecte")
    with path.open("rb") as f:
        sha = hashlib.file_digest(f, "sha256").hexdigest()
        f.seek(0)
        with request(token, "PUT", size=size, data=f) as resp:
            require(resp.status == 201, "Échec du transfert")
    nonce = secrets.token_hex(24)
    data = dict(id=nonce, image=image, sha256=sha, timestamp=int(time.time()))
    blob(token, "recette", data, name="cache")
    pending = set(CHANNELS)
    for _ in range(48):
        time.sleep(6)
        for role in sorted(pending):
            ack = blob(token, CHANNELS[role], name="cache")
            if ack == dict(id=nonce, image=image, node=role, sha256=sha):
                print(f"{role} : image vérifiée et importée {image}", flush=True)
                pending.remove(role)
        if not pending:
            return
    sys.exit("Confirmation manquante : " + ", ".join(sorted(pending)))


def validate(path, image):
    # Ne jamais appliquer de noms de tags fournis par une archive distante.
    with tarfile.open(path, "r:") as tar:
        names = set()
        for member in tar:
            key = member.name.rstrip("/")
            if member.isdir() and key in ("blobs", "blobs/sha256"):
                continue
            require(member.isfile() and key not in names, "Entrée OCI inattendue")
            names.add(key)
            if key in ("index.json", "oci-layout"):
                require(member.size < 65536, "Métadonnées trop grandes")
                continue
            require(re.fullmatch(r"blobs/sha256/[a-f0-9]{64}", key), "Chemin OCI inattendu")
            with tar.extractfile(member) as f:
                require(hashlib.file_digest(f, "sha256").hexdigest() == key.split("/")[-1],
                        "Contenu OCI altéré")
        manifests = json.load(tar.extractfile("index.json"))["manifests"]
        require(len(manifests) == 1, "Une seule image attendue")
        item = manifests[0]
        require(item["digest"] == image.split("@")[1] and item.get("annotations") == {"org.opencontainers.image.ref.name": "boutiqueapp"}
                and "blobs/sha256/" + image.split(":")[-1] in names, "Référence OCI invalide")


def receive(role):
    token = login(None)
    data = blob(token, "recette", name="cache")
    if not isinstance(data, dict) or type(data.get("timestamp")) is not int:
        return
    nonce = data.get("id", "")
    if not -30 <= time.time() - data["timestamp"] <= 300:
        return
    require(re.fullmatch("[0-9a-f]{48}", nonce), "Identifiant non valide")
    marker = Path("/var/lib/boutique-cache/last")
    if marker.exists() and marker.read_text() == nonce:
        return
    image = data["image"]
    require(re.fullmatch(IMAGE, image), "Registre ou empreinte refusé")
    with tempfile.TemporaryDirectory(dir=marker.parent) as work:
        archive = Path(work) / "image.tar"
        sha = hashlib.sha256()
        with request(token, "GET") as src, archive.open("wb") as dst:
            while chunk := src.read(1024 * 1024):
                require(dst.tell() + len(chunk) <= LIMIT, "Fichier trop grand")
                sha.update(chunk)
                dst.write(chunk)
        require(sha.hexdigest() == data["sha256"], "Archive altérée")
        validate(archive, image)
        k3s = "/usr/local/bin/k3s"
        subprocess.run([k3s, "ctr", "-n", "k8s.io", "images", "import", "--digests",
                        "--base-name", REPO, "--no-unpack", str(archive)], check=True, timeout=100)
        # containerd peut n'importer que le tag. Vérifier sa cible avant de créer l'alias.
        ctr = [k3s, "ctr", "-n", "k8s.io", "images"]
        rows = subprocess.check_output(ctr + ["ls"], text=True, timeout=30).splitlines()
        targets = {cols[0]: cols[2] for row in rows if len(cols := row.split()) >= 3}
        if image not in targets:
            source = REPO + ":boutiqueapp"
            require(targets.get(source) == image.split("@")[1], "Cible du tag incorrecte")
            subprocess.run(ctr + ["tag", source, image], check=True, timeout=30)
        for attempt in range(10):
            status = subprocess.run([k3s, "crictl", "inspecti", image], stdout=subprocess.PIPE,
                                    timeout=10)
            if status.returncode == 0:
                break
            time.sleep(1)
        status.check_returncode()
        info = status.stdout
        require(image in json.loads(info)["status"]["repoDigests"], "Image absente de K3s")
    blob(token, CHANNELS[role], dict(id=nonce, node=role, image=image, sha256=sha.hexdigest()),
         name="cache")
    marker.write_text(nonce)
    print(f"{role} : {image} prêt", flush=True)


if __name__ == "__main__":
    if sys.argv[1] == "stage":
        stage(Path(sys.argv[2]))
    else:
        receive(sys.argv[1])
