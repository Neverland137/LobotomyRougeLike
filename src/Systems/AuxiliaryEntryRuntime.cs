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


    public static class AuxiliaryEntryRuntime
    {
        static GameObject root;
        static GameObject overlay;
        static AssetBundle foldBundle;
        static readonly List<Sprite> foldSprites = new List<Sprite>();
        static FoldButtonsView view;
        public static void ResetForDay()
        {
            if (view != null) { view.SetExpanded(true); view.MarkPlaceDirty(); }
            RebindToBulletCanvas();
            if (root != null) root.transform.SetAsLastSibling();
        }
        // Manual experiment (F8): move the bar onto a self-owned ScreenSpaceOverlay canvas.
        // Overlay canvases are composited by Unity directly and do not depend on any camera,
        // so this cleanly separates "canvas/camera problem" from "our graphic problem".
        public static void MoveToOwnOverlay()
        {
            try
            {
                if (root == null) { S1Flow.Trigger("ui.entries.overlay", "reason=no-root"); return; }
                if (overlay == null)
                {
                    overlay = new GameObject("LobotomyRougeLike.FoldOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                    var canvas = overlay.GetComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.overrideSorting = true;
                    canvas.sortingOrder = 29000;
                    var scaler = overlay.GetComponent<CanvasScaler>();
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                    scaler.matchWidthOrHeight = .5f;
                }
                string previous = root.transform.parent == null ? "none" : root.transform.parent.name;
                root.transform.SetParent(overlay.transform, false);
                var rect = root.GetComponent<RectTransform>();
                if (rect != null) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero; }
                int uiLayer = LayerMask.NameToLayer("UI");
                if (uiLayer >= 0) SetLayerRecursively(root, uiLayer);
                if (view != null) view.MarkPlaceDirty();
                S1Flow.Trigger("ui.entries.overlay", "state=on from=" + previous + " order=29000");
            }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] fold overlay move failed " + ex); }
        }
        static void RebindToBulletCanvas()
        {
            if (overlay != null) return;
            if (root == null || root.GetComponent<Canvas>() != null) return;
            var hud = FindBulletCanvas();
            if (hud == null || !hud.isActiveAndEnabled) return;
            if (root.transform.parent != hud.transform)
            {
                string previous = root.transform.parent == null ? "none" : root.transform.parent.name;
                root.transform.SetParent(hud.transform, false);
                var rect = root.GetComponent<RectTransform>();
                if (rect != null) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero; }
                int uiLayer = LayerMask.NameToLayer("UI");
                if (uiLayer >= 0) SetLayerRecursively(root, uiLayer);
                if (view != null) view.MarkPlaceDirty();
                S1Flow.Trigger("ui.entries.rebind", "from=" + previous + " to=" + hud.name + " source=day-reset");
            }
        }
        public static void Pump()
        {
            var run = S1Flow.Run;
            bool active = DayLoop.Active && SceneManager.GetActiveScene().name == "Main";
            if (!active) { if (root != null) root.SetActive(false); return; }
            if (ShopManager.ViewOpen || MemeExchangeRuntime.ViewOpen || FurnaceRuntime.ViewOpen)
            { if (root != null) root.SetActive(false); return; }
            if (root == null) Build();
            if (root != null && root.transform.parent != null && root.transform.GetSiblingIndex() != root.transform.parent.childCount - 1) root.transform.SetAsLastSibling();
            if (root != null && (root.transform.parent == null || !root.transform.parent.gameObject.activeInHierarchy)) RebindToBulletCanvas();
            view.SetEntries(ShopManager.IsOpen, AxiomRuntime.IsOpen(run) && !MemeExchangeRuntime.Requested, FurnaceRuntime.IsAvailable && !FurnaceRuntime.Requested);
            view.EnsureEntryVisible();
            view.RefreshScreenPlacement();
            root.SetActive(true);
        }
        static void Build()
        {
            if (overlay != null) { UnityEngine.Object.Destroy(overlay); overlay = null; }
            // Keep the bundle alive for the whole session: unloading it releases the sprite
            // textures, and a later Resources.UnloadUnusedAssets (scene change) then leaves the
            // Images pointing at destroyed textures - the bar stays active, raycastable and in
            // the draw list but paints nothing. That is the intermittent "invisible bar".
            if (foldBundle == null) foldBundle = AssetBundle.LoadFromFile(Path.Combine(Harmony_Patch.path, "AssetsBundle/foldbuttons.assetbundle"));
            var bundle = foldBundle;
            if (bundle == null) throw new IOException("Fold buttons bundle missing");
            S1Flow.Trigger("ui.entries.bundle", "state=kept assets=" + bundle.LoadAllAssets().Length);
            GameObject host = null;
            try
            {
                var prefab = bundle.LoadAsset<GameObject>("Assets/RoguelikeUI/Prefabs/FoldButtons.prefab");
                if (prefab == null) throw new IOException("Fold buttons prefab missing");
                // The stock bullet window is the authoritative HUD layer for these
                // entries.  Its canvas may be a zero-sized grouping canvas, so the
                // group is positioned in screen space instead of from that rect.
                var hud = FindBulletCanvas() ?? FindHudCanvas();
                if (hud != null)
                {
                    host = new GameObject("LobotomyRougeLike.FoldEntries", typeof(RectTransform));
                    host.transform.SetParent(hud.transform, false);
                    host.transform.SetAsLastSibling();
                    var hostRect = host.GetComponent<RectTransform>();
                    hostRect.anchorMin = Vector2.zero; hostRect.anchorMax = Vector2.one;
                    hostRect.offsetMin = Vector2.zero; hostRect.offsetMax = Vector2.zero;
                    var rootCanvas = hud.rootCanvas == null ? hud : hud.rootCanvas;
                    S1Flow.Trigger("ui.entries.layer", "reference=" + hud.name + " sorting=" + hud.sortingOrder + " sameCanvas=true layer=" + hud.sortingLayerID + " root=" + rootCanvas.name + " rootOrder=" + rootCanvas.sortingOrder + " renderMode=" + rootCanvas.renderMode);
                    S1Flow.Trigger("ui.entries.canvas_diag", "hudActive=" + hud.isActiveAndEnabled + " hudRoot=" + hud.isRootCanvas + " hudRect=" + (hud.transform as RectTransform).rect + " rootRect=" + (rootCanvas.transform as RectTransform).rect + " hostRect=" + hostRect.rect + " hostActive=" + host.activeInHierarchy);
                }
                else
                {
                    host = new GameObject("LobotomyRougeLike.FoldEntries", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                    var canvas = host.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.overrideSorting = true; canvas.sortingOrder = 1005;
                    S1Flow.Trigger("ui.entries.layer", "reference=fallback sorting=1005 layer=default");
                }
                var scaler = host.GetComponent<CanvasScaler>();
                if (scaler != null) { scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; scaler.matchWidthOrHeight = .5f; scaler.referencePixelsPerUnit = 100f; }
                // Keep all graphics directly under one screen-space canvas. A nested
                // zero-sized Canvas can be culled differently in the actual game.
                var template = UnityEngine.Object.Instantiate(prefab); template.name = "FoldButtons.Template";
                var child = new GameObject("FoldButtons", typeof(RectTransform)); child.transform.SetParent(host.transform, false);
                while (template.transform.childCount > 0) template.transform.GetChild(0).SetParent(child.transform, false);
                template.SetActive(false); template.transform.SetParent(host.transform, false);
                var rect = child.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f); rect.pivot = new Vector2(.5f, .5f); rect.sizeDelta = Vector2.zero; rect.anchoredPosition = Vector2.zero; rect.localScale = Vector3.one; rect.localRotation = Quaternion.identity;
                // ScreenSpaceCamera canvases only render layers in the UI camera's
                // culling mask. New GameObjects default to layer 0, which makes the
                // entry randomly disappear when the bullet UI is on its UI camera.
                int uiLayer = LayerMask.NameToLayer("UI");
                if (uiLayer < 0 && hud != null) uiLayer = hud.gameObject.layer;
                if (uiLayer >= 0) { host.layer = uiLayer; child.layer = uiLayer; SetLayerRecursively(child, uiLayer); SetLayerRecursively(template, uiLayer); }
                view = child.AddComponent<FoldButtonsView>(); view.Bind(() => ShopManager.Open("fold-entry"), MemeExchangeRuntime.RequestOpen, FurnaceRuntime.Open); view.MarkPlaceDirty();
                // Hold explicit references to the sprites as well: an asset can only be
                // released by Resources.UnloadUnusedAssets when nothing in managed code or a
                // loaded bundle still points at it.
                foldSprites.Clear();
                foreach (var image in child.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                    if (image != null && image.sprite != null && !foldSprites.Contains(image.sprite)) foldSprites.Add(image.sprite);
                root = host; S1Flow.Trigger("ui.entries.ready", "source=foldbuttons expanded=true parent=" + host.transform.parent.name + " active=" + host.activeInHierarchy + " scale=" + host.transform.lossyScale);
            }
            catch { if (host != null) UnityEngine.Object.Destroy(host); view = null; throw; }
            finally { }
        }
        static void SetLayerRecursively(GameObject node, int layer)
        {
            if (node == null || layer < 0) return;
            node.layer = layer;
            foreach (Transform child in node.transform) SetLayerRecursively(child.gameObject, layer);
        }
        static Canvas FindBulletCanvas()
        {
            try
            {
                // Script assemblies are resolved by BaseMod at runtime; use the
                // type name instead of a hard compile-time reference.
                var type = Type.GetType("GlobalBullet.GlobalBulletWindow, Assembly-CSharp");
                var property = type == null ? null : type.GetProperty("CurrentWindow", BindingFlags.Public | BindingFlags.Static);
                var window = property == null ? null : property.GetValue(null, null) as Component;
                if (window == null) return null;
                // The graphic's canvas is the one that actually renders the stock
                // bullet icons/numbers, which can be a nested canvas.
                var graphic = window.GetComponentsInChildren<Graphic>(true).FirstOrDefault(g => g != null && g.isActiveAndEnabled);
                var canvas = graphic == null ? null : graphic.canvas;
                if (canvas == null) canvas = window.GetComponent<Canvas>();
                if (canvas == null) canvas = window.GetComponentInParent<Canvas>();
                if (canvas == null) canvas = window.GetComponentInChildren<Canvas>(true);
                if (canvas != null && !canvas.isRootCanvas && (canvas.transform as RectTransform).rect.width <= 1f && canvas.rootCanvas != null)
                    canvas = canvas.rootCanvas;
                return canvas != null && canvas.isActiveAndEnabled ? canvas : null;
            }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] bullet canvas lookup failed " + ex); return null; }
        }
        static Canvas FindHudCanvas()
        {
            // Prefer the actual canvas attached to the stock energy, rabbit or
            // bullet UI.  Their parent root canvas may have a different order.
            foreach (var candidate in Resources.FindObjectsOfTypeAll<Canvas>())
                if (candidate != null && candidate.isActiveAndEnabled)
                {
                    string name = candidate.name == null ? "" : candidate.name.ToLowerInvariant();
                    if (name.Contains("energy") || name.Contains("rabbit") || name.Contains("bullet") || name.Contains("子弹") || name.Contains("兔")) return candidate;
                }
            foreach (var rootCanvas in Resources.FindObjectsOfTypeAll<Canvas>())
            {
                if (rootCanvas == null || !rootCanvas.isRootCanvas || !rootCanvas.isActiveAndEnabled) continue;
                foreach (var child in rootCanvas.GetComponentsInChildren<Transform>(true))
                {
                    string name = child == null || child.name == null ? "" : child.name.ToLowerInvariant();
                    if (!(name.Contains("energy") || name.Contains("rabbit") || name.Contains("bullet") || name.Contains("子弹") || name.Contains("兔"))) continue;
                    var nested = child.GetComponent<Canvas>();
                    if (nested != null && nested.isActiveAndEnabled) return nested;
                    nested = child.GetComponentInParent<Canvas>();
                    if (nested != null && nested.isActiveAndEnabled) return nested;
                }
            }
            foreach (var candidate in Resources.FindObjectsOfTypeAll<Canvas>())
                if (candidate != null && candidate.isRootCanvas && candidate.isActiveAndEnabled && candidate.sortingLayerID != 0) return candidate;
            return null;
        }
    }
}


