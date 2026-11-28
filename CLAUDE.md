# ArenaKeepRacing — Agent 规则

BepInEx 插件，GUID `yue.ArenaKeepRacing`，游戏内名「败者赛车」。游戏 R.E.P.O. v0.5.1，Unity 6000.3.17f1 Mono，目标 **netstandard2.1**。本机有游戏时引用 `GameDir`，否则回退到 NuGet 参考库。

## 红线

- 改 DLL 前确认没有 `REPO.exe`。Steam 与 Gale「共享」都要拷：`BepInEx/plugins/ArenaKeepRacing/ArenaKeepRacing.dll`。
- 不要删桌面 `新建文件夹` 里的 zip；不要永久删除用户文件。
- 不要提交 `bin/`、`obj/`、`friend-board.json`。
- 胜负只由房主判。客人乱发的 `SetWinnerRPC` / `CrownGoToPieceEndRPC` 会被 `MasterOnlyRPC` 丢掉。

## 结算（必须保持）

- `PiecePassedByPlayer(_pieceIndex)` 是刚离开的赛段；判终点用 `_pieceIndex + 1` 和 `BestPiece`（`vehicleCurrentPiece` 最大值）。只信过段 postfix 会漏。
- 原版单人 `numberOfPlayers==1` 不会给最后一人加冕，死亡走 `StateSet(EveryoneLoser)`。拦截 state 6，用 PickWinner 颁冠。`Awarding` 失败时清标志并重试，禁止放行「每个人都是失败者」。
- 配置看中文 `[赛车] 终点赛段`。残留英文 `Finish Piece Count = 0` 不是活值。0 = 无终点，最后倒下仍颁冠。
- `PlayerAliveCheck` 期间把 `numberOfPlayers` 临时打成 1，避免原版在还剩一人时提前 `SetWinnerRPC`。记 LastStanding 要在死亡处理之前。

## 构建与安装

```
dotnet build ArenaKeepRacing.csproj -c Release
```

产出 `bin/ArenaKeepRacing.dll`。可用 `-p:GameDir=` 指定游戏目录。从 Steam 打开 `REPO.exe` 时，插件必须在 Steam 游戏目录的 `BepInEx/plugins`；Gale「共享」档案不会自动同步过去。

## 联机

同一大厅建议全员同版本败者赛车 + 方块岛（`yue.BlockIslandRace`）。排行 Photon 事件 175。
