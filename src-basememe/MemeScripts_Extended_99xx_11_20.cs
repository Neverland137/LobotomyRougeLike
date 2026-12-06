using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using HPHelper;

namespace NewGameMode
{
    // Provisional scripts for designs not yet present in BaseMeme.txt.
    // XML can reference Meme_<id> after the ID is confirmed.




    [Serializable]
    public sealed class Meme_9911 : MissingMemeScript
    {
        sealed class FrugalPenaltyBuf : UnitStatBuf
        {
            public FrugalPenaltyBuf() : base(float.MaxValue) { duplicateType = BufDuplicateType.UNLIMIT; }
        }
        float timer;
        void Refresh(bool remove = false)
        {
            bool held = !remove && MemeManager.instance.current_list.Any(m => m.metaInfo != null && m.metaInfo.id == 9911);
            int penalty = held ? Math.Max(0, WonderModel.instance.money) / 8 : 0;
            foreach (var agent in AgentManager.instance.GetAgentList())
            {
                if (agent == null) continue;
                var existing = agent.GetUnitBufList().OfType<FrugalPenaltyBuf>().ToArray();
                if (held && penalty > 0 && !agent.IsDead() && existing.Length == 1 && existing[0].primaryStat.battle == -penalty) continue;
                foreach (var old in existing) agent.RemoveUnitBuf(old);
                if (!held || penalty == 0 || agent.IsDead()) continue;
                var buf = new FrugalPenaltyBuf();
                buf.primaryStat.battle = -penalty;
                agent.AddUnitBuf(buf);
            }
        }
        public override void OnGet() { base.OnGet(); Refresh(); }
        public override void OnStageStart() { Refresh(); }
        public override void OnRelease() { Refresh(true); }
        public override void OnFixedUpdate() { timer -= Time.deltaTime; if (timer <= 0f) { timer = 1f; Refresh(); } }
    }

    [Serializable]
    public sealed class Meme_9912 : MissingMemeScript
    {
        SefiraEnum selected = SefiraEnum.DUMMY;
        readonly HashSet<PassageObject> darkened = new HashSet<PassageObject>();
        static readonly System.Reflection.FieldInfo blackField = typeof(PassageObject).GetField("_black", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        float refresh;
        void Restore()
        {
            foreach (var passage in darkened) if (passage != null) passage.SetWhite();
            darkened.Clear();
        }
        void Blackout()
        {
            var area = SefiraManager.instance.GetOpendSefiraList().FirstOrDefault(s => s != null && s.sefiraEnum == selected);
            if (area == null || SefiraMapLayer.instance == null || blackField == null) return;
            foreach (var model in area.passageList)
            {
                var passage = SefiraMapLayer.instance.GetPassageObject(model);
                if (passage == null || darkened.Contains(passage) || (bool)blackField.GetValue(passage)) continue;
                passage.SetBlackOut();
                darkened.Add(passage);
            }
        }
        public override void OnStageStart()
        {
            Restore();
            var areas = SefiraManager.instance.GetOpendSefiraList().Where(s => s != null && s.sefiraEnum != SefiraEnum.DUMMY).ToList();
            selected = areas.Count == 0 ? SefiraEnum.DUMMY : areas[Harmony_Patch.customRandom.NextInt(0, areas.Count)].sefiraEnum;
            Blackout();
            MissingMemeRuntime.RefreshBlackoutReductionUI();
        }
        public override float CreatureWorkProbBonus(CreatureModel creature)
        {
            return selected != SefiraEnum.DUMMY && creature != null && creature.sefira != null && creature.sefira.sefiraEnum == selected ? -.50f : 0f;
        }
        public override void OnFixedUpdate() { refresh -= Time.deltaTime; if (refresh <= 0f) { refresh = 1f; Blackout(); } }
        public override void OnRelease() { Restore(); selected = SefiraEnum.DUMMY; MissingMemeRuntime.RefreshBlackoutReductionUI(); }
    }

    [Serializable]
    public sealed class Meme_9913 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_9914 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_9915 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_9916 : MissingMemeScript
    {
        float timer = 360f;
        public override void OnStageStart() { timer = 360f; }
        public override void OnFixedUpdate()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 360f;
            var manager = MemeManager.instance;
            var candidates = manager.current_list.Where(m => m != null && m != model && m.metaInfo != null && !m.metaInfo.curse).ToList();
            if (candidates.Count == 0) return;
            try
            {
                // Copy first, then remove a random original non-cursed meme.
                var copy = manager.CreateMemeModelExact(model.metaInfo.id);
                if (copy == null || copy.metaInfo == null || copy.script == null || !manager.current_list.Contains(copy))
                    throw new InvalidOperationException("Trolley meme copy failed");
                var victim = candidates[Harmony_Patch.customRandom.NextInt(0, candidates.Count)];
                if (!manager.TryRemoveMemeInstance(victim.instanceId))
                {
                    manager.TryRemoveMemeInstance(copy.instanceId);
                    throw new InvalidOperationException("Trolley meme replacement failed");
                }
                S1Flow.Trigger("meme.9916", "source=timer removed=" + victim.instanceId + " copy=" + copy.instanceId + " random=true");
            }
            catch (Exception ex)
            {
                Harmony_Patch.logger.Error(ex);
                S1Flow.Fail(ex);
            }
        }
    }

    [Serializable]
    public sealed class Meme_9917 : MissingMemeScript
    {
        float timer = 120f;
        public static int ChooseAlertLevel(int current, float draw)
        { int next = Math.Min(2, (int)(draw * 3f)); return next >= current ? next + 1 : next; }
        public override void OnStageStart() { timer = 120f; }
        public override void OnFixedUpdate()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 120f;
            try
            {
                var emergency = PlayerModel.emergencyController;
                int current = (int)emergency.currentLevel;
                int next = ChooseAlertLevel(current, Harmony_Patch.customRandom.NextFloat());
                emergency.SetCurrentScore(next == 0 ? 0f : PlayerModel.EmergencyController.Range[next - 1] + 1f);
                var speaker = SefiraConversationController.Instance;
                if (speaker == null) return;
                var agents = AgentManager.instance.GetAgentList().Where(a => a != null && !a.IsDead() && a.GetCurrentSefira() != null).ToList();
                var creatures = CreatureManager.instance.GetCreatureList().Where(c => c != null && c.sefira != null && !c.IsEscaped()).ToList();
                bool announceEscape = creatures.Count > 0 && (agents.Count == 0 || Harmony_Patch.customRandom.NextInt(0, 2) == 0);
                if (announceEscape) speaker.OnNotice(NoticeName.OnEscape, creatures[Harmony_Patch.customRandom.NextInt(0, creatures.Count)]);
                else if (agents.Count > 0) speaker.OnNotice(NoticeName.OnAgentDead, agents[Harmony_Patch.customRandom.NextInt(0, agents.Count)]);
            }
            catch (Exception ex) { Harmony_Patch.logger.Error(ex); }
        }
    }

    [Serializable]
    public sealed class Meme_9918 : MissingMemeScript
    {
        float timer;
        public override void OnGet() { base.OnGet(); MissingMemeRuntime.ApplySuitArmorTextures(); }
        public override void OnStageStart()
        {
            timer = 0f;
            MissingMemeRuntime.ApplySuitArmorTextures();
        }
        public override void OnFixedUpdate()
        {
            timer -= Time.unscaledDeltaTime;
            if (timer > 0f) return;
            timer = 5f;
            MissingMemeRuntime.ApplySuitArmorTextures();
        }
        public override void OnRelease() { MissingMemeRuntime.RestoreSuitArmorTextures(); }
    }
    [Serializable]
    public sealed class Meme_9919 : MemeHeightEffect { protected override float HeightMultiplier { get { return 2f; } } }
    [Serializable]
    public sealed class Meme_9920 : MemeHeightEffect { protected override float HeightMultiplier { get { return 1f / 3f; } } }
}
