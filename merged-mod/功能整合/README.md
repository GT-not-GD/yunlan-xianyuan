# 功能整合（九模实验版）

这是独立于[【整合】立绘](../【整合】立绘/README.md)的功能包。当前版为 **v1.2.03**（修复 v1.2.02 死代码剥离误删局部变量签名表的问题；v1.2.02 在 v1.2.01 去广告版基础上删除零引用死立绘并剥离 ModCode dll 死代码；v1.2.00 基于 v1.2.0 九模整合）：整个文件夹放进 `ModExportData` 即可运行，配置全部从包内 `ModAssets\` 读取，**不需要向游戏根目录复制或移动任何文件**；`ModExportData.cache` 的版本号与文件夹名一致（`v1.2.03`）。功能摘要依据原模组缓存说明和静态文件分析；v1.2.0 的功能此前已多轮实机日志验证（X 成长面板、传功弹窗、神通入口、无配置类 DirectoryNotFoundException），v1.2.00 起的路径修复需安装后按下方验收清单回测。

## 合并模组

| # | 原模组 | 作者 | 功能摘要 |
|---:|---|---|---|
| 1 | **【功能】Addk1k-大地图操作优化合集** | SolidStateLight | 大地图边缘滚动、按 `R` 切任务/提交普通任务、镜头跳至当前任务目的地等。批量提交不含特殊及剧情任务。 |
| 2 | **【功能】含羞草-小地图任意传送** | 轻抚含羞草 | 按 `M` 打开小地图，等待后双击有传送提示的图标传送。 |
| 3 | **【功能】含羞草-宗门自由存取灵石** | 轻抚含羞草 | 宗主存取宗门灵石，并提供藏经阁秘籍一键全拿。 |
| 4 | **【功能】大妖兽随时打** | sigma | 让若干类别的大妖兽可再次刷新；触发时机因类别不同。 |
| 5 | **【功能】太阳球-我是老板** | 太阳当球踢 | 月结为 NPC 发放突破材料和工资；另有化神之气自定义、道魂复制、建木功法学习、NPC 资质提升（原作者说明默认关闭）等。 |
| 6 | **【功能】熄灭-告别传统八荒** | 熄灭 | 调整掉落、死亡规则、炼丹、先天气运、NPC 属性/天骄、交互精力、双修论道、法宝器灵、突破属性、活动周期和冥妖等。 |
| 7 | **【功能】sigma-成长型功法体系** | sigma | 以经验驱动玩家功法成长：升级功法与词条、快速学习、词条替换、心法传承、功法改名、批量遗忘等；也可按配置让相关资质/属性随经验增长。快捷入口为 `X`。 |
| 8 | **【功能】sigma-道法神通** | sigma | 原作者标为已完成的五种神通：缩地成寸、纵地金光、呼风唤雨、法天象地、袖里乾坤；大地图和战斗中使用 `Y`。描述中列出的其他神通仍属计划内容，不包含在当前实现承诺内。 |
| 9 | **【功能】更真实的NPC称呼** | Güneş | 增加祖父/祖母、岳父/岳母、师公/师母等亲属及师门称呼；使用兼容版，仅改称呼数据，不改原版对话。 |

## 重叠与数据冲突检查

静态功能与 DLL/IL 检查未发现相同的完整功能实现：成长体系面向玩家功法成长，与“太阳球”的 NPC 建木自动学习对象不同；NPC 称呼模组改亲属称谓，与“熄灭”的道号美化不是同一项功能。“道法神通”的“缩地成寸”“纵地金光”在地图瞬移/快速移动体验上与“小地图任意传送”和大地图操作**有部分相似**，本包保留完整道法神通。代码指纹中完全相同的方法体仅出现在各模组自带的 `Example`/测试样例类；排除样例后未发现功能方法体完全重复，扫描到的显式 `HarmonyPatch` 目标也未与旧六模重复。新旧来源之间未发现表格 `id`/`key` 冲突，新来源之间也未发现冲突。上述为静态检查，不代表游戏运行时没有交互；成长体系作者也提示可能与其他秘籍学习类 MOD 或“小辛姐修改器”的立即学习功能冲突。

### 奇遇事件处理

六模版中此前确认的 **24 个 `FortuitousEvent.id` 冲突**（`9001–9009`、`9101–9105`、`9501–9505`、`9601–9605`）仍按原决定处理：保留“大妖兽随时打”的旧行，排除“熄灭”对应的重复行；“熄灭”独有的 26 条（`9401–9426`）继续保留。新增的“道法神通”5 条事件 ID 均不冲突，全部追加。最终 `FortuitousEvent.json` 有 **65 行**，缓存另有 1 条事件记录。

### 沿用的源数据注意事项

- “熄灭”原包同时含 `ModExcel/0双修/RoleTrains.json` 和 `ModExcel/RoleTrains.json`。两处的 `RoleTrains.id=1、4、5` 内容不同，并有 `expAddPara`、`costDay`、`trainsCD` 重复键。这是源模组已有情况；本整合包保留，不擅自改写。若游戏递归读取两份文件，最终取值可能取决于加载顺序，**未实测**。
- “熄灭”的 `ModExcel/LocalText.json` 含未转义的回车控制字符。为并入“道法神通”的本地文本，本次只在原表末尾追加新行；原有文本内容未做格式化清洗，仍保留该控制字符。静态校验采用宽松 JSON 解析，不能据此保证游戏内解析成功。
- 三个新来源的通用 `ModAssets` 说明文件仅换行格式不同，整合包保留一份。

## `ModExportData.cache` 合并清单

缓存 `projectData.desc` 已逐条列出全部九个来源：

```text
合并模组：
1. 【功能】Addk1k-大地图操作优化合集
2. 【功能】含羞草-小地图任意传送
3. 【功能】含羞草-宗门自由存取灵石
4. 【功能】大妖兽随时打
5. 【功能】太阳球-我是老板
6. 【功能】熄灭-告别传统八荒
7. 【功能】sigma-成长型功法体系
8. 【功能】sigma-道法神通
9. 【功能】更真实的NPC称呼
```

## v1.2.03 变更（热修：恢复被误删的 StandAloneSig）

v1.2.02 的死代码剥离把 StandAloneSig（局部变量签名表）整表误判为孤儿删除——局部变量签名只出现在方法头 `LocalVarSigTok` 中、从不作为指令操作数出现，旧保活扫描只查指令，导致所有带局部变量的方法 JIT 时抛 `BadImageFormatException: Invalid method header local vars signature token`（实机加载日志复现 100 次，集中在 MOD_Addk05/a2OmCa/hdUSic）。

相对 v1.2.02 改动 **9 个条目（7 个 dll、cache、预览图）**，其余 **107 个条目逐字节不变**：

| 文件 | 变更 |
|---|---|
| `ModCode/dll/*.dll`（7 个；7NHPzN 无存活头引用故字节不变） | 用修复版 `research/strip_dead_types.py` 重跑同一 strip 行号计划：保活扫描与预检纳入方法头 `LocalVarSigTok`、重映射头内 token；验证电池新增头 token 范围＋签名内容一致性检查。类型/方法剥离与 v1.2.02 完全一致（35 类型/146 方法），StandAloneSig 按需恢复（8 包合计 196 行） |
| `ModExportData.cache` | `ver` → `v1.2.03`、`name` → `【功能】功能整合v1.2.03`、`curUpdateDesc` 更新 |
| `ModProjectPreview.png` | 移除版号字样（此后升版无需再改预览图），版式其余不变 |

ZIP：4,277,769 → **4,274,020 B**，sha256 `1346AD5B…F2D0`，116 条目。

## v1.2.02 变更（删死立绘＋死代码剥离；已由 v1.2.03 修复）

相对 v1.2.01 改动 11 个条目（1 删除、10 修改），其余 106 个条目逐字节不变：

| 文件 | 变更 |
|---|---|
| `Assets/Texture/Game/NPC/banshen/lpSZ0A_熄灭.png` | **删除**（1,045,655 B，全包零引用死立绘） |
| `ModCode/dll/*.dll`（8 个） | 剥离死代码：合计 35 个类型、146 个方法（含嵌套闭包级联、孤儿 StandAloneSig/MethodSpec/TypeSpec 行与随附 CustomAttribute）；文件尺寸不变，全部通过元数据重写验证电池 |
| `ModExportData.cache` | `projectData.ver` → `v1.2.02`、`name` → `【功能】功能整合v1.2.02`、`curUpdateDesc` 更新 |
| `ModProjectPreview.png` | 重新生成（1920×1080）：AI 底图 + PIL 排版左侧标题栏（【功能】金框标签、功能整合大字、v1.2.02、副标题），布局仿【整合】立绘预览；按包内惯例经 `cache_crypto` 加密写入 |

ZIP：5,533,754 → 4,277,769 B（−22.7%）。死代码清单来自 `research/code-optimization.md` 的可达性审计（FINAL4）；
`MapWorldMgrPatch`（内嵌活补丁）与被存活代码 `newobj`/MethodSpec 引用的 `a`/`b`/`c`/`EnumerableHelpers`
经预检回救保留（见 `research/deadcode-plan-v1202.json`）。构建：`research/strip_dead_types.py` 纯 Python
元数据手术（不改 RVA/PE 头），逐 dll 验证行数、名字多重集、全方法体重解析、IL token 补丁与字节 diff 范围。

## v1.2.01 变更（去广告）

相对 v1.2.00 只改动 `ModExportData.cache` 一个条目，其余 116 个条目逐字节不变：

| 文件 | 变更 |
|---|---|
| `ModExportData.cache` | 删除「熄灭」来源的 QQ 群广告弹窗链路：`FortuitousEvent(1836695041)` 触发、`DramaDialogue(-471127815)` 对话、`DramaOptions(-630683082)` 确定按钮、`DramaNpc(-688603428)` 说话人、`LocalText` 三条文本（`Kg7Toent`/`Z8nw1qSr`/`hlUDHPJR`）；`projectData.ver` → `v1.2.01`、`name` → `【功能】功能整合v1.2.01`、`curUpdateDesc` 更新 |

该广告链经确认只存在于 cache：全包 Excel 对上述 id/key/文本零引用；原版「熄灭」模组的
cache items 内容即该链路本身。构建：解密 → 删行 → 紧凑序列化 → 重加密。自验证：非 cache
条目逐字节比对、zip CRC、全包广告关键词扫描为零、未改动的 cache 往返可复现原字节。

## v1.2.00 变更（自包含版）

相对 v1.2.0（`f7f287cd…`）只改动 4 个文件，其余 113 个条目逐字节不变：

| 文件 | 变更 |
|---|---|
| `ModCode/dll/MOD_nOeGHb.dll` | 叠加传功弹窗 NRE 空值守卫（`8d997eb8…`）＋ sole-id 重映射 `nOeGHb→Addk05` |
| `ModCode/dll/MOD_V8F5sl.dll` | sole-id 重映射 `V8F5sl→Addk05` |
| `ModAssets/BasisGrowthExp.json` | 升级 sigma v1.9（`e7c17cfd…`，基础功法升级经验需求归 0） |
| `ModExportData.cache` | `projectData.ver` → `v1.2.00`；`projectData.name` → `【功能】功能整合v1.2.00`（模组面板「名称」行直接带版本号），其余字段逐字节不动 |

sole-id 重映射即「包级根修」：原模组 id 在合并包中查不到，`GetModPathRoot`
退化为游戏根，配置被迫读 `<game>\ModAssets\`；改查包 soleID `Addk05` 后
`GetConfFilePath` 落在包内 `ModAssets\`（与立绘整合 seven 版 `Y83Nsc→Yc6DCu`
同一手法）。构建：`research/build_function_selfcontained.py`（串
`patch_transferexp.py`＋`patch_pathroot.py`），自验证全过（zip CRC、条目清单、
逐条目字节比对、两 dll 的 id 解析）。详见
[`research/pathroot-fix/README.md`](../../research/pathroot-fix/README.md)。

## 下载

- 网页下载：在本目录打开 [`function-collection.zip`](function-collection.zip)，点击 **Download raw file**。仓库为私有仓库，需要登录有访问权限的 GitHub 账号。
- Windows：下载 [`download.ps1`](download.ps1)，安装 GitHub CLI 并运行 `gh auth login` 后，在脚本所在目录运行：

  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File .\download.ps1
  ```

  脚本会校验文件大小和 SHA-256，并保存到桌面；目标文件已存在时不覆盖。下载脚本尚未在 Windows 实测。

- ZIP 大小：**5,533,754 字节**
- SHA-256：`79F5B630ACF22B262BA114DDBE9D6EB29F1E8E6042F86D05A2DDA2C61EFBC9E6`

## 安装与测试

1. 备份存档，解压 ZIP，把其中 `【整合】功能v1.2.03` 文件夹放进游戏的 `ModExportData` 目录（已装旧版时先删除旧的 `【整合】功能v1.2.01` 等版本文件夹再放入，避免多个版本并存）。
2. 停用本包所包含的九个原模组，只启用整合包，避免原模组与整合包重复运行；保留游戏和模组所需的前置环境。
3. 若此前用旧方案把配置放进了游戏根 `ModAssets\`，安装后运行 `research/pathroot-fix/` 的清理脚本（或手动删除其中 3 个已知 json），保持文件只在包内一份；**不要再运行 ModAssets-fix / sigma-v1.9-config 的旧安装脚本**。
4. 在备份存档上测试地图操作、宗门存取、大妖兽刷新、NPC 月结/功法、成长系统的经验与改功法功能、五种已完成神通及其奇遇、NPC 亲属称呼和熄灭的独有调整。注意“道法神通”使用 `Y`、“成长型功法体系”使用 `X`；若其他 MOD 占用相同按键，也要检查。
5. “道法神通”原作者建议卸载前先卸下所有已装备神通、存档后再禁用。若出现异常，禁用整合包并恢复备份；不能保证改过的存档卸载后仍完全兼容。

## 构建与限制

- `research/merge_function_nine.py` 从历史六模成品（Git commit `b4ee0e0`）和三个经 SHA-256 校验的新参考 ZIP 重建 v1.2.0 基底。它合并重复表格路径、枚举表格 `id`/`key` 冲突，并保留六模版既有奇遇冲突选择及 `RoleTrains` 源数据。
- `research/merge_function_entry_nine.cs` 与 `.csproj` 将三个新 `ModMain` 生命周期挂到现有入口 DLL；生成物为 `research/compat/function9/MOD_Addk05.dll`。构建入口 DLL 需要 .NET SDK 与 Mono.Cecil；构建 ZIP 需要 Python、Pillow、Git 历史及三个新参考 ZIP。
- v1.2.03 为热修：修复 v1.2.02 剥离工具遗漏方法头 `LocalVarSigTok` 保活/重映射导致的 `BadImageFormatException`（详见上节与 `research/code-optimization.md` 附录），strip 行号计划不变。
- v1.2.02 为「瘦身」修订：删除零引用死立绘 PNG，用 `research/strip_dead_types.py` 剥离 8 个 dll 的死代码（35 类型/146 方法，清单与回救规则见 `research/code-optimization.md` 与 `research/deadcode-plan-v1202.json`），并重绘 `ModProjectPreview.png`（生成底图 + PIL 标题排版 + `cache_crypto` 加密）；重建 ZIP（根目录改名 v1.2.02、cache 三字段升版），自验证见上节；下方为 v1.2.01 及之前的构建说明。
- v1.2.01 为「去广告」修订：解密 cache → 摘除广告链 → 紧凑序列化重加密 → 重建 ZIP（根目录改名 v1.2.01），自验证见上节；下方为 v1.2.00 及之前的构建说明。
- v1.2.00 由 `research/build_function_selfcontained.py` 在 v1.2.0 之上重建：串行施加 `patch_transferexp.py`（传功 NRE 守卫）与 `patch_pathroot.py`（sole-id 根修），并入 v1.9 配置、改 cache ver；除 4 个声明变更外逐条目字节自检。
- 实机日志已验证（v1.2.0＋既有修复）：配置加载无 DirectoryNotFoundException、X 成长面板与传功弹窗打开无 NRE、奇遇/称呼表加载无新增异常；未实测项包括 Y 神通施放与卸载清理。v1.2.00 新增的 sole-id 路径修复、v1.9 配置与版本号需安装后按验收清单回测。
