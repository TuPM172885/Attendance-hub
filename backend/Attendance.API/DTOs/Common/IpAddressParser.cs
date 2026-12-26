using System.Diagnostics.CodeAnalysis;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace Attendance.API.DTOs.Common;

/// <summary>
/// Accepts only a plain host address. IPAddress.TryParse alone also takes "1", hex/octal octets, zones and brackets.
/// </summary>
public static partial class IpAddressParser
{
    public static bool TryParse(string? text, [NotNullWhen(true)] out IPAddress? address)
    {
        address = null;
        var value = text?.Trim() ?? "";
        var wellFormed = value.Contains(':') ? Ipv6Characters().IsMatch(value) : DottedQuad().IsMatch(value);
        if (!wellFormed || !IPAddress.TryParse(value, out var parsed)) return false;
        address = parsed.IsIPv4MappedToIPv6 ? parsed.MapToIPv4() : parsed;
        return address.AddressFamily is AddressFamily.InterNetwork or AddressFamily.InterNetworkV6;
    }

    [GeneratedRegex(@"\A(0|[1-9][0-9]{0,2})(\.(0|[1-9][0-9]{0,2})){3}\z")]
    private static partial Regex DottedQuad();

    [GeneratedRegex(@"\A[0-9A-Fa-f:.]+\z")]
    private static partial Regex Ipv6Characters();
}
