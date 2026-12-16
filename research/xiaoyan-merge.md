# 四角色合并包（历史记录）

> 旧四角色成品已从当前仓库目录移除，下面记录保留供研究。请使用[最新整合包](../merged-mod/六模组整合包/README.md)。历史构建需要从 Git 历史恢复旧的三角色 ZIP。

由已验证的三合一包和 `main` 中「无邪-炎帝萧炎」11 个 ZIP 分卷生成，脚本为 `research/merge_xiaoyan.py`。默认输出 `build/【立绘】动态器灵-菱幽&达令&温清璇&萧炎.zip`；`build/` 是临时生成目录，不应作为长期存储或纳入 Git。

- 保留萧炎完整资源、原始 `MOD_wD3QSa.dll`、`yandi.png`、`zhiwuxie.png`，保留温清璇 `xzb3.png`。
- 保留三合一的 cache 主体与 soleID，将 `modNamespace` 改成 `MOD_wD3QSa` 以尝试启动萧炎代码。该 DLL 包含全局图集补丁和其他原有逻辑；此方案并非前述独立窄范围补丁。
- 合并 `RoleDress.json` 和 `LocalText.json` 的各一条新增行；AssetBundle 清单合并，保留并重映射依赖；预览图添加萧炎。
- 同时启用的原版萧炎可能重复执行同一个 Harmony ID/补丁；原始三模组也会造成资源和数据重复。使用合并包时请停用四个原模组和此前的 Xzb3Fix 实验版，只保留必要前置。
- 静态验证：ZIP CRC、897 文件与未修改条目的 CRC/大小、两张关键 DLL/PNG 的字节内容、cache 命名空间、345 个清单项及依赖、431 个不同 GUID、无重复表 ID；4 个重复文本键均为三合一既有情况。**没有在游戏中测试合并包**，故代码启动和标识显示仍待实机验证。

## 重建

先确保 `merged-mod/【立绘】动态器灵-菱幽&达令&温清璇.zip` 和 `reference-mods/【立绘】无邪-炎帝萧炎/` 下 11 个分卷都存在（来源于仓库 `main`），安装 Python 依赖 `UnityPy` 和 `Pillow`，然后执行：

```text
python research/merge_xiaoyan.py
```

脚本校验两份原始来源 SHA-256 并拒绝不匹配的版本。可传第一个参数指定输出 ZIP 路径。请保留生成的 ZIP 以供安装；生成包约 292 MiB，勿放入 Git。
