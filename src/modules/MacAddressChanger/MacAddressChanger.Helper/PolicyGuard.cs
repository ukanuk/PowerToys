// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using Microsoft.Win32;

namespace MacAddressChanger;

/// <summary>
/// Mirrors the runner's utility GPO read: a configured per-utility value wins,
/// otherwise the global utility enabled state applies. 0 disables the action.
/// </summary>
internal static class PolicyGuard
{
    private const string PolicyKey = @"SOFTWARE\Policies\PowerToys";
    private const string UtilityValue = "ConfigureEnabledUtilityMacAddressChanger";
    private const string GlobalValue = "ConfigureGlobalUtilityEnabledState";

    public static bool IsApplyBlocked()
    {
        var specific = ReadPolicy(UtilityValue);
        if (specific == 0)
        {
            return true;
        }

        if (specific == 1)
        {
            return false;
        }

        return ReadPolicy(GlobalValue) == 0;
    }

    private static int? ReadPolicy(string name)
    {
        using var machine = Registry.LocalMachine.OpenSubKey(PolicyKey);
        if (machine?.GetValue(name) is int machineValue)
        {
            return machineValue;
        }

        using var user = Registry.CurrentUser.OpenSubKey(PolicyKey);
        if (user?.GetValue(name) is int userValue)
        {
            return userValue;
        }

        return null;
    }
}
