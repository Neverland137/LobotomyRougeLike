using System;
using System.Reflection;
using Assets.Scripts.UI.Utils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewGameMode
{
    public sealed class AnnouncementEntry : MonoBehaviour
    {
        static GameObject current;
        static int lastMissingFrame = -10000;
        static string diagnosticsScene;
        static string activeDiagnosticsScene;

        public static void Ensure()
        {
            if (!TitleEntry.IsTitle) return;
            UnityEngine.SceneManagement.Scene activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (current != null && current.scene == activeScene)
                return;
            current = null;
            GameObject source = FindCodexButton();
            DiagnoseScene(activeScene, source);
            if (source == null)
            {
                if (Time.frameCount - lastMissingFrame > 60) { Log("entry_missing scene=" + activeScene.name); lastMissingFrame = Time.frameCount; }
                return;
            }
            try
            {
                GameObject clone = UnityEngine.Object.Instantiate(source, source.transform.parent, false);
                clone.name = "LobotomyRougeLike.AnnouncementEntry";
                foreach (Button button in clone.GetComponentsInChildren<Button>(true)) button.onClick = new Button.ButtonClickedEvent();
                foreach (EventTrigger trigger in clone.GetComponentsInChildren<EventTrigger>(true))
                {
                    for (int i = trigger.triggers.Count - 1; i >= 0; i--)
                        if (trigger.triggers[i].eventID == EventTriggerType.PointerClick) trigger.triggers.RemoveAt(i);
                }
                Text label = clone.GetComponentInChildren<Text>(true);
                if (label != null)
                {
                    LocalizeTextLoadScript localize = label.GetComponent<LocalizeTextLoadScript>();
                    if (localize != null) localize.id = "rlui_announcement";
                    label.text = LocalizeTextDataModel.instance.GetText("rlui_announcement");
                }
                ApplyAnnouncementIcon(clone);
                Button entry = clone.GetComponent<Button>();
                if (entry == null) entry = clone.AddComponent<Button>();
                if (entry.targetGraphic == null)
                {
                    Graphic graphic = clone.GetComponent<Graphic>();
                    if (graphic == null)
                    {
                        Image[] images = clone.GetComponentsInChildren<Image>(true);
                        if (images.Length > 0) graphic = images[0];
                    }
                    entry.targetGraphic = graphic;
                }
                entry.onClick.AddListener(AnnouncementRuntime.Open); PageTransition.BindButtons(clone, false);
                RectTransform sourceRect = source.GetComponent<RectTransform>();
                RectTransform cloneRect = clone.GetComponent<RectTransform>();
                if (sourceRect != null && cloneRect != null)
                {
                    // Use the same world-space placement as TitleEntry. The title canvas is scaled,
                    // so assigning a screen point directly to RectTransform.position moves the clone off-screen.
                    cloneRect.anchorMin = sourceRect.anchorMin;
                    cloneRect.anchorMax = sourceRect.anchorMax;
                    cloneRect.pivot = sourceRect.pivot;
                    cloneRect.sizeDelta = sourceRect.sizeDelta;
                    Vector3 sourceScale = sourceRect.localScale;
                    cloneRect.localScale = sourceScale.sqrMagnitude < 0.0001f ? Vector3.one : sourceScale;
                    var feedback = clone.GetComponent<StartUIButtonFeedback>(); if (feedback != null) feedback.SetBaseScale(cloneRect.localScale);
                    LayoutElement layout = clone.GetComponent<LayoutElement>() ?? clone.AddComponent<LayoutElement>(); layout.ignoreLayout = true;
                    Canvas canvas = cloneRect.GetComponentInParent<Canvas>();
                    Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                    RectTransform parentRect = sourceRect.parent as RectTransform;
                    Vector3[] corners = new Vector3[4];
                    sourceRect.GetWorldCorners(corners);
                    Vector2 sourcePivotScreen = RectTransformUtility.WorldToScreenPoint(camera, sourceRect.position);
                    Vector2 bottomLeft = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                    Vector2 bottomRight = RectTransformUtility.WorldToScreenPoint(camera, corners[3]);
                    float screenWidth = Vector2.Distance(bottomLeft, bottomRight);
                    float targetX = sourcePivotScreen.x - screenWidth - 16f;
                    RectTransform storyRect = FindSibling(sourceRect, "StoryButton");
                    if (storyRect != null)
                    {
                        Vector3[] storyCorners = new Vector3[4];
                        storyRect.GetWorldCorners(storyCorners);
                        float storyLeft = float.MaxValue;
                        for (int i = 0; i < storyCorners.Length; i++)
                            storyLeft = Mathf.Min(storyLeft, RectTransformUtility.WorldToScreenPoint(camera, storyCorners[i]).x);
                        targetX = storyLeft - screenWidth * 0.5f - 16f;
                    }
                    Vector2 targetScreen = new Vector2(targetX, sourcePivotScreen.y);
                    Vector3 targetWorld;
                    if (parentRect != null && RectTransformUtility.ScreenPointToWorldPointInRectangle(parentRect, targetScreen, camera, out targetWorld))
                        cloneRect.position = targetWorld;
                    else
                        cloneRect.position = sourceRect.position - new Vector3(sourceRect.lossyScale.x * sourceRect.rect.width + 16f, 0f, 0f);
                    Vector3 screen = RectTransformUtility.WorldToScreenPoint(camera, cloneRect.position);
                    Log("entry_geometry screen=" + screen + " sourceScreen=" + sourcePivotScreen + " width=" + screenWidth + " story避让=" + (storyRect != null));
                }
                if (clone.GetComponent<AnnouncementEntry>() == null) clone.AddComponent<AnnouncementEntry>();
                clone.SetActive(true); current = clone;
                Log("entry_ready scene=" + activeScene.name + " source=codex position=" + clone.transform.position + " path=" + GetPath(clone.transform) + " active=" + clone.activeInHierarchy + " scale=" + clone.transform.localScale);
            }
            catch (Exception ex) { Log("entry_failed=" + ex.GetType().Name + " message=" + (ex.Message ?? "").Replace(' ', '_')); }
        }

        void Update()
        {
            if (current != gameObject || !gameObject.activeInHierarchy) return;
            UnityEngine.SceneManagement.Scene scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (activeDiagnosticsScene == scene.name) return;
            activeDiagnosticsScene = scene.name;
            DiagnoseActiveScene(scene);
        }

        static void ApplyAnnouncementIcon(GameObject clone)
        {
            try
            {
                string path = System.IO.Path.Combine(Harmony_Patch.path, "Sprite/announcement_button.png");
                if (!System.IO.File.Exists(path)) { Log("icon_missing=true"); return; }
                Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!texture.LoadImage(System.IO.File.ReadAllBytes(path))) { Log("icon_decode_failed=true"); return; }
                Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(.5f, .5f), 100f);
                Image[] images = clone.GetComponentsInChildren<Image>(true);
                Image target = null;
                for (int i = 0; i < images.Length; i++)
                    if (images[i].gameObject.name.IndexOf("Icon", StringComparison.OrdinalIgnoreCase) >= 0) { target = images[i]; break; }
                if (target == null && images.Length > 1) target = images[images.Length - 1];
                if (target == null) { Log("icon_target_missing=true"); return; }
                target.sprite = sprite; target.preserveAspect = true; target.color = Color.white;
                Log("icon_loaded=true width=" + texture.width + " height=" + texture.height);
            }
            catch (Exception ex) { Log("icon_failed=" + ex.GetType().Name); }
        }

        static RectTransform FindSibling(RectTransform source, string name)
        {
            if (source == null || source.parent == null) return null;
            foreach (Transform node in source.parent.GetComponentsInChildren<Transform>(true))
                if (node.name == name) return node as RectTransform;
            return null;
        }

        static void DiagnoseScene(UnityEngine.SceneManagement.Scene scene, GameObject source)
        {
            if (diagnosticsScene == scene.name) return;
            diagnosticsScene = scene.name;
            try
            {
                Log("entry_diag_begin scene=" + scene.name + " source=" + (source == null ? "null" : GetPath(source.transform)));
                if (source != null)
                {
                    Transform parent = source.transform.parent;
                    Log("entry_source name=" + source.name + " activeSelf=" + source.activeSelf + " active=" + source.activeInHierarchy + " parent=" + (parent == null ? "null" : GetPath(parent)) + " rect=" + DescribeRect(source.GetComponent<RectTransform>()));
                    if (parent != null)
                        foreach (Transform sibling in parent.GetComponentsInChildren<Transform>(true))
                            if (sibling.parent == parent)
                                Log("entry_sibling name=" + sibling.name + " activeSelf=" + sibling.gameObject.activeSelf + " active=" + sibling.gameObject.activeInHierarchy + " path=" + GetPath(sibling) + " rect=" + DescribeRect(sibling as RectTransform));
                }
                int count = 0;
                foreach (Transform node in Resources.FindObjectsOfTypeAll<Transform>())
                {
                    if (node == null || node.gameObject.scene != scene || node == source || count >= 40) continue;
                    bool nameHit = node.name.IndexOf("announcement", StringComparison.OrdinalIgnoreCase) >= 0 || node.name.IndexOf("公告", StringComparison.OrdinalIgnoreCase) >= 0 || node.name.IndexOf("通知", StringComparison.OrdinalIgnoreCase) >= 0;
                    string textValue = "";
                    foreach (Text text in node.GetComponentsInChildren<Text>(true))
                    {
                        if (text == null) continue;
                        string value = (text.text ?? "").Trim();
                        if (value == "公告" || value.IndexOf("公告", StringComparison.OrdinalIgnoreCase) >= 0) { textValue = value; break; }
                    }
                    if (!nameHit && textValue.Length == 0) continue;
                    Button button = node.GetComponent<Button>();
                    Image[] images = node.GetComponentsInChildren<Image>(true);
                    Log("entry_candidate name=" + node.name + " text=" + (textValue.Length == 0 ? "-" : textValue) + " activeSelf=" + node.gameObject.activeSelf + " active=" + node.gameObject.activeInHierarchy + " button=" + (button != null) + " images=" + images.Length + " path=" + GetPath(node) + " rect=" + DescribeRect(node as RectTransform));
                    count++;
                }
                Log("entry_diag_end scene=" + scene.name + " candidateCount=" + count);
            }
            catch (Exception ex) { Log("entry_diag_failed=" + ex.GetType().Name + " message=" + (ex.Message ?? "").Replace(' ', '_')); }
        }

        static void DiagnoseActiveScene(UnityEngine.SceneManagement.Scene scene)
        {
            try
            {
                int count = 0;
                foreach (Transform node in Resources.FindObjectsOfTypeAll<Transform>())
                {
                    if (node == null || node.gameObject.scene != scene || count >= 80) continue;
                    Text label = null;
                    foreach (Text text in node.GetComponentsInChildren<Text>(true))
                    {
                        string value = text == null ? "" : (text.text ?? "").Trim();
                        if (value == "公告" || value.IndexOf("公告", StringComparison.OrdinalIgnoreCase) >= 0) { label = text; break; }
                    }
                    Button button = node.GetComponent<Button>();
                    bool iconHit = false;
                    foreach (Image image in node.GetComponentsInChildren<Image>(true))
                    {
                        if (image == null || image.sprite == null) continue;
                        string spriteName = image.sprite.name ?? "";
                        if (spriteName.IndexOf("announcement", StringComparison.OrdinalIgnoreCase) >= 0 || spriteName.IndexOf("公告", StringComparison.OrdinalIgnoreCase) >= 0 || (image.sprite.texture != null && image.sprite.texture.width == 58 && image.sprite.texture.height == 58)) { iconHit = true; break; }
                    }
                    if (label == null && !iconHit && (button == null || node.name.IndexOf("announcement", StringComparison.OrdinalIgnoreCase) < 0)) continue;
                    Log("entry_active_candidate name=" + node.name + " label=" + (label == null ? "-" : label.text) + " activeSelf=" + node.gameObject.activeSelf + " active=" + node.gameObject.activeInHierarchy + " button=" + (button != null) + " icon=" + iconHit + " path=" + GetPath(node) + " rect=" + DescribeRect(node as RectTransform));
                    count++;
                }
                Log("entry_active_diag_end scene=" + scene.name + " candidateCount=" + count + " current=" + (current == null ? "null" : GetPath(current.transform)));
            }
            catch (Exception ex) { Log("entry_active_diag_failed=" + ex.GetType().Name + " message=" + (ex.Message ?? "").Replace(' ', '_')); }
        }

        static string GetPath(Transform node)
        {
            if (node == null) return "null";
            string result = node.name;
            Transform parent = node.parent;
            int guard = 0;
            while (parent != null && guard++ < 32) { result = parent.name + "/" + result; parent = parent.parent; }
            return result;
        }

        static string DescribeRect(RectTransform rect)
        {
            if (rect == null) return "none";
            return "pos=" + rect.position + " size=" + rect.rect.size + " scale=" + rect.lossyScale + " anchor=" + rect.anchorMin + ":" + rect.anchorMax;
        }

        static GameObject FindCodexButton()
        {
            NewTitleScript title = NewTitleScript.instance;
            if (title != null && title.gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene())
            {
                GameObject codex = FindNewTitleCodex(title);
                if (codex != null) return codex;
            }
            AlterTitleController alter = AlterTitleController.Controller;
            if (alter == null || alter.gameObject.scene != UnityEngine.SceneManagement.SceneManager.GetActiveScene()) return null;
            FieldInfo field = typeof(AlterTitleController).GetField("buttons", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Array buttons = field == null ? null : field.GetValue(alter) as Array;
            if (buttons == null) return null;
            for (int i = 0; i < buttons.Length; i++)
            {
                object item = buttons.GetValue(i); if (item == null) continue;
                FieldInfo action = item.GetType().GetField("actionType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                FieldInfo button = item.GetType().GetField("button", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (action == null || button == null) continue;
                object value = action.GetValue(item);
                if (value != null && string.Equals(value.ToString(), "CODEX", StringComparison.OrdinalIgnoreCase))
                {
                    Button result = button.GetValue(item) as Button;
                    return result == null ? null : result.gameObject;
                }
            }
            return null;
        }

        static GameObject FindNewTitleCodex(NewTitleScript title)
        {
            if (title == null) return null;
            if (title._gadgets == null) return null;
            Text[] texts = title._gadgets.GetComponentsInChildren<Text>(true);
            foreach (Text text in texts)
            {
                if (text == null) continue;
                LocalizeTextLoadScript localized = text.GetComponent<LocalizeTextLoadScript>();
                string value = (text.text ?? "").Trim();
                string id = localized == null ? "" : (localized.id ?? "");
                if (value != "图鉴" && value != "Codex" && id.IndexOf("Codex", StringComparison.OrdinalIgnoreCase) < 0) continue;
                Transform node = text.transform;
                while (node != null && node != title.transform)
                {
                    if (node.GetComponent<Button>() != null || node.GetComponent<EventTrigger>() != null) return node.gameObject;
                    node = node.parent;
                }
            }
            return null;
        }

        static void Log(string detail)
        {
            try { S1Flow.Trigger("announcement.entry", detail); } catch { }
        }

        void OnDestroy() { if (current == gameObject) current = null; }
    }
}
