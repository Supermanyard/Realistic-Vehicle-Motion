using System;
using System.Reflection;
using ColossalFramework;
using HarmonyLib;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Render-layer heading smoothing (optional helper, default OFF in V5).
    ///
    /// Safe because the value we alter is the local `rotation` inside
    /// Vehicle.RenderInstance(static, 16 args): Quaternion.Lerp(frame0, frame1, t).
    /// It is used ONLY to draw the model and is never written back to the
    /// Vehicle.Frame physics data, so steering / collisions / following are
    /// completely untouched.
    ///
    /// V5 fixes (slow-speed "weird nose angle" + stutter):
    ///   - When the game target is static for a frame (slow/queued car), we
    ///     snap to it instead of crawling - no lag drift after the car has
    ///     finished turning.
    ///   - Catch-up steps are now bounded by the car's actual rotation rate
    ///     (gameDelta), so a slow car's nose never spins faster than the
    ///     game is actually turning it.
    public static class TurnPatcher
    {
        private const string HarmonyId = "com.rvm.cs1.v31";

        // gameDelta at/above this means the GAME itself is turning the car fast
        // (intersection turn). We get out of the way completely.
        public const float TurnRateThreshold = 3.5f;

        // v1.1.0 hotfix6 — HIGHWAY-ONLY gate. The user is explicit: the gentle
        // "light steering" nose feel is a HIGHWAY effect (~60 km/h and above),
        // NOT a city-road effect. 1 gu = 6.25 km/h, so 9.6 gu = 60 km/h.
        // Below that (all city streets, every small junction turn, queues and
        // parking) the nose stays 100% vanilla — no fake heading deflection.
        // This replaces the old 0.8 gu (~5 km/h) value that smoothed virtually
        // every rolling car, which made low-speed junction turns look fake.
        // NOTE: speed is only an ON/OFF gate here; it never scales a steering
        // angle (the speedScale logic was removed in hotfix3).
        public const float MinHeadingSpeed = 9.6f;

        // v1.2.0 PHYSICAL CURVE — LOW-SPEED ONSET EASING REMOVED.
        // The old render-only onset easing made the drawn nose disagree with
        // the car's real travel direction, which the user explicitly rejected.
        // Slow cars now follow the game heading verbatim; the smooth S-curve
        // is produced by the physics-layer lookahead/dir shaping instead.

        // v1.1.0 hotfix3 — NO SPEED-BASED STEERING. The user reported that at
        // junctions the rendered nose "is far from the car's real position".
        // Scaling the render step by speed made the drawn heading disagree
        // with the direction the car is actually travelling. Speed is no
        // longer used to decide any steering angle in this file.

        private static bool _patched = false;
        private static Harmony _harmony = null;

        // v1.1.0 hotfix — a paused game froze the simulation heading while
        // RenderInstance kept running. The render smoother then chased a stale
        // target with no new game delta, which looked like "the car keeps
        // rotating after I paused". Cache the simulation manager and check its
        // pause state cheaply, once per rendered frame.
        private static SimulationManager _sim;
        private static int _simCheckFrame = -1;
        private static bool _simPausedCached;

        private static bool SimulationPausedNow()
        {
            try
            {
                int frame = Time.frameCount;
                if (frame != _simCheckFrame)
                {
                    _simCheckFrame = frame;
                    if (_sim == null) _sim = SimulationManager.instance;
                    _simPausedCached = _sim != null &&
                        (_sim.SimulationPaused || _sim.ForcedSimulationPaused);
                }
                return _simPausedCached;
            }
            catch { return false; }
        }

        public static bool IsPatched { get { return _patched; } }

        private static readonly Quaternion[] _lastHeading = new Quaternion[65536];
        private static readonly Quaternion[] _lastTarget = new Quaternion[65536];
        private static readonly bool[] _hasState = new bool[65536];
        private static readonly int[] _lastRenderFrame = new int[65536];

        public static void PatchAll()
        {
            if (_patched) return;
            try
            {
                _harmony = new Harmony(HarmonyId);

                // Exact static overload; parameter names verified against the
                // real Assembly-CSharp.dll: [3]=rotation, [13]=id.
                Type[] args = new Type[]
                {
                    typeof(RenderManager.CameraInfo),
                    typeof(VehicleInfo),
                    typeof(Vector3),
                    typeof(Quaternion),
                    typeof(Vector3),
                    typeof(Vector4),
                    typeof(Vector4),
                    typeof(Vector3),
                    typeof(float),
                    typeof(Color),
                    typeof(Vehicle.Flags),
                    typeof(Vehicle.Flags2),
                    typeof(int),
                    typeof(InstanceID),
                    typeof(bool),
                    typeof(bool)
                };
                MethodInfo target = AccessTools.Method(typeof(Vehicle), "RenderInstance", args);
                if (target == null)
                {
                    Debug.LogError("[RVM] Cannot find Vehicle.RenderInstance(16 args). Disabled.");
                    return;
                }

                MethodInfo prefix = AccessTools.Method(typeof(TurnPatcher), "Prefix");
                _harmony.Patch(target, new HarmonyMethod(prefix), null);

                _patched = true;
                Debug.Log("[RVM] V3.1 patched Vehicle.RenderInstance (render-only, turn-safe). Physics untouched.");
            }
            catch (Exception e)
            {
                Debug.LogError("[RVM] Patch failed: " + e);
            }
        }

        public static void UnpatchAll()
        {
            if (!_patched) return;
            try
            {
                if (_harmony != null) _harmony.UnpatchAll(HarmonyId);
                Array.Clear(_hasState, 0, _hasState.Length);
                Array.Clear(_lastRenderFrame, 0, _lastRenderFrame.Length);
            }
            catch (Exception e)
            {
                Debug.LogError("[RVM] Unpatch failed: " + e);
            }
            _patched = false;
            _harmony = null;
        }

        /// <summary>
        /// Harmony Prefix. Parameter names must match the target exactly.
        /// </summary>
        private static void Prefix(
            ref Quaternion rotation,
            InstanceID id)
        {
            // Snapshot the game's incoming heading so the debug trace can compare
            // "what the game drew" vs "what we finally drew" on every path.
            Quaternion gameTarget = rotation;
            ushort traceId = id.Vehicle;
            try
            {
                if (!ModSettings.detailedLogging && !ModSettings.headingSmoothing) return;
                Diagnostics.RecordPrefix();
                if (!ModSettings.headingSmoothing) return;

                ushort vehicleID = id.Vehicle;
                if (vehicleID == 0) return;

                // Trailers must follow the towing vehicle's motion — they are
                // not independently steered. Smoothing their render heading
                // separately makes the body appear to detach/sway at joints.
                try
                {
                    Vehicle trailer = ColossalFramework.Singleton<VehicleManager>.instance
                        .m_vehicles.m_buffer[vehicleID];
                    if ((trailer.m_flags2 & Vehicle.Flags2.MiddleTrailer) != 0)
                    {
                        _hasState[vehicleID] = false;
                        return;
                    }
                }
                catch { }

                // v1.2.0 — LOW-SPEED LANE-CHANGE ONSET EASING.
                // Historically every car below MinHeadingSpeed (~60 km/h) was
                // skipped entirely, so low-speed lane-change onset spikes were
                // never softened. We now still TRACK those cars (cheap, no I/O)
                // and ease only the onset frame of a small-angle lane change.
                // Real junction / ramp corners (>= 8 deg) and parked cars still
                // take the 100% vanilla path below — unchanged from before.
                // The light-steering "nose deflection" feature itself stays
                // highway-only: it is applied in the >= MinHeadingSpeed branch.
                float speed = VehicleSpeed(vehicleID);
                bool slow = speed < MinHeadingSpeed;

                Quaternion target = rotation;

                // v1.1.0 hotfix2 — while the game is paused, FREEZE the rendered
                // heading where it currently is. Do not advance the smoother
                // (that was the "car keeps turning after pause" artefact) and
                // do not snap to target (that would jump mid-corner). State is
                // kept, so on resume the car continues converging from exactly
                // where it stopped — no jump in either direction.
                if (SimulationPausedNow())
                {
                    if (_hasState[vehicleID]) rotation = _lastHeading[vehicleID];
                    return;
                }

                if (!_hasState[vehicleID])
                {
                    _lastHeading[vehicleID] = target;
                    _lastTarget[vehicleID] = target;
                    _hasState[vehicleID] = true;
                    _lastRenderFrame[vehicleID] = Time.frameCount;
                    return;
                }

                // Advance state once per rendered frame (many camera passes call us).
                int frame = Time.frameCount;
                if (frame == _lastRenderFrame[vehicleID])
                {
                    rotation = _lastHeading[vehicleID];
                    return;
                }
                _lastRenderFrame[vehicleID] = frame;

                // How much the GAME rotated this car this frame (not affected by us).
                float gameDelta = Quaternion.Angle(_lastTarget[vehicleID], target);
                _lastTarget[vehicleID] = target;

                // v1.2.0 PHYSICAL CURVE — slow cars follow the game heading
                // verbatim. No render easing: the nose must match the real
                // travel direction, and the smooth curve comes from physics.
                if (slow)
                {
                    _lastHeading[vehicleID] = target;
                    rotation = target;
                    return;
                }

                // v1.1.0 hotfix3 — JUNCTION TURNS ARE 100% VANILLA.
                // The user is explicit: when the path patch cannot handle a
                // corner, follow the original game instead of trying to be
                // clever. The render layer must never disagree with the car's
                // real travel direction (that was the "rendered position far
                // from the actual car" artefact).
                //
                // `gameDelta` = how far the GAME rotated the car this frame,
                // read straight from consecutive game targets. A real junction
                // / ramp corner is several degrees/step; a lane-change drift
                // is well under one degree. When the game is actively turning
                // the car, adopt its heading verbatim — no smoothing, no speed
                // scaling, no clamp. This is render-only and cannot change the
                // physics path, so it is exactly the original look.
                if (gameDelta >= TurnRateThreshold)
                {
                    Diagnostics.RecordTurn(gameDelta);
                    _lastHeading[vehicleID] = target;
                    rotation = target;
                    return;
                }

                float lag = Quaternion.Angle(_lastHeading[vehicleID], target);
                if (lag <= 0.01f)
                {
                    _lastHeading[vehicleID] = target;
                    rotation = target;
                    return;
                }

                // Lane-change / straight drift only (gameDelta is small here).
                // Gentle fixed easing; speed is deliberately NOT used here.
                float follow = gameDelta + ModSettings.maxDegreesPerFrame;
                float step = Mathf.Min(lag, follow);
                Diagnostics.RecordSmall(gameDelta, lag, false);

                Quaternion smoothed = Quaternion.RotateTowards(_lastHeading[vehicleID], target, step);
                _lastHeading[vehicleID] = smoothed;
                rotation = smoothed;
            }
            catch (Exception)
            {
                Diagnostics.RecordError("turn");
            }
            finally
            {
                // Per-frame steering trace (debug-only, self-guarded). Captures
                // the game's heading and our final heading regardless of which
                // branch above ran (gate / pass-through / smooth / paused).
                HeadingTrace.Trace(traceId, gameTarget, rotation);
            }
        }

        /// <summary>Current physical speed of the vehicle (m/s), 0 if unknown.</summary>
        private static float VehicleSpeed(ushort vehicleID)
        {
            try
            {
                Vehicle vehicle = ColossalFramework.Singleton<VehicleManager>.instance
                    .m_vehicles.m_buffer[vehicleID];
                return vehicle.GetLastFrameData().m_velocity.magnitude;
            }
            catch
            {
                return 0f;
            }
        }
    }
}
