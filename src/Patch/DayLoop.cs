using DG.Tweening.Plugins.Core.PathCore;
using Harmony;
using HPHelper;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using static CreatureMaxObserve;
using static NewGameMode.EnergyAndOverload_Patch.RGRandomEventManager;

namespace NewGameMode
{

    // Ordinary daily loop. Saved state lives in RogueRun; Unity views are disposable.
    public static class DayLoop
    {
        static RogueRun Run { get { return S1Flow.Run; } }
        static DayLoopState State { get { return Run.daily; } }
        static CustomRandom Random { get { return Harmony_Patch.customRandom; } }
        static readonly HashSet<UseSkill> worked = new HashSet<UseSkill>();
        static readonly HashSet<CreatureModel> suppressed = new HashSet<CreatureModel>();
        static readonly HashSet<OrdealBase> rewardedOrdeals = new HashSet<OrdealBase>();
        static readonly List<AgentModel> pendingPanics = new List<AgentModel>();
        static OrdealBase emotionOrdeal;
        static GameObject rewardPanel;
        static Texture2D awardTexture;
        static Sprite awardSprite;
        static string rewardTask;
        public static bool MemeGrantInProgress { get; private set; }
        public static bool OrdealStarted { get { return State != null && State.ordealStarted; } }
        public static bool BypassCounterGuard { get; set; }
        public static RwbpType? ForcedFixerType { get; set; }
        public static bool Finite(float n) { return !float.IsNaN(n) && !float.IsInfinity(n); }
        public static bool AllowBinahBlueOverload(OverloadType type)
        {
            if (type != OverloadType.COLUMN) return false;
            try
            {
                var boss = SefiraBossManager.Instance.CurrentBossBase as BinahBossBase;
                return boss != null && boss.Script != null && boss.Script.Phase == BinahBoss.BinahPhase.P3;
            }
            catch { return false; }
        }
        public static void RemoveBinahRoutineOverloads(BinahBoss.BinahOverloadActivation activation)
        {
            if (activation == null) return;
            var field = typeof(BinahBoss.BinahOverloadActivation).GetField("overloads", BindingFlags.Instance | BindingFlags.NonPublic);
            var list = field == null ? null : field.GetValue(activation) as System.Collections.IList;
            if (list == null) return;
            int removed = 0;
            foreach (object item in list)
            {
                var overload = item as BinahBoss.BinahOverload;
                if (overload == null) continue;
                overload.OnDestroy();
                removed++;
            }
            list.Clear();
            var model = activation.binah == null ? null : activation.binah.model;
            if (model != null)
            {
                var blackFog = model.GetUnitBufByType(UnitBufType.BINAH_BLACKFOG);
                if (blackFog != null) model.RemoveUnitBuf(blackFog);
            }
            if (removed > 0) Log("binah.overload", "routineTypesRemoved=" + removed + " blueColumnOnly=true");
        }
        public static bool Active { get { return ModeSafety.IsRogue && S1Flow.SessionActive && Run != null && Run.attemptInProgress && !S1Flow.Restoring && S1Flow.TechnicalError == null && !State.ending; } }
        public static void Log(string id, string detail)
        { S1Flow.Trigger("s1r03." + id, "source=runtime day=" + (Run == null ? 0 : Run.runDay) + " " + detail); }
        static string Id(string kind) { return Run.runId + ":" + Run.runDay + ":" + kind + ":" + (++State.nextId); }
        static bool Held(int id) { return MemeManager.instance.current_list.Any(m => m.metaInfo.id == id); }
        public static int Pick(CustomRandom random, int[] weights)
        {
            if (weights == null || weights.Any(w => w < 0) || weights.Sum() <= 0) throw new ArgumentException("Invalid weights");
            int roll = random.NextInt(0, weights.Sum());
            for (int i = 0; i < weights.Length; i++) { if (roll < weights[i]) return i; roll -= weights[i]; }
            throw new InvalidOperationException("Unreachable weighted draw");
        }
        public static double MemeChoiceProbability(int[] weights, int count)
        {
            if (count <= 0 || weights.Length <= 4 || weights[4] <= 0) return 0d;
            int total = weights.Sum();
            if (total <= 0) return 0d;
            double probability = 0d;
            for (int i = 0; i < weights.Length; i++)
            {
                int weight = weights[i];
                if (weight <= 0) continue;
                weights[i] = 0;
                probability += (double)weight / total * (i == 4 ? 1d : MemeChoiceProbability(weights, count - 1));
                weights[i] = weight;
            }
            return Math.Min(1d, probability);
        }
        public static List<int> DrawChoices(CustomRandom random, int count, int taskLevel = 0)
        {
            var weights = (int[])EnergyAndOverload_Patch.missionAwardTypeRate.Clone();
            var choices = new List<int>();
            bool allIn = Held(505);
            bool spread = taskLevel == 2 && Held(10026);
            double baseline = allIn || spread ? MemeChoiceProbability(weights, count) : 0d;
            if (baseline <= 0d || baseline >= 1d)
            {
                for (int i = 0; i < count; i++) { int k = Pick(random, weights); choices.Add(k); weights[k] = 0; }
                return choices;
            }
            double desired = Math.Min(1d, (allIn ? .99d : baseline) + (spread ? .10d : 0d));
            bool wantMeme = desired >= 1d || random.NextFloat() < desired;
            bool decided = false;
            for (int i = 0; i < count; i++)
            {
                if (decided) { int k = Pick(random, weights); choices.Add(k); weights[k] = 0; continue; }
                double[] conditional = new double[weights.Length];
                double total = weights.Sum(), mass = 0d;
                for (int k = 0; k < weights.Length; k++)
                {
                    int weight = weights[k];
                    if (weight <= 0) continue;
                    weights[k] = 0;
                    double chance = k == 4 ? 1d : MemeChoiceProbability(weights, count - i - 1);
                    weights[k] = weight;
                    conditional[k] = weight / total * (wantMeme ? chance : 1d - chance);
                    mass += conditional[k];
                }
                if (mass <= 0d) throw new InvalidOperationException("Meme reward conditional distribution is empty");
                double draw = random.NextFloat() * mass;
                int selected = -1;
                for (int k = 0; k < conditional.Length; k++)
                    if (conditional[k] > 0d) { selected = k; draw -= conditional[k]; if (draw < 0d) break; }
                if (selected < 0) throw new InvalidOperationException("Meme reward conditional draw failed");
                choices.Add(selected); weights[selected] = 0;
                if (selected == 4) decided = true;
            }
            return choices;
        }
        public static EXTRAMission DrawTask(CustomRandom random, int forcedLevel = 0)
        {
            int level = forcedLevel == 0 ? (random.NextFloat() < EnergyAndOverload_Patch.missionLevel1Rate ? 1 : 2) : forcedLevel;
            if (level != 1 && level != 2) throw new ArgumentOutOfRangeException("forcedLevel");
            int kind = Pick(random, EnergyAndOverload_Patch.missionTypeRate), risk = 0, goal;
            string name = new[] { "E3", "E1", "E4", "E2" }[kind];
            if (kind == 0) goal = level == 1 ? 3 : random.NextInt(7, 9);
            else if (kind == 1) goal = level == 1 ? random.NextInt(30, 51) : random.NextInt(40, 81);
            else if (kind == 2) goal = level == 1 ? random.NextInt(4, 6) : random.NextInt(8, 11);
            else {
                risk = (level == 1 ? 3 : 4) + random.NextInt(0, 2);
                goal = level == 1 ? (risk == 3 ? random.NextInt(3, 5) : random.NextInt(1, 3)) : (risk == 4 ? random.NextInt(2, 4) : random.NextInt(1, 3));
            }
            bool timed = random.NextInt(0, 101) < 30;
            return new EXTRAMission { name = name, level = level, goal = goal, risk_level = risk, type = EXTRAMissionType.Start, timed = timed, remaining = timed ? (level == 1 ? 80 : 150) : 0 };
        }
        public static void BeginDay()
        {
            if (State.day == Run.runDay) return; // Restored day-start tasks/choices must not be regenerated.
            bool pity = State.pityDay == Run.runDay;
            Run.daily = new DayLoopState { day = Run.runDay };
            if (pity) { AddTask(1); Log("task.pity", "newDay=true count=1"); }
            Log("meme.grades", "10003=1 10004=2 10022=2 metadataOnly=true");
            GrantObservationWonder();
        }
        static void GrantObservationWonder()
        {
            try
            {
                if (CreatureManager.instance == null || WonderModel.instance == null) return;
                int total = 0, zayin = 0, teth = 0, he = 0, waw = 0, aleph = 0;
                foreach (var creature in CreatureManager.instance.GetCreatureList())
                {
                    if (creature == null || creature.observeInfo == null || creature.GetObservationLevel() < 4 || creature.metaInfo == null) continue;
                    int amount = creature.metaInfo.GetRiskLevel() == RiskLevel.HE ? 5 : creature.metaInfo.GetRiskLevel() == RiskLevel.WAW ? 15 : creature.metaInfo.GetRiskLevel() == RiskLevel.ALEPH ? 30 : 0;
                    if (creature.metaInfo.GetRiskLevel() == RiskLevel.ZAYIN) zayin++;
                    else if (creature.metaInfo.GetRiskLevel() == RiskLevel.TETH) teth++;
                    else if (creature.metaInfo.GetRiskLevel() == RiskLevel.HE) he++;
                    else if (creature.metaInfo.GetRiskLevel() == RiskLevel.WAW) waw++;
                    else if (creature.metaInfo.GetRiskLevel() == RiskLevel.ALEPH) aleph++;
                    total += amount;
                }
                if (total <= 0) return;
                WonderModel.instance.Add(total);
                EnergyAndOverload_Patch.AddRougeLikeConversation("根据完全观察的异想体等级和数量，我们获得了一些奇思支援。奇思+" + total);
                Log("observation.wonder", "level=4 zayin=" + zayin + " teth=" + teth + " he=" + he + " waw=" + waw + " aleph=" + aleph + " amount=" + total);
            }
            catch (Exception ex) { S1Flow.Fail(ex); }
        }
        static EXTRAMission AddTask(int level = 0)
        {
            uint before = Random.ExportState();
            var task = DrawTask(Random, level); task.id = Id("task"); State.tasks.Add(task);
            Log("task.draw", "id=" + task.id + " level=" + task.level + " kind=" + task.name);
            string kind = task.name == "E3" ? "work" : task.name == "E1" ? "energy" : task.name == "E4" ? "observe" : "suppress";
            Log("task." + kind + ".target", "id=" + task.id + " goal=" + task.goal + " risk=" + task.risk_level);
            Log("timer.limit", "id=" + task.id + " timed=" + task.timed + " remaining=" + task.remaining);
            Log("seed.order", "action=task before=" + before + " after=" + Random.ExportState());
            return task;
        }
        public static void NewTask(int forcedLevel = 0)
        { if (!Active) return; AddTask(forcedLevel); S1Flow.Save(); Rebuild(); }
        public static void ExplicitTask(MissionRequire require, int goal, int level, int risk)
        {
            if (!Active || level < 1 || level > 2 || goal < 1) return;
            // Legacy callers retain their explicit goals, but ordinary natural generation uses DrawTask.
            var task = new EXTRAMission { id = Id("task"), name = "E" + ((int)require + 1), goal = goal, level = level, risk_level = risk, type = EXTRAMissionType.Start };
            State.tasks.Add(task); S1Flow.Save(); Rebuild();
        }
        static readonly Type[][] ordeals = {
            new[] { typeof(MachineDawnOrdeal), typeof(CircusDawnOrdeal), typeof(BugDawnOrdeal), typeof(OutterGodDawnOrdeal) },
            new[] { typeof(MachineNoonOrdeal), typeof(CircusNoonOrdeal), typeof(OutterGodNoonOrdeal), typeof(AgentModel).Assembly.GetType("ScavengerNoonOrdeal", true) },
            new[] { typeof(BugDuskOrdeal), typeof(CircusDuskOrdeal), typeof(MachineDuskOrdeal) },
            new[] { typeof(CircusDuskOrdeal) },
            new[] { typeof(BugMidnightOrdeal), typeof(MachineMidnightOrdeal), typeof(OutterGodMidnightOrdeal) }
        };
        public static Type[] OrdealTypes(int day) { return day < 31 || day > 35 ? new Type[0] : (Type[])ordeals[day - 31].Clone(); }
        public static OrdealBase PickEmotionOrdeal() { return Random.NextInt(0, 2) == 0 ? (OrdealBase)new OutterGodMidnightOrdeal() : new FixerOrdeal(OrdealLevel.DUSK); }
        public static bool AcceptLevel(DayLoopState state, int displayed)
        { if (displayed < 2 || displayed > 10 || displayed <= state.processedLevel) return false; state.processedLevel = displayed; return true; }
        public static void Level(int displayed)
        {
            if (!Active || !AcceptLevel(State, displayed)) return;
            uint before = Random.ExportState();
            int day = 30 + Run.runDay;
            Log("level.entry", "display=" + displayed + " once=true");
            if (displayed >= 7)
            {
                float missing = Math.Max(0f, RogueRun.Goal(Run.runDay) - EnergyModel.instance.GetEnergy());
                int charge = (int)Math.Ceiling(missing);
                int wonderBefore = WonderModel.instance.money;
                if (charge > 0) WonderModel.instance.money = Math.Max(0, wonderBefore - charge);
                Log("overload.force_end", "level=7 missingEnergy=" + charge + " wonderBefore=" + wonderBefore + " wonderAfter=" + WonderModel.instance.money + " meltDown=false");
                S1Flow.ForceDayEndForOverload();
                return;
            }
            if (displayed == 4)
            {
                if (State.ordealStarted) { Log("ordeal.skip", "reason=dailyAlreadyStarted day=" + day); return; }
                State.ordealStarted = true;
                S1Flow.SaveDayLoopChanges();
            }
            if (SpecialRoute.TriggerOmen(displayed)) { Log("level.special", "kind=omen display=6 ordinaryEvent=false"); S1Flow.SaveDayLoopChanges(); return; }
            if (SpecialRoute.TryUrbanMidnight(displayed)) { Log("level.special", "kind=urban-midnight display=2 ordinaryEvent=false"); return; }
            if (displayed == 4) {
                if (day >= 31 && day <= 34) {
                    if (!EmotionRuntime.HasOrdeal(Run) && !EmotionRuntime.IsLeisure(Run)) { Log("ordeal.emotion.none", "day=" + day + " choice=" + Run.emotionChoice + " started=false"); S1Flow.SaveDayLoopChanges(); return; }
                    emotionOrdeal = PickEmotionOrdeal();
                    if (EmotionRuntime.IsLeisure(Run)) EmotionRuntime.SetLeisureOrdeal(emotionOrdeal);
                    bool started = OrdealManager.instance.ActivateOrdeal(emotionOrdeal, true);
                    Log("ordeal.emotion", "day=" + day + " choice=" + Run.emotionChoice + " type=" + emotionOrdeal.GetType().Name + " level=" + emotionOrdeal.level + " started=" + started + " ordinary=false" + (EmotionRuntime.IsLeisure(Run) ? " leisureHalfHp=true" : ""));
                    S1Flow.SaveDayLoopChanges(); return;
                }
                Log("ordeal.exclusive", "day=" + day + " count=0 ordinaryEvent=false");
                S1Flow.SaveDayLoopChanges();
                return;
            }
            int branch = Pick(Random, EnergyAndOverload_Patch.randomEventRate);
            Log("event.weights", "branch=" + branch + " weights=25/25/50");
            if (branch == 2) NewTask();
            else if (branch == 1) {
                NewPanicEvent();
            } else {
                NewEscapeTask();
            }
            S1Flow.SaveDayLoopChanges();
            Log("seed.order", "action=event before=" + before + " after=" + Random.ExportState());
        }
        static void NewPanicEvent() { var g = DrawGrant(Random, 0, 5); g.id = Id("event"); State.events.Add(g); Commit(g, null); }
        public static void NewEscapeTask()
        {
            if (!Active) return;
            var candidates = CreatureManager.instance.GetCreatureList().Where(c => c != null && c.metaInfo != null && c.metaInfo.isEscapeAble && c.metaInfo.GetRiskLevel() >= RiskLevel.WAW && c.script != null && c.script.GetQliphothCounterMax() > 0 && c.metadataId != 100014 && c.metadataId != 100015 && c.state != CreatureState.ESCAPE && !c.IsEscaped()).OrderBy(c => c.instanceId).ToList();
            // 第一天只允许 WAW 异想体；没有符合条件的则当天不刷新该事件。
            if (Run.runDay == 1) candidates = candidates.Where(c => c.metaInfo.GetRiskLevel() == RiskLevel.WAW).ToList();
            if (candidates.Count == 0) { Log("escape.task.empty", "candidates=0 day=" + Run.runDay); return; }
            var target = candidates[Random.NextInt(0, candidates.Count)];
            BypassCounterGuard = true;
            try { target.SetQliphothCounter(0); }
            catch (Exception ex)
            {
                // Some custom abnormalities run work-release code from Escape and require a live UseSkill.
                // The urgent task only needs the escaped state; keep the task valid without replaying that unsafe callback.
                Log("escape.task.counter_fallback", "target=" + target.instanceId + " metadata=" + target.metadataId + " reason=" + ex.GetType().Name);
                target.SetPrivateField("_qliphothCounter", 0);
                if (!target.IsEscaped()) target.EscapeWithoutIsolateRoom();
            }
            finally { BypassCounterGuard = false; }
            var task = new EXTRAMission { id = Id("task"), name = "E5", level = 2, goal = 1, risk_level = 0, type = EXTRAMissionType.Start, timed = true, remaining = 60f, urgentEscape = true, targetCreature = target.instanceId };
            State.tasks.Add(task); EnergyAndOverload_Patch.AddRougeLikeConversation(LocalizeTextDataModel.instance.GetText("rlui_urgent_started"));
            Log("escape.task.draw", "id=" + task.id + " target=" + target.instanceId + " metadata=" + target.metadataId + " level=2 timer=60 whiteNightExcluded=true guardIgnored=true");
            S1Flow.Save(); Rebuild();
        }
        public static DayGrant DrawGrant(CustomRandom random, int level, int category)
        {
            var g = new DayGrant { level = level, category = category, assigned = level == 0 };
            if (category == 0) { g.grade = level == 0 ? 3 : level == 1 ? (random.NextInt(0, 101) < 30 ? 3 : 4) : (random.NextInt(0, 101) < 50 ? 4 : 5); g.gearType = random.NextInt(0, 2); }
            else if (category == 1 || category == 5) {
                g.count = category == 1 ? Math.Max(1, level > 0 ? EnergyAndOverload_Patch.missionAwardAgentCnt : EnergyAndOverload_Patch.memeAwardAgentCnt) : 1;
                g.stats = new int[4 * g.count]; int lo = level == 0 ? 50 : level == 1 ? 90 : 130, hi = level == 0 ? 71 : level == 1 ? 102 : 131;
                for (int i = 0; i < g.stats.Length; i++) g.stats[i] = category == 5 ? 101 : random.NextInt(lo, hi);
                if (category == 5) g.grade = random.NextInt(0, 101) < 60 ? 4 : 5;
            }
            else if (category == 2) g.amount = level == 0 ? random.NextInt(1, 4) : level == 1 ? 30 : 50;
            else if (category == 3) g.amount = level == 1 ? 70 : 150;
            else if (category == 4) g.grade = level == 0 ? 0 : level == 1 ? (random.NextInt(0, 101) < 70 ? 1 : 2) : 2;
            else throw new ArgumentOutOfRangeException("category");
            return g;
        }
        public static List<int> EquipmentCandidates(int grade, bool weapon)
        {
            return S1PresetPools.GetAllEquipmentidList().Distinct().Where(id => id != 200015 && id != 300015 && id != 200038 && id != 300038)
                .Where(id => { var info = EquipmentTypeList.instance.GetData(id); return info != null && S1Preset.HasUsableEquipmentScript(info) && info.grade == grade.ToString() && info.type == (weapon ? EquipmentTypeInfo.EquipmentType.WEAPON : EquipmentTypeInfo.EquipmentType.ARMOR) && InventoryModel.Instance.CheckEquipmentCount(id); }).OrderBy(id => id).ToList();
        }
        static Type ScriptType(string name)
        { return Add_On.instance.AssemList.SelectMany(a => a.GetTypes()).FirstOrDefault(t => t.Name == name && !t.IsAbstract && typeof(MemeScriptBase).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null); }
        static bool Prepare(DayGrant g)
        {
            if (g.category == 0 || g.category == 5) {
                var items = EquipmentCandidates(g.grade, g.category == 5 || g.gearType == 0);
                var armor = g.category == 5 ? EquipmentCandidates(g.grade, false) : new List<int>();
                if (items.Count == 0 || (g.category == 5 && armor.Count == 0)) return false;
                g.item = items[Random.NextInt(0, items.Count)];
                if (g.category == 5) g.armor = armor[Random.NextInt(0, armor.Count)];
            }
            if ((g.category == 1 && g.assigned) || g.category == 5) {
                var departments = PlayerModel.instance.GetOpenedAreaList().Where(s => s.sefiraEnum != SefiraEnum.DAAT && s.sefiraPassage != null && s.sefiraPassage.GetNodeList().Length > 0).OrderBy(s => s.indexString, StringComparer.Ordinal).ToArray();
                if (departments.Length == 0) return false;
                var department = departments[Random.NextInt(0, departments.Length)]; g.department = department.indexString;
                // Panic events use the main room. Ordinary random rewards retain instant department assignment.
                var nodes = g.category == 5 ? department.sefiraPassage.GetNodeList() : department.GetDepartNodeToArray(0);
                if (nodes == null || nodes.Length == 0) return false;
                g.node = nodes[Random.NextInt(0, nodes.Length)].GetId();
            }
            if (g.category == 4) {
                if (g.grade >= 1 && g.grade <= 3) {
                    if (g.forceMemeGradeTwo) g.grade = 2;
                }
                var items = MemeManager.instance.all_dic.Values.Where(m => m.grade == g.grade && !m.curse && !m.story_sp && !m.boss && (m.duplicate || !Held(m.id)) && m.CheckRequire() && ScriptType(m.script) != null).OrderBy(m => m.id).ToArray();
                if (items.Length == 0) return false;
                g.item = MissingMemeRuntime.WeightedMemePick(items.Select(m => m.id).ToList());
            }
            return true;
        }
        public static void Commit(DayGrant g, EXTRAMission owner)
        {
            if (!Active || g.phase != "new") return;
            try {
                uint before = Random.ExportState();
                if (!Prepare(g)) {
                    g.phase = "empty"; if (owner != null) owner.rewardClaimed = true;
                    S1Flow.Save(); Log("claim.empty", "id=" + g.id + " category=" + g.category + " grade=" + g.grade + " policy=B terminal=true");
                    if (g.category == 4 && g.grade == 0) Log("reward.random.zero", "id=" + g.id + " empty=true actualContent=NOT_COVERED");
                    Log("seed.order", "action=empty id=" + g.id + " before=" + before + " after=" + Random.ExportState());
                    EnergyAndOverload_Patch.AddRougeLikeConversation(LocalizeTextDataModel.instance.GetText("RandomEvent_Fail"));
                    return;
                }
                g.phase = "intent"; S1Flow.Save(); // No world mutation is allowed before this durable intent.
                g.phase = "applying";
                Apply(g);
                g.phase = "done"; if (owner != null) owner.rewardClaimed = true;
                S1Flow.SaveDayLoopChanges();
                Log("claim.once", "id=" + g.id + " category=" + g.category + " phase=done");
                Log("seed.order", "action=claim id=" + g.id + " before=" + before + " after=" + Random.ExportState());
            } catch (Exception ex) { g.phase = "error"; Log("claim.fault", "id=" + g.id + " phase=error noReplay=true"); S1Flow.Fail(ex); }
        }
        static EquipmentModel CreateEquipment(int id, DayGrant g)
        {
            var item = InventoryModel.Instance.CreateEquipment(id);
            if (item == null || item.metaInfo.id != id || !InventoryModel.Instance.GetAllEquipmentList().Contains(item)) throw new IOException("Equipment creation failed " + id);
            g.equipment.Add(item.instanceId); return item;
        }
        static bool TryStartPanic(AgentModel agent)
        {
            if (agent == null || agent.IsDead()) return true;
            if (agent.GetWorkerUnit() == null) return false;
            if (agent.IsPanic()) return true;
            try
            {
                // PanicReady never transitions to the real action while the agent is
                // inside an isolated containment passage. Generated panic employees
                // spawn in those rooms, so move them to a normal sefira node first.
                // Their panic type is always Justice (P).
                var passage = agent.GetMovableNode() == null ? null : agent.GetMovableNode().GetPassage();
                if (passage == null || passage.IsIsolate())
                {
                    var node = MapGraph.instance.GetSepiraNodeByRandom(agent.currentSefira);
                    if (node != null) { agent.SetCurrentNode(node); Log("panic.relocate", "employee=" + agent.instanceId + " sefira=" + agent.currentSefira + " reason=isolate"); }
                }
                // Native Panic creates PanicReady, which calls ReleaseUpdate and then
                // initializes the real panic action (movement/lock-picking) after the
                // view and faction are ready.  The old ForcelyPanic bypass skipped the
                // ready stage, leaving PanicOpenIsolate with no target and no movement.
                agent.Panic();
                if (agent.CurrentPanicAction != null)
                {
                    Log("panic.native", "employee=" + agent.instanceId + " type=" + agent.forcelyPanicType + " action=" + agent.CurrentPanicAction.GetType().Name);
                    return true;
                }
            }
            catch (Exception ex)
            {
                Log("panic.native.error", "employee=" + agent.instanceId + " error=" + ex.GetType().Name + " message=" + (ex.Message ?? "").Replace(' ', '_'));
            }
            try
            {
                agent.LoseControl(); agent.SetFaction(FactionTypeList.StandardFaction.PanicWorker); agent.ForcelyPanic(agent.forcelyPanicType);
                if (agent.CurrentPanicAction != null) { Log("panic.fallback", "employee=" + agent.instanceId + " action=" + agent.CurrentPanicAction.GetType().Name); return true; }
            }
            catch (Exception ex) { Log("panic.fallback.error", "employee=" + agent.instanceId + " error=" + ex.GetType().Name + " message=" + (ex.Message ?? "").Replace(' ', '_')); }
            return false;
        }
        static void Apply(DayGrant g)
        {
            string category = new[] { "gear", "staff", "lob", "wonder", "meme", "panic" }[g.category];
            string detail = "";
            if (g.category == 0) detail = CreateEquipment(g.item, g).metaInfo.Name;
            else if (g.category == 1 || g.category == 5) {
                // Existing task employee count modifiers remain; the approved base count is one.
                for (int n = 0; n < g.count; n++) {
                    var agent = AgentManager.instance.AddSpareAgentModel();
                    if (agent == null) throw new IOException("Employee creation failed");
                    g.agent = agent.instanceId;
                    detail += agent.name + " ";
                    agent.primaryStat.hp = g.stats[n * 4]; agent.primaryStat.mental = g.stats[n * 4 + 1]; agent.primaryStat.work = g.stats[n * 4 + 2]; agent.primaryStat.battle = g.stats[n * 4 + 3];
                    if (g.assigned) { agent.SetCurrentSefira(g.department); agent.SetCurrentNode(MapGraph.instance.GetNodeById(g.node)); agent.hp = agent.maxHp * .2f; agent.mental = agent.maxMental * .2f; }
                    if (g.category == 5) {
                        agent.SetWeapon((WeaponModel)CreateEquipment(g.item, g)); agent.SetArmor((ArmorModel)CreateEquipment(g.armor, g));
                        // All random-event panic employees use Justice panic (P),
                        // regardless of the generated weapon.
                        agent.forcelyPanicType = RwbpType.P;
                        bool fullMental = Held(10031);
                        // The agent was activated by SetCurrentSefira above, so the native
                        // Panic pipeline (PanicReady -> action Init) can move it.  If the
                        // view is not ready yet, retry from GameManager.FixedUpdate.
                        agent.mental = 0; agent.hp = agent.maxHp;
                        if (fullMental) agent.mental = agent.maxMental;
                        if (!TryStartPanic(agent)) pendingPanics.Add(agent);
                        EnergyAndOverload_Patch.panicAgentList.Add(agent);
                        Log("panic.spawn", "id=" + g.id + " employee=" + g.agent + " room=" + g.department + " stats=101");
                        Log("panic.gear", "id=" + g.id + " commonGrade=" + g.grade + " weapon=" + g.item + " armor=" + g.armor);
                        Log("panic.type", "id=" + g.id + " finalWeaponDamage=" + agent.Equipment.weapon.metaInfo.damageInfo.type + " requestedPanic=" + agent.forcelyPanicType + " justicePanic=true");
                        Log("panic.ascendant", "id=" + g.id + " heldAtGeneration=" + fullMental + " extraEmployee=false");
                    }
                    Harmony_Patch.dayResult[0]++;
                }
            }
            else if (g.category == 2) { MoneyModel.instance.Add(g.amount); detail = g.amount.ToString(); }
            else if (g.category == 3) { int before = WonderModel.instance.money; WonderModel.instance.Add(g.amount); detail = (WonderModel.instance.money - before).ToString(); }
            else if (g.category == 4) {
                MemeGrantInProgress = true;
                try { var meme = MemeManager.instance.CreateMemeModel(g.item); if (meme == null || meme.script == null || !MemeManager.instance.current_list.Contains(meme)) throw new IOException("Meme creation failed " + g.item); g.item = meme.metaInfo.id; g.grade = meme.metaInfo.grade; }
                finally { MemeGrantInProgress = false; }
                MemeManager.GetMemeInfo(g.item).GetLocalizedText("name", out detail);
            }
            if (g.category != 5) {
                Log((g.level == 0 ? "reward.random." : "reward.task.") + (g.category == 4 && g.grade == 0 ? "zero" : category), "id=" + g.id + " grade=" + g.grade + " amount=" + g.amount + " item=" + g.item);
                EnergyAndOverload_Patch.AddRougeLikeConversation(LocalizeTextDataModel.instance.GetText(g.category == 0 ? "RandomAward_GetEquipment" : g.category == 1 ? "RandomAward_GetAgent" : g.category == 2 ? "RandomAward_GetLOB" : g.category == 3 ? "RandomAward_GetWonder" : "RandomAward_GetMeme") + detail);
            } else EnergyAndOverload_Patch.AddRougeLikeConversation(LocalizeTextDataModel.instance.GetText("RandomEvent_PanicAgent"));
        }
        public static List<AgentModel> CreatePanicEvent()
        {
            if (!Active) return new List<AgentModel>();
            var g = DrawGrant(Random, 0, 5); g.id = Id("event"); State.events.Add(g); Commit(g, null);
            return EnergyAndOverload_Patch.panicAgentList.Where(a => a.instanceId == g.agent).ToList();
        }
        public static void Work(UseSkill skill) { if (Active && worked.Add(skill)) Credit("E3", 1); }
        public static bool BeginSuppression(CreatureModel creature) { return creature.state == CreatureState.ESCAPE && suppressed.Add(creature); }
        public static void Escaped(CreatureModel creature) { suppressed.Remove(creature); }
        public static void Credit(string name, float amount, int risk = 0)
        {
            if (!Active || !Finite(amount) || amount <= 0) return;
            bool changed = false;
            foreach (var task in State.tasks.Where(t => !t.rewardOpened && t.name == name && (name != "E2" || risk >= t.risk_level)).ToList()) {
                if (task.Credit(amount)) Complete(task); changed = true;
            }
            if (changed) {
                string kind = name == "E3" ? "work" : name == "E1" ? "energy" : name == "E4" ? "observe" : "suppress";
                Log("counter." + kind, "amount=" + amount + " risk=" + risk + " energyOverflowIncluded=true");
                foreach (var task in State.tasks) if (task.slot != null) task.slot.Refresh();
            }
        }
        public static void Complete(EXTRAMission task)
        {
            if (!Active || task.rewardOpened || task.count < task.goal) return;
            task.rewardOpened = task.IsCleard = true; task.type = EXTRAMissionType.Cleard;
            task.timely = task.timed && task.remaining >= 0;
            int count = task.level == 1 && !Held(10033) ? 2 : 3;
            task.choices = DrawChoices(Random, count, task.level);
            task.forceMemeGradeTwo = Held(505) && task.choices.Contains(4);
            S1Flow.Save();
            Log("choice.count", "id=" + task.id + " count=" + count + " birthChart=" + Held(10033));
            Log("choice.unique", "id=" + task.id + " categories=" + string.Join(",", task.choices.Select(x => x.ToString()).ToArray()));
            Log("choice.saved", "id=" + task.id + " generatedOnce=true");
            Log("timer.spirit", "id=" + task.id + " timely=" + task.timely + " actualItem=false placeholderDraws=0");
            ShowRewards();
        }
        public static void Claim(string taskId, int option)
        {
            if (!Active) return;
            try {
                var task = State.tasks.FirstOrDefault(t => t.id == taskId);
                if (task == null || !task.rewardOpened || task.rewardClaimed || task.selected >= 0 || option < 0 || option >= task.choices.Count) return;
                task.selected = option; task.grant = DrawGrant(Random, task.level, task.choices[option]); task.grant.forceMemeGradeTwo = task.forceMemeGradeTwo && task.choices[option] == 4; task.grant.id = task.id + ":reward";
                Commit(task.grant, task);
                ClearRewardPanel();
                ShowRewards();
            } catch (Exception ex) { S1Flow.Fail(ex); }
        }
        public static void Tick(float seconds)
        {
            if (!Active || !Finite(seconds) || seconds <= 0) return;
            foreach (var task in State.tasks.Where(t => !t.rewardOpened && t.timed)) {
                if (task.Tick(seconds)) {
                    if (task.urgentEscape) { task.failed = true; task.rewardClaimed = true; task.type = EXTRAMissionType.Cleard; EnergyAndOverload_Patch.AddRougeLikeConversation(LocalizeTextDataModel.instance.GetText("rlui_urgent_failed")); Log("escape.task.expired", "id=" + task.id + " failed=true"); }
                    else Log("timer.expiry", "id=" + task.id + " normalRewardRetained=true");
                }
                if (task.slot != null) task.slot.Refresh();
            }
        }
        public static void Rebuild()
        {
            if (!Active) return;
            foreach (var task in State.tasks) {
                if (task.slot != null) continue;
                var go = Prefab.LoadPrefab("UIComponent/MissionSlot_List");
                var canvas = go.AddComponent<CanvasGroup>(); canvas.interactable = false; canvas.blocksRaycasts = false;
                task.slot = go.GetComponent<MissionSlot>();
                MissionUI.instance.GetPrivateField<List<MissionSlot>>("missions").Add(task.slot); task.slot.Refresh();
            }
            MissionUI.instance.SetList(); ShowRewards();
        }
        static void ShowRewards()
        {
            if (!Active || rewardPanel != null) return;
            var task = State.tasks.FirstOrDefault(t => t.rewardOpened && !t.rewardClaimed && t.selected < 0);
            if (task == null) return;
            var bundle = AssetBundle.LoadFromFile(Harmony_Patch.path + "/AssetsBundle/missionrewardbutton");
            try { rewardPanel = UnityEngine.Object.Instantiate(bundle.LoadAsset<GameObject>("MissionRewardButton")); }
            finally { if (bundle != null) bundle.Unload(false); }
            if (rewardPanel == null) throw new IOException("Missing reward prefab");
            rewardTask = task.id; rewardPanel.transform.SetParent(GameStatusUI.GameStatusUI.Window.transform.Find("Canvas"), false);
            rewardPanel.transform.localPosition = new Vector3(0, -330); rewardPanel.transform.localScale = new Vector3(4, 4, 1); PageTransition.Attach(rewardPanel);
            if (awardSprite == null) {
                awardTexture = new Texture2D(1, 1); awardTexture.LoadImage(File.ReadAllBytes(Harmony_Patch.path + "/Sprite/AwardButton.png"));
                awardSprite = Sprite.Create(awardTexture, new Rect(0, 0, awardTexture.width, awardTexture.height), new Vector2(.5f, .5f));
            }
            for (int i = 0; i < rewardPanel.transform.childCount; i++) {
                var child = rewardPanel.transform.GetChild(i).gameObject; child.SetActive(i < task.choices.Count);
                if (i >= task.choices.Count) continue;
                int index = i; string id = task.id;
                child.GetComponent<UnityEngine.UI.Image>().sprite = awardSprite;
                PageTransition.BindButtons(child);
                child.transform.GetChild(0).GetComponent<UnityEngine.UI.Text>().text = LocalizeTextDataModel.instance.GetText("RougeLikeAwardText_" + new[] { "Equipment", "Agent", "LOB", "Wonder", "Meme" }[task.choices[i]] + task.level);
                var tooltip = child.AddComponent<TooltipMouseOver>(); tooltip.viewDefaultDesc = false;
                tooltip.SetDynamicTooltip(LocalizeTextDataModel.instance.GetText("RougeLikeAwardTooltip_" + new[] { "Equipment", "Agent", "LOB", "Wonder", "Meme" }[task.choices[i]] + task.level));
                var button = child.GetComponent<UnityEngine.UI.Button>(); button.onClick.RemoveAllListeners(); button.onClick.AddListener(() => Claim(id, index));
            }
            Log("choice.saved", "id=" + rewardTask + " viewRebuilt=true draws=0");
        }
        public static void ShowSolidarityChoice(MemeScriptBase script, Dictionary<string, object> state)
        {
            if (!Active || rewardPanel != null || script == null || state == null) return;
            try
            {
                int[] equipment, memes;
                object savedGear, savedMemes;
                if (state.TryGetValue("equipment", out savedGear) && state.TryGetValue("memes", out savedMemes))
                {
                    equipment = savedGear as int[]; memes = savedMemes as int[];
                    if (equipment == null || memes == null || equipment.Length < 1 || memes.Length != 2) throw new IOException("Invalid solidarity choices");
                    if (equipment.Length != 1) { equipment = new[] { equipment[0] }; state["equipment"] = equipment; script.Meme_GameDataSave(state); S1Flow.SaveDayLoopChanges(); }
                }
                else
                {
                    var gearPool = EquipmentCandidates(5, true).Concat(EquipmentCandidates(5, false)).Distinct().ToList();
                    var memePool = MemeManager.instance.all_dic.Values.Where(m => m.grade == 2 && !m.story_sp && !m.boss && !m.curse && m.CheckRequire() && (m.duplicate || !Held(m.id)) && ScriptType(m.script) != null).OrderBy(m => m.id).ToList();
                    if (gearPool.Count < 1 || memePool.Count < 2) return;
                    var gear = new List<int> { gearPool[Random.NextInt(0, gearPool.Count)] }; var picks = new List<int>();
                    for (int i = 0; i < 2; i++)
                    {
                        int id = MissingMemeRuntime.WeightedMemePick(memePool.Select(m => m.id).ToList()); picks.Add(id); memePool.RemoveAll(m => m.id == id);
                    }
                    equipment = gear.ToArray(); memes = picks.ToArray();
                    state["equipment"] = equipment; state["memes"] = memes;
                    script.Meme_GameDataSave(state); S1Flow.SaveDayLoopChanges();
                }
                var bundle = AssetBundle.LoadFromFile(Harmony_Patch.path + "/AssetsBundle/missionrewardbutton");
                try { if (bundle != null) rewardPanel = UnityEngine.Object.Instantiate(bundle.LoadAsset<GameObject>("MissionRewardButton")); }
                finally { if (bundle != null) bundle.Unload(false); }
                if (rewardPanel == null || rewardPanel.transform.childCount < 3) throw new IOException("Missing solidarity reward buttons");
                rewardPanel.transform.SetParent(GameStatusUI.GameStatusUI.Window.transform.Find("Canvas"), false);
                rewardPanel.transform.localPosition = new Vector3(0, -330); rewardPanel.transform.localScale = new Vector3(4, 4, 1); PageTransition.Attach(rewardPanel);
                var first = rewardPanel.transform.GetChild(0); var second = rewardPanel.transform.GetChild(1);
                float step = second.localPosition.x - first.localPosition.x;
                if (Math.Abs(step) < .01f) step = 100f;
                Vector3 origin = first.localPosition;
                for (int i = 0; i < 3; i++)
                {
                    int index = i; var child = rewardPanel.transform.GetChild(i).gameObject;
                    child.SetActive(true); child.transform.localPosition = new Vector3(origin.x + i * step, origin.y, origin.z);
                    string label, description;
                    if (i < 1)
                    {
                        var info = EquipmentTypeList.instance.GetData(equipment[i]);
                        if (info == null) throw new IOException("Missing solidarity equipment " + equipment[i]);
                        label = info.Name; description = label;
                    }
                    else
                    {
                        var info = MemeManager.GetMemeInfo(memes[i - 1]);
                        if (info == null) throw new IOException("Missing solidarity meme " + memes[i - 1]);
                        info.GetLocalizedText("name", out label); info.GetLocalizedText("special_desc", out description);
                    }
                    child.transform.GetChild(0).GetComponent<UnityEngine.UI.Text>().text = label;
                    var tooltip = child.GetComponent<TooltipMouseOver>() ?? child.AddComponent<TooltipMouseOver>();
                    tooltip.viewDefaultDesc = false; tooltip.SetDynamicTooltip(description);
                    var button = child.GetComponent<UnityEngine.UI.Button>(); PageTransition.BindButtons(child); button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(() =>
                    {
                        try
                        {
                            if ((bool)state["claimed"]) return;
                            state["claimed"] = true; script.Meme_GameDataSave(state); S1Flow.SaveDayLoopChanges();
                            if (index < 1)
                            {
                                var item = InventoryModel.Instance.CreateEquipment(equipment[index]);
                                if (item == null || !InventoryModel.Instance.GetAllEquipmentList().Contains(item)) throw new IOException("Solidarity equipment grant failed");
                            }
                            else
                            {
                                MemeGrantInProgress = true;
                                var item = MemeManager.instance.CreateMemeModel(memes[index - 1]);
                                if (item == null || item.script == null || !MemeManager.instance.current_list.Contains(item)) throw new IOException("Solidarity meme grant failed");
                            }
                            S1Flow.SaveDayLoopChanges(); S1Flow.Trigger("meme.10015", "selected=" + index + " count=1");
                        }
                        catch (Exception ex) { S1Flow.Fail(ex); }
                        finally { MemeGrantInProgress = false; ClearRewardPanel(); }
                    });
                }
                S1Flow.Trigger("meme.10015.choice", "equipment=" + string.Join(",", equipment.Select(i => i.ToString()).ToArray()) + " memes=" + string.Join(",", memes.Select(i => i.ToString()).ToArray()));
            }
            catch (Exception ex) { ClearRewardPanel(); S1Flow.Fail(ex); }
        }

        public static void ShowMemeChoices(int grade, int count, string source, int repeats = 1, IList<int> fixedChoices = null)
        {
            if (!Active || rewardPanel != null || MemeManager.instance == null) return;
            var pool = MemeManager.instance.all_dic.Values
                .Where(m => m.grade == grade && m.CheckRequire() && (m.duplicate || !MemeManager.instance.current_list.Any(x => x.metaInfo.id == m.id)) && !m.story_sp && !m.boss && !m.curse)
                .OrderBy(m => m.id).ToList();
            var choices = new List<MemeInfo>();
            while (pool.Count > 0 && choices.Count < count)
            {
                int id = fixedChoices == null ? MissingMemeRuntime.WeightedMemePick(pool.Select(m => m.id).ToList()) : fixedChoices.FirstOrDefault(x => pool.Any(m => m.id == x) && !choices.Any(m => m.id == x));
                if (fixedChoices != null && !pool.Any(m => m.id == id)) break;
                var selected = pool.First(m => m.id == id); choices.Add(selected); pool.Remove(selected);
            }
            if (choices.Count == 0) return;
            var bundle = AssetBundle.LoadFromFile(Harmony_Patch.path + "/AssetsBundle/missionrewardbutton");
            try { rewardPanel = UnityEngine.Object.Instantiate(bundle.LoadAsset<GameObject>("MissionRewardButton")); }
            finally { if (bundle != null) bundle.Unload(false); }
            if (rewardPanel == null) throw new IOException("Missing reward prefab");
            rewardPanel.transform.SetParent(GameStatusUI.GameStatusUI.Window.transform.Find("Canvas"), false);
            rewardPanel.transform.localPosition = new Vector3(0, -330); rewardPanel.transform.localScale = new Vector3(4, 4, 1); PageTransition.Attach(rewardPanel);
            if (awardSprite == null) {
                awardTexture = new Texture2D(1, 1); awardTexture.LoadImage(File.ReadAllBytes(Harmony_Patch.path + "/Sprite/AwardButton.png"));
                awardSprite = Sprite.Create(awardTexture, new Rect(0, 0, awardTexture.width, awardTexture.height), new Vector2(.5f, .5f));
            }
            for (int i = 0; i < rewardPanel.transform.childCount; i++)
            {
                var child = rewardPanel.transform.GetChild(i).gameObject; child.SetActive(i < choices.Count);
                if (i >= choices.Count) continue;
                int index = i; child.GetComponent<UnityEngine.UI.Image>().sprite = awardSprite; PageTransition.BindButtons(child);
                string name, desc; choices[index].GetLocalizedText("name", out name); choices[index].GetLocalizedText("special_desc", out desc);
                child.transform.GetChild(0).GetComponent<UnityEngine.UI.Text>().text = name;
                var tooltip = child.AddComponent<TooltipMouseOver>(); tooltip.viewDefaultDesc = false; tooltip.SetDynamicTooltip(desc);
                child.GetComponent<UnityEngine.UI.Button>().onClick.RemoveAllListeners();
                bool resolved = false;
                child.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(() =>
                {
                    bool granted = false;
                    try
                    {
                        if (resolved) { S1Flow.Trigger("emotion.reward.duplicate_click", "meme=" + choices[index].id + " ignored=true"); return; }
                        resolved = true;
                        MemeGrantInProgress = true;
                        if (fixedChoices != null)
                        {
                            if (!EmotionRuntime.Claim(Run, choices[index].id))
                            {
                                // A second click can arrive before the panel's destroy
                                // animation finishes. It must be ignored, not converted
                                // into a technical pause.
                                S1Flow.Trigger("emotion.reward.duplicate_click", "meme=" + choices[index].id + " ignored=true");
                                return;
                            }
                        }
                        else
                        {
                            var meme = MemeManager.instance.CreateMemeModel(choices[index].id);
                            if (meme == null || meme.script == null) throw new IOException("Meme choice creation failed " + choices[index].id);
                        }
                        EnergyAndOverload_Patch.AddRougeLikeConversation(LocalizeTextDataModel.instance.GetText("RandomAward_GetMeme") + name);
                        S1Flow.Trigger("meme.choice", "source=" + source + " id=" + choices[index].id + " grade=" + grade);
                        S1Flow.SaveDayLoopChanges();
                        granted = true;
                    }
                    catch (Exception ex) { S1Flow.Fail(ex); }
                    finally { MemeGrantInProgress = false; ClearRewardPanel(); }
                    if (granted && repeats > 1) ShowMemeChoices(grade, count, source, repeats - 1);
                });
            }
            S1Flow.Trigger("meme.choice.open", "source=" + source + " grade=" + grade + " count=" + choices.Count + " ids=" + string.Join(",", choices.Select(m => m.id.ToString()).ToArray()));
        }
        static void ClearRewardPanel()
        {
            var old = rewardPanel; rewardPanel = null; rewardTask = null;
            if (old != null) PageTransition.Close(old, () => { if (old != null) UnityEngine.Object.Destroy(old); });
        }
        public static void ClearViews()
        {
            ClearRewardPanel();
            if (awardSprite != null) UnityEngine.Object.Destroy(awardSprite); awardSprite = null;
            if (awardTexture != null) UnityEngine.Object.Destroy(awardTexture); awardTexture = null;
            if (Run != null && Run.daily != null) foreach (var task in State.tasks) if (task.slot != null) {
                if (MissionUI.instance != null) MissionUI.instance.GetPrivateField<List<MissionSlot>>("missions").Remove(task.slot);
                UnityEngine.Object.Destroy(task.slot.gameObject); task.slot = null;
            }
            worked.Clear(); suppressed.Clear(); rewardedOrdeals.Clear(); emotionOrdeal = null; EmotionRuntime.ClearLeisureOrdeal();
        }
        public static void OrdealEnded(OrdealBase ordeal, bool completed)
        {
            if (!Active || ordeal == null || !completed || SpecialRoute.IsOmen(ordeal) || rewardedOrdeals.Contains(ordeal)) return;
            rewardedOrdeals.Add(ordeal);
            if (EmotionRuntime.HasOrdeal(Run) && Run.runDay <= 4 && ReferenceEquals(ordeal, emotionOrdeal)) { EmotionRuntime.Complete(Run); EnergyAndOverload_Patch.AddRougeLikeConversation(LocalizeTextDataModel.instance.GetText("rlui_mood_ordeal_complete")); Log("reward.ordeal.emotion", "choice=" + Run.emotionChoice + " completed=true once=true"); return; }
            int reward = 150;
            WonderModel.instance.Add(reward);
            EnergyAndOverload_Patch.AddRougeLikeConversation(LocalizeTextDataModel.instance.GetText("rlui_ordeal_reward"));
            Log("reward.ordeal.wonder", "level=" + ordeal.level + " amount=" + reward + " completed=true once=true fixed=true");
            S1Flow.SaveDayLoopChanges();
        }
        public static void TargetSuppressed(CreatureModel creature)
        {
            if (!Active || creature == null) return;
            var task = State.tasks.FirstOrDefault(t => t.urgentEscape && !t.failed && !t.rewardOpened && t.targetCreature == creature.instanceId);
            if (task != null) { task.Credit(1); Complete(task); Log("escape.task.complete", "id=" + task.id + " target=" + creature.instanceId + " rewardLevel=2"); }
        }
        public static void EndDay()
        {
            State.ending = true;
            State.pityDay = Held(10032) && !State.tasks.Any(t => t.level == 2 && t.rewardOpened) ? Run.runDay + 1 : 0;
            Log("task.pity", "nextDay=" + State.pityDay + " completedUnclaimedExcluded=true");
            ClearViews(); State.tasks.Clear();
            Log("safety.cleanup", "tasksExpired=true noMainSave=true");
        }
        public static void FinishPanic()
        {
            if (Run == null || !State.ending) return;
            var agents = AgentManager.instance.GetAgentList().Concat(AgentManager.instance.GetAgentSpareList()).ToList();
            foreach (var grant in State.events.Where(g => g.category == 5 && g.phase == "done")) {
                var agent = agents.FirstOrDefault(a => a.instanceId == grant.agent);
                bool keep = agent != null && !agent.IsDead() && !agent.IsPanic();
                if (keep) Run.dayAgentGrades[agent.instanceId] = agent.level;
                else foreach (var item in InventoryModel.Instance.GetAllEquipmentList().Where(e => grant.equipment.Contains(e.instanceId)).ToList()) InventoryModel.Instance.RemoveEquipment(item);
                Log("panic.keep", "id=" + grant.id + " keep=" + keep + " batchAfterNativeStageEnd=true");
            }
            EnergyAndOverload_Patch.panicAgentList.Clear(); pendingPanics.Clear(); State.ending = false;
        }
    }
}


