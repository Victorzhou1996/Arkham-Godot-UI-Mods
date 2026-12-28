using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Reflection;
using Jint;

namespace ArkhamUI;

/// <summary>
/// mod 卡（2026-12-10 起，docs/CARD-SCRIPT-HOOKS.md §9）：新卡像 mod 一样外挂在规则核心外面。
/// 一个 mod 一个文件夹 <c>&lt;assets&gt;/mods/&lt;包名&gt;/</c>：manifest.json（卡面、组牌目录条目、前端卡表条目）+ 每张卡一个 js。
/// 启动时（创建 PrototypeBackend 之前）读进来：卡面交给核心登记（ModCards.PackRequestJson），
/// 前端卡表条目放在 <see cref="Fronts"/>（由 Services 并进 CoreCatalog）；核心问到 mod 卡号时调 <see cref="Run"/>，
/// 用 Jint 跑那张卡的 run(event, facts)。不依赖 Godot，测试程序可以直接编进去用（worktrees/script-cards/harness）。
///
/// 检修用：
/// - 开关：&lt;data&gt;/mods.json 的 "disabled": ["包名"] 关掉某个包；
/// - 跟踪日志：mods.json 的 "trace": true，每次核心问 mod 卡都在日志里记一行（MOD 卡号 事件 事实 → 指令 用时）；
/// - 出错隔离：脚本报错 / 超出语句上限 / 返回值不对时，这一步不执行任何指令，日志记 MOD ERROR（卡号、事件、事实、行号）。
///   联机两边跑同一份脚本，出错的结果也一样。
///
/// 脚本规矩（联机锁步、撤回、读档都靠它）：纯函数，只用整数；不准用 Math.random、Date；
/// 每次调用都是新的 Jint 引擎，全局变量留不到下一次；语句数有上限（不用超时，超时在不同机器上触发时机不同）。
/// </summary>
public static class ModLoader
{
    /// <summary>脚本 API 版本（游戏这边：前导常量 EV / FACT / OP / SLOT / SKILL 和公用函数库认得的）。
    /// 和 rules-work/.../cbits/ext/ext_cards.h 的编号一致，只能追加。升版本的做法见 docs/CARD-SCRIPT-HOOKS.md §11.5。
    /// 2 = 通用口子：包里带 .wasm（manifest 的 "wasm"），规则由核心里的 wasm 运行器 + 函数库 ahstd.wasm 执行。</summary>
    public const int ApiVersion = 2;
    /// <summary>这次能用的 mod 接口版本：游戏（<see cref="ApiVersion"/>）和规则核心（runtime/core.json 的 "modApi"，没写 = 1）里小的那个。
    /// 核心的新指令只随整包发，游戏代码和 mod 可以走热更新，所以要看核心认不认得。</summary>
    public static int UsableApi { get; private set; } = ApiVersion;
    static int coreApi = 1;
    internal static IReadOnlySet<string> CoreFeatures { get; set; } = new HashSet<string>();

    const string Prelude = """
        "use strict";
        const EV = Object.freeze({ ENTER_PLAY: 1, ABILITIES: 2, MODIFIERS: 3, USE_ABILITY: 4, PASSED: 5 });
        const FACT = Object.freeze({ ABILITY: 0, ARCANE_FILLED: 1, DECK_SIZE: 2 });
        const OP = Object.freeze({ ADD_SLOT: 1, FIGHT_ABILITY: 2, SKILL_MOD: 3, DAMAGE_MOD: 4, BEGIN_FIGHT: 5, MAY_PLACE_TOP_AS_PROXY: 6 });
        const SLOT = Object.freeze({ HAND: 1, ARCANE: 2, ACCESSORY: 3, BODY: 4, ALLY: 5, TAROT: 6 });
        const SKILL = Object.freeze({ WILLPOWER: 1, INTELLECT: 2, COMBAT: 3, AGILITY: 4 });
        Math.random = function () { throw new Error("Math.random is not allowed in mod cards: every machine must get the same result"); };
        Date = undefined;
        """;

    // ScriptPath / Source：开发版热重载（WatchForEdits）比对文件内容用
    sealed record ModCard(string Code, string Pack, string ScriptFile, string ScriptPath, string Source, Prepared<Acornima.Ast.Script> Script, bool UsesLib);

    static readonly object gate = new();
    static readonly Dictionary<string, ModCard> cards = new(StringComparer.Ordinal);
    static readonly Dictionary<string, int[]> cache = new(StringComparer.Ordinal);
    static Prepared<Acornima.Ast.Script>? prelude;
    // 公用函数库：<mods>/_lib/card-lib.js。
    // manifest 写了 "lib": true 的包，每张卡的脚本前先跑它；它的内容算进这个包的哈希（mod 集合 id），没用它的包不受影响。
    const string LibFile = "_lib/card-lib.js";
    /// <summary>通用口子的函数库（api 2 的包都用它把指令翻成引擎的 JSON），只用游戏自带的。</summary>
    const string StdlibFile = "ahstd.wasm";
    static Prepared<Acornima.Ast.Script>? lib;
    static string? libSource, libSha;
    static readonly Prepared<Acornima.Ast.Script> runName = Engine.PrepareScript("run", "mod-run.js");
    static string? modRoot;
    // 装上的包：manifest.json 的路径 → 启动时的内容（manifest 改了要重启才生效，热重载只提示）
    static readonly Dictionary<string, string> manifests = new(StringComparer.Ordinal);
    // 装上的包：包名 → 文件夹（脚本单测找 tests/unit.json 用）
    static readonly Dictionary<string, string> packDirs = new(StringComparer.Ordinal);

    /// <summary>这次启动装上的 mod 包（包名 版本）。</summary>
    public static readonly List<string> Loaded = new();
    /// <summary>关掉的 mod 包。</summary>
    public static readonly List<string> Disabled = new();
    /// <summary>读包和运行时的错误（最近 200 条）。</summary>
    public static readonly List<string> Errors = new();
    /// <summary>mod 卡的前端卡表条目（同 pride-cards.json 的格式），按卡号。</summary>
    public static readonly Dictionary<string, JsonElement> Fronts = new(StringComparer.Ordinal);
    /// <summary>mod 卡的卡图文件（mod 文件夹里的原图），按卡号。</summary>
    public static readonly Dictionary<string, string> Arts = new(StringComparer.Ordinal);
    /// <summary>mod 卡的组牌条目（同 build-data/cards-zh-cn.json 的格式，JSON 文本）：组牌工坊的规则引擎启动时并进卡表。
    /// 只有带 "catalog" 的卡（能放进牌组的）才有。</summary>
    public static readonly List<string> Builds = new();

    /// <summary>mod 包里的剧本（manifest 的 "scenarios"）：交给核心登记，也列进选剧本的列表（Campaigns，「mod 剧本」）。
    /// Key = 剧本文字用的 locale 段（同名官方剧本的 key，混沌标记说明等照用）；Cover = art-cover 里的封面名。</summary>
    public sealed record ModCampaign(string NameZh, string NameEn, string[] Chapters, Dictionary<string, string[]> Routes);
    public sealed record ModScenario(string Code, string Key, string NameZh, string NameEn, string Cover, string Pack, ModCampaign? Campaign = null);
    public static readonly List<ModScenario> Scenarios = new();
    /// <summary>mod 剧本自带的结局图（2026-12-16，睡谷「需要有专用的结局图」）：剧本里写
    /// "endings": {"resolution1": "art/ending-1.webp", ...}。键是结局文字的 locale 段（mod.&lt;包&gt;.scenario.resolutions.resolution1）
    /// 和「剧本卡号|resolution1」两种，值是包里的文件全路径。没写就照旧。</summary>
    public static readonly Dictionary<string, string> Endings = new(StringComparer.Ordinal);
    /// <summary>mod 自带的文字（包里的 text.json：{"子键": {"zh": …, "en": …}}），Services 挂到文字表的 mod.&lt;包名&gt;.子键 下；
    /// 卡、剧本里写 "$mod.&lt;包名&gt;.子键" 引用（docs：side-session-notes slh-text-keys.md）</summary>
    public static readonly Dictionary<string, JsonObject> Texts = new(StringComparer.Ordinal);

    // manifest 里的文字可以只写一种，也可以写 {"zh": …, "en": …}（slh 包这样写）
    internal static string Text(JsonNode? n) => n switch
    {
        JsonValue v when v.TryGetValue<string>(out var s) => s,
        JsonObject o => (string?)(Lang.En ? o["en"] ?? o["zh"] : o["zh"] ?? o["en"]) ?? "",
        _ => "",
    };

    /// <summary>组牌数据的 metadata 补上 mod 卡用到、官方没有的系列（pack_code），归到「Mod」循环。
    /// arkham.build 按 pack_code 找循环，找不到就抛错，整个牌组工坊都载不起来。</summary>
    /// <summary>卡面上的检定图标（front 的 skill_willpower … skill_wild），给没写顶层 "skills" 的 mod 卡用：幻梦之力 27 张只在 front 里写了，
    /// 小卡、手牌上就没有检定符号。顺序同 *-costs.json。</summary>
    static string[] FrontSkills(JsonObject? front)
    {
        if (front is null) return Array.Empty<string>();
        var skills = new List<string>();
        foreach (var s in new[] { "willpower", "intellect", "combat", "agility", "wild" })
            if (front["skill_" + s] is JsonValue v && v.TryGetValue<int>(out int n)) for (int i = 0; i < n; i++) skills.Add(s);
        return skills.ToArray();
    }
    public static string MetadataWithModPacks(string metadata)
    {
        if (Builds.Count == 0) return metadata;
        var root = System.Text.Json.Nodes.JsonNode.Parse(metadata.TrimStart('\uFEFF'))!.AsObject();
        if (root["data"] is not JsonObject data || data["pack"] is not JsonArray packs || data["cycle"] is not JsonArray cycles) return metadata;
        var known = new HashSet<string>(packs.Select(p => (string?)p?["code"] ?? ""), StringComparer.Ordinal);
        bool added = false;
        foreach (var entry in Builds)
        {
            var card = System.Text.Json.Nodes.JsonNode.Parse(entry);
            string pack = (string?)card?["pack_code"] ?? "";
            if (pack.Length == 0 || !known.Add(pack)) continue;
            // 筛选里显示 mod 的名字（manifest 的 name，如「幻梦之力」），不显示包名 pod
            string display = PackDisplayName(pack, (string?)card?["code"]);
            packs.Add(new JsonObject
            {
                ["code"] = pack, ["cycle_code"] = "mods", ["position"] = 900 + packs.Count, ["name"] = display, ["real_name"] = display,
                ["type"] = "promo", ["chapter"] = 1, ["date_release"] = "2026-12-14T00:00:00.000Z", ["size"] = 1,
                ["reprint_type"] = null, ["reprint_packs"] = null,
            });
            added = true;
        }
        if (!added) return metadata;
        if (!cycles.Any(c => (string?)c?["code"] == "mods"))
            cycles.Add(new JsonObject { ["code"] = "mods", ["position"] = 999, ["name"] = "Mod", ["real_name"] = "Mod" });
        return root.ToJsonString();
    }
    /// <summary>一个 mod 系列（pack_code）在筛选里显示的名字：它所属 mod 包的 manifest name；没写就用包名。</summary>
    static string PackDisplayName(string pack, string? cardCode)
    {
        string id = cardCode is not null && CardPacks.TryGetValue(cardCode, out var cp) ? cp.Pack : pack;
        var info = Packs.FirstOrDefault(p => p.Id == id) ?? Packs.FirstOrDefault(p => p.Id == pack);
        return info is { Name.Length: > 0 } ? info.Name : pack;
    }
    /// <summary>mod 卡的费用和技能图标（同 data/*-costs.json），牌桌上的费用圆标用，按卡号。</summary>
    public static readonly Dictionary<string, (int? Cost, string[] Skills)> Costs = new(StringComparer.Ordinal);
    /// <summary>mod 卡的 AI 提示，按卡号：字段同 AiKnow.CardFact
    /// （evidence/ai/model/card-facts.json 的格式）。类型、阵营、等级、费用、槽位、技能图标、生命、理智从卡面推出来，
    /// 包里 ai.json 的 "cards" 按卡号补上 AI 自己要的（category、wCombat / wDamage / wSkill、uses、fast、play），同名的以 ai.json 为准。
    /// ai.json 不算进 mod 集合 id（只影响 AI 怎么打，不影响规则），调 AI 不会让存档对不上。
    /// 能放进牌组的卡（带 catalog）和 ai.json 里写了的卡才有。Services 交给 AiKnow.AddModFact。</summary>
    public static readonly Dictionary<string, JsonObject> AiHints = new(StringComparer.Ordinal);
    /// <summary>mod 卡属于哪个包（包名、版本），按卡号：导出牌组时写进 meta 的 arkhamui_mods，导入缺 mod 时说清缺哪个
    /// 。</summary>
    public static readonly Dictionary<string, (string Pack, string Version)> CardPacks = new(StringComparer.Ordinal);
    /// <summary>一个 mod 包这次启动的情况（设置里的 mod 页面列出来）。State：on 装上了、off 关掉了、dev 只在开发版装、incompatible 不兼容已停用、error 出错（Error 是原因）。
    /// User：玩家自己装的（&lt;数据目录&gt;/mods，电脑版侧载，docs/MODDING-PLAN.md §8.5）；否则是游戏自带的。
    /// Sha：规则指纹（<see cref="RuleSha"/>）；Name：manifest 的 name（设置里显示，没写就显示包名）。</summary>
    public sealed record PackInfo(string Id, string Version, string Dir, bool User, int Cards, string About, string State, string? Error, string Sha = "", string Name = "", bool Dev = false);
    public static readonly List<PackInfo> Packs = new();

    /// <summary>mod 卡的前端效果：什么时候播哪个**现成**效果、
    /// 哪个音效。mod 不带前端代码，只能从下面几种里选。按卡号 → 时机。</summary>
    public sealed record ModFx(string Effect, string Color, string Text, string? Cue, string? SoundFile);
    public static readonly Dictionary<string, Dictionary<string, ModFx>> Fx = new(StringComparer.Ordinal);
    /// <summary>调查员头像里脸的中心（占图宽、图高的比例）：牌桌左下角的横条按它裁。作者写 portraitFocus: [x, y]，不写按竖版半身像的常见位置。</summary>
    public static readonly Dictionary<string, (float X, float Y)> PortraitFocus = new(StringComparer.Ordinal);
    public static readonly string[] FxTriggers = { "enter", "leave", "exhaust", "ready", "ability" };
    public static readonly string[] FxEffects = { "pulse", "ripple", "motes", "caption", "none" };
    const long FxSoundMax = 1 << 20;   // 一个音效文件最多 1 MB

    // 一张卡的 "fx"：不认识的时机、效果、出界的音效文件跳过并记一行，不让整个包装不上
    static Dictionary<string, ModFx> ParseFx(JsonObject node, string dir, string code)
    {
        var result = new Dictionary<string, ModFx>(StringComparer.Ordinal);
        string root = Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        foreach (var (trigger, value) in node)
        {
            if (Array.IndexOf(FxTriggers, trigger) < 0 || value is not JsonObject step) { log("MOD FX skipped " + code + " " + trigger + ": unknown trigger"); continue; }
            string effect = (string?)step["effect"] ?? "pulse";
            if (Array.IndexOf(FxEffects, effect) < 0) { log("MOD FX skipped " + code + " " + trigger + ": unknown effect " + effect); continue; }
            string color = (string?)step["color"] ?? "gold";
            string text = Text(step["text"]);
            if (text.Length > 12) text = text[..12];
            string? cue = null, file = null;
            if ((string?)step["sound"] is { Length: > 0 } sound)
            {
                if (sound.Contains('/') || sound.Contains('.'))
                {
                    string full = Path.GetFullPath(Path.Combine(dir, sound));
                    string ext = Path.GetExtension(full).ToLowerInvariant();
                    if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase) || ext is not (".ogg" or ".wav") || !File.Exists(full) || new FileInfo(full).Length > FxSoundMax)
                        log("MOD FX sound skipped " + code + " " + trigger + ": " + sound + " (inside the pack, .ogg/.wav, up to 1 MB)");
                    else file = full;
                }
                else cue = sound;
            }
            result[trigger] = new ModFx(effect, color, text, cue, file);
        }
        return result;
    }
    /// <summary>玩家装 mod 的文件夹（电脑版侧载）；没有侧载为 null。</summary>
    public static string? UserRoot { get; private set; }
    /// <summary>&lt;数据目录&gt;/mods.json（开关、卸载）。</summary>
    public static string? SettingsFile { get; private set; }
    public static bool Trace { get; private set; }
    /// <summary>给玩家看的提示（文字、是不是错误）：开发版热重载、开发版的 MOD ERROR。可能在核心线程或文件监视线程上发出。</summary>
    public static event Action<string, bool>? Notice;

    // 宿主的 mod 入口（Arkham.NativeHost.ModCards）。用反射找：手机版的宿主还没有它，游戏照样能编，只是不装 mod。
    static readonly Type? host = typeof(DeveloperHost);
    static object? HostValue(string name) => host?.GetProperty(name, BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
    /// <summary>核心登记成功后的 mod 集合 id；没有 mod、登记失败或宿主不支持为 null。核心工作线程启动以后才有值。</summary>
    public static string? ModSetId => HostValue("ModSetId") as string;
    /// <summary>核心登记 mod 包失败的原因；成功为 null。</summary>
    public static string? RegisterError => HostValue("RegisterError") as string;
    static Action<string> log = _ => { };

    /// <summary>读 mod 文件夹，设好 ModCards。在创建 PrototypeBackend 之前调用一次。</summary>
    /// <param name="root">mod 文件夹的上一级（&lt;assets&gt;/mods）</param>
    /// <param name="settingsFile">&lt;data&gt;/mods.json：{"disabled": ["包名"], "trace": true}，没有就用默认</param>
    /// <param name="dev">开发版：装 manifest 里 "dev": true 的测试包</param>
    /// <param name="logLine">日志输出（游戏里是 GD.Print）</param>
    /// <param name="knownCard">前端卡表里已有这个卡号（不准重名）</param>
    /// <param name="coreModApi">规则核心认得的 mod 接口版本（runtime/core.json 的 "modApi"，没写 = 1）</param>
    /// <param name="userRoot">玩家装 mod 的文件夹（电脑版侧载：&lt;数据目录&gt;/mods）；null = 不读。包名不能和游戏自带的重复</param>
    /// <param name="printedCards">Base card catalog before adding any mods, for printedTextContains.</param>
    public static void Load(string root, string? settingsFile, bool dev, Action<string> logLine, Func<string, bool> knownCard, int coreModApi = 1, string? userRoot = null,
        IReadOnlyDictionary<string, JsonElement>? printedCards = null, IReadOnlySet<string>? features = null,
        string? buildCardsFile = null)
    {
        log = logLine;
        CoreFeatures = features ?? new HashSet<string>();
        var pool = new Lazy<JsonArray>(() => ModRulesV1.Printings(buildCardsFile ??
            Path.Combine(root, "..", "build-data", "cards-zh-cn.json")));
        coreApi = coreModApi;
        UsableApi = Math.Min(ApiVersion, coreModApi);
        UserRoot = userRoot;
        SettingsFile = settingsFile;
        // 设置里卸载的包：上次运行时只记下，这次启动、读包之前再删（运行中卡图等文件还在用）
        if (userRoot is not null) ModInstall.ApplyRemovals(userRoot, settingsFile, Error);
        bool builtIn = Directory.Exists(root), user = userRoot is not null && Directory.Exists(userRoot);
        if (!builtIn && !user) return;
        if (builtIn) modRoot = root;
        var disabled = new HashSet<string>(StringComparer.Ordinal);
        if (settingsFile is not null && File.Exists(settingsFile))
        {
            try
            {
                var settings = JsonNode.Parse(File.ReadAllText(settingsFile))!.AsObject();
                foreach (var id in settings["disabled"]?.AsArray() ?? new JsonArray()) if ((string?)id is { } s) disabled.Add(s);
                Trace = (bool?)settings["trace"] == true;
            }
            catch (Exception e) { Error("mods.json: " + e.Message); }
        }
        prelude = Engine.PrepareScript(Prelude, "mod-prelude.js");
        string libPath = Path.Combine(root, LibFile);   // 公用函数库只用游戏自带的（玩家装的包也用它）
        if (File.Exists(libPath))
        {
            try
            {
                libSource = File.ReadAllText(libPath);
                lib = Engine.PrepareScript(libSource, LibFile);
                libSha = Sha256Hex(Encoding.UTF8.GetBytes(libSource));
            }
            catch (Exception e) { lib = null; libSource = libSha = null; Error(LibFile + ": " + Describe(e)); }
        }
        var packs = new JsonArray();
        var dirs = (builtIn ? Directory.GetDirectories(root).OrderBy(d => d, StringComparer.Ordinal).Select(d => (Dir: d, User: false)) : Enumerable.Empty<(string Dir, bool User)>())
            .Concat(user ? Directory.GetDirectories(userRoot!).Where(d => !Path.GetFileName(d).StartsWith('.')).OrderBy(d => d, StringComparer.Ordinal).Select(d => (Dir: d, User: true)) : Enumerable.Empty<(string Dir, bool User)>());
        foreach (var (dir, isUser) in dirs)
        {
            try { LoadPack(dir, disabled, dev, packs, knownCard, isUser, printedCards, pool); }
            catch (Exception e)
            {
                Error(Path.GetFileName(dir) + ": " + e.Message);
                var (id, version, count, about) = ModInstall.Peek(dir);
                Packs.Add(new PackInfo(id ?? Path.GetFileName(dir), version, dir, isUser, count, about, "error", e.Message));
            }
        }
        if (packs.Count == 0) return;
        if (host is null)
        {
            Error("this rules host has no mod support; mod cards are off");
            cards.Clear(); Fronts.Clear(); Arts.Clear(); Fx.Clear(); PortraitFocus.Clear(); Builds.Clear(); Costs.Clear(); AiHints.Clear(); CardPacks.Clear(); Endings.Clear();
            for (int i = 0; i < Packs.Count; i++) if (Packs[i].State == "on") Packs[i] = Packs[i] with { State = "error", Error = "this rules host has no mod support" };
            return;
        }
        host.GetProperty("Runner")!.SetValue(null, (Func<string, int, int[], int[]?>)Run);
        var request = new JsonObject { ["packs"] = packs };
        // api 2 的包要函数库：游戏自带的 <assets>/mods/ahstd.wasm
        if (packs.Any(p => p?["wasm"] is not null && ((int?)p["api"] ?? 1) >= 2))
        {
            string stdlib = Path.Combine(root, StdlibFile);
            if (File.Exists(stdlib)) request["stdlib"] = Convert.ToHexString(File.ReadAllBytes(stdlib)).ToLowerInvariant();
            else Error(StdlibFile + " is missing: api 2 mods will not load");
        }
        host.GetProperty("PackRequestJson")!.SetValue(null, JsonSerializer.SerializeToUtf8Bytes(request));
        log("MOD loaded " + string.Join(", ", Loaded) + (Disabled.Count > 0 ? "; off " + string.Join(", ", Disabled) : "") + (Trace ? "; trace on" : ""));
    }

    // 核心只能登记一整套包。按 Arkham.External.Mod 的 parseCard / parseCardType
    // 在安装预览和启动时先逐包检查，拒绝的包不能写入前端卡表或登记请求。
    internal static string? Incompatible(JsonObject manifest, Lazy<JsonArray>? pool = null)
    {
        // Installation previews validate a copy. Loading expands before BuildEntry and RuleSha.
        try { manifest = ModRulesV1.Prepare(manifest, CoreFeatures, pool); }
        catch (InvalidDataException error) { return error.Message; }
        var codes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in manifest["cards"]?.AsArray() ?? new JsonArray())
        {
            if (node is not JsonObject card || (string?)card["code"] is not { Length: > 0 } code
                || (string?)card["name"] is null) return Lang.T("卡牌缺少卡号或名称");
            if (!codes.Add(code)) return Lang.T("卡号“{0}”和已有的卡重复", code);
            if (card.ContainsKey("unlimitedCopies") &&
                (card["unlimitedCopies"] is not JsonValue flag || !flag.TryGetValue<bool>(out bool unlimited)
                 || unlimited && (card["front"] is not JsonObject || card["catalog"] is not JsonObject catalog
                    || (string?)catalog["type_code"] is not ("asset" or "event" or "skill")
                    || catalog["xp"] is not JsonValue xp || !xp.TryGetValue<int>(out int level) || level < 0
                    || catalog["deck_limit"] is not JsonValue cap || !cap.TryGetValue<int>(out int n) || n <= 0)))
                return Lang.T("卡牌“{0}”的格式不对", code);
            string kind = (string?)card["kind"] ?? "asset";
            if (CheckBridge(card, manifest, code, kind) is { } error) return error;
            if (kind == "json")
            {
                string type = (string?)card["type"] ?? "";
                // 调查员（1.0.1 开发版起）：属性、能力、远古印记、额外准备由核心的自定义调查员执行，组牌规则来自 catalog
                if (type.ToLowerInvariant() is not ("asset" or "event" or "skill" or "enemy" or "treachery"
                    or "location" or "act" or "agenda" or "story" or "encounterasset" or "investigator"))
                    return Lang.T("规则核心不支持卡牌“{0}”的类型（{1}）", code, type);
                if (type.Equals("investigator", StringComparison.OrdinalIgnoreCase) && card["meta"] is JsonObject inv)
                    foreach (var key in new[] { "immunePhysicalTrauma", "immuneMentalTrauma", "immuneDeath", "immuneInsanity", "noBasicWeakness" })
                        if (inv.TryGetPropertyValue(key, out var immune) &&
                            (immune is not JsonValue b || !b.TryGetValue<bool>(out _)))
                            return Lang.T("卡牌“{0}”的格式不对", code);
                if (card["def"] is not (null or JsonObject) || card["meta"] is not (null or JsonObject))
                    return Lang.T("卡牌“{0}”的格式不对", code);
            }
            else
            {
                if (kind is not ("asset" or "proxy"))
                    return Lang.T("规则核心不支持卡牌“{0}”的类型（{1}）", code, kind);
                // parseWasmCard 的枚举值。JSON 卡的同名字段不走这里。
                if (card["classes"]?.AsArray().Any(c => ((string?)c)?.ToLowerInvariant() is not
                        ("guardian" or "seeker" or "rogue" or "mystic" or "survivor" or "neutral")) == true
                    || card["skills"]?.AsArray().Any(s => ((string?)s)?.ToLowerInvariant() is not
                        ("willpower" or "intellect" or "combat" or "agility" or "wild")) == true
                    || card["slots"]?.AsArray().Any(s => ((string?)s)?.ToLowerInvariant() is not
                        ("hand" or "arcane" or "accessory" or "body" or "ally" or "tarot" or "head")) == true)
                    return Lang.T("卡牌“{0}”的格式不对", code);
            }
        }
        if (manifest["scenarios"] is JsonArray scenarios && scenarios.Any(s => (string?)s?["code"] is not { Length: > 0 }))
            return Lang.T("剧本缺少编号");
        return null;
    }

    // Older Aeson errors list hundreds of possible tags before naming the actual one.
    internal static string BridgeSummary(string detail)
    {
        const string marker = "one of [";
        int first = detail.IndexOf(marker, StringComparison.Ordinal);
        int last = detail.LastIndexOf("], but got ", StringComparison.Ordinal);
        if (first >= 0 && last > first)
            detail = detail[..first] + "a known tag" + detail[(last + 1)..];
        detail = detail.Replace('\r', ' ').Replace('\n', ' ');
        return detail.Length <= 280 ? detail : detail[..184] + "…" + detail[^95..];
    }

    // The core resolves the module from the owner of the card. No module names in calls.
    static string? CheckBridge(JsonObject card, JsonObject manifest, string code, string kind)
    {
        string Fail(string path, string why) => Lang.T("卡牌“{0}”的 {1} 有误（{2}）", code, path, why);
        // Explicit numbers without steps can name a native action such as Resign (99).
        // Only a scripted, non-positional ability needs the new dispatch semantics.
        if (kind == "json" && card["meta"] is JsonObject abilityMeta && abilityMeta["_abilities"] is JsonArray declaredAbilities)
        {
            var used = new HashSet<int>();
            for (int i = 0; i < declaredAbilities.Count; i++)
            {
                string field = $"meta._abilities[{i}].index";
                if (declaredAbilities[i] is not JsonObject spec)
                    return Fail($"meta._abilities[{i}]", "需要能力对象");
                int index = i + 1;
                if (spec.TryGetPropertyValue("index", out var value) &&
                    (value is not JsonValue number || !number.TryGetValue<int>(out index) || index < 1))
                    return Fail(field, "需要 1 到 2147483647 之间的整数");
                if (!used.Add(index))
                    return Fail(field, $"能力编号 {index} 重复，未填写的编号按数组位置从 1 开始");
                if ((spec["steps"] ?? spec["effect"]) is not JsonArray { Count: > 0 }) continue;
                if (index is 99 or 100 or 101 or 102 or 103 or 104 or 199 or 200 or 999 or 1000 or 1001 or 2000 or 2001)
                    return Fail(field, $"编号 {index} 由核心保留，不能绑定自定义步骤");
                if (index == i + 1) continue;
                if ((int?)manifest["api"] != 2 || !CoreFeatures.Contains("hooks-v12"))
                    return Fail(field, "自定义编号需要 api=2 和 hooks-v12");
                if (manifest["requiresFeatures"] is not JsonArray required ||
                    !required.Any(f => f is JsonValue v && v.TryGetValue<string>(out var feature) && feature == "hooks-v12"))
                    return Fail(field, "请在 requiresFeatures 中声明 hooks-v12");
            }
        }
        static bool Recursive(JsonNode? data) => data switch
        {
            JsonArray a => a.Any(Recursive),
            JsonObject o => o.Any(p => p.Key is "wasmCall" or "pushJson" or "modifierJson" || Recursive(p.Value))
                || (o["tag"] is JsonValue v && v.TryGetValue<string>(out var tag) &&
                    tag is "RunCustomSteps" or "UseAbility" or "UseCardAbility" or "UseCardAbilityStep"
                        or "UseCardAbilityChoice" or "UseCardAbilityChoiceTarget"),
            _ => false
        };
        string? Visit(JsonNode? node, string path, bool modifier = false)
        {
            if (node is JsonArray list)
            {
                for (int i = 0; i < list.Count; i++)
                    if (Visit(list[i], $"{path}[{i}]", path == "meta._modifiers") is { } problem) return problem;
            }
            else if (node is JsonObject obj)
            {
                if (kind == "json")
                {
                    // AbilitySpec is a record. Typos used to leave a clickable ability with no effect.
                    bool ability = path.StartsWith("meta._abilities[", StringComparison.Ordinal)
                        && path.IndexOf(']') == path.Length - 1;
                    bool strict = manifest["requiresFeatures"] is JsonArray required
                        && required.Any(x => x is JsonValue value && value.TryGetValue<string>(out var f) && f == "hooks-v6");
                    string? NeedV6(string field) =>
                        (int?)manifest["api"] == 2 && CoreFeatures.Contains("hooks-v6")
                            ? null : Fail(field, "需要 api=2 和 hooks-v6");
                    if (ability)
                    {
                        foreach (var (key, field) in obj)
                        {
                            if (key is "fightCriteriaOverride" or "evadeCriteriaOverride")
                            {
                                if (NeedV6(path + "." + key) is { } missing) return missing;
                                if (field is not JsonObject criterion || criterion["tag"] is not JsonValue tag ||
                                    !tag.TryGetValue<string>(out var name) || string.IsNullOrWhiteSpace(name))
                                    return Fail(path + "." + key, "需要含 tag 的 Criterion 对象");
                            }
                            else if (key is not ("type" or "criteria" or "limit" or "tooltip" or "zone" or "proxy"
                                or "vehicleAccess" or "vehicleMove" or "servitorAction"
                                or "additionalCosts" or "noAttacksOfOpportunity" or "index" or "triggersSkillTest" or "steps" or "effect"))
                            {
                                string problem = Fail(path + "." + key, "未知的能力字段");
                                if (strict) return problem;
                                log("MOD warning " + problem);
                            }
                        }
                    }
                    if (path == "meta")
                    {
                        foreach (string key in new[] { "placeAllCluesFromAsset", "clueSource" })
                        {
                            if (!obj.TryGetPropertyValue(key, out var placement)) continue;
                            if (NeedV6(path + "." + key) is { } missing) return missing;
                            if (placement is not JsonObject sm || sm["tag"] is not JsonValue st ||
                                !st.TryGetValue<string>(out var kind) || string.IsNullOrWhiteSpace(kind))
                                return Fail(path + "." + key, "需要 SourceMatcher 对象");
                        }
                    }
                    if (obj.TryGetPropertyValue("attackDamage", out var damage))
                    {
                        if (NeedV6(path + ".attackDamage") is { } missing) return missing;
                        if (damage is not JsonObject expr || expr.Any(x => x.Key is not ("base" or "of")))
                            return Fail(path + ".attackDamage", "只接受 base 和 of");
                    }
                    if (obj.TryGetPropertyValue("distributeEnemies", out var dist))
                    {
                        if (NeedV6(path + ".distributeEnemies") is { } missing) return missing;
                        if (dist is not JsonObject spec || spec["total"] is null || spec["among"] is not JsonObject query ||
                            query["kind"] is not JsonValue k || !k.TryGetValue<string>(out var target) || target != "enemy" ||
                            query["matcher"] is not JsonObject || spec.Any(x => x.Key is not ("total" or "among" or "label")))
                            return Fail(path + ".distributeEnemies", "需要 total 和 among.kind=enemy 及 matcher");
                    }
                }
                if (obj.TryGetPropertyValue("wasmCall", out var raw))
                {
                    string at = path + ".wasmCall";
                    if (kind != "json" || path == "meta" ||
                        (!modifier && path.StartsWith("meta._modifiers", StringComparison.Ordinal)))
                        return Fail(at, Lang.T("请放在 kind=json 卡牌的步骤或 _modifiers 条目中"));
                    if ((int?)manifest["api"] != 2 || manifest["wasm"] is not JsonValue module
                        || !module.TryGetValue<string>(out var file) || string.IsNullOrWhiteSpace(file))
                        return Fail(at, Lang.T("请在 manifest.json 中设置 api=2 和同包 wasm 文件名"));
                    string id = (string?)manifest["id"] ?? "";
                    if (id == "ahstd" || !ModInstall.ValidId(id) || !code.StartsWith(":" + id + ":", StringComparison.Ordinal))
                        return Fail(at, Lang.T("卡号必须以 :包名: 开头，包名不能使用 ahstd"));
                    if (raw is not JsonObject call) return Fail(at, Lang.T("需要包含 slot 的对象"));
                    foreach (var key in call.Select(p => p.Key))
                        if (key is not ("slot" or "args")) return Fail(at + "." + key, Lang.T("只允许 slot 和 args"));
                    if (call["slot"] is not JsonValue v || !v.TryGetValue<int>(out int slot) || slot is < 0 or > 65535)
                        return Fail(at + ".slot", Lang.T("需要 0 到 65535 的整数"));
                    if (call.TryGetPropertyValue("args", out var args) && args is not JsonObject)
                        return Fail(at + ".args", Lang.T("需要 JSON 对象，可以省略"));
                    if (Recursive(args)) return Fail(at + ".args", Lang.T("参数内不能嵌套调用或再次发动能力"));
                    if (modifier)
                    {
                        if (obj["kind"] is null || obj["matcher"] is null)
                            return Fail(at, Lang.T("修正条目需要 kind 和 matcher"));
                        foreach (var key in obj.Select(p => p.Key))
                            if (key is not ("kind" or "matcher" or "modifiers" or "wasmCall" or "if" or "each" or "eachBind" or "let" or "requires"))
                                return Fail(path + "." + key, Lang.T("修正条目不支持此字段"));
                    }
                    else if (obj.Count != 1)
                        return Fail(at, Lang.T("请把 wasmCall 单独写成一个步骤"));
                    return null;
                }
                foreach (var (key, value) in obj)
                    if (Visit(value, path + "." + key) is { } problem) return problem;
            }
            return null;
        }
        if (card.ContainsKey("wasmCall")) return Fail("wasmCall", Lang.T("请放在 meta 内的步骤或修正条目中"));
        if (card["meta"] is JsonObject meta && meta.ContainsKey("_arkhamJsonWasmOwner"))
            return Fail("meta._arkhamJsonWasmOwner", Lang.T("这是核心保留字段，请删除"));
        return Visit(card["meta"], "meta");
    }

    // Native.DeckBuild.Types.parseSlots accepts at most 100 copies per slot.
    internal const int SlotCapacity = 100;

    internal static void ExpandModRules(JsonObject card)
    {
        if ((bool?)card["unlimitedCopies"] == true)
        {
            card["catalog"]!["deck_limit"] = SlotCapacity;
            card["catalog"]!["unlimitedCopies"] = true;
            card["front"]!["unlimitedCopies"] = true;
        }
        if ((string?)card["kind"] == "json" && card["meta"] is JsonObject meta)
            ExpandFlipSteps(meta);
    }

    // Lower the shorthand before computing the rules fingerprint. Keep the engine's
    // existing Flip message, so the asset retains its identity, tokens and controller.
    static void ExpandFlipSteps(JsonNode? node)
    {
        if (node is JsonArray list)
        {
            foreach (var item in list) ExpandFlipSteps(item);
        }
        else if (node is JsonObject obj)
        {
            if (obj.Count == 1 && obj["flipAsset"] is JsonObject flip)
            {
                var args = new JsonArray(flip["investigator"]?.DeepClone() ?? "$iid", "$source",
                    flip["target"]?.DeepClone() ?? "$target");
                obj.Remove("flipAsset");
                obj["push"] = new JsonObject { ["tag"] = "Flip", ["contents"] = args };
                return;
            }
            foreach (var pair in obj)
                if (pair.Key != "wasmCall") ExpandFlipSteps(pair.Value);
        }
    }

    static void LoadPack(string dir, HashSet<string> disabled, bool dev, JsonArray packs, Func<string, bool> knownCard, bool user,
        IReadOnlyDictionary<string, JsonElement>? printedCards, Lazy<JsonArray> pool)
    {
        string manifestFile = Path.Combine(dir, "manifest.json");
        if (!File.Exists(manifestFile)) return;
        string manifestText = File.ReadAllText(manifestFile);
        var manifest = JsonNode.Parse(manifestText)!.AsObject();
        string id = (string?)manifest["id"] ?? throw new InvalidDataException("manifest.json has no id");
        string version = (string?)manifest["version"] ?? "0";
        int cardCount = manifest["cards"] is JsonArray listed ? listed.Count : 0;
        string about = Text(manifest["about"]);
        string name = Text(manifest["name"]);
        // 同名的包只装第一个（游戏自带的先读）：玩家装的包不能顶替自带的
        if (packDirs.ContainsKey(id) || Packs.Any(p => p.Id == id)) throw new InvalidDataException("a mod named " + id + " is already there");
        // 测试包（"dev": true）只在开发版装
        if ((bool?)manifest["dev"] == true && !dev) { if (user) Packs.Add(new PackInfo(id, version, dir, user, cardCount, about, "dev", null)); return; }
        if (disabled.Contains(id)) { Disabled.Add(id); Packs.Add(new PackInfo(id, version, dir, user, cardCount, about, "off", null, Name: name)); return; }
        // 接口版本（§11.5）：包要的比游戏或规则核心认得的新，就整个包不装（它的卡在牌组、存档里显示缺卡），日志写明缺的是哪一边
        int api = (int?)manifest["api"] ?? 1;
        if (api > ApiVersion) throw new InvalidDataException($"needs mod API {api}, this game only has {ApiVersion}: update the game");
        if (api > coreApi) throw new InvalidDataException($"needs mod API {api}, the rules core only has {coreApi}: needs a full package with the newer core");
        if (Incompatible(manifest, pool) is { } reason)
        {
            Error(id + ": " + reason);
            Packs.Add(new PackInfo(id, version, dir, user, cardCount, about, "incompatible", reason, Name: name));
            return;
        }
        bool usesLib = (bool?)manifest["lib"] == true;
        if (usesLib && lib is null) throw new InvalidDataException("needs " + LibFile + ", which is missing or broken");
        var rules = new ModRuleExpansion(id, manifest["cards"] as JsonArray, printedCards);
        var coreCards = new JsonArray();
        var packCards = new List<ModCard>();
        var fronts = new List<JsonNode>();
        var arts = new List<(string Code, string File)>();
        var fxs = new List<(string Code, Dictionary<string, ModFx> Fx)>();
        var faces = new List<(string Code, float X, float Y)>();
        var builds = new List<string>();
        var costs = new List<(string Code, int? Cost, string[] Skills)>();
        var hints = new List<(string Code, JsonObject Hint)>();
        string aiFile = Path.Combine(dir, "ai.json");
        string? aiText = File.Exists(aiFile) ? File.ReadAllText(aiFile) : null;
        var aiCards = aiText is null ? null : JsonNode.Parse(aiText)?["cards"] as JsonObject;
        foreach (var node in manifest["cards"]?.AsArray() ?? new JsonArray())
        {
            var card = node!.AsObject();
            string code = (string?)card["code"] ?? throw new InvalidDataException("a card has no code");
            if (CardPacks.ContainsKey(code) || cards.ContainsKey(code) || Fronts.ContainsKey(code) || knownCard(code)) throw new InvalidDataException(code + " is already a card");
            string? scriptName = (string?)card["script"];
            if (scriptName is not null)
            {
                string scriptFile = Path.GetFullPath(Path.Combine(dir, scriptName));
                string source = File.ReadAllText(scriptFile);
                var prepared = Engine.PrepareScript(source, id + "/" + scriptName);
                packCards.Add(new ModCard(code, id, id + "/" + scriptName, scriptFile, source, prepared, usesLib));
            }
            // Keep front-only information out of the rules fingerprint, except
            // explicit missing stats, which also change damage assignment.
            if ((string?)card["type"] == "investigator" && card["front"] is JsonObject face)
            {
                var meta = card["meta"] as JsonObject;
                meta ??= new JsonObject();
                static bool Missing(JsonObject obj, string k) => obj.TryGetPropertyValue(k, out var value)
                    && (value is null || value is JsonValue v && v.TryGetValue<string>(out var s) && s is "-" or "–");
                foreach (string k in new[] { "health", "sanity" })
                {
                    if (!meta.ContainsKey(k) && Missing(face, k))
                    {
                        if (card["meta"] is null) card["meta"] = meta;
                        meta[k] = "-";
                    }
                    if (Missing(meta, k)) face[k] = "–";
                    else if (!face.ContainsKey(k) || Missing(face, k)) face[k] = meta[k]?.DeepClone() ?? JsonValue.Create(5);
                }
            }
            if ((string?)card["kind"] == "json" && card["meta"] is JsonObject ruleMeta)
                rules.Expand(ruleMeta, (string?)card["type"]);
            ExpandModRules(card);
            if (card["front"] is { } front)
            {
                // 自制剧本包里玩家用的牌（奖励、剧情支援；没写 catalog，所以不在普通卡池里）：工坊的「战役卡」列出来，标「自制」
                if (manifest["scenarios"] is JsonArray { Count: > 0 } && card["catalog"] is null && front is JsonObject reward
                    && ((string?)card["type"])?.ToLowerInvariant() is "asset" or "event" or "skill")
                {
                    front = reward.DeepClone();
                    front["homemade_reward"] = true;
                }
                fronts.Add(front);
            }
            if (card["front"] is JsonObject frontEntry && card["catalog"] is JsonObject) builds.Add(BuildEntry(code, frontEntry, card));
            costs.Add((code, (int?)card["cost"] ?? (int?)(card["front"]?["cost"] as JsonValue) ?? (card["def"]?["cost"] is JsonObject printed && (string?)printed["tag"] == "StaticCost" ? (int?)printed["contents"] : null), card["skills"]?.AsArray().Select(s => (string?)s ?? "").ToArray() ?? FrontSkills(card["front"] as JsonObject)));
            var ai = aiCards?[code] as JsonObject;
            if (card["catalog"] is JsonObject || ai is not null) hints.Add((code, AiHint(card, ai)));
            if ((string?)card["art"] is { } art) arts.Add((code, Path.GetFullPath(Path.Combine(dir, art))));
            // 双面卡的背面（地点未揭示面、场景 / 密谋 B 面）：卡图键是「卡号 + b」，同官方自制卡
            if ((string?)card["artBack"] is { } artBack) arts.Add((code + "b", Path.GetFullPath(Path.Combine(dir, artBack))));
            // 调查员的整张头像小卡（同 assets/ui/mini 的竖版小卡）：卡图键「portrait:卡号」；不写就从卡图上裁
            if ((string?)card["portrait"] is { } portrait)
            {
                arts.Add(("portrait:" + code, Path.GetFullPath(Path.Combine(dir, portrait))));
                float At(int i, float usual) => card["portraitFocus"] is JsonArray { Count: 2 } at && at[i] is JsonValue v && v.TryGetValue(out double d) ? (float)Math.Clamp(d, 0, 1) : usual;
                faces.Add((code, At(0, 0.5f), At(1, 0.25f)));
            }
            var forCore = card.DeepClone().AsObject();
            forCore.Remove("front"); forCore.Remove("portraitFocus");
            forCore.Remove("build");
            if (card["fx"] is JsonObject fxNode) { fxs.Add((code, ParseFx(fxNode, dir, code))); forCore.Remove("fx"); }   // 只给前端，不交核心
            coreCards.Add(forCore);
        }
        // 包的指纹（存档、联机比对用；2026-12-17 1.0.0 起只算规则内容，见 RuleSha），这一段最后算
        var packJson = new JsonObject { ["id"] = id, ["version"] = version, ["sha256"] = "", ["cards"] = coreCards };
        // 剧本（开局、地图、混沌袋、结局）原样交给核心；前端只取列表要的几项
        var scenarios = new List<ModScenario>();
        var endings = new Dictionary<string, string>(StringComparer.Ordinal);
        if (manifest["scenarios"] is JsonArray scenarioList)
        {
            packJson["scenarios"] = scenarioList.DeepClone();
            // 冒险参考卡（剧本的 "reference"）只给前端，不交核心、不算指纹
            foreach (var s in (packJson["scenarios"] as JsonArray)!.OfType<JsonObject>()) s.Remove("reference");
            foreach (var s in scenarioList.OfType<JsonObject>())
            {
                string scode = (string?)s["code"] ?? "";
                if (scode.Length == 0) continue;
                string en = Text(s["name"]);
                ModCampaign? campaign = null;
                if (s["campaign"] is JsonObject c)
                {
                    static string[] Codes(JsonObject node) => node["chapters"]!.AsArray().Select(x => x!.GetValue<string>()).ToArray();
                    var routes = (c["routes"] as JsonArray ?? new JsonArray()).OfType<JsonObject>()
                        .ToDictionary(r => r["recorded"]!.GetValue<string>(), Codes, StringComparer.Ordinal);
                    if (c["branches"] is JsonArray branches)
                        for (int i = 0; i < branches.Count; i++)
                            routes.Add("#branch:" + i.ToString(System.Globalization.CultureInfo.InvariantCulture), Codes(branches[i]!.AsObject()));
                    string title = c["name"]!.GetValue<string>();
                    campaign = new ModCampaign((string?)c["nameZh"] ?? title, title, Codes(c), routes);
                }
                scenarios.Add(new ModScenario(scode, (string?)s["key"] ?? "", s["nameZh"] is { } zh ? Text(zh) : en, en, (string?)s["cover"] ?? "", id, campaign));
                // 冒险参考卡（各难度混沌标记效果；牌桌左上角剧本名悬停看、点开看原卡，ChaosBagRules 检定时也读它的标记效果行）：
                // 剧本的 "reference": {"front": 卡面（同卡牌的 front，type_code "scenario"）, "art", "artBack"}，卡号就是剧本编号。
                // 12-18 睡谷 mod 0.4.2 起有（主工程：mod 版名字悬停、点开都没有卡，自带的睡谷有）
                if (s["reference"] is JsonObject reference && reference["front"] is JsonObject refFront)
                {
                    if (Fronts.ContainsKey(scode) || knownCard(scode) || coreCards.Any(c => (string?)c?["code"] == scode)) Error(id + ": reference card " + scode + " is already a card");
                    else
                    {
                        var face = refFront.DeepClone().AsObject();
                        face["code"] = scode;
                        face["type_code"] = "scenario";
                        fronts.Add(face);
                        if ((string?)reference["art"] is { } refArt) arts.Add((scode, Path.GetFullPath(Path.Combine(dir, refArt))));
                        if ((string?)reference["artBack"] is { } refBack) arts.Add((scode + "b", Path.GetFullPath(Path.Combine(dir, refBack))));
                    }
                }
                if (s["endings"] is JsonObject endingFiles)
                    foreach (var (which, fileNode) in endingFiles)
                    {
                        string file = Path.GetFullPath(Path.Combine(dir, (string?)fileNode ?? ""));
                        if (!file.StartsWith(Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase) || !File.Exists(file)) continue;   // 只认包里的文件
                        endings[$"mod.{id}.scenario.resolutions.{which}"] = file;
                        endings[scode + "|" + which] = file;
                    }
            }
        }
        // api 2：规则在包里的 .wasm，原样交给核心
        // 纯 JSON 的包（slh：卡和剧本都用核心的 JSON 自定义卡语言写）没有 .wasm，接口版本 2 也照样装
        if (api >= 2 && manifest["wasm"] is not null)
        {
            string wasmName = (string?)manifest["wasm"] ?? throw new InvalidDataException("api 2 needs \"wasm\" in manifest.json");
            string wasmFile = Path.GetFullPath(Path.Combine(dir, wasmName));
            var relative = Path.GetRelativePath(dir, wasmFile);
            if (Path.IsPathRooted(wasmName) || Path.IsPathRooted(relative) || relative == ".." ||
                relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidDataException(Lang.T("wasm 文件必须在当前 mod 文件夹内（{0}）", wasmName));
            if (!File.Exists(wasmFile)) throw new InvalidDataException(Lang.T("找不到 manifest.json 指定的 wasm 文件（{0}）", wasmName));
            packJson["api"] = api;
            packJson["wasm"] = Convert.ToHexString(File.ReadAllBytes(wasmFile)).ToLowerInvariant();
        }
        string sha = RuleSha(packJson, api, usesLib ? libSha : null, packCards.Select(c => (c.ScriptFile, c.Source)));
        packJson["sha256"] = sha;
        // 也认的旧指纹：manifest 的 "compatSha256"（作者确认规则没变的旧版本），加上这个文件夹按 1.0.0 之前的算法（整个文件夹）算的哈希，
        // 旧存档里记的是其中一个，核心也当作装着（核心 Arkham/External/Mod.hs 的 checkSavedModPacks）
        var compat = new List<string>();
        foreach (var c in manifest["compatSha256"] as JsonArray ?? new JsonArray()) if ((string?)c is { Length: > 0 } old && old != sha && !compat.Contains(old)) compat.Add(old);
        string legacy = usesLib ? Sha256Hex(Encoding.UTF8.GetBytes(FolderSha256(dir) + "+lib:" + libSha)) : FolderSha256(dir);
        if (legacy != sha && !compat.Contains(legacy)) compat.Add(legacy);
        packJson["compatSha256"] = new JsonArray(compat.Select(c => (JsonNode)c).ToArray());
        packs.Add(packJson);
        foreach (var c in packCards) cards[c.Code] = c;
        foreach (var front in fronts)
        {
            var element = JsonSerializer.SerializeToElement(front);
            Fronts[element.GetProperty("code").GetString()!] = element;
        }
        foreach (var (code, file) in arts) Arts[code] = file;
        foreach (var (code, fx) in fxs) if (fx.Count > 0) Fx[code] = fx;
        foreach (var (code, x, y) in faces) PortraitFocus[code] = (x, y);
        Builds.AddRange(builds);
        Scenarios.AddRange(scenarios);
        foreach (var (k, f) in endings) Endings[k] = f;
        string textFile = Path.Combine(dir, "text.json");
        if (File.Exists(textFile) && JsonNode.Parse(File.ReadAllText(textFile)) is JsonObject texts)
        {
            Texts[id] = texts;
            manifests[Path.GetFullPath(textFile)] = texts.ToJsonString();
        }
        foreach (var (code, cost, skills) in costs) Costs[code] = (cost, skills);
        foreach (var (code, hint) in hints) AiHints[code] = hint;
        foreach (var c in coreCards) if ((string?)c?["code"] is { } code) CardPacks[code] = (id, version);
        manifests[Path.GetFullPath(manifestFile)] = manifestText;
        if (aiText is not null) manifests[Path.GetFullPath(aiFile)] = aiText;   // AI 提示也是启动时交给 AI 的：改了要重启
        packDirs[id] = Path.GetFullPath(dir);
        Loaded.Add(id + " " + version);
        Packs.Add(new PackInfo(id, version, dir, user, cardCount, about, "on", null, sha, name, (bool?)manifest["dev"] == true));
    }

    // ── 开发版热重载──
    // 改了 mod 卡的 js、保存，0.3 秒内换上新脚本，清掉结果缓存，核心下一次问这张卡就按新脚本算，不用重启游戏、不用编核心。
    // - 新脚本有语法错：继续用旧脚本，提示错在哪一行；
    // - 改了 manifest.json（卡面、组牌目录）：核心只在启动时登记卡面，只提示“要重启游戏才生效”；
    // - 已经算完写进局面的结果（比如入场时加的法术槽）不会回头改，只影响之后的询问；
    // - mod 集合 id 还是启动时的，开发版这时导出的存档，改过的 js 下次启动会对不上（只在开发版有这个问题，正式版不监视）。
    static FileSystemWatcher? watcher;
    static System.Threading.Timer? debounce;

    /// <summary>开发版：监视 mod 文件夹，js 或 manifest.json 一保存就 <see cref="Reload"/>。在 <see cref="Load"/> 之后调用。</summary>
    public static void WatchForEdits()
    {
        if (watcher is not null || modRoot is null || manifests.Count == 0) return;
        debounce = new System.Threading.Timer(_ => Reload(), null, Timeout.Infinite, Timeout.Infinite);
        void Changed(string path)
        {
            // 编辑器保存一次会连着触发好几个事件，等安静 0.3 秒再重载；改了 tests/ 里的测试也重跑一遍
            if (path.EndsWith(".js", StringComparison.OrdinalIgnoreCase) || Path.GetFileName(path) is "manifest.json" or "ai.json"
                || (path.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && path.Replace('\\', '/').Contains("/tests/")))
                debounce!.Change(300, Timeout.Infinite);
        }
        watcher = new FileSystemWatcher(modRoot)
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
        };
        watcher.Changed += (_, e) => Changed(e.FullPath);
        watcher.Created += (_, e) => Changed(e.FullPath);
        watcher.Renamed += (_, e) => Changed(e.FullPath);
        watcher.EnableRaisingEvents = true;
        log("MOD watching " + modRoot + " for edits");
        // 开局先跑一遍脚本单测：只记日志，有没过的才弹提示
        var results = RunTests();
        if (results.Count > 0 && TestSummary(results) is var (text, failed) && failed) Notice?.Invoke(text, true);
    }

    /// <summary>重新读所有 mod 卡的 js：内容变了的换上新脚本并清缓存。返回换上的文件（包名/文件名）。</summary>
    public static List<string> Reload()
    {
        var reloaded = new List<string>();
        var broken = new List<string>();
        var restart = new List<string>();
        bool testsChanged;
        lock (gate)
        {
            testsChanged = packDirs.Values.Any(dir => UnitTestText(dir) != testsSeen.GetValueOrDefault(dir));
            if (lib is not null && modRoot is not null)
            {
                string? source = null;
                try { source = File.ReadAllText(Path.Combine(modRoot, LibFile)); }
                catch (Exception e) { broken.Add($"{LibFile}: {e.Message}"); }
                if (source is not null && source != libSource)
                {
                    try { lib = Engine.PrepareScript(source, LibFile); libSource = source; reloaded.Add(LibFile); }
                    catch (Exception e) { broken.Add($"{LibFile}: {Describe(e)}"); }
                }
            }
            foreach (var group in cards.Values.GroupBy(c => c.ScriptPath).ToList())
            {
                var first = group.First();
                string source;
                try { source = File.ReadAllText(first.ScriptPath); }
                catch (Exception e) { broken.Add($"{first.ScriptFile}: {e.Message}"); continue; }   // 编辑器还占着文件：等下一次保存
                if (source == first.Source) continue;
                Prepared<Acornima.Ast.Script> prepared;
                try { prepared = Engine.PrepareScript(source, first.ScriptFile); }
                catch (Exception e) { broken.Add($"{first.ScriptFile}: {Describe(e)}"); continue; }
                foreach (var card in group) cards[card.Code] = card with { Source = source, Script = prepared };
                reloaded.Add(first.ScriptFile);
            }
            if (reloaded.Count > 0) cache.Clear();
            foreach (var (file, text) in manifests)
            {
                string now;
                try { now = File.ReadAllText(file); } catch (Exception) { continue; }
                if (now != text) restart.Add(Path.GetFileName(Path.GetDirectoryName(file)) + "/" + Path.GetFileName(file));
            }
        }
        foreach (var file in reloaded) log("MOD reload " + file);
        foreach (var message in broken) log("MOD ERROR reload " + message + " (still using the old script)");
        // 提示合成一条（几条叠在同一个位置会互相盖住）；换了脚本或改了测试就重跑脚本单测，结果跟在后面
        var lines = new List<string>();
        bool error = broken.Count > 0;
        if (reloaded.Count > 0) lines.Add("已重载 mod 脚本：" + string.Join("、", reloaded));
        if (broken.Count > 0) lines.Add("mod 脚本有错，仍用旧版本：" + string.Join("；", broken));
        if (restart.Count > 0) lines.Add("改了 " + string.Join("、", restart) + "，要重启游戏才生效");
        if (reloaded.Count > 0 || testsChanged)
        {
            var results = RunTests();
            if (results.Count > 0) { var (text, failed) = TestSummary(results); lines.Add(text); error |= failed; }
        }
        if (lines.Count > 0) Notice?.Invoke(string.Join("\n", lines), error);
        return reloaded;
    }

    // ── 脚本单测──
    // 每个 mod 包可以带 tests/unit.json：给一张卡一个事件和几个事实，写明应该返回哪些指令。不进核心、不开游戏，一条不到几毫秒。
    // 命令行 tools/modtest 跑它；开发版启动时、热重载之后也自动跑。名字按前导脚本的常量（EV / FACT / OP / SLOT / SKILL）解析：
    //   {"cases": [{"name": "两个法术槽被占用", "card": ":pride:901", "event": "MODIFIERS", "facts": {"ABILITY": 1, "ARCANE_FILLED": 2},
    //               "expect": [["SKILL_MOD", "SKILL.COMBAT", 2], ["DAMAGE_MOD", 1, 0]]}]}
    // 没写的事实是 0；"expect": [] = 什么都不做；"expect": "error" = 这一步应该出错（出错隔离会让它什么都不做）。
    // tests/ 文件夹不算进 mod 集合 id（FolderSha256）：改测试不影响存档和联机。
    public sealed record TestResult(string Pack, string Name, bool Passed, string Detail);

    const int FactCount = 8;   // 核心每次给 8 个事实（ext_cards.h 的 EXT_FACT_COUNT）
    static readonly Dictionary<string, string?> testsSeen = new(StringComparer.Ordinal);
    static string? UnitTestText(string dir)
    {
        string file = Path.Combine(dir, "tests", "unit.json");
        try { return File.Exists(file) ? File.ReadAllText(file) : null; } catch (IOException) { return null; }
    }

    /// <summary>跑装上的 mod 包的脚本单测（只跑 onlyPack 这个包，null = 全部）。每条结果也记进日志。</summary>
    public static List<TestResult> RunTests(string? onlyPack = null)
    {
        var results = new List<TestResult>();
        lock (gate)
        {
            if (prelude is null) return results;
            foreach (var (pack, dir) in packDirs)
            {
                if (onlyPack is not null && pack != onlyPack) continue;
                string? text = UnitTestText(dir);
                testsSeen[dir] = text;
                if (text is null) continue;
                JsonArray cases;
                try { cases = JsonNode.Parse(text)!["cases"]!.AsArray(); }
                catch (Exception e) { results.Add(new(pack, "tests/unit.json", false, e.Message)); continue; }
                var names = new Engine(o => o.Strict());
                names.Execute(prelude.Value);
                int index = 0;
                foreach (var node in cases)
                {
                    index++;
                    string name = (string?)node?["name"] ?? "#" + index;
                    try { results.Add(RunTest(pack, name, node!.AsObject(), names)); }
                    catch (Exception e) { results.Add(new(pack, name, false, "bad test: " + e.Message)); }
                }
            }
        }
        foreach (var r in results) if (!r.Passed) log($"MOD TEST FAIL {r.Pack} {r.Name}: {r.Detail}");
        if (results.Count > 0) log($"MOD TEST {results.Count(r => r.Passed)}/{results.Count} passed");
        return results;
    }

    static TestResult RunTest(string pack, string name, JsonObject test, Engine names)
    {
        string code = (string?)test["card"] ?? throw new InvalidDataException("no card");
        if (!cards.TryGetValue(code, out var card)) return new(pack, name, false, code + " is not a mod card with a script");
        int ev = Name(names, test["event"], "EV");
        var facts = new int[FactCount];
        if (test["facts"] is JsonObject given)
            foreach (var (key, value) in given)
            {
                int i = Name(names, JsonValue.Create(key), "FACT");
                if (i < 0 || i >= FactCount) throw new InvalidDataException("no fact " + key);
                facts[i] = Name(names, value, null);
            }
        int[]? got = null;
        string? error = null;
        try { got = Execute(card, ev, facts); }
        catch (Exception e) { error = Describe(e); }
        if (test["expect"] is JsonValue mark && (string?)mark == "error")
            return error is not null ? new(pack, name, true, "error as expected: " + error) : new(pack, name, false, "expected an error, got " + Format(got!));
        if (error is not null) return new(pack, name, false, "error: " + error);
        var expected = new List<int>();
        foreach (var item in test["expect"]?.AsArray() ?? new JsonArray())
        {
            var command = item!.AsArray();
            if (command.Count is < 1 or > 3) throw new InvalidDataException("each expected command is [op, a, b]");
            for (int i = 0; i < 3; i++) expected.Add(i < command.Count ? Name(names, command[i], i == 0 ? "OP" : null) : 0);
        }
        bool same = expected.SequenceEqual(got!);
        return new(pack, name, same, same ? Format(got!) : $"expected {Format(expected.ToArray())}, got {Format(got!)}");
    }

    // 测试里的名字：数字原样；"COMBAT" 这种在 group（EV / FACT / OP）里找；"SKILL.COMBAT" 按前导脚本的常量求值
    static int Name(Engine names, JsonNode? node, string? group)
    {
        if (node is JsonValue value && value.TryGetValue<int>(out int n)) return n;
        string text = (string?)node ?? throw new InvalidDataException("missing value");
        string expr = group is not null && !text.Contains('.') ? group + "." + text : text;
        if (!System.Text.RegularExpressions.Regex.IsMatch(expr, @"^[A-Z_]+\.[A-Z0-9_]+$")) throw new InvalidDataException("unknown name " + text);
        var result = names.Evaluate(expr);
        if (!result.IsNumber()) throw new InvalidDataException("unknown name " + text);
        return (int)result.AsNumber();
    }

    /// <summary>一句话的测试结果（给提示用）和有没有没过的。</summary>
    public static (string Text, bool Failed) TestSummary(List<TestResult> results)
    {
        var failed = results.Where(r => !r.Passed).ToList();
        if (failed.Count == 0) return ($"脚本单测全部通过（{results.Count} 条）", false);
        return ($"脚本单测没过 {failed.Count} 条：" + string.Join("；", failed.Take(3).Select(r => $"{r.Name}（{r.Detail}）")), true);
    }

    // AI 提示：卡面推出来的部分 + ai.json 里这张卡的（"note" 只是写给人看的说明）
    static JsonObject AiHint(JsonObject card, JsonObject? ai)
    {
        var front = card["front"] as JsonObject;
        var hint = new JsonObject
        {
            ["type"] = (string?)front?["type_code"] ?? (string?)card["kind"] ?? "asset",
            ["faction"] = (string?)front?["faction_code"] ?? "neutral",
            ["level"] = (int?)front?["xp"],
            ["cost"] = (int?)card["cost"],
            ["slots"] = card["slots"]?.DeepClone() ?? new JsonArray(),
            ["health"] = front?["health"] is JsonValue health && health.TryGetValue<int>(out var nhealth) ? nhealth : 0,
            ["sanity"] = front?["sanity"] is JsonValue sanity && sanity.TryGetValue<int>(out var nsanity) ? nsanity : 0,
            ["uses"] = new JsonObject(),
            ["skills"] = card["skills"]?.DeepClone() ?? new JsonArray(),
            ["fast"] = false,
            ["category"] = "other",
            ["permanent"] = false,
        };
        if (ai is not null) foreach (var (key, value) in ai) if (key != "note") hint[key] = value?.DeepClone();
        return hint;
    }

    // 组牌条目：前端卡表条目去掉只给前端用的字段，补上 id / official / quantity / position。
    // 拿 :pride:001 试过，这样推出来的和 cards-zh-cn.json 里的逐字段相同。manifest 里写了 "build" 就用它的字段覆盖。
    internal static string BuildEntry(string code, JsonObject front, JsonObject card)
    {
        var entry = front.DeepClone().AsObject();
        foreach (var key in new[] { "aliases", "faction_name", "pack_name", "type_name" }) entry.Remove(key);
        // Build accepts nullable numbers. The original card is used for display.
        if ((string?)entry["type_code"] == "investigator")
            foreach (string k in new[] { "health", "sanity" })
                if (entry[k]?.ToString() == "–") entry[k] = null;
        entry["id"] = code;
        entry["code"] = code;
        entry["official"] = false;
        entry["quantity"] = (int?)card["catalog"]?["quantity"] ?? (int?)entry["deck_limit"] ?? 1;
        entry["position"] = 0;
        if (card["build"] is JsonObject over) foreach (var (key, value) in over) entry[key] = value?.DeepClone();
        if ((bool?)card["unlimitedCopies"] == true)
        {
            entry["deck_limit"] = SlotCapacity;
            entry["unlimitedCopies"] = true;
        }
        return entry.ToJsonString();
    }

    static string Sha256Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    /// <summary>包的规则指纹：只算影响规则的东西——
    /// 交给核心的卡表（去掉卡图路径）、剧本数据（去掉封面、结局图）、脚本、.wasm、公用函数库；包名、简介、版本号、作者、卡图、音效、
    /// 界面文字（text.json）、前端卡面（front）、AI 提示都不算。改这些不会让用过这个包的存档提示缺 mod、联机也不会对不上。
    /// JSON 按键排序、紧凑写出再算，各平台结果一样。</summary>
    static string RuleSha(JsonObject packJson, int api, string? libHash, IEnumerable<(string File, string Source)> scripts)
    {
        var cards = new JsonArray();
        foreach (var c in packJson["cards"] as JsonArray ?? new JsonArray())
        {
            if (c is not JsonObject card) continue;
            var copy = card.DeepClone().AsObject();
            copy.Remove("art"); copy.Remove("artBack"); copy.Remove("portrait");
            cards.Add(copy);
        }
        var scenarios = new JsonArray();
        foreach (var s in packJson["scenarios"] as JsonArray ?? new JsonArray())
        {
            if (s is not JsonObject scenario) continue;
            var copy = scenario.DeepClone().AsObject();
            copy.Remove("cover"); copy.Remove("endings");
            scenarios.Add(copy);
        }
        var scriptHashes = new JsonObject();
        foreach (var (file, source) in scripts.OrderBy(x => x.File, StringComparer.Ordinal))
            scriptHashes[file] = Sha256Hex(Encoding.UTF8.GetBytes(source));
        var rules = new JsonObject
        {
            ["fingerprint"] = "rules-1", ["id"] = (string?)packJson["id"] ?? "", ["api"] = api, ["cards"] = cards, ["scenarios"] = scenarios,
            ["scripts"] = scriptHashes, ["lib"] = libHash ?? "",
            ["wasm"] = (string?)packJson["wasm"] is { } hex ? Sha256Hex(Encoding.UTF8.GetBytes(hex)) : "",
        };
        var text = new StringBuilder();
        Canonical(rules, text);
        return "rules-" + Sha256Hex(Encoding.UTF8.GetBytes(text.ToString()));
    }

    // 键按序数排序、不加空白；字符串、数字照 System.Text.Json 的写法
    static void Canonical(JsonNode? node, StringBuilder text)
    {
        switch (node)
        {
            case JsonObject o:
                text.Append('{');
                bool first = true;
                foreach (var (key, value) in o.OrderBy(kv => kv.Key, StringComparer.Ordinal))
                {
                    if (!first) text.Append(',');
                    first = false;
                    text.Append(JsonSerializer.Serialize(key)).Append(':');
                    Canonical(value, text);
                }
                text.Append('}');
                break;
            case JsonArray a:
                text.Append('[');
                for (int i = 0; i < a.Count; i++) { if (i > 0) text.Append(','); Canonical(a[i], text); }
                text.Append(']');
                break;
            case null: text.Append("null"); break;
            default: text.Append(node.ToJsonString()); break;
        }
    }

    /// <summary>1.0.0 之前的包哈希：整个文件夹（tests/、ai.json 除外）。现在只用来认旧存档（compatSha256）。</summary>
    static string FolderSha256(string dir)
    {
        using var sha = SHA256.Create();
        foreach (var file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            string relative = Path.GetRelativePath(dir, file).Replace('\\', '/');
            if (relative.StartsWith("tests/", StringComparison.Ordinal) || relative == "ai.json") continue;   // 测试、AI 提示不影响规则
            byte[] name = Encoding.UTF8.GetBytes(relative + "\n");
            byte[] body = File.ReadAllBytes(file);
            sha.TransformBlock(name, 0, name.Length, null, 0);
            sha.TransformBlock(body, 0, body.Length, null, 0);
        }
        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        return Convert.ToHexString(sha.Hash!).ToLowerInvariant();
    }

    /// <summary>核心问 mod 卡：在核心工作线程上调用（宿主的 ModCards.Hook）。null = 不是 mod 卡。</summary>
    static int[]? Run(string code, int eventCode, int[] facts)
    {
        if (!cards.TryGetValue(code, out var card)) return null;
        string key = code + "|" + eventCode + "|" + string.Join(",", facts);
        lock (gate)
        {
            if (cache.TryGetValue(key, out var hit)) return hit;
            var watch = Stopwatch.StartNew();
            int[] result;
            try { result = Execute(card, eventCode, facts); }
            catch (Exception e)
            {
                result = Array.Empty<int>();
                Error($"{code} event={eventCode} facts=[{string.Join(",", facts)}] {card.ScriptFile}: {Describe(e)}");
            }
            if (cache.Count >= 4096) cache.Clear();
            cache[key] = result;
            if (Trace) log($"MOD {code} event={eventCode} facts=[{string.Join(",", facts)}] -> {Format(result)} {watch.Elapsed.TotalMilliseconds:F2}ms");
            return result;
        }
    }

    static int[] Execute(ModCard card, int eventCode, int[] facts)
    {
        var engine = new Engine(o => o.Strict().MaxStatements(100_000).LimitRecursion(64).LimitMemory(16_000_000));
        engine.Execute(prelude!.Value);
        if (card.UsesLib) engine.Execute(lib!.Value);
        engine.Execute(card.Script);
        var factArray = engine.Evaluate("[" + string.Join(",", facts) + "]");
        // run 可以是 function、var 或 const（const 不在全局对象上，按名字求值才找得到）
        object? raw = engine.Invoke(engine.Evaluate(runName), eventCode, factArray).ToObject();
        if (raw is null) return Array.Empty<int>();
        if (raw is not object[] list) throw new InvalidDataException("run() must return an array of [op, a, b]");
        var output = new List<int>(list.Length * 3);
        foreach (var item in list)
        {
            if (item is not object[] command || command.Length is < 1 or > 3) throw new InvalidDataException("each command must be [op, a, b]");
            for (int i = 0; i < 3; i++)
            {
                double d = i < command.Length ? Convert.ToDouble(command[i]) : 0;
                if (d != Math.Floor(d) || d < int.MinValue || d > int.MaxValue) throw new InvalidDataException("commands must be whole numbers, got " + d);
                output.Add((int)d);
            }
        }
        return output.ToArray();
    }

    static string Describe(Exception e) => e switch
    {
        Jint.Runtime.JavaScriptException js => $"line {js.Location.Start.Line}: {js.Message}",
        // 语法错（准备脚本时）：里面那层就是“原因 (文件:行:列)”
        { InnerException: { } inner } when e.GetType().Name == "ScriptPreparationException" => inner.Message,
        _ => e.GetType().Name + ": " + e.Message,
    };

    static string Format(int[] commands)
    {
        var parts = new List<string>();
        for (int i = 0; i + 2 < commands.Length; i += 3) parts.Add($"[{commands[i]},{commands[i + 1]},{commands[i + 2]}]");
        return "[" + string.Join(",", parts) + "]";
    }

    static void Error(string message)
    {
        log("MOD ERROR " + message);
        lock (Errors) { Errors.Add(message); if (Errors.Count > 200) Errors.RemoveAt(0); }
        Notice?.Invoke("mod 出错：" + message, true);
    }
}
