namespace TurdTracker.Components;

public sealed record ComboChartPoint(
    string Label,
    double BarValue,
    double? LineValue = null,
    string? TooltipLabel = null,
    bool HighlightBar = false);
