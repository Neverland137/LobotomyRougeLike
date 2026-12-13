using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Runtime.Serialization.Formatters.Binary;
using System.Security.Cryptography;

namespace NewGameMode
{
    [Serializable]
    public sealed class RogueRun
    {
        public const string StartupRevision = "S1-R09-BUGFIX-20261205-v1";
        public int schemaVersion = 2;
        public long generation;
        public string runId = Guid.NewGuid().ToString("N");
        public string phase = "Deploy";
        public int runDay = 1, completedDays, retryUsed, difficulty;
        // New runs store the visible level (-5..-1, 1..15). Old saves keep
        // difficulty as the zero-based 0..14 value and fall back to difficulty + 1.
        [System.Runtime.Serialization.OptionalField] public int difficultyLevel = int.MinValue;
        public int VisibleDifficulty { get { return difficultyLevel == int.MinValue ? difficulty + 1 : difficultyLevel; } }
        public bool attemptInProgress, runSettled, success;
        public string failureReason = "";
        public uint randomState, seed;
        public string contractVersion = "S1-2";
        [System.Runtime.Serialization.OptionalField] public string initializationRevision;
        public string ministerId;
        public MinisterState ministerState = new MinisterState(), ministerDayStart;
        public DayLoopState daily = new DayLoopState(), dailyStart;
        public ShopState shop = new ShopState(), shopStart;
        public SpecialRouteState special = new SpecialRouteState(), specialStart;
        // Persist the per-run selection mask in every new save.
        public int emotionUsedMask;
        [System.Runtime.Serialization.OptionalField] public int emotionChoice = -1;
        [System.Runtime.Serialization.OptionalField] public bool emotionSelected;
        [System.Runtime.Serialization.OptionalField] public AxiomState axiom = new AxiomState();
        [System.Runtime.Serialization.OptionalField] public FurnaceState furnace = new FurnaceState();
        [System.Runtime.Serialization.OptionalField] public ResearchSupportState researchSupport = new ResearchSupportState();
        public string InitializationRevision { get { return initializationRevision ?? "S1-2"; } }
        public static bool IsSupportedRevision(string value)
        { return value == StartupRevision || value == "S1-R06-OMEN-BINAH-v1" || value == "S1-R07-PLAY-BUG-FIX-20261027-v1" || value == "S1-R08-MECHANICS-v1"; }
        [System.Runtime.Serialization.OptionalField] public string choiceStage = "";
        [System.Runtime.Serialization.OptionalField] public int dayLobEarned, dayWonderEarned;
        [System.Runtime.Serialization.OptionalField] public bool dayRewardPaid;
        [System.Runtime.Serialization.OptionalField] public Dictionary<long,int> dayAgentGrades = new Dictionary<long,int>();
        [System.Runtime.Serialization.OptionalField] public List<int> dayMemeIds = new List<int>();
        public int dayWonderNet, dayLobNet, dayDeaths, dayGearLoss, dayDeathBaseline, dayGearBaseline;
        [System.Runtime.Serialization.OptionalField] public int totalWonderEarned;
        public int[] starterChoices;
        public int starterSelected = -1;
        public Dictionary<string, object> world, dayStart;
        public List<long> deadAgents = new List<long>();
        public List<long> destroyedEquipment = new List<long>();
        [System.Runtime.Serialization.OptionalField] public List<int> removedMemes = new List<int>();
        [System.Runtime.Serialization.OptionalField] public int memeHighWater;
        [System.Runtime.Serialization.OptionalField] public float elapsedSeconds;
        [System.Runtime.Serialization.OptionalField] public int damage;
        [System.Runtime.Serialization.OptionalField] public bool retryOffered;
        [System.Runtime.Serialization.OptionalField] public List<string> presetFilteredModFolders = new List<string>();
        [System.Runtime.Serialization.OptionalField] public List<string> presetFilteredEquipmentModFolders = new List<string>();
        [System.Runtime.Serialization.OptionalField] public bool presetFilterNoticeShown;
        public List<string> daySettlements = new List<string>();
        public long equipmentHighWater, unitHighWater;
        public int agentHighWater;
        public string FinalId { get { return runId + ":final"; } }

        public static int InternalDay(int day)
        {
            if (day < 1 || day > 11) throw new ArgumentOutOfRangeException("day");
            return 29 + day;
        }
        public static float Goal(int day) { return StageTypeInfo.instnace.energyVal[InternalDay(day)] * .25f; }
        public bool CanFinish(float energy, int displayedOverload)
        { return attemptInProgress && (phase == "Manage" || phase == "BossReady") && energy >= Goal(runDay); }
        // Persist the returned state before restoring objects. A crash cannot grant another retry.
        public bool Interrupt()
        {
            if (!attemptInProgress) return false;
            attemptInProgress = false;
            phase = "RunResult";
            success = false;
            failureReason = "manual-end";
            return false;
        }
        public bool SettleDay()
        {
            string id = runId + ":day:" + runDay;
            if (daySettlements.Contains(id)) return false;
            daySettlements.Add(id);
            completedDays = Math.Max(completedDays, runDay);
            attemptInProgress = false;
            bool binah = special != null && special.route == "binah";
            bool finalDay = binah ? runDay == 6 : runDay == 5;
            phase = finalDay ? "RunResult" : "DayResult";
            success = finalDay;
            return true;
        }
        public int FinalAward { get { return success ? 30 : 2 * completedDays; } }
        public void Validate()
        {
            if (axiom == null) axiom = new AxiomState();
            if (furnace == null) furnace = new FurnaceState();
            if (researchSupport == null) researchSupport = new ResearchSupportState();
            if (presetFilteredModFolders == null) presetFilteredModFolders = new List<string>();
            if (presetFilteredEquipmentModFolders == null) presetFilteredEquipmentModFolders = new List<string>();
            if (!IsSupportedRevision(InitializationRevision))
                throw new IOException("Unsupported initialization revision; files preserved");
            if (!MinisterEffects.IsMinister(ministerId) || ministerState == null)
                throw new IOException("Invalid minister selection/state; files preserved");
            ministerState.Validate(runDay);
            if (daily == null) throw new IOException("Missing daily state");
            daily.Validate(runDay);
            if (shop == null) throw new IOException("Missing shop state");
            shop.Validate(runDay);
            if (special == null) throw new IOException("Missing special route state");
            special.RepairForLoad(runDay);
            special.Validate(runDay);
            axiom.Validate(runDay); furnace.Validate(); researchSupport.Validate(runDay);
            if (specialStart != null) { specialStart.RepairForLoad(runDay); specialStart.Validate(runDay); }
            if ((attemptInProgress || phase == "RetryRestore") && specialStart == null) throw new IOException("Missing special route day-start");
            if (shop.phase == "idle" && shop.employees.Exists(e => e.phase == "queued" && e.dueDay <= runDay)) throw new IOException("Unfinished shop arrival batch");
            if (shopStart != null) shopStart.Validate(runDay);
            if ((attemptInProgress || phase == "RetryRestore") && shopStart == null) throw new IOException("Missing shop day-start");
            if (dailyStart != null) dailyStart.Validate(runDay);
            if ((attemptInProgress || phase == "RetryRestore") && dailyStart == null) throw new IOException("Missing daily day-start");
            if (ministerDayStart != null) ministerDayStart.Validate(runDay);
            if ((attemptInProgress || phase == "RetryRestore") && (ministerDayStart == null || dayStart == null)) throw new IOException("Missing minister day-start");
            int level = VisibleDifficulty;
            if (schemaVersion != 2 || contractVersion != "S1-2" || generation < 0 || string.IsNullOrEmpty(runId) || runId.Length != 32 || retryUsed < 0 || retryUsed > 1 || completedDays < 0 || completedDays > 11 || level < -5 || level > 15 || level == 0)
                throw new IOException("Unsupported or invalid run");
            if (emotionUsedMask < 0 || emotionUsedMask > 15 || emotionChoice < -1 || emotionChoice > 3 || (emotionSelected && runDay <= 4 && emotionChoice < 0))
                throw new IOException("Invalid emotion state");
            if (removedMemes == null || deadAgents == null || destroyedEquipment == null || daySettlements == null || elapsedSeconds < 0f || damage < 0)
                throw new IOException("Missing run loss/settlement ledger");
            InternalDay(runDay);
            if (Array.IndexOf(new[] { "Deploy", "Manage", "BossReady", "BossActive", "DayResult", "DayChoice", "RetryRestore", "RunResult" }, phase) < 0)
                throw new IOException("Invalid phase");
            if (world == null || (attemptInProgress && dayStart == null)) throw new IOException("Missing world snapshot");
        }
    }

    [Serializable]
    public sealed class SpecialRouteState
    {
        public int timeCount, decisionDay, adventDay;
        public string timeState = "active", rewardPhase = "new", whitePhase = "new", departmentPhase = "new", startupPhase = "new", adventPhase = "new", route = "normal";
        public int rewardInstance = -1;
        public long whiteId = -1;
        public string whiteRoom = "";
        public bool whiteKilled;
        public List<Dictionary<string, object>> apostles = new List<Dictionary<string, object>>();
        public List<int> midnightDays = new List<int>();
        [System.Runtime.Serialization.OptionalField] public bool midnight2Done, midnight4Done;
        public int urbanRewardInstance = -1;
        public string omenPhase = "new", binahPhase = "new";
        public bool CanResume { get { return Safe(rewardPhase) && Safe(whitePhase) && Safe(departmentPhase) && Safe(startupPhase) && Safe(adventPhase); } }
        static bool Safe(string phase) { return phase == "new" || phase == "done"; }
        public bool RecordChange(string source, bool changed)
        {
            if (timeState != "active" || !changed || (source != "speed" && source != "pause" && source != "resume")) return false;
            timeCount++;
            if (timeCount == 99) timeState = "failed";
            return true;
        }
        public bool CanReward(int day) { return day == 3 && rewardPhase == "new" && timeState == "active" && timeCount < 90; }
        public static SpecialRouteState Retry(SpecialRouteState start, SpecialRouteState current)
        {
            var state = RogueSave.Clone(start);
            // Cumulative task facts and issued rewards never rewind with the world.
            state.timeCount = current.timeCount; state.timeState = current.timeState;
            state.rewardPhase = current.rewardPhase; state.rewardInstance = current.rewardInstance;
            state.route = current.route; state.decisionDay = current.decisionDay; state.omenPhase = current.omenPhase; state.urbanRewardInstance = current.urbanRewardInstance; state.binahPhase = current.binahPhase;
            state.midnightDays = new List<int>(current.midnightDays);
            state.midnight2Done = current.midnight2Done; state.midnight4Done = current.midnight4Done;
            return state;
        }
        public void RepairForLoad(int day)
        {
            var fixes = new List<string>();
            if (Array.IndexOf(new[] { "normal", "hokma", "binah" }, route) < 0) { route = "normal"; fixes.Add("route"); }
            if (timeCount < 0) { timeCount = 0; fixes.Add("timeCount.low"); }
            if (timeCount > 99) { timeCount = 99; fixes.Add("timeCount.high"); }
            if (timeCount == 99 && timeState != "failed") { timeState = "failed"; fixes.Add("timeState.failed"); }
            if (timeState == "failed" && timeCount != 99) { timeCount = 99; fixes.Add("failed.timeCount"); }
            if (timeState == "completed" && timeCount >= 99) { timeCount = 98; fixes.Add("completed.timeCount"); }
            if (Array.IndexOf(new[] { "active", "failed", "completed" }, timeState) < 0) { timeState = "active"; fixes.Add("timeState"); }
            if (decisionDay < 0 || decisionDay > day || (decisionDay != 0 && decisionDay != 3 && decisionDay != 4 && decisionDay != 5 && decisionDay != 6))
            { decisionDay = 0; fixes.Add("decisionDay"); }
            foreach (var p in new[] { rewardPhase, whitePhase, departmentPhase, startupPhase, adventPhase })
                if (Array.IndexOf(new[] { "new", "intent", "done", "error" }, p) < 0) fixes.Add("phase");
            if (Array.IndexOf(new[] { "new", "intent", "done", "error" }, rewardPhase) < 0) rewardPhase = "new";
            if (Array.IndexOf(new[] { "new", "intent", "done", "error" }, whitePhase) < 0) whitePhase = "new";
            if (Array.IndexOf(new[] { "new", "intent", "done", "error" }, departmentPhase) < 0) departmentPhase = "new";
            if (Array.IndexOf(new[] { "new", "intent", "done", "error" }, startupPhase) < 0) startupPhase = "new";
            if (Array.IndexOf(new[] { "new", "intent", "done", "error" }, adventPhase) < 0) adventPhase = "new";
            foreach (var phase in new[] { "reward", "white", "department", "startup", "advent" })
            {
                string value = phase == "reward" ? rewardPhase : phase == "white" ? whitePhase : phase == "department" ? departmentPhase : phase == "startup" ? startupPhase : adventPhase;
                if (value != "intent" && value != "error") continue;
                if (phase == "reward") rewardPhase = "new";
                else if (phase == "white") whitePhase = "new";
                else if (phase == "department") departmentPhase = "new";
                else if (phase == "startup") startupPhase = "new";
                else adventPhase = "new";
                fixes.Add(phase + ".interrupted");
            }
            if (adventDay < 0) { adventDay = 0; fixes.Add("adventDay.low"); }
            if (adventDay > day) { adventDay = day; fixes.Add("adventDay.high"); }
            if (rewardInstance < -1) { rewardInstance = -1; fixes.Add("rewardInstance"); }
            if (urbanRewardInstance < -1) { urbanRewardInstance = -1; fixes.Add("urbanRewardInstance"); }
            if (whiteId < -1) { whiteId = -1; fixes.Add("whiteId"); }
            if (whiteRoom == null) { whiteRoom = ""; fixes.Add("whiteRoom"); }
            if (apostles == null) apostles = new List<Dictionary<string, object>>();
            if (apostles.Count != 0 && apostles.Count != 12) { apostles.Clear(); fixes.Add("apostles"); }
            else if (apostles.Count == 12 && apostles.Exists(a => a == null || !a.ContainsKey("isntId") || !a.ContainsKey("NameId") || !a.ContainsKey("Name") || !a.ContainsKey("HairData") || !a.ContainsKey("HairColor")))
            { apostles.Clear(); fixes.Add("apostles.invalid"); }
            if (adventPhase == "done" && (adventDay < 5 || apostles.Count != 12)) { adventPhase = "new"; fixes.Add("adventPhase"); }
            if (midnightDays == null) midnightDays = new List<int>();
            int removed = midnightDays.RemoveAll(d => d < 7 || d > 10);
            if (removed > 0) fixes.Add("midnightDays");
            if (rewardPhase == "done" && (day < 3 || rewardInstance < 0)) { rewardPhase = "new"; rewardInstance = -1; fixes.Add("rewardPhase.invalid"); }
            if (rewardPhase == "done" && timeState != "completed") { timeState = "completed"; timeCount = Math.Min(timeCount, 98); fixes.Add("timeState.completed"); }
            if (timeState == "completed" && timeCount >= 99) { timeCount = 98; fixes.Add("timeState.completed.count"); }
            if (timeState == "completed" && rewardPhase != "done") { timeState = "active"; fixes.Add("timeState.rollback"); }
            if (omenPhase == "done" && urbanRewardInstance < 0) { omenPhase = "new"; fixes.Add("omenPhase"); }
            if (binahPhase == "done" && (route != "binah" || day < 5)) { binahPhase = "new"; fixes.Add("binahPhase"); }
            if (whitePhase == "done" && (day < 4 || whiteId < 0 || string.IsNullOrEmpty(whiteRoom))) { whitePhase = "new"; whiteId = -1; whiteRoom = ""; fixes.Add("whitePhase"); }
            if (departmentPhase == "done" && day < 4) { departmentPhase = "new"; fixes.Add("departmentPhase"); }
            if (route == "hokma" && decisionDay < 3) { decisionDay = day >= 3 ? 3 : 0; fixes.Add("hokma.decisionDay"); }
            if (route == "binah" && decisionDay < 4) { decisionDay = day >= 4 ? 4 : 0; fixes.Add("binah.decisionDay"); }
            if (startupPhase == "done" && (route != "hokma" || decisionDay < 3)) { startupPhase = "new"; fixes.Add("startupPhase"); }
            if (whiteKilled && (route != "hokma" || decisionDay < 3 || startupPhase != "done")) { whiteKilled = false; fixes.Add("whiteKilled"); }
            if (fixes.Count > 0)
            {
                try { S1Flow.Trigger("special.repair", "day=" + day + " fixes=" + string.Join(",", fixes.ToArray())); } catch { }
            }
        }
        public void Validate(int day)
        {
            if (timeCount < 0 || timeCount > 99 || (timeCount == 99 && timeState != "failed") ||
                (timeState == "failed" && timeCount != 99) || (timeState == "completed" && timeCount >= 99) ||
                Array.IndexOf(new[] { "active", "failed", "completed" }, timeState) < 0 ||
                Array.IndexOf(new[] { "normal", "hokma", "binah" }, route) < 0 || decisionDay < 0 || decisionDay > day || (decisionDay != 0 && decisionDay != 3 && decisionDay != 4 && decisionDay != 5 && decisionDay != 6) ||
                adventDay < 0 || adventDay > day || apostles == null || whiteRoom == null || whiteId < -1 || rewardInstance < -1 || midnightDays == null)
                throw new IOException("Invalid special route state");
            foreach (string p in new[] { rewardPhase, whitePhase, departmentPhase, startupPhase, adventPhase })
                if (Array.IndexOf(new[] { "new", "intent", "done", "error" }, p) < 0) throw new IOException("Invalid special operation phase");
            if ((rewardPhase == "done" && (day < 3 || rewardInstance < 0 || timeState != "completed")) ||
                (omenPhase == "done" && urbanRewardInstance < 0) ||
                (midnightDays.Exists(d => d < 7 || d > 10) || midnightDays.Count > 2) ||
                (binahPhase == "done" && (route != "binah" || day < 5)) ||
                (timeState == "completed" && rewardPhase != "done") ||
                (whitePhase == "done" && (day < 4 || whiteId < 0 || whiteRoom.Length == 0)) ||
                (departmentPhase == "done" && day < 4) || (route == "hokma" && decisionDay < 3) ||
                (route == "binah" && decisionDay < 4) ||
                (startupPhase == "done" && (route != "hokma" || decisionDay < 3)) ||
                (whiteKilled && (route != "hokma" || decisionDay < 3 || startupPhase != "done")))
                throw new IOException("Inconsistent special route operation");
            if (apostles.Count != 0 && apostles.Count != 12) throw new IOException("Incomplete employee apostle roster");
            var ids = new HashSet<long>();
            foreach (var a in apostles)
                if (a == null || !a.ContainsKey("isntId") || !(a["isntId"] is long) || (long)a["isntId"] < 0 || !ids.Add((long)a["isntId"]) ||
                    !a.ContainsKey("NameId") || !a.ContainsKey("Name") || !a.ContainsKey("HairData") || !a.ContainsKey("HairColor"))
                    throw new IOException("Invalid employee apostle record");
            if (adventPhase == "done" && (adventDay < 5 || apostles.Count != 12)) throw new IOException("Missing completed advent roster");
        }
    }

    [Serializable]
    public sealed class ShopSlot
    {
        public int index, memeId = -1, grade, price;
        public string kind;
        public bool bought, curseOverride;
        public List<int> equipment = new List<int>();
        public List<long> equipmentInstances = new List<long>();
    }
    [Serializable]
    public sealed class ShopEmployee
    {
        public string id, phase = "queued";
        public int purchasedDay, dueDay, count;
        public int[] stats;
        public List<long> instances = new List<long>();
    }
    [Serializable]
    public sealed class ShopState
    {
        public int day, baseCount, totalCount, generation, refreshLimit = 1, used;
        public bool opened;
        [System.Runtime.Serialization.OptionalField] public bool level5Decided;
        public string phase = "idle", action = "";
        public List<ShopSlot> slots = new List<ShopSlot>();
        [System.Runtime.Serialization.OptionalField] public List<ShopSlot> curseSlots = new List<ShopSlot>();
        public List<ShopEmployee> employees = new List<ShopEmployee>();
        public bool CanResume { get { return phase == "idle" && employees.TrueForAll(e => e.phase == "queued" || e.phase == "done"); } }
        public void Validate(int runDay)
        {
            if (curseSlots == null) curseSlots = new List<ShopSlot>();
            if (day < 0 || day > runDay || generation < 0 || refreshLimit < 1 || refreshLimit > 1000 || used < 0 || used > refreshLimit || slots == null || employees == null ||
                Array.IndexOf(new[] { "idle", "intent", "applying", "error" }, phase) < 0 || (opened && (baseCount < 8 || baseCount > 15 || totalCount < 1 || totalCount > 64 || slots.Count != totalCount || curseSlots.Count > 3)))
                throw new IOException("Invalid shop state");
            if (!opened && (slots.Count != 0 || curseSlots.Count != 0)) throw new IOException("Unopened shop has stock");
            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s == null || s.index != i || s.memeId < -1 || s.price < -WonderModel.MaxBalance || s.grade < 0 || s.grade > 4 || s.equipment == null || s.equipmentInstances == null || s.equipment.Exists(n => n < 0) || s.equipmentInstances.Exists(n => n < 0) || s.equipmentInstances.Count > s.equipment.Count ||
                    Array.IndexOf(new[] { "ordinary", "special", "inspiration", "grade3", "curse" }, s.kind) < 0 || (s.memeId < 0 && (s.bought || s.kind != "inspiration")) || (s.memeId < 0 && s.price != 0))
                    throw new IOException("Invalid shop slot");
            }
            for (int i = 0; i < curseSlots.Count; i++)
            {
                var s = curseSlots[i];
                if (s == null || s.index != i || s.memeId < 0 || !"curse".Equals(s.kind, StringComparison.Ordinal) || s.price >= 0 || s.bought && s.memeId < 0)
                    throw new IOException("Invalid shop curse slot");
            }
            var ids = new HashSet<string>(); var staff = new HashSet<long>();
            foreach (var e in employees)
            {
                if (e == null || string.IsNullOrEmpty(e.id) || !ids.Add(e.id) || e.purchasedDay < 1 || e.purchasedDay > runDay || e.dueDay != e.purchasedDay + 1 || e.count < 1 || e.count > 1000 ||
                    e.stats == null || e.stats.Length != e.count * 4 || Array.Exists(e.stats, n => n < 1 || n > 1000) || e.instances == null || e.instances.Count > e.count ||
                    Array.IndexOf(new[] { "queued", "intent", "applying", "done" }, e.phase) < 0 || (e.phase == "queued" && e.instances.Count != 0) || (e.phase == "done" && e.instances.Count != e.count))
                    throw new IOException("Invalid shop employee order");
                foreach (long id in e.instances) if (id < 0 || !staff.Add(id)) throw new IOException("Duplicate shop employee instance");
            }
        }
    }

    [Serializable]
    public sealed class DayGrant
    {
        public string id, phase = "new", department = "", node = "";
        public int category, level, grade, item, armor, amount, gearType, count = 1;
        public int[] stats;
        public bool assigned;
        [System.Runtime.Serialization.OptionalField] public bool forceMemeGradeTwo;
        public long agent = -1;
        public List<long> equipment = new List<long>();
    }

    [Serializable]
    public sealed class DayLoopState
    {
        public int day, processedLevel = 1, nextId, pityDay;
        public bool ending, ordealStarted;
        [System.Runtime.Serialization.OptionalField] public int emotionChoice = -1;
        [System.Runtime.Serialization.OptionalField] public string emotionRewardPhase = "new";
        [System.Runtime.Serialization.OptionalField] public List<int> emotionRewardIds = new List<int>();
        [System.Runtime.Serialization.OptionalField] public int emotionRewardSelected = -1;
        [System.Runtime.Serialization.OptionalField] public int emotionRewardGrade, emotionRewardRemaining;
        public List<EnergyAndOverload_Patch.RGRandomEventManager.EXTRAMission> tasks = new List<EnergyAndOverload_Patch.RGRandomEventManager.EXTRAMission>();
        public List<DayGrant> events = new List<DayGrant>();
        public void Validate(int runDay)
        {
            if (day < 0 || day > runDay || processedLevel < 1 || processedLevel > 10 || nextId < 0 || pityDay < 0 || pityDay > runDay + 1 || tasks == null || events == null || emotionRewardIds == null || (emotionRewardPhase != "new" && emotionRewardPhase != "pending" && emotionRewardPhase != "done"))
                throw new IOException("Invalid daily state");
            var ids = new HashSet<string>();
            foreach (var t in tasks)
            {
                if (t == null || string.IsNullOrEmpty(t.id) || !ids.Add(t.id) || t.level < 1 || t.level > 2 || t.goal < 1 || !DayLoop.Finite(t.count) || t.count < 0 || t.count > t.goal || !DayLoop.Finite(t.remaining) || t.remaining < -1 || t.remaining > 150 || t.choices == null || t.choices.Count > 3 || t.choices.Count != new HashSet<int>(t.choices).Count || t.choices.Exists(x => x < 0 || x > 4) || t.selected < -1 || t.selected >= t.choices.Count)
                    throw new IOException("Invalid ordinary task");
                if (t.urgentEscape) {
                    if (t.name != "E5" || t.level != 2 || t.goal != 1 || t.risk_level != 0 || t.targetCreature < 0 || !t.timed || t.remaining < -1 || t.remaining > 60 || (t.rewardOpened && (t.count != t.goal || t.choices.Count < 2)) || (t.rewardClaimed && !t.failed && (t.grant == null || (t.grant.phase != "done" && t.grant.phase != "empty"))))
                        throw new IOException("Inconsistent escape task");
                } else if (Array.IndexOf(new[] { "E1", "E2", "E3", "E4" }, t.name) < 0 || (t.name == "E2" ? t.risk_level < 3 || t.risk_level > 5 : t.risk_level != 0) ||
                    (t.rewardOpened && (t.count != t.goal || t.choices.Count < 2)) || (t.rewardClaimed && (t.grant == null || (t.grant.phase != "done" && t.grant.phase != "empty"))))
                    throw new IOException("Inconsistent ordinary task");
                if (t.grant != null) { ValidateGrant(t.grant); if (t.grant.id != t.id + ":reward" || t.selected < 0) throw new IOException("Invalid task grant ownership"); }
            }
            foreach (var g in events) { ValidateGrant(g); if (!ids.Add(g.id)) throw new IOException("Duplicate daily event"); }
        }
        static void ValidateGrant(DayGrant g)
        {
            if (g == null || string.IsNullOrEmpty(g.id) || g.equipment == null || g.category < 0 || g.category > 5 || g.level < 0 || g.level > 2 || g.count < 1 || g.count > 1000 ||
                Array.IndexOf(new[] { "new", "intent", "applying", "done", "empty", "error" }, g.phase) < 0)
                throw new IOException("Invalid daily grant");
            if ((g.category == 1 || g.category == 5) && (g.stats == null || g.stats.Length != 4 * g.count || Array.Exists(g.stats, n => n < 1 || n > 1000))) throw new IOException("Invalid grant employee stats");
        }
        public bool CanResume
        {
            get { return !ending && events.TrueForAll(g => TerminalOrNew(g)) && tasks.TrueForAll(t => t.grant == null || TerminalOrNew(t.grant)); }
        }
        static bool TerminalOrNew(DayGrant g) { return g.phase == "new" || g.phase == "done" || g.phase == "empty"; }
    }

    [Serializable]
    public sealed class MinisterTimer
    {
        public float remaining, slow;
        public MinisterTimer(float seconds) { remaining = seconds; }
        public bool Advance(float seconds)
        {
            slow = Math.Max(0, slow - seconds);
            remaining -= seconds;
            return remaining <= 0;
        }
    }

    [Serializable]
    public sealed class MinisterState
    {
        public int timerDay, alarmDay;
        public List<string> observedAwards = new List<string>();
        public Dictionary<long, MinisterTimer> timers = new Dictionary<long, MinisterTimer>();
        public bool ConsumeAlarm(int day, int level)
        {
            if (level < 2 || alarmDay == day) return false;
            alarmDay = day; return true; // Q01-B: even an empty candidate pool consumes the day.
        }
        public bool AwardObservation(string key)
        { if (observedAwards.Contains(key)) return false; observedAwards.Add(key); return true; }
        public static MinisterState Retry(MinisterState start, MinisterState current)
        {
            var restored = RogueSave.Clone(start);
            restored.alarmDay = current.alarmDay; // Information/reward records rewind together; losses do not.
            return restored;
        }
        public void Validate(int day)
        {
            if (timerDay < 0 || timerDay > day || alarmDay < 0 || alarmDay > day || observedAwards == null || timers == null)
                throw new IOException("Invalid minister state");
            var unique = new HashSet<string>();
            foreach (var key in observedAwards) if (string.IsNullOrEmpty(key) || !unique.Add(key)) throw new IOException("Invalid observation award key");
            foreach (var pair in timers)
                if (pair.Key < 0 || pair.Value == null || float.IsNaN(pair.Value.remaining) || float.IsInfinity(pair.Value.remaining) ||
                    pair.Value.remaining <= 0 || pair.Value.remaining > 70 || float.IsNaN(pair.Value.slow) || float.IsInfinity(pair.Value.slow) || pair.Value.slow < 0 || pair.Value.slow > 10)
                    throw new IOException("Invalid minister timer");
        }
    }

    [Serializable]
    public sealed class RogueProfile
    {
        public int schemaVersion = 1, zohar, highestUnlockedDifficulty;
        public long generation;
        public Dictionary<string, int> settlements = new Dictionary<string, int>();
        public void Validate() { if(schemaVersion!=1 || generation<0 || zohar<0 || highestUnlockedDifficulty<0 || highestUnlockedDifficulty>5 || settlements==null) throw new IOException("Invalid profile"); }
        public bool Apply(RogueRun run)
        {
            Validate();
            if (run.phase != "RunResult") throw new InvalidOperationException("Unfinished run");
            int previous;
            if (settlements.TryGetValue(run.FinalId, out previous))
            { if (previous != run.FinalAward) throw new IOException("Settlement mismatch"); return false; }
            checked { zohar += run.FinalAward; }
            settlements.Add(run.FinalId, run.FinalAward);
            if (run.success) highestUnlockedDifficulty = Math.Max(highestUnlockedDifficulty, 1);
            return true;
        }
    }

    // Game-native serializable dictionaries only; no MonoBehaviour, scenes or battle objects.
    public static class RogueSave
    {
        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        static extern bool FlushFileBuffers(IntPtr handle);
        const long MaxBytes = 64L * 10024L * 10024L;
        public static byte[] Serialize(object value)
        { using (var s = new MemoryStream()) { new BinaryFormatter().Serialize(s, value); return s.ToArray(); } }
        public static T Clone<T>(T value)
        { using (var s = new MemoryStream(Serialize(value))) return (T)new BinaryFormatter().Deserialize(s); }
        static byte[] Digest(byte[] bytes) { using (var sha = SHA256.Create()) return sha.ComputeHash(bytes); }
        static T ReadOne<T>(string path)
        {
            using (var r = new BinaryReader(File.OpenRead(path)))
            {
                var s = r.BaseStream;
                if (r.ReadInt32() != 0x31474C52 || r.ReadInt32() != 1) throw new IOException("Unsupported save header/schema");
                int length = r.ReadInt32();
                if (length < 1 || length > MaxBytes || s.Length != 44L + length) throw new IOException("Invalid save length");
                byte[] expected = r.ReadBytes(32), data = r.ReadBytes(length), actual = Digest(data);
                for (int i = 0; i < 32; i++) if (expected[i] != actual[i]) throw new IOException("Save checksum mismatch");
                using (var body = new MemoryStream(data)) return (T)new BinaryFormatter().Deserialize(body);
            }
        }
        public static T Read<T>(string path, Func<T> create)
        {
            if (!File.Exists(path) && !File.Exists(path + ".previous")) return create();
            try { return ReadOne<T>(path); }
            catch (Exception)
            {
                try { return ReadOne<T>(path + ".previous"); }
                catch (Exception second) { throw new IOException("Both save generations invalid; files preserved", second); }
            }
        }
        public static void Write<T>(string path, T value)
        {
            byte[] data = Serialize(value);
            if (data.Length > MaxBytes) throw new IOException("Save too large");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            string temp = path + ".tmp." + Guid.NewGuid().ToString("N");
            try
            {
                using (var w = new BinaryWriter(new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)))
                {
                    var s = (FileStream)w.BaseStream;
                    w.Write(0x31474C52); w.Write(1); w.Write(data.Length); w.Write(Digest(data)); w.Write(data); w.Flush(); s.Flush();
                    // Unity bundled Mono SafeFileHandle wrappers can close reused handles after GC.
                    // Keep the stream as the sole owner and flush its native handle directly.
#pragma warning disable 618
                    if (!FlushFileBuffers(s.Handle)) throw new IOException("FlushFileBuffers failed: " + System.Runtime.InteropServices.Marshal.GetLastWin32Error());
#pragma warning restore 618
                }
                ReadOne<T>(temp);
                if (File.Exists(path))
                {
                    string backup = path + ".previous";
                    try
                    {
                        if (File.Exists(backup)) File.Delete(backup);
                        File.Replace(temp, path, backup);
                    }
                    catch (IOException first)
                    {
                        Harmony_Patch.LogWarning("[LobotomyRougeLike] save.replace.retry " + first.GetType().Name + " win32=" + System.Runtime.InteropServices.Marshal.GetLastWin32Error() + " path=" + Path.GetFileName(path));
                        try
                        {
                            if (File.Exists(backup)) File.Delete(backup);
                            File.Replace(temp, path, backup);
                        }
                        catch (IOException second)
                        {
                            Harmony_Patch.LogWarning("[LobotomyRougeLike] save.replace.fallback copy=true " + second.GetType().Name + " win32=" + System.Runtime.InteropServices.Marshal.GetLastWin32Error() + " path=" + Path.GetFileName(path));
                            File.Copy(temp, path, true);
                        }
                    }
                }
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}


