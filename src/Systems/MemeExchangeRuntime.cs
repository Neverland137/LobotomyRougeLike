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

    public static class MemeExchangeRuntime
    {
        static AssetBundle bundle;
        static Scene scene;
        static bool sceneLoaded;
        static GameObject root;
        static bool loading;
        static bool requested;
        static bool closing;
        static int index;
        public static bool Requested { get { return requested; } }
        public static bool ViewOpen { get { return root != null; } }
        public static void Pump(bool visible)
        {
            if (!visible) { if (root != null) Close(); return; }
            if (root == null && !loading && requested) Open();
            if (root != null) Render();
        }
        public static void RequestOpen() { if (closing || requested) return; requested = true; RogueOverlayPause.Enter("axiom"); Pump(true); }
        static Transform FindNamed(Transform node, string name)
        {
            if (node == null) return null;
            if (node.name == name) return node;
            foreach (Transform child in node) { var found = FindNamed(child, name); if (found != null) return found; }
            return null;
        }
        static GameObject PickRoot(GameObject[] roots)
        {
            foreach (var candidate in roots ?? new GameObject[0])
            {
                var named = FindNamed(candidate == null ? null : candidate.transform, "MemeExchangeScene");
                if (named != null) return named.gameObject;
            }
            foreach (var candidate in roots ?? new GameObject[0])
                if (candidate != null && (FindNamed(candidate.transform, "离开Button") != null || FindNamed(candidate.transform, "PSD_离开按钮") != null)) return candidate;
            return (roots ?? new GameObject[0]).FirstOrDefault(g => g != null);
        }
        static Transform FindMemeButton()
        {
            if (root == null) return null;
            var direct = root.transform.Find("蓝框_单个模因按钮/SingleMemeButton") ?? root.transform.Find("蓝框_单个模因按钮/MemeButton") ?? root.transform.Find("蓝框_单个模因按钮/MemeButton_01");
            if (direct != null) return direct;
            return FindNamed(root.transform, "SingleMemeButton") ?? FindNamed(root.transform, "MemeButton") ?? FindNamed(root.transform, "MemeButton_01") ?? root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("MemeButton", StringComparison.Ordinal));
        }
        static void Open()
        {
            try
            {
                string path = System.IO.Path.Combine(Harmony_Patch.path, "AssetsBundle/memeexchangescene.assetbundle");
                if (!File.Exists(path)) throw new IOException("Missing MemeExchangePreview bundle path=" + path);
                bundle = AssetBundle.LoadFromFile(path); if (bundle == null) throw new IOException("MemeExchangePreview bundle load returned null path=" + path);
                string scenePath = bundle.GetAllScenePaths().FirstOrDefault();
                if (string.IsNullOrEmpty(scenePath))
                {
                    var prefab = bundle.LoadAllAssets<GameObject>().FirstOrDefault(g => g != null && g.name.IndexOf("MemeExchange", StringComparison.OrdinalIgnoreCase) >= 0) ?? bundle.LoadAllAssets<GameObject>().FirstOrDefault();
                    if (prefab == null) throw new IOException("MemeExchangePreview scene and prefab missing");
                    root = UnityEngine.Object.Instantiate(prefab); sceneLoaded = false; index = 0; Bind(); PageTransition.BindButtons(root); PageTransition.Attach(root); PageTransition.PlayOpen(root); Render(); S1Flow.Trigger("axiom.ui.open", "prefab=" + prefab.name + " root=" + root.name); return;
                }
                sceneLoaded = true;
                loading = true; var op = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Additive);
                op.completed += _ =>
                {
                    try
                    {
                        loading = false; scene = SceneManager.GetSceneByPath(scenePath); var roots = scene.GetRootGameObjects();
                        root = PickRoot(roots);
                        if (root == null) throw new IOException("MemeExchangeScene root missing scene=" + scenePath);
                        index = 0; Bind(); PageTransition.BindButtons(root); PageTransition.Attach(root); PageTransition.PlayOpen(root); Render(); S1Flow.Trigger("axiom.ui.open", "scene=" + scenePath + " root=" + root.name);
                    }
                    catch (Exception ex) { requested = false; loading = false; if (bundle != null) { bundle.Unload(false); bundle = null; } RogueOverlayPause.Exit("axiom"); Harmony_Patch.LogError("[LobotomyRougeLike] axiom.ui.open failed " + ex); S1Flow.Trigger("axiom.ui.error", "reason=scene-open-failed"); }
                };
            }
            catch (Exception ex)
            {
                requested = false; loading = false; if (bundle != null) { bundle.Unload(false); bundle = null; } RogueOverlayPause.Exit("axiom");
                Harmony_Patch.LogError("[LobotomyRougeLike] axiom.ui.open failed " + ex); S1Flow.Trigger("axiom.ui.error", "reason=bundle-open-failed");
            }
        }
        static void Bind()
        {
            Button close = EnsureButton("离开Button") ?? EnsureButton("PSD_离开按钮"); if (close != null) { close.onClick.AddListener(Close); var label = close.GetComponentInChildren<Text>(true); if (label != null) label.text = LocalizeTextDataModel.instance.GetText("rlui_exit"); }
            Button right = EnsureButton("右箭头Button"); if (right != null) right.onClick.AddListener(() => { try { if (AxiomRuntime.Exchange(S1Flow.Run, index)) { if (AxiomRuntime.IsOpen(S1Flow.Run)) Render(); else Close(); } else S1Flow.Trigger("axiom.exchange.rejected", "index=" + index); } catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] axiom right arrow failed " + ex); S1Flow.Trigger("axiom.ui.error", "reason=exchange-button"); } });
            Button down = EnsureButton("下箭头Button"); if (down != null) down.onClick.AddListener(() => { var run = S1Flow.Run; if (run == null || run.axiom == null || run.axiom.memeIds.Count == 0) return; index = (index + 1) % run.axiom.memeIds.Count; Render(); });
            Button up = EnsureButton("上箭头Button"); if (up != null) up.onClick.AddListener(() => { var run = S1Flow.Run; if (run == null || run.axiom == null || run.axiom.memeIds.Count == 0) return; int count = run.axiom.memeIds.Count; index = (index + count - 1) % count; Render(); });
        }
        static Button EnsureButton(string path)
        {
            var node = root == null ? null : (root.transform.Find(path) ?? FindNamed(root.transform, path)); if (node == null) return null; var button = node.GetComponent<Button>() ?? node.GetComponentsInChildren<Button>(true).FirstOrDefault(); return button ?? node.gameObject.AddComponent<Button>();
        }
        static Transform FindNode(string path)
        {
            if (root == null) return null;
            var direct = root.transform.Find(path); if (direct != null) return direct;
            return FindNamed(root.transform, path.Split('/').Last());
        }
        static void ApplyCreaturePortrait(Transform portrait, CreatureModel creature)
        {
            if (portrait == null || creature == null || creature.metaInfo == null) return;
            var sprite = Add_On.GetPortrait(creature.metaInfo.portraitSrc);
            if (sprite == null) return;
            var slot = portrait.GetComponentsInChildren<MonoBehaviour>(true).FirstOrDefault(c => c != null && c.GetType().GetMethod("SetPortrait") != null);
            if (slot != null) { slot.GetType().GetMethod("SetPortrait").Invoke(slot, new object[] { sprite }); return; }
            var image = portrait.GetComponent<Image>() ?? portrait.GetComponentsInChildren<Image>(true).FirstOrDefault();
            if (image != null) { image.sprite = sprite; image.enabled = true; image.preserveAspect = true; }
        }
        static void Render()
        {
            var run = S1Flow.Run; if (root == null || run == null || run.axiom == null || run.axiom.memeIds == null || run.axiom.abnormalityIds == null || run.axiom.memeIds.Count == 0 || run.axiom.abnormalityIds.Count != run.axiom.memeIds.Count) return; index = Math.Max(0, Math.Min(index, run.axiom.memeIds.Count - 1));
            var info = MemeManager.GetMemeInfo(run.axiom.memeIds[index]);
            SetText("紫框_模因详细信息/Detail/Name", Localized(info, "name")); SetText("紫框_模因详细信息/Detail/DescScroll/Viewport/Content/DescText", Localized(info, "desc")); SetText("紫框_模因详细信息/Detail/ScrollSpecialDesc/SpecialDesc", Localized(info, "special_desc"));
            MemeVisualRuntime.Apply(FindNode("紫框_模因详细信息/Detail") ?? FindNamed(root.transform, "MemeDetail") ?? FindNamed(root.transform, "Detail"), info);
            var memeButton = FindMemeButton();
            MemeVisualRuntime.Apply(memeButton, info);
            MemeVisualRuntime.BindBuffCount(memeButton, info);
            var memeButtonText = memeButton == null ? null : FindNamed(memeButton, "Text"); if (memeButtonText != null) { var label = memeButtonText.GetComponent<Text>(); if (label != null) label.text = Localized(info, "name"); }
            var buy = FindNode("紫框_模因详细信息/Detail/BuyButton") ?? FindNamed(root.transform, "BuyButton"); if (buy != null) buy.gameObject.SetActive(false);
            var creature = CreatureManager.instance == null ? null : CreatureManager.instance.GetCreatureList().FirstOrDefault(c => c.instanceId == run.axiom.abnormalityIds[index]); var portrait = FindNode("异想体Portrait") ?? FindNamed(root.transform, "异想体Portrait"); ApplyCreaturePortrait(portrait, creature);
        }
        static string Localized(MemeInfo info, string key) { string value; return info != null && info.GetLocalizedText(key, out value) ? value : LocalizeTextDataModel.instance.GetText("rlui_none"); }
        static void SetText(string path, string text) { var node = FindNode(path); if (node != null) { var label = node.GetComponent<Text>(); if (label != null) label.text = text ?? LocalizeTextDataModel.instance.GetText("rlui_none"); } }
        static void SetSprite(string path, Sprite sprite) { var node = root.transform.Find(path); if (node != null) { var image = node.GetComponent<Image>(); if (image != null) image.sprite = sprite; } }
        public static void Close()
        {
            requested = false; if (root == null || closing) return; closing = true;
            PageTransition.Close(root, () => { var old = root; var name = sceneLoaded && scene.IsValid() ? scene.name : old == null ? "" : old.name; if (sceneLoaded && scene.IsValid()) SceneManager.UnloadSceneAsync(scene); else if (old != null) UnityEngine.Object.Destroy(old); root = null; loading = false; sceneLoaded = false; closing = false; if (bundle != null) { bundle.Unload(false); bundle = null; } RogueOverlayPause.Exit("axiom"); S1Flow.Trigger("axiom.ui.close", "scene=" + name); });
        }
    }
}


