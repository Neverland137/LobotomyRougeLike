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
    public class Meme_10034 : MemeScriptBase
    {
        public override void OnStageRelease()
        {
            var wonder = WonderModel.instance;
            wonder.RefundExact(Math.Min((int)(wonder.money * 0.2f), WonderModel.MaxBalance - wonder.money));
        }
    }

    [Serializable]
    public class Meme_10035 : MemeScriptBase
    {
    }

    [Serializable]
    public class Meme_10036 : MemeScriptBase
    {
        public override void OnWorkerDie(WorkerModel worker)
        {
            if (worker is AgentModel)
            {
                AgentModel agent = worker as AgentModel;
                long total = (long)agent.primaryStat.hp + agent.primaryStat.mental + agent.primaryStat.work + agent.primaryStat.battle;
                int wonder = (int)Math.Max(0L, Math.Min((long)int.MaxValue, total / 4));
                EnergyAndOverload_Patch.Award_GetWonder(wonder, wonder, true, 70);
                S1Flow.Trigger("tune.meme10036", "base=" + wonder + " cap=70");
            }
        }
    }

    [Serializable]
    public class Meme_10037 : MemeScriptBase
    {
        public override void OnStageRelease()
        {
            int curseCnt = 0;
            foreach (MemeModel meme in MemeManager.instance.current_list)
            {
                if (meme.metaInfo.curse)
                {
                    curseCnt++;
                }
            }

            EnergyAndOverload_Patch.Award_GetWonder(curseCnt * 50, curseCnt * 50);

        }
    }

    [Serializable]
    public class Meme_10038 : MemeScriptBase
    {
        public override void OnStageRelease()
        {
            if (Meme_GameDataRead(20000002) == null)
            {
                EnergyAndOverload_Patch.Award_GetWonder(50, 50, false);
            }
        }

    }

    [Serializable]
    public class Meme_10039 : MemeScriptBase
    {
        public override void OnStageRelease()
        {
            int creatureCnt = 0;
            foreach (CreatureModel creature in CreatureManager.instance.GetCreatureList())
            {
                if (creature.metaInfo.GetRiskLevel() == RiskLevel.ALEPH)
                {
                    creatureCnt++;
                }
            }

            EnergyAndOverload_Patch.Award_GetWonder(creatureCnt * 50, creatureCnt * 50);

        }
    }

    [Serializable]
    public class Meme_10030 : MemeScriptBase
    {
        public override void OnGet()
        {
            EnergyAndOverload_Patch.missionLevel1Rate -= 0.1f;
        }

        public override void OnInit()
        {
            EnergyAndOverload_Patch.missionLevel1Rate -= 0.1f;
        }

        public override void OnRelease()
        {
            EnergyAndOverload_Patch.missionLevel1Rate += 0.1f;
        }
    }

    // S1-R03: effects are resolved from held stable IDs by DayLoop, not private cross-day flags.
    [Serializable] public class Meme_10031 : MemeScriptBase { }
    [Serializable] public class Meme_10032 : MemeScriptBase { }
    [Serializable] public class Meme_10033 : MemeScriptBase { }
}
