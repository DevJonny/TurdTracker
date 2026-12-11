using System.Text.Json.Serialization;

namespace TurdTracker.Models;

public class FibreLogEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? FoodItemId { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Servings { get; set; } = 1.0;
    public double FibreGramsPerServing { get; set; }
    public string ServingLabel { get; set; } = "1 serving";
    public bool IsEstimated { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;
    public DateTime LastModified { get; set; }
    public bool IsDeleted { get; set; }

    [JsonIgnore]
    public double TotalFibreGrams => Math.Round(Servings * FibreGramsPerServing, 1);
}
