namespace BtcFuturesLocalFeed.Config;

public sealed class AppConfig
{
    public BinanceConfig Binance { get; set; } = new();
}

public sealed class BinanceConfig
{
    public string Symbol { get; set; } = "BTCUSDT";
    public string TradeAndMarkUrl { get; set; } = "";
    public string DepthUrl { get; set; } = "";
    public string RestBaseUrl { get; set; } = "https://fapi.binance.com";
    public int DepthSnapshotLimit { get; set; } = 1000;
    public int ReconnectDelayMs { get; set; } = 1000;
    public int StaleTradeMs { get; set; } = 3000;
    public int StaleMarkMs { get; set; } = 4000;
    public int StaleDepthMs { get; set; } = 1000;
}