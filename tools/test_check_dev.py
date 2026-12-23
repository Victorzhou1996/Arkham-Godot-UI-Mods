"""Run with python -B -m unittest discover -s tools."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest


class ManifestChecks(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.root = Path(folder.name)
        self.a = self.pack("a", "alpha", ":one:001")
        self.b = self.pack("b", "beta", ":two:001")

    def pack(self, name, identifier, *codes):
        path = self.root / (name + ".json")
        cards = [{"code": code, "name": "Sample"} for code in codes]
        path.write_text(json.dumps({"id": identifier, "cards": cards}), encoding="utf8")
        return path

    def run_check(self, *args):
        return subprocess.run(
            [sys.executable, "-B", Path(__file__).with_name("check-dev.py"), *args],
            capture_output=True, text=True)

    def test_single_and_distinct(self):
        for paths in [(self.a,), (self.a, self.b), (self.b, self.a)]:
            result = self.run_check(*paths)
            self.assertEqual(result.returncode, 0, result.stderr)
            self.assertIn("PASS", result.stdout)

    def test_shared_code_both_orders(self):
        combo = self.pack("combo", "combo", ":two:002", ":one:001")
        for paths in [(self.a, combo), (combo, self.a)]:
            result = self.run_check(*paths)
            self.assertNotEqual(result.returncode, 0)
            self.assertIn(":one:001", result.stderr)
            self.assertIn("a.json: $.cards[0].code", result.stderr)
            self.assertIn("combo.json: $.cards[1].code", result.stderr)

    def test_id_collision_and_invalid_manifest(self):
        other = self.pack("other", "alpha", ":two:002")
        self.b.write_text("{", encoding="utf8")
        result = self.run_check(self.a, self.b, other)
        self.assertNotEqual(result.returncode, 0)
        for field in ["a.json: $.id", "other.json: $.id", "alpha", "b.json"]:
            self.assertIn(field, result.stderr)

    def test_local_duplicate(self):
        dup = self.pack("dup", "dup", ":dup:001", ":dup:001")
        result = self.run_check(dup)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("duplicate code", result.stderr)
