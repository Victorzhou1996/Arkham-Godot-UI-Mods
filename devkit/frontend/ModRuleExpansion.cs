using System.Text.Json;
using System.Text.Json.Nodes;

namespace ArkhamUI;

// Resolve author-facing syntax once per pack, before hashing and core registration.
// Never depend on the display language, enabled order or fronts from another mod.
internal sealed class ModRuleExpansion(string pack, JsonArray? cards, IReadOnlyDictionary<string, JsonElement>? printed)
{
    readonly Dictionary<string, JsonArray> matches = new(StringComparer.Ordinal);

    static JsonObject Tag(string tag, JsonNode? contents = null)
    {
        var result = new JsonObject { ["tag"] = tag };
        if (contents != null) result["contents"] = contents;
        return result;
    }

    static JsonObject Push(string tag, params JsonNode?[] args) =>
        new() { ["push"] = Tag(tag, new JsonArray(args)) };

    static string Required(JsonObject obj, string field) =>
        obj[field] is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s)
            ? s : throw new InvalidDataException($"Missing or invalid {field}");

    internal void Expand(JsonObject meta, string? type)
    {
        if (meta["_abilities"] is JsonArray abilities)
            foreach (var ability in abilities.OfType<JsonObject>())
            {
                bool drive = ability.ContainsKey("vehicleMove");
                if (!drive && !ability.ContainsKey("vehicleAccess") && !ability.ContainsKey("servitorAction")) continue;
                if (type is not ("asset" or "encounterasset") || ability.ContainsKey("type") != drive ||
                    ability.ContainsKey("proxy") || ability.ContainsKey("zone"))
                    throw new InvalidDataException("Expected an in-play asset ability");
                if (drive)
                {
                    if (ability.ContainsKey("vehicleAccess") || ability.ContainsKey("servitorAction")
                        || ability.ContainsKey("steps") || ability["vehicleMove"] is not JsonObject move)
                        throw new InvalidDataException("Invalid vehicleMove");
                    Drive(ability, move);
                    ability.Remove("vehicleMove");
                }
                else if (ability.Remove("vehicleAccess", out var access))
                {
                    if ((bool?)access != true || ability.ContainsKey("servitorAction") || ability.ContainsKey("steps"))
                        throw new InvalidDataException("Invalid vehicleAccess");
                    Vehicle(ability);
                }
                else Servitor(ability);
            }
        Walk(meta);
    }

    void Walk(JsonNode? node)
    {
        if (node is JsonArray arr)
        {
            foreach (var child in arr) Walk(child);
            return;
        }
        if (node is not JsonObject obj) return;
        foreach (var pair in obj)
            if (pair.Key != "wasmCall") Walk(pair.Value); // args are author data, not card steps
        if (obj.Count != 1) return;
        if (obj.ContainsKey("printedTextContains"))
        {
            var text = Required(obj, "printedTextContains");
            obj.Clear();
            obj["tag"] = "CardWithOneOf";
            obj["contents"] = MatchingCards(text);
        }
        else if (obj.ContainsKey("declareCard"))
        {
            if (obj["declareCard"] is not JsonObject spec) throw new InvalidDataException("Invalid declareCard");
            obj.Clear();
            obj["choose"] = Declaration(spec);
        }
    }

    JsonArray MatchingCards(string text)
    {
        if (printed == null) throw new InvalidDataException("printedTextContains requires a card catalog");
        if (matches.TryGetValue(text, out var cached)) return cached.DeepClone().AsArray();
        var codes = new SortedSet<string>(StringComparer.Ordinal);
        bool Has(string? value) => value?.Contains(text, StringComparison.OrdinalIgnoreCase) == true;
        string[] fields = ["text", "real_text", "back_text", "real_back_text"];
        foreach (var (code, face) in printed)
            if (face.TryGetProperty("code", out var key) && key.GetString() == code &&
                fields.Any(k => face.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String && Has(v.GetString())))
                codes.Add(code);
        if (cards != null)
            foreach (var card in cards.OfType<JsonObject>())
                if (card["front"] is JsonObject face && fields.Any(k =>
                    face[k] is JsonValue v && v.TryGetValue<string>(out var s) && Has(s)))
                    codes.Add(Required(card, "code"));
        var list = new JsonArray();
        foreach (var code in codes) list.Add(Tag("CardWithCardCode", code));
        matches[text] = list;
        return list.DeepClone().AsArray();
    }

    JsonObject Declaration(JsonObject spec)
    {
        string key = Required(spec, "key");
        if (spec["options"] is not JsonArray { Count: > 0 } choices)
            throw new InvalidDataException("declareCard requires options");
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var options = new JsonArray();
        foreach (var node in choices)
        {
            if (node is not JsonObject choice || choice.ContainsKey("steps") && choice["steps"] is not JsonArray)
                throw new InvalidDataException("Invalid declaration option");
            string code = Required(choice, "code");
            if (!seen.Add(code)) throw new InvalidDataException($"Duplicate declaration: {code}");
            var marker = Tag("MetaModifier", new JsonObject { ["pack"] = pack, ["declaration"] = key, ["code"] = code });
            var check = Tag("InvestigatorMatches", new JsonArray(Tag("InvestigatorWithId", "$iid"),
                Tag("InvestigatorWithoutModifier", marker.DeepClone())));
            var steps = new JsonArray(
                new JsonObject { ["windowModifier"] = new JsonObject {
                    ["window"] = Tag("EffectGameWindow"), ["target"] = Tag("InvestigatorTarget", "$iid"),
                    ["modifiers"] = new JsonArray(marker) } },
                new JsonObject { ["let"] = "declaredCardCode", ["be"] = code });
            if (choice["steps"] is JsonArray effects)
                foreach (var effect in effects) steps.Add(effect?.DeepClone());
            options.Add(new JsonObject { ["label"] = Required(choice, "label"), ["steps"] = steps,
                ["criteria"] = new JsonObject { ["kind"] = "investigator", ["matcher"] = check } });
        }
        return new JsonObject { ["options"] = options };
    }

    static void Restrict(JsonObject ability, JsonObject requirement, bool once = true)
    {
        ability["criteria"] = ability["criteria"] is { } extra
            ? Tag("Criteria", new JsonArray(requirement, extra.DeepClone())) : requirement;
        if (once) ability["limit"] ??= Tag("PlayerLimit", new JsonArray(Tag("PerRound"), 1));
    }

    static JsonObject Here() => Tag("LocationWithAsset", Tag("AssetWithId", "$id"));

    static JsonObject Adjacent(JsonNode? filter = null)
    {
        var checks = new JsonArray(Tag("RevealedLocation"), Tag("ConnectedFrom", new JsonArray("NotForMovement", Here())));
        if (filter != null) checks.Add(filter.DeepClone());
        return Tag("LocationMatchAll", checks);
    }

    static JsonObject ChooseLocation(JsonObject matcher, params JsonNode?[] steps) => new() {
        ["chooseFrom"] = new JsonObject {
            ["query"] = new JsonObject { ["kind"] = "location", ["matcher"] = matcher },
            ["steps"] = new JsonArray(steps) } };

    static JsonObject AtLocation(JsonObject step) => new() {
        ["when"] = new JsonObject { ["eq"] = new JsonArray(
            new JsonObject { ["field"] = "tag", ["of"] = "$placement" }, "AtLocation") },
        ["then"] = new JsonArray(step) };

    static void Servitor(JsonObject ability)
    {
        var action = Required(ability, "servitorAction");
        ability.Remove("servitorAction");
        if (action is not ("Move" or "Investigate" or "Fight" or "Evade"))
            throw new InvalidDataException("Invalid servitorAction");
        ability["type"] = new JsonObject { ["tag"] = "ServitorAbility", ["action"] = action };
        var criteria = Tag("ControlsThis");
        if (action == "Move" && !ability.ContainsKey("steps"))
        {
            var destinations = Adjacent();
            criteria = Tag("Criteria", new JsonArray(criteria, Tag("LocationExists", destinations.DeepClone())));
            ability["steps"] = new JsonArray(ChooseLocation(destinations, Push("PlaceAsset", "$id", Tag("AtLocation", "$chosen"))));
        }
        if (action == "Investigate" && !ability.ContainsKey("steps"))
        {
            var at = Tag("LocationMatchAll", new JsonArray(Tag("InvestigatableLocation"), Here()));
            criteria = Tag("Criteria", new JsonArray(criteria, Tag("LocationExists", at.DeepClone())));
            ability["steps"] = new JsonArray(new JsonObject {
                ["query"] = new JsonObject { ["kind"] = "location", ["matcher"] = at },
                ["mode"] = "first", ["bind"] = "servitorLocation" },
                new JsonObject { ["investigate"] = new JsonObject { ["location"] = "$servitorLocation" } });
        }
        if (ability["steps"] is not JsonArray { Count: > 0 })
            throw new InvalidDataException("servitorAction requires steps");
        Restrict(ability, criteria);
    }

    static void Vehicle(JsonObject ability)
    {
        ability["type"] = new JsonObject { ["tag"] = "FastAbility'", ["cost"] = Tag("Free"), ["actions"] = new JsonArray() };
        var onBoard = Tag("AssetExists", Tag("AssetMatches", new JsonArray(Tag("AssetWithId", "$id"),
            Tag("NotAsset", Tag("AssetInPlayAreaOf", Tag("Anyone"))))));
        Restrict(ability, Tag("Criteria", new JsonArray(onBoard,
            Tag("AnyCriterion", new JsonArray(Tag("CanEnterThisVehicle"), Tag("CanLeaveThisVehicle"))))));
        var toggle = new JsonObject {
            ["if"] = Tag("CanEnterThisVehicle"),
            ["then"] = new JsonArray(Push("PlaceInvestigator", "$iid", Tag("InVehicle", "$id"))),
            ["else"] = new JsonArray(new JsonObject { ["when"] = Tag("CanLeaveThisVehicle"),
                ["then"] = new JsonArray(Push("PlaceInvestigator", "$iid", Tag("AtLocation", "$location"))) }) };
        ability["steps"] = new JsonArray(AtLocation(toggle));
    }

    // Mirror Helpers.Vehicle.moveVehicle for an occupied asset. The engine uses
    // a nil movement ID because carried investigators have no Movement entity.
    static JsonObject Passengers(bool before)
    {
        JsonObject Window(string name, params JsonNode?[] args) => new() {
            ["windowTiming"] = before ? "When" : "After", ["windowType"] = Tag(name, new JsonArray(args)),
            ["windowBatchId"] = null, ["windowConditionTick"] = null };
        JsonObject Check(bool enemies)
        {
            var windows = new JsonArray(before ? Window("Leaving", "$passenger", "$location")
                : Window("Entering", "$passenger", "$chosen"));
            if (enemies) windows.Add(Window("EnteringLocationWithEnemy", "$passenger", "$chosen"));
            windows.Add(Window("Moves", "$passenger", Tag("AssetSource", "$id"), "$location", "$chosen", Guid.Empty.ToString()));
            return new JsonObject { ["push"] = Tag("CheckWindows", windows) };
        }
        var check = before ? Check(false) : new JsonObject {
            ["if"] = new JsonObject { ["kind"] = "enemy", ["matcher"] = Tag("EnemyAt", Tag("LocationWithId", "$chosen")) },
            ["then"] = new JsonArray(Check(true)), ["else"] = new JsonArray(Check(false)) };
        return new JsonObject { ["forEach"] = new JsonObject {
            ["query"] = new JsonObject { ["kind"] = "investigator", ["matcher"] = Tag("InVehicleMatching", Tag("AssetWithId", "$id")) },
            ["bind"] = "passenger", ["steps"] = new JsonArray(check) } };
    }

    static void Drive(JsonObject ability, JsonObject spec)
    {
        var destinations = Adjacent(spec["matcher"]);
        Restrict(ability, Tag("Criteria", new JsonArray(Tag("InThisVehicle"),
            Tag("LocationExists", destinations.DeepClone()))), once: false);
        ability["steps"] = new JsonArray(AtLocation(ChooseLocation(destinations, Passengers(true),
            Push("PlaceAsset", "$id", Tag("AtLocation", "$chosen")), Passengers(false))));
    }
}
