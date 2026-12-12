# il2cpp 静态破解进展（2026-12-04，第二轮）

目标：GameAssembly.dll 内定位 ModExportData.cache 的解密实现 → 重建全文件 keystream → 自有身份 cache。

## 已固化的基础设施（全部可复现）

### 0. 节表与地址换算（修正版，重要）
- imagebase = `0x180000000`；7 节：
  - `.text` va0x1000 raw0x400 sz0x2AF400 → fileoff = rva **-0xC00**
  - `il2cpp`（主码段）va0x2B1000 raw0x2AF800 sz0x5FBDC00 → fileoff = rva **-0x1800**
  - `.rdata` va0x626F000 raw0x626D400 → fileoff = rva **-0x1C00**
  - `.data` va0x6969000 raw0x6966600 → fileoff = rva **-0x2A00**（⚠ 早前部分脚本误用 -0x1800，凡 .data 换算须用 -0x2A00）
  - `.pdata/.fptable/.reloc` 余量。
- il2cpp 段内 VA↔fileoff = ±0x1800（此段内旧换算正确）。

### 1. CodeGenModule（方法指针数组）
- 结构 fileoff `0x626e3c0`：`+0x00` name ptr（'Assembly-CSharp.dll'）、`+0x08` count=88909(u32)、`+0x16` 处… 实际 `+0x10` u64 = methodPointers（**count@+8 u32，数组指针@+16 u64**）。
- **全部模块已枚举**（结构同布局，.rdata 扫 name→'*.dll'+count+数组∈.data）：
  - Assembly-CSharp count88909 arr rva0x6969000
  - **mscorlib count12013 arr rva0x6b693c0**
  - firstpass3078、Newtonsoft.Json2327、System3758、System.Core3209、Xml6741、InputSystem5686、
    GameConfPack2 **63** arr rva0x6c367b0、GameConfPack335、DOTween1000、Burst81 等 ~60 模块全表见脚本。
- **entry 数组按地址升序**（同邻域 entry VAs 递增）——与 metadata 行序不同构，行↔entry 直接减 W 的映射在尾部失准（get_IsXor 形状矛盾未解）。

### 2. global-metadata.dat 结构（本轮破解）
- header 自 p=8 起 (offset,count=u32 对)：t0 stringLiteral@0x100、t1 stringLiteralData@0x352028、
  **t2 字符串堆@0x19dfe64（NUL 分隔，非长度前缀！）**、t5 MethodDef@0x1caa47c 行宽32 name@0 总139476行。
- **TypeDef = t19：off `0x2443514`，行宽 88，22168 行**（name_idx@0、namespace_idx@4 验证通过）。
- **stringLiteral 行布局＝ (length u32, offset u32) 长度在前**（idx110752 → 'ModExportData.cache' 验证）。
  - 取串：`ln,off = <II>@(0x100+idx*8); data @ (0x352028+off, ln)`。

### 3. 字面量索引（mod 路径族，全部实证）
- 110752=`ModExportData.cache`（裸名）、110793=`Mod_`、110794=`Mod_LoadData`、110278=`MelonLoader/Managed`、142578=`\\MelonLoader\\Managed\\`
- 19865..19947 路径后缀族（步长不均）：`/../../..`、`/Assets`、`/Atlas/CommonMapGrid/`、`/CacheData/DataGloble.cache`、
  `/DLCCacheData.cache`、`/Forehead/`、**`/MelonLoader/GGBH_MOD_LOAD_COMPLETE.txt`**、`/MelonLoader/Managed/Assembly-CSharp.dll`、
  `/Mod/modFQA/…`、`/ModCode`、`/ModExcel`、`/ModExportData`、`/ModExportData.cache`(19935)、`/ModProject/`、`/ModRes/…`、`/Mod_`(19946)
- 使用者仅两处：**巨型方法1（见下）＋日志巨函数 entry15334**。裸名 imm（mov reg,110752/110793/110794）全文件 0 命中 → 其它代码一律经**静态字段/列表**取路径，不重解字面量。

### 4. 路径表体系（本轮核心发现）
- **方法1（巨型）**：fileoff `0x420590`-`0x447300`（VA0x180421d90，~155KB）＝ **GameConfPack2.dll methodPointers[24]**（指针唯一存于 fileoff0x6c33e70）。
  - 本体＝**1000× [字面量resolve→List 追加]** 建表器：块结构 `mov rcx,[0x18701d378]; call 0x180279a50(resolver,edx=字面量idx)` → `mov rcx,[本块静态]…call 0x1861fccb0(参数搬运)` → `xor r8d; mov rdx,rbx; mov rcx,rdi; call 0x1802b1000`。
  - **`0x1802b1000`＝列表追加壳**：`mov rcx,[rbx+0x10]; jmp 0x185f27700`（`0x185f27700`＝动态数组 append：`lea rcx,[rcx+rdx*8]; add rcx,0x20; mov [rcx],rdi; inc [rbx+0x1c]`）。
  - rdi=rcx=arg0＝表实例；**表＝实例字段 [this+0x10] 的 List**。
- **GameConfPack2 共63法**：idx5..59 几乎全为 ~120-155KB 同构巨型建表器（一表一类：路径/配置/本地化）；idx0=空壳(`xor edx,edx; jmp ret0`)；**idx3=`0x180a40ab0`＝`mov rax,[rcx+0x10]; ret`（表 getter）**；idx1/2=`0x1861fccb0/0x1861fcc40`＝参数搬运/工具。
- **表 getter 的19个调用者**（＝路径表读者）：entry26482(×16,0x185305600)、26339(×6)、28283(×6)、88606(×6)、57677(×6)、3490(×4)、25929(×4)、4391/18561(×3)、11074/57876/59984/30563(×2)、4104/10710/26130/26228/31658/57874(×1)。
  - **entry26482＝路径查找工具**（get 单例→getter→按 key 查表→缓存 [obj+0x40]，读 [rax+0x34]）→ 其调用者＝entry53423（小包装，invoker 调，无 E8 上游）。
  - **entry66918（另一查找28283 的读者）← entry2156/28995**（0x182e97720/0x182e91110，＝查表→填对象字段 [obj+0x10]/[obj+0x18] 的配置构造器，尾部 jmp `0x1802eff80` ret0 墙）。
  - **建表中枢 entry11378（0x185c95800）**：唯一同时调 idx4/idx62（`0x180a40790/0x180a40a30`，吃字符串参数的工厂/解析对）。
- **entry15334＝路径日志巨函数**（fileoff0x1943b10-0x19659a4，1000×resolve+`call 0x180002110`(level6 日志)，纯日志无文件IO）；**其唯一调用者＝entry15314**（0x181c1d8f0，469B 主初始化器：顺序 `xor edx,edx; mov rcx,rdi; call` 一排巨函数 15329..15341）。

### 5. 文件 IO 层（本轮排查结论）
- Win32 文件 API 仅在 `.text`：FF15→IAT（CreateFileW×7、ReadFile×5、GetFileSizeEx×2、FindFirstFileExW×2，fileoff0x1ff676-0x2a8ddc）。
- 全文件 E8→这些函数 = **164 个，全部 .text 内部**（运行时自用）；il2cpp 段 **0 个** E8/FF15/FF25 直达。
- **无 System.IO/MonoIO/FileStream icall 名**（`Class::method()` 正则924条全是 Unity 引擎件）；metadata/插件无 kernel32 P/Invoke。
- → **托管读文件的桥（managed→Win32）未破解**：icall/pinvoke 分发（`call 0x180279af0`→`jmp rax` 壳族）是唯一合理路径，impl 按 methodinfo 运行时解析，静态表中无文件函数指针（.data/.rdata 搜文件函数 VA＝0 命中）。**下轮：沿 icall 壳的 methodinfo→注册名表反查，或从 JSON/ReadAllBytes 侧（mscorlib 数组）倒推。**

### 6. 其它关键单点
- **entry59984（0x18470e7c0）＝FNV-1a32 字符串哈希**：`esi=0x811c9dc5; loop{ call0x185cfcd50取字符; movzx eax,ax; xor eax,esi; imul esi,eax,0x1000193 }`（UTF-16 逐字符）。
  → **keystream 新候选（v6）：FNV 派生流**（如 hash(seed||i) 拼字节 / FNV 链式）——暴力线下一步。
- `0x185148aa0`＝`UnityEngine.Object::GetName` icall 解析壳（非解密）；`0x185135a30`＝Steam/Unity icall 解析；均死路。
- DecryptBytes 行138661/138662→entry88094/88095＝`0x1812f2a90`(ret0 空壳)/`0x1827a4910`(struct 构造)——**行↔entry 尾部映射仍不可信**，静态链断。
- icall 壳模板：`cmp byte[flag]; …; lea rcx,[methodinfo槽]; call 0x180279af0; mov [槽],rax; …; mov rcx,rbx; jmp rax`——methodinfo 槽内容＝**icall 注册名字符串**（实例：`0x18645a0f0`＝`UnityEngine.Transform::get_position_Injected(...)`）。

### 7. 暴力线（全部完成，全 NO HIT）
- rand_brute v1-v5：**全域 [0,2^32)×5 变体 NO HIT**（v3-v5 输出 /tmp/rb_{3,4,5}_{a-d}.txt，`SUITE35_DONE`）。
- LCG fam0-7 全 32 位 NO HIT（/tmp/lc{1,2,3}.txt）。
- 下一步候选：FNV 派生 keystream（见上）、MT19937 第三梯队、或回到解密体静态定位。

### 8. 工具/事实
- `research/netmeta.py` 是 **PE(dll) 解析器**——对 global-metadata.dat 会 rva 报错；metadata 直接按本文 header 表手解。
- System.Random ctor=`0x184b2add0`（种子全动态）；classic LCG 常数 0 命中。
- modkit Assembly-CSharp.dll＝Cpp2IL dummy（方法体剥空），分析一律用真身 global-metadata.dat + GameAssembly.dll。

## 下一步（按优先级）
1. **托管→文件桥**：icall 壳（`0x180279af0` 族）的 methodinfo→注册名反查；或 mscorlib 数组内找 ReadAllBytes/ReadAllText 实现（row6263 族）再上溯 LoadMod。
2. 行↔entry 映射复核（用 GameConfPack2 63 行内序＋TypeDef t19 methodStart 校准 W）。
3. keystream：v6＝FNV 派生流暴力；（并行）解密体定位后读生成逻辑。
4. 解 425B 样本 → 换自有身份 cache。

## 第三轮（2026-12-04）：类型系统标定＋调用机制破壁

### ⭐ TypeDef methodStart 标定（combo: start_off=36 / count_off=64）
- 三锚定：LoadMod→TypeDef7424 `ModMgr`(methodStart53311,count27)、DecryptBytes→22022
  `ExcelDataReader.Core.OfficeCrypto.CryptoHelpers`、ReadAllBytes→675 `System.IO.File`。
- **rowname() 直接按行读名＝可信**（不经 W）；63 模块计数和=139476=总行数 → 行序=模块拼接序、
  ACS=[50567,139476)、W=50567 结构成立；dummy 行号仍不可映射。
- **W 行名仅锚点段可信的老结论修正**：错的不是 W 而是"idx→行"中途被 ptr2 first-wins
  （同指针多模块）污染——重解必须 ACS-only 线性字典。

### ModMgr（ModMgr 行53311-53337）全表＋指针
- get_pathModExportData→0x184707750(0xc01)、LoadAllMod→0x184709860（体内=计数--＋bool 翻转
  ＋float 进度＝疑似勾选切换而非目录扫描）、LoadMod/TestModNew/IntoCache/get_loadedModCount
  **共享** 0x1846f9940=`xor edx,edx; jmp0x18348f400`（0x18348f400=静态字段 getter 形状，
  pdata 无覆盖）→ 十方法共享 impl＝疑 ICF 折叠的桩，ModMgr.LoadMod 疑非真加载器。
- InitCacheCheck→0x18222b9b0（pdata gap）、GetLoadOrderData→0x18470c520、
  SaveLoadOrderData→0x18470c3d0（仅调 Clone）。
- LoadModExportData 行90011→壳0x182f4d4d0（2×字符串 resolver+`jmp0x1847a13f0`）→
  真身0x1847a13f0：3字符串+`call0x1831ad4b0`×3+`call0x185cf3cd0`×2+`call0x182fd14b0`(3值)
  ——0x182fd14b0 被 W 名标成 get_seed1003AddUnitLuck（不可信），待按形状复核。

### 加密/文件类（真类名，行号即真行）
- **EncryptTool**(TypeDef21546, ns空, 行136187-94)：EncryptDES0x1841ca050、
  **DecryptDES0x1841ca6f0（13 类解析的大实现）**、ProcessDES0x1841cacf0、Md5(ret0)、
  **EncryptMult0x1841cb500/0x1841cb5e0**、DecryptMult(ret0)。
- **FileTool**(TypeDef21550, 行136195-16)：WriteText0x1841cbb50、**ReadText0x1841cbfb0**、
  **ReadByte0x1841cc5f0**、CopyFile/MakeFolder/GetFiles/**GetMD5HashFromFile**。
- ExcelDataReader OfficeCrypto：CryptoHelpers.DecryptBytes 行138661/62→0x1812f2a90
  (`xor edx,edx;jmp ret0` 壳)/0x1827a4910（体内=typeof(GetTypeFromHandle)+Unity+Xml，
  非字节循环)；XorManaged(行138760-69: CreateXorKey/XorArray/RotateLeft0x182c1d970 真体)
  多数方法映射 ret0＝疑死代码。
- **FNV-1a32 UTF16 真身＝0x18470e7d0**（`mov esi,0x811c9dc5; imul …,0x1000193` 逐字符循环，
  旧记 entry59984 错——那是16B getter）；其 getter0x18470e7c0 有23调用者（UI 名）。

### ⭐ 调用机制结论（本轮最大障碍确认）
- **methodPointer 数组静态零引用**：对 ReadByte/LoadMod/DecryptBytes2 槽位扫
  lea/mov(rip)/imm64/绝对 qword 全 0；MethodInfo 实例也不静态存在（运行时由 metadata 构建）。
- resolver 链0x180279910→0x18023eca0→0x18023eb40：cookie=(kind<<29)|(index<<1)|1、
  lock xadd 状态机；**kind1=stringLiteral**（22018 个 lea 槽，index=literal 表下标已验证
  '881340'等）；**方法不走 lea-cookie**；`mov ecx,imm32` 传行/idx=0 命中。
- ⇒ **FileTool/ModMgr/DecryptBytes 类的"调用者"静态不可寻**（纯运行时派发）；
  E8 直呼只覆盖非泛型直调目标；继续找缓存读者应改走**语义形状**（谁的体内有
  路径字面量+ReadByte 形参）或**数据侧**（ks 生成/布局），勿再扫调用者。
- System.IO 全景的调用者行需 ACS-only 重attr（本轮 rowname 复检出现 Unity.Mathematics
  等假名＝ptr2 first-wins 污染）。

### 工具
- TypeDef 扫描器：u32@36=methodStart、u16@64=count；cls_of 二分表已验证。
- 11 样本路径：fat(1265)/modkit406/dlc421/ui406/rtf20734/425/reloaded2248/z22 404/
  z23 1265/soft20734/e6h624。
