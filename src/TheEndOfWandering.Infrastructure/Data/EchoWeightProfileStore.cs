using System.Text;
using TheEndOfWandering.Domain.Rules;

namespace TheEndOfWandering.Infrastructure.Data;

public sealed class EchoWeightProfileStore
{
    public const int MaximumProfileLength = 4096;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private readonly string _profilePath;

    public EchoWeightProfileStore(string dataDirectory)
    {
        if (string.IsNullOrWhiteSpace(dataDirectory))
            throw new ArgumentException("데이터 폴더 경로가 필요합니다.", nameof(dataDirectory));

        _profilePath = Path.Combine(Path.GetFullPath(dataDirectory), "echo-weight-profile.txt");
    }

    public async Task<string?> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_profilePath))
            return null;

        var info = new FileInfo(_profilePath);
        if (info.Length > MaximumProfileLength)
            throw new InvalidDataException("저장된 가중치 프로필이 허용 크기를 초과합니다.");

        var profile = await File.ReadAllTextAsync(_profilePath, StrictUtf8, cancellationToken);
        if (string.IsNullOrWhiteSpace(profile))
            return null;

        EchoStatWeightProfileRules.Parse(profile);
        return profile;
    }

    public async Task SaveAsync(string profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (StrictUtf8.GetByteCount(profile) > MaximumProfileLength)
            throw new ArgumentOutOfRangeException(nameof(profile), "가중치 프로필은 4KB 이하여야 합니다.");

        EchoStatWeightProfileRules.Parse(profile);
        cancellationToken.ThrowIfCancellationRequested();

        var directory = Path.GetDirectoryName(_profilePath)!;
        Directory.CreateDirectory(directory);
        var temporaryPath = _profilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temporaryPath, profile, StrictUtf8, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, _profilePath, true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
                File.Delete(temporaryPath);
        }
    }
}
