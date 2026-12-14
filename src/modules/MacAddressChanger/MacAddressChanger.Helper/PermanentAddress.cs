// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Runtime.InteropServices;

namespace MacAddressChanger;

internal static class PermanentAddress
{
    private const uint IoctlNdisQueryGlobalStats = 0x00170002;
    private const uint Oid8023PermanentAddress = 0x01010101;

    public static string? TryRead(string normalizedAdapterId)
    {
        if (!MacAddress.TryNormalizeAdapterId(normalizedAdapterId, out var adapterId))
        {
            return null;
        }

        var path = @"\\.\" + adapterId;
        var handle = CreateFileW(path, 0, 0x3, IntPtr.Zero, 3, 0, IntPtr.Zero);
        if (handle == IntPtr.Zero || handle == new IntPtr(-1))
        {
            return null;
        }

        try
        {
            var oid = Oid8023PermanentAddress;
            var buffer = new byte[8];
            if (!DeviceIoControl(handle, IoctlNdisQueryGlobalStats, ref oid, sizeof(uint), buffer, (uint)buffer.Length, out var returned, IntPtr.Zero) || returned < MacAddress.OctetCount)
            {
                return null;
            }

            var octets = buffer.AsSpan(0, MacAddress.OctetCount);
            return MacAddress.TryParse(MacAddress.Format(octets), out var parsed, out _) ? MacAddress.Format(parsed) : null;
        }
        finally
        {
            CloseHandle(handle);
        }
    }

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFileW(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(IntPtr device, uint controlCode, ref uint inBuffer, uint inSize, byte[] outBuffer, uint outSize, out uint bytesReturned, IntPtr overlapped);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);
}
