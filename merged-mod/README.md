# 合并 mod ·【立绘】无名-动态器灵-菱幽&达令

合并自两个参考模组（原作「无名」）：

| 来源 | 版本 | 内容 |
|---|---|---|
| `reference-mods/【立绘】无名-动态器灵-菱幽/【立绘】无名-动态器灵-菱幽.zip` | v 1.0.3 | 菱幽（ArtifactSprite 99611701），含 5 个 ModExcel patch 目录、53 天赋、副本/妖塔、信物、Assets/Atlas 加密贴图 |
| `reference-mods/【立绘】无名-动态器灵-达令/【立绘】无名-动态器灵-达令.zip` | v 1.0.4 | 达令（ArtifactSprite 99600701），含 `patch_无名的器灵`、54 天赋、modNamespace `MOD_WM` |

## 交付物

- `【立绘】无名-动态器灵-菱幽&达令/` —— 可直接放进游戏 `ModExportData\` 或模组编辑器的解包目录（564 个文件 / 58 个目录）
- `【立绘】无名-动态器灵-菱幽&达令.zip` —— 同内容的 zip（顶层目录名 = 显示名），sha256 `6341e3dc9f923cc5cceb44e8870e49a773ab8f5de1c7e9aee5902d2f071a0341`
- 生成/校验脚本：`research/merge_qiling.py`、`research/verify_qiling_merge.py`（依赖 `UnityPy`、`Pillow` + `research/cache_crypto.py`）

## 合并规则

- 两个模组 **没有任何同名文件**（除根 `ModRes/AssetBundle/AssetBundle`、`AssetBundle.manifest` 和 `.meta` / `ModAssets/*.txt`）——`ab/**/*.ab` 102 vs 97 个路径完全不相交，CAB 内部名 210 个互不重复，asset 容器路径也无交集。所以两个器灵的资源原样并存。
- 所有 `.meta`（同路径不同 GUID，形状相同）保留菱幽的；`ModAssets/这个目录下…txt` 两边逐字节相同，保留一份。
- `ModExportData.cache`：以菱幽的导出 JSON 为底（soleID `Yc6DCu`、items 保留、excelEncrypt=true、modNamespace 保持 null），`name` 改为合并名、`ver` → `v 1.0.5 合并版`、`desc` 合并两作者说明并列出冲突处理，tags 取并集。注意菱幽的 `items` 里有几条与 ModExcel 中不同的旧 id 行（既有情况），原样保留。
- `ModProjectPreview.png`：菱幽 + 达令 预览图左右拼接（2000×600），按原规则用 cache 密钥加密。
- 根 `ModRes/AssetBundle/AssetBundle`（UnityFS / SerializedFile，AssetBundleManifest）：用 UnityPy 读两份 typetree 合并 —— 菱幽 102 条索引原样保留（0…142），达令 97 条索引整体偏移 +143（143…272），依赖索引同步重映射；沿用 2021.3.1f1c1 / 原压缩标志写回。`AssetBundle.manifest` 文本按同一数据重生成，`CRC` = crc32(合并后内部 SerializedFile) = 3070354686。合并后 199 条，名字互不重名、依赖全部可解析。

## ID 冲突处理（全部改在「达令」侧，菱幽侧原样）

| 表 | 冲突 | 处理 | 同步修改的引用 |
|---|---|---|---|
| `RoleEffect` | 9967101 两边**逐字节相同**（`luck_1_&9967101_zjxy&|basMgAll_1_&9967101_zjlg&`） | 去重，保留一份 | 两边的引用都仍指向 9967101；达令的支撑行 `BattleSkillValue` 99600710/99600711（`&9967101_zjxy` `&9967101_zjlg`）、`ArtifactSpriteArt` 99600702、`LocalText` 9967014 都保留 |
| `RoleEffect` | 9967102 两边不同值（菱幽 `healthMax_1_5\|energyMax_1_5\|moodMax_1_5`；达令 `atk_1_10\|def_1_10\|healthMax_1_10\|energyMax_1_10\|fsp_1_10`） | 达令 → **9967104** | 达令 `RoleCreateFeature` 9967002 第一行的 `effect` → 9967104 |
| `RoleEffect` | 9967103 两边不同值（菱幽 `effectType 3 immortalAddSlot_2`；达令 `effectType 1 def_0_10\|msp_1_20\|guardV_1_100`） | 达令 → **9967105** | 达令 `RoleCreateFeature` 第二行 `effect` → 9967105 |
| `LocalText` | id 99617102–99617107 六个（key 不冲突：菱幽 `skill_*99611701–703`，达令 `skill_*99600701–703`；游戏按 key 查文案） | 达令 id → **99617500–99617505** | 无需改引用（无人引用这些 id；按字符串 key 查找） |

### 顺带修复的原作内部重复（用户要求「顺手修复」）

- 达令 `RoleCreateFeature.json` 内 **9967002 出现两行**（第一行 level 6 `name=spriteArt99600703` / `effect=9967102`，第二行 level 4 `name=role_feature_postnatal_name9967002` / `effect=9967103`）。
  给第二行（level 4，「达令相助」）分配新 id **9967019**，并把它对应的 `DramaOptions` 9960711 `function: addFeature_9967002` → `addFeature_9967019`。
  第一行（level 6，`spriteArt99600703`「烟消云散」）保持 id 9967002 —— `ArtifactSpriteArt` 99600703 的 `skillFunction: addFeature_9967002` 与 `ArtifactSpriteDialogue` 9960709 的 `addFeature_9967001` 不变。
  （说明：达令原作中 `ArtifactSpriteArt` 99600703 引 `addFeature_9967002`，与 `DramaOptions` 9960711 的「达令相助」共用 9967002，存在歧义；本合并让对话选项明确指向第二行 9967019，`ArtifactSpriteArt` 的引用保持原样指向第一行。这里按「最小改动 + 保留原作意图」处理，若实机发现 99600703 技能应触发「达令相助」而非「烟消云散」，把 `ArtifactSpriteArt` 99600703 的 `skillFunction` 改成 `addFeature_9967019` 即可。）
- 未改动原作内部其它既有重复 key/行（保留原样）：菱幽 `LocalText` 的 `drama_dialogue9961716`×2、`spriteTalent_unlockDesc99611741`×2；达令 `LocalText` 的 `spriteSub_darling221`×2、`BattleSkillValue` `&99600701_mhgl+1`×2。菱幽 `LocalText` 的空 key 行 99617146 也原样保留。

## 验证（`python3 research/verify_qiling_merge.py` 全 0 错）

- zip 内容与解包目录逐字节一致；所有未列入修改清单的文件与原模组逐字节相同（菱幽 315 文件、达令 274 文件）。
- 所有 ModExcel `.json` 仍为加密且 `excelEncrypt=true` 下可解密、可容错解析；全表 44 张、662 行、**跨两模组 id 零重复**。
- 所有 `ModRes/**` 文件均有 `.meta`（目录 `.meta` 除 `ModRes/AssetBundle` 外齐全，与原两模组一致）；合并树 253 个 `.meta` 的 GUID 无重复。
- 根 AssetBundle 可用 UnityPy 重新加载，manifest 199 条名字 = 菱幽 ∪ 达令，依赖关系按名字与原件一一对应；`.manifest` 文本与二进制 CRC/依赖一致。
- `ModExportData.cache` 可被 `research/mod_pack.py unpack` 解开（5951 B 合法 JSON）；`ModProjectPreview.png` 解密后为有效 2000×600 PNG。
- `sha256`（zip）：`6341e3dc9f923cc5cceb44e8870e49a773ab8f5de1c7e9aee5902d2f071a0341`

## 未做 / 注意

- 未在游戏内实机加载（沙箱无游戏）。加载顺序方面两个模组的 modNamespace 一个为 null（菱幽纯数据包）一个 `MOD_WM`（达令亦无 dll，`ModCode/dll` 为空目录），合并后按菱幽的纯数据包加载即可。
- 菱幽的 `Assets/Atlas/*.png` 是原样复制的加密贴图（`ModAssets`/`ModCode`/`ModExcel` 之外 `.png` 均按游戏规则加密）。
- 两模组各自的 `ModExportData.cache` 里，菱幽带 7 张表的旧 `items` 导出、达令无 items（items 为空）；合并后 items 仅保留菱幽的，达令的精灵/文本等数据走 ModExcel；与原两模组行为保持一致。
