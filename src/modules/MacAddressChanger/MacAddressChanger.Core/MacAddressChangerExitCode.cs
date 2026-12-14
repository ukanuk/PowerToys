// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace MacAddressChanger;

public static class MacAddressChangerExitCode
{
    public const int Success = 0;
    public const int BadArguments = 1;
    public const int AdapterNotFound = 2;
    public const int RegistryFailed = 3;
    public const int BounceFailed = 4;
    public const int NotElevated = 5;
    public const int PolicyDisabled = 6;
}
