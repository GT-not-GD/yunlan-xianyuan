# research 索引

按用途分组的研究笔记与工具。**文件保持平铺**——部分脚本内含硬编码路径
（如 `ks_fat.bin`），移动会失效。

## cache 加密与破解

- `cache-crack.md` — 完整破解文档（快速速查版在仓库根 `cache-crack.md`，两份并存）
- `cache_crypto.py` — 加解密：`d|e <src> <dst>`
- `mod_pack.py` — 离线 `ModExportData.cache` 打包（等价 `toi mod pack`）
- `save_pack.py` — 存档（CacheData）解包／打包
- `netmeta.py` — .NET 元数据快速遍历、按名找方法、dump IL
- `ks_fat.bin` / `ks_fat.known` — 已知密流样本与标注
- `our_cache/` — 自制 cache 样例
- 暴力破解尝试（历史记录，全部 no-hit）：`gf2_stream.py`、`gf2_stream2.py`、
  `z3_stream.py`、`z3_stream2.py`、`z3_stream3.py`、`lcg_brute.c`、`mt_brute.c`、
  `rand_brute.c`、`rand_brute2.c`、`xs128_brute.c`、`v6_fingerprint.c`

## il2cpp 逆向

- `il2cpp-crack.md` — 静态破解进展笔记
- `il_dump.py` — Assembly-CSharp 方法／IL dumper（dnfile + dncil）

## 整合包构建（merged-mod）

- `merge_six.py` — 六源立绘整合构建（说明见 `merged-mod/立绘整合/README.md`）
- `merge_xiaoyan.py` — 四角色包构建
- `merge_qiling.py` + `verify_qiling_merge.py` — 三角色（菱幽／达令／温清璇）合并与校验
- `merge_rtf_entry.cs` — RTF 入口接线补丁（Mono.Cecil）
- `compat/` — 构建输入 dll（`MOD_wD3QSa.dll`、`RTF.dll`）
- 构建文档：`three-mod-merge.md`（三角色，历史）、`xiaoyan-merge.md`（四角色，历史）、
  `sprite-atlas-investigation.md`（温清璇捏人标识）

## 修复档案指向（备注）

> **2026-12-16**：`YBY-fix/MOD_Y83Nsc.dll`（round-18b 最终版）与
> `merged-mod-fix/RTF.dll`（闪退补丁版）已由作者合并进
> `merged-mod/立绘整合` 包内。**游戏运行以整合包内的 dll 为准**；
> `YBY-fix/`、`merged-mod-fix/` 仅保留修复文档与历史存档。
