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
using ColossalFramework.UI;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Shared "glass" panel look for all RVM windows. CS1's UI has no true
    /// blur effect, so we emulate frosted glass with a tintable nine-sliced
    /// sprite. The bright blue separator line under the title was removed:
    /// users reported it looked too long and did not match the frame width.
    ///
    /// Transparency is user-selectable (F6): semi-transparent or fully
    /// opaque. Registered panels/bars are recoloured immediately on change.
    /// </summary>
    public static class GlassStyle
    {
        public const string PanelSprite = "GenericPanel";

        private static bool _transparent = true;
        private static readonly List<UIPanel> _bodies = new List<UIPanel>();
        private static readonly List<UIPanel> _bars = new List<UIPanel>();

        public static Color32 Body
        {
            get { return _transparent ? new Color32(22, 29, 40, 236) : new Color32(22, 29, 40, 255); }
        }
        public static Color32 Bar
        {
            get { return _transparent ? new Color32(34, 52, 78, 244) : new Color32(34, 52, 78, 255); }
        }
        public static Color32 Inner
        {
            get { return _transparent ? new Color32(12, 16, 24, 200) : new Color32(12, 16, 24, 255); }
        }
        // Kept for text accents only - no longer drawn as a blue strip.
        public static readonly Color32 Accent = new Color32(80, 140, 200, 255);
        public static readonly Color32 Text = new Color32(240, 244, 250, 255);
        public static readonly Color32 TextDim = new Color32(158, 172, 190, 255);

        public static bool Transparent
        {
            get { return _transparent; }
            set { SetTransparent(value); }
        }

        /// <summary>Paint a panel with the glass body look and remember it.</summary>
        public static void BodyPanel(UIPanel p)
        {
            if (p == null) return;
            p.backgroundSprite = PanelSprite;
            p.color = Body;
            if (!_bodies.Contains(p)) _bodies.Add(p);
        }

        /// <summary>Paint a title/drag bar. No glint strip any more.</summary>
        public static void TitleBar(UIPanel bar, float barWidth)
        {
            if (bar == null) return;
            bar.backgroundSprite = PanelSprite;
            bar.color = Bar;
            if (!_bars.Contains(bar)) _bars.Add(bar);
        }

        /// <summary>Apply the user's transparency choice to every open panel.</summary>
        public static void SetTransparent(bool transparent)
        {
            _transparent = transparent;
            for (int i = _bodies.Count - 1; i >= 0; i--)
            {
                UIPanel p = _bodies[i];
                if (p == null) { _bodies.RemoveAt(i); continue; }
                p.color = Body;
            }
            for (int i = _bars.Count - 1; i >= 0; i--)
            {
                UIPanel p = _bars[i];
                if (p == null) { _bars.RemoveAt(i); continue; }
                p.color = Bar;
            }
        }

        /// <summary>
        /// Put one of our windows above the game's pause/content-manager modal
        /// so its own X button stays clickable while the game is paused.
        /// </summary>
        public static void FrontMost(UIComponent c)
        {
            if (c == null) return;
            c.zOrder = 10000;
            c.BringToFront();
        }

        /// <summary>
        /// DISABLED. This used to pop the game's modal input stack so our
        /// window looked "clickable" above Options / Content Manager. Doing so
        /// left those game windows permanently uncloseable (the player had to
        /// quit the game). AVO never needs it: its window is a normal toolbar
        /// panel, and closing it resets the toolbar instead. Kept as a no-op so
        /// any stale call site is harmless.
        /// </summary>
        public static void ClearModalBlock()
        {
            // intentionally empty — never touch UIView's modal stack.
        }
    }
}
