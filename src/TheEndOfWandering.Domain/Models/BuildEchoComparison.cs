namespace TheEndOfWandering.Domain.Models;

public sealed record BuildEchoComparison(
    int SlotIndex,
    string SelectedBuildValue,
    string ComparedBuildValue,
    string Result);
