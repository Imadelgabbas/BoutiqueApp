"""Contrôles hors ligne du transfert privé."""
import hashlib
import io
import json
import tarfile
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

import cache


class ImageTest(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.path = Path(folder.name) / "image.tar"
        self.digest = hashlib.sha256(b"{}").hexdigest()
        self.image = cache.REPO + "@sha256:" + self.digest

    def make(self, content=b"{}", tag="boutiqueapp"):
        item = {"digest": "sha256:" + self.digest,
                "annotations": {"org.opencontainers.image.ref.name": tag}}
        with tarfile.open(self.path, "w") as tar:
            for name, data in [("index.json", json.dumps({"manifests": [item]}).encode()),
                               ("blobs/sha256/" + self.digest, content)]:
                entry = tarfile.TarInfo(name)
                entry.size = len(data)
                tar.addfile(entry, io.BytesIO(data))

    def test_manifest(self):
        self.make()
        cache.validate(self.path, self.image)

    def test_corrupt(self):
        self.make(b"changed")
        with self.assertRaises(ValueError):
            cache.validate(self.path, self.image)

    def test_wrong_digest(self):
        self.make()
        with self.assertRaises(ValueError):
            cache.validate(self.path, cache.REPO + "@sha256:" + "0" * 64)

    def test_wrong_name(self):
        self.make(tag="other")
        with self.assertRaises(ValueError):
            cache.validate(self.path, self.image)

    def simulate_node(self, target):
        self.make()
        archive = self.path.read_bytes()
        data = dict(image=self.image, id="1" * 48, timestamp=int(cache.time.time()),
                    sha256=hashlib.sha256(archive).hexdigest())
        listing = f"{cache.REPO}:boutiqueapp manifest sha256:{target}\n"
        with patch.object(cache, "login", return_value="simulation"), \
                patch.object(cache, "Path", side_effect=lambda p: self.path.parent / "last" if p.startswith("/var/lib/") else Path(p)), \
                patch.object(cache, "blob", return_value=data) as send, \
                patch.object(cache, "request", return_value=io.BytesIO(archive)), \
                patch.object(cache.subprocess, "check_output", return_value=listing), \
                patch.object(cache.subprocess, "run") as run:
            run.return_value.returncode = 0
            run.return_value.stdout = json.dumps({"status": {"repoDigests": [self.image]}})
            cache.receive("agent")
            self.assertEqual(run.call_args_list[1].args[0][-3:],
                             ["tag", cache.REPO + ":boutiqueapp", self.image])
            self.assertEqual(send.call_args.args[1], "agent-ack")

    def test_import_by_tag(self):
        self.simulate_node(self.digest)

    def test_refuse_unexpected_tag_target(self):
        with self.assertRaisesRegex(ValueError, "Cible du tag incorrecte"):
            self.simulate_node("1" * 64)

    def test_missing_node(self):
        self.make()
        with patch.dict(cache.os.environ, IMAGE=self.image), patch.object(cache, "login"), \
                patch.object(cache, "request") as put, patch.object(cache, "blob", return_value=None), \
                patch.object(cache.time, "sleep"):
            put.return_value.__enter__.return_value.status = 201
            with self.assertRaisesRegex(SystemExit, "agent, server"):
                cache.stage(self.path)


if __name__ == "__main__":
    unittest.main()
