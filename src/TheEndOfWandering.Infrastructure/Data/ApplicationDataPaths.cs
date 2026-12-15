using System.IO;

namespace TheEndOfWandering.Infrastructure.Data;

/// <summary>
/// Resolves writable application data paths independently from the executable directory.
/// </summary>
public sealed class ApplicationDataPaths
{
    public const string ApplicationDirectoryName = "TheEndOfWandering";
    public const string DatabaseFileName = "wandering.db";

    private ApplicationDataPaths(string dataDirectory, string databasePath)
    {
        DataDirectory = dataDirectory;
        DatabasePath = databasePath;
    }

    public string DataDirectory { get; }
    public string DatabasePath { get; }

    public static ApplicationDataPaths Resolve(
        string[] args,
        string? localAppDataDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(args);

        string? dataDirectoryOverride = null;
        string? databasePathOverride = null;

        for (var index = 0; index < args.Length; index++)
        {
            var argument = args[index];
            if (TryReadOption(args, ref index, argument, "--data-directory", out var dataDirectory))
            {
                if (dataDirectoryOverride is not null)
                    throw new ArgumentException("--data-directory 옵션은 한 번만 지정할 수 있습니다.");
                dataDirectoryOverride = dataDirectory;
                continue;
            }

            if (TryReadOption(args, ref index, argument, "--database", out var databasePath))
            {
                if (databasePathOverride is not null)
                    throw new ArgumentException("--database 옵션은 한 번만 지정할 수 있습니다.");
                databasePathOverride = databasePath;
            }
        }

        var localRoot = string.IsNullOrWhiteSpace(localAppDataDirectory)
            ? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
            : localAppDataDirectory;
        if (string.IsNullOrWhiteSpace(localRoot))
            throw new InvalidOperationException("로컬 앱 데이터 폴더를 확인할 수 없습니다.");

        var resolvedDataDirectory = Path.GetFullPath(
            dataDirectoryOverride ?? Path.Combine(localRoot, ApplicationDirectoryName));
        var resolvedDatabasePath = Path.GetFullPath(
            databasePathOverride ?? Path.Combine(resolvedDataDirectory, DatabaseFileName));

        return new ApplicationDataPaths(resolvedDataDirectory, resolvedDatabasePath);
    }

    private static bool TryReadOption(
        string[] args,
        ref int index,
        string argument,
        string optionName,
        out string value)
    {
        value = string.Empty;
        if (argument.StartsWith(optionName + "=", StringComparison.OrdinalIgnoreCase))
        {
            value = argument[(optionName.Length + 1)..];
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException($"{optionName} 옵션 뒤에 경로를 지정해야 합니다.");
            return true;
        }

        if (!string.Equals(argument, optionName, StringComparison.OrdinalIgnoreCase))
            return false;

        if (index + 1 >= args.Length ||
            string.IsNullOrWhiteSpace(args[index + 1]) ||
            args[index + 1].StartsWith("--", StringComparison.Ordinal))
            throw new ArgumentException($"{optionName} 옵션 뒤에 경로를 지정해야 합니다.");

        value = args[++index];
        return true;
    }
}
