namespace BtcFuturesLocalFeed.Models;

public sealed class BtcFuturesState
{
    private readonly object _sync = new();

    public decimal LastTradePrice { get; private set; }
    public decimal LastTradeQty { get; private set; }
    public DateTime LastTradeExchangeTimeUtc { get; private set; }
    public DateTime LastTradeLocalTimeUtc { get; private set; }

    public decimal MarkPrice { get; private set; }
    public decimal IndexPrice { get; private set; }
    public DateTime LastMarkExchangeTimeUtc { get; private set; }
    public DateTime LastMarkLocalTimeUtc { get; private set; }

    public long TradeMessageCount { get; private set; }
    public long MarkMessageCount { get; private set; }

    public void UpdateTrade(decimal price, decimal qty, DateTime exchangeTimeUtc, DateTime localTimeUtc)
    {
        lock (_sync)
        {
            LastTradePrice = price;
            LastTradeQty = qty;
            LastTradeExchangeTimeUtc = exchangeTimeUtc;
            LastTradeLocalTimeUtc = localTimeUtc;
            TradeMessageCount++;
        }
    }

    public void UpdateMark(decimal markPrice, decimal indexPrice, DateTime exchangeTimeUtc, DateTime localTimeUtc)
    {
        lock (_sync)
        {
            MarkPrice = markPrice;
            IndexPrice = indexPrice;
            LastMarkExchangeTimeUtc = exchangeTimeUtc;
            LastMarkLocalTimeUtc = localTimeUtc;
            MarkMessageCount++;
        }
    }

    public string GetStatusLine(DateTime nowUtc, int staleTradeMs, int staleMarkMs)
    {
        lock (_sync)
        {
            var tradeAgeMs = LastTradeLocalTimeUtc == default
                ? double.PositiveInfinity
                : (nowUtc - LastTradeLocalTimeUtc).TotalMilliseconds;

            var markAgeMs = LastMarkLocalTimeUtc == default
                ? double.PositiveInfinity
                : (nowUtc - LastMarkLocalTimeUtc).TotalMilliseconds;

            var tradeStale = tradeAgeMs > staleTradeMs ? "STALE" : "OK";
            var markStale = markAgeMs > staleMarkMs ? "STALE" : "OK";

            return
                $"TRADE/MARK | Last={LastTradePrice} | Qty={LastTradeQty} | " +
                $"Mark={MarkPrice} | Index={IndexPrice} | " +
                $"TradeAge={tradeAgeMs:0.0} ms [{tradeStale}] | " +
                $"MarkAge={markAgeMs:0.0} ms [{markStale}] | " +
                $"Trades={TradeMessageCount} | Marks={MarkMessageCount}";
        }
    }
}