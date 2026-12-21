using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace ArkhamUI;

//   - 玩家的 mod 放在 <数据目录>/mods/<包名>/，和游戏自带的 app/assets/mods 同一个格式（manifest.json + 文件）；
//   - 设置里「从 zip 安装」：先检查（Inspect），玩家确认后解压（Install）；
//   - 开关、卸载写进 <数据目录>/mods.json（"disabled"、"remove"）；mod 只在启动时登记进规则核心，所以都是重启游戏后生效，
//     卸载也是下次启动、读包之前才删文件夹（ApplyRemovals），运行中卡图等文件还在用。
// 这里只管文件，不碰 Godot，单测和工具都能直接用。
public static class ModInstall
{
    public sealed class Refused(string message) : Exception(message);
    public sealed record Preview(string Id, string Version, string About, int Cards, bool DevOnly, string? Installed);

    // 包名：小写字母、数字、- 和 _（做文件夹名，也写进存档和牌组的 mod 清单）
    static readonly Regex IdRule = new("^[a-z0-9][a-z0-9_-]{0,39}$");
    public static bool ValidId(string id) => IdRule.IsMatch(id);
    const long MaxUnpacked = 256L << 20;   // 解压后最多 256 MB
    const int MaxEntries = 5000;

    // ── mods.json ──
    static JsonObject Read(string? file)
    {
        try { if (file is not null && File.Exists(file) && JsonNode.Parse(File.ReadAllText(file)) is JsonObject o) return o; }
        catch (Exception) { }
        return new JsonObject();
    }
    static void Write(string file, JsonObject o)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, o.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
    }
    static HashSet<string> List(JsonObject o, string key) =>
        (o[key] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet(StringComparer.Ordinal) ?? new(StringComparer.Ordinal);
    static void SetList(JsonObject o, string key, HashSet<string> items)
    {
        if (items.Count == 0) o.Remove(key);
        else o[key] = new JsonArray(items.OrderBy(x => x, StringComparer.Ordinal).Select(x => (JsonNode)x).ToArray());
    }

    public static bool IsOff(string? file, string id) => List(Read(file), "disabled").Contains(id);
    public static bool IsRemoving(string? file, string id) => List(Read(file), "remove").Contains(id);

    /// <summary>开关一个包（下次启动生效）。</summary>
    public static void SetOff(string file, string id, bool off)
    {
        var o = Read(file); var d = List(o, "disabled");
        if (off) d.Add(id); else d.Remove(id);
        SetList(o, "disabled", d); Write(file, o);
    }

    /// <summary>卸载：记下，下次启动读包之前删（<see cref="ApplyRemovals"/>）；undo = 取消卸载。</summary>
    public static void SetRemoving(string file, string id, bool removing)
    {
        var o = Read(file); var r = List(o, "remove");
        if (removing) r.Add(id); else r.Remove(id);
        SetList(o, "remove", r); Write(file, o);
    }

    /// <summary>启动时、读包之前：删掉设置里卸载的包，和装到一半留下的临时文件夹（以 . 开头）。</summary>
    public static void ApplyRemovals(string userRoot, string? settingsFile, Action<string> error)
    {
        if (!Directory.Exists(userRoot)) return;
        foreach (var dir in Directory.GetDirectories(userRoot).Where(d => Path.GetFileName(d).StartsWith('.')))
            try { Directory.Delete(dir, true); } catch (Exception e) { error("mods: " + e.Message); }
        if (settingsFile is null) return;
        var o = Read(settingsFile); var r = List(o, "remove");
        if (r.Count == 0) return;
        var disabled = List(o, "disabled");
        foreach (var id in r.ToList())
        {
            string dir = Path.Combine(userRoot, id);
            try { if (ValidId(id) && Directory.Exists(dir)) Directory.Delete(dir, true); r.Remove(id); disabled.Remove(id); }
            catch (Exception e) { error("mods: removing " + id + ": " + e.Message); }
        }
        SetList(o, "remove", r); SetList(o, "disabled", disabled);
        try { Write(settingsFile, o); } catch (Exception e) { error("mods.json: " + e.Message); }
    }

    /// <summary>不装，只读一个包文件夹的 manifest.json（出错的包也要在设置里列出来）。</summary>
    public static (string? Id, string Version, int Cards, string About) Peek(string dir)
    {
        try
        {
            var m = JsonNode.Parse(File.ReadAllText(Path.Combine(dir, "manifest.json"))) as JsonObject;
            return ((string?)m?["id"], (string?)m?["version"] ?? "", (m?["cards"] as JsonArray)?.Count ?? 0, ModLoader.Text(m?["about"]));   // about 可写 {"zh","en"}
        }
        catch (Exception) { return (null, "", 0, ""); }
    }

    // ── 从 zip 安装 ──
    // zip 里的 mod：manifest.json 在最外层，或者在唯一的一个文件夹里（作者直接压缩整个文件夹）。返回这个前缀（"" 或 "文件夹/"）
    static (string Prefix, ZipArchiveEntry Manifest) Locate(ZipArchive zip)
    {
        if (zip.Entries.Count > MaxEntries) throw new Refused(Lang.T("zip 里的文件太多（超过 {0} 个）", MaxEntries));
        long total = 0;
        foreach (var e in zip.Entries)
        {
            string name = e.FullName.Replace('\\', '/');
            if (name.StartsWith('/') || name.Contains(':') || name.Split('/').Any(part => part == ".."))
                throw new Refused(Lang.T("zip 里有不安全的路径：{0}", e.FullName));
            total += e.Length;
        }
        if (total > MaxUnpacked) throw new Refused(Lang.T("zip 太大（解压后超过 {0} MB）", MaxUnpacked >> 20));
        var manifests = zip.Entries.Where(e => Path.GetFileName(e.FullName.Replace('\\', '/')) == "manifest.json").ToList();
        var top = manifests.FirstOrDefault(e => e.FullName == "manifest.json");
        if (top is not null) return ("", top);
        var nested = manifests.Where(e => e.FullName.Replace('\\', '/').Count(c => c == '/') == 1).ToList();
        if (nested.Count == 0) throw new Refused(Lang.T("zip 里找不到 manifest.json"));
        if (nested.Count > 1) throw new Refused(Lang.T("zip 里有不止一个 mod，请一个一个装"));
        string full = nested[0].FullName.Replace('\\', '/');
        return (full[..(full.IndexOf('/') + 1)], nested[0]);
    }

    /// <summary>检查一个 zip 能不能装：结构、包名、接口版本、卡号。不能装抛 <see cref="Refused"/>（中文原因）。</summary>
    /// <param name="knownCard">卡表里已有这个卡号（这个包自己旧版本的卡除外）</param>
    public static Preview Inspect(string zipPath, string userRoot, Func<string, bool> knownCard)
    {
        ZipArchive zip;
        try { zip = ZipFile.OpenRead(zipPath); }
        catch (Exception) { throw new Refused(Lang.T("不是 zip 文件，或者文件损坏")); }
        using (zip)
        {
            var (prefix, entry) = Locate(zip);
            JsonObject manifest;
            try
            {
                using var reader = new StreamReader(entry.Open());
                manifest = JsonNode.Parse(reader.ReadToEnd()) as JsonObject ?? throw new JsonException("not an object");
            }
            catch (Exception e) { throw new Refused(Lang.T("manifest.json 读不了：{0}", e.Message)); }
            string id = (string?)manifest["id"] ?? "";
            if (!ValidId(id)) throw new Refused(Lang.T("包名“{0}”不合规：只能用小写字母、数字、- 和 _，最长 40 个字符", id));
            if (ModLoader.Packs.Any(p => !p.User && p.Id == id)) throw new Refused(Lang.T("和游戏自带的 mod 同名：{0}", id));
            string version = (string?)manifest["version"] ?? "0";
            int api = (int?)manifest["api"] ?? 1;
            if (api > ModLoader.UsableApi) throw new Refused(Lang.T("这个 mod 要更新的游戏（接口版本 {0}，现在是 {1}）", api, ModLoader.UsableApi));
            if (ModLoader.Incompatible(manifest) is { } reason) throw new Refused(reason);
            if (api == 2 && manifest["wasm"] is JsonValue module && module.TryGetValue<string>(out var file))
            {
                string name = file.Replace('\\', '/');
                while (name.StartsWith("./", StringComparison.Ordinal)) name = name[2..];
                if (name.Split('/').Any(part => part is "" or ".." or ".") ||
                    !zip.Entries.Any(e => e.FullName.Replace('\\', '/') == prefix + name && e.Length > 0))
                    throw new Refused(Lang.T("压缩包内找不到 manifest.json 指定的 wasm 文件（{0}）", file));
            }
            var cards = manifest["cards"] as JsonArray ?? new JsonArray();
            foreach (var card in cards)
            {
                string code = (string?)card?["code"] ?? "";
                if (!ModDecks.Homebrew(code)) throw new Refused(Lang.T("卡号“{0}”不合规：mod 卡的卡号要写成 :前缀:编号", code));
                bool own = ModLoader.CardPacks.TryGetValue(code, out var p) && p.Pack == id;
                if (!own && knownCard(code)) throw new Refused(Lang.T("卡号“{0}”和已有的卡重复", code));
            }
            string dir = Path.Combine(userRoot, id);
            string? installed = Directory.Exists(dir) ? Peek(dir).Version : null;
            return new Preview(id, version, ModLoader.Text(manifest["about"]), cards.Count, (bool?)manifest["dev"] == true, installed);
        }
    }

    /// <summary>装：先解压到临时文件夹，整个放好再换上（同名的旧版本被替换）。返回包名。</summary>
    public static string Install(string zipPath, string userRoot, string? settingsFile)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        var (prefix, entry) = Locate(zip);
        string id;
        using (var reader = new StreamReader(entry.Open())) id = (string?)(JsonNode.Parse(reader.ReadToEnd())?["id"]) ?? "";
        if (!ValidId(id)) throw new Refused(Lang.T("包名“{0}”不合规：只能用小写字母、数字、- 和 _，最长 40 个字符", id));
        Directory.CreateDirectory(userRoot);
        string stamp = DateTime.UtcNow.Ticks.ToString();
        string temp = Path.Combine(userRoot, ".installing-" + id + "-" + stamp);
        string tempFull = Path.GetFullPath(temp) + Path.DirectorySeparatorChar;
        try
        {
            foreach (var e in zip.Entries)
            {
                string name = e.FullName.Replace('\\', '/');
                if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                string rel = name[prefix.Length..];
                if (rel.Length == 0) continue;
                string target = Path.GetFullPath(Path.Combine(temp, rel));
                if (!target.StartsWith(tempFull, StringComparison.OrdinalIgnoreCase)) throw new Refused(Lang.T("zip 里有不安全的路径：{0}", e.FullName));
                if (name.EndsWith('/')) { Directory.CreateDirectory(target); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                e.ExtractToFile(target, true);
            }
            string dir = Path.Combine(userRoot, id);
            if (Directory.Exists(dir))
            {
                string old = Path.Combine(userRoot, ".old-" + id + "-" + stamp);
                Directory.Move(dir, old);
                Directory.Move(temp, dir);
                try { Directory.Delete(old, true); } catch (Exception) { }   // 删不掉（文件在用）：下次启动 ApplyRemovals 清
            }
            else Directory.Move(temp, dir);
        }
        catch
        {
            try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch (Exception) { }
            throw;
        }
        if (settingsFile is not null && IsRemoving(settingsFile, id)) SetRemoving(settingsFile, id, false);   // 卸载了又装回来
        return id;
    }
}
