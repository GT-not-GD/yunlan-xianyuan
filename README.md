# 云岚仙缘 · 鬼谷八荒模组工坊

当前项目＝**鬼谷八荒（Tale of Immortal）模组开发**。目标：云岚内容包（NPC／剧情／文案／立绘／配音）。

## 最新立绘整合包

[下载与安装说明：立绘整合](merged-mod/立绘整合/README.md)

包含菱幽、达令、温清璇、萧炎、动态立绘，以及八荒乳业指定目录中的三套立绘。Windows 可使用下载脚本单独下载，不必下载整个仓库。**这是实验版，尚未游戏实测**；安装前请备份存档，停用重叠原模组和旧整合包。

## 目录

| 路径 | 说明 |
|---|---|
| `merged-mod/` | **最新立绘与器灵整合包**：下载、安装及兼容性说明见目录内 README（已内置 YBY 与 RTF 修复 dll） |
| `research/YBY-fix/` | **YBY（仙逆-姚冰云）修复档案**：round1-18b 全记录与最终 dll；dll 已并入立绘整合，以包内为准 |
| `research/merged-mod-fix/` | **立绘整合 RTF.dll 闪退修复档案**：根因、补丁与安装说明；dll 已并入立绘整合，以包内为准 |
| `reference-mods/` | **参考模组库（别人的）**：Fatury 框架（已解包）＋ 参考模组分卷与解剖笔记（见其 README） |
| `research/` | 研究工具与笔记（cache 加密破解、il2cpp 逆向、整合包构建）：索引见 `research/README.md` |
| `cache-crack.md` | 快速版破解笔记（速查）；完整版在 `research/cache-crack.md`，两份并存 |

## 当前状态

- **主交付**＝`merged-mod/立绘整合`（实验版）：六源立绘整合，已内置 YBY（仙逆-姚冰云）dll 与 RTF 闪退修复 dll；下载安装见其 README。
- **YBY**：round-18b 全验收通过（立绘、对话、先天机缘三条正确），修复档案在 `research/YBY-fix/`。
- **RTF 闪退**：`AddFeaturePatch.Prefix` 越界 rethrow 已修为静默跳过，档案在 `research/merged-mod-fix/`。
- **已放弃并删除**：`YunLan-mod/`（v7.x 自创技能线工程）、`ItemPicker-mod/`（道具提取工具）——需要时从 git 历史找回。

## 历史

早期 AI 跑团提示词包（`rules.md`、`LOCATIONS*`、`NPCS.md` 等）已删除，需要时从 git 历史找回。
