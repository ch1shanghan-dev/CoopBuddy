# CoopBuddy / 联机搭子

私人自用的《杀戮尖塔 2》联机 AI 队友 MOD。基于 [CoopBots](https://github.com/imbalilang/STS2-Co-op_Bots) v0.41.2 fork，**仅供本人与朋友游玩**，不上传 Steam 创意工坊、不商用。

## 和原版的区别

1. **Bot 用社区梗名**：鸡煲、猎宝、战士鸽、储君、骨妹、黄色奶龙（按席位轮换），取代原来的 `Bot 1 / Bot 2`。纯显示改动，不影响联机协议或 AI 行为。
2. **地图路线黄线彻底关闭**：原版无条件在地图上画金色推荐路线，本 fork 从调用处直接关掉，没有设置也没有环境变量。
3. **作弊档（Cheated）增强**：5 倍金币、战斗能量上限 +1、开局获得 1 个随机强力遗物。遗物按席位 NetId 确定性选择，全端一致，走游戏原生 `RelicCmd.Obtain` 广播同步。Flash / Pro 档不变，Bot 思考逻辑一律不动。
4. **独立 MOD id**：`CoopBuddy`，与原版 `CoopBots` 并存不冲突。**所有同房玩家必须装同一个 MOD**（原版也要求全员同版本）。

作弊档随机遗物池：`ICE_CREAM`、`POTION_BELT`、`FROZEN_EGG`、`BAG_OF_PREPARATION`、`RING_OF_THE_SNAKE`、`ORICHALCUM`、`ANCHOR`、`PENNANT`、`LANTERN`、`COFFEE_DRIP`。全端按同一个 NetId 算出同一个遗物，不会因各自随机而不同步。

其余功能（Flash/Pro/Cheated 三档、战斗求解、选牌、商店、事件、营地、路线建议）与原版一致。

## 安装

1. 需要游戏 **v0.115.0（Steam public-beta）** 与 **RitsuLib 0.6.16+**（原版依赖不变）。
2. 把 `package/CoopBuddy/` 整个文件夹复制到：
   ```
   <游戏目录>/mods/CoopBuddy/
   ```
   应包含 `mod_manifest.json`、`CoopBots.dll`、`CoopBots.Kernel.dll`、`CoopBots.CombatSolver106.dll`。
3. 先**禁用**原版 `CoopBots`（工坊 id 3800805592），避免两个 MOD 同时 hook 造成冲突。
4. 启动游戏，在 MOD 列表里确认 `CoopBuddy / 联机搭子` 已启用。

卸载：删掉 `mods/CoopBuddy/` 文件夹，重新启用原版即可。

## 从源码构建

需要 .NET 9 SDK、Python 3 与本地合法安装的游戏/RitsuLib 程序集。

```powershell
$dotnet = 'C:\path\to\dotnet.exe'
$gameData = 'C:\SteamLibrary\steamapps\common\Slay the Spire 2\data_sts2_windows_x86_64'
$ritsu = 'C:\SteamLibrary\steamapps\workshop\content\2868840\3747602295\compat\0.114.0'
$ritsuShared = 'C:\SteamLibrary\steamapps\workshop\content\2868840\3747602295\shared'

& $dotnet build src/CoopBots/CoopBots.csproj -c Release `
  "-p:STS2DataDir=$gameData" "-p:RitsuLibDir=$ritsu" `
  "-p:RitsuLibSharedDir=$ritsuShared" -p:NuGetAudit=false
```

产物在 `src/CoopBots/bin/Release/net9.0/`，连同 `src/CoopBots/mod_manifest.json` 一起放进 `mods/CoopBuddy/`。

## 主要改动文件

| 文件 | 改动 |
|---|---|
| `src/CoopBots/BotRegistry.cs` | Bot 社区梗名 |
| `src/CoopBots/LobbyUi.cs` | 大厅名单显示梗名 |
| `src/CoopBots/MapRouteOverlay.cs` | 黄线默认关 + `COOPBUDDY_SHOW_ROUTE` 开关 |
| `src/CoopBots/mod_manifest.json` | MOD 身份与版本 |

## 许可与致谢

- CoopBots 原代码 [MIT](LICENSE)：Copyright (c) 2026 CoopBots contributors.
- 保留 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) 与 [licenses/](licenses/) 全部内容——其中 Spire Codex 派生数据适用 **PolyForm Noncommercial 1.0.0**，因此本 fork **不得商用**。
- 感谢 xiwa + Codex、CombatSolver、Random Foreseer、Spire Codex 与 RitsuLib 作者。游戏与原版资源归 Mega Crit Games 所有。
