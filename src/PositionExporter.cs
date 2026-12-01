using System;
using System.IO;
using System.Text;
using ColossalFramework;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Debug-only vehicle position export, inspired by "Export Vehicles Positions"
    /// (workshop 1182174575). That mod writes one text file EVERY FRAME for every
    /// vehicle and citizen — far too heavy for a permanent feature.
    ///
    /// PERFORMANCE WARNING: this exporter walks the whole vehicle buffer and
    /// appends to disk. It is throttled to one snapshot every 3 seconds and is
    /// OFF by default. Leaving it enabled for a long session will keep writing
    /// to disk and can reduce FPS. Use it only while debugging, then turn it off.
    /// Output is one CSV per day; files older than 2 days are removed at startup
    /// and any single file over 5 MB is rotated (see LogRetention).
    /// The XML-equivalent diagnostic log is likewise throttled to 3 seconds.
    /// </summary>
    public static class PositionExporter
    {
        // One file per day; LogRetention removes files older than 2 days.
        // A single file is also rotated at 5 MB as a second safety net.

        private static Runner _runner;

        /// <summary>Create/destroy the tick component to match the current setting.</summary>
        public static void Refresh()
        {
            try
            {
                if (ModSettings.positionExport)
                    Attach();
                else
                    Detach();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] position export toggle failed: " + e.Message);
            }
        }

        public static void Attach()
        {
            if (!ModSettings.positionExport || _runner != null) return;
            GameObject go = new GameObject("RVM_PositionExporter");
            _runner = go.AddComponent<Runner>();
            Debug.Log("[RVM] position export ON (every 3s, " + OutputPath + ")");
        }

        public static void Detach()
        {
            if (_runner == null) return;
            UnityEngine.Object.Destroy(_runner.gameObject);
            _runner = null;
            Debug.Log("[RVM] position export OFF");
        }

        private static string OutputPath
        {
            get { return LogRetention.DailyPath("RealisticVehicleMotionPositions", ".csv"); }
        }

        private class Runner : MonoBehaviour
        {
            private float _last;
            private string _path;
            private string _day;
            private int _slot; // 0 = daily file, 1..3 = rotating slots

            private void Start()
            {
                _day = DateTime.Now.ToString("yyyyMMdd");
                _path = OutputPath;
                _last = Time.realtimeSinceStartup - 3f; // first snapshot soon after enabling
            }

            private void Update()
            {
                try
                {
                    if (!ModSettings.positionExport) return;
                    if (Time.realtimeSinceStartup - _last < 3f) return;
                    _last = Time.realtimeSinceStartup;
                    WriteSnapshot();
                    HeadingTrace.Flush();
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[RVM] position export tick failed: " + e.Message);
                }
            }

            private void WriteSnapshot()
            {
                string day = DateTime.Now.ToString("yyyyMMdd");
                if (string.IsNullOrEmpty(_path) || _day != day)
                {
                    _day = day;
                    _slot = 0;
                }
                // Bounded rotation: fixed slots, reused in place. Never creates
                // a new timestamped file, so a long debug session stays small.
                _path = LogRetention.ResolvePath("RealisticVehicleMotionPositions", ".csv", ref _slot);

                StringBuilder b = new StringBuilder();
                if (!File.Exists(_path) || new FileInfo(_path).Length == 0)
                {
                    b.Append("time,index,prefab,x,y,z,speed_mps,heading_deg\n");
                }

                string stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                Array16<Vehicle> vehicles = VehicleManager.instance.m_vehicles;
                if (vehicles.m_buffer == null || vehicles.m_size == 0) return;

                for (uint i = 0; i < vehicles.m_size; i++)
                {
                    Vehicle v = vehicles.m_buffer[i];
                    if ((v.m_flags & Vehicle.Flags.Spawned) != Vehicle.Flags.Spawned) continue;
                    if (v.Info == null) continue;

                    InstanceID id = default(InstanceID);
                    id.Vehicle = (ushort)i;
                    Vector3 pos;
                    Quaternion rot;
                    Vector3 vel;
                    if (!InstanceManager.IsValid(id)) continue;
                    if (!InstanceManager.GetPosition(id, out pos, out rot, out vel)) continue;

                    b.Append(stamp).Append(',')
                     .Append(i).Append(',')
                     .Append(v.Info.name).Append(',')
                     .Append(pos.x.ToString("F2")).Append(',')
                     .Append(pos.y.ToString("F2")).Append(',')
                     .Append(pos.z.ToString("F2")).Append(',')
                     .Append(vel.magnitude.ToString("F2")).Append(',')
                     .Append(rot.eulerAngles.y.ToString("F1")).Append('\n');
                }

                if (b.Length == 0) return;
                File.AppendAllText(_path, b.ToString());
            }
        }
    }
}
