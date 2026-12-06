using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace NewGameMode
{
    // Keeps the four meme views on one media-selection path.
    public static class MemeVisualRuntime
    {
        public static void Apply(Transform root, MemeInfo info) { Apply(root, info, "Image"); }

        public static GameObject ButtonTemplate(Transform root)
        {
            if (root == null) return null;
            var saved = root.Find("MemeButtonTemplate");
            if (saved != null) return saved.gameObject;
            var source = root.Find("MemeButtons/MemeGridScroll/Viewport/Content/MemeButton_01")
                ?? root.Find("MemeButtons/Buttons/MemeButton_01");
            if (source == null || source.Find("BuffCount") == null) return null;
            var template = UnityEngine.Object.Instantiate(source.gameObject);
            template.name = "MemeButtonTemplate";
            template.transform.SetParent(root, false);
            template.SetActive(false);
            return template;
        }

        public static void BindBuffCount(Transform root, MemeInfo info, MemeModel model = null)
        {
            if (root == null || root.Find("BuffCount") == null) return;
            var view = root.GetComponent<MemeBuffCountView>() ?? root.gameObject.AddComponent<MemeBuffCountView>();
            view.Bind(info, model);
        }

        public static void HideSpine(Transform root)
        {
            if (root != null) SetSpineComponents(root, false);
        }

        static Transform FindNamed(Transform node, string name)
        {
            if (node == null) return null;
            if (node.name == name) return node;
            foreach (Transform child in node) { var found = FindNamed(child, name); if (found != null) return found; }
            return null;
        }

        static Transform ResolveImageNode(Transform root, string imagePath)
        {
            if (root == null) return null;
            if (root.GetComponent<Image>() != null && string.IsNullOrEmpty(imagePath)) return root;
            var direct = string.IsNullOrEmpty(imagePath) ? null : root.Find(imagePath);
            if (direct != null) return direct;
            var name = string.IsNullOrEmpty(imagePath) ? "" : imagePath.Split('/').Last();
            if (!string.IsNullOrEmpty(name))
            {
                var exact = FindNamed(root, name);
                if (exact != null) return exact;
            }
            var icon = FindNamed(root, "Icon") ?? FindNamed(root, "Image");
            return icon ?? root;
        }

        public static void Apply(Transform root, MemeInfo info, string imagePath)
        {
            if (root == null) return;
            var imageNode = ResolveImageNode(root, imagePath);
            var image = imageNode == null ? root.GetComponent<Image>() : imageNode.GetComponent<Image>();
            if (image == null && imageNode != null) image = imageNode.GetComponentInChildren<Image>(true);
            string media = info == null || string.IsNullOrEmpty(info.media_type) ? "image" : info.media_type.ToLowerInvariant();
            var existing = root.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("MemeSpineVisual:", StringComparison.Ordinal));
            if (media != "spine")
            {
                if (existing != null) UnityEngine.Object.Destroy(existing.gameObject);
                SetSpineComponents(root, false);
                Sprite sprite = info == null ? null : info.sprite;
                if (sprite == null && info != null && MemeManager.instance != null && MemeManager.instance.sprite_dic != null) MemeManager.instance.sprite_dic.TryGetValue(info.media_name ?? info.sprite_name, out sprite);
                if (image != null) { image.enabled = sprite != null; image.sprite = sprite; image.preserveAspect = true; if (image.GetComponent<Button>() == null) image.raycastTarget = false; }
                return;
            }

            string name = info == null ? "" : (info.media_name ?? "").Trim();
            if (existing != null && existing.gameObject.activeSelf && existing.name == "MemeSpineVisual:" + name) return;
            if (image != null) { image.sprite = null; image.enabled = false; if (image.GetComponent<Button>() == null) image.raycastTarget = false; }
            // The AB contains a placeholder Spine component. Hide it before
            // attaching the media selected by the meme definition.
            SetSpineComponents(root, false);
            if (string.IsNullOrEmpty(name)) return;
            if (existing != null) UnityEngine.Object.Destroy(existing.gameObject);
            if (root.Find("MemeSpineMissing:" + name) != null) return;
            var visual = CreateSpine(name, root);
            if (visual == null)
            {
                var missing = new GameObject("MemeSpineMissing:" + name);
                missing.transform.SetParent(root, false);
                Harmony_Patch.LogWarning("[LobotomyRougeLike] meme spine asset missing: " + name);
                return;
            }
            visual.name = "MemeSpineVisual:" + name;
            visual.transform.SetParent(root, false);
            visual.transform.position = imageNode == null ? root.position : imageNode.position;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one;
            visual.SetActive(true);
        }

        static void SetSpineComponents(Transform root, bool enabled)
        {
            foreach (var slot in root.GetComponentsInChildren<Transform>(true))
                if (slot.name == "MemeButtonSpineSlot" || slot.name.IndexOf("SpineSlot", StringComparison.OrdinalIgnoreCase) >= 0) slot.gameObject.SetActive(enabled);
            foreach (var component in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                var type = component == null ? null : component.GetType();
                if (type == null || (type.FullName ?? "").IndexOf("Spine", StringComparison.OrdinalIgnoreCase) < 0) continue;
                component.enabled = enabled;
                if (component.gameObject != root.gameObject && component.gameObject.GetComponent<Image>() == null) component.gameObject.SetActive(enabled);
            }
        }

        static readonly Dictionary<string, Spine.Unity.SkeletonDataAsset> spineData = new Dictionary<string, Spine.Unity.SkeletonDataAsset>();

        static GameObject CreateSpine(string name, Transform parent)
        {
            try
            {
                var data = LoadSpineData(name);
                if (data == null) return null;
                var graphic = Spine.Unity.SkeletonGraphic.NewSkeletonGraphicGameObject(data, parent);
                graphic.raycastTarget = false;
                var skeleton = data.GetSkeletonData(false);
                if (graphic.AnimationState != null && skeleton != null && skeleton.Animations.Count > 0)
                {
                    var animation = skeleton.FindAnimation("idle") ?? skeleton.FindAnimation("Idle") ?? skeleton.FindAnimation("Default") ?? skeleton.Animations.Items[0];
                    graphic.AnimationState.SetAnimation(0, animation, true);
                    graphic.Update(0f);
                }
                return graphic.gameObject;
            }
            catch (Exception ex)
            {
                Harmony_Patch.LogWarning("[LobotomyRougeLike] meme spine load failed " + name + ": " + ex.Message);
                return null;
            }
        }

        static Spine.Unity.SkeletonDataAsset LoadSpineData(string name)
        {
            Spine.Unity.SkeletonDataAsset cached;
            if (spineData.TryGetValue(name, out cached) && cached != null) return cached;
            if (name != Path.GetFileName(name) || name == "." || name == "..") throw new ArgumentException("Invalid spine folder name");
            string folder = Path.Combine(Harmony_Patch.path, "Meme/SpineAnim/" + name);
            if (!Directory.Exists(folder)) return null;
            string atlasPath = Directory.GetFiles(folder, "atlas.txt", SearchOption.TopDirectoryOnly).FirstOrDefault();
            string skeletonPath = Directory.GetFiles(folder, "json.txt", SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (atlasPath == null) atlasPath = Directory.GetFiles(folder, "*.atlas", SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (atlasPath == null) atlasPath = Directory.GetFiles(folder, "*.atlas.txt", SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (skeletonPath == null) skeletonPath = Directory.GetFiles(folder, "*.json", SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (skeletonPath == null) skeletonPath = Directory.GetFiles(folder, "*.skel", SearchOption.TopDirectoryOnly).FirstOrDefault();
            if (atlasPath == null || skeletonPath == null) return null;
            var textures = Directory.GetFiles(folder, "*.png", SearchOption.TopDirectoryOnly).Select(path =>
            {
                var texture = new Texture2D(2, 2); texture.LoadImage(File.ReadAllBytes(path)); texture.name = Path.GetFileNameWithoutExtension(path); return texture;
            }).ToArray();
            var atlasText = File.ReadAllText(atlasPath);
            if (!atlasText.StartsWith("\n") && !atlasText.StartsWith("\r\n")) atlasText = "\n" + atlasText;
            var atlas = Spine.Unity.AtlasAsset.CreateRuntimeInstance(atlasText, textures, (Shader)null, true);
            var data = Path.GetExtension(skeletonPath).Equals(".skel", StringComparison.OrdinalIgnoreCase)
                ? Spine.Unity.SkeletonDataAsset.CreateRuntimeInstance(File.ReadAllBytes(skeletonPath), atlas, true, .01f)
                : Spine.Unity.SkeletonDataAsset.CreateRuntimeInstance(File.ReadAllText(skeletonPath), atlas, true, .01f);
            spineData[name] = data;
            return data;
        }
    }

    public sealed class MemeBuffCountView : MonoBehaviour
    {
        MemeInfo info;
        MemeModel model;
        Text label;
        float nextUpdate;
        int lastLogged = int.MinValue;

        public void Bind(MemeInfo value, MemeModel instance)
        {
            if (label != null && info == value && model == instance) return;
            info = value; model = instance; lastLogged = int.MinValue;
            var node = transform.Find("BuffCount");
            label = node == null ? null : node.GetComponent<Text>() ?? node.GetComponentInChildren<Text>(true);
            if (label == null) return;
            var outline = label.GetComponent<Outline>() ?? label.gameObject.AddComponent<Outline>();
            outline.effectDistance = new Vector2(4f, 4f);
            outline.effectColor = new Color32(0xfe, 0xfe, 0xa0, 0xff);
            if (label.font == null) label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            label.raycastTarget = false;
            Refresh();
        }

        void Update()
        {
            try { if (Time.unscaledTime >= nextUpdate) Refresh(); }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] meme.buffcount.update " + ex); }
        }

        void Refresh()
        {
            nextUpdate = Time.unscaledTime + .25f;
            if (label == null) return;
            int count;
            if (model != null && model.script != null) { model.script.RefreshBuffCount(); count = model.script.buffCount; }
            else count = MemeScriptBase.GetBuffCount(info);
            bool enabled = count != MemeScriptBase.BuffCountDisabled;
            label.gameObject.SetActive(enabled);
            if (enabled) label.text = count.ToString();
            if (lastLogged != count)
            {
                lastLogged = count;
                S1Flow.Trigger("meme.buffcount", "id=" + (info == null ? -1 : info.id) + " enabled=" + enabled + " value=" + count);
            }
        }
    }
}
