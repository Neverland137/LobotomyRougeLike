# 2026-12-11 New：Hokma 白夜快照修复

PACKAGE_ID: NEW-REPORT-20261211-HOKMA-WHITE

## 来源

- 玩家报告目录：`C:\Users\行光\Desktop\12.12修复\BUG\New`
- 玩家模组版本：`1.0.9`（报告 `summary.txt`）
- 工作区源码版本：`1.0.8`；同一 `SelectBoss/ResolveWhite` 路径存在，需要合入 1.0.9 发布。

## 现象

`technical_error.txt`：

```text
exception=IOException
message=Route WhiteNight/world snapshot mismatch
frames:
  NewGameMode.SpecialRoute.ResolveWhite [self]
  NewGameMode.SpecialRoute.SelectBoss [self]
  NewGameMode.S1Flow.StartAttempt [self]
```

日志时间线：

```text
21:18:23  white.view instance=24 room=true
21:18:23  white.once instance=24 existing=true draws=0
21:27:36  save.generation phase=Deploy
21:27:36  TECHNICAL_ERROR Route WhiteNight/world snapshot mismatch
```

也就是说，进入部署时 `PrepareDeployment` 已经成功找到白夜，玩家在部署页停留约 9 分钟后点击开始，`SelectBoss` 再次调用 `ResolveWhite` 时 `State.whiteId/whiteRoom` 已经与世界中的白夜不匹配。

## 根因

`PrepareDeployment` 会在部署准备阶段调用 `RecoverDeploymentWhite()`，但 `S1Flow.StartAttempt` 的 `SelectBoss` 只直接调用 `ResolveWhite()`：

```text
StartAttempt
→ SelectBoss
→ ResolveWhite
```

`ResolveWhite` 要求白夜的 `instanceId`、`entryNodeId`、`metadataId`、`script is DeathAngel` 全部与 `State.whiteId/whiteRoom` 一致。若部署准备后白夜发生房间交换、实例重建、或被其它模组移动/冻结，`State` 仍然是旧快照，就会直接抛 `Route WhiteNight/world snapshot mismatch`，没有先走已有的恢复逻辑。

## 修复

- `SpecialRoute.SelectBoss` 在 Hokma day 5 分支先调用 `RecoverDeploymentWhite()`，再调用 `ResolveWhite()`。
- `RecoverDeploymentWhite` 新增“唯一世界白夜”恢复分支：当世界中恰好只有一只 `100015` 且脚本为 `DeathAngel`，但 `instanceId` 和房间都与旧快照不同，则采纳当前实例与合法空房间，更新 `whiteId/whiteRoom` 并保存。
- `ResolveWhite` 失败前新增 `white.mismatch` 诊断，记录 `whitePhase`、旧 `whiteId/whiteRoom`、候选数量以及所有 `100015` 的 `instanceId@room:script`，便于下一次报告定位。
- 保留原有恢复分支：同实例换房、同房间换实例、零白夜且房间空时重建。

## 验证

- `tools/build.ps1 -Clean`：PASS。
- `install.ps1 -Build -Force`：PASS。
- `test_1212_fixes.py`：PASS，新增 `RecoverDeploymentWhite`/`source=unique-world`/`white.mismatch` 接线断言。
- `check_installed_mod.ps1`：PASS，构建/安装哈希一致。
- `release_gate`（`20261211_213653_471`）：Overall **FAIL**；构建/扫描/precheck/冲突/BaseModList/安装/安装校验 PASS；失败项为历史 acceptance contract、未收集运行时日志的 `12b_trigger_paths`、缺少视觉证据的 `13_visual_real_path`。

## NOT_COVERED

- 玩家报告来自 1.0.9 和其本地存档/模组组合，当前工作区是 1.0.8；未在玩家原始存档上复现，也未验证 1.0.9 合入后的运行时行为。
- 未验证 `nonnonstop_FreezeWhiteNight_MOD`、`nonnonstop_TrainTimetable_MOD` 等玩家模组是否再次移动/替换白夜脚本。
- `white.mismatch` 诊断和 `source=unique-world` 恢复需要下一次玩家回报确认。

## 当前构建

- `NewGameMode.dll`：`61B0F1470A5A85865DC708DABA9DBEB6C29C5688F34E83DB61380277CA02D1AD`
- `BaseMeme.dll`：`2391860AC474110C7EB1E8E30228EEAFBC0A28C686C8C41A407B63EF13EF02EE`
- 最终安装备份：`LobotomyCorp_Data/BaseMods_Backups/ykmt_LobotomyRougeLike__backup_20261211_213737`
- 门禁报告：`logs/release_gate/ykmt_LobotomyRougeLike_20261211_213653_471/release_report.md`
