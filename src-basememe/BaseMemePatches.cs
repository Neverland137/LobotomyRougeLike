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
    public class Harmony_Patch
    {
        public HarmonyInstance harmony = HarmonyInstance.Create("ykmt.NewGameMode.BaseMeme");
        //public static string path = Assembly.GetExecutingAssembly().Location;
        public static string path = Path.GetDirectoryName(Uri.UnescapeDataString(new UriBuilder(Assembly.GetExecutingAssembly().CodeBase).Path));

        public static void WriteInGameLog(string text)
        {
            Notice.instance.Send("AddSystemLog", new object[] { text });
        }

        public Harmony_Patch()//创建HP实例
        {
            int num = 0;
            try
            {
                File.WriteAllText(path + "/BaseMemeHpStart.txt", "");
                
                
                harmony.Patch(typeof(GameManager).GetMethod("SetPlaySpeed", AccessTools.all), new HarmonyMethod(typeof(Harmony_Patch).GetMethod("Clock_Slowing_Effect_SetPlaySpeed")), null, null);num++;
                harmony.Patch(typeof(AgentModel).GetMethod("get_defense", AccessTools.all), null, new HarmonyMethod(typeof(Harmony_Patch).GetMethod("Bucket_Effect_defense")), null); num++;
                harmony.Patch(typeof(ArmorModel).GetMethod("GetDefense", AccessTools.all), null, new HarmonyMethod(typeof(Harmony_Patch).GetMethod("Armor_Meme_Defense")), null); num++;
                harmony.Patch(typeof(UnitModel).GetMethod("get_defense", AccessTools.all), null, new HarmonyMethod(typeof(Harmony_Patch).GetMethod("Meme_AllDefense")), null); num++;
                harmony.Patch(typeof(CreatureModel).GetMethod("get_defense", AccessTools.all), null, new HarmonyMethod(typeof(Harmony_Patch).GetMethod("Meme_AllDefense")), null); num++;
                harmony.Patch(typeof(UnitModel).GetMethod("AddUnitBuf", AccessTools.all), null, new HarmonyMethod(typeof(Harmony_Patch).GetMethod("Pain_Numbness_AddUnitBuf")), null); num++;
                harmony.Patch(typeof(BarrierBuf).GetMethod("UseBarrier", AccessTools.all), new HarmonyMethod(typeof(Harmony_Patch).GetMethod("MemeLimitShield_UseBarrier")), null, null); num++;
                harmony.Patch(typeof(CreatureOverloadManager).GetMethod("ActivateOverload", BindingFlags.NonPublic | BindingFlags.Instance), new HarmonyMethod(typeof(Harmony_Patch).GetMethod("Flattened_Management_ActivateOverload")), null, null); num++;
                harmony.Patch(typeof(CreatureOverloadManager).GetMethod("ActivateOverload", BindingFlags.Public | BindingFlags.Instance), new HarmonyMethod(typeof(Harmony_Patch).GetMethod("Event_Emergency_Plan_ActivateOverload")), null, null); num++;
                harmony.Patch(typeof(CreatureObserveInfoModel).GetMethod("GetObserveCost", BindingFlags.Public | BindingFlags.Instance), null, new HarmonyMethod(typeof(Harmony_Patch).GetMethod("Risk_Decision_Making_GetObserveCost")), null); num++;
                harmony.Patch(typeof(CreatureBase).GetMethod("TranformWorkProb", AccessTools.all), null, new HarmonyMethod(typeof(Harmony_Patch).GetMethod("Risk_Decision_Making_TranformWorkProb")), null); num++;
                harmony.Patch(typeof(EnergyModel).GetMethod("AddEnergy", AccessTools.all), new HarmonyMethod(typeof(Harmony_Patch).GetMethod("Utilization_of_Resources_AddEnergy")), null, null); num++;
                //harmony.Patch(typeof(CreatureBase).GetMethod("TranformWorkProb", AccessTools.all), null, new HarmonyMethod(typeof(Harmony_Patch).GetMethod("Meme_10038")), null); num++;
                //File.WriteAllText(path + "/HpEnd.txt", "");
            }
            catch (Exception ex)
            {
                File.WriteAllText(path + "/BaseMemeHpError.txt", ex.Message + Environment.NewLine + ex.StackTrace);
            }
        }

        public static void Clock_Slowing_Effect_SetPlaySpeed(ref int level)
        {
            try { if (level >= 1 && level <= 3 && MissingMemeRuntime.Has(10009)) level = 1; }
            catch (Exception ex) { NewGameMode.Harmony_Patch.logger.Error(ex); }
        }

        public static void Bucket_Effect_defense(AgentModel __instance, ref DefenseInfo __result)
        {
            if (!NewGameMode.ModeSafety.IsRogue) return;
            try
            {
                Meme_AllDefense(__instance, ref __result);
            }


            catch (Exception ex)
            {
                File.WriteAllText(path + "/OnDieError.txt", ex.Message + Environment.NewLine + ex.StackTrace);
            }
        }

        public static void Armor_Meme_Defense(ArmorModel __instance, ref DefenseInfo __result)
        {
            try
            {
                if (NewGameMode.ModeSafety.IsRogue && __instance != null && __result != null)
                    __result = MemeArmorRules.Apply(__instance, __result);
            }
            catch (Exception ex) { NewGameMode.Harmony_Patch.logger.Error(ex); }
        }

        public static void Meme_AllDefense(UnitModel __instance, ref DefenseInfo __result)
        {
            try
            {
                if (__result == null || !MissingMemeRuntime.Has(10016)) return;
                __result = __result.Copy();
                __result.R = __result.W = __result.B = __result.P = 2f;
            }
            catch (Exception ex) { NewGameMode.Harmony_Patch.logger.Error(ex); }
        }

        
        public static void Pain_Numbness_AddUnitBuf(UnitModel __instance, UnitBuf buf)
        {
            try
            {
                if (NewGameMode.ModeSafety.IsRogue && __instance is WorkerModel && (buf is UnderAttackBuf || buf is PanicUnderAttackBuf) && MissingMemeRuntime.Has(10019))
                    __instance.RemoveUnitBuf(buf);
            }
            catch (Exception ex) { NewGameMode.Harmony_Patch.logger.Error(ex); }
        }

        public static bool MemeLimitShield_UseBarrier(BarrierBuf __instance, float damage, ref float __result)
        {
            try
            {
                var shield = __instance as MemeLimitShieldBuf;
                if (shield == null) return true;
                __result = shield.Absorb(damage);
                return false;
            }
            catch (Exception ex) { NewGameMode.Harmony_Patch.logger.Error(ex); return true; }
        }

        public static void Flattened_Management_ActivateOverload()
        {
            if (!NewGameMode.ModeSafety.IsRogue) return;
            foreach (MemeModel model in MemeManager.instance.current_list)
            {
                if (model.metaInfo.script == "Meme_10021")
                {
                    int num = CreatureOverloadManager.instance.GetPrivateField<int>("qliphothOverloadIsolateNum");
                    CreatureOverloadManager.instance.SetPrivateField("qliphothOverloadIsolateNum", num - 1);
                }
            }
            
        }

        public static void Event_Emergency_Plan_ActivateOverload(int overloadCount, global::OverloadType type, float overloadTime, bool ignoreWork = false, bool ignoreBossReward = false, bool ignoreDefaultOverload = false, params long[] ignoredCreatureMetaId)
        {
            if (!NewGameMode.ModeSafety.IsRogue) return;
            foreach (MemeModel model in MemeManager.instance.current_list)
            {
                if (model.metaInfo.script == "Meme_10022")
                {
                    overloadTime += 30;
                }
            }
            
        }

        public static void Risk_Decision_Making_GetObserveCost(ref int __result)
        {
            if (!NewGameMode.ModeSafety.IsRogue) return;
            foreach (MemeModel model in MemeManager.instance.current_list)
            {
                if (model.metaInfo.script == "Meme_10025")
                {
                    __result = (int)(__result * 1.5f);
                }
            }
            
        }

        public static void Risk_Decision_Making_TranformWorkProb(ref float __result)
        {
            if (!NewGameMode.ModeSafety.IsRogue) return;
            foreach (MemeModel model in MemeManager.instance.current_list)
            {
                if (model.metaInfo.script == "Meme_10025")
                {
                    __result += 0.1f;
                }
            }
        }

        public static bool Utilization_of_Resources_AddEnergy(float added)
        {
            try
            {
                if (!NewGameMode.ModeSafety.IsRogue || !MissingMemeRuntime.Has(10035) || added <= 0f) return true;
                int day = PlayerModel.instance.GetDay();
                float overflow = Math.Max(0f, EnergyModel.instance.GetEnergy() + added - StageTypeInfo.instnace.GetEnergyNeed(day));
                int reward = (int)(overflow / 2f);
                if (reward > 0)
                {
                    WonderModel.instance.Add(reward);
                    S1Flow.Trigger("meme.10035", "source=EnergyModel.AddEnergy overflow=" + overflow + " reward=" + reward);
                }
            }
            catch (Exception ex) { NewGameMode.Harmony_Patch.LogError("[LobotomyRougeLike] value-meter error: " + ex); }
            return true;
        }


    }
}
