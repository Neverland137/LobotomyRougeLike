using System;
using Assets.Scripts.UI.Utils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewGameMode
{
    // Full setup UI can subscribe without owning Main, saves, or the run coordinator.
    public sealed class TitleEntry : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        static TitleEntry current, continueEntry, tutorialEntry;
        static uint setupRandomState;
        public static event Action OpenRequested;
        public static bool SetupOpen { get; private set; }
        public GameObject Original { get; private set; }
        public Button Entry { get; private set; }
        RectTransform originalRect, entryRect;
        Text entryLabel;
        Text normalLabel;
        Color enabledLabelColor;
        bool continuation;
        NewTitleScript.TitleObject hover;
        public GameObject HoverObject { get { return hover == null ? null : hover.dayObject; } }
        public Text Label { get { return entryLabel; } }
        public Text OriginalLabel { get { return MainLabel(Original); } }
        static Text MainLabel(GameObject root)
        {
            foreach (var text in root.GetComponentsInChildren<Text>(true))
            {
                var localized = text.GetComponent<LocalizeTextLoadScript>();
                if (localized != null && !string.IsNullOrEmpty(localized.id)) return text;
            }
            return root.GetComponentInChildren<Text>(true);
        }
        public static bool IsTitle
        {
            get { var s = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name; return s == "NewTitleScene" || s == "AlterTitleScene"; }
        }
        public static bool Ready
        {
            get { var g = GlobalGameManager.instance; return IsTitle && g != null && g.loadingScreen != null && !g.loadingScreen.isLoading && !g.isLoaded && !S1Flow.SessionActive && S1Flow.TechnicalError == null; }
        }
        public static void Ensure()
        {
            if (!IsTitle) return;
            var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (current != null && current.gameObject.scene == activeScene)
            {
                // Native title buttons can finish binding one frame after the
                // explore clone; retry the auxiliary clones without duplicating it.
                var titleReady = NewTitleScript.instance;
                var alterReady = AlterTitleController.Controller;
                EnsureContinueEntry(titleReady, alterReady);
                EnsureTutorialEntry(titleReady, alterReady);
                TitleCompatEntry.Ensure(current);
                return;
            }
            GameObject source = null;
            var title = NewTitleScript.instance;
            if (title != null && title.gameObject.scene == activeScene)
            {
                var item = title.GetObject(1);
                if (item != null) source = item.button;
            }
            var alter = AlterTitleController.Controller;
            if (source == null && alter != null && alter.gameObject.scene == activeScene)
                foreach (var item in alter.buttons) if (item.actionType == AlterTitleController.TitleActionType.NEWGAME) { source = item.button.gameObject; break; }
            if (source == null) return; // Title hierarchy may still be loading; S1Panel retries next frame.
            var originalTexts = source.GetComponentsInChildren<Text>(true);
            int labelIndex = Array.IndexOf(originalTexts, MainLabel(source));
            var clone = Instantiate(source, source.transform.parent, false);
            clone.name = "Rogue.ExploreBranch";
            // Cloned serialized callbacks point to the original title controller. Replace them all.
            foreach (var button in clone.GetComponentsInChildren<Button>(true)) button.onClick = new Button.ButtonClickedEvent();
            foreach (var trigger in clone.GetComponentsInChildren<EventTrigger>(true)) trigger.triggers.Clear();
            var texts = clone.GetComponentsInChildren<Text>(true);
            if (labelIndex >= 0) { var label = texts[labelIndex].GetComponent<LocalizeTextLoadScript>(); if (label != null) { label.id = "Rouge_Title_Start_Button"; label.SetTextForcely(LocalizeTextDataModel.instance.GetText(label.id)); } }
            var palette = clone.GetComponent<EventColorSetting>();
            if (palette != null) palette.eventActivated = true;
            if (labelIndex >= 0) { texts[labelIndex].text = LocalizeTextDataModel.instance.GetText("Rouge_Title_Start_Button"); texts[labelIndex].color = palette == null ? originalTexts[labelIndex].color : palette.defaultColor; }
            var layout = clone.GetComponent<LayoutElement>() ?? clone.AddComponent<LayoutElement>(); layout.ignoreLayout = true;
            var entry = clone.AddComponent<TitleEntry>(); current = entry; entry.Original = source; entry.Entry = clone.GetComponent<Button>() ?? clone.AddComponent<Button>();
            if (title != null && title.gameObject.scene == clone.scene)
            {
                var native = title.GetObject(1);
                var frame = CloneChild(source.transform, clone.transform, native.dayObject.transform).gameObject;
                entry.hover = new NewTitleScript.TitleObject { button = clone, dayObject = frame, dayText = CloneChild(native.dayObject.transform, frame.transform, native.dayText.transform).GetComponent<Text>() };
                entry.hover.OnExit();
            }
            if (labelIndex >= 0)
            {
                entry.entryLabel = texts[labelIndex]; entry.enabledLabelColor = texts[labelIndex].color;
                // The native Continue label may have been dimmed because no campaign save exists.
                Text normal = null;
                if (title != null && title.gameObject.scene == clone.scene) { var item = title.GetObject(1); if (item != null && item.button != null) normal = MainLabel(item.button); }
                if (normal == null && alter != null && alter.gameObject.scene == clone.scene)
                    foreach (var item in alter.buttons) if (item.actionType == AlterTitleController.TitleActionType.NEWGAME) { normal = MainLabel(item.button.gameObject); break; }
                entry.normalLabel = normal;
                entry.enabledLabelColor = title != null && title.gameObject.scene == clone.scene ? Color.black : Color.white;
                entry.enabledLabelColor.a = 1; // AlterTitle's text starts transparent before its reveal animation.
            }
            if (entry.Entry.targetGraphic == null) entry.Entry.targetGraphic = clone.GetComponent<Graphic>();
            if (palette != null && palette.SyncWithButton) palette.SyncButton = entry.Entry;
            entry.originalRect = source.GetComponent<RectTransform>(); entry.entryRect = clone.GetComponent<RectTransform>();
            entry.Entry.onClick.AddListener(OpenSetup);
            if (clone.GetComponent<StartUIButtonFeedback>() == null) clone.AddComponent<StartUIButtonFeedback>();
            clone.SetActive(true); PageTransition.BindButtons(clone, false);
            entry.Place();
            S1Flow.Trigger("title.entry_ready", "scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " clonedNew=true label=探索支部 day50Required=false endingRequired=false");
            EnsureContinueEntry(title, alter);
            EnsureTutorialEntry(title, alter);
            TitleCompatEntry.Ensure(current);
        }
        static void EnsureTutorialEntry(NewTitleScript title, AlterTitleController alter)
        {
            if (tutorialEntry != null) return;
            GameObject source = null;
            // Clone the native Challenge button so the tutorial sits beside the
            // challenge entry, matching the existing roguelike title buttons.
            if (title != null && title.gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene()) { var item = title.GetObject(3); if (item != null) source = item.button; }
            if (source == null && alter != null && alter.gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene())
                foreach (var item in alter.buttons) if (item.actionType == AlterTitleController.TitleActionType.CHALLENGE) { source = item.button.gameObject; break; }
            if (source == null) return;
            var originalTexts = source.GetComponentsInChildren<Text>(true); var originalLabel = MainLabel(source); int labelIndex = Array.IndexOf(originalTexts, originalLabel);
            var clone = Instantiate(source, source.transform.parent, false); clone.name = "Rogue.TutorialBranch";
            foreach (var button in clone.GetComponentsInChildren<Button>(true)) button.onClick = new Button.ButtonClickedEvent();
            foreach (var trigger in clone.GetComponentsInChildren<EventTrigger>(true)) trigger.triggers.Clear();
            var texts = clone.GetComponentsInChildren<Text>(true);
            Color exploreColor = current != null && current.entryLabel != null ? current.entryLabel.color : continueEntry != null && continueEntry.entryLabel != null ? continueEntry.entryLabel.color : (labelIndex >= 0 ? texts[labelIndex].color : Color.white);
            if (labelIndex >= 0) exploreColor.a = texts[labelIndex].color.a;
            if (labelIndex >= 0) { var label = texts[labelIndex].GetComponent<LocalizeTextLoadScript>(); if (label != null) { label.id = "Rouge_Title_Tutorial_Button"; label.SetTextForcely(LocalizeTextDataModel.instance.GetText(label.id)); } texts[labelIndex].text = LocalizeTextDataModel.instance.GetText("Rouge_Title_Tutorial_Button"); texts[labelIndex].color = exploreColor; }
            var layout = clone.GetComponent<LayoutElement>() ?? clone.AddComponent<LayoutElement>(); layout.ignoreLayout = true;
            var entry = clone.AddComponent<TitleEntry>(); tutorialEntry = entry; entry.Original = source; entry.Entry = clone.GetComponent<Button>() ?? clone.AddComponent<Button>();
            var feedback = clone.GetComponent<StartUIButtonFeedback>() ?? clone.AddComponent<StartUIButtonFeedback>(); feedback.hoverScale = false;
            if (labelIndex >= 0) { entry.entryLabel = texts[labelIndex]; entry.enabledLabelColor = exploreColor; }
            if (entry.Entry.targetGraphic == null) entry.Entry.targetGraphic = clone.GetComponent<Graphic>();
            entry.originalRect = source.GetComponent<RectTransform>(); entry.entryRect = clone.GetComponent<RectTransform>();
            entry.Entry.onClick.AddListener(TutorialRuntime.Open); clone.SetActive(true); entry.Place();
            S1Flow.Trigger("title.tutorial_entry_ready", "scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " label=查看教程");
        }
        static void EnsureContinueEntry(NewTitleScript title, AlterTitleController alter)
        {
            if (continueEntry != null) return;
            GameObject source = null;
            if (title != null && title.gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene()) { var item = title.GetObject(2); if (item != null) source = item.button; }
            if (source == null && alter != null && alter.gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene())
                foreach (var item in alter.buttons) if (item.actionType == AlterTitleController.TitleActionType.CONTINUE) { source = item.button.gameObject; break; }
            if (source == null) return;
            var originalTexts = source.GetComponentsInChildren<Text>(true); var originalLabel = MainLabel(source); int labelIndex = Array.IndexOf(originalTexts, originalLabel);
            var clone = Instantiate(source, source.transform.parent, false); clone.name = "Rogue.ContinueBranch";
            foreach (var button in clone.GetComponentsInChildren<Button>(true)) button.onClick = new Button.ButtonClickedEvent();
            foreach (var trigger in clone.GetComponentsInChildren<EventTrigger>(true)) trigger.triggers.Clear();
            var texts = clone.GetComponentsInChildren<Text>(true);
            if (labelIndex >= 0) { var label = texts[labelIndex].GetComponent<LocalizeTextLoadScript>(); if (label != null) { label.id = "Rouge_Title_Continue_Button"; label.SetTextForcely(LocalizeTextDataModel.instance.GetText(label.id)); } texts[labelIndex].text = LocalizeTextDataModel.instance.GetText("Rouge_Title_Continue_Button"); }
            var layout = clone.GetComponent<LayoutElement>() ?? clone.AddComponent<LayoutElement>(); layout.ignoreLayout = true;
            var entry = clone.AddComponent<TitleEntry>(); continueEntry = entry; entry.continuation = true; entry.Original = source; entry.Entry = clone.GetComponent<Button>() ?? clone.AddComponent<Button>();
            var feedback = clone.GetComponent<StartUIButtonFeedback>() ?? clone.AddComponent<StartUIButtonFeedback>(); feedback.hoverScale = false;
            if (title != null && title.gameObject.scene == clone.scene)
            {
                var native = title.GetObject(2);
                if (native != null && native.dayObject != null)
                {
                    var frame = CloneChild(source.transform, clone.transform, native.dayObject.transform).gameObject;
                    entry.hover = new NewTitleScript.TitleObject { button = clone, dayObject = frame, dayText = CloneChild(native.dayObject.transform, frame.transform, native.dayText.transform).GetComponent<Text>() };
                    entry.hover.OnExit();
                }
            }
            if (labelIndex >= 0) { entry.entryLabel = texts[labelIndex]; entry.enabledLabelColor = texts[labelIndex].color; }
            if (entry.Entry.targetGraphic == null) entry.Entry.targetGraphic = clone.GetComponent<Graphic>();
            entry.originalRect = source.GetComponent<RectTransform>(); entry.entryRect = clone.GetComponent<RectTransform>();
            entry.Entry.onClick.AddListener(ContinueExplore); clone.SetActive(true); entry.Place();
            S1Flow.Trigger("title.continue_entry_ready", "scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " label=继续探索 hasRun=" + S1Flow.HasRun);
        }
        static Transform CloneChild(Transform source, Transform clone, Transform child)
        {
            if (child == source) return clone;
            if (child.IsChildOf(source)) return CloneChild(source, clone, child.parent).GetChild(child.GetSiblingIndex());
            var copy = Instantiate(child.gameObject, child.parent, false).transform;
            copy.position += clone.position - source.position; copy.SetParent(clone, true); return copy;
        }
        public void OnPointerEnter(PointerEventData data)
        {
            try { if (!Ready || hover == null) return; hover.OnEnter(S1Flow.Run == null ? 1 : S1Flow.Run.runDay); S1Flow.Trigger("title.hover", "nativeFrame=true visible=true"); }
            catch (Exception ex) { S1Flow.Fail(ex); }
        }
        public void OnPointerExit(PointerEventData data)
        { try { if (hover != null) { hover.OnExit(); S1Flow.Trigger("title.hover_exit", "nativeFrame=true visible=false"); } } catch (Exception ex) { S1Flow.Fail(ex); } }
        void Place()
        {
            entryRect.anchorMin = originalRect.anchorMin; entryRect.anchorMax = originalRect.anchorMax; entryRect.pivot = originalRect.pivot;
            entryRect.sizeDelta = originalRect.sizeDelta;
            var feedback = GetComponent<StartUIButtonFeedback>();
            if (feedback != null) feedback.SetBaseScale(originalRect.localScale); else entryRect.localScale = originalRect.localScale;
            var parent = originalRect.parent;
            var corners = new Vector3[4];
            originalRect.GetWorldCorners(corners);
            float width = Mathf.Abs(parent.InverseTransformPoint(corners[3]).x - parent.InverseTransformPoint(corners[0]).x);
            var position = parent.InverseTransformPoint(originalRect.position);
            float direction = gameObject.scene.name == "NewTitleScene" ? 1f : -1f;
            position.x += direction * width * 1.1f;
            entryRect.position = parent.TransformPoint(position);
            Entry.interactable = Ready && (!continuation || S1Flow.HasRun);
        }
        void LateUpdate() { try { if (Original != null) Place(); if (normalLabel != null && normalLabel.color.a > .9f) enabledLabelColor = normalLabel.color; if (Entry.interactable && entryLabel != null) entryLabel.color = enabledLabelColor; } catch (Exception ex) { enabled = false; S1Flow.Fail(ex); } }
        void OnDestroy() { if (current == this) current = null; if (continueEntry == this) continueEntry = null; if (tutorialEntry == this) tutorialEntry = null; SetupOpen = false; S1Panel.HideSetup(); }
        public static void OpenSetup()
        {
            try
            {
                if (!Ready) { S1Flow.Trigger("title.setup_rejected", "reason=not-ready"); return; }
                SetupOpen = true;
                setupRandomState = Harmony_Patch.customRandom.ExportState();
                S1Flow.Trigger("title.setup_open", "scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " runCreated=false");
                if (OpenRequested != null) OpenRequested(); else S1Panel.ShowSetup();
            }
            catch (Exception ex) { S1Flow.Fail(ex); }
        }
        public static void CloseSetup()
        { SetupOpen = false; S1Panel.HideSetup(); S1Flow.Trigger("title.setup_close", "runCreated=false"); S1Flow.StartTrigger("seed.noop", "action=setup-close prngBefore="+setupRandomState+" prngAfter="+Harmony_Patch.customRandom.ExportState()); }
        static void ContinueExplore()
        {
            try
            {
                if (!Ready || !S1Flow.HasRun) { S1Flow.Trigger("title.continue_rejected", "reason=not-ready-or-missing-run"); return; }
                var accepted = S1Flow.Continue();
                S1Flow.Trigger("title.continue_explore", "accepted=" + accepted + " source=title-button");
            }
            catch (Exception ex) { S1Flow.Fail(ex); }
        }
        public static bool ConfirmStart(uint seed, bool discardConfirmed)
        { S1Flow.Trigger("title.setup_rejected", "reason=minister-selection-required draws=0"); return false; }
        public static bool ContinueSetup()
        {
            if (!SetupOpen || !Ready || !S1Flow.HasRun) return false;
            bool continued = S1Flow.Continue();
            if (continued) { SetupOpen = false; S1Panel.HideSetup(); }
            return continued;
        }
        public static bool ConfirmMinisterStart(uint seed, bool discardConfirmed, string minister, int difficulty = 0)
        {
            if (!SetupOpen || !Ready) { S1Flow.Trigger("title.setup_rejected", "reason=confirm-without-open-or-ready"); return false; }
            S1Flow.Trigger("title.setup_confirm", "source=前往支部 seed=" + seed);
            bool started = S1Flow.BeginWithMinister(seed, discardConfirmed, minister, difficulty);
            if (started) { SetupOpen = false; S1Panel.HideSetup(); }
            return started;
        }
    }
}

