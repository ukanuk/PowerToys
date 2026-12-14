// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Text.Json.Serialization;

namespace MacAddressChanger;

public sealed class OriginalMacFile
{
    [JsonPropertyName("values")]
    public Dictionary<string, string> Values { get; set; } = [];
}
