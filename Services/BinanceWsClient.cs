using System.Net.WebSockets;
using System.Text;

namespace BtcFuturesLocalFeed.Services;

public sealed class BinanceWsClient
{
    private readonly string _url;
    private readonly int _reconnectDelayMs;

    public BinanceWsClient(string url, int reconnectDelayMs)
    {
        _url = url;
        _reconnectDelayMs = reconnectDelayMs;
    }

    public async Task RunAsync(
        Func<string, Task> onMessage,
        string connectionName,
        CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            using var ws = new ClientWebSocket();

            try
            {
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {connectionName} connecting...");
                await ws.ConnectAsync(new Uri(_url), cancellationToken);
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {connectionName} connected.");

                var buffer = new byte[64 * 1024];
                using var ms = new MemoryStream();

                while (ws.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
                {
                    ms.SetLength(0);

                    WebSocketReceiveResult result;
                    do
                    {
                        result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);

                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {connectionName} close received.");
                            break;
                        }

                        ms.Write(buffer, 0, result.Count);
                    }
                    while (!result.EndOfMessage);

                    if (result.MessageType == WebSocketMessageType.Close)
                        break;

                    var json = Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length);
                    await onMessage(json);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {connectionName} error: {ex.Message}");
            }

            if (!cancellationToken.IsCancellationRequested)
            {
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {connectionName} reconnecting in {_reconnectDelayMs} ms...");
                await Task.Delay(_reconnectDelayMs, cancellationToken);
            }
        }
    }
}