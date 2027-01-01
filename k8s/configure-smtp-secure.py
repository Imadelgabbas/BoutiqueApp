"""Interactive local credential handoff; no plaintext secret in Azure command, files or output."""
import base64,datetime,getpass,json,os,re,shutil,subprocess,sys,tempfile
from pathlib import Path
from cryptography.hazmat.primitives import hashes,serialization
from cryptography.hazmat.primitives.asymmetric import padding
AZ=shutil.which("az")
SUB=os.environ.get("BOUTIQUE_AZURE_SUBSCRIPTION","")
RG="rg-boutiqueapp-emsi"
VM="boutique-k3s-server"
HERE=Path(__file__).resolve().parent
STATUS=HERE.parent/"smtp-secure-result.json"
def az(*args,timeout=180):
    result=subprocess.run([AZ,*args],capture_output=True,text=True,timeout=timeout)
    if result.returncode: raise RuntimeError("Azure CLI operation failed; no credentials displayed.")
    return result.stdout
def remote(script):
    with tempfile.TemporaryDirectory(prefix="boutique-smtp-encrypted-") as d:
        p=Path(d)/"remote.sh";p.write_text(script,encoding="utf-8",newline="\n")
        return az("vm","run-command","invoke","-g",RG,"-n",VM,"--command-id","RunShellScript","--scripts","@"+str(p),"--query","value[0].message","-o","tsv","--only-show-errors",timeout=300)
def main():
    if not AZ: raise RuntimeError("Azure CLI unavailable.")
    if not re.fullmatch(r"[A-Fa-f0-9-]{36}",SUB): raise RuntimeError("Set the expected Azure subscription ID before running.")
    a=json.loads(az("account","show","-o","json","--only-show-errors"))
    if a["id"]!=SUB or a["name"]!="Azure for Students": raise RuntimeError("Wrong subscription.")
    dry="--dry-run" in sys.argv
    if dry:
        sender="sender@example.invalid"
        password="validationdummy00"
    else:
        print("BoutiqueApp — configuration Gmail dédiée. Rien n'est transmis au chat.")
        sender=input("Adresse Gmail expéditeur ET destinataire du test : ").strip()
        if not re.fullmatch(r"[^\s@]+@[^\s@]+\.[^\s@]+",sender) or len(sender)>120: raise RuntimeError("Adresse invalide.")
        if input("Autorises-tu une alerte synthétique et sa résolution vers cette même boîte ? (O/N) ").strip().lower()!="o": return
        password="".join(getpass.getpass("Mot de passe d'application Google (16 caractères, saisie masquée) : ").split())
        if not re.fullmatch(r"[A-Za-z0-9]{16}",password): raise RuntimeError("Code d'application inattendu ; ne pas saisir le mot de passe normal.")
    nonce=remote("""#!/bin/bash
set -eu
umask 077
d=$(mktemp -d /dev/shm/boutique-smtp-key.XXXXXXXX)
openssl genpkey -algorithm RSA -pkeyopt rsa_keygen_bits:3072 -out "$d/key.pem" >/dev/null 2>&1
printf 'HANDOFF_DIR=%s\\n' "$d"
printf 'KEY_PUBLIC_B64='
openssl pkey -in "$d/key.pem" -pubout -outform DER 2>/dev/null | base64 -w0
printf '\\n'
""")
    path=re.search(r"HANDOFF_DIR=(/dev/shm/boutique-smtp-key\.[A-Za-z0-9]{8})",nonce)
    key=re.search(r"KEY_PUBLIC_B64=([A-Za-z0-9+/=]+)",nonce)
    if not path or not key: raise RuntimeError("Temporary public key not available.")
    folder=path.group(1)
    pub=serialization.load_der_public_key(base64.b64decode(key.group(1)))
    opaque=json.dumps({"email":sender,"password":password},separators=(",",":")).encode()
    cipher=base64.b64encode(pub.encrypt(opaque,padding.OAEP(mgf=padding.MGF1(algorithm=hashes.SHA256()),algorithm=hashes.SHA256(),label=None))).decode()
    del opaque,password
    code=base64.b64encode((HERE/"smtp-external.sh").read_bytes()).decode()
    script="""#!/bin/bash
set -euo pipefail
umask 077
d='@@DIR@@'
case "$d" in /dev/shm/boutique-smtp-key.????????) ;; *) exit 2;; esac
test -d "$d"; test ! -L "$d"; test -f "$d/key.pem"
trap 'rm -f -- "$d/key.pem" "$d/input.json" "$d/configure.sh" "$d/alert.json" "$d/ca.crt"; rmdir -- "$d" 2>/dev/null || true' EXIT
printf '%s' '@@CIPHER@@'|base64 -d|openssl pkeyutl -decrypt -inkey "$d/key.pem" -pkeyopt rsa_padding_mode:oaep -pkeyopt rsa_oaep_md:sha256 -pkeyopt rsa_mgf1_md:sha256 > "$d/input.json"
printf '%s' '@@SCRIPT@@' | base64 -d > "$d/configure.sh"
python3 - "$d" @@DRY@@ <<'PY'
import json,sys,os,pathlib,subprocess
p=pathlib.Path(sys.argv[1]);dry=sys.argv[2]=="1"
o=json.loads((p/"input.json").read_text());(p/"input.json").unlink()
env=os.environ.copy();env["SMTP_SENDER"]=o["email"];env["SMTP_RECIPIENT"]=o["email"]
args=["bash",str(p/"configure.sh")]+(["--dry-run"] if dry else [])
r=subprocess.run(args,input=o["password"]+"\\n",env=env,text=True,capture_output=True)
del o,env
marker="EXTERNAL_SMTP_DRY_RUN_OK" if dry else "EXTERNAL_SMTP_CONFIGURED"
if r.returncode or marker not in r.stdout:
 print("SMTP_CONFIGURATION_FAILED");sys.exit(2)
print(marker)
PY
if [[ @@DRY@@ == 1 ]]; then echo SMTP_SECURE_HANDOFF_DRY_RUN_OK; exit 0; fi
# Submit one synthetic alert using the now-TLS Alertmanager endpoint.
host=boutique-alertmanager.monitoring.svc
ip=$(k3s kubectl -n monitoring get svc boutique-alertmanager -o jsonpath='{.spec.clusterIP}')
k3s kubectl -n monitoring get cm boutique-monitoring-ca -o jsonpath='{.data.alertmanager\\.crt}' > "$d/ca.crt"
python3 - "$d/alert.json" <<'PY'
import datetime,sys,json
now=datetime.datetime.now(datetime.timezone.utc)
name="BoutiqueTestSMTPExternal"+now.strftime("%Y%m%d%H%M%S")
a=[{"labels":{"alertname":name,"namespace":"dev","severity":"warning"},"annotations":{"summary":"Test synthetique DevOps, aucune donnee client"},"startsAt":now.isoformat(),"endsAt":(now+datetime.timedelta(minutes=3)).isoformat()}]
open(sys.argv[1],"w").write(json.dumps(a))
print("TEST_ALERT_NAME",name)
PY
curl -fsS --max-time 10 --cacert "$d/ca.crt" --resolve "$host:9093:$ip" -H 'Content-Type: application/json' -X POST --data-binary @"$d/alert.json" "https://$host:9093/api/v2/alerts" -o /dev/null
echo SMTP_EXTERNAL_TEST_SUBMITTED
"""
    script=script.replace("@@DIR@@",folder).replace("@@CIPHER@@",cipher).replace("@@SCRIPT@@",code).replace("@@DRY@@","1" if dry else "0")
    try:
        out=remote(script)
        configured="EXTERNAL_SMTP_CONFIGURED" in out
        submitted="SMTP_EXTERNAL_TEST_SUBMITTED" in out
        dry_ok="SMTP_SECURE_HANDOFF_DRY_RUN_OK" in out
        alert=re.search(r"TEST_ALERT_NAME (BoutiqueTestSMTPExternal\d+)",out)
        status={"configured":configured,"test_submitted":submitted,"dry_run":dry_ok,"alert_name":alert.group(1) if alert else None,"utc":datetime.datetime.now(datetime.timezone.utc).isoformat()}
        STATUS.write_text(json.dumps(status),encoding="utf-8")
        if dry_ok: print("Secure handoff dry-run OK; aucun e-mail envoyé.")
        elif configured and submitted: print("Configuration SMTP réalisée. Vérifiez votre boîte: "+status["alert_name"])
        elif configured: print("Configuration SMTP réalisée mais l'alerte test n'est pas confirmée.")
        else: print("Configuration non validée. Aucun mot de passe affiché.")
    finally:
        # Second cleanup is harmless and removes only the one generated, validated directory if still present.
        try: remote("set -eu\nd='"+folder+"'\ncase \"$d\" in /dev/shm/boutique-smtp-key.????????) ;; *) exit 2;; esac\nif [ -d \"$d\" ] && [ ! -L \"$d\" ]; then rm -f -- \"$d/key.pem\" \"$d/input.json\" \"$d/configure.sh\" \"$d/alert.json\" \"$d/ca.crt\"; rmdir -- \"$d\" 2>/dev/null || true; fi")
        except Exception: pass
if __name__=="__main__":
    try: main()
    except (RuntimeError,ValueError,subprocess.TimeoutExpired,KeyboardInterrupt) as exc:
        print("Opération interrompue ou non validée. Aucun identifiant affiché.")
        sys.exit(1)
