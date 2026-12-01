using System;
using System.Reflection;
using ColossalFramework;
using HarmonyLib;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Emergency-vehicle yielding — PURE PHYSICAL, no render-layer offsets.
    ///
    /// LOGIC (user spec):
    ///   1. Scanner detects responding emergency vehicles (Emergency2 flag).
    ///   2. For each ordinary car AHEAD of the responder (same direction only,
    ///      dot > 0.3 — oncoming traffic is ignored):
    ///      a. Check if the road ahead of that car has space (few slow cars
    ///         within 50 m). If the road is jammed, slowing down won't help
    ///         anyone, so we DON'T flag it — the car keeps driving normally.
    ///      b. If there IS space → flag the car to slow down.
    ///   3. SpeedPostfix on CarAI.CheckOtherVehicle caps the flagged car's
    ///      maxSpeed to ~22 km/h. The responder's own AI detects the slow car
    ///      ahead and changes lane to go around — we don't need to move anyone.
    ///   4. Once the responder has passed (no longer nearby), the flag expires
    ///      and the car resumes normal speed.
    ///
    /// WHY NO RENDER OFFSET:
    ///   The previous version shifted the rendered model sideways. This caused
    ///   trailer-chain vehicles (cab + trailer) to split apart (each segment
    ///   used its own rotation for the offset direction) and triggered engine-
    ///   level NREs in Unity's render pipeline. The fix is to do NOTHING visual
    ///   — only slow the car down physically. The responder goes around.
    ///
    /// SAFETY: the ENTIRE SpeedPostfix is wrapped in try/catch. All scanner
    /// work is wrapped too. No exceptions can escape into the game.
    /// </summary>
    public static class EmergencyYield
    {
        private const string HarmonyId = "com.rvm.cs1.emergencyyield.v2";

        // ---- Scanner tunables ----
        private const float LeadSeconds = 3.0f;
        private const float MinForwardReach = 55f;
        private const float MaxForwardReach = 140f;
        private const float RearwardReach = 18f;
        private const float LateralReach = 14f;
        private const float HeightTolerance = 4f;
        private const float SameDirectionDot = 0.3f;    // >72° = oncoming, skip
        private const int GridResolution = 540;
        private const float GridCellSize = 32f;
        private const float GridOffset = 270f;

        // ---- Congestion check (is there space ahead to let the responder by?) ----
        private const float CongestionCheckRadius = 50f;   // look this far ahead
        private const int CongestionThreshold = 3;          // >= this many slow cars = jammed
        private const float SlowCarSpeed = 5f;              // m/s; below = "slow"

        // ---- Speed cap while yielding ----
        private const float YieldSpeedCap = 6f;              // ~22 km/h
        private const float YieldSpeedFloor = 2f;            // never below ~7 km/h
        private const uint SlowExpiryFrames = 240u;          // ~4s at 60fps

        // ---- Per-vehicle classification ----
        private static byte[] _kinds;                 // 0=unknown, 1=responder, 2=other
        private const byte Unclassified = byte.MaxValue;

        // ---- Per-vehicle "slow until" frame (set by scanner, read by Postfix) ----
        private static uint[] _slowUntilFrame;

        private static int _sliceCursor;
        private static bool _patched;
        private static Harmony _harmony;

        public static void Allocate()
        {
            try
            {
                _kinds = new byte[65536];
                for (int i = 0; i < _kinds.Length; i++) _kinds[i] = Unclassified;
                _slowUntilFrame = new uint[65536];
            }
            catch (Exception e)
            {
                Debug.LogError("[RVM] EmergencyYield allocate failed: " + e);
            }
        }

        public static void Release()
        {
            _kinds = null;
            _slowUntilFrame = null;
        }

        // ====================================================================
        // Patching
        // ====================================================================
        public static void PatchAll()
        {
            if (_patched) return;
            try
            {
                _harmony = new Harmony(HarmonyId);

                // CarAI.CheckOtherVehicle — 12-parameter signature, verified
                // against the decompiled game DLL. Parameter names MUST match
                // exactly (Harmony 2 binds by name).
                Type[] args =
                {
                    typeof(ushort),
                    typeof(Vehicle).MakeByRefType(),
                    typeof(Vehicle.Frame).MakeByRefType(),
                    typeof(float).MakeByRefType(),
                    typeof(bool).MakeByRefType(),
                    typeof(Vector3).MakeByRefType(),
                    typeof(float),
                    typeof(ushort),
                    typeof(Vehicle).MakeByRefType(),
                    typeof(Vector3),
                    typeof(Vector3),
                    typeof(int)
                };
                MethodInfo target = AccessTools.Method(typeof(CarAI), "CheckOtherVehicle", args);
                if (target == null)
                {
                    Debug.LogError("[RVM] EmergencyYield: CheckOtherVehicle not found.");
                    return;
                }
                HarmonyMethod post = new HarmonyMethod(
                    AccessTools.Method(typeof(EmergencyYield), "SpeedPostfix"));
                _harmony.Patch(target, null, post);

                _patched = true;
                Debug.Log("[RVM] EmergencyYield v2 patched (physical-only, no render offset).");
            }
            catch (Exception e)
            {
                Debug.LogError("[RVM] EmergencyYield patch failed: " + e);
            }
        }

        public static void UnpatchAll()
        {
            if (!_patched) return;
            try { if (_harmony != null) _harmony.UnpatchAll(HarmonyId); }
            catch (Exception e) { Debug.LogError("[RVM] EmergencyYield unpatch failed: " + e); }
            _patched = false;
            _harmony = null;
        }

        // ====================================================================
        // Scanner — processes 1/16 of vehicles per frame.
        // ====================================================================
        public static void Scan()
        {
            try
            {
                if (!ModSettings.emergencyYield || _kinds == null) return;

                VehicleManager vm = Singleton<VehicleManager>.instance;
                if (vm == null) return;
                Vehicle[] vehicles = vm.m_vehicles.m_buffer;
                if (vehicles == null) return;

                uint now = Singleton<SimulationManager>.instance.m_currentFrameIndex;

                int total = 65536;
                int slice = total / 16;
                int start = _sliceCursor * slice;
                _sliceCursor = (_sliceCursor + 1) & 15;

                for (int i = start; i < start + slice; i++)
                {
                    ushort id = (ushort)i;
                    Vehicle v = vehicles[id];
                    if ((v.m_flags & Vehicle.Flags.Created) == 0) continue;
                    if (KindOf(ref v) != 1) continue;               // only responders
                    if ((v.m_flags & Vehicle.Flags.Emergency2) == 0) continue; // siren on?

                    // Responder is active — scan the road ahead for cars to slow.
                    ConsiderNeighbors(id, vehicles, now);
                }
            }
            catch (Exception)
            {
                Diagnostics.RecordError("EmergencyYield.Scan");
            }
        }

        private static void ConsiderNeighbors(ushort responderId, Vehicle[] vehicles, uint now)
        {
            Vehicle r = vehicles[responderId];
            Vehicle.Frame rf = r.GetLastFrameData();
            Vector3 rpos = rf.m_position;
            Vector3 fwd = rf.m_rotation * Vector3.forward;
            float speed = rf.m_velocity.magnitude * 3.75f; // approx m/s
            float reach = Mathf.Clamp(speed * LeadSeconds, MinForwardReach, MaxForwardReach);

            VehicleManager vm = Singleton<VehicleManager>.instance;
            ushort[] grid = vm.m_vehicleGrid;
            if (grid == null) return;

            Vector3 ahead = rpos + fwd * reach;
            Vector3 behind = rpos - fwd * RearwardReach;
            Vector3 lo = Vector3.Min(ahead, behind);
            Vector3 hi = Vector3.Max(ahead, behind);

            int cx0 = CellIndex(lo.x - LateralReach), cx1 = CellIndex(hi.x + LateralReach);
            int cz0 = CellIndex(lo.z - LateralReach), cz1 = CellIndex(hi.z + LateralReach);

            for (int z = cz0; z <= cz1; z++)
            {
                for (int x = cx0; x <= cx1; x++)
                {
                    ushort cur = grid[z * GridResolution + x];
                    int guard = 0;
                    while (cur != 0)
                    {
                        Consider(cur, vehicles, responderId, rpos, fwd, reach, now);
                        cur = vehicles[cur].m_nextGridVehicle;
                        if (++guard > 4096) break;
                    }
                }
            }
        }

        private static void Consider(ushort candidate, Vehicle[] vehicles, ushort responderId,
            Vector3 rpos, Vector3 responderFwd, float reach, uint now)
        {
            if (candidate == responderId) return;
            Vehicle cv = vehicles[candidate];
            if ((cv.m_flags & Vehicle.Flags.Created) == 0) return;
            if (KindOf(ref cv) == 1) return; // don't slow other responders

            ushort leader = cv.GetFirstVehicle(candidate);
            if (leader == 0) leader = candidate;
            Vehicle lv = vehicles[leader];

            Vector3 lpos = lv.GetLastFrameData().m_position;
            if (Mathf.Abs(lpos.y - rpos.y) > HeightTolerance) return;

            Vector3 delta = lpos - rpos;
            // Is the responder BEHIND us? (local.z > 0 = ahead of responder)
            float forwardDist = Vector3.Dot(delta, responderFwd);
            if (forwardDist < 2f || forwardDist > reach) return; // not ahead of responder
            if (Mathf.Abs(Vector3.Dot(delta, responderFwd * 0f) -
                          Vector3.Dot(delta, Vector3.Cross(responderFwd, Vector3.up))) > LateralReach) return;

            // Same-direction check: our heading vs responder heading.
            Vector3 leaderFwd = lv.GetLastFrameData().m_rotation * Vector3.forward;
            float dot = Vector3.Dot(leaderFwd, responderFwd);
            if (dot < SameDirectionDot) return; // oncoming or perpendicular — skip

            // Congestion check: is there space ahead for the responder to go
            // around once we slow down? If the road is jammed, slowing won't
            // help — keep driving normally.
            if (IsRoadJammed(leader, vehicles, leaderFwd)) return;

            // Flag this car to slow down.
            if (leader < _slowUntilFrame.Length)
            {
                _slowUntilFrame[leader] = now + SlowExpiryFrames;
                Diagnostics.RecordEmergencyYield(forwardDist, 0f);
            }
        }

        /// <summary>
        /// Returns true if there are >= CongestionThreshold slow vehicles within
        /// CongestionCheckRadius metres ahead of the given car. If so, the road
        /// is jammed and slowing down won't open a path for the responder.
        /// </summary>
        private static bool IsRoadJammed(ushort carId, Vehicle[] vehicles, Vector3 fwd)
        {
            try
            {
                Vehicle car = vehicles[carId];
                Vector3 cpos = car.GetLastFrameData().m_position;
                VehicleManager vm = Singleton<VehicleManager>.instance;
                ushort[] grid = vm.m_vehicleGrid;
                if (grid == null) return false;

                Vector3 ahead = cpos + fwd * CongestionCheckRadius;
                int cx0 = CellIndex(Mathf.Min(cpos.x, ahead.x) - 6f);
                int cx1 = CellIndex(Mathf.Max(cpos.x, ahead.x) + 6f);
                int cz0 = CellIndex(Mathf.Min(cpos.z, ahead.z) - 6f);
                int cz1 = CellIndex(Mathf.Max(cpos.z, ahead.z) + 6f);

                int slow = 0;
                for (int z = cz0; z <= cz1; z++)
                {
                    for (int x = cx0; x <= cx1; x++)
                    {
                        ushort cur = grid[z * GridResolution + x];
                        int guard = 0;
                        while (cur != 0)
                        {
                            if (cur != carId)
                            {
                                Vehicle v = vehicles[cur];
                                if ((v.m_flags & Vehicle.Flags.Created) != 0)
                                {
                                    Vector3 vp = v.GetLastFrameData().m_position;
                                    Vector3 vd = vp - cpos;
                                    float fwdDist = Vector3.Dot(vd, fwd);
                                    if (fwdDist > 0f && fwdDist < CongestionCheckRadius &&
                                        Mathf.Abs(vd.y) < HeightTolerance)
                                    {
                                        float vs = v.GetLastFrameData().m_velocity.magnitude * 3.75f;
                                        if (vs < SlowCarSpeed) slow++;
                                        if (slow >= CongestionThreshold) return true;
                                    }
                                }
                            }
                            cur = vehicles[cur].m_nextGridVehicle;
                            if (++guard > 256) break;
                        }
                    }
                }
                return false;
            }
            catch { return false; }
        }

        // ====================================================================
        // Speed Postfix — caps maxSpeed for cars flagged by the scanner.
        // ====================================================================
        private static void SpeedPostfix(
            ushort vehicleID, ref Vehicle vehicleData, ref Vehicle.Frame frameData,
            ref float maxSpeed, ref bool blocked, ref Vector3 collisionPush,
            float maxBraking, ushort otherID, ref Vehicle otherData,
            Vector3 min, Vector3 max, int lodPhysics)
        {
            try
            {
                if (!ModSettings.emergencyYield) return;
                if (_slowUntilFrame == null || lodPhysics >= 2) return;

                // Resolve the leader of a trailer chain.
                ushort leader = vehicleData.GetFirstVehicle(vehicleID);
                if (leader == 0) leader = vehicleID;
                if (leader >= _slowUntilFrame.Length) return;

                uint now = Singleton<SimulationManager>.instance.m_currentFrameIndex;
                if (now > _slowUntilFrame[leader]) return; // flag expired

                // Confirm the "other" vehicle is genuinely an active responder.
                if (otherID == 0) return;
                if ((otherData.m_flags & Vehicle.Flags.Emergency2) == 0) return;

                float cap = Mathf.Max(YieldSpeedFloor, Mathf.Min(YieldSpeedCap, maxSpeed));
                if (cap < maxSpeed)
                {
                    maxSpeed = cap;
                    blocked = true;
                    Diagnostics.RecordEmergencySlow();
                }
            }
            catch (Exception)
            {
                Diagnostics.RecordError("EmergencyYield.SpeedPostfix");
            }
        }

        // ====================================================================
        // Helpers
        // ====================================================================
        private static byte KindOf(ref Vehicle v)
        {
            try
            {
                ushort infoIdx = v.m_infoIndex;
                if (infoIdx >= _kinds.Length) return 2;
                byte k = _kinds[infoIdx];
                if (k == Unclassified)
                {
                    VehicleInfo info = v.Info;
                    k = (info != null && IsResponderAI(info.m_vehicleAI)) ? (byte)1 : (byte)2;
                    _kinds[infoIdx] = k;
                }
                return k;
            }
            catch { return 2; }
        }

        private static bool IsResponderAI(VehicleAI ai)
        {
            if (ai == null) return false;
            return ai is PoliceCarAI || ai is AmbulanceAI || ai is FireTruckAI ||
                   ai is DisasterResponseVehicleAI || ai is HearseAI;
        }

        private static int CellIndex(float coord)
        {
            return Mathf.Clamp((int)((coord + GridOffset) / GridCellSize), 0, GridResolution - 1);
        }

        private static void ReadClock(out uint frame, out float sub)
        {
            SimulationManager sim = Singleton<SimulationManager>.instance;
            frame = sim.m_currentFrameIndex;
            sub = sim.m_referenceTimer;
        }
    }
}
