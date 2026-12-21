namespace TheEndOfWandering.Domain.Models;

/// <summary>Saved sort/filter choices for resonator pickers.</summary>
public sealed record ResonatorPickerPreferences(
    string SortKey,
    string ElementFilter,
    string WeaponFilter);

/// <summary>Stable sort key with its Korean display label.</summary>
public sealed record ResonatorSortOption(string Key, string Label)
{
    public override string ToString() => Label;
}
