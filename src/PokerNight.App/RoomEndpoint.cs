using System.Net;
using System.Net.Sockets;

namespace PokerNight.App;

public static class RoomEndpoint
{
    public static IPEndPoint Parse(string text, int defaultPort)
    {
        text = text.Trim();
        IPEndPoint? endpoint = null;
        if (text.Contains(':'))
            IPEndPoint.TryParse(text, out endpoint);
        else if (defaultPort is >= 1024 and <= 65535 && IPAddress.TryParse(text, out var address))
            endpoint = new IPEndPoint(address, defaultPort);

        if (endpoint is null || endpoint.AddressFamily != AddressFamily.InterNetwork ||
            endpoint.Port is < 1024 or > 65535 || endpoint.Address.Equals(IPAddress.Any) ||
            endpoint.Address.GetAddressBytes()[0] >= 224)
            throw new ArgumentException("Informe um endereço IPv4 da VPN ou LAN e uma porta entre 1024 e 65535.");

        return endpoint;
    }
}
