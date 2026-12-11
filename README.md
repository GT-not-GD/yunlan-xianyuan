# 云岚仙缘 · 鬼谷八荒模组工坊

当前项目＝**鬼谷八荒（Tale of Immortal）模组开发**。目标：云岚内容包（NPC／剧情／文案／立绘／配音）。

## 目录

| 路径 | 说明 |
|---|---|
| `mod/MOD_DRVmqs/` | 模组代码工程：`build.bat` 一键编译出 `MOD_DRVmqs.dll`（用法见其 README） |
| `mod/references/` | **参考模组库**：Fatury 框架（已解包）＋ 全部参考模组的解剖笔记与位置索引 |
| `mod/examples/`（本地未提交） | 官方示例模组 `Mod_BCtMGR`／`Mod_BpOnHa`（从游戏解包） |
| `ModProject_DRVmqs/` | 游戏内模组编辑器的工程文件 |
| `demo/` | 单机 demo（早期已完成的里程碑） |
| `tools/` | GitHub 分卷上传脚本 |

## 当前状态

- **位置轨**：已验收（样例模组进游戏列表）
- **管线轨**：v3 编译工具链就绪（`mod/MOD_DRVmqs/build.bat`），待本机实测
- **内容轨**：参考模组解剖完成，走 **DLL 运行时注入** 路线（绕开加密数据表），见 `mod/references/README.md`

## 历史

早期 AI 跑团提示词包（`rules.md`、`LOCATIONS*`、`NPCS.md` 等）已删除，需要时从 git 历史找回。
