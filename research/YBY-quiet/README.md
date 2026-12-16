# YBY 日志降噪版（round-21 quiet build）

用户决定（2026-12-04）：Find 竞态修复已放弃（回退见 `../YBY-revert/`）；
YBY 日志当年为调试加得过多（一次会话 ~95 行），现在没问题了，**降噪**。

## 构造

- 基底＝整合包 seven（`bb50232db78745ec5f8a5d3fbdc312fedfae0655c4b770dfeb41890ac15f81d4`），**Find 行为与回退后完全一致（无补丁）**。
- 99 个日志调用点中**静音 58 个调试 Msg**：`call MelonLogger.Msg`（5 字节）
  原地替换为 `pop; nop×4`（5 字节）——参数拼接照常执行后直接弹栈，
  **栈效应/指令偏移/EH/分支全部不变**，除不打印外行为逐指令等价。
- **保留 41 个**：全部 Warning(13)/Error(20) ＋ 8 条里程碑 Msg。

## 保留的里程碑（会话中仍会出现）

```
[YBY] NATIVE_PORTRAIT_READY ...
[YBY] DAMAGE_SETTINGS_READY ...
[YBY] CHARACTER_LOCK_READY ...
[YBY] RESOURCE_RECOVERY_READY ...
[YBY] BATTLE_ASSETS_READY
[YBY] WORKSHOP_READY id=... root=...ModAssets\YaoBingYun
[YBY] WORKSHOP_SESSION_CLOSED id=Y83Nsc
（Ctrl+F8 保存伤害设置时）[YBY] DAMAGE_SETTINGS_SAVED 已保存，下一场战斗生效。
```

## 静音的调试行（示例，共58 处）

`PROFILE_ATTR`/`PROFILE_AUDIT_*`（单次审计 40+ 行）、`NPC_LOADOUT_AUDIT`、
`SKILL_AUDIO_PRELOADED`、`NATIVE_PORTRAIT_PREFLIGHT_PASS/ON/ANIMATION/PLAYBACK`、
`NPC_RESOURCE_*`、`NPC_RELOADED`、`NPC_CREATED`、`SKILL_ICON_FIT`、
战斗类 `LING_CAST/NATIVE_HIT/PHOENIX_ECHO/CRYSTAL_VORTEX_BEGIN/SEAL_*`、
`NPC_SAVE`、`BATTLE_STATE`、`DOMAIN_DELTA`、`GOD_TALENTS_READY` 等。

**错误与警告一律保留**（`WORKSHOP_INIT_FAILED`、`NATIVE_PORTRAIT_FAILED`、
`Duplicate session ignored` 等出问题时照常打印）。

## 验证（机器全绿）

- 419 个方法逐一反汇编对照：除 58 个静音点（`call`→`pop+nop*4`）外
  指令/操作数/EH 完全一致；
- diff 仅 174 字节（58×3），全部落在静音窗口内；
- 文件 176,128 字节不变；Framing 入口 `ret`、soleID `Yc6DCu` 完好；
- 8 条里程碑字符串逐一确认仍被保留。

## 文件清单

| 文件 | 说明 |
|---|---|
| `MOD_Y83Nsc.dll` | 降噪版（`40ae851b9e1ccbd6…`） |
| `install.ps1` | 安装脚本（纯 ASCII，CRLF） |
| `SHA256.txt` | 哈希 |
| `README.md` | 本说明 |

## 安装

1. 下载 `MOD_Y83Nsc_quiet.zip` 解压（不要经文本模式工具中转）。
2. PowerShell 执行 `.\install.ps1`（被拦时
   `powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1`）。
   脚本按文件名定位游戏内 `MOD_Y83Nsc.dll`，备份为 `.before-quiet.bak`
   后覆盖，多份拷贝逐份处理。
3. **完全重启游戏**。

## 验收

`Player.log` 中 YBY 只剩里程碑行（约 8 行/会话，之前 ~95 行）；
`WORKSHOP_READY root=...ModAssets\YaoBingYun` 照常；出错时警告/错误照常。
要回到啰嗦原版：跑 `../YBY-revert/` 的 `revert.ps1`。

**动过的游戏文件**：仅 `ModExportData\...\ModCode\dll\MOD_Y83Nsc.dll`
（＋新增 `.before-quiet.bak` 备份）。
