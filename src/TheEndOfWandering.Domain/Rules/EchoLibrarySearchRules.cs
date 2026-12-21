using System.Globalization;
using TheEndOfWandering.Domain.Models;

namespace TheEndOfWandering.Domain.Rules;

public static class EchoLibrarySearchRules
{
    public static bool Matches(EchoLibraryRecord echo, string? searchText)
    {
        ArgumentNullException.ThrowIfNull(echo);

        if (string.IsNullOrWhiteSpace(searchText))
            return true;

        var query = searchText.Trim();
        if (MatchesText(echo.NameRaw, query) || MatchesText(echo.SetKey, query))
            return true;

        if (echo.MainStat is { } mainStat && MatchesStat(mainStat, query))
            return true;

        return echo.SubStats?.Any(stat => stat is not null && MatchesStat(stat, query)) == true;
    }

    private static bool MatchesStat(EchoStatInput stat, string query)
    {
        var canonicalKey = EchoStatCatalogRules.NormalizeKey(stat.StatKey);
        var displayName = EchoStatCatalogRules.Format(stat.StatKey);
        return MatchesText(stat.StatKey, query)
            || (canonicalKey.Length > 0 && MatchesText(canonicalKey, query))
            || (displayName.Length > 0 && MatchesText(displayName, query))
            || EchoStatCatalogRules.GetKnownAliases(stat.StatKey).Any(alias => MatchesText(alias, query))
            || Contains(stat.RawValue, query)
            || Contains(stat.NumericValue?.ToString(CultureInfo.InvariantCulture), query)
            || Contains(stat.Unit, query);
    }

    private static bool MatchesText(string? value, string query)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;
        if (value.Contains(query, StringComparison.OrdinalIgnoreCase))
            return true;

        var compactQuery = RemoveWhitespace(query);
        return compactQuery.Length > 0
            && RemoveWhitespace(value).Contains(compactQuery, StringComparison.OrdinalIgnoreCase);
    }

    private static bool Contains(string? value, string query) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Contains(query, StringComparison.OrdinalIgnoreCase);

    private static string RemoveWhitespace(string value) =>
        string.Concat(value.Where(c => !char.IsWhiteSpace(c)));
}
