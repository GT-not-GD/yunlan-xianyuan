# il2cpp 静态破解进展（2026-12-04）

目标：GameAssembly.dll 内定位 ModExportData.cache 的解密实现 → 重建全文件 keystream → 自有身份 cache。

## 已固化的基础设施（全部可复现）

### 1. CodeGenModule（方法指针数组）
- 结构在 `/tmp/modkit/GameAssembly.dll` fileoff `0x626e3c0`：
  - `+0x00` name ptr → `0x186270050` = "Assembly-CSharp"（fileoff 0x626e450）
  - `+0x08` methodPointersCount = **88909**
  - `+0x10` methodPointers → VA `0x186969000` = **fileoff `0x6966600`**（.data 起点）
- `entry[i]` = 8B VA，**不按地址排序**，按方法定义序。
- 注意：entries 可为共享薄壳（`xor edx,edx; jmp shared`），多个 entry 可同指。

### 2. 真身 global-metadata.dat 方法表
- MethodDef 表：off `0x1caa47c`，**行宽 32B，Name 在 +0**（str heap off `0x19dfe64`），总行 139476。
- **W（Assembly-CSharp 方法窗起点）= 50567**（ACS＝最后镜像，139476-88909）。
  - 校准1：LoadMod 真行 **53317**（邻域 Init/Destroy/LoadAllMod/TestModNew/GetModProjectData/GetModPathRoot/IsLoadMod 与 dummy 完全同序）→ local = 53317-50567 = **2750**。
  - 校准2：DecryptBytes 真行 **138662**（dummy 邻域 ReadKeyEncryptors/.../get_IsXor/Create... 序列全中）→ local = **88095**。
  - 校准3：entry[88096] = get_IsXor = 平凡 getter 形 ✓。
- dummy（Assembly-CSharp.dll）行号与真身**分域不同偏移**（dummy 裁剪 35251/88909），不可混用；dummy 里 LoadMod=#1856、DecryptBytes=#45274（旽数字42874作废）。

### 3. 关键 native 地址
- LoadMod：entry[2750] = `0x1846f9940`（薄壳 `xor edx,edx; jmp 0x18348f400`）→ `0x18348f400`（静态链+store → 尾调 `0x182eb2510` → 尾调 `0x1802eff80`）→ 仍在包装链上，**未到文件IO/解密**。
- LoadAllMod/TestModNew/IsLoadMod 同族薄壳（entry[2749]/[2751]/...）。
- DecryptBytes#1：entry[88095] = `0x1827a4910`（构造 struct{data, transform}；transform=`0x185135a30`，其本体＝icall/委托解析包装，带 "UnityEngine..."、"SteamAPI_..." 名称串——**疑似偏航，待复核参数流**）。
- DecryptBytes#2：entry[88096] 邻 `0x1827a49d0` = `mov rcx,[rdx]; xor edx,edx; jmp 0x185148aa0`。
- get_IsXor：entry[88096] 实为 trivial getter（`0x1827a49d0` 同区）——**注意行88095/88096 的准确对应要再核**（DecryptBytes×2 = 行138662/138663 → local88095/88096）。

### 4. 字面量使用点（缓存路径）
- StringLiteral 表：off `0x100`，8B/项；数据区 off `0x352028`。
- 重要索引：110752=`ModExportData.cache`（裸名）、19866/19869/19870=`../*/ModExportData.cache`、19900=`/DLCCacheData.cache`、19931-19935=路径族、19712-20000=巨型 Init 方法字面量段。
- 使用簇仅两处：
  1. **巨型方法** fileoff `0x420590`-`0x447300`（~155KB，init-check@0x42059a，疑 `Init` cctor，含对话+路径+模板 289 字面量，字段赋值式 `call 0x1861fccb0`+`call 0x1802b1000`）——其入口指针在 fileoff `0x6c33e70`（另一张表，非 methodPointers）。
  2. **日志簇** fileoff `0x1961a6d`-`0x19640bf`（`mov edx, idx` + `call 0x185361dd0` + `call 0x180002110` level=6，疑 LoadAllMod 扫描日志）。
- `mov edx,110752`（裸名）全文件无 imm 引用。

### 5. 其他工具/事实
- `research/netmeta.py`：`parse()` 用 `sys.argv[2:]` 当名字过滤器——**import 时必须先设 `sys.argv=[..., '']`**，否则 results 为空。
- System.Random..ctor = VA `0x184b2add0`（MSEED=161803398 唯一命中 fileoff 0x4b2968a），Sample=`0x184b2adb0`，InternalSample=`0x184b2a9a0`；ctor 外部调用点 6 个，**种子全为动态（字段/寄存器），无恒定种子**；classic LCG 常数（1103515245/1664525/214013）全文件 0 命中。
- 暴力线结论：v1、v2（Sample()*255 协议）、LCG fam0-7 **全域无命中**；v3-v5 套件已重启（variant35-suite）。
- modkit Assembly-CSharp.dll = Cpp2IL dummy（方法体剥空），**分析一律用真身 global-metadata.dat + GameAssembly.dll**。

## 下一步（按优先级）
1. 复核 DecryptBytes#1 参数流 / disasm `0x185148aa0`（overload2 尾目标）——找真 XOR 循环。
2. 若包装链死循环：对日志簇函数（0x1961xxx 区）做全 call 目标反汇编，人工挑文件IO→解密→JSON 顺序。
3. XOR 循环定位后：读 keystream 生成逻辑（种子/表）→ 重建全文件 ks → 解 425B 样本 → 换自有身份。
4. 等待 v3-v5 /（若再无命中）MT19937 第三梯队。
