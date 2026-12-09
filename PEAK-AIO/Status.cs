using System;

// Last action result, shown at the bottom of the menu so feedback doesn't live only in the BepInEx log.
public static class Status
{
    public enum Kind { Info, Success, Warning, Error }

    private static readonly object gate = new object();
    private static string message = "";
    private static Kind kind = Kind.Info;
    private static DateTime time = DateTime.MinValue;

    public static void Info(string text) => Set(Kind.Info, text);
    public static void Success(string text) => Set(Kind.Success, text);
    public static void Warning(string text) => Set(Kind.Warning, text);
    public static void Error(string text) => Set(Kind.Error, text);

    private static void Set(Kind k, string text)
    {
        lock (gate)
        {
            message = text;
            kind = k;
            time = DateTime.Now;
        }

        switch (k)
        {
            case Kind.Warning: ConfigManager.Logger?.LogWarning(text); break;
            case Kind.Error: ConfigManager.Logger?.LogError(text); break;
            default: ConfigManager.Logger?.LogInfo(text); break;
        }
    }

    public static bool TryGet(out string text, out Kind k, out DateTime at)
    {
        lock (gate)
        {
            text = message;
            k = kind;
            at = time;
        }
        return !string.IsNullOrEmpty(text);
    }
}
