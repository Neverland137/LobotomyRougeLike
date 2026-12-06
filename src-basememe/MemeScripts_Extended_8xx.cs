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

    [Serializable] public sealed class Meme_801 : MissingMemeScript
    {
        public override void OnWorkerTakeDamage_After(float value, UnitModel actor, UnitModel victim, RwbpType type)
        {
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == 801).ToList();
            if (copies.Count > 0 && copies[0] == model) MemeReflection.Return(actor, victim, value, .20f * copies.Count, type);
        }
    }
    [Serializable] public sealed class Meme_802 : MissingMemeScript
    {
        public override void WorkerTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg)
        {
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == 802).ToList();
            if (copies.Count == 0 || copies[0] != model || MemeReflection.active || MemeReflection.IsGenerated(dmg) || Harmony_Patch.customRandom.NextFloat() >= Mathf.Clamp01(.10f * copies.Count)) return;
            float value = dmg.GetDamage();
            dmg.min = dmg.max = 0f;
            MemeReflection.Return(actor, victim, value, 1f, MemeScriptBase.RandomDmgType());
        }
    }
    [Serializable] public sealed class Meme_803 : MissingMemeScript
    {
        public override void OnSpecialDamageResolved(float value, UnitModel actor, UnitModel target, DamageInfo dmg)
        {
            var r = dmg as RougeLikeDamageInfo;
            var copies = MemeManager.instance.current_list.Where(m => m.metaInfo.id == 803).ToList();
            if (value > 0f && actor is WorkerModel && r != null && r.rougeType == DamageType_RougeLike.REFLECTION && target != null && copies.Count > 0 && copies[0] == model)
            {
                var existing = target.GetUnitBufList().OfType<MemeReflectVulnerabilityBuf>().FirstOrDefault();
                if (existing == null) target.AddUnitBuf(new MemeReflectVulnerabilityBuf(1.20f));
                else existing.remainTime = 5f;
                S1Flow.Trigger("meme.803.vulnerability", "target=" + target.instanceId + " stacks=1 includesTrue=true");
            }
        }
    }
    [Serializable] public sealed class Meme_804 : MissingMemeScript
    {
        public override void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            var r = dmg as RougeLikeDamageInfo;
            if (!(actor is WorkerModel) || r == null || r.rougeType != DamageType_RougeLike.REFLECTION) return;
            // 聚焦：职员造成的反击伤害 +300%（基础值的 4 倍）。
            dmg.min *= 4f; dmg.max *= 4f;
        }
    }
    [Serializable] public sealed class Meme_805 : MissingMemeScript
    {
        public override void OnGiveDamageAfter(UnitModel actor, UnitModel target, DamageInfo dmg)
        {
            var r = dmg as RougeLikeDamageInfo; var worker = actor as WorkerModel;
            if (r == null || r.rougeType != DamageType_RougeLike.REFLECTION || worker == null || worker.GetMovableNode() == null) return;
            var passage = worker.GetMovableNode().GetPassage();
            foreach (var ally in AgentManager.instance.GetAgentList().Cast<WorkerModel>().Concat(OfficerManager.instance.GetOfficerList().Cast<WorkerModel>()).Where(a => a != null && !a.IsDead() && a.GetMovableNode() != null && a.GetMovableNode().GetPassage() == passage))
            { float heal = dmg.min * .10f; ally.RecoverHP(heal); ally.RecoverMental(heal); }
        }
    }
    [Serializable] public sealed class Meme_806 : MissingMemeScript
    {
        public override void OnWorkerTakeDamage_After(float value, UnitModel actor, UnitModel victim, RwbpType type) { MemeReflection.Return(actor, victim, value, 1f, RwbpType.R, true); }
    }
}
