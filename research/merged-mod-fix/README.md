# 立绘整合 RTF.dll 闪退修复

> **备注（2026-12-16）**：本目录的 `RTF.dll`（补丁版）已由作者并入 `merged-mod/立绘整合` 包内，游戏内以整合包内的 dll 为准；本目录保留修复说明与安装脚本存档。

修复 `merged-mod/立绘整合`（six-mods 六合包）内 `RTF.dll` 导致的闪退：

```
IndexOutOfRangeException: Index was outside the bounds of the array.
  at RTF.AddFeaturePatch.Prefix [0x00232]
```

## 根因（已定罪）

- 模块 MVID `d86a7752-82cb-45c5-9175-8d2423e56b91` 与整合包内
  `立绘整合/ModCode/dll/RTF.dll` 完全一致（＝软甜废《动态立绘》的 DLL）。
- `AddFeaturePatch.Prefix` 的 switch 最后一个分支 `ChangeCharacterIn`
  读取 `values[4]`，而触发时传入的参数行不足 5 个 → 越界。
- 该异常被方法内的 catch 捕获后执行 `rethrow`（IL 偏移 0x232 正是
  rethrow 所在字节），重新抛出后无人处理 → 游戏闪退。

## 修复方式（3 字节、原位替换）

把 catch 处理器的

```
pop; rethrow        26 FE 1A
```

改为

```
pop; ldc.i4.0; ret  26 16 2A
```

效果：switch 内发生的任何异常（越界、空引用等）改为静默返回 `false`
（跳过原方法、该行命令不生效），**不再抛出、不再闪退**；
所有正常执行路径的指令一字未动，MVID 不变，文件大小不变（22528 字节）。

## 安装（二选一）

### 方式 A：直接替换文件

1. 备份游戏目录里的原文件：
   `ModExportData\立绘整合\ModCode\dll\RTF.dll`
2. 用本目录的 `RTF.dll` 覆盖它。
3. 完全重启游戏。

### 方式 B：原地打补丁（只改 2 字节）

在本目录打开 PowerShell 执行（路径按实际游戏目录改）：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\patch_rtf.ps1 -DllPath "C:\All\Games\Tale-of-Immortal_v1.2.113.259\TaleofImmortal\ModExportData\立绘整合\ModCode\dll\RTF.dll"
```

脚本会先校验文件大小与原始字节（不符即拒绝写入），首次执行自动留
`.orig` 备份，已打过补丁时重复执行会提示 Already patched。

## 校验

| 项 | 原版 | 修复后 |
|---|---|---|
| 大小 | 22528 字节 | 22528 字节 |
| 偏移 0x48D | `26 FE 1A` | `26 16 2A` |
| SHA-256 | `aa22b6956cc3d003557ca1a60c6ff7e3e255c75f21be4e514951e5554b1e1320` | `136e670bad459f276fa011ca47dfb8fdc0e91b5136cc64e915f303dd1eede2c9` |

## 说明

- 触发闪退的那条 `ChangeCharacterIn` 命令行在整合包数据文件中未找到
  （应为数据侧缺参的行）。修复后该行会被静默跳过（原样必闪退），
  其余剧情与 RTF 功能不受影响。
- 若以后拿到原始剧情行数据，可另行修数据（补齐第 5 个参数）让该行生效。
