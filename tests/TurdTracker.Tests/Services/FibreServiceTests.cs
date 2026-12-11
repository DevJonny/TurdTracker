using FluentAssertions;
using TurdTracker.Models;
using TurdTracker.Services;
using TurdTracker.Tests.Fakes;
using Xunit;

namespace TurdTracker.Tests.Services;

public class FibreServiceTests
{
    private readonly FakeLocalStorageService _localStorage = new();
    private readonly FibreService _sut;

    public FibreServiceTests()
    {
        _sut = new FibreService(_localStorage);
    }

    [Fact]
    public async Task AddFoodItemAsync_PersistsAndReturnsSortedItems_AndFiresOnDataChanged()
    {
        var fired = 0;
        _sut.OnDataChanged += () => fired++;

        await _sut.AddFoodItemAsync(new FibreFoodItem { Name = "Oats", FibreGramsPerServing = 4.0 });
        await _sut.AddFoodItemAsync(new FibreFoodItem { Name = "Apple", FibreGramsPerServing = 4.4 });

        var items = await _sut.GetFoodItemsAsync();
        items.Should().HaveCount(2);
        items[0].Name.Should().Be("Apple");
        items[1].Name.Should().Be("Oats");
        items.All(i => i.LastModified != default).Should().BeTrue();
        fired.Should().Be(2);
    }

    [Fact]
    public async Task DeleteFoodItemAsync_SoftDeletesAndExcludesFromGetFoodItems()
    {
        var item = new FibreFoodItem { Name = "Lentils", FibreGramsPerServing = 7.9 };
        await _sut.AddFoodItemAsync(item);

        await _sut.DeleteFoodItemAsync(item.Id);

        var active = await _sut.GetFoodItemsAsync();
        var all = await _sut.GetAllFoodItemsIncludingDeletedAsync();

        active.Should().BeEmpty();
        all.Should().HaveCount(1);
        all[0].IsDeleted.Should().BeTrue();
    }

    [Fact]
    public async Task AddAndFilterLogEntriesByDateAsync_ReturnsOnlyMatchingDate()
    {
        var today = DateTime.Today.AddHours(9);
        var yesterday = DateTime.Today.AddDays(-1).AddHours(12);

        await _sut.AddLogEntryAsync(new FibreLogEntry
        {
            Name = "Oats",
            Servings = 1,
            FibreGramsPerServing = 4.0,
            Timestamp = today
        });
        await _sut.AddLogEntryAsync(new FibreLogEntry
        {
            Name = "Broccoli",
            Servings = 2,
            FibreGramsPerServing = 2.6,
            Timestamp = yesterday
        });

        var todayLogs = await _sut.GetLogEntriesByDateAsync(DateTime.Today);
        var yesterdayLogs = await _sut.GetLogEntriesByDateAsync(DateTime.Today.AddDays(-1));

        todayLogs.Should().ContainSingle(l => l.Name == "Oats");
        yesterdayLogs.Should().ContainSingle(l => l.Name == "Broccoli" && l.TotalFibreGrams == 5.2);
    }

    [Fact]
    public async Task UpdateAndDeleteLogEntryAsync_UpdatesServingsAndSoftDeletes()
    {
        var entry = new FibreLogEntry
        {
            Name = "Pear",
            Servings = 1.0,
            FibreGramsPerServing = 5.5,
            Timestamp = DateTime.Now
        };
        await _sut.AddLogEntryAsync(entry);

        entry.Servings = 2.0;
        await _sut.UpdateLogEntryAsync(entry);

        var updated = await _sut.GetLogEntriesAsync();
        updated.Should().ContainSingle(e => e.TotalFibreGrams == 11.0);

        await _sut.DeleteLogEntryAsync(entry.Id);

        (await _sut.GetLogEntriesAsync()).Should().BeEmpty();
        (await _sut.GetAllLogEntriesIncludingDeletedAsync()).Should().ContainSingle(e => e.IsDeleted);
    }

    [Fact]
    public async Task DailyGoal_DefaultsTo30g_AndPersistsCustomValue()
    {
        (await _sut.GetDailyGoalAsync()).Should().Be(30.0);

        await _sut.SetDailyGoalAsync(35.5);
        (await _sut.GetDailyGoalAsync()).Should().Be(35.5);

        await _sut.SetDailyGoalAsync(0);
        (await _sut.GetDailyGoalAsync()).Should().Be(30.0);
    }
}
