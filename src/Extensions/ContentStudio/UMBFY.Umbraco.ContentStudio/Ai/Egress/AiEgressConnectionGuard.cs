using System.Net;
using System.Net.Sockets;

namespace UMBFY.Umbraco.ContentStudio.Ai.Egress;

/// <summary>
/// Resolves and validates the destination at connect time (DNS rebinding defence): every resolved address must pass
/// <see cref="AiOutboundEndpointValidator.ValidateResolvedAddress"/>, and the socket connects only to those addresses.
/// Used as the <see cref="SocketsHttpHandler.ConnectCallback"/> of the AI egress pipeline.
/// </summary>
public sealed class AiEgressConnectionGuard
{
    private readonly AiOutboundEndpointValidator _validator;
    private readonly Func<string, CancellationToken, Task<IPAddress[]>> _resolve;

    public AiEgressConnectionGuard(AiOutboundEndpointValidator validator)
        : this(validator, static (host, ct) => Dns.GetHostAddressesAsync(host, ct))
    {
    }

    internal AiEgressConnectionGuard(
        AiOutboundEndpointValidator validator,
        Func<string, CancellationToken, Task<IPAddress[]>> resolve)
    {
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _resolve = resolve ?? throw new ArgumentNullException(nameof(resolve));
    }

    public async Task<IPAddress[]> ResolveAndValidateAsync(
        string host,
        int port,
        string scheme,
        CancellationToken cancellationToken)
    {
        string normalized = AiOutboundEndpointValidator.NormalizeHost(host);
        if (!_validator.IsHostAllowlisted(normalized, port, scheme))
            throw new AiEgressBlockedException("The destination host is not in the deployment allowlist.");

        IPAddress[] addresses = IPAddress.TryParse(normalized, out IPAddress? literal)
            ? [literal]
            : await _resolve(normalized, cancellationToken).ConfigureAwait(false);

        if (addresses.Length == 0)
            throw new AiEgressBlockedException("The destination host did not resolve.");

        foreach (IPAddress address in addresses)
        {
            AiEndpointValidationResult result = _validator.ValidateResolvedAddress(address, normalized);
            if (!result.IsValid)
                throw new AiEgressBlockedException(result.Error ?? "The destination address is not allowed.");
        }

        return addresses;
    }

    public async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        string scheme = context.InitialRequestMessage.RequestUri?.Scheme ?? Uri.UriSchemeHttps;
        IPAddress[] addresses = await ResolveAndValidateAsync(
                context.DnsEndPoint.Host,
                context.DnsEndPoint.Port,
                scheme,
                cancellationToken)
            .ConfigureAwait(false);

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken).ConfigureAwait(false);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}

/// <summary>Outbound call refused by egress policy. Messages are safe to show administrators (no secrets, no bodies).</summary>
public sealed class AiEgressBlockedException : Exception
{
    public AiEgressBlockedException(string message)
        : base(message)
    {
    }
}
