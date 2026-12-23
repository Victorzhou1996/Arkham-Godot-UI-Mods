using System.Text.Json;
using System.Text.Json.Nodes;

namespace ArkhamUI;

// Load-time rules only. No user preferences, current language or other packs in the input.
// Compiled card codes and modifiers are part of the existing rules fingerprint.
internal static class ModRulesV1
{
    internal static IReadOnlySet<string> Features(JsonElement core) =>
        core.TryGetProperty("modFeatures", out var a) && a.ValueKind == JsonValueKind.Array
            ? a.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String)
                .Select(x => x.GetString()!).ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>();

    internal static JsonArray Printings(string file)
    {
        if (!File.Exists(file)) throw new InvalidDataException("BuildQL 找不到工坊卡表 " + file);
        using var input = File.OpenRead(file);
        return JsonNode.Parse(input)?["data"]?["all_card"] as JsonArray
            ?? throw new InvalidDataException("BuildQL 缺少 data.all_card 卡表");
    }

    const string Query = "buildql_query", Codes = "buildql_codes", Customized = "buildql_customized", ByTaboo = "buildql_taboo";
    static string? Text(JsonNode? v) => v is JsonValue s && s.TryGetValue<string>(out var t) ? t : null;
    static bool HasQuery(JsonObject face) => face["deck_options"] is JsonArray rows &&
        rows.OfType<JsonObject>().Any(row => row.ContainsKey(Query));

    // A weakness has three consumers: printed front, deck catalog and in-game CardDef.
    // Only explicit weakness metadata should turn encounter enemies/treacheries into player cards.
    static string? Weakness(JsonNode? node) => Text(node) switch
    {
        "Weakness" or "weakness" => "weakness",
        "BasicWeakness" or "basicweakness" => "basicweakness",
        _ => null
    };

    static bool HasWeakness(JsonObject card) =>
        Text(card["kind"]) == "json" && Text(card["type"]) is "asset" or "event" or "skill" or "treachery" or "enemy"
        && (card["def"] is JsonObject def && Weakness(def["cardSubType"]) != null
            || card["catalog"] is JsonObject catalog && Weakness(catalog["subtype_code"]) != null
            || card["front"] is JsonObject front && Weakness(front["subtype_code"]) != null);

    static void PrepareWeakness(JsonObject card, string code)
    {
        if (card["def"] == null) card["def"] = new JsonObject();
        if (card["def"] is not JsonObject def) throw new InvalidDataException($"{code}.def 需要对象");
        string? subtype = null;
        foreach (var face in new[] { "def", "catalog", "front", "build" })
        {
            string key = face == "def" ? "cardSubType" : "subtype_code";
            if (card[face] is not JsonObject data || data[key] == null || Text(data[key]) == "") continue;
            string? value = Weakness(data[key]);
            if (value == null || subtype != null && subtype != value)
                throw new InvalidDataException($"{code}.{face}.{key} 与弱点声明冲突，请统一 cardSubType 和 subtype_code");
            subtype = value;
        }
        def["cardSubType"] = subtype == "weakness" ? "Weakness" : "BasicWeakness";
        foreach (var face in new[] { "front", "catalog", "build" })
            if (card[face] is JsonObject data && (face != "build" || data.ContainsKey("subtype_code")))
                data["subtype_code"] = subtype;
        if (Text(card["type"]) is "treachery" or "enemy")
        {
            string type = Text(card["type"]) == "treachery" ? "TreacheryType" : "EnemyType";
            string player = "Player" + type;
            if (def["cardType"] != null && Text(def["cardType"]) != type && Text(def["cardType"]) != player)
                throw new InvalidDataException($"{code}.def.cardType 与弱点类型不一致，请使用 {player}");
            def["cardType"] = player;
        }
    }

    // Reserved fields on nested option_select rows must never reach only one of the validators.
    static void CheckFields(JsonNode? value, string path, int queryDepth)
    {
        if (value is JsonArray rows)
        {
            for (int i = 0; i < rows.Count; i++) CheckFields(rows[i], $"{path}[{i}]", queryDepth - 1);
        }
        if (value is not JsonObject obj) return;
        foreach (var (key, child) in obj)
        {
            if (key is Codes or Customized) throw new InvalidDataException($"{path} 不能手填内部字段 {key}");
            if (key == LevelPerXp && queryDepth != 0)
                throw new InvalidDataException($"{path} 不支持 {LevelPerXp}，请在 deck_options 的第一层条目使用");
            if (key.StartsWith("buildql", StringComparison.OrdinalIgnoreCase) && (key != Query || queryDepth != 0))
                throw new InvalidDataException($"{path} 不支持 {key}，请在 deck_options 的第一层条目使用 {Query}");
            if (child is JsonObject or JsonArray) CheckFields(child, $"{path}.{key}", -1);
        }
    }

    // A null pool is a preflight check (Install.Inspect). Validate syntax and lower hooks
    // on a private copy so the normal AHJ1 ownership and slot checks see their final shape.
    internal static JsonObject Prepare(JsonObject manifest, IReadOnlySet<string> features, Lazy<JsonArray>? pool)
    {
        void Require(string feature, string path)
        {
            if (feature is not ("buildql-v1" or "hooks-v1" or "hooks-v2" or "hooks-v3" or "hooks-v4" or "hooks-v5") || !features.Contains(feature))
                throw new InvalidDataException($"{path} 需要 {feature}，请使用支持此功能的开发版客户端和规则核心");
            if (manifest["api"] is not JsonValue v || !v.TryGetValue<int>(out int api) || api != 2)
                throw new InvalidDataException($"{path} 使用 {feature} 需要在 manifest.json 中设置 api=2");
        }
        if (manifest.TryGetPropertyValue("requiresFeatures", out var requirements))
        {
            if (requirements is not JsonArray list) throw new InvalidDataException("requiresFeatures 需要字符串数组");
            foreach (var entry in list)
                Require(Text(entry) ?? throw new InvalidDataException("requiresFeatures 需要字符串数组"), "manifest");
        }
        if (manifest["cards"] is not JsonArray cards) return manifest;
        if (pool == null && cards.OfType<JsonObject>().Any(c =>
            HasWeakness(c) ||
            c["meta"] is JsonObject meta && (meta.ContainsKey("_hooks") || meta.ContainsKey("extraDeck")) ||
            c["front"] is JsonObject f && HasQuery(f) || c["catalog"] is JsonObject cat && HasQuery(cat)))
        {
            manifest = manifest.DeepClone().AsObject();
            cards = manifest["cards"]!.AsArray();
        }
        int queryCount = 0;
        // Normalize all siblings before a BuildQL query can initialize the lazy card pool.
        foreach (var card in cards.OfType<JsonObject>().Where(HasWeakness))
            PrepareWeakness(card, Text(card["code"]) ?? "?");
        // The text of a filled upgrade box counts for packs written against hooks-v5; older packs keep the pool they had.
        bool countsBoxes = manifest["requiresFeatures"] is JsonArray asked && asked.Any(f => Text(f) == "hooks-v5");
        // So does the wording a taboo list gives a card, under that list only: the card data keeps such a version as a row of
        // its own, which older packs match as if it were always in force.
        var printed = new Lazy<Dictionary<string, JsonObject>>(() => pool!.Value.OfType<JsonObject>()
            .Where(c => TabooList(c) == null && Text(c["code"]) is { Length: > 0 })
            .GroupBy(c => Text(c["code"])!).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal));
        var altered = new Lazy<(int List, JsonObject Card)[]>(() => [.. pool!.Value.OfType<JsonObject>()
            .Where(c => TabooList(c) != null && Text(c["code"]) is { } id && printed.Value.ContainsKey(id))
            .Select(c =>
            {
                var card = printed.Value[Text(c["code"])!].DeepClone().AsObject();
                foreach (var (key, value) in c) if (value != null) card[key] = value.DeepClone();
                return (TabooList(c)!.Value, card);
            })]);
        var matches = new Dictionary<string, (JsonArray Codes, JsonObject Boxes, JsonObject Lists)>(StringComparer.Ordinal);
        var own = new Lazy<JsonObject[]>(() => cards.OfType<JsonObject>()
            .Where(c => c["front"] is JsonObject && c["catalog"] is JsonObject)
            .Select(c => JsonNode.Parse(ModLoader.BuildEntry((string)c["code"]!, c["front"]!.AsObject(), c))!.AsObject())
            .ToArray());
        foreach (var card in cards.OfType<JsonObject>())
        {
            string code = Text(card["code"]) ?? "?";
            if (card.ContainsKey("_hooks"))
                throw new InvalidDataException($"{code} 请将 _hooks 写入 meta");
            if (card["meta"] is JsonObject meta && meta.TryGetPropertyValue("_hooks", out var hooks))
            {
                Require("hooks-v1", code + ".meta._hooks");
                if (Text(card["kind"]) != "json" || hooks is not JsonArray { Count: > 0 and <= 64 } entries)
                    throw new InvalidDataException($"{code} 的 meta._hooks 需要 kind=json 和 1 至 64 个条目");
                if (!meta.ContainsKey("_modifiers")) meta["_modifiers"] = new JsonArray();
                if (meta["_modifiers"] is not JsonArray mods)
                    throw new InvalidDataException($"{code}.meta._modifiers 需要数组");
                for (int i = 0; i < entries.Count; i++)
                    mods.Add(Hook(entries[i], $"{code}.meta._hooks[{i}]", Require));
                meta.Remove("_hooks");
            }
            if (card["meta"] is JsonObject v4)
            {
                if (UsesV4(v4) is { } word) Require("hooks-v4", $"{code}.meta {word}");
                if (UsesV5(v4) is { } later) Require("hooks-v5", $"{code}.meta {later}");
                if (v4.TryGetPropertyValue(Concentration, out var concentration))
                    CheckConcentration(card, concentration, $"{code}.meta.{Concentration}");
            }
            var front = card["front"] as JsonObject;
            var catalog = card["catalog"] as JsonObject;
            if (card.ContainsKey("extraDeck") || card.ContainsKey("extra_deck_config"))
                throw new InvalidDataException($"{code} 请将额外牌库写入 meta.extraDeck");
            foreach (string face in new[] { "front", "catalog", "build" })
            {
                if (card[face] is not JsonObject data) continue;
                if (data.ContainsKey("extra_deck_config") || data.ContainsKey("extraDeck"))
                    throw new InvalidDataException($"{code}.{face} 不能手填额外牌库，请使用 meta.extraDeck");
                CheckFields(data["deck_options"], $"{code}.{face}.deck_options", face == "build" ? -1 : 1);
                CheckFields(data["side_deck_options"], $"{code}.{face}.side_deck_options", -1);
                if (CheckUncounted(data["deck_requirements"], $"{code}.{face}.deck_requirements"))
                    Require("hooks-v4", $"{code}.{face}.deck_requirements.{Uncounted}");
                if (CheckLevelPerXp(data["deck_options"], $"{code}.{face}.deck_options"))
                    Require("hooks-v4", $"{code}.{face}.deck_options.{LevelPerXp}");
            }
            if (card["meta"] is JsonObject rules && rules.TryGetPropertyValue("extraDeck", out var extra))
            {
                string path = code + ".meta.extraDeck";
                Require("hooks-v3", path);
                if (Text(card["kind"]) != "json" || Text(card["type"]) != "investigator" ||
                    front == null || catalog == null)
                    throw new InvalidDataException($"{path} 需要 JSON 调查员、front 和 catalog");
                foreach (var face in new[] { front, catalog, card["build"] as JsonObject })
                    if (face != null && (face.ContainsKey("side_deck_options") || face.ContainsKey("side_deck_requirements")))
                        throw new InvalidDataException($"{path} 不能与 side_deck_options 或 side_deck_requirements 混用");
                CheckExtraDeck(extra, path);
                front["extra_deck_config"] = extra!.DeepClone();
                catalog["extra_deck_config"] = extra.DeepClone();
            }
            if (!(front != null && HasQuery(front) || catalog != null && HasQuery(catalog))) continue;
            Require("buildql-v1", code + ".deck_options");
            if (Text(card["kind"]) != "json" || Text(card["type"]) != "investigator" ||
                front == null || catalog == null || card["build"] is JsonObject b && b.ContainsKey("deck_options"))
                throw new InvalidDataException($"{code} 的 BuildQL 需要 JSON 调查员、front 和 catalog，不能用 build 覆盖 deck_options");
            if (front.ContainsKey("deck_options") && catalog.ContainsKey("deck_options") &&
                !JsonNode.DeepEquals(front["deck_options"], catalog["deck_options"]))
                throw new InvalidDataException($"{code} 的 front 与 catalog 的 deck_options 不一致");
            var resolved = (front["deck_options"] ?? catalog["deck_options"])!.DeepClone().AsArray();
            for (int i = 0; i < resolved.Count; i++)
            {
                string at = $"{code}.deck_options[{i}].{Query}";
                if (resolved[i] is not JsonObject row) throw new InvalidDataException($"{at} 所在的条目需要对象");
                if (!row.Remove(Query, out var raw)) continue;
                if (++queryCount > 64) throw new InvalidDataException($"{at} 每包最多 64 条查询");
                string q = Text(raw) ?? throw new InvalidDataException($"{at} 需要字符串");
                if (!matches.TryGetValue(q, out var hit))
                {
                    if (matches.Count >= 32) throw new InvalidDataException($"{at} 每包最多 32 个不同查询");
                    Func<JsonObject, bool> predicate;
                    try { predicate = ModBuildQuery.Compile(q); }
                    catch (InvalidDataException e) { throw new InvalidDataException($"{at} {e.Message}", e); }
                    hit = (new JsonArray(), new JsonObject(), new JsonObject());
                    if (pool != null)
                    {
                        var hits = new SortedSet<string>(StringComparer.Ordinal);
                        // true, false, or the upgrade boxes that make it match
                        JsonNode Answer(JsonObject c) => predicate(c) ? JsonValue.Create(true)
                            : ModBuildQuery.CustomizedMatches(predicate, c) is { Length: > 0 } b ? new JsonArray([.. b.Select(i => (JsonNode)i)])
                            : JsonValue.Create(false);
                        if (countsBoxes)
                            foreach (var (list, c) in altered.Value)
                            {
                                string id = Text(c["code"])!;
                                var now = Answer(c);
                                if (JsonNode.DeepEquals(now, Answer(printed.Value[id]))) continue;
                                if (hit.Lists[list.ToString()] is not JsonObject changes) hit.Lists[list.ToString()] = changes = new JsonObject();
                                changes[id] = now;
                            }
                        foreach (var c in pool.Value.OfType<JsonObject>().Concat(own.Value))
                        {
                            if (Text(c["code"]) is not { Length: > 0 } id || countsBoxes && TabooList(c) != null) continue;
                            if (predicate(c)) hits.Add(id);
                            else if (countsBoxes && ModBuildQuery.CustomizedMatches(predicate, c) is { Length: > 0 } boxes)
                                hit.Boxes[id] = new JsonArray([.. boxes.Select(b => (JsonNode)b)]);
                        }
                        foreach (var id in hits) hit.Codes.Add(id);
                    }
                    matches.Add(q, hit);
                }
                row[Codes] = hit.Codes.DeepClone();
                if (hit.Boxes.Count > 0) row[Customized] = hit.Boxes.DeepClone();
                if (hit.Lists.Count > 0) row[ByTaboo] = hit.Lists.DeepClone();
            }
            front["deck_options"] = resolved;
            catalog["deck_options"] = resolved.DeepClone();
        }
        return manifest;
    }

    static int? TabooList(JsonObject card) => card["taboo_set_id"] is JsonValue v && v.TryGetValue<int>(out int n) ? n : null;

    const string LevelPerXp = "levelPerXp", Concentration = "concentration", Uncounted = "uncounted", MayResolve = "advantageMayResolve", NoBasicWeakness = "noBasicWeakness";

    // hooks-v4 words. A core without them drops an unknown modifier or matcher silently, so a pack
    // that uses one is refused there instead of being loaded with half of its rules.
    static readonly HashSet<string> V4Words = new(StringComparer.Ordinal)
    {
        "SkillTestAdvantage", "SkillTestDisadvantage", "SkillTestHasAdvantage", "SkillTestHasDisadvantage",
        "ConcentrationLimit", "ConcentrationNoDoubleNegative", "SkipConcentrationTest", "ConcentrationTest", "ConcentrationCard",
        "CardsEnterDeck", "ShufflesDiscardIntoDeck", "AddsChaosTokens", "ShuffleDiscardOnlyAbove", "SkillValueNotReducedBelow",
        "CardSkillModifiersApplyToSkill"
    };

    static readonly HashSet<(string?, string)> V4Reads = new()
    {
        ("event", "EventOwner"), ("event", "EventController"), ("event", "EventCard"), ("card", "liveIcons"),
        ("card", "fight"), ("card", "evade"), ("card", "health"), ("chaosToken", "tokenValue"),
        ("treachery", "TreacheryCardsUnderneath"), ("treachery", "TreacheryOwner"), ("treachery", "TreacheryCard")
    };

    // {"get":"token:X"} was there for assets only; the others came with hooks-v4.
    static bool IsV4Read(string? kind, string get) => V4Reads.Contains((kind, get)) ||
        (kind is "enemy" or "event" or "investigator" or "location" or "treachery") && get.StartsWith("token:", StringComparison.Ordinal);

    static string? UsesV4(JsonNode? node)
    {
        switch (node)
        {
            case JsonArray items:
                foreach (var item in items)
                    if (UsesV4(item) is { } a) return a;
                return null;
            case JsonObject obj:
                if (Text(obj["tag"]) is { } tag && V4Words.Contains(tag)) return tag;
                if (Text(obj["tag"]) == "ScenarioModifierValue" && obj["contents"] is JsonArray { Count: 2 } sm && Text(sm[0]) == MayResolve) return MayResolve;
                if (Text(obj["get"]) is { } get && IsV4Read(Text(obj["kind"]), get)) return get;
                if (obj.Count == 1 && Text(obj["skillTest"]) == "sourceCard") return "sourceCard";
                foreach (var read in new[] { "completedScenarios", "encounterDeck" })
                    if (obj.Count == 1 && obj[read] is JsonValue v && v.TryGetValue<bool>(out _)) return read;
                if (obj["eachLet"] is JsonArray && obj.ContainsKey("each")) return "eachLet";
                foreach (var (key, child) in obj)
                {
                    if (key == Concentration && child is JsonObject c && c.ContainsKey("test")) return Concentration;
                    if (child is JsonObject or JsonArray && UsesV4(child) is { } b) return b;
                }
                return null;
            default: return null;
        }
    }

    // hooks-v5 words, refused by an older core for the same reason. The unit modifier may stand as a bare string.
    static readonly HashSet<string> V5Words = new(StringComparer.Ordinal)
        { "RemoveFromGameInsteadOfExile", "HealthNotReducedBelow", "SanityNotReducedBelow", "CardIsRemovedFromGame" };
    static readonly HashSet<string> V5Keys = new(StringComparer.Ordinal) {
        "cancelInvestigatorDefeat", "changeSpawnLocation", "_interlude", "later", "again", "buildDeck", "namedDeck", "giveCards",
        "gainXp", "spendXp", "remember", "remembered"
    };

    static string? UsesV5(JsonObject meta)
    {
        string? In(JsonNode? node) => node switch
        {
            JsonArray items => items.Select(In).FirstOrDefault(w => w != null),
            JsonObject obj => Text(obj["get"]) == "availableXp" ? "availableXp"
                : obj["draw"] is JsonObject draw && draw.ContainsKey("from") ? "draw.from"
                : obj["chooseFrom"] is JsonObject choose && (choose.ContainsKey("show") || choose.ContainsKey("amount")) ? "chooseFrom.show / amount"
                : obj.Select(p => V5Keys.Contains(p.Key) ? p.Key : In(p.Value)).FirstOrDefault(w => w != null),
            _ => Text(node) is { } word && V5Words.Contains(word) ? word : null
        };
        return meta.ContainsKey(NoBasicWeakness) ? NoBasicWeakness : In(meta);
    }

    static bool CheckUncounted(JsonNode? node, string path)
    {
        if (node is not JsonObject req || !req.TryGetPropertyValue(Uncounted, out var rule)) return false;
        if (rule is not JsonObject o || o.Count == 0 || o.Any(p => p.Key is not ("trait" or "code") ||
            p.Value is not JsonArray { Count: >= 1 and <= 32 } list || list.Any(x => Text(x) is not { Length: > 0 })))
            throw new InvalidDataException($"{path}.{Uncounted} 需要 trait 或 code，每项写 1 至 32 个字符串");
        return true;
    }

    static void CheckConcentration(JsonObject card, JsonNode? node, string path)
    {
        if (Text(card["kind"]) != "json" || Text(card["type"]) is not ("asset" or "event"))
            throw new InvalidDataException($"{path} 需要 kind=json 的支援或事件");
        if (node is not JsonObject config || config.Any(p => p.Key != "test") ||
            config["test"] is not JsonArray { Count: 1 or 2 } tests ||
            tests.Any(t => Text(t) is not ("health" or "sanity")) || tests.Select(Text).Distinct().Count() != tests.Count)
            throw new InvalidDataException($"{path} 需要 {{\"test\": [\"health\"]}}，可写 health、sanity 或两者");
    }

    static bool CheckLevelPerXp(JsonNode? options, string path)
    {
        bool found = false;
        if (options is not JsonArray rows) return false;
        for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i] is not JsonObject row || !row.TryGetPropertyValue(LevelPerXp, out var raw)) continue;
            found = true;
            if (raw is not JsonValue v || !v.TryGetValue<int>(out int n) || n is < 1 or > 50)
                throw new InvalidDataException($"{path}[{i}].{LevelPerXp} 需要 1 到 50 的整数");
            if (row["level"] is not JsonObject level || level["max"] is not JsonValue top || !top.TryGetValue<int>(out _) || row.ContainsKey("base_level"))
                throw new InvalidDataException($"{path}[{i}].{LevelPerXp} 需要同一条目写有 level.max，且不能用 base_level");
        }
        return found;
    }

    static void CheckExtraDeck(JsonNode? node, string path)
    {
        if (node is not JsonObject config) throw new InvalidDataException($"{path} 需要对象");
        foreach (var (key, _) in config)
            if (key is not ("size" or "type" or "trait" or "discount"))
                throw new InvalidDataException($"{path} 不支持 {key}");
        void Number(string key, int min, int max)
        {
            if (config[key] is not JsonValue value || !value.TryGetValue<int>(out int n) || n < min || n > max)
                throw new InvalidDataException($"{path}.{key} 需要 {min} 到 {max} 的整数");
        }
        Number("size", 1, 50);
        if (config.ContainsKey("discount")) Number("discount", 0, 20);
        if (config.ContainsKey("type") && Text(config["type"]) is not ("event" or "asset" or "skill"))
            throw new InvalidDataException($"{path}.type 需要 event、asset 或 skill");
        if (config.ContainsKey("trait") && (Text(config["trait"]) is not { Length: > 0 and <= 80 } trait ||
            !char.IsAsciiLetter(trait[0]) || trait.Trim() != trait ||
            trait.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not (' ' or '-' or '\''))))
            throw new InvalidDataException($"{path}.trait 需要单个英文特性名（不带句点）");
    }

    // Nullary Keyword constructors only. Parameterized keywords still use the full
    // tagged form through _modifiers. Peril and Surge were available in v1.
    static bool KeywordName(string name) => name is
        "Alert" or "Relentless" or "Aloof" or "Doomed" or "Elusive" or "Fast" or
        "Hidden" or "Hunter" or "Massive" or "Myriad" or "Peril" or "Retaliate" or
        "Surge" or "Exceptional" or "Permanent" or "Veiled" or "Customizable" or
        "Advanced" or "Replacement" or "Partner" or "Starting" or "Predator";

    static JsonObject Hook(JsonNode? node, string path, Action<string, string> require)
    {
        InvalidDataException Bad(string reason) => new($"{path} {reason}");
        if (node is not JsonObject h) throw Bad("需要对象");
        string name = Text(h["hook"]) ?? throw Bad("缺少 hook 名称");
        string kind = Text(h["kind"]) ?? throw Bad("缺少 kind");
        JsonNode Matcher(string key)
        {
            if (h[key] is not JsonObject obj || string.IsNullOrWhiteSpace(Text(obj["tag"])))
                throw Bad($"{key} 需要带 tag 的匹配器");
            return obj.DeepClone();
        }
        var mods = new JsonArray();
        var spec = new JsonObject { ["kind"] = kind, ["matcher"] = Matcher("matcher"), ["modifiers"] = mods };
        var allowed = new HashSet<string> { "hook", "kind", "matcher" };
        if (h.TryGetPropertyValue("requires", out var requires) &&
            (requires is not JsonArray pairs || pairs.Any(pair => pair is not JsonArray { Count: 2 })))
            throw Bad("requires 需要由二元数组组成的列表");
        if (h.TryGetPropertyValue("let", out var let) &&
            (let is not JsonArray bindings || bindings.Any(b => b is not JsonObject item ||
                string.IsNullOrWhiteSpace(Text(item["name"])) || !item.ContainsKey("be"))))
            throw Bad("let 需要带 name 和 be 的对象列表");
        if (h.TryGetPropertyValue("each", out var each) && each is not JsonObject)
            throw Bad("each 需要查询对象");
        if (h.TryGetPropertyValue("eachBind", out var bind) && (each == null || string.IsNullOrWhiteSpace(Text(bind))))
            throw Bad("eachBind 需要变量名和 each 查询");
        if (h.TryGetPropertyValue("if", out var condition) && condition is not (JsonObject or JsonArray))
            throw Bad("if 需要条件对象或条件列表");
        foreach (string key in new[] { "if", "each", "eachBind", "let", "requires", "wasmCall" })
            if (h.TryGetPropertyValue(key, out var raw))
            {
                allowed.Add(key);
                spec[key] = raw?.DeepClone();
            }
        void Add(string tag, JsonNode? value = null)
        {
            var mod = new JsonObject { ["tag"] = tag };
            if (value != null) mod["contents"] = value;
            mods.Add(mod);
        }
        void Flag(string key, string tag)
        {
            allowed.Add(key);
            if (!h.TryGetPropertyValue(key, out var raw)) return;
            if (raw is not JsonValue v || !v.TryGetValue<bool>(out bool on)) throw Bad($"{key} 需要布尔值");
            if (on) Add(tag);
        }
        int Amount(string key)
        {
            allowed.Add(key);
            if (!h.TryGetPropertyValue(key, out var raw)) return 0;
            if (raw is not JsonValue v || !v.TryGetValue<int>(out int n) || n is < -1000 or > 1000)
                throw Bad($"{key} 需要 -1000 到 1000 的整数");
            return n;
        }
        string Slot(string key) => Text(h[key]) switch
        {
            "HandSlot" or "BodySlot" or "AllySlot" or "AccessorySlot" or "ArcaneSlot" or "TarotSlot" or "HeadSlot"
                => Text(h[key])!,
            _ => throw Bad($"{key} 不是合法槽位")
        };
        switch (name)
        {
            case "onResolvePlayerCard":
            case "onEncounterTest":
                require("hooks-v3", path);
                if (kind != "investigator") throw Bad($"{name} 需要 investigator");
                if (name == "onResolvePlayerCard") Flag("alone", "AsIfAloneForPlayerCards");
                else Flag("takeForOthers", "CanTakeEncounterTestForOthers");
                break;
            case "onFightTreachery":
                require("hooks-v3", path);
                if (kind != "treachery") throw Bad("onFightTreachery 需要 treachery");
                if (h.ContainsKey("difficulty") || !h.ContainsKey("wasmCall"))
                {
                    allowed.Add("difficulty");
                    if (h["difficulty"] is not JsonValue v || !v.TryGetValue<int>(out int d) || d is < 0 or > 100)
                        throw Bad("difficulty 需要 0 到 100 的整数");
                    Add("FightableEncounterTreachery", d);
                }
                break;
            case "onAssignDamage":
                if (kind != "investigator") throw Bad("onAssignDamage 需要 investigator");
                Flag("preventDamage", "CannotBeDamaged");
                Flag("preventHorror", "CannotTakeHorror");
                int damage = Amount("damage"), horror = Amount("horror");
                if (damage != 0) Add("DamageTaken", damage);
                if (horror != 0) Add("HorrorTaken", horror);
                break;
            case "onCalculateCost":
                if (kind != "investigator") throw Bad("onCalculateCost 需要 investigator");
                int delta = Amount("amount");
                if (delta != 0)
                {
                    allowed.Add("card");
                    var match = Matcher("card");
                    if (delta < 0) Add("ReduceCostOf", new JsonArray(match, -delta));
                    else Add("IncreaseCostOf", new JsonArray(
                        new JsonObject { ["tag"] = "BasicCardMatch", ["contents"] = match }, delta));
                }
                break;
            case "onWaiveCost":
                require("hooks-v2", path);
                if (kind != "asset") throw Bad("onWaiveCost 需要 asset，matcher 应选择发动能力的支援");
                if (h.ContainsKey("costs") || h.ContainsKey("scope") || h.ContainsKey("card") || !h.ContainsKey("wasmCall"))
                {
                    allowed.UnionWith(new[] { "scope", "costs", "card" });
                    string? scope = Text(h["scope"]);
                    if (scope is not ("base" or "additional" or "both"))
                        throw Bad("scope 需要 base、additional 或 both");
                    if (h["costs"] is not JsonArray { Count: 1 or 2 } costs)
                        throw Bad("costs 需要 1 至 2 个费用名称");
                    var parts = new SortedSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < costs.Count; i++)
                    {
                        string? part = Text(costs[i]);
                        if (part is not ("exhaustSelf" or "discardSelf"))
                            throw Bad($"costs[{i}] 需要 exhaustSelf 或 discardSelf");
                        if (!parts.Add(part)) throw Bad($"costs[{i}] 重复的费用 {part}");
                    }
                    var source = h.ContainsKey("card") ? Matcher("card") : new JsonObject { ["tag"] = "AnyCard" };
                    Add("WaiveAbilityCost", new JsonArray(source, scope, new JsonArray(parts.Select(s => (JsonNode)s).ToArray())));
                }
                break;
            case "onCheckSlot":
                if (kind != "investigator") throw Bad("onCheckSlot 需要 investigator");
                if (h.ContainsKey("from") || h.ContainsKey("to"))
                {
                    allowed.UnionWith(new[] { "from", "to", "card" });
                    var pair = new JsonArray(Slot("from"), Slot("to"));
                    if (h.ContainsKey("card")) pair.Add(Matcher("card"));
                    Add(pair.Count == 2 ? "SlotCanBe" : "SlotCanBeFor", pair);
                }
                break;
            case "onResolveTraits":
            case "onResolveKeywords":
                bool keywords = name == "onResolveKeywords";
                if (kind is not ("card" or "investigator" or "asset" or "enemy" or "location" or "treachery" or "event" or "skill"))
                    throw Bad($"不支持目标 {kind}");
                if (keywords && kind == "card")
                {
                    Flag("ignoreRevelation", "IgnoreRevelation");
                    Flag("noSurge", "NoSurge");
                }
                foreach (string field in new[] { "add", "remove" })
                {
                    allowed.Add(field);
                    if (!h.TryGetPropertyValue(field, out var raw)) continue;
                    if (raw is not JsonArray { Count: > 0 and <= 32 } names) throw Bad($"{field} 需要 1 至 32 个名称");
                    var seen = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var item in names)
                    {
                        string? text = Text(item);
                        if (string.IsNullOrWhiteSpace(text) || text.Length > 80 || !seen.Add(text))
                            throw Bad($"{field} 存在空白、过长或重复名称");
                        string op = field == "add" ? "Add" : "Remove";
                        if (keywords)
                        {
                            if (!KeywordName(text)) throw Bad($"{field} 不支持关键词 {text}，带参数的关键词请用 _modifiers");
                            if (text is not ("Peril" or "Surge")) require("hooks-v2", path + "." + field);
                            if (text == "Hidden" && kind != "card") throw Bad("Hidden 需要 kind=card");
                            Add(op + "Keyword", new JsonObject { ["tag"] = text });
                        }
                        else Add(op + "Trait", text);
                    }
                }
                break;
            default: throw Bad($"未知 hook {name}");
        }
        foreach (var (key, _) in h)
            if (!allowed.Contains(key)) throw Bad($"{name} 不支持 {key}");
        if (mods.Count == 0 && !spec.ContainsKey("wasmCall")) throw Bad($"{name} 缺少有效效果或 wasmCall");
        return spec;
    }
}
