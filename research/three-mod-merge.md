# 历史记录：三角色合并版

> 以下为历史构建与校验记录，不是当前下载说明。旧三角色成品已从当前仓库目录移除；请使用 [最新整合包](../merged-mod/六模组整合包/README.md)。相关旧文件可从 Git 历史查阅。

## 合并 mod ·【立绘】动态器灵-菱幽&达令&温清璇

合并自三个参考模组（菱幽 / 达令 原作「无名」，温清璇 原作「江遇」）：

| 来源 | 版本 | 内容 |
|---|---|---|
| `reference-mods/【立绘】无名-动态器灵-菱幽/【立绘】无名-动态器灵-菱幽.zip` | v 1.0.3 | 菱幽（ArtifactSprite 99611701），含 5 个 ModExcel patch 目录、53 天赋、副本/妖塔、信物、Assets/Atlas 加密贴图 |
| `reference-mods/【立绘】无名-动态器灵-达令/【立绘】无名-动态器灵-达令.zip` | v 1.0.4 | 达令（ArtifactSprite 99600701），含 `patch_无名的器灵`、54 天赋、modNamespace `MOD_WM` |
| `reference-mods/【立绘】江遇-八荒仙姿榜-温清璇/【立绘】江遇-八荒仙姿榜-温清璇.zip` | v 1.0.0 | 温清璇（ModNpcAddWorld 1195100125 / RoleDress 119500125，八荒仙姿榜 AppellationTitle 119501），5 张 ModExcel 表直接放在 `ModExcel/` 根下、12 个 `.ab` 资源、`ModAssets/SpriteAtlas/CreatePlayerCommon/xzb3.png` |

> 本版显示名去掉了「无名」（温清璇作者为江遇），三灵并列：`【立绘】动态器灵-菱幽&达令&温清璇`。

## 交付物

- `【立绘】动态器灵-菱幽&达令&温清璇/` —— 可直接放进游戏 `ModExportData\` 或模组编辑器的解包目录（612 个文件 / 77 个目录）
- `【立绘】动态器灵-菱幽&达令&温清璇.zip` —— 同内容的 zip（顶层目录名 = 显示名），sha256 `8d7de31fd7bdcb84b39e048d0bbb7fd5082b65229bc8822e5e2b9f883d5cb6f9`
- 生成/校验脚本：`research/merge_qiling.py`、`research/verify_qiling_merge.py`（依赖 `UnityPy`、`Pillow` + `research/cache_crypto.py`；先把三份 `ModExportData.cache` 用 `research/mod_pack.py unpack` 解成 `/tmp/merge/{ly,dl,wen}_export.json`）

## 合并规则

- 三个模组除根 `ModRes/AssetBundle/AssetBundle`、`AssetBundle.manifest`、`ModExportData.cache`、`ModProjectPreview.png` 与公共 `.meta` / `ModAssets/*.txt` 外 **没有任何同名文件** —— `ab/**/*.ab` 路径三边互不相交（菱幽 107、达令 103、温清璇 12），CAB 内部名互不重复，asset 容器路径也无交集。三个角色的资源原样并存。
- 同路径不同 GUID 的 `.meta`（`ModRes/AssetBundle/*.meta`、`ab.meta`、`ab/battle.meta`、`ab/game.meta`、`assets.meta`）保留菱幽（合并基底）的那份；`ModAssets/这个目录下…txt` 三边逐字节相同，保留一份。温清璇新增的目录/资源 `.meta`（36 个，其中 6 个公共顶层 meta 用我们的、30 个新建）全部并入，GUID 全部唯一。
- 温清璇的 5 张 ModExcel 表保持原样字节（加密、CRLF、无 BOM、id 为字符串、直接位于 `ModExcel/` 根 —— 与原模组一致）：`AppellationTitle / DramaModel / LocalText / ModNpcAddWorld / RoleDress`。其中 `LocalText` 与另两模组的 `LocalText` 只是同名表，key 与 id 集合完全不相交（`119501 / 1195011–1195014`），无需改号。
- `ModExportData.cache`：以菱幽的导出 JSON 为底（soleID `Yc6DCu`、excelEncrypt=true、modNamespace 保持 null），`name` 改为合并名、`ver` → `v 1.0.6 合并版`、`desc` 合并三作者说明并列出冲突处理，tags 取并集（新增 `NPC`）。`items` = 菱幽原有 7 张表 + 温清璇的 `FortuitousEvent`（id 2004469851）与 `NpcCondition`（id -1429316772）两张表各 1 行，无 id 冲突。注意菱幽的 `items` 里有几条与 ModExcel 中不同的旧 id 行（既有情况），原样保留。
- `ModProjectPreview.png`：菱幽 + 达令 + 温清璇 预览图左右拼接（统一高 600：1000 + 1000 + 1066 = 3066×600），按原规则用 cache 密钥加密。
- 根 `ModRes/AssetBundle/AssetBundle`（UnityFS / SerializedFile，AssetBundleManifest）：用 UnityPy 读三份 typetree 合并 —— 菱幽 102 条索引原样保留（0…142），达令 97 条索引整体偏移 +143（143…272），温清璇 12 条索引再偏移 +273（273…284），依赖索引同步重映射；沿用 2021.3.1f1c1 / 原压缩标志写回。`AssetBundle.manifest` 文本按同一数据重生成（非 ASCII 路径按 Unity 规则加双引号 `\uXXXX` 转义），`CRC` = crc32(合并后内部 SerializedFile) = 2424483008。合并后 211 条，名字互不重名、依赖全部可解析。
- 原模组里就有「磁盘上有 `.ab` 但不在根 manifest 里」的情况（菱幽 5 个、达令 6 个，共 11 个），合并后保持同样 11 个，不多不少（温清璇 12 个全部在 manifest 中）。

## ID 冲突处理（全部改在「达令」侧，菱幽 / 温清璇 侧原样）

| 表 | 冲突 | 处理 | 同步修改的引用 |
|---|---|---|---|
| `RoleEffect` | 9967101 两边**逐字节相同**（`luck_1_&9967101_zjxy&|basMgAll_1_&9967101_zjlg&`） | 去重，保留一份 | 两边的引用都仍指向 9967101；达令的支撑行 `BattleSkillValue` 99600710/99600711（`&9967101_zjxy` `&9967101_zjlg`）、`ArtifactSpriteArt` 99600702、`LocalText` 9967014 都保留 |
| `RoleEffect` | 9967102 两边不同值（菱幽 `healthMax_1_5\|energyMax_1_5\|moodMax_1_5`；达令 `atk_1_10\|def_1_10\|healthMax_1_10\|energyMax_1_10\|fsp_1_10`） | 达令 → **9967104** | 达令 `RoleCreateFeature` 9967002 第一行的 `effect` → 9967104 |
| `RoleEffect` | 9967103 两边不同值（菱幽 `effectType 3 immortalAddSlot_2`；达令 `effectType 1 def_0_10\|msp_1_20\|guardV_1_100`） | 达令 → **9967105** | 达令 `RoleCreateFeature` 第二行 `effect` → 9967105 |
| `LocalText` | id 99617102–99617107 六个（key 不冲突：菱幽 `skill_*99611701–703`，达令 `skill_*99600701–703`；游戏按 key 查文案） | 达令 id → **99617500–99617505** | 无需改引用（无人引用这些 id；按字符串 key 查找） |
| 温清璇 | 与菱幽 / 达令的 44 张表、662 行**零冲突**（表名 4 张全新，`LocalText` 同表但 key/id 不交） | 原样并入 | — |

### 顺带修复的原作内部重复（用户要求「顺手修复」）

- 达令 `RoleCreateFeature.json` 内 **9967002 出现两行**（第一行 level 6 `name=spriteArt99600703` / `effect=9967102`，第二行 level 4 `name=role_feature_postnatal_name9967002` / `effect=9967103`）。
  给第二行（level 4，「达令相助」）分配新 id **9967019**，并把它对应的 `DramaOptions` 9960711 `function: addFeature_9967002` → `addFeature_9967019`。
  第一行（level 6，`spriteArt99600703`「烟消云散」）保持 id 9967002 —— `ArtifactSpriteArt` 99600703 的 `skillFunction: addFeature_9967002` 与 `ArtifactSpriteDialogue` 9960709 的 `addFeature_9967001` 不变。
  （说明：达令原作中 `ArtifactSpriteArt` 99600703 引 `addFeature_9967002`，与 `DramaOptions` 9960711 的「达令相助」共用 9967002，存在歧义；本合并让对话选项明确指向第二行 9967019，`ArtifactSpriteArt` 的引用保持原样指向第一行。这里按「最小改动 + 保留原作意图」处理，若实机发现 99600703 技能应触发「达令相助」而非「烟消云散」，把 `ArtifactSpriteArt` 99600703 的 `skillFunction` 改成 `addFeature_9967019` 即可。）
- 未改动原作内部其它既有重复 key/行（保留原样）：菱幽 `LocalText` 的 `drama_dialogue9961716`×2、`spriteTalent_unlockDesc99611741`×2；达令 `LocalText` 的 `spriteSub_darling221`×2、`BattleSkillValue` `&99600701_mhgl+1`×2。菱幽 `LocalText` 的空 key 行 99617146 也原样保留。温清璇无重复。

## 验证（`python3 research/verify_qiling_merge.py` 全 0 错）

- zip 内容与解包目录逐字节一致；所有未列入修改清单的文件与原模组逐字节相同（菱幽 315 文件、达令 274 文件、温清璇 59 文件；公共路径取基底副本）。
- 所有 ModExcel `.json` 仍为加密且 `excelEncrypt=true` 下可解密、可容错解析；全表 48 张、671 行、**跨三模组 id 零重复**。
- 所有 `ModRes/**` 文件均有 `.meta`（目录 `.meta` 除 `ModRes/AssetBundle` 外齐全，与原模组一致）；合并树 283 个 `.meta` 的 GUID 无重复。
- 根 AssetBundle 可用 UnityPy 重新加载，manifest 211 条名字 = 菱幽 ∪ 达令 ∪ 温清璇，依赖关系按名字与原件一一对应；`.manifest` 文本与二进制 CRC/依赖一致（逐字节可重生成）。
- `ModExportData.cache` 可被 `research/mod_pack.py unpack` 解开（7181 B 合法 JSON）；`ModProjectPreview.png` 解密后为有效 3066×600 PNG。

## 未做 / 注意

- 未在游戏内实机加载（沙箱无游戏）。加载顺序方面三个模组的 modNamespace 一个为 null（菱幽纯数据包）一个 `MOD_WM`（达令亦无 dll，`ModCode/dll` 为空目录），温清璇无 ModCode，合并后按菱幽的纯数据包加载即可。
- 菱幽的 `Assets/Atlas/*.png` 是原样复制的加密贴图；温清璇的 `ModAssets/SpriteAtlas/CreatePlayerCommon/xzb3.png` 位于 `ModAssets/`（不加密），同样原样复制。
- 三模组各自的 `ModExportData.cache` 里，菱幽带 7 张表的旧 `items` 导出、达令 items 为空、温清璇带 `FortuitousEvent`/`NpcCondition` 各 1 行；合并后 items 为菱幽旧表 + 温清璇 2 张表，达令的精灵/文本等数据走 ModExcel；与原模组行为保持一致。
- 温清璇的 `LocalText.json` 直接放在 `ModExcel/` 根（不套 `patch_*` 子目录），这是其原模组的目录结构，原样保留。
