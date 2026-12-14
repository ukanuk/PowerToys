// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace MacAddressChanger;

public enum MacAddressError
{
    None = 0,
    Empty,
    InvalidFormat,
    Multicast,
    AllZero,
}
