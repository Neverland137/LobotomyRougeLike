using System;

namespace NewGameMode
{
    [Serializable]
    public sealed class AnnouncementManifest
    {
        public AnnouncementRelease latest;
        public AnnouncementRecord[] announcements;
        public string version;
        public string sha256;
        public string packageUrl;
        public string signatureUrl;
    }

    [Serializable]
    public sealed class AnnouncementRelease
    {
        public string version;
        public string packageUrl;
        public string sha256;
        public string signatureUrl;
    }

    [Serializable]
    public sealed class AnnouncementRecord
    {
        public string id;
        public string type;
        public string version;
        public string startUtc;
        public string endUtc;
        public AnnouncementLocaleEntry[] locales;

        public AnnouncementLocale GetLocale(string code)
        {
            string normalized = AnnouncementProtocol.NormalizeLocale(code);
            AnnouncementLocaleEntry selected = FindLocale(normalized);
            if (selected == null) selected = FindLocale("cn");
            if (selected == null) selected = FirstNonEmptyLocale();
            if (selected == null) return null;
            return BuildLocale(selected.code, selected.title, selected.subtitle, selected.body, selected.link, selected.linkText, selected.content);
        }

        AnnouncementLocaleEntry FindLocale(string normalized)
        {
            if (locales == null || string.IsNullOrEmpty(normalized)) return null;
            foreach (AnnouncementLocaleEntry entry in locales)
                if (entry != null && AnnouncementProtocol.NormalizeLocale(entry.code) == normalized && HasContent(entry)) return entry;
            return null;
        }

        AnnouncementLocaleEntry FirstNonEmptyLocale()
        {
            if (locales == null) return null;
            foreach (AnnouncementLocaleEntry entry in locales)
                if (entry != null && HasContent(entry)) return entry;
            return null;
        }

        static bool HasContent(AnnouncementLocaleEntry entry)
        {
            return entry != null && (!AnnouncementProtocol.IsBlank(entry.title) || !AnnouncementProtocol.IsBlank(entry.body) ||
                !AnnouncementProtocol.IsBlank(entry.link) || (entry.content != null && entry.content.Length > 0));
        }

        static AnnouncementLocale BuildLocale(string localeCode, string titleText, string subtitleText, string bodyText, string linkUrl, string linkTextValue, AnnouncementContent[] contentBlocks)
        {
            if (string.IsNullOrEmpty(titleText) && string.IsNullOrEmpty(bodyText) && AnnouncementProtocol.IsBlank(linkUrl) && (contentBlocks == null || contentBlocks.Length == 0)) return null;
            var runs = new System.Collections.Generic.List<AnnouncementBodyRun>();
            if (contentBlocks != null)
            {
                foreach (AnnouncementContent item in contentBlocks)
                {
                    if (item == null) continue;
                    if (!AnnouncementProtocol.IsBlank(item.subtitle)) runs.Add(new AnnouncementBodyRun { kind = "subtitle", text = item.subtitle });
                    else if (!AnnouncementProtocol.IsBlank(item.link)) runs.Add(new AnnouncementBodyRun { kind = "link", text = item.text ?? "", linkText = item.linkText ?? "", url = item.link });
                    else runs.Add(new AnnouncementBodyRun { kind = "text", text = item.text ?? "" });
                }
            }
            else
            {
                if (!string.IsNullOrEmpty(subtitleText)) runs.Add(new AnnouncementBodyRun { kind = "subtitle", text = subtitleText });
                if (!string.IsNullOrEmpty(bodyText)) runs.Add(new AnnouncementBodyRun { kind = "text", text = bodyText });
                if (!AnnouncementProtocol.IsBlank(linkUrl)) runs.Add(new AnnouncementBodyRun { kind = "link", text = "", linkText = linkTextValue ?? "", url = linkUrl });
            }
            return new AnnouncementLocale { code = localeCode, title = titleText, subtitle = subtitleText, bodyRuns = runs.ToArray() };
        }
    }

    [Serializable]
    public sealed class AnnouncementLocaleEntry
    {
        public string code;
        public string title;
        public string subtitle;
        public string body;
        public string link;
        public string linkText;
        public AnnouncementContent[] content;
    }

    [Serializable]
    public sealed class AnnouncementContent
    {
        public string subtitle;
        public string text;
        public string link;
        public string linkText;
    }

    [Serializable]
    public sealed class AnnouncementDocument
    {
        public AnnouncementRecord[] announcements;
    }

    [Serializable]
    public sealed class AnnouncementLocale
    {
        public string code;
        public string title;
        public string subtitle;
        public AnnouncementBodyRun[] bodyRuns;
    }

    [Serializable]
    public sealed class AnnouncementBodyRun
    {
        public string kind;
        public string text;
        public string linkText;
        public string url;
    }

    [Serializable]
    public sealed class AnnouncementState
    {
        public int schema = 1;
        public string deferredUpdateVersion = "";
        public string[] lastSeenAnnouncementIds = new string[0];
        public string lastSuccessfulManifestEtag = "";
        public string lastCheckUtc = "";
    }
}
