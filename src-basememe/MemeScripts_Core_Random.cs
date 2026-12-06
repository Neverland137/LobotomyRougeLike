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
    public class DummyMeme : MemeScriptBase 
    {
        public override void OnStageStart()
        {
            EnergyModel.instance.AddEnergy(100);
        }


        public override void OnKillTargetWorker(UnitModel actor, UnitModel target)
        {
            EnergyModel.instance.AddEnergy(20);
        }
    }

    

    [Serializable]
    public class RandomWeapon : MemeScriptBase
    {
        int[] rate = { 0, 0, 1 };
        public override void OnGet()
        {
            EnergyAndOverload_Patch.Award_GetEquipment(rate, onlyWeapon: true, onlyArmor: false);
            base.OnGet();
        }
    }

    [Serializable]
    public class RandomArmor : MemeScriptBase
    {
        int[] rate = { 0, 0, 1 };
        public override void OnGet()
        {
            EnergyAndOverload_Patch.Award_GetEquipment(rate, equipCnt: EnergyAndOverload_Patch.memeAwardEquipCnt, onlyWeapon: false, onlyArmor: true);
            base.OnGet();
        }
    }

    [Serializable]
    public class RandomAgent : MemeScriptBase
    {
        public override void OnGet()
        {
            EnergyAndOverload_Patch.Award_GetAgent(EnergyAndOverload_Patch.missionAwardAgentStat_Level2[0], EnergyAndOverload_Patch.missionAwardAgentStat_Level2[1], EnergyAndOverload_Patch.memeAwardAgentCnt, set_sefira: false);
            base.OnGet();
        }
    }
}
