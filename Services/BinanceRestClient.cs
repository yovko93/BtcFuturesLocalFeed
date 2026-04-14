using System.Globalization;
using System.Text.Json;
using BtcFuturesLocalFeed.Models;

namespace BtcFuturesLocalFeed.Services;

public sealed class BinanceRestClient : IDisposable
{
    private readonly HttpClient _httpClient;

    public BinanceRestClient(string restBaseUrl)
    {
        _httpClient = new HttpClient
        {
            BaseAddress = new Uri(restBaseUrl),
            Timeout = TimeSpan.FromSeconds(5)
        };
    }

    public async Task<DepthSnapshot> GetDepthSnapshotAsync(
        string symbol,
        int limit,
        CancellationToken cancellationToken)
    {
        var path = $"/fapi/v1/depth?symbol={symbol.ToUpperInvariant()}&limit={limit}";
        using var response = await _httpClient.GetAsync(path, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        var root = doc.RootElement;

        var snapshot = new DepthSnapshot
        {
            LastUpdateId = root.GetProperty("lastUpdateId").GetInt64(),
            Bids = ParseSide(root.GetProperty("bids")),
            Asks = ParseSide(root.GetProperty("asks"))
        };

        return snapshot;
    }

    private static List<(decimal Price, decimal Qty)> ParseSide(JsonElement array)
    {
        var result = new List<(decimal Price, decimal Qty)>(array.GetArrayLength());

        foreach (var level in array.EnumerateArray())
        {
            var price = decimal.Parse(level[0].GetString()!, CultureInfo.InvariantCulture);
            var qty = decimal.Parse(level[1].GetString()!, CultureInfo.InvariantCulture);
            result.Add((price, qty));
        }

        return result;
    }

    public void Dispose() => _httpClient.Dispose();
}