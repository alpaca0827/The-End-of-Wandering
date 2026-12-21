using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

/// <summary>
/// Orders and filters the resonator picker without changing stored data.
/// Sort keys are stable identifiers; labels are presentation text.
/// </summary>
public static class ResonatorPickerRules
{
    public const string SortByName = "name";
    public const string SortByReleaseDate = "release";
    public const string SortByRarity = "rarity";
    public const string FilterAll = "전체";
    public const int MaximumFilterLength = 80;

    public static ResonatorPickerPreferences Default { get; } =
        new(SortByName, FilterAll, FilterAll);

    public static IReadOnlyList<ResonatorSortOption> SortOptions { get; } = new[]
    {
        new ResonatorSortOption(SortByName, "이름순"),
        new ResonatorSortOption(SortByReleaseDate, "출시순"),
        new ResonatorSortOption(SortByRarity, "희귀도순")
    };

    public static string GetSortLabel(string? sortKey) =>
        SortOptions.First(option => option.Key == NormalizeSortKey(sortKey)).Label;

    public static ResonatorPickerPreferences Normalize(ResonatorPickerPreferences? preferences)
    {
        if (preferences is null)
            return Default;

        return new ResonatorPickerPreferences(
            NormalizeSortKey(preferences.SortKey),
            NormalizeFilter(preferences.ElementFilter),
            NormalizeFilter(preferences.WeaponFilter));
    }

    public static IReadOnlyList<ResonatorItem> Apply(
        IEnumerable<ResonatorItem> resonators,
        ResonatorPickerPreferences? preferences)
    {
        ArgumentNullException.ThrowIfNull(resonators);
        var items = resonators.ToArray();
        if (items.Any(item => item is null))
            throw new ArgumentException("공명자 목록에 null 항목이 포함되어 있습니다.", nameof(resonators));

        var normalized = Normalize(preferences);
        var filtered = items.Where(item =>
            (normalized.ElementFilter == FilterAll ||
             string.Equals(item.ElementDisplayName, normalized.ElementFilter, StringComparison.OrdinalIgnoreCase)) &&
            (normalized.WeaponFilter == FilterAll ||
             string.Equals(item.WeaponTypeKey, normalized.WeaponFilter, StringComparison.OrdinalIgnoreCase)));

        return normalized.SortKey switch
        {
            SortByReleaseDate => filtered
                .OrderBy(item => DateOnly.TryParse(item.ReleaseDate, out var date) ? date : DateOnly.MaxValue)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Id)
                .ToArray(),
            SortByRarity => filtered
                .OrderByDescending(item => item.Rarity ?? 0)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Id)
                .ToArray(),
            _ => filtered
                .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(item => item.Id)
                .ToArray()
        };
    }

    public static IReadOnlyList<string> GetElementOptions(IEnumerable<ResonatorItem> resonators)
    {
        ArgumentNullException.ThrowIfNull(resonators);
        var names = resonators
            .Where(item => item is not null)
            .Select(item => item.ElementDisplayName)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return new[] { FilterAll }.Concat(names).ToArray();
    }

    public static IReadOnlyList<string> GetWeaponOptions(IEnumerable<ResonatorItem> resonators)
    {
        ArgumentNullException.ThrowIfNull(resonators);
        var names = resonators
            .Where(item => item is not null)
            .Select(item => item.WeaponTypeKey)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Select(name => name!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return new[] { FilterAll }.Concat(names).ToArray();
    }

    private static string NormalizeSortKey(string? sortKey)
    {
        var trimmed = sortKey?.Trim();
        return SortOptions.Any(option => string.Equals(option.Key, trimmed, StringComparison.OrdinalIgnoreCase))
            ? trimmed!.ToLowerInvariant()
            : SortByName;
    }

    private static string NormalizeFilter(string? filter) =>
        string.IsNullOrWhiteSpace(filter) ? FilterAll : filter.Trim();
}
