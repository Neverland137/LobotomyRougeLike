using System;
using System.Collections.Generic;
using System.Globalization;

namespace NewGameMode
{
    public static class AnnouncementProtocol
    {
        public static bool PrepareChannel(AnnouncementManifest value, string channelUrl, string currentVersion, out string error)
        {
            error = null;
            if (value == null) { error = "empty"; return false; }
            value.latest = null; value.announcements = null;
            if (AnnouncementProtocol.IsBlank(value.version))
            {
                if (!AnnouncementProtocol.IsBlank(value.sha256) || !AnnouncementProtocol.IsBlank(value.packageUrl) || !AnnouncementProtocol.IsBlank(value.signatureUrl)) { error = "missing_version"; return false; }
                return true;
            }
            AnnouncementVersion remote, local;
            if (!AnnouncementVersion.TryParse(value.version, out remote)) { error = "version"; return false; }
            if (!AnnouncementVersion.TryParse(currentVersion, out local)) return true;
            if (remote.CompareTo(local) <= 0) { value.latest = null; return true; }
            if (!ValidSha256(value.sha256)) { error = "sha256_required"; return false; }
            string package = AnnouncementProtocol.IsBlank(value.packageUrl) ? "packages/ykmt_LobotomyRougeLike_" + remote + ".zip" : value.packageUrl;
            string resolved;
            if (!TryTransportUrl(channelUrl, package, out resolved)) { error = "package_url"; return false; }
            value.latest = new AnnouncementRelease { version = remote.ToString(), packageUrl = resolved, sha256 = value.sha256.Trim() };
            if (!AnnouncementProtocol.IsBlank(value.signatureUrl))
            {
                if (!TryTransportUrl(channelUrl, value.signatureUrl, out resolved)) { error = "signature_url"; return false; }
                value.latest.signatureUrl = resolved;
            }
            return true;
        }

        public static bool PrepareAnnouncements(AnnouncementRecord[] records, out string error)
        {
            error = null;
            if (records == null) { error = "missing_announcements"; return false; }
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (AnnouncementRecord record in records)
            {
                if (record == null || AnnouncementProtocol.IsBlank(record.id) || !ids.Add(record.id)) { error = "id"; return false; }
                if (AnnouncementProtocol.IsBlank(record.type)) record.type = "permanent";
                record.type = record.type.Trim().ToLowerInvariant();
                if (record.type != "permanent" && record.type != "timed" && record.type != "update") { error = "type"; return false; }
                if (record.GetLocale("cn") == null || !HasChineseContent(record)) { error = "content"; return false; }
                if (record.locales != null)
                {
                    if (record.locales.Length > 5) { error = "locale_count"; return false; }
                    var localeCodes = new HashSet<string>(StringComparer.Ordinal);
                    foreach (AnnouncementLocaleEntry locale in record.locales)
                    {
                        if (locale == null || IsBlank(locale.code)) { error = "locale_code"; return false; }
                        string normalized = NormalizeLocale(locale.code);
                        if (!SupportedLocale(normalized) || !localeCodes.Add(normalized)) { error = "locale_code"; return false; }
                        if (IsBlank(locale.title) && IsBlank(locale.body) && IsBlank(locale.link) && (locale.content == null || locale.content.Length == 0)) { error = "locale_empty"; return false; }
                        if (!IsBlank(locale.link) && !ValidLink(locale.link)) { error = "locale_link"; return false; }
                        if (!IsBlank(locale.linkText) && IsBlank(locale.link)) { error = "locale_link_text"; return false; }
                        if (!ValidateContent(locale.content)) { error = "locale_content_block"; return false; }
                    }
                }
                if (record.type == "timed")
                {
                    DateTime start, end;
                    if (!DateTime.TryParse(record.startUtc, null, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out start) ||
                        !DateTime.TryParse(record.endUtc, null, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out end) || start >= end) { error = "time"; return false; }
                }
                if (record.locales == null) { error = "locale_missing"; return false; }
            }
            return true;
        }

        static bool HasChineseContent(AnnouncementRecord record)
        {
            if (record == null || record.locales == null) return false;
            foreach (AnnouncementLocaleEntry locale in record.locales)
                if (locale != null && NormalizeLocale(locale.code) == "cn" &&
                    (!IsBlank(locale.title) || !IsBlank(locale.body) || !IsBlank(locale.link) || (locale.content != null && locale.content.Length > 0))) return true;
            return false;
        }

        static bool ValidateContent(AnnouncementContent[] content)
        {
            if (content == null) return true;
            foreach (AnnouncementContent item in content)
            {
                if (item == null || (item.subtitle == null && item.text == null && IsBlank(item.link)) ||
                    (!IsBlank(item.subtitle) && (!IsBlank(item.text) || !IsBlank(item.link) || !IsBlank(item.linkText))) ||
                    (!IsBlank(item.link) && !ValidLink(item.link)) || (!IsBlank(item.linkText) && IsBlank(item.link)))
                    return false;
            }
            return true;
        }

        public static string NormalizeLocale(string code)
        {
            string value = IsBlank(code) ? "cn" : code.Trim().ToLowerInvariant().Replace('_', '-');
            if (value == "zh" || value == "zh-cn" || value == "zh-hans" || value == "zh-sg") return "cn";
            if (value == "ja" || value == "ja-jp") return "jp";
            if (value == "ko" || value == "ko-kr") return "kr";
            if (value == "en-us" || value == "en-gb") return "en";
            return value;
        }

        public static bool SupportedLocale(string code)
        {
            return code == "cn" || code == "en" || code == "jp" || code == "kr" || code == "ru";
        }

        public static bool TryTransportUrl(string baseUrl, string path, out string result)
        {
            result = null;
            Uri origin, url;
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out origin) || AnnouncementProtocol.IsBlank(path) || !Uri.TryCreate(origin, path, out url)) return false;
            if (url.Scheme != Uri.UriSchemeHttps && !(url.Scheme == Uri.UriSchemeHttp && url.IsLoopback)) return false;
            if (!string.IsNullOrEmpty(url.UserInfo)) return false;
            result = url.AbsoluteUri;
            return true;
        }

        public static bool ValidLink(string value)
        {
            Uri link;
            return Uri.TryCreate(value, UriKind.Absolute, out link) && (link.Scheme == Uri.UriSchemeHttp || link.Scheme == Uri.UriSchemeHttps);
        }

        public static bool IsBlank(string value) { return value == null || value.Trim().Length == 0; }

        public static bool ValidSha256(string value)
        {
            if (value == null || value.Trim().Length != 64) return false;
            foreach (char c in value.Trim())
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))) return false;
            return true;
        }
    }
}
