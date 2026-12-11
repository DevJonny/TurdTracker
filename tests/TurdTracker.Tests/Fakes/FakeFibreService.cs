using TurdTracker.Models;
using TurdTracker.Services;

namespace TurdTracker.Tests.Fakes;

public class FakeFibreService : IFibreService
{
    private readonly List<FibreFoodItem> _foodItems = [];
    private readonly List<FibreLogEntry> _logEntries = [];
    public double DailyGoal { get; set; } = FibreService.DefaultDailyGoalGrams;
    public List<string> MethodCalls { get; } = [];

    public event Action? OnDataChanged;

    public Task<List<FibreFoodItem>> GetFoodItemsAsync()
    {
        MethodCalls.Add(nameof(GetFoodItemsAsync));
        return Task.FromResult(_foodItems
            .Where(i => !i.IsDeleted)
            .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToList());
    }

    public Task<List<FibreFoodItem>> GetAllFoodItemsIncludingDeletedAsync()
    {
        MethodCalls.Add(nameof(GetAllFoodItemsIncludingDeletedAsync));
        return Task.FromResult(_foodItems.ToList());
    }

    public Task AddFoodItemAsync(FibreFoodItem item)
    {
        MethodCalls.Add(nameof(AddFoodItemAsync));
        item.LastModified = DateTime.UtcNow;
        _foodItems.Add(item);
        OnDataChanged?.Invoke();
        return Task.CompletedTask;
    }

    public Task UpdateFoodItemAsync(FibreFoodItem item)
    {
        MethodCalls.Add(nameof(UpdateFoodItemAsync));
        var index = _foodItems.FindIndex(i => i.Id == item.Id);
        if (index >= 0)
        {
            item.LastModified = DateTime.UtcNow;
            _foodItems[index] = item;
            OnDataChanged?.Invoke();
        }
        return Task.CompletedTask;
    }

    public Task DeleteFoodItemAsync(Guid id)
    {
        MethodCalls.Add(nameof(DeleteFoodItemAsync));
        var item = _foodItems.FirstOrDefault(i => i.Id == id);
        if (item != null)
        {
            item.IsDeleted = true;
            item.LastModified = DateTime.UtcNow;
            OnDataChanged?.Invoke();
        }
        return Task.CompletedTask;
    }

    public Task ReplaceAllFoodItemsAsync(List<FibreFoodItem> items)
    {
        MethodCalls.Add(nameof(ReplaceAllFoodItemsAsync));
        _foodItems.Clear();
        _foodItems.AddRange(items);
        return Task.CompletedTask;
    }

    public Task<List<FibreLogEntry>> GetLogEntriesAsync()
    {
        MethodCalls.Add(nameof(GetLogEntriesAsync));
        return Task.FromResult(_logEntries
            .Where(e => !e.IsDeleted)
            .OrderByDescending(e => e.Timestamp)
            .ToList());
    }

    public Task<List<FibreLogEntry>> GetLogEntriesByDateAsync(DateTime date)
    {
        MethodCalls.Add(nameof(GetLogEntriesByDateAsync));
        return Task.FromResult(_logEntries
            .Where(e => !e.IsDeleted && e.Timestamp.Date == date.Date)
            .OrderByDescending(e => e.Timestamp)
            .ToList());
    }

    public Task<List<FibreLogEntry>> GetAllLogEntriesIncludingDeletedAsync()
    {
        MethodCalls.Add(nameof(GetAllLogEntriesIncludingDeletedAsync));
        return Task.FromResult(_logEntries.ToList());
    }

    public Task AddLogEntryAsync(FibreLogEntry entry)
    {
        MethodCalls.Add(nameof(AddLogEntryAsync));
        entry.LastModified = DateTime.UtcNow;
        _logEntries.Add(entry);
        OnDataChanged?.Invoke();
        return Task.CompletedTask;
    }

    public Task UpdateLogEntryAsync(FibreLogEntry entry)
    {
        MethodCalls.Add(nameof(UpdateLogEntryAsync));
        var index = _logEntries.FindIndex(e => e.Id == entry.Id);
        if (index >= 0)
        {
            entry.LastModified = DateTime.UtcNow;
            _logEntries[index] = entry;
            OnDataChanged?.Invoke();
        }
        return Task.CompletedTask;
    }

    public Task DeleteLogEntryAsync(Guid id)
    {
        MethodCalls.Add(nameof(DeleteLogEntryAsync));
        var entry = _logEntries.FirstOrDefault(e => e.Id == id);
        if (entry != null)
        {
            entry.IsDeleted = true;
            entry.LastModified = DateTime.UtcNow;
            OnDataChanged?.Invoke();
        }
        return Task.CompletedTask;
    }

    public Task ReplaceAllLogEntriesAsync(List<FibreLogEntry> entries)
    {
        MethodCalls.Add(nameof(ReplaceAllLogEntriesAsync));
        _logEntries.Clear();
        _logEntries.AddRange(entries);
        return Task.CompletedTask;
    }

    public Task<double> GetDailyGoalAsync()
    {
        MethodCalls.Add(nameof(GetDailyGoalAsync));
        return Task.FromResult(DailyGoal);
    }

    public Task SetDailyGoalAsync(double grams)
    {
        MethodCalls.Add(nameof(SetDailyGoalAsync));
        DailyGoal = grams > 0 ? Math.Round(grams, 1) : FibreService.DefaultDailyGoalGrams;
        return Task.CompletedTask;
    }

    public void SeedFoodItems(params FibreFoodItem[] items) => _foodItems.AddRange(items);
    public void SeedLogEntries(params FibreLogEntry[] entries) => _logEntries.AddRange(entries);
    public void RaiseOnDataChanged() => OnDataChanged?.Invoke();
}
