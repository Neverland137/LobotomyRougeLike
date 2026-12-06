using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace NewGameMode
{
    // Player-facing compatibility report and technical-error panel. It is built
    // from Unity UI at runtime so it does not depend on a new asset bundle.
    public sealed class CompatibilityPanel : MonoBehaviour
    {
        static CompatibilityPanel current;
        GameObject root;
        GameObject scrollRoot;
        RectTransform content;
        Text header;
        Text status;
        Text reminder;
        Button surveyButton;
        Button packButton;
        Button closeButton;
        bool errorMode;
        bool visible;
        string lastErrorKey;
        static string dismissedKey;
        Font font;

        public static CompatibilityPanel Ensure()
        {
            if (current != null) return current;
            GameObject host = new GameObject("LobotomyRougeLike.CompatCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            UnityEngine.Object.DontDestroyOnLoad(host);
            Canvas canvas = host.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32760;
            current = host.AddComponent<CompatibilityPanel>();
            current.Build();
            return current;
        }

        public static void ShowReport()
        {
            try
            {
                CompatibilityPanel panel = Ensure();
                panel.errorMode = false;
                panel.lastErrorKey = null;
                panel.Render();
                panel.SetVisible(true);
                S1Flow.Trigger("compat.panel", "mode=report");
            }
            catch (Exception ex) { Log("panel report failed " + ex); }
        }

        public static void ShowErrorIfNeeded()
        {
            try
            {
                if (S1Flow.TechnicalError == null) return;
                TechnicalErrorRecord record = CompatRuntime.LastTechnicalError;
                string key = record == null ? S1Flow.TechnicalError : record.timeUtc + "|" + record.exceptionType + "|" + record.message;
                if (dismissedKey == key) return;
                CompatibilityPanel panel = Ensure();
                if (panel.visible && panel.errorMode && panel.lastErrorKey == key) return;
                panel.errorMode = true;
                panel.lastErrorKey = key;
                panel.Render();
                panel.SetVisible(true);
                S1Flow.Trigger("compat.panel", "mode=technical class=" + (record == null ? "unknown" : record.classification));
            }
            catch (Exception ex) { Log("panel error failed " + ex); }
        }

        public static void HidePanel()
        {
            if (current == null) return;
            if (current.errorMode) dismissedKey = current.lastErrorKey;
            current.SetVisible(false);
        }

        void Build()
        {
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            foreach (Text text in Resources.FindObjectsOfTypeAll<Text>())
                if (text != null && text.font != null) { font = text.font; break; }

            root = new GameObject("CompatPanel", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(transform, false);
            RectTransform rect = root.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(980, 680);
            root.GetComponent<Image>().color = new Color(.035f, .055f, .075f, .97f);

            header = AddText(root.transform, "Header", 26, new Color(1f, .82f, .25f), TextAnchor.MiddleLeft);
            header.rectTransform.anchorMin = header.rectTransform.anchorMax = new Vector2(0, 1);
            header.rectTransform.pivot = new Vector2(0, 1);
            header.rectTransform.anchoredPosition = new Vector2(24, -14);
            header.rectTransform.sizeDelta = new Vector2(900, 38);

            status = AddText(root.transform, "Status", 18, Color.white, TextAnchor.UpperLeft);
            status.rectTransform.anchorMin = status.rectTransform.anchorMax = new Vector2(0, 1);
            status.rectTransform.pivot = new Vector2(0, 1);
            status.rectTransform.anchoredPosition = new Vector2(24, -58);
            status.rectTransform.sizeDelta = new Vector2(930, 60);

            BuildScroll();
            BuildFooter();

            reminder = AddText(root.transform, "Reminder", 16, new Color(1f, .9f, .55f), TextAnchor.UpperLeft);
            reminder.rectTransform.anchorMin = reminder.rectTransform.anchorMax = new Vector2(0, 0);
            reminder.rectTransform.pivot = new Vector2(0, 0);
            reminder.rectTransform.anchoredPosition = new Vector2(24, 64);
            reminder.rectTransform.sizeDelta = new Vector2(930, 56);
            reminder.gameObject.SetActive(false);

            SetVisible(false);
        }

        void BuildScroll()
        {
            scrollRoot = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollRoot.transform.SetParent(root.transform, false);
            RectTransform outer = scrollRoot.GetComponent<RectTransform>();
            outer.anchorMin = outer.anchorMax = new Vector2(0, 1);
            outer.pivot = new Vector2(0, 1);
            outer.anchoredPosition = new Vector2(24, -120);
            outer.sizeDelta = new Vector2(930, 430);
            scrollRoot.GetComponent<Image>().color = new Color(.02f, .035f, .05f, .9f);

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(scrollRoot.transform, false);
            RectTransform viewRect = viewport.GetComponent<RectTransform>();
            viewRect.anchorMin = Vector2.zero;
            viewRect.anchorMax = Vector2.one;
            viewRect.offsetMin = new Vector2(8, 8);
            viewRect.offsetMax = new Vector2(-8, -8);
            viewport.GetComponent<Image>().color = Color.white;
            viewport.GetComponent<Mask>().showMaskGraphic = false;

            GameObject contentObject = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentObject.transform.SetParent(viewport.transform, false);
            content = contentObject.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(.5f, 1);
            content.sizeDelta = new Vector2(0, 0);
            VerticalLayoutGroup layout = contentObject.GetComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 8;
            layout.padding = new RectOffset(8, 8, 8, 8);
            contentObject.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect scroll = scrollRoot.GetComponent<ScrollRect>();
            scroll.viewport = viewRect;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
        }

        void BuildFooter()
        {
            surveyButton = AddButton(root.transform, "Survey", 24, 18, 220, 40, OpenSurvey);
            packButton = AddButton(root.transform, "Pack", 262, 18, 220, 40, PackLogs);
            closeButton = AddButton(root.transform, "Close", 500, 18, 160, 40, HidePanel);
        }

        Text AddText(Transform parent, string name, int size, Color color, TextAnchor anchor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Text text = go.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        Button AddButton(Transform parent, string name, float x, float y, float width, float height, Action action)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0, 0);
            rect.pivot = new Vector2(0, 0);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            go.GetComponent<Image>().color = new Color(.16f, .32f, .4f, 1f);
            Text label = AddText(go.transform, "Text", 16, Color.white, TextAnchor.MiddleCenter);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.sizeDelta = Vector2.zero;
            Button button = go.GetComponent<Button>();
            button.targetGraphic = go.GetComponent<Image>();
            button.onClick.AddListener(() => { try { action(); } catch (Exception ex) { Log("button failed " + ex); } });
            return button;
        }

        void Render()
        {
            if (content == null) return;
            for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject);
            header.text = Loc("rlui_compat_title");
            status.text = "";
            reminder.gameObject.SetActive(false);
            surveyButton.gameObject.SetActive(errorMode);
            packButton.gameObject.SetActive(true);
            closeButton.gameObject.SetActive(true);

            if (errorMode)
            {
                RenderError();
            }
            else
            {
                RenderReport();
            }
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }

        void RenderReport()
        {
            CompatReport report = CompatRuntime.Report;
            int severe = 0, minor = 0;
            if (report.findings != null)
                foreach (CompatFinding finding in report.findings)
                {
                    if (finding == null) continue;
                    if (finding.severity == "S1") severe++;
                    else if (finding.severity == "S2") minor++;
                }
            if (report.scanStatus == "ok")
                status.text = severe > 0 ? string.Format(Loc("rlui_compat_status_found"), severe + minor) : Loc("rlui_compat_status_ok");
            else if (report.scanStatus == "not_run") status.text = Loc("rlui_compat_not_run");
            else status.text = Loc("rlui_compat_status_failed");
            AddRow(Loc("rlui_compat_scope"), new Color(1f, .82f, .25f));
            if (report.findings == null || report.findings.Length == 0) AddRow(Loc("rlui_compat_none"), Color.white);
            else
            {
                HashSet<string> shownText = new HashSet<string>(StringComparer.Ordinal);
                foreach (CompatFinding finding in report.findings)
                {
                    if (finding == null) continue;
                    string text = finding.message;
                    if (string.IsNullOrEmpty(text)) continue;
                    if (!shownText.Add(text)) continue;
                    AddRow(text, Color.white);
                }
            }
            AddRow(Loc("rlui_compat_privacy"), new Color(.7f, .7f, .7f));
            SetText(closeButton, Loc("rlui_compat_close"));
        }

        void RenderError()
        {
            TechnicalErrorRecord record = CompatRuntime.LastTechnicalError;
            if (record == null)
            {
                record = new TechnicalErrorRecord
                {
                    present = true,
                    classification = "self",
                    exceptionType = "unknown",
                    message = S1Flow.TechnicalError ?? "",
                    url = CompatRuntime.SelfSurveyUrl,
                    frames = new string[0],
                    mods = new string[0]
                };
            }
            header.text = Loc("rlui_compat_error_title");
            status.text = record.classification == "conflict" ? Loc("rlui_compat_error_conflict") : Loc("rlui_compat_error_self");
            if (!string.IsNullOrEmpty(record.primaryMod))
                AddRow(string.Format(Loc("rlui_compat_error_primary"), record.primaryMod), new Color(1f, .45f, .35f));
            if (!string.IsNullOrEmpty(record.exceptionType))
                AddRow(record.exceptionType + ": " + record.message, Color.white);
            if (record.frames != null)
            {
                int shown = 0;
                foreach (string frame in record.frames)
                {
                    if (shown >= 6) break;
                    AddRow(frame, new Color(.8f, .8f, .8f));
                    shown++;
                }
            }
            AddRow(Loc("rlui_compat_error_note"), new Color(1f, .82f, .25f));
            AddRow(Loc("rlui_compat_privacy"), new Color(.7f, .7f, .7f));
            surveyButton.gameObject.SetActive(true);
            SetText(surveyButton, Loc("rlui_compat_survey"));
            SetText(packButton, Loc("rlui_compat_pack"));
            SetText(closeButton, Loc("rlui_compat_close"));
        }

        void AddRow(string text, Color color)
        {
            GameObject row = new GameObject("Row", typeof(RectTransform), typeof(Text));
            row.transform.SetParent(content, false);
            Text label = row.GetComponent<Text>();
            label.font = font;
            label.fontSize = 18;
            label.color = color;
            label.alignment = TextAnchor.UpperLeft;
            label.supportRichText = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            label.text = text ?? "";
            LayoutElement element = row.AddComponent<LayoutElement>();
            element.minHeight = 24;
        }

        void OpenSurvey()
        {
            TechnicalErrorRecord record = CompatRuntime.LastTechnicalError;
            string url = record == null || string.IsNullOrEmpty(record.url) ? CompatRuntime.SelfSurveyUrl : record.url;
            try
            {
                Application.OpenURL(url);
                S1Flow.Trigger("compat.survey", "class=" + (record == null ? "self" : record.classification));
                ShowReminder(Loc("rlui_compat_reminder_survey"));
            }
            catch (Exception ex) { Log("open survey failed " + ex); ShowReminder(Loc("rlui_compat_survey_failed")); }
        }

        void PackLogs()
        {
            string error;
            string path = LogPackager.Pack(out error);
            if (!string.IsNullOrEmpty(path))
            {
                TechnicalErrorRecord record = CompatRuntime.LastTechnicalError;
                if (record != null)
                {
                    record.packedLog = path;
                    CompatRuntime.RecordTechnicalError(record);
                }
                S1Flow.Trigger("compat.pack", "path=" + path);
                ShowReminder(string.Format(Loc("rlui_compat_packed"), path));
            }
            else
            {
                S1Flow.Trigger("compat.pack_failed", "error=" + (error ?? "unknown"));
                ShowReminder(string.Format(Loc("rlui_compat_pack_failed"), error ?? "unknown"));
            }
        }

        void ShowReminder(string text)
        {
            reminder.gameObject.SetActive(true);
            reminder.text = text + "\n" + Loc("rlui_compat_reminder_tip");
        }

        void SetText(Button button, string label)
        {
            if (button == null) return;
            Text text = button.GetComponentInChildren<Text>(true);
            if (text != null) text.text = label;
        }

        void SetVisible(bool value)
        {
            visible = value;
            if (root != null) root.SetActive(value);
        }

        static string Loc(string key)
        {
            try { return LocalizeTextDataModel.instance.GetText(key); }
            catch { return key; }
        }

        static void Log(string message)
        {
            try { Harmony_Patch.LogWarning("[LobotomyRougeLike] COMPAT " + message); } catch { }
        }
    }
}

