using System.Text.Json;
using System.Text.Json.Nodes;

namespace ArkhamUI;

//   - 自制卡（核心里的 C 卡、mod 卡）的卡号都是 ":前缀:编号"，ArkhamDB / arkham.build 不认；
//   - 导出牌组时，meta 的 "arkhamui_mods" 写上这副牌用到的 mod 包（包名、版本）；
//   - 导入时卡池里没有这些卡（mod 没装或关掉了），按 arkhamui_mods 说清缺哪个包；老文件没有它，就按卡号的前缀说。
public static class ModDecks
{
    public static bool Homebrew(string code) => code.Length > 2 && code[0] == ':' && code.IndexOf(':', 1) > 1;
    // ":pride:001" → ":pride:"
    public static string Prefix(string code) => Homebrew(code) ? code[..(code.IndexOf(':', 1) + 1)] : code;

    // 额外牌库的卡已在 slots。即便全是官方卡，也要标记自制调查员所属的包。
    public static IEnumerable<string> Codes(JsonNode? deck)
    {
        if (deck?["investigator_code"] is JsonValue v && v.TryGetValue<string>(out var codeId) && Homebrew(codeId))
            yield return codeId;
        foreach (var key in new[] { "slots", "sideSlots" })
            if (deck?[key] is JsonObject s) foreach (var (code, _) in s) yield return code;
    }

    // 这些卡号用到的 mod 包：[{"id", "version"}]，没有就是 null
    public static JsonArray? Used(IEnumerable<string> codes)
    {
        var packs = codes.Where(ModLoader.CardPacks.ContainsKey).Select(c => ModLoader.CardPacks[c]).Distinct()
            .OrderBy(p => p.Pack, StringComparer.Ordinal).ToList();
        if (packs.Count == 0) return null;
        return new JsonArray(packs.Select(p => (JsonNode)new JsonObject { ["id"] = p.Pack, ["version"] = p.Version }).ToArray());
    }

    // 导出：meta（文本）里写上 arkhamui_mods；返回这副牌有没有自制卡（要提示「只能导入诡镇奇谈」）
    public static bool MarkExport(JsonObject deck)
    {
        var codes = Codes(deck).ToList();
        JsonObject meta;
        try { meta = JsonNode.Parse(deck["meta"]?.ToString() is { Length: > 0 } m ? m : "{}") as JsonObject ?? new(); }
        catch (JsonException) { meta = new(); }
        meta.Remove("arkhamui_mods");
        if (Used(codes) is { } used) meta["arkhamui_mods"] = used;
        deck["meta"] = meta.ToJsonString();
        return codes.Any(Homebrew);
    }

    // 导入被拒（卡池里没有的卡）时说缺什么：牌组 meta 写了 arkhamui_mods 就按它说包名和版本，没写就按卡号前缀。
    // 不是自制卡（":前缀:" 以外的）返回 null，照旧说「本地卡池没有」
    public static string? Missing(string name, IReadOnlyList<string> codes, JsonNode? deck)
    {
        var homebrew = codes.Where(Homebrew).ToList();
        if (homebrew.Count == 0) return null;
        string sep = BuildDecks.ListSeparator;
        string shown = string.Join(sep, homebrew.Take(6));
        JsonNode? mods = null;
        try { if (deck?["meta"]?.ToString() is { Length: > 0 } m) mods = JsonNode.Parse(m)?["arkhamui_mods"]; }
        catch (JsonException) { }
        var named = (mods as JsonArray)?.OfType<JsonObject>()
            .Select(p => (Id: p["id"]?.ToString() ?? "", Version: p["version"]?.ToString() ?? ""))
            .Where(p => p.Id.Length > 0).ToList() ?? new();
        if (named.Count > 0)
            return Lang.T("{0}用到了没装上的 mod：{1}（卡牌：{2}）", name,
                string.Join(sep, named.Select(p => p.Version.Length > 0 ? Lang.T("{0}（版本 {1}）", p.Id, p.Version) : p.Id)), shown);
        return Lang.T("{0}用到了没装上的 mod 的卡牌（卡号以 {1} 开头）：{2}", name,
            string.Join(sep, homebrew.Select(Prefix).Distinct()), shown);
    }
}
