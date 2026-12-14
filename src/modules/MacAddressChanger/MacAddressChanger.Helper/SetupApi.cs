// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Runtime.InteropServices;

using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace MacAddressChanger;

internal static class SetupApi
{
    private const uint DigcfPresent = 0x00000002;
    private const uint DicsEnable = 0x00000001;
    private const uint DicsDisable = 0x00000002;
    private const uint DicsFlagGlobal = 0x00000001;
    private const uint DifPropertyChange = 0x00000012;
    private const uint DiregDrv = 0x00000002;
    private const uint KeyRead = 0x20019;
    private const uint KeyWow6464 = 0x0100;
    private const uint KeySetValue = 0x0002;
    private const int ErrorNoMoreItems = 259;

    private static readonly Guid NetClassGuid = new("4d36e972-e325-11ce-bfc1-08002be10318");

    public static List<DriverKeyData> ReadPresentAdapters()
    {
        var found = new List<DriverKeyData>();
        var classGuid = NetClassGuid;
        var deviceInfoSet = SetupDiGetClassDevsW(ref classGuid, null, IntPtr.Zero, DigcfPresent);
        if (!IsValidHandle(deviceInfoSet))
        {
            return found;
        }

        try
        {
            var device = new SpDevinfoData { CbSize = (uint)Marshal.SizeOf<SpDevinfoData>() };
            for (uint index = 0; ; index++)
            {
                device.CbSize = (uint)Marshal.SizeOf<SpDevinfoData>();
                if (!SetupDiEnumDeviceInfo(deviceInfoSet, index, ref device))
                {
                    if (Marshal.GetLastWin32Error() == ErrorNoMoreItems)
                    {
                        break;
                    }

                    continue;
                }

                if (TryReadDriverKey(deviceInfoSet, ref device, KeyRead | KeyWow6464, out var data))
                {
                    found.Add(data);
                }
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(deviceInfoSet);
        }

        return found;
    }

    public static bool TryChangeAddress(string normalizedAdapterId, bool deleteOverride, string? registryValue, out string? error, out int exitCode)
    {
        error = null;
        exitCode = MacAddressChangerExitCode.BadArguments;
        var classGuid = NetClassGuid;
        var deviceInfoSet = SetupDiGetClassDevsW(ref classGuid, null, IntPtr.Zero, DigcfPresent);
        if (!IsValidHandle(deviceInfoSet))
        {
            error = "Windows did not return the network adapter device list.";
            exitCode = MacAddressChangerExitCode.AdapterNotFound;
            return false;
        }

        try
        {
            var device = new SpDevinfoData { CbSize = (uint)Marshal.SizeOf<SpDevinfoData>() };
            for (uint index = 0; ; index++)
            {
                device.CbSize = (uint)Marshal.SizeOf<SpDevinfoData>();
                if (!SetupDiEnumDeviceInfo(deviceInfoSet, index, ref device))
                {
                    if (Marshal.GetLastWin32Error() == ErrorNoMoreItems)
                    {
                        break;
                    }

                    continue;
                }

                if (!TryReadDriverKey(deviceInfoSet, ref device, KeyRead | KeyWow6464, out var data))
                {
                    continue;
                }

                if (!MacAddress.TryNormalizeAdapterId(data.AdapterId, out var adapterId) || !string.Equals(adapterId, normalizedAdapterId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (deleteOverride && string.IsNullOrWhiteSpace(data.NetworkAddress))
                {
                    exitCode = MacAddressChangerExitCode.Success;
                    return true;
                }

                if (!TrySetDeviceState(deviceInfoSet, ref device, DicsDisable, out var disableError))
                {
                    error = "Disabling the adapter failed (Win32 " + disableError + "). The address was not changed.";
                    exitCode = MacAddressChangerExitCode.BounceFailed;
                    return false;
                }

                Thread.Sleep(500);
                if (!TryWriteAddress(deviceInfoSet, ref device, deleteOverride, registryValue, out var writeError))
                {
                    TrySetDeviceState(deviceInfoSet, ref device, DicsEnable, out _);
                    error = writeError;
                    exitCode = MacAddressChangerExitCode.RegistryFailed;
                    return false;
                }

                Thread.Sleep(300);
                if (!TrySetDeviceState(deviceInfoSet, ref device, DicsEnable, out var enableError) &&
                    !TrySetDeviceState(deviceInfoSet, ref device, DicsEnable, out enableError))
                {
                    error = "The address was written, but enabling the adapter failed (Win32 " + enableError + "). Turn the adapter back on in Device Manager if it stays off.";
                    exitCode = MacAddressChangerExitCode.BounceFailed;
                    return false;
                }

                exitCode = MacAddressChangerExitCode.Success;
                return true;
            }
        }
        finally
        {
            SetupDiDestroyDeviceInfoList(deviceInfoSet);
        }

        error = "Could not find that adapter.";
        exitCode = MacAddressChangerExitCode.AdapterNotFound;
        return false;
    }

    private static bool TryReadDriverKey(IntPtr deviceInfoSet, ref SpDevinfoData device, uint access, out DriverKeyData data)
    {
        data = default;
        var raw = SetupDiOpenDevRegKey(deviceInfoSet, ref device, DicsFlagGlobal, 0, DiregDrv, access);
        if (!IsValidHandle(raw))
        {
            return false;
        }

        try
        {
            using var handle = new SafeRegistryHandle(raw, ownsHandle: true);
            using var key = RegistryKey.FromHandle(handle, RegistryView.Default);
            var adapterId = key.GetValue("NetCfgInstanceId") as string;
            if (string.IsNullOrWhiteSpace(adapterId))
            {
                return false;
            }

            var description = key.GetValue("DriverDesc") as string ?? string.Empty;
            var networkAddress = key.GetValue("NetworkAddress") as string;
            data = new DriverKeyData(adapterId, description, string.IsNullOrWhiteSpace(networkAddress) ? null : networkAddress.Trim());
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static bool TryWriteAddress(IntPtr deviceInfoSet, ref SpDevinfoData device, bool deleteOverride, string? registryValue, out string? error)
    {
        error = null;
        var raw = SetupDiOpenDevRegKey(deviceInfoSet, ref device, DicsFlagGlobal, 0, DiregDrv, KeyRead | KeySetValue | KeyWow6464);
        if (!IsValidHandle(raw))
        {
            error = "Opening the adapter registry key failed (Win32 " + Marshal.GetLastWin32Error() + ").";
            return false;
        }

        try
        {
            using var handle = new SafeRegistryHandle(raw, ownsHandle: true);
            using var key = RegistryKey.FromHandle(handle, RegistryView.Default);
            if (deleteOverride)
            {
                key.DeleteValue("NetworkAddress", throwOnMissingValue: false);
            }
            else
            {
                key.SetValue("NetworkAddress", registryValue ?? string.Empty, RegistryValueKind.String);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            error = "Writing the NetworkAddress registry value failed.";
            return false;
        }
    }

    private static bool TrySetDeviceState(IntPtr deviceInfoSet, ref SpDevinfoData device, uint state, out int win32Error)
    {
        var parameters = new SpPropChangeParams
        {
            ClassInstallHeader = new SpClassInstallHeader
            {
                CbSize = (uint)Marshal.SizeOf<SpClassInstallHeader>(),
                InstallFunction = DifPropertyChange,
            },
            StateChange = state,
            Scope = DicsFlagGlobal,
            HwProfile = 0,
        };

        if (!SetupDiSetClassInstallParamsW(deviceInfoSet, ref device, ref parameters, (uint)Marshal.SizeOf<SpPropChangeParams>()))
        {
            win32Error = Marshal.GetLastWin32Error();
            return false;
        }

        if (!SetupDiCallClassInstaller(DifPropertyChange, deviceInfoSet, ref device))
        {
            win32Error = Marshal.GetLastWin32Error();
            return false;
        }

        win32Error = 0;
        return true;
    }

    private static bool IsValidHandle(IntPtr handle) => handle != IntPtr.Zero && handle != new IntPtr(-1);

    [StructLayout(LayoutKind.Sequential)]
    private struct SpDevinfoData
    {
        public uint CbSize;
        public Guid ClassGuid;
        public uint DevInst;
        public IntPtr Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpClassInstallHeader
    {
        public uint CbSize;
        public uint InstallFunction;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SpPropChangeParams
    {
        public SpClassInstallHeader ClassInstallHeader;
        public uint StateChange;
        public uint Scope;
        public uint HwProfile;
    }

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr SetupDiGetClassDevsW(ref Guid classGuid, string? enumerator, IntPtr hwndParent, uint flags);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiEnumDeviceInfo(IntPtr deviceInfoSet, uint memberIndex, ref SpDevinfoData deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern IntPtr SetupDiOpenDevRegKey(IntPtr deviceInfoSet, ref SpDevinfoData deviceInfoData, uint scope, uint hwProfile, uint keyType, uint samDesired);

    [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool SetupDiSetClassInstallParamsW(IntPtr deviceInfoSet, ref SpDevinfoData deviceInfoData, ref SpPropChangeParams classInstallParams, uint classInstallParamsSize);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiCallClassInstaller(uint installFunction, IntPtr deviceInfoSet, ref SpDevinfoData deviceInfoData);

    [DllImport("setupapi.dll", SetLastError = true)]
    private static extern bool SetupDiDestroyDeviceInfoList(IntPtr deviceInfoSet);
}
