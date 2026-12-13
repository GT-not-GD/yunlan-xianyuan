# 鬼谷八荒 ModExportData.cache 自制身份证·破解进度

目标：不用编辑器、不借别人 cache，自己给模组签发 cache → 游戏「本地模组」列表出现自己的行＋勾选框。

## 已确认的事实（2026-12-04）

1. **明文 = JSON**（`CacheData.DataToJson/JsonToData` 命名；托管层 Assembly-CSharp 是空壳代理，
   真实实现在 GameAssembly 原生码，但类型/字段元数据完整可读）。
2. **加密 = 固定密钥流（static keystream）流密码**：不同 mod 的密文 XOR 出大段零字节
   （26/47/50 连零）＝明文骨架相同＋密钥流全文件共用。旧结论「静态 ks 已推翻」是错的。
3. **密文头 = 21B magic `1b8bg-/%ePe]P[-/921CG`**（所有样本相同；GameAssembly 里无此串
   明文/UTF16/单字节XOR → magic 只是文件头标记）。
   样本：tail(密文) 首16字节全样本一致 = `a750afaed0b29398ae72adafc05f67bc`。

## 载荷结构（dnfile 反汇编 Assembly-CSharp 元数据得到）

- `ModExportData { pathExport:string, data:Data }`
- `Data[0based 8213] { projectData:ProjectData, items:Dictionary<string,List<Dictionary<string,string>>>, modNamespace:string }`
  - `items` 键 = 包内文件名（**已知明文来源**：文件名 + 可自算的哈希）
  - `modNamespace` = 模组ID（教程：命名空间默认 MOD_XXXXXX＝模组ID）
- `ProjectData` 字段序：soleID, createTicks, name, author, desc, ver, autoSave, isCreateNPC,
  exportVer, accountID, publishedFileID, visibleState, openCode, curUpdateDesc, tags, addPreviewPaths, excelEncrypt
- `ModLoadData.Item { modFolderName, isLoad }` = 勾选持久化（另一文件）
- 官方教程（代码编写教程.docx）：主类必须叫 ModMain；控制台开关＝游戏属性高级选项
  `--melonloader.showconsole`；编辑器「进入游戏调试」会自动复制 Release dll。

## 已解出的布局（绝对字节偏移，4 个真实 ModExportData 样本验证）

```
[0:26)   {"projectData":{"soleID":"     ← crib（前26字节全样本ct一致）
[26:33)  soleID 值（7字符）
[33:49)  ","createTicks":               ← 结构位，全样本ct一致，已验证
[49:66)  createTicks 数值（17位，疑 Unix epoch ticks = 秒×10^7）
[66:75)  ,"name":"                     ← 结构位（9B），75起为name值（各文件变长）
```
注意：`cache_dlc` 是另一种 cache（配对检验会失败，已剔除）；
`Fatury Reloaded`（fat2）疑似不同编辑器版本导出，部分配对不齐，破解时需单独对待。

## 已恢复的密钥流（ks = ct ^ pt）

- ks[0:26]  = `dc72dfdcbfd8f6fbda36ccdba17d5dc765cdf1dcce34f36c5243`
- ks[33:49] = `5a71e0cce0c7f8c4e6f9c0fc8d3d4a4f`

## 已尝试/失败

- magic 在 GameAssembly：明文/UTF16/单字节XOR/前8/12字节 → 全无。
- 解压（zlib/bz2/lzma）、单字节XOR、XOR-重复magic → 不中。
- .NET/Mono `System.Random`（Knuth 减法生成器）：常见种子 + 0..3,000,000 暴力 → 未中
  （python 74s/3M → 全 2^31 需 zig/C 暴力，预计分钟级）。

## 2026-12-12 进展（v7.2.0 轮）

- **静态密钥流最终实锤**：6 个真实样本（modkit/dlc/rtf/e6h/fat + 同文重复）
  两两 XOR，结构位零字节稳定复现；crib 推出 ks[0:26) 六样本完全一致。
- **包结构解剖**（软甜废/Fatury 实物）：每个包自带 `ModExportData.cache`
  （406B–20KB 小型加密 JSON，非中央注册表）＋ `ModCode\dll` ＋ `ModAssets`
  ＋ `ModProjectPreview.png`。**入口＝类 `ModMain{Init,OnUpdate,Destroy}`**
  （Fatury.dll 反汇编；官方教程：主类必须叫 ModMain，命名空间默认
  MOD_XXXXXX＝模组ID，实测 Fatury 用 namespace `Fatury` 也行）。
- **共识图谱**：全样本相等字节仅 74/406（runs [0:47) [53:71) [87:95)）——
  各包字段长度不同 → 尾部字段（modNamespace）**偏移各异**，跨样本同偏移
  锚定全部假阳性（已用「值区必须超出共识区」过滤证伪）。
- **下一步（锻造）**：逐文件走链——单文件内假设结构串→推 ks→用该文件
  已知值（文件夹名=modNamespace、包文件清单=items、文件名哈希可自算）
  校验延续；soleID[26:33) 与 createTicks[49:66) 为仅剩未知区，
  createTicks 末 7 位恒 0（秒×10^7）、首位恒 1，可小域暴力＋跨样本互证。
- **旁路实验（优先）**：先测「只放文件夹＋dll、不带 cache」游戏列表是否
  扫描显示（文件夹名即显示名）——若成，cache 仅影响简介/预览，可后补。

## 2026-12-12 进展（v7.2.3 轮·游戏 oracle）

- **游戏报错＝解密 oracle**：v7.2.2（modkit 基底）在实机报
  `JsonReaderException: Unexpected character: B. Path 'modNamespace',
  line 1, position 347` → 反推：**mk 明文 ns键=[331:347)、值位[347]='B'
  非法** → 模板 cache 明文本身坏在 ns 值（该文件不是游戏可加载格式），
  **mk 基底弃用**。同时证实：游戏用静态 ks 解密（我们拷贝的前缀被正确
  解析出完整 JSON 结构直到347）＋JSON 字段顺序 = ns 在 items 之后。
- **fat 基底上位**：fat cache 实机加载成功（Fatury 全链控制台正常）＝
  明文合法；ns=`Fatury` 来自 TypeDef 实锤；尾部25B
  `,"modNamespace":"Fatury"}` → ks[1240:1265) 直解；等长替换
  `YunLan`(6字符) → 文件1265B 不变、零位移，**无需跨样本同偏移验证**
  （密钥流从本文件已知明文段自解，静态性只在「同文件同偏移」内成立即可）。
- **教训**：跨样本尾锚比对因各文件长度不同、尾部绝对偏移不同而天然
  不可比（本轮已验证：fat/e6h/rtf 尾区零重叠）；单文件已知明文直解
  ＝唯一可靠路径。
- **入口对齐**：游戏 `GetType(ns+".ModMain")` → 类必须在 `YunLan`
  命名空间（cache ns 等长约束选了6字符名）。

## 下一步

1. **zig/C 编译暴力 System.Random 全种子域**（含负数种子）；不中再试 MT19937、
   各种 LCG（MSVC/glibc/java/NR）、UnityEngine.Random.InitState。
2. 若生成器不是裸 PRNG（如 AES-CTR 固定 key）→ 回 GameAssembly 找 key
   （锚点：metadata 字符串 `ModExportData.cache` 的 literal index → 立即数搜索）。
3. 更多已知明文扩充 ks：name 值（用包名/文件夹名猜）、items 文件名+自算哈希
   （跨文件交叉填充），然后 PRNG 种子识别更容易。
4. 拿到完整 ks → 实现 `encrypt(json)` → 生成我们自己的 ModExportData.cache →
   打包 `ModExportData\Mod_??????\{cache, ModCode\dll\...}` → 列表行＋勾选框。
5. 届时 dll 需同时兼容两条加载通道：MelonInfo（ML 直载，已通）+ `namespace.ModMain`
   类（列表/包加载器需要，官方教程实锤主类名必须 ModMain）。

## 2026-12-04 第三轮（v7.2.3 后·自主破解线）

### ks 重新推导（旧 hex 全部作废，以下为本轮实算 ct^pt）
- ks[0:26)  = `4a40481008474a4611140429317917541b415e2f22ee148d94f2`（crib=`{"projectData":{"soleID":"`，游戏实证）
- ks[33:49) = `e27345df35dbffc4ce29de2d03128fa0`（pt=`","createTicks":` 16B 含前导引号；旧记15B 版本错）
- ks[66:75) = `ca6c061402fda25d44`（pt=`,"name":"`）
- ks[1240:1265)=`7472c1c4a1d8eecffad2ccfda1c76d4165d7f1ccced4956cd6`（fat 尾，游戏实证）
- 非周期：<115 无周期（75 已知字节互检）；ks 字节串不在 GameAssembly/metadata。

### 11 样本共识（fat/modkit×3/425/rtf20K/soft20K/reloaded/z22/z23/e6h）
- [0:47) 全同、[47:53) 6B 全异、[53:71) 全同、[71+) 异。
- **旧布局 [26:33)=soleID7、[49:66)=ticks17 与共识冲突**（[47:49) 应为结构位却全异）→ 布局需按
  11 样本＋游戏347 校验重推；全部样本 [26:33) 相同＝soleID 疑为模板缺省值（跨样本同值）。

### 暴力 v6/v6b（4点 oracle：0/33/66/1240）全 NO HIT，勿重跑
- C 套件 `research/v6_fingerprint.c`：xs32/xs32le/xs64/splitmix64/mulberry32/pcg32/lcg×3 ×
  seed0..2M＋派生种子、RC4×26 key、FNV-chain×key → NO HIT。
- Python：线性/仿射 ks[i]=a*i+b(^c)、hash 链 md5/sha1/sha256/sha512 ×21key ×5enc ×3layout → NO HIT。

## 下一步（第三轮）
1. 按 11 样本共识＋游戏347 校验**重推字段布局**（[47:53) 6B 变量、[53:71)18B 结构的归属）。
2. 已知明文扩 ks：items 文件名+大小+md5（FileTool.GetMD5HashFromFile/EncryptTool.Md5 实锤存在）
   从 fat 尾反向填充；再攻 name/author/desc 值区。
3. v6c：.NET Random 全域＋xorshift 全2^32（C）＋ChaCha/Salsa(key=hash候选)。
4. 生成器 native 线见 il2cpp-crack.md（invoker 墙结论）。

## ⭐布局 v2 ＋ items 区破解（2026-12-04 实测定案）

**布局 v2（7 unique 族全验证，旧布局[33:49)/[66:75) 作废）**：
```
[0:26)   {"projectData":{"soleID":"
[26:53)  soleID 27字符（21固定+6变体）
[53:69)  ","createTicks":
[69:87)  ticks 18位（首2位'63'，全族共享ks[69:71)）
[87:96)  ,"name":"
[96:402) 中段17字段（JSON序，链终点401）
[402:413) },\"items\":{   （crib实为11字节，key起点413）
[413:1238) items 8条目（键=包内相对路径，值={"length":N,"md5":"H"}，序=OS walk序）
[1238)   }
[1239:1265) ,"modNamespace":"<ns>"}}
```
- ProjectData 17字段权威序（metadata fs57562）：soleID(i64?str) createTicks(i64) name author desc ver autoSave isCreateNPC excelEncrypt exportVer visibleState openCode accountID(i64) publishedFileID(i64) curUpdateDesc tags(List) addPreviewPaths(List)
- closers=2；items schema=`{"length":N,"md5":"<32hex>"}`；键路径含 `#U8fd9#U4e2a...` 转义原样
- z23=字节级fat拷贝（ns改YunLan）；e6h=624B独立包；soft=20734B超大包

**ks 覆盖（research/ks_fat.bin + ks_fat.known，916/1265）**：
- 已知 [0:26) [53:71) [87:96) [402:1265)
- 缺口 [26:53) soleID27（全库21字节滑窗扫描0命中=生成值）、[71:87) ticks末16字节（subsec枚举未破）、[96:402) 中段（见下）

**[96:402) 中段欠定分析**：反向链（从402按字段序 addPrev→tags→cud→pfid→aid→oc→vs→ev→excel→iscn→auto→ver→desc→author→name→96）结构全对（crib长度/引号规则/逗号规则均已定案），但 [96:402) 全fresh无冲突→单和式方程多自由度（desc/ver/bools/aid/oc/vs/ev 长度未知）→纯fat无法定；跨文件反填被长度发散阻断（name长度不同→后续位置全移）。crib 规则：prev=数字/bool→逗号开头；prev=字符串→引号开头（该引号=prev的闭引号）；publishedFileID=15字符（crib=19非18）。

**ticks [71:87)**：顺序枚举（/tmp/ticks_brute.c，sec∈[6.3e10,6.46e10)×10^7 subsec=0）0命中→subsec≠0；末7位0跨族假设False。

**写入策略（满ks后）**：自有cache≤1265B任意值按位置覆盖即成；等长替换零位移；超长用长文件walk扩覆盖。

## 第四轮（2026-12-04）：读写函数定位战＋验伪记录

**定位进展（真/假阳定案）**：
- `0x183ecd0a0`＝**真实 cache 文件定位函数**：后缀链依次尝试 `/ModExportData.cache`→`/../`→`/..`→`/../../`→`/../..`→`/../../..`→`/../../../ModExportData.cache`（EndsWith+Exists），其后调用链 `0x1853f6db0→0x1853f6790`（内容逐字符 tokenizer，`cmp ax,0x3A`）——**读取点（字节从哪来）未定**，候选＝发现后 `0x1853f7f70(r12)`、虚调用 `[r8+0x1a8]`。
- **假阳弃**：`0x1856570a0`＝GetCurrentGameLanguage switch（tchinese/english/koreana→后缀）；`0x1847a12a0/13f0/1540`＝本地化路径选择器（base/_Hant/_En＋File.Exists×3）；ReadCache/WriteCache thunk（50846/52864/126989/126990）＝UI 组件（textAllRead_En/goKeyLeft/882006…）；LoadFileAndEncry(89997)＝字段 setter；Save/Create/Load(90041-43)＝imgIconBg conf；JsonToData 7 调用者全薄包装；TFB137877＝SharpZipLib ZipAESTransform（zip AES，无关）。
- **方法名扫 Export|Cache|…** → 上述 ReadCache 系全假阳；真正 loader 名未现。

**验伪（勿重跑）**：
- ks 自身周期 L1-1264（每 L≥30 约束）＝**无** → 非 repeating-key。
- ks 已知段（863B 连续＋200B 窗×多处）在 GA/MD **原样 NOT FOUND** → 非静态数组（含逐位取反变体）。
- XOR 字节循环机器码：`pxor xmm,m128` **0 命中**（无 SIMD XOR）；标量 `xor m8,r8`+SIB 扫描 45,238 噪声不可用。
- DES IP/PC2/E、TEA delta、Blowfish P 表在 GA/MD 全 0（无 DES/TEA/Blowfish 字节表）；CRC32 表在 GA@0x65460e4、SHA256 H0@code、SHA1 H0@code、MD5 A@MD＝哈希实现存在，但 keyless 族（crc32/fnv1a/fnv1×LE/BE/i8）@6 位全 0。
- 密码库全为第三方：SharpZipLib（PkzipClassic/ZipAESTransform）、ExcelDataReader OfficeCrypto、EncryptedXml——与 cache 无关。
- `.NET Random` 暴力首次白跑：`atoi("0xF")=0`→mask0 全跳过；**已修**（strtol base0＋越界回填 0xF）→ 重启 `net-random-036bb1ab`（skip=0 mask=0xF，输出 /tmp/rb_rand2_s0.txt）。

**下一步**：① rand_brute2 结果（HIT→全量 ks；NO HIT→skip 相位＋换 PRNG 家族）；② 追 `0x183ecd0a0` 发现后的真实读取调用（`0x1853f7f70`/虚调用）；③ 中段反向链 306 总和剪枝、ticks/soleID（须标示非自有）；④ 备胎 RC4 扩 `/tmp/acs_strings.txt`。

## 第四轮 B（续）：PRNG 双杀＋引用扫描修正

**PRNG 暴力（均 skip=0，首8B@0＋402B 检查点，全 2^31 种子）**：
- `.NET Random`（Knuth subtractive，ctor(int)）5 变体（>>16/&0xFF/>>24/>>8/NextBytes=`v*256/MBIG`）＝**NO HIT**（`/tmp/rb_rand2_s0b.txt`）。4 变体版先跑过＝同样 NO HIT。
- **Unity Random＝Xorshift128＋MT19937 播种**（`x=seed; y=1812433253*x+1; z=…; w=…`；`t=x^(x<<11); w=w^(w>>19)^(t^(t>>8))`）——`research/xs128_brute.c`，族 A（同字节位跨输出）/D（`w%MBIG` 字节位）/B/C（双输出 LE/BE 交错，检查点 404）×skip0-4 ＝**全 NO HIT**。
- 在跑：`.NET Random skip=1`（bg `net-random-skip-1-5a1728b7` → `/tmp/rb_rand2_s1.txt`）。备选后续：skip2-4、xorshift64/PCG 族、Unity skip5+。

**rip-rel 引用扫描修正**（code→data 需按节 delta 调整，旧算法错位 0x1200）：目标＝`tgt_VA=va(off)+7+disp`，再按节反算 file。修正后 cache 路径字符串使用点全图：
- `'ModExportData.cache'`（0x186e61138）仅 `0x183ecd1a8/0x183ecd531`（loader 本体）。
- `'/ModExportData.cache'`（0x186d5e2b8）簇：**`0x182b14f80-0x182b15xxx`（17+ cookie 大函数）**、`0x183017722/76f`、loader 内 `0x183ecd1fc/301/350`、**`0x183ecfxxx-0x183ed0503`（17+ cookie 邻接大函数）**、`0x18475d4fe/92e`。
- `'/../'、'/..'` 等另有 `0x182fd008d/bb`（path-selector 邻区）、`0x183f3efc2/d5`、`0x1800bxxxx`（runtime）。
- 两个新大函数（0x182b14f80、0x183ecfc40）体＝对象字段装配＋路径 EndsWith/Exists＋反射 invoker（0x1829fa6d0/0x182fe5060 记录构造）——**仍未见字节循环**；`0x1820f0870` 原始体复核＝cookie 静态字段写辅助（`this[0x10]=*slot; this[0x28]=slot; this[0x20]=value`）非变换。
- kind1/kind6 cookie＝配置行 ID（'1525'/'2823017'…），kind5＝stringLiteral，kind2＝另一字面表；TypeDef 反查 exact-start 仅命中共享指针（ConfDLCStoreBaseBase 存疑）。
