// ---------------------------------------------------------------------------
// Derived from Advanced Vehicle Options (AVO).
//   Original work Copyright (C) SamsamTS and the AVO contributors.
//   AVO is licensed under the GNU General Public License version 2.
// This file was substantially modified by Ra6mt for
//   Realistic Vehicle Motion (RVM) during 2026 (versions 1.0.x - 1.2.0).
// RVM as a whole is distributed under the GNU GPL v2; see LICENSE.
// ---------------------------------------------------------------------------
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.UI;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Optional Unified UI (UUI) integration.
    ///
    /// Registers a toolbar button in the UUI panel. Clicking it toggles the
    /// Realistic Vehicle Motion floating settings panel (SettingsPanel), so
    /// options can be reached both from the main UUI toolbar and via F6.
    ///
    /// IMPLEMENTATION: fully reflective — we never reference UnifiedUILib.dll
    /// at compile time. If UUI is not installed, this is a silent no-op. If it
    /// is installed, we locate UnifiedUI.API.UUIAPI via reflection and invoke
    /// its Register(Texture2D, ...) overload.
    ///
    /// The button is registered with groupName = null, which UUI places in the
    /// DEFAULT group on the MAIN toolbar tab (not inside a named sub-group),
    /// matching how AVO surfaces its button. The icon is a 40x40 transparent
    /// foreground texture embedded in this assembly as a resource.
    /// </summary>
    public static class UUIIntegration
    {
        private static bool _registered;
        private const string IconResourceName = "SmoothTurn.Resources.uui_icon_40.png";

        /// <summary>True if the UUI toolbar button was successfully registered.</summary>
        public static bool Registered { get { return _registered; } }

        /// <summary>
        /// Attempt to register with UUI. Safe to call every load; only
        /// registers once. Silently does nothing if UUI is absent.
        /// </summary>
        public static void TryRegister()
        {
            if (_registered) return;
            try
            {
                // Locate UnifiedUI.API.UUIAPI across loaded assemblies.
                Type uuiApi = null;
                Assembly[] asms = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < asms.Length; i++)
                {
                    Assembly a = asms[i];
                    if (a == null) continue;
                    string n = a.GetName().Name;
                    if (n == "UnifiedUILib" || n == "UnifiedUI")
                    {
                        uuiApi = a.GetType("UnifiedUI.API.UUIAPI");
                        if (uuiApi != null) break;
                    }
                }
                if (uuiApi == null)
                {
                    Debug.Log("[RVM] UUI not detected — skipping toolbar button (F6 still works).");
                    return;
                }

                // Resolve the parameter types we need.
                Type tToolBase = typeof(ToolBase);
                Type tSavedInputKey = typeof(SavedInputKey);
                Type tActionBool = typeof(Action<bool>);
                Type tActionTool = typeof(Action<>).MakeGenericType(tToolBase);
                Type tDict = typeof(Dictionary<,>).MakeGenericType(tSavedInputKey, typeof(Func<bool>));

                // Register(string modName, string groupName, string tooltip,
                //          Texture2D icon, Action<bool> onToggle,
                //          Action<ToolBase> onToolChanged, SavedInputKey key,
                //          Dictionary<SavedInputKey, Func<bool>> activeKeys)
                MethodInfo register = uuiApi.GetMethod("Register", new Type[]
                {
                    typeof(string), typeof(string), typeof(string), typeof(Texture2D),
                    tActionBool, tActionTool, tSavedInputKey, tDict
                });
                if (register == null)
                {
                    Debug.LogWarning("[RVM] UUI Register(Texture2D) overload not found.");
                    return;
                }

                // Load the real icon from the embedded 40x40 PNG resource;
                // fall back to a solid-colour texture if the resource is missing.
                Texture2D icon = LoadEmbeddedIcon() ?? MakeSolidIcon(32, 32, new Color(0.18f, 0.29f, 0.47f));

                // onToggle is called by UUI on each button click; ignore the
                // value and toggle our floating settings panel instead.
                // The button's pressed state is synced by SettingsPanel via
                // SetButtonState() below when the panel opens/closes externally.
                Action<bool> onToggle = delegate(bool val)
                {
                    SettingsPanel.Toggle();
                };

                string tooltip = L.Get("uuiTooltip");

                // groupName = null → UUI DEFAULT group on the MAIN toolbar tab,
                // appended at the end of the existing buttons (like AVO).
                register.Invoke(null, new object[]
                {
                    "RVM", null, tooltip, icon,
                    onToggle, null, null, null
                });

                _registered = true;
                Debug.Log("[RVM] UUI toolbar button registered in default group (main tab).");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] UUI integration failed: " + e.Message);
            }
        }

        private static Texture2D _cachedIcon;

        /// <summary>
        /// v1.0.21 — shared access to the embedded mod icon so the F6 title bar
        /// can show the same mark as the UUI button. Cached; loads on first use.
        /// </summary>
        public static Texture2D GetIconTexture()
        {
            if (_cachedIcon == null) _cachedIcon = LoadEmbeddedIcon();
            return _cachedIcon;
        }

        /// <summary>Load the 40x40 transparent icon embedded in this assembly.</summary>
        private static Texture2D LoadEmbeddedIcon()
        {
            try
            {
                Assembly asm = typeof(UUIIntegration).Assembly;
                using (Stream s = asm.GetManifestResourceStream(IconResourceName))
                {
                    if (s == null)
                    {
                        Debug.LogWarning("[RVM] UUI icon resource not found: " + IconResourceName);
                        return null;
                    }
                    byte[] bytes = new byte[s.Length];
                    int read = 0;
                    while (read < bytes.Length)
                    {
                        int n = s.Read(bytes, read, bytes.Length - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    Texture2D tex = new Texture2D(40, 40, TextureFormat.ARGB32, false);
                    tex.name = "RVM_UUI_Icon";
                    if (tex.LoadImage(bytes))
                        return tex;
                    UnityEngine.Object.Destroy(tex);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] Failed to load UUI icon: " + e.Message);
            }
            return null;
        }

        /// <summary>Generate a flat solid-colour Texture2D as a last-resort fallback.</summary>
        private static Texture2D MakeSolidIcon(int w, int h, Color c)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.ARGB32, false);
            tex.name = "RVM_UUI_Icon_Fallback";
            Color[] px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = c;
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
