using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using UnityEngine;
using UnityEngine.UI;

namespace NewGameMode
{
    public static class TutorialRuntime
    {
        sealed class Step
        {
            public int progress;
            public string image;
            public string textKey;
            public string fallbackText;
            public bool meUp;
        }

        static AssetBundle bundle;
        static GameObject root;
        static TutorialView view;

        public static bool IsOpen { get { return root != null && root.activeSelf; } }

        // Keep tutorial text behind the same lookup used by the rest of the mod.
        // LocalizeTextDataModel is the game-facing implementation; this wrapper
        // is the stable API used by Tutorial.xml and future language packs.
        public static string GetLocalizeText(string key, string fallback = "")
        {
            try
            {
                if (!string.IsNullOrEmpty(key) && LocalizeTextDataModel.instance != null)
                {
                    string value = LocalizeTextDataModel.instance.GetText(key);
                    if (!string.IsNullOrEmpty(value) && value != key) return value;
                }
            }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] tutorial localization failed " + ex.Message); }
            return fallback ?? "";
        }

        public static void Open()
        {
            if (IsOpen) return;
            try
            {
                string path = Path.Combine(Harmony_Patch.path, "AssetsBundle/tutorial_ui.assetbundle");
                if (!File.Exists(path)) throw new IOException("Tutorial bundle missing: " + path);
                bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null) throw new IOException("Tutorial bundle load returned null");
                GameObject prefab = bundle.LoadAllAssets<GameObject>().FirstOrDefault(x => x != null && x.name == "TutorialScene");
                if (prefab == null) throw new IOException("TutorialScene prefab missing");
                root = UnityEngine.Object.Instantiate(prefab);
                root.name = "LobotomyRougeLike.TutorialScene";
                NormalizeRoot(root);
                view = root.AddComponent<TutorialView>();
                view.Initialize(root, bundle);
                root.SetActive(true);
                S1Flow.Trigger("tutorial.open", "source=title-button progress=0");
            }
            catch (Exception ex)
            {
                Close();
                Harmony_Patch.LogError("[LobotomyRougeLike] tutorial open failed " + ex);
                S1Flow.Trigger("tutorial.error", "reason=open-failed");
            }
        }

        public static void Close()
        {
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null; view = null;
            if (bundle != null) bundle.Unload(false);
            bundle = null;
        }

        static void NormalizeRoot(GameObject value)
        {
            var canvas = value.GetComponent<Canvas>() ?? value.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32000;
            var scaler = value.GetComponent<CanvasScaler>() ?? value.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            scaler.referencePixelsPerUnit = 100f;
            if (value.GetComponent<GraphicRaycaster>() == null) value.AddComponent<GraphicRaycaster>();
            var rect = value.GetComponent<RectTransform>();
            if (rect != null) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero; rect.localScale = Vector3.one; }
        }

        sealed class TutorialView : MonoBehaviour
        {
            readonly List<Step> steps = new List<Step>();
            readonly List<Sprite> generatedSprites = new List<Sprite>();
            AssetBundle sourceBundle;
            Image tutorialImage, clickSurface;
            Text meText, meUpText, meName, meUpName;
            Button nextButton;
            int progress;

            public void Initialize(GameObject sceneRoot, AssetBundle assetBundle)
            {
                sourceBundle = assetBundle;
                LoadSteps();
                tutorialImage = FindPath(sceneRoot.transform, "Tutorial").GetComponent<Image>();
                var me = FindPath(sceneRoot.transform, "Me");
                var meUp = FindPath(sceneRoot.transform, "MeUp");
                meText = FindPath(me, "Text").GetComponent<Text>(); meName = FindPath(me, "MyName").GetComponent<Text>();
                meUpText = FindPath(meUp, "Text").GetComponent<Text>(); meUpName = FindPath(meUp, "MyName").GetComponent<Text>();
                clickSurface = sceneRoot.GetComponent<Image>() ?? sceneRoot.AddComponent<Image>();
                clickSurface.color = new Color(0, 0, 0, 0); clickSurface.raycastTarget = true;
                nextButton = sceneRoot.GetComponent<Button>() ?? sceneRoot.AddComponent<Button>();
                nextButton.targetGraphic = clickSurface; nextButton.transition = Selectable.Transition.None;
                nextButton.onClick.RemoveAllListeners(); nextButton.onClick.AddListener(Next);
                Show();
            }

            void LoadSteps()
            {
                string path = Path.Combine(Harmony_Patch.path, "Config/Tutorial.xml");
                if (!File.Exists(path)) throw new IOException("Tutorial XML missing: " + path);
                var doc = new XmlDocument(); doc.Load(path);
                foreach (XmlNode node in doc.SelectNodes("/tutorial/step"))
                {
                    int number; if (!int.TryParse(node.Attributes["progress"].Value, out number)) throw new IOException("Invalid tutorial progress");
                    var key = node.Attributes["textKey"] == null ? "" : node.Attributes["textKey"].Value;
                    var fallback = node.InnerText.Trim();
                    steps.Add(new Step { progress = number, image = node.Attributes["image"].Value, textKey = key, fallbackText = fallback, meUp = string.Equals(node.Attributes["meUp"].Value, "true", StringComparison.OrdinalIgnoreCase) });
                }
                steps.Sort((a, b) => a.progress.CompareTo(b.progress));
                if (steps.Count == 0) throw new IOException("Tutorial XML has no steps");
            }

            void Show()
            {
                Step step = steps.FirstOrDefault(x => x.progress == progress) ?? steps.Last();
                tutorialImage.sprite = null;
                Sprite sprite = string.IsNullOrEmpty(step.image) ? null : sourceBundle.LoadAllAssets<Sprite>().FirstOrDefault(x => x != null && x.name == step.image);
                if (sprite == null && !string.IsNullOrEmpty(step.image))
                {
                    Texture2D texture = sourceBundle.LoadAllAssets<Texture2D>().FirstOrDefault(x => x != null && x.name == step.image);
                    if (texture != null) { sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f)); generatedSprites.Add(sprite); }
                }
                if (sprite != null) tutorialImage.sprite = sprite;
                string text = GetLocalizeText(step.textKey, step.fallbackText);
                meText.text = text; meUpText.text = text;
                string author = GetLocalizeText("rlui_tutorial_author", "行光");
                meName.text = author; meUpName.text = author;
                FindPath(transform, "Me").gameObject.SetActive(!step.meUp);
                FindPath(transform, "MeUp").gameObject.SetActive(step.meUp);
                S1Flow.Trigger("tutorial.step", "progress=" + progress + " image=" + step.image + " meUp=" + step.meUp);
            }

            void Next()
            {
                progress++;
                if (progress >= steps.Count) { S1Flow.Trigger("tutorial.close", "source=last-step"); TutorialRuntime.Close(); return; }
                Show();
            }

            void Update()
            {
                if (!TitleEntry.IsTitle || Input.GetKeyDown(KeyCode.Escape)) TutorialRuntime.Close();
            }

            void OnDestroy()
            { foreach (var sprite in generatedSprites) if (sprite != null) UnityEngine.Object.Destroy(sprite); generatedSprites.Clear(); }

            static Transform FindPath(Transform root, string path)
            {
                var result = root.Find(path); if (result != null) return result;
                Transform current = root;
                foreach (string part in path.Split('/')) { current = current == null ? null : current.Find(part); if (current == null) throw new IOException("Tutorial object missing: " + path); }
                return current;
            }
        }
    }
}
