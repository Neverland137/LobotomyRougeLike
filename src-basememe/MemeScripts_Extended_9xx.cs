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

    [Serializable] public sealed class Meme_901 : MissingMemeScript
    {
        void Apply(float value, UnitModel actor)
        {
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == 901).ToList();
            if (copies.Count > 0 && copies[0] == model) MemePermanentStats.Accumulate(this, actor as AgentModel, value, copies.Count, 50f);
        }
        public override void OnGiveDamageAfter(UnitModel actor, UnitModel victim, DamageInfo dmg) { Apply(dmg == null ? 0f : dmg.GetDamage(), actor); }
    }
    [Serializable] public sealed class Meme_902 : MissingMemeScript
    {
        public override void OnWorkerTakeDamage_After(float value, UnitModel actor, UnitModel victim, RwbpType type)
        {
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == 902).ToList();
            if (copies.Count > 0 && copies[0] == model) MemePermanentStats.Accumulate(this, victim as AgentModel, value, copies.Count, 10f);
        }
    }
    [Serializable] public sealed class Meme_903 : MissingMemeScript
    {
        float timer;
        public static void RedistributeAgent(AgentModel agent)
        {
            if (agent == null) return;
            int excess = Math.Max(0, agent.primaryStat.work - 130);
            agent.primaryStat.work = Math.Min(130, agent.primaryStat.work);
            agent.primaryStat.hp += excess / 3;
            agent.primaryStat.mental += excess / 3;
            agent.primaryStat.battle += excess - (excess / 3) * 2;
        }
        void Redistribute()
        {
            foreach (var agent in AgentManager.instance.GetAgentList()) RedistributeAgent(agent);
        }
        public override void OnGet() { base.OnGet(); Redistribute(); }
        public override void OnStageStart() { Redistribute(); }
        public override void OnFixedUpdate() { timer -= Time.deltaTime; if (timer <= 0f) { timer = 1f; Redistribute(); } }
    }
    [Serializable] public sealed class Meme_904 : MissingMemeScript
    {
        public override void OnGet()
        {
            base.OnGet();
            if (MissingMemeRuntime.ReadInt(this) != 0) return;
            foreach (var agent in AgentManager.instance.GetAgentList()) { agent.primaryStat.hp *= 2; agent.primaryStat.mental *= 2; }
            MissingMemeRuntime.WriteInt(this, 1);
        }
    }
    [Serializable] public sealed class Meme_905 : MissingMemeScript
    {
        public override void OnStageRelease() { int amount = MemeManager.instance.current_list.Count * 3; foreach (var agent in AgentManager.instance.GetAgentList().Where(a => a != null && !a.IsDead())) { agent.primaryStat.hp += amount; agent.primaryStat.mental += amount; agent.primaryStat.work += amount; agent.primaryStat.battle += amount; } }
    }
    [Serializable] public sealed class Meme_906 : MissingMemeScript
    {
        bool applied;
        public override void OnStageStart()
        {
            if (applied || PlayerModel.instance.GetDay() + 1 != 35) return;
            applied = true;
            foreach (var agent in AgentManager.instance.GetAgentList().Where(a => a != null && !a.IsDead())) { agent.primaryStat.hp *= 2; agent.primaryStat.mental *= 2; agent.primaryStat.work *= 2; agent.primaryStat.battle *= 2; }
            if (model != null && MemeManager.instance.TryRemoveMemeInstance(model.instanceId)) MissingMemeRuntime.AnnounceMeme("rlui_meme_bone_destroyed");
        }
    }
}
