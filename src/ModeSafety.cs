using System;
using System.IO;
using System.Reflection;
using System.Collections.Generic;
using Harmony;

namespace NewGameMode
{
    // SessionActive also protects the temporary GameMode.NONE intervals during restoration.
    public static class ModeSafety
    {
        public const string ContractVersion = "S1-2";
        public static bool GameplayReady { get { return S1Flow.Installed; } }
        public static bool IsRogue { get { return GlobalGameManager.instance != null && GlobalGameManager.instance.gameMode == Harmony_Patch.rougeLike; } }
        public static bool Installed { get; private set; }

        public static void Install()
        {
            var harmony = HarmonyInstance.Create("ykmt.NewGameMode.SaveSafety");
            try
            {
                foreach (string name in new[] { "ReadSerializableFile", "WriteSerializableFile", "DeleteSerializableFile" })
                {
                    var method = typeof(SaveUtil).GetMethod(name, BindingFlags.Public | BindingFlags.Static);
                    if (method == null) throw new MissingMethodException("SaveUtil", name);
                    MethodInfo prefix = typeof(ModeSafety).GetMethod("SavePrefix");
                    harmony.Patch(method, new HarmonyMethod(prefix), null, null);
                    CompatPatchRegistry.Record(method, harmony.Id, prefix, "Prefix");
                }
                Installed = true;
                Harmony_Patch.LogInfo("[LobotomyRougeLike] GUARD READY contract=" + ContractVersion);
            }
            catch (Exception ex)
            {
                Installed = false;
                Harmony_Patch.LogError("[LobotomyRougeLike] GUARD FAIL " + ex);
                throw;
            }
        }

        public static bool IsAllowedSavePath(string fileName)
        {
            if (!IsRogue && !S1Flow.SessionActive) return true;
            try
            {
                string allowed = Path.GetFullPath(S1Flow.SaveRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                return Path.GetFullPath(fileName).StartsWith(allowed, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        // Throwing before the original prevents corrupt reads from repairing/writing main saves too.
        public static bool SavePrefix(string fileName)
        {
            if (IsAllowedSavePath(fileName)) return true;
            Harmony_Patch.LogWarning("[LobotomyRougeLike] TRIGGER save.blocked source=guard path=" + fileName);
            throw new InvalidOperationException("Roguelike main-save access blocked: " + fileName);
        }
    }
}
