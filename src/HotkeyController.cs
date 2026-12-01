using System;
using ICities;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// In-game hotkey: F6 opens / closes the floating settings panel.
    ///
    /// Registered through IThreadingExtension (the game auto-discovers it in
    /// the mod assembly). OnUpdate runs on the main thread, so it is safe to
    /// touch the UI here. Everything is wrapped in try/catch and the panel
    /// itself guards against a missing UIView, so a key press can never
    /// break loading or the simulation.
    /// </summary>
    public class RVMHotkey : ThreadingExtensionBase
    {
        public override void OnUpdate(float realTimeDelta, float simulationTimeDelta)
        {
            try
            {
                if (!Input.GetKeyDown(KeyCode.F6)) return;
                SettingsPanel.Toggle();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] F6 hotkey failed: " + e.Message);
            }
        }
    }
}
