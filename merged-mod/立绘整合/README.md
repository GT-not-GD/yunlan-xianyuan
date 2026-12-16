# 立绘整合（实验版）

整合动态立绘、器灵和角色立绘的六个来源模组。**本整合包尚未在游戏中实测**：下列功能依据原模组说明及包含的数据、资源整理，不代表已确认全部可正常运行。安装前请备份存档和原模组。

## 原作者介绍的内容

| 原模组 | 作者 | 本包包含的内容与功能 |
|---|---|---|
| **【立绘】无名-动态器灵-菱幽** | 无名 | 动态器灵菱幽；原作说明通过暮仙州酒馆任务获得，通过御妖塔任务升级。包含器灵大图和战斗动态、全语音对话、专属技能与技艺、53 个天赋、战斗跟随及特殊事件；另有菱幽作为首领的羽化／登仙副本。原作者注明技能图标替换未完成，配音由 AI 生成。 |
| **【立绘】无名-动态器灵-达令** | 无名 | 动态器灵达令；包含器灵大图和战斗动态、语音交互、本命及技艺技能、战斗跟随和战斗技能效果。原作说明其 54 个新天赋及技能、技艺和战斗图标替换尚未完成。 |
| **【立绘】江遇-八荒仙姿榜-温清璇** | 江遇 | 温清璇公开版动态立绘、战斗小人、NPC 与服装数据，以及八荒仙姿榜相关标识。原作说明 NPC 道号通过挖矿颁发；不包含作者其他未公开角色。 |
| **【立绘】无邪-炎帝萧炎** | 知无邪 | 一套炎帝萧炎立绘和战斗小人；原作使用序列帧，初次加载可能卡顿。保留其 DLL 和全局图集加载补丁，用于尝试加载温清璇的红色标识等散图。 |
| **【立绘】动态立绘** | 软甜废 | 原作说明包含 114 套原版风格动态立绘、9 个配音动态器灵立绘、普通器灵强化、器灵对话与配音、酒馆抽奖及相关剧情。整合包保留其资源、数据和 DLL；配音音量原作说明可在音效设置中调整。 |
| **【立绘】八荒乳业-巨乳马年古风水墨立绘** | 原模组作者 | **仅合并三套立绘资源**：只取 `ModAssets/Fatury/Game/Portrait/` 和 `ModAssets/Fatury/Game/PortraitDynamic/` 中编号 241、242、243 的 15 个文件。未合并其 DLL、宣传界面、剧情表或其他资源；仅复制这些资源能否在游戏内出现，仍需实测。 |

以上功能介绍主要依据原作者的模组说明，不代表我们已逐项验证其游戏内效果。本整合包与原作之间有为合并所做的调整，不应和这些原模组重复启用。

## 我们的代码与数据静态验证

我们对本页 SHA-256 对应的整合包进行了解密、表数据检查和 DLL 指令检查，**没有运行游戏**。检查结果说明相应数据或代码存在，不保证它被游戏成功加载或产生预期效果。

| 来源 | 检查到的内容 | 证据／范围 |
|---|---|---|
| 菱幽 | 器灵数据 ID 为 `99611701`；其天赋表有 **53 行**。包内存在妖塔剧情、副本基础数据和战斗跟随单位数据。 | `ModExcel/patch_[无名]菱幽器灵/ArtifactSprite.json`、`ArtifactSpriteTalent.json`；`patch_[无名]菱幽妖塔/`、`菱幽副本/`、`菱幽跟随/`。未逐一验证技能、任务触发及语音。 |
| 达令 | 器灵数据 ID 为 `99600701`；包内有器灵对话表，天赋表中有 **53 行**。 | `ModExcel/patch_无名的器灵/ArtifactSprite.json`、`ArtifactSpriteDialogue.json`、`ArtifactSpriteTalent.json`。原作者提到 54 个新天赋尚未完成；表里有 53 行不等于 53 个天赋已经可用。 |
| 温清璇 | NPC 数据名字为温清璇，并引用服装 `119500125`；服装标识为 `xzb3`，对应散图文件在包中；另有称号数据 `119501`。 | `ModNpcAddWorld.json`、`RoleDress.json`、`AppellationTitle.json`、`ModAssets/SpriteAtlas/CreatePlayerCommon/xzb3.png`。只能确认数据和图片存在，不能确认 NPC、称号或红色标识在游戏内正常显示。 |
| 萧炎 | 服装数据使用 `yandi`、`zhiwuxie` 标识，两张对应散图和萧炎 DLL 在包内；DLL 中存在 `Patch_SpriteAtlas_GetSprite.GetSprite`。 | `ModExcel/RoleDress.json`、`ModAssets/SpriteAtlas/CreatePlayerCommon/`、`ModCode/dll/MOD_wD3QSa.dll`。不能据此确认全局补丁已成功加载或兼容其他模组。 |
| 动态立绘 | 包内有立绘资源、酒馆剧情表和 `RTF.dll`；DLL 中存在 `AddFeaturePatch.Prefix`。萧炎入口 `Init`、`Destroy` 的 IL 分别包含对 `RTF.ModMain.Init`、`Destroy` 的调用，RTF 界面代码中的模组路径 ID 为 `Yc6DCu`。 | `ModAssets/Fatury/Game/PortraitDynamic/`、`ModExcel/patch_酒馆抽妹妹/DramaDialogue.json`、两个 DLL。未验证 114 套和 9 个器灵的完整性，也未实测补丁、抽奖、剧情和配音。 |
| 八荒乳业 | 包内存在编号 `241`、`242`、`243` 的 12 个静态立绘文件和 3 个动态立绘文件；未发现八荒乳业 `MOD_PIDICi.dll`。构建时对原包严格限定两个指定目录。 | `ModAssets/Fatury/Game/Portrait/Woman/Body/` 和 `PortraitDynamic/Woman/Body/` 对应编号目录。资源存在不代表无需其他文件就能正常显示。 |

校验还确认 ZIP 校验和、CRC、文件数，以及动态立绘原有三组重复剧情 ID；检查命令与断言可查看 [`research/verify_portrait_merge.py`](../../research/verify_portrait_merge.py)。例如，安装校验脚本所需的 `dnfile`、`dncil`、`UnityPy`、`Pillow` 后运行：

```bash
python research/verify_portrait_merge.py /path/to/six-mods.zip
```

## 下载

### Windows：只下载整合包

仓库是私有仓库。先安装 GitHub CLI，使用有仓库权限的账号执行 `gh auth login`。下载本目录的 `download.ps1`（GitHub 文件页面选择 **Download raw file**），然后在该文件所在目录运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\download.ps1
```

脚本下载并逐一校验 29 个分卷，缓存到桌面的 `six-mods-download-parts`；下载中断后可重新运行，已通过校验的分卷会跳过。完成后会校验并生成桌面的 `six-mods.zip`。确认 ZIP 后可删除缓存；已有同名 ZIP 时不会覆盖。**本版脚本尚未在 Windows 实测。**

### 手动下载

将本目录的 `six-mods.zip.part01` 至 `six-mods.zip.part29` 和 `合并分卷.bat` 下载到同一目录，双击批处理拼接并校验。其他系统可按数字顺序二进制拼接分卷并校验：

- ZIP 大小：**720295125 字节**
- SHA-256：`da8e365388501d999986d9e6ab8e67699d442ee44803bed60f6e6357a97d47cc`

## 安装和测试

1. 将 ZIP 内的 `立绘整合` 文件夹解压到游戏 `ModExportData` 目录。
2. 停用上述六个原模组、旧三人／四人整合包及 Xzb3Fix 等重叠版本，避免资源与补丁重复加载；保留必要的前置框架。
3. 完全重启游戏，启用「立绘整合」。检查温清璇服装的红色标识、各角色立绘及战斗表现，并测试器灵、酒馆、剧情和八荒乳业三套立绘是否出现。
4. 如有异常，禁用本包并恢复原模组；不要覆盖尚未确认可用的存档。

## 合并与已知限制

- 合并包沿用原四角色包 `soleID=Yc6DCu`、`MOD_wD3QSa` 入口。萧炎 DLL 增加了动态立绘 `RTF.ModMain` 的初始化与销毁调用；RTF DLL 中的硬编码模组路径已调整。萧炎的全局 Harmony 补丁仍会影响图集加载，可能与其他模组冲突。
- 动态立绘原包 `DramaDialogue` 中，80112223、80112225、80112226 三个 ID 各重复两次，重复行内容相同。本包原样保留，影响待实测。合并源之间的表 ID/key 和资源路径静态检查未发现冲突，但不能排除与游戏原版或其他模组冲突。
- 已完成文件、压缩包、数据和 DLL 入口的静态检查；尚未验证游戏加载、剧情流程、UI 或旧存档兼容性。
- 构建脚本见 [`research/merge_six.py`](../../research/merge_six.py) 和 [`research/merge_rtf_entry.cs`](../../research/merge_rtf_entry.cs)。重新构建需要参考模组原始分卷、UnityPy、Pillow 和可访问旧四角色分卷的完整 Git 历史；脚本会从历史提交恢复旧版作为输入，不会将旧版恢复到当前发布目录。
