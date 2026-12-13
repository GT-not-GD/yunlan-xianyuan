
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
