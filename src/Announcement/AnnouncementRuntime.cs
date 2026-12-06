using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace NewGameMode
{
    public sealed class AnnouncementRuntime : MonoBehaviour
    {
        static AnnouncementRuntime current;
        static ConflictLibraryDocument library;
        AnnouncementManifest manifest;
        AnnouncementState state;
        AnnouncementPanel panel;
        string lastScene;
        bool installed;
        bool checkStarted;
        bool updateBusy;
        string deferredThisSession;
        string currentVersion;
        DateTime lastCheckAttemptUtc;
        DateTime nextCheckUtc;

        public static void Install()
        {
            if (current != null) return;
            GameObject root = new GameObject("LobotomyRougeLike.AnnouncementRuntime");
            UnityEngine.Object.DontDestroyOnLoad(root);
            current = root.AddComponent<AnnouncementRuntime>();
            current.state = AnnouncementStorage.LoadState(current.Log);
            current.currentVersion = AnnouncementVersion.ReadCurrent(Harmony_Patch.path, current.Log);
#if COMPAT_NOTICE_005
            library = AnnouncementStorage.LoadConflictLibrary(current.Log);
#endif
            current.installed = true;
            current.Log("announcement.install endpoint=" + AnnouncementEndpoint.ManifestUrl);
        }

        public static ConflictLibraryDocument Library { get { return library; } }

        public static void Pump()
        {
            if (current == null || !current.installed) return;
            current.Tick();
        }

        public static void Open()
        {
            if (current == null) return;
            current.OpenPanel();
            current.RefreshIfNeeded();
        }

        public static bool IsSafeUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return false;
            Uri parsed; if (!Uri.TryCreate(url, UriKind.Absolute, out parsed)) return false;
            return parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps;
        }

        void Tick()
        {
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            bool title = scene == "NewTitleScene" || scene == "AlterTitleScene";
            if (scene != lastScene)
            {
                lastScene = scene;
                if (!title) checkStarted = false;
            }
            if (!title || updateBusy) return;
            AnnouncementEntry.Ensure();
            if (!checkStarted || DateTime.UtcNow >= nextCheckUtc) BeginCheck();
        }

        void RefreshIfNeeded()
        {
            if (updateBusy) return;
            if (lastCheckAttemptUtc != default(DateTime) && (DateTime.UtcNow - lastCheckAttemptUtc).TotalSeconds < 10) return;
            BeginCheck();
        }

        void BeginCheck()
        {
            checkStarted = true;
            lastCheckAttemptUtc = DateTime.UtcNow;
            nextCheckUtc = lastCheckAttemptUtc.AddMinutes(1);
            manifest = AnnouncementStorage.LoadManifest(Log);
            StartCoroutine(FetchManifest());
        }

        static string CacheBust(string url)
        {
            if (string.IsNullOrEmpty(url)) return url;
            return url + (url.IndexOf('?') >= 0 ? "&" : "?") + "v=" + DateTime.UtcNow.Ticks;
        }

        IEnumerator FetchManifest()
        {
            using (UnityWebRequest request = UnityWebRequest.Get(CacheBust(AnnouncementEndpoint.ManifestUrl)))
            {
                request.timeout = 15;
                request.SetRequestHeader("Cache-Control", "no-cache");
                request.SetRequestHeader("Pragma", "no-cache");
                yield return request.SendWebRequest();
                if (request.isNetworkError || request.isHttpError)
                {
                    Log("announcement.fetch_failed=" + request.error);
#if COMPAT_NOTICE_005
                    yield return FetchLibrary();
#endif
                    if (manifest == null) OpenOfflineMessage(false);
                    else ShowAvailable(false);
                    yield break;
                }
                AnnouncementManifest remote = null;
                string manifestJson = request.downloadHandler.text;
                Log("announcement.channel_response status=" + request.responseCode + " " + DescribeJson(manifestJson));
                try { remote = AnnouncementJson.Read<AnnouncementManifest>(manifestJson); }
                catch (Exception ex) { Log("announcement.json_failed=" + ex.GetType().Name + ":" + ex.Message); }
                string reason;
                if (!AnnouncementProtocol.PrepareChannel(remote, AnnouncementEndpoint.ManifestUrl, currentVersion, out reason))
                {
                    Log("announcement.manifest_rejected=" + reason);
#if COMPAT_NOTICE_005
                    yield return FetchLibrary();
#endif
                    if (manifest == null) OpenOfflineMessage(false);
                    else ShowAvailable(false);
                    yield break;
                }
                bool announcementsOnline = true;
                {
                    string announcementUrl;
                    if (!AnnouncementProtocol.TryTransportUrl(AnnouncementEndpoint.ManifestUrl, "announcement.json", out announcementUrl))
                    {
                        Log("announcement.url_rejected=true");
                        announcementsOnline = false;
                    }
                    else
                    {
                        announcementUrl = CacheBust(announcementUrl);
                        using (UnityWebRequest notices = UnityWebRequest.Get(announcementUrl))
                        {
                            notices.timeout = 15;
                            notices.SetRequestHeader("Cache-Control", "no-cache");
                            notices.SetRequestHeader("Pragma", "no-cache");
                            yield return notices.SendWebRequest();
                            AnnouncementRecord[] records = null;
                            if (!notices.isNetworkError && !notices.isHttpError)
                            {
                                try
                                {
                                    string json = notices.downloadHandler.text;
                                    Log("announcement.document_response status=" + notices.responseCode + " " + DescribeJson(json));
                                    AnnouncementDocument document = AnnouncementJson.Read<AnnouncementDocument>(json);
                                    records = document == null ? null : document.announcements;
                                    Log("announcement.document_parsed count=" + (records == null ? "null" : records.Length.ToString()));
                                    if (records == null)
                                    {
                                        AnnouncementRecord single = AnnouncementJson.Read<AnnouncementRecord>(json);
                                        if (single != null && !AnnouncementProtocol.IsBlank(single.id)) records = new[] { single };
                                    }
                                    if (!AnnouncementProtocol.PrepareAnnouncements(records, out reason)) { Log("announcement.document_rejected=" + reason); records = null; }
                                }
                                catch (Exception ex) { Log("announcement.document_invalid=" + ex.GetType().Name + ":" + ex.Message); }
                            }
                            else Log("announcement.document_fetch_failed=" + notices.error);
                            if (records == null) announcementsOnline = false;
                            else { remote.announcements = records; Log("announcement.document_loaded count=" + records.Length); }
                        }
                    }
                    if (!announcementsOnline) remote.announcements = manifest == null ? new AnnouncementRecord[0] : manifest.announcements;
                }
#if COMPAT_NOTICE_005
                yield return FetchLibrary();
#endif
                manifest = remote; AnnouncementStorage.SaveManifest(manifest, Log);
                state.lastSuccessfulManifestEtag = request.GetResponseHeader("ETag") ?? "";
                state.lastCheckUtc = DateTime.UtcNow.ToString("o"); AnnouncementStorage.SaveState(state, Log);
                ShowAvailable(announcementsOnline);
            }
        }

        // notice-005 自动更新暂时放弃（2026-12-04）；保留代码，不删除。
        // 如需恢复，定义 COMPAT_NOTICE_005 并部署 conflicts.json。
#if COMPAT_NOTICE_005
        IEnumerator FetchLibrary()
        {
            string url;
            if (!AnnouncementProtocol.TryTransportUrl(AnnouncementEndpoint.ManifestUrl, "conflicts.json", out url))
            {
                Log("library.url_rejected=true");
                yield break;
            }
            using (UnityWebRequest request = UnityWebRequest.Get(CacheBust(url)))
            {
                request.timeout = 15;
                request.SetRequestHeader("Cache-Control", "no-cache");
                request.SetRequestHeader("Pragma", "no-cache");
                yield return request.SendWebRequest();
                if (request.isNetworkError || request.isHttpError)
                {
                    Log("library.fetch_failed=" + request.error);
                    yield break;
                }
                try
                {
                    string json = request.downloadHandler.text;
                    Log("library.response status=" + request.responseCode + " " + DescribeJson(json));
                    ConflictLibraryDocument parsed = AnnouncementJson.Read<ConflictLibraryDocument>(json);
                    string reason;
                    if (!PrepareLibrary(parsed, out reason))
                    {
                        Log("library.rejected=" + reason);
                        yield break;
                    }
                    library = parsed;
                    AnnouncementStorage.SaveConflictLibrary(library, Log);
                    Log("library.loaded entries=" + (library.entries == null ? 0 : library.entries.Length) + " version=" + (library.version ?? "none"));
                }
                catch (Exception ex) { Log("library.invalid=" + ex.GetType().Name + ":" + ex.Message); }
            }
        }

        static bool PrepareLibrary(ConflictLibraryDocument value, out string error)
        {
            error = null;
            if (value == null) { error = "empty"; return false; }
            if (value.schema != 1) { error = "schema"; return false; }
            if (value.entries == null) value.entries = new ConflictLibraryEntry[0];
            if (value.entries.Length > 200) { error = "too_many"; return false; }
            foreach (ConflictLibraryEntry entry in value.entries)
            {
                if (entry == null || AnnouncementProtocol.IsBlank(entry.modFolder) && AnnouncementProtocol.IsBlank(entry.modId)) { error = "entry"; return false; }
                if (entry.severity != "severe" && entry.severity != "minor" && entry.severity != "fixed" && entry.severity != "apparent") { error = "severity"; return false; }
                if (entry.status != "confirmed" && entry.status != "testing") { error = "status"; return false; }
                if (entry.displayName == null || AnnouncementProtocol.IsBlank(entry.displayName.cn)) { error = "display"; return false; }
                if (entry.reason == null || AnnouncementProtocol.IsBlank(entry.reason.cn)) { error = "reason"; return false; }
            }
            return true;
        }
#endif

        void ShowAvailable(bool online)
        {
            if (manifest == null) return;
            AnnouncementVersion local, remote;
            bool validLocal = AnnouncementVersion.TryParse(currentVersion, out local);
            bool validRemote = AnnouncementVersion.TryParse(manifest.latest == null ? "0.0.0" : manifest.latest.version, out remote);
            bool newer = validLocal && validRemote && remote.CompareTo(local) > 0;
            bool mandatory = newer && remote.IsMajorComparedTo(local);
            AnnouncementRecord update = null;
            if (update == null && newer && manifest.announcements != null)
                update = manifest.announcements.FirstOrDefault(x => IsVisible(x) && x.type == "update" && (string.IsNullOrEmpty(x.version) || x.version == manifest.latest.version));
            if (newer && (mandatory || !string.Equals(deferredThisSession, manifest.latest.version, StringComparison.OrdinalIgnoreCase)))
            {
                ShowRecord(update, mandatory, online ? LocalizeTextDataModel.instance.GetText("rlui_ann_online_manifest") : LocalizeTextDataModel.instance.GetText("rlui_ann_cache_manifest"), true);
                if (mandatory) StartCoroutine(BeginDownloadAfterFrame());
                return;
            }
            AnnouncementRecord unread = FindFirstVisibleUnread();
            if (unread != null && !WasSeen(unread.id)) ShowRecord(unread, false, online ? LocalizeTextDataModel.instance.GetText("rlui_ann_online") : LocalizeTextDataModel.instance.GetText("rlui_ann_cache"), false);
        }

        IEnumerator BeginDownloadAfterFrame() { yield return null; if (!updateBusy) StartDownload(); }

        void ShowRecord(AnnouncementRecord record, bool mandatory, string status, bool showUpdatePrompt)
        {
            if (record == null)
            {
                GetPanel().ShowUpdatePrompt(LocalizeTextDataModel.instance.GetText("rlui_update_title"), LocalizeTextDataModel.instance.GetText("rlui_update_found"), LocalizeTextDataModel.instance.GetText("rlui_update_get_package"), mandatory);
                return;
            }
            string requestedLocale = CurrentLocale();
            AnnouncementLocale locale = record.GetLocale(requestedLocale);
            Log("announcement.locale requested=" + requestedLocale + " normalized=" + AnnouncementProtocol.NormalizeLocale(requestedLocale) + " selected=" + (locale == null ? "none" : locale.code));
            AnnouncementVersion local, remote;
            bool updateAvailable = manifest != null && manifest.latest != null && AnnouncementVersion.TryParse(currentVersion, out local) && AnnouncementVersion.TryParse(manifest.latest.version, out remote) && remote.CompareTo(local) > 0;
            if (showUpdatePrompt && string.Equals(record.type, "update", StringComparison.OrdinalIgnoreCase) && updateAvailable)
            {
                string updateBody = locale == null || locale.bodyRuns == null ? "" : string.Join("\n", locale.bodyRuns.Where(x => x != null).Select(x =>
                    (x.text ?? "") + (string.Equals(x.kind, "link", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(x.linkText)
                        ? LocalizeTextDataModel.instance.GetText("rlui_ann_link") : (x.linkText ?? ""))).ToArray());
                GetPanel().ShowUpdatePrompt(locale == null ? record.id : locale.title, locale == null ? "" : locale.subtitle, updateBody, mandatory);
            }
            else
            {
                GetPanel().ShowMessage(locale == null ? record.id : locale.title, locale == null ? "" : locale.subtitle, "", false, false, status);
                if (locale != null) GetPanel().SetBody(locale.bodyRuns);
            }
            GetPanel().SetList(RecordsForPanel(), CurrentLocale());
            GetPanel().gameObject.SetActive(true);
            if (!WasSeen(record.id))
            {
                state.lastSeenAnnouncementIds = (state.lastSeenAnnouncementIds ?? new string[0]).Concat(new[] { record.id }).ToArray();
                AnnouncementStorage.SaveState(state, Log);
            }
        }

        void OpenPanel()
        {
            AnnouncementRecord record = FindFirstVisible();
            if (record == null)
            {
                if (manifest == null) OpenOfflineMessage(true);
                else GetPanel().ShowMessage(LocalizeTextDataModel.instance.GetText("rlui_announcement"), LocalizeTextDataModel.instance.GetText("rlui_ann_empty_title"), LocalizeTextDataModel.instance.GetText("rlui_ann_empty_body"), false, false, "");
                return;
            }
            ShowRecord(record, false, LocalizeTextDataModel.instance.GetText("rlui_ann_center"), false);
        }

        void OpenSpecific(string id)
        {
            AnnouncementRecord record = FindById(id);
            if (record != null) ShowRecord(record, false, LocalizeTextDataModel.instance.GetText("rlui_ann_center"), false);
        }

        public static void OpenNotice(string id)
        {
            if (current == null) return;
#if COMPAT_NOTICE_005
            if (id == "notice-005") { try { S1Flow.Trigger("compat.notice_005", "source=announcement"); } catch { } }
#endif
            current.OpenSpecific(id);
        }

        public static void OpenCompatResult()
        {
            if (current == null) return;
            try
            {
                AnnouncementRecord record = current.BuildNotice006();
                if (record == null)
                {
                    current.OpenPanel();
                    return;
                }
                current.ShowRecord(record, false, LocalizeTextDataModel.instance.GetText("rlui_ann_center"), false);
                current.GetPanel().SetList(current.RecordsForPanel(), current.CurrentLocale());
                S1Flow.Trigger("compat.notice", "id=notice-006 findings=" + (CompatRuntime.Report.findings == null ? 0 : CompatRuntime.Report.findings.Length));
                current.Log("compat.result_opened status=" + CompatRuntime.Report.scanStatus + " findings=" + (CompatRuntime.Report.findings == null ? 0 : CompatRuntime.Report.findings.Length));
            }
            catch (Exception ex) { current.Log("compat.result_failed=" + ex.GetType().Name + ":" + ex.Message); }
        }

        void OpenOfflineMessage(bool showPanel)
        {
            Log("offline showPanel=" + showPanel);
            if (showPanel) GetPanel().ShowError(LocalizeTextDataModel.instance.GetText("rlui_ann_offline_body"));
        }

        AnnouncementPanel GetPanel()
        {
            if (panel != null) return panel;
            panel = AnnouncementPanel.Ensure();
            panel.UpdateClicked += OnUpdateClicked; panel.DeferClicked += OnDeferClicked;
            panel.AnnouncementSelected += OpenSpecific;
            return panel;
        }

        void OnDeferClicked()
        {
            if (manifest == null || manifest.latest == null) return;
            deferredThisSession = manifest.latest.version; state.deferredUpdateVersion = manifest.latest.version; AnnouncementStorage.SaveState(state, Log); GetPanel().Hide(); Log("update.deferred version=" + manifest.latest.version);
        }

        void OnUpdateClicked() { if (!updateBusy) StartDownload(); }

        void StartDownload()
        {
            if (manifest == null || manifest.latest == null || !IsSafeUrl(manifest.latest.packageUrl)) { GetPanel().ShowError(LocalizeTextDataModel.instance.GetText("rlui_update_invalid_url")); return; }
            updateBusy = true; GetPanel().ShowUpdatePrompt(LocalizeTextDataModel.instance.GetText("rlui_update_running"), manifest.latest.version, "", true); GetPanel().SetProgress(LocalizeTextDataModel.instance.GetText("rlui_update_downloading")); StartCoroutine(DownloadPackage(manifest.latest));
        }

        IEnumerator DownloadPackage(AnnouncementRelease release)
        {
            string root = Path.Combine(Path.Combine(Application.persistentDataPath, "LobotomyRougeLike"), "updates"); Directory.CreateDirectory(root);
            string temp = Path.Combine(root, "ykmt_LobotomyRougeLike_" + release.version + "_" + Guid.NewGuid().ToString("N") + ".zip.tmp");
            using (UnityWebRequest request = UnityWebRequest.Get(release.packageUrl))
            {
                request.downloadHandler = new DownloadHandlerFile(temp); request.timeout = 120; UnityWebRequestAsyncOperation operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    float progress = request.downloadProgress;
                    GetPanel().SetProgress(progress < 0f ? LocalizeTextDataModel.instance.GetText("rlui_update_downloading") : string.Format(LocalizeTextDataModel.instance.GetText("rlui_update_download_progress"), (progress * 100f).ToString("0.0")));
                    yield return null;
                }
                if (request.isNetworkError || request.isHttpError) { FailUpdate(string.Format(LocalizeTextDataModel.instance.GetText("rlui_update_download_failed"), request.error)); yield break; }
            }
            byte[] digest = ComputeDigest(temp);
            string hash = ToHex(digest);
            if (!AnnouncementProtocol.ValidSha256(release.sha256) || !string.Equals(hash, release.sha256, StringComparison.OrdinalIgnoreCase)) { FailUpdate(LocalizeTextDataModel.instance.GetText("rlui_update_hash_failed")); yield break; }
            if (!string.IsNullOrEmpty(release.signatureUrl))
            {
                if (string.IsNullOrEmpty(AnnouncementEndpoint.PublicKeyXml)) { FailUpdate(LocalizeTextDataModel.instance.GetText("rlui_update_no_key")); yield break; }
                bool signatureReady = false; bool signatureValid = false;
                yield return VerifySignature(release.signatureUrl, digest, value => { signatureReady = true; signatureValid = value; });
                if (!signatureReady || !signatureValid) { FailUpdate(LocalizeTextDataModel.instance.GetText("rlui_update_signature_failed")); yield break; }
            }
            string final = temp.Substring(0, temp.Length - 4); File.Move(temp, final);
            GetPanel().SetProgress(LocalizeTextDataModel.instance.GetText("rlui_update_verified"));
            if (!AnnouncementUpdateBridge.Launch(final, release.version, Log)) FailUpdate(LocalizeTextDataModel.instance.GetText("rlui_update_no_updater"));
        }

        void FailUpdate(string message) { updateBusy = false; GetPanel().ShowError(string.Format(LocalizeTextDataModel.instance.GetText("rlui_update_old_unchanged"), message)); Log("update.failed=" + message); }

        IEnumerator VerifySignature(string url, byte[] digest, Action<bool> completed)
        {
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.timeout = 30; yield return request.SendWebRequest();
                if (request.isNetworkError || request.isHttpError) { completed(false); yield break; }
                try
                {
                    byte[] signature = request.downloadHandler.data;
                    using (RSACryptoServiceProvider rsa = new RSACryptoServiceProvider())
                    {
                        rsa.FromXmlString(AnnouncementEndpoint.PublicKeyXml);
                        completed(rsa.VerifyHash(digest, CryptoConfig.MapNameToOID("SHA256"), signature));
                    }
                }
                catch { completed(false); }
            }
        }

        byte[] ComputeDigest(string path)
        {
            using (FileStream stream = File.OpenRead(path)) using (SHA256 sha = SHA256.Create())
                return sha.ComputeHash(stream);
        }

        string ToHex(byte[] bytes) { return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant(); }

        AnnouncementRecord[] RecordsForPanel()
        {
            List<AnnouncementRecord> records = new List<AnnouncementRecord>();
            if (manifest != null && manifest.announcements != null)
            {
                foreach (AnnouncementRecord record in manifest.announcements)
                {
                    if (record == null || record.id == "notice-005" || record.id == "notice-006") continue;
                    if (IsVisible(record)) records.Add(record);
                }
            }
#if COMPAT_NOTICE_005
            AnnouncementRecord publicList = BuildNotice005();
            if (publicList != null) records.Add(publicList);
#endif
            AnnouncementRecord localResult = BuildNotice006();
            if (localResult != null) records.Add(localResult);
            return records.ToArray();
        }

        // notice-005 自动更新暂时放弃（2026-12-04）；保留代码，不删除。
#if COMPAT_NOTICE_005
        AnnouncementRecord BuildNotice005()
        {
            try
            {
                List<AnnouncementContent> content = new List<AnnouncementContent>();
                CompatLibraryMatch[] matches = CompatRuntime.LibraryMatches();
                if (matches == null || matches.Length == 0)
                {
                    content.Add(new AnnouncementContent { text = "未发现与你当前安装的模组相关的已知冲突。" });
                }
                else
                {
                    AddGroup(content, "严重冲突", matches, "severe");
                    AddGroup(content, "轻微冲突", matches, "minor");
                    AddGroup(content, "已修复", matches, "fixed");
                    AddGroup(content, "看起来会冲突但实际不冲突", matches, "apparent");
                }
                content.Add(new AnnouncementContent { text = "本列表由在线兼容库自动更新，只显示有明确证据的条目，可能漏报。" });
                return MakeNotice("notice-005", "自动更新冲突模组列表（测试版）", content);
            }
            catch { return null; }
        }

        static void AddGroup(List<AnnouncementContent> content, string subtitle, CompatLibraryMatch[] matches, string severity)
        {
            bool any = false;
            foreach (CompatLibraryMatch match in matches) if (match != null && match.severity == severity) { any = true; break; }
            if (!any) return;
            content.Add(new AnnouncementContent { subtitle = subtitle });
            foreach (CompatLibraryMatch match in matches)
            {
                if (match == null || match.severity != severity) continue;
                string reason = string.IsNullOrEmpty(match.reason) ? "" : "\n" + match.reason;
                content.Add(new AnnouncementContent { text = "· " + match.title + reason });
            }
        }
#endif

        AnnouncementRecord BuildNotice006()
        {
            try
            {
                CompatReport report = CompatRuntime.Report;
                if (report == null || report.scanStatus == "not_run") return null;
                List<AnnouncementContent> content = new List<AnnouncementContent>();
                int severe = 0, minor = 0;
                if (report.findings != null)
                    foreach (CompatFinding finding in report.findings)
                    {
                        if (finding == null) continue;
                        if (finding.severity == "S1") severe++;
                        else if (finding.severity == "S2") minor++;
                    }
                content.Add(new AnnouncementContent { text = "本次检查仅包含已启用的模组，已知冲突模组请查看其它公告。" });
                content.Add(new AnnouncementContent { text = "检测时间：" + report.generatedAt + "\n检测目标：" + report.targetCount + "，用时 " + report.durationMs + "ms" });
                if (severe + minor == 0) content.Add(new AnnouncementContent { text = "本机未发现明确冲突（可能漏报）。" });
                else content.Add(new AnnouncementContent { text = "本机发现 " + (severe + minor) + " 项需要留意（严重 " + severe + "，轻微 " + minor + "）。" });
                if (report.findings != null)
                {
                    HashSet<string> shownText = new HashSet<string>(StringComparer.Ordinal);
                    foreach (CompatFinding finding in report.findings)
                    {
                        if (finding == null) continue;
                        string text = finding.message;
                        if (string.IsNullOrEmpty(text) || !shownText.Add(text)) continue;
                        content.Add(new AnnouncementContent { text = text });
                    }
                }
                content.Add(new AnnouncementContent { link = CompatRuntime.DetailScheme, linkText = "查看详细检测结果" });
                content.Add(new AnnouncementContent { link = CompatRuntime.DetailScheme, linkText = "查看详细检测结果" });
                return MakeNotice("notice-006", "本机兼容性检查结果", content);
            }
            catch { return null; }
        }

        static AnnouncementRecord MakeNotice(string id, string title, List<AnnouncementContent> content)
        {
            return new AnnouncementRecord
            {
                id = id,
                type = "permanent",
                startUtc = "",
                endUtc = "",
                locales = new[]
                {
                    new AnnouncementLocaleEntry
                    {
                        code = "cn",
                        title = title,
                        content = content == null ? new AnnouncementContent[0] : content.ToArray()
                    }
                }
            };
        }

        AnnouncementRecord FindById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return RecordsForPanel().FirstOrDefault(x => x != null && x.id == id && IsVisible(x));
        }

        AnnouncementRecord FindFirstVisible()
        {
            return RecordsForPanel().FirstOrDefault(IsVisible);
        }

        AnnouncementRecord FindFirstVisibleUnread()
        {
            AnnouncementRecord[] records = manifest == null || manifest.announcements == null ? new AnnouncementRecord[0] : manifest.announcements;
            return records.FirstOrDefault(x => IsVisible(x) && !WasSeen(x.id));
        }
        bool WasSeen(string id) { return state.lastSeenAnnouncementIds != null && state.lastSeenAnnouncementIds.Contains(id); }
        bool IsVisible(AnnouncementRecord item)
        {
            if (item == null) return false;
            if (item.type == "permanent" || item.type == "update") return true;
            DateTime start, end, now = DateTime.UtcNow;
            bool validStart = DateTime.TryParse(item.startUtc, null, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out start);
            bool validEnd = DateTime.TryParse(item.endUtc, null, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out end);
            return validStart && validEnd && start <= now && now < end;
        }

        string DescribeJson(string json)
        {
            if (json == null) return "length=null";
            string prefix = json.Substring(0, Math.Min(48, json.Length)).Replace("\r", " ").Replace("\n", " ");
            return "length=" + json.Length + " prefix=" + prefix;
        }

        string CurrentLocale()
        { try { return GlobalGameManager.instance == null ? "cn" : GlobalGameManager.instance.GetCurrentLanguage(); } catch { return "cn"; } }
        void Log(string message) { try { Harmony_Patch.LogInfo("[LobotomyRougeLike] announcement." + message); } catch { } }
    }
}
