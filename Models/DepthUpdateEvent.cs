namespace BtcFuturesLocalFeed.Models;

public sealed class DepthUpdateEvent
{
    public long EventTimeMs { get; set; }
    public long TransactionTimeMs { get; set; }
    public long FirstUpdateId { get; set; }
    public long FinalUpdateId { get; set; }
    public long PreviousFinalUpdateId { get; set; }

    public List<(decimal Price, decimal Qty)> Bids { get; set; } = new();
    public List<(decimal Price, decimal Qty)> Asks { get; set; } = new();
}