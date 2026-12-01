using System;
using System.Reflection;
using ICities;
using CitiesHarmony.API;
using ColossalFramework;
using ColossalFramework.UI;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Realistic Vehicle Motion - smoother lane changes and vehicle
    /// behaviour for Cities: Skylines.
    /// </summary>
    public class SmoothTurnMod : IUserMod
    {
        public string Name
        {
            get { return "Realistic Vehicle Motion " + ModInfo.Version; }
        }

        public string Description
        {
            get { return L.Get("modDesc"); }
        }

        // UI control references.
        private static UIDropDown _langDrop;
        private static UILabel _langLabel;
        private static UIDropDown _speedUnitDrop;
        private static UILabel _speedUnitLabel;
        private static UICheckBox _pathCheck;
        private static UICheckBox _yieldCheck;
        private static UISlider _factorSlider;
        private static UILabel _factorLabel;
        private static UICheckBox _headingCheck;
        private static UIDropDown _headingDrop;
        private static UILabel _headingLevelLabel;
        private static UICheckBox _diagCheck;
        private static UICheckBox _positionExportCheck;
        private static UICheckBox _transparentCheck;
        private static UICheckBox _toolbarCheck;
        private static UIDropDown _bumpDrop;
        private static UILabel _bumpLabel;
        private static UIButton _tuningButton;
        private static UIButton _resetButton;

        // Group title labels (found via parent traversal for language refresh).
        private static UILabel _mainGroupLabel;
        private static UILabel _auxGroupLabel;

        private static bool _syncing;
        private static bool _syncSubscribed;

        public void OnEnabled()
        {
            HarmonyHelper.EnsureHarmonyInstalled();
            // Safe, idempotent: removes only our own debug files older than 2 days.
            LogRetention.Cleanup();
        }

        public void OnSettingsUI(UIHelperBase helper)
        {
            ModSettings.Load();

            // ---- Main group ----
            UIHelperBase group = helper.AddGroup(L.Get("groupMain"));
            group.AddSpace(6);

            string[] langOptions = new string[]
            {
                L.Get("langAuto"), "中文", "English", "Español", "Français",
                "Deutsch", "Русский", "日本語", "Suomi", "繁體中文"
            };
            _langDrop = group.AddDropdown(
                L.Get("langLabel"),
                langOptions,
                ModSettings.language,
                delegate(int idx)
                {
                    if (_syncing) return;
                    L.SetLanguage(idx);
                    ModSettings.Save();
                }) as UIDropDown;
            if (_langDrop != null)
            {
                _langLabel = FindRowLabel(_langDrop);
                _langDrop.tooltip = L.Get("ttLang");
                _mainGroupLabel = FindGroupLabel(_langDrop);
            }

            group.AddSpace(10);

            _speedUnitDrop = group.AddDropdown(
                L.Get("speedUnitLabel"),
                new string[] { L.Get("speedUnitLongKm"), L.Get("speedUnitLongMph") },
                ModSettings.speedUnit,
                delegate(int idx)
                {
                    if (_syncing) return;
                    ModSettings.speedUnit = idx;
                    ModSettings.Save();
                    VehicleTuningPanel.RefreshSpeedUnit();
                }) as UIDropDown;
            if (_speedUnitDrop != null)
            {
                _speedUnitLabel = FindRowLabel(_speedUnitDrop);
                _speedUnitDrop.tooltip = L.Get("ttSpeedUnit");
            }

            group.AddSpace(10);

            _pathCheck = group.AddCheckbox(
                L.Get("pathCheck"),
                ModSettings.pathSmoothing,
                delegate(bool val)
                {
                    if (_syncing) return;
                    ModSettings.pathSmoothing = val;
                    ModSettings.Save();
                }) as UICheckBox;
            if (_pathCheck != null) _pathCheck.tooltip = L.Get("ttPath");

            group.AddSpace(8);

            _yieldCheck = group.AddCheckbox(
                L.Get("yieldCheck"),
                ModSettings.mergeYield,
                delegate(bool val)
                {
                    if (_syncing) return;
                    ModSettings.mergeYield = val;
                    ModSettings.Save();
                }) as UICheckBox;
            if (_yieldCheck != null) _yieldCheck.tooltip = L.Get("ttYield");

            group.AddSpace(8);

            object factorObj = group.AddSlider(
                L.Get("factorLabel"),
                1f, 6f, 1f,
                ModSettings.laneSpreadFactor,
                delegate(float val)
                {
                    if (_syncing) return;
                    ModSettings.laneSpreadFactor = Mathf.Round(val);
                    ModSettings.Save();
                });
            _factorSlider = factorObj as UISlider;
            if (_factorSlider != null)
            {
                _factorLabel = FindRowLabel(_factorSlider);
                _factorSlider.eventValueChanged += delegate(UIComponent c, float v)
                {
                    UpdateFactorDisplay(v);
                };
                _factorSlider.tooltip = L.Get("ttFactor");
                UpdateFactorDisplay(_factorSlider.value);
            }

            group.AddSpace(14);

            // ---- Advanced group ----
            UIHelperBase aux = helper.AddGroup(L.Get("groupAux"));
            aux.AddSpace(6);

            _headingCheck = aux.AddCheckbox(
                L.Get("headingCheck"),
                ModSettings.headingSmoothing,
                delegate(bool val)
                {
                    if (_syncing) return;
                    ModSettings.headingSmoothing = val;
                    ModSettings.Save();
                }) as UICheckBox;
            if (_headingCheck != null)
            {
                _headingCheck.tooltip = L.Get("ttHeading");
                _auxGroupLabel = FindGroupLabel(_headingCheck);
            }

            aux.AddSpace(8);

            string[] lvlOptions = new string[]
            {
                L.Get("headingLow"), L.Get("headingMed"), L.Get("headingHigh")
            };
            _headingDrop = aux.AddDropdown(
                L.Get("headingLevelLabel"),
                lvlOptions,
                ModSettings.headingLevel,
                delegate(int idx)
                {
                    if (_syncing) return;
                    ModSettings.headingLevel = idx;
                    ModSettings.ApplyHeadingLevel();
                    ModSettings.Save();
                }) as UIDropDown;
            if (_headingDrop != null)
            {
                _headingLevelLabel = FindRowLabel(_headingDrop);
                _headingDrop.tooltip = L.Get("ttHeadingLevel");
            }

            aux.AddSpace(10);

            _bumpDrop = aux.AddDropdown(
                L.Get("bumpLabel"),
                new string[] { L.Get("bumpOff"), L.Get("bumpWeak"), L.Get("bumpMedium"), L.Get("bumpStrong") },
                ModSettings.bumpLevel,
                delegate(int idx)
                {
                    if (_syncing) return;
                    ModSettings.bumpLevel = idx;
                    ModSettings.Save();
                }) as UIDropDown;
            if (_bumpDrop != null)
            {
                _bumpLabel = FindRowLabel(_bumpDrop);
                _bumpDrop.tooltip = L.Get("ttBump");
            }

            aux.AddSpace(10);

            _transparentCheck = aux.AddCheckbox(
                L.Get("transparencyCheck"),
                ModSettings.uiTransparent,
                delegate(bool val)
                {
                    if (_syncing) return;
                    ModSettings.uiTransparent = val;
                    GlassStyle.SetTransparent(val);
                    ModSettings.Save();
                }) as UICheckBox;
            if (_transparentCheck != null) _transparentCheck.tooltip = L.Get("ttTransparency");

            aux.AddSpace(8);

            _toolbarCheck = aux.AddCheckbox(
                L.Get("toolbarCheck"),
                ModSettings.showToolbarButton,
                delegate(bool val)
                {
                    if (_syncing) return;
                    ModSettings.showToolbarButton = val;
                    MainToolbarButton.SetEnabled(val);
                    ModSettings.Save();
                }) as UICheckBox;
            if (_toolbarCheck != null) _toolbarCheck.tooltip = L.Get("ttToolbar");

            aux.AddSpace(10);

            _tuningButton = aux.AddButton(
                L.Get("tuningBtn"),
                delegate() { VehicleTuningPanel.Open(); }) as UIButton;
            if (_tuningButton != null) _tuningButton.tooltip = L.Get("ttTuning");

            aux.AddSpace(10);

            _diagCheck = aux.AddCheckbox(
                L.Get("diagCheck"),
                ModSettings.detailedLogging,
                delegate(bool val)
                {
                    if (_syncing) return;
                    ModSettings.detailedLogging = val;
                    ModSettings.Save();
                }) as UICheckBox;
            if (_diagCheck != null) _diagCheck.tooltip = L.Get("ttDiag");

            aux.AddSpace(8);

            // Debug-only position CSV export. OFF by default; the tooltip
            // must warn about the disk/CPU cost before anyone enables it.
            _positionExportCheck = aux.AddCheckbox(
                L.Get("positionExportCheck"),
                ModSettings.positionExport,
                delegate(bool val)
                {
                    if (_syncing) return;
                    ModSettings.positionExport = val;
                    ModSettings.Save();
                    PositionExporter.Refresh();
                }) as UICheckBox;
            if (_positionExportCheck != null) _positionExportCheck.tooltip = L.Get("ttPositionExport");

            aux.AddSpace(12);

            _resetButton = aux.AddButton(
                L.Get("resetBtn"),
                delegate() { ResetToDefaults(); }) as UIButton;

            L.LanguageChanged -= RefreshTexts; // avoid duplicate subscriptions
            L.LanguageChanged += RefreshTexts;
            if (!_syncSubscribed)
            {
                ModSettings.Changed += OnSettingsChanged;
                _syncSubscribed = true;
            }
        }

        /// <summary>Keep Content Manager controls in step with the F6 panel.</summary>
        private static void OnSettingsChanged()
        {
            try
            {
                if (_syncing) return;
                _syncing = true;
                RefreshTexts();
                if (_pathCheck != null) _pathCheck.isChecked = ModSettings.pathSmoothing;
                if (_yieldCheck != null) _yieldCheck.isChecked = ModSettings.mergeYield;
                if (_headingCheck != null) _headingCheck.isChecked = ModSettings.headingSmoothing;
                if (_diagCheck != null) _diagCheck.isChecked = ModSettings.detailedLogging;
                if (_positionExportCheck != null) _positionExportCheck.isChecked = ModSettings.positionExport;
                if (_transparentCheck != null) _transparentCheck.isChecked = ModSettings.uiTransparent;
                if (_toolbarCheck != null) _toolbarCheck.isChecked = ModSettings.showToolbarButton;
                if (_factorSlider != null) _factorSlider.value = ModSettings.laneSpreadFactor;
                if (_headingDrop != null) _headingDrop.selectedIndex = ModSettings.headingLevel;
                if (_bumpDrop != null) _bumpDrop.selectedIndex = ModSettings.bumpLevel;
                if (_speedUnitDrop != null) _speedUnitDrop.selectedIndex = ModSettings.speedUnit;
                if (_langDrop != null) _langDrop.selectedIndex = ModSettings.language;
                _syncing = false;
            }
            catch (Exception e)
            {
                _syncing = false;
                Debug.LogWarning("[RVM] content-manager sync failed: " + e.Message);
            }
        }

        /// <summary>Find the UILabel that UIHelper placed next to a row control.</summary>
        private static UILabel FindRowLabel(UIComponent comp)
        {
            try
            {
                UIComponent row = comp.parent;
                if (row == null) return null;
                for (int i = 0; i < row.childCount; i++)
                {
                    UILabel lbl = row.components[i] as UILabel;
                    if (lbl != null) return lbl;
                }
            }
            catch { }
            return null;
        }

        /// <summary>
        /// Walk up from a control to find the group panel, then return its
        /// title UILabel (the first UILabel child that is not a row label).
        /// This lets us refresh group titles on language switch.
        /// </summary>
        private static UILabel FindGroupLabel(UIComponent comp)
        {
            try
            {
                UIComponent p = comp.parent;
                while (p != null)
                {
                    // A group panel typically has a UILabel as its first child
                    // and multiple row panels after it.
                    if (p.childCount > 1)
                    {
                        UILabel lbl = p.components[0] as UILabel;
                        if (lbl != null && lbl.parent == p) return lbl;
                    }
                    p = p.parent;
                }
            }
            catch { }
            return null;
        }

        private static void UpdateFactorDisplay(float v)
        {
            string s = Mathf.Round(v).ToString("0");
            if (_factorLabel != null) _factorLabel.suffix = "  " + s + (L.IsChinese ? " 倍" : "x");
        }

        /// <summary>Re-apply every label, tooltip and dropdown item after a language switch.</summary>
        private static void RefreshTexts()
        {
            try
            {
                // Group titles
                if (_mainGroupLabel != null) _mainGroupLabel.text = L.Get("groupMain");
                if (_auxGroupLabel != null) _auxGroupLabel.text = L.Get("groupAux");

                // Checkboxes
                if (_pathCheck != null && _pathCheck.label != null)
                {
                    _pathCheck.label.text = L.Get("pathCheck");
                    _pathCheck.tooltip = L.Get("ttPath");
                }
                if (_yieldCheck != null && _yieldCheck.label != null)
                {
                    _yieldCheck.label.text = L.Get("yieldCheck");
                    _yieldCheck.tooltip = L.Get("ttYield");
                }
                if (_headingCheck != null && _headingCheck.label != null)
                {
                    _headingCheck.label.text = L.Get("headingCheck");
                    _headingCheck.tooltip = L.Get("ttHeading");
                }
                if (_diagCheck != null && _diagCheck.label != null)
                {
                    _diagCheck.label.text = L.Get("diagCheck");
                    _diagCheck.tooltip = L.Get("ttDiag");
                }
                if (_positionExportCheck != null && _positionExportCheck.label != null)
                {
                    _positionExportCheck.label.text = L.Get("positionExportCheck");
                    _positionExportCheck.tooltip = L.Get("ttPositionExport");
                }
                if (_transparentCheck != null && _transparentCheck.label != null)
                {
                    _transparentCheck.label.text = L.Get("transparencyCheck");
                    _transparentCheck.tooltip = L.Get("ttTransparency");
                }
                if (_toolbarCheck != null && _toolbarCheck.label != null)
                {
                    _toolbarCheck.label.text = L.Get("toolbarCheck");
                    _toolbarCheck.tooltip = L.Get("ttToolbar");
                }

                // Button
                if (_resetButton != null) _resetButton.text = L.Get("resetBtn");

                // Slider + its label
                if (_factorLabel != null) _factorLabel.text = L.Get("factorLabel");
                if (_factorSlider != null)
                {
                    _factorSlider.tooltip = L.Get("ttFactor");
                    UpdateFactorDisplay(_factorSlider.value);
                }

                // Language dropdown
                if (_langLabel != null) _langLabel.text = L.Get("langLabel");
                if (_langDrop != null)
                {
                    string[] items = _langDrop.items;
                    if (items != null && items.Length > 0)
                    {
                        items[0] = L.Get("langAuto");
                        _langDrop.items = items;
                    }
                    _langDrop.tooltip = L.Get("ttLang");
                }

                // Speed unit dropdown (display only)
                if (_speedUnitLabel != null) _speedUnitLabel.text = L.Get("speedUnitLabel");
                if (_speedUnitDrop != null)
                {
                    int sel = _speedUnitDrop.selectedIndex;
                    _speedUnitDrop.items = new string[] { L.Get("speedUnitLongKm"), L.Get("speedUnitLongMph") };
                    _speedUnitDrop.selectedIndex = sel;
                    _speedUnitDrop.tooltip = L.Get("ttSpeedUnit");
                }

                // Heading dropdown
                if (_headingLevelLabel != null) _headingLevelLabel.text = L.Get("headingLevelLabel");
                if (_headingDrop != null)
                {
                    int sel = _headingDrop.selectedIndex;
                    _headingDrop.items = new string[]
                    {
                        L.Get("headingLow"), L.Get("headingMed"), L.Get("headingHigh")
                    };
                    _headingDrop.selectedIndex = sel;
                    _headingDrop.tooltip = L.Get("ttHeadingLevel");
                }

                // Bump dropdown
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
                if (_bumpLabel != null) _bumpLabel.text = L.Get("bumpLabel");
                if (_tuningButton != null) _tuningButton.text = L.Get("tuningBtn");
                if (_tuningButton != null) _tuningButton.tooltip = L.Get("ttTuning");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] text refresh failed: " + e.Message);
            }
        }

        private static void ResetToDefaults()
        {
            ModSettings.pathSmoothing = true;
            ModSettings.laneSpreadFactor = 3f;
            ModSettings.mergeYield = true;
            ModSettings.headingSmoothing = true;
            ModSettings.headingLevel = 1;
            ModSettings.ApplyHeadingLevel();
            ModSettings.bumpLevel = 1;
            ModSettings.driverReaction = true;
            ModSettings.reactionMaxSeconds = 1.2f;
            ModSettings.speedUnit = 0;
            ModSettings.detailedLogging = false;
            ModSettings.positionExport = false;
            PositionExporter.Refresh();
            VehicleTuningPanel.RefreshSpeedUnit();
            ModSettings.language = 0;
            ModSettings.Save();

            if (_pathCheck != null) _pathCheck.isChecked = true;
            if (_yieldCheck != null) _yieldCheck.isChecked = true;
            if (_headingCheck != null) _headingCheck.isChecked = true;
            if (_headingDrop != null) _headingDrop.selectedIndex = 1;
            if (_bumpDrop != null) _bumpDrop.selectedIndex = 1;
            if (_speedUnitDrop != null) _speedUnitDrop.selectedIndex = 0;
            if (_diagCheck != null) _diagCheck.isChecked = false;
            if (_positionExportCheck != null) _positionExportCheck.isChecked = false;
            if (_factorSlider != null) _factorSlider.value = 3f;
            if (_langDrop != null) _langDrop.selectedIndex = 0;
        }
    }

    /// <summary>
    /// Loading extension: installs Harmony patches and shows the
    /// one-time changelog popup after an update.
    /// </summary>
    public class SmoothTurnLoading : LoadingExtensionBase
    {
        public override void OnCreated(ILoading loading)
        {
            base.OnCreated(loading);
            ModSettings.Load();
            GlassStyle.SetTransparent(ModSettings.uiTransparent);
            if (HarmonyHelper.IsHarmonyInstalled)
            {
                PathPatcher.PatchAll();
                TurnPatcher.PatchAll();
                MergeYieldPatcher.PatchAll();
                EmergencySpeedPatcher.PatchAll();
                DriverReactionPatcher.PatchAll();
                BumpPatcher.PatchAll();
            }
        }

        public override void OnLevelLoaded(LoadMode mode)
        {
            base.OnLevelLoaded(mode);
            if (HarmonyHelper.IsHarmonyInstalled)
            {
                PathPatcher.PatchAll();
                TurnPatcher.PatchAll();
                MergeYieldPatcher.PatchAll();
                EmergencySpeedPatcher.PatchAll();
                DriverReactionPatcher.PatchAll();
                BumpPatcher.PatchAll();
            }
            // Load AVO-compatible vehicle tuning (fields applied to prefabs).
            VehicleTuningManager.Load();
            // Main-menu preview may have called Load() while prefab count was 0
            // (and set _loaded). Rescan now that the level's vehicles exist, and
            // refresh the panel if it was left open across the load.
            VehicleTuningPanel.OnLevelLoaded();
            DetectAvoConflict();
            // Debug position export (OFF by default). Start only in a city,
            // never in the main menu where the vehicle buffer is empty.
            if (mode == LoadMode.NewGame || mode == LoadMode.LoadGame ||
                mode == LoadMode.NewGameFromScenario || mode == LoadMode.LoadScenario)
            {
                PositionExporter.Refresh();
            }
            // Register with Unified UI (if installed) — safe no-op otherwise.
            UUIIntegration.TryRegister();
            // Native main-toolbar button (like AVO / Transport Tool).
            MainToolbarButton.TryAdd();
            if (mode == LoadMode.NewGame || mode == LoadMode.LoadGame ||
                mode == LoadMode.NewGameFromScenario || mode == LoadMode.LoadScenario)
            {
                ChangelogPopup.MaybeShow();
            }
        }

        public override void OnLevelUnloading()
        {
            // Stop the debug exporter before the scene is torn down.
            PositionExporter.Detach();
            HeadingTrace.Reset();
            StatsPanel.Close();
            // Persist any per-vehicle tuning changed during this session.
            VehicleTuningPanel.OnLevelUnloading();
            base.OnLevelUnloading();
        }

        /// <summary>
        /// Warn if Advanced Vehicle Options is loaded alongside us: both mods
        /// write the same VehicleInfo fields, so enabling both causes them to
        /// overwrite each other. We still import AVO's config, but the user
        /// should disable the AVO mod itself.
        /// </summary>
        private static void DetectAvoConflict()
        {
            try
            {
                foreach (System.Reflection.Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    string n = a.GetName().Name;
                    if (n == "AdvancedVehicleOptions" || n == "AdvancedVehicleOptionsUID")
                    {
                        Debug.LogWarning("[RVM] Advanced Vehicle Options is active together with Realistic Vehicle Motion. " +
                                         "Both edit the same vehicle fields; please disable AVO to avoid conflicts. " +
                                         "Your AVO settings have been imported.");
                        return;
                    }
                }
            }
            catch { }
        }

        public override void OnReleased()
        {
            PositionExporter.Detach();
            HeadingTrace.Reset();
            StatsPanel.Close();
            TurnPatcher.UnpatchAll();
            PathPatcher.UnpatchAll();
            MergeYieldPatcher.UnpatchAll();
            EmergencySpeedPatcher.UnpatchAll();
            DriverReactionPatcher.UnpatchAll();
            BumpPatcher.UnpatchAll();
            base.OnReleased();
        }
    }
}
