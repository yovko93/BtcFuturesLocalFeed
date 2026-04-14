using System.Text.Json;
using BtcFuturesLocalFeed.Config;
using BtcFuturesLocalFeed.Models;
using BtcFuturesLocalFeed.Services;

var cts = new CancellationTokenSource();

Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

var config = LoadConfig();

var state = new BtcFuturesState();
var orderBook = new LocalOrderBook();

using var restClient = new BinanceRestClient(config.Binance.RestBaseUrl);

var tradeAndMarkClient = new BinanceWsClient(
    config.Binance.TradeAndMarkUrl,
    config.Binance.ReconnectDelayMs);

var depthClient = new BinanceWsClient(
    config.Binance.DepthUrl,
    config.Binance.ReconnectDelayMs);

var tradeAndMarkFeed = new TradeAndMarkPriceFeed(
    tradeAndMarkClient,
    state,
    config.Binance.Symbol);

var depthFeed = new DepthFeed(
    depthClient,
    restClient,
    orderBook,
    config.Binance.Symbol,
    config.Binance.DepthSnapshotLimit);

Console.WriteLine("BTC Futures Local Feed v3 started.");
Console.WriteLine("Press Ctrl+C to stop.");
Console.WriteLine();

var feedTask1 = tradeAndMarkFeed.RunAsync(cts.Token);
var feedTask2 = depthFeed.RunAsync(cts.Token);

var snapshotTask = Task.Run(async () =>
{
    while (!cts.Token.IsCancellationRequested)
    {
        var nowUtc = DateTime.UtcNow;

        Console.WriteLine(state.GetStatusLine(
            nowUtc,
            config.Binance.StaleTradeMs,
            config.Binance.StaleMarkMs));

        Console.WriteLine(orderBook.GetStatusLine(
            nowUtc,
            config.Binance.StaleDepthMs));

        Console.WriteLine();

        await Task.Delay(1000, cts.Token);
    }
}, cts.Token);

try
{
    await Task.WhenAll(feedTask1, feedTask2, snapshotTask);
}
catch (OperationCanceledException)
{
}

Console.WriteLine("Stopped.");

static AppConfig LoadConfig()
{
    var json = File.ReadAllText("appsettings.json");

    var cfg = JsonSerializer.Deserialize<AppConfig>(json, new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true
    });

    if (cfg is null)
        throw new InvalidOperationException("Could not load appsettings.json");

    return cfg;
}