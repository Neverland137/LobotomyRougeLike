using System;
using System.Diagnostics;
using System.IO;
using UnityEngine;

namespace NewGameMode
{
    public static class AnnouncementUpdateBridge
    {
        public static bool Launch(string packagePath, string version, Action<string> log)
        {
            try
            {
                if (string.IsNullOrEmpty(packagePath) || !File.Exists(packagePath)) throw new FileNotFoundException("Update package missing", packagePath);
                string tempUpdater = Path.Combine(Path.GetTempPath(), "LobotomyRougeLikeUpdater_" + Guid.NewGuid().ToString("N") + ".exe");
                using (Stream resource = typeof(AnnouncementUpdateBridge).Assembly.GetManifestResourceStream("NewGameMode.Updater.LobotomyRougeLikeUpdater.exe"))
                {
                    if (resource == null) throw new InvalidOperationException("Embedded updater missing");
                    using (FileStream file = new FileStream(tempUpdater, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        byte[] buffer = new byte[8192];
                        int count;
                        while ((count = resource.Read(buffer, 0, buffer.Length)) != 0) file.Write(buffer, 0, count);
                    }
                }
                string gameRoot = Directory.GetParent(Application.dataPath).FullName;
                string target = Path.GetFullPath(Harmony_Patch.path);
                string args = Quote(gameRoot) + " " + Quote(target) + " " + Quote(packagePath) + " " + Quote(version);
                using (Process process = Process.Start(new ProcessStartInfo { FileName = tempUpdater, Arguments = args, UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(tempUpdater) }))
                {
                    if (process == null) throw new InvalidOperationException("Updater did not start");
                    if (log != null) log("handoff_started=true pid=" + process.Id + " version=" + version);
                }
                Application.Quit();
                return true;
            }
            catch (Exception ex)
            {
                if (log != null) log("handoff_failed=" + ex.GetType().Name);
                return false;
            }
        }

        static string Quote(string value) { return "\"" + (value ?? "").Replace("\"", "\\\"") + "\""; }
    }
}
