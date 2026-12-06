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
    public class Meme_10020 : MemeScriptBase
    {
        public override void WorkerTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg)
        {
            var special = dmg as RougeLikeDamageInfo;
            if (special != null && special.realDmg) return;
            if (dmg.type != RwbpType.R && dmg.type != RwbpType.W && dmg.type != RwbpType.B && dmg.type != RwbpType.P) return;
            int cnt = 0;
            foreach (MemeModel meme in MemeManager.instance.current_list)
            {
                if (meme.metaInfo.curse)
                {
                    cnt++;
                }
            }

            float rate = 0;//减伤率
            rate = Math.Min(cnt * ((dmg.type == RwbpType.R || dmg.type == RwbpType.W || dmg.type == RwbpType.B) ? 0.1f : 0.15f), 0.6f);

            dmg.min -= dmg.min * rate;
            dmg.max -= dmg.max * rate;
        }
    }

    [Serializable]
    public class Meme_10021 : MemeScriptBase
    {
    }

    [Serializable]
    public class Meme_10022 : MemeScriptBase
    {
    }

    [Serializable]
    public class Meme_10023 : MemeScriptBase
    {
        public override void OnCreatureSuppressed(CreatureModel creature)
        {
            if (creature == null || creature.metaInfo == null || creature.state != CreatureState.ESCAPE) return;
            var creatures = Meme_GameDataRead(20000006) as List<long>;
            if (creatures != null && creatures.Contains(creature.instanceId))
            {
                return;
            }
            if (creature.metaInfo.GetRiskLevel() == RiskLevel.ZAYIN)
            {
                EnergyModel.instance.AddEnergy(5);
            }
            else if (creature.metaInfo.GetRiskLevel() == RiskLevel.TETH)
            {
                EnergyModel.instance.AddEnergy(10);
            }
            else if (creature.metaInfo.GetRiskLevel() == RiskLevel.HE)
            {
                EnergyModel.instance.AddEnergy(15);
            }
            else if (creature.metaInfo.GetRiskLevel() == RiskLevel.WAW)
            {
                EnergyModel.instance.AddEnergy(30);
            }
            else
            {
                EnergyModel.instance.AddEnergy(50);
            }

        }

    }

    [Serializable]
    public class Meme_10024 : MemeScriptBase
    {
        float timer = 60;

        public override void OnFixedUpdate()
        {
            timer-=Time.deltaTime;
            if (timer <= 0)
            {
                timer = 60;
                if (EnergyModel.instance.GetEnergy() < StageTypeInfo.instnace.GetEnergyNeed(PlayerModel.instance.GetDay()))
                    EnergyModel.instance.AddEnergy(30);
            }
        }
    }

    [Serializable]
    public class Meme_10025 : MemeScriptBase
    {
    }

    [Serializable]
    public class Meme_10026 : MemeScriptBase { }

    [Serializable]
    public class Meme_10027 : MemeScriptBase
    {
        public override void OnStageRelease()
        {
            object deaths = Meme_GameDataRead(20000004);
            MissingMemeRuntime.WriteInt(this, deaths is int && (int)deaths > 0 ? 1 : 0);
        }

        public override void OnStageStart()
        {
            int previousDay = MissingMemeRuntime.ReadInt(this, -1);
            if (previousDay == 0)
            {
                EnergyAndOverload_Patch.Award_GetMeme(new[] { 1, 0 }, 1);
            }
            else if (previousDay == 1)
            {
                var agents = AgentManager.instance.GetAgentList().Where(a => a != null && !a.IsDead()).ToList();
                if (agents.Count > 0)
                {
                    AgentModel target = agents[NewGameMode.Harmony_Patch.customRandom.NextInt(0, agents.Count)];
                    target.mental = 0;
                    target.Panic();
                }
            }
            MissingMemeRuntime.WriteInt(this, -1);
        }
    }

    [Serializable]
    public class Meme_10028 : MemeScriptBase
    {
        public override void OnStageStart()
        {
            if (S1Flow.Run == null) return;
            int day = S1Flow.Run.runDay;
            var previous = Meme_GameDataRead() as Dictionary<string, object>;
            if (previous != null && (int)previous["day"] == day) return;
            if (previous != null && (int)previous["day"] == day - 1 && previous.ContainsKey("survived") && (bool)previous["survived"])
                EnergyAndOverload_Patch.Award_GetMeme(new[] { 0, 1 }, 1);

            var agents = EnergyAndOverload_Patch.Award_GetAgent(EnergyAndOverload_Patch.missionAwardAgentStat_Level2[0], EnergyAndOverload_Patch.missionAwardAgentStat_Level2[1], EnergyAndOverload_Patch.memeAwardAgentCnt, false);
            if (agents.Count == 0 || agents[0] == null) throw new InvalidOperationException("Meme 10028 employee creation failed");
            var child = agents[0];
            object saved;
            var ids = allMemeGameDataDic.TryGetValue(20000005, out saved) ? saved as List<long> : null;
            if (ids == null) allMemeGameDataDic[20000005] = ids = new List<long>();
            if (!ids.Contains(child.instanceId)) ids.Add(child.instanceId);
            child.hp = 1f; child.mental = 1f;
            Meme_GameDataSave(new Dictionary<string, object> { { "day", day }, { "child", child.instanceId }, { "survived", false } });
        }

        public override void OnStageRelease()
        {
            var state = Meme_GameDataRead() as Dictionary<string, object>;
            if (state == null || S1Flow.Run == null || (int)state["day"] != S1Flow.Run.runDay) return;
            long id = (long)state["child"];
            var child = AgentManager.instance.GetAgentList().Concat(AgentManager.instance.GetAgentSpareList()).FirstOrDefault(a => a != null && a.instanceId == id);
            state["survived"] = child != null && !child.IsDead();
            Meme_GameDataSave(state);
        }
    }
}
