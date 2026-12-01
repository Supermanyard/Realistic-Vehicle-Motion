using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// "Merge yield" helper: make a following car brake a little when the car
    /// ahead is cutting INTO its lane, closing the blind spot in the game's
    /// own collision code. Pure speed cap — never touches positions/frames.
    ///
    /// v1.0.12 FIX — "rear car clips through a car that is half-way merging":
    ///   The old test required the other car's heading to be 5-65 deg off ours.
    ///   In the final merge phase a car has already STRAIGHTENED (angle ~0-4
    ///   deg) but is still laterally inside our lane — exactly when the rear
    ///   car used to clip through. Now we also treat a near-parallel car as a
    ///   hazard when it is laterally close AND closing, using its lateral
    ///   velocity toward our path as the deciding signal.
    ///
    /// Geometry (all via the game's own grid query, one dot product per pair):
    ///   - ahead of us, within MaxAhead metres along our heading
    ///   - lateral offset from our heading line within MaxLateral
    ///   - EITHER angled across our path (5-65 deg)
    ///     OR near-parallel but drifting toward / sitting inside our lane with
    ///       a lateral velocity component, i.e. still merging
    ///   - actually closing (we are faster along the path)
    /// Then cap our speed to a braking-distance-safe value with a speed-adaptive
    /// buffer (larger buffer at speed), never a hard stop.
    /// </summary>
    public static class MergeYieldPatcher
    {
        private const string HarmonyId = "com.rvm.cs1.mergyield.v2";

        // v1.0.19 SAFETY widened: the old 34 m / 3.6 m window only caught a
        // merge once the other car was almost fully in our lane. At city speed
        // that is too late - the follower has already closed the gap. We now
        // look further ahead and across a wider band, and treat a car sitting
        // on our line as a hazard even when its sideways speed has already
        // dropped to zero (the last phase of a merge).
        private const float MaxLateral = 5.2f;      // metres across our path (~1.5 lanes)
        private const float MaxAhead = 48f;         // metres ahead to consider
        private const float MinHeadingAngle = 3f;   // degrees: clearly angled
        private const float MaxHeadingAngle = 75f;  // degrees: not a U-turn
        // Near-parallel merge detection: a car whose sideways velocity points
        // toward our path line and who is close enough laterally still counts.
        private const float ParallelAngleMax = 18f;   // deg: "almost parallel"
        private const float MinLateralSpeed = 0.20f;  // m/s sideways toward us
        private const float CloseLateral = 2.8f;      // m: inside our lane already
        // "Already on my line": no sideways velocity needed, still dangerous.
        private const float OccupiedLateral = 1.9f;
        private const float OccupiedAhead = 22f;
        // Speed-adaptive following buffer (metres), grows with our own speed.
        private const float BaseClosingGap = 4.5f;
        private const float ClosingGapPerSpeed = 0.22f;
        private const float MaxClosingGap = 10.0f;
        private const float MinClosingSpeed = 0.2f;

        private static bool _patched;
        private static Harmony _harmony;

        public static bool IsPatched { get { return _patched; } }

        public static void PatchAll()
        {
            if (_patched) return;
            try
            {
                _harmony = new Harmony(HarmonyId);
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
                MethodInfo target = AccessTools.Method(
                    typeof(CarAI), "CheckOtherVehicle", args);
                if (target == null)
                {
                    Debug.LogError("[RVM] MergeYield: CheckOtherVehicle not found.");
                    return;
                }
                HarmonyMethod post = new HarmonyMethod(
                    AccessTools.Method(typeof(MergeYieldPatcher), "Postfix"));
                _harmony.Patch(target, null, post);
                _patched = true;
                Debug.Log("[RVM] MergeYield v2 patched (merge-phase anti-clip).");
            }
            catch (Exception e)
            {
                Debug.LogError("[RVM] MergeYield patch failed: " + e);
            }
        }

        public static void UnpatchAll()
        {
            if (!_patched) return;
            try { if (_harmony != null) _harmony.UnpatchAll(HarmonyId); }
            catch (Exception e) { Debug.LogError("[RVM] MergeYield unpatch failed: " + e); }
            _patched = false;
            _harmony = null;
        }

        private static void Postfix(
            ushort vehicleID,
            ref Vehicle vehicleData,
            ref Vehicle.Frame frameData,
            ref float maxSpeed,
            ref bool blocked,
            ref Vector3 collisionPush,
            float maxBraking,
            ushort otherID,
            ref Vehicle otherData,
            Vector3 min,
            Vector3 max,
            int lodPhysics)
        {
            if (!ModSettings.mergeYield) return;
            if (otherID == vehicleID) return;
            if (lodPhysics >= 2) return;

            try
            {
                Vector3 myPos = frameData.m_position;
                Vehicle.Frame otherFrame = otherData.GetLastFrameData();
                Vector3 otherPos = otherFrame.m_position;
                Vector3 toOther = otherPos - myPos;

                Vector3 myFwd = frameData.m_rotation * Vector3.forward;
                myFwd.y = 0f;
                if (myFwd.sqrMagnitude < 0.01f) return;
                myFwd.Normalize();

                float ahead = Vector3.Dot(toOther, myFwd);
                if (ahead <= 0f || ahead > MaxAhead) return;

                // Signed lateral offset (which side of our path the other is).
                // Right-hand rule in the XZ plane.
                float lateralSigned = toOther.x * myFwd.z - toOther.z * myFwd.x;
                float lateral = Mathf.Abs(lateralSigned);
                if (lateral > MaxLateral) return;

                Vector3 otherFwd = otherFrame.m_rotation * Vector3.forward;
                otherFwd.y = 0f;
                if (otherFwd.sqrMagnitude < 0.01f) return;
                otherFwd.Normalize();
                float angle = Vector3.Angle(myFwd, otherFwd);

                float mySpeed = frameData.m_velocity.magnitude;
                float otherSpeed = otherFrame.m_velocity.magnitude;

                // --- Decide if this is a merge we must yield to ---
                bool angled = angle >= MinHeadingAngle && angle <= MaxHeadingAngle;
                bool parallelMerge = false;
                if (!angled && angle < ParallelAngleMax && lateral < CloseLateral)
                {
                    // Sideways velocity of the other car relative to our path.
                    // If it points toward our lane line it is still sliding in.
                    Vector3 otherVel = otherFrame.m_velocity;
                    otherVel.y = 0f;
                    float sideways = otherVel.x * myFwd.z - otherVel.z * myFwd.x;
                    // Moving toward us means reducing |lateralSigned|:
                    bool towardUs = lateralSigned > 0f ? sideways < 0f : sideways > 0f;
                    if (towardUs && Mathf.Abs(sideways) >= MinLateralSpeed)
                        parallelMerge = true;
                    // v1.0.19: at the END of a merge the sideways velocity is
                    // already zero while the car body is still on our line.
                    // That was the exact frame the follower clipped through.
                    if (lateral < OccupiedLateral && ahead < OccupiedAhead)
                        parallelMerge = true;
                }
                if (!angled && !parallelMerge) return;

                // Am I actually closing on it?
                float closing = mySpeed - otherSpeed * Mathf.Cos(angle * Mathf.Deg2Rad);
                if (closing < MinClosingSpeed) return;

                // v1.0.21 — speed-adaptive base: short gap at low speed, long
                // gap at speed (already the case), PLUS a small stable per-car
                // random factor so following distances are not all identical.
                float buffer = Mathf.Min(MaxClosingGap,
                    BaseClosingGap + mySpeed * ClosingGapPerSpeed);
                float jitter = VehicleGapJitter(vehicleID); // 0.85 .. 1.15
                buffer *= jitter;
                // A car deeper in the merge (smaller lateral offset) deserves
                // a slightly bigger buffer: widen by up to 1.5 m near our line.
                buffer += Mathf.Max(0f, (CloseLateral - lateral)) * 0.6f;

                float gap = Mathf.Max(0f, ahead - buffer);
                float safe = Mathf.Sqrt(2f * Mathf.Max(0.5f, maxBraking) * gap);
                float floor = Mathf.Min(2.5f, maxSpeed);
                float capped = Mathf.Max(safe, floor);
                if (capped < maxSpeed)
                {
                    maxSpeed = capped;
                    Diagnostics.RecordMergeYield(angle, ahead, mySpeed, capped);
                }
            }
            catch (Exception)
            {
                Diagnostics.RecordError("mergyield");
            }
        }

        /// <summary>
        /// v1.0.21 — stable per-vehicle following-distance jitter (0.85..1.15).
        /// Derived only from the vehicle id, so one car is consistently a bit
        /// more cautious than another instead of flickering frame to frame.
        /// </summary>
        private static float VehicleGapJitter(ushort id)
        {
            uint h = (uint)id * 747796405u + 2891336453u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            float unit = (h & 0xFFFFu) / 65535f;
            return 0.85f + 0.30f * unit;
        }
    }
}
