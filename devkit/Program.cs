using System.Text.Json;
using ArkhamUI;

if (args.Length is < 2 or > 3)
{
    Console.Error.WriteLine("DevKit <core.json> <mods directory> [cards-zh-cn.json]");
    return 2;
}
try
{
    using var config = JsonDocument.Parse(File.ReadAllText(args[0]));
    var root = Path.GetFullPath(args[1]);
    if (!Directory.Exists(root)) throw new DirectoryNotFoundException(root);
    var settings = config.RootElement;
    ModLoader.Load(root, null, true, Console.Error.WriteLine, _ => false,
        settings.GetProperty("modApi").GetInt32(), features: ModRulesV1.Features(settings),
        buildCardsFile: args.Length == 3 ? Path.GetFullPath(args[2]) : null);
    if (ModLoader.Errors.Count != 0 || DeveloperHost.PackRequestJson is not { Length: > 0 } request)
    {
        Console.Error.WriteLine("No usable request. Check the manifest and the parent directory.");
        return 1;
    }
    using var doc = JsonDocument.Parse(request);
    Console.WriteLine(JsonSerializer.Serialize(new {
        request = doc.RootElement,
        workshop = ModLoader.Builds.Select(x => JsonSerializer.Deserialize<JsonElement>(x))
    }));
    return 0;
}
catch (Exception e)
{
    Console.Error.WriteLine(e.Message);
    return 1;
}

namespace ArkhamUI
{
    internal static class BuildDecks
    {
        internal static string ListSeparator => Lang.En ? ", " : "、";
    }

    // Capture the exact registration JSON instead of connecting to a live client.
    internal static class DeveloperHost
    {
        public static Func<string, int, int[], int[]?>? Runner { get; set; }
        public static byte[]? PackRequestJson { get; set; }
    }
}
