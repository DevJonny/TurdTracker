namespace TurdTracker.Models;

public class FibreFoodItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public double FibreGramsPerServing { get; set; }
    public string ServingLabel { get; set; } = "1 serving";
    public bool IsEstimated { get; set; }
    public string Source { get; set; } = "Manual";
    public DateTime LastModified { get; set; }
    public bool IsDeleted { get; set; }
}
