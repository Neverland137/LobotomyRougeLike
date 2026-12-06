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
    public sealed class Meme_9901 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_9902 : MissingMemeScript
    {
        float timer = 60f;
        public override void OnFixedUpdate()
        {
            timer -= Time.deltaTime;
            if (timer > 0f) return;
            timer = 60f;
            float roll = Harmony_Patch.customRandom.NextFloat();
            int level = roll < .02f ? 3 : Harmony_Patch.customRandom.NextInt(1, 4);
            float speed = MissingMemeRuntime.Has(10009) ? 1f : roll < .02f ? 10f : level == 1 ? 1f : level == 2 ? 1.5f : 2f;
            var manager = GameManager.currentGameManager;
            if (manager == null || manager.state != GameState.PLAYING) return;
            manager.SetPlaySpeed(speed == 1f ? 1 : level);
            manager.SetPlaySpeedForcely(speed);
            if (speed == 10f) { Time.timeScale = 10f; Time.fixedDeltaTime = .03f; }
        }
        public override void OnRelease()
        {
            var manager = GameManager.currentGameManager;
            if (manager == null || manager.state != GameState.PLAYING || Time.timeScale <= 2f) return;
            manager.SetPlaySpeedForcely(1f);
            manager.SetPlaySpeed(1);
        }
    }

    [Serializable]
    public sealed class Meme_9903 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_9904 : MissingMemeScript
    {
        public override void OnGiveDamage(UnitModel actor, UnitModel target, ref DamageInfo dmg)
        {
            var worker = actor as AgentModel; if (worker == null || target == null) return;
            int count = AgentManager.instance.GetAgentList().Count(a => a != null && !a.IsDead() && a.IsSuppressing() && (a.target == target || a.targetWorker == target));
            float factor = Math.Max(.1f, 1f - count * .05f); dmg.min *= factor; dmg.max *= factor;
        }
    }

    [Serializable]
    public sealed class Meme_9905 : MissingMemeScript
    {
    }

    [Serializable]
    public sealed class Meme_9906 : MissingMemeScript
    {
        GameObject overlay;
        Texture2D texture;
        Sprite sprite;
        float retry;
        public override void OnGet() { base.OnGet(); OnStageStart(); }
        public override void OnFixedUpdate()
        {
            if (overlay != null) return;
            retry -= Time.deltaTime;
            if (retry <= 0f) { retry = 1f; OnStageStart(); }
        }
        public override void OnStageStart()
        {
            if (overlay != null || GameStatusUI.GameStatusUI.Window == null) return;
            string path = Path.Combine(Harmony_Patch.path, "Sprite/ViewParadox.png");
            if (!File.Exists(path)) return;
            var canvas = GameStatusUI.GameStatusUI.Window.transform.Find("Canvas");
            if (canvas == null) return;
            texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(File.ReadAllBytes(path));
            overlay = new GameObject("Meme9906ViewParadox", typeof(RectTransform), typeof(Image));
            overlay.transform.SetParent(canvas, false);
            var rect = overlay.GetComponent<RectTransform>(); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
            var image = overlay.GetComponent<Image>(); sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f)); image.sprite = sprite; image.preserveAspect = false; image.raycastTarget = false;
            overlay.transform.SetAsLastSibling();
        }
        public override void OnRelease()
        {
            if (overlay != null) UnityEngine.Object.Destroy(overlay);
            if (sprite != null) UnityEngine.Object.Destroy(sprite);
            if (texture != null) UnityEngine.Object.Destroy(texture);
            overlay = null;
            sprite = null; texture = null;
        }
    }

    [Serializable]
    public sealed class Meme_9907 : MissingMemeScript
    {
        Camera mainCamera, uiCamera;
        CameraFilterPack_Pixel_Pixelisation pixels;
        CameraFilterPack_Noise_TV noise;
        CameraFilterPack_TV_Vignetting vignette;
        CameraFilterPack_FX_Glitch3 glitch;
        YesodBossCameraScript uiEffect;
        RenderTexture previousTexture;
        CameraClearFlags previousFlags;
        float timer;

        void Apply()
        {
            try
            {
                var camera = Camera.main;
                if (camera != null && (mainCamera != camera || pixels == null))
                {
                    ClearMain(); mainCamera = camera;
                    pixels = camera.gameObject.AddComponent<CameraFilterPack_Pixel_Pixelisation>();
                    pixels._Pixelisation = 2f; pixels._SizeX = .6f; pixels._SizeY = 1f; pixels.enabled = false;
                    noise = camera.gameObject.AddComponent<CameraFilterPack_Noise_TV>(); noise.Fade = .075f;
                    vignette = camera.gameObject.AddComponent<CameraFilterPack_TV_Vignetting>();
                    vignette.Vignetting = 1f; vignette.VignettingFull = 0f; vignette.VignettingColor = Color.black;
                    glitch = camera.gameObject.AddComponent<CameraFilterPack_FX_Glitch3>(); glitch._Noise = 1f; glitch._Glitch = .06f; glitch.enabled = false;
                }
                var ui = UIActivateManager.instance == null ? null : UIActivateManager.instance.GetCam();
                if (uiEffect == null && ui != null && ui.targetTexture == null)
                {
                    var prefab = Prefab.LoadPrefab("Effect/SefiraBoss/YesodBossRenderCamera");
                    if (prefab == null) return;
                    uiEffect = prefab.GetComponent<YesodBossCameraScript>();
                    if (uiEffect == null) { UnityEngine.Object.Destroy(prefab); return; }
                    uiCamera = ui; previousTexture = ui.targetTexture; previousFlags = ui.clearFlags;
                    prefab.transform.localPosition = ui.transform.localPosition;
                    prefab.transform.localScale = ui.transform.localScale;
                    prefab.transform.localRotation = ui.transform.localRotation;
                    uiEffect.Init(ui);
                }
            }
            catch (Exception ex) { Harmony_Patch.logger.Error(ex); }
        }
        void ClearMain()
        {
            if (pixels != null) UnityEngine.Object.Destroy(pixels);
            if (noise != null) UnityEngine.Object.Destroy(noise);
            if (vignette != null) UnityEngine.Object.Destroy(vignette);
            if (glitch != null) UnityEngine.Object.Destroy(glitch);
            pixels = null; noise = null; vignette = null; glitch = null; mainCamera = null;
        }
        public override void OnGet() { base.OnGet(); Apply(); }
        public override void OnStageStart() { Apply(); }
        public override void OnFixedUpdate() { timer -= Time.deltaTime; if (timer <= 0f) { timer = 1f; Apply(); } }
        public override void OnRelease()
        {
            ClearMain();
            if (uiEffect != null)
            {
                if (uiCamera != null && uiCamera.targetTexture == uiEffect.renderTexture) { uiCamera.targetTexture = previousTexture; uiCamera.clearFlags = previousFlags; }
                if (uiEffect.filter != null) UnityEngine.Object.Destroy(uiEffect.filter);
                if (uiEffect.renderTexture != null) { uiEffect.renderTexture.Release(); UnityEngine.Object.Destroy(uiEffect.renderTexture); }
                UnityEngine.Object.Destroy(uiEffect.gameObject);
            }
            uiEffect = null; uiCamera = null; previousTexture = null;
        }
    }

    [Serializable]
    public sealed class Meme_9908 : MissingMemeScript
    {
        float timer = 30f;
        public override void OnFixedUpdate()
        {
            timer -= Time.deltaTime;
            if (timer > 0f || CameraMover.instance == null || CameraMover.instance.targetCamera == null) return;
            timer = 30f;
            var mover = CameraMover.instance;
            var nodes = PlayerModel.instance.GetOpenedAreaList().Where(s => s != null && s.sefiraPassage != null)
                .SelectMany(s => s.sefiraPassage.GetNodeList()).Where(n => n != null).ToList();
            float size = Harmony_Patch.customRandom.NextInt(12, 25);
            Vector3 destination = nodes.Count == 0 ? mover.targetCamera.transform.position : mover.GetMovementClamped(nodes[Harmony_Patch.customRandom.NextInt(0, nodes.Count)].GetPosition());
            mover.DecoupleToMovable(); mover.CameraMoveEvent(destination, size, .2f);
        }
    }

    [Serializable]
    public sealed class Meme_9909 : MissingMemeScript
    {
        readonly Dictionary<Renderer, bool> previous = new Dictionary<Renderer, bool>();
        readonly Dictionary<Graphic, bool> previousGraphics = new Dictionary<Graphic, bool>();
        float timer;
        void Hide()
        {
            // ponytail: scan renderers once per second; switch to spawn events if profiling shows pressure.
            foreach (var creature in CreatureManager.instance.GetCreatureList())
            {
                if (creature == null || creature.Unit == null || creature.Unit.gameObject == null) continue;
                foreach (var renderer in creature.Unit.gameObject.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer == null) continue;
                    if (!previous.ContainsKey(renderer)) previous[renderer] = renderer.enabled;
                    renderer.enabled = false;
                }
            }
        }
        public override void OnGet() { base.OnGet(); Hide(); }
        public override void OnStageStart() { Hide(); }
        public override void OnFixedUpdate() { timer -= Time.deltaTime; if (timer <= 0f) { timer = 1f; Hide(); } }
        public override void OnRelease()
        {
            foreach (var pair in previous) if (pair.Key != null) pair.Key.enabled = pair.Value;
            previous.Clear();
            foreach (var pair in previousGraphics) if (pair.Key != null) pair.Key.enabled = pair.Value;
            previousGraphics.Clear();
            RestoreOrdeals();
        }

        static readonly Dictionary<Renderer, bool> previousOrdealRenderers = new Dictionary<Renderer, bool>();
        static void RestoreOrdeals()
        {
            foreach (var pair in previousOrdealRenderers) if (pair.Key != null) pair.Key.enabled = pair.Value;
            previousOrdealRenderers.Clear();
        }
        [HPHelper(typeof(OrdealCreatureModel), "OnFixedUpdate"), HPPostfix]
        public static void HideOrdealImage(OrdealCreatureModel __instance)
        {
            try
            {
                if (!MissingMemeRuntime.Has(9909) || __instance == null || __instance.Unit == null) return;
                foreach (var renderer in __instance.Unit.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer == null) continue;
                    if (!previousOrdealRenderers.ContainsKey(renderer)) previousOrdealRenderers[renderer] = renderer.enabled;
                    renderer.enabled = false;
                }
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.9909 ordeal hide " + ex); }
        }
    }

    [Serializable]
    public sealed class Meme_9910 : MissingMemeScript
    {
        static void RefreshEscapeFrame(bool hide)
        {
            try { MissingMemeRuntime.RefreshToleranceRooms(hide); }
            catch (Exception ex) { Harmony_Patch.logger.Error(ex); }
        }
        public override void OnGet() { base.OnGet(); RefreshEscapeFrame(true); }
        public override void OnStageStart() { RefreshEscapeFrame(true); }
        public override void OnRelease() { RefreshEscapeFrame(MissingMemeRuntime.Has(9910)); }
    }
}
