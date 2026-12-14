// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;

using global::PowerToys.GPOWrapper;
using MacAddressChanger;
using Microsoft.PowerToys.Settings.UI.Helpers;
using Microsoft.PowerToys.Settings.UI.Library;
using Microsoft.PowerToys.Settings.UI.Library.Interfaces;
using Microsoft.PowerToys.Telemetry;

namespace Microsoft.PowerToys.Settings.UI.ViewModels
{
    public sealed class MacAdapterRow
    {
        public string AdapterId { get; set; }

        public string Title { get; set; }

        public string Detail { get; set; }

        public bool CanModify { get; set; }

        public bool HasOverride { get; set; }
    }

    public sealed class MacAddressChangerViewModel : PageViewModelBase
    {
        private readonly GeneralSettings _generalSettings;
        private readonly Func<string, int> _sendConfigMessage;
        private readonly GpoRuleConfigured _enabledGpoRuleConfiguration;
        private readonly bool _enabledStateIsGpoConfigured;
        private bool _isEnabled;
        private bool _isBusy;
        private string _statusMessage = string.Empty;
        private string _customMac = string.Empty;
        private MacAdapterRow _selectedAdapter;

        public MacAddressChangerViewModel(ISettingsRepository<GeneralSettings> settingsRepository, Func<string, int> ipcCallback)
        {
            ArgumentNullException.ThrowIfNull(settingsRepository);
            _generalSettings = settingsRepository.SettingsConfig;
            _sendConfigMessage = ipcCallback;
            Adapters = new ObservableCollection<MacAdapterRow>();

            _enabledGpoRuleConfiguration = GPOWrapper.GetConfiguredMacAddressChangerEnabledValue();
            if (_enabledGpoRuleConfiguration == GpoRuleConfigured.Disabled || _enabledGpoRuleConfiguration == GpoRuleConfigured.Enabled)
            {
                _enabledStateIsGpoConfigured = true;
                _isEnabled = _enabledGpoRuleConfiguration == GpoRuleConfigured.Enabled;
            }
            else
            {
                _isEnabled = _generalSettings.Enabled.MacAddressChanger;
            }
        }

        protected override string ModuleName => "MacAddressChanger";

        public ObservableCollection<MacAdapterRow> Adapters { get; }

        public bool IsEnabled
        {
            get => _isEnabled;
            set
            {
                if (_enabledStateIsGpoConfigured || value == _isEnabled)
                {
                    return;
                }

                _isEnabled = value;
                _generalSettings.Enabled.MacAddressChanger = value;
                _sendConfigMessage(new OutGoingGeneralSettings(_generalSettings).ToString());
                OnPropertyChanged(nameof(IsEnabled));
                NotifyCommands();
            }
        }

        public bool IsEnabledGpoConfigured => _enabledStateIsGpoConfigured;

        public bool IsBusy
        {
            get => _isBusy;
            private set
            {
                if (_isBusy == value)
                {
                    return;
                }

                _isBusy = value;
                OnPropertyChanged(nameof(IsBusy));
                OnPropertyChanged(nameof(CanRefresh));
                NotifyCommands();
            }
        }

        public string StatusMessage
        {
            get => _statusMessage;
            private set
            {
                if (_statusMessage == value)
                {
                    return;
                }

                _statusMessage = value ?? string.Empty;
                OnPropertyChanged(nameof(StatusMessage));
            }
        }

        public string CustomMac
        {
            get => _customMac;
            set
            {
                if (_customMac == value)
                {
                    return;
                }

                _customMac = value ?? string.Empty;
                OnPropertyChanged(nameof(CustomMac));
                OnPropertyChanged(nameof(CanSetCustom));
            }
        }

        public MacAdapterRow SelectedAdapter
        {
            get => _selectedAdapter;
            set
            {
                if (ReferenceEquals(_selectedAdapter, value))
                {
                    return;
                }

                _selectedAdapter = value;
                OnPropertyChanged(nameof(SelectedAdapter));
                NotifyCommands();
            }
        }

        public bool CanActOnSelection => IsEnabled && !IsBusy && SelectedAdapter != null && SelectedAdapter.CanModify;

        public bool CanSetCustom => CanActOnSelection && !string.IsNullOrWhiteSpace(CustomMac);

        public bool CanActOnAll => IsEnabled && !IsBusy && Adapters.Any(static row => row.CanModify);

        public bool CanRestoreAll => IsEnabled && !IsBusy && Adapters.Any(static row => row.CanModify && row.HasOverride);

        public bool CanRefresh => !IsBusy;

        public Task RefreshAsync()
        {
            return ReloadAsync(true);
        }

        public Task RandomizeSelectedAsync()
        {
            if (!CanActOnSelection)
            {
                return Task.CompletedTask;
            }

            return ApplyAsync("Randomize", new[] { SetOperation(SelectedAdapter.AdapterId, MacAddress.Format(MacAddress.GenerateRandom())) });
        }

        public Task RandomizeAllAsync()
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var operations = new List<ApplyOperation>();
            foreach (var row in Adapters.Where(static row => row.CanModify))
            {
                operations.Add(SetOperation(row.AdapterId, NextMac(used)));
            }

            return ApplyAsync("RandomizeAll", operations);
        }

        public Task SetCustomAsync()
        {
            if (!CanActOnSelection)
            {
                return Task.CompletedTask;
            }

            if (!MacAddress.TryPrepareSet(CustomMac, out _, out var error))
            {
                StatusMessage = MacAddress.Describe(error);
                return Task.CompletedTask;
            }

            return ApplyAsync("SetCustom", new[] { SetOperation(SelectedAdapter.AdapterId, CustomMac) });
        }

        public Task RestoreSelectedAsync()
        {
            if (!CanActOnSelection)
            {
                return Task.CompletedTask;
            }

            return ApplyAsync("Restore", new[] { RestoreOperation(SelectedAdapter.AdapterId) });
        }

        public Task RestoreAllAsync()
        {
            var operations = Adapters.Where(static row => row.CanModify && row.HasOverride).Select(static row => RestoreOperation(row.AdapterId)).ToList();
            return ApplyAsync("RestoreAll", operations);
        }

        public void RefreshEnabledState()
        {
            if (_enabledStateIsGpoConfigured)
            {
                _isEnabled = _enabledGpoRuleConfiguration == GpoRuleConfigured.Enabled;
            }
            else
            {
                _isEnabled = _generalSettings.Enabled.MacAddressChanger;
            }

            OnPropertyChanged(nameof(IsEnabled));
            NotifyCommands();
        }

        private async Task ApplyAsync(string action, IReadOnlyList<ApplyOperation> operations)
        {
            if (IsBusy)
            {
                return;
            }

            if (operations == null || operations.Count == 0)
            {
                StatusMessage = "No adapters to change.";
                return;
            }

            IsBusy = true;
            var succeeded = false;
            try
            {
                var request = new ApplyBatchRequest { Operations = operations.ToList() };
                var applied = await Task.Run(() => MacAddressChangerClient.TryApply(request, out _)).ConfigureAwait(true);
                succeeded = applied != null && applied.Success;
                await ReloadAsync(false).ConfigureAwait(true);
                StatusMessage = succeeded
                    ? "Updated " + operations.Count + " adapter(s). The connection drops until the adapter starts again."
                    : applied?.Error ?? "The change failed.";
            }
            finally
            {
                IsBusy = false;
                PowerToysTelemetry.Log.WriteEvent(new MacAddressChangerActionEvent
                {
                    Action = action,
                    Successful = succeeded,
                    AdapterCount = operations.Count,
                });
            }
        }

        private async Task ReloadAsync(bool manageBusy)
        {
            if (manageBusy && IsBusy)
            {
                return;
            }

            if (manageBusy)
            {
                IsBusy = true;
            }

            try
            {
                var listed = await Task.Run(() => MacAddressChangerClient.TryList(out _)).ConfigureAwait(true);
                Adapters.Clear();
                SelectedAdapter = null;
                if (listed?.Adapters != null)
                {
                    foreach (var adapter in listed.Adapters)
                    {
                        Adapters.Add(ToRow(adapter));
                    }
                }

                if (manageBusy)
                {
                    StatusMessage = listed != null && listed.Success
                        ? Adapters.Count + " adapter(s)."
                        : listed?.Error ?? "The adapter list could not be read.";
                }

                NotifyCommands();
            }
            finally
            {
                if (manageBusy)
                {
                    IsBusy = false;
                }
            }
        }

        private static MacAdapterRow ToRow(AdapterSnapshot adapter)
        {
            var current = string.IsNullOrEmpty(adapter.CurrentMac) ? "unavailable" : adapter.CurrentMac;
            var original = string.IsNullOrEmpty(adapter.OriginalMac) ? "unknown" : adapter.OriginalMac;
            var overrideText = adapter.HasOverride ? (string.IsNullOrEmpty(adapter.OverrideMac) ? "set" : adapter.OverrideMac) : "none";
            var description = string.IsNullOrEmpty(adapter.Description) || string.Equals(adapter.Description, adapter.Name, StringComparison.Ordinal) ? adapter.InterfaceType : adapter.Description;
            return new MacAdapterRow
            {
                AdapterId = adapter.AdapterId,
                Title = adapter.Name,
                Detail = description + " · " + adapter.Status + " · Current " + current + " · Original " + original + " · Override " + overrideText,
                CanModify = adapter.CanModify,
                HasOverride = adapter.HasOverride,
            };
        }

        private static ApplyOperation SetOperation(string adapterId, string mac)
        {
            return new ApplyOperation
            {
                AdapterId = adapterId,
                Action = ApplyOperation.SetAction,
                Mac = mac,
            };
        }

        private static ApplyOperation RestoreOperation(string adapterId)
        {
            return new ApplyOperation
            {
                AdapterId = adapterId,
                Action = ApplyOperation.RestoreAction,
            };
        }

        private static string NextMac(ISet<string> used)
        {
            for (var attempt = 0; attempt < 8; attempt++)
            {
                var formatted = MacAddress.Format(MacAddress.GenerateRandom());
                if (used.Add(formatted))
                {
                    return formatted;
                }
            }

            return MacAddress.Format(MacAddress.GenerateRandom());
        }

        private void NotifyCommands()
        {
            OnPropertyChanged(nameof(CanActOnSelection));
            OnPropertyChanged(nameof(CanSetCustom));
            OnPropertyChanged(nameof(CanActOnAll));
            OnPropertyChanged(nameof(CanRestoreAll));
        }
    }
}
