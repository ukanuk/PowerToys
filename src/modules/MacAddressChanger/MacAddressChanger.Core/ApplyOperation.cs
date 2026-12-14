// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Text.Json.Serialization;

namespace MacAddressChanger;

public sealed class ApplyOperation
{
    public const string SetAction = "set";

    public const string RestoreAction = "restore";

    [JsonPropertyName("adapterId")]
    public string AdapterId { get; set; } = string.Empty;

    [JsonPropertyName("action")]
    public string Action { get; set; } = string.Empty;

    [JsonPropertyName("mac")]
    public string? Mac { get; set; }
}
