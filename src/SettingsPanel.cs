using System;
using ColossalFramework.UI;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Floating in-game settings panel (F6 / Unified UI button).
    ///
    /// IMPORTANT (CS1 UI): raw AddUIComponent(typeof(UICheckBox/UIDropDown/UISlider))
    /// creates controls with NO atlas, sprites or colours — they render as
    /// unreadable text and the dropdown list is buried under later siblings.
    /// The game itself builds these controls from UITemplateManager templates,
    /// so we do exactly the same here. That fixes both readability and input.
    ///
    /// Layout uses explicit fixed row heights and generous gaps: template
    /// controls are taller than raw ones, so tight spacing caused overlaps.
    /// The stock dropdown template also carries a placeholder "Dropdown
    /// Template" label which we hide here.
    ///
    /// UI-only: never touches vehicle physics or rendering. Every handler is
    /// wrapped in try/catch, autoSize is disabled on labels/buttons to avoid
    /// the CS1 font-texture-rebuild recursion crash.
    /// </summary>
    public static class SettingsPanel
    {
        private const string PanelName = "RVMSettingsPanel";
        // v1.0.14: widened 470 -> 560 and margin 40 -> 52. On the user's
        // 1080p screen the previous 470-wide frame rendered ~270px wide and
        // 40px of left margin collapsed to ~23px, so text still looked
        // glued to the border. A wider frame plus a larger margin makes the
        // breathing gap obvious at that resolution.
        // v1.0.22: the v1.0.21 structural fix (scroll container moved right,
        // children laid out from x=0) means the left padding is now stable and
        // no longer needs the oversized 96 value that was compensating for the
        // old re-layout bug. 96 left a visible empty column on the left of the
        // panel, so shrink the frame 600 -> 520 and the inset 96 -> 40: a normal
        // ~22 screen-pixel gutter after the game's 1080p downscaling. Text stays
        // off the border; the dead zone is gone.
        private const float Width = 520f;
        // v1.0.13: the frame was 940 tall - taller than most screens' usable
        // area, so users had to scroll a giant window. Now 640 tall and the
        // full content is reached with the vertical scrollbar (as requested).
        private const float Height = 640f;
        private const float DragBarH = 40f;
        // v1.0.22: 96 -> 40 (see Width note). With the container-based padding
        // fix this is a genuine, stable gutter rather than a compensating value.
        private const float Margin = 40f;
        // Right-hand breathing room before the vertical scrollbar.
        private const float RightGap = 34f;
        private const float RowH = 32f;

        private static bool _dragging;
        private static bool _syncing;
        private static bool _subscribed;
        private static UIPanel _panel;

        private static UICheckBox _pathCheck;
        private static UICheckBox _yieldCheck;
        private static UICheckBox _headingCheck;
        private static UICheckBox _diagCheck;
        private static UICheckBox _positionExportCheck;
        private static UICheckBox _logMaintenanceCheck;
        private static UICheckBox _transparentCheck;
        private static UICheckBox _toolbarCheck;
        private static UISlider _factorSlider;
        private static UILabel _factorValue;
        private static UISlider _emergSlider;
        private static UILabel _emergValue;
        private static UICheckBox _reactionCheck;
        private static UISlider _reactionSlider;
        private static UILabel _reactionValue;
        private static UIDropDown _langDrop;
        private static UIDropDown _perfDrop;
        private static UIDropDown _headingDrop;
        private static UIDropDown _heavyDrop;
        private static UIDropDown _bumpDrop;
        private static UIDropDown _speedUnitDrop;
        private static UIScrollablePanel _scroll;
        private static UIScrollbar _scrollbar;
        private static UIPanel _statusDot;
        private static UILabel _statusLabel;

        // Every localised bit of text registers one refresher here at build
        // time. On a language switch we run them all, so NO label/title/button
        // is ever left showing the old language. This is the single source of
        // truth for text refresh inside the F6 panel.
        private static readonly System.Collections.Generic.List<System.Action>
            _textRefreshers = new System.Collections.Generic.List<System.Action>();

        private static void TrackLabel(UILabel label, string key)
        {
            if (label == null) return;
            _textRefreshers.Add(delegate { label.text = L.Get(key); });
        }

        private static void TrackButton(UIButton btn, string key, string tooltipKey)
        {
            if (btn == null) return;
            _textRefreshers.Add(delegate
            {
                btn.text = L.Get(key);
                if (!string.IsNullOrEmpty(tooltipKey)) btn.tooltip = L.Get(tooltipKey);
            });
        }

        /// <summary>True while the settings window is on screen.</summary>
        public static bool Visible { get { return _panel != null && _panel.isVisible; } }

        /// <summary>Show the panel (used by F6 / the content manager button).</summary>
        public static void Show()
        {
            try
            {
                UIView view = UIView.GetAView();
                if (view == null) return;
                // v1.0.18: ALWAYS start from a clean panel. v1.0.17 reused the
                // same UIScrollablePanel instance; UIScrollablePanel moves its
                // children incrementally in set_scrollPosition, so any small
                // mismatch between its cached scrollPosition and the bound
                // scrollbar value accumulated over repeated open/close cycles
                // and pushed the whole column down on every open. Rebuilding
                // makes the layout and both scroll positions restart at zero.
                Rebuild(view);
                _panel.isVisible = true;
                GlassStyle.FrontMost(_panel);
                UpdateStatus();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] settings panel show failed: " + e.Message);
            }
        }

        /// <summary>Hide the panel without toggling it back open.</summary>
        public static void Hide()
        {
            try
            {
                if (_panel != null) _panel.isVisible = false;
            }
            catch { }
        }

        /// <summary>Open the panel (or toggle it closed if already visible).</summary>
        public static void Toggle()
        {
            try
            {
                UIView view = UIView.GetAView();
                if (view == null) return;

                if (_panel != null && _panel.isVisible)
                {
                    Hide();
                    return;
                }

                // v1.0.18: rebuilding on every open (not only the first one)
                // removes the cumulative top blank the user saw after each
                // F6 close/open cycle.
                Rebuild(view);
                _panel.isVisible = true;
                GlassStyle.FrontMost(_panel);
                UpdateStatus();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] settings panel toggle failed: " + e.Message);
            }
        }

        /// <summary>
        /// v1.0.18: destroy the old window and create a brand-new one on every
        /// open. UIScrollablePanel's set_scrollPosition shifts children by an
        /// incremental delta; if its cached scrollPosition and the scrollbar
        /// value ever differ by a fraction, that offset survives Hide() and
        /// is applied again on the next open, so the column creeps downward
        /// and eventually the bottom cannot be reached. A fresh panel has no
        /// history, so the drift cannot accumulate.
        /// </summary>
        private static void Rebuild(UIView view)
        {
            try
            {
                if (_panel != null)
                {
                    UIPanel old = _panel;
                    _panel = null;
                    UnityEngine.Object.Destroy(old.gameObject);
                }
                _scroll = null;
                _scrollbar = null;
                _statusDot = null;
                _statusLabel = null;
                _pathCheck = null;
                _yieldCheck = null;
                _headingCheck = null;
                _diagCheck = null;
                _positionExportCheck = null;
                _transparentCheck = null;
                _toolbarCheck = null;
                _factorSlider = null;
                _factorValue = null;
                _emergSlider = null;
                _emergValue = null;
                _reactionCheck = null;
                _reactionSlider = null;
                _reactionValue = null;
                _langDrop = null;
                _headingDrop = null;
                _heavyDrop = null;
                _bumpDrop = null;
                _speedUnitDrop = null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] settings panel cleanup failed: " + e.Message);
            }
            Build(view);
        }

        private static void Build(UIView view)
        {
            _textRefreshers.Clear();

            _panel = (UIPanel)view.AddUIComponent(typeof(UIPanel));
            _panel.name = PanelName;
            GlassStyle.BodyPanel(_panel);
            _panel.size = new Vector2(Width, Height);
            _panel.relativePosition = new Vector3(
                (view.fixedWidth - Width) * 0.5f,
                (view.fixedHeight - Height) * 0.5f);
            _panel.isInteractive = true;
            GlassStyle.FrontMost(_panel);

            // --- Drag/title bar (glass) ---
            UIPanel bar = (UIPanel)_panel.AddUIComponent(typeof(UIPanel));
            bar.size = new Vector2(Width, DragBarH);
            bar.relativePosition = Vector3.zero;
            bar.isInteractive = true;
            GlassStyle.TitleBar(bar, Width);
            // The old bright-blue accent strip under the title has been
            // removed: it was too long and did not match the frame width.

            // v1.0.22 — mod icon at the true top-left of the title bar (same
            // mark as the UUI button), loaded from the assembly's embedded
            // resource and drawn with a native UITextureSprite. v1.0.21 used a
            // material-less atlas so nothing rendered; v1.0.22 fixes that and
            // pins the icon to x=10, ahead of the title text.
            try
            {
                Texture2D iconTex = UUIIntegration.GetIconTexture();
                if (iconTex == null)
                    Debug.LogWarning("[RVM] F6 title icon: texture is null");
                else
                    UIUtils.AddTextureSprite(bar, iconTex, "RVMTitleIcon",
                        new Vector2(26f, 26f), new Vector3(10f, 7f));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] F6 title icon failed: " + e.Message);
            }

            UILabel title = (UILabel)bar.AddUIComponent(typeof(UILabel));
            title.text = L.Get("panelTitle");
            title.textColor = new Color32(240, 240, 246, 255);
            title.textScale = 1.05f;
            title.autoSize = false;
            title.size = new Vector2(Width - 100f, DragBarH);
            // v1.0.22: sit just to the right of the title-bar icon (x=10+26).
            title.relativePosition = new Vector3(44f, 10f);
            TrackLabel(title, "panelTitle");

            UIButton close = (UIButton)bar.AddUIComponent(typeof(UIButton));
            close.text = "X";
            close.textColor = new Color32(235, 235, 240, 255);
            close.size = new Vector2(28f, 28f);
            close.relativePosition = new Vector3(Width - 34f, 6f);
            close.autoSize = false;
            close.eventClicked += delegate(UIComponent c, UIMouseEventParameter p)
            {
                try { Hide(); } catch { }
            };

            bar.eventMouseDown += delegate(UIComponent c, UIMouseEventParameter p)
            {
                if (p.buttons.IsFlagSet(UIMouseButton.Left))
                {
                    _dragging = true;
                    _panel.BringToFront();
                    p.Use();
                }
            };
            bar.eventMouseMove += delegate(UIComponent c, UIMouseEventParameter p)
            {
                if (!_dragging) return;
                // UI space Y points down while moveDelta is in screen space:
                // negate Y so the panel follows the cursor vertically.
                _panel.relativePosition += new Vector3(p.moveDelta.x, -p.moveDelta.y, 0f);
                p.Use();
            };
            bar.eventMouseUp += delegate(UIComponent c, UIMouseEventParameter p)
            {
                _dragging = false;
            };

            // --- Vertical scroll area ---
            // The frame itself stays at a fixed size; every setting below is
            // added to a UIScrollablePanel with a real vertical scrollbar, so
            // adding rows can never clip or overflow the frame. Formal name:
            // 垂直滚动条 (vertical scroll bar).
            _scroll = _panel.AddUIComponent<UIScrollablePanel>();
            _scroll.name = "RVMSettingsScroll";
            // v1.0.21 LEFT-PADDING FIX — the root cause the earlier Margin
            // increases could never cure: every content control used to be a
            // child of this scrollable panel with relativePosition.x = Margin,
            // but customScrollBounds + bound scrollbar make UIScrollablePanel
            // re-lay out its children horizontally to x=0 on refresh, so the
            // text always ended up glued to the frame no matter how big Margin
            // was. The reliable fix is to move the SCROLL CONTAINER itself right
            // by Margin and lay its children out from x=0 inside it. The left
            // gap is now a property of the container, not of re-settable child
            // coordinates.
            float contentW = Width - Margin - RightGap;
            _scroll.size = new Vector2(contentW + 8f, Height - DragBarH - 8f);
            _scroll.relativePosition = new Vector3(Margin - 8f, DragBarH + 4f);
            _scroll.clipChildren = true;
            _scroll.autoLayout = false;
            _scroll.isInteractive = true;
            _scroll.scrollWheelAmount = 40;
            _scroll.scrollWheelDirection = UIOrientation.Vertical;
            // v1.0.13 FIX: UIScrollablePanel.OnMouseWheel() returns early
            // unless builtinKeyNavigation is true (verified in ColossalManaged
            // IL). That is why the wheel only worked while hovering the bar
            // itself. Enabling it makes the wheel scroll anywhere in the panel.
            _scroll.builtinKeyNavigation = true;
            // v1.0.17 FIX — wheel / scrollbar out of sync & infinite scroll:
            // v1.0.14 set freeScroll=true, which DISABLES the built-in clamp
            // (set_scrollPosition only clamps when freeScroll=false). That let
            // the wheel scroll forever with no top/bottom stop, and — with no
            // verticalScrollbar bound — the wheel never wrote back to the
            // scrollbar so the thumb stayed put. Root causes verified in
            // ColossalManaged IL:
            //   * UIScrollablePanel.Initialize subscribes the scrollbar's
            //     eventValueChanged (VerticalScrollbarValueChanged), so a
            //     bound scrollbar drives scrollPosition.
            //   * set_scrollPosition -> UpdateScrollbars writes scrollPosition
            //     back to scrollbar.value (wheel/drag -> thumb).
            //   * set_scrollPosition clamps to [0, viewSize-(size-padding)]
            //     unless freeScroll — so with binding + clamp both sides share
            //     one range and stay identical.
            // We restore that native two-way binding here. customScrollBounds
            // makes CalculateViewSize return (max-min) of the bound scrollbar,
            // so the top gap cannot reappear as long as maxValue is set BEFORE
            // the binding (done at the end of Build).
            _scroll.freeScroll = false;
            _scroll.customScrollBounds = true;

            _scrollbar = _panel.AddUIComponent<UIScrollbar>();
            _scrollbar.name = "RVMSettingsScrollbar";
            _scrollbar.orientation = UIOrientation.Vertical;
            _scrollbar.pivot = UIPivotPoint.TopLeft;
            _scrollbar.size = new Vector2(16f, _scroll.height);
            _scrollbar.relativePosition = new Vector3(Width - 20f, DragBarH + 4f);
            _scrollbar.minValue = 0f;
            _scrollbar.value = 0f;
            _scrollbar.incrementAmount = 48f;
            _scrollbar.autoHide = false;
            _scrollbar.isInteractive = true;

            // v1.0.14 DRAG FIX: UIScrollbar.OnMouseDown/OnMouseMove only enter
            // the drag branch when the event source is thumbObject or
            // trackObject (verified in ColossalManaged IL). Both were
            // isInteractive=false, so every click fell through to the
            // non-interactive base handler and the thumb could never be
            // dragged. Make both interactive like the vanilla scrollbar.
            UISlicedSprite track = _scrollbar.AddUIComponent<UISlicedSprite>();
            track.atlas = UIUtils.GetAtlas("Ingame");
            track.spriteName = "ScrollbarTrack";
            track.relativePosition = Vector3.zero;
            track.size = new Vector2(16f, _scrollbar.height);
            track.isInteractive = true;
            _scrollbar.trackObject = track;

            UISlicedSprite thumb = track.AddUIComponent<UISlicedSprite>();
            thumb.atlas = UIUtils.GetAtlas("Ingame");
            thumb.spriteName = "ScrollbarThumb";
            thumb.relativePosition = Vector3.zero;
            thumb.size = new Vector2(16f, 40f);
            thumb.isInteractive = true;
            _scrollbar.thumbObject = thumb;

            // v1.0.17: NO manual eventValueChanged/eventScrollPositionChanged
            // handlers. UIScrollablePanel's native binding (set below, after
            // maxValue is known) already does both directions atomically.
            // Adding manual handlers would double-drive the content and was
            // part of the v1.0.14 desync.

            // v1.0.18: the old Width-2*Margin made the last 80px of the panel
            // empty while the left side touched the frame. End the content
            // just before the scrollbar instead.
            float innerW = Width - Margin - RightGap;
            float y = 14f;

            // --- Status indicator (solid green = enabled, red = disabled) ---
            // Dot centre is aligned to the text row centre exactly.
            // The label is top-aligned by default (UIVerticalAlignment.Top = 0)
            // and its glyph box is shorter than RowH, so a dot centred on the
            // full RowH looked too low. Middle-align the text first, then put
            // the dot at the same row centre — both now share one centre line.
            const float dotSize = 12f;
            _statusLabel = (UILabel)_scroll.AddUIComponent(typeof(UILabel));
            _statusLabel.autoSize = false;
            _statusLabel.size = new Vector2(innerW - 24f, RowH);
            _statusLabel.textColor = new Color32(220, 226, 234, 255);
            _statusLabel.textScale = 0.9f;
            _statusLabel.verticalAlignment = UIVerticalAlignment.Middle;
            // v1.0.21: children are laid out from x=0 INSIDE the pre-offset
            // scroll container (see _scroll above). Do NOT use Margin here.
            _statusLabel.relativePosition = new Vector3(20f, y);
            _statusLabel.zOrder = 2;

            _statusDot = (UIPanel)_scroll.AddUIComponent(typeof(UIPanel));
            _statusDot.backgroundSprite = "GenericPanel";
            _statusDot.size = new Vector2(dotSize, dotSize);
            _statusDot.relativePosition = new Vector3(0f, y + (RowH - dotSize) * 0.5f);
            _statusDot.isInteractive = false;
            _statusDot.zOrder = 2;
            y += RowH + 12f;

            // --- Language (label + vanilla dropdown template) ---
            AddLabel("langLabel", y, innerW);
            _langDrop = AddDrop(y + 30f, innerW,
                new string[] { L.Get("langAuto"), "中文", "English", "Español", "Français", "Deutsch", "Русский", "日本語", "Suomi", "繁體中文" },
                ModSettings.language, L.Get("ttLang"), delegate(int idx)
                {
                    if (_syncing) return;
                    L.SetLanguage(idx);
                    ModSettings.Save();
                    RefreshTexts();
                });
            y += 86f;

            // --- Performance preset (one-click profile) ---
            AddLabel("perfPresetLabel", y, innerW);
            _perfDrop = AddDrop(y + 30f, innerW,
                new string[] { L.Get("perfCustom"), L.Get("perfLow"), L.Get("perfMedium"), L.Get("perfHigh") },
                ModSettings.performancePreset, L.Get("ttPerfPreset"), delegate(int idx)
                {
                    if (_syncing) return;
                    ModSettings.ApplyPerformancePreset(idx);
                    PositionExporter.Refresh();
                    ModSettings.Save();
                    OnSettingsChanged();
                });
            y += 86f;

            // --- Speed unit (display only, km/h ↔ mph) ---
            AddLabel("speedUnitLabel", y, innerW);
            _speedUnitDrop = AddDrop(y + 30f, innerW,
                new string[] { L.Get("speedUnitLongKm"), L.Get("speedUnitLongMph") },
                ModSettings.speedUnit, L.Get("ttSpeedUnit"), delegate(int idx)
                {
                    if (_syncing) return;
                    ModSettings.speedUnit = idx;
                    ModSettings.Save();
                    VehicleTuningPanel.RefreshSpeedUnit();
                });
            y += 86f;

            // --- Main features (vanilla checkbox templates) ---
            _pathCheck = AddCheck(L.Get("pathCheck"), ModSettings.pathSmoothing, L.Get("ttPath"), y, innerW, delegate(bool v)
            {
                if (_syncing) return;
                ModSettings.pathSmoothing = v; ModSettings.Save();
            });
            y += 42f;

            _yieldCheck = AddCheck(L.Get("yieldCheck"), ModSettings.mergeYield, L.Get("ttYield"), y, innerW, delegate(bool v)
            {
                if (_syncing) return;
                ModSettings.mergeYield = v; ModSettings.Save();
            });
            y += 42f;

            _headingCheck = AddCheck(L.Get("headingCheck"), ModSettings.headingSmoothing, L.Get("ttHeading"), y, innerW, delegate(bool v)
            {
                if (_syncing) return;
                ModSettings.headingSmoothing = v; ModSettings.Save();
            });
            y += 48f;

            // --- Lane spread factor (vanilla slider template) ---
            UIPanel sliderRow = (UIPanel)_scroll.AttachUIComponent(
                UITemplateManager.GetAsGameObject("OptionsSliderTemplate"));
            sliderRow.autoLayout = false;
            sliderRow.autoSize = false;
            sliderRow.width = innerW;
            sliderRow.height = 74f;
            sliderRow.relativePosition = new Vector3(0f, y);
            sliderRow.isInteractive = true;

            // Fixed label height (NOT autoHeight): the vanilla template label
            // grows on font rebuild and collided with the slider below it.
            UILabel sliderLabel = sliderRow.Find<UILabel>("Label");
            if (sliderLabel != null)
            {
                sliderLabel.text = L.Get("factorLabel");
                sliderLabel.autoSize = false;
                sliderLabel.autoHeight = false;
                sliderLabel.wordWrap = false;
                sliderLabel.size = new Vector2(innerW - 64f, 26f);
                sliderLabel.textColor = new Color32(226, 226, 232, 255);
                sliderLabel.relativePosition = new Vector3(0f, 2f);
                TrackLabel(sliderLabel, "factorLabel");
            }
            _factorValue = (UILabel)sliderRow.AddUIComponent(typeof(UILabel));
            _factorValue.autoSize = false;
            _factorValue.size = new Vector2(50f, 26f);
            _factorValue.textColor = new Color32(170, 205, 255, 255);
            _factorValue.textScale = 0.92f;
            _factorValue.textAlignment = UIHorizontalAlignment.Right;
            _factorValue.relativePosition = new Vector3(innerW - 54f, 2f);

            _factorSlider = sliderRow.Find<UISlider>("Slider");
            if (_factorSlider != null)
            {
                _factorSlider.minValue = 1f;
                _factorSlider.maxValue = 6f;
                _factorSlider.stepSize = 1f;
                _factorSlider.value = ModSettings.laneSpreadFactor;
                // Leave room on the right so the thumb never spills past the
                // panel edge (template sliders have extra internal padding).
                _factorSlider.width = innerW - 16f;
                _factorSlider.tooltip = L.Get("ttFactor");
                _factorSlider.relativePosition = new Vector3(0f, 40f);
                _factorSlider.eventValueChanged += delegate(UIComponent c, float v)
                {
                    if (_syncing) return;
                    try
                    {
                        int r = Mathf.RoundToInt(v);
                        ModSettings.laneSpreadFactor = r;
                        _factorValue.text = "x" + r;
                        ModSettings.Save();
                    }
                    catch { }
                };
            }
            _factorValue.text = "x" + Mathf.RoundToInt(ModSettings.laneSpreadFactor);
            y += 88f;

            // --- Heading level (vanilla dropdown template) ---
            AddLabel("headingLevelLabel", y, innerW);
            _headingDrop = AddDrop(y + 30f, innerW,
                new string[] { L.Get("headingLow"), L.Get("headingMed"), L.Get("headingHigh") },
                ModSettings.headingLevel, L.Get("ttHeadingLevel"), delegate(int idx)
                {
                    if (_syncing) return;
                    ModSettings.headingLevel = idx;
                    ModSettings.ApplyHeadingLevel();
                    ModSettings.Save();
                });
            y += 86f;

            // --- Heavy / trailer merge profile (v1.0.12) ---
            AddLabel("heavyMergeLabel", y, innerW);
            _heavyDrop = AddDrop(y + 30f, innerW,
                new string[] { L.Get("heavyOff"), L.Get("heavyLow"), L.Get("heavyMed"), L.Get("heavyHigh") },
                ModSettings.heavyMergeLevel, L.Get("ttHeavyMerge"), delegate(int idx)
                {
                    if (_syncing) return;
                    ModSettings.heavyMergeLevel = idx;
                    ModSettings.Save();
                });
            y += 86f;

            // --- Emergency vehicle over-limit percentage (v1.0.14) ---
            UIPanel emergRow = (UIPanel)_scroll.AttachUIComponent(
                UITemplateManager.GetAsGameObject("OptionsSliderTemplate"));
            emergRow.autoLayout = false;
            emergRow.autoSize = false;
            emergRow.width = innerW;
            emergRow.height = 74f;
            emergRow.relativePosition = new Vector3(0f, y);
            emergRow.isInteractive = true;
            UILabel emergLabel = emergRow.Find<UILabel>("Label");
            if (emergLabel != null)
            {
                emergLabel.text = L.Get("emergencyPctLabel");
                emergLabel.autoSize = false;
                emergLabel.autoHeight = false;
                emergLabel.wordWrap = false;
                emergLabel.size = new Vector2(innerW - 64f, 26f);
                emergLabel.textColor = new Color32(226, 226, 232, 255);
                emergLabel.relativePosition = new Vector3(0f, 2f);
                TrackLabel(emergLabel, "emergencyPctLabel");
            }
            _emergValue = (UILabel)emergRow.AddUIComponent(typeof(UILabel));
            _emergValue.autoSize = false;
            _emergValue.size = new Vector2(60f, 26f);
            _emergValue.textColor = new Color32(170, 205, 255, 255);
            _emergValue.textScale = 0.92f;
            _emergValue.textAlignment = UIHorizontalAlignment.Right;
            _emergValue.relativePosition = new Vector3(innerW - 64f, 2f);
            _emergSlider = emergRow.Find<UISlider>("Slider");
            if (_emergSlider != null)
            {
                _emergSlider.minValue = 100f;
                _emergSlider.maxValue = 250f;
                _emergSlider.stepSize = 5f;
                _emergSlider.value = ModSettings.emergencyOverspeedPercent;
                _emergSlider.width = innerW - 16f;
                _emergSlider.tooltip = L.Get("ttEmergencyPct");
                _emergSlider.relativePosition = new Vector3(0f, 40f);
                _emergSlider.eventValueChanged += delegate(UIComponent c, float v)
                {
                    if (_syncing) return;
                    try
                    {
                        int pct = Mathf.RoundToInt(v / 5f) * 5;
                        ModSettings.emergencyOverspeedPercent = pct;
                        _emergValue.text = pct + "%";
                        ModSettings.Save();
                    }
                    catch { }
                };
            }
            _emergValue.text = ModSettings.emergencyOverspeedPercent + "%";
            y += 88f;

            // --- v1.0.19: per-driver random reaction time ---
            _reactionCheck = AddCheck(L.Get("reactionCheck"), ModSettings.driverReaction,
                L.Get("ttReaction"), y, innerW, delegate(bool v)
                {
                    if (_syncing) return;
                    ModSettings.driverReaction = v;
                    ModSettings.Save();
                });
            y += 42f;

            UIPanel reactRow = (UIPanel)_scroll.AttachUIComponent(
                UITemplateManager.GetAsGameObject("OptionsSliderTemplate"));
            reactRow.autoLayout = false;
            reactRow.autoSize = false;
            reactRow.width = innerW;
            reactRow.height = 74f;
            reactRow.relativePosition = new Vector3(0f, y);
            reactRow.isInteractive = true;
            UILabel reactLabel = reactRow.Find<UILabel>("Label");
            if (reactLabel != null)
            {
                reactLabel.text = L.Get("reactionLabel");
                reactLabel.autoSize = false;
                reactLabel.autoHeight = false;
                reactLabel.wordWrap = false;
                reactLabel.size = new Vector2(innerW - 64f, 26f);
                reactLabel.textColor = new Color32(226, 226, 232, 255);
                reactLabel.relativePosition = new Vector3(0f, 2f);
                TrackLabel(reactLabel, "reactionLabel");
            }
            _reactionValue = (UILabel)reactRow.AddUIComponent(typeof(UILabel));
            _reactionValue.autoSize = false;
            _reactionValue.size = new Vector2(60f, 26f);
            _reactionValue.textColor = new Color32(170, 205, 255, 255);
            _reactionValue.textScale = 0.92f;
            _reactionValue.textAlignment = UIHorizontalAlignment.Right;
            _reactionValue.relativePosition = new Vector3(innerW - 64f, 2f);
            _reactionSlider = reactRow.Find<UISlider>("Slider");
            if (_reactionSlider != null)
            {
                _reactionSlider.minValue = 0.4f;
                _reactionSlider.maxValue = 2.5f;
                _reactionSlider.stepSize = 0.1f;
                _reactionSlider.value = ModSettings.reactionMaxSeconds;
                _reactionSlider.width = innerW - 16f;
                _reactionSlider.tooltip = L.Get("ttReactionMax");
                _reactionSlider.relativePosition = new Vector3(0f, 40f);
                _reactionSlider.eventValueChanged += delegate(UIComponent c, float v)
                {
                    if (_syncing) return;
                    try
                    {
                        float sec = Mathf.Clamp(Mathf.Round(v * 10f) / 10f, 0.4f, 2.5f);
                        ModSettings.reactionMaxSeconds = sec;
                        _reactionValue.text = sec.ToString("F1") + "s";
                        ModSettings.Save();
                    }
                    catch { }
                };
            }
            _reactionValue.text = ModSettings.reactionMaxSeconds.ToString("F1") + "s";
            y += 88f;

            // --- Road rumble intensity ---
            AddLabel("bumpLabel", y, innerW);
            _bumpDrop = AddDrop(y + 30f, innerW,
                new string[] { L.Get("bumpOff"), L.Get("bumpWeak"), L.Get("bumpMedium"), L.Get("bumpStrong") },
                ModSettings.bumpLevel, L.Get("ttBump"), delegate(int idx)
                {
                    if (_syncing) return;
                    ModSettings.bumpLevel = idx;
                    ModSettings.Save();
                });
            y += 86f;

            // --- Panel transparency: semi-transparent vs fully opaque ---
            _transparentCheck = AddCheck(L.Get("transparencyCheck"), ModSettings.uiTransparent,
                L.Get("ttTransparency"), y, innerW, delegate(bool v)
                {
                    if (_syncing) return;
                    ModSettings.uiTransparent = v;
                    GlassStyle.SetTransparent(v);
                    ModSettings.Save();
                });
            y += 42f;

            // --- Native main-toolbar button on/off ---
            _toolbarCheck = AddCheck(L.Get("toolbarCheck"), ModSettings.showToolbarButton,
                L.Get("ttToolbar"), y, innerW, delegate(bool v)
                {
                    if (_syncing) return;
                    ModSettings.showToolbarButton = v;
                    MainToolbarButton.SetEnabled(v);
                    ModSettings.Save();
                });
            y += 48f;

            // --- Vehicle parameters (AVO replacement) ---
            UIButton tuningBtn = (UIButton)_scroll.AddUIComponent(typeof(UIButton));
            tuningBtn.text = L.Get("tuningBtn");
            tuningBtn.textColor = new Color32(235, 235, 240, 255);
            tuningBtn.size = new Vector2(innerW, 36f);
            tuningBtn.relativePosition = new Vector3(0f, y);
            tuningBtn.autoSize = false;
            tuningBtn.normalBgSprite = "ButtonMenu";
            tuningBtn.hoveredBgSprite = "ButtonMenuHovered";
            tuningBtn.pressedBgSprite = "ButtonMenuPressed";
            tuningBtn.tooltip = L.Get("ttTuning");
            TrackButton(tuningBtn, "tuningBtn", "ttTuning");
            tuningBtn.eventClicked += delegate(UIComponent c, UIMouseEventParameter p)
            {
                try { VehicleTuningPanel.Open(); } catch { }
            };
            y += 48f;

            // --- Live statistics panel ---
            UIButton statsBtn = (UIButton)_scroll.AddUIComponent(typeof(UIButton));
            statsBtn.text = L.Get("statsBtn");
            statsBtn.textColor = new Color32(235, 235, 240, 255);
            statsBtn.size = new Vector2(innerW, 36f);
            statsBtn.relativePosition = new Vector3(0f, y);
            statsBtn.autoSize = false;
            statsBtn.normalBgSprite = "ButtonMenu";
            statsBtn.hoveredBgSprite = "ButtonMenuHovered";
            statsBtn.pressedBgSprite = "ButtonMenuPressed";
            statsBtn.tooltip = L.Get("ttStats");
            TrackButton(statsBtn, "statsBtn", "ttStats");
            statsBtn.eventClicked += delegate(UIComponent c, UIMouseEventParameter p)
            {
                try { StatsPanel.Toggle(); } catch { }
            };
            y += 48f;

            // --- One-click diagnostic bundle to Desktop (v1.2.0) ---
            // Packs every enabled log + both config files + vehicle params
            // into a single language-named Desktop folder. Replaces the old
            // "export vehicle parameters" button (now folded into the bundle).
            UIButton bundleBtn = (UIButton)_scroll.AddUIComponent(typeof(UIButton));
            bundleBtn.text = L.Get("exportBundleBtn");
            bundleBtn.textColor = new Color32(235, 235, 240, 255);
            bundleBtn.size = new Vector2(innerW, 36f);
            bundleBtn.relativePosition = new Vector3(0f, y);
            bundleBtn.autoSize = false;
            bundleBtn.normalBgSprite = "ButtonMenu";
            bundleBtn.hoveredBgSprite = "ButtonMenuHovered";
            bundleBtn.pressedBgSprite = "ButtonMenuPressed";
            bundleBtn.tooltip = L.Get("ttExportBundle");
            TrackButton(bundleBtn, "exportBundleBtn", "ttExportBundle");
            bundleBtn.eventClicked += delegate(UIComponent c, UIMouseEventParameter p)
            {
                // Ask first; only export on Confirm. The bundle is small and
                // written on a background thread, and no Explorer window pops.
                try
                {
                    ConfirmPanel.ShowModal(L.Get("exportBundleTitle"), L.Get("exportBundleMsg"),
                        delegate(UIComponent comp, int ret)
                        {
                            if (ret == 1)
                            {
                                try { DiagnosticBundle.Export(); } catch { }
                            }
                        });
                }
                catch { }
            };
            y += 48f;

            // v1.0.16: presets are now applied AUTOMATICALLY on load (see
            // VehicleTuningManager.Load / PresetGeneration). The manual
            // "apply presets to all" button was removed at the user's request.

            // --- Diagnostic logging ---
            _diagCheck = AddCheck(L.Get("diagCheck"), ModSettings.detailedLogging, L.Get("ttDiag"), y, innerW, delegate(bool v)
            {
                if (_syncing) return;
                ModSettings.detailedLogging = v; ModSettings.Save();
            });
            y += 48f;

            // --- Debug: vehicle position CSV (default OFF, performance warning) ---
            _positionExportCheck = AddCheck(L.Get("positionExportCheck"), ModSettings.positionExport,
                L.Get("ttPositionExport"), y, innerW, delegate(bool v)
            {
                if (_syncing) return;
                ModSettings.positionExport = v;
                PositionExporter.Refresh();
                ModSettings.Save();
            });
            y += 48f;

            // --- Debug: periodic log maintenance (default ON) ---
            // ON = old debug files are auto-deleted and rotated within fixed
            // slots. OFF = nothing is ever deleted or rotated; logs keep
            // accumulating, for long-run testing. Turning it back ON trims
            // immediately so the switch takes effect without a restart.
            _logMaintenanceCheck = AddCheck(L.Get("logMaintenanceCheck"), ModSettings.logMaintenance,
                L.Get("ttLogMaintenance"), y, innerW, delegate(bool v)
            {
                if (_syncing) return;
                ModSettings.logMaintenance = v;
                if (v) LogRetention.Cleanup();
                ModSettings.Save();
            });
            y += 48f;

            // --- Debug: delete every vehicle currently spawned/parked ---
            // Moved here from the per-vehicle tuning panel: it is a big, global
            // debug action, not a per-vehicle parameter. "Delete this type"
            // stays in the tuning panel.
            UIButton removeAll = (UIButton)_scroll.AddUIComponent(typeof(UIButton));
            removeAll.text = L.Get("tuningRemoveAll");
            removeAll.textColor = new Color32(235, 235, 240, 255);
            removeAll.size = new Vector2(innerW, 34f);
            removeAll.relativePosition = new Vector3(0f, y);
            removeAll.autoSize = false;
            removeAll.normalBgSprite = "ButtonMenu";
            removeAll.hoveredBgSprite = "ButtonMenuHovered";
            removeAll.pressedBgSprite = "ButtonMenuPressed";
            removeAll.tooltip = L.Get("ttTuningRemoveAll");
            TrackButton(removeAll, "tuningRemoveAll", "ttTuningRemoveAll");
            removeAll.eventClicked += delegate(UIComponent c, UIMouseEventParameter p)
            {
                try
                {
                    ConfirmPanel.ShowModal(L.Get("tuningRemoveAll"), L.Get("ttTuningRemoveAll"),
                        delegate(UIComponent comp, int ret)
                        {
                            if (ret == 1) VehicleTuningManager.ClearAllVehicles();
                        });
                }
                catch { }
            };
            y += 46f;

            // --- Reset button ---
            UIButton reset = (UIButton)_scroll.AddUIComponent(typeof(UIButton));
            reset.text = L.Get("resetBtn");
            reset.textColor = new Color32(235, 235, 240, 255);
            reset.size = new Vector2(innerW, 34f);
            reset.relativePosition = new Vector3(0f, y);
            reset.autoSize = false;
            reset.normalBgSprite = "ButtonMenu";
            reset.hoveredBgSprite = "ButtonMenuHovered";
            reset.pressedBgSprite = "ButtonMenuPressed";
            TrackButton(reset, "resetBtn", null);
            reset.eventClicked += delegate(UIComponent c, UIMouseEventParameter p)
            {
                try
                {
                    ModSettings.pathSmoothing = true;
                    ModSettings.mergeYield = true;
                    ModSettings.headingSmoothing = true;
                    ModSettings.laneSpreadFactor = 3f;
                    ModSettings.headingLevel = 1;
                    ModSettings.ApplyHeadingLevel();
                    ModSettings.heavyMergeLevel = 2;
                    ModSettings.emergencyOverspeedPercent = 125;
                    ModSettings.bumpLevel = 1;
                    ModSettings.driverReaction = true;
                    ModSettings.reactionMaxSeconds = 1.2f;
                    ModSettings.speedUnit = 0;
                    ModSettings.detailedLogging = false;
                    ModSettings.positionExport = false;
                    ModSettings.performancePreset = 2; // reset matches the medium preset
                    PositionExporter.Refresh();
                    VehicleTuningPanel.RefreshSpeedUnit();
                    ModSettings.Save();
                    RefreshTexts();
                    SyncControls();
                }
                catch { }
            };
            y += 42f;

            // --- Re-open update notes button ---
            UIButton notes = (UIButton)_scroll.AddUIComponent(typeof(UIButton));
            notes.text = L.Get("viewNotes");
            notes.textColor = new Color32(235, 235, 240, 255);
            notes.size = new Vector2(innerW, 34f);
            notes.relativePosition = new Vector3(0f, y);
            notes.autoSize = false;
            notes.normalBgSprite = "ButtonMenu";
            notes.hoveredBgSprite = "ButtonMenuHovered";
            notes.pressedBgSprite = "ButtonMenuPressed";
            TrackButton(notes, "viewNotes", null);
            notes.eventClicked += delegate(UIComponent c, UIMouseEventParameter p)
            {
                try { ChangelogPopup.Show(); } catch { }
            };
            y += 40f;

            // --- F6 hint ---
            UILabel hint = (UILabel)_scroll.AddUIComponent(typeof(UILabel));
            hint.text = L.Get("closeHint");
            hint.textColor = new Color32(150, 160, 175, 255);
            hint.textScale = 0.82f;
            hint.autoSize = false;
            hint.width = innerW;
            hint.height = 22f;
            hint.relativePosition = new Vector3(0f, y);
            TrackLabel(hint, "closeHint");

            // v1.0.17: set the RANGE first, then bind. set_verticalScrollbar
            // calls UpdateScrollbars(), which reads CalculateViewSize() =
            // (maxValue-minValue) = y+28 here (customScrollBounds=true), then
            // writes scrollSize = panel height and value = scrollPosition.y.
            // From this point the panel clamp [0, viewSize-(size-padding)] and
            // the scrollbar clamp [0, maxValue-scrollSize] are the SAME range:
            // the wheel, the dragged thumb and track clicks all stay in sync
            // and cannot scroll past either end. Binding only AFTER maxValue
            // is known is what prevents the v1.0.13 top-gap (an early bind
            // computed the range while maxValue was still 0).
            _scrollbar.minValue = 0f;
            _scrollbar.maxValue = y + 28f;
            _scrollbar.value = 0f;
            _scroll.scrollPosition = Vector2.zero;
            _scroll.verticalScrollbar = _scrollbar;   // native two-way binding
            _scroll.scrollPosition = Vector2.zero;    // start at the very top
            Debug.Log("[RVM] F6 content height=" + (y + 28f) +
                      " view=" + _scroll.height + " scrollSize=" +
                      _scrollbar.scrollSize + " scrollbar.max=" +
                      _scrollbar.maxValue);

            if (!_subscribed)
            {
                ModSettings.Changed += OnSettingsChanged;
                L.LanguageChanged += OnSettingsChanged;
                _subscribed = true;
            }

            UpdateStatus();
            Debug.Log("[RVM] settings panel built (vanilla templates, clean layout).");
        }

        private static void AddLabel(string key, float y, float w)
        {
            UILabel l = (UILabel)_scroll.AddUIComponent(typeof(UILabel));
            l.text = L.Get(key);
            l.textColor = new Color32(226, 226, 234, 255);
            l.textScale = 0.92f;
            l.autoSize = false;
            l.size = new Vector2(w, RowH);
            l.relativePosition = new Vector3(0f, y);
            TrackLabel(l, key);
        }

        /// <summary>Checkbox built from the game's own template (readable + clickable).</summary>
        private static UICheckBox AddCheck(string text, bool value, string tooltip, float y, float w, Action<bool> onChanged)
        {
            UICheckBox c = (UICheckBox)_scroll.AttachUIComponent(
                UITemplateManager.GetAsGameObject("OptionsCheckBoxTemplate"));
            c.text = text;
            c.isChecked = value;
            c.tooltip = tooltip;
            c.autoSize = false;
            c.width = w;
            c.height = RowH + 4f;
            c.relativePosition = new Vector3(0f, y);
            c.isInteractive = true;
            c.eventCheckChanged += delegate(UIComponent comp, bool v)
            {
                try { onChanged(v); } catch { }
            };
            return c;
        }

        /// <summary>
        /// Dropdown built from the game's own template; high z keeps its list on top.
        /// The template ships with a placeholder label ("Dropdown Template") — hide
        /// it, otherwise it renders as two stray lines in our panel.
        /// </summary>
        private static UIDropDown AddDrop(float y, float w, string[] options, int selected, string tooltip, Action<int> onChanged)
        {
            UIPanel row = (UIPanel)_scroll.AttachUIComponent(
                UITemplateManager.GetAsGameObject("OptionsDropdownTemplate"));
            row.autoLayout = false;
            row.autoSize = false;
            row.width = w;
            row.height = 42f;
            row.relativePosition = new Vector3(0f, y);
            row.isInteractive = true;

            // Remove the stock placeholder caption.
            System.Collections.Generic.IList<UIComponent> children = row.components;
            for (int i = 0; i < children.Count; i++)
            {
                UILabel lab = children[i] as UILabel;
                if (lab != null)
                {
                    lab.text = string.Empty;
                    lab.isVisible = false;
                }
            }

            UIDropDown d = row.Find<UIDropDown>("Dropdown");
            if (d == null) return null;
            d.items = options;
            d.selectedIndex = selected;
            d.tooltip = tooltip;
            d.autoSize = false;
            d.width = w;
            d.height = 38f;
            d.listWidth = Mathf.RoundToInt(w);
            d.listHeight = Mathf.Min(240, options.Length * 24 + 8);
            d.itemHeight = 24;
            d.relativePosition = new Vector3(0f, 2f);
            d.zOrder = 20; // render the opened list above the checkboxes below
            d.eventMouseDown += delegate(UIComponent comp, UIMouseEventParameter p)
            {
                try { d.BringToFront(); } catch { }
            };
            d.eventSelectedIndexChanged += delegate(UIComponent comp, int idx)
            {
                try { onChanged(idx); } catch { }
            };
            return d;
        }

        /// <summary>
        /// If the player hand-tunes any switch that a preset controls, the
        /// active preset no longer describes the current settings — fall back
        /// to "custom" (0) so the dropdown never lies.
        /// </summary>
        private static void RefreshPresetSelection()
        {
            int p = ModSettings.performancePreset;
            if (p == 0 || _perfDrop == null) return;
            // Low: only smooth lane changes on, everything else off.
            bool low = ModSettings.pathSmoothing && !ModSettings.mergeYield &&
                       !ModSettings.headingSmoothing && !ModSettings.driverReaction &&
                       ModSettings.bumpLevel == 0 && ModSettings.headingLevel == 0 &&
                       ModSettings.heavyMergeLevel == 0;
            // Medium: all features on at recommended values.
            bool med = ModSettings.pathSmoothing && ModSettings.mergeYield &&
                       ModSettings.headingSmoothing && ModSettings.driverReaction &&
                       ModSettings.bumpLevel == 1 && ModSettings.headingLevel == 1 &&
                       ModSettings.heavyMergeLevel == 2;
            // High: all features on, every selectable value at maximum.
            bool high = ModSettings.pathSmoothing && ModSettings.mergeYield &&
                       ModSettings.headingSmoothing && ModSettings.driverReaction &&
                       ModSettings.bumpLevel == 3 && ModSettings.headingLevel == 2 &&
                       ModSettings.heavyMergeLevel == 3;
            bool stillMatches = (p == 1 && low) || (p == 2 && med) || (p == 3 && high);
            if (!stillMatches)
            {
                ModSettings.performancePreset = 0;
                _perfDrop.selectedIndex = 0;
            }
        }

        private static void OnSettingsChanged()
        {
            try
            {
                if (_syncing) return;
                _syncing = true;
                RefreshPresetSelection();
                RefreshTexts();
                SyncControls();
                UpdateStatus();
                _syncing = false;
            }
            catch (Exception e)
            {
                _syncing = false;
                Debug.LogWarning("[RVM] settings panel sync failed: " + e.Message);
            }
        }

        private static void UpdateStatus()
        {
            try
            {
                if (_statusDot == null || _statusLabel == null) return;
                bool active = ModSettings.ModActive;
                // Solid, vivid colours only — no glow/gradients.
                _statusDot.color = active
                    ? new Color32(30, 230, 60, 255)
                    : new Color32(240, 45, 45, 255);
                _statusLabel.text = (active ? L.Get("statusOn") : L.Get("statusOff")) +
                                    "  ·  " + L.Get("statusHint");
            }
            catch { }
        }

        private static void RefreshTexts()
        {
            try
            {
                if (_statusLabel != null) UpdateStatus();
                if (_langDrop != null)
                {
                    int sel = _langDrop.selectedIndex;
                    string[] items = _langDrop.items;
                    if (items != null && items.Length > 0)
                    {
                        items[0] = L.Get("langAuto");
                        _langDrop.items = items;
                        _langDrop.selectedIndex = sel;
                    }
                    _langDrop.tooltip = L.Get("ttLang");
                }
                if (_perfDrop != null)
                {
                    int sel = _perfDrop.selectedIndex;
                    _perfDrop.items = new string[]
                    {
                        L.Get("perfCustom"), L.Get("perfLow"), L.Get("perfMedium"), L.Get("perfHigh")
                    };
                    _perfDrop.selectedIndex = sel;
                    _perfDrop.tooltip = L.Get("ttPerfPreset");
                }
                if (_speedUnitDrop != null)
                {
                    int sel = _speedUnitDrop.selectedIndex;
                    _speedUnitDrop.items = new string[] { L.Get("speedUnitLongKm"), L.Get("speedUnitLongMph") };
                    _speedUnitDrop.selectedIndex = sel;
                    _speedUnitDrop.tooltip = L.Get("ttSpeedUnit");
                }
                if (_pathCheck != null) { _pathCheck.text = L.Get("pathCheck"); _pathCheck.tooltip = L.Get("ttPath"); }
                if (_yieldCheck != null) { _yieldCheck.text = L.Get("yieldCheck"); _yieldCheck.tooltip = L.Get("ttYield"); }
                if (_headingCheck != null) { _headingCheck.text = L.Get("headingCheck"); _headingCheck.tooltip = L.Get("ttHeading"); }
                if (_diagCheck != null) { _diagCheck.text = L.Get("diagCheck"); _diagCheck.tooltip = L.Get("ttDiag"); }
                if (_positionExportCheck != null)
                {
                    _positionExportCheck.text = L.Get("positionExportCheck");
                    _positionExportCheck.tooltip = L.Get("ttPositionExport");
                }
                if (_logMaintenanceCheck != null)
                {
                    _logMaintenanceCheck.text = L.Get("logMaintenanceCheck");
                    _logMaintenanceCheck.tooltip = L.Get("ttLogMaintenance");
                }
                if (_transparentCheck != null) { _transparentCheck.text = L.Get("transparencyCheck"); _transparentCheck.tooltip = L.Get("ttTransparency"); }
                if (_toolbarCheck != null) { _toolbarCheck.text = L.Get("toolbarCheck"); _toolbarCheck.tooltip = L.Get("ttToolbar"); }
                if (_factorSlider != null) _factorSlider.tooltip = L.Get("ttFactor");
                if (_emergSlider != null)
                {
                    _emergSlider.tooltip = L.Get("ttEmergencyPct");
                    if (_emergValue != null) _emergValue.text = ModSettings.emergencyOverspeedPercent + "%";
                }
                if (_reactionCheck != null)
                {
                    _reactionCheck.text = L.Get("reactionCheck");
                    _reactionCheck.tooltip = L.Get("ttReaction");
                }
                if (_reactionSlider != null)
                {
                    _reactionSlider.tooltip = L.Get("ttReactionMax");
                    if (_reactionValue != null)
                        _reactionValue.text = ModSettings.reactionMaxSeconds.ToString("F1") + "s";
                }
                if (_headingDrop != null)
                {
                    int sel = _headingDrop.selectedIndex;
                    _headingDrop.items = new string[] { L.Get("headingLow"), L.Get("headingMed"), L.Get("headingHigh") };
                    _headingDrop.selectedIndex = sel;
                    _headingDrop.tooltip = L.Get("ttHeadingLevel");
                }
                if (_heavyDrop != null)
                {
                    int sel = _heavyDrop.selectedIndex;
                    _heavyDrop.items = new string[]
                    {
                        L.Get("heavyOff"), L.Get("heavyLow"), L.Get("heavyMed"), L.Get("heavyHigh")
                    };
                    _heavyDrop.selectedIndex = sel;
                    _heavyDrop.tooltip = L.Get("ttHeavyMerge");
                }
                if (_bumpDrop != null)
                {
                    int sel = _bumpDrop.selectedIndex;
                    _bumpDrop.items = new string[]
                    {
                        L.Get("bumpOff"), L.Get("bumpWeak"), L.Get("bumpMedium"), L.Get("bumpStrong")
                    };
                    _bumpDrop.selectedIndex = sel;
                    _bumpDrop.tooltip = L.Get("ttBump");
                }

                // Run every registered text binding: titles, section labels,
                // buttons and hints are all refreshed here on language change.
                for (int i = 0; i < _textRefreshers.Count; i++)
                {
                    try { _textRefreshers[i](); } catch { }
                }
            }
            catch { }
        }

        /// <summary>Re-sync every control from ModSettings (two-way consistency).</summary>
        private static void SyncControls()
        {
            try
            {
                if (_pathCheck != null) _pathCheck.isChecked = ModSettings.pathSmoothing;
                if (_yieldCheck != null) _yieldCheck.isChecked = ModSettings.mergeYield;
                if (_headingCheck != null) _headingCheck.isChecked = ModSettings.headingSmoothing;
                if (_diagCheck != null) _diagCheck.isChecked = ModSettings.detailedLogging;
                if (_positionExportCheck != null) _positionExportCheck.isChecked = ModSettings.positionExport;
                if (_logMaintenanceCheck != null) _logMaintenanceCheck.isChecked = ModSettings.logMaintenance;
                if (_transparentCheck != null) _transparentCheck.isChecked = ModSettings.uiTransparent;
                if (_toolbarCheck != null) _toolbarCheck.isChecked = ModSettings.showToolbarButton;
                if (_factorSlider != null)
                {
                    _factorSlider.value = ModSettings.laneSpreadFactor;
                    if (_factorValue != null) _factorValue.text = "x" + Mathf.RoundToInt(ModSettings.laneSpreadFactor);
                }
                if (_headingDrop != null) _headingDrop.selectedIndex = ModSettings.headingLevel;
                if (_heavyDrop != null) _heavyDrop.selectedIndex = ModSettings.heavyMergeLevel;
                if (_emergSlider != null)
                {
                    _emergSlider.value = ModSettings.emergencyOverspeedPercent;
                    if (_emergValue != null) _emergValue.text = ModSettings.emergencyOverspeedPercent + "%";
                }
                if (_reactionCheck != null) _reactionCheck.isChecked = ModSettings.driverReaction;
                if (_reactionSlider != null)
                {
                    _reactionSlider.value = ModSettings.reactionMaxSeconds;
                    if (_reactionValue != null)
                        _reactionValue.text = ModSettings.reactionMaxSeconds.ToString("F1") + "s";
                }
                if (_bumpDrop != null) _bumpDrop.selectedIndex = ModSettings.bumpLevel;
                if (_perfDrop != null) _perfDrop.selectedIndex = ModSettings.performancePreset;
                if (_speedUnitDrop != null) _speedUnitDrop.selectedIndex = ModSettings.speedUnit;
                if (_langDrop != null) _langDrop.selectedIndex = ModSettings.language;
            }
            catch { }
        }
    }
}
