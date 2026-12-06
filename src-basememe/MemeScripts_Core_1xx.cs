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
    public class Meme_102 : MemeScriptBase
    {
        public override void OnGiveDamageAfter(UnitModel actor, UnitModel target, DamageInfo dmg)
        {
            if (actor is WorkerModel && target != null && dmg != null && RougeLikeDamageInfo.CanTrigger(dmg, DamageType_RougeLike.ADDITIONAL))
            {
                var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == model.metaInfo.id).ToList();
                if (copies.Count > 0 && copies[0] == model && UnityEngine.Random.value < Math.Min(1f, 0.15f * copies.Count))
                {
                    float raw; if (!MemeDamageContext.TryGetRaw(dmg, out raw)) raw = dmg.GetDamage();
                    var special = dmg as RougeLikeDamageInfo;
                    RougeLikeDamageInfo newDmg = new RougeLikeDamageInfo(dmg.type, raw, DamageType_RougeLike.ADDITIONAL, special != null && special.realDmg);
                    newDmg.InheritChain(dmg);
                    target.TakeDamage(actor, newDmg);
                }
            }
        }
    }
    

    [Serializable]
    public class Meme_101 : MemeScriptBase
    {
        public override void OnGiveDamageAfter(UnitModel actor, UnitModel target, DamageInfo dmg)
        {
            if (actor is WorkerModel && target != null && dmg != null && RougeLikeDamageInfo.CanTrigger(dmg, DamageType_RougeLike.ADDITIONAL))
            {
                var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == model.metaInfo.id).ToList();
                if (copies.Count == 0 || copies[0] != model) return;
                RougeLikeDamageInfo newDmg = new RougeLikeDamageInfo(dmg.type, copies.Count, 2 * copies.Count, DamageType_RougeLike.ADDITIONAL);
                newDmg.InheritChain(dmg);
                target.TakeDamage(actor, newDmg);
            }
        }
    }

    [Serializable]
    public class Meme_103 : MemeScriptBase
    {
        public override void OnGiveDamageAfter(UnitModel actor, UnitModel target, DamageInfo dmg)
        {
            if (actor is WorkerModel && target != null && dmg != null && RougeLikeDamageInfo.CanTrigger(dmg, DamageType_RougeLike.ADDITIONAL))
            {
                var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == model.metaInfo.id).ToList();
                if (copies.Count == 0 || copies[0] != model) return;
                target.AddUnitBuf(new AddDmg_Linger_Buf(actor, 7 * copies.Count, RougeLikeDamageInfo.Chain(dmg)));
            }
        }
    }

    [Serializable]
    public class Meme_104 : MemeScriptBase
    {
        public override void OnGiveDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg)
        {
            if (dmg is RougeLikeDamageInfo)
            {
                if ((dmg as RougeLikeDamageInfo).rougeType == DamageType_RougeLike.ADDITIONAL)
                {
                    dmg.min += 5;
                    dmg.max += 5;
                }
            }
        }
    }

    [Serializable]
    public class Meme_105 : MemeScriptBase
    {
        public override void OnGiveDamageAfter(UnitModel actor, UnitModel victim, DamageInfo dmg)
        {
            if (actor is WorkerModel && victim != null && dmg != null && RougeLikeDamageInfo.CanTrigger(dmg, DamageType_RougeLike.ADDITIONAL))
            {
                float rate = (dmg.min + dmg.max) / 2 / 10;
                if (rate < 1)
                {
                    rate = 1;
                }
                else if (rate > 3)
                {
                    rate = 3;
                }
                RougeLikeDamageInfo newDmg = new RougeLikeDamageInfo(dmg.type, (int)(dmg.min*rate), (int)(dmg.max*rate), DamageType_RougeLike.ADDITIONAL);
                newDmg.InheritChain(dmg);
                victim.TakeDamage(actor, newDmg);
            }
        }
    }

    [Serializable]
    public class Meme_106 : MemeScriptBase
    {
        public override void OnGiveDamageAfter(UnitModel actor, UnitModel victim, DamageInfo dmg)
        {
            if (!(actor is WorkerModel) || victim == null || dmg == null || !RougeLikeDamageInfo.CanTrigger(dmg, DamageType_RougeLike.ADDITIONAL)) return;
            float money = WonderModel.instance.money;
            if (money <= 0f) return;
            // 奇思 * 0.05% chance, then 奇思 * 0.05 true additional damage.
            float chance = Mathf.Clamp01(money * 0.0005f);
            if (UnityEngine.Random.value >= chance) return;
            var newDmg = new RougeLikeDamageInfo(RwbpType.N, money * 0.05f, DamageType_RougeLike.ADDITIONAL, true);
            newDmg.InheritChain(dmg);
            victim.TakeDamage(actor, newDmg);
        }
    }
}
