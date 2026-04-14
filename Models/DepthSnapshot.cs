namespace BtcFuturesLocalFeed.Models;

public sealed class DepthSnapshot
{
    public long LastUpdateId { get; set; }
    public List<(decimal Price, decimal Qty)> Bids { get; set; } = new();
    public List<(decimal Price, decimal Qty)> Asks { get; set; } = new();
}