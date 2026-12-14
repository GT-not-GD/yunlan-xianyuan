
---

## 第五轮（本轮）：⭐⭐ 加密算法破解 + P0 达成

**背景**：生成器穷举（GF(2) 204 配置 xs128/xs64、z3 标准 10 配置、.NET Random skip0-3、MT/轮换/乘法/hash 计数器/AES/ChaCha 零钥/静态表/编码族）全部 NO HIT 后，转向社区成果。

**发现**（web 搜索）：
- `nozwock/tale-of-immortal-tool`（`toi` CLI，开源，`toi mod pack` 打包 mod）；
- Cyfire 的 Steam 创意工坊"Mod decryption tool"（开源，游戏内解/加密）；
- `creater0822/TOI_Mods` 指南：**ModProject.cache / ModData.cache 为明文 JSON**，导出后才加密。

**源码定案**（`/tmp/toi-src/src/EncryptTool.cs`）：

```
validationKey     = '2a;ad.,&fSf^SX.,:12@D'   (21 B)
header            = validationKey 每字节 XOR 3
modEncryPassword  = ',.?&lt;aH.5:.L;_=-A%K/DF4s'  (23 B) ← ModExportData.cache 用
cacheEncryPassword= '5:.A%KL;,.?&lt;aH._=-/DF4s'   (23 B) ← 存档 CacheData 用

file  = header(21B) + body
加密: body[i] = (pt[i] + modEncryPassword[i % 23]) & 0xFF   ← 逐字节加法滚动
解密: pt[i]   = (body[i] - modEncryPassword[i % 23]) & 0xFF
```
（源码字面量实际为 `,.?<aH.5:.L;_=-A%K/DF4s`，`<` 单字符。）

**验证**：
1. 头 21B 与 `ct[0:21]` 完全一致 ✓；
2. 解密 fatury 样本 → **完整合法 JSON**（`projectData`/`items`/`modNamespace`，json.loads 通过）✓；
3. `encrypt(decrypt(x)) == x` 往返恒等 ✓。

**P0 产出**：
- `research/cache_crypto.py` — 加/解密器（d/op CLI + import）；
- `research/our_cache/ModExportData.cache` — **自有 identity cache**（modNamespace=YunLanXianYuan，1251B，解密自检通过）＋明文 `ModExportData.plain.json`。

**此前"XOR 全局流"结论修正**：真实变换为逐字节**加法**滚动（周期 23）；跨样本 ct[0:26] 全同＝固定头 21B＋JSON 开头 5 字节相同；此前 XOR-ks 为差积伪影。全部生成器穷举（xs128/64、LCG、hash、AES…）针对的是错误模型，结果作废但不误导（真算法已定）。

**清理**：rand_brute2(skip3)/mt_brute 等后台暴力全部 kill。

### 第五轮补遗：全 corpus 验证 + 离线 packer

- **普适性**：8/8 真实样本（fatury、fatury-reloaded、e6h 软甜废、soft、modkit、tale-check×2、zs-mod）解密→合法 JSON；z22/z23＝自建测试残留（utf-8 半截），排除。
- **schema**：顶层恒为 `{projectData, items, modNamespace}`；**items＝Excel 数据表**（表名→行 dict 数组，如 LocalText/DramaDialogue/ModNpcAddWorld），**非**文件清单（旧"length/md5"说法＝XOR 模型伪影，作废）。
- **projectData 17 字段**：soleID/createTicks/name/author/desc/ver/autoSave(恒true)/isCreateNPC/exportVer(6..416)/accountID/publishedFileID/visibleState(0|2)/openCode(恒0)/curUpdateDesc/tags/addPreviewPaths/excelEncrypt。本地 mod 档案：accountID=publishedFileID=0、visibleState=0。
- **格式**：游戏导出＝minified（全样本 nl=0）；toi CookMod 写 pretty——两者均可解析。
- **`research/mod_pack.py`**（对标 `toi mod pack`）：`new`（模板）/`pack`/`unpack`/`cook`（拷贝＋写 cache＋剥 ModProject/ModData.cache＋ModExcel json 按 excelEncrypt 加密＋散装 png 加密，ModAssets/ModCode/ModExcel 除外）。cook 实测通过、往返字节精确。
- **DES 组件定案**：`EncryptDES(validationKey? no—cacheEncryPassword)`＋MD5 派生 Key/IV＋base64 `/`→`@`＝**存档文件名**加解密（Program.cs:457/556），与 mod 内容无关。
- **存档（CacheData）格式**：minify→**压缩**→EncryptMult(cacheEncryPassword)（Program.cs:545-552），比 mod 多一道压缩。

### 第五轮补遗2：存档线工具（SaveToolDe/En 等价物）

- **存档格式（PC）定案**（toi `RunSaveUnpack/RunSavePack`）：
  `content = EncryptMult(gzip(minified_json), cacheEncryPassword)`；
  **文件名**（当原名加密时）＝`EncryptDES(basename, cacheEncryPassword)`＝
  MD5(key)→DES key=hash[0:8]/IV=hash[8:16]、CBC、PKCS7、base64 且 `/`→`@`。
- **`research/save_pack.py`**（依赖 pycryptodome）：`unpack`/`pack`，单文件与
  目录两模式；目录模式写/读 toi 兼容 `unpack_metadata.json`
  （PascalCase：Files/{IsFileEncrypted,IsOriginalNameEncrypted,IsNameDecrypted}）。
- **测试**：文件名加解密多例往返（输出恒无 `/`）；单文件 unpack→pack
  内容逐字节语义相等＋名加密复原；目录模式（加密名存档＋明文旁文件）往返
  全过，明文文件不被触碰。
- 三件套齐：`cache_crypto.py`（原语）＋`mod_pack.py`（mod）＋`save_pack.py`（存档）。
