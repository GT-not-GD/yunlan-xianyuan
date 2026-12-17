# 【功能】模组全量功能审计（按代码，非按作者描述）

> 审计日期：2026-12-17。范围：main（HEAD `7b717579`）上 `reference-mods/【功能】` 全部 21 个模组 ＋
> `merged-mod/功能整合/function-collection.zip`（v1.2.00 九模包）。
> 已排除：`自动追踪武灵技(仅玩家)`、`剧情文本大修2.0`（均已被作者/用户从 main 删除）。
>
> **方法**：解包 → `ModExportData.cache` 解密（`research/cache_crypto.py`）→ ModExcel 表清单与内容 →
> `ModCode/dll/*.dll` 静态分析（dnfile 0.18：TypeDef/方法名、Harmony 补丁类、#US 中文串）→
> 表级 **id/值交集检测**（与九模包对比）。作者描述仅作参考，结论以代码与数据为准。
>
> 技术附注：`excelEncrypt=true` 模组的 ModExcel 也是 cache 同套加密（1b8bg 头，可直接用
> `cache_crypto.py d` 解）；多个表为 **JSONC**（带 `//` 注释与尾逗号），严格 json 解析会失败，需容错解析。

---

## 一、已合并进【整合】功能v1.2.00 的九模（包内代码核验）

| # | 来源 | 代码形态 | 代码证实的功能 |
|---:|---|---|---|
| 1 | Addk1k-大地图操作优化合集 | `MOD_Addk05.dll`，无 Harmony，生命周期钩子 | `EdgeScrolling` 边缘滚动；`NextNearestPath/UpdatePathUI` 按 R 切任务并显示路径；右键+R 最近未完成任务；`ReportTasks` 长按 R 批量提交普通任务；中键对准任务目的地 |
| 2 | 含羞草-小地图任意传送 | `MOD_a2OmCa.dll`，Harmony，`OnOpenMinMap` | 小地图双击图标传送（城镇/宗门/NPC/材料点全支持，`clickPoint/doNPC`） |
| 3 | 含羞草-宗门自由存取灵石 | `MOD_hdUSic.dll`，Harmony，`CreateUI` 注入 | 宗门灵石存取按钮（`UISchoolLibrary/UISchoolMainLobby`）、藏经阁秘籍一键全拿 |
| 4 | 大妖兽随时打 (sigma) | `MOD_t9Gylm.dll`，Harmony，`initDataMap` | 大妖兽刷新再现（世界数据重置） |
| 5 | 太阳球-我是老板 | `MOD_TaiYangQiu.dll`（Dotfuscator 混淆） | `MonthlyStatement` 月结：按境界给关系 NPC（父母/子女/兄弟姐妹/妻子/道侣/师傅/徒弟）与宗门弟子（按职位）发突破材料与工资；化神之气配置；NPC 资质提升；json 配置在游戏根 config |
| 6 | 熄灭-告别传统八荒 | **纯数据**（52 excel＋cache 5 表） | 双鱼佩 999、死亡不删档 1 分钟重塑、掉落逐级增加、炼丹产出+、宗门大比/升仙大会/拍卖会周期重调、先天气运全重做（融合逆天改命）、NPC 属性/天骄比例/死亡补充调整、全交互 0 精力消耗（10 张 Role* 表）、双修论道不耗时且道点心得+、炼气死亡留元魂、法宝器灵强化/满好感、天赋盘无条件解锁、生活技能 0 CD、突破属性提高、道号美化、冥妖强化 |
| 7 | sigma-成长型功法体系 v1.9 | `MOD_nOeGHb.dll`，Harmony 大量 UI 补丁 | X 面板「技能成长系统」：经验累积（12 灵根+5 通用）、词条解锁与品质成长（弃参悟）、快速学习、词条库管理、词条替换、功法升级、修炼瓶颈、批量遗忘；资质/道点随经验；配置 `BasisGrowthExp/MartialGrowthExp` |
| 8 | sigma-道法神通 | `MOD_V8F5sl.dll`，Harmony×9 补丁类 | Y 键神通系统：缩地成寸（地图闪现/战斗瞬移）、纵地金光（快速开图）、呼风唤雨、法天象地、袖里乾坤；`ModAStar` 寻路；剧情习得（`DramaFunctionPatch.UnlockSTSkill`）+ 奇遇（`FortuitousEventToolPatch`）；`UIMinMapPatch`、`MapEventBasePatch`、`WorldUnitBasePatch` 等；神通存档（`OnSaveData`） |
| 9 | 更真实的NPC称呼 | `MOD_7NHPzN.dll`，Harmony（极小） | `RoleCall.json` 数据驱动：亲属/师门称呼（祖父、岳父、师公……），仅改称呼不改对话 |

**包级补充**：包内 8 个 dll＝上述 8 个代码源（熄灭纯数据无 dll）；`FortuitousEvent` 冲突按既定决策
（保留大妖兽旧行、排除熄灭重复 24 行、熄灭独有 26 行保留、道法 5 行追加，共 65 行）。

---

## 二、未合并的 13 个模组 — 全功能清单（按代码/数据）

### 1. Thoma-六脉神剑_须弥神功_金虹贯日(指法) — 纯数据（23 excel）
- **指法功法三件套**：武技「六脉神剑」（脉冲真气+召唤神剑+逆脉/通灵/封神光环词条）、绝技「须弥神功」（神罚+言灵引爆）、神通「金虹贯日」（流星+神谕引爆+冷却缩减）
- 词条机制表（BattleSkillPrefixValue/BattleSkillCombine）、特效与弹道（BattleEffect×32、BattleTrail×3）
- 获取途径：大地图走格掉「无极图」→ 兑换秘籍（FortuitousEvent 1 条＋GameItemReward）
- 剧情/文本（DramaDialogue 4、LocalText）
- **性质＝内容模组（新功法），非系统功能**

### 2. kesar-任务完成后自动提交获取奖励 — `MOD_1xLwyr.dll`，Harmony
- 任务列表「提交所有任务」按钮（`OnOpenUI` 注入）
- 事件驱动自动提交：`OnTaskAdd/OnTaskComplete/OnBattleEnd` → 材料类接受即交/战斗结束即交（`SubmitCollectTask`）、清妖兽/救人/杀仇类战斗结束即交（`SubmitOtherTask`）
- 主线保护（v1.0.4 修复误交主线）

### 3. 云-更真实的修仙世界 — 纯数据（3 excel：NpcHeroes/NpcHeroesParn/NpcInitParameters）
- NPC 总数 +50%；各州各境界比例重分配（集中化神以下）
- 天骄生成率与境界比例调整（高阶更多、总量减少）；天骄补充率大幅提高
- 天骄属性随机 80–120% → 100–150%

### 4. 兔娘服务站正式版 — 纯数据＋音频（34 cache 表）
- 城镇新建筑「兔娘服务站」触发（MapPosition/NpcCondition）
- 商城与赠送（GameItemReward 668、GameItemCost 503、ItemProps 77）
- 大型剧情（DramaDialogue 749、DramaOptions 1302、LocalText 2844）、随机奇遇 82
- 副本（Dungeon* 52/52/104/104/63）、战斗技能（BattleAbilityBase 139 等）、任务（TaskBase/Task110 各 9）
- 坐骑 19＋模型 3、气运 3、开局福利（三倍奖励/炼气化龙女）
- **性质＝大型内容包（240MB 主体为音频），不适合并入功能包**

### 5. 心随梦随心-功法效果优化 — 纯数据（2 excel）
- `BattleSkillValue` + `BattleValueScale`：功法效果（伤害/范围/速度/弹道数/持续/词条 CD）随**品质（+5%/档）与境界（+10%/档，最高 2 倍）**缩放
- 删除清风剑吸血/叠盾；关闭绝影剑部分成长；修复词条反向加成 bug

### 6. 执余-NPC智能化 — `MOD_3RHpdZ.dll`，Harmony（51KB）
- 自定义性格（新增性格+参数配置）、个人成长权重 1.5 倍
- 过月最大行动次数/与玩家互动次数可调；**UI 切换触发 NPC 强化**（替代过月处理，打副本掉突破材料，受亲密度/仇恨/境界限制）
- NPC 关系自动生成：夫妻/道侣/师徒/义兄弟/义父母（`结为*` 事件）
- 神魂/领域补全批量更新；配置文件 4 份（性格倾向/交互概率/新增性格等）
- `Goal101/107/110/127`（WorldUnitAIGoal）补丁

### 7. 沐白-炼妖壶及壶妖优化 — 纯数据（35 excel，按功能分子目录）
- 捕捉：满血即可试抓、基础概率 10%（境界压制 60/100%、掉血加成 1.2%/1%）
- 壶妖：持续固定 50s、返祖资质/领悟概率提升、妖神属性（血+400%攻+10%暴+20%移速+20%）、容量/契约随境界最高 99、重伤恢复月数、新壶妖随机属性
- 福源：化形之术概率、修为/境界/化生丹产出概率与数量提升
- 剧情：历练招惹妖兽加「迎击/避开」按钮（DramaDialogue/Options/LocalText）
- 技能文本修正＋威力提升（壶妖技能 14 表；**注意：与怪物共用技能 ID，部分效果会同步到 boss**）

### 8. 灵田秘境 — `MOD_d86I8k.dll`＋NAudio＋29MB interop（Harmony×3 补丁）
- **种田玩法全链路**：城镇/宗门「灵田」建筑入口（`OnOpenSchool/OnOpenTown`）、种植循环
  （`SowSeed/HarvestCrop/GrowFruit/FarmBattle`）、妖兽巢穴掉灵种、灵果道具与效果（28 excel）
- 灵田副本场景（DungeonBase/Room/Scene/Object）
- `Patch_DramaFunction_OptionsFunction`（剧情按钮扩展）、`Patch_SpriteTool_GetSprite`、
  `WorldFactory_CreateEffectSpecialBase`（特效）、音频（NAudio）
- **合并难度最高**（自带 interop 壳＋音频管线）

### 9. 画符必定成功 — 纯数据（1 excel）
- `RuneParameters: writingBasic = 100000`（画符成功率拉满，单参数修改）

### 10. 究极存档修复 — ⚠️ **空壳包**
- zip 内仅 `ModExportData.cache`（items 为空、openCode=0、modNamespace=null）＋预览图＋说明 txt
- **无 ModCode、无 ModExcel——当前形态不实现任何功能**
- 描述声称「整合大鬼 fixSaveData＋Addk1k 存档修复并优化」，但代码不在包里 → 需重新上传完整包或删除

### 11. 自动战斗 — `MOD_PFAutoBattle.dll`，Harmony（53KB）
- 副本自动战斗：双鱼图标开关；自动武技/绝技/身法/神通/领域/仙法；自动丹药/法宝/战符；
  双鱼佩（血<33%）/昊天眼/炼妖壶召唤与吸收；拾取距离 5000；自动走位（九宫格 `GetPointsOnMovingArc`）；
  通关自动前进下一房间；时间流速（`ChangeGameSpeed`）；设置面板 16 项（`SettingData`）；
  蓄力技能适配（`FixXuliLimitTime`，加载即生效——注意对纯手动玩家也有影响）；羽化副本适配

### 12. MUSI-云裳更衣-局内换装 — `MOD_vPvldb.dll`（33MB），Harmony，**需 M框架**
- 局内给 NPC/玩家换立绘与小人；创角界面换衣＋**开档属性编辑**（`CreatorAttribute*` 全套钩子）
- 可视化衣柜面板：分类搜索、按模组查找、收藏夹（`FavoritesStore`）、重复 ID 检测
- M框架立绘适配（`FrameworkClient`）；小人单独更换；缩略图/视频立绘缓存（`ThumbnailCache*` 大套）
- 内存预算策略（`CacheMemoryBudget`）、诊断导出、教程
- **性质＝换装系统（性能优化卖点）；与立绘类模组域相邻**

### 13. MUSI-八荒同行-NPC组队系统 — `MOD_GwWr75.dll`（53MB），Harmony，**需 M框架**
- 组队：NPC 面板入队（好感>120/亲友/灵石招募）、U 面板管理、队友大地图小人/立绘实时显示
  （`WorldMapTeamPresenter`＋NPC 世界状态缓存）
- 战斗：副本多人参战、安全倒地结算、阵位重置、集火/合击（`TeamComboStrike*`）、战斗统计
- 队形/阵型、队友标记、心情系统（`TeamMood*`）、天赋系统（`TeamTalent*`，灵石洗点）
- 队友剧情事件包系统（内置+外部文本包、冷却/历史 `TeamEvent*`）、队伍日志/季度志、驻扎、巡逻、任务点交互
- 坐骑商店 9 坐骑（ItemHorse 9＋模型 3）；八荒人影（地图 NPC 显示）
- ⚠️ **专有许可 `LicenseRef-TeamMod-Proprietary`**（包内 AGENTS.md：反编译/修改/再分发须授权）
  → **合并进整合包＝再分发其代码，法律风险，建议永不合并**

---

## 三、重叠与冲突结论（合并决策依据）

### 🔴 实锤冲突（同表同 id 值不同——后加载者覆盖，功能互相破坏）

| 冲突方 | 表 | 规模 | 说明 |
|---|---|---|---|
| **云 ↔ 包内熄灭** | `NpcHeroes.json` | **30/30 全 id 值不同** | 双方都整体重写基础天骄表 |
| **云 ↔ 包内熄灭** | `NpcInitParameters.json` | **16/16 全 id 值不同** | 双方都重写 NPC 初始化参数 |
| **心随 ↔ 包内熄灭** | `BattleSkillValue.json` | **917 行同 id 全部值不同** | 熄灭逐技能微调 vs 心随按品质境界缩放，二选一或人工合并 |

### 🔴 功能级重复（不同实现、同一目的）

- **kesar 自动提交 ↔ 包内 Addk1k 长按 R 批量提交**：都做「已完成任务一键/自动交」。
  实现不同（事件驱动+按钮 vs 大地图长按），并存时可能双触发；合并需二选一或划定触发边界。

### 🟡 相邻域（不撞表但同领域，观察项）

- **执余 ↔ 包内熄灭/太阳球**：NPC 改造三邻居——执余管行为/关系/强化，熄灭管属性/天骄，太阳球管发材料。
  共享表均为追加型（RoleCreateFeature/RoleLogLocal/BattleSkillAttack id 交集=0），静态无冲突。
- **心随 ↔ 包内 sigma 成长**：都动功法体系，但机制正交（数值缩放 vs 经验成长），仅 BattleSkillValue 与熄灭撞。
- **道法神通（包内）缩地/纵地 ↔ 含羞草传送（包内）**：历史已知相似，README 已声明保留两者。
- **MUSI 云裳 ↔ 立绘类模组**：换装域相邻，与【功能】包无表冲突。

### 🟢 纯追加/独立域（id 交集=0 或无共享表，静态安全）

Thoma、灵田、沐白（drama/奖励均为新 key/新 id）、执余（共享表）、自动战斗（BattleEffect 新负 id）、
MUSI 八荒（Drama/Role 表全追加）、画符（单参数）、兔娘（无共享表）。

### 附加风险备注

- **灵田**：37MB＋音频＋Harmony 贴 DramaFunction/SpriteTool，复杂度最高。
- **MUSI×2**：依赖 M框架；八荒同行另有**专有许可**（见上）。
- **究极存档修复**：空壳，无功能可合并。
- **自动战斗**：加载即改蓄力技能行为（对纯手动玩家有副作用）。

---

## 四、合并建议速查（13 个未合并）

| 模组 | 建议 | 理由 |
|---|---|---|
| 画符必定成功 | ✅ 直接并 | 单参数，零冲突 |
| Thoma 六脉神剑 | ✅ 可并 | 纯追加内容，需确认是否想要该功法 |
| 灵田秘境 | ⚠️ 单独评估 | 追加安全但复杂度最高（音频/interop/3 补丁） |
| 沐白 炼妖壶 | ⚠️ 可并需测 | 纯追加；技能 ID 与 boss 共用（作者已声明） |
| 执余 NPC智能化 | ⚠️ 可并需测 | 表追加安全；与熄灭/太阳球 NPC 域需实机共存验证 |
| kesar 自动提交 | 🔶 与 Addk1k 二选一 | 功能级重复 |
| 云 更真实修仙世界 | 🔴 不可直接并 | 与熄灭 NpcHeroes/NpcInitParameters 全量冲突，需数值裁决 |
| 心随 功法效果优化 | 🔴 不可直接并 | 与熄灭 BattleSkillValue 917 行冲突，需二选一 |
| 自动战斗 | ⚠️ 独立观察 | 无表冲突，但改全局蓄力行为，先单独实测 |
| MUSI 云裳更衣 | 🔶 保持独立 | 大资产+需 M框架，域在立绘侧 |
| MUSI 八荒同行 | ❌ 永不合并 | 240MB 级大件＋专有许可禁止再分发 |
| 兔娘服务站 | ❌ 永不合并 | 240MB 音频内容包，非功能件 |
| 究极存档修复 | ❌ 空壳 | 重新上传或删除 |

---

## 五、审计产物位置

- 解包与分析：`/tmp/feature-audit/`（mods/＝21 模组＋pack、analysis/＝22 份 JSON 事实库、zips/＝原始包）
- 分析器：`/tmp/feature-audit/analyze2.py`（dnfile 类型/方法/#US 中文串＋cache 解密＋表清单）
- 关键工具：`research/cache_crypto.py`（对 ModExcel 同样有效）；JSONC 需容错解析（`//` 注释＋尾逗号）
