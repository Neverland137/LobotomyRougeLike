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



    public class AddDmg_Linger_Buf : UnitBuf
    {
        public float time = 5;
        UnitModel dmgActor;
        readonly int amount;
        readonly int chain;
        public AddDmg_Linger_Buf(UnitModel actor, int amount, int chain)
        {
            this.type = UnitBufType.UNKNOWN;
            this.duplicateType = BufDuplicateType.UNLIMIT;
            this.remainTime = float.MaxValue;
            dmgActor = actor;
            this.amount = amount;
            this.chain = chain;
        }

        public override void FixedUpdate()
        {
            time -= Time.deltaTime;
            if (time <= 0)
            {
                time = 5;
                RougeLikeDamageInfo dmg = new RougeLikeDamageInfo(MemeScriptBase.RandomDmgType(), amount, DamageType_RougeLike.ADDITIONAL);
                dmg.chainMask |= chain;
                this.model.TakeDamage(dmgActor, dmg);
                this.model.RemoveUnitBuf(this);
            }
        }
    }

    [Serializable]
    public class CriticalDmgSuit : MemeScriptBase
    {
        public override bool IsCriticalDispatcher { get { return true; } }
        public static float criticalChance = 0;//基础暴击率
        public static float criticalMultiply = 1.5f;//基础暴击倍率
        public static float criticalTempChance
        {
            get { object value; return allMemeGameDataDic.TryGetValue(20000007, out value) && value is float ? (float)value : 0f; }
            set { allMemeGameDataDic[20000007] = value; }
        }
        public static float criticalTempMultiply
        {
            get { object value; return allMemeGameDataDic.TryGetValue(20000008, out value) && value is float ? (float)value : 0f; }
            set { allMemeGameDataDic[20000008] = value; }
        }

        public override void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            if (!(actor is WorkerModel) || target is WorkerModel || target is OfficerModel) return;
            if (!RougeLikeDamageInfo.CanTrigger(dmg, DamageType_RougeLike.CRITICAL)) return;
            float multiplier = Math.Max(0f, criticalMultiply + criticalTempMultiply);
            float chance = MemeManager.instance.current_list.Any(m => m.metaInfo != null && m.metaInfo.id == 204)
                ? multiplier * .5f : criticalChance + criticalTempChance;
            if (UnityEngine.Random.value < Mathf.Clamp01(chance))//触发暴击
            {
                var original = dmg as RougeLikeDamageInfo;
                if (original != null && original.rougeType != DamageType_RougeLike.NULL)
                {
                    original.min *= multiplier; original.max *= multiplier;
                    original.chainMask |= RougeLikeDamageInfo.Mask(DamageType_RougeLike.CRITICAL);
                    return;
                }
                RougeLikeDamageInfo newDmg = new RougeLikeDamageInfo(dmg.type, (int)(dmg.min * multiplier), (int)(dmg.max * multiplier), DamageType_RougeLike.CRITICAL);
                if (original != null) { newDmg.InheritChain(original); newDmg.realDmg = original.realDmg; }
                newDmg.soundInfo = dmg.soundInfo; newDmg.effectInfo = dmg.effectInfo; newDmg.effectInfos = dmg.effectInfos;
                newDmg.param = dmg.param; newDmg.specialDeadSceneName = dmg.specialDeadSceneName; newDmg.specialDeadSceneEnable = dmg.specialDeadSceneEnable;
                dmg = newDmg;
            }
        }

        public override void OnStageRelease()
        {
            criticalTempChance = 0;
            criticalTempMultiply = 0;
        }
    }

    [Serializable]
    public class SacrificeSuit : MemeScriptBase 
    {
        protected int dieCnt
        {
            get { object count = Meme_GameDataRead(20000000); return count is int ? (int)count : 0; }
            set { Meme_GameDataSave(value, 20000000); }
        }
    }
}
