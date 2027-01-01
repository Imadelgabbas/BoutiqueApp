"""Inventaire éphémère issu exclusivement de la sortie Terraform k3s_nodes."""
import ipaddress
import json
import os
from pathlib import Path
import shutil
import subprocess

import yaml

work = Path("/run/boutique")
sample = {
    "server": {"ansible_host": "192.0.2.10", "ansible_user": "azureuser", "private_ip": "10.30.1.10"},
    "agent": {"ansible_host": "192.0.2.11", "ansible_user": "azureuser", "private_ip": "10.30.1.11"},
}


def inventory(nodes, live):
    if set(nodes) != set(sample):
        raise ValueError("Deux machines attendues : server et agent")
    hosts = {}
    for name, expected in sample.items():
        node = nodes[name]
        public = ipaddress.IPv4Address(node["ansible_host"])
        if live and not public.is_global:
            raise ValueError("IPv4 publique Azure attendue")
        if node["ansible_user"] != "azureuser" or node["private_ip"] != expected["private_ip"]:
            raise ValueError("Sortie incompatible avec le réseau Terraform")
        hosts[name] = dict(expected, ansible_host=str(public))
    if hosts["agent"]["ansible_host"] == hosts["server"]["ansible_host"]:
        raise ValueError("Les deux adresses SSH doivent être différentes")
    return {"all": {"children": {"k3s": {"hosts": hosts}}}}


def main():
    live = "K3S_NODES" in os.environ
    nodes = json.loads(os.environ["K3S_NODES"]) if live else sample
    path = work / "inventory.yml"
    path.write_text(yaml.safe_dump(inventory(nodes, live)))
    command = ["ansible-playbook", "-i", str(path)]
    subprocess.run(command + ["site.yml", "--syntax-check"], check=True)
    if not live:
        subprocess.run(command + ["site.yml", "--list-hosts"], check=True)
        subprocess.run(command + ["test.yml"], check=True)
        return
    key = work / "key"
    shutil.copyfile("/input/key", key)
    key.chmod(0o600)
    # ssh-agent reste dans le conteneur et permet les clés avec phrase secrète.
    os.environ["SSH_AUTH_SOCK"] = str(work / "agent.sock")
    subprocess.run(["ssh-agent", "-a", os.environ["SSH_AUTH_SOCK"]], check=True)
    subprocess.run(["ssh-add", str(key)], check=True)
    key.unlink()
    subprocess.run(command + ["site.yml", "--ssh-common-args",
        "-o StrictHostKeyChecking=yes -o UserKnownHostsFile=/input/known_hosts"], check=True)


if __name__ == "__main__":
    main()

