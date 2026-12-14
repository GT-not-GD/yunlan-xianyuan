# 道具提取 (ItemPicker) — 独立全道具 UI 模组 · v1.5.4

ModExportData 通道的「道具提取」独立工具模组：打开一个 UI，里面有**全部游戏道具**，选中即可直接取得放进背包。

## 入口（v1.5.0：复刻 MUSI 更衣入口）
- **面板嵌入式按钮（v1.5.3＝游戏代码定位）**：Harmony 后置补丁 `UIPlayerInfoProperty.UpdateUI` →
  从锚点向上 walk 找 `UIPlayerInfo` 面板组件 → **反射其 `textPropTitle1` 属性（＝物品页"装备道具"分组
  标题，游戏代码实锤）**，文字校验后按钮居中挂其正上方 (0,6) 64×64；失败则从面板根 BFS 找"装备道具"
  Text（预算 2500）→ bag 节点搜索 → 锚点左侧兜底；**物品页懒初始化时 Tick 每秒重试**（`equip retry #N`），
  成功后 `equip anchor relocated`。字体偷锚点 `Text.font`（缓存 `panelFont`），关面板 `DestroyUI` 清理。
- 点击＝**复刻 MUSI/Fatury 更衣脚本**（v1.5.4）：`AddComponent<Button>()`＋`targetGraphic`＋
  `raycastTarget=true`＋`onClick.AddListener(new UnityAction(EntryClick))`——与两模组的
  `Action→op_Implicit→AddListener` 最终委托状态相同（op_Implicit 只是 Unity 程序集内的纯托管包装），
  且能在本机 UnityDependencies（无 op_Implicit 声明）下编译；点击由游戏 EventSystem 射线判定，
  数学轮询已删。**无任何快捷键，唯一入口＝点图标**（F9 已移除）。
- **F9 仍为备用开关**（锚点缺失等异常时兜底）。
- 右上常驻 pill **已移除**（v1.4.0 遗留）。

## 核心
- 全量 `conf.itemProps` 数据 + `conf.localText` 中文名（中文仅以 \uXXXX 转义出现在源码）
- 窗口可拖动、滚动、搜索（每帧读 InputField.text）
- 42 cell 池，图标缺失降级为纯文字（icon 空探测已加）
- 取道具走 `g.world.playerUnit.data.unitData.propData.AddProps(id, count)` 反射
- 提示＝`UITipItem.AddTip(text, 1f)`；toast 失败原因落日志 `ItemPicker toast EX`
- 帧驱动＝**已验证**：`g.timer.Frame(Action,1,1)`，探针 `frame hook OK via op_Implicit`
- 点击命中＝原生鼠标位移＋0.3~0.5s 节流＋15px 位移阈值（无 UnityAction/onClick——实测不可用）

## 探针（`MelonLoader\ItemPicker.txt`，按序读）
```
game channel Init OK (ModExportData, checkbox)   ← ModExportData 通道+勾选=激活
patch: UpdateUI postfix installed                ← Harmony 挂上 UpdateUI（入口前提）
frame hook OK via op_Implicit -> TimerMgr.Frame  ← 每帧驱动已装
tick #1 (frame driver alive)                     ← 驱动已在跑
entry click wired: Button.onClick + new UnityAction            ← 真 Button 接线成功（v1.5.4）
equip anchor via title1 text=装备道具                           ← 字段级命中装备道具标题（最佳）
equip anchor pending: <原因>                                    ← 尚未就绪，Tick 每秒重试
equip anchor relocated via <原因> node=<名>                     ← 重试后迁移成功
panel entry built anchor=... node=<节点> place=equip/bag/head   ← 入口建成
bag node candidates: ...(t1,d2,lv3)              ← 背包节点候选（校准用）
bag node chosen: <name> tier=1 depth=2           ← 实际挂载点
entry hit probe: mode=<0/1/2> rect=x,y-x,y mouse=x,y ← 点击坐标系诊断
panel entry released                             ← 关面板时清理
data loaded rows=7007                            ← 全道具数据
icon probe: n=7007 fail=0                        ← 图标加载统计
patch EX / panel entry EX / entry hit EX         ← 补丁/建钮/点击诊断（正常应为零）
```

## 构建
- 在游戏目录运行 `build.bat`：自动定位 `Assembly-CSharp.dll`、用 `csc` 编译
  `ItemPicker-mod\ModMain.cs` → `ItemPicker-mod\bin\Release\ItemPicker.dll`
- 依赖 DLL 自动从 `MelonLoader\` 与游戏 `Managed\` 收集（含 0Harmony）
- 资源源码目录：`ItemPicker-mod\`（与 YunLan-mod 完全分离）
- **zip 必须包含 `ModExportData.cache`**（mod 卡数据）；校验＝zip 内文件数＋`ItemPicker.dll` 大小
- 重新加密 cache：`python3 research/cache_crypto.py e <明文json> <输出cache>`

## 文件
- `ItemPicker-mod/ModMain.cs`（C#5，纯 ASCII 中文全走 `\uXXXX`，CRLF）+ `build.bat` + `ModExportData.cache`
- `AssemblyInfo.cs` / `ModMain.csproj` / `PackageName.txt` / `README.md` / `game_path.txt`
- 交付 zip：`ItemPicker-mod/ItemPicker-mod-v1.5.1.zip`（8 文件）
