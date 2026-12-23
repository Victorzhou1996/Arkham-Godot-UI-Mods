using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace ArkhamUI;

// Static, portable BuildQL for deck eligibility. No player state, UI language or script evaluation.
// Parse the whole query (including short-circuited branches) before examining any card.
internal static class ModBuildQuery
{
    public static Func<JsonObject, bool> Compile(string query) => new Parser(query).Parse();

    // Customizable cards (hooks-v5): which upgrade boxes make the card match once every mark of the box is filled.
    // The box's wording counts as text on the card from then on, never before. Empty when the unmarked card matches already.
    public static int[] CustomizedMatches(Func<JsonObject, bool> matches, JsonObject card)
    {
        if (card["customization_options"] is not JsonArray { Count: > 0 } options) return [];
        // Lines go by box number. A translation that dropped a line would name the wrong box, so it is left out.
        string[] Lines(string key) => (Str(card[key]) ?? "").Split('\n') is var lines && lines.Length == options.Count ? lines : [];
        var sources = new[]
        {
            (Face: "text", Change: Lines("customization_change"), Sheet: Lines("customization_text")),
            (Face: "real_text", Change: Lines("real_customization_change"), Sheet: Lines("real_customization_text"))
        };
        var found = new List<int>();
        for (int i = 0; i < options.Count; i++)
        {
            var filled = card.DeepClone().AsObject();
            foreach (var (face, change, sheet) in sources)
                filled[face] = string.Join('\n', new[] { Str(card[face]), change.ElementAtOrDefault(i), sheet.ElementAtOrDefault(i) }
                    .Where(s => !string.IsNullOrWhiteSpace(s)));
            if (matches(filled)) found.Add(i);
        }
        return [.. found];
    }

    enum Kind { String, Multi, Text, Number, Icons, Boolean }
    sealed record Field(Kind Kind, params string[] Keys);

    static readonly Dictionary<string, Field> Fields = new(StringComparer.OrdinalIgnoreCase)
    {
        ["type"] = new(Kind.String, "type_code"),
        ["subtype"] = new(Kind.String, "subtype_code"),
        ["faction"] = new(Kind.String, "faction_code", "faction2_code", "faction3_code"),
        ["trait"] = new(Kind.Multi, "traits", "real_traits"),
        ["slot"] = new(Kind.Multi, "slot", "real_slot"),
        ["text"] = new(Kind.Text, "text", "real_text", "back_text", "real_back_text"),
        ["name"] = new(Kind.String, "name", "real_name"),
        ["id"] = new(Kind.String, "code"),
        ["pack"] = new(Kind.String, "pack_code"),
        ["combat"] = new(Kind.Icons, "skill_combat"),
        ["agility"] = new(Kind.Icons, "skill_agility"),
        ["willpower"] = new(Kind.Icons, "skill_willpower"),
        ["intellect"] = new(Kind.Icons, "skill_intellect"),
        ["wild"] = new(Kind.Icons, "skill_wild"),
        ["level"] = new(Kind.Number, "xp"),
        ["cost"] = new(Kind.Number, "cost"),
        ["health"] = new(Kind.Number, "health"),
        ["sanity"] = new(Kind.Number, "sanity"),
        ["deck_limit"] = new(Kind.Number, "deck_limit"),
        ["heals_horror"] = new(Kind.Boolean, "hh"),
        ["hh"] = new(Kind.Boolean, "hh"),
        ["heals_damage"] = new(Kind.Boolean, "hd"),
        ["hd"] = new(Kind.Boolean, "hd"),
        ["permanent"] = new(Kind.Boolean, "permanent"),
        ["unique"] = new(Kind.Boolean, "is_unique"),
        ["myriad"] = new(Kind.Boolean, "myriad"),
        ["exceptional"] = new(Kind.Boolean, "exceptional"),
        ["multiclass"] = new(Kind.Boolean, "multiclass")
    };

    static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    static IEnumerable<string> Strings(JsonObject card, Field field)
    {
        foreach (string key in field.Keys)
        {
            string? value = Str(card[key]);
            if (string.IsNullOrWhiteSpace(value)) continue;
            if (field.Kind == Kind.Multi)
            {
                foreach (var part in value.Split('.', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                    yield return part;
            }
            else yield return value;
        }
    }

    static bool Boolean(JsonObject card, string key) => key switch
    {
        "multiclass" => Str(card["faction2_code"]) is { Length: > 0 } || Str(card["faction3_code"]) is { Length: > 0 },
        "hh" or "hd" => card["tags"] is JsonArray tags ? tags.Any(t => Str(t) == key)
            : Heals(Str(card["real_text"]) ?? Str(card["text"]), key)
              || Heals(Str(card["real_back_text"]) ?? Str(card["back_text"]), key),
        _ => card[key] is JsonValue v && v.TryGetValue<bool>(out var b) && b
    };

    // Same sentence rule as Native/DeckBuild/Validate.hs fallbackTags, separately for each face.
    static bool Heals(string? text, string key)
    {
        if (text == null) return false;
        string token = key == "hh" ? "horror" : "damage";
        foreach (var sentence in text.Split('.', '!', '?'))
        {
            int end = sentence.LastIndexOf(token, StringComparison.Ordinal);
            for (int i = 0; i + 4 <= end; i++)
            {
                if (!sentence.AsSpan(i, 4).SequenceEqual("Heal") && !sentence.AsSpan(i, 4).SequenceEqual("heal")) continue;
                var after = sentence.AsSpan(i + 4);
                if (!after.StartsWith("ed") && !after.StartsWith("th") && !after.StartsWith(" in excess of")) return true;
            }
        }
        return false;
    }

    static int? Number(JsonObject card, Field field)
    {
        if (card[field.Keys[0]] is JsonValue v && v.TryGetValue<int>(out int n)) return n;
        return field.Kind == Kind.Icons ? 0 : null;
    }

    // BuildQL loose match: ordered words, at most 20 characters between words on one line.
    // Keep all reachable word ends to avoid both greedy false negatives and recursive backtracking.
    static bool LooseMatch(string value, string[] words)
    {
        const StringComparison comparison = StringComparison.OrdinalIgnoreCase;
        if (words.Length == 1) return value.Contains(words[0], comparison);
        List<int>? ends = null;
        foreach (var word in words)
        {
            var next = new List<int>();
            int prev = 0;
            for (int i = value.IndexOf(word, comparison); i >= 0; i = value.IndexOf(word, i + 1, comparison))
            {
                if (ends != null)
                {
                    while (prev < ends.Count && ends[prev] < i - 20) prev++;
                    if (prev == ends.Count) break;
                    while (prev + 1 < ends.Count && ends[prev + 1] <= i) prev++;
                    if (ends[prev] > i || value.AsSpan(ends[prev], i - ends[prev]).IndexOfAny('\r', '\n') >= 0) continue;
                }
                next.Add(i + word.Length);
            }
            if (next.Count == 0) return false;
            ends = next;
        }
        return true;
    }

    sealed class Parser(string source)
    {
        static readonly string[] Operators = ["!==", "!??", "==", "!=", "??", "!?", "<=", ">=", "<", ">", "=", "?"];
        int pos, comparisons;
        char Current => pos < source.Length ? source[pos] : '\0';
        InvalidDataException Error(string reason, int? offset = null) =>
            new($"BuildQL 第 {(offset ?? pos) + 1} 个字符，{reason}");

        public Func<JsonObject, bool> Parse()
        {
            if (source.Length > 2048) throw Error("查询超过 2048 个字符", 2048);
            var result = Or(0);
            Space();
            if (pos != source.Length) throw Error("多余的内容，条件间请用 & 或 |");
            return result;
        }

        void Space() { while (char.IsWhiteSpace(Current)) pos++; }
        bool Take(string token)
        {
            Space();
            if (!source.AsSpan(pos).StartsWith(token, StringComparison.Ordinal)) return false;
            pos += token.Length;
            return true;
        }

        Func<JsonObject, bool> Or(int depth)
        {
            var left = And(depth);
            while (Take("|"))
            {
                var previous = left;
                var right = And(depth);
                left = c => previous(c) || right(c);
            }
            return left;
        }

        Func<JsonObject, bool> And(int depth)
        {
            var left = Atom(depth);
            while (Take("&"))
            {
                var previous = left;
                var right = Atom(depth);
                left = c => previous(c) && right(c);
            }
            return left;
        }

        Func<JsonObject, bool> Atom(int depth)
        {
            if (Take("("))
            {
                if (depth == 16) throw Error("括号最多嵌套 16 层");
                var group = Or(depth + 1);
                if (!Take(")")) throw Error("缺少右括号 )");
                return group;
            }
            if (++comparisons > 32) throw Error("最多允许 32 项条件");
            int start = pos;
            while (char.IsAsciiLetterOrDigit(Current) || Current == '_') pos++;
            if (start == pos) throw Error("需要卡牌字段名");
            string name = source[start..pos];
            if (!Fields.TryGetValue(name, out var field)) throw Error($"不支持字段 {name}", start);
            string op = Operators.FirstOrDefault(Take) ?? throw Error("需要比较运算符");
            bool numeric = field.Kind is Kind.Number or Kind.Icons;
            bool ordered = op[0] is '<' or '>';
            if (ordered && !numeric) throw Error($"字段 {name} 不能比较大小", start);
            bool list = op.EndsWith('?');
            if (list && !Take("[")) throw Error("列表前需要 [");
            var tests = new List<Func<JsonObject, bool>>();
            do
            {
                Space();
                if (tests.Count == 32) throw Error("列表最多允许 32 个值");
                if (Take("null"))
                {
                    if (ordered || field.Kind == Kind.Boolean) throw Error("此条件不接受 null", pos - 4);
                    tests.Add(numeric ? c => Number(c, field) == null : c => !Strings(c, field).Any());
                }
                else if (numeric)
                {
                    int at = pos;
                    if (Current == '-') pos++;
                    while (char.IsAsciiDigit(Current)) pos++;
                    if (!int.TryParse(source.AsSpan(at, pos - at), NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture, out int value)) throw Error("需要整数", at);
                    tests.Add(c => op switch
                    {
                        ">" => Number(c, field) > value, ">=" => Number(c, field) >= value,
                        "<" => Number(c, field) < value, "<=" => Number(c, field) <= value,
                        _ => Number(c, field) == value
                    });
                }
                else if (field.Kind == Kind.Boolean)
                {
                    bool value = Take("true") ? true : Take("false") ? false : throw Error("需要 true 或 false");
                    tests.Add(c => Boolean(c, field.Keys[0]) == value);
                }
                else
                {
                    string literal = Quoted();
                    bool exact = op.EndsWith("==", StringComparison.Ordinal) || op.EndsWith("??", StringComparison.Ordinal);
                    var words = literal.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                    tests.Add(c => Strings(c, field).Any(s => !exact ? LooseMatch(s, words)
                        : field.Kind == Kind.Text ? s.Contains(literal, StringComparison.OrdinalIgnoreCase)
                        : s.Equals(literal, StringComparison.OrdinalIgnoreCase)));
                }
            } while (list && Take(","));
            if (list && !Take("]")) throw Error("列表需要逗号或 ]");
            bool negative = op.StartsWith('!');
            return c => tests.Any(test => test(c)) != negative;
        }

        string Quoted()
        {
            char quote = Current;
            if (quote is not ('\'' or '"')) throw Error("需要单引号或双引号字符串，不支持正则表达式和字段引用");
            pos++;
            var value = new StringBuilder();
            while (pos < source.Length)
            {
                char ch = source[pos++];
                if (ch == quote)
                {
                    if (string.IsNullOrWhiteSpace(value.ToString())) throw Error("字符串不能为空，请用 null 匹配空字段");
                    return value.ToString();
                }
                if (ch == '\\')
                {
                    if (Current != quote && Current != '\\') throw Error("只允许转义引号和反斜杠");
                    ch = source[pos++];
                }
                if (char.IsControl(ch)) throw Error("字符串不能包含控制字符", pos - 1);
                if (value.Length == 256) throw Error("字符串最多允许 256 个字符", pos - 1);
                value.Append(ch);
            }
            throw Error("未闭合的字符串");
        }
    }
}
