using System;
using System.Reflection;
using ColossalFramework;
using HarmonyLib;
using UnityEngine;
using TMPExt = SmoothTurn.TmpeSpeedLimit;

namespace SmoothTurn
{
    /// <summary>
    /// Caps the target speed of responding emergency vehicles (sirens on) so
    /// they obey the ROAD limit instead of rocketing at 16x (vanilla allows
    /// responders ~450 km/h on motorways).
    ///
    /// v1.0.12 FIX — the "62 km/h everywhere" unit bug:
    ///   VehicleAI.CalculateTargetSpeed works in GAME UNITS (1 gu = 6.25 km/h).
    ///   The speedLimit ARGUMENT is a lane multiplier (~1.0 city / 2.0 motorway),
    ///   and vanilla computes 8 * speedLimit for normal cars, 16 * speedLimit
    ///   for responders. The old patch used Floor=10 gu = 62.5 km/h as an
    ///   absolute floor, so BOTH a 1.0 city lane and a 2.0 motorway lane were
    ///   clamped to the same 10 gu -> "62 km/h on the highway too".
    ///
    /// NEW POLICY (v1.0.17, all in game units):
    ///   roadGU   = TmpeSpeedLimit.CurrentRoadLimitGu(ref data)
    ///              (vehicle's real lane: TM:PE limit, else vanilla x8)
    ///   cap      = min(roadGU * OverspeedFactor, 60 gu)
    ///   NO low floor. A 1.0 city lane -> 12.5 gu (78 km/h at 125%); a 2.0
    ///   motorway -> 25 gu (156 km/h). The ceiling only clips pathological
    ///   values. If the lane cannot be resolved we fall back to the old
    ///   argument-based estimate so behaviour never disappears.
    ///
    /// TMP INTEROP: TM:PE patches CalculateTargetSpeed itself; our postfix is
    ///   Priority.Last so it runs AFTER TM:PE and only ever LOWERS speeds
    ///   above our cap. If TM:PE set a lower value we leave it untouched.
    /// </summary>
    public static class EmergencySpeedPatcher
    {
        // v1.0.19: public so DriverReactionPatcher can declare its patch as
        // "after" this one without duplicating the magic string.
        public const string HarmonyId = "com.rvm.cs1.emerspeed.v4";

        // Responders go 25% over the posted limit (user-tunable below via
        // ModSettings.emergencyOverspeedPercent, default 125).
        private const float DefaultOverspeedFactor = 1.25f;
        private static float OverspeedFactor
        {
            get
            {
                float pct = ModSettings.emergencyOverspeedPercent;
                if (pct < 100f || pct > 250f) pct = 125f;
                return pct / 100f;
            }
        }

        // Vanilla normal-car target = 8 * speedLimit (game units).
        private const float VanillaLaneFactor = 8f;

        // Generous ceiling in game units (60 gu = 375 km/h): effectively only
        // clips pathological values, never pins a motorway.
        private const float AbsoluteCap = 60f;

        // If the lane multiplier is missing/invalid, use 1.0 (a city lane).
        private const float FallbackLane = 1f;

        // v1.0.0 ramp fix: CS1's highway ramp lane multiplier is often the
        // same as the motorway (2.0), so "multiplier x 8" alone lets a
        // responder hold ~100 km/h on the ramp. Cap ramps at 60 km/h (9.6 gu)
        // when the resolved road limit is still motorway-like.
        private const float RampCapGu = 9.6f;

        private static int _rampLogCount;
        private static bool _patched;
        private static Harmony _harmony;

        public static bool IsPatched { get { return _patched; } }

        public static void PatchAll()
        {
            if (_patched) return;
            try
            {
                _harmony = new Harmony(HarmonyId);
                // v1.0.14 ORDER FIX — TM:PE also patches CalculateTargetSpeed.
                // A normal-priority postfix can run BEFORE TM:PE's postfix,
                // which then overwrites our cap — exactly why the limit
                // "worked on city roads but not on motorways". Priority.Last
                // makes our cap the FINAL write, after TM:PE has set its
                // per-lane limit, so the cap always sticks.
                HarmonyMethod postSpeed = new HarmonyMethod(
                    AccessTools.Method(typeof(EmergencySpeedPatcher), "PostfixSpeedLimit"))
                    { priority = Priority.Last };
                HarmonyMethod postLane = new HarmonyMethod(
                    AccessTools.Method(typeof(EmergencySpeedPatcher), "PostfixLaneInfo"))
                    { priority = Priority.Last };

                int count = 0;
                Assembly game = typeof(VehicleAI).Assembly;
                Type[] types;
                try { types = game.GetTypes(); }
                catch (ReflectionTypeLoadException rtle) { types = rtle.Types; }
                if (types == null) return;
                for (int i = 0; i < types.Length; i++)
                {
                    Type t = types[i];
                    if (t == null || !typeof(VehicleAI).IsAssignableFrom(t)) continue;
                    MethodInfo[] methods = null;
                    try
                    {
                        methods = t.GetMethods(BindingFlags.Instance |
                            BindingFlags.Public | BindingFlags.NonPublic |
                            BindingFlags.DeclaredOnly);
                    }
                    catch { continue; }
                    for (int j = 0; j < methods.Length; j++)
                    {
                        MethodInfo m = methods[j];
                        if (m.Name != "CalculateTargetSpeed" || m.IsAbstract) continue;
                        try
                        {
                            ParameterInfo[] ps = m.GetParameters();
                            bool hasInfo = false;
                            for (int k = 0; k < ps.Length; k++)
                                if (ps[k].ParameterType == typeof(NetInfo)) { hasInfo = true; break; }
                            _harmony.Patch(m, null, hasInfo ? postLane : postSpeed);
                            count++;
                        }
                        catch (Exception e)
                        {
                            Debug.LogWarning("[RVM] EmergencySpeed: failed to patch " +
                                t.Name + "." + m.Name + ": " + e.Message);
                        }
                    }
                }

                _patched = true;
                Diagnostics.RecordEmergencyPatch(count);
                Debug.Log("[RVM] EmergencySpeed patched " + count +
                          " overloads; responders capped at roadLimit x " +
                          OverspeedFactor + " (game units, TMP-compatible).");
            }
            catch (Exception e)
            {
                Debug.LogError("[RVM] EmergencySpeed patch failed: " + e);
            }
        }

        public static void UnpatchAll()
        {
            if (!_patched) return;
            try { if (_harmony != null) _harmony.UnpatchAll(HarmonyId); }
            catch (Exception e) { Debug.LogError("[RVM] EmergencySpeed unpatch failed: " + e); }
            _patched = false;
            _harmony = null;
        }

        /// <summary>4-arg overload: (vehicleID, data, speedLimit, curve).</summary>
        private static void PostfixSpeedLimit(
            ref Vehicle data,
            float speedLimit,
            ref float __result)
        {
            Apply(ref data, speedLimit, ref __result, null);
        }

        /// <summary>5-arg overload: (vehicleID, data, info, lane, curve).</summary>
        private static void PostfixLaneInfo(
            ref Vehicle data,
            NetInfo info,
            uint lane,
            ref float __result)
        {
            float speedLimit = FallbackLane;
            if (info != null && info.m_lanes != null && lane < (uint)info.m_lanes.Length)
                speedLimit = info.m_lanes[lane].m_speedLimit;
            Apply(ref data, speedLimit, ref __result, info);
        }

        private static bool IsRamp(NetInfo info)
        {
            if (info == null || string.IsNullOrEmpty(info.name)) return false;
            return info.name.IndexOf("ramp", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static void Apply(ref Vehicle data, float speedLimit, ref float __result, NetInfo laneInfo)
        {
            try
            {
                if ((data.m_flags & Vehicle.Flags.Emergency2) == 0) return;
                if (__result <= 0f) return;

                // Source A: the vehicle's real lane from its path (TM:PE
                // per-lane limit, else vanilla multiplier x8).
                float roadGU = TMPExt.CurrentRoadLimitGu(ref data);

                // Source B: the lane argument of THIS call. TM:PE's transpiler
                // can evaluate an upcoming ramp lane while the path position
                // still points at the motorway mainline. 0.05..5 = vanilla
                // multiplier; 5..60 = already in game units; CarAI's 1000f
                // sentinel means "no limit" and is ignored.
                float argGU = -1f;
                if (speedLimit >= 0.05f && speedLimit <= 5f) argGU = speedLimit * VanillaLaneFactor;
                else if (speedLimit > 5f && speedLimit <= 60f) argGU = speedLimit;

                float baseGU = roadGU;
                if (argGU > 0f)
                {
                    if (baseGU <= 0f) baseGU = argGU;
                    else baseGU = Mathf.Min(baseGU, argGU);
                }
                if (baseGU <= 0f) baseGU = FallbackLane * VanillaLaneFactor;

                float cap = Mathf.Min(baseGU * OverspeedFactor, AbsoluteCap);

                // On a highway ramp, CS1's lane multiplier can equal the
                // motorway's, so the two sources above both read ~100 km/h.
                // Add an explicit ramp guard when no lower custom limit exists.
                NetInfo segInfo = TMPExt.CurrentSegmentInfo(ref data);
                bool ramp = IsRamp(laneInfo) || IsRamp(segInfo);
                if (ramp && baseGU >= 12f) cap = Mathf.Min(cap, RampCapGu);

                float before = __result;
                if (before > cap)
                {
                    __result = cap;
                    Diagnostics.RecordEmergencyCap(before, cap);
                    if (ramp && _rampLogCount < 3)
                    {
                        _rampLogCount++;
                        Debug.Log("[RVM] EmergencySpeed ramp cap: before=" + before.ToString("F1") +
                                  "gu base=" + baseGU.ToString("F1") + "gu cap=" + cap.ToString("F1") +
                                  "gu seg=" + (segInfo == null ? "?" : segInfo.name));
                    }
                }
                else
                {
                    Diagnostics.RecordEmergencySeen(before);
                }
            }
            catch (Exception)
            {
                Diagnostics.RecordError("EmergencySpeed.Postfix");
            }
        }
    }
}
