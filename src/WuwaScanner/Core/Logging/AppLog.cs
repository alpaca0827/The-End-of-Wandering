using System.Diagnostics;
using System.Text;

namespace WuwaScanner.Core.Logging;

public enum LogLevel
{
    Debug,
    Info,
    Warn,
    Error
}

public sealed record LogEntry(DateTime Timestamp, LogLevel Level, string Message, string? Detail = null);

/// <summary>
/// Small, thread-safe rolling file logger. Logging must never take the application down.
/// </summary>
public static class AppLog
{
    private static readonly object Sync = new();
    private static string? _logDirectory;

    public static event Action<LogEntry>? EntryWritten;

    public static string? CurrentFile { get; private set; }

    public static void Initialize(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            lock (Sync)
            {
                _logDirectory = directory;
                CurrentFile = Path.Combine(directory, $"wuwa-scanner-{DateTime.Now:yyyyMMdd}.log");
            }

            Info("로깅을 시작했습니다.");
        }
        catch
        {
            // Logging is best-effort.
        }
    }

    public static void Debug(string message, string? detail = null) => Write(LogLevel.Debug, message, detail);
    public static void Info(string message, string? detail = null) => Write(LogLevel.Info, message, detail);
    public static void Warn(string message, string? detail = null) => Write(LogLevel.Warn, message, detail);
    public static void Error(string message, string? detail = null) => Write(LogLevel.Error, message, detail);

    public static void Exception(string message, Exception exception)
    {
        Write(LogLevel.Error, message, exception.ToString());
    }

    private static void Write(LogLevel level, string message, string? detail)
    {
        var entry = new LogEntry(DateTime.Now, level, message, detail);
        try
        {
            System.Diagnostics.Debug.WriteLine($"[{level}] {message}{(detail is null ? string.Empty : " | " + detail)}");
            lock (Sync)
            {
                if (_logDirectory is not null)
                {
                    var line = new StringBuilder()
                        .Append(entry.Timestamp.ToString("yyyy-MM-dd HH:mm:ss.fff"))
                        .Append(" [").Append(level.ToString().ToUpperInvariant()).Append("] ")
                        .Append(message);
                    if (!string.IsNullOrWhiteSpace(detail))
                    {
                        line.AppendLine().Append(detail);
                    }

                    File.AppendAllText(CurrentFile!, line.AppendLine().ToString());
                }
            }
        }
        catch
        {
            // Ignore logging failures.
        }

        try
        {
            EntryWritten?.Invoke(entry);
        }
        catch
        {
            // Subscribers must not break the scanner.
        }
    }
}
