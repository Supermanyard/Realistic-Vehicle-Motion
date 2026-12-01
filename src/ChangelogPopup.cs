using System;
using ColossalFramework.UI;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// One-time changelog popup: after the mod is updated, the first city
    /// load shows a panel with what changed. Shown once per version.
    ///
    /// Design:
    ///  - Dark theme (near-black panel, white text).
    ///  - Title bar is draggable: moveDelta is applied directly (NOT inverted)
    ///    so the panel follows the cursor.
    ///  - Body text lives inside a clipped UIPanel with mouse-wheel scrolling,
    ///    so long content never overflows the window.
    ///  - OK button has autoSize=false to break the OnFontTextureRebuilt ->
    ///    Invalidate -> AutoSize -> set_size recursion that caused crashes.
    /// Everything is wrapped in try/catch - a popup must never break loading.
    /// </summary>
    public static class ChangelogPopup
    {
        private const string PanelName = "RVMMChangelog";
        // v1.0.17: 540 -> 640. The old width plus a 40px right margin still
        // clipped the last words of long localised lines; the wider frame and
        // the larger body margin below keep every wrapped line inside the
        // scroll view in all nine languages.
        private const float Width = 640f;
        private const float Height = 540f;
        private const float DragBarH = 46f;
        // Extra gap below the blue separator so the body text does not crowd
        // the title bar — the user asked for more breathing room up top.
        private const float BodyTop = DragBarH + 34f;
        private const float BodyH = Height - BodyTop - 64f; // leave room for OK

        private static bool _dragging;

        // Independent marker for this release's notes. Previously the popup
        // compared lastSeenVersion to ModInfo.Version; when both were "1.0.0"
        // the notes never appeared. Bumping this ID shows the notes exactly
        // once after every update where it changes, regardless of version.
        // v1.2.0 refresh: bumped the marker so players who already saw the
        // 1.2.0 notes get the updated detailed text once. This bump also
        // reflects the revised performance-preset tiers and trimmed notes.
        // ModInfo.Version stays 1.2.0 — this is not a new release.
        private const string ChangelogId = "rvm-1.2.0g";

        public static void MaybeShow()
        {
            try
            {
                if (ModSettings.lastSeenChangelog == ChangelogId) return;
                ModSettings.lastSeenChangelog = ChangelogId;
                ModSettings.lastSeenVersion = ModInfo.Version;
                ModSettings.Save();
                Build();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] changelog popup failed: " + e.Message);
            }
        }

        /// <summary>Force-open the notes (used by the settings panel button).</summary>
        public static void Show()
        {
            try { Build(); }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] changelog popup show failed: " + e.Message);
            }
        }

        private static void Build()
        {
            UIView view = UIView.GetAView();
            if (view == null) return;

            UIComponent old = view.FindUIComponent(PanelName);
            if (old != null) UnityEngine.Object.Destroy(old.gameObject);

            // --- Panel: frosted-glass theme ---
            UIPanel panel = (UIPanel)view.AddUIComponent(typeof(UIPanel));
            panel.name = PanelName;
            GlassStyle.BodyPanel(panel);
            panel.size = new Vector2(Width, Height);
            panel.relativePosition = new Vector3(
                (view.fixedWidth - Width) * 0.5f,
                (view.fixedHeight - Height) * 0.5f);
            panel.isInteractive = true;
            GlassStyle.FrontMost(panel);

            // --- Drag strip (glass) ---
            UIPanel dragBar = (UIPanel)panel.AddUIComponent(typeof(UIPanel));
            dragBar.name = PanelName + "Drag";
            dragBar.size = new Vector2(Width, DragBarH);
            dragBar.relativePosition = Vector3.zero;
            dragBar.isInteractive = true;
            GlassStyle.TitleBar(dragBar, Width);
            dragBar.eventMouseDown += delegate(UIComponent c, UIMouseEventParameter p)
            {
                if (p.buttons.IsFlagSet(UIMouseButton.Left))
                {
                    _dragging = true;
                    panel.BringToFront();
                    p.Use();
                }
            };
            dragBar.eventMouseMove += delegate(UIComponent c, UIMouseEventParameter p)
            {
                if (!_dragging) return;
                // X follows cursor directly; Y is inverted because Unity UI
                // screen-space Y points down while moveDelta is in UI space.
                panel.relativePosition += new Vector3(p.moveDelta.x, -p.moveDelta.y, 0f);
                p.Use();
            };
            dragBar.eventMouseUp += delegate(UIComponent c, UIMouseEventParameter p) { _dragging = false; };
            dragBar.eventMouseLeave += delegate(UIComponent c, UIMouseEventParameter p) { _dragging = false; };

            // --- Title ---
            UILabel title = (UILabel)panel.AddUIComponent(typeof(UILabel));
            title.text = L.Get("clTitle");
            title.textScale = 1.4f;
            title.textColor = new Color32(240, 240, 246, 255);
            title.relativePosition = new Vector3(24f, 12f);

            // --- Version badge ---
            UILabel version = (UILabel)panel.AddUIComponent(typeof(UILabel));
            version.text = "v" + ModInfo.Version;
            version.textScale = 1.05f;
            version.textColor = new Color32(150, 165, 185, 255);
            version.relativePosition = new Vector3(Width - 86f, 16f);

            // The old bright-blue separator strip was removed: it looked
            // too long and did not match the frame width.

            // --- Scrollable body ---
            // UIScrollablePanel provides native clipping + wheel scrolling,
            // which UIPanel.clipChildren does not reliably do for UILabel
            // text rendering in CS1's UI framework.
            UIScrollablePanel scroll = (UIScrollablePanel)panel.AddUIComponent(typeof(UIScrollablePanel));
            scroll.size = new Vector2(Width - 48f, BodyH);
            scroll.relativePosition = new Vector3(24f, BodyTop);
            scroll.clipChildren = true;
            scroll.autoLayout = false;
            scroll.isInteractive = true;

            UILabel body = (UILabel)scroll.AddUIComponent(typeof(UILabel));
            // autoSize MUST be false: in CS1 a label with autoSize=true ignores
            // both its explicit width and wordWrap, so long lines run under the
            // scrollbar and get clipped instead of wrapping.
            body.autoSize = false;
            body.text = L.Get("clBody");
            body.textScale = 0.95f;
            body.textColor = new Color32(222, 222, 228, 255);
            body.textAlignment = UIHorizontalAlignment.Left;
            // v1.0.17 CLIPPING FIX — leave room for the scrollbar, its thumb
            // and the label's own glyph padding. The previous 40px reserve was
            // not enough for the longest localised lines, so the rightmost
            // characters disappeared. 88px is deliberate and applies to BOTH
            // width and maximumSize (CS1 uses maximumSize for word wrapping).
            float bodyW = scroll.width - 88f;
            body.width = bodyW;
            body.maximumSize = new Vector2(bodyW, 0f);
            body.wordWrap = true;
            body.autoHeight = true;
            body.relativePosition = new Vector3(8f, 6f);

            // --- OK button ---
            UIButton ok = (UIButton)panel.AddUIComponent(typeof(UIButton));
            ok.text = L.Get("ok");
            ok.textScale = 1.05f;
            ok.textColor = new Color32(235, 235, 240, 255);
            ok.disabledTextColor = new Color32(120, 120, 125, 255);
            ok.autoSize = false;
            ok.size = new Vector2(160f, 40f);
            ok.relativePosition = new Vector3((Width - 160f) * 0.5f, Height - 52f);
            ok.normalBgSprite = "ButtonMenu";
            ok.hoveredBgSprite = "ButtonMenuHovered";
            ok.pressedBgSprite = "ButtonMenuPressed";
            ok.focusedBgSprite = "ButtonMenuFocused";
            ok.color = new Color32(45, 75, 120, 255);
            ok.eventClicked += delegate(UIComponent c, UIMouseEventParameter p)
            {
                UnityEngine.Object.Destroy(panel.gameObject);
            };
        }
    }
}
