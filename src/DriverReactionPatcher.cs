using System;
using System.Reflection;
using ColossalFramework;
using HarmonyLib;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// v1.0.19 — per-driver reaction time.
    ///
    /// Vanilla starts every vehicle in the same simulation step when a light
    /// turns green or the car in front moves. This patch gives every road
    /// vehicle its own, stable random delay (plus a small per-event jitter) at
    /// the moment it changes from "stopped / target speed near zero" to "wants
    /// to move". During the delay the AI target speed is held near zero; the
    /// physics, path and collision code are untouched.
    ///
    /// Why a target-speed cap instead of touching acceleration:
    ///   CalculateTargetSpeed is the value the vanilla AI already uses for
    ///   acceleration and braking. Holding it near zero makes the car wait
    ///   without any artificial force, teleport or render offset. Once the
    ///   delay expires the next call returns the normal value and the car
    ///   pulls away normally.
    ///
    /// Safety:
    ///   - road vehicles only (cars / buses / trucks / responders), never
    ///     trains, ships, planes or helicopters;
    ///   - the hold is cleared as soon as it expires, so it can never linger;
    ///   - the whole postfix is inside try/catch and records a diagnostic on
    ///     failure instead of throwing into the game loop;
    ///   - no save data, no prefab fields and no vehicle IDs are changed.
    /// </summary>
    public static class DriverReactionPatcher
    {
        public const string HarmonyId = "com.rvm.cs1.driverreaction.v1";

        // v1.0.21 FIX — the old code tested `__result < LowTarget` to detect a
        // stop, but CalculateTargetSpeed only ever returns the ROAD SPEED LIMIT
        // (vanilla: 8 * speedLimit, never 0). That condition was NEVER true, so
        // diagnose showed `starts=0` and no car ever waited. The correct signals
        // are the vehicle's REAL speed and `m_targetPos0.w` (the target speed of
        // the first path point): it is ~0 at a red light / queue stop and rises
        // above zero the moment the light turns green or the leader moves.
        private const float StoppedSpeed = 0.30f;   // real speed below this = stopped
        private const float MovingSpeed = 0.60f;   // above this = genuinely moving again
        private const float WantMoveW = 0.5f;      // targetPos0.w above this = "wants to go"
        private const float StepsPerSecond = 60f;

        // Per-vehicle state machine.
        //   _holdUntil[id] != 0 : a reaction delay is currently active
        //   _released[id]       : delay expired, waiting for the car to actually roll
        private static readonly uint[] _holdUntil = new uint[65536];
        private static readonly byte[] _released = new byte[65536];
        private static readonly float[] _delay = new float[65536];

        private static bool _patched;
        private static Harmony _harmony;

        public static bool IsPatched { get { return _patched; } }

        public static void PatchAll()
        {
            if (_patched) return;
            try
            {
                _harmony = new Harmony(HarmonyId);
                // Run after the emergency speed cap. If a responder is inside
                // its own short reaction window the cap simply sees ~0 and
                // does nothing; no ordering conflict either way.
                HarmonyMethod postSpeed = new HarmonyMethod(
                    AccessTools.Method(typeof(DriverReactionPatcher), "PostfixSpeedLimit"))
                {
                    priority = Priority.Last,
                    after = new string[] { EmergencySpeedPatcher.HarmonyId }
                };
                HarmonyMethod postLane = new HarmonyMethod(
                    AccessTools.Method(typeof(DriverReactionPatcher), "PostfixLaneInfo"))
                {
                    priority = Priority.Last,
                    after = new string[] { EmergencySpeedPatcher.HarmonyId }
                };

                Assembly game = typeof(VehicleAI).Assembly;
                Type[] types;
                try { types = game.GetTypes(); }
                catch (ReflectionTypeLoadException rtle) { types = rtle.Types; }
                if (types == null) return;

                int count = 0;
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
                            Debug.LogWarning("[RVM] DriverReaction: failed to patch " +
                                t.Name + "." + m.Name + ": " + e.Message);
                        }
                    }
                }

                _patched = true;
                Diagnostics.RecordReactionPatch(count);
                Debug.Log("[RVM] DriverReaction patched " + count +
                          " CalculateTargetSpeed overloads (road vehicles only).");
            }
            catch (Exception e)
            {
                Debug.LogError("[RVM] DriverReaction patch failed: " + e);
            }
        }

        public static void UnpatchAll()
        {
            if (!_patched) return;
            try { if (_harmony != null) _harmony.UnpatchAll(HarmonyId); }
            catch (Exception e) { Debug.LogError("[RVM] DriverReaction unpatch failed: " + e); }
            Array.Clear(_holdUntil, 0, _holdUntil.Length);
            Array.Clear(_released, 0, _released.Length);
            Array.Clear(_delay, 0, _delay.Length);
            _patched = false;
            _harmony = null;
        }

        private static void PostfixSpeedLimit(
            ushort vehicleID, ref Vehicle data, float speedLimit, ref float __result)
        {
            Apply(vehicleID, ref data, ref __result);
        }

        private static void PostfixLaneInfo(
            ushort vehicleID, ref Vehicle data, NetInfo info, uint lane, ref float __result)
        {
            Apply(vehicleID, ref data, ref __result);
        }

        private static void Apply(ushort id, ref Vehicle data, ref float __result)
        {
            try
            {
                if (!ModSettings.driverReaction) return;
                if (id >= _holdUntil.Length) return;
                if ((data.m_flags & Vehicle.Flags.Created) == 0) return;

                VehicleInfo info = data.Info;
                if (info == null || info.m_vehicleType != VehicleInfo.VehicleType.Car) return;

                SimulationManager sim = Singleton<SimulationManager>.instance;
                if (sim == null) return;
                uint now = sim.m_currentFrameIndex;

                float speed = data.GetLastFrameData().m_velocity.magnitude;
                // m_targetPos0.w = target speed of the first path point. 0 when
                //queued at a stop line, >0 once the path asks the car to roll.
                float wantW = data.m_targetPos0.w;

                // (1) Active reaction hold: keep the AI target speed pinned near
                //     zero, so the car waits WITHOUT any force/teleport. The
                //     physics, path and collision code are untouched.
                uint hold = _holdUntil[id];
                if (hold != 0u && now < hold)
                {
                    if (__result > 0.05f)
                    {
                        Diagnostics.RecordReactionHold(__result - 0.05f);
                        __result = 0.05f;
                    }
                    return;
                }
                if (hold != 0u && now >= hold)
                {
                    // Delay expired. Mark released so we do not immediately
                    // re-arm while the car is still physically at a standstill.
                    _holdUntil[id] = 0u;
                    _released[id] = 1;
                    return;
                }

                // (2) Once released, wait until the car has genuinely rolled
                //     before it can be armed for the NEXT stop. This prevents a
                //     single green light from firing several consecutive holds.
                if (_released[id] != 0)
                {
                    if (speed >= MovingSpeed) _released[id] = 0;
                    return;
                }

                // (3) Detect a genuine "stopped, but now wants to move" event:
                //     real speed ~0 AND the first path point now asks for speed.
                //     A car crawling in a jam (speed > StoppedSpeed) never arms,
                //     so we cannot make stop-and-go traffic worse.
                if (speed < StoppedSpeed && wantW >= WantMoveW)
                {
                    float d = RandomDelay(id, now,
                        (data.m_flags & Vehicle.Flags.Emergency2) != 0);
                    if (d > 0f)
                    {
                        _delay[id] = d;
                        _holdUntil[id] = now + (uint)Mathf.RoundToInt(d * StepsPerSecond);
                        Diagnostics.RecordReactionStart(d);
                        if (__result > 0.05f)
                        {
                            Diagnostics.RecordReactionHold(__result - 0.05f);
                            __result = 0.05f;
                        }
                    }
                }
            }
            catch (Exception)
            {
                Diagnostics.RecordError("DriverReaction");
            }
        }

        /// <summary>
        /// Each vehicle id gets its own stable base delay; a small event
        /// jitter keeps the same driver from being perfectly mechanical.
        /// Responders get a short delay so sirens stay effective.
        /// </summary>
        private static float RandomDelay(ushort id, uint frame, bool emergency)
        {
            float max = ModSettings.reactionMaxSeconds;
            if (max < 0.4f || max > 2.5f) max = 1.2f;

            uint h = (uint)id * 747796405u + 2891336453u;
            h ^= h >> 16;
            h *= 2246822519u;
            h ^= h >> 13;
            float base01 = (h & 0xFFFFu) / 65535f;

            uint j = frame * 3266489917u + (uint)id * 668265263u;
            j ^= j >> 15;
            float jitter = 0.85f + 0.30f * ((j & 0xFFFFu) / 65535f);

            float min = emergency ? 0.10f : 0.22f;
            float hi = emergency ? Mathf.Min(0.55f, max) : max;
            if (hi < min) hi = min;
            return Mathf.Clamp((min + (hi - min) * base01) * jitter, 0.08f, 2.5f);
        }
    }
}
