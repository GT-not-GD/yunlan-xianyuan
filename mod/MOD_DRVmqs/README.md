# 云岚仙缘 · MelonLoader 直载模组（v7＝自己的身份证）

不借任何人的 cache，不打开模组编辑器。dll 自带 `MelonInfo("云岚仙缘")`，
由 MelonLoader 从游戏目录 `Mods\` 直接加载——与 GGBH_MOD 同一条通道
（证据：`modkit/Latest.log` 中 `1 Mod Loaded ... by GGBH_MOD`）。

## 用法（两步）

1. 双击 `build.bat`（首次会问游戏目录，之后记住）
2. 看到 `[DONE] mod deployed (version v7)` 即成功
   - dll 落在 `Mods\MOD_DRVmqs.dll`，时间戳 `Mods\YunLan_stamp.txt`（built v7）
   - 旧的借用包 `ModExportData\Mod_DRVmqs\` 会被自动删除（不借了）

## 运行验收

开游戏 → 进大世界 → **走两步** → 右下角出现
`云岚仙缘 · 移动事件触发 v7`；退出后查探针（两处任一）：

| 文件 | 含义 |
|---|---|
| `YunLan_ML_Loaded.txt` | MelonLoader 成功加载了我们的代码（启动即写） |
| `YunLan_Heartbeat.txt` | 心跳启动（在哪个场景就绪） |
| `YunLan_GridEvent.txt` | 大世界格子事件是否放下去（软甜废同款 AddGridEvent） |
| `YunLan_Move_Event.txt` | **移动事件是否触发（本测试最终验收）** |
| `YunLan_ML_Unload.txt` | 正常退出 |

位置：`Tale of Immortal\MelonLoader\` 或 `Tale of Immortal\Mods\`。

黑色 MelonLoader 控制台应显示 `2 Mods Loaded`（GGBH + 云岚仙缘）。
探针全无 → 截黑窗图。

## 说明

- **游戏「本地模组」列表里不会有我们的行**——那需要加密 cache 身份证，
  目前无法自制（加密逻辑在游戏原生码里）。列表行是后续课题。
- 回调签名对照实证：`OnApplicationStart()`（GGBH）、
  `OnSceneWasLoaded(int,string)`（Fatury）、`g.timer.Frame(Action,int,bool)`、
  `WorldMapEventMgr.AddGridEvent(Vector2Int,int,DataObjectData,bool,bool)`。
- C# 5 语法（老 csc）。改 `ModMain.cs` → 重新双击 `build.bat`。
