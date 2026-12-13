using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;

namespace NewGameMode
{
    public enum EmotionChoice { None = -1, Leisure = 0, Peace = 1, Anger = 2, Rage = 3 }

    public static class EmotionRuntime
    {
        public static bool Selectable(int runDay) { return runDay >= 1 && runDay <= 4; }
        public static bool IsUsed(RogueRun run, EmotionChoice choice) { return run != null && choice != EmotionChoice.None && (run.emotionUsedMask & (1 << (int)choice)) != 0; }
        public static bool IsLeisure(RogueRun run) { return run != null && run.emotionSelected && run.emotionChoice == (int)EmotionChoice.Leisure; }
        public static bool Select(RogueRun run, EmotionChoice choice)
        {
            if (run == null || !Selectable(run.runDay) || choice == EmotionChoice.None || IsUsed(run, choice) || run.emotionSelected) return false;
            run.emotionUsedMask |= 1 << (int)choice;
            run.emotionChoice = (int)choice;
            run.emotionSelected = true;
            return true;
        }
        public static void BeginDay(RogueRun run)
        {
            if (run == null) return;
            if (!Selectable(run.runDay)) { run.emotionChoice = (int)EmotionChoice.None; run.emotionSelected = true; }
            if (run.daily == null) run.daily = new DayLoopState();
            run.daily.emotionChoice = run.emotionChoice;
            run.daily.emotionRewardPhase = "new";
            run.daily.emotionRewardIds.Clear();
            run.daily.emotionRewardSelected = -1;
            run.daily.emotionRewardGrade = 0; run.daily.emotionRewardRemaining = 0;
        }
        public static bool HasOrdeal(RogueRun run) { return run != null && run.emotionSelected && (run.emotionChoice == (int)EmotionChoice.Anger || run.emotionChoice == (int)EmotionChoice.Rage); }
        static OrdealBase leisureOrdeal;
        public static OrdealBase LeisureOrdeal { get { return leisureOrdeal; } }
        public static void SetLeisureOrdeal(OrdealBase ordeal) { leisureOrdeal = ordeal; }
        public static void ClearLeisureOrdeal() { leisureOrdeal = null; }
        public static int WonderReward(RogueRun run) { return run != null && run.emotionChoice == (int)EmotionChoice.Rage ? 300 : 200; }
        public static int MemeGrade(RogueRun run) { return run != null && run.daily != null && run.daily.emotionRewardGrade > 0 ? run.daily.emotionRewardGrade : run != null && run.emotionChoice == (int)EmotionChoice.Rage ? 3 : 2; }
        public static bool Complete(RogueRun run)
        {
            if (!HasOrdeal(run) || run.daily.emotionRewardPhase != "new") return false;
            WonderModel.instance.Add(WonderReward(run));
            bool rageGradeTwo = run.emotionChoice == (int)EmotionChoice.Rage && Harmony_Patch.customRandom.NextFloat() < .9f;
            run.daily.emotionRewardGrade = run.emotionChoice == (int)EmotionChoice.Rage && !rageGradeTwo ? 3 : 2;
            run.daily.emotionRewardRemaining = rageGradeTwo ? 2 : 1;
            var pool = MemeManager.instance.all_dic.Values.Where(m => m.grade == MemeGrade(run) && (m.duplicate || !MemeManager.instance.current_list.Any(x => x.metaInfo.id == m.id)) && !m.story_sp && !m.curse && !m.boss && m.CheckRequire()).OrderBy(m => m.id).ToList();
            int count = MemeGrade(run) == 3 ? 2 : 3;
            run.daily.emotionRewardIds.Clear();
            while (pool.Count > 0 && run.daily.emotionRewardIds.Count < count)
            {
                int id = MissingMemeRuntime.WeightedMemePick(pool.Select(m => m.id).ToList());
                run.daily.emotionRewardIds.Add(id); pool.RemoveAll(m => m.id == id);
            }
            run.daily.emotionRewardPhase = "pending";
            S1Flow.SaveDayLoopChanges();
            S1Flow.Trigger("emotion.reward", "choice=" + run.emotionChoice + " wonder=" + WonderReward(run) + " candidates=" + string.Join(",", run.daily.emotionRewardIds.Select(x => x.ToString()).ToArray()));
            return true;
        }
        public static bool Claim(RogueRun run, int memeId)
        {
            if (run == null || run.daily.emotionRewardPhase != "pending" || !run.daily.emotionRewardIds.Contains(memeId)) return false;
            if (MemeManager.instance.CreateMemeModel(memeId) == null) return false;
            run.daily.emotionRewardSelected = memeId;
            run.daily.emotionRewardIds.Remove(memeId);
            run.daily.emotionRewardRemaining = Math.Max(0, run.daily.emotionRewardRemaining - 1);
            if (run.daily.emotionRewardRemaining == 0 || run.daily.emotionRewardIds.Count == 0) run.daily.emotionRewardPhase = "done";
            S1Flow.SaveDayLoopChanges();
            S1Flow.Trigger("emotion.reward.claim", "meme=" + memeId + " once=true"); return true;
        }
    }
}


