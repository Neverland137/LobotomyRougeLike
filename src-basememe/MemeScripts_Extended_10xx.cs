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
    public sealed class Meme_1064 : MissingMemeScript
    {
        public override void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            var rouge = dmg as RougeLikeDamageInfo;
            if (rouge == null || rouge.rougeType != DamageType_RougeLike.ADDITIONAL) return;
            object stored = Meme_GameDataRead(20000000);
            int count = stored is int ? (int)stored : 0;
            dmg.min += count * 2;
            dmg.max += count * 2;
        }
    }

    [Serializable]
    public sealed class Meme_1065 : MissingMemeScript
    {
        public override void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            var rouge = dmg as RougeLikeDamageInfo;
            if (rouge != null && !rouge.realDmg && rouge.rougeType == DamageType_RougeLike.ADDITIONAL && target != null && Harmony_Patch.customRandom.NextFloat() < Mathf.Clamp01(.02f * MissingMemeRuntime.DiceRollCount))
            { rouge.realDmg = true; rouge.type = RwbpType.R; }
        }
    }

    [Serializable]
    public sealed class Meme_1066 : MissingMemeScript
    {
        float applied;
        public override void OnFixedUpdate()
        {
            float desired = OfficerManager.instance.GetOfficerList().Count(o => o != null && !o.IsDead()) * .006f;
            BaseMeme.CriticalDmgSuit.criticalChance += desired - applied;
            applied = desired;
        }
        public override void OnRelease()
        {
            BaseMeme.CriticalDmgSuit.criticalChance -= applied;
            applied = 0f;
        }
    }

    [Serializable]
    public sealed class Meme_1067 : MissingMemeScript
    {
        public override void OnSpecialDamageResolved(float value, UnitModel actor, UnitModel target, DamageInfo dmg)
        {
            var rouge = dmg as RougeLikeDamageInfo;
            if (rouge == null || rouge.rougeType != DamageType_RougeLike.ADDITIONAL || target == null || target is WorkerModel || target is OfficerModel || !RougeLikeDamageInfo.CanTrigger(dmg, DamageType_RougeLike.CRITICAL)) return;
            float amount = value;
            float chance = Mathf.Clamp(amount * .02f, 0f, 1f);
            if (Harmony_Patch.customRandom.NextFloat() >= chance) return;
            float multiplier = Math.Max(0f, BaseMeme.CriticalDmgSuit.criticalMultiply + BaseMeme.CriticalDmgSuit.criticalTempMultiply);
            target.TakeDamage(actor, new RougeLikeDamageInfo(dmg.type, amount * multiplier, DamageType_RougeLike.CRITICAL, rouge.realDmg).InheritChain(dmg));
            S1Flow.Trigger("meme.9804.critical", "additional=" + amount + " chance=" + chance + " multiplier=" + multiplier);
        }
    }

    [Serializable]
    public sealed class Meme_1047 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_1048 : MissingMemeScript
    {
        public override void OnGet()
        {
            base.OnGet();
            int value = Harmony_Patch.customRandom.NextInt(0, 1001);
            WonderModel.instance.Init(value);
            S1Flow.Trigger("meme.10048", "source=acquire wonder=" + value);
        }
    }

    [Serializable]
    public sealed class Meme_1049 : MissingMemeScript
    {
        public override void OnGet()
        {
            base.OnGet();
            Meme_GameDataSave(true);
        }
        public override void OnFixedUpdate()
        {
            var pending = Meme_GameDataRead();
            if (pending is bool && (bool)pending) { Meme_GameDataSave(false); MissingMemeRuntime.ReplaceAllMemes(); }
        }
    }

    [Serializable]
    public sealed class Meme_1050 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_1052 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_1053 : MissingMemeScript
    {
        public override void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            if (!(actor is WorkerModel) || dmg == null) return;
            var special = dmg as RougeLikeDamageInfo;
            if (special == null)
            {
                special = new RougeLikeDamageInfo(RwbpType.R, dmg.min, DamageType_RougeLike.NULL, true);
                special.min = dmg.min; special.max = dmg.max; special.soundInfo = dmg.soundInfo; special.effectInfo = dmg.effectInfo; special.effectInfos = dmg.effectInfos;
                special.param = dmg.param; special.specialDeadSceneName = dmg.specialDeadSceneName; special.specialDeadSceneEnable = dmg.specialDeadSceneEnable;
                dmg = special;
            }
            else { special.realDmg = true; special.type = RwbpType.R; }
        }
    }

    [Serializable]
    public sealed class Meme_1054 : MissingMemeScript
    {
        public override void OnStageStart()
        {
            if (DateTime.Now.DayOfWeek != DayOfWeek.Thursday) { MissingMemeRuntime.ReplaceWithRandomGradeFour(model); return; }
            foreach (var agent in AgentManager.instance.GetAgentList()) { var buf = new UnitStatBuf(float.MaxValue); buf.primaryStat.hp = agent.primaryStat.hp * 9; buf.primaryStat.mental = agent.primaryStat.mental * 9; agent.AddUnitBuf(buf); }
            WonderModel.instance.Pay(50);
        }
    }

    [Serializable]
    public sealed class Meme_1055 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_1056 : MissingMemeScript
    {
        bool used;
        public override void OnStageStart() { used = false; }
        public override void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            if (used || !(actor is AgentModel)) return;
            used = true; dmg.type = RwbpType.B; dmg.min = dmg.max = 9999f;
        }
    }

    [Serializable]
    public sealed class Meme_1057 : MissingMemeScript
    {
        public override void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            float value = Harmony_Patch.customRandom.NextInt(1, 100);
            dmg.min = value;
            dmg.max = value;
        }
        public override void WorkerTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg) { float value = Harmony_Patch.customRandom.NextInt(1, 100); dmg.min = dmg.max = value; }
        public override void CreatureTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg) { float value = Harmony_Patch.customRandom.NextInt(1, 100); dmg.min = dmg.max = value; }
    }

    [Serializable]
    public sealed class Meme_1058 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_1059 : MissingMemeScript
    {
        public override void OnGet() { base.OnGet(); MissingMemeRuntime.ReplaceConfessionWithParadise(); }
    }

    [Serializable]
    public sealed class Meme_1060 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_1061 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_1062 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_1063 : MissingMemeScript
    {
        public override void OnWorkerDie(WorkerModel worker) { string name = worker == null ? "职员" : worker.GetUnitName(); Notice.instance.Send("AddNarrationLog", new object[] { name + "：你个菜鸡））））））" }); Harmony_Patch.logger.Info("Meme161 taunt worker=" + (worker == null ? 0 : worker.instanceId)); }
    }
    [Serializable] public sealed class Meme_1001 : MissingMemeScript { }
    [Serializable] public sealed class Meme_1002 : MissingMemeScript { }
    [Serializable] public sealed class Meme_1003 : MissingMemeScript { }
    [Serializable]
    public class Meme_1004 : MissingMemeScript
    {
        readonly Dictionary<ArmorModel, int> transient = new Dictionary<ArmorModel, int>();
        public override void OnGet()
        {
            base.OnGet();
            foreach (var armor in InventoryModel.Instance.GetAllEquipmentList().OfType<ArmorModel>()) IndexFor(armor);
        }
        public int IndexFor(ArmorModel armor)
        {
            if (armor.instanceId <= 0)
            {
                int value;
                if (!transient.TryGetValue(armor, out value)) transient[armor] = value = Harmony_Patch.customRandom.NextInt(0, 4);
                return value;
            }
            var indexes = Meme_GameDataRead() as Dictionary<long, int>;
            if (indexes == null) { indexes = new Dictionary<long, int>(); Meme_GameDataSave(indexes); }
            int index;
            if (!indexes.TryGetValue(armor.instanceId, out index)) indexes[armor.instanceId] = index = Harmony_Patch.customRandom.NextInt(0, 4);
            return index;
        }
    }
    [Serializable]
    public sealed class Meme_1005 : MissingMemeScript
    {
        public override void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            var worker = actor as AgentModel; var d = MemeArmorRules.Armor(worker); if (d == null) return;
            int weak = (d.R <= 0 ? 1 : 0) + (d.W <= 0 ? 1 : 0) + (d.B <= 0 ? 1 : 0) + (d.P <= 0 ? 1 : 0);
            if (weak > 0) { dmg.min *= 1f + .5f * weak; dmg.max *= 1f + .5f * weak; }
        }
    }
    [Serializable] public sealed class Meme_1006 : Meme_1004 { }
}
