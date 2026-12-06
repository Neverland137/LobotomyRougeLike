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
    public sealed class ResearchSupportState
    {
        public bool used;
        public int submitDay = -1, grantDay = -1, totalGrade;
        public List<int> submitted = new List<int>();
        public string phase = "idle";
        public void Validate(int runDay)
        {
            if (submitDay < -1 || grantDay < -1 || submitDay > runDay || grantDay > runDay + 2 || totalGrade < 0 || submitted == null ||
                (phase != "idle" && phase != "intent" && phase != "applying" && phase != "done" && phase != "error"))
                throw new InvalidOperationException("Invalid research support state");
        }
    }

    public static class ResearchSupportRuntime
    {
        static readonly bool EntryHidden = true;
        static GameObject buttonRoot;
        static GameObject panel;
        static readonly HashSet<int> selectedIds = new HashSet<int>();
        public static bool CanSubmit(MemeModel meme)
        { return meme != null && meme.metaInfo != null && !meme.metaInfo.story_sp && !meme.metaInfo.curse && meme.metaInfo.grade >= 0 && meme.metaInfo.grade < 4; }
        public static int TotalGrade(IEnumerable<MemeModel> memes) { return memes == null ? 0 : memes.Where(CanSubmit).Sum(m => Math.Max(0, m.metaInfo.grade)); }
        public static bool Submit(RogueRun run, IEnumerable<MemeModel> source)
        {
            if (run == null || run.researchSupport == null || run.researchSupport.used || source == null) return false;
            var memes = source.Where(CanSubmit).GroupBy(m => m.instanceId).Select(g => g.First()).ToList();
            if (memes.Count < 3 || memes.Count != source.Count() || memes.Any(m => m.metaInfo.story_sp || m.metaInfo.curse || m.metaInfo.grade >= 4)) return false;
            run.researchSupport.phase = "intent"; S1Flow.SaveDayLoopChanges();
            try
            {
                run.researchSupport.phase = "applying";
                int total = TotalGrade(memes);
                foreach (var meme in memes) if (!MemeManager.instance.TryRemoveMemeInstance(meme.instanceId)) throw new InvalidOperationException("Research support meme removal failed " + meme.metaInfo.id);
                run.researchSupport.used = true; run.researchSupport.submitDay = run.runDay; run.researchSupport.grantDay = run.runDay >= 7 ? run.runDay + 2 : Math.Max(3, run.runDay + 1); run.researchSupport.totalGrade = total; run.researchSupport.submitted = memes.Select(m => m.metaInfo.id).ToList(); run.researchSupport.phase = "done";
                S1Flow.SaveDayLoopChanges(); S1Flow.Trigger("research.support.submit", "count=" + memes.Count + " totalGrade=" + total + " grantDay=" + run.researchSupport.grantDay + " storyExcluded=true"); return true;
            }
            catch (Exception ex) { run.researchSupport.phase = "error"; S1Flow.Save(); S1Flow.Fail(ex); return false; }
        }
        public static bool GrantIfDue(RogueRun run)
        {
            if (run == null || run.researchSupport == null || !run.researchSupport.used || run.researchSupport.grantDay != run.runDay || run.researchSupport.phase != "done") return false;
            EnergyAndOverload_Patch.Award_GetEquipment(new[] { 0, 0, 1000 }, run.researchSupport.totalGrade, false, true, true, false, false);
            run.researchSupport.phase = "granted"; S1Flow.Save(); S1Flow.Trigger("research.support.grant", "day=" + run.runDay + " count=" + run.researchSupport.totalGrade + " grade=A excluded=200015,300015"); return true;
        }
        public static void Pump()
        {
            if (EntryHidden) { if (buttonRoot != null) buttonRoot.SetActive(false); if (panel != null) panel.SetActive(false); return; }
            bool visible = S1Flow.SessionActive && S1Flow.Run != null && S1Flow.Run.attemptInProgress && S1Flow.Run.phase == "Manage" && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Main";
            if (!visible) { if (buttonRoot != null) buttonRoot.SetActive(false); if (panel != null) panel.SetActive(false); return; }
            if (buttonRoot == null)
            {
                buttonRoot = new GameObject("LobotomyRougeLike.ResearchSupport", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                var canvas = buttonRoot.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 30500;
                var go = new GameObject("BinahButton", typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(buttonRoot.transform, false);
                var rect = go.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(1, 1); rect.pivot = new Vector2(1, 1); rect.anchoredPosition = new Vector2(-20, -75); rect.sizeDelta = new Vector2(140, 46);
                go.GetComponent<Image>().color = new Color(.12f, .08f, .18f, .9f);
                var label = new GameObject("Text", typeof(RectTransform), typeof(Text)); label.transform.SetParent(go.transform, false); var lr = label.GetComponent<RectTransform>(); lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.sizeDelta = Vector2.zero;
                var text = label.GetComponent<Text>(); text.font = Resources.GetBuiltinResource<Font>("Arial.ttf"); text.fontSize = 22; text.alignment = TextAnchor.MiddleCenter; text.color = Color.white; text.text = LocalizeTextDataModel.instance.GetText("rlui_binah_support"); text.raycastTarget = false;
                go.GetComponent<Button>().onClick.AddListener(OpenPanel); PageTransition.BindButtons(go);
            }
            buttonRoot.SetActive(!S1Flow.Run.researchSupport.used);
        }
        static void OpenPanel()
        {
            if (panel != null) { panel.SetActive(true); var effect = panel.GetComponent<PageTransition>(); if (effect != null) effect.Reopen(); return; }
            selectedIds.Clear(); panel = new GameObject("ResearchSupportPanel", typeof(RectTransform), typeof(Image)); panel.transform.SetParent(buttonRoot.transform, false);
            var root = panel.GetComponent<RectTransform>(); root.anchorMin = root.anchorMax = new Vector2(.5f, .5f); root.pivot = new Vector2(.5f, .5f); root.anchoredPosition = Vector2.zero; root.sizeDelta = new Vector2(520, 480); panel.GetComponent<Image>().color = new Color(.04f, .03f, .08f, .98f);
            var candidates = MemeManager.instance.current_list.Where(CanSubmit).OrderBy(m => m.metaInfo.id).ToList();
            for (int i = 0; i < candidates.Count; i++)
            {
                var meme = candidates[i]; var go = new GameObject("Meme" + meme.metaInfo.id, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(panel.transform, false); var rect = go.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1); rect.pivot = new Vector2(.5f, 1); rect.anchoredPosition = new Vector2(0, -20 - i * 32); rect.sizeDelta = new Vector2(460, 28); go.GetComponent<Image>().color = new Color(.14f, .12f, .2f, 1);
                var label = new GameObject("Text", typeof(RectTransform), typeof(Text)); label.transform.SetParent(go.transform, false); var lr = label.GetComponent<RectTransform>(); lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.sizeDelta = Vector2.zero; var text = label.GetComponent<Text>(); text.font = Resources.GetBuiltinResource<Font>("Arial.ttf"); text.fontSize = 15; text.color = Color.white; text.alignment = TextAnchor.MiddleCenter; text.text = meme.metaInfo.id + "  grade=" + meme.metaInfo.grade; text.raycastTarget = false;
                go.GetComponent<Button>().onClick.AddListener(() => { if (!selectedIds.Add(meme.metaInfo.id)) selectedIds.Remove(meme.metaInfo.id); go.GetComponent<Image>().color = selectedIds.Contains(meme.metaInfo.id) ? new Color(.28f, .2f, .42f, 1) : new Color(.14f, .12f, .2f, 1); });
            }
            var submit = new GameObject("Submit", typeof(RectTransform), typeof(Image), typeof(Button)); submit.transform.SetParent(panel.transform, false); var sr = submit.GetComponent<RectTransform>(); sr.anchorMin = sr.anchorMax = new Vector2(.5f, 0); sr.pivot = new Vector2(.5f, 0); sr.anchoredPosition = new Vector2(0, 18); sr.sizeDelta = new Vector2(460, 36); submit.GetComponent<Image>().color = new Color(.25f, .16f, .38f, 1); var st = new GameObject("Text", typeof(RectTransform), typeof(Text)); st.transform.SetParent(submit.transform, false); var str = st.GetComponent<RectTransform>(); str.anchorMin = Vector2.zero; str.anchorMax = Vector2.one; str.sizeDelta = Vector2.zero; var stext = st.GetComponent<Text>(); stext.font = Resources.GetBuiltinResource<Font>("Arial.ttf"); stext.fontSize = 16; stext.alignment = TextAnchor.MiddleCenter; stext.color = Color.white; stext.text = LocalizeTextDataModel.instance.GetText("rlui_binah_submit"); stext.raycastTarget = false; submit.GetComponent<Button>().onClick.AddListener(() => { var selected = MemeManager.instance.current_list.Where(m => selectedIds.Contains(m.metaInfo.id)).ToList(); if (Submit(S1Flow.Run, selected)) { var page = panel; PageTransition.Close(page, () => { if (page != null) page.SetActive(false); }); selectedIds.Clear(); } });
            PageTransition.BindButtons(panel); PageTransition.Attach(panel);
            S1Flow.Trigger("research.support.open", "source=top-right-button candidates=" + candidates.Count);
        }
    }
}


