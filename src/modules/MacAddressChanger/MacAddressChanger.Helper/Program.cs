// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace MacAddressChanger;

internal static class Program
{
    public static int Main(string[] args)
    {
        try
        {
            return MacAddressChangerApp.Run(args);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("MAC Address Changer failed: " + ex.GetType().Name);
            return MacAddressChangerExitCode.BadArguments;
        }
    }
}
