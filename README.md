# CoopVision（尖塔联机队友透视）

《杀戮尖塔 2》（Slay the Spire 2 `v0.114.0+`）多人联机全场景信息共享 QoL 模组。

## 核心特性
- **模式一（顶部横条面板，v1.3.0）**：默认居中显示在屏幕中上方的细长横条（约 1100×176），**一行显示 10 张卡图**（列数随宽度自动变化）；支持 `F10` 快捷键或**暂停菜单原生按钮**随时显隐，支持键鼠与触屏拖动/缩放/折叠/调透明度：
  - **暂停菜单集成 & 触屏兼容（v1.3.0 新增）**：在游戏原生暂停菜单（`NPauseMenu`）中新增 `队友透视：开启/关闭`（单人局为 `队友透视(预览)：开启/关闭`），无键盘设备（如手机移植版）无需 `F10`/`Shift+F10` 即可开关；同时支持触屏拖拽、缩放与轻触卡牌/遗物查看详情浮窗。
  - **精简信息栏**：标题行内嵌玩家页签、战斗/选牌/房间页签、队友当前状态、金币、**队友奥斯蒂血条**（原版不显示）及队友正在查看/瞄准的目标；血量、能量、护甲原版已显示，不再重复。
  - **卡面立绘与图标全面兼容美化 Mod**：通过 `NCard` / `CardModel.Portrait` / `BigPortrait` / `ResourceLoader` 三级通道读取卡面立绘，自动兼容 `CZN` 系列皮肤、`BaseLib` 自定义卡牌、`.pck` 资源覆盖及其他第三方卡面美化 Mod；悬停/轻触卡牌弹出带大图立绘的完整说明浮窗；遗物/先古事件遗物/营火选项/药水/能力芯片同步展示清晰真实图标。
  - **战斗页**：实时查看队友手牌、抽牌堆、弃牌堆、消耗堆、充能球、Buff/Debuff、药水，以及队友当前鼠标**悬停/瞄准**的卡牌高亮。
  - **选牌/奖励页**：实时查看队友战后/事件/遗物触发的**三选一候选卡池**、特殊卡牌奖励、遗物/药水/金币奖励及已领取状态（纯只读 `RewardsSetSynchronizer`，不触碰 RNG，零不同步风险）。
  - **房间动态页**：实时同步队友商店在售卡牌/遗物/药水/删牌服务、营火休息处选项（带图标）及悬停/选择、先古/事件抉择（带遗物图标）与投票、宝箱遗物投票。
- **模式二（左栏头像悬停速览）**：鼠标移入屏幕左侧原生队友状态栏（`NMultiplayerPlayerState`）时，自动在右侧弹出轻量无遮挡图文速览卡。
- **单人自测预览**：任意对局中可按 **`Shift + F10`** 或在**暂停菜单**点击 `队友透视(预览)` 随时开关本地玩家调试预览（带顶部 Toast 提示）。
- **零冲突架构**：对 `sts2.dll` 采用 **0 Harmony 补丁** 纯只读挂载，采用 Godot 原生信号 + 纯组合节点，与内置控制台、`SpireMusic`（`F8`）、`CombatSolver`（AI 自动战斗）、`MultiplayerQuickRestart`、`BonModConfig` 互不干扰；零 Steam 依赖，Steam 版、非 Steam 离线版与手机移植版通用。

## 编译与部署
```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" build "D:\games\sts2_mods\CoopVision\CoopVision.csproj" -c Release
```
编译后会自动部署 `CoopVision.dll`、`CoopVision.json`、`config.json` 到：
`D:\steam\steamapps\common\Slay the Spire 2\mods\CoopVision\`

## 关联原始设计对话与文档
- 原始规划与开发对话 ID：`3aa7aafe-21cd-4453-bec3-d39c60da4074`
- 实施计划：`C:\Users\93860\.gemini\antigravity\brain\3aa7aafe-21cd-4453-bec3-d39c60da4074\implementation_plan.md`
- 验收文档：`C:\Users\93860\.gemini\antigravity\brain\3aa7aafe-21cd-4453-bec3-d39c60da4074\walkthrough.md`
- 当前状态：`v1.3.0` 顶部横条布局 + 暂停菜单开关 + 触屏兼容 + 先古/营火图标，压缩包分发于 `D:\games\sts2_mods\release`。
