using System;
using System.IO;
using UnityEngine;

namespace NewGameMode
{
    public static class AnnouncementStorage
    {
        static string Root { get { return Path.Combine(Application.persistentDataPath, "LobotomyRougeLike"); } }
        static string StatePath { get { return Path.Combine(Root, "announcement_state.json"); } }
        static string ManifestPath { get { return Path.Combine(Root, "announcement_manifest.json"); } }
        static string LibraryPath { get { return Path.Combine(Root, "conflict_library.json"); } }

        public static AnnouncementState LoadState(Action<string> log)
        {
            try
            {
                if (!File.Exists(StatePath)) return new AnnouncementState();
                AnnouncementState state = AnnouncementJson.Read<AnnouncementState>(File.ReadAllText(StatePath));
                return state ?? new AnnouncementState();
            }
            catch (Exception ex)
            {
                if (log != null) log("state.read_failed=" + ex.GetType().Name);
                return new AnnouncementState();
            }
        }

        public static void SaveState(AnnouncementState state, Action<string> log)
        {
            try
            {
                Directory.CreateDirectory(Root);
                string temp = StatePath + ".tmp";
                File.WriteAllText(temp, AnnouncementJson.Write(state ?? new AnnouncementState()));
                if (File.Exists(StatePath)) File.Replace(temp, StatePath, null);
                else File.Move(temp, StatePath);
            }
            catch (Exception ex)
            {
                if (log != null) log("state.write_failed=" + ex.GetType().Name);
            }
        }

        public static AnnouncementManifest LoadManifest(Action<string> log)
        {
            try
            {
                if (!File.Exists(ManifestPath)) return null;
                return AnnouncementJson.Read<AnnouncementManifest>(File.ReadAllText(ManifestPath));
            }
            catch (Exception ex)
            {
                if (log != null) log("manifest.cache_read_failed=" + ex.GetType().Name);
                return null;
            }
        }

        public static void SaveManifest(AnnouncementManifest manifest, Action<string> log)
        {
            if (manifest == null) return;
            try
            {
                Directory.CreateDirectory(Root);
                string temp = ManifestPath + ".tmp";
                File.WriteAllText(temp, AnnouncementJson.Write(manifest));
                if (File.Exists(ManifestPath)) File.Replace(temp, ManifestPath, null);
                else File.Move(temp, ManifestPath);
            }
            catch (Exception ex)
            {
                if (log != null) log("manifest.cache_write_failed=" + ex.GetType().Name);
            }
        }

        public static ConflictLibraryDocument LoadConflictLibrary(Action<string> log)
        {
            try
            {
                if (!File.Exists(LibraryPath)) return null;
                return AnnouncementJson.Read<ConflictLibraryDocument>(File.ReadAllText(LibraryPath));
            }
            catch (Exception ex)
            {
                if (log != null) log("library.cache_read_failed=" + ex.GetType().Name);
                return null;
            }
        }

        public static void SaveConflictLibrary(ConflictLibraryDocument library, Action<string> log)
        {
            if (library == null) return;
            try
            {
                Directory.CreateDirectory(Root);
                string temp = LibraryPath + ".tmp";
                File.WriteAllText(temp, AnnouncementJson.Write(library));
                if (File.Exists(LibraryPath)) File.Replace(temp, LibraryPath, null);
                else File.Move(temp, LibraryPath);
            }
            catch (Exception ex)
            {
                if (log != null) log("library.cache_write_failed=" + ex.GetType().Name);
            }
        }
    }
}
