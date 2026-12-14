// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

namespace MacAddressChanger;

/// <summary>
/// Remembers hardware addresses so Restore can still show the original after an override
/// hides it. Restore itself deletes the NetworkAddress value; this file is only for display.
/// </summary>
internal static class OriginalMacStore
{
    public static Dictionary<string, string> Load()
    {
        try
        {
            var path = GetPath();
            if (!File.Exists(path))
            {
                return [];
            }

            return MacJson.DeserializeOriginals(File.ReadAllText(path));
        }
        catch (IOException)
        {
            return [];
        }
        catch (UnauthorizedAccessException)
        {
            return [];
        }
    }

    public static void Save(Dictionary<string, string> values)
    {
        try
        {
            var path = GetPath();
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(path, MacJson.SerializeOriginals(values));
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static string GetPath()
    {
        var root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(root, "Microsoft", "PowerToys", "MacAddressChanger", "original-macs.json");
    }
}
