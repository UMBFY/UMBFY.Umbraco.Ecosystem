using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;

namespace UMBFY.Umbraco.Inqivo.Application.Workflows;

internal interface IWorkflowWebhookTransport
{
    Task<bool> SendAsync(WorkflowWebhookRequest request, CancellationToken cancellationToken);
}

/// <summary>One fresh HTTP/1.1 connection to a validated, pinned public IPv4 A record.
/// Never use host proxy, cookies, redirects, ambient credentials or response bodies.</summary>
internal sealed class NativeWorkflowWebhookTransport : IWorkflowWebhookTransport
{
    public async Task<bool> SendAsync(WorkflowWebhookRequest request, CancellationToken cancellationToken)
    {
        if (!WorkflowWebhookPolicy.TryEndpoint(request.Endpoint.AbsoluteUri, out Uri? endpoint))
            return false;

        // No connection reuse or second connect callback, even if the HTTP stack tries recovery.
        int connectionStarted = 0;
        using var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            Credentials = null,
            PreAuthenticate = false,
            ActivityHeadersPropagator = null,
            ConnectTimeout = TimeSpan.FromSeconds(5),
            MaxResponseHeadersLength = 16,
            MaxResponseDrainSize = 0,
            ResponseDrainTimeout = TimeSpan.Zero,
            ConnectCallback = async (context, ct) =>
            {
                if (Interlocked.Exchange(ref connectionStarted, 1) != 0
                    || context.DnsEndPoint.Port != 443
                    || !string.Equals(context.DnsEndPoint.Host, endpoint!.IdnHost, StringComparison.OrdinalIgnoreCase))
                    throw new HttpRequestException("Webhook destination unavailable.");
                IPAddress[] addresses = await Dns.GetHostAddressesAsync(endpoint!.IdnHost, ct).ConfigureAwait(false);
                IPAddress? address = SelectPublicAddress(addresses);
                if (address is null)
                    throw new HttpRequestException("Webhook destination unavailable.");

                // The same validated IP is used for TCP (not another hostname lookup). The HTTP handler
                // still performs normal TLS certificate validation against the configured DNS name.
                var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    await socket.ConnectAsync(new IPEndPoint(address, 443), ct).ConfigureAwait(false);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
        };
        using var client = new HttpClient(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(10) };
        using var message = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Version = HttpVersion.Version11,
            VersionPolicy = HttpVersionPolicy.RequestVersionExact,
            Content = new ByteArrayContent(request.Body),
        };
        message.Headers.ConnectionClose = true;
        message.Headers.Add("X-Inqivo-Delivery", request.DeliveryId.ToString("D"));
        message.Headers.Add("X-Inqivo-Timestamp", request.Timestamp);
        message.Headers.Add("X-Inqivo-Signature", request.Signature);
        message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        using HttpResponseMessage response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);
        // Treat non-success, including redirects, as terminal uncertain external outcomes. No response payload or status persisted.
        return response.IsSuccessStatusCode;
    }

    internal static IPAddress? SelectPublicAddress(IEnumerable<IPAddress> addresses)
    {
        // Do not use AAAA records at all in V1; no IPv6, mapped-address, NAT64 or transition mechanism fallback.
        IPAddress[] answers = addresses.Take(65).ToArray();
        if (answers.Length is 0 or > 64)
            return null;
        IPAddress[] ipv4 = answers.Where(address => address.AddressFamily == AddressFamily.InterNetwork).ToArray();
        return ipv4.Length > 0 && ipv4.All(IsPublicIPv4) ? ipv4[0] : null;
    }

    internal static bool IsPublicIPv4(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork)
            return false;
        byte[] b = address.GetAddressBytes();
        // Reject non-global, local, shared, benchmarking, documentation, multicast and reserved blocks.
        return b[0] is > 0 and < 224 and not 10 and not 127
            && !(b[0] == 100 && b[1] is >= 64 and <= 127)
            && !(b[0] == 169 && b[1] == 254)
            && !(b[0] == 172 && b[1] is >= 16 and <= 31)
            && !(b[0] == 192 && (b[1] == 168 || b[1] == 0 && (b[2] is 0 or 2) || b[1] == 88 && b[2] == 99))
            && !(b[0] == 198 && ((b[1] is 18 or 19) || b[1] == 51 && b[2] == 100))
            && !(b[0] == 203 && b[1] == 0 && b[2] == 113);
    }
}

internal sealed class WorkflowWebhookDelivery(IConfiguration configuration, IWorkflowWebhookTransport transport)
{
    internal WorkflowWebhookPolicy? GetPolicy(Guid root) =>
        WorkflowProcessorSettings.ReadEnabledSites(configuration).Contains(root) ? WorkflowWebhookPolicy.Read(configuration, root) : null;

    internal async Task<bool> SendAsync(WorkflowWebhookRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return await transport.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception)
        {
            // Never include HTTP exception, URL, headers, key, body or remote response in diagnostics.
            return false;
        }
    }
}
