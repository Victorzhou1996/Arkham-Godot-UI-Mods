"""Offline manifest checks for development packs. Needs Python 3 and jsonschema."""
import argparse
import json
from pathlib import Path
import sys

from jsonschema import Draft7Validator


ROOT = Path(__file__).resolve().parents[1]


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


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
    if module:
        parent = path.parent.resolve()
        file = (parent / module).resolve()
        if parent not in file.parents or not file.is_file():
            errors.append("$.wasm expected an existing module in the pack")

    def visit(value, at, card):
        if isinstance(value, list):
            for i, child in enumerate(value):
                visit(child, f"{at}[{i}]", card)
        if not isinstance(value, dict):
            return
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
