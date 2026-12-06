# LobotomyRougeLike 当前状态

AS_OF: 2026-12-06

## 总体结论

- **门禁：FAIL**。最近一次完整 `release_gate` 未通过；`check_acceptance_contract.ps1` 仍因历史契约/资源映射问题失败。
- **2026-12-06 文档整理**：完整设计写入 [`DESIGN.md`](DESIGN.md)；2026-12 之前的历史文档归档到仓库根目录 [`history.zip`](../../history.zip)；代码、构建、安装和存档未变。
- **构建/安装：PASS**。双 DLL 成对构建，安装哈希与构建一致。
- **静态扫描：PASS**。`scan_mod_layout`、`scan_lobotomyrougelike`、`precheck_lobotomy_mod`、`scan_mod_conflicts` 均退出 0。
- **专项测试：8 项通过，3 项保持历史失败**。失败项为 `special_damage`（测试替身签名过期）、`preset_gear_20261128`（旧断言）、`difficulty`（中文 1 级文本真实缺口）。
- **运行/视觉/NOT_COVERED**：管理日、UI、动画、战斗、跨日存档没有新的实机证据。
- 当前用户存档已从 BaseMod 备份恢复；五个文件哈希与整理前基线一致。当前没有 `LobotomyCorp` 进程。
- **在查清外部自动点击来源前，不要启动游戏**；否则可能再次覆盖存档。

## 当前构建

- `NewGameMode.dll`：`F91C95F769675F97CA58B51792D9B449D5D26D3F899149C22B629EF407EB6069`
- `BaseMeme.dll`：`7C5D387D517D8B60F1B594736251630C7ABFE855B8D99B2AB8650AE9D486CC56`
- 最终安装备份：`LobotomyCorp_Data/BaseMods_Backups/ykmt_LobotomyRougeLike__backup_20261205_223621`
- `BaseModList_v2.xml` 目标 `ykmt_LobotomyRougeLike`：`Useit=true`

## 最新记录

- [当前设计（按代码校正）](DESIGN.md)
- [2026-12-05 死代码清理与结构整理](20261205_死代码清理与结构整理.md)
- [2026-12-05 47 份玩家报告修复](20261205_47报告修复记录.md)
- [2026-12-05 文本本地化与附加伤害](20261205_文本本地化与附加伤害.md)
- [2026-12-05 文职模因与奖励过滤](20261205_文职模因与奖励过滤.md)
- [2026-12-04 兼容性检查面板](20261204_兼容性检查面板实施记录.md)
- [2026-12-03 第二批需求与修复](IMPLEMENTATION.md)（当前实现摘要）

## 当前未关闭

- 完整 `release_gate` / `check_acceptance_contract` 仍 FAIL。
- `special_damage`、`preset_gear_20261128`、`difficulty` 仍是历史失败，未修。
- 真实管理日、UI、动画、战斗、跨日存档、最终美术/五语仍为 `NOT_COVERED`。
- 当前 `20261205_47` 与 `20261205_文职` 记录中的部分代码路径是拆分前路径；新代码路径见 `CODE_MAP.md`。

## 历史

- 2026-12 之前的旧交接、旧设计、旧实现、状态历史段、重复副本与旧版本 Word/Excel：仓库根目录 [`history.zip`](../../history.zip)。
- 包内索引：`history.zip` 的 `README.md`；归档校验：`SHA256SUMS.txt`。
- 当前文档目录：`docs/README.md`。
