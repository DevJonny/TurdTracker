using TurdTracker.Models;

namespace TurdTracker.Services;

public interface IFibreService
{
    event Action? OnDataChanged;

    Task<List<FibreFoodItem>> GetFoodItemsAsync();
    Task<List<FibreFoodItem>> GetAllFoodItemsIncludingDeletedAsync();
    Task AddFoodItemAsync(FibreFoodItem item);
    Task UpdateFoodItemAsync(FibreFoodItem item);
    Task DeleteFoodItemAsync(Guid id);
    Task ReplaceAllFoodItemsAsync(List<FibreFoodItem> items);

    Task<List<FibreLogEntry>> GetLogEntriesAsync();
    Task<List<FibreLogEntry>> GetLogEntriesByDateAsync(DateTime date);
    Task<List<FibreLogEntry>> GetAllLogEntriesIncludingDeletedAsync();
    Task AddLogEntryAsync(FibreLogEntry entry);
    Task UpdateLogEntryAsync(FibreLogEntry entry);
    Task DeleteLogEntryAsync(Guid id);
    Task ReplaceAllLogEntriesAsync(List<FibreLogEntry> entries);

    Task<double> GetDailyGoalAsync();
    Task SetDailyGoalAsync(double grams);
}
