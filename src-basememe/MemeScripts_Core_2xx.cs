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
    public class Meme_201 : CriticalDmgSuit
    {
        public override void OnInit()
        {
            criticalChance += 0.3f;
        }
        public override void OnGet()
        {
            criticalChance += 0.3f;
        }
        public override void OnRelease()
        {
            criticalChance -= 0.3f;
        }
    }

    [Serializable]
    public class Meme_202 : CriticalDmgSuit
    {
        public override void OnInit()
        {
            criticalMultiply += 1.5f;
        }
        public override void OnGet()
        {
            criticalMultiply += 1.5f;
        }
        public override void OnRelease()
        {
            criticalMultiply -= 1.5f;
        }
    }

    [Serializable]
    public class Meme_203 : CriticalDmgSuit
    {
        public override void OnGiveDamageAfter(UnitModel actor, UnitModel target, DamageInfo dmg)
        {
            if (!(actor is WorkerModel) || dmg == null) return;
            var special = dmg as RougeLikeDamageInfo;
            if (special != null)
            {
                if (special.rougeType == DamageType_RougeLike.CRITICAL) criticalTempMultiply += 0.02f;
                return;
            }
            criticalTempMultiply -= 0.01f;
        }
    }

    [Serializable]
    public class Meme_204 : CriticalDmgSuit
    {
    }

    [Serializable]
    public class Meme_205 : CriticalDmgSuit
    {
        void ChangeType(UnitModel actor, UnitModel target, DamageInfo dmg)
        {
            var special = dmg as RougeLikeDamageInfo;
            if (actor is WorkerModel && target != null && special != null && special.rougeType == DamageType_RougeLike.CRITICAL)
                dmg.type = WeakDmgType(target);
        }
        public override void WorkerTakeDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg) { ChangeType(actor, target, dmg); }
        public override void CreatureTakeDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg) { ChangeType(actor, target, dmg); }
        public override void RabbitTakeDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg) { ChangeType(actor, target, dmg); }
        public override void OnGiveDamageAfter(UnitModel actor, UnitModel target, DamageInfo dmg)
        { if (actor is WorkerModel && dmg != null && !(dmg is RougeLikeDamageInfo)) criticalTempChance += .01f; }
    }

    [Serializable]
    public class Meme_206 : CriticalDmgSuit
    {
        public override void OnStageStart() { Meme_GameDataSave(0); }
        public override void OnGiveDamageAfter(UnitModel actor, UnitModel target, DamageInfo dmg)
        {
            if (!(actor is WorkerModel) || dmg == null) return;
            var special = dmg as RougeLikeDamageInfo;
            if (special != null && special.rougeType == DamageType_RougeLike.CRITICAL)
            {
                var saved = Meme_GameDataRead(); int earned = saved is int ? (int)saved : 0;
                int amount = Math.Min(Math.Max(0, 100 - earned), (int)Math.Floor(Math.Max(0f, criticalMultiply + criticalTempMultiply)));
                amount = Math.Min(amount, Math.Max(0, WonderModel.MaxBalance - WonderModel.instance.money));
                if (amount > 0) { WonderModel.instance.RefundExact(amount); NewGameMode.Harmony_Patch.dayResult[4] += amount; Meme_GameDataSave(earned + amount); }
            }
            else if (WonderModel.instance.Pay(2)) criticalTempChance += .01f;
        }
    }
}
