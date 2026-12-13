using Assets.Scripts.UI.Utils;
using DG.Tweening;
using DG.Tweening.Plugins.Core.PathCore;
using GameStatusUI;
using Harmony;
using HPHelper;
using NewGameMode.Meme;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static NewGameMode.EnergyAndOverload_Patch.RGRandomEventManager;
using static WorkerSprite.WorkerSpriteSaveData;

namespace NewGameMode
{
    public class Meme_Patch
    {
        [HPHelper(typeof(CameraMover), "Update")]
        [HPPrefix]
        public static void Meme_CameraZoomBefore(CameraMover __instance, out float __state)
        {
            __state = -1f;
            try { __state = __instance.CameraOrthographicSize; }
            catch (Exception ex) { Harmony_Patch.logger.Error(ex); }
        }

        [HPHelper(typeof(CameraMover), "Update")]
        [HPPostfix]
        public static void Meme_CameraZoomAfter(CameraMover __instance, float __state)
        {
            try
            {
                if (__state > 0f && ModeSafety.IsRogue && MemeManager.instance.current_list.Any(m => m.metaInfo != null && m.metaInfo.id == 10004))
                    __instance.CameraOrthographicSize = __state;
            }
            catch (Exception ex) { Harmony_Patch.logger.Error(ex); }
        }

        public static float Meme_CreatureMinimumSpeed(float speed)
        {
            try
            {
                if (ModeSafety.IsRogue && MemeManager.instance.current_list.Any(m => m.metaInfo != null && m.metaInfo.id == 9915))
                    return Math.Max(6f, speed);
            }
            catch (Exception ex) { Harmony_Patch.logger.Error(ex); }
            return speed;
        }

        [HPHelper(typeof(CreatureModel), "OnFixedUpdate")]
        [HPTranspiler]
        public static IEnumerable<CodeInstruction> Meme_CreatureSpeed(IEnumerable<CodeInstruction> instructions)
        {
            var target = typeof(MovableObjectNode).GetMethod("ProcessMoveNode", new[] { typeof(float) });
            int matches = 0;
            foreach (var code in instructions)
            {
                if (code.opcode == OpCodes.Callvirt && Equals(code.operand, target) && ++matches == 2)
                {
                    var clamp = new CodeInstruction(OpCodes.Call, typeof(Meme_Patch).GetMethod(nameof(Meme_CreatureMinimumSpeed)));
                    clamp.labels.AddRange(code.labels); code.labels.Clear();
                    yield return clamp;
                }
                yield return code;
            }
            if (matches != 2) throw new InvalidOperationException("Expected two creature movement anchors, found " + matches);
        }

        [HPHelper(typeof(CreatureModel), "GetWorkSuccessProb", typeof(AgentModel), typeof(SkillTypeInfo))]
        [HPPostfix]
        public static void Meme_CreatureWorkProb(CreatureModel __instance, ref float __result)
        {
            try { __result += MemeManager.instance.CreatureWorkProbBonus(__instance); }
            catch (Exception ex) { Harmony_Patch.logger.Error(ex); }
        }

        static AssetBundle memeSceneBundle;
        public static AssetBundle GetMemeSceneBundle()
        {
            if (memeSceneBundle == null)
            {
                var loaded = AssetBundle.LoadFromFile(Harmony_Patch.path + "/AssetsBundle/memescene.assetbundle");
                if (loaded == null) throw new IOException("Unable to load meme scene bundle");
                memeSceneBundle = loaded;
                S1Flow.Trigger("ui.meme.bundle", "source=load");
            }
            return memeSceneBundle;
        }
        static Transform FindNamed(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            foreach (Transform child in root) { var found = FindNamed(child, name); if (found != null) return found; }
            return null;
        }
        static Transform FindNode(Transform root, string path)
        {
            if (root == null) return null;
            var direct = root.Find(path); if (direct != null) return direct;
            return FindNamed(root, path.Split('/').Last());
        }
        static Transform FindMemeDetail(Transform root)
        {
            return FindNode(root, "WonderandDetail/Detail") ?? FindNamed(root, "MemeDetail") ?? FindNamed(root, "Detail");
        }
        static Transform FindMemeList(Transform root)
        {
            return FindNode(root, "MemeButtons/Buttons") ?? FindNode(root, "MemeButtons/MemeGridScroll/Viewport/Content");
        }
        static void EnsureExitVisible()
        {
            if (MemeManager.memeScene == null) return;
            var exit = FindNode(MemeManager.memeScene.transform, "ExitButton");
            EnsureMemeExitVisible(exit);
            if (exit != null) S1Flow.Trigger("ui.meme.exit.position", "source=meme anchor=bottom-right");
        }
        public static void EnsureMemeExitVisible(Transform exit)
        {
            if (exit == null) return;
            var rect = exit as RectTransform;
            if (rect != null)
            {
                rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
                rect.pivot = new Vector2(1f, 0f);
                rect.anchoredPosition = Vector2.zero;
            }
            exit.gameObject.SetActive(true); exit.SetAsLastSibling();
            var button = exit.GetComponent<UnityEngine.UI.Button>(); if (button != null) button.interactable = true;
        }
        public static void PrepareMemePageRoot(Transform root)
        {
            var rect = root as RectTransform;
            if (rect == null) return;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = new Vector2(1920f, 1080f);
            rect.anchoredPosition = Vector2.zero;
        }
        static GameObject PickMemeRoot(GameObject[] roots)
        {
            foreach (var root in roots ?? new GameObject[0])
            {
                var named = FindNamed(root == null ? null : root.transform, "MemeScene") ?? FindNamed(root == null ? null : root.transform, "UniversalMemeScene");
                if (named != null && LooksLikeMemeRoot(named)) return named.gameObject;
            }
            foreach (var root in roots ?? new GameObject[0]) if (root != null && LooksLikeMemeRoot(root.transform)) return root;
            foreach (var root in roots ?? new GameObject[0])
                if (root != null && FindNamed(root.transform, "ExitButton") != null && FindNamed(root.transform, "MemeButtons") != null) return root;
            return (roots ?? new GameObject[0]).FirstOrDefault(g => g != null);
        }
        static bool LooksLikeMemeRoot(Transform root)
        {
            return root != null && FindNamed(root, "MemeButtons") != null && (FindNamed(root, "Detail") != null || FindNamed(root, "MemeDetail") != null || FindNamed(root, "紫框_模因详细信息") != null);
        }
        static GameObject LoadMemeScene(AssetBundle bundle)
        {
            if (bundle == null) throw new IOException("Missing meme scene bundle");
            foreach (string assetName in bundle.GetAllAssetNames())
            {
                var prefab = bundle.LoadAsset<GameObject>(assetName);
                if (prefab != null) return PickMemeRoot(new[] { UnityEngine.Object.Instantiate(prefab) });
            }
            string scenePath = bundle.GetAllScenePaths().FirstOrDefault();
            if (!string.IsNullOrEmpty(scenePath))
            {
                SceneManager.LoadScene(scenePath, LoadSceneMode.Additive);
                var scene = SceneManager.GetSceneByPath(scenePath);
                return PickMemeRoot(scene.GetRootGameObjects());
            }
            throw new IOException("Meme scene prefab and scene are missing");
        }

        static void RefreshMemeButtons()
        {
            if (MemeManager.memeScene == null || MemeManager.instance == null) return;
            var parent = FindMemeList(MemeManager.memeScene.transform);
            if (parent == null) return;
            if (MemeVisualRuntime.ButtonTemplate(MemeManager.memeScene.transform) == null) throw new IOException("Meme button template with BuffCount missing");
            foreach (var child in parent.Cast<Transform>().ToList())
                if (child.name.StartsWith("MemeButton", StringComparison.Ordinal) || child.GetComponent<MemeButtonData>() != null || child.GetComponent<UnityEngine.UI.Button>() != null)
                    UnityEngine.Object.Destroy(child.gameObject);
            foreach (var meme in MemeManager.instance.current_list) MemeManager.instance.InitMemeButton(meme);
            EnsureExitVisible();
        }
        public static GameMode rougeLike = (GameMode)666666;

        [HPHelper(typeof(GameStaticDataLoader), "LoadStaticData")]
        [HPPostfix]
        public static void LoadAllInfo()
        {
            try
            {
                MemeManager.LoadAllInfo();
            }
            catch (Exception ex)
            {
                Harmony_Patch.logger.Error(ex);
            }
        }
        [HPHelper(typeof(ConsoleScript), "OnExitEdit", typeof(string)), HPPrefix]
        public static void ConsoleGrant(ConsoleScript __instance, ref string command)
        {
            try
            {
                if (__instance == null || command == null || command.Trim().Length == 0) return;
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                if (!(bool)typeof(ConsoleScript).GetField("consoleActivated", flags).GetValue(__instance) ||
                    (bool)typeof(ConsoleScript).GetField("systemLogEnter", flags).GetValue(__instance) ||
                    (bool)typeof(ConsoleScript).GetField("angelaLogEnter", flags).GetValue(__instance)) return;
                var parts = command.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 2 && parts[0].Equals("huashu", StringComparison.OrdinalIgnoreCase))
                {
                    bool dugou = parts[1].Equals("dugou", StringComparison.OrdinalIgnoreCase);
                    bool meibi = parts[1].Equals("meibi", StringComparison.OrdinalIgnoreCase);
                    if (!dugou && !meibi) return;
                    command = "huashu handled";
                    if (!ConsoleRunReady()) return;
                    if (dugou)
                    {
                        GrantConsoleMeme(10050, true); // 云中行走
                        GrantConsoleMeme(504, true);   // 轮盘赌
                    }
                    else
                    {
                        GrantConsoleMeme(505, false);  // All In
                    }
                    S1Flow.SaveDayLoopChanges();
                    S1Flow.Trigger("console.huashu." + (dugou ? "dugou" : "meibi"),
                        dugou ? "meme=10050,504 furnaceLocked=true" : "meme=505 furnaceLocked=false");
                    return;
                }
                if (parts.Length == 3 && parts[0].Equals("ykmt", StringComparison.OrdinalIgnoreCase) &&
                    parts[1].Equals("check", StringComparison.OrdinalIgnoreCase) && parts[2].Equals("seed", StringComparison.OrdinalIgnoreCase))
                {
                    command = "ykmt handled";
                    if (!ConsoleRunReady()) return;
                    string seed = S1Flow.Run.seed.ToString();
                    try { GUIUtility.systemCopyBuffer = seed; }
                    catch (Exception copyError)
                    {
                        Harmony_Patch.LogWarning("[LobotomyRougeLike] console check seed clipboard failed " + copyError.GetType().Name);
                    }
                    EnergyAndOverload_Patch.AddRougeLikeConversation(string.Format(
                        LocalizeTextDataModel.instance.GetText("rlui_console_seed_copied"), seed));
                    S1Flow.Trigger("console.check.seed", "seed=" + seed + " copied=true angela=true");
                    return;
                }
                if (parts.Length >= 2 && parts[0].Equals("feiju", StringComparison.OrdinalIgnoreCase))
                {
                    if (parts.Length > 3 || !parts[1].Equals("allcurse", StringComparison.OrdinalIgnoreCase)) return;
                    bool easy = parts.Length == 3 && parts[2].Equals("easy", StringComparison.OrdinalIgnoreCase);
                    if (parts.Length == 3 && !easy) return;
                    command = "feiju handled";
                    GrantAllCurses(easy);
                    return;
                }
                if (parts.Length != 4 || !parts[0].Equals("ykmt", StringComparison.OrdinalIgnoreCase)) return;
                bool meme = parts[1].Equals("meme", StringComparison.OrdinalIgnoreCase);
                bool add = parts[2].Equals("add", StringComparison.OrdinalIgnoreCase);
                bool remove = parts[2].Equals("remove", StringComparison.OrdinalIgnoreCase);
                if (!(meme && (add || remove)) && !(parts[1].Equals("wonder", StringComparison.OrdinalIgnoreCase) && add)) return;
                command = "ykmt handled";
                int value;
                if (!int.TryParse(parts[3], out value) || value < 0)
                { Harmony_Patch.LogWarning("[LobotomyRougeLike] console: expected a non-negative integer"); return; }
                if (!ModeSafety.IsRogue || !S1Flow.SessionActive || S1Flow.Run == null || S1Flow.Restoring || S1Flow.TechnicalError != null)
                { Harmony_Patch.LogWarning("[LobotomyRougeLike] console: no active roguelike run"); return; }
                if (meme)
                {
                    if (MemeManager.GetMemeInfo(value) == null)
                    { Harmony_Patch.LogWarning("[LobotomyRougeLike] console: unknown meme id=" + value); return; }
                    if (remove)
                    {
                        var target = MemeManager.instance.current_list.Find(m => m != null && m.metaInfo != null && m.metaInfo.id == value);
                        if (target == null)
                        { Harmony_Patch.LogWarning("[LobotomyRougeLike] console: meme not held id=" + value); return; }
                        if (!MemeManager.instance.TryRemoveMemeInstance(target.instanceId))
                        { Harmony_Patch.LogWarning("[LobotomyRougeLike] console: meme removal rejected id=" + value); return; }
                    }
                    else
                    {
                        var added = MemeManager.instance.CreateMemeModelForConsole(value);
                        if (added == null || added.metaInfo == null || added.metaInfo.id != value || added.script == null || !MemeManager.instance.current_list.Contains(added))
                            throw new InvalidOperationException("Console meme grant failed: " + value);
                    }
                }
                else
                {
                    if (WonderModel.instance.money < 0 || (long)WonderModel.instance.money + value > WonderModel.MaxBalance)
                    { Harmony_Patch.LogWarning("[LobotomyRougeLike] console: wonder balance limit exceeded"); return; }
                    WonderModel.instance.RefundExact(value);
                }
                S1Flow.SaveDayLoopChanges();
                S1Flow.Trigger(meme ? (remove ? "console.meme.remove" : "console.meme.add") : "console.wonder.add", "value=" + value);
            }
            catch (Exception ex)
            {
                Harmony_Patch.LogError("[LobotomyRougeLike] console command failed: " + ex);
                if (S1Flow.SessionActive && S1Flow.Run != null) S1Flow.Fail(ex);
            }
        }

        static bool ConsoleRunReady()
        {
            if (ModeSafety.IsRogue && S1Flow.SessionActive && S1Flow.Run != null && !S1Flow.Restoring && S1Flow.TechnicalError == null) return true;
            Harmony_Patch.LogWarning("[LobotomyRougeLike] console: no active roguelike run");
            return false;
        }

        static MemeModel GrantConsoleMeme(int id, bool furnaceLocked)
        {
            if (MemeManager.GetMemeInfo(id) == null)
                throw new InvalidOperationException("Console meme definition missing: " + id);
            var added = MemeManager.instance.CreateMemeModelForConsole(id, furnaceLocked);
            if (added == null || added.metaInfo == null || added.metaInfo.id != id || added.script == null || !MemeManager.instance.current_list.Contains(added))
                throw new InvalidOperationException("Console meme grant failed: " + id);
            return added;
        }

        static void GrantAllCurses(bool easy)
        {
            if (!ModeSafety.IsRogue || !S1Flow.SessionActive || S1Flow.Run == null || S1Flow.Restoring || S1Flow.TechnicalError != null)
            { Harmony_Patch.LogWarning("[LobotomyRougeLike] console: no active roguelike run"); return; }
            if (MemeManager.instance == null || MemeManager.instance.all_dic == null)
            { Harmony_Patch.LogWarning("[LobotomyRougeLike] console: meme data not ready"); return; }
            var curses = MemeManager.instance.all_dic.Values
                .Where(m => m != null && m.curse && !m.boss && !m.story_sp && m.id > 0)
                .OrderBy(m => m.id).ToList();
            int granted = 0, failed = 0;
            long bonus = 0;
            foreach (var info in curses)
            {
                try
                {
                    var added = MemeManager.instance.CreateMemeModelForConsole(info.id);
                    if (added != null && added.metaInfo != null && added.metaInfo.id == info.id) granted++;
                    else failed++;
                }
                catch (Exception ex)
                {
                    failed++;
                    Harmony_Patch.LogWarning("[LobotomyRougeLike] console allcurse id=" + info.id + " failed: " + ex.Message);
                }
                bonus += Math.Abs((long)info.price) / 2L;
            }
            int bonusGranted = 0;
            if (easy && bonus > 0)
            {
                long room = WonderModel.MaxBalance - WonderModel.instance.money;
                bonusGranted = (int)Math.Min(bonus, Math.Max(0L, room));
                if (bonusGranted > 0) WonderModel.instance.RefundExact(bonusGranted);
                if (bonusGranted < bonus) Harmony_Patch.LogWarning("[LobotomyRougeLike] console allcurse easy: wonder cap trimmed " + bonus + " to " + bonusGranted);
            }
            S1Flow.SaveDayLoopChanges();
            S1Flow.Trigger("console.allcurse", "requested=" + curses.Count + " granted=" + granted + " failed=" + failed + " easy=" + easy + " wonder=" + bonusGranted);
        }

        public static bool GetAllCommand(string cmd, ref string __result)
        {
            try
            {
                string[] array = cmd.Split(new char[]
                {
                    ' '
                });

                if (array.Length != 4 && array.Length != 3)
                {
                    return true;
                }

                string flag = array[0].ToLower();
                string type = array[1].ToLower().Trim();//指定操作目标，比如模因和奇思
                string type2 = array[2].ToLower().Trim();//指定具体要做的操作，比如添加和移除
                int value = 0;
                if (array.Length == 4)
                {
                    value = Convert.ToInt32(array[3].ToLower().Trim());
                }


                if (flag == "ykmt")
                {
                    if (type == "meme")
                    {
                        if (type2 == "add")
                        {
                            MemeManager.instance.CreateMemeModel(value);
                            __result = "";
                            return false;
                        }
                        else if (type2 == "remove")
                        {
                            MemeManager.instance.RemoveMemeModel(value);
                            __result = "";
                            return false;
                        }
                        else if (type2 == "list")
                        {
                            if (MemeManager.instance.current_list.Count == 0)
                            {
                                Harmony_Patch.LogWarning("HasNoMeme");
                                __result = "";
                                return false;
                            }
                            for (int i = 0; i < MemeManager.instance.current_list.Count; i++)
                            {
                                string name;
                                MemeManager.instance.current_list[i].metaInfo.localizeData.TryGetValue("name", out name);
                                Harmony_Patch.logger.Info("name:" + name + "    " + "id:" + MemeManager.instance.current_list[i].metaInfo.id);
                            }

                            __result = "";
                            return false;
                        }
                    }
                    else if (type == "wonder")
                    {
                        if (type2 == "add")
                        {
                            WonderModel.instance.Add(value);
                            __result = "";
                            return false;
                        }
                        else if (type2 == "pay")
                        {
                            WonderModel.instance.Pay(value);
                            __result = "";
                            return false;
                        }
                        else if (type2 == "set")
                        {
                            WonderModel.instance.money = value;
                            __result = "";
                            return false;
                        }
                        else if (type2 == "show")
                        {
                            Harmony_Patch.LogInfo("Now wonder:" + WonderModel.instance.money.ToString());
                            __result = "";
                            return false;
                        }
                    }
                    else if (type == "shop")
                    {
                        if (type2 == "show")
                        {
                            ShopManager.Open("console");
                        }
                    }
                    else if (type == "axiom")
                    {
                        if (type2 == "show") { Harmony_Patch.LogInfo("AxiomOpen=" + (S1Flow.Run != null && S1Flow.Run.axiom != null && S1Flow.Run.axiom.open) + " draws=" + (S1Flow.Run == null || S1Flow.Run.axiom == null ? 0 : S1Flow.Run.axiom.memeIds.Count)); __result = ""; return false; }
                        if (type2 == "exchange") { if (S1Flow.Run != null) AxiomRuntime.Exchange(S1Flow.Run, value); __result = ""; return false; }
                    }
                    else if (type == "furnace")
                    {
                        if (type2 == "show") { FurnaceRuntime.Open(); __result = ""; return false; }
                        if (type2 == "prob") { double boom, success, great; FurnaceRuntime.Probabilities(value, out boom, out success, out great); Harmony_Patch.LogInfo("FurnaceProb wonder=" + value + " boom=" + boom + " success=" + success + " great=" + great); __result = ""; return false; }
                    }
                    else if (type == "mission")
                    {
                        if (type2 == "event")
                        {
                            EnergyAndOverload_Patch.CallRandomEvent();
                        }
                        if (type2 == "complete")
                        {
                            EnergyAndOverload_Patch.RGRandomEventManager.EndMission(EXTRAMissionManager.instance.GetStartMission()[0]);
                        }
                    }
                    else if (type == "seed")
                    {
                        if ((type2 != null))
                        {
                            Harmony_Patch.customRandom.SetSeed(type2);
                        }
                    }
                    else if (type == "debug")
                    {
                        if (type2 == "saving")
                        {
                            Harmony_Patch.CallDebugGame_Rougelike();
                        }
                    }
                    else if (type == "log")
                    {
                        if (type2 == "remove")
                        {
                            GameStatusUI.GameStatusUI.Window.logController.script.DeleteAll();
                        }
                    }
                    
                    
                }
            }
            catch (Exception ex)
            {
                Harmony_Patch.logger.Error(ex);
            }
            return true;
        }

        public static void InitMemeScene()
        {
            bool initializing = false;
            try
            {
                //对于memeScene的基础设置
                if (MemeManager.memeScene == null)
                {
                    initializing = true;
                    AssetBundle bundle = GetMemeSceneBundle();
                    MemeManager.memeScene = LoadMemeScene(bundle);
                    if (MemeManager.memeScene == null) throw new IOException("Meme scene root is missing");
                    MemeManager.memeScene.transform.SetParent(EscapeUI.instance.MiddleAreaControl.transform.parent, false);
                    PrepareMemePageRoot(MemeManager.memeScene.transform);
                    MemeManager.memeScene.transform.localPosition = new Vector3(0, 0, 0);
                    MemeManager.memeScene.transform.localScale = Vector3.one;
                    MemeManager.memeScene.SetActive(false); PageTransition.Attach(MemeManager.memeScene);

                    //需额外获取模因外框图片
                    Texture2D tex = new Texture2D(128, 128);
                    tex.LoadImage(File.ReadAllBytes(Harmony_Patch.path + "/Sprite/MemeOutlook.png"));
                    MemeManager.memeOutlook = Sprite.Create(tex, new Rect(0f, 0f, (float)tex.width, (float)tex.height), new Vector2(0.5f, 0.5f));

                    //对于子对象的详细设置，例如哪些按钮应当播放哪些音效，以及对于文字的设置
                    //离开按钮
                    var exitNode = FindNode(MemeManager.memeScene.transform, "ExitButton"); if (exitNode == null) throw new IOException("Meme ExitButton missing"); exitNode.gameObject.SetActive(true); exitNode.SetAsLastSibling();
                    GameObject exitButton = exitNode.gameObject;
                    exitButton.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(() =>
                    {
                        var page = MemeManager.memeScene;
                        PageTransition.Close(page, () => { if (page != null) page.SetActive(false); });
                    });
                    PageTransition.BindButtons(MemeManager.memeScene);
                    exitButton.transform.Find("Text").gameObject.AddComponent<LocalizeTextLoadScriptWithOutFontLoadScript>().id = "Meme_ExitButton";
                    exitButton.transform.Find("Text").gameObject.AddComponent<FontLoadScript>();
                    //单个模因按钮写在CreateMemeModel里

                    //详情页的文本设置
                    GameObject detail = FindMemeDetail(MemeManager.memeScene.transform).gameObject;
                    var detailName = FindNode(detail.transform, "Name"); if (detailName != null) { detailName.gameObject.AddComponent<LocalizeTextLoadScriptWithOutFontLoadScript>(); detailName.gameObject.AddComponent<FontLoadScript>(); }
                    var detailDesc = FindNode(detail.transform, "Desc") ?? FindNode(detail.transform, "DescScroll/Viewport/Content/DescText"); if (detailDesc != null) { detailDesc.gameObject.AddComponent<LocalizeTextLoadScriptWithOutFontLoadScript>(); detailDesc.gameObject.AddComponent<FontLoadScript>(); }
                    var detailSpecial = FindNode(detail.transform, "ScrollSpecialDesc/SpecialDesc"); if (detailSpecial != null) { detailSpecial.gameObject.AddComponent<LocalizeTextLoadScriptWithOutFontLoadScript>(); detailSpecial.gameObject.AddComponent<FontLoadScript>(); }
                    detail.SetActive(false);
                    //涉及价格的不能加那俩组件
                    /*
                    detail.transform.Find("BuyButton").Find("Text").gameObject.AddComponent<LocalizeTextLoadScriptWithOutFontLoadScript>();
                    detail.transform.Find("BuyButton").Find("Text").gameObject.AddComponent<FontLoadScript>();
                    */
                    //奇思设置

                    GameObject wonder = FindNode(MemeManager.memeScene.transform, "WonderandDetail/Wonder").gameObject;
                    var wonderText = FindNode(wonder.transform, "Text"); if (wonderText != null) { wonderText.gameObject.AddComponent<LocalizeTextLoadScriptWithOutFontLoadScript>(); wonderText.gameObject.AddComponent<UpdateWonder>(); }


                    //购买按钮设置：文本需要在点击模因按钮后再设置
                    GameObject buy = FindNode(detail.transform, "BuyButton").gameObject;
                    if (buy.GetComponent<StartUIButtonFeedback>() == null) buy.AddComponent<StartUIButtonFeedback>();
                    buy.SetActive(false);
                    //刷新按钮设置
                    GameObject refresh = FindNode(MemeManager.memeScene.transform, "RefreshButton").gameObject;
                    refresh.SetActive(false);

                    //滑动区域设置：保存滑动区域的原始数据
                    RectTransform rect = FindMemeList(MemeManager.memeScene.transform) as RectTransform;
                    if (rect != null)
                    {
                        MemeManager.originScrollY = rect.anchoredPosition.y;
                        MemeManager.originScrollHeight = rect.sizeDelta.y;
                    }

                    //初始化现有模因的所有按钮
                    foreach (KeyValuePair<int, MemeModel> kvp in MemeManager.instance.current_dic)
                    {
                        MemeManager.instance.InitMemeButton(kvp.Value);
                    }
                    EnsureExitVisible();
                    initializing = false;
                    S1Flow.Trigger("ui.meme.ready", "source=scene-initialization");
                }
                RefreshMemeButtons();
            }
            catch (Exception ex)
            {
                if (initializing && MemeManager.memeScene != null) { UnityEngine.Object.Destroy(MemeManager.memeScene); MemeManager.memeScene = null; }
                Harmony_Patch.logger.Error(ex);
            }
        }
        public static void TurnRestartToMemeSceneText()
        {
            if (GlobalGameManager.instance.gameMode == rougeLike)
            {
                EscapeUI.instance.MiddleAreaControl.transform.GetChild(0).Find("ButtonText").GetComponent<Assets.Scripts.UI.Utils.LocalizeTextLoadScript>().SetTextForcely(LocalizeTextDataModel.instance.GetText("Rouge_EscapeUI_MemeScene"));

            }
        }
        public static bool TurnRestartToMemeScene()
        {
            
            if (GlobalGameManager.instance.gameMode == rougeLike)
            {
                Harmony_Patch.logger.Info("ShowMemeScene");
                try
                {
                    InitMemeScene();
                    if (MemeManager.memeScene == null) { S1Flow.Trigger("ui.meme.open_failed", "reason=scene-initialization"); return false; }
                    MemeManager.memeScene.SetActive(true);
                    var transition = MemeManager.memeScene.GetComponent<PageTransition>(); if (transition != null) transition.Reopen();
                    EnsureExitVisible();
                    PageTransition.BindButtons(MemeManager.memeScene);

                    if (MemeManager.instance.current_list.Count == 0)
                    {
                        Harmony_Patch.LogWarning("NoMeme");
                    }
                }
                catch (Exception ex)
                {
                    Harmony_Patch.logger.Error(ex);
                }
                return false;
            }
            return true;
        }
        [HPHelper(typeof(GameManager), "FixedUpdate")]
        [HPPostfix]
        public static void Meme_OnFixedUpdate()
        {
            if (GameManager.currentGameManager.state == global::GameState.PLAYING)
            {
                MemeManager.instance.OnFixedUpdate();
            }  
        }

        
        [HPHelper(typeof(GameManager), "StartGame")]//StartStage实际上是进入部署页面，StartGame才是开始这一天
        [HPPostfix]
        public static void Meme_OnStageStart()
        {
            if (ModeSafety.IsRogue && (S1Flow.Run == null || !S1Flow.Run.attemptInProgress || GameManager.currentGameManager.state != GameState.PLAYING)) return;
            MemeManager.instance.OnStageStart();
        }
        

        [HPHelper(typeof(GameSceneController), "OnClickNextDay")]
        [HPPrefix]
        public static void Meme_OnStageRelease()
        {
            if (!S1Flow.SessionActive) MemeManager.instance.OnStageRelease();
        }
        
        [HPHelper(typeof(EquipmentModel), "OnPrepareWeapon")]
        [HPPrefix]
        public static void Meme_OnPrepareWeapon(UnitModel actor)
        {
            MemeManager.instance.OnPrepareWeapon(actor);
        }
        [HPHelper(typeof(EquipmentModel), "OnCancelWeapon")]
        [HPPrefix]
        public static void Meme_OnCancelWeapon(UnitModel actor)
        {
            MemeManager.instance.OnCancelWeapon(actor);
        }
        
        [HPHelper(typeof(WeaponModel), "OnAttack")]
        [HPPrefix]
        public static void Meme_OnAttack(UnitModel actor, UnitModel target)
        {
            MemeManager.instance.OnAttackStart(actor, target);
        }
        [HPHelper(typeof(WeaponModel), "OnEndAttackCycle")]
        [HPPrefix]
        public static void Meme_OnEndAttackCycle(WeaponModel __instance)
        {
            MemeManager.instance.OnAttackEnd(__instance.owner, __instance.currentTarget);
        }
        
        [HPHelper(typeof(CreatureModel), "Suppressed")]
        [HPPrefix]
        public static void OnCreatureSuppressed(CreatureModel __instance)
        {
            MemeManager.instance.OnCreatureSuppressed(__instance);
        }

        [HPHelper(typeof(WorkerModel), "OnDie")]
        [HPPrefix]
        public static void OnWorkerDie(WorkerModel __instance)
        {
            MemeManager.instance.OnWorkerDie(__instance);
        }

        /*
        public static IEnumerable<CodeInstruction> Meme_OnKillTargetWorker(IEnumerable<CodeInstruction> instructions)
        {
            //要调用的方法和用于定位IL码位置的方法
            var methodInfo = MemeManager.instance.GetType().GetMethod(nameof(MemeManager.OnKillTargetWorker), BindingFlags.Instance | BindingFlags.Public, null, new Type[] { typeof(UnitModel), typeof(UnitModel) }, null);
            var rawMethodInfo = typeof(EquipmentScriptBase).GetMethod(nameof(EquipmentScriptBase.OnKillMainTarget), BindingFlags.Instance | BindingFlags.Public, null, new Type[] { typeof(UnitModel), typeof(UnitModel) }, null);

            //要调用的方法所属的实例，如果方法不是static那么这个是必需的
            FieldInfo instance = typeof(MemeManager).GetField("_instance", BindingFlags.NonPublic | BindingFlags.Static);
            FieldInfo currentTarget = typeof(EquipmentModel).GetField("currentTarget", BindingFlags.Public | BindingFlags.Instance);

            //原IL和新IL
            var codes = instructions.ToList();
            List<CodeInstruction> newCodes = new List<CodeInstruction>();
            IEnumerable<CodeInstruction> newCodes_copy;

            foreach (var code in codes)
            {
                newCodes.Add(code);
                if (code.opcode == OpCodes.Callvirt)
                {
                    if (code.operand is MethodInfo)
                    //if ((MethodInfo)code.operand == rawMethodInfo)
                    {
                        if (((MethodInfo)code.operand).Equals(rawMethodInfo))
                        {
                            newCodes.Add(new CodeInstruction(OpCodes.Ldsfld, instance));//在调用一个方法前，如果这个方法不是静态方法，那么必须先向栈内压入方法的实例
                            newCodes.Add(new CodeInstruction(OpCodes.Ldarg_1));//从被patch的方法中获取第一个参数并压入，按照从左至右，成为第一个参数
                            newCodes.Add(new CodeInstruction(OpCodes.Ldarg_0));//将WeaponModel实例压入栈内。由于不属于UnitModel，它不会成为方法的参数
                            newCodes.Add(new CodeInstruction(OpCodes.Ldfld, currentTarget));//从WeaponModel实例中获取target并压入，按照从左至右，成为第二个参数
                            newCodes.Add(new CodeInstruction(OpCodes.Call, methodInfo));//调用OnKillMainTarget(actor,target)

                        }
                    }
                }
            }

            newCodes_copy = newCodes;
            return newCodes_copy;

        }
        */

        
        [HPHelper(typeof(WeaponModel), "OnGiveDamage")]
        [HPTranspiler]
        public static IEnumerable<CodeInstruction> Meme_OnGiveDamage(IEnumerable<CodeInstruction> instructions)
        {
            //要调用的方法和用于定位IL码位置的方法
            var methodInfo = MemeManager.instance.GetType().GetMethod(nameof(MemeManager.OnGiveDamage), BindingFlags.Instance | BindingFlags.Public, null, new Type[] { typeof(UnitModel), typeof(UnitModel), typeof(DamageInfo).MakeByRefType() }, null);
            var rawMethodInfo = typeof(EquipmentScriptBase).GetMethod(nameof(EquipmentScriptBase.OnGiveDamage), BindingFlags.Instance | BindingFlags.Public, null, new Type[] { typeof(UnitModel), typeof(UnitModel), typeof(DamageInfo).MakeByRefType() }, null);

            //要调用的方法所属的实例，如果方法不是static那么这个是必需的
            FieldInfo instance = typeof(MemeManager).GetField("_instance", BindingFlags.NonPublic | BindingFlags.Static);

            FieldInfo currentTarget = typeof(EquipmentModel).GetField("currentTarget", BindingFlags.Public | BindingFlags.Instance);

            //原IL和新IL
            var codes = instructions.ToList();
            List<CodeInstruction> newCodes = [];
            IEnumerable<CodeInstruction> newCodes_copy;

            bool findRawMethod = false;//如果定位用方法被调用后没有立刻结束这一行，而是还有一句IL码，则借此判断，并在下一句IL码之后插入
            int methodTimes = 0;//记录定位用方法出现了几次，适用于每次调用方法时压入参数不同的情况

            foreach (var code in codes)
            {
                newCodes.Add(code);

                //如果已经跳过方法后的一句IL码，就将findRawMethod重新改为false。
                if (findRawMethod)//为了避免if的条件判断中调用方法导致误判，需要检查调用方法后的这句IL码是不是正常调用后出现的IL码，如果是，再插入新的。
                {
                    findRawMethod = false;
                    if (code.opcode == OpCodes.Stloc_S)
                    {
                        methodTimes++;
                        newCodes.Add(new CodeInstruction(OpCodes.Ldsfld, instance));//在调用一个方法前，如果这个方法不是静态方法，那么必须先向栈内压入方法的实例
                        newCodes.Add(new CodeInstruction(OpCodes.Ldarg_1));//从被patch的方法中获取第一个参数并压入，按照从左至右，成为第一个参数
                        newCodes.Add(new CodeInstruction(OpCodes.Ldarg_0));//将WeaponModel实例压入栈内。由于不属于UnitModel，它不会成为方法的参数
                        newCodes.Add(new CodeInstruction(OpCodes.Ldfld, currentTarget));//从WeaponModel实例中获取target并压入，按照从左至右，成为第二个参数
                        if (methodTimes == 1)
                        {
                            newCodes.Add(new CodeInstruction(OpCodes.Ldloca_S, 7));//压入被patch的方法的第七个局部参数。
                        }
                        else if (methodTimes == 2)
                        {
                            newCodes.Add(new CodeInstruction(OpCodes.Ldloca_S, 13));
                        }
                        else
                        {
                            newCodes.Add(new CodeInstruction(OpCodes.Ldloca_S, 18));
                        }
                        newCodes.Add(new CodeInstruction(OpCodes.Call, methodInfo));//调用OnGiveDamage(actor,target,ref dmg)
                    }
                }
                if (code.opcode == OpCodes.Callvirt)//记得检查用于定位IL码的方法到底是call还是callvirt。
                {
                    if (code.operand is MethodInfo)
                    //if ((MethodInfo)code.operand == rawMethodInfo)
                    {
                        if (((MethodInfo)code.operand).Equals(rawMethodInfo))
                        {
                            if (!findRawMethod)
                            {
                                findRawMethod = true;//如果找到了用于定位的方法，就跳过方法后的一句IL码，用findRawMethod进行标记。
                            }
                        }
                    }
                }
            }

            newCodes_copy = newCodes;
            return newCodes_copy;

        }

        
        [HPHelper(typeof(WeaponModel), "OnGiveDamage")]
        [HPTranspiler]
        public static IEnumerable<CodeInstruction> Meme_OnGiveDamageAfter(IEnumerable<CodeInstruction> instructions)
        {
            //要调用的方法和用于定位IL码位置的方法
            var methodInfo = MemeManager.instance.GetType().GetMethod(nameof(MemeManager.OnGiveDamageAfter), BindingFlags.Instance | BindingFlags.Public, null, new Type[] { typeof(UnitModel), typeof(UnitModel), typeof(DamageInfo) }, null);
            var rawMethodInfo = typeof(UnitModel).GetMethod(nameof(UnitModel.TakeDamage), BindingFlags.Instance | BindingFlags.Public, null, new Type[] { typeof(UnitModel), typeof(DamageInfo) }, null);

            //要调用的方法所属的实例，如果方法不是static那么这个是必需的
            FieldInfo instance = typeof(MemeManager).GetField("_instance", BindingFlags.NonPublic | BindingFlags.Static);

            FieldInfo currentTarget = typeof(EquipmentModel).GetField("currentTarget", BindingFlags.Public | BindingFlags.Instance);

            //原IL和新IL
            var codes = instructions.ToList();
            List<CodeInstruction> newCodes = [];
            IEnumerable<CodeInstruction> newCodes_copy;

            int methodTimes = 0;//记录定位用方法出现了几次，适用于每次调用方法时压入参数不同的情况

            foreach (var code in codes)
            {
                newCodes.Add(code);

                if (code.opcode == OpCodes.Callvirt)//记得检查用于定位IL码的方法到底是call还是callvirt。
                {
                    if (code.operand is MethodInfo)
                    //if ((MethodInfo)code.operand == rawMethodInfo)
                    {
                        if (((MethodInfo)code.operand).Equals(rawMethodInfo))
                        {
                            methodTimes++;
                            newCodes.Add(new CodeInstruction(OpCodes.Ldsfld, instance));//在调用一个方法前，如果这个方法不是静态方法，那么必须先向栈内压入方法的实例
                            newCodes.Add(new CodeInstruction(OpCodes.Ldarg_1));//从被patch的方法中获取第一个参数并压入，按照从左至右，成为第一个参数
                            
                            
                            if (methodTimes == 1)
                            {
                                newCodes.Add(new CodeInstruction(OpCodes.Ldarg_0));
                                newCodes.Add(new CodeInstruction(OpCodes.Ldfld, currentTarget));//从WeaponModel实例中获取target并压入，按照从左至右，成为第二个参数
                                newCodes.Add(new CodeInstruction(OpCodes.Ldloc_S, 7));//压入被patch的方法的第七个局部参数。
                            }
                            else if (methodTimes == 2)
                            {
                                newCodes.Add(new CodeInstruction(OpCodes.Ldloc_S, 12));//从WeaponModel实例中获取target并压入，按照从左至右，成为第二个参数
                                newCodes.Add(new CodeInstruction(OpCodes.Ldloc_S, 13));
                            }
                            else
                            {
                                newCodes.Add(new CodeInstruction(OpCodes.Ldloc_S, 17));//从WeaponModel实例中获取target并压入，按照从左至右，成为第二个参数
                                newCodes.Add(new CodeInstruction(OpCodes.Ldloc_S, 18));
                            }
                            newCodes.Add(new CodeInstruction(OpCodes.Call, methodInfo));//调用OnGiveDamageAfter(actor,target,dmg)
                        }
                    }
                }
            }

            newCodes_copy = newCodes;
            return newCodes_copy;

        }
        

        [HPHelper(typeof(EquipmentScriptBase), "OnKillMainTarget")]
        [HPPostfix]
        public static void Meme_OnKillTargetWorker(UnitModel actor, UnitModel target)
        {
            MemeManager.instance.OnKillTargetWorker(actor, target);
        }

        static void NormalizeAdditionalForWorker(ref DamageInfo damage)
        {
            if (!ModeSafety.IsRogue || damage == null) return;
            var special = damage as RougeLikeDamageInfo;
            if (special != null && special.rougeType == DamageType_RougeLike.ADDITIONAL) damage.type = RwbpType.W;
        }
        public static SpecialDamageState BeginSpecial(UnitModel actor, UnitModel victim, ref DamageInfo damage)
        {
            if (!ModeSafety.IsRogue || damage == null) return null;
            var special = damage as RougeLikeDamageInfo;
            bool isSpecial = actor is WorkerModel && (special != null && (special.realDmg || special.rougeType != DamageType_RougeLike.NULL));
            bool dispatch = actor is WorkerModel && special != null && special.rougeType != DamageType_RougeLike.NULL && !special.outgoingDispatched;
            if (dispatch)
            {
                special.generatedDirect = true;
                MemeManager.instance.OnGiveDamage(actor, victim, ref damage);
            }
            var state = new SpecialDamageState { victim = victim, damage = damage, dispatchAfter = dispatch, isSpecial = isSpecial };
            MemeDamageContext.Push(state);
            return state;
        }

        public static void EndSpecial(UnitModel actor, UnitModel victim, SpecialDamageState state)
        {
            if (state == null) return;
            try
            {
                if (state.hasRaw) MemeDamageContext.RememberRaw(state.damage, state.raw);
                if (state.isSpecial && state.hasResolved && state.resolved > 0f)
                    MemeManager.instance.OnSpecialDamageResolved(state.resolved, actor, victim, state.damage);
                if (state.dispatchAfter)
                {
                    if (!state.hasResolved || state.resolved <= 0f) DamagePresentation.End();
                    else
                    {
                        var source = state.damage as RougeLikeDamageInfo;
                        var resolved = new RougeLikeDamageInfo(state.damage.type, state.resolved, source.rougeType, source.realDmg)
                        { outgoingDispatched = true, generatedDirect = true, chainMask = source.chainMask };
                        if (state.hasRaw) MemeDamageContext.RememberRaw(resolved, state.raw);
                        MemeManager.instance.OnGiveDamageAfter(actor, victim, resolved);
                    }
                }
            }
            finally { MemeDamageContext.Pop(state); }
        }

        public static void AbortSpecial(SpecialDamageState state)
        {
            if (state == null) return;
            try { if (state.dispatchAfter) DamagePresentation.End(); }
            finally { MemeDamageContext.Pop(state); }
        }

        [HPHelper(typeof(WorkerModel), "TakeDamage", typeof(UnitModel), typeof(DamageInfo))]
        [HPPrefix]
        public static bool Meme_WorkerTakeDamage(WorkerModel __instance, UnitModel actor, ref DamageInfo dmg, out SpecialDamageState __state)
        {
            __state = null;
            try
            {
                NormalizeAdditionalForWorker(ref dmg);
                if (ModeSafety.IsRogue && dmg != null && MissingMemeRuntime.Has(706))
                {
                    var original = dmg;
                    var special = original as RougeLikeDamageInfo;
                    var converted = new RougeLikeDamageInfo(original.type, original.min, special == null ? DamageType_RougeLike.NULL : special.rougeType, true)
                    {
                        max = original.max, soundInfo = original.soundInfo, effectInfo = original.effectInfo,
                        effectInfos = original.effectInfos, param = original.param,
                        specialDeadSceneName = original.specialDeadSceneName, specialDeadSceneEnable = original.specialDeadSceneEnable
                    };
                    if (special != null) { converted.outgoingDispatched = special.outgoingDispatched; converted.generatedDirect = special.generatedDirect; converted.chainMask = special.chainMask; }
                    dmg = converted;
                }
                if (ModeSafety.IsRogue && MemeManager.instance.TryRedirectFatalDamage(actor, __instance, dmg))
                {
                    __state = null;
                    return false;
                }
                __state = BeginSpecial(actor, __instance, ref dmg);
                MemeManager.instance.WorkerTakeDamage(actor, __instance, dmg);
                if (__state != null && __state.dispatchAfter) dmg.min = dmg.max = dmg.GetDamage();
                return true;
            }
            catch (Exception ex) { AbortSpecial(__state); __state = null; Harmony_Patch.logger.Error(ex); return true; }
        }

        [HPHelper(typeof(WorkerModel), "TakeDamageWithoutEffect", typeof(UnitModel), typeof(DamageInfo))]
        [HPPrefix]
        public static bool Meme_WorkerTakeDamageWithoutEffect(WorkerModel __instance, UnitModel actor, ref DamageInfo dmg)
        {
            try
            {
                NormalizeAdditionalForWorker(ref dmg);
                if (ModeSafety.IsRogue && MemeManager.instance.TryRedirectFatalDamage(actor, __instance, dmg)) return false;
                return true;
            }
            catch (Exception ex) { Harmony_Patch.logger.Error(ex); return true; }
        }

        [HPHelper(typeof(WorkerModel), "TakeDamage", typeof(UnitModel), typeof(DamageInfo))]
        [HPPostfix]
        public static void Meme_WorkerSpecialAfter(WorkerModel __instance, UnitModel actor, SpecialDamageState __state)
        {
            try { EndSpecial(actor, __instance, __state); }
            catch (Exception ex) { Harmony_Patch.logger.Error(ex); }
        }

        [HPHelper(typeof(WorkerModel), "TakeDamage", typeof(UnitModel), typeof(DamageInfo))]
        [HPTranspiler]
        public static IEnumerable<CodeInstruction> Meme_WorkerLimitBeforeDefense(IEnumerable<CodeInstruction> instructions)
        {
            var target = typeof(DamageInfo).GetMethod("GetDamageWithDefenseInfo", new[] { typeof(DefenseInfo) });
            var replacement = typeof(MemeManager).GetMethod(nameof(MemeManager.LimitBeforeDefense));
            int matches = 0;
            foreach (var code in instructions)
            {
                if (code.opcode == OpCodes.Callvirt && Equals(code.operand, target))
                {
                    matches++;
                    var loadActor = new CodeInstruction(OpCodes.Ldarg_1);
                    loadActor.labels.AddRange(code.labels);
                    yield return loadActor;
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    yield return new CodeInstruction(OpCodes.Call, replacement);
                }
                else yield return code;
            }
            if (matches != 1) throw new InvalidOperationException("Expected one WorkerModel damage/defense anchor, found " + matches);
        }

        [HPHelper(typeof(WorkerModel), "TakeDamage", typeof(UnitModel), typeof(DamageInfo))]
        [HPTranspiler]
        public static IEnumerable<CodeInstruction> Meme_WorkerTakeDamage_After(IEnumerable<CodeInstruction> instructions)//需要用trans
        {
            //要调用的方法和用于定位IL码位置的方法
            var methodInfo = MemeManager.instance.GetType().GetMethod(nameof(MemeManager.OnWorkerTakeDamage_After), BindingFlags.Instance | BindingFlags.Public, null, new Type[] { typeof(float), typeof(UnitModel), typeof(UnitModel), typeof(RwbpType) }, null);
            var rawMethodInfo = typeof(UnitEGOgiftSpace).GetMethod(nameof(UnitEGOgiftSpace.OnTakeDamage_After), BindingFlags.Instance | BindingFlags.Public, null, new Type[] { typeof(float), typeof(RwbpType) }, null);

            //要调用的方法所属的实例，如果方法不是static那么这个是必需的
            FieldInfo instance = typeof(MemeManager).GetField("_instance", BindingFlags.NonPublic | BindingFlags.Static);

            FieldInfo currentTarget = typeof(DamageInfo).GetField("type", BindingFlags.Public | BindingFlags.Instance);

            //原IL和新IL
            var codes = instructions.ToList();
            List<CodeInstruction> newCodes = [];
            IEnumerable<CodeInstruction> newCodes_copy;

            foreach (var code in codes)
            {
                newCodes.Add(code);

                if (code.opcode == OpCodes.Callvirt)//记得检查用于定位IL码的方法到底是call还是callvirt。
                {
                    if (code.operand is MethodInfo)
                    //if ((MethodInfo)code.operand == rawMethodInfo)
                    {
                        if (((MethodInfo)code.operand).Equals(rawMethodInfo))
                        {
                            
                            newCodes.Add(new CodeInstruction(OpCodes.Ldsfld, instance));//在调用一个方法前，如果这个方法不是静态方法，那么必须先向栈内压入方法的实例
                            newCodes.Add(new CodeInstruction(OpCodes.Ldloc_1));
                            newCodes.Add(new CodeInstruction(OpCodes.Ldarg_1));
                            newCodes.Add(new CodeInstruction(OpCodes.Ldarg_0));
                            newCodes.Add(new CodeInstruction(OpCodes.Ldarg_2));
                            newCodes.Add(new CodeInstruction(OpCodes.Ldfld, currentTarget));
                            newCodes.Add(new CodeInstruction(OpCodes.Callvirt, methodInfo));//调用目标方法
                        }
                    }
                }
            }

            newCodes_copy = newCodes;
            return newCodes_copy;
        }
        
        [HPHelper(typeof(CreatureModel), "TakeDamage", typeof(UnitModel), typeof(DamageInfo))]
        [HPPrefix]
        public static void Meme_CreatureTakeDamage(CreatureModel __instance, UnitModel actor, ref DamageInfo dmg, out SpecialDamageState __state)
        {
            __state = null;
            try
            {
                __state = BeginSpecial(actor, __instance, ref dmg);
                MemeManager.instance.CreatureTakeDamage(actor, __instance, dmg);
                if (__state != null && __state.dispatchAfter) dmg.min = dmg.max = dmg.GetDamage();
            }
            catch (Exception ex) { AbortSpecial(__state); __state = null; Harmony_Patch.logger.Error(ex); }
        }

        [HPHelper(typeof(CreatureModel), "TakeDamage", typeof(UnitModel), typeof(DamageInfo))]
        [HPPostfix]
        public static void Meme_CreatureSpecialAfter(CreatureModel __instance, UnitModel actor, SpecialDamageState __state)
        {
            try { EndSpecial(actor, __instance, __state); }
            catch (Exception ex) { Harmony_Patch.logger.Error(ex); }
        }

        [HPHelper(typeof(RabbitModel), "TakeDamage", typeof(UnitModel), typeof(DamageInfo))]
        [HPPrefix]
        public static void Meme_RabbitSpecialBefore(RabbitModel __instance, UnitModel actor, ref DamageInfo dmg, out SpecialDamageState __state)
        {
            __state = null;
            try
            {
                __state = BeginSpecial(actor, __instance, ref dmg);
                if (__state == null) return;
                MemeManager.instance.RabbitTakeDamage(actor, __instance, ref dmg);
                __state.hpBefore = __instance.hp;
                __state.mentalBefore = __instance.mental;
                if (__state.dispatchAfter) dmg.min = dmg.max = dmg.GetDamage();
            }
            catch (Exception ex) { AbortSpecial(__state); __state = null; Harmony_Patch.logger.Error(ex); }
        }

        [HPHelper(typeof(RabbitModel), "TakeDamage", typeof(UnitModel), typeof(DamageInfo))]
        [HPPostfix]
        public static void Meme_RabbitSpecialAfter(RabbitModel __instance, UnitModel actor, SpecialDamageState __state)
        {
            try
            {
                if (__state != null)
                {
                    MemeDamageContext.Record(__instance, Math.Max(__state.hpBefore - __instance.hp, __state.mentalBefore - __instance.mental));
                    MemeManager.instance.OnRabbitTakeDamage_After(__state.resolved, actor, __instance, __state.damage.type);
                }
                EndSpecial(actor, __instance, __state);
            }
            catch (Exception ex) { Harmony_Patch.logger.Error(ex); }
        }
        
        [HPHelper(typeof(CreatureModel), "TakeDamage", typeof(UnitModel), typeof(DamageInfo))]
        [HPTranspiler]
        public static IEnumerable<CodeInstruction> Meme_CreatureTakeDamage_After(IEnumerable<CodeInstruction> instructions)//需要用trans
        {
            //要调用的方法和用于定位IL码位置的方法
            var methodInfo = MemeManager.instance.GetType().GetMethod(nameof(MemeManager.OnCreatureTakeDamage_After), BindingFlags.Instance | BindingFlags.Public, null, new Type[] { typeof(float), typeof(UnitModel), typeof(UnitModel), typeof(RwbpType) }, null);
            var rawMethodInfo = typeof(UnitEGOgiftSpace).GetMethod(nameof(UnitEGOgiftSpace.OnTakeDamage_After), BindingFlags.Instance | BindingFlags.Public, null, new Type[] { typeof(float), typeof(RwbpType) }, null);

            //要调用的方法所属的实例，如果方法不是static那么这个是必需的
            FieldInfo instance = typeof(MemeManager).GetField("_instance", BindingFlags.NonPublic | BindingFlags.Static);

            FieldInfo currentTarget = typeof(DamageInfo).GetField("type", BindingFlags.Public | BindingFlags.Instance);

            //原IL和新IL
            var codes = instructions.ToList();
            List<CodeInstruction> newCodes = [];
            IEnumerable<CodeInstruction> newCodes_copy;

            foreach (var code in codes)
            {
                newCodes.Add(code);

                if (code.opcode == OpCodes.Callvirt)//记得检查用于定位IL码的方法到底是call还是callvirt。
                {
                    if (code.operand is MethodInfo)
                    //if ((MethodInfo)code.operand == rawMethodInfo)
                    {
                        if (((MethodInfo)code.operand).Equals(rawMethodInfo))
                        {

                            newCodes.Add(new CodeInstruction(OpCodes.Ldsfld, instance));//在调用一个方法前，如果这个方法不是静态方法，那么必须先向栈内压入方法的实例
                            newCodes.Add(new CodeInstruction(OpCodes.Ldloc_0));
                            newCodes.Add(new CodeInstruction(OpCodes.Ldarg_1));
                            newCodes.Add(new CodeInstruction(OpCodes.Ldarg_0));
                            newCodes.Add(new CodeInstruction(OpCodes.Ldarg_2));
                            newCodes.Add(new CodeInstruction(OpCodes.Ldfld, currentTarget));
                            newCodes.Add(new CodeInstruction(OpCodes.Callvirt, methodInfo));//调用目标方法
                        }
                    }
                }
            }

            newCodes_copy = newCodes;
            return newCodes_copy;
        }


        public static void Meme_OnActivateOverload()
        {
            MemeManager.instance.OnActivateOverload();
        }

    }
}
