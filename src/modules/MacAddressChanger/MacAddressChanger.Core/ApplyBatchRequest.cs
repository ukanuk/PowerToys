// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Text.Json.Serialization;

namespace MacAddressChanger;

public sealed class ApplyBatchRequest
{
    [JsonPropertyName("operations")]
    public List<ApplyOperation> Operations { get; set; } = [];
}
