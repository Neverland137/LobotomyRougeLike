using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Harmony;
using UnityEngine;
using WhiteNightSpace;

namespace NewGameMode
{
    // One concrete route. S1Flow owns every durable Run write.
    public static class SpecialRoute
    {
        public const int Silence = 11001;
        public const int Urban = 11002;
        public static bool MemeGrantInProgress { get; private set; }
        static RogueRun Run { get { return S1Flow.Run; } }
        static SpecialRouteState State { get { return Run.special; } }
        static bool Active { get { return S1Flow.SessionActive && Run != null && !S1Flow.Restoring && S1Flow.TechnicalError == null; } }
        static bool Managing { get { return Active && Run.attemptInProgress && GameManager.currentGameManager != null && GameManager.currentGameManager.ManageStarted; } }
        static ChokhmahBossBase boss;
        static BinahBossBase binah;
        static OrdealBase omenOrdeal;
        static CreatureModel white;
        static string boundRun;
        static MissionSlot slot;
        static MissionSlot omenSlot;
        static int lastBossLevel;
        static int hokmaAdventAttempts;
        static bool initializing, cleaning;
        static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static FieldInfo Field(Type type, string name)
        { var f = type.GetField(name, Private); if (f == null) throw new MissingFieldException(type.FullName, name); return f; }
        static T Get<T>(object obj, string name) { return (T)Field(obj.GetType(), name).GetValue(obj); }
        public static void Log(string id, string detail) { S1Flow.Trigger("s1r05." + id, detail); }
        static void Hook(HarmonyInstance h, Type type, string name, Type[] args, string pre, string post = null, string transpiler = null)
        {
            var method = type.GetMethod(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, args, null);
            if (method == null) throw new MissingMethodException(type.FullName, name);
            MethodInfo preMethod = pre == null ? null : typeof(SpecialRoute).GetMethod(pre);
            MethodInfo postMethod = post == null ? null : typeof(SpecialRoute).GetMethod(post);
            MethodInfo transpilerMethod = transpiler == null ? null : typeof(SpecialRoute).GetMethod(transpiler);
            h.Patch(method, preMethod == null ? null : new HarmonyMethod(preMethod),
                postMethod == null ? null : new HarmonyMethod(postMethod),
                transpilerMethod == null ? null : new HarmonyMethod(transpilerMethod));
            if (preMethod != null) CompatPatchRegistry.Record(method, h.Id, preMethod, "Prefix");
            if (postMethod != null) CompatPatchRegistry.Record(method, h.Id, postMethod, "Postfix");
            if (transpilerMethod != null) CompatPatchRegistry.Record(method, h.Id, transpilerMethod, "Transpiler");
            Harmony_Patch.LogInfo("[LobotomyRougeLike] HOOK R05 " + method);
        }
        public static void Install(HarmonyInstance h)
        {
            foreach (string name in new[] { "Update", "OnClickPause", "OnClickResume", "OnClickSpeed1", "OnClickSpeed2", "OnClickSpeed3" })
                Hook(h, typeof(PlaySpeedSettingUI), name, Type.EmptyTypes, null, null, "PlayerCalls");
            Hook(h, typeof(DeathAngel), "ActivateQliphothCounter", Type.EmptyTypes, "WhiteAdvent");
            Hook(h, typeof(CreatureManager), "PickOtherSefiraCreatureByRandom", new[] { typeof(CreatureModel) }, "WhiteSwapCandidate");
            Hook(h, typeof(CreatureModel), "Suppressed", Type.EmptyTypes, "SuppressedBefore", "SuppressedAfter");
            Hook(h, typeof(ChokhmahBossBase), "OnOverloadActivated", new[] { typeof(int) }, "BossLevel");
            Hook(h, typeof(BinahCoreScript), "MoveToNextPhase", Type.EmptyTypes, null, "BinahPhaseAdvanced");
            Hook(h, typeof(OrdealManager), "OnOrdealEnd", new[] { typeof(OrdealBase), typeof(bool) }, null, "OmenOrdealEnd");
            // Verify all reflected native members before entering a run, not halfway through battle.
            foreach (string name in new[] { "model", "_ui", "vignetting", "screen", "vhs", "grayScale" }) Field(typeof(ChokhmahBossBase), name);
            foreach (string name in new[] { "apostles", "genDataSave", "betrayer", "blockUI", "_escapeLoop" }) Field(typeof(DeathAngel), name);
            Field(typeof(SefiraBossBase), "currentCloseEffectParam");
            Field(typeof(PlaySpeedSettingUI), "blockedDictionary");
            if (typeof(CreatureOverloadManager).GetMethod("SetQliphothOverloadLevel", Private, null, new[] { typeof(int) }, null) == null)
                throw new MissingMethodException("SetQliphothOverloadLevel(int)");
        }

        // Replace only calls inside actual player handlers; shared system speed setters stay untouched.
        // Wrappers own try/finally, so an exception cannot leak a player-source context into a later system call.
        public static IEnumerable<CodeInstruction> PlayerCalls(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var replacements = new Dictionary<MethodInfo, MethodInfo>();
            Action<Type,string,Type[],string> add = (t,n,a,w) => {
                var m = t.GetMethod(n, a); if (m == null) throw new MissingMethodException(t.Name,n);
                replacements.Add(m, typeof(SpecialRoute).GetMethod(w));
            };
            add(typeof(GameManager), "SetPlaySpeed", new[] { typeof(int) }, "PlayerSpeed");
            add(typeof(GameManager), "Pause", Type.EmptyTypes, "PlayerPause");
            add(typeof(GameManager), "Resume", Type.EmptyTypes, "PlayerResume");
            add(typeof(PlaySpeedSettingUI), "OnPause", new[] { typeof(PAUSECALL) }, "PlayerPauseUI");
            add(typeof(PlaySpeedSettingUI), "OnResume", new[] { typeof(PAUSECALL) }, "PlayerResumeUI");
            int count = 0;
            foreach (var code in instructions) {
                MethodInfo replacement;
                var called = code.operand as MethodInfo;
                if (called != null && replacements.TryGetValue(called, out replacement)) { code.opcode = OpCodes.Call; code.operand = replacement; count++; }
                yield return code;
            }
            if (count != (original.Name == "Update" ? 6 : 1)) throw new IOException("Unexpected speed-handler call shape: " + original + " count=" + count);
        }
        static void PlayerAction(GameManager gm, string source, Action action)
        {
            bool eligible = Managing;
            GameState before = gm.state; int level = gm.gameSpeedLevel; float scale = Time.timeScale;
            bool finished = false;
            try { action(); finished = true; }
            catch (Exception ex) { if (S1Flow.SessionActive) S1Flow.Fail(ex); else throw; }
            finally {
                if (eligible && finished && Active) try {
                    bool changed = before != gm.state || level != gm.gameSpeedLevel || scale != Time.timeScale;
                    if (State.RecordChange(source, changed)) {
                        S1Flow.Save(); RefreshView();
                        Log("time.player", "source="+source+" count="+State.timeCount+" actualChange=true");
                        if (source != "speed") Log("time.pause", "source="+source+" singleAction=true count="+State.timeCount);
                        if (State.timeState == "failed") Log("time.threshold", "count=99 failedImmediately=true normalRunContinues=true");
                    } else if (source == "escape" || source == "manual") Log("time.menu", "source="+source+" increment=0");
                } catch (Exception ex) { S1Flow.Fail(ex); }
            }
        }
        public static void PlayerSpeed(GameManager gm, int level) { PlayerAction(gm, "speed", () => gm.SetPlaySpeed(level)); }
        public static void PlayerPause(GameManager gm) { PlayerAction(gm, "pause", gm.Pause); }
        public static void PlayerResume(GameManager gm) { PlayerAction(gm, "resume", gm.Resume); }
        public static void PlayerPauseUI(PlaySpeedSettingUI ui, PAUSECALL caller)
        { PlayerAction(GameManager.currentGameManager, caller == PAUSECALL.STOPGAME ? "pause" : caller == PAUSECALL.ESCAPE ? "escape" : "system", () => ui.OnPause(caller)); }
        public static void PlayerResumeUI(PlaySpeedSettingUI ui, PAUSECALL caller)
        { PlayerAction(GameManager.currentGameManager, caller == PAUSECALL.STOPGAME ? "resume" : caller == PAUSECALL.ESCAPE ? "escape" : "system", () => ui.OnResume(caller)); }

        public static void NewRun()
        {
            Log("scope.closed", "route=Time-Hokma+Omen-Binah package=S1-R06");
            Log("time.start", "count=0 state=active independentTask=true");
            Log("reward.pool", "id="+Silence+" bossOnly=true naturalPool=false");
            Log("save.legacy", "revision="+RogueRun.StartupRevision+" migration=false");
            Log("boundary.r06", "omenBinahEnabled=true urbanId="+Urban+" binahBossDisplayDay=37");
        }
        public static bool Held(int id) { return MemeManager.instance.current_list.Any(m => m.metaInfo.id == id); }
        public static string RouteFor(int day, bool silence, bool urban)
        {
            if (silence && urban) throw new IOException("Conflicting route memes; no priority invented");
            if (day >= 5 && urban) return "binah";
            return day >= 5 && silence ? "hokma" : "normal";
        }
        static void Intent(string operation)
        { S1Flow.SaveDayLoopChanges(); Log("save.intent", "operation="+operation+" persistedBeforeEffect=true"); }
        public static void RewardTimeTask()
        {
            if (!State.CanReward(Run.runDay)) return;
            State.rewardPhase = "intent"; Intent("silence-reward");
            try {
                if (Held(Silence)) throw new IOException("Unexpected preexisting Silence reward");
                var info = MemeManager.GetMemeInfo(Silence);
                if (info == null || info.grade != 3 || !info.boss || info.duplicate || info.script != "MemeScriptBase" || info.sprite_name != "s1r05_silence_route")
                    throw new IOException("Invalid Silence definition/id collision");
                MemeGrantInProgress = true;
                var meme = MemeManager.instance.CreateMemeModel(Silence);
                if (meme == null || meme.script == null || meme.metaInfo != info || !MemeManager.instance.current_list.Contains(meme)) throw new IOException("Silence grant incomplete");
                State.rewardInstance = meme.instanceId; State.timeState = "completed"; State.rewardPhase = "done"; State.route = "hokma"; State.decisionDay = 3;
                S1Flow.SaveDayLoopChanges();
                RefreshView();
                Log("time.day33", "day=33 source=day-end successful=true count="+State.timeCount+" route=hokma");
                Log("reward.silence", "instance="+meme.instanceId+" fixedGrade=3 once=true");
                Log("text.exact", "source=P023 description=暂无"); Log("asset.silence", "sprite="+info.sprite_name+" userProvided=true");
            } catch { State.rewardPhase = "error"; throw; }
            finally { MemeGrantInProgress = false; }
        }

        static void GrantUrban()
        {
            if (State.timeState != "failed" || State.route == "hokma") throw new IOException("Binah reward requires the failed Hokma task");
            if (Held(Urban)) throw new IOException("Unexpected preexisting Urban reward");
            var info = MemeManager.GetMemeInfo(Urban);
            if (info == null || info.grade != 3 || !info.boss || info.duplicate || info.script != "MemeScriptBase" || info.sprite_name != "s1r06_urban_route") throw new IOException("Invalid Urban definition/id collision");
            MemeGrantInProgress = true;
            try {
                var meme = MemeManager.instance.CreateMemeModel(Urban);
                if (meme == null || meme.script == null || meme.metaInfo != info || !MemeManager.instance.current_list.Contains(meme)) throw new IOException("Urban grant incomplete");
                State.urbanRewardInstance = meme.instanceId; State.omenPhase = "done"; State.route = "binah"; State.decisionDay = 4; S1Flow.SaveDayLoopChanges(); RefreshView();
                Log("reward.urban", "instance="+meme.instanceId+" fixedGrade=3 once=true"); Log("asset.urban", "sprite="+info.sprite_name+" userProvided=true");
            } finally { MemeGrantInProgress = false; }
        }
        public static void OmenOrdealEnd(OrdealBase ordeal, bool b)
        {
            try {
                if (!Active || Run.runDay != 4 || State.omenPhase != "active" || !ReferenceEquals(ordeal, omenOrdeal)) return;
                if (!(ordeal is FixerOrdeal) || ordeal.level != OrdealLevel.MIDNIGHT) throw new IOException("Unexpected omen ordeal completion");
                Intent("omen-complete"); GrantUrban(); Log("omen.complete", "source=OrdealManager.OnOrdealEnd realFixerMidnight=true rewardFlag="+b);
            } catch (Exception ex) { S1Flow.Fail(ex); }
        }
        public static bool TriggerOmen(int displayed)
        {
            if (!Active || Run.runDay != 4 || displayed != 6 || State.timeState != "failed" || State.omenPhase != "new") return false;
            State.omenPhase = "active"; Intent("omen-start");
            try { omenOrdeal = new FixerOrdeal(OrdealLevel.MIDNIGHT); if (!OrdealManager.instance.ActivateOrdeal(omenOrdeal, true)) throw new IOException("Native omen ordeal activation failed"); Log("omen.start", "day=34 overload=6 realFixerMidnight=true fullLifecycle=true"); S1Flow.SaveDayLoopChanges(); BuildOmenView(); return true; }
            catch { State.omenPhase = "error"; throw; }
        }
        public static bool IsOmen(OrdealBase ordeal) { return ordeal != null && ReferenceEquals(ordeal, omenOrdeal); }
        public static bool TryUrbanMidnight(int displayed)
        {
            if (!Active || State.route != "binah" || (displayed != 2 && displayed != 4) || Run.runDay < 7 || Run.runDay > 10) return false;
            bool level2 = displayed == 2 && !State.midnight2Done;
            bool level4 = displayed == 4 && !State.midnight4Done;
            if (!level2 && !level4) return false;
            var pool = new[] { typeof(BugMidnightOrdeal), typeof(MachineMidnightOrdeal), typeof(OutterGodMidnightOrdeal) };
            uint before = Harmony_Patch.customRandom.ExportState(); int index = pool.Length == 1 ? 0 : Harmony_Patch.customRandom.NextInt(0, pool.Length);
            var ordeal = (OrdealBase)Activator.CreateInstance(pool[index], true); S1Flow.SaveDayLoopChanges();
            if (!OrdealManager.instance.ActivateOrdeal(ordeal, true)) throw new IOException("Urban midnight activation failed");
            if (level2) State.midnight2Done = true; else State.midnight4Done = true;
            State.midnightDays.Add(Run.runDay); S1Flow.SaveDayLoopChanges(); Log("urban.midnight", "day="+(30+Run.runDay)+" overload="+displayed+" type="+pool[index].Name+" excludedWhite=true once=true"); Log("seed.order", "action=urban-midnight before="+before+" after="+Harmony_Patch.customRandom.ExportState()); return true;
        }
        public static void PrepareDeployment()
        {
            if (!Active || Run.phase != "Deploy") return;
            if (!State.CanResume) throw new IOException("Unfinished special route operation; no replay");
            if (Run.runDay == 5 && State.decisionDay == 0) { State.route = RouteFor(Run.runDay, Held(Silence), Held(Urban)); State.decisionDay = 5; S1Flow.SaveDayLoopChanges(); }
            if ((Run.runDay == 4 || Run.runDay == 5) && State.route == "hokma" && State.departmentPhase == "new") OpenRecording();
            if ((Run.runDay == 4 || Run.runDay == 5) && State.route == "hokma" && State.whitePhase == "new") {
                if (CreatureManager.instance.GetCreatureList().Any(c => c.metadataId == 100015)) throw new IOException("Unowned WhiteNight already present");
                var room = SefiraManager.instance.GetOpendSefiraList().OrderBy(s => s.indexString)
                    .SelectMany(s => s.isolateManagement.list.OrderBy(i => i.nodeId).Select(i => new { area=s, room=i }))
                    .FirstOrDefault(x => !x.room.isUsed && !x.room.isExclusive(100015) && MapGraph.instance.GetNodeById(x.room.nodeId) != null &&
                        !CreatureManager.instance.GetCreatureList().Any(c => c.entryNodeId == x.room.nodeId));
                if (room == null) throw new IOException("No legal empty room for route WhiteNight");
                State.whiteRoom = room.room.nodeId; State.whitePhase = "intent"; Intent("white-room");
                try {
                    var selected = room.room;
                    selected.creatureId = 100015;
                    selected.modid = string.Empty; selected.isUsed = true;
                    var model = CreatureManager.instance.AddCreature_Mod(new LobotomyBaseMod.LcIdLong(100015), selected, room.area.indexString);
                    if (model == null || !(model.script is DeathAngel) || model.entryNodeId != State.whiteRoom ||
                        CreatureManager.instance.GetCreatureList().Count(c => c.metadataId == 100015) != 1) throw new IOException("WhiteNight placement incomplete");
                    State.whiteId = model.instanceId; State.whitePhase = "done"; S1Flow.SaveDayLoopChanges();
                    Log("white.add", "instance="+State.whiteId+" room="+State.whiteRoom+" realModel=true waitingOnly=false");
                } catch { State.whitePhase="error"; throw; }
            }
            if (Run.runDay == 6 && State.binahPhase == "new" && State.route == "binah") {
                State.binahPhase = "intent"; Intent("binah-department");
                try {
                    var area = SefiraManager.instance.GetSefira(SefiraEnum.BINAH);
                    int guard = 0;
                    while (area.openLevel < 5 && guard++ < 10) SefiraManager.instance.OpenSefira(SefiraEnum.BINAH);
                    if (area.openLevel != 5 || !area.activated) throw new IOException("Binah department did not open to level 5");
                    if (area.sefiraPassage == null || area.sefiraPassage.centerNode == null) throw new IOException("Binah main room unavailable");
                    State.binahPhase = "done"; S1Flow.SaveDayLoopChanges();
                    Log("route.department", "BINAH=5 nativeMainRoom=true");
                    S1Flow.Trigger("deploy.binah", "openLevel=" + area.openLevel + " activated=" + area.activated + " mainRoom=" + (area.sefiraPassage != null && area.sefiraPassage.centerNode != null));
                } catch { State.binahPhase = "error"; throw; }
            }
            if (State.whitePhase == "done") { RecoverDeploymentWhite(); EnsureWhiteView(ResolveWhite()); Log("white.once", "instance="+State.whiteId+" existing=true draws=0"); }
        }
        static void RecoverDeploymentWhite()
        {
            if ((Run.runDay != 4 && Run.runDay != 5) || Run.phase != "Deploy") return;
            var creatures = CreatureManager.instance.GetCreatureList();
            if (creatures.Any(c => c.instanceId == State.whiteId && c.metadataId == 100015 && c.entryNodeId == State.whiteRoom && c.script is DeathAngel)) return;
            var whites = creatures.Where(c => c.metadataId == 100015).ToArray();
            if (whites.Length == 1 && whites[0].instanceId == State.whiteId && whites[0].script is DeathAngel)
            {
                var moved = whites[0];
                if (string.IsNullOrEmpty(moved.entryNodeId) || MapGraph.instance.GetNodeById(moved.entryNodeId) == null ||
                    creatures.Any(c => !ReferenceEquals(c, moved) && (c.instanceId == moved.instanceId || c.entryNodeId == moved.entryNodeId)))
                    throw new IOException("Route WhiteNight moved to an invalid or occupied room");
                State.whiteRoom = moved.entryNodeId; S1Flow.SaveDayLoopChanges();
                Log("white.recover", "source=native-room-swap instance=" + State.whiteId + " room=" + State.whiteRoom); return;
            }
            if (whites.Length == 1 && whites[0].entryNodeId == State.whiteRoom && whites[0].script is DeathAngel)
            {
                State.whiteId = whites[0].instanceId; S1Flow.SaveDayLoopChanges();
                Log("white.recover", "source=deployment existing=true instance=" + State.whiteId); return;
            }
            // A mod or a native room swap can change both the instance id and the
            // room between PrepareDeployment and the final StartGame click. If
            // there is exactly one live WhiteNight/DeathAngel, adopt it instead
            // of leaving whiteId/whiteRoom stale and failing at SelectBoss.
            if (whites.Length == 1 && whites[0].script is DeathAngel)
            {
                var only = whites[0];
                if (string.IsNullOrEmpty(only.entryNodeId) || MapGraph.instance.GetNodeById(only.entryNodeId) == null ||
                    creatures.Any(c => !ReferenceEquals(c, only) && c.entryNodeId == only.entryNodeId))
                    throw new IOException("Route WhiteNight moved to an invalid or occupied room");
                State.whiteId = only.instanceId; State.whiteRoom = only.entryNodeId; S1Flow.SaveDayLoopChanges();
                Log("white.recover", "source=unique-world instance=" + State.whiteId + " room=" + State.whiteRoom); return;
            }
            if (whites.Length != 0 || creatures.Any(c => c.entryNodeId == State.whiteRoom)) throw new IOException("Route WhiteNight room is occupied or ambiguous");
            var room = SefiraManager.instance.GetOpendSefiraList().SelectMany(s => s.isolateManagement.list.Select(i => new { area = s, room = i })).FirstOrDefault(x => x.room.nodeId == State.whiteRoom);
            if (room == null || MapGraph.instance.GetNodeById(State.whiteRoom) == null) throw new IOException("Route WhiteNight room is unavailable");
            var selected = room.room;
            selected.creatureId = 100015;
            selected.modid = string.Empty; selected.isUsed = true;
            var model = CreatureManager.instance.AddCreature_Mod(new LobotomyBaseMod.LcIdLong(100015), selected, room.area.indexString);
            if (model == null || model.entryNodeId != State.whiteRoom || !(model.script is DeathAngel)) throw new IOException("Route WhiteNight recovery failed");
            State.whiteId = model.instanceId; S1Flow.SaveDayLoopChanges();
            Log("white.recover", "source=deployment missing=true instance=" + State.whiteId + " room=" + State.whiteRoom);
        }
        static void EnsureWhiteView(CreatureModel model)
        {
            if (model.Unit == null) {
                if (CreatureLayer.currentLayer == null) throw new IOException("Creature layer unavailable for route WhiteNight");
                Notice.instance.Send(NoticeName.AddCreature, model);
            }
            if (model.Unit == null || model.Unit.room == null) throw new IOException("Route WhiteNight view unavailable");
            Log("white.view", "instance=" + model.instanceId + " room=true");
        }
        static CreatureModel ResolveWhite()
        {
            var candidates = CreatureManager.instance.GetCreatureList().Where(c => c.instanceId == State.whiteId && c.metadataId == 100015 && c.entryNodeId == State.whiteRoom && c.script is DeathAngel).ToArray();
            if (State.whitePhase != "done" || candidates.Length != 1)
            {
                var all = CreatureManager.instance.GetCreatureList().Where(c => c.metadataId == 100015)
                    .Select(c => c.instanceId + "@" + (c.entryNodeId ?? "null") + ":" + (c.script == null ? "null" : c.script.GetType().Name)).ToArray();
                Log("white.mismatch", "phase=" + State.whitePhase + " id=" + State.whiteId + " room=" + State.whiteRoom + " candidates=" + candidates.Length + " all=" + string.Join(";", all));
                throw new IOException("Route WhiteNight/world snapshot mismatch");
            }
            return candidates[0];
        }
        public static void SelectBoss()
        {
            if (Run.runDay == 5 && State.decisionDay == 0) { State.route = RouteFor(Run.runDay, Held(Silence), Held(Urban)); State.decisionDay = 5; }
            else if (Run.runDay == 1) State.route = "normal";
            State.whiteKilled = false;
            if (Run.runDay == 5 && State.route == "hokma") {
                if (State.departmentPhase != "done") throw new IOException("Hokma department was not prepared before deployment");
                // Recover a room/instance swap that happened after the initial
                // PrepareDeployment pass and before the player clicked Start.
                RecoverDeploymentWhite();
                ResolveWhite();
            }
            Log("route.holding", "day="+Run.runDay+" route="+State.route+" held="+Held(Silence));
        }
        public static SefiraEnum SelectedBoss { get { return State.route == "hokma" ? SefiraEnum.CHOKHMAH : SefiraEnum.GEBURAH; } }
        public static bool BinahRoute { get { return Run != null && State.route == "binah"; } }
        public static bool HokmaRoute { get { return Run != null && Run.special != null && State.route == "hokma" && Run.runDay == 5; } }
        public static void Started()
        {
            BuildView();
            Log("time.persistence", "count="+State.timeCount+" state="+State.timeState+" newAttemptNoReset=true");
            Log("time.forced", "systemSettersUntouched=true countedSources=player-handler-calls");
            Log("compat.shop", "R04ProbabilitiesAndQueueUnchanged=true");
            Log("compat.overload", "originalCountMethodAndCall=true overflowEnergyPreserved=true");
            if (BinahRoute && Run.runDay == 6) {
                binah = SefiraBossManager.Instance.CurrentBossBase as BinahBossBase; boundRun = Run.runId;
                if (binah == null || binah.model == null || SefiraBossManager.Instance.CurrentActivatedSefira != SefiraEnum.BINAH) throw new IOException("Native Binah spawn failed");
                State.binahPhase = "done"; Run.phase = "BossActive"; S1Flow.SaveDayLoopChanges(); Log("route.boss", "type=BinahBossBase realInstance=true boundRun="+boundRun); return;
            }
            if (!HokmaRoute) return;
            boss = SefiraBossManager.Instance.CurrentBossBase as ChokhmahBossBase; white = ResolveWhite(); boundRun = Run.runId;
            if (boss == null || boss.Script == null || Get<SefiraBossCreatureModel>(boss,"model").Unit == null || SefiraBossManager.Instance.CurrentActivatedSefira != SefiraEnum.CHOKHMAH)
                throw new IOException("Native Hokma spawn failed");
            if (boss.Script.AnimScript == null) { Log("route.wait_view", "bossAnimationReady=false startupDeferred=true"); return; }
            StartHokma();
        }
        static void StartHokma()
        {
            if (!Managing || !HokmaRoute || State.startupPhase != "new" || boss == null || boss.Script == null || boss.Script.AnimScript == null) return;
            int live = AgentManager.instance == null ? 0 : AgentManager.instance.GetAgentList().Count(a => a != null && !a.IsDead() && !Run.deadAgents.Contains(a.instanceId) && a.GetWorkerUnit() != null);
            if (live < 12)
            {
                State.startupPhase = "error";
                S1Flow.Fail(new IOException("Hokma WhiteNight requires 12 live deployed employees; have " + live + "; no retry loop"));
                return;
            }
            if (hokmaAdventAttempts >= 3)
            {
                State.startupPhase = "error";
                S1Flow.Fail(new IOException("Hokma WhiteNight advent failed after 3 attempts"));
                return;
            }
            State.startupPhase = "intent"; Intent("hokma-start");
            try {
                initializing = true; lastBossLevel = 0;
                typeof(CreatureOverloadManager).GetMethod("SetQliphothOverloadLevel", Private).Invoke(CreatureOverloadManager.instance, new object[] { 6 });
                // Native phase starts at -1. Initialize its two milestones, without replaying ordinary events or room overloads.
                boss.OnOverloadActivated(3); boss.OnOverloadActivated(6); lastBossLevel = 6;
                Run.daily.processedLevel = 6;
                State.startupPhase = "done"; Run.phase = "BossActive"; S1Flow.SaveDayLoopChanges();
                ((DeathAngel)white.script).ActivateQliphothCounter();
                if (S1Flow.TechnicalError != null) throw new IOException("WhiteNight advent entered technical pause");
                if (State.adventPhase != "done")
                {
                    // The native white-night component can initialize one frame
                    // after the route boss. Defer and retry only a bounded number
                    // of times; an endless retry replays the Hokma animation and
                    // repeatedly rewrites the save (the source of File.Replace 1175).
                    hokmaAdventAttempts++;
                    State.startupPhase = "new"; S1Flow.SaveDayLoopChanges();
                    Log("route.wait_advent", "adventPhase=" + State.adventPhase + " retry=true attempt=" + hokmaAdventAttempts + "/3");
                    return;
                }
                hokmaAdventAttempts = 0;
                ShopManager.Level(6);
                Log("route.boss", "type=ChokhmahBossBase realInstance=true boundRun="+boundRun);
                Log("route.level6", "level=6 nativeBossPhases=3,6 roomOverload=false");
                Log("route.noReplay", "ordinaryEventsSkipped=true initializedMilestonesOnce=true shopEligible=true");
            } catch { State.startupPhase="error"; throw; }
            finally { initializing = false; }
        }
        public static bool BossLevel(ChokhmahBossBase __instance, int currentLevel)
        {
            try {
                if (!Managing || !ReferenceEquals(__instance,boss) || boundRun != Run.runId || initializing) return true;
                if (currentLevel <= lastBossLevel) return false;
                lastBossLevel = currentLevel; return true;
            } catch (Exception ex) { S1Flow.Fail(ex); return false; }
        }
        public static void BinahPhaseAdvanced(BinahCoreScript __instance)
        {
            try
            {
                if (!Active || !BinahRoute || __instance == null || binah == null || !ReferenceEquals(binah.Script, __instance)) return;
                // Native Binah marks itself invincible while recovering from a
                // phase break. The native transition never clears that flag,
                // which also blocks true damage in P2/P3.
                if (__instance.Phase == BinahBoss.BinahPhase.P2 || __instance.Phase == BinahBoss.BinahPhase.P3)
                {
                    __instance.IsInvincible = false;
                    Log("binah.phase", "phase=" + __instance.Phase + " invincible=false");
                }
            }
            catch (Exception ex) { S1Flow.Fail(ex); }
        }
        public static long[] EmployeeIds(IEnumerable<long> liveIds)
        {
            var ids = liveIds.Distinct().OrderBy(i => i).Take(12).ToArray();
            if (ids.Length != 12 || ids.Any(i => i < 0)) throw new IOException("Twelve live deployed run employees required for WhiteNight");
            return ids;
        }
        static bool OurWhite(CreatureModel c)
        { return Active && State.whitePhase == "done" && c != null && c.instanceId == State.whiteId && c.metadataId == 100015 && c.entryNodeId == State.whiteRoom && CreatureManager.instance.GetCreatureList().Contains(c); }
        public static bool WhiteSwapCandidate(CreatureModel exclude, ref CreatureModel __result)
        {
            if (!OurWhite(exclude)) return true;
            try {
                var areas = SefiraManager.instance.GetActivatedSefiras().Where(s => s != exclude.sefira && s.sefiraEnum != SefiraEnum.DAAT && s.creatureList.Count > 0).ToArray();
                if (areas.Length == 0) { __result = null; return false; }
                var creatures = areas[UnityEngine.Random.Range(0, areas.Length)].creatureList;
                __result = creatures[UnityEngine.Random.Range(0, creatures.Count)]; return false;
            } catch (Exception ex) { S1Flow.Fail(ex); __result = null; return false; }
        }
        public static bool WhiteAdvent(DeathAngel __instance)
        {
            if (!S1Flow.SessionActive) return true;
            try {
                // Every WhiteNight in this isolated run must be owned; never allow the stock direct-file fallback.
                if (!OurWhite(__instance.model) || !Managing || cleaning) {
                    if (!S1Flow.Restoring)
                    {
                        if (SpecialRoute.HokmaRoute) S1Flow.Fail(new IOException("Unowned or inactive run WhiteNight advent rejected"));
                        else
                        {
                            if (__instance.model != null && __instance.model.qliphothCounter <= 0) __instance.model.AddQliphothCounter();
                            Log("white.unowned.ignored", "id=" + (__instance.model == null ? -1 : __instance.model.instanceId) + " managing=" + Managing + " cleaning=" + cleaning + " route=" + State.route);
                        }
                    }
                    return false;
                }
                if (Run.runDay < 5) {
                    if (__instance.model.qliphothCounter <= 0) __instance.model.AddQliphothCounter();
                    Log("white.contained", "day=" + (30 + Run.runDay) + " automaticAdventDeferred=true");
                    return false;
                }
                State.adventPhase = "intent"; State.adventDay = Run.runDay;
                var existing = Get<List<DeathAngelApostle>>(__instance,"apostles");
                List<ApostleGenData> targets;
                if (existing.Count == 0) {
                    var employees = AgentManager.instance.GetAgentList().Where(a => !a.IsDead() && !Run.deadAgents.Contains(a.instanceId) && a.GetWorkerUnit() != null).ToDictionary(a => a.instanceId);
                    long[] ids = EmployeeIds(employees.Keys);
                    var data = ids.Select(id => new ApostleData(employees[id])).ToList();
                    State.apostles = data.Select(a => a.GetSaveData()).ToList();
                    Intent("white-advent"); // Before LoseControl, conversion, animation or forced speed.
                    __instance.SetApostleData(data);
                    targets = new List<ApostleGenData>();
                    for (int i=0;i<12;i++) {
                        var a = employees[ids[i]];
                        if (i == 11) a.GetControl(); else a.LoseControl();
                        targets.Add(new ApostleGenData(a,data[i],i));
                    }
                } else {
                    targets = Get<List<ApostleGenData>>(__instance,"genDataSave");
                    if (targets == null || targets.Count != 12 || targets.Any(t => !(t.target is AgentModel))) throw new IOException("Invalid repeat employee advent");
                    Intent("white-re-advent");
                    __instance.SetApostleData(State.apostles.Select(a => new ApostleData(a)).ToList());
                }
                // Same complete native pipeline, with only the unsafe file/worker selection replaced.
                PlaySpeedSettingUI.instance.SetNormalSpeedForcely();
                __instance.AnimScript.AdventClockUI.SetAdventEffectEndEvent(new AdventClockUI.EndEvent(__instance.Escape));
                __instance.GenApostle(targets);
                if (Get<List<DeathAngelApostle>>(__instance,"apostles").Count != 11 || Get<DeathAngelBetrayerBuf>(__instance,"betrayer") == null) throw new IOException("Incomplete eleven apostles plus betrayer");
                __instance.AnimScript.AdventClockUI.StartSimpleAdventEvent();
                __instance.AnimScript.AdventClockUI.SimpleAdventStart(targets);
                State.adventPhase = "done"; S1Flow.SaveDayLoopChanges();
                Log("white.employees", "employees=12 officers=0 synthesized=0");
                Log("white.isolation", "oldPlagueDoctorFileRead=false ownRunRoster=true");
                Log("white.escape", "nativeGenApostle=11 betrayer=1 fullAdventAnimation=true directEscapeOnly=false");
            } catch (Exception ex)
            {
                if (Run != null && Run.special != null)
                {
                    State.adventPhase = "new"; State.startupPhase = "new"; S1Flow.SaveDayLoopChanges();
                    Log("white.advent.retry", "error=" + ex.GetType().Name + " message=" + (ex.Message ?? "").Replace(' ', '_'));
                }
                else S1Flow.Fail(ex);
            }
            return false;
        }
        public static void SuppressedBefore(CreatureModel __instance, ref bool __state)
        {
            __state = false;
            try { __state = Managing && HokmaRoute && !cleaning && ReferenceEquals(__instance,white) && boundRun == Run.runId && __instance.IsEscaped() && __instance.hp <= 0; }
            catch (Exception ex) { S1Flow.Fail(ex); }
        }
        public static void SuppressedAfter(CreatureModel __instance, bool __state)
        {
            try {
                if (!__state || !Managing || !ReferenceEquals(__instance,white) || __instance.state != CreatureState.SUPPRESSED || __instance.hp > 0) return;
                State.whiteKilled = true; S1Flow.SaveDayLoopChanges();
                Log("route.whiteVictory", "instance="+white.instanceId+" nativeSuppressionFinished=true hp="+white.hp);
            } catch (Exception ex) { S1Flow.Fail(ex); }
        }
        public static bool CanWin(int day, string route, bool attempt, bool bound, bool nativeWon, bool whiteKilled)
        { return attempt && bound && ((day == 5 && route == "hokma" && (nativeWon || whiteKilled)) || (day == 6 && route == "binah" && nativeWon)); }
        public static bool Won()
        {
            if (BinahRoute && Run.runDay == 6) {
                bool b = Managing && boundRun == Run.runId && binah != null && ReferenceEquals(binah,SefiraBossManager.Instance.CurrentBossBase) && SefiraBossManager.Instance.CurrentActivatedSefira == SefiraEnum.BINAH;
                return CanWin(Run.runDay, State.route, Run.phase == "BossActive" && Run.attemptInProgress, b, b && binah.IsCleared() && binah.IsReadyToClose(), false);
            }
            bool bound = Managing && boundRun == Run.runId && boss != null && ReferenceEquals(boss,SefiraBossManager.Instance.CurrentBossBase) && SefiraBossManager.Instance.CurrentActivatedSefira == SefiraEnum.CHOKHMAH && white != null && white.instanceId == State.whiteId;
            return CanWin(Run.runDay, State.route, Run.phase == "BossActive" && Run.attemptInProgress, bound, bound && boss.IsCleared() && boss.IsReadyToClose(), bound && State.whiteKilled);
        }
        public static void Pump()
        {
            if (Managing) { BuildView(); if (State.omenPhase == "active" || State.omenPhase == "done") BuildOmenView(); }
            if (Managing && HokmaRoute && State.startupPhase == "new") StartHokma();
            if (!Managing || !HokmaRoute || !State.whiteKilled || !Won()) return;
            // Wait until the native suppression stack has unwound before entering EndGame.
            // The route calls native ClearAction directly and does not own next-day UI state.
            GameManager.currentGameManager.ClearAction();
        }
        static void OpenRecording()
        {
            if (State.departmentPhase != "new") return;
            State.departmentPhase = "intent"; Intent("recording-department");
            try {
                var area = SefiraManager.instance.GetSefira(SefiraEnum.CHOKHMAH);
                while (area.openLevel < 5) SefiraManager.instance.OpenSefira(SefiraEnum.CHOKHMAH);
                State.departmentPhase = "done"; S1Flow.SaveDayLoopChanges();
                Log("route.department", "CHOKHMAH=5 source=day34-deployment freeStaff=false extraCreature=false");
            } catch { State.departmentPhase = "error"; throw; }
        }
        public static void PrepareSettlementRoute()
        {
            if (Run.runDay != 5 || State.decisionDay != 0) return;
            State.route = RouteFor(Run.runDay, Held(Silence), Held(Urban));
            State.decisionDay = 5;
        }
        public static void Settled()
        {
            if (Run.runDay == 5 && BinahRoute && State.binahPhase == "new") {
                State.binahPhase = "intent"; Intent("binah-department");
                try {
                    var area = SefiraManager.instance.GetSefira(SefiraEnum.BINAH);
                    while (area.openLevel < 5) SefiraManager.instance.OpenSefira(SefiraEnum.BINAH);
                    State.binahPhase = "done"; S1Flow.SaveDayLoopChanges();
                    Log("route.department", "BINAH=5 afterDay35=true freeStaff=false extraCreature=false");
                } catch { State.binahPhase = "error"; throw; }
            }
            if (HokmaRoute || (BinahRoute && Run.runDay == 6)) Log("route.victory", "route=" + State.route + " day=" + Run.runDay + " bound=true");
            ClearView();
        }
        public static void BuildView()
        {
            if (!Managing || MissionUI.instance == null) return;
            if (slot == null) {
                var go = Prefab.LoadPrefab("UIComponent/MissionSlot_List");
                var canvas = go.AddComponent<CanvasGroup>(); canvas.interactable=false; canvas.blocksRaycasts=false;
                slot = go.GetComponent<MissionSlot>();
                Get<List<MissionSlot>>(MissionUI.instance,"missions").Add(slot);
                Log("task.progress", "view=MissionSlot_List state="+State.timeState+" count="+State.timeCount+" ordinaryTaskSlotConsumed=false");
            }
            RefreshView(); MissionUI.instance.SetList();
        }
        static void BuildOmenView()
        {
            if (!Managing || (State.omenPhase != "active" && State.omenPhase != "done") || MissionUI.instance == null) return;
            if (omenSlot == null)
            {
                var go = Prefab.LoadPrefab("UIComponent/MissionSlot_List");
                var canvas = go.AddComponent<CanvasGroup>(); canvas.interactable = false; canvas.blocksRaycasts = false;
                omenSlot = go.GetComponent<MissionSlot>(); Get<List<MissionSlot>>(MissionUI.instance, "missions").Add(omenSlot);
                Log("omen.task", "view=MissionSlot_List state=active visible=true");
            }
            RefreshView(); MissionUI.instance.SetList();
        }
        static void RefreshView() { if (slot != null) slot.Refresh(); if (omenSlot != null) omenSlot.Refresh(); }
        public static bool Refresh(MissionSlot view)
        {
            if (omenSlot != null && view == omenSlot)
            {
                view.txt.text = State.omenPhase == "done" ? LocalizeTextDataModel.instance.GetText("rlui_omen_done") : LocalizeTextDataModel.instance.GetText("rlui_omen_active");
                return false;
            }
            if (slot == null || view != slot || Run == null) return true;
            view.txt.text = LocalizeTextDataModel.instance.GetText("s1r05_time_name") + "：" +
                LocalizeTextDataModel.instance.GetText("s1r05_time_goal") + " " + State.timeCount + "/99 " +
                LocalizeTextDataModel.instance.GetText("s1r05_state_"+State.timeState);
            return false;
        }
        public static void ClearView()
        {
            if (MissionUI.instance != null)
            {
                var missions = Get<List<MissionSlot>>(MissionUI.instance, "missions");
                if (slot != null) missions.Remove(slot); if (omenSlot != null) missions.Remove(omenSlot);
            }
            if (slot != null) UnityEngine.Object.Destroy(slot.gameObject); if (omenSlot != null) UnityEngine.Object.Destroy(omenSlot.gameObject);
            slot = null; omenSlot = null;
        }
        static void RemoveOwnBlock(PlaySpeedSettingBlockType type, UnityEngine.Object owned)
        {
            if (owned == null || PlaySpeedSettingUI.instance == null) return;
            var blocks = Get<Dictionary<PlaySpeedSettingBlockType,GameStatusUI.PlaySpeedSettingBlockedUI>>(PlaySpeedSettingUI.instance,"blockedDictionary");
            GameStatusUI.PlaySpeedSettingBlockedUI current;
            if (blocks.TryGetValue(type,out current) && ReferenceEquals(current,owned)) PlaySpeedSettingUI.instance.RemoveBlockedEvent(type);
            else if (owned is Component) UnityEngine.Object.Destroy(((Component)owned).gameObject);
        }
        public static void Cleanup()
        {
            cleaning = true;
            try {
                ClearView();
                if (binah == null && BinahRoute && SefiraBossManager.Instance.CurrentActivatedSefira == SefiraEnum.BINAH) binah = SefiraBossManager.Instance.CurrentBossBase as BinahBossBase;
                if (boss == null && HokmaRoute && SefiraBossManager.Instance.CurrentActivatedSefira == SefiraEnum.CHOKHMAH)
                    boss = SefiraBossManager.Instance.CurrentBossBase as ChokhmahBossBase;
                var ownedWhite = white;
                if (ownedWhite == null && Run != null && State.whitePhase == "done") ownedWhite = CreatureManager.instance.GetCreatureList().FirstOrDefault(c => c.instanceId == State.whiteId && c.script is DeathAngel);
                if (ownedWhite != null) {
                    var script = (DeathAngel)ownedWhite.script;
                    var block = Get<UnityEngine.Object>(script,"blockUI");
                    bool hadBlock = block != null;
                    RemoveOwnBlock(PlaySpeedSettingBlockType.WHITENIGHT,block);
                    if (hadBlock) BgmManager.instance.ReleaseRecoverBlock();
                    var sound = Get<Component>(script,"_escapeLoop"); if (sound != null) UnityEngine.Object.Destroy(sound.gameObject);
                    // Do not call OnSuppressed/OnStageRelease as cleanup: native betrayer callbacks kill its employee.
                    // Normal Release/real suppression owns that gameplay effect; here remove owned visual objects only.
                    foreach (var child in Get<List<DeathAngelApostle>>(script,"apostles"))
                        if (child.model.Unit != null) UnityEngine.Object.Destroy(child.model.Unit.gameObject);
                }
                if (binah != null) {
                    binah.ClearDescTexts(); if (PlaySpeedSettingUI.instance != null) PlaySpeedSettingUI.instance.RemoveBlockedEvent(PlaySpeedSettingBlockType.BINAHBOSS);
                    foreach (string name in new[] { "vignetting","blizzard","movie" }) { var f=typeof(BinahBossBase).GetField(name,Private); var effect=f==null?null:f.GetValue(binah) as UnityEngine.Object; if(effect!=null) UnityEngine.Object.Destroy(effect); }
                    var bm=Get<SefiraBossCreatureModel>(binah,"model"); if(bm!=null&&bm.Unit!=null) UnityEngine.Object.Destroy(bm.Unit.gameObject);
                }
                if (boss != null) {
                    boss.ClearDescTexts();
                    RemoveOwnBlock(PlaySpeedSettingBlockType.CHOKHMAHBOSS,Get<UnityEngine.Object>(boss,"_ui"));
                    foreach (string name in new[] { "vignetting","screen","vhs","grayScale" }) {
                        var effect = Get<UnityEngine.Object>(boss,name); if (effect != null) UnityEngine.Object.Destroy(effect);
                    }
                    foreach (var effect in (IEnumerable)Field(typeof(SefiraBossBase),"currentCloseEffectParam").GetValue(boss))
                        if (effect is UnityEngine.Object && (UnityEngine.Object)effect != null) UnityEngine.Object.Destroy((UnityEngine.Object)effect);
                    var model=Get<SefiraBossCreatureModel>(boss,"model"); if (model != null && model.Unit != null) UnityEngine.Object.Destroy(model.Unit.gameObject);
                }
                if (boundRun != null) Log("route.cleanup", "ownedEffectsOnly=true bindingsCleared=true");
            } finally { boss=null;binah=null;omenOrdeal=null;white=null;boundRun=null;lastBossLevel=0;initializing=false;cleaning=false; }
        }
    }
}





