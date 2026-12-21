namespace ArkhamUI;
internal static class Lang
{
    public static bool En => false;
    public static string T(string text) => text;
    public static string T(string text, params object?[] args) => string.Format(text, args);
}
