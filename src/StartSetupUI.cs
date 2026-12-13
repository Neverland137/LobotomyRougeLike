using System;
using System.Collections;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace NewGameMode
{
    // Supplied native prefab; no dependency on its scene-only preview assembly.
    public sealed class StartSetupUI : MonoBehaviour
    {
        static StartSetupUI current;
        public static readonly string[] DifficultyIds = { "ZAYIN", "TETH", "HE", "WAW", "ALEPH" };
        public static readonly string[] Letters = { "ז", "ט", "ה", "ו", "א" };
        static readonly string[] PortraitNames = { "Malkuth", "Yesod", "Hod", "Netzach" };
        static readonly string[] ColorHex = { "#22f900", "#1aa1ff", "#fff900", "#7a2ff2", "#ff0000" };
        readonly Sprite[] portraits = new Sprite[4];
        // Visible levels: negative difficulties then the original 1..15.
        public static readonly int[] DifficultyLevels = { -5, -4, -3, -2, -1, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15 };
        public const int DifficultyCount = 20;
        Text letter, grade, effect, ministerName, ministerEffect, startLabel, seedLabel;
        Image portrait;
        Vector2 portraitHome;
        bool portraitHomeSet;
        InputField seed;
        Button start;
        Selectable[] navigation;
        Coroutine portraitTransition;
        bool bound, confirming, busy;
        int difficulty = 5, minister;

        public static int Cycle(int value, int delta, int count) { return (value + delta % count + count) % count; }
        public static bool Supported(int index) { return index >= 0 && index < DifficultyCount; }
        public static int DifficultyLevel(int index) { return Supported(index) ? DifficultyLevels[index] : 1; }
        public static int DifficultyTier(int level) { return level < 1 ? 0 : Math.Min(4, (level - 1) / 3); }
        public static string GradeLabel(int level) { return string.Format(Localized("rlui_grade_format"), Localized("rlui_difficulty_" + DifficultyTier(level)), level); }
        public static string MinisterLabel(string id) { if (string.IsNullOrEmpty(id)) return ""; string upper = id.ToUpperInvariant(); return Array.Exists(PortraitNames, n => n.ToUpperInvariant() == upper) ? Localized("rlui_minister_" + upper.ToLowerInvariant()) : id; }
        public static string DifficultyEffectKey(int level) { return level < 0 ? "s1ui_difficulty_neg" + (-level) + "_effect" : "s1ui_difficulty_" + level.ToString("00") + "_effect"; }
        public static string MinisterEffectKey(int index) { return "s1ui_minister_" + PortraitNames[index].ToLowerInvariant() + "_effect"; }
        static string Localized(string key) { return LocalizeTextDataModel.instance.GetText(key); }
        public static uint ResolveSeed(string raw, uint emptySeed)
        {
            if (string.IsNullOrEmpty(raw)) return emptySeed;
            var random = new CustomRandom(0); random.SetSeed(raw); return random.ExportState();
        }
        static void Log(string key, string detail) { S1Flow.Trigger("s1r04ui." + key, detail); }
        static void Guard(Action action) { try { action(); } catch (Exception ex) { S1Flow.Fail(ex); } }
        T Get<T>(string path) where T : Component
        {
            var node = transform.Find("Layout/" + path);
            var component = node == null ? null : node.GetComponent<T>();
            if (component == null) throw new IOException("Start UI missing " + path + " / " + typeof(T).Name);
            return component;
        }
        public static void Show()
        {
            Guard(() => {
                if (!TitleEntry.SetupOpen || !TitleEntry.Ready) return;
                if (current == null) Load();
                current.gameObject.SetActive(true); current.transform.Find("Layout").GetComponent<PageTransition>().Reopen(); current.Refresh();
                Log("assets", "source=title-setup prefab=RoguelikeStartUI nativeUGUI=true assetMode=user-exported-bundle");
                Log("layout", "reference=1120x630 scale=Expand portrait=256x256");
                current.LogPresentation();
                Log("text", "ministerEffects=exact-user-text difficultyEffects=localize-keys continueButton=false");
                Log("isolation", "newRunCreated=false originalSaveWrite=false");
            });
        }
        public static void Hide() { if (current != null) { var view = current; PageTransition.Close(view.transform.Find("Layout").gameObject, () => { if (view != null) view.gameObject.SetActive(false); }); } }
        static void Load()
        {
            AssetBundle bundle = null; GameObject root = null;
            try
            {
                bundle = AssetBundle.LoadFromFile(Path.Combine(Harmony_Patch.path, "AssetsBundle/roguelike_start_ui"));
                if (bundle == null) throw new IOException("Cannot load roguelike_start_ui bundle");
                var prefab = bundle.LoadAsset<GameObject>("Assets/RoguelikeUI/Prefabs/RoguelikeStartUI.prefab");
                if (prefab == null) throw new IOException("Missing RoguelikeStartUI prefab");
                root = Instantiate(prefab); root.name = "LobotomyRougeLike.StartSetupUI"; root.SetActive(false);
                var bars = new GameObject("Letterbox", typeof(RectTransform), typeof(Image)); bars.transform.SetParent(root.transform, false); bars.transform.SetAsFirstSibling();
                var br = bars.GetComponent<RectTransform>(); br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.sizeDelta = Vector2.zero;
                bars.GetComponent<Image>().color = Color.black; // Modal hit surface and black margins outside the reference layout.
                var view = root.AddComponent<StartSetupUI>();
                for (int i = 0; i < 4; i++)
                {
                    view.portraits[i] = bundle.LoadAsset<Sprite>("Assets/RoguelikeUI/Art/Portraits/" + PortraitNames[i] + "Portrait.png");
                    if (view.portraits[i] == null) throw new IOException("Missing portrait " + PortraitNames[i]);
                }
                view.Bind(); PageTransition.BindButtons(root); view.start.GetComponent<StartUIButtonFeedback>().hoverScale = false; PageTransition.Attach(root.transform.Find("Layout").gameObject); current = view;
            }
            catch { if (root != null) Destroy(root); throw; }
            finally { if (bundle != null) bundle.Unload(false); }
        }
        void Bind()
        {
            var canvas = GetComponent<Canvas>();
            if (canvas == null || GetComponent<CanvasScaler>() == null || GetComponent<GraphicRaycaster>() == null)
                throw new IOException("Start UI native canvas components missing");
            canvas.sortingOrder = 31010;
            letter = Get<Text>("Content/Difficulty/Letter"); grade = Get<Text>("Content/Difficulty/Grade"); effect = Get<Text>("Content/Difficulty/Effect");
            ministerName = Get<Text>("Content/Minister/Name"); ministerEffect = Get<Text>("Content/Minister/Effect");
            portrait = Get<Image>("Content/Minister/Portrait");
            if (portrait != null) { portraitHome = portrait.rectTransform.anchoredPosition; portraitHomeSet = true; }
            effect = ScrollableEffect(effect); ministerEffect = ScrollableEffect(ministerEffect);
            effect.supportRichText = false; ministerEffect.supportRichText = false;
            grade.raycastTarget = false; // Newly added text must not cover the arrow hit areas.
            seed = Get<InputField>("Content/Seed/Input"); seed.textComponent.supportRichText = false; seedLabel = Get<Text>("Content/Seed/Label");
            start = Get<Button>("Controls/Start"); startLabel = Get<Text>("Controls/Start/Label");
            BindButton("Controls/DifficultyNext", () => ChangeDifficulty(1));
            BindButton("Controls/DifficultyPrevious", () => ChangeDifficulty(-1));
            BindButton("Controls/MinisterNext", () => ChangeMinister(1));
            BindButton("Controls/MinisterPrevious", () => ChangeMinister(-1));
            var paste = Get<Button>("Content/Seed/Paste");
            paste.onClick.AddListener(() => Guard(PasteSeed));
            AddFeedback("Content/Seed/Paste");
            start.onClick.AddListener(() => Guard(RequestStart));
            // Replace the prefab close callback so the closing animation can finish.
            Get<Button>("Controls/Close").onClick = new Button.ButtonClickedEvent();
            Get<Button>("Controls/Close").onClick.AddListener(() => Guard(() => { TitleEntry.CloseSetup(); Log("close", "hidden=true selectionsRetained=true runCreated=false"); }));
            seed.onValueChanged.AddListener(raw => Guard(() => { confirming = false; Refresh(); Log("seed", "source=input rawPreserved=true worldDraws=0"); }));
            navigation = new Selectable[] { Get<Button>("Controls/DifficultyPrevious"), Get<Button>("Controls/DifficultyNext"), Get<Button>("Controls/MinisterPrevious"), Get<Button>("Controls/MinisterNext"), Get<Button>("Content/Seed/Paste"), seed, start, Get<Button>("Controls/Close") };
            bound = true;
        }
        void BindButton(string path, Action action)
        {
            var button = Get<Button>(path); button.onClick.AddListener(() => Guard(action)); AddFeedback(path);
        }
        void AddFeedback(string path)
        { var button = Get<Button>(path); if (button.GetComponent<StartUIButtonFeedback>() == null) button.gameObject.AddComponent<StartUIButtonFeedback>(); }
        void PasteSeed()
        {
            string value = GUIUtility.systemCopyBuffer ?? string.Empty;
            seed.text = value;
            seed.Select();
            seed.ActivateInputField();
            Log("seed", "source=paste rawPreserved=true worldDraws=0");
        }
        static Text ScrollableEffect(Text text)
        {
            var original = text.rectTransform;
            var frame = new GameObject(text.name, typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            frame.layer = text.gameObject.layer;
            var rect = frame.GetComponent<RectTransform>(); rect.SetParent(original.parent, false); rect.SetSiblingIndex(original.GetSiblingIndex());
            rect.anchorMin = original.anchorMin; rect.anchorMax = original.anchorMax; rect.pivot = original.pivot;
            rect.sizeDelta = original.sizeDelta; rect.anchoredPosition3D = original.anchoredPosition3D;
            rect.localScale = original.localScale; rect.localRotation = original.localRotation;
            frame.GetComponent<Image>().color = new Color(0, 0, 0, .001f);
            text.gameObject.name = "Text"; original.SetParent(rect, false);
            original.anchorMin = new Vector2(0, 1); original.anchorMax = Vector2.one; original.pivot = new Vector2(0, 1);
            original.anchoredPosition3D = Vector3.zero; original.sizeDelta = Vector2.zero; original.localScale = Vector3.one; original.localRotation = Quaternion.identity;
            text.resizeTextForBestFit = false; text.fontSize = Math.Max(12, text.fontSize); text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Overflow; text.raycastTarget = false;
            text.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = frame.GetComponent<ScrollRect>(); scroll.content = original; scroll.viewport = rect;
            scroll.horizontal = false; scroll.vertical = true; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 25;
            return text;
        }
        void ChangeDifficulty(int delta)
        { string oldLetter = letter == null ? "" : letter.text; string oldGrade = grade == null ? "" : grade.text; difficulty = Cycle(difficulty, delta, DifficultyCount); confirming = false; Refresh(); AnimateDifficulty(oldLetter, oldGrade); LogPresentation(); }
        void ChangeMinister(int delta)
        { int old = minister; minister = Cycle(minister, delta, 4); confirming = false; AnimateMinister(old, minister, delta < 0 ? 1 : -1); Refresh(); LogPresentation(); }
        void AnimateDifficulty(string oldLetter, string oldGrade)
        {
            if (string.IsNullOrEmpty(oldLetter)) return;
            // The large Hebrew glyph changes immediately and deliberately does not animate.
            AnimateOldText(grade, oldGrade);
        }
        void AnimateOldText(Text source, string oldValue)
        {
            var old = Instantiate(source.gameObject, source.transform.parent, false).GetComponent<Text>();
            old.text = oldValue; old.enabled = true; old.raycastTarget = false; old.transform.SetAsLastSibling();
            var canvas = old.gameObject.AddComponent<CanvasGroup>(); var rect = old.rectTransform; Vector2 start = rect.anchoredPosition;
            StartCoroutine(FadeTextOut(old.gameObject, canvas, rect, start));
        }
        IEnumerator FadeTextOut(GameObject old, CanvasGroup canvas, RectTransform rect, Vector2 start)
        {
            float elapsed = 0f; while (elapsed < .25f) { elapsed += Time.unscaledDeltaTime; float t = Mathf.Clamp01(elapsed / .25f); float easeOut = 1f - (1f - t) * (1f - t); canvas.alpha = 1f - t; rect.anchoredPosition = start + Vector2.up * (28f * easeOut); yield return null; }
            Destroy(old);
        }
        void AnimateMinister(int oldIndex, int newIndex, int direction)
        {
            if (portrait == null || oldIndex == newIndex) return;
            if (portraitTransition != null) StopCoroutine(portraitTransition);
            portraitTransition = StartCoroutine(TransitionPortrait(portrait.sprite, portraits[newIndex], direction));
        }
        IEnumerator TransitionPortrait(Sprite oldSprite, Sprite newSprite, int direction)
        {
            RectTransform baseRect = portrait.rectTransform;
            if (!portraitHomeSet) { portraitHome = baseRect.anchoredPosition; portraitHomeSet = true; }
            Vector2 basePos = portraitHome; baseRect.anchoredPosition = basePos; float distance = baseRect.rect.width;
            for (int i = baseRect.parent.childCount - 1; i >= 0; i--) { var stale = baseRect.parent.GetChild(i); if (stale != null && stale.name == "MinisterPortraitIncoming") UnityEngine.Object.Destroy(stale.gameObject); }
            var oldCanvas = portrait.GetComponent<CanvasGroup>() ?? portrait.gameObject.AddComponent<CanvasGroup>(); oldCanvas.alpha = 1f;
            var incomingObject = new GameObject("MinisterPortraitIncoming", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            incomingObject.transform.SetParent(baseRect.parent, false); incomingObject.transform.SetSiblingIndex(baseRect.GetSiblingIndex() + 1);
            var incomingRect = incomingObject.GetComponent<RectTransform>(); incomingRect.anchorMin = baseRect.anchorMin; incomingRect.anchorMax = baseRect.anchorMax; incomingRect.pivot = baseRect.pivot; incomingRect.sizeDelta = baseRect.sizeDelta; incomingRect.localScale = baseRect.localScale; incomingRect.localRotation = baseRect.localRotation;
            incomingRect.anchoredPosition = basePos - Vector2.right * direction * distance;
            var incoming = incomingObject.GetComponent<Image>(); incoming.sprite = newSprite; incoming.preserveAspect = portrait.preserveAspect; incoming.raycastTarget = false;
            var incomingCanvas = incomingObject.GetComponent<CanvasGroup>(); incomingCanvas.alpha = 0f;
            float elapsed = 0f; while (elapsed < .3f) { elapsed += Time.unscaledDeltaTime; float t = Mathf.Clamp01(elapsed / .3f); float oldEase = t * t; float newEase = 1f - (1f - t) * (1f - t); oldCanvas.alpha = 1f - t; baseRect.anchoredPosition = basePos + Vector2.right * direction * distance * oldEase; incomingCanvas.alpha = t; incomingRect.anchoredPosition = basePos - Vector2.right * direction * distance * (1f - newEase); yield return null; }
            portrait.sprite = newSprite; portrait.rectTransform.anchoredPosition = basePos; oldCanvas.alpha = 1f; Destroy(incomingObject); portraitTransition = null;
        }
        void LogPresentation()
        {
            int level = DifficultyLevel(difficulty);
            Log("difficulty", "grade=" + level + " label=" + GradeLabel(level) + " effectKey=" + DifficultyEffectKey(level) + " gameplaySupported=" + Supported(difficulty));
            S1Flow.Trigger("difficulty.text", "level=" + level + " key=" + DifficultyEffectKey(level));
            Log("minister", "selected=" + MinisterEffects.Names[minister] + " name=" + ministerName.text + " effectKey=" + MinisterEffectKey(minister) + " worldDraws=0");
        }
        void Refresh()
        {
            if (!bound) return;
            int level = DifficultyLevel(difficulty);
            int tier = DifficultyTier(level);
            grade.text = GradeLabel(level); letter.text = Localized("rlui_difficulty_letter_" + tier); Color color;
            if (!ColorUtility.TryParseHtmlString(ColorHex[tier], out color)) throw new IOException("Difficulty color invalid");
            letter.color = color; if (portraitTransition == null) { portrait.sprite = portraits[minister]; if (portraitHomeSet) portrait.rectTransform.anchoredPosition = portraitHome; }
            ministerName.text = MinisterLabel(PortraitNames[minister]);
            ministerEffect.text = Localized(MinisterEffectKey(minister));
            effect.text = Localized(DifficultyEffectKey(level));
            seedLabel.text = Localized("s1ui_seed_label");
            bool ready = TitleEntry.SetupOpen && TitleEntry.Ready && !busy;
            start.interactable = ready && Supported(difficulty);
            var reachable = new List<Selectable>();
            foreach (var item in navigation) if (item.gameObject.activeInHierarchy && item.IsInteractable()) reachable.Add(item);
            for (int i = 0; i < reachable.Count; i++) { var nav = new Navigation { mode = Navigation.Mode.Explicit }; nav.selectOnDown = nav.selectOnRight = reachable[(i + 1) % reachable.Count]; nav.selectOnUp = nav.selectOnLeft = reachable[(i + reachable.Count - 1) % reachable.Count]; reachable[i].navigation = nav; }
            startLabel.text = Localized(!Supported(difficulty) ? "s1ui_start_unavailable" : confirming ? "s1ui_start_replace" : "s1ui_start");
        }
        void RequestStart()
        {
            if (busy || !TitleEntry.SetupOpen || !TitleEntry.Ready || !Supported(difficulty))
            { Log("start", "accepted=false supported=" + Supported(difficulty) + " worldDraws=0"); return; }
            if (S1Flow.HasRun && !confirming) { confirming = true; Refresh(); Log("discard", "confirmed=false worldDraws=0 originalFilesRetained=true"); return; }
            bool confirmed = confirming; busy = true;
            try
            {
                uint value = ResolveSeed(seed.text, unchecked((uint)DateTime.UtcNow.Ticks));
                Log("seed", "source=start rawEmpty=" + string.IsNullOrEmpty(seed.text) + " numericSeed=" + value + " worldDraws=0");
                int level = DifficultyLevel(difficulty);
                bool accepted = TitleEntry.ConfirmMinisterStart(value, confirmed, MinisterEffects.Names[minister], level);
                Log("start", "source=provided-prefab accepted=" + accepted + " difficulty=" + level + " minister=" + MinisterEffects.Names[minister]);
                if (accepted) Log("discard", "confirmed=" + confirmed + " source=validated-start");
            }
            finally { busy = false; confirming = false; Refresh(); }
        }
        void Update() { Guard(() => { if (!bound) return; if (!TitleEntry.IsTitle || !TitleEntry.SetupOpen || S1Flow.TechnicalError != null) Hide(); else Refresh(); }); }
        void OnDisable() { confirming = false; }
        void OnDestroy() { if (current == this) current = null; }
    }
}
