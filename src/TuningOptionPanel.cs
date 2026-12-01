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
using System.Globalization;
using ColossalFramework.UI;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// The right-hand option panel. Layout, control sizes and coordinates are
    /// copied from AVO's UIOptionPanel.SetupControls():
    ///
    ///   row 1  Max speed (km/h)   acceleration   braking   turning
    ///   row 2  springs            dampers        lean      nod
    ///   row 3  [x] colour variations + 4 colour swatches with hex fields
    ///   row 4  [x] vehicle enabled
    ///   bottom Restore button
    ///
    /// Values are read from / written to the vehicle prefab directly (exactly
    /// like AVO's VehicleOptions properties), so no Harmony patch is involved
    /// and every vehicle type behaves the same.
    /// </summary>
    public class TuningOptionPanel : UIPanel
    {
        /// <summary>AVO's conversion: prefab m_maxSpeed * 6.25 = km/h.</summary>
        public const float KmhFactor = 6.25f;
        /// <summary>km/h to mph. Display-only; the prefab still stores m/s.</summary>
        public const float MphFactor = KmhFactor * 0.621371192f;

        private static float DisplayFactor { get { return ModSettings.speedUnit == 1 ? MphFactor : KmhFactor; } }
        private static float DisplayMax { get { return ModSettings.speedUnit == 1 ? 125f : 200f; } }

        /// <summary>Convert m/s into the unit currently selected in settings.</summary>
        public static string FormatSpeed(float metersPerSecond)
        {
            return Mathf.RoundToInt(metersPerSecond * DisplayFactor).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Short unit label shown next to the speed field.</summary>
        private static string SpeedUnitText()
        {
            return L.Get(ModSettings.speedUnit == 1 ? "speedUnitShortMph" : "speedUnitShortKm");
        }

        private const float W = 390f;
        // v1.0.14: 370 -> 400. Extra height gives each numeric field and its
        // slider a comfortable gap instead of the cramped stacked look.
        private const float H = 400f;

        private UIPanel m_container;
        private UILabel m_nameLabel;
        private UILabel m_speedLabel;
        private UILabel m_accelLabel;
        private UILabel m_brakeLabel;
        private UILabel m_turnLabel;
        private UILabel m_springsLabel;
        private UILabel m_dampersLabel;
        private UILabel m_leanLabel;
        private UILabel m_nodLabel;
        private UILabel m_kmhLabel;

        private UITextField m_maxSpeed;
        private UITextField m_acceleration;
        private UITextField m_braking;
        private UITextField m_turning;
        private UITextField m_springs;
        private UITextField m_dampers;
        private UITextField m_lean;
        private UITextField m_nod;

        private UICheckBox m_useColors;
        private UICheckBox m_enabled;
        private UICheckBox m_syncConsist;
        private UIColorField m_color0;
        private UIColorField m_color1;
        private UIColorField m_color2;
        private UIColorField m_color3;
        // v1.0.21 — visible colour swatches behind each field. Even if the
        // UIColorField template cannot be cloned on this game build, all four
        // boxes stay visible (and the hex fields remain editable).
        private UISprite m_swatch0;
        private UISprite m_swatch1;
        private UISprite m_swatch2;
        private UISprite m_swatch3;
        private UITextField m_hex0;
        private UITextField m_hex1;
        private UITextField m_hex2;
        private UITextField m_hex3;
        private UIButton m_restore;
        private UIButton m_follow;
        private UIButton m_removeType;

        // Per-parameter sliders (kept in lock-step with the text fields).
        private UISlider m_sliderSpeed;
        private UISlider m_sliderAccel;
        private UISlider m_sliderBraking;
        private UISlider m_sliderTurning;
        private UISlider m_sliderSprings;
        private UISlider m_sliderDampers;
        private UISlider m_sliderLean;
        private UISlider m_sliderNod;
        private bool _sliderSyncing;

        private VehicleOption m_options;
        private bool m_initialized;

        private readonly List<KeyValuePair<UILabel, string>> _labels =
            new List<KeyValuePair<UILabel, string>>();

        // Long translations must not collide with the neighbouring parameter
        // label. FitLabel only shrinks, so keep each label's designed scale
        // here and restore it before re-fitting after a language switch.
        private class LabelFit
        {
            public UILabel label;
            public float maxWidth;
            public float baseScale;
        }
        private readonly List<LabelFit> _labelFits = new List<LabelFit>();

        // Tooltips on text fields / sliders must be refreshed on language
        // change too — otherwise the "acceleration/braking" hints stay in the
        // language that was active when the panel was first built (Chinese).
        private readonly List<KeyValuePair<UIComponent, string>> _tooltipRefs =
            new List<KeyValuePair<UIComponent, string>>();

        // Per-parameter binding used for type-specific wording (flight/water/
        // rail) and for greying out parameters that do not apply to the
        // selected vehicle (e.g. aircraft have no suspension lean/nod).
        private class ParamBinding
        {
            public UILabel label;
            public UITextField field;
            public UISlider slider;
            public TuningMask mask;
            public string key;
            public string tipKey;       // default tooltip key for this parameter
            public float labelScale;
            public float labelMaxWidth;
        }
        private readonly List<ParamBinding> _paramBindings = new List<ParamBinding>();

        public VehicleOption options { get { return m_options; } }

        private bool _built;

        public override void Start()
        {
            base.Start();
            EnsureBuilt();
        }

        /// <summary>
        /// Build synchronously the first time it is needed. The main panel
        /// selects the first row while constructing the list, i.e. before
        /// Unity has run this component's Start(), so relying on Start() alone
        /// left the right-hand panel empty.
        /// </summary>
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
                Debug.LogError("[RVM] option panel build failed: " + e);
            }
        }

        private TuningMainPanel Main
        {
            get { return parent as TuningMainPanel; }
        }

        private void Build()
        {
            width = W;
            height = H;
            canFocus = true;
            isInteractive = true;
            isVisible = false;

            m_container = AddUIComponent<UIPanel>();
            m_container.backgroundSprite = "UnlockingPanel";
            m_container.width = W - 10f;
            m_container.height = H - 75f;
            m_container.relativePosition = new Vector3(5f, 0f);

            // v1.0.14: fields moved down 3px from the labels and rows 2-4
            // shifted down so each field's slider has clear air above the
            // next label. Purely positional — no AVO value logic touched.
            // --- row 1: max speed ---
            m_speedLabel = AddLabel("tuningMaxSpeed", 15f, 12f, 0.8f, 130f);
            m_maxSpeed = CreateField(m_container, 15f, 36f, 75f, 5, "ttTuningSpeedValue");
            m_kmhLabel = m_container.AddUIComponent<UILabel>();
            m_kmhLabel.text = SpeedUnitText();
            m_kmhLabel.textScale = 0.8f;
            m_kmhLabel.textColor = new Color32(220, 220, 225, 255);
            m_kmhLabel.relativePosition = new Vector3(95f, 41f);

            // --- row 1: acceleration / braking / turning ---
            m_accelLabel = AddLabel("tuningAccel", 160f, 11f, 0.7f, 65f);
            m_acceleration = CreateField(m_container, 160f, 36f, 60f, 6, "ttTuningAccel");
            m_brakeLabel = AddLabel("tuningBraking", 230f, 11f, 0.7f, 65f);
            m_braking = CreateField(m_container, 230f, 36f, 60f, 6, "ttTuningBraking");
            m_turnLabel = AddLabel("tuningTurning", 300f, 11f, 0.7f, 75f);
            m_turning = CreateField(m_container, 300f, 36f, 60f, 6, "ttTuningTurning");

            // --- row 2: springs / dampers / lean / nod ---
            m_springsLabel = AddLabel("tuningSprings", 15f, 76f, 0.8f, 65f);
            m_springs = CreateField(m_container, 15f, 97f, 60f, 6, "ttTuningSprings");
            m_dampersLabel = AddLabel("tuningDampers", 85f, 76f, 0.8f, 70f);
            m_dampers = CreateField(m_container, 85f, 97f, 60f, 6, "ttTuningDampers");
            m_leanLabel = AddLabel("tuningLean", 160f, 76f, 0.8f, 65f);
            m_lean = CreateField(m_container, 160f, 97f, 60f, 6, "ttTuningLean");
            m_nodLabel = AddLabel("tuningNod", 230f, 76f, 0.8f, 140f);
            m_nod = CreateField(m_container, 230f, 97f, 60f, 6, "ttTuningNod");

            // --- row 3: colour variations ---
            m_useColors = UIUtils.CreateCheckBox(m_container);
            m_useColors.text = L.Get("tuningUseColor");
            m_useColors.width = W - 40f;
            m_useColors.isChecked = true;
            m_useColors.relativePosition = new Vector3(15f, 138f);
            m_useColors.tooltip = L.Get("ttTuningUseColor");
            m_useColors.eventCheckChanged += OnCheckChanged;

            m_color0 = MakeColorField("RVM-color0", 35f, 157f);
            m_hex0 = MakeHexField(80f, 159f);
            m_color1 = MakeColorField("RVM-color1", 35f, 182f);
            m_hex1 = MakeHexField(80f, 184f);
            m_color2 = MakeColorField("RVM-color2", 182f, 157f);
            m_hex2 = MakeHexField(225f, 159f);
            m_color3 = MakeColorField("RVM-color3", 182f, 182f);
            m_hex3 = MakeHexField(225f, 184f);

            // v1.0.21 — fallback swatches. Created AFTER the fields but forced
            // to a lower zOrder so a successfully-cloned UIColorField still
            // sits on top and stays clickable; where the field is null, the
            // swatch is simply visible. Four boxes are guaranteed either way.
            m_swatch0 = MakeSwatch(35f, 157f, m_color0);
            m_swatch1 = MakeSwatch(35f, 182f, m_color1);
            m_swatch2 = MakeSwatch(182f, 157f, m_color2);
            m_swatch3 = MakeSwatch(182f, 182f, m_color3);
            Debug.Log("[RVM] colour fields created: " +
                CountColorFields() + "/4");

            // --- row 4: enabled ---
            m_enabled = UIUtils.CreateCheckBox(m_container);
            m_enabled.text = L.Get("tuningEnabled");
            m_enabled.width = 250f;
            m_enabled.isChecked = true;
            m_enabled.relativePosition = new Vector3(15f, 217f);
            m_enabled.tooltip = L.Get("ttTuningEnabled");
            m_enabled.eventCheckChanged += OnCheckChanged;

            // --- delete vehicles (AVO feature) ---
            m_removeType = UIUtils.CreateButton(m_container);
            m_removeType.text = L.Get("tuningRemoveType");
            m_removeType.width = 360f;
            m_removeType.relativePosition = new Vector3(15f, 244f);
            m_removeType.tooltip = L.Get("ttTuningRemoveType");
            m_removeType.eventClicked += delegate
            {
                if (m_options == null) return;
                VehicleTuningManager.ClearVehicles(m_options);
            };

            // v1.0.17: AVO-style "apply to whole consist". Visible only for
            // engines that actually have coupled carriages. Checked by default
            // so v1.0.16 behaviour (engine edit -> all cars) is preserved.
            m_syncConsist = UIUtils.CreateCheckBox(m_container);
            m_syncConsist.text = L.Get("tuningSyncConsist");
            m_syncConsist.width = 360f;
            m_syncConsist.isChecked = ModSettings.applyToConsist;
            m_syncConsist.relativePosition = new Vector3(15f, 268f);
            m_syncConsist.tooltip = L.Get("ttTuningSyncConsist");
            m_syncConsist.eventCheckChanged += delegate(UIComponent c, bool state)
            {
                // Show() writes isChecked programmatically; ignore that echo.
                if (!m_initialized) return;
                ModSettings.applyToConsist = state;
                ModSettings.Save();
                // Turning it on should immediately bring the selected consist
                // in line with its engine, just like AVO's checkbox.
                if (state && m_options != null) m_options.SyncTrailers();
            };

            // "Delete ALL vehicles" was deliberately moved to the F6 settings
            // panel: it is a global debug action, not a per-vehicle parameter.

            // --- vehicle name + restore (v1.0.16) ---
            // The bottom name is now fully localised (category + translated
            // brand/model/agency words), which makes it much longer in Chinese
            // and other languages. Give it a tall, word-wrapping box and move
            // the whole row up so nothing is clipped. Restore button moves up
            // with it (user asked it was sitting too low).
            m_nameLabel = AddUIComponent<UILabel>();
            m_nameLabel.textScale = 0.8f;
            m_nameLabel.textColor = new Color32(235, 235, 240, 255);
            m_nameLabel.autoSize = false;
            m_nameLabel.size = new Vector2(238f, 60f);
            m_nameLabel.wordWrap = true;
            m_nameLabel.verticalAlignment = UIVerticalAlignment.Top;
            // v1.0.17: shifted down 8px to clear the new consist checkbox.
            m_nameLabel.relativePosition = new Vector3(10f, H - 100f);

            // "Follow this vehicle" sits directly above Restore. One click
            // picks a random live instance of the selected type and the game
            // camera follows it; clicking again picks another one. There is
            // deliberately no stop button - moving the camera clears the
            // follow target through the game's own mechanics.
            m_follow = UIUtils.CreateButton(this);
            m_follow.text = L.Get("tuningFollowBtn");
            // Wider for long translated labels (e.g. "Restore this vehicle"):
            // left edge 250 leaves 2px after the name label (right edge 248),
            // right edge 384 leaves 6px before the panel edge (W=390).
            m_follow.width = 136f;
            m_follow.height = 26f;
            m_follow.relativePosition = new Vector3(250f, H - 112f);
            m_follow.tooltip = L.Get("ttTuningFollowBtn");
            m_follow.eventClicked += delegate
            {
                TuningMainPanel main = Main;
                if (main != null) main.FollowRandomVehicle();
            };

            m_restore = UIUtils.CreateButton(this);
            m_restore.text = L.Get("tuningRestore");
            m_restore.width = 136f;
            m_restore.relativePosition = new Vector3(250f, H - 84f);
            m_restore.tooltip = L.Get("ttTuningRestore");
            m_restore.eventClicked += delegate
            {
                if (m_options == null) return;
                try
                {
                    VehicleTuningManager.RestoreDefaults(m_options);
                    Show(m_options);
                    TuningMainPanel main = Main;
                    if (main != null) main.RefreshList();
                }
                catch (Exception e) { Debug.LogWarning("[RVM] restore vehicle failed: " + e.Message); }
            };

            // Typing = red "unsaved"; Enter = green "saved". Show() assigns
            // field.text with m_initialized = false, so its programmatic
            // writes cannot trigger the red state by accident.
            BindEditState(m_maxSpeed);
            BindEditState(m_acceleration);
            BindEditState(m_braking);
            BindEditState(m_turning);
            BindEditState(m_springs);
            BindEditState(m_dampers);
            BindEditState(m_lean);
            BindEditState(m_nod);

            // Enter commits the value but does NOT turn the note green here:
            // per the new rule any edit shows red until 5s of inactivity pass.
            m_maxSpeed.eventTextSubmitted += delegate(UIComponent c, string t) { SubmitSpeed(t); };
            m_acceleration.eventTextSubmitted += delegate(UIComponent c, string t) { SubmitFloat(t, m_acceleration, FieldId.Accel); };
            m_braking.eventTextSubmitted += delegate(UIComponent c, string t) { SubmitFloat(t, m_braking, FieldId.Braking); };
            m_turning.eventTextSubmitted += delegate(UIComponent c, string t) { SubmitFloat(t, m_turning, FieldId.Turning); };
            m_springs.eventTextSubmitted += delegate(UIComponent c, string t) { SubmitFloat(t, m_springs, FieldId.Springs); };
            m_dampers.eventTextSubmitted += delegate(UIComponent c, string t) { SubmitFloat(t, m_dampers, FieldId.Dampers); };
            m_lean.eventTextSubmitted += delegate(UIComponent c, string t) { SubmitFloat(t, m_lean, FieldId.Lean); };
            m_nod.eventTextSubmitted += delegate(UIComponent c, string t) { SubmitFloat(t, m_nod, FieldId.Nod); };

            if (m_color0 != null) m_color0.eventSelectedColorChanged += delegate { ApplyColorChange(); };
            if (m_color1 != null) m_color1.eventSelectedColorChanged += delegate { ApplyColorChange(); };
            if (m_color2 != null) m_color2.eventSelectedColorChanged += delegate { ApplyColorChange(); };
            if (m_color3 != null) m_color3.eventSelectedColorChanged += delegate { ApplyColorChange(); };
            BindEditState(m_hex0);
            BindEditState(m_hex1);
            BindEditState(m_hex2);
            BindEditState(m_hex3);
            if (m_hex0 != null) m_hex0.eventTextSubmitted += delegate(UIComponent c, string t) { OnHexSubmitted(); };
            if (m_hex1 != null) m_hex1.eventTextSubmitted += delegate(UIComponent c, string t) { OnHexSubmitted(); };
            if (m_hex2 != null) m_hex2.eventTextSubmitted += delegate(UIComponent c, string t) { OnHexSubmitted(); };
            if (m_hex3 != null) m_hex3.eventTextSubmitted += delegate(UIComponent c, string t) { OnHexSubmitted(); };

            // AVO behaviour: hovering a colour swatch / its hex field
            // recolours the 3D preview on the spot, so you can see each
            // livery before picking it. Leaving restores colour 0 (the
            // colour AVO uses for the default preview).
            BindColorHover(m_color0);
            BindColorHover(m_color1);
            BindColorHover(m_color2);
            BindColorHover(m_color3);
            BindHexHover(m_hex0, 0);
            BindHexHover(m_hex1, 1);
            BindHexHover(m_hex2, 2);
            BindHexHover(m_hex3, 3);

            // --- sliders (one under each numeric field, same width/position) ---
            // Sliders sit in the small vertical gap under each input box so the
            // existing AVO layout, the colour swatches and the buttons are
            // untouched. Each is a self-contained strip with anchor None and
            // clipChildren, so it cannot swallow clicks meant for other UI.
            m_sliderSpeed = AddSlider(m_maxSpeed, 1f, DisplayMax, 1f, "ttTuningSpeedValue");
            m_sliderAccel = AddSlider(m_acceleration, 0.1f, 10f, 0.1f, "ttTuningAccel");
            m_sliderBraking = AddSlider(m_braking, 0.1f, 10f, 0.1f, "ttTuningBraking");
            m_sliderTurning = AddSlider(m_turning, 0.01f, 20f, 0.01f, "ttTuningTurning");
            m_sliderSprings = AddSlider(m_springs, 0.1f, 2f, 0.01f, "ttTuningSprings");
            m_sliderDampers = AddSlider(m_dampers, 0.1f, 2f, 0.01f, "ttTuningDampers");
            m_sliderLean = AddSlider(m_lean, 0f, 2f, 0.01f, "ttTuningLean");
            m_sliderNod = AddSlider(m_nod, 0f, 2f, 0.01f, "ttTuningNod");

            BindParams();
            FitOptionLabels();
        }

        /// <summary>
        /// Bind each parameter label to its field, slider, TuningMask and
        /// localisation key. Used to swap in type-specific wording and to grey
        /// out parameters that are meaningless for the selected vehicle type.
        /// </summary>
        private void BindParams()
        {
            _paramBindings.Add(new ParamBinding {
                label = m_speedLabel, field = m_maxSpeed, slider = m_sliderSpeed,
                mask = TuningMask.Speed, key = "tuningMaxSpeed", tipKey = "ttTuningSpeedValue", labelScale = 0.8f, labelMaxWidth = 130f });
            _paramBindings.Add(new ParamBinding {
                label = m_accelLabel, field = m_acceleration, slider = m_sliderAccel,
                mask = TuningMask.Acceleration, key = "tuningAccel", tipKey = "ttTuningAccel", labelScale = 0.7f, labelMaxWidth = 65f });
            _paramBindings.Add(new ParamBinding {
                label = m_brakeLabel, field = m_braking, slider = m_sliderBraking,
                mask = TuningMask.Braking, key = "tuningBraking", tipKey = "ttTuningBraking", labelScale = 0.7f, labelMaxWidth = 65f });
            _paramBindings.Add(new ParamBinding {
                label = m_turnLabel, field = m_turning, slider = m_sliderTurning,
                mask = TuningMask.Turning, key = "tuningTurning", tipKey = "ttTuningTurning", labelScale = 0.7f, labelMaxWidth = 75f });
            _paramBindings.Add(new ParamBinding {
                label = m_springsLabel, field = m_springs, slider = m_sliderSprings,
                mask = TuningMask.Springs, key = "tuningSprings", tipKey = "ttTuningSprings", labelScale = 0.8f, labelMaxWidth = 65f });
            _paramBindings.Add(new ParamBinding {
                label = m_dampersLabel, field = m_dampers, slider = m_sliderDampers,
                mask = TuningMask.Dampers, key = "tuningDampers", tipKey = "ttTuningDampers", labelScale = 0.8f, labelMaxWidth = 70f });
            _paramBindings.Add(new ParamBinding {
                label = m_leanLabel, field = m_lean, slider = m_sliderLean,
                mask = TuningMask.Lean, key = "tuningLean", tipKey = "ttTuningLean", labelScale = 0.8f, labelMaxWidth = 65f });
            _paramBindings.Add(new ParamBinding {
                label = m_nodLabel, field = m_nod, slider = m_sliderNod,
                mask = TuningMask.Nod, key = "tuningNod", tipKey = "ttTuningNod", labelScale = 0.8f, labelMaxWidth = 140f });
        }

        /// <summary>
        /// Create a compact slider directly beneath an existing text field.
        ///
        /// The old version cloned "OptionsSliderTemplate" and then forced the
        /// row/slider down to 9px. The template's fill and thumb are real
        /// sprites taller than that strip, so clipChildren cut most of them
        /// away — which is exactly why the handle looked hidden and the max
        /// speed track was unreadable. Build a minimal slider instead: the
        /// game draws the track from backgroundSprite and repositions
        /// thumbObject / fillIndicatorObject itself, so giving it explicit
        /// sprites with known colours makes every part visible at 12px.
        /// Nothing outside this 12px strip is touched.
        /// </summary>
        private UISlider AddSlider(UITextField field, float min, float max, float step, string tooltipKey)
        {
            if (field == null) return null;
            try
            {
                UIPanel row = m_container.AddUIComponent<UIPanel>();
                row.width = field.width;
                row.height = 11f;
                // v1.0.14: +22 (was +20) leaves a small visual gap between
                // the input box and its slider, per the user's request.
                row.relativePosition = new Vector3(
                    field.relativePosition.x, field.relativePosition.y + 22f);
                row.clipChildren = true;
                row.isInteractive = true;
                row.canFocus = false;
                // No tooltip on the slider row: a hover hint there popped up
                // over the value/input above and covered it. The hint lives on
                // the input field only (see CreateField / ApplyParamType).

                UITextureAtlas atlas = UIUtils.GetAtlas("Ingame");
                UISlider s = row.AddUIComponent<UISlider>();
                s.atlas = atlas;
                s.backgroundSprite = "GenericPanel";
                s.autoSize = false;
                // Inset the track by half the thumb width so the white handle
                // stays complete at both ends. The previous full-width track
                // let row.clipChildren cut the thumb in half at min/max.
                const float inset = 4f;
                s.size = new Vector2(field.width - inset * 2f, 10f);
                s.relativePosition = new Vector3(inset, 1f);
                s.color = new Color32(26, 28, 32, 255); // near-black track
                s.canFocus = false;
                s.isInteractive = true;
                s.minValue = min;
                s.maxValue = max;
                s.stepSize = step;

                // UISlider.UpdateValueIndicators() sets the fill's size and
                // relative position and calls set_fillAmount/set_fillDirection
                // on it, so the fill MUST be a UISprite. The thumb only needs
                // to be a UIComponent; a 6x12 white sprite reads clearly.
                UISprite fill = s.AddUIComponent<UISprite>();
                fill.atlas = atlas;
                fill.spriteName = "GenericPanel";
                // No blue fill: keep the whole track dark so the white thumb
                // is the only highlight. A barely-visible lighter grey still
                // shows how far the value has been dragged.
                fill.color = new Color32(70, 76, 88, 255);
                fill.isInteractive = false;
                fill.zOrder = 0;
                s.fillIndicatorObject = fill;
                s.fillMode = UIFillMode.Fill;
                s.fillPadding = new RectOffset(1, 1, 2, 2);

                UISprite thumb = s.AddUIComponent<UISprite>();
                thumb.atlas = atlas;
                thumb.spriteName = "GenericPanel";
                thumb.size = new Vector2(6f, 12f);
                thumb.color = new Color32(255, 255, 255, 255);
                thumb.isInteractive = false;
                thumb.zOrder = 1;
                s.thumbObject = thumb;
                // No tooltip on the slider itself — hover hints are shown only
                // on the numeric input field, so dragging the slider never
                // covers the parameter value with a popup.

                // UISlider exposes only eventValueChanged. Mouse down/up are
                // the closest thing to "drag start / drag end", so use them
                // for the title-bar red -> green save state.
                s.eventMouseDown += delegate(UIComponent c, UIMouseEventParameter p)
                {
                    if (!_sliderSyncing && m_initialized) MarkUnsaved();
                };
                // Releasing the mouse no longer turns the note green directly;
                // the shared 5s idle timer in TuningMainPanel does that.
                s.eventValueChanged += delegate(UIComponent c, float v)
                {
                    if (_sliderSyncing) return;
                    if (m_initialized) MarkUnsaved();
                    SliderChanged(field, v);
                };
                return s;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] slider setup failed: " + e.Message);
                return null;
            }
        }

        private void BindColorHover(UIColorField field)
        {
            if (field == null) return;
            field.eventMouseEnter += delegate(UIComponent c, UIMouseEventParameter p)
            {
                PreviewHoverColor(field.selectedColor);
            };
            field.eventMouseLeave += delegate(UIComponent c, UIMouseEventParameter p)
            {
                RestorePreviewColor();
            };
        }

        private void BindHexHover(UITextField field, int index)
        {
            if (field == null) return;
            field.eventMouseEnter += delegate(UIComponent c, UIMouseEventParameter p)
            {
                PreviewHoverColor(HexColor(index));
            };
            field.eventMouseLeave += delegate(UIComponent c, UIMouseEventParameter p)
            {
                RestorePreviewColor();
            };
        }

        private Color HexColor(int index)
        {
            if (m_options == null) return Color.white;
            if (index == 0) return m_options.color0;
            if (index == 1) return m_options.color1;
            if (index == 2) return m_options.color2;
            if (index == 3) return m_options.color3;
            return Color.white;
        }

        private void PreviewHoverColor(Color color)
        {
            TuningMainPanel main = Main;
            if (main != null) main.ChangePreviewColor(color);
        }

        private void RestorePreviewColor()
        {
            if (m_options == null) return;
            TuningMainPanel main = Main;
            if (main != null) main.ChangePreviewColor(m_options.color0);
        }

        // ------------------------------------------------------------------
        // Construction helpers
        // ------------------------------------------------------------------

        private UILabel AddLabel(string key, float x, float y, float scale, float maxWidth)
        {
            UILabel l = AddUIComponent<UILabel>();
            l.text = L.Get(key);
            l.textScale = scale;
            l.textColor = new Color32(220, 220, 225, 255);
            l.relativePosition = new Vector3(x, y);
            _labels.Add(new KeyValuePair<UILabel, string>(l, key));
            _labelFits.Add(new LabelFit { label = l, maxWidth = maxWidth, baseScale = scale });
            return l;
        }

        private void FitOptionLabels()
        {
            for (int i = 0; i < _labelFits.Count; i++)
            {
                LabelFit f = _labelFits[i];
                if (f.label == null) continue;
                f.label.textScale = f.baseScale;
                UIUtils.FitLabel(f.label, f.maxWidth, 0.55f);
            }
        }

        /// <summary>
        /// Apply type-specific wording, validity AND tooltip for the selected
        /// vehicle. Parameters that do not apply (e.g. lean/nod on aircraft,
        /// springs on ships) are greyed out and disabled, like AVO. Their stored
        /// values are left intact — only the UI is disabled.
        ///
        /// v1.2.0: a disabled parameter now explains WHY it is greyed out
        /// ("not effective for this vehicle") instead of showing the normal
        /// hint, so players don't think the parameter is broken. Type-specific
        /// terms (cruise speed / approach brake / pitch ...) get their own
        /// matching tooltip, so the explanation follows the term that is shown.
        /// </summary>
        private void ApplyParamType(VCategory cat)
        {
            Color32 normal = new Color32(220, 220, 225, 255);
            Color32 dim = new Color32(112, 114, 120, 255);
            TuningMask mask = VehicleCategorizer.GetMask(cat);
            for (int i = 0; i < _paramBindings.Count; i++)
            {
                ParamBinding b = _paramBindings[i];
                if (b.label == null) continue;
                bool valid = (mask & b.mask) != 0;

                // Type-specific term in every language; falls back to the
                // original key for generic vehicles.
                b.label.text = VehicleCategorizer.ParamLabel(cat, b.mask, b.key);
                b.label.textScale = b.labelScale;
                UIUtils.FitLabel(b.label, b.labelMaxWidth, 0.55f);
                b.label.textColor = valid ? normal : dim;

                if (b.field != null) b.field.isEnabled = valid;
                if (b.slider != null) b.slider.isEnabled = valid;

                // Tooltip: invalid -> "no effect for this vehicle"; valid ->
                // type-specific explanation if the term was swapped, else the
                // normal hint. Shown on the numeric input field ONLY — the
                // slider and its row carry no tooltip so a hover popup never
                // covers the parameter value or the input above it.
                string tipKey = valid
                    ? VehicleCategorizer.ParamTipKey(cat, b.mask, b.tipKey)
                    : "ttParamInvalid";
                string tip = L.Get(tipKey);
                if (b.field != null) b.field.tooltip = tip;
            }
        }

        private UITextField CreateField(UIComponent parent, float x, float y, float w, int maxLen, string tooltipKey)
        {
            UITextField f = UIUtils.CreateTextField(parent);
            f.width = w;
            f.maxLength = maxLen;
            f.relativePosition = new Vector3(x, y);
            if (!string.IsNullOrEmpty(tooltipKey))
            {
                f.tooltip = L.Get(tooltipKey);
                _tooltipRefs.Add(new KeyValuePair<UIComponent, string>(f, tooltipKey));
            }
            return f;
        }

        private UIColorField MakeColorField(string name, float x, float y)
        {
            try
            {
                UIColorField f = UIUtils.CreateColorField(m_container);
                if (f == null) return null;
                f.name = name;
                f.popupTopmostRoot = false;
                f.size = new Vector2(40f, 26f);
                f.relativePosition = new Vector3(x, y);
                return f;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] colour field unavailable: " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// v1.0.21 — a plain colour swatch shown at a colour-field slot. When a
        /// real UIColorField exists it is drawn on top; otherwise this swatch
        /// guarantees the box is visible. Kept one zOrder below the field.
        /// </summary>
        private UISprite MakeSwatch(float x, float y, UIColorField field)
        {
            try
            {
                UISprite s = m_container.AddUIComponent<UISprite>();
                s.atlas = UIUtils.GetAtlas("Ingame");
                s.spriteName = "GenericPanel";
                s.size = new Vector2(36f, 22f);
                s.relativePosition = new Vector3(x + 2f, y + 2f);
                s.color = Color.white;
                s.isInteractive = false;
                s.zOrder = field != null ? field.zOrder - 1 : -1;
                return s;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] colour swatch failed: " + e.Message);
                return null;
            }
        }

        private int CountColorFields()
        {
            int n = 0;
            if (m_color0 != null) n++;
            if (m_color1 != null) n++;
            if (m_color2 != null) n++;
            if (m_color3 != null) n++;
            return n;
        }

        private void SyncSwatches()
        {
            if (m_options == null) return;
            try
            {
                if (m_swatch0 != null) m_swatch0.color = (Color)m_options.color0;
                if (m_swatch1 != null) m_swatch1.color = (Color)m_options.color1;
                if (m_swatch2 != null) m_swatch2.color = (Color)m_options.color2;
                if (m_swatch3 != null) m_swatch3.color = (Color)m_options.color3;
            }
            catch { }
        }

        private UITextField MakeHexField(float x, float y)
        {
            try
            {
                UITextField f = UIUtils.CreateTextField(m_container);
                f.width = 90f;
                f.maxLength = 6;
                f.relativePosition = new Vector3(x, y);
                return f;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] hex field unavailable: " + e.Message);
                return null;
            }
        }

        // ------------------------------------------------------------------
        // Show values  (AVO UIOptionPanel.Show)
        // ------------------------------------------------------------------

        /// <summary>
        /// Bottom-row name: localised category + fully translated vehicle name
        /// (v1.0.16). The dictionary now covers brands, models, agencies and
        /// rail terms, so workshop names like "2011 LAPD Ford Crown Victoria"
        /// become "警车 · 2011 洛杉矶警局 福特 皇冠维多利亚" in Chinese. The label
        /// word-wraps, so only a generous safety cap is applied.
        /// </summary>
        private static string LocalizedName(VehicleOption options)
        {
            if (options == null) return string.Empty;
            string raw = options.displayName ?? string.Empty;
            string name = VehicleNameLocalizer.Localize(raw);
            string cat = null;
            try { cat = TuningMainPanel.CategoryName(options.category); }
            catch { }
            string result = string.IsNullOrEmpty(cat)
                ? name
                : cat + " · " + name;
            if (result.Length > 90) result = result.Substring(0, 88) + "...";
            return result;
        }

        public void Show(VehicleOption options)
        {
            EnsureBuilt();
            m_initialized = false;
            m_options = options;
            if (options == null || options.prefab == null || m_container == null)
            {
                isVisible = false;
                return;
            }
            isVisible = true;

            // v1.0.14: the bottom name row now ALWAYS shows the active
            // language. v1.0.13 only ran a word-for-word dictionary over the
            // display name, so a workshop name such as "Tesla Model S 2016"
            // had no matching words and stayed English — that is why the
            // user saw "no translation". Prefix the localised category (警车 /
            // 救护车 / 公交车 …) and then the translated name, so at least one
            // clearly localised token is guaranteed. The LEFT list is intact.
            m_nameLabel.text = LocalizedName(options);

            RefreshSpeedUnit();
            m_maxSpeed.text = FormatSpeed(options.maxSpeed);
            m_acceleration.text = Fmt(options.acceleration);
            m_braking.text = Fmt(options.braking);
            m_turning.text = Fmt(options.turning);
            m_springs.text = Fmt(options.springs);
            m_dampers.text = Fmt(options.dampers);
            m_lean.text = Fmt(options.leanMultiplier);
            m_nod.text = Fmt(options.nodMultiplier);

            if (m_useColors != null) m_useColors.isChecked = options.useColorVariations;
            if (m_enabled != null) m_enabled.isChecked = options.enabled;
            // v1.0.17: only engines with carriages need this switch.
            if (m_syncConsist != null)
            {
                m_syncConsist.isVisible = options.HasTrailers;
                m_syncConsist.isChecked = ModSettings.applyToConsist;
            }

            if (m_color0 != null) m_color0.selectedColor = options.color0;
            if (m_color1 != null) m_color1.selectedColor = options.color1;
            if (m_color2 != null) m_color2.selectedColor = options.color2;
            if (m_color3 != null) m_color3.selectedColor = options.color3;
            if (m_hex0 != null) m_hex0.text = options.color0.ToString();
            if (m_hex1 != null) m_hex1.text = options.color1.ToString();
            if (m_hex2 != null) m_hex2.text = options.color2.ToString();
            if (m_hex3 != null) m_hex3.text = options.color3.ToString();
            SyncSwatches();

            // v1.0.21 — the checkbox no longer hinges on a single field; the
            // four swatches exist even when UIColorField cloning is unavailable.
            if (m_useColors != null) m_useColors.isVisible = true;

            TuningMainPanel main = Main;
            if (main != null) main.ChangePreviewColor(options.color0);

            ApplyParamType(options.category);
            SyncSliders();

            m_initialized = true;
        }

        /// <summary>Set each slider to match its field without firing its event.</summary>
        private void SyncSliders()
        {
            _sliderSyncing = true;
            try
            {
                SetSlider(m_sliderSpeed, m_maxSpeed.text);
                SetSlider(m_sliderAccel, m_acceleration.text);
                SetSlider(m_sliderBraking, m_braking.text);
                SetSlider(m_sliderTurning, m_turning.text);
                SetSlider(m_sliderSprings, m_springs.text);
                SetSlider(m_sliderDampers, m_dampers.text);
                SetSlider(m_sliderLean, m_lean.text);
                SetSlider(m_sliderNod, m_nod.text);
            }
            catch { }
            _sliderSyncing = false;
        }

        private void SetSlider(UISlider s, string text)
        {
            if (s == null) return;
            float v;
            if (!TryParse(text, out v)) return;
            if (v < s.minValue) v = s.minValue;
            if (v > s.maxValue) v = s.maxValue;
            s.value = v;
        }

        // ------------------------------------------------------------------
        // Write values
        // ------------------------------------------------------------------

        private enum FieldId { Accel, Braking, Turning, Springs, Dampers, Lean, Nod }

        /// <summary>
        /// Slider moved: write the value into the matching text field and reuse
        /// the exact same submit path as typing, so validation / save / list
        /// refresh behave identically.
        /// </summary>
        private void SliderChanged(UITextField field, float value)
        {
            if (_sliderSyncing || !m_initialized || m_options == null || field == null) return;
            field.text = Fmt(value);
            if (field == m_maxSpeed) { SubmitSpeed(field.text); return; }
            FieldId id;
            if (field == m_acceleration) id = FieldId.Accel;
            else if (field == m_braking) id = FieldId.Braking;
            else if (field == m_turning) id = FieldId.Turning;
            else if (field == m_springs) id = FieldId.Springs;
            else if (field == m_dampers) id = FieldId.Dampers;
            else if (field == m_lean) id = FieldId.Lean;
            else if (field == m_nod) id = FieldId.Nod;
            else return;
            SubmitFloat(field.text, field, id);
        }

        private static string Fmt(float v)
        {
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private static bool TryParse(string text, out float value)
        {
            return float.TryParse((text ?? string.Empty).Replace(',', '.'),
                NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private void SubmitSpeed(string text)
        {
            if (!m_initialized || m_options == null) return;
            float v;
            if (!TryParse(text, out v) || v <= 0f) { Show(m_options); return; }
            m_initialized = false;
            m_options.maxSpeed = v / DisplayFactor;
            MarkChanged();
            m_initialized = true;
        }

        private void SubmitFloat(string text, UITextField field, FieldId id)
        {
            if (!m_initialized || m_options == null) return;
            float v;
            if (!TryParse(text, out v)) { Show(m_options); return; }
            m_initialized = false;
            switch (id)
            {
                case FieldId.Accel: m_options.acceleration = v; break;
                case FieldId.Braking: m_options.braking = v; break;
                case FieldId.Turning: m_options.turning = v; break;
                case FieldId.Springs: m_options.springs = v; break;
                case FieldId.Dampers: m_options.dampers = v; break;
                case FieldId.Lean: m_options.leanMultiplier = v; break;
                case FieldId.Nod: m_options.nodMultiplier = v; break;
            }
            MarkChanged();
            m_initialized = true;
        }

        private void OnCheckChanged(UIComponent component, bool state)
        {
            if (!m_initialized || m_options == null) return;
            m_initialized = false;
            if (component == m_enabled)
            {
                m_options.enabled = state;
            }
            else if (component == m_useColors)
            {
                m_options.useColorVariations = state;
                TuningMainPanel main = Main;
                if (main != null) main.ChangePreviewColor(m_options.color0);
            }
            MarkChanged();
            m_initialized = true;
        }

        private void ApplyColorChange()
        {
            if (!m_initialized || m_options == null) return;
            m_initialized = false;
            if (m_color0 != null) m_options.color0 = m_color0.selectedColor;
            if (m_color1 != null) m_options.color1 = m_color1.selectedColor;
            if (m_color2 != null) m_options.color2 = m_color2.selectedColor;
            if (m_color3 != null) m_options.color3 = m_color3.selectedColor;
            if (m_hex0 != null) m_hex0.text = m_options.color0.ToString();
            if (m_hex1 != null) m_hex1.text = m_options.color1.ToString();
            if (m_hex2 != null) m_hex2.text = m_options.color2.ToString();
            if (m_hex3 != null) m_hex3.text = m_options.color3.ToString();
            SyncSwatches();
            TuningMainPanel main = Main;
            if (main != null) main.ChangePreviewColor(m_options.color0);
            MarkChanged();
            m_initialized = true;
        }

        private void OnHexSubmitted()
        {
            if (!m_initialized || m_options == null) return;
            m_initialized = false;
            m_options.color0 = new RvmHexColor { Value = m_hex0 == null ? null : m_hex0.text };
            m_options.color1 = new RvmHexColor { Value = m_hex1 == null ? null : m_hex1.text };
            m_options.color2 = new RvmHexColor { Value = m_hex2 == null ? null : m_hex2.text };
            m_options.color3 = new RvmHexColor { Value = m_hex3 == null ? null : m_hex3.text };
            if (m_hex0 != null) m_hex0.text = m_options.color0.ToString();
            if (m_hex1 != null) m_hex1.text = m_options.color1.ToString();
            if (m_hex2 != null) m_hex2.text = m_options.color2.ToString();
            if (m_hex3 != null) m_hex3.text = m_options.color3.ToString();
            if (m_color0 != null) m_color0.selectedColor = m_options.color0;
            if (m_color1 != null) m_color1.selectedColor = m_options.color1;
            if (m_color2 != null) m_color2.selectedColor = m_options.color2;
            if (m_color3 != null) m_color3.selectedColor = m_options.color3;
            SyncSwatches();
            TuningMainPanel main = Main;
            if (main != null) main.ChangePreviewColor(m_options.color0);
            MarkChanged();
            m_initialized = true;
        }

        private void MarkChanged()
        {
            VehicleTuningManager.MarkDirty();
            // No disk write on every edit. The old SaveIfDirty() here rewrote
            // the whole XML on each slider tick, which made dragging stutter.
            // Data is flushed once, when the window is actually closed.
            // Red now means "dirty in memory", green after 5s idle is only a
            // visual cue — neither touches the file.
            MarkUnsaved();
            TuningMainPanel main = Main;
            if (main != null) main.RefreshList();
        }

        /// <summary>User is typing/dragging: title note turns red "unsaved".</summary>
        private void BindEditState(UITextField field)
        {
            if (field == null) return;
            field.eventTextChanged += delegate(UIComponent c, string t)
            {
                if (m_initialized) MarkUnsaved();
            };
        }

        private void MarkUnsaved()
        {
            TuningMainPanel main = Main;
            if (main != null) main.SetSaveState(1);
        }

        private void MarkSaved()
        {
            TuningMainPanel main = Main;
            if (main != null) main.SetSaveState(2);
        }

        // ------------------------------------------------------------------
        // Language
        // ------------------------------------------------------------------

        /// <summary>
        /// Speed unit changed in settings. Only the displayed number/label and
        /// the slider range change; m_options.maxSpeed (m/s) is untouched.
        /// </summary>
        public void RefreshSpeedUnit()
        {
            try
            {
                if (m_kmhLabel != null) m_kmhLabel.text = SpeedUnitText();
                if (m_sliderSpeed != null)
                {
                    m_sliderSpeed.minValue = 1f;
                    m_sliderSpeed.maxValue = DisplayMax;
                    m_sliderSpeed.stepSize = 1f;
                    if (m_options != null) SetSlider(m_sliderSpeed, FormatSpeed(m_options.maxSpeed));
                }
                if (m_maxSpeed != null && m_options != null && !m_maxSpeed.hasFocus)
                    m_maxSpeed.text = FormatSpeed(m_options.maxSpeed);
            }
            catch { }
        }

        public void RefreshLanguage()
        {
            try
            {
                RefreshSpeedUnit();
                for (int i = 0; i < _labels.Count; i++)
                    if (_labels[i].Key != null) _labels[i].Key.text = L.Get(_labels[i].Value);
                // v1.0.14: re-translate the bottom vehicle name on language switch.
                if (m_nameLabel != null && m_options != null)
                    m_nameLabel.text = LocalizedName(m_options);
                FitOptionLabels();
                // Parameter field / slider tooltips were created once with the
                // language active at build time; rebind the generic ones first.
                // ApplyParamType runs AFTER this and overwrites the 8 parameter
                // tooltips with their type-specific / "invalid" wording — that
                // order matters, otherwise the generic pass would erase them.
                for (int i = 0; i < _tooltipRefs.Count; i++)
                    if (_tooltipRefs[i].Key != null)
                        _tooltipRefs[i].Key.tooltip = L.Get(_tooltipRefs[i].Value);
                // Re-apply type-specific wording + tooltip after the generic
                // label/tooltip pass so aircraft/ships/rail keep their own term
                // and explanation in every language.
                if (m_options != null) ApplyParamType(m_options.category);
                if (m_useColors != null)
                {
                    m_useColors.text = L.Get("tuningUseColor");
                    m_useColors.tooltip = L.Get("ttTuningUseColor");
                    if (m_useColors.label != null)
                    {
                        m_useColors.label.textScale = 0.8f;
                        UIUtils.FitLabel(m_useColors.label, 300f, 0.6f);
                    }
                }
                if (m_enabled != null)
                {
                    m_enabled.text = L.Get("tuningEnabled");
                    m_enabled.tooltip = L.Get("ttTuningEnabled");
                    if (m_enabled.label != null)
                    {
                        m_enabled.label.textScale = 0.8f;
                        UIUtils.FitLabel(m_enabled.label, 230f, 0.6f);
                    }
                }
                if (m_syncConsist != null)
                {
                    m_syncConsist.text = L.Get("tuningSyncConsist");
                    m_syncConsist.tooltip = L.Get("ttTuningSyncConsist");
                    if (m_syncConsist.label != null)
                    {
                        m_syncConsist.label.textScale = 0.8f;
                        UIUtils.FitLabel(m_syncConsist.label, 330f, 0.6f);
                    }
                }
                if (m_follow != null)
                {
                    m_follow.text = L.Get("tuningFollowBtn");
                    m_follow.tooltip = L.Get("ttTuningFollowBtn");
                }
                if (m_restore != null)
                {
                    m_restore.text = L.Get("tuningRestore");
                    m_restore.tooltip = L.Get("ttTuningRestore");
                }
                if (m_removeType != null)
                {
                    m_removeType.text = L.Get("tuningRemoveType");
                    m_removeType.tooltip = L.Get("ttTuningRemoveType");
                }
            }
            catch { }
        }
    }
}
