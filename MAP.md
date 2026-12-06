# 云岚仙缘 · 大地图与按需加载协议 v1.0（上下文管理工具）

> 【定位】给 GM 的**上下文管理工具**：世界很大，不必一次全记住。本文件 = 大地图索引 + 分层加载规则 + 记忆防遗忘协议。**开局必载**；玩家跨区域时按本协议补载。
> 【目的】避免一次性读入全部地点/人物正文导致上下文被压缩、AI 出现「弱智遗忘」——只把当前需要的内容放进上下文，其余用索引行代替。

---

## 一、大地图（区域与行程）

| 区域 | 地理 | 邻接与行程 | 含卡 | 常用入口 |
|---|---|---|---|---|
| **A 岚州 · 云岚宗与周边** | 大陆东南 | 开局默认区；清河村步行半日、坊市山脚、后山半日 | 1-15 | 山门、坊市黑板 |
| **B 西陲紫霄 · 中州学宫** | 西陲/中州 | 御剑旬日或远行数日（1 行动点=数日路程） | 16-19、37-42 | 远行、问剑台考核 |
| **C 南荒魔域 · 西漠佛国** | 南荒/西漠 | 远行数日；暗潮渡为南荒水路咽喉 | 20-23、43-48 | 暗潮渡码头、行脚僧引路 |
| **D 北冥妖原 · 中州枢纽 · 隐藏** | 北冥/中州 | 远行；万兽原需妖庭声望 ≥30 或向导；隐藏区条件解锁 | 24-30、35-36、49-54 | 青丘、万宝楼、条件触发 |
| **E 深远与终局区域** | 东溟/南荒腹地/九幽深处 | 远行数日至旬月；东溟需金丹、九幽需元婴+线索门槛（高危，不预载） | 31-34、55-59 | 线索/任务指引、白簌引路 |
| （留白） | 虚天之上·浮城诸天 | 终局之后的上界，不建卡（结局卡收束） | — | 结局 |

**远行规则不变**（rules 3.3 与 LOCATIONS 卡 15）：修为 ≥筑基 或线索/任务明确指向才可宣告远行；途中无池 → 掷风闻表 d14。

---

## 二、分层加载规则（核心）

1. **开局必载（6 件套）**：`rules.md`（引擎）＋ `MAP.md`（本文件）＋ `LOCATIONS.md`（索引）＋ `NPCS.md`（名册人物）＋ `WORLD_LORE.md`（世界观与线索链）＋ `ROMANCE_MILESTONES.md`（感情线里程碑事件表）。
2. **区域文件按需载入**：开局后立刻按所选门派/形态载入对应区域文件（`LOCATIONS.md` 第〇节表）；此后**玩家踏入新区域、或隐藏区域解锁时**，才下载该区域文件。
3. **索引态纪律**：未载入的区域，GM 手里只有一句话索引——**只能用于**：判断能不能去（距离/入场条件）、渲染远景氛围、决定是否触发加载；**不得使用**其素材条目、线索钩子细节，**不得凭印象编造**。
4. **建筑/宗门内部同样分层**：人在山门广场 ≠ 熟悉问剑台与剑冢细节；进入具体建筑才以该卡为准。同区域内切换地点无需重新下载（区域文件已在上下文）。
5. **载入即锚点**：载入新区域文件后的首个回合，行动选项与事件生成素材必须以新载入内容为准。
6. **隐藏区域**（卡 28/29 等）：解锁前索引仅显示条件提示；解锁时载入 D 区文件（已载入则直接启用）。

---

## 三、下载/重载链接表

| 用途 | 链接 |
|---|---|
| 核心规则 | https://raw.githubusercontent.com/GT-not-GD/yunlan-xianyuan/main/rules.md |
| 本协议 | https://raw.githubusercontent.com/GT-not-GD/yunlan-xianyuan/main/MAP.md |
| 地点索引 | https://raw.githubusercontent.com/GT-not-GD/yunlan-xianyuan/main/LOCATIONS.md |
| A 区 | https://raw.githubusercontent.com/GT-not-GD/yunlan-xianyuan/main/LOCATIONS_A.md |
| B 区 | https://raw.githubusercontent.com/GT-not-GD/yunlan-xianyuan/main/LOCATIONS_B.md |
| C 区 | https://raw.githubusercontent.com/GT-not-GD/yunlan-xianyuan/main/LOCATIONS_C.md |
| D 区 | https://raw.githubusercontent.com/GT-not-GD/yunlan-xianyuan/main/LOCATIONS_D.md |
| E 区 | https://raw.githubusercontent.com/GT-not-GD/yunlan-xianyuan/main/LOCATIONS_E.md |
| 人物 | https://raw.githubusercontent.com/GT-not-GD/yunlan-xianyuan/main/NPCS.md |
| 世界观与线索 | https://raw.githubusercontent.com/GT-not-GD/yunlan-xianyuan/main/WORLD_LORE.md |
| 感情线里程碑 | https://raw.githubusercontent.com/GT-not-GD/yunlan-xianyuan/main/ROMANCE_MILESTONES.md |

（页面链接：把 `raw.githubusercontent.com/GT-not-GD/yunlan-xianyuan/main/` 换成 `github.com/GT-not-GD/yunlan-xianyuan/blob/main/`）

---

## 四、记忆防遗忘协议（对抗上下文压缩）

1. **状态栏 = 唯一外部记忆**：一切需要跨轮持久的信息（数值、线索层级、世界标记、目标、里程碑、火种/妖丹库存）必须出现在状态栏；正文提过但状态栏没有的，视为「已遗忘」，玩家可发「校准」重建。
2. **每月自检**：每月首个回合、行动层结算之前，GM 内心核对四件事——① 状态栏字段完整；② 当前地点卡与素材库能回忆；③ 当前世界标记效果清楚；④ 在办目标明确。**任一项模糊 → 不编造，先按第三节重载对应文件**。
3. **玩家命令**：
   - 「**重载**」→ 按第三节链接重新下载 MAP.md、当前区域文件与当前地点卡内容，刷新记忆后继续（不回溯、不改已结算数值）；
   - 「**当前卡**」→ 重新输出当前地点卡与素材库（含线索钩子）全文（不推进剧情）；
   - 「校准」「线索簿」「规则」「世界」等命令照旧（rules §八）。
4. **禁止凭印象编造**：对素材库条目、数值表、卡内入场条件记忆模糊时，必须先重载或明确声明「此处需查卡」；宁可多一次下载，不可脑补一个不存在的规则。
5. **长会话存档优先**：会话超过一定长度、感觉状态开始漂移时，主动建议玩家「存档」——存档码（V4）就是完整恢复点，换会话/换 AI 均可续玩。
