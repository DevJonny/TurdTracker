using System.Globalization;
using System.Text.Json;
using TurdTracker.Models;

namespace TurdTracker.Services;

public class OpenFoodFactsFibreLookupService : IFibreLookupService
{
    private const string SearchEndpoint = "https://world.openfoodfacts.org/cgi/search.pl";
    private readonly HttpClient _httpClient;

    public OpenFoodFactsFibreLookupService(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<List<FibreSearchResult>> SearchAsync(string query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            return [];

        var encodedQuery = Uri.EscapeDataString(query.Trim());
        var url = $"{SearchEndpoint}?search_terms={encodedQuery}&search_simple=1&action=process&json=1&page_size=15&fields=product_name,brands,nutriments,serving_size";

        using var response = await _httpClient.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        if (!doc.RootElement.TryGetProperty("products", out var products) ||
            products.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var results = new List<FibreSearchResult>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var product in products.EnumerateArray())
        {
            var name = GetTrimmedString(product, "product_name");
            if (string.IsNullOrWhiteSpace(name))
                continue;

            if (!product.TryGetProperty("nutriments", out var nutriments) ||
                nutriments.ValueKind != JsonValueKind.Object)
                continue;

            var fiber100g = GetNullableDouble(nutriments, "fiber_100g");
            var fiberServing = GetNullableDouble(nutriments, "fiber_serving");

            if (!fiber100g.HasValue && !fiberServing.HasValue)
                continue;

            var brand = GetTrimmedString(product, "brands");
            var servingSize = GetTrimmedString(product, "serving_size");

            var dedupeKey = $"{name}|{brand}|{fiber100g}|{fiberServing}";
            if (!seen.Add(dedupeKey))
                continue;

            results.Add(new FibreSearchResult
            {
                Name = name,
                Brand = brand,
                FibrePer100g = fiber100g.HasValue ? Math.Round(fiber100g.Value, 1) : null,
                FibrePerServing = fiberServing.HasValue ? Math.Round(fiberServing.Value, 1) : null,
                ServingSize = servingSize
            });
        }

        return results;
    }

    private static string? GetTrimmedString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var prop) || prop.ValueKind != JsonValueKind.String)
            return null;

        var value = prop.GetString()?.Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private static double? GetNullableDouble(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var prop))
            return null;

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDouble(out var number))
        {
            return number >= 0 && !double.IsNaN(number) && !double.IsInfinity(number) ? number : null;
        }

        if (prop.ValueKind == JsonValueKind.String &&
            double.TryParse(prop.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
        {
            return parsed >= 0 && !double.IsNaN(parsed) && !double.IsInfinity(parsed) ? parsed : null;
        }

        return null;
    }
}
