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
        if (Contains(echo.NameRaw, query) || Contains(echo.SetKey, query))
            return true;

        if (echo.MainStat is { } mainStat && MatchesStat(mainStat, query))
            return true;

        return echo.SubStats?.Any(stat => stat is not null && MatchesStat(stat, query)) == true;
    }

    private static bool MatchesStat(EchoStatInput stat, string query) =>
        Contains(stat.StatKey, query)
        || Contains(stat.RawValue, query)
        || Contains(stat.NumericValue?.ToString(CultureInfo.InvariantCulture), query)
        || Contains(stat.Unit, query);

    private static bool Contains(string? value, string query) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Contains(query, StringComparison.OrdinalIgnoreCase);
}
