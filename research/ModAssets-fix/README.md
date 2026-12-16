# 功能包配置文件落位修复（游戏根 ModAssets）

## 症状（Latest-52，12 个异常，全部来自功能包新模组）

```
DirectoryNotFoundException: ...\TaleofImmortal\ModAssets\MartialGrowthExp.json
  at MOD_nOeGHb.ConfModMartialGrowth.InitConfMartialGrowthExp (OnIntoWorld)
DirectoryNotFoundException: ...\TaleofImmortal\ModAssets\ModConfig.json
  at MOD_V8F5sl.ConfModShenTong.Load (OnIntoWorld)
NullReferenceException at MartialGrowthDataMgr.SaveData / ModShenTongDataMgr.SaveData
NullReferenceException at ShouldOpenShenTongUI / OnOpenUIEnd（神通面板无反应）
```

## 根因

- 这两个模组用 `g.mod.GetModPathRoot("<原模组ID>")` 取模组根目录再拼
  `ModAssets\<文件>`（见包内说明文件）；整合包只注册**包自身**的 id，
  各原模组的 id 查不到 → 根路径退化为**游戏根目录** → 读
  `<game>\ModAssets\...` 找不到文件 → 配置没加载 → 存档/神通 UI 空引用。
- 功能整合 v1.2.0 九模版 README 自述「**尚未游戏实测**」——这是第一个实测暴露的问题。
- 与 YBY/降噪/修①② 无关（Latest-52 中 YBY 0 报错、6 行里程碑正常）。

## 修复方式

把三个被引用的配置文件放进**游戏根** `ModAssets\`（代码要读的就是这个位置）：

| 文件 | 引用者 | 说明 |
|---|---|---|
| `MartialGrowthExp.json` | MOD_nOeGHb 成长型功法 |60 条功法境界经验配置 |
| `BasisGrowthExp.json` | MOD_nOeGHb | 各系资质经验配置 |
| `ModConfig.json` | MOD_V8F5sl 道法神通 | 神通定义（缩地成寸等） |

三个文件逐字节取自 main 官方包 `merged-mod/功能整合/function-collection.zip`
v1.2.0（commit `820beeb9`，pack sha256 `f7f287cda3b12ced…`），JSON 解析校验通过。

## 安装

1. 下载 `ModAssets-fix.zip` 解压。
2. PowerShell 执行 `.\install.ps1`（被拦时
   `powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1`；
   游戏路径不同加 `-GameDir`）。
   脚本：校验源哈希 → 创建 `<game>\ModAssets\` → 有旧文件先备份
   `.before-fix.bak` → 复制 → 复检哈希。
3. **完全重启游戏**。

## 验收

日志中不再出现上述 DirectoryNotFoundException 与 SaveData/ShenTongUI 的
NullReferenceException；`X`（成长功法入口）、`Y`（神通）功能可用。

**动过的游戏文件**：仅新增/覆盖 `<game>\ModAssets\` 下三个 json
（＋可能的 `.before-fix.bak` 备份）。

## 后续（正确的包级修复，未做）

正解是让整合包内各模组的 `GetModPathRoot` 查到包根（把合并 dll 的 id
参数改为包 soleID，或注册映射），这样配置直接从包内 `ModAssets` 读取。
属于 main 上功能整合包的后续工程，本次先用根目录落位把游戏救活。
