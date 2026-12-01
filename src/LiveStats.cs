using System;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Fresh, independent counters for the in-game Live Statistics panel
    /// (F6 -> Live statistics).
    ///
    /// Unlike Diagnostics these are NOT tied to the "detailed log" setting and
    /// are NOT flushed every 3 seconds: they accumulate from the moment the
    /// statistics panel is opened until it is closed.
    ///
    /// Performance: every Record* method starts with a single bool check.
    /// While the panel is closed Enabled is false, so the cost is one branch
    /// per event - effectively zero. No file IO, no string building, no Unity
    /// API calls on the recording path (Time.realtimeSinceStartup is read only
    /// once in Reset()).
    /// </summary>
    public static class LiveStats
    {
        /// <summary>True only while the statistics panel is on screen.</summary>
        public static bool Enabled;

        private static float _startedAt;

        // overview
        private static int _prefix;
        private static int _errors;
        // path smoothing
        private static int _pathEntries;
        private static int _pathMods;
        private static float _lookOriginalSum;
        private static float _lookExpandedSum;
        private static int _turnGuard;
        private static int _lowMerge;
        // heading
        private static int _small;
        private static int _turnPass;
        private static int _catchUps;
        private static float _maxGameDelta;
        private static float _maxCatchLag;
        // merge yield
        private static int _yieldCalls;
        private static float _yieldAngleSum;
        private static float _yieldSlowSum;
        // emergency
        private static int _emergCapHits;
        private static float _emergCapSum;
        private static int _emergYields;
        private static int _emergSlows;

        // reaction
        private static int _reactStarts;
        private static float _reactDelaySum;
        private static int _reactHolds;

        public static void Reset()
        {
            _prefix = 0; _errors = 0;
            _pathEntries = 0; _pathMods = 0;
            _lookOriginalSum = 0f; _lookExpandedSum = 0f;
            _turnGuard = 0; _lowMerge = 0;
            _small = 0; _turnPass = 0; _catchUps = 0;
            _maxGameDelta = 0f; _maxCatchLag = 0f;
            _yieldCalls = 0; _yieldAngleSum = 0f; _yieldSlowSum = 0f;
            _emergCapHits = 0; _emergCapSum = 0f;
            _emergYields = 0; _emergSlows = 0;
            _reactStarts = 0; _reactDelaySum = 0f; _reactHolds = 0;
            _startedAt = Time.realtimeSinceStartup;
        }

        public static void RecordPrefix() { if (!Enabled) return; _prefix++; }
        public static void RecordError() { if (!Enabled) return; _errors++; }
        public static void RecordPathEntry() { if (!Enabled) return; _pathEntries++; }

        public static void RecordLookahead(float original, float expanded)
        {
            if (!Enabled) return;
            _pathMods++;
            _lookOriginalSum += original;
            _lookExpandedSum += expanded;
        }

        public static void RecordLowMerge() { if (!Enabled) return; _lowMerge++; }
        public static void RecordTurnGuard() { if (!Enabled) return; _turnGuard++; }

        public static void RecordSmall(float gameDelta)
        {
            if (!Enabled) return;
            _small++;
            if (gameDelta > _maxGameDelta) _maxGameDelta = gameDelta;
        }

        public static void RecordTurn(float gameDelta)
        {
            if (!Enabled) return;
            _turnPass++;
            if (gameDelta > _maxGameDelta) _maxGameDelta = gameDelta;
        }

        public static void RecordCatchUp(float lag)
        {
            if (!Enabled) return;
            _catchUps++;
            if (lag > _maxCatchLag) _maxCatchLag = lag;
        }

        public static void RecordMergeYield(float angle, float slow)
        {
            if (!Enabled) return;
            _yieldCalls++;
            _yieldAngleSum += angle;
            _yieldSlowSum += slow;
        }

        public static void RecordEmergencyCap(float original, float capped)
        {
            if (!Enabled) return;
            _emergCapHits++;
            _emergCapSum += Mathf.Max(0f, original - capped);
        }

        public static void RecordEmergencyYield() { if (!Enabled) return; _emergYields++; }
        public static void RecordEmergencySlow() { if (!Enabled) return; _emergSlows++; }

        public static void RecordReactionStart(float seconds)
        {
            if (!Enabled) return;
            _reactStarts++;
            _reactDelaySum += seconds;
        }

        public static void RecordReactionHold() { if (!Enabled) return; _reactHolds++; }

        // ---- read-only values for the panel ----
        public static float Elapsed { get { return Enabled ? Mathf.Max(0f, Time.realtimeSinceStartup - _startedAt) : 0f; } }
        public static int Prefix { get { return _prefix; } }
        public static int Errors { get { return _errors; } }
        public static int PathEntries { get { return _pathEntries; } }
        public static int PathMods { get { return _pathMods; } }
        public static float LookOriginal { get { return _pathMods > 0 ? _lookOriginalSum / _pathMods : 0f; } }
        public static float LookExpanded { get { return _pathMods > 0 ? _lookExpandedSum / _pathMods : 0f; } }
        public static int TurnGuard { get { return _turnGuard; } }
        public static int LowMerge { get { return _lowMerge; } }
        public static int Small { get { return _small; } }
        public static int TurnPass { get { return _turnPass; } }
        public static int CatchUps { get { return _catchUps; } }
        public static float MaxDelta { get { return _maxGameDelta; } }
        public static float MaxLag { get { return _maxCatchLag; } }
        public static int Yields { get { return _yieldCalls; } }
        public static float YieldAngle { get { return _yieldCalls > 0 ? _yieldAngleSum / _yieldCalls : 0f; } }
        public static float YieldSlow { get { return _yieldCalls > 0 ? _yieldSlowSum / _yieldCalls : 0f; } }
        public static int EmergCaps { get { return _emergCapHits; } }
        public static float EmergCapAvg { get { return _emergCapHits > 0 ? _emergCapSum / _emergCapHits : 0f; } }
        public static int EmergYields { get { return _emergYields; } }
        public static int EmergSlows { get { return _emergSlows; } }
        public static int ReactStarts { get { return _reactStarts; } }
        public static float ReactDelay { get { return _reactStarts > 0 ? _reactDelaySum / _reactStarts : 0f; } }
        public static int ReactHolds { get { return _reactHolds; } }
    }
}
