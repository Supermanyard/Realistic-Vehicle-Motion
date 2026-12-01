using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Shared per-vehicle cornering verdict between PathPatcher (path layer)
    /// and TurnPatcher (render layer). v1.0.13.
    ///
    /// Why this exists: "the merge is smooth but the very start of the lane
    /// change snaps" has two causes that look identical to the renderer —
    ///   - a genuine junction turn (must stay 100% vanilla / crisp), and
    ///   - the single-frame target jump at the START of a lane change
    ///     (should be eased just like the rest of the merge).
    /// Rotation speed alone cannot tell them apart. PathPatcher can: it
    /// compares the car heading with its own path target, where a corner is
    /// far beyond 16 deg while a lane-change target 30 m ahead is only ~6 deg
    /// off-axis. So PathPatcher publishes the verdict here and TurnPatcher
    /// consumes it.
    ///
    /// A frame stamp makes this self-disabling: if the path patch is off, or
    /// the vehicle was stopped/slow and never reported, TurnPatcher sees no
    /// fresh report and keeps its original conservative pass-through. No
    /// physics and no save data are touched — three small arrays by vehicle id.
    /// </summary>
    public static class VehicleTurnState
    {
        // 0 = no report, 1 = reported straight, 2 = reported cornering
        private static readonly byte[] _state = new byte[65536];
        private static readonly int[] _frame = new int[65536];

        // v1.0.17: heading turn-rate in degrees per simulation step, measured
        // by PathPatcher from the vehicle's OWN previous/current heading. Unlike
        // the heading-vs-target-point angle this signal cannot be fooled by a
        // stretched lookahead (a far target makes toTarget look straight even
        // mid-corner), so it reliably says "this car is actually turning" and
        // keeps emergency vehicles on the vanilla path through junctions.
        private static readonly float[] _turnRate = new float[65536];
        private static readonly int[] _turnRateFrame = new int[65536];

        // v1.2.0 PHYSICAL CURVE — PathPatcher publishes once per simulation
        // frame whether the car's own path has a real turn nearby. The physics
        // layer reads this to decide whether a gentle lateral dir clamp may
        // apply (straight road) or must be skipped (real corner).
        // 0 = no report, 1 = real turn nearby, 2 = straight ahead.
        private static readonly byte[] _straightAhead = new byte[65536];
        private static readonly int[] _straightFrame = new int[65536];

        public static void Report(ushort id, bool cornering)
        {
            if (id >= _state.Length) return;
            _state[id] = cornering ? (byte)2 : (byte)1;
            _frame[id] = Time.frameCount;
        }

        public static bool HasFreshReport(ushort id)
        {
            if (id >= _state.Length) return false;
            byte s = _state[id];
            if (s == 0) return false;
            int age = Time.frameCount - _frame[id];
            return age >= 0 && age <= 2;
        }

        public static bool IsCornering(ushort id)
        {
            return id < _state.Length && _state[id] == 2;
        }

        /// <summary>Published by PathPatcher from the car's own path geometry.
        /// True means no real turn inside the lookahead window, so a gentle
        /// lateral dir clamp is safe on this frame.</summary>
        public static void ReportStraightAhead(ushort id, bool straight)
        {
            if (id >= _straightAhead.Length) return;
            _straightAhead[id] = straight ? (byte)2 : (byte)1;
            _straightFrame[id] = Time.frameCount;
        }

        /// <summary>Fresh straight-road verdict from the current simulation
        /// frame. Stale reports are ignored so a car leaving a corner is never
        /// clamped using an old decision.</summary>
        public static bool IsStraightAhead(ushort id)
        {
            if (id >= _straightAhead.Length) return false;
            if (_straightAhead[id] != 2) return false;
            int age = Time.frameCount - _straightFrame[id];
            return age >= 0 && age <= 2;
        }

        /// <summary>Report this car's heading change (degrees) since the last
        /// simulation step. Stored with a frame stamp so a stale value never
        /// lingers after the vehicle stops turns or the patch is disabled.</summary>
        public static void ReportTurnRate(ushort id, float degrees)
        {
            if (id >= _turnRate.Length) return;
            _turnRate[id] = degrees;
            _turnRateFrame[id] = Time.frameCount;
        }

        /// <summary>Fresh, significant turn rate -> the car is physically
        /// cornering right now (not a lane-change drift). Threshold in deg/step.</summary>
        public static bool IsTurning(ushort id, float thresholdDeg)
        {
            if (id >= _turnRate.Length) return false;
            int age = Time.frameCount - _turnRateFrame[id];
            if (age < 0 || age > 2) return false;
            return _turnRate[id] >= thresholdDeg;
        }

        public static void Clear(ushort id)
        {
            if (id < _state.Length) _state[id] = 0;
            if (id < _turnRate.Length) { _turnRate[id] = 0f; _turnRateFrame[id] = 0; }
            if (id < _straightAhead.Length) { _straightAhead[id] = 0; _straightFrame[id] = 0; }
        }
    }
}
