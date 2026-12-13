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
    public abstract class MissingMemeScript : MemeScriptBase
    {
        protected void MarkPending()
        {
            int id = model == null || model.metaInfo == null ? -1 : model.metaInfo.id;
            Harmony_Patch.logger.Info("MemeDesignPending id=" + id + " script=" + GetType().Name);
        }
        public override void OnGet()
        {
            base.OnGet();
            MarkPending();
        }
    }

    public sealed class MemeCourageBuf : UnitStatBuf
    {
        public MemeCourageBuf(WorkerModel worker)
            : base(30f)
        {
            if (worker != null)
            {
                var agent = worker as AgentModel;
                if (agent != null) primaryStat.hp = (int)(agent.primaryStat.hp * .30f);
            }
        }
    }

    public sealed class MemeEntropyStatBuf : UnitStatBuf
    {
        public MemeEntropyStatBuf(WorkerModel worker, float multiplier)
            : base(float.MaxValue)
        {
            duplicateType = BufDuplicateType.UNLIMIT;
            var agent = worker as AgentModel;
            if (agent != null)
            {
                float delta = multiplier - 1f;
                primaryStat.hp = (int)(agent.primaryStat.hp * delta);
                primaryStat.mental = (int)(agent.primaryStat.mental * delta);
                primaryStat.work = (int)(agent.primaryStat.work * delta);
                primaryStat.battle = (int)(agent.primaryStat.battle * delta);
            }
        }
    }

    public sealed class MemeVulnerabilityBuf : UnitBuf
    {
        readonly Dictionary<RwbpType, List<float>> layers = new Dictionary<RwbpType, List<float>>();
        public MemeVulnerabilityBuf() { duplicateType = BufDuplicateType.UNLIMIT; remainTime = float.MaxValue; }
        public void AddLayer(RwbpType damageType)
        {
            List<float> times;
            if (!layers.TryGetValue(damageType, out times)) layers[damageType] = times = new List<float>();
            times.Add(5f);
        }
        public override float OnTakeDamage(UnitModel attacker, DamageInfo damageInfo)
        {
            List<float> times;
            return damageInfo != null && layers.TryGetValue(damageInfo.type, out times) ? 1f + .30f * times.Count : 1f;
        }
        public override void FixedUpdate()
        {
            foreach (var pair in layers.ToArray())
            {
                for (int i = pair.Value.Count - 1; i >= 0; i--)
                {
                    pair.Value[i] -= Time.deltaTime;
                    if (pair.Value[i] <= 0f) pair.Value.RemoveAt(i);
                }
                if (pair.Value.Count == 0) layers.Remove(pair.Key);
            }
            if (layers.Count == 0) Destroy();
        }
    }

    public sealed class MemeReflectVulnerabilityBuf : UnitBuf
    {
        readonly float multiplier;
        public MemeReflectVulnerabilityBuf(float multiplier) { this.multiplier = multiplier; duplicateType = BufDuplicateType.UNLIMIT; remainTime = 5f; }
        public override float OnTakeDamage(UnitModel attacker, DamageInfo damageInfo)
        {
            return multiplier;
        }
    }

    public sealed class MemeLimitShieldBuf : BarrierBuf
    {
        float remaining = 200f;
        public MemeLimitShieldBuf() : base(RwbpType.A, 200f, 60f) { duplicateType = BufDuplicateType.UNLIMIT; }
        public float Absorb(float damage)
        {
            if (damage <= 0f || remaining <= 0f) return damage;
            float before = remaining;
            float absorbed = Math.Min(remaining, damage);
            remaining -= absorbed;
            if (remaining <= 0f) Destroy();
            else if (before >= 40f && remaining < 40f) OnCrackBarrier();
            return damage - absorbed;
        }
    }

    public static class MemePermanentStats
    {
        public static void AddRandom(AgentModel agent, int amount)
        {
            if (agent == null || amount <= 0) return;
            switch (Harmony_Patch.customRandom.NextInt(0, 4))
            {
                case 0: agent.primaryStat.hp += amount; break;
                case 1: agent.primaryStat.mental += amount; break;
                case 2: agent.primaryStat.work += amount; break;
                default: agent.primaryStat.battle += amount; break;
            }
            if (MissingMemeRuntime.Has(706)) Meme_706.ApplyAgent(agent);
            if (MissingMemeRuntime.Has(903)) Meme_903.RedistributeAgent(agent);
        }

        public static void Accumulate(MemeScriptBase script, AgentModel agent, float damage, int copies, float divisor = 100f)
        {
            if (script == null || agent == null || damage <= 0f || copies <= 0) return;
            var remainder = script.Meme_GameDataRead() as Dictionary<long, float>;
            if (remainder == null) { remainder = new Dictionary<long, float>(); script.Meme_GameDataSave(remainder); }
            float previous;
            remainder.TryGetValue(agent.instanceId, out previous);
            float total = previous + damage * copies / divisor;
            int whole = (int)Math.Floor(total);
            remainder[agent.instanceId] = total - whole;
            AddRandom(agent, whole);
        }
    }

    static class ClerkMemeRules
    {
        // Clerk-only meme effects must never leak to employees or rabbits.
        // OfficerModel and AgentModel are siblings under WorkerModel; the
        // explicit exclusions also protect against mod-defined subclasses.
        public static bool IsClerk(UnitModel unit)
        {
            return unit is OfficerModel && !(unit is AgentModel) && !(unit is RabbitModel);
        }
    }
    static class MemeReflection
    {
        [ThreadStatic] public static bool active;
        public static bool IsGenerated(DamageInfo dmg) { return !RougeLikeDamageInfo.CanTrigger(dmg, DamageType_RougeLike.REFLECTION); }
        public static void Return(UnitModel source, UnitModel victim, float damage, float multiplier, RwbpType type, bool trueDamage = false)
        {
            var parent = MemeDamageContext.Current == null ? null : MemeDamageContext.Current.damage;
            if (source == null || victim == null || active || !RougeLikeDamageInfo.CanTrigger(parent, DamageType_RougeLike.REFLECTION) || damage <= 0f || multiplier <= 0f) return;
            active = true;
            try { var inherited = parent as RougeLikeDamageInfo; source.TakeDamage(victim, new RougeLikeDamageInfo(type, damage * multiplier, DamageType_RougeLike.REFLECTION, trueDamage || type == RwbpType.N || (inherited != null && inherited.realDmg)).InheritChain(parent)); }
            finally { active = false; }
        }
    }
    public abstract class MemeHeightEffect : MissingMemeScript
    {
        readonly HashSet<Transform> scaled = new HashSet<Transform>();
        float refreshTimer;
        protected abstract float HeightMultiplier { get; }
        void Refresh()
        {
            foreach (var worker in AgentManager.instance.GetAgentList().Cast<WorkerModel>().Concat(OfficerManager.instance.GetOfficerList().Cast<WorkerModel>()))
            {
                var unit = worker == null ? null : worker.GetWorkerUnit();
                if (unit == null || unit.gameObject == null) continue;
                var transform = unit.gameObject.transform;
                if (!scaled.Add(transform)) continue;
                var scale = transform.localScale;
                transform.localScale = new Vector3(scale.x, scale.y * HeightMultiplier, scale.z);
            }
        }
        public override void OnGet() { base.OnGet(); Refresh(); }
        public override void OnStageStart() { Refresh(); }
        public override void OnFixedUpdate() { refreshTimer -= Time.deltaTime; if (refreshTimer <= 0f) { refreshTimer = 1f; Refresh(); } }
        public override void OnRelease()
        {
            foreach (var transform in scaled)
            {
                if (transform == null) continue;
                var scale = transform.localScale;
                transform.localScale = new Vector3(scale.x, scale.y / HeightMultiplier, scale.z);
            }
            scaled.Clear();
        }
    }

    static class MemeArmorRules
    {
        [ThreadStatic] static bool findingHighest;
        public static DefenseInfo Armor(WorkerModel worker)
        {
            return worker == null || worker.Equipment == null || worker.Equipment.armor == null || worker.Equipment.armor.metaInfo == null ? null : worker.Equipment.armor.GetDefense(worker);
        }

        public static DefenseInfo Apply(ArmorModel armor, DefenseInfo original)
        {
            var d = original.Copy();
            var held = MemeManager.instance.current_list;
            int redistribution = held.Count(m => m.metaInfo != null && m.metaInfo.id == 1001);
            if (redistribution > 0)
            {
                float min = Math.Min(Math.Min(d.R, d.W), Math.Min(d.B, d.P));
                float amount = .3f * redistribution;
                if (d.P == min) d.P -= amount;
                else if (d.B == min) d.B -= amount;
                else if (d.W == min) d.W -= amount;
                else d.R -= amount;
            }
            int ductility = held.Count(m => m.metaInfo != null && m.metaInfo.id == 1002);
            if (ductility > 0)
            {
                float reduction = .1f * ductility;
                d.R = Math.Max(0f, d.R - reduction); d.W = Math.Max(0f, d.W - reduction);
                d.B = Math.Max(0f, d.B - reduction); d.P = Math.Max(0f, d.P - reduction);
            }
            if (held.Any(m => m.metaInfo != null && m.metaInfo.id == 1003))
            {
                decimal sum = (decimal)d.R + (decimal)d.W + (decimal)d.B + (decimal)d.P;
                float avg = (float)(Math.Floor(sum * 2.5m) / 10m + .1m);
                d.R = d.W = d.B = d.P = avg;
            }
            var constraint = held.FirstOrDefault(m => m.metaInfo != null && m.metaInfo.id == 1004);
            var script = constraint == null ? null : constraint.script as Meme_1004;
            if (script != null)
            {
                switch (script.IndexFor(armor)) { case 0: d.R -= .6f; break; case 1: d.W -= .6f; break; case 2: d.B -= .6f; break; default: d.P -= .6f; break; }
            }
            if (held.Any(m => m.metaInfo != null && m.metaInfo.id == 10011))
            {
                if (d.R + d.W + d.B + d.P <= 2.5f)
                {
                    d.R = Math.Max(.1f, d.R - .2f); d.W = Math.Max(.1f, d.W - .2f);
                    d.B = Math.Max(.1f, d.B - .2f); d.P = Math.Max(.1f, d.P - .2f);
                }
                else
                {
                    d.R = Math.Min(1.5f, d.R + .3f); d.W = Math.Min(1.5f, d.W + .3f);
                    d.B = Math.Min(1.5f, d.B + .3f); d.P = Math.Min(1.5f, d.P + .3f);
                }
            }
            var defenseLine = held.FirstOrDefault(m => m.metaInfo != null && m.metaInfo.id == 1006);
            var defenseLineScript = defenseLine == null ? null : defenseLine.script as Meme_1006;
            if (!findingHighest && defenseLineScript != null)
            {
                findingHighest = true;
                try
                {
                    float r = d.R, w = d.W, b = d.B, p = d.P;
                    foreach (var other in InventoryModel.Instance.GetAllEquipmentList().OfType<ArmorModel>())
                    {
                        if (other == null || other == armor || other.metaInfo == null || other.metaInfo.defenseInfo == null) continue;
                        var value = other.owner == null ? Apply(other, other.metaInfo.defenseInfo) : other.GetDefense(other.owner);
                        if (value != null) { r = Math.Min(r, value.R); w = Math.Min(w, value.W); b = Math.Min(b, value.B); p = Math.Min(p, value.P); }
                    }
                    switch (defenseLineScript.IndexFor(armor)) { case 0: d.R = r; break; case 1: d.W = w; break; case 2: d.B = b; break; default: d.P = p; break; }
                }
                finally { findingHighest = false; }
            }
            return d;
        }
    }
}
