using System.Globalization;
using System.Text.Json;
using BtcFuturesLocalFeed.Models;

namespace BtcFuturesLocalFeed.Services;

public sealed class TradeAndMarkPriceFeed
{
    private readonly BinanceWsClient _client;
    private readonly BtcFuturesState _state;
    private readonly string _symbolLower;

    public TradeAndMarkPriceFeed(BinanceWsClient client, BtcFuturesState state, string symbol)
    {
        _client = client;
        _state = state;
        _symbolLower = symbol.ToLowerInvariant();
    }

    public Task RunAsync(CancellationToken cancellationToken)
    {
        return _client.RunAsync(ProcessMessageAsync, "TRADE_MARK_FEED", cancellationToken);
    }

    private Task ProcessMessageAsync(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            var stream = root.GetProperty("stream").GetString();
            var data = root.GetProperty("data");
            var localTimeUtc = DateTime.UtcNow;

            switch (stream)
            {
                case var s when s == $"{_symbolLower}@aggTrade":
                    {
                        var price = decimal.Parse(data.GetProperty("p").GetString()!, CultureInfo.InvariantCulture);
                        var qty = decimal.Parse(data.GetProperty("q").GetString()!, CultureInfo.InvariantCulture);
                        var exchTimeUtc = DateTimeOffset
                            .FromUnixTimeMilliseconds(data.GetProperty("T").GetInt64())
                            .UtcDateTime;

                        _state.UpdateTrade(price, qty, exchTimeUtc, localTimeUtc);
                        break;
                    }

                case var s when s == $"{_symbolLower}@markPrice@1s":
                    {
                        var mark = decimal.Parse(data.GetProperty("p").GetString()!, CultureInfo.InvariantCulture);
                        var index = decimal.Parse(data.GetProperty("i").GetString()!, CultureInfo.InvariantCulture);
                        var exchTimeUtc = DateTimeOffset
                            .FromUnixTimeMilliseconds(data.GetProperty("E").GetInt64())
                            .UtcDateTime;

                        _state.UpdateMark(mark, index, exchTimeUtc, localTimeUtc);
                        break;
                    }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"TRADE_MARK_FEED parse error: {ex.Message}");
        }

        return Task.CompletedTask;
    }
}