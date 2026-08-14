using System;
using System.Collections.Generic;

namespace Perpetuum.Services.Onboarding
{
    /// <summary>
    /// Supplies server-owned English fallback text for onboarding content. Custom dictionaries are
    /// transmitted during sign-in, so these tokens work with the stock client without editing its
    /// packaged resources or the mounted runtime configuration.
    /// </summary>
    public sealed class OnboardingLocalization
    {
        private static readonly IReadOnlyDictionary<string, string> Entries =
            new Dictionary<string, string>
            {
                {
                    "mission_tutorialchecklist_transport_desc",
                    "Start of shift: minimize the completed Rookie Checklist, then keep " +
                    "Assignments and Mentor available. After deploying, use Landmarks to follow " +
                    "objective A. Item Supply loads the package automatically; Item Delivery " +
                    "requires dragging it from Robot Cargo into Submit items."
                },
                {
                    "mission_sfc_transport_reach",
                    "After deploying, open Landmarks and double-click objective A to travel to the pickup."
                },
                {
                    "mission_sfc_transport_supply",
                    "Approach Item Supply. When the Arkhe stops, double-click Item Supply again; it loads the SynSec container into Cargo automatically."
                },
                {
                    "mission_sfc_transport_submit",
                    "Approach Item Delivery. When the Arkhe stops, double-click it again, open Robot Cargo, and drag the SynSec container into Submit items."
                },
                {
                    "mission_sfc_target_acquisition_title",
                    "Target Acquisition"
                },
                {
                    "mission_sfc_target_acquisition_description",
                    "Report to the nearby teleporter and take its Shooting Range channel. Walking " +
                    "to the range is possible, but the teleporter is faster. At the range, lock and " +
                    "destroy a training Drone, recover ammunition from its loot " +
                    "container, then return to the training terminal."
                },
                {
                    "mission_sfc_target_acquisition_success",
                    "Report accepted. Range-control certification complete."
                },
                {
                    "mission_sfc_target_acquisition_reach",
                    "Go to the nearby teleporter. On arrival, double-click it again and choose Shooting Range. Walking also works."
                },
                {
                    "mission_sfc_target_acquisition_teleport",
                    "Use this teleporter's Shooting Range channel."
                },
                {
                    "mission_sfc_target_acquisition_arrive",
                    "Move into the shooting-range marker."
                },
                {
                    "mission_sfc_target_acquisition_lock",
                    "Select a nearby training Drone and establish a primary lock (default: R)."
                },
                {
                    "mission_sfc_target_acquisition_destroy",
                    "Press Space to activate all fitted weapons, or click the autocannon module, and destroy the locked target."
                },
                {
                    "mission_sfc_target_acquisition_loot",
                    "Go to the wreck marker, open the Drone's loot container, and transfer its small projectile ammunition to Cargo."
                },
                {
                    "mission_sfc_target_acquisition_return",
                    "Return to the training terminal. Walking or teleporting back both count."
                }
            };

        public OnboardingLocalization(ICustomDictionary customDictionary)
        {
            if (customDictionary == null)
                throw new ArgumentNullException(nameof(customDictionary));

            // Existing language files are distinct dictionaries. Until translations are authored,
            // add the English fallback to every loaded language so a token never leaks into UI.
            var updated = new HashSet<Dictionary<string, object>>();
            for (int language = 0; language <= 17; language++)
            {
                Dictionary<string, object> dictionary = customDictionary.GetDictionary(language);
                if (dictionary == null || !updated.Add(dictionary))
                    continue;

                foreach (KeyValuePair<string, string> entry in Entries)
                {
                    dictionary[entry.Key] = entry.Value;
                }
            }
        }
    }
}
