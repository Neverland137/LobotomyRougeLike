using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using CreatureSelect;
using UnityEngine;
using HPHelper;
using Harmony;

namespace NewGameMode
{
    public static class MissingMemeRuntime
    {
        public static bool ForcePause { get; set; }
        public static void AnnounceMeme(string key, params object[] args)
        {
            try
            {
                var template = LocalizeTextDataModel.instance.GetText(key);
                EnergyAndOverload_Patch.AddRougeLikeConversation(args.Length == 0 ? template : string.Format(template, args));
                S1Flow.Trigger("meme.announcement", "key=" + key);
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme announcement " + ex); }
        }
        [ThreadStatic] static HashSet<CreatureModel> chainVisited;
        static readonly Dictionary<WorkerSprite.WorkerSpriteSetter, bool> suitColors = new Dictionary<WorkerSprite.WorkerSpriteSetter, bool>();
        static readonly Dictionary<IsolateFilter, bool> toleranceFilters = new Dictionary<IsolateFilter, bool>();
        static readonly Dictionary<SpriteRenderer, bool> tolerancePassages = new Dictionary<SpriteRenderer, bool>();
        static void HideToleranceFilter(IsolateRoom room)
        {
            var filter = room == null ? null : room.EscapeFilter;
            var renderer = filter == null ? null : filter.spriteRenderer;
            if (renderer == null) return;
            if (!toleranceFilters.ContainsKey(filter)) toleranceFilters.Add(filter, renderer.enabled);
            renderer.enabled = false;
        }
        static bool IsOnePointAgent(AgentModel agent)
        {
            object saved;
            var ids = MemeScriptBase.allMemeGameDataDic.TryGetValue(20000005, out saved) ? saved as List<long> : null;
            return ModeSafety.IsRogue && !S1Flow.Restoring && agent != null && ids != null && ids.Contains(agent.instanceId);
        }

        [HPHelper(typeof(AgentModel), "get_maxHp"), HPPostfix]
        public static void OnePointAgentMaxHp(AgentModel __instance, ref int __result)
        {
            try { if (IsOnePointAgent(__instance)) __result = 1; else if (Has(706)) __result = 15; }
            catch (Exception ex) { Harmony_Patch.logger.Error(ex); }
        }

        [HPHelper(typeof(AgentModel), "get_maxMental"), HPPostfix]
        public static void OnePointAgentMaxMental(AgentModel __instance, ref int __result)
        {
            try { if (IsOnePointAgent(__instance)) __result = 1; else if (Has(706)) __result = 15; }
            catch (Exception ex) { Harmony_Patch.logger.Error(ex); }
        }
        public static int DiceRollCount
        {
            get { object value; return MemeScriptBase.allMemeGameDataDic.TryGetValue(20000001, out value) && value is int ? (int)value : 0; }
            set { MemeScriptBase.allMemeGameDataDic[20000001] = Math.Max(0, value); }
        }
        [HPHelper(typeof(GameManager), "Update", true), HPPostfix]
        public static void DamoclesFrame(GameManager __instance)
        {
            try
            {
                if (__instance.state != GameState.PLAYING || !Has(10050) || S1Flow.Run == null || !S1Flow.Run.attemptInProgress) return;
                if (Harmony_Patch.customRandom.NextFloat() < .00001f)
                {
                    ForceFailure("damocles-frame");
                    return;
                }
                if (Harmony_Patch.customRandom.NextFloat() < .00001f)
                {
                    var pool = MemeManager.instance.all_dic.Values.Where(m => m != null && m.grade == 0 && !m.story_sp && !m.boss && m.CheckRequire()).OrderBy(m => m.id).ToList();
                    if (pool.Count == 0)
                    {
                        S1Flow.Trigger("meme.10050.zero", "definitions=0 skipped=true");
                        return;
                    }
                    var pick = pool[Harmony_Patch.customRandom.NextInt(0, pool.Count)];
                    if (MemeManager.instance.CreateMemeModelExact(pick.id) != null)
                        S1Flow.Trigger("meme.10050.zero", "meme=" + pick.id + " granted=true");
                }
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.10050 " + ex); }
        }
        [HPHelper(typeof(OfficerWeapon), "OnGiveDamage"), HPPostfix]
        public static void OfficerSureHit(UnitModel actor, ref DamageInfo dmg, ref bool __result)
        {
            try
            {
                if (__result || !(actor is OfficerModel) || !Has(605)) return;
                int damage = ResearchDataModel.instance.IsUpgradedAbility("officer_stat") ? 2 : 1;
                dmg = new DamageInfo(RwbpType.R, (float)damage);
                SoundEffectPlayer.PlayOnce("Weapons/officerGun", actor.GetCurrentViewPosition());
                __result = true;
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.605 " + ex); }
        }
        public static void EnergyOverflow(float added)
        {
            if (!Has(10035) || EnergyModel.instance == null || StageTypeInfo.instnace == null || PlayerModel.instance == null) return;
            float need = StageTypeInfo.instnace.GetEnergyNeed(PlayerModel.instance.GetDay());
            float overflow = Math.Max(0f, EnergyModel.instance.GetEnergy() + added - need);
            if (overflow > 0f) WonderModel.instance.Add((int)(overflow / 2f));
        }
        [HPHelper(typeof(OfficerModel), "PanicOfficer", typeof(bool)), HPPrefix]
        public static bool OfficerPanicPrefix(OfficerModel __instance, bool force)
        {
            try { return !Has(601); }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.601 " + ex); return true; }
        }

        [HPHelper(typeof(GameManager), "Pause", true), HPPrefix]
        public static bool PausePrefix()
        {
            try { return ForcePause || (!Has(9901) && !Has(10009)); }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9901 " + ex); return true; }
        }

        [HPHelper(typeof(GameManager), "Pause", true), HPPostfix]
        public static void RecordPause(GameManager __instance)
        {
            try
            {
                if (ModeSafety.IsRogue && S1Flow.Run != null && S1Flow.Run.attemptInProgress && __instance.state == GameState.PAUSE)
                    MemeScriptBase.allMemeGameDataDic[20000002] = 1;
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.10038 " + ex); }
        }

        [HPHelper(typeof(GameManager), "Pause", typeof(PAUSECALL)), HPPrefix]
        public static bool PauseCallerPrefix(PAUSECALL caller)
        {
            try { return ForcePause || (!Has(9901) && !Has(10009)); }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9901 " + ex); return true; }
        }

        [HPHelper(typeof(CreatureModel), "SubQliphothCounter"), HPPrefix]
        public static void ChainQliphothBefore(CreatureModel __instance, out int __state)
        {
            try { __state = __instance == null ? 0 : __instance.qliphothCounter; }
            catch (Exception ex) { __state = 0; Harmony_Patch.LogError("[LobotomyRougeLike] meme.9903 " + ex); }
        }

        [HPHelper(typeof(CreatureModel), "SubQliphothCounter"), HPPostfix]
        public static void ChainQliphoth(CreatureModel __instance, int __state)
        {
            try
            {
                if (!Has(9903) || __instance == null || __state <= 0 || __instance.qliphothCounter != 0) return;
                bool root = chainVisited == null;
                if (root) chainVisited = new HashSet<CreatureModel>();
                if (!chainVisited.Add(__instance)) return;
                try
                {
                    var candidates = CreatureManager.instance.GetCreatureList().Where(c => c != null && c != __instance && c.qliphothCounter > 0).ToList();
                    if (candidates.Count > 0) candidates[Harmony_Patch.customRandom.NextInt(0, candidates.Count)].SubQliphothCounter();
                }
                finally { if (root) chainVisited = null; }
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9903 " + ex); }
        }

        [HPHelper(typeof(UnitMouseEventTarget), "OnSelect"), HPPostfix]
        public static void EscapedCreatureClick(UnitMouseEventTarget __instance)
        {
            try
            {
                if (!Has(10047) || __instance == null || Time.timeScale <= 0f) return; // 暂停中不结算点击伤害
                var creature = __instance.GetCommandTargetModel() as CreatureModel;
                if (creature != null) creature.TakeDamage(null, new DamageInfo(RwbpType.N, 1f));
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.10047 " + ex); }
        }

        [HPHelper(typeof(CreatureUnit), "OnClickByRoom", typeof(UnityEngine.EventSystems.PointerEventData)), HPPostfix]
        public static void ContainedCreatureClick(CreatureUnit __instance)
        {
            try
            {
                if (!Has(10047) || __instance == null || __instance.model == null || __instance.model.IsEscaped() || Time.timeScale <= 0f) return; // 暂停中不结算点击伤害
                __instance.model.TakeDamage(null, new DamageInfo(RwbpType.N, 1f));
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.10047 " + ex); }
        }

        [HPHelper(typeof(Notice), "Send", typeof(string), typeof(object[])), HPPrefix]
        public static void GarbleSystemNotice(string notice, object[] param)
        {
            try
            {
                if (!Has(9905) || param == null || param.Length == 0 || (notice != "AddSystemLog" && notice != "AddNarrationLog")) return;
                for (int i = 0; i < param.Length; i++)
                    if (param[i] is string text) param[i] = Garbled(text);
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9905 " + ex); }
        }

        static string Garbled(string text)
        { return new string(text.Select(c => char.IsWhiteSpace(c) ? c : '█').ToArray()); }

        [HPHelper(typeof(LoggingScript), "MakeText", typeof(string)), HPPrefix]
        public static void GarbleWorkLog(LoggingScript __instance, ref string context)
        {
            try
            {
                if (Has(9905) && __instance != null && context != null &&
                    (__instance.GetComponent<WorkLogScript>() != null || __instance.GetComponentInParent<NarrationLoggerUI>() != null)) context = Garbled(context);
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9905 " + ex); }
        }

        [HPHelper(typeof(SefiraConversationController), "UpdateConversation", typeof(Sprite), typeof(Color), typeof(string)), HPPrefix]
        public static void GarbleMinisterNotice(Sprite s, ref string d)
        {
            try
            {
                if (Has(9905) && d != null && (CharacterResourceDataModel.instance == null || s != CharacterResourceDataModel.instance.GetPortrait("Rabbit"))) d = Garbled(d);
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9905 " + ex); }
        }

        public static void PersistYesodSuppression(YesodBossBase __instance)
        {
            if (!Has(9907) || __instance == null) return;
            foreach (var field in new[] { "pixelisation", "glitch3" })
            {
                var value = typeof(YesodBossBase).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(__instance) as Behaviour;
                if (value != null) value.enabled = true;
            }
        }

        [HPHelper(typeof(Sefira), "OnEscapeCreature", typeof(CreatureModel)), HPPostfix]
        public static void HideEscapeRed(Sefira __instance, CreatureModel target)
        {
            try { if (Has(9910) && target != null && target.Unit != null) HideToleranceFilter(target.Unit.room); }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9910 " + ex); }
        }

        [HPHelper(typeof(IsolateRoom), "OnEscape", true), HPPostfix]
        public static void HideEscapedRoomFilter(IsolateRoom __instance)
        {
            try { if (Has(9910)) HideToleranceFilter(__instance); }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9910 room filter " + ex); }
        }

        [HPHelper(typeof(CreatureUnit), "Update", true), HPPostfix]
        public static void HideEscapedHealthBar(CreatureUnit __instance)
        {
            try { if (Has(9910) && __instance != null && __instance.model != null && __instance.model.IsEscaped() && __instance.escapeUIRoot != null) __instance.escapeUIRoot.SetActive(false); }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9910 health bar " + ex); }
        }

        [HPHelper(typeof(PassageWayObject), "Update", true), HPPostfix]
        public static void HideTolerancePassage(PassageWayObject __instance)
        {
            try {
                var renderer = __instance == null ? null : __instance.EscapeFrame;
                if (!Has(9910) || renderer == null) return;
                if (!tolerancePassages.ContainsKey(renderer)) tolerancePassages.Add(renderer, renderer.enabled);
                renderer.enabled = false;
            } catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9910 passage " + ex); }
        }

        public static void RefreshToleranceRooms(bool hide)
        {
            if (!hide)
            {
                foreach (var pair in toleranceFilters) if (pair.Key != null && pair.Key.spriteRenderer != null) pair.Key.spriteRenderer.enabled = pair.Value;
                toleranceFilters.Clear();
                foreach (var pair in tolerancePassages) if (pair.Key != null) pair.Key.enabled = pair.Value;
                tolerancePassages.Clear();
                return;
            }
            if (CreatureManager.instance == null) return;
            foreach (var creature in CreatureManager.instance.GetCreatureList())
                if (creature != null && creature.IsEscaped() && creature.Unit != null) HideToleranceFilter(creature.Unit.room);
        }

        [HPHelper(typeof(IsolateRoom), "OnChangeProbReduction", true), HPPostfix]
        public static void ShowBlackoutReduction(IsolateRoom __instance)
        {
            try
            {
                var creature = __instance == null || __instance.TargetUnit == null ? null : __instance.TargetUnit.model;
                if (creature == null || creature.sefira == null || !MemeManager.instance.current_list.Any(m => m.metaInfo != null && m.metaInfo.id == 9912 && m.script.CreatureWorkProbBonus(creature) < 0f)) return;
                float original = creature.sefira.agentDeadPenaltyActivated ? 50f : 0f;
                original += creature.ProbReductionValue > 0 ? creature.ProbReductionValue : creature.GetRedusedWorkProbByCounter();
                float total = original + 50f;
                if (__instance.probReductionUI != null) __instance.probReductionUI.SetBool("Enable", true);
                if (__instance.probReductionText != null) __instance.probReductionText.text = string.Format("-{0}%", total);
                if (__instance.TooltipReduceProb != null)
                {
                    __instance.TooltipReduceProb.gameObject.SetActive(true);
                    __instance.TooltipReduceProb.SetDynamicTooltip(string.Format(LocalizeTextDataModel.instance.GetText(__instance.TooltipReduceProb.ID), total));
                }
                S1Flow.Trigger("meme.9912.work_ui", "creature=" + creature.instanceId + " reduction=" + total);
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9912 work UI " + ex); }
        }

        public static void RefreshBlackoutReductionUI()
        {
            foreach (var creature in CreatureManager.instance.GetCreatureList())
                if (creature != null && creature.Unit != null && creature.Unit.room != null) creature.Unit.room.OnChangeProbReduction();
        }

        [HPHelper(typeof(AgentModel), "Suppress", typeof(UnitModel), typeof(bool)), HPPrefix]
        public static bool DisableAutoSuppress(bool isAuto)
        {
            try { return !(Has(9910) && isAuto); }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9910 " + ex); return true; }
        }

        public static int RaiseHorrorLevel(int level, UnitModel target)
        {
            try { var creature = target as CreatureModel; if (creature != null && S1Flow.SessionActive && Has(9913) && (creature.metaInfo.id == 100015L || creature.script is CensoredCreatureBase)) { int raised = Math.Min(6, level + 3); S1Flow.Trigger("meme.9913.fear", "creature=" + creature.metaInfo.id + " native=" + level + " result=" + raised); return raised; } }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9913 " + ex); }
            return level;
        }

        public static int RaiseCreatureFear(int level, UnitModel target)
        {
            try { var creature = target as CreatureModel; if (creature != null && S1Flow.SessionActive && Has(9913)) return level + 3; }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9913 " + ex); }
            return level;
        }

        [HPHelper(typeof(AgentModel), "HorrorDamage", typeof(UnitModel)), HPTranspiler]
        public static IEnumerable<CodeInstruction> RaiseHorrorOnly(IEnumerable<CodeInstruction> instructions)
        {
            var codes = instructions.ToList();
            var risk = typeof(UnitModel).GetMethod("GetRiskLevel", Type.EmptyTypes);
            int riskIndex = codes.FindIndex(c => c.opcode == OpCodes.Callvirt && Equals(c.operand, risk));
            var encounter = typeof(InGameUI.AgentUI).GetMethod("EncounterActivate", new[] { typeof(int) });
            int index = codes.FindIndex(c => c.opcode == OpCodes.Callvirt && Equals(c.operand, encounter));
            if (riskIndex < 0 || codes.Count(c => c.opcode == OpCodes.Callvirt && Equals(c.operand, risk)) != 1 || index < 1 || codes[index - 1].opcode != OpCodes.Ldloc_1 || codes.Count(c => c.opcode == OpCodes.Callvirt && Equals(c.operand, encounter)) != 1)
            {
                Harmony_Patch.LogError("[LobotomyRougeLike] meme.9913 horror anchor missing");
                return codes;
            }
            codes.InsertRange(index, new[] {
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Call, typeof(MissingMemeRuntime).GetMethod("RaiseHorrorLevel")),
                new CodeInstruction(OpCodes.Dup),
                new CodeInstruction(OpCodes.Stloc_1)
            });
            codes.InsertRange(riskIndex + 1, new[] {
                new CodeInstruction(OpCodes.Ldarg_1),
                new CodeInstruction(OpCodes.Call, typeof(MissingMemeRuntime).GetMethod("RaiseCreatureFear"))
            });
            return codes;
        }

        [HPHelper(typeof(PanicOpenIsolate), "TryOpen"), HPPrefix]
        public static void JusticePanicDoorBefore(PanicOpenIsolate __instance, out int __state)
        {
            __state = 0;
            try
            {
                if (!Has(9914) || __instance == null) return;
                var target = typeof(PanicOpenIsolate).GetField("_currentOpenTargetCreature", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(__instance) as CreatureModel;
                if (target != null && !target.IsEscaped()) __state = target.qliphothCounter;
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9914 " + ex); }
        }

        [HPHelper(typeof(PanicOpenIsolate), "TryOpen"), HPPostfix]
        public static void JusticePanicDoorAfter(PanicOpenIsolate __instance, int __state)
        {
            try
            {
                if (__state <= 0 || !Has(9914) || __instance == null) return;
                var target = typeof(PanicOpenIsolate).GetField("_currentOpenTargetCreature", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(__instance) as CreatureModel;
                if (target != null && !target.IsEscaped() && target.qliphothCounter == __state) target.SubQliphothCounter();
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9914 " + ex); }
        }

        public static void RedeemNextCreature(CreatureSelectUI __instance, CreatureSelect.CreatureSelectUnit unit)
        {
            if (!Has(401) || __instance == null || unit == null || unit._creatureIdMod.id == 100001) return;
            if (CreatureManager.instance.GetCreatureList().Any(c => c != null && c.metadataId == 100001)) return;
            if (__instance.CurrentCreatures_Mod == null || !__instance.CurrentCreatures_Mod.Any(id => id != null && id.id == 100001)) return;
            unit._creatureIdMod = new LobotomyBaseMod.LcIdLong(100001L);
            Harmony_Patch.logger.Info("Meme78 forced next creature id=100001");
        }

        public static void BoostConfessionEquipment(CreatureEquipmentMakeInfo __instance, ref float __result)
        {
            if (!Has(401) || __instance == null || __instance.equipTypeInfo == null || __instance.equipTypeInfo.type != EquipmentTypeInfo.EquipmentType.SPECIAL) return;
            var creature = CreatureManager.instance.GetCreatureList().FirstOrDefault(c => c != null && c.metaInfo != null && c.metaInfo.equipMakeInfos != null && c.metaInfo.equipMakeInfos.Contains(__instance));
            if (creature == null || creature.metadataId != 100001) return;
            __result = Math.Min(1f, __result + .25f);
        }

        public static bool Has(int id)
        {
            return ModeSafety.IsRogue && MemeManager.instance != null && MemeManager.instance.current_list.Any(m => m != null && m.metaInfo != null && m.metaInfo.id == id);
        }

        public static void ApplySuitArmor(WorkerModel worker)
        {
            if (!Has(9918) || worker == null || worker.Equipment == null || worker.Equipment.armor == null) return;
            var unit = worker.GetWorkerUnit();
            var setter = unit == null ? null : unit.spriteSetter as WorkerSprite.WorkerSpriteSetter;
            if (setter == null || setter.Model == null || setter.Model.spriteData == null) return;
            if (!suitColors.ContainsKey(setter)) suitColors.Add(setter, setter.Model.spriteData.SetArmorColor);
            WorkerSpriteManager.instance.GetAgentArmor(ref setter.Model.spriteData);
            setter.UpdateArmorSpriteSet(); setter.ArmorApply();
        }

        [HPHelper(typeof(AgentUnit), "OnChangeArmor"), HPPostfix]
        public static void SuitAfterArmorChange(AgentUnit __instance)
        {
            try { if (__instance != null) ApplySuitArmor(__instance.model); }
            catch (Exception ex) { Harmony_Patch.logger.Error(ex); }
        }

        public static void ApplySuitArmorTextures()
        {
            if (!Has(9918)) return;
            foreach (var worker in AgentManager.instance.GetAgentList().Cast<WorkerModel>().Concat(OfficerManager.instance.GetOfficerList().Cast<WorkerModel>()))
                ApplySuitArmor(worker);
        }

        public static void RestoreSuitArmorTextures()
        {
            foreach (var pair in suitColors.ToArray())
            {
                var setter = pair.Key;
                if (setter == null || setter.Model == null || setter.Model.spriteData == null) continue;
                var armor = setter.Model.Equipment == null ? null : setter.Model.Equipment.armor;
                if (armor != null && armor.metaInfo != null)
                {
                    var id = EquipmentTypeInfo.GetLcId(armor.metaInfo);
                    setter.ArmorEquip_Mod(new LobotomyBaseMod.LcId(id.packageId, armor.metaInfo.armorId));
                }
                setter.Model.spriteData.SetArmorColor = pair.Value;
                setter.UpdateArmorSpriteSet(); setter.ArmorApply();
            }
            suitColors.Clear();
        }

        public static int ReadInt(MemeScriptBase script, int fallback = 0)
        {
            var value = script.Meme_GameDataRead();
            return value is int ? (int)value : fallback;
        }

        public static void WriteInt(MemeScriptBase script, int value)
        {
            script.Meme_GameDataSave(value);
        }

        public static void MarkLimited(UnitModel victim, float amount)
        {
            var state = MemeDamageContext.Current;
            if (state == null || state.victim != victim) return;
            if (!state.limited || amount < state.limit) { state.limited = true; state.limit = amount; }
        }
        public static bool TryGetLimited(UnitModel victim, out float amount)
        {
            var state = MemeDamageContext.Current;
            amount = state == null ? 0f : state.limit;
            return state != null && state.victim == victim && state.limited;
        }

        [HPHelper(typeof(DamageInfo), "GetDamageWithDefenseInfo", typeof(DefenseInfo)), HPPrefix]
        public static bool TrueDamageWithoutResistance(DamageInfo __instance, DefenseInfo defense, ref float __result)
        {
            try
            {
                var state = MemeDamageContext.Current;
                var special = state == null ? null : state.damage as RougeLikeDamageInfo;
                if (!ModeSafety.IsRogue || state == null) return true;
                bool trueDamage = special != null && special.realDmg;
                bool needsRaw = Has(102) && RougeLikeDamageInfo.CanTrigger(state.damage, DamageType_RougeLike.ADDITIONAL);
                if (!trueDamage && !needsRaw) return true;
                float raw = __instance.GetDamage(); state.raw = raw; state.hasRaw = true;
                __result = raw * (trueDamage ? 1f : defense.GetMultiplier(__instance.type));
                return false;
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] true damage defense failed " + ex); return true; }
        }

        public static int Roll(CustomRandom random, int sides)
        {
            return random.NextInt(1, sides + 1);
        }

        public static int RollBiased(CustomRandom random, int sides, int highStart, float highBonus)
        {
            float high = Mathf.Clamp((sides - highStart + 1) / (float)sides + highBonus, 0f, 1f);
            if (random.NextFloat() >= high) return random.NextInt(1, highStart);
            return random.NextInt(highStart, sides + 1);
        }

        public static int WeightedMemePick(IList<int> ids)
        {
            if (ids == null || ids.Count == 0) return -1;
            if (!Has(10029)) return ids[Harmony_Patch.customRandom.NextInt(0, ids.Count)];
            var suitCounts = MemeManager.instance.current_list.Where(m => m.metaInfo != null && m.metaInfo.suit > 0)
                .GroupBy(m => m.metaInfo.suit).ToDictionary(g => g.Key, g => g.Count());
            var weighted = ids.Select(id =>
            {
                var info = MemeManager.GetMemeInfo(id);
                var weight = 1;
                if (info != null && suitCounts.ContainsKey(info.suit)) weight += suitCounts[info.suit] * 2;
                return new { id, weight };
            }).ToList();
            var total = weighted.Sum(x => x.weight);
            var draw = Harmony_Patch.customRandom.NextInt(0, total);
            foreach (var item in weighted)
            {
                if (draw < item.weight) return item.id;
                draw -= item.weight;
            }
            return weighted[weighted.Count - 1].id;
        }

        public static int AwardGradeShift()
        {
            if (!Has(502)) return 0;
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == 502).ToList();
            int roll = copies.Count == 0 ? 0 : ReadInt(copies[0].script);
            if (roll == 2 || roll == 3) return -copies.Count;
            if (roll == 4 || roll == 5) return copies.Count;
            return 0;
        }

        public static bool AwardAsCurse()
        {
            if (!Has(502)) return false;
            var script = MemeManager.instance.current_list.FirstOrDefault(m => m.metaInfo.id == 502).script;
            return script != null && ReadInt(script) == 1;
        }

        public static int ResolveDiceMeme(int id)
        {
            if (!ModeSafety.IsRogue || S1Flow.Restoring || S1Flow.Run == null || !S1Flow.Run.attemptInProgress || !Has(502)) return id;
            MemeInfo original;
            if (!MemeManager.instance.all_dic.TryGetValue(id, out original) || original.story_sp || original.boss || original.grade < 1 || original.grade > 3) return id;
            bool curse = AwardAsCurse();
            int grade = curse ? original.grade : Mathf.Clamp(original.grade + AwardGradeShift(), 1, 3);
            bool desiredCurse = curse || original.curse;
            if (grade == original.grade && desiredCurse == original.curse) return id;
            var pool = MemeManager.instance.all_dic.Values.Where(m => m.grade == grade && m.curse == desiredCurse && !m.story_sp && !m.boss && m.CheckRequire() && (m.duplicate || !MemeManager.instance.current_list.Any(x => x.metaInfo.id == m.id))).OrderBy(m => m.id).ToList();
            if (pool.Count == 0) { Harmony_Patch.logger.Warn("Meme 502 has no legal replacement for id=" + id + " grade=" + grade + " curse=" + desiredCurse); return id; }
            int chosen = WeightedMemePick(pool.Select(m => m.id).ToList());
            S1Flow.Trigger("meme.502.grant", "source=" + id + " result=" + chosen + " grade=" + grade + " curse=" + desiredCurse);
            return chosen;
        }

        public static bool ForceGradeTwo()
        {
            return Has(505) && Harmony_Patch.customRandom.NextFloat() < .99f;
        }

        public static void ReplaceAllMemes()
        {
            if (MemeManager.instance == null) return;
            var old = MemeManager.instance.current_list.ToList();
            int replaced = 0;
            foreach (var meme in old)
            {
                if (!MemeManager.instance.current_list.Contains(meme)) continue;
                var pool = MemeManager.instance.all_dic.Values.Where(m => m.grade == meme.metaInfo.grade && m.curse == meme.metaInfo.curse && m.id != 10049 && !m.story_sp && !m.boss && m.CheckRequire() && (m.duplicate || !MemeManager.instance.current_list.Any(x => x.metaInfo.id == m.id))).OrderBy(m => m.id).ToList();
                if (pool.Count == 0) { Harmony_Patch.LogWarning("[LobotomyRougeLike] meme.10049 no eligible replacement id=" + meme.metaInfo.id); continue; }
                int chosen = WeightedMemePick(pool.Select(m => m.id).ToList());
                var info = pool.First(m => m.id == chosen);
                var replacement = MemeManager.instance.CreateMemeModelExact(info.id);
                if (replacement == null || replacement.script == null || !MemeManager.instance.current_list.Contains(replacement)) break;
                if (!MemeManager.instance.TryRemoveMemeInstance(meme.instanceId))
                {
                    MemeManager.instance.TryRemoveMemeInstance(replacement.instanceId);
                    break;
                }
                replaced++;
            }
            S1Flow.Trigger("meme.10049", "requested=" + old.Count + " replaced=" + replaced);
        }

        public static void ReplaceAllEquipment()
        {
            var old = InventoryModel.Instance.GetAllEquipmentList().ToList();
            int replaced = 0;
            foreach (var equipment in old)
            {
                if (!InventoryModel.Instance.GetAllEquipmentList().Contains(equipment)) continue;
                var pool = S1PresetPools.GetAllEquipmentidList().Where(id => EquipmentTypeList.instance.GetData(id) != null && InventoryModel.Instance.CheckEquipmentCount(id)).ToList();
                if (pool.Count == 0) break;
                var replacement = InventoryModel.Instance.CreateEquipment(pool[Harmony_Patch.customRandom.NextInt(0, pool.Count)]);
                if (replacement == null || !InventoryModel.Instance.GetAllEquipmentList().Contains(replacement)) break;
                InventoryModel.Instance.RemoveEquipment(equipment);
                if (InventoryModel.Instance.GetAllEquipmentList().Contains(equipment)) { InventoryModel.Instance.RemoveEquipment(replacement); break; }
                replaced++;
            }
            S1Flow.Trigger("meme.10048", "requested=" + old.Count + " replaced=" + replaced);
        }

        public static void ReplaceConfessionWithParadise()
        {
            var paradise = S1PresetPools.GetAllEquipmentidList().Where(id => EquipmentTypeList.instance.GetData(id) != null && ((EquipmentTypeList.instance.GetData(id).Name ?? string.Empty).IndexOf("失乐园", StringComparison.OrdinalIgnoreCase) >= 0 || (EquipmentTypeList.instance.GetData(id).Name ?? string.Empty).IndexOf("paradise lost", StringComparison.OrdinalIgnoreCase) >= 0)).ToList();
            if (paradise.Count == 0) return;
            foreach (var item in InventoryModel.Instance.GetAllEquipmentList().ToList())
            {
                var info = item == null ? null : item.metaInfo;
                if (info == null || (info.Name ?? string.Empty).IndexOf("忏悔", StringComparison.OrdinalIgnoreCase) < 0 && (info.Name ?? string.Empty).IndexOf("confession", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var replacement = paradise.FirstOrDefault(id => EquipmentTypeList.instance.GetData(id).type == info.type);
                if (replacement == 0) replacement = paradise[0];
                InventoryModel.Instance.RemoveEquipment(item);
                InventoryModel.Instance.CreateEquipment(replacement);
            }
        }

        public static void ReplaceWithRandomGradeFour(MemeModel meme)
        {
            if (meme == null || MemeManager.instance == null) return;
            var pool = MemeManager.instance.all_dic.Values.Where(m => m.grade == 4 && !m.curse && !m.boss && !m.story_sp && (m.duplicate || !MemeManager.instance.current_list.Any(x => x.metaInfo.id == m.id))).OrderBy(m => m.id).ToList();
            if (pool.Count == 0) return;
            MemeManager.instance.TryRemoveMemeInstance(meme.instanceId);
            MemeManager.instance.CreateMemeModel(pool[Harmony_Patch.customRandom.NextInt(0, pool.Count)].id);
        }

        public static void ForceFailure(string reason)
        {
            if (S1Flow.Run == null || !S1Flow.Run.attemptInProgress) return;
            try
            {
                S1Flow.Run.attemptInProgress = false;
                S1Flow.Run.success = false;
                S1Flow.Run.phase = "RunResult";
                S1Flow.Run.failureReason = reason;
                Time.timeScale = 0;
                S1Flow.Run.world = S1Preset.Capture();
                S1Flow.Save();
                S1Flow.EndCurrentAttempt();
                S1Flow.CleanupBoss();
                S1Flow.SettleFinal();
                S1Flow.Trigger("meme.failure", "reason=" + reason + " stopped=true settled=true");
                S1Flow.OpenRunResult();
            }
            catch (Exception ex) { S1Flow.Fail(ex); }
        }

        public static void FireFreischutzBullet(UnitModel target)
        {
            var creature = CreatureManager.instance == null ? null : CreatureManager.instance.GetCreatureList().FirstOrDefault(c => c != null && c.metaInfo != null && c.metaInfo.id == 100103);
            var prefab = Resources.Load<GameObject>("Prefabs/Unit/ETC/FreischutzMagic/FreischutzBulletPrefab");
            if (target == null || prefab == null)
            {
                Harmony_Patch.LogError("[LobotomyRougeLike] meme.10052 magic bullet prefab or target missing");
                return;
            }
            var bulletObject = UnityEngine.Object.Instantiate(prefab);
            bulletObject.transform.position = target.GetCurrentViewPosition() + Vector3.left * 8f;
            var bullet = bulletObject.GetComponent<FreischutzBullet>();
            if (bullet == null) { UnityEngine.Object.Destroy(bulletObject); Harmony_Patch.LogError("[LobotomyRougeLike] meme.10052 magic bullet component missing"); return; }
            bullet.Model = creature;
            S1Flow.Trigger("meme128.magic_bullet", "source=execution prefab=FreischutzBullet damage=collision");
        }

        public static void RecordOneSinWork()
        {
            if (!Has(402) && !Has(403)) return;
            foreach (var meme in MemeManager.instance.current_list.Where(m => m.metaInfo.id == 402 || m.metaInfo.id == 403))
            {
                int raw = ReadInt(meme.script);
                int stacks = meme.metaInfo.id == 403 ? raw / 1000 : 0;
                int count = (meme.metaInfo.id == 403 ? raw % 1000 : raw) + 1;
                if (count >= 13)
                {
                    count = 0;
                    if (meme.metaInfo.id == 402)
                    {
                        foreach (var agent in AgentManager.instance.GetAgentList().Where(HasConfessionEquipment))
                        {
                            var buf = new UnitStatBuf(float.MaxValue);
                            buf.maxHp = 5;
                            buf.maxMental = 5;
                            agent.AddUnitBuf(buf);
                        }
                    }
                    else
                    {
                        stacks++;
                    }
                }
                WriteInt(meme.script, stacks * 1000 + count);
            }
        }

        static bool HasConfessionEquipment(AgentModel agent)
        {
            if (agent == null) return false;
            foreach (int id in S1PresetPools.GetAllEquipmentidList())
            {
                var data = EquipmentTypeList.instance.GetData(id);
                if (data == null) continue;
                string name = data.Name ?? string.Empty;
                if ((name.IndexOf("忏悔", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("confession", StringComparison.OrdinalIgnoreCase) >= 0) && agent.HasEquipment(id)) return true;
            }
            return false;
        }
    }
}
