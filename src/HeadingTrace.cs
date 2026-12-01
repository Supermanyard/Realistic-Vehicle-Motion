using System;
using System.IO;
using System.Text;
using ColossalFramework;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// OPTIONAL per-frame steering trace. Unlike PositionExporter (one snapshot
    /// every 3s, too coarse to see a sub-second junction turn), this records the
    /// exact frame-by-frame heading of vehicles while they are turning.
    ///
    /// It captures BOTH:
    ///   - gameYaw   : the rotation the GAME handed us (before our render patch).
    ///                 A single-frame 90/180 deg jump here means the game's own
    ///                 frame sequence changed abruptly (lookahead stretching).
    ///   - renderYaw : what we finally drew (after gate / pass / smooth).
    /// Comparing the two tells us whether a "stutter" comes from the game target
    /// itself or from our smoothing, without guessing.
    ///
    /// Only frames with a meaningful turn (&gt;= 1.5 deg) are written, so the file
    /// stays small. Enabled only when BOTH detailed logging and position export
    /// are ON (debug-only). Same retention/size policy as the other debug files.
    /// </summary>
    public static class HeadingTrace
    {
        private const float MinDelta = 1.5f;
        private const int FlushRows = 400;

        private static readonly float[] _lastGameYaw = new float[65536];
        private static readonly float[] _lastRenderYaw = new float[65536];
        private static readonly int[] _lastFrame = new int[65536];
        private static readonly bool[] _has = new bool[65536];
        // v1.2.0: per-frame planar displacement, so a "spin in place" (large
        // yaw change with almost no forward motion) can be told apart from a
        // normal rolling turn. Sampled here because this trace is already
        // per-frame, self-guarded and off by default.
        private static readonly float[] _lastPosX = new float[65536];
        private static readonly float[] _lastPosZ = new float[65536];
        private static readonly bool[] _hasPos = new bool[65536];

        private static readonly StringBuilder _buf = new StringBuilder();
        private static int _rows;
        private static bool _headerWritten;
        private static string _activePath;
        private static string _activeDay = "";
        private static int _slot; // 0 = daily file, 1..3 = rotating slots
        private static readonly object _lock = new object();

        private static bool Enabled
        {
            get { return ModSettings.detailedLogging && ModSettings.positionExport; }
        }

        private static string OutputPath
        {
            get { return LogRetention.DailyPath("RealisticVehicleMotionHeading", ".csv"); }
        }

        /// <summary>Called once per vehicle per rendered frame from TurnPatcher.Prefix.</summary>
        public static void Trace(ushort id, Quaternion gameTarget, Quaternion finalRender)
        {
            if (!Enabled || id == 0) return;
            try
            {
                int frame = Time.frameCount;
                if (frame == _lastFrame[id]) return; // several camera passes per frame
                _lastFrame[id] = frame;

                // Sample planar displacement every frame (before any early
                // return), so "moved" always spans exactly one rendered frame.
                float moved = 0f;
                try
                {
                    Vehicle pv = Singleton<VehicleManager>.instance.m_vehicles.m_buffer[id];
                    Vector3 p = pv.GetLastFrameData().m_position;
                    if (_hasPos[id])
                    {
                        float dx = p.x - _lastPosX[id];
                        float dz = p.z - _lastPosZ[id];
                        moved = Mathf.Sqrt(dx * dx + dz * dz);
                    }
                    _lastPosX[id] = p.x;
                    _lastPosZ[id] = p.z;
                    _hasPos[id] = true;
                }
                catch { }

                float gameYaw = Normalize(gameTarget.eulerAngles.y);
                float renderYaw = Normalize(finalRender.eulerAngles.y);

                if (!_has[id])
                {
                    _lastGameYaw[id] = gameYaw;
                    _lastRenderYaw[id] = renderYaw;
                    _has[id] = true;
                    return;
                }

                float gameDelta = Mathf.DeltaAngle(_lastGameYaw[id], gameYaw);
                float renderDelta = Mathf.DeltaAngle(_lastRenderYaw[id], renderYaw);
                _lastGameYaw[id] = gameYaw;
                _lastRenderYaw[id] = renderYaw;

                if (Mathf.Abs(gameDelta) < MinDelta && Mathf.Abs(renderDelta) < MinDelta) return;

                float speed = 0f;
                string prefab = "?";
                try
                {
                    Vehicle v = Singleton<VehicleManager>.instance.m_vehicles.m_buffer[id];
                    speed = v.GetLastFrameData().m_velocity.magnitude;
                    if (v.Info != null && v.Info.name != null) prefab = v.Info.name;
                }
                catch { }

                string stamp = DateTime.Now.ToString("HH:mm:ss.fff");
                lock (_lock)
                {
                    // Header is written directly to the file on first flush, so
                    // the buffer only ever holds data rows (no fragile offsets).
                    _buf.Append(stamp).Append(',')
                        .Append(id).Append(',')
                        .Append(prefab).Append(',')
                        .Append(speed.ToString("F2")).Append(',')
                        .Append((speed * 6.25f).ToString("F1")).Append(',')
                        .Append(gameYaw.ToString("F1")).Append(',')
                        .Append(renderYaw.ToString("F1")).Append(',')
                        .Append(gameDelta.ToString("F2")).Append(',')
                        .Append(renderDelta.ToString("F2")).Append(',')
                        .Append(moved.ToString("F3")).Append('\n');

                    _rows++;
                    if (_rows >= FlushRows) FlushLocked();
                }
            }
            catch { }
        }

        /// <summary>Flush buffered rows to disk. Safe to call often; no-op when empty.</summary>
        public static void Flush()
        {
            if (!Enabled) return;
            try
            {
                lock (_lock) { FlushLocked(); }
            }
            catch { }
        }

        private static void FlushLocked()
        {
            if (_rows == 0 || _buf.Length == 0) return;
            try
            {
                string day = DateTime.Now.ToString("yyyyMMdd");
                if (day != _activeDay) { _activeDay = day; _slot = 0; }
                string path = LogRetention.ResolvePath("RealisticVehicleMotionHeading", ".csv", ref _slot);

                // New day / rotated file needs a fresh header.
                if (path != _activePath)
                {
                    _headerWritten = false;
                    _activePath = path;
                }
                if (!_headerWritten && (!File.Exists(path) || new FileInfo(path).Length == 0))
                {
                    File.AppendAllText(path, "time,index,prefab,speed_gu,speed_kmh,gameYaw,renderYaw,gameDelta,renderDelta,moved_m\n");
                    _headerWritten = true;
                }
                File.AppendAllText(path, _buf.ToString());
            }
            catch { }
            _buf.Length = 0;
            _rows = 0;
        }

        /// <summary>Clear per-vehicle state (e.g. on level unload / toggle).</summary>
        public static void Reset()
        {
            Array.Clear(_lastFrame, 0, _lastFrame.Length);
            Array.Clear(_has, 0, _has.Length);
            Array.Clear(_hasPos, 0, _hasPos.Length);
            lock (_lock)
            {
                if (_rows > 0) FlushLocked();
            }
        }

        private static float Normalize(float yaw)
        {
            while (yaw < 0f) yaw += 360f;
            while (yaw >= 360f) yaw -= 360f;
            return yaw;
        }
    }
}
