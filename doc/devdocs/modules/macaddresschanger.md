# MAC Address Changer

Prototype utility for changing a network adapter's MAC address from PowerToys Settings. It is aimed at adapters whose driver does not show a Network Address property. The fallback is the `NetworkAddress` registry value under the network class key.

## Layout

| Piece | Project | Role |
|-------|---------|------|
| MAC rules | `src/modules/MacAddressChanger/MacAddressChanger.Core` | Parse, validate, format, and generate addresses. No Windows APIs. |
| Helper | `src/modules/MacAddressChanger/MacAddressChanger.Helper` | Lists adapters and applies changes. Self-contained exe. |
| Module DLL | `src/modules/MacAddressChanger/MacAddressChangerModule` | Runner enable/disable, GPO, and enable/disable telemetry. |
| Settings page | `src/settings-ui/Settings.UI` | Lists adapters and sends work to the helper. |

The helper is built to `$(Platform)\$(Configuration)\MacAddressChanger\PowerToys.MacAddressChanger.exe`. Settings looks there, one directory above its own `WinUI3Apps` folder. The module DLL is `PowerToys.MacAddressChanger.dll` next to `PowerToys.exe`.

## What an apply does

1. The settings page asks for administrator approval and starts the helper elevated.
2. The helper finds the adapter's driver key (`NetCfgInstanceId` under `HKLM\SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}`).
3. It disables the device, writes or deletes `NetworkAddress`, then enables the device. Restore deletes the value and does not bounce the adapter when no override is present.
4. Registry text is 12 uppercase hex digits with no separators.

Random addresses use first octet `02`, `06`, `0A`, or `0E` (locally administered, unicast). Custom addresses may be any unicast MAC, including a universally administered address copied from another device. Multicast, all-zero, and malformed values are rejected.

The hardware address shown as Original comes from the NIC permanent address when Windows returns it, otherwise from the current address when no override is set. A copy is kept in `%LOCALAPPDATA%\Microsoft\PowerToys\MacAddressChanger\original-macs.json` so the page can still show it after a spoof. That file is not what Restore writes; Restore only removes the override.

Tunnel and kernel-debug adapters (WAN Miniport, Kernel Debug, ISATAP, Teredo, 6to4, loopback) are hidden.

Group Policy value: `ConfigureEnabledUtilityMacAddressChanger` under `Software\Policies\PowerToys`.

## Build

From a PowerToys developer prompt, after `tools\build\build-essentials.cmd` on a clean tree:

```bat
tools\build\build.cmd -platform x64 -config Debug
```

Or build the changed projects:

```bat
msbuild src\modules\MacAddressChanger\MacAddressChangerModule\MacAddressChanger.vcxproj /p:Platform=x64 /p:Configuration=Debug
msbuild src\modules\MacAddressChanger\MacAddressChanger.Helper\MacAddressChanger.Helper.csproj /p:Platform=x64 /p:Configuration=Debug
msbuild src\settings-ui\Settings.UI\PowerToys.Settings.csproj /p:Platform=x64 /p:Configuration=Debug
msbuild src\runner\runner.vcxproj /p:Platform=x64 /p:Configuration=Debug
```

Unit tests for the MAC rules do not use the Windows target framework. From the repo root:

```bat
dotnet test src\modules\MacAddressChanger\MacAddressChanger.Core.Tests\MacAddressChanger.Core.Tests.csproj -p:Platform=x64
```

The project is an executable Microsoft.Testing.Platform host. Its build output is under `src\modules\MacAddressChanger\MacAddressChanger.Core.Tests\bin\x64\Debug\net11.0\`. Run that exe directly if you are not using `dotnet test`. The PowerToys solution build also includes the project.

The installer harvests the helper folder from `generateAllFileComponents.ps1` into `MacAddressChanger.wxs`. A full installer build is not required to try the utility from the build output.

## Manual test

1. Start the runner from `x64\Debug\PowerToys.exe`.
2. Open Settings, System Tools, MAC Address Changer, and turn it on.
3. Refresh. Each row shows the connection name, current MAC, original MAC, and whether an override is set.
4. Select a spare adapter (not the one you are using for remote access). Randomize. Approve the administrator prompt. The adapter should drop and return, and the current MAC should change. `NetworkAddress` should exist on that adapter's class key.
5. Set a custom address such as `02-AB-CD-EF-01-23`. Reject `01:00:00:00:00:00` (multicast) and `00:00:00:00:00:00`.
6. Restore. `NetworkAddress` should be gone and the current MAC should return to the hardware address after the adapter restarts.
7. Set `HKLM\SOFTWARE\Policies\PowerToys\ConfigureEnabledUtilityMacAddressChanger` to DWORD 0, restart PowerToys, and confirm the toggle is locked off and the helper refuses an apply.

## Limits

Some drivers ignore `NetworkAddress` or accept only a smaller set of addresses than the validator allows. Wi-Fi may not rejoin the previous network by itself. The permanent-address query fails on some virtual adapters, so Original stays unknown if an override was already present. There is no per-language translation beyond the English resources, no module artwork (the dashboard reuses the PowerToys icon), and no OOBE page. Command Palette and DSC do not expose this utility. The portable MAC tests (32) were run on Linux with `dotnet test`. The helper, settings app, and module DLL were not compiled or run here; they need the Windows build above.
