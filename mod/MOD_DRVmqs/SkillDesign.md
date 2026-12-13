# YunLan【武技/灵技】系统 — 设计文档（随想法迭代）

> 版本线：v0.1（v7.3.0 起）· 状态：**进行中**
> 原则：游戏原生弹窗优先、每步最多触发 1 个、融合 UI 自做、数据可持久化。

## 1. 总体模型

```
技能（Skill） = 基础效果 + 词条列表（Affix[]）
  例：远程攻击（基础） + [+10物理] + [+10冰属性] ...

功法碎片（Fragment） = 携带 1 条词条的可消耗道具
  例：【功法碎片】+冰属性10

融合（Fusion） = 技能吞碎片，把碎片词条并进技能词条表
  融合后：远程攻击 +10物理 +10冰属性
```

### 数据结构（v0.1 内存态 + 文件持久化）
```
skill:
  name: 远程攻击
  affixes: ["+10物理"]            # 基础自带，预设
fragments:                          # 预设送几个
  ["【功法碎片】+冰属性10", "【功法碎片】+冰属性10", ...]
```
- 持久化文件：`Mods/YunLan_Skill.json`（无 JSON 库 → 自定义行式格式 `K=V` / `affix=<词>`，读写对称即可）
- 位置：与 `YunLan_Font.txt` 同目录（ModExportData 所在目录）

## 2. 触发流（v0.1 = 第一片）

```
链就绪 → AddGridEvent(当前格, 6, null, false, true) 注册进游戏事件队列（v7.4.0）
  └─ **游戏决定何时触发**（他任务占格/占步则轮不到我们）→ 回调 → 游戏原生弹窗
     （注册失败 → 回落 v7.3.2 手动每步判定）
       ├─ 路线A（首选）UICheckPopup：g.ui.OpenUI<UICheckPopup>(UIType.CheckPopup)
       │     .InitData(标题, 正文, 2按钮, Action=领取, Action=null)
       ├─ 路线B（备选）UICustomDramaDyn(剧情行ID) + SetOptionCall + OpenUI
       └─ 路线C（兜底）UITipItem.AddTip（已验证可用）
            └─ 点击"领取" → GrantAttempt()
                  ├─ v0.1：写状态文件 + AddTip「已获得」+ 探针
                  └─ v0.2：接入真实物品发放 API（等 YunLan_GameApi.txt 定点选型）
```

**每步一任务语义（v7.3.2，用户定义）**：走一步只允许触发一个任务——
触发前检查游戏弹窗占用（`DramaTool.isOpenDrama` ＋ `UIMgr.GetUI` 轮询
10 个任务/文本弹窗类型）：**其他任务弹窗出现 → 本步直接不触发**（不排队、
不补开、无超时强开）；屏幕空闲的后续步骤仍可再触发。判定前等 15 tick
（让同一步的游戏任务先弹出来）。`grantDone`＝本局只发放一次。
（曾实现"排队等空闲再开"，用户澄清为"本步不触发"。）

## 3. 物品发放（已打通，v7.4.1）

- **原生链（软甜废数据反解）**：
  `DramaFunctionTool.OptionsFunction("rewardCount_<rewardID>_<n>", null)`
  → 查 `GameItemReward{rewardID, itemType, item, numMin, numMax, weight, condition}`
  → 物品入包。样本：软甜废 `rewardID=1036953978 → item10001 ×1000`。
- **我们的数据行**（ModExportData.cache `items.GameItemReward`，已加密入库）：
  `rewardID=9730000001 → item10001 ×1`（首测用已知可发的 id，之后换真装备 id）。
- 触发：点击弹窗「领取」→ `TryGrantReward()`（先我们的行、后备选样本行）→
  探针 `grant issued/FAIL`，用户开背包验收。
- 下一步：① dump `g.cache/g.data/g.conf` 定位背包 API 与 Item 表 schema；
  ② 把 `item=10001` 换成"远程攻击+10物理"真装备 id（需 Item 表行定义）；
  ③ 完整剧情链（FortuitousEvent → callDrama → DramaOptions → rewardCount）。
- 分发方式：点击弹窗按钮即发；发完 AddTip 确认 + 状态文件记账。

## 4. 碎片与融合（第三片）

- 碎片发放：预设进 `fragments` 列表（v0.1），获取方式后续按想法接入（走步/事件/商店）。
- **融合 UI（自做，不复用游戏框架）**：
  - 自建 Canvas：技能词条列表（当前） + 碎片池（可选中） + [融合] 按钮
  - 技术沿用本模组黑面板配方（Canvas→CanvasGroup→Image→TextMeshProUGUI，中文字体
    YunLan_Font.txt 四源方案），但布局/交互重新设计（列表、多选、动态词条行）。
  - 融合动作：选中碎片 → 点融合 → 词条从 fragments 移入 skill.affixes → 存盘。
  - 入口：游戏内按键（F2 级）或弹窗按钮打开。

## 5. 探针与文件

| 文件 | 语义 | 轮次 |
|---|---|---|
| `YunLan_GameApi.txt` | 游戏 API dump（弹窗/发奖/事件类签名 + 物品方法扫描） | v7.3.0 首埋 |
| `YunLan_Skill.txt` | 技能系统流程日志（触发/弹窗尝试/领取/融合） | v7.3.0 起 |
| `YunLan_Skill.json`（Mods/） | 技能+碎片持久化状态 | v7.3.0 起 |
| `YunLan_Font.txt` | 字体四源解析（遗留验证） | v7.2.5 起 |

## 6. 分片计划

- [x] 第一片 v0.1（v7.3.0）：走一步 → 游戏原生弹窗 → 领取（tip 级）+ dump 发奖 API
- [ ] 第一片 v0.2：真实装备发放（按 GameApi 选型）+ Item 表数据轨（可选）
- [ ] 第二片：碎片发放进列表（预设几个 + 获取方式待定）
- [ ] 第三片：融合 UI（自做 Canvas）+ 词条并入 + 存盘
