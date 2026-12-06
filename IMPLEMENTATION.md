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
