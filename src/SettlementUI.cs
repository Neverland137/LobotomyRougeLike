using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace NewGameMode
{
    // Settlement prefab loader. The prefab owns layout; this class only supplies the documented data fields.
    public sealed class SettlementUI : MonoBehaviour
    {
        static SettlementUI current;
        AssetBundle bundle;
        Text title, seed, meta, lob, thoughts, memes, employees, equipment, damage, time;
        Button copy;
        Button advance;
        Coroutine entrance;
        float entranceSpeed = 1f;
        bool entranceCompleted;

        static void Guard(Action action) { try { action(); } catch (Exception ex) { S1Flow.Fail(ex); } }
        T Get<T>(string path) where T : Component
        {
            var node = transform.Find("Layout/" + path);
            var value = node == null ? null : node.GetComponent<T>();
            if (value == null) throw new IOException("Settlement UI missing " + path + " / " + typeof(T).Name);
            return value;
        }
        public static void Show()
        {
            Guard(() => {
                if (S1Flow.Run == null || !S1Flow.CanOpenResult) return;
                if (current == null) Load();
                S1Flow.SuppressNativeResult();
                current.gameObject.SetActive(true);
                current.entranceSpeed = 1f; current.entranceCompleted = false;
                string background = ResultBackground(S1Flow.Run.success, S1Flow.Run.special == null ? null : S1Flow.Run.special.route);
                current.SelectBackground(background);
                current.SetSummary(
                    LocalizeTextDataModel.instance.GetText(ResultTitleKey(background)),
                    S1Flow.Run.seed.ToString(),
                    StartSetupUI.GradeLabel(S1Flow.Run.VisibleDifficulty),
                    StartSetupUI.MinisterLabel(S1Flow.Run.ministerId),
                    (int)Math.Max(0f, S1Flow.Run.elapsedSeconds),
                    S1Flow.Run.FinalAward,
                    S1Flow.Run.totalWonderEarned,
                    MemeManager.instance == null ? 0 : MemeManager.instance.current_list.Count,
                    AgentManager.instance == null ? 0 : AgentManager.instance.GetAllAgentCount(),
                    EquipmentCount(),
                    S1Flow.Run.damage);
                current.PlayEntrance();
                S1Flow.Trigger("result.settlement_ui", "source=SettlementUI.SetSummary bundle=true background=" + background + " elapsed=" + (int)S1Flow.Run.elapsedSeconds + " seed=" + S1Flow.Run.seed);
            });
        }
        static string ResultBackground(bool success, string route)
        {
            if (!success) return "End_Lose";
            if (route == "hokma") return "End_Hokma";
            if (route == "binah") return "End_Binah";
            return "End_Geburah";
        }
        static string ResultTitleKey(string background)
        {
            if (background == "End_Hokma") return "rlui_result_hokma";
            if (background == "End_Binah") return "rlui_result_binah";
            if (background == "End_Geburah") return "rlui_result_geburah";
            return "rlui_result_failure";
        }
        void SelectBackground(string selected)
        {
            foreach (string name in new[] { "End_Lose", "End_Geburah", "End_Hokma", "End_Binah" })
            {
                var node = transform.Find("Layout/Artwork/" + name);
                if (node == null || node.GetComponent<Image>() == null) throw new IOException("Settlement background missing " + name);
                node.gameObject.SetActive(name == selected);
            }
        }
        public static void Hide() { if (current != null) { var view = current; PageTransition.Close(view.transform.Find("Layout").gameObject, () => { if (view != null) view.gameObject.SetActive(false); }); } }
        void OnAdvanceClicked()
        {
            if (!entranceCompleted)
            {
                entranceSpeed = 3f;
                S1Flow.Trigger("result.settlement_fast_forward", "source=settlement-click speed=3 entranceComplete=false");
                return;
            }
            S1Flow.Trigger("result.settlement_return", "source=settlement-click entranceComplete=true");
            var view = this; PageTransition.Close(transform.Find("Layout").gameObject, () => { if (view != null) view.gameObject.SetActive(false); S1Flow.ReturnPrefix(); });
        }
        void PlayEntrance()
        {
            if (entrance != null) StopCoroutine(entrance);
            HideEntranceItems();
            entrance = StartCoroutine(EntranceSequence());
        }
        GameObject[][] EntranceGroups()
        {
            return new[] {
                new[] { title.gameObject },
                new[] { seed.transform.parent.gameObject, meta.gameObject },
                new[] { Artwork("LOB"), lob.gameObject, Artwork("奇思"), thoughts.gameObject },
                new[] { Artwork("模因"), memes.gameObject, Artwork("员工"), employees.gameObject },
                new[] { Artwork("装备"), equipment.gameObject, Artwork("伤害"), damage.gameObject },
                new[] { time.gameObject }
            };
        }
        void HideEntranceItems()
        {
            // Hide everything except the selected End_* background before the
            // first group starts, otherwise later groups flash at full alpha.
            foreach (var group in EntranceGroups())
            {
                foreach (var item in group)
                {
                    if (item == null) continue;
                    var canvas = item.GetComponent<CanvasGroup>() ?? item.AddComponent<CanvasGroup>();
                    canvas.alpha = 0f;
                    canvas.blocksRaycasts = false;
                    canvas.interactable = false;
                }
            }
        }
        IEnumerator EntranceSequence()
        {
            var groups = EntranceGroups();
            foreach (var group in groups)
            {
                if (group.Length == 1 && System.Array.IndexOf(group, time.gameObject) >= 0) continue;
                yield return AnimateGroup(group, .8f, true);
                yield return WaitRealtime(.6f);
            }
            // Normal group spacing (.6s) plus the requested extra .6s before the clock.
            yield return WaitRealtime(.6f);
            yield return AnimateGroup(new[] { time.gameObject }, 1.2f, false);
            entranceCompleted = true;
            entrance = null;
        }
        IEnumerator WaitRealtime(float seconds)
        {
            float elapsed = 0f;
            while (elapsed < seconds) { elapsed += Time.unscaledDeltaTime * entranceSpeed; yield return null; }
        }
        GameObject Artwork(string token)
        {
            var art = transform.Find("Layout/Artwork");
            if (art != null) foreach (var child in art.GetComponentsInChildren<Transform>(true)) if (child.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0) return child.gameObject;
            return new GameObject("MissingSettlementArtwork_" + token);
        }
        IEnumerator AnimateGroup(GameObject[] items, float duration, bool moveUp)
        {
            var states = new List<AnimationState>();
            foreach (var item in items)
            {
                if (item == null) continue;
                var rect = item.GetComponent<RectTransform>(); if (rect == null) continue;
                var canvas = item.GetComponent<CanvasGroup>() ?? item.AddComponent<CanvasGroup>();
                states.Add(new AnimationState { rect = rect, canvas = canvas, start = rect.anchoredPosition, end = rect.anchoredPosition, height = moveUp ? 28f : 0f });
                canvas.alpha = 0f; canvas.blocksRaycasts = false; canvas.interactable = false;
            }
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime * entranceSpeed; float t = Mathf.Clamp01(elapsed / duration); float easeOut = 1f - (1f - t) * (1f - t);
                foreach (var state in states) { state.canvas.alpha = t; state.rect.anchoredPosition = state.start + Vector2.down * state.height * (1f - easeOut); }
                yield return null;
            }
            foreach (var state in states) { state.canvas.alpha = 1f; state.rect.anchoredPosition = state.end; state.canvas.blocksRaycasts = true; state.canvas.interactable = true; }
        }
        sealed class AnimationState
        {
            public RectTransform rect; public CanvasGroup canvas; public Vector2 start, end; public float height;
        }
        static int EquipmentCount()
        {
            if (InventoryModel.Instance == null) return 0;
            int count = 0;
            foreach (var item in InventoryModel.Instance.GetAllEquipmentList())
                if (item != null && S1Preset.IsOrdinaryEquipment(item.metaInfo)) count++;
            return count;
        }
        static void Load()
        {
            AssetBundle loaded = null; GameObject root = null;
            try
            {
                string path = Path.Combine(Harmony_Patch.path, "AssetsBundle/roguelike_settlement_ui");
                loaded = AssetBundle.LoadFromFile(path);
                if (loaded == null) throw new IOException("Cannot load roguelike_settlement_ui");
                var prefab = loaded.LoadAsset<GameObject>("Assets/RoguelikeUI/Prefabs/RoguelikeSettlementUI.prefab");
                if (prefab == null) throw new IOException("Missing RoguelikeSettlementUI prefab");
                root = Instantiate(prefab); root.name = "LobotomyRougeLike.SettlementUI"; root.SetActive(false);
                var canvas = root.GetComponent<Canvas>();
                if (canvas == null || root.GetComponent<GraphicRaycaster>() == null) throw new IOException("Settlement canvas components missing");
                canvas.sortingOrder = 31020;
                var view = root.AddComponent<SettlementUI>(); view.bundle = loaded;
                view.title = view.Get<Text>("Content/Title"); view.seed = view.Get<Text>("Content/Seed/Value"); view.Get<Text>("Content/Seed/Label").text = LocalizeTextDataModel.instance.GetText("rlui_result_seed"); view.copy = view.Get<Button>("Content/Seed/Copy");
                view.meta = view.Get<Text>("Content/Meta"); view.lob = view.Get<Text>("Content/Metrics/LOB"); view.thoughts = view.Get<Text>("Content/Metrics/Thoughts");
                view.memes = view.Get<Text>("Content/Metrics/Memes"); view.employees = view.Get<Text>("Content/Metrics/Employees"); view.equipment = view.Get<Text>("Content/Metrics/Equipment");
                view.damage = view.Get<Text>("Content/Metrics/Damage"); view.time = view.Get<Text>("Content/Time");
                view.copy.onClick.AddListener(() => Guard(() => GUIUtility.systemCopyBuffer = view.seed.text));
                var overlayObject = new GameObject("SettlementAdvanceOverlay", typeof(RectTransform), typeof(Image), typeof(Button));
                overlayObject.transform.SetParent(root.transform, false); overlayObject.transform.SetAsFirstSibling();
                var overlayRect = overlayObject.GetComponent<RectTransform>(); overlayRect.anchorMin = Vector2.zero; overlayRect.anchorMax = Vector2.one; overlayRect.offsetMin = Vector2.zero; overlayRect.offsetMax = Vector2.zero;
                var overlayImage = overlayObject.GetComponent<Image>(); overlayImage.color = new Color(0f, 0f, 0f, 0.001f); overlayImage.raycastTarget = true;
                view.advance = overlayObject.GetComponent<Button>(); view.advance.targetGraphic = overlayImage; view.advance.transition = Selectable.Transition.None; view.advance.onClick.AddListener(() => Guard(view.OnAdvanceClicked));
                PageTransition.BindButtons(root); PageTransition.Attach(root.transform.Find("Layout").gameObject);
                current = view; loaded = null;
            }
            catch { if (root != null) Destroy(root); throw; }
            finally { if (loaded != null) loaded.Unload(false); }
        }
        public void SetSummary(string titleValue, string seedValue, string difficultyValue, string ministerValue,
            int elapsedSeconds, int lobValue, int thoughtsValue, int memesValue, int employeesValue, int equipmentValue, int damageValue)
        {
            title.text = titleValue; seed.text = seedValue;
            meta.text = string.Format(LocalizeTextDataModel.instance.GetText("rlui_result_meta"), difficultyValue, ministerValue, S1Flow.Run.completedDays);
            lob.text = string.Format(LocalizeTextDataModel.instance.GetText("rlui_result_lob"), lobValue); thoughts.text = string.Format(LocalizeTextDataModel.instance.GetText("rlui_result_wonder"), thoughtsValue); memes.text = string.Format(LocalizeTextDataModel.instance.GetText("rlui_result_memes"), memesValue);
            employees.text = string.Format(LocalizeTextDataModel.instance.GetText("rlui_result_employees"), employeesValue); equipment.text = string.Format(LocalizeTextDataModel.instance.GetText("rlui_result_equipment"), equipmentValue); damage.text = string.Format(LocalizeTextDataModel.instance.GetText("rlui_result_damage"), damageValue);
            var span = TimeSpan.FromSeconds(Math.Max(0, elapsedSeconds));
            time.text = string.Format("{0:00}:{1:00}:{2:00}", (int)span.TotalHours, span.Minutes, span.Seconds);
        }
        void OnDestroy() { if (current == this) current = null; if (bundle != null) bundle.Unload(false); }
    }
}
