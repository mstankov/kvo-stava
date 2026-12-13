using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace KvoStava;

internal sealed record LatencyReading(
    IPAddress Address,
    int Sent,
    int Replies,
    double? MedianMs,
    double? JitterMs
);

internal static class MonitorLatency
{
    internal const int Requests = 5;

    internal static bool TryNormalize(string input, out string host)
    {
        host = input.Trim();
        if (host.Length == 0 || host.Length > 253 || host.Any(char.IsWhiteSpace))
            return false;
        if (IPAddress.TryParse(host, out var address))
        {
            host = address.ToString();
            return UsableAddress(address);
        }
        return Uri.CheckHostName(host) == UriHostNameType.Dns;
    }

    static bool UsableAddress(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? !address.IsIPv6Multicast && !address.Equals(IPAddress.IPv6Any)
            : !address.Equals(IPAddress.Any)
                && !address.Equals(IPAddress.Broadcast)
                && address.GetAddressBytes()[0] is not (>= 224 and <= 239);
    }

    internal static async Task<LatencyReading> Sample(string input)
    {
        if (!TryNormalize(input, out string host))
            return null;
        IPAddress address;
        using (var dns = new CancellationTokenSource(TimeSpan.FromSeconds(3)))
        {
            try
            {
                address = IPAddress.TryParse(host, out var supplied)
                    ? supplied
                    : (
                        await Dns.GetHostAddressesAsync(host, dns.Token).ConfigureAwait(false)
                    ).FirstOrDefault(UsableAddress);
            }
            catch (Exception e)
                when (e is SocketException or ArgumentException or OperationCanceledException)
            {
                return null;
            }
        }
        if (address == null)
            return null;

        using var ping = new Ping();
        var readings = new long?[Requests];
        for (int i = 0; i < readings.Length; i++)
        {
            try
            {
                var result = await ping.SendPingAsync(address, TimeSpan.FromMilliseconds(750))
                    .ConfigureAwait(false);
                readings[i] = result.Status == IPStatus.Success ? result.RoundtripTime : null;
            }
            catch (PingException)
            {
                // A failed request has no round-trip sample.
            }
            if (i < readings.Length - 1)
                await Task.Delay(130).ConfigureAwait(false);
        }
        return Summarize(address, readings);
    }

    internal static LatencyReading Summarize(IPAddress address, IReadOnlyList<long?> readings)
    {
        var replies = readings.OfType<long>().Order().ToArray();
        double? median = replies.Length switch
        {
            0 => null,
            var n when n % 2 == 0 => (replies[n / 2 - 1] + (double)replies[n / 2]) / 2,
            var n => replies[n / 2],
        };
        var differences = new List<double>();
        for (int i = 1; i < readings.Count; i++)
            if (readings[i - 1] is long before && readings[i] is long after)
                differences.Add(Math.Abs((double)after - before));
        return new LatencyReading(
            address,
            readings.Count,
            replies.Length,
            median,
            differences.Count == 0 ? null : differences.Average()
        );
    }
}
