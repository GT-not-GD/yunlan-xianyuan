# sigma v1.9 配置合并包（BasisGrowthExp.json）

> **已被 function-collection v1.2.00 取代**：v1.9 配置已直接打进整合包
> `ModAssets/BasisGrowthExp.json`（包级根修后游戏从包内读取，见
> [`../pathroot-fix/`](../pathroot-fix/)）。装 v1.2.00 后**本脚本勿再运行**
> （它写的是游戏根 `ModAssets\`，属于废弃落位）。

## 背景与事实（先说清楚）

你把新版 `reference-mods/【功能】sigma-成长型功法体系v1.9` 传到了 GitHub main。
经逐字节比对，**v1.9 与旧版/功能包的差异只有一处**：

| 文件 | 旧版（功能包、ModAssets-fix 里那份） | sigma v1.9 |
|---|---|---|
| `ModCode/dll/MOD_nOeGHb.dll` | `b4ed9399…3fbb`（100,352B） | **完全相同** `b4ed9399…3fbb` |
| `ModAssets/MartialGrowthExp.json` | `bbabb948…c538` | 完全相同 |
| `ModAssets/BasisGrowthExp.json` | `f1253a48…564de`（12,775B，exp=1000/3000/6000/10000/30000） | **`e7c17cfd…df0ac`（12,554B，70 行中 65 行 exp→0）** |
| 其余（exp.csv、BattleSkillMastery、generate.py 等） | — | 完全相同 |

两个直接结论：

1. **传功弹窗 NRE 不是「旧版 dll」造成的，v1.9 也没修它**——dll 一个字节没变。
   你游戏里已装的 `MOD_nOeGHb-fix` 空值守卫补丁（`8d997eb8…`）继续有效，**保留**。
2. v1.9 真正的新东西 = `BasisGrowthExp.json`（基础功法升级经验需求全部归 0）。
   你游戏 `<game>\ModAssets\BasisGrowthExp.json` 目前是 ModAssets-fix 放进去的**旧版**
   （`f1253a48…`），**本包就是把这一个文件合并成 v1.9 版**。

## 安装

1. 解压 `sigma-v1.9-config.zip` 到任意目录。
2. 在解压目录打开 PowerShell 执行：

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1
   ```

   默认游戏目录 `C:\All\Games\Tale-of-Immortal_v1.2.113.259\TaleofImmortal`，
   不在该路径就加参数：`-GameDir "你的\TaleofImmortal 目录"`。
3. 脚本行为（只动 `ModAssets\BasisGrowthExp.json` 这一个文件）：
   - 当前＝旧版 `f1253a48…` → 备份为 `*.before-v1.9.bak` 后替换为 v1.9；
   - 当前＝v1.9 `e7c17cfd…` → 跳过（已合并）；
   - 其他未知版本（你手改过）→ 警告并跳过，不动你的文件。
4. **完全重启游戏**生效。

## 注意

- **不要重跑旧的 `ModAssets-fix/install.ps1`**：它认的哈希是旧版
  `f1253a48…`，会把 v1.9 配置盖回旧版（回退）。
- 功能包本体（function-collection.zip v1.2.0，main 上 `f7f287cd…`）内的
  sigma 仍是旧配置 + 原版 dll；以后重装功能包后，需要重跑本脚本一次。

## 回滚

删除 `BasisGrowthExp.json`，把 `BasisGrowthExp.json.before-v1.9.bak`
改名回去即可。

## 文件与哈希

见 `SHA256.txt`。v1.9 原包：main
`reference-mods/【功能】sigma-成长型功法体系v1.9/【功能】sigma-成长型功法体系v1.9.zip`
（974,722B，`d821c21d…6997`）。
