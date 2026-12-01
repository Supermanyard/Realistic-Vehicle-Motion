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
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Xml;
using System.Xml.Schema;
using System.Xml.Serialization;
using ColossalFramework;
using ColossalFramework.Globalization;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Hex colour compatible with AVO's XML (6-digit RRGGBB string).
    /// Ported from AVO HexaColor.cs (IXmlSerializable).
    /// </summary>
    public struct RvmHexColor : IXmlSerializable
    {
        private float r, g, b;

        public string Value
        {
            get { return ToString(); }
            set
            {
                if (value == null) return;
                string s = value.Trim().Replace("#", "");
                if (s.Length != 6) return;
                try
                {
                    r = (float)int.Parse(s.Substring(0, 2), NumberStyles.HexNumber) / 255f;
                    g = (float)int.Parse(s.Substring(2, 2), NumberStyles.HexNumber) / 255f;
                    b = (float)int.Parse(s.Substring(4, 2), NumberStyles.HexNumber) / 255f;
                }
                catch { r = g = b = 0f; }
            }
        }

        public XmlSchema GetSchema() { return null; }
        public void ReadXml(XmlReader reader) { Value = reader.ReadString(); }
        public void WriteXml(XmlWriter writer) { writer.WriteString(ToString()); }

        public override string ToString()
        {
            return ((int)(255f * r)).ToString("X2") +
                   ((int)(255f * g)).ToString("X2") +
                   ((int)(255f * b)).ToString("X2");
        }

        public static implicit operator RvmHexColor(Color c)
        {
            return new RvmHexColor { r = c.r, g = c.g, b = c.b };
        }
        public static implicit operator Color(RvmHexColor c)
        {
            return new Color(c.r, c.g, c.b, 1f);
        }
    }

    /// <summary>One vehicle's persisted settings. Field names/order match AVO exactly.</summary>
    [Serializable]
    public class VehicleData
    {
        public bool oldversion = true;

        [XmlAttribute("name")]
        public string name;

        [DefaultValue(true)] public bool enabled = true;
        [DefaultValue(false)] public bool addBackEngine;
        public float maxSpeed;
        public float acceleration;
        public float braking;
        public float turning;
        public float springs;
        public float dampers;
        public float leanMultiplier;
        public float nodMultiplier;
        [DefaultValue(true)] public bool useColorVariations = true;
        public RvmHexColor color0;
        public RvmHexColor color1;
        public RvmHexColor color2;
        public RvmHexColor color3;
        [DefaultValue(-1)] public int capacity = -1;
        [DefaultValue(-1)] public int specialcapacity = -1;
        [DefaultValue(false)] public bool isLargeVehicle;
        public string classname;

        [XmlIgnore]
        public bool isCustomAsset { get { return name != null && name.Contains("."); } }
    }

    /// <summary>
    /// Root config, using the exact same XML shape as AVO:
    ///   &lt;ArrayOfVehicleOptions&gt;&lt;VehicleOptions name=".."&gt;...
    /// So the user's existing 543KB AdvancedVehicleOptions_VehicleData.xml
    /// deserialises directly with no conversion.
    /// </summary>
    [Serializable]
    [XmlType("ArrayOfVehicleOptions")]
    [XmlRoot("ArrayOfVehicleOptions")]
    public class VehicleTuningConfig
    {
        [XmlElement("VehicleOptions")]
        public VehicleData[] data;
    }

    /// <summary>
    /// Runtime wrapper around a VehicleInfo. All 18 field getters/setters are
    /// verbatim from AVO VehicleOptions.cs. Read/write is pure field assignment
    /// (no Harmony patch), so it works for every vehicle type equally.
    /// </summary>
    public class VehicleOption
    {
        private VehicleInfo m_prefab;

        public VehicleInfo prefab { get { return m_prefab; } }

        public void SetPrefab(VehicleInfo p)
        {
            if (p != null) m_prefab = p;
        }

        public VehicleOption() { }
        public VehicleOption(VehicleInfo p) { SetPrefab(p); }

        public string name
        {
            get { return m_prefab == null ? null : m_prefab.name; }
            set
            {
                if (value == null) return;
                VehicleInfo found = PrefabCollection<VehicleInfo>.FindLoaded(value);
                if (found != null) SetPrefab(found);
            }
        }

        /// <summary>
        /// Steam Workshop file id parsed from a custom asset's prefab name
        /// ("2889359008.2018 Bugatti Chiron_Data" -> "2889359008"). Empty for
        /// vanilla vehicles. Used to show the Steam badge in the list, exactly
        /// like AVO does.
        /// </summary>
        public string steamID
        {
            get
            {
                if (m_prefab == null || m_prefab.name == null) return null;
                int dot = m_prefab.name.IndexOf('.');
                if (dot <= 0) return null;
                string prefix = m_prefab.name.Substring(0, dot);
                for (int i = 0; i < prefix.Length; i++)
                    if (prefix[i] < '0' || prefix[i] > '9') return null;
                return prefix;
            }
        }

        /// <summary>
        /// Human-readable name shown in the tuning panel. Uses the game's own
        /// VEHICLE_TITLE localisation (the same lookup AVO uses). If the asset
        /// has no localised title — typical for workshop vehicles — strip the
        /// leading Steam ID and the trailing "_Data", exactly like AVO does.
        /// Example: "2889359008.2018 Bugatti Chiron_Data" -> "2018 Bugatti Chiron".
        /// </summary>
        public string displayName
        {
            get
            {
                if (m_prefab == null || m_prefab.name == null) return string.Empty;
                string s;
                try { s = Locale.GetUnchecked("VEHICLE_TITLE", m_prefab.name); }
                catch { s = m_prefab.name; }
                if (string.IsNullOrEmpty(s) || s.StartsWith("VEHICLE_TITLE"))
                {
                    s = m_prefab.name;
                    int dot = s.IndexOf('.');
                    if (dot >= 0 && dot < s.Length - 1) s = s.Substring(dot + 1);
                    s = s.Replace("_Data", "");
                }
                s = s.Replace('_', ' ').Trim();
                return string.IsNullOrEmpty(s) ? m_prefab.name : s;
            }
        }

        public bool enabled
        {
            get
            {
                if (m_prefab == null) return false;
                return (int)m_prefab.m_placementStyle > 0;
            }
            set
            {
                if (m_prefab == null || enabled == value) return;
                if (value)
                    m_prefab.m_placementStyle = (ItemClass.Placement)1; // Automatic / in-game spawn
                else
                    m_prefab.m_placementStyle = (ItemClass.Placement)0; // Manual / never spawned
                // Trailers must follow the engine's spawn flag unconditionally
                // (AVO does this outside its applyToConsist / train-only gate):
                // a disabled truck must not still spawn its trailer.
                SyncTrailerPlacement();
                SyncTrailers();
                // HOTFIX: changing m_placementStyle alone does NOT remove the
                // prefab from VehicleManager's cached transfer/spawn pool
                // (m_transferVehicles), which is only rebuilt in AfterDeserialize
                // (level load). The game keeps spawning a disabled vehicle until
                // the next reload. AVO forces a rebuild here; do the same.
                VehicleTuningManager.RefreshSpawnPool();
            }
        }

        public float maxSpeed
        {
            get { return m_prefab == null ? 0f : m_prefab.m_maxSpeed; }
            set { if (m_prefab != null && value > 0f) { m_prefab.m_maxSpeed = value; SyncTrailers(); } }
        }
        public float acceleration
        {
            get { return m_prefab == null ? 0f : m_prefab.m_acceleration; }
            set { if (m_prefab != null && value > 0f) { m_prefab.m_acceleration = value; SyncTrailers(); } }
        }
        public float braking
        {
            get { return m_prefab == null ? 0f : m_prefab.m_braking; }
            set { if (m_prefab != null && value > 0f) { m_prefab.m_braking = value; SyncTrailers(); } }
        }
        public float turning
        {
            get { return m_prefab == null ? 0f : m_prefab.m_turning; }
            set { if (m_prefab != null && value > 0f) { m_prefab.m_turning = value; SyncTrailers(); } }
        }
        public float springs
        {
            get { return m_prefab == null ? 0f : m_prefab.m_springs; }
            set { if (m_prefab != null && value > 0f) { m_prefab.m_springs = value; SyncTrailers(); } }
        }
        public float dampers
        {
            get { return m_prefab == null ? 0f : m_prefab.m_dampers; }
            set { if (m_prefab != null && value > 0f) { m_prefab.m_dampers = value; SyncTrailers(); } }
        }
        public float leanMultiplier
        {
            get { return m_prefab == null ? 0f : m_prefab.m_leanMultiplier; }
            set { if (m_prefab != null) { m_prefab.m_leanMultiplier = value; SyncTrailers(); } }
        }
        public float nodMultiplier
        {
            get { return m_prefab == null ? 0f : m_prefab.m_nodMultiplier; }
            set { if (m_prefab != null) { m_prefab.m_nodMultiplier = value; SyncTrailers(); } }
        }

        public bool useColorVariations
        {
            get { return m_prefab != null && m_prefab.m_useColorVariations; }
            set { if (m_prefab != null) m_prefab.m_useColorVariations = value; }
        }
        public RvmHexColor color0
        {
            get { return m_prefab == null ? default(RvmHexColor) : (RvmHexColor)m_prefab.m_color0; }
            set { if (m_prefab != null) m_prefab.m_color0 = value; }
        }
        public RvmHexColor color1
        {
            get { return m_prefab == null ? default(RvmHexColor) : (RvmHexColor)m_prefab.m_color1; }
            set { if (m_prefab != null) m_prefab.m_color1 = value; }
        }
        public RvmHexColor color2
        {
            get { return m_prefab == null ? default(RvmHexColor) : (RvmHexColor)m_prefab.m_color2; }
            set { if (m_prefab != null) m_prefab.m_color2 = value; }
        }
        public RvmHexColor color3
        {
            get { return m_prefab == null ? default(RvmHexColor) : (RvmHexColor)m_prefab.m_color3; }
            set { if (m_prefab != null) m_prefab.m_color3 = value; }
        }

        public int capacity
        {
            get { return m_prefab == null ? -1 : VehicleTuningManager.GetCapacity(m_prefab); }
            set { if (m_prefab != null) VehicleTuningManager.SetCapacity(m_prefab, value); }
        }

        public VCategory category
        {
            get
            {
                // Cached: PopulateList sorts 1000+ rows and would otherwise
                // re-run the classifier on every comparison.
                if (!m_catKnown)
                {
                    m_cat = VehicleCategorizer.GetCategory(m_prefab);
                    m_catKnown = true;
                }
                return m_cat;
            }
        }

        private VCategory m_cat;
        private bool m_catKnown;

        /// <summary>
        /// Trailer sync, ported from AVO UIOptionPanel.SyncTrailerDataToEngine:1135-1161
        /// and VehicleOptions.enabled:150-179. Only road trains (vehicleType==Train
        /// bit 4 / level 0,1,3) propagate physics to their trailers.
        /// </summary>
        /// <summary>True when this prefab is an engine with coupled carriages
        /// (used to show the "apply to whole consist" switch only where it
        /// actually does something).</summary>
        public bool HasTrailers
        {
            get
            {
                return m_prefab != null && m_prefab.m_trailers != null &&
                       m_prefab.m_trailers.Length > 0;
            }
        }

        /// <summary>
        /// Copy the head vehicle's spawn flag to every coupled trailer, walking
        /// the whole chain. Unconditional (unlike SyncTrailers which is gated
        /// by applyToConsist/train-only): disabling a vehicle must also stop
        /// its trailers from being spawned. Mirrors AVO's enabled setter.
        /// </summary>
        private void SyncTrailerPlacement()
        {
            if (m_prefab == null || m_prefab.m_trailers == null) return;
            SyncTrailerPlacementChain(m_prefab.m_placementStyle, m_prefab, new HashSet<VehicleInfo>());
        }

        private static void SyncTrailerPlacementChain(
            ItemClass.Placement style, VehicleInfo src, HashSet<VehicleInfo> visited)
        {
            if (src == null || src.m_trailers == null || !visited.Add(src)) return;
            for (int i = 0; i < src.m_trailers.Length; i++)
            {
                VehicleInfo t = src.m_trailers[i].m_info;
                if (t == null) continue;
                t.m_placementStyle = style;
                SyncTrailerPlacementChain(style, t, visited);
            }
        }

        public void SyncTrailers()
        {
            // v1.0.17: AVO-style opt-in. Off => edits stay on this vehicle only.
            if (!ModSettings.applyToConsist) return;
            if (m_prefab == null || m_prefab.m_trailers == null) return;
            if ((int)m_prefab.m_vehicleType != 4) return; // Train only, as in AVO
            if (m_prefab.m_class == null) return;
            int lvl = (int)m_prefab.m_class.m_level;
            if (lvl != 0 && lvl != 1 && lvl != 3) return;
            // v1.0.17: walk the whole chain, not just the first set of cars.
            // Metro / train consists can cascade engine -> car -> car; a
            // visited set also protects against cyclic asset definitions.
            SyncConsist(m_prefab, new HashSet<VehicleInfo>());
        }

        private static void SyncConsist(VehicleInfo src, HashSet<VehicleInfo> visited)
        {
            if (src == null || src.m_trailers == null || !visited.Add(src)) return;
            for (int i = 0; i < src.m_trailers.Length; i++)
            {
                VehicleInfo t = src.m_trailers[i].m_info;
                if (t == null) continue;
                t.m_maxSpeed = src.m_maxSpeed;
                t.m_acceleration = src.m_acceleration;
                t.m_braking = src.m_braking;
                t.m_turning = src.m_turning;
                t.m_springs = src.m_springs;
                t.m_dampers = src.m_dampers;
                t.m_leanMultiplier = src.m_leanMultiplier;
                t.m_nodMultiplier = src.m_nodMultiplier;
                SyncConsist(t, visited);
            }
        }

        public void ApplyPreset(VehiclePreset p, TuningMask mask)
        {
            if (m_prefab == null) return;
            if ((mask & TuningMask.Speed) != 0) maxSpeed = p.speed;
            if ((mask & TuningMask.Acceleration) != 0) acceleration = p.accel;
            if ((mask & TuningMask.Braking) != 0) braking = p.braking;
            if ((mask & TuningMask.Turning) != 0) turning = p.turning;
            if ((mask & TuningMask.Springs) != 0) springs = p.springs;
            if ((mask & TuningMask.Dampers) != 0) dampers = p.dampers;
            if ((mask & TuningMask.Lean) != 0) leanMultiplier = p.lean;
            if ((mask & TuningMask.Nod) != 0) nodMultiplier = p.nod;
        }

        public void ToData(VehicleData d)
        {
            d.name = name;
            d.enabled = enabled;
            d.maxSpeed = maxSpeed;
            d.acceleration = acceleration;
            d.braking = braking;
            d.turning = turning;
            d.springs = springs;
            d.dampers = dampers;
            d.leanMultiplier = leanMultiplier;
            d.nodMultiplier = nodMultiplier;
            d.useColorVariations = useColorVariations;
            d.color0 = color0;
            d.color1 = color1;
            d.color2 = color2;
            d.color3 = color3;
            d.classname = m_prefab == null || m_prefab.m_class == null ? null : m_prefab.m_class.name;
            d.oldversion = true;
        }

        public void FromData(VehicleData d)
        {
            if (d == null || d.name == null) return;
            this.name = d.name;
            if (m_prefab == null) return;
            enabled = d.enabled;
            if (d.maxSpeed > 0f) m_prefab.m_maxSpeed = d.maxSpeed;
            if (d.acceleration > 0f) m_prefab.m_acceleration = d.acceleration;
            if (d.braking > 0f) m_prefab.m_braking = d.braking;
            if (d.turning > 0f) m_prefab.m_turning = d.turning;
            if (d.springs > 0f) m_prefab.m_springs = d.springs;
            if (d.dampers > 0f) m_prefab.m_dampers = d.dampers;
            m_prefab.m_leanMultiplier = d.leanMultiplier;
            m_prefab.m_nodMultiplier = d.nodMultiplier;
            m_prefab.m_useColorVariations = d.useColorVariations;
            m_prefab.m_color0 = d.color0;
            m_prefab.m_color1 = d.color1;
            m_prefab.m_color2 = d.color2;
            m_prefab.m_color3 = d.color3;
        }
    }

    /// <summary>
    /// Loads/saves all vehicle tuning. Reads the user's existing AVO config
    /// first (so nothing they set is lost), then overlays our own file if one
    /// exists. Exports back to our own file, never touching the AVO original.
    /// </summary>
    public static class VehicleTuningManager
    {
        /// <summary>
        /// Force VehicleManager to rebuild its cached random-spawn vehicle pool
        /// so an m_placementStyle change takes effect immediately, not only
        /// after the next level load. Line-for-line the same safe approach AVO
        /// uses (VehicleOptions.UpdateTransfertVehicles): flip the private
        /// m_vehiclesRefreshed flag to false, then call the public rebuild on
        /// the simulation thread via AddAction. Never call RefreshTransferVehicles
        /// directly from the UI thread - it must run in the simulation step.
        /// </summary>
        public static void RefreshSpawnPool()
        {
            try
            {
                SimulationManager.instance.AddAction(delegate
                {
                    try
                    {
                        FieldInfo flag = typeof(VehicleManager).GetField(
                            "m_vehiclesRefreshed",
                            BindingFlags.NonPublic | BindingFlags.Instance);
                        if (flag != null)
                            flag.SetValue(VehicleManager.instance, false);
                        VehicleManager.instance.RefreshTransferVehicles();
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("[RVM] spawn pool rebuild failed: " + e.Message);
                    }
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] spawn pool schedule failed: " + e.Message);
            }
        }

        // AVO stores its data under %LOCALAPPDATA%\Colossal Order\Cities_Skylines,
        // which is NOT the same as Unity's Application.persistentDataPath
        // (that points at LocalLow with a space in the folder name). Probe all
        // realistic locations so the user's existing settings are imported.
        private static readonly string[] AvConfigCandidates = BuildAvCandidates();
        private static readonly string RvmConfigPath = Path.Combine(
            Application.persistentDataPath, "RVM_VehicleTuning.xml");

        private static string[] BuildAvCandidates()
        {
            string file = "AdvancedVehicleOptions_VehicleData.xml";
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            List<string> paths = new List<string>();
            paths.Add(Path.Combine(Application.persistentDataPath, file));
            if (!string.IsNullOrEmpty(local))
            {
                string co = Path.Combine(local, "Colossal Order");
                paths.Add(Path.Combine(Path.Combine(co, "Cities_Skylines"), file));
                paths.Add(Path.Combine(Path.Combine(co, "Cities_ Skylines"), file));
            }
            return paths.ToArray();
        }

        private static string FindAvConfig()
        {
            for (int i = 0; i < AvConfigCandidates.Length; i++)
                if (File.Exists(AvConfigCandidates[i])) return AvConfigCandidates[i];
            return AvConfigCandidates[0];
        }

        private static Dictionary<string, VehicleData> _saved = new Dictionary<string, VehicleData>();
        private static Dictionary<string, VehicleInfo> _prefabs = new Dictionary<string, VehicleInfo>();
        /// <summary>Factory values captured the first time we see a prefab.</summary>
        private static Dictionary<string, VehicleData> _defaults = new Dictionary<string, VehicleData>();
        private static List<VehicleOption> _options = new List<VehicleOption>();
        private static bool _loaded;
        private static bool _dirty;
        // Bump this whenever GetPreset() values change and the new set should
        // be auto-applied to every vehicle once on next launch (v1.0.16).
        public const int PresetGeneration = 1;

        public static List<VehicleOption> Options { get { return _options; } }
        public static bool Loaded { get { return _loaded; } }

        /// <summary>
        /// Re-scan every loaded vehicle prefab. Workshop/custom assets can
        /// finish loading after OnLevelLoaded, and the one-shot Load() may have
        /// missed them. Safe to call repeatedly: prefabs are de-duplicated by
        /// name and any saved tuning is re-applied. Called whenever the tuning
        /// panel opens so the list is always complete.
        /// </summary>
        public static void Refresh()
        {
            try
            {
                int count = PrefabCollection<VehicleInfo>.PrefabCount();
                int added = 0;
                for (uint i = 0; i < count; i++)
                {
                    VehicleInfo p = PrefabCollection<VehicleInfo>.GetPrefab(i);
                    if (p == null || p.name == null || _prefabs.ContainsKey(p.name)) continue;
                    _prefabs.Add(p.name, p);
                    CaptureDefaults(p);
                    _options.Add(new VehicleOption(p));
                    added++;
                }
                // Re-apply saved values to every prefab we now know about.
                foreach (VehicleData d in _saved.Values)
                {
                    VehicleInfo prefab;
                    if (_prefabs.TryGetValue(d.name, out prefab)) ApplyData(prefab, d);
                }
                // Re-applied saved values may include disabled flags: sync pool.
                RefreshSpawnPool();
                Debug.Log("[RVM] Vehicle refresh: " + added + " new, " + _options.Count + " total.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] Vehicle refresh failed: " + e.Message);
            }
        }

        public static void MarkDirty() { _dirty = true; }
        public static void SaveIfDirty() { if (_dirty) Save(); }

        /// <summary>Capacity helpers - only used by the capacity field; safe no-op</summary>
        public static int GetCapacity(VehicleInfo p) { return -1; }
        public static void SetCapacity(VehicleInfo p, int v) { }

        // --------------------------------------------------------------
        // Delete vehicles (ported from AVO AdvancedVehicleOptions.cs).
        // All releases must run on the simulation thread via AddAction.
        // --------------------------------------------------------------
        private static VehicleInfo _removeInfo;
        private static bool _removeAll;

        /// <summary>Remove every spawned/parked instance of one vehicle type.</summary>
        public static void ClearVehicles(VehicleOption option)
        {
            if (option == null || option.prefab == null) return;
            _removeInfo = option.prefab;
            _removeAll = false;
            Singleton<SimulationManager>.instance.AddAction(ActionRemoveType);
        }

        /// <summary>Remove ALL vehicles on the map (spawned + parked).</summary>
        public static void ClearAllVehicles()
        {
            _removeInfo = null;
            _removeAll = true;
            Singleton<SimulationManager>.instance.AddAction(ActionRemoveType);
        }

        private static void ActionRemoveType()
        {
            try
            {
                VehicleManager vm = Singleton<VehicleManager>.instance;
                if (vm == null) return;
                Array16<Vehicle> vehicles = vm.m_vehicles;
                for (int i = 0; i < vehicles.m_buffer.Length; i++)
                {
                    if (vehicles.m_buffer[i].Info == null) continue;
                    if (_removeAll || (_removeInfo != null && vehicles.m_buffer[i].Info == _removeInfo))
                        vm.ReleaseVehicle((ushort)i);
                }
                Array16<VehicleParked> parked = vm.m_parkedVehicles;
                for (int i = 0; i < parked.m_buffer.Length; i++)
                {
                    if (parked.m_buffer[i].Info == null) continue;
                    if (_removeAll || (_removeInfo != null && parked.m_buffer[i].Info == _removeInfo))
                        vm.ReleaseParkedVehicle((ushort)i);
                }
                Debug.Log("[RVM] vehicles removed (" + (_removeAll ? "all" : "type") + ").");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] remove vehicles failed: " + e.Message);
            }
        }

        public static void Load()
        {
            if (_loaded) return;
            try
            {
                BuildPrefabIndex();
                // AVO config first - this is the user's real, existing settings.
                string avPath = FindAvConfig();
                bool avFound = File.Exists(avPath);
                ReadIntoMap(avPath, false);
                // Our own config takes priority if present.
                ReadIntoMap(RvmConfigPath, true);

                foreach (VehicleData d in _saved.Values)
                {
                    VehicleInfo prefab;
                    if (_prefabs.TryGetValue(d.name, out prefab))
                        ApplyData(prefab, d);
                }

                // v1.0.16: presets are now the automatic default. The user
                // asked that the new tuned values replace the loaded/original
                // ones on first launch without any manual button press. We do
                // this once per preset generation: if the config's stamped
                // generation is behind, apply every preset, save, and stamp it
                // so later manual edits survive normal restarts. Bumping
                // PresetGeneration after a future preset change re-runs this.
                if (ModSettings.appliedPresetGeneration < PresetGeneration)
                {
                    int applied = 0;
                    for (int i = 0; i < _options.Count; i++)
                    {
                        VehicleOption o = _options[i];
                        o.ApplyPreset(
                            VehicleCategorizer.GetPreset(o.category),
                            VehicleCategorizer.GetMask(o.category));
                        SaveOne(o);
                        applied++;
                    }
                    ModSettings.appliedPresetGeneration = PresetGeneration;
                    ModSettings.Save();
                    Save();
                    Debug.Log("[RVM] Auto-applied v1.0.16 presets to " + applied +
                              " vehicles (generation " + PresetGeneration + ").");
                }

                _loaded = true;
                // Saved "disabled" flags were just restored via ApplyData;
                // ensure the game's cached spawn pool matches them on startup.
                RefreshSpawnPool();
                Debug.Log("[RVM] Vehicle tuning loaded: " + _saved.Count +
                          " entries (AVO config " + (avFound ? "found at " + avPath : "absent") + ").");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] Vehicle tuning load failed: " + e.Message);
                _loaded = true;
            }
        }

        private static void BuildPrefabIndex()
        {
            _prefabs.Clear();
            _options.Clear();
            int count = PrefabCollection<VehicleInfo>.PrefabCount();
            for (int i = 0; i < count; i++)
            {
                VehicleInfo p = PrefabCollection<VehicleInfo>.GetPrefab((uint)i);
                if (p != null && p.name != null && !_prefabs.ContainsKey(p.name))
                {
                    _prefabs.Add(p.name, p);
                    CaptureDefaults(p);
                    _options.Add(new VehicleOption(p));
                }
            }
            _options.Sort(delegate(VehicleOption a, VehicleOption b)
            {
                int c = ((int)a.category).CompareTo((int)b.category);
                if (c != 0) return c;
                return string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
            });
        }

        private static void ReadIntoMap(string path, bool overwrite)
        {
            if (!File.Exists(path)) return;
            try
            {
                XmlSerializer ser = new XmlSerializer(typeof(VehicleTuningConfig));
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read))
                {
                    VehicleTuningConfig cfg = ser.Deserialize(fs) as VehicleTuningConfig;
                    if (cfg == null || cfg.data == null) return;
                    for (int i = 0; i < cfg.data.Length; i++)
                    {
                        VehicleData d = cfg.data[i];
                        if (d == null || d.name == null) continue;
                        if (overwrite || !_saved.ContainsKey(d.name)) _saved[d.name] = d;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] Could not read " + Path.GetFileName(path) + ": " + e.Message);
            }
        }

        /// <summary>
        /// Remember the values a vehicle spawned with, so the panel's Restore
        /// button can put them back (AVO keeps the same data in its
        /// DefaultOptions table).
        /// </summary>
        private static void CaptureDefaults(VehicleInfo p)
        {
            if (p == null || p.name == null || _defaults.ContainsKey(p.name)) return;
            try
            {
                VehicleData d = new VehicleData();
                d.name = p.name;
                d.enabled = (int)p.m_placementStyle > 0;
                d.maxSpeed = p.m_maxSpeed;
                d.acceleration = p.m_acceleration;
                d.braking = p.m_braking;
                d.turning = p.m_turning;
                d.springs = p.m_springs;
                d.dampers = p.m_dampers;
                d.leanMultiplier = p.m_leanMultiplier;
                d.nodMultiplier = p.m_nodMultiplier;
                d.useColorVariations = p.m_useColorVariations;
                d.color0 = p.m_color0;
                d.color1 = p.m_color1;
                d.color2 = p.m_color2;
                d.color3 = p.m_color3;
                _defaults[p.name] = d;
            }
            catch { }
        }

        /// <summary>
        /// Put one vehicle back to this mod's recommended PRESET values.
        /// v1.1.0 hotfix: "Restore this vehicle" used to apply _defaults
        /// (the factory / AVO values captured at load), which is not what the
        /// button promises now that the mod ships its own realistic presets.
        /// We apply the category preset through the same ApplyPreset path the
        /// "Apply category preset" button uses, so the mask (rail/propulsion/
        /// road) is honoured and trailers stay in sync.
        /// The preset values are then saved as this vehicle's override so they
        /// survive a level reload instead of falling back to factory values.
        /// The enabled flag and colours are deliberately left untouched: this
        /// button resets tuning parameters, not the user's spawn/colour choices.
        /// </summary>
        public static void RestoreDefaults(VehicleOption o)
        {
            if (o == null || o.name == null || o.prefab == null) return;
            VehiclePreset p = VehicleCategorizer.GetPreset(o.category);
            TuningMask mask = VehicleCategorizer.GetMask(o.category);
            o.ApplyPreset(p, mask);
            o.SyncTrailers();
            SaveOne(o);
            _dirty = true;
            SaveIfDirty();
            Debug.Log("[RVM] restored preset values for " + o.name);
        }

        /// <summary>
        /// Restore every vehicle to this mod's recommended preset values and
        /// drop any previous saved overrides. Kept consistent with the
        /// single-vehicle Restore button (both now mean "reset to preset").
        /// </summary>
        public static void ResetAll()
        {
            for (int i = 0; i < _options.Count; i++)
            {
                VehicleOption o = _options[i];
                o.ApplyPreset(VehicleCategorizer.GetPreset(o.category), VehicleCategorizer.GetMask(o.category));
                o.SyncTrailers();
                SaveOne(o);
            }
            _dirty = true;
            Save();
            RefreshSpawnPool();
            Debug.Log("[RVM] all vehicles restored to preset values.");
        }

        /// <summary>
        /// Re-read the XML files from disk and re-apply them (panel's Import
        /// button). Falls back to factory values for anything not in the file.
        /// </summary>
        public static void Reload()
        {
            try
            {
                _saved.Clear();
                ReadIntoMap(FindAvConfig(), false);
                ReadIntoMap(RvmConfigPath, true);
                foreach (KeyValuePair<string, VehicleInfo> kv in _prefabs)
                {
                    VehicleData d;
                    if (_defaults.TryGetValue(kv.Key, out d)) ApplyData(kv.Value, d, true);
                }
                foreach (VehicleData d in _saved.Values)
                {
                    VehicleInfo p;
                    if (_prefabs.TryGetValue(d.name, out p)) ApplyData(p, d, false);
                }
                _dirty = false;
                // Re-import may have changed placementStyle flags: rebuild pool.
                RefreshSpawnPool();
                Debug.Log("[RVM] re-imported " + _saved.Count + " vehicle entries.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] re-import failed: " + e.Message);
            }
        }

        private static void ApplyData(VehicleInfo p, VehicleData d)
        {
            ApplyData(p, d, false);
        }

        /// <summary>
        /// Copy saved values onto a prefab. force=true applies every field
        /// (used for Restore, where a zero/black value is legitimate).
        /// </summary>
        private static void ApplyData(VehicleInfo p, VehicleData d, bool force)
        {
            if (p == null || d == null) return;
            try
            {
                if (force || d.maxSpeed > 0f) p.m_maxSpeed = d.maxSpeed;
                if (force || d.acceleration > 0f) p.m_acceleration = d.acceleration;
                if (force || d.braking > 0f) p.m_braking = d.braking;
                if (force || d.turning > 0f) p.m_turning = d.turning;
                if (force || d.springs > 0f) p.m_springs = d.springs;
                if (force || d.dampers > 0f) p.m_dampers = d.dampers;
                p.m_leanMultiplier = d.leanMultiplier;
                p.m_nodMultiplier = d.nodMultiplier;
                p.m_useColorVariations = d.useColorVariations;
                // Never paint a vehicle black just because an old entry had no
                // colour recorded - only apply real colours.
                if (force || d.color0.ToString() != "000000") p.m_color0 = d.color0;
                if (force || d.color1.ToString() != "000000") p.m_color1 = d.color1;
                if (force || d.color2.ToString() != "000000") p.m_color2 = d.color2;
                if (force || d.color3.ToString() != "000000") p.m_color3 = d.color3;
                // HOTFIX: a saved "disabled" flag must survive a level reload.
                // Previously placementStyle was only applied under force=true,
                // while Load()/Refresh() call ApplyData with force=false, so a
                // disabled vehicle came back spawnable after re-entering the
                // game. enabled=true is the prefab default (no write needed on
                // normal load); enabled=false is explicit and must be restored.
                if (!d.enabled || force)
                {
                    ItemClass.Placement style = d.enabled
                        ? (ItemClass.Placement)1
                        : (ItemClass.Placement)0;
                    p.m_placementStyle = style;
                    // Trailers are spawned as part of the head vehicle's consist,
                    // never picked from the random-spawn pool on their own, so no
                    // separate placementStyle change is needed here.
                }
            }
            catch { }
        }

        public static void ApplyCategoryPreset(VCategory cat)
        {
            VehiclePreset p = VehicleCategorizer.GetPreset(cat);
            TuningMask mask = VehicleCategorizer.GetMask(cat);
            int n = 0;
            for (int i = 0; i < _options.Count; i++)
            {
                VehicleOption o = _options[i];
                if (o.category != cat) continue;
                o.ApplyPreset(p, mask);
                SaveOne(o);
                n++;
            }
            Save();
            Debug.Log("[RVM] Applied preset to " + n + " vehicles in category " + cat);
        }

        public static void ApplyAllPresets()
        {
            for (int i = 0; i < _options.Count; i++)
            {
                VehicleOption o = _options[i];
                o.ApplyPreset(VehicleCategorizer.GetPreset(o.category), VehicleCategorizer.GetMask(o.category));
                SaveOne(o);
            }
            Save();
            Debug.Log("[RVM] Applied presets to all " + _options.Count + " vehicles.");
        }

        private static void SaveOne(VehicleOption o)
        {
            VehicleData d;
            if (!_saved.TryGetValue(o.name, out d)) { d = new VehicleData(); _saved[o.name] = d; }
            o.ToData(d);
        }

        public static void Save()
        {
            try
            {
                for (int i = 0; i < _options.Count; i++) SaveOne(_options[i]);
                VehicleTuningConfig cfg = new VehicleTuningConfig();
                VehicleData[] arr = new VehicleData[_saved.Count];
                _saved.Values.CopyTo(arr, 0);
                cfg.data = arr;
                XmlSerializer ser = new XmlSerializer(typeof(VehicleTuningConfig));
                using (FileStream fs = new FileStream(RvmConfigPath, FileMode.Create, FileAccess.Write))
                {
                    ser.Serialize(fs, cfg);
                }
                _dirty = false;
                Debug.Log("[RVM] Vehicle tuning saved: " + arr.Length + " entries.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] Vehicle tuning save failed: " + e.Message);
            }
        }

        /// <summary>
        /// v1.0.14: one click -> one timestamped copy of the full vehicle
        /// parameter set on the Windows Desktop. Never overwrites an older
        /// export (timestamp down to the second). The live config is saved
        /// first so the copy always reflects the current in-game values.
        /// Returns the written path, or null on failure.
        /// </summary>
        public static string ExportToDesktop()
        {
            try
            {
                Save(); // make sure the on-disk XML matches current values
                if (!File.Exists(RvmConfigPath)) return null;
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (string.IsNullOrEmpty(desktop)) desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                if (string.IsNullOrEmpty(desktop)) return null;
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                string dest = Path.Combine(desktop, "RVM_VehicleParams_" + stamp + ".xml");
                // Extremely unlikely same-second double click: add a counter.
                int n = 1;
                while (File.Exists(dest))
                {
                    dest = Path.Combine(desktop, "RVM_VehicleParams_" + stamp + "_" + n + ".xml");
                    n++;
                }
                File.Copy(RvmConfigPath, dest, false);
                Debug.Log("[RVM] vehicle params exported to desktop: " + dest);
                return dest;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] export to desktop failed: " + e.Message);
                return null;
            }
        }

        /// <summary>
        /// Best-effort: after Export, open the folder in Explorer with the
        /// XML file selected. Windows only, and completely optional — a
        /// failure here never affects the exported file itself.
        /// </summary>
        public static void RevealExportFile()
        {
            try
            {
                if (Environment.OSVersion.Platform != PlatformID.Win32NT) return;
                if (!File.Exists(RvmConfigPath)) return;
                System.Diagnostics.Process.Start("explorer.exe",
                    "/select,\"" + RvmConfigPath + "\"");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] reveal export file failed: " + e.Message);
            }
        }

        public static VehicleOption Find(string name)
        {
            VehicleInfo p;
            if (_prefabs.TryGetValue(name, out p)) return new VehicleOption(p);
            return null;
        }
    }
}
