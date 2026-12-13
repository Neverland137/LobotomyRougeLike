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
    public class Meme_10001 : MemeScriptBase
    {
        public override void WorkerTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg)
        {
            if (dmg.type == RwbpType.P)
            {
                dmg.type = RwbpType.R;
            }
        }
    }

    [Serializable]
    public class Meme_10002 : MemeScriptBase
    {
        public override void WorkerTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg)
        {
            if (dmg.type == RwbpType.B)
            {
                dmg.type = RwbpType.W;
            }
        }
    }

    [Serializable]
    public class Meme_10003 : MemeScriptBase
    {
        AgentModel target = null;
        sealed class LeaderStatBuf : UnitStatBuf
        {
            public LeaderStatBuf() : base(float.MaxValue) { duplicateType = BufDuplicateType.UNLIMIT; }
        }

        void RefreshLeader()
        {
            var agents = AgentManager.instance.GetAgentList();
            foreach (var agent in agents)
            {
                if (agent == null) continue;
                foreach (var old in agent.GetUnitBufList().OfType<LeaderStatBuf>().ToArray()) agent.RemoveUnitBuf(old);
            }
            target = agents.Where(a => a != null && !a.IsDead())
                .OrderByDescending(a => a.originFortitudeStat + a.originJusticeStat + a.originPrudenceStat + a.originTemperanceStat)
                .ThenBy(a => a.instanceId).FirstOrDefault();
            if (target == null) return;
            var buf = new LeaderStatBuf();
            buf.primaryStat.hp = (int)(target.primaryStat.hp * 0.3f);
            buf.primaryStat.mental = (int)(target.primaryStat.mental * 0.3f);
            buf.primaryStat.work = (int)(target.primaryStat.work * 0.3f);
            buf.primaryStat.battle = (int)(target.primaryStat.battle * 0.3f);
            target.AddUnitBuf(buf);
        }
        public override void OnGet() { RefreshLeader(); }
        public override void OnStageStart() { RefreshLeader(); }
        public override void OnRelease()
        {
            if (target != null) foreach (var old in target.GetUnitBufList().OfType<LeaderStatBuf>().ToArray()) target.RemoveUnitBuf(old);
            target = null;
        }

        public override void OnWorkerDie(WorkerModel worker)
        {
            if (worker != null && target != null && worker.instanceId == target.instanceId)
            {
                foreach (AgentModel agent in AgentManager.instance.GetAgentList())
                {
                    if (agent != null && agent != target && !agent.IsDead() && !agent.IsPanic())
                    {
                        HorrorDamage(4,agent);
                    }
                }
            }
        }

        public void HorrorDamage(int level, AgentModel agent)
        {
            if (agent.IsCrazy())
            {
                return;
            }
            if (agent.GetUnit() != null && agent.GetUnit().agentUI != null) agent.GetUnit().agentUI.EncounterActivate(level);
            
            float num2 = 0f;
            switch (level)
            {
                case 0:
                case 1:
                    num2 = 0f;
                    break;
                case 2:
                    num2 = 10f;
                    break;
                case 3:
                    num2 = 30f;
                    break;
                case 4:
                    num2 = 60f;
                    break;
                case 5:
                case 6:
                    num2 = 100f;
                    break;
            }
            int num3 = (int)((float)agent.maxMental * num2 / 100f);
            if (num3 > 0)
            {
                agent.TakeDamageWithoutEffect(target, new global::DamageInfo(global::RwbpType.W, (float)num3));
            }
            agent.GetUnit().SpeechHorrorLyric(level);
            if (agent.IsPanic())
            {
                agent.GetUnit().SpeechDefaultLyricForce();
            }
            global::Notice.instance.Send(global::NoticeName.HorrorDamage, new object[]
            {
                agent
            });
        }
    }

    [Serializable]
    public class Meme_10004 : MemeScriptBase
    {


        sealed class ScreenStatBuf : UnitStatBuf
        {
            public ScreenStatBuf() : base(float.MaxValue) { duplicateType = BufDuplicateType.UNLIMIT; }
        }
        float timer;
        void Refresh(bool remove = false)
        {
            bool held = !remove && MemeManager.instance.current_list.Any(m => m.metaInfo != null && m.metaInfo.id == 10004);
            foreach (AgentModel target in AgentManager.instance.GetAgentList())
            {
                if (target == null) continue;
                foreach (var old in target.GetUnitBufList().OfType<ScreenStatBuf>().ToArray()) target.RemoveUnitBuf(old);
                if (!held || target.IsDead() || Camera.main == null || !CheckCamera(target)) continue;
                var buf = new ScreenStatBuf();
                buf.primaryStat.hp = (int)(target.primaryStat.hp * .5f);
                buf.primaryStat.mental = (int)(target.primaryStat.mental * .5f);
                buf.primaryStat.work = (int)(target.primaryStat.work * .5f);
                buf.primaryStat.battle = (int)(target.primaryStat.battle * .5f);
                target.AddUnitBuf(buf);
            }
        }
        public override void OnGet() { base.OnGet(); Refresh(); }
        public override void OnStageStart() { Refresh(); }
        public override void OnRelease() { Refresh(true); }
        public override void OnFixedUpdate() { timer -= Time.deltaTime; if (timer <= 0f) { timer = .2f; Refresh(); } }

        public bool CheckCamera(AgentModel agent)
        {
            bool result = false;

            float orthographicSize = Camera.main.orthographicSize;
            float aspect = Camera.main.aspect;
            Vector2 vector = Camera.main.transform.position;
            float num = orthographicSize * aspect;
            float num2 = orthographicSize;

            if (vector.x + num > agent.GetCurrentViewPosition().x && vector.x - num < agent.GetCurrentViewPosition().x && vector.y + num2 > agent.GetCurrentViewPosition().y && vector.y - num2 < agent.GetCurrentViewPosition().y)
            {
                result = true;
            }

            return result;
        }
    }

    [Serializable]
    public class Meme_10005 : MemeScriptBase
    {
        public override void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            if (!(actor is AgentModel)) return;
            float multiplier = 1f + 0.3f * Mathf.Clamp01(Time.timeScale - 1f);
            dmg.min *= multiplier;
            dmg.max *= multiplier;
        }
    }

    [Serializable]
    public class Meme_10006 : MemeScriptBase
    {
        sealed class WitsStatBuf : UnitStatBuf
        {
            public WitsStatBuf() : base(float.MaxValue) { duplicateType = BufDuplicateType.UNLIMIT; }
        }
        float timer;
        void RefreshStats()
        {
            bool held = MemeManager.instance.current_list.Any(m => m.metaInfo != null && m.metaInfo.id == 10006);
            foreach (AgentModel agent in AgentManager.instance.GetAgentList())
            {
                if (agent == null) continue;
                foreach (var old in agent.GetUnitBufList().OfType<WitsStatBuf>().ToArray()) agent.RemoveUnitBuf(old);
                if (!held || agent.IsDead()) continue;
                var buf = new WitsStatBuf();
                buf.primaryStat.mental = (int)(agent.primaryStat.mental * .5f);
                buf.primaryStat.work = (int)(agent.primaryStat.work * .5f);
                buf.primaryStat.battle = (int)(agent.primaryStat.battle * .5f);
                agent.AddUnitBuf(buf);
            }
        }
        public override void OnGet() { RefreshStats(); }
        public override void OnStageStart() { RefreshStats(); }
        public override void OnRelease() { RefreshStats(); }
        public override void OnFixedUpdate() { timer -= Time.deltaTime; if (timer <= 0f) { timer = 1f; RefreshStats(); } }
        public override void WorkerTakeDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            if (actor is AgentModel && target is AgentModel)
            {
                if ((target as AgentModel).IsPanic())
                {
                    dmg.min = 0;
                    dmg.max = 0;
                }
            }
        }

    }

    [Serializable]
    public class Meme_10007 : MemeScriptBase
    {
        public override bool TryPreventDeath(AgentModel agent)
        {
            if (agent == null) return false;
            agent.hp = Math.Max(1f, agent.hp);
            if (agent.GetUnitBufByName("NoDieBuf") == null) agent.AddUnitBuf(new NoDieBuf(agent));
            return true;
        }
        public class NoDieBuf : UnitBuf
        {
            public float time = 30;
            WorkerModel worker;
            public NoDieBuf(WorkerModel workerModel)
            {
                this.type = UnitBufType.UNKNOWN;
                this.duplicateType = BufDuplicateType.UNLIMIT;
                this.remainTime = float.MaxValue;
                worker = workerModel;
            }

            public override float OnTakeDamage(UnitModel attacker, DamageInfo damageInfo)
            {
                damageInfo.min = 0;
                damageInfo.max = 0;
                return base.OnTakeDamage(attacker, damageInfo);
            }
            public override void FixedUpdate()
            {
                time -= Time.deltaTime;
                if (time <= 0)
                {
                    worker.Die();
                    this.Destroy();
                }
                base.FixedUpdate();
            }
        }
    }

    [Serializable]
    public class Meme_10008 : MemeScriptBase
    {
        public override void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            if (!(actor is AgentModel)) return;
            int cnt = Math.Min(10, WonderModel.instance.money / 50);
            dmg.min += dmg.min * 0.02f * cnt;
            dmg.max += dmg.max * 0.02f * cnt;
        }
        public override void WorkerTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg)
        {
            if (!(victim is AgentModel)) return;
            int cnt = Math.Min(10, WonderModel.instance.money / 50);
            dmg.min *= Math.Max(0f, 1f - 0.02f * cnt);
            dmg.max *= Math.Max(0f, 1f - 0.02f * cnt);
        }

    }

    [Serializable]
    public class Meme_10009 : MemeScriptBase
    {
        void EnforceSpeed()
        {
            if (GameManager.currentGameManager == null || GameManager.currentGameManager.state != GameState.PLAYING) return;
            if (GameManager.currentGameManager.gameSpeedLevel != 1) GameManager.currentGameManager.SetPlaySpeed(1);
            if (Time.timeScale != 1f) { Time.timeScale = 1f; Time.fixedDeltaTime = .02f; }
        }
        public override void OnGet() { EnforceSpeed(); }
        public override void OnStageStart() { EnforceSpeed(); }
        public override void OnFixedUpdate() { EnforceSpeed(); }
        public override void WorkerTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg)
        {
            if (!(victim is AgentModel)) return;
            dmg.min *= 0.8f;
            dmg.max *= 0.8f;
        }
    }
}
