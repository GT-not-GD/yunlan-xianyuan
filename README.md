# 云岚仙缘 · 鬼谷八荒模组工坊

当前项目＝**鬼谷八荒（Tale of Immortal）模组开发**。目标：云岚内容包（NPC／剧情／文案／立绘／配音）。

## 目录

| 路径 | 说明 |
|---|---|
| `mod/MOD_DRVmqs/` | 模组代码工程：`build.bat` 一键编译出 `MOD_DRVmqs.dll`（用法见其 README） |
| `mod/references/` | **参考模组库**：Fatury 框架（已解包）＋ 全部参考模组的解剖笔记与位置索引 |
| `mod/examples/`（本地未提交） | 官方示例模组 `Mod_BCtMGR`／`Mod_BpOnHa`（从游戏解包） |
| `ModProject_DRVmqs/` | 游戏内模组编辑器的工程文件 |


## 当前状态

- **位置轨**：已验收（样例模组进游戏列表）
- **管线轨**：免编辑器路线就绪——`mod/MOD_DRVmqs/build.bat` 一键编译＋打包进 `ModExportData\【大世界移动事件】云岚仙缘`；**cache 加密已破解**（research/cache_crypto.py，21B 头＋23B 滚动加法），自有身份 cache 已重建（ns=YunLan、536B，不再借样例身份证）。实测第一轮：列表行 ✓ 出现（cache 线闭环）；弹窗 ✗ → 诊断＝双通道让位问题，v7.2.4 修正（GameDriving 证实才让位）＋三探针，待第二轮实测
- **内容轨**：参考模组解剖完成，走 **DLL 运行时注入** 路线（绕开加密数据表），见 `mod/references/README.md`

## 历史

早期 AI 跑团提示词包（`rules.md`、`LOCATIONS*`、`NPCS.md` 等）已删除，需要时从 git 历史找回。
