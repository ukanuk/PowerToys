// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace MacAddressChanger;

internal static class MacAddressChangerApp
{
    public static int Run(string[] args)
    {
        if (args.Length == 0)
        {
            return MacAddressChangerExitCode.BadArguments;
        }

        if (string.Equals(args[0], "list", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryGetOption(args, "--result", out var resultPath))
            {
                return MacAddressChangerExitCode.BadArguments;
            }

            var list = AdapterService.ListAdapters();
            File.WriteAllText(resultPath, MacJson.Serialize(list));
            return list.Success ? MacAddressChangerExitCode.Success : MacAddressChangerExitCode.BadArguments;
        }

        if (string.Equals(args[0], "apply", StringComparison.OrdinalIgnoreCase))
        {
            if (!TryGetOption(args, "--request", out var requestPath) || !TryGetOption(args, "--result", out var resultPath))
            {
                return MacAddressChangerExitCode.BadArguments;
            }

            ApplyBatchResult result;
            var exit = MacAddressChangerExitCode.Success;
            if (!Elevation.IsElevated())
            {
                result = new ApplyBatchResult { Success = false, Error = "Administrator approval is required to change a MAC address." };
                exit = MacAddressChangerExitCode.NotElevated;
            }
            else if (PolicyGuard.IsApplyBlocked())
            {
                result = new ApplyBatchResult { Success = false, Error = "Group Policy disables MAC Address Changer." };
                exit = MacAddressChangerExitCode.PolicyDisabled;
            }
            else
            {
                var request = MacJson.DeserializeRequest(File.ReadAllText(requestPath));
                result = AdapterService.Apply(request);
                exit = result.Success
                    ? MacAddressChangerExitCode.Success
                    : (result.ExitCode != 0 ? result.ExitCode : MacAddressChangerExitCode.BadArguments);
            }

            File.WriteAllText(resultPath, MacJson.Serialize(result));
            return exit;
        }

        return MacAddressChangerExitCode.BadArguments;
    }

    private static bool TryGetOption(string[] args, string name, out string value)
    {
        for (var i = 1; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            {
                value = args[i + 1].Trim('"');
                return value.Length > 0;
            }
        }

        value = string.Empty;
        return false;
    }
}
