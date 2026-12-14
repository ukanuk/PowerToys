// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information.

using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Tracing;

using Microsoft.PowerToys.Telemetry;
using Microsoft.PowerToys.Telemetry.Events;

namespace Microsoft.PowerToys.Settings.UI.ViewModels
{
    [EventData]
    [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties)]
    public class MacAddressChangerActionEvent : EventBase, IEvent
    {
        public MacAddressChangerActionEvent()
        {
            EventName = "MacAddressChanger_Action";
            Action = string.Empty;
        }

        public string Action { get; set; }

        public bool Successful { get; set; }

        public int AdapterCount { get; set; }

        public PartA_PrivTags PartA_PrivTags => PartA_PrivTags.ProductAndServiceUsage;
    }
}
