using System.Net;
using System.Net.Sockets;

namespace UMBFY.Umbraco.Collaboration.IntegrationTests;

/// <summary>
/// Test-only loopback TCP proxy to the existing local Redis service. Cutting the link closes existing
/// connections and rejects reconnects until restored, without pausing Redis or affecting parallel tests.
/// </summary>
internal sealed class RedisNetworkFaultProxy : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly object _gate = new();
    private readonly HashSet<(TcpClient Client, TcpClient Redis)> _connections = [];
    private readonly List<Task> _relays = [];
    private readonly Task _accept;
    private bool _disconnected;

    public RedisNetworkFaultProxy()
    {
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _accept = AcceptAsync();
    }

    public int Port { get; }

    public void Disconnect()
    {
        lock (_gate)
        {
            _disconnected = true;
            foreach ((TcpClient client, TcpClient redis) in _connections.ToArray())
            {
                client.Dispose();
                redis.Dispose();
            }
        }
    }

    public void Reconnect()
    {
        lock (_gate)
            _disconnected = false;
    }

    private async Task AcceptAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                TcpClient client = await _listener.AcceptTcpClientAsync(_stop.Token);
                lock (_gate)
                {
                    if (_disconnected || _stop.IsCancellationRequested)
                    {
                        client.Dispose();
                        continue;
                    }

                    TcpClient redis = new(AddressFamily.InterNetwork);
                    _connections.Add((client, redis));
                    _relays.Add(RelayAsync(client, redis));
                }
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
        catch (SocketException) when (_stop.IsCancellationRequested) { }
        catch (ObjectDisposedException) when (_stop.IsCancellationRequested) { }
    }

    private async Task RelayAsync(TcpClient client, TcpClient redis)
    {
        try
        {
            await redis.ConnectAsync(IPAddress.Loopback, 6379, _stop.Token);
            NetworkStream downstream = client.GetStream();
            NetworkStream upstream = redis.GetStream();
            Task upload = downstream.CopyToAsync(upstream, _stop.Token);
            Task download = upstream.CopyToAsync(downstream, _stop.Token);
            await Task.WhenAny(upload, download);

            // Closing both sockets also releases the opposite-direction copy.
            client.Dispose();
            redis.Dispose();
            await Task.WhenAll(upload, download);
        }
        catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or InvalidOperationException)
        {
            // A broken socket is the intended observable fault, not a proxy failure.
        }
        finally
        {
            client.Dispose();
            redis.Dispose();
            lock (_gate)
                _connections.Remove((client, redis));
        }
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        _listener.Stop();
        Disconnect();
        await _accept;
        await Task.WhenAll(_relays);
        _stop.Dispose();
    }
}
