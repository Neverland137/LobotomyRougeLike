using System;
using Harmony;
using HPHelper;
using UnityEngine;

namespace NewGameMode
{
    // 沉默的代价（Hokma 路线模因 11001）：职员受到来源于白夜与使徒的恐惧伤害时，
    // 恐惧等级统一按“轻松”（1 级）结算——1 级不造成精神伤害，只触发一次轻微反应。
    public static class SilenceFearPatch
    {
        [HPHelper(typeof(AgentModel), "HorrorDamage", typeof(UnitModel)), HPPrefix]
        public static bool ClampWhiteNightHorror(AgentModel __instance, UnitModel target)
        {
            try
            {
                if (!S1Flow.SessionActive || !MissingMemeRuntime.Has(SpecialRoute.Silence) || __instance == null || target == null) return true;
                if (!IsWhiteNightSource(target)) return true;
                var unit = __instance.GetUnit();
                if (!__instance.IsCrazy() && unit != null)
                {
                    if (unit.agentUI != null) unit.agentUI.EncounterActivate(1);
                    unit.SpeechHorrorLyric(1);
                }
                Notice.instance.Send(NoticeName.HorrorDamage, new object[] { __instance });
                S1Flow.Trigger("meme.11001.fear_clamped", "source=" + target.GetType().Name + " level=1");
                return false;
            }
            catch (Exception ex)
            {
                Harmony_Patch.LogWarning("[LobotomyRougeLike] silence fear clamp failed " + ex);
                return true;
            }
        }

        static bool IsWhiteNightSource(UnitModel target)
        {
            var creature = target as CreatureModel;
            if (creature == null) return false;
            if (creature.metaInfo != null && creature.metaInfo.id == 100015L) return true;
            if (creature.metadataId == 100015) return true;
            string script = creature.script == null ? string.Empty : creature.script.GetType().Name;
            return script == "DeathAngel" || script.IndexOf("Apostle", StringComparison.Ordinal) >= 0;
        }
    }
}
