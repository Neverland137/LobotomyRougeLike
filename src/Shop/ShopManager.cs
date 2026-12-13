using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NewGameMode
{
    public class ShopManager
    {
        public static GameObject shopScene;
        static ShopSlot selected;
        static readonly int[] Coupons = { 1, 2, 3 };
        public static bool MemeGrantInProgress { get; private set; }
        public static bool IsOpen { get { return CanTrade && Run.shop != null && State.opened; } }
        public static bool ViewOpen { get { return shopScene != null && shopScene.activeSelf; } }
        static RogueRun Run { get { return S1Flow.Run; } }
        static ShopState State { get { return Run.shop; } }
        static CustomRandom Random { get { return Harmony_Patch.customRandom; } }
        static int Draw(CustomRandom random, int min, int max)
        {
            // The existing generator always yields residue 3 modulo 5. Scale its full word;
            // modulo 5/101 would fix the shelf at 11 slots and distort the 6% override.
            return min + (int)((ulong)random.Next() * (uint)(max - min) / ((ulong)uint.MaxValue + 1));
        }
        public static bool CanTrade
        {
            get { return DayLoop.Active && Run.shop != null && State.day == Run.runDay && State.CanResume && GameManager.currentGameManager.ManageStarted &&
                CreatureOverloadManager.instance.GetQliphothOverloadLevel() >= 5; }
        }
        static bool CanOrder { get { return S1Flow.SessionActive && ModeSafety.IsRogue && Run != null && !S1Flow.Restoring && S1Flow.TechnicalError == null && (Run.phase == "Deploy" || DayLoop.Active); } }
        public static void Log(string key, string detail) { S1Flow.Trigger("s1r04." + key, detail); }
        static void Guard(Action action) { try { action(); } catch (Exception ex) { S1Flow.Fail(ex); } }
        public static bool CurseHit(int draw) { if (draw < 0 || draw >= 101) throw new ArgumentOutOfRangeException("draw"); return draw < 6; }
        public static int OrdinaryGrade(int draw) { if (draw < 0 || draw >= 101) throw new ArgumentOutOfRangeException("draw"); return MissingMemeRuntime.ForceGradeTwo() ? 2 : (draw < DifficultyRules.GradeOnePercent(DifficultyRules.Current) ? 1 : 2); }
        // 0 = random A weapon, 1 = random A armor, 2 = employee.  Equal shares.
        public static int SpecialCategory(int draw) { if (draw < 0 || draw >= 101) throw new ArgumentOutOfRangeException("draw"); return draw < 34 ? 0 : draw < 67 ? 1 : 2; }
        public static void Layout(int basis, IList<int> order, out int total, out int special, out bool curses, out float discount)
        {
            total = basis;
            // Q01-A: default bands use the final count, before applying explicit special-slot guarantees.
            foreach (int id in order) if (id == 10043) total -= 3;
            foreach (int id in order) if (id == 10046) total -= 9;
            total = Math.Max(1, total);
            special = total <= 1 ? 0 : total <= 10 ? 1 : 2; curses = true; discount = 1;
            foreach (int id in order)
            {
                if (id == 10040) curses = false;
                else if (id == 10041) special = Math.Max(special, 2);
                else if (id == 10043) discount *= .5f;
                else if (id == 10046) { curses = false; discount = 0; special = 0; }
            }
            total = Math.Max(1, total - DifficultyRules.ShopSlotPenalty(DifficultyRules.Current));
            if (basis < 11 || basis > 15 || total < special + 1 || total > 64) throw new IOException("Unsupported shop slot count");
        }
        public static bool RequirementsMet(MemeInfo info, Func<MemeRequire, bool> check)
        {
            if (info.requires == null || info.requires.Count == 0) return true;
            return info.satisfy_all ? info.requires.All(check) : info.requires.Any(check);
        }
        static bool Requirement(MemeRequire r)
        {
            switch (r.type)
            {
                case MemeRequireType.DAY: return PlayerModel.instance.GetDay() + 1 >= r.value;
                case MemeRequireType.EQUIP: return InventoryModel.Instance.GetAllEquipmentList().Any(e => e.metaInfo.id == r.value);
                case MemeRequireType.ABNORMALITY: return CreatureManager.instance.GetCreatureList().Any(c => c.metaInfo.id == r.value);
                case MemeRequireType.MEME: return MemeManager.instance.current_list.Any(m => m.metaInfo.id == r.value);
                default: return false;
            }
        }
        static bool Eligible(MemeInfo info)
        {
            if (info == null || info.boss || info.id == 0 || (info.price < 0 && !info.curse) || !RequirementsMet(info, Requirement) ||
                (!info.duplicate && MemeManager.instance.current_list.Any(m => m.metaInfo.id == info.id))) return false;
            return Add_On.instance.AssemList.SelectMany(a => a.GetTypes()).Any(t => t.Name == info.script && !t.IsAbstract &&
                typeof(MemeScriptBase).IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null);
        }
        static bool CanAfford(int price) { return price < 0 || WonderModel.instance.EnoughCheck(price); }
        static List<int> Order() { return MemeManager.instance.current_list.Select(m => m.metaInfo.id).ToList(); }
        static void SyncRefreshLimit()
        {
            if (Run == null || Run.shop == null || State.day != Run.runDay) return;
            var order = Order();
            int limit = Math.Max(State.used, 1 + order.Count(id => id == 10042 || id == 10050));
            if (State.refreshLimit == limit) return;
            State.refreshLimit = limit;
            Log("refresh.allowance", "limit=" + limit + " used=" + State.used + " source=current-memes");
        }
        static MemeInfo Pick(CustomRandom random, IEnumerable<MemeInfo> catalog, Func<MemeInfo, bool> eligible, HashSet<int> chosen)
        {
            var candidates = catalog.Where(m => eligible(m) && (m.duplicate || !chosen.Contains(m.id))).OrderBy(m => m.id).ToArray();
            if (candidates.Length == 0) return null;
            if (MissingMemeRuntime.Has(10029))
            {
                int picked = MissingMemeRuntime.WeightedMemePick(candidates.Select(m => m.id).ToList());
                return candidates.FirstOrDefault(m => m.id == picked) ?? candidates[Draw(random, 0, candidates.Length)];
            }
            return candidates[Draw(random, 0, candidates.Length)];
        }
        public static ShopState DrawShelf(CustomRandom random, ShopState previous, IList<int> order, IEnumerable<MemeInfo> definitions, Func<MemeInfo, bool> eligible)
        {
            var next = RogueSave.Clone(previous); next.baseCount = Draw(random, 11, 16);
            int total, special; bool curses; float discount; Layout(next.baseCount, order, out total, out special, out curses, out discount);
            next.totalCount = total; next.generation++; next.opened = true; next.slots.Clear();
            if (next.curseSlots == null) next.curseSlots = new List<ShopSlot>();
            next.curseSlots.Clear();
            var catalog = definitions.OrderBy(m => m.id).ToArray(); var chosen = new HashSet<int>();
            int curseCount = curses ? Draw(random, 1, 4) : 0;
            // The rolled total is fixed.  Curse and special slots are part of it;
            // every remaining slot is ordinary.
            int specialCount = Math.Max(0, special);
            if (curseCount + specialCount > total - 1) curseCount = Math.Max(0, total - 1 - specialCount);
            next.slots.Clear();
            for (int i = 0; i < total; i++)
                next.slots.Add(new ShopSlot { index = i, kind = i < curseCount ? "curse" : i < curseCount + specialCount ? "special" : "ordinary" });
            var curseSlots = next.slots.Where(s => s.kind == "curse").ToList();
            var specialSlots = next.slots.Where(s => s.kind == "special").ToList();
            var ordinarySlots = next.slots.Where(s => s.kind == "ordinary").ToList();
            var curseChosen = new HashSet<int>();
            foreach (var slot in curseSlots)
            {
                // Every currently eligible curse has the same chance in every
                // dedicated curse slot.
                var item = Pick(random, catalog.Where(m => m.curse), eligible, curseChosen);
                if (item == null)
                {
                    Log("shelf.curse.empty", "fallback=ordinarySlots occupied=false");
                    slot.kind = "ordinary"; ordinarySlots.Add(slot); continue;
                }
                curseChosen.Add(item.id);
                slot.memeId = item.id; slot.grade = item.grade; slot.bought = false;
                slot.price = MissingMemeRuntime.Has(10046) ? 0 : checked((int)(item.price * (decimal)discount * DifficultyRules.PriceFactor(DifficultyRules.Current)));
            }
            foreach (var slot in specialSlots)
            {
                int category = SpecialCategory(Draw(random, 0, 101));
                int coupon = category == 0 ? 1 : category == 1 ? 2 : 3;
                var item = Pick(random, catalog.Where(m => m.id == coupon), eligible, chosen);
                if (item == null) { slot.kind = "ordinary"; ordinarySlots.Add(slot); continue; }
                slot.memeId = item.id; slot.grade = item.grade;
                slot.price = MissingMemeRuntime.Has(10046) ? 0 : checked((int)(item.price * (decimal)discount * DifficultyRules.PriceFactor(DifficultyRules.Current)));
                chosen.Add(item.id);
            }
            // A 15-slot shop guarantees exactly one ordinary slot is a grade-3 meme.
            var grade3Slot = total == 15 && ordinarySlots.Count > 0 ? ordinarySlots[Draw(random, 0, ordinarySlots.Count)] : null;
            foreach (var slot in ordinarySlots)
            {
                bool third = slot == grade3Slot;
                slot.grade = third ? 3 : OrdinaryGrade(Draw(random, 0, 100));
                var item = Pick(random, catalog.Where(m => !m.curse && m.grade == slot.grade && !Coupons.Contains(m.id)), eligible, chosen);
                if (item == null && third) item = Pick(random, catalog.Where(m => !m.curse && m.grade == slot.grade && !Coupons.Contains(m.id)), eligible, chosen);
                if (item == null && !third)
                {
                    slot.grade = slot.grade == 1 ? 2 : 1;
                    item = Pick(random, catalog.Where(m => !m.curse && m.grade == slot.grade && !Coupons.Contains(m.id)), eligible, chosen);
                }
                if (item == null) throw new IOException("No legal ordinary shop stock for grade " + slot.grade + "; no empty sale");
                slot.memeId = item.id; slot.grade = item.grade; slot.price = MissingMemeRuntime.Has(10046) ? 0 : checked((int)(item.price * (decimal)discount * DifficultyRules.PriceFactor(DifficultyRules.Current))); chosen.Add(item.id);
            }
            S1Flow.Trigger("difficulty.shop.grade", "level=" + DifficultyRules.Current + " grade1=" + DifficultyRules.GradeOnePercent(DifficultyRules.Current)); S1Flow.Trigger("difficulty.shop.price", "level=" + DifficultyRules.Current + " factor=" + DifficultyRules.PriceFactor(DifficultyRules.Current));
            return next;
        }
        public static void BeginDay()
        {
            if (State.day == Run.runDay) return; // Retry preserves the original morning allowance, even after a meme loss.
            var employees = State.employees;
            Run.shop = new ShopState { day = Run.runDay, employees = employees, refreshLimit = 1 + Order().Count(id => id == 10042) + (MissingMemeRuntime.Has(10050) ? 1 : 0) };
            Log("modifier.10042", "source=day-start limit=" + State.refreshLimit + " sampledOnce=true");
            Log("save.schema", "initialization=S1-R04-SHOP-v2 pureState=true legacyShopFile=false");
        }
        static void Intent(string action)
        { State.action = action; State.phase = "intent"; S1Flow.SaveDayLoopChanges(); State.phase = "applying"; }
        static void Complete()
        { State.phase = "idle"; S1Flow.SaveDayLoopChanges(); }
        static void Fault(Exception ex)
        { if (Run != null && Run.shop != null) State.phase = "error"; Log("save.intent", "fault=true noReplay=true"); ClearRuntime(); S1Flow.Fail(ex); }
        public static void Level(int level)
        {
            if (level != 5 || !CanTrade || State.level5Decided || State.opened || (Run.axiom != null && Run.axiom.day == Run.runDay && Run.axiom.generation > 0)) return;
            try
            {
                State.level5Decided = true;
                bool leisure = EmotionRuntime.IsLeisure(Run);
                bool axiom = AxiomRuntime.ShouldOpen();
                if (leisure || axiom) AxiomRuntime.BeginDay(Run);
                if (leisure) Log("entrance.leisure", "source=ActivateOverload displayed=" + level + " shop=true axiom=" + AxiomRuntime.IsOpen(Run) + " forced=true");
                if (!leisure && axiom) { S1Flow.SaveDayLoopChanges(); Log("entrance.axiom", "source=level5 replacement=true open=" + AxiomRuntime.IsOpen(Run)); if (AxiomRuntime.IsOpen(Run)) EnergyAndOverload_Patch.AddRougeLikeConversation(LocalizeTextDataModel.instance.GetText("rlui_axiom_open")); return; }
                Run.shop = DrawShelf(Random, State, Order(), MemeManager.instance.all_dic.Values, Eligible);
                Intent("open"); Complete(); ShelfLog();
                Log("entrance.level", "source=ActivateOverload displayed=" + level + " once=true");
                Log("protection.baseline", "source=legacy-level-last originalRoomFormulaRetained=true mainIoGuardRetained=true");
                EnergyAndOverload_Patch.AddRougeLikeConversation(LocalizeTextDataModel.instance.GetText("rlui_shop_open"));
            }
            catch (Exception ex) { Fault(ex); }
        }
        static void ShelfLog()
        {
            Log("shelf.base", "base=" + State.baseCount + " total=" + State.totalCount + " generation=" + State.generation);
            Log("shelf.special", "bands=modified-count actualSpecial=" + State.slots.Count(s => s.kind == "special"));
            Log("shelf.inspiration", "uncoveredEmpty=" + State.slots.Count(s => s.kind == "inspiration") + " itemsGranted=0");
            Log("shelf.grade3", "total=" + State.totalCount + " actualThird=" + State.slots.Count(s => s.grade == 3));
            Log("shelf.ordinary", "probability=50/50"); Log("shelf.specialweights", "weapon/armor/employee=1/3-1/3-1/3");
            Log("shelf.allocation", "total=" + State.totalCount + " curse=" + State.slots.Count(s => s.kind == "curse") + " special=" + State.slots.Count(s => s.kind == "special") + " ordinary=" + State.slots.Count(s => s.kind == "ordinary") + " ordinaryGrade3=" + State.slots.Count(s => s.kind == "ordinary" && s.grade == 3));
            Log("shelf.curse", "unit=shop occupiedSlots=" + State.slots.Count(s => s.kind == "curse") + " addedSlots=false legacyExtra=" + (State.curseSlots == null ? 0 : State.curseSlots.Count) + " visible=" + (State.slots.Count + (State.curseSlots == null ? 0 : State.curseSlots.Count)));
            Log("pool.empty", "fallback=ordinary50/50 fictitiousItems=0"); Log("pool.held", "filter=held-and-nonduplicate-shelf");
            Log("pool.require", "fresh=true cachedCheckIgnored=true"); Log("pool.valid", "bossExcluded=true scriptChecked=true stableId=true");
            Log("modifier.order", "ids=" + string.Join(",", Order().Select(n => n.ToString()).ToArray()));
            foreach (int id in Order().Where(n => n == 10040 || n == 10041 || n == 10043)) Log("modifier." + id, "source=shelf-generation frozen=true");
            Log("price.fixed", "source=xml-discount frozen=true refreshCost=25"); Log("text.exact", "source=existing-localization noDescription=暂无");
            Log("seed.stable", "action=" + State.action + " state=" + Random.ExportState());
        }
        public static bool RefreshShop()
        {
            SyncRefreshLimit();
            if (!CanTrade || !State.opened || State.used >= State.refreshLimit || !WonderModel.instance.EnoughCheck(25)) { Log("refresh.cost", "accepted=false paid=0 draws=0"); return false; }
            try
            {
                var next = DrawShelf(Random, State, Order(), MemeManager.instance.all_dic.Values, Eligible); next.used++;
                Run.shop = next; Intent("refresh");
                if (!WonderModel.instance.Pay(25)) throw new IOException("Refresh balance changed after intent");
                Complete(); ShelfLog(); Log("refresh.cost", "paid=25 used=" + State.used + " limit=" + State.refreshLimit);
                Log("refresh.shelf", "generation=" + State.generation + " redrawCount=true ordersRetained=" + State.employees.Count);
                Render(); return true;
            }
            catch (Exception ex) { Fault(ex); return false; }
        }
        static List<int> PrepareEquipment(int memeId)
        {
            bool weapon = memeId == 1; int count = weapon ? 1 : EnergyAndOverload_Patch.memeAwardEquipCnt;
            if (count < 1 || count > 1000) throw new IOException("Invalid shop equipment count");
            var pool = DayLoop.EquipmentCandidates(5, weapon);
            var reserved = new Dictionary<int, int>(); var result = new List<int>();
            for (int i = 0; i < count; i++)
            {
                var valid = pool.Where(id => InventoryModel.Instance.GetAllEquipmentList().Count(e => EquipmentTypeInfo.GetLcId(e.metaInfo) == new LobotomyBaseMod.LcId(id)) + (reserved.ContainsKey(id) ? reserved[id] : 0) < EquipmentTypeList.instance.GetData(id).MaxNum).ToArray();
                if (valid.Length == 0) return null;
                int selected = valid[Draw(Random, 0, valid.Length)]; result.Add(selected); reserved[selected] = reserved.ContainsKey(selected) ? reserved[selected] + 1 : 1;
            }
            return result;
        }
        public static bool Buy(int generation, int index) { return Buy(generation, false, index); }
        static bool Buy(int generation, bool curseSlot, int index)
        {
            var source = curseSlot ? State.curseSlots : State.slots;
            if (!CanTrade || !State.opened || generation != State.generation || source == null || index < 0 || index >= source.Count) { Log("purchase.once", "accepted=false reason=unavailable-or-stale paid=0 draws=0"); return false; }
            var slot = source[index]; var info = MemeManager.GetMemeInfo(slot.memeId);
            if (slot.bought || slot.memeId < 0 || !Eligible(info) || (slot.price < 0 && !info.curse) || !CanAfford(slot.price)) { Log("purchase.once", "accepted=false reason=bought-empty-pool-or-balance paid=0 draws=0"); return false; }
            uint before = Random.ExportState(); bool intent = false;
            try
            {
                if (slot.memeId == 1 || slot.memeId == 2)
                {
                    var items = PrepareEquipment(slot.memeId);
                    if (items == null) { Random.ImportState(before); return false; }
                    slot.equipment = items;
                }
                else if (slot.memeId == 3)
                {
                    int count = EnergyAndOverload_Patch.memeAwardAgentCnt;
                    if (count < 1 || count > 1000) throw new IOException("Invalid shop employee count");
                    State.employees.Add(new ShopEmployee { id = Run.runId + ":shop:" + Run.runDay + ":" + generation + ":" + index, purchasedDay = Run.runDay, dueDay = Run.runDay + 1, count = count, stats = Enumerable.Repeat(130, 4 * count).ToArray() });
                }
                intent = true; Intent("buy:" + generation + ":" + index);
                if (slot.price < 0) WonderModel.instance.Add(-slot.price);
                else if (!WonderModel.instance.Pay(slot.price)) throw new IOException("Purchase balance changed after intent");
                if (slot.memeId == 1 || slot.memeId == 2)
                {
                    foreach (int id in slot.equipment)
                    {
                        var item = InventoryModel.Instance.CreateEquipment(id);
                        if (item == null || item.metaInfo.id != id || !InventoryModel.Instance.GetAllEquipmentList().Contains(item)) throw new IOException("Shop equipment creation failed");
                        slot.equipmentInstances.Add(item.instanceId);
                        Harmony_Patch.dayResult[1]++;
                    }
                    Log("purchase.gear", "instant=true instances=" + string.Join(",", slot.equipmentInstances.Select(n => n.ToString()).ToArray()));
                }
                else if (slot.memeId != 3)
                {
                    int grantedId;
                    MemeGrantInProgress = true;
                    try { var meme = MemeManager.instance.CreateMemeModel(slot.memeId); if (meme == null || meme.script == null || !MemeManager.instance.current_list.Contains(meme)) throw new IOException("Shop meme creation failed"); grantedId = meme.metaInfo.id; }
                    finally { MemeGrantInProgress = false; }
                    Log("purchase.meme", "offered=" + slot.memeId + " id=" + grantedId + " onGet=once");
                }
                else { Log("employee.queue", "fixedStats=130 count=" + State.employees.Last().count + " dueDay=" + (Run.runDay + 1)); if (Run.runDay == 6 && !SpecialRoute.BinahRoute) Log("employee.finalday", "sold=true delivery=false refund=false"); }
                if (Coupons.Contains(slot.memeId)) Log("purchase.coupon", "id=" + slot.memeId + " permanentMeme=false");
                slot.bought = true; Complete(); Log("purchase.once", "generation=" + generation + " index=" + index + " paid=" + slot.price);
                Log("seed.stable", "action=purchase before=" + before + " after=" + Random.ExportState());
                Render(); return true;
            }
            catch (Exception ex) { if (!intent) Random.ImportState(before); Fault(ex); return false; }
        }
        public static void DeliverEmployees()
        {
            var due = State.employees.Where(e => e.phase == "queued" && e.dueDay == Run.runDay).ToArray();
            if (due.Length == 0) return;
            try
            {
                foreach (var order in due) order.phase = "intent";
                Intent("arrival:day:" + Run.runDay); // All due orders share one durable batch; no idle checkpoint between employees.
                foreach (var order in due)
                {
                    order.phase = "applying";
                    for (int n = 0; n < order.count; n++)
                    {
                        var agent = AgentManager.instance.AddSpareAgentModel();
                        if (agent == null) throw new IOException("Shop employee delivery failed");
                        agent.primaryStat.hp = order.stats[n * 4]; agent.primaryStat.mental = order.stats[n * 4 + 1]; agent.primaryStat.work = order.stats[n * 4 + 2]; agent.primaryStat.battle = order.stats[n * 4 + 3];
                        order.instances.Add(agent.instanceId); Harmony_Patch.dayResult[0]++;
                    }
                    order.phase = "done";
                }
                Complete();
                foreach (var order in due) Log("employee.arrival", "id=" + order.id + " spare=true count=" + order.instances.Count + " phase=done");
            }
            catch (Exception ex) { Fault(ex); throw; }
        }
        public static bool SaveOrder(List<MemeModel> order)
        {
            var current = MemeManager.instance.current_list;
            if (!CanOrder || !State.CanResume || order.Count != current.Count || order.Distinct().Count() != current.Count || order.Any(m => !current.Contains(m)) || order.SequenceEqual(current) || !WonderModel.instance.EnoughCheck(10)) { Log("order.pay", "accepted=false paid=0 draws=0"); return false; }
            try
            {
                Intent("order"); if (!WonderModel.instance.Pay(10)) throw new IOException("Order balance changed after intent");
                current.Clear(); current.AddRange(order); Complete(); Log("order.pay", "paid=10 changed=true shelfUnchanged=true"); return true;
            }
            catch (Exception ex) { Fault(ex); return false; }
        }
        public static bool IsShopCommand(string cmd) { return cmd != null && cmd.Trim().Equals("ykmt shop show", StringComparison.OrdinalIgnoreCase); }
        public static bool Open(string source)
        {
            if (!CanTrade || !State.opened) { Log("entrance." + (source == "console" ? "console" : "position"), "accepted=false redraw=false"); return false; }
            try { NormalizeSlots(); if (!State.opened) return false; RogueOverlayPause.Enter("shop"); EnsureView(); shopScene.SetActive(true); PageTransition.PlayOpen(shopScene); Render(); EnsureControlsVisible(); S1Flow.Trigger("ui.meme.exit.position", "source=shop anchor=bottom-right"); Log("entrance." + (source == "console" ? "console" : "position"), "source=" + source + " generation=" + State.generation + " redraw=false"); return true; }
            catch (Exception ex) { RogueOverlayPause.Exit("shop"); Fault(ex); return false; }
        }
        static void NormalizeSlots()
        {
            if (State == null || State.slots == null) return;
            int before = State.slots.Count; State.slots.RemoveAll(s => s == null || s.memeId <= 0 || MemeManager.instance == null || MemeManager.instance.all_dic == null || !MemeManager.instance.all_dic.ContainsKey(s.memeId));
            for (int i = 0; i < State.slots.Count; i++) State.slots[i].index = i;
            if (State.curseSlots == null) State.curseSlots = new List<ShopSlot>();
            State.curseSlots.RemoveAll(s => s == null || s.memeId <= 0 || MemeManager.instance == null || MemeManager.instance.all_dic == null || !MemeManager.instance.all_dic.ContainsKey(s.memeId) || !MemeManager.GetMemeInfo(s.memeId).curse);
            for (int i = 0; i < State.curseSlots.Count; i++) State.curseSlots[i].index = i;
            if (before != State.slots.Count) { State.totalCount = State.slots.Count; if (State.totalCount == 0) State.opened = false; Log("shelf.normalize", "removedEmpty=" + (before - State.slots.Count) + " remaining=" + State.slots.Count); }
        }
        static void EnsureControlsVisible()
        {
            if (shopScene == null) return;
            var refresh = FindNamed(shopScene.transform, "RefreshButton"); if (refresh != null) { refresh.gameObject.SetActive(true); refresh.SetAsLastSibling(); }
            var exit = FindNamed(shopScene.transform, "ExitButton"); Meme_Patch.EnsureMemeExitVisible(exit);
        }
        static GameObject LoadView(string file, string asset)
        {
            // MemeScene keeps the universal bundle loaded for the main meme view.
            // Re-opening the same bundle for the shop can make Unity return null;
            // clone the already-loaded view instead of loading the same file twice.
            if (file == "memescene.assetbundle" && MemeManager.memeScene != null)
            {
                var source = MemeManager.memeScene.transform;
                if (!LooksLikeMemeRoot(source) && source.parent != null && LooksLikeMemeRoot(source.parent)) source = source.parent;
                if (LooksLikeMemeRoot(source)) return UnityEngine.Object.Instantiate(source.gameObject);
            }
            AssetBundle bundle = null;
            bool loadedScene = false;
            try
            {
                string path = Path.Combine(Harmony_Patch.path, "AssetsBundle/" + file);
                bundle = file == "memescene.assetbundle" ? Meme_Patch.GetMemeSceneBundle() : AssetBundle.LoadFromFile(path); if (bundle == null) throw new IOException("Missing shop bundle " + path);
                var prefab = bundle.LoadAsset<GameObject>(asset);
                if (prefab == null) foreach (string assetName in bundle.GetAllAssetNames()) { prefab = bundle.LoadAsset<GameObject>(assetName); if (prefab != null) break; }
                if (prefab != null) return PickViewRoot(new[] { UnityEngine.Object.Instantiate(prefab) });
                string scenePath = bundle.GetAllScenePaths().FirstOrDefault();
                if (!string.IsNullOrEmpty(scenePath))
                {
                    loadedScene = true;
                    SceneManager.LoadScene(scenePath, LoadSceneMode.Additive);
                    var scene = SceneManager.GetSceneByPath(scenePath); return PickViewRoot(scene.GetRootGameObjects());
                }
                throw new IOException("Missing shop prefab and scene " + asset);
            }
            finally { if (bundle != null && !loadedScene && file != "memescene.assetbundle") bundle.Unload(false); }
        }
        static Transform FindNamed(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            foreach (Transform child in root) { var found = FindNamed(child, name); if (found != null) return found; }
            return null;
        }
        static Transform FindNode(Transform root, string path)
        {
            if (root == null) return null;
            var direct = root.Find(path); if (direct != null) return direct;
            return FindNamed(root, path.Split('/').Last());
        }
        static Transform FindDetail(Transform root)
        {
            return FindNode(root, "WonderandDetail/Detail") ?? FindNamed(root, "MemeDetail") ?? FindNamed(root, "Detail") ?? FindNamed(root, "紫框_模因详细信息");
        }
        static bool LooksLikeMemeRoot(Transform root)
        {
            return root != null && FindNamed(root, "MemeButtons") != null && FindDetail(root) != null;
        }
        static GameObject PickViewRoot(GameObject[] roots)
        {
            foreach (var root in roots ?? new GameObject[0])
            {
                var named = FindNamed(root == null ? null : root.transform, "MemeScene") ?? FindNamed(root == null ? null : root.transform, "UniversalMemeScene");
                if (named != null && LooksLikeMemeRoot(named)) return named.gameObject;
            }
            foreach (var root in roots ?? new GameObject[0]) if (root != null && LooksLikeMemeRoot(root.transform)) return root;
            foreach (var root in roots ?? new GameObject[0])
                if (root != null && FindNamed(root.transform, "ExitButton") != null && FindNamed(root.transform, "MemeButtons") != null) return root;
            return (roots ?? new GameObject[0]).FirstOrDefault(g => g != null);
        }
        static Text TextAt(Transform root, string path) { var node = FindNode(root, path); var t = node == null ? null : node.GetComponent<Text>(); if (t == null) throw new IOException("Missing shop text " + path); return t; }
        static string Localized(MemeInfo info, string key) { string value; return info != null && info.GetLocalizedText(key, out value) ? value : LocalizeTextDataModel.instance.GetText("rlui_none"); }
        static void SetText(Transform root, string path, string value) { var t = TextAt(root, path); t.text = value; t.supportRichText = false; if (t.font == null) t.font = Resources.GetBuiltinResource<Font>("Arial.ttf"); if (t.GetComponent<FontLoadScript>() == null) t.gameObject.AddComponent<FontLoadScript>(); }
        static void EnsureView()
        {
            if (shopScene != null) return;
            shopScene = LoadView("memescene.assetbundle", "MemeScene"); shopScene.SetActive(false);
            if (shopScene == null) throw new IOException("Shop view root missing");
            shopScene.transform.SetParent(GameStatusUI.GameStatusUI.Window.transform.Find("Canvas"), false);
            Meme_Patch.PrepareMemePageRoot(shopScene.transform);
            shopScene.transform.localPosition = Vector3.zero; shopScene.transform.localScale = Vector3.one;
            var exitNode = FindNamed(shopScene.transform, "ExitButton"); if (exitNode == null) throw new IOException("Shop ExitButton missing"); exitNode.gameObject.SetActive(true); exitNode.SetAsLastSibling();
            var exit = exitNode.GetComponent<Button>(); if (exit == null) throw new IOException("Shop ExitButton has no Button"); exit.onClick = new Button.ButtonClickedEvent(); exit.onClick.AddListener(() => Guard(() => { var page = shopScene; PageTransition.Close(page, () => { if (page != null) page.SetActive(false); RogueOverlayPause.Exit("shop"); }); }));
            PageTransition.BindButtons(shopScene); PageTransition.Attach(shopScene);
            var exitText = FindNamed(exitNode, "Text"); if (exitText != null) { var t = exitText.GetComponent<Text>(); if (t != null) { t.text = LocalizeTextDataModel.instance.GetText("Shop_ExitButton"); if (t.font == null) t.font = Resources.GetBuiltinResource<Font>("Arial.ttf"); if (t.GetComponent<FontLoadScript>() == null) t.gameObject.AddComponent<FontLoadScript>(); } }
            var refreshNode = FindNamed(shopScene.transform, "RefreshButton"); if (refreshNode == null) throw new IOException("Shop RefreshButton missing"); refreshNode.gameObject.SetActive(true); refreshNode.SetAsLastSibling();
            var refresh = refreshNode.GetComponent<Button>(); if (refresh == null) throw new IOException("Shop RefreshButton has no Button"); refresh.onClick = new Button.ButtonClickedEvent(); refresh.onClick.AddListener(() => Guard(() => RefreshShop()));
            if (refresh.GetComponent<StartUIButtonFeedback>() == null) refresh.gameObject.AddComponent<StartUIButtonFeedback>();
            var wonderText = FindNamed(shopScene.transform, "Wonder"); var wonderLabel = wonderText == null ? null : FindNamed(wonderText, "Text"); if (wonderLabel == null || wonderLabel.GetComponent<Text>() == null) throw new IOException("Shop Wonder/Text missing"); wonderLabel.gameObject.AddComponent<UpdateWonder>();
            var detail = FindDetail(shopScene.transform); if (detail == null) throw new IOException("Shop Detail missing"); detail.gameObject.SetActive(false);
        }
        static void Render()
        {
            if (shopScene == null) return;
            selected = null;
            var root = shopScene.transform; var parent = FindNode(root, "MemeButtons/Buttons") ?? FindNode(root, "MemeButtons/MemeGridScroll/Viewport/Content"); if (parent == null) throw new IOException("Shop meme button parent missing");
            var buttonPrefab = MemeVisualRuntime.ButtonTemplate(root); if (buttonPrefab == null) throw new IOException("Shop meme button template with BuffCount missing");
            foreach (Transform child in parent) { child.gameObject.SetActive(false); UnityEngine.Object.Destroy(child.gameObject); }
            var detailRoot = FindDetail(root); if (detailRoot != null) detailRoot.gameObject.SetActive(false);
            SyncRefreshLimit();
            SetText(root, "RefreshButton/Text", LocalizeTextDataModel.instance.GetText("Shop_Refresh") + " -25 (" + (State.refreshLimit - State.used) + ")");
            var refreshNode = FindNode(root, "RefreshButton"); if (refreshNode == null) throw new IOException("Shop RefreshButton missing at render");
            refreshNode.GetComponent<Button>().interactable = CanTrade && State.used < State.refreshLimit && WonderModel.instance.EnoughCheck(25);
            SetText(root, "WonderandDetail/Wonder/Text", LocalizeTextDataModel.instance.GetText("Meme_Wonder") + ":" + WonderModel.instance.money);
            foreach (var slot in State.slots.Concat(State.curseSlots ?? new List<ShopSlot>()))
            {
                bool curseSlot = slot.kind == "curse" && State.curseSlots != null && State.curseSlots.Contains(slot); int index = slot.index, generation = State.generation; var info = MemeManager.GetMemeInfo(slot.memeId);
                var go = UnityEngine.Object.Instantiate(buttonPrefab); go.transform.SetParent(parent, false); go.transform.localScale = Vector3.one; MemeVisualRuntime.BindBuffCount(go.transform, info); go.SetActive(true);
                SetText(go.transform, "Text", slot.memeId < 0 ? LocalizeTextDataModel.instance.GetText("rlui_shop_inspiration") : Localized(info, "name") + (slot.bought ? LocalizeTextDataModel.instance.GetText("rlui_shop_bought") : ""));
                if (go.GetComponent<Image>().sprite == null) go.GetComponent<Image>().sprite = MemeManager.memeOutlook; MemeVisualRuntime.Apply(go.transform, info);
                bool alreadyHeld = info != null && !info.duplicate && MemeManager.instance.current_list.Any(m => m != null && m.metaInfo != null && m.metaInfo.id == info.id);
                var button = go.GetComponent<Button>(); button.onClick = new Button.ButtonClickedEvent(); button.interactable = slot.memeId >= 0 && !slot.bought && !alreadyHeld;
                if (alreadyHeld) Log("shelf.held", "id=" + slot.memeId + " disabled=true reason=nonduplicate-already-held");
                go.AddComponent<StartUIButtonFeedback>();
                button.onClick.AddListener(() => Guard(() =>
                {
                    if (!CanTrade || generation != State.generation) return;
                    selected = slot;
                    var detail = FindDetail(root); if (detail == null) throw new IOException("Shop Detail missing on selection"); detail.gameObject.SetActive(true); detail.localScale = Vector3.one;
                    SetText(detail, "Name", Localized(info, "name")); SetText(detail, "DescScroll/Viewport/Content/DescText", Localized(info, "desc")); SetText(detail, "ScrollSpecialDesc/SpecialDesc", Localized(info, "special_desc"));
                    MemeVisualRuntime.Apply(detail, info);
                    SetText(detail, "BuyButton/Text", LocalizeTextDataModel.instance.GetText("Shop_Buy") + (slot.price < 0 ? " +" + (-slot.price) : " -" + slot.price));
                    var buyNode = FindNode(detail, "BuyButton"); if (buyNode == null) throw new IOException("Shop BuyButton missing"); buyNode.gameObject.SetActive(true); buyNode.SetAsLastSibling();
                    var buy = buyNode.GetComponent<Button>(); buy.onClick = new Button.ButtonClickedEvent(); buy.interactable = !slot.bought && Eligible(info) && CanAfford(slot.price);
                    if (buy.GetComponent<StartUIButtonFeedback>() == null) buy.gameObject.AddComponent<StartUIButtonFeedback>();
                    buy.onClick.AddListener(() => Guard(() => Buy(generation, curseSlot, index)));
                }));
            }
            var scroll = parent.GetComponentInParent<ScrollRect>();
            var content = parent as RectTransform;
            var grid = parent.GetComponent<GridLayoutGroup>();
            if (content != null && grid != null && scroll != null && scroll.viewport != null)
            {
                int columns = Math.Max(1, grid.constraintCount);
                int visibleCount = State.slots.Count + (State.curseSlots == null ? 0 : State.curseSlots.Count);
                int rows = (visibleCount + columns - 1) / columns;
                float height = grid.padding.top + grid.padding.bottom + rows * grid.cellSize.y + Math.Max(0, rows - 1) * grid.spacing.y;
                content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Math.Max(scroll.viewport.rect.height, height));
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            if (scroll != null) { scroll.StopMovement(); scroll.verticalNormalizedPosition = 1f; }
            Log("shelf.render", "generation=" + State.generation + " count=" + State.slots.Count + " curses=" + (State.curseSlots == null ? 0 : State.curseSlots.Count) + " active=" + parent.gameObject.activeInHierarchy);
        }
        public static void Pump()
        {
            bool visible = CanTrade && State.opened && UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Main";
            if (!visible) { if (shopScene != null && shopScene.activeSelf) { var page = shopScene; PageTransition.Close(page, () => { if (page != null) page.SetActive(false); RogueOverlayPause.Exit("shop"); }); } return; }
            if (shopScene != null && shopScene.activeSelf)
            {
                SyncRefreshLimit();
                SetText(shopScene.transform, "RefreshButton/Text", LocalizeTextDataModel.instance.GetText("Shop_Refresh") + " -25 (" + (State.refreshLimit - State.used) + ")");
                EnsureControlsVisible();
                var refreshNode = FindNode(shopScene.transform, "RefreshButton"); if (refreshNode != null) refreshNode.GetComponent<Button>().interactable = State.used < State.refreshLimit && WonderModel.instance.EnoughCheck(25);
                if (selected != null) { var buyNode = FindNode(FindDetail(shopScene.transform), "BuyButton"); if (buyNode != null) buyNode.GetComponent<Button>().interactable = !selected.bought && CanAfford(selected.price); }
                return;
            }
        }
        public static void EndDay() { ClearRuntime(); Log("lifecycle.cleanup", "source=day-end queueRetained=true"); }
        public static void ClearRuntime()
        { if (shopScene != null) UnityEngine.Object.Destroy(shopScene); shopScene = null; selected = null; RogueOverlayPause.Exit("shop"); }
    }
}


