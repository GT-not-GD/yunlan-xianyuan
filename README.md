# 云岚仙缘 · 鬼谷八荒模组工坊

当前项目＝**鬼谷八荒（Tale of Immortal）模组开发**。目标：云岚内容包（NPC／剧情／文案／立绘／配音）。

## 最新立绘整合包

[下载与安装说明：立绘整合](merged-mod/立绘整合/README.md)

包含菱幽、达令、温清璇、萧炎、动态立绘、姚冰云、黑白双子，以及八荒乳业指定目录中的三套立绘。Windows 可使用下载脚本单独下载，不必下载整个仓库。**这是实验版，尚未游戏实测**；安装前请备份存档，停用重叠原模组和旧整合包。

## 独立功能整合包

[下载与安装说明：功能整合](merged-mod/功能整合/README.md)

包含大地图操作优化、小地图任意传送、宗门自由存取灵石和大妖兽随时打；**与立绘整合是两个独立的包**。此包及两包共同启用均尚未游戏实测。

## 目录

| 路径 | 说明 |
|---|---|
| `YunLan-mod/` | **我们的模组工程**：`build.bat` 一键编译打包（用法见其 README）；最新发布 zip 也在其中 |
| `ItemPicker-mod/` | **独立工具模组「道具提取」**（v1.5.4）：全道具浏览 UI（搜索＋点击入包），入口＝角色面板嵌入式按钮（复刻 MUSI 更衣位、随面板显隐），F9 备用；纯游戏通道，与 YunLan-mod 完全分开 |
| `merged-mod/` | **立绘整合和功能整合**：两个独立实验包，下载、安装及兼容性说明见目录内 README |
| `reference-mods/` | **参考模组库（别人的）**：Fatury 框架（已解包）＋ 参考模组分卷与解剖笔记（见其 README） |
| `research/` | cache 加密破解与研究工具：`cache_crypto.py`（`d\|e <src> <dst>` 加解密）、`cache-crack.md`（完整破解文档）、il2cpp 逆向笔记与各暴力破解工具 |
| `cache-crack.md` | 快速版破解笔记（速查）；完整版在 `research/cache-crack.md`，两份并存 |

## 当前状态（v7.5.5）

- **自创技能线**：点书弹窗「领取」→ 领悟**自创**技能 `973000101`「云岚·飞剑」→ 装备武技槽 → 平A 放飞剑。技能三表（Attack/Base/Missile）数据**全部自写**（不复用游戏原版 id）；模型／图标／音效等**资源**引用游戏资源名。
- **注入机制**（v7.5.2 打通、v7.5.3 补全）：三表行经 DLL 运行时反射注入——missile 18 参全成；attack/base 走**两-pass ctor**＋`CoerceArg` 参数强制转换（兜底运行时 `className` 参数与 `Il2CppStringArray`）。cache 只承载 `LocalText` 与 `ItemProps` 白名单。
- **管线轨**：`YunLan-mod/build.bat` 一键编译＋打包 `ModExportData`；cache 加密已破解（21B 头＋23B 滚动加法），自有身份 cache（ns=YunLan），不再借样例身份证。
- **面板数值（v7.5.5）**：技能数值＝`BattleSkillValue` 参数表（key=`&973000101_*`，四行 dmg/range/cd/mpCost 已运行时注入）＋ desc `&id_字段&` 实时占位符；cache 2054 B。
- **待实测**：v7.5.5 诊断口令＝`valueProbe post-inject: rows 4/4` → `inject battleSkillAttack/base OK`×2 → `learn: CreateSkillData(973000101,1) ok` → `learn ok added=N`。
- **内容轨**：参考模组解剖完成，走 **DLL 运行时注入** 路线（绕开加密数据表），见 `reference-mods/README.md`。

## 历史

早期 AI 跑团提示词包（`rules.md`、`LOCATIONS*`、`NPCS.md` 等）已删除，需要时从 git 历史找回。
