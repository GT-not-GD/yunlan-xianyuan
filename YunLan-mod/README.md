# 云岚仙缘 · MelonLoader 直载模组（v7.7.3 ⋯ 重任务循环根修：重新封禁 AddGridEvent（Latest-19/20 复现 v7.1.7 的游戏内 IndexOutOfRange＝打坏共享 map-event 系统→同一任务反复触发），注册改只读探针，恒手动回退＝已实测路径）

不借任何人的 cache，不打开模组编辑器。dll 自带 `MelonInfo`，由 MelonLoader
从游戏目录 `Mods\` 直接加载——与 GGBH_MOD 同一条通道（证据：
`modkit/Latest.log` 中 `1 Mod Loaded ... by GGBH_MOD`）。

## 代码全英文（用户规定）

**所有代码文件（.bat / .cs / .csproj / .sln）纯英文、零中文**，文件名也全
ASCII——中文曾在 cmd 里引发行偏移错乱（`pAssemblyGenerator` 伪报错、闪退），
也踩过 MelonLoader 读中文路径崩溃的坑，一律清除：

- bat 文件名：`StartBuild.bat`（构建启动器）、`build.bat`、`ToggleMod.bat`
- 模组显示名（MelonInfo）：`[World Move Event] YunLan`（功能在前＋名字，保持
  你的「把功能写在上面」格式）
- 中文名 `【大世界移动事件】云岚仙缘` 留给**游戏列表行**（那是 cache 数据
  文件，不是代码，可以放中文）
- bat 行尾为 CRLF（Windows 标准）

## 命名规则（用户定）

- 代码中没有任何地方要求 `Mod_xxxx` 命名：
  - 游戏按 cache 里的显示名认模组，文件夹名随意——实证：软甜废文件夹叫
    `2815019297 软甜废`，照样正常运行；
  - MelonLoader 只认 dll 里的 `MelonInfo`，与文件名完全无关；
  - 官方样例叫 `Mod_BCtMGR` 只是编辑器默认习惯。
- **dll 文件名必须纯 ASCII**（`YunLanXianYuan.dll`）：MelonLoader 0.5.4
  读取含非 ASCII 字符的程序集路径时抛 `Illegal byte sequence`（Mono 的
  `Assembly.get_code_base` 转换失败），会把 Mod 加载整体炸掉——这是 ML 的 bug。

## 用法（两步）

1. 双击 **`StartBuild.bat`**（推荐：防闪退，任何错误都停在窗口里给你看；
   或直接双击 `build.bat` 也可以）。脚本会自动找游戏目录
   （自己所在目录 → 上级 → `Tale of Immortal` / `TaleofImmortal` → 递归 →
   Steam → 提问），找不到才会问你。
2. 看到 `[DONE] mod deployed (version v7.2.3)` 即成功
   - dll 落在 `Mods\YunLanXianYuan.dll`（同目录自动带上 `GGBH_MOD.dll`——
     游戏原装加载器，包内附带、Mods\ 缺失时 build 自动补回，
     软甜废/Fatury 等内容模组靠它初始化；黑窗应显示 `2 Mods Loaded`）
   - 时间戳 `Mods\YunLan_stamp.txt`（built v7.2.3）
   - 旧命名/旧包（MOD_DRVmqs.dll、中文名旧 dll、ModExportData\Mod_DRVmqs\
     等）自动清理（中文名残留用 PowerShell 按"非 ASCII 文件名"清除）

## 开 / 关（游戏外双击切换）

游戏「本地模组」列表里的勾选框是 cache 那套的开关，我们的模组进不去那套
（见上），所以用**文件开关**：双击包里的 **`ToggleMod.bat`**。

- 双击一次 = 开 ↔ 关 切换（改的是 `Mods\` 里 dll 的扩展名：`.dll` ↔
  `.dll.off`，MelonLoader 只加载 `.dll`）
- **下次开游戏生效**：黑窗 `2 Mods Loaded` = 开，`1 Mod` = 关
- 游戏运行中不能切（dll 被占用），脚本会提示先退出游戏
- 关闭时会顺手清掉旧探针，避免把上一次的探针误当成本次结果
- `build.bat` 每次构建 = 恢复为「开」

## 运行验收

开游戏 → 进大世界 → **走一步** → 弹出**游戏原生弹窗**（UICheckPopup 两键框：
「获得装备：远程攻击+10物理」＋「领取」按钮 → 点击后右下角确认提示；
弹窗开着期间走步不再触发新弹窗）。若接口不匹配则自动降级为右下角小提示
`World move event - YunLan v7.3.0`，原因逐行写在 `YunLan_Skill.txt`；
退出后查探针：

| 文件 | 含义 |
|---|---|
| `YunLan_ML_Loaded.txt` | MelonLoader 成功加载了我们的代码（启动即写） |
| `YunLan_Diag.txt` | **运行时真实签名转储**（g/world/playerUnit/mapEvent/TimerMgr/AddTip + 运行时 Assembly-CSharp 路径） |
| `YunLan_Heartbeat.txt` | 心跳启动（Frame-timer / OnUpdate-only，在哪个场景就绪） |
| `YunLan_Tick.txt` | **每 10 秒一行的走位状态**（point/last——证明 GetPoint 是否在变） |
| `YunLan_Move_Event.txt` | **移动事件是否触发＋提示成败** |
| `YunLan_GameApi.txt` | **游戏 API 一次性 dump**（弹窗/剧情/事件/发奖签名＋物品方法扫描，v0.2 选型依据） |
| `YunLan_Skill.txt` | **技能流程日志**（状态载入、注册/触发/弹窗尝试与失败原因、领取回调） |
| `YunLan_GridEvent.txt` | **地图事件对象全成员 dump**（回调接线依据，v7.4.0 起） |
| `YunLan_Skill.state` | 技能/碎片持久化（与探针同目录） |
| `YunLan_Popup.txt` | **对话框创建/弹出行＋字体状态**（font=NULL＝面板在但字看不见） |
| `YunLan_DramaApi.txt` | 游戏原生剧情对话 API 转储（下一步换原生对话框用） |
| `YunLan_ModsList.txt` | 开局时 Mods 目录清单＋GGBH 是否在（GGBH 问题的铁证） |
| `YunLan_TickErr.txt` | 心跳异常兜底记录（正常应不存在；存在即发回） |
| `YunLan_ML_Unload.txt` | 正常退出 |

位置：`TaleofImmortal\MelonLoader\` 或 `TaleofImmortal\Mods\`。

黑色 MelonLoader 控制台应显示 `2 Mods Loaded`（GGBH + 本模组，
`[World Move Event] YunLan v7.3.0 by YunLan`），且**没有任何红字刷屏**。
进大世界后控制台依次出现：
`[YunLan] v7.3.0 world chain ready at x,y` → 每走一步
`[YunLan] v7.3.0 point -> x,y` → 首次移动
`[YunLan] v7.3.0 world move event fired` → 弹窗成功时探针出现
`popup try ... opened UICheckPopup / InitData ok`，失败则是
`CheckPopup EX/FAIL ...` ＋降级小提示（原因见 YunLan_Skill.txt）。
若游戏列表通道生效，还会多一条探针 `YunLan_GameChannel.txt`＝
`game channel Init OK (ModExportData)`。
探针全无 → 截黑窗图。

## 说明

- **v7.7.3【重大 bug：同一任务反复触发 → 重新封禁 AddGridEvent】（2026-12-15 Latest-20 判读）**：
  - **用户症状**：一直重复触发一个任务。
  - **根因**：两份日志（Latest-19 line89 / Latest-20 line85）均有 `grid register EX: TargetInvocationException | inner: ArgumentOutOfRangeException: Index was out of range`——**正是 v7.1.7 记录过的 `AddGridEvent` 游戏内异常**（当时结论：破坏内容 mod 共用的共享 map-event 系统）。v7.5.5 为"原生队列"把这个调用加了回来（Tick 注释还停留在"intentionally NOT called"——注释与代码打架），Latest-19/20 复现同一异常 → 共享事件队列错乱 → **同一任务/事件被反复触发**；连锁＝`nativeMode` 落 false、游戏任务弹窗占屏 → `IsGameUiBusy` 永远判忙 → 我们领取弹窗永远 SKIP → `grantDone` 永远 false（探针文件里会看到每步 `other task popup up -> SKIP`）。
  - **修**：`RegisterGridEvent` 改**只读探针**——仅 `GetGridEvent` 探测＋事件对象成员 dump 到 `YunLan_GridEvent.txt`，**永不调用 AddGridEvent**；`nativeMode` 恒 false（手动回退＝Latest-19 实测跑通的路径：popup open → ENTER → reward issued）；Tick 处过期注释改为封禁说明；field 注释同步。`EnsureGridAt`（含 AddGridEvent）因 nativeMode 恒 false 成为死代码。
  - **若更新重启后任务仍循环**＝旧事件已存进存档——下一次日志会打出 `grid: event present type=X -> dump only`＋`YunLan_GridEvent.txt` 成员表，据此在 v7.7.4 做定点清理（不盲删，避免误删内容 mod 的事件）。
  - 版本戳 ×4（ModMain）＋×5（build.bat）→7.7.3；cache ver 外科 3196 B delta 0；zip＝17 件重建。
- **v7.7.2【词条池注入根修：Il2Cpp 代理集合反射插入 → 融合按钮终于能注入】（2026-12-15 Latest-19 判读）**：
  - **用户症状**：没有找到【融合】。日志链＝`inject2 battleSkillPrefixValue: ADD FAILED (shape above)`×4（**零中间日志**）→ `prefix pool probe: rows=0` → `prefix draw: 0 rows` → `UIMartialInfo::InitData` 原生体空词 **NRE**（每次开面板都炸，我们的后缀被跳过——连 `skill info open` 都没打）→ 按钮从未注入。
  - **根因**：池容器是 **Il2Cpp 代理 `Dictionary<Int32, Dictionary<Int32, List<row>>>`**——既不实现 `System.Collections.IDictionary` 也不实现 `IList`，InjectRowToItems 三条 managed-cast 路径（`as IDictionary` 走查、`as IList` 平铺、反射单参 Add——字典只有双参 Add）**全部静默 no-op**（零日志＝三路全空的指纹）。
  - **修**：新增代理集合反射助手（`ProxyContains/ProxyGet/ProxyPut/ProxyRemoveKey/ProxyListAdd/ProxyListRemove`）＋`NestedInsert`（按 skillType→skillID 嵌套下钻，缺层 Activator 创建并记录、verify 失败整体回滚）；GetItems 返回 Il2Cpp List 时同样反射 Add；shape 日志追加 `idict=/ilist=` 诊断位。
  - **预期新日志链**：`items shape ... idict=False ilist=False` → `added via proxy nested insert`×4 → `prefix pool probe: rows>0` → `prefix draw` 非0 → 原生 InitData 不再 NRE → `skill info open prefixes=N` → **`fusion btn attached`**。
  - 版本戳 ×4（ModMain）＋×5（build.bat）→7.7.2；cache ver 外科 3196 B delta 0；zip＝17 件重建。
- **v7.7.1【构建修复：删掉 CreateUI.InitFont 私有调用】（2026-12-15 用户 build_log-20 实测）**：
  - **现象**：v7.7.0 zip 在用户机编译 `ModMain.cs(3018,38): error CS0117: "GuiBaseUI.CreateUI"并不包含"InitFont"的定义`——引用链全通（`[ref] GuiUI.dll OK=...\Downloads\YunLan-mod-v7.7.0\GuiUI.dll`＝脚本目录 finddll 候选生效、`MISSING=[]`），仅此一错。
  - **根因**：dnfile 反查 `CreateUI.InitFont` 标志位 `mdPrivate=True, mdStatic=True`——**私有静态成员**，跨程序集不可调用（老 csc 报 CS0117 而非 CS0122）。`NewButton/NewCanvas/NewText/GetFont` 均 mdPublic（编译器对它们零报错＝签名已验证）。
  - **修**：删除 FusionOpen 中 InitFont try/catch 两行（改注释说明）——本来就不依赖它：按钮标签/窗口文字全走我们自己的 `GetUiFont()` 字体解析，CreateUI 只用 NewButton＋NewCanvas。
  - 版本戳 ×4（ModMain）＋×5（build.bat 版本行，rem 注释保留 v7.7.0 溯源）→7.7.1；cache ver 外科替换 3196 B delta 0（diff＝仅 ver）；zip＝17 件重建为 v7.7.1。
- **v7.7.0【自做融合词条 UI：GuiUI 引用＋碎片作消耗媒介＋技能面板按钮入口】（2026-12-15 用户三答定案）**：
  - **三答**：框架＝直接引用 `GuiUI.dll`（大鬼 UI 框架，编译 /r＋随包附带）；融合规则＝**碎片作为消耗媒介**（否定追加碎片词条、否定 v1 两词条合一）；入口＝**技能面板按钮**（否定 F2）。
  - **集成**：`GuiUI.dll`（52224 B）随仓；build.bat finddll 首查脚本目录＋`addreq GuiUI.dll`；部署 copy 进包 `ModCode\dll\`（与本 dll 同目录＝LoadFrom 自动解析，游戏通道与 ML 直载双通吃）；`YunLanFusionText.txt`（key=value 中文文案，代码保持纯 ASCII）部署进 `Mods\`；csproj 同步引用 `dll\GuiUI.dll`。
  - **窗口**：`UIMartialInfo.InitData` 后缀给 baseID==973000101 面板右上注入【融合】按钮（`CreateUI.NewButton`＋自绘标签）；点开＝`CreateUI.NewCanvas(5000)`＋自绘黑面板：词条行可点选中（高亮）、碎片持有、消耗说明、[融合] [关闭]。
  - **规则 v1**：选中一条词条 → 消耗【心法碎片】×10（`set_propsCount` 扣减，原生调用失败即回滚退款）→ 原生 `MartialData.SetPrefixLevel(index, level+1)`（域 1..6，**随存档持久化**）→ `RewriteValuesFromPrefixes` 重烙 → 面板 `UpdateUI` 刷新。两词条合一押后 v2（原生无「移除词条」API，需先做移除调研）。
  - **数值梯子**：等级 L 时列 i 取 `value(min(i+L,10))` —— **L=1 与旧版逐位一致**（向后兼容），高级别从 10 阶表拉更强列。
  - **静态检查**：ModMain 括号 1032/1032、括弧 3287/3287、bare LF 0、diff 非 ASCII 0、`ParameterInfo [a-z]* =` 0；build.bat 版本断言 5/5。
- **v7.6.2【词池注入误判修复：预检被原生通用行骗过】（2026-12-04 实测 Latest-18 定位）**：
  - **根因**：`InjectRowToItems` 的 GetItem 预检 `(skillType, skillID, number)` 会被原生**通用词条行**（`skillID=[0]` 对任意 skillID 都命中——如 skillType=1 number=1 的 id=1 行）误判「已存在」→ 我方 4 条参数词条 973000201-204 **从未注入** → `RandomPrefixs(1, 973000101, 1, 1, seed)` 抽 0 行（Latest-18 实录：`already present via GetItem, skip`×4、`prefix draw: 0 rows`×2）→ 参悟窗口空列表、原生 `UpdateUI/InitData/OnRealizeClick` 空词 NRE。
  - **修①预检**：命中后核对行 `id==sid` 才 skip；外来行记 `precheck hit foreign id=N -> proceed` 继续注入。
  - **修②验证**：GetItem 验证同样被通用行假阳 → 换成 **`FindRowById(items, sid)`**（递归走 list／dict Values／嵌套 skillType→skillID→list）；失败回滚 `Remove` 并报 `id-verify miss -> rollback / ADD FAILED`。
  - **修③添加**：items 是 Il2Cpp `List<T>`（既非 IList 也非 IDictionary）→ 反射调它自己的 **`Add(T)`**（日志 `added via Add()`），原 dict 走查／IList 路保留。
  - **修④载入探针**：4 行注入后立刻 **`prefix pool probe: rows=N ids=…`**（与开窗画词同参数抽一次）——注入成败在 boot 日志即可见，不用等开窗。
  - **预期日志链**：`precheck hit foreign id=1 -> proceed` → `inject2 … items shape …` → `added via Add() / OK (25 ctor fields)` ×4 → `prefix pool probe: rows>0 ids=973000201,…` → 开窗 `prefix draw` 非 0 行 → `rolled=N after=N` → `realize ui# … prefixDatas=N` → 参悟点击不再 NRE、词条与数值（121-124 加成）出现。
  - Latest-18 其它判读：`direct-load OK`／`installed=8`／`cost -> frag x10`／`frag topup`／`realize click baseID=ours` 全部正常；`DataProps.AddPropsItem`、`TMPro.OnPreRenderCanvas` 的 Harmony 异常来自**其它模组**（我方未打这些补丁），非本模组问题。
- **v7.6.1【原生参悟实测修复批：首跑五连败全修】（2026-12-14 实测 build_log-19＋Latest-17 定位）**：
  - **编译修复（PR #67）**：`InjectRowToItems` 构造器绑定 `ParameterInfo bp` 漏 `[]` → CS0029/CS1061/CS0021 八连错（build_log-19），补 `[]` 后编译过。
  - **词池注入通**：运行时 `ConfBattleSkillPrefixValueItem.skillID` 实为 `Il2CppStructArray<int>`（stub 元数据写 string，**不可信**）→ `CoerceArg` 新增 Il2CppStructArray 分支（按 `,|空格` 切分建数组，ctor/op_Implicit 双路）；`InjectRowToItems` 重写＝GetItem 预检幂等 → 行构造失败退参数less ctor＋逐字段兜底 → **items shape 探测日志** → 先试游戏自己的 `GetItems(skillType,skillID)` 活列表，再泛型 dict 走查（key 顺序 skillType+skillID→skillID→skillType，**建桶可回滚**），每次落子用 `GetItem(skillType,skillID,number)` 验证。
  - **画词时机改到 UI**：`RandomPrefixs` 第 5 参是 `RandomSeedData`（`seed` 字段、无参 ctor）→ 实例化＋写 seed；martialType 枚举优先取技能自身值。learn 时 `skill.data=PropsData` 不是 MartialData（原 learn 期画词必失败）→ **移到 `UIMartialRealize.InitData` 后缀＋`UpdateUI` 前缀双保险**（老存档技能已学过、grant 弹窗不再弹也能开窗即画）；`UIMartialInfo.InitData` 后缀改读 `__instance.martialData`（原读参数 `.data` 是 PropsData）。hooks 7→8。
  - **碎片发放修好**：`UnitDataProps.AddProps` 真签名是 **(int,int,string)** 三参（原找 (int,int) 必 missing）→ 三参优先、null/`""` 双试；开参悟窗时 `GetEquipProps` 数碎片 <10 自动补 10（`fragTopup` 每会话一次）。
  - **数值映射兜底**：词条行 `id` 可能读不到（id 在基类/仅 ctor 参数）→ `RewriteValuesFromPrefixes` 按 `number` 1..4 兜底映射 121..124 加成行。
  - **探针升级**：`inject2 ... items shape ...`、`added via GetItems/ADD FAILED`、`realize ui init`、`realize update-pre`、`frag topup: have=N`、`realize ui# costProps/costMonet/prefixDatas=N`（截图里消耗 `99988/99889` 疑为 UpdateUI NRE 中断前的预制文本，修复后看此探针定论）。
  - **预期日志链**：`realize hooks installed=8` → `inject2 battleSkillPrefixValue items shape ...`＋`OK`×4 → 开参悟 `realize ui init baseID=973000101` → `frag topup` → `prefix draw rolled=4 after=4` → `value rewrite[uiinit] ours=4` → `realize ui# ... prefixDatas=N` → 参悟按钮不再 NRE。

- **v7.6.0【原生参悟接入：词池注入＋心法碎片消耗替换＋D 层数值生效】（2026-12-14）**：
  - 调查坐实原生链路：`UIMartialTrain/UIMartialUpGrade.btnRealize` → `UIMartialRealize` 弹窗（`OnRealizeClick/UpdateRealizeResult`）→ `UnitActionMartialRealize`（`OnCreate` 解析境界消耗行 → `CostItem` 扣除）；词杠＝`conf.battleSkillPrefixValue`（按 skillType+skillID 索引，权重 weight1..11）、品质＝`battleSkillPrefixLevel`（全局，不动）、消耗＝`battleSkillRealizeCost` id1..10 对应悟心砂/炼神球×10＋银石。
  - 词杠注入 4 条自研词条（973000201-204）：锋锐/远射/疾手/蓄灵（`skillID=973000101`，`prefixKey` 指向自己的加成值行 973000121-124）；`InjectRowToItems` 新路径处理无 `AddItem` 的表（items 字段 List/Dictionary 双路）。
  - 【心法碎片】（道具 973000004）：照抄凡品悟心砂行（type=5/className=502/icon=wuxinsha/isOverlay=1，不可卖不掉落），纯消耗品；学习时发 100 个。
  - 消耗替换：Harmony 补丁 `UnitActionMartialRealize` 构造/`OnCreate` 后置＋`CostItem` 前置，`baseID==973000101` 时克隆原境界行临时行并改写为碎片×10（`isCostItem=true`）；其他技能原样。
  - D 层：`RewriteValuesFromPrefixes` 把词条加成烙进 4 条参数值行（111 伤害加/112 射程加/113 冷却减/114 内力减，底值常量固定可重入）；`TryRefBattleFields` 把 `phycicalDmg/shotCD/range` 改为 `&973000101_*&` 引用（原生模式，战斗与描述同源）。
  - 探针：`realize hooks installed=N`、`prefix draw`、`realize cost swap`、`value rewrite`、`confSample`（原生词条/消耗样例）、`realize ui/click/CostItem` 流程日志。
  - 破甲/冰锐号（原生 skillEffect 路线）待探针出 `typeID` 语义后第二批；`battleSkillPrefixName` 词条名层同样待定。
- **v7.5.5【技能面板出数值：BattleSkillValue 参数行＋desc 实时占位符】（2026-12-14
  用户反馈「拿到了云岚·飞剑，可是上面没有数值」定位）**：原版技能数值全部走
  **`BattleSkillValue` 参数表**（key=`&技能id_参数`、value1-10＝十品级、`valueScale`
  控显示格式——cd 行用 `x0.001|f2` 把 500ms 显示成 0.50 秒），desc 文本用
  `&id_字段&` 占位符**实时替换**。本版四处：① 运行时注入 4 条参数行（id=973000111-114
  ＝dmg 100 `shanghaiweili`／range 1000 `fanwei`／cd 500ms `jinenglengque`／mpCost 0
  `lingli`，各 value1-10 同值）；② cache desc 改为带占位符的实时文案（**cache 2054 B**）；
  ③ `CoerceArg` 补 **enum 解析**（valueMon=Disable 是枚举）；④ 新增 **`ValueProbe`**
  判决：`valueProbe post-inject: rows 4/4` ＋ 表上 (string) 查询方法试调用回显。
  若面板仍不显数→看 valueProbe 日志里查询方法命中情况，下一步补 desc 解析链。

- **v7.5.4【修老编译器 CS0165，注入逻辑不变】（2026-12-14 build-13 定位）**：
  用户侧 build.bat（.NET Framework csc v4.0.30319）编译 v7.5.3 源码报
  `ModMain.cs(2539,59): error CS0165 使用了未赋值的局部变量"v"`——两-pass 循环里
  `string v; ... Name != null && TryGetValue(..., out v)` 的短路＋out 组合在老 csc
  的 definite-assignment 分析下判不过。修复＝**`string v = null;` 声明即初始化**
  （运行语义完全不变：命中取字典值，否则 `"0"` 兜底），并把注入区 477 行行尾
  统一为 CRLF（.gitattributes 本就要求 `*.cs eol=crlf`）。**注入逻辑、三表自创
  数据、cache 与 v7.5.3 完全一致**（cache 1951 B，探针指纹 bytes=1930），诊断
  口令不变：`inject battleSkillAttack/base OK`×2 → `learn: CreateSkillData
  (973000101,1) ok` → `learn ok added=N`。

- **v7.5.3【注入通了，差两个构造器细节】（2026-12-14 实测 GameApi-9/Skill-9
  定位）**：判决序列全按设计跑——三表前置判决 `null`→注入→再判决，其中
  **battleMissile `OK (18 fields)`＋判决 `OK ConfBattleMissileItem`＝运行时注入
  机制实证打通**；剩两处：① `battleSkillAttack EX InvalidCast String→
  Il2CppStringArray`——运行时构造器的 `sounds` 是 **Il2CppStringArray**（参考
  dll 没标出来），新增 `CoerceArg`：数组参数**反射建组**（`Activator` 按长度
  构造＋`set_Item` 逐个填；值 `0`＝空组）；② `battleSkillBase: no ctor matches`——
  运行时行比参考 dll 多 **`className`** 字段，补 `className=0`＋改**两-pass
  构造器选择**（先全参匹配，退化取参数最多者、缺参打日志给默认值 0），彻底
  免疫 interop 签名漂移。`CreateSkillData` 仍 NRE＝attack/base 两行还没进，
  本版注入修完即到 `learn: CreateSkillData ok`。cache 1951 B，探针指纹
  bytes=1930。

- **v7.5.2【战斗表进不了 cache→运行时注入】（2026-12-14 实测 GameApi-8/Skill-8
  定位）**：实测三判决——① 部署成功（`cache check bytes=3289`＝v7.5.1 指纹）；
  ② **战斗表没进游戏**（`conf.battleSkillBase _allConfList Count=2044`＝原版行数，
  我们的973000101 不在、`isModExtend=True` 零出现）；③ `learn EX …
  NullReferenceException`＝CreateSkillData 查不到行抛空（v7.5.1 的探针排在 create
  之后，失败即全跳过——本版**探针前置**）。根因：cache 导入是**封闭白名单**——
  `ModData*` 类全集只有 GameItemReward/ItemProps/LocalText/Drama*/Task*/Npc*
  等（**无 BattleSkill\*/BattleMissile**），未知表键静默丢弃。修复＝**运行时注入**：
  三张表 Base 类全有 `AddItem(ConfBaseItem)`＋`GetItem(Int32)`，行构造器参数齐全
  （Attack19/Base16/Missile18 参）——`InjectBattleRow` 按**构造器参数名配对
  field=value**（Convert.ChangeType 自动转型）、置 `isModExtend=true`、AddItem 后
  GetItem 复核；流程＝**判决→注入→再判决→CreateSkillData（独立 try）→AddProps→
  actionMartials**，每段单独日志。cache 撤掉三张死表回归3表（LocalText 4 行保留
  =技能名/描述），1969 B，探针指纹 bytes=1948。

- **v7.5.1【技能改自创：三张战斗表行全部自己写】（2026-12-14 用户纠偏）**：
  v7.5.0 图快用了原版技能 14111「清风剑」＝拿游戏的数据，被用户否决——本项目
  就是**改数据**，数据必须自创。重写为新 id **973000101「云岚·飞剑」**：cache
  `items` 新增三表各一行——`BattleSkillAttack`（name/desc 键自造、type=1 普攻
  槽、grade 1-1、basType/basRequire=0 无武器前置、icon 引用资源 dao_001）、
  `BattleSkillBase`（phycicalDmg=100 平铺不走公式、weaponType=3、
  missileID=973000101、shotCD=500、effect/sub 全 0）、`BattleMissile`
  （speed=1200、range=1000、lifecycle=5000、throughPower=0；model=AttackJian
  ＋trail10011＋shot99001 为**资源/特效引用**——3D 模型与图标无法凭空生成，
  同书图标 baicaojing 的道理）；`LocalText` +2（`skill_name_middle973000101`
  ＝**云岚·飞剑**、`skill_attack_desc973000101`＝凝剑气成飞剑……）。探针升级：
  `conf.battleSkillAttack/battleSkillBase/battleMissile[973000101]` 三行存在性
  ——**cache 能否注入战斗表一测便知**；若表没进，下一步上 GBH 式自装加载。
  cache 3310 B（6 表），探针指纹 bytes=3289。

- **v7.5.0【打开书→学会飞剑：领取即领悟清风剑】（2026-12-14 游戏代码逆向
  定案）**：本地 `Assembly-CSharp.dll`（11.8 MB）用 dnfile/dncil 反解出系统骨架——
  `UIType.MartialInfo`＝【武技/灵技】面板、`UnitActionMartialEquip`＝装备动作、
  `MartialTool.CreateSkillData(id,grade)`＋`propData.AddProps`＝社区实证领悟配方
  （GBH `WUnitHelper`）、`UnitCtrlPlayer.CreateSkillAttack(martialType)`＝普攻
  发射器；`BattleSkillAttack`×`BattleSkillBase`×`BattleMissile` 三表关联定案飞剑
  技能＝**14111「清风剑」**（`skill_name_middle14111`，typ=1 普攻槽、grade 1-10、
  `basSword`、物理公式伤害、弹道 `qingfengjian` 参数化速度/射程、trail 11052）。
  实装：**点击「领取」＝打开书**——发奖后自动 `CreateSkillData(14111,1)`→
  `AddProps` 入包，四段日志（`learn ok sid=14111 grade=1 added=N`、入包行
  id/class/count、`actionMartials count=N`＋前8个 key、`conf.battleSkillAttack
  [14111]`/`conf.battleSkillBase[14111]` 行存在性）；弹窗文案同步改「秘籍·清风剑
  ／点击领取收入囊中并领悟」。全反射＋逐段 try/catch，领悟失败不影响发奖。

- **v7.4.9【点了没反应的根因：Il2Cpp Action 接线失败】（2026-12-14 实测
  GameApi-7 定位）**：三个前置全通——部署 `bytes=1662`、`conf.itemProps
  has[973000003]=True`（书行进表！）、`conf.localText has[item_name973000003]=True`
  （命名进表！）、`bag has10001=1`（发奖管道历史上真发过东西）——但
  `grant clicked ENTER` 依然零出现。根因：`UICheckPopup.InitData` 的 Action 参数
  是 **`Il2CppSystem.Action`**，我们 `Delegate.CreateDelegate` 构造 il2cpp 委托
  必抛 → catch → **传 null** → 弹窗能开、点是没反应、零日志。修复：① 走
  `op_Implicit`（System.Action→Il2CppSystem.Action 生成的隐式转换）；
  ② **弹窗改单按钮**（int=1，按用户要求去掉【否】，只能领取）；③ 打开后回读
  `onYesCall/onNoCall` 打日志（`popup open yes=… no=… btn=1`），接线真假一测便知。

- **v7.4.8【发放命令十位数 bug＋回调零日志】（2026-12-14 实测 GameApi-6 定位）**：
  部署已通（`cache check bytes=1644`、`has973000001=True`）但领到的不是书——
  ① **主犯**：`TryGrantReward` 命令串写的是 `rewardCount_9730000001_1`
  （**10 位数**，v7.4.1 被拒 id 的残留），cache 里 rewardID＝`973000001`（9 位）
  → 查表必空、静默无事；② **全历史日志从未出现 `grant clicked`**——回调要么
  没触发要么首行日志前就死：`OnGrantClicked` 改为**首行 ENTER 日志＋每段独立
  try/catch**（state/save/tip 任一失败不再阻断发放）；③ 发放前打印
  `grant pre-check rewardIDs has973000001=`（反射实测键存在性）＋ `ret=` 返回值；
  ④ 新增三 dump：`DumpBag`（`unitData.propData.allProps` 背包行 id/count＋
  has973000003/has10001）、`DumpOneConf(itemProps/localText)`（**按名直取绕过
  cap60**，报 `has[973000003]`/`has[item_name973000003]`）、`ConfHasKey` 成员扫描。

- **v7.4.7【部署断链修复】zip 带 cache＋硬校验（2026-12-14 实测 GameApi-5 定位）**：
  实测三结论——① `cache check bytes=690 hasRow=True`：游戏目录里还是
  **v7.4.3 的旧包**（711 B 密文），v7.4.6 三表包**从没部署进去**（发行 zip 的
  排除规则把 `*.cache` 也排了，解压构建时源文件缺失、`[pkg]` 拷贝失败但构建
  继续）→ 领取发的仍是旧 item10001；② `rewardIDs … has973000001=True`：
  **行加载本身没问题**（v7.4.5 修完枚举后首次可信读数）；③ 弹窗正常开
  （`popupActive=True`，skip 行是防重复开的正确行为）。修复：**zip 收录
  ModExportData.cache**、build.bat 拷贝前后**字节数比对**（`[pkg] OK (dll+cache NB)`
  /`FAIL size`/`FAIL no source cache`）、grid 注册异常补打 inner exception。

- **v7.4.6【自定义技能书落地】三表齐发（2026-12-13 GitHub 逆向取证）**：
  从 `4azuo/GuiGuBaHuang-ModLib`（鬼谷八荒 mod 框架文档）与 `creater0822/TOI_Mods`
  实装 mod 取得三份铁证——① **原生 GameItemReward 行 12 字段**（31,844 行全量
  下载比对）：我们缺 `group/firstRewardGroup/layMax/noLuckAffect` 四字段，按
  原生众数补齐（group=1, layMax=-1, firstRewardGroup=0, noLuckAffect=0），
  `id=rewardID` 为 mod 社区通行写法（Malware mod 同款，实测能领）；
  ② **ItemProps 自造书**（17 字段照抄 Malware 实装行）：id=973000003、
  className=110（秘籍类）、icon=baicaojing（原生图标库在册）；
  ③ **LocalText 命名**（key/ch 两行）：`云岚·武技秘籍`＋效果描述——
  领取后背包里出现**我们自己命名的技能书**，不再是无感的 item10001。
  另证：`rewardIDs` 字典按 rewardID 索引（函数串 `rewardCount_973000001_1` 无误）；
  背包＝`unitData.propData.AddProps(id,n)`（备选直发通道，缓存路线失败时启用）。

- **v7.4.5【测量 bug 热修】EnumerateKeys 解包 KeyValuePair（2026-12-13 自查）**：
  Dictionary 枚举产出的是 `KeyValuePair`2` 整体——v7.4.3 的 `DumpRewardRowCheck`
  拿 `k.ToString()=="973000001"` 判行存在 **恒为 False**（探针 sample 里打印
  `KeyValuePair`2[Int32,...]` 即为铁证），**GameApi-4 的 `has973000001=False`
  不能证明数据行没加载**；同理 `DumpSampleRows` 对字典 `get_Item(KVP)` 参数类型
  不匹配抛异常 continue，字典样例出不来。修复：枚举到 KVP 时解包 `Key` 属性
  （List 枚举无 Key 原样通过）→ hasRow 检测、字典取样、native rewardIDs
  key 样例全部恢复有效。**行是否加载的结论以 v7.4.5 探针为准。**

- **v7.4.4【数据行为何没加载】四件套（2026-12-13 探针 GameApi-4 分析）**：
  `rewardIDs` 5204 行全是原生、我们的 `973000001` 没进 conf → ① `DumpConfNames`
  全表属性名分块输出（拿全表地图，定向 cap60 仍被声明序截断）；②
  `DumpCacheDeployCheck`＋内联 `DecryptModCache`/`ContainsBytes`（密钥字节数组、纯
  ASCII）：直读游戏目录 `ModExportData/*/ModExportData.cache`，报
  `hasRow973000001`＋`YunLan`——数据行到底有没有部署落盘，一测便知；③
  `DumpSampleRows` v2：表的全部集合成员逐个报 `Count`＋有货取样（旧版只看第一个
  空壳字典）；④ `DumpConfTargeted` 加 `ConfItem*/ConfProps*` 类型命中、cap 60。
  精确类型加 `ModImportTool/UnitInfoData/DataObject/DataUnit/PropsData`（背包假设
  `UnitInfoData.itemProps`）；`DumpTypeSig` 尾部列举实例属性 cap60。

- **v7.4.3【武技/灵技】措辞＋移除黑框＋定向 dump（用户：要领的是我们自己做的
  技能书；开局黑框 worldevent 别再显示）**：① 弹窗标题/领取提示改为
  `获得【武技/灵技】远程攻击+10物理`（技能书正名）；② 删除走步首触的
  `CallAddTip("World move event …")`（＝那个黑框，`UITipItem.AddTip`），
  检测只留探针/控制台；③ GameApi 三大定向 dump：**ConfMgr 过滤深挖**
  （item/book/martial/skill/props/reward 表 × 类型签名＋3 行样例＝自造技能书
  所需 schema）、**rewardIDs 加载校验**（`has973000001=我们的行在不在`＋软甜废
  `has1036953978` 基线，定位数据行没生效的原因）、**data.globle 成员面**
  （玩家背包最可能的家）。
- **v7.4.2 发奖行 ID 溢出修复（实测：游戏弹 load mod error）**：
  `System.OverflowException at ModImportTool.LoadTableItemCheck(ParseInt32)` ——
  自有 `GameItemReward` 行 `id/rewardID=9730000001` **超过 Int32 上限**
  （2147483647），整份缓存加载失败。改 `973000001`（≈9.7 亿，<2.1B 上限），
  并对行内全部数值字段加 Int32 范围断言（脚本化，复发即 fail-fast）。
  算法注意：游戏表字段一律 Int32 解析，**表 id 别超 2147483647**。
- **v7.4.1 发奖管道（用户：先看能不能拿到物品）**：从软甜废数据缓存反解出
  **完整原生发奖链**：`DramaDialogue.function = "rewardCount_<rewardID>_<n>"`
  → `GameItemReward{rewardID, item, numMin/numMax}` → 物品入包（其样本行
  `item=10001 ×1000`）。落地：① 我们的数据缓存 `items.GameItemReward` 新增
  自有行 `rewardID=9730000001 → item10001 ×1`；② 点击领取 →
  `DramaFunctionTool.OptionsFunction("rewardCount_9730000001_1", null)`（备选
  软甜废样本行），成败写 `YunLan_Skill.txt`。顺带三修：手动触发改为**每步重
  武装**（busy 跳过后下一步还能触发，补齐文档语义）；网格注册成败加控制台
  日志；GameApi 关键词扫描修 `ReflectionTypeLoadException`（此前 Assembly-
  CSharp 整库被跳过＝零游戏类型）＋跳过框架程序集＋dump `g.cache/g.data/
  g.conf` 成员面（背包 API 下轮定位）。
- **v7.4.0 游戏原生事件队列（用户定：由游戏来决定）**：不再手动轮询判定，
  改为把一次性任务**注册进游戏自己的地图事件系统**——`AddGridEvent(当前格,
  type=6, DataObjectData=null, false, true)`（实参模式取自软甜废 TestWorld 的
  IL 反解，当初裸调失败就是参数没构造对）。链路就绪时注册一次＋每步跟随到
  当前所站格（他事件占格则跳过）；**触发回调接到事件对象的 Action 字段/
  属性上**，游戏何时触发＝我们何时弹窗（触发即直开，不再判定占用）。事件
  对象全成员 dump → `YunLan_GridEvent.txt`（下轮按真实回调面精化接线）；
  dump 清单增补 EventsMgr/MapEventBase/EventData/DataObjectData。注册抛异常
  → 本局自动回落 v7.3.2 手动触发（每步一任务判定保留为兜底）。
  **版本号规则（用户定）**：每次更新 desc 以 `vX.Y.Z · ` 开头且 ver 同步。
- **v7.3.2 每步一任务语义（用户澄清：不是排队等，是本步不触发）＋版本号进
  游戏描述＋正名【武技/灵技】**：走步触发改为"武装 → 15 tick 判定"——
  `DramaTool.isOpenDrama` ＋ `UIMgr.GetUI` 十类弹窗任一占用 → **本步直接跳过**
  （不排队、不补开、无 30 秒强开），屏幕空闲的后续步骤仍可触发；开成功/失败
  均置 `grantDone`（每局只发放一次）。**规则（用户定）：每次更新必须同步 bump
  游戏内描述里的版本号**——`ModExportData.cache` 的 `desc` 以 `vX.Y.Z · `
  开头且 `ver` 字段同步。系统正名【武技/灵技】（SkillDesign.md 同步）。
- **v7.3.1 弹窗排队（实测反馈：弹窗成功，但与其他任务弹窗同时冒出）**：
  首步弹窗改为**入队** `popupQueue`，每次心跳 `PumpPopupQueue` 只在**屏幕空闲**
  时开下一个——占用检测＝`DramaTool.isOpenDrama` 静态标志 ＋ `UIMgr.GetUI`
  轮询 10 个任务/文本弹窗类型（CheckPopup、CheckPopup1、TextInfo、
  TextInfoLong、TextInfoLongWindow、DramaDialogue、DramaFortuitous、
  IntoGameDrama、GetReward、StartGameTip）。被占用就推迟（状态变化才写探针），
  **占用满 30 秒强开**防误判死锁；开失败转队尾重试、连续 3 次降级提示。
  首个占用弹窗会连带 dump 其 bool 属性（`ui open sample` 行）供下轮精化
  开/关判定。实测 `InitData(String,String,Int32,Action,Action)` args=5 ✓
  （YunLan_Skill.txt：`enqueued → busy/wait → opened`）。
- **v7.3.0 可成长技能 v0.1（走一步 → 游戏原生弹窗 → 领取；正式内容制作开篇）**：
  按用户新阶段指示——新功能一律**游戏原生弹窗**、弃黑色弹窗，并遵守"每步最多
  触发 1 个"语义。首步移动改调 `UICheckPopup`（软甜废 TestUI 反解模板：
  `g.ui.OpenUI<UICheckPopup>(UIType.CheckPopup)` + `InitData(标题,正文,按钮数,
  Action,Action)`，全反射装配、按参数类型自动填值），`popupActive` 锁保证同时
  只开一个；失败逐行写原因并降级 AddTip。**一次性游戏 API dump** →
  `YunLan_GameApi.txt`（DramaData/DramaTool/UICustomDramaDyn/UICheckPopup/
  UIMgr.OpenUI/WorldMapEventMgr.AddGridEvent/DramaFunctionTool 签名 ＋
  item/bag/reward/equip/prop 类的 add/gain/reward 方法扫描＝v0.2 真实装备发放
  选型依据）。技能状态持久化 `YunLan_Skill.state`（基础词条"远程攻击+10物理"
  ＋预设 3 个【功法碎片】+冰属性10），流程日志 `YunLan_Skill.txt`；分片设计
  见 `SkillDesign.md`。黑色逐条 ShowDialog 退役（用户：不要黑色弹窗）。
- **v7.2.5 字体解析加固（第二轮实测反馈：弹窗链全通、font=NULL）**：实测
  `world chain ready` ✓ → `move detected tip=ok` ✓ → `dialog shown` ✓
  （走位 4,1→5,1→5,2→6,2→7,2→7,1 全跟踪）——v7.2.4 让位修正生效，唯一
  残留＝`font=NULL`（面板/名牌在、字看不见）。旧三路回退（场景 Text 复制 →
  单名微软雅黑 → 内置 Arial）**全部落空且无痕迹**。v7.2.5：① 每路来源
  逐个写 `YunLan_Font.txt`（独立文件，不被 Popup 探针覆盖）；② 新增
  `Resources.FindObjectsOfTypeAll<Font>()`（内存中已加载的任意字体，
  CJK 优先 PickBestFont）；③ OS 字体改**数组重载**（YaHei/SimHei/SimSun/
  JhengHei/Arial 任一命中）；④ 赋值后**验证粘住**，没粘住就遍历内存字体
  逐个重试直到成功（同样 CJK 优先）。判读：Font.txt 的 `src=` 行给出真实
  失败点；`retry stuck=` 给出最终用字。
- **v7.2.4 双通道让位修正（第一轮实测反馈：列表行 ✓、弹窗 ✗）**：实测
  列表行出现、GameChannel Init OK、但走位零反应——探针证明存在 ML 实例
  （Heartbeat＝OnSceneWasLoaded 是 ML 回调，尽管 build 里 ML 通道是 .off：
  包树里的 dll 仍被注册），而 `OnUpdate` 在 `GameChannelActive`（Init 即
  true）时**无条件让位**，游戏侧 `ModMain.OnUpdate` 是否每帧驱动又从未被
  证明（全程零 `world chain ready`）→ 两头都不 Tick = 弹窗死。修正：
  **只有游戏驱动被证实才让位**（`GameDriving` 由 `ModMain.OnUpdate` 首调
  置位），否则 ML 实例继续 Tick（至多双跑一帧，变更检测幂等无害）。
  新增探针：`YunLan_GameTick.txt`（游戏是否调 OnUpdate＋次数/异常）、
  `YunLan_Chain.txt`（链断在哪一环 or chain OK）、`YunLan_MLYield.txt`
  （让位状态）。诊断判读：GameTick 有行＝游戏在驱动；Chain stop 行＝断链
  环节；两者皆无而 Tick/Move_Event 出现＝ ML 实例独立驱动成功。
- **cache 真算法重建（加密全解后，取代 XOR 尾补丁）**：ModExportData.cache
  加密已彻底破解（`research/cache_crypto.py`：21B 头＝validationKey XOR 3
  ＋ 23B 滚动加法 `modEncryPassword`；8/8 真实样本＋往返恒等验证，算法源
  自开源 `toi` 工具 EncryptTool.cs）。此前 v7.2.3 的 XOR 尾补丁在真算法下
  解出垃圾（pt@1240 utf-8 炸＝游戏必拒收，与 v7.2.2 的
  `JsonReaderException` 同类死法），已全量重建为**自有身份**：
  soleID/author=`YunLan`、name=`【大世界移动事件】云岚仙缘`（＝
  PackageName.txt）、accountID=publishedFileID=0（不再借 fat 工坊 ID）、
  ns=`YunLan`（对齐 `YunLan.ModMain`）、exportVer=416 沿用已实测值、
  items={}、536B。打包器＝`research/mod_pack.py`（对标 `toi mod pack`）。
- **列表行实验（v7.2.3 关键一测）**：cache 改用 **fat 基底**（Fatury 的
  cache 在游戏里实测能加载＝明文合法），尾部25字节等长替换
  `modNamespace: Fatury→YunLan`（6字符等长，零布局位移；密钥流从 fat
  已知明文直解，零猜测）。游戏入口类同步改名 `YunLan.ModMain`。
  开游戏看「本地模组」是否出现 `【大世界移动事件】云岚仙缘` 行＋勾选框；
  勾掉重启＝应完全不加载（无黑框）。
- 回调签名对照实证：`OnApplicationStart()`（GGBH）、
  `OnSceneWasLoaded(int,string)`（Fatury）、
  `WorldMapEventMgr.AddGridEvent(Vector2Int,int,DataObjectData,bool,bool)`。
- **v7.1.7 全链运行时反射**：游戏侧每一级（`g→world→playerUnit→data→
  unitData→GetPoint`、`UITipItem.AddTip`、`g.timer.Frame`）都在运行时按
  名字解析（field/property 形态自适应）——编译期引用与运行时成员形态
  不一致的问题（v7.1.3 `MissingMethodException`、v7.1.4
  `MissingFieldException`）从根上失效，且 `[ref]` 与运行时 `g location`
  已实证同路径（引用闭环）。心跳＝`OnUpdate()` 主路；
  `OnUpdate` 自带原生 try/catch ＋ 500 次限流，**黑窗永不刷屏**，
  异常只进 `YunLan_TickErr.txt` 探针。
- **v7.1.7 两处实机修复**：① 运行时 `AddTip` 是 **(String, Single) 两参**
  （旧教程写的是单参；参数名实证 `str, durTime`，float＝显示秒数 2f），
  现两种形态都匹配，成败记入 `YunLan_Move_Event.txt`；②
  **`AddGridEvent` 实验调用已移除**——它在运行时抛
  `ArgumentOutOfRangeException`，且疑似破坏共享的 map 事件系统
  （软甜废等内容模组因此失灵），移动提示不依赖它。
- **v7.2.3 fat 基底 cache（错误截图诊断后重建）**：v7.2.2 的 modkit
  基底被游戏拒收——报错 `JsonReaderException ... Path 'modNamespace',
  position 347, character B`（游戏把我们的 cache 解密后发现 ns 值位置是
  非法字符）＝**模板 cache 明文本身坏在 ns 值**（oracle 实锤 mk 明文
  ns键在[331:347)、值位[347]='B'）。改用 **fat 基底**：它的 cache 在
  游戏里实际加载成功（控制台 Fatury 全链正常）＝明文合法；ns `Fatury`
  来自 Fatury.dll TypeDef 实锤；**等长替换**（Fatury/YunLan 均6字符→
  文件1265B 不变、结构零位移），密钥流[1240:1265)从 fat 自身已知明文
  直解。游戏入口类 `MOD_YunLan.ModMain` → **`YunLan.ModMain`**（与
  cache ns 对齐）。cache 内部 name/author/soleID 原暂沿用 fat——
  **明文已全解，已替换为自有身份（见本节首条）**。
- **v7.2.2 自签 cache＋纯勾选控制**：尾锚法锻造 `ModExportData.cache`——
  官方模板 modkit 的命名空间 `ModNamespace` 源码实锤 → 模板 cache 尾部
  31 字节密钥流直接可解 → 只改签 `modNamespace=MOD_YunLan`（loader 执行
  `GetType("MOD_YunLan"+".ModMain")` 命中本模组，前轮日志无
  `InitModMain：MOD_YunLan` 即因缺 cache），其余字节原样保留（模板身份，
  非真人模组，不违「不借身份证」；列表显示名走文件夹名＝自有命名）。
  同时按用户要求改**纯包通道**：Mods 的 ML dll 默认 `.off`——勾选关＝
  完全不加载＝不再有黑框；应急回退＝双击 `ToggleMod.bat`。cache 随包
  部署到 `ModExportData\<显示名>\ModExportData.cache`，`[pkg] OK
  (dll+cache)` 双验证。
- **v7.2.1 游戏列表通道（ModExportData 包）**：包结构从真实样本解剖
  （软甜废/Fatury）＝`ModExportData\<显示名文件夹>\{ModExportData.cache,
  ModCode\dll\*.dll, ModAssets\, ModProjectPreview.png}`；入口类＝任意
  命名空间下的 **`ModMain` 类，方法 `Init()/OnUpdate()/Destroy()`**
  （Fatury.dll 反汇编实锤，游戏每帧调 OnUpdate）。本版 dll 同时携带
  `MOD_YunLan.ModMain`（游戏通道，探针 `YunLan_GameChannel.txt`）与
  原 MelonMod（ML 通道）：游戏通道 Init 后 ML 实例自动让位（不双跑）。
  构建时把 dll 部署到 `ModExportData\【大世界移动事件】云岚仙缘\
  ModCode\dll\`（文件夹名取自 `PackageName.txt` 数据文件，bat 保持纯
  ASCII）；ML 通道本轮仍激活（安全垫）——纯勾选测试先双击
  `ToggleMod.bat` 关掉 ML 通道。cache（加密元数据，决定显示名/简介）
  的静态密钥流已实锤（六样本 XOR＋crib），锻造＝逐文件布局走链，下一步。
- **v7.1.11 对话框第三次实机修复（Fatury IL 全程转写）**：v7.1.10 死于
  `InvalidCastException`——`AddComponent<RectTransform>()` 在运行时**不会**
  把 Transform 转成 RectTransform。正解从 Fatury.dll 真实 IL 逐条转写：
  `new GameObject(name)`（它用了 12 次）→ `AddComponent` 一个 UI 组件
  （Unity 的 RequireComponent 会**原生补上** RectTransform）→
  `GetComponent<RectTransform>()` 再摆锚点。v7.1.9 的 MissingMethod、
  v7.1.10 的 InvalidCast、ML 下 `Assembly.Location` 为空（对话文件/目录
  列表读取报 Invalid path）三案同修：读文件一律改用
  `BaseDirectory\Mods`（写探针一直走它、实证有效）。
- **v7.1.11 GGBH 法医取证＋末端守卫**：deploy 记 `present`、总结却打
  `MISSING` 的同轮矛盾仍未定案（三个假设——双反斜杠正则、清理顺序、
  变量展开——**全被 git 历史与 ord() 实测证伪**：正则五版皆对、清理无辜）。
  改为取证：静态 `%GAMEDIR%` 路径双重判定写日志、构建结束把 Mods 目录
  清单写进 build_log、**总结前守卫式再复制一次**（无论中间被谁删，构建
  退出时 GGBH 必在）；游戏侧 `YunLan_ModsList.txt` 报开局瞬间的真实状态。
  下一轮日志直接点名真凶。
- **v7.1.10 对话框运行时修复（v7.1.9 实机教训）**：Il2Cpp 把游戏没用过
  的构造函数全剥掉了——实机报
  `MissingMethodException GameObject..ctor(string,Type[])`（JIT 在方法首次
  调用时整段炸掉，所以 try/catch 包不住）。修复三原则：① 每个创建策略
  独立成方法，一个成员缺失不会连坐；② 只用实机证明存在的成员（Fatury
  同款：无参 `new GameObject()`、托管泛型 `AddComponent<T>`、
  renderMode/sortingOrder/anchor/color/text/font 等 setter）；③ 字体解析
  单独隔离，没字体也保面板。新增 `YunLan_Diag.txt` 里的 **GameObject
  构造函数清单**（运行时真相）和 `YunLan_ModsList.txt`（开局 Mods 目录
  ＋GGBH 在不在——GGBH 问题的直接证据）。弹窗调用也包进 try，异常必进
  `YunLan_Popup.txt`。
- **v7.1.9 NPC 对话框（本轮新功能）**：移动触发后在屏幕底部弹出
  对话样式的弹窗（Canvas＋Image＋Text 自建，与 Fatury 同一套做法），
  每步换一句、停步约 6 秒自动收起、切场景自动隐藏、DontDestroyOnLoad
  跨场景存活；台词来自包内 `YunLanDialog.txt`（**数据文件，允许中文**，
  格式 `名字|台词`，`#` 注释），改完重新 StartBuild 即生效，文件缺失时
  回退一句英文。字体优先取场景里已有 UI Text，回退内置 Arial；成败与
  字体状态记入 `YunLan_Popup.txt`。同时新增 `YunLan_DramaApi.txt` 探针：
  扫描 Assembly-CSharp 的 Drama/Dialog 类型与方法，为下一步接入游戏
  **原生剧情对话系统**（软甜废同款；Fatury 引用了 UIDramaBase、
  ConfDramaDialogueItem，原版 DramaDialogue 表已到手）做准备。
- **v7.1.9 引用调整**：对话框 UI 需要四个 Unity 模块，全部升为**必选**：
  `UnityEngine.CoreModule`＋`UnityEngine.UI`＋`UnityEngine.TextRenderingModule`
  （Font/TextAnchor/换行模式）＋`UnityEngine.UIModule`（Canvas/RenderMode）。
  后两个是 v7.1.9 首次编译失败的根因——旧代码用不到这些类型所以从没引用；
  参照系＝Fatury.dll 的引用清单（它同样画 UI，实测能跑，模块集完全一致）。
  四者都走元数据体检，实测 CoreModule/UI 选中可读副本，均可编译。
- **v7.1.8 移动检测修复**：`GetPoint()` 返回的代理结构体装箱后
  `ToString()` 只会返回类型名（实机铁证：`YunLan_Tick.txt` 里
  `point=UnityEngine.Vector2Int`），字符串永远不变导致移动永不触发——
  现在**检测改用结构体逐字段 `Equals`**（不依赖 ToString），显示用反射
  取 `x,y` 字段。
- C# 5 语法（老 csc）。改 `ModMain.cs` → 重新双击 `StartBuild.bat`。
- 构建引用顺序（v7.1.6 起**每个候选先做元数据体检**，坏文件自动跳过并
  记 `[ref] ... reject=...`）：Unity* 优先 `UnityDependencies` 官方参考包 →
  `MelonLoader\Managed\`（反混洗代理＝运行时同套）→ 其余已知位置 →
  递归（跳过 cpp2il_out / UnityDependencies 原始副本）→ cpp2il dump
  绝对垫底；最终选中记 `[ref] ... = 路径`，与 `YunLan_Diag.txt` 的
  `g location`（运行时真实路径）对比即可定位引用错位。
  已知坏文件：本机 `MelonLoader\Managed\UnityEngine.CoreModule.dll`
  csc 报 CS0008（v7.1.5 实证），会被自动拒绝——但 v7.1.9 起对话框 UI
  需要 CoreModule＋UI（均为必选），实测会选中 UnityDependencies 官方包
  与 Managed 代理（体检通过），本机不受影响。
