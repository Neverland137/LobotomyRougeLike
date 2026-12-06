using System;
using System.IO;

namespace NewGameMode
{
    public struct AnnouncementVersion : IComparable<AnnouncementVersion>
    {
        public static string ReadCurrent(string modPath, Action<string> log)
        {
            try
            {
                string value = File.ReadAllText(Path.Combine(modPath, "version.txt"));
                AnnouncementVersion parsed;
                if (TryParse(value, out parsed)) return parsed.ToString();
                if (log != null) log("version.invalid: version.txt must contain a version such as 1.0.0; updates disabled");
            }
            catch (Exception ex)
            {
                if (log != null) log("version.read_failed=" + ex.GetType().Name + "; updates disabled");
            }
            return null;
        }
        public readonly int Major;
        public readonly int Minor;
        public readonly int Patch;

        public AnnouncementVersion(int major, int minor, int patch)
        {
            Major = major;
            Minor = minor;
            Patch = patch;
        }

        public int CompareTo(AnnouncementVersion other)
        {
            int result = Major.CompareTo(other.Major);
            if (result != 0) return result;
            result = Minor.CompareTo(other.Minor);
            return result != 0 ? result : Patch.CompareTo(other.Patch);
        }

        public bool IsMajorComparedTo(AnnouncementVersion other) { return Major > other.Major; }

        public override string ToString() { return Major + "." + Minor + "." + Patch; }

        public static bool TryParse(string raw, out AnnouncementVersion version)
        {
            version = new AnnouncementVersion(0, 0, 0);
            if (string.IsNullOrEmpty(raw)) return false;
            string value = raw.Trim();
            if (value.StartsWith("v", StringComparison.OrdinalIgnoreCase)) value = value.Substring(1);
            string[] parts = value.Split('.');
            int major, minor, patch;
            if (parts.Length < 1 || parts.Length > 3) return false;
            foreach (string part in parts)
            {
                if (part.Length == 0) return false;
                foreach (char c in part) if (c < '0' || c > '9') return false;
            }
            if (!int.TryParse(parts[0], out major)) return false;
            minor = 0; patch = 0;
            if (parts.Length > 1 && !int.TryParse(parts[1], out minor)) return false;
            if (parts.Length > 2 && !int.TryParse(parts[2], out patch)) return false;
            if (major < 0 || minor < 0 || patch < 0) return false;
            version = new AnnouncementVersion(major, minor, patch);
            return true;
        }
    }
}
