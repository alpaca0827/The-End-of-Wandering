using System.IO.Compression;

namespace TheEndOfWandering.Infrastructure.Diagnostics;

public sealed class DiagnosticsLogExportService
{
    public async Task<int> ExportAsync(
        string activeLogPath,
        string destinationPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(activeLogPath))
            throw new ArgumentException("진단 로그 경로가 필요합니다.", nameof(activeLogPath));
        if (string.IsNullOrWhiteSpace(destinationPath))
            throw new ArgumentException("내보낼 ZIP 파일 경로가 필요합니다.", nameof(destinationPath));

        var fullLogPath = Path.GetFullPath(activeLogPath);
        if (!string.Equals(Path.GetFileName(fullLogPath), "app.log", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("활성 로그 파일 이름은 app.log여야 합니다.", nameof(activeLogPath));

        var fullDestinationPath = Path.GetFullPath(destinationPath);
        var reservedLogPaths = Enumerable.Range(0, 11)
            .Select(index => index == 0 ? fullLogPath : fullLogPath + "." + index)
            .ToArray();
        if (reservedLogPaths.Any(path => string.Equals(path, fullDestinationPath, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("로그 파일 경로에는 내보내기 결과를 저장할 수 없습니다.");

        var sourcePaths = reservedLogPaths.Where(File.Exists).ToArray();
        if (sourcePaths.Length == 0)
            throw new FileNotFoundException("내보낼 진단 로그 파일이 없습니다.", fullLogPath);

        var destinationDirectory = Path.GetDirectoryName(fullDestinationPath)
            ?? throw new InvalidOperationException("내보내기 폴더를 확인할 수 없습니다.");
        Directory.CreateDirectory(destinationDirectory);

        var temporaryPath = Path.Combine(destinationDirectory, $".{Path.GetFileName(fullDestinationPath)}.{Guid.NewGuid():N}.tmp");
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using (var output = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: false))
            {
                foreach (var sourcePath in sourcePaths)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var entry = archive.CreateEntry(Path.GetFileName(sourcePath), CompressionLevel.Optimal);
                    await using var source = new FileStream(
                        sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    await using var entryStream = entry.Open();
                    await source.CopyToAsync(entryStream, cancellationToken);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, fullDestinationPath, overwrite: true);
            return sourcePaths.Length;
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }
}
