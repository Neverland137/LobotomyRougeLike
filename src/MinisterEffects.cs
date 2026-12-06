using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Harmony;
using HPHelper;
using UnityEngine;

namespace NewGameMode
{
    // Only this run's four companions. No growth nodes, difficulty table or generic effect registry.
    public static class MinisterEffects
    {
        public static readonly string[] Names = { "MALKUTH", "YESOD", "HOD", "NETZACH" };
        public static string Description(string id)
        {
            switch (id)
            {
                case "MALKUTH": return LocalizeTextDataModel.instance.GetText("s1ui_minister_malkuth_effect");
                case "YESOD": return LocalizeTextDataModel.instance.GetText("s1ui_minister_yesod_effect");
                case "HOD": return LocalizeTextDataModel.instance.GetText("s1ui_minister_hod_effect");
                case "NETZACH": return LocalizeTextDataModel.instance.GetText("s1ui_minister_netzach_effect");
                default: return LocalizeTextDataModel.instance.GetText("rlui_minister_fallback");
            }
        }
        static readonly Dictionary<AgentModel, MalkuthStats> stats = new Dictionary<AgentModel, MalkuthStats>();
        static readonly Dictionary<AgentModel, AddictionSlow> slows = new Dictionary<AgentModel, AddictionSlow>();
        static readonly Dictionary<Sefira, List<PassageObjectModel>> passageOriginals = new Dictionary<Sefira, List<PassageObjectModel>>();
        static readonly Queue<CreatureObserveInfoModel> observations = new Queue<CreatureObserveInfoModel>();
        static bool processing, suppress;
        static int alarm;
        static RogueRun Run { get { return S1Flow.Run; } }
        public static bool IsMinister(string id) { return Array.IndexOf(Names, id) >= 0; }
        public static bool Selected(string id)
        { return !suppress && S1Flow.SessionActive && !S1Flow.Restoring && S1Flow.TechnicalError == null && Run != null && Run.ministerId == id; }
        public static bool Playing(string id) { return Selected(id) && Run.attemptInProgress; }
        static bool Observing { get { return Selected("YESOD") && (Run.phase == "Deploy" || Run.phase == "DayChoice" || Run.attemptInProgress); } }
        public static int StaffBonus(string id) { return id == "HOD" ? 3 : 0; }
        public static int PeBonus(string id) { return 0; }
        public static bool EligibleGrade(int grade) { return grade == 1; }
        public static bool AddictionRoll(int roll) { return roll >= 0 && roll < 20; }
        public static float IncomeMultiplier(float current, bool penalty) { return current - (penalty ? .1f : 0); }
        public static float CorridorAmount(float main) { return main * .75f; }
        public static float EnergyAfter(float energy) { return Math.Max(0, energy - 3); }
        public static int Interval(CustomRandom random) { return random.NextInt(50, 71); }
        public static void Log(string key, string detail)
        { S1Flow.Trigger("s1r02." + key, "source=runtime minister=" + (Run == null ? "none" : Run.ministerId) + " day=" + (Run == null ? 0 : Run.runDay) + " PRNG=" + Harmony_Patch.customRandom.ExportState() + " " + detail); }
        static void Guard(Action action) { try { action(); } catch (Exception ex) { S1Flow.Fail(ex); } }
        static FieldInfo Field(Type type, string name)
        { var f = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public); if (f == null) throw new MissingFieldException(type.FullName, name); return f; }
        static void Hook(HarmonyInstance h, Type type, string name, string pre = null, string post = null, string trans = null)
        {
            var targets = type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Where(m => m.Name == name).ToArray();
            if (targets.Length != 1) throw new MissingMethodException(type.FullName, name);
            MethodInfo preMethod = pre == null ? null : typeof(MinisterEffects).GetMethod(pre);
            MethodInfo postMethod = post == null ? null : typeof(MinisterEffects).GetMethod(post);
            MethodInfo transMethod = trans == null ? null : typeof(MinisterEffects).GetMethod(trans);
            h.Patch(targets[0], preMethod == null ? null : new HarmonyMethod(preMethod),
                postMethod == null ? null : new HarmonyMethod(postMethod), transMethod == null ? null : new HarmonyMethod(transMethod));
            if (preMethod != null) CompatPatchRegistry.Record(targets[0], h.Id, preMethod, "Prefix");
            if (postMethod != null) CompatPatchRegistry.Record(targets[0], h.Id, postMethod, "Postfix");
            if (transMethod != null) CompatPatchRegistry.Record(targets[0], h.Id, transMethod, "Transpiler");
            Harmony_Patch.LogInfo("[LobotomyRougeLike] HOOK minister " + type.Name + "." + name);
        }
        public static void Install(HarmonyInstance h)
        {
            Field(typeof(Sefira), "_recoverAdditionalPassages"); Field(typeof(Sefira), "_checkPassages");
            Field(typeof(PanicSuicideExecutor), "_suicideTimer"); Field(typeof(PanicSuicideExecutor), "_suicideCooltime");
            Field(typeof(PanicSuicideExecutor), "actor");
            Hook(h, typeof(AgentModel), "OnFixedUpdate", "AgentBefore");
            Hook(h, typeof(GameManager), "FixedUpdate", null, "Tick");
            Hook(h, typeof(CreatureObserveInfoModel), "OnObserveRegion", "ObserveBefore", "ObserveAfter");
            Hook(h, typeof(AgentModel), "PanicReadyComplete", "PanicReadyBefore");
            Hook(h, typeof(AgentModel), "ForcelyPanic", "ForcedPanicBefore");
            Hook(h, typeof(PanicSuicideExecutor), "Init", null, "SuicideAfter");
            Hook(h, typeof(PanicSuicideExecutor), "ExecuteSuicide", "SuicideExecuteBefore", null);
            Hook(h, typeof(Sefira), "InitRecovoerPassages", null, "PassagesAfter");
            Hook(h, typeof(Sefira), "OnFixedUpdate", null, null, "RecoveryAmounts");
            Notice.instance.Observe(NoticeName.OnEmergencyLevelChanged, new NoticeReciever(AlarmNotice));
        }
        public static void BeginDay()
        {
            var s = Run.ministerState;
            if (s.timerDay != Run.runDay) { s.timerDay = Run.runDay; s.timers.Clear(); }
            if (Selected("NETZACH"))
                foreach (var a in Agents()) if (!s.timers.ContainsKey(a.instanceId)) s.timers.Add(a.instanceId, new MinisterTimer(Interval(Harmony_Patch.customRandom)));
            Run.ministerDayStart = RogueSave.Clone(s);
            Log("save.snapshot", "capturedBeforeWorld=true alarmDay=" + s.alarmDay + " observations=" + s.observedAwards.Count);
        }
        public static void Started()
        {
            Guard(() => {
                if (Run == null || !Run.attemptInProgress) return;
                if (Selected("NETZACH")) foreach (var area in SefiraManager.instance.GetOpendSefiraList()) PassagesAfter(area);
                foreach (var a in Agents()) AgentBefore(a);
                // SetLevel sends its new value before the native getter changes. Initial check uses the actual controller.
                if (Selected("YESOD")) AlarmNotice((int)PlayerModel.emergencyController.currentLevel);
            });
        }
        static List<AgentModel> Agents()
        { return AgentManager.instance.GetAgentList().Where(a => !a.IsDead() && a.currentSefira != "0").OrderBy(a => a.instanceId).ToList(); }
        public static bool InDepartment(AgentModel a)
        {
            var node = a.GetMovableNode(); var p = node == null ? null : node.GetPassage();
            if (a.currentSefira == "0" || p == null) return false;
            // Passage stores a department name; assignments store its index string.
            var department = SefiraManager.instance.GetSefira(p.GetSefiraName());
            return department != null && department.indexString == a.currentSefira;
        }
        public static void AgentBefore(AgentModel __instance)
        {
            Guard(() => {
                if (!Playing("MALKUTH") || __instance.IsDead()) return;
                MalkuthStats buf;
                if (!stats.TryGetValue(__instance, out buf)) { buf = new MalkuthStats(); stats.Add(__instance, buf); __instance.AddUnitBuf(buf); }
                float oldMove = buf.movementSpeed, oldAttack = buf.attackSpeed;
                buf.movementSpeed = 0; buf.attackSpeed = 0; // Exclude our own previous delta, never compound it.
                var panic = __instance.CurrentPanicAction;
                float moveScale = panic == null ? 1 : panic.GetMovementMultiplier(), attackScale = panic == null ? 1 : panic.GetAttackSpeedMultiplier();
                buf.UpdateValues(moveScale == 0 ? 0 : __instance.movement / moveScale, attackScale == 0 ? 0 : __instance.attackSpeed / attackScale);
                if (oldMove != buf.movementSpeed) Log("malkuth.move", "agent=" + __instance.instanceId + " movementSpeedDelta=" + buf.movementSpeed);
                if (oldAttack != buf.attackSpeed) Log("malkuth.attack", "agent=" + __instance.instanceId + " attackSpeedDelta=" + buf.attackSpeed);
            });
        }
        public sealed class MalkuthStats : UnitStatBuf
        {
            public MalkuthStats() : base(float.MaxValue) { duplicateType = BufDuplicateType.UNLIMIT; }
            public void UpdateValues(float movement, float attack)
            { movementSpeed = movement * .2f; attackSpeed = attack * .2f; }
            public void UpdateValues(float movement, float attack, bool inside)
            { UpdateValues(movement, attack); }
            public override void FixedUpdate() { } // Lifetime is owned by this run, not wall-clock time.
        }
        public sealed class AddictionSlow : UnitBuf
        {
            public AddictionSlow() { duplicateType = BufDuplicateType.UNLIMIT; }
            public override void FixedUpdate() { }
            public override float MovementScale() { return .8f; }
        }
        static void SetSlow(AgentModel a, bool enabled)
        {
            AddictionSlow buf;
            if (enabled && !slows.TryGetValue(a, out buf)) { buf = new AddictionSlow(); slows.Add(a, buf); a.AddUnitBuf(buf); }
            else if (!enabled && slows.TryGetValue(a, out buf)) { a.RemoveUnitBuf(buf); slows.Remove(a); }
        }
        public static void Tick()
        {
            Guard(() => {
                if (!Playing("NETZACH") || Time.deltaTime <= 0 || Time.timeScale <= 0 || GameManager.currentGameManager.state != GameState.PLAYING) return;
                var agents = Agents(); var ids = new HashSet<long>(agents.Select(a => a.instanceId));
                foreach (var pair in slows.ToArray()) if (!ids.Contains(pair.Key.instanceId)) SetSlow(pair.Key, false);
                foreach (var id in Run.ministerState.timers.Keys.ToArray()) if (!ids.Contains(id)) Run.ministerState.timers.Remove(id);
                foreach (var a in agents)
                {
                    MinisterTimer timer;
                    if (!Run.ministerState.timers.TryGetValue(a.instanceId, out timer)) { timer = new MinisterTimer(Interval(Harmony_Patch.customRandom)); Run.ministerState.timers.Add(a.instanceId, timer); Log("netzach.timer", "newAgent=" + a.instanceId + " interval=" + timer.remaining); }
                    if (timer.Advance(Time.deltaTime))
                    {
                        int roll = Harmony_Patch.customRandom.NextInt(0, 100); bool hit = AddictionRoll(roll);
                        if (hit)
                        {
                            float before = EnergyModel.instance.GetEnergy(); EnergyModel.instance.SubEnergy(3); timer.slow = 10;
                            Log("netzach.energy", "agent=" + a.instanceId + " before=" + before + " after=" + EnergyModel.instance.GetEnergy() + " insufficientStillSlow=true");
                            Log("netzach.slow", "agent=" + a.instanceId + " seconds=10 scale=0.8");
                        }
                        timer.remaining = Interval(Harmony_Patch.customRandom);
                        Log("netzach.chance", "agent=" + a.instanceId + " roll=" + roll + " hit=" + hit);
                        Log("netzach.timer", "agent=" + a.instanceId + " next=" + timer.remaining + " independent=true");
                    }
                    SetSlow(a, timer.slow > 0);
                }
            });
        }
        public static void AlarmNotice(params object[] args)
        {
            Guard(() => {
                if (!Playing("YESOD") || args.Length == 0 || Convert.ToInt32(args[0]) < 2) return;
                alarm = Convert.ToInt32(args[0]);
                if (!Run.ministerState.ConsumeAlarm(Run.runDay, alarm)) return;
                var candidates = MemeManager.instance.current_list.Where(m => m != null && m.metaInfo != null && m.script != null && EligibleGrade(m.metaInfo.grade)).OrderBy(m => m.instanceId).ToList();
                Log("yesod.alarm", "level=" + alarm + " candidates=" + candidates.Count);
                Log("yesod.grade", "eligible=1 count=" + candidates.Count);
                Log("yesod.daily", "usedDay=" + Run.ministerState.alarmDay);
                if (candidates.Count == 0) { S1Flow.Save(); Log("yesod.empty", "consumed=true draws=0"); return; }
                var victim = candidates[Harmony_Patch.customRandom.NextInt(0, candidates.Count)];
                if (!MemeManager.instance.TryRemoveMemeInstance(victim.instanceId)) throw new IOException("Selected meme removal failed " + victim.instanceId);
                S1Flow.Save(); Log("yesod.exact_remove", "instance=" + victim.instanceId + " type=" + victim.metaInfo.id);
            });
        }
        static bool Ordinary(CreatureModel c) { return c.metaInfo.creatureWorkType == CreatureWorkType.NORMAL; }
        static string ObserveKey(CreatureObserveInfoModel info) { return (ReferenceEquals(info.lcid, null) ? "" : info.lcid.packageId) + ":" + info.creatureTypeId; }
        static List<string> Locked(CreatureObserveInfoModel info)
        {
            var keys = new[] { "defense" }.Concat(CreatureModel.regionName.Where(k => k.StartsWith("work_", StringComparison.Ordinal))).Concat(CreatureModel.careTakingRegion).Where(k => k.IndexOf("gift", StringComparison.OrdinalIgnoreCase) < 0 && k.IndexOf("weapon", StringComparison.OrdinalIgnoreCase) < 0 && k.IndexOf("armor", StringComparison.OrdinalIgnoreCase) < 0 && k.IndexOf("suit", StringComparison.OrdinalIgnoreCase) < 0);
            return keys.Distinct().Where(k => { ObserveRegion r; return info.GetRegion(k, out r) && !r.isObserved; }).OrderBy(k => k, StringComparer.Ordinal).ToList();
        }
        public static void ObserveBefore(CreatureObserveInfoModel __instance, ref int __state)
        { __state = -1; try { if (Observing) __state = __instance.GetObservationLevel(); } catch (Exception ex) { S1Flow.Fail(ex); } }
        public static void ObserveAfter(CreatureObserveInfoModel __instance, int __state)
        {
            if (__state < 0) return;
            Guard(() => {
                if (!Observing || __state >= 4 || __instance.GetObservationLevel() < 4 || !CreatureManager.instance.GetCreatureList().Any(c => Ordinary(c) && ReferenceEquals(c.observeInfo, __instance))) return;
                if (!Run.ministerState.AwardObservation(ObserveKey(__instance))) return;
                observations.Enqueue(__instance); Log("yesod.full", "type=" + ObserveKey(__instance));
                if (processing) { Log("yesod.cascade", "queued=" + observations.Count); return; }
                processing = true;
                try
                {
                    while (observations.Count > 0)
                    {
                        observations.Dequeue();
                        var candidates = CreatureManager.instance.GetCreatureList().Where(Ordinary).Select(c => c.observeInfo).Distinct().Where(i => Locked(i).Count > 0).OrderBy(ObserveKey, StringComparer.Ordinal).ToList();
                        var selected = new List<CreatureObserveInfoModel>();
                        while (selected.Count < 3 && candidates.Count > 0) { int i = Harmony_Patch.customRandom.NextInt(0, candidates.Count); selected.Add(candidates[i]); candidates.RemoveAt(i); }
                        foreach (var target in selected)
                        {
                            var locked = Locked(target); if (locked.Count == 0) continue;
                            string region = locked[Harmony_Patch.customRandom.NextInt(0, locked.Count)]; target.OnObserveRegion(region);
                            if (S1Flow.TechnicalError != null) throw new IOException("Observation chain interrupted by an error");
                            Log("yesod.reveal", "type=" + ObserveKey(target) + " region=" + region + " distinctTargets=" + selected.Count);
                        }
                    }
                    S1Flow.SaveMinisterChanges();
                }
                finally { processing = false; observations.Clear(); }
            });
        }
        public static bool PanicReadyBefore(AgentModel __instance)
        {
            try
            {
                if (!Playing("HOD")) return true;
                if (__instance.CurrentPanicAction != null && !(__instance.CurrentPanicAction is PanicReady)) return true;
                __instance.CurrentPanicAction = new PanicSuicideExecutor(__instance); Log("hod.panic.normal", "agent=" + __instance.instanceId); return false;
            }
            catch (Exception ex) { S1Flow.Fail(ex); return false; }
        }
        public static void ForcedPanicBefore(AgentModel __instance, ref RwbpType type)
        { if (!Playing("HOD") || (type != RwbpType.R && type != RwbpType.W && type != RwbpType.B && type != RwbpType.P)) return; try { type = RwbpType.W; Log("hod.panic.forced", "agent=" + __instance.instanceId); } catch (Exception ex) { S1Flow.Fail(ex); } }
        public static void SuicideAfter(PanicSuicideExecutor __instance)
        {
            Guard(() => {
                if (!Playing("HOD")) return;
                var actor = (AgentModel)Field(typeof(PanicSuicideExecutor), "actor").GetValue(__instance);
                Field(typeof(PanicSuicideExecutor), "_suicideCooltime").SetValue(__instance, 20);
                var timer = Field(typeof(PanicSuicideExecutor), "_suicideTimer").GetValue(__instance);
                var startTimer = timer.GetType().GetMethod("StartTimer", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(float) }, null);
                if (startTimer == null) throw new MissingMethodException(timer.GetType().FullName, "StartTimer(float)");
                startTimer.Invoke(timer, new object[] { 20f });
                Log("hod.suicide", "agent=" + actor.instanceId + " seconds=20 nativeDeath=true mentalDamage=false");
            });
        }
        // HOD：自杀执行时直接跳过原版的伤害循环，只保留“处决自己”的收尾（取消武器、死亡类型、Die）。
        public static bool SuicideExecuteBefore(PanicSuicideExecutor __instance)
        {
            if (!Playing("HOD")) return true;
            try
            {
                var actor = (AgentModel)typeof(PanicSuicideExecutor).GetField("actor", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(__instance);
                if (actor == null) return true;
                typeof(PanicSuicideExecutor).GetField("_suicideExecuted", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(__instance, true);
                actor.CancelWeapon();
                actor.SetDeadType(DeadType.PANIC_SUICIDE);
                actor.Die();
                S1Flow.Trigger("hod.suicide.clean", "actor=" + actor.instanceId + " damageSkipped=true");
                return false;
            }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] hod suicide clean failed " + ex); return true; }
        }
        [HPHelper(typeof(CreatureModel), "AddCreatureSuccessCube"), HPPrefix]
        public static void PeBoxBefore(CreatureModel __instance, ref int count)
        {
            if (!Playing("YESOD") && !Playing("MALKUTH")) return;
            int before = count;
            count = (int)Math.Round(count * (Playing("YESOD") ? 1.2 : .9), MidpointRounding.AwayFromZero);
            Log("pebox.gain", "creature=" + (__instance == null ? 0 : __instance.instanceId) + " before=" + before + " after=" + count + " multiplier=" + (Playing("YESOD") ? "1.2" : "0.9"));
        }
        public static void PassagesAfter(Sefira __instance)
        {
            Guard(() => {
                if (!Selected("NETZACH") || !__instance.activated || __instance.sefiraEnum == SefiraEnum.TIPERERTH2) return;
                var check = (List<PassageObjectModel>)Field(typeof(Sefira), "_checkPassages").GetValue(__instance);
                var extra = (List<PassageObjectModel>)Field(typeof(Sefira), "_recoverAdditionalPassages").GetValue(__instance);
                if (!passageOriginals.ContainsKey(__instance)) passageOriginals.Add(__instance, new List<PassageObjectModel>(extra));
                IEnumerable<PassageObjectModel> all = __instance.passageList;
                if (__instance.sefiraEnum == SefiraEnum.TIPERERTH1) all = all.Concat(SefiraManager.instance.GetSefira(SefiraEnum.TIPERERTH2).passageList);
                extra.Clear(); extra.AddRange(all.Where(p => (p.type == PassageType.HORIZONTAL || p.type == PassageType.DEPARTMENT) && !check.Contains(p)).Distinct());
                Log("netzach.regen.gates", "sefira=" + __instance.indexString + " corridors=" + extra.Count + " coreForced=false cycleUnchanged=true");
            });
        }
        public static float HpDivisor() { if (!Playing("NETZACH")) return 2; Log("netzach.regen.hp", "mainRatio=0.75"); return 1f / .75f; }
        public static float SpDivisor() { if (!Playing("NETZACH")) return 2; Log("netzach.regen.sp", "mainRatio=0.75"); return 1f / .75f; }
        public static IEnumerable<CodeInstruction> RecoveryAmounts(IEnumerable<CodeInstruction> instructions)
        {
            var codes = instructions.ToList(); int changed = 0;
            for (int i = 0; i + 2 < codes.Count; i++)
            {
                var method = codes[i + 2].operand as MethodInfo;
                if (codes[i].opcode == OpCodes.Ldc_R4 && Equals(codes[i].operand, 2f) && codes[i + 1].opcode == OpCodes.Div && method != null &&
                    (method.Name == "RecoverHP" || method.Name == "RecoverMental"))
                { codes[i].opcode = OpCodes.Call; codes[i].operand = typeof(MinisterEffects).GetMethod(method.Name == "RecoverHP" ? "HpDivisor" : "SpDivisor"); changed++; }
            }
            if (changed != 2) throw new InvalidOperationException("NETZACH corridor IL mismatch: expected 2, got " + changed);
            return codes;
        }
        public static void Cleanup()
        {
            suppress = true;
            try
            {
                foreach (var pair in stats) { pair.Value.movementSpeed = pair.Value.attackSpeed = 0; pair.Key.RemoveUnitBuf(pair.Value); }
                foreach (var pair in slows) pair.Key.RemoveUnitBuf(pair.Value);
                foreach (var pair in passageOriginals)
                {
                    var extra = (List<PassageObjectModel>)Field(typeof(Sefira), "_recoverAdditionalPassages").GetValue(pair.Key);
                    extra.Clear(); extra.AddRange(pair.Value);
                }
                passageOriginals.Clear();
                stats.Clear(); slows.Clear(); observations.Clear(); processing = false; alarm = 0;
                Log("cleanup", "ownBuffersRemoved=true timersStopped=true");
            }
            finally { suppress = false; }
        }
    }
}
