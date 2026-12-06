# LobotomyRougeLike 代码地图（2026-12-05）

本文件只描述**当前源码**。历史实施记录、旧交接页和旧报告里的“当前”不代表本文件之后的版本。

## 构建与安装

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\build.ps1 -ModPath .\Mods\LobotomyRougeLike -Clean
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\install.ps1 -ModPath .\Mods\LobotomyRougeLike -Build -Force
```

实际构建入口是 `tools/build_lobotomyrougelike.ps1`，它会递归编译 `src/**/*.cs` 和 `src-basememe/**/*.cs`，先编 `NewGameMode.dll`，再编 `BaseMeme.dll`。**不要**用 `src/NewGameMode.csproj` 判断编译范围；该文件已移除（历史版本与当前源码不一致）。

## 现役入口

| 入口 | 位置 | 说明 |
|---|---|---|
| 模组构造 | `src/Main.cs` 的 `Harmony_Patch()` | 日志、AssemblyResolve、`ModeSafety.Install`、6 个补丁类、`S1Flow.Install`、UI 音效 |
| 会话/存档/日推进 | `src/S1Flow.cs` | 单写入者；`Save`/`SaveFromGame`/`Begin`/`Continue`/`NextDay`/`Fail` |
| 存档结构 | `src/S1RunState.cs` | `RogueRun`/`RogueSave`/`Profile`；schema 与 SHA256 |
| 开局预设 | `src/S1Preset.cs` + `src/S1PresetPools.cs` | 员工/装备/异想体/观察表/世界快照 |
| 原版玩法接线 | `src/LegacyGameplay.cs` | 速度、冷却、融毁、观察奖励、价格、结算、提取、难度 |
| 日循环/事件/任务 | `src/Patch/DayLoop.cs` + `src/Patch/EnergyAndOverload_Patch.cs` | 融毁、随机事件、情绪考验、任务、日结 |
| 商店 | `src/Shop/ShopManager.cs` | 货架、购买、刷新、员工次日 |
| 模因 | `src/Meme/*`、`src-basememe/*`、`Meme/txts/BaseMeme.txt` | XML 定义 + 短类名脚本 + 主程序集运行时 |
| 路线/Boss | `src/SpecialRoute.cs` | 惜时、Hokma、Binah、路线任务 |
| UI | `src/TitleEntry.cs`、`src/StartSetupUI.cs`、`src/S1Panel.cs`、`src/SettlementUI.cs`、`src/FoldButtonsView.cs` | 标题、开局、情绪回退、结算、右侧折叠栏 |
| 公告/更新 | `src/Announcement/*`、`Updater/*` | 公告、notice、更新器 |
| 兼容性检查 | `src/Compat/*` | 补丁体检、技术错误归因、日志打包 |

## 当前注册的 Harmony 补丁类

只有以下 6 个类由 `Main.cs` 的 `HPPatcher.PatchAll` 注册：

1. `Meme_Patch`
2. `DamagePresentation`
3. `LegacyGameplay`
4. `MissingMemeRuntime`
5. `NoticeSafety`
6. `SilenceFearPatch`

`S1Flow.Install`、`MinisterEffects.Install`、`SpecialRoute.Install` 另行用 `HarmonyInstance.Create` 注册自己的补丁。

**重要：** `Main.cs` 里不再保留旧的 `[HPHelper]` 方法。历史版本中 `Harmony_Patch`、`Shop_Patch`、`Challenge_Patch`、`EnergyAndOverload_Patch` 上的很多 `[HPHelper]` 从未注册，已在 2026-12-05 清理。不要把 `typeof(Harmony_Patch)` 加进 `PatchAll`，否则会激活旧观察奖励、旧装备折扣、旧结算和旧存档逻辑。

## 目录速查

- `src/Announcement/`：公告 JSON、缓存、面板、更新桥。
- `src/Compat/`：兼容性检查、技术诊断、面板、日志打包。
- `src/Meme/`：模因定义、管理器、UI、伤害链、脚本基类。
- `src/Shop/`：商店状态与 UI。
- `src-basememe/`：现役模因脚本；入口补丁在 `BaseMemePatches.cs`，脚本按 `MemeScripts_Core_*`（原 `Class1.cs`）和 `MemeScripts_Extended_*`（原 `MissingMemeScripts.cs`）分组。文件名只表示分组，不表示生命周期。
- `src/Systems/`：`EmotionRuntime`、`AxiomRuntime`、`AuxiliaryEntryRuntime`、`MemeExchangeRuntime`、`FurnaceRuntime`、`ResearchSupportRuntime`、`RogueOverlayPause`（原 `RogueSystems.cs`）。
- `Meme/txts/BaseMeme.txt`：模因定义；`<script>` 必须是 `src-basememe` 中的短类名。
- `Localize/{cn,en,jp,kr,ru}/`：玩家可见文本；新 key 必须五语同步。
- `Info/{cn,en,jp,kr,ru}/`：模组简介。

## 文档目录

- 当前入口：`README.md`；当前状态：`STATUS.md`；当前设计：`DESIGN.md`。
- 当前验收/实现：`ACCEPTANCE.md`、`IMPLEMENTATION.md`；历史段已归档到仓库根目录 `history.zip` 的 `roguelike-docs/history/status/`。
- 历史：2026-12 之前的按日记录、S0-E/S1-R*、旧设计/公告/模因/UI 在 `history.zip` 的 `roguelike-docs/history/`。
- 归档：`history.zip` 的 `roguelike-docs/archive/`；工作区旧归档在 `workspace-archive/`。
- 文档索引：`docs/README.md`。

## 2026-12-05 清理记录

删除（已备份到 `logs/deadcode_cleanup_20261205_204856/removed_src/`）：

- `src/Technology/*`（旧科技系统，运行时无引用）
- `src-basememe/CodeUniversal.cs`（未使用的通用工具库）
- `src/Furnace/Furnace_Patch.cs.disabled`（未编译的旧熔炉）
- `src/Shop/Shop_Patch.cs`（未注册的旧商店 Hook）
- `src/Patch/Challenge.cs`（未注册的旧 Boss Hook）
- `src/UI/ButtonInteraction_Data.cs`（只服务旧标题按钮）
- `src/NewGameMode.csproj`、`src/NewGameMode.sln`（过期工程文件；构建脚本不使用）

迁移：

- `SetRandomObserve`、`CreateObserveEntry`、`GetAllEquipmentidList`、`AddCreature`、`NoCheckPointButton_EscapeUI` → `src/S1PresetPools.cs`
- `LocalizeTextLoadScriptWithOutFontLoadScript` → `src/UI/LocalizeTextLoadScriptWithOutFontLoadScript.cs`

删除的旧入口/死代码：旧标题按钮、旧全局存档读写、旧观察/价格/结算补丁、旧按钮交互类、旧 `ShopManager.InitShopMeme/InitShopScene/RefreshCnt`、旧 `MemeManager.LoadData`/`MemeScriptBase.LoadData`/`WonderModel.LoadData`、`S1Panel` 中不可达的开局控件。

## 2026-12-05 大文件拆分（纯搬移）

- `src/RogueSystems.cs` → `src/Systems/` 7 个文件；类型集合与拆分前完全一致。
- `src/Patch/EnergyAndOverload.cs` → `src/Patch/EnergyAndOverload_Patch.cs` + `src/Patch/DayLoop.cs`。
- `src-basememe/Class1.cs` → `src-basememe/BaseMemePatches.cs` + `MemeScripts_Core_*`。
- `src-basememe/MissingMemeScripts.cs` → `src-basememe/MemeScripts_Extended_*`。
- 只移动类型块和文件头/命名空间，没有改方法体、字段、数值、日志 key 或加载顺序。

历史测试中仍直接读取旧文件名的脚本，使用 `tools/lobotomyrougelike_sources.py` 的 `source_path()` 取得聚合文本；当前标准套件已迁移。未迁移的历史脚本在运行前需要同样的路径替换。

## 不要动

- `src/MissingMemeRuntime.cs`：名字像“缺失”，实际是现役共享运行时，已注册。
- `src/LegacyGameplay.cs`：名字像历史，实际是现役原版玩法接线，已注册。
- `AssetsBundle/furnace_scene`：`src/Systems/FurnaceRuntime.cs` 仍把它作为 `furnacescene.assetbundle` 失败时的回退。
- `BaseMeme` 的 `Harmony_Patch` 类名：可能是 BaseMod 的加载入口，不要为了“统一”改名。
- `S1RunState` 的已序列化字段：不要删；删了会改存档兼容性。
- `Main.CopyDll`、`CallDebugGame_Rougelike`、`S1PresetPools`：仍有现役调用。

## 验证入口

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\scan_mod_layout.ps1 -ModPath .\Mods\LobotomyRougeLike -RequireBuild
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\scan_lobotomyrougelike.ps1 -ModPath .\Mods\LobotomyRougeLike -RequireBuild
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\precheck_lobotomy_mod.ps1 -ModPath .\Mods\LobotomyRougeLike
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\scan_mod_conflicts.ps1 -Roots .\Mods
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\check_installed_mod.ps1 -ModPath .\Mods\LobotomyRougeLike
powershell -NoProfile -ExecutionPolicy Bypass -File .\tools\check_basemod_list.ps1 -FolderName ykmt_LobotomyRougeLike -RequireEnabled
```

标题页冒烟只能证明模组加载和标题入口；真实管理日、UI、动画、战斗、存档跨日仍为 `NOT_COVERED`，除非有新的实机日志。

`ModSpec.json`、`RequirementTrace.json`、`SourceTextManifest.json` 是历史验收契约，其中可能保留清理/拆分前的文件路径（如 `CodeUniversal.cs`、`Class1.cs`）；它们不参与构建，不能作为当前源码布局的依据。
