"""Offline manifest checks for development packs. Needs Python 3 and jsonschema."""
import argparse
import json
from pathlib import Path, PureWindowsPath
import sys

from jsonschema import Draft7Validator


ROOT = Path(__file__).resolve().parents[1]


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


# Keep these names aligned with devkit/frontend/ModRulesV1.cs. Explicit
# requiresFeatures is still needed for dynamic results and changed semantics.
V4_TAGS = {
    "SkillTestAdvantage", "SkillTestDisadvantage", "SkillTestHasAdvantage",
    "SkillTestHasDisadvantage", "ConcentrationLimit", "ConcentrationNoDoubleNegative",
    "SkipConcentrationTest", "ConcentrationTest", "ConcentrationCard", "CardsEnterDeck",
    "ShufflesDiscardIntoDeck", "AddsChaosTokens", "ShuffleDiscardOnlyAbove",
    "SkillValueNotReducedBelow", "CardSkillModifiersApplyToSkill",
}
V4_READS = {
    "event": ("EventOwner", "EventController", "EventCard"),
    "card": ("liveIcons", "fight", "evade", "health"),
    "treachery": ("TreacheryCardsUnderneath", "TreacheryOwner", "TreacheryCard"),
    "chaosToken": ("tokenValue",),
}
V5_TAGS = {"RemoveFromGameInsteadOfExile", "HealthNotReducedBelow",
           "SanityNotReducedBelow", "CardIsRemovedFromGame"}
V5_KEYS = {"cancelInvestigatorDefeat", "changeSpawnLocation", "_interlude", "later",
           "again", "buildDeck", "namedDeck", "giveCards", "gainXp", "spendXp",
           "remember", "remembered", "noBasicWeakness"}


def rule_features(node):
    if isinstance(node, list):
        for item in node:
            yield from rule_features(item)
    elif isinstance(node, dict):
        tag, kind, field = node.get("tag"), node.get("kind"), node.get("get")
        if isinstance(tag, str) and tag in V4_TAGS:
            yield "hooks-v4"
        if isinstance(kind, str) and isinstance(field, str) and (
                field in V4_READS.get(kind, ()) or
                kind in ("enemy", "event", "investigator", "location", "treachery") and field.startswith("token:")):
            yield "hooks-v4"
        if (node.get("skillTest") == "sourceCard" or node.get("completedScenarios") is True
                or node.get("encounterDeck") is True or ("each" in node and "eachLet" in node)
                or (tag == "ScenarioModifierValue" and isinstance(node.get("contents"), list)
                    and node["contents"][:1] == ["advantageMayResolve"])):
            yield "hooks-v4"
        draw, choose = node.get("draw"), node.get("chooseFrom")
        if (V5_KEYS.intersection(node) or field == "availableXp"
                or isinstance(draw, dict) and "from" in draw
                or isinstance(choose, dict) and ("show" in choose or "amount" in choose)):
            yield "hooks-v5"
        for child in node.values():
            yield from rule_features(child)
    elif isinstance(node, str) and node in V5_TAGS:
        yield "hooks-v5"


def local_file(root, name):
    # Interpret Windows separators and drive paths consistently on every host.
    name = name.replace("\\", "/")
    if not name or PureWindowsPath(name).anchor or ":" in name or ".." in name.split("/"):
        return False
    try:
        file = (root / name).resolve()
        return root in file.parents and file.is_file() and file.stat().st_size > 0
    except (OSError, RuntimeError, ValueError):
        return False


def check(path, pack, features, schema):
    errors = []

    def validate(obj, spec, at):
        for err in Draft7Validator(spec).iter_errors(obj):
            errors.append(at + err.json_path[1:] + " " + err.message[:240])

    validate(pack, schema, "$")
    if errors:
        return errors
    required = set(pack.get("requiresFeatures", []))
    module = pack.get("wasm")
    parent = path.parent.resolve()
    if "wasm" in pack and not local_file(parent, module):
        errors.append("$.wasm expected an existing module in the pack")

    def visit(value, at, card):
        if isinstance(value, list):
            for i, child in enumerate(value):
                visit(child, f"{at}[{i}]", card)
        if not isinstance(value, dict):
            return
        tag = value.get("tag")
        def need(feature):
            required.add(feature)
            if feature not in pack.get("requiresFeatures", []):
                errors.append(at + " must declare " + feature + " in requiresFeatures")

        if tag in ("AtLeastInvestigatorsHere", "InvestigatorCount"):
            need("hooks-v41")
            n = value.get("contents")
            if tag == "AtLeastInvestigatorsHere" and (type(n) is not int or not 1 <= n <= 2147483647):
                errors.append(at + ".contents expected a positive integer")
            if tag == "InvestigatorCount" and not (
                    isinstance(n, list) and len(n) == 2 and all(isinstance(x, dict) and x.get("tag") for x in n)):
                errors.append(at + ".contents expected [ValueMatcher, InvestigatorMatcher]")
        if "additionalCosts" in value and at.rsplit("[", 1)[0].endswith("._abilities"):
            need("hooks-v41")
            costs = value["additionalCosts"]
            if not isinstance(costs, list) or any(not isinstance(x, dict) or not x.get("tag") for x in costs):
                errors.append(at + ".additionalCosts expected a list of costs")
        if value.get("hook") == "onSharePrintedUses":
            need("hooks-v43")
            if card.get("type") != "asset":
                errors.append(at + " needs an asset as the provider")
        contents = value.get("contents")
        if (tag == "ScenarioModifierValue" and isinstance(contents, list) and contents
                and contents[0] in ("assignDirectDamageToInvestigator", "assignDirectHorrorToInvestigator")):
            need("hooks-v44")
            if len(contents) != 2 or not isinstance(contents[1], str) or not contents[1].strip():
                errors.append(at + ".contents expected a nonempty investigator ID or binding")
        if tag == "ScenarioModifier" and contents == "batchEnemyDiscard":
            need("hooks-v43")
        if tag == "ScenarioModifierValue" and isinstance(contents, list) and contents[:1] == ["printedAbilityUses"]:
            need("hooks-v43")
            if len(contents) != 2 or contents[1] not in ("Charge", "Ammo", "Secret", "Supply", "Evidence"):
                errors.append(at + ".contents expected a valid use type for printedAbilityUses")
        if value.get("hook") == "onTreatCostsAsPaid":
            need("hooks-v40")
            if card.get("type") != "investigator":
                errors.append(at + " needs an investigator card")
        if tag == "TreatCostsAsPaid" or "grantTreatCostsAsPaid" in value:
            need("hooks-v40")
            if "grantTreatCostsAsPaid" in value:
                bonus = value["grantTreatCostsAsPaid"]
                if len(value) != 1 or type(bonus) is not int or not 1 <= bonus <= 100:
                    errors.append(at + ".grantTreatCostsAsPaid expected a standalone integer 1..100")
        if tag in ("AsPaidCost", "TreatCostsAllowance"):
            errors.append(at + " is an internal cost marker")
        for name, child in value.items():
            where = f"{at}.{name}"
            if name == "wasmCall":
                validate(child, schema["definitions"]["wasmCall"], where)
                if not module or card.get("kind") != "json" or pack.get("api") != 2:
                    errors.append(where + " needs a JSON card and a same-pack api 2 module")
            elif name == "buildql_query":
                required.add("buildql-v1")
            elif name in ("buildql_codes", "extra_deck_config"):
                errors.append(where + " reserved for the loader")
            if name not in ("wasmCall", "push"):
                visit(child, where, card)

    seen = set()
    for i, card in enumerate(pack["cards"]):
        code = card["code"]
        at = f"$.cards[{i}] ({code})"
        if code in seen:
            errors.append(at + " duplicate code")
        seen.add(code)
        meta = card.get("meta", {})
        if "script" in card and not local_file(parent, card["script"]):
            errors.append(at + ".script expected a nonempty file inside the pack")
        required.update(rule_features(meta))
        if "concentration" in meta:
            required.add("hooks-v4")
            if card.get("kind") != "json" or card.get("type") not in ("asset", "event"):
                errors.append(at + ".meta.concentration needs a JSON asset or event")
        for side in ("front", "catalog", "build"):
            face = card.get(side)
            if not isinstance(face, dict):
                continue
            req = face.get("deck_requirements")
            if isinstance(req, dict) and "uncounted" in req:
                required.add("hooks-v4")
                validate(req["uncounted"], schema["definitions"]["uncounted"], at + "." + side + ".deck_requirements.uncounted")
            rows = face.get("deck_options")
            if isinstance(rows, list):
                for j, row in enumerate(rows):
                    if isinstance(row, dict) and "faction_ref" in row:
                        key = f"{at}.{side}.deck_options[{j}].faction_ref"
                        required.add("hooks-v42")
                        if "hooks-v42" not in pack.get("requiresFeatures", []):
                            errors.append(key + " must declare hooks-v42")
                        ref = row["faction_ref"]
                        sources = [x for x in rows if isinstance(x, dict) and "faction_select" in x
                                   and x.get("id", "faction_selected") == ref]
                        if (side == "build" or card.get("type") != "investigator" or card.get("kind") != "json"
                                or not isinstance(ref, str) or not ref.strip() or ref != ref.strip() or len(sources) != 1
                                or {"id", "faction", "faction_select", "option_select", "deck_size_select"}.intersection(row)):
                            errors.append(key + " needs one matching faction_select on this investigator")
                        if (card.get("catalog") or {}).get("deck_options") != (card.get("front") or {}).get("deck_options"):
                            errors.append(key + " front and catalog must have the same deck_options")
                    if isinstance(row, dict) and "levelPerXp" in row:
                        required.add("hooks-v4")
                        key = f"{at}.{side}.deck_options[{j}].levelPerXp"
                        level = row.get("level")
                        if (type(row["levelPerXp"]) is not int or not 1 <= row["levelPerXp"] <= 50
                                or not isinstance(level, dict) or type(level.get("max")) is not int
                                or "base_level" in row):
                            errors.append(key + " needs 1..50 and level.max without base_level")
        if "extraDeck" in meta:
            required.add("hooks-v3")
            if card.get("kind") != "json" or card.get("type") != "investigator" or not all(
                    isinstance(card.get(face), dict) for face in ("front", "catalog")):
                errors.append(at + ".meta.extraDeck needs a JSON investigator, front and catalog")
            if any(key in (card.get(face) or {}) for key in ("side_deck_options", "side_deck_requirements")
                   for face in ("front", "catalog", "build")):
                errors.append(at + ".meta.extraDeck conflicts with side deck options")
        for hook in meta.get("_hooks", []):
            required.add("hooks-v1")
            name = hook["hook"]
            if name in ("onResolvePlayerCard", "onEncounterTest", "onFightTreachery"):
                required.add("hooks-v3")
            if name == "onWaiveCost" or (name == "onResolveKeywords" and any(
                    isinstance(hook.get(key), list) and any(v not in ("Surge", "Peril") for v in hook[key])
                    for key in ("add", "remove"))):
                required.add("hooks-v2")
            if card.get("kind") != "json":
                errors.append(at + ".meta._hooks needs a JSON card")
        visit(card, at, card)
    if required and pack.get("api") != 2:
        errors.append("$.api must be 2 for development features")
    if features is not None:
        for missing in sorted(required - features):
            errors.append("$.requiresFeatures missing from core.json: " + missing)
    return errors


def check_manifests(paths, features):
    schema = read(ROOT / "schemas/manifest.schema.json")
    Draft7Validator.check_schema(schema)
    errors = []
    ids, codes = {}, {}
    for path in paths:
        prefix = f"{path}: " if len(paths) > 1 else ""
        try:
            pack = read(path)
            local = check(path, pack, features, schema)
        except (ValueError, OSError, RecursionError) as exc:
            errors.append(prefix + str(exc))
            continue
        if local:
            errors.extend(prefix + error for error in local)
            continue

        def record(index, key, field):
            here = f"{path}: {field}"
            if key in index:
                errors.append(f"{here} duplicate {key!r}; first declared at {index[key]}")
            else:
                index[key] = here

        record(ids, pack["id"], "$.id")
        for i, card in enumerate(pack["cards"]):
            record(codes, card["code"], f"$.cards[{i}].code")
    return errors


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("manifest", type=Path, nargs="+", help="Manifests to check together")
    parser.add_argument("--core-json", type=Path, help="Check detected feature names against this core.json")
    args = parser.parse_args()
    try:
        features = set(read(args.core_json).get("modFeatures", [])) if args.core_json else None
        errors = check_manifests(args.manifest, features)
    except (ValueError, OSError, RecursionError) as exc:
        sys.exit(str(exc))
    if errors:
        sys.exit("\n".join(errors))
    print("PASS manifest structure and local references", *args.manifest)


if __name__ == "__main__":
    main()
