using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace NewGameMode
{
    public sealed class AnnouncementPanel : MonoBehaviour
    {
        public const string NexusUrl = "https://www.nexusmods.com/lobotomycorporation/mods/1565";
        void CopyNexusLink()
        {
            try { GUIUtility.systemCopyBuffer = NexusUrl; Log("update.nexus.copy url=" + NexusUrl); }
            catch (Exception ex) { Log("update.nexus.copy_failed=" + ex.GetType().Name); }
        }
        static AnnouncementPanel current;
        GameObject announcementRoot;
        GameObject updateRoot;
        Text headerText;
        Text bodyText;
        Text statusText;
        Text updatePrompt;
        Text updateProgress;
        Text updateFailure;
        Transform listContent;
        ScrollRect bodyScroll;
        ScrollRect listScroll;
        VerticalLayoutGroup bodyLayout;
        ContentSizeFitter bodyFitter;
        Font fallbackFont;
        static readonly Color32 announcementAccent = new Color32(255, 209, 64, 255);
        readonly List<GameObject> links = new List<GameObject>();
        readonly List<AssetBundle> loadedBundles = new List<AssetBundle>();

        public event Action UpdateClicked;
        public event Action DeferClicked;
        public event Action CloseClicked;
        public event Action<string> AnnouncementSelected;

        void LateUpdate()
        {
            if (announcementRoot == null || !announcementRoot.activeSelf) return;
            Transform pageRoot = announcementRoot.transform.Find("AnnouncementPage");
            if (pageRoot != null && !pageRoot.gameObject.activeSelf)
            {
                pageRoot.gameObject.SetActive(true);
                Log("announcement_page_root_reactivated=true");
            }
        }

        public static AnnouncementPanel Ensure()
        {
            if (current != null) return current;
            GameObject host = new GameObject("LobotomyRougeLike.AnnouncementCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            UnityEngine.Object.DontDestroyOnLoad(host);
            Canvas canvas = host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32001;
            current = host.AddComponent<AnnouncementPanel>();
            current.LoadBundlesOrFallback();
            return current;
        }

        void LoadBundlesOrFallback()
        {
            fallbackFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            try
            {
                announcementRoot = LoadPrefab("AssetsBundle/announcementpage.assetbundle", "Assets/RoguelikeUI/Prefabs/AnnouncementPage.prefab");
                announcementRoot.name = "AnnouncementPage.AB";
                BindAnnouncement(); PageTransition.BindButtons(announcementRoot, false); PageTransition.Attach(announcementRoot);
                updateRoot = LoadPrefab("AssetsBundle/updatepage.assetbundle", "Assets/RoguelikeUI/Prefabs/UpdatePage.prefab");
                updateRoot.name = "UpdatePage.AB";
                BindUpdate(); PageTransition.BindButtons(updateRoot); PageTransition.Attach(updateRoot);
                Log("assets_loaded source=AnnouncementUI+UpdateUI");
            }
            catch (Exception ex)
            {
                Log("assets_failed=" + ex.GetType().Name + " fallback=true");
                if (announcementRoot != null) Destroy(announcementRoot);
                if (updateRoot != null) Destroy(updateRoot);
                BuildFallback(); PageTransition.BindButtons(announcementRoot, false); PageTransition.Attach(announcementRoot); PageTransition.BindButtons(updateRoot); PageTransition.Attach(updateRoot);
            }
            Hide();
        }

        GameObject LoadPrefab(string bundleName, string assetName)
        {
            string path = Path.Combine(Harmony_Patch.path, bundleName);
            AssetBundle bundle = null;
            try
            {
                bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null) throw new IOException("AssetBundle missing " + bundleName);
                GameObject prefab = bundle.LoadAsset<GameObject>(assetName);
                if (prefab == null) throw new IOException("Prefab missing " + assetName);
                GameObject root = Instantiate(prefab);
                root.transform.SetParent(transform, false);
                DisablePreviewController(root);
                NormalizeRoot(root);
                root.SetActive(false);
                loadedBundles.Add(bundle);
                bundle = null;
                return root;
            }
            finally { if (bundle != null) bundle.Unload(false); }
        }

        void DisablePreviewController(GameObject root)
        {
            foreach (MonoBehaviour component in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (component != null && component.GetType().Name == "AnnouncementPreviewController")
                {
                    component.enabled = false;
                    Log("preview_controller_disabled root=" + root.name);
                }
        }

        void BindAnnouncement()
        {
            EnsureCanvas(announcementRoot);
            Canvas pageCanvas = announcementRoot.GetComponent<Canvas>();
            if (pageCanvas != null) { pageCanvas.overrideSorting = true; pageCanvas.sortingOrder = 32001; }
            headerText = Find<Text>(announcementRoot, "HeaderText");
            if (headerText != null) headerText.color = announcementAccent;
            bodyText = Find<Text>(announcementRoot, "ContentScroll/Viewport/Content/BodyText");
            bodyScroll = Find<ScrollRect>(announcementRoot, "ContentScroll");
            if (bodyScroll != null && bodyScroll.viewport != null)
            {
                Image maskImage = bodyScroll.viewport.GetComponent<Image>();
                Mask mask = bodyScroll.viewport.GetComponent<Mask>();
                if (maskImage != null && mask != null)
                {
                    // A fully transparent stencil image clips all text on the game's UI shader.
                    maskImage.color = Color.white;
                    mask.showMaskGraphic = false;
                    maskImage.canvasRenderer.SetAlpha(1f);
                    maskImage.SetAllDirty();
                }
            }
            listContent = FindTransform(announcementRoot, "AnnouncementList/Content");
            EnableListScroll();
            statusText = Find<Text>(announcementRoot, "RuntimeStatus");
            if (statusText == null) statusText = AddText(announcementRoot.transform, "RuntimeStatus", 14, new Vector2(30, -590), new Vector2(840, 28));
            Transform pageRoot = announcementRoot.transform.Find("AnnouncementPage");
            if (pageRoot != null) { pageRoot.gameObject.SetActive(true); Log("announcement_page_root active=true path=" + pageRoot.name); }
            Image background = Find<Image>(announcementRoot, "Background");
            if (background != null) PrepareVisual(background, false);
            Image closeIcon = Find<Image>(announcementRoot, "CloseIcon");
            if (closeIcon != null) PrepareVisual(closeIcon, true);
            Button close = Find<Button>(announcementRoot, "CloseButton");
            if (close != null) { close.onClick = new Button.ButtonClickedEvent(); close.onClick.AddListener(Hide); }
            LogImageDiagnostics("background", background);
            LogImageDiagnostics("closeIcon", closeIcon);
            LogImageDiagnostics("closeButtonGraphic", close == null ? null : close.targetGraphic as Image);
            Log("announcement_bind header=" + (headerText != null) + " body=" + (bodyText != null) + " list=" + (listContent != null) + " close=" + (close != null) + " background=" + (background != null && background.sprite != null) + " closeIcon=" + (closeIcon != null && closeIcon.sprite != null));
        }

        void PrepareVisual(Image image, bool last)
        {
            RectTransform rect = image.rectTransform;
            image.enabled = true;
            image.type = Image.Type.Simple;
            image.preserveAspect = false;
            image.color = Color.white;
            if (last) image.transform.SetAsLastSibling(); else image.transform.SetAsFirstSibling();
            image.SetAllDirty();
            LogImageDiagnostics(last ? "closeIcon_prepared" : "background_prepared", image);
        }

        void LogImageDiagnostics(string label, Image image)
        {
            try
            {
                if (image == null) { Log("image_diag label=" + label + " null=true"); return; }
                RectTransform rect = image.rectTransform;
                Canvas canvas = image.GetComponentInParent<Canvas>();
                CanvasRenderer renderer = image.canvasRenderer;
                Sprite sprite = image.sprite;
                string texture = sprite == null || sprite.texture == null ? "null" : sprite.texture.width + "x" + sprite.texture.height;
                Log("image_diag label=" + label + " name=" + image.gameObject.name + " activeSelf=" + image.gameObject.activeSelf + " active=" + image.isActiveAndEnabled + " enabled=" + image.enabled + " sprite=" + (sprite == null ? "null" : sprite.name) + " texture=" + texture + " alpha=" + image.color.a + " cull=" + (renderer == null ? "null" : renderer.cull.ToString()) + " canvasAlpha=" + (renderer == null ? "null" : renderer.GetAlpha().ToString("0.###")) + " materials=" + (renderer == null ? "null" : renderer.materialCount.ToString()) + " canvas=" + (canvas == null ? "null" : canvas.name + ":" + canvas.renderMode + ":" + canvas.sortingOrder + ":" + canvas.overrideSorting) + " rect=" + (rect == null ? "null" : "pos=" + rect.position + " size=" + rect.rect.size + " scale=" + rect.lossyScale + " parent=" + rect.parent.name));
            }
            catch (Exception ex) { Log("image_diag_failed label=" + label + " error=" + ex.GetType().Name); }
        }

        void RefreshAnnouncementVisuals()
        {
            if (announcementRoot == null) return;
            Image[] images = announcementRoot.GetComponentsInChildren<Image>(true);
            for (int i = 0; i < images.Length; i++)
            {
                Image image = images[i];
                if (image == null || (image.gameObject.name != "Background" && image.gameObject.name != "CloseIcon")) continue;
                image.enabled = false;
                image.enabled = true;
                image.canvasRenderer.SetAlpha(1f);
                image.SetAllDirty();
                LogImageDiagnostics("refresh_" + image.gameObject.name, image);
            }
        }

        void LogPageDiagnostics(string label, GameObject root)
        {
            try
            {
                if (root == null) { Log("page_diag label=" + label + " root=null"); return; }
                RectTransform rect = root.GetComponent<RectTransform>();
                Canvas[] canvases = root.GetComponentsInChildren<Canvas>(true);
                string canvasInfo = "";
                for (int i = 0; i < canvases.Length; i++)
                    canvasInfo += (i == 0 ? "" : ";") + canvases[i].name + ":" + canvases[i].renderMode + ":" + canvases[i].sortingOrder + ":" + canvases[i].overrideSorting + ":" + canvases[i].isActiveAndEnabled;
                Log("page_diag label=" + label + " root=" + root.name + " activeSelf=" + root.activeSelf + " active=" + root.activeInHierarchy + " rect=" + (rect == null ? "null" : "pos=" + rect.position + " size=" + rect.rect.size + " scale=" + rect.lossyScale) + " canvases=" + canvasInfo);
                if (root == announcementRoot)
                {
                    LogPageLayers(root);
                    LogImageDiagnostics(label + "_background", Find<Image>(root, "Background"));
                    LogImageDiagnostics(label + "_closeIcon", Find<Image>(root, "CloseIcon"));
                }
            }
            catch (Exception ex) { Log("page_diag_failed label=" + label + " error=" + ex.GetType().Name); }
        }

        void LogPageLayers(GameObject root)
        {
            Transform page = root.transform.Find("AnnouncementPage");
            if (page == null) return;
            foreach (Transform child in page)
            {
                Image image = child.GetComponent<Image>();
                if (image == null) continue;
                Sprite sprite = image.sprite;
                string native = "null";
                try { native = sprite == null || sprite.texture == null ? "null" : sprite.texture.GetNativeTexturePtr().ToString(); } catch { native = "error"; }
                Log("page_layer index=" + child.GetSiblingIndex() + " name=" + child.name + " active=" + child.gameObject.activeInHierarchy + " enabled=" + image.enabled + " colorAlpha=" + image.color.a + " sprite=" + (sprite == null ? "null" : sprite.name) + " spriteId=" + (sprite == null ? "null" : sprite.GetInstanceID().ToString()) + " textureId=" + (sprite == null || sprite.texture == null ? "null" : sprite.texture.GetInstanceID().ToString()) + " native=" + native + " rect=" + child.localPosition + ":" + (child as RectTransform).rect.size);
            }
        }

        void NormalizeRoot(GameObject root)
        {
            RectTransform rect = root == null ? null : root.GetComponent<RectTransform>();
            if (rect == null) return;
            rect.localScale = Vector3.one;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
        }

        void BindUpdate()
        {
            EnsureCanvas(updateRoot);
            var content = new GameObject("UpdatePopupContent", typeof(RectTransform));
            var rect = content.GetComponent<RectTransform>();
            rect.SetParent(updateRoot.transform, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = Vector2.zero; rect.sizeDelta = Vector2.zero;
            while (updateRoot.transform.childCount > 1) updateRoot.transform.GetChild(0).SetParent(rect, false);
            rect.localScale = new Vector3(2f, 2f, 1f);
            updatePrompt = Find<Text>(updateRoot, "StatusPanel/PromptText");
            updateProgress = Find<Text>(updateRoot, "StatusPanel/ProgressText");
            updateFailure = Find<Text>(updateRoot, "StatusPanel/FailureText");
            Button confirm = Find<Button>(updateRoot, "Actions/ConfirmButton");
            Button skip = Find<Button>(updateRoot, "Actions/SkipButton");
            if (confirm != null) { var label = confirm.GetComponentInChildren<Text>(true); if (label != null) label.text = LocalizeTextDataModel.instance.GetText("rlui_update_confirm"); }
            if (skip != null) { var label = skip.GetComponentInChildren<Text>(true); if (label != null) label.text = LocalizeTextDataModel.instance.GetText("rlui_update_skip"); }
            if (confirm != null) { confirm.onClick = new Button.ButtonClickedEvent(); confirm.onClick.AddListener(() => { if (UpdateClicked != null) UpdateClicked(); }); }
            if (skip != null) { skip.onClick = new Button.ButtonClickedEvent(); skip.onClick.AddListener(() => { CopyNexusLink(); if (DeferClicked != null) DeferClicked(); }); }
            if (updateFailure != null) updateFailure.gameObject.SetActive(false);
            if (updateProgress != null) updateProgress.gameObject.SetActive(false);
            Log("update_bind prompt=" + (updatePrompt != null) + " progress=" + (updateProgress != null) + " failure=" + (updateFailure != null) + " confirm=" + (confirm != null) + " skip=" + (skip != null));
        }

        void BuildFallback()
        {
            announcementRoot = new GameObject("AnnouncementPage.Fallback", typeof(RectTransform), typeof(Image));
            announcementRoot.transform.SetParent(transform, false);
            RectTransform rect = announcementRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(900, 600);
            announcementRoot.GetComponent<Image>().color = new Color(.025f, .04f, .06f, .98f);
            headerText = AddText(announcementRoot.transform, "HeaderText", 32, new Vector2(30, -24), new Vector2(840, 50));
            headerText.color = announcementAccent;
            GameObject scroll = new GameObject("ContentScroll", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
            scroll.transform.SetParent(announcementRoot.transform, false);
            RectTransform viewport = scroll.GetComponent<RectTransform>();
            viewport.anchorMin = viewport.anchorMax = new Vector2(0, 1); viewport.pivot = new Vector2(0, 1);
            viewport.anchoredPosition = new Vector2(30, -100); viewport.sizeDelta = new Vector2(840, 350);
            scroll.GetComponent<Mask>().showMaskGraphic = false;
            GameObject content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(scroll.transform, false);
            RectTransform contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0, 1); contentRect.anchorMax = new Vector2(1, 1); contentRect.pivot = new Vector2(.5f, 1);
            contentRect.anchoredPosition = Vector2.zero; contentRect.sizeDelta = Vector2.zero;
            bodyScroll = scroll.GetComponent<ScrollRect>(); bodyScroll.content = contentRect; bodyScroll.viewport = viewport;
            bodyScroll.horizontal = false; bodyScroll.vertical = true;
            bodyText = AddText(content.transform, "BodyText", 20, Vector2.zero, new Vector2(840, 350));
            statusText = AddText(announcementRoot.transform, "Status", 14, new Vector2(30, -470), new Vector2(840, 30));
            Button close = AddButton(announcementRoot.transform, "CloseButton", LocalizeTextDataModel.instance.GetText("rlui_close"), new Vector2(30, -520));
            close.onClick.AddListener(Hide);
            updateRoot = new GameObject("UpdatePage.Fallback", typeof(RectTransform), typeof(Image));
            updateRoot.transform.SetParent(transform, false);
            updateRoot.transform.localScale = new Vector3(2f, 2f, 1f);
            updateRoot.SetActive(false);
            updatePrompt = AddText(updateRoot.transform, "PromptText", 20, new Vector2(20, -20), new Vector2(240, 80));
            updateProgress = AddText(updateRoot.transform, "ProgressText", 16, new Vector2(20, -80), new Vector2(240, 30));
            updateFailure = AddText(updateRoot.transform, "FailureText", 16, new Vector2(20, -120), new Vector2(240, 50));
            updateFailure.gameObject.SetActive(false);
            Button confirm = AddButton(updateRoot.transform, "ConfirmButton", LocalizeTextDataModel.instance.GetText("rlui_update_confirm"), new Vector2(20, -220));
            confirm.onClick.AddListener(() => { if (UpdateClicked != null) UpdateClicked(); });
            Button skip = AddButton(updateRoot.transform, "SkipButton", LocalizeTextDataModel.instance.GetText("rlui_update_skip"), new Vector2(120, -220));
            skip.onClick.AddListener(() => { CopyNexusLink(); if (DeferClicked != null) DeferClicked(); });
        }

        public void ShowMessage(string title, string subtitle, string body, bool canUpdate, bool canDefer, string status)
        {
            if (updateRoot != null && updateRoot.activeSelf) { var previous = updateRoot; PageTransition.Close(previous, () => { if (previous != null) previous.SetActive(false); }); }
            if (announcementRoot != null) { announcementRoot.SetActive(true); var effect = announcementRoot.GetComponent<PageTransition>(); if (effect != null) effect.Reopen(); }
            Canvas.ForceUpdateCanvases();
            RefreshAnnouncementVisuals();
            LogPageDiagnostics("show_announcement", announcementRoot);
            if (headerText != null) headerText.text = string.IsNullOrEmpty(subtitle) ? (title ?? LocalizeTextDataModel.instance.GetText("rlui_announcement")) : (title ?? LocalizeTextDataModel.instance.GetText("rlui_announcement")) + "\n" + subtitle;
            if (bodyText != null) bodyText.text = body ?? "";
            if (statusText != null) statusText.text = status ?? "";
            if (listContent != null)
                for (int i = 0; i < listContent.childCount; i++) listContent.GetChild(i).gameObject.SetActive(false);
            ClearLinks();
        }

        public void ShowUpdatePrompt(string title, string subtitle, string body, bool mandatory)
        {
            if (announcementRoot != null && announcementRoot.activeSelf) { var previous = announcementRoot; PageTransition.Close(previous, () => { if (previous != null) previous.SetActive(false); }); }
            if (updateRoot != null) { updateRoot.SetActive(true); var effect = updateRoot.GetComponent<PageTransition>(); if (effect != null) effect.Reopen(); }
            Canvas.ForceUpdateCanvases();
            LogPageDiagnostics("show_update", updateRoot);
            string hint = LocalizeTextDataModel.instance.GetText("rlui_update_nexus_hint");
            if (updatePrompt != null) updatePrompt.text = (title ?? LocalizeTextDataModel.instance.GetText("rlui_update_generic")) + "\n" + (subtitle ?? "") + "\n" + (body ?? "") + (string.IsNullOrEmpty(hint) ? "" : "\n\n" + hint);
            if (updateProgress != null) updateProgress.gameObject.SetActive(false);
            if (updateFailure != null) updateFailure.gameObject.SetActive(false);
            Button confirm = Find<Button>(updateRoot, "Actions/ConfirmButton");
            Button skip = Find<Button>(updateRoot, "Actions/SkipButton");
            if (confirm != null) { var label = confirm.GetComponentInChildren<Text>(true); if (label != null) label.text = LocalizeTextDataModel.instance.GetText("rlui_update_confirm"); }
            if (skip != null) { var label = skip.GetComponentInChildren<Text>(true); if (label != null) label.text = LocalizeTextDataModel.instance.GetText("rlui_update_skip"); }
            if (confirm != null) confirm.interactable = true;
            if (skip != null) skip.interactable = !mandatory;
        }

        public void SetProgress(string text)
        {
            if (updateRoot != null) updateRoot.SetActive(true);
            if (updateProgress != null)
            {
                updateProgress.gameObject.SetActive(true);
                updateProgress.text = string.Format(LocalizeTextDataModel.instance.GetText("rlui_update_progress"), text ?? "");
            }
        }

        public void ShowError(string message)
        {
            if (updateRoot != null && updateRoot.activeSelf && updateFailure != null)
            {
                updateFailure.gameObject.SetActive(true);
                updateFailure.text = message ?? LocalizeTextDataModel.instance.GetText("rlui_update_failed");
                return;
            }
            ShowMessage(LocalizeTextDataModel.instance.GetText("rlui_announcement"), LocalizeTextDataModel.instance.GetText("rlui_ann_offline_title"), message ?? LocalizeTextDataModel.instance.GetText("rlui_ann_offline_body"), false, false, LocalizeTextDataModel.instance.GetText("rlui_ann_offline_state"));
        }

        public void SetBody(AnnouncementBodyRun[] runs)
        {
            ClearLinks();
            if (runs == null || bodyText == null) return;
            if (bodyScroll == null || bodyScroll.content == null)
            {
                bodyText.text = string.Join("\n", Array.ConvertAll(runs, run => run == null ? "" : (run.text ?? "") + (run.linkText ?? "")));
                Log("body_layout_unavailable=true");
                return;
            }

            Transform parent = bodyScroll.content;
            bodyLayout = parent.GetComponent<VerticalLayoutGroup>();
            if (bodyLayout == null) bodyLayout = parent.gameObject.AddComponent<VerticalLayoutGroup>();
            bodyLayout.enabled = true;
            bodyLayout.childAlignment = TextAnchor.UpperLeft;
            bodyLayout.childControlWidth = true; bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandWidth = true; bodyLayout.childForceExpandHeight = false;
            bodyLayout.spacing = 8;
            bodyLayout.padding = new RectOffset(12, 12, 0, 8);
            bodyFitter = parent.GetComponent<ContentSizeFitter>();
            if (bodyFitter == null) bodyFitter = parent.gameObject.AddComponent<ContentSizeFitter>();
            bodyFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            bodyFitter.enabled = true;
            bodyText.gameObject.SetActive(false);
            for (int i = 0; i < runs.Length; i++)
            {
                AnnouncementBodyRun run = runs[i];
                if (run == null) continue;
                GameObject row = Instantiate(bodyText.gameObject);
                row.name = "AnnouncementContent_" + i;
                row.transform.SetParent(parent, false);
                Text text = row.GetComponent<Text>();
                text.fontSize = string.Equals(run.kind, "subtitle", StringComparison.OrdinalIgnoreCase) ? 26 : 20;
                bool isSubtitle = string.Equals(run.kind, "subtitle", StringComparison.OrdinalIgnoreCase);
                text.fontStyle = isSubtitle ? FontStyle.Bold : FontStyle.Normal;
                if (isSubtitle) text.color = announcementAccent;
                text.alignment = TextAnchor.UpperLeft;
                text.supportRichText = false;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                string linkText = run.linkText;
                if (string.Equals(run.kind, "link", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(linkText))
                    linkText = LocalizeTextDataModel.instance.GetText("rlui_ann_link");
                text.text = (run.text ?? "") + (linkText ?? "");
                if (string.Equals(run.kind, "link", StringComparison.OrdinalIgnoreCase))
                {
                    var linkColor = row.AddComponent<AnnouncementLinkColor>();
                    linkColor.start = (run.text ?? "").Length;
                    linkColor.length = (linkText ?? "").Length;
                    text.raycastTarget = true;
                    Button button = row.AddComponent<Button>();
                    button.targetGraphic = text;
                    button.transition = Selectable.Transition.None;
                    string url = run.url;
                    button.onClick.AddListener(() =>
                    {
                        try
                        {
                            if (url == CompatRuntime.DetailScheme) { CompatibilityPanel.ShowReport(); return; }
                            if (url == CompatRuntime.NoticeListScheme) { AnnouncementRuntime.OpenNotice("notice-005"); return; }
                            if (AnnouncementRuntime.IsSafeUrl(url)) Application.OpenURL(url);
                        }
                        catch (Exception ex) { Log("link_click_failed=" + ex.GetType().Name); }
                    });
                    PageTransition.BindButtons(row, false);
                }
                else text.raycastTarget = false;
                row.SetActive(true);
                links.Add(row);
            }
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(bodyScroll.content);
            bodyScroll.verticalNormalizedPosition = 1f;
            Log("body_blocks=" + links.Count);
        }

        // The announcement prefab only fits a few titles. Put the left title
        // column inside a clipped ScrollRect so longer lists can be browsed
        // with the wheel or by dragging, without changing the page layout.
        void EnableListScroll()
        {
            if (listContent == null) return;
            try
            {
                Transform listRoot = listContent.parent;
                if (listRoot == null) return;
                RectTransform rootRect = listRoot as RectTransform;
                RectTransform contentRect = listContent as RectTransform;
                if (rootRect == null || contentRect == null) return;

                if (listRoot.GetComponent<Mask>() == null && listRoot.GetComponent<RectMask2D>() == null)
                    listRoot.gameObject.AddComponent<RectMask2D>();

                listScroll = listRoot.GetComponent<ScrollRect>();
                if (listScroll == null) listScroll = listRoot.gameObject.AddComponent<ScrollRect>();
                listScroll.viewport = rootRect;
                listScroll.content = contentRect;
                listScroll.horizontal = false;
                listScroll.vertical = true;
                listScroll.movementType = ScrollRect.MovementType.Clamped;
                listScroll.inertia = true;
                listScroll.decelerationRate = .135f;
                listScroll.scrollSensitivity = 40f;

                // A stretched content rect can never become taller than the
                // viewport; anchor it to the top and let the fitter grow it.
                contentRect.anchorMin = new Vector2(0, 1);
                contentRect.anchorMax = new Vector2(1, 1);
                contentRect.pivot = new Vector2(.5f, 1);
                contentRect.anchoredPosition = new Vector2(contentRect.anchoredPosition.x, 0f);
                ContentSizeFitter fitter = listContent.GetComponent<ContentSizeFitter>();
                if (fitter == null) fitter = listContent.gameObject.AddComponent<ContentSizeFitter>();
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
                Log("list_scroll enabled root=" + listRoot.name + " content=" + listContent.name);
            }
            catch (Exception ex)
            {
                Log("list_scroll_failed=" + ex.GetType().Name + ":" + ex.Message);
            }
        }

        public void SetList(AnnouncementRecord[] records, string locale)
        {
            if (listContent == null || records == null) return;
            if (listContent.childCount > 0)
                while (listContent.childCount < records.Length)
                {
                    GameObject item = Instantiate(listContent.GetChild(0).gameObject);
                    item.transform.SetParent(listContent, false);
                }
            for (int i = 0; i < listContent.childCount; i++)
            {
                GameObject item = listContent.GetChild(i).gameObject;
                Button button = item.GetComponentInChildren<Button>(true);
                if (i >= records.Length || records[i] == null)
                {
                    item.SetActive(false);
                    continue;
                }
                AnnouncementLocale text = records[i].GetLocale(locale);
                item.SetActive(true);
                if (button == null) continue;
                button.onClick = new Button.ButtonClickedEvent();
                string id = records[i].id;
                button.onClick.AddListener(() => { if (AnnouncementSelected != null) AnnouncementSelected(id); }); PageTransition.BindButtons(button.gameObject, false);
                Text label = null;
                foreach (Text candidate in item.GetComponentsInChildren<Text>(true))
                    if (candidate.gameObject.name == "Title") { label = candidate; break; }
                if (label == null) label = item.GetComponentInChildren<Text>(true);
                if (label != null) { label.text = text == null ? id : text.title; label.color = announcementAccent; }
            }
            Canvas.ForceUpdateCanvases();
            RectTransform listRect = listContent == null ? null : listContent as RectTransform;
            if (listRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(listRect);
            if (listScroll != null)
            {
                listScroll.verticalNormalizedPosition = 1f;
                Log("list_scroll_state content=" + (listRect == null ? -1f : listRect.rect.height) +
                    " viewport=" + (listScroll.viewport == null ? -1f : listScroll.viewport.rect.height));
            }
        }

        public void Hide()
        {
            var announcement = announcementRoot; var update = updateRoot;
            if (announcement != null && announcement.activeSelf) PageTransition.Close(announcement, () => { if (announcement != null) announcement.SetActive(false); });
            if (update != null && update.activeSelf) PageTransition.Close(update, () => { if (update != null) update.SetActive(false); });
            if (CloseClicked != null) CloseClicked();
        }

        T Find<T>(GameObject root, string path) where T : Component
        {
            Transform node = FindTransform(root, path);
            return node == null ? null : node.GetComponent<T>();
        }

        Transform FindTransform(GameObject root, string path)
        {
            if (root == null) return null;
            Transform direct = root.transform.Find(path);
            if (direct != null) return direct;
            foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
            {
                if (node == root.transform) continue;
                Transform nested = node.Find(path);
                if (nested != null) return nested;
            }
            return null;
        }

        void EnsureCanvas(GameObject root)
        {
            if (root.GetComponent<Canvas>() == null) root.AddComponent<Canvas>();
            if (root.GetComponent<CanvasScaler>() == null) root.AddComponent<CanvasScaler>();
            if (root.GetComponent<GraphicRaycaster>() == null) root.AddComponent<GraphicRaycaster>();
        }

        Text AddText(Transform parent, string name, int size, Vector2 position, Vector2 dimensions)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = position;
            rect.sizeDelta = dimensions;
            Text text = go.GetComponent<Text>();
            text.font = fallbackFont;
            text.fontSize = size;
            text.color = Color.white;
            text.raycastTarget = false;
            return text;
        }

        Button AddButton(Transform parent, string name, string label, Vector2 position)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(170, 36);
            Image image = go.GetComponent<Image>();
            image.color = new Color(.12f, .3f, .4f, 1);
            Button button = go.GetComponent<Button>();
            button.targetGraphic = image;
            Text text = AddText(go.transform, "Label", 16, Vector2.zero, rect.sizeDelta);
            text.text = label;
            text.alignment = TextAnchor.MiddleCenter;
            return button;
        }

        void ClearLinks()
        {
            for (int i = 0; i < links.Count; i++) if (links[i] != null) { links[i].SetActive(false); Destroy(links[i]); }
            links.Clear();
            if (bodyLayout != null) bodyLayout.enabled = false;
            if (bodyFitter != null) bodyFitter.enabled = false;
            if (bodyText != null) bodyText.gameObject.SetActive(true);
        }

        void Log(string value)
        { try { S1Flow.Trigger("announcement.ui", value); } catch { } }
    }
}
