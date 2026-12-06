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


    [Serializable]
    public sealed class FurnaceState
    {
        public string phase = "idle", operation = "";
        public int spendWonder;
        public void Validate()
        {
            if (spendWonder < 0 || spendWonder > 300 ||
                (phase != "idle" && phase != "intent" && phase != "applying" && phase != "done" && phase != "error" && phase != "rollback") ||
                (operation != "" && operation != "reforge" && operation != "burn" && operation != "carve") ||
                (phase == "rollback" && string.IsNullOrEmpty(operation)))
                throw new InvalidOperationException("Invalid furnace state");
        }
    }

    public static class FurnaceRuntime
    {
        sealed class FurnaceInput
        {
            public string kind;
            public MemeModel meme;
            public AgentModel agent;
            public EquipmentModel equipment;
            public long Key { get { return meme != null ? meme.instanceId : agent != null ? agent.instanceId : equipment != null ? equipment.instanceId : 0; } }
            public string Name
            {
                get
                {
                    if (meme != null && meme.metaInfo != null) { string value; return meme.metaInfo.GetLocalizedText("name", out value) ? value : meme.metaInfo.id.ToString(); }
                    if (agent != null) return agent.GetUnitName();
                    return equipment != null && equipment.metaInfo != null ? equipment.metaInfo.Name : kind;
                }
            }
        }
        static AssetBundle bundle;
        static Scene scene;
        static bool sceneLoaded;
        static GameObject root;
        static bool loading;
        static int spend;
        static bool requested;
        static bool closing;
        static string category = "meme";
        static int page;
        static FurnaceInput mainInput, secondaryInput;
        static Outcome lastOutcome;
        static bool lastRollback;
        static string BundlePath()
        {
            string[] candidates = { Path.Combine(Harmony_Patch.path, "AssetsBundle/furnacescene.assetbundle"), Path.Combine(Harmony_Patch.path, "AssetsBundle/furnace_scene") };
            return candidates.FirstOrDefault(File.Exists);
        }
        public static bool IsAvailable { get { return BundlePath() != null; } }
        public static bool Requested { get { return requested; } }
        public static bool ViewOpen { get { return root != null; } }
        public static void Pump(bool visible)
        {
            if (!visible && !requested) { Close(); return; }
            if (root == null && !loading)
            {
                var path = BundlePath();
                if (path == null) return;
                bundle = AssetBundle.LoadFromFile(path); if (bundle == null) { requested = false; RogueOverlayPause.Exit("furnace"); S1Flow.Trigger("furnace.ui.error", "reason=bundle-load path=" + path); return; }
                var scenePath = bundle.GetAllScenePaths().FirstOrDefault();
                if (string.IsNullOrEmpty(scenePath))
                {
                    var prefab = bundle.LoadAllAssets<GameObject>().FirstOrDefault(g => g != null && (g.name == "FurnaceScene" || g.name.IndexOf("Furnace", StringComparison.OrdinalIgnoreCase) >= 0)) ?? bundle.LoadAllAssets<GameObject>().FirstOrDefault();
                    if (prefab == null) { requested = false; bundle.Unload(false); bundle = null; RogueOverlayPause.Exit("furnace"); S1Flow.Trigger("furnace.ui.error", "reason=scene-and-prefab-missing path=" + path); return; }
                    root = UnityEngine.Object.Instantiate(prefab); sceneLoaded = false; Bind(); PageTransition.BindButtons(root); DisableFurnaceHover(); PageTransition.Attach(root); PageTransition.PlayOpen(root); Render(); S1Flow.Trigger("furnace.ui.open", "prefab=" + prefab.name + " root=" + root.name); return;
                }
                sceneLoaded = true;
                loading = true; var op = SceneManager.LoadSceneAsync(scenePath, LoadSceneMode.Additive);
                op.completed += _ =>
                {
                    loading = false; scene = SceneManager.GetSceneByPath(scenePath); var roots = scene.GetRootGameObjects();
                    root = roots.FirstOrDefault(g => g != null && (g.name == "FurnaceScene" || g.name.IndexOf("Furnace", StringComparison.OrdinalIgnoreCase) >= 0)) ?? roots.FirstOrDefault();
                    if (root == null) { requested = false; RogueOverlayPause.Exit("furnace"); S1Flow.Trigger("furnace.ui.error", "reason=root-missing scene=" + scenePath); return; }
                    Bind(); PageTransition.BindButtons(root); DisableFurnaceHover(); PageTransition.Attach(root); PageTransition.PlayOpen(root); Render(); S1Flow.Trigger("furnace.ui.open", "scene=" + scenePath + " root=" + root.name);
                };
            }
            if (root != null) Render();
        }
        static Transform FindNamed(Transform node, string name)
        {
            if (node == null) return null;
            if (node.name == name) return node;
            foreach (Transform child in node) { var found = FindNamed(child, name); if (found != null) return found; }
            return null;
        }
        static Transform Find(string path)
        {
            if (root == null) return null;
            var direct = root.transform.Find(path); if (direct != null) return direct;
            string name = path.Split('/').Last();
            var exact = FindNamed(root.transform, name); if (exact != null) return exact;
            return root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith(name, StringComparison.Ordinal));
        }
        static void Bind()
        {
            if (root == null) return;
            Button("减少100奇思", () => Change(-100)); Button("减少25奇思", () => Change(-25)); Button("增加25奇思", () => Change(25)); Button("增加100奇思", () => Change(100));
            Button("离开Button", Close); var exit = FindButton(Find("离开Button")); if (exit != null) { var label = exit.GetComponentInChildren<Text>(true); if (label != null) label.text = LocalizeTextDataModel.instance.GetText("rlui_exit"); } Button("投入物列表翻页", NextPage); Button("熔炉区域", StartOperation);
            Button("主要投入物", () => { mainInput = null; Render(); }); Button("次要投入物", () => { secondaryInput = null; Render(); });
            Button("分类_模因", () => Select("meme")); Button("分类_武器", () => Select("weapon")); Button("分类_护甲", () => Select("armor")); Button("分类_员工", () => Select("employee"));
            HideEmployeeCategory();
        }
        static Button FindButton(Transform node) { return node == null ? null : (node.GetComponent<Button>() ?? node.GetComponentsInChildren<Button>(true).FirstOrDefault()); }
        static void DisableFurnaceHover() { var button = FindButton(Find("熔炉区域")); if (button != null) { var feedback = button.GetComponent<StartUIButtonFeedback>(); if (feedback != null) feedback.hoverScale = false; } }
        static void Button(string path, UnityEngine.Events.UnityAction action) { var t = Find(path); var b = FindButton(t); if (b == null) return; if (b.targetGraphic != null) b.targetGraphic.raycastTarget = true; foreach (var image in t.GetComponentsInChildren<Image>(true)) if (image.gameObject != b.gameObject) image.raycastTarget = false; b.onClick.RemoveAllListeners(); b.onClick.AddListener(action); }
        static void Change(int delta) { spend = Math.Max(0, Math.Min(300, spend + delta)); Render(); }
        static void Select(string value) { category = value; page = 0; Render(); }
        static int PageCount(int count, int capacity) { return capacity <= 0 ? 1 : Math.Max(1, (count + capacity - 1) / capacity); }
        static void NextPage() { page = (page + 1) % PageCount(Inputs().Count, Entries().Count); Render(); }
        static void SetText(string path, string value) { var t = Find(path); if (t != null) { var text = t.GetComponent<Text>(); if (text != null) text.text = value; } }
        static void SetSprite(Transform node, Sprite sprite) { if (node == null) return; var image = node.GetComponent<Image>(); if (image != null) image.sprite = sprite; }
        static List<Transform> Entries()
        {
            var grid = Find("投入物列表区域/投入物网格");
            Func<Transform, bool> isEntry = t => t != null && (t.name.StartsWith("投入物条目_") || t.name.IndexOf("投入物条目", StringComparison.Ordinal) >= 0 || t.name.StartsWith("条目_"));
            if (grid != null)
            {
                var direct = grid.Cast<Transform>().Where(isEntry).OrderBy(t => t.name).ToList();
                if (direct.Count > 0)
                {
                    var template = direct[0];
                    for (int i = direct.Count; i < 15; i++)
                    {
                        var clone = UnityEngine.Object.Instantiate(template.gameObject);
                        clone.name = "投入物条目_" + (i + 1).ToString("00"); clone.transform.SetParent(grid, false); clone.SetActive(true); PageTransition.BindButtons(clone); direct.Add(clone.transform);
                    }
                    return direct;
                }
            }
            return root == null ? new List<Transform>() : root.GetComponentsInChildren<Transform>(true).Where(isEntry).OrderBy(t => t.name).ToList();
        }
        static List<FurnaceInput> Inputs()
        {
            var result = new List<FurnaceInput>();
            if (category == "meme")
            {
                // 结局专属模因（剧情模因）不进入熔炉列表。
                if (MemeManager.instance != null) result.AddRange(MemeManager.instance.current_list.Where(m => m != null && m.metaInfo != null && !m.metaInfo.story_sp).Select(m => new FurnaceInput { kind = "meme", meme = m }));
            }
            else if (category == "employee")
            {
                // 员工投入已移除：燃烧改为“诅咒模因”+ 一件装备。
            }
            else
            {
                if (InventoryModel.Instance != null)
                {
                    var type = category == "weapon" ? EquipmentTypeInfo.EquipmentType.WEAPON : EquipmentTypeInfo.EquipmentType.ARMOR;
                    result.AddRange(InventoryModel.Instance.GetAllEquipmentList().Where(e => e != null && e.metaInfo != null && e.metaInfo.type == type && e.metaInfo.Grade == RiskLevel.ALEPH).Select(e => new FurnaceInput { kind = category, equipment = e }));
                }
            }
            return result.Where(i => !Selected(i)).ToList();
        }
        static bool Selected(FurnaceInput input)
        {
            if (input == null) return false;
            return (mainInput != null && mainInput.kind == input.kind && mainInput.Key == input.Key) || (secondaryInput != null && secondaryInput.kind == input.kind && secondaryInput.Key == input.Key);
        }
        static Sprite InputSprite(FurnaceInput input)
        {
            if (input == null) return null;
            if (input.meme != null) return null;
            if (input.agent != null)
            {
                if (input.agent.faceSprite != null) return input.agent.faceSprite;
                if (input.agent.spriteData != null)
                {
                    if (input.agent.spriteData.Armor != null)
                    {
                        var armor = input.agent.spriteData.Armor;
                        var sprite = armor.Body ?? armor.Coat_Back ?? armor.Coat_Left ?? armor.Coat_Right ?? input.agent.spriteData.FrontHair ?? input.agent.spriteData.Eye;
                        if (sprite != null) return sprite;
                    }
                    var fallback = input.agent.spriteData.FrontHair ?? input.agent.spriteData.Eye ?? input.agent.spriteData.Mouth;
                    if (fallback != null) return fallback;
                }
                return DeployUI.GetAgentGradeSprite(input.agent);
            }
            if (input.equipment == null || input.equipment.metaInfo == null) return null;
            try
            {
                if (input.equipment.metaInfo.type == EquipmentTypeInfo.EquipmentType.WEAPON)
                {
                    if (input.equipment.metaInfo.weaponClassType == WeaponClassType.FIST)
                    {
                        int id; if (int.TryParse(input.equipment.metaInfo.sprite, out id)) { var fist = WorkerSprite.WorkerSprite_WorkerSpriteManager.instance.GetFistSprite(id); return fist == null || fist.Length < 2 ? null : fist[1]; }
                    }
                    return ((WorkerSpriteManager)WorkerSpriteManager.instance).GetWeaponSprite_Mod(input.equipment.metaInfo.weaponClassType, new LobotomyBaseMod.KeyValuePairSS(EquipmentTypeInfo.GetLcId(input.equipment.metaInfo).packageId, input.equipment.metaInfo.sprite));
                }
                var armor = new WorkerSprite.WorkerSprite();
                ((WorkerSpriteManager)WorkerSpriteManager.instance).GetArmorData_Mod(new LobotomyBaseMod.LcId(EquipmentTypeInfo.GetLcId(input.equipment.metaInfo).packageId, input.equipment.metaInfo.armorId), ref armor);
                return armor.Armor == null ? null : (armor.Armor.Body ?? armor.Armor.Coat_Back ?? armor.Armor.Coat_Left ?? armor.Armor.Coat_Right);
            }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] furnace input sprite failed " + ex.Message); return null; }
        }
        static void ApplyInputVisual(Transform node, FurnaceInput input)
        {
            if (node == null) return;
            MemeVisualRuntime.HideSpine(node);
            var imageNode = FindNamed(node, "Icon") ?? FindNamed(node, "Image") ?? node;
            if (input != null && input.agent != null)
            {
                ApplyEmployeeVisual(imageNode, input.agent);
                var employeeText = FindNamed(node, "Text") ?? FindNamed(node, "Name"); var employeeLabel = employeeText == null ? null : employeeText.GetComponent<Text>(); if (employeeLabel != null) employeeLabel.text = input.Name;
                return;
            }
            var image = imageNode.GetComponent<Image>() ?? imageNode.GetComponentsInChildren<Image>(true).FirstOrDefault();
            if (image != null) { image.sprite = InputSprite(input); image.enabled = image.sprite != null; image.preserveAspect = true; image.raycastTarget = false; }
            var text = FindNamed(node, "Text") ?? FindNamed(node, "Name"); var label = text == null ? null : text.GetComponent<Text>(); if (label != null) label.text = input == null ? "" : input.Name;
        }
        static string InputTooltip(FurnaceInput input)
        {
            if (input == null) return "";
            string body = "";
            if (input.meme != null && input.meme.metaInfo != null)
            {
                string meta = string.Empty;
                input.meme.metaInfo.GetLocalizedText("desc", out meta);
                input.meme.metaInfo.GetLocalizedText("special_desc", out body);
                // 等级/流派行放在效果描述上方。
                if (!string.IsNullOrEmpty(meta)) body = meta + "\n" + body;
            }
            else if (input.equipment != null && input.equipment.metaInfo != null)
            {
                body = input.equipment.metaInfo.SpecialDesc;
            }
            else if (input.agent != null)
            {
                body = "员工";
            }
            if (input.equipment != null && input.equipment.owner != null)
            {
                var owner = input.equipment.owner;
                var agentOwner = owner as AgentModel;
                var sefira = agentOwner == null ? null : agentOwner.GetCurrentSefira();
                body += "\n" + LocalizeTextDataModel.instance.GetText("rlui_furnace_holder") + " " + LocalizedDepartmentName(sefira) + " " + owner.GetUnitName();
            }
            return string.IsNullOrEmpty(body) ? input.Name : input.Name + "\n" + body;
        }
        static string LocalizedDepartmentName(Sefira sefira)
        {
            string code = sefira == null || sefira.name == null ? "" : sefira.name.ToLowerInvariant();
            string key;
            switch (code)
            {
                case "malkut": case "malkuth": key = "Malkut@Name"; break;
                case "yesod": key = "Yesod@Name"; break;
                case "netzach": key = "Netzach@Name"; break;
                case "hod": key = "Hod@Name"; break;
                case "tiphereth": case "tiphereth1": case "tiphereth2": case "terripth": case "terripth1": case "terripth2": key = "Tiphereth1@Name"; break;
                case "chesed": key = "Chesed@Name"; break;
                case "geburah": case "gebura": key = "Geburah@Name"; break;
                case "hokma": case "chokhmah": key = "Chokhmah@Name"; break;
                case "binah": key = "Binah@Name"; break;
                default: return LocalizeTextDataModel.instance.GetText("rlui_unknown_department");
            }
            string localized = LocalizeTextDataModel.instance.GetText(key);
            return string.IsNullOrEmpty(localized) || localized == key ? LocalizeTextDataModel.instance.GetText("rlui_unknown_department") : localized;
        }
        static void ApplyTooltip(Transform node, FurnaceInput input)
        {
            if (node == null) return;
            var button = FindButton(node);
            var target = button == null ? node.gameObject : button.gameObject;
            var tooltip = target.GetComponent<TooltipMouseOver>() ?? target.AddComponent<TooltipMouseOver>();
            tooltip.viewDefaultDesc = false;
            tooltip.SetDynamicTooltip(InputTooltip(input));
        }
        static void ApplyEmployeeVisual(Transform imageNode, AgentModel agent)
        {
            if (imageNode == null) return;
            var image = imageNode.GetComponent<Image>() ?? imageNode.GetComponentsInChildren<Image>(true).FirstOrDefault();
            if (agent != null && TryApplyOriginalEmployeePortrait(imageNode, agent))
            {
                if (image != null) { image.sprite = null; image.enabled = false; }
                for (int i = 0; i < 8; i++) { var old = imageNode.Find("EmployeeLayer_" + i); if (old != null) old.gameObject.SetActive(false); }
                return;
            }
            var face = agent == null ? null : agent.faceSprite;
            if (image != null) { image.sprite = face; image.enabled = face != null; image.preserveAspect = true; }
            var data = agent == null ? null : agent.spriteData;
            var layers = data == null ? new Sprite[0] : new[] { data.Armor == null ? null : data.Armor.Body, data.Armor == null ? null : data.Armor.Coat_Back, data.Armor == null ? null : data.Armor.Coat_Left, data.Armor == null ? null : data.Armor.Coat_Right, data.FrontHair, data.RearHair, data.Eye, data.Mouth };
            for (int i = 0; i < layers.Length; i++)
            {
                string name = "EmployeeLayer_" + i; var child = imageNode.Find(name); var sprite = layers[i];
                if (sprite == null) { if (child != null) child.gameObject.SetActive(false); continue; }
                if (child == null) { var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(imageNode, false); child = go.transform; var rect = go.GetComponent<RectTransform>(); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero; }
                var layer = child.GetComponent<Image>(); layer.sprite = sprite; layer.preserveAspect = true; layer.enabled = true; child.gameObject.SetActive(true);
            }
        }
        static bool TryApplyOriginalEmployeePortrait(Transform imageNode, AgentModel agent)
        {
            try
            {
                var holder = imageNode.Find("EmployeePortrait");
                var setter = holder == null ? null : holder.GetComponent<WorkerPortraitSetter>();
                if (setter == null)
                {
                    var prefab = Prefab.LoadPrefab("UIComponent/Inventory/InventoryAgentSlot");
                    setter = prefab == null ? null : prefab.GetComponentInChildren<WorkerPortraitSetter>(true);
                    if (setter == null) { if (prefab != null) UnityEngine.Object.Destroy(prefab); return false; }
                    var portrait = setter.gameObject; portrait.name = "EmployeePortrait"; portrait.transform.SetParent(imageNode, false);
                    if (prefab != portrait) UnityEngine.Object.Destroy(prefab);
                    var rect = portrait.GetComponent<RectTransform>(); if (rect != null) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero; }
                    portrait.transform.localScale = Vector3.one * .35f; portrait.SetActive(true); portrait.SendMessage("Start", SendMessageOptions.DontRequireReceiver);
                }
                setter.SetWorker(agent); setter.gameObject.SetActive(true); return true;
            }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] original employee portrait failed " + ex.Message); return false; }
        }
        static void SelectInput(FurnaceInput input)
        {
            if (input == null) return;
            if (mainInput != null && mainInput.Key == input.Key) return;
            if (secondaryInput != null && secondaryInput.Key == input.Key) return;
            if (input.kind == "meme")
            {
                if (mainInput == null || mainInput.kind != "meme") { if (mainInput != null && secondaryInput == null) secondaryInput = mainInput; mainInput = input; }
                else secondaryInput = input;
            }
            else secondaryInput = input;
            Render();
        }
        static void RenderItems()
        {
            var entries = Entries(); var inputs = Inputs();
            page = Math.Min(Math.Max(0, page), PageCount(inputs.Count, entries.Count) - 1);
            int offset = page * entries.Count;
            for (int i = 0; i < entries.Count; i++)
            {
                var node = entries[i]; var index = offset + i; var input = index < inputs.Count ? inputs[index] : null; node.gameObject.SetActive(input != null);
                if (input == null) continue;
                if (input.meme != null) MemeVisualRuntime.Apply(node, input.meme.metaInfo, "Icon"); else ApplyInputVisual(node, input);
                ApplyTooltip(node, input);
                var button = FindButton(node); if (button != null) { button.onClick.RemoveAllListeners(); var selected = input; button.onClick.AddListener(() => SelectInput(selected)); }
            }
            var mainContainer = Find("主要投入物"); var secondaryContainer = Find("次要投入物");
            var mainNode = Find("主要投入物/MainInputIcon") ?? mainContainer;
            var secondaryNode = Find("次要投入物/SecondaryInputIcon") ?? secondaryContainer;
            MemeVisualRuntime.HideSpine(mainContainer); MemeVisualRuntime.HideSpine(secondaryContainer);
            if (mainInput != null && mainInput.meme != null) MemeVisualRuntime.Apply(mainNode, mainInput.meme.metaInfo, "Image"); else ApplyInputVisual(mainNode, mainInput);
            if (secondaryInput != null && secondaryInput.meme != null) MemeVisualRuntime.Apply(secondaryNode, secondaryInput.meme.metaInfo, "Image"); else ApplyInputVisual(secondaryNode, secondaryInput);
            ApplyTooltip(mainContainer, mainInput); ApplyTooltip(secondaryContainer, secondaryInput);
            HideEmployeeCategory();
            S1Flow.Trigger("furnace.ui.items", "category=" + category + " candidates=" + inputs.Count + " entries=" + entries.Count + " page=" + page + " main=" + (mainInput == null ? "empty" : mainInput.kind) + " secondary=" + (secondaryInput == null ? "empty" : secondaryInput.kind));
        }
        static void HideEmployeeCategory()
        {
            var closed = Find("分类_员工"); var opened = Find("展开分类_员工");
            if (closed != null) closed.gameObject.SetActive(false);
            if (opened != null) opened.gameObject.SetActive(false);
        }
        static void Render()
        {
            if (root == null) return;
            double boom, success, great;
            string operation = mainInput != null && mainInput.meme != null && mainInput.meme.metaInfo.curse ? "burn" : secondaryInput != null && secondaryInput.equipment != null ? "carve" : "reforge";
            int grade = mainInput != null && mainInput.meme != null ? mainInput.meme.metaInfo.grade : 0;
            Probabilities(spend, operation, grade, out boom, out success, out great);
            SetText("熔炉区域/奇思数量", spend.ToString()); SetText("结果概率/大成功概率", (great * 100).ToString("0") + "%"); SetText("结果概率/成功概率", (success * 100).ToString("0") + "%"); SetText("结果概率/炸炉概率", (boom * 100).ToString("0") + "%");
            foreach (var name in new[] { "模因", "武器", "护甲", "员工" }) { var closed = Find("分类_" + name); var opened = Find("展开分类_" + name); bool active = (name == "模因" && category == "meme") || (name == "武器" && category == "weapon") || (name == "护甲" && category == "armor") || (name == "员工" && category == "employee"); if (closed != null) closed.gameObject.SetActive(!active); if (opened != null) opened.gameObject.SetActive(active); }
            RenderItems();
        }
        static MemeModel NewResult(HashSet<int> before)
        {
            return MemeManager.instance == null ? null : MemeManager.instance.current_list.FirstOrDefault(m => m != null && m.metaInfo != null && !before.Contains(m.instanceId));
        }
        static bool CarveWithEquipment(RogueRun run, MemeModel target, EquipmentModel equipment, int wonder)
        {
            if (run == null || target == null || equipment == null || target.metaInfo.curse || target.metaInfo.grade < 1 || target.metaInfo.grade > 2 || wonder < 0 || wonder > 300 || !WonderModel.instance.EnoughCheck(wonder)) return false;
            int nextGrade = target.metaInfo.grade + 1;
            var pool = MemeManager.instance.all_dic.Values.Where(m => m.grade == nextGrade && !m.story_sp && !m.curse && !m.boss && (m.duplicate || !MemeManager.instance.current_list.Any(x => x.metaInfo.id == m.id))).OrderBy(m => m.id).ToList();
            if (pool.Count == 0) return false;
            var bonuses = SnapshotFusionBonuses();
            var before = new HashSet<int>(MemeManager.instance.current_list.Where(m => m != null).Select(m => m.instanceId));
            run.furnace.operation = "carve"; run.furnace.spendWonder = wonder; run.furnace.phase = "intent"; S1Flow.SaveDayLoopChanges();
            int money = WonderModel.instance.money; bool removed = false;
            try
            {
                run.furnace.phase = "applying"; if (!WonderModel.instance.Pay(wonder)) throw new InvalidOperationException("Furnace balance changed");
                if (!MemeManager.instance.TryRemoveMemeInstance(target.instanceId)) throw new InvalidOperationException("Furnace target removal failed");
                removed = true;
                var outcome = Roll(wonder, "carve", target.metaInfo.grade);
                if (outcome != Outcome.Boom)
                {
                    if (MemeManager.instance.CreateMemeModel(MissingMemeRuntime.WeightedMemePick(pool.Select(m => m.id).ToList())) == null) throw new InvalidOperationException("Furnace equipment result creation failed");
                }
                ReleaseEquipmentOwner(equipment);
                InventoryModel.Instance.RemoveEquipment(equipment);
                ApplyFusionBonuses(bonuses);
                run.furnace.phase = "done"; S1Flow.SaveDayLoopChanges(); S1Flow.Trigger("furnace.carve.equipment", "outcome=" + outcome + " spend=" + wonder + " target=" + target.metaInfo.id + " equipment=" + equipment.instanceId); return true;
            }
            catch (Exception ex)
            {
                Harmony_Patch.LogError("[LobotomyRougeLike] furnace carve-equipment rollback " + ex);
                RemoveCreatedMemes(before);
                if (WonderModel.instance.money < money) WonderModel.instance.RefundExact(money - WonderModel.instance.money);
                if (removed && !MemeManager.instance.current_list.Any(m => m.instanceId == target.instanceId)) MemeManager.instance.CreateMemeModelExact(target.metaInfo.id);
                run.furnace.phase = "rollback"; S1Flow.SaveDayLoopChanges();
                S1Flow.Trigger("furnace.rollback", "operation=carve reason=" + ex.GetType().Name + " target=" + target.metaInfo.id + " equipment=" + equipment.instanceId + " refunded=" + (WonderModel.instance.money - (money - wonder)));
                VerifyFurnaceRollback("carve-equipment", before.Count, money);
                return false;
            }
        }
        static void ReleaseEquipmentOwner(EquipmentModel equipment)
        {
            if (equipment == null || equipment.owner == null || equipment.metaInfo == null) return;
            if (equipment.metaInfo.type == EquipmentTypeInfo.EquipmentType.WEAPON) equipment.owner.ReleaseWeaponV2();
            else if (equipment.metaInfo.type == EquipmentTypeInfo.EquipmentType.ARMOR) equipment.owner.ReleaseArmor();
        }
        static void RemoveCreatedMemes(HashSet<int> before)
        {
            if (before == null || MemeManager.instance == null) return;
            foreach (var meme in MemeManager.instance.current_list.Where(m => m != null && !before.Contains(m.instanceId)).ToList())
                MemeManager.instance.TryRemoveMemeInstance(meme.instanceId);
        }
        static void VerifyFurnaceRollback(string operation, int memesBefore, int wonderBefore)
        {
            int memesNow = MemeManager.instance == null ? -1 : MemeManager.instance.current_list.Count;
            int wonderNow = WonderModel.instance == null ? -1 : WonderModel.instance.money;
            bool ok = (memesBefore < 0 || memesNow == memesBefore) && (wonderBefore < 0 || wonderNow == wonderBefore);
            string detail = "operation=" + operation + " memes=" + memesNow + "/" + memesBefore + " wonder=" + wonderNow + "/" + wonderBefore + " ok=" + ok;
            S1Flow.Trigger("furnace.rollback.verify", detail);
            if (!ok) Harmony_Patch.LogError("[LobotomyRougeLike] FURNACE_ROLLBACK_INVARIANT " + detail);
        }
        static void StartOperation()
        {
            try
            {
                if (S1Flow.Run == null || mainInput == null || mainInput.meme == null) { S1Flow.Trigger("furnace.intent.rejected", "reason=main-meme-required"); return; }
                var before = new HashSet<int>(MemeManager.instance.current_list.Where(m => m != null).Select(m => m.instanceId));
                bool applied;
                if (mainInput.meme.metaInfo.curse)
                {
                    // 燃烧：一个诅咒模因 + 一件装备（员工投入已移除）。
                    if (secondaryInput == null || secondaryInput.equipment == null)
                    { S1Flow.Trigger("furnace.intent.rejected", "reason=burn-equipment-required"); return; }
                    applied = DeleteCurse(S1Flow.Run, mainInput.meme, secondaryInput.equipment, spend);
                    if (!applied)
                    {
                        mainInput = null; secondaryInput = null; Render();
                        S1Flow.Trigger("furnace.rollback.pop", "operation=burn reason=no-result");
                        return;
                    }
                }
                else if (secondaryInput != null && secondaryInput.meme != null && secondaryInput.meme.metaInfo.curse)
                { S1Flow.Trigger("furnace.intent.rejected", "reason=curse-secondary-forbidden"); return; }
                else if (secondaryInput == null)
                    applied = Reforge(S1Flow.Run, mainInput.meme, spend);
                else if (secondaryInput.meme != null)
                    applied = Carve(S1Flow.Run, mainInput.meme, secondaryInput.meme, spend);
                else if (secondaryInput.equipment != null)
                {
                    if (secondaryInput.equipment.metaInfo == null || secondaryInput.equipment.metaInfo.Grade != RiskLevel.ALEPH)
                    { S1Flow.Trigger("furnace.intent.rejected", "reason=carve-requires-aleph-equipment"); return; }
                    applied = CarveWithEquipment(S1Flow.Run, mainInput.meme, secondaryInput.equipment, spend);
                }
                else
                    applied = false;
                if (!applied && lastRollback)
                {
                    mainInput = null; secondaryInput = null; Render();
                    S1Flow.Trigger("furnace.rollback.pop", "operation=auto reason=no-result");
                    return;
                }
                if (applied) mainInput = NewResult(before) == null ? null : new FurnaceInput { kind = "meme", meme = NewResult(before) };
                secondaryInput = null; Render();
                if (applied) UIButtonSounds.PlayFurnace(lastOutcome.ToString());
                S1Flow.Trigger("furnace.ui.result", "applied=" + applied + " outcome=" + lastOutcome + " main=" + (mainInput == null || mainInput.meme == null ? 0 : mainInput.meme.metaInfo.id));
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] furnace start failed " + ex); S1Flow.Trigger("furnace.ui.error", "reason=start-operation"); }
        }
        public static void Close()
        { requested = false; if (root == null || closing) { RogueOverlayPause.Exit("furnace"); return; } closing = true; PageTransition.Close(root, () => { var old = root; if (sceneLoaded && scene.IsValid()) SceneManager.UnloadSceneAsync(scene); else if (old != null) UnityEngine.Object.Destroy(old); root = null; loading = false; sceneLoaded = false; closing = false; mainInput = secondaryInput = null; if (bundle != null) { bundle.Unload(false); bundle = null; } RogueOverlayPause.Exit("furnace"); }); }
        public static void Open() { if (closing || requested) return; RogueOverlayPause.Enter("furnace"); spend = 0; page = 0; mainInput = secondaryInput = null; requested = true; Pump(true); }

        public enum Outcome { Boom, Success, GreatSuccess }
        public static Outcome Roll(int wonder)
        { return Roll(wonder, "burn", 0); }
        public static Outcome Roll(int wonder, string operation, int grade)
        {
            double boom, success, great; Probabilities(wonder, operation, grade, out boom, out success, out great);
            S1Flow.Trigger("tune.furnace", "operation=" + operation + " grade=" + grade + " wonder=" + wonder + " boom=" + boom + " great=" + great);
            if (DifficultyRules.Current > 0) S1Flow.Trigger("difficulty.furnace", "level=" + (DifficultyRules.Current + 1) + " operation=" + operation + " grade=" + grade + " wonder=" + wonder + " boom=" + boom + " success=" + success + " great=" + great);
            double draw = Harmony_Patch.customRandom.NextFloat();
            lastOutcome = draw < boom ? Outcome.Boom : draw < boom + success ? Outcome.Success : Outcome.GreatSuccess;
            return lastOutcome;
        }
        public static bool Reforge(RogueRun run, MemeModel target, int spend)
        {
            if (run == null || !run.attemptInProgress || target == null || target.metaInfo.curse || spend < 0 || spend > 300 || !WonderModel.instance.EnoughCheck(spend) || !MemeManager.instance.current_list.Contains(target)) return false;
            var pool = MemeManager.instance.all_dic.Values.Where(m => m.grade == target.metaInfo.grade && !m.story_sp && !m.curse && !m.boss && (m.duplicate || !MemeManager.instance.current_list.Any(x => x.metaInfo.id == m.id)) && m.id != target.metaInfo.id).OrderBy(m => m.id).ToList();
            if (pool.Count == 0) return false;
            lastRollback = false;
            var before = new HashSet<int>(MemeManager.instance.current_list.Where(m => m != null).Select(m => m.instanceId));
            run.furnace.operation = "reforge"; run.furnace.spendWonder = spend; run.furnace.phase = "intent"; S1Flow.SaveDayLoopChanges();
            int money = WonderModel.instance.money; bool removed = false;
            try
            {
                run.furnace.phase = "applying"; if (!WonderModel.instance.Pay(spend)) throw new InvalidOperationException("Furnace balance changed"); removed = MemeManager.instance.TryRemoveMemeInstance(target.instanceId); if (!removed) throw new InvalidOperationException("Furnace target removal failed");
                Outcome outcome = Roll(spend, "reforge", target.metaInfo.grade); if (outcome != Outcome.Boom) { int count = outcome == Outcome.GreatSuccess ? 2 : 1; for (int i = 0; i < count; i++) { int id = MissingMemeRuntime.WeightedMemePick(pool.Select(m => m.id).ToList()); var info = pool.First(m => m.id == id); if (MemeManager.instance.CreateMemeModel(info.id) == null) throw new InvalidOperationException("Furnace result creation failed"); pool.Remove(info); if (pool.Count == 0 && i + 1 < count) throw new InvalidOperationException("Furnace result pool exhausted"); } }
                run.furnace.phase = "done"; S1Flow.SaveDayLoopChanges(); S1Flow.Trigger("furnace.reforge", "outcome=" + outcome + " spend=" + spend + " target=" + target.metaInfo.id); return true;
            }
            catch (Exception ex)
            {
                lastRollback = true;
                RemoveCreatedMemes(before);
                if (WonderModel.instance.money < money) WonderModel.instance.RefundExact(money - WonderModel.instance.money);
                if (removed && !MemeManager.instance.current_list.Any(m => m.instanceId == target.instanceId)) MemeManager.instance.CreateMemeModelExact(target.metaInfo.id);
                run.furnace.phase = "rollback"; S1Flow.SaveDayLoopChanges();
                S1Flow.Trigger("furnace.rollback", "operation=reforge reason=" + ex.GetType().Name + " target=" + target.metaInfo.id);
                VerifyFurnaceRollback("reforge", before.Count, money);
                return false;
            }
        }
        static bool[] SnapshotFusionBonuses()
        { return new[] { MissingMemeRuntime.Has(505), MissingMemeRuntime.Has(10044), MissingMemeRuntime.Has(10045) }; }
        static void ApplyFusionBonuses(bool[] bonuses)
        {
            if (bonuses[0] && Harmony_Patch.customRandom.NextFloat() < .99f) AddBonus(1);
            if (bonuses[1] && Harmony_Patch.customRandom.NextFloat() < .30f) AddBonus(1);
            bool gradeFourAvailable = MemeManager.instance.all_dic.Values.Any(m => m.grade == 4 && !m.story_sp && !m.curse && !m.boss && (m.duplicate || !MemeManager.instance.current_list.Any(x => x.metaInfo.id == m.id)));
            if (bonuses[2] && gradeFourAvailable && Harmony_Patch.customRandom.NextFloat() < .01f) AddBonus(4);
            S1Flow.Trigger("meme.furnace_bonus", "allIn=" + bonuses[0] + " steady=" + bonuses[1] + " gradeFourPool=" + gradeFourAvailable);
        }
        static bool DeleteCurse(RogueRun run, MemeModel curse, EquipmentModel equipment, int spend)
        {
            if (run == null || !run.attemptInProgress || curse == null || curse.metaInfo == null || !curse.metaInfo.curse || spend < 0 || spend > 300 || !WonderModel.instance.EnoughCheck(spend)) return false;
            int grade = curse.metaInfo.grade;
            var upgraded = MemeManager.instance.all_dic.Values.Where(m => m.curse && m.grade == grade + 1 && (m.duplicate || !MemeManager.instance.current_list.Any(x => x.metaInfo.id == m.id))).OrderBy(m => m.id).ToList();
            var gradeOne = MemeManager.instance.all_dic.Values.Where(m => m.grade == 1 && !m.curse && !m.story_sp && !m.boss && (m.duplicate || !MemeManager.instance.current_list.Any(x => x.metaInfo.id == m.id))).OrderBy(m => m.id).ToList();
            lastRollback = false;
            var before = new HashSet<int>(MemeManager.instance.current_list.Where(m => m != null).Select(m => m.instanceId));
            run.furnace.operation = "burn"; run.furnace.spendWonder = spend; run.furnace.phase = "intent"; S1Flow.SaveDayLoopChanges();
            int money = WonderModel.instance.money; bool removed = false; MemeModel created = null;
            try
            {
                run.furnace.phase = "applying"; if (!WonderModel.instance.Pay(spend)) throw new InvalidOperationException("Furnace balance changed");
                removed = MemeManager.instance.TryRemoveMemeInstance(curse.instanceId); if (!removed) throw new InvalidOperationException("Furnace curse removal failed");
                Outcome outcome = Roll(spend, "burn", grade);
                if (outcome == Outcome.Boom)
                {
                    if (upgraded.Count == 0) return RollbackCurse(run, curse, equipment, spend, money, removed, null, "no-upgraded-curse", before);
                    var id = upgraded[Harmony_Patch.customRandom.NextInt(0, upgraded.Count)].id;
                    created = MemeManager.instance.CreateMemeModelExact(id);
                    if (created == null) return RollbackCurse(run, curse, equipment, spend, money, removed, null, "upgraded-creation-failed", before);
                }
                else if (outcome == Outcome.GreatSuccess)
                {
                    if (gradeOne.Count == 0) return RollbackCurse(run, curse, equipment, spend, money, removed, null, "no-grade-one-meme", before);
                    var id = MissingMemeRuntime.WeightedMemePick(gradeOne.Select(m => m.id).ToList());
                    created = MemeManager.instance.CreateMemeModelExact(id);
                    if (created == null) return RollbackCurse(run, curse, equipment, spend, money, removed, null, "great-result-creation-failed", before);
                }
                if (equipment != null && outcome != Outcome.GreatSuccess)
                {
                    // 燃烧成功/炸炉都会消耗并破坏投入的装备；大成功保留装备。
                    ReleaseEquipmentOwner(equipment);
                    InventoryModel.Instance.RemoveEquipment(equipment);
                }
                run.furnace.phase = "done"; S1Flow.SaveDayLoopChanges(); S1Flow.Trigger("furnace.burn", "outcome=" + outcome + " spend=" + spend + " curse=" + curse.metaInfo.id + " equipment=" + (equipment == null ? 0 : equipment.instanceId) + " created=" + (created == null ? 0 : created.metaInfo.id)); return true;
            }
            catch (Exception ex)
            {
                return RollbackCurse(run, curse, equipment, spend, money, removed, created, ex.GetType().Name, before);
            }
        }
        static bool RollbackCurse(RogueRun run, MemeModel curse, EquipmentModel equipment, int spend, int money, bool removed, MemeModel created, string reason, HashSet<int> before)
        {
            RemoveCreatedMemes(before);
            if (created != null && MemeManager.instance.current_list.Any(m => m.instanceId == created.instanceId))
                MemeManager.instance.TryRemoveMemeInstance(created.instanceId);
            if (removed && (curse == null || !MemeManager.instance.current_list.Any(m => m.instanceId == curse.instanceId))) MemeManager.instance.CreateMemeModelExact(curse.metaInfo.id);
            int wonderBefore = WonderModel.instance.money;
            if (WonderModel.instance.money < money) WonderModel.instance.RefundExact(money - WonderModel.instance.money);
            int refunded = WonderModel.instance.money - wonderBefore;
            lastRollback = true;
            run.furnace.phase = "rollback"; S1Flow.SaveDayLoopChanges();
            S1Flow.Trigger("furnace.rollback", "operation=burn reason=" + reason + " curse=" + (curse == null ? 0 : curse.metaInfo.id) + " equipment=" + (equipment == null ? 0 : equipment.instanceId) + " refunded=" + refunded);
            VerifyFurnaceRollback("burn", before == null ? -1 : before.Count, money);
            return false;
        }
        static void AddBonus(int grade)
        {
            var pool = MemeManager.instance.all_dic.Values.Where(m => m.grade == grade && !m.story_sp && !m.curse && !m.boss && (m.duplicate || !MemeManager.instance.current_list.Any(x => x.metaInfo.id == m.id))).OrderBy(m => m.id).ToList();
            if (pool.Count == 0) return;
            if (MemeManager.instance.CreateMemeModel(MissingMemeRuntime.WeightedMemePick(pool.Select(m => m.id).ToList())) == null) throw new InvalidOperationException("Furnace bonus result creation failed");
        }
        public static bool Burn(RogueRun run, MemeModel curse, EquipmentModel equipment, int spend)
        {
            return DeleteCurse(run, curse, equipment, spend);
        }
        public static bool Carve(RogueRun run, MemeModel target, MemeModel extra, int spend)
        {
            if (run == null || !run.attemptInProgress || target == null || extra == null || target == extra || target.metaInfo.curse || extra.metaInfo.curse || target.metaInfo.grade < 1 || target.metaInfo.grade > 2 || extra.metaInfo.grade != target.metaInfo.grade || spend < 0 || spend > 300 || !WonderModel.instance.EnoughCheck(spend)) return false;
            var pool1 = MemeManager.instance.all_dic.Values.Where(m => m.grade == target.metaInfo.grade + 1 && !m.story_sp && !m.curse && !m.boss && (m.duplicate || !MemeManager.instance.current_list.Any(x => x.metaInfo.id == m.id))).OrderBy(m => m.id).ToList(); var pool2 = MemeManager.instance.all_dic.Values.Where(m => m.grade == target.metaInfo.grade + 2 && !m.story_sp && !m.curse && !m.boss && (m.duplicate || !MemeManager.instance.current_list.Any(x => x.metaInfo.id == m.id))).OrderBy(m => m.id).ToList(); if (pool1.Count == 0 || (pool2.Count == 0 && target.metaInfo.grade == 1)) return false;
            var bonuses = SnapshotFusionBonuses();
            var before = new HashSet<int>(MemeManager.instance.current_list.Where(m => m != null).Select(m => m.instanceId));
            lastRollback = false;
            run.furnace.operation = "carve"; run.furnace.spendWonder = spend; run.furnace.phase = "intent"; S1Flow.SaveDayLoopChanges();
            int money = WonderModel.instance.money; bool removedTarget = false, removedExtra = false;
            try { lastRollback = false; run.furnace.phase = "applying"; if (!WonderModel.instance.Pay(spend)) throw new InvalidOperationException("Furnace balance changed"); removedTarget = MemeManager.instance.TryRemoveMemeInstance(target.instanceId); removedExtra = MemeManager.instance.TryRemoveMemeInstance(extra.instanceId); if (!removedTarget || !removedExtra) throw new InvalidOperationException("Furnace carve input removal failed"); Outcome outcome = Roll(spend, "carve", target.metaInfo.grade); if (outcome != Outcome.Boom) { bool plusTwo = outcome == Outcome.GreatSuccess && target.metaInfo.grade == 1 && Harmony_Patch.customRandom.NextInt(0, 2) == 1; var pool = plusTwo ? pool2 : pool1; if (MemeManager.instance.CreateMemeModel(MissingMemeRuntime.WeightedMemePick(pool.Select(m => m.id).ToList())) == null) throw new InvalidOperationException("Furnace carve result creation failed"); } ApplyFusionBonuses(bonuses); run.furnace.phase = "done"; S1Flow.SaveDayLoopChanges(); S1Flow.Trigger("furnace.carve", "outcome=" + outcome + " spend=" + spend + " target=" + target.metaInfo.id + " extra=" + extra.metaInfo.id); return true; }
            catch (Exception ex)
            {
                lastRollback = true;
                RemoveCreatedMemes(before);
                if (WonderModel.instance.money < money) WonderModel.instance.RefundExact(money - WonderModel.instance.money);
                if (removedTarget && !MemeManager.instance.current_list.Any(m => m.instanceId == target.instanceId)) MemeManager.instance.CreateMemeModelExact(target.metaInfo.id);
                if (removedExtra && !MemeManager.instance.current_list.Any(m => m.instanceId == extra.instanceId)) MemeManager.instance.CreateMemeModelExact(extra.metaInfo.id);
                run.furnace.phase = "rollback"; S1Flow.SaveDayLoopChanges();
                S1Flow.Trigger("furnace.rollback", "operation=carve reason=" + ex.GetType().Name + " target=" + target.metaInfo.id + " extra=" + extra.metaInfo.id);
                VerifyFurnaceRollback("carve", before.Count, money);
                return false;
            }
        }
        public static void SelfCheck()
        {
            double boom, success, great; Probabilities(0, out boom, out success, out great);
            if (Math.Abs(boom - .15) > .0001 || Math.Abs(great - .10) > .0001 || Math.Abs(success - .75) > .0001) throw new InvalidOperationException("Furnace base probability self-check failed");
            Probabilities(300, out boom, out success, out great);
            if (Math.Abs(great - .50) > .0001 || Math.Abs(boom) > .0001) throw new InvalidOperationException("Furnace cap probability self-check failed");
        }
        public static double GreatSuccessProbability(int wonder)
        {
            double boom, success, great; Probabilities(wonder, "burn", 0, out boom, out success, out great); return great;
        }
        public static void Probabilities(int wonder, out double boom, out double success, out double great)
        { Probabilities(wonder, "burn", 0, out boom, out success, out great); }
        public static void Probabilities(int wonder, string operation, int grade, out double boom, out double success, out double great)
        {
            double baseGreat = .10, baseBoom = .15;
            if (operation == "reforge") { if (grade == 1) baseBoom = .10; else if (grade == 2) baseBoom = .25; else if (grade == 3) { baseGreat = .05; baseBoom = .50; } }
            else if (operation == "carve") { if (grade == 1) { baseGreat = .15; baseBoom = .20; } else if (grade == 2) baseBoom = .60; }
            int difficulty = DifficultyRules.Current;
            baseBoom += DifficultyRules.FurnaceBoomBonus(difficulty);
            if (difficulty >= 9) baseGreat = Math.Max(0, baseGreat - .05);
            int bounded = Math.Max(0, Math.Min(300, wonder));
            double minimum = DifficultyRules.FurnaceMinimum(difficulty);
            double zeroWonder = baseBoom <= minimum ? 0 : Math.Ceiling((baseBoom - minimum) / .10) * 25;
            int start = Math.Min(100, Math.Max(0, (int)zeroWonder));
            double progression = bounded <= start ? 0 : (1.0 - Math.Exp(-.01 * (bounded - start))) / (1.0 - Math.Exp(-.01 * (300 - start)));
            double existingIncrease = (.30 - baseGreat) * progression;
            great = baseGreat + existingIncrease * 2.0;
            boom = Math.Max(minimum, baseBoom - Math.Floor(bounded / 25.0) * .10);
            great = Math.Min(Math.Max(0, 1.0 - boom), Math.Max(0, great));
            success = 1.0 - boom - great;
            if (success < 0) success = 0;
        }
    }
}


