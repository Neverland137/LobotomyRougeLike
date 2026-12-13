using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Harmony;
using UnityEngine;

namespace NewGameMode
{
    // Runtime conflict check. It only inspects targets this mod patched (plus a
    // tiny watchlist), so it does not walk the whole Harmony graph at startup.
    public sealed class CompatRuntime : MonoBehaviour
    {
        public const string ConflictSurveyUrl = "https://wj.qq.com/s2/28773408/6fpk/";
        public const string SelfSurveyUrl = "https://wj.qq.com/s2/28773104/kuzd/";
        public const string DetailScheme = "lobotomyrougelike://compat";
        public const string NoticeListScheme = "lobotomyrougelike://notice-005";

        static CompatRuntime current;
        static CompatReport report;
        static TechnicalErrorRecord lastTechnicalError;
        static bool scanning;
        static MethodBase[] watchCache;
        static readonly HashSet<MethodBase> watchSet = new HashSet<MethodBase>();
        static readonly Dictionary<Assembly, string> folderCache = new Dictionary<Assembly, string>();

        public static CompatReport Report
        {
            get
            {
                EnsureReport();
                return report;
            }
        }

        public static TechnicalErrorRecord LastTechnicalError
        {
            get { return lastTechnicalError; }
        }

        public static bool Scanning { get { return scanning; } }

        public static void Install()
        {
            if (current != null) return;
            try
            {
                GameObject root = new GameObject("LobotomyRougeLike.CompatRuntime");
                UnityEngine.Object.DontDestroyOnLoad(root);
                current = root.AddComponent<CompatRuntime>();
                EnsureReport();
                Harmony_Patch.LogInfo("[LobotomyRougeLike] COMPAT install targets=0 watchlist=" + WatchTargets().Length);
            }
            catch (Exception ex)
            {
                try { Harmony_Patch.LogError("[LobotomyRougeLike] COMPAT install failed " + ex); } catch { }
            }
        }

        public static void CheckAndOpen()
        {
            try
            {
                Install();
                if (current == null) return;
                if (scanning) return;
                S1Flow.Trigger("compat.check", "source=title-button");
                current.StartCoroutine(current.ScanAndOpen());
            }
            catch (Exception ex)
            {
                try { Harmony_Patch.LogError("[LobotomyRougeLike] COMPAT check failed " + ex); } catch { }
            }
        }

        public static void ScanNow(string source)
        {
            try
            {
                Install();
                if (current == null) return;
                S1Flow.Trigger("compat.scan", "source=" + source);
                current.ScanSync();
            }
            catch (Exception ex)
            {
                try { Harmony_Patch.LogError("[LobotomyRougeLike] COMPAT scan_now failed " + ex); } catch { }
            }
        }

        public static void RecordTechnicalError(TechnicalErrorRecord record)
        {
            try
            {
                if (record == null) return;
                lastTechnicalError = record;
                EnsureReport();
                report.technicalError = record;
                WriteReport();
                Harmony_Patch.LogInfo("[LobotomyRougeLike] COMPAT technical class=" + record.classification +
                    " primary=" + (record.primaryMod ?? "none") + " url=" + record.url);
            }
            catch (Exception ex)
            {
                try { Harmony_Patch.LogError("[LobotomyRougeLike] COMPAT technical record failed " + ex); } catch { }
            }
        }

        public static CompatLibraryMatch[] LibraryMatches()
        {
            List<CompatLibraryMatch> matches = new List<CompatLibraryMatch>();
            try
            {
                ConflictLibraryDocument library = AnnouncementRuntime.Library;
                if (library == null || library.entries == null) return matches.ToArray();
                string locale = CurrentLocale();
                foreach (ConflictLibraryEntry entry in library.entries)
                {
                    if (entry == null || !string.Equals(entry.status, "confirmed", StringComparison.OrdinalIgnoreCase)) continue;
                    string folder = InstalledFolder(entry);
                    if (folder == null) continue;
                    string title = entry.displayName == null ? folder : entry.displayName.Pick(locale);
                    string reason = entry.reason == null ? "" : entry.reason.Pick(locale);
                    matches.Add(new CompatLibraryMatch
                    {
                        folder = folder,
                        severity = entry.severity ?? "minor",
                        title = string.IsNullOrEmpty(title) ? folder : title,
                        reason = reason
                    });
                }
            }
            catch { }
            return matches.ToArray();
        }

        static string InstalledFolder(ConflictLibraryEntry entry)
        {
            if (entry == null) return null;
            foreach (CompatModInfo info in CompatModInventory.All)
            {
                if (info == null || info.self) continue;
                if (!string.IsNullOrEmpty(entry.modFolder) && string.Equals(entry.modFolder, info.folder, StringComparison.OrdinalIgnoreCase))
                    return info.folder;
                if (!string.IsNullOrEmpty(entry.modId) && string.Equals(entry.modId, info.modId, StringComparison.OrdinalIgnoreCase))
                    return info.folder;
            }
            return null;
        }

        static string CurrentLocale()
        {
            try { return GlobalGameManager.instance == null ? "cn" : GlobalGameManager.instance.GetCurrentLanguage(); }
            catch { return "cn"; }
        }

        static void EnsureReport()
        {
            if (report != null) return;
            report = new CompatReport
            {
                generatedAt = DateTime.UtcNow.ToString("o"),
                modVersion = Harmony_Patch.VERSION,
                scanStatus = "not_run",
                findings = new CompatFinding[0],
                libraryMatches = new CompatLibraryMatch[0],
                technicalError = new TechnicalErrorRecord { present = false, classification = "none", mods = new string[0], frames = new string[0] }
            };
        }

        static void WriteReport()
        {
            try
            {
                EnsureReport();
                report.generatedAt = DateTime.UtcNow.ToString("o");
                report.libraryMatches = LibraryMatches();
                string directory = Path.Combine(Harmony_Patch.path, "LobotomyRougeLog");
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, "compat_report.json");
                string temp = path + ".tmp";
                File.WriteAllText(temp, AnnouncementJson.Write(report));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            catch (Exception ex)
            {
                try { Harmony_Patch.LogWarning("[LobotomyRougeLike] COMPAT report write failed " + ex.Message); } catch { }
            }
        }

        IEnumerator ScanAndOpen()
        {
            scanning = true;
            yield return ScanRoutine();
            scanning = false;
            try { AnnouncementRuntime.OpenCompatResult(); }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] COMPAT open result failed " + ex.Message); }
        }

        IEnumerator ScanRoutine()
        {
            Stopwatch watch = Stopwatch.StartNew();
            List<MethodBase> targets = new List<MethodBase>();
            HashSet<MethodBase> seen = new HashSet<MethodBase>();
            foreach (CompatPatchRegistry.Entry entry in CompatPatchRegistry.Snapshot())
            {
                if (entry == null || entry.target == null || !seen.Add(entry.target)) continue;
                targets.Add(entry.target);
            }
            foreach (MethodBase watchTarget in WatchTargets())
                if (watchTarget != null && seen.Add(watchTarget)) targets.Add(watchTarget);

            List<CompatFinding> findings = new List<CompatFinding>();
            long listMs = watch.ElapsedMilliseconds;
            int processed = 0;
            foreach (MethodBase target in targets)
            {
                try { CollectFindings(target, findings); }
                catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] COMPAT target failed " + TargetName(target) + " " + ex.GetType().Name); }
                processed++;
                if ((processed % 20) == 0) yield return null;
            }
            ScanCreatureGen(findings);
            ScanEquipmentCompatibility(findings);
            watch.Stop();
            report.scanStatus = "ok";
            report.durationMs = (int)watch.ElapsedMilliseconds;
            report.targetCount = targets.Count;
            report.findings = findings.ToArray();
            report.technicalError = lastTechnicalError ?? report.technicalError;
            WriteReport();
            Harmony_Patch.LogInfo("[LobotomyRougeLike] COMPAT timing list=" + listMs + " collect=" + (report.durationMs - listMs) + " total=" + report.durationMs);
            Harmony_Patch.LogInfo("[LobotomyRougeLike] COMPAT summary severe=" + Count(findings, "S1") +
                " minor=" + Count(findings, "S2") + " info=" + Count(findings, "S3") +
                " durationMs=" + report.durationMs + " targets=" + report.targetCount);
            try { S1Flow.Trigger("compat.summary", "severe=" + Count(findings, "S1") + " minor=" + Count(findings, "S2") + " durationMs=" + report.durationMs + " targets=" + report.targetCount); } catch { }
        }

        void ScanSync()
        {
            Stopwatch watch = Stopwatch.StartNew();
            List<MethodBase> targets = new List<MethodBase>();
            HashSet<MethodBase> seen = new HashSet<MethodBase>();
            foreach (CompatPatchRegistry.Entry entry in CompatPatchRegistry.Snapshot())
                if (entry != null && entry.target != null && seen.Add(entry.target)) targets.Add(entry.target);
            foreach (MethodBase watchTarget in WatchTargets())
                if (watchTarget != null && seen.Add(watchTarget)) targets.Add(watchTarget);
            List<CompatFinding> findings = new List<CompatFinding>();
            foreach (MethodBase target in targets)
            {
                try { CollectFindings(target, findings); }
                catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] COMPAT target failed " + TargetName(target) + " " + ex.GetType().Name); }
            }
            ScanCreatureGen(findings);
            ScanEquipmentCompatibility(findings);
            watch.Stop();
            report.scanStatus = "ok";
            report.durationMs = (int)watch.ElapsedMilliseconds;
            report.targetCount = targets.Count;
            report.findings = findings.ToArray();
            report.technicalError = lastTechnicalError ?? report.technicalError;
            WriteReport();
            Harmony_Patch.LogInfo("[LobotomyRougeLike] COMPAT summary severe=" + Count(findings, "S1") +
                " minor=" + Count(findings, "S2") + " info=" + Count(findings, "S3") +
                " durationMs=" + report.durationMs + " targets=" + report.targetCount);
            try { S1Flow.Trigger("compat.summary", "severe=" + Count(findings, "S1") + " minor=" + Count(findings, "S2") + " durationMs=" + report.durationMs + " targets=" + report.targetCount); } catch { }
        }

        static int Count(List<CompatFinding> findings, string severity)
        {
            int count = 0;
            foreach (CompatFinding finding in findings) if (finding != null && finding.severity == severity) count++;
            return count;
        }

        static MethodBase[] WatchTargets()
        {
            if (watchCache != null) return watchCache;
            List<MethodBase> result = new List<MethodBase>();
            try
            {
                AddFirst(result, typeof(InventoryModel), "LoadGlobalData");
                AddFirst(result, typeof(InventoryModel), "CheckEquipmentCount_Mod");
            }
            catch { }
            watchCache = result.ToArray();
            watchSet.Clear();
            foreach (MethodBase method in watchCache) if (method != null) watchSet.Add(method);
            return watchCache;
        }

        static void AddFirst(List<MethodBase> list, Type type, string name)
        {
            try
            {
                foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static))
                    if (method.Name == name) { list.Add(method); return; }
            }
            catch { }
        }

        sealed class PatchView
        {
            public string owner;
            public string kind;
            public MethodInfo patch;
            public int priority;
            public string[] before;
            public string[] after;
            public string folder;
            public bool ours;
        }

        static void CollectFindings(MethodBase target, List<CompatFinding> findings)
        {
            object info = GetPatchInfo(target);
            if (info == null) return;
            List<PatchView> views = new List<PatchView>();
            AddViews(views, info, "prefixes", "Prefix");
            AddViews(views, info, "postfixes", "Postfix");
            AddViews(views, info, "transpilers", "Transpiler");
            if (views.Count == 0) return;

            List<PatchView> ours = new List<PatchView>();
            List<PatchView> others = new List<PatchView>();
            foreach (PatchView view in views)
            {
                if (view == null) continue;
                view.ours = CompatPatchRegistry.IsOurs(view.owner) || IsSelfAssembly(view.patch);
                if (view.ours) ours.Add(view); else others.Add(view);
            }
            if (ours.Count == 0)
            {
                foreach (PatchView other in others)
                {
                    if (other.folder == null) continue;
                    if (other.kind != "Prefix" && other.kind != "Transpiler") continue;
                    // Watchlist targets are methods this mod calls but may not patch.
                    if (IsWatchTarget(target))
                        AddFinding(findings, "watchlist", "S2", "high", target, new[] { other.folder }, "another mod patches a method this mod calls");
                }
                return;
            }

            foreach (PatchView other in others)
            {
                if (other == null) continue;
                if (string.IsNullOrEmpty(other.owner) && other.patch == null) continue;
                string folder = other.folder;
                if (CompatPatchRegistry.IsOurs(other.owner) && !IsSelfAssembly(other.patch))
                {
                    AddFinding(findings, "owner-duplicate", "S1", "high", target, new[] { folder ?? "unknown" }, "the same Harmony owner is used by another assembly");
                    continue;
                }
                if (folder == null) continue;

                bool ourTranspiler = false, ourBoolPrefix = false;
                foreach (PatchView mine in ours)
                {
                    if (mine.kind == "Transpiler") ourTranspiler = true;
                    if (mine.kind == "Prefix" && mine.patch != null && mine.patch.ReturnType == typeof(bool)) ourBoolPrefix = true;
                }
                if (ourTranspiler && other.kind == "Transpiler")
                    AddFinding(findings, "transpiler", "S1", "high", target, new[] { folder }, "both mods transpile the same method");
                if (ourBoolPrefix && other.kind == "Prefix")
                    AddFinding(findings, "bool-prefix", "S2", "medium", target, new[] { folder }, "both mods have a prefix that can skip the original");
                if (OrderCycle(ours, other))
                    AddFinding(findings, "order-cycle", "S1", "high", target, new[] { folder }, "HarmonyBefore/After constraints conflict");
                if (IsWatchTarget(target) && (other.kind == "Prefix" || other.kind == "Transpiler"))
                    AddFinding(findings, "watchlist", "S2", "high", target, new[] { folder }, "another mod patches a method this mod calls");
            }
        }

        static bool OrderCycle(List<PatchView> ours, PatchView other)
        {
            foreach (PatchView mine in ours)
            {
                if (mine == null || other == null) continue;
                bool mineBeforeOther = Contains(mine.before, other.owner);
                bool otherBeforeMine = Contains(other.before, mine.owner);
                bool mineAfterOther = Contains(mine.after, other.owner);
                bool otherAfterMine = Contains(other.after, mine.owner);
                if ((mineBeforeOther && otherBeforeMine) || (mineAfterOther && otherAfterMine)) return true;
            }
            return false;
        }

        static bool Contains(string[] values, string owner)
        {
            if (values == null || string.IsNullOrEmpty(owner)) return false;
            foreach (string value in values) if (string.Equals(value, owner, StringComparison.Ordinal)) return true;
            return false;
        }

        static bool IsWatchTarget(MethodBase target)
        {
            if (watchCache == null) WatchTargets();
            return target != null && watchSet.Contains(target);
        }

        static void AddViews(List<PatchView> views, object info, string fieldName, string kind)
        {
            try
            {
                FieldInfo field = info.GetType().GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
                Array array = field == null ? null : field.GetValue(info) as Array;
                if (array == null) return;
                foreach (object item in array)
                {
                    if (item == null) continue;
                    Type type = item.GetType();
                    PatchView view = new PatchView
                    {
                        kind = kind,
                        owner = Field<string>(type, item, "owner"),
                        patch = Field<MethodInfo>(type, item, "patch"),
                        priority = FieldInt(type, item, "priority"),
                        before = Field<string[]>(type, item, "before"),
                        after = Field<string[]>(type, item, "after")
                    };
                    view.folder = FolderForPatch(view.patch);
                    views.Add(view);
                }
            }
            catch { }
        }

        static T Field<T>(Type type, object item, string name) where T : class
        {
            FieldInfo field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            return field == null ? null : field.GetValue(item) as T;
        }

        static int FieldInt(Type type, object item, string name)
        {
            FieldInfo field = type.GetField(name, BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            if (field == null) return 0;
            object value = field.GetValue(item);
            return value is int ? (int)value : 0;
        }

        static string FolderForPatch(MethodInfo patch)
        {
            if (patch == null) return null;
            try
            {
                Assembly assembly = patch.DeclaringType == null ? null : patch.DeclaringType.Assembly;
                if (assembly == null) return null;
                string cached;
                if (folderCache.TryGetValue(assembly, out cached)) return cached;
                string location = assembly.Location;
                string folder = null;
                if (CompatModInventory.IsSelfLocation(location)) folder = CompatModInventory.SelfFolder;
                if (string.IsNullOrEmpty(folder)) folder = CompatModInventory.FolderForLocation(location);
                if (string.IsNullOrEmpty(folder)) folder = CompatModInventory.FolderForAssemblyName(assembly.GetName().Name);
                folderCache[assembly] = folder;
                return folder;
            }
            catch { return null; }
        }

        static bool IsSelfAssembly(MethodInfo patch)
        {
            try
            {
                if (patch == null) return false;
                Assembly assembly = patch.DeclaringType == null ? null : patch.DeclaringType.Assembly;
                if (assembly == null) return false;
                if (assembly == typeof(CompatRuntime).Assembly) return true;
                return CompatModInventory.IsSelfLocation(assembly.Location);
            }
            catch { return false; }
        }

        static Type sharedStateType;
        static MethodInfo getPatchInfoMethod;

        static object GetPatchInfo(MethodBase target)
        {
            try
            {
                if (getPatchInfoMethod == null)
                {
                    sharedStateType = typeof(HarmonyInstance).Assembly.GetType("Harmony.HarmonySharedState");
                    if (sharedStateType == null) return null;
                    getPatchInfoMethod = sharedStateType.GetMethod("GetPatchInfo", BindingFlags.NonPublic | BindingFlags.Static);
                    if (getPatchInfoMethod == null) return null;
                }
                return getPatchInfoMethod.Invoke(null, new object[] { target });
            }
            catch { return null; }
        }

        static void AddFinding(List<CompatFinding> findings, string rule, string severity, string confidence,
            MethodBase target, string[] mods, string evidence)
        {
            AddFindingCore(findings, rule, severity, confidence, TargetName(target), mods, null, evidence);
        }

        static void AddFindingCore(List<CompatFinding> findings, string rule, string severity, string confidence,
            string targetName, string[] mods, string message, string evidence)
        {
            foreach (CompatFinding existing in findings)
            {
                if (existing == null || existing.rule != rule || existing.target != targetName) continue;
                if (existing.mods != null && mods != null && existing.mods.Length == mods.Length && existing.mods.Length > 0 && existing.mods[0] == mods[0]) return;
            }
            string text = string.IsNullOrEmpty(message) ? JoinDisplayNames(mods) : message;
            findings.Add(new CompatFinding
            {
                rule = rule,
                severity = severity,
                confidence = confidence,
                target = targetName,
                message = text,
                mods = mods ?? new string[0],
                evidence = evidence ?? ""
            });
            Harmony_Patch.LogInfo("[LobotomyRougeLike] COMPAT " + severity + " rule=" + rule + " target=" + targetName + " mods=" + string.Join(",", mods ?? new string[0]) + " text=" + text);
            try { S1Flow.Trigger("compat.finding", "rule=" + rule + " target=" + targetName + " mods=" + string.Join(",", mods ?? new string[0])); } catch { }
        }

        static string JoinDisplayNames(string[] folders)
        {
            if (folders == null || folders.Length == 0) return "";
            string locale = CurrentLocale();
            List<string> names = new List<string>();
            foreach (string folder in folders)
            {
                string name = CompatModInventory.DisplayName(folder, locale);
                if (!string.IsNullOrEmpty(name) && !names.Contains(name)) names.Add(name);
            }
            return string.Join("、", names.ToArray());
        }

        static string ModLabel(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string upper = name.ToUpperInvariant();
            if (name.EndsWith("模组", StringComparison.Ordinal) || upper.EndsWith("MOD") || name.EndsWith("Mod", StringComparison.Ordinal)) return name;
            return name + "模组";
        }

        static void ScanEquipmentCompatibility(List<CompatFinding> findings)
        {
            try
            {
                var data = EquipmentTypeList.instance == null ? null : EquipmentTypeList.instance.GetAllData();
                if (data != null)
                {
                    foreach (var info in data)
                    {
                        if (info == null || !S1Preset.IncompatibleEquipmentScripts.Contains(info.script)) continue;
                        string folder = CompatModInventory.FolderForAssemblyName(info.modid);
                        if (string.IsNullOrEmpty(folder)) folder = string.IsNullOrEmpty(info.modid) ? "unknown" : info.modid;
                        AddFindingCore(findings, "equipment-script", "S1", "high", "Equipment:" + info.id,
                            new[] { folder }, null, "known rogue-incompatible equipment script " + info.script + "; filtered from preset/rewards");
                    }
                }
                var dummy = EquipmentTypeInfo.GetDummyInfo();
                if (dummy == null)
                    AddFindingCore(findings, "equipment-dummy", "S1", "high", "DummyWeapon",
                        new[] { "unknown" }, null, "dummy weapon definition missing; safe fallback active");
                else if (!S1Preset.HasUsableEquipmentScript(dummy))
                    AddFindingCore(findings, "equipment-dummy", "S1", "high", "DummyWeapon",
                        new[] { "unknown" }, null, "dummy weapon script unresolved: " + dummy.script + "; safe fallback active");
            }
            catch (Exception ex)
            {
                try { Harmony_Patch.LogWarning("[LobotomyRougeLike] COMPAT equipment scan failed " + ex.GetType().Name); } catch { }
            }
        }
        static void ScanCreatureGen(List<CompatFinding> findings)
        {
            try
            {
                Dictionary<string, List<string>> idToMods = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (CompatModInfo info in CompatModInventory.Enabled)
                {
                    if (info == null) continue;
                    List<string> files = new List<string>();
                    try
                    {
                        string directory = Path.Combine(Path.Combine(Path.Combine(CompatModInventory.BaseModsRoot, info.folder), "Creature"), "CreatureGen");
                        if (Directory.Exists(directory)) files.AddRange(Directory.GetFiles(directory, "*.xml", SearchOption.AllDirectories));
                        string rootFile = Path.Combine(Path.Combine(CompatModInventory.BaseModsRoot, info.folder), "CreatureGen.xml");
                        if (File.Exists(rootFile)) files.Add(rootFile);
                    }
                    catch { }
                    if (files.Count == 0) continue;
                    HashSet<string> distinct = new HashSet<string>(StringComparer.Ordinal);
                    HashSet<string> duplicate = new HashSet<string>(StringComparer.Ordinal);
                    foreach (string file in files)
                    {
                        foreach (string id in ReadCreatureGenIds(file))
                        {
                            if (!distinct.Add(id)) duplicate.Add(id);
                        }
                    }
                    foreach (string id in distinct)
                    {
                        List<string> list;
                        if (!idToMods.TryGetValue(id, out list)) { list = new List<string>(); idToMods[id] = list; }
                        if (!list.Contains(info.folder)) list.Add(info.folder);
                    }
                    if (duplicate.Count > 0)
                    {
                        string name = CompatModInventory.DisplayName(info.folder, CurrentLocale());
                        AddFindingCore(findings, "creaturegen-duplicate", "S1", "high", "CreatureGen",
                            new[] { info.folder }, ModLabel(name), "same mod contains duplicate CreatureGen IDs");
                    }
                }
                foreach (KeyValuePair<string, List<string>> pair in idToMods)
                {
                    if (pair.Value == null || pair.Value.Count < 2) continue;
                    for (int i = 0; i < pair.Value.Count; i++)
                    {
                        for (int j = i + 1; j < pair.Value.Count; j++)
                        {
                            string a = CompatModInventory.DisplayName(pair.Value[i], CurrentLocale());
                            string b = CompatModInventory.DisplayName(pair.Value[j], CurrentLocale());
                            string text = ModLabel(a) + "与" + ModLabel(b) + "存在冲突，请禁用或卸载其中的任意一个";
                            AddFindingCore(findings, "creaturegen-id", "S1", "high", "CreatureGen:" + pair.Key,
                                new[] { pair.Value[i], pair.Value[j] }, text, "same CreatureGen ID in two enabled mods");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                try { Harmony_Patch.LogWarning("[LobotomyRougeLike] COMPAT creaturegen scan failed " + ex.GetType().Name); } catch { }
            }
        }

        static IEnumerable<string> ReadCreatureGenIds(string path)
        {
            string text;
            try { text = File.ReadAllText(path); }
            catch { yield break; }
            text = System.Text.RegularExpressions.Regex.Replace(text, "<!--.*?-->", "", System.Text.RegularExpressions.RegexOptions.Singleline);
            foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(text, @"<add(?:\s[^>]*)?>\s*(\d+)\s*</add>"))
                yield return match.Groups[1].Value;
            foreach (System.Text.RegularExpressions.Match match in System.Text.RegularExpressions.Regex.Matches(text, @"<add\s+[^>]*id\s*=\s*""(\d+)"""))
                yield return match.Groups[1].Value;
        }

        static string TargetName(MethodBase target)
        {
            if (target == null) return "null";
            try { return (target.DeclaringType == null ? "?" : target.DeclaringType.Name) + "." + target.Name; }
            catch { return target.Name ?? "?"; }
        }
    }
}
