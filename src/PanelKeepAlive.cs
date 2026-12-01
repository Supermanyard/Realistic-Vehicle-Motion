using System;
using ColossalFramework.UI;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Attached to the vehicle tuning panel's GameObject. Two jobs:
    ///   1. Keep the panel (and its X button) above the game's pause menu /
    ///      content-manager modal, which otherwise swallows every click.
    ///   2. Provide an ESC-to-close fallback that works regardless of which
    ///      window currently owns UI focus.
    /// </summary>
    public class PanelKeepAlive : MonoBehaviour
    {
        public UIComponent target;
        public Action onEscape;

        private void Update()
        {
            if (target == null)
            {
                UnityEngine.Object.Destroy(this);
                return;
            }
            if (!target.isVisible) return;

            if (target.zOrder < 900000) target.zOrder = 900000;
            target.BringToFront();

            try
            {
                if (Input.GetKeyDown(KeyCode.Escape) && onEscape != null) onEscape();
            }
            catch { }
        }
    }
}
