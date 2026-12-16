# YBY mod dll 回退脚本（放弃修③ round-19/19b）

用户决定（2026-12-04）：Find 竞态错误实际很少出现，**放弃修③**。
本包把游戏内的 `MOD_Y83Nsc.dll` 一键回退到修③之前实际运行的版本。

## 回退后状态

- dll ＝ 整合包自带 **seven** 构造：原版 ＋ 副本破图 Framing 切除 ＋ soleID `Yc6DCu`
- SHA-256：`bb50232db78745ec5f8a5d3fbdc312fedfae0655c4b770dfeb41890ac15f81d4`
- **无** Find 竞态补丁（已放弃）；修①（萧炎 ReplaceSprite）、修②（Fatury）不受影响，保持已修状态。

## 文件清单

| 文件 | 说明 |
|---|---|
| `revert.ps1` | 回退脚本（纯 ASCII，CRLF） |
| `MOD_Y83Nsc.dll` | 回退目标：seven 原版 |
| `SHA256.txt` | 上述文件哈希 |
| `README.md` | 本说明 |

## 用法

1. 下载 `MOD_Y83Nsc_revert.zip` 并解压（不要经任何文本模式工具中转）。
2. 在解压目录打开 PowerShell 执行：
   ```powershell
   .\revert.ps1
   ```
   被拦执行策略时：
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\revert.ps1
   ```
   游戏装在别处时加 `-GameDir "你的 TaleofImmortal 目录"`。

## 脚本行为

1. 校验自带 dll 哈希（必须是 seven `bb50232db78745ec…`，不符即停）。
2. 在 `ModExportData` 下按文件名 `MOD_Y83Nsc.dll` 递归定位（多份则全部处理并逐份列出）。
3. 当前已是 seven → 跳过，什么都不动。
4. 否则先备份为 `MOD_Y83Nsc.dll.before-revert.bak`（已存在则保留），再覆盖为 seven，装完复检哈希。

**动过的游戏文件**：仅各 `ModExportData\...\ModCode\dll\MOD_Y83Nsc.dll`（＋新增的 `.before-revert.bak` 备份）。

## 验收

完全重启游戏 → `Player.log` 应出现：

```
[YBY] WORKSHOP_READY ... root=...\ModAssets\YaoBingYun
```

不再出现 `WORKSHOP_INIT_FAILED: Native mod root not found`；YBY 立绘/机缘照旧；Find 竞态报错按决定不修。
