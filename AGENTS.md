# 脑叶肉鸽线程入口

先遵守根 `AGENTS.md`。本模组当前事实以代码、`STATUS.md` 和 `CODE_MAP.md` 为准；旧文档里的“当前/最新”只对当时版本有效。

## 按顺序读

1. [当前状态](STATUS.md)
2. [代码地图](CODE_MAP.md)
3. [文档入口](README.md)
4. [文档目录](docs/README.md)
5. [当前验收](ACCEPTANCE.md) / [当前实现](IMPLEMENTATION.md)
6. [当前问题](QUESTIONS.md) / [当前审核](USER_REVIEW.md)

## 当前事实

- 运行代码：`src/` + `src-basememe/`，双 DLL：`NewGameMode.dll` + `BaseMeme.dll`。
- 当前代码规则以 `CODE_MAP.md` 和源码为准；不要从旧 `规划.md`、`实施细则.md`、`AI执行文档.md`、`共享契约.md` 的“当前”标题开工。
- 旧设计/旧实现/旧公告/旧 UI/旧模因资料、旧版本 Word/Excel 和重复副本已归档到仓库根目录 `history.zip`。
- `设计稿原文.md` 已归档到 `history.zip` 的 `design-snapshots/`；它与当前 Word 文件的哈希/段数不一致，不要用它覆盖用户原文。
- 门禁仍为 FAIL；真实管理日、UI、动画、战斗、跨日存档为 `NOT_COVERED`。
- 在查清外部自动点击来源前，不要启动游戏；启动前必须先做完整存档快照。

## 红线

- 不修改 `Assembly-CSharp.dll`，不修改其它模组 DLL/目录。
- 不缩减玩家 BaseMods 目录；安装只作用于目标模组并保留备份。
- 不伪造真实入口、UI、战斗或存档证据；AIHELP 只代表函数级。
- 用户反馈先转成失败断言/日志检查，再修代码，再跑同一门禁。
