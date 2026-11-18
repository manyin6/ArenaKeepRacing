# ArenaKeepRacing

R.E.P.O. 败者赛车 BepInEx 插件（GUID `yue.ArenaKeepRacing`，游戏内名称「败者赛车」）。团灭后继续跑、可选终点、跑酷赛道、本局/好友赛段排行。赛车大字、名次、Mods 选项为中文。

## 功能

- 别人掉下去后剩下的人继续跑，直到自己掉下去或跑到终点赛段
- Mods：Always Race、Allow Solo Race、Course、Show Live Ranking、Show Friend Board
- 赛道：Vanilla / Parkour / Stairs / Tight / Zigzag / Mix / Random
- 本局按当前赛段排行；好友最佳赛段写在插件旁 `friend-board.json`

## 环境

- 游戏 v0.5.1，Unity 6000.3.17f1 Mono
- BepInEx 5、net48
- 本机 `csproj` 引用 Steam 安装目录 `D:\steamnb\steamapps\common\REPO`

```
dotnet build ArenaKeepRacing.csproj -c Release
```

把 `bin/ArenaKeepRacing.dll` 拷到 `BepInEx/plugins/ArenaKeepRacing/`。改 DLL 后须完全重启游戏。

## 联机

房主要装。进房建议也装（跑酷几何本地生成，排行靠 Photon 事件 175）。
