# 动态立绘及四角色整合包（实验版）

**尚未在游戏内测试。** 已做资源、数据、DLL 入口和压缩包静态检查；不保证所有剧情、图集、界面或旧存档兼容。建议先备份存档和原模组。

## 内容与范围

- 原四角色整合内容：菱幽、达令、温清璇、炎帝萧炎；保留萧炎 DLL 及其用于散图加载的全局 Harmony 补丁。
- `【立绘】动态立绘`：包含其立绘、动态器灵、剧情、声音等原有内容和 DLL。其源说明包含 114 套原版动态立绘、9 个配音动态器灵、器灵强化、酒馆抽奖和配音剧情；具体表现以实际游戏为准。
- `【立绘】八荒乳业-巨乳马年古风水墨立绘`：**仅包含** `ModAssets/Fatury/Game/Portrait/` 和 `ModAssets/Fatury/Game/PortraitDynamic/` 中 241、242、243 三套立绘的 15 个文件。未包含八荒乳业 DLL、宣传界面、剧情表、其他资源或依赖；仅复制这些资源能否直接出现在游戏中有待实测。

合并包以原四角色包的 `soleID=Yc6DCu` 和 `MOD_wD3QSa` 作为入口。构建时对萧炎 DLL 增加调用动态立绘 `RTF.ModMain` 的初始化和销毁，对 RTF DLL 调整硬编码模组路径；其余原逻辑不主动修改。构建脚本见 [`research/merge_six.py`](../../research/merge_six.py) 和 [`research/merge_rtf_entry.cs`](../../research/merge_rtf_entry.cs)。重新构建需要原始参考模组分卷、Python 依赖 UnityPy 和 Pillow，以及可访问旧四角色分卷的完整 Git 历史；脚本会从历史提交中恢复旧版作为构建输入，不会恢复到当前发布目录。

动态立绘原包 `DramaDialogue` 含三个各重复两次、内容相同的 ID：80112223、80112225、80112226。本包原样保留，是否影响游戏加载需实测。两个合并源之间的表 ID/key 和资源路径未发现冲突；这不等于与其他模组或游戏原版不存在冲突。

## Windows 下载（无需下载整个仓库）

本仓库为私有仓库，需要安装 GitHub CLI 并使用有仓库权限的账号执行 `gh auth login`。下载本目录 `download.ps1`（GitHub 页面选择 **Download raw file**），然后在其所在目录的 PowerShell 运行：

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\download.ps1
```

脚本下载 29 个分卷并逐个校验，缓存在桌面的 `six-mods-download-parts`，失败可重新运行继续；最终校验后生成桌面 `six-mods.zip`，确认 ZIP 后可删除缓存。已有同名 ZIP 时脚本不会覆盖。**脚本继承自四角色下载器，但本版尚未在 Windows 实测。**

手动下载方式：将 `six-mods.zip.part01` 至 `six-mods.zip.part29` 和 `合并分卷.bat` 下载到同一文件夹，双击批处理，成功后校验 ZIP。其他系统按数字顺序二进制拼接分卷，校验 SHA-256。

ZIP 大小 **720445932 字节**，SHA-256：

```text
a0ffb44611c6081e09463fc5db84692f8636b9a048724434c62c57668cf51760
```

## 安装和测试

将 ZIP 内的模组文件夹解压到游戏 `ModExportData`。停用四个原角色模组、原动态立绘、八荒乳业原模组、旧四角色整合包及 Xzb3Fix 等重叠版本，避免重复加载；保留其他必要前置。重启游戏。启用合并包后检查温清璇的红色标识、各角色立绘，及动态立绘相关器灵、酒馆与剧情；还要确认八荒乳业三套立绘能否出现。如有异常先禁用合并包并恢复原模组，不要覆盖存档。
