using System.Net;
using System.Text;
using FluentAssertions;
using TurdTracker.Services;
using TurdTracker.Tests.Fakes;
using Xunit;

namespace TurdTracker.Tests.Services;

public class OpenFoodFactsFibreLookupServiceTests
{
    [Fact]
    public async Task SearchAsync_BlankQuery_ReturnsEmptyWithoutHttpCall()
    {
        var handler = new FakeHttpMessageHandler();
        var sut = new OpenFoodFactsFibreLookupService(new HttpClient(handler));

        var results = await sut.SearchAsync("   ", TestContext.Current.CancellationToken);

        results.Should().BeEmpty();
        handler.SentRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task SearchAsync_ParsesSearchALiciousHitsWithBrandPrefixesAndServingGrams()
    {
        const string json = """
        {
          "hits": [
            {
              "product_name": "Weetabix Original",
              "brands": ["xx:Weetabix"],
              "serving_size": "37.5g (2 biscuits)",
              "nutriments": {
                "fiber_100g": 10.0
              }
            },
            {
              "product_name": "Red Lentils",
              "brands": [],
              "nutriments": {
                "fiber_100g": "7.9"
              }
            },
            {
              "product_name": "No Fibre Product",
              "nutriments": {}
            },
            {
              "product_name": "",
              "nutriments": {
                "fiber_100g": 5.0
              }
            }
          ]
        }
        """;

        var handler = new FakeHttpMessageHandler()
            .RespondTo("search.openfoodfacts.org", new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json")
            });

        var sut = new OpenFoodFactsFibreLookupService(new HttpClient(handler));

        var results = await sut.SearchAsync("weetabix", TestContext.Current.CancellationToken);

        results.Should().HaveCount(2);

        results[0].Name.Should().Be("Weetabix Original");
        results[0].Brand.Should().Be("Weetabix");
        results[0].FibrePer100g.Should().Be(10.0);
        results[0].FibrePerServing.Should().Be(3.8);
        results[0].RecommendedFibreGrams.Should().Be(3.8);
        results[0].RecommendedServingLabel.Should().Be("37.5g (2 biscuits)");

        results[1].Name.Should().Be("Red Lentils");
        results[1].Brand.Should().BeNull();
        results[1].FibrePer100g.Should().Be(7.9);
        results[1].FibrePerServing.Should().BeNull();
        results[1].RecommendedFibreGrams.Should().Be(7.9);
        results[1].RecommendedServingLabel.Should().Be("100g");
    }

    [Fact]
    public async Task SearchAsync_HttpError_ThrowsHttpRequestException()
    {
        var handler = new FakeHttpMessageHandler()
            .WithDefault(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        var sut = new OpenFoodFactsFibreLookupService(new HttpClient(handler));

        var act = async () => await sut.SearchAsync("oats", TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<HttpRequestException>();
    }
}
