using Harmony;
using HPHelper;
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace NewGameMode
{
    public class Harmony_Patch
    {
        public static string VERSION { get { return AnnouncementVersion.ReadCurrent(path, null) ?? "unknown"; } }
        public static string path = Path.GetDirectoryName(Uri.UnescapeDataString(new UriBuilder(Assembly.GetExecutingAssembly().CodeBase).Path));

        public static GameMode rougeLike = (GameMode)666666;
        public static CustomRandom customRandom = new CustomRandom(0424);

        // Opening pools shared with S1Preset. These are the only remaining
        // legacy preset fields; the old 25-35 staff / 80 money / 100 wonder
        // settings were removed with the pre-S1 preset generator.
        public static int[] creatureRate = { 100, 200, 300, 300, 100 };
        public static int[] equipmentRate = { 100, 200, 300, 250, 150 };

        public static List<int> dayResult = new List<int> { 0,0,0,0,0};//依次为：获得员工数，获得A级EGO数，完成任务数，获得模因数，获得奇思数

        public static YKMTLog logger;
        public static Action<string> LogInfo = (message) => logger.Info(message);
        public static Action<string> LogError = (message) => logger.Error(message);
        public static Action<Exception> LogErrorEx = (message) => logger.Error(message);
        public static Action<string> LogWarning = (message) => logger.Warn(message);
        public static Action<string> LogDebug = (message) => logger.Debug(message);
        private static bool bundledDllResolverRegistered;
        public Harmony_Patch()
        {
            try
            {
                logger = new YKMTLog(path + "/LobotomyRougeLog", "LobotomyRougeLike", true);
                LogInfo("NewGameMode by YKMT TEAM. Version " + VERSION);
                LogInfo("ModPath: " + path);
                CopyDll();
                ModeSafety.Install();
                HarmonyInstance harmony = HarmonyInstance.Create("ykmt.NewGameMode");
                HPPatcher.PatchAll(harmony, typeof(Meme_Patch));
                HPPatcher.PatchAll(harmony, typeof(DamagePresentation));
                HPPatcher.PatchAll(harmony, typeof(LegacyGameplay));
                HPPatcher.PatchAll(harmony, typeof(MissingMemeRuntime));
                HPPatcher.PatchAll(harmony, typeof(NoticeSafety));
                HPPatcher.PatchAll(harmony, typeof(SilenceFearPatch));
                S1Flow.Install();
                // Start loading UI/furnace clips before the first page is opened.
                UIButtonSounds.Ensure();
                // Profile is loaded atomically by S1Flow; legacy per-mod save is not used.
            }
            catch (Exception ex)
            {
                logger.Error("Error While Patching. Exception Message: " + ex.Message + "\nStack Trace: " + ex.StackTrace);
            }
        }

        // Called directly from the constructor. The old [HPHelper] attribute was
        // removed with the legacy hook archive; the resolver is not a Harmony patch.
        public static void CopyDll()
        {
            try
            {
                if (bundledDllResolverRegistered)
                {
                    return;
                }

                bundledDllResolverRegistered = true;
                AppDomain.CurrentDomain.AssemblyResolve += ResolveBundledDll;
                logger.Info("CopyDll registered bundled DLL resolver. DLLs stay in the BaseMod folder.");
            }
            catch (Exception ex)
            {
                logger.Error("Could not register bundled DLL resolver. Reason: " + ex);
            }
        }

        private static Assembly ResolveBundledDll(object sender, ResolveEventArgs args)
        {
            try
            {
                string assemblyName = new AssemblyName(args.Name).Name + ".dll";
                string dllPath = Path.Combine(path, assemblyName);
                if (!File.Exists(dllPath))
                {
                    return null;
                }

                logger.Info("Loading bundled DLL: " + assemblyName);
                return Assembly.LoadFrom(dllPath);
            }
            catch (Exception ex)
            {
                logger.Error("Could not load bundled DLL. Reason: " + ex);
                return null;
            }
        }

        public static void CallDebugGame_Rougelike()
        {
            LogWarning("Legacy debug entry disabled; use the isolated S1 verifier.");
        }
    }
}
