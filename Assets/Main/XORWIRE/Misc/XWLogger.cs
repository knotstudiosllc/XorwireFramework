using UnityEngine;

using System.Runtime.CompilerServices;

public static class XWLogger
{
    public const string LOGLEVELKEY = "LOGLEVEL";

    private static readonly char[] PathSeparators = { '\\', '/' };

    public static LoggerType CurrentLogLevel
    {
        get
        {
            if (!PlayerPrefs.HasKey(LOGLEVELKEY))
                PlayerPrefs.SetInt(LOGLEVELKEY, (int)LoggerType.Log);
            
            return (LoggerType)PlayerPrefs.GetInt(LOGLEVELKEY);
        }
        set
        {
            PlayerPrefs.SetInt(LOGLEVELKEY, (int)value);
        }
    }

    public static void Log(object message, LoggerType type, [CallerFilePath] string caller = null)
    {
        if (type < CurrentLogLevel) return;

        string log = FormatPrefix(caller) + message;

        switch (type)
        {
            case LoggerType.Verbose: 
            case LoggerType.Log:
                Debug.Log(log);
                break;
            case LoggerType.Warning:
                Debug.LogWarning(log);
                break;
            case LoggerType.Error:
                Debug.LogError(log);
                break;
            case LoggerType.Assert:
                Debug.LogAssertion(log);
                break;
        }
    }
    
    public static void Log(object msg, [CallerFilePath] string caller = null) => Log(msg, LoggerType.Log, caller);
    public static void LogError(object msg, [CallerFilePath] string caller = null) => Log(msg, LoggerType.Error, caller);
    public static void LogWarning(object msg, [CallerFilePath] string caller = null) => Log(msg, LoggerType.Warning, caller);
    public static void LogAssert(object msg, [CallerFilePath] string caller = null) => Log(msg, LoggerType.Assert, caller);
    
    private static string FormatPrefix(string caller)
    {
        if (string.IsNullOrEmpty(caller)) 
            return string.Empty;

        int lastSeparator = caller.LastIndexOfAny(PathSeparators);
        string filepath = lastSeparator >= 0 ? caller.Substring(lastSeparator + 1) : caller;

        if (filepath.EndsWith(".cs", System.StringComparison.OrdinalIgnoreCase))
            filepath = filepath[..^3];

        return $"<color={HexHash(filepath)}>[{filepath}]</color> ";
    }

    private static string HexHash(string s)
    {
        int hash;
        unchecked
        {
            hash = 23;
            foreach (char c in s)
                hash = hash * 31 + c;
        }

        float hue = Mathf.Abs(hash) % 360 / 360f;
        float sat = Mathf.Abs(hash) % 240 / 240f;
        float val = Mathf.Abs(hash) % 120 / 120f;
        Color color = Color.HSVToRGB(hue, 1 - (sat * 0.4f), 1 - (val * 0.2f));

        return "#" + ColorUtility.ToHtmlStringRGB(color);
    }
}

public enum LoggerType
{
    Verbose,
    Assert,
    Log,
    Warning,
    Error
}