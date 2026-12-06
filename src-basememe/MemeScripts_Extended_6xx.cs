using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using HPHelper;

namespace NewGameMode
{
    // Provisional scripts for designs not yet present in BaseMeme.txt.
    // XML can reference Meme_<id> after the ID is confirmed.


    [Serializable]
    public sealed class Meme_601 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_602 : MissingMemeScript
    {
        readonly Dictionary<OfficerModel, int> nextType = new Dictionary<OfficerModel, int>();
        public override void OnStageStart() { nextType.Clear(); }
        void Apply(UnitModel actor, DamageInfo dmg)
        {
            if (!ClerkMemeRules.IsClerk(actor)) return;
            var officer = (OfficerModel)actor;
            var special = dmg as RougeLikeDamageInfo;
            if (special != null && special.rougeType != DamageType_RougeLike.NULL) return;
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == model.metaInfo.id).ToList();
            if (copies.Count == 0 || copies[0] != model) return;
            int index;
            nextType.TryGetValue(officer, out index);
            RwbpType[] types = { RwbpType.R, RwbpType.W, RwbpType.B, RwbpType.P };
            dmg.type = types[index];
            nextType[officer] = (index + 1) % types.Length;
            dmg.min *= 1f + copies.Count;
            dmg.max *= 1f + copies.Count;
        }
        public override void WorkerTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg) { Apply(actor, dmg); }
        public override void CreatureTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg) { Apply(actor, dmg); }
    }

    [Serializable]
    public sealed class Meme_603 : MissingMemeScript
    {
        sealed class OfficerStatBuf : UnitStatBuf
        {
            public OfficerStatBuf() : base(float.MaxValue) { duplicateType = BufDuplicateType.UNLIMIT; }
        }
        float timer;
        void Refresh(bool remove = false)
        {
            bool held = !remove && MemeManager.instance.current_list.Any(m => m.metaInfo != null && m.metaInfo.id == 603);
            foreach (var officer in OfficerManager.instance.GetOfficerList())
            {
                if (!ClerkMemeRules.IsClerk(officer)) continue;
                var old = officer.GetUnitBufList().OfType<OfficerStatBuf>().ToArray();
                foreach (var previous in old) officer.RemoveUnitBuf(previous);
                if (!held || officer.IsDead()) continue;
                var buf = new OfficerStatBuf();
                buf.maxHp = 60 - officer.maxHp;
                buf.maxMental = 60 - officer.maxMental;
                buf.movementSpeed = (10f - officer.baseMovement) * 25f - officer.movement;
                officer.AddUnitBuf(buf);
                if (old.Length == 0) { officer.hp = 60f; officer.mental = 60f; }
            }
        }
        public override void OnGet() { base.OnGet(); Refresh(); }
        public override void OnStageStart() { Refresh(); }
        public override void OnRelease() { Refresh(true); }
        public override void OnFixedUpdate() { timer -= Time.deltaTime; if (timer <= 0f) { timer = 1f; Refresh(); } }
        public override void WorkerTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg)
        {
            if (!ClerkMemeRules.IsClerk(victim)) return;
            dmg.min *= .15f;
            dmg.max *= .15f;
        }
    }

    [Serializable]
    public sealed class Meme_604 : MissingMemeScript
    {
        void Apply(UnitModel actor, UnitModel target, DamageInfo dmg)
        {
            if (!ClerkMemeRules.IsClerk(actor) || target == null || Harmony_Patch.customRandom.NextFloat() >= .30f) return;
            var buf = target.GetUnitBufByName("MemeVulnerabilityBuf") as MemeVulnerabilityBuf;
            if (buf == null) { buf = new MemeVulnerabilityBuf(); target.AddUnitBuf(buf); }
            buf.AddLayer(dmg.type);
        }
        public override void WorkerTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg) { Apply(actor, victim, dmg); }
        public override void CreatureTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg) { Apply(actor, victim, dmg); }
    }

    [Serializable]
    public sealed class Meme_605 : MissingMemeScript
    {
        float timer = 15f;
        float pursuitTimer;
        static float targetCacheTimer;
        static readonly List<UnitModel> cachedTargets = new List<UnitModel>();
        static void RefreshTargets()
        {
            cachedTargets.Clear();
            try
            {
                if (CreatureManager.instance != null)
                    foreach (var creature in CreatureManager.instance.GetCreatureList())
                        if (creature != null && creature.IsEscaped()) cachedTargets.Add(creature);
                if (OrdealManager.instance != null)
                    foreach (var creature in OrdealManager.instance.GetOrdealCreatureList())
                        if (creature != null && creature.IsEscaped()) cachedTargets.Add(creature);
                var boss = SefiraBossManager.Instance == null ? null : SefiraBossManager.Instance.CurrentBossBase;
                if (boss != null)
                    foreach (var model in boss.modelList)
                        if (model != null) cachedTargets.Add(model);
            }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] meme605 target cache failed " + ex.GetType().Name); }
        }
        static bool Hostile(OfficerModel officer, UnitModel target)
        { return target != null && target != officer && target.IsAttackTargetable() && (target is SefiraBossCreatureModel || target is OrdealCreatureModel || target is CreatureModel); }
        static List<UnitModel> CachedEnemies()
        {
            return cachedTargets.Where(t => t != null && t.IsAttackTargetable() && t.GetMovableNode() != null && t.GetMovableNode().GetCurrentNode() != null).Distinct().ToList();
        }
        public static void ResetCache() { cachedTargets.Clear(); targetCacheTimer = 0f; }
        public override void OnStageStart() { ResetCache(); }
        public override void OnFixedUpdate()
        {
            targetCacheTimer -= Time.deltaTime;
            if (targetCacheTimer <= 0f) { targetCacheTimer = 2f; RefreshTargets(); }
            pursuitTimer -= Time.deltaTime;
            if (pursuitTimer <= 0f)
            {
                pursuitTimer = 1f;
                foreach (var guard in OfficerManager.instance.GetOfficerList())
                {
                    if (guard == null || guard.IsDead() || guard.CannotControll() || guard.IsPanic()) continue;
                    var command = guard.GetCurrentCommand() as AttackOfficerCommand;
                    if (command != null && command.GetTarget() != null && command.GetTarget().IsAttackTargetable()) continue;
                    var enemy = cachedTargets.FirstOrDefault(t => Hostile(guard, t) && t.GetMovableNode() != null);
                    if (enemy != null) guard.SetAgentCommand(new AttackOfficerCommand(enemy));
                }
            }
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 15f;
            var sefira = SefiraManager.instance.GetOpendSefiraList().OrderBy(s => s.officerList.Count).FirstOrDefault();
            if (sefira == null) return;
            // Compute enemies first. Only create a clerk when there is actually
            // something for it to attack.
            var enemies = CachedEnemies();
            if (enemies.Count == 0) return;
            var officer = OfficerManager.instance.CreateOfficerModel(sefira.indexString);
            if (officer == null) return;
            var target = enemies[Harmony_Patch.customRandom.NextInt(0, enemies.Count)];
            officer.SetCurrentNode(target.GetMovableNode().GetCurrentNode());
            officer.MoveToMovable(target.GetMovableNode());
        }
        public override void OnRelease() { ResetCache(); }
    }

    [Serializable]
    public sealed class Meme_606 : MissingMemeScript
    {
        public override void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            if (!ClerkMemeRules.IsClerk(actor) || dmg == null) return;
            var special = dmg as RougeLikeDamageInfo;
            if (special == null) {
                special = new RougeLikeDamageInfo(RwbpType.R, dmg.min, DamageType_RougeLike.NULL, true);
                special.min = dmg.min; special.max = dmg.max; special.soundInfo = dmg.soundInfo; special.effectInfo = dmg.effectInfo; special.effectInfos = dmg.effectInfos;
                special.param = dmg.param; special.specialDeadSceneName = dmg.specialDeadSceneName; special.specialDeadSceneEnable = dmg.specialDeadSceneEnable;
                dmg = special;
            } else { special.realDmg = true; special.type = RwbpType.R; }
        }
    }
}
