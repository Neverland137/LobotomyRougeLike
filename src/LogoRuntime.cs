using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace NewGameMode
{
    public static class LogoRuntime
    {
        static GameObject root;
        static string startScene;
        static bool shown;
        static readonly FieldInfo IntroElapsed = typeof(IntroPlayer).GetField("_elapsedTime", BindingFlags.Instance | BindingFlags.NonPublic);

        public static void Pump(bool title)
        {
            string active = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            bool allowed = title || active == "Intro";
            if (!allowed)
            {
                DestroyRoot();
                startScene = null;
                shown = false;
                return;
            }
            if (startScene == null) startScene = active;
            if (shown || root != null) return;
            if (active == "Intro" && !IntroReady()) return;
            try
            {
                string path = Path.Combine(Harmony_Patch.path, "Sprite/LOGO.png");
                if (!File.Exists(path)) throw new IOException("LOGO.png missing: " + path);
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!texture.LoadImage(File.ReadAllBytes(path))) throw new IOException("LOGO.png decode failed");
                var sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
                root = new GameObject("LobotomyRougeLike.Logo", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                UnityEngine.Object.DontDestroyOnLoad(root);
                root.transform.SetParent(null, false);
                var canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.overrideSorting = true; canvas.sortingOrder = 32050;
                var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = .5f;
                var imageObject = new GameObject("Image", typeof(RectTransform), typeof(Image)); imageObject.transform.SetParent(root.transform, false);
                var rect = imageObject.GetComponent<RectTransform>(); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
                var image = imageObject.GetComponent<Image>(); image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false; image.color = new Color(1f, 1f, 1f, 0f);
                var fade = root.AddComponent<LogoFadeDriver>(); fade.Initialize(image, startScene);
                S1Flow.Trigger("logo.open", "scene=" + active + " startScene=" + startScene + " asset=Sprite/LOGO.png fade=1s_hold=3s_out=1s");
            }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] logo open failed " + ex.Message); DestroyRoot(); }
        }

        internal static void Finished(GameObject host, string active)
        {
            if (root != host) return;
            shown = true;
            root = null;
            S1Flow.Trigger("logo.done", "scene=" + active + " fade=complete");
        }

        static bool IntroReady()
        {
            var intro = UnityEngine.Object.FindObjectOfType<IntroPlayer>();
            if (intro == null || IntroElapsed == null) return false;
            try { return Convert.ToSingle(IntroElapsed.GetValue(intro)) >= 11f; }
            catch { return false; }
        }

        static void DestroyRoot()
        {
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null;
        }
    }

    sealed class LogoFadeDriver : MonoBehaviour
    {
        const float FadeSeconds = 1f;
        const float HoldSeconds = 3f;
        Image image;
        string scene;

        public void Initialize(Image target, string activeScene)
        {
            image = target;
            scene = activeScene;
        }

        void Start()
        {
            StartCoroutine(FadeInAndOut());
        }

        IEnumerator FadeInAndOut()
        {
            float time = 0f;
            while (time < FadeSeconds)
            {
                SetAlpha(time / FadeSeconds);
                time += Time.deltaTime;
                yield return null;
            }
            SetAlpha(1f);
            yield return new WaitForSeconds(HoldSeconds);
            time = 0f;
            while (time < FadeSeconds)
            {
                SetAlpha(1f - time / FadeSeconds);
                time += Time.deltaTime;
                yield return null;
            }
            SetAlpha(0f);
            LogoRuntime.Finished(gameObject, scene);
            Destroy(gameObject);
        }

        void SetAlpha(float alpha)
        {
            if (image == null) return;
            Color color = image.color;
            color.a = Mathf.Clamp01(alpha);
            image.color = color;
        }
    }
}
