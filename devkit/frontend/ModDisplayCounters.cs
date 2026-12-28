using System.Text.Json;
using System.Text.Json.Nodes;

namespace ArkhamUI;

// A presentation-only projection. Never turn a modifier into a token or add it to UsesAll.
internal static class ModDisplayCounters
{
    internal sealed record Counter(string Key, string Label, int Value, string Icon);

    static JsonElement Field(JsonElement o, string name) =>
        o.ValueKind == JsonValueKind.Object && o.TryGetProperty(name, out var x) ? x : default;
    static string Text(JsonElement x) => x.ValueKind == JsonValueKind.String ? x.GetString()! : "";
    static bool Key(string s) => s.Length is > 0 and <= 64 && s.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_' or ':');
    static bool Plain(string s) => s.Length is > 0 and <= 48 && !string.IsNullOrWhiteSpace(s)
        && !s.Any(c => char.IsControl(c) || c is '[' or ']' or '\u2028' or '\u2029');
    static bool ValidLabel(JsonElement x)
    {
        if (x.ValueKind == JsonValueKind.Object)
            return x.EnumerateObject().All(p => (p.Name is "zh" or "en") && Plain(Text(p.Value)))
                && x.EnumerateObject().Any();
        string s = Text(x);
        if (!s.StartsWith('$')) return Plain(s);
        return s.StartsWith("$mod.", StringComparison.Ordinal) && s.Length <= 128
            && s.Split('.') is ["$mod", _, _, ..] && s[5..].Split('.').All(Key);
    }

    static string? Error(JsonElement x, bool template)
    {
        if (x.ValueKind != JsonValueKind.Object) return " 必须是对象";
        foreach (var p in x.EnumerateObject())
            if (p.Name is not ("key" or "label" or "icon" or "value" or "hideZero")) return "." + p.Name + " 未知字段";
        if (!Key(Text(Field(x, "key")))) return ".key 需要 1–64 位英文字母、数字或 ._:-";
        if (!ValidLabel(Field(x, "label"))) return ".label 需要短纯文本、$mod.包名.键 或 zh/en 对象";
        var v = Field(x, "value");
        if (!(v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out _))
            && !(template && Text(v) is { Length: > 1 and <= 65 } name && name[0] == '$'
                && name[1..].All(c => char.IsAsciiLetterOrDigit(c) || c == '_')))
            return ".value 需要 32 位整数或 $变量名";
        if (x.TryGetProperty("icon", out var icon) && Text(icon) is not
            ("doom" or "clue" or "resource" or "health" or "horror" or "ammo" or "charge" or "secret" or "supply" or "evidence"))
            return ".icon 需要受支持的内置图标名";
        if (x.TryGetProperty("hideZero", out var hide) && hide.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            return ".hideZero 需要布尔值";
        return null;
    }

    internal static void Validate(JsonNode? node, string path)
    {
        if (Error(JsonSerializer.SerializeToElement(node), true) is { } error)
            throw new InvalidDataException(path + error);
    }

    // Also validate resolved values, including effects supplied by Wasm or read from an older save.
    internal static List<Counter> Read(JsonElement asset, bool faceVisible, bool english, Func<string, string> localize)
    {
        var result = new List<Counter>();
        if (!faceVisible || Field(asset, "visible").ValueKind != JsonValueKind.True || Text(Field(asset, "cardCode")).Length == 0
            || Text(Field(Field(asset, "placement"), "tag")) is not ("InPlayArea" or "InThreatArea" or "AtLocation"
                or "AttachedToAsset" or "AttachedToEnemy" or "AttachedToLocation" or "AttachedToInvestigator"
                or "AttachedToAgenda" or "AttachedToAct" or "AttachedToTreachery")) return result;
        var mods = Field(asset, "modifiers");
        if (mods.ValueKind != JsonValueKind.Array) return result;
        foreach (var m in mods.EnumerateArray())
        {
            var t = Field(m, "type");
            if (Text(Field(t, "tag")) != "MetaModifier") continue;
            var data = Field(Field(t, "contents"), "displayCounter");
            if (data.ValueKind != JsonValueKind.Object || Error(data, false) is not null) continue;
            string key = Text(Field(data, "key"));
            int n = Field(data, "value").GetInt32();
            if ((n == 0 && Field(data, "hideZero").ValueKind != JsonValueKind.False) || result.Any(x => x.Key == key)) continue;
            var label = Field(data, "label");
            string name = Text(label);
            if (label.ValueKind == JsonValueKind.Object)
                name = Text(Field(label, english ? "en" : "zh")) is { Length: > 0 } preferred
                    ? preferred : Text(Field(label, english ? "zh" : "en"));
            else if (name.StartsWith('$'))
            {
                string translated = localize(name);
                name = translated == name || !Plain(translated) ? key : translated;
            }
            string icon = Text(Field(data, "icon")) switch
            {
                "" => "resource",
                "ammo" or "charge" or "secret" or "supply" or "evidence" => "use-" + Text(Field(data, "icon")),
                var kind => kind
            };
            result.Add(new(key, name, n, icon));
            if (result.Count == 4) break;
        }
        return result;
    }
}
