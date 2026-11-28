# 败者赛车 · ArenaKeepRacing

> **R.E.P.O.** 官方风格 BepInEx 插件 · GUID `yue.ArenaKeepRacing`
>
> 团灭不结束。谁掉下去，谁继续跑。跑到最后一人，或跑到你设定的终点。

[![Version](https://img.shields.io/badge/version-1.4.2-blue)](https://github.com/manyin6/ArenaKeepRacing/releases)
[![Download](https://img.shields.io/badge/下载-最新版本-brightgreen?logo=github)](https://github.com/manyin6/ArenaKeepRacing/releases/latest)
[![Game](https://img.shields.io/badge/R.E.P.O.-v0.5.1-orange)](https://store.steampowered.com/app/3241660/REPO/)
[![BepInEx](https://img.shields.io/badge/BepInEx-5-green)](https://github.com/BepInEx/BepInEx)
[![License](https://img.shields.io/badge/license-MIT-lightgrey)](#许可证)

---

## 下载

**直接下载安装包：**

📥 **[Releases 页面 · 下载最新 DLL](https://github.com/manyin6/ArenaKeepRacing/releases/latest)**

1. 点击上方链接进入 Releases
2. 下载 `ArenaKeepRacing.dll`（以及可选的汉化文件 `ArenaKeepRacing.txt`）
3. 放入 `BepInEx/plugins/ArenaKeepRacing/`
4. 完全重启游戏

---

## 核心体验

原版赛车团灭后直接结束。本模组让比赛变成真正的**耐久赛**：

- 其他玩家掉出赛道后，剩下的人继续比赛
- 跑过设定的终点赛段会停并颁冠；最后一人掉下去也颁冠，不会出「每个人都是失败者」
- 可自定义终点赛段（或无终点，一直跑到最后一人）
- 实时本局排行 + 好友历史最佳赛段榜
- 多种跑酷赛道（原版 / 跑酷 / 台阶 / 窄道 / 急弯 / 混合 / 随机）
- 全中文界面与配置

搭配 [BlockIslandRace 方块岛](https://github.com/manyin6/BlockIslandRace) 可得到完整的我的世界主题视觉风格。

---

## 功能清单

| 功能 | 说明 |
|------|------|
| **续跑机制** | 团灭后仍持续比赛，直到只剩最后一人或达到终点赛段 |
| **终点赛段** | 可设置 0～40，0 表示无终点 |
| **总是赛车** | 团灭后 100% 进入赛车，不再随机皇冠擂台 |
| **单人也可赛** | 单人团灭也进入赛车（会智能处理 SaveKeeper 单人回档） |
| **赛道系统** | Vanilla / Parkour / Stairs / Tight / Zigzag / Mix / Random |
| **本局排行** | 按当前赛段实时排名（跑 / 掉） |
| **好友榜** | 历史最佳赛段与完赛次数（本地 `friend-board.json`） |
| **中文本地化** | 大字、名次、Mods 选项全中文 |

---

## 安装

1. 确保已安装 **BepInEx 5**（Mono）
2. 从 [Releases](https://github.com/manyin6/ArenaKeepRacing/releases/latest) 下载 `ArenaKeepRacing.dll`
3. 将 `ArenaKeepRacing.dll` 放入：
   ```
   BepInEx/plugins/ArenaKeepRacing/
   ```
4. **完全重启游戏**（修改 DLL 后必须重启；`REPO.exe` 开着拷不进 Steam 目录）

房主必装。进房玩家建议也装（跑酷几何本地生成，排行靠 Photon 事件 175）。本机从 Steam 开 `REPO.exe` 时，插件必须在游戏目录 `BepInEx/plugins`，Gale「共享」不会自动同步过去。

---

## 配置

生成于 `BepInEx/config/yue.ArenaKeepRacing.cfg`

| 分组 | 选项 | 默认 | 说明 |
|------|------|------|------|
| 赛车 | 启用 | true | 总开关 |
| 赛车 | 终点赛段 | 10 | 0 = 无终点 |
| 赛车 | 总是赛车 | true | 团灭后必进赛车 |
| 赛车 | 单人也可赛车 | true | 单人团灭也进赛车 |
| 赛车 | 赛道 | 混合 | 原版/跑酷/台阶/窄道/急弯/混合/随机 |
| 赛车 | 显示本局排行 | true | 实时赛段排行 |
| 赛车 | 显示好友榜 | true | 好友最佳赛段 |

---

## 构建

- 目标游戏：R.E.P.O. v0.5.1（Unity 6000.3.17f1 Mono）
- 依赖：BepInEx 5、netstandard2.1
- 本机有游戏时，引用 Steam 安装目录（可用 `-p:GameDir=` 覆盖默认路径）

```bash
dotnet build ArenaKeepRacing.csproj -c Release
```

自定义游戏目录：
```bash
dotnet build -c Release -p:GameDir="E:\\SteamLibrary\\steamapps\\common\\REPO"
```

本机没有游戏目录时，会改用 NuGet 参考库（BepInEx 源 + `R.E.P.O.GameLibs.Steam` 0.4.4-ngd.0）。公开参考库目前最新为 0.4.4，与目标游戏 v0.5.1 可能不完全一致。

输出：`bin/ArenaKeepRacing.dll`，拷到 Steam 与 Gale「共享」的 `BepInEx/plugins/ArenaKeepRacing/`。

---

## 故障

| 现象 | 处理 |
|------|------|
| 顶栏已过终点赛段，比赛不停 | 须 1.4.2+。看 cfg 中文「终点赛段」，不要看残留英文 `Finish Piece Count`。 |
| 自己掉下去后出现「每个人都是失败者」 | 须 1.4.2+。最后一人倒下应颁冠。 |
| 拷 DLL 失败、文件被占用 | 完全退出 `REPO.exe` 再拷。 |

---

## 联机说明

- 房主必须安装
- 进房玩家建议安装（否则跑酷块与排行可能不一致）
- 排行数据通过 Photon 事件 175 同步

---

## 相关模组

- [**BlockIslandRace**](https://github.com/manyin6/BlockIslandRace) — 方块岛主题视觉包（与本模组兼容）
- [**LoserRacePack**](https://github.com/manyin6/LoserRacePack) — 败者赛车 + 方块岛合包，方便一起开房安装

---

## 许可证

MIT License

---

**败者赛车** — 让每一次团灭都成为真正的竞赛。
