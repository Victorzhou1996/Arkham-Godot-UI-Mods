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

    static bool HasFactionRef(JsonObject? face) =>
        face?["deck_options"] is JsonArray rows && rows.OfType<JsonObject>().Any(o => o.ContainsKey("faction_ref"));

    static void CheckFactionRefs(JsonObject card, string code, JsonObject? front, JsonObject? catalog)
    {
        if (Text(card["kind"]) != "json" || Text(card["type"]) != "investigator" ||
            front?["deck_options"] is not JsonArray options || !JsonNode.DeepEquals(options, catalog?["deck_options"]) ||
            card["build"] is JsonObject build && build.ContainsKey("deck_options"))
            throw new InvalidDataException($"{code} 使用 faction_ref 需要 JSON 调查员，front 和 catalog 的 deck_options 须一致，不能由 build 覆盖");

        // A reference is a separate grant with its own limits. Only selector rows store a choice.
        var selectors = new Dictionary<string, JsonObject>(StringComparer.Ordinal);
        foreach (var row in options.OfType<JsonObject>())
        {
            string? fallback = row.ContainsKey("faction_select") ? "faction_selected" :
                row.ContainsKey("option_select") ? "option_selected" :
                row.ContainsKey("deck_size_select") ? "deck_size_selected" : null;
            if (fallback == null) continue;
            string? key = row.ContainsKey("id") ? Text(row["id"]) : fallback;
            if (string.IsNullOrWhiteSpace(key) || key != key.Trim() || key.Length > 160 || !selectors.TryAdd(key, row))
                throw new InvalidDataException($"{code}.deck_options 选择键为空、过长或重复，请为 faction_ref 指定唯一的选择键");
        }
        for (int i = 0; i < options.Count; i++)
        {
            if (options[i] is not JsonObject row || !row.TryGetPropertyValue("faction_ref", out var raw)) continue;
            string at = $"{code}.deck_options[{i}].faction_ref";
            if (row.Any(kv => kv.Key is "faction" or "id" or "faction_select" or "option_select" or "deck_size_select"))
                throw new InvalidDataException($"{at} 不能与 faction、id 或其他选择项写在同一行");
            if (Text(raw) is not { Length: > 0 } id || !selectors.TryGetValue(id, out var target) ||
                target["faction_select"] is not JsonArray { Count: > 0 and <= 256 } offered ||
                target.ContainsKey("option_select") || target.ContainsKey("deck_size_select") ||
                offered.Any(v => string.IsNullOrWhiteSpace(Text(v))) ||
                offered.Select(Text).Distinct(StringComparer.Ordinal).Count() != offered.Count)
                throw new InvalidDataException($"{at} 应引用同一组牌表中有效的 faction_select，使用其 id 或默认键 faction_selected");
            if (row.TryGetPropertyValue("limit", out var n) &&
                (n is not JsonValue v || !v.TryGetValue<int>(out int amount) || amount is < 0 or > 500))
                throw new InvalidDataException($"{at} 所在行的 limit 需要 0 至 500 的整数");
        }
    }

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
            if (key == "faction_ref" && queryDepth != 0)
                throw new InvalidDataException($"{path} 请在 deck_options 第一层写 faction_ref");
            if (key == LevelPerXp && queryDepth != 0)
                throw new InvalidDataException($"{path} 不支持 {LevelPerXp}，请在 deck_options 的第一层条目使用");
            if (key.StartsWith("buildql", StringComparison.OrdinalIgnoreCase) && (key != Query || queryDepth != 0))
                throw new InvalidDataException($"{path} 不支持 {key}，请在 deck_options 的第一层条目使用 {Query}");
            if (child is JsonObject or JsonArray) CheckFields(child, $"{path}.{key}", -1);
        }
    }

    // Shorthand only. Lower it before hashing, preflight and registration, using
    // the same JSON actions that the core runs for handwritten packs.
    const string Options = "author-options-v1";
    static bool HasOptions(JsonObject meta) =>
        meta.ContainsKey("extraStartingHand") || meta.ContainsKey("extraAction") || meta.ContainsKey("ignoreForced");

    static void ExpandOptions(JsonObject card, JsonObject meta, string code)
    {
        InvalidDataException Bad(string field, string why) => new($"{code}.meta.{field} {why}");
        if (Text(card["kind"]) != "json" || Text(card["type"]) != "investigator")
            throw new InvalidDataException($"{code} 的 {Options} 选项只用于 JSON 调查员");
        JsonArray List(string key)
        {
            if (!meta.ContainsKey(key)) meta[key] = new JsonArray();
            return meta[key] as JsonArray ?? throw Bad(key, "需要数组");
        }
        static JsonObject Tag(string name, JsonNode? value = null)
        {
            var tag = new JsonObject { ["tag"] = name };
            if (value != null) tag["contents"] = value;
            return tag;
        }
        void Grant(JsonObject modifier) => List("_modifiers").Add(new JsonObject {
            ["kind"] = "investigator", ["matcher"] = Tag("InvestigatorWithId", "$id"),
            ["modifiers"] = new JsonArray(modifier)
        });
        if (meta.Remove("extraStartingHand", out var hand))
        {
            if (hand is not JsonArray { Count: > 0 and <= 30 } items)
                throw Bad("extraStartingHand", "需要 1 到 30 个不同卡号");
            var codes = new HashSet<string>(StringComparer.Ordinal);
            foreach (var node in items)
            {
                string? id = Text(node);
                if (id == null || !System.Text.RegularExpressions.Regex.IsMatch(id,
                    @"\A(?:[0-9][0-9A-Za-z-]*|:[a-zA-Z0-9_-]+:[a-zA-Z0-9_-]+)\z") || !codes.Add(id))
                    throw Bad("extraStartingHand", "需要不同的原始卡号，例如 01030 或 :tinv:002");
                var selection = new JsonObject { ["kind"] = "card", ["matcher"] =
                    Tag("ExtendedCardMatches", new JsonArray(
                        Tag("InDeckOf", Tag("InvestigatorWithId", "$iid")),
                        Tag("BasicCardMatch", Tag("CardWithCardCode", "c" + id)))) };
                List("_onSetup").Add(new JsonObject {
                    ["when"] = selection,
                    ["then"] = new JsonArray(
                        new JsonObject { ["query"] = selection.DeepClone(), ["mode"] = "first", ["bind"] = "openingCard" },
                        new JsonObject { ["push"] = Tag("AddToHand", new JsonArray("$iid", new JsonArray("$openingCard"))) })
                });
            }
        }
        if (meta.Remove("extraAction", out var extra))
        {
            var action = Text(extra);
            if (action is not ("Parley" or "Move" or "Fight" or "Evade" or "Investigate" or "Engage"
                or "Draw" or "Play" or "Resource" or "Explore" or "Resign" or "Activate"))
                throw Bad("extraAction", "需要一个行动名，例如 Parley");
            Grant(Tag("GiveAdditionalAction", new JsonObject {
                ["label"] = action, ["source"] = "$source", ["kind"] = Tag("ActionRestrictedAdditionalAction", action)
            }));
        }
        if (meta.Remove("ignoreForced", out var force))
        {
            if (force is not JsonArray { Count: > 0 } types)
                throw Bad("ignoreForced", "需要来源数组，例如 [\"location\"]");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var node in types)
            {
                string key = Text(node) ?? "";
                if (!seen.Add(key)) throw Bad("ignoreForced", "来源重复");
                var source = key switch {
                    "location" => Tag("AbilityOnLocation", Tag("Anywhere")),
                    "enemy" => Tag("AbilityOnEnemy", Tag("AnyEnemy")),
                    "treachery" => Tag("AbilityOnTreachery", Tag("AnyTreachery")),
                    _ => throw Bad("ignoreForced", "来源限 location、enemy、treachery")
                };
                Grant(Tag("CannotTriggerAbilityMatching",
                    Tag("AbilityMatches", new JsonArray(Tag("AbilityIsForcedAbility"), source))));
            }
        }
    }

    // A null pool is a preflight check (Install.Inspect). Validate syntax and lower hooks
    // on a private copy so the normal AHJ1 ownership and slot checks see their final shape.
    internal static JsonObject Prepare(JsonObject manifest, IReadOnlySet<string> features, Lazy<JsonArray>? pool)
    {
        void Require(string feature, string path)
        {
            if (feature == Options) feature = "hooks-v6";
            if (feature is not ("buildql-v1" or "hooks-v1" or "hooks-v2" or "hooks-v3" or "hooks-v4" or "hooks-v5" or "hooks-v6" or "hooks-v7" or "hooks-v8" or "hooks-v9" or "hooks-v10" or "hooks-v11" or "hooks-v12" or "hooks-v13" or "hooks-v14" or "hooks-v15" or "hooks-v16" or "hooks-v17" or "hooks-v18" or "hooks-v19" or "hooks-v20" or "hooks-v21" or "hooks-v22" or "hooks-v23" or "hooks-v24" or "hooks-v25" or "hooks-v26" or "hooks-v27" or "hooks-v28" or "hooks-v29" or "hooks-v30" or "hooks-v31" or "hooks-v32" or "hooks-v33" or "hooks-v34" or "hooks-v35" or "hooks-v36" or "hooks-v37" or "hooks-v38" or "hooks-v39" or "hooks-v40" or "hooks-v41" or "hooks-v42" or "hooks-v43" or "hooks-v44") || !features.Contains(feature))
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
        void CheckCampaigns(JsonArray scenes)
        {
            if (!scenes.OfType<JsonObject>().Any(s => s.ContainsKey("campaign"))) return;
            Require("hooks-v15", "scenarios.campaign");
            if (requirements is not JsonArray required || !required.Any(x => Text(x) == "hooks-v15"))
                throw new InvalidDataException("scenarios.campaign 请在 requiresFeatures 中声明 hooks-v15");
            var codes = new HashSet<string>(StringComparer.Ordinal);
            string prefix = ":" + Text(manifest["id"]) + ":";
            foreach (var item in scenes)
                if (item is not JsonObject sc || Text(sc["code"]) is not { Length: > 0 } id ||
                    id.EndsWith(":campaign", StringComparison.Ordinal) || !codes.Add(id))
                    throw new InvalidDataException("scenarios.campaign 剧本编号缺失、重复或占用战役编号");
            foreach (var sc in scenes.OfType<JsonObject>())
            {
                if (!sc.TryGetPropertyValue("campaign", out var value)) continue;
                string path = $"scenarios[{Text(sc["code"])}].campaign";
                InvalidDataException Error(string why) => new($"{path} {why}");
                if (value is not JsonObject spec ||
                    spec.Any(x => x.Key is not ("name" or "nameZh" or "chapters" or "routes" or "branches")) ||
                    string.IsNullOrWhiteSpace(Text(spec["name"])) ||
                    (spec.ContainsKey("nameZh") && string.IsNullOrWhiteSpace(Text(spec["nameZh"]))))
                    throw Error("战役名缺失或有未知字段");
                foreach (string level in new[] { "easy", "standard", "hard", "expert" })
                    if (sc["chaosBag"] is not JsonObject bags || bags[level] is not JsonArray { Count: > 0 } bag ||
                        bag.Any(x => string.IsNullOrWhiteSpace(Text(x))))
                        throw Error($"首章 chaosBag.{level} 需要非空标记列表");
                HashSet<string> Chapters(JsonObject node)
                {
                    var result = new HashSet<string>(StringComparer.Ordinal);
                    if (node["chapters"] is not JsonArray { Count: >= 2 and <= 64 } list || Text(list[0]) != Text(sc["code"]))
                        throw Error("chapters 须以当前剧本开头，包含 2 到 64 章");
                    foreach (var item in list)
                        if (Text(item) is not string id || !id.StartsWith(prefix, StringComparison.Ordinal) ||
                            id.Length == prefix.Length || !codes.Contains(id) || !result.Add(id))
                            throw Error("chapters 只能包含本包内已登记、不重复的剧本编号");
                    return result;
                }
                string[] Order(JsonObject node) => node["chapters"]!.AsArray().Select(x => x!.GetValue<string>()).ToArray();
                var chapters = Chapters(spec);
                var initial = new List<string[]> { Order(spec) };
                var keys = new HashSet<string>(StringComparer.Ordinal);
                if (spec.TryGetPropertyValue("routes", out var raw))
                {
                    if (raw is not JsonArray { Count: <= 16 } routes) throw Error("routes 最多 16 条");
                    foreach (var item in routes)
                    {
                        if (item is not JsonObject route || route.Count != 2 ||
                            Text(route["recorded"]) is not string key || string.IsNullOrWhiteSpace(key) ||
                            !keys.Add(key) || !Chapters(route).SetEquals(chapters))
                            throw Error("routes 需要唯一的 recorded 记录名，并对相同章节排序");
                        initial.Add(Order(route));
                    }
                }
                if (!spec.TryGetPropertyValue("branches", out var branchRows)) continue;
                Require("hooks-v17", path + ".branches");
                if (!required.Any(x => Text(x) == "hooks-v17")) throw Error("branches 请在 requiresFeatures 中声明 hooks-v17");
                if (branchRows is not JsonArray { Count: <= 128 } branches) throw Error("branches 最多 128 条");
                var parsed = new List<(string Key, int Index, string[] Route)>();
                foreach (var item in branches)
                {
                    if (item is not JsonObject branch || branch.Count != 3 ||
                        Text(branch["after"]) is not string after ||
                        Text(branch["recorded"]) is not string key || string.IsNullOrWhiteSpace(key) ||
                        !Chapters(branch).Contains(after))
                        throw Error("branches 需要 recorded、after 和包含触发章节的 chapters");
                    string[] route = Order(branch);
                    int index = Array.IndexOf(route, after);
                    if (keys.Contains("#branch:" + parsed.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)))
                        throw Error("routes 记录名与 branches 内部编号冲突");
                    if (parsed.Any(b => b.Index == index && b.Key == key &&
                        b.Route.Take(index + 1).SequenceEqual(route.Take(index + 1))))
                        throw Error("branches 同一路线前缀的记录名重复");
                    parsed.Add((key, index, route));
                }
                foreach (var b in parsed)
                {
                    bool Reachable(string[] route) => route.Take(b.Index + 1).SequenceEqual(b.Route.Take(b.Index + 1));
                    if (!initial.Any(Reachable) && !parsed.Any(prior => prior.Index < b.Index && Reachable(prior.Route)))
                        throw Error($"branches 在 {b.Route[b.Index]} 前的章节顺序无法到达");
                }
            }
        }
        void RequirePaidCosts(string path)
        {
            Require("hooks-v40", path);
            if (manifest["requiresFeatures"] is not JsonArray flags || !flags.Any(f => Text(f) == "hooks-v40"))
                throw new InvalidDataException($"{path} 请在 requiresFeatures 中声明 hooks-v40");
        }
        void Require41(string path)
        {
            Require("hooks-v41", path);
            if (requirements is not JsonArray flags || !flags.Any(x => Text(x) == "hooks-v41"))
                throw new InvalidDataException($"{path} 请在 requiresFeatures 中声明 hooks-v41");
        }
        void CountCriterion(JsonObject criterion, string path)
        {
            Require41(path);
            if (Text(criterion["tag"]) == "AtLeastInvestigatorsHere")
            {
                if (criterion.Count != 2 || criterion["contents"] is not JsonValue n ||
                    !n.TryGetValue<int>(out int minimum) || minimum < 1)
                    throw new InvalidDataException($"{path} AtLeastInvestigatorsHere 需要正整数人数，含打出者本人");
                JsonObject Tag(string tag, JsonNode? contents = null)
                {
                    var obj = new JsonObject { ["tag"] = tag };
                    if (contents != null) obj["contents"] = contents;
                    return obj;
                }
                criterion["tag"] = "InvestigatorCount";
                criterion["contents"] = new JsonArray(
                    Tag("GreaterThanOrEqualTo", Tag("Static", minimum)),
                    Tag("InvestigatorAt", Tag("LocationWithInvestigator", Tag("You"))));
            }
            if (criterion.Count != 2 || criterion["contents"] is not JsonArray { Count: 2 } pair ||
                pair[0] is not JsonObject value || pair[1] is not JsonObject who ||
                string.IsNullOrWhiteSpace(Text(who["tag"])))
                throw new InvalidDataException($"{path} InvestigatorCount 需要 [ValueMatcher, InvestigatorMatcher]");
            bool Number(JsonNode? node) => node is JsonValue v && v.TryGetValue<int>(out _);
            bool Amount(JsonNode? node) => node is JsonObject arg && Text(arg["tag"]) switch
            {
                "Static" or "PerPlayer" => Number(arg["contents"]),
                "StaticWithPerPlayer" => arg["contents"] is JsonArray { Count: 2 } both && both.All(Number),
                "ByPlayerCount" => arg["contents"] is JsonArray { Count: 4 } counts && counts.All(Number),
                "ValueX" or "ValueStar" or "ValueUnknown" => true,
                _ => false
            };
            bool Comparison(JsonNode? node) => node is JsonObject op && Text(op["tag"]) switch
            {
                "GreaterThan" or "GreaterThanOrEqualTo" or "LessThan" or "LessThanOrEqualTo" or "EqualTo"
                    => Amount(op["contents"]),
                "Between" => op["contents"] is JsonArray { Count: 2 } range && range.All(Amount),
                "GameValueOneOf" => op["contents"] is JsonArray options && options.All(Comparison),
                "AnyValue" => true,
                _ => false
            };
            if (!Comparison(value))
                throw new InvalidDataException($"{path}.contents[0] 需要 ValueMatcher，例如 GreaterThanOrEqualTo 配 Static 3");
        }
        void Require43(string path)
        {
            Require("hooks-v43", path);
            if (requirements is not JsonArray flags || !flags.Any(f => Text(f) == "hooks-v43"))
                throw new InvalidDataException($"{path} 请在 requiresFeatures 中声明 hooks-v43");
        }
        void CheckV8(JsonNode? node, string path)
        {
            if (node is JsonArray list)
            {
                for (int i = 0; i < list.Count; ++i) CheckV8(list[i], $"{path}[{i}]");
                return;
            }
            if (node is not JsonObject fields) return;
            if (Text(fields["tag"]) is "AtLeastInvestigatorsHere" or "InvestigatorCount")
                CountCriterion(fields, path);
            bool ability41 = fields.Parent is JsonArray abilities41 && abilities41.Parent is JsonObject owner41 &&
                ReferenceEquals(abilities41, owner41["_abilities"]);
            if (ability41 && fields["type"] is JsonObject type41 && type41.ContainsKey("additionalCosts"))
                throw new InvalidDataException($"{path}.type.additionalCosts 请将 additionalCosts 移到与 type 同层");
            if (ability41 && fields.TryGetPropertyValue("additionalCosts", out var costs41))
            {
                string at = path + ".additionalCosts";
                Require41(at);
                if (costs41 is not JsonArray list41)
                    throw new InvalidDataException($"{at} 需要 Cost 数组，不能为 null");
                for (int i = 0; i < list41.Count; i++)
                    if (list41[i] is not JsonObject cost || string.IsNullOrWhiteSpace(Text(cost["tag"])))
                        throw new InvalidDataException($"{at}[{i}] 需要含 tag 的 Cost 对象");
            }
            if (Text(fields["tag"]) == "ScenarioModifierValue" && fields["contents"] is JsonArray { Count: > 0 } link &&
                Text(link[0]) is "assignDirectDamageToInvestigator" or "assignDirectHorrorToInvestigator")
            {
                Require("hooks-v44", path);
                if (requirements is not JsonArray flags44 || !flags44.Any(f => Text(f) == "hooks-v44"))
                    throw new InvalidDataException($"{path} 请在 requiresFeatures 中声明 hooks-v44");
                if (link.Count != 2 || string.IsNullOrWhiteSpace(Text(link[1])))
                    throw new InvalidDataException($"{path} 直接伤害或恐惧的分配对象需要调查员 ID");
            }
            if (Text(fields["tag"]) == "ScenarioModifier" && Text(fields["contents"]) == "batchEnemyDiscard")
                Require43(path);
            if (Text(fields["tag"]) == "ScenarioModifierValue" && fields["contents"] is JsonArray { Count: > 0 } shared &&
                Text(shared[0]) == "printedAbilityUses")
            {
                Require43(path);
                if (shared.Count != 2 || !SharedUseType(Text(shared[1])))
                    throw new InvalidDataException($"{path} printedAbilityUses 需要合法的使用标记类型");
            }
            if (Text(fields["tag"]) is "AsPaidCost" or "TreatCostsAllowance")
                throw new InvalidDataException($"{path} {Text(fields["tag"])} 是核心内部状态，请使用 onTreatCostsAsPaid 或 grantTreatCostsAsPaid");
            if (Text(fields["tag"]) == "TreatCostsAsPaid")
            {
                RequirePaidCosts(path);
                if (fields.Count != 1)
                    throw new InvalidDataException($"{path} TreatCostsAsPaid 无参数，请省略 contents");
                if (fields.Parent is JsonArray list40 && list40.Parent is JsonObject spec40 &&
                    ReferenceEquals(list40, spec40["modifiers"]) && Text(spec40["kind"]) != "investigator")
                    throw new InvalidDataException($"{path} TreatCostsAsPaid 需要 kind=investigator");
            }
            if (fields.TryGetPropertyValue("grantTreatCostsAsPaid", out var grant40))
            {
                string at40 = path + ".grantTreatCostsAsPaid";
                RequirePaidCosts(at40);
                if (fields.Count != 1 || fields.Parent is not JsonArray ||
                    grant40 is not JsonValue value40 || !value40.TryGetValue<int>(out int n40) || n40 is < 1 or > 100)
                    throw new InvalidDataException($"{at40} 需要独立步骤，次数为 1 至 100 的整数");
            }
            if (Text(fields["tag"]) == "MetaModifier" && fields["contents"] is JsonObject redirect36
                && redirect36.TryGetPropertyValue("useEncounterDeckForPlayerDeck", out var enabled36))
            {
                var at36 = path + ".contents.useEncounterDeckForPlayerDeck";
                Require("hooks-v36", at36);
                if (manifest["requiresFeatures"] is not JsonArray flags36 || !flags36.Any(f => Text(f) == "hooks-v36"))
                    throw new InvalidDataException($"{at36} 请在 requiresFeatures 中声明 hooks-v36");
                if (redirect36.Count != 1 || enabled36 is not JsonValue flag36 || !flag36.TryGetValue<bool>(out var yes36) || !yes36)
                    throw new InvalidDataException($"{at36} 必须为 true 且独占一个 MetaModifier");
            }
            if (fields.TryGetPropertyValue("inPlayerOrder", out var order39))
            {
                var at39 = path + ".inPlayerOrder";
                Require("hooks-v39", at39);
                if (manifest["requiresFeatures"] is not JsonArray flags39 || !flags39.Any(f => Text(f) == "hooks-v39"))
                    throw new InvalidDataException($"{at39} 请在 requiresFeatures 中声明 hooks-v39");
                if (Text(fields["kind"]) != "investigator" ||
                    fields["matcher"] is not JsonObject match39 || string.IsNullOrWhiteSpace(Text(match39["tag"])) ||
                    order39 is not JsonValue flag39 || !flag39.TryGetValue<bool>(out var yes39) || !yes39)
                    throw new InvalidDataException($"{at39} 仅调查员查询可用，须提供 kind=investigator、带 tag 的 matcher 并填写 true");
            }
            if (fields.TryGetPropertyValue("revealTop", out var value38))
            {
                var at38 = path + ".revealTop";
                Require("hooks-v38", at38);
                if (manifest["requiresFeatures"] is not JsonArray flags38 || !flags38.Any(f => Text(f) == "hooks-v38"))
                    throw new InvalidDataException($"{at38} 请在 requiresFeatures 中声明 hooks-v38");
                if (fields.Count != 1 || value38 is not JsonObject reveal ||
                    reveal.Any(kv => kv.Key is not ("amount" or "label" or "drawMatching")))
                    throw new InvalidDataException($"{at38} 必须是独立步骤，仅支持 amount、label 和可选的 drawMatching");
                if (reveal["amount"] is not JsonValue number38 || !number38.TryGetValue<int>(out var n38) || n38 is < 1 or > 100)
                    throw new InvalidDataException($"{at38}.amount 需要 1 到 100 的整数");
                if (string.IsNullOrWhiteSpace(Text(reveal["label"])))
                    throw new InvalidDataException($"{at38}.label 需要非空的确认按钮文字或翻译键");
                if (reveal.TryGetPropertyValue("drawMatching", out var draw38) &&
                    (draw38 is not JsonObject filter38 || string.IsNullOrWhiteSpace(Text(filter38["tag"])) ||
                     filter38.Any(kv => kv.Key is not ("tag" or "contents"))))
                    throw new InvalidDataException($"{at38}.drawMatching 需要带 tag 的 CardMatcher，不抽牌时请省略该字段");
            }
            if (fields.TryGetPropertyValue("customScenarioDeck", out var deck34))
            {
                var at34 = path + ".customScenarioDeck";
                Require("hooks-v34", at34);
                if (manifest["requiresFeatures"] is not JsonArray flags34 || !flags34.Any(f => Text(f) == "hooks-v34"))
                    throw new InvalidDataException($"{at34} 请在 requiresFeatures 中声明 hooks-v34");
                if (Text(deck34) is not string key34 || string.IsNullOrWhiteSpace(key34) || key34.StartsWith('$'))
                    throw new InvalidDataException($"{at34} 请填写自定义剧本牌堆的固定名称，例如 nov.fading");
            }
            // Investigator AsIfAlsoAt already worked on older cores. Only its
            // enemy-targeted use needs the multi-location query feature.
            if ((Text(fields["kind"]) == "enemy" || fields["target"] is JsonObject target33 && Text(target33["tag"]) == "EnemyTarget")
                && fields["modifiers"] is JsonArray modifiers33)
            {
                for (int i = 0; i < modifiers33.Count; ++i)
                {
                    if (modifiers33[i] is not JsonObject mod33 || Text(mod33["tag"]) != "AsIfAlsoAt") continue;
                    var at33 = $"{path}.modifiers[{i}]";
                    Require("hooks-v33", at33);
                    if (manifest["requiresFeatures"] is not JsonArray flags33 || !flags33.Any(f => Text(f) == "hooks-v33"))
                        throw new InvalidDataException($"{at33} 请在 requiresFeatures 中声明 hooks-v33");
                    if (Text(mod33["contents"]) is not string lid33 || string.IsNullOrWhiteSpace(lid33)
                        || !(lid33.StartsWith('$') && lid33.Length > 1 || Guid.TryParseExact(lid33, "D", out _)))
                        throw new InvalidDataException($"{at33}.contents 请填写地点实体 ID 或绑定变量，例如 $each");
                }
            }
            if (Text(fields["tag"]) == "MetaModifier" && fields["contents"] is JsonObject payment32
                && payment32.TryGetPropertyValue("cannotSpendResources", out var block32))
            {
                var at32 = path + ".contents.cannotSpendResources";
                Require("hooks-v32", at32);
                if (manifest["requiresFeatures"] is not JsonArray flags32 || !flags32.Any(f => Text(f) == "hooks-v32"))
                    throw new InvalidDataException($"{at32} 请在 requiresFeatures 中声明 hooks-v32");
                if (payment32.Count != 1 || block32 is not JsonValue flag32 || !flag32.TryGetValue<bool>(out var enabled32) || !enabled32)
                    throw new InvalidDataException($"{at32} 必须为 true 且独占此 MetaModifier 的 contents");
            }
            if (Text(fields["tag"]) == "GroupDiscardCombinedCost")
            {
                Require("hooks-v31", path);
                if (manifest["requiresFeatures"] is not JsonArray flags31 || !flags31.Any(f => Text(f) == "hooks-v31"))
                    throw new InvalidDataException($"{path} 请在 requiresFeatures 中声明 hooks-v31");
                var at31 = path + ".contents";
                if (fields["contents"] is not JsonArray parts || parts.Count != 3)
                    throw new InvalidDataException($"{at31} 需要依次提供合计费用、卡牌条件和地点条件");
                if (parts[0] is not JsonObject value31 || Text(value31["tag"]) is not ("Static" or "PerPlayer")
                    || value31["contents"] is not JsonValue count31 || !count31.TryGetValue<int>(out var amount31) || amount31 <= 0)
                    throw new InvalidDataException($"{at31}[0] 请用 Static 或 PerPlayer 指定正整数费用");
                for (var k = 1; k <= 2; ++k)
                    if (parts[k] is not JsonObject m || string.IsNullOrWhiteSpace(Text(m["tag"])))
                        throw new InvalidDataException($"{at31}[{k}] 需要带 tag 的条件对象");
            }
            void Require30(string field)
            {
                Require("hooks-v30", field);
                if (manifest["requiresFeatures"] is not JsonArray flags30 || !flags30.Any(f => Text(f) == "hooks-v30"))
                    throw new InvalidDataException($"{field} 请在 requiresFeatures 中声明 hooks-v30");
            }
            if (Text(fields["tag"]) == "ShuffleCardsIntoTopOfDeck" && fields["contents"] is JsonArray top
                && top.Count > 0 && top[0] is JsonObject deck && Text(deck["tag"]) == "InvestigatorDeck")
            {
                var at30 = path + ".contents";
                Require30(at30);
                if (top.Count != 3 || string.IsNullOrWhiteSpace(Text(deck["contents"])))
                    throw new InvalidDataException($"{at30} 请提供调查员牌库、顶部张数和待洗入的卡牌列表");
                if (Text(top[1])?.StartsWith('$') != true &&
                    (top[1] is not JsonValue amount30 || !amount30.TryGetValue<int>(out var size30) || size30 <= 0))
                    throw new InvalidDataException($"{at30}[1] 顶部张数必须为正整数或变量");
                if (top[2] is not JsonArray && Text(top[2])?.StartsWith('$') != true)
                    throw new InvalidDataException($"{at30}[2] 请提供完整 Card 列表或变量");
            }
            if (fields["type"] is JsonObject ability30 && ability30["window"] is JsonObject window30
                && Text(window30["tag"]) == "InitiatedSkillTest" && fields["steps"] is JsonArray steps30
                && steps30.Any(s => s is JsonObject step && step.ContainsKey("addActionType")))
            {
                Require30(path + ".steps");
                if (window30["contents"] is not JsonArray timing30 || timing30.Count == 0 || Text(timing30[0]) != "When")
                    throw new InvalidDataException($"{path}.type.window 追加检定行动只能使用 InitiatedSkillTest 的 When 时机");
            }
            if (Text(fields["kind"]) == "agenda" && Text(fields["get"]) is "effectiveDoom" or "nonAgendaDoom" or "positiveDoom")
            {
                Require("hooks-v28", path + ".get");
                if (manifest["requiresFeatures"] is not JsonArray flags28 || !flags28.Any(f => Text(f) == "hooks-v28"))
                    throw new InvalidDataException($"{path}.get 请在 requiresFeatures 中声明 hooks-v28");
            }
            if (Text(fields["kind"]) is "act" or "agenda" or "scenario"
                && Text(fields["get"]) is { } tokenRead && tokenRead.StartsWith("token:", StringComparison.Ordinal))
            {
                Require("hooks-v19", path + ".get");
                // Some pre-v19 packs already read agenda doom. Check the actual core
                // even if that older author did not yet declare the feature.
                if (string.IsNullOrWhiteSpace(tokenRead.Substring(6)) || Text(fields["of"]) is not { Length: > 0 })
                    throw new InvalidDataException($"{path}.get 请指定标记名称和 of 对应的卡牌 ID");
            }
            void Require25(string field)
            {
                Require("hooks-v25", field);
                if (manifest["requiresFeatures"] is not JsonArray features25 || !features25.Any(f => Text(f) == "hooks-v25"))
                    throw new InvalidDataException($"{field} 请在 requiresFeatures 中声明 hooks-v25");
            }
            if (fields.Count == 1 && fields.TryGetPropertyValue("encounterDiscard", out var discardRead))
            {
                Require25(path + ".encounterDiscard");
                if (discardRead is not JsonValue read25 || !read25.TryGetValue<bool>(out var topFirst) || !topFirst)
                    throw new InvalidDataException($"{path}.encounterDiscard 只接受 true，返回顶部在前的遭遇弃牌堆");
            }
            if (fields["chooseFrom"] is JsonObject subset && subset.TryGetPropertyValue("collect", out var collect))
            {
                var key24 = path + ".chooseFrom.collect";
                Require("hooks-v24", key24);
                if (manifest["requiresFeatures"] is not JsonArray flags24 || !flags24.Any(f => Text(f) == "hooks-v24"))
                    throw new InvalidDataException($"{key24} 请在 requiresFeatures 中声明 hooks-v24");
                if (collect is not JsonValue collectFlag || !collectFlag.TryGetValue<bool>(out var enabled24) || !enabled24)
                    throw new InvalidDataException($"{key24} 只能填 true，普通逐项选择请省略此字段");
                if (subset.ContainsKey("query") == subset.ContainsKey("over")
                    || (subset["query"] is not JsonObject && subset["over"] == null))
                    throw new InvalidDataException($"{key24} 请指定 query 对象或 over 列表，两者只能选一个");
                if (subset.TryGetPropertyValue("over", out var source24) && source24 is not (JsonArray or JsonObject)
                    && Text(source24)?.StartsWith("$", StringComparison.Ordinal) != true)
                    throw new InvalidDataException($"{key24} 的 over 需要列表、变量或列表表达式");
                if (subset.ContainsKey("show") || subset.ContainsKey("optional") || subset.ContainsKey("declineLabel"))
                    throw new InvalidDataException($"{key24} 不使用 show、optional 或 declineLabel，可通过 done 设置完成按钮");
                if (subset["steps"] is not JsonArray { Count: > 0 })
                    throw new InvalidDataException($"{key24} 需要提供收集完成后执行的 steps 数组");
                if (subset.ContainsKey("bind") && (string.IsNullOrWhiteSpace(Text(subset["bind"])) || Text(subset["bind"]) == "_pendingCollection"))
                    throw new InvalidDataException($"{key24} 需要有效的 bind 变量名");
                if (subset.TryGetPropertyValue("amount", out var limit24) && limit24 is not JsonObject
                    && !(limit24 is JsonValue number24 && number24.TryGetValue<int>(out var n24) && n24 >= 0)
                    && Text(limit24)?.StartsWith("$", StringComparison.Ordinal) != true)
                    throw new InvalidDataException($"{key24} 的 amount 需要非负整数或数量表达式");
            }
            void NeedLossRules(string field)
            {
                Require("hooks-v18", field);
                if (manifest["requiresFeatures"] is not JsonArray flags || !flags.Any(f => Text(f) == "hooks-v18"))
                    throw new InvalidDataException($"{field} 请在 requiresFeatures 中声明 hooks-v18");
            }
            if (Text(fields["tag"]) == "MetaModifier" && fields["contents"] is JsonObject protections)
            {
                if (protections.TryGetPropertyValue("removeFromGameAsLeavePlay", out var leave))
                {
                    var at29 = path + ".contents.removeFromGameAsLeavePlay";
                    Require("hooks-v29", at29);
                    if (manifest["requiresFeatures"] is not JsonArray flags29 || !flags29.Any(x => Text(x) == "hooks-v29"))
                        throw new InvalidDataException($"{at29} 请在 requiresFeatures 中声明 hooks-v29");
                    if (protections.Count != 1 || leave is not JsonValue value29
                        || !value29.TryGetValue<bool>(out var yes29) || !yes29)
                        throw new InvalidDataException($"{at29} 必须为 true 且独占此 MetaModifier 的 contents");
                }
                if (protections.TryGetPropertyValue("displayCounter", out var counter))
                    ModDisplayCounters.Validate(counter, path + ".contents.displayCounter");
                void CheckProtection(string name)
                {
                    if (!protections.TryGetPropertyValue(name, out var value)) return;
                    var field = path + ".contents." + name;
                    Require("hooks-v22", field);
                    if (manifest["requiresFeatures"] is not JsonArray flags22 || !flags22.Any(f => Text(f) == "hooks-v22"))
                        throw new InvalidDataException($"{field} 请在 requiresFeatures 中声明 hooks-v22");
                    if (value is not JsonValue flag || !flag.TryGetValue<bool>(out _))
                        throw new InvalidDataException($"{field} 必须为布尔值");
                }
                CheckProtection("cannotBeDefeatedByDamage");
                CheckProtection("cannotBeDefeatedByHorror");
                if (protections.TryGetPropertyValue("investigateWith", out var investigation))
                {
                    var at26 = path + ".contents.investigateWith";
                    Require("hooks-v26", at26);
                    if (manifest["requiresFeatures"] is not JsonArray flags26 || !flags26.Any(x => Text(x) == "hooks-v26"))
                        throw new InvalidDataException($"{at26} 请在 requiresFeatures 中声明 hooks-v26");
                    static bool ValidSkill26(string? code) => code is "SkillIntellect" or "SkillWillpower" or "SkillCombat" or "SkillAgility";
                    if (investigation is not JsonArray { Count: 2 } rule || !ValidSkill26(Text(rule[0]))
                        || rule[1] is not JsonArray { Count: > 0 } choices26
                        || choices26.Any(x => !ValidSkill26(Text(x)) || Text(x) == Text(rule[0]))
                        || choices26.Select(x => Text(x)).Distinct().Count() != choices26.Count)
                        throw new InvalidDataException($"{at26} 要求 [原技能, [可选技能…]]，使用 SkillIntellect、SkillWillpower、SkillCombat 或 SkillAgility，列表非空且不能重复");
                }
                if (protections.TryGetPropertyValue("interceptEnemyDamage", out var interception))
                {
                    Require25(path + ".contents.interceptEnemyDamage");
                    if (protections.Count != 1 || interception is not JsonValue redirect || !redirect.TryGetValue<bool>(out var on25) || !on25)
                        throw new InvalidDataException($"{path}.contents.interceptEnemyDamage 只接受 true，请将其他修正分开填写");
                }
                if (protections.TryGetPropertyValue("maxAttackDamage", out var cap25))
                {
                    Require25(path + ".contents.maxAttackDamage");
                    if (cap25 is not JsonValue limit25 || !limit25.TryGetValue<int>(out var amount25) || amount25 < 1)
                        throw new InvalidDataException($"{path}.contents.maxAttackDamage 需要正整数");
                }
                if (protections.TryGetPropertyValue("addHighestSkillValue", out var requested))
                {
                    var field = path + ".contents.addHighestSkillValue";
                    Require("hooks-v23", field);
                    if (manifest["requiresFeatures"] is not JsonArray flags23 || !flags23.Any(f => Text(f) == "hooks-v23"))
                        throw new InvalidDataException($"{field} 请在 requiresFeatures 中声明 hooks-v23");
                    if (requested is not JsonArray skills || skills.Count is < 1 or > 4)
                        throw new InvalidDataException($"{field} 需要指定 1 到 4 项技能");
                    var seenSkills = new HashSet<string>(StringComparer.Ordinal);
                    for (int i = 0; i < skills.Count; ++i)
                    {
                        string? skill = Text(skills[i]);
                        if (skill is not ("SkillWillpower" or "SkillIntellect" or "SkillCombat" or "SkillAgility"))
                            throw new InvalidDataException($"{field}[{i}] 需要有效的技能名");
                        if (!seenSkills.Add(skill))
                            throw new InvalidDataException($"{field}[{i}] 重复技能 {skill}");
                    }
                }
            }
            if (fields.TryGetPropertyValue("cancelAttempt", out var cancelAttempt))
            {
                var key = path + ".cancelAttempt";
                Require("hooks-v21", key);
                if (manifest["requiresFeatures"] is not JsonArray flags21 || !flags21.Any(f => Text(f) == "hooks-v21"))
                    throw new InvalidDataException($"{key} 请在 requiresFeatures 中声明 hooks-v21");
                if (fields.Count != 1 || cancelAttempt is not JsonValue v21 || !v21.TryGetValue<bool>(out var on21) || !on21)
                    throw new InvalidDataException($"{key} 必须为 true 且独占一步");
            }
            if (fields.TryGetPropertyValue("cancelLoss", out var cancel))
            {
                NeedLossRules(path + ".cancelLoss");
                if (fields.Count != 1 || cancel is not JsonValue c || !c.TryGetValue<bool>(out var active) || !active)
                    throw new InvalidDataException($"{path}.cancelLoss 必须为 true 且独占一步");
            }
            if (Text(fields["tag"]) == "MetaModifier" && fields["contents"] is JsonObject values
                && values.TryGetPropertyValue("ignoreShroudIncreases", out var ignore))
            {
                NeedLossRules(path + ".contents.ignoreShroudIncreases");
                if (ignore is not JsonValue v || !v.TryGetValue<bool>(out var yes) || !yes)
                    throw new InvalidDataException($"{path}.contents.ignoreShroudIncreases 必须为 true");
            }
            void NeedV8(string field)
            {
                Require("hooks-v8", field);
                if (manifest["requiresFeatures"] is not JsonArray needs || !needs.Any(f => Text(f) == "hooks-v8"))
                    throw new InvalidDataException($"{field} 需要在 requiresFeatures 中声明 hooks-v8");
            }
            if (fields.TryGetPropertyValue("extraTurn", out var who))
            {
                NeedV8(path + ".extraTurn");
                if (fields.Count != 1 || Text(who) != "$iid")
                    throw new InvalidDataException($"{path}.extraTurn 必须是独立步骤，目标为当前回合调查员 $iid");
            }
            foreach (var (key, item) in fields)
            {
                if (item is JsonObject or JsonArray) CheckV8(item, path + "." + key);
                if (key is not ("by" or "get" or "map") || Text(item) is not string prop ||
                    !prop.StartsWith("printedIconCount:", StringComparison.Ordinal)) continue;
                NeedV8(path + "." + key);
                if (Text(fields["kind"]) != "card" ||
                    prop["printedIconCount:".Length..] is not ("Intellect" or "Combat" or "Willpower" or "Agility" or "Wild"))
                    throw new InvalidDataException($"{path}.{key} 要求 kind 为 card，printedIconCount 类型限 Intellect、Combat、Willpower、Agility、Wild");
            }
        }
        void NeedV9(string path)
        {
            Require("hooks-v9", path);
            if (manifest["requiresFeatures"] is not JsonArray needs || !needs.Any(f => Text(f) == "hooks-v9"))
                throw new InvalidDataException($"{path} 需要在 requiresFeatures 中声明 hooks-v9");
        }
        if (manifest["scenarios"] is JsonArray scenarios)
        {
            CheckCampaigns(scenarios);
            CheckV8(scenarios, "scenarios");
            CheckV9(scenarios, "scenarios", NeedV9);
            for (int i = 0; i < scenarios.Count; i++)
            {
                if (scenarios[i] is not JsonObject scene) continue;
                if (scene["resolutions"] is JsonObject outcomes)
                {
                    foreach (var (name, result) in outcomes)
                    {
                        if (result is not JsonObject row || !row.ContainsKey("restart")) continue;
                        var field = $"scenarios[{i}].resolutions.{name}.restart";
                        Require("hooks-v20", field);
                        if (manifest["requiresFeatures"] is not JsonArray flags20 || !flags20.Any(f => Text(f) == "hooks-v20"))
                            throw new InvalidDataException($"{field} 请在 requiresFeatures 中声明 hooks-v20");
                        bool AllowedFlag(string key, bool expected) => !row.TryGetPropertyValue(key, out var v)
                            || v is JsonValue bit && bit.TryGetValue<bool>(out var b) && b == expected;
                        bool NoSteps(string key) => !row.TryGetPropertyValue(key, out var v) || v is JsonArray { Count: 0 };
                        if (!AllowedFlag("restart", true) || !AllowedFlag("end", false) || !AllowedFlag("xp", false)
                            || !NoSteps("steps") || !NoSteps("rewards"))
                            throw new InvalidDataException($"{field} 只接受 true，重试不能同时结束、结算经验、发奖励或执行步骤");
                    }
                }
                if (scene["setup"] is not JsonObject setup) continue;
                if (setup.TryGetPropertyValue("connectedMoveSteps", out var travel))
                {
                    string field = $"scenarios[{i}].setup.connectedMoveSteps";
                    Require("hooks-v11", field);
                    if (manifest["requiresFeatures"] is not JsonArray flags || !flags.Any(f => Text(f) == "hooks-v11"))
                        throw new InvalidDataException($"{field} 需要在 requiresFeatures 中声明 hooks-v11");
                    if (travel is not JsonObject rule || rule.Any(x => x.Key is not ("steps" or "bypassCards")))
                        throw new InvalidDataException($"{field} 需要对象，只接受 steps 和 bypassCards");
                    if (rule["steps"] is not JsonValue n || !n.TryGetValue<int>(out int steps) || steps is < 2 or > 99)
                        throw new InvalidDataException($"{field}.steps 必须是 2 到 99 的整数");
                    if (rule.TryGetPropertyValue("bypassCards", out var bypass))
                    {
                        if (bypass is not JsonArray codes)
                            throw new InvalidDataException($"{field}.bypassCards 需要卡号数组");
                        for (int j = 0; j < codes.Count; j++)
                            if (Text(codes[j]) is not string code ||
                                !System.Text.RegularExpressions.Regex.IsMatch(code, @"\Ac(?:[0-9][0-9A-Za-z_-]*|:[0-9A-Za-z_-]+:[0-9A-Za-z_-]+)\z"))
                                throw new InvalidDataException($"{field}.bypassCards[{j}] 需要以 c 开头的核心卡号");
                    }
                }
                if (!setup.TryGetPropertyValue("doomDeck", out var raw)) continue;
                var path = $"scenarios[{i}].setup.doomDeck";
                Require("hooks-v10", path);
                if (manifest["requiresFeatures"] is not JsonArray declared || !declared.Any(f => Text(f) == "hooks-v10"))
                    throw new InvalidDataException($"{path} 需要在 requiresFeatures 中声明 hooks-v10");
                if (raw is not JsonValue number || !number.TryGetValue<int>(out int deck) || deck < 1)
                    throw new InvalidDataException($"{path} 必须是正整数密谋牌堆编号");
            }
        }
        if (manifest["campaigns"] is JsonArray campaigns) { CheckV8(campaigns, "campaigns"); CheckV9(campaigns, "campaigns", NeedV9); }
        if (manifest["cards"] is not JsonArray cards) return manifest;
        if (pool == null && cards.OfType<JsonObject>().Any(c =>
            HasWeakness(c) ||
            c["meta"] is JsonObject meta && (meta.ContainsKey("_hooks") || meta.ContainsKey("extraDeck") || HasOptions(meta)) ||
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
            if (card["criteria"] is JsonObject rootCriteria && Text(rootCriteria["tag"]) is "AtLeastInvestigatorsHere" or "InvestigatorCount" ||
                card["meta"] is JsonObject meta41 && meta41["criteria"] is JsonObject misplaced &&
                    Text(misplaced["tag"]) is "AtLeastInvestigatorsHere" or "InvestigatorCount")
                throw new InvalidDataException($"{code} 请将卡牌的打出条件写入 def.criteria");
            if (card["def"] is JsonObject def41 && def41["criteria"] is { } criteria41)
                CheckV8(criteria41, code + ".def.criteria");
            if (card.ContainsKey("flippedVictoryPoints") || card["def"] is JsonObject def37 && def37.ContainsKey("flippedVictoryPoints"))
                throw new InvalidDataException($"{code} 请将 flippedVictoryPoints 写入遭遇支援的 meta");
            if (card["meta"] is JsonObject asset37 && asset37.TryGetPropertyValue("flippedVictoryPoints", out var back37))
            {
                var path37 = code + ".meta.flippedVictoryPoints";
                Require("hooks-v37", path37);
                if (manifest["requiresFeatures"] is not JsonArray flags37 || !flags37.Any(f => Text(f) == "hooks-v37"))
                    throw new InvalidDataException($"{path37} 请在 requiresFeatures 中声明 hooks-v37");
                if (Text(card["kind"]) != "json" || Text(card["type"]) != "encounterasset"
                    || back37 is not JsonValue points37 || !points37.TryGetValue<int>(out var amount37) || amount37 < 0)
                    throw new InvalidDataException($"{path37} 仅用于 JSON 遭遇支援，必须为非负整数");
            }
            if (card.ContainsKey("doomless"))
                throw new InvalidDataException($"{code} 请将 doomless 写入密谋的 meta");
            if (card["meta"] is JsonObject agenda && agenda.TryGetPropertyValue("doomless", out var doomless))
            {
                var field = code + ".meta.doomless";
                Require("hooks-v27", field);
                if (manifest["requiresFeatures"] is not JsonArray flags27 || !flags27.Any(x => Text(x) == "hooks-v27"))
                    throw new InvalidDataException($"{field} 请在 requiresFeatures 中声明 hooks-v27");
                if (Text(card["kind"]) != "json" || Text(card["type"]) != "agenda"
                    || doomless is not JsonValue flag27 || !flag27.TryGetValue<bool>(out var enabled27))
                    throw new InvalidDataException($"{field} 仅用于 JSON 密谋，必须为布尔值");
                if (enabled27 && agenda.ContainsKey("doom"))
                    throw new InvalidDataException($"{field} 启用时请移除 meta.doom");
            }
            if (HasOptions(card)) throw new InvalidDataException($"{code} 请将调查员选项写入 meta");
            if (card["meta"] is JsonObject opts && HasOptions(opts))
            {
                if (manifest["requiresFeatures"] is not JsonArray wants || !wants.Any(x => Text(x) == Options))
                    throw new InvalidDataException($"{code} 需要在 requiresFeatures 中声明 {Options}");
                ExpandOptions(card, opts, code);
            }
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
                {
                    string at = $"{code}.meta._hooks[{i}]";
                    if (entries[i] is JsonObject hook && Text(hook["hook"]) == "onTreatCostsAsPaid")
                    {
                        RequirePaidCosts(at);
                        if (Text(card["type"]) != "investigator")
                            throw new InvalidDataException($"{at} onTreatCostsAsPaid 只能写在调查员卡上");
                    }
                    if (entries[i] is JsonObject share && Text(share["hook"]) == "onSharePrintedUses")
                    {
                        Require43(at);
                        if (Text(card["type"]) != "asset")
                            throw new InvalidDataException($"{at} onSharePrintedUses 只能写在提供标记的支援卡上");
                    }
                    mods.Add(Hook(entries[i], at, Require));
                }
                meta.Remove("_hooks");
            }
            if (card["meta"] is JsonObject v4)
            {
                CheckV8(v4, code + ".meta");
                CheckV9(v4, code + ".meta", NeedV9);
                ValidateNativeOptions(v4, card, code, Require);
                if (UsesV4(v4) is { } word) Require("hooks-v4", $"{code}.meta {word}");
                if (UsesV5(v4) is { } later) Require("hooks-v5", $"{code}.meta {later}");
                if (v4.TryGetPropertyValue(Concentration, out var concentration))
                    CheckConcentration(card, concentration, $"{code}.meta.{Concentration}");
            }
            var front = card["front"] as JsonObject;
            var catalog = card["catalog"] as JsonObject;
            CheckDeckProfile(card, code, Require);
            CheckDeckSize(card, code);
            CheckSignatureChoice(card, code, cards, NeedV9);
            if (CheckSignatureCounts(card, code, cards))
                Require("hooks-v6", $"{code}.deck_requirements.count");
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
            if (HasFactionRef(front) || HasFactionRef(catalog))
            {
                Require("hooks-v42", code + ".deck_options.faction_ref");
                if (requirements is not JsonArray required42 || !required42.Any(x => Text(x) == "hooks-v42"))
                    throw new InvalidDataException($"{code}.deck_options.faction_ref 请在 requiresFeatures 中声明 hooks-v42");
                CheckFactionRefs(card, code, front, catalog);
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

    // Exact copies belong to this investigator back, not to a shared card printing.
    const string Choice = "signatureChoice";
    static void CheckDeckProfile(JsonObject card, string code, Action<string, string> require)
    {
        var front = (card["front"] as JsonObject)?["deck_requirements"] as JsonObject;
        var catalog = (card["catalog"] as JsonObject)?["deck_requirements"] as JsonObject;
        var build = card["build"] as JsonObject;
        foreach (var key in new[] { "starting_xp", "faction_quota" })
        {
            bool Has(JsonNode? node) => node is JsonObject obj && obj.ContainsKey(key);
            string path = $"{code}.deck_requirements.{key}";
            if (Has(build?["deck_requirements"]) || Has(card["deck_requirements"]) || Has(card["meta"]) ||
                new[] { "front", "catalog", "build" }.Any(k => Has((card[k] as JsonObject)?["side_deck_requirements"])))
                throw new InvalidDataException($"{path} 只可写在调查员的 front 和 catalog 主牌库需求中");
            if (!Has(front) && !Has(catalog)) continue;
            require("hooks-v7", path);
            if (Text(card["kind"]) != "json" || Text(card["type"]) != "investigator" ||
                front == null || catalog == null || !JsonNode.DeepEquals(front, catalog) ||
                build?.ContainsKey("deck_requirements") == true)
                throw new InvalidDataException($"{path} 需要 JSON 调查员，front 和 catalog 的 deck_requirements 应一致，不能用 build 覆盖");
            int max = key == "starting_xp" ? 49 : 20;
            if (front[key] is not JsonValue v || !v.TryGetValue<int>(out int n) || n < 1 || n > max)
                throw new InvalidDataException($"{path} 必须为 1 至 {max} 的整数");
            if (key == "faction_quota" && (front["size"] is not JsonValue size ||
                !size.TryGetValue<int>(out int count) || count != n * 6))
                throw new InvalidDataException($"{path} 固定五职阶和中立各 {n} 张，size 必须为 {6 * n}");
        }
    }

    // A card may change how many cards the deck needs ({"size": 10}, or less than 0). An investigator's size is the deck's own.
    static void CheckDeckSize(JsonObject card, string code)
    {
        if (Text(card["type"]) == "investigator") return;
        foreach (string face in new[] { "front", "catalog", "build" })
            if ((card[face] as JsonObject)?["deck_requirements"] is JsonObject needs && needs.TryGetPropertyValue("size", out var size) && size != null &&
                (size is not JsonValue v || !v.TryGetValue<int>(out int n) || n is 0 or < -200 or > 200))
                throw new InvalidDataException($"{code}.{face}.deck_requirements.size 是牌组张数的增减，需要 -200 至 200 之间不为 0 的整数");
    }

    // Signatures the player picks among, as 陈丽丽 does her Disciplines (hooks-v9). The core reads the same field and checks it again.
    static void CheckSignatureChoice(JsonObject card, string code, JsonArray cards, Action<string> need)
    {
        static JsonNode? Of(JsonNode? face) => ((face as JsonObject)?["deck_requirements"] as JsonObject)?[Choice];
        string path = $"{code}.deck_requirements.{Choice}";
        if (new[] { card, card["meta"], card["front"], card["catalog"] }.Any(o => (o as JsonObject)?.ContainsKey(Choice) == true))
            throw new InvalidDataException($"{path} 请写在 front 和 catalog 的 deck_requirements 中");
        var choice = Of(card["front"]) ?? Of(card["catalog"]);
        if (choice == null && Of(card["build"]) == null) return;
        need(path);
        if (Text(card["kind"]) != "json" || Text(card["type"]) != "investigator" || card["front"] is not JsonObject front || card["catalog"] is not JsonObject catalog ||
            !JsonNode.DeepEquals(front["deck_requirements"], catalog["deck_requirements"]) || (card["build"] as JsonObject)?.ContainsKey("deck_requirements") == true)
            throw new InvalidDataException($"{path} 需要 JSON 调查员，front 和 catalog 的 deck_requirements 应一致，不能用 build 覆盖");
        if (choice is not JsonObject spec || spec.FirstOrDefault(p => p.Key is not ("cards" or "start" or "perXp" or "max" or "with")).Key is { } odd)
            throw new InvalidDataException($"{path} 只支持 cards、start、perXp、max、with");
        var codes = (spec["cards"] as JsonArray)?.Select(Text).ToList() ?? [];
        int picks = codes.Count;
        if (picks is < 2 or > 32) throw new InvalidDataException($"{path}.cards 需要 2 至 32 个卡号");
        if (spec.TryGetPropertyValue("with", out var with)) codes.Add(Text(with));
        if (codes.Distinct().Count() != codes.Count) throw new InvalidDataException($"{path} 的 cards 和 with 不能重复");
        foreach (var c in codes)
        {
            if (c == null || !c.StartsWith(':')) throw new InvalidDataException($"{path} 只接受 Mod 卡号（以冒号开头）");
            if (cards.OfType<JsonObject>().FirstOrDefault(o => Text(o["code"]) == c) is not { } picked || picked["catalog"] is not JsonObject)
                throw new InvalidDataException($"{path} 的 {c} 不在本包里，或没有 catalog");
            if (((front["deck_requirements"] as JsonObject)!["card"] as JsonObject)?.ContainsKey(c) == true)
                throw new InvalidDataException($"{path} 的 {c} 不能同时写在 deck_requirements.card 里");
        }
        int Number(string key, int otherwise) => !spec.TryGetPropertyValue(key, out var node) ? otherwise
            : node is JsonValue v && v.TryGetValue<int>(out int n) ? n : throw new InvalidDataException($"{path}.{key} 需要整数");
        int start = Number("start", 1), perXp = Number("perXp", 0), max = Number("max", perXp > 0 ? picks : start);
        if (start < 0 || start > max || max < 1 || max > picks || perXp is < 0 or > 200)
            throw new InvalidDataException($"{path} 需要 0 ≤ start ≤ max ≤ cards 张数，perXp 为 0 至 200");
        // one copy goes with each chosen card, and the deck workshop holds a card to its deck_limit
        if (Text(with) is { } companion)
        {
            var own = cards.OfType<JsonObject>().First(o => Text(o["code"]) == companion);
            foreach (string face in new[] { "front", "catalog" })
                if (own[face] is JsonObject data && !(data["deck_limit"] is JsonValue v && v.TryGetValue<int>(out int copies) && copies >= max))
                    throw new InvalidDataException($"{path} 的 {companion} 每选 1 张就配 1 张，{face}.deck_limit 至少写 {max}");
        }
    }

    // hooks-v9 words in rules: an older core drops them without a word, so the pack names the feature and says them right.
    static void CheckV9(JsonNode? node, string path, Action<string> need)
    {
        if (node is JsonArray list)
        {
            for (int i = 0; i < list.Count; ++i) CheckV9(list[i], $"{path}[{i}]", need);
            return;
        }
        if (node is not JsonObject fields) return;
        if (fields["query"] is JsonObject query)
        {
            foreach (string end in new[] { "most", "least" })
                if (query.TryGetPropertyValue(end, out var prop))
                {
                    need($"{path}.query.{end}");
                    if (Text(prop) is not { Length: > 0 } || Text(query["kind"]) == null || query.ContainsKey("most") && query.ContainsKey("least"))
                        throw new InvalidDataException($"{path}.query.{end} 需要属性名和 kind，most 与 least 只能写一个");
                }
            if (query.TryGetPropertyValue("in", out var pile))
            {
                need($"{path}.query.in");
                if (Text(query["kind"]) != "card" || pile == null || Text(pile) is { } name && name is not ("encounterDeck" or "encounterDiscard") && !name.StartsWith('$'))
                    throw new InvalidDataException($"{path}.query.in 要求 kind 为 card，值为 encounterDeck、encounterDiscard 或得到一组卡牌的表达式");
            }
        }
        foreach (string key in new[] { "get", "by", "map", "most", "least" })
            if (Text(fields[key]) is "printedHealth" or "printedFight" or "printedEvade")
            {
                need($"{path}.{key}");
                if (Text(fields["kind"]) is not ("enemy" or "asset" or "card"))
                    throw new InvalidDataException($"{path}.{key} {Text(fields[key])} 要求 kind 为 enemy、asset 或 card");
            }
        if (fields.TryGetPropertyValue("reduceBatch", out var cut))
        {
            need(path + ".reduceBatch");
            bool Amount(JsonNode? n) => n is JsonObject || Text(n) is { } t && (t == "all" || t.StartsWith('$')) || n is JsonValue v && v.TryGetValue<int>(out int i) && i > 0;
            bool detailed = cut is JsonObject o && o.ContainsKey("amount");
            if (fields.Count != 1 || !Amount(detailed ? cut!["amount"] : cut) ||
                detailed && (cut!.AsObject().Any(p => p.Key is not ("amount" or "steps")) || cut!["steps"] is not (null or JsonArray)))
                throw new InvalidDataException($"{path}.reduceBatch 必须是独立步骤，值为正整数、\"all\"、表达式，或带 amount 和 steps 的对象");
        }
        if (fields.TryGetPropertyValue("addActionType", out var kind))
        {
            need(path + ".addActionType");
            if (fields.Count != 1 || Text(kind) is not { Length: > 0 })
                throw new InvalidDataException($"{path}.addActionType 必须是独立步骤，值为行动类型，如 Parley");
        }
        foreach (var (key, item) in fields)
            if (item is JsonObject or JsonArray) CheckV9(item, path + "." + key, need);
    }

    static bool CheckSignatureCounts(JsonObject card, string code, JsonArray cards)
    {
        static bool HasCount(JsonNode? node) => node is JsonObject o && o.ContainsKey("count");
        string path = $"{code}.deck_requirements.count";
        var front = (card["front"] as JsonObject)?["deck_requirements"] as JsonObject;
        var catalog = (card["catalog"] as JsonObject)?["deck_requirements"] as JsonObject;
        var build = card["build"] as JsonObject;
        if (HasCount(build?["deck_requirements"]) || HasCount(card["deck_requirements"]) ||
            new[] { "front", "catalog", "build" }.Any(k => HasCount((card[k] as JsonObject)?["side_deck_requirements"])))
            throw new InvalidDataException($"{path} 只可写在调查员的 front 和 catalog 主牌库需求中");
        if (!HasCount(front) && !HasCount(catalog)) return false;
        if (Text(card["kind"]) != "json" || Text(card["type"]) != "investigator" ||
            front == null || catalog == null || !JsonNode.DeepEquals(front, catalog) ||
            build?.ContainsKey("deck_requirements") == true)
            throw new InvalidDataException($"{path} 需要 JSON 调查员，front 和 catalog 的 deck_requirements 应一致，不能用 build 覆盖");
        if (front["count"] is not JsonObject { Count: > 0 and <= 32 } counts || front["card"] is not JsonObject groups)
            throw new InvalidDataException($"{path} 需要 1 至 32 个卡号及对应的 card 映射");
        foreach (var (key, raw) in counts)
        {
            if (raw is not JsonValue value || !value.TryGetValue<int>(out var n) || n is < 1 or > 100)
                throw new InvalidDataException($"{path}[{key}] 需要 1 至 100 的整数");
            if (!key.StartsWith(':') || groups[key] is not JsonObject { Count: 1 } group || Text(group[key]) != key)
                throw new InvalidDataException($"{path}[{key}] 需要同卡号的单张 Mod 专属映射，不能指定替换组");
            var target = cards.OfType<JsonObject>().FirstOrDefault(c => Text(c["code"]) == key);
            if (target?["front"] is not JsonObject face || target["catalog"] is not JsonObject entry ||
                face["xp"] != null || entry["xp"] != null || (target["build"] as JsonObject)?["xp"] != null ||
                Text(target["type"]) == "investigator")
                throw new InvalidDataException($"{path}[{key}] 需要同包内不设等级且有 front 和 catalog 的专属牌");
        }
        return true;
    }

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
    static void ValidateNativeOptions(JsonObject meta, JsonObject card, string code, Action<string,string> require)
    {
        void Visit(JsonNode? node, string path)
        {
            if (node is JsonArray list)
            {
                for (int i = 0; i < list.Count; ++i) Visit(list[i], $"{path}[{i}]");
                return;
            }
            var tag = node is JsonObject obj ? Text(obj["tag"]) : Text(node);
            if (tag is "ParleyWithoutEnemy" or "MayChooseAssetSlot" or "CannotBeRemovedFromGame" or "CannotBeExiled")
            {
                require("hooks-v7", path);
                if (tag == "ParleyWithoutEnemy" && (node is not JsonObject o || o["contents"] is not JsonValue value ||
                    !value.TryGetValue<int>(out var i) || i < 1))
                    throw new InvalidDataException($"{path}.ParleyWithoutEnemy 需要正整数能力编号");
            }
            if (node is not JsonObject fields) return;
            if (fields.TryGetPropertyValue("defeatEnemy", out var defeated))
            {
                require("hooks-v7", path + ".defeatEnemy");
                if (defeated is not JsonObject { Count: 1 } d || Text(d["enemy"]) is not { Length: > 0 })
                    throw new InvalidDataException($"{path}.defeatEnemy 需要 enemy 绑定到目标敌人 ID");
            }
            if (fields["test"] is JsonObject test && Text(test["action"]) == "Fight")
            {
                require("hooks-v7", path + ".test.action");
                if (test["target"] is not JsonObject target || Text(target["tag"]) != "TreacheryTarget" ||
                    Text(target["contents"]) is not { Length: > 0 } || test.ContainsKey("skills") || test.ContainsKey("revelation"))
                    throw new InvalidDataException($"{path}.test.action Fight 需要 TreacheryTarget 和单项 skill，不能与显现合用");
            }
            if (fields.TryGetPropertyValue("spawnBondedEnemy", out var spec))
            {
                require("hooks-v7", path + ".spawnBondedEnemy");
                if (spec is not JsonObject spawn || spawn.Any(x => x.Key is not ("cardCode" or "location")) ||
                    Text(spawn["cardCode"]) is not { Length: > 1 } id || (id[0] != 'c' && id[0] != '$') ||
                    (spawn.ContainsKey("location") && Text(spawn["location"]) is not { Length: > 0 }))
                    throw new InvalidDataException($"{path}.spawnBondedEnemy 需要核心 cardCode 和可选的 location");
            }
            foreach (var (key, sub) in fields)
                if (key != "tag") Visit(sub, path + "." + key);
        }
        if (meta.TryGetPropertyValue("treacheryFight", out var opt))
        {
            require("hooks-v7", code + ".meta.treacheryFight");
            if (Text(card["kind"]) != "json" || Text(card["type"]) != "asset" ||
                opt is not JsonObject { Count: 2 } rule || rule["index"] is not JsonValue val ||
                !val.TryGetValue<int>(out var index) || index < 1 || rule["matcher"] is not JsonObject m ||
                Text(m["tag"]) is not { Length: > 0 } || m.ToJsonString().Contains('$'))
                throw new InvalidDataException($"{code}.meta.treacheryFight 需要 JSON 支援、正整数 index 和不含占位符的诡计 matcher");
        }
        if (meta.TryGetPropertyValue("classChangeDiscount", out var n))
        {
            require("hooks-v7", code + ".meta.classChangeDiscount");
            if (Text(card["type"]) != "investigator" || Text(card["kind"]) != "json" ||
                n is not JsonValue v || !v.TryGetValue<int>(out var amount) || amount is < 1 or > 99)
                throw new InvalidDataException($"{code}.meta.classChangeDiscount 需要 JSON 调查员和 1 到 99 的整数");
        }
        Visit(meta, code + ".meta");
    }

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

    static bool SharedUseType(string? type) => type is "Charge" or "Ammo" or "Secret" or "Supply" or "Evidence";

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
            case "onTreatCostsAsPaid":
                if (kind != "investigator" || h["matcher"] is not JsonObject { Count: 2 } self ||
                    Text(self["tag"]) != "InvestigatorWithId" || Text(self["contents"]) != "$id")
                    throw Bad("onTreatCostsAsPaid 需要 kind=investigator，matcher 用 InvestigatorWithId 和 $id 指向自身");
                Add("TreatCostsAsPaid");
                break;
            case "onSharePrintedUses":
                if (kind != "asset") throw Bad("onSharePrintedUses 需要 kind=asset，matcher 选择发动能力的支援");
                allowed.Add("useType");
                if (!SharedUseType(Text(h["useType"])))
                    throw Bad("useType 需要 Charge、Ammo、Secret、Supply 或 Evidence");
                Add("ScenarioModifierValue", new JsonArray("printedAbilityUses", h["useType"]!.DeepClone()));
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
