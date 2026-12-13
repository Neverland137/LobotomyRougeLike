# 2026-12-11 1.1.0：BUG61/62、标题版本号与文案

> 当前总状态见 [`STATUS.md`](STATUS.md)；本轮详情见 [`20261211_1.1.0修复与文案.md`](20261211_1.1.0修复与文案.md)。

PACKAGE_ID: BUG61-62-VERSION-1.1.0-20261211

- BUG61：`S1Preset.SafeMissionSave()` 捕获 `MissionManager.GetSaveData()` 异常并回退为同结构空任务存档；`Capture()` 已改接。静态检查 PASS。
- BUG62：`S1Preset.HasUsableEquipmentResources()` 对武器 `GetWeaponSprite_Mod` 和护甲 `GetArmorData_Mod` 预检；缺失资源从候选池移除并写日志/TRIGGER。静态检查 PASS；真实缺失资源组合 NOT_COVERED。
- BUG63：按用户决定不修，未改动。
- 标题追加文本改为 `RougeLike v1.1.0`；`version.txt` 为 `1.1.0`。实机标题日志 `label=RougeLike v1.1.0 ... fontSize=25 bestFit=False`，加载日志 `Version 1.1.0`。
- 悠游描述删除“当天不生成考验”，更新页提示改为“如果在线更新始终失败，/ 请前往Nexus或交流群150247945下载更新……”，五语同步。专项文案检查 PASS；视觉排版 NOT_COVERED。
- 构建、安装、构建/安装哈希一致：PASS。`NewGameMode.dll 0D181C3B…`、`BaseMeme.dll 2391860A…`；安装版本 `1.1.0`；备份 `ykmt_LobotomyRougeLike__backup_20261211_231119`。
- `tools/test_lobotomyrougelike_bug6162_20261211.py`、`test_lobotomyrougelike_text_fixes_20261211.py`、`test_lobotomyrougelike_title_version.py`、本地化 parity、控制台授予、难度 20261210：PASS。
- 标题页冒烟启动前快照 `snapshots/save_20261211_231204`；启动后六个存档文件 SHA256 与快照一致。
- `release_gate`（`20261211_231042_602`）：Overall FAIL；构建/扫描/precheck/冲突/BaseModList/安装/安装校验 PASS；FAIL 项为历史 acceptance contract、未收集运行时日志的 `12b_trigger_paths`、缺少视觉证据的 `13_visual_real_path`。
- NOT_COVERED：BUG61/62 玩家原始环境、BUG62 缺失资源真实触发、BUG63 运行时、标题/更新页/悠游新文案视觉、真实管理日/战斗/跨日存档/Steam 双端。

---

# 2026-12-11 New：Hokma 白夜快照修复

PACKAGE_ID: NEW-REPORT-20261211-HOKMA-WHITE

- 玩家 1.0.9 报告：day 5 部署页点开始时 `IOException: Route WhiteNight/world snapshot mismatch`，栈 `ResolveWhite -> SelectBoss -> StartAttempt`。
- 修复：`SelectBoss` 先 `RecoverDeploymentWhite()`；新增唯一世界白夜实例/房间采纳；`ResolveWhite` 增加 `white.mismatch` 诊断。
- 构建/安装/接线检查：PASS。
- `release_gate`（`20261211_213653_471`）：Overall FAIL；构建/扫描/precheck/冲突/BaseModList/安装/安装校验 PASS；失败项为历史 acceptance contract、未收集运行时日志、缺少视觉证据。
- NOT_COVERED：玩家原始存档/1.0.9 运行时、FreezeWhiteNight/TrainTimetable 干扰、`white.mismatch` 实际触发。

---

# 2026-12-11 全需求核对与补漏

> 当前总状态见 [`STATUS.md`](STATUS.md)；本轮详情见 [`20261211_全需求核对与补漏.md`](20261211_全需求核对与补漏.md)。

PACKAGE_ID: REQUIREMENTS-AUDIT-20261211

- `ykmt check seed`、五语 key、Angela 播报、剪贴板：函数级 PASS。
- 难度12提取 1.3：PASS。
- 本地化 690 键、模因注册、BuffCount、控制台、day34、难度、熔炉概率、special repair、huashu/12.12 静态：PASS。
- `release_gate`（`20261211_213653_471`）：Overall FAIL；构建/扫描/precheck/冲突/BaseModList/安装/安装校验 PASS；FAIL 项为历史 acceptance contract、未收集运行时日志、缺少视觉证据。
- 启动崩溃修复：移除 `CreatureGenerateInfo.GetAll` 的 `ref long[]` 后置补丁后，实机冷启动到标题 PASS；原 Mono 断言 `System.String doesn't implement IEnumerable<Int64>` 不再出现。测试装备 ID 黑名单静态 PASS；真实开局随机装备/三选一仍 NOT_COVERED。
- 首页版本号：恢复追加第三行；捕获 Best Fit 实际字号后禁用 Best Fit，原字体不再缩小，版本行允许换行。运行时先等待布局，再写 `title.version ... fontSize=25 bestFit=False`。
- 未决：1001“优先级减半”语义；0级模因定义数为0；所有新 UI/控制台/战斗/存档未实机验证。

---

# 2026-12-11 12.12 玩家报告修复

> 当前总状态见 [`STATUS.md`](STATUS.md)；本轮详情见 [`20261211_1212玩家报告修复.md`](20261211_1212玩家报告修复.md)。

PACKAGE_ID: PLAYER-REPORTS-20261211

- 构建、安装、构建/安装哈希一致：PASS。
- 本地化、模因注册、BuffCount、控制台指令、day34 视图、难度、熔炉概率：PASS。
- 临时函数级 `test_special_repair.py`：PASS；临时静态 `test_1212_fixes.py`：PASS。
- `release_gate`（`20261211_213653_471`）：Overall FAIL；构建/扫描/precheck/冲突/BaseModList/安装/安装校验 PASS；FAIL 项为历史 acceptance contract、未收集运行时日志的 `12b_trigger_paths`、缺少视觉证据的 `13_visual_real_path`。
- NOT_COVERED：BUG49 原始存档、BUG50/51 真实模组预设、BUG55 真实 1175 环境、BUG57 真实员工创建、BUG59/60 真实路线、冲突1/2 实机装备过滤与兼容面板。

---

# 2026-12-10 云中行走与控制台

> 当前总状态见 [`STATUS.md`](STATUS.md)；本轮详情见 [`20261210_云中行走与控制台.md`](20261210_云中行走与控制台.md)。

PACKAGE_ID: DAMOCLES-HUASHU-20261210

- 构建、安装、构建/安装哈希一致：PASS。
- `test_lobotomyrougelike_console_grants.py`：PASS（huashu dugou/meibi、锁定标记、未知命令）；Harmony detour WARN（Mono 运行时限制）。
- 临时静态 `test_huashu_20261210.py`：PASS；五语 1050 文本两处 0.001%、熔炉过滤、快照键、DLL 反射 PASS。
- `release_gate`（`20261210_235254_666`）：Overall FAIL；构建/扫描/precheck/冲突/BaseModList/安装/安装校验 PASS；FAIL 项为历史 acceptance contract、未收集运行时日志的 `12b_trigger_paths`、缺少视觉证据的 `13_visual_real_path`。
- NOT_COVERED：真实控制台/熔炉 UI、跨日/继续探索快照、0.001% 随机长跑、可见 0 级模因（定义数 0）。

---

# 2026-12-10 更新页、版本号、情绪与难度

> 当前总状态见 [`STATUS.md`](STATUS.md)；本轮详情见 [`20261210_更新页版本号情绪难度.md`](20261210_更新页版本号情绪难度.md)。

PACKAGE_ID: UPDATE-VERSION-EMOTION-DIFFICULTY-20261210

- 构建、安装、构建/安装哈希一致：PASS。
- `check_installed_mod`、`check_basemod_list -RequireEnabled`、`scan_mod_layout`、`scan_lobotomyrougelike`、`precheck_lobotomy_mod`：PASS。
- 五语本地化 parity（689 键）、模因注册、BuffCount、熔炉概率：PASS。
- `tools/test_lobotomyrougelike_difficulty_20261210.py`：难度 -5..15 表、提取/价格/概率/项数/槽位/熔炉/移速：PASS。
- 临时静态：Nexus URL、复制调用、标题版本号、Leisure/15 级额外生成、Netzach 8% 再生、20 项难度文本：PASS。
- `release_gate`（`20261210_232946_379`）：Overall FAIL；构建/扫描/precheck/冲突/BaseModList/安装/安装校验 PASS；FAIL 项为历史 acceptance contract、未收集运行时日志的 `12b_trigger_paths`、缺少视觉证据的 `13_visual_real_path`。
- NOT_COVERED：更新页真实显示与剪贴板、标题版本号视觉、平和/悠游真实流程、Netzach IL、难度选择/战斗/商店/熔炉/额外考验、旧存档迁移。

---

# 2026-12-10 模因效果调整

> 当前总状态见 [`STATUS.md`](STATUS.md)；本轮详情见 [`20261210_模因效果调整.md`](20261210_模因效果调整.md)。

PACKAGE_ID: MEME-BALANCE-20261210

- 构建、安装、构建/安装哈希一致：PASS。
- `check_installed_mod`、`check_basemod_list -RequireEnabled`、`scan_mod_layout`、`scan_lobotomyrougelike`、`precheck_lobotomy_mod`：PASS。
- 五语本地化 parity、模因注册、BuffCount：PASS。
- 临时函数级：10014 致死/致疯转移与递归 guard；1001–1005、701/702/704/705 新数值与 200 盾：PASS。
- `release_gate`（`20261210_225242_073`）：Overall FAIL；构建/扫描/precheck/冲突/BaseModList/安装/安装校验 PASS；FAIL 项为历史 acceptance contract、未收集运行时日志的 `12b_trigger_paths`、缺少视觉证据的 `13_visual_real_path`。
- NOT_COVERED：真实管理日、战斗、UI、动画、跨日存档、视觉；完整 `release_gate` 仍 FAIL（历史契约/资源映射）。
- 未更新本轮 `RequirementTrace.json` / `SourceTextManifest.json` 条目；1001 旧工作簿原文仍是“减半”，与新要求“-0.3 / 优先级选择”冲突，待修契约时统一。

---

# 2026-12-05 死代码清理与结构整理

> 当前总状态见 [`STATUS.md`](STATUS.md)；本页只保留当前验收段，历史段见页尾归档链接。

DEADCODE-CLEANUP-20261205：代码级清理，目标是**不改变现役运行时效果**。删除旧 Technology/CodeUniversal/未编译 Furnace_Patch/未注册 Shop_Patch、Challenge_Patch、旧标题与旧全局存档、`Main.cs` 未注册 `[HPHelper]`、旧 UI 类、`S1Panel` 不可达开局控件、旧 `LoadData`/`InitShopMeme` 等；纯迁移预设工具到 `S1PresetPools.cs`，本地化 Text 组件到 `src/UI/`。源码清理后 63 个 `.cs`、21,166 行；大文件拆分后 90 个 `.cs`、21,661 行（净减少 2,357 行；拆分新增的 495 行是重复的文件头/命名空间/using）。拆分覆盖 `RogueSystems.cs`、`EnergyAndOverload.cs`、`Class1.cs`、`MissingMemeScripts.cs`，类型集合逐项一致。

离线出口：`build.ps1 -Clean`、`install.ps1 -Build -Force`、`check_installed_mod.ps1`、`check_basemod_list.ps1 -RequireEnabled`、4 项静态扫描均通过；安装备份 `LobotomyCorp_Data/BaseMods_Backups/ykmt_LobotomyRougeLike__backup_20261205_223621`；最终 `NewGameMode.dll` `F91C95F7...`、`BaseMeme.dll` `7C5D387D...`，构建/安装一致。8 项专项测试保持基线通过，`special_damage`、`preset_gear_20261128`、`difficulty` 保持基线失败。运行时冒烟被外部自动化点击“前往支部”，新建 run 并写档（`result.run success=False reason=application-quit`）；已从 BaseMod 备份 `2026_12_4_20_59_21` 恢复 `Run.dat`/`Run.dat.previous`/`Profile.dat`/`Profile.dat.previous`/`TechnicalPause.txt`，恢复后哈希与清理前基线完全一致。日志中管理日期间无 `TECHNICAL_ERROR`，但不作为干净的标题页冒烟或玩法验收。

NOT_COVERED：管理日真实玩法、情绪/商店/熔炉/路线/Boss、UI/动画/战斗、跨日存档、完整 `release_gate`。历史 release gate 仍非 PASS。后续运行时验证必须先做完整存档快照。

---

> 更早的历史条目已归档到仓库根目录 [`history.zip`](../../history.zip) 的 `roguelike-docs/history/status/ACCEPTANCE_archive.md`。
