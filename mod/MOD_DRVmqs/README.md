# 云岚仙缘 · 零编辑器模组管线（v6＝软甜废仿制测试包）

不打开模组编辑器，纯脚本产出可被游戏识别的模组包。

## 用法（三步）

1. 双击 `build.bat`（首次会问游戏目录，之后记住）
2. 看到 `[DONE] mod package ready (version v6)` 即成功
3. **开游戏前**：把 `ModExportData\2815019297 软甜废` 整个文件夹**挪出**（比如挪到桌面，
   测完再挪回来）——v6 借用了它的 cache，同 ID 并存会让列表混淆
4. 开游戏 → 本地模组里认准**右侧目录显示 `Mod_DRVmqs` 的那一行**（行名会显示
   "2815019297 软甜废"，因为借用它的身份证）→ 打勾 → 进大世界**走两步**
5. 验收：右下角出现 `云岚仙缘 · 移动事件触发 v6`；或退出后查探针文件

## v6 包结构（仿软甜废：实测唯一能跑代码的模组）

```
Mod_DRVmqs\
  ModExportData.cache          ← 软甜废的身份证（20,734B，已知能过校验）
  ModCode\dll\MOD_oeEtAh.dll   ← 单一 DLL，文件名与该身份证一致
  package_stamp.txt            ← build 时间戳（"built v6"）
```

无 ModMain.xml（软甜废也没有）。

## 运行后验收（探针写两处，有一处即可）

| 文件 | 含义 |
|---|---|
| `YunLan_TypeCreated.txt` | loader 实例化了哪个命名空间（内容＝它用的 key，带 v6） |
| `YunLan_Init_Probe.txt` | `Init()` 是否真的跑了 |
| `YunLan_GridEvent.txt` | 大世界格子事件是否放下去了（软甜废同款 AddGridEvent） |
| `YunLan_Move_Event.txt` | **移动事件是否触发**（本测试的最终验收） |
| `GGBH_MOD_LOAD_COMPLETE.txt` | 加载链源头是否活着（0 字节属正常） |
| `package_stamp.txt` | 本次 build 时间戳（证明包是新的） |

两处位置：`Tale of Immortal\MelonLoader\` 和 `Mod_DRVmqs\ModCode\dll\`。

全都没有 → 打开游戏启动时的黑色 MelonLoader 控制台窗口截图（报错都在那里）。

## 改代码

编辑 `ModMain.cs` → 重新双击 `build.bat`。命名空间主入口＝`MOD_oeEtAh`，
另有 `oeEtAh`/`MOD_DRVmqs`/`Mod_DRVmqs` 三个 key 兜底。C# 5 语法（老 csc）。
