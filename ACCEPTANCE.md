# 2026-12-05 死代码清理与结构整理

> 当前总状态见 [`STATUS.md`](STATUS.md)；本页只保留当前验收段，历史段见页尾归档链接。

DEADCODE-CLEANUP-20261205：代码级清理，目标是**不改变现役运行时效果**。删除旧 Technology/CodeUniversal/未编译 Furnace_Patch/未注册 Shop_Patch、Challenge_Patch、旧标题与旧全局存档、`Main.cs` 未注册 `[HPHelper]`、旧 UI 类、`S1Panel` 不可达开局控件、旧 `LoadData`/`InitShopMeme` 等；纯迁移预设工具到 `S1PresetPools.cs`，本地化 Text 组件到 `src/UI/`。源码清理后 63 个 `.cs`、21,166 行；大文件拆分后 90 个 `.cs`、21,661 行（净减少 2,357 行；拆分新增的 495 行是重复的文件头/命名空间/using）。拆分覆盖 `RogueSystems.cs`、`EnergyAndOverload.cs`、`Class1.cs`、`MissingMemeScripts.cs`，类型集合逐项一致。

离线出口：`build.ps1 -Clean`、`install.ps1 -Build -Force`、`check_installed_mod.ps1`、`check_basemod_list.ps1 -RequireEnabled`、4 项静态扫描均通过；安装备份 `LobotomyCorp_Data/BaseMods_Backups/ykmt_LobotomyRougeLike__backup_20261205_223621`；最终 `NewGameMode.dll` `F91C95F7...`、`BaseMeme.dll` `7C5D387D...`，构建/安装一致。8 项专项测试保持基线通过，`special_damage`、`preset_gear_20261128`、`difficulty` 保持基线失败。运行时冒烟被外部自动化点击“前往支部”，新建 run 并写档（`result.run success=False reason=application-quit`）；已从 BaseMod 备份 `2026_12_4_20_59_21` 恢复 `Run.dat`/`Run.dat.previous`/`Profile.dat`/`Profile.dat.previous`/`TechnicalPause.txt`，恢复后哈希与清理前基线完全一致。日志中管理日期间无 `TECHNICAL_ERROR`，但不作为干净的标题页冒烟或玩法验收。

NOT_COVERED：管理日真实玩法、情绪/商店/熔炉/路线/Boss、UI/动画/战斗、跨日存档、完整 `release_gate`。历史 release gate 仍非 PASS。后续运行时验证必须先做完整存档快照。

---

> 更早的历史条目已归档到仓库根目录 [`history.zip`](../../history.zip) 的 `roguelike-docs/history/status/ACCEPTANCE_archive.md`。
