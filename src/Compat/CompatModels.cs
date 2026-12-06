using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Xml;

namespace NewGameMode
{
    [Serializable]
    public sealed class CompatFinding
    {
        public string rule;
        public string severity;
        public string confidence;
        public string target;
        public string message;
        public string[] mods;
        public string evidence;
    }

    [Serializable]
    public sealed class CompatLibraryMatch
    {
        public string folder;
        public string severity;
        public string title;
        public string reason;
    }

    [Serializable]
    public sealed class TechnicalErrorRecord
    {
        public bool present;
        public string classification;
        public string exceptionType;
        public string message;
        public string primaryMod;
        public string[] mods;
        public string[] frames;
        public string url;
        public string packedLog;
        public string timeUtc;
    }

    [Serializable]
    public sealed class CompatReport
    {
        public int schema = 1;
        public string generatedAt;
        public string modVersion;
        public string scanStatus;
        public int durationMs;
        public int targetCount;
        public CompatFinding[] findings;
        public CompatLibraryMatch[] libraryMatches;
        public TechnicalErrorRecord technicalError;
    }

    [Serializable]
    public sealed class ConflictText
    {
        public string cn;
        public string en;
        public string jp;
        public string kr;
        public string ru;

        public string Pick(string locale)
        {
            string normalized = AnnouncementProtocol.NormalizeLocale(locale);
            if (normalized == "cn" && !AnnouncementProtocol.IsBlank(cn)) return cn;
            if (normalized == "en" && !AnnouncementProtocol.IsBlank(en)) return en;
            if (normalized == "jp" && !AnnouncementProtocol.IsBlank(jp)) return jp;
            if (normalized == "kr" && !AnnouncementProtocol.IsBlank(kr)) return kr;
            if (normalized == "ru" && !AnnouncementProtocol.IsBlank(ru)) return ru;
            if (!AnnouncementProtocol.IsBlank(cn)) return cn;
            if (!AnnouncementProtocol.IsBlank(en)) return en;
            return "";
        }
    }

    [Serializable]
    public sealed class ConflictLibraryEntry
    {
        public string modFolder;
        public string modId;
        public ConflictText displayName;
        public string severity;
        public string status;
        public string affectedVersions;
        public string fixedIn;
        public string rougeLikeVersions;
        public ConflictText reason;
        public ConflictText workaround;
        public string evidence;
    }

    [Serializable]
    public sealed class ConflictLibraryDocument
    {
        public int schema;
        public string updatedAt;
        public string version;
        public ConflictLibraryEntry[] entries;
    }

    [Serializable]
    public sealed class CompatModInfo
    {
        public string folder;
        public string modId;
        public string name;
        public bool self;
    }

    [Serializable]
    public sealed class CompatModList
    {
        public CompatModInfo[] mods;
    }

    [Serializable]
    public sealed class CompatModManifest
    {
        public string id;
        public string name;
        public string folderName;
    }

    // Read-only inventory of installed BaseMod folders. It never writes to other
    // mod folders and never loads their assemblies; only names and mod.json are read.
    public static class CompatModInventory
    {
        static readonly object gate = new object();
        static CompatModInfo[] mods;
        static Dictionary<string, string> assemblyFolders;

        public static string BaseModsRoot
        {
            get
            {
                try
                {
                    string data = UnityEngine.Application.dataPath;
                    if (string.IsNullOrEmpty(data)) return null;
                    return Path.Combine(data, "BaseMods");
                }
                catch { return null; }
            }
        }

        public static string SelfFolder
        {
            get
            {
                try { return new DirectoryInfo(Harmony_Patch.path).Name; }
                catch { return "ykmt_LobotomyRougeLike"; }
            }
        }

        public static CompatModInfo[] All
        {
            get
            {
                Ensure();
                return mods;
            }
        }

        static CompatModInfo[] enabledMods;
        static HashSet<string> disabledFolders;
        static readonly Dictionary<string, string> displayNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static CompatModInfo[] Enabled
        {
            get
            {
                Ensure();
                if (enabledMods != null) return enabledMods;
                EnsureEnabled();
                List<CompatModInfo> result = new List<CompatModInfo>();
                foreach (CompatModInfo info in mods)
                    if (info != null && !disabledFolders.Contains(info.folder)) result.Add(info);
                enabledMods = result.ToArray();
                return enabledMods;
            }
        }

        public static bool IsEnabled(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return false;
            Ensure();
            EnsureEnabled();
            return !disabledFolders.Contains(folder);
        }

        public static string DisplayName(string folder, string locale)
        {
            if (string.IsNullOrEmpty(folder)) return folder ?? "";
            string normalized = AnnouncementProtocol.NormalizeLocale(locale);
            string key = folder + "|" + normalized;
            string cached;
            if (displayNames.TryGetValue(key, out cached)) return cached;
            string name = null;
            try
            {
                string root = BaseModsRoot;
                string directory = root == null ? null : Path.Combine(root, folder);
                if (directory != null && Directory.Exists(directory))
                {
                    string info = Path.Combine(directory, "Info");
                    foreach (string lang in new[] { normalized, "en", "cn" })
                    {
                        name = ReadInfoName(Path.Combine(Path.Combine(info, lang), "info.xml"));
                        if (string.IsNullOrEmpty(name)) name = ReadInfoName(Path.Combine(Path.Combine(info, lang), "Info.xml"));
                        if (!string.IsNullOrEmpty(name)) break;
                    }
                    if (string.IsNullOrEmpty(name) && Directory.Exists(info))
                    {
                        foreach (string candidate in Directory.GetFiles(info, "info.xml", SearchOption.AllDirectories))
                        {
                            name = ReadInfoName(candidate);
                            if (!string.IsNullOrEmpty(name)) break;
                        }
                    }
                }
                if (string.IsNullOrEmpty(name))
                {
                    CompatModInfo info = FindByFolder(folder);
                    if (info != null && !string.IsNullOrEmpty(info.name)) name = info.name;
                }
            }
            catch { }
            if (string.IsNullOrEmpty(name)) name = folder;
            displayNames[key] = name;
            return name;
        }

        static string ReadInfoName(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
                XmlDocument document = new XmlDocument();
                document.Load(path);
                XmlNode node = document.SelectSingleNode("//name");
                return node == null ? null : (node.InnerText ?? "").Trim();
            }
            catch { return null; }
        }

        static void EnsureEnabled()
        {
            if (disabledFolders != null) return;
            disabledFolders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string path = BaseModsRoot == null ? null : Path.Combine(BaseModsRoot, "BaseModList_v2.xml");
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    XmlDocument document = new XmlDocument();
                    document.Load(path);
                    XmlNodeList nodes = document.SelectNodes("//ModInfoXml");
                    if (nodes == null) return;
                    foreach (XmlNode node in nodes)
                    {
                        if (node == null) continue;
                        string folder = ChildText(node, "modfoldername");
                        string useit = ChildText(node, "Useit");
                        if (string.IsNullOrEmpty(folder)) continue;
                        if (string.Equals(useit, "false", StringComparison.OrdinalIgnoreCase)) disabledFolders.Add(folder);
                    }
                }
            }
            catch { }
        }

        static string ChildText(XmlNode node, string name)
        {
            foreach (XmlNode child in node.ChildNodes)
                if (child != null && string.Equals(child.Name, name, StringComparison.OrdinalIgnoreCase)) return (child.InnerText ?? "").Trim();
            return null;
        }

        public static void Refresh()
        {
            lock (gate)
            {
                mods = null;
                assemblyFolders = null;
                enabledMods = null;
                disabledFolders = null;
                displayNames.Clear();
            }
        }

        public static CompatModInfo FindByFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return null;
            foreach (CompatModInfo info in All)
                if (info != null && string.Equals(info.folder, folder, StringComparison.OrdinalIgnoreCase)) return info;
            return null;
        }

        public static string FolderForAssemblyName(string simpleName)
        {
            if (string.IsNullOrEmpty(simpleName)) return null;
            Ensure();
            string folder;
            if (assemblyFolders != null && assemblyFolders.TryGetValue(simpleName, out folder)) return folder;
            return null;
        }

        public static string FolderForLocation(string location)
        {
            string root = BaseModsRoot;
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(location)) return null;
            try
            {
                string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                string full = Path.GetFullPath(location);
                if (!full.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) return null;
                string relative = full.Substring(fullRoot.Length);
                int slash = relative.IndexOfAny(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar });
                return slash <= 0 ? null : relative.Substring(0, slash);
            }
            catch { return null; }
        }

        public static bool IsSelfLocation(string location)
        {
            if (string.IsNullOrEmpty(location)) return false;
            try
            {
                string self = Path.GetFullPath(Harmony_Patch.path).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                return Path.GetFullPath(location).StartsWith(self, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        public static string Json()
        {
            return AnnouncementJson.Write(new CompatModList { mods = All });
        }

        static void Ensure()
        {
            if (mods != null) return;
            lock (gate)
            {
                if (mods != null) return;
                Stopwatch watch = Stopwatch.StartNew();
                List<CompatModInfo> found = new List<CompatModInfo>();
                string root = BaseModsRoot;
                if (!string.IsNullOrEmpty(root) && Directory.Exists(root))
                {
                    string[] directories = null;
                    try { directories = Directory.GetDirectories(root); }
                    catch { directories = null; }
                    if (directories != null)
                    {
                        Array.Sort(directories, StringComparer.OrdinalIgnoreCase);
                        foreach (string directory in directories)
                        {
                            try
                            {
                                string folder = Path.GetFileName(directory);
                                string id = folder;
                                string name = folder;
                                string manifest = Path.Combine(directory, "mod.json");
                                if (File.Exists(manifest))
                                {
                                    try
                                    {
                                        CompatModManifest parsed = AnnouncementJson.Read<CompatModManifest>(File.ReadAllText(manifest));
                                        if (parsed != null)
                                        {
                                            if (!string.IsNullOrEmpty(parsed.id)) id = parsed.id;
                                            if (!string.IsNullOrEmpty(parsed.name)) name = parsed.name;
                                        }
                                    }
                                    catch { }
                                }
                                found.Add(new CompatModInfo
                                {
                                    folder = folder,
                                    modId = id,
                                    name = name,
                                    self = string.Equals(folder, SelfFolder, StringComparison.OrdinalIgnoreCase)
                                });
                            }
                            catch { }
                        }
                    }
                }
                mods = found.ToArray();
                assemblyFolders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (CompatModInfo info in mods)
                {
                    if (info == null) continue;
                    try
                    {
                        string directory = Path.Combine(root, info.folder);
                        foreach (string dll in Directory.GetFiles(directory, "*.dll", SearchOption.AllDirectories))
                        {
                            string simple = Path.GetFileNameWithoutExtension(dll);
                            if (!string.IsNullOrEmpty(simple) && !assemblyFolders.ContainsKey(simple)) assemblyFolders.Add(simple, info.folder);
                        }
                    }
                    catch { }
                }
                try { Harmony_Patch.LogInfo("[LobotomyRougeLike] COMPAT inventory mods=" + mods.Length + " assemblies=" + (assemblyFolders == null ? 0 : assemblyFolders.Count) + " ms=" + watch.ElapsedMilliseconds); } catch { }
            }
        }
    }

    // Records every patch this mod installs so the scanner only checks our own
    // targets instead of walking the whole Harmony graph.
    public static class CompatPatchRegistry
    {
        public sealed class Entry
        {
            public MethodBase target;
            public string owner;
            public MethodInfo patch;
            public string kind;
        }

        static readonly object gate = new object();
        static readonly List<Entry> entries = new List<Entry>();
        static readonly HashSet<string> owners = new HashSet<string>(StringComparer.Ordinal);

        public static void Record(MethodBase target, string owner, MethodInfo patch, string kind)
        {
            if (target == null || patch == null) return;
            try
            {
                lock (gate)
                {
                    if (!string.IsNullOrEmpty(owner)) owners.Add(owner);
                    foreach (Entry entry in entries)
                    {
                        if (entry.target == target && entry.patch == patch &&
                            string.Equals(entry.owner, owner, StringComparison.Ordinal) &&
                            string.Equals(entry.kind, kind, StringComparison.Ordinal)) return;
                    }
                    entries.Add(new Entry { target = target, owner = owner ?? "", patch = patch, kind = kind ?? "" });
                }
            }
            catch { }
        }

        public static Entry[] Snapshot()
        {
            lock (gate) return entries.ToArray();
        }

        public static string[] Owners
        {
            get
            {
                lock (gate)
                {
                    string[] result = new string[owners.Count];
                    owners.CopyTo(result);
                    return result;
                }
            }
        }

        public static bool IsOurs(string owner)
        {
            if (string.IsNullOrEmpty(owner)) return false;
            lock (gate) return owners.Contains(owner);
        }
    }
}
