using Harmony;
using HPHelper;
using NewGameMode;

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;

using UnityEngine;

using static BaseMeme.Meme_10007;
using static NewGameMode.EnergyAndOverload_Patch;

namespace BaseMeme
{

    [Serializable]
    public class Meme_301 : SacrificeSuit
    {
        void ApplyPending(WorkerModel deceased = null)
        {
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == 301).ToArray();
            int pending = 0;
            foreach (var copy in copies)
            {
                object saved = copy.script.Meme_GameDataRead();
                int applied = saved is int ? (int)saved : dieCnt;
                pending += Math.Max(0, dieCnt - applied);
                copy.script.Meme_GameDataSave(dieCnt);
            }
            if (pending == 0) return;
            int bonus = 6 * pending;
            foreach (AgentModel agent in AgentManager.instance.GetAgentList().Concat(AgentManager.instance.GetAgentSpareList()))
            {
                if (agent == null || agent == deceased || agent.IsDead()) continue;
                agent.primaryStat.hp += bonus;
                agent.primaryStat.mental += bonus;
                agent.primaryStat.work += bonus;
                agent.primaryStat.battle += bonus;
            }
            NewGameMode.S1Flow.Trigger("meme.301.permanent", "deaths=" + dieCnt + " pending=" + pending);
        }
        public override void OnGet() { if (!(Meme_GameDataRead() is int)) Meme_GameDataSave(dieCnt); }
        public override void OnStageStart() { if (MemeManager.instance.current_list.First(m => m.metaInfo.id == 301) == model) ApplyPending(); }
        public override void OnWorkerDie(WorkerModel worker) { if (MemeManager.instance.current_list.First(m => m.metaInfo.id == 301) == model) ApplyPending(worker); }
    }

    [Serializable]
    public class Meme_302 : SacrificeSuit
    {
        
        public override void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            if (!(actor is AgentModel)) return;
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == model.metaInfo.id).ToList();
            if (copies.Count == 0 || copies[0] != model) return;
            float bonus = 0.05f * dieCnt * copies.Count;
            dmg.min *= 1f + bonus;
            dmg.max *= 1f + bonus;
        }
        
    }

    [Serializable]
    public class Meme_303 : SacrificeSuit
    {

        public override void OnStageStart()
        {
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == model.metaInfo.id).ToList();
            if (copies.Count > 0 && copies[0] == model && UnityEngine.Random.value < Math.Min(1f, dieCnt * 0.02f * copies.Count))
            {
                var wonder = WonderModel.instance;
                wonder.RefundExact(Math.Min(wonder.money, WonderModel.MaxBalance - wonder.money));
            }
        }
    }

    [Serializable]
    public class Meme_304 : SacrificeSuit
    {
        public override void OnInit()
        {
            EnergyAndOverload_Patch.memeAwardAgentCnt += 2;
        }
        public override void OnGet()
        {
            EnergyAndOverload_Patch.memeAwardAgentCnt += 2;
        }
        public override void OnRelease()
        {
            EnergyAndOverload_Patch.memeAwardAgentCnt -= 2; ;
        }
    }

    [Serializable]
    public class Meme_305 : SacrificeSuit
    {
        public override void OnStageRelease()
        {
            foreach (MemeModel meme in MemeManager.instance.current_list)
            {
                dieCnt++;
            }
        }
    }

    [Serializable]
    public class Meme_306 : SacrificeSuit
    {
        float timer = 60;
        public override void OnFixedUpdate()
        {
            timer -= Time.deltaTime;
            if (timer <= 0)
            {
                timer = 60;
                if (WonderModel.instance.Pay(100))
                {
                    NewGameMode.Harmony_Patch.logger.InGameLog(EnergyAndOverload_Patch.memeAwardAgentCnt.ToString());
                    EnergyAndOverload_Patch.Award_GetAgent(113, 123, agentCnt: EnergyAndOverload_Patch.memeAwardAgentCnt, angela:false, set_sefira:false);
                    S1Flow.Trigger("tune.meme306", "cost=100 count=" + EnergyAndOverload_Patch.memeAwardAgentCnt);
                    return;
                }
            }
        }
    }
}
