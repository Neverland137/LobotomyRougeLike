using System;
using Assets.Scripts.UI.Utils;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewGameMode
{
    // A title button cloned from the native start button, placed to the right of
    // the roguelike "explore branch" entry so it looks and behaves like it.
    public sealed class TitleCompatEntry : MonoBehaviour
    {
        static TitleCompatEntry current;
        RectTransform target;
        RectTransform selfRect;
        Text label;
        Button button;
        Color labelColor;

        public static void Ensure(TitleEntry explore)
        {
            try
            {
                if (explore == null || explore.Original == null || explore.Entry == null) return;
                var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
                if (current != null && current.gameObject.scene == scene && current.target != null) return;
                if (current != null) Destroy(current.gameObject);

                GameObject clone = Instantiate(explore.Original, explore.Original.transform.parent, false);
                clone.name = "Rogue.Compatibility";
                foreach (Button old in clone.GetComponentsInChildren<Button>(true)) old.onClick = new Button.ButtonClickedEvent();
                foreach (EventTrigger trigger in clone.GetComponentsInChildren<EventTrigger>(true)) trigger.triggers.Clear();
                TitleEntry leftover = clone.GetComponent<TitleEntry>();
                if (leftover != null) Destroy(leftover);

                var texts = clone.GetComponentsInChildren<Text>(true);
                Text chosen = null;
                foreach (Text text in texts)
                {
                    var localize = text.GetComponent<LocalizeTextLoadScript>();
                    if (localize != null && !string.IsNullOrEmpty(localize.id)) { chosen = text; break; }
                }
                if (chosen == null && texts.Length > 0) chosen = texts[0];
                if (chosen != null)
                {
                    var localize = chosen.GetComponent<LocalizeTextLoadScript>();
                    if (localize != null)
                    {
                        localize.id = "Rouge_Title_Compat_Button";
                        localize.SetTextForcely(LocalizeTextDataModel.instance.GetText(localize.id));
                    }
                    chosen.text = LocalizeTextDataModel.instance.GetText("Rouge_Title_Compat_Button");
                }

                LayoutElement layout = clone.GetComponent<LayoutElement>() ?? clone.AddComponent<LayoutElement>();
                layout.ignoreLayout = true;
                TitleCompatEntry entry = clone.AddComponent<TitleCompatEntry>();
                entry.target = explore.Entry.GetComponent<RectTransform>();
                entry.selfRect = clone.GetComponent<RectTransform>();
                entry.label = chosen;
                entry.labelColor = explore.Label == null ? Color.white : explore.Label.color;
                entry.button = clone.GetComponent<Button>() ?? clone.AddComponent<Button>();
                if (entry.button.targetGraphic == null) entry.button.targetGraphic = clone.GetComponent<Graphic>();
                entry.button.onClick.AddListener(Check);
                StartUIButtonFeedback feedback = clone.GetComponent<StartUIButtonFeedback>() ?? clone.AddComponent<StartUIButtonFeedback>();
                feedback.hoverScale = false;
                clone.SetActive(true);
                PageTransition.BindButtons(clone, false);
                entry.Place();
                current = entry;
                S1Flow.Trigger("compat.title_entry", "scene=" + scene.name + " label=兼容性检查");
            }
            catch (Exception ex)
            {
                try { Harmony_Patch.LogWarning("[LobotomyRougeLike] COMPAT title entry failed " + ex.Message); } catch { }
            }
        }

        static void Check()
        {
            try
            {
                if (!TitleEntry.Ready) return;
                CompatRuntime.CheckAndOpen();
            }
            catch (Exception ex)
            {
                try { Harmony_Patch.LogWarning("[LobotomyRougeLike] COMPAT title click failed " + ex.Message); } catch { }
            }
        }

        void LateUpdate()
        {
            try
            {
                if (target == null) return;
                Place();
                if (label != null)
                {
                    if (labelColor.a > 0.01f) label.color = labelColor;
                    else if (target != null)
                    {
                        Text source = target.GetComponentInChildren<Text>(true);
                        if (source != null) { labelColor = source.color; label.color = labelColor; }
                    }
                }
                if (button != null) button.interactable = TitleEntry.Ready;
            }
            catch { enabled = false; }
        }

        void Place()
        {
            if (target == null || selfRect == null) return;
            selfRect.anchorMin = target.anchorMin;
            selfRect.anchorMax = target.anchorMax;
            selfRect.pivot = target.pivot;
            selfRect.sizeDelta = target.sizeDelta;
            selfRect.localScale = target.localScale;
            Transform parent = target.parent;
            if (parent == null) return;
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            float width = Mathf.Abs(parent.InverseTransformPoint(corners[3]).x - parent.InverseTransformPoint(corners[0]).x);
            Vector3 position = parent.InverseTransformPoint(target.position);
            float direction = gameObject.scene.name == "NewTitleScene" ? 1f : -1f;
            position.x += direction * width * 1.1f;
            selfRect.position = parent.TransformPoint(position);
        }

        void OnDestroy()
        {
            if (current == this) current = null;
        }
    }
}
