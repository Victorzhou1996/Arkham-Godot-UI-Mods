"""Run with python -B -m unittest discover -s tools."""
import json
from pathlib import Path
import runpy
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

    def checked(self, card, features=None, **fields):
        pack = dict(id="sample", api=2, cards=[dict(code=":sample:001", name="Test", **card)], **fields)
        self.a.write_text(json.dumps(pack), encoding="utf8")
        check = runpy.run_path(str(Path(__file__).with_name("check-dev.py")))["check_manifests"]
        return check([self.a], features)

    def test_script_references(self):
        (self.root / "valid.js").write_text("function run() { return []; }", encoding="utf8")
        self.assertFalse(self.checked(dict(script="./valid.js")))
        for name in ("missing.js", "../valid.js", "D:/mods/file.js", "", "inside/../valid.js"):
            self.assertIn(".script", str(self.checked(dict(script=name))))
        self.assertIn("$.wasm", str(self.checked({}, wasm="absent.wasm")))

    def test_portrait(self):
        self.assertFalse(self.checked(dict(portraitFocus=[0, 1])))
        for value in ([-1, 0], [0.5], [0, 1.1], ["x", 0]):
            self.assertIn("portraitFocus", str(self.checked(dict(portraitFocus=value))))

    def test_feature_levels(self):
        old = {"hooks-v1", "hooks-v2", "hooks-v3"}
        for version, meta in [
                ("hooks-v4", {"concentration": {"test": ["health"]}}),
                ("hooks-v4", {"_modifiers": [{"modifiers": [{"tag": "SkillTestAdvantage"}]}]}),
                ("hooks-v5", {"noBasicWeakness": True}),
                ("hooks-v5", {"_interlude": [{"spendXp": {"amount": 1}}]}),
                ("hooks-v5", {"_onSetup": [{"changeSpawnLocation": {}}]})]:
            card = dict(kind="json", type="asset", meta=meta)
            self.assertIn(version, str(self.checked(card, old)))
            self.assertFalse(self.checked(card, old | {version}, requiresFeatures=[version]))
        self.assertTrue(self.checked({}, requiresFeatures=["hooks-v45"]))

    def test_share_printed_uses(self):
        hook = dict(hook="onSharePrintedUses", kind="asset", matcher=dict(tag="AnyAsset"), useType="Charge")
        card = dict(kind="json", type="asset", meta={"_hooks": [hook]})
        flags = ["hooks-v1", "hooks-v43"]
        self.assertIn("hooks-v43", str(self.checked(card)))
        self.assertIn("hooks-v43", str(self.checked(card, {"hooks-v1"}, requiresFeatures=flags)))
        for token in ("Charge", "Ammo", "Secret", "Supply", "Evidence"):
            hook["useType"] = token
            self.assertFalse(self.checked(card, set(flags), requiresFeatures=flags))
        self.assertTrue(self.checked(dict(card, type="event"), requiresFeatures=flags))
        hook["kind"] = "enemy"
        self.assertTrue(self.checked(card, requiresFeatures=flags))
        hook.update(kind="asset", useType="Damage")
        self.assertTrue(self.checked(card, requiresFeatures=flags))
        del hook["useType"]
        self.assertTrue(self.checked(card, requiresFeatures=flags))

    def test_v43_modifiers(self):
        for mod in [dict(tag="ScenarioModifier", contents="batchEnemyDiscard"),
                    dict(tag="ScenarioModifierValue", contents=["printedAbilityUses", "Charge"])]:
            card = dict(kind="json", type="enemy", meta={"_modifiers": [dict(modifiers=[mod])]})
            self.assertIn("hooks-v43", str(self.checked(card)))
            self.assertFalse(self.checked(card, requiresFeatures=["hooks-v43"]))
        mod["contents"][1] = "Damage"
        self.assertTrue(self.checked(card, requiresFeatures=["hooks-v43"]))

    def test_v44_direct_assignment(self):
        for key in ("assignDirectDamageToInvestigator", "assignDirectHorrorToInvestigator"):
            mod = dict(tag="ScenarioModifierValue", contents=[key, "$each"])
            card = dict(kind="json", type="asset", meta={"_modifiers": [dict(modifiers=[mod])]})
            flags = ["hooks-v1", "hooks-v44"]
            self.assertIn("hooks-v44", str(self.checked(card)))
            self.assertIn("hooks-v44", str(self.checked(card, {"hooks-v1"}, requiresFeatures=flags)))
            self.assertFalse(self.checked(card, set(flags), requiresFeatures=flags))
            for tail in ([], [""], [" "], [None], [7], [False], [{}], ["$each", 2]):
                mod["contents"] = [key, *tail]
                self.assertTrue(self.checked(card, set(flags), requiresFeatures=flags), tail)

    def test_faction_reference(self):
        rows = [dict(faction_ref="faction_selected", level=dict(min=3, max=5), limit=5),
                dict(faction_select=["seeker", "guardian"], level=dict(min=0, max=2))]
        face = dict(code=":sample:001", name="Test", real_name="Test", type_code="investigator", deck_options=rows)
        card = dict(kind="json", type="investigator", front=face, catalog=dict(face, encounter_code=None))
        self.assertIn("hooks-v42", str(self.checked(card)))
        self.assertFalse(self.checked(card, requiresFeatures=["hooks-v42"]))
        rows[0]["faction_ref"] = "missing"
        self.assertIn("faction_ref", str(self.checked(card, requiresFeatures=["hooks-v42"])))

    def test_play_criteria_and_costs(self):
        flags = ["hooks-v41"]
        card = {"kind": "json", "type": "event", "def": {"criteria": {"tag": "AtLeastInvestigatorsHere", "contents": 3}}}
        self.assertIn("hooks-v41", str(self.checked(card)))
        self.assertTrue(self.checked(card, {"hooks-v40"}, requiresFeatures=flags))
        self.assertFalse(self.checked(card, set(flags), requiresFeatures=flags))
        for bad in (False, -1, "3", 0, 2.5):
            card["def"]["criteria"]["contents"] = bad
            self.assertTrue(self.checked(card, requiresFeatures=flags))
        for bad in (None, 1, [{}], ["Free"]):
            self.assertTrue(self.checked(dict(kind="json", type="asset",
                meta={"_abilities": [{"additionalCosts": bad}]}), requiresFeatures=flags))
        hook = dict(hook="onTreatCostsAsPaid", kind="investigator",
                    matcher=dict(tag="InvestigatorWithId", contents="$id"))
        inv = dict(kind="json", type="investigator",
                   meta={"_hooks": [hook], "_elderSignSteps": [{"grantTreatCostsAsPaid": 1}]})
        self.assertIn("hooks-v40", str(self.checked(inv)))
        self.assertFalse(self.checked(inv, requiresFeatures=["hooks-v40"]))
        inv["meta"]["_elderSignSteps"][0]["grantTreatCostsAsPaid"] = 101
        self.assertTrue(self.checked(inv, requiresFeatures=["hooks-v40"]))

    def test_invalid_rules(self):
        for tests in ([], ["health", "health"], ["invalid"]):
            self.assertTrue(self.checked(dict(kind="json", type="asset", meta={"concentration": {"test": tests}})))
        face = dict(code=":sample:001", name="Test", real_name="Test", type_code="investigator")
        for value in (0, 51, True, "1"):
            card = dict(front={**face, "deck_options": [{"levelPerXp": value, "level": {"max": 2}}]})
            self.assertIn("levelPerXp", str(self.checked(card)))
        for value in ({}, {"trait": []}, {"wrong": ["Relic"]}):
            card = dict(front={**face, "deck_requirements": {"uncounted": value}})
            self.assertIn("uncounted", str(self.checked(card)))

    def test_new_examples(self):
        root = Path(__file__).resolve().parents[1]
        samples = sorted((root / "examples").glob("*/manifest.json"))
        self.assertTrue({"hooks-v4", "hooks-v5", "hooks-v43", "hooks-v44"} <= {p.parent.name for p in samples})
        result = self.run_check(*samples, "--core-json", root / "devkit/runtime/core.json")
        self.assertEqual(result.returncode, 0, result.stderr)
