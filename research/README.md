# research 索引

按用途分组的研究笔记、工具与修复档案。**文件保持平铺**——部分脚本内含
硬编码路径，移动会失效（`YBY-fix/`、`merged-mod-fix/` 两个档案目录除外）。

## cache 加密与破解

- `cache-crack.md` — 完整破解文档（快速速查版在仓库根 `cache-crack.md`，两份并存）
- `cache_crypto.py` — 加解密：`d|e <src> <dst>`
- `mod_pack.py` — 离线 `ModExportData.cache` 打包（等价 `toi mod pack`）
- `save_pack.py` — 存档（CacheData）解包／打包
- `our_cache/` — 自制 cache 样例（校验加解密与打包用）

已确认结论：加密＝21B 头（validationKey 字符 XOR 3）＋23B 滚动加法 body。
历史上的密流暴力尝试（`*_brute.c`、`gf2_stream*`、`z3_stream*`、`ks_fat.*`）
全部 no-hit，已随结论落定移除；过程记录见 `cache-crack.md` 与 `il2cpp-crack.md`。

## il2cpp 逆向

- `il2cpp-crack.md` — 静态破解进展笔记
- `il_dump.py` — Assembly-CSharp 方法／IL dumper（dnfile + dncil）
- `netmeta.py` — .NET 元数据快速遍历、按名找方法、dump IL

## 整合包构建（merged-mod）

当前发布：`merged-mod/立绘整合`（portrait-collection，含姚冰云与黑白双子）、
`merged-mod/功能整合`（function-collection，v1.2.00 自包含功能包）；说明见各自 README。

- `merge_six.py` — 六源立绘整合构建（现发布名 portrait-collection）
- `merge_yao.py` + `merge_yao_entry.cs` — 并入姚冰云的立绘整合构建
- `merge_twins.py` — 并入黑白双子与 RTF 修复的立绘整合构建
- `merge_function.py` + `merge_function_entry.cs` — 独立功能整合（四源）构建
- `patch_pathroot.py` — 包级根修：`GetModPathRoot` sole-id 等长原地重映射（`nOeGHb/V8F5sl→Addk05`）
- `build_function_selfcontained.py` — function-collection v1.2.00 自包含重建（传功守卫＋根修＋v1.9 配置＋cache ver，全量自检）
- `merge_xiaoyan.py` — 四角色包构建（历史）
- `merge_qiling.py` + `verify_qiling_merge.py` — 三角色（菱幽／达令／温清璇）合并与校验（历史）
- `merge_rtf_entry.cs` — RTF 入口接线补丁（Mono.Cecil）
- `compat/` — 构建输入 dll：根＝六源输入，`eight/`、`seven/`、`function/` 为各版本增量输入
- 构建文档：`three-mod-merge.md`（三角色，历史）、`xiaoyan-merge.md`（四角色，历史）、
  `sprite-atlas-investigation.md`（温清璇捏人标识）

## 修复档案（dll 已并入整合包）

> **2026-12-16**：`research/YBY-fix/MOD_Y83Nsc.dll`（round-18b 最终版）与
> `research/merged-mod-fix/RTF.dll`（闪退补丁版）已由作者合并进
> `merged-mod/立绘整合` 包内（整合包对相同基础 DLL 另做了资源根路径调整）。
> **游戏运行以整合包内的 dll 为准**；这两个目录仅保留修复文档、补丁脚本与历史存档。

- `YBY-fix/` — YBY（仙逆-姚冰云）round1-18b 全记录：`README.md`＋最终 dll＋原版备份
- `merged-mod-fix/` — RTF 闪退修复：根因说明＋补丁 dll＋`patch_rtf.ps1`
- `ReplaceSprite-fix/` — 萧炎 dll（MOD_wD3QSa）`OnOpenUI` NRE 修复：根因说明＋补丁 dll＋`MOD_wD3QSa.zip`＋`install.ps1`（哈希校验安装）
- `Fatury-fix/` — Fatury 模组双修复（Latest-47）：12 个 `asset.yml` 声明错位修正（`yml-fix/`）＋ dll 4 字典交叉错位 4 字节补丁（`Fatury.dll`）＋`Fatury-fix.zip`＋`install.ps1`
  （`compat/` 与 `compat/seven/` 的同名构建输入已同步打好补丁）
- `pathroot-fix/` — 包级根修交付（function-collection v1.2.00 自包含）：根因说明＋安装/验收步骤＋游戏根清理脚本 `cleanup-root-modassets.ps1`（打包于 `root-cleanup.zip`）＋`SHA256.txt`；**取代** `ModAssets-fix/` 与 `sigma-v1.9-config/` 的游戏根落位方案
- `upgrade-grade-bug.md` — 升级「去绿色」技能仍灰色：全链路逆向＋扣费点＋三嫌疑＋待玩家观察清单（进行中）
