# LobotomyRougeLike 当前状态

AS_OF: 2026-12-11

## 总体结论

- **门禁：FAIL**。最近一次 `release_gate`（`20261211_231042_602`）失败：`00_acceptance_contract` 仍因历史契约/资源映射失败；`12b_trigger_paths` 因本次未收集运行时日志失败；`13_visual_real_path` 因缺少视觉/真实路径证据失败。`01_build`、`02_scan_layout`、`05_precheck`、`06_scan_conflicts`、`07_check_basemodlist_pre`、`08_install`、`09_check_installed` 均 PASS。
- **2026-12-11 1.1.0：BUG61/62、标题版本号与文案**：BUG61 新增 `SafeMissionSave()` 空任务存档回退；BUG62 在预设池对武器/护甲资源做 `GetWeaponSprite_Mod`/`GetArmorData_Mod` 预检并过滤缺失项；BUG63 按用户决定不修；标题追加文本改为 `RougeLike v1.1.0`，`version.txt` 提升到 `1.1.0`；悠游描述删除“当天不生成考验”，更新页提示改为“如果在线更新始终失败，/ 请前往Nexus或交流群150247945下载更新……”，五语同步。标题冒烟日志出现 `label=RougeLike v1.1.0` 与 `Version 1.1.0`。见 [本轮记录](20261211_1.1.0修复与文案.md)。
- **2026-12-11 全需求核对与补漏**：补齐 `ykmt check seed`，修复难度 12 提取系数 125%→130%；补 BUG59 每日三选一最终列表排除 100014/100015（改在 `CreatureSelectUI.GetCreatureList`，不再 patch `GetAll`），补 BUG55 Hokma 12 人前置检查与白夜降临 3 次上限；其余模因/更新页/版本号/情绪/Netzach/难度/云中行走/huashu 逐项核对。1001“优先级减半”仍存在文案语义冲突，待确认。见 [核对记录](20261211_全需求核对与补漏.md)。
- **2026-12-11 12.12 玩家报告修复**：修复 BUG 49/50/51/55/57/59/60 与 lockEGO、Twilight Remake 冲突；新增旧特殊路线修复、预设池回退、保存 1175 回退、dummy weapon 安全前缀、普通路线白夜忽略、逐员工安全释放、装备脚本黑名单和兼容扫描；启动崩溃已修复（`CreatureGenerateInfo.GetAll` 后置补丁类型不匹配触发 Mono `IEnumerable<Int64>` 断言，已移除），测试装备 ID 已加入 `ForbiddenGear`；首页版本号已恢复：追加第三行，捕获 Best Fit 实际字号后禁用 Best Fit，保留原字体大小并允许换行；运行时先写 `title.version.wait ... max=25 used=0`，布局完成后写 `title.version ... fontSize=25 bestFit=False`。见 [本轮记录](20261211_1212玩家报告修复.md)。
- **2026-12-11 New 报告（Hokma 白夜快照）**：玩家 1.0.9 在 day 5 部署页点击开始时 `ResolveWhite` 抛 `Route WhiteNight/world snapshot mismatch`；`SelectBoss` 现在先 `RecoverDeploymentWhite()` 再解析，并新增唯一世界白夜的实例/房间采纳与 `white.mismatch` 诊断。见 [本轮记录](20261211_New_HokmaWhiteNightSnapshot.md)。
- **2026-12-10 云中行走与控制台**：云中行走两处概率改为 0.001%；新增 `huashu dugou`（10050+504，熔炉锁定）和 `huashu meibi`（505）；真实控制台/熔炉 UI/存档重载未覆盖。见 [本轮记录](20261210_云中行走与控制台.md)。
- **2026-12-10 更新页/版本号/情绪/难度**：更新页 Nexus 提示与复制、标题页模组版本号、平和 150%、悠游融毁 4 半血考验、Netzach 8% 再生与 -10% 奇思、难度 -5～-1 与 1–15 新表已接入；真实 UI/战斗/存档仍为 `NOT_COVERED`。见 [本轮记录](20261210_更新页版本号情绪难度.md)。
- **2026-12-10 模因效果调整**：14 个既有模因的数值/等级/文本已更新；构建、安装、静态扫描和相关函数级检查通过；真实运行/视觉仍为 `NOT_COVERED`。见 [本轮记录](20261210_模因效果调整.md)。
- **2026-12-06 文档整理**：完整设计写入 [`DESIGN.md`](DESIGN.md)；2026-12 之前的历史文档归档到仓库根目录 [`history.zip`](../../history.zip)。
- **构建/安装：PASS**。双 DLL 成对构建，安装哈希与构建一致。
- **静态扫描：PASS**。`scan_mod_layout`、`scan_lobotomyrougelike`、`precheck_lobotomy_mod`、`scan_mod_conflicts` 均退出 0。
- **专项测试**：`special_damage`（测试替身签名过期）、`preset_gear_20261128`（旧断言）仍是历史失败；旧 `test_lobotomyrougelike_difficulty.py` 仍按 15 级旧契约，未迁移。本轮运行本地化（689 键）、模因注册、BuffCount、熔炉概率、`test_lobotomyrougelike_difficulty_20261210.py`、`test_lobotomyrougelike_console_grants.py`、`test_lobotomyrougelike_day34_view.py` 和临时 `test_special_repair`/`test_1212_fixes`，均通过；未完整重跑套件。
- **运行/视觉/NOT_COVERED**：管理日、UI、动画、战斗、跨日存档没有新的实机证据。
- 本轮标题页冒烟启动前已快照 `snapshots/save_20261211_231204`；启动约 35 秒后终止，六个存档文件 SHA256 与快照一致；当前没有 `LobotomyCorp` 进程。
- 外部自动点击来源仍未查清；之后启动游戏前仍必须先做完整存档快照。

## 当前构建

- `NewGameMode.dll`：`0D181C3B80F43FA7510626A5E2D9B48A09F08C07738E7ADEEDE50A0F147D6E90`
- `BaseMeme.dll`：`2391860AC474110C7EB1E8E30228EEAFBC0A28C686C8C41A407B63EF13EF02EE`
- 安装版本：`1.1.0`
- 最终安装备份：`LobotomyCorp_Data/BaseMods_Backups/ykmt_LobotomyRougeLike__backup_20261211_231119`
- `BaseModList_v2.xml` 目标 `ykmt_LobotomyRougeLike`：`Useit=true`（本次仅切换目标项；改动前备份 `logs/meme_balance_20261210/BaseModList_v2.before.xml`）

## 最新记录

- [2026-12-11 1.1.0：BUG61/62、标题版本号与文案](20261211_1.1.0修复与文案.md)
- [2026-12-11 New：Hokma 白夜快照修复](20261211_New_HokmaWhiteNightSnapshot.md)
- [2026-12-11 全需求核对与补漏](20261211_全需求核对与补漏.md)
- [2026-12-11 12.12 玩家报告修复](20261211_1212玩家报告修复.md)
- [2026-12-10 云中行走与控制台](20261210_云中行走与控制台.md)
- [2026-12-10 更新页、版本号、情绪与难度](20261210_更新页版本号情绪难度.md)
- [2026-12-10 模因效果调整](20261210_模因效果调整.md)
- [当前设计（按代码校正）](DESIGN.md)
- [2026-12-05 死代码清理与结构整理](20261205_死代码清理与结构整理.md)
- [2026-12-05 47 份玩家报告修复](20261205_47报告修复记录.md)
- [2026-12-05 文本本地化与附加伤害](20261205_文本本地化与附加伤害.md)
- [2026-12-05 文职模因与奖励过滤](20261205_文职模因与奖励过滤.md)
- [2026-12-04 兼容性检查面板](20261204_兼容性检查面板实施记录.md)
- [2026-12-03 第二批需求与修复](IMPLEMENTATION.md)（当前实现摘要）

## 当前未关闭

- 完整 `release_gate` / `check_acceptance_contract` 仍 FAIL。
- `special_damage`、`preset_gear_20261128` 仍是历史失败；旧 `test_lobotomyrougelike_difficulty.py` 未迁移到 -5..15 新契约。
- 真实管理日、UI、动画、战斗、跨日存档、最终美术/五语仍为 `NOT_COVERED`。
- 2026-12-10 的 14 个模因改动尚未经过真实游戏战斗、治疗/护盾、恐慌/死亡和跨日存档验证。
- 2026-12-10 的更新页提示/复制、标题版本号、平和 150%、悠游半血考验、Netzach 8% 再生和难度 -5..15 尚未经过真实 UI、战斗和存档验证。
- 2026-12-10 的 `huashu dugou`/`huashu meibi`、熔炉锁定、快照持久化和 0.001% 随机路径尚未经过真实控制台、熔炉 UI 和存档重载验证；0 级模因定义数仍为 0。
- 2026-12-11 的 BUG 49/50/51/55/57/59/60 和 lockEGO/Twilight Remake 冲突修复尚未在对应玩家环境、真实存档和实机 UI 复测；BUG49 兼容修复字段需 `special.repair` 日志确认。
- BUG61/62 未在玩家 1.0.9 原始环境复现；BUG62 的缺失武器/护甲资源过滤未在真实缺失资源组合中触发；BUG63 按用户决定未修，仍为已知问题。
- 标题 `RougeLike v1.1.0` 的最终视觉、更新页新提示的换行/交流群文本显示、悠游新描述排版未做视觉验收。
- 全需求核对后仍待确认：1001“优先级减半”与代码 -0.3 + 优先级选择冲突；0 级模因定义数为 0；所有新 UI/控制台/战斗/存档路径未实机验证。
- 当前 `20261205_47` 与 `20261205_文职` 记录中的部分代码路径是拆分前路径；新代码路径见 `CODE_MAP.md`。

## 历史

- 2026-12 之前的旧交接、旧设计、旧实现、状态历史段、重复副本与旧版本 Word/Excel：仓库根目录 [`history.zip`](../../history.zip)。
- 包内索引：`history.zip` 的 `README.md`；归档校验：`SHA256SUMS.txt`。
- 当前文档目录：`docs/README.md`。
