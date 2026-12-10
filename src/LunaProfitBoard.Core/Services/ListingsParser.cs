using System.Text.Json;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>
/// Parses Universalis listing and data center responses. The shapes are those documented by Universalis and
/// not yet confirmed against live responses in this repo; fixtures are hand-written to match.
/// </summary>
public static class ListingsParser
{
    /// <summary>Parses a listings response body.</summary>
    /// <param name="json">The body.</param>
    /// <param name="requested">The item ids that were asked for.</param>
    /// <exception cref="FormatException">The body is blank, not JSON, or not an object.</exception>
    public static ListingsResponse Parse(string json, IReadOnlyCollection<uint> requested)
    {
        ArgumentNullException.ThrowIfNull(requested);
        using var doc = ParseDocument(json);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("Listings response is not a JSON object.");
        }

        var ids = requested.Distinct().ToList();
        var byId = new Dictionary<uint, IReadOnlyList<MaterialListing>>();

        if (root.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Object)
        {
            // Multi-item shape: items keyed by id.
            foreach (var prop in items.EnumerateObject())
            {
                if (uint.TryParse(prop.Name, out var id) && ids.Contains(id))
                {
                    byId[id] = ReadListings(prop.Value);
                }
            }
        }
        else
        {
            // Single-item shape: the item view is the root.
            uint id;
            if (root.TryGetProperty("itemID", out var itemId) && itemId.ValueKind == JsonValueKind.Number && itemId.TryGetUInt32(out var parsedId))
            {
                id = parsedId;
            }
            else if (ids.Count == 1)
            {
                id = ids[0];
            }
            else
            {
                throw new FormatException("Single-item response has no itemID and several ids were requested.");
            }

            if (ids.Contains(id))
            {
                byId[id] = ReadListings(root);
            }
        }

        var result = ids.Select(id => new MaterialListings(id, byId.TryGetValue(id, out var l) ? l : Array.Empty<MaterialListing>())).ToList();
        return new ListingsResponse(result, Array.Empty<uint>());
    }

    /// <summary>Parses a data centers response body.</summary>
    /// <param name="json">The body.</param>
    /// <exception cref="FormatException">The body is blank, not JSON, or not an array.</exception>
    public static IReadOnlyList<UniversalisDataCenter> ParseDataCenters(string json)
    {
        using var doc = ParseDocument(json);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
        {
            throw new FormatException("Data centers response is not a JSON array.");
        }

        var result = new List<UniversalisDataCenter>();
        foreach (var entry in doc.RootElement.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object
                || !entry.TryGetProperty("name", out var name)
                || name.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(name.GetString()))
            {
                continue;
            }

            var region = entry.TryGetProperty("region", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() ?? "" : "";
            var worlds = new List<uint>();
            if (entry.TryGetProperty("worlds", out var w) && w.ValueKind == JsonValueKind.Array)
            {
                foreach (var world in w.EnumerateArray())
                {
                    if (world.ValueKind == JsonValueKind.Number && world.TryGetUInt32(out var worldId))
                    {
                        worlds.Add(worldId);
                    }
                }
            }

            result.Add(new UniversalisDataCenter(name.GetString()!, region, worlds));
        }

        return result;
    }

    private static JsonDocument ParseDocument(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new FormatException("Response body is blank.");
        }

        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new FormatException("Response body is not valid JSON.", ex);
        }
    }

    private static IReadOnlyList<MaterialListing> ReadListings(JsonElement item)
    {
        var list = new List<MaterialListing>();
        if (item.ValueKind != JsonValueKind.Object
            || !item.TryGetProperty("listings", out var listings)
            || listings.ValueKind != JsonValueKind.Array)
        {
            return list;
        }

        foreach (var l in listings.EnumerateArray())
        {
            if (l.ValueKind == JsonValueKind.Object
                && l.TryGetProperty("pricePerUnit", out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetInt64(out var price)
                && l.TryGetProperty("quantity", out var q) && q.ValueKind == JsonValueKind.Number && q.TryGetInt32(out var quantity)
                && price > 0 && quantity > 0)
            {
                list.Add(new MaterialListing(price, quantity));
            }
        }

        return list;
    }
}
