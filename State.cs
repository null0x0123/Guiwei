using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Guiwei
{
    internal enum LayoutMatch { None, Dedicated, PrimarySwitch, Universal }

    public static class State
    {
        private const string PrimaryFileName = "guiwei.dat";
        private const string BackupFileName = "guiwei.bak";
        private const int EnvelopeVersion = 1;
        private const int HeaderSize = 48;
        public const int MaxHistory = 10;
        private static readonly byte[] Magic = new byte[]
        {
            (byte)'G', (byte)'U', (byte)'I', (byte)'W', (byte)'E', (byte)'I', (byte)'0', (byte)'1'
        };

        private enum FileStatus
        {
            Missing,
            Corrupt,
            Valid
        }

        public static Library Load(string dir)
        {
            string fullDir = NormalizeDir(dir);
            if (!Directory.Exists(fullDir))
            {
                return new Library();
            }

            string primaryPath = Path.Combine(fullDir, PrimaryFileName);
            string backupPath = Path.Combine(fullDir, BackupFileName);
            Library primary;
            Library backup;

            FileStatus primaryStatus = ReadLibraryFile(primaryPath, out primary);
            if (primaryStatus == FileStatus.Valid)
            {
                TrimHistory(primary.History);
                return primary;
            }

            FileStatus backupStatus = ReadLibraryFile(backupPath, out backup);
            if (backupStatus == FileStatus.Valid)
            {
                TrimHistory(backup.History);
                return backup;
            }

            if (primaryStatus == FileStatus.Missing && backupStatus == FileStatus.Missing)
            {
                return new Library();
            }

            throw new InvalidDataException("State files are missing or corrupt and no valid backup is available.");
        }

        public static void Save(string dir, Library lib)
        {
            if (lib == null)
            {
                throw new ArgumentNullException("lib");
            }
            if (!IsValidLibrary(lib))
            {
                throw new InvalidDataException("Library data is incomplete or invalid.");
            }

            string fullDir = NormalizeDir(dir);
            Directory.CreateDirectory(fullDir);

            string primaryPath = Path.Combine(fullDir, PrimaryFileName);
            string backupPath = Path.Combine(fullDir, BackupFileName);
            Library ignored;
            FileStatus primaryStatus = ReadLibraryFile(primaryPath, out ignored);
            FileStatus backupStatus = ReadLibraryFile(backupPath, out ignored);

            bool anyValid = primaryStatus == FileStatus.Valid || backupStatus == FileStatus.Valid;
            bool anyCorrupt = primaryStatus == FileStatus.Corrupt || backupStatus == FileStatus.Corrupt;
            if (anyCorrupt && !anyValid)
            {
                throw new InvalidDataException("State files are corrupt; refusing to overwrite the last copy.");
            }

            byte[] bytes = EncodeEnvelope(lib);
            string tempPath = Path.Combine(
                fullDir,
                "." + PrimaryFileName + "." + Guid.NewGuid().ToString("N") + ".tmp");

            try
            {
                WriteFileDurable(tempPath, bytes);

                if (primaryStatus == FileStatus.Valid)
                {
                    if (backupStatus == FileStatus.Missing)
                    {
                        File.Replace(tempPath, primaryPath, null, true);
                        tempPath = null;
                        WriteBackup(fullDir, backupPath, bytes);
                    }
                    else
                    {
                        File.Replace(tempPath, primaryPath, backupPath, true);
                        tempPath = null;
                    }
                }
                else if (primaryStatus == FileStatus.Corrupt)
                {
                    // A valid backup exists here; preserve it while replacing the damaged primary.
                    File.Replace(tempPath, primaryPath, null, true);
                    tempPath = null;
                }
                else
                {
                    File.Move(tempPath, primaryPath);
                    tempPath = null;
                    if (backupStatus == FileStatus.Missing)
                    {
                        WriteBackup(fullDir, backupPath, bytes);
                    }
                }
            }
            finally
            {
                if (tempPath != null)
                {
                    try
                    {
                        if (File.Exists(tempPath))
                        {
                            File.Delete(tempPath);
                        }
                    }
                    catch
                    {
                    }
                }
            }
        }

        public static string Key(Layout l)
        {
            List<string> ids = new List<string>();
            List<string> primaryIds = new List<string>();

            if (l != null && l.Screens != null)
            {
                for (int i = 0; i < l.Screens.Count; i++)
                {
                    Display d = l.Screens[i];
                    if (d == null)
                    {
                        continue;
                    }
                    string id = d.Id ?? "";
                    if (!ids.Contains(id))
                    {
                        ids.Add(id);
                    }
                    if (d.Primary && !primaryIds.Contains(id))
                    {
                        primaryIds.Add(id);
                    }
                }
            }

            ids.Sort(StringComparer.Ordinal);
            primaryIds.Sort(StringComparer.Ordinal);

            StringBuilder sb = new StringBuilder();
            sb.Append("key1|S");
            AppendTextList(sb, ids);
            sb.Append("|P");
            AppendTextList(sb, primaryIds);
            return sb.ToString();
        }

        public static string Fingerprint(Layout l)
        {
            List<string> screens = new List<string>();
            List<string> icons = new List<string>();
            Layout layout = l ?? new Layout();
            int size = layout.Size;
            bool auto = layout.Auto;
            bool snap = layout.Snap;

            if (layout.Screens != null)
            {
                for (int i = 0; i < layout.Screens.Count; i++)
                {
                    Display d = layout.Screens[i];
                    if (d == null)
                    {
                        continue;
                    }
                    StringBuilder sb = new StringBuilder();
                    AppendText(sb, d.Id ?? "");
                    sb.Append(d.Primary ? "|1|" : "|0|");
                    AppendInt(sb, d.X);
                    sb.Append('|');
                    AppendInt(sb, d.Y);
                    sb.Append('|');
                    AppendInt(sb, d.W);
                    sb.Append('|');
                    AppendInt(sb, d.H);
                    sb.Append('|');
                    AppendInt(sb, d.Dpi);
                    sb.Append('|');
                    AppendInt(sb, d.StepX);
                    sb.Append('|');
                    AppendInt(sb, d.StepY);
                    sb.Append('|');
                    AppendInt(sb, d.OriginX);
                    sb.Append('|');
                    AppendInt(sb, d.OriginY);
                    screens.Add(sb.ToString());
                }
            }

            if (layout.Icons != null)
            {
                for (int i = 0; i < layout.Icons.Count; i++)
                {
                    IconItem icon = layout.Icons[i];
                    if (icon == null)
                    {
                        continue;
                    }
                    StringBuilder sb = new StringBuilder();
                    AppendText(sb, icon.Id ?? "");
                    AppendText(sb, icon.Screen ?? "");
                    AppendInt(sb, icon.X);
                    sb.Append('|');
                    AppendInt(sb, icon.Y);
                    icons.Add(sb.ToString());
                }
            }

            screens.Sort(StringComparer.Ordinal);
            icons.Sort(StringComparer.Ordinal);

            StringBuilder canonical = new StringBuilder();
            canonical.Append("fp1|size=");
            AppendInt(canonical, size);
            canonical.Append("|auto=");
            canonical.Append(auto ? "1" : "0");
            canonical.Append("|snap=");
            canonical.Append(snap ? "1" : "0");
            canonical.Append("|screens=");
            AppendCount(canonical, screens.Count);
            AppendTextList(canonical, screens);
            canonical.Append("|icons=");
            AppendCount(canonical, icons.Count);
            AppendTextList(canonical, icons);

            byte[] data = Encoding.UTF8.GetBytes(canonical.ToString());
            byte[] hash;
            using (SHA256 sha = SHA256.Create())
            {
                hash = sha.ComputeHash(data);
            }

            StringBuilder hex = new StringBuilder(hash.Length * 2);
            for (int i = 0; i < hash.Length; i++)
            {
                hex.Append(hash[i].ToString("x2", CultureInfo.InvariantCulture));
            }
            return hex.ToString();
        }

        public static Layout Active(Library lib, Layout current)
        {
            LayoutMatch match;
            return Resolve(lib, current, out match);
        }

        // Match the saved standard first. Only a manual save can replace that
        // standard. Adaptation always starts over from its original grid.
        internal static Layout Resolve(Library lib, Layout current, out LayoutMatch match)
        {
            match = LayoutMatch.None;
            string currentSet, currentPrimary;
            if (lib == null || !TryScreenSet(current, out currentSet, out currentPrimary)) return null;
            string key = Key(current);
            Layout source = null;
            if (lib.Profiles != null)
            {
                foreach (var p in lib.Profiles)
                {
                    if (p == null || p.Saved == null || p.Key != Key(p.Saved)) continue;
                    string setKey, primary;
                    if (!TryScreenSet(p.Saved, out setKey, out primary) || setKey != currentSet) continue;
                    if (p.Key == key)
                    {
                        match = LayoutMatch.Dedicated;
                        return p.Saved;
                    }
                    if (source == null || p.Saved.Utc > source.Utc) source = p.Saved;
                }
            }
            if (source != null)
            {
                match = LayoutMatch.PrimarySwitch;
                return MapScreens(source, current);
            }

            string commonSet, commonPrimary;
            if (!TryScreenSet(lib.Common, out commonSet, out commonPrimary)) return null;
            match = LayoutMatch.Universal;
            return commonSet == currentSet && commonPrimary == currentPrimary
                ? lib.Common : MapScreens(lib.Common, current);
        }

        // Preserve the source geometry for Engine.Build. Map roles first,
        // then known secondary devices, then replacements by relative direction.
        private static Layout MapScreens(Layout source, Layout current)
        {
            Display from = source.Screens.Find(d => d.Primary);
            Display to = current.Screens.Find(d => d.Primary);
            var map = new Dictionary<string,string>(StringComparer.Ordinal);
            map[from.Id] = to.Id;
            var available = current.Screens.FindAll(d => !d.Primary);
            var remaining = source.Screens.FindAll(d => !d.Primary);
            remaining.RemoveAll(delegate(Display old) {
                var same = available.Find(d => d.Id == old.Id);
                if (same == null) return false;
                map[old.Id] = same.Id;
                available.Remove(same);
                return true;
            });

            // With the same devices, the two primary roles trade places.
            var wasSecondary = remaining.Find(d => d.Id == to.Id);
            var wasPrimary = available.Find(d => d.Id == from.Id);
            if (wasSecondary != null && wasPrimary != null)
            {
                map[wasSecondary.Id] = wasPrimary.Id;
                remaining.Remove(wasSecondary);
                available.Remove(wasPrimary);
            }

            remaining.Sort((a,b) => StringComparer.Ordinal.Compare(a.Id,b.Id));
            available.Sort((a,b) => StringComparer.Ordinal.Compare(a.Id,b.Id));
            while (remaining.Count != 0 && available.Count != 0)
            {
                double best = double.MaxValue;
                Display old = null, next = null;
                foreach (var a in remaining)
                foreach (var b in available)
                {
                    double angle = Math.Abs(Direction(a,from) - Direction(b,to));
                    double distance = Math.Min(angle,2*Math.PI-angle);
                    if (distance >= best) continue;
                    best = distance;
                    old = a; next = b;
                }
                map[old.Id] = next.Id;
                remaining.Remove(old);
                available.Remove(next);
            }

            // When screens disappear, leave distinct source grids for the
            // engine to merge onto the primary and resolve collisions there.
            int n = 0;
            foreach (var old in remaining)
            {
                string missing;
                do { missing = "guiwei:absent:" + (++n).ToString(CultureInfo.InvariantCulture); }
                while (current.Screens.Exists(d => d.Id == missing));
                map[old.Id] = missing;
            }
            var adapted = Codec.Copy<Layout>(source);
            foreach (var screen in adapted.Screens) screen.Id = map[screen.Id];
            foreach (var icon in adapted.Icons)
            {
                string destination;
                if (icon != null && map.TryGetValue(icon.Screen ?? "", out destination)) icon.Screen = destination;
            }
            return adapted;
        }

        private static double Direction(Display screen, Display primary)
        {
            return Math.Atan2((double)screen.Y - primary.Y + (screen.H - (double)primary.H) / 2,
                              (double)screen.X - primary.X + (screen.W - (double)primary.W) / 2);
        }

        internal static bool ValidScreens(Layout layout)
        {
            string set, primary;
            return TryScreenSet(layout, out set, out primary);
        }

        private static bool TryScreenSet(Layout layout, out string setKey, out string primaryId)
        {
            setKey = null;
            primaryId = null;
            if (layout == null || layout.Screens == null || layout.Screens.Count == 0) return false;
            List<string> ids = new List<string>();
            for (int i = 0; i < layout.Screens.Count; i++)
            {
                Display d = layout.Screens[i];
                if (d == null || string.IsNullOrEmpty(d.Id) || ids.Contains(d.Id)) return false;
                ids.Add(d.Id);
                if (d.Primary)
                {
                    if (primaryId != null) return false;
                    primaryId = d.Id;
                }
            }
            if (primaryId == null) return false;
            ids.Sort(StringComparer.Ordinal);
            StringBuilder sb = new StringBuilder();
            AppendTextList(sb, ids);
            setKey = sb.ToString();
            return true;
        }

        public static void SetActive(Library lib, Layout current, Layout newStandard)
        {
            if (lib == null) throw new ArgumentNullException("lib");
            if (current == null || newStandard == null || current.Screens == null || current.Screens.Count == 0 ||
                Key(current) != Key(newStandard))
                throw new InvalidOperationException("布局与当前显示器组合不匹配，请刷新后重试。");
            if (lib.Profiles == null) lib.Profiles = new List<Profile>();
            string key = Key(current);
            Profile p = lib.Profiles.Find(x => x != null && x.Key == key);
            Layout saved = Codec.Copy<Layout>(newStandard);
            if (p == null)
            {
                p = new Profile { Key = key };
                lib.Profiles.Add(p);
            }
            if (string.IsNullOrEmpty(p.Title)) p.Title = BuildProfileTitle(current);
            p.Saved = saved;
        }

        private static string BuildProfileTitle(Layout layout)
        {
            if (layout == null || layout.Screens == null || layout.Screens.Count == 0)
            {
                return "当前屏幕组合";
            }
            StringBuilder sb = new StringBuilder();
            int count = 0;
            for (int i = 0; i < layout.Screens.Count; i++)
            {
                Display display = layout.Screens[i];
                if (display == null)
                {
                    continue;
                }
                if (sb.Length > 0)
                {
                    sb.Append(" + ");
                }
                string name = string.IsNullOrEmpty(display.Name) ? "显示器" : display.Name;
                sb.Append(name);
                if (display.W > 0 && display.H > 0)
                {
                    sb.Append(" ");
                    sb.Append(display.W.ToString(CultureInfo.InvariantCulture));
                    sb.Append("×");
                    sb.Append(display.H.ToString(CultureInfo.InvariantCulture));
                }
                count++;
            }
            if (count == 0)
            {
                return "当前屏幕组合";
            }
            return sb.ToString();
        }

        public static bool IsManualHistorySource(string source)
        {
            return string.Equals(source, Layout.SourceManualCommon, StringComparison.Ordinal) ||
                   string.Equals(source, Layout.SourceManualDedicated, StringComparison.Ordinal);
        }

        public static string NormalizeHistorySource(string source)
        {
            if (string.Equals(source, Layout.SourceManualCommon, StringComparison.Ordinal) ||
                string.Equals(source, Layout.SourceManualDedicated, StringComparison.Ordinal))
            {
                return source;
            }
            return Layout.SourceAuto;
        }

        public static string HistorySourceLabel(string source)
        {
            string normalized = NormalizeHistorySource(source);
            if (string.Equals(normalized, Layout.SourceManualCommon, StringComparison.Ordinal))
            {
                return "手动·通用";
            }
            if (string.Equals(normalized, Layout.SourceManualDedicated, StringComparison.Ordinal))
            {
                return "手动·专属";
            }
            return "自动";
        }

        public static void RecordManualHistory(Library lib, Layout live, bool dedicated, long utcTicks)
        {
            if (lib == null)
            {
                throw new ArgumentNullException("lib");
            }
            if (live == null)
            {
                throw new ArgumentNullException("live");
            }
            if (lib.History == null)
            {
                lib.History = new List<Layout>();
            }
            Layout snapshot = Codec.Copy<Layout>(live);
            if (snapshot == null)
            {
                snapshot = new Layout();
            }
            snapshot.Utc = utcTicks;
            snapshot.Source = dedicated ? Layout.SourceManualDedicated : Layout.SourceManualCommon;
            lib.History.Insert(0, snapshot);
            TrimHistory(lib.History);
        }

        internal static bool IsAutoHistory(Layout item)
        {
            if (item == null)
            {
                return false;
            }
            return string.Equals(NormalizeHistorySource(item.Source), Layout.SourceAuto, StringComparison.Ordinal);
        }

        internal static void TrimHistory(List<Layout> history)
        {
            if (history == null)
            {
                return;
            }
            // Both sources insert newest first. Preserve order even if the clock changes.
            history.RemoveAll(delegate(Layout item) { return item == null; });
            if (history.Count > MaxHistory)
                history.RemoveRange(MaxHistory, history.Count - MaxHistory);
        }

        private static string NormalizeDir(string dir)
        {
            if (dir == null)
            {
                throw new ArgumentNullException("dir");
            }
            if (dir.Trim().Length == 0)
            {
                throw new ArgumentException("A state directory is required.", "dir");
            }
            return Path.GetFullPath(dir);
        }

        private static bool IsValidLibrary(Library lib)
        {
            if (lib == null || lib.Settings == null)
            {
                return false;
            }
            if (lib.Settings.Hotkey == null)
            {
                return false;
            }
            if (lib.Profiles == null || lib.History == null)
            {
                return false;
            }
            if (lib.Common != null && !IsValidLayout(lib.Common))
            {
                return false;
            }
            if (lib.Undo != null && !IsValidLayout(lib.Undo))
            {
                return false;
            }
            for (int i = 0; i < lib.Profiles.Count; i++)
            {
                Profile profile = lib.Profiles[i];
                if (profile == null || profile.Key == null || profile.Title == null || profile.Saved == null)
                {
                    return false;
                }
                if (!IsValidLayout(profile.Saved))
                {
                    return false;
                }
            }
            for (int i = 0; i < lib.History.Count; i++)
            {
                if (lib.History[i] == null || !IsValidLayout(lib.History[i]))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsValidLayout(Layout layout)
        {
            if (layout == null || layout.Screens == null || layout.Icons == null)
            {
                return false;
            }
            for (int i = 0; i < layout.Screens.Count; i++)
            {
                Display d = layout.Screens[i];
                if (d == null || d.Id == null || d.Name == null)
                {
                    return false;
                }
            }
            for (int i = 0; i < layout.Icons.Count; i++)
            {
                IconItem icon = layout.Icons[i];
                if (icon == null || icon.Id == null || icon.Path == null ||
                    icon.Label == null || icon.Screen == null)
                {
                    return false;
                }
            }
            return true;
        }

        private static byte[] EncodeEnvelope(Library lib)
        {
            byte[] payload = Codec.Encode<Library>(lib);
            if (payload == null)
            {
                payload = new byte[0];
            }
            byte[] hash;
            using (SHA256 sha = SHA256.Create())
            {
                hash = sha.ComputeHash(payload);
            }

            byte[] result = new byte[HeaderSize + payload.Length];
            Buffer.BlockCopy(Magic, 0, result, 0, Magic.Length);
            WriteInt32(result, 8, EnvelopeVersion);
            WriteInt32(result, 12, payload.Length);
            Buffer.BlockCopy(hash, 0, result, 16, hash.Length);
            Buffer.BlockCopy(payload, 0, result, HeaderSize, payload.Length);
            return result;
        }

        private static bool TryDecodeEnvelope(byte[] bytes, out Library lib)
        {
            lib = null;
            if (bytes == null || bytes.Length < HeaderSize)
            {
                return false;
            }
            for (int i = 0; i < Magic.Length; i++)
            {
                if (bytes[i] != Magic[i])
                {
                    return false;
                }
            }
            if (ReadInt32(bytes, 8) != EnvelopeVersion)
            {
                return false;
            }
            int payloadLength = ReadInt32(bytes, 12);
            if (payloadLength < 0 || payloadLength != bytes.Length - HeaderSize)
            {
                return false;
            }

            byte[] payload = new byte[payloadLength];
            Buffer.BlockCopy(bytes, HeaderSize, payload, 0, payloadLength);
            byte[] actualHash;
            using (SHA256 sha = SHA256.Create())
            {
                actualHash = sha.ComputeHash(payload);
            }
            int diff = 0;
            for (int i = 0; i < actualHash.Length; i++)
            {
                diff |= actualHash[i] ^ bytes[16 + i];
            }
            if (diff != 0)
            {
                return false;
            }

            try
            {
                lib = Codec.Decode<Library>(payload);
            }
            catch
            {
                lib = null;
                return false;
            }
            if (!IsValidLibrary(lib))
            {
                lib = null;
                return false;
            }
            return true;
        }

        private static FileStatus ReadLibraryFile(string path, out Library lib)
        {
            lib = null;
            if (!File.Exists(path))
            {
                return FileStatus.Missing;
            }

            byte[] bytes;
            try
            {
                bytes = File.ReadAllBytes(path);
            }
            catch (FileNotFoundException)
            {
                return FileStatus.Missing;
            }
            catch (DirectoryNotFoundException)
            {
                return FileStatus.Missing;
            }
            catch (IOException)
            {
                return FileStatus.Corrupt;
            }

            if (!TryDecodeEnvelope(bytes, out lib))
            {
                return FileStatus.Corrupt;
            }
            return FileStatus.Valid;
        }

        private static void WriteFileDurable(string path, byte[] bytes)
        {
            using (FileStream stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(true);
            }
        }

        private static void WriteBackup(string fullDir, string backupPath, byte[] bytes)
        {
            if (File.Exists(backupPath))
            {
                return;
            }
            string tempBackup = Path.Combine(
                fullDir,
                "." + BackupFileName + "." + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                WriteFileDurable(tempBackup, bytes);
                if (!File.Exists(backupPath))
                {
                    File.Move(tempBackup, backupPath);
                    tempBackup = null;
                }
            }
            finally
            {
                if (tempBackup != null)
                {
                    try
                    {
                        if (File.Exists(tempBackup))
                        {
                            File.Delete(tempBackup);
                        }
                    }
                    catch
                    {
                    }
                }
            }
        }

        private static void AppendText(StringBuilder sb, string value)
        {
            string text = value ?? "";
            sb.Append(text.Length.ToString(CultureInfo.InvariantCulture));
            sb.Append(':');
            sb.Append(text);
            sb.Append(';');
        }

        private static void AppendTextList(StringBuilder sb, List<string> values)
        {
            AppendCount(sb, values.Count);
            for (int i = 0; i < values.Count; i++)
            {
                AppendText(sb, values[i]);
            }
        }

        private static void AppendCount(StringBuilder sb, int count)
        {
            sb.Append(count.ToString(CultureInfo.InvariantCulture));
            sb.Append('[');
        }

        private static void AppendInt(StringBuilder sb, int value)
        {
            sb.Append(value.ToString(CultureInfo.InvariantCulture));
        }

        private static void WriteInt32(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value & 0xFF);
            buffer[offset + 1] = (byte)((value >> 8) & 0xFF);
            buffer[offset + 2] = (byte)((value >> 16) & 0xFF);
            buffer[offset + 3] = (byte)((value >> 24) & 0xFF);
        }

        private static int ReadInt32(byte[] buffer, int offset)
        {
            return (int)(buffer[offset] |
                ((int)buffer[offset + 1] << 8) |
                ((int)buffer[offset + 2] << 16) |
                ((int)buffer[offset + 3] << 24));
        }
    }

    public class Sampler
    {
        private bool active;
        private string fingerprint = "";
        private long startTicks;
        private long lastTicks;
        private int sampleCount;
        private bool recorded;

        public Sampler()
        {
            Reset();
        }

        public void Reset()
        {
            active = false;
            fingerprint = "";
            startTicks = 0;
            lastTicks = 0;
            sampleCount = 0;
            recorded = false;
        }

        public bool Observe(Library lib, Layout live, long utcTicks)
        {
            if (lib == null)
            {
                throw new ArgumentNullException("lib");
            }
            if (live == null)
            {
                Reset();
                return false;
            }

            Options options = lib.Settings;
            if (options == null)
            {
                options = new Options();
            }
            if (options.Paused)
            {
                Reset();
                return false;
            }

            int poll = options.Poll > 0 ? options.Poll : 10;
            int stable = options.Stable >= 0 ? options.Stable : 0;
            long pollTicks = (long)poll * TimeSpan.TicksPerMinute;
            long stableTicks = (long)stable * TimeSpan.TicksPerMinute;
            long allowedGap = (pollTicks * 3L) / 2L;
            int requiredSamples = stable / poll + 1;
            if (requiredSamples < 1)
            {
                requiredSamples = 1;
            }

            string fp = State.Fingerprint(live);

            if (!active || !string.Equals(fingerprint, fp, StringComparison.Ordinal))
            {
                Start(fp, utcTicks);
            }
            else if (utcTicks < lastTicks)
            {
                Start(fp, utcTicks);
            }
            else
            {
                long delta = utcTicks - lastTicks;
                if (delta > allowedGap)
                {
                    Start(fp, utcTicks);
                }
                else
                {
                    lastTicks = utcTicks;
                    if (sampleCount < int.MaxValue)
                    {
                        sampleCount++;
                    }
                }
            }

            if (recorded)
            {
                return false;
            }

            long elapsed = utcTicks - startTicks;
            if (sampleCount >= requiredSamples && elapsed >= stableTicks)
            {
                RecordHistory(lib, live, fp, utcTicks);
                recorded = true;
                return true;
            }
            return false;
        }

        private void Start(string fp, long utcTicks)
        {
            active = true;
            fingerprint = fp;
            startTicks = utcTicks;
            lastTicks = utcTicks;
            sampleCount = 1;
            recorded = false;
        }

        private static void RecordHistory(Library lib, Layout live, string fp, long utcTicks)
        {
            if (lib.History == null)
            {
                lib.History = new List<Layout>();
            }
            Layout snapshot = Codec.Copy<Layout>(live);
            if (snapshot == null)
            {
                snapshot = new Layout();
            }
            snapshot.Utc = utcTicks;
            snapshot.Source = Layout.SourceAuto;

            List<Layout> history = lib.History;
            for (int i = history.Count - 1; i >= 0; i--)
            {
                Layout existing = history[i];
                if (existing == null ||
                    (State.IsAutoHistory(existing) &&
                     string.Equals(State.Fingerprint(existing), fp, StringComparison.Ordinal)))
                {
                    history.RemoveAt(i);
                }
            }
            history.Insert(0, snapshot);
            State.TrimHistory(history);
        }
    }
}
