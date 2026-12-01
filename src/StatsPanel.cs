using System;
using System.Collections.Generic;
using ColossalFramework;
using ColossalFramework.UI;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Live, in-game statistics window (F6 -> Live statistics).
    ///
    /// Layout mirrors the vehicle-tuning window (860 x 710, glass frame,
    /// draggable title bar, X + ESC close). The body is a 2-column x 3-row
    /// grid of sections; each section is a set of cards with a SMALL dim
    /// caption and a LARGE bright number, so the numbers read at a glance.
    ///
    /// Data comes from LiveStats, which only counts while this window is
    /// visible (see LiveStats.Enabled). Values refresh on a 0.5 s tick, so
    /// there is no per-frame UI work. All text is localised through L and
    /// re-bound on language change. Every handler is wrapped in try/catch and
    /// all labels use autoSize=false (CS1 font-texture rebuild crash guard).
    ///
    /// v1.2.0: dropped the four counters that never changed (vanilla turns /
    /// catch-ups / emergency pull-overs / emergency slowdowns); the error
    /// number now uses a soft magenta-pink instead of blue; every small
    /// caption has a hover hint; and the ESC/free-camera interaction no
    /// longer closes or freezes the window.
    /// </summary>
    public static class StatsPanel
    {
        private const string PanelName = "RVMStatsPanel";
        private const float WIDTH = 860f;
        private const float HEIGHT = 710f;
        private const float TITLE_H = 40f;
        private const float MARGIN = 26f;
        private const float COL_GAP = 20f;
        private const float ROW_GAP = 8f;
        private const float HINT_H = 18f;
        private const float REFRESH_INTERVAL = 0.5f;

        private static readonly Color32 Caption = new Color32(150, 168, 190, 255);
        private static readonly Color32 SectionTitle = new Color32(96, 168, 224, 255);
        private static readonly Color32 Number = new Color32(138, 214, 255, 255);
        // v1.2.0: the error counter is pink leaning magenta, matching the
        // blue of the other numbers but deliberately soft, not alarming.
        private static readonly Color32 NumberError = new Color32(235, 150, 200, 255);
        private static readonly Color32 White = new Color32(238, 244, 250, 255);

        private static UIPanel _panel;
        private static bool _dragging;
        private static StatsTicker _ticker;
        // True while the user has the window open. Used to restore it after
        // free camera (the game hides UI then) and to ignore ESC during it.
        private static bool _open;
        private static readonly List<Action> _valueUpdaters = new List<Action>();
        private static readonly List<LabelBinding> _labelBindings = new List<LabelBinding>();

        private class LabelBinding
        {
            public UILabel label;
            public string key;
            public string tipKey;
        }

        private class CardDef
        {
            public string key;
            public Func<string> value;
            public float scale;
            public bool error;

            public CardDef(string k, Func<string> v, float s, bool e)
            {
                key = k; value = v; scale = s; error = e;
            }
        }

        /// <summary>True while the statistics window is on screen.</summary>
        public static bool Visible { get { return _panel != null && _panel.isVisible; } }

        public static void Toggle()
        {
            if (Visible) Close(); else Open();
        }

        public static void Open()
        {
            try
            {
                UIView view = UIView.GetAView();
                if (view == null) return;
                Close();
                _valueUpdaters.Clear();
                _labelBindings.Clear();

                _panel = (UIPanel)view.AddUIComponent(typeof(UIPanel));
                _panel.name = PanelName;
                GlassStyle.BodyPanel(_panel);
                _panel.size = new Vector2(WIDTH, HEIGHT);
                _panel.relativePosition = new Vector3(
                    Mathf.Floor((view.fixedWidth - WIDTH) * 0.5f),
                    Mathf.Floor((view.fixedHeight - HEIGHT) * 0.5f));
                _panel.isInteractive = true;
                _panel.canFocus = true;
                GlassStyle.FrontMost(_panel);

                BuildTitleBar();
                BuildBody();

                // Start counting from the moment the window opens.
                LiveStats.Reset();
                LiveStats.Enabled = true;
                _open = true;

                _ticker = _panel.gameObject.AddComponent<StatsTicker>();
                _ticker.target = _panel;
                _ticker.onEscape = Close;

                L.LanguageChanged -= OnLanguageChanged;
                L.LanguageChanged += OnLanguageChanged;

                RefreshValues();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] stats panel open failed: " + e);
            }
        }

        public static void Close()
        {
            try
            {
                _open = false;
                LiveStats.Enabled = false;
                L.LanguageChanged -= OnLanguageChanged;
                _valueUpdaters.Clear();
                _labelBindings.Clear();
                if (_ticker != null)
                {
                    UnityEngine.Object.Destroy(_ticker);
                    _ticker = null;
                }
                if (_panel != null)
                {
                    UnityEngine.Object.Destroy(_panel.gameObject);
                    _panel = null;
                }
            }
            catch { }
        }

        private static void OnLanguageChanged()
        {
            try
            {
                for (int i = 0; i < _labelBindings.Count; i++)
                {
                    LabelBinding b = _labelBindings[i];
                    if (b.label == null) continue;
                    b.label.text = L.Get(b.key);
                    if (!string.IsNullOrEmpty(b.tipKey)) b.label.tooltip = L.Get(b.tipKey);
                }
            }
            catch { }
        }

        private static void Track(UILabel label, string key, string tipKey)
        {
            if (label == null) return;
            _labelBindings.Add(new LabelBinding { label = label, key = key, tipKey = tipKey });
        }

        private static void BuildTitleBar()
        {
            UIPanel bar = (UIPanel)_panel.AddUIComponent(typeof(UIPanel));
            bar.size = new Vector2(WIDTH, TITLE_H);
            bar.relativePosition = Vector3.zero;
            bar.isInteractive = true;
            GlassStyle.TitleBar(bar, WIDTH);

            UILabel title = (UILabel)bar.AddUIComponent(typeof(UILabel));
            title.text = L.Get("statsTitle");
            title.textColor = White;
            title.textScale = 1.1f;
            title.autoSize = false;
            title.size = new Vector2(WIDTH - 90f, TITLE_H);
            title.relativePosition = new Vector3(14f, 10f);
            Track(title, "statsTitle", null);

            UIButton close = (UIButton)bar.AddUIComponent(typeof(UIButton));
            close.text = "X";
            close.textColor = White;
            close.size = new Vector2(28f, 28f);
            close.relativePosition = new Vector3(WIDTH - 34f, 6f);
            close.autoSize = false;
            close.eventClicked += delegate(UIComponent c, UIMouseEventParameter p) { try { Close(); } catch { } };

            bar.eventMouseDown += delegate(UIComponent c, UIMouseEventParameter p)
            {
                if (p.buttons.IsFlagSet(UIMouseButton.Left)) { _dragging = true; _panel.BringToFront(); p.Use(); }
            };
            bar.eventMouseMove += delegate(UIComponent c, UIMouseEventParameter p)
            {
                if (!_dragging) return;
                _panel.relativePosition += new Vector3(p.moveDelta.x, -p.moveDelta.y, 0f);
                p.Use();
            };
            bar.eventMouseUp += delegate(UIComponent c, UIMouseEventParameter p) { _dragging = false; };
        }

        private static void BuildBody()
        {
            float contentW = WIDTH - MARGIN * 2f;
            float colW = (contentW - COL_GAP) * 0.5f;
            float top = TITLE_H + 6f;
            float availH = HEIGHT - top - HINT_H - 6f;
            float rowH = (availH - ROW_GAP * 2f) / 3f;

            // Left column: overview / path / heading.  Right: yield / emergency / reaction.
            BuildSection(MARGIN, top + 0f * (rowH + ROW_GAP), colW, rowH, "stSecOverview", new List<CardDef>
            {
                new CardDef("stElapsed", delegate { return LiveStats.Elapsed.ToString("F1") + "s"; }, 1.9f, false),
                new CardDef("stFrames", delegate { return LiveStats.Prefix.ToString("F0"); }, 1.9f, false),
                new CardDef("stPathMods", delegate { return LiveStats.PathMods.ToString("F0"); }, 1.9f, false),
                new CardDef("stErrors", delegate { return LiveStats.Errors.ToString("F0"); }, 1.9f, true),
            });
            BuildSection(MARGIN, top + 1f * (rowH + ROW_GAP), colW, rowH, "stSecPath", new List<CardDef>
            {
                new CardDef("stLookahead", delegate { return LiveStats.LookOriginal.ToString("F1") + "→" + LiveStats.LookExpanded.ToString("F1") + "m"; }, 1.45f, false),
                new CardDef("stTurnGuard", delegate { return LiveStats.TurnGuard.ToString("F0"); }, 1.9f, false),
                new CardDef("stLowMerge", delegate { return LiveStats.LowMerge.ToString("F0"); }, 1.9f, false),
                new CardDef("stPathEntries", delegate { return LiveStats.PathEntries.ToString("F0"); }, 1.9f, false),
            });
            BuildSection(MARGIN, top + 2f * (rowH + ROW_GAP), colW, rowH, "stSecHeading", new List<CardDef>
            {
                new CardDef("stSmall", delegate { return LiveStats.Small.ToString("F0"); }, 1.9f, false),
                new CardDef("stMaxDelta", delegate { return LiveStats.MaxDelta.ToString("F1") + "°"; }, 1.9f, false),
            });
            BuildSection(MARGIN + colW + COL_GAP, top + 0f * (rowH + ROW_GAP), colW, rowH, "stSecYield", new List<CardDef>
            {
                new CardDef("stYields", delegate { return LiveStats.Yields.ToString("F0"); }, 1.9f, false),
                new CardDef("stYieldAngle", delegate { return LiveStats.YieldAngle.ToString("F1") + "°"; }, 1.9f, false),
                new CardDef("stYieldSlow", delegate { return LiveStats.YieldSlow.ToString("F2"); }, 1.9f, false),
            });
            BuildSection(MARGIN + colW + COL_GAP, top + 1f * (rowH + ROW_GAP), colW, rowH, "stSecEmergency", new List<CardDef>
            {
                new CardDef("stEmergCaps", delegate { return LiveStats.EmergCaps.ToString("F0"); }, 1.9f, false),
                new CardDef("stEmergCapAvg", delegate { return LiveStats.EmergCapAvg.ToString("F2"); }, 1.9f, false),
            });
            BuildSection(MARGIN + colW + COL_GAP, top + 2f * (rowH + ROW_GAP), colW, rowH, "stSecReaction", new List<CardDef>
            {
                new CardDef("stReactStarts", delegate { return LiveStats.ReactStarts.ToString("F0"); }, 1.9f, false),
                new CardDef("stReactDelay", delegate { return LiveStats.ReactDelay.ToString("F2") + "s"; }, 1.9f, false),
                new CardDef("stReactHolds", delegate { return LiveStats.ReactHolds.ToString("F0"); }, 1.9f, false),
            });

            UILabel hint = (UILabel)_panel.AddUIComponent(typeof(UILabel));
            hint.text = L.Get("statsHint");
            hint.textColor = Caption;
            hint.textScale = 0.76f;
            hint.autoSize = false;
            hint.size = new Vector2(contentW, HINT_H);
            hint.relativePosition = new Vector3(MARGIN, HEIGHT - HINT_H - 2f);
            Track(hint, "statsHint", null);
        }

        private static void BuildSection(float x, float y, float w, float h, string titleKey, List<CardDef> cards)
        {
            // Section heading.
            UILabel head = (UILabel)_panel.AddUIComponent(typeof(UILabel));
            head.text = L.Get(titleKey);
            head.textColor = SectionTitle;
            head.textScale = 0.92f;
            head.autoSize = false;
            head.size = new Vector2(w, 22f);
            head.relativePosition = new Vector3(x, y);
            Track(head, titleKey, null);

            float cardTop = y + 26f;
            float gapY = 4f;
            int rows = cards.Count <= 2 ? 1 : 2;
            float cardH = rows == 2 ? (h - 32f) * 0.5f : (h - 32f);
            float cardW = (w - 10f) * 0.5f;

            for (int i = 0; i < cards.Count; i++)
            {
                CardDef c = cards[i];
                float cx = x + (i % 2) * (cardW + 10f);
                float cy = cardTop + (i / 2) * (cardH + gapY);
                AddCard(cx, cy, cardW, cardH, c.key, c.value, c.scale, c.error);
            }
        }

        private static void AddCard(float x, float y, float w, float h, string key,
            Func<string> value, float valueScale, bool error)
        {
            UIPanel body = (UIPanel)_panel.AddUIComponent(typeof(UIPanel));
            body.backgroundSprite = GlassStyle.PanelSprite;
            body.color = GlassStyle.Inner;
            body.size = new Vector2(w, h);
            body.relativePosition = new Vector3(x, y);
            body.isInteractive = false;

            // v1.2.0: each small caption shows a short hover hint. Keys are
            // derived from the metric key ("stElapsed" -> "ttElapsed") and
            // are all defined in nine languages; L.TrimTip strips full stops.
            string tipKey = key.Length > 2 ? "tt" + key.Substring(2) : null;
            UILabel caption = (UILabel)body.AddUIComponent(typeof(UILabel));
            caption.text = L.Get(key);
            caption.textColor = Caption;
            caption.textScale = 0.78f;
            caption.autoSize = false;
            caption.size = new Vector2(w - 18f, 20f);
            caption.relativePosition = new Vector3(10f, 5f);
            if (!string.IsNullOrEmpty(tipKey))
            {
                string tip = L.Get(tipKey);
                // Get() returns the key itself when missing; only show a hint
                // for keys actually defined in the language table.
                if (tip != tipKey)
                {
                    caption.isInteractive = true;
                    caption.tooltip = tip;
                }
            }
            Track(caption, key, tipKey);

            UILabel num = (UILabel)body.AddUIComponent(typeof(UILabel));
            num.textColor = error ? NumberError : Number;
            num.textScale = valueScale;
            num.autoSize = false;
            num.size = new Vector2(w - 18f, h - 22f);
            num.relativePosition = new Vector3(10f, 21f);

            _valueUpdaters.Add(delegate
            {
                try { num.text = value(); }
                catch { }
            });
        }

        private static void RefreshValues()
        {
            try
            {
                for (int i = 0; i < _valueUpdaters.Count; i++)
                {
                    try { _valueUpdaters[i](); } catch { }
                }
            }
            catch { }
        }

        /// <summary>Read the game's free-camera flag without a hard dependency.</summary>
        private static System.Reflection.FieldInfo _freeCameraField;
        private static System.Reflection.PropertyInfo _cameraProp;
        private static bool IsFreeCamera()
        {
            try
            {
                // Prefer the public singleton property (as VehicleTuningPanel
                // does); fall back to the static backing field if unavailable.
                object cam = null;
                if (_cameraProp == null)
                    _cameraProp = typeof(ToolsModifierControl).GetProperty("cameraController");
                if (_cameraProp != null)
                    cam = _cameraProp.GetValue(null, null);
                if (cam == null)
                {
                    System.Reflection.FieldInfo cf = typeof(ToolsModifierControl).GetField("m_CameraController",
                        System.Reflection.BindingFlags.Static |
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                    if (cf != null) cam = cf.GetValue(null);
                }
                if (cam == null) return false;
                if (_freeCameraField == null)
                    _freeCameraField = cam.GetType().GetField("m_freeCamera",
                        System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                if (_freeCameraField == null) return false;
                return (bool)_freeCameraField.GetValue(cam);
            }
            catch { return false; }
        }

        /// <summary>Per-panel ticker: throttled value refresh, ESC close, front-most.</summary>
        public class StatsTicker : MonoBehaviour
        {
            public UIComponent target;
            public Action onEscape;
            private float _next;
            private bool _wasFreeCamera;

            private void Update()
            {
                try
                {
                    bool freeCam = IsFreeCamera();

                    // Leaving free camera: the game hid all UI, so bring our
                    // window back and keep counting (LiveStats never stopped).
                    if (_wasFreeCamera && !freeCam && _open && target != null)
                    {
                        target.isVisible = true;
                        target.zOrder = 900000;
                        target.BringToFront();
                        RefreshValues();
                    }
                    _wasFreeCamera = freeCam;

                    if (target == null) { UnityEngine.Object.Destroy(this); return; }
                    if (!target.isVisible) return;

                    // v1.2.0: never BringToFront() every frame. The game raises
                    // its tooltip above all UI while hovered, but a per-frame
                    // BringToFront() on this window pushed it straight back
                    // underneath the semi-transparent panel. Opening and
                    // leaving free-camera already bring the panel forward once,
                    // so hover hints now stay visibly on top.

                    if (Time.realtimeSinceStartup >= _next)
                    {
                        _next = Time.realtimeSinceStartup + REFRESH_INTERVAL;
                        RefreshValues();
                    }
                    // ESC leaves free camera too; do not close the stats
                    // window on that keypress.
                    if (!freeCam && Input.GetKeyDown(KeyCode.Escape) && onEscape != null) onEscape();
                }
                catch { }
            }
        }
    }
}
