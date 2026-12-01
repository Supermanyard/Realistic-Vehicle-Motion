using System;
using System.IO;
using UnityEngine;

namespace SmoothTurn
{
    /// <summary>
    /// Retention policy for the OPTIONAL debug output files.
    ///
    /// Where the files live: Application.persistentDataPath (on Windows
    /// ...\AppData\LocalLow\Colossal Order\Cities_Skylines). They are loose
    /// files next to the game's own config files, NOT inside the Saves folder
    /// and NOT embedded in a .crp save game. They never affect a saved city.
    ///
    /// v1.2.0 POLICY (applies to every player, ships inside the DLL):
    ///   - keep at most 2 days of files;
    ///   - a single file is capped at 2 MB, then ROTATES BY FIXED SLOT, not by
    ///     a wall-clock timestamp. The old timestamp rotation created a brand
    ///     new file on every flush once the daily file filled up — with the
    ///     heading trace flushing every 3s that produced hundreds of tiny
    ///     files and filled the disk. Slots (_01.._03) are reused in place, so
    ///     a stream can never exceed MaxFilesPerPrefix files no matter how
    ///     long a debug session runs.
    ///   - Cleanup() runs at startup and is safe/idempotent; it trims any file
    ///     older than KeepDays and enforces the per-stream file cap.
    /// The diagnostic bundle only exports a small recent tail of each stream.
    ///
    /// PLAYER SWITCH (ModSettings.logMaintenance, default ON): when turned OFF
    /// for testing, both Cleanup() and the rotation inside ResolvePath() are
    /// skipped entirely — no debug file is ever deleted, truncated or rotated,
    /// so logs accumulate indefinitely. Only debug writers are affected; this
    /// never touches the save game or the mod's config.
    /// </summary>
    public static class LogRetention
    {
        /// <summary>Keep today and yesterday; delete older debug files on startup.</summary>
        public const int KeepDays = 2;

        /// <summary>2 MB per file before rotating to the next fixed slot.</summary>
        public const long MaxFileBytes = 2L * 1024L * 1024L;

        /// <summary>
        /// Hard cap on files per debug stream: the daily file plus three
        /// rotating slots. Slot files are reused, never newly timestamped.
        /// </summary>
        public const int MaxFilesPerPrefix = 4;

        /// <summary>Number of rotating slots (excludes the daily file).</summary>
        public const int SlotCount = 3;

        private static readonly string[] ManagedPrefixes =
        {
            "RealisticVehicleMotionDiag",     // per-day diagnostic log
            "RealisticVehicleMotionPositions", // per-day position CSV
            "RealisticVehicleMotionHeading",   // per-frame steering trace CSV
            "SmoothTurnDiag"                   // legacy file from before the rename
        };

        /// <summary>Path for today's file of a given debug stream.</summary>
        public static string DailyPath(string baseName, string extension)
        {
            return Path.Combine(Application.persistentDataPath,
                baseName + "_" + DateTime.Now.ToString("yyyyMMdd") + extension);
        }

        /// <summary>
        /// Path for a rotating slot of today's stream. Slots are FIXED names
        /// (_01, _02, _03) that get overwritten in place, so the file count is
        /// bounded. Callers cycle slot 1..SlotCount using NextSlot().
        /// </summary>
        public static string SlotPath(string baseName, string extension, int slot)
        {
            if (slot < 1) slot = 1;
            return Path.Combine(Application.persistentDataPath,
                baseName + "_" + DateTime.Now.ToString("yyyyMMdd") +
                "_" + slot.ToString("00") + extension);
        }

        /// <summary>Next slot index in the bounded 1..SlotCount cycle.</summary>
        public static int NextSlot(int current)
        {
            int next = current + 1;
            if (next < 1 || next > SlotCount) next = 1;
            return next;
        }

        /// <summary>
        /// Legacy method kept for source compatibility. No longer used by the
        /// writers: timestamp rotation was the cause of unbounded file growth.
        /// Returns slot 1's path as a safe fallback.
        /// </summary>
        public static string RotatedPath(string baseName, string extension)
        {
            return SlotPath(baseName, extension, 1);
        }

        /// <summary>
        /// Return the file a stream should append to right now. "slot" is the
        /// caller's persistent state: 0 = today's main daily file, 1..SlotCount
        /// = rotating slot files. When the current file exceeds MaxFileBytes we
        /// advance to the next slot; when all slots have been used we wrap to
        /// slot 1 and truncate it, so the file count stays bounded forever.
        /// Callers must reset their slot to 0 when the day changes.
        /// </summary>
        public static string ResolvePath(string baseName, string extension, ref int slot)
        {
            // When periodic maintenance is OFF (testing mode), never rotate or
            // truncate: keep appending to the daily file so logs accumulate
            // indefinitely and nothing is ever overwritten or deleted.
            if (!ModSettings.logMaintenance)
            {
                slot = 0;
                return DailyPath(baseName, extension);
            }

            string path = slot == 0
                ? DailyPath(baseName, extension)
                : SlotPath(baseName, extension, slot);

            try
            {
                if (File.Exists(path) && new FileInfo(path).Length > MaxFileBytes)
                {
                    int next = slot == 0 ? 1 : NextSlot(slot);
                    string nextPath = SlotPath(baseName, extension, next);
                    // Wrapped back to a slot that already has data: truncate it
                    // so it is reused instead of growing without bound.
                    if (File.Exists(nextPath))
                    {
                        try { File.WriteAllText(nextPath, string.Empty); } catch { }
                    }
                    slot = next;
                    path = nextPath;
                }
            }
            catch { }
            return path;
        }

        /// <summary>
        /// Delete only this mod's own debug files that are older than KeepDays,
        /// then enforce the per-stream file cap. Safe on every startup.
        /// </summary>
        public static void Cleanup()
        {
            // The mod calls this from OnEnabled() before the config is loaded;
            // at that point logMaintenance is still its default. Skip until
            // Load() has read the player's real preference.
            if (!ModSettings.loaded) return;
            // Testing mode: the player deliberately disabled maintenance so
            // debug logs can be kept indefinitely. Do not delete anything.
            if (!ModSettings.logMaintenance) return;

            try
            {
                string dir = Application.persistentDataPath;
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;

                DateTime cutoff = DateTime.Now.AddDays(-KeepDays);
                int removed = 0;

                string[] files = Directory.GetFiles(dir);
                for (int i = 0; i < files.Length; i++)
                {
                    string path = files[i];
                    string name = Path.GetFileName(path);
                    string ext = Path.GetExtension(name).ToLowerInvariant();
                    if (ext != ".log" && ext != ".csv") continue;

                    bool ours = false;
                    for (int p = 0; p < ManagedPrefixes.Length; p++)
                    {
                        if (name.StartsWith(ManagedPrefixes[p], StringComparison.OrdinalIgnoreCase))
                        {
                            ours = true;
                            break;
                        }
                    }
                    if (!ours) continue;

                    try
                    {
                        if (File.GetLastWriteTime(path) < cutoff)
                        {
                            File.Delete(path);
                            removed++;
                        }
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("[RVM] could not remove old debug file " + name + ": " + e.Message);
                    }
                }

                // Enforce the hard per-stream cap. Sorting by name descending
                // puts today's dated/slot files ahead of the old timestamp ones
                // so the freshest files survive the trim.
                for (int p = 0; p < ManagedPrefixes.Length; p++)
                {
                    System.Collections.Generic.List<FileInfo> group =
                        new System.Collections.Generic.List<FileInfo>();
                    for (int i = 0; i < files.Length; i++)
                    {
                        string path = files[i];
                        string name = Path.GetFileName(path);
                        string ext = Path.GetExtension(name).ToLowerInvariant();
                        if (ext != ".log" && ext != ".csv") continue;
                        if (!name.StartsWith(ManagedPrefixes[p], StringComparison.OrdinalIgnoreCase)) continue;
                        try { group.Add(new FileInfo(path)); } catch { }
                    }
                    if (group.Count <= MaxFilesPerPrefix) continue;
                    group.Sort(delegate(FileInfo a, FileInfo b)
                    {
                        int byTime = b.LastWriteTime.CompareTo(a.LastWriteTime);
                        return byTime != 0 ? byTime : string.Compare(b.Name, a.Name, StringComparison.OrdinalIgnoreCase);
                    });
                    for (int i = MaxFilesPerPrefix; i < group.Count; i++)
                    {
                        try
                        {
                            group[i].Delete();
                            removed++;
                        }
                        catch (Exception e)
                        {
                            Debug.LogWarning("[RVM] could not trim debug file " + group[i].Name + ": " + e.Message);
                        }
                    }
                }

                if (removed > 0)
                    Debug.Log("[RVM] removed " + removed + " old debug file(s) (retention: " + KeepDays + " days, " + MaxFilesPerPrefix + " per stream).");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[RVM] debug-file cleanup failed: " + e.Message);
            }
        }
    }
}
