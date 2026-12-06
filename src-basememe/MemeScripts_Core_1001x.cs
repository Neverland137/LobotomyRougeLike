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
    public class Meme_10011 : MemeScriptBase
    {
    }

    [Serializable]
    public class Meme_10012 : MemeScriptBase
    {
        static void Apply(UnitModel actor, DamageInfo dmg)
        {
            if (!(actor is WorkerModel)) return;
            float value = dmg.GetDamage();
            if (value < 8f) value = 8f;
            else if (value > 25f) value *= 3f;
            dmg.min = dmg.max = value;
        }
        public override void WorkerTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg) { Apply(actor, dmg); }
        public override void CreatureTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg) { Apply(actor, dmg); }
    }

    [Serializable]
    public class Meme_10013 : MemeScriptBase
    {
        public override void OnSpecialDamageResolved(float value, UnitModel actor, UnitModel victim, DamageInfo dmg)
        {
            var worker = actor as WorkerModel;
            var special = dmg as RougeLikeDamageInfo;
            if (worker == null || value <= 0f || special == null || (special.rougeType != DamageType_RougeLike.ADDITIONAL && special.rougeType != DamageType_RougeLike.CRITICAL && special.rougeType != DamageType_RougeLike.REFLECTION)) return;
            worker.RecoverHP(value * .10f);
            worker.RecoverMental(value * .10f);
        }
    }

    [Serializable]
    public class Meme_10014 : MemeScriptBase
    {
        float timer = 10;
        public override void OnFixedUpdate()
        {
            timer -= Time.deltaTime;
            if (timer < 0)
            {
                timer = 10;
                NewGameMode.Harmony_Patch.LogInfo("GestaltStart");
                foreach (Sefira sefira in PlayerModel.instance.GetOpenedAreaList())
                {
                    NewGameMode.Harmony_Patch.LogInfo("Gestalt1");
                    foreach (PassageObjectModel passage in sefira.passageList)
                    {
                        NewGameMode.Harmony_Patch.LogInfo("Gestalt2");
                        List<AgentModel> agents = passage.GetEnteredTargets().Select(n => n.GetUnit()).OfType<AgentModel>().Where(a => !a.IsDead()).ToList();
                        if (agents.Count == 0) continue;
                        float hpAll = agents.Sum(a => a.hp), mpAll = agents.Sum(a => a.mental);
                        foreach (AgentModel agent in agents) { agent.hp = hpAll / agents.Count; agent.mental = mpAll / agents.Count; }
                    }
                }
            }
        }
    }

    [Serializable]
    public class Meme_10015 : MemeScriptBase
    {
        public override void OnStageRelease()
        {
            object value;
            allMemeGameDataDic.TryGetValue(20000003, out value);
            int deaths = value is int ? (int)value : 0;
            Meme_GameDataSave(new Dictionary<string, object> {
                { "day", S1Flow.Run == null ? 0 : S1Flow.Run.runDay + 1 },
                { "eligible", deaths == 0 },
                { "claimed", false }
            });
        }

        public override void OnFixedUpdate()
        {
            var state = Meme_GameDataRead() as Dictionary<string, object>;
            if (state == null || S1Flow.Run == null || (int)state["day"] != S1Flow.Run.runDay ||
                !(bool)state["eligible"] || (bool)state["claimed"]) return;
            DayLoop.ShowSolidarityChoice(this, state);
        }
    }

    
    [Serializable]
    public class Meme_10017 : MemeScriptBase
    {
        sealed class WatchStatBuf : UnitStatBuf
        {
            public WatchStatBuf() : base(float.MaxValue) { duplicateType = BufDuplicateType.UNLIMIT; }
        }
        float shieldTimer = 6f;
        float refreshTimer;
        static IEnumerable<WorkerModel> Workers()
        {
            return AgentManager.instance.GetAgentList().Cast<WorkerModel>().Concat(OfficerManager.instance.GetOfficerList().Cast<WorkerModel>());
        }
        void RefreshStats()
        {
            bool held = MemeManager.instance.current_list.Any(m => m.metaInfo != null && m.metaInfo.id == 10017);
            foreach (var worker in Workers())
            {
                if (worker == null) continue;
                foreach (var old in worker.GetUnitBufList().OfType<WatchStatBuf>().ToArray()) worker.RemoveUnitBuf(old);
                if (!held)
                {
                    foreach (var shield in worker.GetUnitBufList().OfType<Scorched_Earth_Tactics_BarrierBuf>().ToArray()) worker.RemoveUnitBuf(shield);
                    continue;
                }
                if (worker.IsDead()) continue;
                var buf = new WatchStatBuf();
                var agent = worker as AgentModel;
                if (agent != null)
                {
                    buf.primaryStat.hp = -(int)(agent.primaryStat.hp * .5f);
                    buf.primaryStat.mental = -(int)(agent.primaryStat.mental * .5f);
                }
                else
                {
                    buf.maxHp = -(int)(worker.maxHp * .5f);
                    buf.maxMental = -(int)(worker.maxMental * .5f);
                }
                worker.AddUnitBuf(buf);
            }
        }
        public override void OnGet() { shieldTimer = 6f; RefreshStats(); }
        public override void OnStageStart() { shieldTimer = 6f; RefreshStats(); }
        public override void OnRelease() { RefreshStats(); }
        public override void OnFixedUpdate()
        {
            refreshTimer -= Time.deltaTime;
            if (refreshTimer <= 0f) { refreshTimer = 1f; RefreshStats(); }
            shieldTimer -= Time.deltaTime;
            if (shieldTimer <= 0f)
            {
                shieldTimer = 6f;
                foreach (var worker in Workers())
                    if (worker != null && !worker.IsDead() && worker.GetUnitBufByName("Scorched_Earth_Tactics_BarrierBuf") == null)
                        worker.AddUnitBuf(new Scorched_Earth_Tactics_BarrierBuf());
            }
        }

        public class Scorched_Earth_Tactics_BarrierBuf : UnitBuf
        {
            bool used;
            BarrierEffect barrierEffect;
            public Scorched_Earth_Tactics_BarrierBuf()
            {
                this.type = UnitBufType.UNKNOWN;
                this.duplicateType = BufDuplicateType.UNLIMIT;
                this.remainTime = float.MaxValue;
            }
            public override void Init(UnitModel model)
            {
                base.Init(model);
                if (model is WorkerModel)
                {
                    barrierEffect = global::BarrierEffect.MakeBarrier(model as WorkerModel);
                    barrierEffect.SetRemainRate(1f);
                    barrierEffect.SetRwbpType(RwbpType.A);
                }
                else
                {
                    Destroy();
                }
            }

            public override void FixedUpdate()
            {
                if (used) Destroy();
            }
            public override float OnTakeDamage(UnitModel attacker, DamageInfo damageInfo)
            {
                if (used || damageInfo == null || damageInfo.max <= 0f) return 1f;
                used = true;
                if (barrierEffect != null) barrierEffect.OnCrack();
                return 0f;
            }

            public override void OnDestroy()
            {
                base.OnDestroy();
                if (barrierEffect != null) barrierEffect.OnBreak();
            }
        }
    }

    [Serializable]
    public class Meme_10018 : MemeScriptBase
    {
        bool alreadyGetAward = false;

        public override void OnStageStart()
        {
            alreadyGetAward = false;
        }
        public override void OnFixedUpdate()
        {
            if (GameManager.currentGameManager == null || GameManager.currentGameManager.PlayTime >= 180f || alreadyGetAward)
            {
                return;
            }
            if (EnergyModel.instance.GetEnergy() >= StageTypeInfo.instnace.GetEnergyNeed(PlayerModel.instance.GetDay()))
            {
                int[] rate = { 0, 1, 0 };
                alreadyGetAward = true;
                EnergyAndOverload_Patch.Award_GetEquipment(rate, 1, angela: true);
            }
        }
    }

    [Serializable]
    public class Meme_10019 : MemeScriptBase
    {
    }
}
