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
    public sealed class Meme_701 : MissingMemeScript
    {
        public override float DamageLimit(UnitModel actor, WorkerModel victim, float original)
        {
            return original > 100f ? 40f : float.PositiveInfinity;
        }
    }
    [Serializable]
    public sealed class Meme_702 : MissingMemeScript
    {
        public override float DamageLimit(UnitModel actor, WorkerModel victim, float original)
        {
            if (victim == null || original <= 0f) return float.PositiveInfinity;
            var damage = MemeDamageContext.Current == null ? null : MemeDamageContext.Current.damage;
            RwbpType type = damage == null ? RwbpType.R : damage.type;
            bool affectsHp = type == RwbpType.R || type == RwbpType.B || type == RwbpType.P || type == RwbpType.N;
            bool affectsMental = type == RwbpType.W || type == RwbpType.B;
            float limit = float.PositiveInfinity;
            if (affectsHp && victim.maxHp > 0 && victim.hp / victim.maxHp < .2f)
            {
                float cap = victim.hp * .04f;
                if (type == RwbpType.P) cap = cap / victim.maxHp * 100f;
                if (original > cap) limit = Math.Min(limit, cap);
            }
            if (affectsMental && victim.maxMental > 0 && victim.mental / victim.maxMental < .2f)
            {
                float cap = victim.mental * .04f;
                if (original > cap) limit = Math.Min(limit, cap);
            }
            return limit;
        }
    }
    [Serializable]
    public sealed class Meme_703 : MissingMemeScript
    {
        float nextHeal;
        public override void OnWorkerTakeDamage_After(float value, UnitModel actor, UnitModel victim, RwbpType type)
        {
            float limited;
            if (Time.time < nextHeal || !MissingMemeRuntime.TryGetLimited(victim, out limited)) return;
            var worker = victim as WorkerModel;
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == 703).ToList();
            if (worker == null || copies.Count == 0 || copies[0] != model) return;
            worker.RecoverHP(limited * copies.Count); worker.RecoverMental(limited * copies.Count); nextHeal = Time.time + 20f;
        }
    }
    [Serializable]
    public sealed class Meme_704 : MissingMemeScript
    {
        public override float DamageLimit(UnitModel actor, WorkerModel victim, float original)
        {
            return original > 40f ? 30f : float.PositiveInfinity;
        }
    }
    [Serializable]
    public sealed class Meme_705 : MissingMemeScript
    {
        public override void OnWorkerTakeDamage_After(float value, UnitModel actor, UnitModel victim, RwbpType type)
        {
            float limit;
            var worker = victim as WorkerModel;
            if (worker == null || !MissingMemeRuntime.TryGetLimited(victim, out limit)) return;
            var counts = Meme_GameDataRead() as Dictionary<long, int>;
            if (counts == null) { counts = new Dictionary<long, int>(); Meme_GameDataSave(counts); }
            int count;
            counts.TryGetValue(worker.instanceId, out count);
            count++;
            if (count >= 10) { count = 0; worker.AddUnitBuf(new MemeLimitShieldBuf()); }
            counts[worker.instanceId] = count;
        }
    }
    [Serializable]
    public sealed class Meme_706 : MissingMemeScript
    {
        float timer;
        static bool active;
        // Per-agent cumulative [hpCut, mentalCut, workGain, battleGain]. Kept
        // outside the serialized meme because the effect is applied by a static
        // helper when permanent stats are rolled.
        static readonly Dictionary<long, int[]> cuts = new Dictionary<long, int[]>();
        static bool AnyCopy()
        {
            return MemeManager.instance != null && MemeManager.instance.current_list.Any(m => m != null && m.metaInfo != null && m.metaInfo.id == 706);
        }
        public override void OnGet()
        {
            base.OnGet();
            var manager = MemeManager.instance;
            int copies = manager.current_list.Count(m => m != null && m.metaInfo != null && m.metaInfo.id == 706);
            if (copies <= 1) { cuts.Clear(); active = true; }
            foreach (var meme in manager.current_list.Where(m => m != model && m.metaInfo != null && m.metaInfo.suit == 7).ToList())
            {
                var pool = manager.all_dic.Values.Where(m => m.grade == meme.metaInfo.grade && m.id != 706 && m.suit != 7 && !m.curse && !m.boss && !m.story_sp && (m.duplicate || !manager.current_list.Any(x => x.metaInfo.id == m.id))).ToList();
                if (pool.Count == 0) { Harmony_Patch.logger.Warn("Meme706 no replacement for instance=" + meme.instanceId); continue; }
                var replacement = manager.CreateMemeModel(pool[Harmony_Patch.customRandom.NextInt(0, pool.Count)].id);
                if (replacement == null || replacement.metaInfo == null || replacement.script == null || !manager.current_list.Contains(replacement))
                {
                    if (replacement != null && replacement.metaInfo != null && manager.current_list.Contains(replacement)) manager.TryRemoveMemeInstance(replacement.instanceId);
                    Harmony_Patch.logger.Error("Meme706 replacement creation failed for instance=" + meme.instanceId);
                    continue;
                }
                if (!manager.TryRemoveMemeInstance(meme.instanceId))
                {
                    manager.TryRemoveMemeInstance(replacement.instanceId);
                    Harmony_Patch.logger.Error("Meme706 replacement removal failed for instance=" + meme.instanceId);
                }
            }
            ApplyStats();
        }
        public static void ApplyAgent(AgentModel agent)
        {
            if (agent == null || !active) return;
            int[] record;
            if (!cuts.TryGetValue(agent.instanceId, out record)) { record = new int[4]; cuts[agent.instanceId] = record; }
            int lost = 0;
            if (agent.primaryStat.hp > 15) { int cut = agent.primaryStat.hp - 15; record[0] += cut; lost += cut; }
            if (agent.primaryStat.mental > 15) { int cut = agent.primaryStat.mental - 15; record[1] += cut; lost += cut; }
            agent.primaryStat.hp = Math.Min(agent.primaryStat.hp, 15); agent.primaryStat.mental = Math.Min(agent.primaryStat.mental, 15);
            if (lost > 0) { int work = lost / 5; record[2] += work; record[3] += lost - work; agent.primaryStat.work += work; agent.primaryStat.battle += lost - work; }
            agent.hp = Math.Min(agent.hp, 15f); agent.mental = Math.Min(agent.mental, 15f);
        }
        static void RestoreAll()
        {
            active = false;
            if (AgentManager.instance == null) { cuts.Clear(); return; }
            var agents = AgentManager.instance.GetAgentList().Concat(AgentManager.instance.GetAgentSpareList())
                .Where(a => a != null).GroupBy(a => a.instanceId).ToDictionary(g => g.Key, g => g.First());
            foreach (var pair in cuts)
            {
                AgentModel agent;
                if (!agents.TryGetValue(pair.Key, out agent)) continue;
                int[] record = pair.Value;
                agent.primaryStat.hp += record[0]; agent.primaryStat.mental += record[1];
                agent.primaryStat.work = Math.Max(0, agent.primaryStat.work - record[2]);
                agent.primaryStat.battle = Math.Max(0, agent.primaryStat.battle - record[3]);
                if (!agent.IsDead())
                {
                    // Restore the current values by the same amount that was cut.
                    // Damage taken while capped remains as the difference from the
                    // restored maximum, so this is not an unconditional full heal.
                    agent.hp = Math.Min(agent.maxHp, agent.hp + record[0]);
                    agent.mental = Math.Min(agent.maxMental, agent.mental + record[1]);
                }
            }
            cuts.Clear();
        }
        void ApplyStats() { if (AgentManager.instance == null) return; foreach (var agent in AgentManager.instance.GetAgentList().Concat(AgentManager.instance.GetAgentSpareList())) ApplyAgent(agent); }
        public override void OnStageStart() { if (!AnyCopy()) return; active = true; ApplyStats(); }
        public override void OnRelease() { if (AnyCopy()) return; RestoreAll(); }
        public override void OnFixedUpdate() { timer -= Time.deltaTime; if (timer <= 0f) { timer = 1f; ApplyStats(); } }
        public override float DamageLimit(UnitModel actor, WorkerModel victim, float original) { return 1f; }
    }
}
