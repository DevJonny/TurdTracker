using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using TurdTracker.Models;

namespace TurdTracker.Services;

public partial class OpenFoodFactsFibreLookupService : IFibreLookupService
{
    private const string SearchEndpoint = "https://search.openfoodfacts.org/search";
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
        var url = $"{SearchEndpoint}?q={encodedQuery}&page_size=20&fields=product_name,brands,nutriments,serving_size";

        using var response = await _httpClient.GetAsync(url, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        if (!TryGetResultsArray(doc.RootElement, out var items))
        {
            return [];
        }

        var results = new List<FibreSearchResult>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var product in items.EnumerateArray())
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

            var brand = GetBrand(product);
            var servingSize = GetTrimmedString(product, "serving_size");

            if (!fiberServing.HasValue && fiber100g.HasValue && !string.IsNullOrWhiteSpace(servingSize))
            {
                var servingGrams = TryParseGramsFromServingSize(servingSize);
                if (servingGrams.HasValue)
                {
                    fiberServing = fiber100g.Value * servingGrams.Value / 100.0;
                }
            }

            var rounded100g = fiber100g.HasValue ? Math.Round(fiber100g.Value, 1) : (double?)null;
            var roundedServing = fiberServing.HasValue ? Math.Round(fiberServing.Value, 1) : (double?)null;

            var dedupeKey = $"{name}|{brand}|{rounded100g}|{roundedServing}";
            if (!seen.Add(dedupeKey))
                continue;

            results.Add(new FibreSearchResult
            {
                Name = name,
                Brand = brand,
                FibrePer100g = rounded100g,
                FibrePerServing = roundedServing,
                ServingSize = servingSize
            });
        }

        return results;
    }

    private static bool TryGetResultsArray(JsonElement root, out JsonElement array)
    {
        if (root.TryGetProperty("hits", out array) && array.ValueKind == JsonValueKind.Array)
            return true;

        if (root.TryGetProperty("products", out array) && array.ValueKind == JsonValueKind.Array)
            return true;

        array = default;
        return false;
    }

    private static string? GetBrand(JsonElement product)
    {
        if (!product.TryGetProperty("brands", out var prop))
            return null;

        if (prop.ValueKind == JsonValueKind.String)
        {
            return CleanBrandTag(prop.GetString());
        }

        if (prop.ValueKind == JsonValueKind.Array)
        {
            var cleaned = new List<string>();
            foreach (var item in prop.EnumerateArray())
            {
                if (item.ValueKind == JsonValueKind.String)
                {
                    var brand = CleanBrandTag(item.GetString());
                    if (!string.IsNullOrWhiteSpace(brand))
                    {
                        cleaned.Add(brand);
                    }
                }
            }

            return cleaned.Count > 0 ? string.Join(", ", cleaned) : null;
        }

        return null;
    }

    private static string? CleanBrandTag(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var trimmed = raw.Trim();
        // Strip language/taxonomy prefixes like "xx:" or "en:"
        if (trimmed.Length > 3 && trimmed[2] == ':' && char.IsLetter(trimmed[0]) && char.IsLetter(trimmed[1]))
        {
            trimmed = trimmed[3..].Trim();
        }

        return string.IsNullOrWhiteSpace(trimmed) ? null : trimmed;
    }

    private static double? TryParseGramsFromServingSize(string servingSize)
    {
        var match = ServingGramsRegex().Match(servingSize);
        if (!match.Success)
            return null;

        if (double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var grams) &&
            grams > 0 && grams <= 2000)
        {
            return grams;
        }

        return null;
    }

    [GeneratedRegex(@"(\d+(?:\.\d+)?)\s*g\b", RegexOptions.IgnoreCase)]
    private static partial Regex ServingGramsRegex();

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
