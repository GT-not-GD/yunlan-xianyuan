# 温清璇捏人标识：对照炎帝萧炎

## 观察

- 温清璇原版及三合一包的 `RoleDress` 行 119500125 都指定 `flag: xzb3`，对应文件是 `ModAssets/SpriteAtlas/CreatePlayerCommon/xzb3.png`。
- 用户反馈原版温清璇和合并包均出现白框。PNG 可被解码，合并包保留了原始文件；这不能证明游戏成功加载了该图。
- `main` 的 `reference-mods/【立绘】无邪-炎帝萧炎/` 含 11 个 ZIP 分卷；按数字顺序合并后，`RoleDress` 行 851520585 使用 `flag: yandi`、`gamerFlag: zhiwuxie`，其 `ModAssets/SpriteAtlas/CreatePlayerCommon/` 有同名 PNG。

## 萧炎 DLL 的静态分析

萧炎包还含有 `ModCode/dll/MOD_wD3QSa.dll`，其 cache 的 `modNamespace` 为 `MOD_wD3QSa`。检查 DLL 的 IL 可见：

1. `MOD_wD3QSa.ModMain.Init` 创建 Harmony 实例并对当前程序集执行 `PatchAll`。
2. `ReplaceSprite.ReplaceSprite.InitAtlasSprite` 遍历 `g.mod.allModPaths`，从各模组的 `ModAssets/SpriteAtlas/<图集>/` 收集 `*.png` 和 `*.jpg`。
3. `ReplaceSprite.ReplaceSprite.GetSprite` 通过图集名和图片名查找路径，调用 `LoadSpriteInFile`，并缓存结果。
4. `Patch_SpriteAtlas_GetSprite.GetSprite` 根据图集实例名和请求的精灵名查询上述缓存；找到时替换结果并跳过原方法，否则继续原方法。DLL 还包含 UI 处理与其他补丁，不能视作仅作用于萧炎的被动资源。

这表明萧炎的成功案例不仅有 PNG，还主动安装了跨模组的单图加载逻辑。用户实测同时启用原版萧炎和温清璇后，温清璇的红色「八荒仙姿榜」标识正常显示，支持这段通用加载逻辑解决了该环境下的白框问题。不过尚未验证独立补丁，也不能由这次测试排除所有其他环境差异。

## 安全边界

- 不要把 `xzb3.png` 改名为 `sprite.png`：所检查的 Fatury 图集预加载逻辑会替换整个图集纹理，不会添加 `xzb3` 精灵。
- 不直接复制萧炎的完整 DLL 到合并包：其 Harmony ID 和入口命名空间都与原模组相同，且补丁对其他模组生效；与原萧炎共存可能产生重复补丁或加载冲突，完整 DLL 也包含额外功能。
- 用户已验证同时启用原萧炎和温清璇可以显示标识；此临时方案也会启用萧炎的其他内容和全局补丁。长期方案应在确认游戏 API、生命周期和兼容性后，提供只针对 `CreatePlayerCommon/xzb3` 的独立补丁，并避免与现有补丁重复处理。
