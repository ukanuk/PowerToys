// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Text.Json;

namespace MacAddressChanger;

public static class MacJson
{
    public static string Serialize(AdapterListResult value) => JsonSerializer.Serialize(value, MacJsonContext.Default.AdapterListResult);

    public static string Serialize(ApplyBatchRequest value) => JsonSerializer.Serialize(value, MacJsonContext.Default.ApplyBatchRequest);

    public static string Serialize(ApplyBatchResult value) => JsonSerializer.Serialize(value, MacJsonContext.Default.ApplyBatchResult);

    public static string SerializeOriginals(Dictionary<string, string> value) => JsonSerializer.Serialize(new OriginalMacFile { Values = value }, MacJsonContext.Default.OriginalMacFile);

    public static AdapterListResult DeserializeList(string json)
    {
        var value = JsonSerializer.Deserialize(json, MacJsonContext.Default.AdapterListResult);
        if (value == null)
        {
            return new AdapterListResult { Success = false, Error = "The adapter list was empty." };
        }

        value.Adapters ??= [];
        return value;
    }

    public static ApplyBatchRequest DeserializeRequest(string json)
    {
        var value = JsonSerializer.Deserialize(json, MacJsonContext.Default.ApplyBatchRequest);
        if (value == null)
        {
            return new ApplyBatchRequest();
        }

        value.Operations ??= [];
        return value;
    }

    public static ApplyBatchResult DeserializeResult(string json)
    {
        var value = JsonSerializer.Deserialize(json, MacJsonContext.Default.ApplyBatchResult);
        if (value == null)
        {
            return new ApplyBatchResult { Success = false, Error = "The helper did not return a result." };
        }

        value.Results ??= [];
        return value;
    }

    public static Dictionary<string, string> DeserializeOriginals(string json)
    {
        return JsonSerializer.Deserialize(json, MacJsonContext.Default.OriginalMacFile)?.Values ?? [];
    }
}
