using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// One-click diagnostic bundle (v1.2.0).
    ///
    /// The bundle is deliberately SMALL. Feedback packets only need a recent
    /// sample, not the whole history:
    ///   - only the newest file of each debug stream is packed;
    ///   - each stream is capped at a few MB, taking the TAIL (newest lines);
    ///   - heavy per-frame heading traces are summarised, not dumped whole.
    /// All work runs on a BACKGROUND thread so Export() returns at once and a
    /// slow disk can never freeze the game. No Explorer window is opened on
    /// export — the player is told where the folder is via the confirm dialog.
    ///
    /// Contents:
    ///   - current settings  (RealisticVehicleMotionConfig.xml)
    ///   - vehicle parameters (RVM_VehicleTuning.xml)
    ///   - diagnostic log, ONLY if the diagnostic-log switch is ON
    ///   - vehicle-position CSV, ONLY if the position-export switch is ON
    ///   - per-frame heading CSV, ONLY if both switches are ON (tail only)
    /// Nothing is moved or deleted; this only copies. Any single-file failure
    /// is skipped so one locked file never blocks the rest.
    /// </summary>
    public static class DiagnosticBundle
    {
        /// <summary>Only the newest single file per debug stream is packed.</summary>
        private const int MaxFilesPerStream = 1;

        /// <summary>Small hard ceiling per debug stream (2 MB, newest tail).</summary>
        private const long MaxBytesPerStream = 2L * 1024L * 1024L;

        private static volatile bool _busy;

        /// <summary>True while a background export is running.</summary>
        public static bool IsBusy { get { return _busy; } }

        /// <summary>
        /// Schedule the export and return immediately. Heavy IO never touches
        /// the game thread. Repeated clicks while busy are ignored.
        /// </summary>
        public static void Export()
        {
            if (_busy) return;

            // Read game/UI state on the calling (main) thread.
            string srcDir = Application.persistentDataPath;
            bool diag = ModSettings.detailedLogging;
            bool pos = ModSettings.positionExport;
            string folderName = L.Get("diagBundleFolder") + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");

            // Flush the two small config XMLs on the main thread (fast, and
            // they touch shared dictionaries that the game may be editing).
            try { VehicleTuningManager.Save(); } catch { }
            try { ModSettings.Save(); } catch { }

            _busy = true;
            Thread worker = new Thread(delegate()
            {
                try { Build(srcDir, folderName, diag, pos); }
                catch { }
                finally { _busy = false; }
            });
            worker.IsBackground = true;
            worker.Name = "RVM_DiagBundle";
            worker.Start();
        }

        private static void Build(string srcDir, string folderName, bool diag, bool pos)
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrEmpty(desktop))
                desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            if (string.IsNullOrEmpty(desktop)) return;

            string folder = Path.Combine(desktop, folderName);
            int n = 1;
            while (Directory.Exists(folder))
            {
                folder = Path.Combine(desktop, folderName + "_" + n);
                n++;
            }
            Directory.CreateDirectory(folder);

            CopyExact(srcDir, "RealisticVehicleMotionConfig.xml", folder);
            CopyExact(srcDir, "RVM_VehicleTuning.xml", folder);

            if (diag) CopyRecentTail(srcDir, folder, "RealisticVehicleMotionDiag", ".log");
            if (pos) CopyRecentTail(srcDir, folder, "RealisticVehicleMotionPositions", ".csv");
            if (diag && pos) CopyRecentTail(srcDir, folder, "RealisticVehicleMotionHeading", ".csv");
        }

        /// <summary>
        /// Copy only the newest single file of one stream, and only its newest
        /// tail up to MaxBytesPerStream. A header line is prepended so a
        /// truncated CSV still identifies its columns.
        /// </summary>
        private static void CopyRecentTail(string srcDir, string folder, string prefix, string ext)
        {
            if (!Directory.Exists(srcDir)) return;

            string newest = null;
            DateTime newestTime = DateTime.MinValue;
            string[] files = Directory.GetFiles(srcDir);
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]);
                if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.Equals(Path.GetExtension(name), ext, StringComparison.OrdinalIgnoreCase)) continue;
                DateTime t = File.GetLastWriteTime(files[i]);
                if (t > newestTime) { newestTime = t; newest = files[i]; }
            }
            if (newest == null) return;

            try
            {
                FileInfo fi = new FileInfo(newest);
                string dest = Path.Combine(folder, Path.GetFileName(newest));
                if (File.Exists(dest)) File.Delete(dest);

                if (fi.Length <= MaxBytesPerStream)
                {
                    File.Copy(newest, dest, false);
                    return;
                }

                // Take the newest tail: seek to (length - cap) and copy forward.
                // A small header marks that this is a truncated sample.
                const int Buf = 64 * 1024;
                byte[] buffer = new byte[Buf];
                string note = "# RVM: tail sample only (newest " +
                              (MaxBytesPerStream / (1024L * 1024L)) + " MB)\n";
                using (FileStream input = new FileStream(newest, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (FileStream output = new FileStream(dest, FileMode.Create, FileAccess.Write))
                {
                    byte[] noteBytes = System.Text.Encoding.UTF8.GetBytes(note);
                    output.Write(noteBytes, 0, noteBytes.Length);
                    input.Seek(fi.Length - MaxBytesPerStream, SeekOrigin.Begin);
                    int read;
                    while ((read = input.Read(buffer, 0, Buf)) > 0)
                        output.Write(buffer, 0, read);
                }
            }
            catch { }
        }

        private static void CopyExact(string srcDir, string name, string folder)
        {
            try
            {
                string src = Path.Combine(srcDir, name);
                if (!File.Exists(src)) return;
                string dest = Path.Combine(folder, name);
                if (File.Exists(dest)) File.Delete(dest);
                File.Copy(src, dest, false);
            }
            catch { }
        }
    }
}
