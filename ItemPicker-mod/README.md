# 【测试工具】道具提取 · ItemPicker

独立小模组（**与 YunLan-mod 完全分开**）：打开一个 UI 浏览**游戏全部道具**，搜索并点击卡片，道具**直接进背包**。

## 用法

1. 双击 `build.bat`（自动找游戏目录、编译、打包进 `ModExportData\【测试工具】道具提取`）
2. 启动游戏 → 模组列表 → **勾选「道具提取」**
3. **屏幕右上角出现「道具提取」米黄色按钮**，点击即开窗（学 MUSI 衣柜入口，不用快捷键；F9 仍可作为备用开关）
4. 右上搜索框按**名称或 ID** 过滤；**点击卡片**＝道具入包（左下角计数 + 屏幕提示「已获得：xxx」）
5. 滚轮/拖动翻页；点 X、入口按钮或点窗外关闭

## 说明

- **帧驱动**：游戏通道只回调 `Init/Destroy`（v1.1.0 实测无 `OnUpdate`），故 v1.2.0 用 Fatury/MUSI 同款
  `ClassInjector.RegisterTypeInIl2Cpp` 挂载托管 `MonoBehaviour.Update` 驱动每帧逻辑（探针 `tick driver attached`）
- 入口按钮**不挂 onClick 委托**（Il2Cpp 下 `UnityAction` 构造缺失，v1.1.0 实测 `MissingMethodException`），
  改为帧驱动里的原生鼠标位命中，`raycastTarget=false` 不挡游戏 UI
- 入包走游戏自己的背包 API（`propData.AddProps(id, 1)`，与社区 WUnitHelper 同路），任意道具均可
- 数据每次开窗前从 `conf.itemProps` 全量读取（约 3000+ 行），名字来自 `LocalText`
- 图标：启动时探测游戏的取图 API（日志 `icon probe:` 行）；探测不到则卡片仅显示名称/ID（不影响入包）
- 包内附带 `UnityEngine.InputLegacyModule.dll`（与 Fatury 同法），保证 Input 调用在游戏通道可解析
- 纯游戏通道（ModExportData checkbox），**不装 MelonLoader Mods、不碰 YunLan 的任何文件**

## 探针

`MelonLoader\ItemPicker.txt`：

- `game channel Init OK` ＝模组被游戏加载
- `tick driver attached` ＝MonoBehaviour 帧驱动已挂载（v1.2.0）
- `entry built font=...` ＝右上入口按钮已创建（字体 null 会在 5 秒后自动重试）
- `tick #1 (frame driver alive)` ＝第一帧回调到达（**缺失＝驱动没生效**）
- `window built pool=42 font=...` ＝ UI 构建 + 选用字体
- `data loaded items=NNN nameKeys=NNN ms=NN` ＝道具表读取
- `icon probe: BOUND ... / none found ...` ＝图标 API 探测结果
- `grant ok id=... total=N` ＝入包成功
