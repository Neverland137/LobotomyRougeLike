using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using Harmony;
using GlobalBullet;
using HPHelper;
using UnityEngine;
using UnityEngine.UI;

namespace NewGameMode
{
    // Reconnect the archived gameplay to the isolated run; do not register legacy save/title hooks.
    public static class LegacyGameplay
    {
        static readonly List<AgentModel> pendingAgents = new List<AgentModel>();
        static readonly HashSet<long> counterGuardsUsed = new HashSet<long>();
        static readonly HashSet<long> observationRewards = new HashSet<long>();
        static readonly HashSet<long> enemySpeedScaled = new HashSet<long>();
        static readonly Dictionary<CreatureModel, Color> counterGuardColors = new Dictionary<CreatureModel, Color>();
        static bool difficultyDamageLogged;
        static readonly System.Reflection.MethodInfo damageClone = typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        static RogueRun Run { get { return S1Flow.Run; } }
        static bool Active { get { return ModeSafety.IsRogue && S1Flow.SessionActive && Run != null; } }
        static bool DailyActive { get { return DayLoop.Active; } }
        static bool Collect { get { return Active && (Run.attemptInProgress || Run.phase == "DayResult" || Run.phase == "RunResult"); } }
        static void Guard(Action action) { try { action(); } catch (Exception ex) { S1Flow.Fail(ex); } }
        public static void ClearRuntime()
        { foreach (var pair in counterGuardColors) if (pair.Key != null && pair.Key.Unit != null && pair.Key.Unit.room != null) pair.Key.Unit.room.RoomColor = pair.Value; counterGuardColors.Clear(); counterGuardsUsed.Clear(); observationRewards.Clear(); enemySpeedScaled.Clear(); pendingAgents.Clear(); EnergyAndOverload_Patch.panicAgentList.Clear(); DayLoop.ClearViews(); ShopManager.ClearRuntime(); SpecialRoute.ClearView(); }
        public static void ResetDay()
        { ClearRuntime(); AuxiliaryEntryRuntime.ResetForDay(); difficultyDamageLogged = false; Run.dayLobEarned = Run.dayWonderEarned = 0; Run.dayRewardPaid = false; Run.dayAgentGrades.Clear(); Run.dayMemeIds.Clear(); }
        public static void FlushAgents()
        {
            if (!Collect) return;
            var owned = AgentManager.instance.GetAgentList().Concat(AgentManager.instance.GetAgentSpareList()).ToList();
            foreach (var agent in pendingAgents) if (owned.Contains(agent) && !EnergyAndOverload_Patch.panicAgentList.Contains(agent)) Run.dayAgentGrades[agent.instanceId] = agent.level;
            pendingAgents.Clear();
        }
        public static void RewardCommitted() { if(Active)Guard(()=>{FlushAgents();Run.world=S1Preset.Capture();S1Flow.Save();RenderResult();}); }
        public static void Pump() { if (Active) Guard(() => { FlushAgents(); RefreshObservationColors(); ShopManager.Pump(); ResearchSupportRuntime.Pump(); AxiomRuntime.Pump(); FurnaceRuntime.Pump(false); AuxiliaryEntryRuntime.Pump(); }); }

        [HPHelper(typeof(CreatureModel), "SetFeelingStateInWork"), HPPostfix]
        public static void WorkCooldownAfter(CreatureModel __instance)
        {
            try
            {
                if (!ModeSafety.IsRogue || __instance == null) return;
                __instance.feelingStateRemainTime = 4f;
                S1Flow.Trigger("work.cooldown", "seconds=4");
            }
            catch (Exception ex) { S1Flow.Fail(ex); }
        }

        // The native result screen calls UpdatePrimaryStat and clamps primaryStat through
        // WorkerPrimaryStat.UpdateStat. Rogue observation rewards are permanent primaryStat
        // values and must survive that presentation-only refresh.
        [HPHelper(typeof(AgentModel), "UpdatePrimaryStat"), HPPrefix]
        public static void PreservePermanentStats(AgentModel __instance, ref WorkerPrimaryStat __state)
        {
            if (!Active || __instance == null) return;
            var stat = __instance.primaryStat;
            __state = new WorkerPrimaryStat { hp = stat.hp, mental = stat.mental, work = stat.work, battle = stat.battle };
        }
        [HPHelper(typeof(AgentModel), "UpdatePrimaryStat"), HPPostfix]
        public static void RestorePermanentStats(AgentModel __instance, WorkerPrimaryStat __state, ref WorkerPrimaryStatBonus __result)
        {
            if (!Active || __instance == null || __state == null) return;
            __instance.primaryStat.hp = __state.hp; __instance.primaryStat.mental = __state.mental;
            __instance.primaryStat.work = __state.work; __instance.primaryStat.battle = __state.battle;
            if (__result != null)
            {
                __result.hp = __state.hp; __result.mental = __state.mental; __result.work = __state.work; __result.battle = __state.battle;
            }
        }

        [HPHelper(typeof(OrdealGenInfo), "GenerateOrdeals"), HPPostfix]
        public static void Ordeals(ref List<OrdealBase> __result)
        { if (Active) { EnergyAndOverload_Patch.BlockOriginOrdeal(ref __result); S1Flow.Trigger("ordeal.schedule", "vanillaRandom=false archivedSchedule=true"); } }
        [HPHelper(typeof(OrdealManager), "InitAvailableFixers"), HPPostfix]
        public static void Fixers() { if (Active) Guard(EnergyAndOverload_Patch.InitFixers); }
        [HPHelper(typeof(CreatureOverloadManager), "OnStageStart"), HPPostfix]
        public static void StageOverload()
        { if (Active) Guard(() => { EnergyAndOverload_Patch.SetQliphothOverloadMax(); RefreshObservationColors(); S1Flow.Trigger("energy.target", "day=" + (PlayerModel.instance.GetDay() + 1) + " target=" + StageTypeInfo.instnace.GetEnergyNeed(PlayerModel.instance.GetDay()) + " formula=vanilla*0.25 overloadGate=false"); }); }
        [HPHelper(typeof(CreatureOverloadManager), "SetQliphothOverloadLevel"), HPPostfix]
        public static void OverloadCount()
        {
            if (!Active) return;
            Guard(() => {
                int before = CreatureOverloadManager.instance.GetPrivateField<int>("qliphothOverloadIsolateNum");
                EnergyAndOverload_Patch.SetOverloadMultiply();
                int count = CreatureOverloadManager.instance.GetPrivateField<int>("qliphothOverloadIsolateNum");
                GameStatusUI.GameStatusUI.Window.energyContorller.SetOverloadIsolateNum(count);
                S1Flow.Trigger("overload.count", "displayLevel=" + CreatureOverloadManager.instance.GetQliphothOverloadLevel() + " native=" + before + " adjusted=" + count);
                DayLoop.Log("overload.preserved", "formula=original-SetOverloadMultiply adjusted=" + count);
            });
        }
        [HPHelper(typeof(CreatureOverloadManager), "ActivateOverload", true), HPPostfix]
        public static void OverloadEvents()
        {
            if (!DailyActive) return;
            Guard(() => {
                DayLoop.Level(CreatureOverloadManager.instance.GetQliphothOverloadLevel());
                Meme_Patch.Meme_OnActivateOverload();
                ShopManager.Level(CreatureOverloadManager.instance.GetQliphothOverloadLevel());
            });
        }
        [HPHelper(typeof(CreatureModel), "ActivateOverload"), HPPrefix]
        public static bool PreventContainmentMelt(CreatureModel __instance, OverloadType overloadType)
        { return !DailyActive || !ModeSafety.IsRogue || DayLoop.AllowBinahBlueOverload(overloadType); }
        [HPHelper(typeof(BinahBoss.BinahOverloadActivation), "OnStart"), HPPrefix]
        public static void PreventBinahRoutineMeltdowns(BinahBoss.BinahOverloadActivation __instance)
        { if (DailyActive && ModeSafety.IsRogue) Guard(() => DayLoop.RemoveBinahRoutineOverloads(__instance)); }
        [HPHelper(typeof(UseSkill), "InitUseSkillAction", typeof(SkillTypeInfo), typeof(AgentModel), typeof(CreatureModel)), HPPostfix]
        public static void WorkSpeed(ref UseSkill __result)
        { if (DailyActive && __result != null && __result.skillTypeInfo != null && __result.skillTypeInfo.id != 5L) __result.workSpeed *= 3f; }
        [HPHelper(typeof(AgentManager), "OnStageStart"), HPPrefix]
        public static bool SafeAgentManagerStageStart(AgentManager __instance)
        {
            if (!ModeSafety.IsRogue || !S1Flow.SessionActive || __instance == null) return true;
            int failed = 0;
            foreach (var agent in new List<AgentModel>(__instance.GetAgentList()))
            {
                try { if (agent != null) agent.OnStageStart(); }
                catch (Exception ex)
                {
                    failed++;
                    Harmony_Patch.LogWarning("[LobotomyRougeLike] agent.stage_start.continued id=" + (agent == null ? -1 : agent.instanceId) + " " + ex.GetType().Name + " " + (ex.Message ?? "").Replace(' ', '_'));
                }
            }
            foreach (var agent in __instance.GetAgentSpareList()) if (agent != null) agent.lastServiceSefira = "0";
            if (failed > 0) S1Flow.Trigger("compat.agent_stage_start.continued", "failed=" + failed);
            return false;
        }
        [HPHelper(typeof(AgentManager), "OnStageRelease"), HPPrefix]
        public static bool SafeAgentManagerRelease(AgentManager __instance)
        {
            if (!ModeSafety.IsRogue || !S1Flow.SessionActive || __instance == null) return true;
            int failed = 0, released = 0;
            foreach (var agent in new List<AgentModel>(__instance.GetAgentList()))
            {
                try
                {
                    if (agent == null) continue;
                    agent.OnStageRelease();
                    released++;
                    if (agent.IsDead())
                    {
                        var sefira = SefiraManager.instance == null ? null : SefiraManager.instance.GetSefira(agent.currentSefira);
                        if (sefira != null) sefira.RemoveAgent(agent);
                        __instance.RemoveAgent(agent.instanceId);
                    }
                }
                catch (Exception ex)
                {
                    failed++;
                    Harmony_Patch.LogWarning("[LobotomyRougeLike] agent.release.continued id=" + (agent == null ? -1 : agent.instanceId) + " " + ex.GetType().Name + " " + (ex.Message ?? "").Replace(' ', '_'));
                }
            }
            if (failed > 0) S1Flow.Trigger("compat.agent_release.continued", "released=" + released + " failed=" + failed);
            return false;
        }
        [HPHelper(typeof(WeaponModel), "GetDummyWeapon"), HPPrefix]
        public static bool SafeDummyWeapon(ref WeaponModel __result)
        {
            if (!ModeSafety.IsRogue) return true;
            try
            {
                var info = EquipmentTypeInfo.GetDummyInfo();
                var model = new WeaponModel { metaInfo = info };
                model.script = new DummyWeapon();
                model.script.SetModel(model);
                __result = model;
                S1Flow.Trigger("compat.dummy_weapon.safe", "id=" + (info == null ? -1 : info.id) + " script=" + (info == null ? "" : info.script));
                return false;
            }
            catch (Exception ex)
            {
                Harmony_Patch.LogWarning("[LobotomyRougeLike] dummy weapon fallback failed " + ex.GetType().Name);
                return true;
            }
        }
        [HPHelper(typeof(CreatureEquipmentMakeInfo), "GetCostAfterUpgrade"), HPPostfix]
        public static void EquipmentCost(ref int __result)
        {
            try
            {
                if (!ModeSafety.IsRogue) return;
                int original = __result;
                __result = Math.Max(0, (int)Math.Ceiling(original * DifficultyRules.EquipmentFactor(DifficultyRules.Current)));
                S1Flow.Trigger("equipment.cost", "base=" + original + " discounted=" + __result);
                S1Flow.Trigger("difficulty.extract", "level=" + DifficultyRules.Current + " base=" + original + " cost=" + __result);
            }
            catch (Exception ex) { S1Flow.Fail(ex); }
        }
        static void ScaleEmployeeDamage(WorkerModel worker, ref DamageInfo dmg)
        {
            if (!Active || worker == null || dmg == null) return;
            float factor = DifficultyRules.DamageFactor(DifficultyRules.Current);
            if (factor == 1f) return;
            dmg = (DamageInfo)damageClone.Invoke(dmg, null); dmg.min *= factor; dmg.max *= factor;
            if (!difficultyDamageLogged) { difficultyDamageLogged = true; S1Flow.Trigger("difficulty.damage", "level=" + DifficultyRules.Current + " factor=" + factor); }
        }
        [HPHelper(typeof(WorkerModel), "TakeDamage", typeof(UnitModel), typeof(DamageInfo)), HPPrefix]
        public static void DifficultyDamage(WorkerModel __instance, ref DamageInfo dmg)
        { try { ScaleEmployeeDamage(__instance, ref dmg); } catch (Exception ex) { S1Flow.Fail(ex); } }
        [HPHelper(typeof(WorkerModel), "TakeDamageWithoutEffect", typeof(UnitModel), typeof(DamageInfo)), HPPrefix]
        public static void DifficultyDamageWithoutEffect(WorkerModel __instance, ref DamageInfo dmg)
        { try { ScaleEmployeeDamage(__instance, ref dmg); } catch (Exception ex) { S1Flow.Fail(ex); } }
        static void ScaleEnemyHealth(CreatureModel creature, string source)
        {
            if (!Active || S1Flow.Restoring || creature == null) return;
            decimal factor = DifficultyRules.HealthFactor(DifficultyRules.Current);
            if (factor == 1m) return;
            int before = creature.baseMaxHp;
            creature.baseMaxHp = (int)Math.Ceiling(before * factor);
            creature.hp *= (float)factor;
            float speed = DifficultyRules.EnemySpeedFactor(DifficultyRules.Current);
            bool speedChanged = speed != 1f && enemySpeedScaled.Add(creature.instanceId);
            if (speedChanged) creature.movementScale *= speed;
            S1Flow.Trigger("difficulty.health", "level=" + DifficultyRules.Current + " source=" + source + " id=" + creature.instanceId + " base=" + before + " max=" + creature.baseMaxHp + " speed=" + (speedChanged ? speed.ToString() : "unchanged"));
        }
        [HPHelper(typeof(CreatureModel), "Escape"), HPPostfix]
        public static void DifficultyEscapeHealth(CreatureModel __instance)
        { try { ScaleEnemyHealth(__instance, "escape"); } catch (Exception ex) { S1Flow.Fail(ex); } }
        [HPHelper(typeof(CreatureModel), "EscapeWithoutIsolateRoom"), HPPostfix]
        public static void DifficultyEscapeHealthWithoutRoom(CreatureModel __instance)
        { try { ScaleEnemyHealth(__instance, "escape-without-room"); } catch (Exception ex) { S1Flow.Fail(ex); } }
        [HPHelper(typeof(OrdealManager), "AddCreature_Mod", typeof(LobotomyBaseMod.LcIdLong), typeof(MapNode), typeof(OrdealBase)), HPPostfix]
        public static void DifficultyOrdealHealth(OrdealCreatureModel __result)
        { try { ScaleEnemyHealth(__result, "ordeal"); } catch (Exception ex) { S1Flow.Fail(ex); } }
        [HPHelper(typeof(SefiraBossManager), "AddCreature", typeof(MapNode), typeof(SefiraBossBase), typeof(string), typeof(string), typeof(long)), HPPostfix]
        public static void DifficultyBossHealth(SefiraBossCreatureModel __result)
        { try { ScaleEnemyHealth(__result, "boss"); } catch (Exception ex) { S1Flow.Fail(ex); } }
        public sealed class ExtractionState
        {
            public CreatureObserveInfoModel info;
            public int boxes;
            public HashSet<long> equipment;
        }
        static ExtractionState ExtractionBefore()
        {
            try
            {
                if (!Active || S1Flow.Restoring || S1Flow.TechnicalError != null) return null;
                var window = CreatureInfoWindow.CurrentWindow;
                if (window == null || window.CurrentModel == null || window.ObserveInfo == null) return null;
                return new ExtractionState { info = window.ObserveInfo, boxes = window.ObserveInfo.cubeNum,
                    equipment = new HashSet<long>(InventoryModel.Instance.GetAllEquipmentList().Select(e => e.instanceId)) };
            }
            catch (Exception ex) { S1Flow.Fail(ex); return null; }
        }
        static void ExtractionAfter(ExtractionState state)
        {
            if (state == null || !Active || S1Flow.Restoring || S1Flow.TechnicalError != null) return;
            try
            {
                var added = InventoryModel.Instance.GetAllEquipmentList().Where(e => e != null && !state.equipment.Contains(e.instanceId)).ToList();
                if (added.Count == 0) return;
                S1Flow.SaveDayLoopChanges();
                S1Flow.Trigger("equipment.extracted", "creature=" + state.info.creatureTypeId + " boxesBefore=" + state.boxes + " boxesAfter=" + state.info.cubeNum + " equipment=" + string.Join(",", added.Select(e => e.metaInfo.id + ":" + e.instanceId).ToArray()));
            }
            catch (Exception ex) { S1Flow.Fail(ex); }
        }
        [HPHelper(typeof(CreatureInfo.CreatureInfoEquipmentRoot), "OnClickArmor"), HPPrefix]
        public static void ExtractionArmorBefore(out ExtractionState __state) { __state = ExtractionBefore(); }
        [HPHelper(typeof(CreatureInfo.CreatureInfoEquipmentRoot), "OnClickArmor"), HPPostfix]
        public static void ExtractionArmorAfter(ExtractionState __state) { ExtractionAfter(__state); }
        [HPHelper(typeof(CreatureInfo.CreatureInfoEquipmentRoot), "OnClickWeapon"), HPPrefix]
        public static void ExtractionWeaponBefore(out ExtractionState __state) { __state = ExtractionBefore(); }
        [HPHelper(typeof(CreatureInfo.CreatureInfoEquipmentRoot), "OnClickWeapon"), HPPostfix]
        public static void ExtractionWeaponAfter(ExtractionState __state) { ExtractionAfter(__state); }
        [HPHelper(typeof(CreatureModel), "AddObservationLevel"), HPPostfix]
        public static void ObservationReward(CreatureModel __instance)
        {
            if (!DailyActive || __instance == null || __instance.GetObservationLevel() != 4 || !observationRewards.Add(__instance.instanceId)) return;
            var risk = __instance.GetRiskLevel();
            int lob = risk == 1 ? 2 : risk == 2 ? 3 : risk == 3 ? 7 : 0;
            if (lob > 0) { MoneyModel.instance.Add(lob); S1Flow.Trigger("observe.reward", "risk=" + risk + " amount=" + lob + " level=4"); }
            int stat = risk == 4 ? 5 : risk == 5 ? 12 : 0;
            if (stat > 0)
            {
                foreach (var agent in AgentManager.instance.GetAgentList().Concat(AgentManager.instance.GetAgentSpareList()).Where(a => a != null && !a.IsDead()))
                {
                    int oldHp = agent.maxHp, oldMental = agent.maxMental;
                    agent.primaryStat.hp += stat; agent.primaryStat.mental += stat; agent.primaryStat.work += stat; agent.primaryStat.battle += stat;
                    agent.hp += agent.maxHp - oldHp; agent.mental += agent.maxMental - oldMental;
                }
                S1Flow.Trigger("observe.reward", "risk=" + risk + " allEmployeeStats=" + stat + " level=4");
            }
        }
        [HPHelper(typeof(FixerOrdeal), "MakeOrdealCreature"), HPPrefix]
        public static void FixedFixer(ref RwbpType type)
        { var forced = DayLoop.ForcedFixerType; if (DailyActive && forced.HasValue) type = forced.Value; }
        [HPHelper(typeof(GlobalBulletManager), "ActivateBullet", typeof(GlobalBulletType), typeof(List<UnitModel>)), HPPrefix]
        public static void ActivateMagicExecution(GlobalBulletManager __instance, GlobalBulletType type, ref List<UnitModel> targets)
        {
            try
            {
                if (!DailyActive || !MissingMemeRuntime.Has(10052) || type != GlobalBulletType.EXCUTE || __instance.currentBullet <= 0 || targets == null) return;
                foreach (var worker in targets.OfType<WorkerModel>())
                {
                    if (worker.HasUnitBuf(UnitBufType.DEATH_ANGEL_BETRAYER)) continue;
                    MissingMemeRuntime.FireFreischutzBullet(worker);
                    S1Flow.Trigger("execution.bullet", "employee=" + worker.instanceId + " animation=freischutz-magic-bullet");
                }
                // Keep the original ammunition, sounds and UI path, but avoid its cached execution delegate.
                targets = new List<UnitModel>();
            }
            catch (Exception ex) { S1Flow.Fail(ex); }
        }
        [HPHelper(typeof(GlobalBulletManager), "ExcuteBullet", typeof(UnitModel)), HPPrefix]
        public static bool ExecutionBullet(UnitModel target)
        {
            if (!DailyActive) return true;
            var worker = target as WorkerModel;
            if (worker == null || worker.HasUnitBuf(UnitBufType.DEATH_ANGEL_BETRAYER)) return true;
            if (MissingMemeRuntime.Has(10052))
            {
                MissingMemeRuntime.FireFreischutzBullet(worker);
                S1Flow.Trigger("execution.bullet", "employee=" + worker.instanceId + " animation=freischutz-magic-bullet");
                return false;
            }
            if (worker.HasUnitBuf(UnitBufType.QUEENBEE_SPORE)) worker.RemoveUnitBuf(worker.GetUnitBufByType(UnitBufType.QUEENBEE_SPORE));
            worker.SetDeadType(DeadType.EXECUTION);
            worker.TakeDamageWithoutEffect(null, new DamageInfo(RwbpType.R, 10000f));
            worker.invincible = false;
            worker.Die();
            S1Flow.Trigger("execution.bullet", "employee=" + worker.instanceId + " animation=native-death");
            return false;
        }
        [HPHelper(typeof(OrdealManager), "OnOrdealEnd"), HPPostfix]
        public static void OrdealReward(OrdealBase ordeal, bool b) { if (DailyActive) Guard(() => DayLoop.OrdealEnded(ordeal, b)); }
        [HPHelper(typeof(CreatureModel), "AddObservationLevel"), HPPostfix]
        public static void ObservationReady(CreatureModel __instance)
        {
            if (!DailyActive || __instance == null || __instance.GetObservationLevel() < 4 || __instance.Unit == null || __instance.Unit.room == null) return;
            if (!counterGuardColors.ContainsKey(__instance)) counterGuardColors[__instance] = __instance.Unit.room.RoomColor;
            __instance.Unit.room.RoomColor = counterGuardsUsed.Contains(__instance.instanceId) ? counterGuardColors[__instance] : Color.green;
        }
        static void RefreshObservationColors()
        {
            foreach (var creature in CreatureManager.instance.GetCreatureList())
                if (creature != null && creature.GetObservationLevel() >= 4 && creature.Unit != null && creature.Unit.room != null)
                { if (!counterGuardColors.ContainsKey(creature)) counterGuardColors[creature] = creature.Unit.room.RoomColor; creature.Unit.room.RoomColor = counterGuardsUsed.Contains(creature.instanceId) ? counterGuardColors[creature] : Color.green; }
        }
        [HPHelper(typeof(CreatureModel), "SubQliphothCounter"), HPPrefix]
        public static bool CounterGuard(CreatureModel __instance)
        {
            if (DayLoop.BypassCounterGuard) return true;
            if (!DailyActive || __instance == null || __instance.qliphothCounter != 1 || __instance.GetObservationLevel() < 4 || counterGuardsUsed.Contains(__instance.instanceId)) return true;
            counterGuardsUsed.Add(__instance.instanceId);
            if (__instance.Unit != null && __instance.Unit.room != null && counterGuardColors.ContainsKey(__instance)) __instance.Unit.room.RoomColor = counterGuardColors[__instance];
            S1Flow.Trigger("s1r03.observation.counter_guard", "creature=" + __instance.instanceId + " observation=4 counter=1 consumed=true oncePerDay=true");
            return false;
        }
        [HPHelper(typeof(GameManager), "FixedUpdate"), HPPostfix]
        public static void EventTimers() { if (DailyActive && GameManager.currentGameManager.ManageStarted && Time.timeScale > 0) Guard(() => DayLoop.Tick(Time.deltaTime)); }
        [HPHelper(typeof(CreatureModel), "Suppressed"), HPPrefix]
        public static void SuppressionBefore(CreatureModel __instance, ref bool __state)
        { try { __state = DailyActive && DayLoop.BeginSuppression(__instance); } catch (Exception ex) { __state = false; S1Flow.Fail(ex); } }
        [HPHelper(typeof(CreatureModel), "Suppressed"), HPPostfix]
        public static void Suppression(CreatureModel __instance, bool __state)
        { if (__state && DailyActive) Guard(() => { DayLoop.Credit("E2", 1, __instance.GetRiskLevel()); DayLoop.TargetSuppressed(__instance); }); }
        [HPHelper(typeof(CreatureModel), "Escape"), HPPostfix]
        public static void Escape(CreatureModel __instance) { if (Active) Guard(() => DayLoop.Escaped(__instance)); }
        [HPHelper(typeof(UseSkill), "FinishWorkSuccessfully"), HPPostfix]
        public static void Work(UseSkill __instance) { if (DailyActive) Guard(() => { DayLoop.Work(__instance); if (__instance != null && __instance.targetCreature != null && __instance.targetCreature.metaInfo != null && __instance.targetCreature.metaInfo.id == 100001) MissingMemeRuntime.RecordOneSinWork(); RefreshObservationColors(); }); }
        [HPHelper(typeof(GameManager), "Update"), HPPostfix]
        public static void InputPump() { if (Active) Guard(FlagCommand.Pump); }
        [HPHelper(typeof(EnergyModel), "AddEnergy"), HPPostfix]
        public static void Energy(float added) { if (DailyActive) Guard(() => DayLoop.Credit("E1", added)); }
        [HPHelper(typeof(CreatureObserveInfoModel), "OnObserveRegion"), HPPrefix]
        public static void ObserveBefore(CreatureObserveInfoModel __instance, string region, ref bool __state)
        { try { ObserveRegion r; __state = DailyActive && __instance.GetRegion(region, out r) && !r.isObserved; } catch (Exception ex) { __state = false; S1Flow.Fail(ex); } }
        [HPHelper(typeof(CreatureObserveInfoModel), "OnObserveRegion"), HPPostfix]
        public static void Observe(CreatureObserveInfoModel __instance, string region, bool __state)
        { if (!__state || !DailyActive) return; Guard(() => { ObserveRegion r; if (__instance.GetRegion(region, out r) && r.isObserved) DayLoop.Credit("E4", 1); }); }
        [HPHelper(typeof(MissionSlot), "Refresh"), HPPrefix]
        public static bool MissionSlot(MissionSlot __instance)
        { try { return !Active || (SpecialRoute.Refresh(__instance) && EnergyAndOverload_Patch.RGRandomEventManager.MissionSlot_Refresh(__instance)); } catch (Exception ex) { S1Flow.Fail(ex); return false; } }
        [HPHelper(typeof(AgentModel), "OnStageEnd"), HPPostfix]
        public static void PanicCleanup() { if (Active) Guard(FlushAgents); }

        [HPHelper(typeof(MoneyModel), "Add"), HPPrefix]
        public static void LobBefore(ref int __state) { __state = MoneyModel.instance.money; }
        [HPHelper(typeof(MoneyModel), "Add"), HPPostfix]
        public static void LobAfter(int __state) { if (Collect) Run.dayLobEarned += Math.Max(0, MoneyModel.instance.money - __state); }
        [HPHelper(typeof(WonderModel), "Add"), HPPrefix]
        public static void WonderBefore(ref int __state) { __state = WonderModel.instance.money; }
        [HPHelper(typeof(WonderModel), "Add"), HPPostfix]
        public static void WonderAfter(int __state) { if (Collect) Run.dayWonderEarned += Math.Max(0, WonderModel.instance.money - __state); }
        [HPHelper(typeof(AgentManager), "AddSpareAgentModel"), HPPostfix]
        public static void AgentAdded(AgentModel __result) { if (Collect && __result != null) pendingAgents.Add(__result); }
        static bool grantingExtraMeme;
        [HPHelper(typeof(MemeManager), "CreateMemeModel"), HPPostfix]
        public static void MemeAdded(MemeModel __result)
        {
            if (__result == null) return;
            if (Collect) Run.dayMemeIds.Add(__result.metaInfo.id);
            if (!ModeSafety.IsRogue || grantingExtraMeme || !MissingMemeRuntime.Has(10050) || __result.metaInfo.id == 10050) return;
            var pool = MemeManager.instance.all_dic.Values.Where(m => m.grade == __result.metaInfo.grade && !m.curse && !m.boss && !m.story_sp && (m.duplicate || !MemeManager.instance.current_list.Any(x => x.metaInfo.id == m.id))).OrderBy(m => m.id).ToList();
            if (pool.Count == 0) return;
            grantingExtraMeme = true;
            try { MemeManager.instance.CreateMemeModel(MissingMemeRuntime.WeightedMemePick(pool.Select(m => m.id).ToList())); }
            finally { grantingExtraMeme = false; }
        }
        [HPHelper(typeof(GameManager), "GetMoneyReward"), HPPrefix]
        public static bool NativeRewardBefore(ref int __result)
        { if (!Active || !Run.dayRewardPaid) return true; __result = 0; S1Flow.Trigger("result.reward_duplicate_blocked", "day=" + Run.runDay); return false; }
        [HPHelper(typeof(GameManager), "GetMoneyReward"), HPPostfix]
        public static void NativeRewardAfter(ref int __result) { if (Active) { __result = 0; Run.dayRewardPaid = true; FlushAgents(); S1Flow.Trigger("result.daily_lob", "amount=0"); } }
        public static void ApplyNativeDayMoney(MoneyModel model, int amount) { if (!Active) model.Add(amount); }
        [HPHelper(typeof(GameManager), "GetMoneyReward"), HPTranspiler]
        public static IEnumerable<CodeInstruction> NativeRewardMoney(IEnumerable<CodeInstruction> instructions)
        {
            var target = typeof(MoneyModel).GetMethod("Add", new[] { typeof(int) });
            var replacement = typeof(LegacyGameplay).GetMethod(nameof(ApplyNativeDayMoney));
            int matches = 0;
            foreach (var code in instructions)
            {
                if ((code.opcode == OpCodes.Call || code.opcode == OpCodes.Callvirt) && Equals(code.operand, target))
                { code.opcode = OpCodes.Call; code.operand = replacement; matches++; }
                yield return code;
            }
            if (matches != 1) throw new InvalidOperationException("Expected one daily LOB reward anchor, found " + matches);
        }
        [HPHelper(typeof(ResultScreen), "OnSuccessManagement"), HPPostfix]
        public static void ResultShown() { if (Active && Run.phase == "RunResult") S1Flow.SuppressNativeResult(); }
        public static void RenderResult()
        {
            // Kept as a compatibility no-op for older callers. The native board is not
            // modified; daily and final result data are rendered by their owning screens.
            if (Collect) FlushAgents();
        }

        // BUG59: filter the completed daily three-choice list, not GetAll. Patching
        // GetAll injected a long[] postfix into a static-data call path that returns
        // a string on this mod set; Mono aborted the process with an IEnumerable<long>
        // assertion during GlobalGameManager.Awake. GetCreatureList is only called by
        // the day-choice UI, after the candidate list is complete.
        [HPHelper(typeof(CreatureSelectUI), "GetCreatureList", typeof(bool)), HPPostfix]
        public static void FilterDailyWhiteNightChoices(CreatureSelectUI __instance)
        {
            if (!Active || S1Flow.Restoring || Run == null || Run.phase != "DayChoice" || Run.choiceStage != "Creature" || __instance == null) return;
            var list = __instance.CurrentCreatures_Mod;
            if (list == null) return;
            int before = list.Count;
            list.RemoveAll(id => id != null && (id.id == 100014L || id.id == 100015L));
            if (before != list.Count)
                S1Flow.Trigger("day.choice.white_excluded", "removed=" + (before - list.Count) + " ids=100014,100015 hokmaOnly=true source=CreatureSelectUI.GetCreatureList");
        }
        [HPHelper(typeof(CreatureSelectUI), "CheckUIActivateCondition"), HPPostfix]
        public static void SelectionAvailable(ref bool __result) { if (Active && Run.phase == "DayChoice") __result = Run.choiceStage == "Creature"; }
        [HPHelper(typeof(CreatureSelectUI), "Init"), HPPrefix]
        public static bool SelectionInit(CreatureSelectUI __instance)
        {
            if (!Active || Run.phase != "DayChoice" || Run.choiceStage == "Creature") return true;
            __instance.RootObject.gameObject.SetActive(false); StorySceneController.instance.InitStory(); return false;
        }
        [HPHelper(typeof(CreatureSelectUI), "OnClickUnit"), HPPrefix]
        public static void SelectionBefore(CreatureSelectUI __instance, ref bool __state)
        { __state = Active && Run.phase == "DayChoice" && Run.choiceStage == "Creature" && __instance.IsInteractable(); }
        [HPHelper(typeof(CreatureSelectUI), "OnClickUnit"), HPPostfix]
        public static void SelectionAfter(bool __state)
        {
            if (!__state) return;
            Guard(() => { Run.choiceStage = "Expand"; Run.world = S1Preset.Capture(); S1Flow.Save(); S1Flow.Trigger("day.choice", "source=CreatureSelectUI.OnClickUnit selected=true waitingSaved=true"); });
        }
        [HPHelper(typeof(StorySceneController), "InitStory"), HPPrefix]
        public static bool Story()
        {
            if (!Active || Run.phase != "DayChoice") return true;
            // DAY36 Binah route: the seven starter departments are already open,
            // so the native expand screen has no selectable department and cannot
            // reach OnClickConfirm. Open Binah during deployment instead, which
            // keeps its rooms, UI and boss binding on the normal native path.
            if (Run.choiceStage == "Expand" && Run.runDay == 6 && SpecialRoute.BinahRoute)
            {
                Guard(() =>
                {
                    if (ExpandUI.instance != null && ExpandUI.instance.gameObject.activeInHierarchy) ExpandUI.instance.gameObject.SetActive(false);
                    StorySceneController.instance.storyUI.Clear();
                    Run.phase = "Deploy"; Run.choiceStage = ""; Run.world = S1Preset.Capture(); S1Flow.Save();
                    S1Flow.Trigger("day.expand_auto", "source=binah-day36 reason=no-expandable-department day=" + Run.runDay);
                    S1Flow.LoadMain("StoryEndScene");
                });
                return false;
            }
            if (Run.choiceStage == "Expand" && !ExpandUI.instance.gameObject.activeInHierarchy) Guard(() => { StorySceneController.instance.storyUI.Clear(); ExpandUI.instance.Init(new ExpandUI.OnOpenEvent(() => { })); S1Flow.Trigger("day.expand_open", "source=native-StoryV2 day=" + Run.runDay); });
            return false;
        }
        [HPHelper(typeof(ExpandUI), "OnClickConfirm"), HPPrefix]
        public static void ExpandBefore(ref bool __state)
        { __state = Active && Run.phase == "DayChoice" && Run.choiceStage == "Expand" && !ExpandUI.instance.GetPrivateField<bool>("_isLoadNextScene"); }
        [HPHelper(typeof(ExpandUI), "OnClickConfirm"), HPPostfix]
        public static void ExpandAfter(bool __state)
        {
            if (!__state) return;
            Guard(() => { Run.phase = "Deploy"; Run.choiceStage = ""; Run.world = S1Preset.Capture(); S1Flow.Save(); S1Flow.Trigger("day.expand", "source=ExpandUI.OnClickConfirm area=" + ExpandUI.instance.SelectedSefira + " day=" + Run.runDay); });
        }
        [HPHelper(typeof(ExpandUI), "OnCalled", true), HPPrefix]
        public static bool ExpansionLoad()
        { if (!Active) return true; Guard(() => S1Flow.LoadMain("StoryEndScene")); return false; }
    }
}
