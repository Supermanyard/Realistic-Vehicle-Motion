using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Detailed diagnostics: config summary header, per-module counters,
    /// distributions (min/avg/max), trigger samples and an error count,
    /// flushed as one aggregated block every 3 seconds (never per frame).
    ///
    /// Output: Application.persistentDataPath/RealisticVehicleMotionDiag_yyyyMMdd.log
    /// Files older than 2 days are removed on startup (see LogRetention).
    /// Off by default; enable "diagnostic log" in settings.
    /// </summary>
    public static class Diagnostics
    {
        // One file per day plus a bounded set of rotating slots. LogRetention
        // deletes files older than 2 days and caps the file count per stream.
        private static string LogPath = "";
        private static string _logDay = "";
        private static int _slot; // 0 = daily file, 1..3 = rotating slots

        private static string CurrentLogPath
        {
            get
            {
                string day = DateTime.Now.ToString("yyyyMMdd");
                if (_logDay != day)
                {
                    _logDay = day;
                    _slot = 0;
                    _headerWritten = false;
                }
                int slot = _slot;
                string path = LogRetention.ResolvePath("RealisticVehicleMotionDiag", ".log", ref slot);
                if (slot != _slot) { _slot = slot; _headerWritten = false; }
                LogPath = path;
                return path;
            }
        }

        private static int _prefix;
        private static int _pathEntries;
        private static int _junctionSkips;    // full skip (sharp turn)
        private static int _junctionPartial;  // reduced factor (gradual)
        private static int _pathMods;
        private static float _lookOriginalSum;
        private static float _lookExpandedSum;
        private static float _lookMax;
        private static float _lookMin;
        private static int _turnPass;
        private static int _catchUps;
        private static int _small;
        private static float _maxGameDelta;
        private static float _sumGameDelta;
        private static float _maxCatchLag;

        private static int _yieldCalls;
        private static float _yieldAngleSum;
        private static float _yieldAheadSum;
        private static float _yieldSlowSum;
        private static float _yieldMaxSlow;
        private static string _yieldSample = "";

        private static int _emergencyYields;   // cars asked to pull over for a responder
        private static float _emergencyAheadSum;
        private static int _emergencySlows;    // physical speed caps applied

        // Path skip reasons (why smoothing did NOT apply)
        private static int _skipDisabled;
        private static int _skipEmergency;
        private static int _skipSlow;
        private static int _skipStopped;
        private static int _skipTurn;
        private static int _skipMultiLane;  // v1.2.0 single-lane-change limit
        private static int _turnGuardCount;
        private static int _straightTurnIgnored; // turn-rate spikes on straight roads
        private static int _dirClamps;           // physics-layer lateral tangent caps
        private static float _turnGuardAngleSum;
        private static string _turnGuardSample = "";

        // Emergency speed cap counters
        private static int _emergCapHits;   // times the speed cap actually lowered a responder's target
        private static float _emergCapSum;  // average amount removed (m/s)
        private static float _emergCapMax;
        private static float _emergSpeedSeen; // max __result seen on responders (pre-cap)
        private static long _totalEmergCapHits;

        // v1.0.20 low-speed lane-change smoothing: slow cars (5-8m lookahead)
        // that now get a gentle, corner-guarded stretch.
        private static int _lowSpeedMerges;

        // v1.0.19 driver reaction counters
        private static int _reactPatchCount = -1;
        private static int _reactStarts;
        private static float _reactDelaySum;
        private static int _reactHolds;
        private static float _reactHoldSum;

        private static int _errors;
        private static long _totalPathMods;
        private static long _totalYields;
        private static long _totalEmergencyYields;

        private static float _lastDump;
        private static bool _headerWritten;
        private static readonly StringBuilder _sample = new StringBuilder();

        private const float Interval = 3f;

        private static void WriteHeader()
        {
            if (_headerWritten) return;
            try
            {
                StringBuilder h = new StringBuilder();
                h.Append("=== Realistic Vehicle Motion v").Append(ModInfo.Version).Append(" diagnostics ===\n");
                h.Append("time=").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")).Append("\n");
                h.Append("--- config ---\n");
                h.Append("  pathSmoothing   = ").Append(ModSettings.pathSmoothing).Append("\n");
                h.Append("  laneSpreadFactor= ").Append(ModSettings.laneSpreadFactor.ToString("F2")).Append("\n");
                h.Append("  minLookahead    = ").Append(PathPatcher.MinLookahead.ToString("F1")).Append("m\n");
                h.Append("  maxLookahead    = ").Append(PathPatcher.MaxLookahead.ToString("F1")).Append("m\n");
                h.Append("  lowSpeedMerge   = ON (3.5-8m cars gently stretched to <=16m, corner-guarded)\n");
                h.Append("  junctionGuard   = ON (angle/stop/path guard keeps junction turns at vanilla lookahead)\n");
                h.Append("  mergeYield      = ").Append(ModSettings.mergeYield).Append("\n");
                h.Append("  headingSmoothing= ").Append(ModSettings.headingSmoothing).Append("\n");
                h.Append("  headingLevel    = ").Append(ModSettings.headingLevel).Append(" (0 low/1 med/2 high)\n");
                h.Append("  heavyMerge      = ").Append(ModSettings.heavyMergeLevel).Append(" (0 off/1 low/2 med/3 high)\n");
                h.Append("  headingGate     = >").Append(TuningOptionPanel.FormatSpeed(TurnPatcher.MinHeadingSpeed))
                 .Append(L.Get(ModSettings.speedUnit == 1 ? "speedUnitShortMph" : "speedUnitShortKm")).Append("\n");
                h.Append("  driverReaction  = ").Append(ModSettings.driverReaction)
                 .Append(" max=").Append(ModSettings.reactionMaxSeconds.ToString("F1")).Append("s\n");
                h.Append("  language        = ").Append(ModSettings.language).Append("\n");
                h.Append("--- legend (per 3s block) ---\n");
                h.Append("  render  : prefix = RenderInstance calls (patch alive)\n");
                h.Append("  path    : entry/mod = UpdatePathTargetPositions calls / lookaheads stretched\n");
                h.Append("            skip.d/e/s/t/st/ml = disabled / emergency / slow(<=3.5m creep) / turning / stopped / multi-lane cut\n");
                h.Append("            turnGuard = cornering cars kept at vanilla lookahead (median cut-in fix)\n");
                h.Append("            rateIgnored = straight-road turn-rate spikes ignored (lane change itself)\n");
                h.Append("            dirClamp = physics-layer lateral tangent caps on straight roads\n");
                h.Append("            partial = gradual corner ramp (stretch smoothly reduced before a turn)\n");
                h.Append("            lowMerge = slow cars (3.5-8m) given a gentle corner-guarded stretch\n");
                h.Append("            look.avg/min/max = stretched metres (orig->new)\n");
                h.Append("  heading : small = smoothing steps; turnPass = fast turns untouched\n");
                h.Append("  yield   : calls = followers slowed; angle/ahead/slow = details\n");
                h.Append("  emergCap: patch = CalculateTargetSpeed overloads patched (must be >0); hits = caps applied\n");
                h.Append("            seen = responders already under cap; avg/max = game-units removed (x6.25 = km/h); peak = max pre-cap gu\n");
                h.Append("  react   : patch = CalculateTargetSpeed overloads patched (must be >0); starts = drivers that began moving\n");
                h.Append("            avgDelay = mean random reaction; holds/avgHold = target-speed holds while reacting\n");
                h.Append("            v1.0.21: starts>0 confirms real start delays fire; 0 means no stopped->moving events yet\n");
                h.Append("  errors  = swallowed exceptions (should stay 0)\n");
                h.Append("--- live blocks ---\n");
                string path = CurrentLogPath;
                File.AppendAllText(path, h.ToString());
                _headerWritten = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] diag header failed: " + e.Message);
            }
        }

        public static void OnConfigLoaded() { _headerWritten = false; _logDay = ""; }

        public static void RecordPrefix()
        {
            LiveStats.RecordPrefix();
            if (!ModSettings.detailedLogging) return;
            WriteHeader();
            _prefix++;
            MaybeDump();
        }

        public static void RecordPathEntry()
        {
            LiveStats.RecordPathEntry();
            if (!ModSettings.detailedLogging) return;
            WriteHeader();
            _pathEntries++;
        }

        public static void RecordPathSkip(string reason)
        {
            if (!ModSettings.detailedLogging) return;
            if (reason == "disabled") _skipDisabled++;
            else if (reason == "emergency") _skipEmergency++;
            else if (reason == "slow") _skipSlow++;
            else if (reason == "stopped") _skipStopped++;
            else if (reason == "turn") _skipTurn++;
            else if (reason == "multilane") _skipMultiLane++;
        }

        /// <summary>Car was cornering, so lookahead stayed at vanilla.</summary>
        public static void RecordTurnGuard(float angle, ushort id)
        {
            LiveStats.RecordTurnGuard();
            if (!ModSettings.detailedLogging) return;
            _turnGuardCount++;
            _turnGuardAngleSum += angle;
            if (_turnGuardCount <= 2)
                _turnGuardSample = "TRN[v" + id + " " + angle.ToString("F0") + "deg] ";
        }

        /// <summary>Turn-rate spike on a straight road — lane change, not a corner.
        /// It is deliberately NOT allowed to cut the smooth curve.</summary>
        public static void RecordStraightTurnIgnored(float angle)
        {
            if (!ModSettings.detailedLogging) return;
            _straightTurnIgnored++;
        }

        /// <summary>Physics-layer lane-change tangent was capped this frame.</summary>
        public static void RecordDirClamp()
        {
            if (!ModSettings.detailedLogging) return;
            _dirClamps++;
        }

        /// <summary>Called by the emergency speed Postfix whenever it caps a responder.</summary>
        public static void RecordEmergencyCap(float original, float capped)
        {
            LiveStats.RecordEmergencyCap(original, capped);
            if (!ModSettings.detailedLogging) return;
            _emergCapHits++;
            _totalEmergCapHits++;
            float removed = Mathf.Max(0f, original - capped);
            _emergCapSum += removed;
            if (removed > _emergCapMax) _emergCapMax = removed;
            if (original > _emergSpeedSeen) _emergSpeedSeen = original;
        }

        private static int _emergPatchCount = -1;
        private static int _emergSeenCount;

        /// <summary>Number of CalculateTargetSpeed overloads successfully patched.</summary>
        public static void RecordEmergencyPatch(int count)
        {
            _emergPatchCount = count;
        }

        /// <summary>Responder already under the cap (postfix alive, no clamp needed).</summary>
        public static void RecordEmergencySeen(float speed)
        {
            if (!ModSettings.detailedLogging) return;
            _emergSeenCount++;
            if (speed > _emergSpeedSeen) _emergSpeedSeen = speed;
        }

        /// <summary>v1.0.19: number of CalculateTargetSpeed overloads patched
        /// by the per-driver reaction system (must be > 0).</summary>
        public static void RecordReactionPatch(int count)
        {
            _reactPatchCount = count;
        }

        /// <summary>A stopped vehicle got its own random start delay.</summary>
        public static void RecordReactionStart(float seconds)
        {
            LiveStats.RecordReactionStart(seconds);
            if (!ModSettings.detailedLogging) return;
            _reactStarts++;
            _reactDelaySum += seconds;
        }

        /// <summary>AI target was held near zero while the driver reacts.</summary>
        public static void RecordReactionHold(float removed)
        {
            LiveStats.RecordReactionHold();
            if (!ModSettings.detailedLogging) return;
            _reactHolds++;
            _reactHoldSum += removed;
        }

        public static void RecordJunctionSkip()
        {
            if (!ModSettings.detailedLogging) return;
            _junctionSkips++;
        }

        public static void RecordJunctionPartial(float dot)
        {
            if (!ModSettings.detailedLogging) return;
            _junctionPartial++;
        }

        public static void RecordLookahead(float original, float expanded)
        {
            LiveStats.RecordLookahead(original, expanded);
            if (!ModSettings.detailedLogging) return;
            _pathMods++;
            _totalPathMods++;
            _lookOriginalSum += original;
            _lookExpandedSum += expanded;
            if (expanded > _lookMax) _lookMax = expanded;
            if (_lookMin <= 0f || expanded < _lookMin) _lookMin = expanded;
            if (_sample.Length < 160 && _pathMods <= 2)
            {
                _sample.Append("[look ").Append(original.ToString("F1")).Append("->")
                       .Append(expanded.ToString("F1")).Append("m] ");
            }
        }

        public static void RecordLowSpeedMerge(float original, float expanded)
        {
            LiveStats.RecordLowMerge();
            if (!ModSettings.detailedLogging) return;
            _lowSpeedMerges++;
            if (_sample.Length < 160 && _lowSpeedMerges <= 2)
            {
                _sample.Append("[lo ").Append(original.ToString("F1")).Append("->")
                       .Append(expanded.ToString("F1")).Append("m] ");
            }
        }

        public static void RecordTurn(float gameDelta)
        {
            LiveStats.RecordTurn(gameDelta);
            if (!ModSettings.detailedLogging) return;
            _turnPass++;
            _sumGameDelta += gameDelta;
            if (gameDelta > _maxGameDelta) _maxGameDelta = gameDelta;
        }

        public static void RecordCatchUp(float lag, float step)
        {
            LiveStats.RecordCatchUp(lag);
            if (!ModSettings.detailedLogging) return;
            _catchUps++;
            if (lag > _maxCatchLag) _maxCatchLag = lag;
        }

        public static void RecordSmall(float gameDelta, float lag, bool catchingUp)
        {
            LiveStats.RecordSmall(gameDelta);
            if (!ModSettings.detailedLogging) return;
            _small++;
            _sumGameDelta += gameDelta;
            if (gameDelta > _maxGameDelta) _maxGameDelta = gameDelta;
        }

        public static void RecordMergeYield(float angle, float ahead, float mySpeed, float capped)
        {
            LiveStats.RecordMergeYield(angle, Mathf.Max(0f, mySpeed - capped));
            if (!ModSettings.detailedLogging) return;
            _yieldCalls++;
            _totalYields++;
            _yieldAngleSum += angle;
            _yieldAheadSum += ahead;
            float slow = Mathf.Max(0f, mySpeed - capped);
            _yieldSlowSum += slow;
            if (slow > _yieldMaxSlow) _yieldMaxSlow = slow;
            if (_yieldCalls <= 2)
            {
                _yieldSample = "YLD[" + angle.ToString("F0") + "deg " +
                               ahead.ToString("F1") + "m -" + slow.ToString("F1") + "m/s] ";
            }
        }

        public static void RecordEmergencyYield(float ahead, float lateral)
        {
            LiveStats.RecordEmergencyYield();
            if (!ModSettings.detailedLogging) return;
            _emergencyYields++;
            _totalEmergencyYields++;
            _emergencyAheadSum += ahead;
        }

        public static void RecordEmergencySlow()
        {
            LiveStats.RecordEmergencySlow();
            if (!ModSettings.detailedLogging) return;
            _emergencySlows++;
        }

        public static void RecordError(string where)
        {
            LiveStats.RecordError();
            if (!ModSettings.detailedLogging) return;
            _errors++;
            Debug.LogWarning("[RVM] swallowed error in " + where);
        }

        private static void MaybeDump()
        {
            float now = Time.realtimeSinceStartup;
            if (_lastDump == 0f) { _lastDump = now; return; }
            if (now - _lastDump < Interval) return;
            _lastDump = now;

            float avgOld = _pathMods > 0 ? _lookOriginalSum / _pathMods : 0f;
            float avgNew = _pathMods > 0 ? _lookExpandedSum / _pathMods : 0f;
            int headingEvents = _turnPass + _small;
            float avgDelta = headingEvents > 0 ? _sumGameDelta / headingEvents : 0f;
            float yieldAvg = _yieldCalls > 0 ? _yieldSlowSum / _yieldCalls : 0f;
            float yieldAng = _yieldCalls > 0 ? _yieldAngleSum / _yieldCalls : 0f;
            float yieldAhead = _yieldCalls > 0 ? _yieldAheadSum / _yieldCalls : 0f;

            StringBuilder b = new StringBuilder();
            b.Append("[t=").Append(now.ToString("F0")).Append("s]\n");
            b.Append("  render  : prefix=").Append(_prefix).Append("\n");
            b.Append("  path    : entry=").Append(_pathEntries)
             .Append(" mod=").Append(_pathMods)
             .Append(" skip.d=").Append(_skipDisabled)
             .Append("/e=").Append(_skipEmergency)
             .Append("/s=").Append(_skipSlow)
             .Append("/t=").Append(_skipTurn)
             .Append("/st=").Append(_skipStopped)
             .Append("/ml=").Append(_skipMultiLane)
             .Append(" turnGuard=").Append(_turnGuardCount)
             .Append(" rateIgnored=").Append(_straightTurnIgnored)
             .Append(" dirClamp=").Append(_dirClamps)
             .Append(" partial=").Append(_junctionPartial)
             .Append(" lowMerge=").Append(_lowSpeedMerges)
             .Append(" look.avg=").Append(avgOld.ToString("F1")).Append("->").Append(avgNew.ToString("F1"))
             .Append("m look.min=").Append(_lookMin.ToString("F1"))
             .Append(" look.max=").Append(_lookMax.ToString("F1")).Append("m\n");
            b.Append("  heading : small=").Append(_small)
             .Append(" turnPass=").Append(_turnPass)
             .Append(" catchUp=").Append(_catchUps)
             .Append(" avgDelta=").Append(avgDelta.ToString("F2"))
             .Append(" maxDelta=").Append(_maxGameDelta.ToString("F2"))
             .Append(" maxLag=").Append(_maxCatchLag.ToString("F2")).Append("\n");
            b.Append("  yield   : calls=").Append(_yieldCalls)
             .Append(" angle=").Append(yieldAng.ToString("F1"))
             .Append("deg ahead=").Append(yieldAhead.ToString("F1"))
             .Append("m slow.avg=").Append(yieldAvg.ToString("F2"))
             .Append(" slow.max=").Append(_yieldMaxSlow.ToString("F2")).Append("m/s ")
             .Append(_yieldSample).Append("\n");
            float emergAvg = _emergencyYields > 0 ? _emergencyAheadSum / _emergencyYields : 0f;
            b.Append("  emerg   : pull=").Append(_emergencyYields)
             .Append(" slow=").Append(_emergencySlows)
             .Append(" ahead=").Append(emergAvg.ToString("F1")).Append("m\n");
            float capAvg = _emergCapHits > 0 ? _emergCapSum / _emergCapHits : 0f;
            b.Append("  emergCap: patch=").Append(_emergPatchCount)
             .Append(" hits=").Append(_emergCapHits)
             .Append(" seen=").Append(_emergSeenCount)
             .Append(" avg=").Append(capAvg.ToString("F2"))
             .Append("/max=").Append(_emergCapMax.ToString("F2")).Append("m/s removed")
             .Append(" peak=").Append(_emergSpeedSeen.ToString("F1")).Append("m/s\n");
            float reactDelay = _reactStarts > 0 ? _reactDelaySum / _reactStarts : 0f;
            float reactHold = _reactHolds > 0 ? _reactHoldSum / _reactHolds : 0f;
            b.Append("  react   : patch=").Append(_reactPatchCount)
             .Append(" starts=").Append(_reactStarts)
             .Append(" avgDelay=").Append(reactDelay.ToString("F2"))
             .Append("s holds=").Append(_reactHolds)
             .Append(" avgHold=").Append(reactHold.ToString("F2")).Append("s\n");
            b.Append("  errors  = ").Append(_errors)
             .Append(" | TOTAL pathMods=").Append(_totalPathMods)
             .Append(" yields=").Append(_totalYields)
             .Append(" emergPull=").Append(_totalEmergencyYields)
             .Append(" emergCap=").Append(_totalEmergCapHits).Append("\n");
            float turnAvg = _turnGuardCount > 0 ? _turnGuardAngleSum / _turnGuardCount : 0f;
            b.Append("  samples : ").Append(_sample.ToString())
             .Append(_turnGuardSample).Append(" turnAvg=").Append(turnAvg.ToString("F0")).Append("deg\n");

            try { File.AppendAllText(CurrentLogPath, b.ToString()); }
            catch (Exception e) { Debug.LogWarning("[RVM] diag write failed: " + e.Message); }

            Debug.Log("[RVM][diag] pathMod=" + _pathMods +
                      " skip(d/e/s)=" + _skipDisabled + "/" + _skipEmergency + "/" + _skipSlow +
                      " look=" + avgOld.ToString("F1") + "->" + avgNew.ToString("F1") +
                      " yield=" + _yieldCalls + "(-" + yieldAvg.ToString("F2") + "m/s)" +
                      " emergCap=" + _emergCapHits + " err=" + _errors);

            _prefix = 0; _pathEntries = 0; _junctionSkips = 0; _junctionPartial = 0; _pathMods = 0;
            _skipDisabled = 0; _skipEmergency = 0; _skipSlow = 0; _skipStopped = 0; _skipTurn = 0;
            _skipMultiLane = 0;
            _turnGuardCount = 0; _straightTurnIgnored = 0; _dirClamps = 0; _turnGuardAngleSum = 0f; _turnGuardSample = "";
            _lowSpeedMerges = 0;
            _emergCapHits = 0; _emergCapSum = 0f; _emergCapMax = 0f; _emergSpeedSeen = 0f;
            _lookOriginalSum = 0f; _lookExpandedSum = 0f; _lookMax = 0f; _lookMin = 0f;
            _turnPass = 0; _catchUps = 0; _small = 0;
            _maxGameDelta = 0f; _sumGameDelta = 0f; _maxCatchLag = 0f;
            _yieldCalls = 0; _yieldAngleSum = 0f; _yieldAheadSum = 0f;
            _yieldSlowSum = 0f; _yieldMaxSlow = 0f; _yieldSample = "";
            _emergencyYields = 0; _emergencyAheadSum = 0f; _emergencySlows = 0;
            _emergSeenCount = 0;
            _reactStarts = 0; _reactDelaySum = 0f; _reactHolds = 0; _reactHoldSum = 0f;
            _sample.Length = 0;
        }
    }
}
