using Blazored.LocalStorage;
using TurdTracker.Models;

namespace TurdTracker.Services;

public class FibreService : IFibreService
{
    private const string FoodItemsStorageKey = "fibre-food-items";
    private const string LogEntriesStorageKey = "fibre-log-entries";
    private const string DailyGoalStorageKey = "fibre-daily-goal";
    public const double DefaultDailyGoalGrams = 30.0;

    private readonly ILocalStorageService _localStorage;

    public event Action? OnDataChanged;

    public FibreService(ILocalStorageService localStorage)
    {
        _localStorage = localStorage;
    }

    public async Task<List<FibreFoodItem>> GetFoodItemsAsync()
    {
        var items = await GetAllFoodItemsRawAsync();
        return items
            .Where(i => !i.IsDeleted)
            .OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<List<FibreFoodItem>> GetAllFoodItemsIncludingDeletedAsync()
    {
        return await GetAllFoodItemsRawAsync();
    }

    public async Task AddFoodItemAsync(FibreFoodItem item)
    {
        item.LastModified = DateTime.UtcNow;
        var items = await GetAllFoodItemsRawAsync();
        items.Add(item);
        await SaveFoodItemsAsync(items);
        OnDataChanged?.Invoke();
    }

    public async Task UpdateFoodItemAsync(FibreFoodItem item)
    {
        item.LastModified = DateTime.UtcNow;
        var items = await GetAllFoodItemsRawAsync();
        var index = items.FindIndex(i => i.Id == item.Id);
        if (index >= 0)
        {
            items[index] = item;
            await SaveFoodItemsAsync(items);
            OnDataChanged?.Invoke();
        }
    }

    public async Task DeleteFoodItemAsync(Guid id)
    {
        var items = await GetAllFoodItemsRawAsync();
        var item = items.FirstOrDefault(i => i.Id == id);
        if (item != null)
        {
            item.IsDeleted = true;
            item.LastModified = DateTime.UtcNow;
            await SaveFoodItemsAsync(items);
            OnDataChanged?.Invoke();
        }
    }

    public async Task ReplaceAllFoodItemsAsync(List<FibreFoodItem> items)
    {
        await SaveFoodItemsAsync(items);
    }

    public async Task<List<FibreLogEntry>> GetLogEntriesAsync()
    {
        var entries = await GetAllLogEntriesRawAsync();
        return entries
            .Where(e => !e.IsDeleted)
            .OrderByDescending(e => e.Timestamp)
            .ToList();
    }

    public async Task<List<FibreLogEntry>> GetLogEntriesByDateAsync(DateTime date)
    {
        var entries = await GetAllLogEntriesRawAsync();
        return entries
            .Where(e => !e.IsDeleted && e.Timestamp.Date == date.Date)
            .OrderByDescending(e => e.Timestamp)
            .ToList();
    }

    public async Task<List<FibreLogEntry>> GetAllLogEntriesIncludingDeletedAsync()
    {
        return await GetAllLogEntriesRawAsync();
    }

    public async Task AddLogEntryAsync(FibreLogEntry entry)
    {
        entry.LastModified = DateTime.UtcNow;
        var entries = await GetAllLogEntriesRawAsync();
        entries.Add(entry);
        await SaveLogEntriesAsync(entries);
        OnDataChanged?.Invoke();
    }

    public async Task UpdateLogEntryAsync(FibreLogEntry entry)
    {
        entry.LastModified = DateTime.UtcNow;
        var entries = await GetAllLogEntriesRawAsync();
        var index = entries.FindIndex(e => e.Id == entry.Id);
        if (index >= 0)
        {
            entries[index] = entry;
            await SaveLogEntriesAsync(entries);
            OnDataChanged?.Invoke();
        }
    }

    public async Task DeleteLogEntryAsync(Guid id)
    {
        var entries = await GetAllLogEntriesRawAsync();
        var entry = entries.FirstOrDefault(e => e.Id == id);
        if (entry != null)
        {
            entry.IsDeleted = true;
            entry.LastModified = DateTime.UtcNow;
            await SaveLogEntriesAsync(entries);
            OnDataChanged?.Invoke();
        }
    }

    public async Task ReplaceAllLogEntriesAsync(List<FibreLogEntry> entries)
    {
        await SaveLogEntriesAsync(entries);
    }

    public async Task<double> GetDailyGoalAsync()
    {
        var hasGoal = await _localStorage.ContainKeyAsync(DailyGoalStorageKey);
        if (!hasGoal)
            return DefaultDailyGoalGrams;

        var goal = await _localStorage.GetItemAsync<double>(DailyGoalStorageKey);
        return goal > 0 ? goal : DefaultDailyGoalGrams;
    }

    public async Task SetDailyGoalAsync(double grams)
    {
        if (grams <= 0)
            grams = DefaultDailyGoalGrams;

        await _localStorage.SetItemAsync(DailyGoalStorageKey, Math.Round(grams, 1));
    }

    private async Task<List<FibreFoodItem>> GetAllFoodItemsRawAsync()
    {
        return await _localStorage.GetItemAsync<List<FibreFoodItem>>(FoodItemsStorageKey) ?? [];
    }

    private async Task SaveFoodItemsAsync(List<FibreFoodItem> items)
    {
        await _localStorage.SetItemAsync(FoodItemsStorageKey, items);
    }

    private async Task<List<FibreLogEntry>> GetAllLogEntriesRawAsync()
    {
        return await _localStorage.GetItemAsync<List<FibreLogEntry>>(LogEntriesStorageKey) ?? [];
    }

    private async Task SaveLogEntriesAsync(List<FibreLogEntry> entries)
    {
        await _localStorage.SetItemAsync(LogEntriesStorageKey, entries);
    }
}
