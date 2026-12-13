using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace NewGameMode
{
    // Temporary functional panel using installed fonts and Unity controls; final resource binding remains pending.
    public sealed class S1Panel : MonoBehaviour
    {
        static S1Panel instance;
        Text status;
        readonly Dictionary<string, Button> buttons = new Dictionary<string, Button>();
        bool emotionVisible;
        bool resultVisible;
        AssetBundle moodBundle;
        GameObject moodRoot;
        public static bool ResultVisible { get { return instance != null && instance.resultVisible; } }
        public static void ShowResult() { Ensure(); instance.resultVisible = true; SettlementUI.Show(); }
        public static void HideResult() { if (instance != null && instance.resultVisible) { instance.resultVisible = false; SettlementUI.Hide(); S1Flow.Trigger("result.final_close", "source=result-panel settledUnchanged=true"); } }
        public static void ShowEmotion() { Ensure(); instance.emotionVisible = true; instance.SetMoodVisible(true); S1Flow.Trigger("emotion.prompt", "source=native-start paused=true ui=" + (instance.moodRoot == null ? "fallback" : "MoodContainer.AB")); }
        public static void ShowSetup() { Ensure(); StartSetupUI.Show(); }
        public static void HideSetup() { StartSetupUI.Hide(); }
        public static void ShowInfo(string title, string body) { Ensure(); instance.ShowInfoInternal(title, body); }
        GameObject infoRoot;
        Text infoTitle, infoBody;
        void ShowInfoInternal(string title, string body)
        {
            if (infoRoot == null) BuildInfo();
            infoTitle.text = title ?? "";
            infoBody.text = body ?? "";
            infoRoot.SetActive(true);
            infoRoot.transform.SetAsLastSibling();
        }
        void BuildInfo()
        {
            var font = status == null ? Resources.GetBuiltinResource<Font>("Arial.ttf") : status.font;
            infoRoot = new GameObject("Rogue.InfoPopup", typeof(RectTransform), typeof(Image));
            infoRoot.transform.SetParent(transform, false);
            var full = infoRoot.GetComponent<RectTransform>();
            full.anchorMin = Vector2.zero; full.anchorMax = Vector2.one; full.offsetMin = Vector2.zero; full.offsetMax = Vector2.zero;
            infoRoot.GetComponent<Image>().color = new Color(0f, 0f, 0f, .65f);
            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(infoRoot.transform, false);
            var rect = panel.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(780, 420);
            panel.GetComponent<Image>().color = new Color(.035f, .06f, .08f, .98f);
            infoTitle = new GameObject("Title", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            infoTitle.transform.SetParent(panel.transform, false);
            var tr = infoTitle.rectTransform; tr.anchorMin = tr.anchorMax = new Vector2(.5f, 1f); tr.pivot = new Vector2(.5f, 1f);
            tr.anchoredPosition = new Vector2(0, -24); tr.sizeDelta = new Vector2(720, 48);
            infoTitle.font = font; infoTitle.fontSize = 24; infoTitle.color = new Color(1f, .82f, .25f); infoTitle.alignment = TextAnchor.MiddleCenter; infoTitle.raycastTarget = false;
            infoBody = new GameObject("Body", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            infoBody.transform.SetParent(panel.transform, false);
            var br = infoBody.rectTransform; br.anchorMin = br.anchorMax = new Vector2(.5f, 1f); br.pivot = new Vector2(.5f, 1f);
            br.anchoredPosition = new Vector2(0, -84); br.sizeDelta = new Vector2(720, 250);
            infoBody.font = font; infoBody.fontSize = 18; infoBody.color = Color.white; infoBody.alignment = TextAnchor.UpperLeft;
            infoBody.horizontalOverflow = HorizontalWrapMode.Wrap; infoBody.verticalOverflow = VerticalWrapMode.Overflow; infoBody.raycastTarget = false;
            var button = new GameObject("Confirm", typeof(RectTransform), typeof(Image), typeof(Button));
            button.transform.SetParent(panel.transform, false);
            var cr = button.GetComponent<RectTransform>(); cr.anchorMin = cr.anchorMax = new Vector2(.5f, 0f); cr.pivot = new Vector2(.5f, 0f);
            cr.anchoredPosition = new Vector2(0, 26); cr.sizeDelta = new Vector2(220, 46);
            button.GetComponent<Image>().color = new Color(.16f, .32f, .4f, 1f);
            var label = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            label.transform.SetParent(button.transform, false);
            var lr = label.rectTransform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.sizeDelta = Vector2.zero;
            string ok = LocalizeTextDataModel.instance.GetText("rlui_confirm");
            if (string.IsNullOrEmpty(ok) || ok == "UNKNOWN") ok = "确认";
            label.text = ok; label.font = font; label.fontSize = 18; label.color = Color.white; label.alignment = TextAnchor.MiddleCenter; label.raycastTarget = false;
            var b = button.GetComponent<Button>(); b.targetGraphic = button.GetComponent<Image>();
            b.onClick.AddListener(() => { if (infoRoot != null) infoRoot.SetActive(false); });
            infoRoot.SetActive(false);
        }
        public static void Ensure()
        {
            if (instance != null) return;
            var go = new GameObject("LobotomyRougeLike.S1", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            DontDestroyOnLoad(go); go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay; go.GetComponent<Canvas>().sortingOrder = 31000;
            instance = go.AddComponent<S1Panel>(); instance.Build();
        }
        void Build()
        {
            var panel = new GameObject("S1Panel", typeof(RectTransform), typeof(Image)); panel.transform.SetParent(transform, false);
            var rect = panel.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(600, 640);
            panel.GetComponent<Image>().color = new Color(.035f, .06f, .08f, .96f);
            var font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            foreach (var text in Resources.FindObjectsOfTypeAll<Text>()) if (text.font != null) { font = text.font; break; }
            var label = new GameObject("Status", typeof(RectTransform), typeof(Text)); label.transform.SetParent(panel.transform, false);
            var lr = label.GetComponent<RectTransform>(); lr.anchorMin = lr.anchorMax = new Vector2(0, 1); lr.pivot = new Vector2(0, 1); lr.anchoredPosition = new Vector2(12, -8); lr.sizeDelta = new Vector2(575, 100);
            status = label.GetComponent<Text>(); status.font = font; status.fontSize = 16; status.color = Color.white;
            Add(panel, font, "Close", 595, () => { if (resultVisible) { HideResult(); return; } TitleEntry.CloseSetup(); });
            string[] emotions = { LocalizeTextDataModel.instance.GetText("rlui_mood_leisure"), LocalizeTextDataModel.instance.GetText("rlui_mood_peace"), LocalizeTextDataModel.instance.GetText("rlui_mood_anger"), LocalizeTextDataModel.instance.GetText("rlui_mood_rage") };
            for (int i = 0; i < emotions.Length; i++) { int n = i; Add(panel, font, "Emotion" + i, 155 + i * 40, () => SelectEmotionFromUi(n)); }
            panel.SetActive(false); PageTransition.BindButtons(panel); PageTransition.Attach(panel);
            LoadMoodUi();
        }

        void LoadMoodUi()
        {
            string path = Path.Combine(Harmony_Patch.path, "AssetsBundle/moodcontainer.assetbundle");
            if (!File.Exists(path)) { UiLog("load_failed reason=missing_file"); return; }
            try
            {
                moodBundle = AssetBundle.LoadFromFile(path);
                if (moodBundle == null) throw new IOException("AssetBundle.LoadFromFile returned null");
                GameObject prefab = moodBundle.LoadAsset<GameObject>("Assets/RoguelikeUI/Prefabs/MoodContainer.prefab");
                if (prefab == null) prefab = moodBundle.LoadAsset<GameObject>("MoodContainer");
                if (prefab == null) throw new IOException("MoodContainer prefab missing");
                moodRoot = Instantiate(prefab);
                moodRoot.name = "LobotomyRougeLike.MoodContainer.AB";
                moodRoot.transform.SetParent(transform, false);
                NormalizeMoodRoot(moodRoot);
                BindMoodCard(moodRoot.transform.Find("MoodDetail1"), (int)EmotionChoice.Rage, LocalizeTextDataModel.instance.GetText("rlui_mood_rage"), LocalizeTextDataModel.instance.GetText("rlui_mood_rage_desc"));
                BindMoodCard(moodRoot.transform.Find("MoodDetail2"), (int)EmotionChoice.Anger, LocalizeTextDataModel.instance.GetText("rlui_mood_anger"), LocalizeTextDataModel.instance.GetText("rlui_mood_anger_desc"));
                BindMoodCard(moodRoot.transform.Find("MoodDetail3"), (int)EmotionChoice.Peace, LocalizeTextDataModel.instance.GetText("rlui_mood_peace"), LocalizeTextDataModel.instance.GetText("rlui_mood_peace_desc"));
                BindMoodCard(moodRoot.transform.Find("MoodDetail4"), (int)EmotionChoice.Leisure, LocalizeTextDataModel.instance.GetText("rlui_mood_leisure"), LocalizeTextDataModel.instance.GetText("rlui_mood_leisure_desc"));
                moodRoot.SetActive(false); PageTransition.BindButtons(moodRoot); PageTransition.Attach(moodRoot);
                UiLog("loaded prefab=MoodContainer cards=4 bundle_kept=true");
            }
            catch (Exception ex)
            {
                UiLog("load_failed error=" + ex.GetType().Name + " message=" + (ex.Message ?? "").Replace(' ', '_'));
                if (moodRoot != null) Destroy(moodRoot);
                moodRoot = null;
                if (moodBundle != null) { moodBundle.Unload(false); moodBundle = null; }
            }
        }

        void NormalizeMoodRoot(GameObject root)
        {
            RectTransform rect = root == null ? null : root.GetComponent<RectTransform>();
            if (rect == null) return;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(1120f, 630f);
            rect.localScale = Vector3.one;
        }

        void BindMoodCard(Transform card, int choice, string name, string description)
        {
            if (card == null) { UiLog("card_missing choice=" + choice); return; }
            Text title = FindChildText(card, "Name");
            if (title != null) title.text = name;
            Text desc = FindChildText(card, "SpecialDesc");
            if (desc == null) desc = FindChildText(card, "MoodDesc");
            if (desc != null) desc.text = description;
            Button button = card.GetComponent<Button>();
            if (button == null) button = card.gameObject.AddComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            int selectedChoice = choice;
            button.onClick.AddListener(() => SelectEmotionFromUi(selectedChoice));
            if (card.GetComponent<StartUIButtonFeedback>() == null) card.gameObject.AddComponent<StartUIButtonFeedback>();
            UiLog("card_bound choice=" + choice + " name=" + (title == null ? "false" : "true") + " desc=" + (desc == null ? "false" : "true") + " button=true");
        }

        Text FindChildText(Transform root, string name)
        {
            if (root == null) return null;
            Transform direct = root.Find(name);
            if (direct != null)
            {
                Text text = direct.GetComponent<Text>();
                if (text != null) return text;
            }
            foreach (Text text in root.GetComponentsInChildren<Text>(true)) if (text != null && text.gameObject.name == name) return text;
            return null;
        }

        void SetMoodVisible(bool visible)
        {
            if (moodRoot == null) return;
            moodRoot.SetActive(visible);
            if (visible) UpdateMoodCards();
        }

        void UpdateMoodCards()
        {
            if (moodRoot == null) return;
            RogueRun run = S1Flow.Run;
            SetMoodCardState(moodRoot.transform.Find("MoodDetail1"), run, EmotionChoice.Rage);
            SetMoodCardState(moodRoot.transform.Find("MoodDetail2"), run, EmotionChoice.Anger);
            SetMoodCardState(moodRoot.transform.Find("MoodDetail3"), run, EmotionChoice.Peace);
            SetMoodCardState(moodRoot.transform.Find("MoodDetail4"), run, EmotionChoice.Leisure);
        }

        void SetMoodCardState(Transform card, RogueRun run, EmotionChoice choice)
        {
            if (card == null) return;
            bool unused = run != null && !EmotionRuntime.IsUsed(run, choice);
            card.gameObject.SetActive(unused);
            Button button = card.GetComponent<Button>();
            if (button != null) button.interactable = unused && !run.emotionSelected;
        }

        bool SelectEmotionFromUi(int choice)
        {
            try
            {
                if (!S1Flow.SelectEmotion(choice)) return false;
                emotionVisible = false;
                var page = moodRoot;
                PageTransition.Close(page, () => { if (page != null) page.SetActive(false); if (DeployUI.instance != null) { try { DeployUI.instance.OnClickStartGame(); } catch (Exception startError) { S1Flow.Fail(startError); } } });
                return true;
            }
            catch (Exception ex) { S1Flow.Fail(ex); return false; }
        }

        void UiLog(string detail)
        { try { S1Flow.Trigger("emotion.ui", detail); } catch { } }
        void Add(GameObject panel, Font font, string name, int y, Action action)
        {
            var go = new GameObject("Rogue." + name, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(panel.transform, false);
            var rect = go.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(12, -y); rect.sizeDelta = new Vector2(575, 34);
            go.GetComponent<Image>().color = new Color(.15f, .3f, .38f, 1);
            var label = new GameObject("Text", typeof(RectTransform), typeof(Text)); label.transform.SetParent(go.transform, false);
            var lr = label.GetComponent<RectTransform>(); lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.sizeDelta = Vector2.zero;
            var text = label.GetComponent<Text>(); text.font = font; text.fontSize = 16; text.color = Color.white; text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false;
            var b = go.GetComponent<Button>(); b.targetGraphic = go.GetComponent<Image>(); b.onClick.AddListener(() => { try { action(); } catch (Exception ex) { S1Flow.Fail(ex); } }); buttons.Add(name, b);
        }
        void Set(string name, bool visible, string label, bool enabled = true)
        { var b = buttons[name]; b.gameObject.SetActive(visible); b.interactable = enabled; b.GetComponentInChildren<Text>().text = label; }
        void Update()
        {
            try
            {
                if(S1Flow.SessionActive && Input.GetKeyDown(KeyCode.F8)) { var folder=System.IO.Path.Combine(Harmony_Patch.path,"Screenshots");System.IO.Directory.CreateDirectory(folder);ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder,DateTime.Now.ToString("yyyyMMdd_HHmmss_fff")+".png")); }
                S1Flow.Pump();
                string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                bool title = scene == "NewTitleScene" || scene == "AlterTitleScene";
                if (title) { S1Flow.ApplyTitleVersion(); TitleEntry.Ensure(); LogoRuntime.Pump(true); } else { LogoRuntime.Pump(scene == "Intro"); }
                var r = S1Flow.Run; bool active = S1Flow.SessionActive && r != null; bool ready = GlobalGameManager.instance != null && !GlobalGameManager.instance.loadingScreen.isLoading && !GlobalGameManager.instance.isLoaded;
                if (infoRoot != null && infoRoot.activeSelf && (scene != "Main" || S1Flow.TechnicalError != null)) infoRoot.SetActive(false);
                // Final settlement owns its own canvas. Keeping this legacy panel alive
                // created a second result page and an extra per-frame UI update loop.
                if (active && ready && scene == "Main" && r.phase == "Deploy" && r.runDay == 1 && !r.presetFilterNoticeShown)
                {
                    r.presetFilterNoticeShown = true;
                    string language = GlobalGameManager.instance == null ? "cn" : GlobalGameManager.instance.GetCurrentLanguage();
                    var creatureNames = (r.presetFilteredModFolders ?? new List<string>())
                        .Select(folder => CompatModInventory.DisplayName(folder, language))
                        .Where(name => !string.IsNullOrEmpty(name)).Distinct().ToList();
                    var equipmentNames = (r.presetFilteredEquipmentModFolders ?? new List<string>())
                        .Select(folder => CompatModInventory.DisplayName(folder, language))
                        .Where(name => !string.IsNullOrEmpty(name)).Distinct().ToList();
                    var sections = new List<string>();
                    if (creatureNames.Count > 0)
                    {
                        string body = LocalizeTextDataModel.instance.GetText("rlui_preset_filtered_body");
                        if (string.IsNullOrEmpty(body) || body == "UNKNOWN" || body.IndexOf("{0}") < 0)
                            body = "由于以下模组的自身原因，这些模组中包含的异想体无法出现在开局随机异想体中：\n{0}";
                        sections.Add(string.Format(body, string.Join("\n", creatureNames.ToArray())));
                    }
                    if (equipmentNames.Count > 0)
                    {
                        string body = LocalizeTextDataModel.instance.GetText("rlui_preset_filtered_equipment_body");
                        if (string.IsNullOrEmpty(body) || body == "UNKNOWN" || body.IndexOf("{0}") < 0)
                            body = "由于以下模组的自身原因，这些模组中包含的装备无法出现在开局随机装备中：\n{0}";
                        sections.Add(string.Format(body, string.Join("\n", equipmentNames.ToArray())));
                    }
                    if (sections.Count > 0)
                    {
                        string popupTitle = LocalizeTextDataModel.instance.GetText("rlui_preset_filtered_title");
                        if (string.IsNullOrEmpty(popupTitle) || popupTitle == "UNKNOWN") popupTitle = "兼容性提示";
                        ShowInfo(popupTitle, string.Join("\n\n", sections.ToArray()));
                        S1Flow.Trigger("preset.filter_notice", "creatures=" + string.Join(";", creatureNames.ToArray()) + " equipment=" + string.Join(";", equipmentNames.ToArray()));
                    }
                    S1Flow.Save();
                }
                if (active && ready && r.daily != null && r.daily.emotionRewardPhase == "pending" && scene == "Main")
                    DayLoop.ShowMemeChoices(EmotionRuntime.MemeGrade(r), r.daily.emotionRewardIds.Count, "emotion.ordeal", 1, r.daily.emotionRewardIds);
                var fallback = transform.GetChild(0).gameObject;
                bool showFallback = S1Flow.TechnicalError == null && emotionVisible && moodRoot == null;
                if (S1Flow.TechnicalError != null) CompatibilityPanel.ShowErrorIfNeeded();
                if (showFallback) { if (!fallback.activeSelf) fallback.SetActive(true); else { var effect = fallback.GetComponent<PageTransition>(); if (effect != null) effect.Reopen(); } }
                else if (fallback.activeSelf) PageTransition.Close(fallback, () => { if (fallback != null) fallback.SetActive(false); });
                if (moodRoot != null && emotionVisible) { if (!moodRoot.activeSelf) moodRoot.SetActive(true); UpdateMoodCards(); }
                bool error = S1Flow.TechnicalError != null;
                status.text = LocalizeTextDataModel.instance.GetText("rlui_mood_prompt");
                if (error) status.text = LocalizeTextDataModel.instance.GetText("rlui_error_technical");
                Set("Close", title && !active, LocalizeTextDataModel.instance.GetText("rlui_close"), true);
                string[] emotions = { LocalizeTextDataModel.instance.GetText("rlui_mood_leisure"), LocalizeTextDataModel.instance.GetText("rlui_mood_peace"), LocalizeTextDataModel.instance.GetText("rlui_mood_anger"), LocalizeTextDataModel.instance.GetText("rlui_mood_rage") };
                for (int i = 0; i < emotions.Length; i++) Set("Emotion" + i, moodRoot == null && emotionVisible && active && r.phase == "Deploy" && !r.emotionSelected && !EmotionRuntime.IsUsed(r, (EmotionChoice)i), emotions[i], ready && !error);
            }
            catch (Exception ex) { enabled = false; S1Flow.Fail(ex); }
        }
    }
}
