# YBY 立绘修复（第一、二轮诊断补丁）

> **备注（2026-12-16）**：本目录的 `MOD_Y83Nsc.dll` 已并入 `merged-mod/立绘整合`，游戏内以整合包内的 dll 为准；本目录保留完整修复记录。

目标：`MOD_Y83Nsc.dll` v0.5.2（Steam 工坊 id＝Y83Nsc，【仙逆】姚冰云·寒凤仙姿）。

症状：装着 YBY 时，对话立绘异常——
- **大世界**：全部变空白（第一轮已修复，用户实测恢复）
- **开局副本**：立绘部件散落/缺失、跑到错误位置（第二轮针对此）

## 第一轮（已验证：大世界恢复）

对 `YaoBingYun.NativePortrait` 的两个方法做原位 IL 替换
（入口基本块换成 `ret` ＋ `nop` 填充；文件大小不变、元数据不动）：

1. `EnsureResources` —— 整个 mod 唯一写入「立绘管线共享结构」的路径：
   - 向共享 `roleDress` 配置表注入 4 行（id 971026300+）
   - 向 `ResMgr.allRes` 注入模板对象（`Game/Portrait/...` 键）
   - 给 `ResMgr.UnloadUnusedAssets` 挂 postfix
2. `ValidateNativeModel` —— 激活期调游戏原生 `PortraitModel.CreateModel` 再销毁

## 第二轮（针对开局副本：装备重建链路）

`NpcResources` 打在共享方法 `WorldUnitBase.CreateAllEquip` / `UpdateConf`
上的三个前/后缀做了原位替换（副本进场＝战斗场景重建单位时才跑这条链，
大世界不跑——正好解释「世界好、副本破」）：

3. `BeforeRebuild`：删掉对 **所有单位** 无条件执行的 `*arg1 = null`
   （3 字节 → nop×3）—— 游戏原版的 ref 参数不再被清空
4. `BeforeConfigRebuild`：入口整体 `ret` —— `UpdateConf` 路径完全还原原版
5. `AfterRebuild`：入口加 `isinst Snapshot` 类型门禁 —— 只有真正拿到
   mod 自己的 Snapshot 才继续，游戏对象一律直接返回（防止把 mod 字段
   写到游戏对象上）

保护单位（姚冰云）的血蓝精重建保留功能仍走 `CreateAllEquip` 路径，不受影响。

## 改动统计

- 全文件相对原版共 **45 字节**差异，文件大小 176128 不变，元数据不动
- 5 个方法入口均已重新解析验证（首指令＝预期、无外部跳入补丁区）

## 安装

1. 关闭游戏。
2. 把
   `TaleofImmortal\ModExportData\【仙逆】姚冰云·寒凤仙姿\ModCode\dll\MOD_Y83Nsc.dll`
   改名为 `MOD_Y83Nsc.dll.bak`
   （**结尾不能是 `.dll`**，否则 MelonLoader 会把它当第二个 mod 加载）。
3. 把本文件夹里的 `MOD_Y83Nsc.dll` 拷进该 `dll` 文件夹。
4. 启动游戏，先看大世界对话，再进开局副本看对话。

## 预期结果 / 下一步

- **副本立绘也恢复** → 根因＝装备重建链路的 ref 清空，收官。
- **副本还是破** → 下一轮嫌疑：`YaoSkillUI` 的 `SpriteTool` 钩子、
  `NpcProtection` 的 Allow* 前缀；同时会请你做一次
  「完全移除 YBY 进副本」的对照，确认副本破图确实归 YBY 管。
- **第一轮副作用**：姚冰云自己的对话立绘可能空白（dress 行未注入）。

本文件夹的 `MOD_Y83Nsc.dll.bak` 是未动过的原版。

## 第三轮（对照实验后的精准切口）

对照实验结果：①移除 YBY 新档进副本＝正常；②当前补丁新档进副本＝仍破。
⇒ 结论：YBY 引起、与存档无关、仍有「活」的全局效应。

本轮前把全 dll 每一个 Harmony 钩子逐一反汇编复核（22 个安装器、
全部前/后缀函数）——**全部有门禁**（YBY.profile / body id / 名字 / id 段 /
字典成员），不可能误伤原版单位。唯一还没被门禁的全局效应＝
`NpcIdentity::Register` 向共享 conf 表注入的行：

- `roleCreateFeature`（角色创建特征表）
- `roleEffect`（角色特效表，id 971026200+）
- `localText`（yby_identity_* 文本）

第三轮＝`NpcIdentity::Register` 入口 `ret`（5 字节原位替换）——
只切「注入」；InitAttr 挂钩仍会经 `Ensure` 路径安装，单变量。

判读：
- 副本恢复 ⇒ 凶手＝conf 注入行（下一步定位是哪张表）
- 副本仍破 ⇒ 注入无辜 ⇒ 下一刀全 inert（ModMain::Init＋OnUpdate＋PollRegistration）

累计差异：48 字节，体积不变 176128。

## 第四轮（修复第二轮补丁自身的 IL 错误）

Latest-23.log 抓到真凶——**是第二轮补丁自己写错了**：

```
InvalidProgramException: NpcResources:AfterRebuild ... IL_0009: pop
（CreateAllEquip / UpdateConf 每次执行都抛）
```

错误原因：`brfalse` 会**弹出**它测试的值——`isinst` 的结果被 `brfalse`
消费后栈已空，后面的 `pop` 造成栈下溢，IL 校验失败。

后果链：副本进场 → 游戏重建单位调 `CreateAllEquip`/`UpdateConf`
→ 补丁 postfix 抛异常 → **重建中途被打断** → 装备/服装组装不完整
→ 立绘部件跑位/缺失。大世界不跑这两个方法 → 正常；新档也跑 → 必破。
（与全部症状吻合；第三轮的注入测试也因此无效，已回退。）

第四轮两处修改：
1. `AfterRebuild`：去掉 `pop`，改为 `isinst; brfalse→ret; nop; nop; ret`
   —— 两条路径都空栈到达 ret，校验通过
2. 回退第三轮 `NpcIdentity::Register` 的切断（恢复 conf 注入，单变量）

累计差异回到 45 字节，体积不变 176128。

判读：副本恢复 ⇒ 收官（之后再做姚冰云自身立绘的恢复轮）；
仍破 ⇒ 再按原计划 inert 二分。

## 第五轮（修正第二轮的错误前提，重做第三轮实验）

Latest-24.log 显示 IL 修好后变成 `NullReferenceException`
（仍在 `AfterRebuild`，仍在打断 CreateAllEquip/UpdateConf）。

堆栈给出签名：`AfterRebuild(WorldUnitBase __instance, Snapshot __state)`
—— **`__state` 是前缀捕获的状态、按值传递**，不是 `ref`。我第二轮对它
做 `ldind.ref`（当指针解引用）→ 空引用。

连带修正三个错误认知：
1. 前缀里的 `*arg1 = null` 是 Harmony **正常的状态初始化**（arg1＝mod
   自己的 state 槽，不是游戏的 ref 参数）——第二轮 A 刀前提错误
2. 原版前/后缀本来就有正确的门禁（`state == null → return`、
   `Capture()` 只对保护单位返回非空）——第二轮 B/C 刀前提错误
3. 第三轮的注入测试被异常污染，结论无效

第五轮：
1. **恢复 NpcResources 三件套原版字节**（BeforeRebuild /
   BeforeConfigRebuild / AfterRebuild —— 与原版逐字节一致，验证通过）
2. **重做 Register 切断**（conf 注入测试，这次无异常干扰）

第一轮的两个 cut（EnsureResources / ValidateNativeModel）保留。
累计差异 25 字节（22＋3），体积不变。

判读：
- 副本恢复 ⇒ 凶手＝conf 注入行（定位具体表）
- 仍破 ⇒ 注入无辜 ⇒ 下一刀 inert（ModMain::Init＋OnUpdate＋PollRegistration）

## 第六轮（全 inert：切断总入口）

Latest-25：零异常 ✓（第五轮修复生效），但副本仍破；且日志里
`NPC_CREATED`/`NATIVE_PORTRAIT` 缺失（her 的生成/激活未出现）。
第五轮的判读因此不完整——先做全 inert 把空间切开。

第六轮＝单刀：`ModMain::Init` 入口 `ret`（5 字节）。
Init 是唯一总入口：NativePortrait/BattleBridge/YaoDamageSettings 的
Init、OnUpdate 的 timer 注册全在里面；OnUpdate 不会被拉起
（PollRegistration、PersistentNpc::Tick 全部随之静默）。
dll 照常加载，但零行为。

**验证标志：日志里不应再有 `[YBY] WORKSHOP_READY`（以及其后所有 [YBY] 行）。**

判读：
- 副本恢复 ⇒ 凶手在 Init/OnUpdate 启用的东西里 → 逐半重新启用二分
- 仍破 ⇒ 凶手在 ModMain 之外（静态 cctor / MelonLoader 注册 /
  FixData.dll / 存档）→ 换方向查

累计差异 29 字节，体积不变。

## 第七轮（恢复 Init、切 OnUpdate）

用户确认：第 6 轮的「修复」＝YBY 被关闭（她不进游戏），需要恢复功能。

第七轮：
1. 恢复 `ModMain::Init`（WORKSHOP_READY 等启动日志回归）
2. 切 `ModMain::OnUpdate` 入口 `ret`

效果＝启动时加载（NativePortrait/BattleBridge/YaoDamageSettings 三个
Init＋立绘资源）但每帧任务全停：PollRegistration 不跑（8 组钩子不装、
CHARACTER_LOCK_READY/RESOURCE_RECOVERY_READY 不出现）、
PersistentNpc::Tick 不跑（她不生成，NPC_CREATED 不出现）。

判读：
- 副本仍破 ⇒ 凶手在启动时（三个 Init / 立绘资源加载）→ 第八轮切分
- 副本恢复 ⇒ 凶手在每帧任务（钩子组 / Tick / 她的生成）→ 第八轮切分

累计差异 29 字节，体积不变。

## 第八轮（切 NativePortrait::Init）

第七轮判读：`WORKSHOP_READY` 回归、`CHARACTER_LOCK_READY`/
`NPC_CREATED` 缺失＝切法正确；**仍破 ⇒ 凶手在启动时的三个 Init 里**
（NativePortrait / BattleBridge / YaoDamageSettings）。
结合第 1~5 轮（无 Fatury 也破）⇒ Fatury 不是必要条件。

环境注意：第七轮实测环境＝YBY＋FixData＋Fatury（用户本想关其余
mod，Fatury 仍在）——**从本轮起保持该组合不变**，二分期间不再增减。

第八轮＝切头号嫌疑 `NativePortrait::Init` 入口（1 字节 `17`→`2A`）。
另两个 Init 保留，OnUpdate 维持切断。

**日志标志：`NATIVE_PORTRAIT_READY` 应消失，`WORKSHOP_READY` 应还在。**

判读：
- 副本恢复 ⇒ 凶手＝NativePortrait::Init（内部再二分：资源加载/
  Framing::Init/Animation）
- 仍破 ⇒ 凶手＝BattleBridge::Init 或 YaoDamageSettings::Init → 第九轮

累计差异 30 字节，体积不变。

## 第九轮（恢复 NP::Init、单切 Framing::Init）

第八轮判读：`NATIVE_PORTRAIT_READY` 消失＋副本恢复＝单变量成立
⇒ **根因在 `NativePortrait::Init` 的 4 个动作里**：

1. `Enabled=true` —— 只有 get_Ready/Attach 读，均在被切的 OnUpdate 内，惰性
2. 两个静态字段赋值 —— 惰性
3. `Animation::Init` —— 只存路径字符串，无害
4. **`Framing::Init` —— 把 `BeforeCreate` 前缀打到游戏
   `PortraitModel.CreateTextureInModelData`（所有立绘的贴图创建工厂）**

头号嫌疑＝4（IL2CPP 复杂签名经 Harmony 包装，即使前缀有门禁，
包装器本身可能在副本调用路径上破坏参数）。

第九轮＝恢复 `NP::Init`（`2A`→`17`）、单切 `NativeAvatarFraming::Init`。

**日志标志：`NATIVE_PORTRAIT_READY` 回归。**

判读：
- 副本恢复 ⇒ 凶手坐实＝BeforeCreate 补丁 → 第十轮做精准修复
  （不装该补丁或修门禁），而非整体关闭
- 仍破 ⇒ 凶手＝Enabled/静态字段/Animation::Init → 第十轮再分

累计差异 32 字节，体积不变。

## 第十轮（完整修复候选）

第九轮判读：`NATIVE_PORTRAIT_READY` 回归＋副本恢复＋无新增报错
⇒ **凶手坐实＝`NativeAvatarFraming::Init` 安装的 `BeforeCreate` 补丁**
（目标：游戏 `PortraitModel.CreateTextureInModelData`，所有立绘贴图
创建的必经之路；IL2CPP 复杂签名经 Harmony 包装后，在副本的调用
路径上破坏立绘组装）。

**两个根因至此分离：**
- 世界破图 ＝ `EnsureResources`＋`ValidateNativeModel`（第一轮已切、已验）
- 副本破图 ＝ `BeforeCreate` 补丁（第九轮已切、已验）

第十轮＝**恢复全部功能，只保留这三刀**：
1. `ModMain::OnUpdate` 恢复（钩子、她的生成回来）
2. `NpcIdentity::Register` 恢复（conf 注入、attr 挂钩回来）
3. `NativeAvatarFraming::Init` 保持切断（＝不装 BeforeCreate 补丁）
4. 第一轮两刀保持（EnsureResources / ValidateNativeModel）

**预期日志：** `WORKSHOP_READY`、`NATIVE_PORTRAIT_READY`、
`CHARACTER_LOCK_READY`、`RESOURCE_RECOVERY_READY`、`NPC_CREATED`、
`BATTLE_ASSETS_READY` 全部出现；**无** `NATIVE_AVATAR_FRAMING`
（framing 补丁不再安装）；零 [ERROR]。

**验收：** 她进游戏＋大世界对话立绘正常＋副本对话立绘正常。
若通过 → 收官（再做全模组回归）；若仍破 → 第十一轮拆 OnUpdate/
Register 二选一定位。

累计差异 25 字节，体积不变。

---

## Round 11 — 创建链诊断旁路（2026-01-05）

**背景（Latest-31.log 判读）**：round-10 用户实测「全部正常」，但 9 分钟会话（其中大世界约 3.4 分钟）内
`NPC_CREATED` / `NPC_RELOADED` / `NPC integration` **全部缺席** —— 她仍未生成。全 30 份历史日志中
`[YBY] NPC_CREATED` 仅在 Latest-17/21（原版 dll 时代）出现过 2 次，且日志里
`point=UnityEngine.Vector2Int` 打印的是类型名（坐标从未进过日志）。六个子系统 READY 标志全绿。

**静态分析（本轮完成）**：
- `ModMain::OnUpdate` 守卫（instance 双标志）由 `Init` 置位 ✓，链式调用
  `PollRegistration → NativePortrait::Tick → PersistentNpc::Tick` ✓ 每秒执行。
- `NpcProfile::PollRegistration` 四条件全部依赖**原版数据行**：`skill_name_middle14113` 在 dll 内
  只被读取（get_Item/Clone/ContainsKey，无任何写入）；roleCreateFeature 1720 无 dll 注入点
  （AddItem/set_Item 零调用）→ 条件必过；`Register` 未抛错（无 `Profile registration:` 错误行）→ `Ready=true`。
- `PersistentNpc::Tick` 创建路径前有**四个静默门槛**（失败即 `leave` 直接 ret，零日志）：
  G4 `world.run.isRunning`、G5 战斗中、G6 `NpcProfile.Ready`/G10 `SceneType.map`/G11b/G12
  （四者共用 IL_014e 的同一 `leave` 枢纽）、外加 G8 记录丢失（有日志，保持原样）。

**round-11 补丁＝诊断旁路（6 B，3 处同尺寸改写）**：把三个静默 `leave` 的 PC 相对目标改为
「下一条指令」（`DD 00 00 00 00`，纯落空，栈状态不变、无偏移重算）：
1. `IL_00ad`：绕过 G4（run.isRunning）→ 落到 G5 检查点 `IL_00b2`
2. `IL_00c5`：绕过 G5（战斗中）→ 落到 `IL_00ca`
3. `IL_014e`：绕过 G6/G10/G11b/G12 枢纽 → 落到创建段 `IL_0153`

**判读（二选一必得其一）**：
- 出现 `[YBY] NPC_CREATED ...` → 门槛假设成立，根因＝场景/运行态/Ready 之一，据此定终版策略；
- 出现 `[YBY] NPC integration: <异常>` → 创建在更深一步失败，异常文本直接点名根因；
- 两者皆无 → `OnUpdate`/Tick 根本没跑到（回到 MelonLoader 生命周期问题）。

**验证清单**：round-10 三刀保持（Framing/EnsureResources/ValidateNativeModel＝ret）、
Init/OnUpdate/Register＝原版首指令、三处 `leave` 落空、size 176128、总 diff 6 B。

---

## Round 12 — 恢复 EnsureResources 主体、独留 (d) 后置补丁（2026-01-05）

**Latest-32 判读（round-11 诊断轮）**：
- `NPC_CREATED` ×2（04:07:06 / 04:07:55）——**创建链打通**，她的全套初始化
  （BREAKTHROUGH/GOD_TALENTS/NPC_LEARNED/HEART/MARTIALS/DAO_CAPACITY/PROFILE_AUDIT）全部成功；
- **但不可见**：`NATIVE_PORTRAIT_ON body=971026300` 之后**没有 `NATIVE_PORTRAIT_PREFLIGHT_PASS`、
  没有 `NATIVE_PORTRAIT_ANIMATION_READY`**（原版 Latest-17 两者皆有）——她的地图视觉＝14 部件
  合成立绘，部件行（roleDress 971026300+）在被切的 `EnsureResources` 里 → 合成失败 → unit 在、身体无；
- 会话结束 `NATIVE_PORTRAIT_ORIGINAL_RESTORED body=58108`（立绘被还原成原版身体）；
- Fatury 的 Loading screen＝世界进入/退出窗口（原版 Latest-17 也是在窗口内创建的）→ 创建时机本身无罪；
- `EndSession` 全量清零（0x4000080→Zero）→ G12「已检标记」理论排除，round-10 阻塞者在 G4/G5/G6/G10/G11b 之中。

**round-12 补丁（相对 round-11 共 5 B）**：
1. `EnsureResources` 首指令恢复原版 `call g::get_conf`（2A→28 0E 01 00 0A，5 B 中 4 B 变化）——
   恢复 (a) 14 行 roleDress 注入＋(b) BuildTemplates＋(c) PutResources 贴图注入＋校验循环；
2. `IL_02cd`（(d) `UnloadUnusedAssets` Harmony 后置补丁安装入口，`ldsfld 0x4000044`）首字节→`ret`（1 B）——
   **独留 (d) 关闭**（round-1 切整个 EnsureResources 修好了世界立绘，(d) 是最可疑的世界破图元凶，
   本轮单独隔离验证）。
3. round-11 的三处 `leave` 旁路保持（创建链仍无门槛）；Framing/ValidateNativeModel 两刀保持。

**验证清单**：Init=ldc.i4.1、OnUpdate=ldsfld、Register=ldsfld、Framing=ret、
ValidateNativeModel=ret、EnsureResources 首=call(n=249)、IL_02cd=ret、971026300 注入在、
三旁路在、size 176128、对 round-11 diff 5 B。

**判读**：她可见（PREFLIGHT/ANIMATION 出现）＋世界/副本立绘仍正常 → (d) 定罪、收官候选；
她可见但世界破图回归 → (a/b/c) 亦有毒 → 下轮只恢复 (a) 行注入（或转原生 ModExcel 数据行）。

---

## Round 13 — 闪退修复：补全被「多切」的两段方法体（2026-01-05）

**Latest-33 判读（round-12 闪退）**：日志在 `RESOURCE_RECOVERY_READY` 后戛然而止、无托管异常栈
＝原生/JIT 级崩溃。静态追查发现 **round-1 的切割模式比已知的更深**：

1. **`ValidateNativeModel`**：不只首指令（`newobj`→`ret`），**后续 IL_0011..IL_001D 共 12 B 被清零**
   （方法 try 区从 IL_000F 开始，切口正好破坏 try 入口）——round-12 恢复 `EnsureResources` 后，
   `Activate` 的「校验→重建」分支带着被掏空的 Validate 方法体跑 → 原生 AV。
2. **`EnsureResources`**：不只首 5 B，**`IL_0011..IL_0012`（原始 `brfalse.s`＝conf 空判分支）仍为零字节**
   ——`call get_conf` 压栈后无人消费 → **栈不平衡** → IL2CPP JIT 首跑即崩。
   （round-12 只恢复了首 5 B，漏掉这 2 B。）

**round-13 补丁（对 round-12 ＝16 B）**：
- `ValidateNativeModel` 整段恢复为**与原版逐字节一致**（n=143）；
- `EnsureResources` 除 `IL_02cd`（(d) 切口）外**整段恢复为与原版逐字节一致**（含空判分支）。

**当前全量状态（对原版 dll 总 diff ≈10 B）**：
| 方法 | 状态 |
|---|---|
| NativePortrait::Init / ModMain::OnUpdate / NpcIdentity::Register | 原版 |
| NativePortrait::ValidateNativeModel | **原版（R13 恢复）** |
| NativePortrait::EnsureResources | 原版除 `IL_02cd`＝ret（(d) UnloadUnusedAssets 后置补丁保持关闭） |
| NativeAvatarFraming::Init | 保持切（副本破图修复） |
| PersistentNpc::Tick 三处 `leave` 旁路 | 保持（round-11 创建链） |

**判读**：不闪退＋她可见（PREFLIGHT/ANIMATION 出现）＋世界/副本立绘正常 → (d) 独罪成立，收官候选；
闪退仍在 → 恢复 (d) 整段（回到 round-11 形态）再单独二分。

---

## Round 14 — EnsureResources 世界门控（2026-01-05）

**Latest-35 判读**：用户禁用全部其他模组、只开 YBY **仍闪退** → 模组冲突论排除，
坐实 round-12/13 的 `EnsureResources` 恢复体本身在**启动/菜单期**执行即崩
（Latest-33/34/35 死点一致：`RESOURCE_RECOVERY_READY` 后、首条 `SKILL_AUDIO_PRELOADED` 前；
按窗口逐方法字节排除法，唯一 r11→r13 变量＝Ensure 体，且 MelonLoader 日志无托管异常栈＝原生级崩溃）。

**本轮静态分析两大定论**：
1. **`get_Ready = 0x4000045(模板已建) && !0x4000046 && Enabled`**，`0x4000045` 只由 `BuildTemplates`（Ensure 内）置位
   → **round-10「她不生成」的真凶＝G9 Ready 门槛**（Ensure 被切→模板没建→Ready=false→创建被永久挡）；
   round-11 的四门槛旁路中真正生效的是它。
2. `NativePortrait::Init` 内部会调 `Framing::Init`（被切＝ret，无害）；`BuildTemplates`/`PutResources`
   与 Framing 静态零引用；`Shutdown` 对 allRes 注入有指针守卫清理——均已排除。

**round-14 补丁（对 round-13 ＝9 B，均在 EnsureResources 内）**：
1. `IL_000c`：首检查 `call g::get_conf` → **`call g::get_world`**（5 B 同尺寸替换）——
   世界为 null（菜单/加载期）即走失败路径；
2. `IL_0032`：原 `ldstr+newobj+throw`（11 B）→ **`ret`＋10 nop**——所有守卫失败路径由「抛异常」
   改为**静默返回**（菜单期不再执行 Ensure 主体；三个 brfalse 与一处 brtrue 落空均栈平衡）。
3. 其余＝round-13 状态：行注入/模板/贴图/校验在**进世界后**的首个 `NativePortrait::Tick` 执行
   （同帧先于 `PersistentNpc::Tick` 的 G9 检查 → Ready 及时置位，无死锁）。

**判读**：
- 菜单不崩＋进世界后她可见（PREFLIGHT/ANIMATION 出现）＋世界/副本立绘正常 → 收官候选；
- 菜单不崩但**进世界时**崩 → 崩点在 Ensure 主体（世界期）→ 下轮把行注入/BuildTemplates/PutResources 三段再二分；
- 仍菜单崩 → 门控未生效或崩点不在 Ensure → 回滚 round-11 并取 Unity Player.log 定位。

---

## Round 15 — 门控修正：world≠null → isIntoWorld（2026-01-05）

**Latest-36 判读**：死点与 round-12/13/14 完全一致（菜单期 `RESOURCE_RECOVERY_READY` 后）
→ round-14 门控未生效。原因：**`WorldMgr` 单例在菜单期即非 null**（`PersistentNpc::Tick`
对 world 做 null＋isIntoWorld 双重检查正说明这点），`call g::get_world; brfalse` 挡不住菜单期。

**round-15 补丁（对 round-14 ＝9 B，EnsureResources 内12 B 窗口重排）**：
- `IL_0011..IL_001C` 原 `brfalse.s + call get_conf + callvirt get_roleDress`(12 B)
  → **`callvirt WorldMgr::get_isIntoWorld` + `brfalse.s IL_0032` + `call g::get_conf`**(12 B)：
  菜单/加载期 `isIntoWorld=false` → 静默 `ret`，**Ensure 主体只在进入大世界后执行**；
- 代价：原 roleDress 空判被窗口吞掉（改判 conf，in-world 下 roleDress 恒非空，可接受）；
- 其余＝round-14 状态（IL_000c `call get_world`、IL_0032 `ret` 块、(d) ret、Framing 切、三旁路）。

**判读**：同 round-14 决策树——菜单不崩＋进世界她可见＝收官候选；进世界才崩＝崩点在
Ensure 世界期主体（下轮三段二分）；仍菜单崩＝崩点不在 Ensure，回滚 round-11 并取
`guigubahuang_Data\Player.log`。

---

## Round 16 — 回滚至 round-11 形态 + 取证请求（2026-01-05）

**Latest-37 判读**：isIntoWorld 门控（round-15）生效后死点依旧（`RESOURCE_RECOVERY_READY` 后）。
r11↔r15 全字节 diff＝**仅 Ensure＋Validate 两区**（无意外改动）；`Attach/Activate/Validate`
菜单期不可达；菜单期执行流≈r11——矛盾无法在静态层面解开。两个新事实：
1. **`ModMain extends Object`（非 MelonMod）**：`OnUpdate` 由 `Init` 内 `ldftn` 委托注册进游戏循环，
   **托管异常不经 MelonLoader 记录**（解释日志无异常栈）；
2. **硬崩丢日志缓冲**：`RESOURCE_RECOVERY` 死点可能是**假象**——真实崩溃或在更晚
   （如进世界后 r15 门控放行的 Ensure 主体；r12–r14 则是菜单期即执行）。

**round-16＝回滚**：dll 恢复为 round-11 原样（sha256 与 `7f2d558` 一致）——
游戏可玩、创建链通（旁路在）、她隐形（行注入缺失）；r12–r15 全部保留在 git 历史。

**取证请求（r17 依据）**：
1. `C:\All\Games\Tale-of-Immortal_v1.2.113.259\TaleofImmortal\guigubahuang_Data\Player.log`
   （Unity 侧栈/异常——本轮真正需要的东西）；
2. 闪退发生时机的精确描述：启动后**主菜单就崩**，还是**点击开始/加载存档后**崩？

## Round-17a（二分判决 A：只恢复 Validate）

- **背景**：r12-r15 均在启动期闪退（Player.log 证实＝主菜单前、IL2CPP↔托管交界；ModMain 非 MelonMod 故 ML 日志无栈）。r11↔r15 全字节 diff 仅 3 区：Ensure 门控（11736-11784）、(d) 行注入（12441）、Validate（13376-13393）。
- **静态新证**：`Tick` 守卫链在菜单期可到达 `call EnsureResources`（token 0x06000047）；r14 门＝`get_world!=null`、r15 门＝`get_world.isIntoWorld`（缺 null 保护）——两版门控在菜单期均未拦住主体执行。
- **本版**＝r16 基线（Ensure 切、无行注入）＋ **仅恢复 Validate 原版字节**（13376-13393 ← r15/原版，已验证逐字节一致）。
- **判读**：
  - 闪退 → 真凶＝**Validate**（下一步查其菜单期调用链）；
  - 不闪退 → 真凶＝**Ensure 主体或 (d) 行注入**（下一步 round-17b：r15 ＋ Validate 切回）。

## Round-17a 判决 ＋ Round-18a（r13 减一字节）

- **17a 实测：不闪退** → **Validate 无罪**。
- **全轮字节对齐**（orig/r12/r13/r14/r15/r16 逐一 diff）澄清：
  - 「行注入/(d)」系误标，全部差异实际在 EnsureResources 内：头门（11736-11749）、throw→ret（11774-11784）、**尾 ret@12441**（IL_02C1，`ldsfld 0x44`→`ret`）；
  - **尾 ret@12441 在四个崩溃版（r12-15）全有，两个安全版（orig、r16/17a）全无**；
  - EH 表已查（try=IL_01A9-01E3）：12441 不在 try 内，ret 合法——非 JIT 非法 IL；
  - Tick 三 bypass（44830/44854/44991）＝r11 补丁，安全版也有，非独立凶手。
- **本版＝r13 － 12441 一个字节**：orig ＋ Framing 切 ＋ 三 bypass，Ensure 完全原版（头活、throw 原样、尾 `ldsfld`）。与 r13 唯一差异＝[12441]。
- **判读**：
  - 闪退 → 尾 ret 无罪 → 凶手＝**活头主体在菜单期执行**（下一步：撤销 Tick bypass 恢复原版 try/catch，或找真门控）；
  - 不闪退 → **尾 ret@12441 就是凶手** → 18a 即候选修复，转入验收（可见性＋立绘）。

### Round-18a 实测结果（Latest-38）：不闪退 ✅

- **单字节判决成立**：18a（＝r13－12441）不崩 → **凶手＝Ensure 尾部 IL_02C1 的 `ret`**（原版为 `ldsfld 0x44; brtrue` ＋ Harmony 安装块：`PatchAll` 后置 044=true）。r12-15 的尾 ret 跳过该块 → 启动期崩溃；机制定性＝跳过 Harmony 安装尾块导致后续未补丁路径异常（精确指令级机制未再深挖，经验修复已足够）。
- **Latest-38 功能链**：`NPC_CREATED id=hR9dW9 name=姚冰云` → `NATIVE_PORTRAIT_PREFLIGHT_PASS ×2 (nativeDrawingCount=1)` → `NATIVE_PORTRAIT_ON body=971026300` ✅；随后 `NATIVE_PORTRAIT_ORIGINAL_RESTORED body=58011`（workshop 关闭流程）＋ re-init 循环正常。
- **已知非致命错误**：`CreateLuck` Harmony NRE ×3（补丁内异常被 Harmony 捕获）、`NPC integration` NRE（round-11 起有 catch，日志记录后继续）。
- **待目测验收**：①大地图她完整可见 ②世界/副本立绘正常 ③旧症状（空白/黑块/跑位）不复发。

## Round-18b（撤三 bypass，治 CreateLuck/CreateSkillData NRE）

- **18a 遗留错误（Latest-40，r11/原版均无＝18a 新引入）**：
  1. `CreateLuck` Harmony 补丁 NRE ×3（NPC 创建瞬间，bornLucks=3 对应 3 次）；
  2. `[YBY] NPC integration: MartialTool.CreateSkillData NRE`——`YaoSkillRegistry.Ensure` 调游戏 `CreateSkillData(baseID,grade)` 抛 NRE，`PersistentNpc.Tick` 每 30s 重试刷屏。
- **嫌疑范围**：18a＝orig＋{Framing 切、Tick 三 bypass}；orig 无错 → 凶手必居其二。
- **三 bypass 真身**（Tick RVA 0xcc70，IL_00A4/IL_00BC/IL_0145）：`leave` 目标由原版远跳（0x2F7 等）改为 0＝**强制执行三个本被条件跳过的 call**（`0A0000AB`／`0600008B`／`0A000109`）——r11 为「Ensure 切除后创建链」所加，**活 Ensure 下 Ready 正常置位、大概率已多余**。
- **本版＝orig ＋ 仅 Framing 切**（与 18a 的唯一差异＝三个 bypass 站点）。
- **判读**：错误消失 → bypass 是凶手，18b 转三项目测；错误仍在 → Framing 切是凶手，再切一刀。

## 最终验收（Round-18b，全部通过 ✅）

- **错误清零**：CreateLuck NRE＝0、NPC integration＝0、CreateSkillData＝0（18b 撤三 bypass 后；唯一 ERROR 为无关的 Fatury 重复 mod 警告）。
- **立绘一切正常**（用户实测）；**先天机缘正常**——面板三条神级词条＝寒凤／闭神仙术／道融天地，效果与 dll 内置配置（GOD_TALENTS_READY：water=45 finger=35 attack=50 crit=30 defense=8 talent=100 footSpeed=150）吻合。
- **最终 dll ＝ orig ＋ 仅 Framing 切**（sha256 bc8cad4e…，commit a379a40）：不闪退、她完整可见、世界/副本立绘与对话正常、机缘齐全。
- **排除法总表**：Validate 无罪（17a）；尾 ret@12441＝启动闪退凶手（18a 单字节判决）；Tick 三 bypass（leave 目标改 0 强制三 call）＝CreateLuck/CreateSkillData NRE 凶手（18b 撤除后清零）。
- 验收三件套（①不闪退 ②她完整可见 ③世界＋副本立绘正常）＋对话＋机缘 全过 → 收官。

---

## Round 19 — PersistentNpc.Find 竞态：Collection was modified（2026-12-16）

**症状（Latest-44，49 份日志中出现 1 次）**：

```
[ERROR] [YBY] NPC integration: ... System.InvalidOperationException:
        Collection was modified; enumeration operation may not execute.
  at Dictionary`2+Enumerator[TKey,TValue].MoveNext ()
  at YaoBingYun.PersistentNpc.Find (WorldUnitBase player) [0x000c7]
  at YaoBingYun.PersistentNpc.Tick () [0x000ca]
```

**根因（静态分析）**：`Find` 直查失败后进入一次性扫描——foreach 遍历
`WorldUnitMgr.allUnit`（共享字典），`MoveNext` 期间字典被改（并发/回调
重入，日志时间点与 Fatury 后台构建窗口重叠）。异常被 Tick 的
`NPC integration` catch 接住 → 打 ERROR 行 + **当次 Find 作废**；且
原版把 `searched=true` 置位在扫描**之前**，一次竞态 = 本会话永久不再
扫描（id 直查一旦失效她就再也找不到）。

**round-19 补丁（仅 PersistentNpc.Find，123 B，region 0xE0 不变）**：

1. **删一次性门禁**：原 `ldsfld searched; brfalse; ldnull; ret` ＋
   `ldc.i4.1; stsfld searched`（15 B）→ 语义改为「直查失败就重扫」，
   竞态后下一 Tick 自动重试（`searched` 只剩 EndSession 复位，无害）；
2. **扫描段包 try/catch**：`try [IL_0060, IL_00C1)`（get_allUnit →
   枚举 → 找到写回 → 穷尽 ret），`catch System.InvalidOperationException`
   （token 0x010000D5）→ handler `pop; ldnull; ret`（catch 入口栈上是
   异常对象，须先 pop）——异常不再抛到调用方，**零 ERROR 行**，行为
   等价「本次未找到」；
3. 直查段 `stloc.0; ldloc.0; ...; ldloc.0` → `dup; ...`（省 2 B 腾出
   EH 空间；返回值语义不变）；`get_world/get_unit` 两个单例 getter
   留在 try 外（不可能抛，且给空栈分支当落点）；
4. tiny EH 段 16 B 塞进 region 尾部空隙（header flags 0x3013→0x301B
   ＝ +MoreSects，codesize 0xD1→0xC4，段尾 0xD0+16=0xE0 正好）。

**验证（机器全过）**：dncil 回读 EH/指令全对；分支合法性（无从外部
跳入 try/handler）；栈模拟（直查命中/未命中/扫描穷尽/扫描命中/handler
五条路径全部平衡）；Tick 及其余 176116 B 逐字节不变；region 0xE0 不变。

- round-19 sha256：`078f2ab9b6b33d5a5e67a3e2415e2d901df0d86223f6a84ee55c23e034ba6306`
- 对 round-18b 差异：123 B，全部在 Find region 内

**验收**：跑图+副本后日志中 `NPC integration` / `Collection was modified`
= 0；她照常生成、立绘/机缘与 18b 一致（其余代码零改动）。

## 安装（round-19）

1. 关闭游戏。
2. 解压 `MOD_Y83Nsc.zip`，在解压目录打开 PowerShell：
   `powershell -NoProfile -ExecutionPolicy Bypass -File .\install.ps1`
   （或手动：校验 `MOD_Y83Nsc.dll` 哈希＝078f2ab9… 后覆盖
   `ModExportData\【仙逆】姚冰云·寒凤仙姿\ModCode\dll\MOD_Y83Nsc.dll`；
   旧文件自动备份为 `MOD_Y83Nsc.dll.before-fix.bak`）
3. 完全重启游戏测试。

## Round 19b — 基底纠正：必须用整合包 seven 版（Yc6DCu）（2026-12-04）

**Latest-50 实测暴露基底错误**：`[YBY] WORKSHOP_INIT_FAILED
DirectoryNotFoundException: Native mod root not found: Y83Nsc`——
round-19 初版（078f2ab9）建在 18b/原版谱系（id 字符串 `Y83Nsc`）上，
但用户游戏里实际运行的是**整合包内置的 seven 版 dll**：

- 合并设计（`research/merge_yao.py`）：整合包 `soleID=Yc6DCu`，
  包内 `ModCode/dll/MOD_Y83Nsc.dll` ＝ `research/compat/seven/` 的
  **seven 构造**（＝原版＋Framing 入口 ret 切除 3B＋id 字符串
  `Y83Nsc→Yc6DCu` 5B，共 8B 差异）；seven 的 Init 查
  `GetModPathRoot("Yc6DCu")` → 定位整合包文件夹 → 候选
  `ModAssets/YaoBingYun/Portrait/idle-000.png` 在包内确实存在（已验证）。
- 装错基底后：r19 查 `Y83Nsc` → 独立仙逆模组的注册已不在（用户游戏
  只剩整合包一份 dll，独立模组的 dll/文件夹已不在）→ 查找为空 →
  Init 在 IL_002B 抛异常 → **YBY 整体未初始化**（抛点之前零副作用）。

**round-19b ＝ 同一 Find 补丁施加于 seven 基底**：
- sha256 `a0b2704a62f1fd0dfaad87d64278c640e8a03899196ee907bc955bfe18a64bc8`
- 保留 id `Yc6DCu`、Framing 切除；仅 Find region 变化 123 B；
  EH/分支合法性/栈模拟/Tick 不变 全部复验通过。
- 安装脚本识别 five 种已知构建（含 wrong-base 078f2ab9 提示）。

**验收**：日志 `[YBY] WORKSHOP_READY ... root=...立绘整合...\ModAssets\YaoBingYun`
（不再是 INIT_FAILED）＋ NPC/立绘/机缘照旧 ＋ `Collection was modified`=0。

**教训**：改 dll 前先确认游戏内实际安装的是哪一份（哈希对照 compat/ 与
合并脚本输入），多副本共存时「先加载者生效」。

## Round 20 — 放弃修③，回退到整合包 seven 原版（2026-12-04）

用户决定：Find 竞态错误实际很少出现，**放弃本轮修复（round-19/19b）**。
回退工具见 [`../YBY-revert/`](../YBY-revert/)：`revert.ps1` 一键把游戏内
`MOD_Y83Nsc.dll` 恢复为整合包 seven 构造（`bb50232d…`，即修③之前实际
运行的版本）。round-19/19b 的构建与验证记录保留于上文备查，PR #85 已关闭。
修①（萧炎 ReplaceSprite）与修②（Fatury）不受影响，保持已修状态。

## Round 21 — 日志降噪版（2026-12-04）

见 [`../YBY-quiet/`](../YBY-quiet/)：seven 基底上静音58 个调试 Msg 调用点
（`call`→`pop+nop*4` 原地替换，语义等价），保留全部 Warning/Error ＋
8 条里程碑行。机器验证419 方法反汇编一致、diff 174B。Find 行为＝seven（无补丁）。

