namespace TheEndOfWandering.Wpf.ViewModels;

public sealed record BuildEchoComparison(
    int SlotIndex,
    string SelectedBuildValue,
    string ComparedBuildValue,
    string Result);
