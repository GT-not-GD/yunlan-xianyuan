# 【测试工具】道具提取 · ItemPicker

独立小模组（**与 YunLan-mod 完全分开**）：打开一个 UI 浏览**游戏全部道具**，搜索并点击卡片，道具**直接进背包**。

## 用法

1. 双击 `build.bat`（自动找游戏目录、编译、打包进 `ModExportData\【测试工具】道具提取`）
2. 启动游戏 → 模组列表 → **勾选「道具提取」**
3. **打开游戏背包时，右上角出现「道具提取」米黄色按钮**（v1.4.0：不常驻，背包关了就隐藏）→ 点击开窗
4. 右上搜索框按**名称或 ID** 过滤；**点击卡片**＝道具入包（左下角计数 + 屏幕提示「已获得：xxx」）
5. 滚轮/拖动翻页；点 X、F9 或点窗外关闭（F9 为备用开关）

## 说明

- **帧驱动＝Fatury 原路**：`Init` 里 `g.timer` → `TimerMgr.Frame(委托,1,1)` 注册每帧回调（探针 `frame hook OK via op_Implicit`，v1.3.0 实测命中），静态单次注册＋实例走 `inst`，Destroy 后自动静默
- **背包联动显隐（v1.4.0）**：反射枚举 `UIType` 静态字段，按 bag/item/box 等关键词筛选候选，经 `UIMgr.GetUI` 查实例 `activeInHierarchy`；找不到类型时回退为常驻（探针 `bag fields:` 列出全部字段便于校准）
- **点击命中**：纯数学矩形（不走 `GetWorldCorners`——il2cpp 门面签名不匹配会抛 MissingMethod），`raycastTarget=false` 不挡游戏 UI
- **字体**：优先偷游戏现有 `Text.font`（YunLan 已验证配方），其次内存 Font 扫描＋CJK 偏好，5 秒重试直到赋值成功（探针 `entry font set <name>`）
- 入包走游戏自己的背包 API（`propData.AddProps(id, 1)`）；数据每次开窗从 `conf.itemProps` 全量读取；图标探测失败仅影响卡片图片
- 包内附带 `UnityEngine.InputLegacyModule.dll`；纯游戏通道，**不碰 YunLan 的任何文件**

## 探针

`MelonLoader\ItemPicker.txt`：

- `game channel Init OK` ＝模组被游戏加载
- `frame hook OK via ... -> TimerMgr.Frame` ＝每帧回调已注册
- `tick #1 (frame driver alive)` ＝第一帧到达
- `bag discover: uitype=... getui=...` / `bag fields: ...` / `bag candidates: ...` ＝背包检测配置（v1.4.0）
- `pill show` / `pill hide` ＝按钮显隐切换（应与背包开关同步）
- `entry built font=...` ＝按钮创建；`entry font set <name>` ＝字体落位
- `window built / data loaded / icon probe / grant ok` ＝开窗、数据、图标、入包
- `tick EX #N ...` ＝帧回调异常（前5次＋每300次记录一次）
