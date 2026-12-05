using System.Collections.Concurrent;
using MegaCrit.Sts2.Core.Logging;

namespace CoopVision.Util;

public static class ModLog
{
    private static readonly object FileLock = new();
    private static readonly ConcurrentDictionary<string, byte> OnceKeys = new();
    private static string? _logFilePath;

    public static void Initialize(string modDirectory)
    {
        try
        {
            Directory.CreateDirectory(modDirectory);
            _logFilePath = Path.Combine(modDirectory, "debug.log");
            File.WriteAllText(_logFilePath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] CoopVision initialized.{Environment.NewLine}");
        }
        catch
        {
            // Ignore file I/O issues so game startup is never affected.
        }
    }

    public static void Info(string message)
    {
        Write("INFO", message, alsoGameLog: true);
    }

    public static void WarnOnce(string key, string message)
    {
        if (OnceKeys.TryAdd(key, 1))
        {
            Write("WARN", message, alsoGameLog: false);
        }
    }

    public static void ErrorOnce(string key, string context, Exception ex)
    {
        if (OnceKeys.TryAdd(key, 1))
        {
            Write("ERROR", $"{context}: {ex.GetType().Name} - {ex.Message}\n{ex.StackTrace}", alsoGameLog: false);
        }
    }

    private static void Write(string level, string message, bool alsoGameLog)
    {
        string formatted = $"[{DateTime.Now:HH:mm:ss.fff}] [{level}] {message}";
        if (_logFilePath != null)
        {
            try
            {
                lock (FileLock)
                {
                    File.AppendAllText(_logFilePath, formatted + Environment.NewLine);
                }
            }
            catch
            {
                // Ignore
            }
        }

        if (alsoGameLog)
        {
            try
            {
                Log.Info($"[CoopVision] {message}");
            }
            catch
            {
                // Safe outside game runtime during unit/reflection verification.
            }
        }
    }
}
