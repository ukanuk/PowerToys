// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Globalization;
using System.Security.Cryptography;

namespace MacAddressChanger;

/// <summary>
/// Parsing, validation, and generation for adapter MAC addresses.
/// Random addresses use a locally administered unicast first octet from the
/// 02/06/0A/0E set that most Wi-Fi drivers accept.
/// </summary>
public static class MacAddress
{
    public const int OctetCount = 6;

    /// <summary>
    /// First-octet values that are locally administered, unicast, and accepted by
    /// Wi-Fi drivers that only allow x2/x6/xA/xE (here restricted to the 0x0 high nibble).
    /// </summary>
    private static readonly byte[] WifiSafeFirstOctetValues = [0x02, 0x06, 0x0A, 0x0E];

    public static ReadOnlySpan<byte> WifiSafeFirstOctets => WifiSafeFirstOctetValues;

    public static bool IsMulticast(byte firstOctet) => (firstOctet & 0x01) != 0;

    public static bool IsLocallyAdministered(byte firstOctet) => (firstOctet & 0x02) != 0;

    public static bool IsWifiSafeFirstOctet(byte firstOctet)
    {
        foreach (var candidate in WifiSafeFirstOctets)
        {
            if (candidate == firstOctet)
            {
                return true;
            }
        }

        return false;
    }

    public static bool TryParse(string? text, out byte[] octets, out MacAddressError error)
    {
        octets = [];
        if (string.IsNullOrWhiteSpace(text))
        {
            error = MacAddressError.Empty;
            return false;
        }

        var hex = new string(text.Where(static c => c is not (':' or '-' or '.') && !char.IsWhiteSpace(c)).ToArray());
        if (hex.Length != OctetCount * 2 || !hex.All(Uri.IsHexDigit))
        {
            error = MacAddressError.InvalidFormat;
            return false;
        }

        var parsed = new byte[OctetCount];
        for (var i = 0; i < OctetCount; i++)
        {
            parsed[i] = byte.Parse(hex.AsSpan(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }

        if (IsMulticast(parsed[0]))
        {
            error = MacAddressError.Multicast;
            return false;
        }

        if (parsed.All(static b => b == 0))
        {
            error = MacAddressError.AllZero;
            return false;
        }

        octets = parsed;
        error = MacAddressError.None;
        return true;
    }

    public static string Format(ReadOnlySpan<byte> octets)
    {
        if (octets.Length != OctetCount)
        {
            throw new ArgumentException("A MAC address is 6 bytes.", nameof(octets));
        }

        return string.Join(':', octets.ToArray().Select(static b => b.ToString("X2", CultureInfo.InvariantCulture)));
    }

    public static string ToRegistry(ReadOnlySpan<byte> octets)
    {
        if (octets.Length != OctetCount)
        {
            throw new ArgumentException("A MAC address is 6 bytes.", nameof(octets));
        }

        return Convert.ToHexString(octets);
    }

    public static byte[] GenerateRandom()
    {
        var entropy = new byte[OctetCount];
        RandomNumberGenerator.Fill(entropy);
        return GenerateRandom(entropy);
    }

    public static byte[] GenerateRandom(ReadOnlySpan<byte> entropy)
    {
        if (entropy.Length < OctetCount)
        {
            throw new ArgumentException("Need 6 bytes of entropy.", nameof(entropy));
        }

        var bytes = entropy[..OctetCount].ToArray();
        bytes[0] = WifiSafeFirstOctets[bytes[0] % WifiSafeFirstOctets.Length];
        return bytes;
    }

    /// <summary>
    /// Hardware address to show and remember. A permanent (OID) address wins.
    /// When no registry override is set, the current address is the hardware address.
    /// Otherwise a previously remembered hardware address is used.
    /// </summary>
    public static string? ResolveOriginalMac(string? permanentMac, string? registryOverride, string? currentMac, string? rememberedMac)
    {
        if (TryParse(permanentMac, out var permanent, out _))
        {
            return Format(permanent);
        }

        if (string.IsNullOrWhiteSpace(registryOverride) && TryParse(currentMac, out var current, out _))
        {
            return Format(current);
        }

        if (TryParse(rememberedMac, out var remembered, out _))
        {
            return Format(remembered);
        }

        return null;
    }

    public static bool TryNormalizeAdapterId(string? adapterId, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(adapterId))
        {
            return false;
        }

        var trimmed = adapterId.Trim().Trim('{', '}').Trim();
        if (!Guid.TryParse(trimmed, out var guid))
        {
            return false;
        }

        normalized = guid.ToString("B", CultureInfo.InvariantCulture).ToUpperInvariant();
        return true;
    }

    public static bool TryPrepareSet(string? macText, out string registryValue, out MacAddressError error)
    {
        if (!TryParse(macText, out var octets, out error))
        {
            registryValue = string.Empty;
            return false;
        }

        registryValue = ToRegistry(octets);
        error = MacAddressError.None;
        return true;
    }

    public static string Describe(MacAddressError error) => error switch
    {
        MacAddressError.None => string.Empty,
        MacAddressError.Empty => "Enter a MAC address.",
        MacAddressError.InvalidFormat => "Use 6 hex bytes, for example 02:11:22:33:44:55.",
        MacAddressError.Multicast => "Multicast addresses are not valid for an adapter. The first octet must be even.",
        MacAddressError.AllZero => "00:00:00:00:00:00 is not a valid adapter address.",
        _ => "The MAC address is not valid.",
    };
}
