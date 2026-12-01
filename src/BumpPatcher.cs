using System;
using System.Reflection;
using ColossalFramework;
using HarmonyLib;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Road-condition rumble - render-only, deterministic, physics-free.
    ///
    /// DESIGN (approved): a road height function h(d) of travel distance.
    ///   front wheel samples h(travel + wheelBase/2)
    ///   rear wheel samples h(travel - wheelBase/2)
    /// The two samples are exactly one wheelbase apart, so the front wheel
    /// always hits a bump first and the rear wheel follows one wheelbase
    /// later. The TIME gap = wheelbase / speed: fast = short, slow (5km/h)
    /// = long. No timer code is needed - distance does it automatically.
    ///
    /// Body response injected into swayPosition (render-only):
    ///   pitch (sway.z) ~ (hFront - hRear) / wheelBase   -> nose dips/lifts
    ///   heave (sway.y) ~ (hFront + hRear) / 2            -> body rises/falls
    ///   roll  (sway.x) ~ independent lateral noise差     -> slight side sway
    ///
    /// AMPLITUDE IS DELIBERATELY SMALL:
    ///   good road (condition >= 240) -> exactly zero (no rumble at all)
    ///   amplitude uses a squared (255-condition)/255 curve + a hard cap,
    ///   so even the worst road only rumbles gently every few seconds.
    ///   Only road vehicles are affected; rail/water/air are untouched.
    ///
    /// DATA:
    ///   condition is cached per vehicle by a Postfix on
    ///   CarAI.CalculateSegmentPosition (the vanilla method that already
    ///   reads m_condition at CarAI.cs:1324).
    ///   Injection is a Prefix on the SAME static Vehicle.RenderInstance
    ///   overload TurnPatcher uses, under a different Harmony ID so both
    ///   patches coexist. Sway here is pre-multiplied by lean/nod and is
    ///   consumed as radians in VehicleAI.CalculateBodyMatrix.
    /// </summary>
    public static class BumpPatcher
    {
        private const string HarmonyId = "com.rvm.cs1.bump.v1";

        private const int MaxVehicles = 65536;
        private static readonly byte[] _condition = new byte[MaxVehicles];
        private static readonly bool[] _hasCondition = new bool[MaxVehicles];

        // v1.2.0 PHYSICAL CURVE — gentle lateral limit on the lane-change
        // direction. CarAI.CalculateSegmentPosition returns dir, which becomes
        // the Bezier control tangent for the merge. Only applied on straight
        // roads reported by PathPatcher; real corners stay 100% vanilla.
        private const float MaxDirTurnDegPerStep = 3f;
        // One reference per car per frame: every CalculateSegmentPosition call
        // in that frame is clamped against the SAME previous-frame tangent, so
        // the lane-change Bezier start/end stay consistent with each other.
        private static readonly Vector3[] _prevDir = new Vector3[MaxVehicles];
        private static readonly Vector3[] _frameDir = new Vector3[MaxVehicles];
        private static readonly int[] _lastDirFrame = new int[MaxVehicles];

        private static bool _patched = false;
        private static Harmony _harmony = null;

        public static bool IsPatched { get { return _patched; } }

        public static void PatchAll()
        {
            if (_patched) return;
            try
            {
                _harmony = new Harmony(HarmonyId);

                // --- Prefix on static Vehicle.RenderInstance (16 args) ---
                Type[] args =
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
                MethodInfo render = AccessTools.Method(typeof(Vehicle), "RenderInstance", args);
                if (render != null)
                {
                    MethodInfo pre = AccessTools.Method(typeof(BumpPatcher), "RenderPrefix");
                    _harmony.Patch(render, new HarmonyMethod(pre), null);
                }
                else
                {
                    Debug.LogWarning("[RVM] Bump: RenderInstance overload not found, rumble disabled.");
                }

                // --- Postfix on CarAI.CalculateSegmentPosition (6 args) to cache condition ---
                Type[] cpArgs =
                {
                    typeof(ushort),
                    typeof(Vehicle).MakeByRefType(),
                    typeof(PathUnit.Position),
                    typeof(uint),
                    typeof(byte),
                    typeof(Vector3).MakeByRefType(),
                    typeof(Vector3).MakeByRefType(),
                    typeof(float).MakeByRefType()
                };
                MethodInfo calc = AccessTools.Method(typeof(CarAI), "CalculateSegmentPosition", cpArgs);
                if (calc != null)
                {
                    MethodInfo post = AccessTools.Method(typeof(BumpPatcher), "CalcPostfix");
                    _harmony.Patch(calc, null, new HarmonyMethod(post));
                    MethodInfo dirPost = AccessTools.Method(typeof(BumpPatcher), "CalcDirPostfix");
                    _harmony.Patch(calc, null, new HarmonyMethod(dirPost));
                }
                else
                {
                    Debug.LogWarning("[RVM] Bump: CarAI.CalculateSegmentPosition not found, condition cache empty.");
                }

                _patched = true;
                Debug.Log("[RVM] Bump patch installed (render-only rumble, phase-shifted front/rear).");
            }
            catch (Exception e)
            {
                Debug.LogError("[RVM] Bump patch failed: " + e);
            }
        }

        public static void UnpatchAll()
        {
            if (!_patched) return;
            try { if (_harmony != null) _harmony.UnpatchAll(HarmonyId); }
            catch (Exception e) { Debug.LogError("[RVM] Bump unpatch failed: " + e); }
            Array.Clear(_condition, 0, _condition.Length);
            Array.Clear(_hasCondition, 0, _hasCondition.Length);
            Array.Clear(_prevDir, 0, _prevDir.Length);
            Array.Clear(_frameDir, 0, _frameDir.Length);
            Array.Clear(_lastDirFrame, 0, _lastDirFrame.Length);
            _patched = false;
            _harmony = null;
        }

        /// <summary>
        /// Postfix: cache the segment condition for this vehicle. The vanilla
        /// method already has the segment; we just mirror its m_condition read.
        /// </summary>
        private static void CalcPostfix(
            ushort vehicleID,
            PathUnit.Position position)
        {
            try
            {
                if (vehicleID == 0) return;
                NetSegment seg = Singleton<NetManager>.instance.m_segments.m_buffer[position.m_segment];
                _condition[vehicleID] = (byte)Mathf.Clamp(seg.m_condition, 0, 255);
                _hasCondition[vehicleID] = true;
            }
            catch { }
        }

        /// <summary>
        /// Postfix: cap the horizontal direction change of the lane-change
        /// Bezier tangent on straight roads. The vehicle's heading is derived
        /// from its real target path, so shaping this physics-layer tangent
        /// keeps the nose and the trajectory together — unlike render easing.
        /// Real corners are excluded by PathPatcher's per-frame geometry verdict.
        /// </summary>
        private static void CalcDirPostfix(ushort vehicleID, ref Vector3 dir)
        {
            try
            {
                if (vehicleID == 0 || dir.sqrMagnitude < 1e-6f) return;
                if (!VehicleTurnState.IsStraightAhead(vehicleID)) return;

                int frame = Time.frameCount;
                bool newFrame = _lastDirFrame[vehicleID] != frame;
                Vector3 old;
                if (newFrame)
                {
                    int age = frame - _lastDirFrame[vehicleID];
                    Vector3 carried = _frameDir[vehicleID];
                    bool usable = _lastDirFrame[vehicleID] != 0 && age >= 0 &&
                                  age <= 3 && carried.sqrMagnitude >= 1e-6f;
                    old = usable ? carried : dir.normalized;
                    _prevDir[vehicleID] = old;
                    _lastDirFrame[vehicleID] = frame;
                }
                else
                {
                    // Later calls in this frame use the SAME reference, so the
                    // start/end tangents of a lane-change Bezier stay aligned.
                    old = _prevDir[vehicleID];
                }

                Vector3 oldFlat = new Vector3(old.x, 0f, old.z);
                Vector3 newFlat = new Vector3(dir.x, 0f, dir.z);
                if (oldFlat.sqrMagnitude < 1e-6f || newFlat.sqrMagnitude < 1e-6f) return;
                oldFlat.Normalize();
                newFlat.Normalize();

                float angle = Vector3.Angle(oldFlat, newFlat);
                if (angle > MaxDirTurnDegPerStep)
                {
                    float sign = Vector3.Cross(oldFlat, newFlat).y >= 0f ? 1f : -1f;
                    Vector3 rotated = Quaternion.Euler(0f, sign * MaxDirTurnDegPerStep, 0f) * oldFlat;
                    dir = new Vector3(rotated.x, dir.y, rotated.z).normalized;
                    Diagnostics.RecordDirClamp();
                }
                if (newFrame) _frameDir[vehicleID] = dir.normalized;
            }
            catch { }
        }

        /// <summary>
        /// Prefix: add a small, phase-shifted rumble to the render sway.
        /// Reads travel distance from tyrePosition.y and vehicle id from id.
        /// Never touches physics or writes back to the vehicle.
        /// </summary>
        private static void RenderPrefix(
            VehicleInfo info,
            ref Vector3 swayPosition,
            Vector4 tyrePosition,
            InstanceID id)
        {
            try
            {
                if (ModSettings.bumpLevel <= 0) return; // off
                ushort vehicleID = id.Vehicle;
                if (vehicleID == 0) return;
                if (info == null || info.m_generatedInfo == null) return;
                if (!_hasCondition[vehicleID]) return;

                // Road vehicles only: our condition cache is only populated by
                // CarAI.CalculateSegmentPosition, so rail/water/air never appear.
                byte condition = _condition[vehicleID];

                // Squared falloff: good roads (>=240) -> zero, worst -> capped.
                if (condition >= 240) return;
                float bad = (255f - condition) / 255f;      // 0..1
                float rough = bad * bad;                    // good roads decay fast
                if (rough < 0.02f) return;

                // Strength preset: 1=weak, 2=medium, 3=strong.
                float strength = 1f;
                if (ModSettings.bumpLevel == 1) strength = 0.45f;
                else if (ModSettings.bumpLevel == 2) strength = 1f;
                else if (ModSettings.bumpLevel >= 3) strength = 1.9f;

                float wheelBase = Mathf.Max(1.5f, info.m_generatedInfo.m_wheelBase);
                float travel = tyrePosition.y;

                // Road-height noise: sum of two sines with an irrational-ish
                // frequency ratio so it never repeats visibly. Wavelength is
                // long (metres) => only a gentle bump every few seconds.
                float hFront = RoadHeight(travel + wheelBase * 0.5f);
                float hRear = RoadHeight(travel - wheelBase * 0.5f);

                // Cap the per-sample height so the worst road stays subtle.
                float cap = 0.55f;
                hFront = Mathf.Clamp(hFront, -cap, cap);
                hRear = Mathf.Clamp(hRear, -cap, cap);

                // Amplitude constants are deliberately tiny. sway.z / sway.x
                // are consumed as radians (x57.29578 in CalculateBodyMatrix).
                float amp = rough * strength;
                float pitch = Mathf.Clamp((hFront - hRear) / wheelBase, -1f, 1f) * 0.045f * amp;
                float heave = (hFront + hRear) * 0.5f * 0.012f * amp;
                float roll = RoadHeight(travel * 0.83f + 13.7f) * 0.018f * amp; // lateral, decoupled
                roll = Mathf.Clamp(roll, -0.03f, 0.03f);

                swayPosition.z += pitch;
                swayPosition.y += heave;
                swayPosition.x += roll;
            }
            catch { }
        }

        /// <summary>
        /// Deterministic pseudo-road-height in [-1,1]. No RNG, no state: the
        /// same travel distance always yields the same height, so multiplayer
        /// and savegames are unaffected and there is no per-frame jitter.
        /// </summary>
        private static float RoadHeight(float d)
        {
            float a = Mathf.Sin(d * 0.20944f);           // wavelength ~30 m
            float b = Mathf.Sin(d * 0.52360f + 1.7f);   // wavelength ~12 m
            float c = Mathf.Sin(d * 0.08727f + 0.4f);   // wavelength ~72 m
            return (a * 0.5f + b * 0.32f + c * 0.18f);
        }
    }
}
