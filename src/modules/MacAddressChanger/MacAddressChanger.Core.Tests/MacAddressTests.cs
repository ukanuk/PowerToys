// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MacAddressChanger.Tests;

[TestClass]
public sealed class MacAddressTests
{
    [TestMethod]
    [DataRow("02:11:22:33:44:55")]
    [DataRow("02-11-22-33-44-55")]
    [DataRow("021122334455")]
    [DataRow("02.11.22.33.44.55")]
    [DataRow("  02:11:22:33:44:55  ")]
    public void ParsesUnicastAddresses(string text)
    {
        Assert.IsTrue(MacAddress.TryParse(text, out var octets, out var error));
        Assert.AreEqual(MacAddressError.None, error);
        CollectionAssert.AreEqual(new byte[] { 0x02, 0x11, 0x22, 0x33, 0x44, 0x55 }, octets);
    }

    [TestMethod]
    public void ParsesLowerCaseAndUniversallyAdministeredAddresses()
    {
        Assert.IsTrue(MacAddress.TryParse("00:11:22:33:44:55", out var octets, out var error));
        Assert.AreEqual(MacAddressError.None, error);
        Assert.IsFalse(MacAddress.IsMulticast(octets[0]));
        Assert.IsFalse(MacAddress.IsLocallyAdministered(octets[0]));
        Assert.AreEqual("00:11:22:33:44:55", MacAddress.Format(octets));
        Assert.AreEqual("001122334455", MacAddress.ToRegistry(octets));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    public void RejectsEmpty(string? text)
    {
        Assert.IsFalse(MacAddress.TryParse(text, out _, out var error));
        Assert.AreEqual(MacAddressError.Empty, error);
    }

    [TestMethod]
    [DataRow("02:11:22:33:44")]
    [DataRow("02:11:22:33:44:5")]
    [DataRow("02112233445")]
    [DataRow("02:11:22:33:44:GG")]
    [DataRow("not-a-mac")]
    [DataRow("02:11:22:33:44:55:66")]
    public void RejectsInvalidFormat(string text)
    {
        Assert.IsFalse(MacAddress.TryParse(text, out _, out var error));
        Assert.AreEqual(MacAddressError.InvalidFormat, error);
    }

    [TestMethod]
    [DataRow("03:11:22:33:44:55")]
    [DataRow("01:00:00:00:00:00")]
    [DataRow("FF:FF:FF:FF:FF:FF")]
    public void RejectsMulticast(string text)
    {
        Assert.IsFalse(MacAddress.TryParse(text, out _, out var error));
        Assert.AreEqual(MacAddressError.Multicast, error);
    }

    [TestMethod]
    public void RejectsAllZero()
    {
        Assert.IsFalse(MacAddress.TryParse("00:00:00:00:00:00", out _, out var error));
        Assert.AreEqual(MacAddressError.AllZero, error);
    }

    [TestMethod]
    public void RandomFirstOctetIsWifiSafeLocallyAdministeredUnicast()
    {
        for (var i = 0; i < 32; i++)
        {
            var octets = MacAddress.GenerateRandom();
            Assert.AreEqual(MacAddress.OctetCount, octets.Length);
            Assert.IsTrue(MacAddress.IsWifiSafeFirstOctet(octets[0]));
            Assert.IsTrue(MacAddress.IsLocallyAdministered(octets[0]));
            Assert.IsFalse(MacAddress.IsMulticast(octets[0]));
            Assert.IsTrue(MacAddress.TryParse(MacAddress.Format(octets), out _, out var error));
            Assert.AreEqual(MacAddressError.None, error);
        }
    }

    [TestMethod]
    [DataRow(0x00, 0x02)]
    [DataRow(0x01, 0x06)]
    [DataRow(0x02, 0x0A)]
    [DataRow(0x03, 0x0E)]
    [DataRow(0xFF, 0x0E)]
    public void RandomUsesEntropyToPickTheFirstOctetAndKeepsTheRest(int first, int expectedFirst)
    {
        var entropy = new byte[] { (byte)first, 0x10, 0x20, 0x30, 0x40, 0x50, 0x99 };
        var octets = MacAddress.GenerateRandom(entropy);
        Assert.AreEqual((byte)expectedFirst, octets[0]);
        CollectionAssert.AreEqual(new byte[] { 0x10, 0x20, 0x30, 0x40, 0x50 }, octets.Skip(1).ToArray());
    }

    [TestMethod]
    public void ResolveOriginalPrefersPermanentAddress()
    {
        var original = MacAddress.ResolveOriginalMac("10:00:00:00:00:01", "021122334455", "02:11:22:33:44:55", "10:00:00:00:00:02");
        Assert.AreEqual("10:00:00:00:00:01", original);
    }

    [TestMethod]
    public void ResolveOriginalUsesCurrentWhenNoOverride()
    {
        var original = MacAddress.ResolveOriginalMac(null, null, "aa-bb-cc-dd-ee-f0", null);
        Assert.AreEqual("AA:BB:CC:DD:EE:F0", original);
    }

    [TestMethod]
    public void ResolveOriginalUsesRememberedWhenOverrideHidesHardwareAddress()
    {
        var original = MacAddress.ResolveOriginalMac("not-a-mac", "021122334455", "02:11:22:33:44:55", "0A:00:00:00:00:09");
        Assert.AreEqual("0A:00:00:00:00:09", original);
    }

    [TestMethod]
    public void ResolveOriginalIsUnknownWhenOverrideHasNoHistory()
    {
        Assert.IsNull(MacAddress.ResolveOriginalMac(null, "021122334455", "02:11:22:33:44:55", null));
    }

    [TestMethod]
    public void NormalizesAdapterIds()
    {
        Assert.IsTrue(MacAddress.TryNormalizeAdapterId("{aabbccdd-eeff-0011-2233-445566778899}", out var withBraces));
        Assert.IsTrue(MacAddress.TryNormalizeAdapterId("AABBCCDD-EEFF-0011-2233-445566778899", out var plain));
        Assert.AreEqual(withBraces, plain);
        Assert.IsTrue(withBraces.StartsWith('{') && withBraces.EndsWith('}'));
        Assert.AreEqual(withBraces, withBraces.ToUpperInvariant());
        Assert.IsFalse(MacAddress.TryNormalizeAdapterId("adapter-1", out _));
    }

    [TestMethod]
    public void PrepareSetReturnsRegistryText()
    {
        Assert.IsTrue(MacAddress.TryPrepareSet("02:11:22:33:44:55", out var registry, out var error));
        Assert.AreEqual(MacAddressError.None, error);
        Assert.AreEqual("021122334455", registry);
        Assert.IsFalse(MacAddress.TryPrepareSet("01:00:00:00:00:00", out _, out error));
        Assert.AreEqual(MacAddressError.Multicast, error);
    }

    [TestMethod]
    public void RoundTripsListJsonWithoutInventingFields()
    {
        var list = new AdapterListResult
        {
            Success = true,
            Adapters =
            [
                new AdapterSnapshot
                {
                    AdapterId = "{AABBCCDD-EEFF-0011-2233-445566778899}",
                    Name = "Wi-Fi",
                    CurrentMac = "02:11:22:33:44:55",
                    HasOverride = true,
                    CanModify = true,
                },
            ],
        };

        var clone = MacJson.DeserializeList(MacJson.Serialize(list));
        Assert.IsTrue(clone.Success);
        Assert.AreEqual(1, clone.Adapters.Count);
        Assert.AreEqual("Wi-Fi", clone.Adapters[0].Name);
        Assert.AreEqual("02:11:22:33:44:55", clone.Adapters[0].CurrentMac);
        Assert.IsTrue(clone.Adapters[0].HasOverride);
    }
}
