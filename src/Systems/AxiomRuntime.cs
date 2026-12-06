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


    [Serializable]
    public sealed class AxiomState
    {
        public int day, generation;
        public bool open, consumed;
        public List<long> abnormalityIds = new List<long>();
        public List<int> memeIds = new List<int>();
        public List<bool> claimed = new List<bool>();
        public string phase = "idle";
        public void Validate(int runDay)
        {
            if (day < 0 || day > runDay || generation < 0 || abnormalityIds == null || memeIds == null || claimed == null ||
                abnormalityIds.Count != memeIds.Count || claimed.Count != memeIds.Count || memeIds.Count > 10 ||
                (phase != "idle" && phase != "intent" && phase != "applying" && phase != "done" && phase != "granted" && phase != "error"))
                throw new InvalidOperationException("Invalid axiom state");
        }
    }

    public static class AxiomRuntime
    {
        public static bool IsOpen(RogueRun run) { return run != null && run.axiom != null && run.axiom.day == run.runDay && run.axiom.generation > 0 && run.axiom.open && !run.axiom.consumed; }
        public static bool ShouldOpen()
        {
            return CreatureManager.instance != null && CreatureManager.instance.GetCreatureList().Count(c => c != null && c.metaInfo != null && (c.metaInfo.GetRiskLevel() == RiskLevel.WAW || c.metaInfo.GetRiskLevel() == RiskLevel.ALEPH)) > 7;
        }
        public static void BeginDay(RogueRun run)
        {
            if (run == null) return;
            if (run.axiom != null && run.axiom.day == run.runDay && run.axiom.generation > 0) return;
            run.axiom = new AxiomState { day = run.runDay, generation = run.axiom == null ? 0 : run.axiom.generation };
            run.axiom.open = EmotionRuntime.IsLeisure(run) || ShouldOpen();
            if (!run.axiom.open) return;
            var candidates = CreatureManager.instance.GetCreatureList().Where(c => c != null && c.metaInfo != null && !IsWhiteNight(c) && (c.metaInfo.GetRiskLevel() == RiskLevel.WAW || c.metaInfo.GetRiskLevel() == RiskLevel.ALEPH)).ToList();
            var pool = MemeManager.instance.all_dic.Values.Where(m => !m.story_sp && !m.curse && !m.boss && (m.grade == 1 || m.grade == 2) && (m.duplicate || !MemeManager.instance.current_list.Any(x => x.metaInfo.id == m.id))).OrderBy(m => m.id).ToList();
            bool hasOne = candidates.Any(c => c.metaInfo.GetRiskLevel() == RiskLevel.WAW) && pool.Any(m => m.grade == 1);
            bool hasTwo = candidates.Any(c => c.metaInfo.GetRiskLevel() == RiskLevel.ALEPH) && pool.Any(m => m.grade == 2);
            if (!hasOne && !hasTwo) { run.axiom.open = false; return; }
            int offerCount = DifficultyRules.OfferCount(DifficultyRules.Current);
            for (int i = 0; i < offerCount; i++)
            {
                int grade = Harmony_Patch.customRandom.NextInt(0, 2) + 1;
                if ((grade == 1 && !hasOne) || (grade == 2 && !hasTwo)) grade = 3 - grade;
                var matching = candidates.Where(c => c.metaInfo.GetRiskLevel() == (grade == 1 ? RiskLevel.WAW : RiskLevel.ALEPH)).ToList();
                var creature = matching[Harmony_Patch.customRandom.NextInt(0, matching.Count)];
                var eligible = pool.Where(m => m.grade == grade).ToList();
                int chosen = MissingMemeRuntime.WeightedMemePick(eligible.Select(m => m.id).ToList());
                var meme = eligible.First(m => m.id == chosen);
                run.axiom.abnormalityIds.Add(creature.instanceId); run.axiom.memeIds.Add(meme.id); run.axiom.claimed.Add(false);
                S1Flow.Trigger("axiom.offer", "index=" + i + " grade=" + grade + " abnormality=" + creature.instanceId + " meme=" + meme.id);
            }
            run.axiom.generation++; run.axiom.phase = "done"; S1Flow.SaveDayLoopChanges(); S1Flow.Trigger("axiom.open", "day=" + run.runDay + " draws=" + run.axiom.memeIds.Count + " replacement=true");
            if (DifficultyRules.Current > 0) S1Flow.Trigger("difficulty.axiom", "level=" + (DifficultyRules.Current + 1) + " offers=" + offerCount);
        }
        public static bool Exchange(RogueRun run, int index)
        {
            if (!IsOpen(run) || run.axiom.memeIds == null || run.axiom.abnormalityIds == null || index < 0 || index >= run.axiom.memeIds.Count || index >= run.axiom.abnormalityIds.Count) return false;
            if (run.axiom.claimed == null) run.axiom.claimed = new List<bool>();
            while (run.axiom.claimed.Count < run.axiom.memeIds.Count) run.axiom.claimed.Add(false);
            if (run.axiom.claimed[index]) return false;
            var creature = CreatureManager.instance == null ? null : CreatureManager.instance.GetCreatureList().FirstOrDefault(c => c.instanceId == run.axiom.abnormalityIds[index]);
            if (creature == null || MemeManager.instance == null || MemeManager.instance.current_list.Any(m => m != null && m.metaInfo != null && m.metaInfo.id == run.axiom.memeIds[index] && !m.metaInfo.duplicate)) return false;
            run.axiom.phase = "intent"; S1Flow.SaveDayLoopChanges();
            try
            {
                run.axiom.phase = "applying";
                if (!RemoveCreature(creature)) throw new InvalidOperationException("Axiom abnormality removal failed");
                int memeId = run.axiom.memeIds[index];
                var granted = MemeManager.instance.CreateMemeModel(memeId);
                if (granted == null || granted.metaInfo == null || !MemeManager.instance.current_list.Contains(granted)) throw new InvalidOperationException("Axiom meme grant failed");
                int before = run.axiom.memeIds.Count;
                for (int i = run.axiom.abnormalityIds.Count - 1; i >= 0; i--)
                    if (run.axiom.abnormalityIds[i] == creature.instanceId) { run.axiom.abnormalityIds.RemoveAt(i); run.axiom.memeIds.RemoveAt(i); run.axiom.claimed.RemoveAt(i); }
                run.axiom.consumed = run.axiom.memeIds.Count == 0; run.axiom.phase = "done"; S1Flow.SaveDayLoopChanges(); S1Flow.Trigger("axiom.exchange", "index=" + index + " abnormality=" + creature.instanceId + " meme=" + memeId + " removed=" + (before - run.axiom.memeIds.Count) + " remaining=" + run.axiom.memeIds.Count); return true;
            }
            catch (Exception ex) { run.axiom.phase = "error"; S1Flow.Save(); S1Flow.Fail(ex); return false; }
        }
        public static void Pump()
        {
            var run = S1Flow.Run;
            bool visible = DayLoop.Active && IsOpen(run);
            MemeExchangeRuntime.Pump(visible);
        }
        // WhiteNight must never be offered by the exchange: check id and script, not only metadataId.
        public static bool IsWhiteNight(CreatureModel creature)
        {
            if (creature == null) return false;
            if (creature.metadataId == 100015) return true;
            if (creature.metaInfo != null && creature.metaInfo.id == 100015L) return true;
            return creature.script != null && creature.script.GetType().Name == "DeathAngel";
        }
        public static bool RemoveCreature(CreatureModel creature)
        {
            foreach (var name in new[] { "RemoveCreature", "RemoveCreatureModel", "DeleteCreature", "UnRegisterCreature" })
            {
                var method = CreatureManager.instance.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (method == null) continue;
                var ps = method.GetParameters();
                if (ps.Length == 1 && ps[0].ParameterType.IsAssignableFrom(typeof(CreatureModel))) { method.Invoke(CreatureManager.instance, new object[] { creature }); if (name == "UnRegisterCreature" && creature.sefira != null) CreatureManager.instance.RemoveCreatureInSefira(creature, creature.sefiraNum); return true; }
                if (ps.Length == 1 && ps[0].ParameterType == typeof(long)) { method.Invoke(CreatureManager.instance, new object[] { creature.instanceId }); return true; }
            }
            return false;
        }
    }
}


