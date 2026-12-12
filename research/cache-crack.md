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
