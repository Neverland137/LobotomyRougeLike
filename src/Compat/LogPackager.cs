using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace NewGameMode
{
    // Packages only the key diagnostics into a small store-only zip. The game
    // runtime is .NET 3.5 and has no System.IO.Compression, so this writer is
    // deliberately self-contained and uses no external process.
    public static class LogPackager
    {
        public static string Pack(out string error)
        {
            error = null;
            string name = "LobotomyRougeLike_Logs_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".zip";
            string[] roots = new[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Harmony_Patch.path
            };
            string lastError = null;
            foreach (string root in roots)
            {
                if (string.IsNullOrEmpty(root)) continue;
                try
                {
                    Directory.CreateDirectory(root);
                    string path = Path.Combine(root, name);
                    WriteZip(path);
                    return path;
                }
                catch (Exception ex) { lastError = ex.Message; }
            }
            // Last resort: a folder with the same files, so the player can still upload it.
            foreach (string root in roots)
            {
                if (string.IsNullOrEmpty(root)) continue;
                try
                {
                    string folder = Path.Combine(root, name.Substring(0, name.Length - 4));
                    WriteFolder(folder);
                    error = "zip failed; folder created: " + lastError;
                    return folder;
                }
                catch (Exception ex) { lastError = ex.Message; }
            }
            error = lastError ?? "no writable destination";
            return null;
        }

        static void WriteZip(string path)
        {
            StoredZip zip = new StoredZip();
            AddText(zip, "summary.txt", SummaryText());
            TechnicalErrorRecord technical = CompatRuntime.LastTechnicalError;
            if (technical != null && technical.present) AddText(zip, "technical_error.txt", TechnicalText(technical));
            AddText(zip, "compat_report.json", AnnouncementJson.Write(CompatRuntime.Report));
            AddText(zip, "installed_mods.json", CompatModInventory.Json());
            AddText(zip, "system.txt", SystemText());
            AddTail(zip, "mod_log_tail.txt", LatestOwnLog(), 1024 * 1024);
            AddTail(zip, "basemod_log_tail.txt", Path.Combine(Path.Combine(Application.persistentDataPath, "LobotomyBaseMod"), "Log.txt"), 512 * 1024);
            AddTail(zip, "unity_player_tail.txt", Path.Combine(Application.persistentDataPath, "Player.log"), 512 * 1024);
            zip.Save(path);
        }

        static void WriteFolder(string folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "summary.txt"), SummaryText(), Encoding.UTF8);
            TechnicalErrorRecord technical = CompatRuntime.LastTechnicalError;
            if (technical != null && technical.present) File.WriteAllText(Path.Combine(folder, "technical_error.txt"), TechnicalText(technical), Encoding.UTF8);
            File.WriteAllText(Path.Combine(folder, "compat_report.json"), AnnouncementJson.Write(CompatRuntime.Report), Encoding.UTF8);
            File.WriteAllText(Path.Combine(folder, "installed_mods.json"), CompatModInventory.Json(), Encoding.UTF8);
            File.WriteAllText(Path.Combine(folder, "system.txt"), SystemText(), Encoding.UTF8);
            CopyTail(LatestOwnLog(), Path.Combine(folder, "mod_log_tail.txt"), 1024 * 1024);
            CopyTail(Path.Combine(Path.Combine(Application.persistentDataPath, "LobotomyBaseMod"), "Log.txt"), Path.Combine(folder, "basemod_log_tail.txt"), 512 * 1024);
            CopyTail(Path.Combine(Application.persistentDataPath, "Player.log"), Path.Combine(folder, "unity_player_tail.txt"), 512 * 1024);
        }

        static void AddText(StoredZip zip, string name, string text)
        {
            zip.Add(name, Encoding.UTF8.GetBytes(text ?? ""));
        }

        static void AddTail(StoredZip zip, string name, string path, int maxBytes)
        {
            string text = ReadTail(path, maxBytes);
            if (text != null) AddText(zip, name, text);
        }

        static void CopyTail(string source, string destination, int maxBytes)
        {
            string text = ReadTail(source, maxBytes);
            if (text != null) File.WriteAllText(destination, text, Encoding.UTF8);
        }

        static string ReadTail(string path, int maxBytes)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    long start = Math.Max(0, stream.Length - maxBytes);
                    stream.Seek(start, SeekOrigin.Begin);
                    byte[] buffer = new byte[(int)(stream.Length - start)];
                    int read = 0;
                    while (read < buffer.Length)
                    {
                        int part = stream.Read(buffer, read, buffer.Length - read);
                        if (part <= 0) break;
                        read += part;
                    }
                    string text = Encoding.UTF8.GetString(buffer, 0, read);
                    if (start > 0) text = "[truncated; showing last " + read + " bytes]\n" + text;
                    return text;
                }
            }
            catch { return null; }
        }

        static string LatestOwnLog()
        {
            try
            {
                string directory = Path.Combine(Harmony_Patch.path, "LobotomyRougeLog");
                if (!Directory.Exists(directory)) return null;
                string[] files = Directory.GetFiles(directory, "LobotomyRougeLike-*.log");
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                return files.Length == 0 ? null : files[files.Length - 1];
            }
            catch { return null; }
        }

        static string SummaryText()
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("LobotomyRougeLike compatibility package");
            text.AppendLine("createdUtc=" + DateTime.UtcNow.ToString("o"));
            text.AppendLine("modVersion=" + Harmony_Patch.VERSION);
            text.AppendLine("scanStatus=" + CompatRuntime.Report.scanStatus);
            text.AppendLine("targets=" + CompatRuntime.Report.targetCount);
            text.AppendLine("durationMs=" + CompatRuntime.Report.durationMs);
            TechnicalErrorRecord technical = CompatRuntime.LastTechnicalError;
            if (technical != null && technical.present)
            {
                text.AppendLine("technical.classification=" + technical.classification);
                text.AppendLine("technical.primaryMod=" + (technical.primaryMod ?? "none"));
                text.AppendLine("technical.exception=" + technical.exceptionType);
            }
            text.AppendLine("contents=summary, technical_error (if present), compat_report, installed_mods, system, key log tails");
            text.AppendLine("privacy=no save files, no screenshots, no full logs; log tails can contain local paths");
            return text.ToString();
        }

        static string TechnicalText(TechnicalErrorRecord record)
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("classification=" + record.classification);
            text.AppendLine("primaryMod=" + (record.primaryMod ?? "none"));
            text.AppendLine("url=" + record.url);
            text.AppendLine("timeUtc=" + record.timeUtc);
            text.AppendLine("exception=" + record.exceptionType);
            text.AppendLine("message=" + record.message);
            if (record.mods != null) foreach (string mod in record.mods) text.AppendLine("relatedMod=" + mod);
            if (record.frames != null)
            {
                text.AppendLine("frames:");
                foreach (string frame in record.frames) text.AppendLine("  " + frame);
            }
            return text.ToString();
        }

        static string SystemText()
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("os=" + Environment.OSVersion.VersionString);
            text.AppendLine("unity=" + Application.unityVersion);
            text.AppendLine("game=" + Application.version);
            text.AppendLine("language=" + Application.systemLanguage);
            text.AppendLine("screen=" + Screen.width + "x" + Screen.height);
            text.AppendLine("modPath=" + Harmony_Patch.path);
            text.AppendLine("baseMods=" + CompatModInventory.BaseModsRoot);
            return text.ToString();
        }

        sealed class StoredZip
        {
            sealed class Entry
            {
                public string name;
                public byte[] data;
                public uint crc;
                public ushort time;
                public ushort date;
            }

            readonly List<Entry> entries = new List<Entry>();
            static uint[] crcTable;

            public void Add(string name, byte[] data)
            {
                Entry entry = new Entry
                {
                    name = string.IsNullOrEmpty(name) ? "file" : name,
                    data = data ?? new byte[0],
                    crc = Crc32(data ?? new byte[0]),
                    time = DosTime(DateTime.Now),
                    date = DosDate(DateTime.Now)
                };
                entries.Add(entry);
            }

            public void Save(string path)
            {
                using (MemoryStream memory = new MemoryStream())
                {
                    using (BinaryWriter writer = new BinaryWriter(memory, Encoding.ASCII))
                    {
                        List<long> offsets = new List<long>();
                        foreach (Entry entry in entries)
                        {
                            offsets.Add(memory.Position);
                            byte[] name = Encoding.ASCII.GetBytes(entry.name);
                            writer.Write((uint)0x04034b50);
                            writer.Write((ushort)20);
                            writer.Write((ushort)0);
                            writer.Write((ushort)0);
                            writer.Write(entry.time);
                            writer.Write(entry.date);
                            writer.Write(entry.crc);
                            writer.Write((uint)entry.data.Length);
                            writer.Write((uint)entry.data.Length);
                            writer.Write((ushort)name.Length);
                            writer.Write((ushort)0);
                            writer.Write(name);
                            writer.Write(entry.data);
                        }
                        long centralStart = memory.Position;
                        for (int i = 0; i < entries.Count; i++)
                        {
                            Entry entry = entries[i];
                            byte[] name = Encoding.ASCII.GetBytes(entry.name);
                            writer.Write((uint)0x02014b50);
                            writer.Write((ushort)20);
                            writer.Write((ushort)20);
                            writer.Write((ushort)0);
                            writer.Write((ushort)0);
                            writer.Write(entry.time);
                            writer.Write(entry.date);
                            writer.Write(entry.crc);
                            writer.Write((uint)entry.data.Length);
                            writer.Write((uint)entry.data.Length);
                            writer.Write((ushort)name.Length);
                            writer.Write((ushort)0);
                            writer.Write((ushort)0);
                            writer.Write((ushort)0);
                            writer.Write((ushort)0);
                            writer.Write((uint)0);
                            writer.Write((uint)offsets[i]);
                            writer.Write(name);
                        }
                        long centralSize = memory.Position - centralStart;
                        writer.Write((uint)0x06054b50);
                        writer.Write((ushort)0);
                        writer.Write((ushort)0);
                        writer.Write((ushort)entries.Count);
                        writer.Write((ushort)entries.Count);
                        writer.Write((uint)centralSize);
                        writer.Write((uint)centralStart);
                        writer.Write((ushort)0);
                    }
                    string temp = path + ".tmp";
                    File.WriteAllBytes(temp, memory.ToArray());
                    if (File.Exists(path)) File.Delete(path);
                    File.Move(temp, path);
                }
            }

            static ushort DosTime(DateTime time)
            {
                return (ushort)((time.Hour << 11) | (time.Minute << 5) | (time.Second / 2));
            }

            static ushort DosDate(DateTime time)
            {
                int year = Math.Max(1980, time.Year);
                return (ushort)(((year - 1980) << 9) | (time.Month << 5) | time.Day);
            }

            static uint Crc32(byte[] data)
            {
                if (crcTable == null)
                {
                    crcTable = new uint[256];
                    for (uint i = 0; i < 256; i++)
                    {
                        uint value = i;
                        for (int bit = 0; bit < 8; bit++)
                            value = (value & 1) != 0 ? (0xEDB88320u ^ (value >> 1)) : (value >> 1);
                        crcTable[i] = value;
                    }
                }
                uint crc = 0xFFFFFFFFu;
                foreach (byte value in data) crc = crcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
                return crc ^ 0xFFFFFFFFu;
            }
        }
    }
}
