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
    /// Entry point for the vehicle parameter window.
    ///
    /// The window itself (TuningMainPanel) is a direct port of Advanced Vehicle
    /// Options' UIMainPanel: same size (860x710), same title bar, same
    /// category drop-down + search + virtualised UIFastList on the left, same
    /// 3D preview + option panel on the right.
    ///
    /// The main-toolbar button is deliberately NOT an AVO AddTab tool: it is a
    /// plain click button like RICO / Transport Tool, which never touches the
    /// game's global tool index and therefore cannot activate another mod's
    /// tool (RICO, Find It, district tools). UUI registers its own button too.
    /// </summary>
    public static class VehicleTuningPanel
    {
        private static TuningMainPanel _panel;

        public static bool IsOpen { get { return _panel != null && _panel.isVisible; } }

        public static TuningMainPanel EnsurePanel()
        {
            try
            {
                if (_panel != null) return _panel;
                UIView view = UIView.GetAView();
                if (view == null) return null;
                _panel = view.AddUIComponent(typeof(TuningMainPanel)) as TuningMainPanel;
                if (_panel != null) _panel.EnsureBuilt();
                return _panel;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] vehicle tuning panel create failed: " + e.Message);
                return null;
            }
        }

        public static void Open()
        {
            TuningMainPanel p = EnsurePanel();
            if (p != null) p.ShowPanel();
        }

        public static void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public static void Close()
        {
            if (_panel != null) _panel.ClosePanel();
        }

        /// <summary>Re-render the speed field after km/h ↔ mph is switched.</summary>
        public static void RefreshSpeedUnit()
        {
            try { if (_panel != null) _panel.RefreshSpeedUnit(); }
            catch (Exception e) { Debug.LogWarning("[RVM] speed unit refresh failed: " + e.Message); }
        }

        /// <summary>Show / remove the main-toolbar tab (F6 preference).</summary>
        public static void SetToolbarVisible(bool show)
        {
            try
            {
                if (!show)
                {
                    if (_panel != null) _panel.RemoveToolbarTab();
                    return;
                }
                TuningMainPanel p = EnsurePanel();
                if (p != null) p.EnsureToolbarTab();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] toolbar tab toggle failed: " + e.Message);
            }
        }

        public static void OnLevelLoaded()
        {
            VehicleTuningManager.Load();
            VehicleTuningManager.Refresh();
            if (ModSettings.showToolbarButton)
            {
                TuningMainPanel p = EnsurePanel();
                if (p != null) { p.EnsureBuilt(); p.EnsureToolbarTab(); }
            }
            if (_panel != null) _panel.RefreshList();
        }

        public static void OnLevelUnloading()
        {
            VehicleTuningManager.SaveIfDirty();
        }
    }

    /// <summary>
    /// The vehicle window. Layout and behaviour are copied from AVO's
    /// UIMainPanel (SetupControls / PopulateList / OnSelectedItemChanged).
    /// </summary>
    public class TuningMainPanel : UIPanel
    {
        private const string PanelName = "RVMVehicleTuningPanel";
        private const string ButtonName = "RVMTuningToolbarButton";
        private const string IconResourceName = "SmoothTurn.Resources.uui_icon_40.png";

        private const int WIDTHLEFT = 470;
        private const int WIDTHRIGHT = 390;
        private const int HEIGHT = 710;
        private const float TITLE_H = 40f;
        private const float LIST_TOP = TITLE_H + 35f;

        private bool _built;
        private bool _suppress;

        private UILabel _titleLabel;
        private UIButton _closeButton;
        private UIDragHandle _drag;

        private UILabel _categoryLabel;
        private UIDropDown _category;
        private UILabel _searchLabel;
        private UITextField _search;
        private UIFastList _list;
        private UILabel _emptyHint;
        private UILabel _listHint;
        private UILabel _autoSaveLabel;
        // 0 = default "changes save automatically", 1 = unsaved (red),
        // 2 = saved (green). Kept here so a language switch re-renders the
        // correct state instead of resetting the text.
        private int _saveState;
        // Idle timer for the visual save note. Any edit flips it red and
        // restarts this countdown; after 5 quiet seconds it flips green.
        // Purely cosmetic — no file is written by this timer; the real save
        // happens once in ClosePanel().
        private float _saveIdleAt;
        private bool _saveTimerActive;
        private const float SAVE_IDLE_SECONDS = 5f;
        // Last integer second shown in the countdown, so Update() only
        // rewrites the label text when the number actually changes.
        private int _saveCountdownShown = -1;
        private bool _searchFocused;

        private UIButton _import;
        private UIButton _export;
        private UIButton _resetAll;

        private UIPanel _previewBox;
        private UITextureSprite _preview;
        private VehiclePreviewRenderer _previewRenderer;
        // AVO-style "locate vehicle" button on the preview's top-right corner.
        // Follow is now triggered by the "Follow this vehicle" button above
        // Restore in TuningOptionPanel (the preview-corner icon never showed
        // reliably). The id just avoids immediately re-picking the same car.
        private ushort _followedVehicleId;
        private CameraController _cameraController;
        private uint _seekStart;

        private TuningOptionPanel _optionPanel;
        private UIButton _toolbarButton;

        private VehicleOption _current;
        private Color _previewColor;

        private readonly List<string> _catNames = new List<string>();
        private readonly List<VCategory> _catValues = new List<VCategory>();
        private readonly List<LabelRef> _labelRefs = new List<LabelRef>();
        private readonly List<ButtonRef> _buttonRefs = new List<ButtonRef>();
        // Components whose tooltip text must follow a language switch.
        private readonly List<KeyValuePair<UIComponent, string>> _tooltipRefs =
            new List<KeyValuePair<UIComponent, string>>();
        private bool _langHooked;

        private class LabelRef
        {
            public UILabel label;
            public string key;
        }

        private class ButtonRef
        {
            public UIButton button;
            public string key;
            public string tooltipKey;
        }

        // ------------------------------------------------------------------
        // Life cycle
        // ------------------------------------------------------------------

        public override void Start()
        {
            base.Start();
            EnsureBuilt();
        }

        public override void OnDestroy()
        {
            try
            {
                if (_langHooked) { L.LanguageChanged -= OnLanguageChanged; _langHooked = false; }
                if (_toolbarButton != null) UnityEngine.Object.Destroy(_toolbarButton.gameObject);
                if (_previewRenderer != null) UnityEngine.Object.Destroy(_previewRenderer);
                VehicleTuningManager.SaveIfDirty();
            }
            catch { }
            base.OnDestroy();
        }

        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            try
            {
                Build();
            }
            catch (Exception e)
            {
                Debug.LogError("[RVM] vehicle panel build failed: " + e);
            }
        }

        private void Build()
        {
            UIView view = GetUIView();
            if (view == null) view = UIView.GetAView();

            name = PanelName;
            // Register with the shared glass style so the F6 "semi-transparent
            // panels" toggle affects this window too. Applied before the rest
            // of the layout is built; only colours/sprite change, never layout.
            GlassStyle.BodyPanel(this);
            isVisible = false;
            canFocus = true;
            isInteractive = true;
            width = WIDTHLEFT + WIDTHRIGHT;
            height = HEIGHT;
            relativePosition = new Vector3(
                Mathf.Floor((view.fixedWidth - width) * 0.5f),
                Mathf.Floor((view.fixedHeight - height) * 0.5f));

            VehicleTuningManager.Load();

            SetupTitleBar();
            SetupList();
            SetupPreview();
            SetupOptionPanel();
            SetupBottomButtons();

            if (!_langHooked)
            {
                L.LanguageChanged -= OnLanguageChanged;
                L.LanguageChanged += OnLanguageChanged;
                _langHooked = true;
            }

            EnsureToolbarTab();
            PopulateList();
            Debug.Log("[RVM] vehicle panel built (AVO layout): " + width + "x" + height);
        }

        // ------------------------------------------------------------------
        // Title bar  (AVO UITitleBar: icon + title + close + drag handle)
        // ------------------------------------------------------------------

        private void SetupTitleBar()
        {
            UIPanel bar = AddUIComponent<UIPanel>();
            bar.name = "RVMTitleBar";
            bar.size = new Vector2(width, TITLE_H);
            bar.relativePosition = Vector3.zero;
            bar.isInteractive = true;
            // Same glass bar as the settings window; follows the transparency
            // toggle through GlassStyle.SetTransparent().
            GlassStyle.TitleBar(bar, width);

            // Our own white icon (same embedded PNG as the toolbar / UUI),
            // instead of AVO's original InfoIconTrafficCongestion sprite.
            try
            {
                Texture2D iconTex = LoadIcon();
                if (iconTex != null)
                {
                    UITextureSprite icon = bar.AddUIComponent<UITextureSprite>();
                    icon.texture = iconTex;
                    icon.size = new Vector2(30f, 30f);
                    icon.relativePosition = new Vector3(8f, 5f);
                    icon.isInteractive = false;
                }
            }
            catch { }

            _titleLabel = bar.AddUIComponent<UILabel>();
            _titleLabel.text = L.Get("tuningTitle");
            _titleLabel.textScale = 0.95f;
            _titleLabel.textColor = new Color32(235, 235, 240, 255);
            _titleLabel.relativePosition = new Vector3(50f, 12f);
            _labelRefs.Add(new LabelRef { label = _titleLabel, key = "tuningTitle" });

            // Save-state note, right-aligned to the far right of the title bar,
            // immediately left of the close button. Fixed width + right
            // alignment keeps its right edge anchored regardless of text length
            // or language, so a long "Vehicle Parameters" title can never be
            // overlapped. Counting down adds/drops digits without moving it.
            _autoSaveLabel = bar.AddUIComponent<UILabel>();
            _autoSaveLabel.textScale = 0.75f;
            _autoSaveLabel.autoSize = false;
            _autoSaveLabel.size = new Vector2(160f, TITLE_H);
            _autoSaveLabel.textAlignment = UIHorizontalAlignment.Right;
            _autoSaveLabel.verticalAlignment = UIVerticalAlignment.Middle;
            // Close button sits at width-38 .. width-6; leave a 6px gap.
            _autoSaveLabel.relativePosition = new Vector3(width - 44f - 160f, 0f);
            // Keep both texts above the transparent drag handle added below.
            _autoSaveLabel.zOrder = 2;
            _titleLabel.zOrder = 2;
            // Not registered in _labelRefs: the text is state-dependent now,
            // so OnLanguageChanged calls RefreshSaveLabel() instead.
            RefreshSaveLabel();

            _closeButton = bar.AddUIComponent<UIButton>();
            _closeButton.size = new Vector2(32f, 32f);
            _closeButton.relativePosition = new Vector3(width - 38f, 3f);
            _closeButton.normalBgSprite = "buttonclose";
            _closeButton.hoveredBgSprite = "buttonclosehover";
            _closeButton.pressedBgSprite = "buttonclosepressed";
            _closeButton.eventClicked += delegate
            {
                // RICO / TM:PE style: the button is not a real tool tab, so
                // just hide our window. Never SimulateClick the strip's close
                // button — that resets OTHER mods' active tools (RICO, Find It)
                // and is what made closing our panel disturb other windows.
                ClosePanel();
            };

            _drag = bar.AddUIComponent<UIDragHandle>();
            _drag.size = new Vector2(width - 50f, TITLE_H);
            _drag.relativePosition = Vector3.zero;
            _drag.target = this;
            // Allow the window to be dragged partly/fully off-screen.
            _drag.constrainToScreen = false;
        }

        // ------------------------------------------------------------------
        // Left column: category + search + list  (AVO SetupControls)
        // ------------------------------------------------------------------

        private void SetupList()
        {
            // Left label gets its own box with room to spare: some languages
            // translate "vehicle category" into a much longer phrase. The
            // dropdown is narrower and pushed to the right so it sits next to
            // the search field instead of occupying most of the header.
            _categoryLabel = AddUIComponent<UILabel>();
            _categoryLabel.text = L.Get("tuningCategory");
            _categoryLabel.textScale = 0.8f;
            _categoryLabel.textColor = new Color32(200, 200, 205, 255);
            _categoryLabel.autoSize = false;
            _categoryLabel.size = new Vector2(140f, 24f);
            _categoryLabel.verticalAlignment = UIVerticalAlignment.Middle;
            _categoryLabel.relativePosition = new Vector3(10f, TITLE_H + 3f);
            _labelRefs.Add(new LabelRef { label = _categoryLabel, key = "tuningCategory" });
            FitCategoryLabel();

            _category = UIUtils.CreateDropDown(this);
            _category.width = 152f;
            _category.relativePosition = new Vector3(158f, TITLE_H);
            _category.tooltip = L.Get("tuningCategory");
            _category.eventSelectedIndexChanged += delegate { PopulateList(); };
            RebuildCategories();

            // v1.0.14 FIX: the placeholder hint was a sibling of the text
            // field with zOrder=2, but the field's opaque background sprite
            // still painted over it, so "搜索" never appeared. Make the hint
            // a CHILD of the field: a child always renders above its parent's
            // own background, so the text is guaranteed to be visible.
            _search = UIUtils.CreateTextField(this);
            _search.width = 145f;
            _search.height = 30f;
            _search.padding = new RectOffset(6, 6, 6, 6);
            _search.relativePosition = new Vector3(WIDTHLEFT - 5f - 145f, TITLE_H);
            _search.zOrder = 1;

            _searchLabel = _search.AddUIComponent<UILabel>();
            _searchLabel.text = L.Get("tuningSearch");
            _searchLabel.textScale = 0.8f;
            _searchLabel.textColor = new Color32(0, 0, 0, 255);
            _searchLabel.autoSize = false;
            _searchLabel.size = _search.size;
            _searchLabel.relativePosition = Vector3.zero;
            _searchLabel.textAlignment = UIHorizontalAlignment.Center;
            _searchLabel.verticalAlignment = UIVerticalAlignment.Middle;
            _searchLabel.isInteractive = false;
            _searchLabel.zOrder = 1;
            _labelRefs.Add(new LabelRef { label = _searchLabel, key = "tuningSearch" });

            _search.eventGotFocus += delegate { _searchFocused = true; UpdateSearchPlaceholder(); };
            _search.eventLostFocus += delegate { _searchFocused = false; UpdateSearchPlaceholder(); };
            _search.eventTextChanged += delegate { PopulateList(); UpdateSearchPlaceholder(); };
            UpdateSearchPlaceholder();

            _list = UIFastList.Create<VehicleRow>(this);
            _list.backgroundSprite = "UnlockingPanel";
            _list.width = WIDTHLEFT - 5f;
            _list.height = HEIGHT - LIST_TOP - 110f;
            _list.canSelect = true;
            _list.rowHeight = 40f;
            _list.relativePosition = new Vector3(5f, LIST_TOP);
            _list.eventSelectedIndexChanged += OnSelectedItemChanged;

            _emptyHint = AddUIComponent<UILabel>();
            _emptyHint.autoSize = false;
            _emptyHint.wordWrap = true;
            _emptyHint.textAlignment = UIHorizontalAlignment.Center;
            _emptyHint.textScale = 0.85f;
            _emptyHint.textColor = new Color32(190, 190, 195, 255);
            // Narrower than the panel with even margins on both sides, so the
            // long "main menu has no vehicles" note wraps instead of clipping
            // against the right edge. Extra height fits the extra wrapped lines.
            const float hintW = WIDTHLEFT - 100f;
            _emptyHint.size = new Vector2(hintW, 190f);
            _emptyHint.relativePosition = new Vector3((WIDTHLEFT - hintW) * 0.5f, LIST_TOP + 60f);
            _emptyHint.isVisible = false;
        }

        /// <summary>
        /// Shrink only (never grow) the category caption when a translation is
        /// longer than the 140px box, so it cannot collide with the dropdown.
        /// </summary>
        private void FitCategoryLabel()
        {
            if (_categoryLabel == null) return;
            _categoryLabel.textScale = 0.8f;
            UIUtils.FitLabel(_categoryLabel, 140f, 0.6f);
        }

        /// <summary>Show the centred "Search" hint only while the field is empty and unfocused.</summary>
        private void UpdateSearchPlaceholder()
        {
            if (_searchLabel == null || _search == null) return;
            bool show = !_searchFocused && string.IsNullOrEmpty(_search.text);
            _searchLabel.isVisible = show;
            if (!show) return;
            _searchLabel.textScale = 0.8f;
            UIUtils.FitLabel(_searchLabel, _search.width - 12f, 0.6f);
        }

        // v1.0.17: decorative / effect "vehicles" that have no meaningful
        // speed, acceleration or braking. They stay fully tunable through
        // "All" and search, but no longer occupy filter entries.
        private static readonly VCategory[] HiddenCategories = new VCategory[]
        {
            VCategory.Rocket, VCategory.Balloon, VCategory.Meteor,
            VCategory.Natural, VCategory.Monument
        };

        private static bool IsHiddenCategory(VCategory c)
        {
            for (int i = 0; i < HiddenCategories.Length; i++)
                if (HiddenCategories[i] == c) return true;
            return false;
        }

        /// <summary>
        /// v1.0.17 — only show categories that actually contain a vehicle in
        /// this save/game. Previously the drop-down always listed all 48 AVO
        /// enum values, most of which are empty for a given city, so players
        /// had to scroll through rows of useless entries. Enum values and
        /// saved configs are untouched; this only filters the drop-down.
        /// </summary>
        private void RebuildCategories()
        {
            int previous = _category == null ? 0 : _category.selectedIndex;
            VCategory previousCat = previous > 0 && previous < _catValues.Count
                ? _catValues[previous] : VCategory.None;

            _catNames.Clear();
            _catValues.Clear();
            _catNames.Add(L.Get("tuningAll"));
            _catValues.Add(VCategory.None);

            List<VCategory> present = new List<VCategory>();
            for (int i = 0; i < VehicleTuningManager.Options.Count; i++)
            {
                VehicleOption o = VehicleTuningManager.Options[i];
                if (o == null || o.category == VCategory.None || IsHiddenCategory(o.category)) continue;
                if (!present.Contains(o.category)) present.Add(o.category);
            }
            present.Sort(delegate(VCategory a, VCategory b) { return ((int)a).CompareTo((int)b); });

            for (int i = 0; i < present.Count; i++)
            {
                _catNames.Add(CategoryName(present[i]));
                _catValues.Add(present[i]);
            }

            if (_category == null) return;
            _category.items = _catNames.ToArray();
            int keep = 0;
            if (previousCat != VCategory.None)
            {
                keep = _catValues.IndexOf(previousCat);
                if (keep < 0) keep = 0;
            }
            _category.selectedIndex = keep;
        }

        // ------------------------------------------------------------------
        // Right column: preview + option panel
        // ------------------------------------------------------------------

        private void SetupPreview()
        {
            _previewBox = AddUIComponent<UIPanel>();
            _previewBox.backgroundSprite = "GenericPanel";
            _previewBox.width = WIDTHRIGHT - 10f;
            _previewBox.height = 290f;
            _previewBox.relativePosition = new Vector3(WIDTHLEFT + 5f, TITLE_H);
            _previewBox.isInteractive = true;

            _preview = _previewBox.AddUIComponent<UITextureSprite>();
            _preview.size = _previewBox.size;
            _preview.relativePosition = Vector3.zero;

            // The camera controller is resolved at click time (see
            // FollowNextVehicle), so no need to probe it during panel build.
            try
            {
                _previewRenderer = gameObject.AddComponent<VehiclePreviewRenderer>();
                _previewRenderer.size = _preview.size * 2f;
                _preview.texture = _previewRenderer.texture;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] preview renderer init failed: " + e.Message);
                _previewRenderer = null;
            }

            _previewBox.eventMouseDown += delegate(UIComponent c, UIMouseEventParameter p)
            {
                if (!p.buttons.IsFlagSet(UIMouseButton.Left)) return;
                _previewBox.eventMouseMove += RotatePreview;
                QueuePreview();
                p.Use();
            };
            _previewBox.eventMouseUp += delegate(UIComponent c, UIMouseEventParameter p)
            {
                _previewBox.eventMouseMove -= RotatePreview;
                QueuePreview();
            };
            _previewBox.eventMouseWheel += delegate(UIComponent c, UIMouseEventParameter p)
            {
                // v1.0.0: 0.25 -> 0.45 per notch, so zooming feels direct
                // instead of having to scroll many times. Rendering is queued
                // to the next frame, which keeps successive notches smooth.
                if (_previewRenderer != null) _previewRenderer.zoom -= Mathf.Sign(p.wheelDelta) * 0.45f;
                QueuePreview();
                p.Use();
            };
        }

        private void RotatePreview(UIComponent c, UIMouseEventParameter p)
        {
            if (_previewRenderer == null) return;
            // 1:1 response. The old code rendered the whole preview inside
            // this handler, which queued GPU work and produced a lag/catch-up
            // "acceleration" feeling. Rotation now updates immediately and
            // the actual draw happens once per frame in VehiclePreviewRenderer.
            _previewRenderer.cameraRotation -= p.moveDelta.x / _preview.width * 360f;
            QueuePreview();
        }

        /// <summary>Queue a preview redraw for the next frame (drag / wheel).</summary>
        private void QueuePreview()
        {
            if (_previewRenderer == null || _current == null || _current.prefab == null) return;
            _previewRenderer.QueueRender(_current.prefab, _previewColor, _current.useColorVariations);
        }

        /// <summary>
        /// Find the next live instance of the selected prefab and point the
        /// game camera at it (ported from AVO UIMainPanel.FollowNextVehicle).
        /// Hold Shift to keep the current zoom, matching AVO. If there is no
        /// matching vehicle on the map, do nothing.
        /// </summary>
        public void FollowRandomVehicle()
        {
            // Resolve the controller at click time via the game's own
            // singleton, the same source AVO uses.
            CameraController cam = null;
            try { cam = ToolsModifierControl.cameraController; }
            catch { }
            if (cam == null || _current == null || _current.prefab == null)
            {
                Debug.LogWarning("[RVM] locate: no camera or no vehicle selected");
                return;
            }
            try
            {
                Array16<Vehicle> vehicles = VehicleManager.instance.m_vehicles;
                if (vehicles.m_buffer == null || vehicles.m_size == 0) return;

                // v1.0.0: the user expects "click -> random vehicle", not a
                // strictly sequential cycle. Pick a random slot and scan
                // forward; skip the vehicle we are already following.
                uint seek = (uint)UnityEngine.Random.Range(0, (int)vehicles.m_size);
                for (uint n = 0; n < vehicles.m_size; n++)
                {
                    uint i = (seek + n) % vehicles.m_size;
                    if (_followedVehicleId != 0 && (ushort)i == _followedVehicleId) continue;
                    Vehicle v = vehicles.m_buffer[i];
                    if (v.Info != _current.prefab) continue;
                    if ((v.m_flags & Vehicle.Flags.Spawned) != Vehicle.Flags.Spawned) continue;

                    InstanceID id = default(InstanceID);
                    id.Vehicle = (ushort)i;
                    if (id.IsEmpty || !InstanceManager.IsValid(id)) continue;

                    Vector3 pos;
                    Quaternion rot;
                    Vector3 vel;
                    if (!InstanceManager.GetPosition(id, out pos, out rot, out vel)) continue;

                    // Skip vehicles parked outside the playable area, like AVO.
                    Vector3 clamped = pos;
                    GameAreaManager.instance.ClampPoint(ref clamped);
                    if (clamped != pos) continue;

                    bool keepZoom = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                    cam.SetTarget(id, cam.transform.position, keepZoom);
                    _followedVehicleId = (ushort)i;
                    _seekStart = (i + 1u) % vehicles.m_size;
                    Debug.Log("[RVM] follow: targeting vehicle " + i + " of type " + _current.prefab.name);
                    return;
                }
                _seekStart = 0u;
                Debug.LogWarning("[RVM] locate: no other spawned instance of " + _current.prefab.name + " on the map");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] locate vehicle failed: " + e.Message);
            }
        }

        private void SetupOptionPanel()
        {
            _optionPanel = AddUIComponent<TuningOptionPanel>();
            _optionPanel.size = new Vector2(WIDTHRIGHT, 370f);
            _optionPanel.relativePosition = new Vector3(WIDTHLEFT, HEIGHT - 370f);
            _optionPanel.Hide();
        }

        private void SetupBottomButtons()
        {
            _listHint = AddUIComponent<UILabel>();
            _listHint.text = L.Get("tuningHint");
            _listHint.textScale = 0.7f;
            _listHint.wordWrap = true;
            _listHint.autoSize = false;
            // Tall enough for the full two-line hint in every language; the
            // old 34f box clipped the last line ("...逐项微调") on the right.
            _listHint.size = new Vector2(WIDTHLEFT - 30f, 48f);
            _listHint.textColor = new Color32(180, 180, 185, 255);
            _listHint.relativePosition = new Vector3(14f, HEIGHT - 112f);
            _labelRefs.Add(new LabelRef { label = _listHint, key = "tuningHint" });

            _import = UIUtils.CreateButton(this);
            _import.text = L.Get("tuningImport");
            _import.width = 80f;
            _import.relativePosition = new Vector3(10f, HEIGHT - 60f);
            _import.tooltip = L.Get("ttTuningImport");
            _import.eventClicked += delegate
            {
                try
                {
                    VehicleTuningManager.Reload();
                    PopulateList();
                }
                catch (Exception e) { Debug.LogWarning("[RVM] import failed: " + e.Message); }
            };
            _buttonRefs.Add(new ButtonRef { button = _import, key = "tuningImport", tooltipKey = "ttTuningImport" });

            _export = UIUtils.CreateButton(this);
            _export.text = L.Get("tuningExport");
            _export.width = 80f;
            _export.relativePosition = new Vector3(95f, HEIGHT - 60f);
            _export.tooltip = L.Get("ttTuningExport");
            _export.eventClicked += delegate
            {
                try
                {
                    VehicleTuningManager.Save();
                    // Optional convenience: reveal the exported XML in Explorer
                    // with the file selected. Never affects the save itself.
                    VehicleTuningManager.RevealExportFile();
                }
                catch { }
            };
            _buttonRefs.Add(new ButtonRef { button = _export, key = "tuningExport", tooltipKey = "ttTuningExport" });

            _resetAll = UIUtils.CreateButton(this);
            _resetAll.text = L.Get("tuningResetAll");
            _resetAll.width = 100f;
            _resetAll.relativePosition = new Vector3(180f, HEIGHT - 60f);
            _resetAll.tooltip = L.Get("ttTuningResetAll");
            _resetAll.eventClicked += delegate
            {
                ConfirmPanel.ShowModal(L.Get("tuningResetAll"), L.Get("tuningResetConfirm"),
                    delegate(UIComponent comp, int ret)
                    {
                        if (ret != 1) return;
                        try
                        {
                            VehicleTuningManager.ResetAll();
                            PopulateList();
                            if (_optionPanel != null && _current != null) _optionPanel.Show(_current);
                        }
                        catch (Exception e) { Debug.LogWarning("[RVM] reset all failed: " + e.Message); }
                    });
            };
            _buttonRefs.Add(new ButtonRef { button = _resetAll, key = "tuningResetAll", tooltipKey = "ttTuningResetAll" });
        }

        // ------------------------------------------------------------------
        // Main toolbar button  (RICO / Transport Tool style — NOT AVO AddTab)
        //
        // Why this is NOT strip.AddTab() any more:
        //   AddTab() registers the button as a real tool in MainToolstrip and
        //   AVO also bumps MainToolbar.m_ObjectIndex. The game's RefreshPanel()
        //   resets that index to 0 and rebuilds every built-in tool by position;
        //   with RICO's bare button sharing the same strip, the indices collide
        //   and clicking our icon activates RICO's tool instead of ours.
        //   Transport Tool (TM:PE) avoids this entirely by never touching
        //   MainToolstrip's tab list; RICO does the same with a plain
        //   AddUIComponent<UIButton>() + eventClick and NO m_ObjectIndex write.
        //   We copy that exact pattern here.
        //
        //   The button is placed at the dynamic right edge of the existing
        //   toolbar buttons (not a hard-coded x), so it appends as a new slot
        //   instead of covering the district/other tools.
        // ------------------------------------------------------------------

        public void EnsureToolbarTab()
        {
            try
            {
                if (!ModSettings.showToolbarButton) return;
                UIView view = GetUIView();
                if (view == null) return;
                UITabstrip strip = view.FindUIComponent<UITabstrip>("MainToolstrip");
                if (strip == null) return;

                if (_toolbarButton == null)
                {
                    UIComponent old = view.FindUIComponent(ButtonName);
                    if (old != null) UnityEngine.Object.Destroy(old.gameObject);

                    // CRITICAL: do NOT add the button to the UITabstrip itself.
                    // UITabstrip.OnComponentAdded registers EVERY child (except
                    // its close button) as a tab, sorts m_Tabs, calls
                    // AttachEvents + ArrangeTabs. That is why both the old
                    // AddTab version AND the "bare button on the strip" version
                    // collided with RICO/Find It: they all became tabs sharing
                    // one index/click stream, so clicking ours activated RICO.
                    // Adding to the strip's PARENT keeps us out of m_Tabs
                    // entirely — the game never sees us as a tool tab.
                    UIComponent host = strip.parent != null ? strip.parent : strip;
                    _toolbarButton = host.AddUIComponent<UIButton>();
                    _toolbarButton.name = ButtonName;
                    _toolbarButton.normalBgSprite = "ToolbarIconGroup6Normal";
                    _toolbarButton.hoveredBgSprite = "ToolbarIconGroup6Hovered";
                    _toolbarButton.focusedBgSprite = "ToolbarIconGroup6Focused";
                    _toolbarButton.pressedBgSprite = "ToolbarIconGroup6Pressed";
                    _toolbarButton.size = new Vector2(43f, 47f);
                    _toolbarButton.tooltip = L.Get("ttToolbarTuning");
                    _toolbarButton.isInteractive = true;

                    try
                    {
                        Texture2D tex = LoadIcon();
                        if (tex != null)
                        {
                            UITextureSprite fg = _toolbarButton.AddUIComponent<UITextureSprite>();
                            fg.texture = tex;
                            fg.size = new Vector2(28f, 28f);
                            fg.relativePosition = new Vector3(7.5f, 9f);
                            fg.isInteractive = false;
                        }
                    }
                    catch { }

                    // RICO-style: a direct click handler, no button-state / tab
                    // focus handling. This never touches the game's active tool.
                    _toolbarButton.eventClick += OnToolbarClick;

                    TutorialUITag own = _toolbarButton.GetComponent<TutorialUITag>();
                    if (own != null) UnityEngine.Object.Destroy(own);

                    PlaceToolbarButton(strip);
                    Debug.Log("[RVM] vehicle tuning toolbar button added (RICO/TMPE style, no tab).");
                }
                else
                {
                    // Re-place after another mod rebuilds the strip, in case
                    // built-in button count changed (resolution / DLC / mods).
                    PlaceToolbarButton(strip);
                    _toolbarButton.Show();
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] toolbar button creation failed: " + e.Message);
            }
        }

        /// <summary>
        /// Place our button (which lives on the strip's PARENT, not on the
        /// tabstrip) just to the right of the strip, in the parent's own
        /// coordinate space. Because we are not a child of the tabstrip we
        /// never enter m_Tabs and never collide with RICO / district tabs.
        /// </summary>
        private void PlaceToolbarButton(UITabstrip strip)
        {
            if (_toolbarButton == null || strip == null) return;
            try
            {
                UIComponent host = _toolbarButton.parent;
                Vector3 stripRel = strip.relativePosition; // strip position in host space
                float x = stripRel.x + strip.width + 2f;
                float y = stripRel.y;
                _toolbarButton.relativePosition = new Vector3(x, y);
                Debug.Log("[RVM] toolbar button placed at parent x=" + x.ToString("F0") +
                          " y=" + y.ToString("F0") + " host=" +
                          (host == null ? "null" : host.name));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] toolbar button placement failed: " + e.Message);
            }
        }

        public void RemoveToolbarTab()
        {
            try
            {
                if (_toolbarButton != null)
                {
                    _suppress = true;
                    _toolbarButton.eventClick -= OnToolbarClick;
                    UnityEngine.Object.Destroy(_toolbarButton.gameObject);
                    _toolbarButton = null;
                    _suppress = false;
                    Debug.Log("[RVM] vehicle tuning toolbar button removed by user setting.");
                }
            }
            catch { }
        }

        private void OnToolbarClick(UIComponent c, UIMouseEventParameter p)
        {
            if (_suppress) return;
            try
            {
                TutorialAdvisorPanel advisor = TutorialAdvisorPanel.instance;
                if (advisor != null) advisor.Hide();
                if (isVisible) ClosePanel(); else ShowPanel();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] toolbar click failed: " + e.Message);
            }
            p.Use();
        }

        private static Texture2D LoadIcon()
        {
            try
            {
                Assembly asm = typeof(TuningMainPanel).Assembly;
                using (Stream s = asm.GetManifestResourceStream(IconResourceName))
                {
                    if (s == null) return null;
                    byte[] bytes = new byte[s.Length];
                    int read = 0;
                    while (read < bytes.Length)
                    {
                        int n = s.Read(bytes, read, bytes.Length - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    Texture2D tex = new Texture2D(40, 40, TextureFormat.ARGB32, false);
                    if (tex.LoadImage(bytes)) return tex;
                    UnityEngine.Object.Destroy(tex);
                }
            }
            catch { }
            return null;
        }

        // ------------------------------------------------------------------
        // Title-bar save state
        // ------------------------------------------------------------------

        /// <summary>
        /// Re-render the small title-bar note from the current state. Kept as
        /// one method so a language switch and a value edit take the exact
        /// same path — no stale English text after changing language.
        /// 1 = editing (red, with countdown); everything else = "Saved" (green).
        /// Opening the panel always starts green; there is no longer a neutral
        /// "changes save automatically" text.
        /// </summary>
        private void RefreshSaveLabel()
        {
            if (_autoSaveLabel == null) return;
            if (_saveState == 1)
            {
                // "Unsaved" plus a live 5..1 second countdown. The number is
                // updated by Update() only when the whole second changes.
                int left = Mathf.CeilToInt(SAVE_IDLE_SECONDS -
                    (Time.realtimeSinceStartup - _saveIdleAt));
                if (left < 1) left = 1;
                _autoSaveLabel.text = L.Get("tuningUnsaved") + " " + left + "s";
                _autoSaveLabel.textColor = new Color32(255, 96, 86, 255);
            }
            else
            {
                // Both the neutral/default state and the idle-settled state
                // read "Saved": opening the panel always starts green, and
                // there is no longer any "changes save automatically" text.
                _autoSaveLabel.text = L.Get("tuningSaved");
                _autoSaveLabel.textColor = new Color32(92, 232, 120, 255);
            }
            // FitLabel only shrinks, so restore the base scale first: a short
            // translation must not stay tiny after a long one was displayed.
            _autoSaveLabel.textScale = 0.75f;
            UIUtils.FitLabel(_autoSaveLabel, 158f, 0.55f);
        }

        /// <summary>Called by the right-hand option panel whenever a value is edited.</summary>
        public void SetSaveState(int state)
        {
            _saveState = state == 1 ? 1 : 2;
            if (_saveState == 1)
            {
                // Red on every edit; restart the 5s idle countdown.
                _saveIdleAt = Time.realtimeSinceStartup;
                _saveTimerActive = true;
                _saveCountdownShown = -1;
            }
            else
            {
                _saveTimerActive = false;
            }
            RefreshSaveLabel();
        }

        /// <summary>
        /// After 5 quiet seconds flip the note to a green "saved" cue. This is
        /// visual only: the data is already dirty in memory and is persisted
        /// once, when the window is closed via ClosePanel().
        /// </summary>
        public override void Update()
        {
            base.Update();
            if (!_saveTimerActive) return;
            float elapsed = Time.realtimeSinceStartup - _saveIdleAt;
            if (elapsed >= SAVE_IDLE_SECONDS)
            {
                _saveTimerActive = false;
                _saveState = 2;
                RefreshSaveLabel();
                return;
            }
            // Refresh the countdown only when the displayed second changes,
            // so the label is rewritten ~5 times, not once per frame.
            int left = Mathf.CeilToInt(SAVE_IDLE_SECONDS - elapsed);
            if (left < 1) left = 1;
            if (left != _saveCountdownShown)
            {
                _saveCountdownShown = left;
                RefreshSaveLabel();
            }
        }

        // ------------------------------------------------------------------
        // Show / hide
        // ------------------------------------------------------------------

        public void ShowPanel()
        {
            EnsureBuilt();
            if (SettingsPanel.Visible) SettingsPanel.Hide();
            isVisible = true;
            // Every open starts from the green "Saved" state; the old
            // "changes save automatically" default must never appear.
            _saveState = 2;
            _saveTimerActive = false;
            RefreshSaveLabel();
            VehicleTuningManager.Load();
            PopulateList();
            BringToFront();
            DismissUnlockToast();
        }

        /// <summary>
        /// The game's "New building!" unlock toast sits at the bottom centre
        /// and pops up again whenever a window takes focus. Keep it out of the
        /// way while our window is open. Only the exact "UnlockPanel"
        /// notification is touched — the milestone window is "UnlockingPanel"
        /// and must stay alive.
        /// </summary>
        private void DismissUnlockToast()
        {
            try
            {
                UIView view = GetUIView();
                if (view == null) return;
                UnityEngine.Object[] all = UnityEngine.Object.FindObjectsOfType(typeof(UIPanel));
                string seen = string.Empty;
                for (int i = 0; i < all.Length; i++)
                {
                    UIPanel c = all[i] as UIPanel;
                    if (c == null || !c.isVisible) continue;
                    if (c.width < 120f || c.height < 40f) continue;
                    string n = c.name ?? string.Empty;
                    seen += n + " ";
                    if (n == "UnlockPanel") c.isVisible = false;
                }
                Debug.Log("[RVM] top panels: " + seen);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] unlock toast check failed: " + e.Message);
            }
        }

        public void ClosePanel()
        {
            isVisible = false;
            if (_optionPanel != null) _optionPanel.Hide();
            // Independent click button has no focus/tab state to clear.
            VehicleTuningManager.SaveIfDirty();
        }

        public void RefreshList()
        {
            if (!_built) return;
            PopulateList();
        }

        // ------------------------------------------------------------------
        // List  (AVO PopulateList / OnSelectedItemChanged)
        // ------------------------------------------------------------------

        private VCategory CurrentCategory
        {
            get
            {
                if (_category == null) return VCategory.None;
                int i = _category.selectedIndex;
                if (i <= 0 || i >= _catValues.Count) return VCategory.None;
                return _catValues[i];
            }
        }

        /// <summary>v1.0.17 consist grouping used by the left list.
        /// Root = engine prefab name, SortName = engine's displayed name,
        /// Order = position in the engine -> trailer chain. Every carriage
        /// therefore sorts immediately after its engine instead of being
        /// scattered alphabetically somewhere else in the same category.
        /// </summary>
        private sealed class ConsistInfo
        {
            public string Root;
            public string SortName;
            public int Order;
        }

        private Dictionary<string, ConsistInfo> BuildConsistMap()
        {
            Dictionary<string, ConsistInfo> map = new Dictionary<string, ConsistInfo>();
            Dictionary<string, string> parent = new Dictionary<string, string>();
            Dictionary<string, VehicleOption> byName = new Dictionary<string, VehicleOption>();

            List<VehicleOption> options = VehicleTuningManager.Options;
            for (int i = 0; i < options.Count; i++)
            {
                VehicleOption o = options[i];
                if (o == null || o.prefab == null || string.IsNullOrEmpty(o.name)) continue;
                byName[o.name] = o;
                if (o.prefab.m_trailers == null) continue;
                for (int j = 0; j < o.prefab.m_trailers.Length; j++)
                {
                    VehicleInfo t = o.prefab.m_trailers[j].m_info;
                    if (t == null || string.IsNullOrEmpty(t.name)) continue;
                    if (!parent.ContainsKey(t.name)) parent[t.name] = o.name;
                }
            }

            // Assign each engine and its carriages consecutive order numbers.
            for (int i = 0; i < options.Count; i++)
            {
                VehicleOption o = options[i];
                if (o == null || o.prefab == null || string.IsNullOrEmpty(o.name)) continue;
                if (parent.ContainsKey(o.name)) continue; // a carriage, not a root
                int order = 0;
                AssignConsist(o.prefab, o.name, o.displayName, ref order,
                              new HashSet<string>(), map);
            }

            // Safety net: a trailer whose engine is not in the loaded list.
            for (int i = 0; i < options.Count; i++)
            {
                VehicleOption o = options[i];
                if (o == null || string.IsNullOrEmpty(o.name) || map.ContainsKey(o.name)) continue;
                map[o.name] = new ConsistInfo
                {
                    Root = o.name, SortName = o.displayName, Order = 0
                };
            }
            return map;
        }

        private static void AssignConsist(VehicleInfo info, string root, string sortName,
            ref int order, HashSet<string> visited, Dictionary<string, ConsistInfo> map)
        {
            if (info == null || string.IsNullOrEmpty(info.name)) return;
            if (!visited.Add(info.name)) return;
            map[info.name] = new ConsistInfo { Root = root, SortName = sortName, Order = order++ };
            if (info.m_trailers == null) return;
            for (int i = 0; i < info.m_trailers.Length; i++)
                AssignConsist(info.m_trailers[i].m_info, root, sortName,
                              ref order, visited, map);
        }

        private static int CompareConsist(VehicleOption a, VehicleOption b,
            Dictionary<string, ConsistInfo> map)
        {
            int c = ((int)a.category).CompareTo((int)b.category);
            if (c != 0) return c;

            ConsistInfo ai, bi;
            string an = a.name ?? string.Empty;
            string bn = b.name ?? string.Empty;
            bool ha = map.TryGetValue(an, out ai);
            bool hb = map.TryGetValue(bn, out bi);
            if (ha && hb)
            {
                if (ai.Order == 0 && bi.Order == 0 && an != bn)
                {
                    // Two single vehicles: keep the old alphabetical order.
                    return string.Compare(a.displayName, b.displayName,
                        StringComparison.OrdinalIgnoreCase);
                }
                c = string.Compare(ai.SortName, bi.SortName, StringComparison.OrdinalIgnoreCase);
                if (c != 0) return c;
                c = string.Compare(ai.Root, bi.Root, StringComparison.OrdinalIgnoreCase);
                if (c != 0) return c;
                return ai.Order.CompareTo(bi.Order);
            }
            return string.Compare(a.displayName, b.displayName, StringComparison.OrdinalIgnoreCase);
        }

        private void PopulateList()
        {
            if (!_built || _list == null) return;
            try
            {
                VCategory cat = CurrentCategory;
                string q = _search == null ? string.Empty : (_search.text ?? string.Empty).Trim().ToLower();

                Dictionary<string, ConsistInfo> consist = BuildConsistMap();
                List<VehicleOption> all = new List<VehicleOption>(VehicleTuningManager.Options);
                all.Sort(delegate(VehicleOption a, VehicleOption b) { return CompareConsist(a, b, consist); });

                VehicleOption previous = _current;

                _list.rowsData.Clear();
                for (int i = 0; i < all.Count; i++)
                {
                    VehicleOption o = all[i];
                    if (o == null || o.prefab == null) continue;
                    if (cat != VCategory.None && o.category != cat) continue;
                    if (q.Length > 0 && (o.displayName == null || o.displayName.ToLower().IndexOf(q) < 0)) continue;
                    _list.rowsData.Add(o);
                }

                _list.rowHeight = 40f;
                _list.DisplayAt(0f);

                // Every value commit calls RefreshList(). Resetting to row 0
                // here made the left selection jump to the first vehicle as
                // soon as the "enabled" checkbox was toggled. Re-select the
                // vehicle that was being edited instead (reference first,
                // prefab name as a fallback across reloads).
                int keep = -1;
                if (previous != null)
                {
                    for (int i = 0; i < _list.rowsData.m_size; i++)
                    {
                        VehicleOption row = _list.rowsData[i] as VehicleOption;
                        if (row == null) continue;
                        if (object.ReferenceEquals(row, previous) ||
                            (!string.IsNullOrEmpty(row.name) && row.name == previous.name))
                        {
                            keep = i;
                            break;
                        }
                    }
                }
                _list.selectedIndex = keep >= 0 ? keep : (_list.rowsData.m_size > 0 ? 0 : -1);

                bool empty = _list.rowsData.m_size == 0;
                if (!empty)
                {
                    // UIFastList only raises eventSelectedIndexChanged when the
                    // index actually changes; re-binding explicitly keeps the
                    // right-hand panel in step after a filter change.
                    int sel = Mathf.Clamp(_list.selectedIndex, 0, _list.rowsData.m_size - 1);
                    OnSelectedItemChanged(_list, sel);
                }
                if (_emptyHint != null)
                {
                    _emptyHint.isVisible = empty;
                    if (empty)
                        _emptyHint.text = all.Count == 0 ? L.Get("tuningNoVehicles") : L.Get("tuningNoMatch");
                }
                if (_optionPanel != null) _optionPanel.isVisible = !empty && _current != null;
                Debug.Log("[RVM] list: total=" + all.Count + " shown=" + _list.rowsData.m_size +
                          " cat=" + cat + " q='" + q + "'");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] populate list failed: " + e);
            }
        }

        private void OnSelectedItemChanged(UIComponent component, int index)
        {
            try
            {
                if (_list == null || index < 0 || index >= _list.rowsData.m_size) return;
                VehicleOption opt = _list.rowsData[index] as VehicleOption;
                if (opt == null) return;

                // A list rebind after a value commit selects the SAME vehicle.
                // Re-running Show() in that case would overwrite the field the
                // user is still typing in, so only rebuild the right panel
                // when the selected vehicle actually changed.
                bool sameVehicle = object.ReferenceEquals(opt, _current) &&
                                   _optionPanel != null && _optionPanel.isVisible;

                _current = opt;
                _previewColor = opt.color0;
                _previewColor.a = 0f;

                if (!sameVehicle)
                {
                    _seekStart = 0u;
                    _followedVehicleId = 0;
                }
                if (!sameVehicle && _previewRenderer != null)
                {
                    _previewRenderer.cameraRotation = -60f;
                    _previewRenderer.zoom = 3f;
                }
                if (_optionPanel != null && !sameVehicle)
                {
                    _optionPanel.isVisible = true;
                    _optionPanel.Show(opt);
                }
                if (!sameVehicle) RenderPreview();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] select vehicle failed: " + e);
            }
        }

        public void ChangePreviewColor(Color color)
        {
            if (_current == null) return;
            if (_current.useColorVariations && _previewColor != color)
            {
                _previewColor = color;
                _previewColor.a = 0f;
            }
            RenderPreview();
        }

        private void RenderPreview()
        {
            if (_previewRenderer == null || _current == null || _current.prefab == null) return;
            try
            {
                if (_current.useColorVariations) _previewRenderer.RenderVehicle(_current.prefab, _previewColor, true);
                else _previewRenderer.RenderVehicle(_current.prefab);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] preview render failed: " + e.Message);
            }
        }

        // ------------------------------------------------------------------
        // Language
        // ------------------------------------------------------------------

        public void RefreshSpeedUnit()
        {
            if (_optionPanel != null) _optionPanel.RefreshSpeedUnit();
        }

        private void OnLanguageChanged()
        {
            try
            {
                for (int i = 0; i < _labelRefs.Count; i++)
                    if (_labelRefs[i].label != null) _labelRefs[i].label.text = L.Get(_labelRefs[i].key);
                FitCategoryLabel();
                UpdateSearchPlaceholder();
                for (int i = 0; i < _buttonRefs.Count; i++)
                {
                    ButtonRef r = _buttonRefs[i];
                    if (r.button == null) continue;
                    r.button.text = L.Get(r.key);
                    if (!string.IsNullOrEmpty(r.tooltipKey)) r.button.tooltip = L.Get(r.tooltipKey);
                }
                if (_toolbarButton != null) _toolbarButton.tooltip = L.Get("ttToolbarTuning");
                for (int i = 0; i < _tooltipRefs.Count; i++)
                    if (_tooltipRefs[i].Key != null)
                        _tooltipRefs[i].Key.tooltip = L.Get(_tooltipRefs[i].Value);
                // The save note is state-dependent and therefore intentionally
                // not in _labelRefs; re-render it from the stored state here.
                RefreshSaveLabel();
                RebuildCategories();
                if (_optionPanel != null) _optionPanel.RefreshLanguage();
                if (_current != null && _optionPanel != null) _optionPanel.Show(_current);
                PopulateList();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] panel language refresh failed: " + e.Message);
            }
        }

        /// <summary>Localised category caption. Shared with the bottom name row
        /// of the option panel so that row always shows the active language.</summary>
        public static string CategoryName(VCategory c)
        {
            switch (c)
            {
                case VCategory.Citizen: return L.IsChinese ? "轿车 / 民用车" : "Cars / Citizen";
                case VCategory.Bicycle: return L.IsChinese ? "自行车" : "Bicycle";
                case VCategory.Forestry: return L.IsChinese ? "林业车" : "Forestry";
                case VCategory.Farming: return L.IsChinese ? "农业车" : "Farming";
                case VCategory.Ore: return L.IsChinese ? "矿业车" : "Ore";
                case VCategory.Oil: return L.IsChinese ? "石油车" : "Oil";
                case VCategory.Fishing: return L.IsChinese ? "渔业车" : "Fishing";
                case VCategory.IndustryGeneric: return L.IsChinese ? "通用产业" : "Generic industry";
                case VCategory.IndustryPlayer: return L.IsChinese ? "玩家产业" : "Player industry";
                case VCategory.Police: return L.IsChinese ? "警车" : "Police";
                case VCategory.Prison: return L.IsChinese ? "监狱车" : "Prison";
                case VCategory.FireSafety: return L.IsChinese ? "消防车" : "Fire brigade";
                case VCategory.Disaster: return L.IsChinese ? "灾害应对车" : "Disaster response";
                case VCategory.Healthcare: return L.IsChinese ? "救护车" : "Ambulance";
                case VCategory.Deathcare: return L.IsChinese ? "灵车" : "Hearse";
                case VCategory.Garbage: return L.IsChinese ? "垃圾车" : "Garbage";
                case VCategory.WasteTransfer: return L.IsChinese ? "废料转运车" : "Waste transfer";
                case VCategory.Maintenance: return L.IsChinese ? "养护车" : "Maintenance";
                case VCategory.PostalService: return L.IsChinese ? "邮政车" : "Postal";
                case VCategory.BankService: return L.IsChinese ? "运钞车" : "Bank";
                case VCategory.TransportBus: return L.IsChinese ? "公交车" : "Bus";
                case VCategory.TransportIntercityBus: return L.IsChinese ? "城际巴士" : "Intercity bus";
                case VCategory.TransportTrolleyBus: return L.IsChinese ? "无轨电车" : "Trolleybus";
                case VCategory.TransportTaxi: return L.IsChinese ? "出租车" : "Taxi";
                case VCategory.TransportMetro: return L.IsChinese ? "地铁" : "Metro";
                case VCategory.TransportTram: return L.IsChinese ? "有轨电车" : "Tram";
                case VCategory.TransportMonorail: return L.IsChinese ? "单轨" : "Monorail";
                case VCategory.TransportCableCar: return L.IsChinese ? "缆车" : "Cable car";
                case VCategory.CargoTrain: return L.IsChinese ? "货运火车" : "Cargo train";
                case VCategory.TransportTrain: return L.IsChinese ? "客运火车" : "Passenger train";
                case VCategory.CargoShip: return L.IsChinese ? "货船" : "Cargo ship";
                case VCategory.TransportShip: return L.IsChinese ? "客船" : "Passenger ship";
                case VCategory.CargoFerry: return L.IsChinese ? "货运渡轮" : "Cargo ferry";
                case VCategory.TransportFerry: return L.IsChinese ? "渡轮" : "Ferry";
                case VCategory.CargoPlane: return L.IsChinese ? "货机" : "Cargo plane";
                case VCategory.TransportPlane: return L.IsChinese ? "客机" : "Airliner";
                case VCategory.CargoHelicopter: return L.IsChinese ? "货运直升机" : "Cargo helicopter";
                case VCategory.TransportHelicopter: return L.IsChinese ? "直升机" : "Helicopter";
                case VCategory.TransportBlimp: return L.IsChinese ? "飞艇" : "Blimp";
                case VCategory.LocalAirTraffic: return L.IsChinese ? "本地空中交通" : "Local air traffic";
                case VCategory.TransportTours: return L.IsChinese ? "观光车" : "Tours";
                case VCategory.RaceDayCars: return L.IsChinese ? "赛车" : "Race cars";
                case VCategory.RaceDayBicycles: return L.IsChinese ? "赛车（自行车）" : "Race bicycles";
                case VCategory.Monument: return L.IsChinese ? "纪念车" : "Monument";
                case VCategory.Natural: return L.IsChinese ? "自然" : "Natural";
                // v1.0.9 - split out of Monument/Natural by real VehicleType,
                // now fully nine-language like every other visible label.
                case VCategory.Rocket: return L.Get("catRocket");
                case VCategory.Balloon: return L.Get("catBalloon");
                case VCategory.Meteor: return L.Get("catMeteor");
                default: return c.ToString();
            }
        }
    }
}
