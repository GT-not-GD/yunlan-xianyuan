# YunLan【武技/灵技】系统 — 设计文档（随想法迭代）

> 版本线：v0.1（v7.3.0 起）· v0.2（v7.6.0 起）＝原生参悟接入 · **v0.3（v7.7.0 起）＝自做【融合词条】UI** · 状态：**进行中**
> 原则：游戏原生系统优先、自创数据不偷游戏、代码纯 ASCII（中文只进 cache/文档）。
> **第三片复活**（2026-12-15 用户三答）：原生参悟一换一 ≠ 融合 → 回退自做 UI；
> 直接引用 GuiUI.dll（大鬼框架，随包 ModCode\dll 附带）、**碎片作消耗媒介**、入口＝技能面板按钮。

## 1. 总体模型（v0.2）

```
技能（973000101 云岚·飞剑） = 基础效果（三表行） + 词条列表（游戏原生 prefix 系统）
  基础效果 = battleSkillAttack / battleSkillBase / battleMissile 行（自写）
  数值参数 = battleSkillValue 行 &973000101_dmg/range/cd/mpCost&（value1..10）
  词条     = conf.battleSkillPrefixValue 行（skillType=1, skillID=973000101，自写）

参悟（原生，不自做 UI）：
  修炼/升级面板 btnRealize → UIMartialRealize 弹窗 → 重掷词条（品质/锁定/回溯全原生）
  消耗：其他技能 = 悟心砂/炼神璃（按境界，原生不变）
        我们的技能 = 【心法碎片】×10（Harmony 换行介入）
  词条生效：前缀 prefixKey → 自己的加成值行（973000121-124）
        → D 层 RewriteValuesFromPrefixes 烙进 4 条参数值行
        → 描述占位符与战斗字段（&key& 引用）同源生效
```

### 数据结构（v0.2）
```
prefix rows (battleSkillPrefixValue, 自写):
  973000201 锋锐  prefixKey=&973000101_w_fengrui  desc=prefix_desc973000201
  973000202 远射  prefixKey=&973000101_w_range    desc=prefix_desc973000202
  973000203 疾手  prefixKey=&973000101_w_cd       desc=prefix_desc973000203
  973000204 蓄灵  prefixKey=&973000101_w_mp       desc=prefix_desc973000204
bonus value rows (battleSkillValue, 自写):
  973000121..124 = 各词条加成梯子 value1..10
param value rows (battleSkillValue, 自写 v7.5.5 起):
  973000111 dmg=100 +Σ锋锐 / 112 range=1000 +Σ远射 / 113 cd=500 -Σ疾手 / 114 mpCost=0 -Σ蓄灵
  （底值常量固定在代码里 → D 层可重复执行、幂等）
道具：
  ItemProps 973000004 心法碎片（type=5 className=502 icon=wuxinsha，纯消耗品，不卖不掉）
  LocalText item_name/desc973000004 + prefix_desc973000201..204（自写中文，cache 内）
持久化：词条实例随游戏存档（MartialData.GetPrefixs）；值行是运行时注入，读档后由
  UIMartialInfo.InitData / 参悟 后缀重算（第二批补全局加载钩子）。
```

## 2. 词条设计

品质走原生 PrefixLevel 表（全局权重9000/800/200/0/0/0，不动）；极品封顶走原生参悟参数。

| # | 词条 | 效果（value1..10 梯子） | 生效路线 |
|---|---|---|---|
| 1 | 锋锐 | 物理伤害 +2..+20 点 | D 层值行 111 |
| 2 | 远射 | 射程 +50..+500 点 | D 层值行 112 |
| 3 | 疾手 | 冷却 -25..-250 毫秒 | D 层值行 113（下限 0） |
| 4 | 蓄灵 | 内力消耗 -1..-10 点 | D 层值行 114（下限 0；当前基值 0，等 mpCost 上调后生效） |
| 5 | 破甲 | 攻击概率削物抗 | **第二批**：需 dump 原生 BattleEffect typeID 语义后克隆效果行 |
| 6 | 冰锐 | 攻击概率冻结 | 同上 |

另：原生通用池（skillType=1, skillID=0 的 5 条「对X伤害提升%」行）无需注入，按原生规则可被抽到。

## 3. 参悟接入（v7.6.0 已实现）

```
链路（成员名来自参考程序集，逻辑体运行时探针验证）：
  UIMartialTrain.btnRealize / UIMartialUpGrade.btnRealize
    → UIMartialRealize（InitData(actionMartialData) / OnRealizeClick /
       UpdateRealizeResult / UpdateUI 消耗槽 goCostRoot）
    → UnitActionMartialRealize(actionMartialData)
       ctor → OnCreate（解析 martialData + 境界消耗行 realizeCostItem）
       → CostItem()（真扣）；isCostItem = 可扣标志

介入点（全部门禁 baseID==973000101，他技能零改动）：
  P1 构造/OnCreate 后缀 + CostItem 前缀 = RealizeCostSwap：
     克隆原境界行 → 改 item=973000004, num=10 → 回写 realizeCostItem + isCostItem=true
     （克隆避免污染共享行；CostItem 前缀保证扣之前已换）
  P2 PrefixAutoDraw：学习时若 GetPrefixs() 为空 →
     RandomPrefixs(1, 973000101, 1, 1, seed) → SetPrefixsID(martialData, int[])
     （先试 number 数组、空则试 id 数组，双保险）
  P3 TryRefBattleFields：phycicalDmg/shotCD/range 改为 &973000101_*& 引用
     （原生 BattleSkillBase 就是这个写法，战斗与描述读同一值行）
  P4 D 层：学习后 / UpdateRealizeResult 后 / UIMartialInfo.InitData 后
     → RewriteValuesFromPrefixes 重写 4 条参数值行（幂等）
  P5 探针：realize ui/click/CostItem/cost swap/confSample/prefix draw/value rewrite
```

## 4. 触发流与发放（v7.4.1 打通，不变）

- 原生链：`DramaFunctionTool.OptionsFunction("rewardCount_<rewardID>_<n>")`
  → `GameItemReward` → 入包；行在 `ModExportData.cache items.GameItemReward`。
- 学习：`MartialTool.CreateSkillData(973000101, 1)` → AddProps → 背包技能书
  （973000003 云岚·武技秘籍）→ 使用学会。
- v7.6.0 起学习时额外 `GrantFragments(pd, 100)` 发心法碎片×100（参悟测试用）。

## 5. 探针清单（读 MelonLoader\YunLan.txt / YunLan_Skill.txt）

- `realize hooks installed=N`（预期 7：ctor/OnCreate/CostItem/click/result/ui/info）
- `inject2 battleSkillPrefixValue OK` ×4、`confHasId itemProps[973000004]=True`
- `prefix draw ... after=N`（0 → 看 RandomPrefixs/SetPrefixsID 报错，第二批接）
- `realize cost swap ... item=973000004 num=10`、`realize CostItem ran: item=973000004 ...`
- `value rewrite learn/realize/info: ours=M dmg+X ...`
- `confSample battleSkillPrefixValue/PrefixLevel/PrefixName/RealizeCost`（原生样例行，
  校准第二批字段语义）
- `ref fields: phycicalDmg=&973000101_dmg ...`（若仍是字面量 = 字段非 string，战斗不生效只显示）

## 6. 第二批（待探针数据）

- [ ] 破甲/冰锐：dump 原生 skillEffect（如 3101 typeID=3028）语义 → 自写 BattleEffect 行
- [ ] battleSkillPrefixName 词条名层（表无 AddItem，需摸清 index 关联再注入）
- [ ] 读档全局重算钩子（现在靠信息面板/参悟触发）
- [ ] 遗忘返还心法碎片（UnitActionMartialDel.rewardTrainProps 结构待探）
- [ ] 蓄灵生效前提：mpCost 基值上调（数值决策待用户拍板）
- [ ] 原生通用 5 条是否真的能被我们抽到（prefix draw 日志确认）

## 7. 第三片：自做【融合词条】UI（v0.3，v7.7.0 落码）

**用户三答（2026-12-15）**：框架＝直接引用 GuiUI.dll（编译 /r＋随包附带）；
融合规则＝碎片作为消耗媒介（否定"追加碎片词条"，也否定两词条合一 v1）；入口＝技能面板按钮（否定 F2）。

### 机制（v1 规则 A）
- 入口：`UIMartialInfo.InitData` 后缀里给 baseID==973000101 的面板右上注入【融合】按钮
  （`GuiBaseUI.CreateUI.NewButton` ＋ 自绘 Text 标签）。
- 窗口：`CreateUI.NewCanvas(5000)` ＋ 自绘黑面板；词条行＝可点按钮（选中高亮），
  底部显示碎片持有 / 消耗说明 / [融合] [关闭]；文案走 `YunLanFusionText.txt`（数据文件）。
- 融合：选中一条词条 → 消耗【心法碎片】×10（`set_propsCount` 扣减，失败回滚）→
  原生 `MartialData.SetPrefixLevel(index, level+1)`（域 1..6，**随存档持久化**）→
  `RewriteValuesFromPrefixes` 重烙数值 → 面板 `UpdateUI` 刷新。
- 数值梯子：词条等级 L 时列 i 取 `value(min(i+L,10))` —— **L=1 与旧版完全一致**（向后兼容）。
- 两词条合一（原方案 B）：无原生"移除词条"API（Jaye stub 仅 SetPrefixID/SetPrefixLevel），
  押后 v2 需先做移除调研。

### GuiUI 集成要点
- `GuiUI.dll`（52224 B）随仓放 `YunLan-mod/GuiUI.dll`；build.bat finddll 首查脚本目录、
  `addreq` 编译引用；部署时 copy 进包 `ModCode\dll\`（与 YunLanXianYuan.dll 同目录 =
  LoadFrom 上下文自动解析；ML 直载通道同理）。
- 运行时**勿在 Init 触碰 GuiUI 类型**（开 UI 时全 mod 已载），调用点均在 try/catch 内
  防 TypeLoadException；`CreateUI.InitFont()` 在首开窗口前防御性调用。
- GuiUI 自身的 ModMain.Init（Harmony 补丁）仅当游戏 loader 把它当独立包加载时才运行；
  我们只用其静态控件工厂。
