# 2026-12-11 1.1.0：BUG61/62、标题版本号与文案

> 当前总状态见 [`STATUS.md`](STATUS.md)；本轮详情见 [`20261211_1.1.0修复与文案.md`](20261211_1.1.0修复与文案.md)。

状态：**WARN / 已构建并安装；静态、构建、安装、专项检查和标题冒烟通过；玩家原始环境与视觉 NOT_COVERED；完整 release_gate 仍 FAIL。**

- `S1Preset.SafeMissionSave()`：捕获 `MissionManager.GetSaveData()` 异常/null，回退为同结构空任务存档；`Capture()` 的 `missions` 改接该函数。
- `S1Preset.HasUsableEquipmentResources()`：开局预设池分配前预检护甲 `GetArmorData_Mod` 与武器 `GetWeaponSprite_Mod`；缺失资源从候选池移除并继续，写 `preset.equipment.resource_missing` / `TRIGGER preset.equipment_resource_filtered`。
- BUG63 按用户决定不修。
- 标题追加文本改为 `RougeLike v{version}`；`version.txt` 为 `1.1.0`；实机日志 `label=RougeLike v1.1.0 ... fontSize=25 bestFit=False`。
- 悠游描述删除“当天不生成考验”；更新页 Nexus 提示改为含交流群 `150247945` 的新文本，逗号后换行；cn/en/jp/kr/ru 同步。
- 构建/安装哈希：`NewGameMode.dll 0D181C3B…`、`BaseMeme.dll 2391860A…`；安装备份 `ykmt_LobotomyRougeLike__backup_20261211_231119`。

## 来源与验证

- 玩家报告：`C:\Users\行光\Desktop\12.12修复\BUG\61`、`62`、`63`，版本 1.0.9。
- `build.ps1 -Clean`、`install.ps1 -Build -Force`、`check_installed_mod.ps1`：PASS；安装 DLL 哈希与构建一致。
- `test_lobotomyrougelike_bug6162_20261211.py`、`test_lobotomyrougelike_text_fixes_20261211.py`、`test_lobotomyrougelike_title_version.py`、本地化 parity、控制台授予、难度 20261210：PASS。
- 标题冒烟：启动约 35 秒正常终止；日志 `Version 1.1.0`、`RougeLike v1.1.0`；六个存档文件与启动前快照 SHA256 一致。
- `release_gate`（`20261211_231042_602`）：Overall FAIL；构建/扫描/precheck/冲突/BaseModList/安装/安装校验 PASS；FAIL 为历史 acceptance contract、`12b_trigger_paths`、`13_visual_real_path`。
- NOT_COVERED：BUG61/62 玩家原环境、BUG62 缺失资源真实触发、BUG63 运行时、标题/更新页/悠游新文案视觉、真实管理日/战斗/跨日存档/Steam 双端。

---

# 2026-12-11 New：Hokma 白夜快照修复

状态：**WARN / 已构建并安装；静态与接线检查通过；玩家 1.0.9 原始存档/模组组合未复现；完整 release_gate 仍 FAIL。**

- `SpecialRoute.SelectBoss` 在 Hokma day 5 分支先 `RecoverDeploymentWhite()` 再 `ResolveWhite()`。
- `RecoverDeploymentWhite` 新增唯一世界白夜分支：`instanceId` 与房间同时漂移时采纳当前唯一 `100015/DeathAngel` 的实例与合法空房间。
- `ResolveWhite` 新增 `white.mismatch` 诊断，输出 `whitePhase/whiteId/whiteRoom/candidates/all`。
- 构建/安装哈希：`NewGameMode.dll 61B0F147…`、`BaseMeme.dll 2391860A…`。

## 来源与验证

- 玩家报告：`C:\Users\行光\Desktop\12.12修复\BUG\New`，版本 1.0.9。
- `build.ps1 -Clean`、`install.ps1 -Build -Force`、`test_1212_fixes.py`、`check_installed_mod.ps1`：PASS。
- `release_gate`（`20261211_213653_471`）：Overall FAIL；构建/扫描/precheck/冲突/BaseModList/安装/安装校验 PASS。
- NOT_COVERED：玩家原始存档、1.0.9 运行时、`FreezeWhiteNight`/`TrainTimetable` 等模组干扰、`white.mismatch` 实际触发。

---

# 2026-12-11 全需求核对与补漏

> 当前总状态见 [`STATUS.md`](STATUS.md)；本轮详情见 [`20261211_全需求核对与补漏.md`](20261211_全需求核对与补漏.md)。

状态：**WARN / 已补 `ykmt check seed`，修复难度12提取系数；构建/安装/静态测试通过；真实 UI/战斗/存档 NOT_COVERED；release_gate 仍 FAIL。**

- `ykmt check seed`：复制 `Run.seed`，Angela 播报，五语 key `rlui_console_seed_copied`（690 键）。
- 难度12提取 `125%→130%`，测试同步。
- 其余模因、更新页、版本号、平和/悠游、Netzach、难度 -5..15、云中行走、huashu 逐项核对通过（函数级/静态）。
- 1001 文案“优先级减半”与 -0.3 语义冲突，代码保持 -0.3 + 优先级选择，待用户确认。
- 测试装备黑名单：`3/4/5/11/22/101/200/1021/1022/100018/100036/100041/100046/100105/1200001/200000/300000/400000` 加入 `S1Preset.ForbiddenGear`，开局随机装备不再抽取。
- 首页版本号：恢复追加第三行；追加前捕获 `GameVersionChecker` 的 Best Fit 实际字号，随后禁用 Best Fit 并锁定该字号，原字体不再被缩小；版本行允许自然换行。
- 构建/安装哈希：`NewGameMode.dll 61B0F147…`、`BaseMeme.dll 2391860A…`。

---

# 2026-12-11 12.12 玩家报告修复

> 当前总状态见 [`STATUS.md`](STATUS.md)；本轮详情见 [`20261211_1212玩家报告修复.md`](20261211_1212玩家报告修复.md)。

状态：**WARN / 已构建并安装；静态、函数级和回归检查通过；报告对应真实存档/UI/战斗未覆盖；完整 release_gate 仍 FAIL。**

- 旧特殊路线状态：`SpecialRouteState.RepairForLoad`，继续前修复并写 `special.repair`。
- 预设生物池不足：头像/普通过滤逐级放宽，风险池无项时回退；观察校验不再中断开局。
- 保存 `File.Replace` 1175：删除旧备份、重试、复制回退。
- BUG57 dummy weapon：`SafeDummyWeapon` 安全构造 `DummyWeapon`。
- 普通路线未归属 WhiteNight：忽略并回补计数，不再技术暂停。
- BUG59 最终方案：每日三选一在 `CreatureSelectUI.GetCreatureList` 后置移除 `100014/100015`；白夜只由 Hokma 路线自动加入。原 `CreatureGenerateInfo.GetAll` 后置补丁已移除。
- 启动崩溃根因：`GetAll` 的 `ref long[] __result` 后置补丁在静态数据阶段收到 `string`，Mono 触发 `System.String doesn't implement IEnumerable<Int64>` 断言并崩溃；移除该补丁后冷启动到标题通过。
- Twilight 释放 NRE：`SafeAgentManagerRelease` 逐员工捕获；`GameManager.Release` 失败回退静态释放。
- lockEGO/Twilight 装备：`NewLock`/`Lock`/`OldLock`/`DarkBossBirdWeapon`/`ApoBossBirdWeapon` 预设与奖励过滤；兼容扫描新增条目。
- 构建/安装哈希一致：`NewGameMode.dll FE8F2006…`、`BaseMeme.dll 2391860A…`。

---

# 2026-12-10 云中行走与控制台

> 当前总状态见 [`STATUS.md`](STATUS.md)；本轮详情见 [`20261210_云中行走与控制台.md`](20261210_云中行走与控制台.md)。

状态：**WARN / 已构建并安装；静态、函数级和本地化检查通过；真实控制台、熔炉 UI、存档重载与 0.001% 随机路径 NOT_COVERED；完整 release_gate 仍 FAIL。**

- 云中行走两处概率 0.003% → 0.001%；0 级模因池当前为空时只写日志。
- `huashu dugou`：授予 10050 云中行走 + 504 轮盘赌，两者实例标记 `furnaceLocked`。
- `huashu meibi`：授予 505 All In，不锁定熔炉。
- 熔炉 `Inputs()` 排除 `furnaceLocked`；`S1Preset` 快照保存/恢复锁定实例。
- 构建/安装哈希一致：`NewGameMode.dll 5C4B3108…`、`BaseMeme.dll 2391860A…`。

---

# 2026-12-10 更新页、版本号、情绪与难度

> 当前总状态见 [`STATUS.md`](STATUS.md)；本轮详情见 [`20261210_更新页版本号情绪难度.md`](20261210_更新页版本号情绪难度.md)。

状态：**WARN / 已构建并安装；静态、本地化和函数级规则检查通过；真实 UI/战斗/存档 NOT_COVERED；完整 release_gate 仍 FAIL。**

- 更新页追加 Nexus 失败提示与 `https://www.nexusmods.com/lobotomycorporation/mods/1565`；Skip 按钮复制链接后延期。
- 标题页 `GameVersionChecker` 追加 `RougeLike v{version}`（1.1.0 起；旧记录中的 `LobotomyRougeLike v` 仅指当时版本）。
- 平和独立 PEbox 改为 150%；悠游融毁 4 生成惨白黄昏/紫色午夜并减半 HP，融毁 5 双开保留。
- Netzach：再生反应堆恢复 8% 最大 HP/SP；负面仅保留奇思 -10%，旧耗能/减速停用。
- 难度改为 -5..-1、1..15；新增 `difficultyLevel`/`VisibleDifficulty` 兼容旧存档；员工、伤害、生命/移速、商店、熔炉、异想天开、15 级额外考验均接入。
- 构建/安装哈希一致：`NewGameMode.dll A0735503…`、`BaseMeme.dll 2391860A…`。

---

# 2026-12-10 模因效果调整

> 当前总状态见 [`STATUS.md`](STATUS.md)；本轮详情见 [`20261210_模因效果调整.md`](20261210_模因效果调整.md)。

状态：**WARN / 已构建并安装；函数级、本地化和静态扫描通过；真实运行/视觉 NOT_COVERED；完整 release_gate 仍 FAIL。**

- 10008 人为财死：每50奇思 +2%伤害/-2%受伤，封顶20%；BuffCount 封顶10层。
- 10014 岂曰无衣：改为致死/致疯伤害由公司内最健康的其他员工代替承担；等级 3→2、价格 400→150；新增 `TryRedirectFatalDamage` 链路和递归 guard。
- 10020 降本增效：每诅咒 -3% 受伤，封顶30%。
- 10039 风险溢价：等级 1→2、价格 80→150，效果不变。
- 603 协同治理：文职 HP/SP 80、移速10、受伤 -30%。
- 1001–1005 强抗、701/702/704/705 限伤：按用户新数值调整；1003 使用 decimal 避免浮点向下取整偏差；705 护盾 200。
- 五语 `MemeData.xml` 已同步；新增玩家说明 `看我看我！.txt`。
- 构建/安装哈希一致：`NewGameMode.dll F31FE5FD…`、`BaseMeme.dll 2391860A…`。

---

# 2026-12-05 死代码清理与结构整理

> 当前总状态见 [`STATUS.md`](STATUS.md)；本页只保留当前实现摘要，历史段见页尾归档链接。

PACKAGE_ID: DEADCODE-CLEANUP-20261205

状态：**WARN / 代码级清理与纯搬移拆分完成；构建、安装、静态扫描通过。运行时冒烟被外部自动化点击“前往支部”并写档，已从 BaseMod 备份恢复，当前存档哈希与清理前一致。**

- 删除旧 Technology、CodeUniversal、未编译 Furnace_Patch、未注册 Shop_Patch/Challenge_Patch、旧 `ButtonInteraction_Data`、过期 csproj/sln。
- 删除 `Main.cs` 中旧标题、旧全局存档、未注册 `[HPHelper]`、旧结算/观察/价格/GameOver 补丁和旧 UI 类；`Main.cs` 约 1,621 → 110 行。
- 删除 `S1Panel` 不可达开局控件与情绪奖励按钮；删除旧 `ShopManager.InitShopMeme/InitShopScene/RefreshCnt`、旧 `MemeManager/MemeScriptBase/WonderModel.LoadData`、`EnergyAndOverload` 未注册桥接方法。
- 纯迁移 `SetRandomObserve/CreateObserveEntry/GetAllEquipmentidList/AddCreature/NoCheckPointButton` → `S1PresetPools.cs`；`LocalizeTextLoadScriptWithOutFontLoadScript` → `src/UI/`。
- 源码清理后净减少 2,852 行；随后纯搬移拆分 `RogueSystems/EnergyAndOverload/Class1/MissingMemeScripts`，当前 90 个 `.cs`、21,661 行，类型集合与拆分前一致；新增 `CODE_MAP.md`。
- 清理后构建/安装哈希一致；8 项专项测试保持基线通过，3 项保持基线失败。运行时冒烟被外部自动化点击“前往支部”，新建 run 并写档；已从 BaseMod 备份 `2026_12_4_20_59_21` 恢复原存档，当前五个存档哈希与清理前基线一致。
- NOT_COVERED：管理日真实玩法、UI/动画/战斗、存档跨日、完整 `release_gate`；详见[本轮记录](20261205_死代码清理与结构整理.md)。

---

# 2026-12-03 第二批需求与修复

状态：**WARN / 已构建安装（CCC8825C…），未启动游戏。**

- 熔炉燃烧改为「诅咒模因 + A 级装备」，删除 5 级员工输入；燃烧成功/炸炉消耗并破坏装备，大成功保留（`furnace.burn` 记录 equipment）。
- 熔炉模因 tooltip 在效果描述上方增加一行等级/流派（取模因 `desc`）。
- HOD：自杀时的 W 伤害改为 0（原先转 R 仍扣血），`hod.suicide` 保持。
- 部长立绘：切换前清理残留 `MinisterPortraitIncoming`，修复快速连点叠图。
- 惜时阈值 90 → 99（S1RunState 校验/完成判定、SpecialRoute 日志与 x/99 显示）。
- YESOD 只改文本（中文）：实际为 3 个异想体各解锁 1 条，文本已按实际改写，代码未动。
- 依旧保留：异想天开排除白夜、11001 新效果与一罪与百善移除、强抗 1001–1003 不可叠加、伤害数字 20 倍上限、此面向敌覆盖全部 UnitModel、任务 LOB 30/50、第一天出逃仅 W、熔炉排除剧情模因。

---

> 更早的历史条目已归档到仓库根目录 [`history.zip`](../../history.zip) 的 `roguelike-docs/history/status/IMPLEMENTATION_archive.md`。
