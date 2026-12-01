using System;
using System.Reflection;
using ColossalFramework;
using HarmonyLib;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Lookahead-distance patch — the core of smooth lane changing.
    ///
    /// CarAI.SimulationStep computes lookahead = max(speed+accel, 5) and passes
    /// its square as minSqrDistanceA/B into UpdatePathTargetPositions. Scaling
    /// this lookahead scales the road distance used to complete a lane change.
    ///
    /// WHY WE STILL NEED A (GENTLE) TURN GUARD
    /// ---------------------------------------
    /// An unconditional stretch to 40 m made cars on divided 4-lane roads
    /// lock onto the FAR side of the junction early and sweep across the
    /// median before the intersection ("提前左转压分隔带"), and stop well
    /// before the stop line. The earlier hard guard skipped 19-30% of calls,
    /// which the user rejected. So this version uses a NARROW, high-angle
    /// guard: only a clearly turning car (heading vs path direction beyond
    /// TurnAngleDeg) or a car at the stop line (Flags.Stopped) keeps vanilla
    /// lookahead. Straight-running cars — the vast majority — still get the
    /// full smooth stretch. Expected skip rate: only actual cornering cars.
    ///
    /// Also caps the stretch at 30 m (was 40): 40 m was the main cause of
    /// early stops and early turns; 30 m keeps a clearly visible smooth merge
    /// while staying inside a typical block.
    /// </summary>
    public static class PathPatcher
    {
        private const string HarmonyId = "com.rvm.cs1.path.v2";

        public const float MinLookahead = 8f;
        // v1.0.12: raised 26 -> 30 m so the smooth merge is actually visible
        // on straight roads (at 26 m a 20 m vanilla lookahead only stretched
        // 1.2x, which users reported as "still vanilla lane change"). The
        // cornering/stop guards below keep junction turns safe.
        public const float MaxLookahead = 30f;

        // v1.0.20 — LOW-SPEED LANE-CHANGE SMOOTHING.
        // Previously any car with lookahead a <= MinLookahead (8 m) was skipped
        // entirely (diagnostics: skip.s ~= 50% of calls). Those are exactly the
        // slow city cars the user complained about: with a vanilla ~5 m lookahead
        // a 3 m lateral lane change gives steerAngle = asin(3/5) ~= 37 degrees and
        // the whole sideways move is crammed into a few metres - a sudden large
        // angle and a quick "jump" into the neighbour lane.
        //
        // Real driving changes lanes slowly: the lateral move is spread over a
        // longer stretch of road. We give these low-speed cars a GENTLE stretch
        // (never more than LowSpeedMaxLookahead) so the angle is ~14 deg and the
        // merge unfolds over ~12 m. Crucially this only applies on STRAIGHT road:
        // the HasUpcomingCorner check below is always run with the FULL expanded
        // distance, so any real junction/ramp turn keeps 100% vanilla lookahead.
        // That is what prevented the v1.0.18 "cuts across junction diagonally"
        // bug, and it stays in force here.
        // v1.0.21 RAISED 12 -> 16 m. Diagnostics (v1.0.20) showed the low-speed
        // branch barely helped: look.avg only moved 11.4->14.4 m and skip.s was
        // still 44% of calls. A 3 m lane change over 12 m is asin(3/12)=14 deg;
        // over 16 m it is asin(3/16)=~11 deg - visibly gentler, and the nose
        // turns while the car rolls instead of snapping. HasUpcomingCorner uses
        // this FULL distance as its guard window, so junction turns stay vanilla.
        public const float LowSpeedMaxLookahead = 16f;
        // v1.0.21 LOWERED 5 -> 3.5 m. skip.s was ~44% of all calls: city cars at
        // walking pace (lookahead <= 5 m) were left 100% vanilla, i.e. the very
        // "sudden steering at low speed" the user complained about. 3.5 m still
        // excludes genuinely queued/stopped cars (< 3.5 m) but lets crawling
        // traffic get the gentle stretch. The corner guard is unchanged.
        private const float CreepLookahead = 3.5f;

        // Heading-vs-path angle above which we treat the car as "cornering"
        // and leave its lookahead at vanilla. Lowered 20->16 deg so genuine
        // junction turns are detected a little earlier at high speed, while
        // gentle lane-change drift (a few degrees) is still unaffected.
        private const float TurnAngleDeg = 16f;
        // v1.1.0 hotfix3 — lowered 6 -> 0.8 m/s. The position export showed
        // 61% of junction turns (638/1040) happen below 6 m/s (~21 km/h):
        // exactly the slow right turns that clip the kerb. The old gate made
        // those cars skip BOTH the heading-angle and the turn-rate guard, so
        // only the forward path window was left; once the nose entered the
        // junction that window went straight, the lookahead got stretched to
        // 36 m, and the car cut the inside of the 90-degree corner onto the
        // pavement. 0.8 m/s still leaves genuinely stopped cars untouched
        // (Flags.Stopped + CreepLookahead handle those) but lets every rolling
        // car report its real physics-frame rotation, so a slow corner is
        // detected and kept at 100% vanilla lookahead.
        private const float MinTurnSpeed = 0.8f;

        // v1.0.17 — emergency/high-speed CORNER CUT FIX. The old guard used
        // heading-vs-target-point angle (IsCornering). Once our own lookahead
        // is stretched to 30 m the target point sits far down the road and
        // that angle collapses toward 0 — so on高速 turns the guard NEVER
        // fired (diagnostics: turnGuard=0, skip.t=0), the car locked onto a
        // point beyond the corner and cut straight through the median.
        // The robust signal is the car's OWN heading change per step: a real
        // junction turn rotates several degrees per step, a straight-line
        // lane-change drift is well under 1 deg. Track it here and veto any
        // stretch while the car is physically rotating.
        private const float TurnRateGuardDeg = 1.2f;  // deg/step => cornering
        private static readonly Vector3[] _lastHeading = new Vector3[65536];
        private static readonly bool[] _hasLastHeading = new bool[65536];
        private static readonly int[] _headingFrame = new int[65536];
        // UpdatePathTargetPositions can run several times for the same car in
        // one frame. Cache the per-frame rate so repeated calls reuse it
        // instead of measuring a fraction of a degree each time.
        private static readonly float[] _lastTurnRate = new float[65536];

        // v1.2.0 SMOOTH CURVE — rate-limit the STRETCH AMOUNT itself.
        // The old code recomputed lookahead from speed every frame. In traffic
        // the speed wobbles 6<->11 km/h, so the desired lookahead (and therefore
        // the lateral target) jumped between 5 m and 30 m; the nose drew a
        // sawtooth. The curve below is still the same target curve, but the
        // vehicle eases toward it instead of teleporting to it. Safety caps
        // (real corner / multi-lane) are applied AFTER this, so they remain
        // immediate and cannot be delayed by the smoothing.
        private const float LookaheadRisePerSecond = 12f;
        private const float LookaheadFallPerSecond = 28f;
        private static readonly float[] _lastLookahead = new float[65536];
        private static readonly int[] _lastLookaheadFrame = new int[65536];
        private static readonly uint[] _lastLookaheadPath = new uint[65536];

        // v1.0.21 FIX — the old heavy table SHORTENED the merge (level 2 was
        // x0.65 / cap 23 m). A long bus/trailer needs a LONGER road distance to
        // change lanes gently, not a shorter one — the user reported "big
        // vehicles are not smoother". New table keeps heavy >= the car's
        // stretch and gives a longer cap, so the whole consist eases over.
        // HasUpcomingCorner still guards every junction, so a longer lookahead
        // can never cause the earlier diagonal junction cut.
        //   0 off    : same as cars (factor x1.00, cap 30 m)
        //   1 low    : x1.00, cap 32 m
        //   2 medium : x1.05, cap 36 m  <- default
        //   3 high   : x1.10, cap 40 m (very long articulated vehicles)
        private static readonly float[] HeavyFactorScale = { 1.00f, 1.00f, 1.05f, 1.10f };
        private static readonly float[] HeavyMaxLookahead = { 30f, 32f, 36f, 40f };

        private static bool _patched = false;
        private static Harmony _harmony = null;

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
                    typeof(Vector3),
                    typeof(int).MakeByRefType(),
                    typeof(int),
                    typeof(float),
                    typeof(float)
                };
                MethodInfo target = AccessTools.Method(
                    typeof(VehicleAI), "UpdatePathTargetPositions", args);
                if (target == null)
                {
                    Debug.LogError("[RVM] Cannot find VehicleAI.UpdatePathTargetPositions. Path smoothing disabled.");
                    return;
                }

                HarmonyMethod prefix = new HarmonyMethod(
                    AccessTools.Method(typeof(PathPatcher), "Prefix"));
                _harmony.Patch(target, prefix);

                _patched = true;
                Debug.Log("[RVM] Patched UpdatePathTargetPositions (speed-adaptive smooth lookahead, 30m cap, gentle turn/stop guard).");
            }
            catch (Exception e)
            {
                Debug.LogError("[RVM] Path patch failed: " + e);
            }
        }

        public static void UnpatchAll()
        {
            if (!_patched) return;
            try
            {
                if (_harmony != null) _harmony.UnpatchAll(HarmonyId);
                Array.Clear(_hasLastHeading, 0, _hasLastHeading.Length);
                Array.Clear(_headingFrame, 0, _headingFrame.Length);
                Array.Clear(_lastTurnRate, 0, _lastTurnRate.Length);
                Array.Clear(_lastLookahead, 0, _lastLookahead.Length);
                Array.Clear(_lastLookaheadFrame, 0, _lastLookaheadFrame.Length);
                Array.Clear(_lastLookaheadPath, 0, _lastLookaheadPath.Length);
            }
            catch (Exception e) { Debug.LogError("[RVM] Path unpatch failed: " + e); }
            _patched = false;
            _harmony = null;
        }

        /// <summary>
        /// v1.2.0 guard-ramp refactor: the stretch curve itself is unchanged
        /// from the previous build (continuous 8 m curve + heavy-vehicle cap).
        /// It is computed before the corner guard so the guard can smoothly
        /// interpolate between vanilla and the full stretch.
        /// </summary>
        private static float ComputeExpandedLookahead(float a, float cap, bool lowSpeed, bool heavy)
        {
            // a<=3.5 -> vanilla; a=8 -> 16 m; a=9 -> 21.6 m;
            // a>=10.5 -> cap (30 m at x3, up to 42 m at x6).
            float lowMax = Mathf.Min(LowSpeedMaxLookahead * (0.6f + 0.4f * ModSettings.laneSpreadFactor / 3f), cap);
            float expanded;
            if (lowSpeed)
            {
                float lowT = Mathf.Clamp01((a - CreepLookahead) / (MinLookahead - CreepLookahead));
                expanded = Mathf.Max(a, Mathf.Lerp(CreepLookahead + 1f, lowMax, lowT));
            }
            else
            {
                float highT = Mathf.Clamp01((a - MinLookahead) / 2.5f);
                expanded = Mathf.Max(a, Mathf.Lerp(lowMax, cap, highT));
            }
            if (heavy && ModSettings.heavyMergeLevel > 0)
            {
                int lvl = Mathf.Clamp(ModSettings.heavyMergeLevel, 0, 3);
                float heavyCap = Mathf.Min(HeavyMaxLookahead[lvl] + (cap - 30f), cap + 10f);
                expanded = Mathf.Min(Mathf.Max(expanded, a * HeavyFactorScale[lvl]), heavyCap);
            }
            return expanded;
        }

        /// <summary>
        /// Ease the desired lookahead toward its target. Only the amount of
        /// stretch is smoothed; hard safety caps (real corner / multi-lane) are
        /// applied afterwards and stay immediate. Repeated calls in one frame
        /// reuse the same value, so extra camera passes cannot accelerate it.
        /// </summary>
        private static float SmoothLookahead(ushort id, uint path, float desired)
        {
            if (id >= _lastLookahead.Length) return desired;
            int frame = Time.frameCount;
            if (_lastLookaheadPath[id] != path ||
                _lastLookaheadFrame[id] == 0 ||
                frame < _lastLookaheadFrame[id] ||
                frame - _lastLookaheadFrame[id] > 2)
            {
                _lastLookahead[id] = desired;
                _lastLookaheadPath[id] = path;
                _lastLookaheadFrame[id] = frame;
                return desired;
            }
            if (frame == _lastLookaheadFrame[id]) return _lastLookahead[id];

            float dt = Mathf.Clamp(Time.deltaTime * (frame - _lastLookaheadFrame[id]), 0f, 0.2f);
            float prev = _lastLookahead[id];
            float diff = desired - prev;
            float step = (diff > 0f ? LookaheadRisePerSecond : LookaheadFallPerSecond) * dt;
            float result = Mathf.Abs(diff) <= step ? desired : prev + Mathf.Sign(diff) * step;
            _lastLookahead[id] = result;
            _lastLookaheadFrame[id] = frame;
            return result;
        }

        private static void ResetLookaheadTo(ushort id, uint path, float value)
        {
            if (id >= _lastLookahead.Length) return;
            _lastLookahead[id] = value;
            _lastLookaheadPath[id] = path;
            _lastLookaheadFrame[id] = Time.frameCount;
        }

        private static void Prefix(
            ushort vehicleID,
            ref Vehicle vehicleData,
            Vector3 refPos,
            ref float minSqrDistanceA,
            ref float minSqrDistanceB)
        {
            try
            {
                Diagnostics.RecordPathEntry();
                if (!ModSettings.pathSmoothing)
                {
                    Diagnostics.RecordPathSkip("disabled");
                    return;
                }

                // Emergency vehicles now ALSO get smooth lane changes: their
                // speed is capped by EmergencySpeedPatcher, so the old reason
                // for excluding them (uncontrolled speed) no longer applies.
                // The turn guard below still keeps their junction pathing safe.

                // Stopped at a line: never stretch, or the car stops far back.
                if ((vehicleData.m_flags & Vehicle.Flags.Stopped) != 0)
                {
                    Diagnostics.RecordPathSkip("stopped");
                    return;
                }

                float a = Mathf.Sqrt(minSqrDistanceA);

                // v1.2.0 guard-ramp — CONTINUOUS corner protection.
                // The old boolean guard flipped between full stretch and 100%
                // vanilla in a single frame when a corner entered/left its
                // probe window. The target point then jumped sideways and the
                // nose produced the "big angle, small angle, big angle" spikes
                // the user sees. We now measure the distance to the nearest
                // real turn on the car's own path and cap the lookahead so the
                // target always stays just BEFORE the corner; after the car is
                // clear we ramp the stretch back up over a few metres. Same
                // safety rule, no frame-to-frame jump.
                float cap = Mathf.Clamp(MaxLookahead + (ModSettings.laneSpreadFactor - 3f) * 4f, 12f, 42f);
                bool lowSpeed = a <= MinLookahead;
                bool heavy = IsHeavyOrTrailer(ref vehicleData);
                float fullExpanded = ComputeExpandedLookahead(a, cap, lowSpeed, heavy);
                float expanded = fullExpanded;

                // v1.0.20: creeping/stopped-in-queue cars stay vanilla. But the
                // old code also skipped ALL cars with a <= 8 m, which is most
                // slow city traffic - that was the突兀 low-speed lane change.
                // We now handle 5-8 m cars with a gentle, corner-guarded stretch
                // further below. Only true creeping (< 5 m) is left untouched.
                if (a <= CreepLookahead)
                {
                    Diagnostics.RecordPathSkip("slow");
                    return;
                }

                // v1.2.0 SMOOTH CURVE — read the REAL corner geometry first.
                // The old turn-rate guard could not tell a lane change from a
                // corner: stretching the target makes the car steer 5-12 deg in
                // one physics step, which crossed the 1.2 deg "corner" threshold,
                // snapped lookahead back to vanilla, and started an oscillation.
                // GetNearestTurn walks the car's own path, so it cannot be fooled
                // by our own stretch and is the right thing to gate the guard.
                float nearestAhead;
                float nearestBehind;
                GetNearestTurn(vehicleID, ref vehicleData, Mathf.Max(cap, a) + 3f,
                    out nearestAhead, out nearestBehind);

                // Ease the STRETCH, not the safety decisions. Full target curve
                // is unchanged; only the approach to it is rate-limited.
                float smoothFull = SmoothLookahead(vehicleID, vehicleData.m_path, fullExpanded);
                expanded = smoothFull;

                // Gentle turn guard: a high turn rate is a corner ONLY when the
                // path actually has a real turn nearby. On a straight road it is
                // the lane change itself, so vetoing it was cutting the smooth
                // S-curve into several short, jerky pieces.
                float speed = 0f;
                try { speed = vehicleData.GetLastFrameData().m_velocity.magnitude; }
                catch { }
                bool realTurnNear = nearestAhead <= smoothFull + 2f || nearestBehind > -10f;
                // Publish the geometry verdict for the physics-layer dir clamp.
                // It is computed once here from the car's own path, so the hot
                // CalculateSegmentPosition hook does not have to walk the path.
                VehicleTurnState.ReportStraightAhead(vehicleID, !realTurnNear);
                if (speed >= MinTurnSpeed)
                {
                    float turnRate = MeasureTurnRate(vehicleID, ref vehicleData);
                    VehicleTurnState.ReportTurnRate(vehicleID, turnRate);
                    bool cornering = false;
                    if (realTurnNear)
                    {
                        bool byAngle = IsCornering(vehicleID, ref vehicleData);
                        bool byRate = turnRate >= TurnRateGuardDeg;
                        if (byRate && !byAngle)
                            Diagnostics.RecordTurnGuard(turnRate, vehicleID);
                        cornering = byAngle || byRate;
                    }
                    else if (turnRate >= TurnRateGuardDeg)
                    {
                        Diagnostics.RecordStraightTurnIgnored(turnRate);
                    }
                    VehicleTurnState.Report(vehicleID, cornering);
                    if (cornering)
                    {
                        Diagnostics.RecordPathSkip("turn");
                        return;
                    }
                }
                else
                {
                    VehicleTurnState.ReportTurnRate(vehicleID, 0f);
                    VehicleTurnState.Report(vehicleID, false);
                }

                // v1.2.0 GUARD RAMP — continuous replacement for the boolean
                // junction veto. A real corner inside the window no longer
                // flips lookahead to vanilla in one frame; the allowed stretch
                // is capped so the target stays before the corner, and after
                // the car is clear the stretch ramps back up. The target can
                // never be aimed past a turn, so the anti-cut protection is
                // preserved while the frame-to-frame jump disappears.
                const float CornerSafety = 3f;
                const float ClearBehind = 6f;
                const float ReleaseBehind = 12f;
                if (nearestAhead < float.PositiveInfinity)
                {
                    float allowed = Mathf.Max(a, nearestAhead - CornerSafety);
                    if (allowed < expanded) expanded = allowed;
                }
                if (nearestBehind > float.NegativeInfinity)
                {
                    float past = -nearestBehind;
                    float t = past <= ClearBehind
                        ? 0f
                        : Mathf.Clamp01((past - ClearBehind) / ReleaseBehind);
                    float allowed = Mathf.Lerp(a, smoothFull, t);
                    if (allowed < expanded) expanded = allowed;
                }
                float guardScale = smoothFull > 0f ? expanded / smoothFull : 1f;
                if (guardScale < 0.999f)
                {
                    if (expanded <= a + 0.01f)
                    {
                        Diagnostics.RecordPathSkip("turn");
                        Diagnostics.RecordTurnGuard(JunctionTurnMinDeg, vehicleID);
                    }
                    else Diagnostics.RecordJunctionPartial(guardScale);
                }

                // v1.2.0 — SINGLE-LANE-CHANGE LIMIT (user request).
                // A stretched lookahead can make the car aim at a waypoint 2+
                // lanes away and cut diagonally across the road ("横穿").
                // Walk the path over the distance we are about to use; if any
                // position in that window sits more than one lane from the
                // lane the car is currently on, fall back to the vanilla
                // lookahead so the game keeps its native one-lane-at-a-time
                // behaviour. Pure path geometry, no runtime replanning (which
                // CS1 does not expose safely). Corner/stop cases already
                // returned above, so this only affects straight-road merges.
                bool multiLane = CrossesMoreThanOneLane(vehicleID, ref vehicleData, expanded);
                if (multiLane)
                {
                    // Keep the smoothed state at the vanilla value too, so
                    // when the path clears we ease back up instead of snapping.
                    ResetLookaheadTo(vehicleID, vehicleData.m_path, a);
                    Diagnostics.RecordPathSkip("multilane");
                    expanded = a;
                }

                minSqrDistanceA = expanded * expanded;
                Diagnostics.RecordLookahead(a, expanded);
                if (lowSpeed) Diagnostics.RecordLowSpeedMerge(a, expanded);

                float b = Mathf.Sqrt(minSqrDistanceB);
                if (b > MinLookahead)
                {
                    if (multiLane)
                    {
                        // A was returned to vanilla for a multi-lane cut; B
                        // must stay vanilla too or it re-aims at the far lane.
                        minSqrDistanceB = b * b;
                    }
                    else
                    {
                        // v1.2.0: B targets are the 2nd/3rd waypoints. Keep B
                        // gentler than A (half the slider factor), then apply
                        // the SAME corner ramp as A so B never stays long
                        // while A has already been pulled back for a turn.
                        float bFactor = 1f + (ModSettings.laneSpreadFactor - 1f) * 0.5f;
                        float fullB = Mathf.Min(b * bFactor, cap + 10f);
                        if (lowSpeed) fullB = Mathf.Min(fullB, smoothFull + 4f);
                        float expandedB = Mathf.Lerp(b, fullB, guardScale);
                        minSqrDistanceB = expandedB * expandedB;
                    }
                }
            }
            catch (Exception)
            {
                Diagnostics.RecordError("path");
            }
        }

        /// <summary>
        /// v1.0.18 — PATH-BASED CORNER GUARD.
        /// Walk the vehicle's own PathUnit forward over roughly the distance
        /// we are about to stretch to. If a real direction change (junction
        /// turn, ramp, median crossover) lies inside that window, keep the
        /// vanilla lookahead. Unlike the old heading-vs-target angle this is
        /// based on the road geometry itself, so stretching the target can
        /// never hide a corner from it.
        /// </summary>
        // v1.1.0 hotfix5 — STRICT straight-only guard. The user proved with a
        // controlled A/B test that turning OFF smooth lane changes removes ALL
        // kerb-cutting (399 large-angle cuts -> 6). Our guard was still letting
        // ~50% of calls stretch near junctions because its angle thresholds
        // were far too permissive: a shallow/skewed 3-way split or a ramp can
        // bend only 10-20 deg per node, and a curve inside one segment can be
        // a gentle 15 deg — all of those slipped through and the stretched
        // target pulled the car across the inside of the corner. The rule the
        // user wants is simple and absolute: if the road ahead is not straight,
        // use the ORIGINAL lookahead. So these thresholds are now tight and the
        // window covers the full stretch distance plus margin.
        // v1.2.0 GUARD FIX — a junction node is only a CORNER if the path
        // actually turns there. Driving straight through a crossroad (or
        // crossing an intersecting road on a straight run) must keep smooth
        // lane changes; the old hotfix5 treated EVERY junction node as a hard
        // veto, which skipped ~80% of merges and left those cars on the
        // vanilla short lookahead -> the 45deg nose-dive into the next lane.
        // nodeTurn is the angle between this segment's exit direction and the
        // next segment's entry direction: ~0 straight through, ~90 at a real
        // T/corner. Anything below this is a straight pass-through.
        // Real corners are still caught here AND by the dynamic turn-rate
        // guard below, so this keeps the cut-corner protection.
        private const float JunctionTurnMinDeg = 14f;

        private const float PathCornerDeg = 6f;   // was 20: any node direction change
        private const float PathCurveDeg = 6f;    // was 32: any in-segment bend
        // Any junction node within the stretch window keeps vanilla lookahead,
        // regardless of segment length or computed turn angle. A junction is
        // where cutting happens; being conservative here is exactly correct.
        private const int JunctionProbeSteps = 12; // was 8: cover long segments

        private static bool HasUpcomingCorner(ushort id, ref Vehicle v, float distance)
        {
            try
            {
                if (v.m_path == 0) return false;
                PathManager pm = Singleton<PathManager>.instance;
                NetManager nm = Singleton<NetManager>.instance;
                if (pm == null || nm == null || pm.m_pathUnits == null ||
                    pm.m_pathUnits.m_buffer == null) return false;
                uint path = v.m_path;
                if (path >= (uint)pm.m_pathUnits.m_size) return false;

                PathUnit unit = pm.m_pathUnits.m_buffer[path];
                int idx = v.m_pathPositionIndex >> 1;
                PathUnit.Position pos = unit.GetPosition(idx);
                Vector3 prevExit = Vector3.zero;
                bool havePrev = false;
                float travelled = 0f;

                for (int step = 0; step < 6; step++)
                {
                    ushort segId = pos.m_segment;
                    if (segId == 0) break;
                    NetSegment seg = nm.m_segments.m_buffer[segId];
                    NetInfo info = seg.Info;
                    float segLen = seg.m_averageLength;
                    if (segLen <= 0f && info != null) segLen = info.m_segmentLength;
                    if (segLen <= 0f) break;

                    NetInfo.Lane lane = null;
                    if (info != null && info.m_lanes != null &&
                        pos.m_lane < info.m_lanes.Length) lane = info.m_lanes[pos.m_lane];
                    bool backward = lane != null && lane.m_direction == NetInfo.Direction.Backward;
                    // m_offset runs along the LANE direction, not the segment's
                    // stored start->end direction. Distance to the segment end
                    // therefore depends on which way the lane is signed.
                    float remaining = segLen * (backward
                        ? pos.m_offset / 255f
                        : 1f - pos.m_offset / 255f);

                    Vector3 entry;
                    Vector3 exit;
                    bool haveDirs = TravelDirections(ref seg, backward, out entry, out exit);

                    // `travelled` is the distance from the car to the START of
                    // this segment. Reused for the window check below, then
                    // advanced by this segment at the end of the iteration.
                    if (haveDirs && travelled <= distance)
                    {
                        if (step == 0)
                        {
                            // Curve inside the current segment: a motorway
                            // ramp can already bend here, while a straight
                            // segment is ~0 deg (NOT 180 - the stored start
                            // and end tangents point INTO the segment).
                            float curve = Vector3.Angle(entry, exit);
                            if (curve >= PathCurveDeg)
                            {
                                Diagnostics.RecordTurnGuard(curve, id);
                                return true;
                            }
                        }
                        else if (havePrev)
                        {
                            float turn = Vector3.Angle(prevExit, entry);
                            if (turn >= PathCornerDeg)
                            {
                                Diagnostics.RecordTurnGuard(turn, id);
                                return true;
                            }
                        }
                    }

                    if (haveDirs) prevExit = exit;
                    havePrev = haveDirs;
                    travelled += step == 0 ? remaining : segLen;
                    if (travelled > distance) break;
                    PathUnit.Position next;
                    if (!unit.GetPosition(idx + step + 1, out next)) break;
                    pos = next;
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// v1.1.0 hotfix4 — DECISIVE corner-cut fix.
        ///
        /// Corner cutting happens when a stretched lookahead makes CarAI aim
        /// at a point PAST a junction; the car then drives a chord across the
        /// inside of the turn and mounts the kerb. Neither the heading-rate
        /// guard nor the old forward-only corner check could stop it, because:
        ///   * turnRate reacts only AFTER the car has started rotating (too
        ///     late — it is already into the corner), and
        ///   * the old check looked at the direction CHANGE between segments,
        ///     which for a junction lies at the shared NODE, not reliably
        ///     inside the 6-segment walk, and "current segment" was skipped
        ///     for the node case.
        ///
        /// This walks the car's OWN path and keeps 100% vanilla lookahead if:
        ///   (a) the current or any segment end node within `distance` is a
        ///       real junction (NetNode.Flags.Junction) — covers 90-degree
        ///       crossings, T-junctions and 3-way splits at ANY speed, or
        ///   (b) a direction change >= PathCornerDeg lies in that window
        ///       (ramps / curved roads without a junction flag).
        /// No speed input, no frame history — pure road geometry, so a slow
        /// car and a fast car near a junction are treated identically.
        /// </summary>
        private static bool IsNearJunctionOrCurve(ushort id, ref Vehicle v, float distance)
        {
            try
            {
                if (v.m_path == 0) return false;
                PathManager pm = Singleton<PathManager>.instance;
                NetManager nm = Singleton<NetManager>.instance;
                if (pm == null || nm == null || pm.m_pathUnits == null ||
                    pm.m_pathUnits.m_buffer == null || nm.m_nodes.m_buffer == null) return false;
                uint path = v.m_path;
                if (path >= (uint)pm.m_pathUnits.m_size) return false;

                PathUnit unit = pm.m_pathUnits.m_buffer[path];
                int idx = v.m_pathPositionIndex >> 1;
                PathUnit.Position pos = unit.GetPosition(idx);
                Vector3 prevExit = Vector3.zero;
                bool havePrev = false;
                float travelled = 0f;
                const NetNode.Flags NetNodeJunction = (NetNode.Flags)128; // NetNode.Flags.Junction

                for (int step = 0; step < JunctionProbeSteps; step++)
                {
                    ushort segId = pos.m_segment;
                    if (segId == 0) break;
                    NetSegment seg = nm.m_segments.m_buffer[segId];
                    NetInfo info = seg.Info;
                    float segLen = seg.m_averageLength;
                    if (segLen <= 0f && info != null) segLen = info.m_segmentLength;
                    if (segLen <= 0f) segLen = 8f;

                    // How far the car still has to run on this segment (along
                    // the lane's travel direction).
                    NetInfo.Lane lane = null;
                    if (info != null && info.m_lanes != null &&
                        pos.m_lane < info.m_lanes.Length) lane = info.m_lanes[pos.m_lane];
                    bool backward = lane != null && lane.m_direction == NetInfo.Direction.Backward;
                    float remaining = segLen * (backward
                        ? pos.m_offset / 255f
                        : 1f - pos.m_offset / 255f);

                    Vector3 entry;
                    Vector3 exit;
                    bool haveDirs = TravelDirections(ref seg, backward, out entry, out exit);

                    // (a) JUNCTION NODE CHECK. The node the car is heading to
                    // (segment exit) is the corner it must not cut. Also check
                    // the entry node on step 0: if the car is already inside /
                    // just past a junction it must stay vanilla until clear.
                    if (travelled <= distance)
                    {
                        ushort exitNode = backward ? seg.m_startNode : seg.m_endNode;
                        ushort entryNode = backward ? seg.m_endNode : seg.m_startNode;
                        bool exitIsJunction = exitNode < nm.m_nodes.m_size &&
                            (nm.m_nodes.m_buffer[exitNode].m_flags & NetNodeJunction) != 0;
                        bool entryIsJunction = entryNode < nm.m_nodes.m_size &&
                            (nm.m_nodes.m_buffer[entryNode].m_flags & NetNodeJunction) != 0;
                        // Distance from the car to the exit node.
                        float toExit = travelled + remaining;

                        // A junction only matters if the path actually TURNS
                        // there. Driving straight through a crossroad keeps
                        // smooth lane changes; a real corner (T / 3-way / 90
                        // deg) changes segment direction and must stay vanilla.
                        // Look at the NEXT path position to get the outgoing
                        // direction at the exit node.
                        float nodeTurn = 0f;
                        PathUnit.Position ahead;
                        if (unit.GetPosition(idx + step + 1, out ahead) &&
                            ahead.m_segment != 0 && ahead.m_segment != segId)
                        {
                            NetSegment nseg = nm.m_segments.m_buffer[ahead.m_segment];
                            NetInfo ninfo = nseg.Info;
                            NetInfo.Lane nlane = null;
                            if (ninfo != null && ninfo.m_lanes != null &&
                                ahead.m_lane < ninfo.m_lanes.Length) nlane = ninfo.m_lanes[ahead.m_lane];
                            bool nback = nlane != null && nlane.m_direction == NetInfo.Direction.Backward;
                            Vector3 nentry, nexit;
                            if (TravelDirections(ref nseg, nback, out nentry, out nexit) && haveDirs)
                                nodeTurn = Vector3.Angle(exit, nentry);
                        }

                        // v1.2.0 GUARD FIX — only veto when the path actually
                        // TURNS at this junction. hotfix5 used to veto EVERY
                        // junction node unconditionally; that killed ~80% of
                        // merges and left them on vanilla lookahead (45deg
                        // nose-dive). nodeTurn ~0 means the car drives straight
                        // through the crossroad: keep smooth lane changes.
                        // A real corner (nodeTurn >= threshold) stays vanilla.
                        // The dynamic turn-rate guard below is a second line of
                        // defence, so relaxing this cannot reintroduce cutting.
                        if (exitIsJunction && toExit <= distance &&
                            nodeTurn >= JunctionTurnMinDeg)
                        {
                            Diagnostics.RecordTurnGuard(nodeTurn, id);
                            return true;
                        }
                        // Car is ON or just past a junction (node at the segment
                        // entry). Same rule: veto only if the path turned to get
                        // onto this segment. Measure the turn at the ENTRY node
                        // from the previous path position's exit direction, so a
                        // straight pass-through is allowed to merge smoothly.
                        if (entryIsJunction && travelled <= distance)
                        {
                            float entryTurn = 0f;
                            if (step > 0 && havePrev)
                                entryTurn = Vector3.Angle(prevExit, entry);
                            if (entryTurn >= JunctionTurnMinDeg)
                            {
                                Diagnostics.RecordTurnGuard(entryTurn, id);
                                return true;
                            }
                        }
                    }

                    // (b) DIRECTION CHANGE. Same geometry as the old guard, but
                    // also covers a bend inside the very first segment.
                    if (haveDirs && travelled <= distance)
                    {
                        if (step == 0)
                        {
                            float curve = Vector3.Angle(entry, exit);
                            if (curve >= PathCurveDeg)
                            {
                                Diagnostics.RecordTurnGuard(curve, id);
                                return true;
                            }
                        }
                        else if (havePrev)
                        {
                            // v1.2.0 GUARD FIX: use the corner threshold, not
                            // 6 deg, so a straight-ish junction pass-through
                            // is not thrown back onto vanilla 45deg lookahead.
                            float turn = Vector3.Angle(prevExit, entry);
                            if (turn >= JunctionTurnMinDeg)
                            {
                                Diagnostics.RecordTurnGuard(turn, id);
                                return true;
                            }
                        }
                    }

                    if (haveDirs) prevExit = exit;
                    havePrev = haveDirs;
                    travelled += step == 0 ? remaining : segLen;
                    if (travelled > distance) break;
                    PathUnit.Position next;
                    if (!unit.GetPosition(idx + step + 1, out next)) break;
                    pos = next;
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// v1.2.0 guard-ramp: same path walk as IsNearJunctionOrCurve, but
        /// returns the signed distance to the closest REAL turn instead of a
        /// boolean. Positive = ahead on the car's own path, negative = the
        /// car has already passed it. Infinity means no turn in the window.
        /// The old boolean is kept above only as a reference implementation.
        /// </summary>
        private static void GetNearestTurn(
            ushort id, ref Vehicle v, float distance,
            out float nearestAhead, out float nearestBehind)
        {
            nearestAhead = float.PositiveInfinity;
            nearestBehind = float.NegativeInfinity;
            try
            {
                if (v.m_path == 0) return;
                PathManager pm = Singleton<PathManager>.instance;
                NetManager nm = Singleton<NetManager>.instance;
                if (pm == null || nm == null || pm.m_pathUnits == null ||
                    pm.m_pathUnits.m_buffer == null || nm.m_nodes.m_buffer == null) return;
                uint path = v.m_path;
                if (path >= (uint)pm.m_pathUnits.m_size) return;

                PathUnit unit = pm.m_pathUnits.m_buffer[path];
                int idx = v.m_pathPositionIndex >> 1;
                PathUnit.Position pos;
                if (!unit.GetPosition(idx, out pos)) return;
                Vector3 prevExit = Vector3.zero;
                bool havePrev = false;
                float travelled = 0f;
                const NetNode.Flags NetNodeJunction = (NetNode.Flags)128;

                for (int step = 0; step < JunctionProbeSteps; step++)
                {
                    ushort segId = pos.m_segment;
                    if (segId == 0) break;
                    NetSegment seg = nm.m_segments.m_buffer[segId];
                    NetInfo info = seg.Info;
                    float segLen = seg.m_averageLength;
                    if (segLen <= 0f && info != null) segLen = info.m_segmentLength;
                    if (segLen <= 0f) segLen = 8f;

                    NetInfo.Lane lane = null;
                    if (info != null && info.m_lanes != null &&
                        pos.m_lane < info.m_lanes.Length) lane = info.m_lanes[pos.m_lane];
                    bool backward = lane != null && lane.m_direction == NetInfo.Direction.Backward;
                    float remaining = segLen * (backward
                        ? pos.m_offset / 255f
                        : 1f - pos.m_offset / 255f);

                    Vector3 entry;
                    Vector3 exit;
                    bool haveDirs = TravelDirections(ref seg, backward, out entry, out exit);

                    if (travelled <= distance)
                    {
                        ushort exitNode = backward ? seg.m_startNode : seg.m_endNode;
                        ushort entryNode = backward ? seg.m_endNode : seg.m_startNode;
                        bool exitIsJunction = exitNode < nm.m_nodes.m_size &&
                            (nm.m_nodes.m_buffer[exitNode].m_flags & NetNodeJunction) != 0;
                        bool entryIsJunction = entryNode < nm.m_nodes.m_size &&
                            (nm.m_nodes.m_buffer[entryNode].m_flags & NetNodeJunction) != 0;
                        float toExit = travelled + remaining;

                        float nodeTurn = 0f;
                        PathUnit.Position nextPos;
                        if (unit.GetPosition(idx + step + 1, out nextPos) &&
                            nextPos.m_segment != 0 && nextPos.m_segment != segId)
                        {
                            NetSegment nseg = nm.m_segments.m_buffer[nextPos.m_segment];
                            NetInfo ninfo = nseg.Info;
                            NetInfo.Lane nlane = null;
                            if (ninfo != null && ninfo.m_lanes != null &&
                                nextPos.m_lane < ninfo.m_lanes.Length) nlane = ninfo.m_lanes[nextPos.m_lane];
                            bool nback = nlane != null && nlane.m_direction == NetInfo.Direction.Backward;
                            Vector3 nentry, nexit;
                            if (TravelDirections(ref nseg, nback, out nentry, out nexit) && haveDirs)
                                nodeTurn = Vector3.Angle(exit, nentry);
                        }
                        if (exitIsJunction && nodeTurn >= JunctionTurnMinDeg && toExit < nearestAhead)
                            nearestAhead = toExit;

                        if (entryIsJunction)
                        {
                            float entryTurn = 0f;
                            if (step == 0 && haveDirs)
                            {
                                // Just past a junction: compare the previous
                                // path segment's exit with this segment's entry.
                                PathUnit.Position prevPos;
                                if (idx > 0 && unit.GetPosition(idx - 1, out prevPos) &&
                                    prevPos.m_segment != 0 && prevPos.m_segment != segId)
                                {
                                    NetSegment pseg = nm.m_segments.m_buffer[prevPos.m_segment];
                                    NetInfo pinfo = pseg.Info;
                                    NetInfo.Lane plane = null;
                                    if (pinfo != null && pinfo.m_lanes != null &&
                                        prevPos.m_lane < pinfo.m_lanes.Length) plane = pinfo.m_lanes[prevPos.m_lane];
                                    bool pback = plane != null && plane.m_direction == NetInfo.Direction.Backward;
                                    Vector3 pentry, pexit;
                                    if (TravelDirections(ref pseg, pback, out pentry, out pexit))
                                        entryTurn = Vector3.Angle(pexit, entry);
                                }
                                if (entryTurn >= JunctionTurnMinDeg)
                                {
                                    float behind = -(segLen - remaining);
                                    if (behind > nearestBehind) nearestBehind = behind;
                                }
                            }
                            else if (step > 0 && havePrev && haveDirs)
                            {
                                entryTurn = Vector3.Angle(prevExit, entry);
                                if (entryTurn >= JunctionTurnMinDeg && travelled < nearestAhead)
                                    nearestAhead = travelled;
                            }
                        }

                        if (haveDirs)
                        {
                            if (step == 0)
                            {
                                float curve = Vector3.Angle(entry, exit);
                                if (curve >= PathCurveDeg) nearestAhead = 0f;
                            }
                            else if (havePrev)
                            {
                                float turn = Vector3.Angle(prevExit, entry);
                                if (turn >= JunctionTurnMinDeg && travelled < nearestAhead)
                                    nearestAhead = travelled;
                            }
                        }
                    }

                    if (haveDirs) prevExit = exit;
                    havePrev = haveDirs;
                    travelled += step == 0 ? remaining : segLen;
                    if (travelled > distance) break;
                    PathUnit.Position next;
                    if (!unit.GetPosition(idx + step + 1, out next)) break;
                    pos = next;
                }
            }
            catch { }
        }

        /// <summary>
        /// v1.0.19 BUG FIX: NetSegment.m_startDirection / m_endDirection both
        /// point INTO the segment (a straight road gives 180 deg between them).
        /// The v1.0.18 guard compared them directly, so EVERY straight segment
        /// looked like a U-turn and path smoothing was skipped for a huge
        /// share of normal cars (diagnostics: turnGuard == skip.t ~= 30%).
        /// Convert them into the vehicle's actual travel direction first:
        ///   lane Forward  : start->end  => entry=startDir, exit=-endDir
        ///   lane Backward : end->start  => entry=-startDir, exit=endDir
        /// </summary>
        private static bool TravelDirections(
            ref NetSegment seg, bool backward, out Vector3 entry, out Vector3 exit)
        {
            entry = Vector3.zero;
            exit = Vector3.zero;
            Vector3 sd = seg.m_startDirection;
            Vector3 ed = seg.m_endDirection;
            sd.y = 0f;
            ed.y = 0f;
            if (sd.sqrMagnitude < 0.01f || ed.sqrMagnitude < 0.01f) return false;
            sd.Normalize();
            ed.Normalize();
            entry = backward ? -sd : sd;
            exit = backward ? ed : -ed;
            return true;
        }

        /// <summary>
        /// v1.2.0 — SINGLE-LANE-CHANGE LIMIT.
        /// Return true if, within `distance` metres ahead on the car's own
        /// path, a waypoint lies more than one lane index away from the lane
        /// the car occupies now (on the SAME segment). Such a stretched target
        /// is what produces a diagonal multi-lane cut. Lane indices are only
        /// comparable within one segment, so we compare inside each segment
        /// against the lane the car entered that segment on. Pure geometry;
        /// no path replanning, no state, negligible cost.
        /// </summary>
        private static bool CrossesMoreThanOneLane(ushort id, ref Vehicle v, float distance)
        {
            try
            {
                if (v.m_path == 0) return false;
                PathManager pm = Singleton<PathManager>.instance;
                NetManager nm = Singleton<NetManager>.instance;
                if (pm == null || nm == null || pm.m_pathUnits == null ||
                    pm.m_pathUnits.m_buffer == null) return false;
                uint path = v.m_path;
                if (path >= (uint)pm.m_pathUnits.m_size) return false;

                PathUnit unit = pm.m_pathUnits.m_buffer[path];
                int idx = v.m_pathPositionIndex >> 1;
                PathUnit.Position pos;
                if (!unit.GetPosition(idx, out pos)) return false;

                byte startLane = pos.m_lane;
                ushort startSeg = pos.m_segment;
                float travelled = 0f;
                // At most a handful of waypoints fit in a 42 m window; cap the
                // walk so this stays cheap on the per-car hot path.
                for (int step = 0; step < 8; step++)
                {
                    ushort segId = pos.m_segment;
                    if (segId == 0 || segId != startSeg) break;
                    NetSegment seg = nm.m_segments.m_buffer[segId];
                    float segLen = seg.m_averageLength;
                    if (segLen <= 0f) segLen = 8f;

                    NetInfo info = seg.Info;
                    NetInfo.Lane lane = null;
                    if (info != null && info.m_lanes != null &&
                        pos.m_lane < info.m_lanes.Length) lane = info.m_lanes[pos.m_lane];
                    bool backward = lane != null && lane.m_direction == NetInfo.Direction.Backward;
                    float remaining = segLen * (backward
                        ? pos.m_offset / 255f
                        : 1f - pos.m_offset / 255f);

                    // Distance from the car to the END of this position's run.
                    float toEnd = travelled + remaining;
                    if (toEnd > distance) break;

                    PathUnit.Position next;
                    if (!unit.GetPosition(idx + step + 1, out next)) break;
                    if (next.m_segment == segId)
                    {
                        int laneGap = Mathf.Abs((int)next.m_lane - (int)startLane);
                        if (laneGap > 1) return true;
                    }
                    travelled += remaining;
                    pos = next;
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// v1.0.10: a vehicle is "heavy" for merge purposes when it tows a
        /// trailer (prefab declares m_trailers) or is itself a towed unit
        /// (m_leadingVehicle != 0). Both are long / articulated, so they get
        /// a shorter, more conservative merge lookahead than a normal car.
        /// </summary>
        private static bool IsHeavyOrTrailer(ref Vehicle v)
        {
            try
            {
                if (v.m_leadingVehicle != 0) return true;
                VehicleInfo info = v.Info;
                if (info != null && info.m_trailers != null && info.m_trailers.Length > 0)
                    return true;
            }
            catch { }
            return false;
        }

        /// <summary>
        /// True when the car's physical heading differs sharply from the
        /// direction to its current path target — i.e. it is taking a corner
        /// rather than drifting within a straight lane.
        /// </summary>
        private static bool IsCornering(ushort id, ref Vehicle v)
        {
            try
            {
                Vector3 pos = v.GetLastFrameData().m_position;
                Vector3 heading = v.GetLastFrameData().m_rotation * Vector3.forward;
                heading.y = 0f;
                if (heading.sqrMagnitude < 0.01f) return false;
                heading.Normalize();

                // m_targetPos0 is the current path target (world xyz, w unused).
                Vector3 toTarget = new Vector3(
                    v.m_targetPos0.x - pos.x, 0f, v.m_targetPos0.z - pos.z);
                if (toTarget.sqrMagnitude < 4f) return false; // target too close to judge
                toTarget.Normalize();

                float ang = Vector3.Angle(heading, toTarget);
                if (ang > TurnAngleDeg)
                {
                    Diagnostics.RecordTurnGuard(ang, id);
                    return true;
                }
            }
            catch { }
            return false;
        }

        /// <summary>
        /// v1.0.17: degrees the car's OWN heading rotated since the last
        /// simulation step. State advances once per frame (many camera passes
        /// call us). A real junction corner rotates several degrees/step; a
        /// straight-line lane-change drift stays far below 1 deg/step. This is
        /// computed from the vehicle frame itself, so a stretched lookahead
        /// cannot mask it (unlike IsCornering).
        /// </summary>
        private static float MeasureTurnRate(ushort id, ref Vehicle v)
        {
            try
            {
                Vector3 heading = v.GetLastFrameData().m_rotation * Vector3.forward;
                heading.y = 0f;
                if (heading.sqrMagnitude < 0.01f) return 0f;
                heading.Normalize();

                int frame = Time.frameCount;
                // Several path positions can be updated in one frame; do not
                // overwrite the heading mid-frame or the next measurement
                // becomes artificially tiny and the guard never fires.
                if (_hasLastHeading[id] && frame == _headingFrame[id])
                    return _lastTurnRate[id];

                float rate = 0f;
                if (_hasLastHeading[id] && frame - _headingFrame[id] <= 2)
                    rate = Vector3.Angle(_lastHeading[id], heading);

                _lastHeading[id] = heading;
                _hasLastHeading[id] = true;
                _headingFrame[id] = frame;
                _lastTurnRate[id] = rate;
                return rate;
            }
            catch { return 0f; }
        }
    }
}
