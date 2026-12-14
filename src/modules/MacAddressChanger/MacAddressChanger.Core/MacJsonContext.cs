// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Text.Json.Serialization;

namespace MacAddressChanger;

[JsonSerializable(typeof(AdapterListResult))]
[JsonSerializable(typeof(AdapterSnapshot))]
[JsonSerializable(typeof(ApplyBatchRequest))]
[JsonSerializable(typeof(ApplyBatchResult))]
[JsonSerializable(typeof(ApplyOperation))]
[JsonSerializable(typeof(ApplyItemResult))]
[JsonSerializable(typeof(OriginalMacFile))]
[JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true, WriteIndented = true)]
public sealed partial class MacJsonContext : JsonSerializerContext
{
}
