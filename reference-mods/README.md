# 参考模组库

鬼谷八荒模组的全部参考件：位置索引 ＋ 解剖结论。**内容轨的路线＝DLL 注入**，依据全在这里。

## 一、清单与位置

| 参考件 | 内容 | 位置 |
|---|---|---|
| **Fatury 框架** | 框架 DLL ＋ YAML 资产系统 | 本文件夹：原包 `2814703549 Fatury.zip`（1.7 MB）＋ 解包 `Fatury/` |
| **软甜废**（成品模组） | 纯 DLL ＋ 猫猫甜歌配音 ＋ 界面 AB，无数据表 | 本文件夹：`软甜废分卷/2815019297__________.zip.part1~11`（244 MB，11 卷） |
| **3DM 张三全配音** | 纯数据模组：文案表 ＋ Fatury 音频资产，零 DLL | 本文件夹：`3dm张三分卷/3dmmods_…zip.part1~3`（53 MB，3 卷） |
| **官方示例** | `Mod_BpOnHa`（DLC 配置＋文本）、`Mod_BCtMGR`（UI 替换） | 曾存本地 `mod/examples/`（已清理，可从游戏 zip 重新解包） |

> 原始分卷已全部归档在本文件夹（`git mv` 归位，未改动内容）；分卷合并方法：`cat 软甜废分卷/2815019297__________.zip.part* > 软甜废.zip`。

## 二、Fatury 框架（核心参考）

`Fatury.dll`（95 KB，managed 可反编译）＋ `YamlDotNet.dll`。双入口：`FaturyMain`（MelonMod）＋ `Fatury.ModMain`（游戏模组入口）。

- **资源钩子**：Harmony 打 `ResMgr`（`ResLoadPatch`／`ResLoadAsyncPatch`／`ResLateLoadPatch`）＋ 11 类 `Prefetch`（立绘、NPC、怪物、图集、音效、贴图、战斗特效……）→ 模组资源直接顶替游戏资源加载。
- **YAML 资产系统**：根 `asset.yml`（`EditMode`／`ShuangxiuType`）＋ 每资产描述（`audioParam`／`videoparam`／`Sprite`／`file`／`anchoredposition`…，`LoadFromYaml`）。`image.dat` 有专用解密（`Imgs.DecryptImgs`）。
- **`Fatury.Casino` 指令系统**（剧情命令分发器 `JcK.Dispatcher`）：
  `AddFeature`／`DelFeature`／`SetAge`／`ChangeAge`／`ChangeLife`／`MoveToPlayer`／`MoveToPos`／`ChangeSex`／`ChangeCharacterIn/Out1/Out2`／`ReplaceCharacter`／`ChangeName`／`ChangeFirstNameFromPlayer`／`ChangeDress`／`Die`／`AddRelation`／`ClearNpc`
  → **云岚玩法需要的 NPC 操控（移动、关系、变化、生死、改名、换装）全部现成**。
- **UI 工具**：`fwy.NewCanvas/NewImage/NewRawImage/NewText/NewButton`；加载界面补丁、帮助页、龙模型显示。
- **播放脚本**：视频、动态立绘、帧动画、物品浮动、落叶特效。
- **杂项**：`MD91` 编解码／SHA/HMAC（自家资产用；**不是**数据表加密）、`GetFaturyHome` 路径、文件读写。

## 三、软甜废（成品，验证了框架路线）

- `ModCode/dll/MOD_oeEtAh.dll`（18 KB）：**复制 Fatury 的代码**（`CreateUI`←`fwy`、`OpenHelpMe`／`SetDragonModel`←`Fv`，方法名一致）＋ 登录界面社区按钮 ＋ 教程示例代码。
- 内容＝`Assets/Sounds/`（BGM＋台词 wav，文件名带 mod id 前缀）＋ `ModAssets/`（`rtfimage.ab`／`rtfui.ab`／网页）。
- **零数据表**；`ModExportData.cache`（20 KB）仍是 `1b8bg` 加密。
- 调用面（反汇编所得，可直接抄）：`DramaTool.OpenDrama`＋`DramaData`＋`UICustomDramaDyn`（自定义对话选项）、`WorldBattleMgr.IntoBattle`＋`MonstData`、`WorldMapEventMgr.AddGridEvent`、`UITipItem.AddTip`／`UIMgr.OpenUI`、`AssetBundle.LoadFromFile(模组根/ModAssets/…)`、`SoundsMgr.PlayEffect`、`GameTool.LS(键)` 读文本表。

## 四、3DM 张三全配音（数据模组范本）

- 结构：`ModExportData.cache` ＋ `ModExcel/patch_开场/{LocalText,RoleLogLocal}.json`（密文）＋ `ModAssets/Fatury/{wav,vox .dat,…}` ＋ 每资产 `asset.yml`。
- 安装＝整个 `Mod_e6hVLj/` 拷进游戏 `ModExportData\`。
- 证明：**文案改动走 LocalText 覆盖**、**配音走 Fatury 音频管线**。

## 五、加密现状（数据表路线，后备）

- 文件结构＝**21 字节明文头**（`1b8bg-/%ePe]P[-/921CG`）＋ 每模组固定的后续密钥流；同模组文件密钥流一致。
- 明文格式已确认＝**纯 JSON 数组、全字符串值、CRLF、2 空格缩进**（原版样例：`配置修改教程/配置（只读）Json格式/`）。
- loader **无条件先解密**：直接喂明文会在 `position 0` 报错（已实测）。
- 密钥流未能完全重建 → 数据表路线挂起；**内容一律走 DLL 路线**（软甜废已验证）。
