using TheEndOfWandering.Application.Abstractions;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Application.UseCases;

public sealed class LegacyDatabaseImportUseCases
{
    private readonly ILegacyDatabaseImporter _importer;

    public LegacyDatabaseImportUseCases(ILegacyDatabaseImporter importer)
    {
        _importer = importer;
    }

    public Task<LegacyImportSummary> ImportAsync(string sourceDatabasePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourceDatabasePath))
            throw new ArgumentException("가져올 데이터베이스 파일을 선택해 주세요.", nameof(sourceDatabasePath));
        if (!File.Exists(sourceDatabasePath))
            throw new FileNotFoundException("기존 WinForms 데이터베이스 파일을 찾을 수 없습니다.", sourceDatabasePath);

        return _importer.ImportAsync(Path.GetFullPath(sourceDatabasePath), cancellationToken);
    }
}
