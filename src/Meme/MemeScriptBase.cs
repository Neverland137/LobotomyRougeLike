using System;
using System.Collections.Generic;
using System.Linq;

namespace NewGameMode
{
    [Serializable]
    public class MemeScriptBase
    {
        
        public MemeModel model;
        public bool init = false;
        public const int BuffCountDisabled = -99999;
        public int buffCount = BuffCountDisabled;
        public static Dictionary<int, object> allMemeGameDataDic = new Dictionary<int, object>();

        

        public void SetModel(MemeModel m)
        {
            model = m;
            RefreshBuffCount();
        }

        public void RefreshBuffCount() { buffCount = GetBuffCount(model == null ? null : model.metaInfo); }
        public static int GetBuffCount(MemeInfo info)
        {
            if (info == null) return BuffCountDisabled;
            if (info.id == 10008) return Math.Min(10, WonderModel.instance.money / 50);
            if (info.id == 10020)
                return Math.Min(10, MemeManager.instance.current_list.Count(m => m != null && m.metaInfo != null && m.metaInfo.curse));
            if (info.id == 10037)
                return MemeManager.instance.current_list.Count(m => m != null && m.metaInfo != null && m.metaInfo.curse);
            if (info.id == 10039)
                return CreatureManager.instance == null ? 0 : CreatureManager.instance.GetCreatureList().Count(c => c != null && c.metaInfo != null && c.metaInfo.GetRiskLevel() == RiskLevel.ALEPH);
            if (info.suit == 3 || info.id == 9801) { object count; return allMemeGameDataDic.TryGetValue(20000000, out count) && count is int ? (int)count : 0; }
            if (info.suit == 5 || info.id == 9802) return MissingMemeRuntime.DiceRollCount;
            if (info.id == 9803) return OfficerManager.instance.GetOfficerList().Count(o => o != null && !o.IsDead());
            return BuffCountDisabled;
        }

        public void Init()
        {
            if (!init)
            {
                OnInit();
                init = true;
            }
        }

        public virtual void OnInit()
        {

        }
        public virtual void OnGet()
        {
            Harmony_Patch.logger.Info("GetMeme:" + model.metaInfo.sprite_name);
        }

        public virtual void OnRelease()
        {
        }

        /// <summary>
        /// 不要直接给予模因奖励，否则会导致ESC界面卡死。
        /// </summary>
        public virtual void OnStageStart()
        {
        }

        public virtual void OnActivateOverload()
        {

        }

        //检查后发现OnStageRelease的模因效果均不生效，更换多个patch点未果，放弃。
        public virtual void OnStageRelease()
        {
            
        }
        

        public virtual void OnPrepareWeapon(UnitModel actor)
        {
        }

        public virtual void OnCancelWeapon(UnitModel actor)
        {
        }

        public virtual void OnAttackStart(UnitModel actor, UnitModel target)
        {
        }

        public virtual void OnAttackEnd(UnitModel actor, UnitModel target)
        {
        }

        public virtual void OnKillTargetWorker(UnitModel actor, UnitModel target)
        {
        }

        public virtual void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            
        }

        public virtual bool IsCriticalDispatcher { get { return false; } }
        public virtual void BeforeCritical(UnitModel actor, UnitModel target, DamageInfo dmg) { }

        public virtual void OnGiveDamageAfter(UnitModel actor, UnitModel target, DamageInfo dmg)
        {
        }

        public virtual void WorkerTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg)
        {
        }

        public virtual void OnWorkerTakeDamage_After(float value, UnitModel actor, UnitModel victim, RwbpType type)
        {
        }

        public virtual void OnSpecialDamageResolved(float value, UnitModel actor, UnitModel victim, DamageInfo damage)
        {
        }

        public virtual void OnRabbitTakeDamage_After(float value, UnitModel actor, UnitModel victim, RwbpType type)
        {
        }

        public virtual float DamageLimit(UnitModel actor, WorkerModel victim, float original)
        {
            return float.PositiveInfinity;
        }

        public virtual bool TryPreventDeath(AgentModel agent) { return false; }
        public virtual bool TryRedirectFatalDamage(UnitModel actor, WorkerModel victim, DamageInfo dmg) { return false; }

        public virtual void CreatureTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg)//在异想体被扣减血量后才生效
        {
        }

        public virtual void OnCreatureTakeDamage_After(float value, UnitModel actor, UnitModel victim, RwbpType type)
        {
        }

        public virtual void OnCreatureSuppressed(CreatureModel creature)
        {
        }

        public virtual void OnWorkerDie(WorkerModel worker)
        {
        }

        public virtual DefenseInfo GetDefense(UnitModel actor)
        {
            if (actor is WorkerModel)
            {
                return actor.Equipment.armor.metaInfo.defenseInfo.Copy();
            }
            else if (actor is CreatureModel)
            {
                return (actor as CreatureModel).metaInfo.defenseTable.GetDefenseInfo();
            }
            else
            {
                return (actor as RabbitModel).defense;
            }
        }

        public virtual float GetDamageFactor()
        {
            return 1f;
        }

        
        public virtual DamageInfo GetWorkerDamage(WorkerModel actor)
        {
            return actor.Equipment.weapon.metaInfo.damageInfo.Copy();
        }
        

        public virtual void OnFixedUpdate()
        {
        }

        public virtual float GetWorkProbSpecialBonus(UnitModel actor, SkillTypeInfo skill)
        {
            return 0f;
        }

        public virtual float CreatureWorkProbBonus(CreatureModel creature) { return 0f; }
        public virtual void RabbitTakeDamage(UnitModel actor, UnitModel victim, ref DamageInfo dmg) { }

        public virtual void OnHeal(bool isMental, float amount)
        {
        }

        public virtual int WonderAdder()
        {
            return 0;
        }

        public virtual float WonderTimes()//与难度系统的奇思倍率成加算
        {
            return 0f;
        }

        public virtual int BulletAdder()
        {
            return 0;
        }
        public virtual int MaxEnergyAdder()
        {
            return 0;
        }
        public virtual float MaxEnergyTimes()
        {
            return 1f;
        }
        /// <summary>
        /// 员工受到的伤害增加
        /// </summary>
        /// <returns></returns>
        public virtual int AgentDamageAdder()
        {
            return 0;
        }
        /// <summary>
        /// 员工受到的伤害倍率
        /// </summary>
        /// <returns></returns>
        public virtual float AgentDamageTimes()
        {
            return 1f;
        }
        public virtual int OverloadAdder()
        {
            return 0;
        }
        public virtual float WorkSuccessAdder()
        {
            return 0f;
        }
        public virtual float CreatureMaxHPTimes()
        {
            return 1f;
        }
        public virtual int CreatureTiredTimeAdder()
        {
            return 0;
        }
        public virtual float FurnaceBoomAdder()
        {
            return 0f;
        }
        public virtual float UpGrade1RecipeProbAdder()
        {
            return 0f;
        }


        /// <summary>
        /// 用于存储单个模因的“当局数据”，例如“本局游戏中，员工死亡数”。
        /// 对于不同模因，该数据不同，所以不能使用static。。
        /// </summary>
        /// <param name="data"></param>
        public void Meme_GameDataSave(object data, int instanceId = -1)
        {
            try
            {
                if (instanceId != -1)
                {
                    if (allMemeGameDataDic.ContainsKey(instanceId))
                    {
                        allMemeGameDataDic[instanceId] = data;
                    }
                    else
                    {
                        allMemeGameDataDic.Add(instanceId, data);
                    }
                }
                else
                {
                    if (allMemeGameDataDic.ContainsKey(model.instanceId))
                    {
                        allMemeGameDataDic[model.instanceId] = data;
                    }
                    else
                    {
                        allMemeGameDataDic.Add(model.instanceId, data);
                    }
                }
            }
            catch (Exception e)
            {
                Harmony_Patch.logger.Error(e);
            }
        }


        /// <summary>
        /// 用于读取模因的“当局数据”，例如“本局游戏中，员工死亡数”
        /// </summary>
        public object Meme_GameDataRead(int instanceId = -1)
        {
            object result = null;
            if (allMemeGameDataDic.Count != 0)
            {
                if (instanceId != -1)
                {
                    allMemeGameDataDic.TryGetValue(instanceId, out result);
                }
                else
                {
                    allMemeGameDataDic.TryGetValue(model.instanceId, out result);
                }
            }
            
            return result;
        }

        public List<AgentModel> GetAgentsWithRequire(int equip_id = -1, RwbpType weapon_rwbp = (RwbpType)999999, SefiraEnum sefira = SefiraEnum.DUMMY, bool statisfy_all_require = false)
        {
            List<AgentModel> agents = [];
            List<AgentModel> equip_agents = [];
            List<AgentModel> rwbp_agents = [];
            List<AgentModel> sefira_agents = [];

            foreach (AgentModel agent in AgentManager.instance.GetAgentList())
            {
                if (agent.Equipment.weapon.metaInfo.id == equip_id)
                {
                    equip_agents.Add(agent);
                }
                if (agent.Equipment.armor.metaInfo.id == equip_id)
                {
                    equip_agents.Add(agent);
                }
                foreach (EGOgiftModel gift in agent.Equipment.gifts.addedGifts)
                {
                    if (gift.metaInfo.id == equip_id)
                    {
                        equip_agents.Add(agent);
                    }
                }

                if (agent.Equipment.weapon.GetDamage(agent).type == weapon_rwbp)
                {
                    rwbp_agents.Add(agent);
                }

                if (agent.currentSefiraEnum == sefira)
                {
                    sefira_agents.Add(agent);
                }
            }

            if (statisfy_all_require)
            {
                if (equip_agents.Count != 0)
                {
                    foreach (AgentModel agent2 in equip_agents)
                    {
                        if (rwbp_agents.Contains(agent2) && sefira_agents.Contains(agent2))
                        {
                            agents.Add(agent2);
                        }
                    }
                }
            }
            else
            {
                foreach (AgentModel agent3 in equip_agents)
                {
                    agents.Add(agent3);
                }
                foreach (AgentModel agent4 in rwbp_agents)
                {
                    if (!agents.Contains(agent4))
                    {
                        agents.Add(agent4);
                    }
                }
                foreach (AgentModel agent5 in sefira_agents)
                {
                    if (!agents.Contains(agent5))
                    {
                        agents.Add(agent5);
                    }
                }
            }
            return agents;
        }

        

        public List<CreatureModel> GetCreaturesWithRequire(int qli_max = 999, int qli_current = 999, SefiraEnum sefira = SefiraEnum.DUMMY, bool statisfy_all_require = false)
        {
            List<CreatureModel> creatures = [];
            List<CreatureModel> qli_max_creatures = [];
            List<CreatureModel> qli_current_creatures = [];
            List<CreatureModel> sefira_creatures = [];

            foreach (CreatureModel creature in CreatureManager.instance.GetCreatureList())
            {
                if (creature.metaInfo.qliphothMax == qli_max)
                {
                    qli_max_creatures.Add(creature);
                }

                if (creature.qliphothCounter == qli_current)
                {
                    qli_current_creatures.Add(creature);
                }

                if (creature.sefira.sefiraEnum == sefira)
                {
                    sefira_creatures.Add(creature);
                }
            }

            if (statisfy_all_require)
            {
                if (qli_max_creatures.Count != 0)
                {
                    foreach (CreatureModel creature in qli_max_creatures)
                    {
                        if (qli_current_creatures.Contains(creature) && sefira_creatures.Contains(creature))
                        {
                            creatures.Add(creature);
                        }
                    }
                }
            }
            else
            {
                foreach (CreatureModel creature in qli_max_creatures)
                {
                    creatures.Add(creature);
                }
                foreach (CreatureModel creature in qli_current_creatures)
                {
                    if (!creatures.Contains(creature))
                    {
                        creatures.Add(creature);
                    }
                }
                foreach (CreatureModel creature in sefira_creatures)
                {
                    if (!creatures.Contains(creature))
                    {
                        creatures.Add(creature);
                    }
                }
            }
            return creatures;
        }

        public static RwbpType RandomDmgType()
        {
            float random = UnityEngine.Random.value;
            RwbpType type;
            if (random <= 0.25f)
            {
                type = RwbpType.R;
            }
            else if (random <= 0.5f)
            {
                type = RwbpType.W;
            }
            else if (random <= 0.75f)
            {
                type = RwbpType.B;
            }
            else
            {
                type = RwbpType.P;
            }
            return type;
        }

        public static RwbpType WeakDmgType(UnitModel target)
        {
            RwbpType result = RwbpType.R;

            if (target.defense != null)
            {
                float weak = target.defense.R;
                if (target.defense.W > weak)
                {
                    result = RwbpType.W;
                    weak = target.defense.W;
                }
                if (target.defense.B > weak)
                {
                    result = RwbpType.B;
                    weak = target.defense.B;
                }
                if (target.defense.P > weak)
                {
                    result = RwbpType.P;
                    weak = target.defense.P;
                }
            }

            return result;
        }

        public static void WriteInGameLog(string text)
        {
            Notice.instance.Send("AddSystemLog", new object[] { text });
        }

    }

    public enum DamageType_RougeLike
    {
        ADDITIONAL,
        CRITICAL,
        NULL,
        REFLECTION
    }

    public class RougeLikeDamageInfo : DamageInfo
    {
        public DamageType_RougeLike rougeType;
        public bool realDmg = false;
        public bool outgoingDispatched;
        public bool generatedDirect;
        public int chainMask;
        public static int Mask(DamageType_RougeLike type) { return type == DamageType_RougeLike.NULL ? 0 : 1 << (int)type; }
        public static int Chain(DamageInfo damage) { var special = damage as RougeLikeDamageInfo; return special == null ? 0 : special.chainMask; }
        public static bool CanTrigger(DamageInfo damage, DamageType_RougeLike type) { return (Chain(damage) & Mask(type)) == 0; }
        public RougeLikeDamageInfo InheritChain(DamageInfo damage) { chainMask |= Chain(damage); return this; }
        // 必须调用基类的构造函数
        public RougeLikeDamageInfo(RwbpType type, int min, int max, DamageType_RougeLike rougeType = DamageType_RougeLike.NULL, bool realDmg = false)
            : base(realDmg && type == RwbpType.N ? RwbpType.R : type, min, max)
        {
            this.rougeType = rougeType;
            chainMask = Mask(rougeType) | (MemeDamageContext.Current == null ? 0 : Chain(MemeDamageContext.Current.damage));
            if (realDmg)
            {
                this.realDmg = true;
            }
        }

        public RougeLikeDamageInfo(RwbpType type, float dmg, DamageType_RougeLike rougeType = DamageType_RougeLike.NULL, bool realDmg = false)
            : base(realDmg && type == RwbpType.N ? RwbpType.R : type, dmg)
        {
            this.rougeType = rougeType;
            chainMask = Mask(rougeType) | (MemeDamageContext.Current == null ? 0 : Chain(MemeDamageContext.Current.damage));
            if (realDmg)
            {
                this.realDmg = true;
            }
        }
    }

    public sealed class SpecialDamageState
    {
        public UnitModel victim;
        public DamageInfo damage;
        public bool dispatchAfter;
        public bool isSpecial;
        public bool hasResolved;
        public float resolved;
        public bool limited;
        public float limit;
        public float hpBefore;
        public float mentalBefore;
        public bool hasRaw;
        public float raw;
    }

    public static class MemeDamageContext
    {
        sealed class RawDamage { public WeakReference damage; public float value; }
        [ThreadStatic] static List<RawDamage> rawDamage;
        [ThreadStatic] static List<SpecialDamageState> stack;
        public static SpecialDamageState Current { get { return stack == null || stack.Count == 0 ? null : stack[stack.Count - 1]; } }
        public static void Push(SpecialDamageState state) { if (stack == null) stack = new List<SpecialDamageState>(); stack.Add(state); }
        public static void Record(UnitModel victim, float value)
        {
            var state = Current;
            if (state != null && state.victim == victim) { state.resolved = Math.Max(0f, value); state.hasResolved = true; }
        }
        public static void RememberRaw(DamageInfo damage, float value)
        {
            if (damage == null) return;
            if (rawDamage == null) rawDamage = new List<RawDamage>();
            for (int i = rawDamage.Count - 1; i >= 0; i--)
                if (!rawDamage[i].damage.IsAlive || ReferenceEquals(rawDamage[i].damage.Target, damage)) rawDamage.RemoveAt(i);
            rawDamage.Add(new RawDamage { damage = new WeakReference(damage), value = value });
        }
        public static bool TryGetRaw(DamageInfo damage, out float value)
        {
            if (rawDamage != null)
                for (int i = rawDamage.Count - 1; i >= 0; i--)
                    if (ReferenceEquals(rawDamage[i].damage.Target, damage)) { value = rawDamage[i].value; return true; }
            value = 0f; return false;
        }
        public static void Pop(SpecialDamageState state)
        {
            if (stack == null || state == null) return;
            int index = stack.LastIndexOf(state);
            if (index < 0)
            {
                // A nested damage path can abort its postfix after the outer
                // context has already been popped.  Never throw here: the
                // exception would leave the remaining damage chain unprocessed.
                Harmony_Patch.LogWarning("[LobotomyRougeLike] meme damage context pop missed state=" + (state.victim == null ? "null" : state.victim.instanceId.ToString()) + " depth=" + stack.Count);
                return;
            }
            if (index != stack.Count - 1)
                Harmony_Patch.LogWarning("[LobotomyRougeLike] meme damage context out-of-order pop state=" + (state.victim == null ? "null" : state.victim.instanceId.ToString()) + " index=" + index + " depth=" + stack.Count);
            stack.RemoveAt(index);
        }
    }

    
}
