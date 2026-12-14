// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Text.Json.Serialization;

namespace MacAddressChanger;

public sealed class AdapterSnapshot
{
    [JsonPropertyName("adapterId")]
    public string AdapterId { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("interfaceType")]
    public string InterfaceType { get; set; } = string.Empty;

    [JsonPropertyName("status")]
    public string Status { get; set; } = string.Empty;

    [JsonPropertyName("currentMac")]
    public string? CurrentMac { get; set; }

    [JsonPropertyName("originalMac")]
    public string? OriginalMac { get; set; }

    [JsonPropertyName("overrideMac")]
    public string? OverrideMac { get; set; }

    [JsonPropertyName("hasOverride")]
    public bool HasOverride { get; set; }

    [JsonPropertyName("canModify")]
    public bool CanModify { get; set; }
}
