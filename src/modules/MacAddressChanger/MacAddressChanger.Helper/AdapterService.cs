// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Net.NetworkInformation;

namespace MacAddressChanger;

internal static class AdapterService
{
    public static AdapterListResult ListAdapters()
    {
        var result = new AdapterListResult { Success = true };
        Dictionary<string, NetworkInterface> interfaces;
        try
        {
            interfaces = NetworkInterface.GetAllNetworkInterfaces()
                .Select(static ni => (Ni: ni, Id: Normalize(ni.Id)))
                .Where(static item => item.Id != null)
                .GroupBy(static item => item.Id!, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(static group => group.Key, static group => group.First().Ni, StringComparer.OrdinalIgnoreCase);
        }
        catch (NetworkInformationException ex)
        {
            result.Success = false;
            result.Error = "Reading network adapters failed (" + ex.ErrorCode + ").";
            return result;
        }

        var remembered = OriginalMacStore.Load();
        var changedMemory = false;
        foreach (var driver in SetupApi.ReadPresentAdapters())
        {
            if (!MacAddress.TryNormalizeAdapterId(driver.AdapterId, out var adapterId))
            {
                continue;
            }

            if (IsHidden(driver.Description))
            {
                continue;
            }

            interfaces.TryGetValue(adapterId, out var networkInterface);
            if (networkInterface?.NetworkInterfaceType == NetworkInterfaceType.Loopback)
            {
                continue;
            }

            var current = FormatCurrent(networkInterface);
            var permanent = PermanentAddress.TryRead(adapterId);
            var original = MacAddress.ResolveOriginalMac(permanent, driver.NetworkAddress, current, remembered.TryGetValue(adapterId, out var stored) ? stored : null);
            if (original != null && (!remembered.TryGetValue(adapterId, out var previous) || !string.Equals(previous, original, StringComparison.OrdinalIgnoreCase)))
            {
                if (permanent != null || string.IsNullOrWhiteSpace(driver.NetworkAddress))
                {
                    remembered[adapterId] = original;
                    changedMemory = true;
                }
            }

            var overrideMac = FormatOverride(driver.NetworkAddress);
            result.Adapters.Add(new AdapterSnapshot
            {
                AdapterId = adapterId,
                Name = networkInterface?.Name ?? (string.IsNullOrWhiteSpace(driver.Description) ? adapterId : driver.Description),
                Description = driver.Description,
                InterfaceType = networkInterface?.NetworkInterfaceType.ToString() ?? "Network adapter",
                Status = networkInterface?.OperationalStatus.ToString() ?? "Unknown",
                CurrentMac = current,
                OriginalMac = original,
                OverrideMac = overrideMac,
                HasOverride = overrideMac != null,
                CanModify = true,
            });
        }

        if (changedMemory)
        {
            OriginalMacStore.Save(remembered);
        }

        result.Adapters.Sort(static (left, right) => string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase));
        return result;
    }

    public static ApplyBatchResult Apply(ApplyBatchRequest request)
    {
        var result = new ApplyBatchResult { Success = true };
        if (request.Operations.Count == 0)
        {
            result.Success = false;
            result.Error = "Nothing to change.";
            result.ExitCode = MacAddressChangerExitCode.BadArguments;
            return result;
        }

        foreach (var operation in request.Operations)
        {
            var item = ApplyOne(operation);
            result.Results.Add(item);
            if (!item.Success)
            {
                result.Success = false;
                result.Error = item.Error;
                if (result.ExitCode == 0)
                {
                    result.ExitCode = item.ExitCode == 0 ? MacAddressChangerExitCode.BadArguments : item.ExitCode;
                }
            }
        }

        return result;
    }

    private static ApplyItemResult ApplyOne(ApplyOperation operation)
    {
        var item = new ApplyItemResult { AdapterId = operation.AdapterId };
        if (!MacAddress.TryNormalizeAdapterId(operation.AdapterId, out var adapterId))
        {
            item.Error = "The adapter id is not valid.";
            item.ExitCode = MacAddressChangerExitCode.BadArguments;
            return item;
        }

        item.AdapterId = adapterId;
        var restore = string.Equals(operation.Action, ApplyOperation.RestoreAction, StringComparison.OrdinalIgnoreCase);
        string? registryValue = null;
        if (!restore)
        {
            if (!string.Equals(operation.Action, ApplyOperation.SetAction, StringComparison.OrdinalIgnoreCase))
            {
                item.Error = "Unknown action.";
                item.ExitCode = MacAddressChangerExitCode.BadArguments;
                return item;
            }

            if (!MacAddress.TryPrepareSet(operation.Mac, out var prepared, out var error))
            {
                item.Error = MacAddress.Describe(error);
                item.ExitCode = MacAddressChangerExitCode.BadArguments;
                return item;
            }

            registryValue = prepared;
        }

        if (!SetupApi.TryChangeAddress(adapterId, restore, registryValue, out var changeError, out var exitCode))
        {
            item.Error = changeError ?? "The adapter could not be changed.";
            item.ExitCode = exitCode == 0 ? MacAddressChangerExitCode.BadArguments : exitCode;
            return item;
        }

        item.Success = true;
        item.ExitCode = MacAddressChangerExitCode.Success;
        return item;
    }

    private static string? Normalize(string adapterId) => MacAddress.TryNormalizeAdapterId(adapterId, out var normalized) ? normalized : null;

    private static string? FormatCurrent(NetworkInterface? networkInterface)
    {
        var bytes = networkInterface?.GetPhysicalAddress().GetAddressBytes();
        if (bytes == null || bytes.Length != MacAddress.OctetCount)
        {
            return null;
        }

        return MacAddress.TryParse(MacAddress.Format(bytes), out var parsed, out _) ? MacAddress.Format(parsed) : null;
    }

    private static string? FormatOverride(string? registryValue)
    {
        if (string.IsNullOrWhiteSpace(registryValue))
        {
            return null;
        }

        return MacAddress.TryParse(registryValue, out var parsed, out _) ? MacAddress.Format(parsed) : registryValue.Trim();
    }

    private static bool IsHidden(string description)
    {
        if (string.IsNullOrEmpty(description))
        {
            return false;
        }

        return description.Contains("WAN Miniport", StringComparison.OrdinalIgnoreCase)
            || description.Contains("Kernel Debug", StringComparison.OrdinalIgnoreCase)
            || description.Contains("ISATAP", StringComparison.OrdinalIgnoreCase)
            || description.Contains("Teredo", StringComparison.OrdinalIgnoreCase)
            || description.Contains("6to4", StringComparison.OrdinalIgnoreCase)
            || description.Contains("Loopback", StringComparison.OrdinalIgnoreCase);
    }
}
