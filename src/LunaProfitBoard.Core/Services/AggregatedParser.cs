using System.Text.Json;
using LunaProfitBoard.Core.Models;

namespace LunaProfitBoard.Core.Services;

/// <summary>Turns a market response body into an <see cref="AggregatedResponse"/>.</summary>
public static class AggregatedParser
{
    /// <summary>
    /// Parses a response body. Throws <see cref="FormatException"/> when the text is blank, not JSON, not an object,
    /// has neither a results nor a failed-items list, or either of those is not an array. A value that is absent
    /// or of the wrong type becomes "no data" (null), never zero.
    /// </summary>
    /// <param name="json">The response body.</param>
    /// <param name="requestedIds">The items that were asked for; any that came back in neither list are reported as failed.</param>
    /// <param name="homeWorldId">The home world id, used to pick its upload time.</param>
    public static AggregatedResponse Parse(string json, IReadOnlyCollection<uint> requestedIds, uint homeWorldId)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new FormatException("The response body is empty.");
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            throw new FormatException("The response body is not JSON.", ex);
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("The response body is not a JSON object.");
            }

            var hasResults = root.TryGetProperty("results", out var results);
            var hasFailed = root.TryGetProperty("failedItems", out var failedItems);
            if (!hasResults && !hasFailed)
            {
                throw new FormatException("The response has neither results nor failedItems.");
            }

            if ((hasResults && results.ValueKind != JsonValueKind.Array) || (hasFailed && failedItems.ValueKind != JsonValueKind.Array))
            {
                throw new FormatException("results and failedItems must be arrays.");
            }

            var items = new List<ItemMarket>();
            var seen = new HashSet<uint>();
            if (hasResults)
            {
                foreach (var entry in results.EnumerateArray())
                {
                    if (entry.ValueKind == JsonValueKind.Object
                        && Id(entry, "itemId") is { } id
                        && seen.Add(id))
                    {
                        items.Add(ParseItem(entry, id, homeWorldId));
                    }
                }
            }

            var failed = new List<uint>();
            if (hasFailed)
            {
                foreach (var f in failedItems.EnumerateArray())
                {
                    if (f.ValueKind == JsonValueKind.Number && f.TryGetUInt32(out var fid) && !seen.Contains(fid) && !failed.Contains(fid))
                    {
                        failed.Add(fid);
                    }
                }
            }

            foreach (var req in requestedIds)
            {
                if (!seen.Contains(req) && !failed.Contains(req))
                {
                    failed.Add(req);
                }
            }

            return new AggregatedResponse(items, failed);
        }
    }

    private static ItemMarket ParseItem(JsonElement entry, uint id, uint homeWorldId) =>
        new(id, ParseQuality(entry, "nq"), ParseQuality(entry, "hq"), HomeUploadTime(entry, homeWorldId));

    private static QualityMarket ParseQuality(JsonElement item, string key)
    {
        if (!item.TryGetProperty(key, out var q) || q.ValueKind != JsonValueKind.Object)
        {
            return QualityMarket.Empty;
        }

        var min = ScopedD(q, "minListing", "price");
        return new QualityMarket(
            new ScopedLong(Whole(min.World), Whole(min.DataCenter)),
            ScopedD(q, "averageSalePrice", "price"),
            ScopedD(q, "dailySaleVelocity", "quantity"));
    }

    // Listing prices are whole gil; a fractional one is rounded rather than truncated.
    private static long? Whole(double? v) => v is null ? null : (long)Math.Round(v.Value, MidpointRounding.AwayFromZero);

    private static ScopedDouble ScopedD(JsonElement q, string stat, string field)
    {
        if (!q.TryGetProperty(stat, out var s) || s.ValueKind != JsonValueKind.Object)
        {
            return new ScopedDouble(null, null);
        }

        return new ScopedDouble(Figure(s, "world", field), Figure(s, "dc", field));
    }

    private static double? Figure(JsonElement stat, string scope, string field)
    {
        if (stat.TryGetProperty(scope, out var o)
            && o.ValueKind == JsonValueKind.Object
            && o.TryGetProperty(field, out var v)
            && v.ValueKind == JsonValueKind.Number
            && v.TryGetDouble(out var d)
            && double.IsFinite(d))
        {
            return d;
        }

        return null;
    }

    private static DateTimeOffset? HomeUploadTime(JsonElement item, uint homeWorldId)
    {
        if (!item.TryGetProperty("worldUploadTimes", out var times) || times.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var t in times.EnumerateArray())
        {
            if (t.ValueKind == JsonValueKind.Object && Id(t, "worldId") == homeWorldId)
            {
                // The first entry for the home world decides, usable or not.
                if (t.TryGetProperty("timestamp", out var ts)
                    && ts.ValueKind == JsonValueKind.Number
                    && ts.TryGetInt64(out var ms)
                    && ms >= DateTimeOffset.MinValue.ToUnixTimeMilliseconds()
                    && ms <= DateTimeOffset.MaxValue.ToUnixTimeMilliseconds())
                {
                    return DateTimeOffset.FromUnixTimeMilliseconds(ms);
                }

                return null;
            }
        }

        return null;
    }

    private static uint? Id(JsonElement obj, string key) =>
        obj.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetUInt32(out var id) ? id : null;
}
