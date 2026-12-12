# 云岚仙缘 · MelonLoader 直载模组（v7.1＝自己的身份证）

不借任何人的 cache，不打开模组编辑器。dll 自带 `MelonInfo`，由 MelonLoader
从游戏目录 `Mods\` 直接加载——与 GGBH_MOD 同一条通道（证据：
`modkit/Latest.log` 中 `1 Mod Loaded ... by GGBH_MOD`）。

## 命名规则（用户定）

**模组显示名＝【功能】名字**，例如 `【大世界移动事件】云岚仙缘`。
显示名出现在：MelonInfo（黑窗 Mod 列表）、游戏列表行（cache 做好后）、提示文案。
代码中没有任何地方要求 `Mod_xxxx` 命名：

- 游戏按 cache 里的显示名认模组，文件夹名随意——实证：软甜废文件夹叫
  `2815019297 软甜废`，照样正常运行；
- MelonLoader 只认 dll 里的 `MelonInfo`，与文件名完全无关；
- 官方样例叫 `Mod_BCtMGR` 只是编辑器默认习惯。

**唯一的例外＝dll 文件名必须纯英文**（`YunLanXianYuan.dll`）：MelonLoader 0.5.4
读取含非 ASCII 字符的程序集路径时抛 `Illegal byte sequence`（Mono 的
`Assembly.get_code_base` 转换失败），会把 Mod 加载整体炸掉——这是 ML 的 bug，
不是我们的规则问题；显示名不受影响。

## 用法（两步）

1. 双击 `build.bat`（**放哪都行**：脚本会从自己所在目录向上逐级递归找
   `guigubahuang.exe`，比如放在 `C:\All\Games\鬼谷八荒 v1.2.113.259`
   就能找到 `...\Tale of Immortal\guigubahuang.exe`；找不到才会问你）
2. 看到 `[DONE] mod deployed (version v7.1)` 即成功
   - dll 落在 `Mods\YunLanXianYuan.dll`（文件名纯英文是 ML 0.5.4 的硬限制，
     显示名仍是 `【大世界移动事件】云岚仙缘`）
   - 时间戳 `Mods\YunLan_stamp.txt`（built v7.1）
   - 旧命名/旧包（MOD_DRVmqs.dll、ModExportData\Mod_DRVmqs\ 等）自动清理

## 开 / 关（游戏外双击切换）

游戏「本地模组」列表里的勾选框是 cache 那套的开关，我们的模组进不去那套
（见上），所以用**文件开关**：双击包里的 **`开关云岚模组.bat`**。

- 双击一次 = 开 ↔ 关 切换（改的是 `Mods\` 里 dll 的扩展名：`.dll` ↔
  `.dll.off`，MelonLoader 只加载 `.dll`）
- **下次开游戏生效**：黑窗 `2 Mods Loaded` = 开，`1 Mod` = 关
- 游戏运行中不能切（dll 被占用），脚本会提示先退出游戏
- 关闭时会顺手清掉旧探针，避免把上一次的探针误当成本次结果
- `build.bat` 每次构建 = 恢复为「开」

## 运行验收

开游戏 → 进大世界 → **走两步** → 右下角出现
`云岚仙缘 · 移动事件触发 v7.1`；退出后查探针（两处任一）：

| 文件 | 含义 |
|---|---|
| `YunLan_ML_Loaded.txt` | MelonLoader 成功加载了我们的代码（启动即写） |
| `YunLan_Heartbeat.txt` | 心跳启动（在哪个场景就绪） |
| `YunLan_GridEvent.txt` | 大世界格子事件是否放下去（软甜废同款 AddGridEvent） |
| `YunLan_Move_Event.txt` | **移动事件是否触发（本测试最终验收）** |
| `YunLan_ML_Unload.txt` | 正常退出 |

位置：`Tale of Immortal\MelonLoader\` 或 `Tale of Immortal\Mods\`。

黑色 MelonLoader 控制台应显示 `2 Mods Loaded`（GGBH + 本模组）。
探针全无 → 截黑窗图。

## 说明

- **游戏「本地模组」列表里不会有我们的行**——那需要加密 cache 身份证，
  目前无法自制（加密逻辑在游戏原生码里）。列表行是后续课题。
- 回调签名对照实证：`OnApplicationStart()`（GGBH）、
  `OnSceneWasLoaded(int,string)`（Fatury）、`g.timer.Frame(Action,int,bool)`、
  `WorldMapEventMgr.AddGridEvent(Vector2Int,int,DataObjectData,bool,bool)`。
- C# 5 语法（老 csc）。改 `ModMain.cs` → 重新双击 `build.bat`。
- build.bat 已加 `chcp 65001`（UTF-8），中文输出/文件名不再乱码。
