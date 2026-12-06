using System;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace NewGameMode
{
    public sealed class FoldButtonsView : MonoBehaviour
    {
        GameObject buttons, unfold, fold, shop, exchange, furnace;
        RectTransform self;
        int diagnosticFrames;
        bool diagnosticLogged;
        bool placeDirty = true;
        int placedWidth = -1, placedHeight = -1;

        Button RequireButton(string path)
        {
            var node = transform.Find(path);
            var button = node == null ? null : node.GetComponent<Button>();
            if (button == null) throw new IOException("Fold buttons missing " + path);
            return button;
        }

        public void Bind(Action openShop, Action openExchange, Action openFurnace)
        {
            self = transform as RectTransform;
            var list = transform.Find("Buttons");
            if (list == null) throw new IOException("Fold buttons missing Buttons");
            buttons = list.gameObject;
            var unfoldButton = RequireButton("UnfoldButton"); unfold = unfoldButton.gameObject;
            var foldButton = RequireButton("FoldButton"); fold = foldButton.gameObject;
            var shopButton = RequireButton("Buttons/ShopEntry"); shop = shopButton.gameObject;
            var exchangeButton = RequireButton("Buttons/ExchanceEntry"); exchange = exchangeButton.gameObject;
            var furnaceButton = RequireButton("Buttons/FurnanceEntry"); furnace = furnaceButton.gameObject;
            unfoldButton.onClick.RemoveAllListeners(); unfoldButton.onClick.AddListener(() => Guard(() => SetExpanded(true)));
            foldButton.onClick.RemoveAllListeners(); foldButton.onClick.AddListener(() => Guard(() => SetExpanded(false)));
            shopButton.onClick.RemoveAllListeners(); shopButton.onClick.AddListener(() => Guard(openShop));
            exchangeButton.onClick.RemoveAllListeners(); exchangeButton.onClick.AddListener(() => Guard(openExchange));
            furnaceButton.onClick.RemoveAllListeners(); furnaceButton.onClick.AddListener(() => Guard(openFurnace));
            PageTransition.BindButtons(gameObject);
            var feedback = furnaceButton.GetComponent<StartUIButtonFeedback>(); if (feedback != null) feedback.hoverScale = false;
            SetExpanded(true);
        }

        static void Guard(Action action) { try { if (action != null) action(); } catch (Exception ex) { S1Flow.Fail(ex); } }
        public void SetExpanded(bool value)
        {
            buttons.SetActive(value); fold.SetActive(value); unfold.SetActive(!value);
            placeDirty = true;
            S1Flow.Trigger("ui.entries.fold", "expanded=" + value);
        }
        public void SetEntries(bool canShop, bool canExchange, bool canFurnace)
        {
            if (shop.activeSelf != canShop) { shop.SetActive(canShop); placeDirty = true; }
            if (exchange.activeSelf != canExchange) { exchange.SetActive(canExchange); placeDirty = true; }
            if (furnace.activeSelf != canFurnace) { furnace.SetActive(canFurnace); placeDirty = true; }
        }
        public void EnsureEntryVisible()
        {
            if (!fold.activeSelf && !unfold.activeSelf) SetExpanded(true);
        }
        public void MarkPlaceDirty() { placeDirty = true; }
        Sprite[] savedSprites;
        bool whiteTest;
        public void ToggleWhiteTest()
        {
            try
            {
                var targets = new Image[] { fold == null ? null : fold.GetComponent<Image>(), unfold == null ? null : unfold.GetComponent<Image>(), furnace == null ? null : furnace.GetComponent<Image>(), shop == null ? null : shop.GetComponent<Image>(), exchange == null ? null : exchange.GetComponent<Image>() };
                if (!whiteTest)
                {
                    savedSprites = new Sprite[targets.Length];
                    for (int i = 0; i < targets.Length; i++) { if (targets[i] == null) continue; savedSprites[i] = targets[i].sprite; targets[i].sprite = null; }
                    whiteTest = true;
                }
                else
                {
                    for (int i = 0; i < targets.Length; i++) { if (targets[i] == null || savedSprites == null || i >= savedSprites.Length) continue; targets[i].sprite = savedSprites[i]; }
                    whiteTest = false;
                }
                S1Flow.Trigger("ui.entries.whitetest", "on=" + whiteTest + " images=" + targets.Length);
            }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] white test failed " + ex); }
        }
        public void RefreshScreenPlacement()
        {
            if (Screen.width != placedWidth || Screen.height != placedHeight) placeDirty = true;
        }
        void LateUpdate()
        {
            if (placeDirty || Screen.width != placedWidth || Screen.height != placedHeight)
            {
                placeDirty = false;
                PlaceAtRight();
            }
            // Manual experiments: F8 re-parents to a self-owned Overlay canvas, F9 swaps every
            // bar sprite for the built-in white sprite (no sprites at all) to tell "sprite
            // problem" apart from "graphic never renders".
            if (Input.GetKeyDown(KeyCode.F8)) AuxiliaryEntryRuntime.MoveToOwnOverlay();
            if (Input.GetKeyDown(KeyCode.F9)) ToggleWhiteTest();
            if (diagnosticLogged || ++diagnosticFrames < 3) return;
            try
            {
                var image = fold.GetComponent<Image>();
                var corners = new Vector3[4]; image.rectTransform.GetWorldCorners(corners);
                var f = furnace.GetComponent<Image>();
                var rect = image.rectTransform; var parentRect = rect.parent as RectTransform; var raycaster = image.canvas == null ? null : image.canvas.GetComponent<GraphicRaycaster>();
                var root = image.canvas == null ? null : image.canvas.rootCanvas;
                S1Flow.Trigger("ui.entries.render_state", "canvas=" + (image.canvas == null ? "missing" : image.canvas.name) + " root=" + (root == null ? "missing" : root.name) + " renderMode=" + (root == null ? "missing" : root.renderMode.ToString()) + " rootRect=" + (root == null ? "missing" : (root.transform as RectTransform).rect.ToString()) + " planeDistance=" + (root == null ? -1f : root.planeDistance) + " camera=" + (root == null || CanvasCamera(root) == null ? "none" : CanvasCamera(root).name) + " sortingLayer=" + (root == null ? "missing" : root.sortingLayerName) + " canvasEnabled=" + (image.canvas != null && image.canvas.isActiveAndEnabled) + " sorting=" + (image.canvas == null ? -1 : image.canvas.sortingOrder) + " rootSorting=" + (root == null ? -1 : root.sortingOrder) + " depth=" + image.depth + " culled=" + image.canvasRenderer.cull + " alpha=" + image.canvasRenderer.GetAlpha() + " sprite=" + (image.sprite == null ? "missing" : image.sprite.name) + " foldActive=" + fold.activeInHierarchy + " furnaceActive=" + furnace.activeInHierarchy + " furnaceDepth=" + (f == null ? -1 : f.depth) + " raycaster=" + (raycaster != null && raycaster.enabled) + " rayTarget=" + image.raycastTarget + " rect=" + rect.rect + " parentRect=" + (parentRect == null ? "missing" : parentRect.rect.ToString()) + " world=" + corners[2] + " screenX=" + (root == null ? -1f : WorldToScreenX(root, corners[2])) + " bounds=" + corners[0] + ":" + corners[2] + " screen=" + Screen.width + "x" + Screen.height + " scaleFactor=" + (root == null ? -1f : root.scaleFactor) + " sibling=" + transform.GetSiblingIndex() + "/" + (transform.parent == null ? -1 : transform.parent.childCount) + " parent=" + (transform.parent == null ? "missing" : transform.parent.name) + " hostActive=" + gameObject.activeInHierarchy + " layer=" + image.gameObject.layer + " canvasLayer=" + (root == null ? -1 : root.gameObject.layer) + " screenY=" + (root == null ? -1f : WorldToScreenY(root, corners[2])));
                diagnosticLogged = true;
            }
            catch (Exception ex) { diagnosticLogged = true; Harmony_Patch.LogWarning("[LobotomyRougeLike] fold diagnostics failed " + ex); }
        }
        static Camera CanvasCamera(Canvas root)
        {
            if (root == null || root.renderMode == RenderMode.ScreenSpaceOverlay) return null;
            return root.worldCamera != null ? root.worldCamera : Camera.main;
        }
        static bool TryScreenToWorld(Canvas root, Vector2 screen, out Vector3 world)
        {
            world = Vector3.zero;
            if (root == null) return false;
            if (root.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                // Overlay canvases use screen pixels as world coordinates.
                world = new Vector3(screen.x, screen.y, 0f);
                return true;
            }
            var camera = CanvasCamera(root);
            if (camera == null) return false;
            // Do not use the Canvas RectTransform: some real HUD canvases have a
            // zero-sized RectTransform, which makes ScreenPointToWorldPoint fail.
            var plane = new Plane(root.transform.forward, root.transform.position);
            var ray = camera.ScreenPointToRay(screen);
            float distance;
            if (!plane.Raycast(ray, out distance)) return false;
            world = ray.GetPoint(distance);
            return true;
        }
        static float WorldToScreenX(Canvas root, Vector3 world)
        {
            if (root == null) return float.MinValue;
            if (root.renderMode == RenderMode.ScreenSpaceOverlay) return world.x;
            var camera = CanvasCamera(root);
            return camera == null ? float.MinValue : camera.WorldToScreenPoint(world).x;
        }
        static float WorldToScreenY(Canvas root, Vector3 world)
        {
            if (root == null) return float.MinValue;
            if (root.renderMode == RenderMode.ScreenSpaceOverlay) return world.y;
            var camera = CanvasCamera(root);
            return camera == null ? float.MinValue : camera.WorldToScreenPoint(world).y;
        }
        void PlaceAtRight()
        {
            try
            {
                if (self == null) self = transform as RectTransform;
                var canvas = GetComponentInParent<Canvas>();
                if (self == null || canvas == null) return;
                var root = canvas.rootCanvas;
                if (root == null) return;
                if (transform.parent != null) transform.parent.SetAsLastSibling();
                float margin = 8f;
                Vector3 world;
                if (!TryScreenToWorld(root, new Vector2(Screen.width - margin, Screen.height * .5f), out world)) return;
                self.position = world;
                LayoutRebuilder.ForceRebuildLayoutImmediate(self);
                Canvas.ForceUpdateCanvases();
                float maxScreenX = float.MinValue;
                foreach (var graphic in GetComponentsInChildren<Graphic>(true))
                {
                    if (graphic == null || !graphic.isActiveAndEnabled) continue;
                    var corners = new Vector3[4];
                    graphic.rectTransform.GetWorldCorners(corners);
                    for (int i = 0; i < corners.Length; i++)
                    {
                        float screenX = WorldToScreenX(root, corners[i]);
                        if (screenX > maxScreenX) maxScreenX = screenX;
                    }
                }
                if (maxScreenX == float.MinValue) return;
                float delta = maxScreenX - (Screen.width - margin);
                if (Mathf.Abs(delta) > .5f)
                {
                    Vector3 current, desired;
                    if (TryScreenToWorld(root, new Vector2(maxScreenX, Screen.height * .5f), out current) &&
                        TryScreenToWorld(root, new Vector2(Screen.width - margin, Screen.height * .5f), out desired))
                        self.position += desired - current;
                }
                placedWidth = Screen.width;
                placedHeight = Screen.height;
            }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] fold placement failed " + ex); }
        }
    }
}
