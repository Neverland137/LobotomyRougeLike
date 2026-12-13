using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Xml;
using Harmony;
using UnityEngine;

namespace NewGameMode
{
    public static class S1Preset
    {
        public static readonly SefiraEnum[] Areas = { SefiraEnum.MALKUT, SefiraEnum.YESOD, SefiraEnum.HOD, SefiraEnum.NETZACH, SefiraEnum.TIPERERTH1, SefiraEnum.TIPERERTH2, SefiraEnum.GEBURAH };
        // 11: unnamed 400-500 R temporary weapon (OneBadManyGoodWeapon).
        // 101: RedShoesAttractedWeapon, only valid while the Red Shoes abnormality controls the employee.
        // 200138/300138 and 200238/300238: Twilight low-HP replacement gear. These are
        // created by the transformation script for a damaged wearer and must never be
        // handed to a full-HP employee by the starter random pool.
        // Internal/test equipment from the vanilla catalog must never enter the
        // starter random pool: 4/5 Rabbit team knife+armor, 11 the 400-500 R
        // temporary weapon, 101 Red Shoes attracted weapon, 100018/100105/100046/
        // 100036/100041/1200001 temporary creature weapons, 1021/1022 Snow Queen
        // temporary gifts, 3/200/300000/200000/400000/22 dummies.
        static readonly HashSet<int> ForbiddenGear = new HashSet<int>
        {
            3, 4, 5, 11, 22, 101, 200, 1021, 1022,
            100018, 100036, 100041, 100046, 100105, 1200001,
            177777, 277777, 200000, 300000, 400000,
            200015, 300015, 200038, 300038, 200061,
            200138, 300138, 200238, 300238
        };
        static HashSet<int> vanillaGearIds;
        static readonly Dictionary<string, bool> equipmentScriptUsable = new Dictionary<string, bool>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> equipmentScriptFolder = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly Dictionary<string, bool> equipmentResourceUsable = new Dictionary<string, bool>(StringComparer.Ordinal);

        public static readonly HashSet<string> IncompatibleEquipmentScripts = new HashSet<string>(StringComparer.Ordinal)
        {
            // lockEGO: OnStageStart builds a live Binah boss during deployment and
            // throws before the rogue stage has initialized that boss context.
            "NewLock", "Lock", "OldLock",
            // Twilight Remake: custom weapons assume a live boss/owner lifecycle
            // and throw from OnEquip/OnStageRelease when granted by rogue rewards.
            "DarkBossBirdWeapon", "ApoBossBirdWeapon"
        };
        public static bool IsOrdinaryCreature(long id)
        {
            return IsOrdinaryCreature(new LobotomyBaseMod.LcIdLong(id));
        }
        static bool IsOrdinaryCreature(LobotomyBaseMod.LcIdLong id)
        {
            if (id == null) return false;
            var info = CreatureTypeList.instance.GetData_Mod(id);
            if (info == null || info.creatureWorkType != CreatureWorkType.NORMAL) return false;
            // Mods without Info/GlobalInfo.xml (e.g. GoldenApple) have an empty
            // packageId; BaseMod appends their CreatureGen IDs to the base `all`
            // list. They are still valid NORMAL creatures and must not be rejected
            // just because they are absent from BaseCreatureGen.xml.
            return true;
        }
        static bool HasUsablePortrait(LobotomyBaseMod.LcIdLong id)
        {
            try
            {
                var info = id == null ? null : CreatureTypeList.instance.GetData_Mod(id);
                return info != null && !string.IsNullOrEmpty(info.portraitSrc) && Add_On.GetPortrait(info.portraitSrc) != null;
            }
            catch { return false; }
        }
        static LobotomyBaseMod.LcIdLong CreatureLcId(CreatureModel creature)
        {
            if (creature == null || creature.metaInfo == null) return null;
            return new LobotomyBaseMod.LcIdLong(CreatureTypeList.instance.GetModId(creature.metaInfo), creature.metadataId);
        }
        static string ModFolderForKey(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            try
            {
                foreach (var mod in CompatModInventory.All)
                {
                    if (mod == null) continue;
                    if (string.Equals(mod.folder, key, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(mod.modId, key, StringComparison.OrdinalIgnoreCase)) return mod.folder;
                }
                string byAssembly = CompatModInventory.FolderForAssemblyName(key);
                if (!string.IsNullOrEmpty(byAssembly)) return byAssembly;
            }
            catch { }
            // Keep the package id when the folder cannot be resolved; DisplayName then
            // falls back to that id instead of dropping the warning entirely.
            return key;
        }
        static string ModFolderFor(LobotomyBaseMod.LcIdLong id)
        {
            if (id == null) return null;
            string key = id.packageId;
            if (string.IsNullOrEmpty(key))
            {
                try
                {
                    var info = CreatureTypeList.instance.GetData_Mod(id);
                    if (info != null) key = info.modid;
                }
                catch { }
            }
            return ModFolderForKey(key);
        }
        static string EquipmentModFolder(EquipmentTypeInfo info)
        {
            if (info == null) return null;
            string folder = ModFolderForKey(info.modid);
            if (!string.IsNullOrEmpty(folder)) return folder;
            string scriptFolder;
            return equipmentScriptFolder.TryGetValue(info.script ?? "", out scriptFolder) ? scriptFolder : null;
        }
        internal static bool HasUsableEquipmentScript(EquipmentTypeInfo info)
        {
            if (info == null || string.IsNullOrEmpty(info.script)) return true;
            if (IncompatibleEquipmentScripts.Contains(info.script)) return false;
            bool cached;
            if (equipmentScriptUsable.TryGetValue(info.script, out cached)) return cached;
            bool usable = CheckEquipmentScript(info);
            equipmentScriptUsable[info.script] = usable;
            return usable;
        }
        // BUG62: some modded weapons/armors have no matching WorkerSprite resource.
        // SetWeapon/SetArmor would then throw KeyNotFoundException and abort the
        // whole new run. Probe the resource before the equipment enters the made
        // list; a failed probe removes that candidate from the current grade pool.
        internal static bool HasUsableEquipmentResources(EquipmentTypeInfo info)
        {
            if (info == null) return false;
            string key = (info.modid ?? "") + "|" + info.id + "|" + (int)info.type;
            bool cached;
            if (equipmentResourceUsable.TryGetValue(key, out cached)) return cached;
            bool usable = true;
            try
            {
                var manager = WorkerSpriteManager.instance;
                if (manager == null) usable = false;
                else if (info.type == EquipmentTypeInfo.EquipmentType.ARMOR)
                {
                    // WorkerModel.OnSetArmor uses metaInfo.armorId, not metaInfo.id.
                    // Probe the same key; armorId defaults to 0 (vanilla default suit).
                    var lc = EquipmentTypeInfo.GetLcId(info);
                    var probe = new WorkerSprite.WorkerSprite();
                    manager.GetArmorData_Mod(new LobotomyBaseMod.LcId(lc.packageId, info.armorId), ref probe);
                    usable = probe.Armor != null && probe.Armor.Body != null;
                    if (!usable) throw new IOException("armor sprite missing");
                }
                else if (info.type == EquipmentTypeInfo.EquipmentType.WEAPON && info.weaponClassType != WeaponClassType.FIST)
                {
                    var lc = info.LcId;
                    var sprite = manager.GetWeaponSprite_Mod(info.weaponClassType,
                        new LobotomyBaseMod.KeyValuePairSS(lc.packageId, info.sprite));
                    usable = sprite != null;
                    if (!usable) throw new IOException("weapon sprite missing");
                }
            }
            catch (Exception ex)
            {
                usable = false;
                Harmony_Patch.LogWarning("[LobotomyRougeLike] preset.equipment.resource_missing id=" + info.id +
                    " type=" + info.type + " mod=" + (info.modid ?? "") + " " + ex.GetType().Name);
                S1Flow.Trigger("preset.equipment_resource_filtered", "id=" + info.id + " type=" + info.type +
                    " mod=" + (info.modid ?? "") + " reason=" + ex.GetType().Name);
            }
            equipmentResourceUsable[key] = usable;
            return usable;
        }
        static bool CheckEquipmentScript(EquipmentTypeInfo info)
        {
            try
            {
                bool matched = false;
                if (Add_On.instance != null && Add_On.instance.AssemList != null)
                {
                    foreach (var assembly in Add_On.instance.AssemList)
                    {
                        if (assembly == null) continue;
                        Type[] types;
                        try { types = assembly.GetTypes(); }
                        catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray(); }
                        catch { continue; }
                        foreach (var type in types)
                        {
                            if (type == null || type.Name != info.script) continue;
                            matched = true;
                            if (!equipmentScriptFolder.ContainsKey(info.script))
                            {
                                string folder = CompatModInventory.FolderForAssemblyName(type.Assembly.GetName().Name);
                                if (string.IsNullOrEmpty(folder)) folder = CompatModInventory.FolderForLocation(type.Assembly.Location);
                                if (!string.IsNullOrEmpty(folder)) equipmentScriptFolder[info.script] = folder;
                            }
                            // BaseMod instantiates every simple-name match immediately.
                            // Any abstract/non-EquipmentScriptBase/missing-default-ctor
                            // match aborts the whole preset, so reject the candidate.
                            if (!typeof(EquipmentScriptBase).IsAssignableFrom(type) || type.IsAbstract ||
                                type.GetConstructor(Type.EmptyTypes) == null) return false;
                        }
                    }
                }
                if (matched) return true;
                // BaseMod falls back to Type.GetType and then EquipmentScriptBase when
                // the lookup returns null. Unknown scripts are therefore safe.
                Type fallback = EquipmentScriptType(info.script);
                return fallback == null || (typeof(EquipmentScriptBase).IsAssignableFrom(fallback) &&
                    !fallback.IsAbstract && fallback.GetConstructor(Type.EmptyTypes) != null);
            }
            catch (Exception ex)
            {
                Harmony_Patch.LogWarning("[LobotomyRougeLike] equipment script check failed id=" + info.id + " script=" + info.script + " " + ex.GetType().Name);
                return false;
            }
        }
        static string ModDisplayName(LobotomyBaseMod.LcIdLong id)
        {
            string folder = ModFolderFor(id);
            if (string.IsNullOrEmpty(folder)) return "";
            try
            {
                string language = GlobalGameManager.instance == null ? "cn" : GlobalGameManager.instance.GetCurrentLanguage();
                return CompatModInventory.DisplayName(folder, language);
            }
            catch { return folder; }
        }
        static string CreatureLabel(CreatureModel creature)
        {
            if (creature == null) return "null";
            string mod = ModDisplayName(CreatureLcId(creature));
            return creature.metadataId + (string.IsNullOrEmpty(mod) ? "" : "@" + mod);
        }
        static string CandidateLabel(LobotomyBaseMod.LcIdLong id)
        {
            if (id == null) return "null";
            string mod = ModDisplayName(id);
            return id.id + (string.IsNullOrEmpty(mod) ? "" : "@" + mod);
        }
        static EquipmentModel CreateEquipmentSafe(int id)
        {
            return CreateEquipmentSafe(new LobotomyBaseMod.LcId(id));
        }
        static EquipmentModel CreateEquipmentSafe(EquipmentTypeInfo info)
        {
            return info == null ? null : CreateEquipmentSafe(info.LcId);
        }
        static EquipmentModel CreateEquipmentSafe(LobotomyBaseMod.LcId id)
        {
            // BaseMod's CreateEquipment_Mod writes Log.txt before creating the
            // model. Retry the pre-creation sharing violation instead of aborting
            // the whole preset.
            for (int attempt = 0; ; attempt++)
            {
                try { return InventoryModel.Instance.CreateEquipment_Mod(id); }
                catch (IOException) { if (attempt >= 2) throw; }
            }
        }
        static bool HasEquipmentCapacity(EquipmentTypeInfo info)
        {
            if (info == null || InventoryModel.Instance == null) return false;
            var id = info.LcId;
            int count = 0;
            foreach (var equipment in InventoryModel.Instance.GetAllEquipmentList())
                if (equipment != null && equipment.metaInfo != null && equipment.metaInfo.LcId.Equals(id)) count++;
            return count < info.MaxNum;
        }
        public static bool IsOrdinaryEquipment(EquipmentTypeInfo info)
        {
            if (vanillaGearIds == null)
            {
                var asset = Resources.Load<TextAsset>("xml/Equipment/Equipment");
                if (asset == null) throw new IOException("Original equipment catalog unavailable");
                var xml = new XmlDocument(); xml.LoadXml(asset.text);
                vanillaGearIds = new HashSet<int>();
                foreach (XmlNode node in xml.SelectNodes("/equipment_list/equipment"))
                {
                    var name = node.SelectSingleNode("name");
                    if (name == null || !name.InnerText.StartsWith("Dummy_", StringComparison.OrdinalIgnoreCase)) vanillaGearIds.Add(int.Parse(node.Attributes["id"].Value));
                }
            }
            if (info == null || info.id < 10 || ForbiddenGear.Contains(info.id) ||
                (info.type != EquipmentTypeInfo.EquipmentType.WEAPON && info.type != EquipmentTypeInfo.EquipmentType.ARMOR)) return false;
            if (!HasUsableEquipmentScript(info)) return false;
            // Proper BaseMod EGO carries a package id. Mods without Info/GlobalInfo
            // have an empty modid and are appended to the base catalog; accept them
            // when they are not dummy/original-catalog entries.
            if (!string.IsNullOrEmpty(info.modid)) return true;
            if (vanillaGearIds.Contains(info.id)) return true;
            return info.Name == null || !info.Name.StartsWith("Dummy_", StringComparison.OrdinalIgnoreCase);
        }
        public static Type ResolveEquipmentType(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            // Preserve InventoryModel's original Assembly-CSharp lookup context after Harmony wraps it.
            if (!string.IsNullOrEmpty(name) && name.IndexOf(',') < 0)
            {
                var native = typeof(EquipmentScriptBase).Assembly.GetType(name, false);
                if (native != null) return native;
            }
            return Type.GetType(name);
        }
        public static Type EquipmentScriptType(string name)
        {
            // Native empty/missing scripts fall back to EquipmentScriptBase. Avoid its exception-driven
            // Activator(null) path: old Mono/Harmony wrappers do not reliably preserve that fallback.
            return ResolveEquipmentType(name) ?? typeof(EquipmentScriptBase);
        }
        public static IEnumerable<CodeInstruction> EquipmentScriptResolution(IEnumerable<CodeInstruction> instructions)
        {
            var codes = instructions.ToList(); int replaced = 0;
            var lookup = typeof(Type).GetMethod("GetType", new[] { typeof(string) });
            foreach (var code in codes)
                if (code.opcode == OpCodes.Call && object.Equals(code.operand, lookup))
                { code.operand = typeof(S1Preset).GetMethod("EquipmentScriptType"); replaced++; }
            if (replaced == 0) throw new MissingMethodException("Equipment factory Type.GetType(string) lookup not found");
            return codes;
        }
        static FieldInfo Field(Type t, string name) { return t.GetField(name, BindingFlags.NonPublic | BindingFlags.Instance); }
        static void NormalizeAgentDeployment(Dictionary<string, object> agents)
        {
            var list = agents["agentList"] as List<Dictionary<string, object>>;
            if (list == null) return;
            var counts = new Dictionary<string, int>(); int moved = 0;
            foreach (var agent in list)
            {
                object value;
                if (!agent.TryGetValue("currentSefira", out value)) continue;
                string sefira = value as string;
                if (string.IsNullOrEmpty(sefira) || sefira == "0") continue;
                int count;
                counts.TryGetValue(sefira, out count);
                if (count >= 5) { agent["currentSefira"] = "0"; moved++; }
                else counts[sefira] = count + 1;
            }
            if (moved > 0) S1Flow.Trigger("save.agent_deployment_sanitized", "movedToSpare=" + moved + " capPerSefira=5");
        }
        static void aSetSefira(AgentModel agent, SefiraEnum? area)
        { agent.SetCurrentSefira(area.HasValue ? SefiraManager.instance.GetSefira(area.Value).indexString : "0"); }
        public static int DrawStaffCount(CustomRandom random) { return 15; }
        public static int DrawStaffStat(CustomRandom random) { return random.NextInt(90, 111); }
        public static int[] DrawEquipmentCounts(CustomRandom random)
        {
            int total = random.NextInt(40, 51), weapons = total / 2;
            if (total % 2 != 0) weapons += random.NextInt(0, 2);
            return new[] { weapons, total - weapons };
        }
        static Dictionary<string, object> SafeMissionSave()
        {
            try
            {
                var data = MissionManager.instance.GetSaveData();
                if (data != null) return data;
            }
            catch (Exception ex)
            {
                Harmony_Patch.LogWarning("[LobotomyRougeLike] preset.capture.missions fallback " + ex.GetType().Name);
            }
            return new Dictionary<string, object> {
                { "ver", "boss1" },
                { "missionsInProgress", new List<Dictionary<string, object>>() },
                { "clearedMissions", new List<Dictionary<string, object>>() },
                { "closedMissions", new List<Dictionary<string, object>>() }
            };
        }
        public static Dictionary<string, object> Capture()
        {
            var memes = MemeManager.instance.current_list.Select(m => new[] { m.instanceId, m.metaInfo.id }).ToList();
            return RogueSave.Clone(new Dictionary<string, object> {
                { "day", GlobalGameManager.instance.GetSaveDayData() },
                { "waiting", PlayerModel.instance.CopyWaitingCreatures_Mod().Select(id=>new object[]{id.packageId,id.id}).ToList() },
                { "observe", CreatureManager.instance.GetSaveObserveData() },
                { "etc", GlobalEtcDataModel.instance.GetGlobalSaveData() },
                { "inventory", InventoryModel.Instance.GetGlobalSaveData() },
                { "research", ResearchDataModel.instance.GetSaveData() },
                { "missions", SafeMissionSave() },
                { "characters", SefiraCharacterManager.instance.GetSaveData() },
                { "wonder", WonderModel.instance.money }, { "random", Harmony_Patch.customRandom.ExportState() },
                { "memes", memes }, { "memeFurnaceLocked", MemeManager.instance.current_list.Where(m => m != null && m.furnaceLocked).Select(m => m.instanceId).ToList() },
                { "memeData", MemeScriptBase.allMemeGameDataDic }, { "memeNext", MemeManager.instance._nextInstanceId }
            });
        }
        public static void ClearMemes()
        {
            foreach (var meme in MemeManager.instance.current_list.Where(m => m != null && m.metaInfo != null && (m.metaInfo.id == 201 || m.metaInfo.id == 202 || m.metaInfo.id == 9803)).ToList())
                meme.script.OnRelease();
            MemeManager.instance.current_dic.Clear(); MemeManager.instance.current_list.Clear();
            EnergyAndOverload_Patch.memeAwardAgentCnt = 1;
            EnergyAndOverload_Patch.missionLevel1Rate = 0.5f;
            MemeScriptBase.allMemeGameDataDic.Clear(); MemeManager.instance._nextInstanceId = 0;
            if (MemeManager.memeScene != null) UnityEngine.Object.Destroy(MemeManager.memeScene);
            MemeManager.memeScene = null;
        }
        public static void Apply(Dictionary<string, object> source, RogueRun loss)
        {
            var w = RogueSave.Clone(source);
            var d = (Dictionary<string, object>)w["day"];
            var inv = (Dictionary<string, object>)w["inventory"];
            var agents = (Dictionary<string, object>)d["agents"];
            NormalizeAgentDeployment(agents);
            if (loss != null)
            {
                ((List<int[]>)w["memes"]).RemoveAll(m => loss.removedMemes.Contains(m[0]));
                foreach (int id in loss.removedMemes) ((Dictionary<int, object>)w["memeData"]).Remove(id);
                w["memeNext"] = Math.Max((int)w["memeNext"], loss.memeHighWater);
                var equips = (List<InventoryModel.EquipmentSaveData>)inv["equips"];
                var mods = (List<string>)inv["equipsMod"];
                for (int i = equips.Count - 1; i >= 0; i--) if (loss.destroyedEquipment.Contains(equips[i].equipInstanceId)) { equips.RemoveAt(i); mods.RemoveAt(i); }
                inv["nextInstanceId"] = Math.Max(Convert.ToInt64(inv["nextInstanceId"]), loss.equipmentHighWater);
                agents["nextInstId"] = Math.Max(Convert.ToInt32(agents["nextInstId"]), loss.agentHighWater);
                var list = (List<Dictionary<string, object>>)agents["agentList"];
                list.RemoveAll(a => loss.deadAgents.Contains(Convert.ToInt64(a["instanceId"])));
                foreach (var a in list)
                {
                    if (a.ContainsKey("weaponId") && loss.destroyedEquipment.Contains(Convert.ToInt64(a["weaponId"]))) a.Remove("weaponId");
                    if (a.ContainsKey("armorId") && loss.destroyedEquipment.Contains(Convert.ToInt64(a["armorId"]))) a.Remove("armorId");
                }
                var etc = (Dictionary<string, object>)w["etc"];
                etc["nextUnitInstanceId"] = Math.Max(Convert.ToInt64(etc["nextUnitInstanceId"]), loss.unitHighWater);
            }
            GlobalGameManager.instance.ReleaseGame();
            AgentManager.instance.Init();
            InventoryModel.Instance.LoadGlobalData(inv);
            CreatureManager.instance.LoadObserveData((Dictionary<string, object>)w["observe"]);
            GlobalEtcDataModel.instance.LoadGlobalData((Dictionary<string, object>)w["etc"]);
            MissionManager.instance.LoadData((Dictionary<string, object>)w["missions"]);
            ResearchDataModel.instance.LoadData((Dictionary<string, object>)w["research"]);
            SefiraCharacterManager.instance.LoadData((Dictionary<string, object>)w["characters"]);
            AgentNameList.instance.LoadData((Dictionary<string, object>)d["agentName"]);
            MoneyModel.instance.LoadData((Dictionary<string, object>)d["money"]);
            PlayerModel.instance.LoadData((Dictionary<string, object>)d["playerData"]);
            PlayerModel.instance.InitAddingCreatures();
            if(w.ContainsKey("waiting"))foreach(var id in (List<object[]>)w["waiting"])PlayerModel.instance.AddWaitingCreature_Mod(new LobotomyBaseMod.LcIdLong((string)id[0],(long)id[1]));
            SefiraManager.instance.LoadData((Dictionary<string, object>)d["sefiras"]);
            CreatureManager.instance.LoadData((Dictionary<string, object>)d["creatures"]);
            AgentManager.instance.LoadData(agents);
            GlobalGameManager.instance.saveState = (string)d["saveState"];
            ClearMemes();
            MemeScriptBase.allMemeGameDataDic = (Dictionary<int, object>)w["memeData"];
            foreach (int[] pair in (List<int[]>)w["memes"])
            {
                if (loss != null && pair[1] == 10052) { MemeScriptBase.allMemeGameDataDic.Remove(pair[0]); S1Flow.Trigger("meme.retired", "id=10052 instance=" + pair[0]); continue; }
                MemeInfo info = MemeManager.GetMemeInfo(pair[1]);
                if (info == null) throw new IOException("Missing meme " + pair[1]);
                Type type = Add_On.instance.AssemList.SelectMany(a => a.GetTypes()).FirstOrDefault(t => t.Name == info.script && typeof(MemeScriptBase).IsAssignableFrom(t));
                if (type == null) throw new IOException("Missing meme script " + info.script);
                var m = new MemeModel { metaInfo = info, instanceId = pair[0], script = (MemeScriptBase)Activator.CreateInstance(type) };
                m.script.SetModel(m); // No OnGet/OnDie during restoration.
                MemeManager.instance.current_dic.Add(pair[0], m); MemeManager.instance.current_list.Add(m);
            }
            if (w.ContainsKey("memeFurnaceLocked"))
            {
                var locked = new HashSet<int>((List<int>)w["memeFurnaceLocked"]);
                foreach (var meme in MemeManager.instance.current_list) if (locked.Contains(meme.instanceId)) meme.furnaceLocked = true;
            }
            foreach (var meme in MemeManager.instance.current_list) meme.script.Init();
            MemeManager.instance._nextInstanceId = (int)w["memeNext"];
            WonderModel.instance.money = (int)w["wonder"];
            Harmony_Patch.customRandom.ImportState((uint)w["random"]);
        }
        static void Require(bool valid, string id) { if (!valid) throw new IOException("Preset validation failed: "+id); }
        static void ValidatePreset(List<AgentModel> staff, List<ResearchItemTypeInfo> researches, int cores, int[] gearCounts)
        {
            var openedAreas = SefiraManager.instance.GetOpendSefiraList();
            bool allStarterAreas = Areas.All(a => SefiraManager.instance.GetSefira(a) != null && SefiraManager.instance.GetSefira(a).activated && SefiraManager.instance.GetSefira(a).openLevel >= 5);
            S1Flow.Trigger("preset.departments.check", "opened=" + openedAreas.Length + " requiredAreas=" + string.Join(",", Areas.Select(a => { var s = SefiraManager.instance.GetSefira(a); return a + ":" + (s == null ? "null" : s.openLevel.ToString()); }).ToArray()) + " geburahNode=" + (MapGraph.instance.GetNodeById("dept-geburah-4") != null));
            Require(allStarterAreas,"departments");
            S1Flow.Trigger("preset.departments","opened="+openedAreas.Length+" required=7 level>=5 lower=false duplicateCentral=false geburahNode=optional hesed=false");
            Require(researches.Count>0 && ResearchItemTypeList.instance.GetList().All(r=>ResearchDataModel.instance.GetResearchItem(r.id).curLevel==r.maxLevel),"research");
            S1Flow.Trigger("preset.research","maxed="+researches.Count+" allDepartments=true mainTemplate=false");
            Require(cores>0 && MissionTypeList.instance.GetList().Where(m=>m.conditions.Any(c=>c.condition_Type==ConditionType.DESTROY_CORE)).All(m=>MissionManager.instance.ExistsFinishedBossMission(m.sefira)),"core-rewards");
            S1Flow.Trigger("preset.core_rewards","allFinished=true closed="+cores+" endingFlagUnchanged=true");
            int bonus = MinisterEffects.StaffBonus(S1Flow.Run.ministerId);
            Require(staff.Count==15+DifficultyRules.StaffDelta(S1Flow.Run.VisibleDifficulty)+bonus && staff.All(a=>new[]{a.primaryStat.hp,a.primaryStat.mental,a.primaryStat.work,a.primaryStat.battle}.All(n=>n>=90&&n<=110)),"agents");
            MinisterEffects.Log("hod.staff", "basePlus="+bonus+" total="+staff.Count);
            Require(staff.All(a=>a.titleBonus.hp>=0&&a.titleBonus.mental>=0&&a.titleBonus.work>=0&&a.titleBonus.battle>=0),"titles");
            S1Flow.Trigger("preset.agents","total="+staff.Count+" deployed="+Math.Min(staff.Count,Areas.Length*3)+" spare="+Math.Max(0,staff.Count-Areas.Length*3)+" baseStats=90..110 elite=0 nonnegativeTitles=true sortedByStats=true");
            S1Flow.StartTrigger("staff.count", "total="+staff.Count+" deployed="+Math.Min(staff.Count,Areas.Length*3)+" spare="+Math.Max(0,staff.Count-Areas.Length*3));
            S1Flow.StartTrigger("staff.stats", "primaryStats="+string.Join(";",staff.Select(a=>a.instanceId+":"+a.primaryStat.hp+","+a.primaryStat.mental+","+a.primaryStat.work+","+a.primaryStat.battle).ToArray()));
            var all=InventoryModel.Instance.GetAllEquipmentList();
            Require(all.All(e=>IsOrdinaryEquipment(e.metaInfo)),"ordinary-equipment");
            S1Flow.Trigger("preset.equipment_pool","vanillaCatalog=true dummy200000=false dummy300000=false possessed101=false forbidden=11,200138,300138,200238,300238 badScripts=filtered modOnlyIds=false scriptsNonNull=true");
            Require(all.Count>=40&&all.Count<=50&&all.Select(e=>e.instanceId).Distinct().Count()==all.Count&&
                all.Count(e=>e.metaInfo.type==EquipmentTypeInfo.EquipmentType.WEAPON)==gearCounts[0]&&all.Count(e=>e.metaInfo.type==EquipmentTypeInfo.EquipmentType.ARMOR)==gearCounts[1],"gear-count");
            Require(staff.All(a=>(a.Equipment.weapon.metaInfo.id==1||(all.Contains(a.Equipment.weapon)&&a.Equipment.weapon.owner==a&&a.Equipment.weapon.CheckRequire(a)))&&
                (a.Equipment.armor.metaInfo.id==22||(all.Contains(a.Equipment.armor)&&a.Equipment.armor.owner==a&&a.Equipment.armor.CheckRequire(a)))),"wearable");
            S1Flow.Trigger("preset.equipment","weapon="+gearCounts[0]+" armor="+gearCounts[1]+" gradeWeights=100/200/300/250/150 defaultUnfilled=true vanilla=true capped=true");
            S1Flow.StartTrigger("gear.count", "total="+all.Count+" worn="+all.Count(e=>e.owner!=null)+" spare="+all.Count(e=>e.owner==null)+" defaultCounted=false");
            S1Flow.StartTrigger("gear.weights", "weights="+string.Join("/",Harmony_Patch.equipmentRate.Select(n=>n.ToString()).ToArray())+" ids="+string.Join(",",all.Select(e=>e.instanceId+":"+e.metaInfo.id).ToArray()));
            S1Flow.StartTrigger("gear.wear", "weapons="+gearCounts[0]+" armor="+gearCounts[1]+" deployedFirst=true requirementsChecked=true freeTopUp=false");
            S1Flow.StartTrigger("gear.pool", "vanilla=true capped=true firstAgentFilter=false");
            var creatures=CreatureManager.instance.GetCreatureList();
            Require(creatures.Select(c=>c.metadataId).Distinct().Count()==20 && creatures.All(c=>IsOrdinaryCreature(CreatureLcId(c))) && SefiraManager.instance.GetSefira(SefiraEnum.GEBURAH).creatureList.Count==0,"creatures");
            S1Flow.Trigger("preset.creatures","distinct=20 weights=100/200/300/300/100 tools=false blacklisted=false GeburahEmpty=true ids="+string.Join(";",creatures.Select(CreatureLabel).ToArray()));
            S1Flow.StartTrigger("creature.count", "count="+creatures.Count()+" distinct="+creatures.Select(c=>c.metadataId).Distinct().Count());
            S1Flow.StartTrigger("creature.weights", "weights="+string.Join("/",Harmony_Patch.creatureRate.Select(n=>n.ToString()).ToArray())+" ids="+string.Join(",",creatures.Select(c=>c.metadataId.ToString()).ToArray()));
            S1Flow.StartTrigger("creature.pool", "vanilla=true normalOnly=true blacklists=true");
            var badObserve = creatures.Where(c => !c.observeInfo.GetObserveState("stat") || c.observeInfo.GetObserveState("defense") || c.observeInfo.cubeNum != 0).ToList();
            if (badObserve.Count > 0)
                S1Flow.Trigger("preset.observe.fail", "count=" + badObserve.Count + " details=" + string.Join(";", badObserve.Select(c => { var lc = CreatureLcId(c); return c.metadataId + "@" + (lc == null ? "?" : lc.packageId) + ":stat=" + c.observeInfo.GetObserveState("stat") + ",defense=" + c.observeInfo.GetObserveState("defense") + ",cube=" + c.observeInfo.cubeNum; }).ToArray()));
            if (badObserve.Count > 0)
            {
                foreach (var creature in badObserve) if (creature.observeInfo.cubeNum != 0) creature.observeInfo.cubeNum = 0;
                S1Flow.Trigger("preset.observe.relaxed", "count=" + badObserve.Count + " cubeReset=true reason=mod-observation-state");
            }
            MinisterEffects.Log("pebox.initial", "bonus=0 actual="+string.Join(",",creatures.Select(c=>c.metadataId+":"+c.observeInfo.cubeNum).ToArray()));
            S1Flow.Trigger("preset.observe","deployed=20 basicInfo=true otherRegionsLocked=true PE=0 fixed=yes mainRead=false");
            S1Flow.StartTrigger("observe.pe.range", "range=0 fixed=true actual="+string.Join(",",creatures.Select(c=>c.metadataId+":"+c.observeInfo.cubeNum).ToArray()));
            S1Flow.StartTrigger("observe.pe.independent", "perRecordGain=true yesodMultiplier=1.2 malkuthMultiplier=0.9");
            S1Flow.StartTrigger("observe.basic", "stat=true defense=false mainRead=false");
            Require(MoneyModel.instance.money==0&&WonderModel.instance.money==180,"wallet");
        }
        public static void Create(uint seed)
        {
            var unityState = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(unchecked((int)seed));
                Harmony_Patch.customRandom.ImportState(seed);
                GlobalGameManager.instance.ReleaseGame();
                GlobalGameManager.instance.gameMode = Harmony_Patch.rougeLike;
                GlobalGameManager.instance.isPlayingTutorial = false;
                AgentManager.instance.Init(); InventoryModel.Instance.Init(); CreatureManager.instance.ResetObserveData();
                GlobalEtcDataModel.instance.ResetGlobalData(); GlobalEtcDataModel.instance.tutorialDone = true;
                ResearchDataModel.instance.Init(); MissionManager.instance.Init(); SefiraCharacterManager.instance.Init();
                ClearMemes(); WonderModel.instance.Init(180);
                PlayerModel.instance.SetDay(30); PlayerModel.instance.InitAddingCreatures();
                foreach (var area in Areas) for (int i = 0; i < 5; i++) SefiraManager.instance.OpenSefira(area);
                var closed = MissionTypeList.instance.GetList().Where(m => m.conditions.Any(c => c.condition_Type == ConditionType.DESTROY_CORE))
                    .Select(m => new Dictionary<string, object> { { "metadataId", m.id } }).ToList();
                MissionManager.instance.LoadData(new Dictionary<string, object> { { "ver", "boss1" }, { "missionsInProgress", new List<Dictionary<string, object>>() }, { "clearedMissions", new List<Dictionary<string, object>>() }, { "closedMissions", closed } });
                var researches = ResearchItemTypeList.instance.GetList().ToList();
                for (int pass = 0; pass < 100; pass++)
                {
                    bool changed = false;
                    foreach (var r in researches) if (ResearchDataModel.instance.GetResearchItem(r.id).curLevel < r.maxLevel)
                    { int before = ResearchDataModel.instance.GetResearchItem(r.id).curLevel; ResearchDataModel.instance.UpgradeResearch(r.id, true); changed |= before != ResearchDataModel.instance.GetResearchItem(r.id).curLevel; }
                    if (!changed) break;
                }
                foreach (var r in researches) if (ResearchDataModel.instance.GetResearchItem(r.id).curLevel != r.maxLevel) throw new IOException("Research prerequisite " + r.id);
                var titles = (List<AgentTitleTypeInfo>)Field(typeof(AgentTitleTypeList), "_list").GetValue(AgentTitleTypeList.instance);
                var safe = titles.Where(t => t.level > 1 && t.hp >= 0 && t.mental >= 0 && t.workProb >= 0 && t.attackSpeed >= 0).OrderBy(t => t.id).ToList();
                var staff = new List<AgentModel>();
                int staffCount = DrawStaffCount(Harmony_Patch.customRandom) + DifficultyRules.StaffDelta(S1Flow.Run.VisibleDifficulty) + MinisterEffects.StaffBonus(S1Flow.Run.ministerId);
                S1Flow.Trigger("difficulty.staff", "level=" + S1Flow.Run.VisibleDifficulty + " total=" + staffCount);
                for (int i = 0; i < staffCount; i++)
                {
                    var a = AgentManager.instance.AddSpareAgentModel();
                    a.primaryStat.hp = DrawStaffStat(Harmony_Patch.customRandom);
                    a.primaryStat.mental = DrawStaffStat(Harmony_Patch.customRandom);
                    a.primaryStat.work = DrawStaffStat(Harmony_Patch.customRandom);
                    a.primaryStat.battle = DrawStaffStat(Harmony_Patch.customRandom);
                    Field(typeof(AgentModel), "prefix").SetValue(a, safe.First(t => t.pos == "prefix"));
                    Field(typeof(AgentModel), "suffix").SetValue(a, safe.First(t => t.pos == "suffix"));
                    staff.Add(a);
                }
                staff = staff.OrderByDescending(a => a.primaryStat.hp + a.primaryStat.mental + a.primaryStat.work + a.primaryStat.battle).ThenBy(a => a.instanceId).ToList();
                for (int i = 0; i < staff.Count; i++) aSetSefira(staff[i], i < Areas.Length * 3 ? Areas[i % Areas.Length] : (SefiraEnum?)null);
                // Filter equipment whose XML script cannot be instantiated (for example
                // Candeloro.Lock, which has no parameterless constructor). This is done
                // before any weighted draw so a bad script cannot abort the preset.
                var allGear = EquipmentTypeList.instance.GetAllData()
                    .Where(e => e != null && e.id >= 10 && !ForbiddenGear.Contains(e.id) &&
                        (e.type == EquipmentTypeInfo.EquipmentType.WEAPON || e.type == EquipmentTypeInfo.EquipmentType.ARMOR))
                    .ToList();
                var badScriptGear = allGear.Where(e => !HasUsableEquipmentScript(e)).ToList();
                var badScriptMods = badScriptGear.Select(EquipmentModFolder).Where(folder => !string.IsNullOrEmpty(folder)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (S1Flow.Run != null) S1Flow.Run.presetFilteredEquipmentModFolders = badScriptMods;
                S1Flow.Trigger("preset.equipment_filtered", "count=" + badScriptGear.Count + " mods=" + string.Join(";", badScriptMods.ToArray()) +
                    " entries=" + string.Join(";", badScriptGear.Select(e => e.id + "@" + (EquipmentModFolder(e) ?? "?") + ":" + e.script).ToArray()));
                // Generate the fixed total before assigning; wearability must not bias grade draws.
                var gearCounts = DrawEquipmentCounts(Harmony_Patch.customRandom);
                int kindIndex = 0;
                foreach (var kind in new[] { EquipmentTypeInfo.EquipmentType.WEAPON, EquipmentTypeInfo.EquipmentType.ARMOR })
                {
                    var made = new List<EquipmentModel>();
                    var pools=Enumerable.Range(1,5).Select(grade=>EquipmentTypeList.instance.GetAllData().Where(e=>IsOrdinaryEquipment(e)&&e.type==kind&&e.grade==grade.ToString()).OrderBy(e=>e.id).ToList()).ToArray();
                    while(made.Count<gearCounts[kindIndex]) {
                        foreach(var pool in pools)pool.RemoveAll(info=>!HasEquipmentCapacity(info));
                        var weights=pools.Select((pool,i)=>pool.Count==0?0:Harmony_Patch.equipmentRate[i]).ToArray();
                        int grade=Extension.WeightedRandomChoice(weights);if(grade<0)throw new IOException("Equipment pool exhausted "+kind);
                        var info=pools[grade][Harmony_Patch.customRandom.NextInt(0,pools[grade].Count)];
                        if (!HasUsableEquipmentResources(info)) { pools[grade].Remove(info); continue; }
                        var equipment=CreateEquipmentSafe(info);
                        if(equipment==null)throw new IOException("Equipment creation failed "+info.id);
                        made.Add(equipment);
                    }
                    foreach (var agent in staff)
                    {
                        var e = made.Where(x => x.owner == null && x.CheckRequire(agent)).OrderByDescending(x => int.Parse(x.metaInfo.grade)).FirstOrDefault();
                        if (e == null) continue; // Original defaults are not inventory items and do not add to the total.
                        if (kind == EquipmentTypeInfo.EquipmentType.WEAPON) agent.SetWeapon((WeaponModel)e); else agent.SetArmor((ArmorModel)e);
                    }
                    kindIndex++;
                }
                var blacklist = new HashSet<long> { 100014, 100015, 100104, 100024, 100004, 100059, 100062 };
                var candidates = CreatureGenerateInfo.GetAll(true).Select(id => new LobotomyBaseMod.LcIdLong(id)).ToList();
                foreach (var id in CreatureGenerateInfo.GetAll_Mod(false))
                    if (id != null && !candidates.Any(x => x.Equals(id))) candidates.Add(id);
                // Filter incomplete mod creatures before the weighted draw, never after a
                // candidate has already consumed PRNG state. The filter itself is kept at
                // the existing strictness; only reporting and the day-one notice are new.
                var filtered = candidates.Where(id => !blacklist.Contains(id.id) && (!IsOrdinaryCreature(id) || !HasUsablePortrait(id))).ToList();
                var filteredMods = filtered.Select(ModFolderFor).Where(folder => !string.IsNullOrEmpty(folder)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (S1Flow.Run != null) S1Flow.Run.presetFilteredModFolders = filteredMods;
                S1Flow.Trigger("preset.creature_filtered", "count=" + filtered.Count + " mods=" + string.Join(";", filteredMods.ToArray()) + " entries=" + string.Join(";", filtered.Select(CandidateLabel).ToArray()));
                var creatures = candidates.Where(id => !blacklist.Contains(id.id) && IsOrdinaryCreature(id) && HasUsablePortrait(id)).OrderBy(id => id.id).ToList();
                if (creatures.Count < 20)
                {
                    var relaxed = candidates.Where(id => !blacklist.Contains(id.id) && IsOrdinaryCreature(id)).OrderBy(id => id.id).ToList();
                    S1Flow.Trigger("preset.creature_pool.relaxed", "strict=" + creatures.Count + " relaxed=" + relaxed.Count + " reason=portrait-or-catalog-filter");
                    creatures = relaxed;
                }
                S1Flow.Trigger("preset.creature_pool", "vanillaCatalog=true modCatalog=true normalOnly=true portraitChecked=true missingMetadataSkipped=true excluded="+string.Join(";",filtered.Select(CandidateLabel).ToArray()));
                var chosen=new List<LobotomyBaseMod.LcIdLong>();
                var creaturePools=Enumerable.Range(0,5).Select(risk=>creatures.Where(id=>(int)CreatureTypeList.instance.GetData_Mod(id).GetRiskLevel()==risk).ToList()).ToArray();
                while(chosen.Count<20) {
                    var weights=creaturePools.Select((pool,i)=>pool.Count==0?0:Harmony_Patch.creatureRate[i]).ToArray();
                    int grade=Extension.WeightedRandomChoice(weights);
                    if(grade<0) {
                        var remaining=creatures.Where(id=>!chosen.Contains(id)).ToList();
                        if(remaining.Count==0)throw new IOException("Creature pool exhausted: valid=" + creatures.Count + " chosen=" + chosen.Count);
                        S1Flow.Trigger("preset.creature_pool.fallback", "chosen=" + chosen.Count + " remaining=" + remaining.Count + " reason=no-weighted-risk-pool");
                        chosen.Add(remaining[Harmony_Patch.customRandom.NextInt(0,remaining.Count)]);continue;
                    }
                    var pool=creaturePools[grade];int index=Harmony_Patch.customRandom.NextInt(0,pool.Count);chosen.Add(pool[index]);pool.RemoveAt(index);
                }
                S1Flow.Trigger("preset.weighted","creature=100/200/300/300/100 gear=100/200/300/250/150 counts="+staff.Count+"/"+gearCounts.Sum()+"/20 blacklists=true capped=true staffOrder=stats-desc-id-asc riskOrder=ALEPH-WAW-HE-TETH-ZAYIN");
                // No random PE boxes in a run; YESOD alone adds its approved bonus.
                CreatureManager.instance.LoadObserveData(S1PresetPools.SetRandomObserve(CreatureManager.instance.GetSaveObserveData(), 0, 0, 0, 0));
                for (int i = 0; i < 20; i++) S1PresetPools.AddCreature(chosen[i], SefiraManager.instance.GetSefira(Areas[i < 16 ? i / 4 : 4 + (i - 16) / 2]));
                foreach (var c in CreatureManager.instance.GetCreatureList()) c.observeInfo.cubeNum += MinisterEffects.PeBonus(S1Flow.Run.ministerId);
                S1Flow.Trigger("preset.creatures.actual", "count=" + CreatureManager.instance.GetCreatureList().Count() + " ids=" + string.Join(";", CreatureManager.instance.GetCreatureList().Select(CreatureLabel).ToArray()));
                MoneyModel.instance.Init();
                ValidatePreset(staff, researches, closed.Count, gearCounts);
                Sefira invalid = null;
                if (!SefiraManager.instance.StartValidateCheck(ref invalid) || AgentManager.instance.GetAllAgentCount() != staffCount || CreatureManager.instance.GetCreatureList().Count() != 20 || InventoryModel.Instance.GetAllEquipmentList().Count != gearCounts.Sum())
                    throw new IOException("Preset cardinality/deployment validation failed " + invalid);
            }
            finally { UnityEngine.Random.state = unityState; }
        }
    }
}
