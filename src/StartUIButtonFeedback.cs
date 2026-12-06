using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace NewGameMode
{
    public sealed class StartUIButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
    {
        public enum PressSound { Confirm, Empty }
        public bool hoverSound = true, hoverScale = true, pressSound = true, pressScale = true;
        public PressSound pressSoundChoice = PressSound.Confirm;
        public float hoverSize = 1.12f, pressedSize = .9f, duration = .12f;
        Vector3 originalScale;
        Coroutine animation;
        bool hovering, pressed;
        Button button;

        void Awake() { originalScale = transform.localScale; button = GetComponent<Button>(); UIButtonSounds.Ensure(); }
        void OnDisable() { if (animation != null) StopCoroutine(animation); animation = null; transform.localScale = originalScale; hovering = pressed = false; }
        public void SetBaseScale(Vector3 scale) { originalScale = scale; if (!hovering && !pressed && animation == null) transform.localScale = scale; }
        bool Usable { get { return isActiveAndEnabled && (button == null || button.IsActive() && button.IsInteractable()); } }
        public void OnPointerEnter(PointerEventData e) { try { hovering = true; if (!Usable || pressed) return; if (hoverSound) UIButtonSounds.PlayHover(); if (hoverScale) Scale(originalScale * hoverSize); S1Flow.Trigger("ui.button.hover", "name=" + gameObject.name + " sound=" + hoverSound + " scale=" + hoverScale); } catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] button enter failed " + ex); } }
        public void OnPointerExit(PointerEventData e) { try { hovering = false; if (!pressed) Scale(originalScale); } catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] button exit failed " + ex); } }
        public void OnPointerDown(PointerEventData e) { try { if (!Usable || e.button != PointerEventData.InputButton.Left) return; pressed = true; if (pressSound) UIButtonSounds.PlayPress(pressSoundChoice); if (pressScale) Scale(originalScale * pressedSize); S1Flow.Trigger("ui.button.press", "name=" + gameObject.name + " sound=" + pressSound + " clip=" + pressSoundChoice + " scale=" + pressScale); } catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] button press failed " + ex); } }
        public void OnPointerUp(PointerEventData e) { try { if (e.button != PointerEventData.InputButton.Left) return; pressed = false; Scale(Usable && hovering && hoverScale ? originalScale * hoverSize : originalScale); } catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] button release failed " + ex); } }
        void Scale(Vector3 target) { if (!gameObject.activeInHierarchy) return; if (animation != null) StopCoroutine(animation); animation = StartCoroutine(Animate(target)); }
        IEnumerator Animate(Vector3 target) { Vector3 start = transform.localScale; float elapsed = 0f, time = Mathf.Max(.001f, duration); while (elapsed < time) { elapsed += Time.unscaledDeltaTime; float t = Mathf.Clamp01(elapsed / time); t = 1f - (1f - t) * (1f - t); transform.localScale = Vector3.Lerp(start, target, t); yield return null; } transform.localScale = target; animation = null; }
    }

    public sealed class UIButtonSounds : MonoBehaviour
    {
        static UIButtonSounds instance;
        AudioSource source;
        AudioClip hover, confirm, empty, furnaceFail, furnaceSuccess, furnaceGreat;
        public static void Ensure() { if (instance != null) return; var host = new GameObject("LobotomyRougeLike.UIButtonSounds"); DontDestroyOnLoad(host); instance = host.AddComponent<UIButtonSounds>(); }
        void Awake() { source = gameObject.AddComponent<AudioSource>(); source.playOnAwake = false; source.spatialBlend = 0f; StartCoroutine(LoadAll()); }
        IEnumerator LoadAll() { yield return Load("ButtonHover.wav", c => hover = c); yield return Load("ButtonConfirm.wav", c => confirm = c); yield return Load("ButtonEmpty.wav", c => empty = c); yield return Load("FurnaceFail.wav", c => furnaceFail = c); yield return Load("FurnaceSuccess.wav", c => furnaceSuccess = c); yield return Load("FurnaceGreat.wav", c => furnaceGreat = c); }
        IEnumerator Load(string name, Action<AudioClip> assign)
        {
            string path = Path.Combine(Harmony_Patch.path, "Audio/" + name);
            if (!File.Exists(path)) { Harmony_Patch.LogWarning("[LobotomyRougeLike] UI sound missing " + path); yield break; }
            WWW request = null; try { request = new WWW(new Uri(path).AbsoluteUri); } catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] UI sound load failed " + ex); yield break; }
            yield return request;
            if (request.error == null) assign(request.GetAudioClip(false, false, (UnityEngine.AudioType)20)); else Harmony_Patch.LogWarning("[LobotomyRougeLike] UI sound load failed " + request.error);
            request.Dispose();
        }
        public static void PlayHover() { Ensure(); if (instance.hover != null) instance.source.PlayOneShot(instance.hover); }
        public static void PlayPress(StartUIButtonFeedback.PressSound sound) { Ensure(); var clip = sound == StartUIButtonFeedback.PressSound.Empty ? instance.empty : instance.confirm; if (clip != null) instance.source.PlayOneShot(clip); }
        public static void PlayFurnace(string outcome)
        {
            Ensure();
            bool boom = string.Equals(outcome, "Boom", StringComparison.Ordinal);
            bool great = string.Equals(outcome, "GreatSuccess", StringComparison.Ordinal);
            var clip = boom ? instance.furnaceFail : great ? instance.furnaceGreat : instance.furnaceSuccess;
            if (clip != null) instance.source.PlayOneShot(clip);
            S1Flow.Trigger("furnace.sound", "outcome=" + outcome + " clip=" + (boom ? "FurnaceFail" : great ? "FurnaceGreat" : "FurnaceSuccess"));
        }
        void OnDestroy() { if (instance == this) instance = null; }
    }

    public sealed class ExitButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        Text[] labels;
        Coroutine transition;
        public float colorDuration = .18f;
        void Awake() { labels = GetComponentsInChildren<Text>(true); SetColor(Color.black); }
        void OnEnable() { SetColor(Color.black); }
        void OnDisable() { if (transition != null) StopCoroutine(transition); transition = null; SetColor(Color.black); }
        public void OnPointerEnter(PointerEventData e) { try { FadeTo(Color.white); S1Flow.Trigger("ui.exit.hover", "name=" + gameObject.name + " target=white"); } catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] exit hover failed " + ex); } }
        public void OnPointerExit(PointerEventData e) { try { FadeTo(Color.black); S1Flow.Trigger("ui.exit.leave", "name=" + gameObject.name + " target=black"); } catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] exit leave failed " + ex); } }
        void FadeTo(Color target) { if (!gameObject.activeInHierarchy) return; if (transition != null) StopCoroutine(transition); transition = StartCoroutine(Fade(target)); }
        IEnumerator Fade(Color target)
        {
            Color start = labels != null && labels.Length > 0 && labels[0] != null ? labels[0].color : Color.black;
            float elapsed = 0f, duration = Mathf.Max(.001f, colorDuration);
            while (elapsed < duration) { elapsed += Time.unscaledDeltaTime; SetColor(Color.Lerp(start, target, Mathf.Clamp01(elapsed / duration))); yield return null; }
            SetColor(target); transition = null;
        }
        void SetColor(Color color) { if (labels == null) return; foreach (var label in labels) if (label != null) label.color = color; }
    }

    public sealed class PageTransition : MonoBehaviour
    {
        public float openDuration = .18f, closeDuration = .15f;
        Vector3 originalScale;
        Coroutine animation;
        Action afterClose;
        bool closing;
        public bool IsClosing { get { return closing; } }
        void Awake() { originalScale = transform.localScale; }
        public void CaptureScale() { originalScale = transform.localScale; }
        void OnEnable() { try { closing = false; afterClose = null; if (animation != null) StopCoroutine(animation); transform.localScale = new Vector3(0f, 0f, originalScale.z); animation = StartCoroutine(Animate(originalScale, openDuration, null)); S1Flow.Trigger("ui.page.open", "name=" + gameObject.name + " source=enable"); } catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] page open failed " + ex); } }
        void OnDisable() { if (animation != null) StopCoroutine(animation); animation = null; transform.localScale = originalScale; var action = afterClose; afterClose = null; closing = false; if (action != null) try { action(); } catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] page close callback failed " + ex); } }
        public void Close(Action done)
        {
            if (closing) return;
            if (!gameObject.activeInHierarchy) { if (done != null) done(); return; }
            closing = true; afterClose = done; if (animation != null) StopCoroutine(animation); animation = StartCoroutine(Animate(new Vector3(0f, 0f, originalScale.z), closeDuration, CompleteClose));
        }
        public void Reopen() { if (!closing) return; closing = false; afterClose = null; if (animation != null) StopCoroutine(animation); animation = StartCoroutine(Animate(originalScale, openDuration, null)); }
        void CompleteClose() { var action = afterClose; afterClose = null; closing = false; S1Flow.Trigger("ui.page.close", "name=" + gameObject.name); if (action != null) action(); }
        IEnumerator Animate(Vector3 target, float duration, Action completed)
        {
            Vector3 start = transform.localScale; float elapsed = 0f, time = Mathf.Max(.001f, duration);
            while (elapsed < time)
            {
                elapsed += Time.unscaledDeltaTime; float t = Mathf.Clamp01(elapsed / time); t = 1f - (1f - t) * (1f - t);
                transform.localScale = Vector3.Lerp(start, target, t);
                yield return null;
            }
            transform.localScale = target; animation = null;
            if (completed != null) try { completed(); } catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] page transition failed " + ex); }
        }
        public static PageTransition Attach(GameObject page)
        {
            if (page == null) return null;
            var effect = page.GetComponent<PageTransition>() ?? page.AddComponent<PageTransition>();
            effect.enabled = true;
            // A prefab/previously-added component can carry a zero duration; that
            // makes the scale snap without a visible transition.
            if (effect.openDuration <= .01f) effect.openDuration = .18f;
            if (effect.closeDuration <= .01f) effect.closeDuration = .15f;
            var scale = page.transform.localScale;
            if (Mathf.Abs(scale.x) < .0001f && Mathf.Abs(scale.y) < .0001f)
            { page.transform.localScale = Vector3.one; effect.CaptureScale(); }
            S1Flow.Trigger("ui.page.transition", "name=" + page.name + " enabled=" + effect.enabled + " active=" + page.activeInHierarchy + " open=" + effect.openDuration + " scale=" + page.transform.localScale + " lossy=" + page.transform.lossyScale + " parent=" + (page.transform.parent == null ? "none" : page.transform.parent.name));
            return effect;
        }
        public static void PlayOpen(GameObject page) { if (page == null) return; var effect = Attach(page); effect.PlayOpen(); }
        public void PlayOpen()
        {
            if (!gameObject.activeInHierarchy) return;
            closing = false; afterClose = null;
            if (animation != null) StopCoroutine(animation);
            if (openDuration <= .01f) openDuration = .18f;
            transform.localScale = new Vector3(0f, 0f, originalScale.z);
            animation = StartCoroutine(Animate(originalScale, openDuration, null));
            S1Flow.Trigger("ui.page.open", "name=" + gameObject.name + " source=forced duration=" + openDuration + " scale=" + originalScale);
        }
        public static void Close(GameObject page, Action done) { if (page == null) { if (done != null) done(); return; } var effect = page.GetComponent<PageTransition>(); if (effect == null) { if (done != null) done(); } else effect.Close(done); }
        public static void BindButtons(GameObject root, bool hoverScale = true)
        {
            if (root == null) return;
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (button == null) continue;
                string name = button.gameObject.name;
                bool exit = name.IndexOf("exit", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("close", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("离开", StringComparison.Ordinal) >= 0;
                if (exit) { var old = button.GetComponent<StartUIButtonFeedback>(); if (old != null) Destroy(old); if (button.GetComponent<ExitButtonFeedback>() == null) button.gameObject.AddComponent<ExitButtonFeedback>(); }
                else { var feedback = button.GetComponent<StartUIButtonFeedback>() ?? button.gameObject.AddComponent<StartUIButtonFeedback>(); feedback.hoverScale = hoverScale; }
            }
        }
    }
}
