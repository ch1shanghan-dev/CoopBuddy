# CoopBuddy / 联机搭子

私人自用的《杀戮尖塔 2》联机 AI 队友 MOD。基于 [CoopBots](https://github.com/imbalilang/STS2-Co-op_Bots) v0.41.2 fork，**仅供本人与朋友游玩**，不上传 Steam 创意工坊、不商用。

## 和原版的区别

> 大厅难度默认 **作弊（Cheated）**，直接点「+ 添加机器人」即可；要无作弊可手动切回专业/极速。

1. **Bot 用社区梗名，且按角色绑定**（每角色 3 个候选，同名角色多个 Bot 按序列轮换）：故障机器人 = 鸡煲 / 我已启动 / 机宝；静默猎手 = 猎宝 / 猎姐 / 哈基米；铁甲战士 = 战士鸽 / 战士哥 / 红裤衩；储君 = 储君 / 君乐宝 / 君宝；亡灵契约师 = 骨妹 / 骨人 / 骨宝；愚者 = 黄色奶龙 / 奶龙 / 愚者。不再按席位乱套别的角色名；玩家列表不显示 `· 作弊` 等难度后缀。纯显示改动，不影响联机协议或 AI 行为。
2. **地图路线黄线彻底关闭**：原版无条件在地图上画金色推荐路线，本 fork 从调用处直接关掉，没有设置也没有环境变量。
3. **作弊档（Cheated）增强**：5 倍金币（含初始金币 99 → 495）、战斗能量上限 +1（原生写 `Player.MaxEnergy`，模拟器直接读同一字段）、开局获得 1 个遗物、药水槽 +2（`Player.AddToMaxPotionCount(2)`）、战斗奖励强制掉药水（挂在 `Hook.ShouldForcePotionReward` 上，实盘与奖励预测器共用同一判定；不依赖任何遗物）。基线加成由每个联机端按 NetId 幂等补齐，存档重载不叠加。遗物池为指定的 24 个（中文名按游戏简中文本表逐项核对 ID）；按「当前局种子 + 整个 NetId」做哈希后确定性选一个，每局不同、全端一致；已拥有或本局别的作弊 Bot 已拿到的顺延到下一个，走游戏原生 `RelicCmd.Obtain` 广播同步。Flash / Pro 档不变，Bot 思考逻辑一律不动。
   - **联机一致性重写（.12 起）**：作弊强化在单人和真人联机里都保持生效；改为让所有联机端按同一确定性结果收敛——开局加成（能量、药水槽、初始金币）移到 `Player` 构造/反序列化入口一次性施加，双方从创建时就是同一组数值，运行期不再各自改字段；随机遗物改为每个端本地用相同 `(种子, NetId)` 选同一个目标遗物并各自 `RelicCmd.Obtain`，且每帧校验角色是否真的持有目标遗物，被开局玩家状态同步覆盖后会重发（.13 修复房主端遗物丢失）。
   - **ShowMore 队友栏名字桥（.13 起）**：直接给 ShowMore 的 `MultiplayerPlayerInfo.GetPlayerDisplayName` 挂后置补丁，Bot 一律显示 CoopBuddy 昵称，不再回退成 NetId 数字。
   - **Bot 对端发包保护（.12 起）**：给 `SteamHost.SendMessageToClient` 加前缀，丢弃发给合成 Bot NetId 的包，修掉 RitsuLib 加入大厅握手向 Bot 发包抛 `Could not find connection for peer <botId>` 导致真人无法加入的问题。
4. **RitsuLib 总开关**：RitsuLib 设置页 → `CoopBuddy` → 「启用 CoopBuddy 队友」，全局持久化，默认开。关掉后大厅不再允许添加 Bot、局内 BotRuntime 主驱动停止。建议在大厅阶段切换；已入座的 Bot 可能仍响应原生选择事件。
5. **独立 MOD id**：`CoopBuddy`，与原版 `CoopBots` 并存不冲突。**所有同房玩家必须装同一个 MOD**（原版也要求全员同版本）。

作弊档遗物池（24 个）：微型帐篷 `MINIATURE_TENT`、火龙果 `DRAGON_FRUIT`、奇怪的灯 `BIZARRE_LAMP`、会员卡 `MEMBERSHIP_CARD`、工具箱 `TOOLBOX`、熔火之蛋 `MOLTEN_EGG`、毒素之蛋 `TOXIC_EGG`、冰淇淋 `ICE_CREAM`、铲子 `SHOVEL`、冻结之蛋 `FROZEN_EGG`、赌博筹码 `GAMBLING_CHIP`、烦人机关盒 `VEXING_PUZZLEBOX`、坚固钳子 `STURDY_CLAMP`、历石 `STONE_CALENDAR`、恶魔之舌 `DEMON_TONGUE`、寻龙尺 `DOWSING_ROD`、沙堡 `SAND_CASTLE`、古老牙齿 `ARCHAIC_TOOTH`、营养汤 `NUTRITIOUS_SOUP`、亮片 `GLITTER`、战锤 `WAR_HAMMER`、黑星 `BLACK_STAR`、符文金字塔 `RUNIC_PYRAMID`、潘多拉魔盒 `PANDORAS_BOX`。

这个池不是全"无害"：潘多拉魔盒 / 古老牙齿 / 寻龙尺 / 沙堡 / 营养汤 / 亮片是拾取时改牌组或附魔，冰淇淋的能量结转、工具箱 / 烦人机关盒的未知牌，模拟器只部分镜像。能跑，但 Bot 的长期构筑评估可能失准。

其余功能（Flash/Pro/Cheated 三档、战斗求解、选牌、商店、事件、营地、路线建议）与原版一致。

## 安装

1. 需要游戏 **v0.115.0（Steam public-beta）** 与 **RitsuLib 0.6.16+**（原版依赖不变）。
2. 把 `package/CoopBuddy/` 整个文件夹复制到：
   ```
   <游戏目录>/mods/CoopBuddy/
   ```
   应包含 `mod_manifest.json`、`CoopBuddy.dll`、`CoopBots.Kernel.dll`、`CoopBots.CombatSolver106.dll`。主 DLL 文件名必须等于 MOD id（`CoopBuddy.dll`），否则加载器按 `<id>.dll` 找不到，MOD 会静默不加载。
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

产物在 `src/CoopBots/bin/Release/net9.0/`，把其中的 `CoopBots.dll` 重命名为 `CoopBuddy.dll`，连同 `CoopBots.Kernel.dll`、`CoopBots.CombatSolver106.dll`、`src/CoopBots/mod_manifest.json` 一起放进 `mods/CoopBuddy/`。

## 主要改动文件

| 文件 | 改动 |
|---|---|
| `src/CoopBots/BotRegistry.cs` | Bot 按角色绑定社区梗名（名字池 + 确定性选择）；去掉玩家名上的难度后缀 |
| `src/CoopBots/LobbyUi.cs` | 大厅名单显示角色名 + 角色，不再带难度后缀 |
| `src/CoopBots/BotDifficulty.cs` | 作弊档说明补全「随机遗物」（中英文） |
| `src/CoopBots/CoopBuddySettings.cs` | RitsuLib 设置页与全局持久化总开关 |
| `src/CoopBots/LobbyBotService.cs` / `BotRuntime.cs` / `ModEntry.cs` | 总开关拦截点：加 Bot、局内驱动、初始化注册 |
| `src/CoopBots/CoopBots.csproj` | 补 RitsuLib facade / Runtime / Shared / Settings 引用，均 `Private=false` |
| `src/CoopBots/MapRouteOverlay.cs` | 黄线调用处直接 `return` 硬关闭，无开关 |
| `src/CoopBots/CheatPatches.cs` | 作弊档 24 遗物哈希选择 + 已有跳过；遗物池暴露给审计门禁读取 |
| `src/CoopBots/RewardPatches.cs` / `ModEntry.cs` | 5 倍金币、能量 +1 的实盘与模拟器双向镜像 |
| `src/CoopBots/CoopBots.csproj` | 本地构建补 `Steamworks.NET.dll` 引用，避免 CS0012 |
| `src/CoopBots.CombatSolver106/Sources/` | 回移 CombatSolver 上游 `8480097`/`65d234d`：未知 CardKeyword 走可回退异常、卡池遇非原生卡明确报错而非静默丢弃（改种子抽牌结果） |
| `scripts/import-combatsolver-106-full.py` | 把上述回移写进导入 PATCHES，重导入可复现 |
| `tests/PatchSmoke/BotNamingScenarios.cs` | 命名门禁：按角色池取名、无难度后缀、未知角色回退中性名 |
| `tests/PatchSmoke/RelicAuditScenarios.cs` | 遗物池静态门禁：直接读 `CheatBuffs.RelicPool`，断言 ID 合法、无重复、均有对应遗物类型；角色池限制属运行时，离线不覆盖 |
| `tests/PatchSmoke/MasterSwitchAuditScenarios.cs` | 总开关 IL 门禁：验证设置页注册、加 Bot 与局内驱动都读取开关 |
| `src/CoopBots/mod_manifest.json` | MOD 身份与版本 `0.41.2-coopbuddy.16` |
| `tests/PatchSmoke/MonsterStaticMemberScenarios.cs` | 怪物静态成员门禁：`DevotedSculptor._ritualGain` 为 static const，反射必须读出且 `CaptureStaticIntValues` 不漏 |

### 测试门禁

```
dotnet run --project tests/PatchSmoke/PatchSmoke.csproj \
  -p:STS2DataDir="..." -p:RitsuLibDir="..." -p:RitsuLibSharedDir="..." \
  --no-launch-profile -- --manifest-only     # 清单与加载顺序
dotnet run --project tests/PatchSmoke/PatchSmoke.csproj ... -- --relic-audit   # 遗物池静态审计
dotnet run --project tests/PatchSmoke/PatchSmoke.csproj ... -- --master-switch-audit  # 总开关 IL 门禁
```

## 许可与致谢

- CoopBots 原代码 [MIT](LICENSE)：Copyright (c) 2026 CoopBots contributors.
- 保留 [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) 与 [licenses/](licenses/) 全部内容——其中 Spire Codex 派生数据适用 **PolyForm Noncommercial 1.0.0**，因此本 fork **不得商用**。
- 感谢 xiwa + Codex、CombatSolver、Random Foreseer、Spire Codex 与 RitsuLib 作者。游戏与原版资源归 Mega Crit Games 所有。
