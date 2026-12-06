using DG.Tweening.Plugins.Core.PathCore;
using Harmony;
using HPHelper;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;
using static CreatureMaxObserve;
using static NewGameMode.EnergyAndOverload_Patch.RGRandomEventManager;

namespace NewGameMode
{
    public class EnergyAndOverload_Patch
    {
        public static GameMode rougeLike = (GameMode)666666;

        public static List<AgentModel> panicAgentList = new List<AgentModel>();
        public static List<long> creatureList = new List<long>();

        /*
        public static GameObject rewardButton = new GameObject();
        public static GameObject rewardButton1 = new GameObject();
        public static GameObject rewardButton2 = new GameObject();
        public static GameObject rewardButton3 = new GameObject();
        public static List<GameObject> buttonList = new List<GameObject>() { rewardButton1, rewardButton2, rewardButton3 };
        */

        /// <summary>
        /// 随机事件的概率，依次为：奖励，恐慌员工，任务。商店概率独立。
        /// </summary>
        public static int[] randomEventRate = { 250, 250, 500 };
        /// <summary>
        /// 奖励依次为：装备，员工，LOB点，0级模因
        /// </summary>
        public static int[] randomAwardTypeRate = { 330, 330, 330, 10 };
        /// <summary>
        /// 依次为：H，W，A
        /// </summary>
        public static int[] randomAwardEquipmentRate = { 1000, 0, 0 };
        public static int[] randomAwardAgentStat = { 50, 71 };
        public static int[] randomAwardLOB = { 1, 4 };

        /// <summary>
        /// 疯员工装备，依次为：H，W，A
        /// </summary>
        public static int[] panicAgentEquipmentRate = { 0, 600, 400 };
        public static int[] panicAgentStat = { 101, 102 };
        /// <summary>
        /// 任务依次为：进行工作，获取能源，解锁观察信息，镇压异想体
        /// </summary>
        public static int[] missionTypeRate = {250, 250, 250, 250};//任务类型概率
        /// <summary>
        /// 出现1级任务的概率，剩下的是2级任务
        /// </summary>
        public static float missionLevel1Rate = 0.5f;//任务等级

        public static int[] missionRequireWork_Level1 = { 3, 4 };
        public static int[] missionRequireEnegry_Level1 = { 30, 50 };
        public static int[] missionRequireObserve_Level1 = { 4, 5 };
        public static int[] missionRequireSuppressHE_Level1 = { 3, 4 };
        public static int[] missionRequireSuppressWAW_Level1 = { 1, 2 };
        public static float missionRequireSuppressRate_Level1 = 0.5f;//决定镇压H还是W

        public static int[] missionRequireWork_Level2 = { 7, 9 };
        public static int[] missionRequireEnegry_Level2 = { 40, 80 };
        public static int[] missionRequireObserve_Level2 = { 8, 10 };
        public static int[] missionRequireSuppressWAW_Level2 = { 2, 3 };
        public static int[] missionRequireSuppressALEPH_Level2 = { 1, 2 };
        public static float missionRequireSuppressRate_Level2 = 0.5f;//决定镇压W还是A
        /// <summary>
        /// 奖励依次为：装备15%，员工25%，LOB点20%，奇思30%，模因10%
        /// </summary>
        public static int[] missionAwardTypeRate = { 150, 250, 201, 301, 101 };
        public static bool missionAdditionChoice_Level1 = false;

        public static int[] missionAwardEquipmentRate_Level1 = { 301, 700, 0 };
        public static int[] missionAwardAgentStat_Level1 = { 90, 102 };
        public static int[] missionAwardLOB_Level1 = { 30, 31 };
        public static int[] missionAwardWonder_Level1 = { 70, 71 };
        public static int[] missionAwardMemeRate_Level1 = { 700, 301 };

        public static int[] missionAwardEquipmentRate_Level2 = { 0, 500, 500 };
        public static int[] missionAwardAgentStat_Level2 = { 130, 131 };
        public static int[] missionAwardLOB_Level2 = { 50, 51 };
        public static int[] missionAwardWonder_Level2 = { 150, 151 };
        public static int[] missionAwardMemeRate_Level2 = { 0, 1000 };

        public static int missionAwardAgentCnt = 1;
        public static int memeAwardAgentCnt = 1;
        public static int missionAwardEquipCnt = 1;
        public static int memeAwardEquipCnt = 1;
        public static int missionAwardMemeCnt = 1;
        public static int memeAwardMemeCnt = 1;


        public static Sprite AngelaPortrait = null;
        public static UnityEngine.Color AngelaColor = UnityEngine.Color.white;

        public static void AddRougeLikeConversation(string text)
        {
            if (AngelaConversationUI.instance != null)
            {
                AngelaConversationUI.instance.AddAngelaMessage(text);
                return;
            }
            if (AngelaPortrait == null)
            {
                Texture2D texture2D = new Texture2D(2, 2);
                texture2D.LoadImage(File.ReadAllBytes(Harmony_Patch.path + "/Sprite/Angela"  + ".png"));
                AngelaPortrait = Sprite.Create(texture2D, new Rect(0f, 0f, (float)texture2D.width, (float)texture2D.height), new Vector2(0.5f, 0.5f));
            }
            if (AngelaColor == UnityEngine.Color.white)
            {
                ColorUtility.TryParseHtmlString("#8CDFFF", out AngelaColor);
            }
            SefiraConversationController.Instance.UpdateConversation(AngelaPortrait, AngelaColor, text);
        }


        [HPHelper(typeof(OrdealGenInfo), "GenerateOrdeals")]
        [HPPostfix]
        public static void BlockOriginOrdeal(ref List<OrdealBase> __result)
        {
            if (GlobalGameManager.instance.gameMode == rougeLike)
            {
                int day = PlayerModel.instance.GetDay() + 1;
                __result = new List<OrdealBase>();
                /*
                if (day <= 32)
                {
                    __result.Add(new MachineNoonOrdeal());
                }
                else if (day <= 34)
                {
                    new MachineNoonOrdeal().OnOrdealStart();
                    new OutterGodNoonOrdeal().OnOrdealStart();
                }
                else if (day <= 36)
                {
                    new MachineDuskOrdeal().OnOrdealStart();
                }
                else if (day <= 38)
                {
                    new FixerOrdeal(OrdealLevel.NOON).OnOrdealStart();
                    OrdealManager.instance.InitAvailableFixers();
                }
                else
                {
                    new FixerOrdeal(OrdealLevel.DUSK).OnOrdealStart();
                    OrdealManager.instance.InitAvailableFixers();
                }
                */
            }
        }
        [HPHelper(typeof(OrdealManager), "InitAvailableFixers")]
        [HPPostfix]
        public static void InitFixers()
        {
            if (GlobalGameManager.instance.gameMode == rougeLike)
            {
                OrdealManager.instance.availableFixers.Add(RwbpType.P);
            }
        }
        ///////////
        [HPHelper(typeof(CreatureOverloadManager), "OnStageStart")]
        [HPPostfix]
        public static void SetQliphothOverloadMax()
        {
            if (GlobalGameManager.instance.gameMode == rougeLike)
            {
                CreatureOverloadManager.instance.SetPrivateField("_qliphothOverloadMax", 4);
            }
        }

        // Need Manual Patch
        public static void SetOverloadMultiply()
        {
            try
            {
                if (GlobalGameManager.instance.gameMode == rougeLike)
                {
                    int num = CreatureOverloadManager.instance.GetPrivateField<int>("qliphothOverloadIsolateNum");
                    int overloadAdder = MemeManager.instance.OverloadAdder();
                    if (overloadlevel <= 2)
                    {
                        num = Mathf.RoundToInt(num * 0.3f);
                    }
                    else if (overloadlevel == 3)
                    {
                        num = 0;
                    }
                    else if (overloadlevel == 4)
                    {
                        num = Mathf.RoundToInt(num * 0.7f);
                    }
                    else if (overloadlevel == 5)
                    {
                    }
                    else if (overloadlevel >= 6)
                    {
                        num = Mathf.RoundToInt(num * 1.3f);
                    }
                    num += overloadAdder;
                    CreatureOverloadManager.instance.SetPrivateField("qliphothOverloadIsolateNum", num);
                }
            }
            catch (Exception ex)
            {
                File.WriteAllText(Harmony_Patch.path + "/OverloadMultiplyError.txt", ex.Message + Environment.NewLine + ex.StackTrace);
            }
        }
        ///////////
        static int overloadlevel
        {
            get
            {
                return CreatureOverloadManager.instance.GetQliphothOverloadLevel() - 1;
            }
        }
        ///////////
        // Need Manual Patch

        /// <summary>
        /// 【没做3级任务的逻辑！！！3级任务会顶掉考验】
        /// </summary>
        public static void CallRandomEvent() { if (DayLoop.Active) DayLoop.Level(CreatureOverloadManager.instance.GetQliphothOverloadLevel()); }

        /// <summary>
        /// rate是装备概率
        /// </summary>
        /// <param name="stat_min"></param>
        /// <param name="stat_max"></param>
        /// <param name="rate"></param>




        public class RGRandomEventManager
        {
            public enum MissionRequire { ENERGY, SUPPRESS, WORK, OBSERVE }
            public enum EXTRAMissionType { NotStart, Start, Cleard }
            [Serializable]
            public class EXTRAMission
            {
                public float count;
                public int goal = 1, level = 1, risk_level;
                public bool IsCleard, rewardOpened, rewardClaimed, timed, timely, failed, urgentEscape;
                [System.Runtime.Serialization.OptionalField] public bool forceMemeGradeTwo;
                public float remaining;
                public string id = "", name;
                public long targetCreature = -1;
                public EXTRAMissionType type;
                public List<int> choices = new List<int>();
                public int selected = -1;
                public DayGrant grant;
                [NonSerialized] public MissionSlot slot;
                public bool Credit(float amount)
                {
                    if (rewardOpened || !DayLoop.Finite(amount) || amount <= 0) return false;
                    count = Math.Min(goal, count + amount); return count >= goal;
                }
                public bool Tick(float seconds)
                {
                    if (rewardOpened || !timed || !DayLoop.Finite(seconds) || seconds <= 0) return false;
                    float before = remaining; remaining = Math.Max(-1, remaining - seconds);
                    return before >= 0 && remaining < 0;
                }
            }
            public class EXTRAMissionManager
            {
                static readonly EXTRAMissionManager one = new EXTRAMissionManager();
                static readonly List<EXTRAMission> empty = new List<EXTRAMission>();
                public static EXTRAMissionManager instance { get { return one; } }
                public static List<EXTRAMission> Missionlist { get { return S1Flow.Run == null ? empty : S1Flow.Run.daily.tasks; } }
                public List<EXTRAMission> GetNotStartMission() { return Missionlist.Where(t => t.type == EXTRAMissionType.NotStart).ToList(); }
                public List<EXTRAMission> GetStartMission() { return Missionlist.Where(t => !t.rewardOpened && !t.failed).ToList(); }
                public List<EXTRAMission> GetCleardMissions() { return Missionlist.Where(t => t.rewardOpened).ToList(); }
            }
            public static bool MissionSlot_Refresh(MissionSlot view)
            {
                var task = EXTRAMissionManager.Missionlist.FirstOrDefault(t => t.slot == view);
                if (task == null) return true;
                view.txt.text = task.urgentEscape ? LocalizeTextDataModel.instance.GetText("rlui_urgent_task") : LocalizeTextDataModel.instance.GetText("RougeLikeMissionText_" + task.name + task.risk_level) + " " + task.count.ToString("0.##") + "/" + task.goal;
                if (task.failed) view.txt.text += LocalizeTextDataModel.instance.GetText("rlui_task_failed");
                else if (task.rewardOpened) view.txt.text += " " + LocalizeTextDataModel.instance.GetTextAppend(new[] { "MissionUI", "Clear" });
                else if (task.timed) view.txt.text += " | " + (task.remaining < 0 ? LocalizeTextDataModel.instance.GetText("rlui_task_timeout") : task.remaining.ToString("0") + LocalizeTextDataModel.instance.GetText("rlui_task_seconds"));
                return false;
            }
            public static void StartMission(MissionRequire require, int goal, int level, int risk_level = 0) { DayLoop.ExplicitTask(require, goal, level, risk_level); }
            public static void EndMission(EXTRAMission mission, bool additionChoice = false) { DayLoop.Complete(mission); }
        }

        public static void Award_GetEquipment(int[] rate, int equipCnt = 1, bool angela = true, bool onlyWeapon = true, bool onlyArmor = true, bool specialEquipParadiseLost = false, bool specialEquipBossBird = false)
        {
            try
            {
                int level = -1;
                int index = Extension.WeightedRandomChoice(rate);
                switch (index)
                {
                    case 0:
                        level = 3; break;
                    case 1:
                        level = 4; break;
                    case 2:
                        level = 5; break;
                }

                List<int> id_list = new List<int>();

                if (specialEquipParadiseLost)
                {
                    id_list.Add(200015);
                    id_list.Add(300015);
                }
                else if (specialEquipBossBird)
                {
                    id_list.Add(200038);
                    id_list.Add(300038);
                }
                else
                {
                    List<int> equip_id = S1PresetPools.GetAllEquipmentidList();
                    //移除失乐园和薄瞑
                    equip_id.Remove(200015);
                    equip_id.Remove(300015);
                    equip_id.Remove(200038);
                    equip_id.Remove(300038);


                    foreach (int id in equip_id)//装备id分级
                    {
                        if (EquipmentTypeList.instance.GetData(id) == null)
                        {
                            continue;
                        }
                        else if (EquipmentTypeList.instance.GetData(id).grade == level.ToString())//如果符合等级要求
                        {
                            if (!S1Preset.HasUsableEquipmentScript(EquipmentTypeList.instance.GetData(id))) continue;
                            if (InventoryModel.Instance.CheckEquipmentCount(id))//如果装备未超出自身上限
                            {
                                if (onlyWeapon)
                                {
                                    if (EquipmentTypeList.instance.GetData(id).type == EquipmentTypeInfo.EquipmentType.WEAPON)
                                    {
                                        id_list.Add(id);
                                    }
                                }
                                if (onlyArmor)
                                {
                                    if (EquipmentTypeList.instance.GetData(id).type == EquipmentTypeInfo.EquipmentType.ARMOR)
                                    {
                                        id_list.Add(id);
                                    }
                                }
                            }
                        }
                    }
                }

                if (id_list.Count != 0)
                {
                    string name = "";

                    for (int i = 0; i < equipCnt; i = i)
                    {
                        i++;
                        Harmony_Patch.logger.Info("TotalCnt:" + equipCnt.ToString() + "  CurrentCnt:" + i.ToString());
                        
                        EquipmentModel equip = InventoryModel.Instance.CreateEquipment(id_list[Harmony_Patch.customRandom.NextInt(0, id_list.Count)]);
                        name += equip.metaInfo.Name + "  ";
                        Harmony_Patch.logger.Info("Name:" + name);
                    }

                    if (angela)
                    {
                        string text = LocalizeTextDataModel.instance.GetText("RandomAward_GetEquipment");
                        AddRougeLikeConversation(text + name);
                    }
                }
                else
                {
                    if (angela)
                    {
                        string text = LocalizeTextDataModel.instance.GetText("RandomAward_GetEquipment_Fail");
                        AddRougeLikeConversation(text);
                    }
                }

                if (level == 5)
                {
                    Harmony_Patch.dayResult[1]++;
                }
            }
            catch (Exception ex)
            {
                Harmony_Patch.logger.Error(ex);
            }
        }

        public static List<AgentModel> Award_GetAgent(int stat_min, int stat_max, int agentCnt = 1, bool angela = true, bool set_sefira = true)
        {

            List<AgentModel> list = new List<AgentModel>();


            try
            {
                
                string name = "";
                for (int i = 0; i < agentCnt; i++)
                {
                    AgentModel agentModel = AgentManager.instance.AddSpareAgentModel();
                    agentModel.primaryStat.hp = Harmony_Patch.customRandom.NextInt(stat_min, stat_max);
                    agentModel.primaryStat.mental = Harmony_Patch.customRandom.NextInt(stat_min, stat_max);
                    agentModel.primaryStat.work = Harmony_Patch.customRandom.NextInt(stat_min, stat_max);
                    agentModel.primaryStat.battle = Harmony_Patch.customRandom.NextInt(stat_min, stat_max);

                    //部门
                    if (set_sefira)
                    {
                        Sefira[] sefiras = PlayerModel.instance.GetOpenedAreaList();
                        agentModel.SetCurrentSefira(sefiras[Harmony_Patch.customRandom.NextInt(0, sefiras.Length)].name);

                        agentModel.SetCurrentNode(agentModel.GetCurrentSefira().GetDepartNodeByRandom(0));

                        agentModel.hp = agentModel.maxHp * 0.2f;
                        agentModel.mental = agentModel.maxMental * 0.2f;
                    }

                    list.Add(agentModel);
                    name += agentModel.name + "  ";
                    Harmony_Patch.dayResult[0]++;
                }

                if (angela)
                {
                    string text = LocalizeTextDataModel.instance.GetText("RandomAward_GetAgent");
                    AddRougeLikeConversation(text + name);
                }

                
            }
            catch (Exception ex)
            {
                Harmony_Patch.logger.Error(ex);
            }

            return list;
        }


        public static int Award_GetLOB(int lob_min, int lob_max, bool angela = true)
        {
            int lob = 0;
            try
            {
                lob = Harmony_Patch.customRandom.NextInt(lob_min, lob_max);
                MoneyModel.instance.Add(lob);
                if (angela)
                {
                    string text = LocalizeTextDataModel.instance.GetText("RandomAward_GetLOB") + lob.ToString();
                    AddRougeLikeConversation(text);
                }

                
            }
            catch (Exception ex)
            {
                Harmony_Patch.logger.Error(ex);
            }

            return lob;
        }

        public static int Award_GetWonder(int wonder_min, int wonder_max, bool angela = true)
        {
            return Award_GetWonder(wonder_min, wonder_max, angela, int.MaxValue);
        }

        public static int Award_GetWonder(int wonder_min, int wonder_max, bool angela, int maxGain)
        {
            int random = 0;
            try
            {
                random = Harmony_Patch.customRandom.NextInt(wonder_min, wonder_max);
                int previousBalance = WonderModel.instance.money;
                if (maxGain == int.MaxValue) WonderModel.instance.Add(random);
                else WonderModel.instance.AddCapped(random, maxGain);
                if (angela)
                {
                    int displayed = maxGain == int.MaxValue ? random : WonderModel.instance.money - previousBalance;
                    string text = LocalizeTextDataModel.instance.GetText("RandomAward_GetWonder") + displayed.ToString();
                    AddRougeLikeConversation(text);
                }
            }
            catch (Exception ex)
            {
                Harmony_Patch.logger.Error(ex);
            }

            return random;
        }

        /// <summary>
        /// rate仅有2个元素。
        /// </summary>
        /// <param name="rate"></param>
        /// <param name="memeCnt"></param>
        /// <param name="angela"></param>
        /// <param name="grade3"></param>
        public static List<MemeModel> Award_GetMeme(int[] rate, int memeCnt = 1, bool angela = true, bool grade3 = false)
        {
            List<MemeModel> list = new List<MemeModel>();
            try
            {
                int grade = Extension.WeightedRandomChoice(rate);

                List<int> nowMemeInfo = [];
                foreach (var dic in MemeManager.instance.current_dic)
                {
                    nowMemeInfo.Add(dic.Value.metaInfo.id);
                }
                // 过滤掉已经拥有的模因或未满足require的模因，保留duplicate为true的模因或未获得模因
                List<int> tempMemeGrade1 = [];
                List<int> tempMemeGrade2 = [];
                List<int> tempMemeGrade3 = [];
                foreach (KeyValuePair<int, MemeInfo> kvp in MemeManager.instance.all_dic)
                {
                    if (!kvp.Value.curse && !kvp.Value.story_sp && !kvp.Value.boss && (kvp.Value.duplicate || !nowMemeInfo.Contains(kvp.Key)) && kvp.Value.CheckRequire())
                    {
                        if (kvp.Value.grade == 1)
                        {
                            tempMemeGrade1.Add(kvp.Key);
                        }
                        if (kvp.Value.grade == 2)
                        {
                            tempMemeGrade2.Add(kvp.Key);
                        }
                        if (kvp.Value.grade == 3)
                        {
                            tempMemeGrade3.Add(kvp.Key);
                        }
                    }
                }

                List<int> target_id = new List<int>();
                bool success = true;
                for (int i = 0; i < memeCnt; i++)
                {
                    if (grade3)//3级模因
                    {
                        target_id.Add(tempMemeGrade3[Harmony_Patch.customRandom.NextInt(0, tempMemeGrade3.Count)]);
                        list.Add(MemeManager.instance.CreateMemeModel(target_id[i]));
                    }
                    else
                    {
                        switch (grade)
                        {
                            case 0:
                            target_id.Add(MissingMemeRuntime.WeightedMemePick(tempMemeGrade1));
                                list.Add(MemeManager.instance.CreateMemeModel(target_id[i]));
                                break;
                            case 1:
                            target_id.Add(MissingMemeRuntime.WeightedMemePick(tempMemeGrade2));
                                list.Add(MemeManager.instance.CreateMemeModel(target_id[i]));
                                break;
                            default:
                                success = false;
                                break;
                        }
                    }
                    if (list.Count > i && list[i] != null && list[i].metaInfo != null) target_id[i] = list[i].metaInfo.id;
                }
                 
                
                if (angela)
                {
                    if (success)
                    {
                        string text = LocalizeTextDataModel.instance.GetText("RandomAward_GetMeme");
                        string name = "";
                        foreach (int id in target_id)
                        {
                            string tempName;
                            MemeManager.GetMemeInfo(id).GetLocalizedText("name", out tempName);
                            name += tempName + "  ";
                        }
                        AddRougeLikeConversation(text + name);
                    }
                    else
                    {
                        string text = LocalizeTextDataModel.instance.GetText("RandomAward_GetMeme_Fail");
                        AddRougeLikeConversation(text);
                    }
                }
            }
            catch (Exception ex)
            {
                Harmony_Patch.logger.Error(ex);
            }

            return list;
        }

        public class MarkBuf : UnitBuf
        {
            private UnitModel unit;
            public MarkBuf(UnitModel target)//定义ClockBuf的buf类型,buf层数,是否可叠加，以及存留时间
            {
                this.type = (UnitBufType)20240907;
                this.duplicateType = BufDuplicateType.UNLIMIT;
                this.remainTime = float.PositiveInfinity;
                unit = target;
            }

            public override void OnUnitDie()//这个似乎只在员工/职员死亡时才会生效
            {
                this.Destroy();
            }

            public override void OnDestroy()
            {
                unit.RemoveUnitBuf(this);
            }
        }
    }
}


