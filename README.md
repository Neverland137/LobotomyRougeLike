# LobotomyRougeLike 文档入口

本文件是模组当前入口。**旧文档里的“当前/最新/已实现”不代表本文件之后的版本。**

## 先读

1. [当前状态](STATUS.md)：门禁、构建、安装、测试、NOT_COVERED。
2. [代码地图](CODE_MAP.md)：现役入口、补丁注册表、目录职责、构建命令。
3. [当前设计](DESIGN.md)：按当前代码校正后的完整设计规则。
4. [当前验收](ACCEPTANCE.md)：只保留当前验收段；历史段已归档。
5. [当前实现](IMPLEMENTATION.md)：只保留当前实现摘要；历史段已归档。
6. [当前问题](QUESTIONS.md) / [当前审核](USER_REVIEW.md)：当前决定与历史归档的边界。
7. [文档目录](docs/README.md)：设计、指南与历史归档索引。

## 当前结论

- 门禁：**FAIL**（历史 `release_gate` / 验收契约）。
- 构建、安装、静态扫描：PASS。
- 专项测试：8 项通过，3 项保持历史失败。
- 运行/视觉/战斗/跨日存档：`NOT_COVERED`。
- 当前存档已恢复，无游戏进程；**查明外部自动点击来源前不要启动游戏**。

## 目录

```text
README.md          <- 本文件
STATUS.md          <- 当前状态
CODE_MAP.md        <- 当前代码地图
DESIGN.md          <- 当前设计规则
ACCEPTANCE.md      <- 当前验收段
IMPLEMENTATION.md  <- 当前实现摘要
QUESTIONS.md       <- 当前问题
USER_REVIEW.md     <- 当前审核
docs/
  README.md        <- 文档索引
  design/          <- 当前设计来源说明（Word/难度原文）
  guides/          <- 公告、UI、控制台、本地化指南
```

历史归档：仓库根目录 [`history.zip`](../../history.zip)，包含旧交接、旧设计、旧实现、S1/S0、旧公告/UI/模因、重复副本和旧版本 Word/Excel。

## 构建与安装

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build.ps1 -ModPath .\Mods\LobotomyRougeLike -Clean
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\install.ps1 -ModPath .\Mods\LobotomyRougeLike -Build -Force
```

实际构建会递归编译 `src/**/*.cs` 和 `src-basememe/**/*.cs`；不要用旧 `.csproj` 判断编译范围。
