using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;

namespace LobotomyRougeLikeUpdater
{
    internal static class Program
    {
        static string logPath = Path.Combine(Path.GetTempPath(), "LobotomyRougeLikeUpdater.log");

        static int Main(string[] args)
        {
            // .NET Framework 4.6.2+ can handle long paths when Windows permits them.
            AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling", false);
            AppContext.SetSwitch("Switch.System.IO.BlockLongPaths", false);
            string gameRoot = args.Length > 0 ? args[0] : "";
            string target = args.Length > 1 ? args[1] : "";
            string package = args.Length > 2 ? args[2] : "";
            string version = args.Length > 3 ? args[3] : "unknown";
            string staging = null;
            string backup = null;
            try
            {
                Log("start version=" + version);
                ValidateArguments(gameRoot, target, package);
                WaitForGameExit(gameRoot, 120);
                // Stage beside the target on the same volume so Directory.Move can install across C:/E: setups.
                string stagingRoot = GetBackupRoot(gameRoot, target);
                Directory.CreateDirectory(stagingRoot);
                staging = Path.Combine(stagingRoot, "ykmt_LobotomyRougeLike__stage_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(staging);
                ExtractSafe(package, staging);
                string root = Path.Combine(staging, "ykmt_LobotomyRougeLike");
                ValidatePayload(root, version);
                string backupRoot = Path.Combine(stagingRoot, "ykmt_LobotomyRougeLike__backup_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss") + "_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Path.GetDirectoryName(backupRoot));
                if (Directory.Exists(target)) { backup = backupRoot; Directory.Move(target, backup); }
                try { Directory.Move(root, target); }
                catch
                {
                    if (Directory.Exists(target)) Directory.Delete(target, true);
                    if (!string.IsNullOrEmpty(backup) && Directory.Exists(backup)) Directory.Move(backup, target);
                    throw;
                }
                string installedVersion = File.ReadAllText(Path.Combine(target, "version.txt")).Trim();
                if (!string.Equals(installedVersion, version, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("installed version.txt mismatch: expected " + version + " got " + installedVersion);
                Log("installed target=" + target + " version=" + installedVersion);
                string exe = Path.Combine(gameRoot, "LobotomyCorp.exe");
                if (File.Exists(exe)) Process.Start(new ProcessStartInfo { FileName = exe, WorkingDirectory = gameRoot, UseShellExecute = true });
                return 0;
            }
            catch (Exception ex)
            {
                Log("FAILED " + ex);
                try
                {
                    if (!string.IsNullOrEmpty(backup) && !Directory.Exists(target) && Directory.Exists(backup)) Directory.Move(backup, target);
                }
                catch (Exception restore) { Log("RESTORE_FAILED " + restore); }
                return 1;
            }
            finally
            {
                try { if (!string.IsNullOrEmpty(staging) && Directory.Exists(staging)) Directory.Delete(staging, true); } catch { }
            }
        }

        static void ValidateArguments(string gameRoot, string target, string package)
        {
            if (!Directory.Exists(gameRoot) || !File.Exists(package)) throw new InvalidOperationException("game root or package missing");
            string actual = Path.GetFullPath(target).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string game = Path.GetFullPath(gameRoot).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string data = Path.Combine(game, "LobotomyCorp_Data");
            string baseMods = Path.Combine(data, "BaseMods");
            string managed = Path.Combine(data, "Managed");
            if (string.Equals(actual, game, StringComparison.OrdinalIgnoreCase) || string.Equals(actual, data, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(actual, baseMods, StringComparison.OrdinalIgnoreCase) || string.Equals(actual, managed, StringComparison.OrdinalIgnoreCase) ||
                !Directory.Exists(actual) || !File.Exists(Path.Combine(actual, "NewGameMode.dll")) ||
                !File.Exists(Path.Combine(actual, "BaseMeme.dll")) || !Directory.Exists(Path.Combine(actual, "Info")))
                throw new InvalidOperationException("target must be the installed mod directory");
            for (string current = actual; !string.IsNullOrEmpty(current); current = Path.GetDirectoryName(current))
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("linked mod folders require manual installation");
                if (string.Equals(current, Path.GetPathRoot(current), StringComparison.OrdinalIgnoreCase)) break;
            }
        }

        static string GetBackupRoot(string gameRoot, string target)
        {
            string baseMods = Path.GetFullPath(Path.Combine(Path.Combine(gameRoot, "LobotomyCorp_Data"), "BaseMods")).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string actual = Path.GetFullPath(target).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (actual.StartsWith(baseMods + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return Path.Combine(Path.Combine(gameRoot, "LobotomyCorp_Data"), "BaseMods_Backups");
            return Path.Combine(Path.GetDirectoryName(actual), "LobotomyRougeLike_Backups");
        }

        static void WaitForGameExit(string gameRoot, int seconds)
        {
            string expected = Path.GetFullPath(Path.Combine(gameRoot, "LobotomyCorp.exe"));
            for (int i = 0; i < seconds; i++)
            {
                bool running = false;
                foreach (Process process in Process.GetProcessesByName("LobotomyCorp"))
                {
                    try { if (string.Equals(Path.GetFullPath(process.MainModule.FileName), expected, StringComparison.OrdinalIgnoreCase)) running = true; }
                    catch { running = true; } // When access is denied, do not replace potentially in-use files.
                    finally { process.Dispose(); }
                }
                if (!running) return;
                Thread.Sleep(1000);
            }
            throw new TimeoutException("Target LobotomyCorp is still running");
        }

        static void ExtractSafe(string package, string staging)
        {
            string basePath = Path.GetFullPath(staging).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            using (ZipArchive archive = ZipFile.OpenRead(package))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string full = Path.GetFullPath(Path.Combine(staging, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
                    if (!full.StartsWith(basePath, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("zip path traversal");
                }
                ZipFile.ExtractToDirectory(package, staging);
            }
        }

        static void ValidatePayload(string root, string version)
        {
            string versionFile = Path.Combine(root, "version.txt");
            if (!Directory.Exists(root) || !File.Exists(Path.Combine(root, "NewGameMode.dll")) || !File.Exists(Path.Combine(root, "BaseMeme.dll")) || !Directory.Exists(Path.Combine(root, "Info")) || !File.Exists(versionFile)) throw new InvalidOperationException("payload missing required files");
            if (!string.Equals(File.ReadAllText(versionFile).Trim(), version, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("payload version does not match requested version");
        }

        static void Log(string text) { try { File.AppendAllText(logPath, DateTime.UtcNow.ToString("o") + " " + text + Environment.NewLine); } catch { } }
    }
}
