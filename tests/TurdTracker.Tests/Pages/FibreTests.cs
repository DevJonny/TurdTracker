using Bunit;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor;
using MudBlazor.Services;
using TurdTracker.Models;
using TurdTracker.Pages;
using TurdTracker.Services;
using TurdTracker.Tests.Fakes;
using Xunit;

namespace TurdTracker.Tests.Pages;

public class FibreTests : IAsyncDisposable
{
    private readonly BunitContext _ctx;
    private readonly FakeFibreService _fibreService;
    private readonly FakeFibreLookupService _lookupService;
    private readonly FakeSyncService _syncService;

    public FibreTests()
    {
        _ctx = new BunitContext();
        _ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        _ctx.Services.AddMudServices();

        _fibreService = new FakeFibreService();
        _lookupService = new FakeFibreLookupService();
        _syncService = new FakeSyncService();

        _ctx.Services.AddSingleton<IFibreService>(_fibreService);
        _ctx.Services.AddSingleton<IFibreLookupService>(_lookupService);
        _ctx.Services.AddSingleton<ISyncService>(_syncService);
    }

    public async ValueTask DisposeAsync()
    {
        await _ctx.DisposeAsync();
    }

    [Fact]
    public void RendersDailySummaryAndGoal()
    {
        _fibreService.DailyGoal = 30.0;
        _fibreService.SeedLogEntries(new FibreLogEntry
        {
            Name = "Porridge Oats",
            Servings = 1,
            FibreGramsPerServing = 4.5,
            ServingLabel = "1 bowl",
            Timestamp = DateTime.Now
        });

        var cut = _ctx.Render<Fibre>();

        cut.Markup.Should().Contain("4.5g");
        cut.Markup.Should().Contain("/ 30g goal");
        cut.Markup.Should().Contain("Porridge Oats");
    }

    [Fact]
    public void QuickLogFromSavedFoods_AddsLogEntryAndUpdatesTotal()
    {
        _fibreService.SeedFoodItems(new FibreFoodItem
        {
            Name = "Chia Seeds",
            FibreGramsPerServing = 5.0,
            ServingLabel = "1 tbsp"
        });

        var cut = _ctx.Render<Fibre>();
        cut.Markup.Should().Contain("Chia Seeds");
        cut.Markup.Should().Contain("0g");

        var logButton = cut.FindAll("button").First(b => b.TextContent.Trim().Equals("Log", StringComparison.OrdinalIgnoreCase));
        logButton.Click();

        cut.WaitForState(() => cut.Markup.Contains("5g"));
        cut.Markup.Should().Contain("5g");
        _fibreService.MethodCalls.Should().Contain(nameof(IFibreService.AddLogEntryAsync));
    }

    [Fact]
    public void AdjustLogServings_UpdatesTotalFibre()
    {
        _fibreService.SeedLogEntries(new FibreLogEntry
        {
            Name = "Apple",
            Servings = 1.0,
            FibreGramsPerServing = 4.0,
            ServingLabel = "1 medium",
            Timestamp = DateTime.Now
        });

        var cut = _ctx.Render<Fibre>();
        cut.Markup.Should().Contain("4g");

        var increaseBtn = cut.Find("button[aria-label='Increase servings of Apple']");
        increaseBtn.Click();

        cut.WaitForState(() => cut.Markup.Contains("6g"));
        cut.Markup.Should().Contain("6g");
        _fibreService.MethodCalls.Should().Contain(nameof(IFibreService.UpdateLogEntryAsync));
    }

    [Fact]
    public void OnDataMerged_RefreshesSavedFoodsAndDailyTotal()
    {
        var cut = _ctx.Render<Fibre>();
        cut.Markup.Should().Contain("0g");

        _fibreService.SeedFoodItems(new FibreFoodItem
        {
            Name = "Black Beans",
            FibreGramsPerServing = 7.5,
            ServingLabel = "1/2 cup"
        });
        _fibreService.SeedLogEntries(new FibreLogEntry
        {
            Name = "Black Beans",
            Servings = 1,
            FibreGramsPerServing = 7.5,
            ServingLabel = "1/2 cup",
            Timestamp = DateTime.Now
        });

        _syncService.RaiseOnDataMerged();

        cut.WaitForState(() => cut.Markup.Contains("Black Beans") && cut.Markup.Contains("7.5g"));
        cut.Markup.Should().Contain("7.5g");
    }
}
