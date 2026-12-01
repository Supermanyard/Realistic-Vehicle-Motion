using System;
using System.Reflection;
using ColossalFramework;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Optional, reflection-only bridge to TM:PE's per-lane speed limit.
    ///
    /// Path: TrafficManager.Manager.Impl.ManagerFactory.Instance
    ///         .SpeedLimitManager.GetGameSpeedLimit(laneId, laneInfo)
    /// Returns game units when a custom limit is cached, otherwise the
    /// vanilla lane multiplier — see CurrentRoadLimitGu for normalisation.
    ///
    /// TM:PE is NOT hard-referenced: everything is resolved via reflection so
    /// the mod loads fine when TM:PE is absent. If anything is missing we fall
    /// back to the road's own NetInfo speed limit.
    /// </summary>
    public static class TmpeSpeedLimit
    {
        private static bool _probed;
        private static object _speedLimitManager;
        private static MethodInfo _getLimit;
        private static bool _available;

        public static bool Available { get { Probe(); return _available; } }

        private static void Probe()
        {
            if (_probed) return;
            _probed = true;
            try
            {
                Assembly tmpe = null;
                foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                {
                    string n = a.GetName().Name;
                    if (n == "TrafficManager" || n == "TMPE.API") { tmpe = a; break; }
                }
                if (tmpe == null) return;

                Type factory = tmpe.GetType("TrafficManager.Manager.Impl.ManagerFactory", false);
                if (factory == null) return;
                FieldInfo inst = factory.GetField("Instance",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                object factoryObj = inst == null ? null : inst.GetValue(null);
                if (factoryObj == null) return;

                PropertyInfo slmProp = factory.GetProperty("SpeedLimitManager",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (slmProp == null) return;
                _speedLimitManager = slmProp.GetValue(factoryObj, null);
                if (_speedLimitManager == null) return;

                Type slmType = _speedLimitManager.GetType();
                // Prefer the 2-arg (laneId, laneInfo); the 1-arg works too.
                _getLimit = slmType.GetMethod("GetGameSpeedLimit",
                    BindingFlags.Public | BindingFlags.Instance, null,
                    new Type[] { typeof(uint), typeof(NetInfo.Lane) }, null);
                if (_getLimit == null)
                {
                    _getLimit = slmType.GetMethod("GetGameSpeedLimit",
                        BindingFlags.Public | BindingFlags.Instance, null,
                        new Type[] { typeof(uint) }, null);
                }
                _available = _getLimit != null;
                if (_available)
                    Debug.Log("[RVM] TM:PE speed-limit bridge active (per-lane limits will cap responders).");
            }
            catch (Exception e)
            {
                _available = false;
                Debug.Log("[RVM] TM:PE speed-limit bridge unavailable: " + e.Message);
            }
        }

        /// <summary>
        /// TM:PE's speed limit for a lane. -1 on failure.
        /// CAUTION (v1.0.17): when custom speed limits are DISABLED, TM:PE simply
        /// returns laneInfo.m_speedLimit — the vanilla MULTIPLIER, not game
        /// units. When a custom limit IS active it returns a value already in
        /// game units. Callers must normalise (see CurrentRoadLimitGu).
        /// laneInfo is optional; when null the 1-arg overload is used.
        /// </summary>
        public static float GetLimit(uint laneId, NetInfo.Lane laneInfo)
        {
            Probe();
            if (!_available) return -1f;
            try
            {
                object res;
                if (laneInfo != null && _getLimit.GetParameters().Length == 2)
                    res = _getLimit.Invoke(_speedLimitManager, new object[] { laneId, laneInfo });
                else
                    res = _getLimit.Invoke(_speedLimitManager, new object[] { laneId });
                if (res is float) return (float)res;
            }
            catch { }
            return -1f;
        }

        /// <summary>Fallback: the vanilla NetInfo lane speed MULTIPLIER (x8 = game units).</summary>
        public static float RoadLimit(ushort segmentId, byte laneIndex)
        {
            try
            {
                NetSegment seg = Singleton<NetManager>.instance.m_segments.m_buffer[segmentId];
                if (seg.m_flags == NetSegment.Flags.None) return -1f;
                NetInfo info = seg.Info;
                if (info == null || info.m_lanes == null || laneIndex >= info.m_lanes.Length) return -1f;
                float limit = info.m_lanes[laneIndex].m_speedLimit;
                return limit > 0f ? limit : -1f;
            }
            catch { }
            return -1f;
        }

        /// <summary>
        /// NetInfo of the road segment the vehicle is currently on. Used by
        /// the emergency cap to detect highway ramps: on a ramp the path
        /// position can advance to the mainline segment early, so relying on
        /// the path lane alone let responders keep motorway speed.
        /// </summary>
        public static NetInfo CurrentSegmentInfo(ref Vehicle data)
        {
            try
            {
                if (data.m_path == 0) return null;
                PathManager pm = Singleton<PathManager>.instance;
                if (pm == null || pm.m_pathUnits == null) return null;
                uint pathIndex = data.m_path;
                if (pathIndex >= (uint)pm.m_pathUnits.m_size) return null;
                PathUnit unit = pm.m_pathUnits.m_buffer[pathIndex];
                PathUnit.Position pos;
                if (!unit.GetPosition(data.m_pathPositionIndex >> 1, out pos)) return null;
                return Singleton<NetManager>.instance.m_segments.m_buffer[pos.m_segment].Info;
            }
            catch { }
            return null;
        }

        /// <summary>
        /// v1.0.17 — the effective speed limit of the road the vehicle is
        /// CURRENTLY on, in GAME UNITS (1 gu = 6.25 km/h), which is the unit
        /// VehicleAI.CalculateTargetSpeed works in. This is what the old
        /// emergency cap was missing: it used the `speedLimit` argument of the
        /// patch, which in the TMPE-overloaded call chain is often a constant
        /// 1.0 — producing the same ~62 km/h cap on every road including the
        /// motorway. We instead resolve the car's real lane from its path and
        /// read TM:PE's per-lane limit, falling back to the vanilla NetInfo
        /// lane multiplier (x8) when TM:PE is absent or has no custom limit.
        /// Returns -1 when nothing can be resolved (caller keeps its old cap).
        /// </summary>
        public static float CurrentRoadLimitGu(ref Vehicle data)
        {
            try
            {
                if (data.m_path == 0) return -1f;
                PathManager pm = Singleton<PathManager>.instance;
                if (pm == null || pm.m_pathUnits == null) return -1f;
                uint pathIndex = data.m_path;
                if (pathIndex >= (uint)pm.m_pathUnits.m_size) return -1f;
                PathUnit unit = pm.m_pathUnits.m_buffer[pathIndex];
                PathUnit.Position pos;
                // m_pathPositionIndex is doubled; >>1 gives the position slot
                // (verified in VehicleAI.UpdatePathTargetPositions IL).
                if (!unit.GetPosition(data.m_pathPositionIndex >> 1, out pos)) return -1f;

                NetManager nm = Singleton<NetManager>.instance;
                if (nm == null) return -1f;
                NetSegment seg = nm.m_segments.m_buffer[pos.m_segment];
                NetInfo info = seg.Info;
                if (info == null || info.m_lanes == null || pos.m_lane >= info.m_lanes.Length)
                    return -1f;
                NetInfo.Lane lane = info.m_lanes[pos.m_lane];

                // Vanilla: CalculateTargetSpeed's normal target = 8 x the
                // lane multiplier (0.1 near a park, ~1.0 city, ~2.0 highway).
                float mult = lane.m_speedLimit;
                if (mult < 0.05f || mult > 20f) return -1f;

                // 1) TM:PE per-lane limit. Verified from TM:PE IL: when custom
                //    limits are off, GetGameSpeedLimit returns lane.m_speedLimit
                //    (a MULTIPLIER); when a custom limit is cached it returns
                //    game units. Detect the fallback by equality with the
                //    vanilla multiplier and scale it before use.
                uint laneId = PathManager.GetLaneID(pos);
                float tmpe = GetLimit(laneId, lane);
                if (tmpe > 0f)
                {
                    if (Mathf.Abs(tmpe - mult) < 0.01f) return mult * 8f;
                    return tmpe;
                }

                // 2) TM:PE absent / no answer: vanilla lane multiplier.
                return mult * 8f;
            }
            catch { }
            return -1f;
        }
    }
}
