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
