# 萧炎 dll `ReplaceSprite.OnOpenUI` 空引用修复（v2）

修复立绘整合包内 `MOD_wD3QSa.dll`（萧炎 dll）在 UI 打开时的 NRE：

```
System.NullReferenceException: Object reference not set to an instance of an object.
  at UnityEngine.Component.get_transform ()
  at ReplaceSprite.ReplaceSprite.OnOpenUI (ETypeData e) [0x0000b]
```

## 根因（已定罪）

- 崩溃栈模块 MVID `1d6ba6bc-5121-4673-8f36-da03d6ac9dd4` ＝本 dll
  （Latest-42/44 的 `ReplaceSprite` 报错均为它）。
- `Init` 把 `OnOpenUI` 挂到游戏 `events.OpenUIEnd`；回调链为
  `e.Cast<T>() → .ui → .transform → GetComponentsInChildren(...)`。
  某些 UI 打开事件里 `ui` 为空（或 `Cast` 结果为空），`.transform`
  直接 NRE。原方法的 try 块从 `ldc.i4.1` 才开始，该链在 try 之外，
  异常穿到 trampoline 层被记录，每次开 UI 触发一次。

## 修复方式（v2：双空值守卫＋方法体迁移）

1. 在 `Cast` 之后与 `.ui` 之后各插入一组
   **`dup; brfalse → 末尾 pop;ret`**（每组 6 字节，长形式跳转）：
   - 值非空：`dup` 留下原值，`brfalse` 只吃掉副本，后续
     `callvirt` 正常拿到栈上的值——**栈平衡，指令合法**；
   - 值为空：跳到方法末尾的 `pop; ret` 小段，弹掉自己的副本后返回。
   原有指令、分支相对位移、EH 范围整体 +12 同步平移，正常路径行为不变。
2. 补后的方法体共 328 字节（code_size 298，maxstack 6），
   `OnOpenUI` 原位置放不下 → 整体迁移到 `.reloc` 段尾部的文件对齐余量
   （VA `0xA00C`，file `0x5A0C`），并给 `.reloc` 节追加
   `MEM_EXECUTE|CNT_CODE` 特性、VirtualSize `0xC → 0x154`
   （SizeOfImage 不变；重定位目录仍只读前 12 字节，与新体不重叠）。
   `MethodDef.RVA` 就地改写，原位置留 5 字节 `br` 跳板。
3. **全方法逐指令栈模拟验证通过**（工作流：解析 metadata 得每个
   call/callvirt 的入参/返回数，工作清单法传播栈深，断言无下划线、
   无深度冲突、`ret`/`endfinally` 处深度为 0）——两个构建输入
   回读均为 0 problem。

### 为什么是 v2（实测两轮的教训）

- **v1（`2669d612…`，已废弃）**：判空用裸 `brfalse`，它会把
  `Cast`/`.ui` 的返回值**弹掉**，下一条 `callvirt` 面对空栈 →
  游戏报 `InvalidProgramException: IL_000b: callvirt …`（每次开 UI）。
  Latest-45 的 `callvirt 0x0` 另叠加了裸 dll 传输损坏（token 被清零）。
- **v2**：`dup` 保住值、空值走专用 `pop;ret` 出口，栈模拟全绿。

## 交付物

- **`MOD_wD3QSa.zip`（推荐下载）**——ZIP 自带 CRC，传输损坏能被立刻发现；
  内含修复版 dll。
- `MOD_wD3QSa.dll`——裸字节文件，SHA-256 见 `SHA256.txt`。
- **`install.ps1`（推荐安装方式）**——自动校验源文件哈希、报告游戏内
  当前文件是「v2／v1 废版／原始版／未知损坏版」、备份后复制、装完复检。

## 安装（推荐：脚本一步到位）

1. 下载 `MOD_wD3QSa.zip` 并解压（不要经任何文本模式工具中转）。
2. 在解压目录打开 PowerShell 执行：
   ```powershell
   .\install.ps1
   ```
   （游戏不在默认盘符时加 `-GameDir "...\TaleofImmortal"`）
3. 完全重启游戏。

手动方式：解压后 `Get-FileHash .\MOD_wD3QSa.dll -Algorithm SHA256` 必须等于
`63A28BEE84A2A6B6EE6C4F895FF26A756E4ADDBB194F7F76FC6ACE912E960005`，
再覆盖 `ModExportData\【整合】立绘\ModCode\dll\MOD_wD3QSa.dll`。

## 校验

| 项 | 原版（包内 seven 版） | 修复后 v2 |
|---|---|---|
| 大小 | 23552 字节 | 23552 字节 |
| SHA-256 | `a932ed9475f7f9aa…` | `63a28bee84a2a6b6…` |
| OnOpenUI RVA | `0x2D58` | `0xA00C` |
| 跳板 | — | 原位 `br 0xA00C` |
| 守卫 | — | `dup; brfalse → 0x128`（`pop; ret`）×2 |
| 新体头部 | — | `ldarg.1; call Cast; **dup**; **brfalse**; get_ui; **dup**; **brfalse**; get_transform…` |
| code_size / maxstack | 284 / 5 | 298 / 6 |
| EH（raw） | try `0x1C..0x111` finally `0x111..0x11B` | try `0x28..0x11D` finally `0x11D..0x127` |

两个构建输入（root `d533893a…`、seven `63a28bee…`）均已同步打好补丁，
后续重新打包自动携带本修复。原版备份＝git 历史（本目录与 compat 的上一提交）。
