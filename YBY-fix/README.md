# YBY 立绘修复（第一轮诊断补丁）

目标：`MOD_Y83Nsc.dll` v0.5.2（Steam 工坊 id＝Y83Nsc，【仙逆】姚冰云·寒凤仙姿）。

症状：装着 YBY 时，**对话界面里主角和所有 NPC 的立绘全部变空白**；
移除 YBY 后恢复正常。Latest-21.log 显示该会话零报错，
说明是静默的共享状态污染，不是异常路径。

## 改了什么

对 `YaoBingYun.NativePortrait` 的两个方法做**原位 IL 替换**
（入口基本块换成 `ret` ＋ `nop` 填充；文件大小不变、元数据不动、
全文件仅 22 字节差异、已验证没有分支跳入补丁区）：

1. `EnsureResources` —— 这是整个 mod 唯一会写入
   「对话立绘管线要读的共享结构」的路径：
   - 向共享 `roleDress` 配置表注入 4 行（id 971026300+，weight=0、active=0）
   - 向 `ResMgr.allRes` 注入模板对象（`Game/Portrait/...` 键＋全小写重复键）
   - 给 `ResMgr.UnloadUnusedAssets` 挂 postfix（资源卸载后回填）
2. `ValidateNativeModel` —— 激活期调一次游戏原生工厂
   `PortraitModel.CreateModel` 再销毁产物（可能留下全局残留）。

其余钩子（立绘取景前缀、帧动画、装备锁、技能 UI 等）均有
`body==971026300` / `YBY.profile` / `Protected()` 门禁，已逐一排查排除。

## 安装

1. 关闭游戏。
2. 把
   `TaleofImmortal\ModExportData\【仙逆】姚冰云·寒凤仙姿\ModCode\dll\MOD_Y83Nsc.dll`
   改名为 `MOD_Y83Nsc.dll.bak`
   （**结尾不能是 `.dll`**，否则 MelonLoader 会把它当第二个 mod 加载）。
3. 把本文件夹里的 `MOD_Y83Nsc.dll` 拷进该 `dll` 文件夹。
4. 启动游戏，随便开一个对话。

## 预期结果 / 下一步

- **对话立绘恢复**（主角＋NPC 都正常）→ 元凶在 `EnsureResources` 内。
  第二轮把它那三个共享写（dress 行 / allRes / unload 钩子）
  逐个放回做二分，定位到单点后再给永久修法。
- **还是空白** → 下一轮换嫌疑：
  `CreateTextureInModelData` 取景前缀 ＋ `CreateAllEquip` 快照前缀。
- **本轮已知副作用**：姚冰云自己的对话立绘可能也空白
  （她的 dress 行不再注入）。世界模型、技能、语音、属性档不受影响。

本文件夹的 `MOD_Y83Nsc.dll.bak` 是未动过的原版。
