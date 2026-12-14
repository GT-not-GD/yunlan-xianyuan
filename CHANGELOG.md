# Release Notes 归档（CHANGELOG）

> 本文件是 GitHub Releases 全部说明文字的存档。Release 页面只保留最新版 v7.5.5，
> 其余 Release 已删除；本存档保证其内容不丢失。按创建时间排序，全文照抄未改。

## `il2cpp-static-0549bc5` — il2cpp-static-0549bc5

创建于 2026-12-11

research snapshot: il2cpp CodeGenModule + methodPointer array located, W=50567 window calibrated (LoadMod local 2750, DecryptBytes local 88095), literal clusters mapped; brute v1/v2/LCG full-range no hit; v3-v5 suite running. No assets.

---

## `il2cpp-static-a61c25a` — static analysis a61c25a

创建于 2026-12-11

Round3: TypeDef methodStart calibration (row names trustworthy), ModMgr/EncryptTool/FileTool full maps, ks re-derivation (old hex void), v6/v6b fingerprint suites NO HIT, methodPointer static-zero-ref invoker conclusion. No assets.

---

## `il2cpp-static-ca59902` — il2cpp static round2 ca59902

创建于 2026-12-11

Static crack round2: path table system (GameConfPack2 cctor builders + list getter + 19 readers), metadata header tables (TypeDef t19, stringLiteral len-first), FNV-1a hash discovery, managed-to-Win32 file bridge unresolved, brute v1-v5 + LCG all no-hit. No assets.

---

## `v7.1.3` — YunLan mod v7.1.3 - all-ASCII, crash-proof launcher

创建于 2026-12-12

HOW TO GET THE FILES: download the source zip of this branch (link below), open folder mod/MOD_DRVmqs, double-click StartBuild.bat.

https://github.com/GT-not-GD/yunlan-xianyuan/archive/refs/heads/arena/c55bbba1-yunlan-xianyuan.zip

What is in v7.1.3:
- All code pure ASCII (no Chinese) + CRLF line endings in .bat
- StartBuild.bat launcher: errors stay on screen, never flash/close
- References: MelonLoader\ (unhollowed, same as runtime) first, cpp2il dump last
- Auto game-dir detection incl. no-space TaleofImmortal folder
- Old Chinese-named dlls purged via PowerShell non-ASCII name scan
- Mod name: [World Move Event] YunLan v7.1.3


> 注：旧发布 zip 已清理，文件内容见 git 历史。

---

## `v7.1.4` — v7.1.4 - reflection heartbeat + runtime signature dump

创建于 2026-12-12

v7.1.4 fixes the MissingMethodException seen in v7.1.3 (TimerMgr.Frame signature mismatch) by switching the heartbeat to MelonLoader's native OnUpdate() as primary path plus a reflection-adaptive g.timer.Frame call as fallback. Adds YunLan_Diag.txt runtime signature dump probe and auto-restores GGBH_MOD.dll into Mods\.

Download: use the source package (Code > Download ZIP) of branch arena/c55bbba1-yunlan-xianyuan, then double-click StartBuild.bat.

---

## `cache-crack-layout-v2` — cache-crack-layout-v2

创建于 2026-12-13

cache-crack 轮: 布局v2全族定案 + items区[402:1265)全破 + ks 916/1265 落盘 (research/ks_fat.bin)

---

## `cache-crack-round4` — cache-crack round4: 读写定位+验伪

创建于 2026-12-13

第四轮：cache读写定位战—0x183ecd0a0 path链实锤；验伪（ks周期/静态表/SIMD XOR/DES表/密码库假阳）；rand_brute2 atoi bug修复并重启（.NET Random 2^31 在跑）

---

## `cache-crack-round4b` — cache-crack round4b: PRNG双杀+引用全图

创建于 2026-12-13

PRNG双杀：.NET Random 5变体2^31 NO HIT、Unity Xorshift128(MT播种) skip0-4 NO HIT；rip-rel跨节修正→cache路径引用全图（0x182b14f80/0x183ecfc40两大函数）；.NET skip=1在跑

---

## `v7.4.6` — YunLan mod v7.4.6 - 自定义技能书三表齐发

创建于 2026-12-13

## v7.4.6（2026-12-13）

**主行进度：物品发放管道 → 自定义技能书**

### 本版改动

1. **GameItemReward 行补齐至原生 12 字段 schema**（原缺 group / firstRewardGroup / layMax / noLuckAffect，按 31,844 行原生数据众数补齐：group=1, layMax=-1, firstRewardGroup=0, noLuckAffect=0）
2. **自造技能书 ItemProps（id=973000003）**：17 字段照抄实装 mod（TOI_Mods Malware），className=110 秘籍类，icon=baicaojing（原生图标库在册）
3. **LocalText 命名两行**：背包显示「**云岚·武技秘籍**」，描述「【武技/灵技】远程攻击+10物理。云岚仙缘自造技能书。」
4. 发放目标从无感的 item10001（铜钱）换成我们自己的书；函数串 rewardCount_973000001_1 经原生表反查确认按 rewardID 索引，无误
5. 含 v7.4.4（全表名清单／部署缓存直读核对／集合计数取样）、v7.4.5（修复字典枚举解包——hasRow 检测此前恒 False）全部 dump

### 构建

解压 → build.bat → 进图走两步 → 点领取 → 背包应出现「云岚·武技秘籍」

### 没出现时

上传 MelonLoader / Mods 下的 YunLan_*.txt 探针（GameApi / Skill / Move_Event / ML_Loaded），三件套 dump 一次定位卡点。

### 下载

zip 已入库（分支文件树，force-add）：
https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/YunLan-mod-v7.4.6.zip

---

## `v7.4.7` — YunLan mod v7.4.7 - 修复部署断链：zip 带 cache＋字节数硬校验

创建于 2026-12-13

## v7.4.7（2026-12-14）

**修复部署断链：上一版的三表包从没进过游戏目录。**

### 实测定位（GameApi-5）

1. `cache check bytes=690 hasRow=True` → 游戏目录里还是 **v7.4.3 的旧 cache**（711 B 密文），v7.4.6 的 ItemProps/LocalText 根本没部署 → 领取发的仍是旧 item10001，所以看不到「云岚·武技秘籍」
2. 根因：**发行 zip 的排除规则把 `*.cache` 也排掉了**——解压构建时源文件缺失，`[pkg]` 拷贝失败但构建照常继续
3. `rewardIDs … has973000001=True`：行加载本身没问题（v7.4.5 修复后首次可信读数）
4. 弹窗正常（`popupActive=True`，skip 行是防重复开的正确行为）

### 本版修复

- **zip 收录 ModExportData.cache**（15 文件自包含）
- build.bat 拷贝前后**字节数硬校验**：`[pkg] OK (dll+cache 1665B)` / `[pkg] FAIL size src=… dst=…` / `[pkg] FAIL no source cache`
- grid 注册异常补打 inner exception（上轮 TargetInvocationException 无内层信息）

### 测试步骤

1. 下载 zip（直链见页面底部）→ 解压 → build.bat
2. 看 build_log.txt 末段：**必须出现 `[pkg] OK (dll+cache 1665B)`**（出现 FAIL 就把 build_log 传上来）
3. 启动游戏 → 走两步 → 弹窗点领取 → 背包应出现「**云岚·武技秘籍**」
4. 仍没有 → 传 `MelonLoader/YunLan_GameApi-5.txt`（看 `cache check` 的 bytes 是否变成 1644+）

### 下载

https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/YunLan-mod-v7.4.7.zip

---

## `v7.4.8` — YunLan mod v7.4.8 - 修发放命令十位数 bug＋回调逐段防护＋背包定向 dump

创建于 2026-12-13

## v7.4.8（2026-12-14）

**主犯落网：发放命令写了 10 位数 id，查表永远落空。**

### 实测定位（GameApi-6）

1. 部署已通：`cache check bytes=1644`（v7.4.7 修复生效）、`rewardIDs has973000001=True`（行确实在 conf）
2. **主犯**：`TryGrantReward` 的命令串是 `rewardCount_9730000001_1`——**10 位数**（v7.4.1 被拒 id 的残留），cache 里 rewardID＝`973000001`（9 位）→ 游戏查表必空 → 静默无事 → 领了等于没领
3. **次犯**：全历史日志从未出现 `grant clicked`——回调要么没触发、要么在第一行日志之前就死了

### 本版修复

- 命令改为 `rewardCount_973000001_1`（9 位，与 cache 完全一致），去掉软甜残留命令
- 发放前打印 `grant pre-check rewardIDs has973000001=True/False`（反射实测），发放后打印 `ret=` 返回值
- `OnGrantClicked` **首行 ENTER 日志**＋每段独立 try/catch：state / save / tip 任一失败都不再阻断发放
- 新增三个定位 dump：
  - `bag rows=N has973000003=… has10001=…`——直接数背包（`unitData.propData.allProps`）
  - `conf.itemProps has[973000003]=…`——自造书行有没有进物品表（按名直取，绕过 cap60）
  - `conf.localText has[item_name973000003]=…`——命名行有没有进文本表

### 测试步骤

1. 下载 zip → 解压 → build.bat → 确认 `[pkg] OK (dll+cache 1683B)`
2. 启动 → 走两步 → 弹窗点领取
3. 看 MelonLoader 日志应依次出现：
   - `grant clicked ENTER`
   - `grant pre-check rewardIDs has973000001=True`
   - `reward issued rewardCount_973000001_1 ret=…`
4. 背包找「云岚·武技秘籍」；没有就把 `YunLan_GameApi-6.txt`＋`Latest` 日志传上来——bag 行和两个 has 值会直接指出卡在哪一环

### 下载

https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/YunLan-mod-v7.4.8.zip

---

## `v7.4.9` — YunLan mod v7.4.9 - 修【是】点了没反应（Il2Cpp Action 接线）＋弹窗改单按钮

创建于 2026-12-13

## v7.4.9（2026-12-14）

**点了【是】没反应的根因：Il2Cpp Action 接线失败——委托传了 null。**

### 实测定位（GameApi-7，三个前置全通）

| 证据 | 值 |
|---|---|
| 部署 | `cache check bytes=1662` ✅ |
| 书行进物品表 | `conf.itemProps has[973000003]=True` ✅ |
| 命名进文本表 | `conf.localText has[item_name973000003]=True` ✅ |
| 发奖管道历史 | `bag … has10001=1`（10001×500，管道真发过东西）✅ |
| 回调 | `grant clicked ENTER` **零出现** ❌ |

### 根因

`UICheckPopup.InitData(String, String, Int32, Action, Action)` 的 Action 参数是
**`Il2CppSystem.Action`**——我们用 `Delegate.CreateDelegate` 从托管方法构造 il2cpp
委托**必然抛异常**，catch 后传了 **null** → 弹窗能开、点【是】没反应、零日志。
（同时回应需求：**弹窗改单按钮 int=1，去掉【否】，只能领取**。）

### 本版修复

1. `Il2CppSystem.Action` 走生成的 **`op_Implicit`**（System.Action → Il2Cpp Action）；
2. **单按钮**：`int=2 → 1`，只留领取确认；
3. 打开弹窗后**回读接线**并落日志：`popup open yes=… no=… btn=1`——`yes=NULL`
   就是接线失败，`yes=Il2CppSystem.Action` 就是通了。

### 测试步骤

1. 下载 zip → 解压 → build.bat → `[pkg] OK (dll+cache 1661B)`
2. 进图走两步 → 弹窗应**只有一个按钮**（无【否】）
3. MelonLoader 日志依次应出现：
   - `popup open yes=Il2CppSystem.Action no=… btn=1`
   - 点按钮 → `grant clicked ENTER`
   - `grant pre-check rewardIDs has973000001=True`
   - `reward issued rewardCount_973000001_1 ret=…`
4. 背包找「云岚·武技秘籍」；卡在哪一步，日志会直说

### 下载

https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/YunLan-mod-v7.4.9.zip

---

## `v7.5.0` — v7.5.0 · 打开书学会飞剑（领取即领悟清风剑14111，普攻弹道）

创建于 2026-12-13

## v7.5.0 · 打开书 → 学会飞剑（领取即领悟「清风剑」）

发放链完结后的第一片＝**书的功能**。点击弹窗「领取」＝打开书：发奖入包后自动领悟远程物理飞剑技能，随后在【武技/灵技】面板装备到普攻位，普通攻击即打出「一把剑飞出去」（原生 qingfengjian 弹道动画）。

### 技能定案（游戏代码逆向）
- 本地 `Assembly-CSharp.dll`（11.8 MB，dnfile/dncil 反解）：`UIType.MartialInfo`＝武技面板、`UnitActionMartialEquip`＝装备动作、`MartialTool.CreateSkillData`＋`propData.AddProps`＝社区实证领悟配方（GBH WUnitHelper）、`UnitCtrlPlayer.CreateSkillAttack(martialType)`＝普攻发射器
- `BattleSkillAttack` × `BattleSkillBase` × `BattleMissile` 三表关联 → 技能 **14111「清风剑」**：typ=1 普攻槽、grade 1-10、basSword、物理公式伤害、弹道 `qingfengjian`（参数化速度/射程、trail 11052）

### 本版改动
- `OnGrantClicked`：`TryGrantReward` 后调 `TryLearnFlyingSword()`（`CreateSkillData(14111,1)` → `AddProps` 入包）
- 四段日志：`learn ok sid=14111 grade=1 added=N`／入包行 id·class·count／`actionMartials count=N`＋前8 key／`conf.battleSkillAttack[14111]`、`conf.battleSkillBase[14111]` 行存在性
- 全反射＋逐段 try/catch：领悟失败绝不影响发奖
- 弹窗文案：`获得【武技/灵技】秘籍·清风剑`／`点击「领取」收入囊中并领悟`
- cache：projectData ver/desc → v7.5.0（**1717 B**，下次探针部署指纹 bytes=1696）

### 包含（分支 blob 直链）
- [ModMain.cs](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/ModMain.cs)
- [ModExportData.cache](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/ModExportData.cache)
- [README.md](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/README.md)
- [YunLan-mod-v7.5.0.zip（15 文件含 cache）](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/YunLan-mod-v7.5.0.zip)

解压后本机跑 `build.bat` 构建部署，日志见 `[pkg] OK (dll+cache 1717B)` 即部署成功。

### 测试步骤
1. 构建部署后进游戏触发弹窗 → 点「领取」
2. Latest*.log 看 `learn ok sid=14111 grade=1 added=N`（N≥1＝入包成功）
3. 打开【武技/灵技】面板 → 找到清风剑 → 装备到普攻位
4. 普通攻击 → 剑飞出去
5. 若面板没出现：回传 Latest*.log，按 `actionMartials`／`conf.battleSkill*` 日志定位

main 不合并；Release 附件走分支 blob 直链。

---

## `v7.5.1` — v7.5.1 · 自创技能云岚·飞剑973000101（三张战斗表自写入 cache）

创建于 2026-12-13

## v7.5.1 · 自创技能「云岚·飞剑」973000101（三张战斗表行全部自己写）

**纠偏**：v7.5.0 图快用了原版技能 14111「清风剑」＝拿游戏的数据——本项目就是改数据的，数据必须自创。本版重写：

### 自创数据（cache `items` 新增三表，各一行）
| 表 | 我们写的行（要点） |
|---|---|
| `BattleSkillAttack` | id=973000101、name/desc 键自造、**type=1 普攻槽**、grade 1-1、basType/basRequire=0（无武器前置）、icon 引用资源 `dao_001` |
| `BattleSkillBase` | **phycicalDmg=100 平铺**（不走原版公式）、weaponType=3、missileID=973000101、shotCD=500、effect/sub 全 0 |
| `BattleMissile` | speed=1200、range=1000、lifecycle=5000、throughPower=0；model=`AttackJian`＋trail10011＋shot99001＝**资源/特效引用**（3D 模型无法凭空生成，同书图标 baicaojing） |
| `LocalText` +2 | `skill_name_middle973000101`＝**云岚·飞剑**、`skill_attack_desc973000101`＝凝剑气成飞剑，出手即至。 |

### 代码
- `TryLearnFlyingSword` → `CreateSkillData(973000101,1)` 领悟入包（领取＝打开书，流程不变）
- 探针三连：`conf.battleSkillAttack[973000101]` / `conf.battleSkillBase[973000101]` / **`conf.battleMissile[973000101]`** —— **cache 能否注入战斗表一测便知**
- 弹窗文案：`获得【武技/灵技】秘籍·云岚飞剑`
- cache：6 表、**3310 B**，下次探针部署指纹 **bytes=3289**

### 包含（分支 blob 直链）
- [ModMain.cs](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/ModMain.cs)
- [ModExportData.cache](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/ModExportData.cache)
- [README.md](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/README.md)
- [YunLan-mod-v7.5.1.zip（15 文件含 cache）](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/YunLan-mod-v7.5.1.zip)

### 测试步骤
1. 解压 → `build.bat` → `[pkg] OK (dll+cache 3310B)`＝部署成功
2. 进游戏点「领取」→ 日志看 `learn ok sid=973000101 grade=1 added=N`
3. **三个 conf 探针**：`conf.battleSkillAttack[973000101] OK` 等——若报 `table missing`＝cache 注入战斗表没生效，回传日志，下一步换加载路线
4. 【武技/灵技】找「云岚·飞剑」→ 装备普攻位 → 平A 飞剑

main 不合并；Release 附件走分支 blob 直链。

---

## `v7.5.2` — v7.5.2 · 运行时 AddItem 注入云岚·飞剑三行（cache 白名单封死的解法）

创建于 2026-12-13

## v7.5.2 · 战斗表进不了 cache → 运行时 `conf.AddItem` 注入「云岚·飞剑」

### 实测判决（GameApi-8 / Skill-8 / Latest-9）
1. **部署成功**：`cache check bytes=3289`（v7.5.1 指纹 ✓）
2. **战斗表没进游戏**：`conf.battleSkillBase _allConfList Count=2044`＝原版行数——我们的 973000101 不在，全日志 `isModExtend=True` 零出现
3. **`learn EX … NullReferenceException`**：CreateSkillData 查不到行抛空；且旧探针排在 create **之后**，一失败全跳过

**根因＝cache 导入是封闭白名单**：`ModData*` 类全集只有 GameItemReward / ItemProps / LocalText / Drama\* / Task\* / Npc\* …——**没有 BattleSkill\* / BattleMissile**，未知表键被静默丢弃。

### 修复（真正的"改数据"）
- **运行时注入**：三张表 Base 类全有 `AddItem(ConfBaseItem)`＋`GetItem(Int32)`，行构造器参数齐全（Attack 19 参 / Base 16 参 / Missile 18 参）
- `InjectBattleRow`：按**构造器参数名配对 `field=value`**（`Convert.ChangeType` 自动转型）→ 置 `isModExtend=true` → `AddItem` → `GetItem` 复核
- 流程重排（每段独立日志）：**判决 → 注入 → 再判决 → CreateSkillData（独立 try）→ AddProps → actionMartials**
- cache 撤掉三张死表，回归 3 表（**LocalText 4 行保留**＝技能名/描述），1969 B，探针指纹 **bytes=1948**

### 包含（分支 blob 直链）
- [ModMain.cs](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/ModMain.cs)
- [ModExportData.cache](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/ModExportData.cache)
- [README.md](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/README.md)
- [YunLan-mod-v7.5.2.zip（15 文件含 cache）](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/YunLan-mod-v7.5.2.zip)

### 测试步骤
1. 解压 → `build.bat` → `[pkg] OK (dll+cache 1969B)`
2. 点「领取」→ Latest*.log 顺序应为：
   - `conf.battleSkillAttack[973000101] null`（判决1，预期 null）
   - `inject battleSkillAttack ConfBattleSkillAttackItem OK (19 fields)` ×3
   - `conf.battleSkillAttack[973000101] OK ConfBattleSkillAttackItem` ×3（判决2）
   - `learn: CreateSkillData(973000101,1) ok data=…` ← **v7.5.1 的死点**
   - `learn ok sid=973000101 grade=1 added=N`（N≥1＝入包）
3. 【武技/灵技】找「云岚·飞剑」→ 装备普攻位 → 平A
4. 哪步断了就把 Latest*.log 回传——现在每段都有独立日志，一眼定位

main 不合并；Release 附件走分支 blob 直链。

---

## `v7.5.3` — v7.5.3 · 注入打通后的收尾：Il2CppStringArray 反射建组＋两-pass 构造器

创建于 2026-12-13

## v7.5.3 · 注入已打通——补掉最后两个构造器细节

### 实测判决（GameApi-9 / Skill-9 / Latest-10）
判决序列完全按设计跑：三表前置判决 `null` → 注入 → 再判决：

| 步 | 结果 |
|---|---|
| `inject battleMissile … OK (18 fields)` ＋ 判决 `OK ConfBattleMissileItem` | ✅ **运行时注入机制实证打通** |
| `inject battleSkillAttack EX InvalidCast String→Il2CppStringArray` | ❌ `sounds` 参数是 `Il2CppStringArray`（参考 dll 没标出） |
| `inject battleSkillBase: no ctor matches field set` | ❌ 运行时行比参考 dll 多 `className` 字段 |
| `learn create EX … NullReferenceException` | ⛔ 只因 attack/base 两行还没进 |

### 修复
1. **`CoerceArg`**：数组参数反射建组（`Activator` 按长度构造＋`set_Item` 逐元素填；值 `0`＝空组）——`sounds` 过关
2. **两-pass 构造器选择**：先全参匹配；退化取参数最多者、**缺参打日志给默认值**——彻底免疫 interop 签名漂移（`className` 补值，未来再有字段差异也兜得住）
3. 本版注入修完 → 预期直达 `learn: CreateSkillData(973000101,1) ok` → `learn ok … added=N`

### 包含（分支 blob 直链）
- [ModMain.cs](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/ModMain.cs)
- [ModExportData.cache](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/ModExportData.cache)
- [README.md](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/README.md)
- [YunLan-mod-v7.5.3.zip（15 文件含 cache）](https://github.com/GT-not-GD/yunlan-xianyuan/blob/arena/c55bbba1-yunlan-xianyuan/YunLan-mod/YunLan-mod-v7.5.3.zip)

### 测试步骤
1. 解压 → `build.bat` → `[pkg] OK (dll+cache 1951B)`
2. 点「领取」→ 日志预期：
   - 判决1 三行 `null`
   - `inject battleSkillAttack … OK (19 fields)`、`inject battleSkillBase … OK (17 fields)`、`inject battleMissile … OK (18 fields)`
   - 判决2 三行全 `OK`
   - **`learn: CreateSkillData(973000101,1) ok`** ← v7.5.1 以来的死点
   - `learn ok sid=973000101 grade=1 added=N`
3. 【武技/灵技】找「云岚·飞剑」→ 装备普攻位 → 平A 飞剑
4. 哪步断了回传 Latest*.log——每段独立日志，一眼定位

main 不合并；Release 附件走分支 blob 直链。

---

## `cache-crack-round5` — cache-crack round5: encryption CRACKED + own identity cache (P0)

创建于 2026-12-13

ModExportData.cache encryption fully reversed from nozwock/tale-of-immortal-tool (src/EncryptTool.cs): header = validationKey XOR 3 (21B) + rolling per-byte ADD with 23B modEncryPassword. Verified: decrypt -> valid JSON, encrypt(decrypt(x)) == x. Assets: cache_crypto.py, our_cache/ModExportData.cache (own identity), plain JSON, cache-crack.md round5.

---

## `v7.5.4` — YunLan mod v7.5.4 - 修老编译器 CS0165（注入逻辑同 v7.5.3）

创建于 2026-12-14

## v7.5.4 · 修老编译器 CS0165：string v 初始化（注入逻辑与 v7.5.3 完全一致）

### 实测判决（build-13，用户侧 build.bat）
- v7.5.3 源码在 .NET Framework csc（v4.0.30319）下**编译失败**：
  `ModMain.cs(2539,59): error CS0165: 使用了未赋值的局部变量"v"`
- 根因＝两-pass 构造器循环里的短路赋值模式：
  `string v; bool have = Name != null && vals.TryGetValue(Name, out v);`
  老 csc 的 definite-assignment 分析对 `&&` 短路＋out 组合判不过——`!have` 分支
  之外的路径上 `v` 被判未赋值。

### 修复
- `string v = null;` 声明即初始化，运行语义完全不变（命中取字典值，否则 `"0"` 兜底）
- 顺手把注入区 477 行行尾统一为 CRLF（执行约束；.gitattributes 本就要求 `*.cs eol=crlf`）

### 不变的部分
- 注入逻辑（两-pass ctor ＋ CoerceArg）、三表自创数据、cache 全部与 v7.5.3 一致
- cache 1951 B，探针指纹 bytes=1930
- 诊断口令不变：`inject battleSkillAttack/base OK`×2 → `learn: CreateSkillData(973000101,1) ok` → `learn ok added=N`

---

## `v7.5.5` — YunLan mod v7.5.5 - 技能面板出数值（BattleSkillValue＋desc 占位符）

创建于 2026-12-14

## v7.5.5 · 技能面板出数值：BattleSkillValue 四参数行＋desc 实时占位符

### 用户反馈（v7.5.4 实测）
拿到了「云岚·飞剑」，**技能上面没有数值**。

### 机制定位
原版技能数值全部走 **`BattleSkillValue` 参数表**：
- 行 schema＝`id / key=&技能id_参数 / value1..value10（十品级）/ valueMon / colorBind / icon / valueScale`
- desc 文本用 `&id_字段&` 占位符**实时替换**（如原版：射程&14111_range&、威力&14111_dmg&、冷却时间&12111_cd&秒）
- `valueScale` 控显示：cd 行 `x0.001|f2` 把 620ms 显示成 0.62 秒；图标＝面板属性行图标（shanghaiweili/fanwei/jinenglengque/lingli）
- 我们的三表行本来就是**平铺数值**（不依赖参数表），所以技能能用但面板无值可显示

### 本版四处改动
1. **运行时注入 4 条参数行**（id=973000111-114，key=`&973000101_*`）：dmg=100、range=1000、cd=500ms（x0.001|f2→0.50秒）、mpCost=0——value1-10 同值，图标/scale 照原版惯例
2. **cache desc 换成实时文案**：`凝剑气成飞剑，出手即至。射程&973000101_range&，造成威力&973000101_dmg&的物理伤害，冷却&973000101_cd&秒，内力消耗&973000101_mpCost&点。`（cache **2054 B**）
3. **`CoerceArg` 补 enum 解析**（`Enum.Parse`——valueMon=Disable 是枚举，防注入 EX）
4. **新增 `ValueProbe` 判决**：`valueProbe post-inject: rows 4/4` ＋ 试调用表上 (string) 查询方法回显结果——面板若仍不显数，日志直接给出查询链线索

### 诊断口令
`valueProbe post-inject: rows 4/4` → `inject battleSkillAttack/base OK`×2 → `learn: CreateSkillData(973000101,1) ok` → `learn ok added=N`，然后面板/描述应显示实时数值。

---
