using System.Collections.Generic;

namespace NewGameMode
{
    // Preset pool helpers used by S1Preset and the gameplay hooks. These were
    // previously embedded in the mod entry class; only the location changed.
    public static class S1PresetPools
    {
        public static Dictionary<string, object> SetRandomObserve(Dictionary<string, object> observe, int stat_min, int stat_max, int cube_min, int cube_max)
        {
            Dictionary<string, object> result = [];

            Dictionary<long, Dictionary<string, object>> all_observe_dic_with_id = [];//观察列表
            Dictionary<string, Dictionary<long, Dictionary<string, object>>> dictionary2 = [];//模组观察列表

            //观察信息分成observeProgress,cubeNum,stat,defense,work,care。

            GameUtil.TryGetValue<Dictionary<long, Dictionary<string, object>>>(observe, "observeList", ref all_observe_dic_with_id);
            GameUtil.TryGetValue<Dictionary<string, Dictionary<long, Dictionary<string, object>>>>(observe, "observeListMod", ref dictionary2);
            if (all_observe_dic_with_id == null) all_observe_dic_with_id = new Dictionary<long, Dictionary<string, object>>();
            if (dictionary2 == null) dictionary2 = new Dictionary<string, Dictionary<long, Dictionary<string, object>>>();


            bool dlcCreatureOn = GlobalGameManager.instance.dlcCreatureOn;//获取所有可用的异想体id列表，但不包含工具型
            List<long> all_creature_list;
            if (dlcCreatureOn)
            {
                all_creature_list = new List<long>(CreatureGenerateInfo.all);
            }
            else
            {
                all_creature_list = new List<long>(CreatureGenerateInfo.all_except_creditCreatures);
            }
            foreach (long item in CreatureGenerateInfo.kitCreature)
            {
                all_creature_list.Remove(item);
            }

            all_observe_dic_with_id.Clear();

            for (int i = 0; i < all_creature_list.Count; i++)
                all_observe_dic_with_id[all_creature_list[i]] = CreateObserveEntry(stat_min, stat_max, cube_min, cube_max);

            // Rebuild the modded observe table too.  CreatureObserveInfoModel.Init_Mod
            // starts every region as isObserved=false; without these entries a modded
            // creature can never satisfy the preset's stat=true invariant.
            dictionary2.Clear();
            foreach (var lc in CreatureGenerateInfo.GetAll_Mod(true))
            {
                if (lc == null || string.IsNullOrEmpty(lc.packageId)) continue;
                Dictionary<long, Dictionary<string, object>> entries;
                if (!dictionary2.TryGetValue(lc.packageId, out entries))
                {
                    entries = new Dictionary<long, Dictionary<string, object>>();
                    dictionary2[lc.packageId] = entries;
                }
                entries[lc.id] = CreateObserveEntry(stat_min, stat_max, cube_min, cube_max);
            }
            result.Add("observeList", all_observe_dic_with_id);
            result.Add("observeListMod", dictionary2);

            return result;
        }

        static Dictionary<string, object> CreateObserveEntry(int stat_min, int stat_max, int cube_min, int cube_max)
        {
            var entry = new Dictionary<string, object>
            {
                { "stat", false },
                { "defense", false },
                { "work_r", false },
                { "work_w", false },
                { "work_b", false },
                { "work_p", false },
                { "care_0", false },
                { "care_1", false },
                { "care_2", false },
                { "care_3", false },
                { "care_4", false },
                { "care_5", false },
                { "care_6", false }
            };
            List<string> stat_list =
            [
                "defense", "work_r", "work_w", "work_b", "work_p",
                "care_0", "care_1", "care_2", "care_3", "care_4", "care_5", "care_6"
            ];
            int stat_num = Harmony_Patch.customRandom.NextInt(stat_min, stat_max + 1);
            for (int i = 0; i < stat_num && stat_list.Count > 0; i++)
            {
                int index = Harmony_Patch.customRandom.NextInt(0, stat_list.Count);
                entry[stat_list[index]] = true;
                stat_list.RemoveAt(index);
            }
            entry["stat"] = true;
            entry["observeProgress"] = 0;
            entry["cubeNum"] = Harmony_Patch.customRandom.NextInt(cube_min, cube_max + 1);
            entry["totalKitUseCount"] = 0;
            entry["totalKitUseTime"] = 0;
            return entry;
        }

        /// <summary>
        /// 获得全部装备ID列表
        /// </summary>
        /// <returns></returns>
        public static List<int> GetAllEquipmentidList()
        {
            List<int> list = [];
            foreach (EquipmentTypeInfo info in EquipmentTypeList.instance.GetAllData())
            {
                if (EquipmentTypeList.instance.GetData(info.id) != null)
                {
                    list.Add(info.id);
                }
            }
            return list;
        }

        public static void AddCreature(LobotomyBaseMod.LcIdLong id, Sefira sefira)
        {
            if (id == null || sefira == null) return;
            SefiraIsolate[] array = sefira.isolateManagement.GenIsolateByCreatureAryByOrder_Mod(new[] { id });
            foreach (SefiraIsolate sefiraIsolate in array)
                CreatureManager.instance.AddCreature_Mod(sefiraIsolate.GetLcId(), sefiraIsolate, sefira.indexString);
        }

        public static void NoCheckPointButton_EscapeUI()
        {
            if (GlobalGameManager.instance.gameMode == Harmony_Patch.rougeLike)
            {
                EscapeUI.instance.MiddleAreaControl.transform.GetChild(1).gameObject.SetActive(false);
            }
        }
    }
}
