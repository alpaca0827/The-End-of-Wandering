using System.Globalization;
using System.Text;

namespace TheEndOfWandering.Infrastructure.Diagnostics;

public sealed class RollingFileLogger
{
    private readonly object _sync = new();
    private readonly string _logPath;
    private readonly long _maxFileBytes;
    private readonly int _retainedFiles;

    public string LogPath => _logPath;

    public RollingFileLogger(string? logDirectory = null, long maxFileBytes = 1_048_576, int retainedFiles = 3)
    {
        if (maxFileBytes < 128) throw new ArgumentOutOfRangeException(nameof(maxFileBytes));
        if (retainedFiles < 0 || retainedFiles > 10) throw new ArgumentOutOfRangeException(nameof(retainedFiles));

        var directory = string.IsNullOrWhiteSpace(logDirectory)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TheEndOfWandering", "Logs")
            : Path.GetFullPath(logDirectory);

        _logPath = Path.Combine(directory, "app.log");
        _maxFileBytes = maxFileBytes;
        _retainedFiles = retainedFiles;
    }

    public void Info(string message) => Write("INFO", message, null);

    public void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private void Write(string level, string message, Exception? exception)
    {
        try
        {
            lock (_sync)
            {
                var directory = Path.GetDirectoryName(_logPath);
                if (string.IsNullOrWhiteSpace(directory)) return;
                Directory.CreateDirectory(directory);

                var entry = new StringBuilder()
                    .Append(DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture))
                    .Append(" [").Append(level).Append("] ")
                    .AppendLine(message ?? string.Empty);

                if (exception is not null)
                    entry.AppendLine(exception.ToString());

                var entryText = entry.ToString();
                var bytes = new UTF8Encoding(false).GetBytes(entryText);
                if (bytes.LongLength > _maxFileBytes)
                {
                    const string suffix = "\\n[entry truncated]\\n";
                    var maxCharacters = (int)Math.Min(int.MaxValue, _maxFileBytes / 4);
                    entryText = entryText[..Math.Min(entryText.Length, Math.Max(0, maxCharacters - suffix.Length))] + suffix;
                    bytes = new UTF8Encoding(false).GetBytes(entryText);
                }

                RotateIfNeeded(bytes.Length);
                using var stream = new FileStream(_logPath, FileMode.Append, FileAccess.Write, FileShare.Read);
                stream.Write(bytes, 0, bytes.Length);
            }
        }
        catch
        {
            // Diagnostics must never become a startup, shutdown, or error-handling failure.
        }
    }

    private void RotateIfNeeded(int incomingBytes)
    {
        if (!File.Exists(_logPath) || new FileInfo(_logPath).Length + incomingBytes <= _maxFileBytes)
            return;

        if (_retainedFiles == 0)
        {
            File.Delete(_logPath);
            return;
        }

        var oldest = _logPath + "." + _retainedFiles;
        if (File.Exists(oldest)) File.Delete(oldest);

        for (var index = _retainedFiles - 1; index >= 1; index--)
        {
            var source = _logPath + "." + index;
            if (File.Exists(source)) File.Move(source, _logPath + "." + (index + 1));
        }

        File.Move(_logPath, _logPath + ".1");
    }
}
