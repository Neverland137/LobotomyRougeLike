using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Harmony;
using UnityEngine;
using WhiteNightSpace;

namespace NewGameMode
{
    public static class S1Flow
    {
        public static bool Installed { get; private set; }
        public static RogueRun Run { get; private set; }
        public static bool SessionActive { get; private set; }
        public static string TechnicalError { get; private set; }
        internal static bool Restoring { get { return restoring || closing; } }
        public static string SaveRoot { get { return Path.Combine(Application.persistentDataPath, "LobotomyRougeLike/v1"); } }
        public static string RunPath { get { return Path.Combine(SaveRoot, "Run.dat"); } }
        public static string ProfilePath { get { return Path.Combine(SaveRoot, "Profile.dat"); } }
        static Dictionary<string, object> originalWorld;
        static Dictionary<FieldInfo, object> originalFields;
        static float originalVolume, originalBgm;
        static bool originalTooltip;
        static List<CreatureMaxObserve.Angela> originalObserved;
        static GeburahBossBase boundBoss;
        static string boundRun;
        static long dyingAgent = -1;
        static bool restoring, closing, pendingGameOver, clearing, overloadForcedClear, manualEndPreserve;
        static float nextHokmaCheck;
        static int titleEndTraceFrames;
        static float titleEndTraceStarted;
        static bool loadingScreenClosed;
        static LoadingScene finalizedLoadingScene;
        static readonly Dictionary<UnityEngine.UI.Text, string> resultLabels = new Dictionary<UnityEngine.UI.Text, string>();
        public static bool CanOpenResult { get { return SessionActive && Run != null && Run.phase == "RunResult" && Run.runSettled && !Run.attemptInProgress && TechnicalError == null; } }
        public static void Trigger(string name, string detail)
        { Harmony_Patch.LogInfo("[LobotomyRougeLike] TRIGGER " + name + " run=" + (Run == null ? "none" : Run.runId) + " " + detail); }
        public static void StartTrigger(string name, string detail)
        {
            Trigger("s1r01."+name, "source=runtime initializationRevision="+(Run==null?"none":Run.InitializationRevision)+
                " opId="+(Run==null?"entry":Run.runId+":"+Run.generation)+" PRNG="+Harmony_Patch.customRandom.ExportState()+" "+detail);
        }
        // The roguelike entry is independent of the normal campaign's unlocked day.
        public static bool HasDay50Clear(int? unlockedMaxDay) { return true; }
        public static bool EntryEligible { get { return TitleEntry.Ready; } }
        static bool CheckEntryEligibility(string action)
        {
            bool ready=TitleEntry.Ready;
            StartTrigger("eligibility.completed", "action="+action+" day50Required=false allowed="+ready);
            StartTrigger("eligibility.flags", "action="+action+" endingFlagsRead=false day50Required=false allowed="+ready);
            StartTrigger("eligibility.readonly", "action="+action+" mainIo=false ready="+ready+" day50Required=false");
            return ready;
        }
        public static void Fail(Exception ex)
        {
            TechnicalError = ex.ToString(); Time.timeScale = 0; Harmony_Patch.LogError("[LobotomyRougeLike] TECHNICAL_ERROR " + ex);
            try { TechnicalDiagnostics.Capture(ex, "S1Flow.Fail"); } catch (Exception diagnostics) { try { Harmony_Patch.LogWarning("[LobotomyRougeLike] COMPAT capture failed " + diagnostics.GetType().Name); } catch { } }
            try { MinisterEffects.Cleanup(); } catch (Exception cleanup) { Harmony_Patch.LogError("[LobotomyRougeLike] minister cleanup failed " + cleanup); }
            if(SessionActive && Run!=null) try { Directory.CreateDirectory(SaveRoot); File.WriteAllText(Path.Combine(SaveRoot,"TechnicalPause.txt"),Run.runId); Trigger("save.fail_closed","technicalPause=true mainWrite=false"); } catch(Exception markerError) { Harmony_Patch.LogError("[LobotomyRougeLike] TECHNICAL_PAUSE_MARKER_FAILED manual-recovery-required "+markerError); }
            try { CompatibilityPanel.ShowErrorIfNeeded(); } catch (Exception panelError) { try { Harmony_Patch.LogWarning("[LobotomyRougeLike] COMPAT error panel failed " + panelError.GetType().Name); } catch { } }
        }
        static void Patch(HarmonyInstance h, Type target, string name, string pre = null, string post = null)
        {
            var methods = target.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static).Where(m => m.Name == name).ToArray();
            if (methods.Length != 1) throw new MissingMethodException(target.Name, name + " (unique target required)");
            MethodInfo preMethod = pre == null ? null : typeof(S1Flow).GetMethod(pre);
            MethodInfo postMethod = post == null ? null : typeof(S1Flow).GetMethod(post);
            h.Patch(methods[0], preMethod == null ? null : new HarmonyMethod(preMethod), postMethod == null ? null : new HarmonyMethod(postMethod), null);
            if (preMethod != null) CompatPatchRegistry.Record(methods[0], h.Id, preMethod, "Prefix");
            if (postMethod != null) CompatPatchRegistry.Record(methods[0], h.Id, postMethod, "Postfix");
            Harmony_Patch.LogInfo("[LobotomyRougeLike] HOOK " + target.Name + "." + name);
        }
        public static void Install()
        {
            FurnaceRuntime.SelfCheck();
            var h = HarmonyInstance.Create("ykmt.NewGameMode.S1");
            Patch(h, typeof(GlobalGameManager), "SaveData", "SaveFromGame");
            Patch(h, typeof(GlobalGameManager), "SaveGlobalData", "SaveFromGame");
            Patch(h, typeof(GlobalGameManager), "Awake", null, "Bootstrap");
            Patch(h, typeof(NewTitleScript), "Start", null, "TitleReady");
            Patch(h, typeof(AlterTitleController), "Start", null, "TitleReady");
            Patch(h, typeof(LoadingScreen), "LoadScene", null, "LoadingSceneRequestTrace");
            Patch(h, typeof(TitleEndScene), "OnEnable", null, "TitleEndEnableTrace");
            Patch(h, typeof(TitleEndScene), "Update", null, "TitleEndUpdateTrace");
            Patch(h, typeof(DayEndScene), "Update", null, "LoadingSceneFinalizeTrace");
            Patch(h, typeof(StoryEndScene), "Update", null, "LoadingSceneFinalizeTrace");
            Patch(h, typeof(ContinueLoadingScene), "Update", null, "LoadingSceneFinalizeTrace");
            Patch(h, typeof(DefaultEndScene), "Update", null, "LoadingSceneFinalizeTrace");
            Patch(h, typeof(DeployUI), "OnClickStartGame", "StartClickPrefix");
            Patch(h, typeof(EscapeUI), "OpenWindow", null, "EscapeOpened");
            Patch(h, typeof(EscapeUI), "OnClickButton", "EscapeClickPrefix");
            Patch(h, typeof(GameManager), "InitGame", "PrepareDeploymentPrefix");
            Patch(h, typeof(GameManager), "StartStage", null, "InitMemeScene");
            Patch(h, typeof(SefiraMapLayer), "LoadLayerAsync", "MapLayerLoadPrefix");
            Patch(h, typeof(GameManager), "Start", null, "GameManagerStartTrace");
            Patch(h, typeof(GameManager), "StartGame", "StartAttempt", "StartedAttempt");
            Patch(h, typeof(GameManager), "ClearAction", "ClearPrefix", "ClearPostfix");
            Patch(h, typeof(GameManager), "ExitStage", "NextDayPrefix");
            Patch(h, typeof(ResultScreen), "OnSuccessManagement", null, "ResultShown");
            Patch(h, typeof(ResultScreen.ReportButton), "OnPointerClick", "ReportClickPrefix", "ReportClickPostfix");
            Patch(h, typeof(ResultScreen), "OnMoveNextStage", "MoveResultPrefix");
            Patch(h, typeof(GameManager), "ReturnToTitle", "ReturnPrefix");
            Patch(h, typeof(GameManager), "ReturnToIntro", "ReturnPrefix");
            Patch(h, typeof(GameManager), "ReturnToCheckPoint", "RetryPrefix");
            Patch(h, typeof(GameManager), "MoveToCredit", "MainIoPrefix");
            Patch(h, typeof(GameManager), "RestartGame", "RetryPrefix");
            Patch(h, typeof(GameSceneController), "OnClickRestart", "NativeRetryPrefix");
            Patch(h, typeof(GameSceneController), "ButtonSelect", "RetryButtonPrefix");
            Patch(h, typeof(Sefira), "OnAgentCannotControll", null, "GameOverPostfix");
            Patch(h, typeof(AgentModel), "OnDie", "DeathPrefix", "DeathPostfix");
            Patch(h, typeof(CreatureModel), "AddCreatureSuccessCube", "PeaceCubePrefix", "PeaceCubePostfix");
            Patch(h, typeof(OrdealManager), "AddCreature_Mod", null, "LeisureOrdealCreaturePostfix");
            Patch(h, typeof(OrdealManager), "ActivateOrdeal", null, "DifficultyOrdealExtra");
            Patch(h, typeof(InventoryModel), "RemoveEquipment", "DestroyPrefix");
            Patch(h, typeof(InventoryModel), "CheckEquipmentCount_Mod", "CheckEquipmentCountSafePrefix");
            Patch(h, typeof(StageTypeInfo), "GetEnergyNeed", null, "EnergyPostfix");
            Patch(h, typeof(GlobalGameManager), "OnApplicationQuit", "QuitPrefix");
            foreach (string name in new[] { "SaveEtcData", "SaveUnlimitData", "SaveStateData", "RemoveEtcData", "RemoveUnlimitData", "RemoveSaveData", "LoadGlobalData" })
                Patch(h, typeof(GlobalGameManager), name, "MainIoPrefix");
            Patch(h, typeof(GlobalGameManager), "ExistEtcData", "EtcExistsPrefix");
            foreach (string name in new[] { "SaveDelAgentData", "SaveCustomAgentData", "LoadDelAgentData", "LoadCustomAgentData", "RemoveDelAgentData", "RemoveCustomAgentData" })
                Patch(h, typeof(AgentManager), name, "MainIoPrefix");
            Patch(h, typeof(AgentManager), "AddPermantelyDeleteAgent", "MainIoPrefix");
            Patch(h, typeof(GlobalGameManager), "RemoveGlobalData", "MainIoPrefix");
            Patch(h, typeof(GlobalEtcDataModel), "UpdateUnlockedMaxDay", "MainIoPrefix");
            foreach (string name in new[] { "CreateEquipment_Mod", "CreateEquipmentForcely_Mod" })
            {
                var args = name == "CreateEquipment_Mod" ? new[] { typeof(LobotomyBaseMod.LcId), typeof(long) } : new[] { typeof(LobotomyBaseMod.LcId) };
                var method = typeof(InventoryModel).GetMethod(name, args);
                if (method == null) throw new MissingMethodException("InventoryModel", name);
                MethodInfo transpiler = typeof(S1Preset).GetMethod("EquipmentScriptResolution");
                h.Patch(method, null, null, new HarmonyMethod(transpiler));
                CompatPatchRegistry.Record(method, h.Id, transpiler, "Transpiler");
                Harmony_Patch.LogInfo("[LobotomyRougeLike] HOOK " + name + " assembly-context-preserved=true");
            }
            Notice.instance.Observe(NoticeName.OnStageStart, new NoticeReciever(StageNotice));
            MinisterEffects.Install(h);
            SpecialRoute.Install(h);
            AnnouncementRuntime.Install();
            CompatRuntime.Install();
            Installed = true;
        }
        public static void LoadingSceneRequestTrace(LoadingScreen __instance, string sceneName)
        {
            try
            {
                Trigger("scene.load.request", "target=" + sceneName + " transition=" + (GlobalGameManager.instance == null ? "null" : GlobalGameManager.instance.loadingScene) +
                    " active=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name +
                    " screenActive=" + (__instance != null && __instance.gameObject.activeInHierarchy) +
                    " current=" + (__instance == null || __instance.currentLoadingScene == null ? "null" : __instance.currentLoadingScene.GetType().Name));
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] scene.load.request trace failed " + ex); }
        }
        public static void TitleEndEnableTrace(TitleEndScene __instance)
        {
            titleEndTraceFrames = 0; titleEndTraceStarted = Time.realtimeSinceStartup;
            loadingScreenClosed = false; finalizedLoadingScene = null;
            Trigger("scene.title_end.enable", "active=" + (__instance != null && __instance.gameObject.activeInHierarchy) + " time=" + titleEndTraceStarted);
        }
        public static void TitleEndUpdateTrace(TitleEndScene __instance)
        {
            if (!ModeSafety.IsRogue || __instance == null) return;
            try
            {
                var finalizeScreen = GlobalGameManager.instance == null ? null : GlobalGameManager.instance.loadingScreen;
                if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Main" && finalizeScreen != null && !finalizeScreen.isLoading && finalizeScreen.gameObject.activeInHierarchy)
                {
                    if (finalizeScreen.currentLoadingScene != null) finalizeScreen.currentLoadingScene.gameObject.SetActive(false);
                    finalizeScreen.gameObject.SetActive(false);
                    if (GlobalGameManager.instance != null) GlobalGameManager.instance.isLoaded = false;
                    finalizedLoadingScene = __instance;
                    if (!loadingScreenClosed)
                    {
                        loadingScreenClosed = true;
                        Trigger("scene.loading.finalize", "source=TitleEndScene.Update screenLoading=false screenHidden=true");
                    }
                    return;
                }
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] scene.loading.finalize failed " + ex); }
            if (++titleEndTraceFrames % 60 != 0) return;
            var map = SefiraMapLayer.instance;
            var screen = GlobalGameManager.instance == null ? null : GlobalGameManager.instance.loadingScreen;
            var graph = MapGraph.instance;
            Trigger("scene.title_end.state", "frame=" + titleEndTraceFrames + " elapsed=" + (Time.realtimeSinceStartup - titleEndTraceStarted).ToString("0.0") +
                " activeScene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name +
                " isLoading=" + __instance.isLoading + " loadingScene=" + __instance.loadingScene + " layerInited=" + __instance.layerInited +
                " mapLoading=" + (map != null && map.nowLoading) + " passages=" + (graph == null ? -1 : graph.GetPassageObjectList().Length) +
                " screenLoading=" + (screen != null && screen.isLoading) + " screenActive=" + (screen != null && screen.gameObject.activeInHierarchy) +
                " current=" + (screen == null || screen.currentLoadingScene == null ? "null" : screen.currentLoadingScene.GetType().Name) +
                " deploy=" + (DeployUI.instance != null));
        }
        public static void LoadingSceneFinalizeTrace(LoadingScene __instance)
        {
            try
            {
                if (!ModeSafety.IsRogue || __instance == null || GlobalGameManager.instance == null || GlobalGameManager.instance.loadingScreen == null) return;
                var screen = GlobalGameManager.instance.loadingScreen;
                if (screen.isLoading || !screen.gameObject.activeInHierarchy || screen.currentLoadingScene != __instance) return;
                if (finalizedLoadingScene != __instance) loadingScreenClosed = false;
                if (__instance.gameObject.activeInHierarchy) __instance.gameObject.SetActive(false);
                screen.gameObject.SetActive(false);
                GlobalGameManager.instance.isLoaded = false;
                if (!loadingScreenClosed)
                {
                    loadingScreenClosed = true;
                    finalizedLoadingScene = __instance;
                    Trigger("scene.loading.finalize", "source=" + __instance.GetType().Name + ".Update screenLoading=false screenHidden=true activeScene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
                }
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] scene.loading.finalize failed " + ex); }
        }
        public static void GameManagerStartTrace(GameManager __instance)
        {
            if (!ModeSafety.IsRogue) return;
            Trigger("scene.main.start", "activeScene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " deploy=" + (DeployUI.instance != null) + " state=" + (__instance == null ? "null" : __instance.state));
        }
        public static bool CheckEquipmentCountSafePrefix(LobotomyBaseMod.LcId id, ref bool __result)
        {
            if (!ModeSafety.IsRogue) return true;
            try
            {
                if (id == null || EquipmentTypeList.instance == null || EquipmentTypeList.instance.GetData_Mod(id) == null)
                {
                    __result = false;
                    Trigger("inventory.check.skip", "reason=missing-equipment-data id=" + (id == null ? "null" : id.ToString()));
                    return false;
                }
            }
            catch (Exception ex)
            {
                __result = false;
                Harmony_Patch.LogError("[LobotomyRougeLike] inventory.check.skip failed " + ex);
                return false;
            }
            return true;
        }
        public static void Bootstrap() { try { S1Panel.Ensure(); AnnouncementEntry.Ensure(); } catch (Exception ex) { Fail(ex); } }
        public static bool MapLayerLoadPrefix(SefiraMapLayer __instance)
        {
            if (!ModeSafety.IsRogue || __instance == null) return true;
            Trigger("scene.map_load.request", "existing=" + __instance.nowLoading + " activeScene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " passages=" + (MapGraph.instance == null ? -1 : MapGraph.instance.GetPassageObjectList().Length));
            if (!__instance.nowLoading) return true;
            Trigger("scene.map_load_duplicate", "source=SefiraMapLayer.LoadLayerAsync skipped=true existing=true");
            return false;
        }
        public static void TitleReady()
        { try { ApplyTitleVersion(); S1Panel.Ensure(); TitleEntry.Ensure(); AnnouncementEntry.Ensure(); Trigger("title.ready", "scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + " day50Required=false endingRequired=false modVersion=" + Harmony_Patch.VERSION); } catch (Exception ex) { Fail(ex); } }
        static readonly HashSet<int> titleVersionAdjusted = new HashSet<int>();
        static bool titleVersionWaitLogged;
        public static void ApplyTitleVersion()
        {
            string version = Harmony_Patch.VERSION;
            if (string.IsNullOrEmpty(version)) version = "unknown";
            string line = "RougeLike v" + version;
            var title = NewTitleScript.instance;
            if (title != null) AppendTitleVersion(title.GameVersionChecker, line);
            var alter = AlterTitleController.Controller;
            if (alter != null) AppendTitleVersion(alter.GameVersionChecker, line);
        }
        static bool HasTitleVersion(string text)
        {
            return text.Contains("RougeLike v");
        }
        static void AppendTitleVersion(UnityEngine.UI.Text label, string line)
        {
            // Start can be skipped or overwritten by another mod's title patch.
            // S1Panel.Update calls this every frame at the title as a fallback.
            if (label == null || string.IsNullOrEmpty(label.text) || HasTitleVersion(label.text)) return;
            // GameVersionChecker uses Best Fit. Appending a third line without
            // locking the current used size makes Unity shrink the whole label.
            // Capture the size actually used for the native two-line text, then
            // disable Best Fit so the original text keeps its size. The version
            // line is allowed to wrap naturally.
            if (label.resizeTextForBestFit)
            {
                var generator = label.cachedTextGenerator;
                int used = generator == null ? 0 : generator.fontSizeUsedForBestFit;
                if (used <= 0)
                {
                    // Wait for the native two-line text to be generated. Using
                    // label.fontSize here is wrong: Best Fit uses resizeTextMaxSize,
                    // so the fallback can be much smaller than the original.
                    if (!titleVersionWaitLogged)
                    {
                        titleVersionWaitLogged = true;
                        Trigger("title.version.wait", "fontSize=" + label.fontSize + " min=" + label.resizeTextMinSize + " max=" + label.resizeTextMaxSize + " used=" + used);
                    }
                    return;
                }
                label.resizeTextForBestFit = false;
                label.fontSize = used;
            }
            label.verticalOverflow = UnityEngine.VerticalWrapMode.Overflow;
            if (titleVersionAdjusted.Add(label.GetInstanceID()))
            {
                label.rectTransform.sizeDelta += new Vector2(0f, 25f);
                label.rectTransform.localPosition += new Vector3(0f, -12.5f, 0f);
            }
            label.text += "\n" + line;
            Trigger("title.version", "label=" + line + " appended=true source=title-start-or-update fontSize=" + label.fontSize + " bestFit=" + label.resizeTextForBestFit);
        }
        // 新开局前调用原版 stage 释放链（下一天 / 重开本日 / 返回标题 / 退出游戏共用 GameManager.Release）。
        // 返标题时 GameManager 可能已被销毁，此时直接对原版静态管理器调用同一批 OnStageRelease。
        static void ReleasePreviousStage(string source = "new-run")
        {
            try
            {
                var manager = GameManager.currentGameManager;
                if (manager == null && Resources.FindObjectsOfTypeAll<GameManager>().Length > 0) manager = Resources.FindObjectsOfTypeAll<GameManager>()[0];
                var method = typeof(GameManager).GetMethod("Release", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (manager != null && method != null)
                {
                    try
                    {
                        method.Invoke(manager, null);
                        Trigger("stage.release", "source=" + source + " method=GameManager.Release");
                        return;
                    }
                    catch (TargetInvocationException ex)
                    {
                        var inner = ex.InnerException ?? ex;
                        Harmony_Patch.LogWarning("[LobotomyRougeLike] stage.release.manager_failed " + inner.GetType().Name + " " + (inner.Message ?? "").Replace(' ', '_') + "; staticFallback=true source=" + source);
                    }
                }
                // 管理器已随旧场景销毁或外部模组在 Release 中抛错：逐个调用原版静态单例的释放入口。
                int released = ReleaseStaticManagers();
                Trigger("stage.release", "source=" + source + " method=static-managers released=" + released);
            }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] stage release failed " + ex); }
        }
        static int ReleaseStaticManagers()
        {
            int released = 0;
            try { if (CreatureManager.instance != null) { CreatureManager.instance.OnStageRelease(); released++; } } catch (Exception e) { Harmony_Patch.LogWarning("[LobotomyRougeLike] creature release failed " + e.GetType().Name + " " + (e.Message ?? "").Replace(' ', '_')); }
            try { if (OrdealManager.instance != null) { OrdealManager.instance.OnStageRelease(); released++; } } catch (Exception e) { Harmony_Patch.LogWarning("[LobotomyRougeLike] ordeal release failed " + e.GetType().Name + " " + (e.Message ?? "").Replace(' ', '_')); }
            try { if (SpecialEventManager.instance != null) { SpecialEventManager.instance.OnStageRelease(); released++; } } catch (Exception e) { Harmony_Patch.LogWarning("[LobotomyRougeLike] event release failed " + e.GetType().Name + " " + (e.Message ?? "").Replace(' ', '_')); }
            try { if (AgentManager.instance != null) { AgentManager.instance.OnStageRelease(); released++; } } catch (Exception e) { Harmony_Patch.LogWarning("[LobotomyRougeLike] agent release failed " + e.GetType().Name + " " + (e.Message ?? "").Replace(' ', '_')); }
            try { if (OfficerManager.instance != null) { OfficerManager.instance.OnStageRelease(); released++; } } catch (Exception e) { Harmony_Patch.LogWarning("[LobotomyRougeLike] officer release failed " + e.GetType().Name + " " + (e.Message ?? "").Replace(' ', '_')); }
            try { if (RabbitManager.instance != null) { RabbitManager.instance.OnStageRelease(); released++; } } catch (Exception e) { Harmony_Patch.LogWarning("[LobotomyRougeLike] rabbit release failed " + e.GetType().Name + " " + (e.Message ?? "").Replace(' ', '_')); }
            try { if (PlayerModel.emergencyController != null) { PlayerModel.emergencyController.OnStageRelease(); released++; } } catch (Exception e) { Harmony_Patch.LogWarning("[LobotomyRougeLike] emergency release failed " + e.GetType().Name + " " + (e.Message ?? "").Replace(' ', '_')); }
            try { if (BgmManager.instance != null) { BgmManager.instance.OnStageRelease(); released++; } } catch (Exception e) { Harmony_Patch.LogWarning("[LobotomyRougeLike] bgm release failed " + e.GetType().Name + " " + (e.Message ?? "").Replace(' ', '_')); }
            try { if (GlobalBullet.GlobalBulletManager.instance != null) { GlobalBullet.GlobalBulletManager.instance.OnStageRelease(); released++; } } catch (Exception e) { Harmony_Patch.LogWarning("[LobotomyRougeLike] bullet release failed " + e.GetType().Name + " " + (e.Message ?? "").Replace(' ', '_')); }
            try { if (OverlayManager.Instance != null) { OverlayManager.Instance.ClearOverlay(); OverlayManager.Instance.SaveState(); released++; } } catch (Exception e) { Harmony_Patch.LogWarning("[LobotomyRougeLike] overlay reset failed " + e.GetType().Name + " " + (e.Message ?? "").Replace(' ', '_')); }
            try { if (CameraMover.instance != null) { CameraMover.instance.SetSettingToDefault(); } } catch (Exception e) { Harmony_Patch.LogWarning("[LobotomyRougeLike] camera reset failed " + e.GetType().Name + " " + (e.Message ?? "").Replace(' ', '_')); }
            try { Notice.instance.Send(NoticeName.OnReleaseGameManager, new object[0]); } catch (Exception e) { Harmony_Patch.LogWarning("[LobotomyRougeLike] release notice failed " + e.GetType().Name + " " + (e.Message ?? "").Replace(' ', '_')); }
            return released;
        }

        static void EnterSession()
        {
            if (SessionActive) throw new InvalidOperationException("Session already active");
            originalWorld = S1Preset.Capture();
            var sceneData=GlobalGameManager.instance.sceneDataSaver;originalVolume=sceneData.currentVolume;originalBgm=sceneData.currentBgmVolume;originalTooltip=sceneData.tooltipState;originalObserved=new List<CreatureMaxObserve.Angela>(sceneData.maxObservedCreauture);sceneData.maxObservedCreauture.Clear();
            originalFields = new Dictionary<FieldInfo, object>();
            foreach (var f in typeof(GlobalGameManager).GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                if (Array.IndexOf(new[] { "gameMode", "isPlayingTutorial", "bPlayingGame", "calcTime", "playTime", "saveState", "lastLoaded" }, f.Name) >= 0) originalFields.Add(f, f.GetValue(GlobalGameManager.instance));
            SessionActive = true; TechnicalError = null;
            GlobalGameManager.instance.gameMode = Harmony_Patch.rougeLike;
            StartTrigger("save.isolation", "sessionActive=true guardInstalled="+ModeSafety.Installed+" mainIoAllowed=false");
        }
        static int RecoverInterruptedDaily(RogueRun loaded)
        {
            int recovered = 0;
            foreach (var grant in loaded.daily.events)
                if (grant != null && (grant.phase == "intent" || grant.phase == "applying" || grant.phase == "error"))
                { grant.phase = "empty"; recovered++; }
            foreach (var task in loaded.daily.tasks)
                if (task != null && task.grant != null && (task.grant.phase == "intent" || task.grant.phase == "applying" || task.grant.phase == "error"))
                { task.grant.phase = "empty"; task.rewardClaimed = true; recovered++; }
            return recovered;
        }
        public static bool HasRun { get { return File.Exists(RunPath) || File.Exists(RunPath + ".previous"); } }
        public static bool Begin(uint seed, bool discardConfirmed)
        { Trigger("entry.rejected", "reason=minister-selection-required draws=0"); return false; }
        public static bool BeginWithMinister(uint seed, bool discardConfirmed, string minister, int difficulty = 1)
        {
            uint entryRandom=Harmony_Patch.customRandom.ExportState();
            bool committed=false;
            try
            {
                if (SessionActive) { Trigger("entry.rejected", "reason=active-session"); return false; }
                if (!MinisterEffects.IsMinister(minister)) { Trigger("entry.rejected", "reason=invalid-minister draws=0"); return false; }
                if (difficulty < -5 || difficulty > 15 || difficulty == 0) { Trigger("entry.rejected", "reason=invalid-difficulty draws=0"); return false; }
                if (!CheckEntryEligibility("new")) return false;
                if (HasRun && !discardConfirmed) { Trigger("entry.rejected", "reason=active-run-confirmation"); StartTrigger("seed.noop", "action=new-confirmation draws=0"); return false; }
                ReleasePreviousStage();
                EnterSession();
                Run = new RogueRun { seed = seed, initializationRevision = RogueRun.StartupRevision, ministerId = minister, difficulty = Math.Max(0, Math.Min(14, difficulty - 1)), difficultyLevel = difficulty };
                Trigger("difficulty.selection", "level=" + difficulty + " saved=true");
                // Synchronous native notices must not save a partially generated new world.
                restoring=true;
                try { S1Preset.Create(seed); }
                finally { restoring=false; }
                Run.starterChoices = new int[0];
                Run.starterSelected = 0;
                Run.emotionChoice = -1; Run.emotionSelected = false;
                Run.world = S1Preset.Capture(); Save();
                committed=true;
                SpecialRoute.NewRun();
                MinisterEffects.Log("selection", "selected=" + minister + " lockedForRun=true");
                MinisterEffects.Log("seed", "seed=" + seed + " after=" + Run.randomState + " scope=same-version-minister-catalog-actions");
                Trigger("run.start", "source=title-button seed=" + seed + " runDay=1 internalDay=30 staff="+AgentManager.instance.GetAllAgentCount()+" equips="+InventoryModel.Instance.GetAllEquipmentList().Count+" creatures=20 mainTemplate=false initializationRevision="+Run.InitializationRevision);
                StartTrigger("seed.initial", "seed="+seed+" prngBefore="+entryRandom+" prngAfter="+Run.randomState+" scope=same-version-catalog-and-actions");
                StartTrigger("save.new", "createdOnce=true committed=true staff="+AgentManager.instance.GetAllAgentCount()+" equipment="+InventoryModel.Instance.GetAllEquipmentList().Count);
                Trigger("run.day_mapping", "day="+Run.runDay+" internalDay="+PlayerModel.instance.GetDay());
                LoadMain("TitleEndScene"); return true;
            }
            catch (Exception ex) { AbortEntry(entryRandom); Fail(ex); StartTrigger("entry.rollback", "action=new committed="+committed+" previousWorldRestored="+(!SessionActive)+" prngBefore="+entryRandom+" files=atomic-save-generations"); return false; }
        }
        static void AbortEntry(uint entryRandom)
        {
            try { if (SessionActive && originalWorld != null) RestoreOriginal(); }
            catch (Exception ex)
            {
                Harmony_Patch.LogError("[LobotomyRougeLike] entry rollback failed " + ex);
                restoring = false; closing = false; SessionActive = false; Run = null; originalWorld = null; originalFields = null; originalObserved = null;
            }
            finally { Harmony_Patch.customRandom.ImportState(entryRandom); }
        }
        public static bool Continue()
        {
            uint entryRandom=Harmony_Patch.customRandom.ExportState();
            try
            {
                if (SessionActive) return false;
                if (!CheckEntryEligibility("continue")) return false;
                var loaded = RogueSave.Read<RogueRun>(RunPath, () => null);
                if (loaded == null) { Trigger("continue.rejected", "reason=missing"); return false; }
                if(loaded.contractVersion!="S1-2" || !RogueRun.IsSupportedRevision(loaded.InitializationRevision)) { Trigger("continue.rejected", "reason=unsupported-run-revision filesPreserved=true newRunRequired=true"); MinisterEffects.Log("save.legacy", "supported=false filesPreserved=true migration=false"); return false; }
                loaded.Validate();
                int recoveredDaily = RecoverInterruptedDaily(loaded);
                loaded.Validate();
                if (!loaded.daily.CanResume || !loaded.shop.CanResume || !loaded.special.CanResume) throw new IOException("Unfinished grant/shop/special/day-end; files preserved, no side effects replayed");
                ReleasePreviousStage();
                EnterSession(); Run = loaded;
                if (recoveredDaily > 0) { Run.generation++; RogueSave.Write(RunPath, Run); Trigger("continue.recovery", "dailyInterruptedGrants=" + recoveredDaily + " replay=false rewardDiscarded=true"); }
                MinisterEffects.Log("save.legacy", "revision=" + Run.InitializationRevision + " oldMigration=false");
                StartTrigger("save.compatibility", "schema=2 contract=S1-2 revision="+Run.InitializationRevision+" reinitialized=false retryUsed="+Run.retryUsed);
                string marker=Path.Combine(SaveRoot,"TechnicalPause.txt");
                bool technical=File.Exists(marker)&&File.ReadAllText(marker).Trim()==Run.runId;
                // A management day cannot be resumed after leaving the process. It is
                // finalized immediately; pre-management snapshots remain untouched.
                if (Run.attemptInProgress)
                {
                    EndForManualEnd(technical ? "quit-after-management-technical" : "quit-after-management");
                }
                else if (Run.phase == "RetryRestore")
                {
                    Run.phase = "Deploy"; Run.retryUsed = 0; Run.retryOffered = false; Run.world = S1Preset.Capture(); Save();
                    Trigger("run.retry_legacy_cleared", "source=continue phase=Deploy retryRules=replaced");
                }
                else if (Run.phase != "RunResult")
                {
                    restoring = true; try { S1Preset.Apply(Run.world, Run); } finally { restoring = false; }
                }
                GlobalGameManager.instance.gameMode = Harmony_Patch.rougeLike;
                if (Run.phase == "RunResult")
                {
                    if (!Run.runSettled) SettleFinal();
                    restoring = true; try { S1Preset.Apply(Run.world, Run); } finally { restoring = false; }
                    S1Panel.ShowResult();
                    Trigger("run.continue_result_only", "source=title-button resultOnly=true");
                    if(technical && File.Exists(marker)) File.Delete(marker);
                    Trigger("run.continue", "source=title-button phase=RunResult day=" + Run.runDay + " retryUsed=" + Run.retryUsed);
                    return true;
                }
                if(technical && File.Exists(marker)) File.Delete(marker);
                Trigger("run.continue", "source=title-button phase=" + Run.phase + " day=" + Run.runDay + " retryUsed=" + Run.retryUsed);
                StartTrigger("save.continue", "phase="+Run.phase+" day="+Run.runDay+" reinitialized=false worldPRNG="+Run.world["random"]);
                LoadMain(Run.phase=="DayChoice"?"DayEndScene":"ContinueLoadingScene",Run.phase=="DayChoice"?"StoryV2":"Main"); return true;
            }
            catch (Exception ex) { AbortEntry(entryRandom); Fail(ex); StartTrigger("entry.rollback", "action=continue previousWorldRestored="+(!SessionActive)+" prngBefore="+entryRandom+" filesPreserved=true"); return false; }
        }
        internal static void LoadMain(string transition, string target = "Main")
        {
            GlobalGameManager.instance.gameMode = Harmony_Patch.rougeLike;
            GlobalGameManager.instance.isPlayingTutorial = false;
            typeof(GlobalGameManager).GetField("bPlayingGame", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(GlobalGameManager.instance, true);
            GlobalGameManager.instance.isLoaded = false;
            var screen = GlobalGameManager.instance.loadingScreen;
            LoadingScene selected = transition == "TitleEndScene" ? (LoadingScene)screen.titleEndScene : transition == "ContinueLoadingScene" ? (LoadingScene)screen.continueLoadingScene : transition == "StoryEndScene" ? (LoadingScene)screen.storyEndScene : screen.dayEndScene;
            selected.gameObject.SetActive(false); selected.loadingScene = true; selected.layerInited = false;
            GlobalGameManager.instance.loadingScene = transition;
            Time.timeScale = 1; GlobalGameManager.instance.loadingScreen.LoadScene(target);
        }
        static void HighWater()
        {
            Run.agentHighWater = Math.Max(Run.agentHighWater, Convert.ToInt32(AgentManager.instance.GetSaveData()["nextInstId"]));
            Run.equipmentHighWater = Math.Max(Run.equipmentHighWater, Convert.ToInt64(InventoryModel.Instance.GetGlobalSaveData()["nextInstanceId"]));
            Run.memeHighWater = Math.Max(Run.memeHighWater, MemeManager.instance._nextInstanceId);
            Run.unitHighWater = Math.Max(Run.unitHighWater, Convert.ToInt64(GlobalEtcDataModel.instance.GetGlobalSaveData()["nextUnitInstanceId"]));
        }
        internal static void Save()
        { HighWater(); Run.randomState = Harmony_Patch.customRandom.ExportState(); Run.Validate(); Run.generation++; RogueSave.Write(RunPath, Run); Trigger("save.generation", "schema=2 generation="+Run.generation+" checksum=SHA256 previous=true phase="+Run.phase); }
        internal static void SaveMinisterChanges()
        { if (!Run.attemptInProgress && (Run.phase == "Deploy" || Run.phase == "DayChoice")) Run.world = S1Preset.Capture(); Save(); }
        internal static void SaveDayLoopChanges() { Run.world = S1Preset.Capture(); Save(); }
        public static bool SaveFromGame()
        {
            if (!SessionActive) return !ModeSafety.IsRogue;
            if (restoring || closing || Run == null) return false;
            try { if (!Run.attemptInProgress && (Run.phase == "Deploy" || Run.phase == "DayChoice")) Run.world = S1Preset.Capture(); Save(); Trigger("save.run", "phase=" + Run.phase + " mainWrite=false"); }
            catch (Exception ex) { Fail(ex); }
            return false;
        }
        public static void StageNotice(params object[] args)
        { try { if (SessionActive && Run != null && Run.attemptInProgress) Trigger("attempt.stage_notice", "source=NoticeName.OnStageStart day="+Run.runDay); } catch (Exception ex) { Fail(ex); } }
        public static void PrepareDeploymentPrefix()
        {
            try { if (ModeSafety.IsRogue && SessionActive && Run != null && Run.phase == "Deploy" &&
                (Run.runDay == 4 || Run.runDay == 5) && Run.special.route == "hokma") SpecialRoute.PrepareDeployment(); }
            catch (Exception ex) { Fail(ex); }
        }
        public static void InitMemeScene()
        {
            try
            {
                if (!ModeSafety.IsRogue) return;
                Meme_Patch.InitMemeScene(); SpecialRoute.PrepareDeployment();
                var screen = GlobalGameManager.instance == null ? null : GlobalGameManager.instance.loadingScreen;
                Trigger("scene.deploy.init", "activeScene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name +
                    " deploy=" + (DeployUI.instance != null) + " startAble=" + (DeployUI.instance != null && DeployUI.instance.StartAble) +
                    " screenLoading=" + (screen != null && screen.isLoading) + " screenActive=" + (screen != null && screen.gameObject.activeInHierarchy) +
                    " current=" + (screen == null || screen.currentLoadingScene == null ? "null" : screen.currentLoadingScene.GetType().Name) +
                    " mapLoading=" + (SefiraMapLayer.instance != null && SefiraMapLayer.instance.nowLoading));
            }
            catch (Exception ex) { Fail(ex); }
        }
        public static void EscapeOpened() { try { if (ModeSafety.IsRogue) { Meme_Patch.TurnRestartToMemeSceneText(); S1PresetPools.NoCheckPointButton_EscapeUI(); PageTransition.BindButtons(EscapeUI.instance.MiddleAreaControl.transform.GetChild(0).gameObject); Trigger("escape.meme_label", "source=EscapeUI.OpenWindow archivedSlot=0 checkpointHidden=true"); } } catch (Exception ex) { Fail(ex); } }
        public static bool EscapeClickPrefix(int index)
        { try { if (!ModeSafety.IsRogue || index != 0) return true; InitMemeScene(); Meme_Patch.TurnRestartToMemeScene(); Trigger(MemeManager.memeScene != null && MemeManager.memeScene.activeSelf ? "escape.meme_open" : "escape.meme_open_failed", "source=EscapeUI.OnClickButton slot=0 retryCharged=false"); return false; } catch (Exception ex) { Fail(ex); return false; } }
        public static bool StartClickPrefix()
        {
            if (!SessionActive) return true;
            try { if (TechnicalError != null) return false; if (Run.phase == "Deploy" && EmotionRuntime.Selectable(Run.runDay) && !Run.emotionSelected) { S1Panel.ShowEmotion(); return false; } return true; }
            catch (Exception ex) { Fail(ex); return false; }
        }
        public static bool SelectEmotion(int choice)
        {
            try
            {
                if (!SessionActive || Run == null || !EmotionRuntime.Select(Run, (EmotionChoice)choice)) return false;
                Save(); Trigger("emotion.select", "day=" + Run.runDay + " choice=" + choice + " usedMask=" + Run.emotionUsedMask + " pause=true"); return true;
            }
            catch (Exception ex) { Fail(ex); return false; }
        }
        public static void PeaceCubePrefix(CreatureModel __instance, ref int __state)
        {
            __state = -1;
            try
            {
                if (!ModeSafety.IsRogue || !DayLoop.Active || Run == null || __instance == null || __instance.observeInfo == null ||
                    !Run.emotionSelected || Run.emotionChoice != (int)EmotionChoice.Peace || Run.runDay > 4) return;
                __state = __instance.observeInfo.cubeNum;
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] emotion.peace prefix failed " + ex); }
        }
        public static void PeaceCubePostfix(CreatureModel __instance, int __state)
        {
            try
            {
                if (__state < 0 || __instance == null || __instance.observeInfo == null) return;
                int gained = Math.Max(0, __instance.observeInfo.cubeNum - __state);
                int bonus = gained <= 0 ? 0 : Math.Max(0, (int)Math.Round(gained * 1.5f, MidpointRounding.AwayFromZero));
                __instance.observeInfo.cubeNum = Math.Min(999, __state + bonus);
                Trigger("emotion.peace.pebox", "day=" + (Run == null ? 0 : Run.runDay) + " creature=" + __instance.instanceId + " baseDelta=" + gained + " bonusDelta=" + bonus + " multiplier=150%");
            }
            catch (Exception ex) { Harmony_Patch.LogError("[LobotomyRougeLike] emotion.peace postfix failed " + ex); }
        }
        public static void LeisureOrdealCreaturePostfix(OrdealBase ordealBase, OrdealCreatureModel __result)
        {
            try
            {
                if (EmotionRuntime.LeisureOrdeal == null || !ReferenceEquals(EmotionRuntime.LeisureOrdeal, ordealBase) || __result == null) return;
                int before = __result.baseMaxHp;
                __result.baseMaxHp = Math.Max(1, before / 2);
                __result.hp = Math.Min(__result.hp, __result.baseMaxHp);
                Trigger("emotion.leisure.ordeal_half", "creature=" + __result.instanceId + " beforeMax=" + before + " afterMax=" + __result.baseMaxHp + " hp=" + __result.hp);
            }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] leisure ordeal half-hp failed " + ex.GetType().Name); }
        }

        public static void DifficultyOrdealExtra(OrdealBase ordeal, bool __result)
        {
            try
            {
                if (!__result || !SessionActive || Run == null || ordeal == null || DifficultyRules.Current != 15) return;
                if (ordeal is OutterGodMidnightOrdeal) AddExtraTombstone(ordeal);
                else if (ordeal is FixerOrdeal && ordeal.level == OrdealLevel.DUSK) AddExtraFixer(ordeal);
            }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] difficulty 15 extra ordeal spawn failed " + ex.GetType().Name); }
        }

        static MapNode RandomOrdealNode()
        {
            var nodes = new List<MapNode>();
            foreach (var area in PlayerModel.instance.GetOpenedAreaList())
            {
                if (area == null || area.passageList == null) continue;
                foreach (var passage in area.passageList)
                {
                    if (passage == null || !passage.isActivate || passage.GetPassageType() != PassageType.HORIZONTAL) continue;
                    var view = SefiraMapLayer.instance.GetPassageObject(passage);
                    if (view == null || view.type == SpaceObjectType.HUBSHORT) continue;
                    var list = passage.GetNodeList();
                    if (list != null) foreach (var node in list) if (node != null) nodes.Add(node);
                }
            }
            return nodes.Count == 0 ? null : nodes[Harmony_Patch.customRandom.NextInt(0, nodes.Count)];
        }

        static void AddToOrdealList(OrdealBase ordeal, OrdealCreatureModel model)
        {
            for (var type = ordeal.GetType(); type != null; type = type.BaseType)
            {
                var field = type.GetField("_curOrdealCreatureList", BindingFlags.Instance | BindingFlags.NonPublic);
                if (field == null) continue;
                var list = field.GetValue(ordeal) as List<OrdealCreatureModel>;
                if (list != null) list.Add(model);
                return;
            }
        }

        static void AddExtraTombstone(OrdealBase ordeal)
        {
            var node = RandomOrdealNode(); if (node == null) return;
            int type = Harmony_Patch.customRandom.NextInt(1, 5);
            var model = OrdealManager.instance.AddCreature(2000120L + type, node, ordeal);
            var script = model == null ? null : model.script as OutterGodOrdealCreature;
            if (script != null) script.SetOrdeal((OutterGodOrdeal)ordeal, OrdealLevel.MIDNIGHT);
            if (model != null) AddToOrdealList(ordeal, model);
            Trigger("difficulty.15.tombstone", "type=" + type + " creature=" + (model == null ? -1 : model.instanceId) + " extra=true");
        }

        static void AddExtraFixer(OrdealBase ordeal)
        {
            var node = RandomOrdealNode(); if (node == null) return;
            int type = Harmony_Patch.customRandom.NextInt(1, 5);
            var model = OrdealManager.instance.AddCreature(200020L + type, node, ordeal);
            var script = model == null ? null : model.script as FixerCreature;
            string[] names = { "fixer_red", "fixer_white", "fixer_black", "fixer_pale" };
            if (script != null) script.SetOrdeal((FixerOrdeal)ordeal, RiskLevel.WAW, names[type - 1]);
            if (model != null) AddToOrdealList(ordeal, model);
            Trigger("difficulty.15.fixer", "type=" + type + " creature=" + (model == null ? -1 : model.instanceId) + " extra=true");
        }

        public static bool StartAttempt()
        {
            if (!SessionActive) return true;
            try
            {
                if (TechnicalError != null || Run.phase != "Deploy" || Run.attemptInProgress) { Trigger("attempt.rejected", "phase=" + Run.phase); return false; }
                Sefira invalid = null;
                if (!SefiraManager.instance.StartValidateCheck(ref invalid)) { Trigger("attempt.rejected", "unassigned=" + invalid); return false; }
                if (!Run.special.CanResume) throw new IOException("Unfinished special route operation");
                SpecialRoute.SelectBoss();
                MemeScriptBase.allMemeGameDataDic.Remove(20000002);
                MemeScriptBase.allMemeGameDataDic.Remove(20000003);
                MemeScriptBase.allMemeGameDataDic.Remove(20000004);
                LegacyGameplay.ResetDay(); DayLoop.BeginDay(); EmotionRuntime.BeginDay(Run); ResearchSupportRuntime.GrantIfDue(Run); MinisterEffects.BeginDay(); ShopManager.BeginDay(); Run.specialStart = RogueSave.Clone(Run.special); Run.shopStart = RogueSave.Clone(Run.shop); Run.dailyStart = RogueSave.Clone(Run.daily); Run.dayStart = S1Preset.Capture(); Run.world = Run.dayStart; Run.attemptInProgress = true; Run.retryOffered = false; Run.phase = "Manage"; Save();
                StartTrigger("save.daystart", "day="+Run.runDay+" snapshotPRNG="+Run.dayStart["random"]+" afterPlayerSetup=true reinitialized=false");
                Trigger("attempt.start", "source=DeployUI.OnClickStartGame->GameManager.StartGame day=" + Run.runDay + " internalDay=" + PlayerModel.instance.GetDay()); return true;
            }
            catch (Exception ex) { Fail(ex); return false; }
        }
        public static void StartedAttempt()
        {
            if(!SessionActive||Run==null||!Run.attemptInProgress||GameManager.currentGameManager.state!=GameState.PLAYING)return;
            try {
                Trigger("attempt.started","state="+GameManager.currentGameManager.state);
                bool bossDay = Run.runDay == 5 || (Run.runDay == 6 && SpecialRoute.BinahRoute);
                if (bossDay)
                {
                    // Native StartStage/Init reset this to DUMMY.  Activate after the
                    // native StartGame tail has finished so SefiraBossManager and
                    // SefiraBossUI can create the boss with a fully initialized HUD.
                    var bossSefira = Run.runDay == 6 ? SefiraEnum.BINAH : SpecialRoute.SelectedBoss;
                    SefiraBossManager.Instance.SetActivatedBoss(bossSefira);
                    SefiraBossManager.Instance.OnStageStart();
                    if (SefiraBossUI.Instance != null) SefiraBossUI.Instance.OnStageStart();
                    Trigger("boss.create", "source=post-StartGame sefira=" + bossSefira + " current=" + SefiraBossManager.Instance.CurrentActivatedSefira);
                }
                MinisterEffects.Started(); DayLoop.Rebuild();
                SpecialRoute.Started();
                if(Run.runDay==6 && SpecialRoute.BinahRoute) { return; }
                if(Run.runDay==5 && !SpecialRoute.HokmaRoute) {
                    boundBoss=SefiraBossManager.Instance.CurrentBossBase as GeburahBossBase;
                    if(boundBoss==null||boundBoss.model==null||!(boundBoss.model.script is GeburahCoreScript))throw new IOException("DAY35 Geburah spawn failed");
                    boundRun=Run.runId;Run.phase="BossActive";Save();Trigger("boss.activate","source=DAY35-native-StartGame instance="+boundBoss.model.instanceId+" energyGate=false overloadGate=false");
                }
            } catch(Exception ex){Fail(ex);}
        }
        public static void EnergyPostfix(ref float __result)
        { if(SessionActive&&Run!=null) __result *= .25f; }
        public static bool GoalMet { get { return SessionActive&&Run!=null&&Run.CanFinish(EnergyModel.instance.GetEnergy(),CreatureOverloadManager.instance.GetQliphothOverloadLevel()); } }
        public static void ForceDayEndForOverload()
        { if (!SessionActive || Run == null || !Run.attemptInProgress || Run.phase != "Manage") return; overloadForcedClear = true; GameManager.currentGameManager.ClearAction(); }
        public static bool ActivateBoss() { Trigger("boss.rejected","reason=automatic-DAY36-start-only");return false; }
        public static bool BossWon()
        {
            if (SpecialRoute.HokmaRoute || (SpecialRoute.BinahRoute && Run.runDay == 6)) return SpecialRoute.Won();
            return SessionActive && Run != null && Run.runDay == 5 && Run.phase == "BossActive" && Run.attemptInProgress && boundRun == Run.runId && boundBoss != null &&
                ReferenceEquals(boundBoss, SefiraBossManager.Instance.CurrentBossBase) && SefiraBossManager.Instance.CurrentActivatedSefira == SefiraEnum.GEBURAH && boundBoss.model != null &&
                (boundBoss.model.script as GeburahCoreScript).Phase == GeburahBoss.GeburahPhase.END && boundBoss.IsReadyToClose();
        }
        public static bool ClearPrefix()
        {
            clearing = false;
            if (!SessionActive) return true;
            try
            {
                bool forced = overloadForcedClear; overloadForcedClear = false;
                bool bossDay = Run.runDay == 5 || (Run.runDay == 6 && SpecialRoute.BinahRoute);
                bool won = forced || (bossDay ? BossWon() : GoalMet);
                if (TechnicalError != null || !won) { Trigger("day.clear_rejected", "day=" + Run.runDay + " phase=" + Run.phase); return false; }
                SpecialRoute.PrepareSettlementRoute();
                if (!Run.SettleDay()) { Trigger("day.clear_rejected", "day=" + Run.runDay + " phase=" + Run.phase); return false; }
                MemeManager.instance.OnStageRelease();
                Trigger("meme.day_end", "day=" + Run.runDay + " source=successful-settlement");
                SpecialRoute.RewardTimeTask(); SpecialRoute.Settled();
                MinisterEffects.Cleanup(); DayLoop.EndDay(); ShopManager.EndDay();
                Run.world = S1Preset.Capture(); Save(); Trigger("day.settled", "source=GameManager.ClearAction day=" + Run.runDay + " id=" + Run.runId + ":day:" + Run.runDay);
                if (bossDay) { Trigger("boss.victory", "source="+(Run.runDay == 6 ? "BinahCoreScript.Phase.END" : (SpecialRoute.HokmaRoute?"Hokma-or-bound-WhiteNight":"GeburahCoreScript.Phase.END"))+" day="+Run.runDay+" bound=true"); if (Run.phase == "RunResult") SettleFinal(); }
                // Keep the native completion state. GameSceneController owns the button choice.
                var nativeController = GameStatusUI.GameStatusUI.Window.sceneController;
                if (nativeController == null) throw new IOException("Native scene controller missing after clear");
                nativeController.IsGameCleared = true;
                Trigger("result.native_clear_state", "source=GameManager.ClearAction state=IsGameCleared");
                clearing = true; return true;
            }
            catch (Exception ex) { Fail(ex); return false; }
        }
        public static void ClearPostfix()
        {
            if (!clearing || !SessionActive || Run == null || Run.attemptInProgress || (Run.phase != "DayResult" && Run.phase != "RunResult")) return;
            try {
                DayLoop.FinishPanic(); LegacyGameplay.FlushAgents();
                if (Run.special.whitePhase == "done" || SpecialRoute.BinahRoute) CleanupBoss();
                Run.dayWonderNet = WonderModel.instance.money - (int)Run.dayStart["wonder"];
                Run.dayLobNet = MoneyModel.instance.money - Convert.ToInt32(((Dictionary<string, object>)((Dictionary<string, object>)Run.dayStart["day"])["money"])["money"]);
                Run.dayDeaths = Run.deadAgents.Count - Run.dayDeathBaseline; Run.dayGearLoss = Run.destroyedEquipment.Count - Run.dayGearBaseline;
                Run.totalWonderEarned = checked(Run.totalWonderEarned + Math.Max(0, Run.dayWonderEarned));
                Run.world = S1Preset.Capture(); Save(); Trigger("result.day", "completed=" + Run.completedDays + " losses=" + Run.deadAgents.Count + " dayLob=" + Run.dayLobNet + " dayWonder=" + Run.dayWonderNet); clearing = false; }
            catch (Exception ex) { Fail(ex); }
        }
        internal static void SettleFinal()
        {
            var profile = RogueSave.Read(ProfilePath, () => new RogueProfile());
            if (profile.schemaVersion != 1) throw new IOException("Unsupported profile schema");
            bool added = profile.Apply(Run);
            profile.generation++; RogueSave.Write(ProfilePath, profile); // Currency and ID commit together, before the Run flag.
            Run.runSettled = true; Save();
            Trigger("result.run", "success="+Run.success+" completed="+Run.completedDays+" reason="+Run.failureReason+" award="+Run.FinalAward);
            Trigger(added ? "settlement.once" : "run.settlement_duplicate_blocked", "id=" + Run.FinalId + " award=" + Run.FinalAward + " zohar=" + profile.zohar);
        }
        public static void SuppressNativeResult()
        {
            try
            {
                if (ResultScreen.instance != null && ResultScreen.instance.root != null)
                {
                    ResultScreen.instance.root.SetActive(false);
                    if (ResultScreen.instance.controller != null) ResultScreen.instance.controller.gameObject.SetActive(false);
                }
            }
            catch (Exception ex) { Fail(ex); }
        }
        public static bool NextDayPrefix()
        {
            if (!SessionActive) return true;
            try
            {
                if (CanOpenResult) { OpenRunResult(); return false; }
                if (TechnicalError != null || Run.phase != "DayResult" || (Run.runDay >= 5 && !SpecialRoute.BinahRoute) || Run.runDay >= 6) return false;
                MinisterEffects.Cleanup();
                ReleasePreviousStage("next-day");
                Run.runDay++; Run.emotionSelected = false; Run.emotionChoice = -1; Run.phase = "DayChoice"; Run.choiceStage="Creature"; Run.dayDeathBaseline=Run.deadAgents.Count; Run.dayGearBaseline=Run.destroyedEquipment.Count; PlayerModel.instance.SetDay(RogueRun.InternalDay(Run.runDay));
                ShopManager.DeliverEmployees();
                Run.world = S1Preset.Capture(); Save(); boundBoss = null; boundRun = null;
                Trigger("run.day_mapping", "day="+Run.runDay+" internalDay="+PlayerModel.instance.GetDay());
                Trigger("day.advance", "source=result-next-button->GameManager.ExitStage day=" + Run.runDay + " internalDay=" + PlayerModel.instance.GetDay());
                LoadMain("DayEndScene", "StoryV2");
            }
            catch (Exception ex) { Fail(ex); }
            return false;
        }
        public static void RefreshResultButton()
        {
            if (CanOpenResult) SuppressNativeResult();
        }
        static void RestoreResultLabels()
        { foreach (var pair in resultLabels) if (pair.Key != null) pair.Key.text = pair.Value; resultLabels.Clear(); }
        public static void ResultShown()
        {
            try { if (CanOpenResult) { SuppressNativeResult(); OpenRunResult(); } }
            catch (Exception ex) { Fail(ex); }
        }
        public static bool OpenRunResult()
        {
            if (!CanOpenResult) return false;
            try { if (!S1Panel.ResultVisible) { S1Panel.ShowResult(); Trigger("result.final_open", "source=result-button completed=" + Run.completedDays + " award=" + Run.FinalAward + " alreadySettled=true"); } return true; }
            catch (Exception ex) { Fail(ex); return false; }
        }
        public static bool ReportClickPrefix(ResultScreen.ReportButton __instance)
        {
            if (CanOpenResult) { OpenRunResult(); return false; }
            if (SessionActive && (__instance.index == 1 || __instance.index == 5)) { Trigger("retry.voluntary_block", "source=ResultScreen index=" + __instance.index); return false; }
            if (!CanOpenResult || (__instance.index != 2 && __instance.index != 3)) return true; OpenRunResult(); return false;
        }
        public static void ReportClickPostfix() { }
        public static bool MoveResultPrefix()
        { if (!CanOpenResult) return true; OpenRunResult(); return false; }
        static void EndForManualEnd(string reason, bool cleanupBoss = true)
        {
            if (Run == null) return;
            if (!Run.attemptInProgress)
            {
                if (Run.phase != "RunResult") Save();
                Trigger("run.leave_preserved", "source=" + reason + " phase=" + Run.phase + " managementEntered=false");
                return;
            }
            // Capture before native stage-end releases agents/equipment. Otherwise
            // DestroyPrefix/DeathPrefix record the cleanup itself as player loss and
            // the preserved world loses gear that should survive a manual exit.
            Dictionary<string, object> preserved = null;
            try { preserved = S1Preset.Capture(); }
            catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] manual end capture failed " + ex.Message); }
            manualEndPreserve = true;
            try
            {
                try { EndCurrentAttempt(); } catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] manual end game cleanup failed " + ex.Message); }
                if (cleanupBoss) try { CleanupBoss(); } catch (Exception ex) { Harmony_Patch.LogWarning("[LobotomyRougeLike] manual end boss cleanup failed " + ex.Message); }
            }
            finally { manualEndPreserve = false; }
            Run.attemptInProgress = false;
            Run.success = false;
            Run.phase = "RunResult";
            Run.failureReason = reason;
            Run.world = preserved ?? S1Preset.Capture();
            Save();
            if (!Run.runSettled) SettleFinal();
            Trigger("run.manual_end", "source=" + reason + " managementEntered=true result=RunResult settled=" + Run.runSettled);
        }
        internal static void EndCurrentAttempt()
        { MinisterEffects.Cleanup(); var manager=GameManager.currentGameManager;if(manager!=null && manager.ManageStarted){manager.ManageStarted=false;manager.EndGame();} }
        public static bool RetryPrefix()
        {
            if (!SessionActive) return true;
            EndForManualEnd("restart-after-management");
            Trigger("run.restart_handled", "source=GameManager.RestartGame/ReturnToCheckPoint native=false");
            return false;
        }
        static bool AllLost()
        { return GameStatusUI.GameStatusUI.Window.sceneController.IsAgentAlldead && SefiraManager.instance.GameOverCheck(); }
        public static bool RetryButtonPrefix(GameSceneController __instance, bool isNext)
        {
            if (!SessionActive || isNext) return true;
            Trigger("retry.button_visible", "source=GameSceneController.ButtonSelect restartRules=end-run");
            return true;
        }
        public static bool NativeRetryPrefix(GameSceneController __instance)
        {
            if (!SessionActive) return true;
            try
            {
                EndForManualEnd("native-restart");
                Trigger("run.restart_handled", "source=GameSceneController.OnClickRestart native=false");
            }
            catch (Exception ex) { Fail(ex); }
            return false;
        }
        public static void GameOverPostfix()
        {
            if (!SessionActive || restoring || Run == null || !Run.attemptInProgress || TechnicalError != null) return;
            try
            {
                if (!AllLost()) return;
                EndForManualEnd("game-over");
                Time.timeScale = 0;
                Trigger("attempt.gameover", "source=Sefira.OnAgentCannotControll immediate=true");
                OpenRunResult();
            }
            catch (Exception ex) { Fail(ex); }
        }
        static bool HokmaStalemateCheck()
        {
            if (!SessionActive || restoring || Run == null || !Run.attemptInProgress || Run.phase != "BossActive" ||
                TechnicalError != null || pendingGameOver) return false;
            if (Run.special == null || !SpecialRoute.HokmaRoute || Run.special.adventPhase != "done" || Run.special.whiteId < 0) return false;
            var white = CreatureManager.instance == null ? null :
                CreatureManager.instance.GetCreatureList().FirstOrDefault(c => c != null && c.instanceId == Run.special.whiteId && c.script is DeathAngel);
            if (white == null || !white.IsEscaped()) return false;
            int alive = 0, betrayers = 0, panicked = 0;
            if (AgentManager.instance != null)
            {
                foreach (var agent in AgentManager.instance.GetAgentList().Concat(AgentManager.instance.GetAgentSpareList()))
                {
                    if (agent == null || agent.IsDead()) continue;
                    if (agent.HasUnitBuf(UnitBufType.DEATH_ANGEL_BETRAYER)) { betrayers++; continue; }
                    if (agent.IsPanic()) { panicked++; continue; }
                    // Controlled (CANNOT_CONTROLL) employees still count as alive.
                    alive++;
                }
            }
            if (alive > 0) return false;
            Trigger("hokma.stalemate", "white=" + Run.special.whiteId + " escaped=true alive=0 betrayers=" + betrayers + " panicked=" + panicked + " result=failure");
            pendingGameOver = true;
            return true;
        }
        public static void Pump()
        {
            // Native WhiteNight suppression may also kill the betrayer and signal all-lost in the same stack.
            // Finish a real bound victory first, before processing the queued interruption/failure.
            TrackElapsedTime();
            try { AnnouncementRuntime.Pump(); } catch (Exception ex) { Fail(ex); }
            try { SpecialRoute.Pump(); } catch (Exception ex) { Fail(ex); }
            nextHokmaCheck -= Time.unscaledDeltaTime;
            if (nextHokmaCheck <= 0f) { nextHokmaCheck = 0.5f; HokmaStalemateCheck(); }
            if (pendingGameOver)
            {
                pendingGameOver = false;
                try
                {
                    EndForManualEnd("game-over"); Time.timeScale = 0; OpenRunResult();
                }
                catch (Exception ex) { Fail(ex); }
            }
            if (Run != null && Run.phase == "RunResult")
            {
                if (CanOpenResult && !S1Panel.ResultVisible) OpenRunResult();
                return;
            }
            LegacyGameplay.Pump();
        }
        static void TrackElapsedTime()
        {
            if (!SessionActive || Run == null || !Run.attemptInProgress || Time.timeScale <= 0f || Time.deltaTime <= 0f) return;
            if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "Main") return;
            if (GameManager.currentGameManager == null || GameManager.currentGameManager.state != GameState.PLAYING) return;
            Run.elapsedSeconds += Time.deltaTime;
        }
        public static bool ReturnPrefix()
        {
            if (!SessionActive) return true;
            try
            {
                if (TechnicalError != null) return false;
                EndForManualEnd("return-title", false);
                closing = true; RestoreOriginal();
                GlobalGameManager.instance.isLoaded=false;
                GlobalGameManager.instance.loadingScreen.defaultEndScene.gameObject.SetActive(false);
                GlobalGameManager.instance.loadingScene = "DefaultEndScene"; GlobalGameManager.instance.loadingScreen.LoadTitleScene();
                Trigger("mode.restore", "source=return-title mainReloadWrite=false");
            }
            catch (Exception ex) { Fail(ex); }
            finally { closing = false; }
            return false;
        }
        static void RestoreOriginal()
        {
            restoring = true;
            try
            {
                S1Panel.HideResult(); RestoreResultLabels(); pendingGameOver = false;
                MinisterEffects.Cleanup();
                CleanupBoss();
                if (originalWorld != null) S1Preset.Apply(originalWorld, null);
                if (originalFields != null && GlobalGameManager.instance != null)
                    foreach (var pair in originalFields) pair.Key.SetValue(GlobalGameManager.instance, pair.Value);
                var sceneData=GlobalGameManager.instance == null ? null : GlobalGameManager.instance.sceneDataSaver;
                if (sceneData != null)
                {
                    sceneData.currentVolume=originalVolume; sceneData.currentBgmVolume=originalBgm; sceneData.tooltipState=originalTooltip;
                    if (sceneData.maxObservedCreauture != null)
                    {
                        sceneData.maxObservedCreauture.Clear();
                        if (originalObserved != null) sceneData.maxObservedCreauture.AddRange(originalObserved);
                    }
                }
                originalObserved=null;
                LegacyGameplay.ClearRuntime(); SessionActive = false; Run = null; originalWorld = null; originalFields = null; dyingAgent = -1; Time.timeScale = 1; Time.fixedDeltaTime = 0.02f;
            }
            finally { restoring = false; }
        }
        internal static void CleanupBoss()
        {
            SpecialRoute.Cleanup();
            var boss = SefiraBossManager.Instance.CurrentBossBase as GeburahBossBase ?? boundBoss;
            if (boss != null)
            {
                foreach (string name in new[] { "vignetting", "superComputer", "hexagon" })
                { var f = typeof(GeburahBossBase).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic); var c = f == null ? null : f.GetValue(boss) as UnityEngine.Object; if (c != null) UnityEngine.Object.Destroy(c); }
                if (boss.model != null) { var unit = boss.model.Unit; if (unit != null) UnityEngine.Object.Destroy(unit.gameObject); }
            }
            SefiraBossManager.Instance.OnStageEnd(); boundBoss = null; boundRun = null;
        }
        public static bool DeathPrefix(AgentModel __instance)
        {
            dyingAgent = -1;
            if (!SessionActive || restoring || manualEndPreserve || Run == null || (!Run.attemptInProgress && !clearing) || __instance.invincible || !AgentManager.instance.GetAgentList().Contains(__instance)) return true;
            try
            {
                var damageContext = MemeDamageContext.Current;
                if (damageContext != null && damageContext.victim == __instance && MemeManager.instance.TryPreventDeath(__instance))
                {
                    Trigger("meme.10007", "source=lethal-damage id=" + __instance.instanceId + " delay=30");
                    return false;
                }
                if (!Run.deadAgents.Contains(__instance.instanceId)) Run.deadAgents.Add(__instance.instanceId); Save(); dyingAgent = __instance.instanceId;
                Trigger("retry.deaths", "source=AgentModel.OnDie id=" + dyingAgent); return true;
            }
            catch (Exception ex) { Fail(ex); return false; }
        }
        public static void DeathPostfix() { dyingAgent = -1; }
        public static bool DestroyPrefix(EquipmentModel model)
        {
            if (!SessionActive || restoring || manualEndPreserve || Run == null || (!Run.attemptInProgress && !clearing) || model == null || !InventoryModel.Instance.GetAllEquipmentList().Contains(model)) return true;
            try { if (!Run.destroyedEquipment.Contains(model.instanceId)) Run.destroyedEquipment.Add(model.instanceId); Save(); Trigger("retry.gear_loss", "source=InventoryModel.RemoveEquipment id=" + model.instanceId); return true; }
            catch (Exception ex) { Fail(ex); return false; }
        }
        public static bool RecordMemeRemoval(int instanceId)
        {
            if (!SessionActive || restoring || Run == null || !Run.attemptInProgress) return true;
            try
            {
                var model = MemeManager.instance.current_list.FirstOrDefault(m => m.instanceId == instanceId);
                if (model == null) return true;
                if (!Run.removedMemes.Contains(model.instanceId)) Run.removedMemes.Add(model.instanceId);
                Save(); Trigger("retry.meme_loss", "source=MemeManager.TryRemoveMemeInstance instance=" + model.instanceId + " type=" + model.metaInfo.id); return true;
            }
            catch (Exception ex) { Fail(ex); return false; }
        }
        public static bool MainIoPrefix() { return !SessionActive; }
        public static bool EtcExistsPrefix(ref bool __result) { if (!SessionActive) return true; __result = false; return false; }
        public static void QuitPrefix()
        { if (SessionActive && Run != null && !restoring && TechnicalError==null) try { EndForManualEnd("application-quit"); } catch (Exception ex) { Fail(ex); } }
    }
}

