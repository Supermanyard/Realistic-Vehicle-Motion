// ---------------------------------------------------------------------------
// Derived from Advanced Vehicle Options (AVO).
//   Original work Copyright (C) SamsamTS and the AVO contributors.
//   AVO is licensed under the GNU General Public License version 2.
// This file was substantially modified by Ra6mt for
//   Realistic Vehicle Motion (RVM) during 2026 (versions 1.0.x - 1.2.0).
// RVM as a whole is distributed under the GNU GPL v2; see LICENSE.
// ---------------------------------------------------------------------------
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Thin compatibility shim. The main-toolbar tab is now owned by the
    /// vehicle panel itself (TuningMainPanel), exactly like Advanced Vehicle
    /// Options owns its own tab. All the old tab-juggling code lived here and
    /// caused two problems:
    ///
    ///  1. clicking the icon opened the SETTINGS window instead of the
    ///     vehicle window;
    ///  2. every time any other toolbar tool was clicked we called
    ///     toolStrip.closeButton.SimulateClick(), which also reset other mods'
    ///     tabs — that is what made Find It throw.
    ///
    /// Both are gone: we only ever call SimulateClick when OUR own title-bar
    /// close button is pressed, which is what AVO does.
    /// </summary>
    public static class MainToolbarButton
    {
        public static bool Added { get { return VehicleTuningPanel.IsOpen; } }

        /// <summary>Called on level load — honour the user's preference.</summary>
        public static void TryAdd()
        {
            VehicleTuningPanel.SetToolbarVisible(ModSettings.showToolbarButton);
        }

        public static void SetEnabled(bool enabled)
        {
            VehicleTuningPanel.SetToolbarVisible(enabled);
        }

        /// <summary>No-op: the settings window has no toolbar tab of its own.</summary>
        public static void SetFocused(bool focused)
        {
        }

        public static void BringToFront()
        {
        }
    }
}
