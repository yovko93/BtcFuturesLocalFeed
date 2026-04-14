using System.Globalization;
using System.Text.Json;
using System.Threading.Channels;
using BtcFuturesLocalFeed.Models;

namespace BtcFuturesLocalFeed.Services;

public sealed class DepthFeed
{
    private readonly BinanceWsClient _client;
    private readonly BinanceRestClient _restClient;
    private readonly LocalOrderBook _orderBook;
    private readonly string _symbol;
    private readonly int _snapshotLimit;

    private bool _snapshotLoaded;
    private long _snapshotLastUpdateId;
    private long _lastAppliedFinalUpdateId;
    private bool _waitingForBridgeEvent = true;

    public DepthFeed(
        BinanceWsClient client,
        BinanceRestClient restClient,
        LocalOrderBook orderBook,
        string symbol,
        int snapshotLimit)
    {
        _client = client;
        _restClient = restClient;
        _orderBook = orderBook;
        _symbol = symbol;
        _snapshotLimit = snapshotLimit;
    }

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var channel = Channel.CreateUnbounded<string>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = true
        });

        using var reg = cancellationToken.Register(() => channel.Writer.TryComplete());

        var producerTask = _client.RunAsync(
            json => channel.Writer.WriteAsync(json, cancellationToken).AsTask(),
            "DEPTH_FEED",
            cancellationToken);

        var consumerTask = ProcessLoopAsync(channel.Reader, cancellationToken);

        await Task.WhenAll(producerTask, consumerTask);
    }

    private async Task ProcessLoopAsync(ChannelReader<string> reader, CancellationToken cancellationToken)
    {
        await foreach (var json in reader.ReadAllAsync(cancellationToken))
        {
            DepthUpdateEvent ev;

            try
            {
                ev = ParseDepthEvent(json);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"DEPTH_FEED parse error: {ex.Message}");
                continue;
            }

            if (!_snapshotLoaded)
            {
                await LoadSnapshotAsync(cancellationToken);
            }

            if (ev.FinalUpdateId < _snapshotLastUpdateId)
            {
                continue;
            }

            if (_waitingForBridgeEvent)
            {
                if (ev.FirstUpdateId <= _snapshotLastUpdateId && ev.FinalUpdateId >= _snapshotLastUpdateId)
                {
                    ApplyDepthEvent(ev);
                    _lastAppliedFinalUpdateId = ev.FinalUpdateId;
                    _waitingForBridgeEvent = false;
                    continue;
                }

                if (ev.FirstUpdateId > _snapshotLastUpdateId)
                {
                    Console.WriteLine("DEPTH_FEED bridge event missing. Resync.");
                    await ResyncAsync(cancellationToken);
                }

                continue;
            }

            if (ev.PreviousFinalUpdateId != _lastAppliedFinalUpdateId)
            {
                Console.WriteLine(
                    $"DEPTH_FEED gap detected. expected pu={_lastAppliedFinalUpdateId}, got pu={ev.PreviousFinalUpdateId}. Resync.");
                await ResyncAsync(cancellationToken);
                continue;
            }

            ApplyDepthEvent(ev);
            _lastAppliedFinalUpdateId = ev.FinalUpdateId;
        }
    }

    private async Task LoadSnapshotAsync(CancellationToken cancellationToken)
    {
        var snapshot = await _restClient.GetDepthSnapshotAsync(_symbol, _snapshotLimit, cancellationToken);

        _orderBook.ResetFromSnapshot(snapshot.LastUpdateId, snapshot.Bids, snapshot.Asks);

        _snapshotLastUpdateId = snapshot.LastUpdateId;
        _snapshotLoaded = true;
        _waitingForBridgeEvent = true;
        _lastAppliedFinalUpdateId = 0;

        Console.WriteLine($"DEPTH_FEED snapshot loaded. lastUpdateId={snapshot.LastUpdateId}");
    }

    private async Task ResyncAsync(CancellationToken cancellationToken)
    {
        _orderBook.MarkResync();
        _snapshotLoaded = false;
        _waitingForBridgeEvent = true;
        _lastAppliedFinalUpdateId = 0;
        _snapshotLastUpdateId = 0;

        await LoadSnapshotAsync(cancellationToken);
    }

    private void ApplyDepthEvent(DepthUpdateEvent ev)
    {
        var exchTimeUtc = DateTimeOffset.FromUnixTimeMilliseconds(ev.EventTimeMs).UtcDateTime;
        var localTimeUtc = DateTime.UtcNow;

        _orderBook.ApplyDiff(
            ev.FinalUpdateId,
            exchTimeUtc,
            localTimeUtc,
            ev.Bids,
            ev.Asks);
    }

    private static DepthUpdateEvent ParseDepthEvent(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var ev = new DepthUpdateEvent
        {
            EventTimeMs = root.GetProperty("E").GetInt64(),
            TransactionTimeMs = root.GetProperty("T").GetInt64(),
            FirstUpdateId = root.GetProperty("U").GetInt64(),
            FinalUpdateId = root.GetProperty("u").GetInt64(),
            PreviousFinalUpdateId = root.GetProperty("pu").GetInt64(),
            Bids = ParseSide(root.GetProperty("b")),
            Asks = ParseSide(root.GetProperty("a"))
        };

        return ev;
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
}