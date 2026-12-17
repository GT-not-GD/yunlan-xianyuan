# 功能包代码优化审计（v1.2.01 → 下一版）

> 日期：2026-12-04 ｜ 分支：`arena/c55bbba1-yunlan-xianyuan`
> 审计对象：`merged-mod/功能整合` 包内 `ModCode/dll/` 全部 8 个 dll（334 KB IL）
> 分析工作区：`/tmp/feature-audit/`（`deadcode-FINAL2.json`＝最终结论数据）

## 一、结论摘要

| 类别 | 结论 | 收益 |
|---|---|---|
| **死资源** | `Assets/Texture/Game/NPC/banshen/lpSZ0A_熄灭.png` **1,045,655 B 零引用**（v1.2.01 删广告行后彻底无人读） | **包体积 −19%**（5.53 MB → 4.49 MB） |
| **死代码** | **23 个类型 / 106 个方法** 高置信死代码（详见清单） | 运行时收益≈0（死代码从不执行）；卫生/审计价值 |
| **Addk05 超级入口** | ＝设计如此（单入口＋`combined_*` 手动引导），**不是**双重 Init | 悬案澄清（见 §5） |
| **运行时性能** | 未发现可优化热点：模组代码量小、无自研热循环；A\*（V8F5sl PriorityQueue）、补丁链均为游戏侧调用 | 无 |

**可动的真金白银只有死立绘那 1 MB。** 死代码剥离受沙箱工具链限制（见 §6）。

## 二、高置信死代码清单（23 类型 / 106 方法）

判定标准：从入口根（ModMain 全方法、Harmony 属性父类、虚方法、访问器、MethodImpl 实现侧）做**可达性标记-清除**，叠加签名/泛型/字段边；死类型须「类型零引用 **且** 全部方法不可达 **且** 无存活签名引用」三重满足；再经原始字节反查（4-byte token 全文件搜索）逐个复核。

| dll | 死类型 | 方法数 | 证据要点 |
|---|---|---|---|
| 7NHPzN / Addk05 / a2OmCa / hdUSic / t9Gylm | `Example`、`ExampleTestMono`（各） | 12+2 ×5 | SDK modkit 模板脚手架；零调用、零字符串、非入口；仅模板内部互调（TestEvents→OnUnitHitDynIntHandler） |
| nOeGHb | `Example`、`ExampleTestMono` | 12+2 | 同上 |
| nOeGHb | `Constants` | 1+12 字段 | MaxGrade/LevelRed 等12常量：IL 零引用（原始 token 反查＝仅 #~ 表列巧合）、字符串/数据文件零引用 |
| V8F5sl | `Example`、`ExampleTestMono` | 12+2 | 同模板；method172 的 token 仅出现在模板自身体内 |
| V8F5sl | `patch.MapWorldMgrPatch`、`patch.WorldUnitDataPatch` | 1+1 | **无任何 [HarmonyPatch] 属性**（CA 父类全表核对）、零引用＝从未注册的废弃补丁；同包其余7个补丁类均有属性且存活 |
| V8F5sl | `Constants` | 1+7 字段 | ModSoleID/ModNs/NoMonstLuckId 等：字段 token **全文件原始搜索＝零** |
| V8F5sl | `Utils.SR`、`Utils.ArrayEx` | 0+0 | vendored 库残留：全部字段 token 全文件零出现 |
| TaiYangQiu | `enums.SkillType`、混淆类 `a`(row26)、`b`(row27) | 0+2+2 | 混淆器残留：全边零引用（修正4096截断后 `CoupleUpgrade.a` 的真实引用已正确识别，row7/8 已排除） |

**合计：8×Example(96) + 8×ExampleTestMono(16) + Constants×2(2) + 废补丁×2(2) + SR/ArrayEx(0) + 混淆3类(4) ≈ 106 方法**（明细见 `/tmp/feature-audit/deadcode-FINAL2.json`）。

## 三、保守保留（「疑似死但不动」）

| 项 | 保留原因 |
|---|---|
| nOeGHb `ExpSource`、`MartialActionFastStudy`、`Util` | 类型死但有存活签名引用/部分方法可达，或反射残留风险；`MartialUtil` 实测**活**（TransferExp/TrainMartial 等6处调用） |
| nOeGHb `<>c`(row35)、`__StaticArrayInitTypeSize=12` | 前者边界翻转（修正压缩码后出现存活边）；后者＝`<PrivateImplementationDetails>` 字段签名依赖（`061180fc`→TypeDef63），剥了必坏 |
| V8F5sl `ConfModShenTong*` POCO、`ShenTong*` 类、`ModUITool`、`PlayerUtil`、`EnumerableHelpers`、`PriorityQueue` 内部类 | JSON/序列化/泛型签名/虚分派保守规则命中 |
| TaiYangQiu `InitConfig`→`FileUtil` 链、`AptitudeSort`、混淆 `a`(row8)、`c`(row28) | `ModMain.Init→InitConfig.Init→FileUtil.ReNameFile/BytesFile` 实链存活；`GradeLevel` 数据文件字符串引用 |
| ModMain 全部方法、`.cctor` | 反射入口，绝对保留 |

## 四、死代码扫描的假阳性规则库（后续扫描直接复用）

1. **Harmony 补丁类**：带 `[HarmonyPatch]`（类或方法级）＝反射调用 → 属性父类必为根。**但无属性的补丁类＝真死**（本包即命中2个）。
2. **JSON POCO**：get/set/ctor 由 Newtonsoft 反射调用 → 访问器必为根；类型名出现在数据文件＝反射构造。
3. **虚方法 override**：调用点 token 打在基类 → 虚/抽象方法必为根；接口实现查 MethodImpl 表。
4. **签名/泛型引用**：字段/方法签名、TypeSpec(0x1B)、MethodSpec(0x2B) 实例化参数里的 TypeDefOrRef 是**压缩编码**——必须按 ECMA `(b0&0x3F)<<8` 解，且 **TypeSpec/MethodSpec 操作数是表行号不是 blob 偏移**。
5. **ldtoken/字段边**：`ldtoken type`、字段 token(0x04) → 声明类型为根。
6. **死代码内部互调**不能算活边（Example.TestEvents→handler 属于死子图）→ 必须从根做可达性，不能做「全引用」扫描。
7. **方法体读取缓冲 ≥1 MB**：4096 会截断16KB 大方法（TaiYangQiu `CoupleUpgrade.a` 实例）造成级联假死。
8. **行对象 id() 不稳定**：类型/方法行匹配用「名字+Rva」或 enumerate 序号，勿用 `id(row)` 跨访问比对。
9. CA blob 里 `typeof()` 序列化为**字符串**不是 token → 勿做松散 token 扫描（会产生随机假根）。
10. 手写 IL 跳步不可行（失同步）→ 一律 dncil。

## 五、Addk05 超级入口（+512 B 之谜 & 双开悬案）

- 包版 `MOD_Addk05.dll` 比参考版多 **7 个 AssemblyRef**（全部兄弟 dll）＋21 个 `ModMain::.ctor/Init/Destroy` 跨程序集 MemberRef——**唯一比参考多 +512 B 的 dll**，即 Init/Destroy 手动 `new child.ModMain(); child.Init()` 的引导代码。
- 与 `research/merge_function_entry_nine.cs` 吻合：合并脚本创建 `combined_MOD_*` 字段挂子 ModMain 实例；**子 dll 必须留在包内**（AssemblyRef 解析需要），但**生命周期只由入口拉起一次**。
- cache `modNamespace=MOD_Addk05` ＝加载器按命名空间定位唯一入口 dll；生态内六模组原包即此模式（脚本注释 "six-mod host"），立绘包同款。**双重 Init 排除**；「Duplicate Mod 双开之谜」更可能是**同时安装了独立版与整合包**导致，后续遇到再验证。

## 六、剥离可行性（沙箱限制）

沙箱无 .NET 运行时/Mono（nuget.org 不通，dotnet/mono 均无）；pypi `dotnetfile` 仅字节级补丁、不能重排 #~ 元数据表 → **完整删除类型不可行**。选项：

- **A. 报告留档（默认建议）**：死代码不执行，运行时零收益；清单已可复核。
- **B. Mono.Cecil 剥离脚本**：仿 `merge_function_entry_*.cs` 出一个 `strip_dead.cs`（按本清单删23类型），在有 dotnet 的机器上跑——可得真正瘦身（估计 −8~15 KB/334 KB）＋元数据清洁。
- **C. 包内 body 置空**：沙箱内可把死方法体改写为 `ret`（void 方法）——文件字节数不变（原地打补丁），仅消灭指令流，收益基本是象征性的。

## 七、建议动作

1. **删 `lpSZ0A_熄灭.png` → v1.2.02**（−1.04 MB，唯一实打实收益；删后广告链资产零残留）。
2. 死代码按 §6 选 A/B/C。
3. 本报告即审计交付；工具链沉淀在 `/tmp/feature-audit/`（`ilscan2.py`＝dncil 全量扫描器、`deadcode-FINAL2.json`＝结论数据）。
