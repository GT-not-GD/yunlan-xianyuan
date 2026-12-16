# 升级「去绿色」技能仍灰色 — 逆向记录与观察清单

> 状态：**逆向已完成，等待玩家实机观察后定罪出补丁**。
> 日期：2026-12-04。涉及包：`function-collection` v1.2.00（`MOD_nOeGHb.dll` 100,864B `304360ae…239`）。

## 玩家观察（实机，最新一版）

1. 点击升级按钮（品质方向，文案「升级到绿色」）→ **成功弹窗出现**「技能升级到绿色」（`confirmTexts`）→ 点确定。
2. **道经验被扣了**（水之道经验——技能修炼攒的升级货币）。
3. **技能仍是灰色**；关面板重开、重进游戏后**依旧灰色**。
4. 没有弹「技能已达当前境界最高品质」（境界门槛未触发）。
5. 没有弹「出现了一些异常, 请重试」（数据层返回失败的分支未走）。
6. 玩家猜想（待验证）：主角还在练气期，升级出的绿色技能可能被「不能装备超过当前境界」的规则**静默拦下**。

→ 三件事同时成立：**成功路径走完 + 扣费发生 + 数据没变化（或没落地）**。

## 代码链路（已全部实读，dnfile/dncil 逆向）

```
UIMartialUpgrade 页「升级」按钮 (rid417 CreateBtnUpgrade → btnUpgrade)
  → MartialActionUpgrade.ProceedWithTextInfo (rid125)
      检查门 CheckCondition (rid123)：
        天数(AutoDayNotTip) / 经验「经验值不足…」/ 灵石(10001)不足
        CheckCustomCondition (rid326)：品阶==玩家境界 && 期数==6
          → 弹「技能已达当前境界最高品质」2.5s 并 return false（本次未触发）
      → 文本框，双选项：
         选项0 品质+1（b__1: grade → Min(10,grade+1)，期数不变）
         选项1 期数+1（b__2: level → Min(6,level+1)，品质不变）
  → <UpgradeMartial>b__0 (rid530)：
      SetType → CheckCondition(再过一次门)
      → **先 CloseUI(TextInfo)** → dataMgr.UpgradeMartial (rid295)
         NewMartial (rid330)：
           newobj RandomGetRewardData(baseID) + 两个 int 实参
           （IL 实参顺序 = ldarg.3, ldarg.2 → **(期数, 品阶)**）
           → RewardTool.GetReward → GetRewardPropsData
         → 迁移词条(valuesStr/词条属性/词条ID前缀/前缀等级/词条经验)
         → UnitActionMartialUnequip + UnitActionMartialDel 删旧
         → UnitActionMartialEquip 装新（按 GetIndex）
         → 返回新对象
      false → PopConfirm「出现了一些异常, 请重试」（未出现）
      true  → uiMartialTrain.martialData = 新 + action.UpdateMartialData(新)
  → <ProceedWithTextInfo>b__1 (rid473)：
      func() 成功 → PostProcess() → PopConfirm(成功文案) ← 玩家看到的弹窗
        **PostProcess (rid128) = 扣费处**：
          ReduceExp(ExpCost)  ← 道经验，链到 ReduceBasisExp → 水之道经验 ✓
          CostPropItem(10001, MoneyCost) 灵石
          AddResidueDay(DayCost) 天数
        成功弹窗的确认回调 = 闭包 b__3 = RefreshUI(名称,0)（点确定才重画）
```

要点：

- **扣费点找到了**：`PostProcess` 在弹成功窗**之前**执行 —— 解释「扣了但没生效」。
- 成功文案 `confirmTexts[i]` = `String.Format('技能升级到{0}', 绿色)`，**弹窗前静态算好**，不代表品阶真的变了。
- **整条链零配置依赖**：`MartialGrowthDataMgr.UpgradeMartial` 不读任何 ModExcel/ModAssets 配置；
  包内 `ModExcel/MartialGrowthExp.json`、`ModExcel/SkillMartialExp.json` 与旧 v1.2.0 **逐字节相同**
  → **v1.9 配置合并、pathroot 根修与本 bug 无关**（可结案方向）。
- 品阶表（`.cctor` rid389）：`gradeNames=['灰色','绿色','蓝色','紫色','橙色','红色']`，1~6；
  同一初始化器含境界名（炼气…登仙）；`CheckCustomCondition` 直接拿**技能品阶与玩家境界**数值比较。

## 三个嫌疑（待玩家观察定罪）

| # | 假设 | 预测的实机表现 |
|---|------|----------------|
| S1 | `RandomGetRewardData` **两 int 实参对调**（期望(品阶,期数)，实际(期数,品阶)） | 颜色不变，但**期数偷涨**（技能是一期→升后二期）；若掷表钳制期≤6则无变化 |
| S2 | `RewardTool.GetReward` 掷属性时**根本不认品阶参数**（按基础表默认品阶1） | 新技能**从头到尾一模一样**：颜色、期数、词条全不变（等于克隆替换，白扣经验） |
| S3 | **境界限制静默拦截**（玩家猜想）：新技能=绿色档 > 主角练气档，创建/装备层拒绝落地 | 同 S2「一模一样」；与「不能装备超过练气期的东西」一致 |

S2 与 S3 实机表现相同，靠「期数/词条有没有任何变化」区分 S1；靠主角境界与装备状态进一步区分 S2/S3。

## 待玩家回答（玩一阵子后）

- [ ] 升级成功后，技能描述里**期数（第X期）或词条有没有任何一点变化**？（定 S1 vs S2/S3）
- [ ] 主角**当前境界**、该技能升之前**颜色/期数**、是否**装备中**？（定 S2 vs S3）

## 定罪后的补丁路径

- S1 → 实参归位（对调 ldarg.3/ldarg.2 顺序，或显式传 `Math.Min(10,grade+1)`/level）。
- S2 → `GetReward` 后显式 `set_grade(目标品阶)`（字段级显式赋值）。
- S3 → 创建/装备路径绕过境界钳制，或按境界截断目标品阶并如实提示。
- 备选：插桩版——升级瞬间 `PopTip` 打出 `旧品阶→目标品阶/旧期→新期/装备索引`，一次点击见真相。

## 关联

- 扣费/门检查文案全部在 dll 内嵌字符串（LocalText/ModAssets json 无）。
- `Research` 工具：`netmeta.py`、`il_dump.py`（本档案用 inline dnfile/dncil dump，无新增脚本）。
- Latest-58 判读（路径修复 PASS、VideoPortraits 老错误）见会话记录与 `pathroot-fix/README.md`。
