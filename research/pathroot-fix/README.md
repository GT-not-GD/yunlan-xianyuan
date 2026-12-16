# 包级根修交付（function-collection v1.2.00 自包含版）

## 解决什么

老方案（ModAssets-fix / sigma-v1.9-config）把配置复制到**游戏根**
`<game>\ModAssets\`，因为合并包内 `MOD_nOeGHb` / `MOD_V8F5sl` 仍用原模组 id：

```
GetConfFilePath(file) = Path.Combine(g.mod.GetModPathRoot(<原id>), "ModAssets", file)
```

合并后包只注册 soleID `Addk05`，原 id 查不到 → 根路径退化成游戏根 →
被迫往游戏根搬文件。本交付把两个 dll 的 id 原地重映射为 `Addk05`
（等长 US 字符串替换，每处仅 6 字节差异），`GetConfFilePath` 从此落在
**包内** `ModAssets\`——与立绘整合 seven 版 `Y83Nsc→Yc6DCu` 同一手法，
该手法已在用户实机验证（`WORKSHOP_READY root=…包内\ModAssets\YaoBingYun`）。

**目标达成：整个包放进 `ModExportData` 即可运行，不需要移动任何文件。**

## 交付物

| 物件 | 说明 | SHA-256 |
|---|---|---|
| `merged-mod/功能整合/function-collection.zip` | v1.2.00 自包含包（5,534,359B） | `8c576ed0e6667469e96e825d61bfe9d14d1292a1a94c5e8bedc99b0293b4c92f` |
| `root-cleanup.zip` | 游戏根旧副本清理脚本（`cleanup-root-modassets.ps1` 打包在内） | 见 `SHA256.txt` |

包内 4 个变更条目（其余 113 条目与 v1.2.0 `f7f287cd…` 逐字节相同）：

| 文件 | 变更 | SHA-256 |
|---|---|---|
| `ModCode/dll/MOD_nOeGHb.dll` | 传功 NRE 守卫（`8d997eb8…`）＋ `nOeGHb→Addk05` | `304360ae4762f53c7862294cd7eb6a6c1b33d0e37b747980d723c6aadc541239`（100,864B） |
| `ModCode/dll/MOD_V8F5sl.dll` | `V8F5sl→Addk05` | `ebe7aecc1c141229cce3069b587aeb0c9ab86ca985c967c3b62400c6c8fc9115`（66,560B） |
| `ModAssets/BasisGrowthExp.json` | 升级 sigma v1.9（exp 归 0） | `e7c17cfdadc023d9873ad712bb57a5cd32093fd888c0e5a22e69e868e94df0ac`（12,554B） |
| `ModExportData.cache` | `projectData.ver`：`v1.2.0 九模整合版` → `v1.2.00`；`projectData.name` → `【功能】功能整合v1.2.00`（面板名称带版本号）；其余字段逐字节不动 | 构建时打印 |

构建：`research/build_function_selfcontained.py`（串 `patch_transferexp.py`
＋`patch_pathroot.py`），自验证全过：zip CRC、条目清单与顺序、非变更条目
逐字节比对、变更条目哈希、cache 只有 ver 变化、两 dll 的
`GetConfFilePath` 解析结果＝`Addk05`。

## 安装

1. 完全关闭游戏。
2. 解压 `function-collection.zip`，把其中 `【整合】功能v1.2.00` 文件夹放进
   游戏 `ModExportData\`（已装旧版时直接覆盖同名文件夹；顶层文件夹名与现用
   名称一致，不会产生第二份）。
3. （清理旧落位）解压 `root-cleanup.zip`，在解压目录执行：

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\cleanup-root-modassets.ps1
   ```

   脚本先校验包内新 dll/配置的哈希（包没装新会拒绝执行），再删除游戏根
   `ModAssets\` 中内容已知的 3 个 json 及其 `.bak` 备份；其他模组的文件只
   列出、绝不动。
4. 完全重启游戏，按验收清单回测。

## 验收

- 日志无 `DirectoryNotFoundException`（ModAssets 配置类）、无新增 NRE；
- `X` 成长面板、传功面板改数量确认、神通 `Y` 入口正常（Y 施放按计划另行测试）；
- 模组列表/详情版本显示 **v1.2.00**（与文件夹名一致）；
- 基础功法升级经验需求为 0（v1.9 配置现从包内读取）；
- `<game>\ModAssets\` 下不再有本包的 json（仅清理脚本列出的其他文件可能残留）。

## 与旧脚本的关系（勿再运行）

- `research/ModAssets-fix/install.ps1` —— 已被取代；重跑会往游戏根写回废弃副本。
- `research/sigma-v1.9-config/install.ps1` —— v1.9 配置已并入包内；重跑同上。
- 手动往游戏根 `ModAssets\` 放文件 —— 不再需要，任何一侧都不应再放。

## 状态（诚实说明）

- 传功 NRE 守卫、配置落位、v1.9 配置本身：已在此前多轮实机日志验证。
- sole-id 重映射（`nOeGHb/V8F5sl→Addk05`）与 cache 版本号：**构建级自检全过、
  与已实机验证的立绘 seven 版同构，但尚未在本包上完成实机回测**——装完按
  上面验收清单跑一轮日志确认。
