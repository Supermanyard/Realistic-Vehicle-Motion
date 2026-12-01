using System;
using System.IO;
using System.Xml.Serialization;
using ColossalFramework.Globalization;
using UnityEngine;

namespace SmoothTurn
{
    [Serializable]
    public class SettingsData
    {
        public bool pathSmoothing = true;
        public float laneSpreadFactor = 3f;
        public bool mergeYield = true;
        public bool headingSmoothing = true;
        public int headingLevel = 1;
        public float maxDegreesPerFrame = 0.8f;
        public float maxLagDegrees = 7f;
        public bool detailedLogging = false;
        // Debug-only: exports vehicle positions to CSV every 3 seconds.
        // Default OFF. Enabling it walks all vehicles and writes to disk
        // repeatedly, so it can reduce FPS — never leave it on by default.
        public bool positionExport = false;
        // v1.2.0: periodic log maintenance (auto-delete old debug files and
        // rotate/trim them). Default ON keeps the safe bounded behaviour.
        // Turn OFF only for testing: logs are then never deleted or rotated,
        // they just keep accumulating (old configs keep the true default).
        public bool logMaintenance = true;
        // 0 = km/h (default), 1 = mph. Display-only: never changes prefab values.
        public int speedUnit = 0;
        public int language = 0;
        public int bumpLevel = 1; // 0=off, 1=weak, 2=medium, 3=strong
        // Heavy / trailer lane-merge profile: 0=off, 1=low, 2=medium, 3=high.
        // Default medium. Old configs (missing element) deserialize to 0, so
        // we normalise to a safe default of 2 after load below.
        public int heavyMergeLevel = 2;
        // Emergency vehicles cap = posted road limit * this percent.
        // 100 = exactly the limit, 125 = 25% over (default), up to 250.
        public int emergencyOverspeedPercent = 125;
        // v1.0.19: per-driver random reaction time when a stopped vehicle
        // starts moving again (green light, queue ahead clearing).
        public bool driverReaction = true;
        // Upper bound of the random delay in seconds. Range 0.4 - 2.5.
        public float reactionMaxSeconds = 1.2f;
    public bool uiTransparent = true;
    public bool showToolbarButton = true;
    // v1.0.17: when checked, editing an engine's physics also writes the
    // same values to every carriage in that train/metro consist (AVO's
    // "sync trailers" option). Default true preserves v1.0.16 behaviour;
    // configs written before v1.0.17 simply keep this initializer.
    public bool applyToConsist = true;
    // v1.0.16: which vehicle-preset generation has been auto-applied.
        // When VehicleTuningManager loads with a lower generation it applies
        // every preset once, saves, then stamps this value. Old configs read
        // 0, so they get the new presets automatically on first launch.
        public int appliedPresetGeneration = 0;
        // Performance preset: 0 = custom, 1 = low, 2 = medium (recommended),
        // 3 = high. Old configs (missing element) deserialize to 0, so on load
        // we detect the absence and keep the user's existing individual toggles
        // untouched until they deliberately pick a preset.
        public int performancePreset = 0;
        public string lastSeenVersion = "";
        // Separate marker for the changelog popup, decoupled from the mod
        // version so the popup can be shown again for a specific release
        // even if the version string has not changed. Defaults to empty,
        // which makes old configs show the popup exactly once.
        public string lastSeenChangelog = "";
    }

    public static class ModSettings
    {
        private static readonly string ConfigPath = Path.Combine(
            Application.persistentDataPath, "RealisticVehicleMotionConfig.xml");
        // One-time migration: keep existing players' settings from the old
        // Smooth Turn name. The old file is never deleted or overwritten.
        private static readonly string LegacyConfigPath = Path.Combine(
            Application.persistentDataPath, "SmoothTurnConfig.xml");

        /// <summary>Raised after settings are saved so every open UI can re-sync.</summary>
        public static event Action Changed;

        /// <summary>True when at least one feature is enabled and its patch is installed.</summary>
        public static bool ModActive
        {
            get
            {
                bool patched = PathPatcher.IsPatched || TurnPatcher.IsPatched ||
                               MergeYieldPatcher.IsPatched || EmergencySpeedPatcher.IsPatched ||
                               DriverReactionPatcher.IsPatched;
                bool feature = pathSmoothing || mergeYield || headingSmoothing ||
                               driverReaction;
                return patched && feature;
            }
        }

        public static void NotifyChanged()
        {
            try { if (Changed != null) Changed(); }
            catch (Exception e) { Debug.LogWarning("[RVM] settings sync failed: " + e.Message); }
        }

        public static bool pathSmoothing = true;
        public static float laneSpreadFactor = 3f;
        public static bool mergeYield = true;
        // Kept only so the dormant, never-loaded EmergencyYieldPatcher.cs
        // still compiles. The feature itself is removed and unpatched.
        public static bool emergencyYield = false;
        public static bool headingSmoothing = true;
        public static int headingLevel = 1;
        public static float maxDegreesPerFrame = 0.8f;
        public static float maxLagDegrees = 7f;
        public static bool detailedLogging = false;
        // Debug-only throttle-based position export. Default OFF; see comment
        // on SettingsData.positionExport for the performance warning.
        public static bool positionExport = false;
        // Periodic log maintenance. Default ON = auto-delete old debug files
        // and rotate them within fixed slots. OFF = never delete/rotate; logs
        // accumulate indefinitely (for long-run testing only).
        public static bool logMaintenance = true;
        // 0 = km/h (default), 1 = mph. Display-only; prefab values stay km/h.
        public static int speedUnit = 0;
        public static int language = 0;
        public static int bumpLevel = 1; // 0=off, 1=weak, 2=medium, 3=strong
        // Heavy / trailer lane-merge profile: 0=off, 1=low, 2=medium, 3=high.
        public static int heavyMergeLevel = 2;
        // Emergency cap = posted road limit * this percent (100-250, default 125).
        public static int emergencyOverspeedPercent = 125;
        // v1.0.19: random per-vehicle start delay. Default ON; old configs
        // deserialize to the field initializers above.
        public static bool driverReaction = true;
        public static float reactionMaxSeconds = 1.2f;
        public static bool uiTransparent = true;
        public static bool showToolbarButton = true;
        // v1.0.17: AVO-style "apply to whole consist" switch.
        public static bool applyToConsist = true;
        public static int appliedPresetGeneration = 0;
        // 0 = custom, 1 = low, 2 = medium, 3 = high
        public static int performancePreset = 0;
        public static string lastSeenVersion = "";
        public static string lastSeenChangelog = "";

        public static bool loaded = false;

        public static void Load()
        {
            try
            {
                if (!File.Exists(ConfigPath) && File.Exists(LegacyConfigPath))
                {
                    File.Copy(LegacyConfigPath, ConfigPath, true);
                    Debug.Log("[RVM] Migrated legacy SmoothTurnConfig.xml to RealisticVehicleMotionConfig.xml (old file kept).");
                }
                if (File.Exists(ConfigPath))
                {
                    XmlSerializer ser = new XmlSerializer(typeof(SettingsData));
                    using (FileStream fs = new FileStream(ConfigPath, FileMode.Open, FileAccess.Read))
                    {
                        SettingsData d = (SettingsData)ser.Deserialize(fs);
                        pathSmoothing = d.pathSmoothing;
                        laneSpreadFactor = Mathf.Clamp(d.laneSpreadFactor, 1f, 6f);
                        mergeYield = d.mergeYield;
                        headingSmoothing = d.headingSmoothing;
                        headingLevel = Mathf.Clamp(d.headingLevel, 0, 2);
                        detailedLogging = d.detailedLogging;
                        positionExport = d.positionExport; // legacy configs default to false
                        // Legacy configs lack this element -> the SettingsData
                        // field initializer (true) is kept, i.e. maintenance on.
                        logMaintenance = d.logMaintenance;
                        speedUnit = Mathf.Clamp(d.speedUnit, 0, 1); // old configs keep km/h
                        language = Mathf.Clamp(d.language, 0, 9);
                        bumpLevel = Mathf.Clamp(d.bumpLevel, 0, 3);
                        // Old configs have no <heavyMergeLevel>: XmlSerializer
                        // keeps the field initializer (2 = medium), which is
                        // exactly the intended safe default.
                        heavyMergeLevel = Mathf.Clamp(d.heavyMergeLevel, 0, 3);
                        // Old configs lack this field -> initializer 125 stays.
                        emergencyOverspeedPercent = Mathf.Clamp(d.emergencyOverspeedPercent, 100, 250);
                        // Missing elements in old configs keep the initializer
                        // values (true / 1.2s), i.e. the new behaviour is on.
                        driverReaction = d.driverReaction;
                        reactionMaxSeconds = Mathf.Clamp(d.reactionMaxSeconds, 0.4f, 2.5f);
                        uiTransparent = d.uiTransparent;
                        showToolbarButton = d.showToolbarButton;
                        applyToConsist = d.applyToConsist;
                        appliedPresetGeneration = d.appliedPresetGeneration;
                        // Missing element -> initializer 0 (custom): keep the
                        // player's existing individual toggles untouched.
                        performancePreset = Mathf.Clamp(d.performancePreset, 0, 3);
                        lastSeenVersion = d.lastSeenVersion ?? "";
                        lastSeenChangelog = d.lastSeenChangelog ?? "";
                    }
                }
                ApplyHeadingLevel();
                // Read-only diagnostic: this mod NEVER writes the game's
                // locale. Logging both values makes it obvious if the game
                // itself is starting in English while this mod is Chinese.
                string gameLocale = "unknown";
                try { gameLocale = LocaleManager.instance.language ?? "unknown"; }
                catch { }
                Debug.Log("[RVM] Language check: game locale=" + gameLocale +
                          ", mod preference=" + language +
                          " (mod never changes the game language)");
                Debug.Log("[RVM] Settings loaded: path=" + pathSmoothing +
                          " factor=" + laneSpreadFactor.ToString("F1") +
                          " mergeYield=" + mergeYield +
                          " heading=" + headingSmoothing +
                          " level=" + headingLevel +
                          " lang=" + language +
                          " diag=" + detailedLogging +
                          " posExport=" + positionExport +
                          " speedUnit=" + (speedUnit == 1 ? "mph" : "km/h") +
                          " heavyMerge=" + heavyMergeLevel +
                          " driverReaction=" + driverReaction +
                          " reactMax=" + reactionMaxSeconds.ToString("F1") + "s");
                L.Init();
                Diagnostics.OnConfigLoaded();
                loaded = true;
                // Only clean up after the config is loaded, so a player who
                // turned maintenance OFF is respected on the very first run.
                // OnEnabled() calls Cleanup() earlier, while loaded is false;
                // that call becomes a no-op (see LogRetention.Cleanup).
                LogRetention.Cleanup();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] Config load failed, using defaults: " + e.Message);
            }
        }

        public static void Save()
        {
            try
            {
                SettingsData d = new SettingsData();
                d.pathSmoothing = pathSmoothing;
                d.laneSpreadFactor = laneSpreadFactor;
                d.mergeYield = mergeYield;
                d.headingSmoothing = headingSmoothing;
                d.headingLevel = headingLevel;
                d.maxDegreesPerFrame = maxDegreesPerFrame;
                d.maxLagDegrees = maxLagDegrees;
                d.detailedLogging = detailedLogging;
                d.positionExport = positionExport;
                d.logMaintenance = logMaintenance;
                d.speedUnit = speedUnit;
                d.language = language;
                d.bumpLevel = bumpLevel;
                d.heavyMergeLevel = heavyMergeLevel;
                d.emergencyOverspeedPercent = emergencyOverspeedPercent;
                d.driverReaction = driverReaction;
                d.reactionMaxSeconds = reactionMaxSeconds;
                d.uiTransparent = uiTransparent;
                d.showToolbarButton = showToolbarButton;
                d.applyToConsist = applyToConsist;
                d.appliedPresetGeneration = appliedPresetGeneration;
                d.performancePreset = performancePreset;
                d.lastSeenVersion = lastSeenVersion;
                d.lastSeenChangelog = lastSeenChangelog;
                XmlSerializer ser = new XmlSerializer(typeof(SettingsData));
                using (FileStream fs = new FileStream(ConfigPath, FileMode.Create, FileAccess.Write))
                {
                    ser.Serialize(fs, d);
                }
                NotifyChanged();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] Config save failed: " + e.Message);
            }
        }

        /// <summary>
        /// Map the 3-level heading preset to raw degree values.
        ///   0 = Low  (subtle,         0.3 deg/frame, 4 deg lag)
        ///   1 = Med  (recommended,    0.8 deg/frame, 7 deg lag)
        ///   2 = High (noticeable,     1.5 deg/frame, 10 deg lag)
        /// </summary>
        public static void ApplyHeadingLevel()
        {
            switch (headingLevel)
            {
                case 0: maxDegreesPerFrame = 0.3f; maxLagDegrees = 4f;  break;
                case 2: maxDegreesPerFrame = 1.5f; maxLagDegrees = 10f; break;
                default: maxDegreesPerFrame = 0.8f; maxLagDegrees = 7f; break;
            }
        }

        /// <summary>
        /// One-click performance preset:
        ///   LOW    (1): only smooth lane changes; every other feature OFF.
        ///   MEDIUM (2): all features ON, every value at its recommended level.
        ///   HIGH   (3): all features ON, every selectable value at its maximum
        ///                (bump, heavy merge, driver reaction, lane spread,
        ///                heading). Emergency speed cap is left untouched.
        /// Diagnostics (detailedLogging / positionExport) are debug-only file
        /// writers and stay out of every preset.
        /// </summary>
        public static void ApplyPerformancePreset(int preset)
        {
            performancePreset = Mathf.Clamp(preset, 0, 3);
            if (performancePreset == 0) return; // custom: leave toggles as-is

            if (performancePreset == 1)
            {
                // Low — only smooth lane changes, everything else OFF.
                pathSmoothing = true;
                mergeYield = false;
                headingSmoothing = false;
                driverReaction = false;
                bumpLevel = 0;
                headingLevel = 0;
                heavyMergeLevel = 0;
                laneSpreadFactor = 3f;
                reactionMaxSeconds = 1.2f;
            }
            else if (performancePreset == 2)
            {
                // Medium — all features ON, everything at recommended values.
                pathSmoothing = true;
                mergeYield = true;
                headingSmoothing = true;
                driverReaction = true;
                bumpLevel = 1;
                headingLevel = 1;
                heavyMergeLevel = 2;
                laneSpreadFactor = 3f;
                reactionMaxSeconds = 1.2f;
            }
            else
            {
                // High — all features ON, every selectable value at maximum.
                // Emergency speed cap (emergencyOverspeedPercent) is NOT changed.
                pathSmoothing = true;
                mergeYield = true;
                headingSmoothing = true;
                driverReaction = true;
                bumpLevel = 3;
                headingLevel = 2;
                heavyMergeLevel = 3;
                laneSpreadFactor = 6f;
                reactionMaxSeconds = 2.5f;
            }

            ApplyHeadingLevel();
            // Debug file writers are never part of a performance preset.
            detailedLogging = false;
            positionExport = false;
        }
    }
}
