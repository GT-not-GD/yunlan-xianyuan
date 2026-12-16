# 萧炎 dll `ReplaceSprite.OnOpenUI` 空引用修复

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

## 修复方式（双空值守卫＋方法体迁移）

1. 在 `Cast` 之后与 `.ui` 之后各插入一条 `brfalse → ret`（长形式，
   共 10 字节）：任一为空直接返回，不再往下走。原有指令、分支
   相对位移、EH 范围整体 +10 同步平移，正常路径行为不变。
2. 补后的方法体共 324 字节，`OnOpenUI` 原位置放不下 → 整体迁移到
   `.reloc` 段尾部的 496 字节文件对齐余量（VA `0xA00C`，4 对齐），
   并给 `.reloc` 节追加 `MEM_EXECUTE|CNT_CODE` 特性、VirtualSize
   `0xC → 0x150`（SizeOfImage 不变；重定位目录仍只读前 12 字节，
   不受影响）。`MethodDef.RVA` 就地改写，原位置留 5 字节 `br` 跳板。
3. 全文件仅 5 处改动：`.reloc` 节头 2+4 字节、跳板 3 字节、
   MethodDef RVA 2 字节、新方法体 320 字节。MVID、大小（23552 B）、
   其余方法全部不动。

## 安装

用本目录的 `MOD_wD3QSa.dll` 覆盖游戏里：

```
ModExportData\【整合】立绘\ModCode\dll\MOD_wD3QSa.dll
```

（本文件＝整合包内版本，含资源根路径调整，sha 见下表。）
完全重启游戏生效。

`research/compat/MOD_wD3QSa.dll` 与 `research/compat/seven/MOD_wD3QSa.dll`
两个构建输入也已同步打好补丁，后续重新打包自动携带本修复。

## 校验

| 项 | 原版（包内 seven 版） | 修复后 |
|---|---|---|
| 大小 | 23552 字节 | 23552 字节 |
| SHA-256 | `a932ed9475f7f9aa…` | `2669d612d0da9f49…` |
| OnOpenUI RVA | `0x2D58` | `0xA00C` |
| 跳板 | — | 原位 `br 0xA018` |
| 新体头部 | — | `ldarg.1; callvirt Cast; **brfalse**; get_ui; **brfalse**; get_transform…` |
| EH（raw） | try `0x1C..0x111` finally `0x111..0x11B` | try `0x26..0x11B` finally `0x11B..0x125` |

原版备份＝git 历史（本目录与 compat 的上一提交）。
