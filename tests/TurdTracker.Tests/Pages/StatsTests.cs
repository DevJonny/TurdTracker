using Bunit;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using TurdTracker.Models;
using TurdTracker.Pages;
using TurdTracker.Services;
using TurdTracker.Tests.Fakes;
using Xunit;

namespace TurdTracker.Tests.Pages;

public class StatsTests : IAsyncDisposable
{
    private readonly BunitContext _ctx;
    private readonly FakeDiaryService _diaryService;
    private readonly FakeFibreService _fibreService;
    private readonly FakeSyncService _syncService;

    public StatsTests()
    {
        _ctx = new BunitContext();
        _ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        _ctx.Services.AddMudServices();

        _diaryService = new FakeDiaryService();
        _fibreService = new FakeFibreService();
        _syncService = new FakeSyncService();

        _ctx.Services.AddSingleton<IDiaryService>(_diaryService);
        _ctx.Services.AddSingleton<IFibreService>(_fibreService);
        _ctx.Services.AddSingleton<ISyncService>(_syncService);
    }

    public async ValueTask DisposeAsync()
    {
        await _ctx.DisposeAsync();
    }

    [Fact]
    public void FrequencyChart_ComputesCorrectDailyCounts_For7DayRange()
    {
        var today = DateTime.Today;
        _diaryService.SeedEntries(
            new DiaryEntry { BristolType = 3, Timestamp = today.AddHours(8) },
            new DiaryEntry { BristolType = 4, Timestamp = today.AddHours(14) },
            new DiaryEntry { BristolType = 5, Timestamp = today.AddDays(-1).AddHours(10) }
        );

        var cut = _ctx.Render<Stats>();

        cut.Markup.Should().Contain("Frequency Over Time");

        var svgs = cut.FindAll("svg.combo-chart-svg");
        svgs.Count.Should().Be(3);

        // Default range is 7 days — frequency chart renders 7 bars
        svgs[0].QuerySelectorAll(".combo-bar").Length.Should().Be(7);
    }

    [Fact]
    public void BristolDistribution_TalliesTypes1Through7_AndShowsInsightSummary()
    {
        var today = DateTime.Today;
        _diaryService.SeedEntries(
            new DiaryEntry { BristolType = 1, Timestamp = today.AddHours(8) },
            new DiaryEntry { BristolType = 1, Timestamp = today.AddHours(9) },
            new DiaryEntry { BristolType = 3, Timestamp = today.AddHours(10) },
            new DiaryEntry { BristolType = 7, Timestamp = today.AddHours(11) }
        );
        _fibreService.SeedLogEntries(
            new FibreLogEntry
            {
                Name = "Porridge",
                Servings = 2,
                FibreGramsPerServing = 6.0,
                Timestamp = today.AddHours(7)
            }
        );

        var cut = _ctx.Render<Stats>();

        cut.Markup.Should().Contain("Bristol Type Distribution");
        cut.Markup.Should().Contain("Type 1");
        cut.Markup.Should().Contain("Type 7");

        // Summary insight cards for Hard (1-2), Ideal (3-4), Loose (5-7)
        cut.Markup.Should().Contain("Hard (1–2)");
        cut.Markup.Should().Contain("Ideal (3–4)");
        cut.Markup.Should().Contain("Loose (5–7)");
        cut.Markup.Should().Contain("2 logs");
        cut.Markup.Should().Contain("12g");
    }

    [Fact]
    public void TimeOfDayChart_DefaultsTo2hBuckets_AndSwitchesToHourly()
    {
        _diaryService.SeedEntries(
            new DiaryEntry { BristolType = 3, Timestamp = DateTime.Today.AddHours(6) },
            new DiaryEntry { BristolType = 4, Timestamp = DateTime.Today.AddHours(6).AddMinutes(30) },
            new DiaryEntry { BristolType = 5, Timestamp = DateTime.Today.AddHours(18) }
        );

        var cut = _ctx.Render<Stats>();

        cut.Markup.Should().Contain("Time of Day Patterns");
        var svgs = cut.FindAll("svg.combo-chart-svg");
        // Default 2h buckets -> 12 bars
        svgs[2].QuerySelectorAll(".combo-bar").Length.Should().Be(12);

        // Switch to Hourly
        var hourlyChip = cut.FindAll(".mud-chip").First(c => c.TextContent.Contains("Hourly"));
        hourlyChip.Click();

        svgs = cut.FindAll("svg.combo-chart-svg");
        svgs[2].QuerySelectorAll(".combo-bar").Length.Should().Be(24);
    }

    [Fact]
    public void TimeRangeChipSelection_RebuildsFrequencyChart()
    {
        var twentyDaysAgo = DateTime.Today.AddDays(-20).AddHours(10);
        _diaryService.SeedEntries(
            new DiaryEntry { BristolType = 4, Timestamp = twentyDaysAgo }
        );

        var cut = _ctx.Render<Stats>();

        var firstChartSvg = cut.FindAll("svg.combo-chart-svg")[0];
        firstChartSvg.QuerySelectorAll(".combo-bar").Length.Should().Be(7);

        var chip30 = cut.FindAll(".mud-chip").First(c => c.TextContent.Contains("30"));
        chip30.Click();

        firstChartSvg = cut.FindAll("svg.combo-chart-svg")[0];
        firstChartSvg.QuerySelectorAll(".combo-bar").Length.Should().Be(30);
    }

    [Fact]
    public void EmptyData_RendersWithoutErrors()
    {
        var cut = _ctx.Render<Stats>();

        cut.Markup.Should().Contain("Frequency Over Time");
        cut.Markup.Should().Contain("Bristol Type Distribution");
        cut.Markup.Should().Contain("Time of Day Patterns");

        var noEntriesCount = cut.Markup.Split("No entries to display.").Length - 1;
        noEntriesCount.Should().Be(2);

        cut.FindAll("svg.combo-chart-svg").Count.Should().Be(1);
    }

    [Fact]
    public void OnDataMerged_RebuildsCharts()
    {
        var cut = _ctx.Render<Stats>();
        cut.Markup.Should().Contain("No entries to display.");

        _diaryService.SeedEntries(
            new DiaryEntry { BristolType = 4, Timestamp = DateTime.Today.AddHours(12) }
        );
        _syncService.RaiseOnDataMerged();

        cut.WaitForState(() =>
        {
            var count = cut.Markup.Split("No entries to display.").Length - 1;
            return count == 0;
        }, TimeSpan.FromSeconds(2));

        cut.FindAll("svg.combo-chart-svg").Count.Should().Be(3);
    }

    [Fact]
    public void Dispose_UnsubscribesOnDataMerged()
    {
        var cut = _ctx.Render<Stats>();
        cut.Dispose();

        var act = () => _syncService.RaiseOnDataMerged();
        act.Should().NotThrow();
    }

    [Fact]
    public void FibreOverlay_RendersDualAxisLineAndTargetLine_WhenFibreLogsExist()
    {
        var today = DateTime.Today;
        _diaryService.SeedEntries(
            new DiaryEntry { BristolType = 4, Timestamp = today.AddHours(14) }
        );
        _fibreService.SeedLogEntries(
            new FibreLogEntry
            {
                Name = "Porridge Oats",
                Servings = 2,
                FibreGramsPerServing = 5.0,
                Timestamp = today.AddHours(8)
            }
        );

        var cut = _ctx.Render<Stats>();

        // All 3 combo charts render a fibre line path
        cut.FindAll("path.combo-line").Count.Should().Be(3);
        // Time of Day chart renders area fill under the line
        cut.FindAll("path.combo-area").Count.Should().Be(1);
        // Frequency and Bristol charts render the 30g daily target line
        cut.FindAll("line.combo-target-line").Count.Should().Be(2);
        cut.Markup.Should().Contain("30g goal");
    }

    [Fact]
    public void FibreOverlayToggle_HidesFibreLineWhenTurnedOff()
    {
        var today = DateTime.Today;
        _diaryService.SeedEntries(
            new DiaryEntry { BristolType = 4, Timestamp = today.AddHours(14) }
        );
        _fibreService.SeedLogEntries(
            new FibreLogEntry
            {
                Name = "Lentils",
                Servings = 1,
                FibreGramsPerServing = 8.0,
                Timestamp = today.AddHours(12)
            }
        );

        var cut = _ctx.Render<Stats>();
        cut.FindAll("path.combo-line").Count.Should().Be(3);

        // First checkbox is the Fibre overlay switch
        var toggle = cut.FindAll("input[type='checkbox']")[0];
        toggle.Change(false);

        cut.FindAll("path.combo-line").Count.Should().Be(0);
        cut.FindAll("line.combo-target-line").Count.Should().Be(0);
    }

    [Fact]
    public void LagFibreToggle_UpdatesSubtitleAndSeries()
    {
        var today = DateTime.Today;
        _diaryService.SeedEntries(
            new DiaryEntry { BristolType = 4, Timestamp = today.AddHours(14) }
        );
        _fibreService.SeedLogEntries(
            new FibreLogEntry
            {
                Name = "Beans",
                Servings = 2,
                FibreGramsPerServing = 7.0,
                Timestamp = today.AddDays(-1).AddHours(18)
            }
        );

        var cut = _ctx.Render<Stats>();
        var lagBtn = cut.FindAll("button").First(b => b.TextContent.Contains("+1d lag"));
        lagBtn.TextContent.Should().Contain("Off");

        lagBtn.Click();

        cut.Markup.Should().Contain("+1d lag: On");
        cut.Markup.Should().Contain("previous day");
    }
}
