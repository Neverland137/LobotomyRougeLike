using System;
using System.Collections.Generic;
using System.Reflection;
using Harmony;
using HPHelper;
using UnityEngine;

namespace NewGameMode
{
    // Notice.Send is a plain loop over observers. If a single third-party observer throws, the
    // whole loop aborts: on day start that means GameStatusUI never receives OnStageStart and
    // the native HUD stays hidden for the rest of the day (observed with a DeadBird mod whose
    // handler NullReferenceExceptions on the overload notice). Deliver to every observer,
    // log the failures, and keep going. Only active in rogue runs; vanilla behaviour is kept.
    public static class NoticeSafety
    {
        static readonly FieldInfo noticeList = typeof(Notice).GetField("noticeList", BindingFlags.Instance | BindingFlags.NonPublic);
        static int lastLogFrame;
        static int failures;

        [HPHelper(typeof(Notice), "Send"), HPPrefix]
        public static bool SafeSend(Notice __instance, string notice, object[] param)
        {
            if (!ModeSafety.IsRogue) return true;
            try
            {
                var map = noticeList == null || __instance == null ? null : noticeList.GetValue(__instance) as Dictionary<string, List<IObserver>>;
                if (map == null) return true;
                List<IObserver> list;
                if (!map.TryGetValue(notice, out list) || list == null) return false;
                var snapshot = list.ToArray();
                for (int i = 0; i < snapshot.Length; i++)
                {
                    var observer = snapshot[i];
                    if (observer == null) continue;
                    try { observer.OnNotice(notice, param); }
                    catch (Exception ex)
                    {
                        failures++;
                        if (Time.frameCount - lastLogFrame > 240)
                        {
                            lastLogFrame = Time.frameCount;
                            Harmony_Patch.LogError("[LobotomyRougeLike] notice handler failed notice=" + notice + " observer=" + observer.GetType().Name + " total=" + failures + " " + ex);
                        }
                    }
                }
                return false;
            }
            catch (Exception ex)
            {
                Harmony_Patch.LogWarning("[LobotomyRougeLike] notice safety fell back to vanilla Send: " + ex);
                return true;
            }
        }
    }
}
