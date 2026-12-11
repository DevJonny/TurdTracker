namespace TurdTracker.Models;

public class FibreSearchResult
{
    public string Name { get; set; } = string.Empty;
    public string? Brand { get; set; }
    public double? FibrePer100g { get; set; }
    public double? FibrePerServing { get; set; }
    public string? ServingSize { get; set; }

    public string DisplayName => string.IsNullOrWhiteSpace(Brand)
        ? Name
        : $"{Name} ({Brand})";

    public double RecommendedFibreGrams => Math.Round(FibrePerServing ?? FibrePer100g ?? 0, 1);

    public string RecommendedServingLabel => FibrePerServing.HasValue && !string.IsNullOrWhiteSpace(ServingSize)
        ? ServingSize!
        : FibrePerServing.HasValue
            ? "1 serving"
            : "100g";
}
