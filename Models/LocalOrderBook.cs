namespace BtcFuturesLocalFeed.Models;

public sealed class LocalOrderBook
{
    private sealed class DescComparer : IComparer<decimal>
    {
        public int Compare(decimal x, decimal y) => y.CompareTo(x);
    }

    private readonly object _sync = new();
    private readonly SortedDictionary<decimal, decimal> _bids = new(new DescComparer());
    private readonly SortedDictionary<decimal, decimal> _asks = new();

    public bool IsInitialized { get; private set; }
    public long LastUpdateId { get; private set; }
    public DateTime LastDepthExchangeTimeUtc { get; private set; }
    public DateTime LastDepthLocalTimeUtc { get; private set; }
    public long DepthMessageCount { get; private set; }
    public int ResyncCount { get; private set; }

    public void ResetFromSnapshot(
        long lastUpdateId,
        IEnumerable<(decimal Price, decimal Qty)> bids,
        IEnumerable<(decimal Price, decimal Qty)> asks)
    {
        lock (_sync)
        {
            _bids.Clear();
            _asks.Clear();

            foreach (var (price, qty) in bids)
            {
                if (qty > 0m)
                    _bids[price] = qty;
            }

            foreach (var (price, qty) in asks)
            {
                if (qty > 0m)
                    _asks[price] = qty;
            }

            LastUpdateId = lastUpdateId;
            IsInitialized = true;
        }
    }

    public void MarkResync()
    {
        lock (_sync)
        {
            ResyncCount++;
            IsInitialized = false;
            LastUpdateId = 0;
            _bids.Clear();
            _asks.Clear();
        }
    }

    public void ApplyDiff(
        long finalUpdateId,
        DateTime exchangeTimeUtc,
        DateTime localTimeUtc,
        IEnumerable<(decimal Price, decimal Qty)> bids,
        IEnumerable<(decimal Price, decimal Qty)> asks)
    {
        lock (_sync)
        {
            ApplySide(_bids, bids);
            ApplySide(_asks, asks);

            LastUpdateId = finalUpdateId;
            LastDepthExchangeTimeUtc = exchangeTimeUtc;
            LastDepthLocalTimeUtc = localTimeUtc;
            DepthMessageCount++;
            IsInitialized = true;
        }
    }

    private static void ApplySide(
        SortedDictionary<decimal, decimal> side,
        IEnumerable<(decimal Price, decimal Qty)> updates)
    {
        foreach (var (price, qty) in updates)
        {
            if (qty == 0m)
                side.Remove(price);
            else
                side[price] = qty;
        }
    }

    public string GetStatusLine(DateTime nowUtc, int staleDepthMs)
    {
        lock (_sync)
        {
            var depthAgeMs = LastDepthLocalTimeUtc == default
                ? double.PositiveInfinity
                : (nowUtc - LastDepthLocalTimeUtc).TotalMilliseconds;

            var depthStale = depthAgeMs > staleDepthMs ? "STALE" : "OK";

            if (!TryGetBestBid(out var bidPrice, out var bidQty) ||
                !TryGetBestAsk(out var askPrice, out var askQty))
            {
                return
                    $"BOOK       | State={(IsInitialized ? "INIT_NO_TOP" : "NOT_READY")} | " +
                    $"DepthAge={depthAgeMs:0.0} ms [{depthStale}] | " +
                    $"DepthMsgs={DepthMessageCount} | Resyncs={ResyncCount} | LastU={LastUpdateId}";
            }

            var spread = askPrice - bidPrice;
            var mid = (bidPrice + askPrice) / 2m;
            var totalTopQty = bidQty + askQty;
            var micro = totalTopQty > 0m
                ? ((askPrice * bidQty) + (bidPrice * askQty)) / totalTopQty
                : mid;

            return
                $"BOOK       | Bid={bidPrice} ({bidQty}) | Ask={askPrice} ({askQty}) | " +
                $"Spread={spread} | Mid={mid} | Micro={micro} | " +
                $"DepthAge={depthAgeMs:0.0} ms [{depthStale}] | " +
                $"DepthMsgs={DepthMessageCount} | Resyncs={ResyncCount} | LastU={LastUpdateId}";
        }
    }

    private bool TryGetBestBid(out decimal price, out decimal qty)
    {
        foreach (var kv in _bids)
        {
            price = kv.Key;
            qty = kv.Value;
            return true;
        }

        price = 0m;
        qty = 0m;
        return false;
    }

    private bool TryGetBestAsk(out decimal price, out decimal qty)
    {
        foreach (var kv in _asks)
        {
            price = kv.Key;
            qty = kv.Value;
            return true;
        }

        price = 0m;
        qty = 0m;
        return false;
    }
}