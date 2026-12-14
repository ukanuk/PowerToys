// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

using MacAddressChanger;

namespace Microsoft.PowerToys.Settings.UI.Helpers
{
    internal static class MacAddressChangerClient
    {
        private const int ErrorCancelled = 1223;

        public static AdapterListResult TryList(out string error)
        {
            error = null;
            var helper = LocateHelper();
            if (helper == null)
            {
                error = "PowerToys.MacAddressChanger.exe was not found. Build the MacAddressChanger helper project, then restart Settings.";
                return new AdapterListResult { Success = false, Error = error };
            }

            var resultPath = Path.Combine(Path.GetTempPath(), "PowerToys-MacAddress-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = helper,
                    Arguments = "list --result \"" + resultPath + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.GetDirectoryName(helper),
                };

                using var process = Process.Start(startInfo);
                if (process == null)
                {
                    error = "The adapter list could not be started.";
                    return new AdapterListResult { Success = false, Error = error };
                }

                if (!process.WaitForExit(30000))
                {
                    TryKill(process);
                    error = "Reading adapters timed out.";
                    return new AdapterListResult { Success = false, Error = error };
                }

                if (!File.Exists(resultPath))
                {
                    error = "The adapter list did not return a result.";
                    return new AdapterListResult { Success = false, Error = error };
                }

                return MacJson.DeserializeList(File.ReadAllText(resultPath));
            }
            catch (Win32Exception ex)
            {
                error = "Reading adapters failed (" + ex.NativeErrorCode + ").";
                return new AdapterListResult { Success = false, Error = error };
            }
            catch (IOException)
            {
                error = "Reading adapters failed.";
                return new AdapterListResult { Success = false, Error = error };
            }
            catch (UnauthorizedAccessException)
            {
                error = "Reading adapters failed.";
                return new AdapterListResult { Success = false, Error = error };
            }
            catch (JsonException)
            {
                error = "Reading adapters failed.";
                return new AdapterListResult { Success = false, Error = error };
            }
            catch (InvalidOperationException)
            {
                error = "Reading adapters failed.";
                return new AdapterListResult { Success = false, Error = error };
            }
            finally
            {
                TryDelete(resultPath);
            }
        }

        public static ApplyBatchResult TryApply(ApplyBatchRequest request, out string error)
        {
            error = null;
            var helper = LocateHelper();
            if (helper == null)
            {
                error = "PowerToys.MacAddressChanger.exe was not found. Build the MacAddressChanger helper project, then restart Settings.";
                return new ApplyBatchResult { Success = false, Error = error };
            }

            var folder = Path.Combine(Path.GetTempPath(), "PowerToys-MacAddress-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var requestPath = Path.Combine(folder, "request.json");
            var resultPath = Path.Combine(folder, "result.json");
            try
            {
                File.WriteAllText(requestPath, MacJson.Serialize(request));
                var startInfo = new ProcessStartInfo
                {
                    FileName = helper,
                    Arguments = "apply --request \"" + requestPath + "\" --result \"" + resultPath + "\"",
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden,
                    WorkingDirectory = Path.GetDirectoryName(helper),
                };

                using var process = Process.Start(startInfo);
                if (process == null)
                {
                    error = "Administrator approval was canceled.";
                    return new ApplyBatchResult { Success = false, Error = error };
                }

                if (!process.WaitForExit(180000))
                {
                    TryKill(process);
                    error = "Changing the adapter timed out. Check Device Manager if an adapter stayed disabled.";
                    return new ApplyBatchResult { Success = false, Error = error };
                }

                if (!File.Exists(resultPath))
                {
                    error = "The helper did not return a result (exit " + process.ExitCode + ").";
                    return new ApplyBatchResult { Success = false, Error = error };
                }

                var result = MacJson.DeserializeResult(File.ReadAllText(resultPath));
                if (!result.Success && string.IsNullOrEmpty(result.Error))
                {
                    result.Error = "The change failed (exit " + process.ExitCode + ").";
                }

                return result;
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
            {
                error = "Administrator approval was canceled.";
                return new ApplyBatchResult { Success = false, Error = error };
            }
            catch (Win32Exception ex)
            {
                error = "The elevated helper could not be started (" + ex.NativeErrorCode + ").";
                return new ApplyBatchResult { Success = false, Error = error };
            }
            catch (IOException)
            {
                error = "The elevated helper could not be started.";
                return new ApplyBatchResult { Success = false, Error = error };
            }
            catch (UnauthorizedAccessException)
            {
                error = "The elevated helper could not be started.";
                return new ApplyBatchResult { Success = false, Error = error };
            }
            catch (JsonException)
            {
                error = "The elevated helper could not be started.";
                return new ApplyBatchResult { Success = false, Error = error };
            }
            catch (InvalidOperationException)
            {
                error = "The elevated helper could not be started.";
                return new ApplyBatchResult { Success = false, Error = error };
            }
            finally
            {
                TryDelete(requestPath);
                TryDelete(resultPath);
                try
                {
                    if (Directory.Exists(folder))
                    {
                        Directory.Delete(folder, false);
                    }
                }
                catch (IOException)
                {
                }
            }
        }

        internal static string LocateHelper()
        {
            var fileName = "PowerToys.MacAddressChanger.exe";
            var baseDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var parent = Directory.GetParent(baseDir)?.FullName;
            string[] candidates =
            {
                Path.Combine(baseDir, "MacAddressChanger", fileName),
                Path.Combine(baseDir, fileName),
                parent == null ? null : Path.Combine(parent, "MacAddressChanger", fileName),
                parent == null ? null : Path.Combine(parent, fileName),
            };

            foreach (var candidate in candidates)
            {
                if (!string.IsNullOrEmpty(candidate) && File.Exists(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static void TryKill(Process process)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }
            catch (Win32Exception)
            {
            }
            catch (NotSupportedException)
            {
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
